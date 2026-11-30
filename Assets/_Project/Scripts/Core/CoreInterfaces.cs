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

    /// <summary>Global, decoupled game events. Systems subscribe instead of referencing each other.</summary>
    public static class GameEvents
    {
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
