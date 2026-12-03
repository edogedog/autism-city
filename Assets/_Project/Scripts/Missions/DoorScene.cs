using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>node.set_shader(cast_shader()) for a subtree, with the node's previous state kept for set_state.</summary>
    public sealed class ShaderSwap
    {
        static Material performance;
        public static Material Performance => performance ? performance : performance = new Material(Resources.Load<Shader>("Shaders/Performance")) { name = "door 28 performance" };

        readonly List<(Renderer r, Material[] original)> swapped = new List<(Renderer, Material[])>();

        public void Apply(GameObject node)
        {
            foreach (var r in node.GetComponentsInChildren<Renderer>(true))
            {
                bool known = false;
                foreach (var s in swapped) if (s.r == r) { known = true; break; }
                if (!known) swapped.Add((r, r.sharedMaterials));
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Performance;
                r.sharedMaterials = mats;
            }
        }

        public void Restore()
        {
            foreach (var (r, original) in swapped) if (r) r.sharedMaterials = original;
            swapped.Clear();
        }
    }

    /// <summary>A recorded cutscene driven by DogRun: pose at a time, frame a camera, clean up.</summary>
    public interface ICinematic
    {
        float t { get; }
        bool closedInterior { get; }
        /// <summary>Scene length in seconds; it may run past the end of its recording.</summary>
        float Length { get; }
        void Pose(float t);
        (Vector3 eye, Vector3 dest, float lens) Camera();
        void Close();
    }

    /// <summary>door28_scene.py: six continuous performances, cut between authored camera tracks at recording time.
    /// Owner adjustment: after "look what they've done" two shots are inserted, a low insert on the rug, the stain and the
    /// trash during the pause, then the player's face looking down at it while Don starts his next line.</summary>
    public sealed class DoorScene : ICinematic
    {
        public const float THROW = 15.10f, IMPACT = 15.53f;
        public static readonly float[] CUTS = { 0f, 4.20f, 8.42f, 9.25f, 10.30f, 11.75f, 14.58f, 20.70f };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Position eye, eye at end of shot, attention point at start/end, horizontal field of view.
        public static readonly (Vector3 a, Vector3 b, Vector3 c, Vector3 d, float fov)[] CAMERAS =
        {
            (V(-2.52f, 1.58f, -4.32f), V(-1.85f, 1.62f, -3.91f), V(.10f, 1.35f, -.12f), V(.02f, 1.43f, .05f), 55f),
            (V(2.99f, 1.70f, 4.29f), V(3.44f, 1.68f, 5.92f), V(-.04f, 1.28f, .80f), V(.27f, 1.33f, 2.85f), 63f),
            (V(-3.92f, 2.44f, 5.50f), V(-3.56f, 2.03f, 5.62f), V(.09f, .85f, 3.54f), V(.27f, 1.04f, 3.55f), 68f),
            (V(.38f, .64f, 2.28f), V(.10f, .62f, 2.33f), V(.12f, .04f, 3.42f), V(-.12f, .04f, 3.48f), 50f),
            (V(.02f, 1.47f, 3.13f), V(.0f, 1.47f, 3.08f), V(-.96f, 1.60f, 2.71f), V(-.96f, 1.60f, 2.71f), 36f),
            (V(-1.52f, 1.68f, 1.57f), V(-1.30f, 1.68f, 1.84f), V(.40f, 1.46f, 3.58f), V(.56f, 1.48f, 3.72f), 48f),
            (V(.63f, 1.83f, 6.26f), V(.56f, 1.77f, 6.20f), V(-.23f, 1.40f, 2.48f), V(-.12f, 1.40f, 2.55f), 64f),
            (V(-1.33f, 1.65f, 4.78f), V(-1.06f, 1.66f, 4.87f), V(.74f, 1.48f, 3.91f), V(.83f, 1.52f, 3.98f), 52f),
        };

        // Positions are local to the door. Head turns and breathing are layered on top.
        public static readonly (double t, double a, double b, double c)[] DON_PATH =
        {
            (0, -.08, .76, 184), (1.55, -.08, .76, 184), (2.22, -.06, .32, 179), (3.8, -.05, .42, 166), (4.85, -.25, 1.02, 144),
            (5.8, .02, 1.61, 79), (6.72, .54, 2.50, 48), (7.55, .94, 3.36, 36), (8.5, 1.09, 3.92, -54), (9.26, 1.08, 4.02, -112),
            (11.1, 1.03, 4.02, -121), (12.6, 1.01, 3.93, -131), (14.23, 1.10, 4.02, -122), (14.92, 1.11, 4.01, -156),
            (15.16, 1.04, 3.87, -182), (15.8, 1.06, 3.88, -170), (18.7, 1.15, 4.03, -163), (20.71, 1.17, 4.05, -161),
            (21.64, 1.09, 4.01, -123), (22.85, .93, 3.92, -119), (24.20, 1.01, 4.04, -117), (27.20, 1.03, 4.03, -124),
        };
        public static readonly (double t, double a, double b, double c)[] PLAYER_PATH =
        {
            (0, .84, -.60, 17), (.39, .85, -.59, 17), (1.6, .56, -1.05, 4), (2.17, .46, -1.26, -9), (4.18, .44, -1.26, -8),
            (4.88, .24, -.66, -10), (5.67, .05, .13, 0), (6.63, -.24, 1.14, 8), (7.65, -.69, 2.17, 36), (8.68, -.94, 2.69, 56),
            (11.8, -.97, 2.72, 55), (14.85, -.91, 2.69, 57), (15.58, -1.00, 2.59, 62), (16.45, -1.05, 2.49, 101),
            (18.4, -1.01, 2.55, 84), (20.92, -.96, 2.67, 54), (24.0, -.91, 2.69, 54), (27.20, -.91, 2.69, 55),
        };
        // Local wrist targets permit independent pantomime and keep the bottle in his left hand.
        static readonly (double, double, double) REST_L = (-.32, .97, .16), REST_R = (.32, .94, .10);
        static (double t, double a, double b, double c) K(double t, (double a, double b, double c) v) => (t, v.a, v.b, v.c);
        public static readonly (double t, double a, double b, double c)[] LEFT =
        {
            K(0, REST_L), K(1.85, REST_L), (2.38, -.42, 1.21, .21), (3.55, -.34, 1.09, .19), (4.55, -.27, .98, .16),
            (6.22, -.37, 1.16, .22), (8.30, -.30, 1.11, .16), (9.47, -.44, 1.09, .18), (10.9, -.35, 1.18, .21),
            (11.75, -.37, 1.09, .23), (12.38, -.48, 1.51, .28), (13.28, -.41, 1.38, .20),
            (14.23, -.50, 1.58, .31), (14.71, -.43, 1.44, .12), (14.96, -.55, 1.61, -.23),
            (15.10, -.36, 1.51, .48), (15.34, -.24, 1.20, .55), (15.82, -.37, .97, .14),
            (17.20, -.56, 1.15, .23), (18.96, -.34, 1.13, .18), (20.69, -.33, 1.00, .13),
            (22.41, -.50, 1.30, .18), (23.81, -.35, 1.04, .16), (25.66, -.47, 1.20, .22), K(27.15, REST_L),
        };
        public static readonly (double t, double a, double b, double c)[] RIGHT =
        {
            K(0, REST_R), (1.57, .29, 1.19, .34), (2.08, .54, 1.36, .28), (2.84, .36, 1.16, .20),
            (3.8, .55, 1.53, .28), (4.62, .30, 1.42, .41), (5.06, .57, 1.57, .15),
            (5.66, .38, 1.37, .40), (6.6, .55, 1.32, .34), (7.62, .36, 1.03, .20), (8.36, .56, 1.13, .22),
            (9.13, .34, .89, .45), (10.30, .33, 1.01, .50), (11.19, .41, .94, .47),
            (11.76, .37, 1.17, .35), (12.48, .59, 1.63, .18), (13.34, .41, 1.42, .36),
            (14.28, .58, 1.63, .26), (15.0, .43, 1.19, .12), (15.42, .38, 1.29, .17), (16.35, .51, 1.40, .26),
            (18.66, .35, 1.14, .23), (20.70, .34, 1.02, .15), (21.71, .44, 1.40, .39),
            (22.46, .21, 1.42, .60), (23.29, .27, 1.39, .51), (24.04, .40, 1.24, .37),
            (24.64, .21, 1.45, .60), (26.01, .28, 1.37, .53), (27.13, .28, 1.27, .48),
        };

        static Vector3 Mix(Vector3 a, Vector3 b, float u) => a + (b - a) * u;

        public static float Ease(float a, float b, float t)
        {
            float u = Mathx.Clamp((t - a) / (b - a), 0, 1);
            return u * u * (3 - 2 * u);
        }

        static int BisectRight(float[] keys, float t)
        {
            int lo = 0, hi = keys.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (t < keys[mid]) hi = mid; else lo = mid + 1; }
            return lo;
        }

        /// <summary>Time-aware Hermite interpolation with slope limiting, including the fast throwing stroke.</summary>
        public static Vector3 Spline((double t, double a, double b, double c)[] keys, double t)
        {
            int lo = 0, hi = keys.Length;
            while (lo < hi) { int mid = (lo + hi) / 2; if (t < keys[mid].t) hi = mid; else lo = mid + 1; }
            int i = lo - 1;
            if (i < 0) return new Vector3((float)keys[0].a, (float)keys[0].b, (float)keys[0].c);
            var last = keys[keys.Length - 1];
            if (i >= keys.Length - 1) return new Vector3((float)last.a, (float)last.b, (float)last.c);
            var k0 = keys[i]; var k1 = keys[i + 1]; double t0 = k0.t, t1 = k1.t, h = t1 - t0, u = (t - t0) / h;
            var kp = keys[Math.Max(0, i - 1)]; var kn = keys[Math.Min(keys.Length - 1, i + 2)]; double tp = kp.t, tn = kn.t;
            double slope(double delta, double v) => delta * v > 0 ? Math.Abs(Math.Min(Math.Abs(v), Math.Abs(delta) * 2.0)) * Math.Sign(delta) : 0.0;
            double axis(double p0, double v0, double v1, double p1)
            {
                double d = v1 - v0;
                double m0 = slope(d, (v1 - p0) * h / (t1 - tp)), m1 = slope(d, (p1 - v0) * h / (tn - t0));
                return (1 - u) * v0 + u * v1 + u * (1 - u) * ((1 - u) * (m0 - d) + u * (d - m1));
            }
            return new Vector3((float)axis(kp.a, k0.a, k1.a, kn.a), (float)axis(kp.b, k0.b, k1.b, kn.b), (float)axis(kp.c, k0.c, k1.c, kn.c));
        }

        readonly County g; readonly RecordedTake take;
        readonly GameObject stage; readonly Don don;
        readonly ShaderSwap castStage = new ShaderSwap(), castPlayer = new ShaderSwap();
        public bool closedInterior { get; private set; }
        public float Length => take.duration;
        readonly List<(GameObject n, Vector3 v, float spin)> shards = new List<(GameObject, Vector3, float)>();
        Vector3? origin; readonly Vector3 hit = new Vector3(-3.58f, 1.81f, .163f);
        public int shot; public float t { get; private set; }
        readonly GameObject scuff;

        public DoorScene(County g, RecordedTake take)
        {
            this.g = g; this.take = take;
            stage = Geo.Node("Door 28 performance", g.renderer.root); stage.SetPos(Sites.AX, .13f, Sites.AZ);
            don = new Don(stage);
            closedInterior = false;
            var rng = new PyRandom(1501);
            string[] tints = { "549766", "80b380", "316a48", "c5ad70", "579976" };
            for (int j = 0; j < 28; j++)
            {
                var m = new Batch(); float wide = rng.UniformF(.016, .045), length = rng.UniformF(.029, .086);
                m.Quad(V(-wide, 0, -.006f), V(wide * .3f, length, 0), V(wide, -length * .36f, .007f), V(-wide, 0, -.006f), tints[j % 5], j % 5 != 3 ? GLASS : PAINT);
                var n = Actors.Shared("bottle fragment#door28 " + j, () => m).CopyTo(stage); n.Hide();
                float vx = rng.UniformF(-2.7, 2.3), vy = rng.UniformF(-.6, 3.2), vz = rng.UniformF(.35, 3.65);
                shards.Add((n, new Vector3(vx, vy, vz), rng.UniformF(-390, 390)));
            }
            var impact = new Batch();
            for (int j = 0; j < 7; j++)
            {
                double a = rng.Uniform(0, Math.PI * 2), r = rng.Uniform(.035, .10);
                impact.Tube(V(0, 0, 0), V((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r), .001f), .006f, .002f, "865449", PAINT, 5);
            }
            scuff = Actors.Shared("bottle impact#door28", () => impact).CopyTo(stage); scuff.SetPos(hit); scuff.Hide();
            castStage.Apply(stage); castPlayer.Apply(g.player.node);
            g.ResetActions(); g.audio.Stop(); g.subtitle = ""; g.subtitleUntil = g.clock; g.toastTime = 0;
            g.SetMode("cinematic"); g.marker.Hide(); g.gate.Hide();
            g.player.node.Show(); g.CameraMask(g.player.node, true);
            Pose(0);
        }

        public void Begin() => take.Start();

        void ActorPose(float t, bool held)
        {
            var path = Spline(DON_PATH, t); float step = Ease(4.1f, 4.8f, t) * (1 - Ease(7.75f, 8.67f, t));
            float level = take.Mouth(t);
            Vector3? point = null;
            if (8.65f < t && t < 11.6f) point = new Vector3(.02f, .10f, 3.36f);
            if (t > 21.65f)
            {
                var p = Spline(PLAYER_PATH, t); point = new Vector3(p.x, 1.37f, p.y);
            }
            don.Pose(t, new Vector3(path.x, 0, path.y), path.z, (float)(5.2 * Math.Sin(t * 1.33)), Spline(LEFT, t), Spline(RIGHT, t),
                     level, step, point, held);
        }

        public void Pose(float t)
        {
            this.t = t; shot = BisectRight(CUTS, t) - 1;
            bool enclosed = t >= 10.05f;
            if (closedInterior != enclosed)
            {
                closedInterior = enclosed;
                g.city.chunkRoot.gameObject.Show(!enclosed);
            }
            g.city.donDoor.SetH(105 * Ease(1.62f, 2.02f, t) - 11 * Ease(2.02f, 2.33f, t) + 2 * Ease(2.33f, 2.56f, t) - 95.5f * Ease(7.65f, 10.05f, t));
            if (t >= THROW && origin == null)
            {
                ActorPose(THROW, true);
                origin = don.glass.GetPos(stage.transform);
                don.glass.transform.SetParent(stage.transform, true); don.glass.SetQuat(don.glass.transform.localRotation);
            }
            ActorPose(t, t < THROW);
            if (origin != null && t >= THROW)
            {
                if (t < IMPACT)
                {
                    float f = (t - THROW) / (IMPACT - THROW); var p = Mix(origin.Value, hit, f); p.y += .33f * 4 * f * (1 - f);
                    don.glass.SetPos(p); don.glass.SetHpr(50 * f, -35 - 208 * f, -8 - 123 * f);
                }
                else
                {
                    don.glass.Hide(); scuff.Show();
                    float age = t - IMPACT;
                    foreach (var (n, v, spin) in shards)
                    {
                        float flight = (v.y + Mathf.Sqrt(v.y * v.y + 2 * 9.8f * (hit.y - .040f))) / 9.8f;
                        float air = Mathf.Min(age, flight), after = Mathf.Max(0, age - flight);
                        float drift = air + .16f * (1 - Mathf.Exp(-5 * after));
                        float y = hit.y + v.y * air - 4.9f * air * air;
                        if (after < .24f) y += Mathf.Max(0, after * (.24f - after) * 3);
                        n.SetPos(hit.x + v.x * drift, Mathf.Max(.040f, y), hit.z + v.z * drift);
                        n.SetHpr(spin * drift, age < flight ? 71 + spin * air * .72f : 88, 25 + spin * air);
                        n.Show();
                    }
                }
            }
            var pp = Spline(PLAYER_PATH, t); float moving = Ease(4.15f, 4.83f, t) * (1 - Ease(8.01f, 8.73f, t));
            var at = Sites.CinematicPoint(new Vector3(pp.x, 0, pp.y));
            float bell = 1 - Ease(.38f, .88f, t);
            float flinch = Ease(1.63f, 1.87f, t) * (1 - Ease(2.1f, 2.52f, t)) + .92f * Ease(15.09f, 15.35f, t) * (1 - Ease(15.64f, 16.46f, t));
            g.player.Pose(at.x, at.y, at.z, pp.z, t * 8.5f, moving, boarding: bell, stagger: flinch);
            g.player.rig.SetR((float)(Math.Sin(t * 1.8) * .75 + 3 * flinch));
            g.player.rig.SetH((float)(Math.Sin(t * 1.37) * 2.3));
            // The player takes in the mess during the inserted reaction shot.
            float look = Ease(9.3f, 9.9f, t) * (1 - Ease(11.45f, 12.1f, t));
            if (look > 0) g.player.rig.SetP(-6 * look);
        }

        public (Vector3 eye, Vector3 dest, float lens) Camera()
        {
            int i = shot; float start = CUTS[i], end = i < CUTS.Length - 1 ? CUTS[i + 1] : take.duration;
            float u = Mathx.Clamp((t - start) / (end - start), 0, 1), f = .48f * u + .52f * u * u * (3 - 2 * u);
            var (a, b, c, d, fov) = CAMERAS[i];
            var e = Mix(a, b, f); var target = Mix(c, d, f);
            // A small shoulder drift runs through the edits; lens moves never depend on game framerate.
            e.x += .021f * Mathf.Sin(t * 1.63f); e.y += .013f * Mathf.Sin(t * 2.07f + .6f);
            target.x += .018f * Mathf.Sin(t * 1.45f); target.y += .012f * Mathf.Sin(t * 2.23f);
            return (Sites.CinematicPoint(e), Sites.CinematicPoint(target), fov);
        }

        public void Close()
        {
            take.Stop(); g.city.chunkRoot.gameObject.Show(); g.city.donDoor.SetH(0); castStage.Restore(); stage.Remove();
            castPlayer.Restore(); g.px = Sites.BELL.x; g.pz = Sites.BELL.y - .46f; g.py = g.world.Ground(g.px, g.pz);
            g.yaw = g.camYaw = 180; g.camPitch = -9; g.rig.anchor = null;
            g.grounded = true; g.velocityY = 0; g.PosePlayer(0);
            if (g.mode == "cinematic") g.SetMode("play");
            g.accumulator = 0; g.CameraFrame(0, true); g.MakePrompt();
        }
    }
}
