using System.Linq;
using TMPro;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>Score, messages and boost bar stand as real objects in the scene. OnGUI is not visible in the Mod Editor.</summary>
    sealed class HudText
    {
        static TMP_FontAsset _font;
        readonly TextMeshPro _front, _shadow;
        string _text;

        public HudText(Transform parent, string name, Vector3 pos, float size)
        {
            var root = Visuals.Group(parent, name);
            root.localPosition = pos;
            _shadow = Make(root, new Vector3(0.007f * size, -0.007f * size, 0.05f), size);
            _front = Make(root, Vector3.zero, size);
            _shadow.sortingOrder = 10;
            _front.sortingOrder = 11;             // both are transparent, so the order decides
            _text = "";
        }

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

    /// <summary>Boost gauge above the car of a human player.</summary>
    sealed class BoostBar
    {
        const float Width = 2.4f, Height = 0.28f;
        readonly Transform _root, _fill;

        public BoostBar(Transform parent)
        {
            _root = Visuals.Group(parent, "Tank");
            Visuals.Shape(_root, PrimitiveType.Cube, Vector3.zero, new Vector3(Width + 0.12f, Height + 0.12f, 0.02f), new Color(0.03f, 0.03f, 0.05f), 0, true);
            _fill = Visuals.Shape(_root, PrimitiveType.Cube, Vector3.zero, Vector3.one, new Color(1f, 0.78f, 0.1f), 0, true);
        }

        public GameObject Root => _root.gameObject;

        public void Set(Vector3 pos, float share)
        {
            share = Mathf.Clamp(share, 0.001f, 1f);
            _root.localPosition = pos;
            _fill.localScale = new Vector3(Width * share, Height, 0.02f);
            _fill.localPosition = new Vector3(-Width * (1f - share) / 2f, 0, -0.3f);   // clearly in front, otherwise the depth buffer mixes them up
        }
    }
}
