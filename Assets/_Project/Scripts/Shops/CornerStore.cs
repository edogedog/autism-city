using System.Collections.Generic;
using UnityEngine;
using SundownCounty.Pil;
using static SundownCounty.Mat;

namespace SundownCounty
{
    public sealed class MarketView
    {
        public GameObject roof, pile;
        public GameObject[] doors;
    }

    /// <summary>corner_store.py (build half): the 9 Eleven convenience store, its sliding doors and printed signage.</summary>
    public static class CornerStore
    {
        public const float X = 265f, Z = -145f;
        public static readonly Vector2 DOOR = new Vector2(274f, Z);
        public static readonly Vector2 CASHIER = new Vector2(259.45f, Z + .30f);
        public const float RESTOCK = 155f, HANDOFF = 1.28f;

        static void L(PilDraw d, float x, float y, string s, int size, Ink ink, bool mono = false) => ShopArt.Lettering(d, x, y, s, size, ink, true, mono);

        public static PilImage Logo()
        {
            var im = new PilImage(640, 204, "RGB", "fff4d4"); var d = new PilDraw(im);
            d.RoundedRectangle(4, 4, 635, 199, 13, "fff8df", "226a53", 7);
            d.RoundedRectangle(17, 16, 150, 188, 9, "e76d32");
            L(d, 85, 92, "9", 150, "fff4d4"); d.Polygon((Ink)"a62c32", (28, 127), (138, 111), (138, 125), (28, 141));
            L(d, 389, 81, "ELEVEN", 86, "145347");
            d.Rectangle(182, 135, 603, 142, "ce4b3b");
            L(d, 388, 165, "NEIGHBORHOOD  MARKET", 18, "246d59", true);
            return im;
        }

        public static PilImage ProductArt(string name, string price, int kind)
        {
            Ink bg = kind == 0 ? "235b51" : "753b35", accent = kind == 0 ? "ffbc53" : "efc88f";
            var tile = new PilImage(240, 230, "RGB", bg); var d = new PilDraw(tile);
            d.Rectangle(5, 5, 234, 224, null, accent, 4);
            L(d, 120, 26, "9 ELEVEN  /  DAILY", 14, "f9e9c9", true);
            L(d, 120, 75, name, 41, "fff1ce");
            if (kind == 0)
            {
                d.Ellipse(20, 113, 95, 189, accent, "ffedbb", 4);
                for (int a = 0; a < 360; a += 45)
                {
                    float t = a * Mathf.Deg2Rad;
                    d.Line(58, 150, 58 + 31 * Mathf.Cos(t), 150 + 31 * Mathf.Sin(t), "ffeab0", 3);
                }
            }
            else
            {
                d.Arc(72, 125, 112, 165, 250, 100, accent, 6); d.RoundedRectangle(22, 121, 85, 177, 9, accent);
                d.Ellipse(22, 115, 85, 130, "432f2b", accent, 4);
            }
            L(d, 166, 151, price, 42, "fff1ce");
            return tile;
        }

        public static PilImage PackageArt(string brand, string flavor, Ink background, Ink accent)
        {
            var im = new PilImage(160, 200, "RGB", background); var d = new PilDraw(im);
            d.Polygon(accent, (0, 28), (160, 4), (160, 54), (0, 80));
            d.Rectangle(6, 7, 153, 192, null, "f4e4ba", 2);
            L(d, 79, 43, brand, 27, "fff5d8");
            d.Ellipse(32, 77, 128, 164, "f0d7a2");
            if (brand == "PALMA")
                for (int i = 0; i < 5; i++) d.Arc(39 + i * 4, 87 + i * 3, 116 - i * 3, 145 - i * 2, 188, 350, accent, 4);
            else if (brand == "SOL")
                foreach (var (y, x) in new[] { (130, 53), (109, 75), (135, 91) })
                    d.Polygon(new List<Vector2> { new Vector2(x - 15, y + 8), new Vector2(x + 2, y - 20), new Vector2(x + 18, y + 12) }, accent, "c68843");
            else
                d.Polygon(accent, (77, 80), (103, 96), (90, 118), (104, 127), (64, 158), (71, 130), (56, 119));
            L(d, 80, 179, flavor, 15, "fff0cb", true);
            return im;
        }

