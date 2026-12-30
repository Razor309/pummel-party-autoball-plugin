using System;
using System.Collections.Generic;

namespace Vollschwung.Core
{
    public enum What : byte { Hit, Aimed, Wall, Struck, Out, NewBall, Gone, Clash }

    /// <summary>Something that happened, for picture and sound.</summary>
    public struct Happened { public What Kind; public int Ball; public short Player, By; public Vec Pos, Dir; public float Speed; public Ball State; }

    public sealed class Slot
    {
        public short Id;
        public bool Mine, Alive = true;
        public Fighter F;                       // exact for own figures, for all others the last known state carried on to now
        public Input Last;
        internal bool Known;
        internal int SeenTick;
        internal Fighter Seen;
        internal readonly Fighter[] Trail = new Fighter[World.TrailLength];
        internal int HitSwing = -1, VoidSwing = -1;     // own: has already hit. Others: seen here, but nothing came of it
        internal Track Stuck;                   // hangs with this ball
    }

    /// <summary>A moment from which the ball has another path: a hit, a changed direction, a new ball or its end.</summary>
    public sealed class Node { public int Ball, Id, Base, Tick, Rev; public Ball State; internal bool Sure; }

    public struct Verdict { public short Player, By; public byte Ball; public Vec Pos, Dir; public float Speed; }

    public sealed class Track
    {
        public Ball Now;
        public int At;                          // the frame to which Now is computed
        internal readonly List<Node> Nodes = new List<Node>();
        internal int Rev, Heard, HoldUntil, StruckTick, NextAt;
        internal Slot Holder, Struck;
        internal bool Turned;
        internal Vec Error;                     // fades out, so that corrections do not jump
        internal Node Last => Nodes.Count == 0 ? null : Nodes[Nodes.Count - 1];
        public bool Active => Now.Mode != Mode.Gone;
        public Vec Shown => Now.Pos + Error;
        public bool Held => HoldUntil > 0;
    }

    /// <summary>
    /// The same class runs on every machine, and all count the same frames (Tick, from the common clock). Between two touches everyone computes the same
    /// path, so only touches are sent. Whoever swings decides about his hit, whoever is struck about being struck, both at once on their own machine.
    /// If two touches contradict each other, the earlier one counts; the host sorts that out and tells everyone. Then the ball is computed again
    /// from the right touch, against where the own figures really were. Knows nothing about Unity or the game's network.
    /// </summary>
    public sealed class World
    {
        public const int MaxBalls = 2, TrailLength = 128;
        const int SyncEvery = 30, StateEvery = 2, Patience = 60, HoldTime = 15, VerdictWait = 10, MaxNodes = 24;

        public readonly bool Host;
        public readonly Tuning T;
        public Arena Arena;
        public readonly List<Slot> Slots = new List<Slot>();
        public readonly Track[] Balls = new Track[MaxBalls];
        public readonly Queue<Happened> Events = new Queue<Happened>();
        public int Tick { get; private set; }
        public int StartTick = -1;              // since when the round is running, -1 = not yet
        public bool Ready;                      // a guest has heard from the host about this round
        public int Corrections, Refused;        // for finding faults
        public float LastCorrection;

        /// data, reliable. Client: to the host. Host: to everyone.
        public Action<byte[], bool> Send = (d, r) => { };

        sealed class Waiting { public int Ball, Base, Tick, Due; public Slot Who; public Vec Pos; }
        readonly List<Waiting> _waiting = new List<Waiting>();
        readonly byte _round;
        int _ids;

        public World(bool host, byte round, Tuning t, Arena arena, int tick)
        {
            Host = host; _round = round; T = t; Arena = arena; Tick = tick; Ready = host;
            for (int i = 0; i < MaxBalls; i++) Balls[i] = new Track { At = tick };
        }

        public Slot this[int id] { get { foreach (var s in Slots) if (s.Id == id) return s; return null; } }
        public int Alive { get { int n = 0; foreach (var s in Slots) if (s.Alive) n++; return n; } }
        public bool Online { get { foreach (var s in Slots) if (!s.Mine) return true; return false; } }
        public bool Running => StartTick >= 0;
        public float Slowest(int tick) => Rules.SlowestBall(T, Running ? tick - StartTick : 0);

