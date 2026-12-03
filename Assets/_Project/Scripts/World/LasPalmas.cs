using System;
using System.Collections.Generic;
using UnityEngine;
using SundownCounty.Pil;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>las_palmas.py: the street frontage and shared exterior galleries of the Las Palmas apartments.</summary>
    public static class LasPalmas
    {
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static void GreenDoor(Batch m, float x, float y, float z, float width, float height, bool inside = false)
        {
            m.Box(x, y + height / 2, z, width, height, .09f, "255e49");
            foreach (var (level, panel) in new[] { (.275f, .354f), (.704f, .316f) })
                foreach (int side in new[] { -1, 1 })
                {
                    float xx = x + side * .226f * width;
                    m.Box(xx, y + height * level, z - .052f, width * .344f, height * panel, .034f, "467b61");
                    m.Box(xx, y + height * level, z - .075f, width * .282f, height * panel - .094f, .020f, "33674f");
                    if (inside) m.Box(xx, y + height * level, z + .055f, width * .337f, height * panel, .034f, "387155");
                }
            foreach (int side in inside ? new[] { -1, 1 } : new[] { -1 })
            {
                float xx = x + width * .387f, yy = y + height * .427f;
                m.Box(xx, yy, z + side * .065f, .075f, .22f, .031f, "ac8959", METAL);
                m.Tube(V(xx, yy, z + side * .078f), V(xx, yy, z + side * .137f), .043f, .047f, "d7b575", METAL, 10);
            }
        }

        public static void BalconyRail(Batch m, float x1, float x2, float y, float z)
        {
            float width = x2 - x1;
            foreach (float h in new[] { .18f, .83f }) m.Box((x1 + x2) / 2, y + h, z, width, .045f, .055f, "39776d", METAL);
            int count = Math.Max(1, Mathx.PyRound(width / .34));
            for (int i = 0; i <= count; i++) m.Box(x1 + width * i / count, y + .50f, z, .032f, .64f, .035f, "568a7a", METAL);
        }

        public static void GalleryStairs(Batch m)
        {
            // Each storey has two flights and an intermediate landing at the back.
            for (int level = 0; level < 3; level++)
            {
                float bas = .02f + level * 2.82f + (level != 0 ? .34f : 0f);
                float top = .36f + (level + 1) * 2.82f;
                float rise = 0;
                for (int leg = 0; leg < 2; leg++)
                {
                    float x = 16.48f + leg * 1.14f; rise = (top - bas) / 2;
                    for (int step = 0; step < 9; step++)
                    {
                        float u = (step + 1) / 9f;
                        float z = leg == 0 ? (-1.01f + step * .255f) : (1.03f - step * .255f);
                        float h = bas + leg * rise + u * rise;
                        m.Box(x, h - .070f, z, 1.14f, .14f, .278f, "ddd2b0", CEMENT);
                    }
                    var (a, b) = leg == 0 ? (-1.15f, 1.17f) : (1.17f, -1.15f);
                    float xx = x + (leg == 0 ? -.54f : .54f);
                    m.Tube(V(xx, bas + leg * rise + .90f, a), V(xx, bas + (leg + 1) * rise + .90f, b), .035f, .035f, "427568", METAL, 8);
                    foreach (float u in new[] { 0f, .5f, 1f })
                    {
                        float h = bas + (leg + u) * rise, z = a + (b - a) * u;
                        m.Box(xx, h + .46f, z, .045f, .89f, .045f, "578676", METAL);
                    }
                }
                m.Box(17.05f, bas + rise - .09f, 1.75f, 2.38f, .18f, 1.18f, "e5d8b8");
                m.Box(16.88f, top - .10f, -1.70f, 2.96f, .20f, 1.18f, "e5d8b8");
                BalconyRail(m, 15.46f, 18.34f, top, -2.27f);
            }
        }

        public static void Frontage(CityView city, Batch m, GameObject root, Action<Batch, float, float, float> plant)
        {
            var prints = new Prints(); var digits = new Dictionary<int, int>();
            for (int n = 0; n < 10; n++)
            {
                var tile = new PilImage(140, 200, "RGB", "#285348");
                ShopArt.Lettering(new PilDraw(tile), 70, 94, n.ToString(), 142, "#ffe7ac");
                digits[n] = prints.Image(tile);
            }
            void numberedEntry(float x, float y, int num)
            {
                float z = -.205f;
                foreach (int side in new[] { -1, 1 }) m.Box(x + side * .596f, y + 1.12f, z, .086f, 2.25f, .17f, "9baf89");
                m.Box(x, y + 2.25f, z, 1.28f, .115f, .18f, "d2cca5");
                GreenDoor(m, x, y + .015f, z - .014f, 1.105f, 2.185f);
                m.Box(x, y + .015f, z - .33f, 1.28f, .038f, .63f, "a58863", BRICK);
                m.Box(x, y + 1.85f, z - .108f, .37f, .242f, .032f, "b99352");
                int[] dm = { num / 10, num % 10 };
                for (int k = 0; k < 2; k++)
                    prints.Face(digits[dm[k]], V(x + (k - .5f) * .148f, y + 1.85f, z - .127f), .148f, .201f, new Vector2(0, -1));
                m.Box(x + .74f, y + 1.92f, z - .035f, .13f, .23f, .145f, "ffe0a2", NEON);
                m.Box(x + .74f, y + 2.05f, z - .035f, .17f, .045f, .18f, "4a6457", METAL);
            }
            void window(float x, float y, int k)
            {
                m.Box(x, y + 1.42f, -.151f, 1.43f, 1.30f, .12f, "f1dfb3");
                m.Box(x, y + 1.44f, -.225f, 1.25f, 1.09f, .042f, "648681", GLASS);
                m.Box(x, y + 1.44f, -.254f, .051f, 1.13f, .027f, "f3dbb3");
                m.Box(x, y + .80f, -.255f, 1.64f, .11f, .32f, "d6c598");
                for (int j = 0; j < 3; j++) m.Box(x, y + 1.87f - j * .092f, -.251f, 1.25f, .036f, .048f, "879b82");
                if (k % 3 == 0)
                    for (int j = 0; j < 7; j++)
                    {
                        float xx = x + (j - 3) * .231f;
                        m.Quad(V(xx - .116f, y + 2.20f, -.16f), V(xx + .116f, y + 2.20f, -.16f), V(xx + .116f, y + 2.03f, -.69f), V(xx - .116f, y + 2.03f, -.69f), j % 2 == 0 ? "6b9b86" : "e6d9aa");
                    }
            }
            for (int level = 0; level < 4; level++)
            {
                float y = level == 0 ? 0f : .36f + 2.82f * level;
                if (level != 0)
                {
                    m.Box(.05f, y - .09f, -.91f, 31.42f, .18f, 2.14f, "eee0bd");
                    m.Box(.05f, y - .12f, -1.995f, 31.42f, .057f, .044f, "d1986a");
                    BalconyRail(m, -15.62f, 15.65f, y, -1.93f);
                }
                float[] xs = { -13f, -8f, 0f, 7.6f, 12.7f };
                for (int k = 0; k < xs.Length; k++)
                {
                    float x = xs[k];
                    if (level != 0 || k != 2) numberedEntry(x, y, 26 + level * 10 + k);
                    if (level != 0 || k != 2) window(x + 1.77f, y, level + k);
                }
                if (level != 0)
                    foreach (float x in new[] { -11f, -2.0f, 9.3f })
                    {
                        m.Box(x, y + .23f, -1.67f, .66f, .32f, .28f, "ba7959");
                        for (int j = 0; j < 6; j++)
                        {
                            float tx = x - .24f + j * .092f;
                            m.Tube(V(tx, y + .36f, -1.66f), V(tx + .035f, y + .48f + .045f * (j % 3), -1.66f), .038f, .017f, "598665", LEAF, 5);
                        }
                    }
            }
            foreach (float x in new[] { -15.3f, -10.65f, -4.75f, 4.78f, 10.38f, 15.25f })
            {
                m.Box(x, 4.49f, -1.69f, .19f, 8.94f, .20f, "eed3a5", PLASTER);
                m.Box(x, .21f, -1.69f, .32f, .42f, .34f, "d8bc91");
                city.world.Barrier(Sites.AX + x, Sites.AZ - 1.69f, .22f, .23f, 9.05f);
            }
            GalleryStairs(m);
            // The city sidewalk at z=203.1 continues through this tiled garden court.
            m.Flat(0, .006f, -4.11f, 37.4f, 5.97f, "d6b69b", CEMENT);
            for (int x = -18; x < 19; x += 2) m.Flat(x, .009f, -4.11f, .021f, 5.91f, "bb9c85");
            foreach (float z in new[] { -6.14f, -4.12f, -2.08f }) m.Flat(0, .010f, z, 37.3f, .018f, "ba9a84");
            foreach (int side in new[] { -1, 1 })
            {
                float bx = 11.5f * side;
                m.Box(bx, .19f, -4.86f, 7.44f, .38f, 1.32f, "cd9878", PLASTER);
                m.Box(bx, .385f, -4.86f, 7.63f, .085f, 1.46f, "ecd9ac");
                m.Flat(bx, .432f, -4.86f, 7.22f, 1.10f, "84765a", GRASS);
                city.world.Barrier(Sites.AX + bx, Sites.AZ - 4.86f, 7.6f, 1.45f, .54f);
                CityView.Palm(m, side * 13.85f, -4.85f, 284 + side, 5.7f + side * .42f);
                for (int i = 0; i < 4; i++) plant(m, side * (8.7f + .70f * i), -4.83f, 1.0f + .11f * (i % 2));
                // Side elevations continue the gallery trim around both corners.
                float x = side * 15.65f;
                for (int level = 0; level < 4; level++)
                    foreach (float z in new[] { 2.1f, 5.5f })
                    {
                        m.Box(x, 1.48f + level * 2.82f, z, .09f, 1.15f, 1.65f, "e6d5aa");
                        m.Box(x + side * .06f, 1.49f + level * 2.82f, z, .052f, .96f, 1.42f, "79938b", GLASS);
                    }
            }
            // On the other side of the block a service walk joins the common courtyard.
            m.Box(0, 1.55f, 8.52f, 31.12f, 3.10f, 3.07f, "deae49", PLASTER);
            city.world.Barrier(Sites.AX, Sites.AZ + 8.52f, 31.12f, 3.07f, 3.21f);
            m.Flat(0, -.015f, 11.57f, 34.8f, 3.05f, "ceb89b", CEMENT);
            m.Flat(17.74f, -.015f, 6.70f, 2.1f, 12.76f, "ceb89b", CEMENT);
            for (int level = 0; level < 4; level++)
            {
                float y = level * 2.82f;
                foreach (float x in new[] { -13f, -9f, -5f, 0f, 5f, 9f, 13f })
                {
                    m.Box(x, 1.42f + y, 10.05f, 1.94f, 1.35f, .13f, "e9d8af");
                    m.Box(x, 1.43f + y, 10.14f, 1.73f, 1.12f, .065f, "78968e", GLASS);
                    m.Box(x, 1.43f + y, 10.182f, .056f, 1.14f, .033f, "d9d4ad");
                    m.Box(x, 2.11f + y, 10.21f, 2.10f, .10f, .39f, "edcf94");
                }
            }
            foreach (int k in new[] { -1, 1 })
            {
                CityView.Palm(m, k * 10.1f, 15.77f, 437 + k, 6.85f);
                city.world.Barrier(Sites.AX + k * 10.1f, Sites.AZ + 15.77f, .35f, .36f, 5.5f);
            }
            // A low directory at the edge of the path is also legible from a car.
            m.Box(-4.9f, .61f, -4.96f, 3.54f, 1.22f, .31f, "deba89", PLASTER);
            m.Box(-4.9f, 1.25f, -4.96f, 3.68f, .09f, .43f, "f0d7a3");
            city.world.Barrier(Sites.AX - 4.9f, Sites.AZ - 4.96f, 3.64f, .42f, 1.45f);
            int card = prints.Image(ShopArt.SignCard("LAS PALMAS", "APARTMENTS   /   MIRAMAR BEACH", "#295b4e", "#ffebbd", "#dab078"));
            prints.Face(card, V(-4.9f, .73f, -5.127f), 3.29f, .87f, new Vector2(0, -1));
            // Owner adjustment: the wide lettered board that hung over door 28 is gone; the garden directory keeps the name.
            // Letter and utility boxes occupy the side wall beside the public entrance.
            for (int i = 0; i < 6; i++)
            {
                float xx = 2.11f + .30f * (i % 3), yy = 1.13f + .25f * (i / 3);
                m.Box(xx, yy, -.18f, .282f, .226f, .13f, "819487", METAL);
                m.Box(xx, yy + .045f, -.252f, .182f, .023f, .02f, "374f4a");
            }
            prints.Finish(root.transform, "Las Palmas directory and unit numbers");
        }
    }
}
