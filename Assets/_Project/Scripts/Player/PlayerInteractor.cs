using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.Player
{
    /// <summary>Finds the best nearby IInteractable and triggers it with E (interact) or F (vehicle).</summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public float radius = 2.6f;

        public IInteractable CurrentInteract { get; private set; }
        public IInteractable CurrentVehicle { get; private set; }
        public bool Suppressed { get; set; } // true while driving etc.

        PlayerInputReader input;
        readonly Collider[] hits = new Collider[32];

        void Awake() { input = GetComponent<PlayerInputReader>(); }

        void Update()
        {
            CurrentInteract = CurrentVehicle = null;
            if (Suppressed) return;

            Vector3 origin = transform.position + Vector3.up;
            int n = Physics.OverlapSphereNonAlloc(origin, radius, hits, ~0, QueryTriggerInteraction.Collide);
            float bestI = float.MaxValue, bestV = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var it = hits[i].GetComponentInParent<IInteractable>();
                if (it == null || !it.CanInteract(gameObject)) continue;
                Vector3 p = it.InteractionPoint ? it.InteractionPoint.position : hits[i].transform.position;
                float d = (p - origin).sqrMagnitude;
                if (it.Key == InteractKey.Vehicle) { if (d < bestV) { bestV = d; CurrentVehicle = it; } }
                else if (d < bestI) { bestI = d; CurrentInteract = it; }
            }

            if (input.InteractPressed && CurrentInteract != null) CurrentInteract.Interact(gameObject);
            else if (input.VehiclePressed && CurrentVehicle != null) CurrentVehicle.Interact(gameObject);
        }
    }
}