        public Slot Add(short id, bool mine, Vec at)
        {
            var s = new Slot { Id = id, Mine = mine, F = Sim.Spawn(at, at.X <= 0 ? 1 : -1) };
            for (int i = 0; i < TrailLength; i++) s.Trail[i] = s.F;
            Slots.Add(s);
            return s;
        }

        /// <summary>A player has left the game. To be called on every machine.</summary>
        public void Remove(Slot s)
        {
            Slots.Remove(s);
            foreach (var k in Balls) if (k.Struck == s) k.Struck = null;
            _waiting.RemoveAll(w => w.Who == s);
        }

        /// <summary>Host: the round begins.</summary>
        public void Begin()
        {
            if (!Host || Running) return;
            StartTick = Tick;
            bool two = Wanted() == 2;
            for (int i = 0; i < (two ? 2 : 1); i++) Publish(i, Ball.New(Arena.BallStart(i, two), T.StartSpeed, 45));
            Sync();
        }

        /// <summary>Host: the round is over, all balls disappear.</summary>
        public void Stop()
        {
            if (!Host || !Running) return;
            _waiting.Clear();
            for (int i = 0; i < MaxBalls; i++) { Balls[i].NextAt = int.MaxValue; if (Balls[i].Active) Publish(i, new Ball { By = -1 }); }
        }

        // ---------------------------------------------------------------- frames

        /// <summary>Computes everything up to this frame of the common clock. After a hang it does not race to catch up.</summary>
        public void RunTo(int tick, Func<Slot, Input> input)
        {
            if (tick - Tick > 30 || Tick - tick > 30) Tick = tick - 1;
            while (Tick < tick) Step(input);
        }

        void Step(Func<Slot, Input> input)
        {
            Tick++;
            foreach (var s in Slots)
            {
                if (!s.Alive) continue;
                if (s.Mine) StepOwn(s, input(s)); else Predict(s);
                s.Trail[Tick & (TrailLength - 1)] = s.F;
            }
            foreach (var k in Balls) { k.Error *= 0.8f; Advance(k); }
            if (Host) { Judge(); if (Running) Manage(); if (Tick % SyncEvery == 0) Sync(); }
            if (Tick % StateEvery == 0) SendStates();
        }

        void StepOwn(Slot s, Input i)
        {
            s.Last = i;
            var k = s.Stuck;
            bool hangs = k != null && k.Now.Stop > 0 && k.Now.By == s.Id && k.Now.Swing == s.F.Swing;
            if (k != null && !hangs) { s.Stuck = null; Sim.AfterHit(ref s.F, T); }
            Sim.Step(ref s.F, Arena, T, i, hangs);
            if (!hangs) return;
            int until = Online ? (int)T.StopMinOnline : 1;                          // later it would not reach the others in time
            if (k.Now.Stop > until) k.Turned |= Sim.Turn(ref s.F, i.Stick);
            else if (k.Turned)
            {
                k.Turned = false;
                var b = k.Now;
                b.Dir = Flight.Direction(s.F.Move, s.F.Facing, s.F.Grounded, s.F.StickX);
                b.Last = s.F.Move;
                if (b.Mode == Mode.Lob) b.Vel = b.Dir * T.BuntUp;
                Touched(k, s, k.At, b);
            }
        }

        void Predict(Slot s)
        {
            if (!s.Known) return;
            s.F = s.Seen;
            int age = Math.Min(12, Tick - s.SeenTick);
            for (; age > 0; age--)
            {
                if (s.F.Frozen) break;
                if (s.F.Frame < 1000) s.F.Frame++;
                if (s.F.State == St.Struck) continue;
                if (!s.F.Grounded) s.F.Vel.Y = Math.Max(s.F.Vel.Y - T.Gravity, -T.FastFall);
                s.F.Pos += s.F.Vel;
                if (s.F.Pos.Y < 0) { s.F.Pos.Y = 0; s.F.Vel.Y = 0; s.F.Grounded = true; }
                float x = Arena.Half - Rules.HalfWidth;
                s.F.Pos.X = M.Clamp(s.F.Pos.X, -x, x);
            }
        }

        // ---------------------------------------------------------------- the ball

