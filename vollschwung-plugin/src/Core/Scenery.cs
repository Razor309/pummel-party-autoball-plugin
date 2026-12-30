using System;

namespace Vollschwung.Core
{
    /// <summary>The hall, a car park at night with neon signs, and the board with the speed. All lengths in game units, floor at 0.</summary>
    public static class Scenery
    {
        public sealed class Palette
        {
            public Col SkyLow, SkyHigh, Far, Near, Window, Wall, WallDark, Edge, Neon1, Neon2, Neon3, Line;
            public static readonly Palette Night = new Palette { SkyLow = Col.Hex(0x4B3A9E), SkyHigh = Col.Hex(0x12183F), Far = Col.Hex(0x2A2B6B), Near = Col.Hex(0x1A1D4A), Window = Col.Hex(0xFFD98A), Wall = Col.Hex(0x2B3360), WallDark = Col.Hex(0x171C3A), Edge = Col.Hex(0xE9F4FF), Neon1 = Col.Hex(0x19E3D2), Neon2 = Col.Hex(0xFF5FA8), Neon3 = Col.Hex(0xFFC93C), Line = Col.Hex(0x6F7BC4) };
            public static readonly Palette Red = new Palette { SkyLow = Col.Hex(0xFF1E1E), SkyHigh = Col.Hex(0x5A0000), Far = Col.Hex(0x9A0808), Near = Col.Hex(0x100000), Window = Col.Hex(0xFF1E1E), Wall = Col.Hex(0x180303), WallDark = Col.Hex(0x080000), Edge = Col.Hex(0xFFD9D2), Neon1 = Col.Hex(0xFF1E1E), Neon2 = Col.Hex(0xFF3B2B), Neon3 = Col.Hex(0xFF6A3A), Line = Col.Hex(0xC01414) };
        }

        /// How the camera shows the whole hall: width of the picture at the figures and height of its middle.
        /// The game covers the lowest tenth of the screen with its score bar, the board has to stay above that.
        public static void View(float w, float h, float aspect, out float wide, out float middle)
        {
            float s = Scale(w);
            wide = Math.Max(w + 2.5f, (h + 4.45f * s) * aspect);
            middle = (h + 4.45f * s) / 2 - 3.65f * s;                                 // on a tall screen the spare room is shared above and below
        }
        static float Scale(float w) => (w + 2.5f) / 20.2f;
        public static float BoardHeight(float w) => -1.05f * Scale(w);

