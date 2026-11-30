using System.Collections;
using SundownCounty.CameraSystem;
using SundownCounty.Core;
using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.Vehicles
{
    /// <summary>
    /// F near a vehicle: walk to the driver door, get in (short scripted move), drive; F again to exit.
    /// Works on any vehicle — parked, owned or (later) NPC-driven, which is how theft works.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public class VehicleEntry : MonoBehaviour, IInteractable
    {
        public float entryDuration = 0.55f;

        VehicleController vehicle;
        GameObject driver;
        bool busy;

        public InteractKey Key => InteractKey.Vehicle;
        public string Prompt => "Press F to enter " + (vehicle && vehicle.definition ? vehicle.definition.displayName : "vehicle");
        public Transform InteractionPoint => vehicle ? vehicle.driverExit : transform;

        void Awake() { vehicle = GetComponent<VehicleController>(); }

        public bool CanInteract(GameObject who) => !busy && driver == null;

        public void Interact(GameObject who)
        {
            if (!busy && driver == null) StartCoroutine(EnterRoutine(who));
        }

        IEnumerator EnterRoutine(GameObject who)
        {
            busy = true;
            // Carjacking: an AI driver is thrown out before the player gets in.
            var ai = GetComponent<IVehicleAI>();
            if (ai != null && ai.IsDriving)
            {
                Vector3 eject = ai.Carjack();
                GameEvents.RaiseCarjacked(gameObject, eject, who);
                GameEvents.RaiseDanger(transform.position, 14f, who);
                GameEvents.RaiseCrime(CrimeType.Carjack, transform.position, who);
            }
            var motor = who.GetComponent<PlayerMotor>();
            var cc = who.GetComponent<CharacterController>();
            var interactor = who.GetComponent<PlayerInteractor>();
            if (motor) motor.enabled = false;
            if (cc) cc.enabled = false;
            if (interactor) interactor.Suppressed = true;

            // Step to the door, then slide into the seat.
            Vector3 start = who.transform.position; Quaternion startRot = who.transform.rotation;
            Transform door = vehicle.driverExit ? vehicle.driverExit : transform;
            yield return Move(who.transform, start, startRot, door.position, Quaternion.LookRotation(transform.forward), entryDuration * 0.6f);
            Transform seat = vehicle.driverSeat ? vehicle.driverSeat : transform;
            yield return MoveLocalToSeat(who.transform, seat, entryDuration);

            SetVisible(who, false);
            who.transform.SetParent(seat, true);
            who.transform.localPosition = Vector3.zero;
            who.transform.localRotation = Quaternion.identity;

            driver = who;
            vehicle.HasDriver = true;
            var cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (cam) cam.SetVehicle(GetComponent<Rigidbody>());
            GameEvents.RaiseVehicleEntered(who, gameObject);
            busy = false;
        }

        IEnumerator ExitRoutine()
        {
            busy = true;
            var who = driver;
            vehicle.HasDriver = false;
            vehicle.Throttle = 0; vehicle.Steer = 0;
            who.transform.SetParent(null, true);

            Transform exit = vehicle.driverExit ? vehicle.driverExit : transform;
            Vector3 exitPos = exit.position;
            // If the driver door is blocked, use the passenger side.
            if (Physics.CheckCapsule(exitPos + Vector3.up * 0.4f, exitPos + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore)
                && vehicle.passengerExit)
                exitPos = vehicle.passengerExit.position;
            // Snap to ground below the exit point.
            if (Physics.Raycast(exitPos + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
                exitPos.y = hit.point.y;

            yield return Move(who.transform, who.transform.position, who.transform.rotation, exitPos,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up)), entryDuration * 0.7f);

            var motor = who.GetComponent<PlayerMotor>();
            var cc = who.GetComponent<CharacterController>();
            var interactor = who.GetComponent<PlayerInteractor>();
            SetVisible(who, true);
            if (cc) cc.enabled = true;
            if (motor) { motor.enabled = true; motor.Teleport(exitPos + Vector3.up * 0.05f, who.transform.rotation); }
            if (interactor) interactor.Suppressed = false;

            var cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (cam) cam.SetOnFoot();
            driver = null;
            GameEvents.RaiseVehicleExited(who, gameObject);
            busy = false;
        }

        /// <summary>Instantly put the driver back on foot beside the car (loading a save, scripted events).</summary>
        public void ForceExit()
        {
            if (driver == null) return;
            StopAllCoroutines();
            var who = driver;
            vehicle.HasDriver = false; vehicle.Throttle = 0; vehicle.Steer = 0;
            who.transform.SetParent(null, true);
            Vector3 exitPos = vehicle.driverExit ? vehicle.driverExit.position : transform.position + transform.right * -2f;
            var motor = who.GetComponent<PlayerMotor>();
            var cc = who.GetComponent<CharacterController>();
            var interactor = who.GetComponent<PlayerInteractor>();
            SetVisible(who, true);
            if (cc) cc.enabled = true;
            if (motor) { motor.enabled = true; motor.Teleport(exitPos + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, Vector3.up))); }
            if (interactor) interactor.Suppressed = false;
            var cam = FindAnyObjectByType<ThirdPersonCamera>(); if (cam) cam.SetOnFoot();
            driver = null; busy = false;
            GameEvents.RaiseVehicleExited(who, gameObject);
        }

        static IEnumerator Move(Transform t, Vector3 a, Quaternion ra, Vector3 b, Quaternion rb, float dur)
        {
            for (float e = 0; e < dur; e += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, e / dur);
                t.SetPositionAndRotation(Vector3.Lerp(a, b, k), Quaternion.Slerp(ra, rb, k));
                yield return null;
            }
            t.SetPositionAndRotation(b, rb);
        }

        static IEnumerator MoveLocalToSeat(Transform t, Transform seat, float dur)
        {
            Vector3 a = t.position; Quaternion ra = t.rotation;
            for (float e = 0; e < dur; e += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, e / dur);
                t.SetPositionAndRotation(Vector3.Lerp(a, seat.position, k), Quaternion.Slerp(ra, seat.rotation, k));
                yield return null;
            }
        }

        void Update()
        {
            if (driver == null || busy) return;
            var input = driver.GetComponent<PlayerInputReader>();
            if (!input) return;
            vehicle.Throttle = input.Move.y;
            vehicle.Steer = input.Move.x;
            vehicle.Handbrake = input.Handbrake;
            if (input.LightsPressed) vehicle.ToggleLights();
            if (input.VehiclePressed && vehicle.SpeedKmh < 25f) StartCoroutine(ExitRoutine());
        }

        public bool IsDriver(GameObject who) => driver == who;

        static void SetVisible(GameObject who, bool visible)
        {
            foreach (var r in who.GetComponentsInChildren<Renderer>()) r.enabled = visible;
        }
    }
}