        void Advance(Track k)
        {
            while (k.At < Tick)
            {
                if (k.Struck != null && k.Struck.Alive && Tick - k.StruckTick < 90) return;       // waits for the verdict
                if (k.Struck != null) { k.Now.Spared |= Ball.Bit(k.Struck.Id); Relieve(k); }
                if (!k.Active) { k.At = Tick; return; }
                int tick = k.At + 1;
                Vec way = Flight.Way(k.Now, Arena, out int wall);
                if (Holds(k, tick, way)) return;

                bool known = tick > Tick - TrailLength;
                Slot who = null; var touch = Touch.None; float first = 2;
                for (int i = 0; known && i < Slots.Count; i++)
                {
                    var s = Slots[(int)((i + tick * 7919L / 13) % Slots.Count)];                  // whoever is asked first wins a tie, so not always the same
                    if (s.Mine && s.Alive) Look(k, s, s.Trail[tick & (TrailLength - 1)], way, ref first, ref who, ref touch);
                }
                Vec at = who == null ? k.Now.Pos : k.Now.Pos + way * first;
                if (touch == Touch.Swing)
                {
                    var f = who.Trail[tick & (TrailLength - 1)];
                    who.HitSwing = f.Swing;
                    if (Host && Others(k, who, tick, way, out ushort all)) { Clashed(k, k.Nodes.Count, tick, Flight.Clash(k.Now, at, all, T)); continue; }
                    who.Stuck = k; k.Turned = who.F.Swing == f.Swing && (who.F.Move != f.Move || who.F.StickX != f.StickX);
                    Touched(k, who, tick, Flight.Hit(k.Now, at, f, who.Id, T, Slowest(tick), Online));
                    continue;
                }
                if (touch == Touch.Body) { Strike(k, who, tick, at); return; }

                if (Flight.Go(ref k.Now, Arena, T, way, wall) && tick > k.Heard) Tell(What.Wall, k, -1);
                k.At = tick;
                k.Heard = Math.Max(k.Heard, tick);
                if (k.Now.Spared != 0 && known)
                    foreach (var s in Slots)
                        if (s.Mine && s.Trail[tick & (TrailLength - 1)].Body.Enter(k.Now.Pos, new Vec(), Rules.BallRadius) > 1) k.Now.Spared &= (ushort)~Ball.Bit(s.Id);
            }
        }

        /// Does another of our figures hit it in the same frame?
        bool Others(Track k, Slot first, int tick, Vec way, out ushort all)
        {
            all = Ball.Bit(first.Id); int n = 0;
            foreach (var s in Slots)
            {
                if (s == first || !s.Mine || !s.Alive) continue;
                var f = s.Trail[tick & (TrailLength - 1)];
                if (!CanHit(k.Now, s, f) || Reach.Enter(f, k.Now.Pos, way) > 1) continue;
                all |= Ball.Bit(s.Id); s.HitSwing = f.Swing; n++;
            }
            return n > 0;
        }

        /// <summary>Not while the ball stands still, only from the moment it is released, and nobody twice at the same spot.</summary>
        bool CanHit(in Ball b, Slot s, in Fighter f) => f.State != St.Struck && f.Hitting(T) && s.HitSwing != f.Swing && b.Stop == 0 && (b.Taken & Ball.Bit(s.Id)) == 0;

        /// Host: several at once. Takes the place of everything from this node on.
        void Clashed(Track k, int keep, int tick, Ball state)
        {
            var n = new Node { Ball = Array.IndexOf(Balls, k), Id = 63 << 16 | (++_ids & 0xffff), Base = keep > 0 ? k.Nodes[keep - 1].Id : 0, Tick = tick, State = state, Sure = true, Rev = ++k.Rev };
            if (keep < k.Nodes.Count) Insert(k, n, keep); else { Append(k, n); Bounce(k, n); Show(k, n); }
            Send(Wire.Node(_round, n), true);
        }

        /// Our figures that took part are thrown back.
        void Bounce(Track k, Node n)
        {
            if (n.State.Mode != Mode.Lob || n.State.By >= 0) return;
            foreach (var s in Slots)
            {
                if (!s.Mine || !s.Alive || s.F.State == St.Struck || (n.State.Taken & Ball.Bit(s.Id)) == 0) continue;
                if (s.Stuck == k) s.Stuck = null;
                float away = s.F.Pos.X - n.State.Pos.X;
                s.F.Frozen = false; s.F.Go(St.Recover); s.F.Wait = (short)T.ClashWait; s.HitSwing = s.F.Swing;
                s.F.Vel = new Vec((Math.Abs(away) < 1 ? -s.F.Facing : Math.Sign(away)) * T.ClashPush, 6); s.F.Grounded = false;
            }
        }

