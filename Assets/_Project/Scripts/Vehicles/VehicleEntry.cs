using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>vehicle_entry.py: run to the driver's side, wait for the wheels to stop, open the door and take the seat.</summary>
    public sealed class VehicleEntry
    {
        public const float MAX_ENTRY_SPEED = 30f / 3.6f, SELECT_RADIUS = 9.0f;

        public static float Speed(Vehicle car) => Mathf.Max(Mathf.Abs(car.speed), Mathx.Hypot(car.vx, car.vz));

        static float Smooth(float t) { t = Mathx.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
        static Vector2 Mix(Vector2 a, Vector2 b, float t) => new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t);

        readonly County g;
        public Vehicle target; public string phase = ""; public Pedestrian driver;
        float time, replan, elapsed; List<Vector2> route = new List<Vector2>();
        bool wasOccupied; Vector2? lastSafe;

        public VehicleEntry(County g) { this.g = g; }

        public Vehicle Nearest()
        {
            Vehicle best = null; bool bestFast = false; float bestDist = 0;
            foreach (var c in g.population.cars)
            {
                if (c.dead || Mathf.Abs(c.y - g.py) >= 1.65f) continue;
                float d = Mathx.Dist(g.pos, new Vector2(c.x, c.z));
                if (d > SELECT_RADIUS) continue;
                bool fast = Speed(c) > MAX_ENTRY_SPEED;
                // min() keeps the first of equal keys.
                if (best == null || (!fast && bestFast) || (fast == bestFast && d < bestDist)) { best = c; bestFast = fast; bestDist = d; }
            }
            return best;
        }

        public bool Pavement(Vehicle c, Vector2 point)
        {
            float x = point.x, z = point.y, y = g.world.Ground(x, z);
            if (g.world.Water(x, z) || Mathf.Abs(y - g.py) > .68f || g.world.Wall(x, z, .32f, y + .34f)) return false;
            foreach (int _ in g.world.PropIds(x, z, .42f)) return false;
            foreach (var other in g.population.cars)
                if (other != c && Mathf.Abs(other.y - y) < 1.5f && other.Overlaps(x, z, .32f)) return false;
            return true;
        }

        bool Segment(Vehicle c, Vector2 a, Vector2 b)
        {
            float length = Mathx.Dist(a, b); int steps = Math.Max(1, (int)Math.Ceiling(length / .34));
            for (int i = 1; i <= steps; i++)
            {
                var pt = Mix(a, b, i / (float)steps);
                if (c.Overlaps(pt.x, pt.y, .28f) || !Pavement(c, pt)) return false;
            }
            return true;
        }

        static int CompareSteps(List<int> a, List<int> b)
        {
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++) if (a[i] != b[i]) return a[i].CompareTo(b[i]);
            return a.Count.CompareTo(b.Count);
        }

        List<Vector2> Path(Vehicle c)
        {
            var start = g.pos; float w = c.width * .5f + .54f, l = c.length * .5f + .57f;
            var door = c.WorldPoint(-w, .08f);
            // Work around the bonnet or boot when the player starts on the passenger side.
            var nodes = new List<Vector2> { start, door };
            foreach (int s in new[] { -1, 1 }) foreach (int f in new[] { -1, 1 }) nodes.Add(c.WorldPoint(s * w, f * l));
            if (Segment(c, start, door)) return new List<Vector2> { door };
            // heapq of (cost, node, steps): ties fall to the node index, then the step tuple.
            var queue = new List<(float cost, int i, List<int> steps)> { (0f, 0, new List<int>()) };
            var done = new HashSet<int>();
            while (queue.Count > 0)
            {
                int best = 0;
                for (int q = 1; q < queue.Count; q++)
                {
                    var a = queue[q]; var b = queue[best];
                    int cmp = a.cost.CompareTo(b.cost);
                    if (cmp == 0) cmp = a.i.CompareTo(b.i);
                    if (cmp == 0) cmp = CompareSteps(a.steps, b.steps);
                    if (cmp < 0) best = q;
                }
                var (cost, i, steps) = queue[best]; queue.RemoveAt(best);
                if (done.Contains(i)) continue;
                if (i == 1) { var result = new List<Vector2>(); foreach (int k in steps) result.Add(nodes[k]); return result; }
                done.Add(i);
                for (int j = 1; j < nodes.Count; j++)
                {
                    if (done.Contains(j) || !Segment(c, nodes[i], nodes[j])) continue;
                    queue.Add((cost + Mathx.Dist(nodes[i], nodes[j]), j, new List<int>(steps) { j }));
                }
            }
            return new List<Vector2>();
        }

        public bool Start(Vehicle c)
        {
            if (c == null || c.dead || g.car != null || target != null || g.down != null || g.respawnTime > 0) return false;
            if (Speed(c) > MAX_ENTRY_SPEED) { g.Notice("Vehicle is moving too fast", 1.6f); return false; }
            if (!g.grounded || Mathf.Abs(c.y - g.py) > 1.65f || Mathx.Dist(g.pos, new Vector2(c.x, c.z)) > SELECT_RADIUS) return false;
            var r = Path(c);
            if (r.Count == 0) { g.Notice("Cannot reach the driver door", 1.6f); return false; }
            target = c; wasOccupied = c.occupied; route = r; time = 0; elapsed = 0;
            phase = "approach"; replan = .16f; lastSafe = g.pos; driver = null;
            g.aimDown = g.aiming = g.attackDown = false;
            if (g.toast.StartsWith("F  Take the Caldera")) g.toastTime = 0;
            g.MakePrompt();
            return true;
        }

        public void Cancel(string reason = "")
        {
            if (target == null) return;
            var c = target;
            if (c.view.node) c.view.OpenDoor(0);
            if (phase == "board" && lastSafe != null)
            {
                g.px = lastSafe.Value.x; g.pz = lastSafe.Value.y; g.py = g.world.Ground(g.pos.x, g.pos.y);
            }
            target = null; driver = null; phase = ""; route = new List<Vector2>();
            if (reason.Length > 0) g.Notice(reason, 1.5f);
        }

        public void Tick(float dt)
        {
            var c = target;
            if (c == null) return;
            if (c.dead || !g.population.cars.Contains(c) || g.respawnTime > 0 || g.down != null) { Cancel(); return; }
            elapsed += dt;
            if (Speed(c) > MAX_ENTRY_SPEED + 1.5f || Mathx.Dist(g.pos, new Vector2(c.x, c.z)) > 13 || elapsed > 6.5f) { Cancel("Vehicle out of reach"); return; }
            if (phase == "approach")
            {
                replan -= dt;
                if (replan <= 0) { route = Path(c); replan = .15f; }
                if (route.Count > 0)
                {
                    var goal = route[0]; float span = Mathx.Dist(g.pos, goal);
                    if (span > .07f)
                    {
                        var move = Mix(g.pos, goal, Mathf.Min(1, dt * 6.3f / span));
                        if (Segment(c, g.pos, move))
                        {
                            float dx = move.x - g.px, dz = move.y - g.pz;
                            g.px = move.x; g.pz = move.y; g.py = g.world.Ground(move.x, move.y); lastSafe = move;
                            g.yaw += Mathx.AngleDiff(Mathx.Heading(dx, dz), g.yaw) * Mathf.Min(1, dt * 16);
                            g.walkPhase += dt * 15f; g.player.Pose(g.px, g.py, g.pz, g.yaw, g.walkPhase, .95f);
                        }
                        else replan = 0;
                    }
                    if (Mathx.Dist(g.pos, goal) < .12f) route.RemoveAt(0);
                }
                var door = c.WorldPoint(-c.width * .5f - .54f, .08f);
                if (Mathx.Dist(g.pos, door) < .24f && Speed(c) < .55f) { phase = "board"; time = 0; lastSafe = g.pos; }
                return;
            }
            time += dt; float t = time, wait = wasOccupied ? .43f : .10f;
            float slide = .34f + wait, end = slide + .52f;
            c.view.OpenDoor(Smooth(t / .30f) * (1 - Smooth((t - end) / .26f)));
            float side = -c.width * .5f;
            float stepBack = Smooth(t / .34f) * (1 - Smooth((t - slide) / .44f));
            float stepIn = Smooth((t - slide) / .52f);
            var doorPoint = c.WorldPoint(side - .52f, .08f);
            var seat = c.WorldPoint(-c.width * .218f, .08f);
            var approach = c.WorldPoint(side - .53f - stepBack * .32f, .08f - stepBack * .32f);
            var at = Mix(approach, seat, stepIn); g.px = at.x; g.pz = at.y;
            g.py = c.y - .35f * stepIn;
            g.yaw = c.yaw + 90 * (1 - stepIn);
            g.player.Pose(g.px, g.py, g.pz, g.yaw, g.walkPhase, 0, boarding: Smooth(t / .24f), seat: stepIn);
            if (wasOccupied && driver == null && t >= .30f)
            {
                // The old occupant becomes a pedestrian exactly once, while the open door is visible.
                var exitPoint = c.WorldPoint(side - 1.23f, .83f);
                if (!Pavement(c, exitPoint)) exitPoint = doorPoint;
                driver = g.population.Ped(seat.x, seat.y, c.kind == "cruiser" || c.kind == "swat" ? "officer" : "walker", c.view.driverLook);
                driver.exitMotion = (seat, exitPoint, 0f, c.yaw);
                driver.panic = 5f; c.occupied = false;
                string oldRole = c.role; c.role = "parked";
                bool police = oldRole == "police" || oldRole == "patrol" || oldRole == "block";
                g.Alarm(c.x, c.z, police ? 16 : 6, "theft", driver, police);
            }
            if (t >= end + .26f)
            {
                c.view.OpenDoor(0); target = null; driver = null; phase = "";
                g.FinishEntry(c);
            }
        }
    }
}
