using System;
using System.Collections.Generic;
using System.Linq;

namespace Pfeilhagel.Core
{
    /// Messages: what others tell us, and what we tell them.
    public sealed partial class World
    {
        /// From the machine that decides to the host. If that is the host himself, without a detour.
        void Tell(Note n) { n.Round = Round; if (Host) Judge(n, null); else Send(Wire.Event(n), true); }
        void All(Note n) { n.Round = Round; Send(Wire.Event(n), true); }

        /// <summary>owns: does the sender own this player? Nobody may speak for others, except the host.</summary>
        public void Receive(byte[] d, Func<Slot, bool> owns)
        {
            if (Wire.TryEvent(d, out var n))
            {
                if (!Host) { Obey(n); return; }
                var s = this[n.Who]; if (n.Round == Round && s != null && !s.Mine && owns(s)) Judge(n, s);
            }
            else if (Wire.TryState(d, out var state)) Take(state, owns);
            else if (!Host && Wire.TryStock(d, out byte round, _stock) && round == Round) Compare();
        }

        void SendState()
        {
            var g = new State { Round = Round, Phase = (byte)Phase, Seq = ++_seq, Time = (ushort)Math.Min(65535, Time), Total = (ushort)Math.Min(65535, Total / 60), Last = LastRound };
            foreach (var s in Slots)
            {
                if (!Host && !s.Mine) continue;
                var a = s.A; var q = new ArcherState { Id = s.Id, Pos = a.Pos, Vel = a.Vel, AimDir = a.AimDir, Arrows = (byte)s.Arrows, Bombs = (byte)s.Bombs, Face = a.Face, Score = (sbyte)M.Clamp(s.Score, -120, 120) };
                q[0] = a.Ground; q[1] = a.Duck; q[2] = a.Aim; q[3] = a.Hang; q[4] = a.Slide; q[5] = a.OnWall; q[6] = a.Dodge > 0; q[7] = s.Shield; q[8] = s.Alive; g.All.Add(q);
            }
            Send(Wire.Put(g), false);
        }

        void Take(State g, Func<Slot, bool> owns)
        {
            if (g.Round != Round) return;
            if (!Host)
            {
                if (_anySeen && (short)(g.Seq - _seen) <= 0) return;
                _seen = g.Seq; _anySeen = true;
                var phase = (Phases)g.Phase; Total = g.Total * 60; LastRound = g.Last;
                if (phase != Phase || Math.Abs(g.Time - Time) > 15) Time = g.Time;      // small differences are only the way through the net
                Enter(phase);
            }
            foreach (var q in g.All)
            {
                var s = this[q.Id]; if (s == null) continue;
                if (!Host) s.Score = q.Score;
                if (s.Mine || Host && !owns(s)) continue;
                s.Silent = 0; s.Known = true; if (!Host) { s.Arrows = q.Arrows; s.Bombs = q.Bombs; }     // the host keeps his own books, see Judge
                s.A.Pos = q.Pos; s.A.Vel = q.Vel; s.A.Face = q.Face; s.A.AimDir = q.AimDir; s.A.Ground = q[0]; s.A.Duck = q[1]; s.A.Aim = q[2]; s.A.Hang = q[3]; s.A.Slide = q[4]; s.A.OnWall = q[5];
                bool was = s.A.Dodge > 0; s.A.Dodge = q[6] ? Math.Max(1, s.A.Dodge) : 0; if (!was && q[6]) Happen(What.Dodged, s);
            }
        }

        void Enter(Phases phase)
        {
            if (phase == Phase) return;
            Phase = phase;
            var w = phase == Phases.Fight ? What.Fight : phase == Phases.Outro ? What.RoundEnds : phase == Phases.Table ? What.Table : phase == Phases.Over ? What.Over : (What?)null;
            if (w != null) Happen(w.Value, null);
        }

        // ---------------------------------------------------------------- guest

