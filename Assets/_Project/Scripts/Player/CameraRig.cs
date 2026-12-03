using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SundownCounty
{
    /// <summary>camera_rig.py: third-person spring arm and pixel-based pointer input in the game's Y-up coordinates.</summary>
    public static class Rig
    {
        public static float Blend(float rate, float dt) => (float)-(Math.Exp(-rate * (double)Math.Max(0f, dt)) - 1.0);

        public static float BoxHit(Vector3 origin, Vector3 ray, float limit, Vector2 bx, Vector2 by, Vector2 bz)
        {
            float near = 0, far = limit;
            for (int axis = 0; axis < 3; axis++)
            {
                float o = origin[axis], v = ray[axis];
                var (lo, hi) = axis == 0 ? (bx.x, bx.y) : axis == 1 ? (by.x, by.y) : (bz.x, bz.y);
                if (Mathf.Abs(v) < 1e-8f)
                {
                    if (o < lo || o > hi) return limit;
                }
                else
                {
                    float a = (lo - o) / v, b = (hi - o) / v;
                    near = Mathf.Max(near, Mathf.Min(a, b)); far = Mathf.Min(far, Mathf.Max(a, b));
                    if (near > far) return limit;
                }
            }
            return near;
        }
    }

    /// <summary>Mouse motion in window pixels, y up, clamped like the original's warped pointer.</summary>
    public sealed class Pointer
    {
        public bool focused;

        public void Reset() { focused = false; }

        public Vector2 Delta()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Application.isFocused) { Reset(); return Vector2.zero; }
            var d = mouse.delta.ReadValue();
            if (!focused) { focused = true; return Vector2.zero; }
            return new Vector2(Mathx.Clamp(d.x, -200, 200), Mathx.Clamp(d.y, -200, 200));
        }
    }

    public sealed class ChaseCamera
    {
        public Vector3? anchor;
        public float arm = 5, shoulder = .4f;
        object lastSubject = Missing;
        static readonly object Missing = new object();
        public bool wide;
        Vector2 lead;

        public float ClearLength(County game, Vector3 origin, Vector3 ray, float length, float radius = .24f)
        {
            var w = game.world;
            var end = origin + ray * length;
            float mx = (origin.x + end.x) * .5f, mz = (origin.z + end.z) * .5f;
            float reach = Mathf.Max(Mathf.Abs(end.x - origin.x), Mathf.Abs(end.z - origin.z)) * .5f + radius;
            float best = length;
            foreach (var b in w.NearbyBuildings(mx, mz, reach))
                best = Rig.BoxHit(origin, ray, best, new Vector2(b.x - b.w / 2 - radius, b.x + b.w / 2 + radius),
                    new Vector2(b.bottom - radius, b.h + radius), new Vector2(b.z - b.d / 2 - radius, b.z + b.d / 2 + radius));
            foreach (int idx in w.PropIds(mx, mz, reach * 1.42f + 1.2f))
            {
                var prop = w.props[idx];
                float r = radius + (prop.kind == "lamp" ? .17f : .49f);
                float y = w.Ground(prop.x, prop.z);
                best = Rig.BoxHit(origin, ray, best, new Vector2(prop.x - r, prop.x + r),
                    new Vector2(y - radius, y + (prop.kind == "lamp" ? 6 : 1.12f) + radius), new Vector2(prop.z - r, prop.z + r));
            }
            foreach (var car in game.population.cars)
            {
                if (game.entry.phase == "board" && car == game.entry.target) continue;
                if (car == game.car || Mathf.Abs(car.x - mx) > reach + 4 || Mathf.Abs(car.z - mz) > reach + 4) continue;
                var f = Mathx.Direction(car.yaw);
                float ox = origin.x - car.x, oz = origin.z - car.z;
                var local = new Vector3(ox * f.y - oz * f.x, origin.y - car.y, ox * f.x + oz * f.y);
                var vec = new Vector3(ray.x * f.y - ray.z * f.x, ray.y, ray.x * f.x + ray.z * f.y);
                best = Rig.BoxHit(local, vec, best, new Vector2(-car.width / 2 - radius, car.width / 2 + radius),
                    new Vector2(.22f - radius, car.height + radius), new Vector2(-car.length / 2 - radius, car.length / 2 + radius));
            }
            int steps = Math.Max(2, (int)Math.Ceiling(best / .32) + 1);
            for (int i = 1; i < steps; i++)
            {
                float t = Mathf.Min(best, i * .32f);
                var p = origin + ray * t;
                if (p.y < w.Ground(p.x, p.z) + radius) { best = Mathf.Max(0, t - .33f); break; }
            }
            return best < length ? Mathf.Max(0, best - .025f) : length;
        }

        public (Vector3 eye, Vector3 dest) Solve(County game, float dt, bool snap = false)
        {
            var car = game.car; bool aim = game.aiming;
            var body = game.BodyPoint;
            if (anchor == null || Vector3.Distance(body, anchor.Value) > 17) snap = true;
            bool newSubject = !ReferenceEquals(lastSubject, car);
            lastSubject = car;
            var leadTarget = car != null ? new Vector2(Mathx.Clamp(car.vx * .11f, -3, 3), Mathx.Clamp(car.vz * .11f, -3, 3)) : Vector2.zero;
            float k = snap ? 1 : Rig.Blend(5, dt);
            lead += (leadTarget - lead) * k;
            var pivot = new Vector3(body.x + lead.x, body.y + (car != null ? .55f : .23f), body.z + lead.y);
            k = snap ? 1 : Rig.Blend(car != null ? 15 : 22, dt);
            anchor = snap ? pivot : anchor.Value + (pivot - anchor.Value) * k;
            // Never smooth the pivot through a corner, a fast turn, or a vehicle door.
            var center = new Vector3(body.x, pivot.y, body.z);
            var shift = anchor.Value - center;
            float span = shift.magnitude;
            if (span > .01f)
            {
                var r = shift / span;
                span = ClearLength(game, center, r, span, .12f);
                anchor = center + r * span;
            }
            float targetShoulder = aim ? .78f : (car != null ? 0f : .38f);
            shoulder += (targetShoulder - shoulder) * (snap ? 1 : Rig.Blend(12, dt));
            var right = Mathx.Direction(game.camYaw + 90);
            var side = new Vector3(right.x, 0, right.y);
            float width = ClearLength(game, anchor.Value, side, shoulder, .16f);
            pivot = anchor.Value + side * width;
            var v = game.AimDirection();
            float length = car != null ? 8.4f + Mathf.Min(Mathf.Abs(car.speed) * .075f, 2.8f) : (aim ? 2.75f : 5.2f);
            if (wide && !aim) length *= 1.22f;
            var ray = -v;
            float safe = ClearLength(game, pivot, ray, length);
            if (snap) arm = safe;
            else arm = Mathf.Min(safe, arm + (length - arm) * Rig.Blend(newSubject ? 5 : 7, dt));
            var eye = pivot + ray * arm;
            eye.y = Mathf.Max(eye.y, game.world.Ground(eye.x, eye.z) + .19f);
            return (eye, eye + v * 16);
        }

        public void Follow(County game, float dt, float dx, float dy, float ax, float ay)
        {
            game.camYaw = Mathx.PyMod(game.camYaw + dx * .145f + ax * dt * 95, 360f);
            game.camPitch = Mathx.Clamp(game.camPitch + dy * .13f + ay * dt * 69, -61, 44);
            if (dx != 0 || dy != 0 || ax != 0 || ay != 0) { game.cameraIdle = 0; return; }
            game.cameraIdle += dt;
            var car = game.car;
            if (car != null && Mathf.Abs(car.speed) > 3 && game.cameraIdle > 1.65f)
            {
                // Preserve the driver's chosen orbit while stopped or backing into a space.
                if (car.speed > 3) game.camYaw += Mathx.AngleDiff(car.yaw, game.camYaw) * Rig.Blend(2.2f, dt);
                game.camPitch += (-11 - game.camPitch) * Rig.Blend(.8f, dt);
            }
        }
    }
}
