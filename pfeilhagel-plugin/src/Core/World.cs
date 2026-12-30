using System;
using System.Collections.Generic;
using System.Linq;

namespace Pfeilhagel.Core
{
    public enum What : byte { Shot, Empty, Stuck, Caught, Died, Bang, Stomped, Picked, PodIn, PodOpen, ShieldGone, Jumped, Landed, Dodged, RoundBegins, Fight, RoundEnds, Table, Over }

    /// <summary>Something that happened, for picture and sound only.</summary>
    public struct Happened { public What Kind; public short Who, By; public Vec Pos; public float Angle; public Cause Cause; public Seed Seed; public bool Bomb; }

    public sealed class Slot
    {
        public short Id; public bool Mine, Alive, Shield; public Archer A; public int Arrows, Bombs, Score, Kills, Deaths;
        public Vec DiedAt; public int Shots;
        internal int Debt, HitFor, Silent, LastStomp = -99; internal Arrow Hit; internal bool Known;
        internal readonly Vec[] Past = new Vec[32];
        public int Quiver => Arrows + Bombs;
    }

    public sealed class Pod { public int Key, Age; public Vec Pos; public Seed Seed; }

    /// <summary>
    /// The whole fight on one machine. Who decides what:
    /// own figure, own shots, and whether an arrow hits or is caught by the own figure: the machine of that player, so the full time to react is left at any ping.
    /// Jumps on heads, picking up, pods, points and rounds: the host.
    /// </summary>
    public sealed partial class World
    {
        public enum Phases : byte { Waiting, Intro, Fight, Outro, Table, Over }

        public readonly bool Host; public readonly Params P; public Level Level = Levels.All[0];
        public readonly List<Slot> Slots = new List<Slot>(); public readonly List<Arrow> Arrows = new List<Arrow>(); public readonly List<Pod> Pods = new List<Pod>();
        public readonly Queue<Happened> Events = new Queue<Happened>();
        public Phases Phase; public int Time, Total; public byte Round; public bool LastRound;
        /// data, reliable. Guest: to the host. Host: to everyone.
        public Action<byte[], bool> Send = (d, r) => { };

        readonly Random _rnd; readonly Dictionary<int, int> _gone = new Dictionary<int, int>(); readonly List<Stocked> _stock = new List<Stocked>(); int _step; ushort _seq, _seen; bool _anySeen;

        public World(bool host, Params p, int seed) { Host = host; P = p; _rnd = new Random(seed); }
        public Slot this[int id] { get { foreach (var s in Slots) if (s.Id == id) return s; return null; } }
        public int Alive => Slots.Count(s => s.Alive);

        public Slot Add(short id, bool mine)
        {
            var s = new Slot { Id = id, Mine = mine, A = new Archer(new Vec(Level.W / 2f, 12), 1) }; Slots.Add(s); Slots.Sort((a, b) => a.Id.CompareTo(b.Id)); return s;
        }
        public void Remove(Slot s) { if (s == null) return; if (Host && s.Alive) Die(s, Cause.Gone, s.Id, null); Slots.Remove(s); }

        /// <summary>Width of the frost on each side. Half the house = everything is frozen.</summary>
        /// While the round fades out the ice stays where it was. Time already counts something else then.
        public float Frost => Phase == Phases.Fight ? M.Clamp((Time * Params.Tick - P[Core.P.FrostFrom]) / P[Core.P.FrostTime], 0, 1) * Level.W / 2 : Phase == Phases.Outro ? _ice : 0;
        float _ice;
        public bool InFrost(float x) => x < Frost || x > Level.W - Frost;

        // ---------------------------------------------------------------- one step

