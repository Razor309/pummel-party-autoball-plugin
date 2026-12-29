using System;
using BlobVolley.Core;

namespace BlobVolley.Look
{
    /// <summary>All other pictures. Grey ones are tinted when drawn.</summary>
    public static class Pictures
    {
        static float Clamp(float t) => t < 0 ? 0 : t > 1 ? 1 : t;
        static float Smooth(float from, float to, float x) { float t = Clamp((x - from) / (to - from)); return t * t * (3 - 2 * t); }
        static float Root(float x) => (float)Math.Sqrt(Math.Max(0, x));

        public static Picture Paint(Pic pic)
        {
            switch (pic)
            {
                case Pic.Beach: return Beach.Paint();
                case Pic.Blob: return Of(230, 256, (u, v) => Blob(u, v, false));
                case Pic.Shine: return Of(230, 256, (u, v) => Blob(u, v, true));
                case Pic.Ball: return Of(256, 256, Ball);
                case Pic.BallShade: return Of(256, 256, BallShade);
                case Pic.Shadow: return Of(128, 64, (u, v) => new Rgba(1, 1, 1, Smooth(1, 0.8f, Root(Sq(u * 2 - 1) + Sq(v * 2 - 1)))));
                case Pic.Pole: return Of(32, 1024, Pole);
                case Pic.NetShadow: return Of(512, 512, NetShadow);
                case Pic.Post: return Of(32, 256, Post);
                case Pic.Drop: return Of(64, 64, (u, v) => { float d = Root(Sq(u * 2 - 1) + Sq(v * 2 - 1)), light = 0.75f + 0.4f * Clamp(1 - 2.2f * Root(Sq(u - 0.36f) + Sq(v - 0.66f))); return new Rgba(light, light, light, Smooth(1, 0.88f, d)); });
                case Pic.Dot: return Of(64, 64, (u, v) => { float d = Root(Sq(u * 2 - 1) + Sq(v * 2 - 1)), light = d > 0.72f ? 0.15f : 1; return new Rgba(light, light, light, Smooth(1, 0.9f, d)); });
                default: return Of(4, 4, (u, v) => new Rgba(1, 1, 1));
            }
        }

        /// u and v run from 0 to 1.
        static Picture Of(int width, int height, Func<float, float, Rgba> color)
        {
            var c = new Canvas(width, height);
            c.Fill((x, y, _) => color(x / c.Wide, y));
            return c.Finish();
        }

        static float Sq(float x) => x * x;

        /// Seen as a turned body: lit from the upper left. Shine = the white light on it, not tinted.
        static Rgba Blob(float u, float v, bool shine)
        {
            float x = (u - 0.5f) * Stage.BlobPicWidth, y = (v - 0.5f) * Stage.BlobPicHeight + Stage.BlobMiddle;
            float w = BlobShape.HalfWidth(y), slope = (BlobShape.HalfWidth(y + 0.01f) - BlobShape.HalfWidth(y - 0.01f)) / 0.02f;
            slope = Math.Max(-6, Math.Min(6, slope));
            // Distance to the edge, measured across it, for a smooth border.
            float inside = Math.Min((w - Math.Abs(x)) / Root(1 + slope * slope), Math.Min(y, BlobSim.Height - y));
            float cover = Clamp(inside / 0.012f + 0.5f);
            if (w <= 0 || cover <= 0) return new Rgba(shine ? 1 : 0.4f, shine ? 1 : 0.4f, shine ? 1 : 0.4f, 0);

            float side = Math.Max(-1, Math.Min(1, x / w)), front = Root(1 - side * side), n = Root(1 + slope * slope);
            float nx = side / n, ny = -slope / n, nz = front / n;
            if (!shine)
            {
                float light = 0.62f + 0.42f * Math.Max(0, -0.4f * nx + 0.55f * ny + 0.73f * nz) - 0.3f * Smooth(0.35f, 0, y);
                light += 0.12f * Smooth(0.75f, 1, 1 - nz) * Clamp(ny + 0.4f);
                return new Rgba(light, light, light, cover);
            }
            // two spots like the original: on the head and on the belly, plus a fine bright rim to stand out from the sky
            float head = Smooth(1, 0.35f, Root(Sq((x + 0.12f) / 0.13f) + Sq((y - 1.57f - 0.35f * (x + 0.12f)) / 0.085f)));
            float belly = Smooth(1, 0.35f, Root(Sq((x - 0.2f) / 0.11f) + Sq((y - 0.33f - 0.35f * (x - 0.2f)) / 0.075f)));
            float glow = 0.16f * Smooth(0.45f, 0, Root(Sq(x + 0.2f) + Sq(y - 1.38f)));
            float rim = 0.5f * Smooth(0.045f, 0.012f, inside);
            return new Rgba(1, 1, 1, cover * Clamp(Math.Max(Math.Max(0.92f * head, 0.8f * belly), Math.Max(glow, rim))));
        }

