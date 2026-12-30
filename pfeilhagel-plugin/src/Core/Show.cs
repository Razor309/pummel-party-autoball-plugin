using System;
using System.Collections.Generic;
using System.Linq;

namespace Pfeilhagel.Core
{
    public enum Layer : byte { House, Behind, Front, Frost, Cover, Panel, Count }     // the figures stand between Behind and Front
    public struct Piece { public Pic Pic; public Layer Layer; public Vec At; public float W, H, Angle; public Rgba Tint; public bool Flip; }
    /// Align: 0 = middle, -1 = starts at At, 1 = ends there.
    public struct Word { public string Text; public Vec At; public float Size; public Rgba Color; public sbyte Align; public Layer Layer; }
    public sealed class Person { public short Id; public string Name; public Rgba Color; public bool Own; }

    public sealed class Figure
    {
        internal bool Low;                      // name and arrows below the figure, because there is no room above
        public Vec Before, Now, Shown; public float Run; public bool Visible, Dead; public float DeadFor; public int ScoreBefore, Turn; internal bool Fresh = true; internal float Glow;
    }

    /// <summary>What is seen and heard, without Unity: takes the events of the world and makes pieces of picture, words and sounds from them.</summary>
    public sealed class Show
    {
        struct Bit { public Pic Pic; public Layer Layer; public Vec At, Vel; public float Fall, Age, Life, W, H, Grow, Angle, Turn, Drag; public Rgba Tint; public bool Flash; }
        struct Rise { public string Text; public Vec At; public float Age; public Rgba Color; }

        readonly World _w; readonly Texts _t; readonly Random _r = new Random(4); readonly List<Bit> _bits = new List<Bit>(); readonly List<Rise> _rise = new List<Rise>();
        public readonly Dictionary<short, Person> People = new Dictionary<short, Person>(); public readonly Dictionary<short, Figure> Figures = new Dictionary<short, Figure>();
        public readonly List<Piece> Pieces = new List<Piece>(); public readonly List<Word> Words = new List<Word>(); public readonly Queue<Tone> Sounds = new Queue<Tone>();
        readonly List<Word> _names = new List<Word>(); string _big = "", _small = ""; float _said = 99, _sayFor; Rgba _bigColor; float _shake, _time; bool _frosty; float _table;
        public Vec Shake; public int House { get { for (int i = 0; i < Levels.All.Length; i++) if (Levels.All[i] == _w.Level) return i; return 0; } }

        static readonly Rgba White = new Rgba(1, 1, 1), Cream = Rgba.Hex(0xFFF4D6), Night = Rgba.Hex(0x0B1220), Ice = Rgba.Hex(0xCDEEFF), Gold = Rgba.Hex(0xFFD35A);

        public Show(World w, Texts t) { _w = w; _t = t; }
        Rgba ColorOf(short id) => People.TryGetValue(id, out var p) ? p.Color : White;
        string NameOf(short id) => People.TryGetValue(id, out var p) ? p.Name : "?";
        float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();
        void Say(string big, string small, float time, Rgba c) { _big = big; _small = small; _said = 0; _sayFor = time; _bigColor = c; }

        // ---------------------------------------------------------------- after every step

