using System;

namespace Pfeilhagel.Core
{
    public enum Pic : byte { House, White, Dot, Glow, Arrow, Fletch, Seedling, Pod, Shield, Petal, Shard, Bow, Feather, Wreath, Ring, Frost, Count }

    /// <summary>Everything that is seen, painted at the start: an old botanical garden at night. Nothing is loaded, nothing comes from another game.</summary>
    public static class Art
    {
        struct Theme { public int Sky, Low, Glass, Stone, StoneDark, Edge, Moss, Moss2, Plant, Plank, Flower; }
        static readonly Theme[] Themes =
        {
            new Theme { Sky = 0x0E1B33, Low = 0x24505A, Glass = 0x6FB3B0, Stone = 0xA85F45, StoneDark = 0x6E382C, Edge = 0xE0997A, Moss = 0x6FAE4A, Moss2 = 0x9AD36A, Plant = 0x123A3C, Plank = 0xC08A4E, Flower = 0xFFD36B },   // palms, terracotta
            new Theme { Sky = 0x0D1838, Low = 0x1F4C70, Glass = 0x7FB4DA, Stone = 0x5F7893, StoneDark = 0x36495F, Edge = 0xA9C4DA, Moss = 0x3F9E86, Moss2 = 0x7ADBB8, Plant = 0x112F4A, Plank = 0x9A8260, Flower = 0xFF9EC4 },   // lilies, blue stone
            new Theme { Sky = 0x23173A, Low = 0x6A3F55, Glass = 0xD79C8E, Stone = 0xBE9257, StoneDark = 0x7C5732, Edge = 0xF0CE93, Moss = 0x8FA648, Moss2 = 0xC7D873, Plant = 0x35203F, Plank = 0x9C6A3F, Flower = 0xFF7A5C },   // cacti, sandstone
            new Theme { Sky = 0x1A1236, Low = 0x47306E, Glass = 0xB39AE0, Stone = 0x7A5470, StoneDark = 0x49304A, Edge = 0xC79ABF, Moss = 0x4F9A5C, Moss2 = 0x8ED47C, Plant = 0x23194A, Plank = 0xB07A52, Flower = 0xF58CFF },   // orchids, dark wood
        };

        // ---------------------------------------------------------------- a whole house, 42 x 24

        public static Canvas House(int index, float scale)
        {
            var l = Levels.All[index]; var t = Themes[index % Themes.Length]; var c = new Canvas(0, 0, Level.W, Level.H, scale); var r = new Random(index * 7 + 1);
            Rgba sky = Rgba.Hex(t.Sky), low = Rgba.Hex(t.Low), glass = Rgba.Hex(t.Glass), plant = Rgba.Hex(t.Plant);
            float mx = 9 + index * 8, my = 18.2f;
            c.Paint((x, y) =>
            {
                float d = (float)Math.Sqrt((x - mx) * (x - mx) + (y - my) * (y - my)); var a = low.Mix(sky, (float)Math.Pow(M.Clamp(y / 24, 0, 1), 0.7)); a = a.Lit(0.92f + 0.16f * Canvas.Noise(x * 0.25f, y * 0.35f, index));
                return a.Mix(Rgba.Hex(0xE8F0D8), 0.42f * (float)Math.Exp(-d * 0.42f)).Lit(1);
            });
            for (int i = 0; i < 90; i++) { float x = (float)r.NextDouble() * 42, y = 9 + (float)r.NextDouble() * 15, s = 0.02f + 0.035f * (float)r.NextDouble(); c.Disc(x, y, s, s, new Rgba(0.9f, 0.95f, 1, 0.55f), 0.03f); }
            c.Disc(mx, my, 1.9f, 1.9f, Rgba.Hex(0xF3F1D2, 0.92f)); c.Disc(mx - 0.5f, my + 0.4f, 0.45f, 0.38f, Rgba.Hex(0xD9D8B4, 0.5f), 0.1f); c.Disc(mx + 0.6f, my - 0.5f, 0.3f, 0.28f, Rgba.Hex(0xD9D8B4, 0.5f), 0.1f);

            Glass(c, glass, index); Plants(c, index, plant.Mix(low, 0.35f), r, 0.9f); Plants(c, index, plant, r, 0.6f);
            c.Paint(0, 0, 42, 9, (x, y) => low.Mix(new Rgba(0.75f, 0.95f, 0.9f), 0.35f).Fade(0.22f * M.Clamp(1 - y / 9, 0, 1) * (0.5f + Canvas.Noise(x * 0.4f, y * 0.9f, 5))));
            // keeps the background back, so figures and arrows stand out
            c.Paint((x, y) => sky.Lit(0.5f).Fade(0.24f));

            Shadows(c, l); Blocks(c, l, t, index); Growth(c, l, t, r);
            return c;
        }

