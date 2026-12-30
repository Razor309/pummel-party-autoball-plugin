using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Pfeilhagel.Core;
using TMPro;
using UnityEngine;
using Canvas = Pfeilhagel.Core.Canvas;

namespace Pfeilhagel
{
    /// <summary>Draws the pieces and words of the show. One mesh for all pieces with the same picture in the same layer.</summary>
    sealed class Painter
    {
        /// The house hangs far above the floor of the mod, where the game has put its players.
        public const float Lift = 40;
        const float HouseScale = 48;
        static readonly float[] Depth = { 6, 3, -3, -3.5f, -4, -4.5f };

        public static Vector3 At(Vec v, float z = 0) => new Vector3(v.X - Level.W / 2f, v.Y + Lift, z);

        sealed class Sheet
        {
            public Mesh Mesh; public GameObject Go; public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> U = new List<Vector2>(); public readonly List<Color> C = new List<Color>(); public readonly List<int> T = new List<int>();
        }

        readonly Transform _root; readonly List<Object> _owned = new List<Object>(); readonly Material[] _look = new Material[(int)Pic.Count]; readonly Sheet[,] _sheets = new Sheet[(int)Layer.Count, (int)Pic.Count];
        readonly Task<Canvas>[] _painting; readonly Texture2D[] _houses; readonly Renderer _house; int _shown = -1; readonly List<Label> _labels = new List<Label>(); readonly Shader _shader; readonly bool _linear;
        static readonly Dictionary<Pic, Canvas> Ready = new Dictionary<Pic, Canvas>();

        T Keep<T>(T o) where T : Object { _owned.Add(o); return o; }

        public Painter()
        {
            _root = new GameObject("Pfeilhagel").transform; _shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default"); _linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            if (Ready.Count == 0) { var all = Enumerable.Range(1, (int)Pic.Count - 1).Select(i => (Pic)i).ToArray(); var done = new Canvas[all.Length]; Parallel.For(0, all.Length, i => { done[i] = Art.Small(all[i]); done[i].Bleed(); }); for (int i = 0; i < all.Length; i++) Ready[all[i]] = done[i]; }
            foreach (var k in Ready) _look[(int)k.Key] = Look(Picture(k.Key.ToString(), k.Value, true));
            _painting = new Task<Canvas>[Levels.All.Length]; _houses = new Texture2D[Levels.All.Length]; for (int i = 0; i < _painting.Length; i++) { int n = i; _painting[i] = Task.Run(() => Art.House(n, HouseScale)); }
            _look[0] = Look(null); _look[0].color = Of(Rgba.Hex(0x0E1B33));
            var go = new GameObject("Haus"); go.transform.SetParent(_root, false); go.AddComponent<MeshFilter>().sharedMesh = Keep(new Mesh
            {
                vertices = new[] { At(new Vec(0, 0), Depth[0]), At(new Vec(0, Level.H), Depth[0]), At(new Vec(Level.W, Level.H), Depth[0]), At(new Vec(Level.W, 0), Depth[0]) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 }, colors = Enumerable.Repeat(Color.white, 4).ToArray(),
            });
            _house = go.AddComponent<MeshRenderer>(); _house.sharedMaterial = _look[0]; Plain(_house, 0);
            Plugin.Log.LogInfo($"Shader: {(_shader == null ? "keiner" : _shader.name)}, Farbraum {QualitySettings.activeColorSpace}.");
        }

        Color Of(Rgba c) { var x = new Color(c.R, c.G, c.B, c.A); return x; }
        /// Colours of corners are not converted by Unity, colours of materials are.
        Color Corner(Rgba c) { var x = new Color(c.R, c.G, c.B); if (_linear) x = x.linear; x.a = Mathf.Clamp01(c.A); return x; }
        Material Look(Texture t) => Keep(new Material(_shader) { mainTexture = t, color = Color.white });
        static void Plain(Renderer r, int order) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.sortingOrder = order; }

        Texture2D Picture(string name, Canvas c, bool small)
        {
            var t = Keep(new Texture2D(c.W, c.H, TextureFormat.RGBA32, small) { name = "Pfeilhagel " + name, wrapMode = TextureWrapMode.Clamp, filterMode = small ? FilterMode.Trilinear : FilterMode.Bilinear });
            if (small) { var px = new Color32[c.W * c.H]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(c.Px[i * 4], c.Px[i * 4 + 1], c.Px[i * 4 + 2], c.Px[i * 4 + 3]); t.SetPixels32(px); } else t.LoadRawTextureData(c.Px);
            t.Apply(small, true); return t;
        }

        void ShowHouse(int n)
        {
            if (_houses[n] == null)
            {
                if (!_painting[n].IsCompleted) return;
                if (_painting[n].IsFaulted) { if (_shown != n) { _shown = n; Plugin.Log.LogError("Haus nicht gemalt: " + _painting[n].Exception); } return; }
                _houses[n] = Picture(Levels.All[n].Name, _painting[n].Result, false); _painting[n] = Task.FromResult<Canvas>(null);
            }
            if (_shown == n) return;
            _shown = n; _look[0].mainTexture = _houses[n]; _look[0].color = Color.white;
        }