        public void Step()
        {
            foreach (var id in Figures.Keys.Where(k => _w[k] == null).ToList()) Figures.Remove(id);
            foreach (var s in _w.Slots)
            {
                if (!Figures.TryGetValue(s.Id, out var f)) Figures[s.Id] = f = new Figure();
                f.Before = f.Fresh ? s.A.Pos : f.Now; f.Now = s.A.Pos; if (f.Fresh) f.Shown = f.Now; f.Fresh = false;
                var d = Level.Delta(f.Before, f.Now); if (d.Length > 3) { f.Before = f.Now; if (s.Mine) f.Shown = f.Now; }
                f.Run += Math.Abs(d.X); if (f.Dead) f.DeadFor += Params.Tick; if (f.Glow > 0) f.Glow -= Params.Tick * 3;
                if (s.Alive && s.A.Dodge > 0 && s.A.Dodge % 3 == 1) Add(Pic.Petal, Layer.Behind, s.A.Middle(_w.P) + new Vec(R(-0.2f, 0.2f), R(-0.5f, 0.5f)), s.A.Vel * -0.05f, 0, 0.35f, 0.4f, 0.24f, ColorOf(s.Id).Mix(White, 0.45f).Fade(0.8f));
                if (s.Alive && s.A.OnWall && _w.Time % 5 == 0) Dust(new Vec(s.A.Pos.X + s.A.Face * 0.4f, s.A.Pos.Y + 0.3f), 1);
            }
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i]; b.Age += Params.Tick; if (b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                b.Vel.Y -= b.Fall * Params.Tick; b.Vel *= 1 - b.Drag * Params.Tick; b.At += b.Vel * Params.Tick; b.Angle += b.Turn * Params.Tick; _bits[i] = b;
            }
            for (int i = _rise.Count - 1; i >= 0; i--) { var x = _rise[i]; x.Age += Params.Tick; if (x.Age > 1.1f) _rise.RemoveAt(i); else _rise[i] = x; }
            _said += Params.Tick; _time += Params.Tick; _shake = Math.Max(0, _shake - Params.Tick); _table = _w.Phase == World.Phases.Table || _w.Phase == World.Phases.Over ? Math.Min(1, _table + Params.Tick * 5) : 0;
            foreach (var a in _w.Arrows) if (!a.Stuck && !a.Loose && a.HeldAt < 0) { var c = a.Bomb ? Rgba.Hex(0xFF8A4A) : ColorOf(a.Owner); Add(Pic.Dot, Layer.Behind, a.Pos - Vec.At(a.Angle, 0.7f), new Vec(), 0, 0.2f, 0.14f, 0.14f, c.Mix(White, 0.5f).Fade(0.55f), -0.12f); if (a.Bomb && a.Age % 2 == 0) Add(Pic.Glow, Layer.Behind, a.Pos, new Vec(R(-1, 1), R(0, 2)), 0, 0.3f, 0.35f, 0.35f, Gold); }
            float frost = _w.Frost; if (frost > 0 && !_frosty) { _frosty = true; Sounds.Enqueue(Tone.Frost); Say(_t.Frost, "", 1.4f, Ice); }
            if (frost > 0 && _w.Time % 3 == 0) for (int side = -1; side <= 1; side += 2) Add(Pic.Dot, Layer.Front, new Vec(side < 0 ? frost : Level.W - frost, R(0, 24)), new Vec(-side * R(0.5f, 2), R(-0.6f, 0.4f)), 0, R(0.5f, 1.1f), 0.09f, 0.09f, Ice);
            while (_w.Events.Count > 0) Happened(_w.Events.Dequeue());
        }

        void Add(Pic pic, Layer layer, Vec at, Vec vel, float fall, float life, float w, float h, Rgba c, float grow = 0, float angle = 0, float turn = 0, float drag = 0)
        { if (_bits.Count < 500) _bits.Add(new Bit { Pic = pic, Layer = layer, At = at, Vel = vel, Fall = fall, Life = life, W = w, H = h, Tint = c, Grow = grow, Angle = angle, Turn = turn, Drag = drag }); }

        void Burst(Pic pic, Vec at, int n, float speed, float life, float size, Rgba a, Rgba b, float fall = 9)
        { for (int i = 0; i < n; i++) { var v = Vec.At(R(0, 360), speed * R(0.35f, 1)); Add(pic, Layer.Front, at, v, fall, life * R(0.6f, 1), size * R(0.7f, 1.2f), size * 0.6f, a.Mix(b, R(0, 1)), 0, R(0, 360), R(-500, 500), 2.2f); } }
        void Dust(Vec at, int n) { for (int i = 0; i < n; i++) Add(Pic.Dot, Layer.Behind, at + new Vec(R(-0.3f, 0.3f), 0.08f), new Vec(R(-1.8f, 1.8f), R(0.2f, 1.2f)), 0, R(0.2f, 0.4f), 0.2f, 0.2f, Cream.Fade(0.35f), 0.25f, 0, 0, 3); }

