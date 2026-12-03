using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>safehouse.py: the versioned campaign save and the player-controlled Salt House tape.</summary>
    public sealed class Safehouse
    {
        public sealed class Wallet
        {
            public HashSet<string> wardrobe; public Outfit outfit; public float[] rests;
            public float stamina, boost; public int pack; public bool packEquipped; public int cash; public List<int> completed;
            public float health, armor; public bool ownsVest, vestOn, ownsShotgun; public int[] ammo; public int slot;
            public float marketRest; public bool wide;
        }

        public static void AtomicJson(string path, object data)
        {
            string tmp = Path.Combine(Path.GetDirectoryName(path) ?? "", Path.GetFileNameWithoutExtension(path) + "-" + Process.GetCurrentProcess().Id + ".tmp");
            try
            {
                File.WriteAllText(tmp, Json.Dumps(data), new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch (PlatformNotSupportedException) { File.Copy(tmp, path, true); }
                }
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        public static JObject State(County g)
        {
            var rests = new List<object>(); foreach (var m in g.markets) rests.Add(m.cooldown);
            var owned = new List<string>(g.wardrobe.owned); owned.Sort(string.CompareOrdinal);
            var done = new SortedSet<int>(g.completed); var completed = new List<object>(); foreach (int n in done) completed.Add((long)n);
            var ammo = new List<object>(); foreach (int a in g.combat.ammo) ammo.Add((long)a);
            var o = new JObject();
            o["version"] = 5L; o["opening_contract"] = "door28"; o["market_rests"] = rests;
            o["clothing"] = new List<object>(g.wardrobe.equipped.ToArray()); o["wardrobe"] = new List<object>(owned);
            o["stamina"] = g.provisions.stamina; o["boost"] = g.provisions.boost; o["cigarettes"] = (long)g.provisions.pack;
            o["pack_equipped"] = g.provisions.equipped; o["owns_shotgun"] = g.ownsShotgun; o["owns_vest"] = g.ownsVest;
            o["vest_on"] = g.vestOn; o["cash"] = (long)g.cash; o["health"] = g.health; o["armor"] = g.armor; o["completed"] = completed;
            o["ammo"] = ammo; o["equipped"] = (long)g.combat.slot;
            o["market_rest"] = g.market.cooldown; o["wide"] = g.rig.wide;
            return o;
        }

        static double Number(object v) => Json.Number(v);

        static bool InBay(Vehicle c) => Mathf.Abs(c.x - World.HOME_PARK.x) < 3.15f && Mathf.Abs(c.z - World.HOME_PARK.y) < 5.5f;

        static int ClampInt(long v, int low, int high) => (int)Math.Max(low, Math.Min(high, v));

        static void ValidateTapeJob(JObject job)
        {
            object index = job["job"], stage = job["stage"];
            if (!(index is long ix) || ix < 5 || ix >= 10) throw new FormatException("Unknown heist");
            var plan = Heists.PLANS[ix - 5];
            if (!(stage is long st) || st < 0 || st >= plan.Length) throw new FormatException("Unknown stage");
            if (job.Get("timer") != null) Number(job["timer"]);
            Number(job.Get("cargo", 0L));
            foreach (var key in new[] { "dial", "channel" }) Json.Int(job.Get(key, 0L));
            foreach (var v in Json.Iterate(job.Get("seals", new List<object>())))
                if (!Json.IsInt(v, out long n) || (n != 0 && n != 1)) throw new FormatException("Unknown seal");
            var vehicle = job.Get("vehicle");
            string mode = plan[st].mode;
            if ((mode == "moving" || mode == "take" || mode == "gate" || mode == "load" || mode == "swap" || mode == "park") && !Json.Truthy(vehicle))
                throw new FormatException("Missing marked vehicle");
            if (Json.Truthy(vehicle))
            {
                var car = (JObject)vehicle;
                foreach (var key in new[] { "x", "z", "yaw" }) Number(car[key]);
                foreach (var key in new[] { "next", "previous" })
                {
                    var n = car.Get(key);
                    if (n == null) continue;
                    if (!(n is List<object> l) || l.Count != 2) throw new FormatException("Invalid route");
                    foreach (var a in l) if (!(a is long || a is double || a is bool)) throw new FormatException("Invalid route");
                }
            }
        }

        public static Wallet Decode(object raw)
        {
            var data = (JObject)raw;
            var ammoValue = data["ammo"];
            if (!(ammoValue is List<object> ammo) || (ammo.Count != 4 && ammo.Count != 5)) throw new FormatException("Invalid ammunition inventory");
            ammo = new List<object>(ammo); if (ammo.Count == 4) ammo.Add(0L);
            float armor = (float)Mathx.Clamp(Number(data["armor"]), 0, 100);
            bool hasVest = Json.Truthy(data.Get("owns_vest", armor > 0)); bool hasShotgun = Json.Truthy(data.Get("owns_shotgun", false));
            int slot = ClampInt(Json.Int(data.Get("equipped", 1L)), 0, 4);
            if (slot == 4 && !hasShotgun) slot = 1;
            var owned = new HashSet<string>();
            foreach (var k in Json.Iterate(data.Get("wardrobe", new List<object>()))) if (k is string s && Outfits.IDS.Contains(s)) owned.Add(s);
            object fitted = data.Has("clothing") ? data["clothing"] : new List<object>(Outfits.DEFAULT.ToArray());
            var parts = new string[Outfits.CATALOG.Length];
            for (int i = 0; i < Outfits.CATALOG.Length; i++)
            {
                parts[i] = "";
                if (i < Json.Len(fitted) && Json.Index(fitted, i) is string piece && owned.Contains(piece))
                    foreach (var row in Outfits.CATALOG[i]) if (row.key == piece) { parts[i] = piece; break; }
            }
            object restsValue = data.Has("market_rests") ? data["market_rests"] : new List<object> { data.Get("market_rest", 0.0) };
            var completed = new SortedSet<int>();
            foreach (var n in Json.Iterate(data["completed"])) if (n is long c && 0 <= c && c < Missions.JOBS.Length) completed.Add((int)c);
            if (!Equals(data.Get("opening_contract"), "door28")) completed.Remove(0);  // The retired film delivery occupied the same dispatch slot.
            var rests = new float[Sites.MARKETS.Length];
            for (int i = 0; i < rests.Length; i++) rests[i] = i < Json.Len(restsValue) ? (float)Mathx.Clamp(Number(Json.Index(restsValue, i)), 0.0, CornerStore.RESTOCK) : 0f;
            var w = new Wallet
            {
                wardrobe = owned, outfit = new Outfit(parts), rests = rests,
                stamina = (float)Mathx.Clamp(Number(data.Get("stamina", 100L)), 0.0, 100.0),
                boost = (float)Mathx.Clamp(Number(data.Get("boost", 0L)), 0.0, 18.0),
                pack = (int)Mathx.Clamp(Number(data.Get("cigarettes", 0L)), 0, 99), packEquipped = Json.Truthy(data.Get("pack_equipped", false)),
                cash = (int)Math.Max(0, Math.Min(int.MaxValue, Json.Int(data["cash"]))), completed = new List<int>(completed),
                health = (float)Mathx.Clamp(Number(data.Get("health", 100L)), 1, 100), armor = armor,
                ownsVest = hasVest, vestOn = hasVest && Json.Truthy(data.Get("vest_on", true)), ownsShotgun = hasShotgun,
                ammo = new int[5], slot = slot,
                marketRest = (float)Mathx.Clamp(Number(data.Get("market_rest", 0L)), 0.0, CornerStore.RESTOCK), wide = Json.Truthy(data.Get("wide", false)),
            };
            for (int i = 0; i < 5; i++) w.ammo[i] = ClampInt(Json.Int(ammo[i]), 0, Combat.MAX_AMMO[i]);
            return w;
        }

        public static void Apply(County g, Wallet data)
        {
            g.cash = data.cash; g.health = data.health; g.armor = data.armor;
            g.ownsShotgun = data.ownsShotgun; g.ownsVest = data.ownsVest; g.WearVest(data.vestOn);
            g.completed = new List<int>(data.completed); g.combat.ammo = (int[])data.ammo.Clone(); g.combat.Choose(data.slot);
            g.rig.wide = data.wide;
            for (int i = 0; i < g.markets.Count && i < data.rests.Length; i++) g.markets[i].Restore(data.rests[i]);
            g.wardrobe.owned = new HashSet<string>(data.wardrobe); g.wardrobe.equipped = data.outfit; g.wardrobe.Apply();
            var pr = g.provisions; pr.pack = data.pack; pr.stamina = data.stamina; pr.boost = data.boost;
            pr.equipped = pr.pack != 0 && data.packEquipped && g.combat.slot == 0; pr.puff = 0; pr.exhausted = pr.stamina <= .05f;
        }

        readonly County g;
        public readonly string path;
        public Vehicle storedCar;
        public string message = "";

        public Safehouse(County g)
        {
            this.g = g;
            path = Path.Combine(g.cache, "safehouse.json");
        }

        public List<(string label, string action)> Options()
        {
            var output = new List<(string, string)> { ("Record progress to tape", "home_save") };
            if (File.Exists(path)) output.Add(("Load recorded tape", "home_load"));
            output.Add(("Leave the desk", "resume"));
            return output;
        }

        public void Save()
        {
            Vehicle c = null; float best = float.MaxValue;
            foreach (var car in g.population.cars)
            {
                if (car.dead || car.occupied || car.role != "parked" || !InBay(car) || (g.missions.heist != null && car == g.missions.heist.car)) continue;
                float d = Dist(new Vector2(car.x, car.z), World.HOME_PARK);
                if (d < best) { best = d; c = car; }
            }
            JObject carData = null;
            if (c != null)
            {
                carData = new JObject();
                carData["kind"] = c.kind; carData["tint"] = c.tint; carData["hp"] = c.hp; carData["max_hp"] = c.maxHp; carData["lights"] = c.lights;
            }
            var heist = g.missions.heist;
            var slot = new JObject();
            slot["format"] = 2L; slot["campaign"] = State(g); slot["heist"] = heist?.Snapshot();
            slot["street"] = heist == null && g.missions.active != null ? (object)(long)g.missions.active.Value : null;
            slot["heat"] = g.wanted.score; slot["quiet"] = g.wanted.quiet; slot["car"] = carData;
            try { AtomicJson(path, slot); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                message = "Recording failed. Check the player data folder."; return;
            }
            if (storedCar != null && storedCar != c) storedCar.special = false;
            storedCar = c;
            if (c != null) c.special = true;
            message = "Tape recorded" + (c != null ? " with your parked " + c.name : "") + ".";
            g.audio.Play("chime", .38f); g.Save(); g.hud.acc = 1;
        }

        static string HexTint(object tint)
        {
            var s = (string)tint; var b = new StringBuilder();
            foreach (char ch in s) if (!char.IsWhiteSpace(ch)) b.Append(ch);
            string hex = b.ToString();
            if (hex.Length != 6) throw new FormatException("Invalid car");
            foreach (char ch in hex) if (!Uri.IsHexDigit(ch)) throw new FormatException("non-hexadecimal number found in fromhex() arg");
            return hex;
        }

        public bool Load()
        {
            Wallet wallet; long? street = null; JObject job = null, v = null; long jobIndex = 0; float heat, quiet;
            try
            {
                var slot = (JObject)Json.Parse(File.ReadAllText(path, Encoding.UTF8));
                if (!Json.IsInt(slot["format"], out long format) || format != 2) throw new FormatException("Unknown tape");
                wallet = Decode(slot["campaign"]); object streetValue = slot["street"]; object jobValue = slot["heist"]; object carValue = slot["car"];
                if (streetValue != null)
                {
                    if (!Json.IsInt(streetValue, out long s) || s < 0 || s >= 5) throw new FormatException("Invalid street job");
                    street = s;
                }
                if (jobValue != null)
                {
                    job = (JObject)jobValue;
                    ValidateTapeJob(job);
                    jobIndex = (long)job["job"];
                }
                v = Json.Truthy(carValue) ? (JObject)carValue : null;
                foreach (var vehicleValue in new[] { carValue, job?.Get("vehicle") })
                {
                    if (!Json.Truthy(vehicleValue)) continue;
                    var vehicle = (JObject)vehicleValue;
                    if (!(vehicle["kind"] is string kind) || !Actors.SPECS.ContainsKey(kind)) throw new FormatException("Invalid car");
                    vehicle["tint"] = HexTint(vehicle["tint"]);
                    double hp = Number(vehicle["hp"]);
                    if (!(0 < hp && hp <= Number(vehicle["max_hp"]))) throw new FormatException("Invalid health");
                }
                heat = (float)Mathx.Clamp(Number(slot["heat"]), 0, 138); quiet = (float)Math.Max(0.0, Number(slot["quiet"]));
            }
            catch (Exception)
            {
                message = "No readable tape in the deck."; g.Notice(message, 3); return false;
            }
            g.ResetActions(); g.loot.Clear(); g.armory.Reset(); g.subtitleUntil = 0;
            if (g.car != null) g.LeaveCar(true);
            var previous = g.missions.heist?.car;
            g.missions.Cleanup(); g.missions.active = null; g.missions.target = null; g.missions.timeLeft = null;
            foreach (var c in new List<Vehicle>(g.population.cars))
            {
                if (c == previous || c == storedCar || (v != null && c.role == "parked" && !c.special && InBay(c)))
                {
                    c.view.node.Remove(); g.population.cars.Remove(c);
                }
                else if (c.role == "police") g.population.units.Recall(c);
            }
            if (!g.population.cars.Contains(g.population.starter))
            {
                var starter = g.population.Car("coupe", 294.25f, -92.9f, 0, "parked", "ed826d");
                starter.occupied = false; starter.special = true; g.population.starter = starter;
            }
            if (g.population.heli != null) { g.population.heli.node.Remove(); g.population.heli = null; }
            g.population.blocks.Clear();
            g.population.dispatch = 3; g.population.seen = false;
            Apply(g, wallet); g.wanted.Reset(); g.wanted.score = heat; g.wanted.quiet = quiet;
            g.px = World.HOME_DESK.x; g.pz = World.HOME_DESK.y; g.py = g.world.Ground(g.px, g.pz); g.yaw = g.camYaw = 88; g.camPitch = -13;
            g.velocityY = 0; g.grounded = true; g.respawnTime = 0; g.invuln = 3; g.rig.anchor = null;
            storedCar = null;
            if (v != null)
            {
                var c = g.population.Car((string)v["kind"], World.HOME_PARK.x, World.HOME_PARK.y, 0, "parked", (string)v["tint"]);
                c.occupied = false; c.hp = (float)Number(v["hp"]); c.maxHp = (float)Number(v["max_hp"]); c.lights = Json.Truthy(v.Get("lights", true));
                c.view.SetWear(Mathx.Clamp(1 - c.hp / c.maxHp, 0, 1));
                storedCar = c; c.special = true;
            }
            if (job != null)
            {
                g.missions.Start((int)jobIndex); g.missions.heist.Restore(job);
            }
            else if (street != null) g.missions.Start((int)street.Value);
            g.SetMode("play"); g.city.Cutaway(g.pos.x, g.pos.y); g.player.node.Show();
            g.player.Pose(g.px, g.py, g.pz, g.yaw, 0, 0, slot: g.combat.slot);
            g.CameraFrame(0, true); g.MakePrompt(); g.Save();
            g.Notice("Salt House  /  tape restored", 3);
            return true;
        }
    }
}
