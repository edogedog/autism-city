using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.NPC
{
    /// <summary>
    /// Pooled civilian population kept around the player (quality over quantity). Spawns out of view on sidewalks,
    /// despawns far/dead civilians when unseen, and spawns the angry owner when the player carjacks a car.
    /// </summary>
    public class PedestrianManager : MonoBehaviour
    {
        public GameObject[] pedestrianPrefabs;
        public int targetCount = 26;
        public float spawnMin = 28f, spawnMax = 85f, despawnDistance = 115f;

        public IReadOnlyList<PedestrianAI> Active => active;
        readonly List<PedestrianAI> active = new List<PedestrianAI>();
        readonly List<PedestrianAI> pool = new List<PedestrianAI>();
        Transform player; Camera cam; float nextTick;
        readonly Plane[] planes = new Plane[6];

        void OnEnable() => GameEvents.Carjacked += OnCarjacked;
        void OnDisable() => GameEvents.Carjacked -= OnCarjacked;

        void Start()
        {
            var p = GameObject.FindWithTag("Player"); if (p) player = p.transform;
            cam = Camera.main;
            if (cam) GeometryUtility.CalculateFrustumPlanes(cam, planes);
            for (int i = 0; i < targetCount; i++) TrySpawn(true);
        }

        void Update()
        {
            if (Time.time < nextTick || !player) return;
            nextTick = Time.time + 0.5f;
            cam = Camera.main;
            if (cam) GeometryUtility.CalculateFrustumPlanes(cam, planes);
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var a = active[i];
                if (!a) { active.RemoveAt(i); continue; }
                float d = Vector3.Distance(a.transform.position, player.position);
                bool unseen = !InView(a.transform.position);
                if ((d > despawnDistance && unseen) || (a.Despawnable && unseen)) { active.RemoveAt(i); a.gameObject.SetActive(false); pool.Add(a); }
            }
            if (active.Count < targetCount) TrySpawn(false);
        }

        bool InView(Vector3 p) => cam && GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up, new Vector3(1, 2, 1)));

        bool TrySpawn(bool initial)
        {
            var net = PedestrianNetwork.Instance;
            if (!net || net.walkPoints.Count == 0 || pedestrianPrefabs == null || pedestrianPrefabs.Length == 0) return false;
            Vector3 pp = player ? player.position : Vector3.zero;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 p = Random.value < 0.25f && net.hangoutPoints.Count > 0
                    ? net.hangoutPoints[Random.Range(0, net.hangoutPoints.Count)] + Random.insideUnitSphere * 2f
                    : net.walkPoints[Random.Range(0, net.walkPoints.Count)];
                float d = Vector3.Distance(p, pp);
                if (d < (initial ? 8f : spawnMin) || d > spawnMax) continue;
                if (!initial && d < 60f && InView(p)) continue;
                if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) continue;
                Spawn(hit.position);
                return true;
            }
            return false;
        }

        PedestrianAI Spawn(Vector3 pos)
        {
            PedestrianAI ped;
            if (pool.Count > 0) { int k = Random.Range(0, pool.Count); ped = pool[k]; pool.RemoveAt(k); ped.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, Random.Range(0, 360f), 0)); }
            else ped = Instantiate(pedestrianPrefabs[Random.Range(0, pedestrianPrefabs.Length)], pos, Quaternion.Euler(0, Random.Range(0, 360f), 0), transform).GetComponent<PedestrianAI>();
            ped.gameObject.SetActive(true);
            float r = Random.value;
            var pers = r < 0.45f ? Personality.Calm : r < 0.7f ? Personality.Chatty : r < 0.88f ? Personality.Nervous : Personality.Aggressive;
            ped.Activate(pers);
            active.Add(ped);
            return ped;
        }

        void OnCarjacked(GameObject vehicle, Vector3 ejectPos, GameObject thief)
        {
            if (!NavMesh.SamplePosition(ejectPos, out var hit, 4f, NavMesh.AllAreas)) return;
            var ped = Spawn(hit.position);
            ped.SayCarjacked(thief ? thief.transform.position : vehicle.transform.position);
        }
    }
}
