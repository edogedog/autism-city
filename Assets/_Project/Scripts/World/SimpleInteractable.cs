using System.Collections.Generic;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Generic E-interactable that raises a GameEvent (doorbells, shop counters...).</summary>
    public class SimpleInteractable : MonoBehaviour, IInteractable
    {
        public string interactionId = "doorbell_28";
        public string prompt = "Press E to ring the doorbell";
        public bool singleUse;
        bool used;
        public InteractKey Key => InteractKey.Interact;
        public string Prompt => prompt;
        public Transform InteractionPoint => transform;
        public bool CanInteract(GameObject who) => !(singleUse && used);
        public void Interact(GameObject who)
        {
            used = true;
            GameEvents.RaiseInteraction(interactionId);
            Debug.Log($"[Interaction] {interactionId}");
        }
    }

}
