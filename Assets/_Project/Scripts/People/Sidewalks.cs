using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>sidewalks.py: pedestrian paths use the pavement and the painted crossings in the street mesh.
    /// Points are compared exactly, as the original's float tuples are, and neighbours keep insertion order.</summary>
    public sealed class Sidewalks
    {
        public const float OFFSET = 9.51f;

        /// <summary>A dict that remembers insertion order (assignment to an existing key keeps its place).</summary>
        public sealed class Neighbours
        {
            public readonly List<Vector2> keys = new List<Vector2>();
            readonly Dictionary<Vector2, bool> crossing = new Dictionary<Vector2, bool>();
            public void Set(Vector2 n, bool c) { if (!crossing.ContainsKey(n)) keys.Add(n); crossing[n] = c; }
            public bool this[Vector2 n] => crossing[n];
        }

        readonly World world;
        readonly Dictionary<Vector2, Neighbours> links = new Dictionary<Vector2, Neighbours>();
        readonly Dictionary<Vector2Int, List<(Vector2 a, Vector2 b)>> local = new Dictionary<Vector2Int, List<(Vector2, Vector2)>>();

        public static Vector2 ClosestPoint(Vector2 p, Vector2 a, Vector2 b)
        {
            float dx = b.x - a.x, dz = b.y - a.y;
            float t = Mathx.Clamp(((p.x - a.x) * dx + (p.y - a.y) * dz) / (dx * dx + dz * dz), 0f, 1f);
            return new Vector2(a.x + t * dx, a.y + t * dz);
        }

        Neighbours Links(Vector2 n)
        {
            if (!links.TryGetValue(n, out var l)) links[n] = l = new Neighbours();
            return l;
        }

        List<(Vector2 a, Vector2 b)> Local(Vector2Int n)
        {
            if (!local.TryGetValue(n, out var l)) local[n] = l = new List<(Vector2, Vector2)>();
            return l;
        }

        public Sidewalks(World w)
        {
            world = w;
            void Connect(Vector2 a, Vector2 b, bool crossing) { Links(a).Set(b, crossing); Links(b).Set(a, crossing); }
            foreach (var (a, b) in w.edges)
            {
                float length = Mathx.Dist(a, b), dx = (b.x - a.x) / length, dz = (b.y - a.y) / length;
                foreach (int side in new[] { -1, 1 })
                {
                    float rx = dz * OFFSET * side, rz = -dx * OFFSET * side;
                    var start = new Vector2(a.x + dx * OFFSET + rx, a.y + dz * OFFSET + rz);
                    var end = new Vector2(b.x - dx * OFFSET + rx, b.y - dz * OFFSET + rz);
                    Connect(start, end, false);
                    Local(a).Add((start, end)); Local(b).Add((start, end));
                }
                foreach (var (node, sign) in new[] { (a, 1), (b, -1) })
                {
                    float x = node.x + sign * dx * OFFSET, z = node.y + sign * dz * OFFSET;
                    Connect(new Vector2(x + dz * OFFSET, z - dx * OFFSET), new Vector2(x - dz * OFFSET, z + dx * OFFSET), true);
                }
            }
        }

        void Start(Pedestrian ped)
        {
            var p = new Vector2(ped.x, ped.z); var segments = Local(world.Nearest(p.x, p.y));
            Vector2 foot = default, a = default, b = default; float best = float.MaxValue;
            foreach (var (sa, sb) in segments)
            {
                var f = ClosestPoint(p, sa, sb); float d = Mathx.Dist(p, f);
                if (d < best) { best = d; foot = f; a = sa; b = sb; }
            }
            Vector2 end;
            if (ped.panic > 0) end = Mathx.Dist(b, ped.fear) > Mathx.Dist(a, ped.fear) ? b : a;
            else end = ped.game.rng.Choice(new[] { a, b });
            ped.streetFrom = null; ped.streetTo = end; ped.crossing = false;
            ped.dest = Mathx.Dist(p, foot) > .50f ? foot : end;
        }

        public void Next(Pedestrian p)
        {
            if (p.x > 303.5f)
            {
                var rng = p.game.rng;
                if (p.panic != 0)
                {
                    int dz = p.z >= p.fear.y ? 1 : -1;
                    p.dest = new Vector2(Mathx.Clamp(p.x + (p.x - p.fear.x) * .8f, 305.5f, Mathx.Coast(p.z) - 5), p.z + dz * 12);
                }
                else
                {
                    float x = Mathx.Clamp(p.x + rng.UniformF(-8, 8), 305.5f, Mathx.Coast(p.z) - 5);
                    p.dest = new Vector2(x, p.z + rng.UniformF(-12, 12));
                }
                p.crossing = false; return;
            }
            if (p.streetTo == null) { Start(p); return; }
            if (!p.dest.Equals(p.streetTo.Value)) { p.dest = p.streetTo.Value; return; }
            var here = p.streetTo.Value; var nb = Links(here);
            var opts = new List<Vector2>();
            foreach (var n in nb.keys) if (p.streetFrom == null || !n.Equals(p.streetFrom.Value)) opts.Add(n);
            if (opts.Count == 0) opts.AddRange(nb.keys);
            Vector2 nxt;
            if (p.panic != 0)
            {
                nxt = opts[0]; double bestKey = double.NegativeInfinity;
                foreach (var n in opts)
                {
                    double key = Mathx.Dist(n, p.fear) - 17 * (nb[n] ? 1 : 0) + p.game.rng.Uniform(0, 3);
                    if (key > bestKey) { bestKey = key; nxt = n; }
                }
            }
            else
            {
                var weights = new List<double>(); foreach (var n in opts) weights.Add(nb[n] ? 1 : 6);
                nxt = p.game.rng.Choices(opts, weights);
            }
            p.streetFrom = here; p.streetTo = nxt; p.crossing = nb[nxt]; p.dest = nxt;
        }

        public bool InUnmarkedLane(float x, float z)
        {
            var node = world.Nearest(x, z); float dx = Mathf.Abs(x - node.x), dz = Mathf.Abs(z - node.y);
            if ((dx < 8.40f && Mathf.Abs(dz - OFFSET) < .87f) || (dz < 8.40f && Mathf.Abs(dx - OFFSET) < .87f)) return false;
            foreach (var other in world.links[node])
            {
                if (other.x == node.x && dx < 8.4f && Mathf.Min(node.y, other.y) - 8.4f <= z && z <= Mathf.Max(node.y, other.y) + 8.4f) return true;
                if (other.y == node.y && dz < 8.4f && Mathf.Min(node.x, other.x) - 8.4f <= x && x <= Mathf.Max(node.x, other.x) + 8.4f) return true;
            }
            return false;
        }

        public bool Waiting(Pedestrian p, List<Vehicle> cars)
        {
            if (!p.crossing || p.streetFrom == null || Mathx.Dist(new Vector2(p.x, p.z), p.streetFrom.Value) > 1.15f) return false;
            foreach (var c in cars)
            {
                if (Mathf.Abs(c.x - p.x) + Mathf.Abs(c.z - p.z) > 46) continue;
                var near = ClosestPoint(new Vector2(c.x, c.z), p.streetFrom.Value, p.streetTo.Value);
                var l = c.LocalPoint(near.x, near.y);
                if (Mathf.Abs(l.x) < c.width * .5f + 1.1f && -c.length * .52f < l.y && l.y < c.length * .6f + Mathf.Max(0, c.speed) * 1.9f) return true;
            }
            return false;
        }
    }
}
