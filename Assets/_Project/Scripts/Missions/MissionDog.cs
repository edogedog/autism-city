using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;
using static SundownCounty.Mathx;
using static SundownCounty.PeopleDetail;

namespace SundownCounty
{
    /// <summary>mission_dog.Chispa: a shepherd mix with a walk cycle, passenger pose and a trail-following leash.</summary>
    public sealed class MissionDog
    {
        /// <summary>audio_gen.DOG_CALLS: (start, length, f0, f1, force) syllables, used here for the jaw.</summary>
        public static readonly Dictionary<string, (float start, float length, float f0, float f1, float force)[]> DOG_CALLS =
            new Dictionary<string, (float, float, float, float, float)[]>
            {
                ["dog_pickup"] = new[] { (.02f, .16f, 287f, 156f, .85f), (.29f, .21f, 318f, 179f, 1f) },
                ["dog_warning"] = new[] { (.01f, .26f, 198f, 98f, 1f), (.32f, .23f, 185f, 91f, .93f), (.62f, .27f, 165f, 84f, .82f) },
                ["dog_hurt"] = new[] { (.01f, .12f, 262f, 415f, .81f), (.124f, .30f, 490f, 161f, 1f) },
            };

        const int TRAIL = 140;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        readonly County g;
        public readonly GameObject node, body, head, jaw, tail;
        readonly List<(GameObject n, int side, bool fore)> legs = new List<(GameObject, int, bool)>();
        public float x, z, yaw = 174, phase; public Vehicle aboard;
        public bool bonded, released;
        public readonly LinkedList<Vector2> trail = new LinkedList<Vector2>();
        float boardAge = .65f; Vector3 boardStart;
        public float hp = 48; public bool dead, gone; readonly Action onDeath;
        string call = "dog_pickup"; float callAge = 3, callPitch = 1; public float lift, hunch;
        public Vector3? previousFoot;

        static GameObject Join(GameObject parent, string name, Action<Batch> draw)
            => Actors.Shared(name + "#chispa", () => { var m = new Batch(); draw(m); return m; }).CopyTo(parent);

