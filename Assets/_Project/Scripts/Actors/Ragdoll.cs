using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>ragdoll.py: a short-lived constrained Verlet skeleton for pedestrian impacts.</summary>
    public sealed class Ragdoll
    {
        static readonly Vector3[] OFFSETS =
        {
            new Vector3(0, .85f, 0), new Vector3(0, 1.40f, 0), new Vector3(-.265f, 1.34f, 0), new Vector3(.265f, 1.34f, 0),
            new Vector3(-.275f, .86f, .065f), new Vector3(.275f, .86f, .065f), new Vector3(-.13f, .45f, .018f), new Vector3(.13f, .45f, .018f),
            new Vector3(-.13f, .09f, .03f), new Vector3(.13f, .09f, .03f),
        };
        static readonly (int a, int b)[] LINKS =
        {
            (0, 1), (0, 2), (0, 3), (2, 3), (1, 2), (1, 3), (2, 4), (3, 5), (0, 6), (0, 7), (6, 8), (7, 9), (6, 7), (2, 7), (3, 6),
        };
        static readonly (int a, int b)[] LIMBS = { (2, 4), (3, 5), (0, 6), (0, 7), (6, 8), (7, 9) };

        readonly HumanView view;
        public readonly GameObject node;
        readonly World world;
        /// <summary>Hips, neck, shoulders, hands, knees and ankles in world space.</summary>
        public readonly Vector3[] p = new Vector3[10];
        readonly Vector3[] prev = new Vector3[10];
        readonly List<(int a, int b, float length)> links = new List<(int, int, float)>();
        readonly GameObject torso;
        readonly List<GameObject> limbs = new List<GameObject>();
        readonly Quaternion facing;
        float age, lastDt = 1f / 60;

        public Ragdoll(Pedestrian ped, float dx, float dz, float power)
            : this(ped.game, ped.view, ped.x, ped.y, ped.z, ped.yaw, ped.look, ped.role, dx, dz, power) { }

        public Ragdoll(County game, HumanView view, float x, float y, float z, float yaw, int look, string role, float dx, float dz, float power)
        {
            this.view = view; var root = view.node;
            view.rig.Hide();
            node = Geo.Node("impact skeleton", root.transform.parent);
            world = game.world;
            var forward = Mathx.Direction(yaw); var side = new Vector2(forward.y, -forward.x);
            for (int i = 0; i < OFFSETS.Length; i++)
            {
                float a = OFFSETS[i].x, h = OFFSETS[i].y, b = OFFSETS[i].z;
                var v = new Vector3(x + side.x * a + forward.x * b, y + h, z + side.y * a + forward.y * b);
                float weight = .82f + h * .27f;
                var impulse = new Vector3(dx * power * weight, (.2f + h * .25f) * power, dz * power * weight);
                if (i == 1 || i == 2 || i == 3) impulse += new Vector3(forward.x * .9f, .3f, forward.y * .9f);
                p[i] = v; prev[i] = v - impulse * (1f / 60);
            }
            foreach (var (a, b) in LINKS) links.Add((a, b, (p[b] - p[a]).magnitude));
            var (torsoSrc, arm, leg, shin) = Actors.PersonParts(look, role, Outfits.DEFAULT);
            torso = torsoSrc.CopyTo(node);
            if (role == "player" && game.vestOn) PeopleDetail.VestMesh().CopyTo(torso);
            foreach (var src in new[] { arm, arm, leg, leg, shin, shin }) limbs.Add(src.CopyTo(node));
            // Panda's axis-angle quaternion ignores the left-handed frame, unlike set_h; kept exactly as the original.
            facing = Quaternion.AngleAxis(-yaw, Vector3.up);
            Pose();
        }

        Quaternion Orient(Vector3 start, Vector3 end, float up = 1)
        {
            var v = end - start;
            if (v.sqrMagnitude < 1e-9f) return facing;
            v.Normalize(); var axis = Vector3.Cross(new Vector3(0, up, 0), v);
            float dot = Mathf.Max(-1, Mathf.Min(1, v.y * up));
            var q = Quaternion.identity;
            if (axis.sqrMagnitude > .00001f) { axis.Normalize(); q = Quaternion.AngleAxis(Mathf.Acos(dot) * Mathf.Rad2Deg, axis); }
            else if (dot < 0) q = Quaternion.AngleAxis(180, Vector3.right);
            // Panda composes left to right (facing, then q); Unity writes the same rotation as q * facing.
            return q * facing;
        }

        void Pose()
        {
            var q = Orient(p[0], p[1]); torso.SetQuat(q);
            torso.SetPos(p[0] - q * new Vector3(0, .80f, 0));
            for (int i = 0; i < LIMBS.Length; i++)
            {
                var (a, b) = LIMBS[i]; var start = p[a];
                if (a == 0) { var side = p[3] - p[2]; start += side * (b == 7 ? .245f : -.245f); }
                limbs[i].SetPos(start); limbs[i].SetQuat(Orient(start, p[b], -1));
            }
        }

        public void Step(float dt)
        {
            age += dt;
            if (age > 3.0f) return;
            dt = Mathf.Min(dt, .04f); float ratio = dt / Mathf.Max(.001f, lastDt); lastDt = dt;
            for (int i = 0; i < p.Length; i++)
            {
                var pt = p[i];
                var vel = (pt - prev[i]) * Mathf.Min(1.6f, ratio) * .989f;
                prev[i] = pt; var n = pt + vel + new Vector3(0, -18.2f * dt * dt, 0);
                if (world.Wall(n.x, n.z, .12f, n.y)) { n.x = pt.x; n.z = pt.z; }
                p[i] = n;
            }
            for (int it = 0; it < 5; it++)
            {
                foreach (var (a, b, length) in links)
                {
                    var delta = p[b] - p[a]; float size = delta.magnitude;
                    if (size > .0001f)
                    {
                        var c = delta * ((size - length) / size * .50f);
                        p[a] += c; p[b] -= c;
                    }
                }
                for (int i = 0; i < p.Length; i++)
                {
                    float ground = world.Ground(p[i].x, p[i].z) + (i < 4 ? .21f : .10f);
                    if (p[i].y < ground)
                    {
                        p[i].y = ground;
                        prev[i].x = p[i].x + (prev[i].x - p[i].x) * .84f;
                        prev[i].z = p[i].z + (prev[i].z - p[i].z) * .84f;
                    }
                }
            }
            Pose();
        }

        public void Nudge(float dx, float dz, float power)
        {
            age = Mathf.Min(age, .8f);
            for (int i = 0; i < prev.Length; i++)
            {
                float weight = i < 4 ? 1f : .68f;
                prev[i] -= new Vector3(dx * power, power * .24f, dz * power) * (weight * lastDt);
            }
        }

        public void Remove() => node.Remove();
    }
}
