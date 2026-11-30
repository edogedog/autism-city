using SundownCounty.Core;
using SundownCounty.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.NPC
{
    public enum DogState { Waiting, Following, InVehicle, Released }

    /// <summary>
    /// Mission dog: waits at the pet store until collected (E), follows the player on foot, hops into the passenger
    /// seat when the player drives, and can be released to run at a target and bark.
    /// Placeholder primitive body with procedural trot + tail wag.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class DogCompanion : MonoBehaviour, IInteractable
    {
        public Transform[] legs = new Transform[4];
        public Transform tail, head;
        public SpeechBubble bubble;
        public bool collectable;            // mission enables pickup

        public DogState State { get; private set; } = DogState.Waiting;
        public event System.Action Collected;

        NavMeshAgent agent;
        Transform player;
        VehicleController car;
        Vector3 releaseTarget;
        float phase, nextBark;

        void Awake() { agent = GetComponent<NavMeshAgent>(); }

        void OnEnable() { GameEvents.VehicleEntered += OnEntered; GameEvents.VehicleExited += OnExited; }
        void OnDisable() { GameEvents.VehicleEntered -= OnEntered; GameEvents.VehicleExited -= OnExited; }

        void Start() { var p = GameObject.FindWithTag("Player"); player = p ? p.transform : null; }

        // ---- IInteractable (collect)
        public InteractKey Key => InteractKey.Interact;
        public string Prompt => "Press E to take the dog";
        public Transform InteractionPoint => transform;
        public bool CanInteract(GameObject who) => collectable && State == DogState.Waiting;
        public void Interact(GameObject who)
        {
            player = who.transform;
            State = DogState.Following;
            collectable = false;
            Bark("WOOF!");
            Collected?.Invoke();
        }

        void OnEntered(GameObject driver, GameObject vehicle)
        {
            if (State != DogState.Following || !driver.CompareTag("Player")) return;
            if (Vector3.Distance(transform.position, vehicle.transform.position) > 25f) return;
            car = vehicle.GetComponent<VehicleController>();
            EnterCar();
        }

        void OnExited(GameObject driver, GameObject vehicle)
        {
            if (State != DogState.InVehicle || !driver.CompareTag("Player")) return;
            Vector3 p = car && car.passengerExit ? car.passengerExit.position : driver.transform.position + Vector3.right;
            transform.SetParent(null, true);
            if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) p = hit.position;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, transform.eulerAngles.y, 0));
            agent.enabled = true; agent.Warp(p);
            State = DogState.Following;
            car = null;
        }

        void EnterCar()
        {
            agent.enabled = false;
            State = DogState.InVehicle;
            Transform seat = car.driverSeat;
            transform.SetParent(car.transform, true);
            // Passenger seat = driver seat mirrored across the car's centre line, a bit higher (dog sits up).
            Vector3 local = seat ? new Vector3(-seat.localPosition.x, seat.localPosition.y + 0.25f, seat.localPosition.z) : new Vector3(0.4f, 0.6f, 0);
            transform.localPosition = local;
            transform.localRotation = Quaternion.identity;
        }

        /// <summary>Teleport next to a point (checkpoint restarts).</summary>
        public void WarpTo(Vector3 p)
        {
            if (State == DogState.InVehicle) { transform.SetParent(null, true); State = DogState.Following; }
            if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) p = hit.position;
            transform.position = p;
            agent.enabled = true; agent.Warp(p);
        }

        /// <summary>Send the dog running at a target (e.g. a doorstep); it barks there.</summary>
        public void Release(Vector3 target)
        {
            if (State == DogState.InVehicle) WarpTo(transform.position);
            State = DogState.Released;
            releaseTarget = target;
            agent.enabled = true; agent.speed = 6.5f;
            if (agent.isOnNavMesh) agent.SetDestination(target);
            Bark("GRRR... WOOF!");
        }

        public void SetWaiting(Vector3 at)
        {
            transform.SetParent(null, true);
            State = DogState.Waiting;
            WarpTo(at);
        }

        void Update()
        {
            float speed = 0f;
            if (State == DogState.Following && player && agent.enabled && agent.isOnNavMesh)
            {
                // Player might be in a car we didn't board (too far): just follow on foot.
                Vector3 target = player.position;
                float d = Vector3.Distance(transform.position, target);
                agent.speed = d > 8f ? 7.5f : 3.5f;
                if (d > 2.4f) agent.SetDestination(target); else agent.ResetPath();
                if (d > 60f) WarpTo(target - player.forward * 2f); // caught up off-screen
                speed = agent.velocity.magnitude;
            }
            else if (State == DogState.Released && agent.enabled)
            {
                speed = agent.velocity.magnitude;
                if (!agent.pathPending && agent.remainingDistance < 1.2f && Time.time > nextBark) { nextBark = Time.time + 1.6f; Bark("WOOF! WOOF!"); }
            }
            else if (State == DogState.Waiting && Time.time > nextBark && player && Vector3.Distance(player.position, transform.position) < 8f)
            {
                nextBark = Time.time + 4f; Bark("Woof?");
            }

            // Procedural trot + wag.
            phase += Time.deltaTime * (2f + speed * 3f);
            float swing = Mathf.Clamp01(speed / 3f) * 35f;
            for (int i = 0; i < legs.Length; i++)
                if (legs[i]) legs[i].localRotation = Quaternion.Euler(Mathf.Sin(phase + (i % 2 == 0 ? 0 : Mathf.PI) + (i < 2 ? 0 : Mathf.PI * 0.5f)) * swing, 0, 0);
            if (tail) tail.localRotation = Quaternion.Euler(-40f, Mathf.Sin(Time.time * (State == DogState.Released ? 6f : 12f)) * 35f, 0);
            if (head) head.localRotation = Quaternion.Euler(Mathf.Sin(phase * 0.5f) * 4f, 0, 0);
        }

        void Bark(string s) { if (bubble) bubble.Say(s, 1.5f); }
    }
}
