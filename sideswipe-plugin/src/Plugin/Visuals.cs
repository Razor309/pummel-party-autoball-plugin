using System.Collections.Generic;
using Sideswipe.Core;
using UnityEngine;

namespace Sideswipe
{
    static class Visuals
    {
        public static readonly Color[] TeamColor = { new Color(0.1f, 0.42f, 1f), new Color(1f, 0.47f, 0.06f) };
        public static readonly string[] TeamName = { "BLAU", "ORANGE" };

        public static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        public static Color ShotColor(Shot s) => s == Shot.Purple ? new Color(0.72f, 0.25f, 1f) : s == Shot.Gold ? new Color(1f, 0.78f, 0.15f) : s == Shot.White ? Color.white : new Color(1f, 0.2f, 0.55f);
        public static string ShotName(Shot s) => s.ToString().ToUpperInvariant() + " SHOT";
        public static Vector3 V(Vec v, float z = 0) => new Vector3(v.X, v.Y, z);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    /// <summary>Pitch, goals, stands, spectators and floodlights. Only the picture, collisions are computed in the core.</summary>
    sealed class Stadium : IScenery
    {
        const float D = 1.6f;                   // half depth of the pitch
        readonly Crowd _crowd = new Crowd();
        readonly Renderer[] _goalGlow = new Renderer[2];
        readonly Material[] _goalLight = new Material[2];
        float _goalFlash;
        int _goalSide;

        public Stadium(Transform root, Params p)
        {
            float hw = p[P.ArenaWidth] / 2, h = p[P.ArenaHeight], r = Mathf.Max(0.05f, p[P.CornerRadius]), gb = p[P.GoalBottom], gt = p.GoalTop;
            float gd = p[P.BallRadius] * 2 + 0.5f, X = hw + gd + 1f, low = -5f, top = h + 1.1f;
            var steel = Art.Lit(new Color(0.16f, 0.18f, 0.27f), 0.45f, 0.2f, Art.Panel);
            var front = Art.Lit(new Color(0.03f, 0.036f, 0.07f), 0.35f, 0f);
            var soft = Art.Add(Art.Soft);

            Light(root, new Vector3(0.25f, -0.7f, 1f), 1.05f, new Color(1f, 0.97f, 0.92f));
            Light(root, new Vector3(-0.6f, 0.25f, 0.8f), 0.4f, new Color(0.7f, 0.82f, 1f));
            Light(root, new Vector3(0.5f, -0.5f, -1f), 0.55f, new Color(0.8f, 0.88f, 1f));       // bright edges from behind

            // The two halves of the frame: from goal to goal, once below and once above.
            var m = new Model(); var neon = new Model();
            for (int up = 0; up < 2; up++)
            {
                var line = new List<Vector2>();
                float Y(float y) => up == 1 ? h - y : y;
                float goal = up == 1 ? h - gt : gb;
                line.Add(new Vector2(-hw, Y(goal)));
                for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI / 2; line.Add(new Vector2(-hw + r - Mathf.Cos(a) * r, Y(r - Mathf.Sin(a) * r))); }
                int flat = Mathf.Max(8, Mathf.RoundToInt((2 * hw - 2 * r) / 2) / 2 * 2);
                for (int i = 1; i < flat; i++) line.Add(new Vector2(Mathf.Lerp(-hw + r, hw - r, i / (float)flat), Y(0)));
                for (int i = 0; i <= 12; i++) { float a = i / 12f * Mathf.PI / 2; line.Add(new Vector2(hw - r + Mathf.Sin(a) * r, Y(r - Mathf.Cos(a) * r))); }
                line.Add(new Vector2(hw, Y(goal)));

                float way = 0;
                for (int i = 0; i + 1 < line.Count; i++)
                {
                    Vector2 a = line[i], b = line[i + 1]; float len = (b - a).magnitude;
                    if (len < 1e-4f) continue;
                    Vector3 inwards = new Vector3(0, h / 2) - (Vector3)(a + b) / 2;
                    bool grass = up == 0 && Mathf.Abs(a.y - b.y) < 1e-4f;
                    m.Quad(grass ? Art.Lit(Color.white, 0.05f, 0, Art.Turf) : steel, new Vector3(a.x, a.y, -D), new Vector3(b.x, b.y, -D), new Vector3(b.x, b.y, D), new Vector3(a.x, a.y, D), inwards,
                        way / (grass ? 4 : 2), 0, (way + len) / (grass ? 4 : 2), grass ? 1 : 2);
                    way += len;
                    // front side: sideways to the outer edge, below the floor and above the roof straight down and up
                    float edge = up == 1 ? top : low;
                    if (Mathf.Abs(a.y - b.y) < 1e-4f) m.Quad(front, new Vector3(a.x, a.y, -D), new Vector3(b.x, b.y, -D), new Vector3(b.x, edge, -D), new Vector3(a.x, edge, -D), Vector3.back);
                    else { float o = a.x + b.x < 0 ? -X : X; m.Quad(front, new Vector3(a.x, a.y, -D), new Vector3(b.x, b.y, -D), new Vector3(o, b.y, -D), new Vector3(o, a.y, -D), Vector3.back); }
                }
                float e0 = up == 1 ? top : low;
                foreach (float s in new[] { -1f, 1f }) m.Front(front, Mathf.Min(s * (hw - r), s * X), Mathf.Min(Y(0), e0), Mathf.Max(s * (hw - r), s * X), Mathf.Max(Y(0), e0), -D);

                for (int team = 0; team < 2; team++)
                {
                    var half = line.FindAll(q => team == 0 ? q.x <= 0.01f : q.x >= -0.01f); Color c = Visuals.TeamColor[team];
                    neon.Band(Art.Flat(Color.Lerp(c, Color.white, 0.35f)), half, -D - 0.02f, 0.045f, 0.045f, Color.white);
                    neon.Band(soft, half, -D - 0.03f, 0.4f, 0.4f, Visuals.A(c, 0.35f));
                }
            }

