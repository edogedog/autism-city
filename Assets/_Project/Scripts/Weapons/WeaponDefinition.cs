using UnityEngine;

namespace SundownCounty.Weapons
{
    public enum WeaponKind { Pistol = 1, Shotgun = 2, SMG = 3, Rifle = 4 }

    /// <summary>Data-driven firearm tuning. New gun = new asset + a model child named after <see cref="id"/>.</summary>
    [CreateAssetMenu(menuName = "Sundown County/Weapon Definition", fileName = "Weapon_")]
    public class WeaponDefinition : ScriptableObject
    {
        public string id = "pistol";
        public string displayName = "Pistol";
        public WeaponKind kind = WeaponKind.Pistol;
        [Header("Damage")]
        public float damage = 24f;
        public int pellets = 1;
        public float range = 80f;
        [Header("Handling")]
        public float fireRate = 4f;          // shots per second
        public bool automatic;
        public float hipSpread = 3.5f;       // degrees
        public float aimSpread = 0.8f;
        public float recoilKick = 1.6f;      // camera pitch degrees per shot
        [Header("Ammo")]
        public int magSize = 12;
        public float reloadTime = 1.3f;
        public int startReserve = 36;
        [Header("Shop")]
        public int price = 200;
        public int ammoPrice = 40;           // per magazine
    }
}
