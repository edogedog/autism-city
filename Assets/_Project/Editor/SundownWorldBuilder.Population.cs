using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.NPC;
using SundownCounty.Player;
using SundownCounty.Traffic;
using SundownCounty.Vehicles;
using SundownCounty.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>Population half of the generator: layers, nav areas, traffic graph, civilians, prefabs, managers.</summary>
    public static partial class SundownWorldBuilder
    {
        static readonly Dictionary<Vector2Int, TrafficLightController> Signals = new Dictionary<Vector2Int, TrafficLightController>();
        static readonly List<Transform> BenchSeats = new List<Transform>();
        const string PrefabFolder = "Assets/_Project/Prefabs";

        static Vector2Int Key(float x, float z) => new Vector2Int(Mathf.RoundToInt(x), Mathf.RoundToInt(z));

        // ---------------------------------------------------------------- project settings
        static void SetupProjectLayersAndAreas()
        {
            var tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagAssets != null && tagAssets.Length > 0)
            {
                var so = new SerializedObject(tagAssets[0]);
                var layers = so.FindProperty("layers");
                if (layers != null)
                {
                    SetName(layers, GameLayers.Vehicle, "Vehicle");
                    SetName(layers, GameLayers.Pedestrian, "Pedestrian");
                    SetName(layers, GameLayers.MapOnly, "MapOnly");
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            var navAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (navAssets != null && navAssets.Length > 0)
            {
                var so = new SerializedObject(navAssets[0]);
                var areas = so.FindProperty("areas");
                if (areas != null && areas.arraySize > GameLayers.NavRoadArea)
                {
                    var a = areas.GetArrayElementAtIndex(GameLayers.NavRoadArea);
                    var n = a.FindPropertyRelative("name"); if (n != null) n.stringValue = "Road";
                    var c = a.FindPropertyRelative("cost"); if (c != null) c.floatValue = 1f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            Physics.IgnoreLayerCollision(GameLayers.Vehicle, GameLayers.Pedestrian, true);
        }

        static void SetName(SerializedProperty layers, int index, string name)
        {
            var p = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(p.stringValue) || p.stringValue == name) p.stringValue = name;
            else Debug.LogWarning($"[SundownBuilder] Layer {index} already named '{p.stringValue}', not renaming.");
        }

        /// <summary>Vehicle layer + carving NavMeshObstacle (pedestrians path around parked/stopped cars).</summary>
        static void ConfigureVehicleForWorld(GameObject v)
        {
            GameLayers.SetLayerRecursive(v, GameLayers.Vehicle);
            var vc = v.GetComponent<VehicleController>();
            var obs = v.GetComponent<NavMeshObstacle>();
            if (!obs) obs = v.AddComponent<NavMeshObstacle>(); // (no ?? : Unity fake-null)
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = new Vector3(0, 0.8f, 0);
            obs.size = vc && vc.definition ? new Vector3(vc.definition.width, 1.6f, vc.definition.length) : new Vector3(2, 1.6f, 4.6f);
            obs.carving = true; obs.carveOnlyStationary = true;
        }

        // ---------------------------------------------------------------- navigation areas
        /// <summary>Road surfaces get a high-cost NavMesh area, except crosswalk zones, so civilians cross at crosswalks.</summary>
        static void BuildNavModifiers()
        {
            var t = Group("NavAreas", world).transform;
            float gap = RoadHalf + 3.6f; // keep crosswalks + intersection walkable
            foreach (float x in RoadsX)
                foreach (var seg in Segments(-MaxZ, MaxZ, RoadsZ, gap))
                    RoadVolume(t, new Vector3(x, 0, (seg.x + seg.y) / 2), new Vector3(RoadHalf * 2, 3f, seg.y - seg.x));
            foreach (float z in RoadsZ)
                foreach (var seg in Segments(MinX, RoadsX[RoadsX.Length - 1], RoadsX, gap))
                    RoadVolume(t, new Vector3((seg.x + seg.y) / 2, 0, z), new Vector3(seg.y - seg.x, 3f, RoadHalf * 2));
            // Perimeter roads.
            var px = new List<float>(RoadsX); px.Insert(0, PerimX);
            foreach (float pz in new[] { -PerimZ, PerimZ })
                foreach (var seg in Segments(PerimX, RoadsX[RoadsX.Length - 1], px.ToArray(), gap))
                    RoadVolume(t, new Vector3((seg.x + seg.y) / 2, 0, pz), new Vector3(seg.y - seg.x, 3f, RoadHalf * 2));
            var pzs = new List<float>(RoadsZ); pzs.Insert(0, -PerimZ); pzs.Add(PerimZ);
            foreach (var seg in Segments(-PerimZ, PerimZ, pzs.ToArray(), gap))
                RoadVolume(t, new Vector3(PerimX, 0, (seg.x + seg.y) / 2), new Vector3(RoadHalf * 2, 3f, seg.y - seg.x));
        }

        static void RoadVolume(Transform parent, Vector3 center, Vector3 size)
        {
            var go = Group("RoadArea", parent, center);
            var v = go.AddComponent<NavMeshModifierVolume>();
            v.center = Vector3.zero; v.size = size; v.area = GameLayers.NavRoadArea;
        }

        // ---------------------------------------------------------------- population
        static void BuildPopulation()
        {
            // Traffic graph: junctions on every road crossing + dead ends at the map edge (cars U-turn there).
            var netGo = new GameObject("TrafficNetwork");
            var net = netGo.AddComponent<TrafficNetwork>();
            var index = new Dictionary<Vector2Int, int>();
            int J(float x, float z, bool dead)
            {
                var k = Key(x, z);
                if (index.TryGetValue(k, out int i)) return i;
                Signals.TryGetValue(k, out var sig);
                net.junctions.Add(new TrafficJunction { position = new Vector3(x, 0, z), signal = sig, deadEnd = dead });
                return index[k] = net.junctions.Count - 1;
            }
            void Link(int a, int b)
            {
                if (!net.junctions[a].links.Contains(b)) net.junctions[a].links.Add(b);
                if (!net.junctions[b].links.Contains(a)) net.junctions[b].links.Add(a);
            }
            const float edgeZ = 128f, edgeX = -130f;
            foreach (float x in RoadsX)
            {
                var zs = new List<float> { -edgeZ }; zs.AddRange(RoadsZ); zs.Add(edgeZ);
                for (int i = 0; i + 1 < zs.Count; i++)
                    Link(J(x, zs[i], false), J(x, zs[i + 1], false));
            }
            foreach (float z in RoadsZ)
            {
                var xs = new List<float> { edgeX }; xs.AddRange(RoadsX);
                for (int i = 0; i + 1 < xs.Count; i++)
                    Link(J(xs[i], z, false), J(xs[i + 1], z, false));
            }
            // Perimeter loop: north/south frontage roads and the west road join every street end.
            foreach (float pz in new[] { -edgeZ, edgeZ })
            {
                var xs = new List<float> { edgeX }; xs.AddRange(RoadsX);
                for (int i = 0; i + 1 < xs.Count; i++) Link(J(xs[i], pz, false), J(xs[i + 1], pz, false));
            }
            {
                var zs = new List<float> { -edgeZ }; zs.AddRange(RoadsZ); zs.Add(edgeZ);
                for (int i = 0; i + 1 < zs.Count; i++) Link(J(edgeX, zs[i], false), J(edgeX, zs[i + 1], false));
            }

            // Civilian network: sidewalk waypoints, hangouts outside businesses, bench seats.
            var pedNetGo = new GameObject("PedestrianNetwork");
            var pn = pedNetGo.AddComponent<PedestrianNetwork>();
            float side = RoadHalf + 1.5f;
            foreach (float x in RoadsX)
                for (float z = -124f; z <= 124f; z += 12f)
                {
                    if (NearRoad(z, RoadsZ, RoadHalf + 3.5f)) continue;
                    pn.walkPoints.Add(new Vector3(x - side, Curb, z));
                    if (!Mathf.Approximately(x, RoadsX[RoadsX.Length - 1])) pn.walkPoints.Add(new Vector3(x + side, Curb, z));
                    else pn.walkPoints.Add(new Vector3(CoastX + 4f, Curb, z)); // boardwalk
                }
            foreach (float z in RoadsZ)
                for (float x = MinX + 6f; x <= RoadsX[RoadsX.Length - 1] - 8f; x += 12f)
                {
                    if (NearRoad(x, RoadsX, RoadHalf + 3.5f)) continue;
                    pn.walkPoints.Add(new Vector3(x, Curb, z - side));
                    pn.walkPoints.Add(new Vector3(x, Curb, z + side));
                }
            for (float z = -110f; z <= 110f; z += 20f) pn.walkPoints.Add(new Vector3(CoastX + 18f, Curb, z)); // beach
            pn.hangoutPoints.AddRange(new[]
            {
                new Vector3(-4, Curb, 13.2f), new Vector3(8, Curb, 13.2f),      // Sunny Mart front
                new Vector3(-6, Curb, -10.4f), new Vector3(3, Curb, -10.4f),    // Sundown Arms front
                new Vector3(36, Curb, 32.5f),                                    // gas kiosk
                new Vector3(-66, Curb, 46), new Vector3(-52, Curb, 44),          // apartment courtyard
                new Vector3(CoastX + 15f, Curb, -45f),                           // Ferris wheel queue
                new Vector3(CoastX + 22f, Curb, 10f), new Vector3(CoastX + 20f, Curb, 62f), // beach
                new Vector3(-5, Curb, -80.4f),                                   // pet store front
            });
            pn.benchSeats.AddRange(BenchSeats);

            // Prefabs (reusable by future districts), then managers.
            var carPrefabs = BuildTrafficPrefabs();
            var pedPrefabs = BuildPedestrianPrefabs();
            var tm = new GameObject("TrafficManager").AddComponent<TrafficManager>();
            tm.carPrefabs = carPrefabs; tm.targetCount = 12;
            var pm = new GameObject("PedestrianManager").AddComponent<PedestrianManager>();
            pm.pedestrianPrefabs = pedPrefabs; pm.targetCount = 26;
            Debug.Log($"[SundownBuilder] Traffic junctions: {net.junctions.Count}, ped waypoints: {pn.walkPoints.Count}, benches: {pn.benchSeats.Count}, car prefabs: {carPrefabs.Length}, ped prefabs: {pedPrefabs.Length}");
        }

        static GameObject[] BuildTrafficPrefabs()
        {
            string dir = PrefabFolder + "/Vehicles";
            EnsureFolder(dir);
            var defs = new List<VehicleDefinition>
            {
                AssetDatabase.LoadAssetAtPath<VehicleDefinition>(DataFolder + "/Vehicles/Vehicle_MarlinSedan.asset"),
                VehicleDef("Vehicle_MarlinSedan_White", "Marlin Sedan", VehicleBodyStyle.Sedan, new Color(0.92f, 0.92f, 0.9f), 4.7f, 1.85f, 0.7f, 0.62f, 0.35f, 1450, 1700, 165, 1.8f, 34, false, 12000),
                VehicleDef("Vehicle_MarlinSedan_Teal", "Marlin Sedan", VehicleBodyStyle.Sedan, new Color(0.15f, 0.55f, 0.55f), 4.7f, 1.85f, 0.7f, 0.62f, 0.35f, 1450, 1700, 165, 1.8f, 34, false, 12000),
                AssetDatabase.LoadAssetAtPath<VehicleDefinition>(DataFolder + "/Vehicles/Vehicle_TidewaterSUV.asset"),
                AssetDatabase.LoadAssetAtPath<VehicleDefinition>(DataFolder + "/Vehicles/Vehicle_GatorPickup.asset"),
                AssetDatabase.LoadAssetAtPath<VehicleDefinition>(DataFolder + "/Vehicles/Vehicle_Thunderhorse.asset"),
            };
            var result = new List<GameObject>();
            foreach (var d in defs)
            {
                if (!d) continue;
                var vc = Vehicle(d, null, Vector3.zero, 0f);
                ConfigureVehicleForWorld(vc.gameObject);
                var drv = vc.gameObject.AddComponent<TrafficDriver>();
                drv.enabled = false;
                string path = $"{dir}/Traffic_{d.name.Replace("Vehicle_", "")}.prefab";
                result.Add(PrefabUtility.SaveAsPrefabAsset(vc.gameObject, path));
                Object.DestroyImmediate(vc.gameObject);
            }
            return result.ToArray();
        }

        static GameObject[] BuildPedestrianPrefabs()
        {
            string dir = PrefabFolder + "/Pedestrians";
            EnsureFolder(dir);
            // Skin tones: a diverse Florida town with a strong share of Black residents (dark tones first).
            Color[] skins = { new Color(0.24f, 0.15f, 0.1f), new Color(0.33f, 0.21f, 0.14f), new Color(0.42f, 0.27f, 0.18f), new Color(0.28f, 0.18f, 0.12f),
                              new Color(0.55f, 0.37f, 0.25f), new Color(0.68f, 0.5f, 0.35f), new Color(0.78f, 0.6f, 0.42f), new Color(0.92f, 0.76f, 0.64f),
                              new Color(0.38f, 0.24f, 0.16f), new Color(0.85f, 0.68f, 0.52f) };
            Color[] shirts = { new Color(0.95f, 0.35f, 0.55f), new Color(1f, 0.82f, 0.25f), new Color(0.2f, 0.7f, 0.7f), new Color(0.95f, 0.95f, 0.92f),
                               new Color(1f, 0.55f, 0.2f), new Color(0.55f, 0.85f, 0.3f), new Color(0.15f, 0.2f, 0.45f), new Color(0.55f, 0.35f, 0.75f) };
            Color[] pants = { new Color(0.8f, 0.72f, 0.55f), new Color(0.25f, 0.35f, 0.6f), new Color(0.12f, 0.12f, 0.14f), new Color(0.9f, 0.9f, 0.88f), new Color(0.35f, 0.45f, 0.3f) };
            Color[] hair = { new Color(0.08f, 0.06f, 0.05f), new Color(0.35f, 0.22f, 0.12f), new Color(0.85f, 0.7f, 0.4f), new Color(0.6f, 0.6f, 0.6f), new Color(0.6f, 0.25f, 0.1f) };
            var result = new List<GameObject>();
            for (int i = 0; i < 10; i++)
            {
                var root = new GameObject("Pedestrian_" + i);
                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.3f; agent.height = 1.8f; agent.speed = 1.4f; agent.angularSpeed = 540f; agent.acceleration = 10f;
                agent.stoppingDistance = 0.3f; agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                agent.autoBraking = true;
                var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 70f; rb.interpolation = RigidbodyInterpolation.Interpolate;
                var cap = root.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.height = 1.8f; cap.radius = 0.3f;

                var anim = Humanoid(root.transform,
                    Mat("PedSkin" + i % skins.Length, skins[i % skins.Length], 0.35f),
                    Mat("PedShirt" + i, shirts[i % shirts.Length], 0.25f),
                    Mat("PedPants" + i % pants.Length, pants[(i * 3) % pants.Length], 0.2f),
                    Mat("PedHair" + i % hair.Length, hair[(i * 2) % hair.Length], 0.3f),
                    Mat("PedShoes", new Color(0.2f, 0.18f, 0.16f), 0.3f), i % 3 == 0);

                var trig = new GameObject("HitTrigger"); trig.transform.SetParent(root.transform, false);
                var tc = trig.AddComponent<CapsuleCollider>(); tc.isTrigger = true; tc.center = new Vector3(0, 0.9f, 0); tc.height = 1.9f; tc.radius = 0.55f;
                trig.AddComponent<PedestrianHitTrigger>();

                var speech = new GameObject("Speech"); speech.transform.SetParent(root.transform, false);
                var bubble = speech.AddComponent<SpeechBubble>();
                var tm = Label3D("", speech.transform, new Vector3(0, 2.35f, 0), 0f, 0.22f, Color.white);
                tm.gameObject.name = "SpeechText";
                bubble.text = tm;

                var ai = root.AddComponent<PedestrianAI>();
                ai.anim = anim; ai.bubble = bubble;
                // Hidden pistol in the right hand (armed civilians pull it 50/50 when provoked) + muzzle flash.
                var gun = Group("Pistol", anim.rightArm, new Vector3(0, -0.66f, 0.04f));
                var gunMat = Mat("PistolBlack", new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.7f);
                Box("Slide", gun.transform, new Vector3(0, -0.06f, 0), new Vector3(0.04f, 0.2f, 0.06f), gunMat, false);
                Box("Grip", gun.transform, new Vector3(0, 0.02f, -0.05f), new Vector3(0.035f, 0.06f, 0.1f), gunMat, false);
                var flash = Group("MuzzleFlash", gun.transform, new Vector3(0, -0.2f, 0));
                Prim(PrimitiveType.Sphere, "Flash", flash.transform, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), Mat("MuzzleFlash", new Color(1f, 0.85f, 0.4f), 0.5f, 0, new Color(8f, 5f, 1.5f)));
                var fl = flash.AddComponent<Light>(); fl.type = LightType.Point; fl.range = 5f; fl.intensity = 6f; fl.color = new Color(1f, 0.8f, 0.4f); fl.shadows = LightShadows.None;
                flash.SetActive(false); gun.SetActive(false);
                ai.pistol = gun; ai.muzzleFlash = flash;

                GameLayers.SetLayerRecursive(root, GameLayers.Pedestrian);
                trig.layer = 0; // Default: must overlap vehicles, which ignore the Pedestrian layer
                result.Add(PrefabUtility.SaveAsPrefabAsset(root, $"{dir}/Pedestrian_{i}.prefab"));
                Object.DestroyImmediate(root);
            }
            return result.ToArray();
        }

        /// <summary>Primitive placeholder humanoid with pivoted limbs driven by ProceduralHumanoidAnimator.</summary>
        static ProceduralHumanoidAnimator Humanoid(Transform root, Material skin, Material shirt, Material pants, Material hairM, Material shoes, bool shorts)
        {
            var body = Group("Body", root).transform;
            Box("Torso", body, new Vector3(0, 1.22f, 0), new Vector3(0.48f, 0.6f, 0.27f), shirt, false);
            Box("Hips", body, new Vector3(0, 0.88f, 0), new Vector3(0.42f, 0.16f, 0.25f), pants, false);
            var head = Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0, 1.69f, 0), new Vector3(0.25f, 0.29f, 0.27f), skin);
            Prim(PrimitiveType.Sphere, "Hair", head.transform, new Vector3(0, 0.25f, -0.08f), new Vector3(1.05f, 0.6f, 1.0f), hairM);
            Box("Neck", body, new Vector3(0, 1.54f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin, false);
            Transform Limb(string n, Vector3 pivot, Vector3 size, Material upper, Material lower, Material end, bool foot)
            {
                var piv = Group(n, body, pivot).transform;
                Box(n + "Upper", piv, new Vector3(0, -size.y * 0.25f, 0), new Vector3(size.x, size.y * 0.5f, size.z), upper, false);
                Box(n + "Lower", piv, new Vector3(0, -size.y * 0.75f, 0), new Vector3(size.x * 0.92f, size.y * 0.5f, size.z * 0.92f), lower, false);
                Box(n + "End", piv, new Vector3(0, -size.y - 0.04f, foot ? 0.05f : 0), foot ? new Vector3(0.15f, 0.09f, 0.27f) : new Vector3(0.1f, 0.1f, 0.1f), end, false);
                return piv;
            }
            var anim = root.gameObject.AddComponent<ProceduralHumanoidAnimator>();
            anim.body = body;
            anim.leftArm = Limb("LeftArm", new Vector3(-0.31f, 1.49f, 0), new Vector3(0.12f, 0.58f, 0.13f), shirt, skin, skin, false);
            anim.rightArm = Limb("RightArm", new Vector3(0.31f, 1.49f, 0), new Vector3(0.12f, 0.58f, 0.13f), shirt, skin, skin, false);
            anim.leftLeg = Limb("LeftLeg", new Vector3(-0.11f, 0.85f, 0), new Vector3(0.16f, 0.77f, 0.18f), pants, shorts ? skin : pants, shoes, true);
            anim.rightLeg = Limb("RightLeg", new Vector3(0.11f, 0.85f, 0), new Vector3(0.16f, 0.77f, 0.18f), pants, shorts ? skin : pants, shoes, true);
            return anim;
        }
    }
}
