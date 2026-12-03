using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>clothing_store.py (build half): Mariposa Outfitters, display windows, garment rails and fitting room.</summary>
    public static class ClothingStore
    {
        public static float X => Sites.BOUTIQUE.x;
        public static float Z => Sites.BOUTIQUE.z;

        public static GameObject Build(CityView city)
        {
            float X = ClothingStore.X, Z = ClothingStore.Z;
            var w = city.world; var m = city.At(X, Z); var prints = new Prints(); var panes = new Batch();
            void box(float x, float y, float z, float sx, float sy, float sz, Tint c, int mat = PAINT) => m.Box(X + x, y, Z + z, sx, sy, sz, c, mat);
            void solid(float x, float z, float sx, float sz, float h, Tint c) { box(x, h * .5f, z, sx, h, sz, c, PLASTER); w.Barrier(X + x, Z + z, sx, sz, h); }
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            box(0, .055f, 0, 17, .11f, 14, "c9b7a6", CEMENT);
            for (int j = -7; j < 8; j++) box(j, .114f, 0, .018f, .008f, 13.70f, "998c87");
            solid(-8.4f, 0, .24f, 14, 3.74f, "b6a897");
            foreach (int side in new[] { -1, 1 })
            {
                solid(0, side * 6.9f, 16.9f, .27f, 3.74f, "d3bcab");
                solid(8.36f, side * 4.25f, .21f, 5.18f, .47f, "956e64");
                panes.Box(X + 8.37f, 1.87f, Z + side * 4.25f, .035f, 2.56f, 5.10f, "a5c7c0", GLASS);
                w.Barrier(X + 8.37f, Z + side * 4.25f, .17f, 5.18f, 3.16f);
                foreach (float zz in new[] { 1.62f, 4.33f, 6.86f }) box(8.38f, 1.85f, side * zz, .084f, 3.12f, .07f, "576760", METAL);
                box(6.94f, .24f, side * 4.30f, 2.55f, .35f, 3.6f, "aba08b");
                w.Barrier(X + 6.94f, Z + side * 4.30f, 2.55f, 3.6f, .41f);
            }
            int brand = prints.Image(ShopArt.SignCard("MARIPOSA", "CLOTHING  /  MIRAMAR", "254e4a", "fff0c8", "e3a198"), 64);
            box(8.59f, 3.97f, 0, .30f, 1.40f, 11.7f, "45695f", METAL);
            prints.Face(brand, P(X + 8.76f, 3.97f, Z), 11.52f, 1.27f);
            for (int j = 0; j < 18; j++) box(8.84f, 3.21f, -6.38f + j * .75f, 1.84f, .12f, .747f, j % 2 != 0 ? "e4b49d" : "f4dfba");
            int label = prints.Image(ShopArt.SignCard("FITTING ROOM", "SELECT  /  TRY  /  WEAR", "3b5d54", "feebc9", "edb49b"));
            prints.Face(label, P(X - 8.26f, 2.42f, Z), 3.32f, .88f);
            // Boutique rails, individual hangers, sleeve silhouettes and folded garments.
            string[] palette = { "a14651", "628bb0", "e8d9bc", "6e526f", "428780", "926d4d" };
            foreach (int side in new[] { -1, 1 })
            {
                float zz = side * 4.57f;
                box(-1.35f, .20f, zz, 5.43f, .19f, 1.02f, "a99075"); w.Barrier(X - 1.35f, Z + zz, 5.43f, 1.03f, 1.75f);
                foreach (float xx in new[] { -3.85f, 1.16f }) box(xx, 1.13f, zz, .079f, 1.82f, .079f, "bb9c70", METAL);
                m.Tube(P(X - 3.89f, 2.02f, Z + zz), P(X + 1.22f, 2.02f, Z + zz), .040f, .040f, "c7b08a", METAL, 8);
                for (int j = 0; j < 11; j++)
                {
                    float xx = -3.59f + j * .437f; string tint = palette[Mathx.PyMod(j + side, palette.Length)];
                    box(xx, 1.82f, zz, .025f, .37f, .031f, "806c58", METAL);
                    box(xx, 1.32f, zz, .15f, .68f, .44f, tint);
                    foreach (int sign in new[] { -1, 1 }) box(xx, 1.53f, zz + sign * .239f, .146f, .30f, .106f, tint);
                }
            }
            box(-5.57f, .59f, 1.43f, 1.29f, 1.14f, 3.52f, "8b6958");
            box(-5.57f, 1.20f, 1.43f, 1.46f, .096f, 3.65f, "ead6ad", PLASTER); w.Barrier(X - 5.57f, Z + 1.43f, 1.41f, 3.6f, 1.24f);
            box(-5.61f, 1.36f, 2.55f, .40f, .23f, .37f, "374549", METAL);
            for (int j = 0; j < 5; j++) box(-5.67f, 1.28f + j * .054f, .57f, .51f, .06f, .42f, palette[j]);
            foreach (var (side, fit) in new[] { (-1, new[] { "fedora", "shades", "plaid", "chinos", "dress" }), (1, new[] { "cap", "", "hawaiian", "shorts", "sneakers" }) })
            {
                var man = new HumanView(city.root, 0, "player", new Outfit(fit));
                man.Pose(X + 6.9f, .41f, Z + 4.3f * side, 85f, 0f, 0f);
            }
            var roof = new Batch(); roof.Box(X, 3.80f, Z, 17.24f, .20f, 14.38f, "dbcdb6", PLASTER);
            foreach (int side in new[] { -1, 1 }) roof.Box(X, 3.65f, Z + side * 3.34f, 12.2f, .072f, .091f, "ffe1ad", NEON);
            var r = Geo.Spawn(roof, "boutique ceiling", city.root);
            prints.Finish(city.root, "Mariposa signage"); ShopArt.Glazed(panes, city.root, "Mariposa shop windows");
            city.emitters.Add((X + 8.48f, Z, "f4d1a6"));
            return r;
        }
    }
}