        public void Step(Func<Slot, Input> read)
        {
            _step++;
            if (Host) RunMatch(); else if (Phase != Phases.Waiting) Time++;
            bool fight = Phase == Phases.Fight, move = fight || Phase == Phases.Outro;

            foreach (var s in Slots)
            {
                s.Past[_step & 31] = s.A.Pos;
                if (!s.Alive) { if (s.Mine) read(s); continue; }
                if (!s.Mine) { Drift(s); continue; }
                var i = read(s); if (!move) continue;
                var did = s.A.Step(i, Level, P);
                if ((did & Did.Shot) != 0) Shoot(s);
                if ((did & Did.Jumped) != 0) Happen(What.Jumped, s); if ((did & Did.Landed) != 0) Happen(What.Landed, s); if ((did & Did.Dodged) != 0) Happen(What.Dodged, s);
            }

            for (int k = Arrows.Count - 1; k >= 0; k--) if (k < Arrows.Count) Fly(Arrows[k], fight);
            if (fight)
            {
                foreach (var s in Slots.ToArray())
                {
                    if (!s.Alive || !s.Mine) continue;
                    if (s.Hit != null) Late(s);
                    if (s.Alive && s.A.FromAbove) TryStomp(s);
                    if (s.Alive && InFrost(s.A.Pos.X)) Die(s, Cause.Frost, s.Id, null);
                }
                if (Host) Referee();
            }
            foreach (var p in Pods) p.Age++;
            if (Phase == Phases.Fight) _ice = Frost;
            if (_step % 2 == 0) SendState();
            if (Host && _step % 60 == 0 && (move || Phase == Phases.Table)) SendStock();
        }

        /// Figures of other machines move on between two messages.
        void Drift(Slot s)
        {
            if (++s.Silent > 6 || Phase != Phases.Fight && Phase != Phases.Outro) return;
            float half = P[Core.P.BodyWidth] / 2, h = s.A.Height(P);
            Level.MoveX(ref s.A.Pos, s.A.Vel.X * Params.Tick, half, h); if (s.A.Vel.Y != 0) Level.MoveY(ref s.A.Pos, s.A.Vel.Y * Params.Tick, half, h, false);
            s.A.Pos = Level.Wrap(s.A.Pos);
        }

        void Shoot(Slot s)
        {
            if (s.Quiver == 0) { Happen(What.Empty, s); return; }
            bool bomb = s.Bombs > 0; if (bomb) s.Bombs--; else s.Arrows--;
            // The tip starts at the bow, but never behind a wall.
            var middle = new Vec(s.A.Pos.X, s.A.Pos.Y + s.A.Height(P) * 0.6f); var way = Vec.At(s.A.AimDir * 45);
            float far = 0.6f; while (far > 0 && Level.Solid(middle + way * far)) far -= 0.1f;
            var n = new Note { Kind = Ev.Shoot, Who = s.Id, By = s.Id, Key = s.Id << 16 | (++s.Shots & 0x7FFF), Pos = Level.Wrap(middle + way * Math.Max(0, far)), X = s.A.AimDir, Y = (byte)(bomb ? 1 : 0) };
            Begin(n, true); Tell(n);
        }

        void Begin(Note n, bool mine)
        {
            if (Find(n.Key) != null) return;
            var a = Arrow.Shoot(n.Key, n.Who, n.Pos, n.X, n.Y != 0, P); a.Mine = mine; Arrows.Add(a);
            Events.Enqueue(new Happened { Kind = What.Shot, Who = n.Who, Pos = n.Pos, Angle = a.Angle, Bomb = a.Bomb });
        }

