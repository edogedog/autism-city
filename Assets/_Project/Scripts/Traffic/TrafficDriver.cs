using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.Vehicles;
using UnityEngine;

namespace SundownCounty.Traffic
{
    /// <summary>
    /// AI driver for a VehicleController: follows lanes of the TrafficNetwork, obeys signals, keeps distance
    /// to cars/pedestrians/player ahead, turns through junctions. Disabled when the car is carjacked.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class TrafficDriver : MonoBehaviour, IVehicleAI
    {
        public float cruiseSpeed = 12f;      // m/s (~43 km/h)
        public float turnSpeed = 5.5f;
        public float comfortableDecel = 4.5f;

        public bool IsStuck => stuckTime > 15f;
        public bool IsFlipped => flippedTime > 3f;
        /// <summary>Strayed far from its lane/turn path (missed a turn, pushed off the road) for a while.</summary>
        public bool IsOffRoute => offRouteTime > 3f;
        /// <summary>Approaching a dead end: the manager recycles it if unseen instead of making it U-turn.</summary>
        public bool NearDeadEnd { get; private set; }
        public bool Released { get; private set; }  // carjacked / no longer traffic
        public bool WaitingAtSignal { get; private set; }
        /// <summary>Random right-of-way rank: in a standoff only the higher-priority car creeps forward.</summary>
        public float Priority { get; private set; }

        VehicleController car;
        TrafficNetwork net;
        int from, to, next;
        float laneOff, nextLaneOff;
        bool turning;
        readonly List<Vector3> path = new List<Vector3>();
        int pathIdx;
        float stuckTime, flippedTime, blockedByCarTime, nudgeUntil, offRouteTime;
        float OuterLane => net.laneOffsets[net.laneOffsets.Length - 1];

        /// <summary>Dead ends need the full road width to U-turn: approach and leave in the outer lane.</summary>
        void PrepareForJunction()
        {
            if (net.junctions[to].deadEnd) { laneOff = OuterLane; nextLaneOff = OuterLane; }
            else if (net.junctions[next].deadEnd) nextLaneOff = OuterLane;
        }
        System.Random rng;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public static readonly List<TrafficDriver> All = new List<TrafficDriver>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }
        float reverseUntil, staticHangTime, lastSteer;
        public bool Turning => turning;
        public int FromJ => from; public int ToJ => to;

        /// <summary>Gate at the stop line: exit lane clear, and left turns yield to oncoming traffic.</summary>
        bool CanEnterJunction()
        {
            Vector3 dIn = net.Dir(from, to), dOut = net.Dir(to, next);
            Vector3 exit = net.LaneStart(to, next, nextLaneOff);
            foreach (var o in All)
            {
                if (o == this || !o.IsDriving) continue;
                Vector3 op = o.transform.position;
                // Don't block the box: someone stopped right where we'd exit.
                if (Flat(op - exit).sqrMagnitude < 16f && o.car.SpeedKmh < 5f) return false;
                // Left turn (cross.y < 0) yields to oncoming cars approaching or crossing the same junction.
                if (Vector3.Cross(dIn, dOut).y < -0.5f && o.to == to && !o.turning && Vector3.Dot(net.Dir(o.from, o.to), dIn) < -0.9f)
                {
                    float d = Flat(op - net.junctions[to].position).magnitude;
                    if (d < 32f && !o.WaitingAtSignal) return false;
                }
            }
            return true;
        }

        void Awake()
        {
            car = GetComponent<VehicleController>();
            rng = new System.Random(Random.Range(1, int.MaxValue));
        }

        public void Begin(TrafficNetwork network, int a, int b, float lane)
        {
            net = network; from = a; to = b; laneOff = lane;
            Released = false; turning = false; stuckTime = flippedTime = offRouteTime = 0; NearDeadEnd = false;
            Priority = Random.value;
            cruiseSpeed = Random.Range(10.5f, 13.5f);
            next = net.PickNext(from, to, rng);
            nextLaneOff = net.laneOffsets[rng.Next(net.laneOffsets.Length)];
            PrepareForJunction();
            path.Clear(); path.Add(net.LaneEnd(from, to, laneOff)); pathIdx = 0;
            car.HasDriver = true;
            enabled = true;
        }

        public bool IsDriving => enabled && !Released;

        /// <summary>Player steals the car: AI stops driving; returns the exit point for the ejected driver.</summary>
        public Vector3 Carjack()
        {
            Released = true;
            enabled = false;
            car.Throttle = 0; car.Steer = 0; car.Handbrake = false;
            car.HasDriver = false;
            return car.driverExit ? car.driverExit.position : transform.position + transform.right * -2f;
        }