        public static void Backdrop(Canvas c, float w, float h, Palette p)
        {
            w *= 1.13f; h *= 1.07f;                                                 // it lies further back and must still reach the edges
            var rnd = new Random(11); float hw = w / 2, wide = hw + 16;
            const float z = 2;
            c.Box(-wide, -2, wide, h + 8, z, p.SkyLow, p.SkyHigh);
            c.Quad(Cell.Dot, new Vec(w * 0.27f, h * 0.76f), z, h * 0.26f, p.Edge.Fade(0.9f)); c.Quad(Cell.Soft, new Vec(w * 0.27f, h * 0.76f), z, h * 0.9f, p.Edge.Fade(0.25f));
            for (int row = 0; row < 2; row++)
                for (float x = -wide; x < wide;)
                {
                    float bw = 1.3f + (float)rnd.NextDouble() * 2.2f, bh = h * (row == 0 ? 0.42f : 0.24f) + (float)rnd.NextDouble() * h * (row == 0 ? 0.36f : 0.26f);
                    var col = row == 0 ? p.Far : p.Near;
                    c.Box(x, -1, x + bw, bh, z, col, col);
                    if (rnd.Next(3) == 0) c.Box(x + bw * 0.4f, bh, x + bw * 0.46f, bh + 0.7f, z, col);
                    for (float wy = 0.5f; wy < bh - 0.35f; wy += 0.42f)
                        for (float wx = x + 0.2f; wx < x + bw - 0.3f; wx += 0.34f)
                            if (rnd.NextDouble() < (row == 0 ? 0.2 : 0.3)) c.Box(wx, wy, wx + 0.16f, wy + 0.2f, z, p.Window.Fade(row == 0 ? 0.35f : 0.7f));
                    x += bw + (float)rnd.NextDouble() * 0.5f;
                }
            // Pillars and railing of the car park
            const float q = 1.5f;
            int pillars = (int)Math.Round(w / 5.9f);
            for (int i = 0; i <= pillars; i++)
            {
                float x = -hw + w * i / pillars;
                c.Box(x - 0.42f, 0, x + 0.42f, h, q, p.WallDark, p.Wall); c.Box(x - 0.42f, 0, x - 0.3f, h, q, p.Line.Fade(0.5f), p.Line.Fade(0.25f));
                for (int s = 0; s < 4; s++) c.Four(new Vec(x - 0.42f, 0.25f + s * 0.4f), new Vec(x - 0.42f, 0.45f + s * 0.4f), new Vec(x + 0.42f, 0.7f + s * 0.4f), new Vec(x + 0.42f, 0.5f + s * 0.4f), q, p.Neon3.Fade(0.55f), p.Neon3.Fade(0.55f), p.Neon3.Fade(0.55f), p.Neon3.Fade(0.55f));
            }
            c.Box(-hw, 0, hw, 0.85f, q, p.WallDark, p.Wall); c.Box(-hw, 0.85f, hw, 0.95f, q, p.Line); c.Box(-hw, h - 0.55f, hw, h, q, p.WallDark, p.WallDark);
            // Neon signs: own shapes, no letters
            for (int i = 0; i < pillars; i++)
            {
                float x = -hw + w * (i + 0.5f) / pillars, y = h * (i % 2 == 0 ? 0.66f : 0.72f), s = h * 0.16f;
                var n = i % 3 == 0 ? p.Neon1 : i % 3 == 1 ? p.Neon2 : p.Neon3;
                c.Quad(Cell.Soft, new Vec(x, y), q, s * 4.4f, n.Fade(0.45f));
                c.Line(new Vec(x - s * 0.5f, y + s * 0.8f), new Vec(x - s * 0.5f, h - 0.5f), q, 0.05f, p.Line, p.Line); c.Line(new Vec(x + s * 0.5f, y + s * 0.8f), new Vec(x + s * 0.5f, h - 0.5f), q, 0.05f, p.Line, p.Line);
                c.Box(x - s * 1.1f, y - s * 0.8f, x + s * 1.1f, y + s * 0.8f, q, p.WallDark); Frame(c, x - s * 1.1f, y - s * 0.8f, x + s * 1.1f, y + s * 0.8f, q, 0.06f, n);
                switch (i % 3)
                {
                    case 0: c.Quad(Cell.Star, new Vec(x, y), q, s * 1.5f, n); c.Quad(Cell.Dot, new Vec(x, y), q, s * 0.4f, Col.White); break;
                    case 1: for (int k = 0; k < 3; k++) for (int side = -1; side < 2; side += 2) c.Line(new Vec(x + (k - 1.2f) * s * 0.55f, y + side * s * 0.45f), new Vec(x + (k - 0.75f) * s * 0.55f, y), q, 0.13f, n, n); break;
                    default: c.Quad(Cell.Thick, new Vec(x, y), q, s * 1.2f, n); c.Quad(Cell.Dot, new Vec(x, y), q, s * 0.45f, n); break;
                }
            }
        }

        static void Frame(Canvas c, float x0, float y0, float x1, float y1, float z, float t, Col col)
        { c.Box(x0, y0, x1, y0 + t, z, col); c.Box(x0, y1 - t, x1, y1, z, col); c.Box(x0, y0, x0 + t, y1, z, col); c.Box(x1 - t, y0, x1, y1, z, col); }

