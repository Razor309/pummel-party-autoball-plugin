using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BlobVolley.Core;

/// Bots play many rounds of every lineup. Shows how long rallies last and whether the smaller team has a fair chance.
/// felder [Name=Wert ...]: runden, reaktion, fehler, ideen, nur (e.g. 3-4), saat (first random number), genau=1 (how points are lost) and every parameter by its name (Half2=11).
static class FieldStudy
{
    sealed class Round { public int Winner, Points, PointsLeft, Touches; public float Seconds; public bool ByTime; public List<float> Rallies = new List<float>(); public int[] PerBlob; public int[] Lost = new int[8], Stray = new int[2]; }

    public static int Run(string[] args)
    {
        var set = args.Select(a => a.Split('=')).ToDictionary(a => a[0], a => a[1]);
        float Get(string name, float normal) { if (!set.Remove(name, out var v)) return normal; return float.Parse(v, CultureInfo.InvariantCulture); }
        int rounds = (int)Get("runden", 300), first = (int)Get("saat", 0);
        var n = BotSkill.Normal; var skill = new BotSkill(Get("reaktion", n.Reaction), Get("fehler", n.Error), (int)Get("ideen", n.Ideas));
        set.Remove("nur", out var only); bool details = Get("genau", 0) > 0;
        var p = new Params(); foreach (var (name, v) in set) p[Enum.Parse<P>(name)] = float.Parse(v, CultureInfo.InvariantCulture); p.Sanitize();

        Console.WriteLine($"Bots: Reaktion {skill.Reaction} s, Fehler {skill.Error}, {skill.Ideas} Ideen, {rounds} Runden je Aufstellung. {string.Join(" ", set.Select(s => s.Key + "=" + s.Value))}");
        Console.WriteLine("Aufst. | links gewinnt (+-95 %) | Punkte links | Ballwechsel Median, Viertel, 90 % | ab 12 s | Runde s | Zeitgrenze | Beruehr./Ballw. | wenigste/meiste je Spieler und Minute");
        foreach (var (l, r) in new[] { (1, 1), (1, 2), (2, 2), (2, 3), (3, 3), (3, 4), (4, 4) })
        {
            if (only != null && only != $"{l}-{r}") continue;
            var all = new Round[rounds];
            // half of the processors, so that the computer stays usable
            Parallel.For(0, rounds, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, k => all[k] = Play(p, l, r, skill, first + k));
            var rallies = all.SelectMany(x => x.Rallies).OrderBy(x => x).ToArray();
            float At(double q) => rallies[(int)(q * (rallies.Length - 1))];
            double w = all.Average(x => x.Winner == 0 ? 1.0 : 0), e = 1.96 * Math.Sqrt(w * (1 - w) / rounds), minutes = all.Sum(x => x.Seconds) / 60;
            var per = Enumerable.Range(0, l + r).Select(i => all.Sum(x => x.PerBlob[i]) / minutes).ToArray();
            if (details) Console.WriteLine(FormattableString.Invariant($"        Beruehrungen je Runde, von links nach rechts: {string.Join("  ", Enumerable.Range(0, l + r).Select(i => $"{all.Average(x => x.PerBlob[i]):0.0}"))} | hoechstens zweimal am Ball: {100 * all.Average(x => x.PerBlob.Count(n => n <= 2) / (double)(l + r)):0} % der Spieler"));
            if (details) for (int t = 0; t < 2; t++) { double lost = all.Sum(x => x.Lost.Skip(t * 4).Take(4).Sum()); int touches = Enumerable.Range(0, l + r).Where(i => i < l == (t == 0)).Sum(i => all.Sum(x => x.PerBlob[i])); Console.WriteLine($"        Team mit {(t == 0 ? l : r)}: verliert durch 4. Beruehrung {100 * all.Sum(x => x.Lost[t * 4]) / lost:0} %, Schlag des Gegners nicht erreicht {100 * all.Sum(x => x.Lost[t * 4 + 1]) / lost:0} %, nach ungeplanter eigener Beruehrung {100 * all.Sum(x => x.Lost[t * 4 + 2]) / lost:0} %, nach eigenem Schlag {100 * all.Sum(x => x.Lost[t * 4 + 3]) / lost:0} % | ungeplante Beruehrungen {100.0 * all.Sum(x => x.Stray[t]) / touches:0} %"); }
            Console.WriteLine(FormattableString.Invariant($"{l} - {r}  | {w * 100,5:0.0} % +-{e * 100,4:0.0}      | {100.0 * all.Sum(x => x.PointsLeft) / all.Sum(x => x.Points),5:0.0} %      | {At(.5),4:0.0}  {At(.25),4:0.0}-{At(.75),4:0.0}  {At(.9),4:0.0}          | {100.0 * rallies.Count(x => x > 12.9f) / rallies.Length,4:0} %  | {all.Average(x => x.Seconds),5:0}   | {100.0 * all.Count(x => x.ByTime) / rounds,4:0} %     | {(double)all.Sum(x => x.Touches) / rallies.Length,4:0.0}            | {per.Min(),4:0.0} / {per.Max(),4:0.0}"));
        }
        return 0;
    }

    /// Rally = from one point to the next including the pause, the way it was measured in the videos.
    static Round Play(Params p, int l, int r, BotSkill skill, int seed)
    {
        var m = new Match(p, l, r); m.Start(seed % 2);
        var bots = new Bots(m, skill, seed * 977 + l * 10 + r); var keys = new BlobInput[l + r];
        var x = new Round { PerBlob = new int[l + r] }; float last = 0; int lastTeam = -1; bool lastStray = false;
        while (m.Phase != Phase.Over && x.Seconds < 900)
        {
            bots.Think(keys); int runner = bots.Runner; x.Seconds += 1 / m.Rate; m.Step(keys);
            while (m.Events.Count > 0)
            {
                var e = m.Events.Dequeue();
                if (e.Type == MatchEventType.Touch) { x.Touches++; x.PerBlob[e.Blob]++; int t = m.Blobs[e.Blob].Team; if (runner != e.Blob) x.Stray[t]++; lastTeam = t; lastStray = runner != e.Blob; }
                if (e.Type == MatchEventType.Point) { int bad = 1 - e.Team; bool fourth = m.Touches[bad] > p[P.Touches]; x.Lost[bad * 4 + (fourth ? 0 : lastTeam != bad ? 1 : lastStray ? 2 : 3)]++; x.Rallies.Add(x.Seconds - last); last = x.Seconds; }
            }
        }
        x.Winner = m.Winner; x.Points = m.Score[0] + m.Score[1]; x.PointsLeft = m.Score[0]; x.ByTime = m.Score.Max() < p[P.PointsToWin];
        return x;
    }
}
