using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>main.County: the desktop open-world game. Boot drives it: key events first, then Frame(dt).</summary>
    public sealed partial class County
    {
        public static readonly (string label, int cost)[] stock =
        {
            ("Pistol rounds   +48     $45", 45), ("Rifle rounds   +90     $90", 90),
            ("Rockets   +3     $120", 120), ("Protective vest + first aid     $100", 100),
            ("Pump shotgun +12 shells     $260", 260), ("Shotgun shells   +16     $55", 55),
        };

        public readonly string cache; public readonly bool offscreen;
        public readonly PyRandom rng;
        public readonly World world; public double clock, titleClock;
        public float px, py, pz, yaw, camYaw, camPitch; public Vector3 eye; public float cameraIdle;
        public readonly ChaseCamera rig; public readonly Pointer pointer;
        public Vehicle car; public float velocityY, walkPhase, moving;
        public readonly VehicleEntry entry; public PlayerFall down; public float aimBlend;
        public bool grounded = true, aiming, attackDown, aimDown;
        public bool ownsVest, vestOn, ownsShotgun;
        public string subtitle = ""; public double subtitleUntil;
        public float health = 100, armor; public int cash = 450; public List<int> completed = new List<int>();
        public string mode = "title", backMode = "title"; public int wheelSelected = 1;
        public readonly float[] wheelVector = { 0, 0 }; public bool wheelKey;
        public Vector2 manualGps = World.PHONE; public string prompt = "", toast = ""; public float toastTime;
        public float damageFlash, shake, invuln, respawnTime;
        float streamTimer, saveTimer; public double accumulator;
        public Vector2 danger = World.SPAWN; public string storeMessage = ""; string lastMode;
        public readonly Wanted wanted; List<(GameObject pivot, float t, string kind)> fallenProps = new List<(GameObject, float, string)>();
        public readonly Provisions provisions; public readonly Wardrobe wardrobe;
        public readonly CountyRenderer renderer; public readonly CityView city; public readonly Sound audio;
        public readonly Combat combat; public readonly Population population; public readonly Missions missions;
        public HumanView player; public readonly Safehouse home;
        public readonly List<Market> markets = new List<Market>(); public Market market; public readonly Armory armory;
        public readonly Beach beach; public readonly WalletDrops loot; public readonly Pier pier;
        public readonly GameObject marker, gate;
        public readonly HUD hud; public readonly Display display;
        /// <summary>Ursina's camera.fov (horizontal degrees at the 16:9 reference).</summary>
        public float fov = 76;
        public Vector3? previousFoot;
        public Camera cam => renderer.cam;

        public County(Transform parent, string cache, bool low = false, bool offscreen = false, bool muted = false)
        {
            this.cache = cache; this.offscreen = offscreen;
            rng = new PyRandom(69420);
            world = new World(); clock = 0; titleClock = 0;
            px = World.SPAWN.x; pz = World.SPAWN.y; py = world.Ground(px, pz);
            yaw = camYaw = -6; camPitch = -10.2f;
            eye = new Vector3(px, 3, pz - 5); cameraIdle = 0;
            rig = new ChaseCamera(); pointer = new Pointer();
            entry = new VehicleEntry(this);
            wanted = new Wanted();
            provisions = new Provisions(this); wardrobe = new Wardrobe(this);
            renderer = new CountyRenderer(parent,
                Resources.Load<Shader>("Shaders/Surface"), Resources.Load<Shader>("Shaders/Sky"),
                Resources.Load<Shader>("Shaders/Water"), Resources.Load<Shader>("Shaders/Post"),
                Resources.Load<Texture2D>("Textures/materials")) { low = low };
            city = new CityView(world, renderer.root);
            renderer.BakeLights(world, city.emitters);
            audio = new Sound(parent, muted);
            combat = new Combat(this); population = new Population(this); missions = new Missions(this);
            player = new HumanView(renderer.root, 0, "player");
            home = new Safehouse(this);
            population.Seed(); city.StreamProps(World.SPAWN.x, World.SPAWN.y);
            foreach (var site in Sites.MARKETS) markets.Add(new Market(this, site));
            market = markets[0]; armory = new Armory(this);
            beach = new Beach(this); loot = new WalletDrops(this); pier = new Pier(this);
            Load();
            player.Pose(px, py, pz, yaw, 0, 0, slot: combat.slot);
            marker = MakeMarker(); gate = MakeGate();
            marker.Hide(); gate.Hide();
            hud = new HUD(this); display = new Display(this); SyncMouse();
            fov = 76;
            CameraFrame(1 / 60f, true); hud.Draw(0, true);
        }

        public Vector2 pos => car != null ? new Vector2(car.x, car.z) : new Vector2(px, pz);
        public Vector3 BodyPoint => car != null ? new Vector3(car.x, car.y + 1.12f, car.z) : new Vector3(px, py + 1.28f, pz);

        public Vector2? Destination
        {
            get
            {
                var run = missions.heist;
                if (run != null && run.MissingCar) return new Vector2(run.car.x, run.car.z);
                return missions.active != null ? missions.target : manualGps;
            }
        }

        public Market LocalMarket()
        {
            var p = pos;
            foreach (var m in markets) if (m.site.Inside(p.x, p.y)) return m;
            return null;
        }

        public string RoomMusic()
        {
            if (car != null || !(mode == "play" || mode == "shop" || mode == "groceries" || mode == "clothing")) return null;
            if (armory.Inside()) return "store_country";
            if (wardrobe.Inside()) return "store_lounge";
            if (LocalMarket() != null) return "store_pop";
            return null;
        }

        public void Notice(string msg, float seconds = 2) { toast = msg; toastTime = seconds; }

        public float Say(Pedestrian person, string clip)
        {
            var (line, speaker) = VoiceLines.LINES[clip];
            float duration = audio.Speak(clip);
            person.speech = clip; person.speechStart = clock;
            subtitle = $"{speaker}   “{line}”";
            subtitleUntil = clock + Math.Max(1.45, duration + .18);
            return duration;
        }

        public void WearVest(bool worn) { vestOn = ownsVest && worn; player.SetVest(vestOn); }

        public string SavePath => Path.Combine(cache, "campaign.json");

        public void Load()
        {
            try
            {
                if (!File.Exists(SavePath)) return;
                var p = Json.Parse(File.ReadAllText(SavePath, System.Text.Encoding.UTF8));
                Safehouse.Apply(this, Safehouse.Decode(p));
            }
            catch (Exception e) when (e is IOException || e is KeyNotFoundException || e is FormatException || e is InvalidCastException || e is UnauthorizedAccessException) { }
        }

        public void Save()
        {
            try { Safehouse.AtomicJson(SavePath, Safehouse.State(this)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Notice("Save unavailable  /  check the user data folder", 3); }
        }

        public void Quit()
        {
            if (missions.dogJob != null) missions.dogJob.take.Stop();
            Save(); audio.Stop();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        GameObject MakeMarker()
        {
            var m = new Batch();
            for (int k = 0; k < 20; k++)
            {
                double a = k * Math.PI * 2 / 20, b = a + .19;
                m.Tube(new Vector3((float)(Math.Sin(a) * 2.0), .11f, (float)(Math.Cos(a) * 2.0)), new Vector3((float)(Math.Sin(b) * 2.0), .11f, (float)(Math.Cos(b) * 2.0)), .065f, .065f, "8affe1", Mat.NEON, 5, false);
            }
            m.Tube(new Vector3(0, 2.05f, 0), new Vector3(0, 2.68f, 0), .035f, .34f, "ffd095", Mat.NEON, 4);
            m.Tube(new Vector3(0, 2.68f, 0), new Vector3(0, 3.00f, 0), .34f, .025f, "ffe8b4", Mat.NEON, 4);
            return Geo.Spawn(m, "destination beacon", renderer.root);
        }

        GameObject MakeGate()
        {
            var m = new Batch();
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 5.8f;
                m.Tube(new Vector3(x, .1f, 0), new Vector3(x, 3.8f, 0), .11f, .10f, "85ffcf", Mat.NEON, 6);
                m.Tube(new Vector3(x, 3.78f, 0), new Vector3(x - side * 1.15f, 4.81f, 0), .10f, .10f, "a4ffe7", Mat.NEON, 6);
                m.Box(x, .17f, 0, .67f, .34f, .67f, "60958a");
            }
            for (int i = -5; i < 6; i++) m.Flat(i, .14f, 0, .50f, .37f, "c7ffe4", Mat.NEON);
            return Geo.Spawn(m, "race gate", renderer.root);
        }

        public void SyncMouse()
        {
            attackDown = false; aimDown = mode == "play" && Keys.Held("right mouse") != 0; aiming = false;
            pointer.Reset();
            display?.Capture();
            if (hud != null) hud.acc = 1;
        }

        public void SetMode(string mode)
        {
            string previous = this.mode;
            if (previous == "clothing" && mode != "clothing") wardrobe.ClosePreview();
            this.mode = mode; if (hud != null) hud.selection = 0; SyncMouse();
            if (previous == "clothing" && mode == "play") { rig.anchor = null; CameraFrame(0, true); }
        }

        public bool Sight(Vector3 origin, float reach)
        {
            var end = BodyPoint; float d = Vector3.Distance(origin, end);
            if (d > reach) return false;
            if (d < .08f) return true;
            var v = (end - origin) / d;
            return world.Trace(origin, v, d) >= d - .35f;
        }

        public void Alarm(float x, float z, float value, string kind = "assault", object subject = null, bool direct = false)
        {
            if (kind == "assault" && subject is Pedestrian s && s.role == "house_rival") return;
            danger = new Vector2(x, z); wanted.Incident(this, x, z, value, kind, subject, direct);
            foreach (var p in population.peds)
                if (p != subject && p.role != "guard" && p.role != "officer" && p.role != "cashier" && p.role != "dealer" && Dist(p.x, p.z, x, z) < 36)
                {
                    if (kind != "noise" && kind != "blast" && p.fighting) continue;
                    p.Flee(x, z, 4.5f, kind == "noise" || kind == "blast");
                }
        }

        public void BreakProp(int i, float vx, float vz)
        {
            if (world.broken.Contains(i)) return;
            world.broken.Add(i); var p = world.props[i];
            city.visibleProps.TryGetValue(i, out var node); city.visibleProps.Remove(i);
            if (p.kind == "lamp" || p.kind == "bench")
            {
                if (node == null) node = city.SpawnProp(i, renderer.root);
                var pivot = Geo.Node("falling " + p.kind, renderer.root); pivot.SetPos(node.GetPos());
                pivot.SetH(-Heading(vx, vz)); node.transform.SetParent(pivot.transform, true); node.SetQuat(node.transform.localRotation);
                fallenProps.Add((pivot, 0f, p.kind));
            }
            else if (node != null) node.Remove();
            for (int k = 0; k < 7; k++)
            {
                float a = vx * .21f + rng.UniformF(-2, 2), b = rng.UniformF(1, 4), c = vz * .21f + rng.UniformF(-2, 2);
                combat.Spark(new Vector3(p.x, world.Ground(p.x, p.z) + .7f, p.z), new Vector3(a, b, c), "a18c83", rng.UniformF(.15, .37), .65f, "debris");
            }
            if (Dist(new Vector2(p.x, p.z), pos) < 15) audio.Play("impact", .36f);
        }

        void TickFallen(float dt)
        {
            var active = new List<(GameObject, float, string)>();
            foreach (var (pivot, t0, kind) in fallenProps)
            {
                float t = t0 + dt;
                if (t >= 13) { pivot.Remove(); continue; }
                float u = Mathf.Min(1, t / (kind == "lamp" ? .69f : .42f));
                float bounce = u < 1 ? 0 : (float)(7 * Math.Exp(-6 * (t - .7)) * Math.Sin(Math.Max(0, t - .7) * 18));
                pivot.SetP(-Mathf.Min(89, u * u * 90) + bounce);
                active.Add((pivot, t, kind));
            }
            fallenProps = active;
        }

        public void Impact(float x, float y, float z)
        {
            if (Dist(new Vector2(x, z), pos) < 40) { combat.Burst(new Vector3(x, y, z)); audio.Play("impact", .42f); }
        }

        public void BlowCar(Vehicle c, bool credit = false)
        {
            if (c.dead) return;
            c.dead = true; c.deadTime = 0; c.hp = 0; c.occupied = false;
            bool wasPlayer = c == car;
            if (wasPlayer) LeaveCar(true);
            c.role = "wreck"; c.vx = c.vz = c.speed = 0;
            c.view.lamps.Hide(); c.view.node.SetR(7); c.view.node.SetColorScale(.33f, .31f, .36f, 1);
            combat.Explode(new Vector3(c.x, c.y + .76f, c.z), 7.0f, credit, c);
            if (wasPlayer) Notice("Vehicle destroyed", 2.4f);
        }

        public void SinkCar(Vehicle c)
        {
            if (c.dead) return;
            c.dead = true; c.deadTime = 0; c.hp = 0; c.occupied = false; c.role = "wreck";
            if (c == car) { LeaveCar(true); Notice("Vehicle submerged  /  swim to shore", 3); }
            c.view.node.SetY(-1.6f);
        }

        public void Hurt(float amount)
        {
            if (respawnTime > 0 || invuln > 0) return;
            float absorbed = vestOn ? Mathf.Min(armor, amount * .72f) : 0;
            armor -= absorbed; health = Mathf.Max(0, health - (amount - absorbed));
            damageFlash = Mathf.Min(1, .25f + amount * .022f); shake = Mathf.Max(shake, Mathf.Min(.34f, amount * .015f));
            if (health <= 0)
            {
                entry.Cancel();
                respawnTime = 1.9f; attackDown = false; aimDown = false;
            }
        }

        public void ResetActions()
        {
            pier.Leave(); provisions.Stow(); combat.CancelPunch();
            entry.Cancel();
            if (down != null) { down.Remove(); down = null; }
            aimDown = aiming = attackDown = false;
            combat.poseTime = 0; combat.recoil = 0;
            aimBlend = moving = 0;
        }

        void Respawn()
        {
            // The original left respawn_time at -1/60 here, which silently disabled punches, pickups, the pier wheel and
            // every "not respawning" check until a mission retry or tape load. The timer is cleared instead.
            respawnTime = 0;
            ResetActions();
            if (car != null) LeaveCar(true);
            px = World.SPAWN.x; pz = World.SPAWN.y; py = 0; velocityY = 0; health = 100;
            if (vestOn) armor = 15;
            cash = Math.Max(0, cash - 60); wanted.Reset(); invuln = 3.0f;
            yaw = camYaw = -6; camPitch = -10;
            if (population.starter.dead)
            {
                population.starter.special = false;
                population.starter = population.Car("coupe", 294.25f, -92.9f, 0, "parked", "ed826d");
                population.starter.occupied = false; population.starter.special = true;
            }
            if (missions.active != null) missions.End(false, "County medical picked you up.");
            Notice("Miramar clinic  /  $60", 3); Save();
            grounded = true; player.node.Show(); rig.anchor = null;
        }

        public Vehicle NearestCar() => entry.Nearest();
        public bool EnterCar(Vehicle c) => entry.Start(c);

        public void FinishEntry(Vehicle c)
        {
            c.occupied = true; c.role = "player"; car = c; player.node.Hide();
            c.view.Update(c, (float)clock);
            velocityY = aimBlend = moving = 0; cameraIdle = .8f;
            aiming = aimDown = attackDown = false;
            Notice(c.name, 2); MakePrompt();
        }

        static readonly (float a, float b)[] Exits = { (-2.05f, 0), (2.05f, 0), (0, -3.1f), (0, 3.1f), (-3.2f, 1.7f) };

        public void LeaveCar(bool force = false)
        {
            var c = car;
            if (c == null) return;
            if (!force && Mathf.Abs(c.speed) > 12) { Notice("Slow below 43 km/h to exit", 1.7f); return; }
            var w = world; float x = 0, z = 0; bool found = false;
            foreach (var (a, b) in Exits)
            {
                var pt = c.WorldPoint(a, b); x = pt.x; z = pt.y;
                if (w.Wall(x, z, .42f, c.y + .3f) || w.FirstProp(x, z, .48f) >= 0) continue;
                bool blocked = false;
                foreach (var other in population.cars)
                    if (other != c && Mathf.Abs(other.y - c.y) < 1.45f && other.Overlaps(x, z, .35f)) { blocked = true; break; }
                if (blocked) continue;
                found = true; break;
            }
            if (!found)
            {
                if (!force) { Notice("Door blocked  /  move the car", 1.6f); return; }
                x = c.x; z = c.z;
            }
            px = x; pz = z; py = Mathf.Max(w.Ground(x, z), c.y);
            velocityY = 0; car = null; yaw = c.yaw;
            grounded = true;
            c.occupied = false;
            if (!c.dead) c.role = "parked";
            c.view.Update(c, (float)clock);
            CameraMask(c.view.node, true);
            player.node.Show(); player.Pose(px, py, pz, yaw, walkPhase, 0, slot: combat.slot);
        }

        public void Interact()
        {
            var p = pos;
            if (missions.InteractDoor28()) return;
            if (pier.Interact()) return;
            if (missions.heist != null && missions.heist.Interact()) return;
            var m = LocalMarket();
            if (m != null && m.AtCounter()) { provisions.Open(m); return; }
            if (wardrobe.AtCounter()) { wardrobe.Open(); return; }
            if (car == null && Dist(p, World.HOME_DESK) < 3.65f) { home.message = ""; SetMode("safehouse"); }
            else if (Dist(p, World.HOME_DOOR) < 5) Notice("Salt House  /  walk in to the tape desk", 2);
            else if (armory.AtCounter()) armory.Open();
            else if (Dist(p, World.GARAGE) < 10)
            {
                if (car != null)
                {
                    if (cash < 65) Notice("Repair costs $65", 2);
                    else { cash -= 65; car.hp = car.maxHp; car.view.SetWear(0); Notice("Bodywork restored  /  $65", 2); Save(); }
                }
                else Notice("Bring a car for repairs  /  $65", 2);
            }
            else if (Dist(p, World.PHONE) < 8)
            {
                if (missions.active == null) SetMode("dispatch");
                else Notice("Current contract in progress", 2);
            }
        }

        public void Buy(int i)
        {
            if (mode != "shop" || !armory.AtCounter() || armory.angry || armory.dealer.dead) return;
            int cost = stock[i].cost;
            if (i == 4 && ownsShotgun) { storeMessage = "You already own the pump shotgun"; return; }
            if (i == 5 && !ownsShotgun) { storeMessage = "Buy the shotgun first"; return; }
            if (cash < cost) { storeMessage = "Insufficient cash"; return; }
            if (i == 4)
            {
                ownsShotgun = true; combat.Choose(4);
                combat.ammo[4] = Math.Min(Combat.MAX_AMMO[4], combat.ammo[4] + 12);
            }
            else if (i == 3)
            {
                if (ownsVest && health >= 100 && armor >= 100)
                {
                    WearVest(true); storeMessage = "Vest equipped. Health and armor are full."; Save(); return;
                }
                ownsVest = true; WearVest(true); health = armor = 100;
            }
            else
            {
                var (slot, amount) = i == 0 ? (1, 48) : i == 1 ? (2, 90) : i == 2 ? (3, 3) : (4, 16);
                if (combat.ammo[slot] >= Combat.MAX_AMMO[slot]) { storeMessage = "Already fully stocked"; return; }
                combat.ammo[slot] = Math.Min(Combat.MAX_AMMO[slot], combat.ammo[slot] + amount);
            }
            cash -= cost; audio.Play("chime", .3f); storeMessage = "Purchased  /  $" + cash + " remaining"; Save();
        }

        public List<(string label, string action)> PauseOptions()
        {
            var result = new List<(string, string)> { (car != null ? "Resume driving" : "Resume play", "resume"), ("Field guide", "help"), ("County atlas", "map") };
            result.Add((display.wanted ? "Return to window    F11" : "Enter fullscreen    F11", "fullscreen"));
            if (missions.active != null) result.Add(("Abandon current contract", "abandon"));
            result.Add(("Save and quit", "quit"));
            return result;
        }

        public void Action(string action)
        {
            if (action.StartsWith("grocer_")) provisions.Buy(int.Parse(action.Split('_')[1]));
            else if (action.StartsWith("wear_")) wardrobe.Buy(int.Parse(action.Split('_')[1]));
            else if (action == "outfit_prev" || action == "outfit_next") wardrobe.Tab(action == "outfit_next" ? 1 : -1);
            else if (action == "home_save") home.Save();
            else if (action == "home_load") home.Load();
            else if (action == "board") hud.selection = PyMod(hud.selection + 5, Missions.JOBS.Length);
            else if (action.StartsWith("tune_"))
                missions.heist.Tune(action == "tune_left" ? "left arrow" : action == "tune_right" ? "right arrow" : "enter");
            else if (action == "start")
            {
                SetMode("play"); CameraFrame(0, true);
                Notice("F  Take the Caldera     •     E  Call dispatch", 4);
            }
            else if (action == "fullscreen") display.Toggle();
            else if (action == "resume") SetMode("play");
            else if (action == "help") { backMode = mode; SetMode("help"); }
            else if (action == "back") SetMode(backMode);
            else if (action == "map") { backMode = mode; SetMode("map"); }
            else if (action == "abandon") missions.Cancel();
            else if (action == "quit") Quit();
            else if (action.StartsWith("job")) { missions.Start(int.Parse(action.Substring(3))); SyncMouse(); }
            else if (action.StartsWith("buy")) Buy(int.Parse(action.Substring(3)));
            else if (action == "result_primary")
            {
                if (missions.success) SetMode("play");
                else
                {
                    int index = missions.last;
                    ResetActions();
                    wanted.Reset(); health = 100; invuln = 2; respawnTime = 0;
                    if (car != null) LeaveCar(true);
                    px = World.SPAWN.x; pz = World.SPAWN.y; py = 0;
                    missions.Start(index); SyncMouse();
                }
            }
            hud.acc = 1;
        }

        static readonly string[] Digits = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };

        public void Input(string key)
        {
            if (key.EndsWith(" hold")) return;
            bool alt = Keys.AnyHeld("alt", "left alt", "right alt");
            if (key == "f11" || key == "alt+enter" || key == "alt-enter" || (key == "enter" && alt)) { display.Toggle(); return; }
            if (key == "tab" && alt) return;
            var job = missions.dogJob;
            if (mode == "play" && job != null && job.encounter != null && job.encounter.watching && (key == "right mouse down" || key == "left mouse down"))
            {
                job.encounter.watching = false;
                CameraFrame(0, true);
            }
            if (mode == "cinematic")
            {
                if (key == "escape")
                {
                    job = missions.dogJob; job.manualPause = !job.manualPause;
                    job.take.SetPaused(job.manualPause || !display.focused); hud.acc = 1;
                }
                return;
            }
            if (key == "left mouse up") { attackDown = false; return; }
            if (key == "right mouse up") { aimDown = false; return; }
            if (mode == "wheel")
            {
                int count = Combat.WEAPONS.Length;
                if (key == "tab up" || key == "escape")
                {
                    if (key == "tab up") combat.Choose(wheelSelected);
                    SetMode("play"); return;
                }
                if (key.Length == 1 && key[0] >= '1' && key[0] <= '0' + count) { wheelSelected = int.Parse(key) - 1; wheelKey = true; }
                else if (key == "scroll up" || key == "scroll down" || key == "right arrow" || key == "left arrow")
                {
                    wheelSelected = PyMod(wheelSelected + (key == "scroll up" || key == "right arrow" ? 1 : -1), count); wheelKey = true;
                }
                hud.acc = 1;
                return;
            }
            if (mode != "play")
            {
                string m = mode;
                if (key == "left mouse down" && !offscreen)
                {
                    var ptr = Keys.Pointer();
                    var hp = display.HudPoint(ptr.x, ptr.y);
                    string a = hud.ActionAt(hp.x, hp.y);
                    if (a != null) Action(a);
                    return;
                }
                if ((m == "groceries" || m == "shop") && key == "right mouse down") { SetMode("play"); Input("right mouse down"); return; }
                if (m == "groceries" || m == "clothing")
                {
                    bool clothing = m == "clothing"; int count = clothing ? Outfits.CATALOG[wardrobe.page].Length : Provisions.GOODS.Length;
                    if (key == "escape") SetMode("play");
                    else if (clothing && (key == "left arrow" || key == "right arrow" || key == "a" || key == "d"))
                        wardrobe.Tab(key == "right arrow" || key == "d" ? 1 : -1);
                    else if (key == "up arrow" || key == "down arrow" || key == "w" || key == "s")
                    {
                        hud.selection = PyMod(hud.selection + (key == "down arrow" || key == "s" ? 1 : -1), count);
                        if (clothing) wardrobe.ShowPreview();
                    }
                    else if (key == "enter" || (key.Length == 1 && key[0] >= '1' && key[0] < '1' + count))
                    {
                        int i = key == "enter" ? hud.selection : int.Parse(key) - 1;
                        Action((clothing ? "wear_" : "grocer_") + i);
                    }
                    hud.acc = 1; return;
                }
                if (m == "title")
                {
                    if (key == "enter" || key == "space") Action("start");
                    else if (key == "l" && File.Exists(home.path)) Action("home_load");
                    else if (key == "h" || key == "f1") Action("help");
                    else if (key == "escape") Quit();
                }
                else if (m == "help")
                {
                    if (key == "escape" || key == "enter" || key == "f1") Action("back");
                }
                else if (m == "map")
                {
                    if (key == "m" || key == "escape") SetMode(backMode);
                    else if (key.Length == 1 && "1234567890".Contains(key))
                    {
                        var places = new List<Vector2> { World.PHONE, World.SHOP, World.GARAGE, World.HOME_DOOR, CornerStore.DOOR, Pier.GATE, Sites.BOUTIQUE.Door };
                        for (int k = 1; k < Sites.MARKETS.Length; k++) places.Add(Sites.MARKETS[k].Door);
                        manualGps = places[PyMod(int.Parse(key) - 1, 10)]; hud.acc = 1;
                    }
                }
                else if (m == "result")
                {
                    if (key == "enter") Action("result_primary");
                    if (key == "escape") Action("resume");
                }
                else if (m == "tuner") missions.heist.Tune(key);
                else if (m == "pause" || m == "dispatch" || m == "shop" || m == "safehouse")
                {
                    List<(string label, string action)> options;
                    if (m == "pause") options = PauseOptions();
                    else if (m == "safehouse") options = home.Options();
                    else if (m == "dispatch") { options = new List<(string, string)>(); for (int i = 0; i < Missions.JOBS.Length; i++) options.Add(("", "job" + i)); }
                    else { options = new List<(string, string)>(); for (int i = 0; i < stock.Length; i++) options.Add(("", "buy" + i)); }
                    if (m == "dispatch" && (key == "left arrow" || key == "right arrow" || key == "a" || key == "d")) { Action("board"); return; }
                    if (m == "dispatch" && Array.IndexOf(Digits, key) >= 0) { Action(options[PyMod(int.Parse(key) - 1, 10)].action); return; }
                    if (key == "escape") SetMode("play");
                    else if (key == "up arrow" || key == "w" || key == "down arrow" || key == "s")
                        hud.selection = PyMod(hud.selection + (key == "down arrow" || key == "s" ? 1 : -1), options.Count);
                    else if (key == "enter") Action(options[hud.selection].action);
                    else if (key.Length == 1 && key[0] >= '1' && key[0] <= '6' && int.Parse(key) <= options.Count) Action(options[int.Parse(key) - 1].action);
                }
                hud.acc = 1; return;
            }
            if (respawnTime > 0) return;
            if (key == "escape") SetMode("pause");
            else if (key == "c")
            {
                camYaw = car != null ? car.yaw : yaw; camPitch = -11; cameraIdle = 0;
            }
            else if (key == "v")
            {
                rig.wide = !rig.wide; Notice(rig.wide ? "Wide camera" : "Standard camera", 1.2f);
            }
            else if (key == "m") Action("map");
            else if (key == "f1") Action("help");
            else if (pier.Riding)
            {
                if (key == "e") pier.Leave();
            }
            else if (down != null) return;
            else if (entry.target != null)
            {
                if (key == "f") { entry.Cancel(); MakePrompt(); }
            }
            else if (key == "e") Interact();
            else if (key == "6" && car == null) provisions.Equip();
            else if (key == "b" && car == null)
            {
                if (ownsVest)
                {
                    WearVest(!vestOn); Notice(vestOn ? "Vest equipped" : "Vest removed", 1.5f); Save();
                }
                else Notice("Vests available at Gulf Arms", 1.5f);
            }
            else if (key == "f")
            {
                if (car != null) LeaveCar();
                else
                {
                    var c = NearestCar();
                    if (c != null) EnterCar(c);
                }
            }
            else if (key == "h" && car != null) car.lights = !car.lights;
            else if (key == "space" && car == null && grounded && !world.Water(pos.x, pos.y))
            {
                velocityY = 7.5f; grounded = false;
            }
            else if (key == "tab" && car == null)
            {
                wheelSelected = combat.slot;
                wheelKey = false; wheelVector[0] = wheelVector[1] = 0; SetMode("wheel");
            }
            else if ((key == "1" || key == "2" || key == "3" || key == "4" || key == "5") && car == null) combat.Choose(int.Parse(key) - 1);
            else if ((key == "scroll up" || key == "scroll down") && car == null)
            {
                int available = ownsShotgun ? Combat.WEAPONS.Length : Combat.WEAPONS.Length - 1;
                combat.Choose(PyMod(combat.slot + (key == "scroll up" ? 1 : -1), available));
            }
            else if (key == "right mouse down" && car == null)
            {
                aimDown = true;
                foreach (var mk in markets) mk.ReactToAim();
                armory.ReactToAim(); pier.ReactToAim(); population.PedestriansSeeAim();
            }
            else if (key == "left mouse down")
            {
                if (provisions.equipped) provisions.Smoke();
                else { attackDown = true; combat.Fire(); }
            }
        }

        public Vector3 AimDirection()
        {
            float kick = car == null && combat.slot != 0 ? combat.recoil * .75f : 0;
            var d = Direction(camYaw); double pitch = (camPitch + kick) * Math.PI / 180;
            return new Vector3((float)(d.x * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(d.y * Math.Cos(pitch)));
        }

        // ---- camera-only hiding (Panda's hide(BitMask32.bit(1))): the body keeps its shadow ----
        readonly Dictionary<Renderer, ShadowCastingMode> cameraHidden = new Dictionary<Renderer, ShadowCastingMode>();
        static readonly List<Renderer> scratch = new List<Renderer>();

        public void CameraMask(GameObject node, bool visible)
        {
            if (node == null) return;
            node.GetComponentsInChildren(true, scratch);
            foreach (var r in scratch)
            {
                if (!visible)
                {
                    if (cameraHidden.ContainsKey(r)) continue;
                    cameraHidden[r] = r.shadowCastingMode;
                    if (r.shadowCastingMode == ShadowCastingMode.Off) r.forceRenderingOff = true;
                    else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                else if (cameraHidden.TryGetValue(r, out var original))
                {
                    r.shadowCastingMode = original; r.forceRenderingOff = false; cameraHidden.Remove(r);
                }
            }
            scratch.Clear();
            if (cameraHidden.Count > 256)
            {
                var dead = new List<Renderer>();
                foreach (var r in cameraHidden.Keys) if (!r) dead.Add(r);
                foreach (var r in dead) cameraHidden.Remove(r);
            }
        }

        public void CameraFrame(float dt, bool snap = false)
        {
            var job = missions.dogJob;
            (Vector3 eye, Vector3 dest, float lens)? houseView = mode == "play" && job != null && job.encounter != null ? job.encounter.Camera() : null;
            Vector3 eyeP, dest;
            if (mode == "title")
            {
                double t = titleClock;
                eyeP = new Vector3((float)(334 + 9 * Math.Sin(t * .055)), (float)(16 + 2.2 * Math.Sin(t * .07)), (float)(-118 + PyMod(t, 180.0) * .10));
                dest = new Vector3(247, 12, 9); fov = 72;
            }
            else if (mode == "cinematic")
            {
                float lens; (eyeP, dest, lens) = missions.dogJob.scene.Camera(); fov = lens;
            }
            else if (mode == "clothing")
            {
                (eyeP, dest) = wardrobe.Camera(); fov = 53;
            }
            else if (houseView != null)
            {
                float lens; (eyeP, dest, lens) = houseView.Value; fov = lens;
                CameraMask(player.node, true);
            }
            else if (pier.Riding)
            {
                (eyeP, dest) = pier.Camera(); fov = 73; CameraMask(player.node, true);
            }
            else
            {
                bool aim = aiming; var c = car;
                (eyeP, dest) = rig.Solve(this, dt, snap);
                if (shake > .01f && rig.arm > 1.4f)
                {
                    float offset = (float)(Math.Sin(clock * 51) * Math.Min(.045, shake * .065));
                    eyeP.y += offset; dest.y += offset;
                }
                // Render the local body outside the near plane, keeping its shadow and reflection.
                var subject = car != null ? car.view.node : player.node;
                CameraMask(subject, !(rig.arm < (c != null ? .98f : .55f)));
                float goalFov = aim ? 64 : (c != null ? 78 + Mathf.Min(Mathf.Abs(c.speed) * .16f, 6) : 76);
                if (Mathf.Abs(fov - goalFov) > .08f) fov = snap ? goalFov : fov + (goalFov - fov) * Rig.Blend(8, dt);
            }
            var camT = renderer.cam.transform;
            camT.position = eyeP;
            var look = dest - eyeP;
            if (look.sqrMagnitude > 1e-12f) camT.rotation = Quaternion.LookRotation(look, Vector3.up);
            eye = eyeP;
            display.Project();
            city.Cutaway(pos.x, pos.y, eyeP.y);
            Vehicle focus = null;
            if (mode != "cinematic" && car == null && renderer.probe != null)
            {
                float best = float.MaxValue;
                foreach (var c in population.cars)
                {
                    if (c.dead) continue;
                    float d = Dist(pos, new Vector2(c.x, c.z));
                    if (d < best) { best = d; focus = c; }
                }
            }
            if (mode == "cinematic")
            {
                var scene = missions.dogJob.scene;
                renderer.Frame(eyeP, dest, (float)(clock + scene.t), null, null, scene.closedInterior);
            }
            else renderer.Frame(eyeP, BodyPoint, (float)(clock + titleClock), car, focus);
        }

        void Walk(float dt)
        {
            var w = world;
            float f = Keys.Held("w") - Keys.Held("s"), s = Keys.Held("d") - Keys.Held("a");
            if (respawnTime > 0) f = s = 0;
            var fd = Direction(camYaw); float fx = fd.x, fz = fd.y;
            float dx = fx * f + fz * s, dz = fz * f - fx * s, size = Hypot(dx, dz);
            bool swimming = w.Water(px, pz);
            bool sprint = Keys.AnyHeld("shift", "left shift", "right shift");
            sprint = provisions.StaminaStep(sprint && size != 0 && !swimming && !aiming, dt);
            float speed = swimming ? 2.75f : (aiming ? 2.9f : sprint ? 8.8f : 5.3f);
            if (size != 0)
            {
                dx /= size; dz /= size;
                float nx = px + dx * speed * dt, nz = pz + dz * speed * dt;
                bool Clear(float x, float z)
                {
                    float stepHeight = swimming ? 1.58f : .53f;
                    if (w.Wall(x, z, .36f, py + .33f) || w.Ground(x, z) > py + stepHeight) return false;
                    if (w.FirstProp(x, z, .40f) >= 0) return false;
                    foreach (var c in population.cars) if (Mathf.Abs(c.y - py) < 1.2f && c.Overlaps(x, z, .30f)) return false;
                    return true;
                }
                if (Clear(nx, pz)) px = Mathx.Clamp(nx, World.WEST - 30, 405);
                if (Clear(px, nz)) pz = Mathx.Clamp(nz, -World.NORTH - 28, World.NORTH + 28);
            }
            moving = Approach(moving, Mathf.Min(1, size) * (sprint ? 1 : .8f), dt * 6);
            float target;
            if (aiming || combat.poseTime > 0 || combat.Punching) target = camYaw;
            else if (size != 0) target = Heading(dx, dz);
            else target = yaw;
            yaw += AngleDiff(target, yaw) * Mathf.Min(1, dt * 13);
            walkPhase += dt * (size != 0 ? speed * 2.6f : .9f);
            float terrain = w.Ground(px, pz);
            if (w.Water(px, pz)) terrain = (float)(-1.27 + .055 * Math.Sin(clock * 2.1));
            velocityY -= 21f * dt; py += velocityY * dt;
            if (py <= terrain) { py = terrain; velocityY = 0; grounded = true; }
            else if (py - terrain > .12f) grounded = false;
            PosePlayer();
        }

        public void PosePlayer(float? aim = null, Vector3? aimpoint = null)
        {
            float amount = aim ?? aimBlend;
            if (aimpoint == null && amount > .025f && combat.slot != 0) aimpoint = combat.Reticle().point;
            player.Pose(px, py, pz, yaw, walkPhase, moving, aim: amount, aimpoint: aimpoint,
                fall: respawnTime > 0 ? Mathf.Min(1, (1.9f - respawnTime) * 2) : 0,
                slot: combat.slot, jump: !grounded, kick: combat.recoil,
                punch: combat.PunchPose, boxing: combat.Punching, cigarette: provisions.equipped, draw: provisions.Draw);
        }

        public void MakePrompt()
        {
            var p = pos; var labels = new List<string>();
            if (down != null) { prompt = ""; return; }
            string line = missions.Door28Prompt();
            if (!string.IsNullOrEmpty(line)) { prompt = line; return; }
            string pierLine = pier.Prompt();
            if (!string.IsNullOrEmpty(pierLine)) { prompt = pierLine; return; }
            if (entry.target != null)
            {
                string act = entry.phase == "approach" ? "Approaching" : "Entering";
                prompt = act + "  " + entry.target.name + "    /    F  Cancel"; return;
            }
            Market mk;
            if (missions.heist != null && !string.IsNullOrEmpty(missions.heist.Prompt())) labels.Add(missions.heist.Prompt());
            else if (car == null && Dist(p, World.HOME_DESK) < 3.65f) labels.Add("E  Use tape desk");
            else if (Dist(p, World.HOME_DOOR) < 5) labels.Add("Salt House  /  tape desk inside");
            else if (Dist(p, World.PHONE) < 8 && missions.active == null) labels.Add("E  Dispatch");
            else if (armory.AtCounter())
            {
                string status = armory.dealer.dead ? "Counter unattended" : armory.angry ? "Dealer refuses service" : "E  Buy supplies";
                labels.Add("Gulf Arms  /  " + status);
            }
            else if (Dist(p, Armory.DOOR) < 6) labels.Add("Gulf Arms  /  sales counter inside");
            else if (Dist(p, World.GARAGE) < 10) labels.Add("E  Repair $65");
            else if (wardrobe.AtCounter()) labels.Add("E  Try on clothes  /  Mariposa");
            else if (wardrobe.Inside()) labels.Add("Mariposa  /  Fitting counter inside");
            else if (car == null && (mk = LocalMarket()) != null)
                labels.Add("9 Eleven  /  " + (mk.paid && mk.CanSell() ? "E  Buy groceries   /   " + mk.Prompt() : mk.Prompt()));
            if (car == null)
            {
                var c = NearestCar();
                if (c != null) labels.Add(VehicleEntry.Speed(c) > VehicleEntry.MAX_ENTRY_SPEED ? "Vehicle moving too fast" : "F  " + c.name);
            }
            if (labels.Count == 0 && missions.active == null && clock < 29) labels.Add("M  Map    •    F1  Controls");
            prompt = string.Join("    /    ", labels);
        }

        void Step(float dt)
        {
            population.BeginFrame();
            clock += dt;
            invuln = Mathf.Max(0, invuln - dt); toastTime = Mathf.Max(0, toastTime - dt);
            damageFlash = Mathf.Max(0, damageFlash - dt * 2.3f); shake = Mathf.Max(0, shake - dt * 1.65f);
            aiming = aimDown && !pier.Riding && car == null && down == null && entry.target == null && combat.slot != 0 && respawnTime <= 0;
            aimBlend = Approach(aimBlend, aiming || combat.poseTime > 0 ? 1 : 0, dt * 8);
            if (respawnTime > 0)
            {
                respawnTime -= dt;
                if (respawnTime <= 0) { Respawn(); return; }
            }
            pier.Tick(dt); provisions.Tick(dt); TickFallen(dt);
            if (pier.Riding) { }
            else if (down != null) down.Step(dt);
            else if (entry.target != null) entry.Tick(dt);
            else if (car != null)
            {
                var c = car;
                if (respawnTime <= 0 && missions.raceCountdown <= 0) c.Drive(dt, Keys.Held("w") - Keys.Held("s"), Keys.Held("d") - Keys.Held("a"), Keys.Held("space") != 0);
            }
            else Walk(dt);
            if (attackDown && respawnTime <= 0 && (combat.slot == 0 || combat.slot == 2)) combat.Fire();
            combat.Tick(dt); population.Update(dt);
            foreach (var mk in markets) mk.Tick(dt);
            armory.Tick(dt);
            beach.Tick(dt); loot.Tick(dt);
            if (respawnTime <= 0) missions.Tick(dt);
            streamTimer -= dt;
            if (streamTimer <= 0) { city.StreamProps(pos.x, pos.y); streamTimer = .37f; MakePrompt(); }
            var t = Destination;
            bool racing = missions.active == 2 && missions.stage >= 1 && t != null;
            if (racing)
            {
                var previous = missions.stage > 1 ? Missions.RACE[missions.stage - 2] : new Vector2(288, -64);
                var tv = t.Value;
                gate.Show(); gate.SetPos(tv.x, world.Ground(tv.x, tv.y) + .07f, tv.y);
                gate.SetH(-Heading(tv.x - previous.x, tv.y - previous.y));
            }
            else gate.Hide();
            float localRadius = t != null && (t.Value.Equals(World.SHOP) || t.Value.Equals(CornerStore.DOOR)) ? 21 : 9;
            bool closeFight = missions.dogJob != null && missions.stage == 6 && t != null && Dist(pos, t.Value) < 11;
            if (t != null && !racing && !closeFight && (missions.active != null || Dist(pos, t.Value) > localRadius))
            {
                var tv = t.Value;
                marker.Show(); marker.SetPos(tv.x, world.Ground(tv.x, tv.y) + .08f, tv.y);
                marker.SetH((float)(clock * 38));
            }
            else marker.Hide();
            saveTimer += dt;
            if (saveTimer >= 25) { Save(); saveTimer = 0; }
        }

        public void Frame(float seconds)
        {
            float dt = Mathf.Min(Mathf.Max(seconds, 0), .12f);
            bool ready = display.Poll(dt);
            if (mode == "cinematic")
            {
                missions.dogJob.AdvanceScene(seconds, ready && display.focused);
                if (ready) { CameraFrame(dt); hud.Draw(dt); }
                return;
            }
            if (!ready)
            {
                audio.Mix(null, 0, 0, false, dt); audio.Room(null, dt); accumulator = 0; return;
            }
            if (mode == "title")
            {
                titleClock += dt; CameraFrame(dt);
            }
            else if (mode == "wheel")
            {
                var mv = display.Motion(); float vx = mv.x, vy = mv.y;
                if (Mathf.Abs(vx) + Mathf.Abs(vy) > .002f)
                {
                    wheelVector[0] = Mathx.Clamp(wheelVector[0] + vx * .02f, -1, 1);
                    wheelVector[1] = Mathx.Clamp(wheelVector[1] + vy * .02f, -1, 1); wheelKey = false;
                }
                float xx = wheelVector[0], yy = wheelVector[1];
                if (!wheelKey && Hypot(xx, yy) > .06f)
                {
                    double arc = 360.0 / Combat.WEAPONS.Length;
                    wheelSelected = (int)Math.Floor(PyMod(Math.Atan2(xx, yy) * 180 / Math.PI + arc / 2, 360.0) / arc);
                }
            }
            else if (mode == "play")
            {
                if (!offscreen)
                {
                    bool active = Application.isFocused;
                    if (!active) aimDown = attackDown = false;
                    else if (!pier.Riding) aimDown = Keys.Held("right mouse") != 0;
                }
                var mv = display.Motion();
                float ax = Keys.Held("right arrow") - Keys.Held("left arrow"), ay = Keys.Held("up arrow") - Keys.Held("down arrow");
                rig.Follow(this, dt, mv.x, mv.y, ax, ay);
                accumulator = Math.Min(.10, accumulator + dt);
                while (accumulator >= 1 / 60.0 && mode == "play")
                {
                    Step(1 / 60f); accumulator -= 1 / 60.0;
                }
                CameraFrame(dt);
            }
            audio.Mix(car, population.siren, Mathx.Clamp(1 - Mathf.Abs(pos.x - Coast(pos.y)) / 70, 0, 1), mode == "play", dt);
            audio.Room(RoomMusic(), dt);
            if (mode != lastMode) { hud.acc = 1; lastMode = mode; }
            hud.Draw(dt);
        }

        public void Dispose() => renderer.Dispose();
    }
}
