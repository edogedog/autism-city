using UnityEngine;

namespace SundownCounty.Audio
{
    /// <summary>
    /// PLACEHOLDER sound effects synthesised at runtime (no recorded SFX in the project yet). Each clip is generated
    /// once and cached. Swap for real recordings by assigning AudioClips on the components that use these.
    /// </summary>
    public static class SynthAudio
    {
        static AudioClip pistol, shotgun, smg, rifle, thud, ding, siren, click, pickup;
        const int Rate = 22050;

        public static AudioClip Gunshot(float body = 1f, float length = 0.33f, int seed = 11)
        {
            int len = Mathf.RoundToInt(Rate * length);
            var d = new float[len]; var rnd = new System.Random(seed);
            float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate;
                float n = (float)rnd.NextDouble() * 2 - 1;
                lp = lp * (0.45f + 0.2f * body) + n * (0.55f - 0.2f * body);
                float env = Mathf.Exp(-t * (22f / body)) * (t < 0.003f ? t / 0.003f : 1f);
                d[i] = Mathf.Clamp((lp * 1.5f + Mathf.Sin(2 * Mathf.PI * (55f + 30f / body) * t) * Mathf.Exp(-t * 28f) * body) * env, -1f, 1f);
            }
            return Make("Gunshot", d);
        }

        public static AudioClip Pistol => pistol ??= Gunshot(1f, 0.3f, 11);
        public static AudioClip Shotgun => shotgun ??= Gunshot(1.9f, 0.55f, 23);
        public static AudioClip SMG => smg ??= Gunshot(0.7f, 0.18f, 31);
        public static AudioClip Rifle => rifle ??= Gunshot(1.35f, 0.4f, 47);

        public static AudioClip Thud => thud ??= Build(Rate / 6, (t, r) => (Mathf.Sin(2 * Mathf.PI * 90f * t) * 0.8f + r * 0.35f) * Mathf.Exp(-t * 30f));
        public static AudioClip Click => click ??= Build(Rate / 20, (t, r) => r * Mathf.Exp(-t * 300f) * 0.6f);
        public static AudioClip Ding => ding ??= Build(Rate / 2, (t, r) => (Mathf.Sin(2 * Mathf.PI * 1318f * t) + 0.5f * Mathf.Sin(2 * Mathf.PI * 1976f * t)) * Mathf.Exp(-t * 6f) * 0.4f);
        public static AudioClip Pickup => pickup ??= Build(Rate / 5, (t, r) => Mathf.Sin(2 * Mathf.PI * (700f + t * 2400f) * t) * Mathf.Exp(-t * 12f) * 0.4f);

        /// <summary>Two-tone US-style wail/yelp loop (2 s).</summary>
        public static AudioClip Siren => siren ??= Build(Rate * 2, (t, r) =>
        {
            float f = Mathf.Lerp(650f, 1350f, 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f * 0.5f));
            return Mathf.Sign(Mathf.Sin(2 * Mathf.PI * f * t)) * 0.18f + Mathf.Sin(2 * Mathf.PI * f * t) * 0.12f;
        });

        static AudioClip Build(int len, System.Func<float, float, float> f)
        {
            var d = new float[len]; var rnd = new System.Random(5);
            // Phase-continuous oscillators: integrate frequency where needed by sampling f directly (fine for short SFX).
            for (int i = 0; i < len; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, (float)rnd.NextDouble() * 2 - 1), -1f, 1f);
            return Make("Synth", d);
        }

        static AudioClip Make(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
