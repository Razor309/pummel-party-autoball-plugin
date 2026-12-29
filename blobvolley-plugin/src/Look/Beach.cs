using System;

namespace BlobVolley.Look
{
    /// <summary>The scenery: sky, sea, a rocky headland, sand and palms. Our own composition, only the mood and the colours follow the original.</summary>
    public static class Beach
    {
        const float Horizon = 0.53f;
        static readonly Rgba SkyTop = Hex(0x1433c8), SkyLow = Hex(0x5f86f5), CloudColor = Hex(0xa9bbf7), SeaFar = Hex(0x3a45cf), SeaNear = Hex(0x6d78f5),
            SandFar = Hex(0xc6b56a), SandNear = Hex(0xb5a455), RockLight = Hex(0x8a7468), RockDark = Hex(0x2b2426),
            LeafLight = Hex(0x2fd42c), LeafDark = Hex(0x07480f), Bark = Hex(0x6b5138), BarkDark = Hex(0x2c2018);

        public static Rgba Hex(int c) => new Rgba((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
        static Rgba Mix(Rgba a, Rgba b, float t) { t = Clamp(t); return new Rgba(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t); }
        static Rgba Times(Rgba a, float f) => new Rgba(a.R * f, a.G * f, a.B * f);
        static float Clamp(float t) => t < 0 ? 0 : t > 1 ? 1 : t;
        static float Smooth(float from, float to, float x) { float t = Clamp((x - from) / (to - from)); return t * t * (3 - 2 * t); }
        static float Sin(float x) => (float)Math.Sin(x);

        /// x from here on: 0 = middle of the picture.
        static float Shore(float x) => 0.445f + 0.018f * Sin(x * 2.1f + 0.6f) + 0.006f * Sin(x * 6.3f);

        /// Upper edge of the headland on the right and of a small rock in front of it, 0 where there is none.
        static float Rock(float x)
        {
            float edge = 0.62f + 0.012f * (Noise.At(x * 60, 3) - 0.5f);
            if (x > edge) return Horizon - 0.02f + (0.155f + 0.07f * Clamp((x - edge) * 2.2f) + 0.035f * (Noise.Cloud(x * 14, 5, 3) - 0.5f)) * Smooth(0, 0.035f, x - edge);
            float d = (x - 0.53f) / 0.045f;
            return Math.Abs(d) < 1 ? Horizon - 0.02f + 0.065f * (float)Math.Sqrt(1 - d * d) * (0.75f + 0.5f * Noise.At(x * 70, 8)) : 0;
        }

        public static Picture Paint(int height = 960)
        {
            var c = new Canvas((int)(height * Stage.BeachAspect), height);
            var shade = new Canvas(c.Width, c.Height);
            float mid = c.Wide / 2;

            c.Fill((px, y, _) =>
            {
                float x = px - mid;
                if (y < Shore(x)) return Sand(x, y);
                float rock = Rock(x);
                if (y < rock) return Stone(x, y, rock);
                return y < Horizon ? Sea(x, y) : Sky(x, y);
            });

            // left group of three, right group of two: base, crown, size
            var palms = new[] { (-0.86f, 0.4f, -0.8f, 0.76f, 0.26f, 1), (-0.52f, 0.415f, -0.55f, 0.72f, 0.2f, 2), (-0.7f, 0.385f, -0.665f, 0.83f, 0.25f, 3), (0.9f, 0.35f, 0.72f, 0.88f, 0.32f, 4), (0.62f, 0.4f, 0.545f, 0.755f, 0.22f, 5) };
            foreach (var (x0, y0, x1, y1, size, seed) in palms) Palm(shade, mid, x0, y0, x1, y1, size, seed, true);
            c.Fill((px, y, now) =>
            {
                float s = shade[Math.Min(c.Width - 1, (int)(px * height)), Math.Min(c.Height - 1, (int)(y * height))].A;
                return s <= 0 ? now : Mix(now, Times(now, 0.42f), s);
            });
            foreach (var (x0, y0, x1, y1, size, seed) in palms) Palm(c, mid, x0, y0, x1, y1, size, seed, false);
            return c.Finish();
        }

        static Rgba Sky(float x, float y)
        {
            var sky = Mix(SkyLow, SkyTop, (float)Math.Pow((y - Horizon) / (1 - Horizon), 0.75));
            // wide veils, bent a little so that they do not look like stripes
            float bend = 0.5f * Noise.Cloud(x * 2, y * 3, 3);
            float veil = Noise.Cloud(x * 2.2f + bend * 2, y * 7.5f - x * 0.9f + bend * 2, 6), wisp = Noise.Cloud(x * 9 + bend * 6, y * 34 - x * 7 + bend * 8, 5);
            return Mix(sky, CloudColor, 0.9f * Smooth(0.44f, 0.76f, veil * 0.78f + wisp * 0.24f) * (1 - 0.35f * y));
        }

        static Rgba Sea(float x, float y)
        {
            float far = Clamp((Horizon - y) / 0.09f), depth = 0.012f + (Horizon - y);
            float wave = Noise.Cloud(x * 1.4f / depth, 5f / depth, 3);
            var sea = Mix(Mix(SeaFar, SeaNear, far), SkyTop, 0.55f * Smooth(0.5f, 0.75f, wave));
            sea = Mix(sea, Hex(0xd8e0ff), 0.8f * Smooth(0.73f, 0.85f, wave) * (0.4f + 0.6f * far));
            float rock = Rock(x);
            if (rock > 0) sea = Mix(sea, RockDark, 0.35f * Clamp(1 - (Horizon - 0.02f - y) * 18));                  // reflection
            return Mix(sea, Hex(0xeef2ff), 0.75f * Smooth(0.006f, 0.001f, y - Shore(x) - 0.003f * Noise.At(x * 25, 1)));   // foam
        }

        static Rgba Stone(float x, float y, float top)
        {
            float cracks = Noise.Cloud(x * 55 + 2 * Noise.At(x * 9, y * 9), y * 9, 4), slab = Noise.Cloud(x * 16, y * 30, 3);
            var stone = Mix(RockDark, RockLight, 0.15f + 1.1f * (cracks - 0.28f) + 0.35f * (slab - 0.5f));
            stone = Mix(stone, Hex(0xb9a48f), 0.55f * Smooth(0.022f, 0f, top - y));                                  // light on the edge
            return Mix(stone, SkyLow, 0.1f + 0.12f * Smooth(0.1f, 0, y - Horizon + 0.02f));                          // haze
        }

        static Rgba Sand(float x, float y)
        {
            float near = Clamp(1 - y / 0.46f), depth = 0.6f - y;                                                      // hills become larger towards the viewer
            float dunes = Noise.Cloud(x * 0.9f / depth + 4, 0.75f / depth, 3), grain = Noise.At(x * 420, y * 520) * 0.6f + Noise.At(x * 190 + 7, y * 330) * 0.4f;
            var sand = Mix(SandFar, SandNear, near);
            float light = 0.9f + 0.32f * (dunes - 0.4f) + 0.13f * (grain - 0.5f);
            light -= 0.15f * Smooth(0.62f, 0.42f, Noise.Cloud(x * 1.6f / depth, 2.4f / depth + 9, 2)) * near;
            return Mix(Times(sand, light), Hex(0x7d7350), 0.5f * Smooth(0.012f, 0, Shore(x) - y));                    // wet edge
        }

        static void Palm(Canvas c, float mid, float x0, float y0, float x1, float y1, float size, int seed, bool shadow)
        {
            var r = new Random(seed * 7919);
            float R(float from, float to) => from + (to - from) * (float)r.NextDouble();
            // The shadow is the same palm, laid flat on the sand to the right.
            void Line(float ax, float ay, float bx, float by, float wa, float wb, Rgba color)
            {
                if (shadow)
                {
                    ax += (ay - y0) * 0.75f; bx += (by - y0) * 0.75f; ay = y0 + (ay - y0) * 0.075f - 0.005f; by = y0 + (by - y0) * 0.075f - 0.005f;
                    color = new Rgba(0, 0, 0); wa *= 0.7f; wb *= 0.7f;
                }
                c.Stroke(ax + mid, ay, bx + mid, by, wa, wb, color);
            }

            const int rings = 26;
            float bend = (x1 - x0) * 0.45f, px = x0, py = y0;
            for (int i = 1; i <= rings; i++)
            {
                float t = i / (float)rings, nx = x0 + (x1 - x0) * t - bend * 4 * t * (1 - t) * 0.5f, ny = y0 + (y1 - y0) * t, w = size * (0.048f - 0.022f * t);
                Line(px, py, nx, ny, w, w, BarkDark);
                Line(px - w * 0.3f, py, nx - w * 0.3f, ny - 0.004f, w * 0.55f, w * 0.55f, Times(Bark, R(0.75f, 1.2f)));
                px = nx; py = ny;
            }

            // Back leaves first and dark, front ones last and bright.
            const int leaves = 13;
            for (int i = 0; i < leaves; i++)
            {
                float front = i / (float)(leaves - 1), angle = (float)(Math.PI * (0.5 + ((i * 5) % leaves / (leaves - 1.0) - 0.5) * 1.5)) + R(-0.1f, 0.1f);
                Leaf(Line, r, x1, y1, angle, size * R(0.9f, 1.2f), size * R(0.45f, 0.8f), front);
            }
            for (int i = 0; i < 4; i++) { float x = x1 + size * R(-0.05f, 0.05f), y = y1 - size * R(0.01f, 0.06f); Line(x, y, x, y, size * 0.028f, size * 0.028f, Times(Bark, R(0.6f, 1f))); }
        }

        static void Leaf(Action<float, float, float, float, float, float, Rgba> line, Random r, float x, float y, float angle, float length, float droop, float front)
        {
            float dx = (float)Math.Cos(angle), dy = Sin(angle), px = x, py = y;
            const int steps = 34;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, nx = x + dx * length * t, ny = y + dy * length * t * 0.75f - droop * t * t;
                float tx = nx - px, ty = ny - py, l = (float)Math.Sqrt(tx * tx + ty * ty); tx /= l; ty /= l;
                float hair = length * 0.25f * (float)Math.Pow(Math.Sin(Math.PI * Math.Min(1, 0.12 + 0.88 * t)), 0.7) + length * 0.03f;
                foreach (int side in new[] { -1, 1 })
                {
                    // Every hair points forward and to its side, and hangs down.
                    float hx = tx * 0.8f - ty * side * 0.62f, hy = ty * 0.8f + tx * side * 0.62f - 0.6f - 0.5f * Math.Max(0, ty), hl = (float)Math.Sqrt(hx * hx + hy * hy);
                    float bright = Clamp(-0.02f + 0.55f * front + (side * tx > 0 ? 0.42f : -0.05f) - 0.25f * t * (1 - front) + 0.3f * ((float)r.NextDouble() - 0.5f));
                    float len = hair * (0.85f + 0.3f * (float)r.NextDouble());
                    line(nx, ny, nx + hx / hl * len, ny + hy / hl * len, length * 0.0085f, length * 0.002f, Mix(LeafDark, LeafLight, bright));
                }
                line(px, py, nx, ny, length * 0.008f, length * 0.006f, Mix(LeafDark, LeafLight, 0.5f + 0.5f * front));
                px = nx; py = ny;
            }
        }
    }
}
