using System;
using System.Collections.Generic;

namespace Vollschwung.Core
{
    public struct Col
    {
        public float R, G, B, A;
        public Col(float r, float g, float b, float a = 1) { R = r; G = g; B = b; A = a; }
        public static Col Hex(int rgb, float a = 1) => new Col((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
        public static readonly Col White = new Col(1, 1, 1), Black = new Col(0, 0, 0);
        public Col Fade(float a) => new Col(R, G, B, A * a);
        static float Linear(float x) => x <= 0.04045f ? x / 12.92f : (float)Math.Pow((x + 0.055) / 1.055, 2.4);
        float Light => 0.2126f * Linear(R) + 0.7152f * Linear(G) + 0.0722f * Linear(B);
        /// <summary>How well two colours stand out from each other, 1 to 21 (WCAG).</summary>
        public static float Contrast(Col a, Col b) { float x = a.Light, y = b.Light; return (Math.Max(x, y) + 0.05f) / (Math.Min(x, y) + 0.05f); }
        /// <summary>Lightens a colour until it can be read on the dark background. Most stay as they are.</summary>
        public Col Readable()
        {
            var c = this; for (int i = 0; i < 20 && Contrast(c, Hex(0x232842)) < 3.6f; i++) c = Mix(c, new Col(1, 1, 1, A), 0.06f);
            return c;
        }
        public static Col Mix(Col a, Col b, float t) => new Col(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
    }

    /// <summary>Dot = hard disc, Soft = glow, Zig = jagged ring, Star = four points.</summary>
    public enum Cell { Dot, Soft, Ring, Zig, Star, Flash, Puff, Solid, Streak, Thick, Count }

    /// <summary>A heap of coloured triangles with one computed texture. Knows nothing about Unity, so pictures can be checked without the game.
    /// What is drawn later lies on top. z only sorts against the figures: below 0 is in front of them.</summary>
    public sealed class Canvas
    {
        public const int Cols = 4, Rows = 3, Px = 128;
        public struct Point { public float X, Y, Z, U, V; public Col C; }
        public readonly List<Point> Points = new List<Point>();
        public readonly List<int> Triangles = new List<int>();
        public void Clear() { Points.Clear(); Triangles.Clear(); }

        void Add(float x, float y, float z, float u, float v, Col c) => Points.Add(new Point { X = x, Y = y, Z = z, U = u, V = v, C = c });
        void Face(int n) { Triangles.Add(n); Triangles.Add(n + 1); Triangles.Add(n + 2); Triangles.Add(n); Triangles.Add(n + 2); Triangles.Add(n + 3); }

        public void Quad(Cell cell, Vec at, float z, float w, float h, float degrees, Col c)
        {
            double a = degrees * Math.PI / 180; float cx = (float)Math.Cos(a), sx = (float)Math.Sin(a);
            Vec x = new Vec(cx, sx) * (w / 2), y = new Vec(-sx, cx) * (h / 2);
            const float e = 0.5f / (Px * Cols), cw = 1f / Cols, ch = 1f / Rows;
            float u = (int)cell % Cols * cw, v = (int)cell / Cols * ch;
            int n = Points.Count;
            Vec p = at - x - y; Add(p.X, p.Y, z, u + e, v + e, c);
            p = at - x + y; Add(p.X, p.Y, z, u + e, v + ch - e, c);
            p = at + x + y; Add(p.X, p.Y, z, u + cw - e, v + ch - e, c);
            p = at + x - y; Add(p.X, p.Y, z, u + cw - e, v + e, c);
            Face(n);
        }

        public void Quad(Cell cell, Vec at, float z, float size, Col c, float degrees = 0) => Quad(cell, at, z, size, size, degrees, c);

        const float SU = ((int)Cell.Solid % Cols + 0.5f) / Cols, SV = ((int)Cell.Solid / Cols + 0.5f) / Rows;

        /// Four corners in order around the edge, each with its own colour.
        public void Four(Vec a, Vec b, Vec c, Vec d, float z, Col ca, Col cb, Col cc, Col cd)
        {
            int n = Points.Count;
            Add(a.X, a.Y, z, SU, SV, ca); Add(b.X, b.Y, z, SU, SV, cb); Add(c.X, c.Y, z, SU, SV, cc); Add(d.X, d.Y, z, SU, SV, cd);
            Face(n);
        }

        public void Box(float x0, float y0, float x1, float y1, float z, Col low, Col high) => Four(new Vec(x0, y0), new Vec(x0, y1), new Vec(x1, y1), new Vec(x1, y0), z, low, high, high, low);
        public void Box(float x0, float y0, float x1, float y1, float z, Col c) => Box(x0, y0, x1, y1, z, c, c);

        /// Lies flat like a floor, from z0 to z1.
        public void Floor(float x0, float x1, float y, float z0, float z1, Col near, Col far)
        {
            int n = Points.Count;
            Add(x0, y, z0, SU, SV, near); Add(x0, y, z1, SU, SV, far); Add(x1, y, z1, SU, SV, far); Add(x1, y, z0, SU, SV, near);
            Face(n);
        }

        /// Three circles as a flat ring seen from the side, for the mark under a figure.
        public void Line(Vec a, Vec b, float z, float wide, Col ca, Col cb)
        {
            Vec d = b - a; float l = d.Length; if (l < 1e-5f) return;
            Vec s = new Vec(-d.Y, d.X) * (wide / 2 / l);
            Four(a - s, a + s, b + s, b - s, z, ca, ca, cb, cb);
        }

        // ---------------------------------------------------------------- texture

        static float Clamp(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Edge(float inside) => Clamp(inside * Px / 3f);

        static float Alpha(Cell cell, float x, float y)
        {
            float r = (float)Math.Sqrt(x * x + y * y), a = (float)Math.Atan2(y, x);
            switch (cell)
            {
                case Cell.Dot: return Edge(0.96f - r);
                case Cell.Soft: return Clamp(1 - r) * Clamp(1 - r);
                case Cell.Ring: return Edge(0.96f - r) * Edge(r - 0.84f);
                case Cell.Thick: return Edge(0.96f - r) * Edge(r - 0.68f);
                case Cell.Zig:
                    float t = Math.Abs(a / (2 * (float)Math.PI) * 14 % 1), saw = Math.Abs(t - 0.5f) * 2;
                    return Edge(0.76f + 0.2f * saw - r) * Edge(r - 0.58f - 0.2f * saw);
                case Cell.Star: return Edge(0.96f * (float)Math.Pow(Math.Pow(Math.Abs(Math.Cos(a)), 0.55) + Math.Pow(Math.Abs(Math.Sin(a)), 0.55), -1 / 0.55) * 1f - r + 0.02f);
                case Cell.Flash: return Edge((0.3f + 0.66f * (float)Math.Pow(Math.Abs(Math.Cos(a * 4 + 0.3f)), 5) * (Math.Abs(Math.Cos(a * 1.5f)) > 0.55 ? 1 : 0.6f)) - r);
                case Cell.Puff: return Clamp((0.84f + 0.05f * (float)Math.Sin(a * 5) + 0.04f * (float)Math.Sin(a * 9 + 1) - r) * 6);
                case Cell.Streak: return Clamp(1 - Math.Abs(x)) * Edge(0.9f * (1 - Math.Abs(x)) - Math.Abs(y)) ;
                default: return 1;
            }
        }

        /// How opaque each point of the texture is, row by row from below.
        public static byte[] Texture()
        {
            var d = new byte[Px * Cols * Px * Rows];
            for (int c = 0; c < Cols * Rows; c++)
                for (int y = 0; y < Px; y++)
                    for (int x = 0; x < Px; x++)
                        d[(c / Cols * Px + y) * Px * Cols + c % Cols * Px + x] = c >= (int)Cell.Count ? (byte)0 : (byte)(255 * Alpha((Cell)c, (x + 0.5f) / Px * 2 - 1, (y + 0.5f) / Px * 2 - 1));
            return d;
        }
    }

    /// <summary>All short-lived things: flashes, rings, splinters, dust.</summary>
    public sealed class Sparks
    {
        struct Bit { public Cell Cell; public Vec Pos, Vel; public Col From, To; public float Z, Age, Life, Size0, Size1, Stretch, Angle, Spin, Gravity, Drag; }
        readonly List<Bit> _bits = new List<Bit>();
        readonly Random _rnd = new Random(7);
        const float Front = -0.9f;
        float R(float a, float b) => a + (float)_rnd.NextDouble() * (b - a);
        void Emit(Bit b) { if (_bits.Count < 900) { if (b.Z == 0) b.Z = Front; if (b.Stretch == 0) b.Stretch = 1; _bits.Add(b); } }
        public void Clear() => _bits.Clear();

        public void Pop(Cell cell, Vec at, float from, float to, float life, Col c, float angle = 0, float late = 0)
            => Emit(new Bit { Cell = cell, Pos = at, Size0 = from, Size1 = to, Life = life, Age = -late, From = c, To = c.Fade(0), Angle = angle });

        void Splinters(Vec at, Vec dir, float spread, int count, float speed, Col c)
        {
            float a = dir.Length < 0.01f ? 90 : (float)(Math.Atan2(dir.Y, dir.X) * 180 / Math.PI);
            for (int i = 0; i < count; i++)
            {
                double w = (a + R(-spread, spread)) * Math.PI / 180; float s = speed * R(0.35f, 1);
                Emit(new Bit { Cell = Cell.Streak, Pos = at, Vel = new Vec((float)Math.Cos(w), (float)Math.Sin(w)) * s, Gravity = 10, Drag = 3.5f, Life = R(0.18f, 0.4f), Size0 = R(0.14f, 0.26f), Size1 = 0.04f, Stretch = 4.5f, From = Col.Mix(c, Col.White, R(0, 0.5f)), To = c.Fade(0) });
            }
        }

        /// Somebody hits the ball: splinters in his colour, a growing white jagged ring for a quarter of a second.
        public void Hit(Vec at, Vec dir, float speed, Col c, bool charged, bool bunt)
        {
            float p = Math.Min(1, speed / 150);
            if (bunt) { Pop(Cell.Thick, at, 0.3f, 1.7f, 0.3f, Col.Hex(0xA04BFF)); Pop(Cell.Ring, at, 0.3f, 2.3f, 0.35f, Col.Hex(0xD9B3FF)); return; }
            Pop(Cell.Soft, at, 2.2f + 2 * p, 3 + 3 * p, 0.2f, c.Fade(0.7f));
            Pop(Cell.Flash, at, 0.8f + p, 1.5f + 2 * p, 0.13f, Col.White, R(0, 90));
            Pop(Cell.Zig, at, 0.5f, 2 + 2.6f * p, 0.25f, Col.White, R(0, 40));
            Splinters(at, dir, 180, 9 + (int)(16 * p), 9 + 14 * p, c);
            if (charged) { Pop(Cell.Star, at, 0.8f, 3 + p, 0.3f, c, 45); Pop(Cell.Star, at, 1.2f, 4.4f + 2 * p, 0.35f, Col.White, 0); }
        }

        /// The ball flies off again.
        public void Launch(Vec at, Vec dir, float speed, Col c)
        {
            float p = Math.Min(1, speed / 150);
            Splinters(at, dir * -1, 35, 5 + (int)(10 * p), 7 + 10 * p, c);
            Pop(Cell.Ring, at, 0.4f, 1.6f + 2.4f * p, 0.2f, Col.White.Fade(0.8f));
        }

        public void Wall(Vec at, Vec dir, float speed)
        {
            float p = Math.Min(1, speed / 150);
            for (int i = 0; i < 4 + (int)(7 * p); i++)
                Emit(new Bit { Cell = Cell.Puff, Pos = at, Vel = new Vec(dir.X * R(0.3f, 2.5f) + R(-1.6f, 1.6f), dir.Y * R(0.3f, 2.5f) + R(-1.6f, 1.6f)), Drag = 5, Life = R(0.25f, 0.5f), Size0 = R(0.25f, 0.4f) + 0.3f * p, Size1 = R(0.4f, 0.7f) + 0.5f * p, From = new Col(1, 1, 1, 0.95f), To = new Col(1, 1, 1, 0), Angle = R(0, 360), Spin = R(-90, 90) });
        }

        /// Somebody is struck: 4 frames a white disc, 4 frames a black one, yellow spikes.
        public void Struck(Vec at, float speed)
        {
            float s = 2.6f + Math.Min(2.4f, speed / 80);
            Emit(new Bit { Cell = Cell.Flash, Pos = at, Life = 0.2f, Size0 = s * 1.6f, Size1 = s * 1.9f, From = Col.Hex(0xFFE11A), To = Col.Hex(0xFFE11A), Angle = R(0, 90) });
            Emit(new Bit { Cell = Cell.Dot, Pos = at, Life = 4 / 60f, Size0 = s, Size1 = s, From = Col.White, To = Col.White });
            Emit(new Bit { Cell = Cell.Dot, Pos = at, Age = -4 / 60f, Life = 4 / 60f, Size0 = s, Size1 = s, From = Col.Black, To = Col.Black });
        }

        public void Out(Vec at, Vec dir, float speed, Col victim, Col by)
        {
            Pop(Cell.Zig, at, 1, 6, 0.35f, Col.White); Pop(Cell.Ring, at, 1, 8, 0.45f, by); Pop(Cell.Soft, at, 5, 8, 0.3f, victim.Fade(0.8f));
            Splinters(at, dir, 60, 26, 24, victim); Splinters(at, dir, 180, 12, 14, by);
        }

        public void NewBall(Vec at) { Pop(Cell.Ring, at, 3, 0.4f, 0.35f, Col.White); Pop(Cell.Flash, at, 0.4f, 2.2f, 0.25f, Col.Hex(0xBFEFFF), 20); Pop(Cell.Soft, at, 3, 3, 0.4f, Col.Hex(0x7FD8FF, 0.8f)); }

        public void Dust(Vec feet, int count, float speed)
        {
            for (int i = 0; i < count; i++)
                Emit(new Bit { Cell = Cell.Puff, Pos = feet + new Vec(R(-0.2f, 0.2f), 0.08f), Vel = new Vec((i % 2 == 0 ? 1 : -1) * R(0.4f, 1) * speed, R(0.1f, 0.4f) * speed), Drag = 5, Life = R(0.2f, 0.4f), Size0 = 0.18f, Size1 = R(0.3f, 0.5f), From = new Col(0.9f, 0.92f, 1, 0.6f), To = new Col(0.9f, 0.92f, 1, 0), Angle = R(0, 360) });
        }

        public void Draw(Canvas c, float dt)
        {
            for (int i = 0; i < _bits.Count; i++)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits.RemoveAt(i--); continue; }
                if (b.Age < 0) { _bits[i] = b; continue; }
                float keep = (float)Math.Exp(-b.Drag * dt);
                b.Vel = new Vec(b.Vel.X * keep, (b.Vel.Y - b.Gravity * dt) * keep);
                b.Pos += b.Vel * dt; b.Angle += b.Spin * dt;
                _bits[i] = b;
                float k = b.Age / b.Life, grow = 1 - (1 - k) * (1 - k), size = b.Size0 + (b.Size1 - b.Size0) * grow;
                float angle = b.Cell == Cell.Streak && b.Vel.Length > 0.1f ? (float)(Math.Atan2(b.Vel.Y, b.Vel.X) * 180 / Math.PI) : b.Angle;
                c.Quad(b.Cell, b.Pos, b.Z, size * b.Stretch, size, angle, Col.Mix(b.From, b.To, k * k * k));
            }
        }
    }
}
