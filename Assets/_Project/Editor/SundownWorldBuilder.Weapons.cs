using SundownCounty.Economy;
using SundownCounty.UI;
using SundownCounty.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>Weapons: definitions, in-hand models, impact effects, Sundown Arms shop counter, weapon HUD.</summary>
    public static partial class SundownWorldBuilder
    {
        static WeaponDefinition WeaponDef(string id, string name, WeaponKind kind, float dmg, int pellets, float rate, bool auto,
            float hip, float aim, float recoil, int mag, float reload, int reserve, int price, int ammoPrice)
        {
            EnsureFolder(DataFolder + "/Weapons");
            string path = $"{DataFolder}/Weapons/Weapon_{id}.asset";
            var d = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (!d) { d = ScriptableObject.CreateInstance<WeaponDefinition>(); AssetDatabase.CreateAsset(d, path); }
            d.id = id; d.displayName = name; d.kind = kind; d.damage = dmg; d.pellets = pellets; d.fireRate = rate; d.automatic = auto;
            d.hipSpread = hip; d.aimSpread = aim; d.recoilKick = recoil; d.magSize = mag; d.reloadTime = reload; d.startReserve = reserve;
            d.price = price; d.ammoPrice = ammoPrice; d.range = kind == WeaponKind.Shotgun ? 35f : 90f;
            EditorUtility.SetDirty(d);
            return d;
        }

        static void BuildWeapons()
        {
            var pistol = WeaponDef("pistol", "Pistol", WeaponKind.Pistol, 26, 1, 4f, false, 3.5f, 0.8f, 1.6f, 12, 1.3f, 36, 200, 40);
            var shotgun = WeaponDef("shotgun", "Pump Shotgun", WeaponKind.Shotgun, 14, 8, 1.1f, false, 7f, 5f, 4.5f, 6, 2.2f, 18, 650, 60);
            var smg = WeaponDef("smg", "Micro SMG", WeaponKind.SMG, 15, 1, 11f, true, 4.5f, 2f, 0.7f, 30, 1.8f, 90, 900, 70);
            var rifle = WeaponDef("rifle", "Assault Rifle", WeaponKind.Rifle, 30, 1, 8f, true, 3.5f, 0.6f, 1.1f, 30, 2.0f, 90, 1500, 90);
            var catalog = new[] { pistol, shotgun, smg, rifle };

            // In-hand models on the player's right arm (barrel along −Y = forward when the arm is raised).
            var player = GameObject.Find("Player");
            var arm = player.transform.Find("Body/RightArm");
            var models = Group("WeaponModels", arm, Vector3.zero).transform;
            var gunMetal = Mat("GunMetal", new Color(0.09f, 0.09f, 0.1f), 0.65f, 0.8f);
            var wood = Mat("GunWood", new Color(0.4f, 0.24f, 0.12f), 0.35f);
            var polymer = Mat("GunPolymer", new Color(0.16f, 0.16f, 0.15f), 0.3f);
            Transform Model(string id) { var g = Group(id, models, new Vector3(0, -0.66f, 0.04f)).transform; g.gameObject.SetActive(false); return g; }
            void Muzzle(Transform m, float y) => Group("Muzzle", m, new Vector3(0, y, 0));
            var mp = Model("pistol");
            Box("Slide", mp, new Vector3(0, -0.07f, 0), new Vector3(0.04f, 0.2f, 0.06f), gunMetal, false);
            Box("Grip", mp, new Vector3(0, 0.02f, -0.05f), new Vector3(0.035f, 0.06f, 0.1f), polymer, false);
            Muzzle(mp, -0.18f);
            var ms = Model("shotgun");
            Box("Barrel", ms, new Vector3(0, -0.3f, 0.02f), new Vector3(0.05f, 0.75f, 0.05f), gunMetal, false);
            Box("Pump", ms, new Vector3(0, -0.4f, -0.02f), new Vector3(0.06f, 0.2f, 0.06f), wood, false);
            Box("Stock", ms, new Vector3(0, 0.15f, -0.05f), new Vector3(0.05f, 0.3f, 0.09f), wood, false);
            Muzzle(ms, -0.68f);
            var mm = Model("smg");
            Box("Body", mm, new Vector3(0, -0.12f, 0), new Vector3(0.05f, 0.3f, 0.08f), gunMetal, false);
            Box("Mag", mm, new Vector3(0, -0.05f, -0.07f), new Vector3(0.03f, 0.05f, 0.14f), polymer, false);
            Muzzle(mm, -0.28f);
            var mr = Model("rifle");
            Box("Body", mr, new Vector3(0, -0.22f, 0), new Vector3(0.05f, 0.62f, 0.08f), gunMetal, false);
            Box("Mag", mr, new Vector3(0, -0.12f, -0.08f), new Vector3(0.035f, 0.06f, 0.16f), polymer, false).transform.localRotation = Quaternion.Euler(-12, 0, 0);
            Box("Stock", mr, new Vector3(0, 0.15f, -0.03f), new Vector3(0.05f, 0.25f, 0.09f), polymer, false);
            Muzzle(mr, -0.55f);

            var pw = player.GetComponent<PlayerWeapons>();
            if (!pw) pw = player.AddComponent<PlayerWeapons>();
            pw.catalog = catalog; pw.modelsRoot = models;
            pw.muzzleFallback = Group("MuzzleFallback", arm, new Vector3(0, -0.85f, 0.04f)).transform;
            pw.hitMask = ~0;

            // Impacts.
            var fx = new GameObject("ImpactEffects").AddComponent<ImpactEffects>();
            fx.dustMaterial = Mat("ImpactDust", new Color(0.75f, 0.7f, 0.6f), 0.1f, 0f, new Color(0.6f, 0.5f, 0.3f));
            fx.bloodMaterial = Mat("ImpactBlood", new Color(0.5f, 0.02f, 0.02f), 0.6f);
            fx.holeMaterial = Mat("BulletHole", new Color(0.05f, 0.05f, 0.05f), 0.2f);
            fx.flashMaterial = Mat("MuzzleFlash", new Color(1f, 0.85f, 0.4f), 0.5f, 0, new Color(8f, 5f, 1.5f));

            // Sundown Arms counter (front door of the gun store).
            var shopGo = new GameObject("GunShop_SundownArms");
            shopGo.transform.position = new Vector3(-2f, Curb + 1f, -11.6f);
            var bc = shopGo.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(3f, 2f, 0.8f);
            var shop = shopGo.AddComponent<GunShop>();
            shop.stock = catalog;

            // HUD: crosshair, ammo, shop panel.
            var hud = Object.FindAnyObjectByType<HUDController>();
            var gameplay = hud.gameplayGroup.transform;
            hud.crosshairText = UIText(gameplay, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(60, 60), 34, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.85f));
            hud.crosshairText.text = "+";
            hud.ammoText = UIText(gameplay, "Ammo", new Vector2(0.9f, 0.2f), new Vector2(420, 50), 32, TextAnchor.MiddleRight, Color.white);
            var panel = new GameObject("ShopPanel", typeof(RectTransform));
            panel.transform.SetParent(hud.transform, false);
            var prt = (RectTransform)panel.transform; prt.anchorMin = prt.anchorMax = new Vector2(0.22f, 0.55f); prt.sizeDelta = new Vector2(620, 420);
            var img = panel.AddComponent<Image>(); img.color = new Color(0.05f, 0.04f, 0.06f, 0.85f); img.raycastTarget = false;
            hud.shopText = UIText(panel.transform, "ShopText", new Vector2(0.5f, 0.5f), new Vector2(580, 390), 26, TextAnchor.UpperLeft, Color.white);
            panel.SetActive(false);
        }
    }
}
