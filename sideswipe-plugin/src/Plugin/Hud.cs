using System.Collections.Generic;
using System.Linq;
using Sideswipe.Core;
using TMPro;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>Text as a real object in the scene. OnGUI is not visible in the Mod Editor.</summary>
    sealed class HudText
    {
        static TMP_FontAsset _font;
        readonly TextMeshPro _front, _shadow;
        string _text;

        /// <param name="order">drawing order of the shadow, the text itself is one higher. The scenery is far below 0, effects are 1 and 2</param>
        public HudText(Transform parent, string name, Vector3 pos, float size, int order = 10)
        {
            var root = Visuals.Group(parent, name);
            root.localPosition = pos;
            _shadow = Make(root, new Vector3(0.007f * size, -0.007f * size, 0.002f * size), size);
            _front = Make(root, Vector3.zero, size);
            _shadow.sortingOrder = order;
            _front.sortingOrder = order + 1;                    // both are transparent, so the order decides
            _text = "";
        }

        public GameObject Root => _front.transform.parent.gameObject;

        public void Set(string text, Color color)
        {
            _front.color = color;
            _shadow.color = new Color(0, 0, 0, 0.8f * color.a);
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
        const float Width = 1.25f, Height = 0.11f;
        readonly Transform _root, _fill;
        readonly Material _look;

        public BoostBar(Transform parent)
        {
            _root = Visuals.Group(parent, "Tank");
            var m = new Model(); m.Front(Art.Flat(new Color(0.02f, 0.025f, 0.05f)), -Width / 2 - 0.035f, -Height / 2 - 0.035f, Width / 2 + 0.035f, Height / 2 + 0.035f, 0); m.Build(_root, "Rahmen");
            _look = Art.Keep(new Material(Art.Flat(Color.white)));
            var f = new Model(); f.Front(_look, 0, -Height / 2, Width, Height / 2, 0); _fill = f.Build(_root, "Füllung", new Vector3(-Width / 2, 0, -0.03f));
            var s = new Model(); for (int i = 1; i < 5; i++) s.Front(Art.Flat(new Color(0.02f, 0.025f, 0.05f)), -Width / 2 + Width * i / 5 - 0.008f, -Height / 2, -Width / 2 + Width * i / 5 + 0.008f, Height / 2, -0.05f); s.Build(_root, "Striche");
        }

        public GameObject Root => _root.gameObject;

        public void Set(Vector3 pos, float share, bool burning)
        {
            share = Mathf.Clamp(share, 0.001f, 1f);
            _root.localPosition = pos;
            _fill.localScale = new Vector3(share, 1, 1);
            Color c = share < 0.2f && Mathf.Sin(Time.time * 18) > 0 ? new Color(1f, 0.2f, 0.12f) : Color.Lerp(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.85f, 0.2f), share);
            _look.color = burning ? Color.Lerp(c, Color.white, 0.35f) : c;
        }
    }

    /// <summary>Score board, messages and the arrow to the ball. Hangs on the camera. Unit: height of the picture, middle = 0.</summary>
    sealed class Hud
    {
        const float Distance = 3f;
        readonly Transform _root, _arrow, _popRoot;
        readonly HudText _left, _right, _time, _message, _missing, _pop;
        string _text = ""; Color _color; float _start, _until, _popStart = -9, _bumpLeft = -9, _bumpRight = -9; int _a, _b; Vector3 _popAt;

        readonly Transform _veil; readonly Material _veilLook;

        /// <param name="veil">dark patch behind the messages, so that they can be read in front of a white explosion</param>
        public Hud(Camera cam, Transform world, bool veil = false)
        {
            _root = Visuals.Group(cam.transform, "Autoball-Anzeige");
            var m = new Model();
            void Plate(Color c, float x0, float x1, float y0, float y1, float slant, float z)
                => m.Quad(Art.Flat(c), new Vector3(x0 + slant, y0, z), new Vector3(x1 - slant, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.back);
            Plate(new Color(0.03f, 0.04f, 0.08f), -0.215f, 0.215f, 0.4f, 0.492f, 0.012f, 0.01f);
            Plate(Visuals.TeamColor[0] * 0.85f, -0.205f, -0.075f, 0.408f, 0.486f, 0.004f, 0.005f); Plate(Visuals.TeamColor[1] * 0.85f, 0.075f, 0.205f, 0.408f, 0.486f, 0.004f, 0.005f);
            m.Build(_root, "Tafel");
            _left = new HudText(_root, "Blau", new Vector3(-0.14f, 0.447f, 0), 0.62f); _right = new HudText(_root, "Orange", new Vector3(0.14f, 0.447f, 0), 0.62f);
            _time = new HudText(_root, "Zeit", new Vector3(0, 0.447f, 0), 0.4f);
            _message = new HudText(_root, "Meldung", new Vector3(0, 0.17f, 0), 1.05f); _missing = new HudText(_root, "Fehlendes Plugin", new Vector3(0, 0.36f, 0), 0.28f);
            var a = new Model(); a.Front(Art.Blend(Art.Atlas), -0.035f, -0.035f, 0.035f, 0.035f, 0, 0.754f, 0.504f, 0.996f, 0.996f); _arrow = a.Build(_root, "Pfeil zum Ball");
            if (veil)
            {
                _veilLook = Art.Keep(new Material(Art.Blend(Art.Patch))); var d = new Model(); d.Front(_veilLook, -0.5f, -0.5f, 0.5f, 0.5f, 0.01f);
                _veil = d.Build(_message.Root.transform, "Abdunklung"); _veil.GetComponent<Renderer>().sortingOrder = 9;
            }
            _popRoot = Visuals.Group(world, "Schriftzug"); _pop = new HudText(_popRoot, "Schuss", Vector3.zero, 7);
        }

        public bool Alive => _root != null;
        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); if (_popRoot != null) Object.Destroy(_popRoot.gameObject); }
        public void Show(string text, Color color, float seconds, float y = 0.17f) { _message.Root.transform.localPosition = new Vector3(0, y, 0); _text = text; _color = color; _start = Time.time; _until = Time.time + seconds; }
        public void Pop(string text, Color c, Vector3 at) { _pop.Set(text, c); _popAt = at; _popStart = Time.time; }

        static float PopScale(float age) => age < 0.12f ? Mathf.Lerp(0.3f, 1.18f, age / 0.12f) : age < 0.22f ? Mathf.Lerp(1.18f, 1f, (age - 0.12f) / 0.1f) : 1f;

        public void Update(Camera cam, int[] score, float seconds, string missing, Vector3? ball, float viewWidth)
        {
            float tan = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2), now = Time.time;
            _root.localPosition = new Vector3(0, 0, Distance); _root.localScale = Vector3.one * (2 * Distance * tan);
            if (score[0] != _a) { _a = score[0]; _bumpLeft = now; } if (score[1] != _b) { _b = score[1]; _bumpRight = now; }
            _left.Set(_a.ToString(), Color.white); _right.Set(_b.ToString(), Color.white);
            _left.Root.transform.localScale = Vector3.one * (1 + 0.8f * Mathf.Clamp01(1 - (now - _bumpLeft) * 2)); _right.Root.transform.localScale = Vector3.one * (1 + 0.8f * Mathf.Clamp01(1 - (now - _bumpRight) * 2));
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds)); _time.Set($"{s / 60}:{s % 60:00}", s <= 10 && s > 0 && Mathf.Sin(now * 10) > 0 ? new Color(1f, 0.35f, 0.25f) : Color.white);
            float left = _until - now; _message.Root.SetActive(left > 0);
            if (left > 0) { _message.Set(_text, Visuals.A(_color, Mathf.Clamp01(left * 4))); _message.Root.transform.localScale = Vector3.one * PopScale(now - _start); }
            if (left > 0 && _veil != null)
            {
                int longest = 0; foreach (string line in _text.Split('\n')) longest = Mathf.Max(longest, line.StartsWith("<") ? 0 : line.Length);
                _veil.gameObject.SetActive(longest > 5);        // not for the countdown
                _veil.localScale = new Vector3(0.25f + longest * 0.058f, 0.36f, 1); _veilLook.color = new Color(0, 0, 0, 0.6f * Mathf.Clamp01(left * 4));
            }
            _missing.Set(missing, Color.yellow);

            float age = now - _popStart; _popRoot.gameObject.SetActive(age < 0.9f);
            if (age < 0.9f)
            {
                _popRoot.localPosition = _popAt + Vector3.up * (0.6f + age * 0.9f) + Vector3.back * 1.4f; _popRoot.localScale = Vector3.one * (PopScale(age) * viewWidth / 24f);
                foreach (var t in _popRoot.GetComponentsInChildren<TextMeshPro>()) t.alpha = Mathf.Clamp01((0.9f - age) * 4);
            }

            bool away = false;
            if (ball.HasValue)
            {
                Vector3 v = cam.WorldToViewportPoint(ball.Value); away = v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1;
                if (away)
                {
                    var d = new Vector2((v.x - 0.5f) * cam.aspect, v.y - 0.5f); float k = Mathf.Min((cam.aspect / 2 - 0.06f) / Mathf.Max(0.001f, Mathf.Abs(d.x)), 0.34f / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                    _arrow.localPosition = d * k; _arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90);
                    _arrow.localScale = Vector3.one * (1 + 0.15f * Mathf.Sin(now * 9));
                }
            }
            if (_arrow.gameObject.activeSelf != away) _arrow.gameObject.SetActive(away);
        }
    }

    /// <summary>Follows ball and own car like the original: the smallest frame around both, plus a margin, within limits, gliding.</summary>
    sealed class Follow
    {
        const float Fov = 28;
        Vector2 _at; float _width = -1, _shake;
        Vector2 _look; float _lookUntil = -9;
        public float Width => _width;
        /// Turns a little towards this place for a moment and goes closer.
        public void LookAt(Vector2 at, float seconds) { _look = at; _lookUntil = Time.time + seconds; }
        public void Shake(float strength) { _shake = Mathf.Max(_shake, strength); }

        public void Update(Camera cam, Params p, List<Vector2> cars, Vector2 ball, float dt)
        {
            float hw = p[P.ArenaWidth] / 2, h = p[P.ArenaHeight], gd = p[P.BallRadius] * 2 + 0.5f, aspect = cam.aspect;
            Vector2 min = ball, max = ball;
            foreach (var c in cars) { min = Vector2.Min(min, c); max = Vector2.Max(max, c); }
            if (p.Hoops && ball.y > p[P.RimHeight] && Mathf.Abs(ball.x) > Hoop.Tip(p) - 2) { var rim = new Vector2(Mathf.Sign(ball.x) * Hoop.Tip(p), p[P.RimHeight]); min = Vector2.Min(min, rim); max = Vector2.Max(max, rim); }      // ball above the ring: the ring stays visible
            float want = Mathf.Max(max.x - min.x + 2 * p[P.CameraMarginX], (max.y - min.y + 2 * p[P.CameraMarginY]) * aspect);
            const float Cards = 0.18f;                  // hoops: this part of the picture stays below the floor, the game shows its score cards there
            const float Board = 0.1f;                   // and this part at the top belongs to our own score board
            if (p.Hoops) want = Mathf.Max(want, (max.y + p[P.BallRadius] + 0.2f) / (1 - Cards - Board) * aspect);
            float width = Mathf.Clamp(want, p[P.CameraMin], p[P.CameraMax]), high = width / aspect;
            Vector2 mid = (min + max) / 2;
            if (Time.time < _lookUntil) { width = Mathf.Max(p[P.CameraMin], width * 0.85f); high = width / aspect; mid = Vector2.Lerp(mid, _look, 0.6f); }
            if (want > width && cars.Count == 1)       // not everything fits: the own car stays in the picture
            {
                Vector2 room = new Vector2(Mathf.Max(0.5f, width / 2 - 3f), Mathf.Max(0.5f, high / 2 - 1.8f));
                mid = new Vector2(Mathf.Clamp(mid.x, cars[0].x - room.x, cars[0].x + room.x), Mathf.Clamp(mid.y, cars[0].y - room.y, cars[0].y + room.y));
            }
            float side = Mathf.Max(0, hw + gd + 1f - width / 2), low = -0.16f * high + high / 2, top = h + 0.12f * high - high / 2;   // below: room for the game's score panel
            mid.x = Mathf.Clamp(mid.x, -side, side); mid.y = low > top ? (low + top) / 2 : Mathf.Clamp(mid.y, low, top);
            if (p.Hoops) mid.y = (0.5f - Cards) * high;

            float glide = _width < 0 || p[P.CameraGlide] < 0.01f ? 1 : 1 - Mathf.Exp(-dt / p[P.CameraGlide]);
            if (p.Hoops && width > _width && glide < 1) glide = 1 - Mathf.Exp(-dt * 3 / p[P.CameraGlide]);     // opens quickly, so that a rising ball does not get behind the score board
            _at = Vector2.Lerp(_at, mid, glide); _width = Mathf.Lerp(_width < 0 ? width : _width, width, glide);
            // A fast ball outruns the gliding camera, so ball and car are kept inside the picture. The car comes last and wins.
            float wide = _width, tall = _width / aspect;
            void Keep(Vector2 q)
            {
                float rx = Mathf.Max(0.5f, wide / 2 - 1.6f);
                _at.x = Mathf.Clamp(_at.x, q.x - rx, q.x + rx);
                _at.y = Mathf.Clamp(_at.y, q.y - Mathf.Max(0.4f, tall * (p.Hoops ? 0.43f : 0.36f)), q.y + Mathf.Max(0.4f, tall * 0.29f));      // more room below for the game's score panel
            }
            Keep(ball);
            if (cars.Count == 1) Keep(cars[0]);
            _shake = Mathf.MoveTowards(_shake, 0, dt * 0.9f);
            Vector2 wobble = new Vector2(Mathf.PerlinNoise(Time.time * 24, 1) - 0.5f, Mathf.PerlinNoise(3, Time.time * 24) - 0.5f) * (_shake * _shake * 1.6f);

            cam.orthographic = false; cam.fieldOfView = Fov;
            float distance = _width / aspect / 2 / Mathf.Tan(Fov * Mathf.Deg2Rad / 2);
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, 0.5f); cam.farClipPlane = Mathf.Max(cam.farClipPlane, 200);
            cam.transform.SetPositionAndRotation(new Vector3(_at.x + wobble.x, _at.y + wobble.y, -distance), Quaternion.identity);
        }
    }
}
