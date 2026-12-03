using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>roadblocks.py: predictive checkpoints on the county's fictional road graph.</summary>
    public sealed class Roadblocks
    {
        public sealed class Block
        {
            public (Vector2Int a, Vector2Int b) edge; public Vector2 center, forward;
            public float delay = 2.5f, age;
            public GameObject barrier; public Vehicle unit; public bool broken;
            public Block((Vector2Int, Vector2Int) edge, Vector2 center, Vector2 forward) { this.edge = edge; this.center = center; this.forward = forward; }
        }

        static GameObject barricade;
        static GameObject BarricadeMesh()
        {
            if (barricade) return barricade;
            var m = new Batch();
            foreach (float x in new[] { -2.35f, 2.35f })
            {
                m.Box(x, .11f, 0, .60f, .2f, .91f, "5d6168", Mat.RUBBER);
                m.Box(x, .62f, 0, .15f, 1.18f, .15f, "c5b7a1", Mat.METAL);
            }
            m.Box(0, .85f, 0, 5.64f, .56f, .18f, "ecdfb6", Mat.PAINT);
            for (int i = 0; i < 7; i++)
            {
                float x = -2.76f + i * .78f;
                foreach (float z in new[] { -.104f, .104f })
                    m.Quad(new Vector3(x, .60f, z), new Vector3(x + .36f, .60f, z), new Vector3(x + .65f, 1.09f, z), new Vector3(x + .29f, 1.09f, z), "dd735c", Mat.PAINT, null, new Vector3(0, 0, z > 0 ? 1 : -1));
            }
            foreach (float x in new[] { -2.39f, 2.39f }) m.Tube(new Vector3(x, 1.13f, 0), new Vector3(x, 1.38f, 0), .135f, .115f, "ffc27d", Mat.NEON, 8);
            return barricade = Geo.Template(m, "striped portable checkpoint");
        }

        readonly Population pop; readonly County g;
        public readonly List<Block> active = new List<Block>(); float cooldown = 1.5f;

        public Roadblocks(Population pop) { this.pop = pop; g = pop.g; }

        public void Clear()
        {
            foreach (var b in new List<Block>(active)) Retire(b);
            cooldown = 2.5f;
        }

        void Retire(Block b)
        {
            if (b.barrier) b.barrier.Remove();
            if (b.unit != null && b.unit != g.car)
            {
                if (b.unit.role == "block")
                {
                    b.unit.view.node.Remove();
                    pop.cars.Remove(b.unit);
                }
                else b.unit.special = false;
            }
            if (b.unit != null) b.unit.special = false;
            active.Remove(b);
        }

        public bool Closed(Vector2Int a, Vector2Int b)
        {
            foreach (var item in active)
                if (!item.broken && item.delay <= 0 && ((item.edge.a == a && item.edge.b == b) || (item.edge.a == b && item.edge.b == a))) return true;
            return false;
        }

        Block Candidate()
        {
            var w = g.world; var origin = g.pos; var car = g.car;
            var f = Mathx.Direction(car != null ? car.yaw : g.yaw); float fx = f.x, fz = f.y;
            if (car != null && Mathf.Abs(car.speed) > 4)
            {
                float norm = Mathx.Hypot(car.vx, car.vz);
                if (norm > 1) { fx = car.vx / norm; fz = car.vz / norm; }
            }
            float targetDist = car != null ? 83 + Mathf.Min(44, Mathf.Abs(car.speed) * 1.25f) : 73f;
            var closest = w.Nearest(origin.x, origin.y); Block best = null; float score = -1e9f;
            var destination = g.Destination;
            foreach (var (a, b) in w.edges)
            {
                float span = Mathx.Dist(a, b);
                float ex = (b.x - a.x) / span, ez = (b.y - a.y) / span;
                float dot = fx * ex + fz * ez;
                if (Mathf.Abs(dot) < .55f) continue;
                var entry = dot >= 0 ? a : b;
                if (dot < 0) { ex = -ex; ez = -ez; }
                foreach (float fraction in new[] { .34f, .5f, .68f })
                {
                    float x = a.x + (b.x - a.x) * fraction, z = a.y + (b.y - a.y) * fraction;
                    float dx = x - origin.x, dz = z - origin.y;
                    float ahead = fx * dx + fz * dz, lateral = Mathf.Abs(fz * dx - fx * dz);
                    if (!(52 < ahead && ahead < 159) || lateral > 44) continue;
                    bool near = false; foreach (var v in active) if (Mathx.Dist(new Vector2(x, z), v.center) < 69) { near = true; break; }
                    if (near) continue;
                    if ((destination != null && Mathx.Dist(new Vector2(x, z), destination.Value) < 19) || Mathx.Dist(new Vector2(x, z), World.HOME_DOOR) < 18) continue;
                    var route = w.Route(closest, entry);
                    float cost = 0; for (int i = 0; i + 1 < route.Length; i++) cost += Mathx.Dist(route[i], route[i + 1]);
                    if (cost > ahead + 76) continue;
                    bool busy = false; foreach (var c in pop.cars) if (Mathx.Dist(new Vector2(x + ez * 3.8f, z - ex * 3.8f), new Vector2(c.x, c.z)) < 6) { busy = true; break; }
                    if (busy) continue;
                    float rating = Mathf.Abs(dot) * 22 - Mathf.Abs(ahead - targetDist) * .44f - lateral * .85f - Mathf.Max(0, cost - ahead) * .5f;
                    if (rating > score) { best = new Block((a, b), new Vector2(x, z), new Vector2(ex, ez)); score = rating; }
                }
            }
            return best;
        }

        void Install(Block b)
        {
            float x = b.center.x, z = b.center.y, fx = b.forward.x, fz = b.forward.y, rx = fz, rz = -fx;
            float y = g.world.Ground(x, z);
            b.barrier = BarricadeMesh().CopyTo(g.renderer.root);
            b.barrier.SetPos(x + rx * 3.25f, y, z + rz * 3.25f);
            b.barrier.SetH(-Mathx.Heading(fx, fz));
            var c = pop.Car("cruiser", x + rx * 5.25f + fx * 5, z + rz * 5.25f + fz * 5, Mathx.Heading(rx, rz) + 4, "block");
            c.occupied = true; c.special = true; c.view.Update(c, (float)g.clock);
            b.unit = c;
        }

        void ReleaseUnit(Block b)
        {
            var c = b.unit;
            if (c != null && c.role == "block" && c.occupied && !c.dead)
            {
                c.role = g.wanted.Stars != 0 ? "police" : "traffic";
                c.special = false; c.nodeTo = null;
                c.nodeFrom = g.world.Nearest(c.x, c.z);
            }
        }

        public float TrafficLimit(Vehicle c, float speed)
        {
            var f = Mathx.Direction(c.yaw);
            foreach (var b in active)
            {
                if (b.broken || b.delay > 0) continue;
                var p = b.barrier.GetPos();
                float dx = p.x - c.x, dz = p.z - c.z;
                float ahead = dx * f.x + dz * f.y;
                if (0 < ahead && ahead < 32 && Mathf.Abs(dx * f.y - dz * f.x) < 3.4f) speed = Mathf.Min(speed, Mathf.Max(0, (ahead - 5) * .56f));
            }
            return speed;
        }

        public void Step(float dt)
        {
            int stars = g.wanted.Stars;
            if (stars < 3)
            {
                if (active.Count > 0) Clear();
                return;
            }
            cooldown -= dt;
            if (cooldown <= 0 && active.Count < (stars >= 4 ? 2 : 1) && g.wanted.quiet < 4.5f)
            {
                var nb = Candidate();
                if (nb != null) { active.Add(nb); g.Notice("Dispatch  /  roadblock marked ahead", 2.4f); }
                cooldown = nb != null ? 12 : 2.8f;
            }
            foreach (var b in new List<Block>(active))
            {
                b.age += dt;
                if (Mathx.Dist(g.pos, b.center) > 225 || b.age > 38 || (b.broken && b.age > 6)) { Retire(b); continue; }
                if (b.delay > 0)
                {
                    b.delay -= dt;
                    if (b.delay <= 0)
                    {
                        var delta = new Vector2(b.center.x - g.pos.x, b.center.y - g.pos.y);
                        float span = delta.magnitude;
                        var facing = Mathx.Direction(g.car != null ? g.car.yaw : g.yaw);
                        if (g.car != null && g.car.speed < -2) facing = -facing;
                        bool turnedAway = span > 39 && delta.x * facing.x + delta.y * facing.y < -.32f * span;
                        if (span < 19 || turnedAway) { Retire(b); cooldown = Mathf.Min(3.5f, cooldown); continue; }
                        float fx0 = b.forward.x, fz0 = b.forward.y, bx0 = b.center.x, bz0 = b.center.y;
                        bool busy = false;
                        foreach (var c in pop.cars)
                            if (!c.dead && Mathx.Dist(new Vector2(c.x, c.z), new Vector2(bx0 + fz0 * 4 + fx0 * 2, bz0 - fx0 * 4 + fz0 * 2)) < 4.3f) { busy = true; break; }
                        if (busy)
                        {
                            if (b.age > 6) Retire(b);
                            else b.delay = .35f;
                            continue;
                        }
                        Install(b);
                    }
                    else continue;
                }
                if (b.broken) continue;
                float ddx = g.pos.x - b.center.x, ddz = g.pos.y - b.center.y;
                float fx = b.forward.x, fz = b.forward.y;
                if (17 < ddx * fx + ddz * fz && ddx * fx + ddz * fz < 62 && Mathf.Abs(ddx * fz - ddz * fx) < 17)
                {
                    ReleaseUnit(b); Retire(b); cooldown = Mathf.Min(cooldown, 6f); continue;
                }
                if (b.unit != null && b.unit.role == "block") b.unit.view.Update(b.unit, (float)g.clock);
                var bp = b.barrier.GetPos(); float bx = bp.x, bz = bp.z;
                foreach (var c in pop.cars)
                {
                    if (c == b.unit || c.dead || Mathf.Abs(c.y - g.world.Ground(b.center.x, b.center.y)) > 2) continue;
                    float dx = c.x - bx, dz = c.z - bz;
                    if (Mathf.Abs(dx * fx + dz * fz) > c.length * .46f + .26f || Mathf.Abs(dx * fz - dz * fx) > 2.72f + c.width * .48f) continue;
                    if (Mathf.Abs(c.speed) > 5)
                    {
                        float speed = Mathf.Abs(c.speed); c.vx *= .58f; c.vz *= .58f; c.speed *= .58f;
                        c.Damage(Mathf.Min(22, speed * .42f)); g.Impact(bx, c.y + .72f, bz);
                        b.barrier.Hide(); b.broken = true; b.age = 0; ReleaseUnit(b);
                        if (c == g.car) g.Notice("Barrier down", 1.3f);
                        break;
                    }
                    else if (Mathf.Abs(c.speed) > .12f)
                    {
                        // Ease a crawling vehicle back out of the occupied half of the road.
                        int sign = dx * fx + dz * fz < 0 ? -1 : 1;
                        c.x += fx * sign * dt * 2; c.z += fz * sign * dt * 2; c.vx *= .55f; c.vz *= .55f;
                    }
                }
            }
        }
    }
}
