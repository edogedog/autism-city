using UnityEngine;

namespace SundownCounty
{
    /// <summary>police_units.py: a pursuing cruiser and its one driver share a single seat across a foot pursuit.</summary>
    public sealed class PatrolCrew
    {
        readonly Population pop; readonly County game;

        public PatrolCrew(Population pop) { this.pop = pop; game = pop.g; }

        public bool Returning(Pedestrian p) => p.cruiser.crewPhase == "return" || p.cruiser.crewPhase == "board";

        void Park(Vehicle c, float dt)
        {
            if (Mathf.Abs(c.vx) + Mathf.Abs(c.vz) > .04f) c.EntryBrake(dt);
            else
            {
                c.vx = c.vz = c.speed = 0;
                c.braking = true; c.view.Update(c, (float)game.clock);
            }
        }

        public void Clear(Vehicle c)
        {
            if (c.officer != null) c.officer.cruiser = null;
            c.officer = null; c.crewPhase = "drive"; c.crewTime = 0;
        }

        public void Recall(Vehicle c)
        {
            var p = c.officer;
            if (p != null && !p.dead)
            {
                p.ragdoll?.Remove();
                p.view.node.Remove(); pop.peds.Remove(p); c.occupied = true;
            }
            Clear(c); c.view.OpenDoor(0); c.nodeTo = null; c.curve = null;
            c.role = c.occupied ? "patrol" : "parked"; c.view.Update(c, (float)game.clock);
        }

        void Deploy(Vehicle c)
        {
            var g = game; var seat = c.WorldPoint(-c.width * .218f, .08f);
            var outside = c.WorldPoint(-c.width * .5f - .68f, .12f);
            var door = StreetContacts.EscapePoint(g, outside.x, outside.y, c.y, c);
            if (c.Overlaps(door.x, door.y, .30f) || g.world.Wall(door.x, door.y, .32f, c.y + .4f)) return;
            var p = pop.Ped(seat.x, seat.y, "officer", c.view.driverLook);
            p.cruiser = c; p.nextShot = .52f; p.exitMotion = (seat, door, 0f, c.yaw);
            c.officer = p; c.crewPhase = "exit"; c.crewTime = 0;
            c.occupied = false; c.view.OpenDoor(1); c.view.Update(c, (float)g.clock);
        }

        void ApproachDoor(Vehicle c, Pedestrian p, float dt)
        {
            var g = game; var door = c.WorldPoint(-c.width * .5f - .64f, .08f);
            float gap = Mathx.Dist(new Vector2(p.x, p.z), door);
            if (gap < .26f) { c.crewPhase = "board"; c.crewTime = 0; c.boardStart = new Vector2(p.x, p.z); return; }
            var l = c.LocalPoint(p.x, p.z); float sx = l.x, front = l.y;
            // Walk around the bonnet or boot when the driver is across the car.
            float edge = c.length * .5f + .67f; Vector2 goal;
            if (sx > -c.width * .5f - .42f)
            {
                int end = front >= 0 ? 1 : -1;
                if (Mathf.Abs(front) < edge - .20f) goal = c.WorldPoint(Mathf.Max(sx, c.width * .5f + .62f), end * edge);
                else goal = c.WorldPoint(-c.width * .5f - .72f, end * edge);
            }
            else goal = door;
            float bearing = Mathx.Heading(goal.x - p.x, goal.y - p.z), stride = Mathf.Min(dt * 5.65f, Mathx.Dist(new Vector2(p.x, p.z), goal));
            foreach (int offset in new[] { 0, 28, -28, 58, -58, 85, -85 })
            {
                var d = Mathx.Direction(bearing + offset); float x = p.x + d.x * stride, z = p.z + d.y * stride;
                if (c.Overlaps(x, z, .27f) || g.world.Wall(x, z, .30f, p.y + .48f) || g.world.Water(x, z)) continue;
                bool blocked = false;
                foreach (var o in pop.cars) if (o != c && Mathf.Abs(o.y - p.y) < 1.5f && o.Overlaps(x, z, .29f)) { blocked = true; break; }
                if (blocked) continue;
                p.x = x; p.z = z; p.y = g.world.Ground(x, z);
                p.yaw += Mathx.AngleDiff(bearing + offset, p.yaw) * Mathf.Min(dt * 12f, 1f); break;
            }
            p.phase += dt * 14f; p.view.Pose(p.x, p.y, p.z, p.yaw, p.phase, .93f);
            p.view.FadeFlash(dt);
        }

