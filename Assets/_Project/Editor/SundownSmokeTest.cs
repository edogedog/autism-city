using System.Collections.Generic;
using System.Text;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace SundownCounty.EditorTools
{
    /// <summary>
    /// Automated play-mode smoke test driven by a virtual keyboard:
    /// spawn → walk → enter car → drive → brake → exit. Run from menu or batch:
    /// Unity.exe -batchmode -projectPath ... -executeMethod SundownCounty.EditorTools.SundownSmokeTest.Run
    /// (no -quit; the test exits the editor with code 0 = pass, 1 = fail).
    /// </summary>
    [InitializeOnLoad]
    public static class SundownSmokeTest
    {
        const string Key = "Sundown.SmokeTest.Running";
        static float startTime, stepStart;
        static int step;
        static Keyboard kb;
        static readonly List<string> results = new List<string>();
        static readonly List<string> errors = new List<string>();
        static bool failed;
        static Vector3 mark;
        static PlayerMotor player;
        static VehicleController car;
        static float maxSpeed;
        static readonly Dictionary<SundownCounty.Traffic.TrafficDriver, Vector3> trafficStart = new Dictionary<SundownCounty.Traffic.TrafficDriver, Vector3>();
        static readonly Dictionary<SundownCounty.NPC.PedestrianAI, Vector3> pedStart = new Dictionary<SundownCounty.NPC.PedestrianAI, Vector3>();

        static SundownSmokeTest()
        {
            if (!SessionState.GetBool(Key, false)) return;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("Sundown County/Run Smoke Test (play mode)", priority = 21)]
        public static void Run()
        {
            EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            step = 0; results.Clear(); errors.Clear(); failed = false; maxSpeed = 0;
            startTime = stepStart = (float)EditorApplication.timeSinceStartup;
            Application.logMessageReceived += OnLog;
            // Batch mode has no focused Game view: route all device input to the game regardless of focus.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            kb = InputSystem.AddDevice<Keyboard>("SmokeTestKeyboard");
            kb.MakeCurrent();
            EditorApplication.update += Tick;
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error) && !(stack ?? "").Contains("UnityEditor.Search")) errors.Add(msg);
        }

        static void Press(params Key[] keys) => InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
        static float Elapsed => (float)EditorApplication.timeSinceStartup - stepStart;
        static void Next() { step++; stepStart = (float)EditorApplication.timeSinceStartup; }
        static void Check(string name, bool ok, string detail)
        {
            results.Add($"{(ok ? "PASS" : "FAIL")}  {name}  ({detail})");
            if (!ok) failed = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (!player) player = Object.FindAnyObjectByType<PlayerMotor>();
            switch (step)
            {
                case 0: // settle
                    Press();
                    if (Elapsed > 2f)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        Check("Player spawns grounded", player.IsGrounded && player.transform.position.y > -0.5f && player.transform.position.y < 1f,
                            $"y={player.transform.position.y:0.00} grounded={player.IsGrounded}");
                        mark = player.transform.position; Next();
                    }
                    break;
                case 1: // run forward
                    Press(UnityEngine.InputSystem.Key.W);
                    if (Elapsed > 2f)
                    {
                        float d = Vector3.Distance(Flat(mark), Flat(player.transform.position));
                        Check("Player runs with W", d > 4f, $"moved {d:0.0} m in 2 s");
                        mark = player.transform.position; Next();
                    }
                    break;
                case 2: // sprint
                    Press(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.LeftShift);
                    if (Elapsed > 1.5f)
                    {
                        Check("Sprint faster than run", player.PlanarSpeed > player.runSpeed + 0.5f, $"speed {player.PlanarSpeed:0.0} m/s");
                        Press(); Next();
                    }
                    break;
                case 3: // jump
                    if (Elapsed < 0.1f) { Press(UnityEngine.InputSystem.Key.Space); mark = player.transform.position; }
                    else if (Elapsed < 0.2f) Press();
                    else if (Elapsed > 0.35f && step == 3)
                    {
                        Check("Jump leaves ground", player.transform.position.y > mark.y + 0.3f, $"dy={player.transform.position.y - mark.y:0.00}");
                        Next();
                    }
                    break;
                case 4: // teleport beside the Caldera GT and press F
                    if (Elapsed > 1.2f)
                    {
                        foreach (var v in Object.FindObjectsByType<VehicleController>())
                            if (v.definition && v.definition.displayName == "Caldera GT") car = v;
                        player.Teleport(car.driverExit.position + Vector3.up * 0.1f, Quaternion.identity);
                        Next();
                    }
                    break;
                case 5:
                    if (Elapsed < 0.3f) Press();
                    else if (Elapsed < 0.4f) Press(UnityEngine.InputSystem.Key.F);
                    else if (Elapsed < 0.5f) Press();
                    else if (Elapsed > 2f)
                    {
                        Check("Enter vehicle with F", car.HasDriver && player.transform.IsChildOf(car.transform), $"hasDriver={car.HasDriver}");
                        Next();
                    }
                    break;
                case 6: // drive
                    Press(UnityEngine.InputSystem.Key.W);
                    maxSpeed = Mathf.Max(maxSpeed, car.SpeedKmh);
                    if (Elapsed > 3.5f)
                    {
                        Check("Car accelerates with W", maxSpeed > 25f, $"max {maxSpeed:0} km/h after 3.5 s");
                        Next();
                    }
                    break;
                case 7: // brake
                    Press(UnityEngine.InputSystem.Key.S);
                    if (car.SpeedKmh < 3f || Elapsed > 6f)
                    {
                        Check("Car brakes with S", car.SpeedKmh < 5f, $"{car.SpeedKmh:0} km/h after {Elapsed:0.0}s");
                        Press(); Next();
                    }
                    break;
                case 8: // exit
                    if (Elapsed < 0.6f) Press();
                    else if (Elapsed < 0.7f) Press(UnityEngine.InputSystem.Key.F);
                    else if (Elapsed < 0.8f) Press();
                    else if (Elapsed > 2.5f)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        Check("Exit vehicle with F", !car.HasDriver && player.enabled && cc.enabled && player.transform.parent == null,
                            $"hasDriver={car.HasDriver} motor={player.enabled} y={player.transform.position.y:0.00}");
                        Next();
                    }
                    break;
                case 9: // still on the ground after exiting
                    if (Elapsed > 1.5f)
                    {
                        var cc = player.GetComponent<CharacterController>();
                        Check("Player grounded after exit", player.IsGrounded && player.transform.position.y > -0.5f, $"y={player.transform.position.y:0.00}");
                        Next();
                    }
                    break;
                case 10: // snapshot the living world
                    {
                        trafficStart.Clear(); pedStart.Clear();
                        var tm = Object.FindAnyObjectByType<SundownCounty.Traffic.TrafficManager>();
                        var pm = Object.FindAnyObjectByType<SundownCounty.NPC.PedestrianManager>();
                        if (tm) foreach (var d in tm.Active) if (d) trafficStart[d] = d.transform.position;
                        if (pm) foreach (var p in pm.Active) if (p) pedStart[p] = p.transform.position;
                        Next();
                    }
                    break;
                case 11: // after 10 s: are cars driving and people walking?
                    if (Elapsed > 10f)
                    {
                        int carsMoved = 0, pedsMoved = 0, carsUpright = 0;
                        foreach (var kv in trafficStart)
                            if (kv.Key && kv.Key.isActiveAndEnabled)
                            {
                                if (Vector3.Distance(kv.Value, kv.Key.transform.position) > 15f) carsMoved++;
                                if (kv.Key.transform.up.y > 0.8f) carsUpright++;
                            }
                        foreach (var kv in pedStart)
                            if (kv.Key && kv.Key.isActiveAndEnabled && Vector3.Distance(kv.Value, kv.Key.transform.position) > 3f) pedsMoved++;
                        Check("Traffic spawned", trafficStart.Count >= 8, $"{trafficStart.Count} AI cars");
                        Check("Traffic drives (>15 m in 10 s)", carsMoved >= trafficStart.Count * 0.6f, $"{carsMoved}/{trafficStart.Count} moved");
                        Check("Traffic stays upright", carsUpright == trafficStart.Count, $"{carsUpright}/{trafficStart.Count} upright");
                        Check("Pedestrians spawned", pedStart.Count >= 15, $"{pedStart.Count} civilians");
                        Check("Pedestrians walk (>3 m in 10 s)", pedsMoved >= pedStart.Count * 0.5f, $"{pedsMoved}/{pedStart.Count} moved");
                        Check("No errors/exceptions during play", errors.Count == 0, errors.Count == 0 ? "clean log" : errors[0]);
                        Finish();
                    }
                    break;
            }
            if ((float)EditorApplication.timeSinceStartup - startTime > 120f) { Check("Timeout", false, "test took > 120 s"); Finish(); }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        static void Finish()
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            SessionState.SetBool(Key, false);
            var sb = new StringBuilder("[SmokeTest] RESULTS\n");
            foreach (var r in results) sb.AppendLine("[SmokeTest] " + r);
            sb.AppendLine(failed ? "[SmokeTest] OVERALL: FAIL" : "[SmokeTest] OVERALL: PASS");
            Debug.Log(sb.ToString());
            if (kb != null) InputSystem.RemoveDevice(kb);
            EditorApplication.ExitPlaymode();
            if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
