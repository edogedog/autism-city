using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Street lamp: turns on at night, off by day.</summary>
    public class StreetLamp : MonoBehaviour
    {
        public Light lamp;
        public Renderer bulb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;
        void Awake() { mpb = new MaterialPropertyBlock(); Set(DayNightCycle.IsNight); }
        void OnEnable() => GameEvents.NightChanged += Set;
        void OnDisable() => GameEvents.NightChanged -= Set;
        void Set(bool on)
        {
            if (lamp) lamp.enabled = on;
            if (bulb) { bulb.GetPropertyBlock(mpb); mpb.SetColor(EmissionId, on ? new Color(5f, 3.6f, 1.8f) : Color.black); bulb.SetPropertyBlock(mpb); }
        }
    }

}
