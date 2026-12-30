using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Vollschwung.Core;

static partial class Tests
{
    sealed class Game { public float Seconds; public List<float> OutAt = new List<float>(), Speeds = new List<float>(); public int Hits, Charged, Steals, Bunts, Smashes, Winner = -1; public float Top; public bool Late; public List<int> Rallies = new List<int>(); public float Near; }

    static Game Play(int players, Skill skill, int seed, Tuning t = null, Arena arena = null, Func<int, Skill> skills = null)
    {
        t = t ?? new Tuning();
        var w = new World(true, 0, t, arena ?? Arena.For(players), 0); var g = new Game(); var spot = new Vec[World.MaxBalls]; var row = new int[World.MaxBalls]; int near = 0, pairs = 0; var bots = new Dictionary<Slot, Bot>();
        for (short i = 0; i < players; i++) { var s = w.Add(i, true, w.Arena.Spawn(i, players)); bots[s] = new Bot(skills == null ? skill : skills(i), seed * 100 + i); }
        w.Begin();
        for (int f = 0; f < 90 * 60 && w.Alive > 1; f++)
        {
            w.RunTo(w.Tick + 1, s => bots[s].Think(w, s));
            for (int x = 0; f % 10 == 0 && x < w.Slots.Count; x++) for (int y = 0; y < x; y++) if (w.Slots[x].Alive && w.Slots[y].Alive) { pairs++; if (Math.Abs(w.Slots[x].F.Pos.X - w.Slots[y].F.Pos.X) < 90) near++; }
            for (int b = 0; b < row.Length; b++) if (row[b] > 0 && (w.Balls[b].Now.Pos - spot[b]).Length > 120) { g.Rallies.Add(row[b]); row[b] = 0; }
            while (w.Events.Count > 0)
            {
                var e = w.Events.Dequeue();
                // Hits in a row at one spot: the ball never got away in between
                if (e.Kind == What.Hit) { if (row[e.Ball] > 0 && (spot[e.Ball] - e.Pos).Length < 60) row[e.Ball]++; else { if (row[e.Ball] > 0) g.Rallies.Add(row[e.Ball]); row[e.Ball] = 1; spot[e.Ball] = e.Pos; } }
                if (e.Kind == What.Hit)
                {
                    g.Hits++; if (e.State.Charged) g.Charged++; if (e.State.Last == Move.Bunt) g.Bunts++; if (e.State.Last == Move.Smash) g.Smashes++;
                    if (System.Numerics.BitOperations.PopCount(e.State.Taken) > 1) g.Steals++;
                    g.Top = Math.Max(g.Top, e.Speed);
                }
                if (e.Kind == What.Out) { g.OutAt.Add(f / 60f); g.Speeds.Add(e.Speed); }
            }
        }
        foreach (int n in row) if (n > 0) g.Rallies.Add(n);
        g.Near = pairs == 0 ? 0 : near / (float)pairs;
        g.Seconds = w.Tick / 60f; g.Late = w.Alive > 1;
        if (w.Alive == 1) g.Winner = w.Slots.First(s => s.Alive).Id;
        return g;
    }

