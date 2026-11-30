using SundownCounty.Core;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using SundownCounty.World;
using UnityEngine;
using UnityEngine.UI;

namespace SundownCounty.UI
{
    /// <summary>Early HUD: interaction prompt, health, clock, speedometer, notifications. Full UI comes in phase 12.</summary>
    public class HUDController : MonoBehaviour
    {
        public PlayerInteractor interactor;
        public PlayerHealth health;
        public Text promptText, clockText, speedText, healthText, noticeText, controlsText;

        VehicleController currentVehicle;
        float noticeUntil;

        void OnEnable()
        {
            GameEvents.VehicleEntered += OnEnter;
            GameEvents.VehicleExited += OnExit;
            GameEvents.InteractionTriggered += OnInteraction;
            GameEvents.PlayerDied += OnDied;
        }
        void OnDisable()
        {
            GameEvents.VehicleEntered -= OnEnter;
            GameEvents.VehicleExited -= OnExit;
            GameEvents.InteractionTriggered -= OnInteraction;
            GameEvents.PlayerDied -= OnDied;
        }

        void OnEnter(GameObject d, GameObject v) => currentVehicle = v.GetComponent<VehicleController>();
        void OnExit(GameObject d, GameObject v) => currentVehicle = null;
        void OnDied(GameObject p) => Notify("WASTED", 3f);
        void OnInteraction(string id)
        {
            if (id == "doorbell_28")
                Notify("*Ding dong* — Don Culo's cinematic is waiting on your storyboard + audio recording.", 5f);
        }

        public void Notify(string msg, float seconds) { if (noticeText) { noticeText.text = msg; noticeUntil = Time.time + seconds; } }

        void Update()
        {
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
            if (speedText) speedText.text = currentVehicle ? $"{currentVehicle.SpeedKmh:0} <size=20>KM/H</size>\n<size=18>{currentVehicle.definition.displayName}</size>" : "";
            if (healthText && health) healthText.text = $"♥ {health.Health:0}";
            if (noticeText && Time.time > noticeUntil) noticeText.text = "";
        }
    }
}
