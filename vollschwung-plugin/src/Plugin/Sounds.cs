using System;
using System.Threading;
using UnityEngine;
using Vollschwung.Core;
using Object = UnityEngine.Object;

namespace Vollschwung
{
    /// <summary>Plays the computed sounds through the game's mixer, so its volume sliders apply. They are computed once in the background.</summary>
    sealed class Sounds
    {
        static readonly float[][] Data = new float[(int)Tone.Count][];
        static readonly AudioClip[] Clips = new AudioClip[(int)Tone.Count];
        static readonly float[] Last = new float[(int)Tone.Count];
        static float[] _musicData; static AudioClip _musicClip; static bool _started, _failed;
        readonly AudioSource _music;
        float _silentUntil;

        public Sounds(Transform parent)
        {
            if (!_started)
            {
                _started = true;
                new Thread(() =>
                {
                    try { for (int i = 0; i < Data.Length; i++) Data[i] = Tones.Compute((Tone)i); _musicData = Tones.Music(); }
                    catch (Exception e) { Plugin.Log.LogWarning("Toene nicht berechnet: " + e.Message); }
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
            }
            _music = new GameObject("Musik").AddComponent<AudioSource>();
            _music.transform.SetParent(parent, false);
            _music.playOnAwake = false; _music.loop = true; _music.spatialBlend = 0; _music.volume = 0;
            try { _music.outputAudioMixerGroup = AudioSystem.GetMixerGroup(SoundType.Music); } catch (Exception e) { Failed(e); }
        }

        public void Update(bool playing)
        {
            if (_musicClip == null) { if (_musicData == null) return; _musicClip = Make("Musik", _musicData); }
            if (_music.clip == null) { _music.clip = _musicClip; _music.Play(); }
            float want = Time.unscaledTime < _silentUntil ? 0 : Plugin.MusicVolume * (playing ? 1 : 0.55f);
            _music.volume = Mathf.MoveTowards(_music.volume, want, (want == 0 ? 6 : 0.9f) * Plugin.MusicVolume * Time.unscaledDeltaTime);
        }

        public void Hush(float seconds) => _silentUntil = Time.unscaledTime + seconds;

        public void Play(Tone tone, float volume, float pitch = 1)
        {
            int i = (int)tone;
            if (Clips[i] == null) { if (Data[i] == null) return; Clips[i] = Make(tone.ToString(), Data[i]); }
            if (Mathf.Abs(Time.unscaledTime - Last[i]) < 0.04f) return;                 // the game has a limited number of channels
            Last[i] = Time.unscaledTime;
            try { AudioSystem.PlayOneShot(Clips[i], volume, 0f, pitch); } catch (Exception e) { Failed(e); }
        }

        public void Hit(float speed)
        {
            if (speed < 20) Play(Tone.Hit1, 0.7f, 1.15f - speed * 0.01f);
            else if (speed < 60) Play(Tone.Hit2, 0.8f, 1.1f - (speed - 20) * 0.005f);
            else if (speed < 150) Play(Tone.Hit3, 0.9f, 1.1f - (speed - 60) * 0.002f);
            else Play(Tone.Hit4, 1, Mathf.Max(0.8f, 1.05f - (speed - 150) * 0.0005f));
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create("Vollschwung " + name, data.Length, 1, Tones.Rate, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(data, 0);
            return clip;
        }

        static void Failed(Exception e) { if (_failed) return; _failed = true; Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
    }
}
