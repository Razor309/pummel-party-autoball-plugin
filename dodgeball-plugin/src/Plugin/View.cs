using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dodgeball
{
    /// <summary>What one player sees on top of his part of the screen. The canvas belongs to his camera, the others do not see it.</summary>
    sealed class View
    {
        static readonly Color Red = new Color(1, 0.1f, 0.06f);
        static TMP_FontAsset _font;
        readonly Camera _cam;
        Camera _whole;                                              // only in the mod editor: the camera of its test game
        Rect _seen, _seenAll;
        readonly GameObject _root;
        readonly Canvas _canvas;
        readonly Image _edge, _ring;
        readonly Image[] _arrows = new Image[World.MaxBalls], _marks = new Image[World.MaxBalls];
        readonly TextMeshProUGUI _text, _speed, _news;
        readonly List<Object> _own = new List<Object>();
        float _h, _floor;                                           // height of this part of the screen in pixels; lowest visible point, -1 to 1

        public View(Camera cam)
        {
            _cam = cam;
            _root = new GameObject("Dodgeball Anzeige");
            _canvas = _root.AddComponent<Canvas>();
            _canvas.sortingOrder = 50;

            _edge = Picture("Roter Rand", Frame(), 15);
            _edge.type = Image.Type.Sliced; _edge.fillCenter = false;
            var arrow = Triangle(64);
            for (int i = 0; i < _arrows.Length; i++) { _arrows[i] = Picture("Pfeil", arrow); _marks[i] = Picture("Naechstes Ziel", arrow); }
            _ring = Picture("Fadenkreuz", Ring(64));
            _text = Text("Hinweis", Color.yellow);
            _speed = Text("Tempo", Color.white);
            _news = Text("Meldungen", Color.white); _news.alignment = TextAlignmentOptions.BottomLeft;
        }

        Image Picture(string name, Texture2D t, float border = 0)
        {
            var image = Child<Image>(name);
            image.sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            image.raycastTarget = false; image.enabled = false;
            if (!_own.Contains(t)) _own.Add(t);
            _own.Add(image.sprite);
            return image;
        }

        TextMeshProUGUI Text(string name, Color c)
        {
            var text = Child<TextMeshProUGUI>(name);
            if (Font() != null) text.font = Font();
            text.alignment = TextAlignmentOptions.Center; text.color = c; text.raycastTarget = false; text.text = "";
            return text;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            return go.AddComponent<T>();
        }

        /// alive: this player still plays. edge: strength of the red edge. speed: one line per rocket. speed and news also for whoever only watches.
        public void Show(bool alive, string warning, float edge, string speed, string news)
        {
            // Every frame: during a test the mod editor gives all canvases to its own camera, which does not show ours. But that camera has the bar of
            // the game and covers exactly the part of the window that is the whole screen for the game. See EditorSystem.UpdatePlayMode.
            if (_canvas.worldCamera != null && _canvas.worldCamera != _cam) _whole = _canvas.worldCamera;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _cam;
            _canvas.planeDistance = _cam.nearClipPlane + 0.2f;
            float h = _h = _cam.pixelHeight, w = _cam.pixelWidth;   // the canvas counts in pixels of this part of the screen
            var mine = _cam.pixelRect;
            var all = _whole != null ? _whole.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            _floor = Arrow.Floor(all.y, all.height, mine.y, mine.height);
            float hidden = (_floor + 1) / 2;
            if (Plugin.Diagnose && (mine != _seen || all != _seenAll))
            {
                _seen = mine; _seenAll = all;
                Plugin.Log.LogInfo($"DIAG Anzeige: Bild {mine}, ganzes Spielbild {all} ({(_whole != null ? "Mod-Editor" : "Bildschirm")}), die Leiste verdeckt {hidden * 100:0} %; Camera.rect {_cam.rect}, Bildschirm {Screen.width} x {Screen.height}, Canvas {((RectTransform)_root.transform).rect.height:0} hoch");
            }

            _edge.enabled = alive && edge > 0;
            _edge.color = new Color(Red.r, Red.g, Red.b, edge * 0.75f);
            _edge.rectTransform.sizeDelta = new Vector2(w, h * (1 - hidden));
            _edge.rectTransform.anchoredPosition = new Vector2(0, h * hidden / 2);
            float thin = 15 / (h * 0.11f);                          // width of the edge
            if (!Mathf.Approximately(_edge.pixelsPerUnitMultiplier, thin)) _edge.pixelsPerUnitMultiplier = thin;     // builds the picture anew every time

            _ring.enabled = alive;
            _ring.rectTransform.sizeDelta = Vector2.one * Mathf.Max(12, h * 0.022f);
            _text.rectTransform.sizeDelta = new Vector2(_cam.pixelWidth * 0.9f, h * 0.1f);
            _text.rectTransform.anchoredPosition = new Vector2(0, h * 0.32f);
            _text.fontSize = h * 0.032f;
            if (_text.text != warning) _text.text = warning;

            // In the original the line stands at the very bottom. There the game has its bar, so ours stands right above it.
            _speed.fontSize = Mathf.Max(h * 0.03f, all.height * 0.02f);
            _speed.rectTransform.sizeDelta = new Vector2(w * 0.95f, h * 0.12f);
            _speed.rectTransform.anchoredPosition = new Vector2(0, (_floor / 2 + 0.07f) * h);
            if (_speed.text != speed) _speed.text = speed;

            // At the left above the line with the speed, like the chat of the original.
            _news.fontSize = _speed.fontSize * 0.85f;
            _news.rectTransform.sizeDelta = new Vector2(w * 0.6f, h * 0.2f);
            _news.rectTransform.anchoredPosition = new Vector2(-w * 0.18f, (_floor / 2 + 0.24f) * h);
            if (_news.text != news) _news.text = news;
        }

        /// After Show. Arrow at the edge if the rocket is outside the picture. hunts: it is after this player.
        public void Point(int ball, bool flies, Vector3 rocket, bool hunts, float distance)
        {
            var a = flies ? Arrow.To(FromCamera(rocket), Tan, _cam.aspect, _floor) : default;
            var image = _arrows[ball];
            image.enabled = a.Shown;
            if (!a.Shown) return;
            image.color = hunts ? Red : new Color(1, 1, 1, 0.45f);
            image.rectTransform.anchoredPosition = new Vector2(a.X, a.Y) * _h / 2;
            image.rectTransform.sizeDelta = Vector2.one * Arrow.Size(distance) * (hunts ? 1 : 0.6f) * _h / 2;
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, a.Angle);
        }

        /// After Show. Small mark above the head of the next target.
        public void Mark(int ball, Vector3? head)
        {
            var image = _marks[ball];
            float x = 0, y = 0;
            image.enabled = head is Vector3 at && Arrow.InPicture(FromCamera(at), Tan, _cam.aspect, _floor, out x, out y);
            if (!image.enabled) return;
            image.color = new Color(1, 1, 1, 0.9f);
            image.rectTransform.sizeDelta = Vector2.one * Mathf.Max(12, _h * 0.03f);
            image.rectTransform.anchoredPosition = new Vector2(x * _h / 2, y * _h / 2 + image.rectTransform.sizeDelta.y / 2);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
        }

        float Tan => Mathf.Tan(_cam.fieldOfView * Mathf.Deg2Rad / 2);

        Vec3 FromCamera(Vector3 p)
        {
            var at = Quaternion.Inverse(_cam.transform.rotation) * (p - _cam.transform.position);
            return new Vec3(at.x, at.y, at.z);
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root); foreach (var o in _own) Object.Destroy(o); }

        static Texture2D Draw(int n, System.Func<int, int, Color> color)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, color(x, y));
            t.Apply();
            return t;
        }

        /// Dense at the edge, gone 15 pixels farther in. Sides and corners are stretched separately.
        static Texture2D Frame() => Draw(32, (x, y) =>
        {
            float ax = Mathf.Clamp01(1 - Mathf.Min(x, 31 - x) / 15f), ay = Mathf.Clamp01(1 - Mathf.Min(y, 31 - y) / 15f);
            return new Color(1, 1, 1, 1 - (1 - ax * ax) * (1 - ay * ay));
        });

        /// Arrowhead to the right, with a dark border.
        static Texture2D Triangle(int n) => Draw(n, (x, y) =>
        {
            float px = (x + 0.5f) / n, py = Mathf.Abs((y + 0.5f) / n - 0.5f);
            float inside = Mathf.Min(px - 0.08f - Mathf.Max(0, 0.32f - py) * 0.7f, (0.97f - px) * 0.35f - py * 0.93f) * n;      // pixels from the nearest side, the back is notched
            float white = Mathf.Clamp01(inside - 3);
            return new Color(white, white, white, Mathf.Clamp01(inside));
        });

        /// White ring with a dark edge, to be seen in front of the bright rocket as well as in front of the dark hall.
        static Texture2D Ring(int n) => Draw(n, (x, y) =>
        {
            float r = new Vector2(x - (n - 1) / 2f, y - (n - 1) / 2f).magnitude / (n / 2f);
            float white = Mathf.Clamp01(1.5f - Mathf.Abs(r - 0.72f) * 14), dark = Mathf.Clamp01(1.8f - Mathf.Abs(r - 0.72f) * 8);
            return new Color(white, white, white, Mathf.Max(white, dark * 0.7f));
        });

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            return _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
        }
    }
}
