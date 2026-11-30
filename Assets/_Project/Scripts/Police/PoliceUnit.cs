using System.Collections.Generic;
using SundownCounty.Audio;
using SundownCounty.Core;
using SundownCounty.Traffic;
using SundownCounty.Vehicles;
using UnityEngine;

namespace SundownCounty.Police
{
    public enum PoliceUnitState { Responding, Pursuing, OnScene, Leaving }

    /// <summary>
    /// Police cruiser AI. Routes along the road graph toward the wanted system's last known position, switches to direct
    /// pursuit (ramming allowed) when it can see the player's car, pulls up near a player on foot and deploys officers.
    /// Siren + flashing lightbar while active. Can be carjacked (IVehicleAI).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class PoliceUnit : MonoBehaviour, IVehicleAI
    {
        public static readonly List<PoliceUnit> All = new List<PoliceUnit>();
        public GameObject officerPrefab;
        public float cruiseSpeed = 19f, pursuitSpeed = 34f;
        public Renderer[] redLights, blueLights;

        public PoliceUnitState State { get; private set; }
        public bool Deployed { get; private set; }
        public readonly List<PoliceOfficer> Officers = new List<PoliceOfficer>();
        public bool IsDriving => enabled && !jacked;

        VehicleController car;
        TrafficNetwork net;
        Transform player;
        List<int> route = new List<int>();
        int routeIdx;
        Vector3 routeGoal;
        float replanAt, hangTime, reverseUntil, lastSteer, pushUntil, carBlockTime;
        bool jacked;
        AudioSource siren;
        MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            car = GetComponent<VehicleController>();
            mpb = new MaterialPropertyBlock();
            siren = gameObject.AddComponent<AudioSource>();
            siren.clip = SynthAudio.Siren; siren.loop = true; siren.spatialBlend = 1f; siren.minDistance = 8f; siren.maxDistance = 160f; siren.volume = 0.5f; siren.dopplerLevel = 0.8f;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Begin(TrafficNetwork network, Transform target)
        {
            net = network; player = target; jacked = false; Deployed = false; Officers.Clear();
            State = PoliceUnitState.Responding;
            car.HasDriver = true; car.Repair();
            enabled = true;
            if (!siren.isPlaying) siren.Play();
            replanAt = 0f;
        }

        public Vector3 Carjack()
        {
            jacked = true; enabled = false;
            car.Throttle = 0; car.Steer = 0; car.HasDriver = false;
            siren.Stop();
            GameEvents.RaiseCrime(CrimeType.AttackCop, transform.position, player ? player.gameObject : null);
            return car.driverExit ? car.driverExit.position : transform.position;
        }

        public bool CanSee(Vector3 p, float range)
        {
            if (jacked) return false;
            Vector3 eye = transform.position + Vector3.up * 1.4f;
            if ((p - eye).sqrMagnitude > range * range) return false;
            return !Physics.Linecast(eye, p, out var hit, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore)
                   || hit.collider.transform.IsChildOf(transform) || HitsPlayer(hit);
        }

        public void Leave() { State = PoliceUnitState.Leaving; siren.Stop(); }
        public string Diagnose() => $"{name} state={State} pos=({transform.position.x:0},{transform.position.z:0}) v={car.ForwardSpeed:0.0} thr={car.Throttle:0.00} steer={car.Steer:0.00} route={routeIdx}/{route.Count} hang={hangTime:0.0} rev={(Time.time < reverseUntil)}";

        Rigidbody PlayerCarRb() => player && player.parent ? player.GetComponentInParent<Rigidbody>() : null;
        bool HitsPlayer(RaycastHit h) => player && (h.collider.transform.IsChildOf(player) || (PlayerCarRb() && h.rigidbody == PlayerCarRb()));

        void Update()
        {
            FlashLights();
            if (!net || !player || jacked) return;
            var ws = WantedSystem.Instance;
            if (State == PoliceUnitState.Leaving || ws == null || ws.Stars == 0) { DriveTo(transform.position + transform.forward * 30f, 10f, false); return; }

            bool playerInCar = player.parent != null;
            Vector3 target = ws.PlayerSeen ? player.position : ws.LastKnownPosition;
            float dist = Vector3.Distance(transform.position, target);

            if (State == PoliceUnitState.OnScene)
            {
                car.Throttle = 0f; car.Handbrake = true;
                // Back on the road if the player drives off.
                if (playerInCar && dist > 40f) { State = PoliceUnitState.Responding; Deployed = false; }
                return;
            }

            // Suspect on foot: drive to the street point nearest the target, park, and send officers in on foot.
            Vector3 parkAt = net.NearestRoadPoint(target);
            float toPark = Vector3.Distance(Flat(transform.position), Flat(parkAt));
            if (!playerInCar && ((ws.PlayerSeen && dist < 22f) || (toPark < 9f && dist < 60f)))
            {
                car.Throttle = car.ForwardSpeed > 1f ? -1f : 0f; car.Handbrake = car.ForwardSpeed < 1.5f;
                if (car.SpeedKmh < 4f) Deploy();
                return;
            }
            if (!playerInCar && dist < 70f && !ws.PlayerSeen)
            {
                State = PoliceUnitState.Responding;
                FollowRoute(parkAt, ws.Stars);
                return;
            }

            if (playerInCar && ws.PlayerSeen && dist < 60f)
            {
                State = PoliceUnitState.Pursuing;
                var prb = player.GetComponentInParent<Rigidbody>();
                Vector3 lead = target + (prb ? prb.linearVelocity * 0.6f : Vector3.zero);
                DriveTo(lead, pursuitSpeed * (ws.Stars >= 4 ? 1.15f : 1f), true);
                return;
            }

            State = PoliceUnitState.Responding;
            FollowRoute(playerInCar ? target : parkAt, ws.Stars);
        }

        void FollowRoute(Vector3 goal, int stars)
        {
            if (Time.time > replanAt || (goal - routeGoal).sqrMagnitude > 400f)
            {
                replanAt = Time.time + 3f; routeGoal = goal;
                // Plan from the junction AHEAD (re-planning from the nearest one made cars turn back to where they'd been).
                route = net.FindPath(JunctionAhead(), net.NearestJunction(goal));
                routeIdx = 0;
            }
            Vector3 tgt = goal;
            Vector3 fwd = Flat(transform.forward).normalized;
            while (routeIdx < route.Count)
            {
                Vector3 j = net.junctions[route[routeIdx]].position;
                Vector3 to = Flat(j - transform.position);
                bool passed = to.sqrMagnitude < 100f || (Vector3.Dot(to, fwd) < 0f && to.sqrMagnitude < 900f);
                if (passed && routeIdx < route.Count - 1) { routeIdx++; continue; }
                tgt = j; break;
            }
            if (routeIdx >= route.Count - 1 && Flat(goal - transform.position).sqrMagnitude < 900f) tgt = goal;
            DriveTo(tgt, cruiseSpeed * (1f + 0.1f * stars), false);
        }

        int JunctionAhead()
        {
            Vector3 fwd = Flat(transform.forward).normalized;
            int best = net.NearestJunction(transform.position); float bd = float.MaxValue;
            for (int i = 0; i < net.junctions.Count; i++)
            {
                Vector3 to = Flat(net.junctions[i].position - transform.position);
                float d = to.magnitude;
                if (d < 8f || d > 140f || Vector3.Dot(to / d, fwd) < 0.3f) continue;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        void DriveTo(Vector3 target, float speedCap, bool ram)
        {
            Vector3 local = transform.InverseTransformPoint(new Vector3(target.x, transform.position.y, target.z));
            float angle = Mathf.Atan2(local.x, Mathf.Max(local.z, -2f)) * Mathf.Rad2Deg;
            float maxSteer = car.definition ? car.definition.maxSteerAngle : 32f;
            car.Steer = Mathf.Clamp(angle / maxSteer, -1f, 1f);
            float speed = car.ForwardSpeed;
            float desired = Mathf.Lerp(speedCap, 7f, Mathf.Clamp01(Mathf.Abs(angle) / 70f));

            // Obstacles: brake for people/traffic (not for the player's car when ramming).
            float look = 4f + Mathf.Max(0, speed) * 1.2f;
            Vector3 origin = transform.position + transform.forward * 2.2f + Vector3.up * 0.9f;
            int n = Physics.BoxCastNonAlloc(origin, new Vector3(0.8f, 0.45f, 0.3f), transform.forward, hits, transform.rotation, look, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool blockedByCar = false;
            bool shoving = Time.time < pushUntil;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c.transform.IsChildOf(transform)) continue;
                if (!(hits[i].rigidbody || c is CharacterController)) continue;
                if (ram && PlayerCarRb() && hits[i].rigidbody == PlayerCarRb()) continue;   // ramming the suspect is the point
                bool isCar = hits[i].rigidbody && hits[i].rigidbody.GetComponent<VehicleController>();
                if (isCar && shoving) continue;   // lights & siren: shove through traffic (never through people)
                if (isCar && hits[i].distance < 6f) blockedByCar = true;
                nearest = Mathf.Min(nearest, hits[i].distance);
            }
            if (nearest < float.MaxValue) desired = Mathf.Min(desired, Mathf.Sqrt(2f * 7f * Mathf.Max(0f, nearest - 2.5f)));
            carBlockTime = blockedByCar && speed < 2f ? carBlockTime + Time.deltaTime : 0f;
            if (carBlockTime > 1.5f) { pushUntil = Time.time + 3f; carBlockTime = 0f; }

            // Unstick (reverse with opposite lock).
            bool pushing = car.Throttle > 0.3f && Mathf.Abs(speed) < 0.4f;
            hangTime = pushing ? hangTime + Time.deltaTime : 0f;
            if (hangTime > 2f) { reverseUntil = Time.time + 1.4f; hangTime = 0f; lastSteer = car.Steer; }
            if (Time.time < reverseUntil) { car.Handbrake = false; car.Throttle = -0.8f; car.Steer = -lastSteer; return; }

            car.Handbrake = false;
            float err = desired - speed;
            car.Throttle = err > 0.5f ? Mathf.Clamp(err * 0.3f, 0.3f, 1f) : (err < -1f ? (speed > 1.2f ? -Mathf.Clamp(-err * 0.25f, 0.2f, 1f) : 0f) : 0.1f);
        }

        void Deploy()
        {
            if (Deployed) { State = PoliceUnitState.OnScene; return; }
            Deployed = true; State = PoliceUnitState.OnScene;
            if (!officerPrefab) return;
            foreach (var exit in new[] { car.driverExit, car.passengerExit })
            {
                if (!exit) continue;
                Vector3 p = exit.position;
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas)) p = hit.position;
                var go = Instantiate(officerPrefab, p, transform.rotation);
                var o = go.GetComponent<PoliceOfficer>();
                o.Activate(player, this);
                Officers.Add(o);
            }
        }

        void FlashLights()
        {
            bool on = enabled && !jacked && State != PoliceUnitState.Leaving;
            bool phase = Mathf.Repeat(Time.time * 4f, 1f) < 0.5f;
            Set(redLights, on && phase ? new Color(8, 0.2f, 0.1f) : new Color(0.3f, 0, 0));
            Set(blueLights, on && !phase ? new Color(0.2f, 0.6f, 9) : new Color(0, 0, 0.3f));
        }

        void Set(Renderer[] rs, Color c)
        {
            if (rs == null) return;
            foreach (var r in rs) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetColor(EmissionId, c); r.SetPropertyBlock(mpb); }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
