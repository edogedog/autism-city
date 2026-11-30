using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.Economy;
using SundownCounty.NPC;
using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.Police
{
    /// <summary>
    /// Five-star wanted level. Crimes only count when witnessed: civilians who can see it report after a short delay,
    /// police who see or hear it react immediately. Police hunt the LAST KNOWN position (never the live position) and
    /// stars clear after staying unseen long enough. Busted / Wasted reset the level.
    /// </summary>
    public class WantedSystem : MonoBehaviour
    {
        public Transform stationRespawn;
        public int bustFine = 100;
        public float civilianWitnessRange = 28f, policeSightRange = 55f, gunfireHearingRange = 70f, reportDelay = 2.5f;

        public static WantedSystem Instance { get; private set; }
        public int Stars { get; private set; }
        public Vector3 LastKnownPosition { get; private set; }
        public bool PlayerSeen { get; private set; }
        public float TimeSinceSeen { get; private set; }
        public float EscapeTime => 10f + 6f * Stars;
        /// <summary>Radius around the last known position that police search; escaping requires leaving it.</summary>
        public float SearchRadius => 35f + 15f * Stars;
        int copKills;
        Transform player;
        struct PendingReport { public CrimeType type; public Vector3 pos; public float at; }
        readonly List<PendingReport> pending = new List<PendingReport>();

        void OnEnable()
        {
            Instance = this;
            GameEvents.Crime += OnCrime;
            GameEvents.PlayerDied += OnPlayerDied;
        }
        void OnDisable()
        {
            if (Instance == this) Instance = null;
            GameEvents.Crime -= OnCrime;
            GameEvents.PlayerDied -= OnPlayerDied;
        }
        void Start() { var p = GameObject.FindWithTag("Player"); player = p ? p.transform : null; }

        public static int MinStars(CrimeType t) => t switch
        {
            CrimeType.Gunfire => 1, CrimeType.Assault => 1, CrimeType.Carjack => 1, CrimeType.VehicleDamage => 1,
            CrimeType.Robbery => 2, CrimeType.Murder => 2, CrimeType.AttackCop => 3, CrimeType.KillCop => 4, _ => 1
        };

        void OnCrime(CrimeType type, Vector3 pos, GameObject perp)
        {
            if (!perp || !perp.CompareTag("Player")) return;
            if (type == CrimeType.KillCop) copKills++;
            // Police: see it (line of sight) or hear gunfire nearby → immediate.
            if (PoliceCanSee(pos, policeSightRange) || (type == CrimeType.Gunfire && PoliceNear(pos, gunfireHearingRange)) || type >= CrimeType.AttackCop)
            { Raise(type, pos); return; }
            // Robberies are always called in (the clerk / store alarm).
            if (type == CrimeType.Robbery) { pending.Add(new PendingReport { type = type, pos = pos, at = Time.time + reportDelay }); return; }
            // Civilians who can see it call it in after a moment.
            if (CivilianWitness(pos)) pending.Add(new PendingReport { type = type, pos = pos, at = Time.time + reportDelay });
        }

        void Raise(CrimeType type, Vector3 pos)
        {
            int target = MinStars(type);
            if (type == CrimeType.Murder && Stars >= 2) target = Stars + 1;     // repeated killing escalates
            if (type == CrimeType.KillCop) target = Mathf.Max(target, 3 + copKills);
            SetStars(Mathf.Clamp(Mathf.Max(Stars, target), 0, 5), player ? player.position : pos);
        }

        /// <summary>Set the level directly (missions, tests, debug).</summary>
        public void SetStars(int stars, Vector3 lastKnown)
        {
            stars = Mathf.Clamp(stars, 0, 5);
            LastKnownPosition = lastKnown;
            TimeSinceSeen = 0f;
            if (stars == Stars) return;
            Stars = stars;
            if (stars == 0) { pending.Clear(); copKills = 0; }
            GameEvents.RaiseWantedChanged(stars);
        }

        public void Clear() => SetStars(0, LastKnownPosition);

        void Update()
        {
            for (int i = pending.Count - 1; i >= 0; i--)
                if (Time.time >= pending[i].at) { Raise(pending[i].type, pending[i].pos); pending.RemoveAt(i); }

            if (Stars == 0 || !player) { PlayerSeen = false; return; }
            PlayerSeen = PoliceCanSee(player.position + Vector3.up, policeSightRange);
            if (PlayerSeen) { LastKnownPosition = player.position; TimeSinceSeen = 0f; }
            else
            {
                // Only counts once you're outside the search zone (staying at the scene keeps the heat on).
                Vector3 off = player.position - LastKnownPosition; off.y = 0;
                if (off.magnitude > SearchRadius) TimeSinceSeen += Time.deltaTime; else TimeSinceSeen = Mathf.Max(0f, TimeSinceSeen - Time.deltaTime);
                if (TimeSinceSeen > EscapeTime) Clear();   // lost them
            }
        }

        // ---------------------------------------------------------------- witnesses
        bool PoliceCanSee(Vector3 pos, float range)
        {
            foreach (var o in PoliceOfficer.All) if (o && o.IsAlive && o.CanSee(pos, range)) return true;
            foreach (var u in PoliceUnit.All) if (u && u.CanSee(pos, range)) return true;
            return false;
        }

        bool PoliceNear(Vector3 pos, float range)
        {
            foreach (var o in PoliceOfficer.All) if (o && (o.transform.position - pos).sqrMagnitude < range * range) return true;
            foreach (var u in PoliceUnit.All) if (u && (u.transform.position - pos).sqrMagnitude < range * range) return true;
            return false;
        }

        bool CivilianWitness(Vector3 pos)
        {
            var pm = FindAnyObjectByType<PedestrianManager>();
            if (!pm) return false;
            foreach (var p in pm.Active)
            {
                if (!p || !p.IsAlive) continue;
                Vector3 eye = p.transform.position + Vector3.up * 1.6f;
                if ((eye - pos).sqrMagnitude > civilianWitnessRange * civilianWitnessRange) continue;
                if (!Physics.Linecast(eye, pos + Vector3.up, out var hit, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore)
                    || (player && hit.collider.transform.IsChildOf(player))) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- busted / wasted
        public void Bust()
        {
            if (!player) return;
            GameEvents.RaisePlayerBusted(player.gameObject);
            var wallet = player.GetComponent<PlayerWallet>();
            if (wallet) wallet.Add(-Mathf.Min(bustFine, wallet.Money));
            var motor = player.GetComponent<PlayerMotor>();
            if (motor && stationRespawn) motor.Teleport(stationRespawn.position, stationRespawn.rotation);
            var cam = FindAnyObjectByType<SundownCounty.CameraSystem.ThirdPersonCamera>();
            if (cam) cam.SnapBehind(player);
            Clear();
            FindAnyObjectByType<PoliceManager>()?.StandDown();
        }

        void OnPlayerDied(GameObject p) { Clear(); FindAnyObjectByType<PoliceManager>()?.StandDown(); }
    }
}
