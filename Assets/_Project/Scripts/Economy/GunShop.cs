using SundownCounty.Audio;
using SundownCounty.Core;
using SundownCounty.Player;
using SundownCounty.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SundownCounty.Economy
{
    /// <summary>
    /// Sundown Arms counter: E opens the shop. Keys 1–4 buy a gun (or a magazine of ammo if you already own it),
    /// E / Esc closes. Movement is frozen while shopping. Prices come from the WeaponDefinitions.
    /// </summary>
    public class GunShop : MonoBehaviour, IInteractable
    {
        public string shopName = "SUNDOWN ARMS";
        public WeaponDefinition[] stock;

        public static event System.Action<string> ShopTextChanged; // HUD shows this ("" = closed)
        public bool IsOpen { get; private set; }
        string lastMessage = "";
        PlayerWeapons weapons; PlayerWallet wallet; AudioSource sfx;
        float openedAt;

        public InteractKey Key => InteractKey.Interact;
        public string Prompt => "Press E to shop at " + shopName;
        public Transform InteractionPoint => transform;
        public bool CanInteract(GameObject who) => !IsOpen;

        public void Interact(GameObject who)
        {
            weapons = who.GetComponent<PlayerWeapons>();
            wallet = who.GetComponent<PlayerWallet>();
            if (!sfx) { sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false; }
            IsOpen = true; openedAt = Time.time; lastMessage = "Welcome. Cash only.";
            PlayerInputReader.InputEnabled = false;
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            PlayerInputReader.InputEnabled = true;
            ShopTextChanged?.Invoke("");
        }

        void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (Time.time - openedAt > 0.2f && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) { Close(); return; }
            if (kb.digit1Key.wasPressedThisFrame) Buy(0);
            if (kb.digit2Key.wasPressedThisFrame) Buy(1);
            if (kb.digit3Key.wasPressedThisFrame) Buy(2);
            if (kb.digit4Key.wasPressedThisFrame) Buy(3);
        }

        /// <summary>Buy item i: the gun if not owned, otherwise one magazine of ammo. Returns true on purchase.</summary>
        public bool Buy(int i)
        {
            if (stock == null || i < 0 || i >= stock.Length || !weapons || !wallet) return false;
            var d = stock[i];
            bool owns = weapons.Owns(d);
            int cost = owns ? d.ammoPrice : d.price;
            if (!wallet.TrySpend(cost)) { lastMessage = $"You can't afford that. (${cost})"; Refresh(); return false; }
            if (owns) { weapons.AddAmmo(d, d.magSize); lastMessage = $"+{d.magSize} {d.displayName} rounds."; }
            else { weapons.Give(d); lastMessage = $"Bought the {d.displayName}. Don't tell your mother."; }
            if (sfx) sfx.PlayOneShot(SynthAudio.Ding);
            Refresh();
            return true;
        }

        void Refresh()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"<b>{shopName}</b>   <color=#9f9>${(wallet ? wallet.Money : 0):N0}</color>\n");
            for (int i = 0; i < stock.Length; i++)
            {
                var d = stock[i];
                bool owns = weapons && weapons.Owns(d);
                string what = owns ? $"{d.displayName} ammo (+{d.magSize})" : d.displayName;
                int cost = owns ? d.ammoPrice : d.price;
                bool afford = wallet && wallet.Money >= cost;
                sb.AppendLine($"<color={(afford ? "#fff" : "#888")}>[{i + 1}]  {what,-26} ${cost:N0}</color>");
            }
            sb.AppendLine($"\n<i>{lastMessage}</i>\n<size=18>1–4 buy · E / Esc leave</size>");
            ShopTextChanged?.Invoke(sb.ToString());
        }
    }
}
