using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Farbflucht.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static partial class Tests
{
    static readonly Track Course = Track.Stadtrand();
    static int _failed;
    static void Check(bool ok, string what) { if (!ok) { System.Threading.Interlocked.Increment(ref _failed); Console.WriteLine("    FEHLER: " + what); } }
    static void Near(double got, double want, double tol, string what) => Check(Math.Abs(got - want) <= tol, $"{what}: {got:0.000}, erwartet {want:0.000} +- {tol:0.000}");
    static void Say(string what) => Console.WriteLine("        " + what);
    static Params With(params (P, double)[] v) { var p = new Params(); foreach (var (k, x) in v) p[k] = x; return p; }

    static int Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; if (a.Length > 1 && a[0] == "bild") return Preview.Run(a[1]); if (a.Length > 1 && a[0] == "ton") return Listening.Run(a[1]);
        foreach (var t in new Action[] { SameAsScript, ColourClock, Jumping, Doors, Picture, EdgeCut, Marks, Sounds, Hearing, Escapes, Placement, SlapMoves, SlapHits, SlapBots, SlapOnline, Flow, FlowEndings, Messages, OnlineRaces, OnlineTrouble, FallReasons, SharedMachines, Outages, BotRaces, BotCost })
        {
            if (a.Length > 0 && !a.Contains(t.Method.Name) && !(a[0] == "rest" && t != BotRaces && t != BotCost && t != OnlineRaces && t != Hearing && t != Outages)) continue;
            int before = _failed; var w = Stopwatch.StartNew();
            try { t(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME " + e); }
            Console.WriteLine($"{(_failed == before ? "ok      " : "FEHLER  ")}{t.Method.Name} ({w.Elapsed.TotalSeconds:0.0} s)");
        }
        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    // ---- step 1: the core against the script of the concept

    static void SameAsScript()
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "vergleich", "bahnen.txt"));
        var f = lines[0].Split(' ').Skip(1).ToArray();
        Check(f.Length == 5 * Course.Parts.Length, $"Strecke hat {Course.Parts.Length} Teile, Skript {f.Length / 5}");
        for (int i = 0; i < Course.Parts.Length; i++)
        {
            var q = Course.Parts[i]; var n = f.Skip(5 * i).Take(4).Select(double.Parse).ToArray();
            Check(Math.Abs(q.X0 - n[0]) + Math.Abs(q.X1 - n[1]) + Math.Abs(q.Y0 - n[2]) + Math.Abs(q.Y1 - n[3]) < 1e-9 && "GLOBK"[(int)q.Hue] == f[5 * i + 4][0], "Teil " + i + " weicht ab");
        }
        var sim = new Sim(Course, With((P.JumpBuffer, 0), (P.JumpSpeed, 22), (P.Kink, 0))); double worst = 0; int compared = 0, dead = 0;
        foreach (var line in lines.Skip(1))
        {
            var c = line.Split(' '); int k0 = int.Parse(c[1]); double left = double.Parse(c[4]); string keys = c[5]; int at = 6;
            var r = new Runner { X = double.Parse(c[2]), Y = double.Parse(c[3]), Grounded = true, Alive = true, LastGround = k0 / 60.0, Wanted = -9 };
            for (int q = 0; q < keys.Length; q++)
            {
                double t = (k0 + q) / 60.0; int k = keys[q] - '0';
                if (r.Alive) { sim.Step(ref r, k % 3 - 1, k >= 3, t, Front.At(t, sim.Par), left); if (r.Alive) left = sim.Follow(left, r.X); }
                if (q % 6 != 5) continue;
                double off = Math.Max(Math.Abs(r.X - double.Parse(c[at])), Math.Abs(r.Y - double.Parse(c[at + 1])));
                bool same = r.Grounded == (double.Parse(c[at + 2]) > 0) && r.Alive == (double.Parse(c[at + 3]) > 0); at += 4; compared++;
                worst = Math.Max(worst, off);
                if (off > 1e-6 || !same) { Check(false, $"Bahn ab x {c[2]}, Schritt {q}: Abstand {off:0.0000}, Zustand gleich: {same}"); break; }
            }
            if (!r.Alive) dead++;
        }
        Say($"{lines.Length - 1} Bahnen zu 3 s, {compared} Vergleiche, groesster Abstand {worst:0.0e+0}, {dead} davon mit Sturz oder Rand");
        Check(dead > 40 && dead < lines.Length - 41, "Vergleich deckt Leben und Ausscheiden nicht beide ab");
    }

    static void ColourClock()
    {
        var p = new Params();
        Near(Front.At(.11, p).Share, .11, 1e-9, "halb hervorgeschaut"); Near(Front.At(.22, p).Share, .22, 1e-9, "ganz hervorgeschaut");
        Near(Front.At(.52, p).Share, .10, 1e-9, "zurueckgezogen"); Near(Front.At(.72, p).Share, .55, 1e-9, "halb durchgefegt"); Check(Front.At(.93, p).Share > 1, "nach 0,92 s ist das ganze Bild neu");
        Check(Front.At(0, p).Old == Hue.Green && Front.At(0, p).New == Hue.Purple, "Runde beginnt nicht mit Gruen");
        Check(Front.At(1.7, p).New == Hue.Orange && Front.At(3.3, p).New == Hue.Blue && Front.At(4.9, p).New == Hue.Green, "Reihenfolge der Farben");
        var f = Front.At(.22, p); Check(f.At(100 + .21 * Sim.Width, 5.5, 100) == Hue.Purple && f.At(100 + .23 * Sim.Width, 5.5, 100) == Hue.Green, "Kante liegt falsch");
        f = Front.At(.22, With((P.PeekOpens, 0))); Check(f.At(100.1, 5.5, 100) == Hue.Green && f.Share > .2, "Schalter: beim Hervorschauen noch fest");
        f = Front.At(.72, With((P.PeekOpens, 0))); Check(f.At(110, 5.5, 100) == Hue.Purple, "Schalter: beim Durchfegen weg");
    }

    // ---- movement

    static double Top(Sim sim, params int[] presses)
    {
        var r = Runner.InBox(0, 0); r.X = 9; double top = 0;
        for (int q = 0; q < 90; q++) { sim.Step(ref r, 0, presses.Contains(q), q / 60.0, Front.Waiting, 0); top = Math.Max(top, r.Y); }
        Check(r.Grounded && r.Y == 0, "landet wieder"); return top;
    }

    static void Jumping()
    {
        var sim = new Sim(Course, new Params());
        Near(Top(sim, 0), 2.55, .06, "einfacher Sprung"); Near(Top(sim, 0, 14), 5.1, .12, "Doppelsprung"); Near(Top(sim, 0, 14, 28), Top(sim, 0, 14), 1e-9, "kein dritter Sprung");
        Say($"Sprung {Top(sim, 0):0.00} E, doppelt {Top(sim, 0, 14):0.00} E");
        var soft = new Sim(Course, With((P.Gravity, 60), (P.JumpSpeed, 18.2))); Near(Top(soft, 0), Top(sim, 0), .15, "weicher Sprung ist gleich hoch");
        // Pressed too early: counts within 0.1 s, not before.
        foreach (var (early, jumps) in new[] { (5, true), (8, false) })
        {
            int land = 0; var r = Runner.InBox(0, 0); r.X = 9;
            for (int q = 0; q < 90; q++) { sim.Step(ref r, 0, q == 0 || q == 14, q / 60.0, Front.Waiting, 0); if (q > 0 && r.Grounded) { land = q; break; } }
            r = Runner.InBox(0, 0); r.X = 9; double after = 0;
            for (int q = 0; q < land + 20; q++) { sim.Step(ref r, 0, q == 0 || q == 14 || q == land + 1 - early, q / 60.0, Front.Waiting, 0); if (q > land) after = Math.Max(after, r.Y); }
            Check(after > 1 == jumps, $"{early} Schritte zu frueh gedrueckt: Sprung {after > 1}, erwartet {jumps}");
        }
        // Over the edge of the last upper bar of the grid: 0.2 s later both jumps are still there.
        foreach (var (wait, both) in new[] { (10, true), (16, false) })
        {
            var r = new Runner { X = 80.5, Y = 5.6, Grounded = true, Alive = true, Wanted = -9 }; int off = -1, jumps = 0;
            for (int q = 0; q < 60 && jumps == 0; q++) { bool j = off >= 0 && q == off + wait; sim.Step(ref r, 1, j, q / 60.0, new Front { Old = Hue.Blue, New = Hue.Blue }, 60); if (off < 0 && !r.Grounded) off = q; if (j) jumps = r.Jumps; }
            Check(jumps == (both ? 1 : 2), $"{wait} Schritte nach der Kante: {jumps} Spruenge verbraucht");
        }
    }

    static void Doors()
    {
        // First pillar: green below. With a green background one walks through, with an orange one it is a wall.
        var sim = new Sim(Course, new Params());
        foreach (var (hue, open) in new[] { (Hue.Green, true), (Hue.Orange, false) })
        {
            var r = new Runner { X = 32, Y = 0, Grounded = true, Alive = true, Wanted = -9 }; var f = new Front { Old = hue, New = hue };
            for (int q = 0; q < 60; q++) sim.Step(ref r, 1, false, q / 60.0, f, 20);
            Check(r.X > 37 == open, $"Tuer bei {hue}: x {r.X:0.0}"); if (!open) Near(r.X, 35 - Sim.Half, .2, "steht vor der Tuer");
        }
        // Caught inside when the colour goes: not stuck, one can walk out.
        var c = new Runner { X = 35.6, Y = 0, Grounded = true, Alive = true, Wanted = -9 }; var o = new Front { Old = Hue.Orange, New = Hue.Orange };
        for (int q = 0; q < 30; q++) sim.Step(ref c, 1, false, q / 60.0, o, 20);
        Check(c.X > 37, "steckt in der Tuer fest");
        // Standing on a bar whose colour comes: falls.
        c = new Runner { X = 14, Y = 2.8, Grounded = true, Alive = true, Wanted = -9 }; for (int q = 0; q < 30; q++) sim.Step(ref c, 0, false, q / 60.0, o, 0);
        Near(c.Y, 0, 1e-9, "faellt vom verschwundenen Balken auf den Boden");
    }

    static void Picture()
    {
        var sim = new Sim(Course, new Params());
        Near(sim.Follow(0, 10), 0, 0, "steht, solange der Vorderste links ist"); Near(sim.Follow(10, 5), 10, 0, "laeuft nie zurueck");
        Near(sim.Follow(10, 60) - 10, 7.8 / 60, 1e-9, "Hoechsttempo"); Near(sim.Follow(141.99, 175), 142, 1e-9, "haelt am Ende");
        // Far behind the left edge one is out, close behind it not yet.
        var r = new Runner { X = 20, Y = 0, Grounded = true, Alive = true, Wanted = -9 };
        var a = r; sim.Step(ref a, 0, false, 0, Front.Waiting, 23.4); Check(a.Alive, "3,4 E hinter dem Rand noch dabei");
        a = r; sim.Step(ref a, 0, false, 0, Front.Waiting, 23.6); Check(!a.Alive, "3,6 E hinter dem Rand raus");
        // Nobody runs out of the picture on the right.
        a = r; double left = 0; for (int q = 0; q < 200; q++) { sim.Step(ref a, 1, false, q / 60.0, Front.Waiting, left); Check(a.X <= left + Sim.Width, "rechts aus dem Bild"); }
    }

    /// From every coloured bar there is a way out when its colour comes, even with slow reactions.
    static void Escapes()
    {
        var sim = new Sim(Course, new Params());
        foreach (double place in new[] { .35, .62, .12 }) foreach (double react in new[] { .2, .4 })
        {
            int bars = 0, stuck = 0; double worst = 1; var gate = new object();
            Parallel.ForEach(Course.Parts.Where(q => q.Hue != Hue.Black && q.X1 - q.X0 >= 1.5), bar =>
            {
                var rnd = new Random((int)(bar.X0 * 10)); double t0 = ((int)bar.Hue + 3) % 4 * 1.62 + 4 * 1.62, left = Math.Max(0, Math.Min((bar.X0 + bar.X1) / 2 - place * Sim.Width, Course.End - Sim.Width)), least = 1;
                for (int s = 0; s < 5; s++)
                {
                    int good = 0; const int tries = 600;
                    for (int n = 0; n < tries; n++)
                    {
                        var r = new Runner { X = bar.X0 + .2 + s * (bar.X1 - bar.X0 - .4) / 4, Y = bar.Y1, Grounded = true, Alive = true, LastGround = t0, Wanted = -9 };
                        int d0 = rnd.Next(3) - 1, d1 = rnd.Next(3) - 1, d2 = rnd.Next(3) - 1; double c1 = react + rnd.NextDouble() * (1.1 - react), c2 = c1 + .05 + .55 * rnd.NextDouble();
                        int j1 = (int)((react + rnd.NextDouble() * (1 - react)) * 60), j2 = rnd.NextDouble() < .35 ? 999 : j1 + (int)((.08 + .42 * rnd.NextDouble()) * 60); bool ok = false;
                        for (int q = 0; q < 96 && r.Alive; q++)
                        {
                            double a = q / 60.0; sim.Step(ref r, a < react ? 0 : a < c1 ? d0 : a < c2 ? d1 : d2, q == j1 || q == j2, t0 + a, Front.At(t0 + a, sim.Par), left);
                            ok |= r.Grounded && r.Alive && !(Math.Abs(r.Y - bar.Y1) < .05 && r.X > bar.X0 - .4 && r.X < bar.X1 + .4);
                        }
                        if (ok && r.Alive) good++;
                    }
                    least = Math.Min(least, good / (double)tries);
                }
                lock (gate) { bars++; if (least == 0) stuck++; worst = Math.Min(worst, least); }
            });
            Say($"Bildstelle {place:0.00}, Reaktion {react:0.0} s: {bars - stuck} von {bars} Balken mit Ausweg, schlechteste Quote {worst:0.000}");
            Check(bars == 28, "28 bunte Balken erwartet"); if (place > .3) Check(stuck == 0, "Balken ohne Ausweg");
        }
    }

    static void Placement()
    {
        double bar = new Params()[P.BarShare];
        foreach (double aspect in new[] { 4 / 3.0, 1.6, 16 / 9.0, 1.92, 21 / 9.0, 32 / 9.0 })
        {
            Layout.View(aspect, bar, out double half, out double middle); double low = middle - half, high = middle + half;
            Near(-low / (2 * half), bar, 1e-9, "Boden liegt ueber der Leiste"); Check(high >= Track.BoxFloor(7) + 2.1 - 1e-9, $"oberste Box bei {aspect:0.00} abgeschnitten: Bild bis {high:0.0}");
            Check(2 * half * aspect >= Sim.Width - 1e-9, "Bild zu schmal");
            if (Math.Abs(aspect - 16 / 9.0) < .01) Say($"16:9: {2 * half * aspect:0.0} breit, von {low:0.00} bis {high:0.00}, oberste Figur bis {Track.BoxFloor(7) + Sim.Tall:0.00}");
        }
        var rnd = new Random(2);
        for (int n = 0; n < 2000; n++)
        {
            var x = Enumerable.Range(0, 8).Select(_ => rnd.NextDouble() * 8).ToArray(); var y = x.Select(_ => rnd.NextDouble() * 4).ToArray(); var w = x.Select(_ => 1.5 + 3 * rnd.NextDouble()).ToArray(); var on = x.Select(_ => rnd.Next(5) > 0).ToArray(); var before = (double[])y.Clone();
            bool capped = n % 2 == 1; double top = capped ? 3 : 1e9; Layout.Stack(x, y, w, on, .75, top);
            for (int i = 0; i < 8; i++)
            {
                Check((capped ? y[i] <= top || !on[i] : y[i] >= before[i]) && (on[i] || y[i] == before[i]), "Name falsch verschoben");
                for (int k = 0; k < i; k++) if (on[i] && on[k]) Check(Math.Abs(x[i] - x[k]) >= (w[i] + w[k]) / 2 || Math.Abs(y[i] - y[k]) >= .75 - 1e-5, "Namen ueberdecken sich");
            }
        }
        foreach (var (r, g, b) in new[] { (.2, .2, .2), (.45, .25, .1), (1.0, 0, 0), (0, 0, 0), (1.0, 1, 1) }) { double f = Layout.Lighten(r, g, b), l = .3 * r + .59 * g + .11 * b; Check(l + (1 - l) * f >= .62 - 1e-9 && f >= 0 && f <= 1, "Farbe bleibt zu dunkel"); }
    }

    // ---- rounds and points

    static readonly Keys[] Nothing = new Keys[8];

    static void Flow()
    {
        var race = new Race(new Sim(Course, new Params()), 5, new[] { true, true, true, true, true }, 4); int steps = 0, rounds = 0, sum = 0; var last = race.Phase; double left = 0;
        while (race.Phase != Phase.Over && steps < 60 * 400)
        {
            race.Step(Nothing); steps++;
            Check(race.Phase == Phase.Countdown || race.Left >= left, "Bild laeuft zurueck"); left = race.Left;
            if (race.Phase == Phase.Result && last == Phase.Running)
            {
                rounds++; var o = race.RoundPoints.OrderByDescending(x => x).ToArray(); sum += race.RoundPoints.Sum();
                Check(race.Ending == Ending.Trophy ? race.RoundPoints[race.Winner] == 3 && o[1] == 2 : o[0] == 2, $"Runde {rounds}: Punkte {string.Join(",", race.RoundPoints)}");
                Say($"Runde {race.Round}: {race.Ending}, {race.Time:0.0} s, Punkte {string.Join(" ", race.RoundPoints)}, Weite {string.Join(" ", race.Reach.Select(x => x.ToString("0")))}");
            }
            last = race.Phase;
        }
        Check(rounds == 4 && race.Phase == Phase.Over, rounds + " Runden statt 4"); Check(race.Points.Sum() == sum, "Summe der Punkte"); Say($"Ganzes Spiel {steps / 60.0:0} s");
        race.Step(Nothing); Check(race.Phase == Phase.Over, "bleibt am Ende stehen");
    }

    static void FlowEndings()
    {
        // Nobody holds a key: nobody dies on the safe floor, the time runs out.
        var race = new Race(new Sim(Course, With((P.RoundSeconds, 30), (P.Rounds, 1))), 2, new bool[2], 1); int n = 0;
        while (race.Phase != Phase.Result && n++ < 60 * 40) race.Step(Nothing);
        Check(race.Ending == Ending.TimeUp && race.RoundPoints[0] == 2 && race.RoundPoints[1] == 2, $"Zeit um: {race.Ending}, {race.RoundPoints[0]} {race.RoundPoints[1]}"); Near(race.Time, 30, .02, "Zeitgrenze");
        while (race.Phase != Phase.Over && n++ < 60 * 60) race.Step(Nothing);
        Check(race.Phase == Phase.Over, "Spiel endet");
        // One runs blindly and falls, the other one is left behind by the picture or falls too: nobody wins.
        race = new Race(new Sim(Course, new Params()), 1, new bool[1], 1); n = 0; var run = new[] { new Keys { Dir = 1 } };
        while (race.Phase != Phase.Result && n++ < 60 * 70) race.Step(run);
        Check(race.Ending == Ending.Nobody && race.Winner < 0 && race.RoundPoints[0] == 2, $"allein gestuerzt: {race.Ending}, x {race.Reach[0]:0}");
        // Who leaves the game gets no points and does not come back in the next round.
        race = new Race(new Sim(Course, new Params()), 3, new[] { true, true, true }, 1); race.Go(); Check(race.Phase == Phase.Running, "startet ohne Countdown"); race.Leave(1); n = 0;
        while (race.Round < 3 && n++ < 60 * 200) race.Step(Nothing);
        Check(race.Round == 3 && race.Points[1] == 0 && !race.Runners[1].Alive && race.Points[0] + race.Points[2] > 0, "Platz bleibt nach dem Verlassen leer");
        // Nobody moves before GO.
        race = new Race(new Sim(Course, new Params()), 1, new bool[1], 1); for (int i = 0; i < 100; i++) race.Step(run); Near(race.Runners[0].X, Track.StartX, 0, "wartet auf das Los");
    }

    // ---- bots

    static (int Wins, double[] Times, double Left, int Crashed) Races(int races, int bots, double react, double slip, double gravity = 95, double jump = 22.8)
    {
        var r = new Race[races];
        Parallel.For(0, races, i =>
        {
            var race = r[i] = new Race(new Sim(Course, With((P.BotReaction, react), (P.BotSlip, slip), (P.Gravity, gravity), (P.JumpSpeed, jump))), bots, Enumerable.Repeat(true, bots).ToArray(), 100 * i + 7);
            while (race.Phase != Phase.Result) race.Step(Nothing);
        });
        var won = r.Where(x => x.Ending == Ending.Trophy).ToArray();
        return (won.Length, won.Select(x => x.Time).OrderBy(x => x).ToArray(), r.Average(x => x.Runners.Count(y => y.Alive)), 0);
    }

    static void BotRaces()
    {
        foreach (var (name, bots, react, slip, races, need) in new[] { ("starke", 8, .2, 0.0, 40, 38), ("mittlere", 8, .25, .12, 60, 48), ("schwache", 8, .35, .25, 60, 0), ("zwei gute", 2, .25, .05, 60, 0), ("ein mittlerer", 1, .25, .12, 60, 0) })
        {
            var (wins, times, left, _) = Races(races, bots, react, slip);
            Say($"{name} ({bots}): {wins} von {races} mit Sieger, {(times.Length > 0 ? $"{times[0]:0.0} bis {times[^1]:0.0} s, Mitte {times[times.Length / 2]:0.0} s" : "-")}, am Ende noch {left:0.0} dabei");
            Check(wins >= need, $"{name}: nur {wins} Sieger, mindestens {need} erwartet");
        }
        var soft = Races(60, 8, .25, .12, 60, 18.2); Say($"mittlere (8), weiche Schwerkraft 60 und Sprungtempo 18,2: {soft.Wins} von 60 mit Sieger, am Ende noch {soft.Left:0.0} dabei"); Check(soft.Wins >= 48, "weiche Schwerkraft nicht schaffbar");
    }

    static void BotCost()
    {
        var race = new Race(new Sim(Course, With((P.Rounds, 10))), 7, Enumerable.Repeat(true, 7).ToArray(), 3); var all = new List<double>(); var w = new Stopwatch();
        while (race.Phase != Phase.Over) { bool on = race.Phase == Phase.Running; w.Restart(); race.Step(Nothing); if (on) all.Add(w.Elapsed.TotalMilliseconds); }
        all.Sort(); Say($"Rechenzeit je Schritt mit 7 Bots (.NET 10): Mittel {all.Average():0.00} ms, 99 % unter {all[(int)(all.Count * .99)]:0.00} ms, hoechstens {all[^1]:0.00} ms");
        long before = GC.GetAllocatedBytesForCurrentThread(); race = new Race(race.Sim, 7, Enumerable.Repeat(true, 7).ToArray(), 5); while (race.Phase == Phase.Countdown) race.Step(Nothing);
        before = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 300 && race.Phase == Phase.Running; i++) race.Step(Nothing);
        Say($"Speicher in 300 Schritten: {(GC.GetAllocatedBytesForCurrentThread() - before) / 1024} KB");
    }
}
