using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Axis-aligned body of water (ocean, pools). Used for swimming and later boats.</summary>
    public class WaterVolume : MonoBehaviour
    {
        public Vector3 size = new Vector3(100, 10, 100); // centered XZ, top = transform.y
        static readonly List<WaterVolume> all = new List<WaterVolume>();
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static bool TryGetSurface(Vector3 p, out float surfaceY)
        {
            foreach (var w in all)
            {
                Vector3 c = w.transform.position;
                if (Mathf.Abs(p.x - c.x) <= w.size.x * 0.5f && Mathf.Abs(p.z - c.z) <= w.size.z * 0.5f && p.y > c.y - w.size.y)
                { surfaceY = c.y; return true; }
            }
            surfaceY = 0; return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0, 0.5f, 1f, 0.3f);
            Gizmos.DrawCube(transform.position - Vector3.up * size.y * 0.5f, size);
        }
    }

}
