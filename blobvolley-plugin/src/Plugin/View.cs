using System;
using System.Linq;
using System.Threading;
using BlobVolley.Core;
using BlobVolley.Look;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BlobVolley
{
    /// <summary>Shows a match: puts the flat pictures of the stage into the scene and adds the texts. All of them lie in the plane z = 0,
    /// their order decides what covers what. No light needed.</summary>
    sealed class View
    {
        public static readonly string[] TeamName = { "LINKS", "RECHTS" };
        static readonly Color[] TeamColor = { new Color(0.25f, 0.55f, 1f), new Color(1f, 0.5f, 0.12f) };
        static readonly Color Waiting = new Color(0.2f, 0.35f, 0.85f);  // until the beach is painted
        const float Fov = 28, HudDistance = 3f, Grow = 0.4f;            // Grow = seconds the points stay larger

        /// <summary>One piece of the stage in the scene.</summary>
        sealed class Shown
        {
            public Piece Piece;
            public GameObject Go;
            public Material Material;
            public Mesh Own;                        // only for what can bulge
            public Vector3[] Corners;
            public float Bulge;
            public bool Painted;
        }

        readonly Match _m;
        readonly Stage _stage;
        readonly Transform _root, _hud;
        readonly Shown[] _shown;
        readonly Mesh _plain;
        readonly HudText[] _names;
        readonly HudText[] _score = new HudText[2];
        readonly float[] _scored = { -9, -9 };
        readonly HudText _message, _missing;
        readonly Sounds _sounds;
        readonly bool _linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        string _text = "";
        Color _color;
        float _until;

        public View(Match match, Color[] colors, string[] names)
        {
            _m = match;
            _root = new GameObject("Blob-Volleyball").transform;
            _hud = new GameObject("Anzeige").transform;
            _hud.SetParent(_root, false);

            _sounds = new Sounds(_root);
            _stage = new Stage(match, colors.Select(c => new Rgba(c.r, c.g, c.b)).ToArray());
            _plain = Grid(1);
            _plain.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
            _plain.RecalculateBounds();
            var shader = Shader.Find("Sprites/Default");
            _shown = _stage.Pieces.Select(p => Add(p, shader)).ToArray();

            _names = new HudText[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                _names[i] = new HudText(_root, "Name", Vector3.zero, 3.2f);
                _names[i].Set("<noparse>" + names[i] + "</noparse>", Color.white);
            }
            for (int team = 0; team < 2; team++) _score[team] = new HudText(_hud, "Punkte " + TeamName[team], Vector3.zero, 0.8f);
            _message = new HudText(_hud, "Meldung", new Vector3(0, 0.2f, 0), 0.9f);
            _missing = new HudText(_hud, "Fehlendes Plugin", new Vector3(0, 0.34f, 0), 0.28f);
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
            // Meshes and materials do not disappear together with their objects. The textures stay for the next round.
            if (_plain != null) Object.Destroy(_plain);
            foreach (var s in _shown) { if (s.Material != null) Object.Destroy(s.Material); if (s.Own != null) Object.Destroy(s.Own); }
        }

        Shown Add(Piece p, Shader shader)
        {
            var s = new Shown { Piece = p, Go = new GameObject(p.Pic.ToString()), Material = new Material(shader), Bulge = -1 };
            s.Go.transform.SetParent(_root, false);
            if (p.Rows > 1) { s.Own = Grid(p.Rows); s.Corners = new Vector3[2 * (p.Rows + 1)]; }
            s.Go.AddComponent<MeshFilter>().sharedMesh = s.Own != null ? s.Own : _plain;
            var r = s.Go.AddComponent<MeshRenderer>();
            r.sharedMaterial = s.Material;
            r.sortingOrder = p.Order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return s;
        }

        /// A strip of rows from bottom to top, two corners each. The places of the corners follow later.
        static Mesh Grid(int rows)
        {
            var m = new Mesh { name = "Blob-Volleyball" };
            int n = 2 * (rows + 1);
            m.vertices = new Vector3[n];
            m.uv = Enumerable.Range(0, n).Select(i => new Vector2(i % 2, i / 2 / (float)rows)).ToArray();
            m.colors = Enumerable.Repeat(Color.white, n).ToArray();     // the shader multiplies with them
            m.triangles = Enumerable.Range(0, rows).SelectMany(r => new[] { 2 * r, 2 * r + 2, 2 * r + 1, 2 * r + 1, 2 * r + 2, 2 * r + 3 }).ToArray();
            return m;
        }

        public void Show(MatchEvent e)
        {
            if (e.Type == MatchEventType.Point) _scored[e.Team] = Time.time;    // like the original: no text, only the points jump
            if (e.Type == MatchEventType.Over) { _text = TeamName[e.Team] + " GEWINNT!"; _color = TeamColor[e.Team]; _until = Time.time + 6; }
        }

        public void Update(Camera cam, string missing)
        {
            // Fixed camera: always the whole field.
            float aspect = Mathf.Max(0.5f, cam.aspect), high = Stage.High(_m.Field, aspect), tan = Mathf.Tan(Fov * Mathf.Deg2Rad / 2);
            Vec middle = Stage.Middle(_m.Field, high);
            cam.orthographic = false; cam.fieldOfView = Fov;
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.5f); cam.farClipPlane = Mathf.Max(cam.farClipPlane, 200);
            cam.transform.SetPositionAndRotation(new Vector3(middle.X, middle.Y, -high / 2 / tan), Quaternion.identity);
            _hud.position = cam.transform.position + Vector3.forward * HudDistance;
            _hud.localScale = Vector3.one * (2 * HudDistance * tan);    // 1 = height of the picture

            Textures.Pump(_linear);
            _stage.Update(Time.deltaTime, aspect);
            _sounds.Update(_stage.Cues);
            foreach (var s in _shown) Place(s);
            float place = (_m.Field.Right - _m.Field.Left) / _names.Length;
            for (int i = 0; i < _names.Length; i++)
            {
                // A larger field is shown smaller, the names stay readable. Long ones must not run into the neighbour.
                _names[i].Root.transform.localScale = Vector3.one * Mathf.Min(high / 12, Mathf.Max(1, 0.95f * place / _names[i].Width));
                Vec at = _m.ShownBlob(i); _names[i].Root.transform.localPosition = new Vector3(at.X, at.Y - 0.4f, 0);
            }

            for (int team = 0; team < 2; team++)
            {
                bool serves = _m.Phase == Phase.Serve && _m.Server == team;
                _score[team].Set(_m.Score[team].ToString("00") + (serves ? "!" : "<alpha=#00>!"), TeamColor[team]);     // invisible, so that the digits stay where they are
                _score[team].Root.transform.localPosition = new Vector3((team == 0 ? -1 : 1) * (aspect / 2 - Stage.ScoreInset), 0.5f - Stage.ScoreTop, 0);
                _score[team].Root.transform.localScale = Vector3.one * (1 + 0.7f * Mathf.Clamp01(1 - (Time.time - _scored[team]) / Grow));
            }
            bool last = _m.TimeLeft <= 0 && _m.Phase != Phase.Over && _m.Phase != Phase.Waiting;
            if (Time.time < _until) _message.Set(_text, _color);
            else _message.Set(last ? "<size=50%>" + (_m.Score[0] == _m.Score[1] ? "Der nächste Punkt gewinnt" : "Letzter Ballwechsel") + "</size>" : "", Color.white);
            _missing.Set(missing, Color.yellow);
        }

        void Place(Shown s)
        {
            Piece p = s.Piece;
            if (!s.Painted && Textures.Ready[(int)p.Pic] != null) { s.Material.mainTexture = Textures.Ready[(int)p.Pic]; s.Painted = true; }
            bool on = p.On && (s.Painted || p.Pic == Pic.Beach);
            if (s.Go.activeSelf != on) s.Go.SetActive(on);
            if (!on) return;

            Rgba c = _linear ? p.Tint.ForLinear() : p.Tint;
            s.Material.color = s.Painted ? new Color(c.R, c.G, c.B, c.A) : Waiting;
            s.Go.transform.localPosition = new Vector3(p.At.X, p.At.Y, 0);
            s.Go.transform.localRotation = Quaternion.Euler(0, 0, p.Angle);
            if (s.Own == null) { s.Go.transform.localScale = new Vector3(p.Size.X, p.Size.Y, 1); return; }
            if (s.Bulge == p.Bulge) return;
            s.Bulge = p.Bulge;
            for (int i = 0; i < s.Corners.Length; i++) { Vec at = p.Corner(i / 2, i % 2); s.Corners[i] = new Vector3(at.X, at.Y, 0); }
            s.Own.vertices = s.Corners;
            s.Own.RecalculateBounds();
        }
    }

    /// <summary>The painted pictures and computed sounds. Made once in the background, handed to the graphics card one per frame and kept for all later rounds.</summary>
    static class Textures
    {
        public static readonly Texture2D[] Ready = new Texture2D[(int)Pic.Count];
        static readonly Picture[] _painted = new Picture[(int)Pic.Count];
        static readonly float[][] _tones = new float[(int)Tone.Count][];
        static Thread _painter;
        static volatile string _error;

        public static void Begin()
        {
            if (_painter != null) return;
            _painter = new Thread(() =>
            {
                try
                {
                    for (int i = 0; i < _tones.Length; i++) Volatile.Write(ref _tones[i], Tones.Compute((Tone)i));
                    // the big one last, so that ball and blobs are there first
                    foreach (int i in Enumerable.Range(0, _painted.Length).OrderBy(i => i == (int)Pic.Beach)) Volatile.Write(ref _painted[i], Pictures.Paint((Pic)i));
                }
                catch (Exception e) { _error = e.ToString(); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Blob-Volleyball malt" };
            _painter.Start();
        }

        public static void Pump(bool linear)
        {
            if (_error != null) { Plugin.Log.LogError("Bilder und Toene konnten nicht erzeugt werden: " + _error); _error = null; }
            for (int i = 0; i < Ready.Length; i++)
            {
                Picture p = Volatile.Read(ref _painted[i]);
                if (p == null) continue;
                Ready[i] = Upload(p, (Pic)i, linear);
                _painted[i] = null;
                return;
            }
        }

        /// <summary>A computed sound, only once. Null as long as it is not ready.</summary>
        public static float[] Take(Tone tone)
        {
            float[] data = Volatile.Read(ref _tones[(int)tone]);
            if (data != null) _tones[(int)tone] = null;
            return data;
        }

        static Texture2D Upload(Picture p, Pic pic, bool linear)
        {
            if (linear && (pic == Pic.Shine || pic == Pic.BallShade || pic == Pic.NetShadow))
                for (int i = 0; i < p.Data.Length; i += 4)
                    p.Data[i + 3] = (byte)(new Rgba(p.Data[i] / 255f, p.Data[i + 1] / 255f, p.Data[i + 2] / 255f, p.Data[i + 3] / 255f).ForLinear().A * 255 + 0.5f);
            var t = new Texture2D(p.Width, p.Height, TextureFormat.RGBA32, true) { name = "Blob-Volleyball " + pic, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixelData(p.Data, 0);
            t.Apply(true, true);
            return t;
        }
    }

    /// <summary>Text as a real object in the scene. OnGUI is not visible in the Mod Editor.</summary>
    sealed class HudText
    {
        static TMP_FontAsset _font;
        readonly TextMeshPro _front, _shadow;
        string _text = "";

        public HudText(Transform parent, string name, Vector3 pos, float size)
        {
            Root = new GameObject(name);
            Root.transform.SetParent(parent, false);
            Root.transform.localPosition = pos;
            _shadow = Make(new Vector3(0.007f * size, -0.007f * size, 0.002f * size), size, Stage.TextOrder);
            _front = Make(Vector3.zero, size, Stage.TextOrder + 1);              // both are transparent, so the order decides
        }

        public readonly GameObject Root;

        /// <summary>At scale 1.</summary>
        public float Width => Mathf.Max(0.1f, _front.preferredWidth);

        public void Set(string text, Color color)
        {
            _front.color = color;
            _shadow.color = new Color(0, 0, 0, 0.8f * color.a);
            if (text == _text) return;
            _text = _front.text = _shadow.text = text;
        }

        TextMeshPro Make(Vector3 pos, float size, int order)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(Root.transform, false);
            var t = go.AddComponent<TextMeshPro>();
            go.transform.localPosition = pos;
            if (Font() != null) t.font = Font();
            t.rectTransform.sizeDelta = new Vector2(40, 10);
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.sortingOrder = order;
            t.text = "";
            return t;
        }

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font == null)
                _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                    .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
            return _font;
        }
    }
}
