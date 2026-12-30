using System.Linq;
using TMPro;
using UnityEngine;

namespace Vollschwung
{
    /// <summary>Texts stand as real objects in the scene. OnGUI is not visible in the Mod Editor.</summary>
    sealed class HudText
    {
        static TMP_FontAsset _font;
        readonly TextMeshPro _front, _shadow;
        string _text;

        public HudText(Transform parent, string name, Vector3 pos, float size, int order = 10)
        {
            var root = Look.Group(parent, name);
            root.localPosition = pos;
            _shadow = Make(root, new Vector3(0.007f * size, -0.007f * size, 0.05f), size);
            _front = Make(root, Vector3.zero, size);
            _shadow.sortingOrder = order;
            _front.sortingOrder = order + 1;             // both are transparent, so the order decides
            _text = "";
        }

        public void Move(Vector3 pos) { _front.transform.parent.localPosition = pos; }

        public GameObject Root => _front.transform.parent.gameObject;

        public void Set(string text, Color color)
        {
            _front.color = color;
            _shadow.color = new Color(0, 0, 0, 0.85f * color.a);
            if (text == _text) return;
            _text = text;
            _front.text = text;
            _shadow.text = System.Text.RegularExpressions.Regex.Replace(text, "<color=[^>]*>|</color>", "");
        }

        static TextMeshPro Make(Transform parent, Vector3 pos, float size)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            go.transform.localPosition = pos;
            var font = Font();
            if (font != null) t.font = font;
            t.rectTransform.sizeDelta = new Vector2(40, 10);
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.text = "";
            return t;
        }

        /// The game's own font, if it knows umlauts.
        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            _font = Resources.FindObjectsOfTypeAll<TMP_Text>().Where(x => x.font != null && x.font.HasCharacter('Ü')).GroupBy(x => x.font)
                .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? TMP_Settings.defaultFontAsset;
            Plugin.Log.LogInfo("Schrift: " + (_font == null ? "keine" : _font.name));
            return _font;
        }
    }
}
