using SundownCounty.Economy;
using UnityEngine;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>Enterable Sunny Mart (carved interior, shelves, coolers, counter) with a robbable clerk.</summary>
    public static partial class SundownWorldBuilder
    {
        static void BuildSunnyMartInterior()
        {
            var mart = GameObject.Find("SunnyMart");
            if (!mart) { Debug.LogWarning("[SundownBuilder] SunnyMart not found"); return; }
            var group = mart.transform.parent;
            var carved = Group("SunnyMartCarved", group).transform;
            // SunnyMart walls: x −9..13, z 15..29, front (door side) faces the road at z = 15.
            var cavity = new Bounds(); cavity.SetMinMax(new Vector3(-8.6f, Curb, 15.12f), new Vector3(12.6f, Curb + 4.2f, 28.85f));
            var doorway = new Bounds(); doorway.SetMinMax(new Vector3(1.0f, Curb, 14.3f), new Vector3(3.0f, Curb + 2.5f, 15.3f));
            foreach (var hole in new[] { cavity, doorway })
            {
                Carve(mart.transform, hole, carved);
                Carve(carved, hole, carved);
            }
            MarkStatic(carved.gameObject);

            var t = Group("SunnyMartInterior", group).transform;
            float y0 = Curb;
            var tileA = Mat("MartTileWhite", new Color(0.88f, 0.88f, 0.85f), 0.55f);
            var tileB = Mat("MartTileGrey", new Color(0.62f, 0.64f, 0.66f), 0.55f);
            var wall = Mat("MartWall", new Color(0.93f, 0.95f, 0.9f), 0.3f);
            var green = Mat("MartGreen", new Color(0.12f, 0.55f, 0.32f), 0.35f);
            Box("Floor", t, new Vector3(2f, y0 + 0.01f, 22f), new Vector3(21.1f, 0.02f, 13.6f), tileA, false);
            for (int i = 0; i < 8; i++)
                Box("TileStripe", t, new Vector3(2f, y0 + 0.021f, 16.2f + i * 1.6f), new Vector3(21.1f, 0.002f, 0.5f), tileB, false);
            Box("Ceiling", t, new Vector3(2f, y0 + 4.15f, 22f), new Vector3(21.1f, 0.06f, 13.6f), wall, false);
            Box("WallBack", t, new Vector3(2f, y0 + 2.1f, 28.8f), new Vector3(21.1f, 4.2f, 0.08f), wall, false);
            Box("WallL", t, new Vector3(-8.55f, y0 + 2.1f, 22f), new Vector3(0.08f, 4.2f, 13.6f), wall, false);
            Box("WallR", t, new Vector3(12.55f, y0 + 2.1f, 22f), new Vector3(0.08f, 4.2f, 13.6f), wall, false);
            Box("StripeBack", t, new Vector3(2f, y0 + 3.2f, 28.74f), new Vector3(21.1f, 0.35f, 0.02f), green, false);
            // Fluorescent panels + lights.
            var glow = Mat("Fluorescent", new Color(0.95f, 0.98f, 1f), 0.5f, 0, new Color(2.6f, 2.8f, 3f));
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 2; j++)
                    Box("LightPanel", t, new Vector3(-4f + i * 6f, y0 + 4.1f, 18.5f + j * 6f), new Vector3(1.6f, 0.04f, 0.5f), glow, false);
            foreach (var p in new[] { new Vector3(-4f, y0 + 3.6f, 21.5f), new Vector3(2f, y0 + 3.6f, 21.5f), new Vector3(8f, y0 + 3.6f, 21.5f) })
            {
                var lg = Group("MartLight", t, p); var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(0.92f, 0.96f, 1f); l.intensity = 5f; l.range = 9f; l.shadows = LightShadows.None;
            }

            // Aisles of product.
            Color[] prod = { new Color(0.9f, 0.2f, 0.2f), new Color(0.95f, 0.75f, 0.15f), new Color(0.2f, 0.45f, 0.9f), new Color(0.3f, 0.75f, 0.3f), new Color(0.9f, 0.5f, 0.15f), new Color(0.75f, 0.3f, 0.75f) };
            var shelfM = Mat("MartShelf", new Color(0.78f, 0.78f, 0.8f), 0.4f, 0.4f);
            int pc = 0;
            foreach (float x in new[] { -6f, -3f, 0f })
            {
                var s = Group("Aisle", t, new Vector3(x, y0, 22.5f)).transform;
                Box("Shelf", s, new Vector3(0, 0.8f, 0), new Vector3(0.9f, 1.6f, 6.5f), shelfM, true);
                foreach (float side in new[] { -1f, 1f })
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 6; k++)
                            Box("Product", s, new Vector3(side * 0.5f, 0.3f + row * 0.5f, -2.7f + k * 1.08f), new Vector3(0.12f, 0.32f, 0.95f),
                                Mat("Product" + (pc % prod.Length), prod[pc++ % prod.Length], 0.35f), false);
            }
            // Coolers along the back wall (glowing doors, bottles).
            var cooler = Mat("CoolerGlass", new Color(0.6f, 0.8f, 0.9f), 0.95f, 0.1f, new Color(0.25f, 0.4f, 0.5f));
            for (int i = 0; i < 6; i++)
            {
                float x = -7.2f + i * 2.2f;
                Box("Cooler", t, new Vector3(x, y0 + 1.1f, 28.3f), new Vector3(2.1f, 2.2f, 0.8f), shelfM, true);
                Box("CoolerDoor", t, new Vector3(x, y0 + 1.15f, 27.88f), new Vector3(1.9f, 1.9f, 0.03f), cooler, false);
                for (int b = 0; b < 4; b++)
                    Box("Drinks", t, new Vector3(x, y0 + 0.5f + b * 0.45f, 28.05f), new Vector3(1.7f, 0.28f, 0.2f), Mat("Product" + ((i + b) % prod.Length), prod[(i + b) % prod.Length], 0.35f), false);
            }
            // Counter, register, lottery, cigarette wall behind the clerk.
            var counterM = Mat("MartCounter", new Color(0.9f, 0.9f, 0.86f), 0.4f);
            Box("Counter", t, new Vector3(7.5f, y0 + 0.5f, 17.6f), new Vector3(3.4f, 1.0f, 0.8f), counterM, true);
            Box("CounterTop", t, new Vector3(7.5f, y0 + 1.02f, 17.6f), new Vector3(3.5f, 0.05f, 0.85f), green, false);
            Box("Register", t, new Vector3(8.4f, y0 + 1.2f, 17.7f), new Vector3(0.45f, 0.3f, 0.4f), Mat("Register", new Color(0.2f, 0.2f, 0.22f), 0.5f), false);
            Box("RegisterScreen", t, new Vector3(8.4f, y0 + 1.42f, 17.6f), new Vector3(0.3f, 0.15f, 0.02f), Mat("RegisterScreen", new Color(0.2f, 0.5f, 0.3f), 0.9f, 0, new Color(0.3f, 1.2f, 0.5f)), false);
            Box("Lottery", t, new Vector3(6.3f, y0 + 1.3f, 17.4f), new Vector3(0.6f, 0.5f, 0.15f), Mat("Lottery", new Color(0.95f, 0.8f, 0.2f), 0.5f, 0, new Color(1.2f, 0.9f, 0.2f)), false);
            Box("CigaretteWall", t, new Vector3(7.5f, y0 + 1.6f, 20.4f), new Vector3(3.6f, 1.6f, 0.3f), Mat("CigWall", new Color(0.3f, 0.25f, 0.2f), 0.3f), true);
            for (int i = 0; i < 12; i++)
                Box("CigPack", t, new Vector3(6.0f + (i % 6) * 0.6f, y0 + 1.2f + (i / 6) * 0.6f, 20.22f), new Vector3(0.45f, 0.4f, 0.05f), Mat("Product" + (i % prod.Length), prod[i % prod.Length], 0.35f), false);
            Label3D("SUNNY MART", t, new Vector3(2f, y0 + 3.2f, 28.7f), 180f, 0.6f, new Color(0.15f, 0.55f, 0.32f));

            // Clerk + robbery.
            var clerk = new GameObject("SunnyMart_Clerk");
            clerk.transform.SetParent(t, false);
            clerk.transform.SetPositionAndRotation(new Vector3(7.5f, y0, 19.1f), Quaternion.Euler(0, 180, 0));
            var anim = Humanoid(clerk.transform,
                Mat("ClerkSkin", new Color(0.36f, 0.23f, 0.15f), 0.35f),
                Mat("ClerkShirt", new Color(0.12f, 0.55f, 0.32f), 0.25f),
                Mat("ClerkPants", new Color(0.15f, 0.15f, 0.18f), 0.2f),
                Mat("PedHair0", new Color(0.08f, 0.06f, 0.05f), 0.3f),
                Mat("PedShoes", new Color(0.2f, 0.18f, 0.16f), 0.3f), false);
            var cap = clerk.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.height = 1.8f; cap.radius = 0.32f;
            var rob = clerk.AddComponent<StoreRobbery>();
            rob.anim = anim;
            rob.bubble = AddSpeech(clerk.transform, 2.4f);
            rob.cashSpawn = Group("CashSpawn", t, new Vector3(7.0f, y0 + 1.08f, 17.5f)).transform;
            rob.cashMaterial = Mat("CashGreen", new Color(0.35f, 0.65f, 0.35f), 0.2f);
            rob.storeBounds = cavity;
        }
    }
}