        /// Iron ribs and panes of the glass roof.
        static void Glass(Canvas c, Rgba glass, int seed)
        {
            float Arch(float x, float h) { float u = (x - 21) / 24; return h * (float)Math.Sqrt(Math.Max(0, 1 - u * u)); }
            c.Paint((x, y) =>
            {
                float iron = 0, u = (x - 21) / Math.Max(0.35f, (float)Math.Sqrt(Math.Max(0.02, 1 - Math.Pow(y / 34, 2)))) / 3.5f;
                float rib = Math.Abs(u - (float)Math.Round(u)) * 3.5f; iron = Math.Max(iron, c.Edge(rib - 0.045f, 0.04f));
                for (int k = 0; k < 6; k++) { float d = Math.Abs(y - Arch(x, 6 + k * 4.4f)); iron = Math.Max(iron, c.Edge(d - (k == 5 ? 0.13f : 0.05f), 0.05f)); }
                int row = 0; for (int k = 0; k < 6; k++) if (y > Arch(x, 6 + k * 4.4f)) row = k + 1;
                float pane = Canvas.Hash((int)Math.Round(u), row, seed), shine = pane > 0.72f ? 0.10f * (0.5f + 0.5f * (float)Math.Sin((x + y) * 1.7f)) : 0;
                return glass.Lit(iron > 0.3f ? 0.62f : 1).Fade(Math.Max(iron * 0.5f, 0.03f + 0.07f * pane + shine));
            });
        }

