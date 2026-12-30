using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Pfeilhagel.Core;

/// Draws the picture of the game without the game: the same pieces at the same places. The figures of the game are replaced by simple ones in the same posture.
/// bild <folder> writes one PPM and one list of words per scene, vorschau.py makes PNGs of them.
static partial class Tests
{
    static void ToneTests()
    {
        foreach (Tone t in Enum.GetValues(typeof(Tone)))
        {
            if (t == Tone.Count) continue; var d = Tones.Of(t); float peak = d.Max(Math.Abs), end = Math.Max(Math.Abs(d[0]), Math.Abs(d[d.Length - 1])), mean = Math.Abs(d.Average()); double loud = Math.Sqrt(d.Average(x => (double)x * x));
            Check("Ton " + t, d.All(x => !float.IsNaN(x)) && peak <= 0.96f && peak > 0.2f && end < 0.02f && mean < 0.02f && loud > 0.02, $"{d.Length / 44100f:0.00} s, Spitze {peak:0.00}, laut {loud:0.000}");
        }
        foreach (Pic p in Enum.GetValues(typeof(Pic))) if (p != Pic.House && p != Pic.Count) { var c = Art.Small(p); int on = 0; for (int i = 3; i < c.Px.Length; i += 4) if (c.Px[i] > 40) on++; Check("Bild " + p, on > c.W * c.H / 25, $"{c.W} x {c.H}, {100 * on / (c.W * c.H)} % bemalt"); }
    }

    static void Layout()
    {
        foreach (var (name, aspect) in new[] { ("4:3", 4 / 3f), ("16:10", 1.6f), ("16:9", 16 / 9f), ("21:9", 21 / 9f), ("32:9", 32 / 9f) })
        {
            View.Of(aspect, 0.14f, out float half, out float middle); float floor = (0 - (middle - half)) / (2 * half), top = (24 - (middle - half)) / (2 * half);
            Check($"Bild {name}: Arena ganz zu sehen und ueber der Leiste", floor >= 0.1399f && top <= 1.0001f && half * aspect >= 21, $"Boden bei {100 * floor:0} %, Decke bei {100 * top:0} %");
        }
        var r = new Random(1); int over = 0, outside = 0;
        for (int t = 0; t < 500; t++)
        {
            var l = Enumerable.Range(0, 8).Select(i => { var w = new Word { Text = "Bot Christopher".Substring(0, r.Next(3, 15)), Size = i == 0 ? 1 : 0.85f, At = new Vec((float)r.NextDouble() * 42, (float)r.NextDouble() * 5) }; w.At = View.Inside(w); return w; }).ToList(); View.Stack(l);
            for (int i = 0; i < 8; i++) { if (l[i].At.X - View.Width(l[i]) / 2 < 0 || l[i].At.X + View.Width(l[i]) / 2 > 42) outside++; for (int k = 0; k < i; k++) if (Math.Abs(l[i].At.X - l[k].At.X) < (View.Width(l[i]) + View.Width(l[k])) / 2 - 0.01f && Math.Abs(l[i].At.Y - l[k].At.Y) < (l[i].Size + l[k].Size) / 2 - 0.01f) over++; }
        }
        Check("Namen: keiner verdeckt einen anderen, keiner ragt hinaus", over == 0 && outside == 0, $"500 Bilder mit je 8 Namen, {over} und {outside} Mal");
        var dark = new[] { 0x2040C0, 0x6A3BD0, 0x303030, 0x8A1010 }.Select(h => { var c = Rgba.Hex(h); return c.Mix(new Rgba(1, 1, 1), View.Lighten(c)); }); Check("Dunkle Farben werden hell genug", dark.All(c => 0.3f * c.R + 0.59f * c.G + 0.11f * c.B > 0.67f));
    }

    static readonly Rgba[] Many = new[] { 0xE8453C, 0x3E7BE8, 0x4CC35A, 0xF2C230, 0xF08A2C, 0xA85BE0, 0x35C6D8, 0xF27DB8 }.Select(h => Rgba.Hex(h)).ToArray();
    static readonly string[] Names = { "Mika", "Robin", "Kim", "Sascha", "Toni", "Alex", "Charlie", "Jona" };
    static string _out;

