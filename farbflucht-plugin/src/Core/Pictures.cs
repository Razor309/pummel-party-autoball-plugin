using System;

namespace Farbflucht.Core
{
    public struct Shade
    {
        public double R, G, B;
        public static Shade Rgb(int hex) => new Shade { R = (hex >> 16 & 255) / 255.0, G = (hex >> 8 & 255) / 255.0, B = (hex & 255) / 255.0 };
        public static Shade Mix(Shade a, Shade b, double t) => new Shade { R = a.R + (b.R - a.R) * t, G = a.G + (b.G - a.G) * t, B = a.B + (b.B - a.B) * t };
        public double Light => .3 * R + .59 * G + .11 * B;
    }

    /// <summary>A finished picture, 4 bytes per point (red, green, blue, alpha), lowest row first.</summary>
    public sealed class Picture
    {
        public readonly int Width, Height; public readonly byte[] Data;
        public Picture(int w, int h) { Width = w; Height = h; Data = new byte[4 * w * h]; }
        public void Set(int x, int y, Shade c, double a)
        {
            int i = 4 * (y * Width + x); Data[i] = Byte(c.R); Data[i + 1] = Byte(c.G); Data[i + 2] = Byte(c.B); Data[i + 3] = Byte(a);
        }
        static byte Byte(double v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : v * 255 + .5);
    }

    /// <summary>One plane of the scenery: a strip that repeats sideways and moves slower than the course. Share: how much of the movement it makes with it.</summary>
    public sealed class Plane { public double Wide, Bottom, High, Share; public int PixelsWide, PixelsHigh; }

    /// <summary>Colours and pictures. Everything is computed, nothing is loaded and nothing comes from the original. Without Unity, so it can be looked at without the game (tests: bild).</summary>
    public static class Pictures
    {
        // Per colour: ground, mark on bars, and the steps of the scenery (sky, far, near). Marks differ in shape AND in lightness from the ground.
        public static readonly Shade[] Ground = { Shade.Rgb(0xB4E61E), Shade.Rgb(0x6E0A78), Shade.Rgb(0xE65A14), Shade.Rgb(0x2A9DF0), Shade.Rgb(0x101010) };
        public static readonly Shade[] Mark = { Shade.Rgb(0x3F7A06), Shade.Rgb(0xD58BE0), Shade.Rgb(0x641C00), Shade.Rgb(0xD6F0FF), Shade.Rgb(0x101010) };
        public static readonly Shade Edge = Shade.Rgb(0x6A6A6A);        // thin line on top of what is black, it stands out from the dark scenery
        static readonly Shade White = Shade.Rgb(0xFFFFFF), Black = Shade.Rgb(0x000000);
        public static Shade Sky(int hue) => Shade.Mix(Ground[hue], White, hue == 1 ? .10 : .16);
        public static Shade Far(int hue) => Shade.Mix(Ground[hue], Black, hue == 1 ? .15 : .10);
        public static Shade Near(int hue) => Shade.Mix(Ground[hue], Black, hue == 1 ? .32 : .21);
        /// How strongly the mark shows in the background, where it must not compete with the bars.
        public const double Faint = .10;

        public static readonly Plane SkyPlane = new Plane { Wide = 60, Bottom = 3, High = 15, Share = .06, PixelsWide = 1024, PixelsHigh = 256 };
        public static readonly Plane FarPlane = new Plane { Wide = 56, Bottom = -3, High = 14, Share = .22, PixelsWide = 2048, PixelsHigh = 512 };
        public static readonly Plane NearPlane = new Plane { Wide = 42, Bottom = -3, High = 10.5, Share = .5, PixelsWide = 2048, PixelsHigh = 512 };
        public const double FieldTile = 4.4, FieldShare = .5;        // the marks in the background: size of the repeated piece; moves with the near plane

        // ---------------------------------------------------------------- marks

        /// <summary>Mark of a colour, 1 = mark, 0 = ground. One piece is 2 wide and 1 high and repeats in both directions.</summary>
        static double MarkAt(int hue, double u, double v, double soft)
        {
            u -= 2 * Math.Floor(u / 2); v -= Math.Floor(v); double c = u - Math.Floor(u), d;
            switch (hue)
            {
                case 0: d = .29 - Math.Sqrt((c - .5) * (c - .5) + (v - .5) * (v - .5)); break;                       // dots
                case 1: { double s = u / .5 + v; s -= Math.Floor(s); d = (.21 - Math.Abs(s - .5)) * .447; break; }    // slanted strokes
                case 2: d = Math.Min(v - .1, (.92 - v - 1.64 * Math.Abs(c - .5)) * .52); break;                      // triangles, side by side like teeth
                default: d = .15 - Math.Abs(v - .5 - .2 * Math.Sin(2 * Math.PI * u)) * .72; break;                   // waves
            }
            return Clamp(d / soft + .5);
        }

