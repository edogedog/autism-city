using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    public sealed class PierWheel
    {
        public GameObject rotor; public List<GameObject> cabins;
    }

    /// <summary>pier.py: Palma Pier, its boarding platform, rotating observation wheel and two concessions.</summary>
    public sealed class Pier
    {
        public static readonly Vector2 GATE = new Vector2(337f, 159.0f);
        public static readonly Vector3 CENTER = new Vector3(337f, 11.53f, 163f);
        public const float RADIUS = 8.85f, DECK = .82f, LAP = 33f;
        public static readonly Vector2[] STANDS = { new Vector2(324.1f, 167.25f), new Vector2(349.1f, 167.25f) };
        public const int COUNT = 12;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        public static PierWheel Dress(CityView city)
        {
            var w = city.world; var m = city.At(336, 163); var prints = new Prints(); var glass = new Batch();
            void rail(Vector3 a, Vector3 b) => m.Tube(a, b, .068f, .068f, "bde2d3", METAL, 7);
            void boxSolid(float x, float y, float z, float sx, float sy, float sz, Tint ink) { m.Box(x, y, z, sx, sy, sz, ink); w.Barrier(x, z, sx, sz, y + sy / 2); }
            // The west end meets the promenade. Every plank follows the walking surface.
            string[] planks = { "b99070", "c59b76", "b4896f", "c7a782" };
            for (int j = 0; j < 90; j++)
            {
                float x = 313f + (j + .5f) * .50f;
                float y0 = World.PierHeight(x - .25f, 163).Value, y1 = World.PierHeight(x + .25f, 163).Value;
                m.Quad(V(x - .248f, y0, 156), V(x + .248f, y1, 156), V(x + .248f, y1, 170), V(x - .248f, y0, 170), planks[j % 4], BRICK, null, V(0, 1, 0));
            }
            foreach (float z in new[] { 156f, 170f })
            {
                for (int j = 0; j < 11; j++)
                {
                    float x = 318f + j * 3.9f;
                    m.Box(x, .42f, z, .21f, 2.92f, .21f, "897663", BRICK);
                }
                foreach (float y in new[] { 1.31f, 1.90f }) rail(V(318, y, z), V(357.8f, y, z));
                w.Barrier(337.9f, z, 39.8f, .16f, 1.90f);
            }
            foreach (float y in new[] { 1.31f, 1.90f }) rail(V(357.8f, y, 156f), V(357.8f, y, 170f));
            w.Barrier(357.8f, 163f, .17f, 14f, 1.9f);
            foreach (float z in new[] { 161.45f, 164.6f })
            {
                foreach (int sign in new[] { -1, 1 })
                {
                    float x = CENTER.x + 4.8f * sign;
                    m.Tube(V(x, DECK, z), V(CENTER.x, CENTER.y, z), .285f, .20f, "517e86", METAL, 9);
                    boxSolid(x, DECK + .15f, z, .88f, .30f, .86f, "658889");
                    // A narrow collision envelope follows each sloping support at walking height.
                    w.Barrier(x - .28f * sign, z, .78f, .57f, 2.7f);
                }
                if (z > 163) { rail(V(332.8f, 2.1f, z), V(341.2f, 2.1f, z)); w.Barrier(337f, z, 8.8f, .17f, 2.1f); }
                else rail(V(334.1f, 5.1f, z), V(339.9f, 5.1f, z));
            }
            m.Tube(V(337, 11.53f, 160.9f), V(337, 11.53f, 165.2f), .48f, .48f, "e5b871", METAL, 12);
            // Separate boarding lane from the footprint of the turning wheel.
            foreach (var (x0, x1) in new[] { (327.1f, 335.55f), (338.65f, 346.9f) })
            {
                foreach (float x in new[] { x0, x1 }) m.Box(x, 1.39f, 160.8f, .12f, 1.15f, .12f, "467379", METAL);
                rail(V(x0, 1.92f, 160.8f), V(x1, 1.92f, 160.8f)); w.Barrier((x0 + x1) / 2, 160.8f, x1 - x0, .13f, 1.94f);
            }
            foreach (float x in new[] { 334.95f, 339.05f })
            {
                m.Box(x, 2.21f, 159.5f, .17f, 2.84f, .17f, "5e8990", METAL); w.Barrier(x, 159.5f, .23f, .23f, 3.6f);
            }
            m.Box(337, 3.59f, 159.5f, 4.48f, .84f, .25f, "28475a", METAL);
            int label = prints.Image(ShopArt.SignCard("PALMA WHEEL", "BOARD HERE   /   FREE RIDE", "#163e4c", "#fff2cc", "#f4ab87"), 75);
            prints.Face(label, V(337, 3.59f, 159.36f), 4.37f, .75f, new Vector2(0, -1));
            prints.Face(label, V(337, 3.59f, 159.65f), 4.37f, .75f, new Vector2(0, 1));
            // Stalls face south onto the pedestrian aisle.
            for (int i = 0; i < STANDS.Length; i++)
            {
                float x = STANDS[i].x, z = STANDS[i].y;
                string tint = i == 0 ? "bc5559" : "3b888a"; const string cream = "f4d9a3";
                boxSolid(x, 1.32f, z, 3.42f, 1.0f, 1.58f, tint);
                m.Box(x, 1.85f, z, 3.62f, .095f, 1.72f, cream);
                foreach (int side in new[] { -1, 1 })
                    foreach (int end in new[] { -1, 1 }) m.Box(x + side * 1.60f, 2.43f, z + end * .69f, .077f, 1.25f, .077f, "bd9a71", METAL);
                for (int j = 0; j < 10; j++)
                {
                    float xx = x - 1.82f + j * .404f;
                    m.Box(xx, 3.03f, z, .404f, .18f, 2.1f, j % 2 != 0 ? cream : tint);
                    m.Box(xx, 2.89f, z - 1.03f, .40f, .20f, .055f, j % 2 != 0 ? cream : tint);
                }
                m.Box(x, 3.45f, z, 3.12f, .74f, .18f, i == 0 ? "744637" : "285857");
                int popcorn = prints.Image(ShopArt.SignCard("POPCORN", "$3  /  FRESHLY POPPED", i == 0 ? "#67372f" : "#255657", "#fff2cc", "#ffcf77"), 52);
                prints.Face(popcorn, V(x, 3.45f, z - .103f), 3.04f, .67f, new Vector2(0, -1));
                m.Box(x - .77f, 1.95f, z - .11f, .88f, .12f, .67f, "ac5652", METAL);
                m.Box(x - .77f, 2.57f, z - .11f, .91f, .12f, .70f, "deba76", METAL);
                glass.Box(x - .77f, 2.26f, z - .11f, .82f, .53f, .58f, "c9e6d8", GLASS);
                string[] kernels = { "f9d28b", "ffe9ad", "e9bd73" };
                for (int a = 0; a < 7; a++)
                    for (int b = 0; b < 4; b++)
                        m.Box(x - 1.10f + a * .106f, (float)(2.07 + .035 * Math.Sin(3 * a + b)), z - .32f + b * .12f, .116f, .136f, .125f, kernels[(a + b) % 3]);
                for (int j = 0; j < 4; j++)
                {
                    float xx = x + .21f + .20f * j;
                    m.Tube(V(xx, 1.90f, z - .38f), V(xx, 2.19f, z - .38f), .074f, .113f, j % 2 != 0 ? cream : tint, PAINT, 8);
                    for (int a = 0; a < 5; a++)
                    {
                        double angle = a * 2.4;
                        m.Box((float)(xx + .058 * Math.Sin(angle)), 2.19f + .016f * (a % 2), (float)(z - .38 + .054 * Math.Cos(angle)), .061f, .051f, .056f, "e2bd78");
                    }
                }
            }
            prints.Finish(city.root, "Palma Pier signs"); ShopArt.Glazed(glass, city.root, "popcorn warmers");
            var rotor = Geo.Node("Palma wheel axle", city.root); rotor.SetPos(CENTER);
            var rim = new Batch();
            for (int i = 0; i < COUNT * 4; i++)
            {
                double a = i * Math.PI * 2 / (COUNT * 4), b = (i + 1) * Math.PI * 2 / (COUNT * 4);
                Vector3 point(double t, double r, double z) => V(r * Math.Sin(t), -r * Math.Cos(t), z);
                foreach (float side in new[] { -.87f, .87f })
                {
                    foreach (var (r, tint) in new[] { (RADIUS, "f596ab"), (RADIUS - .46f, "70ddd4") })
                        rim.Tube(point(a, r, side), point(b, r, side), .078f, .078f, tint, NEON, 5, false);
                    if (i % 2 == 0) rim.Tube(point(a, .43, side * .39), point(a, RADIUS, side), .059f, .05f, "d8ccc2", METAL, 5, false);
                    rim.Tube(point(a, RADIUS, side), point(b, RADIUS - .46, side), .04f, .04f, "d4b99b", METAL, 4, false);
                }
                if (i % 4 == 0) rim.Tube(point(a, RADIUS, -1.09), point(a, RADIUS, 1.09), .07f, .07f, "e4bf88", METAL, 6);
            }
            Geo.Spawn(rim, "wheel rims and spokes", rotor.transform);
            var cabins = new List<GameObject>();
            string[] hues = { "db7375", "58a7a1", "d7a15b", "88a8b9" };
            for (int i = 0; i < COUNT; i++)
            {
                var mesh = new Batch(); string hue = hues[i % 4];
                mesh.Box(0, -1.65f, 0, 1.65f, .16f, 1.50f, hue);
                foreach (float x in new[] { -.79f, .79f })
                {
                    mesh.Box(x, -1.31f, 0, .10f, .57f, 1.49f, hue);
                    foreach (float z in new[] { -.62f, .62f }) mesh.Tube(V(x, -1.48f, z), V(x, -.23f, z), .044f, .044f, "d4d1ba", METAL, 6);
                }
                mesh.Box(0, -1.32f, .68f, 1.63f, .54f, .11f, hue);
                mesh.Box(0, -1.35f, .30f, 1.43f, .15f, .55f, "d5b68b");
                mesh.Box(0, -1.02f, -.67f, 1.56f, .081f, .08f, "dfd6b6", METAL);
                mesh.Box(0, -.27f, 0, 1.78f, .13f, 1.64f, hue);
                mesh.Tube(V(0, -.26f, 0), V(0, .05f, 0), .07f, .08f, "9a8271", METAL, 7);
                cabins.Add(Geo.Spawn(mesh, $"upright gondola {i:00}", city.root));
            }
            return new PierWheel { rotor = rotor, cabins = cabins };
        }

        // ---- runtime (pier.Pier) ----
        readonly County g;
        public readonly GameObject rotor;
        public readonly List<GameObject> cabins;
        public float angle;
        public int? seat;
        public float travel, boardTime; public double buyAfter;
        public Vector3 startPos;
        public readonly List<Solid> solids = new List<Solid>();
        public readonly List<Pedestrian> vendors = new List<Pedestrian>();

        public Pier(County g)
        {
            this.g = g; rotor = g.city.wheel.rotor; cabins = g.city.wheel.cabins; angle = 0; seat = null;
            travel = boardTime = 0; buyAfter = 0; startPos = Vector3.zero;
            foreach (var _ in cabins) solids.Add(new Solid(0, 163, 1.56f, 1.45f, 0) { hasBottom = true, bottom = 0 });
            g.world.cabinSolids.Clear(); g.world.cabinSolids.AddRange(solids);
            UpdateWheel();
            for (int i = 0; i < STANDS.Length; i++) vendors.Add(g.population.Ped(STANDS[i].x, STANDS[i].y + 1.33f, "vendor", 9 + i));
        }

        public bool Riding => seat.HasValue;

        public void UpdateWheel()
        {
            var q = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, Vector3.forward); rotor.transform.localRotation = q;
            for (int i = 0; i < cabins.Count; i++)
            {
                var c = cabins[i]; var s = solids[i];
                double a = i * Math.PI * 2 / COUNT;
                var off = q * V(RADIUS * Math.Sin(a), -RADIUS * Math.Cos(a), 0);
                var p = CENTER + off; c.SetPos(p);
                s.x = p.x; s.z = p.z; s.bottom = p.y - 1.74f; s.h = p.y - .25f;
            }
        }

        public void ClearPlatform()
        {
            if (g.car != null || g.down != null || Mathf.Abs(g.pz - CENTER.z) > 1.3f || Mathf.Abs(g.px - CENTER.x) > 11) return;
            foreach (var cabin in solids)
            {
                if (g.py + 1.67f < cabin.bottom || g.py + .15f > cabin.h) continue;
                float width = cabin.w * .5f + .38f, depth = cabin.d * .5f + .38f;
                if (Mathf.Abs(g.px - cabin.x) >= width || Mathf.Abs(g.pz - cabin.z) >= depth) continue;
                var exits = new[] { new Vector2(cabin.x - width - .02f, g.pz), new Vector2(cabin.x + width + .02f, g.pz),
                                    new Vector2(g.px, cabin.z - depth - .02f), new Vector2(g.px, cabin.z + depth + .02f) };
                foreach (var e in exits.OrderBy(pt => Mathx.Dist(pt, g.pos)))
                    if (!g.world.Wall(e.x, e.y, .35f, g.py + .5f)) { g.px = e.x; g.pz = e.y; break; }
            }
        }

        public int? NearStand()
        {
            for (int i = 0; i < STANDS.Length; i++)
                if (Mathf.Abs(g.px - STANDS[i].x) < 2.4f && -3.0f < g.pz - STANDS[i].y && g.pz - STANDS[i].y < -.64f) return i;
            return null;
        }

        public int? Boardable()
        {
            if (g.car != null || g.down != null || g.respawnTime != 0 || g.entry.target != null || Mathf.Abs(g.py - DECK) > 1.25f) return null;
            float best = float.MaxValue; int bestI = -1;
            for (int i = 0; i < cabins.Count; i++)
            {
                var c = cabins[i].GetPos();
                float floor = c.y - 1.73f;
                float distance = Mathx.Dist(g.pos, new Vector2(c.x, c.z));
                if (-.15f < floor - DECK && floor - DECK < 2.25f && distance <= 3.45f)
                {
                    float key = distance + .35f * Mathf.Abs(floor - g.py);
                    if (key < best) { best = key; bestI = i; }
                }
            }
            if (bestI >= 0) return bestI;
            if (Mathx.Dist(g.pos, GATE) <= 3.35f)
            {
                int low = 0;
                for (int i = 1; i < COUNT; i++) if (cabins[i].GetPos().y < cabins[low].GetPos().y) low = i;
                return low;
            }
            return null;
        }

        public string Prompt()
        {
            if (Riding) return "Palma Wheel  /  E  End ride at the gate";
            if (g.car != null) return "";
            if (Boardable().HasValue) return "E  Sit in gondola  /  Free ride";
            var stand = NearStand();
            if (stand.HasValue)
            {
                if (vendors[stand.Value].hands > .1f) return "Lower your weapon to buy popcorn";
                return Available(stand.Value) ? "E  Buy popcorn  /  $3" : "Popcorn stand unattended";
            }
            return "";
        }

        public bool Available(int i)
        {
            var p = vendors[i];
            return !p.dead && p.ragdoll == null && p.panic == 0 && !p.fighting && p.hands < .1f && Mathx.Dist(new Vector2(p.x, p.z), STANDS[i]) < 2.7f;
        }

        public bool ReactToAim()
        {
            if (!g.aimDown || Riding) return false;
            for (int i = 0; i < vendors.Count; i++)
            {
                var p = vendors[i];
                if (!ShopArt.AimedAt(g, p, 18f)) continue;
                if (g.clock >= p.surrenderUntil)
                {
                    g.Say(p, i == 0 ? "vendor_help" : "vendor_help_low");
                    p.hands = Mathf.Max(.28f, p.hands);
                }
                p.surrenderUntil = g.clock + 2.6;
                return true;
            }
            return false;
        }

        public bool Interact()
        {
            if (Riding) { Leave(); return true; }
            if (g.car != null) return false;
            var s = Boardable();
            if (s.HasValue)
            {
                seat = s;
                travel = boardTime = 0; startPos = new Vector3(g.px, g.py, g.pz);
                g.attackDown = g.aimDown = g.aiming = false; g.combat.CancelPunch();
                g.camYaw = 35; g.camPitch = -5; g.Notice("Palma Wheel  /  Press E to leave your seat", 2.2f); g.MakePrompt();
                return true;
            }
            var stand = NearStand();
            if (!stand.HasValue) return false;
            if (!Available(stand.Value)) { g.Notice(vendors[stand.Value].hands > .1f ? "The attendant is frightened" : "Stand unattended", 1.5f); return true; }
            if (g.clock < buyAfter) return true;
            buyAfter = g.clock + .75;
            if (g.cash < 3) { g.Notice("Popcorn costs $3", 1.6f); return true; }
            g.provisions.Eat("popcorn"); return true;
        }

        public void Leave()
        {
            if (!Riding) return;
            seat = null; g.px = GATE.x; g.pz = GATE.y; g.py = DECK; g.velocityY = 0; g.grounded = true;
            g.camYaw = g.yaw = 180; g.camPitch = -9; g.rig.anchor = null; g.PosePlayer(); g.MakePrompt();
        }

        public void Tick(float dt)
        {
            if (Mathx.Dist(g.pos, GATE) > 165 && !Riding) return;
            if (Riding && boardTime < .68f) boardTime = Mathf.Min(.68f, boardTime + dt);
            else
            {
                float delta = dt * Mathf.PI * 2 / LAP; angle = Mathx.PyMod(angle + delta, Mathf.PI * 2);
                if (Riding) travel += delta;
            }
            UpdateWheel();
            if (!Riding)
            {
                ReactToAim();
                for (int i = 0; i < vendors.Count; i++)
                {
                    var p = vendors[i];
                    if (p.dead && p.downTime > 35 && Mathx.Dist(g.pos, STANDS[i]) > 52)
                    {
                        if (p.ragdoll != null) p.ragdoll.Remove();
                        p.view.node.Remove(); g.population.peds.Remove(p);
                        vendors[i] = g.population.Ped(STANDS[i].x, STANDS[i].y + 1.33f, "vendor", 9 + i);
                    }
                }
                ClearPlatform(); return;
            }
            if (g.respawnTime != 0 || g.down != null) { Leave(); return; }
            var cabin = cabins[seat.Value].GetPos(); float t = boardTime / .68f, blend = t * t * (3 - 2 * t);
            var seatPos = new Vector3(cabin.x, cabin.y - 1.92f, cabin.z + .06f);
            g.px = startPos.x + (seatPos.x - startPos.x) * blend; g.py = startPos.y + (seatPos.y - startPos.y) * blend; g.pz = startPos.z + (seatPos.z - startPos.z) * blend;
            g.grounded = true; g.velocityY = 0; g.yaw = 180; g.moving = 0;
            g.player.Pose(g.px, g.py, g.pz, g.yaw, 0f, 0f, seat: blend);
        }

        public (Vector3 eye, Vector3 dest) Camera()
        {
            float a = g.camYaw * Mathf.Deg2Rad, pitch = g.camPitch * Mathf.Deg2Rad;
            var dest = new Vector3(g.px, g.py + 1.10f, g.pz);
            var eye = new Vector3(g.px - 9.2f * Mathf.Sin(a) * Mathf.Cos(pitch), Mathf.Max(2.27f, dest.y + 2.2f - 8 * Mathf.Sin(pitch)), g.pz - 9.2f * Mathf.Cos(a) * Mathf.Cos(pitch));
            return (eye, dest);
        }
    }
}
