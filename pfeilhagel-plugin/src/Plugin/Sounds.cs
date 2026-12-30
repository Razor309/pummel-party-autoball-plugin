using System;
using Pfeilhagel.Core;
using UnityEngine;

namespace Pfeilhagel
{
    /// <summary>Plays the computed sounds through the game's own sound system, so its volume sliders apply. The camera sees everything, so all are equally near.</summary>
    static class Sounds
    {
        static readonly AudioClip[] Clips = new AudioClip[(int)Tone.Count];        // stay for the next game
        static readonly float[] Last = new float[(int)Tone.Count];

        public static void Prepare()
        {
            for (int i = 0; i < Clips.Length; i++)
            {
                if (Clips[i] != null) continue;
                var data = Tones.Of((Tone)i); Clips[i] = AudioClip.Create("Pfeilhagel " + (Tone)i, data.Length, 1, Tones.Rate, false); Clips[i].SetData(data, 0); Last[i] = -9;
            }
        }

        public static void Play(Tone t)
        {
            int i = (int)t; if (Clips[i] == null || Mathf.Abs(Time.unscaledTime - Last[i]) < 0.04f) return;          // the game has a limited number of channels
            Last[i] = Time.unscaledTime;
            try { AudioSystem.PlayOneShot(Clips[i], 0.8f, 0f, 1f); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }
    }
}