        static void Plants(Canvas c, int kind, Rgba ink, Random r, float size)
        {
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
            int n = kind == 2 ? 9 : 8;
            for (int i = 0; i < n; i++)
            {
                float x = (i + R(0.15f, 0.85f)) * 42 / n, tall = R(5, 13) * (0.55f + size * 0.6f);
                if (kind == 0)                                  // palms
                {
                    float lean = R(-1.5f, 1.5f); var top = new Vec(x + lean, tall); c.Curve(new Vec(x, -0.5f), new Vec(x - lean * 0.3f, tall * 0.5f), top, 0.6f * size, 0.32f * size, ink);
                    for (int k = 0; k < 9; k++) { float a = -25 + k * 230f / 8, len = R(2.6f, 4) * size * 1.3f; var tip = top + Vec.At(a, len) + new Vec(0, -len * 0.45f); Vec mid = top + Vec.At(a, len * 0.6f) + new Vec(0, 0.35f); c.Curve(top, mid, tip, 0.12f, 0.04f, ink); for (int q = 1; q < 9; q++) { float s = q / 9f; Vec p = top * ((1 - s) * (1 - s)) + mid * (2 * s * (1 - s)) + tip * (s * s); c.Leaf(p, p + new Vec((tip.X - top.X) * 0.08f + R(-0.15f, 0.15f), -0.95f * size * (1.25f - s)), 0.17f * size, ink); } }
                }
                else if (kind == 1)                             // reeds and big round leaves on stalks
                {
                    for (int k = 0; k < 7; k++) { float dx = R(-1.6f, 1.6f); c.Leaf(new Vec(x + dx * 0.4f, -0.5f), new Vec(x + dx * 1.6f, tall * R(0.5f, 1)), 0.34f * size, ink); }
                    float h = tall * R(0.35f, 0.75f), lx = x + R(-2, 2); c.Curve(new Vec(x, 0), new Vec(x, h * 0.6f), new Vec(lx, h), 0.14f, 0.1f, ink); c.Disc(lx, h, 1.5f * size, 0.42f * size, ink, 0, R(-14, 14));
                }
                else if (kind == 2)                             // cacti
                {
                    float w = R(0.8f, 1.3f) * size * 1.3f, h = tall * 0.85f; c.Stroke(x, -1, x, h, w, w * 0.9f, ink);
                    for (int side = -1; side <= 1; side += 2) { float from = h * R(0.3f, 0.6f), out1 = w * R(1.2f, 1.7f), up = h * R(0.2f, 0.35f); c.Stroke(x, from, x + side * out1, from, w * 0.6f, w * 0.6f, ink); c.Stroke(x + side * out1, from, x + side * out1, from + up, w * 0.6f, w * 0.55f, ink); }
                }
                else                                            // hanging orchids and vines
                {
                    float y = 24, wx = x; for (int k = 0; k < 8; k++) { float ny = y - tall * 0.13f, nx = x + (float)Math.Sin(k * 0.9f + i) * 0.7f; c.Stroke(wx, y, nx, ny, 0.12f, 0.1f, ink); c.Leaf(new Vec(nx, ny), new Vec(nx + (k % 2 * 2 - 1) * 1.3f * size, ny - 0.7f), 0.5f * size, ink); wx = nx; y = ny; }
                    for (int k = 0; k < 5; k++) c.Leaf(new Vec(wx, y), new Vec(wx, y) + Vec.At(k * 72 + 20, 1.0f * size), 0.62f * size, ink.Lit(1.35f));
                    c.Leaf(new Vec(x + 2, -0.4f), new Vec(x + R(0, 4), tall * 0.5f), 0.9f * size, ink); c.Leaf(new Vec(x + 2, -0.4f), new Vec(x + R(1, 6), tall * 0.35f), 0.9f * size, ink);
                }
            }
        }

        static void Shadows(Canvas c, Level l)
        {
            for (int y = 0; y < 24; y++) for (int x = 0; x < 42; x++) if (l.Solid(x, y)) c.Box(x + 0.12f, y - 0.32f, x + 1.12f, y + 0.68f, 0.1f, new Rgba(0, 0, 0.03f, 0.34f), 0.3f);
        }