        void Fly(Arrow a, bool fight)
        {
            if (a.HeldAt >= 0) { if (--a.HeldFor > 0 && fight) { a.Before = a.Pos; return; } a.HeldAt = -1; }
            if (a.Mine && !a.Loose && !a.Stuck && a.Age == (int)P[Core.P.AssistFrom]) Assist(a);
            bool stuck = a.Step(Level, P);
            if (fight && !a.Loose && (!a.Stuck || stuck))
                foreach (var s in Slots)
                {
                    if (!s.Alive || a.Age < 12 && s.Id == a.Owner || !a.Touches(s.A, P)) continue;
                    if (!s.Mine)
                    {
                        // Only his machine knows. The picture waits there, so the arrow does not fly through him.
                        if (a.Asked) continue;
                        a.Asked = true; a.HeldAt = s.Id; a.HeldFor = (int)P[Core.P.HoldForAnswer]; if (stuck) { a.Stuck = false; } a.Pos = a.Before; return;
                    }
                    if (s.Hit != null) continue;
                    if (s.A.Catching) { Catch(s, a); return; }
                    if (s.Shield) { LoseShield(s, a.Owner, a.Key, a.Pos); return; }
                    s.Hit = a; s.HitFor = (int)P[Core.P.Grace]; a.HeldAt = s.Id; a.HeldFor = s.HitFor + 2; a.Pos = a.Before;
                    if (stuck) a.Stuck = false;
                    return;
                }
            if (!stuck) return;
            if (a.Bomb && !a.Loose) { Drop(a); Explode(a.Pos, a.Owner); }
            else Events.Enqueue(new Happened { Kind = What.Stuck, Who = a.Owner, Pos = a.Pos, Angle = a.Angle });
        }

        /// The hit counts a moment later. Whoever dodges until then has still caught the arrow.
        void Late(Slot s)
        {
            var a = s.Hit;
            if (!Arrows.Contains(a)) { s.Hit = null; return; }
            if (s.A.Catching) { s.Hit = null; Catch(s, a); }
            else if (--s.HitFor < 0) { s.Hit = null; Die(s, Cause.Arrow, a.Owner, a); }
        }

        /// <summary>Turns a shot a little towards a target that is already nearly in line. Computed once by the shooter's machine and told to everybody.</summary>
        void Assist(Arrow a)
        {
            float best = 30, bend = 0;
            foreach (var s in Slots)
            {
                if (!s.Alive || s.Id == a.Owner) continue;
                var d = Level.Delta(a.Pos, s.A.Middle(P) + s.A.Vel * 0.1f); if (d.Length > P[Core.P.AssistRange] || d.Length < 0.5f) continue;
                float off = M.Turn(d.Angle - a.Vel.Angle); if (Math.Abs(off) < Math.Abs(best)) { best = off; bend = M.Clamp(off, -P[Core.P.AssistDegrees], P[Core.P.AssistDegrees]); }
            }
            if (Math.Abs(bend) < 0.5f) return;
            a.Bend = bend; Tell(new Note { Kind = Ev.Bend, Who = a.Owner, Key = a.Key, A = bend });
        }

        void Catch(Slot s, Arrow a)
        {
            Drop(a); Gain(s, a.Bomb);
            Tell(new Note { Kind = Ev.Caught, Who = s.Id, By = a.Owner, Key = a.Key, Pos = a.Pos, Y = (byte)(a.Bomb ? 1 : 0) });
            Events.Enqueue(new Happened { Kind = What.Caught, Who = s.Id, By = a.Owner, Pos = a.Pos, Angle = a.Angle, Bomb = a.Bomb });
        }

        static void Gain(Slot s, bool bomb) { if (s.Debt > 0) { s.Debt--; return; } if (bomb) s.Bombs++; else s.Arrows++; }

        void LoseShield(Slot s, short by, int key, Vec at) { var n = new Note { Kind = Ev.ShieldGone, Who = s.Id, By = by, Key = key, Pos = at }; ShieldGone(n); Tell(n); }

        void ShieldGone(Note n)
        {
            var s = this[n.Who]; if (s == null || !s.Shield) return;
            s.Shield = false; var a = n.Key == 0 ? null : Find(n.Key);
            if (a != null) { a.Loose = true; a.Stuck = false; a.HeldAt = -1; a.Age = 0; a.Pos = a.Before = a.Start = n.Pos; a.Vel = new Vec(0, 4); }
            Happen(What.ShieldGone, s);
        }

