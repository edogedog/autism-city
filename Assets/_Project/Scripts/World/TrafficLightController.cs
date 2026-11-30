using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    public enum SignalState { Green, Yellow, Red }

    /// <summary>
    /// Traffic signal for one intersection: two phases (north-south / east-west).
    /// Traffic AI queries <see cref="CanGo"/> with its travel direction.
    /// </summary>
    public class TrafficLightController : MonoBehaviour
    {
        public float greenTime = 12f, yellowTime = 3f, allRedTime = 1.5f;
        public Renderer[] nsRed, nsYellow, nsGreen, ewRed, ewYellow, ewGreen;
        public static readonly List<TrafficLightController> All = new List<TrafficLightController>();

        public SignalState NorthSouth { get; private set; }
        public SignalState EastWest { get; private set; }

        float timer; int phase;
        MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        void Awake() { mpb = new MaterialPropertyBlock(); timer = Random.Range(0f, greenTime); Apply(); }

        void Update()
        {
            timer += Time.deltaTime;
            float[] durations = { greenTime, yellowTime, allRedTime, greenTime, yellowTime, allRedTime };
            if (timer >= durations[phase]) { timer = 0; phase = (phase + 1) % 6; Apply(); }
        }

        void Apply()
        {
            NorthSouth = phase == 0 ? SignalState.Green : phase == 1 ? SignalState.Yellow : SignalState.Red;
            EastWest = phase == 3 ? SignalState.Green : phase == 4 ? SignalState.Yellow : SignalState.Red;
            Light(nsRed, NorthSouth == SignalState.Red, new Color(6, 0.2f, 0.1f));
            Light(nsYellow, NorthSouth == SignalState.Yellow, new Color(6, 3.5f, 0));
            Light(nsGreen, NorthSouth == SignalState.Green, new Color(0.2f, 6, 1.5f));
            Light(ewRed, EastWest == SignalState.Red, new Color(6, 0.2f, 0.1f));
            Light(ewYellow, EastWest == SignalState.Yellow, new Color(6, 3.5f, 0));
            Light(ewGreen, EastWest == SignalState.Green, new Color(0.2f, 6, 1.5f));
        }

        void Light(Renderer[] rs, bool on, Color c)
        {
            if (rs == null) return;
            foreach (var r in rs)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb); mpb.SetColor(EmissionId, on ? c : c * 0.02f); r.SetPropertyBlock(mpb);
            }
        }

        /// <summary>True if a vehicle moving along <paramref name="dir"/> may enter the intersection.</summary>
        public bool CanGo(Vector3 dir)
        {
            bool ns = Mathf.Abs(dir.z) > Mathf.Abs(dir.x);
            return (ns ? NorthSouth : EastWest) == SignalState.Green;
        }
    }

}
