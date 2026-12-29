using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlobVolley.Core;

// netz: what a bad line does to the three delicate situations. Every situation also runs on one machine without a line, that is the truth.
static partial class Tests
{
    static string Spread(IEnumerable<float> all) { var x = all.OrderBy(v => v).ToArray(); return x.Length == 0 ? "keine" : $"Mitte {x[x.Length / 2]:0.0} / 95 % unter {x[(int)(x.Length * 0.95f)]:0.0} Einheiten"; }

    sealed class Duel { public int First = -1, OnlineFirst = -1; public bool Block, Agree; public float Jump, Lead, Side, OnlineSide; }

    /// Two blobs jump at the net for the same ball. hostPlays: the host drives the left one, otherwise two guests play and the host only rules.
    static Duel NetDuel(int seed, float delay, float loss, bool hostPlays)
    {
        var r = new Random(seed); float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
        var p = new Params(); int machines = hostPlays ? 2 : 3; Func<int, int> owner = b => hostPlays ? b : b + 1;
        var ball = new BallState { Pos = new Vec(R(-3f, 3f), R(5f, 8f)), Vel = new Vec(R(-6, 6), R(-6, 4)) }; float x0 = -R(0.9f, 3.5f), x1 = R(0.9f, 3.5f), t0 = R(0, 0.35f), t1 = R(0, 0.35f);
        void Place(Match m) { m.Blobs[0].Pos = new Vec(x0, 0); m.Blobs[1].Pos = new Vec(x1, 0); }
        BlobInput Key(int blob, float t) => new BlobInput { Move = blob == 0 ? 1 : -1, Jump = t > (blob == 0 ? t0 : t1) };

        var d = new Duel(); var truth = new Match(p, 1, 1); truth.Start(0); truth.Phase = Phase.Rally; truth.Ball = ball; Place(truth); var firsts = new List<(int blob, float t)>(); ushort turn = truth.Turn;
        for (float t = 0; t < 1.2f; t += 1 / 60f) { truth.Update(1 / 60f, new[] { Key(0, t), Key(1, t) }); if (truth.Turn != turn) { turn = truth.Turn; if (truth.LastBlob >= 0) firsts.Add((truth.LastBlob, t)); } }
        if (firsts.Count > 0) d.First = firsts[0].blob;
        int other = firsts.FindIndex(x => x.blob != d.First); d.Lead = other > 0 ? firsts[other].t - firsts[0].t : 9; d.Block = d.Lead < 0.3f;

        var s = new Session(p, 1, 1, machines, owner, seed, delay, loss); s.Host.Start(0); s.Host.Phase = Phase.Rally; s.Host.Ball = ball;
        foreach (var g in s.Games) { if (g.Guest) g.Load(s.Host.Save(), 0); Place(g); }
        var seen = s.Games.Select(g => g.Corrections).ToArray();
        for (float t = 0; t < 1.2f; t += 1 / 60f)
        {
            for (int i = 0; i < machines; i++) for (int b = 0; b < 2; b++) s.Keys[i][b] = Key(b, t);
            s.Frame(1 / 60f); if (s.Host.FirstBlob >= 0) d.OnlineFirst = s.Host.FirstBlob;
            for (int i = 0; i < machines; i++) if (s.Games[i].Corrections != seen[i]) { seen[i] = s.Games[i].Corrections; d.Jump = Math.Max(d.Jump, s.Games[i].LastCorrection); }
        }
        d.Side = truth.Ball.Pos.X; d.OnlineSide = s.Host.Ball.Pos.X; d.Agree = s.Games.All(g => (g.Ball.Pos - s.Host.Ball.Pos).Length < 1); return d;
    }

    static float Lost(Duel[] all, int blob) { var mine = all.Where(x => x.First == blob).ToArray(); return 100f * mine.Count(x => x.OnlineFirst != blob) / Math.Max(1, mine.Length); }

