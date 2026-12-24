using System;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>A handful of shards that fly apart, shrink and disappear.</summary>
    sealed class Burst : MonoBehaviour
    {
        const float Life = 0.9f;
        Vector3[] _vel;
        float _age, _size;

        public static void Spawn(Transform parent, Vector3 pos, Color color, int count, float speed)
        {
            var root = Visuals.Group(parent, "Splitter");
            root.localPosition = pos;
            var b = root.gameObject.AddComponent<Burst>();
            b._vel = new Vector3[count];
            b._size = Mathf.Clamp(speed / 40f, 0.2f, 0.45f);
            for (int i = 0; i < count; i++)
            {
                var dir = UnityEngine.Random.insideUnitSphere; dir.z = -Mathf.Abs(dir.z) * 0.5f;
                b._vel[i] = dir.normalized * speed * UnityEngine.Random.Range(0.35f, 1f);
                Visuals.Shape(root, PrimitiveType.Cube, Vector3.zero, Vector3.one * b._size, Color.Lerp(color, Color.white, UnityEngine.Random.value * 0.35f), 0, true);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_age > Life) { Destroy(gameObject); return; }
            for (int i = 0; i < _vel.Length; i++)
            {
                var t = transform.GetChild(i);
                _vel[i] += Vector3.down * 18f * dt;
                t.localPosition += _vel[i] * dt;
                t.Rotate(420f * dt, 300f * dt, 0);
                t.localScale = Vector3.one * (_size * (1f - _age / Life));
            }
        }
    }

    /// <summary>All sounds are computed, nothing is loaded. They go through the game's own sound system, so its volume sliders apply.</summary>
    static class Sounds
    {
        const int Rate = 44100;
        static AudioClip _ball, _pad, _ram, _goal, _kickoff;
        static readonly System.Random Rnd = new System.Random(3);

        static AudioClip Make(string name, float seconds, Func<float, float> wave)
        {
            int n = (int)(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float fade = Mathf.Min(1f, (n - i) / (0.02f * Rate));
                data[i] = Mathf.Clamp(wave(i / (float)Rate) * fade, -1f, 1f);
            }
            var clip = AudioClip.Create("Sideswipe " + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float cycles) => Mathf.Sin(cycles * 2f * Mathf.PI);
        static float Noise() => (float)Rnd.NextDouble() * 2f - 1f;

        /// The game has a limited number of sound channels. With eight cars the same sound would otherwise use them all up.
        const float SameSoundPause = 0.08f;
        static readonly System.Collections.Generic.Dictionary<AudioClip, float> LastPlayed = new System.Collections.Generic.Dictionary<AudioClip, float>();

        static void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (LastPlayed.TryGetValue(clip, out float last) && Mathf.Abs(Time.unscaledTime - last) < SameSoundPause) return;
            LastPlayed[clip] = Time.unscaledTime;
            try { AudioSystem.PlayOneShot(clip, volume, 0f, pitch); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }

        public static void Ball(float force)
        {
            if (_ball == null) _ball = Make("Ball", 0.22f, t => Sin(150f * t - 160f * t * t) * Mathf.Exp(-16f * t) + Noise() * 0.35f * Mathf.Exp(-90f * t));
            Play(_ball, 0.25f + 0.6f * force, 0.9f + 0.3f * force);
        }

        public static void Pad()
        {
            if (_pad == null) _pad = Make("Pad", 0.3f, t => 0.5f * Sin((t < 0.09f ? 660f : 990f) * t) * Mathf.Exp(-7f * t));
            Play(_pad, 0.6f);
        }

        public static void Ram()
        {
            if (_ram == null) _ram = Make("Rammen", 0.35f, t => Noise() * 0.6f * Mathf.Exp(-14f * t) + 0.7f * Sin(80f * t) * Mathf.Exp(-9f * t));
            Play(_ram, 0.8f);
        }

        public static void Goal()
        {
            if (_goal == null) _goal = Make("Tor", 1.4f, t =>
                Noise() * 0.5f * Mathf.Exp(-5f * t) + 0.7f * Sin(70f * t - 18f * t * t) * Mathf.Exp(-3f * t)
                + 0.22f * (Sin(523f * t) + Sin(659f * t) + Sin(784f * t)) * Mathf.Clamp01((t - 0.15f) * 8f) * Mathf.Exp(-2.2f * t));
            Play(_goal, 1f);
        }

        public static void Kickoff()
        {
            if (_kickoff == null) _kickoff = Make("Anstoss", 0.45f, t => 0.35f * Sin(2100f * t + 3f * Sin(38f * t)) * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.45f - t) * 12f));
            Play(_kickoff, 0.5f);
        }
    }
}
