using System;
using System.Collections.Generic;
using UnityEngine;
using SundownCounty.Pil;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>armory.py (build half): Gulf Arms, a walk-in county gun shop with glass counters and a staffed desk.</summary>
    public sealed partial class Armory
    {
        public const float X = 195f, Z = 31f;
        public static readonly Vector2 DOOR = new Vector2(205.4f, Z);
        public static readonly Vector2 DEALER = new Vector2(187.9f, Z + .10f);

        public static GameObject Build(CityView city)
        {
            var m = city.At(X, Z); var panes = new Batch(); var prints = new Prints();
            void box(float x, float y, float z, float w, float h, float d, Tint tint, int mat = PAINT) => m.Box(X + x, y, Z + z, w, h, d, tint, mat);
            void solid(float x, float z, float w, float d, float h, Tint tint, int mat = BRICK) { box(x, h / 2, z, w, h, d, tint, mat); city.world.Barrier(X + x, Z + z, w, d, h); }
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            box(0, .025f, 0, 20, .16f, 13.6f, "a29d8e", CEMENT);
            solid(-9.95f, 0, .27f, 13.63f, 3.85f, "b4a78e");
            foreach (int side in new[] { -1, 1 })
            {
                solid(0, side * 6.70f, 20, .26f, 3.85f, "b1a38e");
                solid(9.9f, side * 4.1f, .28f, 5.30f, 1.01f, "7f8277");
                city.world.Barrier(X + 9.9f, Z + side * 4.1f, .25f, 5.30f, 3.52f);
                panes.Box(X + 9.90f, 2.09f, Z + side * 4.1f, .04f, 2.13f, 5.28f, "a4c0c0", GLASS);
                foreach (float zz in new[] { 1.48f, 3.26f, 5.11f, 6.68f }) box(9.96f, 2.10f, side * zz, .10f, 2.16f, .065f, "444d4b", METAL);
                box(10.0f, 3.27f, side * 4.1f, .14f, .21f, 5.37f, "4c5650", METAL);
            }
            foreach (float a in new[] { -7.5f, -5f, -2.5f, 0f, 2.5f, 5f, 7.5f }) box(a, .111f, 0, .026f, .012f, 13.25f, "87877d");
            foreach (float zz in new[] { -5f, -2.5f, 0f, 2.5f, 5f }) box(0, .111f, zz, 19.5f, .012f, .026f, "87877d");
            box(9.98f, 3.66f, 0, .5f, .76f, 13.9f, "45544e", METAL);
            // A single line fills the fascia and a projecting sign faces approaching traffic.
            var face = new PilImage(760, 144, "RGB", "142b35"); var d = new PilDraw(face);
            d.Rectangle(4, 4, 755, 139, null, "e8aa64", 5);
            int size = 129;
            while (Fonts.Get(size, false, true).TextLength("GULF ARMS") > 713) size -= 2;
            ShopArt.Lettering(d, 380, 68, "GULF ARMS", size, "fff4d9");
            box(10.66f, 4.31f, 0, .34f, 1.78f, 10.65f, "263a41", METAL);
            var faces = new List<(Vector3, float, float, Vector2)> { (P(X + 10.842f, 4.31f, Z), 10.49f, 1.64f, new Vector2(1, 0)) };
            foreach (float y in new[] { 3.39f, 4.76f }) box(11.77f, y, -5.04f, 3.05f, .11f, .12f, "b99a73", METAL);
            box(12.17f, 4.08f, -5.04f, 2.91f, 1.04f, .15f, "263a41", METAL);
            foreach (int side in new[] { -1, 1 }) faces.Add((P(X + 12.17f, 4.08f, Z - 5.04f + .09f * side), 2.81f, .91f, new Vector2(0, side)));
            ShopArt.IlluminatedSign(city.root, face, faces.ToArray());
            int small = prints.Image(ShopArt.SignCard("GULF  ARMS", "LICENSED OUTFITTER", "38453a", "eddbac", "b89860"));
            prints.Face(small, P(X - 2.9f, 2.26f, Z + 6.55f), 2.45f, .76f, new Vector2(0, -1));
            // Full union and all thirteen stripes on a printed cloth panel.
            var flag = new PilImage(570, 300, "RGB", "eee5cf"); d = new PilDraw(flag);
            for (int i = 0; i < 13; i += 2) d.Rectangle(0, Mathx.PyRound(i * 300 / 13.0), 570, Mathx.PyRound((i + 1) * 300 / 13.0) - 1, "ac393c");
            d.Rectangle(0, 0, 227, 161, "273951");
            for (int row = 0; row < 9; row++)
                for (int col = 0; col < (row % 2 == 0 ? 6 : 5); col++)
                {
                    float xx = 19 + col * 38 + (row % 2 != 0 ? 19 : 0), yy = 10 + row * 17.5f;
                    var pts = new List<Vector2>();
                    for (int j = 0; j < 10; j++)
                    {
                        double r = j % 2 == 0 ? 6.7 : 2.8, a = j * Math.PI / 5 - Math.PI / 2;
                        pts.Add(new Vector2((float)(xx + Math.Cos(a) * r), (float)(yy + Math.Sin(a) * r)));
                    }
                    d.Polygon(pts, "fff3db");
                }
            int fm = prints.Image(flag); prints.Face(fm, P(X - 9.73f, 2.60f, Z + .01f), 3.30f, 1.73f);
            box(-9.76f, 3.52f, 0, .12f, .08f, 3.54f, "74605a", METAL);
            // Retail cases with individual glass panels, aluminum corners, trays and product samples.
            void display(float x, float z, float w, float dd)
            {
                box(x, .21f, z, w, .39f, dd, "555c53", METAL); box(x, .429f, z, w, .06f, dd, "bdac87");
                city.world.Barrier(X + x, Z + z, w, dd, 1.12f);
                panes.Box(X + x, 1.105f, Z + z, w, .035f, dd, "b3d0d2", GLASS);
                foreach (int sign in new[] { -1, 1 })
                {
                    panes.Box(X + x + sign * (w / 2 - .018f), .775f, Z + z, .028f, .65f, dd, "aacbd0", GLASS);
                    panes.Box(X + x, .775f, Z + z + sign * (dd / 2 - .018f), w, .65f, .028f, "aacbd0", GLASS);
                    box(x + sign * w / 2, 1.12f, z, .045f, .054f, dd, "b9b5a5", METAL); box(x, 1.12f, z + sign * dd / 2, w, .054f, .045f, "b9b5a5", METAL);
                    foreach (int f in new[] { -1, 1 }) box(x + sign * w / 2, .77f, z + f * dd / 2, .046f, .73f, .046f, "b4b3a1", METAL);
                }
                string[] trays = { "b09161", "916d55", "879172" };
                for (int i = 0; i < 3; i++)
                {
                    float zz = z + (i - 1) * dd * .275f;
                    box(x, .487f, zz, w * .72f, .05f, dd * .22f, "3a4e4b");
                    box(x + .22f, .548f, zz + .08f, .23f, .10f, .21f, trays[i]);
                    box(x + .16f, .605f, zz + .08f, .11f, .012f, .12f, "e8d6a9");
                    var model = Actors.HandItem(1).body.CopyTo(city.root);
                    model.SetPos(X + x - .08f, .59f, Z + zz - .15f); model.SetHpr(26, 0, 84); model.transform.localScale = Vector3.one * .86f;
                }
            }
            display(-4.9f, -1.42f, 1.42f, 3.10f); display(-4.9f, 1.85f, 1.42f, 3.14f);
            display(2.6f, 4.46f, 3.55f, 1.37f);
            box(-4.92f, 1.24f, 2.9f, .40f, .20f, .49f, "434942", METAL);
            // A wall-mounted sales rack faces the door. Wooden rails hold non-interactive display models.
            foreach (int side in new[] { -1, 1 })
            {
                float zz = side * 4.45f;
                box(-9.75f, 2.17f, zz, .15f, 2.08f, 3.6f, "765e47");
                for (int j = 0; j < 8; j++) box(-9.658f, 2.15f, zz - 1.56f + j * .45f, .034f, 1.92f, .028f, "a18762");
                int[] slots = { 4, 2, 4 };
                for (int j = 0; j < 3; j++)
                {
                    float y = 1.58f + j * .55f;
                    foreach (float off in new[] { -.58f, .54f }) box(-9.52f, y - .04f, zz + off, .20f, .085f, .062f, "444741", METAL);
                    var (gunBody, gunAction) = Actors.HandItem(slots[j]); var n = gunBody.CopyTo(city.root);
                    if (gunAction) gunAction.CopyTo(n);
                    n.SetPos(X - 9.47f, y, Z + zz - .30f); n.transform.localScale = Vector3.one * 1.50f; n.SetHpr(0, (j % 2 == 0 ? 1 : -1) * 5, 0);
                }
            }
            // Shelves along the side wall stock boxed ammunition in separate rows.
            string[] boxes = { "a78653", "537567", "976950" };
            foreach (float yy in new[] { .44f, 1.02f, 1.62f })
            {
                box(2.0f, yy, -6.22f, 8.4f, .073f, .75f, "857359", METAL);
                for (int j = 0; j < 14; j++)
                {
                    float x = -1.8f + j * .58f;
                    box(x, yy + .16f, -6.18f, .43f, .24f, .43f, boxes[j % 3]);
                    box(x, yy + .17f, -5.956f, .25f, .11f, .014f, "e4d3a8");
                }
            }
            city.world.Barrier(X + 2f, Z - 6.20f, 8.4f, .80f, 1.9f);
            city.emitters.Add((X + 10.35f, Z, "dbc08c"));
            var roof = new Batch(); roof.Box(X, 3.95f, Z, 20.9f, .29f, 14.33f, "686f64", METAL);
            foreach (float zz in new[] { -3.65f, 3.65f })
                foreach (float xx in new[] { -4.4f, 3.6f }) roof.Box(X + xx, 3.756f, Z + zz, 3.24f, .065f, .16f, "fae9be", NEON);
            var top = Geo.Spawn(roof, "Gulf Arms ceiling", city.root);
            ShopArt.Glazed(panes, city.root, "armory display glass"); prints.Finish(city.root, "armory signs and cloth flag");
            return top;
        }
    }
}