            // Glass at the back: dims the stands, so that ball and cars stand out.
            var glass = Art.Blend(Art.White); var night = new Color(0.03f, 0.045f, 0.1f);
            for (int team = 0; team < 2; team++)
            {
                float x0 = team == 0 ? -hw : 0, x1 = team == 0 ? 0 : hw; Color c = Visuals.TeamColor[team];
                m.Front(glass, x0, 0, x1, h, D, 0, 0, 1, 1, Visuals.A(Color.Lerp(night, c, 0.13f), 0.52f), Visuals.A(Color.Lerp(night, c, 0.06f), 0.34f));
                neon.Front(Art.Add(Art.Grid), x0, 0, x1, h, D - 0.02f, x0 / 7f, 0, x1 / 7f, h / 7f, Visuals.A(c, 0.17f), Visuals.A(c, 0.05f));
                neon.Front(soft, x0, -0.9f, x1, 1.5f, D - 0.03f, 0, 0, 1, 1, Visuals.A(c, 0.22f));
            }
            var white = new Color(0.75f, 0.85f, 1f, 0.4f); var circle = new List<Vector2>();
            for (int i = 0; i < 48; i++) { float a = i * Mathf.PI / 24; circle.Add(new Vector2(Mathf.Cos(a) * 2.2f, h / 2 + Mathf.Sin(a) * 2.2f)); }
            neon.Band(Art.Add(Art.White), circle, D - 0.04f, 0.035f, 0.035f, white, true);
            neon.Band(Art.Add(Art.White), new[] { new Vector2(0, 0), new Vector2(0, h / 2 - 2.2f) }, D - 0.04f, 0.035f, 0.035f, white);
            neon.Band(Art.Add(Art.White), new[] { new Vector2(0, h / 2 + 2.2f), new Vector2(0, h) }, D - 0.04f, 0.035f, 0.035f, white);

            for (int team = 0; team < 2; team++) Goal(root, m, neon, team, hw, gd, gb, gt, front);

            // Roof: girder with small lamps
            for (float x = -X; x < X; x += 1.4f) { m.Box(steel, new Vector3(x + 0.7f, h + 0.55f, -D - 0.08f), new Vector3(1.5f, 0.09f, 0.08f), 32); m.Box(steel, new Vector3(x + 0.7f, h + 0.55f, -D - 0.08f), new Vector3(1.5f, 0.09f, 0.08f), -32); }
            m.Box(steel, new Vector3(0, h + 1.05f, -D - 0.06f), new Vector3(2 * X, 0.14f, 0.16f)); m.Box(steel, new Vector3(0, h + 0.14f, -D - 0.06f), new Vector3(2 * X, 0.14f, 0.16f));

            Stands(root, hw, h, gd);
            m.Build(root, "Spielfeld"); neon.Build(root, "Leuchtlinien");
        }

        public static void Light(Transform root, Vector3 direction, float strength, Color color)
        {
            var l = Visuals.Group(root, "Licht").gameObject.AddComponent<Light>();
            l.type = LightType.Directional;
            l.transform.rotation = Quaternion.LookRotation(direction);
            l.intensity = strength; l.color = color; l.shadows = LightShadows.None;
            l.renderMode = strength > 1 ? LightRenderMode.Auto : LightRenderMode.ForceVertex;       // only the main light costs an extra pass
        }