        void Happened(Happened e)
        {
            var c = ColorOf(e.Who); Figures.TryGetValue(e.Who, out var f); var middle = e.Pos + new Vec(0, 0.9f);
            switch (e.Kind)
            {
                case What.Shot: Sounds.Enqueue(Tone.Shot); for (int i = 0; i < 4; i++) Add(Pic.Dot, Layer.Front, e.Pos, Vec.At(e.Angle + R(-25, 25), R(2, 5)), 0, 0.2f, 0.1f, 0.1f, Cream.Fade(0.8f)); break;
                case What.Empty: Sounds.Enqueue(Tone.Empty); if (f != null) f.Glow = -1; break;
                case What.Stuck: Sounds.Enqueue(Tone.Stick); Burst(Pic.Shard, e.Pos, 4, 5, 0.35f, 0.16f, Cream, Rgba.Hex(0xB98A5A), 20); break;
                case What.Caught:
                    Sounds.Enqueue(Tone.Catch); if (f != null) f.Glow = 1;
                    Add(Pic.Ring, Layer.Front, e.Pos, new Vec(), 0, 0.38f, 1.1f, 1.1f, c.Mix(White, 0.35f), 7.5f, 0, 160); Add(Pic.Glow, Layer.Front, e.Pos, new Vec(), 0, 0.2f, 3.4f, 3.4f, White.Fade(0.9f)); Burst(Pic.Petal, e.Pos, 9, 7, 0.6f, 0.32f, c.Mix(White, 0.3f), White, 5); break;
                case What.Died:
                    Sounds.Enqueue(Tone.Hit); _shake = Math.Max(_shake, 0.15f);
                    if (f != null) { f.Dead = true; f.DeadFor = 0; f.Turn = Math.Cos(e.Angle * Math.PI / 180) < 0 ? -1 : 1; }
                    Add(Pic.Glow, Layer.Front, e.Pos, new Vec(), 0, 0.16f, 4.5f, 4.5f, White); Burst(Pic.Petal, e.Pos, 16, 9, 0.9f, 0.36f, c, c.Mix(White, 0.5f));
                    if (e.Cause == Cause.Frost) Burst(Pic.Shard, e.Pos, 14, 8, 0.8f, 0.34f, Ice, White, 14);
                    Add(Pic.Feather, Layer.Front, e.Pos + new Vec(0, 0.3f), new Vec(0, 1.1f), 0, 1.1f, 1.5f, 1.5f, c.Mix(White, 0.25f), 0.2f);
                    bool own = e.By == e.Who || _w[e.By] == null; var who = own ? e.Who : e.By; var at = own ? e.Pos : _w[e.By].A.Middle(_w.P);
                    _rise.Add(new Rise { Text = own ? "-1" : "+1", At = at + new Vec(0, 1.6f), Color = own ? Rgba.Hex(0xFF7A6A) : Gold }); break;
                case What.Bang: Sounds.Enqueue(Tone.Bang); _shake = 0.22f; Add(Pic.Glow, Layer.Front, e.Pos, new Vec(), 0, 0.28f, 7, 7, Rgba.Hex(0xFFD08A)); Add(Pic.Ring, Layer.Front, e.Pos, new Vec(), 0, 0.34f, 1.5f, 1.5f, Rgba.Hex(0xFF9A4A), 13, 0, 220); Burst(Pic.Petal, e.Pos, 22, 12, 0.7f, 0.42f, Rgba.Hex(0xE2452F), Gold); Burst(Pic.Dot, e.Pos, 10, 6, 0.8f, 0.6f, Rgba.Hex(0x5A4038, 0.6f), Rgba.Hex(0x9A7A60, 0.5f), -1); break;
                case What.Stomped: Sounds.Enqueue(Tone.Stomp); Add(Pic.Ring, Layer.Front, e.Pos, new Vec(), 0, 0.25f, 0.8f, 0.4f, White.Fade(0.8f), 5); break;
                case What.Picked: Sounds.Enqueue(Tone.Pick); for (int i = 0; i < 4; i++) Add(Pic.Dot, Layer.Front, middle + new Vec(R(-0.5f, 0.5f), R(-0.7f, 0.5f)), new Vec(0, R(1, 2.5f)), 0, 0.35f, 0.1f, 0.1f, Cream); break;
                case What.PodIn: Sounds.Enqueue(Tone.PodIn); Burst(Pic.Petal, e.Pos + new Vec(0, 0.5f), 8, 4, 0.7f, 0.26f, Rgba.Hex(0x9BDB6A), Gold, 3); Add(Pic.Glow, Layer.Behind, e.Pos + new Vec(0, 0.5f), new Vec(), 0, 0.5f, 3.5f, 3.5f, Gold); break;
                case What.PodOpen: Sounds.Enqueue(Tone.PodOpen); Burst(Pic.Shard, e.Pos + new Vec(0, 0.5f), 12, 8, 0.7f, 0.38f, Rgba.Hex(0xE79A3C), Rgba.Hex(0xF8C864), 16); Add(Pic.Glow, Layer.Front, e.Pos + new Vec(0, 0.5f), new Vec(), 0, 0.25f, 3.5f, 3.5f, Gold); _rise.Add(new Rise { Text = _t.Found(e.Seed), At = e.Pos + new Vec(0, 1.5f), Color = Cream }); break;
                case What.ShieldGone: Sounds.Enqueue(Tone.Shield); Burst(Pic.Petal, middle, 16, 9, 0.7f, 0.4f, Rgba.Hex(0x8FDB62), Rgba.Hex(0xD8FFB0)); break;
                case What.Jumped: if (IsOwn(e.Who)) Sounds.Enqueue(Tone.Jump); Dust(e.Pos, 4); break;
                case What.Landed: if (IsOwn(e.Who)) Sounds.Enqueue(Tone.Land); Dust(e.Pos, 5); break;
                case What.Dodged: Sounds.Enqueue(Tone.Dodge); Dust(e.Pos, 3); break;
                case What.RoundBegins:
                    _bits.Clear(); _rise.Clear(); _frosty = false; foreach (var x in Figures) { x.Value.Dead = false; x.Value.DeadFor = 0; x.Value.Fresh = true; x.Value.Glow = 0; if (_w[x.Key] != null) x.Value.ScoreBefore = _w[x.Key].Score; }
                    Say(_t.House(_w.Level.Name), _w.LastRound ? _t.LastRound : _t.Round(_w.Round), 1.5f, Cream); break;
                case What.Fight: Sounds.Enqueue(Tone.Go); Say(_t.Go, "", 0.6f, Gold); break;
                case What.RoundEnds: Sounds.Enqueue(Tone.End); var last = _w.Slots.FirstOrDefault(s => s.Alive); if (last == null) Say(_t.Nobody, "", 1.2f, Cream); else Say(_t.Stands(NameOf(last.Id)), "", 1.2f, ColorOf(last.Id).Mix(White, View.Lighten(ColorOf(last.Id)))); break;
            }
        }
        bool IsOwn(short id) => People.TryGetValue(id, out var p) && p.Own;

