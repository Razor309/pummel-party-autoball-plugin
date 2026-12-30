using System.Linq;
using GunGame.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GunGame
{
    /// <summary>What one player sees on top of his part of the screen. The canvas belongs to his camera, the others do not see it.</summary>
    sealed class View
    {
        static readonly Color Red = new Color(0.78f, 0.1f, 0.08f), Gold = new Color(1, 0.84f, 0.3f);
        static TMP_FontAsset _font;
        readonly Camera _cam;
        Camera _whole;                                              // only in the mod editor: the camera of its test game
        readonly GameObject _root;
        readonly Canvas _canvas;
        readonly Image _strip, _plate, _bigPlate, _newsPlate, _warningPlate;
        readonly TextMeshProUGUI _level, _big, _stripText, _news, _warning;

        public View(Camera cam)
        {
            _cam = cam;
            _root = new GameObject("Waffenleiter Anzeige");
            _canvas = _root.AddComponent<Canvas>();
            _canvas.sortingOrder = 50;
            // First everything dark, then the letters: whatever comes later is drawn on top.
            _plate = Plate("Grund"); _bigPlate = Plate("Grund Aufstieg"); _newsPlate = Plate("Grund Meldung"); _warningPlate = Plate("Grund Hinweis"); _strip = Plate("Streifen");
            _level = Text("Stufe"); _big = Text("Aufstieg"); _stripText = Text("Rueckstufung"); _news = Text("Meldung"); _warning = Text("Hinweis");
            _warning.color = Color.yellow;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            return go.AddComponent<T>();
        }

        Image Plate(string name) { var i = Child<Image>(name); i.raycastTarget = false; i.enabled = false; return i; }

        public bool Is(Camera cam) => _cam == cam;

        TextMeshProUGUI Text(string name)
        {
            var t = Child<TextMeshProUGUI>(name);
            if (Font() != null) t.font = Font();
            t.alignment = TextAlignmentOptions.Center; t.fontStyle = FontStyles.Bold; t.enableWordWrapping = false; t.raycastTarget = false; t.richText = false; t.text = "";       // a name may contain anything
            return t;
        }

        public void Show(Man m, bool running, Notice news, string warning, Texts texts)
        {
            if (_cam == null) return;
            // Every frame: during a test the mod editor gives all canvases to its own camera, which does not show ours.
            // But that camera covers exactly the part of the window that is the whole screen for the game. See EditorSystem.UpdateCameraRects.
            if (_canvas.worldCamera != null && _canvas.worldCamera != _cam) _whole = _canvas.worldCamera;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _cam;
            _canvas.planeDistance = _cam.nearClipPlane + 0.2f;
            float h = _cam.pixelHeight, w = _cam.pixelWidth, now = Time.time;
            var mine = _cam.pixelRect;
            var all = _whole != null ? _whole.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            float floor = Bar.Floor(all.y, all.height, mine.y, mine.height);                 // lowest free point, in heights of this part of the screen
            float size = Mathf.Min(h, w * 0.62f);                                            // narrow parts of a split screen get smaller letters

            int level = m.Level;
            Put(_level, running ? texts.Now(level, m.Left) : "", 0, floor + 0.03f * size / h, size * 0.036f, w, h);
            _level.color = level == Ladder.Top ? Gold : Color.white;
            Behind(_plate, _level, 1);

            bool up = m.Big.Visible(now);
            Put(_big, up ? m.Big.Text : "", m.Big.Place(now) * 0.25f, floor + 0.15f * size / h, size * 0.06f, w, h);
            _big.color = Fade(level == Ladder.Top ? Gold : Color.white, m.Big.Alpha(now));
            Behind(_bigPlate, _big, m.Big.Alpha(now));

            bool strip = m.Strip.Visible(now);
            _strip.enabled = strip;
            float x = strip ? m.Strip.Place(now) : 0;
            _strip.color = Fade(Red, 0.85f * m.Strip.Alpha(now));
            _strip.rectTransform.sizeDelta = new Vector2(w, size * 0.085f);
            _strip.rectTransform.anchoredPosition = new Vector2(x * w, h * 0.2f);
            Put(_stripText, strip ? m.Strip.Text : "", x, 0.2f, size * 0.052f, w, h);
            _stripText.color = Fade(Color.white, m.Strip.Alpha(now));

            bool tell = news.Visible(now);
            Put(_news, tell ? news.Text : "", 0, 0.32f, size * 0.045f, w, h);
            _news.color = Fade(Gold, news.Alpha(now));
            Behind(_newsPlate, _news, news.Alpha(now));
            Put(_warning, warning, 0, 0.41f, size * 0.03f, w, h);
            Behind(_warningPlate, _warning, 1);
        }

        /// A dark strip as wide as the words. White and yellow letters cannot be read in front of the bright yard and the sky.
        static void Behind(Image plate, TextMeshProUGUI t, float alpha)
        {
            plate.enabled = t.text != "" && alpha > 0;
            if (!plate.enabled) return;
            plate.color = new Color(0, 0, 0, 0.62f * alpha);
            plate.rectTransform.sizeDelta = new Vector2(t.preferredWidth + t.fontSize * 1.2f, t.fontSize * 1.45f);
            plate.rectTransform.anchoredPosition = t.rectTransform.anchoredPosition;
        }

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// x and y from the middle, in widths and heights
        static void Put(TextMeshProUGUI t, string text, float x, float y, float size, float w, float h)
        {
            if (t.text != text) t.text = text;
            if (text == "") return;
            t.fontSize = size;
            t.rectTransform.sizeDelta = new Vector2(w, size * 1.6f);
            t.rectTransform.anchoredPosition = new Vector2(x * w, y * h);
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root); }

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            return _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
        }
    }
}
