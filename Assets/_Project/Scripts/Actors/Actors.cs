using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    public readonly struct CarSpec
    {
        public readonly string name; public readonly float w, l, h, top, power;
        public CarSpec(string name, float w, float l, float h, float top, float power) { this.name = name; this.w = w; this.l = l; this.h = h; this.top = top; this.power = power; }
    }

    /// <summary>actors.py: original vehicle bodies, articulated characters and a rotorcraft made from indexed meshes.</summary>
    public static class Actors
    {
        public static readonly string[] PAINTS = { "ef785f", "60c4c8", "e6c288", "dca6b9", "bac9c4", "827ba9", "88aa85", "557592" };
        public static readonly Dictionary<string, CarSpec> SPECS = new Dictionary<string, CarSpec>
        {
            { "coupe", new CarSpec("Caldera GT", 2.12f, 4.68f, 1.35f, 44, 12.8f) },
            { "sedan", new CarSpec("Cielo LX", 1.98f, 4.6f, 1.50f, 36, 9.8f) },
            { "taxi", new CarSpec("Marisol Cab", 2.02f, 4.66f, 1.54f, 35, 9.1f) },
            { "van", new CarSpec("Palomar Van", 2.14f, 4.98f, 2.12f, 30, 7.8f) },
            { "cruiser", new CarSpec("County Interceptor", 2.11f, 4.95f, 1.51f, 44, 12.5f) },
            { "swat", new CarSpec("County Armored", 2.35f, 5.32f, 2.32f, 37, 11.2f) },
        };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        static readonly int[] Sides = { -1, 1 };

        public static (float hinge, float back, float front) DriverLayout(string kind)
        {
            var s = SPECS[kind];
            bool tall = kind == "van" || kind == "swat";
            float rear = -s.l * (tall ? .46f : .31f), front = s.l * (tall ? .28f : .21f);
            return (-s.w * .488f, rear + (front - rear) * .46f, front);
        }

        static readonly float[] ShellNx = { -.85f, -.96f, -.63f, 0, .63f, .96f, .85f, 0 };
        static readonly float[] ShellNy = { -.35f, .02f, .72f, 1, .72f, .02f, -.35f, -1 };

        public static void Shell(Batch m, (float z, float w, float bottom, float shoulder, float top)[] sections, Tint tint, Batch door = null, (float a, float b)? cut = null)
        {
            var secs = new List<(float z, float w, float bottom, float shoulder, float top)>(sections);
            if (cut.HasValue)
            {
                var sliced = new List<(float, float, float, float, float)>();
                float[] cuts = { cut.Value.a, cut.Value.b };
                for (int i = 0; i + 1 < secs.Count; i++)
                {
                    var a = secs[i]; var b = secs[i + 1];
                    sliced.Add(a);
                    foreach (float z in cuts)
                        if (a.z < z && z < b.z)
                        {
                            float t = (z - a.z) / (b.z - a.z);
                            sliced.Add((a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t, a.bottom + (b.bottom - a.bottom) * t, a.shoulder + (b.shoulder - a.shoulder) * t, a.top + (b.top - a.top) * t));
                        }
                }
                sliced.Add(secs[secs.Count - 1]);
                secs = sliced;
            }
            var rings = new List<Vector3[]>();
            foreach (var (z, w, bottom, shoulder, top) in secs)
                rings.Add(new[] { V(-w * .78f, bottom, z), V(-w, shoulder - .16f, z), V(-w * .94f, shoulder, z), V(-w * .70f, top, z),
                                  V(w * .70f, top, z), V(w * .94f, shoulder, z), V(w, shoulder - .16f, z), V(w * .78f, bottom, z) });
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                var a = rings[k]; var b = rings[k + 1];
                for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) % 8;
                    float midZ = (a[i].z + b[i].z) * .5f;
                    var panel = cut.HasValue && i <= 2 && cut.Value.a < midZ && midZ < cut.Value.b ? door : m;
                    panel.Quad(a[i], a[j], b[j], b[i], tint, PAINT, null, V(ShellNx[i], ShellNy[i], 0));
                }
            }
            foreach (var (ring, nz) in new[] { (rings[0], -1f), (rings[rings.Count - 1], 1f) })
            {
                float sum = 0; foreach (var p in ring) sum += p.y;
                var mid = V(0, sum / 8, ring[0].z);
                for (int i = 0; i < 8; i++) m.Quad(mid, ring[i], ring[(i + 1) % 8], mid, tint, PAINT, null, V(0, 0, nz));
            }
        }

        static readonly Dictionary<(string, string), (GameObject, GameObject)> carBodies = new Dictionary<(string, string), (GameObject, GameObject)>();

        public static (GameObject body, GameObject door) CarBody(string kind, string paint)
        {
            if (carBodies.TryGetValue((kind, paint), out var hit) && hit.Item1) return hit;
            var s = SPECS[kind]; float w = s.w, l = s.l, h = s.h;
            bool van = kind == "van" || kind == "swat";
            var m = new Batch();
            string tint = kind == "cruiser" ? "37455e" : kind == "swat" ? "596474" : kind == "taxi" ? "eeb85e" : paint;
            var door = new Batch(); var (hinge, back, frontEdge) = DriverLayout(kind);
            Shell(m, new[] { (-l * .5f, w * .45f, .37f, .70f, .82f), (-l * .36f, w * .51f, .31f, .85f, .98f),
                             (l * .15f, w * .51f, .31f, .84f, .95f), (l * .42f, w * .50f, .34f, .76f, .84f), (l * .5f, w * .45f, .40f, .66f, .72f) }, tint, door, (back, frontEdge));
            float rear = -l * (van ? .46f : .31f), front = l * (van ? .28f : .21f);
            float roofRear = rear + (van ? .04f : .37f), roofFront = front - (van ? .14f : .48f);
            float bottom = .88f, a = w * .445f, b = w * (van ? .43f : .355f);
            foreach (int side in Sides)
            {
                Vector3 p = V(side * a, bottom, rear), q = V(side * a, bottom, front), mid = V(side * a, bottom, back);
                var panel = side < 0 ? door : m;
                m.Tube(p, mid, .036f, .036f, "444952", RUBBER, 6, false);
                panel.Tube(mid, q, .036f, .036f, "444952", RUBBER, 6, false);
                foreach (float frac in new[] { 0f, .46f, 1f })
                {
                    float za = rear + (front - rear) * frac, zz = roofRear + (roofFront - roofRear) * frac;
                    m.Tube(V(side * a, bottom, za), V(side * b, h - .08f, zz), .043f, .043f, tint, METAL, 4);
                }
                if (kind == "cruiser")
                {
                    panel.Box(side * w * .493f, .68f, (back + front) * .5f, .045f, .28f, front - back - .08f, "eadfcb");
                    panel.Box(side * w * .51f, .70f, back + .29f, .022f, .18f, .24f, "e6b870", METAL);
                }
                if (van) m.Box(side * w * .448f, (bottom + h) / 2, rear * .59f, .07f, (h - bottom) * .9f, Math.Abs(rear) * .72f, tint);
                panel.Box(side * w * .508f, .78f, back + .22f, .045f, .045f, .27f, "d0c6bb", METAL);
                panel.Box(side * w * .524f, .98f, front - .15f, .20f, .15f, .23f, tint);
            }
            m.Box(0, h - .07f, (roofFront + roofRear) / 2, b * 2 + .05f, .14f, roofFront - roofRear, tint);
            foreach (int side in Sides)
            {
                m.Box(side * w * .31f, .68f, l * .49f, w * .25f, .14f, .085f, "a89c89", GLASS);
                m.Box(side * w * .31f, .69f, -l * .50f, w * .26f, .13f, .09f, "f76373", NEON);
                m.Box(side * w * .48f, .37f, 0, .09f, .13f, l * .60f, "3c4552", RUBBER);
            }
            foreach (int sg in Sides)
            {
                m.Box(0, .41f, sg * l * .493f, w * .87f, .13f, .15f, "a5a6aa", METAL);
                m.Box(0, .48f, sg * l * .514f, .38f, .14f, .025f, "eee1bd");
            }
            m.Box(0, .63f, l * .501f, w * .29f, .16f, .06f, "303748", RUBBER);
            if (kind == "coupe")
            {
                foreach (float dx in new[] { -.58f, .58f }) m.Box(dx, .94f, -l * .40f, .09f, .25f, .13f, "5e5c6d");
                m.Box(0, 1.09f, -l * .40f, w * .9f, .09f, .29f, tint);
                foreach (float x in new[] { -.21f, .21f })
                    foreach (var (za, ya, zb, yb) in new[] { (.15f, .958f, .42f, .848f), (.42f, .848f, .485f, .746f) })
                        m.Quad(V(x - .065f, ya, l * za), V(x + .065f, ya, l * za), V(x + .065f, yb, l * zb), V(x - .065f, yb, l * zb), "f4cf9c", PAINT, null, V(0, 1, .14f));
            }
            if (kind == "taxi") m.Box(0, h + .10f, 0, .68f, .23f, .37f, "ffe59a", NEON);
            if (kind == "cruiser" || kind == "swat")
            {
                m.Box(0, h + .06f, -.16f, 1.03f, .13f, .34f, "323b4c", METAL);
                m.Box(-.32f, h + .17f, -.16f, .43f, .14f, .29f, "ff506a", NEON);
                m.Box(.32f, h + .17f, -.16f, .43f, .14f, .29f, "62afff", NEON);
                if (kind == "swat") m.Box(0, .52f, l * .50f, w * .90f, .46f, .21f, "424c5a", METAL);
            }
            // Pressed panel seams, grille blades, individual optics and twin exhaust finishers.
            foreach (int side in Sides)
            {
                float sx = side * w * .506f;
                foreach (float zz in van ? new[] { -.56f, .46f } : new[] { -.82f, .24f })
                {
                    if (side < 0 && back < zz && zz < front) continue;
                    m.Box(sx, .64f, zz, .017f, .40f, .023f, "514f55", RUBBER);
                }
                if (side > 0) m.Box(side * w * .501f, .49f, -.1f, .032f, .045f, l * .59f, "b1aea8", METAL);
                else door.Box(side * w * .505f, .49f, (front + back) * .5f, .032f, .042f, front - back - .04f, "b1aea8", METAL);
                (side < 0 ? door : m).Box(side * w * .537f, .985f, front - .157f, .12f, .087f, .19f, "90a8ae", GLASS);
                for (int j = 0; j < 3; j++)
                {
                    m.Box(side * (w * .225f + j * .105f), .66f, l * .508f, .077f, .093f, .028f, "e4d4ac", GLASS);
                    m.Box(side * (w * .225f + j * .103f), .70f, -l * .513f, .071f, .094f, .028f, "fb7e7d", NEON);
                }
                m.Box(side * w * .42f, .64f, l * .497f, .081f, .091f, .09f, "ffab65", NEON);
                m.Tube(V(side * w * .32f, .32f, -l * .47f), V(side * w * .32f, .32f, -l * .525f), .089f, .082f, "a8acaf", METAL, 12);
                m.Tube(V(side * w * .32f, .32f, -l * .526f), V(side * w * .32f, .32f, -l * .529f), .059f, .059f, "34343a", RUBBER, 10);
                if (kind == "coupe" || kind == "cruiser")
                {
                    m.Box(side * w * .435f, 1.10f, -l * .40f, .065f, .175f, .33f, tint);
                    if (kind == "cruiser") m.Box(side * w * .28f, .94f, -l * .41f, .07f, .22f, .11f, "565968", METAL);
                }
                if (van) m.Tube(V(side * w * .395f, h + .10f, -l * .39f), V(side * w * .395f, h + .10f, l * .17f), .043f, .043f, "aeb1af", METAL, 6);
            }
            foreach (float yy in new[] { .57f, .61f, .65f, .69f }) m.Box(0, yy, l * .513f, w * .36f, .019f, .028f, "acb2ad", METAL);
            if (kind == "cruiser") m.Box(0, 1.05f, -l * .40f, w * .84f, .075f, .28f, tint);
            if (kind == "coupe")
                foreach (float xx in new[] { -.61f, .61f })
                    foreach (float zz in new[] { 1.05f, 1.16f, 1.27f })
                    {
                        float y = .95f - .11f * (zz - l * .15f) / (l * .27f) + .009f;
                        m.Quad(V(xx - .105f, y, zz), V(xx + .105f, y, zz), V(xx + .105f, y - .004f, zz + .044f), V(xx - .105f, y - .004f, zz + .044f), "424d55", RUBBER, null, V(0, 1, .12f));
                    }
            if (kind == "swat")
            {
                foreach (int side in Sides)
                    foreach (float off in new[] { -.26f, 0f, .26f }) m.Box(side * w * .45f, 1.39f + off, -.47f, .095f, .055f, 1.53f, "586777", METAL);
                m.Box(0, 1.26f, -l * .475f, .055f, .65f, .09f, "b5bdad", METAL);
            }
            float wheelR = kind == "swat" ? .40f : .355f;
            foreach (int side in Sides)
                foreach (float baseZ in new[] { -l * .305f, l * .30f })
                {
                    float xx = side * w * .507f;
                    Vector3 arch(double v, double r, float offset) => V(xx + side * offset, wheelR + Math.Sin(v) * r, baseZ + Math.Cos(v) * r);
                    for (int j = 0; j < 13; j++)
                    {
                        double arcStart = j * Math.PI / 13, arcEnd = (j + 1) * Math.PI / 13;
                        m.Quad(arch(arcStart, wheelR + .012, 0), arch(arcEnd, wheelR + .012, 0), arch(arcEnd, wheelR + .084, .020f), arch(arcStart, wheelR + .084, .020f), tint, PAINT, null, V(side, .12f, 0));
                        m.Tube(arch(arcStart, wheelR + .018, .018f), arch(arcEnd, wheelR + .018, .018f), .012f, .012f, "3c4048", RUBBER, 5, false);
                    }
                }
            float topBack = roofRear + (roofFront - roofRear) * .46f;
            foreach (var (za, zb) in new[] { (back, topBack), (front, roofFront) })
                door.Tube(V(-a, .90f, za), V(-b, h - .09f, zb), .026f, .025f, tint, METAL, 5);
            door.Tube(V(-b, h - .09f, topBack), V(-b, h - .09f, roofFront), .026f, .026f, tint, METAL, 5);
            door.Box(hinge + .09f, .65f, (back + front) * .5f, .11f, .39f, (front - back) * .88f, "49505a", RUBBER);
            door.Box(hinge + .15f, .72f, back + .44f, .12f, .062f, .37f, "89766d", PAINT);
            var result = (Geo.Template(m, s.name), Geo.Template(door, "driver door panel"));
            carBodies[(kind, paint)] = result;
            return result;
        }

        static readonly Dictionary<string, (GameObject, GameObject, GameObject)> glazings = new Dictionary<string, (GameObject, GameObject, GameObject)>();

        public static (GameObject glass, GameObject cabin, GameObject pane) Glazing(string kind)
        {
            if (glazings.TryGetValue(kind, out var hit) && hit.Item1) return hit;
            var s = SPECS[kind]; float w = s.w, l = s.l, h = s.h; bool van = kind == "van" || kind == "swat";
            float rear = -l * (van ? .46f : .31f), front = l * (van ? .28f : .21f);
            float roofRear = rear + (van ? .04f : .37f), roofFront = front - (van ? .14f : .48f);
            float a = w * .445f, b = w * (van ? .43f : .355f);
            var glass = new Batch(); var pane = new Batch(); var cabin = new Batch(); float bottom = .89f;
            foreach (int side in Sides)
                foreach (var (t, u) in new[] { (0f, .46f), (.46f, 1f) })
                {
                    var surface = side < 0 && t > .4f ? pane : glass;
                    surface.Quad(V(side * a, bottom, rear + (front - rear) * t), V(side * a, bottom, rear + (front - rear) * u),
                                 V(side * b, h - .09f, roofRear + (roofFront - roofRear) * u), V(side * b, h - .09f, roofRear + (roofFront - roofRear) * t),
                                 "6d93a4", GLASS, null, V(side, .22f, 0));
                }
            foreach (var (end, top, sign) in new[] { (front, roofFront, 1f), (rear, roofRear, -1f) })
                glass.Quad(V(-a, bottom, end), V(a, bottom, end), V(b, h - .09f, top), V(-b, h - .09f, top), "90aab4", GLASS, null, V(0, !van ? .48f : .16f, sign));
            // Front seats are visible through each pane, with head restraints and a two-tone dash.
            foreach (int side in Sides)
                foreach (float z in !van ? new[] { -.58f, .13f } : new[] { .025f })
                {
                    cabin.Box(side * w * .225f, bottom + .015f, z, .55f, .13f, .48f, "725951", RUBBER);
                    cabin.Box(side * w * .225f, bottom + (h - bottom) * .28f, z - .19f, .49f, (h - bottom) * .58f, .16f, "8b6658", RUBBER);
                    cabin.Box(side * w * .225f, bottom + (h - bottom) * .66f, z - .18f, .28f, (h - bottom) * .24f, .15f, "b38972", RUBBER);
                }
            cabin.Box(0, bottom + .07f, front - .16f, w * .78f, .14f, .36f, "414a55", RUBBER);
            cabin.Box(-w * .205f, bottom + .17f, front - .30f, .26f, .064f, .06f, "4a8581", GLASS);
            float cx = -w * .217f, cy = bottom + .145f, cz = front - .44f;
            for (int j = 0; j < 10; j++)
            {
                double a0 = Math.PI * 2 * j / 10, a1 = Math.PI * 2 * (j + 1) / 10;
                cabin.Tube(V(cx + .137 * Math.Cos(a0), cy + .11 * Math.Sin(a0), cz), V(cx + .137 * Math.Cos(a1), cy + .11 * Math.Sin(a1), cz), .018f, .018f, "574d4a", RUBBER, 5, false);
            }
            var result = (Geo.Template(glass, "laminated side and windscreen glass", Geo.Glass), Geo.Template(cabin, "seats dashboard and wheel"), Geo.Template(pane, "driver window", Geo.Glass));
            glazings[kind] = result;
            return result;
        }

        static readonly Dictionary<(string, int, bool, bool, Outfit), GameObject> busts = new Dictionary<(string, int, bool, bool, Outfit), GameObject>();

        public static GameObject DriverBust(string kind, int look, bool player = false, bool vest = false, Outfit? fit = null)
        {
            var outfit = fit ?? Outfits.DEFAULT;
            var key = (kind, look, player, vest, outfit);
            if (busts.TryGetValue(key, out var hit) && hit) return hit;
            var s = SPECS[kind];
            float x = -s.w * .218f, y = .89f, gap = s.h - y, z = .10f;
            var m = new Batch(); string skin = SKINS[look % SKINS.Length];
            string shirt = Outfits.Color(outfit.Shirt, ShirtColor(look, player ? "player" : "walker"));
            m.Tube(V(x, y - .055f, z), V(x, y + gap * .43f, z), .13f, .176f, shirt, PAINT, 8);
            if (vest)
            {
                m.Tube(V(x, y - .04f, z), V(x, y + gap * .37f, z), .144f, .183f, "495a53", RUBBER, 12);
                m.Box(x, y + gap * .20f, z - .145f, .206f, gap * .29f, .068f, "68705f", RUBBER);
            }
            m.Tube(V(x, y + gap * .40f, z), V(x, y + gap * .76f, z + .012f), .078f, .096f, skin, SKIN, 9);
            m.Tube(V(x, y + gap * .71f, z), V(x, y + gap * .84f, z - .015f), .102f, .077f, "4d4040", PAINT, 9);
            foreach (int side in Sides)
            {
                m.Tube(V(x + side * .13f, y + gap * .36f, z), V(x + side * .12f, y + gap * .16f, z + .18f), .055f, .042f, shirt, PAINT, 6);
                m.Tube(V(x + side * .12f, y + gap * .16f, z + .18f), V(x + side * .10f, y + gap * .32f, z + .34f), .034f, .030f, skin, SKIN, 6);
            }
            var node = Geo.Template(m, "seated driver");
            if (outfit.Hat != "" || outfit.Glasses != "")
            {
                var n = Outfits.Accessories(outfit.Hat, outfit.Glasses).CopyTo(node); float scale = .59f;
                n.SetScale(scale); n.SetPos(x, y + gap * .69f - 1.71f * scale, z + .012f);
            }
            return busts[key] = node;
        }

        static readonly Dictionary<(float, bool), GameObject> tyres = new Dictionary<(float, bool), GameObject>();

        public static GameObject Tyre(float radius, bool sport)
        {
            if (tyres.TryGetValue((radius, sport), out var hit) && hit) return hit;
            var m = new Batch(); const int segments = 24;
            var profile = new[] { (-.147f, .78f), (-.142f, .91f), (-.106f, .985f), (-.078f, 1f), (.078f, 1f), (.106f, .985f), (.142f, .91f), (.147f, .78f) };
            for (int i = 0; i + 1 < profile.Length; i++)
            {
                var (x, r) = profile[i]; var (xx, rr) = profile[i + 1];
                m.Tube(V(x, 0, 0), V(xx, 0, 0), r * radius, rr * radius, r > .97f ? "343541" : "292c36", RUBBER, segments, false);
            }
            for (int i = 0; i < segments; i++)
            {
                double a = i * Math.PI * 2 / segments;
                double y = Math.Cos(a) * radius, z = Math.Sin(a) * radius;
                m.Tube(V(-.075, y, z), V(.07, y - .008 * Math.Sin(a), z + .008 * Math.Cos(a)), .005f, .005f, "41434b", RUBBER, 3, false);
            }
            foreach (int side in Sides)
            {
                Vector3 point(double x, double r, double ang) => V(side * x, Math.Cos(ang) * radius * r, Math.Sin(ang) * radius * r);
                for (int i = 0; i < segments; i++)
                {
                    double a = i * Math.PI * 2 / segments, b = (i + 1) * Math.PI * 2 / segments;
                    foreach (var (inner, outer, shade, mat) in new[] { (.64, .80, "34343b", RUBBER), (.58, .66, "cdc7ba", METAL) })
                        m.Quad(point(.148, inner, a), point(.148, outer, a), point(.148, outer, b), point(.148, inner, b), shade, mat, null, V(side, 0, 0));
                }
                m.Tube(V(side * .139f, 0, 0), V(side * .144f, 0, 0), radius * .58f, radius * .58f, "505661", METAL, 22);
                int count = sport ? 7 : 5;
                for (int i = 0; i < count; i++)
                {
                    double a = i * Math.PI * 2 / count;
                    foreach (double delta in sport ? new[] { -.12, .12 } : new[] { 0.0 })
                        m.Quad(point(.166, .18, a - .15), point(.164, .60, a + delta - .054), point(.164, .60, a + delta + .054), point(.166, .18, a + .15), "d5cbbd", METAL, null, V(side, 0, 0));
                    var bolt = point(.174, .19, a);
                    m.Tube(bolt, V(side * .18f, bolt.y, bolt.z), .013f, .011f, "e4d4bf", METAL, 5);
                }
                m.Tube(V(side * .164f, 0, 0), V(side * .173f, 0, 0), radius * .21f, radius * .18f, "9298a0", METAL, 12);
            }
            return tyres[(radius, sport)] = Geo.Template(m, sport ? "forged split-spoke wheel" : "cast road wheel");
        }

        public static readonly string[] SKINS = { "c98869", "8e604d", "edbb93", "a4725d", "d6a17f", "624438", "79503d", "a47551", "e1af86" };
        public static readonly string[] SHIRTS = { "f4a18a", "91c8bc", "e5bd65", "9b8aba", "8ca8c2", "ce918f" };

        public static string ShirtColor(int look, string role)
        {
            if (role == "house_rival") return look == 4 ? "628099" : look == 12 ? "b87558" : look == 19 ? "81a292" : look == PeopleDetail.MASKED ? "25262c" : "628099";
            if (role == "sunbather" || role == "volley") return new[] { "e8b767", "63b4b6", "c88680", "84a58d", "b19acc", "e78d63" }[look % 6];
            switch (role)
            {
                case "player": return "ef897b";
                case "guard": return "3f536e";
                case "officer": return "344b65";
                case "vendor": return "e38d62";
                case "cashier": return "438678";
                case "dealer": return "48525a";
                case "sunbather": return "ddba85";
                case "volley": return "8cb6bf";
                default: return SHIRTS[look % 6];
            }
        }

        static readonly Dictionary<(int, string, Outfit), (GameObject, GameObject, GameObject, GameObject)> people = new Dictionary<(int, string, Outfit), (GameObject, GameObject, GameObject, GameObject)>();

        public static (GameObject torso, GameObject arm, GameObject leg, GameObject shin) PersonParts(int look, string role, Outfit outfit)
        {
            if (people.TryGetValue((look, role, outfit), out var hit) && hit.Item1) return hit;
            string hat = outfit.Hat, glasses = outfit.Glasses, shirt = outfit.Shirt, bottom = outfit.Bottom, shoes = outfit.Shoes;
            string skin = SKINS[look % SKINS.Length];
            string top = Outfits.Color(shirt, ShirtColor(look, role));
            bool beach = role == "sunbather" || role == "volley";
            string pants = beach ? new[] { "558a88", "c47d6b", "698ca5", "879c66" }[look % 4] : (role != "guard" ? "405363" : "414852");
            if (role == "house_rival" && look == PeopleDetail.MASKED) pants = "2b2d33";
            pants = Outfits.Color(bottom, pants);
            var torso = new Batch();
            if (role == "cashier" || role == "dealer") PeopleDetail.Merchant(torso, role, skin);
            else if (role == "house_rival") PeopleDetail.CrewMember(torso, look, skin, top);
            else if (beach) PeopleDetail.BeachBody(torso, look, role, skin, top);
            else
            {
                torso.Tube(V(0, .78f, 0), V(0, 1.38f, 0), .215f, .285f, top, PAINT, 8);
                if (shirt == "") torso.Box(0, 1.18f, .15f, .21f, .43f, .078f, role == "player" ? "f2d6b6" : top);
                if (role == "player" && shirt == "")
                {
                    foreach (int sg in Sides) torso.Box(sg * .14f, 1.29f, .19f, .075f, .29f, .04f, "f4b396");
                    foreach (float off in new[] { -.12f, 0f, .12f }) torso.Box(off, 1.17f, -.215f, .063f, .17f, .033f, "efbc95");
                }
                if (role == "player" && shirt == "")
                {
                    foreach (int side in Sides)
                        torso.Quad(V(side * .03f, 1.37f, .19f), V(side * .18f, 1.39f, .16f), V(side * .14f, 1.18f, .21f), V(side * .03f, 1.37f, .19f), "ffd1ac", PAINT, null, V(0, .15f, 1));
                    torso.Box(0, .87f, .015f, .429f, .075f, .34f, "dd9c7c");
                }
                Outfits.TopDetail(torso, shirt);
                torso.Tube(V(0, 1.36f, 0), V(0, 1.49f, 0), .105f, .11f, skin, SKIN, 7);
                torso.Tube(V(0, 1.46f, 0), V(0, 1.73f, .012f), .128f, .163f, skin, SKIN, 8);
                torso.Tube(V(0, 1.68f, 0), V(0, 1.79f, -.018f), .172f, .139f, "4a3c45", PAINT, 9);
                torso.Box(0, 1.72f, -.066f, .28f, .12f, .19f, "403744");
                PeopleDetail.Oval(torso, 0, 1.587f, .150f, .027f, .044f, .035f, skin, SKIN, 10);
                foreach (int sg in Sides)
                {
                    PeopleDetail.Oval(torso, sg * .144f, 1.595f, -.003f, .025f, .039f, .022f, skin, SKIN, 8);
                    PeopleDetail.Oval(torso, sg * .065f, 1.640f, .144f, .033f, .014f, .010f, "ddc9b4", PAINT, 8);
                    PeopleDetail.Oval(torso, sg * .063f, 1.64f, .155f, .012f, .012f, .005f, "3c3639", PAINT, 8);
                    torso.Tube(V(sg * .034f, 1.664f, .158f), V(sg * .094f, 1.659f, .133f), .007f, .009f, "493c40", PAINT, 6);
                }
            }
            if (role == "officer")
            {
                torso.Tube(V(0, 1.74f, 0), V(0, 1.83f, 0), .175f, .15f, "334657", PAINT, 10);
                torso.Box(0, 1.76f, .116f, .32f, .035f, .19f, "34495b");
                torso.Box(.11f, 1.29f, .194f, .055f, .073f, .016f, "e4bd6d", METAL);
                torso.Box(0, .86f, .025f, .45f, .065f, .37f, "2c3542");
            }
            if ((role == "walker" || role == "unhoused" || role == "outfitter") && (look / SKINS.Length) % 3 == 1)
                for (int j = 0; j < 9; j++)
                {
                    double a = j * Math.PI * 2 / 9;
                    PeopleDetail.Oval(torso, (float)(.115 * Math.Cos(a)), (float)(1.753 + .013 * Math.Sin(a * 3)), (float)(.115 * Math.Sin(a)), .064f, .06f, .064f, "393039", PAINT);
                }
            if (role == "walker" && look / 9 == 2)
                for (int j = 0; j < 15; j++)
                {
                    double a = j * Math.PI * 2 / 15;
                    PeopleDetail.Oval(torso, (float)(.131 * Math.Cos(a)), (float)(1.735 + .011 * Math.Cos(a * 3)), (float)(.126 * Math.Sin(a)), .037f, .047f, .038f, "343037", PAINT, 9);
                }
            if (role == "walker" && look / 9 == 3)
            {
                PeopleDetail.Oval(torso, 0, 1.755f, -.145f, .09f, .071f, .082f, "3b3437", PAINT, 12);
                torso.Tube(V(0, 1.72f, -.128f), V(0, 1.75f, -.157f), .068f, .061f, "806052", PAINT, 10);
            }
            if (role == "unhoused")
            {
                torso.Tube(V(0, 1.72f, -.015f), V(0, 1.85f, -.022f), .166f, .098f, "63706b", PAINT, 10);
                torso.Box(-.089f, 1.07f, .201f, .09f, .083f, .032f, "957c63");
            }
            if (role == "vendor")
            {
                torso.Box(0, 1.08f, .184f, .33f, .44f, .06f, "f4dca3");
                torso.Tube(V(0, 1.73f, 0), V(0, 1.85f, 0), .16f, .115f, "fff1ca", PAINT, 8);
                torso.Box(0, 1.77f, .10f, .29f, .027f, .16f, "cb6e5e");
            }
            var arm = new Batch();
            arm.Tube(V(0, 0, 0), V(0, -.22f, .018f), .100f, .082f, beach ? skin : top, beach ? SKIN : PAINT, 9);
            arm.Tube(V(0, -.21f, .018f), V(0, -.43f, .045f), .075f, .064f, skin, SKIN, 7);
            arm.Box(0, -.47f, .05f, .115f, .13f, .13f, skin, SKIN);
            if (role == "player" && shirt == "")
            {
                arm.Tube(V(0, -.17f, .015f), V(0, -.215f, .018f), .101f, .096f, "f4c1a0", PAINT, 7);
                arm.Tube(V(0, -.38f, .04f), V(0, -.413f, .044f), .07f, .07f, "54636b", METAL, 7);
            }
            var leg = new Batch(); leg.Tube(V(0, 0, 0), V(0, -.41f, .012f), .13f, .094f, pants, PAINT, 7);
            var shin = new Batch(); shin.Tube(V(0, 0, 0), V(0, -.32f, 0), .098f, .071f, bottom == "shorts" ? skin : pants, bottom == "shorts" ? SKIN : PAINT, 7);
            Outfits.Footwear(shin, shoes);
            if (bottom == "shorts") leg.Tube(V(0, -.26f, 0), V(0, -.38f, .01f), .133f, .11f, pants, PAINT, 8);
            if (beach)
            {
                leg.Tube(V(0, -.28f, .008f), V(0, -.39f, .012f), .107f, .102f, "d8be98", PAINT, 8);
                shin = new Batch(); shin.Tube(V(0, 0, 0), V(0, -.32f, 0), .087f, .063f, skin, SKIN, 9); PeopleDetail.Oval(shin, 0, -.34f, .061f, .079f, .053f, .144f, skin, SKIN);
            }
            var result = (Geo.Template(torso, "jacket"), Geo.Template(arm, "arm"), Geo.Template(leg, "thigh"), Geo.Template(shin, "lower leg"));
            people[(look, role, outfit)] = result;
            return result;
        }

        /// <summary>Local muzzle positions are shared by the visible model, its flash socket and the hit test.</summary>
        public static readonly Vector3[] MUZZLE = { V(0, 0, 0), V(0, .065f, .242f), V(0, .080f, .609f), V(0, .103f, .710f), V(0, .080f, .71f) };

        static readonly Dictionary<int, (GameObject, GameObject)> handItems = new Dictionary<int, (GameObject, GameObject)>();

        public static (GameObject body, GameObject moving) HandItem(int slot)
        {
            if (handItems.TryGetValue(slot, out var hit) && hit.Item1) return hit;
            var body = new Batch(); var moving = new Batch();
            const string dark = "343c4a", steel = "606b78", warm = "996e57";
            if (slot == 1)
            {
                body.Box(0, -.038f, .008f, .075f, .135f, .096f, "524751", RUBBER);
                for (int k = 0; k < 3; k++) body.Box(0, -.089f + k * .036f, .009f, .079f, .011f, .098f, "77645e", RUBBER);
                body.Box(0, .011f, .096f, .086f, .062f, .202f, dark, METAL);
                body.Tube(V(0, -.006f, .139f), V(0, -.076f, .112f), .010f, .010f, steel, METAL, 5);
                body.Tube(V(0, -.076f, .112f), V(0, -.073f, .044f), .010f, .010f, steel, METAL, 5);
                moving.Box(0, .063f, .085f, .089f, .067f, .277f, "657383", METAL);
                moving.Box(0, .099f, .187f, .018f, .014f, .023f, "e8ce9e", PAINT);
                moving.Box(0, .102f, -.035f, .056f, .015f, .025f, dark);
                for (int k = 0; k < 5; k++) moving.Box(0, .063f, -.024f + k * .014f, .092f, .039f, .005f, "39434f", METAL);
                body.Tube(V(0, .065f, .154f), MUZZLE[1], .030f, .026f, "3f4956", METAL, 12);
            }
            else if (slot == 2)
            {
                body.Box(0, .049f, .097f, .105f, .12f, .27f, dark, METAL);
                body.Box(0, .066f, -.131f, .075f, .074f, .226f, steel, METAL);
                body.Box(0, .025f, -.259f, .108f, .136f, .12f, warm, RUBBER);
                body.Box(0, -.054f, .014f, .067f, .141f, .077f, "55494a", RUBBER);
                body.Box(0, -.057f, .167f, .074f, .163f, .107f, "555d67", METAL);
                body.Box(0, -.142f, .191f, .079f, .045f, .105f, "444a55", METAL);
                body.Box(0, .069f, .309f, .100f, .089f, .217f, warm, PAINT);
                for (int j = 0; j < 5; j++) body.Box(0, .072f, .242f + j * .034f, .104f, .077f, .007f, "5b524f", RUBBER);
                body.Tube(V(0, .080f, .402f), V(0, .080f, .566f), .028f, .026f, steel, METAL, 9);
                body.Tube(V(0, .080f, .552f), MUZZLE[2], .037f, .033f, dark, METAL, 10);
                body.Box(0, .136f, .116f, .065f, .05f, .068f, "6b767a", METAL);
                moving.Box(.059f, .073f, .10f, .023f, .031f, .079f, "ad9d88", METAL);
            }
            else if (slot == 4)
            {
                body.Box(0, .047f, .11f, .105f, .104f, .29f, "465057", METAL);
                body.Tube(V(0, .080f, .235f), MUZZLE[4], .031f, .027f, steel, METAL, 12);
                body.Tube(V(0, .015f, .222f), V(0, .015f, .555f), .027f, .025f, dark, METAL, 10);
                body.Tube(V(0, .038f, -.035f), V(0, -.032f, -.285f), .044f, .066f, "956d4f", PAINT, 10);
                body.Box(0, -.041f, -.272f, .103f, .125f, .076f, warm);
                moving.Box(0, .017f, .346f, .097f, .079f, .185f, "986e48", PAINT);
                for (int k = 0; k < 6; k++) moving.Box(0, .019f, .273f + k * .026f, .101f, .080f, .008f, "674c3b", RUBBER);
                body.Box(0, .115f, .668f, .018f, .019f, .019f, "d58c52", PAINT);
            }
            else
            {
                body.Tube(V(0, .103f, -.225f), V(0, .103f, .64f), .109f, .124f, "698474", PAINT, 14);
                foreach (float z in new[] { -.218f, -.13f, .37f, .60f })
                    body.Tube(V(0, .103f, z), V(0, .103f, z + .044f), .13f, .135f, "465761", METAL, 12);
                body.Tube(V(0, .103f, .64f), MUZZLE[3], .145f, .148f, "b4a68c", METAL, 14);
                body.Box(0, -.036f, .065f, .073f, .17f, .091f, dark, RUBBER);
                body.Box(-.094f, .198f, .206f, .048f, .081f, .11f, "606970", METAL);
            }
            var mz = MUZZLE[slot];
            float radius = new[] { 0f, .019f, .022f, .111f, .022f }[slot];
            body.Tube(V(mz.x, mz.y, mz.z + .0004f), V(mz.x, mz.y, mz.z + .002f), radius, radius, "202534", RUBBER, 10);
            var result = (Geo.Template(body, "held weapon"), moving.Empty ? null : Geo.Template(moving, "animated weapon detail"));
            handItems[slot] = result;
            return result;
        }

        static readonly Dictionary<int, GameObject> muzzles = new Dictionary<int, GameObject>();

        public static GameObject MuzzleModel(int slot)
        {
            if (muzzles.TryGetValue(slot, out var hit) && hit) return hit;
            var m = new Batch(); float wide = new[] { 0f, .061f, .076f, .091f, .099f }[slot], len = new[] { 0f, .205f, .285f, .24f, .33f }[slot];
            for (int j = 0; j < 7; j++)
            {
                double a = j * Math.PI * 2 / 7, b = (j + 1) * Math.PI * 2 / 7;
                var u = V(Math.Cos(a) * wide, Math.Sin(a) * wide, .07);
                var v = V(Math.Cos(b) * wide, Math.Sin(b) * wide, .07);
                var tip = V(Math.Cos(a + .4) * wide * .43, Math.Sin(a + .4) * wide * .43, len * (.68 + .32 * (j % 2)));
                m.Quad(Vector3.zero, u, v, Vector3.zero, "fff5bf", NEON);
                m.Quad(u, v, tip, tip, j % 2 != 0 ? "ffbd68" : "ffe792", NEON);
            }
            return muzzles[slot] = Geo.Template(m, "muzzle flash");
        }

        static readonly Dictionary<(int, string, string), (GameObject, GameObject, GameObject)> posed = new Dictionary<(int, string, string), (GameObject, GameObject, GameObject)>();

        public static (GameObject upper, GameObject lower, GameObject hand) PosedParts(int look, string role, string shirt = "")
        {
            if (posed.TryGetValue((look, role, shirt), out var hit) && hit.Item1) return hit;
            var upper = new Batch(); var lower = new Batch(); var hand = new Batch();
            string skin = SKINS[look % SKINS.Length];
            upper.Tube(V(0, 0, 0), V(0, 0, 1), .095f, .076f, Outfits.Color(shirt, ShirtColor(look, role)), PAINT, 8);
            lower.Tube(V(0, 0, 0), V(0, 0, 1), .074f, .046f, skin, SKIN, 8);
            hand.Box(0, 0, .025f, .096f, .092f, .123f, skin, SKIN);
            var result = (Geo.Template(upper, "upper sleeve"), Geo.Template(lower, "forearm"), Geo.Template(hand, "palm"));
            posed[(look, role, shirt)] = result;
            return result;
        }

        public static Vector3 BlendPoint(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

        static GameObject knife;

        public static GameObject MissionKnife()
        {
            if (knife) return knife;
            var m = new Batch();
            m.Tube(V(0, 0, -.091f), V(0, 0, .056f), .023f, .022f, "694c3e", PAINT, 8);
            m.Box(0, 0, .065f, .114f, .036f, .027f, "a7b3b0", METAL);
            foreach (float z in new[] { -.058f, .016f }) m.Tube(V(0, -.021f, z), V(0, .021f, z), .010f, .010f, "c5b794", METAL, 8);
            Vector3 heel = V(-.022f, 0, .079f), spine = V(.030f, 0, .079f), back = V(.024f, 0, .218f), tip = V(-.013f, 0, .329f);
            var edge = V(-.032f, 0, .193f);
            foreach (int side in Sides)
            {
                var ridge = V(.004f, side * .012f, .181f);
                m.Quad(heel, spine, back, ridge, "a3b6b9", METAL);
                m.Quad(ridge, back, tip, edge, "d1d9d3", METAL);
                m.Quad(heel, ridge, edge, heel, "e7e6d9", METAL);
            }
            return knife = Geo.Template(m, "Fuentes belt knife");
        }

        static readonly Dictionary<string, GameObject> smallParts = new Dictionary<string, GameObject>();

        /// <summary>Per-instance batches in the original that never vary (lips, finger fans, lamps); shared here.</summary>
        public static GameObject Shared(string key, Func<Batch> build, Material mat = null)
        {
            if (smallParts.TryGetValue(key, out var hit) && hit) return hit;
            var b = build();
            return smallParts[key] = Geo.Template(b, key.Split('#')[0], mat);
        }

        public static (GameObject node, GameObject rotor, GameObject tail) Helicopter(Transform root)
        {
            var node = Geo.Node("county helicopter", root); var m = new Batch();
            Shell(m, new[] { (-2.2f, .42f, .3f, .8f, 1.05f), (-1.05f, .97f, 0f, 1.18f, 1.72f), (.94f, 1.0f, .04f, 1.20f, 1.6f), (2.20f, .42f, .40f, .88f, 1.1f) }, "4f6172");
            m.Box(0, 1.06f, 1.33f, 1.40f, .57f, .55f, "8aa3b0", GLASS);
            m.Tube(V(0, .77f, -1.15f), V(0, 1.13f, -6.0f), .39f, .13f, "657584", METAL, 8);
            m.Box(0, 1.54f, -5.82f, .12f, 1.34f, .51f, "738592");
            foreach (float x in new[] { -.82f, .82f })
            {
                m.Tube(V(x, -.45f, -1.6f), V(x, -.45f, 1.52f), .085f, .085f, "a1a6a5", METAL, 6);
                foreach (float z in new[] { -.85f, .91f }) m.Tube(V(x, -.43f, z), V(x * .68f, .22f, z), .055f, .055f, "7e9095", METAL, 6);
            }
            m.Tube(V(0, 1.54f, 0), V(0, 2.02f, 0), .10f, .09f, "a4aaac", METAL);
            Geo.Spawn(m, "airframe", node.transform);
            var b = new Batch();
            b.Box(0, 0, 0, 9.4f, .055f, .22f, "37414f"); b.Box(0, 0, 0, .22f, .055f, 9.4f, "37414f");
            var rotor = Geo.Spawn(b, "rotor", node.transform); rotor.SetY(2.03f);
            b = new Batch(); b.Box(0, 0, 0, .055f, 1.55f, .12f, "e18e83"); b.Box(0, 0, 0, .055f, .12f, 1.55f, "e18e83");
            var tail = Geo.Spawn(b, "tail rotor", node.transform); tail.SetPos(.17f, 1.52f, -5.84f);
            return (node, rotor, tail);
        }
    }

    /// <summary>actors.CarView: the drawn car, its hinged driver door, glazing, seated driver and lamps.</summary>
    public sealed class CarView
    {
        public readonly GameObject node, body, door, cabin, glass, lamps, brakes, flash;
        public GameObject driver;
        public readonly List<GameObject> wheels = new List<GameObject>();
        public float doorOpen;
        public Outfit seatedOutfit = Outfits.DEFAULT;
        public bool seatedVest, playerSeated;
        public readonly int driverLook;

        public CarView(Transform root, string kind, string tint)
        {
            node = Geo.Node(kind, root);
            var (shellNode, doorMesh) = Actors.CarBody(kind, tint);
            body = shellNode.CopyTo(node);
            var (hinge, _, front) = Actors.DriverLayout(kind);
            door = Geo.Node("door hinge", body); door.SetPos(hinge, 0, front);
            var panel = doorMesh.CopyTo(door); panel.SetPos(-hinge, 0, -front);
            doorOpen = 0;
            var (panes, interior, pane) = Actors.Glazing(kind);
            cabin = interior.CopyTo(body);
            seatedOutfit = Outfits.DEFAULT; seatedVest = playerSeated = false;
            var c = Mathx.Hex(tint); driverLook = ((c.r << 16) | (c.g << 8) | c.b) % 30;
            driver = Actors.DriverBust(kind, driverLook).CopyTo(cabin);
            glass = panes.CopyTo(body);
            var doorGlass = pane.CopyTo(door); doorGlass.SetPos(-hinge, 0, -front);
            var s = Actors.SPECS[kind];
            float radius = kind == "swat" ? .40f : .355f;
            foreach (float z in new[] { -s.l * .305f, s.l * .30f })
                foreach (int side in new[] { -1, 1 })
                {
                    var wheel = Actors.Tyre(radius, kind == "coupe" || kind == "cruiser").CopyTo(node);
                    wheel.SetPos(side * s.w * .46f, radius, z);
                    wheels.Add(wheel);
                }
            lamps = Actors.Shared("headlamps#" + kind, () =>
            {
                var b = new Batch();
                foreach (int side in new[] { -1, 1 }) b.Box(side * s.w * .31f, .68f, s.l * .496f, s.w * .22f, .11f, .08f, "ffe0ab", Mat.NEON);
                return b;
            }).CopyTo(body);
            brakes = Actors.Shared("brake light strips#" + kind, () =>
            {
                var b = new Batch();
                foreach (int side in new[] { -1, 1 }) b.Box(side * s.w * .32f, .72f, -s.l * .519f, s.w * .23f, .056f, .031f, "ff4e56", Mat.NEON);
                return b;
            }).CopyTo(body);
            brakes.Hide();
            if (kind == "cruiser" || kind == "swat")
            {
                flash = Actors.Shared("lightbar pulse", () => { var b = new Batch(); b.Box(0, 0, 0, .50f, .21f, .34f, "ff83b0", Mat.NEON); return b; }).CopyTo(node);
                flash.SetY(s.h + .17f);
            }
            // carFinish is inherited by every part except the cabin and its seated driver.
            node.SetInput("_CarFinish", 1f);
            cabin.SetInput("_CarFinish", 0f);
        }

        public float wear;

        /// <summary>body.set_shader_input('wear', w): Panda passes it on to parts added later (a re-seated driver).</summary>
        public void SetWear(float w) { wear = w; body.SetInput("_Wear", w); }

        public void OpenDoor(float fraction)
        {
            doorOpen = Mathf.Max(0f, Mathf.Min(1f, fraction)); door.SetH(-66 * doorOpen);
        }

        public void Update(Vehicle car, float t)
        {
            node.SetPos(car.x, car.y, car.z); node.SetH(-car.yaw);
            body.SetR(car.lean); body.SetP(car.pitch);
            if (car.lights && !car.dead) lamps.Show(); else lamps.Hide();
            for (int i = 0; i < wheels.Count; i++)
            {
                wheels[i].SetH(i > 1 ? -car.steer * 19 : 0); wheels[i].SetP(car.spin);
            }
            bool playerDriving = car.role == "player";
            bool wearing = playerDriving && car.game.vestOn;
            var outfit = playerDriving ? car.game.wardrobe.equipped : Outfits.DEFAULT;
            if (car.occupied && (playerDriving != playerSeated || wearing != seatedVest || outfit != seatedOutfit))
            {
                seatedOutfit = outfit;
                driver.Remove(); playerSeated = playerDriving; seatedVest = wearing;
                driver = Actors.DriverBust(car.kind, playerSeated ? 0 : driverLook, playerSeated, wearing, outfit).CopyTo(cabin);
                driver.SetLayerRecursive(cabin.layer);
                if (wear != 0) driver.SetInput("_Wear", wear);
                if (car.dead) driver.SetColorScale(.39f, .35f, .39f, 1);
            }
            if (car.occupied && !car.dead) driver.Show(); else driver.Hide();
            if (car.braking && !car.dead) brakes.Show(); else brakes.Hide();
            if (flash)
            {
                if (car.role == "police" || car.role == "block") { flash.Show(); flash.SetX(((int)(t * 7)) % 2 != 0 ? .32f : -.32f); }
                else flash.Hide();
            }
            if (car.dead) node.SetColorScale(.39f, .35f, .39f, 1);
        }
    }

    /// <summary>actors.HumanView: an articulated person with posable limbs, held weapons and a talking mouth.</summary>
    public sealed class HumanView
    {
        public Outfit outfit;
        public GameObject cig, knife, node, rig, gun, action, muzzle, flash, vest, mouth;
        public readonly List<GameObject> arms = new List<GameObject>(), legs = new List<GameObject>(), knees = new List<GameObject>(), fingers = new List<GameObject>();
        public readonly Transform root;
        public readonly int look;
        public readonly string role;
        public int slot = -1;
        public (GameObject upper, GameObject lower, GameObject palm)[] articulated;
        public float flashLife;

        public HumanView(Transform root, int look, string role) : this(root, look, role, Outfits.DEFAULT) { }

        public HumanView(Transform root, int look, string role, Outfit outfit)
        {
            this.outfit = outfit;
            node = Geo.Node(role, root); rig = Geo.Node("skeleton", node);
            var (torso, arm, leg, shin) = Actors.PersonParts(look, role, outfit); torso.CopyTo(rig);
            if (outfit.Hat != "" || outfit.Glasses != "") Outfits.Accessories(outfit.Hat, outfit.Glasses).CopyTo(rig);
            foreach (int s in new[] { -1, 1 })
            {
                var a = arm.CopyTo(rig); a.SetPos(s * .267f, 1.34f, 0); arms.Add(a);
                a = leg.CopyTo(rig); a.SetPos(s * .13f, .83f, 0); legs.Add(a);
                var k = shin.CopyTo(a); k.SetPos(0, -.4f, .012f); knees.Add(k);
            }
            this.root = root; this.look = look; this.role = role;
            if (role == "cashier" || role == "dealer" || role == "player" || role == "walker" || role == "vendor" || role == "unhoused" || role == "officer" || role == "guard")
            {
                mouth = Actors.Shared("animated mouth", () => { var lips = new Batch(); PeopleDetail.Oval(lips, 0, 0, 0, .044f, .008f, .006f, "613e3b", Mat.SKIN); return lips; }).CopyTo(rig);
                mouth.SetPos(0, 1.52f, role == "cashier" || role == "dealer" ? .143f : .153f);
            }
            if (role == "cashier" || role == "vendor")
                foreach (int side in new[] { -1, 1 })
                {
                    string skin = Actors.SKINS[look % Actors.SKINS.Length];
                    var n = Actors.Shared($"open hand#{skin}{side}", () =>
                    {
                        var f = new Batch();
                        float[] hs = { .072f, .09f, .098f, .084f };
                        for (int j = 0; j < 4; j++)
                        {
                            float xx = (j - 1.5f) * .026f;
                            f.Tube(new Vector3(xx, .028f, 0), new Vector3(xx * 1.56f, hs[j] + .038f, .007f), .013f, .010f, skin, Mat.SKIN, 7);
                        }
                        f.Tube(new Vector3(side * .044f, 0, 0), new Vector3(side * .086f, .052f, .018f), .017f, .012f, skin, Mat.SKIN, 7);
                        return f;
                    }).CopyTo(rig);
                    n.Hide(); fingers.Add(n);
                }
        }

        public void SetVest(bool worn)
        {
            if (worn && vest == null) vest = PeopleDetail.VestMesh().CopyTo(rig);
            if (vest) { if (worn) vest.Show(); else vest.Hide(); }
        }

        public void SpeakPose(float level) { if (mouth) mouth.SetScale(1f, 1f + 2.5f * level, 1f); }

        public void Pose(float x, float y, float z, float yaw, float phase, float moving, float aim = 0, float fall = 0, int slot = 0, bool jump = false,
                         float kick = 0, Vector3? aimpoint = null, float hands = 0, float boarding = 0, float seat = 0, float stagger = 0, float punch = 0,
                         bool boxing = false, bool cigarette = false, float draw = 0, float cant = 0, bool cover = false, bool knife = false, float slash = 0,
                         Vector3? wrist = null, Vector3? leftWrist = null)
        {
            node.SetPos(x, y + .03f + .033f * Mathf.Abs(Mathf.Sin(phase)) * moving, z); node.SetH(-yaw);
            rig.SetH(-punch * 18); rig.SetP(-82 * fall - 11 * seat + 12 * stagger - 7 * Mathf.Abs(punch)); rig.SetY(.18f * fall - .16f * seat);
            rig.SetR(0);
            float swing = Mathf.Sin(phase) * Mathf.Min(1, moving);
            for (int j = 0; j < 2; j++)
            {
                GameObject a = arms[j], l = legs[j], k = knees[j];
                int s = j != 0 ? 1 : -1;
                l.SetP(s * swing * 34 + (jump ? -16 : 0) + s * 20 * fall - 53 * seat);
                k.SetP(-Mathf.Max(0, s * swing) * 28 - (jump ? 24 : 0) - fall * 24 + 74 * seat);
                a.SetP(-s * swing * 30 - aim * (j != 0 ? 74 : (slot > 1 ? 60 : 16)) - kick * 22 - fall * (46 + j * 23));
                a.SetR(s * (5 + fall * 34));
            }
            if (slot != this.slot)
            {
                if (gun) gun.Remove();
                gun = action = muzzle = flash = null; this.slot = slot; flashLife = 0;
                if (slot != 0)
                {
                    var (bodyT, actionT) = Actors.HandItem(slot);
                    gun = bodyT.CopyTo(rig);
                    action = actionT ? actionT.CopyTo(gun) : null;
                    muzzle = Geo.Node("muzzle socket", gun); muzzle.SetPos(Actors.MUZZLE[slot]);
                    flash = Actors.MuzzleModel(slot).CopyTo(muzzle); flash.Hide();
                    gun.SetLayerRecursive(node.layer);
                }
            }
            if (hands <= .1f) foreach (var n in fingers) n.Hide();
            if (cig && !cigarette) cig.Hide();
            if (this.knife && !knife) this.knife.Hide();
            bool posing = slot != 0 || cigarette || hands > .01f || boarding > .01f || stagger > .02f || boxing || cover || knife || wrist.HasValue || leftWrist.HasValue;
            if (!posing)
            {
                if (articulated != null) foreach (var g in articulated) { g.upper.Hide(); g.lower.Hide(); g.palm.Hide(); }
                foreach (var arm in arms) arm.Show();
                return;
            }
            if (articulated == null)
            {
                articulated = new (GameObject, GameObject, GameObject)[2];
                for (int i = 0; i < 2; i++)
                {
                    var (u, lo, h) = Actors.PosedParts(look, role, outfit.Shirt);
                    articulated[i] = (u.CopyTo(rig), lo.CopyTo(rig), h.CopyTo(rig));
                    articulated[i].upper.SetLayerRecursive(node.layer); articulated[i].lower.SetLayerRecursive(node.layer); articulated[i].palm.SetLayerRecursive(node.layer);
                }
            }
            foreach (var arm in arms) arm.Hide();
            Vector3[] wrists;
            if (hands > .01f)
            {
                wrists = new Vector3[2];
                for (int i = 0; i < 2; i++) { int s = i == 0 ? -1 : 1; wrists[i] = new Vector3(s * (.30f + .048f * hands + .014f * Mathf.Sin(phase * 8) * hands), .91f + 1.015f * hands, .065f + .085f * hands); }
            }
            else if (cover) wrists = new[] { new Vector3(-.152f, 1.66f, .095f), new Vector3(.152f, 1.66f, .095f) };
            else if (cigarette) wrists = new[] { new Vector3(-.25f, .91f, .075f), Actors.BlendPoint(new Vector3(.27f, 1.04f, .20f), new Vector3(.056f, 1.49f, .252f), draw) };
            else if (knife)
            {
                // A high preparatory lift, a cross-body sweep, then a return to guard.
                float wind = Mathf.Max(0f, -slash), cut = Mathf.Max(0f, slash);
                rig.SetH(21 * wind - 27 * cut); rig.SetP(9 * wind - 12 * cut + 12 * stagger);
                wrists = new[] { new Vector3(-.26f + .09f * cut, 1.31f + .12f * wind, .27f - .12f * cut),
                                 new Vector3(.36f + .13f * wind - .66f * cut, 1.01f + .50f * wind + .19f * cut, .19f - .17f * wind + .39f * cut) };
            }
            else if (boxing)
            {
                wrists = new Vector3[2];
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1; float reach = Mathf.Max(0f, punch * side);
                    wrists[i] = new Vector3(side * (.205f - .12f * reach), 1.37f + .13f * (1 - reach), .22f + .45f * reach);
                }
            }
            else if (boarding > .01f) wrists = new[] { new Vector3(-.24f, 1.07f, .16f + .12f * seat), new Vector3(.18f, 1.15f - .12f * seat, .40f - .17f * seat) };
            else if (stagger > .02f) wrists = new[] { new Vector3(-.41f, 1.14f, .14f), new Vector3(.43f, 1.24f, -.04f) };
            else if (slot == 0)
                // Mission props (a bottle, a shot glass) drive one wrist directly; the free arm hangs and swings.
                wrists = new[] { new Vector3(-.28f, .90f, .07f - .05f * swing), new Vector3(.28f, .90f, .07f + .05f * swing) };
            else
            {
                var idle = new Vector3(.28f, 1.04f, .19f + .035f * swing);
                var ready = slot == 1 ? new Vector3(.215f, 1.365f, .365f) : new Vector3(.235f, 1.33f, .214f);
                if (slot == 3) ready = new Vector3(.232f, 1.41f, .224f);
                var grip = Actors.BlendPoint(idle, ready, aim);
                grip.z -= kick * (slot == 1 ? .031f : .046f); grip.y += kick * .013f;
                gun.SetPos(grip);
                var target = aimpoint.HasValue ? rig.RelativePoint(root, aimpoint.Value) : grip + new Vector3(0, 0, 12);
                var forward = target - grip;
                if (forward.sqrMagnitude < .001f) forward = new Vector3(0, 0, 1);
                forward.Normalize();
                var axis = Actors.BlendPoint(new Vector3(-.05f, -.67f, 1), forward, aim);
                axis.y += kick * (slot == 1 ? .058f : .039f);
                gun.LookDir(axis);
                if (cant != 0) gun.SetR(gun.GetR() + cant);
                if (action) action.SetZ(-kick * (slot == 1 ? .041f : .033f));
                var supportLocal = new Vector3(-.037f, -.045f, slot == 1 ? .033f : (slot == 3 ? .32f : .268f));
                var support = rig.RelativePoint(gun.transform, supportLocal);
                var idleLeft = new Vector3(-.28f, .88f, .05f - .08f * swing);
                wrists = new[] { Actors.BlendPoint(idleLeft, support, slot == 1 ? aim : .82f + .18f * aim), grip };
            }
            if (wrist.HasValue) wrists[1] = wrist.Value;
            if (leftWrist.HasValue) wrists[0] = leftWrist.Value;
            for (int j = 0; j < 2; j++)
            {
                var (upper, lower, palm) = articulated[j];
                int sign = j != 0 ? 1 : -1;
                var shoulder = new Vector3(sign * .251f, 1.345f, .015f); var hand = wrists[j]; var u = hand - shoulder;
                float span = Mathf.Max(.0001f, u.magnitude); u /= span;
                var elbowAxis = new Vector3(sign * .67f, -.94f, -.32f);
                if (hands > .2f) elbowAxis = new Vector3(sign * .9f, -.10f, -.45f);
                elbowAxis -= u * Vector3.Dot(elbowAxis, u);
                if (elbowAxis.sqrMagnitude > 0) elbowAxis.Normalize();
                float reach = Mathf.Min(span, .662f); hand = shoulder + u * reach;
                var elbow = shoulder + u * (reach * .5f) + elbowAxis * Mathf.Sqrt(Mathf.Max(.0001f, .335f * .335f - (reach * .5f) * (reach * .5f)));
                foreach (var (limb, start, end) in new[] { (upper, shoulder, elbow), (lower, elbow, hand) })
                {
                    limb.Show(); limb.SetPos(start); limb.LookDir(end - start); limb.SetScale(1, 1, (end - start).magnitude);
                }
                palm.Show(); palm.SetPos(hand); palm.SetQuatFrom(lower);
                if (j == 1 && knife)
                {
                    if (this.knife == null) { this.knife = Actors.MissionKnife().CopyTo(palm); this.knife.SetLayerRecursive(node.layer); }
                    this.knife.Show(); this.knife.SetPos(0, 0, .040f);
                    this.knife.SetHpr(rig.transform, -22 + 66 * Mathf.Max(0f, slash), 23 + 31 * Mathf.Max(0f, -slash), -20);
                }
                if (hands > .1f)
                {
                    palm.SetHpr(0, 0, sign * 7 * hands);
                    if (fingers.Count > 0)
                    {
                        var f = fingers[j]; f.Show(); f.SetPos(hand); f.SetHpr(0, 0, sign * 7);
                    }
                }
            }
            if (cigarette)
            {
                if (!cig)
                {
                    cig = Actors.Shared("lit cigarette", () =>
                    {
                        var m = new Batch(); m.Tube(new Vector3(0, 0, .022f), new Vector3(0, 0, .109f), .010f, .010f, "f0e5d3", Mat.PAINT, 8);
                        m.Tube(new Vector3(0, 0, .109f), new Vector3(0, 0, .121f), .011f, .009f, "e68d51", Mat.NEON, 8);
                        m.Tube(new Vector3(0, 0, -.008f), new Vector3(0, 0, .024f), .010f, .010f, "b28554", Mat.PAINT, 8);
                        return m;
                    }).CopyTo(rig);
                    cig.SetLayerRecursive(node.layer);
                }
                cig.Show(); cig.SetPos(wrists[1]); cig.SetHpr(27, 12, 0);
            }
        }

        public void Cower(float x, float y, float z, float yaw, float t)
        {
            float shake = .014f * Mathf.Sin(t * 37f) + .006f * Mathf.Sin(t * 54f);
            Pose(x + shake, y - .25f, z, yaw, 0f, 0f, cover: true);
            rig.SetP(-55 + 2.6f * Mathf.Sin(t * 27)); rig.SetR(8 + Mathf.Sin(t * 32) * 2f);
            rig.SetPos(0, .025f, -.67f);
            for (int i = 0; i < 2; i++) { legs[i].SetP(160 + 5 * i); knees[i].SetP(-128); }
        }

        public void Lounge(float x, float y, float z, float yaw, float phase, bool sitting = false)
        {
            Pose(x, y, z, yaw, phase, 0f);
            rig.SetP(sitting ? 53 : 84);
            rig.SetPos(0, sitting ? -.23f : .145f, sitting ? .64f : .83f);
            for (int i = 0; i < 2; i++)
            {
                legs[i].SetP(sitting ? 29 : -4 - i * 7); knees[i].SetP(sitting ? -16 : 9 * i);
                arms[i].SetR((i == 0 ? -1 : 1) * (sitting ? 19 : 27));
                arms[i].SetP(sitting ? -24 : -6 + 3 * Mathf.Sin(phase));
            }
        }

        public void Volley(float x, float y, float z, float yaw, float phase, float reach)
        {
            Pose(x, y + .16f * reach, z, yaw, phase, .28f);
            for (int i = 0; i < 2; i++)
            {
                arms[i].SetP(-29 - 125 * reach); arms[i].SetR((i == 0 ? -1 : 1) * (12 + 14 * reach));
            }
            knees[0].SetP(-18 * reach);
        }

        public Vector3 MuzzleWorld() => muzzle.GetPos(root);

        public void FlashShot(float roll, float scale)
        {
            flashLife = .060f; flash.SetR(roll); flash.SetScale(scale); flash.Show();
        }

        public void FadeFlash(float dt)
        {
            if (flashLife > 0)
            {
                flashLife = Mathf.Max(0f, flashLife - dt);
                if (flashLife <= 0 && flash) flash.Hide();
            }
        }
    }
}
