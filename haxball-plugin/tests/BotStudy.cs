using System;
using System.Collections.Generic;
using System.Linq;
using Scheibenkick.Core;

static partial class Tests
{
    /// Not a test: how much of the time the ball is in a corner, and how long at a stretch. Call with "ecken".
    static void CornerStudy()
    {
        foreach (int n in new[] { 2, 4, 8 }) { var r = Many(n, 200, p => { p[P.PlaySeconds] = 30; p[P.OvertimeSeconds] = 10; }); Console.WriteLine($"{n} Spieler, 30 s + 10 s: Verlaengerung {r.Count(x => x.Extra) / 2.0:0} %, " + Sum(r)); }
        foreach (int n in new[] { 2, 4, 6, 8 }) Console.WriteLine($"{n} Spieler: " + Corners(n, 60));
    }

    /// Corner: at most a quarter of the pitch length from the goal line and at most a quarter of the width from the side line.
    static string Corners(int players, int games) { var c = CornerTime(players, games); return $"Ball in der Ecke {c.share * 100:0} % der Zeit, laengste Zeit am Stueck: 90 % der Partien unter {c.long90:0.0} s, hoechstens {c.longest:0.0} s"; }

    static (double share, double long90, double longest) CornerTime(int players, int games)
    {
        var all = new List<double>(); long inside = 0, total = 0;
        System.Threading.Tasks.Parallel.For(0, games, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, g =>
        {
            var p = new Params(); var w = new World(p, Field.For(p, players)); for (int i = 0; i < players; i++) Add(w, 0, 0, i % 2);
            var bots = w.Bodies.Select((b, i) => new Bot(7000 + g * 100 + i)).ToArray(); var m = new Match(p); m.Start(w); int at = 0, most = 0, here = 0, n = 0;
            for (int s = 0; s < 60 * 200 && m.Phase != Phase.Over; s++)
            {
                for (int i = 0; i < bots.Length; i++) w.Bodies[i].In = bots[i].Think(w, m, w.Bodies[i]);
                m.Step(w); if (m.Phase != Phase.Play) { at = 0; continue; }
                n++; bool corner = Math.Abs(w.Ball.Pos.X) > w.Field.HalfLength / 2 && Math.Abs(w.Ball.Pos.Y) > w.Field.HalfWidth / 2;
                at = corner ? at + 1 : 0; if (corner) here++; most = Math.Max(most, at);
            }
            lock (all) { all.Add(most / 60.0); inside += here; total += n; }
        });
        all.Sort(); return (inside / (double)total, all[(int)(all.Count * 0.9)], all[all.Count - 1]);
    }
}