        static int HitTick(Track k) => k.Last.Tick - (k.Last.State.StopTotal - k.Last.State.Stop);

        void Look(Track k, Slot s, in Fighter f, Vec way, ref float first, ref Slot who, ref Touch touch)
        {
            if (f.State == St.Struck) return;
            var b = k.Now;
            ushort bit = Ball.Bit(s.Id);
            if (CanHit(b, s, f))
            {
                float t = Reach.Enter(f, b.Pos, way);
                if (t < first || t == first && t <= 1 && touch == Touch.Body) { first = t; who = s; touch = Touch.Swing; }
            }
            if (!b.Deadly(s.Id) || f.Frozen || (b.Spared & bit) != 0 || k.At + 1 - HitTick(k) < T.Warning) return;              // whoever hangs with the other ball cannot defend himself
            float hit = f.Body.Enter(b.Pos, way, Rules.BallRadius);
            if (hit < first) { first = hit; who = s; touch = Touch.Body; }
        }

        /// A figure of another machine swings and covers the ball, but the news is still on its way: let the ball wait instead of flying on.
        /// If no news comes, the ball makes up for the lost time.
        bool Holds(Track k, int tick, Vec way)
        {
            if (k.HoldUntil > 0)
            {
                if (Tick < k.HoldUntil) return true;
                k.HoldUntil = 0;
                if (k.Holder != null) k.Holder.VoidSwing = k.Holder.F.Swing;
                return false;
            }
            if (tick != Tick || k.Now.Stop > 0 || !Online) return false;
            foreach (var s in Slots)
            {
                if (s.Mine || !s.Alive || !s.Known || !s.F.Hitting(T) || s.VoidSwing == s.F.Swing || (k.Now.Taken & Ball.Bit(s.Id)) != 0 || k.Now.By == s.Id && k.Now.Swing == s.F.Swing) continue;
                if (Reach.Enter(s.F, k.Now.Pos, way) > 1) continue;
                k.Holder = s; k.HoldUntil = Tick + HoldTime;
                return true;
            }
            return false;
        }

        /// An own figure gives the ball a new path.
        void Touched(Track k, Slot s, int tick, Ball after)
        {
            var n = new Node { Ball = Array.IndexOf(Balls, k), Id = (s.Id + 1) << 16 | (++_ids & 0xffff), Base = k.Last?.Id ?? 0, Tick = tick, State = after, Sure = Host };
            Append(k, n);
            Show(k, n);
            if (Host) n.Rev = ++k.Rev;
            Send(Wire.Node(_round, n), true);
        }

        void Append(Track k, Node n)
        {
            k.Nodes.Add(n);
            if (k.Nodes.Count > MaxNodes) k.Nodes.RemoveAt(0);
            k.Now = n.State; k.At = n.Tick;
        }

        void Strike(Track k, Slot s, int tick, Vec at)
        {
            k.Struck = s; k.StruckTick = tick; k.Now.Pos = at;
            s.F.Go(St.Struck); s.F.Vel = new Vec();
            Tell(What.Struck, k, s.Id);
            int ball = Array.IndexOf(Balls, k), from = k.Last?.Id ?? 0;
            if (Host) Suspect(s, ball, from, tick, at); else Send(Wire.Struck(_round, ball, from, tick, s.Id, at), true);
        }

        /// It was nothing, somebody else was there before.
        void Relieve(Track k)
        {
            var s = k.Struck;
            k.Struck = null;
            if (s != null && s.Alive && s.F.State == St.Struck) s.F.Go(St.Free);
        }

