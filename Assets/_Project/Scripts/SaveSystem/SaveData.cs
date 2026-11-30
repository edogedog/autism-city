using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.SaveSystem
{
    [Serializable]
    public class WeaponSave { public string id; public int mag; public int reserve; }

    [Serializable]
    public class VehicleSave { public string id; public Vector3 position; public Vector3 euler; public float health; public bool owned; }

    /// <summary>Everything persisted between sessions (JSON via JsonUtility). Bump <see cref="version"/> on breaking changes.</summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string savedAt;
        public Vector3 playerPosition;
        public float playerYaw;
        public float health = 100f;
        public int money;
        public List<WeaponSave> weapons = new List<WeaponSave>();
        public string equippedWeapon = "";
        public List<string> completedMissions = new List<string>();
        public string activeMission = "";
        public int missionCheckpoint;
        public float timeOfDay = 18.4f;
        public List<VehicleSave> vehicles = new List<VehicleSave>();
    }
}