        /// <summary>Bars and pillars: ground and mark in full strength.</summary>
        public static Picture Bar(int hue)
        {
            var p = new Picture(256, 128);
            Each(p, (x, y) => p.Set(x, y, Shade.Mix(Ground[hue], Mark[hue], MarkAt(hue, (x + .5) / 128, (y + .5) / 128, .02)), 1));
            return p;
        }

        /// <summary>Background: every second row is shifted by half, only faint.</summary>
        public static Picture Field(int hue)
        {
            var p = new Picture(256, 256);
            Each(p, (x, y) =>
            {
                double v = (y + .5) / 128, u = (x + .5) / 128 + (v >= 1 && hue != 1 ? .5 : 0);
                p.Set(x, y, Shade.Mix(Ground[hue], Mark[hue], Faint * (hue == 0 ? 1.4 : hue == 2 ? 1.3 : 1) * MarkAt(hue, u, v, .02)), 1);
            });
            return p;
        }

        // ---------------------------------------------------------------- scenery

        /// <summary>Shapes with smooth edges in one colour. Units of the course; what leaves on one side comes in on the other.</summary>
        sealed class Ink
        {
            readonly int _w, _h; readonly double _scale, _bottom, _wide; readonly float[] _a;
            public Ink(Plane p) { _w = p.PixelsWide; _h = p.PixelsHigh; _wide = p.Wide; _scale = _w / p.Wide; _bottom = p.Bottom; _a = new float[_w * _h]; }

            /// <param name="depth">how far inside a point is, in units</param>
            void Draw(double x0, double x1, double y0, double y1, Func<double, double, double> depth, bool cut)
            {
                int fromX = (int)Math.Floor((x0 - .1) * _scale), toX = (int)Math.Ceiling((x1 + .1) * _scale), fromY = Math.Max(0, (int)((y0 - .1 - _bottom) * _scale)), toY = Math.Min(_h - 1, (int)((y1 + .1 - _bottom) * _scale));
                for (int y = fromY; y <= toY; y++)
                    for (int x = fromX; x <= toX; x++)
                    {
                        float c = (float)Clamp(depth((x + .5) / _scale, (y + .5) / _scale + _bottom) * _scale + .5); if (c == 0) continue;
                        int i = y * _w + (x % _w + _w) % _w; _a[i] = cut ? Math.Min(_a[i], 1 - c) : Math.Max(_a[i], c);
                    }
            }
            public void Box(double x0, double x1, double y0, double y1, bool cut = false) => Draw(x0, x1, y0, y1, (x, y) => Math.Min(Math.Min(x - x0, x1 - x), Math.Min(y - y0, y1 - y)), cut);
            public void Disc(double cx, double cy, double r, double flat = 1) => Draw(cx - r, cx + r, cy - r * flat, cy + r * flat, (x, y) => r - Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) / (flat * flat)), false);
            public void Line(double x0, double y0, double x1, double y1, double wide)
            {
                double dx = x1 - x0, dy = y1 - y0, l = dx * dx + dy * dy, m = wide / 2;
                Draw(Math.Min(x0, x1) - m, Math.Max(x0, x1) + m, Math.Min(y0, y1) - m, Math.Max(y0, y1) + m, (x, y) => { double t = Clamp(((x - x0) * dx + (y - y0) * dy) / l), ex = x - x0 - t * dx, ey = y - y0 - t * dy; return m - Math.Sqrt(ex * ex + ey * ey); }, false);
            }
            public void Roof(double x0, double x1, double y, double high) { double mid = (x0 + x1) / 2, half = (x1 - x0) / 2, n = high / Math.Sqrt(high * high + half * half); Draw(x0, x1, y, y + high, (x, z) => Math.Min(z - y + .1, (half - Math.Abs(x - mid) - (z - y) * half / high) * n), false); }

