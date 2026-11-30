using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.Economy;
using SundownCounty.World;
using UnityEngine;

namespace SundownCounty.Missions
{
    /// <summary>
    /// Owns the mission marker and runs missions. Missions are components deriving from <see cref="MissionBase"/>
    /// (add a new component + id to add a mission). Handles fail-on-death and checkpoint restarts.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public MissionBase[] missions;
        public Transform marker;               // beam + ring shown at the current objective
        public string autoStartMission = "doncul_intro";

        public static MissionManager Instance { get; private set; }
        public MissionBase Active { get; private set; }
        public static Vector3? CurrentTarget { get; private set; }
        public readonly HashSet<string> Completed = new HashSet<string>();

        public PlayerWallet Wallet { get; private set; }
        public GameObject Player { get; private set; }

        void OnEnable() { Instance = this; GameEvents.PlayerDied += OnPlayerDied; GameEvents.PlayerRespawned += OnPlayerRespawned; GameEvents.PlayerBusted += OnPlayerBusted; }
        void OnDisable() { if (Instance == this) Instance = null; GameEvents.PlayerDied -= OnPlayerDied; GameEvents.PlayerRespawned -= OnPlayerRespawned; GameEvents.PlayerBusted -= OnPlayerBusted; }

        void OnPlayerBusted(GameObject p)
        {
            if (!Active) return;
            OnPlayerDied(p);                 // same as dying: mission failed…
            StartCoroutine(RetryAfter(2.5f)); // …then retry from the checkpoint
        }

        System.Collections.IEnumerator RetryAfter(float s) { yield return new WaitForSeconds(s); OnPlayerRespawned(Player); }

        void Start()
        {
            Player = GameObject.FindWithTag("Player");
            Wallet = Player ? Player.GetComponent<PlayerWallet>() : null;
            SetMarker(null);
            if (!string.IsNullOrEmpty(autoStartMission)) StartMission(autoStartMission);
        }

        public MissionBase Get(string id) { foreach (var m in missions) if (m && m.missionId == id) return m; return null; }

        /// <summary>Restore mission progress from a save.</summary>
        public void ApplySave(IEnumerable<string> completed, string active, int checkpoint)
        {
            if (Active) { Active.Abort(); Active = null; }
            Completed.Clear();
            foreach (var c in completed) Completed.Add(c);
            SetMarker(null); SetObjective("");
            if (!string.IsNullOrEmpty(active) && !Completed.Contains(active)) StartMission(active, checkpoint);
            else if (!string.IsNullOrEmpty(autoStartMission) && !Completed.Contains(autoStartMission)) StartMission(autoStartMission);
        }

        public void StartMission(string id, int checkpoint = 0)
        {
            var m = Get(id);
            if (!m || Completed.Contains(id)) return;
            if (Active) Active.Abort();
            Active = m;
            m.Begin(this, checkpoint);
        }

        public void SetMarker(Vector3? pos)
        {
            CurrentTarget = pos;
            if (!marker) return;
            marker.gameObject.SetActive(pos.HasValue);
            if (pos.HasValue) marker.position = pos.Value;
        }

        public void SetObjective(string text) => GameEvents.RaiseObjectiveChanged(text);

        internal void MissionPassed(MissionBase m, int reward)
        {
            Completed.Add(m.missionId);
            if (Wallet && reward > 0) Wallet.Add(reward);
            SetMarker(null); SetObjective("");
            GameEvents.RaiseMissionEnded(m.title, true);
            if (Active == m) Active = null;
        }

        void OnPlayerDied(GameObject p)
        {
            if (!Active) return;
            Active.Abort();
            SetMarker(null); SetObjective("");
            GameEvents.RaiseMissionEnded(Active.title, false);
        }

        void OnPlayerRespawned(GameObject p)
        {
            if (!Active) return;
            var m = Active;
            m.Begin(this, m.Checkpoint); // retry from the last checkpoint
        }
    }
}
