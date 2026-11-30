using UnityEngine;

namespace SundownCounty.NPC
{
    /// <summary>Trigger volume around a pedestrian that detects being hit by cars or shoved by the player.</summary>
    public class PedestrianHitTrigger : MonoBehaviour
    {
        PedestrianAI owner;
        void Awake() { owner = GetComponentInParent<PedestrianAI>(); }
        void OnTriggerEnter(Collider other) { if (owner) owner.OnHitTrigger(other); }
    }
}
