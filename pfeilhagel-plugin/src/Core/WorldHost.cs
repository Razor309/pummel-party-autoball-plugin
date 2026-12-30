using System;
using System.Collections.Generic;
using System.Linq;

namespace Pfeilhagel.Core
{
    /// The host: referee, rounds, points, pods.
    public sealed partial class World
    {
        readonly List<int> _order = new List<int>(); readonly List<(int at, Vec pos, Seed seed)> _pods = new List<(int, Vec, Seed)>(); int _podKey;
        const int Silence = 60;                          // whoever says nothing for so long is decided about by the host

        /// <summary>from: the player of another machine who says this, null = decided here.</summary>
        void Judge(Note n, Slot from)
        {
            var s = this[n.Who]; if (s == null) return; var a = Find(n.Key); bool other = from != null;
            switch (n.Kind)
            {
                case Ev.Shoot: if (other) { if (n.Key >> 16 != s.Id) return; if (!s.Alive) { All(new Note { Kind = Ev.Deny, Who = s.Id, Key = n.Key, X = 2 }); return; } n.X &= 7; if (n.Y != 0) s.Bombs = Math.Max(0, s.Bombs - 1); else s.Arrows = Math.Max(0, s.Arrows - 1); Begin(n, false); } All(n); break;
                case Ev.Bend: if (other) { if (a == null || a.Owner != s.Id || a.Loose) return; n.A = M.Clamp(n.A, -P[Core.P.AssistDegrees], P[Core.P.AssistDegrees]); a.Rebend(n.A, Level, P); } All(n); break;
                case Ev.Caught:
                    if (other)
                    {
                        if (a == null || !s.Alive) { All(new Note { Kind = Ev.Deny, Who = s.Id, Key = n.Key, X = n.Y }); return; }      // somebody else already has it
                        n.Y = (byte)(a.Bomb ? 1 : 0); if (a.Bomb) s.Bombs++; else s.Arrows++; Caught(n);
                    }
                    All(n); break;
                case Ev.ShieldGone: if (other) { if (!s.Shield) return; ShieldGone(n); } All(n); break;
                case Ev.Stomp:
                    var v = this[n.By]; if (v == null || !v.Alive || v == s || Phase != Phases.Fight || !(s.Alive || other)) return;
                    if (other && !Near(v, n.Pos)) return;
                    if (v.Shield) { var g = new Note { Kind = Ev.ShieldGone, Who = v.Id, By = s.Id, Pos = n.Pos }; ShieldGone(g); All(g); }
                    else Die(v, Cause.Stomp, s.Id, null);
                    break;
                case Ev.Died:
                    if (!s.Alive || Phase != Phases.Fight && Phase != Phases.Outro) return;
                    bool lost = n.Key != 0 && a == null; if (lost) n.Key = 0;
                    // What he had is in the host's books: shots, catches and pick-ups arrive safely and in order, so they are always right.
                    byte had = (byte)(Math.Min(15, s.Arrows) | Math.Min(15, s.Bombs) << 4); bool differs = had != n.X; n.X = had;
                    n.A = !other || lost || differs ? 1 : 0;                                    // 1 = his own machine must do it again our way
                    Fall(n); All(n);
                    if (n.By == n.Who || this[n.By] == null) s.Score--; else { this[n.By].Score++; this[n.By].Kills++; }
                    break;
            }
        }

        /// Was this head there at some time in the last half second?
        bool Near(Slot v, Vec feet) { foreach (var p in v.Past) { var d = Level.Delta(p, feet); if (Math.Abs(d.X) < 1.3f && d.Y > 0.2f && d.Y < 2.4f) return true; } return false; }

        void Referee()
        {
            foreach (var s in Slots)
            {
                if (!s.Alive) continue; float half = P[Core.P.BodyWidth] / 2 + 0.35f, h = s.A.Height(P);
                if (s.Quiver < (int)P[Core.P.MaxArrows])
                    foreach (var a in Arrows)
                    {
                        if (!a.Stuck || a.StuckFor < 6) continue;
                        var d = Level.Delta(s.A.Pos, a.Pos); if (Math.Abs(d.X) > half || d.Y < -0.35f || d.Y > h + 0.45f) continue;
                        var n = new Note { Kind = Ev.Picked, Who = s.Id, Key = a.Key, X = (byte)(a.Bomb ? 1 : 0) }; PickUp(n); All(n);
                        if (!s.Mine) { if (a.Bomb) s.Bombs++; else s.Arrows++; }
                        break;
                    }
                foreach (var p in Pods)
                {
                    var d = Level.Delta(s.A.Pos, p.Pos); if (p.Age < 20 || Math.Abs(d.X) > half + 0.3f || d.Y < -0.9f || d.Y > h) continue;
                    var n = new Note { Kind = Ev.PodOpen, Who = s.Id, Key = p.Key, X = (byte)p.Seed, Pos = p.Pos }; OpenPod(n); All(n); if (!s.Mine) { if (p.Seed == Seed.Arrows) s.Arrows += 2; else if (p.Seed == Seed.Bombs) s.Bombs += 2; } break;
                }
            }
            // A machine that no longer answers must not make its figure immortal.
            foreach (var s in Slots.ToArray())
            {
                if (!s.Alive || s.Mine || s.Silent < Silence) continue;
                var a = Arrows.FirstOrDefault(x => !x.Loose && !x.Stuck && x.Owner != s.Id && x.Touches(s.A, P));
                if (a != null) Die(s, Cause.Arrow, a.Owner, a); else if (InFrost(s.A.Pos.X)) Die(s, Cause.Frost, s.Id, null);
            }
            for (int i = _pods.Count - 1; i >= 0; i--)
                if (Time >= _pods[i].at)
                {
                    var n = new Note { Kind = Ev.PodIn, Key = ++_podKey, Pos = _pods[i].pos, X = (byte)_pods[i].seed }; _pods.RemoveAt(i);
                    Pods.Add(new Pod { Key = n.Key, Pos = n.Pos, Seed = (Seed)n.X }); Events.Enqueue(new Happened { Kind = What.PodIn, Pos = n.Pos, Seed = (Seed)n.X }); All(n);
                }
        }

