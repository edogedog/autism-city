using System;
using System.IO;
using SundownCounty.CameraSystem;
using SundownCounty.Economy;
using SundownCounty.Missions;
using SundownCounty.Player;
using SundownCounty.Police;
using SundownCounty.Vehicles;
using SundownCounty.Weapons;
using SundownCounty.World;
using UnityEngine;

namespace SundownCounty.SaveSystem
{
    /// <summary>
    /// Gathers/applies game state to a JSON save file (persistentDataPath/sundown_save.json). Vehicles placed in the world
    /// have a persistentId so their position/condition persist; cars left at the safehouse are flagged owned.
    /// </summary>
    public class SaveManager : MonoBehaviour
    {
        public string fileName = "sundown_save.json";
        public Transform safehouse;
        public float garageRadius = 22f;

        public static SaveManager Instance { get; private set; }
        public static event Action<string> Saved, Loaded;
        public string SavePath => Path.Combine(Application.persistentDataPath, fileName);
        public bool HasSave => File.Exists(SavePath);

        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        public bool Save()
        {
            try
            {
                var data = Gather();
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
                Saved?.Invoke(SavePath);
                return true;
            }
            catch (Exception e) { Debug.LogError("[Save] failed: " + e.Message); return false; }
        }

        public bool Load()
        {
            if (!HasSave) return false;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                Apply(data);
                Loaded?.Invoke(SavePath);
                return true;
            }
            catch (Exception e) { Debug.LogError("[Save] load failed: " + e.Message); return false; }
        }

        public void DeleteSave() { if (HasSave) File.Delete(SavePath); }

        SaveData Gather()
        {
            var d = new SaveData { savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm") };
            var player = GameObject.FindWithTag("Player");
            if (player)
            {
                d.playerPosition = player.transform.position;
                d.playerYaw = player.transform.eulerAngles.y;
                var hp = player.GetComponent<PlayerHealth>(); if (hp) d.health = hp.Health;
                var w = player.GetComponent<PlayerWallet>(); if (w) d.money = w.Money;
                var pw = player.GetComponent<PlayerWeapons>();
                if (pw)
                {
                    foreach (var o in pw.owned) d.weapons.Add(new WeaponSave { id = o.def.id, mag = o.mag, reserve = o.reserve });
                    d.equippedWeapon = pw.Current != null ? pw.Current.def.id : "";
                }
            }
            var mm = MissionManager.Instance;
            if (mm)
            {
                d.completedMissions.AddRange(mm.Completed);
                if (mm.Active) { d.activeMission = mm.Active.missionId; d.missionCheckpoint = mm.Active.Checkpoint; }
            }
            var cycle = FindAnyObjectByType<DayNightCycle>(); if (cycle) d.timeOfDay = cycle.timeOfDay;
            foreach (var v in FindObjectsByType<VehicleController>())
            {
                if (string.IsNullOrEmpty(v.persistentId)) continue;
                bool atSafehouse = safehouse && Vector3.Distance(v.transform.position, safehouse.position) < garageRadius;
                d.vehicles.Add(new VehicleSave { id = v.persistentId, position = v.transform.position, euler = v.transform.eulerAngles, health = v.Health, owned = v.Owned || atSafehouse });
            }
            return d;
        }

        void Apply(SaveData d)
        {
            var player = GameObject.FindWithTag("Player");
            if (!player) return;
            // Out of any vehicle first.
            foreach (var ve in FindObjectsByType<VehicleEntry>()) ve.ForceExit();
            var motor = player.GetComponent<PlayerMotor>();
            if (motor) motor.Teleport(d.playerPosition + Vector3.up * 0.1f, Quaternion.Euler(0, d.playerYaw, 0));
            var hp = player.GetComponent<PlayerHealth>(); if (hp) hp.SetHealth(d.health);
            var w = player.GetComponent<PlayerWallet>(); if (w) w.Set(d.money);
            var pw = player.GetComponent<PlayerWeapons>();
            if (pw)
            {
                pw.owned.Clear(); pw.Holster();
                foreach (var ws in d.weapons)
                {
                    var def = Array.Find(pw.catalog, c => c && c.id == ws.id);
                    if (!def) continue;
                    pw.owned.Add(new OwnedWeapon { def = def, mag = ws.mag, reserve = ws.reserve });
                }
                var eq = pw.owned.Find(o => o.def.id == d.equippedWeapon);
                if (eq != null) pw.Equip(eq);
            }
            var cycle = FindAnyObjectByType<DayNightCycle>(); if (cycle) cycle.timeOfDay = d.timeOfDay;
            foreach (var vs in d.vehicles)
                foreach (var v in FindObjectsByType<VehicleController>())
                    if (v.persistentId == vs.id)
                    {
                        var rb = v.GetComponent<Rigidbody>();
                        Quaternion r = Quaternion.Euler(vs.euler);
                        v.transform.SetPositionAndRotation(vs.position, r);
                        if (rb) { rb.position = vs.position; rb.rotation = r; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                        v.SetHealth(vs.health); v.Owned = vs.owned;
                    }
            WantedSystem.Instance?.Clear();
            MissionManager.Instance?.ApplySave(d.completedMissions, d.activeMission, d.missionCheckpoint);
            var cam = FindAnyObjectByType<ThirdPersonCamera>(); if (cam) cam.SnapBehind(player.transform);
        }
    }
}
