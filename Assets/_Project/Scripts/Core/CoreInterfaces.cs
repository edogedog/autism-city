using System;
using UnityEngine;

namespace SundownCounty.Core
{
    /// <summary>Which key triggers an interactable: E (general) or F (vehicles).</summary>
    public enum InteractKey { Interact, Vehicle }

    /// <summary>Anything the player can interact with (doors, doorbells, vehicles, shops...).</summary>
    public interface IInteractable
    {
        InteractKey Key { get; }
        string Prompt { get; }
        Transform InteractionPoint { get; }
        bool CanInteract(GameObject interactor);
        void Interact(GameObject interactor);
    }

    public struct DamageInfo
    {
        public float Amount;
        public Vector3 Point;
        public Vector3 Direction;
        public GameObject Source;
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(DamageInfo info);
    }

    /// <summary>An AI that is currently driving a vehicle (traffic, police). Lets vehicles be stolen without knowing the AI type.</summary>
    public interface IVehicleAI
    {
        bool IsDriving { get; }
        /// <summary>Stop driving and return where the ejected driver should appear.</summary>
        Vector3 Carjack();
    }

    /// <summary>Crimes the wanted system cares about (severity roughly increasing).</summary>
    public enum CrimeType { Gunfire, Assault, Carjack, VehicleDamage, Robbery, Murder, AttackCop, KillCop }

    /// <summary>Global, decoupled game events. Systems subscribe instead of referencing each other.</summary>
    public static class GameEvents
    {
        public static event Action<int> WantedChanged;                         // stars 0..5
        public static void RaiseWantedChanged(int stars) => WantedChanged?.Invoke(stars);
        public static event Action<GameObject> PlayerBusted;
        public static void RaisePlayerBusted(GameObject p) => PlayerBusted?.Invoke(p);
        public static event Action<CrimeType, Vector3, GameObject> Crime;     // (type, where, perpetrator)
        public static void RaiseCrime(CrimeType type, Vector3 pos, GameObject perp) => Crime?.Invoke(type, pos, perp);
        public static event Action<string> CutsceneStarted, CutsceneFinished;
        public static void RaiseCutsceneStarted(string id) => CutsceneStarted?.Invoke(id);
        public static void RaiseCutsceneFinished(string id) => CutsceneFinished?.Invoke(id);
        public static event Action<int, int> MoneyChanged;                     // (new total, delta)
        public static void RaiseMoneyChanged(int total, int delta) => MoneyChanged?.Invoke(total, delta);
        public static event Action<string> ObjectiveChanged;                   // HUD objective text ("" = none)
        public static void RaiseObjectiveChanged(string text) => ObjectiveChanged?.Invoke(text);
        public static event Action<string, bool> MissionEnded;                 // (title, passed)
        public static void RaiseMissionEnded(string title, bool passed) => MissionEnded?.Invoke(title, passed);
        public static event Action<GameObject, Vector3, GameObject> Carjacked; // (vehicle, ejected driver position, thief)
        public static void RaiseCarjacked(GameObject vehicle, Vector3 ejectPos, GameObject thief) => Carjacked?.Invoke(vehicle, ejectPos, thief);
        public static event Action<GameObject, GameObject> VehicleEntered; // (driver, vehicle)
        public static event Action<GameObject, GameObject> VehicleExited;
        public static event Action<bool> NightChanged;                      // true = night
        public static event Action<GameObject> PlayerDied;
        public static event Action<GameObject> PlayerRespawned;
        public static event Action<string> InteractionTriggered;            // id of interactable
        public static event Action<Vector3, float, GameObject> Danger;      // (position, radius, source) crashes, gunfire, hits
        public static void RaiseDanger(Vector3 pos, float radius, GameObject source) => Danger?.Invoke(pos, radius, source);

        public static void RaiseVehicleEntered(GameObject d, GameObject v) => VehicleEntered?.Invoke(d, v);
        public static void RaiseVehicleExited(GameObject d, GameObject v) => VehicleExited?.Invoke(d, v);
        public static void RaiseNightChanged(bool night) => NightChanged?.Invoke(night);
        public static void RaisePlayerDied(GameObject p) => PlayerDied?.Invoke(p);
        public static void RaisePlayerRespawned(GameObject p) => PlayerRespawned?.Invoke(p);
        public static void RaiseInteraction(string id) => InteractionTriggered?.Invoke(id);
    }
}
