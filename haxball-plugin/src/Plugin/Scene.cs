using System.Collections.Generic;
using Scheibenkick.Core;
using UnityEngine;

namespace Scheibenkick
{
    static class Team
    {
        public static readonly Color[] Color = { Draw.Rgb(0xE56E56), Draw.Rgb(0x5689E5) };
        public static readonly string[] Name = { "Rot", "Blau" };
    }

    /// <summary>Turf, lines, posts and nets. Only the picture, collisions are computed in the core. Works in units of the core.</summary>
    sealed class Pitch
    {
        public Pitch(Transform root, Params p, Field f)
        {
            Draw.Rect(root, "Rand", 6000, 6000, Draw.Rgb(0x718C5A), 0);
            Draw.Rect(root, "Rasen", 2 * f.HalfLength, 2 * f.HalfWidth, Color.white, 1, Draw.Turf, f.HalfLength / 64, f.HalfWidth / 64);
            Color line = Draw.Rgb(0xC7E6BD); float x = f.HalfLength, y = f.HalfWidth;
            Draw.Line(root, "Mittellinie", new[] { new Vector2(0, -y), new Vector2(0, y) }, 3, line, 2, false);
            var circle = new List<Vector2>(); for (int i = 0; i < 96; i++) { float a = i * Mathf.PI / 48; circle.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * f.Circle); }
            Draw.Line(root, "Mittelkreis", circle, 3, line, 2, true);
            Draw.Line(root, "Außenlinie", new[] { new Vector2(-x, -y), new Vector2(-x, y), new Vector2(x, y), new Vector2(x, -y) }, 3, line, 3, true);