            public Picture Finish() { var p = new Picture(_w, _h); for (int y = 0; y < _h; y++) for (int x = 0; x < _w; x++) p.Set(x, y, White, _a[y * _w + x]); return p; }
        }

        /// Moon and clouds.
        public static Picture SkyPicture()
        {
            var i = new Ink(SkyPlane); i.Disc(20, 13.2, 2.1);
            foreach (var (x, y, s) in new[] { (5.0, 10.5, 1.0), (31, 14.2, .8), (41, 9.6, 1.25), (53, 12.8, .9) }) { i.Disc(x, y, 1.1 * s); i.Disc(x + 1.3 * s, y + .35 * s, 1.35 * s); i.Disc(x + 2.8 * s, y, 1.0 * s); i.Box(x - 1.6 * s, x + 4.3 * s, y - 1.1 * s, y - .35 * s); i.Disc(x - 1.2 * s, y - .72 * s, .38 * s); i.Disc(x + 4.1 * s, y - .72 * s, .38 * s); }
            return i.Finish();
        }

        /// High houses and two cranes.
        public static Picture FarPicture()
        {
            var i = new Ink(FarPlane); var r = new Random(11); i.Box(-1, 57, -4, 1.2);
            for (double x = 0; x < 55;)
            {
                double w = 2.4 + 2.6 * r.NextDouble(), h = 3.4 + 4.6 * r.NextDouble() * r.NextDouble() + (r.Next(4) == 0 ? 1.8 : 0); if (x + w > 56) w = 56 - x;
                i.Box(x, x + w, 0, h);
                switch (r.Next(4)) { case 0: i.Box(x + .3 * w, x + .7 * w, h - .1, h + .7); break; case 1: i.Line(x + .6 * w, h, x + .6 * w, h + 1.7, .12); break; case 2: i.Roof(x, x + w, h, .9); break; }
                for (double wy = 1.7; wy < h - .5; wy += .85) for (double wx = x + .4; wx < x + w - .55; wx += .75) if (r.NextDouble() < .42) i.Box(wx, wx + .34, wy, wy + .42, true);
                x += w + (r.Next(3) == 0 ? .8 : 0);
            }
            Crane(i, 13.5, 9.2, 6.2, 1); Crane(i, 40, 8.2, 5.4, -1);
            return i.Finish();
        }

        static void Crane(Ink i, double x, double high, double arm, int way)
        {
            i.Line(x - .22, 0, x - .22, high, .1); i.Line(x + .22, 0, x + .22, high, .1);
            for (double y = 3; y < high - .3; y += .62) { i.Line(x - .22, y, x + .22, y + .62, .07); i.Line(x + .22, y, x - .22, y + .62, .07); }
            i.Line(x - way * 1.9, high, x + way * arm, high, .13); i.Line(x - way * 1.9, high + .42, x + way * arm * .96, high + .26, .07); i.Line(x, high, x, high + 1.3, .14);
            for (double a = -1.8; a < arm - .3; a += .6) i.Line(x + way * a, high, x + way * (a + .3), high + .36, .06);
            i.Line(x, high + 1.3, x + way * arm * .75, high + .3, .05); i.Line(x, high + 1.3, x - way * 1.8, high + .4, .05);
            i.Box(x - 1.9 * way - .45, x - 1.9 * way + .45, high - .75, high + .1); i.Box(x - .38, x + .38, high - .62, high);
            i.Line(x + way * arm * .7, high, x + way * arm * .7, high - 2.1, .05); i.Box(x + way * arm * .7 - .45, x + way * arm * .7 + .45, high - 2.5, high - 2.05);
        }

        /// Low houses with gardens and trees.
        public static Picture NearPicture()
        {
            var i = new Ink(NearPlane); var r = new Random(5); i.Box(-1, 43, -4, .7);
            for (double x = .5; x < 38;)
            {
                double w = 3.2 + 1.8 * r.NextDouble(), h = 2 + 1.3 * r.NextDouble(); if (x + w > 41) break;
                i.Box(x, x + w, 0, h); i.Roof(x - .35, x + w + .35, h, 1.3 + .6 * r.NextDouble()); if (r.Next(2) == 0) i.Box(x + .7 * w, x + .7 * w + .5, h, h + 1.5);
                for (double wx = x + .55; wx < x + w - .9; wx += 1.25) { i.Box(wx, wx + .32, 1.15, 1.75, true); i.Box(wx + .4, wx + .72, 1.15, 1.75, true); }
                x += w + .5; int trees = 1 + r.Next(2);
                for (int k = 0; k < trees && x < 39; k++)
                {
                    double t = 2.1 + 1.5 * r.NextDouble(), at = x + .9; i.Line(at, 0, at, t, .22);
                    if (r.Next(3) == 0) { i.Roof(at - .95, at + .95, t - 1.3, 1.4); i.Roof(at - .75, at + .75, t - .45, 1.3); i.Roof(at - .5, at + .5, t + .35, 1.1); }
                    else { i.Disc(at, t + .3, .95); i.Disc(at - .65, t - .15, .7); i.Disc(at + .65, t - .1, .75); }
                    x += 1.9;
                }
            }
            for (double x = 0; x < 42; x += .42) i.Box(x + .1, x + .26, .6, 1.12); i.Box(-1, 43, .82, .92);
            return i.Finish();
        }

        // ---------------------------------------------------------------- single things, one picture each, -1 to 1

        static double Disc(double x, double y, double cx, double cy, double r) => r - Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static double Box(double x, double y, double x0, double x1, double y0, double y1) => Math.Min(Math.Min(x - x0, x1 - x), Math.Min(y - y0, y1 - y));
        static double Rounded(double x, double y, double cx, double cy, double hx, double hy, double r) { double dx = Math.Max(0, Math.Abs(x - cx) - hx + r), dy = Math.Max(0, Math.Abs(y - cy) - hy + r); return r - Math.Sqrt(dx * dx + dy * dy); }

        /// White with a black rim, so it can be tinted in the colour of the player.
        static Picture Paint(int size, Func<double, double, (double In, double Light)> shape, double rim)
        {
            var p = new Picture(size, size);
            Each(p, (x, y) =>
            {
                double u = (x + .5) / size * 2 - 1, v = (y + .5) / size * 2 - 1, s = size / 2.0; var (d, light) = shape(u, v);
                p.Set(x, y, new Shade { R = light, G = light, B = light }.Times(Clamp(d * s + .5)), Clamp((d + rim) * s + .5));
            });
            return p;
        }
        static Shade Times(this Shade c, double f) => new Shade { R = c.R * f, G = c.G * f, B = c.B * f };

        /// Own shape: broad head, big round eyes, three teeth.
        public static Picture Skull() => Paint(256, (x, y) =>
        {
            double head = Rounded(x, y, 0, .2, .74, .6, .5), jaw = Rounded(x, y, 0, -.5, .44, .3, .12), d = Math.Max(head, jaw);
            d = Math.Min(d, -Math.Max(Disc(x, y, -.33, .12, .235), Disc(x, y, .33, .12, .235))); d = Math.Min(d, -Math.Min(y + .32, (-.08 - y - 1.6 * Math.Abs(x)) * .53));
            foreach (double t in new[] { -.16, .16 }) d = Math.Min(d, -Box(x, y, t - .03, t + .03, -.9, -.52));
            return (d, 1);
        }, .09);

        public static Picture Cup()
        {
            var p = new Picture(256, 256); Shade gold = Shade.Rgb(0xFFC61A), shine = Shade.Rgb(0xFFF2B0), dark = Shade.Rgb(0xC98200), rim = Shade.Rgb(0x201400);
            Each(p, (px, py) =>
            {
                double x = (px + .5) / 128 - 1, y = (py + .5) / 128 - 1, half = .52 - .42 * Math.Pow(Clamp((.62 - y) / .82), 2.2);
                double bowl = Math.Min(Math.Min(.66 - y, y + .2), (half - Math.Abs(x)) * .85), lip = Rounded(x, y, 0, .66, .6, .09, .08), stem = Box(x, y, -.09, .09, -.55, -.1), foot = Rounded(x, y, 0, -.66, .4, .14, .06);
                double r = Math.Sqrt((Math.Abs(x) - .52) * (Math.Abs(x) - .52) + (y - .32) * (y - .32)), ear = Math.Min(.075 - Math.Abs(r - .24), Math.Abs(x) - .4);
                double d = Math.Max(Math.Max(Math.Max(bowl, lip), Math.Max(stem, foot)), ear); var c = x > .16 || foot > 0 && y < -.66 ? dark : gold; if (bowl > 0 && x > -.34 && x < -.2 && y > .02) c = shine;
                p.Set(px, py, Shade.Mix(rim, c, Clamp(d * 128 + .5)), Clamp((d + .07) * 128 + .5));
            });
            return p;
        }

        /// Twelve points.
        public static Picture Star() => Paint(256, (x, y) => { double r = Math.Sqrt(x * x + y * y), a = Math.Atan2(y, x) / (Math.PI / 6); a = Math.Abs(a - Math.Floor(a) - .5) * 2; return ((.7 + .24 * a - r) * .8, 1); }, .035);

        static void Each(Picture p, Action<int, int> f) { for (int y = 0; y < p.Height; y++) for (int x = 0; x < p.Width; x++) f(x, y); }
        static double Clamp(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}
