using System;
using System.Collections.Generic;
using System.Linq;
using Farbflucht.Core;

/// Step 7: picture and sound, as far as they can be checked without the game.
static partial class Tests
{
    /// What is drawn of a bar is exactly what carries: no bar that is seen and not there, and none that is there and not seen.
    static void EdgeCut()
    {
        var p = new Params(); var ys = new double[Front.MaxRows]; var a = new double[Front.MaxRows]; var b = new double[Front.MaxRows]; int points = 0, wrong = 0, cut = 0; var rnd = new Random(4);
        for (int k = 0; k < 4000; k++)
        {
            var q = Course.Parts[rnd.Next(Course.Parts.Length)]; if (q.Hue == Hue.Black) continue;
            double t = rnd.NextDouble() * 26, left = q.X0 - rnd.NextDouble() * Sim.Width; if (k % 2 == 0) { t = Math.Floor(t / 1.62) * 1.62 + .92 * rnd.NextDouble(); }
            var f = Front.At(t, p); if (k % 2 == 0 && f.Share < 1) left = q.X0 + rnd.NextDouble() * (q.X1 - q.X0) + p[P.Kink] * rnd.NextDouble() - f.Share * Sim.Width; int n = f.Cut(q, left, ys, a, b); if (n > 0 && Enumerable.Range(0, n).Any(i => b[i] - a[i] < q.X1 - q.X0 - 1e-6)) cut++;
            Check(n <= Front.MaxRows && (n == 0 || ys[0] == q.Y0 && Math.Abs(ys[n - 1] - q.Y1) < 1e-9), "Zeilen reichen nicht von unten bis oben");
            for (int s = 0; s < 40; s++)
            {
                double x = q.X0 + rnd.NextDouble() * (q.X1 - q.X0), y = q.Y0 + rnd.NextDouble() * (q.Y1 - q.Y0); if (Math.Abs(x - f.Edge(y, left)) < 1e-6) continue;
                bool seen = false; for (int i = 0; i + 1 < n && !seen; i++) if (y >= ys[i] && y <= ys[i + 1] && ys[i + 1] > ys[i]) { double w = (y - ys[i]) / (ys[i + 1] - ys[i]); seen = x > a[i] + w * (a[i + 1] - a[i]) && x < b[i] + w * (b[i + 1] - b[i]); }
                points++; if (seen != (f.At(x, y, left) != q.Hue)) wrong++;
            }
        }
        Say($"{points} Punkte auf Balken, {cut} angeschnittene Bilder, {wrong} Unterschiede zwischen Bild und Zusammenstoss"); Check(wrong == 0, "Bild und Zusammenstoss passen nicht zusammen"); Check(cut > 200, "zu wenige angeschnittene Balken geprueft");
        foreach (double y in new[] { -30.0, -4, 5.5, 19, 60 }) Check(Front.At(1.3, p).Edge(y, 0) > Sim.Width, "Rest der alten Farbe rechts");
    }

    static double[] Grey(Picture p) => Enumerable.Range(0, p.Width * p.Height).Select(i => (.3 * p.Data[4 * i] + .59 * p.Data[4 * i + 1] + .11 * p.Data[4 * i + 2]) / 255).ToArray();

