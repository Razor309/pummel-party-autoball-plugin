using System.Linq;
using Farbflucht.Core;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>The picture around the figures. Flat and plain for now (step 2 of the concept), patterns, scenery and sound follow in step 7.
    /// A bar needs no switching: it has exactly the colour of its background, so it vanishes in front of it, cut off at the very edge of the new colour.</summary>
    sealed class Scene
    {
        // Behind the figures (they stand at z = 0) everything flat, in front of them only text.
        const float Back = 6, Things = 3, Front = -4;
        static readonly Color[] Colours = { Draw.Rgb(0xB4E61E), Draw.Rgb(0x6E0A78), Draw.Rgb(0xE65A14), Draw.Rgb(0x2A9DF0), Draw.Rgb(0x101010) };
        public static Color Of(Hue h) => Colours[(int)h];

        readonly Transform _root, _trophy;
        readonly Renderer _old, _new;
        readonly Label _title, _word;
        readonly Label[] _names;
        readonly bool[] _named;
        readonly Renderer _bar, _barLine;
        readonly Transform[] _pointer;
        readonly Color[] _player;
        readonly string[] _who;
        readonly double[] _x, _y, _width; readonly bool[] _shown;
        const float BarTop = 0.28f;                  // share of the way from the floor down to the edge of the picture that shows the abyss
        float _wordSince = -9; string _said = "";

        public Scene(Track track, Color[] players, string[] names, bool[] named)
        {
            _player = players; _who = names; _named = named;
            _root = new GameObject("Farbflucht").transform;
            _old = Draw.Rect(_root, "Hintergrund alt", 1, 1, Color.white, -20); _new = Draw.Rect(_root, "Hintergrund neu", 1, 1, Color.white, -19);
            foreach (var p in track.Parts)
            {
                float w = (float)(p.X1 - p.X0), h = (float)(p.Y1 - p.Y0);
                Draw.Rect(_root, "Teil " + p.Hue, w, h, Of(p.Hue), -10).transform.localPosition = new Vector3((float)p.X0 + w / 2, (float)p.Y0 + h / 2, Things);
            }
            // Behind the game's bar with the points. Not black: black means solid here, and over the abyss it would look like a floor.
            _bar = Draw.Rect(_root, "Leiste", 1, 1, Draw.Rgb(0x2A2D33), 45); _barLine = Draw.Rect(_root, "Leiste Kante", 1, 0.1f, Draw.Rgb(0x9AA0AA), 46);
            _trophy = Draw.Group(_root, "Trophaee"); _trophy.localPosition = new Vector3((float)track.Goal, 3.2f, Things);
            for (int i = 0; i < 4; i++) Draw.Rect(_trophy, "Zacken", 2.4f, 2.4f, Color.white, -8).transform.localRotation = Quaternion.Euler(0, 0, 22.5f * i);
            Draw.Circle(_trophy, "Gold", 0.8f, Draw.Rgb(0xF5B400), -7); Draw.Rect(_trophy, "Fuss", 0.9f, 0.3f, Draw.Rgb(0xC98A00), -6).transform.localPosition = new Vector3(0, -0.8f, 0);

            _title = new Label(_root, "Runde", Vector3.zero, 0.8f, 100, 0.08f); _word = new Label(_root, "Wort", Vector3.zero, 3f, 110, 0.06f);
            _names = names.Select((n, i) => { var l = new Label(_root, "Name " + i, Vector3.zero, 0.55f, 60 + 2 * i, 0.12f); l.Set(n, Bright(players[i])); return l; }).ToArray();
            int n0 = names.Length; _x = new double[n0]; _y = new double[n0]; _width = new double[n0]; _shown = new bool[n0];
            _pointer = players.Select((c, i) =>
            {
                var t = Draw.Group(_root, "Zeiger " + i);
                Draw.Rect(t, "Spitze", 0.9f, 0.9f, Color.white, 50 + 3 * i).transform.localRotation = Quaternion.Euler(0, 0, 45); Draw.Circle(t, "Rand", 0.75f, Color.white, 51 + 3 * i).transform.localPosition = new Vector3(0.5f, 0, 0);
                Draw.Circle(t, "Farbe", 0.6f, c, 52 + 3 * i).transform.localPosition = new Vector3(0.5f, 0, 0);
                t.gameObject.SetActive(false); return t;
            }).ToArray();
        }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); Draw.Release(); }

        /// Readable on every background, together with the black outline.
        static Color Bright(Color c) { c = Color.Lerp(c, Color.white, (float)Layout.Lighten(c.r, c.g, c.b)); c.a = 1; return c; }

        /// <summary>A mark in the player's colour where somebody has left the race, gone after 0.7 s.</summary>
        public void Out(Vector2 at, int who)
        {
            var r = Draw.Circle(_root, "Raus", 1.1f, _player[who], 40, Draw.Ring);
            r.transform.localPosition = new Vector3(at.x, Mathf.Max(at.y + 0.9f, 0.6f), Front); Object.Destroy(r.gameObject, 0.7f);
        }

        void Say(string text) { if (text == _said) return; _said = text; _wordSince = Time.time; }

        public void Show(IRace race, Vector3 middle, float halfHigh, float halfWide, float left, bool started, Vector3[] figures)
        {
            // The same front the figures are computed with. On very wide screens the new colour also covers what is left of the edge.
            var f = started ? race.Front : Core.Front.Waiting; float lo = middle.x - halfWide - 1, hi = middle.x + halfWide + 1, edge = f.Share <= 0 ? lo : Mathf.Min(hi, left + (float)(f.Share * Sim.Width));
            Fill(_old, Of(f.Old), lo, hi, middle.y, halfHigh); Fill(_new, Of(f.New), lo, edge, middle.y, halfHigh);
            _trophy.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3) * 8);
            _trophy.gameObject.SetActive(race.Ending != Ending.Trophy);

            bool waits = !started || race.Phase == Phase.Countdown;
            for (int i = 0; i < _names.Length; i++)
            {
                bool alive = race.Runners[i].Alive, behind = alive && figures[i].x < left;
                Switch(_pointer[i], behind); Switch(_names[i].Root, _shown[i] = _named[i] && alive && !behind);
                if (_shown[i]) _width[i] = _names[i].Width + 0.3f;
                // In the boxes there is no room above the heads, there the name stands beside the box.
                _x[i] = waits ? 5.3 + _width[i] / 2 : figures[i].x; _y[i] = figures[i].y + (waits ? 1 : Sim.Tall + 0.45);
                _pointer[i].localPosition = new Vector3(left + 0.9f, figures[i].y + 0.9f, Front);
            }

            Layout.Stack(_x, _y, _width, _shown, 0.75, middle.y + halfHigh - 0.45);
            for (int i = 0; i < _names.Length; i++) if (_shown[i]) _names[i].Root.localPosition = new Vector3((float)_x[i], (float)_y[i], Front);
            float bottom = middle.y - halfHigh, top = bottom * BarTop;
            _bar.transform.localPosition = new Vector3(middle.x, (bottom - 1 + top) / 2, Front); _bar.transform.localScale = new Vector3(hi - lo, Mathf.Max(0, top - bottom + 1), 1);
            _barLine.transform.localPosition = new Vector3(middle.x, top, Front); _barLine.transform.localScale = new Vector3(hi - lo, 1, 1);

            _title.Root.localPosition = new Vector3(middle.x, middle.y + halfHigh - 0.9f, Front); _title.Set(race.Phase == Phase.Over ? "" : Texts.Round(race.Round, race.Rounds), Color.white);
            var colour = Color.white;
            if (!started || race.Phase == Phase.Over) Say("");
            else if (race.Phase == Phase.Countdown) { int n = Mathf.CeilToInt((float)(race.Wait / Race.CountdownSeconds) * 3); Say(Mathf.Clamp(n, 1, 3).ToString()); }
            else if (race.Phase == Phase.Running) Say(race.Time < 0.6 ? Texts.Go : "");
            else if (race.Winner >= 0) { Say(Texts.Wins(_who[race.Winner])); colour = Bright(_player[race.Winner]); }
            else Say(race.Ending == Ending.TimeUp ? Texts.TimeUp : Texts.Nobody);
            // Squashed at first, then it pops up.
            float age = Mathf.Clamp01((Time.time - _wordSince) / 0.15f), wide = Mathf.Min(_said.Length > 12 ? 0.55f : 1, 28 / Mathf.Max(1, _word.Width));
            _word.Root.localPosition = new Vector3(middle.x, middle.y + 1.5f, Front); _word.Root.localScale = new Vector3(wide * (1.4f - 0.4f * age), wide * (0.4f + 0.6f * age), 1); _word.Set(_said, colour);
        }

        static void Switch(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

        static void Fill(Renderer r, Color c, float x0, float x1, float y, float half)
        {
            r.sharedMaterial.color = c; r.transform.localPosition = new Vector3((x0 + x1) / 2, y, Back); r.transform.localScale = new Vector3(Mathf.Max(0, x1 - x0), 2 * half + 2, 1);
        }

        static Label _notice;
        public static void Notice(Camera cam, string text)
        {
            if (_notice == null || _notice.Root == null) { if (text == "") return; _notice = new Label(cam.transform, "Hinweis", Vector3.zero, 0.5f, 200, 0.06f); }
            float half = cam.orthographic ? cam.orthographicSize : 10 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2);
            _notice.Root.localPosition = new Vector3(0, half * 0.62f, 10); _notice.Root.localScale = Vector3.one * (half / 8);
            _notice.Set(text, Color.yellow);
        }
    }
}