    static void Preview(string[] a)
    {
        _out = a.Last(); Directory.CreateDirectory(_out); var clock = System.Diagnostics.Stopwatch.StartNew();
        var pics = new Canvas[(int)Pic.Count]; Parallel.For(1, pics.Length, i => pics[i] = Art.Small((Pic)i)); Console.WriteLine($"kleine Bilder {clock.ElapsedMilliseconds} ms"); clock.Restart();
        var houses = new Canvas[4]; Parallel.For(0, 4, i => houses[i] = Art.House(i, 40)); Console.WriteLine($"vier Haeuser gleichzeitig {clock.ElapsedMilliseconds} ms");
        void Shot(string name, int seed, int players, int house, Func<World, int, bool> when, Action<World> set = null)
        {
            for (int tries = 0; tries < 40; tries++, seed += 11) {
            var w = new World(true, new Params(), seed); for (short i = 1; i <= players; i++) w.Add(i, true); var bots = w.Slots.ToDictionary(s => s, s => new Bot(seed * 100 + s.Id, 1)); var show = new Show(w, new Texts(name != "englisch"));
            for (short i = 1; i <= players; i++) show.People[i] = new Person { Id = i, Name = Names[i - 1], Color = Many[i - 1], Own = i == 1 };
            w.Start(); int at = 0; while (at++ < 12000 && (house >= 0 && w.Level != Levels.All[house] || !when(w, at))) { w.Step(s => bots[s].Think(w, s)); show.Step(); }
            if (at >= 12000) continue;
            set?.Invoke(w); show.Frame(0.5f, 1); Render(name, show, w, pics, houses[show.House]); return; }
            Console.WriteLine(name + ": Augenblick nicht gefunden");
        }
        var jobs = new List<Action>
        {
            () => Shot("palmenhaus", 1, 4, 0, (w, t) => w.Phase == World.Phases.Fight && w.Time > 150 && w.Alive == 4 && w.Arrows.Count(x => !x.Stuck) > 0),
            () => Shot("seerosenteich", 2, 8, 1, (w, t) => w.Phase == World.Phases.Fight && w.Time > 200 && w.Alive >= 6 && w.Slots.Any(s => s.A.Aim)),
            () => Shot("kakteenhaus_frost", 3, 4, 2, (w, t) => w.Phase == World.Phases.Fight && w.Frost > 5),
            () => Shot("orchideengang", 5, 4, 3, (w, t) => w.Phase == World.Phases.Fight && w.Slots.Any(s => s.A.Dodge > 8) && w.Slots.Any(s => s.A.Aim)),
            () => Shot("beginn", 6, 8, 0, (w, t) => w.Phase == World.Phases.Intro && w.Time > 45),
            () => Shot("tafel", 7, 8, 1, (w, t) => w.Phase == World.Phases.Table && w.Time > 60 && w.Round > 4),
            () => Shot("titel", 5, 4, 3, (w, t) => w.Phase == World.Phases.Fight && w.Time > 100 && w.Slots.Count(s => s.Alive && s.A.Pos.Y < 10) > 1 && w.Slots.Any(s => s.A.Aim && s.A.Pos.Y < 10) && w.Arrows.Any(x => !x.Stuck && x.Pos.Y < 10)),
            () => Shot("englisch", 8, 4, -1, (w, t) => w.Phase == World.Phases.Over && w.Time > 40),
            () => Shot("schild", 9, 5, 2, (w, t) => w.Phase == World.Phases.Fight && w.Slots.Any(s => s.Shield && s.Alive) && w.Arrows.Any(x => x.Bomb)),
        };
        Parallel.ForEach(jobs, j => j());
    }

