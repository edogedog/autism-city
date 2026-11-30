using System.Collections.Generic;
using SundownCounty.CameraSystem;
using SundownCounty.Cinematics;
using SundownCounty.Combat;
using SundownCounty.Core;
using SundownCounty.Economy;
using SundownCounty.Missions;
using SundownCounty.NPC;
using SundownCounty.World;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>
    /// Story content: Don Culo's flat (carved into the Sunset Palms north wing behind door 28), the Don Culo intro
    /// cutscene (Timeline: owner's audio + 6 Cinemachine shots, keyed actor performances) and mission 1 objects.
    /// </summary>
    public static partial class SundownWorldBuilder
    {
        // Don Culo's flat (world space, inside the north wing x −88..−32, z 66..78).
        const float FlatMinX = -86.6f, FlatMaxX = -71.4f, FlatMinZ = 66.12f, FlatMaxZ = 76.9f, FlatH = 3.05f;
        const float DoorX = -79f, DoorZ = 65.9f;
        public const string DonCuloTimelinePath = "Assets/_Project/Data/Cutscene_DonCulo.playable";
        public const float CutsceneEnd = 27.4f;
        static Transform doorHingeRef;

        // ================================================================ flat
        static void BuildDonCuloFlat()
        {
            var complex = GameObject.Find("YellowApartmentComplex").transform;
            var north = GameObject.Find("NorthWing").transform;
            var carvedGroup = Group("NorthWingCarved", complex).transform;
            // 1) hollow out the flat, 2) cut the doorway through the front skin and trims.
            var cavity = new Bounds(); cavity.SetMinMax(new Vector3(FlatMinX, Curb, FlatMinZ), new Vector3(FlatMaxX, Curb + FlatH, FlatMaxZ));
            var doorway = new Bounds(); doorway.SetMinMax(new Vector3(DoorX - 0.62f, Curb, 65.3f), new Vector3(DoorX + 0.62f, Curb + 2.25f, 66.3f));
            foreach (var hole in new[] { cavity, doorway })
            {
                Carve(north, hole, carvedGroup);
                Carve(carvedGroup, hole, carvedGroup);
            }

            // Replace the plain door slab with a hinged green door (storyboard: green door, number 28).
            var oldDoor = GameObject.Find("Door_28_DonCulo");
            if (oldDoor) Object.DestroyImmediate(oldDoor);
            var hinge = Group("Door28_Hinge", complex, new Vector3(DoorX + 0.61f, Curb, DoorZ)).transform;
            var green = Mat("DoorGreen", new Color(0.12f, 0.45f, 0.2f), 0.45f);
            Box("Door28", hinge, new Vector3(-0.61f, 1.13f, 0), new Vector3(1.22f, 2.26f, 0.08f), green, true);
            Box("Door28_PanelA", hinge, new Vector3(-0.61f, 1.55f, -0.045f), new Vector3(0.8f, 0.7f, 0.02f), Mat("DoorGreenDark", new Color(0.08f, 0.33f, 0.15f), 0.4f), false);
            Box("Door28_PanelB", hinge, new Vector3(-0.61f, 0.6f, -0.045f), new Vector3(0.8f, 0.7f, 0.02f), Mat("DoorGreenDark", new Color(0.08f, 0.33f, 0.15f), 0.4f), false);
            Prim(PrimitiveType.Sphere, "Knob", hinge, new Vector3(-1.1f, 1.0f, -0.07f), Vector3.one * 0.07f, Mat("Brass", new Color(0.85f, 0.65f, 0.25f), 0.85f, 1f));
            doorHingeRef = hinge;
            MarkStatic(carvedGroup.gameObject);

            BuildFlatInterior(complex);
        }

        /// <summary>Subtract an axis-aligned hole from every cube under <paramref name="root"/> (boxes stay axis-aligned).</summary>
        static void Carve(Transform root, Bounds hole, Transform piecesParent)
        {
            var targets = new List<MeshFilter>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && mf.sharedMesh.name == "Cube") targets.Add(mf);
            foreach (var mf in targets)
            {
                var r = mf.GetComponent<Renderer>();
                Bounds b = r.bounds;
                if (!b.Intersects(hole)) continue;
                Vector3 ov = Vector3.Min(b.max, hole.max) - Vector3.Max(b.min, hole.min);
                if (ov.x <= 0.001f || ov.y <= 0.001f || ov.z <= 0.001f) continue;
                bool hadCollider = mf.GetComponent<Collider>();
                var mat = r.sharedMaterial;
                foreach (var piece in Subtract(b, hole))
                {
                    Vector3 size = piece.size;
                    if (size.x < 0.005f || size.y < 0.005f || size.z < 0.005f) continue;
                    Box(mf.name + "_c", piecesParent, piece.center - piecesParent.position, size, mat, hadCollider);
                }
                Object.DestroyImmediate(mf.gameObject);
            }
        }

        static IEnumerable<Bounds> Subtract(Bounds b, Bounds h)
        {
            Vector3 bmin = b.min, bmax = b.max, hmin = h.min, hmax = h.max;
            Bounds Mk(Vector3 mn, Vector3 mx) { var o = new Bounds(); o.SetMinMax(mn, mx); return o; }
            if (bmin.x < hmin.x) yield return Mk(bmin, new Vector3(hmin.x, bmax.y, bmax.z));
            if (bmax.x > hmax.x) yield return Mk(new Vector3(hmax.x, bmin.y, bmin.z), bmax);
            float x0 = Mathf.Max(bmin.x, hmin.x), x1 = Mathf.Min(bmax.x, hmax.x);
            if (bmin.y < hmin.y) yield return Mk(new Vector3(x0, bmin.y, bmin.z), new Vector3(x1, hmin.y, bmax.z));
            if (bmax.y > hmax.y) yield return Mk(new Vector3(x0, hmax.y, bmin.z), new Vector3(x1, bmax.y, bmax.z));
            float y0 = Mathf.Max(bmin.y, hmin.y), y1 = Mathf.Min(bmax.y, hmax.y);
            if (bmin.z < hmin.z) yield return Mk(new Vector3(x0, y0, bmin.z), new Vector3(x1, y1, hmin.z));
            if (bmax.z > hmax.z) yield return Mk(new Vector3(x0, y0, hmax.z), new Vector3(x1, y1, bmax.z));
        }

        static void BuildFlatInterior(Transform complex)
        {
            var t = Group("DonCuloFlat", complex).transform;
            float cx = (FlatMinX + FlatMaxX) / 2, cz = (FlatMinZ + FlatMaxZ) / 2 + 0.05f;
            float w = FlatMaxX - FlatMinX - 0.1f, d = FlatMaxZ - FlatMinZ - 0.1f, h = FlatH;
            var red = Mat("FlatRedWall", new Color(0.62f, 0.09f, 0.07f), 0.18f);
            var wood = Mat("FlatWoodPanel", new Color(0.32f, 0.18f, 0.09f), 0.35f);
            var tile = Mat("FlatTerracotta", new Color(0.66f, 0.38f, 0.24f), 0.3f);
            var ceiling = Mat("FlatCeiling", new Color(0.86f, 0.82f, 0.72f), 0.1f);
            float y0 = Curb;

            // Shell (no colliders — the flat is only visited in the cutscene).
            Box("Floor", t, new Vector3(cx, y0 + 0.01f, cz), new Vector3(w, 0.02f, d), tile, false);
            Box("Ceiling", t, new Vector3(cx, y0 + h - 0.02f, cz), new Vector3(w, 0.04f, d), ceiling, false);
            Box("WallBack", t, new Vector3(cx, y0 + h / 2, FlatMaxZ - 0.1f), new Vector3(w, h, 0.1f), red, false);
            Box("WallLeft", t, new Vector3(FlatMinX + 0.06f, y0 + h / 2, cz), new Vector3(0.1f, h, d), red, false);
            Box("WallRight", t, new Vector3(FlatMaxX - 0.06f, y0 + h / 2, cz), new Vector3(0.1f, h, d), red, false);
            float fz = 66.2f, gapL = DoorX - 0.6f, gapR = DoorX + 0.6f;
            Box("WallFrontL", t, new Vector3((FlatMinX + gapL) / 2, y0 + h / 2, fz), new Vector3(gapL - FlatMinX, h, 0.1f), red, false);
            Box("WallFrontR", t, new Vector3((gapR + FlatMaxX) / 2, y0 + h / 2, fz), new Vector3(FlatMaxX - gapR, h, 0.1f), red, false);
            Box("WallFrontLintel", t, new Vector3(DoorX, y0 + 2.25f + (h - 2.25f) / 2, fz), new Vector3(1.2f, h - 2.25f, 0.1f), red, false);
            // 80s dark wood wainscot + trim.
            Box("WainscotBack", t, new Vector3(cx, y0 + 0.45f, FlatMaxZ - 0.16f), new Vector3(w, 0.9f, 0.02f), wood, false);
            Box("WainscotLeft", t, new Vector3(FlatMinX + 0.12f, y0 + 0.45f, cz), new Vector3(0.02f, 0.9f, d), wood, false);
            Box("WainscotRight", t, new Vector3(FlatMaxX - 0.12f, y0 + 0.45f, cz), new Vector3(0.02f, 0.9f, d), wood, false);
            Box("CrownBack", t, new Vector3(cx, y0 + h - 0.1f, FlatMaxZ - 0.16f), new Vector3(w, 0.08f, 0.04f), wood, false);

            // Green carpet (TV room) — filthy.
            var carpet = Mat("CarpetGreen", new Color(0.12f, 0.34f, 0.12f), 0.05f);
            Box("CarpetGreen", t, new Vector3(-81.0f, y0 + 0.025f, 72.0f), new Vector3(9.2f, 0.012f, 7.0f), carpet, false);
            var dirt = Mat("CarpetDirt", new Color(0.18f, 0.13f, 0.07f), 0.05f);
            var dirt2 = Mat("CarpetDirtDark", new Color(0.09f, 0.07f, 0.04f), 0.05f);
            var blood = Mat("BloodStain", new Color(0.32f, 0.02f, 0.02f), 0.5f);
            var rng = new System.Random(28);
            float RR(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            for (int i = 0; i < 22; i++)
                Box("Dirt", t, new Vector3(RR(-85.2f, -76.8f), y0 + 0.033f, RR(68.8f, 75.3f)), new Vector3(RR(0.25f, 1.1f), 0.004f, RR(0.2f, 0.9f)), i % 3 == 0 ? dirt2 : dirt, false, RR(0, 360));
            for (int i = 0; i < 7; i++)
                Prim(PrimitiveType.Cylinder, "BloodSplat", t, new Vector3(RR(-84.5f, -77.5f), y0 + 0.036f, RR(69.2f, 75f)), new Vector3(RR(0.15f, 0.6f), 0.002f, RR(0.12f, 0.5f)), blood);
            Box("BloodSmear", t, new Vector3(-79.6f, y0 + 0.036f, 70.6f), new Vector3(0.25f, 0.003f, 1.6f), blood, false, 32f);
            Box("BloodWall", t, new Vector3(-73.5f, y0 + 1.1f, FlatMaxZ - 0.17f), new Vector3(0.6f, 0.4f, 0.01f), blood, false);

            // Trash bags everywhere + junk.
            var bag = Mat("TrashBag", new Color(0.03f, 0.03f, 0.035f), 0.75f);
            var tie = Mat("TrashTie", new Color(0.8f, 0.7f, 0.1f), 0.3f);
            Vector3[] bags = {
                new Vector3(-82.6f, 0, 73.9f), new Vector3(-80.2f, 0, 74.2f), new Vector3(-79.6f, 0, 72.0f), new Vector3(-83.6f, 0, 70.4f),
                new Vector3(-84.8f, 0, 74.9f), new Vector3(-77.6f, 0, 75.3f), new Vector3(-76.9f, 0, 70.0f), new Vector3(-80.6f, 0, 69.4f),
                new Vector3(-85.6f, 0, 68.4f), new Vector3(-73.0f, 0, 75.8f), new Vector3(-72.4f, 0, 67.2f), new Vector3(-78.1f, 0, 73.4f),
                new Vector3(-82.0f, 0, 75.6f), new Vector3(-75.2f, 0, 72.8f) };
            foreach (var p in bags)
            {
                float s = RR(0.55f, 0.85f);
                var g = Prim(PrimitiveType.Sphere, "TrashBag", t, new Vector3(p.x, y0 + s * 0.32f, p.z), new Vector3(s, s * 0.7f, s * 0.85f), bag, false, Quaternion.Euler(RR(-10, 10), RR(0, 360), RR(-10, 10)));
                Prim(PrimitiveType.Sphere, "Knot", g.transform, new Vector3(0, 0.5f, 0), new Vector3(0.25f, 0.3f, 0.25f), bag);
                Prim(PrimitiveType.Sphere, "Tie", g.transform, new Vector3(0, 0.62f, 0), new Vector3(0.12f, 0.08f, 0.12f), tie);
            }
            var can = Mat("BeerCan", new Color(0.75f, 0.75f, 0.78f), 0.8f, 0.9f);
            var canR = Mat("BeerCanRed", new Color(0.8f, 0.1f, 0.1f), 0.7f, 0.6f);
            var glass = Mat("BottleGreen", new Color(0.08f, 0.42f, 0.15f), 0.92f, 0.1f);
            var cardboard = Mat("Cardboard", new Color(0.62f, 0.48f, 0.3f), 0.1f);
            for (int i = 0; i < 16; i++)
                Prim(PrimitiveType.Cylinder, "Can", t, new Vector3(RR(-85.5f, -73f), y0 + 0.05f, RR(67.5f, 76f)), new Vector3(0.07f, 0.06f, 0.07f), i % 2 == 0 ? can : canR, false,
                    Quaternion.Euler(90, RR(0, 360), 0));
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Cylinder, "EmptyBottle", t, new Vector3(RR(-85f, -74f), y0 + 0.05f, RR(68f, 76f)), new Vector3(0.07f, 0.11f, 0.07f), glass, false, Quaternion.Euler(90, RR(0, 360), 0));
            for (int i = 0; i < 4; i++)
                Box("PizzaBox", t, new Vector3(RR(-85f, -76f), y0 + 0.06f + i * 0.0f, RR(68.5f, 75.5f)), new Vector3(0.4f, 0.04f, 0.4f), cardboard, false, RR(0, 360));
            Box("Newspaper", t, new Vector3(-78.6f, y0 + 0.04f, 71.2f), new Vector3(0.5f, 0.005f, 0.35f), Mat("Newspaper", new Color(0.85f, 0.84f, 0.78f), 0.1f), false, 20f);

            // 80s furniture.
            var velour = Mat("VelourOrange", new Color(0.62f, 0.32f, 0.12f), 0.15f);
            var velourDark = Mat("VelourBrown", new Color(0.4f, 0.2f, 0.08f), 0.15f);
            var couch = Group("Couch", t, new Vector3(-85.7f, y0, 72.4f), 90f).transform;   // against the left wall, facing the room
            Box("Seat", couch, new Vector3(0, 0.25f, 0.1f), new Vector3(2.6f, 0.4f, 0.9f), velour, false);
            Box("Back", couch, new Vector3(0, 0.62f, -0.32f), new Vector3(2.6f, 0.6f, 0.25f), velourDark, false);
            Box("ArmL", couch, new Vector3(-1.38f, 0.45f, 0), new Vector3(0.2f, 0.5f, 1f), velourDark, false);
            Box("ArmR", couch, new Vector3(1.38f, 0.45f, 0), new Vector3(0.2f, 0.5f, 1f), velourDark, false);
            // Striped blanket thrown over the couch.
            Color[] stripes = { new Color(0.85f, 0.15f, 0.1f), new Color(0.95f, 0.75f, 0.15f), new Color(0.1f, 0.5f, 0.3f), new Color(0.15f, 0.25f, 0.6f) };
            for (int i = 0; i < 4; i++)
                Box("Blanket", couch, new Vector3(0.6f, 0.47f, -0.15f + i * 0.13f), new Vector3(0.9f, 0.03f, 0.13f), Mat("Stripe" + i, stripes[i], 0.2f), false);
            var tv = Group("TV", t, new Vector3(-80.5f, y0, 76.25f), 180f).transform;      // CRT on a wood cabinet, facing the room
            Box("Cabinet", tv, new Vector3(0, 0.35f, 0), new Vector3(1.4f, 0.7f, 0.55f), wood, false);
            Box("CRT", tv, new Vector3(0, 0.98f, 0.02f), new Vector3(0.9f, 0.62f, 0.55f), Mat("CRTCase", new Color(0.25f, 0.2f, 0.16f), 0.4f), false);
            Box("Screen", tv, new Vector3(0, 0.98f, 0.3f), new Vector3(0.7f, 0.48f, 0.02f), Mat("CRTScreen", new Color(0.25f, 0.35f, 0.45f), 0.95f, 0f, new Color(0.5f, 0.8f, 1.1f)), false);
            Box("Antenna1", tv, new Vector3(-0.12f, 1.45f, 0), new Vector3(0.015f, 0.4f, 0.015f), can, false).transform.localRotation = Quaternion.Euler(0, 0, 25);
            Box("Antenna2", tv, new Vector3(0.12f, 1.45f, 0), new Vector3(0.015f, 0.4f, 0.015f), can, false).transform.localRotation = Quaternion.Euler(0, 0, -25);
            Box("CoffeeTable", t, new Vector3(-84.4f, y0 + 0.22f, 74.6f), new Vector3(1.0f, 0.06f, 0.6f), wood, false);
            Box("CoffeeLegs", t, new Vector3(-84.4f, y0 + 0.1f, 74.6f), new Vector3(0.9f, 0.2f, 0.5f), velourDark, false);
            Box("Ashtray", t, new Vector3(-84.3f, y0 + 0.27f, 74.5f), new Vector3(0.18f, 0.03f, 0.18f), Mat("Ashtray", new Color(0.6f, 0.55f, 0.4f), 0.6f), false);
            // Kitchenette.
            var cream = Mat("Fridge80s", new Color(0.9f, 0.85f, 0.65f), 0.5f);
            Box("Fridge", t, new Vector3(-72.1f, y0 + 0.9f, 75.9f), new Vector3(0.8f, 1.8f, 0.7f), cream, false);
            Box("Counter", t, new Vector3(-72.0f, y0 + 0.45f, 73.4f), new Vector3(0.7f, 0.9f, 3.2f), wood, false);
            Box("CounterTop", t, new Vector3(-72.0f, y0 + 0.92f, 73.4f), new Vector3(0.75f, 0.05f, 3.25f), Mat("Formica", new Color(0.95f, 0.8f, 0.5f), 0.5f), false);
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cylinder, "Dish", t, new Vector3(-72.0f, y0 + 0.96f + i * 0.03f, 74.4f), new Vector3(0.28f, 0.012f, 0.28f), Mat("Dish", new Color(0.9f, 0.9f, 0.86f), 0.7f));
            // Plant by the door (storyboard panel 2: left of the door seen from inside).
            var pot = Mat("Terracotta", new Color(0.7f, 0.35f, 0.2f), 0.2f);
            var leaf = Mat("PlantLeaf", new Color(0.18f, 0.45f, 0.15f), 0.3f);
            var plant = Group("Plant", t, new Vector3(-77.4f, y0, 66.75f)).transform;
            Prim(PrimitiveType.Cylinder, "Pot", plant, new Vector3(0, 0.2f, 0), new Vector3(0.38f, 0.2f, 0.38f), pot);
            for (int i = 0; i < 9; i++)
            {
                var leafPivot = Group("LeafPivot", plant, new Vector3(0, 0.38f, 0)).transform;
                leafPivot.localRotation = Quaternion.Euler(RR(14, 32), i * 40f, 0);
                Prim(PrimitiveType.Cube, "Leaf", leafPivot, new Vector3(0, 0.42f, 0), new Vector3(0.05f, 0.85f, 0.16f), leaf, false,
                    Quaternion.Euler(0, 0, RR(-6, 6)));
            }
            // Wall decor: sunburst mirror, framed pictures, sunset poster, clock.
            var gold = Mat("Brass", new Color(0.85f, 0.65f, 0.25f), 0.85f, 1f);
            var mirror = Group("SunburstMirror", t, new Vector3(-76.2f, y0 + 1.85f, FlatMaxZ - 0.17f), 180f).transform;
            Prim(PrimitiveType.Cylinder, "Glass", mirror, Vector3.zero, new Vector3(0.45f, 0.01f, 0.45f), Mat("Mirror", new Color(0.8f, 0.85f, 0.9f), 1f, 1f), false, Quaternion.Euler(90, 0, 0));
            for (int i = 0; i < 12; i++)
                Box("Ray", mirror, Quaternion.Euler(0, 0, i * 30f) * new Vector3(0, 0.38f, 0), new Vector3(0.04f, 0.3f, 0.02f), gold, false).transform.localRotation = Quaternion.Euler(0, 0, i * 30f);
            Box("PosterSunset", t, new Vector3(FlatMinX + 0.13f, y0 + 1.7f, 74.6f), new Vector3(0.02f, 0.8f, 1.1f), Mat("PosterSunset", new Color(0.95f, 0.45f, 0.35f), 0.2f), false);
            Box("PosterSun", t, new Vector3(FlatMinX + 0.14f, y0 + 1.75f, 74.6f), new Vector3(0.02f, 0.3f, 0.3f), Mat("PosterSun", new Color(1f, 0.85f, 0.3f), 0.2f), false);
            for (int i = 0; i < 3; i++)
                Box("PhotoFrame", t, new Vector3(-82.5f + i * 0.6f, y0 + 1.7f + (i % 2) * 0.15f, FlatMaxZ - 0.17f), new Vector3(0.4f, 0.5f, 0.02f), gold, false);
            Prim(PrimitiveType.Cylinder, "Clock", t, new Vector3(-78.6f, y0 + 2.3f, FlatMaxZ - 0.17f), new Vector3(0.35f, 0.01f, 0.35f), Mat("ClockFace", new Color(0.95f, 0.93f, 0.85f), 0.4f), false, Quaternion.Euler(90, 0, 0));
            // Ceiling fan (spins) + lamp shade.
            var fan = Group("CeilingFan", t, new Vector3(-81f, y0 + h - 0.35f, 72f)).transform;
            fan.gameObject.AddComponent<Rotator>().degreesPerSecond = new Vector3(0, 160f, 0);
            for (int i = 0; i < 4; i++)
                Box("Blade", fan, Quaternion.Euler(0, i * 90f, 0) * new Vector3(0, 0, 0.45f), new Vector3(0.14f, 0.015f, 0.8f), wood, false).transform.localRotation = Quaternion.Euler(0, i * 90f, 0);
            Prim(PrimitiveType.Sphere, "FanLight", fan, new Vector3(0, -0.08f, 0), new Vector3(0.25f, 0.15f, 0.25f), Mat("FanGlow", new Color(1f, 0.9f, 0.7f), 0.5f, 0, new Color(2.2f, 1.7f, 1.1f)));
            // Lighting (warm, one shadowed key).
            Light L(string n, Vector3 p, Color c, float i, float r, bool sh)
            {
                var go = Group(n, t, p); var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = c; l.intensity = i; l.range = r; l.shadows = sh ? LightShadows.Soft : LightShadows.None;
                return l;
            }
            L("FlatKey", new Vector3(-81f, y0 + h - 0.6f, 71.6f), new Color(1f, 0.78f, 0.55f), 6.5f, 9f, true);
            L("FlatFill", new Vector3(-75f, y0 + h - 0.5f, 69f), new Color(1f, 0.7f, 0.5f), 5f, 7f, false);
            L("TVGlow", new Vector3(-80.5f, y0 + 1.0f, 75.7f), new Color(0.5f, 0.75f, 1f), 2.5f, 4f, false);
        }

        // ================================================================ rigs
        struct RigLook
        {
            public Material skin, top, sash, bottom, legs, hair, shoes;
            public bool don;
        }

        /// <summary>Jointed primitive humanoid for cutscenes (joint names match CutscenePoses).</summary>
        static GameObject BuildRig(string name, Transform parent, RigLook L, out GameObject bottle, out Transform mouthInner)
        {
            var root = Group(name, parent);
            var hips = Group("Hips", root.transform, new Vector3(0, 0.95f, 0)).transform;
            Box("HipsMesh", hips, Vector3.zero, new Vector3(0.4f, 0.18f, 0.25f), L.don ? L.top : L.bottom, false);
            var spine = Group("Spine", hips, new Vector3(0, 0.06f, 0)).transform;
            if (L.don)
            {
                Box("Chest", spine, new Vector3(0, 0.3f, 0), new Vector3(0.56f, 0.58f, 0.36f), L.top, false);
                Prim(PrimitiveType.Sphere, "Belly", spine, new Vector3(0, 0.16f, 0.08f), new Vector3(0.46f, 0.38f, 0.34f), L.top);
                Box("Sash", spine, new Vector3(0, 0.07f, 0.02f), new Vector3(0.6f, 0.07f, 0.44f), L.sash, false);
                Box("VNeck", spine, new Vector3(0, 0.5f, 0.175f), new Vector3(0.17f, 0.18f, 0.02f), L.skin, false);
                Box("ChestHair", spine, new Vector3(0, 0.5f, 0.187f), new Vector3(0.09f, 0.1f, 0.006f), L.hair, false);
                Box("LapelL", spine, new Vector3(-0.07f, 0.45f, 0.185f), new Vector3(0.05f, 0.28f, 0.02f), L.sash, false).transform.localRotation = Quaternion.Euler(0, 0, -18);
                Box("LapelR", spine, new Vector3(0.07f, 0.45f, 0.185f), new Vector3(0.05f, 0.28f, 0.02f), L.sash, false).transform.localRotation = Quaternion.Euler(0, 0, 18);
                Box("RobeSkirt", hips, new Vector3(0, -0.27f, 0.01f), new Vector3(0.54f, 0.52f, 0.36f), L.top, false);
                Box("PocketL", hips, new Vector3(-0.15f, -0.2f, 0.19f), new Vector3(0.12f, 0.12f, 0.01f), L.sash, false);
                Box("PocketR", hips, new Vector3(0.15f, -0.2f, 0.19f), new Vector3(0.12f, 0.12f, 0.01f), L.sash, false);
            }
            else Box("Chest", spine, new Vector3(0, 0.3f, 0), new Vector3(0.5f, 0.56f, 0.28f), L.top, false);

            var head = Group("Head", spine, new Vector3(0, 0.62f, 0)).transform;
            Box("Neck", head, new Vector3(0, -0.03f, 0), new Vector3(0.13f, 0.1f, 0.13f), L.skin, false);
            Prim(PrimitiveType.Sphere, "HeadMesh", head, new Vector3(0, 0.14f, 0), new Vector3(0.26f, 0.3f, 0.27f), L.skin);
            var white = Mat("EyeWhite", new Color(0.95f, 0.95f, 0.92f), 0.6f);
            var black = Mat("EyeBlack", new Color(0.03f, 0.03f, 0.03f), 0.8f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, "Eye", head, new Vector3(sx * 0.052f, 0.18f, 0.11f), Vector3.one * 0.05f, white);
                Prim(PrimitiveType.Sphere, "Pupil", head, new Vector3(sx * 0.052f, 0.18f, 0.133f), Vector3.one * 0.022f, black);
                Box("Brow", head, new Vector3(sx * 0.055f, 0.215f, 0.125f), new Vector3(0.065f, 0.016f, 0.016f), L.don ? L.hair : black, false).transform.localRotation = Quaternion.Euler(0, 0, sx * (L.don ? 18f : 4f));
            }
            Box("Nose", head, new Vector3(0, 0.14f, 0.14f), new Vector3(0.036f, 0.05f, 0.04f), L.skin, false);
            var jaw = Group("Jaw", head, new Vector3(0, 0.09f, 0.095f)).transform;
            var mouth = Box("MouthInner", jaw, new Vector3(0, -0.006f, 0.035f), new Vector3(0.09f, 0.03f, 0.02f), Mat("MouthInner", new Color(0.3f, 0.04f, 0.05f), 0.6f), false);
            mouthInner = mouth.transform;
            if (L.don)
            {
                // Crooked, twisted teeth (upper on the head, lower on the jaw) + moustache, ponytail, straw hat, beer drool.
                var tooth = Mat("CrookedTooth", new Color(0.9f, 0.84f, 0.58f), 0.5f);
                var rng = new System.Random(7);
                float[] ux = { -0.03f, -0.014f, 0.004f, 0.026f };
                foreach (var x in ux)
                    Box("ToothUp", head, new Vector3(x, 0.097f + (float)(rng.NextDouble() - 0.5) * 0.008f, 0.131f), new Vector3(0.015f, 0.022f, 0.01f), tooth, false)
                        .transform.localRotation = Quaternion.Euler(0, (float)(rng.NextDouble() - 0.5) * 40f, (float)(rng.NextDouble() - 0.5) * 50f);
                float[] lx = { -0.024f, -0.004f, 0.02f };
                foreach (var x in lx)
                    Box("ToothLow", jaw, new Vector3(x, -0.012f, 0.038f), new Vector3(0.014f, 0.018f, 0.01f), tooth, false)
                        .transform.localRotation = Quaternion.Euler(0, (float)(rng.NextDouble() - 0.5) * 40f, (float)(rng.NextDouble() - 0.5) * 60f);
                Box("Moustache", head, new Vector3(0, 0.113f, 0.132f), new Vector3(0.14f, 0.03f, 0.026f), L.hair, false);
                Box("MoustacheL", head, new Vector3(-0.07f, 0.094f, 0.122f), new Vector3(0.022f, 0.05f, 0.02f), L.hair, false).transform.localRotation = Quaternion.Euler(0, 0, -25);
                Box("MoustacheR", head, new Vector3(0.07f, 0.094f, 0.122f), new Vector3(0.022f, 0.05f, 0.02f), L.hair, false).transform.localRotation = Quaternion.Euler(0, 0, 25);
                Box("Drool", head, new Vector3(0.032f, 0.066f, 0.127f), new Vector3(0.012f, 0.04f, 0.008f), Mat("BeerDrool", new Color(0.3f, 0.6f, 0.2f), 0.9f), false);
                Prim(PrimitiveType.Sphere, "HairBack", head, new Vector3(0, 0.16f, -0.035f), new Vector3(0.28f, 0.31f, 0.27f), L.hair);
                Prim(PrimitiveType.Cylinder, "Ponytail", head, new Vector3(0, 0.0f, -0.17f), new Vector3(0.07f, 0.2f, 0.07f), L.hair, false, Quaternion.Euler(18, 0, 0));
                Prim(PrimitiveType.Sphere, "PonytailEnd", head, new Vector3(0, -0.2f, -0.21f), new Vector3(0.08f, 0.12f, 0.07f), L.hair);
                Prim(PrimitiveType.Cylinder, "HairTie", head, new Vector3(0, 0.16f, -0.155f), new Vector3(0.08f, 0.02f, 0.08f), Mat("HairTie", new Color(0.8f, 0.1f, 0.1f), 0.4f), false, Quaternion.Euler(18, 0, 0));
                var straw = Mat("StrawYellow", new Color(0.98f, 0.78f, 0.22f), 0.15f);
                var hatRed = Mat("HatRed", new Color(0.92f, 0.32f, 0.12f), 0.2f);
                var bandRed = Mat("HatBand", new Color(0.75f, 0.08f, 0.06f), 0.3f);
                Prim(PrimitiveType.Cylinder, "HatBrim", head, new Vector3(0, 0.285f, 0), new Vector3(0.62f, 0.012f, 0.62f), straw);
                Prim(PrimitiveType.Cylinder, "HatCrown", head, new Vector3(0, 0.345f, 0), new Vector3(0.31f, 0.07f, 0.31f), hatRed);
                Prim(PrimitiveType.Cylinder, "HatBand", head, new Vector3(0, 0.305f, 0), new Vector3(0.322f, 0.022f, 0.322f), bandRed);
            }
            else
            {
                Prim(PrimitiveType.Sphere, "Hair", head, new Vector3(0, 0.22f, -0.03f), new Vector3(0.27f, 0.18f, 0.27f), L.hair);
            }

            Transform Arm(string n, string fore, float sx)
            {
                var a = Group(n, spine, new Vector3(sx * (L.don ? 0.33f : 0.3f), 0.52f, 0)).transform;
                Box(n + "Upper", a, new Vector3(0, -0.15f, 0), new Vector3(0.13f, 0.3f, 0.14f), L.top, false);
                var f = Group(fore, a, new Vector3(0, -0.3f, 0)).transform;
                Box(fore + "Mesh", f, new Vector3(0, -0.13f, 0), new Vector3(0.12f, 0.26f, 0.12f), L.don ? L.top : L.skin, false);
                Box(fore + "Hand", f, new Vector3(0, -0.3f, 0), new Vector3(0.1f, 0.1f, 0.1f), L.skin, false);
                return f;
            }
            var lFore = Arm("LArm", "LFore", -1f);
            Arm("RArm", "RFore", 1f);
            bottle = null;
            if (L.don)
            {
                // Green beer bottle in the LEFT hand, upright when the forearm is level.
                var glass = Mat("BottleGreen", new Color(0.08f, 0.42f, 0.15f), 0.92f, 0.1f);
                bottle = Group("Bottle", lFore, new Vector3(0, -0.31f, 0.02f));
                Prim(PrimitiveType.Cylinder, "BottleBody", bottle.transform, new Vector3(0, 0, 0.06f), new Vector3(0.075f, 0.1f, 0.075f), glass, false, Quaternion.Euler(90, 0, 0));
                Prim(PrimitiveType.Cylinder, "BottleNeck", bottle.transform, new Vector3(0, 0, 0.2f), new Vector3(0.032f, 0.05f, 0.032f), glass, false, Quaternion.Euler(90, 0, 0));
                Box("Label", bottle.transform, new Vector3(0, 0.038f, 0.06f), new Vector3(0.05f, 0.005f, 0.08f), Mat("BeerLabel", new Color(0.95f, 0.85f, 0.4f), 0.3f), false);
            }

            void Leg(string n, string shin, float sx)
            {
                var l = Group(n, hips, new Vector3(sx * 0.11f, -0.02f, 0)).transform;
                Box(n + "Thigh", l, new Vector3(0, -0.22f, 0), new Vector3(0.16f, 0.44f, 0.18f), L.legs, false);
                var s = Group(shin, l, new Vector3(0, -0.44f, 0)).transform;
                Box(shin + "Mesh", s, new Vector3(0, -0.22f, 0), new Vector3(0.14f, 0.44f, 0.15f), L.legs, false);
                if (L.don)
                {
                    Box(shin + "Sandal", s, new Vector3(0, -0.495f, 0.05f), new Vector3(0.15f, 0.025f, 0.28f), L.shoes, false);
                    Box(shin + "Strap", s, new Vector3(0, -0.47f, 0.09f), new Vector3(0.15f, 0.025f, 0.04f), L.shoes, false);
                    Box(shin + "Toes", s, new Vector3(0, -0.47f, 0.13f), new Vector3(0.12f, 0.035f, 0.08f), L.skin, false);
                }
                else Box(shin + "Foot", s, new Vector3(0, -0.47f, 0.05f), new Vector3(0.14f, 0.07f, 0.26f), L.shoes, false);
            }
            Leg("LLeg", "LShin", -1f);
            Leg("RLeg", "RShin", 1f);
            return root;
        }

        static RigLook DonLook() => new RigLook
        {
            don = true,
            skin = Mat("DonSkinOlive", new Color(0.78f, 0.6f, 0.4f), 0.35f),
            top = Mat("DonRobeLightBlue", new Color(0.42f, 0.66f, 0.9f), 0.25f),
            sash = Mat("DonRobeTrim", new Color(0.32f, 0.55f, 0.85f), 0.25f),
            legs = Mat("DonSkinOlive", new Color(0.78f, 0.6f, 0.4f), 0.35f),
            hair = Mat("DonHairBlack", new Color(0.03f, 0.025f, 0.02f), 0.5f),
            shoes = Mat("DonSandalRed", new Color(0.82f, 0.08f, 0.07f), 0.4f),
        };

        static RigLook PlayerLook() => new RigLook
        {
            skin = Mat("Skin_Player", new Color(0.82f, 0.62f, 0.48f), 0.35f),
            top = Mat("Shirt_Player", new Color(0.1f, 0.6f, 0.65f), 0.2f),
            bottom = Mat("Pants_Player", new Color(0.85f, 0.8f, 0.68f), 0.2f),
            legs = Mat("Pants_Player", new Color(0.85f, 0.8f, 0.68f), 0.2f),
            hair = Mat("Hair_Player", new Color(0.12f, 0.08f, 0.05f), 0.3f),
            shoes = Mat("Shoes_Player", new Color(0.95f, 0.95f, 0.95f), 0.3f),
        };

        // ================================================================ cutscene
        static void BuildDonCuloCutscene()
        {
            var clip = SundownAudioTools.LoadReadable(SundownAudioTools.DonCuloAudioPath);
            if (!clip) { Debug.LogError("[SundownBuilder] Missing " + SundownAudioTools.DonCuloAudioPath + " — cutscene not built."); return; }

            var set = new GameObject("Cutscene_DonCulo_Set");
            var don = BuildRig("DonCulo_Actor", set.transform, DonLook(), out var bottle, out var donMouth);
            var ply = BuildRig("Player_Actor", set.transform, PlayerLook(), out _, out var plyMouth);

            // ---- performances (times in seconds of the owner's recording; shots: 0 | 4.2 | 8.6 | 12.6 | 14.5 | 20.0 | 27.4)
            var donA = don.AddComponent<CutsceneActor>();
            donA.mouthInner = donMouth; donA.lifeAmount = 1.4f; donA.groundY = 0.17f; donA.lipSyncStart = 2f;
            donA.loudness = LoudnessCurve(clip);
            donA.keys = new List<ActorKey>
            {
                // Shot 1 — waiting behind the door, then busts it open.
                new ActorKey(0.0f, -78.9f, 67.8f, 180, "DonIdleBottle"),
                new ActorKey(2.6f, -79.0f, 67.1f, 180, "DonIdleBottle"),
                new ActorKey(3.0f, -79.0f, 66.9f, 180, "Fists"),
                new ActorKey(3.3f, -79.0f, 66.35f, 180, "WaveIn"),
                new ActorKey(4.1f, -79.0f, 66.45f, 180, "WaveIn"),
                // Shot 2 — steps back inside, waves the player in, shows him the place.
                new ActorKey(4.6f, -79.7f, 67.3f, 165, "WaveIn"),
                new ActorKey(5.7f, -79.9f, 67.5f, 175, "WaveIn"),
                new ActorKey(6.4f, -80.2f, 68.2f, 340, "PresentRoom"),
                new ActorKey(7.7f, -80.9f, 70.4f, 330, "PresentRoom"),
                new ActorKey(8.55f, -81.4f, 72.6f, 168, "PresentRoom"),
                // Shot 3 — on the trashed green carpet, points and yells at the mess.
                new ActorKey(9.3f, -81.4f, 72.8f, 168, "DonIdleBottle"),
                new ActorKey(10.9f, -81.4f, 72.8f, 175, "PointDown"),
                new ActorKey(12.3f, -81.4f, 72.8f, 180, "PointDown"),
                // Shot 4 — close: arms up, yelling, gritting teeth.
                new ActorKey(12.75f, -81.4f, 72.8f, 205, "ArmsUp"),
                new ActorKey(13.6f, -81.4f, 72.8f, 215, "ArmsWave"),
                // Shot 5 — (camera behind Don) winds up and throws the bottle at the wall behind the player at 15.1 s.
                new ActorKey(14.45f, -81.4f, 72.8f, 245, "ArmsWave"),
                new ActorKey(14.6f, -81.4f, 72.8f, 248, "ThrowWindup"),
                new ActorKey(14.85f, -81.4f, 72.8f, 252, "ThrowRelease"),
                new ActorKey(15.6f, -81.4f, 72.8f, 250, "Fists"),
                new ActorKey(16.4f, -81.4f, 72.8f, 248, "ArmsUp"),
                new ActorKey(17.6f, -81.4f, 72.8f, 250, "ArmsWave"),
                new ActorKey(19.0f, -81.4f, 72.8f, 252, "Fists"),
                // Shot 6 — (from behind both) swears at the wall, turns to the player and points: go get the dog.
                new ActorKey(19.7f, -81.6f, 73.0f, 275, "Fists"),
                new ActorKey(21.0f, -81.6f, 73.0f, 272, "ArmsWave"),
                new ActorKey(22.6f, -81.6f, 73.0f, 228, "PointAtPlayer"),
                new ActorKey(26.0f, -81.6f, 73.0f, 226, "PointAtPlayer"),
                new ActorKey(26.5f, -81.6f, 73.0f, 222, "Shoo"),
                new ActorKey(27.4f, -81.6f, 73.0f, 222, "Shoo"),
            };

            var plyA = ply.AddComponent<CutsceneActor>();
            plyA.mouthInner = plyMouth; plyA.lifeAmount = 0.6f; plyA.groundY = 0.17f; plyA.lipSyncStart = 999f;
            plyA.keys = new List<ActorKey>
            {
                new ActorKey(0.0f, -79.7f, 64.95f, 0, "PlayerRingBell"),
                new ActorKey(0.8f, -79.7f, 64.95f, 0, "PlayerIdle"),
                new ActorKey(1.6f, -79.45f, 64.7f, 0, "PlayerIdle"),
                new ActorKey(3.05f, -79.45f, 64.7f, 0, "PlayerFlinch"),
                new ActorKey(3.4f, -79.4f, 64.45f, 0, "PlayerFlinch"),
                new ActorKey(3.9f, -79.3f, 64.5f, 5, "PlayerIdle"),
                new ActorKey(4.4f, -79.0f, 65.15f, 0, "PlayerIdle"),
                new ActorKey(5.4f, -79.0f, 66.6f, 0, "PlayerIdle"),
                new ActorKey(6.4f, -79.3f, 67.8f, 345, "PlayerIdle"),
                new ActorKey(7.3f, -80.3f, 69.4f, 320, "PlayerIdle"),
                new ActorKey(8.9f, -83.2f, 72.0f, 66, "PlayerIdle"),
                new ActorKey(12.3f, -83.2f, 72.0f, 68, "PlayerIdle"),
                new ActorKey(12.6f, -82.9f, 72.1f, 70, "PlayerHandsUp"),
                new ActorKey(14.4f, -83.0f, 72.1f, 68, "PlayerIdle"),
                new ActorKey(15.0f, -83.0f, 72.1f, 66, "PlayerFlinch"),
                new ActorKey(16.0f, -83.0f, 72.1f, 70, "PlayerIdle"),
                new ActorKey(19.8f, -83.0f, 71.7f, 255, "PlayerIdle"),
                new ActorKey(22.8f, -83.0f, 71.7f, 70, "PlayerIdle"),
                new ActorKey(24.2f, -83.0f, 71.7f, 70, "PlayerNod"),
                new ActorKey(25.6f, -83.0f, 71.7f, 70, "PlayerIdle"),
                new ActorKey(27.4f, -83.0f, 71.7f, 70, "PlayerIdle"),
            };

            // ---- props: thrown bottle + smash aftermath on the left wall behind the player.
            var glassM = Mat("BottleGreen", new Color(0.08f, 0.42f, 0.15f), 0.92f, 0.1f);
            var thrown = Group("ThrownBottle", set.transform).transform;
            Prim(PrimitiveType.Cylinder, "Body", thrown, Vector3.zero, new Vector3(0.075f, 0.1f, 0.075f), glassM);
            Prim(PrimitiveType.Cylinder, "Neck", thrown, new Vector3(0, 0.14f, 0), new Vector3(0.032f, 0.05f, 0.032f), glassM);
            Vector3 impact = new Vector3(FlatMinX + 0.2f, Curb + 1.95f, 69.0f);
            var after = Group("BottleSmashAftermath", set.transform).transform;
            var beer = Mat("BeerSplash", new Color(0.35f, 0.24f, 0.06f), 0.95f);
            Box("WallSplash", after, new Vector3(FlatMinX + 0.13f, impact.y, impact.z), new Vector3(0.01f, 0.7f, 0.8f), beer, false);
            for (int i = 0; i < 4; i++)
                Box("Drip", after, new Vector3(FlatMinX + 0.13f, impact.y - 0.5f - i * 0.08f, impact.z - 0.25f + i * 0.17f), new Vector3(0.01f, 0.45f + i * 0.1f, 0.04f), beer, false);
            Prim(PrimitiveType.Cylinder, "Puddle", after, new Vector3(FlatMinX + 0.45f, Curb + 0.035f, impact.z), new Vector3(0.7f, 0.002f, 0.5f), beer);
            var rng = new System.Random(15);
            for (int i = 0; i < 12; i++)
                Box("Shard", after, new Vector3(FlatMinX + 0.3f + (float)rng.NextDouble() * 0.9f, Curb + 0.04f, impact.z - 0.6f + (float)rng.NextDouble() * 1.2f),
                    new Vector3(0.04f, 0.01f, 0.06f), glassM, false, (float)rng.NextDouble() * 360f);

            var props = set.AddComponent<CutsceneProps>();
            props.doorHinge = doorHingeRef; props.doorBurstTime = 3.0f; props.doorOpenAngle = 98f;
            props.thrower = donA; props.bottleInHand = bottle; props.thrownBottle = thrown;
            props.releaseTime = 14.85f; props.impactTime = 15.1f; props.impactPoint = impact;
            props.brokenAftermath = after.gameObject; props.glassMaterial = glassM;

            // ---- 6 shot cameras (positions per the storyboard; slow drift + handheld noise).
            var noise = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/Handheld_normal_mild.asset");
            var shots = new List<CutsceneShotCamera>
            {
                Shot(set.transform, 1, 0f, 4.2f, new Vector3(-76.9f, 1.55f, 62.4f), new Vector3(-77.15f, 1.5f, 62.75f), new Vector3(-79.3f, 1.35f, 65.6f), new Vector3(-79.1f, 1.45f, 65.8f), 52f, noise),
                Shot(set.transform, 2, 4.2f, 8.6f, new Vector3(-76.0f, 1.72f, 69.8f), new Vector3(-76.3f, 1.7f, 70.3f), new Vector3(-79.2f, 1.35f, 66.4f), new Vector3(-80.9f, 1.3f, 70.0f), 54f, noise),
                Shot(set.transform, 3, 8.6f, 12.6f, new Vector3(-80.4f, 1.62f, 68.4f), new Vector3(-80.7f, 1.58f, 68.9f), new Vector3(-81.6f, 1.15f, 72.6f), new Vector3(-81.6f, 1.2f, 72.6f), 50f, noise),
                Shot(set.transform, 4, 12.6f, 14.5f, new Vector3(-80.55f, 1.72f, 70.6f), new Vector3(-80.65f, 1.7f, 70.85f), new Vector3(-81.55f, 1.62f, 72.75f), new Vector3(-81.5f, 1.66f, 72.75f), 40f, noise),
                Shot(set.transform, 5, 14.5f, 20.0f, new Vector3(-79.9f, 1.85f, 75.3f), new Vector3(-80.05f, 1.82f, 75.2f), new Vector3(-83.0f, 1.5f, 72.0f), new Vector3(-83.1f, 1.48f, 71.9f), 50f, noise),
                Shot(set.transform, 6, 20.0f, CutsceneEnd, new Vector3(-78.4f, 1.75f, 71.9f), new Vector3(-78.75f, 1.72f, 72.1f), new Vector3(-84.0f, 1.4f, 72.2f), new Vector3(-84.0f, 1.35f, 72.3f), 54f, noise),
            };

            // ---- Timeline: owner's recording on an audio track + one Cinemachine shot clip per shot.
            AssetDatabase.DeleteAsset(DonCuloTimelinePath);
            var tl = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(tl, DonCuloTimelinePath);
            var dirGo = new GameObject("Cutscene_DonCulo_Director");
            var pd = dirGo.AddComponent<PlayableDirector>();
            pd.playOnAwake = false; pd.extrapolationMode = DirectorWrapMode.None; pd.timeUpdateMode = DirectorUpdateMode.GameTime;
            var audio = dirGo.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 0f; audio.volume = 1f;
            var audioTrack = tl.CreateTrack<AudioTrack>(null, "Don Culo Recording");
            var ac = audioTrack.CreateClip(clip); ac.start = 0; ac.displayName = "donculo.mp3";
            var camTrack = tl.CreateTrack<CinemachineTrack>(null, "Shots");
            var mainCam = Camera.main;
            var brain = mainCam.GetComponent<CinemachineBrain>();
            if (!brain) brain = mainCam.gameObject.AddComponent<CinemachineBrain>();
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            brain.enabled = false;
            foreach (var s in shots)
            {
                var c = camTrack.CreateClip<CinemachineShot>();
                c.start = s.start; c.duration = s.end - s.start; c.displayName = s.name;
                var shotAsset = (CinemachineShot)c.asset;
                shotAsset.VirtualCamera.exposedName = GUID.Generate().ToString();
                pd.SetReferenceValue(shotAsset.VirtualCamera.exposedName, s.GetComponent<CinemachineCamera>());
            }
            tl.durationMode = TimelineAsset.DurationMode.FixedLength;
            tl.fixedDuration = CutsceneEnd;
            EditorUtility.SetDirty(tl);
            pd.playableAsset = tl;
            pd.SetGenericBinding(audioTrack, audio);
            pd.SetGenericBinding(camTrack, brain);

            var ret = Group("DonCulo_PlayerReturn", null, new Vector3(DoorX, Curb + 0.05f, 64.3f), 180f).transform;
            var cd = dirGo.AddComponent<CutsceneDirector>();
            cd.cutsceneId = "doncul_intro"; cd.setRoot = set; cd.director = pd;
            cd.actors = new[] { donA, plyA }; cd.shots = shots.ToArray(); cd.props = props;
            cd.endTime = CutsceneEnd; cd.playerReturnPoint = ret; cd.brain = brain;
            cd.gameplayCamera = mainCam.GetComponent<ThirdPersonCamera>();
            set.SetActive(false);
            Debug.Log($"[SundownBuilder] Don Culo cutscene: audio {clip.length:0.00}s, end {CutsceneEnd}s, {shots.Count} shots, timeline tracks: {tl.outputTrackCount}");
        }

        static CutsceneShotCamera Shot(Transform parent, int n, float start, float end, Vector3 p0, Vector3 p1, Vector3 l0, Vector3 l1, float fov, NoiseSettings noise)
        {
            var go = new GameObject($"Shot{n}_Cam");
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<CinemachineCamera>();
            var lens = cam.Lens; lens.FieldOfView = fov; lens.NearClipPlane = 0.05f; lens.FarClipPlane = 1200f; cam.Lens = lens;
            if (noise)
            {
                var perlin = go.AddComponent<CinemachineBasicMultiChannelPerlin>();
                perlin.NoiseProfile = noise; perlin.AmplitudeGain = 0.55f; perlin.FrequencyGain = 0.7f;
            }
            var s = go.AddComponent<CutsceneShotCamera>();
            s.start = start; s.end = end; s.posStart = p0; s.posEnd = p1; s.lookStart = l0; s.lookEnd = l1; s.fov = fov;
            s.Sample(start);
            return s;
        }

        /// <summary>Lip-sync loudness curve from the recording: fast attack, slower release, noise gate.</summary>
        static AnimationCurve LoudnessCurve(AudioClip clip)
        {
            var env = SundownAudioTools.Envelope(clip, 0.05f, out _);
            var curve = new AnimationCurve();
            float v = 0f;
            for (int i = 0; i < env.Length; i++)
            {
                float target = Mathf.Clamp01((env[i] - 0.06f) / 0.6f);
                v = target > v ? target : v * 0.7f + target * 0.3f;
                curve.AddKey(new Keyframe(i * 0.05f, v));
            }
            return curve;
        }

        // ================================================================ mission 1 world objects
        static void BuildMissionOne()
        {
            var root = new GameObject("Mission_DonCuloIntro_Objects").transform;

            // Player gets a wallet and fists.
            var player = GameObject.Find("Player");
            if (!player.GetComponent<PlayerWallet>()) player.AddComponent<PlayerWallet>();
            if (!player.GetComponent<PlayerMelee>()) player.AddComponent<PlayerMelee>();

            // Locations.
            Group("Loc_PetStore", root, new Vector3(-2f, Curb, -81.6f)).AddComponent<WorldLocation>().locationId = "pet_store";
            Group("Loc_PetStoreDog", root, new Vector3(-0.6f, Curb, -80.7f)).AddComponent<WorldLocation>().locationId = "pet_store_dog";
            Vector3 rivalDoor = new Vector3(-58f, Curb, 99.4f);
            Group("Loc_RivalDoor", root, rivalDoor).AddComponent<WorldLocation>().locationId = "rival_house_door";
            MarkRivalHouse();

            // Release point (E at the doorstep), enabled by the mission.
            var rel = Group("ReleaseDogPoint", root, rivalDoor + Vector3.up * 0.8f);
            var bc = rel.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(2.2f, 1.6f, 2.2f);
            var si = rel.AddComponent<SimpleInteractable>(); si.interactionId = "release_dog"; si.prompt = "Press E to let the dog loose";
            rel.SetActive(false);

            // Marker: ground ring + tall beam.
            var marker = Group("MissionMarker", root).transform;
            var glow = Mat("MarkerYellow", new Color(1f, 0.85f, 0.2f), 0.5f, 0f, new Color(3f, 2.4f, 0.5f));
            Prim(PrimitiveType.Cylinder, "Ring", marker, new Vector3(0, 0.03f, 0), new Vector3(2.4f, 0.02f, 2.4f), glow);
            Prim(PrimitiveType.Cylinder, "Beam", marker, new Vector3(0, 15f, 0), new Vector3(0.18f, 15f, 0.18f), glow);
            marker.gameObject.SetActive(false);

            // Dog.
            var dog = BuildDog(root, new Vector3(-0.6f, Curb, -80.7f));

            // Enemy prefab (Perros crew).
            var enemyPrefab = BuildEnemyPrefab();

            // Don Culo at his door for the payoff.
            var donDoor = BuildRig("DonCulo_AtDoor", root, DonLook(), out _, out _);
            donDoor.transform.SetPositionAndRotation(new Vector3(DoorX, 0.16f, 65.35f), Quaternion.Euler(0, 180, 0));
            var bubble = AddSpeech(donDoor.transform, 2.4f);
            donDoor.SetActive(false);

            var mmGo = new GameObject("MissionManager");
            var mm = mmGo.AddComponent<MissionManager>();
            var m1 = mmGo.AddComponent<Mission_DonCuloIntro>();
            m1.missionId = "doncul_intro"; m1.title = "Don Culo: Get the Dog"; m1.reward = 300;
            m1.dog = dog; m1.enemyPrefab = enemyPrefab; m1.donAtDoor = donDoor; m1.donBubble = bubble; m1.releaseDogPoint = si;
            mm.missions = new MissionBase[] { m1 };
            mm.marker = marker;
            mm.autoStartMission = "doncul_intro";
        }

        static SpeechBubble AddSpeech(Transform parent, float height)
        {
            var speech = new GameObject("Speech"); speech.transform.SetParent(parent, false);
            var b = speech.AddComponent<SpeechBubble>();
            var tm = Label3D("", speech.transform, new Vector3(0, height, 0), 0f, 0.22f, Color.white);
            tm.gameObject.name = "SpeechText";
            b.text = tm;
            return b;
        }

        static void MarkRivalHouse()
        {
            Transform best = null; float bestD = 6f;
            foreach (var t in Object.FindObjectsByType<Transform>())
                if (t.name == "House")
                {
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(-58f, 106f));
                    if (d < bestD) { bestD = d; best = t; }
                }
            if (!best) { Debug.LogWarning("[SundownBuilder] Rival house not found at (-58,106)."); return; }
            best.name = "RivalHouse_Perros";
            var red = Mat("GraffitiRed", new Color(0.85f, 0.1f, 0.1f), 0.3f);
            var walls = best.Find("Walls"); float front = walls ? walls.localScale.z / 2f + 0.05f : 4.6f;
            Label3D("PERROS", best, new Vector3(2.6f, 2.0f, front), 180f, 0.9f, new Color(0.9f, 0.12f, 0.1f));
            Box("DoorPaint", best, new Vector3(0, 1.1f, 4.62f), new Vector3(1.15f, 2.25f, 0.02f), red, false);
            Box("BoardedWindow", best, new Vector3(-2.6f, 1.8f, front), new Vector3(1.2f, 0.8f, 0.04f), Mat("PlywoodBoard", new Color(0.7f, 0.55f, 0.35f), 0.1f), false);
        }

        static DogCompanion BuildDog(Transform parent, Vector3 pos)
        {
            var root = new GameObject("MissionDog");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 180, 0));
            var fur = Mat("DogFur", new Color(0.55f, 0.36f, 0.18f), 0.2f);
            var furDark = Mat("DogFurDark", new Color(0.3f, 0.18f, 0.08f), 0.2f);
            var body = Group("Body", root.transform, new Vector3(0, 0.42f, 0)).transform;
            Box("Torso", body, Vector3.zero, new Vector3(0.3f, 0.28f, 0.7f), fur, false);
            var head = Group("Head", body, new Vector3(0, 0.16f, 0.38f)).transform;
            Box("Skull", head, new Vector3(0, 0.06f, 0.05f), new Vector3(0.24f, 0.22f, 0.24f), fur, false);
            Box("Snout", head, new Vector3(0, 0.0f, 0.2f), new Vector3(0.13f, 0.11f, 0.14f), furDark, false);
            Prim(PrimitiveType.Sphere, "Nose", head, new Vector3(0, 0.03f, 0.28f), Vector3.one * 0.045f, Mat("EyeBlack", new Color(0.03f, 0.03f, 0.03f), 0.8f));
            Box("EarL", head, new Vector3(-0.1f, 0.2f, 0.0f), new Vector3(0.05f, 0.12f, 0.08f), furDark, false).transform.localRotation = Quaternion.Euler(0, 0, 20);
            Box("EarR", head, new Vector3(0.1f, 0.2f, 0.0f), new Vector3(0.05f, 0.12f, 0.08f), furDark, false).transform.localRotation = Quaternion.Euler(0, 0, -20);
            Box("Collar", head, new Vector3(0, -0.07f, -0.06f), new Vector3(0.22f, 0.04f, 0.18f), Mat("CollarRed", new Color(0.85f, 0.1f, 0.1f), 0.5f), false);
            var tail = Group("Tail", body, new Vector3(0, 0.08f, -0.35f)).transform;
            Box("TailMesh", tail, new Vector3(0, 0.12f, 0), new Vector3(0.05f, 0.25f, 0.05f), fur, false);
            var legs = new Transform[4];
            int k = 0;
            foreach (float z in new[] { 0.25f, -0.25f })
                foreach (float x in new[] { -0.1f, 0.1f })
                {
                    var leg = Group("Leg" + k, body, new Vector3(x, -0.1f, z)).transform;
                    Box("LegMesh", leg, new Vector3(0, -0.15f, 0), new Vector3(0.07f, 0.3f, 0.07f), fur, false);
                    legs[k++] = leg;
                }
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f; agent.height = 0.7f; agent.speed = 3.5f; agent.angularSpeed = 600f; agent.acceleration = 14f; agent.stoppingDistance = 0.4f;
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true;
            var col = root.AddComponent<BoxCollider>(); col.center = new Vector3(0, 0.45f, 0); col.size = new Vector3(0.35f, 0.6f, 0.9f);
            var dog = root.AddComponent<DogCompanion>();
            dog.legs = legs; dog.tail = tail; dog.head = head;
            dog.bubble = AddSpeech(root.transform, 1.1f);
            GameLayers.SetLayerRecursive(root, GameLayers.Pedestrian);
            return dog;
        }

        static GameObject BuildEnemyPrefab()
        {
            string dir = PrefabFolder + "/Enemies";
            EnsureFolder(dir);
            var root = new GameObject("PerrosCrew");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f; agent.height = 1.8f; agent.speed = 4.6f; agent.angularSpeed = 720f; agent.acceleration = 16f; agent.stoppingDistance = 1.1f;
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 75f;
            var cap = root.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.height = 1.8f; cap.radius = 0.3f;
            var anim = Humanoid(root.transform,
                Mat("CrewSkin", new Color(0.62f, 0.45f, 0.32f), 0.35f),
                Mat("CrewShirtRed", new Color(0.75f, 0.08f, 0.08f), 0.25f),
                Mat("CrewPants", new Color(0.1f, 0.1f, 0.12f), 0.2f),
                Mat("PedHair0", new Color(0.08f, 0.06f, 0.05f), 0.3f),
                Mat("CrewShoes", new Color(0.95f, 0.95f, 0.95f), 0.3f), false);
            var trig = new GameObject("HitTrigger"); trig.transform.SetParent(root.transform, false);
            var tc = trig.AddComponent<CapsuleCollider>(); tc.isTrigger = true; tc.center = new Vector3(0, 0.9f, 0); tc.height = 1.9f; tc.radius = 0.55f;
            trig.AddComponent<PedestrianHitTrigger>();
            var e = root.AddComponent<EnemyBrawler>();
            e.anim = anim; e.bubble = AddSpeech(root.transform, 2.35f);
            GameLayers.SetLayerRecursive(root, GameLayers.Pedestrian);
            trig.layer = 0;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, dir + "/PerrosCrew.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
