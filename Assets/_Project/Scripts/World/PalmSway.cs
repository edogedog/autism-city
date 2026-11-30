using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Cheap wind sway for palm crowns (no per-vertex shader needed).</summary>
    public class PalmSway : MonoBehaviour
    {
        public float amplitude = 3.5f;
        public float frequency = 0.6f;
        float seed; Quaternion baseRot;
        void Awake() { seed = Random.value * 100f; baseRot = transform.localRotation; }
        void Update()
        {
            float t = Time.time * frequency + seed;
            float x = (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f * amplitude;
            float z = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f * amplitude;
            transform.localRotation = baseRot * Quaternion.Euler(x, 0, z);
        }
    }

}
