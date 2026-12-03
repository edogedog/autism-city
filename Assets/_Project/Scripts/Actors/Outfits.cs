using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;

namespace SundownCounty
{
    /// <summary>A five-layer wardrobe tuple: hat, eyewear, top, trousers, shoes ('' = original garment).</summary>
    public readonly struct Outfit : IEquatable<Outfit>
    {
        readonly string a, b, c, d, e;
        public Outfit(string hat, string glasses, string shirt, string bottom, string shoes) { a = hat ?? ""; b = glasses ?? ""; c = shirt ?? ""; d = bottom ?? ""; e = shoes ?? ""; }
        public Outfit(IList<string> parts) : this(parts[0], parts[1], parts[2], parts[3], parts[4]) { }
        public string Hat => a ?? ""; public string Glasses => b ?? ""; public string Shirt => c ?? ""; public string Bottom => d ?? ""; public string Shoes => e ?? "";
        public string this[int i] => i switch { 0 => Hat, 1 => Glasses, 2 => Shirt, 3 => Bottom, _ => Shoes };
        public Outfit With(int i, string v)
        {
            var p = ToArray(); p[i] = v ?? ""; return new Outfit(p);
        }
        public string[] ToArray() => new[] { Hat, Glasses, Shirt, Bottom, Shoes };
        public bool Equals(Outfit o) => Hat == o.Hat && Glasses == o.Glasses && Shirt == o.Shirt && Bottom == o.Bottom && Shoes == o.Shoes;
        public override bool Equals(object obj) => obj is Outfit o && Equals(o);
        public override int GetHashCode() => (Hat, Glasses, Shirt, Bottom, Shoes).GetHashCode();
        public static bool operator ==(Outfit x, Outfit y) => x.Equals(y);
        public static bool operator !=(Outfit x, Outfit y) => !x.Equals(y);
        public override string ToString() => $"{Hat}|{Glasses}|{Shirt}|{Bottom}|{Shoes}";
    }

    /// <summary>outfits.py: wardrobe catalogue and fitted garment meshes. Each layer can be changed independently.</summary>
    public static class Outfits
    {
        public static readonly string[] GROUPS = { "Hats", "Eyewear", "Tops", "Trousers", "Shoes" };
        public static readonly Outfit DEFAULT = new Outfit("", "", "", "", "");
        public static readonly (string key, string label, int price)[][] CATALOG =
        {
            new[] { ("", "Bare head", 0), ("fedora", "Purple fedora", 34), ("helmet", "Bike helmet", 42), ("cap", "Baseball cap", 18) },
            new[] { ("", "No eyewear", 0), ("shades", "Sunglasses", 24) },
            new[] { ("", "Original coral shirt", 0), ("plaid", "Plaid shirt", 32), ("leather", "Leather jacket", 64), ("red", "Red shirt", 16),
                    ("blue", "Blue shirt", 16), ("white", "White shirt", 16), ("hawaiian", "Hawaiian shirt", 38) },
            new[] { ("", "Original jeans", 0), ("shorts", "Shorts", 20), ("chinos", "Chinos", 31), ("black", "Black pants", 24) },
            new[] { ("", "Original shoes", 0), ("sneakers", "Sneakers", 26), ("dress", "Fancy shoes", 45), ("brown", "Brown shoes", 29) },
        };
        public static readonly Dictionary<string, string> COLORS = new Dictionary<string, string>
        {
            { "plaid", "8a404b" }, { "leather", "453a3c" }, { "red", "bc424c" }, { "blue", "4368ad" }, { "white", "ece8d9" }, { "hawaiian", "398e86" },
            { "shorts", "809687" }, { "chinos", "c1a077" }, { "black", "343440" }, { "sneakers", "e6dec8" }, { "dress", "292836" }, { "brown", "8c5d43" },
        };
        public static readonly HashSet<string> IDS = BuildIds();

        static HashSet<string> BuildIds()
        {
            var s = new HashSet<string>();
            foreach (var group in CATALOG) foreach (var (key, _, _) in group) if (key != "") s.Add(key);
            return s;
        }

        /// <summary>GARMENT_COLORS.get(key, fallback).</summary>
        public static string Color(string key, string fallback) => key != null && COLORS.TryGetValue(key, out var c) ? c : fallback;