    static List<Game> Many(int n, Func<int, Game> play) { var r = new Game[n]; Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i => r[i] = play(i)); return r.ToList(); }
    static float Part(IEnumerable<float> v, double p) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? 0 : a[(int)(p * (a.Length - 1))]; }

    static string Sum(List<Game> g) => $"Mitte {Part(g.Select(x => x.Seconds), .5):0} s, 90 % unter {Part(g.Select(x => x.Seconds), .9):0} s, erstes Aus {Part(g.Select(x => x.OutAt.FirstOrDefault()), .5):0} s, Schlaege {g.Average(x => x.Hits):0}, davon aufgeladen {100.0 * g.Sum(x => x.Charged) / Math.Max(1, g.Sum(x => x.Hits)):0} %, uebernommen {100.0 * g.Sum(x => x.Steals) / Math.Max(1, g.Sum(x => x.Hits)):0} %, Tempo beim Aus {Part(g.SelectMany(x => x.Speeds), .5):0} (90 % unter {Part(g.SelectMany(x => x.Speeds), .9):0}), ohne Ende {g.Count(x => x.Late)}, Schlaege am selben Punkt hoechstens {g.Max(x => x.Rallies.DefaultIfEmpty().Max())}, ueber 4: {100.0 * g.Count(x => x.Rallies.Any(n => n > 4)) / g.Count:0} % der Runden, Paare auf einem Haufen {100 * g.Average(x => x.Near):0} %, Hoechsttempo Mitte {Part(g.Select(x => x.Top), .5):0}, 90 % unter {Part(g.Select(x => x.Top), .9):0}";

    static void RoundTests()
    {
        for (int players = 2; players <= 8; players++)
        {
            var g = Many(1000, i => Play(players, Skill.Medium, i));
            float mid = Part(g.Select(x => x.Seconds), .5);
            // The fault of the first test in the game: everybody at one place, the ball hit there up to 48 times in a row
            Check($"{players} Bots schlagen nicht endlos am selben Punkt", g.Max(x => x.Rallies.DefaultIfEmpty().Max()) <= 7 && g.Count(x => x.Rallies.Any(n => n > 4)) <= 20, $"hoechstens {g.Max(x => x.Rallies.DefaultIfEmpty().Max())}");
            Check($"{players} Bots stehen nicht auf einem Haufen", g.Average(x => x.Near) < 0.2f, $"{100 * g.Average(x => x.Near):0} % der Paare");
            Check($"{players} Bots: Tempo bleibt im Rahmen", Part(g.Select(x => x.Top), .9) < 600, $"90 % der Runden unter {Part(g.Select(x => x.Top), .9):0}, hoechstens {g.Max(x => x.Top):0}");
            Check($"{players} Bots", mid > 6 && mid < 75 && g.Count(x => x.Late) < 100, Sum(g));
        }
        var win = Many(600, i => Play(4, Skill.Medium, i + 5000)).GroupBy(x => x.Winner).ToDictionary(x => x.Key, x => x.Count());
        Check("Kein Startplatz ist deutlich besser", Enumerable.Range(0, 4).All(i => win.GetValueOrDefault(i) > 100 && win.GetValueOrDefault(i) < 200), string.Join(", ", Enumerable.Range(0, 4).Select(i => win.GetValueOrDefault(i))));
        var mixed = Many(300, i => Play(2, Skill.Easy, i + 9000, skills: n => (n + i) % 2 == 0 ? Skill.Hard : Skill.Easy));
        int strong = 0; for (int i = 0; i < mixed.Count; i++) if (mixed[i].Winner >= 0 && (mixed[i].Winner + i) % 2 == 0) strong++;
        Check("Starker Bot schlaegt schwachen", strong > 180, $"{strong} von 300");
    }

    /// In which state are bots thrown out, how fast is the ball and how long ago was it hit?
    static void Why(int players)
    {
        var count = new Dictionary<string, int>(); int total = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var w = new World(true, 0, new Tuning(), Arena.For(players), 0); var bots = new Dictionary<Slot, Bot>(); var hit = new int[2];
            for (short i = 0; i < players; i++) bots[w.Add(i, true, w.Arena.Spawn(i, players))] = new Bot(Skill.Medium, seed * 100 + i);
            w.Begin();
            for (int f = 0; f < 5400 && w.Alive > 1; f++)
            {
                var before = w.Slots.ToDictionary(s => s, s => s.F);
                w.RunTo(w.Tick + 1, s => bots[s].Think(w, s));
                while (w.Events.Count > 0)
                {
                    var e = w.Events.Dequeue();
                    if (e.Kind == What.Hit) hit[e.Ball] = w.Tick + e.State.Stop;
                    if (e.Kind != What.Struck) continue;
                    var o = before[w[e.Player]]; int ago = w.Tick - hit[e.Ball]; total++;
                    string key = $"{o.State}{(o.State == St.Free && !o.Grounded ? " Luft" : "")}, {(ago < 25 ? "gleich nach dem Schlag" : ago < 60 ? "bis 1 s" : "spaeter")}, {(e.Speed < 20 ? "langsam" : e.Speed < 60 ? "mittel" : "schnell")}";
                    count[key] = count.GetValueOrDefault(key) + 1;
                }
            }
        }
        Console.WriteLine($"{players} Spieler, {total} Treffer");
        foreach (var x in count.OrderByDescending(x => x.Value).Take(14)) Console.WriteLine($"  {100.0 * x.Value / total,5:0.0} %  {x.Key}");
    }

    static void Study(string[] a)
    {
        if (a.Length > 1 && a[1] == "bots")
        {
            foreach (float miss in new[] { 6f, 4.5f, 3.5f, 2.5f }) foreach (int react in new[] { 15, 10 }) foreach (float guard in new[] { 0.7f, 0.4f })
                { var k = new Skill { React = react, Miss = miss, Charge = 0.2f, Guard = guard }; Console.WriteLine($"Fehler {miss}, Reaktion {react}, Bleiben {guard}:"); foreach (int p in new[] { 2, 4, 8 }) { var g = Many(200, i => Play(p, k, i)); Console.WriteLine($"   {p}: Mitte {Part(g.Select(x => x.Seconds), .5):0} s, 90 % {Part(g.Select(x => x.Seconds), .9):0} s, ohne Ende {g.Count(x => x.Late)}, Hoechsttempo {Part(g.Select(x => x.Top), .5):0} / {Part(g.Select(x => x.Top), .9):0}, Punkt {g.Max(x => x.Rallies.DefaultIfEmpty().Max())}"); } }
            return;
        }
        if (a.Length > 1 && a[1] == "haufen") { for (int p = 2; p <= 8; p++) Console.WriteLine($"{p}: {Sum(Many(300, i => Play(p, Skill.Medium, i)))}"); return; }

        if (a.Length > 1) { Why(2); Why(4); return; }
        foreach (var two in new[] { 0f, 5f })
            foreach (int players in new[] { 2, 4, 5, 6, 8 }) { var g = Many(150, i => Play(players, Skill.Medium, i, new Tuning { SecondBallFrom = two })); Console.WriteLine($"{players} Spieler, zweiter Ball ab {two}: {Sum(g)}"); }
        foreach (var (n, s) in new[] { ("leicht", Skill.Easy), ("schwer", Skill.Hard) }) foreach (int players in new[] { 2, 4, 8 }) Console.WriteLine($"{players} {n}: {Sum(Many(150, i => Play(players, s, i)))}");
    }
}