    /// Without any colour the marks alone tell the bars apart.
    static void Marks()
    {
        var bars = Enumerable.Range(0, 4).Select(i => Grey(Pictures.Bar(i))).ToArray(); var fields = Enumerable.Range(0, 4).Select(i => Grey(Pictures.Field(i))).ToArray();
        for (int i = 0; i < 4; i++)
        {
            double contrast = Math.Abs(Pictures.Mark[i].Light - Pictures.Ground[i].Light), faint = fields[i].Max() - fields[i].Min(), share = bars[i].Count(v => Math.Abs(v - Pictures.Mark[i].Light) < .05) / (double)bars[i].Length;
            Say($"{(Hue)i}: Muster hebt sich in Grau um {contrast:0.00} ab, im Hintergrund um {faint:0.00}, bedeckt {share:P0}"); Check(contrast > .2, "Muster in Grau zu schwach"); Check(faint > .01 && faint < .09, "Muster im Hintergrund zu schwach oder zu stark"); Check(share > .12 && share < .6, "Muster zu klein oder zu gross");
            // Shape against shape, whatever the shift: 1 would be the same picture.
            for (int k = 0; k < i; k++)
            {
                double best = 0; for (int dx = 0; dx < 128; dx += 8) for (int dy = 0; dy < 128; dy += 8) best = Math.Max(best, Math.Abs(Alike(bars[i], bars[k], dx, dy)));
                Check(best < .75, $"{(Hue)i} und {(Hue)k} sehen in Grau gleich aus ({best:0.00})");
            }
        }
        // Whole marks on every bar, and roughly as wide as high.
        foreach (var q in Course.Parts.Where(x => x.Hue != Hue.Black)) { Look.Marks(q, out double across, out double up); double w = (q.X1 - q.X0) / (2 * across), h = (q.Y1 - q.Y0) / up; Check(2 * across == Math.Floor(2 * across) && up == Math.Floor(up) && w / h > .6 && w / h < 1.6, $"Muster verzerrt: {w:0.00} x {h:0.00}"); }
        foreach (var (pic, name) in new[] { (Pictures.SkyPicture(), "Himmel"), (Pictures.FarPicture(), "fern"), (Pictures.NearPicture(), "nah") })
        {
            // Nothing cut off at the top, and no seam where the strip repeats.
            int top = Enumerable.Range(0, pic.Width).Max(x => (int)pic.Data[4 * ((pic.Height - 1) * pic.Width + x) + 3]), jump = Enumerable.Range(0, pic.Height).Count(y => Math.Abs(pic.Data[4 * (y * pic.Width) + 3] - pic.Data[4 * (y * pic.Width + pic.Width - 1) + 3]) > 200);
            Check(top == 0, name + " ist oben abgeschnitten"); Check(jump < pic.Height / 8, $"{name}: Naht ueber {jump} Zeilen");
        }
    }

    static double Alike(double[] a, double[] b, int dx, int dy)
    {
        double ma = a.Average(), mb = b.Average(), ab = 0, aa = 0, bb = 0;
        for (int y = 0; y < 128; y += 4) for (int x = 0; x < 256; x += 4) { double u = a[y * 256 + x] - ma, v = b[(y + dy) % 128 * 256 + (x + dx) % 256] - mb; ab += u * v; aa += u * u; bb += v * v; }
        return ab / Math.Sqrt(aa * bb);
    }

    static void Sounds()
    {
        var p = new Params();
        for (int i = 0; i < (int)Tone.Count; i++) { var d = Tones.Compute((Tone)i); Check(d.All(v => !float.IsNaN(v) && Math.Abs(v) <= .901f) && d.Max(Math.Abs) > .8f, (Tone)i + " zu laut, zu leise oder kaputt"); Check(Math.Abs(d[0]) < .05 && Math.Abs(d[d.Length - 1]) < .05, (Tone)i + " knackt"); Check(d.Length < 2 * Tones.Rate, (Tone)i + " zu lang"); }
        var m = Tones.Music(p[P.Beat]); Near(m.Length / (double)Tones.Rate, 16 * 1.62, 1e-3, "Laenge der Musik"); double most = 0; for (int i = 1; i < m.Length; i++) most = Math.Max(most, Math.Abs(m[i] - m[i - 1]));
        Check(Math.Abs(m[0] - m[m.Length - 1]) <= most, "Musik knackt an der Naht"); Check(m.All(v => !float.IsNaN(v) && Math.Abs(v) <= .901f), "Musik zu laut");
        // A bar begins when the colour starts to sweep across.
        foreach (int k in new[] { 0, 3, 17 }) { double at = Tones.MusicAt(k * 1.62 + .52, p) * Tones.Bars; Near(Math.Abs(at - Math.Round(at)), 0, 1e-9, "Takt beginnt mit dem Durchfegen"); }
        Near(Tones.MusicAt(0, p) * Tones.Bars, 16 - .52 / 1.62, 1e-9, "Auftakt beim Start");
    }

