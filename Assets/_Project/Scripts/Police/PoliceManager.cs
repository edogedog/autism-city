using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.Traffic;
using UnityEngine;

namespace SundownCounty.Police
{
    /// <summary>
    /// Spawns police units for the current wanted level (scaled for a small map: 1 cruiser per star, max 4; 4★+ adds faster
    /// SUV units). Units appear out of sight on the road network and drive in; they're recycled when the heat is off.
    /// </summary>
    public class PoliceManager : MonoBehaviour
    {
        public GameObject cruiserPrefab, suvPrefab;
        public int maxUnits = 4;
        public float spawnMin = 70f, spawnMax = 150f, despawnDistance = 230f;

        public IReadOnlyList<PoliceUnit> Units => units;
        readonly List<PoliceUnit> units = new List<PoliceUnit>();
        TrafficNetwork net; Transform player; Camera cam;
        float nextTick;
        readonly Plane[] planes = new Plane[6];

        void Start()
        {
            net = TrafficNetwork.Instance ? TrafficNetwork.Instance : FindAnyObjectByType<TrafficNetwork>();
            var p = GameObject.FindWithTag("Player"); player = p ? p.transform : null;
        }

        int Desired(int stars) => stars <= 0 ? 0 : Mathf.Min(maxUnits, stars);

        void Update()
        {
            if (Time.time < nextTick || !net || !player) return;
            nextTick = Time.time + 0.5f;
            cam = Camera.main;
            if (cam) GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var ws = WantedSystem.Instance;
            int stars = ws ? ws.Stars : 0;

            for (int i = units.Count - 1; i >= 0; i--)
            {
                var u = units[i];
                if (!u) { units.RemoveAt(i); continue; }
                float d = Vector3.Distance(u.transform.position, player.position);
                bool unseen = !InView(u.transform.position);
                if (player.IsChildOf(u.transform)) continue; // player is driving this (stolen) cruiser
                if ((stars == 0 && unseen && d > 40f) || (d > despawnDistance && unseen) || (!u.IsDriving && !u.Deployed && unseen))
                {
                    foreach (var o in u.Officers) if (o) Destroy(o.gameObject);
                    Destroy(u.gameObject);
                    units.RemoveAt(i);
                }
            }
            int driving = 0; foreach (var u in units) if (u.IsDriving) driving++;
            if (driving < Desired(stars)) TrySpawn(stars);
        }

        bool InView(Vector3 p) => cam && GeometryUtility.TestPlanesAABB(planes, new Bounds(p + Vector3.up, new Vector3(5, 2, 5)));

        void TrySpawn(int stars)
        {
            var ws = WantedSystem.Instance;
            Vector3 focus = ws ? ws.LastKnownPosition : player.position;
            int near = 0, far = 0, seen = 0;
            for (int attempt = 0; attempt < 14; attempt++)
            {
                int a = Random.Range(0, net.junctions.Count);
                var links = net.junctions[a].links; if (links.Count == 0) continue;
                int b = links[Random.Range(0, links.Count)];
                Vector3 pos = Vector3.Lerp(net.LaneStart(a, b, net.laneOffsets[0]), net.LaneEnd(a, b, net.laneOffsets[0]), Random.Range(0.2f, 0.8f));
                float d = Vector3.Distance(pos, focus);
                if (d < spawnMin) { near++; continue; }
                if (d > spawnMax) { far++; continue; }
                if (InView(pos)) { seen++; continue; }
                var prefab = stars >= 4 && suvPrefab && Random.value < 0.6f ? suvPrefab : cruiserPrefab;
                Quaternion rot = Quaternion.LookRotation(net.Dir(a, b));
                var go = Instantiate(prefab, pos + Vector3.up * 0.15f, rot, transform);
                var rb = go.GetComponent<Rigidbody>(); rb.position = pos + Vector3.up * 0.15f; rb.rotation = rot;
                var unit = go.GetComponent<PoliceUnit>();
                unit.Begin(net, player);
                units.Add(unit);
                return;
            }
            LastSpawnFail = $"focus=({focus.x:0},{focus.z:0}) tooNear={near} tooFar={far} inView={seen}";
        }

        public string LastSpawnFail { get; private set; } = "";

        /// <summary>Busted/wasted: everyone leaves; on-foot officers go home.</summary>
        public void StandDown()
        {
            foreach (var u in units) if (u) { u.Leave(); foreach (var o in u.Officers) if (o) Destroy(o.gameObject, 2f); }
        }
    }
}