        public static MarketView Build(CityView city, Address site)
        {
            float X = site.x, Z = site.z;
            var w = city.world; var m = city.At(X, Z); var prints = new Prints(); var panes = new Batch();
            void box(float x, float y, float z, float width, float height, float depth, Tint tint, int mat = PAINT) => m.Box(X + x, y, Z + z, width, height, depth, tint, mat);
            void solid(float x, float z, float width, float depth, float height, Tint tint, int mat = PLASTER)
            { box(x, height / 2, z, width, height, depth, tint, mat); w.Barrier(X + x, Z + z, width, depth, height); }
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float z0 = -5.58f, z1 = 7.40f, mid = (z0 + z1) / 2, span = z1 - z0;
            box(0, .029f, mid, 15.3f, .135f, span, "dad6bf", CEMENT);
            foreach (float zz in new[] { z0, z1 }) solid(0, zz, 15.35f, .26f, 3.23f, "c9bfab", BRICK);
            solid(-7.56f, mid, .26f, span, 3.23f, "d6ccb4", PLASTER);
            for (int x = -7; x < 8; x += 2) box(x, .102f, mid, .016f, .008f, span - .3f, "aba999");
            for (int z = -5; z < 8; z += 2) box(0, .102f, z, 15f, .009f, .016f, "aba999");
            // Porcelain aisle insets, glazed wainscot and enamel trim around the shop.
            for (int ix = 0; ix < 11; ix++)
                for (int iz = 0; iz < 9; iz++)
                    if (Mathx.PyMod(ix - iz, 4) == 0) m.Flat(X - 6.55f + ix * 1.29f, .111f, Z - 4.67f + iz * 1.30f, .58f, .58f, "9ab7a1", PAINT);
            foreach (float zz in new[] { z0 + .137f, z1 - .137f })
            {
                box(0, .43f, zz, 14.92f, .63f, .027f, "a2b39e", PAINT);
                box(0, .80f, zz, 14.93f, .075f, .04f, "367962", PAINT);
                box(0, 2.60f, zz, 14.93f, .21f, .042f, "49876b", PAINT);
                box(0, 2.765f, zz, 14.93f, .063f, .047f, "d98955", PAINT);
            }
            foreach (var (lo, hi) in new[] { (z0, -1.44f), (1.44f, z1) })
            {
                float zz = (lo + hi) * .5f, ww = hi - lo;
                solid(7.50f, zz, .24f, ww, .43f, "ac7756", BRICK);
                w.Barrier(X + 7.50f, Z + zz, .17f, ww, 2.94f);
                panes.Box(X + 7.50f, 1.59f, Z + zz, .032f, 2.32f, ww - .12f, "adc7c4", GLASS);
                for (int i = 0; i < 4; i++) box(7.52f, 1.65f, lo + ww * i / 3, .084f, 2.52f, .049f, "525c55", METAL);
                box(7.54f, .45f, zz, .10f, .063f, ww, "b5baa3", METAL);
                foreach (var (yy, hh, tone) in new[] { (.69f, .065f, "4d9772"), (.78f, .050f, "d67a4e"), (.855f, .036f, "dca74e") })
                    box(7.552f, yy, zz, .026f, hh, ww - .13f, tone, PAINT);
            }
            foreach (float zz in new[] { z0, z1 })
            {
                box(7.47f, 1.68f, zz, .51f, 3.28f, .40f, "d69e72", BRICK);
                box(7.51f, .30f, zz, .57f, .51f, .46f, "668376");
                box(7.50f, 2.96f, zz, .61f, .28f, .53f, "e6c8a4");
                box(0, 3.15f, zz, 15.65f, .36f, .37f, "e9d3aa", PLASTER);
                box(0, 3.29f, zz, 15.75f, .095f, .413f, "47886a");
            }
            // Wrap the three enamel bands across the entire frontage and around both returns.
            box(6.86f, 3.48f, mid, 3.56f, 1.13f, span + .74f, "f4e7c8", PLASTER);
            foreach (var (yy, hh, tint) in new[] { (3.81f, .154f, "e79a44"), (3.62f, .161f, "ce493d"), (3.413f, .169f, "397d60") })
            {
                box(8.655f, yy, mid, .045f, hh, span + .72f, tint);
                foreach (float zz in new[] { z0 - .37f, z1 + .37f }) box(6.88f, yy, zz, 3.59f, hh, .043f, tint);
            }
            foreach (float zz in new[] { z0 + 1, -2.60f, 2.65f, z1 - 1 }) box(8.10f, 2.886f, zz, .52f, .06f, .33f, "fff1c1", NEON);
            int brand = prints.Image(Logo(), 88);
            box(8.72f, 3.49f, -.12f, .23f, 1.49f, 4.95f, "356153", METAL);
            prints.Face(brand, P(X + 8.847f, 3.49f, Z - .12f), 4.85f, 1.39f);
            int ribbon = prints.Image(ShopArt.SignCard("COFFEE", "BREWED HERE", "215b4a", "f4dfaa", "e6b86c"));
            prints.Face(ribbon, P(X + 8.688f, 3.20f, Z + 4.57f), 2.67f, .28f);
            int ribbon2 = prints.Image(ShopArt.SignCard("COLD DRINKS", "OPEN ALL NIGHT", "215b4a", "f4dfaa", "e6b86c"));
            prints.Face(ribbon2, P(X + 8.688f, 3.20f, Z - 3.91f), 2.39f, .26f);
            int op = prints.Image(ShopArt.SignCard("OPEN", "24 HOURS", "283e39", "ffbb80", "72d2b3"));
            prints.Face(op, P(X + 7.556f, 2.05f, Z - 2.48f), 1.12f, .53f);
            int ice = prints.Image(ShopArt.SignCard("ICE", "COLD CUBES", "dae4da", "335b75", "479d9b"));
            box(8.17f, .70f, z1 - .83f, .93f, 1.39f, 1.42f, "d5dccf", METAL);
            prints.Face(ice, P(X + 8.652f, .75f, Z + z1 - .83f), 1.17f, .69f);
            w.Barrier(X + 8.17f, Z + z1 - .83f, .93f, 1.42f, 1.4f);
            // A double sliding doorway opens before a pedestrian reaches the sill.
            var doors = new GameObject[2];
            int di = 0;
            foreach (int side in new[] { -1, 1 })
            {
                var leaf = Geo.Node("automatic glass door", city.root);
                leaf.SetPos(X + 7.56f, 0, Z + side * .699f);
                var frame = new Batch(); var glass = new Batch();
                foreach (float off in new[] { -.681f, .681f }) frame.Box(0, 1.43f, off, .065f, 2.77f, .045f, "778781", METAL);
                foreach (float yy in new[] { .13f, 1.01f, 2.78f }) frame.Box(0, yy, 0, .069f, .051f, 1.394f, "87938a", METAL);
                glass.Box(0, 1.45f, 0, .024f, 2.61f, 1.33f, "b1c9c4", GLASS);
                Geo.Spawn(frame, "door framing", leaf.transform); ShopArt.Glazed(glass, leaf.transform, "door glass"); doors[di++] = leaf;
            }
            box(7.55f, 2.855f, 0, .28f, .15f, 3.17f, "5e6f66", METAL);
            // Small forecourt, parking bays, wheel stops and a free-standing street sign.
            box(9.66f, .052f, mid, 4.0f, .11f, span + .42f, "d7c9ae", CEMENT);
            m.Flat(X + 13.20f, .059f, Z + mid, 3.0f, span + .4f, "767b77", CEMENT);
            foreach (float zz in new[] { z0 + .10f, -2.86f, 2.75f, z1 - .25f }) box(13.25f, .070f, zz, 2.8f, .015f, .068f, "e8d6aa", STRIPE);
            foreach (float zz in new[] { -4.28f, 4.05f })
            {
                box(11.31f, .15f, zz, .23f, .20f, 1.53f, "b8b2a2", CEMENT);
                w.Barrier(X + 11.31f, Z + zz, .23f, 1.52f, .22f);
            }
            foreach (float zz in new[] { -1.91f, 1.92f })
            {
                m.Tube(P(X + 8.94f, .05f, Z + zz), P(X + 8.94f, .82f, Z + zz), .071f, .068f, "e1b04b", METAL, 10);
                w.Barrier(X + 8.94f, Z + zz, .14f, .14f, .82f);
            }
            float xsign = X + 11.7f, zsign = Z + 5.55f;
            foreach (float off in new[] { -.57f, .57f }) m.Box(xsign + off, 2.05f, zsign, .13f, 4.1f, .17f, "63796c", METAL);
            m.Box(xsign, 4.33f, zsign, 2.84f, 1.18f, .25f, "346653", METAL);
            foreach (int side in new[] { -1, 1 }) prints.Face(brand, P(xsign, 4.33f, zsign + side * .138f), 2.73f, 1.06f, new Vector2(0, side));
            foreach (int side in new[] { -1, 1 })
            {
                int panel = prints.Image(ProductArt(side < 0 ? "LIME" : "JAVA", "$1", side < 0 ? 0 : 1));
                float zz = side < 0 ? -4.23f : 3.99f;
                box(7.547f, 1.80f, zz, .086f, .98f, .84f, "ede0b7", PLASTER);
                prints.Face(panel, P(X + 7.596f, 1.80f, Z + zz), .745f, .888f);
            }
            int welcome = prints.Image(ShopArt.SignCard("OPEN  24H", "9 ELEVEN  /  OCEAN DRIVE", "305547", "fff1c9", "e7a958"));
            prints.Face(welcome, P(X + 7.628f, 2.95f, Z), 2.0f, .25f);
            // A hot-food and coffee station sits against the left wall.
            box(1.30f, .54f, z0 + .67f, 5.36f, .88f, 1.01f, "598975");
            box(1.30f, 1.016f, z0 + .67f, 5.51f, .10f, 1.08f, "e4c79e", METAL);
            w.Barrier(X + 1.30f, Z + z0 + .67f, 5.36f, 1.02f, 1.30f);
            foreach (var (xx, tone) in new[] { (-.53f, "63988a"), (.12f, "ad775a"), (.77f, "527e8c") })
            {
                box(xx, 1.47f, z0 + .68f, .44f, .78f, .43f, "4e5552", METAL);
                m.Tube(P(X + xx, 1.58f, Z + z0 + .66f), P(X + xx, 1.84f, Z + z0 + .66f), .18f, .18f, tone, PAINT, 12);
                m.Tube(P(X + xx, 1.84f, Z + z0 + .66f), P(X + xx, 1.92f, Z + z0 + .66f), .186f, .13f, "686958", METAL, 12);
                box(xx, 1.42f, z0 + .916f, .115f, .09f, .096f, "373b3a");
                box(xx, 1.13f, z0 + .87f, .41f, .033f, .27f, "b6ae99", METAL);
            }
            for (int j = 0; j < 4; j++)
            {
                float zz = z0 + .41f + j * .16f;
                m.Tube(P(X + 2.15f, 1.23f, Z + zz), P(X + 3.08f, 1.23f, Z + zz), .047f, .047f, "a68b6d", METAL, 10);
                foreach (float xx in new[] { 2.30f, 2.73f })
                    m.Tube(P(X + xx, 1.30f, Z + zz), P(X + xx + .24f, 1.30f, Z + zz), .035f, .035f, "b96942", PAINT, 9);
            }
            // Counter, conveyor, till, card reader, gum display and two original printed offers.
            box(-4.15f, .52f, .25f, 1.04f, .99f, 4.03f, "57806b", PAINT);
            foreach (var (yy, tint) in new[] { (.22f, "ca6e4c"), (.30f, "e0a950") }) box(-3.614f, yy, .25f, .019f, .048f, 4f, tint);
            box(-4.15f, 1.043f, .25f, 1.18f, .094f, 4.16f, "dbc6a3", PLASTER);
            w.Barrier(X - 4.15f, Z + .25f, 1.08f, 4.10f, 1.09f);
            prints.Face(brand, P(X - 3.607f, .66f, Z + .32f), 1.35f, .43f);
            foreach (var (yy, hh, tint) in new[] { (.37f, .50f, "c1b497"), (1.07f, .72f, "86a68e"), (2.76f, .22f, "427b61"), (2.95f, .09f, "df965b") })
                box(-7.39f, yy, mid, .077f, hh, span - .27f, tint, PAINT);
            box(-7.34f, 2.22f, .2f, .13f, .72f, 3.12f, "214d42");
            int deli = prints.Image(ShopArt.SignCard("9  ELEVEN", site.name.ToUpperInvariant() + "  /  SINCE 1981", "315a49", "ffeac2", "e7ac6a"));
            prints.Face(deli, P(X - 7.262f, 2.23f, Z + .2f), 3.04f, .69f);
            box(-4.11f, 1.103f, -.48f, .75f, .025f, 1.30f, "424d49", RUBBER);
            box(-4.28f, 1.17f, 1.38f, .45f, .16f, .52f, "374343", METAL);
            box(-4.38f, 1.37f, 1.38f, .14f, .28f, .43f, "405454", PAINT); box(-4.302f, 1.37f, 1.38f, .018f, .19f, .33f, "8dbda4");
            box(-3.81f, 1.132f, .70f, .22f, .085f, .19f, "3d4543", RUBBER);
            string[] gum = { "bf6e65", "b19b58", "739a89" };
            for (int j = 0; j < 7; j++) box(-4.03f, 1.19f, -1.38f + j * .087f, .19f, .18f, .067f, gum[j % 3]);
            float[] offerZ = { -3.30f, 4.0f };
            for (int i = 0; i < 2; i++)
            {
                float zz = offerZ[i];
                box(-7.35f, 2.09f, zz, .14f, 1.36f, 1.64f, "526955");
                int art = prints.Image(ProductArt(new[] { "CITRUS", "COFFEE" }[i], new[] { "75¢", "$1" }[i], i));
                prints.Face(art, P(X - 7.269f, 2.09f, Z + zz), 1.55f, 1.28f);
            }
            // Stock shelves carry bottles, snack bags, cartons, shelf edge tags and cooler lighting.
            string[] palette = { "e4ad54", "bd655d", "69a88e", "819fc3", "de997a", "b492ba", "c29d59" };
            int[] packets =
            {
                prints.Image(PackageArt("SOL", "CORN CHIPS", "cf6541", "e39c3c")),
                prints.Image(PackageArt("PALMA", "CITRUS", "417752", "539a62")),
                prints.Image(PackageArt("VOLT", "COLA", "345b8a", "b55948")),
            };
            foreach (var (side, zz) in new[] { (-1, -3.20f), (1, 3.15f) })
            {
                box(.79f, .13f, zz, 4.82f, .23f, .93f, "636f60", METAL); w.Barrier(X + .79f, Z + zz, 4.82f, .94f, 1.43f);
                float[] shelfY = { .33f, .72f, 1.12f };
                for (int j = 0; j < 3; j++)
                {
                    float yy = shelfY[j];
                    box(.79f, yy, zz, 4.85f, .072f, .95f, "d7c7a8", METAL);
                    for (int k = 0; k < 13; k++)
                    {
                        float xx = -1.42f + k * .365f; string col = palette[Mathx.PyMod(k * 2 + j + side, palette.Length)];
                        if (j == 2 && k % 3 != 0)
                        {
                            m.Tube(P(X + xx, yy + .05f, Z + zz), P(X + xx, yy + .27f, Z + zz), .096f, .088f, col, PAINT, 9);
                            m.Tube(P(X + xx, yy + .27f, Z + zz), P(X + xx, yy + .32f, Z + zz), .042f, .042f, "ede1b9", PAINT, 8);
                        }
                        else
                        {
                            box(xx, yy + .19f, zz, .25f, .29f, .33f, col); box(xx, yy + .20f, zz - side * .171f, .14f, .105f, .01f, "f1dfab");
                        }
                        if (j < 2 || k % 3 == 0)
                        {
                            prints.Face(packets[Mathx.PyMod(Mathx.FloorDiv(k, 2) + j + side, 3)], P(X + xx, yy + .20f, Z + zz - side * .181f), .227f, .263f, new Vector2(0, -side));
                            if (k == 12) prints.Face(packets[j % 3], P(X + xx + .131f, yy + .20f, Z + zz), .267f, .26f);
                        }
                        if (k % 3 == 0) box(xx, yy - .008f, zz - side * .481f, .14f, .042f, .012f, "eadeae");
                    }
                }
            }
            float coolz = z1 - .36f;
            box(.4f, 1.28f, coolz, 9.65f, 2.43f, .57f, "5e736c", METAL); w.Barrier(X + .4f, Z + coolz, 9.65f, .64f, 2.46f);
            int chill = prints.Image(ShopArt.SignCard("COLD DRINKS", "SODA  /  JUICE  /  WATER", "335951", "f2ecd2", "8dbd87"));
            prints.Face(chill, P(X + .4f, 2.60f, Z + coolz - .295f), 4.20f, .51f, new Vector2(0, -1));
            for (int j = 0; j < 6; j++)
            {
                float xx = -3.53f + j * 1.55f;
                box(xx, 1.25f, coolz - .28f, 1.48f, 2.23f, .055f, "70948d");
                foreach (float yy in new[] { .47f, .92f, 1.37f, 1.82f })
                {
                    box(xx, yy, coolz - .34f, 1.38f, .048f, .11f, "e6d8b7", METAL);
                    for (int k = 0; k < 5; k++) box(xx - .49f + k * .24f, yy + .15f, coolz - .35f, .153f, .22f, .09f, palette[(k + j) % 7]);
                }
                panes.Box(X + xx, 1.30f, Z + coolz - .42f, 1.38f, 2.08f, .023f, "b2d2ce", GLASS);
                box(xx - .65f, 1.29f, coolz - .44f, .031f, 2.03f, .025f, "bbdbb8", NEON);
                box(xx + .51f, 1.15f, coolz - .49f, .041f, .48f, .07f, "52665f", METAL);
            }
            var roofB = new Batch(); roofB.Box(X, 3.34f, Z + mid, 15.73f, .25f, span + .43f, "d6d1b6", PLASTER);
            foreach (float zz in new[] { -2.68f, 2.72f })
                foreach (float xx in new[] { -3.8f, 3.7f })
                {
                    roofB.Box(X + xx, 3.14f, Z + zz, 3.60f, .085f, .29f, "c6cdba", METAL);
                    foreach (float off in new[] { -.08f, .08f }) roofB.Box(X + xx, 3.09f, Z + zz + off, 3.38f, .041f, .049f, "faf1ca", NEON);
                }
            var roof = Geo.Spawn(roofB, "9 Eleven ceiling", city.root);
            ShopArt.Glazed(panes, city.root, "market glazing"); prints.Finish(city.root, "9 Eleven signage");
            city.emitters.Add((X + 8.2f, Z, "f5d29b"));
            var cash = new Batch();
            for (int j = 0; j < 5; j++) cash.Box(.013f * j, .014f * j, 0, .258f, .015f, .135f, "91ac80", PAINT);
            cash.Box(.025f, .045f, 0, .06f, .073f, .14f, "e3d0a0");
            var pile = Geo.Spawn(cash, "till cash", city.root); pile.SetPos(X - 4.05f, 1.12f, Z + .22f); pile.Hide();
            return new MarketView { roof = roof, pile = pile, doors = doors };
        }
    }
}