        void Obey(Note n)
        {
            if (n.Kind == Ev.Round) { NewRound(n); return; }
            if (n.Round != Round) return;
            var s = this[n.Who]; var a = Find(n.Key); bool mine = s != null && s.Mine;
            switch (n.Kind)
            {
                case Ev.Place: Place(n); break;
                case Ev.Shoot: if (!mine) Begin(n, false); break;
                case Ev.Bend: if (!mine && a != null && !a.Loose) a.Rebend(n.A, Level, P); break;
                case Ev.Caught: if (!mine) Caught(n); break;
                case Ev.Died:
                    if (mine && !s.Alive) { if (n.A == 0) break; Undo(s); }        // the host saw it differently: his version counts
                    Fall(n); break;
                case Ev.Picked: PickUp(n); break;
                case Ev.PodIn: Pods.Add(new Pod { Key = n.Key, Pos = n.Pos, Seed = (Seed)n.X }); Events.Enqueue(new Happened { Kind = What.PodIn, Pos = n.Pos, Seed = (Seed)n.X }); break;
                case Ev.PodOpen: OpenPod(n); break;
                case Ev.ShieldGone: ShieldGone(n); break;
                case Ev.Deny:
                    if (!mine) break; if (n.X == 2) { if (a != null) Drop(a); break; }              // he was already dead when he shot
                    _gone.Remove(n.Key); if (s.Alive) { if (n.X == 1 && s.Bombs > 0) s.Bombs--; else if (n.X == 0 && s.Arrows > 0) s.Arrows--; else s.Debt++; } break;
            }
        }

        void Undo(Slot s) { Arrows.RemoveAll(x => x.Key >> 16 == s.Id && (x.Key & 0x8000) != 0); s.Alive = true; s.Deaths--; }

        void Caught(Note n)
        {
            var a = Find(n.Key); if (a != null) Drop(a);
            Events.Enqueue(new Happened { Kind = What.Caught, Who = n.Who, By = n.By, Pos = n.Pos, Angle = a?.Angle ?? 0, Bomb = n.Y != 0 });
        }

        void PickUp(Note n)
        {
            var a = Find(n.Key); if (a != null) Drop(a); else _gone[n.Key] = _step;
            var s = this[n.Who]; if (s == null) return;
            if (s.Mine) { if (s.Alive) Gain(s, n.X != 0); }
            Happen(What.Picked, s);
        }

        void OpenPod(Note n)
        {
            Pods.RemoveAll(p => p.Key == n.Key); var s = this[n.Who]; if (s == null) return;
            var seed = (Seed)n.X;
            if (seed == Seed.Shield) s.Shield = s.Alive; else if (s.Mine && s.Alive) for (int i = 0; i < 2; i++) Gain(s, seed == Seed.Bombs);
            Events.Enqueue(new Happened { Kind = What.PodOpen, Who = s.Id, Pos = n.Pos, Seed = seed });
        }

        void SendStock()
        {
            _stock.Clear();
            foreach (var a in Arrows) if (a.Stuck) _stock.Add(new Stocked { Key = a.Key, Pos = a.Pos, Angle = a.Angle, Bomb = a.Bomb, Owner = a.Owner });
            Send(Wire.Stock(Round, _stock), true);
        }

        /// <summary>Once a second the host lists all arrows that are lying about. Whatever went apart is put right again.</summary>
        void Compare()
        {
            for (int i = Arrows.Count - 1; i >= 0; i--) { var a = Arrows[i]; if (a.Stuck && a.StuckFor > 60 && !_stock.Any(x => x.Key == a.Key)) Drop(a); }
            foreach (var x in _stock)
            {
                var a = Find(x.Key);
                if (a == null) { if (!_gone.TryGetValue(x.Key, out int when) || _step - when > 60) Arrows.Add(new Arrow { Key = x.Key, Owner = x.Owner, Pos = x.Pos, Before = x.Pos, Angle = x.Angle, Bomb = x.Bomb, Stuck = true }); }
                else if (a.Stuck && Level.Delta(a.Pos, x.Pos).Length > 0.05f) { a.Pos = a.Before = x.Pos; a.Angle = x.Angle; }
            }
        }

        // ---------------------------------------------------------------- a round begins, on every machine

        void NewRound(Note n)
        {
            Round = n.Round; Level = Levels.All[n.X % Levels.All.Length]; LastRound = n.Y != 0; Arrows.Clear(); Pods.Clear(); _gone.Clear(); Time = 0; Phase = Phases.Intro; _anySeen = false;
            foreach (var s in Slots) { s.Alive = false; s.Hit = null; s.Shield = false; s.Arrows = s.Bombs = s.Debt = 0; s.Silent = 0; s.LastStomp = -99; }
            Happen(What.RoundBegins, null);
        }

        void Place(Note n)
        {
            var s = this[n.Who]; if (s == null) return;
            s.A = new Archer(n.Pos, n.Pos.X < Level.W / 2f ? 1 : -1); s.Alive = true; s.Arrows = n.X; s.Shield = n.Y != 0; for (int i = 0; i < 32; i++) s.Past[i] = n.Pos;
        }
    }
}