        void Goal(Transform root, Model m, Model neon, int team, float hw, float gd, float gb, float gt, Material front)
        {
            float s = team == 0 ? -1 : 1, back = s * (hw + gd), X = s * (hw + gd + 1f); Color c = Visuals.TeamColor[team];
            var wall = Art.Lit(Color.Lerp(c, Color.black, 0.62f), 0.4f); var net = Art.Blend(Art.Net);
            float x0 = Mathf.Min(s * hw, back), x1 = Mathf.Max(s * hw, back), nets = 3f;
            m.Quad(wall, new Vector3(x0, gb, -D), new Vector3(x1, gb, -D), new Vector3(x1, gb, D), new Vector3(x0, gb, D), Vector3.up);
            m.Quad(wall, new Vector3(x0, gt, -D), new Vector3(x1, gt, -D), new Vector3(x1, gt, D), new Vector3(x0, gt, D), Vector3.down);
            m.Quad(wall, new Vector3(back, gb, -D), new Vector3(back, gt, -D), new Vector3(back, gt, D), new Vector3(back, gb, D), new Vector3(-s, 0, 0));
            m.Front(wall, x0, gb, x1, gt, D);
            m.Front(net, x0, gb, x1, gt, D - 0.05f, 0, 0, (x1 - x0) * nets, (gt - gb) * nets, new Color(1, 1, 1, 0.55f));
            m.Quad(net, new Vector3(back - s * 0.05f, gb, -D), new Vector3(back - s * 0.05f, gb, D), new Vector3(back - s * 0.05f, gt, D), new Vector3(back - s * 0.05f, gt, -D), new Vector3(-s, 0, 0), 0, 0, 2 * D * nets, (gt - gb) * nets, new Color(1, 1, 1, 0.5f));
            m.Front(front, Mathf.Min(back, X), gb, Mathf.Max(back, X), gt, -D);

            // Frame: post, floor, back wall, roof, post
            var frame = new[] { new Vector2(s * hw, gb), new Vector2(back, gb), new Vector2(back, gt), new Vector2(s * hw, gt) };
            _goalLight[team] = Art.Keep(new Material(Art.Flat(Color.white))); _goalLight[team].color = Color.Lerp(c, Color.white, 0.25f);
            neon.Band(_goalLight[team], frame, -D - 0.04f, 0.09f, 0.09f, Color.white);
            neon.Band(Art.Add(Art.Soft), frame, -D - 0.05f, 0.65f, 0.65f, Visuals.A(c, 0.6f));
            foreach (float y in new[] { gb, gt }) m.Box(_goalLight[team], new Vector3(s * hw, y, 0), new Vector3(0.2f, 0.2f, 2 * D + 0.1f));

            // Force field in the mouth: only the ball passes. Seen from the side it is a shimmering line.
            var field = new Model();
            field.Quad(Art.Add(Art.Grid), new Vector3(s * hw, gb, -D), new Vector3(s * hw, gb, D), new Vector3(s * hw, gt, D), new Vector3(s * hw, gt, -D), new Vector3(-s, 0, 0), 0, 0, 0.6f, 1, Visuals.A(c, 0.8f));
            field.Quad(Art.Add(Art.Grid), new Vector3(s * hw, gb, -D), new Vector3(s * hw, gb, D), new Vector3(s * hw, gt, D), new Vector3(s * hw, gt, -D), new Vector3(s, 0, 0), 0, 0, 0.6f, 1, Visuals.A(c, 0.8f));
            field.Front(Art.Add(Art.White), x0, gb, x1, gt, D - 0.1f, 0, 0, 1, 1, Visuals.A(c, 0.35f), Visuals.A(c, 0.12f));
            _goalGlow[team] = field.Build(root, "Torfeld").GetComponent<Renderer>();
        }

