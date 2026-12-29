using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dodgeball
{
    /// <summary>What one player sees on top of his part of the screen. The canvas belongs to his camera, the others do not see it.</summary>
    sealed class View
    {
        static TMP_FontAsset _font;
        readonly Camera _cam;
        readonly GameObject _root;
        readonly Canvas _canvas;
        readonly Image _ring;
        readonly Texture2D _texture;
        readonly TextMeshProUGUI _text;

        public View(Camera cam)
        {
            _cam = cam;
            _root = new GameObject("Dodgeball Anzeige");
            _canvas = _root.AddComponent<Canvas>();
            _canvas.sortingOrder = 50;

            _texture = Ring(64);
            _ring = Child<Image>("Fadenkreuz");
            _ring.sprite = Sprite.Create(_texture, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f));
            _ring.raycastTarget = false;

            _text = Child<TextMeshProUGUI>("Hinweis");
            if (Font() != null) _text.font = Font();
            _text.alignment = TextAlignmentOptions.Center; _text.color = Color.yellow; _text.raycastTarget = false; _text.text = "";
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root.transform, false);
            return go.AddComponent<T>();
        }

        public void Show(bool aim, string warning)
        {
            // Every frame: during a test the mod editor gives all canvases to its own camera, which does not show ours.
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _cam;
            _canvas.planeDistance = _cam.nearClipPlane + 0.2f;
            float h = _cam.pixelHeight;                             // the canvas counts in pixels of this part of the screen
            _ring.enabled = aim;
            _ring.rectTransform.sizeDelta = Vector2.one * Mathf.Max(12, h * 0.022f);
            _text.rectTransform.sizeDelta = new Vector2(_cam.pixelWidth * 0.9f, h * 0.1f);
            _text.rectTransform.anchoredPosition = new Vector2(0, h * 0.32f);
            _text.fontSize = h * 0.032f;
            if (_text.text != warning) _text.text = warning;
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root); Object.Destroy(_ring.sprite); Object.Destroy(_texture); }

        /// White ring with a dark edge, to be seen in front of the bright rocket as well as in front of the dark hall.
        static Texture2D Ring(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - (n - 1) / 2f, y - (n - 1) / 2f).magnitude / (n / 2f);
                    float white = Mathf.Clamp01(1.5f - Mathf.Abs(r - 0.72f) * 14), dark = Mathf.Clamp01(1.8f - Mathf.Abs(r - 0.72f) * 8);
                    t.SetPixel(x, y, new Color(white, white, white, Mathf.Max(white, dark * 0.7f)));
                }
            t.Apply();
            return t;
        }

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            return _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
        }
    }
}
