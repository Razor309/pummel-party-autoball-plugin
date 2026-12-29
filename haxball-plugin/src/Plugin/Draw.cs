using System.Collections.Generic;
using System.Linq;
using Scheibenkick.Core;
using TMPro;
using UnityEngine;

namespace Scheibenkick
{
    /// <summary>Flat shapes and text. Everything is computed when the round starts, no files are loaded.
    /// The picture has no depth: "order" alone decides what covers what.</summary>
    static class Draw
    {
        /// <summary>25 units of the core are one unit in the game. The pitch hangs far above the players, who stand invisibly on the floor of the mod.</summary>
        public const float U = 1f / 25f, Lift = 40f;

        static readonly List<Object> Owned = new List<Object>();
        static Shader _shader;
        static Texture2D _disc, _ring, _turf, _edge;
        static TMP_FontAsset _font;

        /// <summary>Meshes, textures and materials do not disappear together with their objects.</summary>
        static T Keep<T>(T o) where T : Object { Owned.Add(o); return o; }
        public static void Release()
        {
            foreach (var o in Owned) if (o != null) Object.Destroy(o);
            Owned.Clear();
            _disc = _ring = _turf = _edge = null;         // they only disappear at the end of the frame, a new pitch must not use them
        }

        public static Vector3 At(Vec v) => new Vector3(v.X * U, v.Y * U + Lift, 0);
        public static Color Rgb(int hex, float a = 1) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, a);

        public static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ------------------------------------------------------------ textures

        delegate Color Pixel(float x, float y);         // -1 to 1

