using System.Collections.Generic;
using Sideswipe.Core;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>What surrounds the game. Only the picture, collisions are computed in the core.</summary>
    interface IScenery
    {
        void Goal(int side);
        void Update(float dt, float nearLeft, float nearRight);
    }

    /// <summary>The hall of the hoops mode: parquet, rings, nets, backboards and dark stands. All sizes in units of the pitch, z goes away from the viewer.</summary>
    sealed class Court : IScenery
    {
        const float D = 1.6f, Deep = 1.45f;             // half depth of the pitch and of the ring
        const float Back = 5f, Boards = 7.2f, Glass = 7.5f, Balcony = 13f;      // end of the parquet, advertising boards, dimming, upper stand
        static readonly Color Wood = new Color(0.63f, 0.54f, 0.35f), Board = new Color(0.51f, 0.47f, 0.46f), Night = new Color(0.075f, 0.075f, 0.08f), Paint = new Color(0.93f, 0.92f, 0.88f);
        readonly Material[] _ring = new Material[2];
        readonly Crowd _crowd; readonly List<HudText> _signs = new List<HudText>(); readonly List<Color> _signColor = new List<Color>(); readonly List<string> _signText = new List<string>();
        float _flash; int _side = -1; bool _showsGoal;

        public Court(Transform root, Params p)
        {
            float hw = p[P.ArenaWidth] / 2, h = p[P.ArenaHeight], r = Mathf.Max(0.05f, p[P.CornerRadius]), X = hw + 18, low = -6, top = h + 6;
            Stadium.Light(root, new Vector3(0.25f, -0.7f, 1f), 1.05f, new Color(1f, 0.97f, 0.92f));
            Stadium.Light(root, new Vector3(-0.6f, 0.25f, 0.8f), 0.4f, new Color(0.8f, 0.85f, 1f));

            var m = new Model(); var net = new Model(); var front = new Model(); var glow = new Model();
            Material plate = Art.Flat(new Color(0.13f, 0.125f, 0.135f)), wall = Art.Lit(new Color(0.2f, 0.2f, 0.215f), 0.3f), line = Art.Flat(Paint), hex = Art.Blend(Art.Grid);
            Floor(m, p, hw, r, X, line);
            front.Front(plate, -X, low, X, 0, -D);

            // Frame: the wall with its round corners, closed all around, because in this mode there is no goal in it
            for (int team = 0; team < 2; team++)
            {
                float s = team == 0 ? -1 : 1; Color c = Visuals.TeamColor[team]; var way = new List<Vector2> { new Vector2(0, 0) };
                for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI / 2; way.Add(new Vector2(s * (hw - r + Mathf.Sin(a) * r), r - Mathf.Cos(a) * r)); }
                for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI / 2; way.Add(new Vector2(s * (hw - r + Mathf.Cos(a) * r), h - r + Mathf.Sin(a) * r)); }
                way.Add(new Vector2(0, h));
                float along = 0; const float dense = 0.2f;
                for (int i = 1; i + 1 < way.Count; i++)
                {
                    Vector2 a = way[i], b = way[i + 1]; Vector3 inwards = new Vector3(0, h / 2) - (Vector3)(a + b) / 2; float next = along + (b - a).magnitude * dense;
                    bool ramp = b.y <= r + 0.01f;
                    m.Quad(ramp ? Art.Lit(Color.Lerp(c, Color.white, 0.1f), 0.4f) : wall, new Vector3(a.x, a.y, -D), new Vector3(b.x, b.y, -D), new Vector3(b.x, b.y, D), new Vector3(a.x, a.y, D), inwards);
                    if (!ramp)
                    {
                        Vector3 off = inwards.normalized * 0.02f;
                        net.Quad(hex, new Vector3(a.x, a.y, -D) + off, new Vector3(b.x, b.y, -D) + off, new Vector3(b.x, b.y, D) + off, new Vector3(a.x, a.y, D) + off, inwards, along, 0, next, 2 * D * dense, Visuals.A(Color.Lerp(c, Color.white, 0.2f), 0.4f));
                    }
                    along = next;
                    float o = s * X;
                    if (Mathf.Abs(a.y - b.y) > 1e-4f) front.Quad(plate, new Vector3(a.x, a.y, -D), new Vector3(b.x, b.y, -D), new Vector3(o, b.y, -D), new Vector3(o, a.y, -D), Vector3.back);
                }
                front.Front(plate, Mathf.Min(0, s * X), h, Mathf.Max(0, s * X), top, -D);
                glow.Band(Art.Flat(Color.Lerp(c, Color.white, 0.3f)), way, -D - 0.02f, 0.05f, 0.05f, Color.white);
                glow.Band(Art.Add(Art.Soft), way, -D - 0.03f, 0.35f, 0.35f, Visuals.A(c, 0.3f));
                Basket(m, net, p, team, s, hw);
            }
            _crowd = new Crowd(); var back = new Layers();
            Hall(root, back, hw, X);
            back.Build(root, "Halle"); _crowd.Build(root);
            Layers.Put(m.Build(root, "Feld"), -100); Layers.Put(net.Build(root, "Netz"), -50); Layers.Put(front.Build(root, "Vorn"), -20); Layers.Put(glow.Build(root, "Neon"), -10);
        }

        // ------------------------------------------------------------ floor

        const float High = 0.02f;                       // paint lies a little above the parquet

        /// A rectangle painted on the floor.
        static void Flat(Model m, Material look, float x0, float x1, float z0, float z1, float y = High)
            => m.Quad(look, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up);

        /// A painted part of an ellipse. The floor is seen very flat, so lines need more width in depth.
        static void Arc(Model m, Material look, float x, float radius, float from, float to)
        {
            const int n = 64; const float wx = 0.045f, wz = 0.1f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)n) * Mathf.PI, b = Mathf.Lerp(from, to, (i + 1f) / n) * Mathf.PI, z = Mathf.Sin((a + b) / 2) * radius;
                if (z < -D + 0.05f || z > Back - 0.05f) continue;
                Vector3 At(float w, float side) => new Vector3(x + Mathf.Cos(w) * (radius + side * wx), High, Mathf.Sin(w) * (radius + side * wz));
                m.Quad(look, At(a, -1), At(b, -1), At(b, 1), At(a, 1), Vector3.up);
            }
        }

        static void Floor(Model m, Params p, float hw, float r, float X, Material line)
        {
            float tip = Hoop.Tip(p);
            var wood = Art.Lit(Wood, 0.35f, 0, Art.Wood); var edge = Art.Lit(new Color(0.34f, 0.33f, 0.33f), 0.2f);
            void Parquet(float x0, float x1, float z0, float z1) => m.Quad(wood, new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), Vector3.up, x0 / 8, z0 / 4, x1 / 8, z1 / 4);
            Parquet(-hw + r, hw - r, -D, D); Parquet(-hw - 0.5f, hw + 0.5f, D, Back);
            Flat(m, edge, -X, X, Back, Boards, 0); foreach (float s in new[] { -1f, 1f }) Flat(m, edge, Mathf.Min(s * (hw + 0.5f), s * X), Mathf.Max(s * (hw + 0.5f), s * X), D, Back, 0);

            Flat(m, line, -0.045f, 0.045f, -D, Back); Arc(m, line, 0, 1.45f, 0, 2);
            for (int team = 0; team < 2; team++)
            {
                float s = team == 0 ? -1 : 1, lane = 1.4f, foul = tip - 1.6f; Color c = Visuals.TeamColor[team];
                var tint = Art.Lit(Color.Lerp(c, Color.white, 0.3f), 0.3f); var trim = Art.Flat(Color.Lerp(c, Color.white, 0.25f));
                void Bar(Material look, float x0, float x1, float z0, float z1, float y = High) => Flat(m, look, Mathf.Min(s * x0, s * x1), Mathf.Max(s * x0, s * x1), z0, z1, y);
                const int n = 20;                       // half a circle in team colour in front of the lane
                for (int i = 0; i < n; i++)
                {
                    float a = -lane + lane * i / n, b = -lane + lane * (i + 1) / n, za = Mathf.Sqrt(Mathf.Max(0, lane * lane - a * a)), zb = Mathf.Sqrt(Mathf.Max(0, lane * lane - b * b));
                    m.Quad(tint, new Vector3(s * (foul + a), High / 2, -za), new Vector3(s * (foul + b), High / 2, -zb), new Vector3(s * (foul + b), High / 2, zb), new Vector3(s * (foul + a), High / 2, za), Vector3.up);
                }
                Arc(m, line, s * foul, lane, 0, 2); Bar(line, foul - 0.045f, foul + 0.045f, -lane, lane);
                Bar(trim, foul, hw - r, lane - 0.12f, lane + 0.12f); Bar(trim, foul, hw - r, -lane - 0.12f, -lane + 0.12f);
                Arc(m, line, s * (hw - 2.2f), 6.4f, s > 0 ? 0.5f : -0.5f, s > 0 ? 1.5f : 0.5f);
                Bar(trim, 0, hw, Back - 0.3f, Back);
            }
        }

        // ------------------------------------------------------------ stands

        /// Everything behind the pitch. It is kept dark, because the game takes place in front of it.
        void Hall(Transform root, Layers m, float hw, float X)
        {
            const float roof = 22;
            Material dark = Art.Flat(new Color(0.03f, 0.03f, 0.036f)), step = Art.Flat(new Color(0.115f, 0.115f, 0.125f)), concrete = Art.Flat(new Color(0.24f, 0.24f, 0.25f)), light = Art.Flat(new Color(0.36f, 0.36f, 0.37f)), shade = Art.Flat(new Color(0.16f, 0.16f, 0.17f));
            var spot = Art.Add(Art.Atlas);
            void Spot(float x0, float y0, float x1, float y1, float z, Color c) => m.Front(spot, x0, y0, x1, y1, z, 0.004f, 0.008f, 0.246f, 0.49f, c);

            m.Front(Art.Flat(Night), -X - 14, 0, X + 14, roof, 24); m.Front(dark, -X - 6, 0, X + 6, 4.8f, Balcony + 0.4f);
            for (int row = 0; row < 4; row++) Row(m, step, 1.25f + row * 0.72f, 8.2f + row * 1.15f, X + 4);
            for (int row = 0; row < 5; row++) Row(m, step, 6.5f + row * 0.95f, Balcony + 1.2f + row * 1.3f, X + 10);

            // Balcony with lit boxes in the middle
            m.Front(concrete, -X - 6, 4.7f, X + 6, 6.1f, Balcony); m.Front(shade, -X - 6, 4.45f, X + 6, 4.7f, Balcony - 0.02f);
            m.Front(light, -6.4f, 4.55f, 6.4f, 7.1f, Balcony - 0.1f); m.Front(shade, -0.09f, 4.55f, 0.09f, 7.1f, Balcony - 0.12f);
            for (int team = 0; team < 2; team++)
            {
                float s = team == 0 ? -1 : 1; Color c = Visuals.TeamColor[team]; var trim = Art.Flat(Color.Lerp(Color.black, c, 0.75f));
                void Side(Material look, float x0, float y0, float x1, float y1, float z) => m.Front(look, Mathf.Min(s * x0, s * x1), y0, Mathf.Max(s * x0, s * x1), y1, z);
                Side(trim, 6.4f, 6f, X + 6, 6.12f, Balcony - 0.03f);
                for (int i = 0; i < 4; i++) Window(m, s * (1.15f + i * 1.45f), 5.85f, 0.6f, 0.62f, Balcony - 0.13f, c, i);
                foreach (float x in new[] { 8.4f, 14.5f, 21f }) Side(light, x, 0, x + 0.55f, 4.5f, Balcony - 0.5f);

                // Box below the roof, held by struts
                const float hang = 12f; Side(light, 4.2f, 11.2f, 11.6f, 12.7f, hang); Side(shade, 4.2f, 11.05f, 11.6f, 11.2f, hang - 0.02f);
                for (int i = 0; i < 4; i++) Window(m, s * (5.2f + i * 1.8f), 11.95f, 0.78f, 0.5f, hang - 0.03f, c, 3 - i);
                for (int i = 0; i < 3; i++) m.Box(concrete, new Vector3(s * (5.4f + i * 2.7f), 9.9f, hang + 0.6f), new Vector3(0.2f, 2.7f, 0.2f), s * 28);

                // Column with a banner
                float at = hw - 1.4f; Side(concrete, at, 0, at + 3.6f, roof, 7.9f); Side(shade, at + 1.2f, 0, at + 1.35f, roof, 7.88f); Side(trim, at, 0, at + 0.45f, roof, 7.87f);
                Side(Art.Flat(Color.Lerp(Color.black, c, 0.45f)), at + 1.7f, 7.4f, at + 3.2f, 11.4f, 7.86f); foreach (float x in new[] { 1.85f, 2.9f }) Side(trim, at + x, 3.6f, at + x + 0.14f, 7.4f, 7.86f);

                // Lights: a coloured beam from the floor, a white cone from the roof
                Spot(s * 7f - 1.1f, -3.2f, s * 7f + 1.1f, 7.6f, Glass - 0.1f, Visuals.A(Color.Lerp(c, Color.white, 0.1f), 0.75f));
                Spot(s * (at + 1.8f) - 3.4f, 5f, s * (at + 1.8f) + 3.4f, 22f, Glass - 0.12f, new Color(1f, 0.97f, 0.9f, 0.3f));

                // Dims the stands, more at the top
                Color tint = Color.Lerp(Night, c, 0.06f);
                m.Front(Art.Blend(Art.White), Mathf.Min(0, s * (X + 8)), 0, Mathf.Max(0, s * (X + 8)), roof, Glass, 0, 0, 1, 1, Visuals.A(tint, 0.5f), Visuals.A(tint, 0.62f));
            }

            // Cube in the middle of the roof
            const float cube = Glass - 0.2f;            // in front of the dimming, so that it can be read
            m.Front(Art.Flat(new Color(0.17f, 0.17f, 0.18f)), -2.3f, 10.7f, 2.3f, roof, cube); m.Front(Art.Flat(new Color(0.08f, 0.08f, 0.085f)), -2.17f, 8.3f, 2.17f, 10.75f, cube - 0.02f);
            for (int team = 0; team < 2; team++) m.Front(Art.Flat(Color.Lerp(Color.black, Visuals.TeamColor[team], 0.28f)), team == 0 ? -2.04f : 0, 8.43f, team == 0 ? 0 : 2.04f, 10.62f, cube - 0.04f);
            Sign(root, new Vector3(0, 9.52f, cube - 0.06f), 8.2f, "AUTOKORB", new Color(0.7f, 0.71f, 0.73f));

            // Advertising boards
            m.Front(dark, -X - 2, 0, X + 2, 1.05f, Boards);
            for (int i = -3; i <= 3; i++)
            {
                Color c = i == 0 ? new Color(0.9f, 0.9f, 0.92f) : Color.Lerp(Visuals.TeamColor[i < 0 ? 0 : 1], Color.white, 0.25f);
                Sign(root, new Vector3(i * 7f, 0.52f, Boards - 0.05f), 6.5f, i % 2 == 0 ? "AUTOKORB" : "PUMMEL PARTY", c * 0.8f + new Color(0, 0, 0, 0.2f));
            }
            for (int team = 0; team < 2; team++) m.Front(Art.Flat(Visuals.TeamColor[team] * 0.85f), team == 0 ? -X - 2 : 0, 1.03f, team == 0 ? 0 : X + 2, 1.13f, Boards - 0.02f);
            var lamp = Art.Flat(new Color(1f, 0.98f, 0.92f));
            foreach (float x in new[] { 3.2f, 4.1f, 5f, 5.9f, 6.8f }) foreach (float s in new[] { -1f, 1f }) { m.Box(shade, new Vector3(s * x, 0.12f, Back + 0.8f), new Vector3(0.05f, 0.24f, 0.05f)); m.Box(lamp, new Vector3(s * x, 0.27f, Back + 0.8f), new Vector3(0.14f, 0.1f, 0.1f)); }
        }

        void Row(Layers m, Material step, float y, float z, float wide)
        {
            m.Front(step, -wide, y - 1.5f, wide, y, z);
            _crowd.Row(y, z, wide);
        }

        /// A lit window, brighter towards the middle of the hall.
        static void Window(Layers m, float x, float y, float w, float h, float z, Color c, int place)
        {
            Color inside = Color.Lerp(new Color(0.12f, 0.13f, 0.15f), Color.Lerp(c, Color.white, 0.3f), 0.95f - 0.24f * place);
            m.Front(Art.Flat(new Color(0.09f, 0.09f, 0.1f)), x - w - 0.06f, y - h - 0.06f, x + w + 0.06f, y + h + 0.06f, z); m.Front(Art.Flat(inside), x - w, y - h, x + w, y + h, z - 0.01f);
        }

        void Sign(Transform root, Vector3 at, float size, string text, Color c)
        {
            var t = new HudText(root, "Bande", at, size, Layers.Order(at.z) - 1); t.Set(text, c); _signs.Add(t); _signText.Add(text); _signColor.Add(c);
        }

        // ------------------------------------------------------------ basket

        void Basket(Model m, Model nets, Params p, int team, float s, float hw)
        {
            float tip = Hoop.Tip(p), rim = p[P.RimHeight], tube = p[P.RimRadius], curve = p[P.NetCurve]; Color c = Visuals.TeamColor[team];
            // Seen from above the ring is a U: round at its tip, then straight to the wall.
            float bend = Mathf.Min(Deep, hw - tip); var plan = new List<Vector2>();
            plan.Add(new Vector2(hw, -Deep));
            for (int i = 0; i <= 20; i++) { float a = i / 20f * Mathf.PI; plan.Add(new Vector2(tip + bend - Mathf.Sin(a) * bend, -Mathf.Cos(a) * Deep)); }
            plan.Add(new Vector2(hw, Deep));
            _ring[team] = Art.Keep(new Material(Art.Lit(Color.white, 0.6f))); _ring[team].color = c;
            Tube(m, _ring[team], plan, s, rim, tube);

            // The net hangs from the ring and swings outwards at the floor, like the wall the core uses. In front it is thinner, so that cars below stay visible.
            // The texture runs along the length of the ring, not per piece: the straight pieces are much longer than those of the bend.
            Material net = Art.Blend(Art.Grid), veil = Art.Blend(Art.White); const int steps = 10; const float dense = 0.35f; float u = 0;
            for (int i = 0; i + 1 < plan.Count; i++)
            {
                Vector2 a = plan[i], b = plan[i + 1]; float u0 = u; u += (b - a).magnitude * dense; float alpha = (a.y + b.y) / 2 < 0 ? 0.3f : 0.6f;
                Vector2 na = Out(a, tip + bend), nb = Out(b, tip + bend);
                for (int k = 0; k < steps; k++)
                {
                    float y0 = rim * k / steps, y1 = rim * (k + 1) / steps, f0 = Flare(y0, curve), f1 = Flare(y1, curve);
                    Vector3 At(Vector2 q, Vector2 n, float y, float f) => new Vector3(s * (q.x + n.x * f), y, Mathf.Clamp(q.y + n.y * f, -D + 0.02f, D - 0.02f));
                    nets.Quad(net, At(a, na, y0, f0), At(b, nb, y0, f0), At(b, nb, y1, f1), At(a, na, y1, f1), Vector3.back, u0, y0 * dense, u, y1 * dense, Visuals.A(Color.Lerp(c, Color.white, 0.35f), alpha));
                    nets.Quad(veil, At(a, na, y0, f0), At(b, nb, y0, f0), At(b, nb, y1, f1), At(a, na, y1, f1), Vector3.back, 0, 0, 1, 1, Visuals.A(c, 0.42f * alpha * (0.4f + 0.6f * k / steps)), Visuals.A(c, 0.42f * alpha * (0.4f + 0.6f * (k + 1) / steps)));
                }
            }

            // Backboard on the wall: grey plate, frame and inner rectangle in team colour
            float x = hw - 0.03f, y2 = Mathf.Min(rim + 4.2f, p[P.ArenaHeight] - p[P.CornerRadius]);
            Plate(m, Art.Lit(Board, 0.5f), s, x, rim, y2, Deep); var trim = Art.Flat(c);
            Rim(m, trim, s, x - 0.02f, rim, y2, Deep, 0.12f); Rim(m, trim, s, x - 0.02f, rim + 0.5f, Mathf.Min(rim + 2f, y2 - 0.3f), Deep * 0.45f, 0.09f);
        }

        /// Direction in which the net swings outwards, seen from above. Only the round part does.
        static Vector2 Out(Vector2 q, float middle) => q.x >= middle - 0.001f ? Vector2.zero : new Vector2(q.x - middle, 0).normalized * Mathf.Clamp01((middle - q.x) / Deep);
        static float Flare(float y, float curve) { if (y >= curve) return 0; float d = curve - y; return curve - Mathf.Sqrt(Mathf.Max(0, curve * curve - d * d)); }

        static void Plate(Model m, Material look, float s, float x, float y0, float y1, float z)
            => m.Quad(look, new Vector3(s * x, y0, -z), new Vector3(s * x, y0, z), new Vector3(s * x, y1, z), new Vector3(s * x, y1, -z), new Vector3(-s, 0, 0));

        static void Rim(Model m, Material look, float s, float x, float y0, float y1, float z, float w)
        {
            void Bar(float a, float b, float c, float d) => m.Quad(look, new Vector3(s * x, a, c), new Vector3(s * x, a, d), new Vector3(s * x, b, d), new Vector3(s * x, b, c), new Vector3(-s, 0, 0));
            Bar(y0, y0 + w, -z, z); Bar(y1 - w, y1, -z, z); Bar(y0, y1, -z, -z + w); Bar(y0, y1, z - w, z);
        }

        static void Tube(Model m, Material look, List<Vector2> plan, float s, float y, float radius)
        {
            const int around = 10; Vector3 P(int i) => new Vector3(s * plan[i].x, y, plan[i].y);
            Vector3 Across(int i) { Vector3 d = P(Mathf.Min(i + 1, plan.Count - 1)) - P(Mathf.Max(i - 1, 0)); return new Vector3(d.z, 0, -d.x).normalized; }
            for (int i = 0; i + 1 < plan.Count; i++)
                for (int k = 0; k < around; k++)
                {
                    Vector3 Round(int at, int q) { float a = q * 2 * Mathf.PI / around; return (Across(at) * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * radius; }
                    m.Quad(look, P(i) + Round(i, k), P(i + 1) + Round(i + 1, k), P(i + 1) + Round(i + 1, k + 1), P(i) + Round(i, k + 1), Round(i, k) + Round(i, k + 1));
                }
        }

        public void Goal(int side) { _flash = 1; _side = side; _crowd.Cheer(); }

        public void Update(float dt, float nearLeft, float nearRight)
        {
            _flash = Mathf.Max(0, _flash - dt / 1.8f); _crowd.Update(dt);
            for (int i = 0; i < 2; i++)
                _ring[i].color = Color.Lerp(Visuals.TeamColor[i], Color.white, 0.25f * (i == 0 ? nearLeft : nearRight) + (i == _side ? _flash * (0.4f + 0.4f * Mathf.Sin(Time.time * 26)) : 0));

            // After a basket all boards show it in the colour of the team that has scored
            bool goal = _flash > 0; if (!goal && !_showsGoal) return;
            _showsGoal = goal; Color c = goal ? Color.Lerp(Visuals.TeamColor[1 - _side], Color.white, 0.5f + 0.5f * Mathf.Sin(Time.time * 14)) : Color.white;
            for (int i = 0; i < _signs.Count; i++) _signs[i].Set(goal ? "KORB!" : _signText[i], goal ? c : _signColor[i]);
        }
    }

    /// <summary>
    /// Flat pictures behind each other. In a mod scene the only shader for plain colours is the sprite shader, and it writes no depth:
    /// what is drawn later covers what is in front of it. So every depth gets its own object, and its drawing order follows from the depth.
    /// </summary>
    sealed class Layers
    {
        readonly Dictionary<int, Model> _models = new Dictionary<int, Model>();

        /// Further away = earlier. For z above 1, so that the pitch, balls and effects come later.
        public static int Order(float z) => -Mathf.RoundToInt(z * 100);
        public static void Put(Transform t, int order) => t.GetComponent<Renderer>().sortingOrder = order;

        Model At(float z) { int o = Order(z); if (!_models.TryGetValue(o, out var m)) _models[o] = m = new Model(); return m; }

        public void Front(Material look, float x0, float y0, float x1, float y1, float z, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1, Color? from = null, Color? to = null)
            => At(z).Front(look, x0, y0, x1, y1, z, u0, v0, u1, v1, from, to);
        public void Box(Material look, Vector3 at, Vector3 size, float tilt = 0) => At(at.z - size.z / 2).Box(look, at, size, tilt);
        public void Build(Transform root, string name) { foreach (var x in _models) Put(x.Value.Build(root, name), x.Key); }
    }

    /// <summary>Spectators in four groups that jump by turns. Every group has one object per row and pose, because the rows have to be drawn from back to front.</summary>
    sealed class Crowd
    {
        const int Groups = 4;
        sealed class Seats { public int Order; public readonly Model[] Models = new Model[Groups * 2]; }
        readonly List<Seats> _rows = new List<Seats>(); readonly Transform[] _groups = new Transform[Groups]; readonly GameObject[] _poses = new GameObject[Groups * 2];
        readonly System.Random _random = new System.Random(5); float _cheer;

        /// Starts a row, everybody added from now on sits in it.
        public void Row(float z)
        {
            _rows.Add(new Seats { Order = Layers.Order(z) }); var models = _rows[_rows.Count - 1].Models;
            for (int i = 0; i < models.Length; i++) models[i] = new Model();
        }

        /// <param name="who">0 to 7: four people of the blue team, then four of the orange one</param>
        public void Add(int who, int group, float x, float y, float size, float z)
        {
            for (int up = 0; up < 2; up++)              // the sprite shader ignores tiling and offset, so each pose has its own picture coordinates
                _rows[_rows.Count - 1].Models[group * 2 + up].Front(Art.Blend(Art.Fans), x - size * 0.42f, y, x + size * 0.42f, y + size, z, who / 8f + 0.002f, up * 0.5f + 0.004f, (who + 1) / 8f - 0.002f, up * 0.5f + 0.496f);
        }

        /// <param name="y">height of the seats</param>
        public void Row(float y, float z, float wide)
        {
            Row(z + 0.35f);
            for (float x = -wide + 0.4f * (float)_random.NextDouble(); x < wide; x += 0.92f)
            {
                if (_random.NextDouble() < 0.1) continue;                       // a few empty seats
                int team = _random.NextDouble() < 0.88 ? (x < 0 ? 0 : 1) : _random.Next(2), who = team * 4 + _random.Next(4), group = _random.Next(Groups);
                float at = x + (float)_random.NextDouble() * 0.25f, size = 1.15f + (float)_random.NextDouble() * 0.2f;
                Add(who, group, at, y - 0.1f, size, z + 0.35f);
            }
        }

        public void Build(Transform root)
        {
            for (int i = 0; i < Groups; i++)
            {
                _groups[i] = Visuals.Group(root, "Fans");
                for (int up = 0; up < 2; up++)
                {
                    var pose = Visuals.Group(_groups[i], up == 0 ? "Sitzen" : "Jubeln"); _poses[i * 2 + up] = pose.gameObject;
                    foreach (var row in _rows) Layers.Put(row.Models[i * 2 + up].Build(pose, "Reihe"), row.Order);
                    pose.gameObject.SetActive(up == 0);
                }
            }
        }

        public void Cheer() { _cheer = 1; }

        public void Update(float dt)
        {
            _cheer = Mathf.Max(0, _cheer - dt / 3.5f); float t = Time.time;
            for (int i = 0; i < Groups; i++)
            {
                bool up = _cheer > 0.05f && Mathf.Sin(t * 9 + i * 1.7f) > -0.3f;
                if (_poses[i * 2 + 1].activeSelf != up) { _poses[i * 2].SetActive(!up); _poses[i * 2 + 1].SetActive(up); }
                _groups[i].localPosition = new Vector3(0, _cheer > 0 ? Mathf.Abs(Mathf.Sin(t * 8 + i * 1.7f)) * 0.42f * Mathf.Min(1, _cheer * 3) : Mathf.Sin(t * 2.1f + i * 1.6f) * 0.035f, 0);
            }
        }
    }
}
