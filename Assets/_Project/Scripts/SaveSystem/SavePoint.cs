using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.SaveSystem
{
    /// <summary>Safehouse save marker: E to save. Also sleeps through to the next evening if you like the sunset.</summary>
    public class SavePoint : MonoBehaviour, IInteractable
    {
        public InteractKey Key => InteractKey.Interact;
        public string Prompt => "Press E to save the game";
        public Transform InteractionPoint => transform;
        public bool CanInteract(GameObject who) => SaveManager.Instance;
        public void Interact(GameObject who)
        {
            bool ok = SaveManager.Instance && SaveManager.Instance.Save();
            var hud = FindAnyObjectByType<SundownCounty.UI.HUDController>();
            if (hud) hud.Notify(ok ? "Game saved." : "Save failed!", 2.5f);
        }
    }
}
