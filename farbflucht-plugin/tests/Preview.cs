using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Farbflucht.Core;

/// bild <folder>: draws moments of a race without the game, from the same pictures, colours and edge as the plugin. Figures are only stand-ins, texts are missing.
static class Preview
{
    const int W = 1920, H = 1080;
    static Picture[] _bar, _field; static Picture _sky, _far, _near, _skull, _cup, _star;

    static (double R, double G, double B, double A) Sample(Picture p, double u, double v, bool wrapV)
    {
        double x = (u - Math.Floor(u)) * p.Width - .5, y = (wrapV ? v - Math.Floor(v) : Math.Clamp(v, 0, 1)) * p.Height - .5; int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y); double fx = x - x0, fy = y - y0, r = 0, g = 0, b = 0, a = 0;
        for (int k = 0; k < 4; k++)
        {
            int xx = (x0 + (k & 1) + p.Width) % p.Width, yy = wrapV ? (y0 + (k >> 1) + p.Height) % p.Height : Math.Clamp(y0 + (k >> 1), 0, p.Height - 1), i = 4 * (yy * p.Width + xx); double w = ((k & 1) == 0 ? 1 - fx : fx) * ((k >> 1) == 0 ? 1 - fy : fy);
            r += w * p.Data[i]; g += w * p.Data[i + 1]; b += w * p.Data[i + 2]; a += w * p.Data[i + 3];
        }
        return (r / 255, g / 255, b / 255, a / 255);
    }
    static Shade Over(Shade under, Shade c, double a) => Shade.Mix(under, c, a);

    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder); var w = Stopwatch.StartNew();
        _bar = Enumerable.Range(0, 4).Select(Pictures.Bar).ToArray(); _field = Enumerable.Range(0, 4).Select(Pictures.Field).ToArray(); _sky = Pictures.SkyPicture(); _far = Pictures.FarPicture(); _near = Pictures.NearPicture(); _skull = Pictures.Skull(); _cup = Pictures.Cup(); _star = Pictures.Star();
        Console.WriteLine($"Bilder gerechnet in {w.ElapsedMilliseconds} ms");
        foreach (var (name, t, left) in new[] { ("start", .22, 0.0), ("tueren", 1.62 * 2 + .7, 24.0), ("gitter", 1.62 * 5 + .74, 53.0), ("gitter-blau", 1.62 * 3 + 1.2, 50.0), ("saeulen", 1.62 * 6 + .3, 84.0), ("ziel", 1.62 * 8 + 1.3, 142.0) }) Draw(Path.Combine(folder, name + ".ppm"), t, left);
        return 0;
    }

    static void Draw(string file, double t, double left)
    {
        var p = new Params(); var track = Track.Stadtrand(); var f = Front.At(t, p); Layout.View(W / (double)H, p[P.BarShare], out double half, out double middle); var img = new byte[W * H * 3];
        Parallel.For(0, H, py =>
        {
            double y = middle + half - (py + .5) / H * 2 * half;
            for (int px = 0; px < W; px++)
            {
                double x = left + Sim.Width / 2 + ((px + .5) / W - .5) * 2 * half * W / H; double e = f.Edge(y, left); int hue = (int)(x < e ? f.New : f.Old);
                Shade c; { double s = Pictures.FieldTile, q = x - left * (1 - Pictures.FieldShare); var z = Sample(_field[hue], q / s, y / s, true); c = new Shade { R = z.R, G = z.G, B = z.B }; }
                foreach (var (pic, plane, tone) in new[] { (_sky, Pictures.SkyPlane, Pictures.Sky(hue)), (_far, Pictures.FarPlane, Pictures.Far(hue)), (_near, Pictures.NearPlane, Pictures.Near(hue)) })
                { double v = (y - plane.Bottom) / plane.High; if (v >= 1) continue; var z = Sample(pic, (x - left * (1 - plane.Share)) / plane.Wide, v, false); c = Over(c, tone, z.A); }
                if (x > e && x < e + Look.ShadowWide) c = Over(c, new Shade(), Look.ShadowDark * (1 - (x - e) / Look.ShadowWide));
                foreach (int i in track.Near(x))
                {
                    var q = track.Parts[i]; if (x < q.X0 || x > q.X1 || y < q.Y0 || y > q.Y1) continue;
                    if (q.Hue == Hue.Black) { c = Pictures.Ground[4]; if (q.Y1 - y < Look.EdgeHigh) c = Pictures.Edge; continue; }
                    f.Visible(q.Hue, y, left, q.X0, q.X1, out double a, out double b); if (x < a || x > b) continue;
                    Look.Marks(q, out double tilesX, out double tilesY); var z = Sample(_bar[(int)q.Hue], (x - q.X0) / (q.X1 - q.X0) * tilesX, (y - q.Y0) / (q.Y1 - q.Y0) * tilesY, true); c = new Shade { R = z.R, G = z.G, B = z.B };
                }
                void Thing(Picture pic, double cx, double cy, double size, double tint) { double u = (x - cx) / size / 2 + .5, v = (y - cy) / size / 2 + .5; if (u < 0 || u > 1 || v < 0 || v > 1) return; var z = Sample(pic, u, v, false); c = Over(c, new Shade { R = z.R, G = z.G * tint, B = z.B * tint }, z.A); }
                Thing(_star, 170, 3.6, 2.3, 1); Thing(_cup, 170, 3.6, 1.25, 1); Thing(_skull, left + 8, 1.2, .95, .35);
                for (int i = 0; i < 4; i++) { double fx = left + 11 + 4 * i, fy = i % 2 == 0 ? 0 : 2.8; if (Math.Abs(x - fx) < .4 && y > fy && y < fy + 1.75) c = new[] { Shade.Rgb(0xCC2020), Shade.Rgb(0x30B040), Shade.Rgb(0x3040D0), Shade.Rgb(0xE0E0E0) }[i]; }
                if (y < -2.68 * .28) c = Shade.Rgb(0x2A2D33);
                int k = 3 * (py * W + px); img[k] = (byte)(c.R * 255); img[k + 1] = (byte)(c.G * 255); img[k + 2] = (byte)(c.B * 255);
            }
        });
        using var o = File.Create(file); o.Write(System.Text.Encoding.ASCII.GetBytes($"P6 {W} {H} 255\n")); o.Write(img);
    }
}
