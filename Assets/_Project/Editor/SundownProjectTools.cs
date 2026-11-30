using SundownCounty.CameraSystem;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using SundownCounty.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>Opens the game scene on first editor launch and provides a dependency validator.</summary>
    [InitializeOnLoad]
    public static class SundownProjectTools
    {
        static SundownProjectTools()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool("Sundown.AutoOpened", false)) return;
                SessionState.SetBool("Sundown.AutoOpened", true);
                var active = EditorSceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(active.path) && !active.isDirty &&
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(SundownWorldBuilder.ScenePath))
                    EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
            };
        }

        [MenuItem("Sundown County/Open Game Scene", priority = 1)]
        public static void OpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
        }

        [MenuItem("Sundown County/Validate Scene Dependencies", priority = 20)]
        public static void ValidateMenu() => Validate();

        /// <summary>Returns the number of problems found (also logged).</summary>
        public static int Validate()
        {
            int problems = 0;
            void Fail(string msg, Object ctx = null) { problems++; Debug.LogError("[Validate] " + msg, ctx); }

            var player = Object.FindAnyObjectByType<PlayerMotor>();
            if (!player) Fail("No PlayerMotor in scene.");
            else
            {
                if (!player.GetComponent<PlayerInputReader>()) Fail("Player missing PlayerInputReader.", player);
                if (!player.GetComponent<CharacterController>()) Fail("Player missing CharacterController.", player);
                var hp = player.GetComponent<PlayerHealth>();
                if (!hp || !hp.respawnPoint) Fail("PlayerHealth missing or has no respawn point.", player);
            }
            var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
            if (!cam) Fail("No ThirdPersonCamera.");
            else if (!cam.target || !cam.input) Fail("ThirdPersonCamera target/input not assigned.", cam);
            if (!Camera.main) Fail("No camera tagged MainCamera.");

            foreach (var v in Object.FindObjectsByType<VehicleController>())
            {
                if (!v.definition) Fail($"{v.name}: no VehicleDefinition.", v);
                if (v.wheels == null || v.wheels.Length < 4) Fail($"{v.name}: fewer than 4 wheels.", v);
                else foreach (var w in v.wheels) if (!w.collider || !w.visual) Fail($"{v.name}: wheel missing collider/visual.", v);
                if (!v.driverSeat || !v.driverExit) Fail($"{v.name}: seat/exit points missing.", v);
                if (!v.GetComponent<VehicleEntry>()) Fail($"{v.name}: no VehicleEntry.", v);
            }
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            if (!cycle || !cycle.sun) Fail("DayNightCycle or sun missing.");
            foreach (var t in Object.FindObjectsByType<TrafficLightController>())
                if (t.nsGreen == null || t.nsGreen.Length == 0) Fail($"{t.name}: signal heads not wired.", t);
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                if (mb == null) Fail("Missing script reference found.");
            if (!WaterVolumeExists()) Fail("No WaterVolume (ocean) in scene.");

            Debug.Log(problems == 0 ? "[Validate] OK — no problems found." : $"[Validate] {problems} problem(s) found.");
            return problems;
        }

        static bool WaterVolumeExists() => Object.FindAnyObjectByType<WaterVolume>() != null;

        /// <summary>Batch entry: build scene, reopen it from disk, validate. Exit code 1 on failure.</summary>
        public static void BuildAndValidateFromCommandLine()
        {
            try
            {
                SundownWorldBuilder.Build();
                EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath); // reload from disk to catch serialization issues
                int p = Validate();
                if (p > 0) EditorApplication.Exit(1);
                Debug.Log("[SundownBuilder] BUILD+VALIDATE OK");
            }
            catch (System.Exception e) { Debug.LogError("[SundownBuilder] FAILED: " + e); EditorApplication.Exit(1); }
        }
    }
}
