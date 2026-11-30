using SundownCounty.Core;
using SundownCounty.Missions;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using SundownCounty.World;
using UnityEngine;
using UnityEngine.UI;

namespace SundownCounty.UI
{
    /// <summary>
    /// HUD: interaction prompt, health, cash, clock, speedometer, notices, mission objective + marker arrow,
    /// cinematic letterbox/fade and mission passed/failed banner. Full menus/minimap come in phase 12.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        public PlayerInteractor interactor;
        public PlayerHealth health;
        public Text promptText, clockText, speedText, healthText, noticeText, controlsText;
        public Text cashText, objectiveText, bannerText, arrowDistanceText;
        public Text crosshairText, ammoText, shopText, wantedText;
        int stars;
        public RectTransform objectiveArrow;
        public Image letterboxTop, letterboxBottom, fade;
        public GameObject gameplayGroup;     // everything hidden during cutscenes

        VehicleController currentVehicle;
        float noticeUntil, bannerUntil, cashFlashUntil, fadeAlpha, letterbox;
        bool cinematic;
        Transform player;

        void OnEnable()
        {
            GameEvents.VehicleEntered += OnEnter;
            GameEvents.VehicleExited += OnExit;
            GameEvents.PlayerDied += OnDied;
            GameEvents.MoneyChanged += OnMoney;
            GameEvents.ObjectiveChanged += OnObjective;
            GameEvents.MissionEnded += OnMissionEnded;
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.WantedChanged += OnWanted;
            GameEvents.PlayerBusted += OnBusted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
        }
        void OnDisable()
        {
            GameEvents.VehicleEntered -= OnEnter;
            GameEvents.VehicleExited -= OnExit;
            GameEvents.PlayerDied -= OnDied;
            GameEvents.MoneyChanged -= OnMoney;
            GameEvents.ObjectiveChanged -= OnObjective;
            GameEvents.MissionEnded -= OnMissionEnded;
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.WantedChanged -= OnWanted;
            GameEvents.PlayerBusted -= OnBusted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
        }