        public static void TopDetail(Batch m, string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            Vector3 pt(double t, double y, double offset = .006)
            {
                double r = .215 + (y - .78) * .117 + offset;
                return new Vector3((float)(Math.Sin(t) * r), (float)y, (float)(Math.Cos(t) * r));
            }
            void patch(double a0, double b0, double y, double h, Tint tint, double lift = .007)
                => m.Quad(pt(a0, y, lift), pt(b0, y, lift), pt(b0, y + h, lift), pt(a0, y + h, lift), tint);
            // The print wraps around the torso so the back is visible in the chase camera.
            for (int i = 0; i < 24; i++)
            {
                double a = i * Math.PI * 2 / 24, b = (i + 1) * Math.PI * 2 / 24;
                if (key == "plaid")
                {
                    foreach (double y in new[] { .86, 1.01, 1.16, 1.31 }) { patch(a, b, y, .028, "384758"); patch(a, b, y + .038, .009, "e1aa82"); }
                    if (i % 3 == 0) { patch(a, a + .085, .80, .56, "46586b", .009); patch(a + .10, a + .13, .80, .56, "e1aa82", .01); }
                }
                if (key == "hawaiian" && i % 2 == 0)
                {
                    foreach (double y in new[] { .90 + (i % 3) * .04, 1.16 + (i % 3) * .04 })
                    {
                        double c = a + .08;
                        for (int j = 0; j < 5; j++)
                        {
                            double theta = j * Math.PI * 2 / 5;
                            m.Quad(pt(c, y, .011), pt(c + .060 * Math.Sin(theta - .55), y + .021 * Math.Cos(theta - .55), .011),
                                   pt(c + .115 * Math.Sin(theta), y + .044 * Math.Cos(theta), .012),
                                   pt(c + .060 * Math.Sin(theta + .55), y + .021 * Math.Cos(theta + .55), .011), "f3cd9d");
                        }
                        patch(c - .019, c + .019, y - .006, .015, "dd8a69", .014);
                    }
                }
                if (key == "leather") { patch(a, b, .81, .041, "262b33"); patch(a, b, 1.31, .018, "6c5650"); }
            }
            if (key == "leather")
            {
                foreach (int side in new[] { -1, 1 })
                    m.Quad(new Vector3(side * .02f, 1.34f, .28f), new Vector3(side * .18f, 1.38f, .202f), new Vector3(side * .104f, 1.17f, .265f), new Vector3(side * .02f, 1.34f, .28f), "79635a");
                m.Tube(new Vector3(-.04f, .87f, .235f), new Vector3(.028f, 1.30f, .279f), .008f, .008f, "ceba9e", METAL, 6);
            }
            foreach (float yy in new[] { .94f, 1.07f, 1.20f })
                if (key == "plaid" || key == "hawaiian") m.Box(0, yy, .225f + (yy - .78f) * .117f, .016f, .018f, .018f, "ebd7b3");
        }

        static readonly Dictionary<(string, string), GameObject> accessoryCache = new Dictionary<(string, string), GameObject>();

        /// <summary>accessories(hat, glasses): cached hat and eyewear mesh.</summary>
        public static GameObject Accessories(string hat, string glasses)
        {
            if (accessoryCache.TryGetValue((hat, glasses), out var cached) && cached) return cached;
            var m = new Batch();
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            if (hat == "fedora")
            {
                PeopleDetail.Oval(m, 0, 1.752f, .018f, .227f, .028f, .247f, "784c86");
                m.Tube(V(0, 1.755f, -.009f), V(0, 1.90f, -.019f), .153f, .117f, "896092", PAINT, 12);
                m.Tube(V(0, 1.768f, -.009f), V(0, 1.805f, -.01f), .155f, .149f, "453849", PAINT, 12);
                PeopleDetail.Oval(m, 0, 1.90f, -.014f, .086f, .013f, .094f, "6d4a79");
            }
            else if (hat == "cap")
            {
                PeopleDetail.Oval(m, 0, 1.762f, -.014f, .17f, .119f, .173f, "334e70");
                PeopleDetail.Oval(m, 0, 1.75f, .15f, .151f, .022f, .143f, "3e6381");
                m.Box(0, 1.794f, .141f, .071f, .060f, .014f, "edc78a");
            }
            else if (hat == "helmet")
            {
                PeopleDetail.Oval(m, 0, 1.754f, 0, .184f, .143f, .192f, "efbc5f");
                foreach (float x in new[] { -.091f, 0f, .091f }) PeopleDetail.Oval(m, x, 1.871f, .001f, .021f, .017f, .083f, "40515a");
                foreach (int sign in new[] { -1, 1 })
                    m.Tube(V(sign * .158f, 1.75f, .02f), V(sign * .074f, 1.49f, .057f), .012f, .012f, "494a4d", RUBBER, 6);
            }
            if (glasses == "shades")
            {
                foreach (int sign in new[] { -1, 1 })
                {
                    PeopleDetail.Oval(m, sign * .075f, 1.635f, .156f, .078f, .045f, .019f, "293a45", METAL);
                    PeopleDetail.Oval(m, sign * .075f, 1.635f, .169f, .062f, .032f, .016f, "354e66", GLASS);
                    m.Tube(V(sign * .14f, 1.645f, .132f), V(sign * .15f, 1.65f, -.07f), .009f, .009f, "453f40", METAL, 6);
                }
                m.Box(0, 1.645f, .164f, .047f, .014f, .014f, "b59770", METAL);
            }
            return accessoryCache[(hat, glasses)] = Geo.Template(m, "hat and glasses");
        }

        public static void Footwear(Batch m, string key)
        {
            if (string.IsNullOrEmpty(key)) { m.Box(0, -.34f, .055f, .17f, .13f, .30f, "534956", RUBBER); return; }
            string tint = COLORS[key];
            PeopleDetail.Oval(m, 0, -.337f, .066f, .103f, .076f, .173f, tint, PAINT);
            m.Box(0, -.40f, .068f, .175f, .028f, .284f, key == "sneakers" ? "ede5cf" : "382e31", RUBBER);
            if (key == "dress") m.Box(0, -.387f, -.044f, .162f, .052f, .08f, "302a31");
            foreach (float z in new[] { .066f, .094f, .123f })
                m.Box(0, -.277f, z, .085f, .010f, .013f, key == "sneakers" ? "f6e5d1" : "644a3e", PAINT);
        }
    }
}
