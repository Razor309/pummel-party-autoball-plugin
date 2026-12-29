using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Sideswipe
{
    /// <summary>All small effects: sparks, smoke, rings, flames, confetti. Two meshes that are filled anew every frame.
    /// The camera always looks straight ahead, so the pictures simply lie in the picture plane.</summary>
    sealed class Fx : MonoBehaviour
    {
        struct Bit
        {
            public Vector3 Pos, Vel;
            public float Age, Life, From, To, Turn, Spin, Fall, Drag, Stretch;
            public Color A, B;
            public Tile Tile;
        }

        sealed class Layer
        {
            public readonly List<Bit> Bits = new List<Bit>();
            public Mesh Mesh;
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Vector2> Uv = new List<Vector2>(); public readonly List<Color> C = new List<Color>(); public readonly List<int> T = new List<int>();
        }

        const int Most = 1400;
        readonly Layer _bright = new Layer(), _cover = new Layer();

        public static Fx Create(Transform root)
        {
            var fx = Visuals.Group(root, "Effekte").gameObject.AddComponent<Fx>();
            fx.Setup(fx._cover, Art.Blend(Art.Atlas), 1); fx.Setup(fx._bright, Art.Add(Art.Atlas), 2);
            return fx;
        }

        void Setup(Layer l, Material m, int order)
        {
            var t = Visuals.Group(transform, "Ebene");
            l.Mesh = Art.Keep(new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }); l.Mesh.MarkDynamic();
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = l.Mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Add(Layer l, Bit b) { if (l.Bits.Count < Most) l.Bits.Add(b); }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (var l in new[] { _cover, _bright })
            {
                l.V.Clear(); l.Uv.Clear(); l.C.Clear(); l.T.Clear();
                for (int i = l.Bits.Count - 1; i >= 0; i--)
                {
                    var b = l.Bits[i];
                    b.Age += dt;
                    if (b.Age >= b.Life) { l.Bits[i] = l.Bits[l.Bits.Count - 1]; l.Bits.RemoveAt(l.Bits.Count - 1); continue; }
                    b.Vel += Vector3.down * (b.Fall * dt); b.Vel *= Mathf.Exp(-b.Drag * dt); b.Pos += b.Vel * dt; b.Turn += b.Spin * dt;
                    l.Bits[i] = b;
                    float f = b.Age / b.Life, size = Mathf.Lerp(b.From, b.To, 1 - (1 - f) * (1 - f)) / 2, sx = size, sy = size;
                    float a = b.Turn;
                    if (b.Stretch > 0) { a = Mathf.Atan2(b.Vel.y, b.Vel.x); sx = size * (1 + b.Vel.magnitude * b.Stretch); }
                    if (b.Tile == Tile.Paper) sy *= Mathf.Cos(b.Turn * 1.7f + i);
                    Vector3 x = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * sx, y = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0) * sy;
                    int s = l.V.Count;
                    l.V.Add(b.Pos - x - y); l.V.Add(b.Pos - x + y); l.V.Add(b.Pos + x + y); l.V.Add(b.Pos + x - y);
                    float u = ((int)b.Tile % 4) / 4f, v = ((int)b.Tile / 4) / 2f; const float e = 0.004f;
                    l.Uv.Add(new Vector2(u + e, v + e)); l.Uv.Add(new Vector2(u + e, v + 0.5f - e)); l.Uv.Add(new Vector2(u + 0.25f - e, v + 0.5f - e)); l.Uv.Add(new Vector2(u + 0.25f - e, v + e));
                    var c = Color.Lerp(b.A, b.B, f); for (int k = 0; k < 4; k++) l.C.Add(c);
                    l.T.Add(s); l.T.Add(s + 1); l.T.Add(s + 2); l.T.Add(s); l.T.Add(s + 2); l.T.Add(s + 3);
                }
                l.Mesh.Clear();
                l.Mesh.SetVertices(l.V); l.Mesh.SetUVs(0, l.Uv); l.Mesh.SetColors(l.C); l.Mesh.SetTriangles(l.T, 0);
                l.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 500);
            }
        }

        static Color Fade(Color c, float a = 0) => new Color(c.r, c.g, c.b, a);
        static Vector3 Dir(float angle, float z = 0) => new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), z);

        public void Glow(Vector3 at, Color c, float size, float life) => Add(_bright, new Bit { Pos = at, Life = life, From = size, To = size * 1.3f, A = c, B = Fade(c), Tile = Tile.Glow });
        public void Flare(Vector3 at, Color c, float size, float life) => Add(_bright, new Bit { Pos = at, Life = life, From = size, To = size * 0.3f, A = c, B = Fade(c), Tile = Tile.Flare, Turn = Random.value * 0.6f, Spin = 1.5f });
        public void Ring(Vector3 at, Color c, float from, float to, float life) => Add(_bright, new Bit { Pos = at, Life = life, From = from, To = to, A = c, B = Fade(c), Tile = Tile.Ring });

        public void Sparks(Vector3 at, Color c, int count, float speed, float size, Vector2 dir = default, float life = 0.45f)
        {
            float middle = Mathf.Atan2(dir.y, dir.x), spread = dir == Vector2.zero ? Mathf.PI : 0.9f;
            for (int i = 0; i < count; i++)
                Add(_bright, new Bit
                {
                    Pos = at, Vel = Dir(middle + Random.Range(-spread, spread), Random.Range(-0.4f, 0.1f)) * speed * Random.Range(0.3f, 1f), Life = life * Random.Range(0.5f, 1.2f),
                    From = size, To = size * 0.2f, Fall = 9, Drag = 1.5f, Stretch = 0.22f, A = Color.Lerp(c, Color.white, Random.value * 0.6f), B = Fade(c), Tile = Tile.Spark
                });
        }

        public void Smoke(Vector3 at, Color c, int count, float speed, float size, Vector2 drift = default)
        {
            for (int i = 0; i < count; i++)
                Add(_cover, new Bit
                {
                    Pos = at + (Vector3)(Random.insideUnitCircle * size * 0.3f), Vel = Dir(Random.value * 6.28f) * speed * Random.value + (Vector3)drift, Life = Random.Range(0.35f, 0.75f),
                    From = size * 0.5f, To = size * Random.Range(1.2f, 2f), Drag = 3, Turn = Random.value * 6, Spin = Random.Range(-1f, 1f), A = c, B = Fade(c), Tile = Tile.Smoke
                });
        }

        /// Balls of fire that turn into dark smoke.
        public void Fire(Vector3 at, float size)
        {
            for (int i = 0; i < 70; i++)
            {
                bool hot = i < 20; Vector2 d = Random.insideUnitCircle;
                Color a = hot ? Color.Lerp(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.6f, 0.15f), Random.value) : new Color(0.55f, 0.18f, 0.05f), b = hot ? new Color(0.9f, 0.3f, 0.05f) : new Color(0.13f, 0.055f, 0.04f);
                Add(_cover, new Bit
                {
                    Pos = at + (Vector3)(d * size * 0.22f) + Vector3.back * (hot ? 0.3f : 0), Vel = (Vector3)(d * size * (hot ? Random.Range(0.8f, 2.2f) : Random.Range(0.3f, 1.15f))) + Vector3.up * size * 0.2f, Life = hot ? Random.Range(0.3f, 0.6f) : Random.Range(1.1f, 2f),
                    From = size * 0.2f, To = size * (hot ? Random.Range(0.35f, 0.6f) : Random.Range(0.26f, 0.4f)), Drag = 3.5f, Fall = -0.8f, Turn = Random.value * 6, Spin = Random.Range(-1.2f, 1.2f), A = a, B = Fade(b), Tile = Tile.Smoke
                });
            }
        }

        public void Confetti(Vector3 at, Color team, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Color c = Random.value < 0.6f ? team : Color.HSVToRGB(Random.value, 0.7f, 1f);
                Add(_cover, new Bit
                {
                    Pos = at, Vel = Dir(Random.value * 6.28f, Random.Range(-0.6f, 0.2f)) * Random.Range(3f, 15f) + Vector3.up * 5, Life = Random.Range(1.2f, 2.6f), From = 0.2f, To = 0.16f,
                    Fall = 5, Drag = 1.8f, Turn = Random.value * 6, Spin = Random.Range(-7f, 7f), A = c, B = Fade(c, 0.6f), Tile = Tile.Paper
                });
            }
        }

        /// One frame of a boost flame. back = direction in which it blows.
        public void Flame(Vector3 at, Vector2 back, Vector2 carSpeed, Color team, float size, ref float due)
        {
            due += Time.deltaTime * 110;
            for (; due >= 1; due -= 1)
            {
                bool core = Random.value < 0.5f; Vector2 side = new Vector2(-back.y, back.x) * Random.Range(-1f, 1f);
                Add(_bright, new Bit
                {
                    Pos = at - (Vector3)(carSpeed * Time.deltaTime * Random.value), Vel = back * Random.Range(4f, 7f) * size + side * 0.9f * size + carSpeed * 0.35f, Life = core ? 0.11f : Random.Range(0.16f, 0.3f),
                    From = size * (core ? 0.42f : 0.5f), To = size * (core ? 0.2f : 0.1f), Drag = 2, A = core ? new Color(1f, 0.95f, 0.75f) : Color.Lerp(new Color(1f, 0.55f, 0.1f), team, 0.45f), B = Fade(core ? new Color(1, 0.6f, 0.1f) : team), Tile = Tile.Glow
                });
                if (Random.value < 0.12f) Smoke(at + (Vector3)(back * size * 0.7f), new Color(0.75f, 0.77f, 0.85f, 0.16f), 1, 0.4f, size * 0.5f, back);
            }
        }

        public void Clear() { _bright.Bits.Clear(); _cover.Bits.Clear(); }
    }

    /// <summary>All sounds are computed, nothing is loaded. They go through the game's own sound system, so its volume sliders apply.</summary>
    static class Sounds
    {
        const int Rate = 44100;
        static readonly System.Random Rnd = new System.Random(3);
        static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();

        static float Sin(float cycles) => Mathf.Sin(cycles * 2f * Mathf.PI);
        static float Noise() => (float)Rnd.NextDouble() * 2f - 1f;

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float fade = Mathf.Min(1f, (n - i) / (0.02f * Rate));
                data[i] = Mathf.Clamp(wave(i / (float)Rate) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create("Autoball " + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// The game has a limited number of sound channels. With eight cars the same sound would otherwise use them all up.
        static void Play(string name, float volume, float pitch, float pause, float seconds, Func<float, float> wave)
        {
            if (LastPlayed.TryGetValue(name, out float last) && Mathf.Abs(Time.unscaledTime - last) < pause) return;
            LastPlayed[name] = Time.unscaledTime;
            if (!Clips.TryGetValue(name, out var clip) || clip == null) Clips[name] = clip = Make(name, seconds, wave);
            try { AudioSystem.PlayOneShot(clip, volume, 0f, pitch); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }

        public static void Ball(float force) => Play("Ball", 0.2f + 0.6f * force, 0.9f + 0.3f * force, 0.08f, 0.22f, t => Sin(150f * t - 160f * t * t) * Mathf.Exp(-16f * t) + Noise() * 0.35f * Mathf.Exp(-90f * t));
        public static void Pad() => Play("Kugel", 0.6f, 1, 0.08f, 0.3f, t => 0.5f * Sin((t < 0.09f ? 660f : 990f) * t) * Mathf.Exp(-7f * t));
        public static void Ram() => Play("Rammen", 0.8f, 1, 0.08f, 0.35f, t => Noise() * 0.6f * Mathf.Exp(-14f * t) + 0.7f * Sin(80f * t) * Mathf.Exp(-9f * t));
        public static void Land(float force) => Play("Landen", 0.12f + 0.25f * force, 1, 0.1f, 0.12f, t => 0.8f * Sin(95f * t) * Mathf.Exp(-34f * t) + Noise() * 0.15f * Mathf.Exp(-60f * t));
        public static void Flip() => Play("Flip", 0.3f, 1, 0.08f, 0.22f, t => Noise() * 0.5f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.2f)) * Sin(420f * t + 900f * t * t));
        public static void Roll() => Play("Rolle", 0.18f, 1, 0.12f, 0.12f, t => Noise() * 0.4f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.12f)));
        public static void Reset() => Play("Reset", 0.55f, 1, 0.08f, 0.4f, t => 0.35f * (Sin(1320f * t) + 0.7f * Sin(1980f * t) * Mathf.Clamp01(t * 20 - 1)) * Mathf.Exp(-8f * t));
        public static void Boost() => Play("Boost", 0.16f, 1, 0.19f, 0.3f, t => Noise() * 0.55f * Mathf.Clamp01(t * 14) * Mathf.Clamp01((0.3f - t) * 9) + 0.25f * Sin(58f * t) * Mathf.Clamp01(t * 14) * Mathf.Clamp01((0.3f - t) * 9));

        public static void Shot(Core.Shot s)
        {
            float pitch = s == Core.Shot.Purple ? 0.8f : s == Core.Shot.Gold ? 1.25f : s == Core.Shot.White ? 1.1f : 1f;
            Play("Schuss " + s, 0.9f, 1, 0.08f, 0.6f, t =>
                0.7f * Sin(120f * pitch * t - 70f * t * t) * Mathf.Exp(-9f * t) + Noise() * 0.4f * Mathf.Exp(-24f * t)
                + 0.28f * (Sin(523f * pitch * t) + Sin(784f * pitch * t) * 0.7f) * Mathf.Exp(-6f * t));
        }

        public static void Goal()
        {
            Play("Tor", 1f, 1, 0.08f, 1.4f, t =>
                Noise() * 0.5f * Mathf.Exp(-5f * t) + 0.7f * Sin(70f * t - 18f * t * t) * Mathf.Exp(-3f * t)
                + 0.22f * (Sin(523f * t) + Sin(659f * t) + Sin(784f * t)) * Mathf.Clamp01((t - 0.15f) * 8f) * Mathf.Exp(-2.2f * t));
            Cheer();
        }

        static void Cheer()
        {
            float low = 0, band = 0;                       // cheering: noise with only its middle frequencies left
            Play("Jubel", 0.45f, 1, 0.08f, 2.4f, t =>
            {
                low += 0.13f * (Noise() - low); band += 0.03f * (low - band);
                return (low - band) * 1.6f * Mathf.Clamp01(t * 5) * Mathf.Clamp01((2.4f - t) * 0.8f) * (0.8f + 0.2f * Sin(5.3f * t));
            });
        }

        // ---- hoops

        /// One beat per second of the countdown, the last one is louder and higher.
        public static void Tick(bool go) => Play(go ? "Los" : "Zaehler", go ? 0.8f : 0.55f, 1, 0.08f, go ? 0.7f : 0.35f, t =>
            0.6f * Sin(92f * t - 30f * t * t) * Mathf.Exp(-11f * t) + (go ? 0.3f : 0.2f) * (Sin((go ? 880f : 587f) * t) + 0.4f * Sin((go ? 1760f : 1174f) * t)) * Mathf.Exp((go ? -5f : -12f) * t));

        /// Ball against the ring: struck metal, its overtones do not fit together.
        public static void Rim(float force) => Play("Ring", 0.35f + 0.55f * force, 0.95f + 0.1f * force, 0.08f, 0.8f, t =>
            0.4f * Sin(293f * t) * Mathf.Exp(-6f * t) + 0.28f * Sin(811f * t) * Mathf.Exp(-9f * t) + 0.16f * Sin(1583f * t) * Mathf.Exp(-14f * t) + Noise() * 0.25f * Mathf.Exp(-120f * t));

        /// Ball against the backboard: a dull knock with a short rattle.
        public static void Backboard(float force) => Play("Brett", 0.3f + 0.6f * force, 1, 0.08f, 0.3f, t =>
            0.7f * Sin(185f * t - 90f * t * t) * Mathf.Exp(-22f * t) + 0.22f * Sin(472f * t) * Mathf.Exp(-30f * t) + Noise() * 0.12f * Mathf.Exp(-18f * t) * (0.5f + 0.5f * Sin(41f * t)));

        /// Ball through the net.
        public static void Swish()
        {
            float low = 0, band = 0;
            Play("Netz", 0.75f, 1, 0.08f, 0.4f, t =>
            {
                low += 0.5f * (Noise() - low); band += 0.12f * (low - band);
                return (low - band) * 1.5f * Mathf.Clamp01(t * 40) * Mathf.Exp(-9f * t);
            });
        }

        /// Bang, then the horn of the hall and the cheering.
        public static void Basket()
        {
            Play("Korb", 1f, 1, 0.08f, 1.1f, t => Noise() * 0.55f * Mathf.Exp(-6f * t) + 0.8f * Sin(64f * t - 14f * t * t) * Mathf.Exp(-3.5f * t));
            float Reed(float f, float t) { float x = Mathf.Repeat(f * t, 1); return (x < 0.5f ? 4 * x - 1 : 3 - 4 * x) + 0.35f * Sin(3 * f * t) + 0.2f * Sin(5 * f * t); }
            Play("Hupe", 0.5f, 1, 0.08f, 1.5f, t => 0.2f * (Reed(208f, t) + Reed(311f * (1 + 0.002f * Sin(5f * t)), t) + 0.8f * Reed(415f, t)) * Mathf.Clamp01((t - 0.12f) * 14f) * Mathf.Clamp01((1.5f - t) * 5f));
            Cheer();
        }

        public static void Save() => Play("Gehalten", 0.5f, 1, 0.3f, 0.45f, t => 0.3f * (Sin(440f * t) + Sin(t < 0.1f ? 554f * t : 740f * t)) * Mathf.Exp(-6f * t));

        public static void Kickoff() => Play("Anstoss", 0.5f, 1, 0.08f, 0.45f, t => 0.35f * Sin(2100f * t + 3f * Sin(38f * t)) * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.45f - t) * 12f));
    }
}