    /// Everything is heard once: on the host exactly, for guests although much of it only comes by message.
    static void Hearing()
    {
        var race = new Race(new Sim(Course, new Params()), 8, Enumerable.Repeat(true, 8).ToArray(), 5); var cues = new Cues(8); var heard = new int[(int)Tone.Count]; int slaps = 0, broken = 0, outs = 0, hits = 0, bars = 0, wins = 0; var was = new Runner[8]; int round = 1; double time = 0; Phase phase = Phase.Countdown;
        while (race.Phase != Phase.Over)
        {
            race.Step(new Keys[8]); cues.Update(race, i => true); foreach (var h in cues.Heard) heard[(int)h.Tone]++;
            if (race.Round != round) { round = race.Round; was = (Runner[])race.Runners.Clone(); phase = race.Phase; continue; }
            for (int i = 0; i < 8; i++) { var r = race.Runners[i]; if (!r.Alive && was[i].Alive) outs++; if (r.Alive) { if (r.SlapNo != was[i].SlapNo) { if (r.Slap == Slap.None && r.HitNo != was[i].HitNo) broken++; else slaps++; } if (r.HitNo != was[i].HitNo) hits++; } was[i] = r; }
            if (race.Phase == Phase.Result && phase != Phase.Result) { time = race.Time; bars += (int)Math.Floor((time - .52) / 1.62) + 1; wins++; }
            phase = race.Phase;
        }
        int blows = heard[(int)Tone.Side] + heard[(int)Tone.Up] + heard[(int)Tone.Down], gone = heard[(int)Tone.Out], ends = heard[(int)Tone.Trophy] + heard[(int)Tone.Nobody];
        Say($"vier Rennen mit 8 Bots: {blows} Schlaege, {heard[(int)Tone.Hit]} Treffer, {heard[(int)Tone.Jump]} Spruenge, {heard[(int)Tone.Double]} Doppelspruenge, {gone} raus, {heard[(int)Tone.Sweep]} mal Durchfegen, {ends} Enden; {broken} Schlaege brach ein Treffer im selben Schritt ab, sie sind weder zu sehen noch zu hoeren");
        Check(blows == slaps, $"{slaps} Schlaege, {blows} gehoert"); Check(heard[(int)Tone.Hit] == hits, $"{hits} Treffer, {heard[(int)Tone.Hit]} gehoert"); Check(gone == outs, $"{outs} raus, {gone} gehoert"); Check(ends == 4 && wins == 4, "jedes Rennen endet mit einem Ton");
        Check(Math.Abs(heard[(int)Tone.Sweep] - bars) <= 1, $"{bars} mal Durchfegen, {heard[(int)Tone.Sweep]} gehoert"); Check(heard[(int)Tone.Go] == 4 && heard[(int)Tone.Count3] == 9, $"Start: {heard[(int)Tone.Go]} mal LOS, {heard[(int)Tone.Count3]} mal gezaehlt");

        foreach (var (ms, loss) in new[] { (40, .02), (150, .1) })
        {
            var n = new Net(4, new[] { 0, 0, 1, 1, 2, 2, 3, 3 }, ms, loss, 77); var ears = new[] { new Cues(8), new Cues(8) }; var count = new[] { new int[(int)Tone.Count], new int[(int)Tone.Count] }; var gones = new[] { 0, 0 };
            for (int q = 0; q < 60 * 120 && n.Host.Phase != Phase.Over; q++) { n.Step(); for (int k = 0; k < 2; k++) { ears[k].Update(k == 0 ? (IRace)n.Host : n.Guests[0], i => false); foreach (var h in ears[k].Heard) count[k][(int)h.Tone]++; } }
            int[] all = Enumerable.Range(0, 2).Select(k => count[k][(int)Tone.Side] + count[k][(int)Tone.Up] + count[k][(int)Tone.Down]).ToArray(); string Both(Tone t) => $"{count[0][(int)t]} zu {count[1][(int)t]}";
            Say($"{ms} ms, {loss:P0} Verlust, Host zu Gast: Schlaege {all[0]} zu {all[1]}, Treffer {Both(Tone.Hit)}, raus {Both(Tone.Out)}, Doppelspruenge {Both(Tone.Double)}, Durchfegen {Both(Tone.Sweep)}");
            Check(Math.Abs(count[0][(int)Tone.Out] - count[1][(int)Tone.Out]) <= 2, "Gast hoert andere Stuerze"); Check(Math.Abs(all[0] - all[1]) <= .15 * all[0] + 2, "Gast hoert andere Schlaege"); Check(Math.Abs(count[0][(int)Tone.Sweep] - count[1][(int)Tone.Sweep]) <= 4, "Gast hoert das Durchfegen anders");
            Check(count[1][(int)Tone.Double] < 1.4 * count[0][(int)Tone.Double] + 5, "Gast hoert Spruenge doppelt"); Check(count[1][(int)Tone.Go] == 4 && count[1][(int)Tone.Trophy] + count[1][(int)Tone.Nobody] == 4, "Gast hoert Start oder Ende nicht genau einmal");
        }
    }
}