            for (int side = -1; side <= 1; side += 2)
            {
                var net = new List<Vector2> { new Vector2(side * x, f.GoalHalf) }; const float r = Field.NetCorner; float back = x + Field.NetDepth;
                for (int up = 1; up >= -1; up -= 2)
                    for (int i = 0; i <= 12; i++)
                    {
                        float a = (up > 0 ? 12 - i : i) / 12f * Mathf.PI / 2;
                        net.Add(new Vector2(side * (back - r + Mathf.Cos(a) * r), up * (f.GoalHalf - r + Mathf.Sin(a) * r)));
                    }
                net.Add(new Vector2(side * x, -f.GoalHalf));
                Draw.Line(root, "Netz", net, 2.5f, Color.black, 4, false);
            }
            for (int i = 0; i < 4; i++)
            {
                Vec at = f.Post(i); var post = Draw.Group(root, "Pfosten"); post.localPosition = new Vector3(at.X, at.Y, 0); float r = p[P.PostRadius];
                Draw.Circle(post, "Rand", r + 0.75f, Color.black, 5); Draw.Circle(post, "Farbe", r - 1.5f, Draw.Rgb(at.X < 0 ? 0xFFCCCC : 0xCCCCFF), 6);
            }
        }
    }

    /// <summary>A disc or the ball: flat colour with a black rim. The rim is the most important signal, it turns white for the kick.</summary>
    sealed class DiscView
    {
        readonly Transform _root;
        readonly Renderer _rim;
        bool _white;

        public DiscView(Transform parent, string name, float radius, Color color, int order)
        {
            _root = Draw.Group(parent, name);
            _rim = Draw.Circle(_root, "Rand", radius + 0.75f, Color.black, order);
            Draw.Circle(_root, "Farbe", radius - 2f, color, order + 1);
        }

        /// The name lies below all discs, so it never covers one.
        public void Write(string sign, string name, float radius)
        {
            new Label(_root, "Zeichen", Vector3.zero, radius * (sign.Length > 1 ? 1.2f : 1.5f), 24).Set(sign, Color.white);
            if (name != "") new Label(_root, "Name", new Vector3(0, -radius - 11, 0), 13.5f, 12).Set(name, Color.white);
        }

        public void AddRing(Color c) => Draw.Circle(_root, "Ring", 25, c, 10, Draw.Ring);

        public void Set(Vec at, bool kick)
        {
            _root.localPosition = new Vector3(at.X, at.Y, 0);
            if (kick == _white) return;
            _white = kick; _rim.sharedMaterial.color = kick ? Color.white : Color.black;
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); }
    }

    /// <summary>Score, clock and the words after a goal. Hangs on the camera. Unit: height of the picture, middle = 0.</summary>
    sealed class Hud
    {
        const float Bar = 0.458f;
        readonly Transform _root;
        readonly Label _a, _b, _time, _first, _second, _hint, _extra;
        string _word1 = "", _word2 = ""; Color _color; float _since = -99;

        public Hud(Camera cam)
        {
            _root = Draw.Group(cam.transform, "Scheibenkick-Anzeige"); _root.localPosition = new Vector3(0, 0, 5);
            Plate("Leiste", 0, 0.62f, 0.052f, Draw.Rgb(0x23282B, 0.92f), 100);
            Plate("Rot", -0.28f, 0.028f, 0.028f, Team.Color[0], 101); Plate("Blau", -0.12f, 0.028f, 0.028f, Team.Color[1], 101);
            _a = new Label(_root, "Tore Rot", new Vector3(-0.236f, Bar, 0), 0.036f, 102); new Label(_root, "Strich", new Vector3(-0.2f, Bar, 0), 0.036f, 102).Set("-", Color.white); _b = new Label(_root, "Tore Blau", new Vector3(-0.164f, Bar, 0), 0.036f, 102);
            _time = new Label(_root, "Uhr", new Vector3(0.295f, Bar, 0), 0.036f, 102, 0, TMPro.TextAlignmentOptions.Right);
            _extra = new Label(_root, "Verlängerung", new Vector3(0.05f, Bar, 0), 0.026f, 102); _extra.Set("VERLÄNGERUNG!", Color.white);
            _first = new Label(_root, "Wort 1", Vector3.zero, 0.17f, 110, 0.05f); _second = new Label(_root, "Wort 2", Vector3.zero, 0.17f, 110, 0.05f);
            _hint = new Label(_root, "Hinweis", new Vector3(0, 0.39f, 0), 0.028f, 104, 0.06f);
        }

        void Plate(string name, float x, float w, float h, Color c, int order) => Draw.Rect(_root, name, w, h, c, order).transform.localPosition = new Vector3(x, Bar, 0);

        public bool Alive => _root != null;
        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); }

        public void Say(string first, string second, Color c) { _word1 = first; _word2 = second; _color = c; _since = Time.time; }

        public void Update(Camera cam, int a, int b, float left, bool overtime, string hint)
        {
            _root.localScale = Vector3.one * (2 * cam.orthographicSize);
            _a.Set(a.ToString(), Color.white); _b.Set(b.ToString(), Color.white);
            int s = Mathf.Max(0, Mathf.CeilToInt(left)); _time.Set($"{s / 60:00}:{s % 60:00}", Color.white);
            if (_extra.Root.gameObject.activeSelf != overtime) _extra.Root.gameObject.SetActive(overtime);
            _hint.Set(hint, Color.yellow);

            float age = Time.time - _since; bool on = age < Banner.Length;
            Word(_first, _word1, Banner.Place(age, true), 0.075f, cam.aspect, on); Word(_second, _word2, Banner.Place(age, false), -0.075f, cam.aspect, on);
        }

        void Word(Label l, string text, float place, float y, float aspect, bool on)
        {
            if (l.Root.gameObject.activeSelf != on) l.Root.gameObject.SetActive(on);
            if (!on) return;
            l.Root.localPosition = new Vector3(place * (aspect / 2 + 0.5f), y, 0);
            var c = _color; c.a = 1 - 0.8f * Mathf.Min(1, Mathf.Abs(place) * 1.5f); l.Set(text, c);
        }
    }
}