        public MissionDog(County g, float x, float z, Action onDeath)
        {
            this.g = g; node = Geo.Node("Chispa", g.renderer.root);
            body = Geo.Node("spine", node);
            this.x = x; this.z = z; this.onDeath = onDeath;
            Join(body, "tan coat, saddle and bib", m =>
            {
                Oval(m, 0, .43f, -.035f, .156f, .175f, .337f, "bd8e55", PAINT, 18);
                Oval(m, 0, .507f, -.080f, .151f, .118f, .28f, "665747", PAINT, 18);
                Oval(m, 0, .433f, .20f, .142f, .197f, .145f, "cd9d61", PAINT, 16);
                Oval(m, 0, .43f, .28f, .103f, .159f, .075f, "e6c79c");
            });
            head = Join(body, "ears, collar and muzzle", m =>
            {
                m.Tube(V(0, -.05f, 0), V(0, .11f, .073f), .09f, .115f, "bd8d59", PAINT, 14);
                m.Tube(V(0, .045f, .041f), V(0, .078f, .063f), .116f, .110f, "418e92", PAINT, 15);
                m.Tube(V(0, .058f, .151f), V(0, .006f, .171f), .008f, .006f, "bfa269", METAL, 6);
                Oval(m, 0, -.004f, .172f, .019f, .024f, .007f, "d8b76d", METAL, 10);
                Oval(m, 0, .157f, .10f, .132f, .124f, .146f, "bd8d55", PAINT, 18);
                Oval(m, 0, .124f, .222f, .084f, .061f, .111f, "c5ab83");
                Oval(m, 0, .141f, .309f, .057f, .036f, .033f, "393433", PAINT, 14);
                m.Tube(V(-.042f, .103f, .29f), V(.042f, .101f, .29f), .005f, .006f, "625343", PAINT, 7);
                foreach (int s in new[] { -1, 1 })
                {
                    m.Quad(V(s * .037f, .236f, .092f), V(s * .107f, .381f, .060f), V(s * .145f, .207f, .039f), V(s * .098f, .189f, .13f), "8e6a49");
                    m.Quad(V(s * .062f, .237f, .105f), V(s * .107f, .342f, .082f), V(s * .128f, .224f, .077f), V(s * .092f, .213f, .117f), "bc8b76");
                    Oval(m, s * .082f, .195f, .207f, .023f, .018f, .013f, "382f29", PAINT, 12);
                    Oval(m, s * .084f - .005f, .201f, .219f, .006f, .006f, .003f, "f6e2bd", PAINT, 8);
                    m.Tube(V(s * .065f, .219f, .201f), V(s * .100f, .221f, .184f), .009f, .006f, "dfbc84", PAINT, 7);
                }
            });
            head.SetPos(0, .53f, .196f);
            jaw = Join(head, "moving lower muzzle", m =>
            {
                Oval(m, 0, 0, .052f, .065f, .028f, .096f, "a08664", PAINT, 14);
                Oval(m, 0, .018f, .063f, .050f, .014f, .078f, "674f46", PAINT, 12);
                Oval(m, 0, .020f, .109f, .029f, .010f, .035f, "b97e73", PAINT, 10);
            });
            jaw.SetPos(0, .091f, .149f);
            tail = Join(body, "tail", m =>
            {
                m.Tube(V(0, 0, 0), V(0, .11f, -.20f), .065f, .045f, "a47c50", PAINT, 10);
                m.Tube(V(0, .11f, -.20f), V(0, .24f, -.32f), .047f, .026f, "75614f", PAINT, 10);
                m.Tube(V(0, .24f, -.32f), V(0, .28f, -.35f), .027f, .008f, "ead4b0", PAINT, 9);
            });
            tail.SetPos(0, .47f, -.30f);
            foreach (bool fore in new[] { false, true })
                foreach (int side in new[] { -1, 1 })
                {
                    var n = Join(node, fore ? "foreleg" : "hind leg", m =>
                    {
                        Oval(m, 0, -.076f, 0, .061f, .113f, .075f, "b08351");
                        m.Tube(V(0, -.10f, 0), V(0, -.31f, .014f), .044f, .030f, "d2aa76", PAINT, 10);
                        Oval(m, 0, -.352f, .041f, .042f, .042f, .074f, "e3c392", PAINT, 12);
                    });
                    legs.Add((n, side, fore));
                }
            Pose(g.world.Ground(x, z), 0, false);
        }

        public void Bark(string call, float gain = 1, float pitch = 1)
        {
            this.call = call; callAge = 0; callPitch = pitch;
            g.audio.Play(call, gain, pitch);
        }

        public IEnumerable<(Vector3 center, float r)> HitSpheres()
        {
            var root = g.renderer.root.transform;
            foreach (var (n, local, r) in new[] { (body, V(0, .44f, -.15f), .195f), (body, V(0, .47f, .13f), .195f), (head, V(0, .16f, .135f), .151f) })
                yield return (root.InverseTransformPoint(n.transform.TransformPoint(local)), r);
        }

        public void Damage(float amount, bool credit = false)
        {
            if (dead || gone || amount <= 0) return;
            hp = Mathf.Max(0, hp - amount);
            if (hp == 0)
            {
                dead = true; Bark("dog_hurt", .83f);
                onDeath();
            }
            else hunch = .24f;
        }

        public void Disappear()
        {
            gone = true;
            if (node) node.Remove();
        }

        public void Animate(float dt)
        {
            callAge += dt * callPitch;
            hunch = Mathf.Max(0, hunch - dt);
        }