        /// A sphere with six fields of three strips each. This layer turns.
        static Rgba Ball(float u, float v)
        {
            float x = u * 2 - 1, y = v * 2 - 1, d = Root(x * x + y * y), cover = Clamp((1 - d) * 60);
            float z = Root(1 - x * x - y * y);
            // seen a little from the side, otherwise the lines would be straight
            float a = 0.55f, b = 0.4f, x1 = x * Cos(a) + z * Sin(a), z1 = -x * Sin(a) + z * Cos(a), y1 = y * Cos(b) - z1 * Sin(b), z2 = y * Sin(b) + z1 * Cos(b);
            float ax = Math.Abs(x1), ay = Math.Abs(y1), az = Math.Abs(z2), most, strip, second;
            if (ax >= ay && ax >= az) { most = ax; strip = y1 / ax; second = Math.Max(ay, az); }
            else if (ay >= az) { most = ay; strip = z2 / ay; second = Math.Max(ax, az); }
            else { most = az; strip = x1 / az; second = Math.Max(ax, ay); }
            float seam = Math.Min((most - second) * 1.1f, Math.Abs(Math.Abs(strip) - 0.33f) * most);
            float light = 0.88f - 0.33f * Smooth(0.035f, 0.01f, seam) + 0.05f * Smooth(0.03f, 0.07f, seam) - 0.05f * (Math.Abs(strip) < 0.33f ? 1 : 0);
            return new Rgba(light, light, light * 1.01f, cover);
        }

        static float Sin(float x) => (float)Math.Sin(x);
        static float Cos(float x) => (float)Math.Cos(x);

        /// Light and shade of the ball, does not turn.
        static Rgba BallShade(float u, float v)
        {
            float x = u * 2 - 1, y = v * 2 - 1, d = Root(x * x + y * y), cover = Clamp((1 - d) * 60), z = Root(1 - x * x - y * y);
            float light = -0.42f * x + 0.62f * y + 0.66f * z, spot = Smooth(0.3f, 0, Root(Sq(x + 0.36f) + Sq(y - 0.5f)));
            if (spot > 0.02f && light > 0.75f) return new Rgba(1, 1, 1, 0.55f * spot * cover);
            return new Rgba(0.1f, 0.1f, 0.2f, cover * Math.Min(0.72f, 0.62f * Smooth(0.75f, -0.45f, light) + 0.25f * Smooth(0.94f, 1, d)));
        }

        static Rgba Metal(float u, float darkest)
        {
            float x = u * 2 - 1, light = 0.5f + 0.45f * Smooth(0.9f, 0, Math.Abs(x + 0.3f)) - 0.25f * Smooth(0.3f, 1, x);
            light = Math.Max(darkest, light);
            return new Rgba(light * 0.98f, light * 0.96f, light * 0.95f, Clamp((1 - Math.Abs(x)) * 12));
        }

        /// The net seen from its edge. Its size is 0.28 x 8.46 units, the round top follows the circle the ball bounces off.
        static Rgba Pole(float u, float v)
        {
            const float width = 2 * Field.NetRadius, height = 8.46f;
            float x = (u - 0.5f) * width, down = (1 - v) * height, r = Field.NetRadius;
            Rgba c = Metal(u, 0.25f);
            if (down < r)
            {
                float d = Root(x * x + Sq(r - down));
                c.A = Clamp((r - d) * 90);
                float more = 0.25f * Smooth(0, r, r - down); c.R += more; c.G += more; c.B += more;
            }
            return c;
        }

        /// Shadow of the net on the sand, running away from the viewer to the upper left.
        static Rgba NetShadow(float u, float v)
        {
            // Back to the flat net: t = along (0 = near), s = across (0 = left).
            float t = v / 0.93f, left = 0.04f + 0.05f * t, right = 0.92f - 0.55f * t, s = (u - left) / (right - left);
            float thin = 0.013f / (right - left);
            float outer = Math.Min(Math.Min(s, 1 - s) / (2.2f * thin), Math.Min(t, 1 - t) / 0.022f);
            if (outer < 0) return new Rgba(0, 0, 0, 0);
            float far = (float)Math.Pow(t, 0.75);                                                                     // meshes become narrower in the distance
            float mesh = Math.Min(Near(s * 6) / 6 / (0.45f * thin), Near(far * 17) / 17 / 0.0032f);
            float edge = s > 1 - 5f * thin ? 0.62f : 0.4f;
            float a = Math.Max(edge * Smooth(1.6f, 0.8f, outer), 0.33f * Smooth(1.7f, 0.5f, mesh));
            return new Rgba(0.08f, 0.06f, 0.02f, a * Clamp(outer * 3));
        }

        static float Near(float x) => Math.Abs(x - (float)Math.Round(x));

        /// Wooden post at the edge of the field with some rope around it.
        static Rgba Post(float u, float v)
        {
            float x = u * 2 - 1, light = 0.75f + 0.4f * Smooth(0.9f, 0, Math.Abs(x + 0.35f)) - 0.35f * Smooth(0.2f, 1, x) - 0.25f * Noise.Cloud(u * 6, v * 9, 3);
            bool rope = v > 0.86f && v < 0.94f || v > 0.5f && v < 0.54f;
            if (rope) { light *= 0.75f + 0.45f * Math.Abs(Sin((v * 260 + x * 1.3f))); return new Rgba(0.95f * light, 0.88f * light, 0.7f * light, Clamp((1 - Math.Abs(x)) * 12)); }
            return new Rgba(0.62f * light, 0.45f * light, 0.28f * light, Clamp((0.92f - Math.Abs(x)) * 12) * Clamp((1 - v) * 90));
        }
    }
}
