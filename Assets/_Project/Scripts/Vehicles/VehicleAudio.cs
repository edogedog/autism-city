using UnityEngine;

namespace SundownCounty.Vehicles
{
    /// <summary>
    /// PLACEHOLDER engine + tyre audio synthesised at runtime (no engine recordings in the project yet).
    /// Assign real loops to engineClip / skidClip and they are used instead.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class VehicleAudio : MonoBehaviour
    {
        public AudioClip engineClip;
        public AudioClip skidClip;

        VehicleController vehicle;
        AudioSource engine, skid;
        static AudioClip synthEngine, synthSkid;

        void Awake()
        {
            vehicle = GetComponent<VehicleController>();
            engine = MakeSource(engineClip ? engineClip : (synthEngine ??= SynthEngine()), 0.35f);
            skid = MakeSource(skidClip ? skidClip : (synthSkid ??= SynthNoise()), 0f);
        }

        AudioSource MakeSource(AudioClip clip, float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.volume = vol; s.spatialBlend = 1f;
            s.minDistance = 4f; s.maxDistance = 70f; s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0.6f;
            s.Play();
            return s;
        }

        void Update()
        {
            var d = vehicle.definition;
            if (!d) return;
            float speed01 = Mathf.Clamp01(Mathf.Abs(vehicle.ForwardSpeed) / (d.topSpeedKmh / 3.6f));
            // Fake gearbox: pitch saw-tooths through 5 gears.
            float gear = speed01 * 5f;
            float inGear = gear - Mathf.Floor(gear);
            float rpm = Mathf.Lerp(0.25f, 1f, inGear) * Mathf.Lerp(0.6f, 1f, speed01);
            if (speed01 < 0.02f) rpm = 0.15f + vehicle.EngineLoad * 0.3f;
            bool running = vehicle.HasDriver && vehicle.IsAlive;
            engine.pitch = Mathf.Lerp(engine.pitch, Mathf.Lerp(d.engineBasePitch, d.engineMaxPitch, rpm), 8f * Time.deltaTime);
            engine.volume = Mathf.Lerp(engine.volume, running ? 0.25f + vehicle.EngineLoad * 0.25f : 0f, 4f * Time.deltaTime);

            float slip = 0f;
            foreach (var w in vehicle.wheels)
                if (w.collider && w.collider.GetGroundHit(out var hit))
                    slip = Mathf.Max(slip, Mathf.Abs(hit.sidewaysSlip) * 1.6f, Mathf.Abs(hit.forwardSlip) * 0.8f);
            float skidVol = Mathf.Clamp01((slip - 0.35f) * 1.5f) * 0.5f;
            skid.volume = Mathf.Lerp(skid.volume, skidVol, 10f * Time.deltaTime);
        }

        static AudioClip SynthEngine()
        {
            const int rate = 22050; int n = rate; // 1s loop, 60 Hz fundamental divides evenly
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float v = 0.5f * Saw(t * 60f) + 0.3f * Mathf.Sin(2 * Mathf.PI * 120f * t) + 0.15f * Saw(t * 30f);
                data[i] = v * 0.5f;
            }
            var c = AudioClip.Create("SynthEngine", n, 1, rate, false); c.SetData(data, 0); return c;
        }

        static AudioClip SynthNoise()
        {
            const int rate = 22050; int n = rate / 2;
            var data = new float[n]; var rnd = new System.Random(7); float prev = 0;
            for (int i = 0; i < n; i++) { float w = (float)rnd.NextDouble() * 2 - 1; prev = prev * 0.6f + w * 0.4f; data[i] = prev * 0.6f; }
            var c = AudioClip.Create("SynthSkid", n, 1, rate, false); c.SetData(data, 0); return c;
        }

        static float Saw(float x) => 2f * (x - Mathf.Floor(x + 0.5f));
    }
}
