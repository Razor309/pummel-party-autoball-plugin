using System;
using System.Collections.Generic;
using System.Linq;
using GunGame.Core;
using UnityEngine;

namespace GunGame
{
    /// <summary>Plays the computed sounds through the game's own sound system, so its volume sliders apply. They sound in the head, not in the yard.</summary>
    sealed class Sounds
    {
        static readonly Dictionary<string, AudioClip> Known = new Dictionary<string, AudioClip>();     // stay for the next game, the last one may still sound at the end

        public Sounds()
        {
            if (Known.Count > 0 && Known.Values.All(c => c != null)) return;
            for (int i = 1; i <= Ladder.Top; i++) Add("Auf" + i, Tones.Up(i));
            Add("Ab", Tones.Down()); Add("Gold", Tones.Golden());
        }

        static void Add(string name, float[] data)
        {
            var clip = AudioClip.Create("Waffenleiter " + name, data.Length, 1, Tones.Rate, false);
            clip.SetData(data, 0);
            Known[name] = clip;
        }

        public void Up(int step) => Play("Auf" + Mathf.Clamp(step, 1, Ladder.Top), 0.6f);
        public void Down() => Play("Ab", 0.8f);
        public void Golden() => Play("Gold", 0.7f);

        static void Play(string name, float volume)
        {
            try { AudioSystem.PlayOneShot(Known[name], volume); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }
    }
}