        // ---------------------------------------------------------------- every picture

        void Put(Pic pic, Layer layer, Vec at, float w, float h, Rgba c, float angle = 0, bool flip = false)
        {
            var p = new Piece { Pic = pic, Layer = layer, At = at, W = w, H = h, Tint = c, Angle = angle, Flip = flip }; Pieces.Add(p); if (layer > Layer.Front) return;
            // what sticks out on one side comes in on the other
            float r = Math.Max(w, h) / 2, x = at.X < r ? Level.W : at.X > Level.W - r ? -Level.W : 0, y = at.Y < r ? Level.H : at.Y > Level.H - r ? -Level.H : 0;
            if (x != 0) { p.At = at + new Vec(x, 0); Pieces.Add(p); } if (y != 0) { p.At = at + new Vec(0, y); Pieces.Add(p); } if (x != 0 && y != 0) { p.At = at + new Vec(x, y); Pieces.Add(p); }
        }
        void Write(string text, Layer layer, Vec at, float size, Rgba c, sbyte align = 0) => Words.Add(new Word { Text = text, Layer = layer, At = at, Size = size, Color = c, Align = align });

        /// <summary>part: how far it is to the next step, 0 to 1. seconds: since the last picture.</summary>
        public void Frame(float part, float seconds)
        {
            Pieces.Clear(); Words.Clear(); var p = _w.P; bool names = _w.Phase == World.Phases.Intro;
            float sh = _shake > 0 ? 0.25f * _shake / 0.15f : 0; Shake = new Vec((float)Math.Sin(_time * 190) * sh, (float)Math.Cos(_time * 157) * sh); if (sh > 0.25f) Shake *= 0.25f / sh;

            foreach (var pod in _w.Pods) { float g = Math.Min(1, pod.Age / 14f), bob = (float)Math.Sin(_time * 3 + pod.Key) * 0.04f; Put(Pic.Glow, Layer.Behind, pod.Pos + new Vec(0, 0.55f), 2.8f, 2.8f, Gold.Fade(0.4f + 0.12f * (float)Math.Sin(_time * 4))); Put(Pic.Pod, Layer.Behind, pod.Pos + new Vec(0, 0.65f * g + bob), 1.4f * g * (1 - bob), 1.5f * g * (1 + bob), White); }

            foreach (var a in _w.Arrows)
            {
                var at = Level.Wrap(a.Before + Level.Delta(a.Before, a.Pos) * (a.Stuck ? 1 : part)); float turn = a.Angle; if (a.Stuck && a.StuckFor < 14) turn += (float)Math.Sin(a.StuckFor * 1.6f) * 7 * (1 - a.StuckFor / 14f);
                var middle = at - Vec.At(turn, a.Stuck ? 0.42f : 0.6f); var layer = a.Stuck ? Layer.Behind : Layer.Front;
                if (a.Stuck) Put(Pic.Glow, layer, middle, 1.5f, 1.1f, White.Fade(0.22f + 0.08f * (float)Math.Sin(_time * 5 + a.Key)));
                Put(a.Bomb ? Pic.Seedling : Pic.Arrow, layer, middle, 1.3f, 0.4f, White, turn); Put(Pic.Fletch, layer, middle, 1.3f, 0.4f, a.Stuck || a.Loose ? Cream : ColorOf(a.Owner).Mix(White, 0.15f), turn);
            }

            int best = _w.Slots.Count == 0 ? 0 : _w.Slots.Max(s => s.Score); bool alone = best > 0 && _w.Slots.Count(s => s.Score == best) == 1;
            foreach (var s in _w.Slots)
            {
                if (!Figures.TryGetValue(s.Id, out var f)) continue;
                f.Visible = s.Alive || f.Dead && f.DeadFor < 0.6f; var c = ColorOf(s.Id);
                if (s.Alive)
                {
                    var want = Level.Wrap(f.Before + Level.Delta(f.Before, f.Now) * part); var way = Level.Delta(f.Shown, want);
                    f.Shown = s.Mine || way.Length > 3.5f ? want : Level.Wrap(f.Shown + way * (1 - (float)Math.Exp(-26 * seconds)));
                }
                else if (f.Dead && f.DeadFor < 0.6f) { float t = f.DeadFor; f.Shown = s.DiedAt + new Vec(f.Turn * 7 * t, -0.8f + 9 * t - 17 * t * t); continue; }
                if (!s.Alive) continue;

                float high = s.A.Height(p); var feet = f.Shown; var mid = feet + new Vec(0, high / 2);
                if (IsOwn(s.Id)) Put(Pic.Glow, Layer.Behind, mid, 3.0f, 3.2f, c.Mix(White, 0.45f).Fade(0.5f));
                if (s.A.Dodge > 0) Put(Pic.Ring, Layer.Front, mid, 2.5f, 2.5f, c.Mix(White, 0.55f).Fade(0.6f), s.A.Dodge * 14);
                if (s.Shield) Put(Pic.Shield, Layer.Front, mid, 2.7f, 2.7f, White.Fade(0.92f), _time * 35);
                if (f.Glow > 0) Put(Pic.Glow, Layer.Front, mid, 3, 3, White.Fade(f.Glow * 0.5f));
                if (s.A.Aim)
                {
                    float dir = s.A.AimDir * 45; var hand = feet + new Vec(0, high * Poses.Shoulder) + Vec.At(dir, 0.72f); Put(Pic.Bow, Layer.Front, hand - Vec.At(dir, 0.15f), 0.9f, 1.6f, White, dir);
                    if (s.Quiver > 0) { Put(s.Bombs > 0 ? Pic.Seedling : Pic.Arrow, Layer.Front, hand + Vec.At(dir, 0.12f), 1.3f, 0.4f, White, dir); Put(Pic.Fletch, Layer.Front, hand + Vec.At(dir, 0.12f), 1.3f, 0.4f, c, dir); }
                    if (IsOwn(s.Id)) for (int i = 1; i <= 4; i++) Put(Pic.Dot, Layer.Front, hand + Vec.At(dir, 0.9f + i * 0.55f), 0.13f, 0.13f, White.Fade(0.75f - i * 0.14f));
                }

                // over the head: arrows, name, wreath
                if (feet.Y > Level.H - 3) f.Low = true; else if (feet.Y < Level.H - 4) f.Low = false; float y = f.Low ? feet.Y - 0.65f : feet.Y + 1.8f + 0.65f; int n = s.Quiver, show = Math.Min(n, 10); float gap = show > 6 ? 0.3f : 0.4f, x0 = feet.X - (show - 1) * gap / 2;
                if (n == 0) { float blink = f.Glow < 0 ? 1 : 0.45f; Put(Pic.Arrow, Layer.Front, new Vec(feet.X, y), 0.95f, 0.3f, Rgba.Hex(0x30343C).Fade(blink), 90); if (f.Glow < 0) f.Glow = Math.Min(0, f.Glow + seconds * 3); }
                for (int i = 0; i < show; i++) Put(i < s.Bombs ? Pic.Seedling : Pic.Arrow, Layer.Front, new Vec(x0 + i * gap, y), 0.95f, 0.42f, White, 90);
                if (alone && s.Score == best) Put(Pic.Wreath, Layer.Front, new Vec(feet.X, feet.Y + (high < 1.2f ? 1.25f : 1.8f) + 0.02f), 1.05f, 0.6f, White);
                var name = new Word { Text = NameOf(s.Id), Layer = Layer.Front, At = new Vec(feet.X, y + (f.Low ? -0.95f : 0.95f)), Size = names || IsOwn(s.Id) ? 1f : 0.85f, Color = c.Mix(White, View.Lighten(c)) }; name.At = View.Inside(name); _names.Add(name);
                if (names && IsOwn(s.Id)) Put(Pic.Shard, Layer.Front, new Vec(feet.X, (f.Low ? feet.Y + 1.8f : y + 1.45f) + 0.5f + 0.15f * (float)Math.Sin(_time * 9)), 0.9f, 0.7f, c.Mix(White, 0.2f), -90);
            }

            View.Stack(_names); Words.AddRange(_names); _names.Clear();

            foreach (var b in _bits)
            {
                float t = b.Age / b.Life, grow = 1 + 0; float w = Math.Max(0.02f, b.W + b.Grow * b.Age * grow), h = Math.Max(0.02f, b.H + b.Grow * b.Age * (b.H / b.W));
                var at = Level.Wrap(b.At + b.Vel * (part * Params.Tick)); Put(b.Pic, b.Layer, at, w, h, b.Tint.Fade(b.Pic == Pic.Feather ? Math.Min(1, (1 - t) * 3) : 1 - t * t), b.Angle);
            }
            foreach (var x in _rise) { var up = new Word { Text = x.Text, At = x.At + new Vec(0, 1.3f * (1 - (float)Math.Exp(-3 * x.Age))), Size = 1.1f }; Write(x.Text, Layer.Front, View.Inside(up), up.Size, x.Color.Fade(Math.Min(1, (1.1f - x.Age) * 3))); }

            float ice = _w.Frost; if (ice <= 0 && _w.Phase == World.Phases.Fight) { float warn = _w.Time * Params.Tick - p[P.FrostFrom] + 2; if (warn > 0) ice = Math.Min(0.35f, warn * 0.2f); }
            if (ice > 0) { Put(Pic.Frost, Layer.Frost, new Vec(ice - 10.5f, 12), 22, 24, White); Put(Pic.Frost, Layer.Frost, new Vec(Level.W - ice + 10.5f, 12), 22, 24, White, 0, true); }

            foreach (int side in new[] { -1, 1 }) { Put(Pic.White, Layer.Cover, new Vec(21 + side * 41, 12), 40, 64, Night); Put(Pic.White, Layer.Cover, new Vec(21, 12 + side * 32), 122, 40, Night); Put(Pic.White, Layer.Cover, new Vec(21 + side * 21.04f, 12), 0.08f, 24.1f, Rgba.Hex(0x4E7D78)); Put(Pic.White, Layer.Cover, new Vec(21, 12 + side * 12.04f), 42.1f, 0.08f, Rgba.Hex(0x4E7D78)); }

            if (_table > 0) Table(best);
            else if (_said < _sayFor + 0.25f)
            {
                float a = Math.Min(1, _said * 8) * M.Clamp((_sayFor + 0.25f - _said) * 4, 0, 1), size = 2.3f + 0.7f * (float)Math.Exp(-_said * 14), y = 15.5f;
                Put(Pic.Glow, Layer.Panel, new Vec(21, y), 34, 7, Night.Fade(0.75f * a)); Write(_big, Layer.Panel, new Vec(21, y + (_small == "" ? 0 : 0.5f)), size, _bigColor.Fade(a)); if (_small != "") Write(_small, Layer.Panel, new Vec(21, y - 1.35f), 1.1f, White.Fade(a * 0.9f));
            }
        }

