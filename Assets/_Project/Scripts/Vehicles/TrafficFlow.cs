using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    public sealed partial class Vehicle
    {
        // Fields the traffic, police crew and street code attach to every car.
        public float headway = 1, doorTimer, crewTime;
        public double escapeUntil, deployAfter, bumpedUntil, yieldUntil;
        public bool bailing;
        public string crewPhase = "drive";
        public Pedestrian officer;
        public (Vector2 start, Vector2 mid, Vector2 end)? curve; public float curveT; public Vector2Int? junction;
        public (float x, float y, float z, float yaw)? oldPose;
        public Vector2 boardStart;
    }

    /// <summary>traffic_flow.py: right-hand traffic, queued junctions, curved turns and oriented vehicle contacts.</summary>
    public sealed class TrafficFlow
    {
        public const float LANE = 2.45f, TURN = 8.75f;

        static Vector2 Axis(Vector2 a, Vector2 b) { float span = Mathx.Dist(a, b); return new Vector2((b.x - a.x) / span, (b.y - a.y) / span); }

        static Vector2 LanePoint(Vector2 node, Vector2 forward, float along)
        {
            float x = forward.x, z = forward.y;
            return new Vector2(node.x + z * LANE + x * along, node.y - x * LANE + z * along);
        }

        readonly Population pop;
        // Ordered like the original's dicts: junction -> (car -> request time), in first-request order.
        readonly Dictionary<Vector2Int, List<(Vehicle car, double time)>> requests = new Dictionary<Vector2Int, List<(Vehicle, double)>>();
        readonly Dictionary<Vector2Int, Vehicle> active = new Dictionary<Vector2Int, Vehicle>();

        public TrafficFlow(Population pop) { this.pop = pop; }

        bool Eligible(Vehicle c, Vector2Int node)
            => pop.cars.Contains(c) && (c.role == "traffic" || c.role == "patrol") && !c.dead && c != pop.g.car && c != pop.g.entry.target
               && (c.nodeTo == node || c.junction == node);

        bool MayEnter(Vehicle c, Vector2Int node)
        {
            active.TryGetValue(node, out var owner);
            if (owner != null && !Eligible(owner, node)) { active.Remove(node); owner = null; }
            if (!requests.TryGetValue(node, out var queue)) requests[node] = queue = new List<(Vehicle, double)>();
            if (!queue.Exists(q => q.car == c)) queue.Add((c, pop.g.clock));
            queue.RemoveAll(q => !Eligible(q.car, node));
            Vehicle first = null; double bestTime = 0; float bestDist = 0;
            foreach (var (car, time) in queue)
            {
                float d = Mathx.Dist(new Vector2(car.x, car.z), node);
                if (first == null || time < bestTime || (time == bestTime && d < bestDist)) { first = car; bestTime = time; bestDist = d; }
            }
            return (owner == c || owner == null) && first == c;
        }

        void StartTurn(Vehicle c, Vector2Int a, Vector2Int b, Vector2 f)
        {
            var links = pop.g.world.links[b];
            var options = links.FindAll(n => !pop.blocks.Closed(b, n));
            if (options.Count == 0) options = links;
            var outgoing = options.FindAll(n => n != a);
            if (outgoing.Count == 0) outgoing = options;
            var weights = new List<double>(); foreach (var n in outgoing) weights.Add(Axis(b, n).Equals(f) ? 1.7 : 1);
            var nxt = pop.random.Choices(outgoing, weights);
            var o = Axis(b, nxt);
            var start = LanePoint(b, f, -TURN); var end = LanePoint(b, o, TURN);
            Vector2 mid;
            if (Mathf.Abs(f.x * o.y - f.y * o.x) > .5f) mid = f.x != 0 ? new Vector2(end.x, start.y) : new Vector2(start.x, end.y);
            else mid = new Vector2((start.x + end.x) * .5f, (start.y + end.y) * .5f);
            c.curve = (start, mid, end); c.curveT = 0; c.junction = b;
            c.nodeFrom = b; c.nodeTo = nxt; active[b] = c;
            if (requests.TryGetValue(b, out var queue)) queue.RemoveAll(q => q.car == c);
        }

        public void Drive(Vehicle c, float dt)
        {
            var g = pop.g; var w = g.world;
            if (c.nodeTo == null) { c.nodeFrom = w.Nearest(c.x, c.z); c.nodeTo = pop.random.Choice(w.links[c.nodeFrom]); }
            Vector2Int a = c.nodeFrom, b = c.nodeTo.Value;
            var f = Axis(a, b); var curve = c.curve;
            var endPoint = LanePoint(b, f, -TURN);
            float remain = (endPoint.x - c.x) * f.x + (endPoint.y - c.z) * f.y;
            float target = c.cruise * (g.clock < c.escapeUntil ? 1.23f : 1f);
            if (curve == null && remain < 22)
            {
                bool permitted = MayEnter(c, b);
                target = Mathf.Min(target, permitted ? 7.4f : Mathf.Sqrt(9 * Mathf.Max(0, remain - 2.1f)));
                if (remain <= .16f && permitted) { StartTurn(c, a, b, f); curve = c.curve; }
            }
            if (curve != null) target = Mathf.Min(target, 7.4f);
            target = pop.blocks.TrafficLimit(c, target);
            if (g.car == null && g.down == null && !g.pier.Riding && g.respawnTime == 0 && Mathf.Abs(g.py - c.y) < 1.5f)
            {
                var l = c.LocalPoint(g.px, g.pz);
                if (Mathf.Abs(l.x) < c.width * .5f + .48f && 0 < l.y && l.y < 35f)
                {
                    float gap = l.y - c.length * .5f;
                    if (gap < 2.0f) { target = 0; c.yieldUntil = g.clock + 2.8; }
                    else target = Mathf.Min(target, Mathf.Sqrt(2f * 8f * Mathf.Max(0, gap - 1.65f)));
                }
            }
            if (c.yieldUntil > g.clock) target = 0;
            foreach (var other in pop.cars)
            {
                if (other == c || Mathf.Abs(other.y - c.y) > 2) continue;
                var l = c.LocalPoint(other.x, other.z);
                if (!(0 < l.y && l.y < 34) || Mathf.Abs(l.x) > (c.width + other.width) * .46f + .18f) continue;
                float alignment = Mathf.Cos((other.yaw - c.yaw) * Mathf.Deg2Rad);
                if (curve != null && alignment < .34f && other.junction != c.junction && l.y > 6f) continue;
                float footprint = Mathf.Abs(alignment) * other.length * .5f + Mathf.Sqrt(Mathf.Max(0, 1 - alignment * alignment)) * other.width * .5f;
                float gap = l.y - c.length * .5f - footprint - 1.15f;
                target = Mathf.Min(target, Mathf.Max(0, gap / c.headway));
            }
            foreach (var p in pop.peds)
            {
                if (!p.crossing || p.dead || p.ragdoll != null || Mathf.Abs(c.x - p.x) + Mathf.Abs(c.z - p.z) > 37) continue;
                if (p.streetFrom == null || p.streetTo == null || Mathx.Dist(new Vector2(p.x, p.z), p.streetFrom.Value) < 1.15f) continue;
                float startSide = c.LocalPoint(p.streetFrom.Value.x, p.streetFrom.Value.y).x, endSide = c.LocalPoint(p.streetTo.Value.x, p.streetTo.Value.y).x;
                if (Mathf.Abs(startSide - endSide) < 8f) continue;
                float pedestrianSide = c.LocalPoint(p.x, p.z).x;
                if (pedestrianSide * endSide > 0 && Mathf.Abs(pedestrianSide) > c.width * .5f + 1f) continue;
                var near = Sidewalks.ClosestPoint(new Vector2(c.x, c.z), p.streetFrom.Value, p.streetTo.Value); var l = c.LocalPoint(near.x, near.y);
                if (Mathf.Abs(l.x) < 2.6f && 0 < l.y && l.y < 32f) target = Mathf.Min(target, Mathf.Max(0, (l.y - c.length * .5f - 1.7f) * .65f));
            }
            var dir = Mathx.Direction(c.yaw);
            float oldSpeed = Mathf.Max(0, c.vx * dir.x + c.vz * dir.y);
            float speed = Mathx.Approach(oldSpeed, target, (target < oldSpeed ? 12f : 3.8f) * dt);
            c.braking = target < oldSpeed - .55f || target < .4f;
            float step = speed * dt, oldYaw = c.yaw;
            float nx, nz, bearing;
            if (curve != null)
            {
                var (start, mid, end) = curve.Value; float u = c.curveT;
                float vx = 2 * ((1 - u) * (mid.x - start.x) + u * (end.x - mid.x));
                float vz = 2 * ((1 - u) * (mid.y - start.y) + u * (end.y - mid.y));
                u = Mathf.Min(1, u + step / Mathf.Max(1, Mathx.Hypot(vx, vz))); c.curveT = u;
                float v = 1 - u;
                float tx = v * v * start.x + 2 * u * v * mid.x + u * u * end.x, tz = v * v * start.y + 2 * u * v * mid.y + u * u * end.y;
                bearing = Mathx.Heading(v * (mid.x - start.x) + u * (end.x - mid.x), v * (mid.y - start.y) + u * (end.y - mid.y));
                // Correct a displaced car gradually, including the first frame after a collision.
                float gap = Mathx.Dist(tx, tz, c.x, c.z), scale = Mathf.Min(1, (step + dt * 2.8f) / Mathf.Max(.001f, gap));
                nx = c.x + (tx - c.x) * scale; nz = c.z + (tz - c.z) * scale;
                if (u >= 1 && gap < .55f)
                {
                    var j = c.junction.Value;
                    active.Remove(j);
                    if (requests.TryGetValue(j, out var q) && q.Count == 0) requests.Remove(j);
                    c.curve = null; c.junction = null;
                }
            }
            else
            {
                float fx = f.x, fz = f.y; var lane = LanePoint(a, f, 0);
                float lateral = (lane.x - c.x) * fz - (lane.y - c.z) * fx;
                float shift = Mathx.Clamp(lateral, -dt * 2.6f, dt * 2.6f);
                nx = c.x + fx * step + fz * shift; nz = c.z + fz * step - fx * shift; bearing = Mathx.Heading(fx, fz);
            }
            if (!w.Wall(nx, nz, c.width * .45f, c.y + .45f)) { c.x = nx; c.z = nz; }
            else speed = 0;
            c.y = w.Ground(c.x, c.z); c.yaw += Mathx.Clamp(Mathx.AngleDiff(bearing, c.yaw), -dt * 118, dt * 118);
            var nf = Mathx.Direction(c.yaw); c.vx = nf.x * speed; c.vz = nf.y * speed; c.speed = speed;
            c.steer = Mathx.Clamp(Mathx.AngleDiff(c.yaw, oldYaw) / Mathf.Max(.01f, dt * 65), -1, 1);
            c.lean = Mathx.Approach(c.lean, -c.steer * speed * .23f, dt * 18);
            c.touch = Mathf.Max(0, c.touch - dt); c.spin = Mathx.PyMod(c.spin + step / .355f * Mathf.Rad2Deg, 360f);
            c.view.Update(c, (float)g.clock);
        }

        static (float nx, float nz, float depth)? Overlap(Vehicle a, Vehicle b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float reach = (a.length + b.length) * .55f + 1;
            if (Mathf.Abs(a.y - b.y) > 2.0f || dx * dx + dz * dz > reach * reach) return null;
            var af = Mathx.Direction(a.yaw); var bf = Mathx.Direction(b.yaw);
            var ar = new Vector2(af.y, -af.x); var br = new Vector2(bf.y, -bf.x);
            float best = float.PositiveInfinity; (float, float, float)? result = null;
            foreach (var n in new[] { ar, af, br, bf })
            {
                float nx = n.x, nz = n.y;
                float span = (a.length * Mathf.Abs(nx * af.x + nz * af.y) + a.width * Mathf.Abs(nx * ar.x + nz * ar.y) +
                              b.length * Mathf.Abs(nx * bf.x + nz * bf.y) + b.width * Mathf.Abs(nx * br.x + nz * br.y)) * .5f + .035f;
                float delta = nx * dx + nz * dz, depth = span - Mathf.Abs(delta);
                if (depth <= 0) return null;
                if (depth < best) { best = depth; int sign = delta >= 0 ? 1 : -1; result = (nx * sign, nz * sign, depth); }
            }
            return result;
        }

        public static void Separate(Population pop)
        {
            var g = pop.g;
            for (int pass = 0; pass < 3; pass++)
            {
                bool moved = false;
                for (int i = 0; i < pop.cars.Count; i++)
                {
                    var a = pop.cars[i];
                    for (int jdx = i + 1; jdx < pop.cars.Count; jdx++)
                    {
                        var b = pop.cars[jdx];
                        var hit = Overlap(a, b);
                        if (hit == null) continue;
                        var (nx, nz, depth) = hit.Value; float speed = (a.vx - b.vx) * nx + (a.vz - b.vz) * nz;
                        if (a == g.car && b.role == "police") b.bumpedUntil = g.clock + 2.5;
                        if (b == g.car && a.role == "police") a.bumpedUntil = g.clock + 2.5;
                        bool CanMove(Vehicle c, int sign, float push)
                        {
                            float x = c.x + sign * nx * push, z = c.z + sign * nz * push;
                            return !g.world.Wall(x, z, c.width * .46f, c.y + .45f) && !g.world.Water(x, z);
                        }
                        float aw = a.dead || a.role == "block" ? 0 : 1, bw = b.dead || b.role == "block" ? 0 : 1;
                        if (!CanMove(a, -1, depth * .51f)) aw = 0;
                        if (!CanMove(b, 1, depth * .51f)) bw = 0;
                        if (aw + bw == 0) continue;
                        foreach (var (c, sign, weight) in new[] { (a, -1, aw), (b, 1, bw) })
                        {
                            float k = weight / (aw + bw), push = (depth + .004f) * k;
                            if (weight == 0 || !CanMove(c, sign, push)) continue;
                            c.x += sign * nx * push; c.z += sign * nz * push; moved = true;
                            if (speed > 0) { c.vx += sign * nx * speed * k * 1.08f; c.vz += sign * nz * speed * k * 1.08f; }
                            var f = Mathx.Direction(c.yaw); c.speed = c.vx * f.x + c.vz * f.y; c.view.Update(c, (float)g.clock);
                        }
                        if (speed > 6.5f && a.touch <= 0 && b.touch <= 0)
                        {
                            a.touch = b.touch = .72f; a.Damage(speed * .60f); b.Damage(speed * .64f); g.Impact(a.x, a.y + .55f, a.z);
                            if (g.car == a || g.car == b)
                            {
                                if (a.role == "police" || b.role == "police") g.Hurt(speed * .24f);
                                else if (speed > 17) g.Alarm(a.x, a.z, 2, "traffic");
                            }
                        }
                    }
                }
                if (!moved) break;
            }
        }
    }
}