    static int NetStudy()
    {
        var leads = Enumerable.Range(0, 40000).Select(i => NetDuel(i, 0, 0, true)).Where(d => d.Block).Select(d => d.Lead).OrderBy(x => x).ToArray(); Console.WriteLine($"Vorsprung bei Blocks: {string.Join(" ", new[] { .1f, .25f, .5f, .75f, .9f }.Select(q => $"{1000 * leads[(int)(q * leads.Length)]:0}"))} ms");
        foreach (var (delay, loss) in new[] { (0.03f, 0.03f), (0.08f, 0.05f) }) foreach (bool hostPlays in new[] { true, false })
        {
            var all = new Duel[40000]; Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = NetDuel(i, delay, loss, hostPlays));
            var close = all.Where(x => x.Block && x.OnlineFirst >= 0).ToArray(); var clear = close.Where(x => x.Lead > 0.04f).ToArray();
            Console.WriteLine($"Block, {delay * 1000:0} ms, {(hostPlays ? "Host gegen Gast" : "Gast gegen Gast")}: {close.Length} Blocks. Der Fruehere verliert: links {Lost(close, 0):0} %, rechts {Lost(close, 1):0} %; bei klarem Vorsprung ({clear.Length}) links {Lost(clear, 0):0} %, rechts {Lost(clear, 1):0} %. "
                + $"Ball endet rechts: {100f * close.Count(x => x.OnlineSide > 0) / close.Length:0} % statt {100f * close.Count(x => x.Side > 0) / close.Length:0} %. Einig nach 1,2 s: {100f * close.Count(x => x.Agree) / close.Length:0} %, groesster Sprung {Spread(close.Select(x => x.Jump))}");
        }
        foreach (var (delay, loss) in new[] { (0.03f, 0.03f), (0.08f, 0.05f) }) Rescues(delay, loss);
        Reasons(0.08f, 0.05f);
        return 0;
    }

    /// The blob of a guest dives under the ball at the last moment.
    static void Rescues(float delay, float loss)
    {
        int saved = 0, lost = 0; var jumps = new List<float>();
        for (int seed = 0; seed < 1500; seed++)
        {
            var r = new Random(seed); float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            var p = new Params(); float x = R(3, 7), side = r.Next(2) * 2 - 1, away = R(1.5f, 3f); var ball = new BallState { Pos = new Vec(x, R(3, 6)), Vel = new Vec(R(-2, 2), R(-8, 0)) }; var key = new BlobInput { Move = (int)side };
            void Place(Match m) { m.Blobs[0].Pos = new Vec(-4, 0); m.Blobs[1].Pos = new Vec(x - side * away, 0); }
            var truth = new Match(p, 1, 1); truth.Start(1); truth.Phase = Phase.Rally; truth.Ball = ball; Place(truth); float low = 0; bool touched = false;
            for (int i = 0; i < 60 && !touched && truth.Phase == Phase.Rally; i++) { truth.Update(1 / 60f, new[] { Idle, key }); touched = truth.LastBlob == 1; low = truth.Ball.Pos.Y; }
            if (!touched || low > 1.4f) continue;
            var s = new Session(p, 1, 1, 2, b => b, seed, delay, loss); s.Host.Start(1); s.Host.Phase = Phase.Rally; s.Host.Ball = ball; foreach (var g in s.Games) { if (g.Guest) g.Load(s.Host.Save(), 0); Place(g); }
            bool ok = false; int seen = s.Host.Corrections; for (int i = 0; i < 90; i++) { s.Keys[1][1] = key; s.Frame(1 / 60f); if (s.Host.LastBlob == 1) ok = true; if (s.Host.Corrections != seen) { seen = s.Host.Corrections; jumps.Add(s.Host.LastCorrection); } }
            if (ok) saved++; else lost++;
        }
        Console.WriteLine($"Rettung, {delay * 1000:0} ms: {saved + lost} Rettungen knapp ueber dem Boden, {lost} gehen verloren, Sprung beim Host {Spread(jumps)}");
    }

    /// Why the host refuses touches in whole rounds.
    static void Reasons(float delay, float loss)
    {
        var why = new Dictionary<string, int>();
        foreach (var (left, right, machines) in new[] { (1, 1, 2), (2, 2, 3), (2, 3, 4), (4, 4, 8) }) for (int seed = 0; seed < 2; seed++)
        {
            var s = new Session(new Params(), left, right, machines, b => b % machines, seed, delay, loss); var bots = s.Games.Select((g, i) => new Bots(g, BotSkill.Normal, seed * 10 + i, b => b % machines == i)).ToArray(); s.Host.Start(0);
            s.Judged = (from, c, ok) => { if (ok) return; var h = s.Host; string w = h.Phase != Phase.Rally && h.Phase != Phase.Serve ? "Punkt schon gepfiffen" : c.Turn != (ushort)(h.Turn + 1) ? $"Nummer {(short)(c.Turn - h.Turn - 1)}, davor {(h.LastBlob < 0 ? "Aufschlag" : h.LastBlob == c.Blob ? "derselbe Blob" : h.Blobs[h.LastBlob].Team == h.Blobs[c.Blob].Team ? "ein Mitspieler" : "ein Gegner")}" : "zu weit weg"; why[w] = why.TryGetValue(w, out int n) ? n + 1 : 1; };
            while (s.Now < 300 && s.Host.Phase != Phase.Over) { s.Frame(1 / 60f, bots); s.Host.Events.Clear(); }
        }
        Console.WriteLine("Ablehnungen in ganzen Runden bei 80 ms: " + string.Join("; ", why.OrderByDescending(x => x.Value).Select(x => $"{x.Value}x {x.Key}")));
    }
}
