using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>door28_audio.py: recording playback and a 50 Hz speech envelope measured from the original stereo take.
    /// Owner adjustment: the same player also performs the "salud" take at the end of the contract, so the recording, its
    /// fallback length and the quiet lead-in before the mouth moves are parameters.</summary>
    public sealed class RecordedTake
    {
        public const string TAKE = "Audio/story/door28", SALUD = "Audio/story/salud";
        public const int HZ = 50;

        static readonly Dictionary<string, (float duration, double[] levels)> analysed = new Dictionary<string, (float, double[])>();

        /// <summary>analyse(): the take is imported as uncompressed PCM, so GetData returns the original 16-bit samples.</summary>
        static (float duration, double[] levels) Analyse(string resource, float fallback, float quiet)
        {
            if (analysed.TryGetValue(resource, out var hit)) return hit;
            var clip = Resources.Load<AudioClip>(resource);
            if (!clip) return analysed[resource] = (fallback, new double[0]);
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            int channels = clip.channels, rate = clip.frequency;
            float duration = clip.samples / (float)rate;
            var raw = new float[clip.samples * channels];
            clip.GetData(raw, 0);
            double Pcm(int i) => Math.Round(raw[i] * 32768.0);
            // Remove rumble and emphasize speech, averaging the two channels before measuring each window.
            int hop = rate / HZ; var levels = new List<double>(); double low = 0, high = 0;
            for (int start = 0; start < raw.Length; start += hop * channels)
            {
                double total = 0; int count = 0, end = Math.Min(start + hop * channels, raw.Length);
                for (int i = start; i + channels - 1 < end; i += 4 * channels)
                {
                    double v = (Pcm(i) + Pcm(i + channels - 1)) / 65536.0;
                    low += .096 * (v - low); high += .72 * (v - low - high);
                    total += high * high; count++;
                }
                levels.Add(Math.Sqrt(total / Math.Max(1, count)));
            }
            double reference = 1; int skip = (int)(quiet * HZ);
            if (levels.Count > skip)
            {
                var tail = levels.GetRange(skip, levels.Count - skip); tail.Sort();
                reference = tail[(int)((levels.Count - skip) * .90)];
                if (reference == 0) reference = 1;
            }
            var smooth = new double[levels.Count]; double prev = 0;
            for (int i = 0; i < levels.Count; i++)
            {
                double v = Math.Min(1.0, Math.Pow(Math.Max(0.0, (levels[i] - .007) / (reference * .98)), .69));
                prev += (v - prev) * (v > prev ? .80 : .47); smooth[i] = prev;
            }
            return analysed[resource] = (duration, smooth);
        }

        public readonly string resource; public readonly float duration, quiet; readonly double[] levels;
        readonly AudioSource sound;
        public float time; public bool paused, started, heard;

        public RecordedTake(County g, string resource = TAKE, float fallback = 27.2f, float quiet = 2f)
        {
            this.resource = resource; this.quiet = quiet;
            (duration, levels) = Analyse(resource, fallback, quiet);
            if (!g.audio.muted && !g.offscreen)
            {
                var s = g.audio.Dedicated(resource, Sound.Channel.Voice, 1f);
                if (s != null && s.clip.length > .1f)
                {
                    sound = s; s.loop = false; s.pitch = 1f;
                }
            }
        }

        void Seek(float t)
        {
            sound.Play();
            sound.time = Mathf.Clamp(t, 0f, Mathf.Max(0f, sound.clip.length - .001f));
        }

        public void Start()
        {
            time = 0; paused = false; started = true; heard = false;
            if (sound != null) { sound.Stop(); Seek(0); }
        }

        public void SetPaused(bool on)
        {
            if (paused == on || !started) return;
            paused = on;
            if (sound == null) return;
            if (on)
            {
                if (sound.isPlaying) time = Mathf.Max(time, sound.time);
                sound.Stop();
            }
            else
            {
                Seek(time); heard = false;
            }
        }

        public float Advance(float dt)
        {
            if (paused || !started) return time;
            if (sound != null && sound.isPlaying)
            {
                heard = true;
                time = Mathf.Min(duration, Mathf.Max(time, sound.time));
            }
            else if (sound != null && heard) time = duration;
            // Muted sessions and systems without an audio device still perform the entire scene.
            else time = Mathf.Min(duration, time + Mathf.Max(0, dt));
            return time;
        }

        public float Mouth(float t)
        {
            if (t < quiet || t >= duration || levels.Length == 0) return 0;
            double u = t * (double)HZ; int i = Math.Min((int)u, levels.Length - 1); double f = u - (int)u;
            return (float)(levels[i] * (1 - f) + levels[Math.Min(i + 1, levels.Length - 1)] * f);
        }

        public void Stop()
        {
            if (sound != null) sound.Stop();
            started = false;
        }
    }
}
