using System;
using System.Threading;
using Farbflucht.Core;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>Plays the computed sounds through the game's mixer, so its volume sliders apply. They are computed once in the background.
    /// The music follows the clock of the race: a bar begins when a new colour sweeps across, for guests and after every restart too.</summary>
    sealed class Sounds
    {
        const double Bar = 1.62;                     // for which the music is computed; other values of the host only change its speed
        const float Tolerance = 0.06f;               // seconds; nobody hears less, and a jump in the music would be heard
        static readonly float[][] Data = new float[(int)Tone.Count][];
        static readonly AudioClip[] Clips = new AudioClip[(int)Tone.Count];
        static readonly float[] Last = new float[(int)Tone.Count];
        static float[] _musicData; static AudioClip _musicClip; static bool _started, _failed;
        readonly AudioSource _music; float _off, _nextSet;

        public Sounds(Transform parent)
        {
            if (!_started)
            {
                _started = true;
                new Thread(() =>
                {
                    try { for (int i = 0; i < Data.Length; i++) Data[i] = Tones.Compute((Tone)i); _musicData = Tones.Music(Bar); }
                    catch (Exception e) { Plugin.Log.LogWarning("Toene nicht berechnet: " + e.Message); }
                }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start();
            }
            _music = new GameObject("Farbflucht Musik").AddComponent<AudioSource>(); _music.transform.SetParent(parent, false);
            _music.playOnAwake = false; _music.loop = true; _music.spatialBlend = 0; _music.volume = 0;
            try { _music.outputAudioMixerGroup = AudioSystem.GetMixerGroup(SoundType.Music); } catch (Exception e) { Failed(e); }
        }

        /// <param name="part">how far the picture is between two steps</param>
        public void Music(IRace race, bool playing, float part)
        {
            if (_musicClip == null) { if (_musicData == null) return; _musicClip = Make("Musik", _musicData); _musicData = null; }
            if (_music.clip == null) _music.clip = _musicClip;
            bool runs = playing && race != null && race.Phase == Phase.Running && !race.Waiting, ends = playing && race != null && race.Phase == Phase.Result;
            float want = Plugin.MusicVolume * (runs ? 1 : ends ? 0.45f : 0);
            if (runs) Follow(race, part, want);
            _music.volume = Mathf.MoveTowards(_music.volume, want, 2 * Time.unscaledDeltaTime);
            if (want == 0 && _music.volume == 0 && _music.isPlaying) _music.Stop();
        }

        void Follow(IRace race, float part, float volume)
        {
            float length = _musicClip.length, at = (float)Tones.MusicAt(race.Time + part * Sim.Dt, race.Par) * length;
            _music.pitch = (float)(Bar / race.Par[P.Beat]);
            if (!_music.isPlaying) { _music.volume = volume; _music.Play(); Set(at); return; }
            float off = Mathf.Repeat(_music.time - at + length / 2, length) - length / 2;
            _off = Mathf.Lerp(_off, off, 0.1f);      // the place of the music is only known in small pieces
            if (Mathf.Abs(off) > 0.25f || Mathf.Abs(_off) > Tolerance && Time.unscaledTime > _nextSet) Set(at);
        }

        void Set(float at) { _music.timeSamples = Mathf.Clamp((int)(at * Tones.Rate), 0, _musicClip.samples - 1); _off = 0; _nextSet = Time.unscaledTime + 1; }

        public void Play(Tone tone, float volume)
        {
            int i = (int)tone; volume *= Plugin.SoundVolume; if (volume <= 0) return;
            if (Clips[i] == null) { if (Data[i] == null) return; Clips[i] = Make(tone.ToString(), Data[i]); }
            if (Mathf.Abs(Time.unscaledTime - Last[i]) < 0.04f) return;                 // the game has a limited number of channels
            Last[i] = Time.unscaledTime;
            try { AudioSystem.PlayOneShot(Clips[i], volume, 0f, 1f); } catch (Exception e) { Failed(e); }
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create("Farbflucht " + name, data.Length, 1, Tones.Rate, false);
            clip.hideFlags = HideFlags.HideAndDontSave; clip.SetData(data, 0);
            return clip;
        }

        static void Failed(Exception e) { if (_failed) return; _failed = true; Plugin.Log.LogWarning("Ton nicht abgespielt: " + e.Message); }
    }
}