        void Update()
        {
            if (net == null || Released) return;
            Vector3 pos = transform.position; pos.y = 0;
            float speed = Mathf.Max(0f, car.ForwardSpeed);
            float desired = turning ? turnSpeed : cruiseSpeed;
            bool holding = false;      // legitimately waiting at a red light (doesn't count as stuck)
            bool nudging = Time.time < nudgeUntil;
            bool redAhead = false;

            if (!turning)
            {
                Vector3 end = net.LaneEnd(from, to, laneOff); end.y = 0;
                Vector3 dir = net.Dir(from, to);
                float distToEnd = Vector3.Dot(end - pos, dir);
                var sig = net.junctions[to].signal;
                bool red = sig && !sig.CanGo(dir);
                redAhead = red && distToEnd > 0.5f;
                if (red && distToEnd > 0.5f)
                {
                    // Stop smoothly at the line (don't slam on brakes for a yellow when too close).
                    float stopDist = speed * speed / (2f * comfortableDecel * 1.6f);
                    if (distToEnd > stopDist * 0.6f || speed < 4f)
                    {
                        desired = Mathf.Min(desired, Mathf.Sqrt(2f * comfortableDecel * Mathf.Max(0f, distToEnd - 1f)));
                        holding = distToEnd < 3f;
                    }
                }
                else if (distToEnd < 2.5f)
                {
                    if (CanEnterJunction())
                    {
                        net.BuildTurn(from, to, next, laneOff, nextLaneOff, path);
                        pathIdx = 0; turning = true;
                    }
                    else { desired = 0f; holding = true; }   // yielding counts like waiting at a light
                }
                if (distToEnd < 18f) desired = Mathf.Min(desired, Mathf.Lerp(turnSpeed, cruiseSpeed, distToEnd / 18f));
                NearDeadEnd = net.junctions[to].deadEnd && distToEnd < 30f;
                // Off-route: far from the lane line (sideways) or well past the stop line without turning.
                Vector3 laneStart = net.LaneStart(from, to, laneOff); laneStart.y = 0;
                Vector3 rel = pos - laneStart;
                float lateral = Mathf.Abs(Vector3.Dot(rel, TrafficNetwork.RightOf(dir)));
                bool off = lateral > 8f || distToEnd < -8f;
                offRouteTime = off ? offRouteTime + Time.deltaTime : 0f;
                LogOffRoute();
            }
            else
            {
                // A waypoint counts as reached when close OR already behind the car (no circling back for a missed point).
                Vector3 fwdFlat = Flat(transform.forward).normalized;
                while (pathIdx < path.Count - 1 && (Flat(path[pathIdx] - pos).sqrMagnitude < 9f || Vector3.Dot(Flat(path[pathIdx]) - pos, fwdFlat) < 0f)) pathIdx++;
                Vector3 last = Flat(path[path.Count - 1]);
                bool lastReached = Flat(last - pos).sqrMagnitude < 9f || (pathIdx >= path.Count - 1 && Vector3.Dot(last - pos, net.Dir(to, next)) < 0.5f);
                if (pathIdx >= path.Count - 1 && lastReached)
                {
                    // Entered the next road.
                    from = to; to = next; laneOff = nextLaneOff; turning = false;
                    next = net.PickNext(from, to, rng);
                    nextLaneOff = net.laneOffsets[rng.Next(net.laneOffsets.Length)];
                    PrepareForJunction();
                    path.Clear(); path.Add(net.LaneEnd(from, to, laneOff)); pathIdx = 0;
                }
                float nearestPathDist = float.MaxValue;
                for (int i = Mathf.Max(0, pathIdx - 1); i < path.Count; i++) nearestPathDist = Mathf.Min(nearestPathDist, Flat(path[i] - pos).magnitude);
                offRouteTime = nearestPathDist > 10f ? offRouteTime + Time.deltaTime : 0f;
                LogOffRoute();
            }

            // Obstacle ahead (cars, people, player): only dynamic things, never kerbs/poles.
            float look = 4f + speed * 1.6f;
            Vector3 fwd = transform.forward;
            float halfLen = car.definition ? car.definition.length * 0.5f : 2.3f;
            float halfW = car.definition ? car.definition.width * 0.42f : 0.8f;
            Vector3 origin = transform.position + fwd * (halfLen - 0.4f) + Vector3.up * 0.9f;
            int n = Physics.BoxCastNonAlloc(origin, new Vector3(halfW, 0.45f, 0.3f), fwd, hits, transform.rotation, look, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            TrafficDriver nearestDriver = null;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c.transform.IsChildOf(transform)) continue;
                bool dynamic = hits[i].rigidbody != null || c is CharacterController;
                if (!dynamic) continue;
                var other = hits[i].rigidbody ? hits[i].rigidbody.GetComponent<TrafficDriver>() : null;
                // Deadlock breaker: while nudging, ignore other traffic cars (never people or the player).
                if (nudging && other) continue;
                if (hits[i].distance < nearest) { nearest = hits[i].distance; nearestDriver = other; lastBlocker = c.name + "@" + hits[i].distance.ToString("0.0"); }
            }
            if (nearest == float.MaxValue) lastBlocker = "-";
            if (nearest < float.MaxValue) desired = Mathf.Min(desired, Mathf.Sqrt(2f * 6f * Mathf.Max(0f, nearest - 2.5f)));

