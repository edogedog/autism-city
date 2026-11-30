using SundownCounty.Audio;
using SundownCounty.Core;
using SundownCounty.NPC;
using SundownCounty.Player;
using SundownCounty.Weapons;
using UnityEngine;

namespace SundownCounty.Economy
{
    public enum ClerkState { Idle, Robbed, Recovered, Emptied, Dead }

    /// <summary>
    /// Store clerk you can rob: aim a gun at them inside the store and they put their hands up and drop cash on the
    /// counter every second while you keep aiming (GTA-style). Stop aiming and they recover and call it in.
    /// Shoot them and there's no payout. The store refills after a cooldown.
    /// </summary>
    public class StoreRobbery : MonoBehaviour, IDamageable
    {
        public string storeName = "Sunny Mart";
        public ProceduralHumanoidAnimator anim;
        public SpeechBubble bubble;
        public Transform cashSpawn;
        public Material cashMaterial;
        public Bounds storeBounds;               // world-space interior volume
        public int drops = 6;
        public Vector2Int dropValue = new Vector2Int(45, 95);
        public float dropInterval = 1.0f;
        public float aimTolerance = 15f;         // degrees from the crosshair
        public float recoverAfter = 2.5f;
        public float cooldown = 240f;

        public ClerkState State { get; private set; }
        public int DropsGiven { get; private set; }
        public bool IsAlive => State != ClerkState.Dead;

        Transform player; PlayerWeapons weapons; PlayerInputReader input;
        float nextDrop, lastAimed, emptiedAt;
        static readonly string[] Pleas = { "Whoa whoa! Take it, take it!", "Don't shoot! I got kids! Well, a cat!", "It's not even my store, man!" };
        static readonly string[] Recover = { "I'm calling the cops!", "The cops are coming, pendejo!", "Security! ...We don't have security." };

        void Start()
        {
            var p = GameObject.FindWithTag("Player");
            if (p) { player = p.transform; weapons = p.GetComponent<PlayerWeapons>(); input = p.GetComponent<PlayerInputReader>(); }
        }

        /// <summary>Debug: which threat conditions currently hold.</summary>
        public string Diagnose()
        {
            var cam = Camera.main;
            Vector3 head = transform.position + Vector3.up * 1.6f;
            float ang = cam ? Vector3.Angle(cam.transform.forward, head - cam.transform.position) : -1f;
            bool inStore = player && storeBounds.Contains(player.position + Vector3.up);
            bool los = player && (!Physics.Linecast(player.position + Vector3.up * 1.4f, head, out var hit, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform));
            string blocker = player && Physics.Linecast(player.position + Vector3.up * 1.4f, head, out var h2, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore) ? h2.collider.name : "-";
            return $"armed={(weapons && weapons.IsArmed)} aim={(input && input.Aim)} inStore={inStore} angle={ang:0.0} los={los} blocker={blocker} state={State}";
        }

        bool BeingThreatened()
        {
            if (!player || !weapons || !weapons.IsArmed || !input || !input.Aim) return false;
            if (!storeBounds.Contains(player.position + Vector3.up)) return false;
            var cam = Camera.main; if (!cam) return false;
            Vector3 head = transform.position + Vector3.up * 1.6f;
            Vector3 to = head - cam.transform.position;
            if (Vector3.Angle(cam.transform.forward, to) > aimTolerance) return false;
            return !Physics.Linecast(player.position + Vector3.up * 1.4f, head, out var hit, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore)
                   || hit.collider.transform.IsChildOf(transform);
        }

        void Update()
        {
            if (State == ClerkState.Dead) return;
            if (State == ClerkState.Emptied && Time.time - emptiedAt > cooldown) { State = ClerkState.Idle; DropsGiven = 0; SetHands(false); }

            bool threat = BeingThreatened();
            if (threat) lastAimed = Time.time;
            switch (State)
            {
                case ClerkState.Idle:
                case ClerkState.Recovered:
                    if (threat)
                    {
                        State = ClerkState.Robbed;
                        SetHands(true);
                        Say(Pleas);
                        nextDrop = Time.time + 0.6f;
                        GameEvents.RaiseCrime(CrimeType.Robbery, transform.position, player.gameObject);
                    }
                    else if (State == ClerkState.Recovered) Face(player);
                    break;
                case ClerkState.Robbed:
                    Face(player);
                    if (Time.time - lastAimed > recoverAfter)
                    {
                        State = ClerkState.Recovered; SetHands(false); Say(Recover);
                        GameEvents.RaiseCrime(CrimeType.Robbery, transform.position, player.gameObject);
                        break;
                    }
                    if (Time.time >= nextDrop && DropsGiven < drops)
                    {
                        nextDrop = Time.time + dropInterval;
                        DropsGiven++;
                        Vector3 p = cashSpawn ? cashSpawn.position : transform.position + transform.forward * 0.8f + Vector3.up;
                        CashPickup.Spawn(p + new Vector3(Random.Range(-0.25f, 0.25f), 0, Random.Range(-0.15f, 0.15f)), Random.Range(dropValue.x, dropValue.y + 1), cashMaterial);
                        AudioSource.PlayClipAtPoint(SynthAudio.Ding, transform.position, 0.4f);
                        if (DropsGiven >= drops) { State = ClerkState.Emptied; emptiedAt = Time.time; if (bubble) bubble.Say("That's ALL of it! Please go!", 3f); }
                    }
                    break;
                case ClerkState.Emptied:
                    break;
            }
        }

        void SetHands(bool up) { if (anim) anim.handsUp = up; }
        void Say(string[] pool) { if (bubble) bubble.Say(pool[Random.Range(0, pool.Length)], 3f); }
        void Face(Transform t)
        {
            if (!t) return;
            Vector3 d = t.position - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 4f * Time.deltaTime);
        }

        public void TakeDamage(DamageInfo info)
        {
            if (State == ClerkState.Dead) return;
            State = ClerkState.Dead;
            SetHands(false);
            if (anim) anim.enabled = false;
            transform.rotation = Quaternion.Euler(-85f, transform.eulerAngles.y, 0);   // slumps behind the counter
            transform.position += Vector3.down * 0.6f;
            if (info.Source) GameEvents.RaiseCrime(CrimeType.Murder, transform.position, info.Source);
            GameEvents.RaiseDanger(transform.position, 25f, info.Source);
        }
    }
}
