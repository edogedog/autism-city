using System.Collections;
using System.Collections.Generic;
using SundownCounty.Audio;
using SundownCounty.Core;
using SundownCounty.NPC;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using SundownCounty.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.Police
{
    public enum OfficerState { Chase, Arrest, Shoot, Down }

    /// <summary>
    /// Officer on foot. At 1★ with an unarmed player on foot they try to arrest (stay close for a few seconds → BUSTED).
    /// At 2★+ or against an armed/driving player they keep a firing distance and shoot (accuracy rises with stars).
    /// Investigates the last known position when they lose sight. Killing one is a serious crime.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PoliceOfficer : MonoBehaviour, IDamageable
    {
        public static readonly List<PoliceOfficer> All = new List<PoliceOfficer>();
        public ProceduralHumanoidAnimator anim;
        public SpeechBubble bubble;
        public GameObject pistol, muzzleFlash;
        public float maxHealth = 70f;
        public float arrestTime = 2.5f, arrestRange = 1.8f;

        public OfficerState State { get; private set; }
        public float Health { get; private set; }
        public bool IsAlive => State != OfficerState.Down;
        public float ArrestProgress { get; private set; }

        NavMeshAgent agent; Rigidbody rb;
        Transform player; PlayerWeapons playerWeapons; PlayerHealth playerHealth;
        PoliceUnit unit;
        float nextShot, nextLine;
        AudioSource sfx;
        static readonly string[] Freeze = { "Freeze! Sundown County Sheriff!", "Hands where I can see 'em!", "Get on the ground!", "Don't make this worse, pal!" };
        static readonly string[] Fire = { "Shots fired! Shots fired!", "Take him down!", "Suspect is armed!", "Requesting backup!" };

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>(); rb = GetComponent<Rigidbody>();
            if (anim) anim.speedSource = () => agent && agent.enabled ? agent.velocity.magnitude : 0f;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1f; sfx.maxDistance = 100f; sfx.playOnAwake = false;
        }
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void Activate(Transform target, PoliceUnit from)
        {
            player = target; unit = from;
            playerWeapons = target ? target.GetComponent<PlayerWeapons>() : null;
            playerHealth = target ? target.GetComponent<PlayerHealth>() : null;
            Health = maxHealth; State = OfficerState.Chase; ArrestProgress = 0f;
            agent.enabled = true; agent.speed = 5f;
            if (rb) rb.isKinematic = true;
            Say(Freeze);
        }

        public bool CanSee(Vector3 p, float range)
        {
            if (!IsAlive) return false;
            Vector3 eye = transform.position + Vector3.up * 1.6f;
            if ((p - eye).sqrMagnitude > range * range) return false;
            return !Physics.Linecast(eye, p, out var hit, ~(1 << GameLayers.Pedestrian), QueryTriggerInteraction.Ignore)
                   || (player && (hit.collider.transform.IsChildOf(player) || (player.parent && hit.rigidbody && hit.rigidbody == player.GetComponentInParent<Rigidbody>())));
        }

        void Update()
        {
            if (!IsAlive || !agent.enabled || !agent.isOnNavMesh || !player) return;
            var ws = WantedSystem.Instance;
            if (ws == null || ws.Stars == 0) { agent.ResetPath(); if (pistol) pistol.SetActive(false); if (anim) anim.aimOverride = false; return; }

            bool inCar = player.parent != null;
            bool armed = playerWeapons && playerWeapons.IsArmed;
            bool lethal = ws.Stars >= 2 || armed || inCar;
            Vector3 target = ws.PlayerSeen ? player.position : ws.LastKnownPosition;
            float d = Vector3.Distance(transform.position, target);
            bool sees = CanSee(player.position + Vector3.up, 45f);

            if (!lethal && !inCar)
            {
                // Arrest attempt.
                State = d < arrestRange + 0.5f ? OfficerState.Arrest : OfficerState.Chase;
                if (pistol) pistol.SetActive(false);
                if (anim) anim.aimOverride = false;
                agent.stoppingDistance = 1.1f;
                agent.SetDestination(target);
                if (State == OfficerState.Arrest && sees)
                {
                    Face(player.position);
                    ArrestProgress += Time.deltaTime;
                    if (Time.time > nextLine) Say(Freeze);
                    if (ArrestProgress >= arrestTime) { ArrestProgress = 0f; ws.Bust(); }
                }
                else ArrestProgress = Mathf.Max(0f, ArrestProgress - Time.deltaTime * 0.5f);
                return;
            }

            // Lethal force: hold a firing distance and shoot while in sight.
            State = OfficerState.Shoot; ArrestProgress = 0f;
            if (pistol) pistol.SetActive(true);
            if (anim) anim.aimOverride = sees;
            agent.stoppingDistance = 0.5f;
            if (!sees || d > 16f) agent.SetDestination(target);
            else if (d < 6f) agent.SetDestination(transform.position + (transform.position - target).normalized * 3f);
            else agent.ResetPath();
            if (sees)
            {
                Face(player.position);
                if (Time.time >= nextShot)
                {
                    nextShot = Time.time + Random.Range(0.8f, 1.4f) / (1f + 0.15f * ws.Stars);
                    Shoot(ws.Stars, inCar);
                }
            }
        }

        void Shoot(int stars, bool inCar)
        {
            Vector3 from = pistol ? pistol.transform.position : transform.position + Vector3.up * 1.4f;
            Vector3 to = player.position + Vector3.up * 1.1f;
            float dist = Vector3.Distance(from, to);
            float chance = Mathf.Clamp01((0.25f + 0.07f * stars) * (1f - dist / 45f));
            if (Random.value < chance)
            {
                if (inCar) { var car = player.GetComponentInParent<VehicleController>(); if (car) car.TakeDamage(new DamageInfo { Amount = 35f, Point = to, Source = gameObject }); }
                else if (playerHealth) playerHealth.TakeDamage(new DamageInfo { Amount = 6f + stars, Point = to, Direction = (to - from).normalized, Source = gameObject });
            }
            sfx.pitch = Random.Range(0.92f, 1.06f);
            sfx.PlayOneShot(SynthAudio.Pistol);
            if (muzzleFlash) StartCoroutine(Flash());
            GameEvents.RaiseDanger(transform.position, 30f, gameObject);
            if (Time.time > nextLine) Say(Fire);
        }

        IEnumerator Flash() { muzzleFlash.SetActive(true); yield return new WaitForSeconds(0.05f); muzzleFlash.SetActive(false); }

        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 8f * Time.deltaTime);
        }

        void Say(string[] pool) { nextLine = Time.time + 4f; if (bubble) bubble.Say(pool[Random.Range(0, pool.Length)], 2.5f); }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health -= info.Amount;
            bool byPlayer = info.Source && info.Source.CompareTag("Player");
            if (Health <= 0f)
            {
                if (byPlayer) GameEvents.RaiseCrime(CrimeType.KillCop, transform.position, info.Source);
                StartCoroutine(Down(info.Direction * 4f + Vector3.up * 2f));
            }
            else if (byPlayer) GameEvents.RaiseCrime(CrimeType.AttackCop, transform.position, info.Source);
        }

        /// <summary>Forwarded from the hit trigger: getting run over.</summary>
        public void OnHitTrigger(Collider other)
        {
            if (!IsAlive) return;
            var vrb = other.attachedRigidbody;
            if (vrb && vrb.GetComponent<VehicleController>() && vrb.linearVelocity.magnitude > 5f)
            {
                bool playerCar = player && player.parent && vrb.transform == player.GetComponentInParent<VehicleController>()?.transform;
                TakeDamage(new DamageInfo { Amount = vrb.linearVelocity.magnitude * 8f, Direction = vrb.linearVelocity.normalized, Source = playerCar ? player.gameObject : vrb.gameObject });
            }
        }

        IEnumerator Down(Vector3 impulse)
        {
            State = OfficerState.Down;
            agent.enabled = false;
            if (anim) { anim.aimOverride = false; anim.enabled = false; }
            if (pistol) pistol.SetActive(false);
            if (rb) { rb.isKinematic = false; rb.AddForce(impulse, ForceMode.VelocityChange); rb.AddTorque(Random.onUnitSphere * 6f, ForceMode.VelocityChange); }
            yield return new WaitForSeconds(25f);
            Destroy(gameObject);
        }
    }
}
