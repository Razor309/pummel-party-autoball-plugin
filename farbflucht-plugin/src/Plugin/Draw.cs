using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>Flat shapes and text. Everything is computed when the round starts, no files are loaded.
    /// The picture has no depth: "order" alone decides what covers what.</summary>
    static class Draw
    {
        static readonly List<Object> Owned = new List<Object>();
        static Shader _shader;
        static Texture2D _disc, _edge;
        static TMP_FontAsset _font;

        /// <summary>Meshes, textures and materials do not disappear together with their objects.</summary>
        static T Keep<T>(T o) where T : Object { Owned.Add(o); return o; }
        public static void Release()
        {
            foreach (var o in Owned) if (o != null) Object.Destroy(o);
            Owned.Clear();
            _disc = _edge = null;         // they only disappear at the end of the frame, a new course must not use them
        }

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
            var t = Keep(new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Farbflucht " + name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 1 });
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        static Color White(float a) => new Color(1, 1, 1, Mathf.Clamp01(a));

        public static Texture2D Disc => _disc != null ? _disc : _disc = Paint("Scheibe", 256, (x, y) => White((0.985f - Mathf.Sqrt(x * x + y * y)) * 90), false);

        /// For lines: soft at both long edges. The game does not smooth edges, so circle and nets would look like stairs.
        static Texture2D Edge => _edge != null ? _edge : _edge = Paint("Linie", 64, (x, y) => White((1 - Mathf.Abs(y)) / (2 * Soft)), false);
        const float Soft = 0.16f;                // share of the width at each edge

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

        /// <summary>A shape of rows, each from a to b, that is cut anew in every picture.</summary>
        public sealed class Strip
        {
            readonly Mesh _mesh; readonly Vector3[] _v; readonly Vector2[] _uv; public readonly Renderer Look;

            public Strip(Transform parent, string name, int most, Color c, int order, float z, Bounds bounds, Texture tex = null)
            {
                _v = new Vector3[2 * most]; _uv = new Vector2[2 * most]; var t = new int[6 * (most - 1)];
                for (int i = 0; i < most - 1; i++) { int a = 2 * i, k = 6 * i; t[k] = a; t[k + 1] = a + 2; t[k + 2] = a + 3; t[k + 3] = a; t[k + 4] = a + 3; t[k + 5] = a + 1; }
                Look = Build(parent, name, _v, _uv, t, tex, c, order); Look.transform.localPosition = new Vector3(0, 0, z);
                _mesh = Look.GetComponent<MeshFilter>().sharedMesh; _mesh.MarkDynamic(); _mesh.bounds = bounds;
            }

            /// The picture on it lies still in the course: u = (x - ux) * su, v = (y - uy) * sv.
            public void Set(int rows, double[] y, double[] a, double[] b, double ux, double su, double uy, double sv)
            {
                for (int i = 0; i < _v.Length / 2; i++)
                {
                    int r = Mathf.Min(i, rows - 1); float v = (float)((y[r] - uy) * sv);
                    _v[2 * i] = new Vector3((float)a[r], (float)y[r]); _v[2 * i + 1] = new Vector3((float)b[r], (float)y[r]);
                    _uv[2 * i] = new Vector2((float)((a[r] - ux) * su), v); _uv[2 * i + 1] = new Vector2((float)((b[r] - ux) * su), v);
                }
                _mesh.vertices = _v; _mesh.uv = _uv;
            }

            /// Fades out from the left side to the right one.
            public void FadeOut() { var c = new Color[_v.Length]; for (int i = 0; i < c.Length; i++) c[i] = new Color(1, 1, 1, i % 2 == 0 ? 1 : 0); _mesh.colors = c; }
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
        readonly TextMeshPro _front; readonly TextMeshPro[] _shadow;
        public readonly Transform Root;

        /// <param name="size">height of a line</param>
        /// <param name="outline">width of the black outline as a share of the size, 0 = none. Made of black copies, so it does not depend on the shader of the font</param>
        public Label(Transform parent, string name, Vector3 at, float size, int order, float outline = 0, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            Root = Draw.Group(parent, name); Root.localPosition = at;
            _shadow = new TextMeshPro[outline > 0 ? 8 : 0];
            for (int i = 0; i < _shadow.Length; i++) { float a = i * Mathf.PI / 4; _shadow[i] = Make(size, order, align, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (outline * size)); }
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
            if (_front.text != text) { _front.text = text; foreach (var s in _shadow) s.text = text; }
            _front.color = c;
            foreach (var s in _shadow) s.color = new Color(0, 0, 0, c.a);
        }

        /// Of the text as it stands there, without the scale of the root.
        public float Width => _front.preferredWidth;
    }
}
