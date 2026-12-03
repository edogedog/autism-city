using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    public sealed class BeachSpot
    {
        public readonly float x, z, yaw; public readonly string color; public readonly bool seated;
        public BeachSpot(float x, float z, float yaw, string color, bool seated) { this.x = x; this.z = z; this.yaw = yaw; this.color = color; this.seated = seated; }
    }

    public sealed class BeachCove
    {
        public readonly float x, z; public readonly BeachSpot[] towels; public readonly Vector2[] court;
        public BeachCove(float x, float z, BeachSpot[] towels, Vector2[] court) { this.x = x; this.z = z; this.towels = towels; this.court = court; }
    }

    /// <summary>beach_life.py: Coral Strand towel groups and a beach ball passed between three animated residents.</summary>
    public static class BeachLife
    {
        public static readonly string[] COLORS = { "d88365", "5caeaa", "9c94c1", "d7aa59", "87a876", "cc819e" };
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        static readonly Dictionary<string, GameObject> parasols = new Dictionary<string, GameObject>();

        public static GameObject Parasol(string color)
        {
            if (parasols.TryGetValue(color, out var hit) && hit) return hit;
            var m = new Batch();
            m.Tube(V(0, 0, 0), V(.11, 2.43, -.05), .047f, .044f, "a88761", METAL, 9);
            for (int j = 0; j < 12; j++)
            {
                double a = j * Math.PI * 2 / 12, b = (j + 1) * Math.PI * 2 / 12, c = (a + b) / 2;
                Vector3 p(double angle, double r, double y) => V(.11 + Math.Cos(angle) * r, y, -.05 + Math.Sin(angle) * r);
                string shade = j % 2 == 0 ? color : "f4dfb7";
                m.Quad(p(a, 0, 2.52), p(a, .78, 2.40), p(b, .78, 2.40), p(b, 0, 2.52), shade);
                m.Quad(p(a, .78, 2.40), p(a, 1.70, 2.00), p(c, 1.75, 1.96), p(c, .78, 2.40), shade);
                m.Quad(p(c, .78, 2.40), p(c, 1.75, 1.96), p(b, 1.70, 2.00), p(b, .78, 2.40), shade);
                m.Quad(p(a, 1.70, 2), p(c, 1.75, 1.96), p(c, 1.75, 1.80), p(a, 1.70, 1.89), shade);
                m.Quad(p(c, 1.75, 1.96), p(b, 1.70, 2), p(b, 1.70, 1.89), p(c, 1.75, 1.80), shade);
                m.Tube(p(a, 0, 2.27), p(a, 1.67, 1.99), .013f, .012f, "b59a77", METAL, 5, false);
            }
            m.Tube(V(.11, 2.48, -.05), V(.11, 2.61, -.05), .063f, .03f, "b59364", METAL, 8);
            return parasols[color] = Geo.Template(m, "striped parasol");
        }

        public static List<BeachCove> Dress(CityView city)
        {
            var groups = new List<BeachCove>();
            int i = -1;
            for (int z = -405; z < 421; z += 62)
            {
                i++;
                bool skip = false;
                foreach (int q in new[] { -235, 95, 163, 259 }) if (Math.Abs(z - q) < 14) skip = true;
                if (skip) continue;
                float x = 327f + (i % 3) * 1.4f;
                // The long axes of the towels follow the local shore normal, feet toward the water.
                float normal = Mathx.Heading(1f, -(Mathx.Coast(z + 1f) - Mathx.Coast(z - 1f)) * .5f);
                var spots = new[] { new BeachSpot(x, z, normal, COLORS[i % 6], false), new BeachSpot(x + 3.65f, z + 2.5f, normal, COLORS[(i + 2) % 6], true) };
                for (int j = 0; j < spots.Length; j++)
                {
                    var s = spots[j];
                    var mesh = city.At(s.x, s.z); var f = Mathx.Direction(s.yaw); float fx = f.x, fz = f.y; var w = city.world;
                    Vector3 point(float a, float b, float lift)
                    {
                        float xx = s.x + fz * a + fx * b, zz = s.z - fx * a + fz * b;
                        return new Vector3(xx, w.Ground(xx, zz) + lift, zz);
                    }
                    void cloth(float a, float b, float lo, float hi, Tint tint, float lift = .025f)
                        => mesh.Quad(point(a, lo, lift), point(b, lo, lift), point(b, hi, lift), point(a, hi, lift), tint, PAINT, null, new Vector3(0, 1, 0));
                    cloth(-.62f, .62f, -1.22f, 1.22f, s.color);
                    foreach (int side in new[] { -1, 1 })
                    {
                        foreach (float zz in new[] { .76f, .83f, 1.07f }) cloth(-.62f, .62f, zz * side - .020f, zz * side + .020f, "f3e5c4", .031f);
                        for (int k = 0; k < 14; k++)
                        {
                            float xx = -.59f + k * .09f;
                            mesh.Tube(point(xx, side * 1.21f, .033f), point(xx + .016f, side * 1.29f, .018f), .014f, .009f, "e9d8b4", PAINT, 4, false);
                        }
                    }
                    if (j == 0)
                    {
                        float xx = s.x - 1.28f, zz = s.z - .22f;
                        var n = Parasol(COLORS[(i + 1) % 6]).CopyTo(city.root); n.SetPos(xx, w.Ground(xx, zz), zz); n.SetH((i * 37) % 360);
                        w.Barrier(xx, zz, .13f, .13f, w.Ground(xx, zz) + 2);
                    }
                    else
                    {
                        float xx = s.x + 1f, zz = s.z + 1.36f, y = w.Ground(xx, zz);
                        mesh.Box(xx, y + .18f, zz, .58f, .32f, .39f, "77a8ab"); mesh.Box(xx, y + .36f, zz, .61f, .055f, .42f, "f1ddbc");
                    }
                }
                float cx = x + 7.4f, cz = z + 9.5f;
                var court = i % 2 != 0 || (-115 < z && z < -50) ? new[] { new Vector2(cx - 2.55f, cz - 1.1f), new Vector2(cx + 2.5f, cz - .7f), new Vector2(cx + .1f, cz + 3.3f) } : new Vector2[0];
                groups.Add(new BeachCove(x, z, spots, court));
            }
            return groups;
        }

        static GameObject ball;

        public static GameObject BallMesh()
        {
            if (ball) return ball;
            var m = new Batch(); const double r = .254;
            string[] tints = { "e29a54", "f1d794", "e58173", "ede3ca", "69b3ae", "8aaace" };
            for (int j = 0; j < 12; j++)
            {
                double a = j * Math.PI * 2 / 12, b = (j + 1) * Math.PI * 2 / 12;
                for (int k = 0; k < 10; k++)
                {
                    double u = k * Math.PI / 10 - Math.PI / 2, v = u + Math.PI / 10;
                    Vector3 p(double t, double h) => V(r * Math.Cos(h) * Math.Cos(t), r * Math.Sin(h), r * Math.Cos(h) * Math.Sin(t));
                    var n = p((a + b) / 2, (u + v) / 2);
                    m.Quad(p(a, u), p(b, u), p(b, v), p(a, v), tints[(j / 2) % 6], PAINT, null, n / (float)r);
                }
            }
            return ball = Geo.Template(m, "striped beach ball");
        }
    }

    /// <summary>beach_life.Beach: activates sunbathers and a volleyball circle near the player.</summary>
    public sealed class Beach
    {
        sealed class Active { public BeachCove site; public List<Pedestrian> loungers, players; public GameObject ball; }
        readonly County g;
        readonly List<Active> active = new List<Active>();
        float check;

        public Beach(County g) { this.g = g; check = 0f; }

        Active Find(BeachCove site) { foreach (var a in active) if (a.site == site) return a; return null; }

        public void Activate(BeachCove site)
        {
            var loungers = new List<Pedestrian>(); var players = new List<Pedestrian>();
            for (int i = 0; i < site.towels.Length; i++) { var s = site.towels[i]; loungers.Add(g.population.Ped(s.x, s.z, "sunbather", Mathx.PyMod((int)site.z + i * 7, 30))); }
            for (int i = 0; i < site.court.Length; i++) { var c = site.court[i]; players.Add(g.population.Ped(c.x, c.y, "volley", Mathx.PyMod(i * 7 + (int)site.x, 30))); }
            var b = players.Count > 0 ? BeachLife.BallMesh().CopyTo(g.renderer.root) : null;
            active.Add(new Active { site = site, loungers = loungers, players = players, ball = b });
        }

        public void Tick(float dt)
        {
            check -= dt;
            if (check <= 0)
            {
                check = .45f;
                foreach (var site in g.city.coves)
                {
                    float gap = Mathx.Dist(g.pos, new Vector2(site.x, site.z));
                    var found = Find(site);
                    if (gap < 84 && found == null) Activate(site);
                    else if (gap > 115 && found != null)
                    {
                        active.Remove(found);
                        if (found.ball) found.ball.Remove();
                        var all = new List<Pedestrian>(found.loungers); all.AddRange(found.players);
                        foreach (var p in all)
                            if (g.population.peds.Contains(p) && (p.role == "sunbather" || p.role == "volley"))
                            {
                                if (p.ragdoll != null) p.ragdoll.Remove();
                                p.view.node.Remove(); g.population.peds.Remove(p);
                            }
                    }
                }
            }
            float clockNow = (float)g.clock;
            foreach (var act in active)
            {
                var site = act.site;
                for (int i = 0; i < Math.Min(site.towels.Length, act.loungers.Count); i++)
                {
                    var s = site.towels[i]; var p = act.loungers[i];
                    if (p.role == "sunbather" && !p.dead && p.ragdoll == null && p.rise <= 0)
                    {
                        p.yaw = s.yaw; p.view.Lounge(p.x, p.y, p.z, p.yaw, clockNow * .8f + p.phase, s.seated); p.resting = true;
                    }
                }
                if (!act.ball) continue;
                var live = new List<(int idx, Pedestrian p)>();
                for (int idx = 0; idx < act.players.Count; idx++)
                {
                    var p = act.players[idx];
                    if (p.role == "volley" && !p.dead && p.ragdoll == null && p.rise <= 0) live.Add((idx, p));
                }
                if (live.Count < 2)
                {
                    var c0 = site.court[0]; act.ball.SetPos(c0.x + .8f, g.world.Ground(c0.x + .8f, c0.y) + .265f, c0.y);
                    continue;
                }
                const double period = 1.53; double clock = g.clock / period + .19; int cycle = (int)clock; float t = (float)(clock - cycle);
                int a = live[cycle % live.Count].idx, b = live[(cycle + 1) % live.Count].idx;
                Vector2 hand(int idx, int beat)
                {
                    var c = site.court[idx]; return new Vector2((float)(c.x + .32 * Math.Sin(beat * .79 + idx)), (float)(c.y + .22 * Math.Cos(beat * .64 - idx)));
                }
                var src = hand(a, cycle); var dst = hand(b, cycle + 1);
                float xx = src.x + (dst.x - src.x) * t, zz = src.y + (dst.y - src.y) * t;
                float yy = g.world.Ground(xx, zz) + 1.89f + 2.33f * 4 * t * (1 - t);
                act.ball.SetPos(xx, yy, zz); act.ball.SetHpr((float)(clock * 98), (float)(clock * 147), (float)(clock * 24));
                foreach (var (idx, p) in live)
                {
                    var target = hand(idx, idx == b ? cycle + 1 : cycle);
                    p.x += Mathx.Clamp(target.x - p.x, -dt * .77f, dt * .77f);
                    p.z += Mathx.Clamp(target.y - p.z, -dt * .77f, dt * .77f);
                    p.y = g.world.Ground(p.x, p.z);
                    float dx = xx - p.x, dz = zz - p.z;
                    if (Mathx.Hypot(dx, dz) > .38f) p.yaw += Mathx.AngleDiff(Mathx.Heading(dx, dz), p.yaw) * Mathf.Min(1f, dt * 13);
                    float hit = idx == a ? Mathf.Max(0, 1 - t * 3.7f) : idx == b ? Mathf.Max(0, (t - .66f) / .34f) : 0f;
                    p.view.Volley(p.x, p.y, p.z, p.yaw, (float)(clock * 5 + idx), hit);
                }
            }
        }
    }
}