        static void Blocks(Canvas c, Level l, Theme t, int seed)
        {
            Rgba stone = Rgba.Hex(t.Stone), dark = Rgba.Hex(t.StoneDark), edge = Rgba.Hex(t.Edge), plank = Rgba.Hex(t.Plank);
            for (int ty = 0; ty < 24; ty++) for (int tx = 0; tx < 42; tx++)
            {
                int kind = l.Tile(tx, ty); if (kind == 0) continue; int X = tx, Y = ty;
                if (kind == 2)
                {
                    bool left = l.Tile(X - 1, Y) == 0, right = l.Tile(X + 1, Y) == 0;
                    c.Paint(X, Y + 0.6f, X + 1, Y + 1, (x, y) => { float v = y - Y; if (v < 0.70f) return default; var a = plank.Lit(0.82f + 0.25f * Canvas.Noise(x * 1.5f, y * 14, seed)); if (v > 0.93f) a = a.Mix(new Rgba(1, 0.95f, 0.8f), 0.45f); if (v < 0.75f) a = a.Lit(0.6f); return a; });
                    if (left || right || (X & 3) == 0) { float bx = left ? X + 0.12f : right ? X + 0.88f : X + 0.5f; c.Stroke(bx, Y + 0.7f, bx, Y + 0.32f, 0.08f, 0.08f, dark.Lit(0.7f)); float s = left ? 1 : right ? -1 : 0; if (s != 0) c.Curve(new Vec(bx, Y + 0.32f), new Vec(bx + s * 0.1f, Y + 0.62f), new Vec(bx + s * 0.45f, Y + 0.7f), 0.07f, 0.06f, dark.Lit(0.7f)); }
                    continue;
                }
                bool up = !l.Solid(X, Y + 1), down = !l.Solid(X, Y - 1), le = !l.Solid(X - 1, Y), ri = !l.Solid(X + 1, Y);
                c.Paint(X, Y, X + 1, Y + 1, (x, y) =>
                {
                    float u = x - X, v = y - Y;
                    // bricks: two rows in each tile, every second one shifted
                    int row = (int)(y * 2); float bx = x / 1.0f + (row & 1) * 0.5f; int col = M.Floor(bx); float fu = bx - col, fv = y * 2 - row;
                    float joint = Math.Min(Math.Min(fu, 1 - fu), Math.Min(fv, 1 - fv) * 0.5f);
                    var a = stone.Lit(0.80f + 0.22f * Canvas.Hash(col, row, seed) + 0.12f * (Canvas.Noise(x * 7, y * 7, seed) - 0.5f));
                    if (joint < 0.035f) a = dark.Lit(0.85f); else if (fv > 0.86f) a = a.Mix(edge, 0.25f); else if (fv < 0.16f) a = a.Mix(dark, 0.3f);
                    float deep = 0; if (!up && !down && !le && !ri) deep = 0.28f; a = a.Mix(dark, deep);
                    float rim = Math.Min(Math.Min(le ? u : 9, ri ? 1 - u : 9), Math.Min(down ? v : 9, 9)); if (rim < 0.07f) a = dark.Lit(0.55f); else if (rim < 0.14f && (le && u < 0.14f)) a = a.Mix(edge, 0.55f);
                    if (up && v > 0.93f) a = edge;
                    return a;
                });
            }
        }

        /// Moss, tufts, flowers and hanging roots.
        static void Growth(Canvas c, Level l, Theme t, Random r)
        {
            float R(float a, float b) => a + (b - a) * (float)r.NextDouble(); Rgba moss = Rgba.Hex(t.Moss), light = Rgba.Hex(t.Moss2), flower = Rgba.Hex(t.Flower);
            for (int y = 0; y < 24; y++) for (int x = 0; x < 42; x++)
            {
                if (!l.Solid(x, y)) continue;
                if (!l.Solid(x, y + 1))
                {
                    int X = x, Y = y; c.Paint(x, y + 0.5f, x + 1, y + 1, (px, py) => { float d = 0.13f + 0.16f * Canvas.Noise(px * 3.2f, 1, Y) + 0.09f * Canvas.Noise(px * 11, 2, Y), v = Y + 1 - py; return (v < 0.06f ? light : moss.Lit(1.05f - v)).Fade(c.Edge(v - d, 0.03f)); });
                    if (y == 23) continue;
                    for (int k = 0; k < 2; k++) if (R(0, 1) < 0.5f) { float gx = x + R(0.1f, 0.9f); for (int b = -1; b <= 1; b++) c.Leaf(new Vec(gx, y + 0.97f), new Vec(gx + b * 0.12f, y + 1 + R(0.12f, 0.3f)), 0.07f, b == 0 ? light : moss); }
                    if (R(0, 1) < 0.13f) { float fx = x + R(0.2f, 0.8f), fy = y + 1 + R(0.25f, 0.42f); c.Stroke(fx, y + 1, fx, fy, 0.04f, 0.03f, moss); for (int k = 0; k < 5; k++) { var p = Vec.At(k * 72 + 18, 0.085f); c.Disc(fx + p.X, fy + p.Y, 0.065f, 0.065f, flower); } c.Disc(fx, fy, 0.05f, 0.05f, Rgba.Hex(0xFFF6CF)); }
                }
                if (y > 0 && !l.Solid(x, y - 1) && R(0, 1) < 0.35f) { float vx = x + R(0.2f, 0.8f), len = R(0.3f, 0.95f); c.Curve(new Vec(vx, y + 0.05f), new Vec(vx + 0.1f, y - len * 0.5f), new Vec(vx + R(-0.1f, 0.1f), y - len), 0.05f, 0.03f, moss.Lit(0.75f)); for (int k = 1; k < 4; k++) c.Leaf(new Vec(vx, y - len * k / 4), new Vec(vx + (k % 2 * 2 - 1) * 0.2f, y - len * k / 4 - 0.1f), 0.1f, moss.Lit(0.85f)); }
            }
        }

