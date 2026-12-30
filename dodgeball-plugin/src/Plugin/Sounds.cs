using System;
using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;
using UnityEngine;

namespace Dodgeball
{
    /// <summary>Plays the computed sounds through the game's own sound system, so its volume sliders apply. The game has one listener, but in split
    /// screen several players: a sound is placed as the nearest of them hears it.</summary>
    sealed class Sounds
    {
        sealed class Tone { public AudioClip Clip; public float Volume, Near, Far, Last = -1; }

        static readonly Dictionary<string, Tone> Known = new Dictionary<string, Tone>();     // stay for the next game, the last one may still sound at the end
        readonly Func<IEnumerable<Transform>> _ears;
        AudioListener _listener;

        /// ears: cameras of the people at this machine
        public Sounds(Func<IEnumerable<Transform>> ears)
        {
            _ears = ears;
            if (Known.Count > 0 && Known.Values.All(t => t.Clip != null)) return;
            Add("Stoss", Tones.Blast(), 0.55f, 5, 45); Add("Rueckschlag", Tones.Deflect(), 0.9f, 8, 75); Add("Explosion", Tones.Explosion(), 1, 12, 95);
            Add("Start", Tones.Launch(), 0.8f, 12, 90); Add("Piep", Tones.Beep(), 0.4f, 3, 40);
            for (int i = 0; i < 8; i++) Add("Alarm" + i, Tones.Alarm(i), 0.5f, 0, 0);
        }

        static void Add(string name, float[] data, float volume, float near, float far)
        {
            var clip = AudioClip.Create("Dodgeball " + name, data.Length, 1, Tones.Rate, false);
            clip.SetData(data, 0);
            Known[name] = new Tone { Clip = clip, Volume = volume, Near = near, Far = far };
        }

        /// place: which of the people at this machine is hunted, 0 to 7. Sounds in the head, not in the hall.
        public void Alarm(int place)
        {
            string name = "Alarm" + place % 8;
            if (Plugin.Diagnose) Plugin.Log.LogInfo("DIAG Ton " + name);
            try { AudioSystem.PlayOneShot(Known[name].Clip, Known[name].Volume); }
            catch (Exception e) { Plugin.Log.LogWarning("Alarm nicht abgespielt: " + e.Message); }
        }

        public void Play(string name, Vector3 at)
        {
            var t = Known[name];
            if (t.Last >= 0 && Time.unscaledTime - t.Last < 0.04f) return;          // the game has a limited number of channels
            if (_listener == null || !_listener.isActiveAndEnabled) _listener = UnityEngine.Object.FindObjectsOfType<AudioListener>().FirstOrDefault(x => x.isActiveAndEnabled);
            if (_listener == null) return;
            t.Last = Time.unscaledTime;
            var ear = _ears().OrderBy(x => (x.position - at).sqrMagnitude).FirstOrDefault();
            if (ear != null) at = _listener.transform.position + _listener.transform.rotation * (Quaternion.Inverse(ear.rotation) * (at - ear.position));
            if (Plugin.Diagnose && name != "Piep") Plugin.Log.LogInfo($"DIAG Ton {name}, {(at - _listener.transform.position).magnitude:0.0} entfernt");
            try { AudioSystem.PlayOneShot(t.Clip, at, t.Volume, AudioRolloffMode.Linear, t.Near, t.Far, 0f); }
            catch (Exception e) { Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
        }
    }
}