        /// Everything the ball bounces off: bright edges, so that floor, ceiling and walls can be seen at any speed.
        public static void Hall(Canvas c, float w, float h, Palette p)
        {
            float hw = w / 2, far = hw + 14; const float front = -0.7f, back = 1.5f;
            c.Floor(-hw, hw, 0, front, back, p.Wall, p.WallDark);
            var line = p.Line.Fade(0.55f);
            for (float x = -hw + 1.2f; x < hw; x += 2.4f) c.Floor(x - 0.04f, x + 0.04f, 0.002f, front + 0.2f, back - 0.2f, line, line.Fade(0.3f));
            c.Box(-far, -9, far, 0, front, Col.Mix(p.WallDark, Col.Black, 0.45f), p.WallDark); c.Box(-far, h, far, h + 9, front, p.WallDark, Col.Mix(p.WallDark, Col.Black, 0.4f));
            for (int s = -1; s < 2; s += 2) { float a = Math.Min(s * hw, s * far), b = Math.Max(s * hw, s * far); c.Box(a, 0, b, h, front, p.WallDark, p.WallDark); }
            const float t = 0.09f, glow = 0.5f; var none = p.Edge.Fade(0); var soft = p.Edge.Fade(0.16f);
            c.Box(-hw, 0, hw, glow, front, soft, none); c.Box(-hw, h - glow, hw, h, front, none, soft);
            c.Four(new Vec(-hw, 0), new Vec(-hw, h), new Vec(-hw + glow, h), new Vec(-hw + glow, 0), front, soft, soft, none, none);
            c.Four(new Vec(hw, 0), new Vec(hw, h), new Vec(hw - glow, h), new Vec(hw - glow, 0), front, soft, soft, none, none);
            c.Box(-hw - t, -t, hw + t, 0, front, p.Edge); c.Box(-hw - t, h, hw + t, h + t, front, p.Edge); c.Box(-hw - t, 0, -hw, h, front, p.Edge); c.Box(hw, 0, hw + t, h, front, p.Edge);
        }

        /// One of the players in the row under the ceiling. Whoever is out is dimmed and crossed out.
        public static void Head(Canvas c, Vec at, Col col, bool alive, bool mine)
        {
            const float z = 0.5f;
            c.Quad(Cell.Dot, at, z, 0.7f, Col.White.Fade(alive ? 0.85f : 0.25f)); c.Quad(Cell.Dot, at, z, 0.6f, Col.Hex(0x05060C, alive ? 1 : 0.6f)); c.Quad(Cell.Dot, at, z, 0.48f, alive ? col : Col.Mix(col, Col.Hex(0x232842), 0.75f));
            if (mine) c.Quad(Cell.Ring, at, z, 0.78f, Col.White.Fade(alive ? 1 : 0.4f));
            if (alive) return;
            for (int s = -1; s < 2; s += 2) c.Line(at + new Vec(-0.27f, -0.27f * s), at + new Vec(0.27f, 0.27f * s), z, 0.09f, Col.White, Col.White);
        }

        // ---------------------------------------------------------------- board

        static readonly string[] Digits =
        {
            "01110100011000110001100011000101110", "00100011000010000100001000010001110", "01110100010000100010001000100011111", "11111000100010000010000011000101110", "00010001100101010010111110001000010",
            "11111100001111000001000011000101110", "00110010001000011110100011000101110", "11111000010001000100010000100001000", "01110100011000101110100011000101110", "01110100011000101111000010001001100"
        };

        /// White digits made of lamps, like on a stadium board.
        public static void Number(Canvas c, long value, Vec middle, float height, float z, Col on, Col off)
        {
            string s = value.ToString(); float step = height / 7, x = middle.X - (s.Length * 6 - 1) * step / 2 + step / 2;
            foreach (char d in s)
            {
                for (int i = 0; i < 35; i++) { bool lit = Digits[d - '0'][i] == '1'; if (lit || off.A > 0) c.Quad(Cell.Dot, new Vec(x + i % 5 * step, middle.Y + height / 2 - step / 2 - i / 5 * step), z, step * 0.98f, lit ? on : off); }
                x += 6 * step;
            }
        }

        public static float PanelWidth(float w) => 15.8f * Scale(w);

        /// The buttons stand here instead of the speed until the first round is under way: outside the field, nothing is hidden.
        public static void Panel(Canvas c, float w)
        {
            const float z = -0.8f; float y = BoardHeight(w), s = Scale(w), x = PanelWidth(w) / 2, h = 0.85f * s;
            c.Box(-x, y - h, x, y + h, z, Col.Hex(0x05060C)); c.Box(-x + 0.08f, y - h + 0.08f, x - 0.08f, y + h - 0.08f, z, Col.Hex(0x232842));
        }

