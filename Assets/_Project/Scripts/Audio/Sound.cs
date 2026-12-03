using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>voice_lines.py: subtitle and speaker of every recorded line.</summary>
    public static class VoiceLines
    {
        public static readonly List<string> Order = new List<string>();
        public static readonly Dictionary<string, (string line, string speaker)> LINES = Build();
        public static readonly string[] GREETINGS = { "arms_welcome", "arms_special", "arms_flag" };
        public static readonly string[] WARNINGS = { "arms_angry", "arms_asswipe", "arms_curse" };

        static Dictionary<string, (string, string)> Build()
        {
            var d = new Dictionary<string, (string, string)>();
            void Add(string k, string line, string speaker) { d[k] = (line, speaker); Order.Add(k); }
            Add("clerk_voice", "Help! I'm getting robbed!", "Cashier");
            Add("dealer_voice", "Fuck you!", "Dealer");
            Add("arms_welcome", "Welcome, need some ammo?", "Dealer");
            Add("arms_special", "Try out our new submachine guns for just 3.99!", "Dealer");
            Add("arms_flag", "Ooo, that sweet red, white and blue.", "Dealer");
            Add("arms_angry", "Fuck you, asshole!", "Dealer");
            Add("arms_asswipe", "Asswipe, fuck you!", "Dealer");
            Add("arms_curse", "Son of a bitch, fuck you!", "Dealer");
            Add("vendor_help", "Help me! Please!", "Popcorn vendor");
            Add("vendor_help_low", "Help me! Please, take it easy!", "Popcorn vendor");
            Add("street_scream", "Aaaah!", "Pedestrian");
            Add("street_mercy", "Help! Please, help!", "Pedestrian");
            Add("street_change", "Spare some change?", "Pedestrian");
            Add("street_beer", "Could you buy me a beer?", "Pedestrian");
            Add("street_angry1", "Fuck you, motherfucker!", "Pedestrian");
            Add("street_angry2", "Fuck you, bitch!", "Pedestrian");
            Add("street_angry3", "Wrong hood, motherfucker!", "Pedestrian");
            Add("street_watch", "Watch where you're going!", "Pedestrian");
            Add("street_hell", "What the hell, man?", "Pedestrian");
            Add("street_back", "Back the fuck off!", "Pedestrian");
            Add("street_fight", "You wanna go?", "Pedestrian");
            Add("street_help", "Somebody help!", "Pedestrian");
            Add("street_run", "Shit! Get away!", "Pedestrian");
            // Owner adjustment: the Fuentes crew react once Chispa has bitten all three of them.
            Add("cartel_dog", "The enemy brought the dog! Kill him!", "Fuentes crew");
            return d;
        }
    }

    /// <summary>audio_gen.Sound: pooled effects, looping engine/siren/surf, shop music and spoken lines with mouth
    /// envelopes. Music, voice and effects each have a volume multiplier for the settings menu.</summary>
    public sealed class Sound
    {
        public const int RATE = 22050;
        public static readonly string[] TRACKS = { "store_country", "store_pop", "store_lounge" };
        static readonly string[] FX = { "engine", "skid", "pistol", "rifle", "rocket", "blast", "siren", "punch", "impact", "chime", "surf", "shotgun" };
        static readonly string[] DOGS = { "dog_pickup", "dog_warning", "dog_hurt" };
        /// <summary>Short effects synthesized at start-up for the Door 28 additions (no recordings exist for them).</summary>
        public static readonly string[] SYNTH = { "glass_break", "glass_clink", "pour", "grab" };

        public enum Channel { Effects, Voice, Music }
        public static float musicVolume = 1, voiceVolume = 1, effectsVolume = 1;

        public bool muted;
        readonly GameObject root;
        readonly Dictionary<string, AudioSource[]> pools = new Dictionary<string, AudioSource[]>();
        readonly Dictionary<string, int> indices = new Dictionary<string, int>();
        readonly Dictionary<string, float> baseVolume = new Dictionary<string, float>();
        readonly Dictionary<string, float> voiceLengths = new Dictionary<string, float>();
        readonly Dictionary<string, float[]> envelopes = new Dictionary<string, float[]>();
        readonly HashSet<string> looping = new HashSet<string>();
        readonly Dictionary<string, float> roomGain = new Dictionary<string, float>();
        float nextSkid, engineGain, engineRate = .86f, voiceTime; int gear; Vehicle lastCar;
        string speaking;

        public static IEnumerable<string> Names()
        {
            foreach (var n in FX) yield return n;
            foreach (var n in VoiceLines.Order) yield return n;
            foreach (var n in TRACKS) yield return n;
            foreach (var n in DOGS) yield return n;
        }

        public static Channel ChannelOf(string name)
            => VoiceLines.LINES.ContainsKey(name) ? Channel.Voice : Array.IndexOf(TRACKS, name) >= 0 ? Channel.Music : Channel.Effects;

        static float Scale(Channel c) => c == Channel.Music ? musicVolume : c == Channel.Voice ? voiceVolume : effectsVolume;

        public Sound(Transform parent, bool muted = false)
        {
            this.muted = muted;
            root = new GameObject("county audio"); root.transform.SetParent(parent, false);
            foreach (var name in Names())
            {
                var clip = Resources.Load<AudioClip>("Audio/" + name);
                if (VoiceLines.LINES.ContainsKey(name) && clip)
                {
                    voiceLengths[name] = clip.samples / (float)clip.frequency;
                    var data = new float[clip.samples * clip.channels];
                    var levels = new List<float>();
                    if (clip.GetData(data, 0))
                    {
                        int chunk = RATE / 30;
                        for (int start = 0; start < data.Length; start += chunk)
                        {
                            int end = Math.Min(data.Length, start + chunk); double sum = 0;
                            for (int i = start; i < end; i++) { double v = Math.Round(data[i] * 32768.0); sum += v * v; }
                            levels.Add(Mathf.Min(1f, (float)(Math.Sqrt(sum / (end - start)) / 6800.0)));
                        }
                    }
                    envelopes[name] = levels.ToArray();
                }
                int many = name == "pistol" || name == "rifle" || name == "impact" || name == "blast" ? 4 : 1;
                var group = new AudioSource[many];
                for (int i = 0; i < many; i++)
                {
                    var s = root.AddComponent<AudioSource>();
                    s.clip = clip; s.playOnAwake = false; s.spatialBlend = 0; s.dopplerLevel = 0;
                    group[i] = s;
                }
                pools[name] = group; indices[name] = 0;
            }
            foreach (var t in TRACKS) roomGain[t] = 0;
            foreach (var name in SYNTH)
            {
                var clip = Synthesize(name); var group = new AudioSource[2];
                for (int i = 0; i < group.Length; i++)
                {
                    var s = root.AddComponent<AudioSource>();
                    s.clip = clip; s.playOnAwake = false; s.spatialBlend = 0; s.dopplerLevel = 0;
                    group[i] = s;
                }
                pools[name] = group; indices[name] = 0;
            }
        }

        /// <summary>Deterministic one-shot effects: a glass clink, a bottle breaking, a pour and a hand slapping a shoulder.</summary>
        static AudioClip Synthesize(string name)
        {
            int seed = 17; foreach (char ch in name) seed = seed * 31 + ch;
            var rng = new System.Random(seed & 0x7fffffff);
            float seconds = name == "glass_break" ? .95f : name == "glass_clink" ? .7f : name == "pour" ? 1.35f : .28f;
            int n = (int)(seconds * RATE); var data = new float[n];
            double low = 0, prev = 0;
            var pings = new List<(double t0, double f, double a)>();
            if (name == "glass_break")
                for (int k = 0; k < 16; k++) pings.Add((rng.NextDouble() * .45, 2400 + rng.NextDouble() * 4800, .25 + rng.NextDouble() * .35));
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)RATE, noise = rng.NextDouble() * 2 - 1, v = 0;
                if (name == "glass_clink")
                {
                    double[] f = { 2350, 3720, 5110, 6630 }, a = { .5, .34, .22, .12 }, k = { 7, 9.5, 12, 16 };
                    for (int j = 0; j < 4; j++) v += a[j] * Math.Exp(-t * k[j]) * Math.Sin(2 * Math.PI * f[j] * t);
                    if (t < .004) v += noise * .5 * (1 - t / .004);
                }
                else if (name == "glass_break")
                {
                    double hp = noise - prev; prev = noise;
                    v = .55 * hp * Math.Exp(-t * 9) + .25 * noise * Math.Exp(-t * 26);
                    foreach (var (t0, f, a) in pings)
                        if (t >= t0) v += a * Math.Exp(-(t - t0) * 32) * Math.Sin(2 * Math.PI * f * (t - t0));
                }
                else if (name == "pour")
                {
                    low += .09 * (noise - low);
                    double gurgle = Math.Abs(Math.Sin(2 * Math.PI * 7.2 * t + .7 * Math.Sin(2 * Math.PI * 2.3 * t)));
                    double env = Math.Min(1, t / .08) * Math.Min(1, (seconds - t) / .25);
                    double pitch = 380 + 520 * t / seconds;
                    v = env * (1.8 * low * (.45 + .55 * gurgle) + .07 * Math.Sin(2 * Math.PI * pitch * t) * gurgle);
                }
                else
                {
                    low += .2 * (noise - low);
                    v = .8 * Math.Exp(-t * 24) * Math.Sin(2 * Math.PI * 86 * t) + .9 * low * Math.Exp(-t * 19);
                }
                data[i] = (float)v;
            }
            float peak = 0; foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            float gain = (name == "pour" ? .5f : .82f) / Mathf.Max(.0001f, peak);
            for (int i = 0; i < n; i++) data[i] *= gain;
            var clip = AudioClip.Create(name, n, 1, RATE, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>True while a recorded line is being spoken (used to duck mission music under dialogue).</summary>
        public bool Voicing => voiceTime > 0;

        public void StopDedicated(string resource)
        {
            if (dedicated.TryGetValue(resource, out var d) && d.source) d.source.Stop();
        }

        public void ApplyVolumes()
        {
            foreach (var kv in pools)
            {
                float scale = Scale(ChannelOf(kv.Key));
                foreach (var s in kv.Value)
                    if (s.isPlaying && baseVolume.TryGetValue(kv.Key, out var v)) s.volume = v * scale;
            }
            foreach (var d in dedicated.Values) d.source.volume = d.gain * Scale(d.channel);
        }

        readonly Dictionary<string, (AudioSource source, Channel channel, float gain)> dedicated = new Dictionary<string, (AudioSource, Channel, float)>();

        /// <summary>A long recording with its own player (Panda's loader.load_sfx), outside the pooled effects; one per clip.</summary>
        public AudioSource Dedicated(string resource, Channel channel, float gain = 1f)
        {
            if (dedicated.TryGetValue(resource, out var d)) { d.source.volume = gain * Scale(channel); dedicated[resource] = (d.source, channel, gain); return d.source; }
            var clip = Resources.Load<AudioClip>(resource);
            if (!clip) return null;
            var s = root.AddComponent<AudioSource>();
            s.clip = clip; s.playOnAwake = false; s.spatialBlend = 0; s.dopplerLevel = 0; s.loop = false;
            s.volume = gain * Scale(channel);
            dedicated[resource] = (s, channel, gain);
            return s;
        }

        public void SetDedicatedGain(string resource, float gain)
        {
            if (!dedicated.TryGetValue(resource, out var d)) return;
            dedicated[resource] = (d.source, d.channel, gain); d.source.volume = gain * Scale(d.channel);
        }

        public void Play(string name, float vol = .6f, float pitch = 1f)
        {
            if (muted || !pools.TryGetValue(name, out var group)) return;
            int i = indices[name]; var sound = group[i];
            indices[name] = (i + 1) % group.Length;
            baseVolume[name] = vol;
            sound.loop = false; sound.volume = vol * Scale(ChannelOf(name)); sound.pitch = pitch; sound.Stop(); sound.Play();
        }

        public void Loop(string name, bool wanted, float gain, float rate = 1f)
        {
            var s = pools[name][0]; wanted = wanted && !muted;
            if (wanted)
            {
                baseVolume[name] = gain;
                s.volume = gain * Scale(ChannelOf(name)); s.pitch = rate;
                if (!looping.Contains(name)) { s.loop = true; s.Play(); looping.Add(name); }
            }
            else if (looping.Contains(name)) { s.Stop(); looping.Remove(name); }
        }

        public void Skid()
        {
            if (Time.realtimeSinceStartup > nextSkid) { Play("skid", .34f); nextSkid = Time.realtimeSinceStartup + .65f; }
        }

        public void Mix(Vehicle car, float siren, float coast, bool playing, float dt = 1f / 60)
        {
            voiceTime = Mathf.Max(0, voiceTime - dt);
            float speed = car != null ? Mathf.Abs(car.speed) : 0;
            if (car != lastCar)
            {
                engineGain = 0; engineRate = .86f; gear = 0; lastCar = car;
            }
            bool active = playing && car != null;
            if (active)
            {
                int[] gears = { 0, 7, 14, 23, 33 };
                if (gear + 1 < gears.Length && speed > gears[gear + 1] + .65f) gear++;
                if (gear != 0 && speed < gears[gear] - .8f) gear--;
                float load = Mathf.Max(0, Mathf.Min(1, (speed - gears[gear]) / 9));
                float rpm = .88f + .92f * load + .055f * gear;
                engineRate += (rpm - engineRate) * (float)-(Math.Exp(-dt * 4.7) - 1);
                engineGain += (.105f + .084f * load - engineGain) * (float)-(Math.Exp(-dt * 5.4) - 1);
            }
            else engineGain = 0;
            Loop("engine", active, engineGain, engineRate);
            Loop("siren", playing && siren > 0, .34f * siren);
            Loop("surf", playing && car == null && coast > .10f, coast * .12f);
        }

        public void Room(string clip, float dt)
        {
            foreach (var name in TRACKS)
            {
                float target = name == clip ? (voiceTime > 0 ? .075f : .16f) : 0f;
                float gain = roomGain[name];
                gain += Mathf.Max(-dt * .43f, Mathf.Min(dt * .27f, target - gain));
                roomGain[name] = gain; Loop(name, gain > .001f, gain);
            }
        }

        public float Mouth(string name, float t)
        {
            if (!envelopes.TryGetValue(name, out var curve)) return 0;
            int i = (int)(t * 30);
            return 0 <= i && i < curve.Length ? curve[i] : 0;
        }

        public float Speak(string name)
        {
            if (speaking != null) pools[speaking][0].Stop();
            speaking = name;
            float duration = voiceLengths.TryGetValue(name, out var d) ? d : 1f;
            voiceTime = duration;
            Play(name, .94f);
            return duration;
        }

        public void Stop()
        {
            foreach (var group in pools.Values) foreach (var s in group) s.Stop();
            looping.Clear();
        }
    }
}