    static void Render(string name, Show show, World w, Canvas[] pics, Canvas house)
    {
        const int W = 1920, H = 1080; const float m = 0.86f; View.Of(W / (float)H, name == "titel" ? 0 : 0.14f, out float half, out float middle); float k = H / 2f / half; var img = new float[W * H * 3];
        void Blend(int x, int y, Rgba c) { int i = (y * W + x) * 3; img[i] += (c.R - img[i]) * c.A; img[i + 1] += (c.G - img[i + 1]) * c.A; img[i + 2] += (c.B - img[i + 2]) * c.A; }
        float X(float x) => (x - 21 - show.Shake.X) * k + W / 2f; float Y(float y) => (y - middle - show.Shake.Y) * k + H / 2f;
        void Draw(Canvas pic, Piece p)
        {
            float co = (float)Math.Cos(p.Angle * Math.PI / 180), si = (float)Math.Sin(p.Angle * Math.PI / 180), r = (Math.Abs(p.W * co) + Math.Abs(p.H * si)) / 2, q = (Math.Abs(p.W * si) + Math.Abs(p.H * co)) / 2;
            int x0 = Math.Max(0, (int)X(p.At.X - r)), x1 = Math.Min(W - 1, (int)X(p.At.X + r) + 1), y0 = Math.Max(0, (int)Y(p.At.Y - q)), y1 = Math.Min(H - 1, (int)Y(p.At.Y + q) + 1);
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float R = 0, G = 0, B = 0, A = 0; const int n = 3;
                for (int sy = 0; sy < n; sy++) for (int sx = 0; sx < n; sx++)
                {
                    float dx = (x + (sx + 0.5f) / n - W / 2f) / k + 21 + show.Shake.X - p.At.X, dy = (y + (sy + 0.5f) / n - H / 2f) / k + middle + show.Shake.Y - p.At.Y, u = (dx * co + dy * si) / p.W + 0.5f, v = (dy * co - dx * si) / p.H + 0.5f; if (p.Flip) u = 1 - u;
                    if (u < 0 || v < 0 || u >= 1 || v >= 1) continue; int i = ((int)(v * pic.H) * pic.W + (int)(u * pic.W)) * 4; float a = pic.Px[i + 3] / 255f; R += pic.Px[i] / 255f * a; G += pic.Px[i + 1] / 255f * a; B += pic.Px[i + 2] / 255f * a; A += a;
                }
                if (A > 0) Blend(x, y, new Rgba(R / A * p.Tint.R, G / A * p.Tint.G, B / A * p.Tint.B, A / (n * n) * p.Tint.A));
            }
        }
        var one = new Rgba(1, 1, 1); Draw(house, new Piece { At = new Vec(21, 12), W = 42, H = 24, Tint = one });
        void Pass(Layer l) { foreach (var p in show.Pieces.Where(x => x.Layer == l).OrderBy(x => l == Layer.Panel || l == Layer.Cover ? 0 : (int)x.Pic)) Draw(pics[(int)p.Pic], p); }
        Pass(Layer.Behind);
        foreach (var s in w.Slots)
        {
            var f = show.Figures[s.Id]; if (!f.Visible) continue; Pose pose; if (s.Alive) Poses.Get(s.A, w.Time, f.Run, out pose); else pose = Poses.Fallen(f.DeadFor);
            for (int ox = -1; ox <= 1; ox++) for (int oy = -1; oy <= 1; oy++) if (f.Shown.X + ox * 42 > -2 && f.Shown.X + ox * 42 < 44 && f.Shown.Y + oy * 24 > -3 && f.Shown.Y + oy * 24 < 25) Man(f.Shown + new Vec(ox * 42, oy * 24), pose, s.A.Face == 0 ? 1 : s.A.Face, show.People[s.Id].Color, s.Alive);
        }
        void Man(Vec feet, Pose q, float face, Rgba c, bool alive)
        {
            Vec D(float angle) { float a = (float)((angle + 0) * Math.PI / 180); var v = new Vec((float)Math.Sin(a) * face, -(float)Math.Cos(a)); return v.Turned(-q.Spin * face); }
            Vec lr = D(q.LegR) * (0.36f * m), sr = D(q.ShinR) * (0.36f * m), ll = D(q.LegL) * (0.36f * m), sl = D(q.ShinL) * (0.36f * m); float low = Math.Min((lr + sr).Y, (ll + sl).Y) - 0.1f * m; Vec hip = new Vec(feet.X, feet.Y - low); if (q.Lie > 0) hip.Y = feet.Y + 0.3f; if (!alive) hip = feet + new Vec(0, 0.8f);
            Vec neck = hip + D(180 - q.Lean) * (0.56f * m), head = neck + D(180 - q.Lean * 0.4f) * (0.34f * m), er = neck + D(q.ArmR) * (0.3f * m), hr = er + D(q.ForeR) * (0.3f * m), el = neck + D(q.ArmL) * (0.3f * m), hl = el + D(q.ForeL) * (0.3f * m); var skin = Rgba.Hex(0xF2C9A0);
            void Limb(Vec a, Vec b, float wide, Rgba ink) { Line(a, b, wide * m, ink); }
            for (int pass = 0; pass < 2; pass++)
            {
                float o = pass == 0 ? 0.09f : 0; Rgba I(Rgba x) => pass == 0 ? Rgba.Hex(0x1A1420) : x;
                Limb(neck, el, 0.19f + o, I(c.Lit(0.7f))); Limb(el, hl, 0.17f + o, I(skin.Lit(0.8f))); Limb(hip, hip + ll, 0.24f + o, I(Rgba.Hex(0x3A3F55))); Limb(hip + ll, hip + ll + sl, 0.2f + o, I(Rgba.Hex(0x2B2E40)));
                Limb(hip, hip + lr, 0.24f + o, I(Rgba.Hex(0x4A506C))); Limb(hip + lr, hip + lr + sr, 0.2f + o, I(Rgba.Hex(0x373B52))); Limb(hip, neck, 0.46f + o, I(c)); Limb(head, head, 0.56f + o, I(skin)); Limb(head + new Vec(0, 0.11f), head + new Vec(-face * 0.07f, 0.14f), 0.44f + o * 0.5f, I(c.Lit(0.85f)));
                Limb(neck, er, 0.2f + o, I(c.Lit(0.9f))); Limb(er, hr, 0.18f + o, I(skin));
            }
        }
        void Line(Vec a, Vec b, float wide, Rgba c)
        {
            float r = wide / 2 * k, ax = X(a.X), ay = Y(a.Y), bx = X(b.X), by = Y(b.Y), dx = bx - ax, dy = by - ay, l = Math.Max(1e-4f, dx * dx + dy * dy);
            for (int y = Math.Max(0, (int)(Math.Min(ay, by) - r - 1)); y <= Math.Min(H - 1, Math.Max(ay, by) + r + 1); y++) for (int x = Math.Max(0, (int)(Math.Min(ax, bx) - r - 1)); x <= Math.Min(W - 1, Math.Max(ax, bx) + r + 1); x++)
            { float t = Math.Clamp(((x + 0.5f - ax) * dx + (y + 0.5f - ay) * dy) / l, 0, 1), ex = x + 0.5f - ax - dx * t, ey = y + 0.5f - ay - dy * t, d = MathF.Sqrt(ex * ex + ey * ey) - r; if (d < 0.5f) Blend(x, y, c.Fade(Math.Min(1, 0.5f - d))); }
        }
        Pass(Layer.Front); Pass(Layer.Frost); Pass(Layer.Cover); Pass(Layer.Panel);
        using (var f = File.Create(Path.Combine(_out, name + ".ppm"))) { f.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {W} {H} 255\n")); var line = new byte[W * 3]; for (int y = H - 1; y >= 0; y--) { for (int i = 0; i < line.Length; i++) line[i] = (byte)(Math.Clamp(img[y * W * 3 + i], 0, 1) * 255); f.Write(line); } }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        File.WriteAllLines(Path.Combine(_out, name + ".txt"), show.Words.Select(q => string.Join("\t", X(q.At.X).ToString(inv), (H - Y(q.At.Y)).ToString(inv), (q.Size * k).ToString(inv), q.Align, (int)(q.Color.R * 255), (int)(q.Color.G * 255), (int)(q.Color.B * 255), (int)(q.Color.A * 255), q.Text)));
        Console.WriteLine($"{name}: {show.Pieces.Count} Teile, {show.Words.Count} Texte");
    }
}
