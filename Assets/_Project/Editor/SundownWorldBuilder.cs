using System;
using System.Collections.Generic;
using SundownCounty.CameraSystem;
using SundownCounty.Player;
using SundownCounty.UI;
using SundownCounty.Vehicles;
using SundownCounty.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>
    /// Generates the Sundown County neighbourhood scene from scratch (menu: Sundown County ▸ Build Neighborhood Scene).
    /// Layout is described by a small set of road coordinates and block rectangles so it can be
    /// extended (new blocks / districts) without rewriting the generator.
    /// Batch: Unity.exe -batchmode -quit -projectPath ... -executeMethod SundownCounty.EditorTools.SundownWorldBuilder.BuildFromCommandLine
    /// </summary>
    public static partial class SundownWorldBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/SundownCounty.unity";

        // ---- Layout (meters). Neighbourhood spans roughly x -138..66 (+beach to ~130), z -135..135.
        static readonly float[] RoadsX = { -100f, -20f, 60f };   // north-south roads (x=60 is Ocean Drive, the coastal boulevard)
        static readonly float[] RoadsZ = { -90f, 0f, 90f };      // east-west roads
        const float RoadHalf = 6f, Sidewalk = 3f, Curb = 0.15f;
        const float MinX = -138f, MaxZ = 135f;
        // Perimeter loop roads: centre lines at z = ±PerimZ and x = PerimX; blocks stop at their inner edge.
        const float PerimZ = 128f, PerimX = -130f;
        const float BlockMinX = PerimX + RoadHalf, BlockMaxZ = PerimZ - RoadHalf;
        const float CoastX = 66f; // east edge of Ocean Drive's sidewalk

        static Transform world;

        [MenuItem("Sundown County/Build Neighborhood Scene", priority = 0)]
        public static void BuildMenu()
        {
            if (!EditorUtility.DisplayDialog("Build Sundown County",
                    "This regenerates " + ScenePath + " from scratch (other scenes and assets are untouched). Continue?", "Build", "Cancel"))
                return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void BuildFromCommandLine()
        {
            try { Build(); Debug.Log("[SundownBuilder] BUILD OK"); }
            catch (Exception e) { Debug.LogError("[SundownBuilder] BUILD FAILED: " + e); EditorApplication.Exit(1); }
        }

        public static void Build()
        {
            BuildKit.Reset();
            EnsureFolder("Assets/_Project/Scenes");
            EnsureFolder(MatFolder);
SetupProjectLayersAndAreas();
            Signals.Clear(); BenchSeats.Clear();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject("World").transform;

            var lighting = BuildLighting(out var dayNight);
            BuildGroundAndRoads();
            BuildBlocks();
            BuildDonCuloFlat();
            BuildSunnyMartInterior();
            BuildBeach();
            BuildBoundariesAndSkyline();
            BuildStreetFurniture();
            BuildNavModifiers();
            var vehicles = BuildVehicles();
            var player = BuildPlayer(out var spawn);
            var cam = BuildCamera(player);
            BuildHUD(player);
            BuildNavMesh();
            BuildPopulation();
            BuildDonCuloCutscene();
            BuildMissionOne();
            BuildWeapons();
            BuildPolice();
            BuildSaveMenusAndMap();

            dayNight.nightEmissiveMaterials = new[] { Mat("WindowLit", new Color(0.12f, 0.14f, 0.18f), 0.95f, 0.1f, new Color(1.1f, 0.8f, 0.45f)),
                Mat("NeonPink", new Color(1f, 0.2f, 0.6f), 0.8f, 0, new Color(6f, 0.6f, 3f)),
                Mat("NeonCyan", new Color(0.2f, 0.9f, 1f), 0.8f, 0, new Color(0.4f, 4f, 6f)),
                Mat("NeonYellow", new Color(1f, 0.85f, 0.2f), 0.8f, 0, new Color(6f, 4.5f, 0.6f)),
                Mat("SkylineLit", new Color(0.1f, 0.12f, 0.16f), 0.6f, 0f, new Color(0.45f, 0.38f, 0.28f)) };

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"[SundownBuilder] Scene saved: {ScenePath}. Vehicles: {vehicles.Count}. Renderers: {UnityEngine.Object.FindObjectsByType<Renderer>().Length}");
        }

        // ================================================================ lighting & post
        static GameObject BuildLighting(out DayNightCycle cycle)
        {
            var root = new GameObject("Lighting");
            var sunGo = new GameObject("Sun"); sunGo.transform.SetParent(root.transform);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
            var moonGo = new GameObject("Moon"); moonGo.transform.SetParent(root.transform);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional; moon.shadows = LightShadows.None; moon.color = new Color(0.55f, 0.65f, 1f);

            var sky = AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/Skybox.mat");
            if (!sky) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, MatFolder + "/Skybox.mat"); }
            sky.SetFloat("_SunSize", 0.05f); sky.SetFloat("_AtmosphereThickness", 1.35f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.55f, 0.65f)); sky.SetColor("_GroundColor", new Color(0.45f, 0.42f, 0.4f)); sky.SetFloat("_Exposure", 1.1f);
            RenderSettings.skybox = sky;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.0022f;

            cycle = root.AddComponent<DayNightCycle>();
            cycle.sun = sun; cycle.moon = moon; cycle.timeOfDay = 18.4f; // start at golden hour

            // Post-processing volume: ACES, bloom (neon), colour grading, vignette. SSAO lives on the PC renderer.
            string profPath = "Assets/_Project/Data/SundownPostFX.asset";
            EnsureFolder("Assets/_Project/Data");
            AssetDatabase.DeleteAsset(profPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profPath);
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(0.8f); bloom.threshold.Override(1.35f); bloom.scatter.Override(0.6f);
            bloom.clamp.Override(12f); bloom.highQualityFiltering.Override(true); // clamp + HQ filter stop thin emissive strips sparkling as the camera turns
            var ca = profile.Add<ColorAdjustments>(true); ca.postExposure.Override(0.15f); ca.contrast.Override(10f); ca.saturation.Override(8f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(4f); wb.tint.Override(2f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.22f); vig.smoothness.Override(0.45f);
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.95f, 0.95f, 1.08f, 0f)); smh.highlights.Override(new Vector4(1.05f, 1f, 0.94f, 0f));
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var volGo = new GameObject("PostProcessVolume"); volGo.transform.SetParent(root.transform);
            var vol = volGo.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile;
            return root;
        }

        // ================================================================ ground & roads
        static void BuildGroundAndRoads()
        {
            var g = Group("Ground", world).transform;
            var asphalt = Mat("Asphalt", new Color(0.16f, 0.16f, 0.17f), 0.35f);
            var dirt = Mat("Ground", new Color(0.36f, 0.4f, 0.26f), 0.1f);
            var white = Mat("RoadWhite", new Color(0.9f, 0.9f, 0.88f), 0.4f);
            var yellow = Mat("RoadYellow", new Color(0.95f, 0.75f, 0.15f), 0.4f);

            Box("BaseGround", g, new Vector3(-717, -0.6f, 0), new Vector3(1566, 1.2f, 3000), dirt);

            float zMin = -MaxZ, zMax = MaxZ;
            foreach (float x in RoadsX)
            {
                float len = zMax - zMin;
                Box("Road_NS_" + x, g, new Vector3(x, -0.05f, 0), new Vector3(RoadHalf * 2, 0.1f, len), asphalt);
                // Double yellow centre line, dashed white lane dividers, broken at intersections.
                for (float z = zMin; z < zMax; z += 6f)
                {
                    if (NearRoad(z, RoadsZ, RoadHalf + 3)) continue;
                    Box("LaneDash", g, new Vector3(x - 3f, 0.006f, z + 1.5f), new Vector3(0.15f, 0.01f, 3f), white, false);
                    Box("LaneDash", g, new Vector3(x + 3f, 0.006f, z + 1.5f), new Vector3(0.15f, 0.01f, 3f), white, false);
                }
                foreach (var seg in Segments(zMin, zMax, RoadsZ, RoadHalf))
                {
                    Box("CenterL", g, new Vector3(x - 0.12f, 0.006f, (seg.x + seg.y) / 2), new Vector3(0.12f, 0.01f, seg.y - seg.x), yellow, false);
                    Box("CenterR", g, new Vector3(x + 0.12f, 0.006f, (seg.x + seg.y) / 2), new Vector3(0.12f, 0.01f, seg.y - seg.x), yellow, false);
                }
            }
            foreach (float z in RoadsZ)
            {
                float x0 = MinX, x1 = RoadsX[RoadsX.Length - 1];
                Box("Road_EW_" + z, g, new Vector3((x0 + x1) / 2, -0.049f, z), new Vector3(x1 - x0, 0.1f, RoadHalf * 2), asphalt);
                for (float x = x0; x < x1; x += 6f)
                {
                    if (NearRoad(x, RoadsX, RoadHalf + 3)) continue;
                    Box("LaneDash", g, new Vector3(x + 1.5f, 0.007f, z - 3f), new Vector3(3f, 0.01f, 0.15f), white, false);
                    Box("LaneDash", g, new Vector3(x + 1.5f, 0.007f, z + 3f), new Vector3(3f, 0.01f, 0.15f), white, false);
                }
                foreach (var seg in Segments(x0, x1, RoadsX, RoadHalf))
                {
                    Box("CenterL", g, new Vector3((seg.x + seg.y) / 2, 0.007f, z - 0.12f), new Vector3(seg.y - seg.x, 0.01f, 0.12f), yellow, false);
                    Box("CenterR", g, new Vector3((seg.x + seg.y) / 2, 0.007f, z + 0.12f), new Vector3(seg.y - seg.x, 0.01f, 0.12f), yellow, false);
                }
            }
            // Zebra crossings on every intersection approach + stop lines.
            foreach (float x in RoadsX)
                foreach (float z in RoadsZ)
                {
                    bool coast = Mathf.Approximately(x, RoadsX[RoadsX.Length - 1]);
                    Crosswalk(g, new Vector3(x, 0, z + RoadHalf + 1.8f), false, white);
                    Crosswalk(g, new Vector3(x, 0, z - RoadHalf - 1.8f), false, white);
                    Crosswalk(g, new Vector3(x - RoadHalf - 1.8f, 0, z), true, white);
                    if (!coast) Crosswalk(g, new Vector3(x + RoadHalf + 1.8f, 0, z), true, white);
                }
            // Perimeter frontage roads (along the freeway walls and the west sound wall): every street end joins a
            // loop, so traffic never has to U-turn in a cul-de-sac.
            float px1 = RoadsX[RoadsX.Length - 1] + RoadHalf;
            foreach (float pz in new[] { -PerimZ, PerimZ })
            {
                Box("Road_Perimeter_" + pz, g, new Vector3((PerimX - RoadHalf + px1) / 2, -0.048f, pz), new Vector3(px1 - (PerimX - RoadHalf), 0.1f, RoadHalf * 2), asphalt);
                foreach (var seg in Segments(PerimX + RoadHalf, RoadsX[RoadsX.Length - 1] - RoadHalf, RoadsX, RoadHalf))
                {
                    Box("CenterL", g, new Vector3((seg.x + seg.y) / 2, 0.007f, pz - 0.12f), new Vector3(seg.y - seg.x, 0.01f, 0.12f), yellow, false);
                    Box("CenterR", g, new Vector3((seg.x + seg.y) / 2, 0.007f, pz + 0.12f), new Vector3(seg.y - seg.x, 0.01f, 0.12f), yellow, false);
                }
            }
            Box("Road_PerimeterWest", g, new Vector3(PerimX, -0.047f, 0), new Vector3(RoadHalf * 2, 0.1f, PerimZ * 2 + RoadHalf * 2), asphalt);
            foreach (var seg in Segments(-PerimZ + RoadHalf, PerimZ - RoadHalf, RoadsZ, RoadHalf))
            {
                Box("CenterL", g, new Vector3(PerimX - 0.12f, 0.006f, (seg.x + seg.y) / 2), new Vector3(0.12f, 0.01f, seg.y - seg.x), yellow, false);
                Box("CenterR", g, new Vector3(PerimX + 0.12f, 0.006f, (seg.x + seg.y) / 2), new Vector3(0.12f, 0.01f, seg.y - seg.x), yellow, false);
            }
            MarkStatic(g.gameObject);
        }

        static void Crosswalk(Transform g, Vector3 c, bool alongZ, Material m)
        {
            for (int i = -5; i <= 5; i++)
            {
                Vector3 p = c + (alongZ ? new Vector3(0, 0.008f, i * 1.05f) : new Vector3(i * 1.05f, 0.008f, 0));
                Box("Zebra", g, p, alongZ ? new Vector3(3f, 0.01f, 0.5f) : new Vector3(0.5f, 0.01f, 3f), m, false);
            }
        }

        static bool NearRoad(float v, float[] roads, float half)
        {
            foreach (var r in roads) if (Mathf.Abs(v - r) < half) return true;
            return false;
        }

        static IEnumerable<Vector2> Segments(float a, float b, float[] cuts, float half)
        {
            float s = a;
            var sorted = new List<float>(cuts); sorted.Sort();
            foreach (var c in sorted)
            {
                if (c - half <= s || c - half >= b) { s = Mathf.Max(s, c + half); continue; }
                yield return new Vector2(s, c - half);
                s = c + half;
            }
            if (s < b) yield return new Vector2(s, b);
        }

        // ================================================================ blocks
        struct Block { public string name; public Rect r; }

        static List<Block> AllBlocks()
        {
            var xs = new List<float> { BlockMinX };
            foreach (var x in RoadsX) { xs.Add(x - RoadHalf); xs.Add(x + RoadHalf); }
            var zs = new List<float> { -BlockMaxZ };
            foreach (var z in RoadsZ) { zs.Add(z - RoadHalf); zs.Add(z + RoadHalf); }
            zs.Add(BlockMaxZ);
            var list = new List<Block>();
            // xs: MinX, -106,-94, -26,-14, 54,66  -> cells between consecutive pairs (skip road interiors)
            for (int i = 0; i + 1 < xs.Count - 1; i += 2)
                for (int j = 0; j + 1 < zs.Count; j += 2)
                {
                    var r = Rect.MinMaxRect(xs[i], zs[j], xs[i + 1], zs[j + 1]);
                    list.Add(new Block { name = $"Block_{i / 2}_{j / 2}", r = r });
                }
            return list;
        }

        static void BuildBlocks()
        {
            var root = Group("Blocks", world).transform;
            var sidewalk = Mat("Sidewalk", new Color(0.66f, 0.64f, 0.6f), 0.25f);
            var lawn = Mat("Lawn", new Color(0.27f, 0.5f, 0.2f), 0.15f);
            var paving = Mat("Paving", new Color(0.78f, 0.72f, 0.62f), 0.2f);
            var asphalt = Mat("ParkingAsphalt", new Color(0.2f, 0.2f, 0.21f), 0.3f);

            foreach (var b in AllBlocks())
            {
                var bt = Group(b.name, root).transform;
                Vector2 c = b.r.center; Vector2 s = b.r.size;
                Box("SidewalkPlinth", bt, new Vector3(c.x, Curb / 2, c.y), new Vector3(s.x, Curb, s.y), sidewalk);
                Box("Curb", bt, new Vector3(c.x, Curb / 2 - 0.01f, c.y), new Vector3(s.x + 0.1f, Curb - 0.02f, s.y + 0.1f), Mat("CurbPaint", new Color(0.82f, 0.82f, 0.8f), 0.3f), false);
                bool isMain = c.x > -100 && c.x < 54 && Mathf.Abs(c.y) < 90;
                Box("Lot", bt, new Vector3(c.x, Curb + 0.005f, c.y), new Vector3(s.x - Sidewalk * 2, 0.01f, s.y - Sidewalk * 2), isMain ? paving : lawn, false);
            }
            MarkStatic(root.gameObject);

            BuildYellowApartments(root);
            BuildConvenienceAndGas(root);
            BuildResidentialAndSafehouse(root);
            BuildGunStoreBlock(root);
            BuildOuterResidential(root, asphalt);
        }

        static BuildingStyle Style(Color wall, Color trim, float floorH = 3.2f, bool balconies = false)
        {
            return new BuildingStyle
            {
                wall = Mat("Wall_" + ColorUtility.ToHtmlStringRGB(wall), wall, 0.15f),
                trim = Mat("Trim_" + ColorUtility.ToHtmlStringRGB(trim), trim, 0.3f),
                window = Mat("WindowLit", new Color(0.12f, 0.14f, 0.18f), 0.95f, 0.1f, new Color(1.1f, 0.8f, 0.45f)),
                roof = Mat("Roof", new Color(0.55f, 0.52f, 0.5f), 0.1f),
                floorHeight = floorH, balconies = balconies
            };
        }

        // Block A (NW): the yellow apartment complex with Don Culo's door #28.
        static void BuildYellowApartments(Transform root)
        {
            var t = Group("YellowApartmentComplex", root).transform;
            var yellowS = Style(new Color(0.98f, 0.82f, 0.3f), new Color(0.96f, 0.95f, 0.9f));
            // L-shaped motel-style complex: north wing (doors face south onto the courtyard) + west wing.
            var north = Building("NorthWing", t, new Vector3(-60, Curb, 72), 180f, new Vector3(56, 9.6f, 12), yellowS);
            var west = Building("WestWing", t, new Vector3(-84, Curb, 38), 90f, new Vector3(44, 9.6f, 12), yellowS);
            Mat("ApartmentDoor", new Color(0.1f, 0.45f, 0.5f), 0.4f);
            var walkway = Mat("Walkway", new Color(0.85f, 0.83f, 0.78f), 0.25f);
            var railM = Mat("Railing", new Color(0.95f, 0.95f, 0.95f), 0.5f, 0.3f);
            // Exterior walkways on 2nd/3rd floor (Florida motel style).
            for (int f = 1; f <= 2; f++)
            {
                float y = Curb + f * 3.2f;
                Box("Walkway" + f, north.transform, new Vector3(0, f * 3.2f - 0.1f, 7.2f), new Vector3(56, 0.25f, 2.4f), walkway, false);
                Box("Railing" + f, north.transform, new Vector3(0, f * 3.2f + 0.5f, 8.35f), new Vector3(56, 1f, 0.08f), railM, false);
                Box("WalkwayW" + f, west.transform, new Vector3(0, f * 3.2f - 0.1f, 7.2f), new Vector3(44, 0.25f, 2.4f), walkway, false);
                Box("RailingW" + f, west.transform, new Vector3(0, f * 3.2f + 0.5f, 8.35f), new Vector3(44, 1f, 0.08f), railM, false);
            }
            // Ground-floor doors 20–29 along the north wing (south-facing). Door 28 is Don Culo's.
            var doorM = Mat("ApartmentDoor", new Color(0.1f, 0.45f, 0.5f), 0.4f);
            for (int i = 0; i < 10; i++)
            {
                int num = 20 + i;
                float x = -60 + 25f - i * 5.5f;
                Vector3 doorPos = new Vector3(x, Curb + 1.1f, 72 - 6.1f);
                var door = Box("Door_" + num, t, doorPos, new Vector3(1.1f, 2.2f, 0.1f), doorM, true);
                Label3D(num.ToString(), t, doorPos + new Vector3(0, 1.45f, -0.08f), 0f, 0.35f, Color.black);
                Box("DoorLamp", t, doorPos + new Vector3(0.9f, 1.0f, -0.1f), new Vector3(0.2f, 0.3f, 0.12f),
                    Mat("PorchLight", new Color(1, 0.9f, 0.6f), 0.8f, 0, new Color(3f, 2.2f, 1.1f)), false);
                if (num == 28)
                {
                    door.name = "Door_28_DonCulo";
                    var bell = Box("Doorbell_28", t, doorPos + new Vector3(-0.8f, 0.1f, -0.1f), new Vector3(0.12f, 0.18f, 0.08f),
                        Mat("Doorbell", new Color(0.9f, 0.75f, 0.2f), 0.8f, 0.8f), true);
                    var si = bell.AddComponent<SimpleInteractable>();
                    si.interactionId = "doorbell_28"; si.prompt = "Press E to ring the doorbell (Apt 28)";
                    // Welcome mat so the door reads as "the one".
                    Box("WelcomeMat", t, new Vector3(x, Curb + 0.02f, 72 - 7f), new Vector3(1.4f, 0.03f, 0.9f), Mat("Mat", new Color(0.6f, 0.15f, 0.1f), 0.1f), false);
                    var loc = Group("MissionPoint_DonCulo", t, new Vector3(x, Curb, 72 - 8f), 0f); loc.AddComponent<WorldLocation>().locationId = "doncul_door";
                }
            }
            // Big sign on the roof.
            var neon = Mat("NeonPink", new Color(1f, 0.2f, 0.6f), 0.8f, 0, new Color(6f, 0.6f, 3f));
            Label3D("SUNSET PALMS", t, new Vector3(-60, Curb + 11.4f, 65.6f), 0f, 1.6f, new Color(1f, 0.4f, 0.7f), TextAnchor.MiddleCenter, 2f);
            NeonFrame(t, new Vector3(-60, Curb + 11.4f, 65.8f), 16f, 2.6f, 0f, neon);
            // Courtyard: palms, bushes, benches; parking along the south edge.
            for (int i = 0; i < 6; i++) Palm(t, new Vector3(-72 + i * 7f, Curb, 52));
            for (int i = 0; i < 10; i++) Bush(t, new Vector3(R(-76, -40), Curb, R(42, 60)));
            ParkingLot(t, new Vector3(-55, Curb, 22), 30, 18, 6);
        }

        static void ParkingLot(Transform parent, Vector3 center, float w, float d, int spaces)
        {
            var lot = Group("ParkingLot", parent, center).transform;
            Box("Asphalt", lot, new Vector3(0, 0.01f, 0), new Vector3(w, 0.02f, d), Mat("ParkingAsphalt", new Color(0.2f, 0.2f, 0.21f), 0.3f), false);
            var white = Mat("RoadWhite", new Color(0.9f, 0.9f, 0.88f), 0.4f);
            float spacing = w / spaces;
            for (int i = 0; i <= spaces; i++)
            {
                Box("Line", lot, new Vector3(-w / 2 + i * spacing, 0.025f, d / 4), new Vector3(0.12f, 0.01f, d / 2 - 1f), white, false);
                Box("Line", lot, new Vector3(-w / 2 + i * spacing, 0.025f, -d / 4), new Vector3(0.12f, 0.01f, d / 2 - 1f), white, false);
            }
            MarkStatic(lot.gameObject);
        }

        // Block B (NE): Sunny Mart convenience store + gas station + pink mid-rise.
        static void BuildConvenienceAndGas(Transform root)
        {
            var t = Group("ConvenienceAndGas", root).transform;
            var martS = Style(new Color(0.95f, 0.95f, 0.92f), new Color(0.15f, 0.55f, 0.35f), 4.8f);
            martS.awning = true; martS.awningMat = Mat("AwningGreen", new Color(0.15f, 0.6f, 0.35f), 0.3f);
            Building("SunnyMart", t, new Vector3(2, Curb, 22), 180f, new Vector3(22, 4.8f, 14), martS);
            Label3D("SUNNY MART", t, new Vector3(2, Curb + 5.6f, 14.6f), 0f, 1.3f, new Color(1f, 0.9f, 0.3f), TextAnchor.MiddleCenter, 2f);
            NeonFrame(t, new Vector3(2, Curb + 5.6f, 14.7f), 12f, 1.8f, 0f, Mat("NeonYellow", new Color(1f, 0.85f, 0.2f), 0.8f, 0, new Color(6f, 4.5f, 0.6f)));
            Label3D("24/7", t, new Vector3(-6, Curb + 2.2f, 14.8f), 0f, 0.6f, new Color(1f, 0.3f, 0.3f));
            var loc = Group("Store_SunnyMart", t, new Vector3(2, Curb, 12.5f)); loc.AddComponent<WorldLocation>().locationId = "store_sunnymart";

            // Gas station by Ocean Drive.
            var g = Group("GasStation", t, new Vector3(36, Curb, 24)).transform;
            var canopy = Mat("CanopyWhite", new Color(0.95f, 0.95f, 0.95f), 0.4f);
            var red = Mat("GasRed", new Color(0.85f, 0.12f, 0.1f), 0.5f);
            Box("Canopy", g, new Vector3(0, 5.2f, 0), new Vector3(18, 0.6f, 12), canopy);
            Box("CanopyStripe", g, new Vector3(0, 5.2f, 0), new Vector3(18.05f, 0.25f, 12.05f), red, false);
            Box("CanopyLights", g, new Vector3(0, 4.88f, 0), new Vector3(16, 0.04f, 10), Mat("CanopyGlow", Color.white, 0.5f, 0, new Color(2.5f, 2.5f, 2.4f)), false);
            foreach (float x in new[] { -6f, 6f }) foreach (float z in new[] { -4.5f, 4.5f })
                    Prim(PrimitiveType.Cylinder, "Column", g, new Vector3(x, 2.6f, z), new Vector3(0.4f, 2.6f, 0.4f), canopy, true);
            foreach (float x in new[] { -3f, 3f })
            {
                Box("PumpIsland", g, new Vector3(x, 0.1f, 0), new Vector3(1.4f, 0.2f, 7), Mat("Sidewalk", new Color(0.66f, 0.64f, 0.6f), 0.25f));
                Box("Pump", g, new Vector3(x, 1f, -1.8f), new Vector3(0.8f, 1.8f, 0.6f), red);
                Box("Pump", g, new Vector3(x, 1f, 1.8f), new Vector3(0.8f, 1.8f, 0.6f), red);
            }
            var kiosk = Building("GasKiosk", g, new Vector3(0, 0, 13), 180f, new Vector3(10, 4f, 6), Style(new Color(0.95f, 0.95f, 0.92f), new Color(0.85f, 0.12f, 0.1f), 4f));
            Label3D("GULF BREEZE GAS", g, new Vector3(0, 5.9f, -6.15f), 0f, 0.9f, Color.white);
            // Tall price sign by the road.
            Prim(PrimitiveType.Cylinder, "SignPole", g, new Vector3(12, 4f, -14), new Vector3(0.3f, 4f, 0.3f), canopy, true);
            Box("PriceSign", g, new Vector3(12, 8.5f, -14), new Vector3(3.6f, 2.2f, 0.3f), red, false);
            Label3D("$3.49", g, new Vector3(12, 8.5f, -14.2f), 0f, 0.9f, new Color(1f, 0.95f, 0.4f));

            Building("PinkMidrise", t, new Vector3(18, Curb, 70), 180f, new Vector3(44, 16f, 16), Style(new Color(0.96f, 0.6f, 0.68f), Color.white, 3.2f, true));
            for (int i = 0; i < 5; i++) Palm(t, new Vector3(-8 + i * 12, Curb, 52));
            MarkStatic(g.gameObject);
        }

        // Block C (SW): residential houses, an alley, and the player's safehouse.
        static void BuildResidentialAndSafehouse(Transform root)
        {
            var t = Group("ResidentialSW", root).transform;
            Color[] pastel = { new Color(0.6f, 0.85f, 0.85f), new Color(0.98f, 0.8f, 0.65f), new Color(0.75f, 0.9f, 0.7f),
                               new Color(0.95f, 0.7f, 0.75f), new Color(0.85f, 0.8f, 0.95f), new Color(1f, 0.95f, 0.75f) };
            // Two rows of houses with an alley between (z ≈ -45).
            for (int i = 0; i < 5; i++)
            {
                float x = -86 + i * 13f;
                House(t, new Vector3(x, Curb, -22), 0f, Pick(pastel), i);  // faces north toward road z=0
                if (i == 2) continue; // safehouse slot
                House(t, new Vector3(x, Curb, -68), 180f, Pick(pastel), i + 10); // faces south toward road z=-90
            }
            // Alley: cracked asphalt strip, dumpsters, fence.
            var alley = Group("Alley", t, new Vector3(-60, Curb, -45)).transform;
            Box("AlleyGround", alley, new Vector3(0, 0.01f, 0), new Vector3(62, 0.02f, 6), Mat("AlleyAsphalt", new Color(0.24f, 0.23f, 0.22f), 0.2f), false);
            var dump = Mat("Dumpster", new Color(0.15f, 0.35f, 0.2f), 0.3f, 0.4f);
            for (int i = 0; i < 4; i++) Box("Dumpster", alley, new Vector3(-24 + i * 15f + R(-2, 2), 0.7f, R(-1.8f, 1.8f)), new Vector3(2, 1.4f, 1.2f), dump);
            var fence = Mat("WoodFence", new Color(0.55f, 0.42f, 0.3f), 0.1f);
            Box("FenceN", alley, new Vector3(0, 0.9f, 3.2f), new Vector3(62, 1.8f, 0.1f), fence);

            // Safehouse: distinct teal house with garage + green marker.
            var sh = Group("Safehouse", t, new Vector3(-60, Curb, -68), 180f).transform;
            Building("SafehouseBuilding", sh, Vector3.zero, 0f, new Vector3(12, 4f, 10), Style(new Color(0.25f, 0.65f, 0.65f), Color.white, 4f));
            Box("Garage", sh, new Vector3(8.5f, 1.6f, 0), new Vector3(5, 3.2f, 8), Mat("Wall_Garage", new Color(0.9f, 0.9f, 0.88f), 0.2f));
            Box("GarageDoor", sh, new Vector3(8.5f, 1.4f, -4.03f), new Vector3(4, 2.8f, 0.06f), Mat("GarageDoor", new Color(0.8f, 0.8f, 0.78f), 0.3f, 0.4f), false);
            var marker = Prim(PrimitiveType.Cylinder, "SaveMarker", sh, new Vector3(0, 0.05f, 7f), new Vector3(1.6f, 0.03f, 1.6f),
                Mat("SaveMarker", new Color(0.2f, 1f, 0.4f), 0.8f, 0, new Color(0.5f, 3f, 1f)));
            Group("SafehouseSpawn", sh, new Vector3(0, 0.1f, 8f), 0f).AddComponent<WorldLocation>().locationId = "safehouse";
            for (int i = 0; i < 8; i++) Palm(t, new Vector3(-90 + i * 9f, Curb, -9));
        }

        static void House(Transform parent, Vector3 pos, float rotY, Color wall, int seed)
        {
            var s = Style(wall, Color.white, 3.4f);
            var h = Building("House", parent, pos, rotY, new Vector3(R(9, 11), R(3.4f, 6.8f), R(8, 10)), s, seed);
            var porch = Mat("Porch", new Color(0.7f, 0.68f, 0.64f), 0.2f);
            Box("Porch", h.transform, new Vector3(0, 0.15f, 5.2f), new Vector3(4, 0.3f, 2f), porch, true);
            Box("FrontDoor", h.transform, new Vector3(0, 1.1f, 4.55f), new Vector3(1.1f, 2.2f, 0.1f), Mat("ApartmentDoor", new Color(0.1f, 0.45f, 0.5f), 0.4f), false);
            Bush(h.transform, new Vector3(-3, 0, 5.5f));
            Bush(h.transform, new Vector3(3, 0, 5.5f));
        }

        // Block D (SE): Sundown Arms gun store, teal apartments, parking lot.
        static void BuildGunStoreBlock(Transform root)
        {
            var t = Group("GunStoreBlock", root).transform;
            var gunS = Style(new Color(0.35f, 0.33f, 0.3f), new Color(0.75f, 0.15f, 0.1f), 4.5f);
            gunS.awning = true; gunS.awningMat = Mat("AwningRed", new Color(0.7f, 0.1f, 0.08f), 0.3f);
            Building("SundownArms", t, new Vector3(-2, Curb, -18), 0f, new Vector3(18, 4.5f, 12), gunS);
            Label3D("SUNDOWN ARMS", t, new Vector3(-2, Curb + 5.4f, -11.6f), 180f, 1.1f, new Color(1f, 0.35f, 0.25f), TextAnchor.MiddleCenter, 2f);
            NeonFrame(t, new Vector3(-2, Curb + 5.4f, -11.7f), 11f, 1.6f, 0f, Mat("NeonCyan", new Color(0.2f, 0.9f, 1f), 0.8f, 0, new Color(0.4f, 4f, 6f)));
            Group("Store_SundownArms", t, new Vector3(-2, Curb, -10f)).AddComponent<WorldLocation>().locationId = "store_gunstore";

            Building("TealApartments", t, new Vector3(30, Curb, -60), 0f, new Vector3(36, 19.2f, 18), Style(new Color(0.3f, 0.72f, 0.7f), Color.white, 3.2f, true));
            ParkingLot(t, new Vector3(22, Curb, -24), 28, 18, 6);
            // Alley behind the gun store.
            Box("AlleyD", t, new Vector3(-2, Curb + 0.012f, -33), new Vector3(24, 0.02f, 5), Mat("AlleyAsphalt", new Color(0.24f, 0.23f, 0.22f), 0.2f), false);
            Box("Dumpster", t, new Vector3(-8, Curb + 0.7f, -33), new Vector3(2, 1.4f, 1.2f), Mat("Dumpster", new Color(0.15f, 0.35f, 0.2f), 0.3f, 0.4f));
            // Paws & Claws pet store (mission 1: pick up the dog) — faces the south road.
            var petS = Style(new Color(0.55f, 0.85f, 0.95f), new Color(0.95f, 0.55f, 0.2f), 4.5f);
            petS.awning = true; petS.awningMat = Mat("AwningOrange", new Color(0.95f, 0.55f, 0.15f), 0.3f);
            Building("PawsAndClaws_PetStore", t, new Vector3(-2, Curb, -72), 180f, new Vector3(20, 4.5f, 14), petS);
            Label3D("PAWS & CLAWS", t, new Vector3(-2, Curb + 5.3f, -79.4f), 0f, 1.1f, new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter, 2f);
            NeonFrame(t, new Vector3(-2, Curb + 5.3f, -79.5f), 12f, 1.6f, 0f, Mat("NeonYellow", new Color(1f, 0.85f, 0.2f), 0.8f, 0, new Color(6f, 4.5f, 0.6f)));
            Label3D("PET SUPPLIES  ·  PUPPIES", t, new Vector3(-2, Curb + 2.2f, -79.6f), 0f, 0.35f, new Color(1f, 1f, 1f), TextAnchor.MiddleCenter, 1.5f);
            for (int i = 0; i < 5; i++) Palm(t, new Vector3(-10 + i * 12, Curb, -9));
        }

        static void BuildOuterResidential(Transform root, Material asphalt)
        {
            var t = Group("OuterResidential", root).transform;
            Color[] pastel = { new Color(0.6f, 0.85f, 0.85f), new Color(0.98f, 0.8f, 0.65f), new Color(0.75f, 0.9f, 0.7f),
                               new Color(0.95f, 0.7f, 0.75f), new Color(0.85f, 0.8f, 0.95f), new Color(1f, 0.95f, 0.75f) };
            // North and south edge rows (face the outer E-W roads).
            for (float x = -128; x < 50; x += 14f)
            {
                if (NearRoad(x, RoadsX, RoadHalf + 6)) continue;
                House(t, new Vector3(x, Curb, 106), 180f, Pick(pastel), (int)x);
                House(t, new Vector3(x, Curb, -106), 0f, Pick(pastel), (int)x + 99);
                if (Rng.NextDouble() < 0.6) Palm(t, new Vector3(x + 6, Curb, 99));
                if (Rng.NextDouble() < 0.6) Palm(t, new Vector3(x + 6, Curb, -99));
            }
            // West strip (faces road x=-100).
            for (float z = -78; z < 84; z += 13f)
            {
                if (NearRoad(z, RoadsZ, RoadHalf + 5)) continue;
                House(t, new Vector3(-118, Curb, z), 90f, Pick(pastel), (int)z + 300);
            }
        }

        // ================================================================ beach, Ferris wheel, ocean
        static void BuildBeach()
        {
            var t = Group("Beachfront", world).transform;
            var sand = Mat("Sand", new Color(0.93f, 0.85f, 0.66f), 0.15f);
            var wood = Mat("Boardwalk", new Color(0.55f, 0.4f, 0.28f), 0.2f);
            // Boardwalk along Ocean Drive.
            Box("Boardwalk", t, new Vector3(CoastX + 4f, Curb / 2, 0), new Vector3(8, Curb, MaxZ * 2), wood);
            // Sand: flat strip then a gentle slope down into the sea (natural east boundary).
            Box("SandFlat", t, new Vector3(CoastX + 8f + 12f, Curb / 2 - 0.05f, 0), new Vector3(24, Curb, MaxZ * 2 + 40), sand);
            float x0 = CoastX + 32f, x1 = x0 + 90f, y0 = Curb - 0.05f, y1 = -5f;
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            float ang = Mathf.Atan2(y0 - y1, x1 - x0) * Mathf.Rad2Deg;
            var slope = Box("SandSlope", t, new Vector3((x0 + x1) / 2, (y0 + y1) / 2 - 0.5f, 0), new Vector3(len, 1f, MaxZ * 2 + 40), sand);
            slope.transform.localRotation = Quaternion.Euler(0, 0, -ang);
            Box("Seabed", t, new Vector3(x1 + 1450, y1 - 0.5f, 0), new Vector3(3000, 1f, 3000), Mat("Seabed", new Color(0.5f, 0.45f, 0.35f), 0.1f));

            var water = Box("Ocean", t, new Vector3(x0 + 1450, -0.45f, 0), new Vector3(3000, 0.1f, 3000), Mat("OceanWater", new Color(0.05f, 0.32f, 0.42f), 0.96f, 0.0f), false);
            var wv = water.AddComponent<WaterVolume>(); wv.size = new Vector3(3000, 12, 3000);
            // Invisible walls far out at sea and along the swimmable edge.
            Box("SeaWall", t, new Vector3(260, 5, 0), new Vector3(2, 30, 700), Mat("Invisible", Color.clear), true).GetComponent<Renderer>().enabled = false;

            // Ferris wheel on the sand.
            BuildFerrisWheel(t, new Vector3(CoastX + 22f, Curb, -45f));
            // Lifeguard tower, umbrellas, palms.
            var lg = Group("LifeguardTower", t, new Vector3(CoastX + 24f, Curb, 30)).transform;
            foreach (float x in new[] { -1f, 1f }) foreach (float z in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cylinder, "Leg", lg, new Vector3(x, 1.2f, z), new Vector3(0.15f, 1.2f, 0.15f), wood, true);
            Box("Hut", lg, new Vector3(0, 3.3f, 0), new Vector3(2.8f, 1.8f, 2.8f), Mat("LifeguardRed", new Color(0.9f, 0.2f, 0.15f), 0.3f));
            Box("HutRoof", lg, new Vector3(0, 4.35f, 0), new Vector3(3.4f, 0.2f, 3.4f), Mat("CanopyWhite", new Color(0.95f, 0.95f, 0.95f), 0.4f), false);
            Color[] umb = { new Color(0.95f, 0.3f, 0.4f), new Color(0.2f, 0.6f, 0.9f), new Color(1f, 0.8f, 0.2f), new Color(0.3f, 0.8f, 0.5f) };
            for (int i = 0; i < 14; i++)
            {
                var u = Group("Umbrella", t, new Vector3(R(CoastX + 12, CoastX + 34), Curb, R(-120, 120))).transform;
                Prim(PrimitiveType.Cylinder, "Pole", u, new Vector3(0, 1.2f, 0), new Vector3(0.06f, 1.2f, 0.06f), Mat("CanopyWhite", Color.white, 0.4f));
                Prim(PrimitiveType.Sphere, "Canopy", u, new Vector3(0, 2.4f, 0), new Vector3(2.4f, 0.5f, 2.4f), Mat("Umbrella" + (i % 4), umb[i % 4], 0.3f));
                Box("Towel", u, new Vector3(1.2f, 0.02f, 0.5f), new Vector3(0.8f, 0.02f, 1.8f), Mat("Umbrella" + ((i + 1) % 4), umb[(i + 1) % 4], 0.3f), false);
            }
            for (float z = -125; z < 130; z += 11f) Palm(t, new Vector3(CoastX + 9f + R(-1, 1), Curb, z + R(-2, 2)));
        }

        static void BuildFerrisWheel(Transform parent, Vector3 pos)
        {
            var root = Group("FerrisWheel", parent, pos, 90f).transform; // wheel plane faces the road
            var steel = Mat("FerrisSteel", new Color(0.92f, 0.92f, 0.95f), 0.6f, 0.7f);
            var neon = Mat("NeonCyan", new Color(0.2f, 0.9f, 1f), 0.8f, 0, new Color(0.4f, 4f, 6f));
            var pink = Mat("NeonPink", new Color(1f, 0.2f, 0.6f), 0.8f, 0, new Color(6f, 0.6f, 3f));
            float hubY = 19f, radius = 16f;
            // A-frame supports.
            foreach (float z in new[] { -2.2f, 2.2f })
                foreach (float x in new[] { -7f, 7f })
                {
                    var leg = Box("Support", root, new Vector3(x / 2, hubY / 2, z), new Vector3(0.5f, Mathf.Sqrt(x * x + hubY * hubY), 0.5f), steel, true);
                    leg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(x, hubY) * Mathf.Rad2Deg);
                }
            Box("Platform", root, new Vector3(0, 0.25f, 0), new Vector3(12, 0.5f, 8), Mat("Boardwalk", new Color(0.55f, 0.4f, 0.28f), 0.2f), true);
            var wheel = Group("Wheel", root, new Vector3(0, hubY, 0)).transform;
            var rot = wheel.gameObject.AddComponent<Rotator>(); rot.degreesPerSecond = new Vector3(0, 0, 4f); rot.keepChildrenUpright = true;
            Prim(PrimitiveType.Cylinder, "Hub", wheel, Vector3.zero, new Vector3(1.6f, 2.6f, 1.6f), steel, false, Quaternion.Euler(90, 0, 0));
            int spokes = 16;
            for (int i = 0; i < spokes; i++)
            {
                float a = i * 360f / spokes;
                var q = Quaternion.Euler(0, 0, a);
                foreach (float z in new[] { -1.2f, 1.2f })
                {
                    Box("Spoke", wheel, q * new Vector3(0, radius / 2, 0) + new Vector3(0, 0, z), new Vector3(0.15f, radius, 0.15f), steel, false).transform.localRotation = q;
                    // Rim segment (lit) between this spoke and the next.
                    float a2 = (i + 0.5f) * 360f / spokes;
                    var q2 = Quaternion.Euler(0, 0, a2);
                    float seg = 2f * radius * Mathf.Sin(Mathf.PI / spokes);
                    Box("Rim", wheel, q2 * new Vector3(0, radius * Mathf.Cos(Mathf.PI / spokes), 0) + new Vector3(0, 0, z), new Vector3(seg + 0.1f, 0.25f, 0.25f), i % 2 == 0 ? neon : pink, false).transform.localRotation = q2;
                }
            }
            Color[] cab = { new Color(0.95f, 0.3f, 0.4f), new Color(0.2f, 0.6f, 0.9f), new Color(1f, 0.8f, 0.2f), new Color(0.3f, 0.8f, 0.5f) };
            for (int i = 0; i < spokes; i += 2)
            {
                float a = i * Mathf.PI * 2f / spokes;
                var c = Group("Cabin" + i, wheel, new Vector3(Mathf.Sin(a) * radius, Mathf.Cos(a) * radius, 0)).transform;
                Box("Arm", c, new Vector3(0, -0.6f, 0), new Vector3(0.1f, 1.2f, 0.1f), steel, false);
                Box("Body", c, new Vector3(0, -1.9f, 0), new Vector3(2f, 1.6f, 1.8f), Mat("Cabin" + (i / 2 % 4), cab[i / 2 % 4], 0.6f, 0.2f), false);
                Box("Roof", c, new Vector3(0, -1f, 0), new Vector3(2.2f, 0.15f, 2f), steel, false);
            }
            Label3D("SUNDOWN PIER", root, new Vector3(0, 2.8f, -4.2f), 0f, 0.8f, new Color(0.4f, 0.95f, 1f), TextAnchor.MiddleCenter, 2f);
            Group("FerrisWheelBoarding", root, new Vector3(0, 0.5f, -5f)).AddComponent<WorldLocation>().locationId = "ferris_wheel";
        }

        // ================================================================ boundaries & skyline
        static void BuildBoundariesAndSkyline()
        {
            var t = Group("Boundaries", world).transform;
            var concrete = Mat("Concrete", new Color(0.62f, 0.6f, 0.57f), 0.15f);
            var green = Mat("Hedge", new Color(0.16f, 0.34f, 0.15f), 0.15f);
            // Elevated-freeway embankments north & south, sound wall + hedge west: natural-looking edges.
            Box("FreewayNorth", t, new Vector3(-36, 4f, MaxZ + 6), new Vector3(220, 8, 10), concrete);
            Box("FreewayNorthDeck", t, new Vector3(-36, 8.3f, MaxZ + 6), new Vector3(220, 0.6f, 14), concrete, false);
            Box("FreewaySouth", t, new Vector3(-36, 4f, -MaxZ - 6), new Vector3(220, 8, 10), concrete);
            Box("FreewaySouthDeck", t, new Vector3(-36, 8.3f, -MaxZ - 6), new Vector3(220, 0.6f, 14), concrete, false);
            Box("SoundWallWest", t, new Vector3(MinX - 3, 3f, 0), new Vector3(4, 6, MaxZ * 2 + 20), concrete);
            Box("HedgeWest", t, new Vector3(MinX - 0.5f, 1.2f, 0), new Vector3(1.5f, 2.4f, MaxZ * 2), green);
            // Beach ends: rock groynes.
            var rock = Mat("Rock", new Color(0.42f, 0.4f, 0.38f), 0.1f);
            foreach (float z in new[] { -MaxZ - 4f, MaxZ + 4f })
                for (int i = 0; i < 14; i++)
                    Prim(PrimitiveType.Sphere, "Rock", t, new Vector3(CoastX + 4 + i * 6f, R(0.5f, 1.8f), z + R(-2, 2)), new Vector3(R(4, 7), R(3, 5), R(4, 7)), rock, true);
            MarkStatic(t.gameObject);

            // Distant skyline (no colliders, unreachable) to sell a much larger city.
            var sky = Group("Skyline", world).transform;
            var lit = Mat("SkylineLit", new Color(0.1f, 0.12f, 0.16f), 0.6f, 0f, new Color(0.45f, 0.38f, 0.28f));
            Color[] tones = { new Color(0.75f, 0.72f, 0.7f), new Color(0.85f, 0.75f, 0.65f), new Color(0.6f, 0.68f, 0.75f), new Color(0.9f, 0.85f, 0.8f) };
            for (int i = 0; i < 70; i++)
            {
                float ang = R(100f, 260f) * Mathf.Deg2Rad;   // west half (land side)
                float dist = R(230f, 420f);
                Vector3 p = new Vector3(-30 + Mathf.Cos(ang) * dist, 0, Mathf.Sin(ang) * dist);
                float h = R(25f, 130f) * (dist > 330 ? 1.2f : 0.8f);
                float w = R(14f, 30f);
                var b = Box("Tower", sky, new Vector3(p.x, h / 2, p.z), new Vector3(w, h, w * R(0.7f, 1.3f)), Mat("SkyTower" + (i % 4), tones[i % 4], 0.3f), false);
                Box("Windows", b.transform, Vector3.zero, new Vector3(1.01f, 0.92f, 0.6f), lit, false);
                Box("Windows2", b.transform, Vector3.zero, new Vector3(0.6f, 0.92f, 1.01f), lit, false);
            }
            // North/south background too.
            for (int i = 0; i < 30; i++)
            {
                float z = (i % 2 == 0 ? 1 : -1) * R(180f, 320f);
                float x = R(-200f, 40f), h = R(20f, 80f), w = R(16f, 28f);
                var b = Box("Tower", sky, new Vector3(x, h / 2, z), new Vector3(w, h, w), Mat("SkyTower" + (i % 4), tones[i % 4], 0.3f), false);
                Box("Windows", b.transform, Vector3.zero, new Vector3(1.01f, 0.92f, 0.6f), lit, false);
            }
            MarkStatic(sky.gameObject);
        }

        // ================================================================ lamps & signals
        static void BuildStreetFurniture()
        {
            var t = Group("StreetFurniture", world).transform;
            float off = RoadHalf + 1.2f;
            int n = 0;
            foreach (float x in RoadsX)
                for (float z = -MaxZ + 20; z < MaxZ - 15; z += 32f) // keep dead-end turnarounds clear
                {
                    if (NearRoad(z, RoadsZ, RoadHalf + 8)) continue;
                    bool left = (n++ % 2) == 0;
                    bool coast = Mathf.Approximately(x, RoadsX[RoadsX.Length - 1]);
                    float side = coast ? 1f : (left ? -1f : 1f);
                    Lamp(t, new Vector3(x + side * off, Curb, z), side > 0 ? 270f : 90f);
                }
            foreach (float z in RoadsZ)
                for (float x = MinX + 12; x < RoadsX[RoadsX.Length - 1]; x += 32f)
                {
                    if (NearRoad(x, RoadsX, RoadHalf + 8)) continue;
                    bool left = (n++ % 2) == 0;
                    Lamp(t, new Vector3(x, Curb, z + (left ? -off : off)), left ? 0f : 180f);
                }
            foreach (float x in RoadsX)
                foreach (float z in RoadsZ)
                    Signals[Key(x, z)] = TrafficSignal(t, new Vector3(x, Curb, z), RoadHalf);
            // Benches & bins along sidewalks.
            var benchM = Mat("Bench", new Color(0.45f, 0.3f, 0.2f), 0.2f);
            for (int i = 0; i < 16; i++)
            {
                float x = R(-90, 50), z = (i % 2 == 0 ? 1 : -1) * (RoadHalf + 1.6f);
                float rz = Pick(RoadsZ);
                if (NearRoad(x, RoadsX, RoadHalf + 4)) continue;
                var b = Group("Bench", t, new Vector3(x, Curb, rz + z), z > 0 ? 180f : 0f).transform;
                Box("Seat", b, new Vector3(0, 0.45f, 0), new Vector3(1.8f, 0.08f, 0.5f), benchM);
                Box("Back", b, new Vector3(0, 0.8f, -0.22f), new Vector3(1.8f, 0.5f, 0.06f), benchM, false);
                var seat = Group("SitPoint", b, new Vector3(0, 0, 0.1f)); seat.AddComponent<WorldLocation>().locationId = "";
                BenchSeats.Add(seat.transform);
            }
        }

        // ================================================================ vehicles
        static List<VehicleController> BuildVehicles()
        {
            var t = Group("Vehicles", null).transform;
            var caldera = VehicleDef("Vehicle_CalderaGT", "Caldera GT", VehicleBodyStyle.Sports, new Color(1f, 0.38f, 0.08f), 4.5f, 1.95f, 0.55f, 0.5f, 0.36f, 1350, 3200, 245, 2.1f, 32, false, 95000);
            var sedan = VehicleDef("Vehicle_MarlinSedan", "Marlin Sedan", VehicleBodyStyle.Sedan, new Color(0.55f, 0.65f, 0.75f), 4.7f, 1.85f, 0.7f, 0.62f, 0.35f, 1450, 1700, 165, 1.8f, 34, false, 12000);
            var muscle = VehicleDef("Vehicle_Thunderhorse", "Thunderhorse", VehicleBodyStyle.Muscle, new Color(0.1f, 0.12f, 0.35f), 4.9f, 1.95f, 0.7f, 0.5f, 0.38f, 1650, 3000, 210, 1.55f, 32, false, 42000);
            var suv = VehicleDef("Vehicle_TidewaterSUV", "Tidewater SUV", VehicleBodyStyle.SUV, new Color(0.15f, 0.15f, 0.15f), 4.9f, 2.0f, 0.95f, 0.75f, 0.42f, 2100, 2600, 175, 1.7f, 32, true, 38000);
            var pickup = VehicleDef("Vehicle_GatorPickup", "Gator Pickup", VehicleBodyStyle.Pickup, new Color(0.75f, 0.12f, 0.1f), 5.3f, 2.0f, 0.9f, 0.72f, 0.43f, 2000, 2400, 165, 1.6f, 33, false, 22000);
            var police = VehicleDef("Vehicle_CountyInterceptor", "County Interceptor", VehicleBodyStyle.Police, new Color(0.05f, 0.05f, 0.07f), 4.9f, 1.9f, 0.72f, 0.6f, 0.37f, 1700, 2900, 215, 1.95f, 33, false, 0);

            var list = new List<VehicleController>
            {
                Vehicle(caldera, t, new Vector3(-48, Curb + 0.05f, 18), 0f),     // in front of the apartments — the hero car
                Vehicle(sedan, t, new Vector3(-62, Curb + 0.05f, 18), 0f),
                Vehicle(muscle, t, new Vector3(14, Curb + 0.05f, 8.5f), 90f),     // outside Sunny Mart
                Vehicle(sedan, t, new Vector3(36, Curb + 0.05f, 24), 0f),        // at the pumps
                Vehicle(suv, t, new Vector3(16, Curb + 0.05f, -24), 180f),       // gun store lot
                Vehicle(pickup, t, new Vector3(-62, Curb + 0.05f, -45), 90f),    // residential alley
                Vehicle(police, t, new Vector3(28, Curb + 0.05f, -24), 180f),    // gun store lot (kept off traffic lanes)
            };
            for (int i = 0; i < list.Count; i++) { ConfigureVehicleForWorld(list[i].gameObject); list[i].persistentId = $"world_{i}_{list[i].definition.name}"; }
            return list;
        }

        // ================================================================ player, camera, HUD
        static GameObject BuildPlayer(out Transform spawn)
        {
            var spawnGo = new GameObject("PlayerSpawn");
            spawnGo.transform.SetPositionAndRotation(new Vector3(-55, Curb + 0.1f, 32), Quaternion.Euler(0, 160, 0));
            spawnGo.AddComponent<WorldLocation>().locationId = "player_spawn";
            spawn = spawnGo.transform;

            var p = new GameObject("Player");
            p.tag = "Player";
            p.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
            var cc = p.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.4f; cc.slopeLimit = 50f;
            p.AddComponent<PlayerInputReader>();
            p.AddComponent<PlayerMotor>();
            var hp = p.AddComponent<PlayerHealth>(); hp.respawnPoint = spawn;
            p.AddComponent<PlayerInteractor>();

            // Placeholder primitive character (no rigged model in project yet).
            var skin = Mat("Skin_Player", new Color(0.82f, 0.62f, 0.48f), 0.35f);
            var shirt = Mat("Shirt_Player", new Color(0.1f, 0.6f, 0.65f), 0.2f);
            var pants = Mat("Pants_Player", new Color(0.85f, 0.8f, 0.68f), 0.2f);
            var hair = Mat("Hair_Player", new Color(0.12f, 0.08f, 0.05f), 0.3f);
            var shoes = Mat("Shoes_Player", new Color(0.95f, 0.95f, 0.95f), 0.3f);
            var body = Group("Body", p.transform).transform;
            Box("Torso", body, new Vector3(0, 1.22f, 0), new Vector3(0.5f, 0.62f, 0.28f), shirt, false);
            Box("Hips", body, new Vector3(0, 0.88f, 0), new Vector3(0.44f, 0.16f, 0.26f), pants, false);
            var head = Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0, 1.7f, 0), new Vector3(0.26f, 0.3f, 0.28f), skin);
            Prim(PrimitiveType.Sphere, "Hair", head.transform, new Vector3(0, 0.25f, -0.08f), new Vector3(1.05f, 0.6f, 1.0f), hair);
            Box("Neck", body, new Vector3(0, 1.55f, 0), new Vector3(0.12f, 0.1f, 0.12f), skin, false);
            Transform Limb(string n, Vector3 pivot, Vector3 size, Material m, Material end)
            {
                var piv = Group(n, body, pivot).transform;
                Box(n + "Mesh", piv, new Vector3(0, -size.y / 2, 0), size, m, false);
                Box(n + "End", piv, new Vector3(0, -size.y - 0.04f, end == shoes ? 0.05f : 0), end == shoes ? new Vector3(0.16f, 0.09f, 0.28f) : new Vector3(0.1f, 0.1f, 0.1f), end, false);
                return piv;
            }
            var la = Limb("LeftArm", new Vector3(-0.32f, 1.5f, 0), new Vector3(0.13f, 0.6f, 0.14f), shirt, skin);
            var ra = Limb("RightArm", new Vector3(0.32f, 1.5f, 0), new Vector3(0.13f, 0.6f, 0.14f), shirt, skin);
            var ll = Limb("LeftLeg", new Vector3(-0.12f, 0.86f, 0), new Vector3(0.17f, 0.78f, 0.19f), pants, shoes);
            var rl = Limb("RightLeg", new Vector3(0.12f, 0.86f, 0), new Vector3(0.17f, 0.78f, 0.19f), pants, shoes);
            var anim = p.AddComponent<ProceduralHumanoidAnimator>();
            anim.body = body; anim.leftArm = la; anim.rightArm = ra; anim.leftLeg = ll; anim.rightLeg = rl;
            return p;
        }

        static ThirdPersonCamera BuildCamera(GameObject player)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 1200f; cam.fieldOfView = 60f;
            go.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            var tpc = go.AddComponent<ThirdPersonCamera>();
            tpc.target = player.transform; tpc.input = player.GetComponent<PlayerInputReader>();
            tpc.collisionMask = ~(1 << SundownCounty.Core.GameLayers.Pedestrian); // don't zoom in on passers-by
            go.transform.position = player.transform.position + new Vector3(0, 2.5f, -4.5f);
            return tpc;
        }

        static void BuildHUD(GameObject player)
        {
            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var hud = canvasGo.AddComponent<HUDController>();
            hud.interactor = player.GetComponent<PlayerInteractor>();
            hud.health = player.GetComponent<PlayerHealth>();
            var gameplay = new GameObject("Gameplay", typeof(RectTransform));
            gameplay.transform.SetParent(canvasGo.transform, false);
            var grt = (RectTransform)gameplay.transform; grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = grt.offsetMax = Vector2.zero;
            hud.gameplayGroup = gameplay;
            var g = gameplay.transform;
            hud.promptText = UIText(g, "Prompt", new Vector2(0.5f, 0.18f), new Vector2(900, 60), 30, TextAnchor.MiddleCenter, Color.white);
            hud.clockText = UIText(g, "Clock", new Vector2(0.93f, 0.94f), new Vector2(240, 60), 40, TextAnchor.MiddleRight, Color.white);
            hud.cashText = UIText(g, "Cash", new Vector2(0.93f, 0.885f), new Vector2(300, 56), 40, TextAnchor.MiddleRight, new Color(0.55f, 0.9f, 0.55f));
            hud.cashText.text = "$0";
            hud.healthText = UIText(g, "Health", new Vector2(0.07f, 0.06f), new Vector2(260, 50), 30, TextAnchor.MiddleLeft, new Color(0.5f, 1f, 0.55f));
            hud.speedText = UIText(g, "Speed", new Vector2(0.9f, 0.1f), new Vector2(360, 110), 46, TextAnchor.MiddleRight, Color.white);
            hud.objectiveText = UIText(g, "Objective", new Vector2(0.5f, 0.1f), new Vector2(1400, 60), 30, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.6f));
            hud.objectiveArrow = UIText(g, "ObjectiveArrow", new Vector2(0.5f, 0.93f), new Vector2(80, 80), 56, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f)).rectTransform;
            hud.objectiveArrow.GetComponent<Text>().text = "▲";
            hud.arrowDistanceText = UIText(g, "ObjectiveDistance", new Vector2(0.5f, 0.875f), new Vector2(200, 40), 24, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f));
            hud.controlsText = UIText(g, "Controls", new Vector2(0.13f, 0.88f), new Vector2(480, 220), 18, TextAnchor.UpperLeft, new Color(1, 1, 1, 0.8f));
            hud.controlsText.text = "SUNDOWN COUNTY — prototype\nWASD move · Shift sprint · Alt walk · Space jump\nCtrl crouch · RMB aim · LMB punch · Wheel zoom · C recenter · V wide\nF enter/exit car · E interact/talk · L headlights · Space handbrake\nHold T fast-forward time · Esc free mouse, click to recapture";
            // Outside the gameplay group (visible during cutscenes too).
            hud.noticeText = UIText(canvasGo.transform, "Notice", new Vector2(0.5f, 0.82f), new Vector2(1400, 80), 34, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.4f));
            hud.bannerText = UIText(canvasGo.transform, "Banner", new Vector2(0.5f, 0.62f), new Vector2(1400, 220), 72, TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.25f));
            hud.bannerText.gameObject.SetActive(false);
            Image Bar(string name, bool top)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(canvasGo.transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = new Vector2(0, top ? 1 : 0); rt.anchorMax = new Vector2(1, top ? 1 : 0); rt.pivot = new Vector2(0.5f, top ? 1 : 0);
                rt.sizeDelta = new Vector2(0, 0); rt.anchoredPosition = Vector2.zero;
                var img = go.AddComponent<Image>(); img.color = Color.black; img.raycastTarget = false;
                return img;
            }
            hud.letterboxTop = Bar("LetterboxTop", true);
            hud.letterboxBottom = Bar("LetterboxBottom", false);
            var fadeGo = new GameObject("Fade", typeof(RectTransform));
            fadeGo.transform.SetParent(canvasGo.transform, false);
            var frt = (RectTransform)fadeGo.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
            hud.fade = fadeGo.AddComponent<Image>(); hud.fade.color = new Color(0, 0, 0, 0); hud.fade.raycastTarget = false;
        }

        static Text UIText(Transform parent, string name, Vector2 anchor, Vector2 size, int fontSize, TextAnchor align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = DefaultFont; t.fontSize = fontSize; t.alignment = align; t.color = color; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, 0.85f); o.effectDistance = new Vector2(2, -2);
            return t;
        }

        // ================================================================ navigation
        static void BuildNavMesh()
        {
            var go = new GameObject("NavMesh");
            var surface = go.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            // Exclude vehicles (they move).
            var vehicles = GameObject.Find("Vehicles");
            bool wasActive = vehicles && vehicles.activeSelf;
            var player = GameObject.Find("Player");
            if (vehicles) vehicles.SetActive(false);
            if (player) player.SetActive(false);
            surface.BuildNavMesh();
            if (vehicles) vehicles.SetActive(wasActive);
            if (player) player.SetActive(true);
            string path = "Assets/_Project/Data/SundownNavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            if (surface.navMeshData) { AssetDatabase.CreateAsset(surface.navMeshData, path); Debug.Log("[SundownBuilder] NavMesh baked."); }
            else Debug.LogWarning("[SundownBuilder] NavMesh bake produced no data.");
        }
    }
}