        public bool Step(Vehicle c, float dt)
        {
            var g = game; var p = c.officer;
            if (c.dead || c == g.car || c.role != "police")
            {
                if (p != null) Clear(c);
                return false;
            }
            if (p != null && (p.dead || !pop.peds.Contains(p)))
            {
                Clear(c); c.role = "parked"; c.occupied = false; c.view.OpenDoor(0); return false;
            }
            float gap = Mathx.Dist(new Vector2(c.x, c.z), g.pos);
            if (c.crewPhase == "drive")
            {
                if (!c.occupied || g.wanted.Stars == 0 || g.clock < c.deployAfter || g.respawnTime != 0) return false;
                bool slowTarget = g.car == null || Mathx.Hypot(g.car.vx, g.car.vz) < 8f;
                bool bump = g.clock < c.bumpedUntil;
                if (!((slowTarget && gap < 13f) || (bump && gap < 16f))) return false;
                if (!g.Sight(new Vector3(c.x, c.y + 1.32f, c.z), 20f)) return false;
                c.crewPhase = "brake"; c.crewTime = 0;
            }
            c.crewTime += dt;
            if (c.crewPhase == "brake")
            {
                if (g.wanted.Stars == 0 || gap > 23f) { c.crewPhase = "drive"; return false; }
                Park(c, dt);
                if (Mathx.Hypot(c.vx, c.vz) < .36f)
                {
                    c.view.OpenDoor(Mathf.Min(1, c.crewTime * 3.5f));
                    if (c.crewTime >= .32f) Deploy(c);
                }
                return true;
            }
            Park(c, dt);
            if (c.crewPhase == "exit")
            {
                if (p.exitMotion == null)
                {
                    c.view.OpenDoor(Mathf.Max(0, 1 - (c.crewTime - .43f) * 3.7f));
                    if (c.crewTime > .76f) { c.crewPhase = "foot"; c.crewTime = 0; }
                }
            }
            else if (c.crewPhase == "foot")
            {
                if (g.wanted.Stars == 0 || gap > 26f || (g.car != null && gap > 18f && Mathf.Abs(g.car.speed) > 8f)) { c.crewPhase = "return"; c.crewTime = 0; }
            }
            else if (c.crewPhase == "return")
            {
                if (p.ragdoll == null && p.rise == 0) ApproachDoor(c, p, dt);
            }
            else if (c.crewPhase == "board")
            {
                if (p.ragdoll != null || p.rise != 0) { c.crewPhase = "return"; return true; }
                const float duration = .83f; float t = Mathx.Clamp(c.crewTime / duration, 0, 1); var seat = c.WorldPoint(-c.width * .218f, .08f);
                float slide = Mathx.Clamp((t - .21f) / .62f, 0f, 1f), u = slide * slide * (3 - 2 * slide);
                p.x = c.boardStart.x + (seat.x - c.boardStart.x) * u; p.z = c.boardStart.y + (seat.y - c.boardStart.y) * u;
                p.y = c.y - .31f * u; p.yaw = c.yaw + (1 - u) * 84f;
                p.view.Pose(p.x, p.y, p.z, p.yaw, 0, 0, boarding: 1 - u, seat: u);
                c.view.OpenDoor(Mathf.Min(1, Mathf.Min(t * 5f, (1 - t) * 6f)));
                if (t >= 1)
                {
                    p.view.node.Remove(); pop.peds.Remove(p);
                    Clear(c); c.occupied = true; c.view.OpenDoor(0);
                    c.nodeTo = null; c.curve = null; c.stuck = 0; c.deployAfter = g.clock + 3.5;
                    if (g.wanted.Stars == 0) c.role = "patrol";
                    c.view.Update(c, (float)g.clock);
                }
            }
            return true;
        }
    }
}
