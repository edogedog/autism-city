using System;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>people_detail.py: lofted face and clothing meshes for the shopkeepers and the player's vest.</summary>
    public static class PeopleDetail
    {
        public static void Loft(Batch m, float cx, float cz, (float y, float w, float d, float off)[] rings, Tint tint, int mat = PAINT, int n = 20)
        {
            for (int i = 0; i + 1 < rings.Length; i++)
            {
                var (y, w, d, off) = rings[i]; var (yy, ww, dd, nn) = rings[i + 1];
                for (int j = 0; j < n; j++)
                {
                    double a = j * Math.PI * 2 / n, b = (j + 1) * Math.PI * 2 / n;
                    Vector3 vertex(double k, float h, float rx, float rz, float shift)
                        => new Vector3((float)(cx + rx * Math.Sin(k)), h, (float)(cz + shift + rz * Math.Cos(k)));
                    double slope = ((w + d) - (ww + dd)) * .5 / Math.Max(.001, yy - y), angle = (a + b) * .5, norm = Math.Sqrt(slope * slope + 1);
                    m.Quad(vertex(a, y, w, d, off), vertex(b, y, w, d, off), vertex(b, yy, ww, dd, nn), vertex(a, yy, ww, dd, nn),
                           tint, mat, null, new Vector3((float)(Math.Sin(angle) / norm), (float)(slope / norm), (float)(Math.Cos(angle) / norm)));
                }
            }
        }

        public static void Oval(Batch m, float x, float y, float z, float rx, float ry, float rz, Tint tint, int mat = PAINT, int n = 16)
        {
            var rings = new (float, float, float, float)[9];
            for (int i = 0; i < 9; i++)
            {
                double a = -Math.PI / 2 + Math.PI * i / 8;
                rings[i] = ((float)(y + ry * Math.Sin(a)), (float)(rx * Math.Cos(a)), (float)(rz * Math.Cos(a)), 0f);
            }
            Loft(m, x, z, rings, tint, mat, n);
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Look id of the Fuentes crew's masked reinforcement (black balaclava and hoodie).</summary>
        public const int MASKED = 40;

        /// <summary>A black knit balaclava with an eye slit, over a dark hoodie with a kangaroo pocket.</summary>
        static void Balaclava(Batch m, string skin, string shirt)
        {
            const string knit = "1c1c21", rib = "2a2a31";
            Loft(m, 0, 0, new[] { (.78f, .205f, .150f, -.005f), (.85f, .229f, .163f, 0f), (1.13f, .244f, .170f, .01f),
                (1.30f, .266f, .174f, .005f), (1.375f, .243f, .141f, 0f), (1.40f, .150f, .112f, 0f) }, shirt, PAINT, 20);
            Loft(m, 0, 0, new[] { (.78f, .207f, .152f, -.005f), (.83f, .208f, .153f, -.005f) }, "1d1e23", PAINT, 20);
            m.Box(0, .95f, .168f, .25f, .15f, .03f, "1f2025");
            m.Box(0, 1.025f, .182f, .25f, .012f, .012f, "34353b");
            foreach (int side in new[] { -1, 1 }) m.Tube(V(side * .045f, 1.36f, .15f), V(side * .05f, 1.19f, .175f), .006f, .006f, "8e8f93", PAINT, 5);
            // Hood bunched behind the neck.
            Oval(m, 0, 1.41f, -.085f, .15f, .07f, .09f, shirt, PAINT, 14);
            m.Tube(V(0, 1.36f, 0), V(0, 1.49f, .008f), .086f, .088f, knit, PAINT, 14);
            Loft(m, 0, .002f, new[] { (1.443f, .062f, .068f, .015f), (1.472f, .106f, .092f, .020f), (1.541f, .139f, .129f, .006f),
                (1.621f, .150f, .142f, 0f), (1.706f, .146f, .136f, -.006f), (1.760f, .106f, .107f, -.008f), (1.791f, .036f, .040f, -.018f) }, knit, PAINT, 22);
            foreach (float y in new[] { 1.47f, 1.50f }) Loft(m, 0, .002f, new[] { (y, .118f, .106f, .02f), (y + .008f, .12f, .108f, .02f) }, rib, PAINT, 22);
            foreach (int side in new[] { -1, 1 }) Oval(m, side * .145f, 1.579f, -.003f, .025f, .04f, .022f, knit, PAINT, 12);
            // The eye slit: a band of skin, the eyes and a knit brow above it.
            Loft(m, 0, .002f, new[] { (1.607f, .149f, .1415f, .0f), (1.649f, .149f, .1405f, -.001f) }, skin, SKIN, 22);
            foreach (int side in new[] { -1, 1 })
            {
                Oval(m, side * .059f, 1.628f, .131f, .027f, .013f, .012f, "dfd1bb", PAINT, 12);
                Oval(m, side * .058f, 1.629f, .142f, .011f, .011f, .006f, "2b2624", PAINT, 10);
                m.Tube(V(side * .03f, 1.652f, .139f), V(side * .1f, 1.653f, .118f), .009f, .009f, knit, PAINT, 7);
            }
            Oval(m, 0, 1.58f, .14f, .024f, .036f, .026f, knit, PAINT);
            Oval(m, 0, 1.55f, .153f, .034f, .016f, .022f, knit, PAINT);
        }

        /// <summary>Three residents with individual haircuts and everyday clothes for the close shots.</summary>
        public static void CrewMember(Batch m, int look, string skin, string shirt)
        {
            if (look == MASKED) { Balaclava(m, skin, shirt); return; }
            int variant = look == 4 ? 0 : look == 12 ? 1 : look == 19 ? 2 : 0;
            Loft(m, 0, 0, new[] { (.78f, .197f, .143f, -.005f), (.85f, .221f, .157f, 0f), (1.13f, .236f, .163f, .01f),
                (1.30f, .258f, .167f, .005f), (1.375f, .235f, .134f, 0f), (1.40f, .143f, .105f, 0f) }, shirt, PAINT, 20);
            m.Tube(V(0, 1.36f, 0), V(0, 1.49f, .008f), .078f, .081f, skin, SKIN, 14);
            if (variant == 0)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    m.Quad(V(0, 1.37f, .136f), V(side * .104f, 1.37f, .130f), V(side * .060f, .84f, .159f), V(0, .84f, .165f), "e3d6b7");
                    m.Tube(V(side * .101f, 1.363f, .144f), V(side * .062f, .85f, .174f), .009f, .008f, "526e82", PAINT, 6);
                    m.Box(side * .148f, 1.216f, .149f, .084f, .085f, .037f, "637f92");
                }
            }
            else if (variant == 1)
            {
                foreach (float y in new[] { 1.07f, 1.12f })
                    Loft(m, 0, 0, new[] { (y, .237f, .170f, .008f), (y + .029f, .238f, .170f, .008f) }, "d6b28a", PAINT, 20);
            }
            else
            {
                foreach (int side in new[] { -1, 1 })
                {
                    m.Box(side * .124f, 1.224f, .152f, .108f, .086f, .036f, "5f8276");
                    m.Tube(V(side * .131f, 1.383f, .105f), V(side * .053f, 1.287f, .157f), .015f, .009f, "b4bf9e", PAINT, 7);
                }
                for (int j = 0; j < 5; j++) m.Box(0, 1.29f - j * .077f, .182f, .014f, .014f, .009f, "d6c6a9");
            }
            Loft(m, 0, .002f, new[] { (1.443f, .055f, .061f, .015f), (1.472f, .099f, .085f, .020f), (1.541f, .132f, .122f, .006f),
                (1.621f, .143f, .135f, 0f), (1.706f, .139f, .129f, -.006f), (1.760f, .099f, .100f, -.008f), (1.783f, .033f, .036f, -.018f) }, skin, SKIN, 22);
            string hair = new[] { "3c3230", "49382e", "353037" }[variant];
            foreach (int side in new[] { -1, 1 })
            {
                Oval(m, side * .138f, 1.579f, -.003f, .022f, .038f, .019f, skin, SKIN, 12);
                Oval(m, side * .059f, 1.627f, .125f, .027f, .013f, .012f, "dfd1bb", PAINT, 12);
                Oval(m, side * .058f, 1.628f, .136f, .011f, .011f, .006f, "393633", PAINT, 10);
                m.Tube(V(side * .035f, 1.652f, .131f), V(side * .094f, 1.651f, .105f), .008f, .008f, hair, PAINT, 7);
            }
            Oval(m, 0, 1.588f, .135f, .021f, .044f, .026f, skin, SKIN);
            Oval(m, 0, 1.557f, .151f, .031f, .017f, .024f, skin, SKIN);
            m.Tube(V(-.033f, 1.523f, .132f), V(.033f, 1.521f, .131f), .006f, .005f, "8f6658", PAINT, 7);
            Loft(m, 0, -.013f, new[] { (1.688f, .144f, .139f, -.004f), (1.741f, .139f, .132f, -.010f), (1.781f, .096f, .092f, -.008f),
                (1.797f, .016f, .026f, -.011f) }, hair, PAINT, 20);
            if (variant == 0)
            {
                for (int j = 0; j < 7; j++)
                {
                    float xx = -.10f + j * .03f;
                    Oval(m, xx, 1.752f + .013f * (float)Math.Cos(j * .46), .055f, .052f, .045f, .086f, hair, PAINT, 10);
                }
            }
            else if (variant == 1)
            {
                foreach (int side in new[] { -1, 1 }) m.Tube(V(side * .004f, 1.544f, .146f), V(side * .044f, 1.537f, .127f), .008f, .005f, hair, PAINT, 9);
                Oval(m, 0, 1.475f, .109f, .032f, .011f, .014f, hair, PAINT, 10);
            }
            else
            {
                for (int j = 0; j < 11; j++)
                {
                    double a = j * Math.PI * 2 / 11;
                    Oval(m, (float)(.112 * Math.Cos(a)), (float)(1.745 + .010 * Math.Sin(3 * a)), (float)(.112 * Math.Sin(a) - .009), .047f, .044f, .044f, hair, PAINT, 10);
                }
            }
        }

        public static void Merchant(Batch m, string role, string skin)
        {
            bool clerk = role == "cashier"; string top = clerk ? "438678" : "444e58", hair = clerk ? "3b3430" : "51443e";
            Loft(m, 0, 0, new[] { (.77f, .165f, .113f, 0f), (.87f, .20f, .14f, -.008f), (1.13f, .225f, .154f, 0f),
                (1.29f, .254f, .166f, 0f), (1.36f, .259f, .144f, -.006f), (1.395f, .19f, .12f, 0f) }, top);
            foreach (int s in new[] { -1, 1 })
                m.Quad(V(s * .019f, 1.386f, .127f), V(s * .137f, 1.372f, .124f), V(s * .083f, 1.277f, .154f), V(s * .018f, 1.344f, .154f),
                       clerk ? "dbdac0" : "66727a");
            if (clerk)
            {
                m.Box(0, 1.016f, .143f, .335f, .40f, .03f, "365a51"); m.Box(0, 1.25f, .152f, .252f, .18f, .023f, "365a51");
                foreach (int s in new[] { -1, 1 }) m.Tube(V(s * .104f, 1.28f, .158f), V(s * .135f, 1.391f, .048f), .014f, .012f, "364f48", PAINT, 7);
                m.Box(.072f, 1.283f, .175f, .088f, .039f, .013f, "ece3b8"); m.Box(.072f, 1.281f, .183f, .052f, .007f, .003f, "586258");
            }
            else
            {
                foreach (int s in new[] { -1, 1 })
                {
                    m.Box(s * .124f, 1.21f, .138f, .117f, .12f, .037f, "515962"); m.Box(s * .124f, 1.258f, .160f, .118f, .025f, .015f, "70767a");
                }
                for (int i = 0; i < 4; i++) m.Box(0, 1.34f - i * .103f, .159f, .013f, .013f, .011f, "94877c");
            }
            Loft(m, 0, 0, new[] { (1.36f, .069f, .067f, .008f), (1.48f, .077f, .074f, .017f) }, skin, SKIN);
            Loft(m, 0, 0, new[] { (1.432f, .048f, .055f, .025f), (1.458f, .084f, .082f, .03f), (1.494f, .109f, .111f, .018f),
                (1.551f, .129f, .129f, .002f), (1.616f, .14f, .140f, -.002f), (1.695f, .139f, .133f, -.006f),
                (1.754f, .107f, .114f, -.016f), (1.787f, .015f, .041f, -.02f) }, skin, SKIN, 24);
            foreach (int s in new[] { -1, 1 })
            {
                Oval(m, s * .132f, 1.57f, -.003f, .027f, .043f, .02f, skin, SKIN);
                Oval(m, s * .138f, 1.573f, .012f, .011f, .024f, .008f, "ac7563", SKIN);
                if (clerk)
                {
                    Oval(m, s * .063f, 1.621f, .122f, .028f, .013f, .012f, "ede4d1");
                    Oval(m, s * .063f, 1.622f, .135f, .010f, .012f, .004f, "443e32");
                    m.Tube(V(s * .034f, 1.649f, .134f), V(s * .093f, 1.643f, .104f), .008f, .009f, hair, PAINT, 8);
                }
            }
            Oval(m, 0, 1.585f, .137f, .021f, .048f, .023f, skin, SKIN);
            Oval(m, 0, 1.557f, .157f, .029f, .019f, .021f, skin, SKIN);
            Loft(m, 0, -.002f, new[] { (1.689f, .142f, .133f, -.007f), (1.734f, .14f, .135f, -.012f), (1.773f, .092f, .102f, -.018f), (1.79f, .012f, .02f, -.021f) }, hair, PAINT);
            foreach (int side in new[] { -1, 1 }) Oval(m, side * .128f, 1.648f, -.036f, .017f, .048f, .068f, hair);
            if (clerk)
            {
                Loft(m, 0, -.004f, new[] { (1.708f, .149f, .15f, 0f), (1.744f, .15f, .153f, -.004f), (1.792f, .119f, .114f, -.016f), (1.808f, .017f, .02f, -.012f) }, "2d7160");
                Oval(m, 0, 1.721f, .134f, .134f, .011f, .104f, "397a60"); m.Box(0, 1.756f, .147f, .054f, .032f, .006f, "f0d9a6");
            }
            else
            {
                foreach (int s in new[] { -1, 1 })
                {
                    Oval(m, s * .065f, 1.624f, .124f, .065f, .034f, .022f, "362f2d", RUBBER);
                    Oval(m, s * .064f, 1.622f, .141f, .056f, .026f, .014f, "a96f26", METAL);
                    m.Tube(V(s * .121f, 1.634f, .101f), V(s * .142f, 1.611f, -.047f), .008f, .007f, "282f35", RUBBER, 6);
                }
                m.Tube(V(-.032f, 1.636f, .148f), V(.032f, 1.636f, .148f), .007f, .007f, "322e28", RUBBER, 7);
                foreach (int s in new[] { -1, 1 }) m.Tube(V(s * .012f, 1.518f, .143f), V(s * .059f, 1.511f, .127f), .01f, .006f, hair, PAINT, 7);
            }
        }

        public static void BeachBody(Batch m, int look, string role, string skin, string fabric)
        {
            // Sun gear, sleeveless jerseys and beach shorts share the walking skeleton.
            string top = role == "sunbather" && look % 3 == 1 ? skin : fabric;
            Loft(m, 0, 0, new[] { (.79f, .161f, .112f, 0f), (.92f, .186f, .127f, 0f), (1.14f, .201f, .146f, 0f),
                (1.29f, .241f, .151f, -.006f), (1.35f, .254f, .13f, -.006f), (1.39f, .168f, .102f, 0f) }, top, top == skin ? SKIN : PAINT, 16);
            m.Tube(V(0, 1.35f, 0), V(0, 1.49f, 0), .092f, .090f, skin, SKIN, 10);
            Oval(m, 0, 1.593f, 0, .134f, .164f, .128f, skin, SKIN, 16);
            string hair = new[] { "4b3830", "503f36", "8a6846", "34323a" }[look % 4];
            Loft(m, 0, -.012f, new[] { (1.667f, .132f, .119f, 0f), (1.710f, .129f, .128f, -.004f), (1.753f, .085f, .089f, -.009f), (1.766f, .006f, .011f, 0f) }, hair);
            Oval(m, 0, 1.585f, .122f, .022f, .036f, .029f, skin, SKIN, 12);
            foreach (int side in new[] { -1, 1 })
            {
                Oval(m, side * .138f, 1.592f, -.007f, .023f, .038f, .025f, skin, SKIN, 12);
                Oval(m, side * .060f, 1.623f, .112f, .033f, .015f, .012f, "493c37", PAINT, 12);
            }
            if (look % 3 == 0)
            {
                m.Tube(V(0, 1.682f, 0), V(0, 1.700f, 0), .144f, .142f, fabric, PAINT, 18);
                Oval(m, 0, 1.692f, .113f, .115f, .008f, .106f, fabric);
            }
            if (role == "sunbather" && look % 2 != 0)
            {
                foreach (int side in new[] { -1, 1 }) Oval(m, side * .061f, 1.625f, .124f, .054f, .024f, .015f, "414d57", METAL);
                m.Tube(V(-.032f, 1.633f, .130f), V(.032f, 1.633f, .130f), .006f, .006f, "5b4d4c", PAINT, 5);
            }
            if (top != skin)
            {
                foreach (int side in new[] { -1, 1 }) m.Tube(V(side * .177f, 1.26f, .088f), V(side * .154f, 1.38f, .04f), .018f, .018f, "eee0b7", PAINT, 7);
                m.Tube(V(-.08f, 1.357f, .10f), V(0, 1.32f, .127f), .012f, .011f, "eee0b7", PAINT, 7);
                m.Tube(V(0, 1.32f, .127f), V(.08f, 1.357f, .10f), .011f, .012f, "eee0b7", PAINT, 7);
            }
            Loft(m, 0, 0, new[] { (.795f, .189f, .14f, 0f), (.859f, .184f, .14f, 0f) }, "eecc99", PAINT, 14);
        }

        static GameObject vest;

        public static GameObject VestMesh()
        {
            if (vest) return vest;
            var m = new Batch();
            Loft(m, 0, 0, new[] { (.85f, .240f, .242f, 0f), (.90f, .253f, .253f, 0f), (1.13f, .288f, .284f, 0f),
                (1.275f, .30f, .298f, 0f), (1.331f, .273f, .277f, 0f) }, "435351", RUBBER);
            // Flat fitted panels lie over the curved shirt, including the lower back.
            foreach (int side in new[] { -1, 1 })
            {
                m.Box(0, 1.105f, side * .266f, .335f, .365f, .081f, "53605a", RUBBER);
                foreach (float xx in new[] { -.142f, .142f }) m.Box(xx, 1.11f, side * .305f, .012f, .32f, .008f, "687365", PAINT);
                m.Tube(V(side * .16f, 1.26f, -.214f), V(side * .154f, 1.392f, -.025f), .052f, .048f, "697662", RUBBER, 8);
                m.Tube(V(side * .154f, 1.392f, -.025f), V(side * .142f, 1.29f, .212f), .048f, .052f, "697662", RUBBER, 8);
                m.Box(side * .10f, 1.019f, .306f, .121f, .16f, .042f, "69745e", RUBBER);
                m.Box(side * .10f, 1.080f, .33f, .124f, .036f, .013f, "939677");
            }
            m.Box(0, 1.228f, .311f, .147f, .048f, .012f, "ab9f7e");
            for (int j = 0; j < 3; j++) m.Box(0, 1.002f + j * .065f, -.314f, .296f, .026f, .010f, "7d846e");
            return vest = Geo.Template(m, "woven protective vest");
        }
    }
}