        /// <summary>Takes over a path that somebody else has set, perhaps in the past, and computes from there to now.</summary>
        void Insert(Track k, Node n, int keep)
        {
            Vec shown = k.Shown;
            bool was = k.Active;
            for (int i = keep; i < k.Nodes.Count; i++) Undo(k, k.Nodes[i]);
            k.Nodes.RemoveRange(keep, k.Nodes.Count - keep);
            Relieve(k);
            k.HoldUntil = 0; k.Turned = false;
            if (n != null) { Append(k, n); Adopt(k, n); Bounce(k, n); Show(k, n); }
            else if (k.Last != null) { k.Now = k.Last.State; k.At = k.Last.Tick; }
            bool jumps = n != null && (n.State.Mode == Mode.Hang || n.State.Mode == Mode.Gone) || !was;
            Advance(k);
            k.Error = jumps ? new Vec() : shown - k.Now.Pos;
            if (jumps) return;
            Corrections++; LastCorrection = k.Error.Length;
            if (LastCorrection > 700) k.Error = new Vec();
        }

        /// The host has put a hit of ours after another one that came first.
        void Adopt(Track k, Node n)
        {
            var s = this[n.State.By];
            if (s == null || !s.Mine || !s.Alive || n.State.Stop == 0 || s.F.State != St.Swing || s.F.Swing != n.State.Swing) return;
            s.HitSwing = n.State.Swing; s.Stuck = k; k.Turned = true;
        }

        void Undo(Track k, Node n)
        {
            var s = this[n.State.By];
            if (s == null || !s.Mine) return;
            if (s.HitSwing == n.State.Swing) s.HitSwing = -1;
            if (s.Stuck == k) { s.Stuck = null; s.F.Frozen = false; }
        }

        void Show(Track k, Node n)
        {
            var b = n.State;
            var what = b.Mode == Mode.Gone ? What.Gone : b.Mode == Mode.Hang ? What.NewBall : b.By < 0 ? What.Clash : b.Stop < b.StopTotal ? What.Aimed : What.Hit;
            Events.Enqueue(new Happened { Kind = what, Ball = n.Ball, Player = b.By, By = b.By, Pos = b.Pos, Dir = b.Dir, Speed = b.Speed, State = b });
        }

        void Tell(What kind, Track k, short player)
            => Events.Enqueue(new Happened { Kind = kind, Ball = Array.IndexOf(Balls, k), Player = player, By = k.Now.By, Pos = k.Now.Pos, Dir = k.Now.Dir, Speed = k.Now.Speed, State = k.Now });

        // ---------------------------------------------------------------- messages

        void SendStates()
        {
            var list = new List<FighterState>();
            foreach (var s in Slots)
                if (s.Alive && (s.Mine || Host && s.Known)) list.Add(new FighterState { Id = s.Id, Tick = s.Mine ? Tick : s.SeenTick, F = s.Mine ? s.F : s.Seen });
            if (list.Count > 0) Send(Wire.States(_round, list), false);
        }

        void Sync()
        {
            ushort dead = 0;
            foreach (var s in Slots) if (!s.Alive) dead |= Ball.Bit(s.Id);
            var last = new Node[MaxBalls];
            for (int i = 0; i < MaxBalls; i++) last[i] = Balls[i].Last;
            Send(Wire.Sync(_round, StartTick, Arena, dead, last), false);
        }

        /// <summary>owns: does the sender own this figure? Nobody may speak for others, except the host.</summary>
        public void Receive(byte[] d, Func<Slot, bool> owns)
        {
            if (!Wire.TryRead(d, _round, out var m)) return;
            switch (m.Kind)
            {
                case Msg.State:
                    foreach (var x in m.States)
                    {
                        var s = this[x.Id];
                        if (s == null || s.Mine || Host && !owns(s) || s.Known && x.Tick <= s.SeenTick || Math.Abs(x.Tick - Tick) > 600) continue;
                        s.Known = true; s.SeenTick = x.Tick; s.Seen = x.F;
                        Predict(s);
                    }
                    break;
                case Msg.Node: if (Host) Claimed(m.Node, owns); else Obey(m.Node); break;
                case Msg.Struck:
                    var v = this[m.Player];
                    if (Host && v != null && !v.Mine && v.Alive && owns(v) && Math.Abs(m.Node.Tick - Tick) < Patience) Suspect(v, m.Node.Ball, m.Node.Base, m.Node.Tick, m.Node.State.Pos);
                    break;
                case Msg.Out: if (!Host) Out(m.Verdict); break;
                case Msg.Sync:
                    if (Host) break;
                    Arena = m.Arena; StartTick = m.StartTick;
                    if (!Ready) foreach (var s in Slots) if ((m.Dead & Ball.Bit(s.Id)) != 0) s.Alive = false;
                    Ready = true;
                    foreach (var n in m.Nodes) if (n != null) Obey(n);
                    break;
            }
        }