        /// speed: what to show, it counts up during the stop. fill: 0..1, full exactly when the ball flies off. col: whose ball it is
        public static void Board(Canvas c, float y, long speed, float fill, Col col, float time, int slot, int slots)
        {
            const float z = -0.8f; float middle = (slot - (slots - 1) / 2f) * 9.2f, scale = slots > 1 ? 0.8f : 1;
            Vec V(float dx, float dy) => new Vec(middle + dx * scale, y + dy * scale);
            void B(float x0, float y0, float x1, float y1, Col a) => c.Box(middle + x0 * scale, y + y0 * scale, middle + x1 * scale, y + y1 * scale, z, a);
            B(-5.3f, -0.85f, 5.3f, 0.85f, Col.Hex(0x05060C)); B(-5.2f, -0.75f, 5.2f, 0.75f, Col.Hex(0x232842)); B(-5.2f, 0.62f, 5.2f, 0.75f, col); B(-5.2f, -0.75f, 5.2f, -0.62f, col);
            B(-1.75f, -0.56f, 1.75f, 0.56f, Col.Hex(0x080A14));
            Number(c, speed, V(0, 0), (speed > 9999 ? 0.5f : 0.86f) * scale, z, Col.White, new Col());
            for (int i = 0; i < 10; i++)
            {
                bool lit = fill * 10 > i + 0.001f; var hot = Col.Mix(Col.Hex(0xFFE11A), Col.Hex(0xFF2A1A), i / 9f);
                for (int s = -1; s < 2; s += 2)
                {
                    float x = s * (2 + i * 0.32f);
                    if (lit) c.Quad(Cell.Soft, V(x, 0), z, 1.1f * scale, hot.Fade(0.45f));
                    float hgt = 0.22f + i * 0.03f;
                    B(x - 0.11f, -hgt, x + 0.11f, hgt, lit ? hot : Col.Hex(0x3B4163));
                }
            }
        }
    }

    /// <summary>A short pale light in the hall when the ball has become twice as fast. Never over the board, and with a long pause in between.</summary>
    public sealed class Flash
    {
        public const float From = 100, Pause = 2, Length = 0.12f, Most = 0.28f;
        int _step = -1; float _since = -99;
        public void Reset() => _step = -1;

        public void Hit(float speed, float now)
        {
            if (speed < From) return;
            int step = (int)Math.Floor(Math.Log(speed / From, 2));
            if (step <= _step || now - _since < Pause) return;
            _step = step; _since = now;
        }

        public float Alpha(float now) => now < _since ? 0 : Math.Max(0, Most * (1 - (now - _since) / Length));
    }

    /// <summary>One ball with its trail.</summary>
    public sealed class BallLook
    {
        struct Spot { public Vec At; public float Time, Speed; public Col C; }
        readonly System.Collections.Generic.List<Spot> _trail = new System.Collections.Generic.List<Spot>();
        const float Z = -0.8f;
        public void Clear() => _trail.Clear();

        /// To be called for every place the ball passes, also for each wall between two pictures.
        public void Pass(Vec at, float speed, Col c, float time)
        {
            if (_trail.Count > 0 && (_trail[_trail.Count - 1].At - at).Length < 0.02f) { var l = _trail[_trail.Count - 1]; if (time - l.Time < 0.02f) return; }
            _trail.Add(new Spot { At = at, Time = time, Speed = speed, C = c });
            if (_trail.Count > 200) _trail.RemoveAt(0);
        }

