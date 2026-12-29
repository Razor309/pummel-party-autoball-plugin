using System;
using BlobVolley.Look;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BlobVolley
{
    /// <summary>Plays what the cues say. Everything goes through the game's mixer, so its volume sliders apply. The clips stay for all later rounds.</summary>
    sealed class Sounds
    {
        const float SeaFade = 2f;
        static readonly AudioClip[] _clips = new AudioClip[(int)Tone.Count];
        static bool _failed;

        readonly AudioSource _sea;
        readonly float _started = Time.time;

        public Sounds(Transform parent)
        {
            // An own source instead of one of the game's: it disappears together with the round.
            _sea = new GameObject("Meer").AddComponent<AudioSource>();
            _sea.transform.SetParent(parent, false);
            _sea.playOnAwake = false; _sea.loop = true; _sea.spatialBlend = 0; _sea.volume = 0;
            try { _sea.outputAudioMixerGroup = AudioSystem.GetMixerGroup(SoundType.Ambience); }
            catch (Exception e) { Failed(e); }
        }

        public void Update(Cues cues)
        {
            if (cues.Hit > 0) Play(Tone.Hit, cues.Hit * Plugin.Volume);
            if (cues.Whistle) Play(Tone.Whistle, 0.45f * Plugin.Volume);

            AudioClip sea = Clip(Tone.Sea);
            if (sea == null) return;
            if (_sea.clip == null) { _sea.clip = sea; _sea.Play(); }
            _sea.volume = Plugin.SeaVolume * Mathf.Clamp01((Time.time - _started) / SeaFade);
        }

        static void Play(Tone tone, float volume)
        {
            AudioClip clip = Clip(tone);
            if (clip == null || volume <= 0) return;
            try { AudioSystem.PlayOneShot(clip, volume, 0f, 1f); }
            catch (Exception e) { Failed(e); }
        }

        /// Null as long as it is still being computed.
        static AudioClip Clip(Tone tone)
        {
            int i = (int)tone;
            if (_clips[i] != null) return _clips[i];
            float[] data = Textures.Take(tone);
            if (data == null) return null;
            var clip = AudioClip.Create("Blob-Volleyball " + tone, data.Length, 1, Tones.Rate, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(data, 0);
            return _clips[i] = clip;
        }

        static void Failed(Exception e)
        {
            if (_failed) return;
            _failed = true;
            Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message);
        }
    }
}
