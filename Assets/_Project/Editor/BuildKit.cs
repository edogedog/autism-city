using System.Collections.Generic;
using System.IO;
using SundownCounty.Vehicles;
using SundownCounty.World;
using UnityEditor;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>
    /// Reusable editor-time construction helpers: materials, primitives, buildings, props, vehicles.
    /// All geometry here is PLACEHOLDER art built from primitives — designed so each piece can be
    /// swapped for an imported model later without touching gameplay code.
    /// </summary>
    public static class BuildKit
    {
        public const string MatFolder = "Assets/_Project/Materials/Generated";
        public const string DataFolder = "Assets/_Project/Data";
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Font font;
        public static System.Random Rng = new System.Random(1985);

        public static void Reset() { cache.Clear(); Rng = new System.Random(1985); }

        public static float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        public static int RI(int a, int bExclusive) => Rng.Next(a, bExclusive);
        public static T Pick<T>(IList<T> list) => list[Rng.Next(list.Count)];

        // ---------------------------------------------------------------- materials
        public static Material Mat(string name, Color color, float smooth = 0.25f, float metal = 0f, Color? emission = null)
        {
            if (cache.TryGetValue(name, out var m) && m) return m;
            EnsureFolder(MatFolder);
            string path = $"{MatFolder}/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else m.DisableKeyword("_EMISSION");
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            cache[name] = m;
            return m;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static Font DefaultFont => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        // ---------------------------------------------------------------- primitives
        public static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = true, float rotY = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Group(string name, Transform parent, Vector3 pos = default, float rotY = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            return go;
        }

        /// <summary>Depth-tested sign text material (custom shader). glow > 1 makes neon signs bloom.</summary>
        public static Material TextMaterial(float glow)
        {
            string name = glow > 1.01f ? "WorldTextGlow" : "WorldText";
            if (cache.TryGetValue(name, out var m) && m) return m;
            EnsureFolder(MatFolder);
            string path = $"{MatFolder}/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("SundownCounty/WorldText")); AssetDatabase.CreateAsset(m, path); }
            m.mainTexture = DefaultFont.material.mainTexture;
            m.SetFloat("_Glow", glow);
            EditorUtility.SetDirty(m);
            cache[name] = m;
            return m;
        }

        public static TextMesh Label3D(string text, Transform parent, Vector3 pos, float rotY, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float glow = 1f)
        {
            var go = new GameObject("Text_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.font = DefaultFont; tm.fontSize = 64; tm.characterSize = size * 0.1f;
            tm.anchor = anchor; tm.alignment = TextAlignment.Center; tm.color = color;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMaterial(glow);
            return tm;
        }

        /// <summary>Glowing neon tube frame (blooms at night) around a sign.</summary>
        public static void NeonFrame(Transform parent, Vector3 center, float w, float h, float rotY, Material neon)
        {
            var g = Group("Neon", parent, center, rotY).transform;
            float t = 0.16f;
            Box("Top", g, new Vector3(0, h / 2, 0), new Vector3(w, t, t), neon, false);
            Box("Bottom", g, new Vector3(0, -h / 2, 0), new Vector3(w, t, t), neon, false);
            Box("Left", g, new Vector3(-w / 2, 0, 0), new Vector3(t, h, t), neon, false);
            Box("Right", g, new Vector3(w / 2, 0, 0), new Vector3(t, h, t), neon, false);
        }

        public static void MarkStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        }

        // ---------------------------------------------------------------- building
        public struct BuildingStyle
        {
            public Material wall, trim, window, roof;
            public float floorHeight;
            public bool awning; public Material awningMat;
            public bool balconies;
        }

        /// <summary>
        /// Stylised Florida stucco building: plinth, trim bands, glowing window bands, roof parapet,
        /// rooftop AC units, optional balconies and awning. Front faces local +Z.
        /// </summary>
        public static GameObject Building(string name, Transform parent, Vector3 pos, float rotY, Vector3 size, BuildingStyle s, int seed = 0)
        {
            var root = Group(name, parent, pos, rotY);
            var t = root.transform;
            float w = size.x, h = size.y, d = size.z;
            Box("Walls", t, new Vector3(0, h / 2, 0), size, s.wall);
            Box("Base", t, new Vector3(0, 0.35f, 0), new Vector3(w + 0.12f, 0.7f, d + 0.12f), s.trim, false);
            Box("Parapet", t, new Vector3(0, h + 0.3f, 0), new Vector3(w + 0.3f, 0.6f, d + 0.3f), s.trim, false);
            Box("Roof", t, new Vector3(0, h + 0.05f, 0), new Vector3(w - 0.2f, 0.1f, d - 0.2f), s.roof, false);

            int floors = Mathf.Max(1, Mathf.FloorToInt(h / s.floorHeight));
            for (int f = 0; f < floors; f++)
            {
                float y = f * s.floorHeight + s.floorHeight * 0.55f;
                if (f == 0 && floors > 1 && s.awning) continue; // shopfront floor handled separately
                float bandH = s.floorHeight * 0.42f;
                // Window bands on all four sides, slightly proud of the wall.
                Box("WinF" + f, t, new Vector3(0, y, d / 2 + 0.03f), new Vector3(w * 0.86f, bandH, 0.06f), s.window, false);
                Box("WinB" + f, t, new Vector3(0, y, -d / 2 - 0.03f), new Vector3(w * 0.86f, bandH, 0.06f), s.window, false);
                Box("WinL" + f, t, new Vector3(-w / 2 - 0.03f, y, 0), new Vector3(0.06f, bandH, d * 0.82f), s.window, false);
                Box("WinR" + f, t, new Vector3(w / 2 + 0.03f, y, 0), new Vector3(0.06f, bandH, d * 0.82f), s.window, false);
                // Vertical mullions break the bands into windows.
                int cols = Mathf.Max(2, Mathf.RoundToInt(w / 3f));
                for (int c = 1; c < cols; c++)
                {
                    float x = -w * 0.43f + c * (w * 0.86f / cols);
                    Box("Mullion", t, new Vector3(x, y, d / 2 + 0.07f), new Vector3(0.18f, bandH + 0.05f, 0.05f), s.trim, false);
                }
                if (f > 0) Box("Trim" + f, t, new Vector3(0, f * s.floorHeight, 0), new Vector3(w + 0.1f, 0.18f, d + 0.1f), s.trim, false);
                if (s.balconies && f > 0)
                {
                    int bal = Mathf.Max(1, Mathf.RoundToInt(w / 7f));
                    for (int b = 0; b < bal; b++)
                    {
                        float x = -w / 2 + (b + 0.5f) * (w / bal);
                        Box("Balcony", t, new Vector3(x, f * s.floorHeight + 0.1f, d / 2 + 0.75f), new Vector3(3f, 0.2f, 1.5f), s.trim, false);
                        Box("Rail", t, new Vector3(x, f * s.floorHeight + 0.65f, d / 2 + 1.45f), new Vector3(3f, 0.9f, 0.06f), s.trim, false);
                    }
                }
            }
            if (s.awning)
            {
                Box("Shopfront", t, new Vector3(0, 1.6f, d / 2 + 0.04f), new Vector3(w * 0.8f, 2.6f, 0.08f), s.window, false);
                Box("Awning", t, new Vector3(0, 3.2f, d / 2 + 1f), new Vector3(w * 0.9f, 0.12f, 2f), s.awningMat ? s.awningMat : s.trim, false);
            }
            // Rooftop clutter.
            var rng = new System.Random(seed + name.GetHashCode());
            int ac = 1 + rng.Next(3);
            var acMat = Mat("RoofAC", new Color(0.72f, 0.72f, 0.7f), 0.4f, 0.3f);
            for (int i = 0; i < ac; i++)
            {
                float x = (float)(rng.NextDouble() - 0.5) * (w - 3f), z = (float)(rng.NextDouble() - 0.5) * (d - 3f);
                Box("AC", t, new Vector3(x, h + 0.6f, z), new Vector3(1.4f, 1f, 1.1f), acMat, false);
            }
            MarkStatic(root);
            return root;
        }

        // ---------------------------------------------------------------- props
        public static GameObject Palm(Transform parent, Vector3 pos, float height = -1)
        {
            if (height < 0) height = R(6.5f, 11f);
            var root = Group("Palm", parent, pos, R(0, 360));
            var trunkMat = Mat("PalmTrunk", new Color(0.45f, 0.36f, 0.26f), 0.1f);
            var leafMat = Mat("PalmLeaf", new Color(0.3f, 0.58f, 0.2f), 0.35f);
            var leafMat2 = Mat("PalmLeafDark", new Color(0.22f, 0.48f, 0.17f), 0.35f);
            int segs = 7;
            float lean = R(-6f, 6f), segH = height / segs;
            Vector3 p = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float r = Mathf.Lerp(0.42f, 0.26f, i / (float)segs);
                var q = Quaternion.Euler(lean * i / segs, 0, lean * 0.5f * i / segs);
                Prim(PrimitiveType.Cylinder, "Trunk", root.transform, p + q * Vector3.up * segH * 0.5f, new Vector3(r, segH * 0.5f, r), trunkMat, false, q);
                p += q * Vector3.up * segH;
            }
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.35f; col.height = height; col.center = new Vector3(0, height / 2, 0);
            var crown = Group("Crown", root.transform, p);
            crown.AddComponent<PalmSway>();
            int fronds = 9;
            for (int i = 0; i < fronds; i++)
            {
                float yaw = i * 360f / fronds + R(-10, 10);
                var piv = Group("FrondPivot", crown.transform, Vector3.zero, yaw).transform;
                piv.localRotation = Quaternion.Euler(R(-12f, 12f), yaw, 0);
                Prim(PrimitiveType.Cube, "Frond", piv, new Vector3(0, -0.2f, 1.9f), new Vector3(0.9f, 0.05f, 3.8f), i % 2 == 0 ? leafMat : leafMat2, false,
                    Quaternion.Euler(14, 0, 0));
                Prim(PrimitiveType.Cube, "FrondTip", piv, new Vector3(0, -1.0f, 4.3f), new Vector3(0.6f, 0.04f, 1.6f), i % 2 == 0 ? leafMat : leafMat2, false,
                    Quaternion.Euler(38, 0, 0));
            }
            var coco = Mat("Coconut", new Color(0.3f, 0.22f, 0.1f), 0.2f);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Sphere, "Coconut", crown.transform, new Vector3(R(-0.3f, 0.3f), -0.35f, R(-0.3f, 0.3f)), Vector3.one * 0.32f, coco);
            return root;
        }

        public static GameObject Bush(Transform parent, Vector3 pos)
        {
            var m = Mat("Bush", new Color(0.18f, 0.4f, 0.17f), 0.2f);
            float s = R(0.8f, 1.6f);
            var go = Prim(PrimitiveType.Sphere, "Bush", parent, pos + Vector3.up * s * 0.35f, new Vector3(s * 1.3f, s * 0.8f, s), m);
            if (Rng.NextDouble() < 0.4)
                Prim(PrimitiveType.Sphere, "Flowers", go.transform, new Vector3(0.2f, 0.25f, 0.1f), Vector3.one * 0.5f,
                    Mat("Hibiscus", new Color(0.95f, 0.25f, 0.45f), 0.3f));
            return go;
        }

        public static GameObject Lamp(Transform parent, Vector3 pos, float rotY)
        {
            var root = Group("StreetLamp", parent, pos, rotY);
            var pole = Mat("LampPole", new Color(0.22f, 0.24f, 0.26f), 0.5f, 0.6f);
            var bulbMat = Mat("LampBulb", new Color(1f, 0.9f, 0.7f), 0.8f, 0f, Color.black);
            var p = Prim(PrimitiveType.Cylinder, "Pole", root.transform, new Vector3(0, 3.5f, 0), new Vector3(0.18f, 3.5f, 0.18f), pole, true);
            Box("Arm", root.transform, new Vector3(0, 6.9f, 1.1f), new Vector3(0.12f, 0.12f, 2.2f), pole, false);
            var bulb = Box("Bulb", root.transform, new Vector3(0, 6.75f, 2.1f), new Vector3(0.5f, 0.15f, 0.8f), bulbMat, false);
            var lightGo = Group("Light", root.transform, new Vector3(0, 6.6f, 2.1f));
            lightGo.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Spot; l.range = 22f; l.spotAngle = 120f; l.innerSpotAngle = 70f;
            l.intensity = 260f; l.color = new Color(1f, 0.78f, 0.5f); l.shadows = LightShadows.None;
            var sl = root.AddComponent<SundownCounty.World.StreetLamp>();
            sl.lamp = l; sl.bulb = bulb.GetComponent<Renderer>();
            return root;
        }

        public static TrafficLightController TrafficSignal(Transform parent, Vector3 center, float roadHalf)
        {
            var root = Group("TrafficSignal", parent, center);
            var ctrl = root.AddComponent<TrafficLightController>();
            var pole = Mat("SignalPole", new Color(0.18f, 0.18f, 0.18f), 0.4f, 0.5f);
            var housing = Mat("SignalHousing", new Color(0.08f, 0.08f, 0.08f), 0.3f);
            var red = Mat("SignalRed", new Color(0.6f, 0.05f, 0.05f), 0.8f, 0f, Color.black);
            var yel = Mat("SignalYellow", new Color(0.6f, 0.45f, 0.05f), 0.8f, 0f, Color.black);
            var grn = Mat("SignalGreen", new Color(0.05f, 0.6f, 0.2f), 0.8f, 0f, Color.black);
            var nsR = new List<Renderer>(); var nsY = new List<Renderer>(); var nsG = new List<Renderer>();
            var ewR = new List<Renderer>(); var ewY = new List<Renderer>(); var ewG = new List<Renderer>();
            float o = roadHalf + 1.5f;
            // Two diagonal corners; each pole carries a head facing N/S traffic and one facing E/W traffic.
            foreach (var corner in new[] { new Vector3(o, 0, o), new Vector3(-o, 0, -o) })
            {
                var c = Group("Pole", root.transform, corner).transform;
                Prim(PrimitiveType.Cylinder, "Post", c, new Vector3(0, 2.6f, 0), new Vector3(0.16f, 2.6f, 0.16f), pole, true);
                float sx = -Mathf.Sign(corner.x), sz = -Mathf.Sign(corner.z);
                // N/S head (faces along Z toward oncoming traffic)
                Head(c, new Vector3(0, 4.6f, 0), sz > 0 ? 180f : 0f, housing, red, yel, grn, nsR, nsY, nsG);
                Head(c, new Vector3(0, 4.6f, 0), sx > 0 ? 270f : 90f, housing, red, yel, grn, ewR, ewY, ewG);
            }
            ctrl.nsRed = nsR.ToArray(); ctrl.nsYellow = nsY.ToArray(); ctrl.nsGreen = nsG.ToArray();
            ctrl.ewRed = ewR.ToArray(); ctrl.ewYellow = ewY.ToArray(); ctrl.ewGreen = ewG.ToArray();
            return ctrl;
        }

        static void Head(Transform parent, Vector3 pos, float yaw, Material housing, Material r, Material y, Material g,
            List<Renderer> lr, List<Renderer> ly, List<Renderer> lg)
        {
            var h = Group("Head", parent, pos, yaw).transform;
            Box("Housing", h, new Vector3(0, 0, 0.25f), new Vector3(0.42f, 1.2f, 0.3f), housing, false);
            lr.Add(Prim(PrimitiveType.Sphere, "Red", h, new Vector3(0, 0.38f, 0.42f), Vector3.one * 0.28f, r).GetComponent<Renderer>());
            ly.Add(Prim(PrimitiveType.Sphere, "Yellow", h, new Vector3(0, 0f, 0.42f), Vector3.one * 0.28f, y).GetComponent<Renderer>());
            lg.Add(Prim(PrimitiveType.Sphere, "Green", h, new Vector3(0, -0.38f, 0.42f), Vector3.one * 0.28f, g).GetComponent<Renderer>());
        }

        // ---------------------------------------------------------------- vehicles
        public static VehicleDefinition VehicleDef(string file, string display, VehicleBodyStyle style, Color paint,
            float length, float width, float bodyH, float cabinH, float wheelR, float mass, float torque, float topKmh,
            float grip, float steer, bool awd, int price)
        {
            EnsureFolder(DataFolder + "/Vehicles");
            string path = $"{DataFolder}/Vehicles/{file}.asset";
            var d = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(path);
            if (!d) { d = ScriptableObject.CreateInstance<VehicleDefinition>(); AssetDatabase.CreateAsset(d, path); }
            d.displayName = display; d.bodyStyle = style; d.paint = paint; d.length = length; d.width = width;
            d.bodyHeight = bodyH; d.cabinHeight = cabinH; d.wheelRadius = wheelR; d.wheelbase = length * 0.6f;
            d.mass = mass; d.motorTorque = torque; d.topSpeedKmh = topKmh; d.sidewaysGrip = grip; d.maxSteerAngle = steer;
            d.allWheelDrive = awd; d.price = price; d.brakeTorque = mass * 2.6f; d.handbrakeTorque = mass * 4.5f;
            d.suspensionSpring = mass * 25f; d.suspensionDamper = mass * 3.2f;
            EditorUtility.SetDirty(d);
            return d;
        }

        public static VehicleController Vehicle(VehicleDefinition d, Transform parent, Vector3 pos, float rotY)
        {
            var root = Group("Vehicle_" + d.displayName.Replace(" ", ""), parent, pos, rotY);
            var t = root.transform;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = d.mass; rb.linearDamping = 0.02f; rb.angularDamping = 0.6f;

            string paintName = "Paint_" + d.name;
            var paint = Mat(paintName, d.paint, 0.82f, 0.45f);
            var glass = Mat("CarGlass", new Color(0.08f, 0.1f, 0.13f), 0.95f, 0.2f);
            var chrome = Mat("CarTrim", new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.3f);
            var tire = Mat("Tire", new Color(0.05f, 0.05f, 0.05f), 0.15f);
            var rim = Mat("Rim", new Color(0.75f, 0.75f, 0.78f), 0.85f, 1f);
            var head = Mat("CarHeadlight", new Color(0.9f, 0.9f, 0.85f), 0.9f, 0f, new Color(0.3f, 0.3f, 0.28f));
            var tail = Mat("CarTaillight", new Color(0.5f, 0.02f, 0.02f), 0.9f, 0f, new Color(0.2f, 0f, 0f));

            float L = d.length, W = d.width, clearance = d.wheelRadius * 0.85f;
            float bodyY = clearance + d.bodyHeight / 2;
            var body = Box("Body", t, new Vector3(0, bodyY, 0), new Vector3(W, d.bodyHeight, L), paint);
            // Cabin proportions by style.
            float cabinLen = L * 0.48f, cabinZ = -L * 0.05f;
            switch (d.bodyStyle)
            {
                case VehicleBodyStyle.Sports: cabinLen = L * 0.38f; cabinZ = -L * 0.06f; break;
                case VehicleBodyStyle.Muscle: cabinLen = L * 0.36f; cabinZ = -L * 0.08f; break;
                case VehicleBodyStyle.SUV: cabinLen = L * 0.66f; cabinZ = -L * 0.1f; break;
                case VehicleBodyStyle.Pickup: cabinLen = L * 0.3f; cabinZ = L * 0.1f; break;
            }
            float cabinY = clearance + d.bodyHeight + d.cabinHeight / 2;
            Box("Cabin", t, new Vector3(0, cabinY, cabinZ), new Vector3(W * 0.88f, d.cabinHeight, cabinLen), paint);
            Box("Windshield", t, new Vector3(0, cabinY, cabinZ + cabinLen / 2 + 0.02f), new Vector3(W * 0.8f, d.cabinHeight * 0.8f, 0.05f), glass, false);
            Box("RearWindow", t, new Vector3(0, cabinY, cabinZ - cabinLen / 2 - 0.02f), new Vector3(W * 0.8f, d.cabinHeight * 0.75f, 0.05f), glass, false);
            Box("SideWindowL", t, new Vector3(-W * 0.44f - 0.02f, cabinY + 0.03f, cabinZ), new Vector3(0.05f, d.cabinHeight * 0.65f, cabinLen * 0.85f), glass, false);
            Box("SideWindowR", t, new Vector3(W * 0.44f + 0.02f, cabinY + 0.03f, cabinZ), new Vector3(0.05f, d.cabinHeight * 0.65f, cabinLen * 0.85f), glass, false);
            Box("BumperF", t, new Vector3(0, clearance + 0.12f, L / 2 + 0.05f), new Vector3(W * 1.01f, 0.24f, 0.18f), chrome, false);
            Box("BumperR", t, new Vector3(0, clearance + 0.12f, -L / 2 - 0.05f), new Vector3(W * 1.01f, 0.24f, 0.18f), chrome, false);
            if (d.bodyStyle == VehicleBodyStyle.Pickup)
            {
                Box("BedFloor", t, new Vector3(0, clearance + d.bodyHeight + 0.02f, -L * 0.22f), new Vector3(W * 0.9f, 0.05f, L * 0.48f), chrome, false);
                Box("BedSideL", t, new Vector3(-W * 0.46f, clearance + d.bodyHeight + 0.22f, -L * 0.22f), new Vector3(0.08f, 0.4f, L * 0.48f), paint, false);
                Box("BedSideR", t, new Vector3(W * 0.46f, clearance + d.bodyHeight + 0.22f, -L * 0.22f), new Vector3(0.08f, 0.4f, L * 0.48f), paint, false);
            }
            if (d.bodyStyle == VehicleBodyStyle.Muscle)
                Box("HoodScoop", t, new Vector3(0, clearance + d.bodyHeight + 0.08f, L * 0.25f), new Vector3(0.6f, 0.16f, 0.9f), chrome, false);
            if (d.bodyStyle == VehicleBodyStyle.Sports)
                Box("Spoiler", t, new Vector3(0, clearance + d.bodyHeight + 0.25f, -L / 2 + 0.25f), new Vector3(W * 0.9f, 0.05f, 0.35f), chrome, false);
            if (d.bodyStyle == VehicleBodyStyle.Police)
            {
                float roof = clearance + d.bodyHeight + d.cabinHeight;
                Box("LightbarRed", t, new Vector3(-0.3f, roof + 0.08f, cabinZ), new Vector3(0.55f, 0.14f, 0.25f), Mat("PoliceRed", Color.red, 0.8f, 0, new Color(4, 0, 0)), false);
                Box("LightbarBlue", t, new Vector3(0.3f, roof + 0.08f, cabinZ), new Vector3(0.55f, 0.14f, 0.25f), Mat("PoliceBlue", Color.blue, 0.8f, 0, new Color(0, 0.4f, 5)), false);
                Box("DoorPanelL", t, new Vector3(-W / 2 - 0.01f, bodyY, 0), new Vector3(0.02f, d.bodyHeight * 0.7f, L * 0.35f), Mat("PoliceWhite", Color.white, 0.8f, 0.3f), false);
                Box("DoorPanelR", t, new Vector3(W / 2 + 0.01f, bodyY, 0), new Vector3(0.02f, d.bodyHeight * 0.7f, L * 0.35f), Mat("PoliceWhite", Color.white, 0.8f, 0.3f), false);
            }

            var hl = new List<Renderer>(); var bl = new List<Renderer>(); var lights = new List<Light>();
            foreach (float sx in new[] { -1f, 1f })
            {
                hl.Add(Box("Headlight", t, new Vector3(sx * W * 0.36f, bodyY + 0.1f, L / 2 + 0.01f), new Vector3(0.38f, 0.16f, 0.05f), head, false).GetComponent<Renderer>());
                bl.Add(Box("Taillight", t, new Vector3(sx * W * 0.38f, bodyY + 0.1f, -L / 2 - 0.01f), new Vector3(0.34f, 0.14f, 0.05f), tail, false).GetComponent<Renderer>());
                var lg = Group("HeadlightBeam", t, new Vector3(sx * W * 0.36f, bodyY + 0.1f, L / 2 + 0.1f));
                lg.transform.localRotation = Quaternion.Euler(6, 0, 0);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Spot; l.range = 40f; l.spotAngle = 60f; l.innerSpotAngle = 28f; l.intensity = 600f;
                l.color = new Color(1f, 0.95f, 0.85f); l.shadows = LightShadows.None; l.enabled = false;
                lights.Add(l);
            }

            // Wheels: colliders on root children, visuals separate (posed each frame).
            var wheels = new List<VehicleWheel>();
            float wx = W / 2 - 0.12f, wz = d.wheelbase / 2;
            float wy = d.wheelRadius + d.suspensionDistance * 0.5f;
            foreach (var (x, z, front) in new[] { (-wx, wz, true), (wx, wz, true), (-wx, -wz, false), (wx, -wz, false) })
            {
                var wcGo = Group(front ? "WheelCol_F" : "WheelCol_R", t, new Vector3(x, wy, z));
                var wc = wcGo.AddComponent<WheelCollider>();
                wc.radius = d.wheelRadius; wc.suspensionDistance = d.suspensionDistance;
                var vis = Group("Wheel", t, new Vector3(x, d.wheelRadius, z)).transform;
                Prim(PrimitiveType.Cylinder, "Tire", vis, Vector3.zero, new Vector3(d.wheelRadius * 2, 0.13f, d.wheelRadius * 2), tire, false, Quaternion.Euler(0, 0, 90));
                Prim(PrimitiveType.Cylinder, "Rim", vis, new Vector3(x < 0 ? -0.07f : 0.07f, 0, 0), new Vector3(d.wheelRadius * 1.3f, 0.02f, d.wheelRadius * 1.3f), rim, false, Quaternion.Euler(0, 0, 90));
                wheels.Add(new VehicleWheel { collider = wc, visual = vis, steer = front, drive = !front, rear = !front });
            }

            var seat = Group("DriverSeat", t, new Vector3(-W * 0.22f, clearance + 0.15f, cabinZ + 0.1f)).transform;
            var exitL = Group("DriverExit", t, new Vector3(-W / 2 - 0.9f, 0.05f, cabinZ + 0.2f)).transform;
            var exitR = Group("PassengerExit", t, new Vector3(W / 2 + 0.9f, 0.05f, cabinZ + 0.2f)).transform;

            var vc = root.AddComponent<VehicleController>();
            vc.definition = d; vc.wheels = wheels.ToArray(); vc.headlights = lights.ToArray();
            vc.headlightRenderers = hl.ToArray(); vc.brakeLightRenderers = bl.ToArray();
            vc.driverSeat = seat; vc.driverExit = exitL; vc.passengerExit = exitR;
            root.AddComponent<VehicleEntry>();
            root.AddComponent<VehicleAudio>();
            return vc;
        }
    }
}