        /// Guest: a path from the host.
        void Obey(Node n)
        {
            var k = Balls[n.Ball];
            if (n.Rev < k.Rev) return;                                              // overtaken by newer ones
            k.Rev = n.Rev; n.Sure = true;
            int i = k.Nodes.FindIndex(x => x.Id == n.Id);
            if (i >= 0)
            {
                k.Nodes[i].Sure = true;
                // The host does not know what we did after this, although it had enough time: then it did not count.
                if (i + 1 < k.Nodes.Count && Tick - k.Nodes[i + 1].Tick > Patience) Insert(k, null, i + 1);
                return;
            }
            int j = k.Nodes.FindIndex(x => x.Id == n.Base);
            if (j >= 0 && j + 1 < k.Nodes.Count)
            {
                var mine = k.Nodes[j + 1];
                if (!mine.Sure && mine.Tick < n.Tick && Tick - mine.Tick < Patience && n.State.By >= 0) return;      // ours was first, the host will take the other back
            }
            Insert(k, n, j < 0 ? 0 : j + 1);
        }

        void Out(Verdict v)
        {
            var s = this[v.Player];
            if (s == null || !s.Alive) return;
            s.Alive = false;
            Events.Enqueue(new Happened { Kind = What.Out, Ball = v.Ball, Player = v.Player, By = v.By, Pos = v.Pos, Dir = v.Dir, Speed = v.Speed });
        }

        // ---------------------------------------------------------------- referee, host only

        void Publish(int ball, Ball state)
        {
            var k = Balls[ball];
            var n = new Node { Ball = ball, Id = 63 << 16 | (++_ids & 0xffff), Base = k.Last?.Id ?? 0, Tick = Tick, State = state, Sure = true, Rev = ++k.Rev };
            Relieve(k);
            k.HoldUntil = 0; k.Turned = false; k.Error = new Vec();
            Append(k, n);
            Show(k, n);
            Send(Wire.Node(_round, n), true);
        }

        /// A hit reported by another machine.
        void Claimed(Node n, Func<Slot, bool> owns)
        {
            var s = this[n.State.By]; var k = Balls[n.Ball];
            if (s == null || s.Mine || !owns(s)) return;
            int j = k.Nodes.FindIndex(x => x.Id == n.Base);
            bool fits = s.Alive && Running && j >= 0 && Math.Abs(n.Tick - Tick) < Patience && n.Tick >= k.Nodes[j].Tick && n.State.Stop > 0 && Open(k.Nodes[j], n) && Fair(k.Nodes[j].State, n);
            for (int i = j + 1; fits && i < k.Nodes.Count; i++) fits = k.Nodes[i].State.By >= 0 && (i > j + 1 || n.Tick < k.Nodes[i].Tick);       // the earlier one counts
            // Almost the same moment on two machines: nobody was first, both are pushed back.
            if (s.Alive && Running && j >= 0 && j + 1 < k.Nodes.Count && Math.Abs(n.Tick - Tick) < Patience && Fair(k.Nodes[j].State, n) && !(k.Nodes[j].State.By == s.Id && k.Nodes[j].State.Swing == n.State.Swing))
            {
                var o = k.Nodes[j + 1];
                bool alone = (o.State.By < 0 ? o.State.Mode == Mode.Lob : o.State.By != s.Id) && Math.Abs(o.Tick - n.Tick) <= T.ClashFrames;
                for (int i = j + 2; alone && i < k.Nodes.Count; i++) alone = k.Nodes[i].State.By == o.State.By && k.Nodes[i].State.Swing == o.State.Swing;      // only turned since then
                if (alone)
                {
                    ushort who = (ushort)(Ball.Bit(s.Id) | (o.State.By < 0 ? o.State.Taken : Ball.Bit(o.State.By)));
                    var b = k.Nodes[j].State; if (b.Mode != Mode.Lob && b.Mode != Mode.Fly) b.Dir = new Vec(1, 0);
                    Clashed(k, j + 1, Math.Max(o.Tick, n.Tick), Flight.Clash(b, o.State.Pos, who, T));
                    return;
                }
            }
            if (!fits)
            {
                Refused++; Sync(); return;
            }
            n.Sure = true; n.Rev = ++k.Rev;
            Insert(k, n, j + 1);
            Send(Wire.Node(_round, n), true);
        }

