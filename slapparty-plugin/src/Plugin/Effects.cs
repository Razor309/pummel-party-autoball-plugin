using System;
using UnityEngine;

namespace SlapParty
{
    /// <summary>All sounds are computed, nothing is loaded. They go through the game's own sound system, so its volume sliders apply.</summary>
    static class Sounds
    {
        const int Rate = 44100;
        static AudioClip _swing, _slap, _hard, _block, _grab, _out;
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
            var clip = AudioClip.Create("Slap Party " + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sin(float cycles) => Mathf.Sin(cycles * 2f * Mathf.PI);
        static float Noise() => (float)Rnd.NextDouble() * 2f - 1f;

        /// The game has a limited number of sound channels. With eight fighters the same sound would otherwise use them all up.
        const float SameSoundPause = 0.08f;
        static readonly System.Collections.Generic.Dictionary<AudioClip, float> LastPlayed = new System.Collections.Generic.Dictionary<AudioClip, float>();

        static void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (LastPlayed.TryGetValue(clip, out float last) && Mathf.Abs(Time.unscaledTime - last) < SameSoundPause) return;
            LastPlayed[clip] = Time.unscaledTime;
            try { AudioSystem.PlayOneShot(clip, volume, 0f, pitch); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }

        public static void Swing(bool strong)
        {
            if (_swing == null) { float low = 0; _swing = Make("Schwung", 0.2f, t => { low += (Noise() - low) * 0.18f; return low * 1.6f * Mathf.Pow(Mathf.Sin(Mathf.PI * t / 0.2f), 2); }); }
            Play(_swing, strong ? 0.6f : 0.35f, strong ? 0.75f : 1.15f);
        }

        public static void Slap(float force)
        {
            if (_slap == null) _slap = Make("Klatsch", 0.18f, t => Noise() * 0.8f * Mathf.Exp(-45f * t) + 0.4f * Sin(240f * t) * Mathf.Exp(-30f * t));
            Play(_slap, 0.5f + 0.4f * force, 1.1f - 0.3f * force);
        }

        public static void Hard()
        {
            if (_hard == null) _hard = Make("Wumms", 0.5f, t => Noise() * 0.7f * Mathf.Exp(-16f * t) + 0.8f * Sin(95f * t - 60f * t * t) * Mathf.Exp(-7f * t));
            Play(_hard, 0.95f);
        }

        public static void Block()
        {
            if (_block == null) _block = Make("Block", 0.25f, t => 0.5f * (Sin(520f * t) + 0.5f * Sin(1310f * t)) * Mathf.Exp(-18f * t));
            Play(_block, 0.7f);
        }

        public static void Grab()
        {
            if (_grab == null) _grab = Make("Griff", 0.16f, t => 0.6f * Sin(180f * t + 900f * t * t) * Mathf.Exp(-14f * t));
            Play(_grab, 0.7f);
        }

        public static void Out()
        {
            if (_out == null) _out = Make("Raus", 1.1f, t => Noise() * 0.5f * Mathf.Exp(-5f * t) + 0.7f * Sin(70f * t - 18f * t * t) * Mathf.Exp(-3f * t));
            Play(_out, 1f);
        }
    }
}