        // ---------------------------------------------------------------- small things. White parts are coloured when they are drawn.

        public static Canvas Small(Pic p)
        {
            Canvas c; var white = new Rgba(1, 1, 1); Rgba rim = Rgba.Hex(0x1A1420);
            switch (p)
            {
                case Pic.White: c = new Canvas(0, 0, 1, 1, 8); c.Clear(white); return c;
                case Pic.Dot: c = new Canvas(-1, -1, 2, 2, 32); c.Clear(white.Fade(0)); c.Disc(0, 0, 0.94f, 0.94f, white); return c;
                case Pic.Glow: c = new Canvas(-1, -1, 2, 2, 32); c.Paint((x, y) => white.Fade((float)Math.Pow(Math.Max(0, 1 - Math.Sqrt(x * x + y * y)), 2))); return c;
                case Pic.Arrow:                                    // 1.3 long, points to the right, the tip is a thorn
                case Pic.Seedling:
                    c = new Canvas(-0.65f, -0.2f, 1.3f, 0.4f, 100); c.Stroke(-0.6f, 0, 0.42f, 0, 0.115f, 0.115f, rim); c.Stroke(-0.6f, 0, 0.42f, 0, 0.055f, 0.055f, Rgba.Hex(0xE9C48A));
                    if (p == Pic.Arrow) { c.Leaf(new Vec(0.22f, 0), new Vec(0.66f, 0), 0.27f, rim); c.Leaf(new Vec(0.27f, 0), new Vec(0.62f, 0), 0.17f, Rgba.Hex(0xF4F7EE), Rgba.Hex(0x9FB3B0)); }
                    else { c.Disc(0.42f, 0, 0.21f, 0.19f, rim); c.Disc(0.42f, 0, 0.165f, 0.145f, Rgba.Hex(0xE2452F)); c.Disc(0.38f, 0.055f, 0.05f, 0.04f, Rgba.Hex(0xFFC4A0)); c.Leaf(new Vec(0.28f, 0.02f), new Vec(0.13f, 0.17f), 0.09f, Rgba.Hex(0x6FBF4A)); c.Leaf(new Vec(0.28f, -0.02f), new Vec(0.13f, -0.17f), 0.09f, Rgba.Hex(0x6FBF4A)); }
                    return c;
                case Pic.Fletch: c = new Canvas(-0.65f, -0.2f, 1.3f, 0.4f, 100); foreach (int s in new[] { -1, 1 }) { c.Leaf(new Vec(-0.36f, 0), new Vec(-0.62f, s * 0.17f), 0.15f, rim); c.Leaf(new Vec(-0.38f, s * 0.01f), new Vec(-0.605f, s * 0.15f), 0.1f, white); } return c;
                case Pic.Pod:                                      // seed capsule, 1.2 wide
                    c = new Canvas(-0.7f, -0.1f, 1.4f, 1.5f, 80); c.Curve(new Vec(0, 1.05f), new Vec(0.05f, 1.25f), new Vec(0.22f, 1.32f), 0.13f, 0.07f, rim); c.Curve(new Vec(0, 1.05f), new Vec(0.05f, 1.25f), new Vec(0.22f, 1.32f), 0.07f, 0.04f, Rgba.Hex(0x7FB858));
                    c.Disc(0, 0.52f, 0.62f, 0.56f, rim); c.Disc(0, 0.52f, 0.56f, 0.5f, Rgba.Hex(0xC7772E)); c.Disc(-0.02f, 0.54f, 0.4f, 0.49f, Rgba.Hex(0xE79A3C)); c.Disc(-0.02f, 0.54f, 0.17f, 0.485f, Rgba.Hex(0xF8C864)); c.Disc(-0.24f, 0.78f, 0.1f, 0.07f, new Rgba(1, 1, 0.9f, 0.8f), 0.05f, 30);
                    c.Leaf(new Vec(0, 1.02f), new Vec(-0.5f, 1.1f), 0.24f, rim); c.Leaf(new Vec(0, 1.02f), new Vec(-0.45f, 1.09f), 0.16f, Rgba.Hex(0x7FC457)); c.Leaf(new Vec(0, 1.02f), new Vec(0.48f, 1.0f), 0.22f, rim); c.Leaf(new Vec(0, 1.02f), new Vec(0.43f, 1.0f), 0.14f, Rgba.Hex(0x9BDB6A)); return c;
                case Pic.Shield:                                   // a wreath of leaves around the figure, radius 1
                    c = new Canvas(-1.2f, -1.2f, 2.4f, 2.4f, 64); c.Paint((x, y) => { float d = (float)Math.Sqrt(x * x + y * y); return Rgba.Hex(0xBFF2A0, d < 1 ? 0.07f + 0.2f * (float)Math.Pow(d, 5) : 0); });
                    for (int i = 0; i < 16; i++) { var a = Vec.At(i * 22.5f, 0.98f); var b = Vec.At(i * 22.5f + 27, 1.02f); c.Leaf(a, b, 0.21f, Rgba.Hex(0x2B5A2C)); c.Leaf(a * 1.0f, Vec.At(i * 22.5f + 25, 1.02f), 0.14f, Rgba.Hex(i % 2 == 0 ? 0x8FDB62 : 0xB9F08A)); } return c;
                case Pic.Petal: c = new Canvas(-0.5f, -0.3f, 1, 0.6f, 48); c.Leaf(new Vec(-0.46f, 0), new Vec(0.46f, 0), 0.5f, white, new Rgba(0.75f, 0.75f, 0.8f, 0.7f)); return c;
                case Pic.Shard: c = new Canvas(-0.5f, -0.3f, 1, 0.6f, 48); c.Paint((x, y) => white.Fade(c.Edge(Math.Abs(y) - 0.24f * (x < -0.1f ? (x + 0.46f) / 0.36f : (0.46f - x) / 0.56f)) * (y > 0 ? 1 : 0.6f))); return c;
                case Pic.Bow:                                      // held in the middle of the arc, shoots to the right
                    c = new Canvas(-0.6f, -0.8f, 0.9f, 1.6f, 72); foreach (int s in new[] { -1, 1 }) { c.Curve(new Vec(0.1f, 0), new Vec(0.12f, s * 0.45f), new Vec(-0.3f, s * 0.7f), 0.15f, 0.1f, rim); c.Curve(new Vec(0.1f, 0), new Vec(0.12f, s * 0.45f), new Vec(-0.3f, s * 0.7f), 0.085f, 0.045f, Rgba.Hex(0xC98B4B)); c.Leaf(new Vec(0.04f, s * 0.38f), new Vec(0.2f, s * 0.56f), 0.1f, Rgba.Hex(0x86C95A)); } c.Stroke(0.1f, -0.08f, 0.1f, 0.08f, 0.13f, 0.13f, Rgba.Hex(0x7A4B2B)); return c;
                case Pic.Feather:                                  // our sign for a hit: a broken feather
                    c = new Canvas(-0.7f, -0.7f, 1.4f, 1.4f, 80); foreach (bool back in new[] { true, false }) { float w = back ? 0.12f : 0; Rgba ink = back ? rim : white; c.Leaf(new Vec(-0.5f - w * 0.3f, -0.42f), new Vec(0.06f, 0.06f), 0.36f + w, ink); c.Leaf(new Vec(0.0f, 0.1f), new Vec(0.24f, 0.62f + w * 0.4f), 0.34f + w, ink); }
                    c.Stroke(-0.62f, -0.55f, 0.03f, 0.08f, 0.05f, 0.04f, rim); c.Stroke(0.03f, 0.08f, 0.22f, 0.56f, 0.04f, 0.02f, rim); for (int i = 0; i < 3; i++) c.Stroke(-0.36f + i * 0.13f, -0.29f + i * 0.13f, -0.2f + i * 0.13f, -0.38f + i * 0.12f, 0.025f, 0.02f, rim.Fade(0.7f)); return c;
                case Pic.Wreath:                                   // for whoever leads: a crown of flowers
                    c = new Canvas(-0.6f, -0.3f, 1.2f, 0.7f, 80); for (int i = -2; i <= 2; i++) { c.Leaf(new Vec(i * 0.2f, -0.06f), new Vec(i * 0.23f - 0.12f, 0.2f), 0.13f, Rgba.Hex(0x3E7A35)); c.Leaf(new Vec(i * 0.2f, -0.06f), new Vec(i * 0.23f + 0.12f, 0.2f), 0.13f, Rgba.Hex(0x62A84A)); }
                    for (int i = -2; i <= 2; i++) { float x = i * 0.21f, y = 0.02f - i * i * 0.012f; for (int k = 0; k < 5; k++) { var q = Vec.At(k * 72 + 18, 0.085f); c.Disc(x + q.X, y + q.Y, 0.085f, 0.085f, rim); } for (int k = 0; k < 5; k++) { var q = Vec.At(k * 72 + 18, 0.075f); c.Disc(x + q.X, y + q.Y, 0.06f, 0.06f, Rgba.Hex(i % 2 == 0 ? 0xFFD54A : 0xFFF3C4)); } c.Disc(x, y, 0.045f, 0.045f, Rgba.Hex(0xE07A2E)); } return c;
                case Pic.Ring: c = new Canvas(-1.1f, -1.1f, 2.2f, 2.2f, 64); for (int i = 0; i < 10; i++) c.Leaf(Vec.At(i * 36, 0.45f), Vec.At(i * 36, 1.06f), 0.26f, white, new Rgba(0.8f, 0.8f, 0.85f, 0.6f)); return c;
                case Pic.Frost:                                    // 21 wide, ice crystals grow out of the right edge
                    c = new Canvas(0, 0, 22, 24, 36); c.Paint((x, y) =>
                    {
                        float saw = 0; for (int k = 0; k < 3; k++) { float s = 1.1f + k * 1.7f, q = y * s + k * 0.37f; int n = M.Floor(q); float h = Canvas.Hash(n, k, 3), f = q - n; saw = Math.Max(saw, (1 - Math.Abs(f - 0.5f) * 2) * (0.35f + 0.75f * h) / (1 + k * 0.45f)); }
                        float d = x - 21 - saw * 0.95f, e = c.Edge(d); if (e <= 0) return default; float deep = M.Clamp((21 - x) / 5, 0, 1);
                        float wob = Canvas.Noise(x * 2.3f, y * 2.3f, 9) * 0.5f, crack = Math.Min(Math.Abs(Canvas.Noise(x * 0.55f + wob, y * 0.55f, 8) - 0.5f), Math.Abs(Canvas.Noise(x * 0.8f, y * 0.8f + wob, 12) - 0.5f) * 1.3f), vein = M.Clamp(1 - crack / 0.022f, 0, 1);
                        var a = Rgba.Hex(0xBFE9FF).Mix(Rgba.Hex(0x5FA6DE), deep * 0.8f); a = a.Mix(Rgba.Hex(0xDDF4FF), vein * 0.7f); if (d > -0.09f) a = white; return a.Fade(e * (d > -0.09f ? 0.95f : 0.74f - 0.1f * deep + 0.12f * vein));
                    }); return c;
            }
            throw new ArgumentException(p.ToString());
        }
    }
}
