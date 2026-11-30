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
        public bool Released { get; private set; }  // carjacked / no longer traffic
        public bool WaitingAtSignal { get; private set; }

        VehicleController car;
        TrafficNetwork net;
        int from, to, next;
        float laneOff, nextLaneOff;
        bool turning;
        readonly List<Vector3> path = new List<Vector3>();
        int pathIdx;
        float stuckTime, flippedTime, blockedByCarTime, nudgeUntil;
        System.Random rng;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            car = GetComponent<VehicleController>();
            rng = new System.Random(Random.Range(1, int.MaxValue));
        }

        public void Begin(TrafficNetwork network, int a, int b, float lane)
        {
            net = network; from = a; to = b; laneOff = lane;
            Released = false; turning = false; stuckTime = flippedTime = 0;
            cruiseSpeed = Random.Range(10.5f, 13.5f);
            next = net.PickNext(from, to, rng);
            nextLaneOff = net.laneOffsets[rng.Next(net.laneOffsets.Length)];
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
                    net.BuildTurn(from, to, next, laneOff, nextLaneOff, path);
                    pathIdx = 0; turning = true;
                }
                if (distToEnd < 18f) desired = Mathf.Min(desired, Mathf.Lerp(turnSpeed, cruiseSpeed, distToEnd / 18f));
            }
            else
            {
                while (pathIdx < path.Count - 1 && Flat(path[pathIdx] - pos).sqrMagnitude < 9f) pathIdx++;
                if (pathIdx >= path.Count - 1 && Flat(path[path.Count - 1] - pos).sqrMagnitude < 9f)
                {
                    // Entered the next road.
                    from = to; to = next; laneOff = nextLaneOff; turning = false;
                    next = net.PickNext(from, to, rng);
                    nextLaneOff = net.laneOffsets[rng.Next(net.laneOffsets.Length)];
                    path.Clear(); path.Add(net.LaneEnd(from, to, laneOff)); pathIdx = 0;
                }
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
                if (hits[i].distance < nearest) { nearest = hits[i].distance; nearestDriver = other; }
            }
            if (nearest < float.MaxValue) desired = Mathf.Min(desired, Mathf.Sqrt(2f * 6f * Mathf.Max(0f, nearest - 2.5f)));

            // Queue propagation: stuck behind someone waiting for a green = also waiting for a green.
            bool queued = nearest < 4f && nearestDriver && nearestDriver.WaitingAtSignal;
            WaitingAtSignal = holding || queued;
            // A real standoff: blocked by another traffic car that is NOT just waiting for the light.
            bool standoff = nearest < 3f && nearestDriver && !nearestDriver.WaitingAtSignal && !redAhead;
            blockedByCarTime = standoff ? blockedByCarTime + Time.deltaTime : 0f;
            if (blockedByCarTime > 5f && !nudging) { nudgeUntil = Time.time + 2.5f; blockedByCarTime = 0f; nudging = true; }
            if (nudging && !redAhead) desired = Mathf.Max(desired, 3f);

            // Steering: pure pursuit on the path.
            Vector3 target = LookAhead(pos, Mathf.Clamp(speed * 0.9f, 4.5f, 12f));
            Vector3 local = transform.InverseTransformPoint(new Vector3(target.x, transform.position.y, target.z));
            float angle = Mathf.Atan2(local.x, Mathf.Max(local.z, 0.1f)) * Mathf.Rad2Deg;
            float maxSteer = car.definition ? car.definition.maxSteerAngle : 32f;
            car.Steer = Mathf.Clamp(angle / maxSteer, -1f, 1f);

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