            // Queue propagation: stuck behind someone waiting for a green = also waiting for a green.
            bool queued = nearest < 4f && nearestDriver && nearestDriver.WaitingAtSignal;
            WaitingAtSignal = holding || queued;
            // A real standoff: blocked by another traffic car that is NOT just waiting for the light.
            bool standoff = nearest < 3f && nearestDriver && !nearestDriver.WaitingAtSignal && !redAhead && Priority > nearestDriver.Priority;
            blockedByCarTime = standoff ? blockedByCarTime + Time.deltaTime : 0f;
            if (blockedByCarTime > 5f && !nudging) { nudgeUntil = Time.time + 2.5f; blockedByCarTime = 0f; nudging = true; }
            if (nudging && !redAhead) desired = Mathf.Max(desired, 3f);

            // Steering: pure pursuit on the path.
            Vector3 target = LookAhead(pos, Mathf.Clamp(speed * 0.9f, 4.5f, 12f));
            Vector3 local = transform.InverseTransformPoint(new Vector3(target.x, transform.position.y, target.z));
            float angle = Mathf.Atan2(local.x, Mathf.Max(local.z, 0.1f)) * Mathf.Rad2Deg;
            float maxSteer = car.definition ? car.definition.maxSteerAngle : 32f;
            car.Steer = Mathf.Clamp(angle / maxSteer, -1f, 1f);

            // Hung up on something static (pole, kerb, another car's flank): back up with opposite lock, then retry.
            bool pushing = car.Throttle > 0.3f && speed < 0.3f && nearest == float.MaxValue && !WaitingAtSignal;
            staticHangTime = pushing ? staticHangTime + Time.deltaTime : 0f;
            if (staticHangTime > 2.5f) { reverseUntil = Time.time + 1.6f; staticHangTime = 0f; lastSteer = car.Steer; }
            if (Time.time < reverseUntil)
            {
                car.Handbrake = false; car.Throttle = -0.7f; car.Steer = -lastSteer;
                stuckTime += Time.deltaTime;
                return;
            }

            // Longitudinal control (negative throttle = brake while rolling forward).
            if (desired < 0.4f && speed < 1.5f) { car.Throttle = 0f; car.Handbrake = true; }
            else
            {
                car.Handbrake = false;
                float err = desired - speed;
                if (err > 0.5f) car.Throttle = Mathf.Clamp(err * 0.35f, 0.15f, 0.8f);
                else if (err < -0.8f) car.Throttle = speed > 1.2f ? -Mathf.Clamp(-err * 0.3f, 0.2f, 1f) : 0f;
                else car.Throttle = 0.08f;
            }

            // Health checks for the manager.
            stuckTime = (speed < 0.3f && !WaitingAtSignal) ? stuckTime + Time.deltaTime : 0f;
            flippedTime = transform.up.y < 0.3f ? flippedTime + Time.deltaTime : 0f;
        }

        public float StuckTime => stuckTime;
        void LogOffRoute()
        {
            if (offRouteTime > 0.3f && !loggedOffRoute && DebugLog) { loggedOffRoute = true; Debug.Log($"[TrafficDebug] OFFROUTE t={Time.time:0.0} {Diagnose()} lastCollision={lastCollision}"); }
            if (offRouteTime == 0f) loggedOffRoute = false;
        }
        string lastBlocker = "-", lastCollision = "-";
        bool loggedOffRoute;
        public static bool DebugLog;
        void OnCollisionEnter(Collision c)
        {
            if (c.collider.name.Contains("Road") || c.collider.name.Contains("Ground")) return;
            lastCollision = $"{c.collider.name}(v={c.relativeVelocity.magnitude:0.0} t={Time.time:0.0} turning={turning})";
        }
        /// <summary>Debug summary for tests/logs.</summary>
        public string Diagnose() => $"{name} pos=({transform.position.x:0},{transform.position.z:0}) {from}->{to}->{next} turning={turning} lane={laneOff} speed={car.ForwardSpeed:0.0} thr={car.Throttle:0.00} hb={car.Handbrake} waitSig={WaitingAtSignal} blocker={lastBlocker} stuck={stuckTime:0.0} up={transform.up.y:0.00}";

        Vector3 LookAhead(Vector3 pos, float dist)
        {
            if (!turning)
            {
                // Project onto lane line and look ahead along it.
                Vector3 dir = net.Dir(from, to);
                Vector3 start = net.LaneStart(from, to, laneOff); start.y = 0;
                float along = Vector3.Dot(pos - start, dir);
                return start + dir * (along + dist);
            }
            Vector3 prev = pos;
            for (int i = pathIdx; i < path.Count; i++)
            {
                Vector3 p = Flat(path[i]);
                float seg = Vector3.Distance(prev, p);
                if (seg >= dist) return prev + (p - prev).normalized * dist;
                dist -= seg; prev = p;
            }
            // Past the end of the turn: continue along the next lane.
            return Flat(path[path.Count - 1]) + net.Dir(to, next) * dist;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    }
}
