using System;
using System.Collections.Generic;
using UnityEngine;
using SundownCounty.Pil;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>door28_sets.py: Las Palmas, the pet shop, the Fuentes bungalow and the dressed television room.</summary>
    public static class Door28Sets
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 V(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        public static GameObject Attach(Batch mesh, GameObject parent, string name, Vector3 xyz = default)
        {
            var node = Geo.Spawn(mesh, name, parent.transform);
            node.SetPos(xyz);
            return node;
        }

        public static PilImage Poster(string label, (string paper, string ink, string accent) colors, string style)
        {
            var (paper, ink, accent) = colors;
            var im = new PilImage(384, 480, "RGB", paper);
            var d = new PilDraw(im);
            d.Rectangle(16, 16, 368, 464, null, ink, 3);
            if (style == "sun")
            {
                for (int y = 80; y < 253; y += 12)
                {
                    double span = Math.Sqrt(Math.Max(0, 90 * 90 - (y - 168) * (y - 168)));
                    d.Rectangle((float)(192 - span), y, (float)(192 + span), y + 8, accent);
                }
                foreach (var (x, y, h) in new[] { (54, 249, 42), (89, 241, 75), (139, 253, 56), (186, 252, 82), (252, 237, 44), (296, 242, 62) })
                    d.Rectangle(x, y, x + 34, y + h, ink);
                for (int y = 304; y < 358; y += 8) d.Line(54 + (y % 12), y, 329 - (y % 17), y, accent, 3);
            }
            else
            {
                for (int i = 0; i < 5; i++)
                {
                    int x = 45 + i * 56;
                    d.Polygon(i % 2 != 0 ? (Ink?)accent : ink, (x, 298), (x + 48, 116 + i % 2 * 24), (x + 67, 271));
                }
                d.Arc(75, 81, 297, 276, 190, 349, ink, 12);
            }
            ShopArt.Lettering(d, 192, 402, label, 27, ink);
            return im;
        }

        public static void Plant(Batch mesh, float x, float z, float height = 1.2f)
        {
            PeopleDetail.Loft(mesh, x, z, new[] { (.02f, .20f, .20f, 0f), (.33f, .25f, .25f, 0f), (.37f, .27f, .27f, 0f), (.40f, .25f, .25f, 0f) }, "bd7554", PAINT, 14);
            mesh.Tube(V(x, .39f, z), V(x, .41f, z), .22f, .22f, "563d31", PAINT, 14);
            for (int i = 0; i < 13; i++)
            {
                double a = i * 2.4;
                float h = height * (.64f + .36f * (i % 5) / 4f);
                float dx = (float)Math.Sin(a), dz = (float)Math.Cos(a);
                var start = V(x, .4f, z); var end = V(x + .33f * dx, h * .91f, z + .33f * dz);
                var center = V(x + .22f * dx, h, z + .22f * dz);
                mesh.Tube(start, center, .010f, .006f, "78954e", LEAF, 5);
                mesh.Quad(V(x + .04f * dx, h * .68f, z + .04f * dz), V(center.x + dz * .075f, h, center.z - dx * .075f),
                          end, V(center.x - dz * .075f, h - .045f, center.z + dx * .075f), i % 2 != 0 ? "599464" : "377b5a", LEAF);
            }
        }

        static void RugAndRubbish(Batch m)
        {
            var rng = new PyRandom(2808);
            m.Flat(.15f, .023f, 3.94f, 7.48f, 4.86f, "314f3c");
            m.Flat(.15f, .026f, 3.94f, 7.35f, 4.73f, "9d9a53");
            m.Flat(.15f, .029f, 3.94f, 7.19f, 4.58f, "396547");
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 34; i++)
                {
                    float x = -3.40f + i * .214f;
                    m.Flat(x, .026f, 3.94f + side * 2.47f, .038f, .105f, "b1a078");
                }
                for (int i = 0; i < 21; i++)
                {
                    float x = -3.26f + i * .338f, z = 3.94f + side * 2.17f;
                    m.Quad(V(x - .090f, .031f, z), V(x, .031f, z + .054f), V(x + .09f, .031f, z), V(x, .031f, z - .054f), "ac9955");
                }
            }
            string[] blood = { "713e35", "613a31", "7c453a" }, dirt = { "43513b", "716842", "514938", "304c36" };
            for (int j = 0; j < 120; j++)
            {
                double x = rng.Uniform(-3.17, 3.38), z = rng.Uniform(1.90, 6.09);
                if (j < 53)
                {
                    double a = rng.Random() * 6.28, r = Math.Pow(rng.Random(), 1.5) * .78;
                    x = .05 + Math.Cos(a) * r; z = 3.37 + Math.Sin(a) * r * .73;
                }
                string shade = rng.Choice(j < 53 ? blood : dirt);
                double radius = j < 53 ? rng.Uniform(.025, .14) : rng.Uniform(.025, .20);
                var vertices = new Vector3[8];
                double yy = .034 + j * .00001;
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI * 2 / 8, rr = radius * rng.Uniform(.65, 1.26);
                    vertices[k] = V(x + rr * Math.Cos(a) * 1.7, yy, z + rr * Math.Sin(a));
                }
                for (int k = 0; k < 8; k++) m.Quad(V(x, yy, z), vertices[k], vertices[(k + 1) % 8], V(x, yy, z), shade);
            }
            var shells = new[] { (-3.06f, 4.9f, .46f), (-3.36f, 4.12f, .35f), (-2.94f, 5.53f, .39f), (2.22f, 5.27f, .4f),
                                 (2.71f, 5.65f, .52f), (2.94f, 4.76f, .35f), (-1.65f, 2.04f, .34f), (1.54f, 5.83f, .33f), (2.36f, 2.22f, .27f) };
            for (int i = 0; i < shells.Length; i++)
            {
                var (x, z, r) = shells[i];
                string shell = new[] { "253334", "283333", "33403b" }[i % 3];
                PeopleDetail.Loft(m, x, z, new[] { (.035f, .62f * r, .62f * r, 0f), (.25f * r, .91f * r, r, 0f), (.75f * r, r, .92f * r, .025f),
                    (1.28f * r, .82f * r, .74f * r, .015f), (1.62f * r, .22f * r, .19f * r, .05f), (1.70f * r, .095f * r, .09f * r, .055f),
                    (1.90f * r, .19f * r, .14f * r, .06f) }, shell, RUBBER, 12);
                m.Tube(V(x, 1.67f * r, z + .05f), V(x + .02f, 1.72f * r, z + .05f), .10f * r, .112f * r, "a08d63", PAINT, 9);
                for (int j = 0; j < 5; j++)
                {
                    double a = j * 1.26;
                    m.Tube(V(x + .74 * r * Math.Sin(a), 1.28 * r, z + .66 * r * Math.Cos(a)), V(x + .17 * r * Math.Sin(a), 1.60 * r, z + .19 * r * Math.Cos(a)), .015f, .007f, "394943", RUBBER, 4);
                }
            }
            for (int i = 0; i < 23; i++)
            {
                float x = (float)rng.Uniform(-3.1, 3.15), z = (float)rng.Uniform(1.85, 5.94);
                if (i % 3 == 0)
                    m.Tube(V(x, .073f, z), V(x + .14f, .075f, z + .07f), .056f, .056f, new[] { "d8b75e", "b85a42", "abae97" }[i % 2 != 0 ? i % 3 : 1], METAL, 9);
                else
                    m.Quad(V(x - .085f, .038f, z - .10f), V(x + .09f, .04f, z - .075f), V(x + .12f, .046f, z + .11f), V(x - .06f, .060f, z + .081f),
                           new[] { "d9c9a7", "b7ae8e", "e3d7b7", "ae7751" }[i % 4]);
            }
            m.Box(1.28f, .14f, 4.84f, .48f, .22f, .35f, "ad8052"); m.Box(1.28f, .254f, 4.84f, .49f, .015f, .047f, "dbb780");
            // Owner adjustment: loose trash around the stain, framed by the new insert shot after "look what they've done".
            m.Box(-.64f, .046f, 3.02f, .43f, .036f, .43f, "c9a877"); m.Flat(-.64f, .066f, 3.02f, .36f, .36f, "a77f55");
            m.Quad(V(-.855f, .064f, 3.235f), V(-.425f, .064f, 3.235f), V(-.43f, .25f, 3.43f), V(-.86f, .25f, 3.43f), "d3b384");
            foreach (var (x0, z0, x1, z1, tint) in new[] { (.58f, 2.98f, .71f, 3.05f, "c03b2f"), (-.31f, 3.97f, -.22f, 4.08f, "d8b75e"),
                                                         (.36f, 3.71f, .41f, 3.84f, "2f6aa8"), (-.86f, 3.74f, -.75f, 3.70f, "c03b2f") })
            {
                m.Tube(V(x0, .066f, z0), V(x1, .068f, z1), .033f, .029f, tint, METAL, 9);
                m.Tube(V(x1, .068f, z1), V(x1 + (x1 - x0) * .08f, .068f, z1 + (z1 - z0) * .08f), .025f, .025f, "c7c9c4", METAL, 9);
            }
            foreach (var (x, z, a) in new[] { (-.12f, 3.66f, .4f), (.08f, 3.92f, 1.9f), (.27f, 3.58f, 2.6f), (-.41f, 3.31f, .9f), (.49f, 4.02f, 2.2f), (.18f, 3.18f, 1.2f) })
                m.Tube(V(x, .036f, z), V(x + .048f * Mathf.Cos(a), .036f, z + .048f * Mathf.Sin(a)), .0065f, .0065f, "e8dcc2", PAINT, 6);
            PeopleDetail.Oval(m, -.05f, .07f, 2.93f, .062f, .05f, .058f, "e2dccb", PAINT, 9);
            PeopleDetail.Oval(m, .66f, .07f, 3.61f, .055f, .046f, .06f, "d8d0bd", PAINT, 9);
            m.Tube(V(-.48f, .035f, 3.79f), V(-.48f, .062f, 3.79f), .085f, .07f, "7f878b", METAL, 12);
            m.Flat(-.38f, .033f, 3.86f, .2f, .13f, "4c4b48");
            m.Tube(V(.71f, .075f, 3.30f), V(.79f, .075f, 3.42f), .045f, .04f, "efe9dc", PAINT, 10);
            m.Tube(V(.79f, .075f, 3.42f), V(.81f, .075f, 3.45f), .047f, .047f, "c23e33", PAINT, 10);
        }

        static GameObject Apartment(CityView city)
        {
            var root = Geo.Node("Las Palmas / unit 28", city.root);
            root.SetPos(Sites.AX, .13f, Sites.AZ);
            var m = new Batch(); var prints = new Prints();
            const string plaster = "e5b644", trim = "ffdb71";
            void solid(float x, float z, float w, float d, float h) => city.world.Barrier(Sites.AX + x, Sites.AZ + z, w, d, h);
            m.Box(0, -.053f, 2, 34, .10f, 21, "c09478", CEMENT);
            for (int x = -16; x < 17; x += 2) m.Flat(x, -.001f, -2, .019f, 4, "ac7c66");
            // Wings and upper floors wrap the playable doorway, leaving a real volume for the cameras.
            foreach (int side in new[] { -1, 1 })
            {
                float x = 10.25f * side;
                m.Box(x, 1.55f, 3.48f, 10.65f, 3.1f, 7.0f, plaster, PLASTER); solid(x, 3.48f, 10.65f, 7f, 3.12f);
            }
            m.Box(0, 7.37f, 4.95f, 31.3f, 8.42f, 10.1f, plaster, PLASTER);
            city.world.Barrier(Sites.AX, Sites.AZ + 4.95f, 31.3f, 10.1f, 11.71f, 3.29f);
            m.Box(0, 11.72f, 4.95f, 31.85f, .29f, 10.67f, trim);
            m.Box(0, 12.18f, 7.42f, 12.87f, .86f, 4.82f, "ddaa48", PLASTER);
            m.Box(0, 1.61f, 7.07f, 9.9f, 3.22f, .18f, "b2493d", PLASTER); solid(0, 7.06f, 10f, .28f, 12);
            foreach (float x in new[] { -4.86f, 4.86f })
            {
                m.Box(x, 1.56f, 3.48f, .18f, 3.14f, 7.1f, "ac4236", PLASTER); solid(x, 3.48f, .20f, 7.1f, 12);
            }
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 2.80f;
                m.Box(x, 1.55f, 0, 4.04f, 3.10f, .22f, plaster, PLASTER); solid(x, 0, 4.04f, .24f, 12);
                m.Box(x, 1.56f, .137f, 4.04f, 3.06f, .038f, "b5483c", PLASTER);
            }
            m.Box(0, 2.83f, .015f, 1.6f, .64f, .22f, plaster, PLASTER);
            solid(0, 0, 1.55f, .19f, 2.55f);
            LasPalmas.Frontage(city, m, root, (b, x, z, h) => Plant(b, x, z, h));
            foreach (float x in new[] { -.82f, .82f }) m.Box(x, 1.25f, -.055f, .14f, 2.50f, .30f, "64856a");
            m.Box(0, 2.53f, -.055f, 1.79f, .16f, .30f, "668469");
            m.Box(1.20f, 1.54f, -.146f, .54f, .35f, .065f, "244d44");
            var plate = new PilImage(256, 152, "RGB", "#22463e"); var d = new PilDraw(plate); d.RoundedRectangle(5, 5, 250, 146, 8, null, "#d7b56f", 5);
            ShopArt.Lettering(d, 128, 71, "28", 99, "#ffedbe");
            int p = prints.Image(plate); prints.Face(p, V(1.20f, 1.54f, -.183f), .53f, .33f, new Vector2(0, -1));
            m.Box(1.11f, 1.19f, -.16f, .11f, .22f, .1f, "60483b", METAL);
            m.Box(1.11f, 1.20f, -.225f, .062f, .074f, .034f, "ffd595", NEON);
            m.Box(-1.12f, 2.10f, -.24f, .19f, .34f, .21f, "ffe1a3", NEON);
            m.Box(-1.12f, 2.29f, -.24f, .25f, .055f, .26f, "566657");
            foreach (int side in new[] { -1, 1 })
            {
                m.Box(side * 4.72f, .34f, 3.47f, .13f, .67f, 6.96f, "804239", BRICK);
                m.Box(side * 4.70f, .70f, 3.47f, .14f, .075f, 6.96f, "e1af79");
            }
            m.Box(0, .32f, 6.925f, 9.65f, .64f, .08f, "864538", BRICK); m.Box(0, .68f, 6.88f, 9.65f, .07f, .1f, "e1af79");
            m.Box(0, 3.05f, 3.49f, 9.66f, .07f, 6.98f, "e0b890", PLASTER);
            m.Flat(0, .008f, 3.49f, 9.64f, 6.96f, "c19a73", BRICK, .71f);
            RugAndRubbish(m);
            // Oak television console, curved glass CRT, rabbit ears and two woven speakers.
            m.Box(1.05f, .32f, 6.42f, 2.68f, .54f, .76f, "734631"); m.Box(1.05f, .62f, 6.42f, 2.8f, .075f, .80f, "bc8959");
            foreach (float x in new[] { .34f, 1.76f })
            {
                m.Box(x, .35f, 6.023f, 1.23f, .36f, .036f, "9a6143"); m.Box(x, .39f, 5.997f, .22f, .034f, .04f, "e1ba75", METAL);
            }
            m.Box(.92f, 1.12f, 6.31f, 1.40f, .95f, .61f, "73574d");
            m.Box(.84f, 1.13f, 5.993f, 1.05f, .76f, .044f, "283d3f");
            m.Box(.84f, 1.13f, 5.966f, .94f, .64f, .036f, "819a91", GLASS);
            for (int j = 0; j < 10; j++) m.Box(.84f, .875f + j * .054f, 5.943f, .87f, .009f, .011f, "829f92");
            foreach (float yy in new[] { 1.24f, 1.05f }) m.Tube(V(1.49f, yy, 6.0f), V(1.49f, yy, 5.953f), .055f, .055f, "c7b693", METAL, 10);
            foreach (int s in new[] { -1, 1 })
            {
                m.Tube(V(.94f, 1.60f, 6.40f), V(.94f + s * .40f, 2.04f, 6.45f), .014f, .007f, "acb4a4", METAL, 7);
                m.Box(.97f + s * 1.01f, .9f, 6.34f, .35f, .52f, .38f, "503c36");
                m.Tube(V(.97f + s * 1.01f, .9f, 6.152f), V(.97f + s * 1.01f, .9f, 6.129f), .12f, .12f, "75695a", PAINT, 12);
            }
            // Low sofa along the west wall and a plant visible on entry.
            m.Box(-4.26f, .39f, 3.82f, .88f, .61f, 2.73f, "b77a4d");
            m.Box(-4.62f, .79f, 3.82f, .23f, .75f, 2.70f, "c58955");
            foreach (float z in new[] { 2.48f, 5.16f }) m.Box(-4.24f, .61f, z, .91f, .52f, .22f, "b9774a");
            foreach (float z in new[] { 3.17f, 3.85f, 4.52f })
            {
                m.Box(-4.18f, .67f, z, .67f, .18f, .61f, "d39b64");
                for (int i = 0; i < 3; i++) m.Box(-4.16f, .771f, z - .19f + i * .18f, .56f, .012f, .021f, "ba8054");
            }
            foreach (var (x, z) in new[] { (-2.5f, 1f), (3.99f, 6.22f) }) Plant(m, x, z, 1.28f);
            string[] titles = { "BAILAMOS", "COSTA DEL SOL", "TROPICANA", "LA NOCHE" };
            foreach (int side in new[] { -1, 1 })
                for (int k = 0; k < 2; k++)
                {
                    float z = 2.02f + 2.80f * k;
                    m.Box(side * 4.72f, 1.94f, z, .09f, 1.04f, .88f, "6e4936");
                    var art = Poster(titles[k + (side > 0 ? 2 : 0)], k == 0 ? ("#e7bc89", "#723f3e", "#4b8981") : ("#f0c483", "#37585b", "#ac5a43"), k == 0 ? "sun" : "fan");
                    prints.Face(prints.Image(art), V(side * 4.657f, 1.94f, z), .80f, .96f, new Vector2(-side, 0));
                }
            // A pleated green-shaded window balances the reverse angle toward the door.
            m.Box(3f, 1.66f, .182f, 1.73f, 1.12f, .075f, "7c583f");
            for (int j = 0; j < 9; j++) m.Box(3f, 1.22f + j * .111f, .234f, 1.61f, .075f, .08f, "94aa88");
            foreach (var (x, z) in new[] { (-.45f, 3.15f), (3.65f, 1.27f) })
            {
                m.Tube(V(x, 3.02f, z), V(x, 2.67f, z), .012f, .013f, "4c413c", PAINT, 6);
                m.Tube(V(x, 2.45f, z), V(x, 2.68f, z), .245f, .066f, "d98a4d", PAINT, 16);
                m.Tube(V(x, 2.435f, z), V(x, 2.46f, z), .217f, .22f, "ffe3ac", NEON, 16);
            }
            Attach(m, root, "paint, upholstery and apartment dressing");
            prints.Finish(root.transform, "Las Palmas printed artwork");
            var door = new Batch();
            LasPalmas.GreenDoor(door, .754f, 0, 0, 1.51f, 2.40f, true);
            var pivot = Geo.Node("door 28 hinge", root); pivot.SetPos(-.754f, .013f, 0);
            Attach(door, pivot, "green paneled door");
            var numerals = new Prints();
            var num = new PilImage(224, 112, "RGB", "#305a46"); var dd = new PilDraw(num);
            ShopArt.Lettering(dd, 112, 52, "28", 82, "#f3d38c");
            numerals.Face(numerals.Image(num), V(.755f, 2.08f, -.100f), .52f, .261f, new Vector2(0, -1));
            numerals.Finish(pivot.transform, "brass apartment numerals");
            return pivot;
        }

        static void PetShop(CityView city)
        {
            float x = Sites.PET_LOT.x, z = Sites.PET_LOT.y, f = z - 11.2f;
            var root = Geo.Node("Good Dog / pet pickup", city.root); root.SetPos(x, .13f, f);
            var m = new Batch(); var pr = new Prints();
            m.Box(0, 1.94f, 4.10f, 15.8f, 3.88f, 8.2f, "e5c491", PLASTER); city.world.Barrier(x, f + 4.1f, 15.8f, 8.2f, 4.25f);
            m.Box(0, 4.03f, 4.1f, 16.14f, .29f, 8.52f, "46766e");
            m.Flat(0, 0f, -2.42f, 16.8f, 4.85f, "d8bfa0", CEMENT);
            foreach (float sx in new[] { -5.36f, -2.56f, 4.98f })
            {
                m.Box(sx, 1.55f, -.065f, 2.41f, 1.86f, .1f, "487575", GLASS);
                m.Box(sx, 1.55f, -.14f, .075f, 1.9f, .055f, "e7d6aa");
                m.Box(sx, .63f, -.12f, 2.54f, .14f, .22f, "e4d2ae");
            }
            m.Box(1.87f, 1.56f, -.069f, 2.45f, 1.54f, .12f, "315652");
            m.Box(1.87f, .89f, -.27f, 2.78f, .13f, .58f, "bb7956");
            m.Box(0, 2.80f, -.42f, 16.1f, .17f, 1.19f, "477c71");
            for (int k = 0; k < 24; k++) m.Box(-7.72f + k * .67f, 2.71f, -1.02f, .66f, .23f, .055f, k % 2 != 0 ? "e7d9ad" : "58a397");
            var art = ShopArt.SignCard("GOOD DOG", "PET SUPPLY   /   ADOPTIONS", "#305d57", "#fff0cc", "#e6ae68");
            pr.Face(pr.Image(art), V(0, 3.50f, -.082f), 7.74f, 1.06f, new Vector2(0, -1));
            pr.Face(pr.Image(ShopArt.SignCard("PICKUP", "RING FOR SERVICE", "#9c533f", "#fff1ce", "#f5ce86")), V(1.9f, 1.58f, -.14f), 1.83f, .55f, new Vector2(0, -1));
            for (int k = 0; k < 4; k++)
            {
                float sx = -5.55f + k * .54f;
                m.Box(sx, .55f, -.58f, .47f, 1.02f, .45f, k % 2 == 0 ? "bba16a" : "8d9b62");
                m.Box(sx, .61f, -.824f, .31f, .31f, .018f, "f2cc87");
            }
            Attach(m, root, "shopfront and pickup window"); pr.Finish(root.transform, "Good Dog shop signs");
        }

        /// <summary>Owner adjustment: a semi-tall brick and glass block behind Las Palmas, so the apartments sit in a denser
        /// skyline. Seven storeys of red brick with a full-height glazed bay on both long faces and a street lobby on the north.</summary>
        static void BrickTower(CityView city)
        {
            var root = Geo.Node("Las Palmas / brick and glass block", city.root);
            root.SetPos(Sites.AX, .13f, Sites.AZ);
            var m = new Batch(); var glass = new Batch();
            const float south = 19.5f, north = 33f, half = 15f, cz = (south + north) / 2, depth = north - south, top = 23.4f;
            const string brick = "8b4a37", trim = "b0674c", stone = "d8cfc0", dark = "34444c";
            m.Box(0, top / 2, cz, half * 2, top, depth, brick, BRICK, 2.4f, (Tint)"6e5c52");
            m.Box(0, 2.1f, cz, half * 2 + .2f, 4.2f, depth + .2f, "5f4037", BRICK, 2.4f);
            m.Box(0, 4.32f, cz, half * 2 + .3f, .26f, depth + .3f, trim, BRICK);
            m.Box(0, top + .1f, cz, half * 2 + .5f, .3f, depth + .5f, stone, CEMENT);
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(0, top + .62f, cz + s * (depth / 2 - .1f), half * 2 + .2f, .75f, .22f, "7d4232", BRICK);
                m.Box(s * (half - .1f), top + .62f, cz, .22f, .75f, depth, "7d4232", BRICK);
            }
            foreach (var (face, sign) in new[] { (south, -1), (north, 1) })
            {
                float z = face + sign * .04f;
                // The glazed bay: tinted glass over every upper floor, mullions every 1.6 m and dark spandrels at each slab.
                glass.Box(0, (4.2f + top) / 2, face + sign * .03f, 6.4f, top - 4.2f, .1f, "5a8190");
                for (int k = 0; k <= 4; k++) m.Box(-3.2f + k * 1.6f, (4.2f + top) / 2, z + sign * .05f, .09f, top - 4.2f, .1f, "3b4248", METAL);
                for (int f = 1; f <= 6; f++) m.Box(0, 4.2f + f * 3.2f - .22f, z + sign * .06f, 6.5f, .44f, .1f, dark, METAL);
                for (int f = 0; f < 6; f++)
                {
                    float y = 4.2f + f * 3.2f + 1.55f;
                    foreach (float x in new[] { 4.9f, 7.4f, 9.9f, 12.4f })
                        foreach (int side in new[] { -1, 1 })
                        {
                            float xx = side * x;
                            glass.Box(xx, y, face + sign * .015f, 1.42f, 1.7f, .06f, "6b8c96");
                            m.Box(xx, y - .92f, face + sign * .09f, 1.64f, .12f, .2f, stone, CEMENT);
                            m.Box(xx, y + .94f, face + sign * .04f, 1.6f, .17f, .1f, trim, BRICK);
                            m.Box(xx, y, face + sign * .035f, .06f, 1.7f, .05f, "e1d9c8");
                        }
                }
            }
            foreach (int side in new[] { -1, 1 })
                for (int f = 0; f < 6; f++)
                    foreach (float z in new[] { 23f, 29.5f })
                    {
                        float y = 4.2f + f * 3.2f + 1.55f, x = side * (half + .015f);
                        glass.Box(x, y, z, .06f, 1.7f, 1.42f, "6b8c96");
                        m.Box(side * (half + .09f), y - .92f, z, .2f, .12f, 1.64f, stone, CEMENT);
                        m.Box(side * (half + .04f), y + .94f, z, .1f, .17f, 1.6f, trim, BRICK);
                    }
            // Street lobby on the north face and service doors toward the Las Palmas walk.
            glass.Box(0, 1.85f, north + .05f, 8.8f, 3.1f, .08f, "4f7280");
            for (int k = 0; k <= 4; k++) m.Box(-4.4f + k * 2.2f, 1.85f, north + .1f, .1f, 3.1f, .1f, "2f3539", METAL);
            m.Box(0, 3.55f, north + .9f, 7.2f, .18f, 1.8f, "2f3a3f", METAL);
            m.Box(0, 3.46f, north + 1.79f, 7.2f, .05f, .05f, "ffe6b0", NEON);
            foreach (float x in new[] { -9f, 9f })
            {
                m.Box(x, 1.25f, south - .06f, 1.25f, 2.5f, .1f, "4a4f4d", METAL);
                m.Box(x, 2.68f, south - .2f, .3f, .22f, .22f, "ffe1a3", NEON);
            }
            // Rooftop water tank, stair bulkhead and condensers break the silhouette above Las Palmas.
            m.Tube(V(-8f, top, 29f), V(-8f, top + 2.8f, 29f), 1.3f, 1.3f, "6d5a47", PAINT, 14);
            m.Tube(V(-8f, top + 2.8f, 29f), V(-8f, top + 3.5f, 29f), 1.35f, .2f, "5a4a3c", PAINT, 14);
            foreach (float x in new[] { -9.1f, -6.9f })
                foreach (float z in new[] { 27.9f, 30.1f }) m.Tube(V(x, top, z), V(x, top + .4f, z), .08f, .08f, "3d3a36", METAL, 6);
            m.Box(-1.5f, top + 1.6f, 29.6f, 3.4f, 3.2f, 3.2f, "7f4636", BRICK);
            foreach (float x in new[] { 4.5f, 8.2f }) m.Box(x, top + .8f, 23.8f, 2.6f, 1.6f, 2.2f, "a7aaa6", METAL);
            city.world.Barrier(Sites.AX, Sites.AZ + cz, half * 2 + .2f, depth + .2f, top + 1.2f);
            Attach(m, root, "brick, stone and steel");
            ShopArt.Glazed(glass, root.transform, "curtain wall glazing");
        }

        /// <summary>Owner adjustment: Club La Cueva and its alley replace the Fuentes bungalow. The crew's back room keeps the
        /// bungalow's interior layout behind the alley door, so the dog's run and the crew's exit keep their timing.</summary>
        static FuentesDoor ClubLaCueva(CityView city)
        {
            var w = city.world;
            var root = Geo.Node("Club La Cueva", city.root); root.SetPos(0, .13f, 0);
            var m = new Batch(); var pr = new Prints();
            void block(float x0, float x1, float z0, float z1, float h, Tint tint, int mat = PLASTER, bool solid = true)
            {
                m.Box((x0 + x1) / 2, h / 2, (z0 + z1) / 2, x1 - x0, h, z1 - z0, tint, mat, 3.3f, (Tint)"3a3640");
                if (solid) w.Barrier((x0 + x1) / 2, (z0 + z1) / 2, x1 - x0, z1 - z0, h + .15f);
            }
            const string paint = "2d2b35", band = "5a2c52";
            const float west = -373f, front = 11.6f, back = 42f, roomBack = -359.5f, h = 7.4f;
            float aw = Sites.ALLEY_WEST, ae = Sites.ALLEY_EAST;
            // Club shell around the back room, with a recessed fire exit on the alley wall.
            block(west, roomBack, front, back, h, paint);
            block(roomBack, aw, front, 17.8f, h, paint);
            block(roomBack, -353.1f, 30.2f, back, h, paint);
            block(-353.1f, aw, 30.2f, 32.6f, h, paint);
            block(-353.1f, aw, 33.8f, back, h, paint);
            m.Box(-352.45f, (2.36f + h) / 2, 33.2f, 1.3f, h - 2.36f, 1.2f, paint, PLASTER);
            m.Box(-353.05f, 1.2f, 33.2f, .1f, 2.4f, 1.2f, "18171c");
            foreach (float z in new[] { 32.62f, 33.78f }) m.Box(-352.45f, 1.2f, z, 1.3f, 2.4f, .04f, "1f1e24");
            m.Box(roomBack / 2 + aw / 2, 5.2f, 24f, aw - roomBack, 4.4f, 12.4f, paint, PLASTER);
            m.Box((west + aw) / 2, h + .08f, (front + back) / 2, aw - west + .3f, .16f, back - front + .3f, "3d3b45");
            m.Box((west + aw) / 2, 3.62f, front - .04f, aw - west, .24f, .08f, band);
            m.Box(aw + .04f, 3.62f, (front + back) / 2, .08f, .24f, back - front, band);
            // Street front: padded double door, a pink-trimmed awning, the neon name and boarded rooms upstairs.
            m.Box(-364f, 1.2f, front - .05f, 2.1f, 2.4f, .1f, "19181e");
            foreach (float x in new[] { -364.53f, -363.47f }) m.Box(x, 1.2f, front - .11f, .03f, .5f, .04f, "c9a65d", METAL);
            m.Box(-364f, 2.5f, front - .06f, 2.4f, .16f, .12f, "c9a65d", METAL);
            m.Box(-364f, 2.86f, front - .72f, 3.3f, .12f, 1.44f, "5b1f3a");
            m.Box(-364f, 2.79f, front - 1.43f, 3.3f, .05f, .05f, "ff6fb0", NEON);
            foreach (float x in new[] { -369.6f, -358.6f, -355.2f })
            {
                m.Box(x, 1.55f, front - .03f, 2.2f, 1.5f, .06f, "1c2229", GLASS);
                m.Box(x, 1.55f, front - .08f, 1.2f, .32f, .03f, x < -360 ? "7ff0ff" : "ffcf6a", NEON);
            }
            foreach (float x in new[] { -370.5f, -366.5f, -361.5f, -357.5f, -354f })
            {
                m.Box(x, 5.35f, front - .03f, 1.7f, 1.55f, .06f, "a78a5f");
                for (int k = 0; k < 4; k++) m.Box(x - .63f + k * .42f, 5.35f, front - .08f, .045f, 1.6f, .045f, "4a4c52", METAL);
            }
            m.Box(-362.4f, 4.55f, front - .07f, 8.4f, 2.0f, .1f, "120d16");
            foreach (var (dy, wide) in new[] { (-1.02f, 8.5f), (1.02f, 8.5f) }) m.Box(-362.4f, 4.55f + dy, front - .13f, wide, .06f, .06f, "ff5fa8", NEON);
            foreach (float dx in new[] { -4.24f, 4.24f }) m.Box(-362.4f + dx, 4.55f, front - .13f, .06f, 2.1f, .06f, "ff5fa8", NEON);
            pr.Face(pr.Image(ShopArt.SignCard("LA CUEVA", "CLUB   /   CALLE SOL", "#140c18", "#ff8fd0", "#7fe9ff")), V(-362.4f, 4.55f, front - .125f), 7.9f, 1.86f, new Vector2(0, -1));
            // The neighbouring corner block: a shuttered liquor store whose back wall forms the other side of the alley.
            const float eastEnd = -331f, eastBack = 38f, eh = 6.4f;
            block(ae, eastEnd, front, eastBack, eh, "7a4a3c", BRICK);
            m.Box((ae + eastEnd) / 2, eh + .1f, (front + eastBack) / 2, eastEnd - ae + .25f, .2f, eastBack - front + .25f, "5c3a30");
            m.Box(-339.1f, 1.6f, front - .05f, 6.5f, 2.6f, .1f, "8d8f8c", METAL);
            for (int k = 0; k < 12; k++) m.Box(-339.1f, .45f + k * .215f, front - .11f, 6.5f, .03f, .02f, "6d6f6c", METAL);
            pr.Face(pr.Image(ShopArt.SignCard("LICORES", "CHEQUES   /   LOTERIA", "#2d4d6b", "#fff1c9", "#f2c46f")), V(-339.1f, 3.6f, front - .07f), 6.2f, 1.2f, new Vector2(0, -1));
            m.Box(ae - .05f, 1.15f, 18.5f, .1f, 2.3f, 1.05f, "4e5652", METAL);
            m.Box(ae - .32f, 2.75f, 27.2f, .64f, .6f, .9f, "a5a9a6", METAL);
            for (int k = 0; k < 5; k++) m.Box(ae - .65f, 2.75f, 26.85f + k * .18f, .02f, .5f, .04f, "6f7472", METAL);
            m.Tube(V(ae - .12f, .2f, 35.6f), V(ae - .12f, eh, 35.6f), .07f, .07f, "5e6460", METAL, 8);
            foreach (float z in new[] { 15.2f, 22.8f, 31.4f })
            {
                m.Box(ae - .03f, 4.1f, z, .06f, .9f, 1.1f, "1d2328", GLASS);
                for (int k = 0; k < 3; k++) m.Box(ae - .08f, 4.1f, z - .36f + k * .36f, .04f, .95f, .04f, "4a4c52", METAL);
            }
            // The alley: patched asphalt, oil and a puddle under the lamp, closed by a chain-link fence.
            m.Flat(Sites.ALLEY_X, .004f, (10.8f + Sites.ALLEY_END) / 2, ae - aw, Sites.ALLEY_END - 10.8f, "3b3c42", ASPHALT, 4);
            foreach (var (x, z, sx, sz, tint) in new[] { (-350.1f, 26.4f, 1.1f, .8f, "2b2c30"), (-348.4f, 17.2f, .9f, 1.3f, "2f3034"), (-349.2f, 30.8f, 1.4f, .7f, "29292d") })
                m.Flat(x, .007f, z, sx, sz, tint);
            m.Flat(-349.0f, .009f, 24.9f, 1.25f, .9f, "4a5866", GLASS);
            m.Box(Sites.ALLEY_X, .012f, 28.5f, .5f, .02f, .5f, "4b4f52", METAL);
            for (int k = 0; k <= 6; k++) m.Tube(V(aw + k * (ae - aw) / 6, .0f, Sites.ALLEY_END), V(aw + k * (ae - aw) / 6, 2.3f, Sites.ALLEY_END), .03f, .03f, "8b9294", METAL, 6);
            foreach (float y in new[] { .1f, 1.15f, 2.28f }) m.Box(Sites.ALLEY_X, y, Sites.ALLEY_END, ae - aw, .04f, .04f, "8b9294", METAL);
            for (int k = 0; k < 22; k++) m.Box(aw + .1f + k * .205f, 1.2f, Sites.ALLEY_END, .012f, 2.2f, .012f, "a3a9aa", METAL);
            w.Barrier(Sites.ALLEY_X, Sites.ALLEY_END, ae - aw, .14f, 2.45f);
            // The dumpster beside the alley door, with bags piled against its far side.
            var bin = Sites.Club(-2.45f, -.65f);
            m.Box(bin.x, .68f, bin.y, 1.08f, 1.06f, 1.88f, "2f5d4a", METAL);
            m.Box(bin.x, .2f, bin.y, 1.12f, .12f, 1.92f, "274d3e", METAL);
            foreach (float dz in new[] { -.47f, .47f })
                m.Quad(V(bin.x - .56f, 1.23f, bin.y + dz - .46f), V(bin.x - .56f, 1.23f, bin.y + dz + .46f), V(bin.x + .58f, 1.29f, bin.y + dz + .46f), V(bin.x + .58f, 1.29f, bin.y + dz - .46f), "24473a", METAL, null, new Vector3(0, 1, 0));
            foreach (float dz in new[] { -.97f, .97f }) m.Box(bin.x + .1f, .78f, bin.y + dz, .7f, .05f, .05f, "3d3f3c", METAL);
            foreach (float dx in new[] { -.42f, .42f })
                foreach (float dz in new[] { -.8f, .8f }) m.Tube(V(bin.x + dx, .14f, bin.y + dz), V(bin.x + dx, .02f, bin.y + dz), .055f, .055f, "222222", RUBBER, 8);
            w.Barrier(bin.x, bin.y, 1.15f, 1.95f, 1.32f);
            foreach (var (dx, dz, s) in new[] { (.1f, -1.45f, .42f), (.58f, -1.62f, .36f), (.25f, -2.1f, .4f), (.62f, 1.18f, .3f) })
                PeopleDetail.Loft(m, bin.x + dx, bin.y + dz, new[] { (.03f, .62f * s, .62f * s, 0f), (.25f * s, .91f * s, s, 0f), (.75f * s, s, .92f * s, .025f),
                    (1.28f * s, .82f * s, .74f * s, .015f), (1.62f * s, .22f * s, .19f * s, .05f), (1.9f * s, .17f * s, .13f * s, .06f) }, "1f2526", RUBBER, 12);
            foreach (var (z, hgt) in new[] { (29.4f, .62f), (30.15f, .62f), (29.8f, 1.24f) })
                m.Box(ae - .45f, hgt - .31f, z, .72f, .6f, .72f, "9a7a52");
            m.Box(ae - .62f, .07f, 32.3f, 1.0f, .12f, 1.2f, "b29467");
            // Graffiti on both walls of the alley.
            var tag = new PilImage(512, 256, "RGB", "#7a4a3c"); var td = new PilDraw(tag);
            ShopArt.Lettering(td, 256, 118, "FUENTES", 96, "#2f2a2c"); ShopArt.Lettering(td, 250, 112, "FUENTES", 96, "#d7dd4d");
            ShopArt.Lettering(td, 330, 205, "C/S", 44, "#e8eef0");
            pr.Face(pr.Image(tag), V(ae - .015f, 1.7f, 23.4f), 3.4f, 1.7f, new Vector2(-1, 0));
            var tag2 = new PilImage(512, 256, "RGB", "#2d2b35"); var t2 = new PilDraw(tag2);
            ShopArt.Lettering(t2, 256, 128, "LA CUEVA", 78, "#ff6fb0"); ShopArt.Lettering(t2, 256, 210, "XIII", 46, "#9fe8ff");
            pr.Face(pr.Image(tag2), V(aw + .015f, 2.1f, 15.4f), 3.0f, 1.5f, new Vector2(1, 0));
            Attach(m, root, "club, liquor store and alley"); pr.Finish(root.transform, "club signs and graffiti");

            // The crew's back room, in the bungalow's door-local frame.
            var hall = Geo.Node("La Cueva / alley door", city.root);
            hall.SetPos(Sites.CLUB_DOOR.x, .13f, Sites.CLUB_DOOR.y); hall.SetH(90);
            var r = new Batch(); var rp = new Prints();
            void wall(float dx, float dz, float wd, float d, float hh = 2.98f)
            {
                r.Box(dx, hh / 2, dz, wd, hh, d, "8f7d6c", PLASTER);
                var c = Sites.Club(dx, dz); w.Barrier(c.x, c.y, d, wd, hh + .13f);
            }
            foreach (int side in new[] { -1, 1 })
            {
                wall(side * 3.59f, .05f, 5.22f, .1f);
                r.Box(side * 3.59f, 1.49f, -.05f, 5.22f, 2.98f, .1f, paint, PLASTER);
                wall(side * 6.11f, 3.84f, .18f, 7.68f);
            }
            wall(0, 7.60f, 12.40f, .19f);
            r.Box(0, 2.67f, .05f, 2.06f, .62f, .1f, "8f7d6c", PLASTER); r.Box(0, 2.67f, -.05f, 2.06f, .62f, .1f, paint, PLASTER);
            var header = Sites.Club(0, 0); w.Barrier(header.x, header.y, .19f, 2.06f, 3.12f, 2.49f);
            foreach (float dx in new[] { -.96f, .96f }) r.Box(dx, 1.17f, -.09f, .12f, 2.35f, .20f, "5d6460", METAL);
            r.Box(0, 2.35f, -.09f, 2.07f, .12f, .20f, "5d6460", METAL);
            r.Box(0, 3.05f, -.2f, .24f, .3f, .22f, "ffe1a3", NEON);
            for (int k = 0; k < 3; k++) r.Box(-.08f + k * .08f, 3.05f, -.32f, .02f, .32f, .02f, "3c3e40", METAL);
            r.Box(0, 3.24f, -.22f, .32f, .05f, .3f, "3c3e40", METAL);
            r.Box(9.2f, 2.66f, -.2f, .24f, .3f, .22f, "ffd59a", NEON);
            r.Flat(0, .012f, 3.83f, 12.12f, 7.50f, "6c6862", CEMENT, .8f);
            r.Box(0, 2.96f, 3.83f, 12.2f, .10f, 7.52f, "5d5650");
            foreach (var (x, z, sx, sz) in new[] { (-1.2f, 2.4f, 1.6f, 1.1f), (2.3f, 5.6f, 1.2f, .8f), (-3.9f, 5.9f, 1.4f, 1.0f) }) r.Flat(x, .016f, z, sx, sz, "56524d");
            // The return wall conceals a real side passage where the dog leaves view.
            wall(3.71f, 4.78f, 4.78f, .17f, 2.85f);
            r.Box(3.72f, .15f, 4.67f, 4.75f, .28f, .05f, "5f554c");
            // Count table, cash and product; a sagging couch; crates; a beer sign over everything.
            r.Box(-3.75f, .77f, 2.55f, 1.7f, .07f, .95f, "6b4a33");
            foreach (float dx in new[] { -.75f, .75f }) foreach (float dz in new[] { -.38f, .38f }) r.Box(-3.75f + dx, .37f, 2.55f + dz, .06f, .74f, .06f, "4a3424");
            for (int k = 0; k < 5; k++) r.Box(-4.25f + (k % 3) * .2f, .855f + (k / 3) * .09f, 2.4f + (k / 3) * .05f, .17f, .09f, .08f, "6f9a62");
            for (int k = 0; k < 3; k++) r.Box(-3.35f, .86f + k * .1f, 2.7f, .26f, .1f, .18f, "ece8dc");
            r.Box(-3.0f, .83f, 2.32f, .22f, .05f, .2f, "c7ccce", METAL);
            foreach (float dx in new[] { -.1f, .12f }) r.Tube(V(-3.95f + dx, .81f, 2.85f), V(-3.95f + dx, 1.05f, 2.85f), .03f, .018f, "3f6e46", GLASS, 9);
            r.Box(-5.55f, .38f, 4.6f, .95f, .55f, 2.6f, "54394a");
            r.Box(-5.95f, .8f, 4.6f, .22f, .75f, 2.6f, "5c3e52");
            foreach (float z in new[] { 3.35f, 5.85f }) r.Box(-5.5f, .6f, z, .95f, .45f, .2f, "4e3444");
            foreach (var (x, z, y) in new[] { (5.35f, .95f, .31f), (5.35f, 1.75f, .31f), (5.35f, 1.35f, .93f) }) r.Box(x, y, z, .62f, .62f, .62f, "8f7048");
            r.Box(-2.4f, 1.95f, 7.47f, 1.4f, .5f, .05f, "1b1517");
            r.Box(-2.4f, 1.95f, 7.43f, 1.2f, .32f, .03f, "ffd06a", NEON);
            foreach (var (dx, dz) in new[] { (-.45f, 3.15f), (-3.6f, 2.7f) })
            {
                r.Tube(V(dx, 2.92f, dz), V(dx, 2.55f, dz), .008f, .008f, "2c2a28", PAINT, 6);
                r.Tube(V(dx, 2.47f, dz), V(dx, 2.56f, dz), .06f, .03f, "fff1c9", NEON, 10);
            }
            var poster = new PilImage(320, 420, "RGB", "#d8c39a"); var pd = new PilDraw(poster);
            ShopArt.Lettering(pd, 160, 150, "SE BUSCA", 54, "#5b2a24"); ShopArt.Lettering(pd, 160, 300, "$$$", 80, "#2f4f39");
            rp.Face(rp.Image(poster), V(3.2f, 1.6f, 7.48f), .8f, 1.05f, new Vector2(0, -1));
            Attach(r, hall, "back room and alley door frame"); rp.Finish(hall.transform, "back room poster");
            return new FuentesDoor(city, hall);
        }

        public static (GameObject donDoor, FuentesDoor fuentesDoor) Build(CityView city)
        {
            PetShop(city);
            BrickTower(city);
            var pivot = Apartment(city);
            return (pivot, ClubLaCueva(city));
        }
    }

    /// <summary>door28_sets.FuentesDoor: the crew's swinging door and its two collision states. Owner adjustment: it is now
    /// the steel back door of Club La Cueva on the alley, and a second hinge carries the fire exit the shotgunner uses.</summary>
    public sealed class FuentesDoor
    {
        public readonly GameObject hinge, fireHinge;
        public readonly Solid closed, openLeaf;
        public bool pending;

        public FuentesDoor(CityView city, GameObject hall)
        {
            hinge = Geo.Node("La Cueva back door hinge", hall);
            hinge.SetPos(-.897f, 0, -.077f);
            var m = new Batch();
            m.Box(.897f, 1.15f, 0, 1.794f, 2.30f, .09f, "5a2b2a", METAL);
            foreach (int side in new[] { -1, 1 })
            {
                m.Box(.897f, 1.15f, side * .05f, 1.62f, 2.12f, .012f, "6a3532", METAL);
                m.Box(.897f, .22f, side * .056f, 1.64f, .34f, .014f, "8d8f8c", METAL);
                m.Box(.897f, 1.68f, side * .052f, .42f, .30f, .014f, "8fa3a6", GLASS);
                for (int k = 0; k < 4; k++) m.Box(.75f + k * .1f, 1.68f, side * .061f, .006f, .30f, .004f, "3d4446", METAL);
                for (int k = 0; k < 3; k++) m.Box(.897f, 1.58f + k * .1f, side * .061f, .42f, .006f, .004f, "3d4446", METAL);
                m.Box(1.58f, 1.06f, side * .09f, .14f, .07f, .07f, "b9bcb8", METAL);
                m.Box(1.58f, 1.24f, side * .062f, .07f, .1f, .02f, "c9a65d", METAL);
            }
            m.Box(.897f, 2.08f, -.07f, .9f, .16f, .03f, "f2f0e8");
            Door28Sets.Attach(m, hinge, "steel back door with wired glass");
            var shut = Sites.Club(0, -.077f);
            closed = city.world.DoorBarrier(shut.x, shut.y, .11f, 1.79f, 2.46f, true);
            var swung = Sites.Club(-.91f, .80f);
            openLeaf = city.world.DoorBarrier(swung.x, swung.y, 1.70f, .15f, 2.46f, false);
            // The fire exit at the back of its recess; the leaf swings out into the recess when the shotgunner comes through.
            fireHinge = Geo.Node("La Cueva fire exit hinge", city.root);
            fireHinge.SetPos(-352.98f, .13f, 33.74f);
            var f = new Batch();
            f.Box(.03f, 1.1f, -.55f, .06f, 2.2f, 1.08f, "3f4a4c", METAL);
            f.Box(-.004f, 1.1f, -.55f, .012f, 2.04f, .96f, "4b585a", METAL);
            f.Box(.075f, 1.05f, -.55f, .05f, .06f, .9f, "b5b7b2", METAL);
            f.Box(.062f, 1.85f, -.55f, .012f, .22f, .5f, "e9e5d8");
            f.Box(.063f, 1.85f, -.55f, .013f, .07f, .36f, "c8352d");
            Door28Sets.Attach(f, fireHinge, "steel fire exit");
            pending = false;
        }

        public void Open(float fraction)
        {
            hinge.SetH(92 * fraction);
            closed.enabled = fraction < .37f;
            openLeaf.enabled = fraction >= .37f;
        }

        public void OpenFire(float fraction) => fireHinge.SetH(88 * fraction);

        public void Reset(float x, float z)
        {
            // Leave a way out if a cancelled encounter finds the player in the back room.
            var local = Sites.ClubLocal(x, z);
            pending = Mathf.Abs(local.x) < 6.45f && -.64f < local.y && local.y < 7.86f;
            if (!pending) Open(0f);
            OpenFire(0);
        }
    }
}