        // ---------------------------------------------------------------- rounds

        /// <summary>Everybody is there, the game begins.</summary>
        public void Start() { if (!Host) return; foreach (var s in Slots) s.Score = s.Kills = s.Deaths = 0; Total = 0; Round = 0; LastRound = false; _order.Clear(); BeginRound(); }

        void RunMatch()
        {
            if (Phase == Phases.Waiting || Phase == Phases.Over) { Time++; return; }
            Time++; Total++;
            switch (Phase)
            {
                case Phases.Intro: if (Time >= P.Steps(Core.P.IntroTime)) { Time = 0; Enter(Phases.Fight); } break;
                case Phases.Fight: if (Alive <= (Slots.Count > 1 ? 1 : 0)) { Time = 0; Enter(Phases.Outro); } break;
                case Phases.Outro: if (Time >= P.Steps(Core.P.OutroTime)) { Time = 0; Enter(Phases.Table); } break;
                case Phases.Table: if (Time >= P.Steps(Core.P.TableTime)) { Time = 0; if (LastRound || Total >= P.Steps(Core.P.PlaySeconds)) Enter(Phases.Over); else BeginRound(); } break;
            }
        }

        void BeginRound()
        {
            if (_order.Count == 0) { int before = Array.IndexOf(Levels.All, Level); _order.AddRange(Enumerable.Range(0, Levels.All.Length).OrderBy(x => _rnd.Next())); if (_order.Count > 1 && _order[0] == before && Round > 0) _order.Reverse(); }
            var n = new Note { Kind = Ev.Round, X = (byte)_order[0], Y = (byte)(Total >= P.Steps(Core.P.LastRoundFrom) ? 1 : 0), Round = (byte)(Round + 1) }; _order.RemoveAt(0);
            NewRound(n); All(n);

            var places = Spread(Slots.Count); int best = Slots.Count == 0 ? 0 : Slots.Max(s => s.Score); bool fair = P[Core.P.ShieldBehind] > 0;
            for (int i = 0; i < Slots.Count; i++)
            {
                var s = Slots[i]; bool leads = fair && s.Score == best && Slots.Any(o => o.Score < best) && best > 0, behind = fair && best - s.Score >= P[Core.P.ShieldBehind];
                var q = new Note { Kind = Ev.Place, Who = s.Id, Pos = places[i], X = (byte)(leads ? Math.Min(P[Core.P.LeaderArrows], P[Core.P.StartArrows]) : P[Core.P.StartArrows]), Y = (byte)(behind ? 1 : 0) }; Place(q); All(q);
            }

            _pods.Clear(); if (P[Core.P.Pods] < 0.5f || Level.Pods.Length == 0) return;
            float[] chance = Slots.Count <= 2 ? new[] { 0.9f, 0.9f, 0.2f, 0.1f } : Slots.Count <= 4 ? new[] { 0.9f, 0.9f, 0.5f, 0.2f, 0.1f } : Slots.Count <= 6 ? new[] { 0.9f, 0.9f, 0.9f, 0.4f, 0.2f } : new[] { 0.9f, 0.9f, 0.9f, 0.9f, 0.4f, 0.2f, 0.1f };
            var free = Level.Pods.OrderBy(x => _rnd.Next()).ToList(); int count = 0;
            foreach (float c in chance)
            {
                if (free.Count == 0 || _rnd.NextDouble() > c) continue;
                double r = _rnd.NextDouble(); _pods.Add((60 + 60 * count++, free[0], r < 0.6 ? Seed.Arrows : r < 0.8 ? Seed.Shield : Seed.Bombs)); free.RemoveAt(0);
            }
        }

        /// Places far apart from each other, different ones every time.
        List<Vec> Spread(int n)
        {
            var left = Level.Spawns.OrderBy(x => _rnd.Next()).ToList(); var take = new List<Vec>();
            while (take.Count < n)
            {
                if (left.Count == 0) left.AddRange(Level.Spawns);
                var best = take.Count == 0 ? left[0] : left.OrderByDescending(x => take.Min(t => Level.Delta(t, x).Length)).First(); take.Add(best); left.Remove(best);
            }
            return take.OrderBy(x => _rnd.Next()).ToList();
        }
    }
}
