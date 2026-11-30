using System.Collections;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.Missions
{
    /// <summary>
    /// Base class for scripted missions: a coroutine with checkpoints. Helpers cover the common objective patterns
    /// (go to a place, wait for an interaction/cutscene/condition) so new missions stay short.
    /// </summary>
    public abstract class MissionBase : MonoBehaviour
    {
        public string missionId;
        public string title;
        public int reward;

        public int Checkpoint { get; protected set; }
        public int Step { get; protected set; }      // fine-grained progress (tests/debug)
        public bool Running { get; private set; }
        protected MissionManager mgr;
        Coroutine routine;
        string lastInteraction, lastCutscene;

        public void Begin(MissionManager manager, int checkpoint)
        {
            mgr = manager;
            Abort();
            Checkpoint = checkpoint;
            Running = true;
            GameEvents.InteractionTriggered += OnInteraction;
            GameEvents.CutsceneFinished += OnCutscene;
            routine = StartCoroutine(Run(checkpoint));
        }

        public void Abort()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (Running) { GameEvents.InteractionTriggered -= OnInteraction; GameEvents.CutsceneFinished -= OnCutscene; }
            Running = false;
            OnAbort();
        }

        protected virtual void OnAbort() { }
        protected abstract IEnumerator Run(int fromCheckpoint);

        protected void Pass()
        {
            GameEvents.InteractionTriggered -= OnInteraction; GameEvents.CutsceneFinished -= OnCutscene;
            Running = false;
            mgr.MissionPassed(this, reward);
        }

        void OnInteraction(string id) => lastInteraction = id;
        void OnCutscene(string id) => lastCutscene = id;

        // ---- helpers
        protected void Objective(string text, Vector3? marker) { mgr.SetObjective(text); mgr.SetMarker(marker); }

        protected IEnumerator WaitNear(Vector3 pos, float radius, System.Func<bool> extra = null)
        {
            while (true)
            {
                var p = mgr.Player ? mgr.Player.transform.position : Vector3.zero;
                Vector3 d = p - pos; d.y = 0;
                if (d.magnitude <= radius && (extra == null || extra())) yield break;
                yield return null;
            }
        }

        protected IEnumerator WaitInteraction(string id)
        {
            lastInteraction = null;
            while (lastInteraction != id) yield return null;
        }

        protected IEnumerator WaitCutscene(string id)
        {
            lastCutscene = null;
            while (lastCutscene != id) yield return null;
        }

        protected Vector3 Loc(string id, Vector3 fallback) => WorldLocations.Get(id, fallback);
    }

    /// <summary>Lookup for WorldLocation ids (scene markers placed by the generator).</summary>
    public static class WorldLocations
    {
        public static Vector3 Get(string id, Vector3 fallback)
        {
            return SundownCounty.World.WorldLocation.Registry.TryGetValue(id, out var t) && t ? t.position : fallback;
        }
        public static Transform GetTransform(string id)
        {
            return SundownCounty.World.WorldLocation.Registry.TryGetValue(id, out var t) ? t : null;
        }
    }
}
