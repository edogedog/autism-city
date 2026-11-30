using System.Collections.Generic;
using SundownCounty.Vehicles;
using UnityEngine;

namespace SundownCounty.Traffic
{
    /// <summary>
    /// Keeps a modest, pooled population of AI cars circulating around the player: spawns out of view on random
    /// lanes, despawns far/stuck/flipped cars when unseen. Scales by count, not by map size.
    /// </summary>
    public class TrafficManager : MonoBehaviour
    {
        public GameObject[] carPrefabs;
        public int targetCount = 12;
        public float spawnMinDistance = 45f, spawnMaxDistance = 170f, despawnDistance = 215f;
        public float tickInterval = 0.4f;

        public IReadOnlyList<TrafficDriver> Active => active;

        readonly List<TrafficDriver> active = new List<TrafficDriver>();
        readonly List<TrafficDriver> pool = new List<TrafficDriver>();
        TrafficNetwork net;
        Transform player;
        Camera cam;
        float nextTick;
        readonly Plane[] planes = new Plane[6];
        System.Random rng = new System.Random(42);

        void Start()
        {
            net = TrafficNetwork.Instance ? TrafficNetwork.Instance : FindAnyObjectByType<TrafficNetwork>();
            var p = GameObject.FindWithTag("Player"); if (p) player = p.transform;
            // Seed the streets immediately so the town doesn't start empty (spawn may be visible on frame 1 only).
            for (int i = 0; i < targetCount; i++) TrySpawn(true);
        }

        void Update()
        {
            if (Time.time < nextTick || net == null || player == null) return;
            nextTick = Time.time + tickInterval;
            cam = Camera.main;
            if (cam) GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 pp = player.position;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var d = active[i];
                if (!d) { active.RemoveAt(i); continue; }
                if (d.Released) { active.RemoveAt(i); continue; } // player's now; leave it in the world
                float dist = Vector3.Distance(d.transform.position, pp);
                bool unseen = !Visible(d.gameObject);
                bool broken = d.IsStuck || d.IsFlipped || d.IsOffRoute || d.NearDeadEnd;
                if ((dist > despawnDistance && unseen) || (broken && unseen && dist > 12f))
                    Despawn(i);
            }
            if (active.Count < targetCount) TrySpawn(false);
        }

        bool Visible(GameObject go)
        {
            if (!cam) return false;
            var r = go.GetComponentInChildren<Renderer>();
            return r && GeometryUtility.TestPlanesAABB(planes, r.bounds);
        }

        void Despawn(int i)
        {
            var d = active[i];
            active.RemoveAt(i);
            d.gameObject.SetActive(false);
            pool.Add(d);
        }

        bool TrySpawn(bool initial)
        {
            if (carPrefabs == null || carPrefabs.Length == 0 || net.junctions.Count < 2) return false;
            Vector3 pp = player ? player.position : Vector3.zero;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int a = rng.Next(net.junctions.Count);
                var links = net.junctions[a].links;
                if (links.Count == 0) continue;
                int b = links[rng.Next(links.Count)];
                float lane = net.laneOffsets[rng.Next(net.laneOffsets.Length)];
                Vector3 s = net.LaneStart(a, b, lane), e = net.LaneEnd(a, b, lane);
                if (Vector3.Dot(e - s, net.Dir(a, b)) < 8f) continue;
                if (net.junctions[b].deadEnd) continue; // never spawn heading into a dead end
                Vector3 pos = Vector3.Lerp(s, e, (float)(0.1 + rng.NextDouble() * 0.6));
                float dist = Vector3.Distance(pos, pp);
                float min = initial ? 20f : spawnMinDistance;
                if (dist < min || dist > spawnMaxDistance) continue;
                if (!initial && cam && dist < 110f && InView(pos)) continue;
                if (Occupied(pos)) continue;
                Spawn(pos, a, b, lane);
                return true;
            }
            return false;
        }

        bool InView(Vector3 p) => GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up, new Vector3(5, 2, 5)));

        static readonly Collider[] overlap = new Collider[16];
        bool Occupied(Vector3 p)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up, 6f, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (overlap[i].attachedRigidbody || overlap[i] is CharacterController) return true;
            return false;
        }

        void Spawn(Vector3 pos, int a, int b, float lane)
        {
            TrafficDriver d = null;
            Vector3 dir = net.Dir(a, b);
            Vector3 p = pos + Vector3.up * 0.15f;
            Quaternion r = Quaternion.LookRotation(dir);
            if (pool.Count > 0) { int k = rng.Next(pool.Count); d = pool[k]; pool.RemoveAt(k); }
            else
            {
                // Instantiate directly at the spawn pose: an interpolated Rigidbody moved via its transform afterwards
                // can snap back to where it was created (this once stacked every car at the origin).
                var prefab = carPrefabs[rng.Next(carPrefabs.Length)];
                var go = Instantiate(prefab, p, r, transform);
                d = go.GetComponent<TrafficDriver>();
                if (!d) d = go.AddComponent<TrafficDriver>();
            }
            var rb = d.GetComponent<Rigidbody>();
            d.transform.SetPositionAndRotation(p, r);
            rb.position = p; rb.rotation = r;
            d.gameObject.SetActive(true);
            rb.linearVelocity = dir * 7f; rb.angularVelocity = Vector3.zero;
            var vc = d.GetComponent<VehicleController>(); vc.Repair();
            d.Begin(net, a, b, lane);
            active.Add(d);
        }
    }
}
