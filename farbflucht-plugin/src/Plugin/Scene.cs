using System.Collections.Generic;
using System.Linq;
using Farbflucht.Core;
using Plane = Farbflucht.Core.Plane;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>The picture around the figures. Pictures, colours and measures come from the core (Pictures, Look), so the preview without the game shows the same.
    /// Whatever has the colour of its background is not drawn: bars are cut off along the same edge the figures are computed with.</summary>
    sealed class Scene
    {
        // Behind the figures (they stand at z = 0) everything flat, in front of them only effects and text.
        const float Back = 6, Things = 3, Front = -4;
        static Color To(Shade s) => new Color((float)s.R, (float)s.G, (float)s.B);
        static Color Of(Hue h) => To(Pictures.Ground[(int)h]);

        /// One colour with marks and scenery, everything ends at the same edge.
        sealed class Backdrop
        {
            static readonly Plane[] Planes = { Pictures.SkyPlane, Pictures.FarPlane, Pictures.NearPlane };
            readonly Draw.Strip _field; readonly Draw.Strip[] _planes; readonly bool _marks; int _hue = -1;

            public Backdrop(Transform root, string name, int order, bool marks)
            {
                var all = new Bounds(Vector3.zero, Vector3.one * 5000); _marks = marks;
                _field = new Draw.Strip(root, name, Rows, Color.white, order, Back, all);
                _planes = Planes.Select((p, i) => { var tex = Art.Get(Art.Pic.Sky + i); return tex == null ? null : new Draw.Strip(root, name + " Ebene " + i, Rows, Color.white, order + 1 + i, Back, all, tex); }).ToArray();
            }

            public void Show(Hue hue, double left, double[] y, double[] a, double[] b)
            {
                if (_hue != (int)hue)
                {
                    _hue = (int)hue; var tex = _marks ? Art.Get(Art.Pic.Field, _hue) : null; var m = _field.Look.sharedMaterial; m.mainTexture = tex; m.color = tex != null ? Color.white : Of(hue);
                    for (int i = 0; i < _planes.Length; i++) if (_planes[i] != null) _planes[i].Look.sharedMaterial.color = To(i == 0 ? Pictures.Sky(_hue) : i == 1 ? Pictures.Far(_hue) : Pictures.Near(_hue));
                }
                _field.Set(Rows, y, a, b, left * (1 - Pictures.FieldShare), 1 / Pictures.FieldTile, 0, 1 / Pictures.FieldTile);
                for (int i = 0; i < _planes.Length; i++) _planes[i]?.Set(Rows, y, a, b, left * (1 - Planes[i].Share), 1 / Planes[i].Wide, Planes[i].Bottom, 1 / Planes[i].High);
            }
        }

        /// A bar or pillar in one of the four colours.
        sealed class Piece { public Part Part; public Draw.Strip Strip; public bool Whole; public double Across = 1, Up = 1; }

        const int Rows = 7;                          // the corners of the edge and one row far above and below them
        readonly double[] _rowY = new double[Rows], _rowA = new double[Rows], _rowB = new double[Rows], _rowC = new double[Rows];
        readonly double[] _cutY = new double[Core.Front.MaxRows], _cutA = new double[Core.Front.MaxRows], _cutB = new double[Core.Front.MaxRows];
        readonly Backdrop _old, _new; readonly Draw.Strip _shadow; readonly List<Piece> _pieces = new List<Piece>();

        readonly Transform _root, _trophy, _star, _cup;
        readonly Vector3 _goal;
        readonly Label _title, _word;
        readonly Label[] _names;
        readonly bool[] _named;
        readonly Renderer _bar, _barLine, _board, _band, _bandRim;
        readonly Transform[] _pointer, _swing, _burst, _dust;
        readonly Renderer[] _skull; readonly float[] _skullAt; readonly Vector3[] _skullFrom;
        readonly Renderer[][] _swingLook, _burstLook, _dustLook; readonly float[] _swingAt, _burstAt, _dustAt;
        const float SwingTime = 0.2f, BurstTime = 0.15f, BurstApart = 1.3f, SkullTime = 0.75f, DustTime = 0.3f;
        readonly Color[] _player;
        readonly string[] _who;
        readonly double[] _x, _y, _width; readonly bool[] _shown;
        const float BarTop = 0.28f;                  // share of the way from the floor down to the edge of the picture that shows the abyss
        float _wordSince = -9; string _said = "";

        public Scene(Track track, Color[] players, string[] names, bool[] named)
        {
            _player = players; _who = names; _named = named; bool marks = Plugin.Marks;
            _root = new GameObject("Farbflucht").transform;
            _old = new Backdrop(_root, "Hintergrund alt", -40, marks); _new = new Backdrop(_root, "Hintergrund neu", -36, marks);
            _shadow = new Draw.Strip(_root, "Schatten der Kante", Rows, new Color(0, 0, 0, (float)Look.ShadowDark), -32, Back, new Bounds(Vector3.zero, Vector3.one * 5000)); _shadow.FadeOut();
            _rowY[0] = -40; _rowY[Rows - 1] = 80; for (int i = 0; i < Core.Front.CornerY.Length; i++) _rowY[i + 1] = Core.Front.CornerY[i];
            foreach (var p in track.Parts)
            {
                float w = (float)(p.X1 - p.X0), h = (float)(p.Y1 - p.Y0); var at = new Vector3((float)p.X0 + w / 2, (float)p.Y0 + h / 2, Things);
                if (p.Hue == Hue.Black)
                {
                    Draw.Rect(_root, "Teil Schwarz", w, h, Of(p.Hue), -10).transform.localPosition = at; float high = (float)Look.EdgeHigh;
                    Draw.Rect(_root, "Kante", w, high, To(Pictures.Edge), -9).transform.localPosition = new Vector3(at.x, (float)p.Y1 - high / 2, Things);
                    continue;
                }
                var tex = marks ? Art.Get(Art.Pic.Bar, (int)p.Hue) : null; var q = new Piece { Part = p }; Look.Marks(p, out q.Across, out q.Up);
                q.Strip = new Draw.Strip(_root, "Teil " + p.Hue, Core.Front.MaxRows, tex != null ? Color.white : Of(p.Hue), -10, Things, new Bounds(new Vector3(at.x, at.y, 0), new Vector3(w, h, 1)), tex); _pieces.Add(q);
            }
            // Behind the game's bar with the points. Not black: black means solid here, and over the abyss it would look like a floor.
            _bar = Draw.Rect(_root, "Leiste", 1, 1, Draw.Rgb(0x2A2D33), 45); _barLine = Draw.Rect(_root, "Leiste Kante", 1, 0.1f, Draw.Rgb(0x9AA0AA), 46);
            _trophy = Draw.Group(_root, "Trophaee"); _goal = _trophy.localPosition = new Vector3((float)track.Goal, 3.6f, Things);
            _star = Picture(_trophy, "Stern", Art.Pic.Star, 2.3f, Color.white, -8).transform; _cup = Picture(_trophy, "Pokal", Art.Pic.Cup, 1.25f, Color.white, -7).transform;

            _board = Draw.Rect(_root, "Tafel", 1, 1.35f, Draw.Rgb(0x101010), 98); _board.transform.localRotation = Quaternion.Euler(0, 0, 2);
            _bandRim = Draw.Rect(_root, "Siegerband Rand", 1, 3.7f, Draw.Rgb(0x101010), 94); _band = Draw.Rect(_root, "Siegerband", 1, 3.2f, Color.white, 95);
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
            // One of each per figure, made once and only shown when needed.
            _swing = new Transform[n0]; _burst = new Transform[n0]; _swingLook = new Renderer[n0][]; _burstLook = new Renderer[n0][]; _swingAt = new float[n0]; _burstAt = new float[n0];
            _skull = new Renderer[n0]; _skullAt = new float[n0]; _skullFrom = new Vector3[n0]; _dust = new Transform[n0]; _dustLook = new Renderer[n0][]; _dustAt = new float[n0];
            for (int i = 0; i < n0; i++)
            {
                var s = _swing[i] = Draw.Group(_root, "Schweif " + i); var outer = Arc(1.45f, 65); var inner = Arc(1.3f, 45);
                _swingLook[i] = new[] { Draw.Line(s, "Rand", outer, 0.5f, Color.black, 41, false), Draw.Line(s, "Farbe", outer, 0.36f, Bright(players[i]), 42, false), Draw.Line(s, "Licht", inner, 0.16f, Color.white, 43, false) };
                var b = _burst[i] = Draw.Group(_root, "Treffer " + i); _burstLook[i] = new Renderer[6];
                for (int k = 0; k < 3; k++)
                {
                    (_burstLook[i][k] = Draw.Rect(b, "Rand", 1f, 0.24f, Color.black, 47)).transform.localRotation = Quaternion.Euler(0, 0, 60 * k + 15);
                    (_burstLook[i][3 + k] = Draw.Rect(b, "Strahl", 0.9f, 0.13f, Color.white, 48)).transform.localRotation = Quaternion.Euler(0, 0, 60 * k + 15);
                }
                s.gameObject.SetActive(false); b.gameObject.SetActive(false);
                (_skull[i] = Picture(_root, "Raus " + i, Art.Pic.Skull, 0.95f, Bright(players[i]), 40)).gameObject.SetActive(false);
                var d = _dust[i] = Draw.Group(_root, "Staub " + i); _dustLook[i] = Enumerable.Range(0, 4).Select(k => Draw.Circle(d, "Wolke", 0.3f, Color.white, -5)).ToArray(); d.gameObject.SetActive(false);
            }
        }

        /// Half: from the middle to each side. Without the picture a plain disc.
        static Renderer Picture(Transform parent, string name, Art.Pic pic, float half, Color c, int order) { var tex = Art.Get(pic); return Draw.Rect(parent, name, 2 * half, 2 * half, c, order, tex != null ? tex : Draw.Disc); }

        static Vector2[] Arc(float radius, float half)
        {
            var p = new Vector2[13]; for (int k = 0; k < p.Length; k++) { float a = Mathf.Deg2Rad * (-half + 2 * half * k / (p.Length - 1)); p[k] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }
            return p;
        }

        /// <summary>A bow in the colour of the player in front of the slap. It goes along with the figure.</summary>
        public void Swing(int who, Slap how, int face)
        {
            _swingAt[who] = Time.time; _swing[who].gameObject.SetActive(true);
            _swing[who].localRotation = Quaternion.Euler(0, 0, how == Slap.Up ? 90 : how == Slap.Down ? -90 : face < 0 ? 180 : 0);
        }

        /// <summary>Short star where somebody was hit. Smaller than a figure, and only one in a crowd: otherwise nobody could be seen any more.</summary>
        public void Burst(int who, Vector2 at)
        {
            for (int i = 0; i < _burst.Length; i++) if (_burst[i].gameObject.activeSelf && ((Vector2)_burst[i].localPosition - at - Vector2.up * 1.1f).sqrMagnitude < BurstApart * BurstApart) return;
            _burstAt[who] = Time.time; _burst[who].gameObject.SetActive(true); _burst[who].localPosition = new Vector3(at.x, at.y + 1.1f, Front);
        }

        void Blows(Vector3[] figures)
        {
            for (int i = 0; i < _swing.Length; i++)
            {
                if (_swing[i].gameObject.activeSelf)
                {
                    float t = (Time.time - _swingAt[i]) / SwingTime; if (t >= 1) _swing[i].gameObject.SetActive(false);
                    _swing[i].localPosition = new Vector3(figures[i].x, figures[i].y + 0.9f, Front); _swing[i].localScale = Vector3.one * (0.75f + 0.35f * Mathf.Sqrt(Mathf.Clamp01(t))); Fade(_swingLook[i], 1 - t * t);
                }
                if (_burst[i].gameObject.activeSelf)
                {
                    float t = (Time.time - _burstAt[i]) / BurstTime; if (t >= 1) _burst[i].gameObject.SetActive(false);
                    _burst[i].localScale = Vector3.one * (0.7f + 0.5f * Mathf.Sqrt(Mathf.Clamp01(t))); Fade(_burstLook[i], 1 - t * t);
                }
                if (_skull[i].gameObject.activeSelf)
                {
                    // Pops up, rises a little and is gone.
                    float t = (Time.time - _skullAt[i]) / SkullTime, pop = Mathf.Clamp01(t * 6); if (t >= 1) _skull[i].gameObject.SetActive(false);
                    _skull[i].transform.localPosition = _skullFrom[i] + Vector3.up * (0.9f * t); _skull[i].transform.localScale = Vector3.one * (pop * (1.25f - 0.25f * Mathf.Clamp01(t * 4)));
                    var c = _skull[i].sharedMaterial.color; c.a = Mathf.Clamp01(4 * (1 - t)); _skull[i].sharedMaterial.color = c;
                }
                if (_dust[i].gameObject.activeSelf)
                {
                    float t = Mathf.Clamp01((Time.time - _dustAt[i]) / DustTime), far = 0.2f + 0.9f * Mathf.Sqrt(t); if (t >= 1) _dust[i].gameObject.SetActive(false);
                    for (int k = 0; k < 4; k++) { var w = _dustLook[i][k].transform; w.localPosition = new Vector3((k < 2 ? -1 : 1) * far * (k % 2 == 0 ? 1 : 0.55f), (k % 2 == 0 ? 0.12f : 0.3f) + 0.25f * t, 0); w.localScale = Vector3.one * (1 - 0.65f * t); }
                    Fade(_dustLook[i], 0.8f * (1 - t));
                }
            }
        }

        static void Fade(Renderer[] all, float a) { foreach (var r in all) { var c = r.sharedMaterial.color; c.a = Mathf.Clamp01(a); r.sharedMaterial.color = c; } }

        public void Destroy() { if (_root != null) Object.Destroy(_root.gameObject); Draw.Release(); }

        /// Readable on every background, together with the black outline.
        static Color Bright(Color c) { c = Color.Lerp(c, Color.white, (float)Layout.Lighten(c.r, c.g, c.b)); c.a = 1; return c; }

        /// <summary>A skull in the player's colour where somebody has left the race, always inside the picture.</summary>
        public void Out(int who, Vector2 at, float left)
        {
            _skullAt[who] = Time.time; _skullFrom[who] = new Vector3(Mathf.Clamp(at.x, left + 1.1f, left + (float)Sim.Width - 1.1f), Mathf.Max(at.y + 0.9f, 0.9f), Front); _skull[who].gameObject.SetActive(true);
        }

        /// <summary>Little clouds under the soles, on the floor or after a jump in the air.</summary>
        public void Dust(int who, Vector2 at, bool floor) { _dustAt[who] = Time.time; _dust[who].localPosition = new Vector3(at.x, at.y - (floor ? 0 : 0.2f), Things - 1); _dust[who].gameObject.SetActive(true); }

        /// <summary>Background and bars, cut along the edge of the new colour.</summary>
        void Colours(Core.Front f, double left, double lo, double hi)
        {
            for (int i = 0; i < Rows; i++) { _rowA[i] = lo; _rowB[i] = hi; }
            _old.Show(f.Old, left, _rowY, _rowA, _rowB);
            // On very wide screens the new colour also covers what is left of the edge.
            for (int i = 0; i < Rows; i++) { _rowB[i] = f.Share <= 0 ? lo : System.Math.Max(lo, System.Math.Min(hi, f.Edge(_rowY[i], left))); _rowC[i] = _rowB[i] + (_rowB[i] > lo && _rowB[i] < hi ? Look.ShadowWide : 0); }
            _new.Show(f.New, left, _rowY, _rowA, _rowB); _shadow.Set(Rows, _rowY, _rowB, _rowC, 0, 0, 0, 0);
            if (f.Share <= 0) f.Share = -9;          // nothing of it is there yet, also not where the picture is wider than the race
            foreach (var q in _pieces)
            {
                var p = q.Part; if (p.X1 < lo || p.X0 > hi) continue;
                bool whole = p.Hue != f.Old && p.Hue != f.New; if (whole && q.Whole) continue;
                int n = f.Cut(p, left, _cutY, _cutA, _cutB); q.Whole = whole; Switch(q.Strip.Look.transform, n > 0);
                if (n > 0) q.Strip.Set(n, _cutY, _cutA, _cutB, p.X0, q.Across / (p.X1 - p.X0), p.Y0, q.Up / (p.Y1 - p.Y0));
            }
        }

        void Say(string text) { if (text == _said) return; _said = text; _wordSince = Time.time; }

        public void Show(IRace race, Vector3 middle, float halfHigh, float halfWide, float left, bool started, Vector3[] figures)
        {
            // The same front the figures are computed with.
            float lo = middle.x - halfWide - 1, hi = middle.x + halfWide + 1; Colours(started ? race.Front : Core.Front.Waiting, left, lo, hi);
            // The trophy goes to whoever has won it.
            bool taken = race.Ending == Ending.Trophy && race.Winner >= 0; Switch(_star, !taken);
            _star.localRotation = Quaternion.Euler(0, 0, Time.time * 25); _star.localScale = Vector3.one * (1 + 0.04f * Mathf.Sin(Time.time * 5)); _cup.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 3) * 8);
            _trophy.localPosition = taken ? Vector3.MoveTowards(_trophy.localPosition, new Vector3(figures[race.Winner].x, figures[race.Winner].y + (float)Sim.Tall + (_named[race.Winner] ? 2.3f : 1.5f), Things), 30 * Time.deltaTime) : _goal;

            Blows(figures);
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

            _title.Root.localPosition = new Vector3(middle.x, middle.y + halfHigh - 0.9f, Front); _title.Root.localRotation = _board.transform.localRotation; _title.Set(race.Phase == Phase.Over ? "" : Texts.Round(race.Round, race.Rounds), Color.white);
            Switch(_board.transform, race.Phase != Phase.Over); _board.transform.localPosition = _title.Root.localPosition; _board.transform.localScale = new Vector3(_title.Width + 1.4f, 1, 1);
            if (!started || race.Phase == Phase.Over) Say("");
            else if (race.Phase == Phase.Countdown) { int n = Mathf.CeilToInt((float)(race.Wait / Race.CountdownSeconds) * 3); Say(Mathf.Clamp(n, 1, 3).ToString()); }
            else if (race.Phase == Phase.Running) Say(race.Time < 0.6 ? Texts.Go : "");
            else Say(race.Winner >= 0 ? Texts.Wins(_who[race.Winner]) : race.Ending == Ending.TimeUp ? Texts.TimeUp : Texts.Nobody);
            // The result stands on a slanted band that comes from the left within 0.2 s.
            bool result = race.Phase == Phase.Result; Switch(_band.transform, result); Switch(_bandRim.transform, result);
            if (result) { float part = Mathf.Clamp01((Time.time - _wordSince) / 0.2f); _band.sharedMaterial.color = race.Winner >= 0 ? Plain(_player[race.Winner]) : Draw.Rgb(0x2A2D33); Band(_band.transform, lo - 1, (hi - lo + 2) * part, new Vector2(middle.x, middle.y + 1.5f)); Band(_bandRim.transform, lo - 1, (hi - lo + 2) * part, new Vector2(middle.x, middle.y + 1.5f)); }
            // Squashed at first, then it pops up.
            float age = Mathf.Clamp01((Time.time - _wordSince) / 0.15f), wide = Mathf.Min(_said.Length > 12 ? 0.55f : 1, 28 / Mathf.Max(1, _word.Width));
            _word.Root.localPosition = new Vector3(middle.x, middle.y + 1.5f, Front); _word.Root.localScale = new Vector3(wide * (1.4f - 0.4f * age), wide * (0.4f + 0.6f * age), 1); _word.Set(_said, Color.white);
        }

        /// Slanted by 2 degrees around the middle of the picture, as far as it has come.
        static void Band(Transform t, float from, float wide, Vector2 middle) { float x = from + wide / 2; t.localRotation = Quaternion.Euler(0, 0, 2); t.localPosition = new Vector3(x, middle.y + Mathf.Tan(2 * Mathf.Deg2Rad) * (x - middle.x), Front); t.localScale = new Vector3(wide * 1.01f, 1, 1); }
        static Color Plain(Color c) { c.a = 1; return c; }

        static void Switch(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }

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
