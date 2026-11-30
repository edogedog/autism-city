using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Marks a named location (respawn, mission start, NPC spawn) for systems to find.</summary>
    public class WorldLocation : MonoBehaviour
    {
        public string locationId;
        public static readonly Dictionary<string, Transform> Registry = new Dictionary<string, Transform>();
        void OnEnable() { if (!string.IsNullOrEmpty(locationId)) Registry[locationId] = transform; }
        void OnDisable() { if (!string.IsNullOrEmpty(locationId) && Registry.TryGetValue(locationId, out var t) && t == transform) Registry.Remove(locationId); }
        void OnDrawGizmos() { Gizmos.color = Color.magenta; Gizmos.DrawWireSphere(transform.position, 0.5f); }
    }
}
