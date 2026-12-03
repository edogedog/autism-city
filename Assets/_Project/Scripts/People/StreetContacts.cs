using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>street_contacts.py: swept car footprints, character knockdowns and safe recovery on the street.</summary>
    public static class StreetContacts
    {
        /// <summary>Intersect the person's motion relative to a rounded, oriented car footprint.</summary>
        public static Vector2? Contact(Vehicle car, (float x, float y, float z, float yaw) old, Vector3 before, Vector3 now, float radius = .32f, float height = 1.68f)
        {
            float ox = old.x, oy = old.y, oz = old.z, oldYaw = old.yaw;
            float x = now.x, y = now.y, z = now.z, px = before.x, py = before.y, pz = before.z;
            if (Mathf.Min(py, y) > Mathf.Max(oy, car.y) + car.height - .08f || Mathf.Max(py, y) + height < Mathf.Min(oy, car.y) + .21f) return null;
            float hw = car.width * .5f, hl = car.length * .5f;
            float reach = hl + hw + radius;
            if (x < Mathf.Min(ox, car.x) - reach && px < Mathf.Min(ox, car.x) - reach) return null;
            if (x > Mathf.Max(ox, car.x) + reach && px > Mathf.Max(ox, car.x) + reach) return null;
            if (z < Mathf.Min(oz, car.z) - reach && pz < Mathf.Min(oz, car.z) - reach) return null;
            if (z > Mathf.Max(oz, car.z) + reach && pz > Mathf.Max(oz, car.z) + reach) return null;
            var f = Mathx.Direction(oldYaw + .5f * Mathx.AngleDiff(car.yaw, oldYaw)); float fx = f.x, fz = f.y;
            Vector2 Local(float dx, float dz) => new Vector2(dx * fz - dz * fx, dx * fx + dz * fz);
            Vector2 a = Local(px - ox, pz - oz), b = Local(x - car.x, z - car.z);
            float ds = b.x - a.x, df = b.y - a.y;
            var times = new List<float> { 0f, 1f };
            foreach (var (origin, v, half) in new[] { (a.x, ds, hw), (a.y, df, hl) })
                if (Mathf.Abs(v) > .00001f)
                    foreach (float bound in new[] { -half - radius, -half, half, half + radius })
                    {
                        float t = (bound - origin) / v;
                        if (0 < t && t < 1) times.Add(t);
                    }
            float square = ds * ds + df * df;
            if (square > .00001f)
                foreach (float sx in new[] { -hw, hw })
                    foreach (float front in new[] { -hl, hl })
                        times.Add(Mathx.Clamp(((sx - a.x) * ds + (front - a.y) * df) / square, 0f, 1f));
            times.Sort();
            foreach (float t in times)
            {
                float s = a.x + ds * t, fw = a.y + df * t;
                float sx = s - Mathx.Clamp(s, -hw, hw), fl = fw - Mathx.Clamp(fw, -hl, hl);
                float mag = Mathx.Hypot(sx, fl);
                if (mag > radius + .001f) continue;
                if (mag > .0001f) { sx /= mag; fl /= mag; }
                else if (hw - Mathf.Abs(s) < hl - Mathf.Abs(fw)) { sx = s >= 0 ? 1 : -1; fl = 0; }
                else { sx = 0; fl = fw >= 0 ? 1 : -1; }
                return new Vector2(sx * fz + fl * fx, -sx * fx + fl * fz);
            }
            return null;
        }

        public static Vector2 EscapePoint(County g, float x, float z, float y, Vehicle car = null)
        {
            var candidates = new List<Vector2> { new Vector2(x, z) };
            if (car != null)
            {
                var l = car.LocalPoint(x, z); int s = l.x >= 0 ? 1 : -1;
                foreach (int sign in new[] { s, -s })
                    candidates.Add(car.WorldPoint(sign * (car.width * .5f + .52f), Mathx.Clamp(l.y, -car.length * .48f, car.length * .48f)));
            }
            foreach (float radius in new[] { .9f, 1.8f, 2.9f, 4.0f })
                for (int k = 0; k < 8; k++)
                    candidates.Add(new Vector2(x + radius * Mathf.Sin(k * Mathf.PI / 4), z + radius * Mathf.Cos(k * Mathf.PI / 4)));
            foreach (var c in candidates)
            {
                float floor = g.world.Ground(c.x, c.y);
                if (Mathf.Abs(floor - y) > 2.2f || g.world.Wall(c.x, c.y, .36f, floor + .35f)) continue;
                bool prop = false; foreach (int _ in g.world.PropIds(c.x, c.y, .41f)) { prop = true; break; }
                if (prop) continue;
                bool blocked = false;
                foreach (var other in g.population.cars) if (Mathf.Abs(other.y - floor) < 1.5f && other.Overlaps(c.x, c.y, .36f)) { blocked = true; break; }
                if (blocked) continue;
                return c;
            }
            return new Vector2(x, z);
        }

        public static void ImpactPeople(Population pop, Vehicle car, float dt)
        {
            var g = pop.g; var old = car.oldPose ?? (car.x, car.y, car.z, car.yaw);
            var newContacts = new HashSet<object>();
            var dog = g.missions.companion;
            if (dog != null && dog.aboard == null && !(car == g.car && dog.bonded && !dog.released))
            {
                // A companion chooses a seat on the same step its driver boards.
                var now = new Vector3(dog.x, dog.node.GetPos().y, dog.z);
                if (Contact(car, old, dog.previousFoot ?? now, now, .21f, .76f) != null)
                {
                    float speed = Mathx.Hypot(car.vx, car.vz);
                    if (speed > 3.1f || car.peopleTouch.Contains(dog))
                    {
                        newContacts.Add(dog);
                        if (!car.peopleTouch.Contains(dog)) dog.Damage((speed - 2f) * 4.8f);
                    }
                }
            }
            int count = pop.peds.Count;
            var people = new List<Pedestrian>(pop.peds);
            for (int idx = 0; idx <= people.Count; idx++)
            {
                bool player = idx == people.Count;
                var person = player ? null : people[idx];
                if (player && (g.car != null || g.entry.target == car || g.pier.Riding || g.respawnTime > 0)) continue;
                if (player && g.down != null && g.down.rising) continue;
                if (!player && person.exitMotion != null) continue;
                var current = player ? new Vector3(g.px, g.py, g.pz) : new Vector3(person.x, person.y, person.z);
                var before = (player ? g.previousFoot : person.previousFoot) ?? current;
                var normal = Contact(car, old, before, current);
                if (normal == null) continue;
                object key = player ? (object)g : person;
                newContacts.Add(key);
                if (car.peopleTouch.Contains(key)) continue;
                float dx = normal.Value.x, dz = normal.Value.y;
                float travel = Mathx.Hypot(car.vx, car.vz);
                float length = Mathx.Hypot(car.x - old.x, car.z - old.z);
                if (length > .01f && length < 8) travel = Mathf.Max(travel, length / Mathf.Max(dt, .005f));
                float normalSpeed = Mathf.Max(0, car.vx * dx + car.vz * dz);
                float speedHit = travel * (.22f + .78f * Mathf.Min(1, normalSpeed / Mathf.Max(.1f, travel)));
                if (speedHit < 2.6f)
                {
                    if (travel > .6f && !(player ? g.down != null : person.ragdoll != null))
                    {
                        float push = Mathf.Min(.36f, .09f + travel * .045f);
                        var e = EscapePoint(g, current.x + dx * push, current.z + dz * push, current.y, car);
                        if (player) { g.px = e.x; g.pz = e.y; } else { person.x = e.x; person.z = e.y; }
                    }
                    continue;
                }
                float vx = car.vx, vz = car.vz, norm = Mathx.Hypot(vx, vz);
                if (norm > .2f)
                {
                    dx = dx * .64f + vx / norm * .65f; dz = dz * .64f + vz / norm * .65f;
                    norm = Mathx.Hypot(dx, dz); dx /= norm; dz /= norm;
                }
                float knock = Mathx.Clamp(1.5f + speedHit * .45f, 2.6f, 13f);
                float damage = Mathx.Clamp((speedHit - 2) * 2.55f, 2f, 84f);
                if (player)
                {
                    if (g.down != null)
                    {
                        if (g.down.doll != null) g.down.doll.Nudge(dx, dz, knock * .54f);
                        continue;
                    }
                    if (g.invuln > 0) continue;
                    g.entry.Cancel(); g.aimDown = g.aiming = g.attackDown = false;
                    g.Hurt(damage); g.invuln = Mathf.Max(g.invuln, .72f);
                    g.down = new PlayerFall(g, dx, dz, knock, car);
                }
                else
                {
                    if (person.dead)
                    {
                        if (person.ragdoll != null) person.ragdoll.Nudge(dx, dz, knock * .45f);
                        continue;
                    }
                    person.HitByCar(damage, dx, dz, knock, car);
                    if (car == g.car && speedHit > 4.8f && person.role != "guard")
                        g.Alarm(person.x, person.z, person.dead ? 12 : 7, "assault", person);
                }
                car.vx *= .969f; car.vz *= .969f; car.speed *= .969f;
                if (player || car == g.car)
                {
                    g.audio.Play("impact", Mathx.Clamp(.16f + speedHit * .017f, .2f, .59f), .87f);
                    g.shake = Mathf.Max(g.shake, Mathx.Clamp(speedHit * .013f, .06f, .30f));
                }
            }
            car.peopleTouch.Clear(); car.peopleTouch.UnionWith(newContacts);
        }
    }

    public sealed class PlayerFall
    {
        readonly County g; readonly Vehicle car; float age; readonly float standAt;
        public Ragdoll doll; public bool rising;

        public PlayerFall(County g, float dx, float dz, float kick, Vehicle car)
        {
            this.g = g; this.car = car; age = 0; standAt = Mathx.Clamp(.78f + kick * .085f, 1f, 2f);
            doll = new Ragdoll(g, g.player, g.px, g.py, g.pz, g.yaw, 0, "player", dx, dz, kick);
            rising = false;
        }

        public void Step(float dt)
        {
            age += dt;
            if (doll != null && (age < standAt || g.respawnTime > 0))
            {
                doll.Step(dt); var hip = doll.p[0];
                g.px = hip.x; g.pz = hip.z; g.py = Mathf.Max(g.world.Ground(hip.x, hip.z), hip.y - .70f);
            }
            else
            {
                if (!rising)
                {
                    var e = StreetContacts.EscapePoint(g, g.px, g.pz, g.py, car); g.px = e.x; g.pz = e.y; g.py = g.world.Ground(g.px, g.pz);
                    doll.Remove(); doll = null; rising = true;
                    g.player.rig.Show(); g.grounded = true; g.velocityY = 0;
                }
                float t = Mathx.Clamp((age - standAt) / .33f, 0f, 1f);
                g.player.Pose(g.px, g.py, g.pz, g.yaw, 0, 0, fall: .76f * (1 - t), slot: 0);
                if (t >= 1) g.down = null;
            }
        }

        public void Remove()
        {
            doll?.Remove();
            g.player.rig.Show();
        }
    }
}
