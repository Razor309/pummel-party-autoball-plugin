using System;

namespace Pfeilhagel.Core
{
    public struct Rgba
    {
        public float R, G, B, A;
        public Rgba(float r, float g, float b, float a = 1) { R = r; G = g; B = b; A = a; }
        public static Rgba Hex(int hex, float a = 1) => new Rgba((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, a);
        public Rgba Mix(Rgba o, float t) => new Rgba(R + (o.R - R) * t, G + (o.G - G) * t, B + (o.B - B) * t, A + (o.A - A) * t);
        public Rgba Lit(float f) => new Rgba(R * f, G * f, B * f, A);
        public Rgba Fade(float a) => new Rgba(R, G, B, A * a);
    }

    /// <summary>A picture painted by computing it. No Unity, so the tests can look at it. Row 0 is at the bottom, like in Unity. Sizes in units, not pixels.</summary>
    public sealed class Canvas
    {
        public readonly int W, H; public readonly byte[] Px; public readonly float Scale; readonly float _ox, _oy;

        /// The picture shows the area from (x, y) on, w x h units.
        public Canvas(float x, float y, float w, float h, float scale) { Scale = scale; W = (int)Math.Round(w * scale); H = (int)Math.Round(h * scale); Px = new byte[W * H * 4]; _ox = x; _oy = y; }

        public void Clear(Rgba c) { for (int i = 0; i < W * H; i++) Set(i * 4, c); }
        void Set(int i, Rgba c) { Px[i] = B(c.R); Px[i + 1] = B(c.G); Px[i + 2] = B(c.B); Px[i + 3] = B(c.A); }
        static byte B(float x) => (byte)(x <= 0 ? 0 : x >= 1 ? 255 : x * 255 + 0.5f);

        void Over(int i, Rgba c)
        {
            if (c.A <= 0.002f) return; if (c.A > 1) c.A = 1;
            float under = Px[i + 3] / 255f, all = c.A + under * (1 - c.A), k = c.A / all;
            Px[i] = B(Px[i] / 255f * (1 - k) + c.R * k); Px[i + 1] = B(Px[i + 1] / 255f * (1 - k) + c.G * k); Px[i + 2] = B(Px[i + 2] / 255f * (1 - k) + c.B * k); Px[i + 3] = B(all);
        }

        /// Gives invisible pixels the colour of their neighbours. Otherwise a dark line would show around everything when the picture is made smaller.
        public void Bleed()
        {
            for (int pass = 0; pass < 6; pass++)
            {
                var old = (byte[])Px.Clone();
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    int i = (y * W + x) * 4; if (old[i + 3] != 0 || (old[i] | old[i + 1] | old[i + 2]) != 0) continue; int r = 0, g = 0, b = 0, n = 0;
                    for (int k = 0; k < 4; k++) { int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue; int j = (ny * W + nx) * 4; if (old[j + 3] == 0 && (old[j] | old[j + 1] | old[j + 2]) == 0) continue; r += old[j]; g += old[j + 1]; b += old[j + 2]; n++; }
                    if (n > 0) { Px[i] = (byte)(r / n); Px[i + 1] = (byte)(g / n); Px[i + 2] = (byte)(b / n); }
                }
            }
        }

        public delegate Rgba Ink(float x, float y);
        /// Every pixel of an area gets the colour of its place.
        public void Paint(float x0, float y0, float x1, float y1, Ink ink)
        {
            int a = Math.Max(0, (int)Math.Floor((x0 - _ox) * Scale)), b = Math.Min(W, (int)Math.Ceiling((x1 - _ox) * Scale)), c = Math.Max(0, (int)Math.Floor((y0 - _oy) * Scale)), d = Math.Min(H, (int)Math.Ceiling((y1 - _oy) * Scale));
            for (int y = c; y < d; y++) for (int x = a; x < b; x++) Over((y * W + x) * 4, ink((x + 0.5f) / Scale + _ox, (y + 0.5f) / Scale + _oy));
        }
        public void Paint(Ink ink) => Paint(_ox, _oy, _ox + W / Scale, _oy + H / Scale, ink);

        /// How much of a pixel is covered if the edge is this far away (positive = outside).
        public float Edge(float distance, float soft = 0) { float s = soft > 0 ? soft : 1 / Scale; float t = 0.5f - distance / s; return t <= 0 ? 0 : t >= 1 ? 1 : t; }