        public void Draw(Show show)
        {
            ShowHouse(show.House);
            foreach (var s in _sheets) if (s != null) { s.V.Clear(); s.U.Clear(); s.C.Clear(); s.T.Clear(); }
            foreach (var p in show.Pieces)
            {
                var s = _sheets[(int)p.Layer, (int)p.Pic] ?? NewSheet(p.Layer, p.Pic);
                float a = p.Angle * Mathf.Deg2Rad, c = Mathf.Cos(a), n = Mathf.Sin(a), x = p.W / 2, y = p.H / 2, z = Depth[(int)p.Layer]; int k = s.V.Count; var ink = Corner(p.Tint);
                for (int i = 0; i < 4; i++)
                {
                    float u = i == 0 || i == 1 ? -x : x, v = i == 0 || i == 3 ? -y : y; s.V.Add(At(p.At + new Vec(u * c - v * n, u * n + v * c), z)); s.C.Add(ink);
                    s.U.Add(new Vector2((u > 0) != p.Flip ? 1 : 0, v > 0 ? 1 : 0));
                }
                s.T.Add(k); s.T.Add(k + 1); s.T.Add(k + 2); s.T.Add(k); s.T.Add(k + 2); s.T.Add(k + 3);
            }
            foreach (var s in _sheets)
            {
                if (s == null) continue; bool on = s.T.Count > 0; if (s.Go.activeSelf != on) s.Go.SetActive(on); if (!on) continue;
                s.Mesh.Clear(); s.Mesh.SetVertices(s.V); s.Mesh.SetUVs(0, s.U); s.Mesh.SetColors(s.C); s.Mesh.SetTriangles(s.T, 0); s.Mesh.bounds = new Bounds(new Vector3(0, Lift + 12, 0), new Vector3(300, 300, 50));
            }
            while (_labels.Count < show.Words.Count) _labels.Add(new Label(_root));
            for (int i = 0; i < _labels.Count; i++) { bool on = i < show.Words.Count; _labels[i].Show(on); if (!on) continue; var w = show.Words[i]; _labels[i].Set(w, At(w.At, Depth[(int)w.Layer] - 0.2f), Of(w.Color), (int)w.Layer * 100 + 60); }
        }

        Sheet NewSheet(Layer layer, Pic pic)
        {
            var s = new Sheet { Mesh = Keep(new Mesh { name = layer + " " + pic }), Go = new GameObject(layer + " " + pic) }; s.Mesh.MarkDynamic(); s.Go.transform.SetParent(_root, false); s.Go.AddComponent<MeshFilter>().sharedMesh = s.Mesh;
            var r = s.Go.AddComponent<MeshRenderer>(); r.sharedMaterial = _look[(int)pic]; Plain(r, (int)layer * 100 + (int)pic); return _sheets[(int)layer, (int)pic] = s;
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); foreach (var o in _owned) if (o != null) Object.Destroy(o); _owned.Clear(); }
    }

    /// <summary>Text as a real object in the scene, with a dark outline made of copies, so it does not depend on the shader of the font. OnGUI is not visible in the Mod Editor.</summary>
    sealed class Label
    {
        static TMP_FontAsset _font;
        readonly Transform _root; readonly TextMeshPro _front; readonly TextMeshPro[] _back = new TextMeshPro[4]; sbyte _align = 9;
        static Vector3 Around(int i) => new Vector3(i % 2 == 0 ? -0.05f : 0.05f, (i < 2 ? 0.05f : -0.05f) - 0.01f, 0.01f);

        public Label(Transform parent) { _root = new GameObject("Text").transform; _root.SetParent(parent, false); for (int i = 0; i < 4; i++) _back[i] = Make(Around(i)); _front = Make(Vector3.zero); }

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
            Plugin.Log.LogInfo("Schrift: " + (_font == null ? "keine" : _font.name)); return _font;
        }

        TextMeshPro Make(Vector3 at)
        {
            var go = new GameObject("Zeile"); go.transform.SetParent(_root, false); var t = go.AddComponent<TextMeshPro>(); var font = Font(); if (font != null) t.font = font;
            t.rectTransform.sizeDelta = new Vector2(40, 4); t.enableWordWrapping = false; t.richText = false; t.fontStyle = FontStyles.Bold; t.fontSize = 10; t.text = ""; go.transform.localPosition = at; return t;
        }

        public void Show(bool on) { if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on); }

        public void Set(Word w, Vector3 at, Color c, int order)
        {
            _root.localPosition = at; _root.localScale = Vector3.one * w.Size;
            if (_align != w.Align) { _align = w.Align; foreach (var t in _back.Concat(new[] { _front })) { t.rectTransform.pivot = new Vector2((w.Align + 1) / 2f, 0.5f); t.alignment = w.Align == 0 ? TextAlignmentOptions.Center : w.Align < 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Right; } for (int i = 0; i < 4; i++) _back[i].transform.localPosition = Around(i); _front.transform.localPosition = Vector3.zero; }
            if (_front.text != w.Text) { _front.text = w.Text; foreach (var b in _back) b.text = w.Text; }
            _front.color = c; foreach (var b in _back) { b.color = new Color(0.03f, 0.04f, 0.09f, c.a * 0.85f); b.sortingOrder = order; } _front.sortingOrder = order + 1;
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); }
    }
}
