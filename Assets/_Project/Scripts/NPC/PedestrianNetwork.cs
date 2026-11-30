using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.NPC
{
    /// <summary>Where civilians like to be: sidewalk waypoints, hangout spots outside businesses, benches.</summary>
    public class PedestrianNetwork : MonoBehaviour
    {
        public List<Vector3> walkPoints = new List<Vector3>();
        public List<Vector3> hangoutPoints = new List<Vector3>();
        public List<Transform> benchSeats = new List<Transform>();

        public static PedestrianNetwork Instance { get; private set; }
        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        readonly HashSet<Transform> occupied = new HashSet<Transform>();

        public Vector3 RandomWalkPointNear(Vector3 from, float maxDist)
        {
            for (int i = 0; i < 10; i++)
            {
                var p = walkPoints[Random.Range(0, walkPoints.Count)];
                if ((p - from).sqrMagnitude < maxDist * maxDist) return p;
            }
            return walkPoints[Random.Range(0, walkPoints.Count)];
        }

        public bool TryClaimBench(Vector3 near, float maxDist, out Transform seat)
        {
            seat = null; float best = maxDist * maxDist;
            foreach (var s in benchSeats)
            {
                if (!s || occupied.Contains(s)) continue;
                float d = (s.position - near).sqrMagnitude;
                if (d < best) { best = d; seat = s; }
            }
            if (seat) occupied.Add(seat);
            return seat;
        }

        public void ReleaseBench(Transform seat) { if (seat) occupied.Remove(seat); }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan; foreach (var p in walkPoints) Gizmos.DrawSphere(p, 0.3f);
            Gizmos.color = Color.magenta; foreach (var p in hangoutPoints) Gizmos.DrawSphere(p, 0.5f);
        }
    }
}
