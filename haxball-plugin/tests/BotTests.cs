using System;
using System.Linq;
using System.Threading.Tasks;
using Scheibenkick.Core;

static partial class Tests
{
    sealed class Result { public int A, B; public bool Extra; public double Seconds, Still; public float[] Ran; }

    /// A whole match with nothing but bots. The smaller team gets the substitute.
    static Result BotMatch(int players, int seed, Action<Params> change = null, int first = 0)
    {
        var p = new Params(); change?.Invoke(p);
        var w = new World(p, Field.For(p, players));
        for (int i = 0; i < players + players % 2; i++) Add(w, 0, 0, i % 2);
        var bots = w.Bodies.Select((b, i) => new Bot(seed * 100 + i)).ToArray();
        var m = new Match(p); m.Start(w, first); int n = 0, still = 0; var ran = new float[w.Bodies.Count];
        while (m.Phase != Phase.Over && n < 60 * 200)
        {
            for (int i = 0; i < bots.Length; i++) w.Bodies[i].In = bots[i].Think(w, m, w.Bodies[i]);
            m.Step(w); n++;
            if (m.Phase == Phase.Play && w.Ball.Vel.Length < 0.05f) still++;
            for (int i = 0; i < ran.Length; i++) ran[i] += w.Bodies[i].Vel.Length;
        }
        return new Result { A = m.Score[0], B = m.Score[1], Extra = m.Overtime, Seconds = n / 60.0, Still = still / 60.0, Ran = ran };
    }

    static Result[] Many(int players, int games, Action<Params> change = null, int from = 1, int first = 0)
    {
        var r = new Result[games];
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i => r[i] = BotMatch(players, from + i, change, first));
        return r;
    }

    static string Sum(Result[] r) => $"{r.Average(x => x.A + x.B):0.0} Tore, 0:0 {r.Count(x => x.A + x.B == 0) * 100.0 / r.Length:0} %, unentschieden {r.Count(x => x.A == x.B) * 100.0 / r.Length:0} %, Siege {r.Count(x => x.A > x.B)}:{r.Count(x => x.A < x.B)}, {r.Average(x => x.Seconds):0} s, Ball liegt {r.Average(x => x.Still):0.0} s";

    static void Bots()
    {
        var w = New(); w.Ball.Pos = new Vec(340, 20); var me = Add(w, 313, 20); var m = new Match(w.P) { Phase = Phase.Play }; var bot = new Bot(1);
        for (int i = 0; i < 90 && w.Field.GoalSide(w.Ball.Pos) == 0; i++) { me.In = bot.Think(w, m, me); w.Step(); }
        Check("Bot schiesst aus kurzer Entfernung ins Tor", w.Field.GoalSide(w.Ball.Pos) == 1, w.Ball.Pos.ToString());
        w = New(); w.Ball.Pos = new Vec(-200, 10); me = Add(w, -100, 0); bot = new Bot(2); bool own = false;
        for (int i = 0; i < 600; i++) { me.In = bot.Think(w, m, me); w.Step(); own |= w.Field.GoalSide(w.Ball.Pos) == -1; if (w.Field.GoalSide(w.Ball.Pos) != 0) break; }
        Check("Bot zwischen Ball und gegnerischem Tor laeuft erst herum, kein Eigentor", !own && w.Ball.Pos.X > -100, w.Ball.Pos.ToString());

        foreach (int players in new[] { 2, 4, 6, 8 })            // 3, 5 and 7 are the same with nothing but bots: the substitute fills up
        {
            var r = Many(players, 100); int won = r.Count(x => x.A > x.B), lost = r.Count(x => x.A < x.B);
            Check($"{players} Spieler, 100 Partien: genug Tore", r.Average(x => x.A + x.B) >= 1.2 && r.Count(x => x.A + x.B == 0) <= 20, Sum(r));
            Check($"{players} Spieler: beide Teams etwa gleich stark", won + lost >= 40 && Math.Abs(won - lost) <= 3 * Math.Sqrt(won + lost), $"{won}:{lost}");
            Check($"{players} Spieler: der Ball liegt nicht herum", r.Average(x => x.Still) < 6 && r.Max(x => x.Seconds) < 180);
        }
    }
}

static partial class Tests
{
    /// Not a test: compares goal widths. Call with "tore".
    static void GoalStudy()
    {
        foreach (int n in new[] { 2, 4, 6, 8 }) for (int first = 0; first < 2; first++) Console.WriteLine($"{n} Spieler, Anstoss Team {first}: " + Sum(Many(n, 400, null, 1000, first)));
        foreach (float width in new[] { 128f, 150f, 180f }) Console.WriteLine($"4 Spieler, Tor {width}: " + Sum(Many(4, 200, p => p[P.GoalClassic] = width)));
        foreach (float width in new[] { 160f, 200f, 225f }) Console.WriteLine($"8 Spieler, Tor {width}: " + Sum(Many(8, 200, p => p[P.GoalBig] = width)));
        Console.WriteLine("8 Spieler auf dem mittleren Feld: " + Sum(Many(8, 200, p => p[P.FieldMany] = 1)));
    }
}