        // ---------------------------------------------------------------- death

        /// Decided on the machine of the victim, or by the host.
        void Die(Slot s, Cause cause, short by, Arrow a)
        {
            if (!s.Alive) return;
            var n = new Note { Kind = Ev.Died, Who = s.Id, By = by, Pos = s.A.Middle(P), X = (byte)(Math.Min(15, s.Arrows) | Math.Min(15, s.Bombs) << 4), Y = (byte)((byte)cause | (a != null && a.Bomb ? 0x80 : 0)), Key = a?.Key ?? 0 };
            if (Host) Judge(n, null); else { Fall(n); Tell(n); }
        }

        /// <summary>He falls and loses everything he had: his arrows and the one that hit him lie where he was.</summary>
        void Fall(Note n)
        {
            var s = this[n.Who]; if (s == null || !s.Alive) return;
            s.Alive = false; s.Hit = null; s.Shield = false; s.DiedAt = n.Pos; s.Deaths++;
            int arrows = n.X & 15, bombs = n.X >> 4; bool bang = false; float angle = 90;
            var a = n.Key == 0 ? null : Find(n.Key);
            if (a != null) { angle = a.Angle; Drop(a); }
            if (n.Key != 0) { if ((n.Y & 0x80) != 0) bang = true; else arrows++; }          // counts even where the arrow is no longer known
            s.Arrows = s.Bombs = 0; int all = arrows + bombs;
            for (int i = 0; i < all; i++)
            {
                int key = s.Id << 16 | 0x8000 | i; _gone.Remove(key);
                if (Find(key) == null) Arrows.Add(Arrow.Fall(key, s.Id, n.Pos, new Vec((i - (all - 1) / 2f) * 2.4f, 9), i >= arrows));
            }
            Events.Enqueue(new Happened { Kind = What.Died, Who = s.Id, By = n.By, Pos = n.Pos, Angle = angle, Cause = (Cause)(n.Y & 0x7F) });
            if (bang) Explode(n.Pos, n.By);
        }

        /// <summary>Every machine sees the same bang and checks it for its own figures.</summary>
        void Explode(Vec at, short owner)
        {
            Events.Enqueue(new Happened { Kind = What.Bang, Who = owner, Pos = at });
            if (Phase != Phases.Fight) return;
            foreach (var s in Slots.ToArray())
            {
                if (!s.Alive || !s.Mine || Level.Delta(at, s.A.Middle(P)).Length > P[Core.P.BombRadius]) continue;
                if (s.Shield) LoseShield(s, owner, 0, at); else Die(s, Cause.Bomb, owner, null);
            }
        }

        // ---------------------------------------------------------------- jumping on heads

        void TryStomp(Slot s)
        {
            if (_step - s.LastStomp < 12) return;
            foreach (var v in Slots)
            {
                if (v == s || !v.Alive) continue;
                float h = v.A.Height(P); var d = Level.Delta(v.A.Pos, s.A.Pos);
                if (Math.Abs(d.X) > P[Core.P.BodyWidth] || d.Y < h * 0.6f || d.Y > h + 0.25f) continue;
                s.LastStomp = _step; s.A.Bounce(P); Happen(What.Stomped, s, v.Id);
                Tell(new Note { Kind = Ev.Stomp, Who = s.Id, By = v.Id, Pos = s.A.Pos });
                return;
            }
        }

        // ---------------------------------------------------------------- helpers

        public Arrow Find(int key) { foreach (var a in Arrows) if (a.Key == key) return a; return null; }
        void Drop(Arrow a) { Arrows.Remove(a); _gone[a.Key] = _step; }
        void Happen(What w, Slot s, short by = -1) => Events.Enqueue(new Happened { Kind = w, Who = s?.Id ?? -1, By = by, Pos = s?.A.Pos ?? new Vec(), Angle = s == null ? 0 : s.A.Vel.Angle });
    }
}
