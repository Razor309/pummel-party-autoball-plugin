using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>Materials and textures. Everything is computed when the round starts, no files are loaded.</summary>
    static class Art
    {
        static readonly List<Object> Owned = new List<Object>();
        static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        static Shader _lit, _flat, _add, _blend;

        /// <summary>Meshes and materials do not disappear together with their objects.</summary>
        public static T Keep<T>(T o) where T : Object { Owned.Add(o); return o; }
        public static void Release()
        {
            foreach (var o in Owned) if (o != null) Object.Destroy(o);
            Owned.Clear(); Cache.Clear();
        }

        static Shader Find(params string[] names)
        {
            foreach (string n in names)
            {
                var s = Shader.Find(n);
                if (s != null && s.isSupported) { Plugin.Log.LogInfo("Shader: " + n); return s; }
            }
            Plugin.Log.LogWarning("Kein Shader gefunden: " + string.Join(", ", names));
            return Shader.Find("Sprites/Default");
        }

        static Material New(Shader s, string key)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            return Cache[key] = Keep(new Material(s));
        }

        /// Reacts to light.
        public static Material Lit(Color c, float smooth = 0.25f, float metal = 0f, Texture tex = null)
        {
            if (_lit == null) _lit = Find("Standard", "Legacy Shaders/Diffuse", "Mobile/Diffuse");
            var m = New(_lit, $"lit{c}{smooth}{metal}{(tex == null ? 0 : tex.GetInstanceID())}");
            m.color = c; m.mainTexture = tex;
            if (m.HasProperty("_Glossiness")) { m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", metal); }
            return m;
        }

        /// Shines on its own, always the same colour.
        public static Material Flat(Color c)
        {
            if (_flat == null) _flat = Find("Unlit/Color", "Sprites/Default");
            var m = New(_flat, "flat" + c); m.color = c; return m;
        }

        /// Brightens what is behind it. Uses the vertex colours.
        public static Material Add(Texture tex)
        {
            if (_add == null) _add = Find("Legacy Shaders/Particles/Additive", "Mobile/Particles/Additive", "Particles/Standard Unlit", "Sprites/Default");
            var m = New(_add, "add" + tex.GetInstanceID()); m.mainTexture = tex; Tint(m, Color.white); return m;
        }

        /// The additive shaders are not loaded in a mod scene. The sprite shader draws colour * alpha over background * (1 - alpha):
        /// with the colour raised and the alpha lowered by the same factor hardly anything of the background is taken away, which is additive.
        public static void Tint(Material m, Color c)
        {
            const float K = 16;
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(c.r / 2, c.g / 2, c.b / 2, c.a / 2));
            else m.color = new Color(c.r * K, c.g * K, c.b * K, c.a / K);
        }


        /// Covers what is behind it according to its alpha. Uses the vertex colours.
        public static Material Blend(Texture tex)
        {
            if (_blend == null) _blend = Find("Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "Mobile/Particles/Alpha Blended");
            var m = New(_blend, "blend" + tex.GetInstanceID()); m.mainTexture = tex; return m;
        }

        // ------------------------------------------------------------ textures

        delegate Color Pixel(float u, float v);

        static Texture2D Paint(string name, int w, int h, Pixel f, bool repeat, bool mip = true)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mip) { name = "Autoball " + name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(mip, true);
            return t;
        }

        static Texture2D _white, _atlas, _ball, _turf, _grid, _net, _fans, _soft, _panel, _wood, _seams, _leather, _patch;
        public static Texture2D White => _white != null ? _white : _white = Paint("weiss", 4, 4, (u, v) => Color.white, true, false);

        /// Bright in the middle (v = 0.5), fades out to both edges.
        public static Texture2D Soft => _soft != null ? _soft : _soft = Paint("weich", 4, 64, (u, v) => { float d = 1 - Mathf.Abs(v - 0.5f) * 2; return new Color(1, 1, 1, d * d); }, false);

        public static Texture2D Turf => _turf != null ? _turf : _turf = Paint("rasen", 256, 128, (u, v) =>
        {
            float stripe = u < 0.5f ? 0.92f : 1.08f, noise = 0.9f + 0.2f * Mathf.PerlinNoise(u * 90, v * 60) + 0.12f * (Mathf.PerlinNoise(u * 400, v * 260) - 0.5f);
            var c = new Color(0.16f, 0.47f, 0.2f) * stripe * noise;
            if (Mathf.Abs(v - 0.5f) > 0.45f) c = Color.Lerp(c, Color.white, 0.75f);        // white line along the edges
            c.a = 1; return c;
        }, true);

        /// Fine hexagons for the glass at the back.
        public static Texture2D Grid => _grid != null ? _grid : _grid = Paint("waben", 256, 256, (u, v) =>
        {
            const float k = 1.7320508f;
            float x = u * 7, y = v * 4 * k;                                                // whole numbers, so it repeats without a seam
            float HexDist(float px, float py) { px = Mathf.Abs(px); py = Mathf.Abs(py); return Mathf.Max(px * 0.5f + py * k * 0.5f, px); }
            float ax = Mathf.Repeat(x, 1) - 0.5f, ay = Mathf.Repeat(y, k) - k / 2, bx = Mathf.Repeat(x - 0.5f, 1) - 0.5f, by = Mathf.Repeat(y - k / 2, k) - k / 2;
            float d = ax * ax + ay * ay < bx * bx + by * by ? HexDist(ax, ay) : HexDist(bx, by);
            return new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (d - 0.455f) / 0.04f));
        }, true);

        public static Texture2D Net => _net != null ? _net : _net = Paint("netz", 64, 64, (u, v) =>
        {
            float d = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
            return new Color(1, 1, 1, Mathf.Clamp01(1.4f - d * 18));
        }, true);

        /// Parquet: eight rows of boards, every board a little different.
        public static Texture2D Wood => _wood != null ? _wood : _wood = Paint("parkett", 512, 256, (u, v) =>
        {
            int row = (int)(v * 8); float across = Mathf.Repeat(v * 8, 1), along = Mathf.Repeat(u * 2 + row * 0.37f, 2); int board = (int)along + 2 * row;
            float shade = 0.92f + 0.16f * Mathf.Repeat(board * 0.618f, 1) + 0.1f * (Mathf.PerlinNoise(u * 24 + board * 7, across * 5 + board * 3) - 0.5f), end = Mathf.Repeat(along, 1);
            if (across < 0.05f || end < 0.004f) shade *= 0.72f;
            return new Color(shade, shade * 0.99f, shade * 0.97f);
        }, true);

        /// The dark skin of the ball in the hoops mode.
        public static Texture2D Leather => _leather != null ? _leather : _leather = Paint("leder", 256, 128, (u, v) =>
        {
            float b = 0.85f + 0.3f * Mathf.PerlinNoise(u * 120, v * 60);
            return new Color(0.24f, 0.235f, 0.24f) * b + new Color(0, 0, 0, 1);
        }, true);

        /// Its seams: two circles around the middle and a curve on each side. Drawn on their own, because they glow in the colour of a team.
        public static Texture2D Seams => _seams != null ? _seams : _seams = Paint("naehte", 1024, 512, (u, v) =>
        {
            Vector3 d = OnSphere(u, v);
            float side = Mathf.Abs(Vector3.Dot(d, new Vector3(Mathf.Abs(d.x) > 0 ? Mathf.Sign(d.x) : 1, 0, 0)) - 0.62f - 0.28f * d.y * d.y);
            float seam = Mathf.Min(Mathf.Min(Mathf.Abs(d.y), Mathf.Abs(d.z)), side);
            return new Color(1, 1, 1, Mathf.Clamp01((0.046f - seam) / 0.014f));
        }, true);

        /// Even in the middle, soft at all four edges.
        public static Texture2D Patch => _patch != null ? _patch : _patch = Paint("fleck", 128, 64, (u, v) =>
            new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (0.5f - Mathf.Abs(u - 0.5f)) * 5) * Mathf.SmoothStep(0, 1, (0.5f - Mathf.Abs(v - 0.5f)) * 3)), false);

        /// Dark plates with joints.
        public static Texture2D Panel => _panel != null ? _panel : _panel = Paint("platten", 128, 128, (u, v) =>
        {
            float d = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v)), b = d < 0.02f ? 0.45f : d < 0.05f ? 1.25f : 0.95f + 0.08f * Mathf.PerlinNoise(u * 20, v * 20);
            return new Color(b, b, b) * 0.8f + new Color(0, 0, 0, 1);
        }, true);

        /// <summary>Pictures for the small effects, 4 x 2 fields: see Tile.</summary>
        public static Texture2D Atlas => _atlas != null ? _atlas : _atlas = Paint("effekte", 512, 256, (u, v) =>
        {
            int tile = (int)(u * 4) + 4 * (int)(v * 2);
            float x = Mathf.Repeat(u * 4, 1) * 2 - 1, y = Mathf.Repeat(v * 2, 1) * 2 - 1, r = Mathf.Sqrt(x * x + y * y), a = 0;
            float edge = Mathf.Clamp01((1 - r) * 8);
            switch ((Tile)tile)
            {
                case Tile.Glow: a = Mathf.Pow(Mathf.Clamp01(1 - r), 2.2f); break;
                case Tile.Ring: a = Mathf.Clamp01(1 - Mathf.Abs(r - 0.82f) * (r < 0.82f ? 4 : 9)); a *= a; break;
                case Tile.Spark: a = Mathf.Clamp01(1 - Mathf.Abs(y) * 2.2f / Mathf.Max(0.05f, 1 - x * x)) * (1 - x * x); break;
                case Tile.Smoke: a = Mathf.Clamp01((0.95f - r) * 1.6f) * (0.45f + 0.75f * Mathf.PerlinNoise(x * 2.4f + 7, y * 2.4f + 3)); break;
                case Tile.Paper: a = Mathf.Abs(x) < 0.8f && Mathf.Abs(y) < 0.55f ? 1 : 0; break;
                case Tile.Flare: a = Mathf.Clamp01(0.045f / (Mathf.Abs(x) + 0.02f) * (1 - Mathf.Abs(y)) * 0.5f + 0.045f / (Mathf.Abs(y) + 0.02f) * (1 - Mathf.Abs(x)) * 0.5f) * edge + Mathf.Pow(Mathf.Clamp01(1 - r), 3); break;
                case Tile.Disc: a = edge; break;
                case Tile.Arrow: a = y > -0.6f && y < 0.7f && Mathf.Abs(x) < (0.7f - y) * 0.62f && Mathf.Abs(x) > (0.05f - y) * 0.62f ? 1 : 0; break;
            }
            return new Color(1, 1, 1, Mathf.Clamp01(a));
        }, false);

        /// Ball: twelve dark plates and twenty light ones, with a bright joint between them.
        public static Texture2D BallSkin => _ball != null ? _ball : _ball = PaintBall();

        static Texture2D PaintBall()
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var dark = new List<Vector3>();
            for (int i = 0; i < 4; i++) { float a = i < 2 ? 1 : -1, b = i % 2 == 0 ? g : -g; dark.Add(new Vector3(0, a, b).normalized); dark.Add(new Vector3(a, b, 0).normalized); dark.Add(new Vector3(b, 0, a).normalized); }
            var light = new List<Vector3>();
            for (int i = 0; i < 12; i++) for (int j = i + 1; j < 12; j++) for (int k = j + 1; k < 12; k++)
                if (Vector3.Dot(dark[i], dark[j]) > 0.4f && Vector3.Dot(dark[j], dark[k]) > 0.4f && Vector3.Dot(dark[i], dark[k]) > 0.4f) light.Add((dark[i] + dark[j] + dark[k]).normalized);
            return Paint("ball", 512, 256, (u, v) =>
            {
                Vector3 d = OnSphere(u, v);
                float best = -2, second = -2; bool isDark = false;
                foreach (var c in dark) { float x = Vector3.Dot(d, c) - 0.018f; if (x > best) { second = best; best = x; isDark = true; } else if (x > second) second = x; }
                foreach (var c in light) { float x = Vector3.Dot(d, c); if (x > best) { second = best; best = x; isDark = false; } else if (x > second) second = x; }
                float joint = best - second;
                if (joint < 0.012f) return new Color(0.35f, 0.9f, 1f);
                if (joint < 0.03f) return new Color(0.1f, 0.12f, 0.17f);
                return isDark ? new Color(0.17f, 0.19f, 0.27f) : new Color(0.93f, 0.94f, 0.98f);
            }, true);
        }

        public static Vector3 OnSphere(float u, float v)
        {
            float a = u * 2 * Mathf.PI, b = (v - 0.5f) * Mathf.PI;
            return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
        }

        /// <summary>Spectators: eight shirts side by side (four of each team), below sitting, above cheering.</summary>
        public static Texture2D Fans => _fans != null ? _fans : _fans = Paint("fans", 512, 256, (u, v) =>
        {
            int who = (int)(u * 8); bool cheer = v > 0.5f;
            float x = Mathf.Repeat(u * 8, 1) - 0.5f, y = Mathf.Repeat(v * 2, 1);
            var team = Visuals.TeamColor[who / 4];
            Color shirt = who % 4 == 3 ? new Color(0.75f, 0.76f, 0.8f) : Color.Lerp(team, who % 4 == 1 ? Color.white : Color.black, who % 4 == 0 ? 0.1f : 0.3f);
            Color skin = new[] { new Color(0.94f, 0.76f, 0.62f), new Color(0.62f, 0.43f, 0.31f), new Color(0.86f, 0.64f, 0.48f), new Color(0.42f, 0.28f, 0.2f) }[(who * 3 + who / 4) % 4];
            Color c = new Color(0, 0, 0, 0);
            float head = new Vector2(x, (y - 0.68f) * 0.95f).magnitude;
            if (y < 0.52f && Mathf.Abs(x) < 0.27f - Mathf.Max(0, y - 0.4f) * 0.7f) c = shirt;
            if (cheer && Mathf.Abs(Mathf.Abs(x) - 0.27f - (y - 0.45f) * 0.22f) < 0.055f && y > 0.38f && y < 0.95f) c = y > 0.84f ? skin : shirt;
            if (head < 0.15f) c = y > 0.72f ? Color.Lerp(skin, Color.black, 0.65f) : skin;
            c.r *= 0.5f; c.g *= 0.5f; c.b *= 0.55f;                                          // dim, so that cars and ball stand out
            return c;
        }, false, false);
    }

    enum Tile { Glow, Ring, Spark, Smoke, Paper, Flare, Disc, Arrow }

    /// <summary>Collects simple shapes and turns them into one object, one part per material.</summary>
    sealed class Model
    {
        sealed class Part { public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<Color> C = new List<Color>(); public readonly List<int> T = new List<int>(); }
        readonly Dictionary<Material, Part> _parts = new Dictionary<Material, Part>();
        readonly List<Material> _order = new List<Material>();
        public Color Tint = Color.white;         // only for materials that use vertex colours

        Part Of(Material m)
        {
            if (!_parts.TryGetValue(m, out var p)) { _parts[m] = p = new Part(); _order.Add(m); }
            return p;
        }

        static void Face(Part p, int a, int b, int c, Vector3 outside)
        {
            // Unity shows the side from which the corners run clockwise.
            if (Vector3.Dot(Vector3.Cross(p.V[b] - p.V[a], p.V[c] - p.V[a]), outside) < 0) { int x = b; b = c; c = x; }
            p.T.Add(a); p.T.Add(b); p.T.Add(c);
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outside, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1, Color? from = null, Color? to = null)
        {
            var p = Of(m); int i = p.V.Count; Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(n, outside) < 0) n = -n;
            p.V.Add(a); p.V.Add(b); p.V.Add(c); p.V.Add(d);
            for (int k = 0; k < 4; k++) p.N.Add(n);
            p.Uv.Add(new Vector2(u0, v0)); p.Uv.Add(new Vector2(u1, v0)); p.Uv.Add(new Vector2(u1, v1)); p.Uv.Add(new Vector2(u0, v1));
            Color f = from ?? Tint, t = to ?? f;
            p.C.Add(f); p.C.Add(f); p.C.Add(t); p.C.Add(t);
            Face(p, i, i + 1, i + 2, outside); Face(p, i, i + 2, i + 3, outside);
        }

        /// Flat rectangle towards the viewer.
        public void Front(Material m, float x0, float y0, float x1, float y1, float z, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1, Color? from = null, Color? to = null)
            => Quad(m, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.back, u0, v0, u1, v1, from, to);

        public void Box(Material m, Vector3 at, Vector3 size, float tilt = 0)
        {
            var q = Quaternion.Euler(0, 0, tilt); Vector3 h = size / 2;
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.back, Vector3.forward })
            {
                Vector3 s = Mathf.Abs(n.y) > 0 ? Vector3.right : Vector3.up, t = Vector3.Cross(n, s);
                Vector3 P(float i, float k) => at + q * Vector3.Scale(n + s * i + t * k, h);
                Quad(m, P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), q * n);
            }
        }

        /// <summary>Outline in the picture plane, given depth, with bevelled edges. The outline must be visible completely from its middle.</summary>
        public void Extrude(Material m, Vector2[] outline, float zMiddle, float width, float bevel)
        {
            int n = outline.Length; Vector2 mid = Vector2.zero; foreach (var o in outline) mid += o / n;
            float area = 0; for (int i = 0; i < n; i++) { var a = outline[i]; var b = outline[(i + 1) % n]; area += a.x * b.y - b.x * a.y; }
            var line = area < 0 ? outline.Reverse().ToArray() : outline;                  // now anticlockwise
            Vector2 Out(int i) { var e = line[(i + 1) % n] - line[i % n]; return new Vector2(e.y, -e.x).normalized; }
            var normal = new Vector2[n]; var inner = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = Out(i + n - 1), b = Out(i); normal[i] = (a + b).normalized;
                inner[i] = line[i] - normal[i] * bevel;
            }
            var p = Of(m); float h = width / 2;
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n; Vector2 f = Out(i);
                Vector2 ni = Vector2.Dot(normal[i], f) > 0.88f ? normal[i] : f, nk = Vector2.Dot(normal[k], f) > 0.88f ? normal[k] : f;   // soft bend or sharp edge
                void Strip(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float z0, float z1, float nz)
                {
                    int s = p.V.Count; Vector3 na = new Vector3(ni.x, ni.y, nz).normalized, nb = new Vector3(nk.x, nk.y, nz).normalized;
                    p.V.Add(new Vector3(a.x, a.y, z0)); p.V.Add(new Vector3(b.x, b.y, z0)); p.V.Add(new Vector3(c.x, c.y, z1)); p.V.Add(new Vector3(d.x, d.y, z1));
                    p.N.Add(na); p.N.Add(nb); p.N.Add(nb); p.N.Add(na);
                    for (int x = 0; x < 4; x++) { p.Uv.Add(Vector2.zero); p.C.Add(Tint); }
                    Face(p, s, s + 1, s + 2, na + nb); Face(p, s, s + 2, s + 3, na + nb);
                }
                Strip(line[i], line[k], line[k], line[i], zMiddle - h + bevel, zMiddle + h - bevel, 0);
                Strip(line[i], line[k], inner[k], inner[i], zMiddle - h + bevel, zMiddle - h, -1);
                Strip(line[i], line[k], inner[k], inner[i], zMiddle + h - bevel, zMiddle + h, 1);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                int s = p.V.Count; p.V.Add(new Vector3(mid.x, mid.y, zMiddle + side * h));
                foreach (var v in inner) p.V.Add(new Vector3(v.x, v.y, zMiddle + side * h));
                for (int i = 0; i <= n; i++) { p.N.Add(new Vector3(0, 0, side)); p.Uv.Add(Vector2.zero); p.C.Add(Tint); }
                for (int i = 0; i < n; i++) Face(p, s, s + 1 + i, s + 1 + (i + 1) % n, new Vector3(0, 0, side));
            }
        }

        public void Disc(Material m, Vector3 at, float radius, float width, int corners, float bevel = 0)
        {
            var o = new Vector2[corners];
            for (int i = 0; i < corners; i++) { float a = i * 2 * Mathf.PI / corners; o[i] = new Vector2(at.x + Mathf.Cos(a) * radius, at.y + Mathf.Sin(a) * radius); }
            Extrude(m, o, at.z, width, bevel);
        }

        /// Band along a line in the picture plane, faces the viewer. v runs across it.
        public void Band(Material m, IList<Vector2> line, float z, float inside, float outside, Color c, bool closed = false)
        {
            int n = line.Count, last = closed ? n : n - 1;
            Vector2 Side(int i)
            {
                Vector2 a = closed || i > 0 ? line[(i + n - 1) % n] : line[i], b = closed || i < n - 1 ? line[(i + 1) % n] : line[i];
                var d = (b - a).normalized; return new Vector2(-d.y, d.x);
            }
            for (int i = 0; i < last; i++)
            {
                int k = (i + 1) % n; Vector2 si = Side(i), sk = Side(k), a = line[i] - si * outside, b = line[k] - sk * outside, e = line[k] + sk * inside, d = line[i] + si * inside;
                Quad(m, new Vector3(a.x, a.y, z), new Vector3(b.x, b.y, z), new Vector3(e.x, e.y, z), new Vector3(d.x, d.y, z), Vector3.back, 0, 0, 1, 1, c);
            }
        }

        public void Sphere(Material m, float radius, int around, int high)
        {
            var p = Of(m); int s = p.V.Count;
            for (int y = 0; y <= high; y++) for (int x = 0; x <= around; x++)
            {
                float u = x / (float)around, v = y / (float)high; var d = Art.OnSphere(u, v);
                p.V.Add(d * radius); p.N.Add(d); p.Uv.Add(new Vector2(u, v)); p.C.Add(Tint);
            }
            for (int y = 0; y < high; y++) for (int x = 0; x < around; x++)
            {
                int a = s + y * (around + 1) + x, b = a + around + 1; var o = p.N[a] + p.N[b + 1];
                if (y > 0) Face(p, a, a + 1, b + 1, o); if (y < high - 1) Face(p, a, b + 1, b, o);
            }
        }

        public Transform Build(Transform parent, string name, Vector3 at = default)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var mesh = Art.Keep(new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var start = new List<int>();
            foreach (var m in _order) { var p = _parts[m]; start.Add(v.Count); v.AddRange(p.V); n.AddRange(p.N); uv.AddRange(p.Uv); c.AddRange(p.C); }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c);
            mesh.subMeshCount = _order.Count;
            for (int i = 0; i < _order.Count; i++) { int s = start[i]; mesh.SetTriangles(_parts[_order[i]].T.ConvertAll(t => t + s), i); }
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = _order.ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }
    }
}