        /// Nobody may take the ball out of a stop. Its own hitter may still turn it.
        static bool Open(Node before, Node n) => before.State.By == n.State.By && before.State.Swing == n.State.Swing || n.Tick > before.Tick + before.State.Stop && (before.State.Taken & Ball.Bit(n.State.By)) == 0 || n.Tick > before.Tick + before.State.Stop + 2;

        /// Only rough: no faster than the rules allow.
        bool Fair(Ball before, Node n) => n.State.Speed <= Math.Max(Slowest(n.Tick), before.Speed * 2 + T.SpeedPerHit + T.PartialCharge) + 1 && n.State.Stop <= T.StopMax && Math.Abs(n.State.Pos.X) <= Arena.Half && n.State.Pos.Y >= 0 && n.State.Pos.Y <= Arena.Height;

        /// Somebody was struck. Another one may have hit the ball before that, wait for his message.
        void Suspect(Slot s, int ball, int from, int tick, Vec at)
            => _waiting.Add(new Waiting { Who = s, Ball = ball, Base = from, Tick = tick, Pos = at, Due = Tick + VerdictWait });

        void Judge()
        {
            for (int w = 0; w < _waiting.Count; w++)
            {
                var c = _waiting[w];
                if (c.Due > Tick) continue;
                _waiting.RemoveAt(w--);
                var k = Balls[c.Ball];
                int j = k.Nodes.FindIndex(x => x.Id == c.Base);
                if (!c.Who.Alive || j < 0 || j + 1 < k.Nodes.Count && (k.Nodes[j + 1].Tick <= c.Tick || k.Nodes[j + 1].State.By < 0)) { if (k.Struck == c.Who) Relieve(k); Refused++; continue; }
                var b = k.Nodes[j].State;
                if (b.By < 0 || b.By == c.Who.Id) continue;
                for (int i = j + 1; i < k.Nodes.Count; i++) Undo(k, k.Nodes[i]);
                k.Nodes.RemoveRange(j + 1, k.Nodes.Count - j - 1);
                var dir = new Vec(Math.Sign(c.Pos.X - b.Pos.X), 0);
                if (k.Struck == c.Who) dir = k.Now.Dir;
                var v = new Verdict { Player = c.Who.Id, By = b.By, Ball = (byte)c.Ball, Pos = c.Pos, Dir = dir, Speed = b.Speed };
                Publish(c.Ball, new Ball { By = -1, Pos = c.Pos });
                foreach (var o in Balls) if (!o.Active) o.NextAt = Tick + (int)T.NewBallAfter;      // whichever of them comes back
                Send(Wire.Out(_round, v), true);
                Out(v);
            }
        }

        int Wanted() => T.SecondBallFrom > 0 && Alive >= T.SecondBallFrom ? 2 : 1;

        void Manage()
        {
            if (Alive < 2) { if (Slots.Count > 1) foreach (var k in Balls) if (k.Active) { Stop(); break; } return; }
            int active = 0, want = Wanted();
            foreach (var k in Balls) if (k.Active) active++;
            for (int i = 0; i < MaxBalls && active < want; i++)
                if (!Balls[i].Active && Tick >= Balls[i].NextAt) { Publish(i, Ball.New(Arena.BallStart(i, want == 2), Slowest(Tick), 30)); active++; }
            if (active <= want) return;
            // One too many: the slower one goes, but only from a wall or the floor.
            int slow = Balls[0].Now.Speed <= Balls[1].Now.Speed ? 0 : 1;
            var b = Balls[slow];
            if (b.Struck == null && b.Now.Stop == 0 && (b.Now.Mode != Mode.Fly || b.Now.Pause > 0) && !_waiting.Exists(w => w.Ball == slow)) Publish(slow, new Ball { By = -1, Pos = b.Now.Pos });
        }
    }
}