        void Stands(Transform root, float hw, float h, float gd)
        {
            var m = new Model(); var step = Art.Lit(new Color(0.12f, 0.13f, 0.2f), 0.1f); var random = new System.Random(5);
            float wide = hw + gd + 12, z = D + 3.2f; const int rows = 10;
           
            m.Quad(Art.Lit(new Color(0.1f, 0.25f, 0.14f), 0.05f), new Vector3(-wide, -0.05f, D), new Vector3(wide, -0.05f, D), new Vector3(wide, -0.05f, z), new Vector3(-wide, -0.05f, z), Vector3.up);
            for (int row = 0; row < rows; row++)
            {
                float y = 0.9f + row * 0.85f, at = z + row * 1.3f;
                m.Front(step, -wide, y - 1.6f, wide, y, at); m.Quad(step, new Vector3(-wide, y, at), new Vector3(wide, y, at), new Vector3(wide, y, at + 1.3f), new Vector3(-wide, y, at + 1.3f), Vector3.up);
                _crowd.Row(at + 0.35f);
                for (float x = -wide + 0.5f * (row % 2); x < wide; x += 0.92f)
                {
                    if (random.NextDouble() < 0.08) continue;                       // a few empty seats
                    int team = random.NextDouble() < 0.8 ? (x < 0 ? 0 : 1) : random.Next(2), who = team * 4 + random.Next(4);
                    float px = x + (float)random.NextDouble() * 0.25f, size = 1.15f + (float)random.NextDouble() * 0.2f;
                    _crowd.Add(who, random.Next(4), px, y - 0.1f, size, at + 0.35f);
                }
            }
            _crowd.Build(root);

            // Advertising boards in front of the stands
            var dark = Art.Flat(new Color(0.02f, 0.025f, 0.05f));
            for (int i = -4; i <= 4; i++)
            {
                float x = i * 8f; if (Mathf.Abs(x) > wide - 4) continue; Color c = i == 0 ? Color.white : Visuals.TeamColor[i < 0 ? 0 : 1];
                m.Front(dark, x - 3.85f, 0, x + 3.85f, 1.25f, z - 0.3f);
                m.Front(Art.Flat(c * 0.8f), x - 3.85f, 1.2f, x + 3.85f, 1.3f, z - 0.31f);
                new HudText(root, "Bande", new Vector3(x, 0.62f, z - 0.35f), 8).Set(i % 2 == 0 ? "AUTOBALL" : "PUMMEL PARTY", c * 0.85f);
            }

            // Floodlights
            var pole = Art.Lit(new Color(0.2f, 0.22f, 0.3f), 0.3f); var lamp = Art.Flat(new Color(1f, 0.98f, 0.9f)); var glow = Art.Add(Art.Soft); var spot = Art.Add(Art.Atlas);
            foreach (float x in new[] { -hw - 3, -hw * 0.36f, hw * 0.36f, hw + 3 })
            {
                float back = z + rows * 1.3f + 1, y = h + 3.2f;
                m.Box(pole, new Vector3(x, y / 2, back), new Vector3(0.35f, y, 0.35f)); m.Box(pole, new Vector3(x, y, back - 0.1f), new Vector3(3.4f, 1.7f, 0.3f));
                for (int i = 0; i < 8; i++) m.Box(lamp, new Vector3(x - 1.2f + i % 4 * 0.8f, y - 0.4f + i / 4 * 0.8f, back - 0.3f), new Vector3(0.6f, 0.6f, 0.1f));
                m.Front(spot, x - 5, y - 5, x + 5, y + 5, back - 1, 0.004f, 0.008f, 0.246f, 0.49f, new Color(1f, 0.95f, 0.8f, 0.55f));
                float aim = -x * 0.35f; var beam = new Color(0.9f, 0.95f, 1f, 0.05f);
                m.Quad(glow, new Vector3(x, y - 1.2f, back - 2), new Vector3(x + aim - 1, -2, D + 1.5f), new Vector3(x + aim + 6, -2, D + 1.5f), new Vector3(x, y + 1.2f, back - 2), Vector3.back, 0, 0, 1, 1, beam);
            }
            m.Build(root, "Tribüne");
        }

        public void Goal(int side) { _crowd.Cheer(); _goalFlash = 1; _goalSide = side; }