        public void Draw(Canvas c, Vec at, in Ball b, Col col, bool mine, float time, float part)
        {
            const float life = 0.28f, r = 0.2f;
            _trail.RemoveAll(s => time - s.Time > life);
            for (int i = 1; i < _trail.Count; i++)
            {
                Spot a = _trail[i - 1], e = _trail[i]; if (a.Speed < 25) continue;
                float ka = 1 - (time - a.Time) / life, ke = 1 - (time - e.Time) / life, wide = r * (1.1f + Math.Min(1.1f, a.Speed / 200));
                Vec d = e.At - a.At; float l = d.Length; if (l < 1e-4f) continue;
                Vec s = new Vec(-d.Y, d.X) * (1 / l), sa = s * (wide * ka), se = s * (wide * ke);
                c.Four(a.At - sa, a.At + sa, e.At + se, e.At - se, Z, a.C.Fade(0.85f * ka), a.C.Fade(0.85f * ka), e.C.Fade(0.85f * ke), e.C.Fade(0.85f * ke));
                if (a.Speed > 60) { sa = sa * 0.42f; se = se * 0.42f; c.Four(a.At - sa, a.At + sa, e.At + se, e.At - se, Z, Col.White.Fade(0.8f * ka), Col.White.Fade(0.8f * ka), Col.White.Fade(0.8f * ke), Col.White.Fade(0.8f * ke)); }
            }
            bool still = b.Stop > 0, flies = b.Mode == Mode.Fly && !still && b.Pause == 0;
            if (still)
            {
                float k = 1 - (b.Stop - part) / Math.Max(1f, b.StopTotal), size = 1.1f + Math.Min(2.2f, b.Speed / 70);
                c.Quad(Cell.Soft, at, Z, size * 2.4f, col.Fade(0.55f));
                for (int i = 0; i < 9; i++)                                                       // rays turning around the standing ball
                {
                    double w = i * Math.PI * 2 / 9 + time * 5; var d = new Vec((float)Math.Cos(w), (float)Math.Sin(w));
                    float len = size * (0.55f + 0.45f * (float)Math.Abs(Math.Sin(i * 2.4 + time * 9)));
                    Vec s = new Vec(-d.Y, d.X) * (0.1f + 0.05f * size), a = at + d * 0.24f, e = at + d * (0.24f + len);
                    c.Four(a - s * 0.3f, a + s * 0.3f, e + s, e - s, Z, Col.White.Fade(0.9f), Col.White.Fade(0.9f), Col.White.Fade(0), Col.White.Fade(0));
                }
                c.Quad(Cell.Ring, at, Z, 0.7f + 2.2f * (1 - k), Col.White.Fade(0.35f + 0.6f * k));  // closes when the ball flies off
            }
            float along = flies ? 1 + Math.Min(5, Math.Max(0, b.Speed - 15) / 45) : 1, across = flies ? 1 / (1 + (along - 1) * 0.09f) : 1;
            if (b.Pause > 0 && b.Mode == Mode.Fly) { along = 0.8f; across = 1.15f; }
            float angle = b.Mode == Mode.Fly ? (float)(Math.Atan2(b.Dir.Y, b.Dir.X) * 180 / Math.PI) : 0;
            float shake = still ? 0.02f + 0.04f * (1 - (float)b.Stop / Math.Max(1, (int)b.StopTotal)) : 0;
            at += new Vec((float)Math.Sin(time * 95), (float)Math.Sin(time * 83 + 1)) * shake;
            Vec p = at - (b.Mode == Mode.Fly ? b.Dir : new Vec()) * ((along - 1) * r * 0.8f);
            c.Quad(Cell.Dot, p, Z, r * 2.9f * along, r * 2.9f * across, angle, Col.Hex(0x070810));
            c.Quad(Cell.Dot, p, Z, r * 2.5f * along, r * 2.5f * across, angle, b.By < 0 ? Col.Hex(0xAEB6D8) : col);
            c.Quad(Cell.Dot, p, Z, r * 1.6f * along, r * 1.6f * across, angle, Col.White);
            if (!mine) return;
            for (int i = 0; i < 8; i++)                                                           // own ball: also recognisable without colours
            {
                double w = i * Math.PI / 4 + time * 1.5, v = w + 0.42;
                c.Line(p + new Vec((float)Math.Cos(w), (float)Math.Sin(w)) * (r * 2.2f), p + new Vec((float)Math.Cos(v), (float)Math.Sin(v)) * (r * 2.2f), Z, 0.07f, Col.White, Col.White);
            }
        }
    }

    /// <summary>Things over or behind everything: the red scene at the end of a round and the white flash.</summary>
    public static class Finale
    {
        public const float Length = 2.5f, Throw = 1.9f, Bar = 0.26f;      // Bar: height of a black bar, in half pictures

        /// Lies behind the figures and covers the hall. middle: where the rays come from
        public static void Behind(Canvas c, Vec middle, float time)
        {
            c.Box(middle.X - 60, middle.Y - 40, middle.X + 60, middle.Y + 40, 0.9f, Col.Hex(0xFF3C1C));
            for (int i = 0; i < 16; i++)
            {
                double w = i * Math.PI / 8 + time * 0.25, v = w + Math.PI / 16;
                Vec a = middle + new Vec((float)Math.Cos(w), (float)Math.Sin(w)) * 60, b = middle + new Vec((float)Math.Cos(v), (float)Math.Sin(v)) * 60;
                c.Four(middle, a, b, middle, 0.9f, Col.Hex(0xFFB21C), Col.Hex(0xFF7A1C), Col.Hex(0xFF7A1C), Col.Hex(0xFFB21C));
            }
        }
    }
}