        void Table(int best)
        {
            var all = _w.Slots.OrderByDescending(s => s.Score).ThenBy(s => s.Id).ToList(); int n = all.Count; bool over = _w.Phase == World.Phases.Over; float a = _table, row = n > 6 ? 1.3f : 1.55f, h = n * row + 3.1f, top = 12 + h / 2;
            Put(Pic.White, Layer.Panel, new Vec(21, 12), 17.3f, h + 0.3f, Rgba.Hex(0x5FA08F).Fade(a)); Put(Pic.White, Layer.Panel, new Vec(21, 12), 17, h, Rgba.Hex(0x101B2B, 0.95f).Fade(a));
            string title = !over ? _w.LastRound ? _t.LastRound : _t.Points : all.Count(s => s.Score == best) > 1 || n == 0 ? _t.Draw : _t.Wins(NameOf(all[0].Id));
            Write(title, Layer.Panel, new Vec(21, top - 1.2f), over ? 1.6f : 1.3f, Gold.Fade(a));
            for (int i = 0; i < n; i++)
            {
                var s = all[i]; float y = top - 2.6f - (i + 0.5f) * row; var c = ColorOf(s.Id); int plus = s.Score - (Figures.TryGetValue(s.Id, out var f) ? f.ScoreBefore : s.Score);
                Put(Pic.White, Layer.Panel, new Vec(21, y), 16.2f, row - 0.14f, c.Lit(0.6f).Fade((IsOwn(s.Id) ? 0.6f : 0.32f) * a)); Put(Pic.White, Layer.Panel, new Vec(13.1f, y), 0.4f, row - 0.14f, c.Fade(a));
                Write(NameOf(s.Id), Layer.Panel, new Vec(13.7f, y), row * 0.58f, White.Fade(a), -1); Write(s.Score.ToString(), Layer.Panel, new Vec(28.7f, y), row * 0.68f, Gold.Fade(a), 1);
                if (plus != 0) Write((plus > 0 ? "+" : "") + plus, Layer.Panel, new Vec(26.6f, y), row * 0.5f, (plus > 0 ? Rgba.Hex(0xA8F08A) : Rgba.Hex(0xFF8A7A)).Fade(a), 1);
                if (s.Score == best && best > 0) Put(Pic.Wreath, Layer.Panel, new Vec(24.2f, y), 1.1f, 0.64f, White.Fade(a));
            }
        }
    }
}