        static Texture2D Paint(string name, int size, Pixel f, bool repeat)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = f((x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1);
            var t = Keep(new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Scheibenkick " + name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 1 });
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        static Color White(float a) => new Color(1, 1, 1, Mathf.Clamp01(a));

        public static Texture2D Disc => _disc != null ? _disc : _disc = Paint("Scheibe", 256, (x, y) => White((0.985f - Mathf.Sqrt(x * x + y * y)) * 90), false);
        /// A thin ring: 2.5 of 25 units.
        public static Texture2D Ring => _ring != null ? _ring : _ring = Paint("Ring", 256, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return White(Mathf.Min((0.985f - r) * 90, (r - 0.885f) * 90)); }, false);

        /// For lines: soft at both long edges. The game does not smooth edges, so circle and nets would look like stairs.
        static Texture2D Edge => _edge != null ? _edge : _edge = Paint("Linie", 64, (x, y) => White((1 - Mathf.Abs(y)) / (2 * Soft)), false);
        const float Soft = 0.16f;                // share of the width at each edge

        /// Diagonal stripes, the colour changes every 64 units to the side, and a little grain.
        public static Texture2D Turf
        {
            get
            {
                if (_turf != null) return _turf;
                Color a = Rgb(0x789B6A), b = Rgb(0x6C925C); var rnd = new System.Random(5);
                return _turf = Paint("Rasen", 256, (x, y) =>
                {
                    float s = Mathf.Repeat((x - y) / 2, 1);                             // 0 to 1 across both stripes
                    float edge = Mathf.Min(Mathf.Abs(s - 0.5f), Mathf.Min(s, 1 - s));
                    var c = Color.Lerp(s < 0.5f ? a : b, Color.Lerp(a, b, 0.5f), Mathf.Clamp01(1 - edge * 256));
                    float grain = 1 + ((float)rnd.NextDouble() - 0.5f) * 0.035f; return new Color(c.r * grain, c.g * grain, c.b * grain, 1);
                }, true);
            }
        }

        // ------------------------------------------------------------ shapes

        static Material Look(Texture tex, Color c)
        {
            if (_shader == null)
            {
                _shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
                Plugin.Log.LogInfo("Shader: " + (_shader == null ? "keiner" : _shader.name));
            }
            return Keep(new Material(_shader) { mainTexture = tex, color = c });
        }

        static Renderer Build(Transform parent, string name, Vector3[] v, Vector2[] uv, int[] t, Texture tex, Color c, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var mesh = Keep(new Mesh { name = name, vertices = v, uv = uv, triangles = t, colors = Enumerable.Repeat(Color.white, v.Length).ToArray() });
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Look(tex, c);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortingOrder = order;
            return r;
        }

        /// <summary>Rectangle around its middle. Colour: change it with sharedMaterial.color, every shape has a material of its own.</summary>
        public static Renderer Rect(Transform parent, string name, float w, float h, Color c, int order, Texture tex = null, float tileX = 1, float tileY = 1)
        {
            float x = w / 2, y = h / 2;
            return Build(parent, name, new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) },
                new[] { new Vector2(0, 0), new Vector2(0, tileY), new Vector2(tileX, tileY), new Vector2(tileX, 0) }, new[] { 0, 1, 2, 0, 2, 3 }, tex, c, order);
        }

        public static Renderer Circle(Transform parent, string name, float radius, Color c, int order, Texture tex = null) => Rect(parent, name, 2 * radius, 2 * radius, c, order, tex == null ? Disc : tex);

        /// <summary>Line of even width with proper corners.</summary>
        public static Renderer Line(Transform parent, string name, IList<Vector2> p, float width, Color c, int order, bool closed)
        {
            int n = p.Count, parts = closed ? n : n - 1; width /= 1 - Soft;            // half of the soft edge lies outside, so the line looks as wide as it should
            var v = new Vector3[2 * n]; var uv = new Vector2[2 * n]; var t = new int[6 * parts];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = closed || i > 0 ? (p[i] - p[(i + n - 1) % n]).normalized : (p[1] - p[0]).normalized, b = closed || i < n - 1 ? (p[(i + 1) % n] - p[i]).normalized : a;
                Vector2 na = new Vector2(-a.y, a.x), nb = new Vector2(-b.y, b.x), m = (na + nb).normalized;
                m *= width / 2 / Mathf.Max(0.3f, Vector2.Dot(m, na));
                v[2 * i] = p[i] + m; v[2 * i + 1] = p[i] - m; uv[2 * i] = new Vector2(0.5f, 1); uv[2 * i + 1] = new Vector2(0.5f, 0);
            }
            for (int i = 0; i < parts; i++)
            {
                int a = 2 * i, b = 2 * ((i + 1) % n), k = 6 * i;
                t[k] = a; t[k + 1] = b; t[k + 2] = b + 1; t[k + 3] = a; t[k + 4] = b + 1; t[k + 5] = a + 1;
            }
            return Build(parent, name, v, uv, t, Edge, c, order);
        }

        // ------------------------------------------------------------ text

        /// The game's own font, if it knows umlauts.
        public static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
            Plugin.Log.LogInfo("Schrift: " + (_font == null ? "keine" : _font.name));
            return _font;
        }
    }

    /// <summary>Text as a real object in the scene. OnGUI is not visible in the Mod Editor.</summary>
    sealed class Label
    {
        readonly TextMeshPro _front, _shadow;
        public readonly Transform Root;

        /// <param name="size">height of a line</param>
        /// <param name="shadow">how far a black copy lies below and to the right, as a share of the size. 0 = none</param>
        public Label(Transform parent, string name, Vector3 at, float size, int order, float shadow = 0, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            Root = Draw.Group(parent, name); Root.localPosition = at;
            if (shadow > 0) _shadow = Make(size, order, align, new Vector3(shadow * size, -shadow * size, 0));
            _front = Make(size, order + 1, align, Vector3.zero);
        }

        TextMeshPro Make(float size, int order, TextAlignmentOptions align, Vector3 at)
        {
            var go = new GameObject("Text"); go.transform.SetParent(Root, false);
            var t = go.AddComponent<TextMeshPro>();
            var font = Draw.Font(); if (font != null) t.font = font;
            t.rectTransform.sizeDelta = new Vector2(40, 10); t.rectTransform.pivot = new Vector2(align == TextAlignmentOptions.Right ? 1 : 0.5f, 0.5f);
            go.transform.localPosition = at;
            t.alignment = align; t.enableWordWrapping = false; t.richText = false; t.fontStyle = FontStyles.Bold;
            t.fontSize = size * 10; t.sortingOrder = order; t.text = "";
            return t;
        }

        public void Set(string text, Color c)
        {
            if (_front.text != text) { _front.text = text; if (_shadow != null) _shadow.text = text; }
            _front.color = c;
            if (_shadow != null) _shadow.color = new Color(0, 0, 0, c.a);
        }
    }
}
