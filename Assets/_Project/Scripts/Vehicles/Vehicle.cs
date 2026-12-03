using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>vehicle_physics.py: arcade tyre grip, weight transfer, airborne motion and transient vehicle damage.
    /// Traffic, police and mission code add their own fields in other parts of this partial class.</summary>
    public sealed partial class Vehicle
    {
        public readonly County game;
        public readonly string kind;
        public string role, name, tint;
        public readonly float width, length, height, top, power;
        public readonly HashSet<object> peopleTouch = new HashSet<object>();
        public float x, y, z, yaw;
        public float vx, vz, vy, speed, steer, lean, spin, pitch;
        public float hp, maxHp;
        public bool braking, dead, lights = true;
        public float touch, deadTime;
        public Vector2Int nodeFrom; public Vector2Int? nodeTo;
        public Vector2? waypoint; public float routeTime, shotTime = 1.5f;
        public float cruise, stuck;
        public bool occupied, special;
        public readonly CarView view;

        public Vehicle(County game, string kind, float x, float z, float yaw, string tint, string role = "traffic")
        {
            this.game = game; this.kind = kind; this.role = role;
            var s = Actors.SPECS[kind];
            name = s.name; width = s.w; length = s.l; height = s.h; top = s.top; power = s.power;
            this.tint = tint;
            this.x = x; this.z = z; this.yaw = yaw;
            y = game.world.Ground(x, z);
            hp = kind == "swat" ? 210f : (kind == "cruiser" ? 135f : 100f);
            maxHp = hp;
            nodeFrom = game.world.Nearest(x, z); nodeTo = null;
            cruise = game.rng.UniformF(9.0, 14.0);
            occupied = role == "traffic" || role == "police" || role == "rival";
            view = new CarView(game.renderer.root, kind, tint);
            view.Update(this, 0);
        }

        public Vector2 LocalPoint(float px, float pz)
        {
            var f = Mathx.Direction(yaw); float dx = px - x, dz = pz - z;
            return new Vector2(dx * f.y - dz * f.x, dx * f.x + dz * f.y);
        }

        public Vector2 WorldPoint(float side, float forward)
        {
            var f = Mathx.Direction(yaw);
            return new Vector2(x + side * f.y + forward * f.x, z - side * f.x + forward * f.y);
        }

        public bool Overlaps(float px, float pz, float radius = .34f)
        {
            var l = LocalPoint(px, pz);
            float dx = Mathf.Max(Mathf.Abs(l.x) - width * .5f, 0f), dz = Mathf.Max(Mathf.Abs(l.y) - length * .5f, 0f);
            return dx * dx + dz * dz < radius * radius;
        }

        public void EntryBrake(float dt)
        {
            var f = Mathx.Direction(yaw);
            float travel = vx * f.x + vz * f.y;
            if (Mathf.Abs(travel) < .28f && Mathx.Hypot(vx, vz) < .55f)
            {
                vx = vz = speed = 0;
                Drive(dt, 0, 0, true);
            }
            else Drive(dt, Mathx.Clamp(-travel / 1.8f, -1, 1), 0, true);
            braking = true; view.Update(this, (float)game.clock);
        }

        public void Damage(float amount, bool credit = false)
        {
            if (dead) return;
            hp -= amount;
            view.SetWear(Mathx.Clamp(1 - hp / maxHp, 0, 1));
            if (hp <= 0) game.BlowCar(this, credit);
        }

        public void Drive(float dt, float gas, float turn, bool handbrake = false, bool boost = false)
        {
            if (dead) return;
            var g = game; var w = g.world;
            float sx = x, sy = y, sz = z, syaw = yaw;
            touch = Mathf.Max(0, touch - dt);
            var f = Mathx.Direction(yaw);
            float forward = vx * f.x + vz * f.y;
            braking = handbrake || gas * forward < -1f;
            steer = Mathx.Approach(steer, turn, dt * (handbrake ? 4.3f : 3.5f));
            bool grounded = y <= w.Ground(x, z) + .15f;
            float accel = power * (boost ? 1.09f : 1f);
            if (gas * forward < -.5f) accel = 25f;
            else if (gas < 0) accel = 7.1f;
            if (grounded)
            {
                forward += gas * accel * dt;
                forward = Mathx.Approach(forward, 0f, dt * (.48f + Mathf.Abs(forward) * .058f + forward * forward * .0023f + (handbrake ? 4.0f : 0f)));
                forward = Mathx.Clamp(forward, -11, top);
                float steerRate = (39 + 25 / (1 + Mathf.Abs(forward) * .045f)) * (handbrake ? 1.54f : 1f);
                yaw += steer * steerRate * Mathx.Clamp(Mathf.Abs(forward) / 3.5f, 0, 1) * (forward < 0 ? -1 : 1) * dt;
                var d = Mathx.Direction(yaw);
                // Reproject the previous momentum into the turned frame before applying tyre grip.
                float side = vx * d.y - vz * d.x;
                float grip = handbrake ? 1.45f : 7.4f;
                side *= (float)Math.Exp(-dt * grip);
                vx = d.x * forward + d.y * side; vz = d.y * forward - d.x * side;
                lean = Mathx.Approach(lean, Mathx.Clamp(-steer * Mathf.Abs(forward) * .32f, -6, 6), dt * 22);
            }
            float old = y;
            float nx = x + vx * dt, nz = z + vz * dt;
            float radius = width * .48f;
            var a = Mathx.Direction(yaw);
            bool Blocked(float bx, float bz)
            {
                if (w.Ground(bx, bz) > y + .62f) return true;
                foreach (float k in new[] { -length * .29f, length * .29f })
                    if (w.Wall(bx + a.x * k, bz + a.y * k, radius, y + .45f)) return true;
                return false;
            }
            float impact = Mathx.Hypot(vx, vz);
            bool hit = false;
            if (!Blocked(nx, z)) x = nx;
            else { vx *= -.31f; hit = true; }
            if (!Blocked(x, nz)) z = nz;
            else { vz *= -.31f; hit = true; }
            if (hit && touch <= 0 && impact > 5)
            {
                touch = .65f;
                Damage((impact - 4) * .96f);
                g.Impact(x, y + .6f, z);
            }
            float terrain = w.Ground(x, z);
            if (terrain > y - .12f && grounded)
            {
                vy = Mathf.Max(-3, Mathf.Min(13, (terrain - old) / Mathf.Max(.001f, dt)));
                y = terrain;
            }
            else
            {
                vy -= 20f * dt; y += vy * dt;
                if (y <= terrain) { y = terrain; vy = 0; }
            }
            pitch = Mathx.Approach(pitch, Mathx.Clamp(vy * 1.5f, -12, 15), dt * 45);
            speed = vx * a.x + vz * a.y;
            spin = Mathx.PyMod(spin + speed * dt / .355f * Mathf.Rad2Deg, 360f);
            if (w.Water(x, z) && y < -.43f) g.SinkCar(this);
            if (impact > 2.4f && (role == "player" || role == "police" || role == "rival"))
                foreach (int i in PropImpacts.HitProps(this, sx, sy, sz, syaw))
                {
                    g.BreakProp(i, vx, vz);
                    vx *= .94f; vz *= .94f;
                }
            float slip = Mathf.Abs(vx * a.y - vz * a.x);
            if (role == "player" && handbrake && impact > 10 && (slip > 2.2f || Mathf.Abs(steer) > .48f)) g.audio.Skid();
            view.Update(this, (float)g.clock);
        }
    }

    /// <summary>prop_impacts.py: continuous contact between a moving vehicle and a street fixture's oriented footprint.</summary>
    public static class PropImpacts
    {
        // Half width, half depth, height above the mounting surface.
        public static readonly Dictionary<string, (float hw, float hl, float h)> BOUNDS = new Dictionary<string, (float, float, float)>
        {
            ["lamp"] = (.18f, .18f, 5.8f), ["bench"] = (1f, .34f, 1.03f), ["bin"] = (.35f, .35f, 1.01f),
            ["hydrant"] = (.27f, .20f, .87f), ["news"] = (.31f, .27f, 1.06f),
        };

        static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;

        /// <summary>Every unbroken fixture the car's swept box crossed since (ox, oy, oz, oldYaw). Collected eagerly.</summary>
        public static List<int> HitProps(Vehicle car, float ox, float oy, float oz, float oldYaw)
        {
            var hits = new List<int>();
            var w = car.game.world;
            float dx = car.x - ox, dz = car.z - oz;
            float radius = Mathx.Hypot(car.length, car.width) * .5f + Mathx.Hypot(dx, dz) * .5f + 1.15f;
            var forward = Mathx.Direction(oldYaw + Mathx.AngleDiff(car.yaw, oldYaw) * .5f); var right = new Vector2(forward.y, -forward.x);
            foreach (int idx in w.PropIds(ox + dx * .5f, oz + dz * .5f, radius))
            {
                var prop = w.props[idx]; var (hw, hl, h) = BOUNDS[prop.kind];
                float bottom = w.Ground(prop.x, prop.z) + prop.baseY;
                if (Mathf.Min(oy, car.y) + .19f > bottom + h || Mathf.Max(oy, car.y) + car.height < bottom) continue;
                var pf = Mathx.Direction(prop.yaw); var pr = new Vector2(pf.y, -pf.x); float start = 0, end = 1;
                bool separated = false;
                foreach (var axis in new[] { forward, right, pf, pr })
                {
                    float span = car.length * .5f * Mathf.Abs(Dot(forward, axis)) + car.width * .5f * Mathf.Abs(Dot(right, axis)) +
                                 hl * Mathf.Abs(Dot(pf, axis)) + hw * Mathf.Abs(Dot(pr, axis));
                    float offset = Dot(new Vector2(ox - prop.x, oz - prop.z), axis), travel = Dot(new Vector2(dx, dz), axis);
                    if (Mathf.Abs(travel) < 1e-7f)
                    {
                        if (Mathf.Abs(offset) > span) { separated = true; break; }
                    }
                    else
                    {
                        float a = (-span - offset) / travel, b = (span - offset) / travel;
                        if (a > b) { var t = a; a = b; b = t; }
                        start = Mathf.Max(start, a); end = Mathf.Min(end, b);
                        if (start > end) { separated = true; break; }
                    }
                }
                if (!separated) hits.Add(idx);
            }
            return hits;
        }
    }
}
