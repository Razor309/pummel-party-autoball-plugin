using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BlobVolley.Core;
using BlobVolley.Look;

/// Draws the picture of the game without the game: the same pictures at the same places, put together in memory.
/// bild <folder> writes one PPM per scene, texts are missing.
static class Preview
{
    static Picture[] _pics;

    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _pics = new Picture[(int)Pic.Count];
        for (int i = 0; i < _pics.Length; i++) { long t = clock.ElapsedMilliseconds; _pics[i] = Pictures.Paint((Pic)i); Console.WriteLine($"{(Pic)i}: {_pics[i].Width} x {_pics[i].Height}, {clock.ElapsedMilliseconds - t} ms"); }

        var red = new Rgba(0.85f, 0.1f, 0.08f); var blue = new Rgba(0.08f, 0.16f, 0.9f);
        Rgba[] many = { red, new Rgba(0.1f, 0.7f, 0.2f), new Rgba(0.95f, 0.8f, 0.1f), new Rgba(0.95f, 0.45f, 0.1f), blue, new Rgba(0.6f, 0.2f, 0.8f), new Rgba(0.1f, 0.75f, 0.85f), new Rgba(0.95f, 0.45f, 0.75f) };
        Scene(folder, "aufschlag", 1, 1, new[] { blue, red }, 20, m => { m.Blobs[0].Pos = new Vec(-4.7f, 0); });
        Scene(folder, "ballwechsel", 1, 1, new[] { red, blue }, 3, m => { m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(2.6f, 5.2f), Vel = new Vec(-12, 9) }; m.Blobs[1].Pos = new Vec(3.5f, 2.6f); m.Blobs[0].Pos = new Vec(-2.8f, 0); m.Touches[1] = 2; }, new BlobInput { Move = 1 }, new BlobInput { Jump = true });
        Scene(folder, "viergegenvier", 4, 4, many, 7, m => { m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(-7f, 10f), Vel = new Vec(8, 3) }; m.Touches[0] = 1; m.Blobs[2].Pos.Y = 3; }, new BlobInput { Move = -1 }, new BlobInput());
        // For the preview picture of the mod: closer, without displays. A smash over the net, the title gets the top quarter.
        Scene(folder, "titel", 2, 2, new[] { new Rgba(0.1f, 0.7f, 0.2f), red, blue, new Rgba(0.95f, 0.8f, 0.1f) }, 1, m =>
        {
            m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(-0.3f, 5.55f), Vel = new Vec(14, -13) };
            m.Blobs[1].Pos = new Vec(-1.45f, 3.35f); m.Blobs[1].Vel = new Vec(6, 3); m.Blobs[0].Pos = new Vec(-5.4f, 0); m.Blobs[2].Pos = new Vec(2.6f, 1.9f); m.Blobs[2].Vel = new Vec(-6, 9); m.Blobs[3].Pos = new Vec(5.6f, 0);
        }, close: 10.6f);
        return 0;
    }

    static void Scene(string folder, string name, int left, int right, Rgba[] colors, int frames, Action<Match> set, BlobInput a = default, BlobInput b = default, float close = 0)
    {
        var m = new Match(new Params(), left, right); m.Start(0); set(m);
        var s = new Stage(m, colors); var keys = m.Blobs.Select(x => x.Team == 0 ? a : b).ToArray();
        for (int i = 0; i < frames; i++) { m.Update(1 / 60f, keys); s.Update(1 / 60f, 16f / 9); }
        const int W = 1920, H = 1080; float high = Stage.High(m.Field, 16f / 9), scale = H / high; Vec mid = Stage.Middle(m.Field, high); if (close > 0) { scale = H / close; mid = new Vec(0, close / 2 - 1.3f); }
        var img = new float[W * H * 3];
        foreach (var p in s.Pieces.Where(x => x.On && (close == 0 || x.Pic != Pic.Dot && x.Pic != Pic.White)).OrderBy(x => x.Order)) for (int row = 0; row < p.Rows; row++)
        {
            float turn = p.Angle * MathF.PI / 180, cos = MathF.Cos(turn), sin = MathF.Sin(turn);
            (float x, float y, float u, float v) At(int r, int side) { Vec c = p.Corner(r, side); return ((p.At.X + c.X * cos - c.Y * sin - mid.X) * scale + W / 2f, (p.At.Y + c.X * sin + c.Y * cos - mid.Y) * scale + H / 2f, side, r / (float)p.Rows); }
            var q00 = At(row, 0); var q01 = At(row, 1); var q10 = At(row + 1, 0); var q11 = At(row + 1, 1);
            Triangle(img, W, H, _pics[(int)p.Pic], p.Tint, q00, q01, q11); Triangle(img, W, H, _pics[(int)p.Pic], p.Tint, q00, q11, q10);
        }
        using var f = File.Create(Path.Combine(folder, name + ".ppm")); f.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {W} {H} 255\n"));
        var line = new byte[W * 3]; for (int y = H - 1; y >= 0; y--) { for (int i = 0; i < line.Length; i++) line[i] = (byte)(Math.Clamp(img[y * W * 3 + i], 0, 1) * 255); f.Write(line); }
    }

    static void Triangle(float[] img, int W, int H, Picture pic, Rgba tint, (float x, float y, float u, float v) a, (float x, float y, float u, float v) b, (float x, float y, float u, float v) c)
    {
        float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (MathF.Abs(area) < 1e-6f) return;
        // shrink first if the picture is much finer than the screen, like the smaller copies of a texture in the game
        int step = Math.Max(1, (int)MathF.Round(pic.Height * MathF.Abs(c.v - a.v) / Math.Max(1, MathF.Max(MathF.Abs(c.y - a.y), MathF.Abs(b.y - a.y)))));
        int y0 = Math.Max(0, (int)MathF.Min(a.y, MathF.Min(b.y, c.y))), y1 = Math.Min(H - 1, (int)MathF.Max(a.y, MathF.Max(b.y, c.y))), x0 = Math.Max(0, (int)MathF.Min(a.x, MathF.Min(b.x, c.x))), x1 = Math.Min(W - 1, (int)MathF.Max(a.x, MathF.Max(b.x, c.x)));
        Parallel.For(y0, y1 + 1, y =>
        {
            for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5013f, py = y + 0.5017f, wb = ((px - a.x) * (c.y - a.y) - (c.x - a.x) * (py - a.y)) / area, wc = ((b.x - a.x) * (py - a.y) - (px - a.x) * (b.y - a.y)) / area, wa = 1 - wb - wc;
                // each point belongs to one triangle only
                if (wa < 0 || wb < 0 || wc < 0 || wa == 0 && area < 0) continue;
                var t = Sample(pic, a.u * wa + b.u * wb + c.u * wc, a.v * wa + b.v * wb + c.v * wc, step); float alpha = t.A * tint.A; int i = (y * W + x) * 3;
                img[i] += (t.R * tint.R - img[i]) * alpha; img[i + 1] += (t.G * tint.G - img[i + 1]) * alpha; img[i + 2] += (t.B * tint.B - img[i + 2]) * alpha;
            }
        });
    }

    static Rgba Sample(Picture p, float u, float v, int step)
    {
        float x = u * p.Width - 0.5f * step, y = v * p.Height - 0.5f * step; Rgba sum = default; int n = 0;
        for (int j = 0; j < step; j++) for (int i = 0; i < step; i++)
        {
            float sx = x + i, sy = y + j; int ix = (int)MathF.Floor(sx), iy = (int)MathF.Floor(sy); float fx = sx - ix, fy = sy - iy;
            for (int k = 0; k < 4; k++)
            {
                int o = 4 * (Math.Clamp(iy + (k >> 1), 0, p.Height - 1) * p.Width + Math.Clamp(ix + (k & 1), 0, p.Width - 1)); float w = ((k & 1) == 1 ? fx : 1 - fx) * (k > 1 ? fy : 1 - fy) / 255f;
                sum.R += p.Data[o] * w; sum.G += p.Data[o + 1] * w; sum.B += p.Data[o + 2] * w; sum.A += p.Data[o + 3] * w;
            }
            n++;
        }
        return new Rgba(sum.R / n, sum.G / n, sum.B / n, sum.A / n);
    }
}
