using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>weapons_combat.py: arcade combat, hit volumes, visible projectiles and local particle effects.</summary>
    public sealed class Combat
    {
        public static readonly string[] WEAPONS = { "Fists", "Pistol", "Assault rifle", "Rocket launcher", "Shotgun" };
        public static readonly float[] REFIRE = { .43f, .29f, .102f, .90f, .77f };
        public static readonly float[] REACH = { 2.4f, 87f, 117f, 135f, 40f };
        public static readonly float[] DAMAGE = { 22f, 32f, 20f, 125f, 10f };
        public static readonly int[] START_AMMO = { 0, 72, 120, 5, 0 };
        public static readonly int[] MAX_AMMO = { 0, 240, 450, 18, 96 };

        public static Vector3 Unit(Vector3 v)
        {
            float length = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
            if (length == 0) length = 1;
            return new Vector3(v.x / length, v.y / length, v.z / length);
        }

        public static float SphereHit(Vector3 o, Vector3 v, Vector3 center, float r, float best)
        {
            var co = center - o;
            float t = co.x * v.x + co.y * v.y + co.z * v.z;
            float perp = co.x * co.x + co.y * co.y + co.z * co.z - t * t;
            if (perp > r * r) return best;
            float extent = Mathf.Sqrt(Mathf.Max(0, r * r - perp));
            if (t + extent <= .025f) return best;
            float near = Mathf.Max(.025f, t - extent);
            return near < best ? near : best;
        }

        public static GameObject Particle(string kind, string tint) => Actors.Shared("particle#" + kind + "#" + tint, () =>
        {
            var m = new Batch();
            if (kind == "line") m.Box(0, 0, .5f, 1, 1, 1, tint, Mat.NEON);
            else if (kind == "smoke") m.Tube(new Vector3(0, -.4f, 0), new Vector3(0, .4f, 0), .43f, .58f, tint, Mat.PAINT, 7);
            else m.Tube(new Vector3(0, -.48f, 0), new Vector3(0, .48f, 0), .48f, .31f, tint, kind == "light" ? Mat.NEON : Mat.PAINT, 6);
            return m;
        });

        sealed class FX { public GameObject node; public Vector3 pos, vel; public float size, life, duration; public string kind; }
        sealed class Rocket { public GameObject node; public Vector3 pos, vel; public float time; }
        sealed class Trail { public GameObject node; public Vector3 start, v; public float length, tail, width, age, duration; }

        readonly County g;
        readonly List<FX> fx = new List<FX>();
        readonly List<Rocket> rockets = new List<Rocket>();
        List<Trail> trails = new List<Trail>();
        public int slot = 1; public int[] ammo = (int[])START_AMMO.Clone(); public float cooldown;
        public float lightTime, poseTime; public int shotCount;
        public float recoil, hitmarker, emptyNotice; public bool latch;
        public float punchTime = -1; public int punchSide = 1; public bool punchHit;

        public Combat(County g) { this.g = g; }

        public bool Choose(int slot)
        {
            slot = (int)Mathx.Clamp(slot, 0, WEAPONS.Length - 1);
            if (slot == 4 && !g.ownsShotgun) { g.Notice("Shotgun available at Gulf Arms", 1.8f); return false; }
            if (this.slot != slot) CancelPunch();
            g.provisions.Stow(); this.slot = slot; return true;
        }

        public void Spark(Vector3 p, Vector3 vel, string tint, float size, float life, string kind = "light")
        {
            if (fx.Count > 170) { fx[0].node.Remove(); fx.RemoveAt(0); }
            var n = Particle(kind, tint).CopyTo(g.renderer.root);
            n.SetPos(p); n.SetScale(size);
            fx.Add(new FX { node = n, pos = p, vel = vel, size = size, life = life, duration = life, kind = kind });
        }

        public void Tracer(Vector3 start, Vector3 end, string tint = "ffe29c", float width = .019f)
        {
            float length = Vector3.Distance(start, end);
            if (length < .12f) return;
            var v = Unit(end - start);
            var n = Particle("line", tint).CopyTo(g.renderer.root); n.SetPos(start); n.LookAt(g.renderer.root, end);
            float tail = Mathf.Min(length, width < .025f ? 3.7f : 5.4f);
            n.SetScale(width, width, tail); float duration = Mathx.Clamp(length / 650f, .035f, .13f);
            trails.Add(new Trail { node = n, start = start, v = v, length = length, tail = tail, width = width, age = 0, duration = duration });
        }

        public (Vector3 point, object target) Reticle(float reach = 125f)
        {
            var v = g.AimDirection();
            var (d, target) = Pick(g.eye, v, reach);
            return (g.eye + v * d, target);
        }

        public void Burst(Vector3 p, bool big = false)
        {
            for (int i = 0; i < (big ? 24 : 7); i++)
            {
                var vel = new Vector3(g.rng.UniformF(-5, 5), g.rng.UniformF(.5f, 7), g.rng.UniformF(-5, 5));
                if (big && i < 10)
                    Spark(p, vel, g.rng.Choice(new[] { "ffac5e", "ffe89e", "ff785e" }), g.rng.UniformF(.8f, 2.8f), g.rng.UniformF(.32f, .65f));
                else if (big && i < 17)
                    Spark(p, new Vector3(vel.x * .4f, vel.y + 1, vel.z * .4f), "86798a", g.rng.UniformF(1, 2.3f), 1.25f, "smoke");
                else Spark(p, vel, "ffc294", big ? .13f : .065f, g.rng.UniformF(.2f, .5f));
            }
            if (big)
            {
                if (Vector3.Distance(p, g.BodyPoint) < 85) g.audio.Play("blast", .72f);
                g.shake = Mathf.Max(g.shake, Mathx.Clamp(1 - Vector3.Distance(p, g.BodyPoint) / 30, 0, .72f));
            }
        }

        static readonly (int i, float r)[] RagdollSpheres = { (0, .33f), (1, .34f), (2, .23f), (3, .23f) };
        static readonly (float y, float r)[] RestingSpheres = { (.43f, .30f), (.94f, .36f), (1.32f, .32f), (1.62f, .21f) };
        static readonly (float y, float r)[] StandingSpheres = { (.53f, .36f), (1.10f, .39f), (1.59f, .24f) };
        static readonly float[] LampLevels = { .5f, 1.5f, 2.5f, 3.5f, 4.5f, 5.5f }, PropLevels = { .55f };

        /// <summary>Nearest hit along a ray: (distance, target) where target is a Pedestrian, Vehicle, AirUnit, MissionDog, a
        /// boxed prop index, or null for the world.</summary>
        public (float d, object target) Pick(Vector3 o, Vector3 v, float reach, bool includeProps = true, object skip = null)
        {
            float best = g.world.Trace(o, v, reach); object target = null;
            var dog = g.missions.companion;
            if (dog != null && Mathf.Abs(dog.x - o.x) < best + 1 && Mathf.Abs(dog.z - o.z) < best + 1)
                foreach (var (center, r) in dog.HitSpheres())
                {
                    float t = SphereHit(o, v, center, r, best);
                    if (t < best) { best = t; target = dog; }
                }
            foreach (var p in g.population.peds)
            {
                if (p.dead || p == skip) continue;
                if (p.ragdoll != null)
                    foreach (var (i, r) in RagdollSpheres)
                    {
                        float t = SphereHit(o, v, p.ragdoll.p[i], r, best);
                        if (t < best) { best = t; target = p; }
                    }
                else if (p.resting || p.response == "cower")
                    foreach (var (y, r) in RestingSpheres)
                    {
                        var center = g.renderer.root.InverseTransformPoint(p.view.rig.transform.TransformPoint(new Vector3(0, y, 0)));
                        float t = SphereHit(o, v, center, r, best);
                        if (t < best) { best = t; target = p; }
                    }
                else
                    foreach (var (y, r) in StandingSpheres)
                    {
                        float t = SphereHit(o, v, new Vector3(p.x, p.y + y, p.z), r, best);
                        if (t < best) { best = t; target = p; }
                    }
            }
            foreach (var c in g.population.cars)
            {
                if (c == g.car || c == skip || c.dead) continue;
                var dir = Mathx.Direction(c.yaw);
                foreach (float off in new[] { -c.length * .27f, 0f, c.length * .27f })
                {
                    float t = SphereHit(o, v, new Vector3(c.x + dir.x * off, c.y + c.height * .53f, c.z + dir.y * off), c.width * .53f, best);
                    if (t < best) { best = t; target = c; }
                }
            }
            var h = g.population.heli;
            if (h != null && !h.dead)
            {
                float t = SphereHit(o, v, new Vector3(h.x, h.y + .69f, h.z), 1.95f, best);
                if (t < best) { best = t; target = h; }
            }
            if (includeProps)
            {
                var mid = o + v * (best * .5f);
                foreach (int i in g.world.PropIds(mid.x, mid.z, best * .5f + 2))
                {
                    var p = g.world.props[i]; float y = g.world.Ground(p.x, p.z);
                    bool lamp = p.kind == "lamp";
                    foreach (float level in lamp ? LampLevels : PropLevels)
                    {
                        float t = SphereHit(o, v, new Vector3(p.x, y + level, p.z), lamp ? .33f : .52f, best);
                        if (t < best) { best = t; target = i; }
                    }
                }
            }
            return (best, target);
        }

        public bool Punching => punchTime >= 0;

        public float PunchPose
        {
            get
            {
                if (!Punching) return 0;
                float t = punchTime;
                if (t < .075f) return (float)(-.12 * punchSide * Math.Sin(Math.PI * t / .075));
                double phase = Mathx.Clamp((t - .075) / .315, 0.0, 1.0);
                return (float)(punchSide * Math.Pow(Math.Max(0, Math.Sin(Math.PI * phase)), .72));
            }
        }

        public void CancelPunch() { punchTime = -1; punchHit = false; }

        void PunchContact()
        {
            var f = Mathx.Direction(g.yaw); float fx = f.x, fz = f.y;
            var candidates = new List<(float score, object who)>();
            foreach (var p in g.population.peds)
            {
                if (p.dead || p.ragdoll != null || Mathf.Abs(g.py - p.y) > .94f) continue;
                float dx = p.x - g.px, dz = p.z - g.pz, d = Mathx.Hypot(dx, dz);
                float front = fx * dx + fz * dz, side = dx * fz - dz * fx;
                if (d > 1.68f || front < -.04f || Mathf.Abs(side) > .51f + .42f * Mathf.Max(0, front)) continue;
                if (ShopArt.Unobstructed(g.world, g.BodyPoint, new Vector3(p.x, p.y + 1.29f, p.z)))
                    candidates.Add((d + Mathf.Abs(side) * .32f, p));
            }
            var dog = g.missions.companion;
            if (dog != null && dog.aboard == null)
            {
                float dx = dog.x - g.px, dz = dog.z - g.pz, front = fx * dx + fz * dz, side = dx * fz - dz * fx;
                if (Mathx.Hypot(dx, dz) < 1.36f && front > -.04f && Mathf.Abs(side) < .43f + .34f * front)
                {
                    Vector3 chest = default; foreach (var s in dog.HitSpheres()) { chest = s.center; break; }
                    if (Mathf.Abs(chest.y - g.py) < 1.15f && ShopArt.Unobstructed(g.world, g.BodyPoint, chest))
                        candidates.Add((Mathx.Hypot(dx, dz) + Mathf.Abs(side) * .32f, dog));
                }
            }
            if (candidates.Count > 0)
            {
                var pick = candidates[0];
                foreach (var c in candidates) if (c.score < pick.score) pick = c;
                if (pick.who is MissionDog chispa) { hitmarker = .18f; chispa.Damage(DAMAGE[0], true); return; }
                var p = (Pedestrian)pick.who;
                float dx = p.x - g.px, dz = p.z - g.pz;
                float length = Mathx.Hypot(dx, dz); if (length == 0) length = 1; dx /= length; dz /= length;
                p.Damage(DAMAGE[0], dx, dz, 2.9f, true); hitmarker = .18f;
                g.audio.Play("impact", .28f);
                if (p.role == "dealer" && !g.armory.angry && !p.dead) g.armory.Warn();
                p.Punched(dx, dz);
                if (p.role != "guard" && p.role != "officer") g.Alarm(p.x, p.z, p.dead ? 13 : 8, "assault", p);
                return;
            }
            var ray = new Vector3(fx, 0, fz); var (_, item) = Pick(g.BodyPoint, ray, 1.45f);
            if (item is int prop) g.BreakProp(prop, fx * 3, fz * 3);
            else if (item != null && !(item is Pedestrian)) DamageUnit(item, 9f, true);
        }

        static void DamageUnit(object item, float amount, bool credit)
        {
            switch (item)
            {
                case Vehicle c: c.Damage(amount, credit); break;
                case AirUnit h: h.Damage(amount, credit); break;
                case MissionDog d: d.Damage(amount, credit); break;
            }
        }

        public void Fire()
        {
            int s = slot;
            if (g.provisions.equipped || cooldown > 0 || g.mode != "play" || g.pier.Riding || g.car != null || g.down != null || g.entry.target != null || g.respawnTime > 0) return;
            if (s != 0 && ammo[s] <= 0)
            {
                if (emptyNotice <= 0) { g.Notice("Out of ammo  /  visit Gulf Arms", 2); emptyNotice = 1.5f; }
                return;
            }
            cooldown = REFIRE[s]; g.yaw = g.camYaw;
            var o = g.BodyPoint; var f = Mathx.Direction(g.camYaw); float fx = f.x, fz = f.y; bool blocked = false;
            var start = new Vector3(o.x + fx * .31f + fz * .27f, o.y + .10f, o.z + fz * .31f - fx * .27f);
            Vector3 v;
            if (s == 0)
            {
                punchSide *= -1; punchTime = 0; punchHit = false;
                g.audio.Play("punch", .40f); g.PosePlayer(); return;
            }
            else
            {
                ammo[s] -= 1; shotCount += 1; g.population.GunNoise(g.pos.x, g.pos.y);
                var (aimpoint, _) = Reticle(REACH[s] + 12);
                g.aimBlend = 1; poseTime = s == 3 ? .27f : .21f;
                g.PosePlayer(1, aimpoint);
                start = g.player.MuzzleWorld();
                var aim = Unit(aimpoint - start);
                if (Vector3.Dot(aim, g.AimDirection()) < .12f) aim = g.AimDirection();
                float spread = (g.aimDown ? .0013f : .0065f) * (s == 2 ? 1.55f : 1f);
                float ax = aim.x + g.rng.UniformF(-spread, spread), ay = aim.y + g.rng.UniformF(-spread, spread), az = aim.z + g.rng.UniformF(-spread, spread);
                v = Unit(new Vector3(ax, ay, az));
                g.player.FlashShot(g.rng.RandRange(360), g.rng.UniformF(.9f, 1.2f));
                Spark(start, new Vector3(v.x * .52f, .51f + v.y * .25f, v.z * .52f), "b6aaa4", s < 3 ? .095f : .22f, .24f, "smoke");
                if (s == 1 || s == 2 || s == 4)
                {
                    var breech = start - v * (s == 1 ? .18f : .40f);
                    Spark(breech, new Vector3(fz * 1.65f - fx * .53f, 1.6f, -fx * 1.65f - fz * .53f), s == 4 ? "c55e42" : "d7a653", s == 4 ? .067f : .054f, .63f, "brass");
                }
                lightTime = .07f; g.renderer.SetShot(1, start);
                g.audio.Play(new[] { "punch", "pistol", "rifle", "rocket", "shotgun" }[s], .52f, g.rng.UniformF(.95f, 1.05f));
                // A muzzle pushed into a wall cannot send a shot through the obstruction.
                var shoulder = new Vector3(o.x, o.y + .15f, o.z); var arm = Unit(start - shoulder);
                float span = Vector3.Distance(shoulder, start), clear = g.world.Trace(shoulder, arm, span);
                blocked = clear < span - .015f;
                if (blocked) { start = shoulder + arm * Mathf.Max(.01f, clear - .025f); v = arm; }
                recoil = Mathf.Min(1, recoil * .24f + (s == 3 || s == 4 ? 1f : .83f));
            }
            if (s == 3)
            {
                var node = Particle("light", "ffc474").CopyTo(g.renderer.root);
                node.SetPos(start); node.SetScale(.22f);
                rockets.Add(new Rocket { node = node, pos = start, vel = v * 51 });
                g.Alarm(start.x, start.z, 3, "noise");
                return;
            }
            int count = s == 4 ? 8 : 1; bool connected = false;
            for (int i = 0; i < count; i++)
            {
                var ray = v;
                if (s == 4 && i != 0)
                {
                    float spread = g.aimDown ? .057f : .085f;
                    float rx = v.x + g.rng.UniformF(-spread, spread), ry = v.y + g.rng.UniformF(-spread, spread), rz = v.z + g.rng.UniformF(-spread, spread);
                    ray = Unit(new Vector3(rx, ry, rz));
                }
                var (d, target) = Pick(start, ray, blocked ? .16f : REACH[s]);
                var end = start + ray * d;
                if (s != 0 && i < 2 && (s != 2 || shotCount % 2 != 0)) Tracer(start, end);
                if (target != null)
                {
                    hitmarker = .19f;
                    if (target is int prop) g.BreakProp(prop, ray.x * 4, ray.z * 4);
                    else if (target is MissionDog chispa)
                    {
                        connected = true;
                        chispa.Damage(DAMAGE[s] * (s == 4 ? Mathf.Max(.32f, 1 - d / 53) : 1), true);
                        if (chispa.dead) return;
                    }
                    else if (target is Pedestrian person)
                    {
                        connected = true;
                        float damage = DAMAGE[s] * (s == 4 ? Mathf.Max(.32f, 1 - d / 53) : 1);
                        person.Damage(damage, ray.x, ray.z, s == 0 ? 4 : 3, true);
                        if (person.role != "guard") g.Alarm(person.x, person.z, person.dead ? 13 : 8, "assault", person);
                    }
                    else
                    {
                        connected = true;
                        string role = target is Vehicle tc ? tc.role : "";
                        bool unitHit = role == "police" || role == "patrol" || role == "block" || target == g.population.heli;
                        DamageUnit(target, DAMAGE[s] * .83f, true);
                        g.Alarm(start.x, start.z, unitHit ? 9 : 3, unitHit ? "unit" : "traffic", target, unitHit);
                    }
                }
                if (d < REACH[s] - .05f && (s != 4 || i < 3)) Burst(end);
            }
            if (s != 0 && !connected) g.Alarm(start.x, start.z, 2, "noise");
        }

        public void Explode(Vector3 p, float radius = 8.5f, bool owner = true, Vehicle ignore = null)
        {
            Burst(p, true);
            var dog = g.missions.companion;
            if (dog != null)
            {
                Vector3 chest = default; foreach (var s in dog.HitSpheres()) { chest = s.center; break; }
                float d = Vector3.Distance(p, chest);
                if (d < radius && ShopArt.Unobstructed(g.world, p, chest)) dog.Damage(135 * (1 - d / radius), owner);
            }
            foreach (var ped in new List<Pedestrian>(g.population.peds))
            {
                float d = Vector3.Distance(p, new Vector3(ped.x, ped.y + 1, ped.z));
                if (d < radius && !ped.dead)
                {
                    float den = Mathf.Max(.2f, Mathx.Hypot(ped.x - p.x, ped.z - p.z));
                    ped.Damage(135 * (1 - d / radius), (ped.x - p.x) / den, (ped.z - p.z) / den, 11 * (1 - d / radius), owner);
                }
            }
            foreach (var car in new List<Vehicle>(g.population.cars))
            {
                if (car == ignore || car.dead) continue;
                float d = Vector3.Distance(p, new Vector3(car.x, car.y + .7f, car.z));
                if (d < radius) car.Damage(147 * (1 - d / radius), owner);
            }
            var h = g.population.heli;
            if (h != null && !h.dead && Vector3.Distance(p, new Vector3(h.x, h.y + .7f, h.z)) < radius) h.Damage(140);
            float dist = Vector3.Distance(p, g.BodyPoint);
            if (dist < radius) g.Hurt((1 - dist / radius) * 55);
            foreach (int i in new List<int>(g.world.PropIds(p.x, p.z, radius * .82f))) g.BreakProp(i, 2, 2);
            if (owner) g.Alarm(p.x, p.z, 17, "blast");
        }

        public void EnemyShot(Vector3 start, float damage, float reach, HumanView weapon = null, string sound = "rifle")
        {
            if (!g.Sight(start, reach) || g.respawnTime > 0) return;
            g.population.GunNoise(start.x, start.z, true);
            var body = g.BodyPoint; var delta = body - start; float d = Mathf.Sqrt(delta.x * delta.x + delta.y * delta.y + delta.z * delta.z);
            bool hit = g.rng.Random() < Mathf.Max(.24f, .78f - d * .009f);
            float off = hit ? .1f : 1.7f;
            float ex = body.x + g.rng.UniformF(-off, off), ey = body.y + g.rng.UniformF(-off, off), ez = body.z + g.rng.UniformF(-off, off);
            Tracer(start, new Vector3(ex, ey, ez), "ff997b", .03f);
            if (weapon != null) weapon.FlashShot(g.rng.RandRange(360), 1);
            else Spark(start, Vector3.zero, "ffda8e", .19f, .055f);
            g.audio.Play(sound, Mathx.Clamp(.37f - d * .005f, .045f, .32f), sound == "rifle" ? 1.12f : .97f);
            if (hit)
            {
                if (g.car != null) g.car.Damage(damage * .76f);
                else g.Hurt(damage);
            }
        }

        public void Tick(float dt)
        {
            if (Punching)
            {
                if (g.car != null || g.entry.target != null || g.down != null || g.respawnTime != 0 || g.pier.Riding) CancelPunch();
                else
                {
                    punchTime += dt;
                    if (punchTime >= .15f && !punchHit) { punchHit = true; PunchContact(); }
                    if (punchTime >= .39f) CancelPunch();
                }
            }
            cooldown = Mathf.Max(0, cooldown - dt); poseTime = Mathf.Max(0, poseTime - dt); recoil *= (float)Math.Exp(-dt * 13.0);
            g.player.FadeFlash(dt);
            if (lightTime > 0) { lightTime = Mathf.Max(0, lightTime - dt); g.renderer.SetShotGlow(lightTime / .07f); }
            var live = new List<Trail>();
            foreach (var t in trails)
            {
                t.age += dt;
                if (t.age >= t.duration) { t.node.Remove(); continue; }
                float travel = (t.length - t.tail) * t.age / t.duration;
                t.node.SetPos(t.start + t.v * travel); t.node.SetScale(t.width, t.width, t.tail);
                live.Add(t);
            }
            trails = live;
            hitmarker = Mathf.Max(0, hitmarker - dt); emptyNotice = Mathf.Max(0, emptyNotice - dt);
            foreach (var r in new List<Rocket>(rockets))
            {
                float reach = r.vel.magnitude * dt; var v = Unit(r.vel);
                var (d, target) = Pick(r.pos, v, reach);
                r.pos = r.pos + v * d; r.time += dt; r.node.SetPos(r.pos);
                if (target != null || d < reach - .001f || r.time > 2.65f)
                {
                    r.node.Remove(); rockets.Remove(r); Explode(r.pos);
                }
                else if ((int)(r.time * 27) != (int)((r.time - dt) * 27))
                    Spark(r.pos, new Vector3(0, .32f, 0), "b5a1aa", .27f, .47f, "smoke");
            }
            foreach (var f in new List<FX>(fx))
            {
                f.life -= dt;
                if (f.life <= 0) { f.node.Remove(); fx.Remove(f); continue; }
                if (f.kind == "line") continue;
                f.pos += f.vel * dt;
                if (f.kind != "smoke") f.vel += new Vector3(0, -7, 0) * dt;
                float age = 1 - f.life / f.duration;
                if (f.kind == "brass")
                {
                    float floor = g.world.Ground(f.pos.x, f.pos.z) + .02f;
                    if (f.pos.y < floor) { f.pos = new Vector3(f.pos.x, floor, f.pos.z); f.vel = new Vector3(f.vel.x * .5f, Mathf.Abs(f.vel.y) * .21f, f.vel.z * .5f); }
                    f.node.SetHpr(age * 370, age * 640, age * 210);
                }
                f.node.SetPos(f.pos); f.node.SetScale(f.size * (f.kind == "smoke" ? 1 + age : Mathf.Max(.08f, 1 - age)));
            }
        }
    }
}