        SundownCounty.Weapons.PlayerWeapons weapons;
        void Start()
        {
            if (health) player = health.transform;
            weapons = player ? player.GetComponent<SundownCounty.Weapons.PlayerWeapons>() : null;
            SundownCounty.Economy.GunShop.ShopTextChanged += OnShopText;
            if (shopText) shopText.transform.parent.gameObject.SetActive(false);
        }
        void OnDestroy() { SundownCounty.Economy.GunShop.ShopTextChanged -= OnShopText; }
        void OnShopText(string s)
        {
            if (!shopText) return;
            shopText.text = s;
            shopText.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(s));
        }

        void OnEnter(GameObject d, GameObject v) { if (d.CompareTag("Player")) currentVehicle = v.GetComponent<VehicleController>(); }
        void OnExit(GameObject d, GameObject v) { if (d.CompareTag("Player")) currentVehicle = null; }
        void OnDied(GameObject p) => Banner("WASTED", new Color(0.85f, 0.15f, 0.15f), 3f);
        void OnMoney(int total, int delta)
        {
            if (cashText) cashText.text = $"${total:N0}";
            if (delta > 0) { cashFlashUntil = Time.time + 2f; Notify($"+${delta:N0}", 2.5f); }
        }
        void OnObjective(string text) { if (objectiveText) objectiveText.text = text; }
        void OnMissionEnded(string title, bool passed)
        {
            if (passed) Banner($"MISSION PASSED\n<size=34>{title}</size>", new Color(1f, 0.8f, 0.25f), 5f);
            else Banner("MISSION FAILED", new Color(0.9f, 0.25f, 0.2f), 3.5f);
        }
        void OnCutsceneStarted(string id) { cinematic = true; }
        void OnWanted(int s) { stars = s; }
        void OnBusted(GameObject p) { Banner("BUSTED", new Color(0.35f, 0.6f, 1f), 3.5f); fadeAlpha = 1f; }
        void OnCutsceneFinished(string id) { cinematic = false; fadeAlpha = 1f; }

        public void Notify(string msg, float seconds) { if (noticeText) { noticeText.text = msg; noticeUntil = Time.time + seconds; } }
        void Banner(string msg, Color c, float seconds) { if (bannerText) { bannerText.text = msg; bannerText.color = c; bannerUntil = Time.time + seconds; } }

        void Update()
        {
            // Cinematic bars & fade.
            letterbox = Mathf.MoveTowards(letterbox, cinematic ? 1f : 0f, Time.deltaTime * 3f);
            if (letterboxTop) letterboxTop.rectTransform.sizeDelta = new Vector2(0, 130f * letterbox);
            if (letterboxBottom) letterboxBottom.rectTransform.sizeDelta = new Vector2(0, 130f * letterbox);
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0f, Time.deltaTime * 1.4f);
            if (fade) fade.color = new Color(0, 0, 0, fadeAlpha);
            if (gameplayGroup) gameplayGroup.SetActive(!cinematic);
            if (cinematic) return;

            if (promptText)
            {
                string p = "";
                if (currentVehicle) p = currentVehicle.SpeedKmh < 25f ? "F  Exit vehicle     L  Lights" : "";
                else if (interactor)
                {
                    if (interactor.CurrentInteract != null) p = interactor.CurrentInteract.Prompt;
                    else if (interactor.CurrentVehicle != null) p = interactor.CurrentVehicle.Prompt;
                }
                promptText.text = p;
            }
            if (clockText)
            {
                int h = Mathf.FloorToInt(DayNightCycle.Hour), m = Mathf.FloorToInt((DayNightCycle.Hour - h) * 60f);
                clockText.text = $"{h:00}:{m:00}";
            }
            if (cashText) cashText.color = Time.time < cashFlashUntil ? new Color(0.45f, 1f, 0.45f) : new Color(0.55f, 0.9f, 0.55f);
            if (speedText) speedText.text = currentVehicle ? $"{currentVehicle.SpeedKmh:0} <size=20>KM/H</size>\n<size=18>{currentVehicle.definition.displayName}</size>" : "";
            if (healthText && health) healthText.text = $"♥ {health.Health:0}";
            if (noticeText && Time.time > noticeUntil) noticeText.text = "";
            if (bannerText) bannerText.gameObject.SetActive(Time.time < bannerUntil);

            // Wanted stars (flash while the police are searching for you).
            if (wantedText)
            {
                var ws = SundownCounty.Police.WantedSystem.Instance;
                bool searching = ws && stars > 0 && !ws.PlayerSeen;
                bool blink = searching && Mathf.Repeat(Time.time * 2f, 1f) < 0.35f;
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < 5; i++) sb.Append(i < stars && !blink ? "<color=#ffd84a>★</color>" : "<color=#ffffff40>★</color>");
                wantedText.text = stars > 0 ? sb.ToString() : "";
            }

            // Weapon HUD.
            var w = weapons ? weapons.Current : null;
            if (ammoText) ammoText.text = w == null ? "" : (weapons.IsReloading ? $"{w.def.displayName.ToUpper()}  <color=#fc6>RELOADING</color>" : $"{w.def.displayName.ToUpper()}  {w.mag} <size=22>/ {w.reserve}</size>");
            if (crosshairText) crosshairText.enabled = w != null && !currentVehicle;

            // Marker arrow: points from the camera's view toward the objective, with distance.
            var target = MissionManager.CurrentTarget;
            bool show = target.HasValue && player && Camera.main;
            if (objectiveArrow) objectiveArrow.gameObject.SetActive(show);
            if (arrowDistanceText) arrowDistanceText.gameObject.SetActive(show);
            if (show)
            {
                Vector3 to = target.Value - player.position; to.y = 0;
                Vector3 camFwd = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up).normalized;
                float ang = Vector3.SignedAngle(camFwd, to.normalized, Vector3.up);
                objectiveArrow.localRotation = Quaternion.Euler(0, 0, -ang);
                arrowDistanceText.text = $"{to.magnitude:0} m";
            }
        }
    }
}
