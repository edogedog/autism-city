using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>city_builder.py: district architecture, causeways, beach furniture and chunked static scenery.</summary>
    public sealed class CityView
    {
        static readonly string[] HOTEL = { "f1b6a7", "b5dace", "f2d4a5", "ddb2cc", "a8d3dc", "f4c9a1" };
        static readonly string[] TOWER = { "94a5c5", "93baba", "c5b0b0", "9cadc9", "99bcce", "b9b2c6" };
        static readonly string[] LIGHT = { "ff709c", "64ffe2", "ffd487", "a9a7ff", "65dcff", "ffa998" };
        static readonly string[] HOMES = { "d88e74", "e7cba0", "b0cfaa", "c688a6", "9abac5", "e5aa80" };
        static readonly string[] PORT = { "889da6", "ae8d7c", "82939e", "a5a79a", "a89a93", "84a8a1" };

        public readonly World world;
        public readonly Transform root;
        readonly Dictionary<Vector2Int, Batch> meshes = new Dictionary<Vector2Int, Batch>();
        readonly List<Vector2Int> meshOrder = new List<Vector2Int>();
        public readonly List<(float x, float z, string c)> emitters = new List<(float, float, string)>();
        public readonly Dictionary<string, Mesh> propModels = new Dictionary<string, Mesh>();
        public readonly Dictionary<int, GameObject> visibleProps = new Dictionary<int, GameObject>();
        public readonly Dictionary<Address, MarketView> marketViews = new Dictionary<Address, MarketView>();
        public GameObject marketRoof, marketCash, clothingRoof, armoryRoof, homeRoof;
        public GameObject[] marketDoors;
        public GameObject donDoor; public FuentesDoor fuentesDoor;
        public List<BeachCove> coves;
        public PierWheel wheel;
        public readonly List<GameObject> chunks = new List<GameObject>();
        public Transform chunkRoot;
        public int triangles;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public CityView(World world, Transform root)
        {
            this.world = world; this.root = root;
            foreach (var k in new[] { "lamp", "bin", "bench", "hydrant", "news" }) propModels[k] = PropMesh(k).ToMesh(k);
            Land();
            Roads();
            Blocks();
            Waterfront();
            Fixtures();
            Safehouse();
            foreach (var site in Sites.MARKETS) marketViews[site] = CornerStore.Build(this, site);
            var first = marketViews[Sites.MARKETS[0]];
            marketRoof = first.roof; marketCash = first.pile; marketDoors = first.doors;
            clothingRoof = ClothingStore.Build(this);
            armoryRoof = Armory.Build(this);
            (donDoor, fuentesDoor) = Door28Sets.Build(this);
            coves = BeachLife.Dress(this);
            Harbor();
            chunkRoot = Geo.Node("city blocks and streets", root).transform;
            foreach (var cell in meshOrder)
            {
                var m = meshes[cell];
                triangles += m.idx.Count / 3;
                chunks.Add(Geo.Spawn(m, $"city {cell.x} {cell.y}", chunkRoot));
            }
            meshes.Clear(); meshOrder.Clear();
        }

        public Batch At(float x, float z)
        {
            var k = new Vector2Int(Mathx.Floor(x / 64.0), Mathx.Floor(z / 64.0));
            if (!meshes.TryGetValue(k, out var b)) { meshes[k] = b = new Batch(); meshOrder.Add(k); }
            return b;
        }

        public static void Palm(Batch mesh, double x, double z, long seed, double h = 9)
        {
            var rng = new PyRandom(seed);
            double bend = rng.Uniform(-.18, .18) * h, lean = rng.Uniform(-.11, .11) * h;
            Vector3 P(double a, double b, double c) => new Vector3((float)a, (float)b, (float)c);
            var bas = P(x, 0, z); var mid = P(x + bend * .25, h * .52, z + lean * .25); var tip = P(x + bend, h, z + lean);
            mesh.Tube(bas, mid, .31f, .23f, "9c785f", PLASTER, 7, false);
            mesh.Tube(mid, tip, .23f, .17f, "b78d6a", PLASTER, 7, false);
            foreach (double t in new[] { .14, .26, .38, .62, .74, .86 })
            {
                double bx = x + bend * (t * t), bz = z + lean * (t * t);
                mesh.Tube(P(bx, h * t, bz), P(bx, h * t + .095, bz), (float)(.31 - .13 * t), (float)(.30 - .13 * t), "91785f", PLASTER, 7, false);
            }
            string[] palette = { "417f65", "568e64", "377b61", "7baa6e" };
            for (int j = 0; j < 8; j++)
            {
                double a = j * Math.PI * 2 / 8 + rng.Uniform(-.19, .19);
                double dx = Math.Cos(a), dz = Math.Sin(a);
                double length = rng.Uniform(.42, .66) * h;
                string shade = rng.Choice(palette);
                Vector3[] last = null;
                for (int k = 0; k < 6; k++)
                {
                    double t = k / 5.0;
                    double px = tip.x + dx * length * t, pz = tip.z + dz * length * t;
                    double py = h + h * (.25 * Math.Sin(t * Math.PI) - .14 * t);
                    double w = .047 * h * Math.Sin(Math.PI * (t * .94 + .015));
                    var cross = new[] { P(px - dz * w, py - .26 * w, pz + dx * w), P(px, py + .22 * w, pz), P(px + dz * w, py - .26 * w, pz - dx * w) };
                    if (last != null)
                        for (int side = 0; side < 2; side++)
                            mesh.Quad(last[side], last[side + 1], cross[side + 1], cross[side], shade, LEAF, null, new Vector3(.1f, 1, .15f));
                    last = cross;
                }
                for (int k = 1; k < 8; k++)
                {
                    double t = k / 9.0, reach = h * .099 * Math.Pow(Math.Sin(Math.PI * t), .65);
                    double xx = tip.x + dx * length * t, zz = tip.z + dz * length * t;
                    double yy = h + h * (.25 * Math.Sin(t * Math.PI) - .14 * t);
                    foreach (int side in new[] { -1, 1 })
                    {
                        double lateral = side * reach;
                        var end = P(xx - dz * lateral + dx * .46, yy - .40 * reach, zz + dx * lateral + dz * .46);
                        mesh.Quad(P(xx, yy, zz), P(xx + dx * .19, yy + .025, zz + dz * .19), end, end, shade, LEAF, null, new Vector3(.11f, .94f, .13f));
                    }
                }
            }
        }

        public static Batch PropMesh(string kind)
        {
            var m = new Batch();
            if (kind == "lamp")
            {
                m.Tube(V(0, 0, 0), V(0, 5.8f, 0), .13f, .075f, "517074", METAL, 6);
                m.Tube(V(0, 5.72f, 0), V(-1.1f, 6.02f, 0), .08f, .07f, "889994", METAL, 6);
                m.Box(-1.25f, 5.96f, 0, .72f, .14f, .33f, "ffc994", NEON);
                m.Box(0, .21f, 0, .36f, .42f, .36f, "53646c", METAL);
            }
            else if (kind == "bench")
            {
                foreach (float x in new[] { -.72f, .72f }) m.Box(x, .28f, 0, .11f, .56f, .62f, "535a66", METAL);
                foreach (float z in new[] { -.19f, 0f, .19f }) m.Box(0, .56f, z, 2, .11f, .155f, "cb936d");
                foreach (float y in new[] { .75f, .96f }) m.Box(0, y, .28f, 2, .12f, .10f, "c49472");
            }
            else if (kind == "hydrant")
            {
                m.Tube(V(0, 0, 0), V(0, .72f, 0), .19f, .15f, "e57a5b", METAL);
                m.Tube(V(-.27f, .47f, 0), V(.27f, .47f, 0), .1f, .1f, "d78062", METAL);
                m.Tube(V(0, .72f, 0), V(0, .87f, 0), .2f, .06f, "c7705a", METAL);
            }
            else if (kind == "bin")
            {
                m.Tube(V(0, 0, 0), V(0, .94f, 0), .33f, .36f, "496a72", METAL);
                m.Tube(V(0, .94f, 0), V(0, 1.01f, 0), .38f, .38f, "95a1a0", METAL);
            }
            else
            {
                m.Box(0, .53f, 0, .62f, 1.06f, .5f, "d77f66", METAL);
                m.Box(0, .70f, -.26f, .48f, .44f, .025f, "cbdad2");
            }
            return m;
        }

        void PalmAt(Batch m, double x, double z, long seed, double h)
        {
            Palm(m, x, z, seed, h);
            world.Barrier((float)x, (float)z, .48f, .48f, (float)(h * .77));
        }

        void Land()
        {
            int north = (int)World.NORTH;
            float west = World.WEST;
            for (int z = -north; z < north; z += 32)
            {
                int z1 = Math.Min(north, z + 32);
                foreach (var (a, b) in new[] { (west, 84f), (140f, 314f) })
                    At((a + b) / 2, z).Flat((a + b) / 2, -.13f, (z + z1) / 2f, b - a, z1 - z, "a49887", CEMENT, 6);
                At(334, z).Quad(V(314, -.015f, z), V(Mathx.Coast(z), -.665f, z), V(Mathx.Coast(z1), -.665f, z1), V(314, -.015f, z1), "f7d7aa", SAND, new Vector2(6, 7), new Vector3(0, 1, 0));
                foreach (float x in new[] { west, 84f, 140f })
                    At(x, z).Box(x, -.78f, (z + z1) / 2f, .8f, 1.55f, z1 - z, "a49a91", BRICK);
            }
            foreach (int z in new[] { 1 - north, north - 1 })
                foreach (var (a, b) in new[] { (west, 84f), (140f, 314f) })
                    At((a + b) / 2, z).Box((a + b) / 2, -.7f, z, b - a, 1.42f, .75f, "aba398", BRICK);
        }

        void Roads()
        {
            foreach (var (na, nb) in world.edges)
            {
                int x = na.x, z = na.y, xx = nb.x, zz = nb.y;
                double dx = xx - x, dz = zz - z;
                double length = Math.Sqrt(dx * dx + dz * dz);
                double sx = dx / length, sz = dz / length;
                double rx = sz, rz = -sx;
                bool bridge = x == 64 && xx == 160;
                int parts = bridge ? 24 : 1;
                var m = At((x + xx) / 2f, (z + zz) / 2f);
                Vector3 Pt(double t, double c, double y)
                {
                    double px = x + dx * t + rx * c, pz = z + dz * t + rz * c;
                    double gy = bridge ? world.Ground((float)(x + dx * t), (float)(z + dz * t)) : 0;
                    return new Vector3((float)px, (float)(gy + y), (float)pz);
                }
                void Band(double t, double u, double l, double r, double y, Tint tint, int mat)
                {
                    var cuts = new List<double> { t };
                    if (bridge) for (int k = 1; k < parts; k++) { double c = k / (double)parts; if (t + 1e-7 < c && c < u - 1e-7) cuts.Add(c); }
                    cuts.Add(u);
                    for (int i = 0; i + 1 < cuts.Count; i++)
                    {
                        double ta = cuts[i], tb = cuts[i + 1];
                        m.Quad(Pt(ta, l, y), Pt(ta, r, y), Pt(tb, r, y), Pt(tb, l, y), tint, mat,
                            new Vector2((float)Math.Max(1, (r - l) / 3), (float)Math.Max(1, (tb - ta) * length / 4)), new Vector3(0, 1, 0));
                    }
                }
                for (int k = 0; k < parts; k++)
                {
                    double a = k / (double)parts, b = (k + 1) / (double)parts;
                    Band(a, b, -8.45, 8.45, .021, "626375", ASPHALT);
                    foreach (int side in new[] { -1, 1 })
                    {
                        double start = Math.Max(a, 8.55 / length), end = Math.Min(b, 1 - 8.55 / length);
                        if (start < end)
                        {
                            Band(start, end, Math.Min(8.45 * side, 11.1 * side), Math.Max(8.45 * side, 11.1 * side), .092, "c8b9b0", CEMENT);
                            double curb = 8.45 * side;
                            m.Quad(Pt(start, curb, .022), Pt(end, curb, .022), Pt(end, curb, .092), Pt(start, curb, .092),
                                "b7aba4", CEMENT, null, new Vector3((float)(-rx * side), 0, (float)(-rz * side)));
                        }
                        if (bridge)
                        {
                            double edge = side * 10.05;
                            m.Quad(Pt(a, edge, -.62), Pt(b, edge, -.62), Pt(b, edge, .07), Pt(a, edge, .07), "9a9aa0", CEMENT, null,
                                new Vector3((float)(rx * side), 0, (float)(rz * side)));
                        }
                        if (bridge && 3 <= k && k < parts - 3)
                            foreach (var (y, tint) in new[] { (.65, "98a6ab"), (1.05, "ead6c1") })
                                m.Tube(Pt(a, 9.95 * side, y), Pt(b, 9.95 * side, y), .095f, .095f, tint, METAL, 4, false);
                    }
                }
                foreach (double off in new[] { -.17, .17 }) Band(.15, .85, off - .06, off + .06, .052, "e9bc70", STRIPE);
                for (int d = 12; d < (int)length - 9; d += 9)
                    foreach (int side in new[] { -1, 1 })
                        Band(d / length, (d + 3.6) / length, side * 4.05 - .075, side * 4.05 + .075, .06, "d5c8b3", STRIPE);
                if (bridge)
                {
                    foreach (int side in new[] { -1, 1 })
                        for (int segment = 3; segment < parts - 3; segment++)
                        {
                            double centre = (segment + .5) / parts;
                            var p = Pt(centre, side * 9.95, 1.05);
                            world.Barrier(p.x, p.z, (float)(length / parts), .18f, p.y);
                        }
                    foreach (double t in new[] { .20, .38, .62, .80 })
                        foreach (int side in new[] { -1, 1 })
                        {
                            var p = Pt(t, 9.92 * side, 0);
                            m.Box(p.x, p.y - 1.6f, p.z, 1.15f, 5.4f, 1.15f, "d2b79f", CEMENT);
                            m.Box(p.x, p.y + 1.35f, p.z, .66f, .52f, .66f, "ffce8d", NEON);
                        }
                    foreach (double t in new[] { .29, .71 })
                    {
                        var p = Pt(t, 0, 0);
                        m.Box(p.x, p.y - 2.5f, p.z, 2.2f, 5, 17, "918e92", CEMENT);
                    }
                }
            }
            foreach (var n in world.nodes)
            {
                int x = n.x, z = n.y;
                var m = At(x, z);
                m.Flat(x, .028f, z, 17.1f, 17.1f, "626375", ASPHALT, 4);
                foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 })
                    m.Flat(x + sx * 9.825f, .093f, z + sz * 9.825f, 2.55f, 2.55f, "c8b9b0", CEMENT);
                foreach (var o in world.links[n])
                {
                    double dx = o.x - x, dz = o.y - z, length = Math.Sqrt(dx * dx + dz * dz);
                    dx /= length; dz /= length;
                    for (int j = -3; j < 4; j++)
                    {
                        float mx = (float)(x + dx * 9.65 + dz * j * 1.92), mz = (float)(z + dz * 9.65 - dx * j * 1.92);
                        m.Flat(mx, world.Ground(mx, mz) + .063f, mz, dx != 0 ? 1.6f : .70f, dx != 0 ? .70f : 1.6f, "d3c9b6", STRIPE);
                    }
                }
                if (Mathx.PyMod(Mathx.FloorDiv(x + z, 64), 3) == 0)
                {
                    m.Tube(V(x - 9.6f, 0, z + 8.8f), V(x - 9.6f, 4.4f, z + 8.8f), .10f, .085f, "737d81", METAL, 6);
                    m.Box(x - 9.6f, 4.45f, z + 8.8f, .46f, 1.15f, .4f, "424759");
                    string[] lamps = { "f18a7e", "d2a45e", "86dca4" };
                    for (int k = 0; k < 3; k++) m.Box(x - 9.6f, 4.79f - k * .33f, z + 8.58f, .24f, .23f, .04f, lamps[k], k == 2 ? NEON : PAINT);
                }
            }
        }

        void Blocks()
        {
            foreach (var lot in world.lots)
            {
                var m = At(lot.x, lot.z);
                bool green = lot.style == "park" || lot.style == "villa";
                m.Flat(lot.x, .056f, lot.z, 46, 46, green ? "9aab84" : "baa9a0", green ? GRASS : CEMENT, 5);
                if (lot.style == "park" || lot.style == "plaza")
                {
                    var corners = new[] { (-12, -12), (13, -12), (-12, 13), (13, 12) };
                    for (int k = 0; k < 4; k++)
                        PalmAt(m, lot.x + corners[k].Item1, lot.z + corners[k].Item2, (long)(lot.x + lot.z + k), 7.5);
                    m.Flat(lot.x, .11f, lot.z, 5, 45, "dbc6b0", CEMENT, 3);
                    foreach (int side in new[] { -1, 1 }) m.Flat(lot.x + 4.1f * side, .111f, lot.z + 9.5f * side, 3.9f, 3.15f, "dbc6b0", CEMENT, 3);
                    if (lot.style == "plaza")
                    {
                        m.Tube(V(lot.x, .06f, lot.z), V(lot.x, .58f, lot.z), 5, 5, "d1b9ab", CEMENT, 16);
                        m.Tube(V(lot.x, .59f, lot.z), V(lot.x, .62f, lot.z), 4.65f, 4.65f, "71c2c1", GLASS, 16);
                        m.Tube(V(lot.x, .63f, lot.z), V(lot.x, 3.1f, lot.z), .8f, .12f, "e5c79a", METAL);
                    }
                }
            }
            foreach (var b in world.buildings)
            {
                float x = b.x, z = b.z, w = b.w, d = b.d, h = b.h;
                var m = At(x, z); var rng = new PyRandom(b.seed);
                string accent = LIGHT[b.tone];
                if (b.style == "tower")
                {
                    string tint = TOWER[b.tone];
                    int variant = b.seed % 4;
                    float[] cuts = variant == 0 || variant == 2 ? new[] { .69f, .84f, .94f, 1f } : new[] { .78f, .89f, 1f };
                    float last = 0;
                    for (int j = 0; j < cuts.Length; j++)
                    {
                        float stop = cuts[j];
                        float sw = w * (1 - .09f * j), sd = d * (1 - .10f * j);
                        float belt = h * stop;
                        m.Box(x, h * (last + stop) / 2, z, sw, h * (stop - last), sd, tint, WINDOWS, 3.25f + variant * .17f);
                        m.Box(x, belt - .22f, z, sw + .26f, .43f, sd + .26f, "bec1c7", METAL);
                        if (j == cuts.Length - 1 || (j == 0 && variant % 2 == 0))
                            m.Box(x, belt + .03f, z, sw + .32f, .17f, sd + .32f, accent, NEON);
                        foreach (int side in new[] { -1, 1 })
                            foreach (float frac in new[] { -.31f, .31f })
                                m.Box(x + side * sw * .502f, h * (last + stop) / 2, z + sd * frac, .22f, h * (stop - last), .28f, "c0b7ac", METAL);
                        last = stop;
                    }
                    m.Box(x, h + 1.4f, z, w * .48f, 2.8f, d * .48f, tint, METAL);
                    if (variant == 0 || variant == 3)
                        foreach (int side in new[] { -1, 1 })
                            m.Tube(V(x + side * w * .28f, h, z), V(x + side * w * .09f, h + 6, z), .16f, .09f, accent, NEON, 5);
                    if (h > 63)
                    {
                        m.Tube(V(x, h + 2.6f, z), V(x, h + 12, z), .24f, .045f, "a9a7aa", METAL);
                        m.Box(x, h + 12, z, .35f, .45f, .35f, "ff687b", NEON);
                    }
                    if (w > 14)
                    {
                        m.Box(x, 1.6f, z + d * .505f, w * .63f, 3.1f, .21f, "637c8a", GLASS);
                        m.Box(x, 3.34f, z + d * .51f, w * .72f, .32f, 2.1f, "b29a85", METAL);
                    }
                }
                else if (b.style == "hotel")
                {
                    string tint = HOTEL[b.tone];
                    m.Box(x, h / 2, z, w, h, d, tint, DECO, 3.65f);
                    foreach (float y in new[] { 3.3f, 3.8f, h - .9f, h - .34f })
                        m.Box(x, y, z, w + .7f, .22f, d + .65f, y < h - 1 ? "f4dcbe" : accent, y < h - 1 ? PLASTER : NEON);
                    for (int y = 7; y < (int)h - 2; y += 4) m.Box(x + w * .50f, y, z, 1.2f, .28f, d * .78f, "f5d7c5", PLASTER);
                    for (int k = 0; k < 3; k++) m.Box(x - w * .12f, h + 1 + k * .95f, z, w * (.70f - k * .09f), 2, d * (.73f - k * .14f), tint, PLASTER);
                    foreach (int s in new[] { -1, 0, 1 }) m.Box(x + w * .51f, h * .56f, z + s * .64f, .50f, h * 1.03f, .34f, "ffdeb7", PLASTER);
                    float px = x + w * .5f + .74f;
                    m.Box(px, 3.0f, z, 3.0f, .42f, 12, accent, NEON);
                    foreach (float dz in new[] { -4.7f, 4.7f }) m.Tube(V(px + 1.06f, 0, z + dz), V(px + 1.06f, 3, z + dz), .13f, .13f, "b39b89", METAL);
                    // Recessed lobby glazing, two brass handles and stone entrance piers.
                    float face = x + w / 2 + .065f;
                    for (int j = 0; j < 5; j++)
                    {
                        float zz = z + (j - 2) * 2.0f;
                        m.Box(face, 1.35f, zz, .12f, 2.52f, 1.91f, "4b6879", GLASS);
                        m.Box(face + .08f, 2.55f, zz, .055f, .08f, 1.9f, "d6be9f", METAL);
                    }
                    foreach (float zz in new[] { z - .23f, z + .23f }) m.Box(face + .15f, 1.13f, zz, .11f, .53f, .045f, "f0c783", METAL);
                    if (b.seed % 3 == 0)
                    {
                        float tx = x + w * .45f, tz = z - d * .40f;
                        m.Tube(V(tx, .14f, tz), V(tx, h + 1.5f, tz), 2.25f, 2.25f, tint, PLASTER, 14);
                        world.Barrier(tx, tz, 3.3f, 3.3f, h + 1.4f);
                        foreach (float yy in new[] { 3.1f, h * .48f, h - .75f, h + .64f })
                            m.Tube(V(tx, yy, tz), V(tx, yy + .17f, tz), 2.37f, 2.37f, accent, NEON, 14, false);
                        m.Tube(V(tx, h + 1.5f, tz), V(tx, h + 2.4f, tz), 1.68f, 1.48f, "ead4b7", PLASTER, 14);
                    }
                    float size = Math.Min(15, d * .62f);
                    int mat = Mat.Sign(b.sign);
                    m.Quad(V(px + .03f, h * .62f, z - size / 2), V(px + .03f, h * .62f, z + size / 2), V(px + .03f, h * .62f + 4.1f, z + size / 2), V(px + .03f, h * .62f + 4.1f, z - size / 2),
                        "ffffff", mat, null, new Vector3(1, 0, 0));
                    emitters.Add((px + 2, z, accent));
                }
                else if (b.style == "warehouse")
                {
                    string tint = PORT[b.tone];
                    m.Box(x, h / 2, z, w, h, d, tint, METAL);
                    foreach (float off in new[] { -w * .30f, 0, w * .30f }) m.Box(x + off, h * .36f, z - d / 2 - .04f, w * .22f, h * .61f, .12f, "6d808a", WINDOWS, 2.5f);
                    string[] doorTints = { "c77968", "639995" };
                    for (int k = 0; k < 2; k++)
                    {
                        float xx = x - 10 + 12 * k;
                        m.Box(xx, 1.25f, z + d * .5f + 2.9f, 8.3f, 2.5f, 3.1f, doorTints[k], BRICK);
                    }
                }
                else
                {
                    string tint = HOMES[b.tone];
                    bool villa = b.style == "villa";
                    m.Box(x, h / 2, z, w, h, d, tint, villa ? DECO : WINDOWS, 3.2f);
                    m.Box(x, h + .16f, z, w + .65f, .42f, d + .66f, villa ? "ac7169" : "dfc6ad", PLASTER);
                    if (b.style == "shop")
                        for (int j = 0; j < 9; j++) m.Box(x + (j - 4) * w / 9, 3.1f, z - d / 2 - .45f, w / 9, .25f, 1.3f, j % 2 != 0 ? accent : "ecd8bb");
                }
                m.Box(x + w * .20f, h + .60f, z + d * .18f, 2.4f, 1.14f, 1.9f, "aea8a1", METAL);
                for (int k = 0; k < 5; k++) m.Box(x + w * .20f + (k - 2) * .34f, h + 1.186f, z + d * .18f, .16f, .035f, 1.45f, "737d86", METAL);
                if (rng.Random() < .45) m.Box(x - w * .22f, h + .45f, z - d * .15f, 1.75f, .9f, 2.15f, "a1a6a2", METAL);
            }
        }

        void Safehouse()
        {
            // Salt House is a walk-in apartment. Its solid side walls leave an east-facing doorway.
            float x = 260f, z = -160f;
            var m = At(x, z);
            m.Box(x, .01f, z, 18, .18f, 13, "d6ba9f", BRICK);
            foreach (var (dx, dz, w, d) in new[] { (-8.8f, 0f, .36f, 13f), (0f, -6.4f, 18f, .35f), (0f, 6.4f, 18f, .35f), (8.8f, -4.08f, .34f, 4.65f), (8.8f, 4.08f, .34f, 4.65f) })
            {
                m.Box(x + dx, 1.72f, z + dz, w, 3.45f, d, "b7d7c8", PLASTER);
                world.Barrier(x + dx, z + dz, w, d, 3.45f);
            }
            foreach (float zz in new[] { -4.1f, 4.1f })
            {
                m.Box(x + 9.01f, 1.75f, z + zz, .06f, 1.70f, 2.7f, "5d8290", GLASS);
                foreach (float y in new[] { 1.02f, 1.83f, 2.56f }) m.Box(x + 9.07f, y, z + zz, .07f, .075f, 2.90f, "fce2bb", METAL);
            }
            for (int i = 0; i < 3; i++) m.Box(x + 9.2f, 2.77f + i * .19f, z, 1.3f, .105f, 4.15f - i * .26f, "80f4cd", NEON);
            emitters.Add((x + 9, z, "7bffda"));
            // The sign, brass paving and white road paint identify the driveway from Ocean Drive.
            foreach (float dz in new[] { -.27f, .27f }) m.Box(x + 9.06f, 2.02f, z - 4.08f + dz, .085f, .78f, .075f, "91ffcf", NEON);
            m.Box(x + 9.06f, 2.02f, z - 4.08f, .085f, .075f, .59f, "91ffcf", NEON);
            foreach (float xx in new[] { 280.59f, 283.41f }) m.Flat(xx, .135f, -158, .105f, 6.9f, "ffe5be", PAINT);
            foreach (float zz in new[] { -161.45f, -154.55f }) m.Flat(282, .135f, zz, 2.92f, .105f, "ffe5be", PAINT);
            m.Flat(x + 12, .105f, z, 6.5f, 3.4f, "eccab0", BRICK, 2);
            // Bedroom, framed print, linen, record cabinet and the amber save lamp.
            m.Box(x - 5.8f, .31f, z - 3.15f, 3.1f, .58f, 4.6f, "8b645e", PAINT);
            m.Box(x - 5.8f, .67f, z - 3.15f, 3.02f, .30f, 4.48f, "f0d6ad", PLASTER);
            m.Box(x - 5.8f, .87f, z - 2.38f, 3.06f, .14f, 2.64f, "709e9b", PAINT);
            foreach (float dx in new[] { -.72f, .72f }) m.Box(x - 5.8f + dx, .93f, z - 4.72f, 1.24f, .25f, .82f, "fff1cd");
            m.Flat(x - 1, .12f, z + 1.8f, 4.5f, 3.2f, "d48c83", BRICK, 2);
            m.Box(x + 1.5f, .48f, z - 1.45f, 2.6f, .96f, .75f, "906a59", BRICK);
            m.Box(x + 1.5f, 1.02f, z - 1.45f, 2.72f, .12f, .84f, "f5d4a9");
            m.Box(x + 1.5f, 1.18f, z - 1.48f, .81f, .18f, .44f, "46606a", METAL);
            foreach (float dx in new[] { -.20f, .20f }) m.Tube(V(x + 1.5f + dx, 1.26f, z - 1.48f), V(x + 1.5f + dx, 1.30f, z - 1.48f), .11f, .11f, "acebd0", NEON, 9);
            m.Tube(V(x + 2.5f, 1.06f, z - 1.45f), V(x + 2.5f, 1.67f, z - 1.45f), .045f, .045f, "bb916a", METAL);
            m.Tube(V(x + 2.5f, 1.48f, z - 1.45f), V(x + 2.5f, 1.78f, z - 1.45f), .27f, .16f, "ffbc8e", NEON, 12);
            m.Box(x - 2.2f, 2.03f, z - 6.17f, 2.8f, 1.64f, .12f, "b9956e");
            m.Box(x - 2.2f, 2.03f, z - 6.08f, 2.57f, 1.42f, .10f, "517b88", PAINT);
            m.Box(x - 2.2f, 1.87f, z - 6.0f, 2.52f, .29f, .05f, "ed9d80");
            // A separate roof is hidden near the entrance so the orbit camera sees the room.
            var roof = new Batch(); roof.Box(x, 3.65f, z, 18.9f, .39f, 13.8f, "d7b7a2", PLASTER);
            roof.Box(x, 3.90f, z, 17.7f, .19f, 12.8f, "edd9bc", PLASTER);
            homeRoof = Geo.Spawn(roof, "Salt House roof", root);
        }

        public void Cutaway(float x, float z, float eyeY = 0)
        {
            if (fuentesDoor.pending) fuentesDoor.Reset(x, z);
            foreach (var kv in marketViews)
            {
                var site = kv.Key; var roof = kv.Value.roof;
                if (eyeY > 2.98f && Math.Abs(x - site.x) < 9.4f && -6.4f < z - site.z && z - site.z < 8.3f) roof.Hide(); else roof.Show();
            }
            var bq = Sites.BOUTIQUE;
            if (eyeY > 3f && Math.Abs(x - bq.x) < 9.7f && Math.Abs(z - bq.z) < 7.6f) clothingRoof.Hide(); else clothingRoof.Show();
            if (eyeY > 3.53f && Math.Abs(x - Armory.X) < 10.7f && Math.Abs(z - Armory.Z) < 7.1f) armoryRoof.Hide(); else armoryRoof.Show();
            if (247 < x && x < 273 && -170 < z && z < -150) homeRoof.Hide(); else homeRoof.Show();
        }

        void Waterfront()
        {
            var rng = new PyRandom(3948);
            int north = (int)World.NORTH;
            for (int z = 12 - north; z < north - 9; z += 13)
            {
                var m = At(311, z);
                double px = 310 + rng.Uniform(-1.2, 1.2);
                double h = rng.Uniform(8.2, 12);
                PalmAt(m, px, z, 1000 + z, h);
                m.Flat(309, .09f, z, 11, 13, "dfbaa1", BRICK, 3);
            }
            foreach (int z in new[] { -235, 95, 259 })
            {
                var m = At(337, z);
                m.Box(337, 2.75f, z, 3.7f, 2, 3, "b9ddce", DECO);
                m.Box(337, 3.87f, z, 4.7f, .32f, 4, "ea967f");
                foreach (float dx in new[] { -1.45f, 1.45f }) foreach (float dz in new[] { -1.1f, 1.1f }) m.Box(337 + dx, .7f, z + dz, .19f, 2.25f, .19f, "b99b81");
            }
            wheel = Pier.Dress(this);
            foreach (int z in new[] { -293, -239 })
            {
                var m = At(74, z);
                m.Box(75, 10, z, 1.5f, 20, 1.5f, "d99969", METAL);
                m.Tube(V(69, 17, z), V(83, 24, z), .45f, .45f, "d89c70", METAL, 4);
                m.Tube(V(83, 24, z), V(90, 24, z), .32f, .32f, "e4aa76", METAL, 4);
                m.Tube(V(89, 24, z), V(89, 12, z), .05f, .05f, "666978", METAL, 4);
            }
            foreach (int x in new[] { 64, 160, 224, -192, -320 })
                for (int z = 25 - north; z < north - 15; z += 29)
                {
                    float best = float.MaxValue; foreach (int road in World.ZS) best = Math.Min(best, Math.Abs(z - road));
                    if (best < 11.6f || world.Wall(x + 12, z, 1) || world.Water(x + 12, z)) continue;
                    PalmAt(At(x, z), x + 12.2, z, x * 13 + z, rng.Uniform(6, 9.5));
                }
        }

        void Fixtures()
        {
            foreach (var r in world.ramps)
            {
                float x = r.x, z = r.z, w = r.width / 2, d = r.length / 2, h = r.height;
                var m = At(x, z);
                Vector3 a = V(x - w, .12f, z - d), b = V(x + w, .12f, z - d), c = V(x + w, h + .12f, z + d), e = V(x - w, h + .12f, z + d);
                m.Quad(a, b, c, e, "d1a583", BRICK, new Vector2(2, 3), new Vector3(0, 1, -h / r.length));
                foreach (float t in new[] { .17f, .42f, .67f })
                {
                    float y = .16f + t * h, zz = z - d + t * (2 * d);
                    foreach (int side in new[] { -1, 1 })
                        m.Tube(V(x + side * w * .58f, y, zz), V(x, y + .18f * h, zz + .36f * d), .09f, .09f, "ffe2a3", NEON, 4, false);
                }
                foreach (float side in new[] { -w, w })
                    m.Quad(V(x + side, 0, z - d), V(x + side, 0, z + d), V(x + side, h + .12f, z + d), V(x + side, .12f, z - d), "a98168", METAL);
            }
            foreach (var (pos, kind) in new[] { (World.PHONE, "phone"), (World.GARAGE, "garage") })
            {
                float x = pos.x, z = pos.y;
                var m = At(x, z);
                if (kind == "phone")
                {
                    m.Box(x + .95f, 1.24f, z, .6f, 2.45f, .68f, "35626e", METAL);
                    m.Box(x + .95f, 1.39f, z - .36f, .48f, .69f, .07f, "ffb589", NEON);
                    m.Box(x + .95f, 2.56f, z, 1.14f, .19f, 1.16f, "74f2d6", NEON);
                }
                else
                {
                    m.Box(x + 2.3f, .50f, z, 2.5f, 1.0f, 1.3f, "426575", METAL);
                    m.Box(x + 2.3f, 1.10f, z, 2.6f, .13f, 1.4f, "91f1ca", NEON);
                }
            }
        }

        void Harbor()
        {
            // Mooring fingers, original cabin cruisers and the channel light.
            int n = 0;
            for (int z = -157; z < 165; z += 37, n++)
            {
                var m = At(87, z);
                m.Box(88, .39f, z, 10, .40f, 2.15f, "ad927e", BRICK);
                foreach (float dz in new[] { -1.05f, 1.05f }) m.Tube(V(92, -1.6f, z + dz), V(92, .98f, z + dz), .13f, .13f, "967b68", PLASTER, 7);
                float zz = z + 3.5f;
                var corners = new[] { V(85, -.30f, zz - 1.36f), V(92, -.30f, zz - 1.20f), V(95, -.18f, zz), V(92, -.30f, zz + 1.20f), V(85, -.30f, zz + 1.36f) };
                for (int i = 0; i < corners.Length; i++)
                {
                    var a = corners[i]; var b = corners[(i + 1) % corners.Length];
                    var at = V(a.x, .63f, a.z); var bt = V(b.x, .63f, b.z);
                    m.Quad(a, b, bt, at, n % 2 != 0 ? "e6d6bb" : "8aaeb4", PAINT);
                    m.Quad(V(89, .63f, zz), at, bt, V(89, .63f, zz), "e8d2b6", PAINT, null, new Vector3(0, 1, 0));
                }
                m.Box(88.7f, 1.04f, zz, 3.4f, .82f, 1.8f, "8da2a8", GLASS);
                m.Box(88.5f, 1.49f, zz, 3.96f, .16f, 2.15f, "f6d9b9");
                if (n % 3 == 0)
                {
                    m.Tube(V(90, .64f, zz), V(90, 7.3f, zz), .075f, .035f, "ccb798", METAL, 6);
                    m.Quad(V(90, 7.1f, zz), V(90, 1.6f, zz), V(86.5f, 1.75f, zz), V(90, 7.1f, zz), "e2c3ad", PAINT, null, new Vector3(0, .1f, 1));
                }
            }
            {
                float x = 148, z = World.NORTH - 8; var m = At(x, z);
                string[] tints = { "e2cdb1", "bf7e73", "e2cdb1", "bf7e73" };
                for (int i = 0; i < 4; i++) m.Tube(V(x, i * 3.3f, z), V(x, (i + 1) * 3.3f, z), 2.2f - i * .20f, 2.0f - i * .20f, tints[i], PLASTER, 12);
                m.Tube(V(x, 13.2f, z), V(x, 15.1f, z), 1.24f, 1.24f, "ffe2a2", NEON, 12);
                m.Tube(V(x, 15.12f, z), V(x, 16.25f, z), 1.64f, .17f, "697e84", METAL, 12);
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI * 2 / 8;
                    m.Box(x + (float)Math.Sin(a) * 1.27f, 14.2f, z + (float)Math.Cos(a) * 1.27f, .12f, 1.9f, .12f, "647b80", METAL);
                }
            }
            // Open-air market stalls in the western district.
            for (int j = 0; j < 5; j++)
            {
                float x = -745 + j * 6.0f, z = 87; var m = At(x, z);
                if (world.Wall(x, z, 2)) continue;
                foreach (float dx in new[] { -1.25f, 1.25f }) foreach (float dz in new[] { -1f, 1f })
                    m.Tube(V(x + dx, 0, z + dz), V(x + dx, 2.35f, z + dz), .07f, .07f, "8f867e", METAL, 5);
                for (int k = 0; k < 7; k++) m.Box(x + (k - 3) * .43f, 2.37f, z, .43f, .15f, 2.55f, k % 2 != 0 ? "ebc8a4" : "ba7a76");
                m.Box(x, .8f, z, 2.65f, .14f, 1.4f, "bb9776");
            }
        }

        readonly HashSet<int> liveScratch = new HashSet<int>();
        readonly List<int> dropScratch = new List<int>();

        public void StreamProps(float x, float z)
        {
            liveScratch.Clear();
            foreach (int i in world.PropIds(x, z, 142)) liveScratch.Add(i);
            dropScratch.Clear();
            foreach (var i in visibleProps.Keys) if (!liveScratch.Contains(i)) dropScratch.Add(i);
            foreach (int i in dropScratch) { visibleProps[i].Remove(); visibleProps.Remove(i); }
            foreach (int i in liveScratch)
            {
                if (visibleProps.ContainsKey(i)) continue;
                visibleProps[i] = SpawnProp(i, root);
            }
        }

        public GameObject SpawnProp(int i, Transform parent)
        {
            var p = world.props[i];
            var n = Geo.SpawnMesh(propModels[p.kind], p.kind, parent);
            n.SetPos(p.x, world.Ground(p.x, p.z) + p.baseY, p.z); n.SetH(-p.yaw);
            return n;
        }
    }
}
