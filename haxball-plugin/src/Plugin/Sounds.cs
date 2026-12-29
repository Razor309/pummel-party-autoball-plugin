using System;
using System.Collections.Generic;
using UnityEngine;

namespace Scheibenkick
{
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
            var clip = AudioClip.Create("Scheibenkick " + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// The game has a limited number of sound channels. The same sound twice at the same moment would only be louder.
        static void Play(string name, float volume, float pause, float seconds, Func<float, float> wave)
        {
            if (LastPlayed.TryGetValue(name, out float last) && Mathf.Abs(Time.unscaledTime - last) < pause) return;
            LastPlayed[name] = Time.unscaledTime;
            if (!Clips.TryGetValue(name, out var clip) || clip == null) Clips[name] = clip = Make(name, seconds, wave);
            try { AudioSystem.PlayOneShot(clip, volume, 0f, 1f); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }

        /// A dull, short thump around 118 Hz, gone after 0.08 s. Always equally loud, however hard the kick is.
        public static void Kick() => Play("Schuss", 0.8f, 0.03f, 0.1f, t => 0.9f * Sin(118f * t + 0.9f * (1 - Mathf.Exp(-70f * t))) * Mathf.Exp(-38f * t) + Noise() * 0.12f * Mathf.Exp(-160f * t));

        /// A stronger thump, 0.1 s later a short tone around 600 Hz, then the crowd.
        public static void Goal()
        {
            Play("Tor", 0.9f, 0.5f, 0.4f, t => 0.9f * Sin(95f * t + 1.2f * (1 - Mathf.Exp(-40f * t))) * Mathf.Exp(-17f * t)
                + (t < 0.1f ? 0 : 0.3f * Sin(600f * t) * Mathf.Clamp01((t - 0.1f) * 150) * Mathf.Exp(-14f * (t - 0.1f))));
            float low = 0, high = 0;                       // noise between about 1000 and 2000 Hz
            Play("Jubel", 0.5f, 0.5f, 3.6f, t =>
            {
                low += 0.25f * (Noise() - low); high += 0.13f * (low - high);
                float swell = t < 1.8f ? Mathf.SmoothStep(0, 1, t / 1.8f) : Mathf.SmoothStep(1, 0, (t - 1.8f) / 1.8f);
                return (low - high) * 1.9f * swell * (0.85f + 0.15f * Sin(3.1f * t));
            });
        }
    }
}