        public void Pose(float y, float speed, bool sit)
        {
            node.SetPos(x, y + .027f + lift, z); node.SetH(-yaw);
            float moving = Mathf.Min(speed / 2.4f, 1); double u = Math.Sin(phase);
            body.SetPos(0, sit ? -.105f : (float)(.016 * Math.Abs(u) * moving), 0);
            body.SetP(sit ? -11 : (float)(2.1 * u * moving - 16 * lift + 20 * hunch));
            head.SetHpr((float)(11 * Math.Sin(phase * .21)), (float)(-5 + 3 * Math.Sin(phase * .54)), (float)(3 * Math.Sin(phase * .29)));
            double opening = 0;
            foreach (var (start, length, _, _, force) in DOG_CALLS[call])
            {
                double t = (callAge - start) / (double)length;
                if (0 < t && t < 1) { opening = Math.Pow(Math.Sin(Math.PI * t), .60) * force; break; }
            }
            jaw.SetP((float)(-23 * opening)); head.SetP(head.GetP() + (float)(6 * opening));
            tail.SetH((float)(22 * Math.Sin(phase * 1.48))); tail.SetP((float)(-3 + 4 * Math.Cos(phase) - 30 * lift));
            foreach (var (n, side, fore) in legs)
            {
                n.SetPos(side * .107f, !sit || fore ? .385f : .262f, fore ? .171f : -.241f);
                double stride = 27 * u * side * (fore ? 1 : -1) * moving;
                n.SetP(!sit ? (float)(stride + lift * (fore ? -104 : 74)) : (fore ? 7 : -56));
            }
        }

        public void WalkTo(Vector2 goal, float dt, float stop = .40f, float? pace = null)
        {
            float dx = goal.x - x, dz = goal.y - z, gap = Hypot(dx, dz);
            float speed = 0;
            if (gap > stop)
            {
                speed = pace ?? Mathf.Min(7.20f, 1.45f + gap * 1.32f);
                float step = Mathf.Min(gap - stop, dt * speed);
                float nx = x + dx / gap * step, nz = z + dz / gap * step;
                float y = g.world.Ground(x, z);
                foreach (var (px, pz) in new[] { (nx, nz), (nx, z), (x, nz) })
                    if (!g.world.Wall(px, pz, .16f, y + .29f) && !g.world.Water(px, pz)) { x = px; z = pz; break; }
                yaw += AngleDiff(Heading(dx, dz), yaw) * Mathf.Min(1, dt * 9);
            }
            phase += dt * (2.7f + Mathf.Min(speed, 5) * 4.4f);
            Pose(g.world.Ground(x, z), speed, false);
        }

        public void Ride(Vehicle car, float dt)
        {
            if (aboard != car)
            {
                boardAge = 0; boardStart = new Vector3(x, node.GetPos().y, z); trail.Clear();
            }
            aboard = car; boardAge = Mathf.Min(.65f, boardAge + dt);
            // The front passenger seat is opposite the driver's bust in every body style.
            var root = g.renderer.root.transform; var carNode = car.view.node.transform;
            var point = carNode.InverseTransformPoint(root.TransformPoint(new Vector3(car.x, car.y, car.z)));
            var local = new Vector3(point.x + car.width * .225f, point.y + car.height * .355f, point.z + car.length * .008f);
            var world = root.InverseTransformPoint(carNode.TransformPoint(local));
            yaw = car.yaw;
            if (boardAge < .65f)
            {
                float f = boardAge / .65f, s = f * f * (3 - 2 * f);
                world = boardStart + (world - boardStart) * s;
                world.y += .30f * Mathf.Sin(f * Mathf.PI);
            }
            x = world.x; z = world.z; phase += dt * 2.8f; Pose(world.y, 0, true);
        }

        public void Follow(float dt)
        {
            if (g.car != null) { Ride(g.car, dt); return; }
            if (aboard != null)
            {
                aboard = null; trail.Clear();
                // Use the player's verified exit position when another vehicle or a wall blocks the passenger door.
                x = g.px; z = g.pz;
            }
            if (trail.Count == 0 || Dist(trail.Last.Value, g.pos) > .30f)
            {
                trail.AddLast(g.pos);
                if (trail.Count > TRAIL) trail.RemoveFirst();
            }
            while (trail.Count > 1 && Dist(new Vector2(x, z), trail.First.Value) < .48f) trail.RemoveFirst();
            float behind = Mathf.Max(Dist(new Vector2(x, z), g.pos), .28f * trail.Count);
            WalkTo(trail.First.Value, dt, trail.Count == 1 ? .72f : .04f, Mathf.Min(11, 2.1f + behind * 1.65f));
        }
    }
}
