using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>An axis-aligned solid: a building, a barrier (optionally raised off the ground) or a door leaf.</summary>
    public class Solid
    {
        public float x, z, w, d, h;
        public bool hasBottom; public float bottom;
        public bool enabled = true;
        public Solid(float x, float z, float w, float d, float h) { this.x = x; this.z = z; this.w = w; this.d = d; this.h = h; }
    }

    public sealed class Building : Solid
    {
        public readonly string style, sign; public readonly int tone, seed;
        public Building(float x, float z, float w, float d, float h, string style, int tone, int seed, string sign)
            : base(x, z, w, d, h) { this.style = style; this.tone = tone; this.seed = seed; this.sign = sign; }
    }

    public readonly struct Ramp
    {
        public readonly float x, z, width, length, height;
        public Ramp(float x, float z, float width = 5.6f, float length = 12f, float height = 3.4f)
        { this.x = x; this.z = z; this.width = width; this.length = length; this.height = height; }
    }

    public sealed class Lot { public readonly float x, z; public readonly string style; public Lot(float x, float z, string style) { this.x = x; this.z = z; this.style = style; } }

    public sealed class Prop
    {
        public readonly float x, z, yaw, baseY; public readonly string kind; public readonly int seed;
        public Prop(float x, float z, string kind, int seed, float yaw = 0f, float baseY = 0f)
        { this.x = x; this.z = z; this.kind = kind; this.seed = seed; this.yaw = yaw; this.baseY = baseY; }
    }

    /// <summary>world.py: deterministic street plan, spatial queries and route finding. Coordinates are metres.</summary>
    public sealed class World
    {
        public const int SEED = 16071986;
        public static readonly int[] XS = BuildXs();
        public static readonly int[] ZS = BuildZs();
        public static readonly float WEST = XS[0] - 30, NORTH = ZS[ZS.Length - 1] + 27;
        public static readonly float MAP_LEFT = WEST - 22, MAP_TOP = NORTH + 24, MAP_RIGHT = 400;
        public static readonly int[] BRIDGES = { -192, 0, 192 };
        public static readonly Vector2 SPAWN = new Vector2(298.1f, -94f);
        public static readonly Vector2 PHONE = new Vector2(299.5f, -90.8f);
        public static readonly Vector2 SHOP = new Vector2(192.5f, 31f);
        public static readonly Vector2 GARAGE = new Vector2(-136f, -6f);
        public static readonly Vector2 HOME_DOOR = new Vector2(269.7f, -160f);
        public static readonly Vector2 HOME_DESK = new Vector2(261.7f, -159.5f);
        public static readonly Vector2 HOME_PARK = new Vector2(282.0f, -158f);
        public const float ROAD = 8.4f;

        static int[] BuildXs() { var l = new List<int>(); for (int x = -768; x < 65; x += 64) l.Add(x); l.Add(160); l.Add(224); l.Add(288); return l.ToArray(); }
        static int[] BuildZs() { var l = new List<int>(); for (int z = -448; z < 449; z += 64) l.Add(z); return l.ToArray(); }

        public readonly List<Vector2Int> nodes = new List<Vector2Int>();
        public readonly Dictionary<Vector2Int, List<Vector2Int>> links = new Dictionary<Vector2Int, List<Vector2Int>>();
        public readonly List<(Vector2Int a, Vector2Int b)> edges = new List<(Vector2Int, Vector2Int)>();
        public readonly List<Building> buildings = new List<Building>();
        public readonly List<Lot> lots = new List<Lot>();
        public readonly List<Prop> props = new List<Prop>();
        public readonly Dictionary<Vector2Int, List<Solid>> solid = new Dictionary<Vector2Int, List<Solid>>();
        public readonly Ramp[] ramps = { new Ramp(306, -138), new Ramp(-270, -228), new Ramp(46, 234), new Ramp(-434, 92) };
        readonly Dictionary<Vector2Int, List<int>> index = new Dictionary<Vector2Int, List<int>>();
        public readonly HashSet<int> broken = new HashSet<int>();
        public readonly List<Solid> cabinSolids = new List<Solid>();

        public World()
        {
            var rng = new PyRandom(SEED);
            foreach (int x in XS) foreach (int z in ZS) { var n = new Vector2Int(x, z); nodes.Add(n); links[n] = new List<Vector2Int>(); }
            for (int i = 0; i < XS.Length; i++)
                for (int j = 0; j < ZS.Length; j++)
                {
                    int x = XS[i], z = ZS[j];
                    if (j + 1 < ZS.Length) Edge(new Vector2Int(x, z), new Vector2Int(x, ZS[j + 1]));
                    if (i + 1 < XS.Length && (x != 64 || Array.IndexOf(BRIDGES, z) >= 0)) Edge(new Vector2Int(x, z), new Vector2Int(XS[i + 1], z));
                }
            Lots(rng);
            for (int i = 0; i < props.Count; i++)
            {
                var c = Cell(props[i].x, props[i].z);
                if (!index.TryGetValue(c, out var list)) index[c] = list = new List<int>();
                list.Add(i);
            }
        }

        void Edge(Vector2Int a, Vector2Int b) { edges.Add((a, b)); links[a].Add(b); links[b].Add(a); }

        public static Vector2Int Cell(float x, float z) => new Vector2Int(Mathx.Floor(x / 32.0), Mathx.Floor(z / 32.0));

        void AddBuilding(double x, double z, double w, double d, double h, string style, PyRandom rng, string sign = "")
        {
            int tone = rng.RandRange(6), seed = rng.RandRange(1 << 28);
            if (style == "hotel" && ((Math.Abs(x - 259) < 1 && Math.Abs(z + 160) < 1) || (x == 195 && z == 32))) return;
            if (style == "tower")
                h *= 1.13 + .45 * Math.Exp(-((x + 97) * (x + 97) + (z - 80) * (z - 80)) / 24000.0);
            else if (style == "shop" && w == 10 && Mathx.District((float)x, (float)z) == "Crown Financial" && seed % 7 != 0)
            { style = "tower"; h = 35 + (seed % 4400) / 100.0; }
            var b = new Building((float)x, (float)z, (float)w, (float)d, (float)h, style, tone, seed, sign);
            buildings.Add(b);
            IndexSolid(b);
        }

        public Solid Barrier(float x, float z, float width, float depth, float height, float bottom = 0f)
        {
            var s = new Solid(x, z, width, depth, height);
            if (bottom != 0f) { s.hasBottom = true; s.bottom = bottom; }
            IndexSolid(s);
            return s;
        }

        public Solid DoorBarrier(float x, float z, float width, float depth, float height, bool enabled)
        {
            var leaf = new Solid(x, z, width, depth, height) { enabled = enabled };
            IndexSolid(leaf);
            return leaf;
        }

        void IndexSolid(Solid s)
        {
            for (int i = Mathx.Floor((s.x - s.w / 2) / 32.0); i <= Mathx.Floor((s.x + s.w / 2) / 32.0); i++)
                for (int j = Mathx.Floor((s.z - s.d / 2) / 32.0); j <= Mathx.Floor((s.z + s.d / 2) / 32.0); j++)
                {
                    var k = new Vector2Int(i, j);
                    if (!solid.TryGetValue(k, out var list)) solid[k] = list = new List<Solid>();
                    list.Add(s);
                }
        }

        static readonly string[] HotelNames = { "SOLERA", "CORAL", "ORBIT", "LIDO", "MIRAGE", "VISTA", "LUNA", "AZURE", "PALMA", "SANDS" };

        void Lots(PyRandom rng)
        {
            for (int i = 0; i + 1 < XS.Length; i++)
            {
                int x0 = XS[i], x1 = XS[i + 1];
                if (x0 == 64) continue;
                for (int j = 0; j + 1 < ZS.Length; j++)
                {
                    int z0 = ZS[j], z1 = ZS[j + 1];
                    double x = (x0 + x1) / 2.0, z = (z0 + z1) / 2.0;
                    string zone = Mathx.District((float)x, (float)z);
                    string kind;
                    if (rng.Random() < .105) kind = "plaza";
                    else kind = zone switch
                    {
                        "Miramar Beach" => "hotel", "Crown Financial" => "tower", "Port Meridian" => "port",
                        "Salt Flats" => "outpost", "Calle Sol" => "shop", "Palmetto Gardens" => "villa",
                        _ => throw new InvalidOperationException("zone " + zone),
                    };
                    if (x0 == 224 && (z0 == -128 || z0 == -64 || z0 == 0)) kind = "hotel";
                    if ((i == 5 && j == 5) || (i == 1 && j == 8) || (i == 4 && j == 7)) kind = "park";
                    if (Sites.RETAIL_LOTS.Contains(new Vector2((float)x, (float)z))) kind = "retail";
                    if (Sites.IsStoryLot((float)x, (float)z)) kind = "story";
                    lots.Add(new Lot((float)x, (float)z, kind));
                    if (kind == "plaza" || kind == "park" || kind == "retail" || kind == "story") continue;
                    if (kind == "hotel")
                    {
                        string name = x0 == 224 && z0 == -64 ? "SOLERA" : HotelNames[(i * 3 + j) % HotelNames.Length];
                        int w = 28 + rng.RandRange(7); int d = 31 + rng.RandRange(6); double h = rng.Uniform(12, 26);
                        AddBuilding(x + 3, z, w, d, h, "hotel", rng, name);
                    }
                    else if (kind == "tower")
                    {
                        double w = rng.Uniform(18, 24), d = rng.Uniform(25, 37), h = rng.Uniform(28, 88);
                        AddBuilding(x - 7, z, w, d, h, "tower", rng);
                        int dz = rng.Choice(new[] { -8, 8 }); double h2 = rng.Uniform(8, 23);
                        AddBuilding(x + 13, z + dz, 10, 18, h2, "shop", rng);
                    }
                    else if (kind == "outpost")
                    {
                        AddBuilding(x - 3, z, 23, 17, rng.Uniform(4, 7), "shop", rng);
                        if (j % 3 == 0) AddBuilding(x + 13, z + 14, 9, 7, 4, "warehouse", rng);
                    }
                    else if (kind == "port")
                        AddBuilding(x, z, 33, 24, rng.Uniform(6, 11), "warehouse", rng);
                    else
                        foreach (int dz in new[] { -11, 11 })
                        {
                            double bx = x + rng.Uniform(-4, 4); double w = rng.Uniform(21, 33), d = rng.Uniform(10, 15), h = rng.Uniform(4, 10);
                            AddBuilding(bx, z + dz, w, d, h, kind, rng);
                        }
                }
            }
            // Slender eastern towers share the original lots and keep both sidewalks clear.
            var infill = new PyRandom(74109);
            foreach (var lot in lots)
            {
                if (lot.style != "tower") continue;
                Building east = null;
                foreach (var b in buildings) if (b.x == lot.x + 13 && Math.Abs(b.z - lot.z) == 8) { east = b; break; }
                if (east.seed % 5 == 0) continue;
                int dz = east.z > lot.z ? -12 : 12;
                double h = 28 + infill.Random() * 40;
                AddBuilding(lot.x + 14, lot.z + dz, 10, 12, h, "tower", infill);
            }
            string[] kinds = { "bin", "hydrant", "bench", "news" };
            foreach (int x in XS)
                foreach (int z in ZS)
                    foreach (int side in new[] { -1, 1 })
                    {
                        float px = x + side * 10.5f, pz = z + side * 15;
                        if (Water(px, pz)) continue;
                        props.Add(new Prop(px, pz, "lamp", rng.RandRange(99999)));
                        if (rng.Random() < .70)
                        {
                            string kind = rng.Choice(kinds); int seed = rng.RandRange(99999);
                            float pz2 = z + side * 21;
                            if (kind != "bench" && ZS[0] + 9 < pz2 && pz2 < ZS[ZS.Length - 1] - 9) props.Add(new Prop(px, pz2, kind, seed));
                        }
                    }
            foreach (var lot in lots)
            {
                if (lot.style != "park" && lot.style != "plaza") continue;
                foreach (int side in new[] { -1, 1 })
                {
                    float bx = lot.x + 5.2f * side, bz = lot.z + 9.5f * side;
                    if (!Wall(bx, bz, 1.5f)) props.Add(new Prop(bx, bz, "bench", rng.RandRange(99999), side * 90f, .112f));
                }
            }
            for (int z = (int)(-NORTH + 22); z < NORTH - 12; z += 27)
            {
                if (Math.Abs(z - 163) <= 7) continue;
                bool clear = true;
                foreach (var r in ramps) if (!(Math.Abs(z - r.z) > r.length * .5f + 2 || Math.Abs(313 - r.x) > r.width * .5f + 2)) { clear = false; break; }
                if (clear) props.Add(new Prop(313, z, "bench", rng.RandRange(99999), -90f, .099f));
            }
        }

        public Vector2Int Nearest(float x, float z)
        {
            int bx = XS[0], bz = ZS[0]; float best = float.MaxValue;
            foreach (int a in XS) { float d = Math.Abs(a - x); if (d < best) { best = d; bx = a; } }
            best = float.MaxValue;
            foreach (int a in ZS) { float d = Math.Abs(a - z); if (d < best) { best = d; bz = a; } }
            return new Vector2Int(bx, bz);
        }

        readonly Dictionary<(Vector2Int, Vector2Int), Vector2Int[]> routeCache = new Dictionary<(Vector2Int, Vector2Int), Vector2Int[]>();
        static double D(Vector2Int a, Vector2Int b) => Math.Sqrt((double)(a.x - b.x) * (a.x - b.x) + (double)(a.y - b.y) * (a.y - b.y));

        /// <summary>A* over the street graph (same priority order as the original heapq tuples).</summary>
        public Vector2Int[] Route(Vector2Int start, Vector2Int end)
        {
            if (start == end) return new[] { start };
            if (routeCache.TryGetValue((start, end), out var cached)) return cached;
            var heap = new List<(double f, double g, Vector2Int n)>();
            void Push((double f, double g, Vector2Int n) item)
            {
                heap.Add(item); int i = heap.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (Less(heap[i], heap[p])) { (heap[i], heap[p]) = (heap[p], heap[i]); i = p; } else break; }
            }
            (double f, double g, Vector2Int n) Pop()
            {
                var top = heap[0]; var last = heap[heap.Count - 1]; heap.RemoveAt(heap.Count - 1);
                if (heap.Count > 0)
                {
                    heap[0] = last; int i = 0;
                    while (true)
                    {
                        int l = 2 * i + 1, r = l + 1, m = i;
                        if (l < heap.Count && Less(heap[l], heap[m])) m = l;
                        if (r < heap.Count && Less(heap[r], heap[m])) m = r;
                        if (m == i) break;
                        (heap[i], heap[m]) = (heap[m], heap[i]); i = m;
                    }
                }
                return top;
            }
            var came = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var cost = new Dictionary<Vector2Int, double> { [start] = 0 };
            Push((0, 0, start));
            while (heap.Count > 0)
            {
                var (_, g, n) = Pop();
                if (n == end) break;
                if (g > cost[n]) continue;
                foreach (var m in links[n])
                {
                    double ng = g + D(n, m);
                    if (!cost.TryGetValue(m, out var old) || ng < old)
                    {
                        cost[m] = ng; came[m] = n;
                        Push((ng + D(m, end), ng, m));
                    }
                }
            }
            var path = new List<Vector2Int> { end };
            while (path[path.Count - 1] != start) path.Add(came[path[path.Count - 1]]);
            path.Reverse();
            var result = path.ToArray();
            if (routeCache.Count > 2048) routeCache.Clear();
            routeCache[(start, end)] = result;
            return result;
        }

        static bool Less((double f, double g, Vector2Int n) a, (double f, double g, Vector2Int n) b)
        {
            if (a.f != b.f) return a.f < b.f;
            if (a.g != b.g) return a.g < b.g;
            if (a.n.x != b.n.x) return a.n.x < b.n.x;
            return a.n.y < b.n.y;
        }

        public bool OnBridge(float x, float z)
        {
            if (x < 64 || x > 160) return false;
            float m = float.MaxValue; foreach (int b in BRIDGES) m = Math.Min(m, Math.Abs(z - b));
            return m < 10.1f;
        }

        public static float? PierHeight(float x, float z)
        {
            if (312.99f <= x && x <= 358.01f && 155.99f <= z && z <= 170.01f) return .82f * Mathx.Clamp((x - 313f) / 5f, 0f, 1f);
            return null;
        }

        public bool Water(float x, float z)
        {
            if (OnBridge(x, z) || PierHeight(x, z) != null) return false;
            return x < WEST || x > Mathx.Coast(z) || Math.Abs(z) > NORTH || (84 < x && x < 140);
        }

        public float Ground(float x, float z)
        {
            var deck = PierHeight(x, z);
            if (deck != null) return deck.Value;
            if (OnBridge(x, z)) { double s = Math.Sin(Math.PI * (x - 64) / 96); return (float)(3.8 * s * s); }
            foreach (var r in ramps)
                if (Math.Abs(x - r.x) <= r.width / 2 && Math.Abs(z - r.z) <= r.length / 2)
                    return .12f + r.height * ((z - r.z) / r.length + .5f);
            if (Water(x, z)) return -.92f;
            if (x > 314) return -.65f * Mathx.Clamp((x - 314) / (Mathx.Coast(z) - 314), 0f, 1f);
            return 0f;
        }

        readonly HashSet<Solid> seenScratch = new HashSet<Solid>();
        public List<Solid> NearbyBuildings(float x, float z, float radius, List<Solid> into = null)
        {
            into ??= new List<Solid>();
            into.Clear();
            if (Math.Abs(x - 337) < radius + 11 && Math.Abs(z - 163) < radius + 2)
                foreach (var cabin in cabinSolids)
                    if (Math.Abs(cabin.x - x) < radius + cabin.w / 2 && Math.Abs(cabin.z - z) < radius + cabin.d / 2) into.Add(cabin);
            seenScratch.Clear();
            for (int a = Mathx.Floor((x - radius) / 32.0); a <= Mathx.Floor((x + radius) / 32.0); a++)
                for (int b = Mathx.Floor((z - radius) / 32.0); b <= Mathx.Floor((z + radius) / 32.0); b++)
                    if (solid.TryGetValue(new Vector2Int(a, b), out var list))
                        foreach (var o in list)
                            if (seenScratch.Add(o) && o.enabled) into.Add(o);
            return into;
        }

        readonly List<Solid> wallScratch = new List<Solid>();
        public bool Wall(float x, float z, float radius = 0.4f, float y = 0f)
        {
            foreach (var b in NearbyBuildings(x, z, radius, wallScratch))
            {
                float bottom = b.hasBottom ? b.bottom : -100f;
                if (Math.Abs(x - b.x) < b.w / 2 + radius && Math.Abs(z - b.z) < b.d / 2 + radius && bottom - .22f < y && y < b.h + .25f) return true;
            }
            return false;
        }

        /// <summary>Unbroken prop indices within radius (prop_ids). Returns -1 when none.</summary>
        public int FirstProp(float x, float z, float radius)
        {
            for (int a = Mathx.Floor((x - radius) / 32.0); a <= Mathx.Floor((x + radius) / 32.0); a++)
                for (int b = Mathx.Floor((z - radius) / 32.0); b <= Mathx.Floor((z + radius) / 32.0); b++)
                    if (index.TryGetValue(new Vector2Int(a, b), out var list))
                        foreach (int i in list)
                        {
                            var p = props[i];
                            if (!broken.Contains(i) && (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) <= radius * radius) return i;
                        }
            return -1;
        }

        public IEnumerable<int> PropIds(float x, float z, float radius)
        {
            for (int a = Mathx.Floor((x - radius) / 32.0); a <= Mathx.Floor((x + radius) / 32.0); a++)
                for (int b = Mathx.Floor((z - radius) / 32.0); b <= Mathx.Floor((z + radius) / 32.0); b++)
                    if (index.TryGetValue(new Vector2Int(a, b), out var list))
                        foreach (int i in list)
                        {
                            var p = props[i];
                            if (!broken.Contains(i) && (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) <= radius * radius) yield return i;
                        }
        }

        readonly List<Solid> traceScratch = new List<Solid>();
        /// <summary>First ray intersection with a solid building or terrain, in metres.</summary>
        public float Trace(Vector3 origin, Vector3 unit, float reach)
        {
            float ox = origin.x, oy = origin.y, oz = origin.z, dx = unit.x, dy = unit.y, dz = unit.z;
            float best = reach;
            foreach (var b in NearbyBuildings(ox + dx * reach / 2, oz + dz * reach / 2, Math.Max(Math.Abs(dx), Math.Abs(dz)) * reach / 2 + 1, traceScratch))
            {
                float lo = 0f, hi = best;
                bool miss = false;
                for (int axis = 0; axis < 3; axis++)
                {
                    float start, vel, low, high;
                    if (axis == 0) { start = ox; vel = dx; low = b.x - b.w / 2; high = b.x + b.w / 2; }
                    else if (axis == 1) { start = oy; vel = dy; low = b.hasBottom ? b.bottom : 0f; high = b.h; }
                    else { start = oz; vel = dz; low = b.z - b.d / 2; high = b.z + b.d / 2; }
                    if (Math.Abs(vel) < 1e-7f)
                    {
                        if (!(low <= start && start <= high)) { hi = -1; miss = true; break; }
                    }
                    else
                    {
                        float u = (low - start) / vel, v = (high - start) / vel;
                        lo = Math.Max(lo, Math.Min(u, v)); hi = Math.Min(hi, Math.Max(u, v));
                        if (lo > hi) break;
                    }
                }
                if (!miss && lo <= hi) best = Math.Min(best, lo);
            }
            if (dy < -.002f)
            {
                float t = 0f;
                while (t < best)
                {
                    if (oy + dy * t <= Ground(ox + dx * t, oz + dz * t) + .05f) { best = t; break; }
                    t += Math.Max(.32f, Math.Min(3f, (oy + dy * t + 1) * .5f));
                }
            }
            return best;
        }
    }
}