        /// <param name="near">0..1 per goal: how close the ball is</param>
        public void Update(float dt, float nearLeft, float nearRight)
        {
            _crowd.Update(dt); _goalFlash = Mathf.Max(0, _goalFlash - dt / 1.6f);
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                float near = i == 0 ? nearLeft : nearRight, flash = i == _goalSide ? _goalFlash * (0.5f + 0.5f * Mathf.Sin(t * 26)) : 0;
                _goalLight[i].color = Color.Lerp(Visuals.TeamColor[i], Color.white, 0.25f + 0.35f * near * (0.5f + 0.5f * Mathf.Sin(t * 12)) + 0.7f * flash);
                _goalGlow[i].transform.localScale = new Vector3(1, 1, 1 + 0.001f * Mathf.Sin(t));
            }
        }
    }

    /// <summary>A dark spot on the floor below something that flies.</summary>
    sealed class Shadow
    {
        readonly Transform _t; readonly Material _m;
        public Shadow(Transform root, Color c, Tile tile)
        {
            var m = new Model(); float u = (int)tile % 4 / 4f, v = (int)tile / 4 / 2f;
            _m = Art.Keep(new Material(tile == Tile.Glow ? Art.Blend(Art.Atlas) : Art.Add(Art.Atlas)));
            m.Quad(_m, new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f), Vector3.up, u + 0.004f, v + 0.004f, u + 0.246f, v + 0.496f, c);
            _t = m.Build(root, "Schatten");
        }
        public void Set(bool on, float x, float width, float depth, float y = 0.015f) { if (_t.gameObject.activeSelf != on) _t.gameObject.SetActive(on); _t.localPosition = new Vector3(x, y, 0); _t.localScale = new Vector3(width, 1, depth); }
        public void Destroy() { if (_t != null) Object.Destroy(_t.gameObject); }
    }

    sealed class BallView
    {
        readonly Transform _t, _halo, _edge; readonly TrailRenderer _trail; readonly Material _haloLook; readonly Shadow _shadow, _mark, _above; readonly Params _p;
        readonly Renderer _skin; readonly GameObject _pale; readonly Material _paleLook;
        readonly Material _seams, _rimLook;                       // hoops only: the seams glow in the colour of the team that touched the ball last
        static readonly Color Calm = new Color(0.55f, 0.8f, 1f);
        Color _shot, _shot2, _own = Calm, _ownWant = Calm; float _shine, _white;

        public BallView(Transform root, Params p)
        {
            _p = p; float r = p[P.BallRadius];
            var m = new Model(); m.Sphere(p.Hoops ? Art.Lit(Color.white, 0.45f, 0, Art.Leather) : Art.Lit(Color.white, 0.55f, 0, Art.BallSkin), r, 40, 24);
            _t = m.Build(root, "Ball"); _skin = _t.GetComponent<Renderer>();
            // While it sinks through the net the ball is white and lets the light through
            var w = new Model(); _paleLook = Art.Keep(new Material(Art.Blend(Art.White))); w.Sphere(_paleLook, r * 1.01f, 40, 24);
            _pale = w.Build(_t, "Weiss").gameObject; _pale.SetActive(false);
            if (p.Hoops)
            {
                _seams = Art.Keep(new Material(Art.Blend(Art.Seams)));
                var s = new Model(); s.Sphere(_seams, r * 1.012f, 40, 24); s.Build(_t, "Naehte").GetComponent<Renderer>().sortingOrder = 1;
                // A shining edge, so that the dark ball stands out from the dark stands
                var e = new Model(); _rimLook = Art.Keep(new Material(Art.Add(Art.Atlas))); float half = r * 1.04f / 0.82f;
                e.Front(_rimLook, -half, -half, half, half, 0, 0.254f, 0.008f, 0.496f, 0.492f); _edge = e.Build(root, "Rand");
                _above = new Shadow(root, MarkGreen, Tile.Ring); Touched(-1); _own = _ownWant;
            }
            var g = new Model(); _haloLook = Art.Keep(new Material(Art.Add(Art.Atlas)));
            g.Front(_haloLook, -r * 2.4f, -r * 2.4f, r * 2.4f, r * 2.4f, 0, 0.004f, 0.008f, 0.246f, 0.49f); _halo = g.Build(root, "Schein");
            _trail = MakeTrail(_t, r * 1.5f, 0.4f);
            _shadow = new Shadow(root, new Color(0, 0, 0, 0.75f), Tile.Glow); _mark = new Shadow(root, p.Hoops ? MarkGreen : new Color(0.7f, 0.9f, 1f, 0.55f), Tile.Ring);
        }

        static readonly Color MarkGreen = new Color(0.25f, 1f, 0.45f, 0.8f);

        /// <param name="team">-1 = nobody yet</param>
        public void Touched(int team) { _ownWant = _seams == null ? Calm : team < 0 ? Color.white : Color.Lerp(Visuals.TeamColor[team], Color.white, 0.3f); }

        public static TrailRenderer MakeTrail(Transform on, float width, float time)
        {
            var t = on.gameObject.AddComponent<TrailRenderer>();
            t.sharedMaterial = Art.Add(Art.Soft); t.time = time; t.minVertexDistance = 0.12f; t.alignment = LineAlignment.TransformZ;
            t.widthMultiplier = width; t.widthCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)); t.numCapVertices = 0; t.numCornerVertices = 2;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.receiveShadows = false; t.alignment = LineAlignment.View;
            return t;
        }

        static void Colour(TrailRenderer t, Color a, Color b, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) }, new[] { new GradientAlphaKey(alpha, 0), new GradientAlphaKey(0, 1) });
            t.colorGradient = g;
        }
        public static void SetTrail(TrailRenderer t, Color a, Color b, float alpha) => Colour(t, a, b, alpha);

        /// The red shot of the original shines blue and pink, the others in the colour of their name.
        public void Shine(Shot s) { _shot = Visuals.ShotColor(s); _shot2 = s == Shot.Red ? new Color(0.15f, 0.55f, 1f) : _shot; _shine = 0.6f; }
        public void Clear() { _trail.Clear(); _shine = 0; _white = 0; Touched(-1); }

        public void Update(bool visible, bool sinking, Vec pos, Vec vel, float dt)
        {
            _white = sinking ? Mathf.Min(1, _white + dt / 0.08f) : 0;
            _skin.enabled = _white < 1; _pale.SetActive(_white > 0); _paleLook.color = new Color(1, 1, 1, 0.6f * _white);      // front and back together 84 %
            bool fresh = visible && !_t.gameObject.activeSelf;
            _t.gameObject.SetActive(visible); _halo.gameObject.SetActive(visible);
            float r = _p[P.BallRadius], speed = vel.Length, fast = Mathf.InverseLerp(5f, 20f, speed), shine = Mathf.Clamp01(_shine * 3);
            _shine -= dt;
            _t.localPosition = Visuals.V(pos); _halo.localPosition = Visuals.V(pos, 0.3f);
            if (fresh) _trail.Clear();
            if (visible) _t.Rotate(new Vector3(vel.Y * 6 * dt, 25f * dt, -vel.X / r * Mathf.Rad2Deg * dt), Space.World);
            _own = Color.Lerp(_own, _ownWant, 1 - Mathf.Exp(-dt * 14)); if (_seams != null) _seams.color = Color.Lerp(_own, Color.white, _white);
            Color a = Color.Lerp(_own, _shot, shine), b = Color.Lerp(_own, _shot2, shine);
            Colour(_trail, a, b, Mathf.Max(0.55f * fast, shine)); _trail.time = 0.18f + 0.25f * fast + 0.2f * shine;
            Art.Tint(_haloLook, Visuals.A(a, (_seams != null ? 0.3f : 0.12f) + 0.16f * fast + 0.6f * shine));
            if (_edge != null) { _edge.gameObject.SetActive(visible); _edge.localPosition = Visuals.V(pos, 0.25f); Art.Tint(_rimLook, Visuals.A(Color.Lerp(_own, Color.white, 0.25f), 0.9f)); }
            _halo.localScale = Vector3.one * (1 + 0.5f * shine);
            float height = Mathf.Clamp01((pos.Y - r) / 9f);
            _shadow.Set(visible, pos.X, r * Mathf.Lerp(3f, 1.4f, height), Mathf.Lerp(2f, 1f, height)); _mark.Set(visible && pos.Y > r * 1.6f, pos.X, r * 2.4f, 1.5f);
            float room = _p[P.ArenaHeight] - pos.Y; _above?.Set(visible && room < 4.5f && room > r * 1.2f, pos.X, r * 2.4f, 1.5f, _p[P.ArenaHeight] - 0.05f);
        }
    }

    /// <summary>The car in the picture. Its model points along +x, the wheels are below.</summary>
    sealed class CarView
    {
        public readonly Transform Root;
        readonly Transform _body; readonly Transform[] _wheels = new Transform[4]; readonly TrailRenderer _trail; readonly Shadow _shadow; readonly HudText _name; readonly Transform _marker;
        readonly Color _team; readonly float _length, _radius;
        float _spring, _springSpeed, _flameDue, _dustDue, _blink;
        Quaternion _look = Quaternion.identity; Vector3 _last;
        readonly Material _paint; readonly Color _paintColor;

        public CarView(Transform root, Params p, int team, Color player, string name, bool own)
        {
            _team = Visuals.TeamColor[team]; _length = p[P.CarLength]; _radius = p[P.CarHeight] / 2;
            Root = Visuals.Group(root, "Auto"); var car = Visuals.Group(Root, "Modell"); car.localScale = new Vector3(_length, p[P.CarHeight] / 0.45f, _length);
            Color dark = new Color(0.07f, 0.075f, 0.09f);
            _paintColor = _team; _paint = Art.Keep(new Material(Art.Lit(_team, 0.72f, 0.15f)));
            Material glass = Art.Lit(new Color(0.05f, 0.08f, 0.13f), 0.95f, 0.3f), trim = Art.Lit(dark, 0.35f), accent = Art.Lit(player, 0.6f), metal = Art.Lit(new Color(0.75f, 0.78f, 0.85f), 0.8f, 0.7f);
            var white = Art.Flat(new Color(1f, 0.98f, 0.85f)); var red = Art.Flat(new Color(1f, 0.12f, 0.08f));

            var m = new Model();
            m.Extrude(_paint, new[] { new Vector2(-0.47f, -0.12f), new Vector2(0.44f, -0.13f), new Vector2(0.5f, -0.08f), new Vector2(0.49f, -0.02f), new Vector2(0.4f, 0.035f), new Vector2(0.17f, 0.085f), new Vector2(-0.3f, 0.1f), new Vector2(-0.47f, 0.085f), new Vector2(-0.5f, 0.02f) }, 0, 0.5f, 0.035f);
            m.Extrude(glass, new[] { new Vector2(-0.33f, 0.08f), new Vector2(0.21f, 0.07f), new Vector2(0.03f, 0.2f), new Vector2(-0.2f, 0.205f) }, 0, 0.4f, 0.045f);
            m.Extrude(accent, new[] { new Vector2(-0.215f, 0.198f), new Vector2(0.045f, 0.193f), new Vector2(0.02f, 0.222f), new Vector2(-0.19f, 0.226f) }, 0, 0.36f, 0.02f);
            m.Box(trim, new Vector3(0, -0.125f, 0), new Vector3(0.98f, 0.05f, 0.53f));                         // sill
            m.Box(trim, new Vector3(0.47f, -0.13f, 0), new Vector3(0.1f, 0.03f, 0.54f));                       // front lip
            foreach (float x in new[] { -0.295f, 0.3f }) foreach (float z in new[] { -0.225f, 0.225f })
                m.Disc(trim, new Vector3(x, -0.085f, z), 0.15f, 0.08f, 18, 0.015f);                           // wheel arches
            foreach (float z in new[] { -0.252f, 0.252f })
            {
                m.Extrude(accent, new[] { new Vector2(-0.12f, -0.075f), new Vector2(0.13f, -0.085f), new Vector2(0.17f, -0.02f), new Vector2(-0.16f, 0.005f) }, z, 0.012f, 0.002f);   // stripe on the door
                m.Box(white, new Vector3(0.455f, -0.012f, z * 0.72f), new Vector3(0.075f, 0.035f, 0.1f), -28);
                m.Box(red, new Vector3(-0.49f, 0.045f, z * 0.68f), new Vector3(0.03f, 0.04f, 0.14f));
                m.Box(trim, new Vector3(-0.41f, 0.14f, z * 0.66f), new Vector3(0.035f, 0.11f, 0.025f), 14);
            }
            m.Extrude(accent, new[] { new Vector2(-0.51f, 0.195f), new Vector2(-0.345f, 0.18f), new Vector2(-0.35f, 0.2f), new Vector2(-0.5f, 0.222f) }, 0, 0.52f, 0.006f);              // spoiler
            m.Box(metal, new Vector3(-0.51f, -0.055f, 0), new Vector3(0.07f, 0.09f, 0.17f)); m.Box(trim, new Vector3(-0.547f, -0.055f, 0), new Vector3(0.01f, 0.065f, 0.14f));           // nozzle
            _body = m.Build(car, "Karosserie");

            for (int i = 0; i < 4; i++)
            {
                float side = i % 2 == 0 ? -1 : 1; var w = new Model();
                w.Disc(Art.Lit(new Color(0.035f, 0.035f, 0.04f), 0.15f), Vector3.zero, 0.118f, 0.11f, 20, 0.02f); w.Disc(metal, new Vector3(0, 0, side * 0.05f), 0.072f, 0.02f, 14, 0.006f);
                for (int k = 0; k < 5; k++) { float a = k * Mathf.PI * 0.4f; w.Box(trim, new Vector3(Mathf.Cos(a) * 0.042f, Mathf.Sin(a) * 0.042f, side * 0.061f), new Vector3(0.05f, 0.017f, 0.006f), a * Mathf.Rad2Deg); }
                _wheels[i] = w.Build(car, "Rad", new Vector3(i < 2 ? 0.3f : -0.295f, -0.107f, side * 0.235f));
            }
            var t = Visuals.Group(Root, "Spur"); t.localPosition = new Vector3(-0.45f * _length, 0, 0); _trail = BallView.MakeTrail(t, 0.32f, 0.3f); BallView.SetTrail(_trail, _team, _team, 0.7f); _trail.emitting = false;
            _shadow = new Shadow(root, new Color(0, 0, 0, 0.8f), Tile.Glow);

            _marker = Visuals.Group(root, "Name");
            if (own)
            {
                var a = new Model(); a.Front(Art.Blend(Art.Atlas), -0.17f, 0.17f, 0.17f, -0.17f, 0, 0.754f, 0.504f, 0.996f, 0.996f, Color.Lerp(player, Color.white, 0.3f)); a.Build(_marker, "Pfeil");
            }
            else { _name = new HudText(_marker, "Name", Vector3.zero, 2.4f); _name.Set("<noparse>" + name + "</noparse>", Visuals.A(Color.Lerp(_team, Color.white, 0.55f), 0.8f)); }
        }

        public void Destroy() { Object.Destroy(Root.gameObject); Object.Destroy(_marker.gameObject); _shadow.Destroy(); }
        public void Land(float speed) { _springSpeed -= Mathf.Min(speed, 12) * 0.16f; }
        public void Flash() { _blink = 0.3f; }
        public void Jumped() { _springSpeed += 0.7f; _trail.Clear(); }
        public void ClearTrail() { _trail.Clear(); _look = Quaternion.identity; }

        public struct Look { public Vec Pos, Vel; public float Angle, Roll, Flip, FlipSpin; public bool Grounded, Boosting, Visible; }

        public void Update(Look q, Fx fx, float maxSpeed, float dt)
        {
            if (Root.gameObject.activeSelf != q.Visible) { Root.gameObject.SetActive(q.Visible); _marker.gameObject.SetActive(q.Visible); }
            _shadow.Set(q.Visible, q.Pos.X, _length * 1.5f * Mathf.Lerp(1f, 0.6f, q.Pos.Y / 9f), 1.1f);
            if (!q.Visible) return;
            float done = 1 - q.Flip, flip = q.Flip > 0 ? q.FlipSpin * 360f * (1 - (1 - done) * (1 - done)) : 0;
            var want = Quaternion.Euler(0, 0, q.Angle * Mathf.Rad2Deg + flip) * Quaternion.AngleAxis(q.Roll * Mathf.Rad2Deg, Vector3.right);
            _look = Quaternion.RotateTowards(_look, want, 1700 * dt);
            Vector3 pos = Visuals.V(q.Pos); if ((pos - _last).sqrMagnitude > 9) _trail.Clear(); _last = pos;
            Root.localPosition = pos; Root.localRotation = _look;
            Vec nose = Vec.FromAngle(q.Angle); float along = Vec.Dot(q.Vel, nose), speed = q.Vel.Length;

            _springSpeed += (-_spring * 420f - _springSpeed * 16f) * Mathf.Min(dt, 0.03f); _spring = Mathf.Clamp(_spring + _springSpeed * Mathf.Min(dt, 0.03f), -0.055f, 0.05f);
            _body.localPosition = new Vector3(0, _spring, 0); _body.localRotation = Quaternion.Euler(0, 0, q.Grounded ? Mathf.Clamp(_spring * 60, -3, 3) : 0);
            foreach (var w in _wheels) w.Rotate(0, 0, -(q.Grounded ? along : Mathf.Max(6f, Mathf.Abs(along))) / 0.118f / _length * Mathf.Rad2Deg * dt, Space.Self);
            _blink -= dt; _paint.color = Color.Lerp(_paintColor, Color.white, Mathf.Clamp01(_blink * 4));

            Vector3 tail = pos + _look * new Vector3(-0.56f * _length, -0.05f * _length, 0); Vector3 back = _look * Vector3.left;
            if (q.Boosting) { fx.Flame(tail, back, new Vector2(q.Vel.X, q.Vel.Y), _team, _length, ref _flameDue); fx.Glow(tail, Visuals.A(Color.Lerp(_team, new Color(1, 0.7f, 0.3f), 0.5f), 0.3f), 0.9f * _length, 0.04f); }
            bool quick = q.Boosting || speed > maxSpeed * 0.8f; if (_trail.emitting != quick) _trail.emitting = quick;
            if (q.Grounded && Mathf.Abs(along) > 2)
            {
                _dustDue += dt * (q.Boosting ? 22 : 7);
                if (_dustDue > 1) { _dustDue = 0; Vec up = nose.Left * (Mathf.Cos(q.Roll) < 0 ? -1 : 1); fx.Smoke(Visuals.V(q.Pos - nose * (0.32f * _length * Mathf.Sign(along)) - up * _radius, -0.3f), new Color(0.8f, 0.85f, 0.8f, 0.2f), 1, 0.3f, 0.3f * _length, new Vector2(up.X, up.Y) * 0.5f); }
            }
            _marker.localPosition = pos + new Vector3(0, _length * 0.72f + (_name == null ? 0.42f + 0.05f * Mathf.Sin(Time.time * 5) : 0), -0.8f);
        }
    }
}
