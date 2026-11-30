using SundownCounty.Core;
using SundownCounty.NPC;
using SundownCounty.Player;
using SundownCounty.Police;
using SundownCounty.UI;
using SundownCounty.Vehicles;
using SundownCounty.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>Police: cruiser + SUV unit prefabs, officer prefab, wanted system, police manager, sheriff substation, HUD stars.</summary>
    public static partial class SundownWorldBuilder
    {
        static (GameObject gun, GameObject flash) AddPistol(ProceduralHumanoidAnimator anim)
        {
            var gun = Group("Pistol", anim.rightArm, new Vector3(0, -0.66f, 0.04f));
            var gunMat = Mat("PistolBlack", new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.7f);
            Box("Slide", gun.transform, new Vector3(0, -0.06f, 0), new Vector3(0.04f, 0.2f, 0.06f), gunMat, false);
            Box("Grip", gun.transform, new Vector3(0, 0.02f, -0.05f), new Vector3(0.035f, 0.06f, 0.1f), gunMat, false);
            var flash = Group("MuzzleFlash", gun.transform, new Vector3(0, -0.2f, 0));
            Prim(PrimitiveType.Sphere, "Flash", flash.transform, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), Mat("MuzzleFlash", new Color(1f, 0.85f, 0.4f), 0.5f, 0, new Color(8f, 5f, 1.5f)));
            var fl = flash.AddComponent<Light>(); fl.type = LightType.Point; fl.range = 5f; fl.intensity = 6f; fl.color = new Color(1f, 0.8f, 0.4f); fl.shadows = LightShadows.None;
            flash.SetActive(false); gun.SetActive(false);
            return (gun, flash);
        }

        static GameObject BuildOfficerPrefab()
        {
            string dir = PrefabFolder + "/Police";
            EnsureFolder(dir);
            var root = new GameObject("PoliceOfficer");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f; agent.height = 1.8f; agent.speed = 5f; agent.angularSpeed = 720f; agent.acceleration = 14f;
            var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.mass = 80f;
            var cap = root.AddComponent<CapsuleCollider>(); cap.center = new Vector3(0, 0.9f, 0); cap.height = 1.8f; cap.radius = 0.3f;
            var navy = Mat("CopNavy", new Color(0.08f, 0.12f, 0.25f), 0.3f);
            var anim = Humanoid(root.transform, Mat("CopSkin", new Color(0.55f, 0.38f, 0.26f), 0.35f), navy,
                Mat("CopPants", new Color(0.06f, 0.08f, 0.16f), 0.25f), Mat("PedHair0", new Color(0.08f, 0.06f, 0.05f), 0.3f),
                Mat("CopBoots", new Color(0.05f, 0.05f, 0.05f), 0.5f), false);
            var head = root.transform.Find("Body/Head");
            if (head)
            {
                Box("CapCrown", head, new Vector3(0, 0.28f, 0), new Vector3(1.05f, 0.35f, 1.05f), navy, false);
                Box("CapBrim", head, new Vector3(0, 0.15f, 0.55f), new Vector3(0.9f, 0.06f, 0.5f), Mat("CapBrim", new Color(0.03f, 0.03f, 0.05f), 0.6f), false);
            }
            var body = root.transform.Find("Body");
            Box("Badge", body, new Vector3(-0.12f, 1.36f, 0.145f), new Vector3(0.07f, 0.08f, 0.01f), Mat("Brass", new Color(0.85f, 0.65f, 0.25f), 0.85f, 1f), false);
            Box("Belt", body, new Vector3(0, 0.97f, 0), new Vector3(0.5f, 0.07f, 0.3f), Mat("CopBelt", new Color(0.04f, 0.04f, 0.04f), 0.6f), false);
            var trig = new GameObject("HitTrigger"); trig.transform.SetParent(root.transform, false);
            var tc = trig.AddComponent<CapsuleCollider>(); tc.isTrigger = true; tc.center = new Vector3(0, 0.9f, 0); tc.height = 1.9f; tc.radius = 0.55f;
            trig.AddComponent<PedestrianHitTrigger>();
            var o = root.AddComponent<PoliceOfficer>();
            o.anim = anim; o.bubble = AddSpeech(root.transform, 2.4f);
            var (gun, flash) = AddPistol(anim);
            o.pistol = gun; o.muzzleFlash = flash;
            GameLayers.SetLayerRecursive(root, GameLayers.Pedestrian);
            trig.layer = 0;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, dir + "/PoliceOfficer.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildPoliceVehiclePrefab(VehicleDefinition d, string file, GameObject officerPrefab)
        {
            var vc = Vehicle(d, null, Vector3.zero, 0f);
            ConfigureVehicleForWorld(vc.gameObject);
            var unit = vc.gameObject.AddComponent<PoliceUnit>();
            unit.officerPrefab = officerPrefab;
            var reds = new System.Collections.Generic.List<Renderer>(); var blues = new System.Collections.Generic.List<Renderer>();
            foreach (var r in vc.GetComponentsInChildren<Renderer>())
            {
                if (r.name == "LightbarRed") reds.Add(r);
                if (r.name == "LightbarBlue") blues.Add(r);
            }
            unit.redLights = reds.ToArray(); unit.blueLights = blues.ToArray();
            var prefab = PrefabUtility.SaveAsPrefabAsset(vc.gameObject, $"{PrefabFolder}/Police/{file}.prefab");
            Object.DestroyImmediate(vc.gameObject);
            return prefab;
        }

        static void BuildPolice()
        {
            var officer = BuildOfficerPrefab();
            var cruiserDef = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(DataFolder + "/Vehicles/Vehicle_CountyInterceptor.asset");
            var suvDef = VehicleDef("Vehicle_CountySUV", "County SUV", VehicleBodyStyle.Police, new Color(0.05f, 0.05f, 0.06f), 4.9f, 2.0f, 0.95f, 0.75f, 0.42f, 2100, 3400, 200, 1.9f, 32, true, 0);
            var cruiser = BuildPoliceVehiclePrefab(cruiserDef, "PoliceCruiser", officer);
            var suv = BuildPoliceVehiclePrefab(suvDef, "PoliceSUV", officer);

            // Sheriff substation (where you're released when busted).
            var station = Group("SheriffSubstation", world, new Vector3(-108.2f, Curb, 15f), 90f).transform;
            var pole = Mat("LampPole", new Color(0.22f, 0.24f, 0.26f), 0.5f, 0.6f);
            Prim(PrimitiveType.Cylinder, "SignPole", station, new Vector3(0, 1.6f, -1.2f), new Vector3(0.12f, 1.6f, 0.12f), pole, true);
            Box("SignBoard", station, new Vector3(0, 3.1f, -1.2f), new Vector3(2.6f, 0.7f, 0.1f), Mat("SheriffBlue", new Color(0.1f, 0.2f, 0.5f), 0.4f), false);
            Label3D("COUNTY SHERIFF", station, new Vector3(0, 3.1f, -1.13f), 180f, 0.35f, new Color(1f, 0.85f, 0.3f)); // faces the road
            var respawn = Group("BustedRespawn", station, new Vector3(0, 0.05f, 0.6f), 0f);
            respawn.AddComponent<WorldLocation>().locationId = "police_station";

            var ws = new GameObject("WantedSystem").AddComponent<WantedSystem>();
            ws.stationRespawn = respawn.transform;
            var pm = new GameObject("PoliceManager").AddComponent<PoliceManager>();
            pm.cruiserPrefab = cruiser; pm.suvPrefab = suv;

            var hud = Object.FindAnyObjectByType<HUDController>();
            hud.wantedText = UIText(hud.gameplayGroup.transform, "Wanted", new Vector2(0.93f, 0.83f), new Vector2(320, 56), 44, TextAnchor.MiddleRight, Color.white);
        }
    }
}