        public void Disc(float cx, float cy, float rx, float ry, Rgba c, float soft = 0, float turn = 0)
        {
            float r = Math.Max(rx, ry) + soft + 0.1f, co = (float)Math.Cos(turn * Math.PI / 180), si = (float)Math.Sin(turn * Math.PI / 180), small = Math.Min(rx, ry);
            Paint(cx - r, cy - r, cx + r, cy + r, (x, y) => { float dx = x - cx, dy = y - cy, u = (dx * co + dy * si) / rx, v = (dy * co - dx * si) / ry; return c.Fade(Edge(((float)Math.Sqrt(u * u + v * v) - 1) * small, soft)); });
        }

        /// A line with round ends that may become thinner.
        public void Stroke(float ax, float ay, float bx, float by, float wa, float wb, Rgba c, float soft = 0)
        {
            float w = Math.Max(wa, wb) / 2 + soft + 0.1f, dx = bx - ax, dy = by - ay, l = Math.Max(1e-6f, dx * dx + dy * dy);
            Paint(Math.Min(ax, bx) - w, Math.Min(ay, by) - w, Math.Max(ax, bx) + w, Math.Max(ay, by) + w, (x, y) =>
            {
                float t = M.Clamp(((x - ax) * dx + (y - ay) * dy) / l, 0, 1), ex = x - ax - dx * t, ey = y - ay - dy * t;
                return c.Fade(Edge((float)Math.Sqrt(ex * ex + ey * ey) - (wa + (wb - wa) * t) / 2, soft));
            });
        }

        /// A curve through three points.
        public void Curve(Vec a, Vec b, Vec c, float wa, float wb, Rgba ink)
        {
            const int n = 14; Vec last = a;
            for (int i = 1; i <= n; i++) { float t = i / (float)n; Vec p = a * ((1 - t) * (1 - t)) + b * (2 * t * (1 - t)) + c * (t * t); Stroke(last.X, last.Y, p.X, p.Y, wa + (wb - wa) * (t - 1f / n), wa + (wb - wa) * t, ink); last = p; }
        }

        /// A leaf: pointed at both ends, from a to b, w wide in the middle.
        public void Leaf(Vec a, Vec b, float w, Rgba c, Rgba vein = default)
        {
            Vec d = b - a; float l = d.Length; if (l < 1e-4f) return; d = d * (1 / l); float m = l + w;
            Paint(Math.Min(a.X, b.X) - w, Math.Min(a.Y, b.Y) - w, Math.Max(a.X, b.X) + w, Math.Max(a.Y, b.Y) + w, (x, y) =>
            {
                float u = ((x - a.X) * d.X + (y - a.Y) * d.Y) / l, v = Math.Abs((y - a.Y) * d.X - (x - a.X) * d.Y); if (u <= 0 || u >= 1) return default;
                float half = w / 2 * (float)Math.Pow(Math.Sin(Math.PI * Math.Pow(u, 0.8)), 0.8); var ink = vein.A > 0 ? c.Mix(vein, Edge(v - w * 0.04f, w * 0.05f) * vein.A) : c; return ink.Fade(Edge(v - half));
            });
        }

        public void Box(float x0, float y0, float x1, float y1, float round, Rgba c, float soft = 0)
        {
            float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, hx = (x1 - x0) / 2 - round, hy = (y1 - y0) / 2 - round;
            Paint(x0 - soft - 0.1f, y0 - soft - 0.1f, x1 + soft + 0.1f, y1 + soft + 0.1f, (x, y) =>
            {
                float dx = Math.Abs(x - cx) - hx, dy = Math.Abs(y - cy) - hy, ox = Math.Max(dx, 0), oy = Math.Max(dy, 0);
                return c.Fade(Edge((float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(0, Math.Max(dx, dy)) - round, soft));
            });
        }

        // ---------------------------------------------------------------- noise

        public static float Hash(int x, int y, int seed = 0) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xFFFFFF) / 16777216f; } }
        public static float Noise(float x, float y, int seed = 0)
        {
            int a = M.Floor(x), b = M.Floor(y); float u = x - a, v = y - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            float p = Hash(a, b, seed), q = Hash(a + 1, b, seed), r = Hash(a, b + 1, seed), s = Hash(a + 1, b + 1, seed);
            return p + (q - p) * u + (r - p) * v + (p - q - r + s) * u * v;
        }
    }
}
