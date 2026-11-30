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
        public static void Run() => RunFocus("");

        /// <summary>Quick focused run (e.g. "robbery") that skips straight to one feature.</summary>
        public static void RunRobbery() => RunFocus("robbery");
        public static void RunTraffic() => RunFocus("traffic");
        public static void RunPolice() => RunFocus("police");

        public static void RunFocus(string focus)
        {
            EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
            SessionState.SetBool(Key, true);
            SessionState.SetString("Sundown.SmokeTest.Focus", focus);
            PlayerPrefs.SetInt("Sundown.SkipTitle", 1); PlayerPrefs.Save(); // start straight in-game
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            step = 0; results.Clear(); errors.Clear(); failed = false; maxSpeed = 0; afterThrowChecked = false; shotChecked = false;
            startTime = stepStart = (float)EditorApplication.timeSinceStartup;
            Application.logMessageReceived += OnLog;
            // Batch mode has no focused Game view: route all device input to the game regardless of focus.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            kb = InputSystem.AddDevice<Keyboard>("SmokeTestKeyboard");
            kb.MakeCurrent();
            if (SessionState.GetString("Sundown.SmokeTest.Focus", "") == "robbery") step = 90;
            if (SessionState.GetString("Sundown.SmokeTest.Focus", "") == "traffic") step = 95;
            if (SessionState.GetString("Sundown.SmokeTest.Focus", "") == "police") step = 80;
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
            try { TickSteps(); }
            catch (System.Exception e)
            {
                // A broken step must fail loudly once, not throw every frame forever.
                Check($"Step {step} threw", false, e.GetType().Name + ": " + e.Message);
                Finish();
            }
        }

        static void TickSteps()
        {
            if (!player) player = Object.FindAnyObjectByType<PlayerMotor>();
            switch (step)
            {
                case 0: // settle
                    Press();
                    // Earlier feature checks shouldn't be interrupted by arrests: wanted system off until the robbery.
                    if (SundownCounty.Police.WantedSystem.Instance && SessionState.GetString("Sundown.SmokeTest.Focus", "") == "")
                        SundownCounty.Police.WantedSystem.Instance.enabled = false;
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
                case 11: // after 15 s: are cars driving and people walking? (a full red phase is ~16.5 s)
                    if (Elapsed > 15f)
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
                        int stuck = 0; foreach (var kv in trafficStart) if (kv.Key && kv.Key.isActiveAndEnabled && kv.Key.IsStuck) stuck++;
                        int flowing = 0; foreach (var kv in trafficStart) if (kv.Key && kv.Key.isActiveAndEnabled && (Vector3.Distance(kv.Value, kv.Key.transform.position) > 15f || kv.Key.WaitingAtSignal)) flowing++;
                        Check("Traffic flows (moved >15 m or waiting at a light)", flowing >= trafficStart.Count * 0.75f, $"{carsMoved} moved, {flowing}/{trafficStart.Count} flowing");
                        Check("No gridlocked traffic", stuck == 0, $"{stuck} stuck >15 s");
                        Check("Traffic stays upright", carsUpright == trafficStart.Count, $"{carsUpright}/{trafficStart.Count} upright");
                        Check("Pedestrians spawned", pedStart.Count >= 15, $"{pedStart.Count} civilians");
                        Check("Pedestrians walk (>3 m in 15 s)", pedsMoved >= pedStart.Count * 0.5f, $"{pedsMoved}/{pedStart.Count} moved");
                        Next();
                    }
                    break;
                // ------------------------------------------------ armed civilians: both sides of the 50/50
                case 12:
                    {
                        var pm = Object.FindAnyObjectByType<SundownCounty.NPC.PedestrianManager>();
                        SundownCounty.NPC.PedestrianAI a = null, b = null;
                        foreach (var p in pm.Active) if (p && p.IsAlive && p.pistol) { if (!a) a = p; else if (!b) { b = p; break; } }
                        if (a && b)
                        {
                            var src = player.gameObject;
                            a.drawWeaponChance = 1f; a.Activate(SundownCounty.NPC.Personality.Aggressive);
                            a.TakeDamage(new SundownCounty.Core.DamageInfo { Amount = 1f, Direction = Vector3.forward, Source = src });
                            b.drawWeaponChance = 0f; b.Activate(SundownCounty.NPC.Personality.Aggressive);
                            b.TakeDamage(new SundownCounty.Core.DamageInfo { Amount = 1f, Direction = Vector3.forward, Source = src });
                            Check("Armed civilian draws pistol (gun branch)", a.IsArmed && a.pistol.activeSelf && a.State == SundownCounty.NPC.PedState.Confront, $"armed={a.IsArmed} pistolVisible={a.pistol.activeSelf} state={a.State}");
                            Check("Unarmed branch squares up with fists", !b.IsArmed && !b.pistol.activeSelf && b.State == SundownCounty.NPC.PedState.Confront, $"armed={b.IsArmed} state={b.State}");
                            a.drawWeaponChance = 0.5f; b.drawWeaponChance = 0.5f;
                            a.Activate(SundownCounty.NPC.Personality.Calm); b.Activate(SundownCounty.NPC.Personality.Calm); // stand down
                        }
                        else Check("Armed civilian test", false, "no civilians with pistol props");
                        Next();
                    }
                    break;
                // ------------------------------------------------ mission 1: doorbell → cutscene
                case 13:
                    player.Teleport(new Vector3(-79.4f, 0.2f, 64.9f), Quaternion.identity);
                    Heal();
                    Next();
                    break;
                case 14:
                    if (Elapsed < 0.6f) Press();
                    else if (Elapsed < 0.7f) Press(UnityEngine.InputSystem.Key.E);
                    else if (Elapsed < 0.8f) Press();
                    else if (Elapsed > 1.3f)
                    {
                        cutscene = SundownCounty.Cinematics.CutsceneDirector.Find("doncul_intro");
                        Check("Doorbell 28 starts Don Culo cutscene", cutscene && cutscene.IsPlaying && !PlayerInputReader.InputEnabled,
                            $"playing={(cutscene ? cutscene.IsPlaying : false)} inputEnabled={PlayerInputReader.InputEnabled}");
                        csStart = (float)EditorApplication.timeSinceStartup - 0.5f;
                        shotChecked = false; Next();
                    }
                    break;
                case 15:
                    if (cutscene && cutscene.IsPlaying && !shotChecked && cutscene.CurrentTime > 10.5f)
                    {
                        shotChecked = true;
                        var s3 = cutscene.shots[2].transform.position;
                        float d = Vector3.Distance(Camera.main.transform.position, s3);
                        Check("Cinemachine cuts to shot 3 at ~10.5 s", cutscene.CurrentShot == 2 && d < 0.8f, $"shot={cutscene.CurrentShot + 1} camDist={d:0.00} m");
                        var bottleShown = cutscene.props.bottleInHand.activeInHierarchy;
                        Check("Don holds the bottle before the throw", bottleShown, $"inHand={bottleShown}");
                    }
                    if (cutscene && cutscene.IsPlaying && cutscene.CurrentTime > 15.3f && !afterThrowChecked)
                    {
                        afterThrowChecked = true;
                        Check("Bottle smashed at 15.1 s", !cutscene.props.bottleInHand.activeInHierarchy && cutscene.props.brokenAftermath.activeInHierarchy, $"t={cutscene.CurrentTime:0.00}");
                    }
                    if (cutscene && !cutscene.IsPlaying)
                    {
                        float dur = (float)EditorApplication.timeSinceStartup - csStart;
                        var ret = cutscene.playerReturnPoint.position;
                        Check("Cutscene ends with the audio (~27.4 s)", dur > 26.5f && dur < 29.5f, $"{dur:0.0} s");
                        Check("Control returns to player outside door 28", PlayerInputReader.InputEnabled && player.enabled && Vector3.Distance(player.transform.position, ret) < 1.5f,
                            $"input={PlayerInputReader.InputEnabled} motor={player.enabled} dist={Vector3.Distance(player.transform.position, ret):0.0}");
                        Next();
                    }
                    break;
                case 16:
                    if (Elapsed > 0.5f)
                    {
                        mission = Object.FindAnyObjectByType<SundownCounty.Missions.Mission_DonCuloIntro>();
                        Check("Mission continues: drive to pet store", mission && mission.Step == 1, $"step={(mission ? mission.Step : -1)}");
                        player.Teleport(SundownCounty.Missions.WorldLocations.Get("pet_store", Vector3.zero) + Vector3.up * 0.1f, Quaternion.identity);
                        Next();
                    }
                    break;
                case 17:
                    if (Elapsed > 0.8f)
                    {
                        Check("Arriving at pet store -> pick up dog", mission.Step == 2, $"step={mission.Step}");
                        player.Teleport(mission.dog.transform.position + new Vector3(0, 0.1f, -1.2f), Quaternion.identity);
                        Next();
                    }
                    break;
                case 18:
                    if (Elapsed < 0.5f) Press();
                    else if (Elapsed < 0.6f) Press(UnityEngine.InputSystem.Key.E);
                    else if (Elapsed < 0.7f) Press();
                    else if (Elapsed > 1.2f)
                    {
                        Check("E takes the dog", mission.Step == 3 && mission.dog.State == SundownCounty.NPC.DogState.Following, $"step={mission.Step} dog={mission.dog.State}");
                        var door = SundownCounty.Missions.WorldLocations.Get("rival_house_door", Vector3.zero);
                        player.Teleport(door + new Vector3(0, 0.1f, -0.5f), Quaternion.identity);
                        mission.dog.WarpTo(door + new Vector3(1.5f, 0, -2f));
                        Next();
                    }
                    break;
                case 19:
                    if (Elapsed < 0.8f) Press();
                    else if (Elapsed < 0.9f) Press(UnityEngine.InputSystem.Key.E);
                    else if (Elapsed < 1.0f) Press();
                    else if (Elapsed > 3.2f)
                    {
                        Check("Dog released at the Perros house -> 3 crew spawn", mission.Step == 5 && mission.Enemies.Count == 3, $"step={mission.Step} enemies={mission.Enemies.Count}");
                        Next();
                    }
                    break;
                case 20: // a real punch (virtual gamepad X) must hurt a crew member
                    Heal();
                    if (Elapsed < 0.1f && mission.Enemies.Count > 0)
                    {
                        target = mission.Enemies[0];
                        Vector3 tp = target.transform.position - target.transform.forward * 0.0f;
                        Vector3 me = tp + (player.transform.position - tp).normalized * 1.0f; me.y = tp.y + 0.05f;
                        player.Teleport(me, Quaternion.LookRotation(Flat(tp - me)));
                        pad ??= InputSystem.AddDevice<Gamepad>("SmokeTestPad");
                        targetHealth = target.Health;
                    }
                    else if (Elapsed > 0.3f && Elapsed < 0.4f) InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    else if (Elapsed > 0.4f && Elapsed < 0.5f) InputSystem.QueueStateEvent(pad, new GamepadState());
                    else if (Elapsed > 1.0f)
                    {
                        Check("Player punch damages a crew member", target && target.Health < targetHealth, $"health {targetHealth:0} -> {(target ? target.Health : -1):0}");
                        foreach (var e in mission.Enemies)
                            if (e && e.IsAlive) e.TakeDamage(new SundownCounty.Core.DamageInfo { Amount = 999f, Direction = Vector3.forward, Source = player.gameObject });
                        Next();
                    }
                    break;
                case 21:
                    Heal();
                    if (Elapsed > 0.6f)
                    {
                        Check("Crew beaten -> return to Don Culo", mission.Step == 6 && mission.EnemiesDefeated == 3, $"step={mission.Step} defeated={mission.EnemiesDefeated}");
                        player.Teleport(SundownCounty.Missions.WorldLocations.Get("doncul_door", Vector3.zero) + new Vector3(0, 0.1f, 1.2f), Quaternion.identity);
                        Next();
                    }
                    break;
                case 22:
                    if (Elapsed > 2.5f)
                    {
                        var wallet = player.GetComponent<SundownCounty.Economy.PlayerWallet>();
                        var mm = SundownCounty.Missions.MissionManager.Instance;
                        Check("Mission passed, Don pays $300", mm && mm.Completed.Contains("doncul_intro") && wallet && wallet.Money == 300, $"completed={(mm ? mm.Completed.Contains("doncul_intro") : false)} money={(wallet ? wallet.Money : -1)}");
                        // Walk up to Sundown Arms.
                        player.Teleport(new Vector3(-2f, 0.2f, -10.6f), Quaternion.Euler(0, 180, 0));
                        Next();
                    }
                    break;
                // ------------------------------------------------ weapons + gun shop
                case 23:
                    if (Elapsed < 0.5f) Press();
                    else if (Elapsed < 0.6f) Press(UnityEngine.InputSystem.Key.E);
                    else if (Elapsed < 0.7f) Press();
                    else if (Elapsed < 0.9f) { }
                    else if (Elapsed < 1.0f) Press(UnityEngine.InputSystem.Key.Digit1);   // buy pistol
                    else if (Elapsed < 1.1f) Press();
                    else if (Elapsed < 1.3f) { }
                    else if (Elapsed < 1.4f) Press(UnityEngine.InputSystem.Key.Escape);   // leave
                    else if (Elapsed < 1.5f) Press();
                    else if (Elapsed > 2.0f)
                    {
                        var wallet = player.GetComponent<SundownCounty.Economy.PlayerWallet>();
                        weapons = player.GetComponent<SundownCounty.Weapons.PlayerWeapons>();
                        var shop = Object.FindAnyObjectByType<SundownCounty.Economy.GunShop>();
                        Check("Gun shop: buy pistol with keys ($300 -> $100)", weapons.IsArmed && weapons.Current.def.id == "pistol" && wallet.Money == 100,
                            $"armed={weapons.IsArmed} money={wallet.Money}");
                        Check("Shop closes and movement returns", shop && !shop.IsOpen && PlayerInputReader.InputEnabled, $"open={(shop ? shop.IsOpen : true)} input={PlayerInputReader.InputEnabled}");
                        // Line up on the parked Caldera GT from 6 m and snap the camera behind.
                        foreach (var v in Object.FindObjectsByType<VehicleController>())
                            if (v.definition && v.definition.displayName == "Caldera GT" && v.GetComponent<SundownCounty.Traffic.TrafficDriver>() == null) car = v;
                        Vector3 cp = car.transform.position;
                        Vector3 stand = cp + new Vector3(0, 0, -7f);
                        player.Teleport(new Vector3(stand.x, 0.2f, stand.z), Quaternion.LookRotation(Flat(cp - stand)));
                        Object.FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>().SnapBehind(player.transform);
                        carHealth = car.Health;
                        Next();
                    }
                    break;
                case 24: // fire 3 shots with the virtual gamepad
                    {
                        float e = Elapsed;
                        bool down = (e > 0.3f && e < 0.35f) || (e > 0.7f && e < 0.75f) || (e > 1.1f && e < 1.15f);
                        InputSystem.QueueStateEvent(pad, down ? new GamepadState().WithButton(GamepadButton.West) : new GamepadState());
                        if (e > 1.8f)
                        {
                            var w = weapons.Current;
                            Check("Pistol fires: ammo used", w.mag == w.def.magSize - 3, $"mag {w.mag}/{w.def.magSize}");
                            Check("Bullets damage the target car", car.Health < carHealth, $"car health {carHealth:0} -> {car.Health:0}");
                            Next();
                        }
                    }
                    break;
                case 25: // reload with R
                    if (Elapsed < 0.1f) Press(UnityEngine.InputSystem.Key.R);
                    else if (Elapsed < 0.2f) Press();
                    else if (Elapsed > 2.0f)
                    {
                        var w = weapons.Current;
                        Check("R reloads from reserve", w.mag == w.def.magSize && w.reserve == w.def.startReserve - 3, $"mag {w.mag}, reserve {w.reserve}");
                        // Into the Sunny Mart, facing the clerk.
                        clerk = Object.FindAnyObjectByType<SundownCounty.Economy.StoreRobbery>();
                        Vector3 cpos = clerk.transform.position;
                        Vector3 stand = new Vector3(4.6f, 0.2f, 16.2f);
                        player.Teleport(stand, Quaternion.LookRotation(Flat(cpos - stand)));
                        Object.FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>().SnapBehind(player.transform);
                        moneyBefore = player.GetComponent<SundownCounty.Economy.PlayerWallet>().Money;
                        Next();
                    }
                    break;
                // ------------------------------------------------ focused traffic soak (60 s, log anything stuck)
                case 95:
                    SundownCounty.Traffic.TrafficDriver.DebugLog = true;
                    if (Elapsed - lastDiag > 10f)
                    {
                        lastDiag = Elapsed;
                        var tm = Object.FindAnyObjectByType<SundownCounty.Traffic.TrafficManager>();
                        int st = 0;
                        foreach (var d in tm.Active) if (d && d.StuckTime > 5f) { st++; Debug.Log("[SmokeTest] STUCK " + d.Diagnose()); }
                        Debug.Log($"[SmokeTest] t={Elapsed:0} active={tm.Active.Count} stuck>5s={st}");
                        if (Elapsed > 60f) { Check("Traffic soak: nothing stuck at 60 s", st == 0, $"{st} stuck"); Finish(); }
                    }
                    break;
                // ------------------------------------------------ focused robbery setup
                case 90:
                    if (Elapsed > 1.5f)
                    {
                        weapons = player.GetComponent<SundownCounty.Weapons.PlayerWeapons>();
                        weapons.Give(weapons.catalog[0]);
                        pad ??= InputSystem.AddDevice<Gamepad>("SmokeTestPad");
                        clerk = Object.FindAnyObjectByType<SundownCounty.Economy.StoreRobbery>();
                        Vector3 st = new Vector3(4.6f, 0.2f, 16.2f);
                        player.Teleport(st, Quaternion.LookRotation(Flat(clerk.transform.position - st)));
                        Object.FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>().SnapBehind(player.transform);
                        moneyBefore = player.GetComponent<SundownCounty.Economy.PlayerWallet>().Money;
                        step = 26; stepStart = (float)EditorApplication.timeSinceStartup; lastDiag = 0;
                    }
                    break;
                // ------------------------------------------------ Sunny Mart robbery (hold aim on the clerk)
                case 26:
                    {
                        Heal();
                        Vector3 head = clerk.transform.position + Vector3.up * 1.6f;
                        player.transform.rotation = Quaternion.LookRotation(Flat(head - player.transform.position));
                        Object.FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>().AimAt(head);
                        InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f });
                        if (Elapsed - lastDiag > 1f) { lastDiag = Elapsed; Debug.Log($"[SmokeTest] t={Elapsed:0.0} clerk {clerk.Diagnose()} drops={clerk.DropsGiven}"); }
                        if (Elapsed > 0.6f && Elapsed < 0.7f && clerk.State == SundownCounty.Economy.ClerkState.Idle)
                            Object.FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>().SnapBehind(player.transform);
                        if (clerk.State == SundownCounty.Economy.ClerkState.Emptied || Elapsed > 12f)
                        {
                            InputSystem.QueueStateEvent(pad, new GamepadState());
                            Check("Aiming at the clerk robs the store (6 cash drops)", clerk.DropsGiven == 6 && clerk.State == SundownCounty.Economy.ClerkState.Emptied,
                                $"drops={clerk.DropsGiven} state={clerk.State} after {Elapsed:0.0}s");
                            player.Teleport(new Vector3(7.0f, 0.2f, 16.7f), Quaternion.identity);
                            Next();
                        }
                    }
                    break;
                case 27:
                    if (Elapsed > 1.0f)
                    {
                        int now = player.GetComponent<SundownCounty.Economy.PlayerWallet>().Money;
                        Check("Walking over the cash collects it", now >= moneyBefore + 6 * 45, $"${moneyBefore} -> ${now}");
                        if (SessionState.GetString("Sundown.SmokeTest.Focus", "") == "robbery") { Check("No errors/exceptions during play", errors.Count == 0, errors.Count == 0 ? "clean log" : errors[0]); Finish(); break; }
                        // Turn the wanted system on and report the robbery like the clerk would.
                        var ws = Object.FindAnyObjectByType<SundownCounty.Police.WantedSystem>(); // (Instance is null while disabled)
                        ws.enabled = true; ws.Clear();
                        SundownCounty.Core.GameEvents.RaiseCrime(SundownCounty.Core.CrimeType.Robbery, player.transform.position, player.gameObject);
                        Next();
                    }
                    break;
                case 28:
                    Heal();
                    if (Elapsed > 4f)
                    {
                        var ws = SundownCounty.Police.WantedSystem.Instance;
                        Check("Robbery reported -> 2 stars", ws.Stars == 2, $"stars={ws.Stars}");
                        Next();
                    }
                    break;
                case 29:
                    Heal();
                    {
                        var pm = Object.FindAnyObjectByType<SundownCounty.Police.PoliceManager>();
                        if (pm.Units.Count > 0 || Elapsed > 12f)
                        {
                            Check("Police units respond to 2 stars", pm.Units.Count > 0, $"units={pm.Units.Count} after {Elapsed:0.0}s");
                            Check("No errors/exceptions during play", errors.Count == 0, errors.Count == 0 ? "clean log" : errors[0]);
                            Finish();
                        }
                    }
                    break;
                // ------------------------------------------------ focused police test
                case 80:
                    if (Elapsed > 1.5f)
                    {
                        var wallet = player.GetComponent<SundownCounty.Economy.PlayerWallet>();
                        wallet.Set(500);
                        SundownCounty.Core.GameEvents.RaiseCrime(SundownCounty.Core.CrimeType.Robbery, player.transform.position, player.gameObject);
                        polMinDist = float.MaxValue; polDamaged = false; healthMark = player.GetComponent<PlayerHealth>().Health;
                        step = 81; stepStart = (float)EditorApplication.timeSinceStartup;
                    }
                    break;
                case 81:
                    if (Elapsed > 4f)
                    {
                        var ws = SundownCounty.Police.WantedSystem.Instance;
                        Check("Crime report -> 2 stars", ws.Stars == 2, $"stars={ws.Stars}");
                        Next();
                    }
                    break;
                case 82: // police drive in and engage (stand still, unarmed, at 2 stars they shoot)
                    {
                        var pm = Object.FindAnyObjectByType<SundownCounty.Police.PoliceManager>();
                        var ph = player.GetComponent<PlayerHealth>();
                        foreach (var u in pm.Units) if (u) polMinDist = Mathf.Min(polMinDist, Vector3.Distance(u.transform.position, player.transform.position));
                        bool deployed = false; foreach (var u in pm.Units) if (u && u.Deployed) deployed = true;
                        if (ph.Health < healthMark - 0.1f) polDamaged = true;
                        if (ph.Health < 40f) ph.Heal(100f);
                        if (Elapsed - lastDiag > 5f) { lastDiag = Elapsed; Debug.Log($"[SmokeTest] t={Elapsed:0} stars={SundownCounty.Police.WantedSystem.Instance.Stars} units={pm.Units.Count} spawnFail={pm.LastSpawnFail}"); foreach (var uu in pm.Units) if (uu) Debug.Log("[SmokeTest]   " + uu.Diagnose()); }
                        if ((deployed && polDamaged) || Elapsed > 60f)
                        {
                            Check("Police cruisers spawn and drive in (park on the nearest street)", pm.Units.Count > 0 && polMinDist < 45f, $"units={pm.Units.Count} closest={polMinDist:0} m");
                            Check("Officers deploy and open fire at 2 stars", deployed && polDamaged, $"deployed={deployed} playerHit={polDamaged} after {Elapsed:0}s");
                            // Run for it: far corner of the beach, out of sight.
                            ph.Heal(100f);
                            player.Teleport(new Vector3(118f, 0.2f, 120f), Quaternion.identity);
                            Next();
                        }
                    }
                    break;
                case 83:
                    {
                        var ws = SundownCounty.Police.WantedSystem.Instance;
                        player.GetComponent<PlayerHealth>().Heal(100f);
                        if (Elapsed - lastDiag > 5f) { lastDiag = Elapsed; Debug.Log($"[SmokeTest] escape t={Elapsed:0} stars={ws.Stars} seen={ws.PlayerSeen} tss={ws.TimeSinceSeen:0.0} lastKnown=({ws.LastKnownPosition.x:0},{ws.LastKnownPosition.z:0}) player=({player.transform.position.x:0},{player.transform.position.z:0}) radius={ws.SearchRadius:0}"); }
                        if (ws.Stars == 0 || Elapsed > 45f)
                        {
                            Check("Escaping out of sight clears the stars", ws.Stars == 0, $"stars={ws.Stars} after {Elapsed:0}s (escape time {ws.EscapeTime:0}s)");
                            // Bust test: 1 star, unarmed, an officer right next to you.
                            weapons = player.GetComponent<SundownCounty.Weapons.PlayerWeapons>(); weapons.Holster();
                            ws.SetStars(1, player.transform.position);
                            var pm = Object.FindAnyObjectByType<SundownCounty.Police.PoliceManager>();
                            var offPrefab = pm.cruiserPrefab.GetComponent<SundownCounty.Police.PoliceUnit>().officerPrefab;
                            Vector3 near = player.transform.position + new Vector3(1.2f, 0, 0);
                            if (UnityEngine.AI.NavMesh.SamplePosition(near, out var nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) near = nh.position;
                            var o = Object.Instantiate(offPrefab, near, Quaternion.identity).GetComponent<SundownCounty.Police.PoliceOfficer>();
                            o.Activate(player.transform, null);
                            busted = false;
                            SundownCounty.Core.GameEvents.PlayerBusted += OnBustedTest;
                            Next();
                        }
                    }
                    break;
                case 84:
                    if (busted || Elapsed > 12f)
                    {
                        SundownCounty.Core.GameEvents.PlayerBusted -= OnBustedTest;
                        var ws = SundownCounty.Police.WantedSystem.Instance;
                        var wallet = player.GetComponent<SundownCounty.Economy.PlayerWallet>();
                        float dStation = Vector3.Distance(player.transform.position, ws.stationRespawn.position);
                        Check("1-star arrest -> BUSTED (fine, released at sheriff, stars cleared)", busted && ws.Stars == 0 && wallet.Money == 400 && dStation < 2f,
                            $"busted={busted} stars={ws.Stars} money={wallet.Money} distToStation={dStation:0.0}");
                        Check("No errors/exceptions during play", errors.Count == 0, errors.Count == 0 ? "clean log" : errors[0]);
                        Finish();
                    }
                    break;
            }
            if ((float)EditorApplication.timeSinceStartup - startTime > 300f) { Check("Timeout", false, $"test took > 260 s (stuck at step {step})"); Finish(); }
        }

        static SundownCounty.Cinematics.CutsceneDirector cutscene;
        static SundownCounty.Missions.Mission_DonCuloIntro mission;
        static SundownCounty.Combat.EnemyBrawler target;
        static float csStart, targetHealth;
        static bool shotChecked, afterThrowChecked;
        static Gamepad pad;
        static SundownCounty.Weapons.PlayerWeapons weapons;
        static float carHealth;
        static SundownCounty.Economy.StoreRobbery clerk;
        static int moneyBefore;
        static float lastDiag, polMinDist, healthMark;
        static bool polDamaged, busted;
        static void OnBustedTest(GameObject p) => busted = true;

        static void Heal() { var h = player ? player.GetComponent<PlayerHealth>() : null; if (h) h.Heal(1000f); }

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
            if (pad != null) { InputSystem.RemoveDevice(pad); pad = null; }
            EditorApplication.ExitPlaymode();
            if (Application.isBatchMode) EditorApplication.Exit(failed ? 1 : 0);
        }
    }
}
