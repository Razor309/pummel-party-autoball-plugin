using System;
using System.Collections.Generic;

namespace Pfeilhagel.Core
{
    public struct Edge { public int To, Cost; public bool Wraps; public sbyte Dir; public byte Kind, Hold, From, Until; }

    /// <summary>All places to stand in a house and how to get from one to the next. Nothing is guessed: every jump is tried out with the real movement.</summary>
    public sealed class Ways
    {
        public const byte Walk = 0, Leap = 1, Drop = 2, Off = 3;
        public readonly Level L; public readonly List<Vec> Places = new List<Vec>(); public readonly List<Edge>[] Edges; readonly int[] _at = new int[Level.W * Level.H];
        static readonly Dictionary<Level, Ways> Known = new Dictionary<Level, Ways>();

        public static Ways Of(Level l, Params p) { lock (Known) { if (!Known.TryGetValue(l, out var w)) Known[l] = w = new Ways(l, p); return w; } }

        public Ways(Level l, Params p)
        {
            L = l;
            for (int i = 0; i < _at.Length; i++) _at[i] = -1;
            for (int y = 0; y < Level.H; y++) for (int x = 0; x < Level.W; x++)
                if (l.Floor(x, y) && !l.Solid(x, y) && !l.Solid(x, y + 1)) { _at[y * Level.W + x] = Places.Count; Places.Add(new Vec(x + 0.5f, y)); }
            Edges = new List<Edge>[Places.Count];
            for (int i = 0; i < Edges.Length; i++) { Edges[i] = new List<Edge>(); Explore(i, p); }
        }

        /// Place under the feet, also when standing half over an edge. -1 = none.
        public int At(Vec feet)
        {
            int y = (int)Math.Round(feet.Y), x = M.Floor(feet.X); int a = Look(x, y); if (a >= 0) return a;
            int side = feet.X - x > 0.5f ? 1 : -1; a = Look(x + side, y); return a >= 0 ? a : Look(x - side, y);
        }
        int Look(int x, int y) => _at[M.Mod(y, Level.H) * Level.W + M.Mod(x, Level.W)];

        void Explore(int i, Params p)
        {
            var at = Places[i]; int x = M.Floor(at.X), y = M.Floor(at.Y);
            for (int d = -1; d <= 1; d += 2)
            {
                int n = Look(x + d, y);
                if (n >= 0) Keep(i, new Edge { To = n, Cost = 7, Kind = Walk, Dir = (sbyte)d, Wraps = x + d < 0 || x + d >= Level.W });
                else if (!L.Solid(x + d, y)) foreach (byte until in new byte[] { 8, 14, 255 }) Try(i, new Edge { Kind = Off, Dir = (sbyte)d, Until = until }, p);
                foreach (byte hold in new byte[] { 5, 255 }) foreach (var (from, until) in new (byte, byte)[] { (0, 255), (0, 10), (0, 20), (12, 255), (12, 26) })
                    Try(i, new Edge { Kind = Leap, Dir = (sbyte)d, Hold = hold, From = from, Until = until }, p);
            }
            Try(i, new Edge { Kind = Leap, Hold = 255 }, p); if (L.Tile(x, y - 1) == 2) Try(i, new Edge { Kind = Drop }, p);
        }

        /// <summary>The buttons for step f of this way.</summary>
        public static Input Play(in Edge e, int f, in Archer a)
        {
            var i = new Input();
            if (e.Kind == Drop) { i.Y = (sbyte)(f < 6 ? -1 : 0); i.Jump = f > 0 && f < 4; return i; }
            i.X = f >= e.From && f < e.Until ? e.Dir : (sbyte)0; i.Jump = e.Kind == Leap && f < e.Hold;
            if (a.Hang) { i.X = a.Face; i.Jump = f % 8 >= 4; }
            return i;
        }

        void Try(int i, Edge e, Params p)
        {
            var a = new Archer(Places[i], 1); bool left = false; Vec way = new Vec(), last = a.Pos;
            for (int f = 0; f < 110; f++)
            {
                a.Step(Play(e, f, a), L, p); way += Level.Delta(last, a.Pos); last = a.Pos;
                if (!a.Ground) left = true;
                if (!left || !a.Ground) continue;
                int to = At(a.Pos); if (to < 0 || to == i) return;
                e.To = to; e.Cost = f + 8;
                var end = Places[i] + way; e.Wraps = end.X < 0 || end.X >= Level.W || end.Y < 0 || end.Y >= Level.H; Keep(i, e); return;
            }
        }

        void Keep(int i, Edge e)
        {
            var list = Edges[i];
            for (int k = 0; k < list.Count; k++) if (list[k].To == e.To) { if (e.Cost < list[k].Cost) list[k] = e; return; }
            list.Add(e);
        }

        /// <summary>Cost to every place, and the first way to take on the route there. frost: do not cross the edge, stay in the middle.</summary>
        public void Route(int from, float frost, int[] cost, int[] back)
        {
            int n = Places.Count; var done = new bool[n]; for (int i = 0; i < n; i++) { cost[i] = int.MaxValue; back[i] = -1; }
            cost[from] = 0;
            for (; ; )
            {
                int at = -1; for (int i = 0; i < n; i++) if (!done[i] && cost[i] < int.MaxValue && (at < 0 || cost[i] < cost[at])) at = i;
                if (at < 0) return; done[at] = true;
                foreach (var e in Edges[at])
                {
                    if (frost > 0 && e.Wraps) continue;
                    float x = Places[e.To].X; int c = cost[at] + e.Cost + (x < frost + 1 || x > Level.W - frost - 1 ? 60 : 0);
                    if (c < cost[e.To]) { cost[e.To] = c; back[e.To] = at; }
                }
            }
        }

        public Edge First(int from, int to, int[] back) { while (back[to] != from) to = back[to]; foreach (var e in Edges[from]) if (e.To == to) return e; return default; }
    }
}
