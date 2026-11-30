using System.Collections;
using SundownCounty.Core;
using SundownCounty.NPC;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.Combat
{
    public enum BrawlerState { Idle, Chase, Attack, Stagger, Down }

    /// <summary>
    /// Hostile melee fighter (mission enemies, e.g. the Perros crew). Chases the player on foot, throws punches,
    /// staggers when hit, gets knocked out by fists or vehicles. Raises <see cref="Defeated"/> once.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyBrawler : MonoBehaviour, IDamageable
    {
        public float maxHealth = 60f;
        public float punchDamage = 7f;
        public float punchRange = 1.5f;
        public float punchCooldown = 1.15f;
        public float runSpeed = 4.6f;
        public ProceduralHumanoidAnimator anim;
        public SpeechBubble bubble;

        public event System.Action<EnemyBrawler> Defeated;
        public BrawlerState State { get; private set; }
        public float Health { get; private set; }
        public bool IsAlive => State != BrawlerState.Down;

        static readonly string[] Taunts = { "You're on Perros turf!", "Get him!", "Who sent you?!", "Wrong house, fool!", "Is that a DOG?!" };
        static readonly string[] Hurt = { "Ugh!", "Oof!", "My face!", "Lucky shot!" };

        NavMeshAgent agent; Rigidbody rb;
        Transform player; PlayerHealth playerHealth;
        float nextPunch, staggerUntil, nextTaunt;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            rb = GetComponent<Rigidbody>();
            if (anim) anim.speedSource = () => agent && agent.enabled ? agent.velocity.magnitude : 0f;
        }

        public void Activate(Transform target)
        {
            Health = maxHealth;
            player = target;
            playerHealth = target ? target.GetComponent<PlayerHealth>() : null;
            State = BrawlerState.Chase;
            agent.enabled = true; agent.speed = runSpeed; agent.stoppingDistance = punchRange * 0.8f;
            if (rb) rb.isKinematic = true;
            nextTaunt = Time.time + Random.Range(0.2f, 1.5f);
        }

        void Update()
        {
            if (State == BrawlerState.Down || !agent.enabled || !agent.isOnNavMesh || !player) return;
            if (State == BrawlerState.Stagger) { if (Time.time > staggerUntil) State = BrawlerState.Chase; else return; }

            Vector3 target = player.position;
            bool playerDriving = player.parent != null; // seated in a vehicle
            float dist = Vector3.Distance(transform.position, target);
            if (Time.time > nextTaunt) { nextTaunt = Time.time + Random.Range(3f, 6f); Say(Taunts, 2.2f); }

            if (playerDriving)
            {
                // Don't stand in front of a moving car: back off from it.
                var car = player.GetComponentInParent<VehicleController>();
                if (car && car.SpeedKmh > 15f && dist < 14f)
                {
                    Vector3 away = (transform.position - car.transform.position); away.y = 0;
                    if (NavMesh.SamplePosition(transform.position + away.normalized * 8f, out var h, 4f, NavMesh.AllAreas)) agent.SetDestination(h.position);
                    return;
                }
            }

            if (dist > punchRange || playerDriving)
            {
                State = BrawlerState.Chase;
                agent.isStopped = false;
                agent.SetDestination(target);
            }
            else
            {
                State = BrawlerState.Attack;
                agent.isStopped = true;
                Vector3 to = target - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
                if (Time.time >= nextPunch)
                {
                    nextPunch = Time.time + punchCooldown * Random.Range(0.85f, 1.2f);
                    if (anim) anim.TriggerPunch();
                    StartCoroutine(LandPunch());
                }
            }
        }

        IEnumerator LandPunch()
        {
            yield return new WaitForSeconds(0.14f);
            if (State == BrawlerState.Down || !player) yield break;
            if (Vector3.Distance(transform.position, player.position) <= punchRange + 0.3f && playerHealth && player.parent == null)
                playerHealth.TakeDamage(new DamageInfo { Amount = punchDamage, Point = player.position + Vector3.up, Direction = transform.forward, Source = gameObject });
        }

        public void TakeDamage(DamageInfo info)
        {
            if (State == BrawlerState.Down) return;
            Health -= info.Amount;
            if (Health <= 0f) { StartCoroutine(KnockOut(info.Direction * 4f + Vector3.up * 2f)); return; }
            Say(Hurt, 1.2f);
            State = BrawlerState.Stagger; staggerUntil = Time.time + 0.45f;
            if (agent.isOnNavMesh) { agent.isStopped = true; agent.Move(info.Direction.normalized * 0.4f); agent.isStopped = false; }
        }

        /// <summary>Forwarded from the HitTrigger child: vehicles flatten brawlers.</summary>
        public void OnHitTrigger(Collider other)
        {
            if (State == BrawlerState.Down) return;
            var vrb = other.attachedRigidbody;
            if (vrb && vrb.GetComponent<VehicleController>() && vrb.linearVelocity.magnitude > 4f)
                StartCoroutine(KnockOut(vrb.linearVelocity * 0.6f + Vector3.up * 3f));
        }

        IEnumerator KnockOut(Vector3 impulse)
        {
            State = BrawlerState.Down;
            agent.enabled = false;
            if (anim) anim.enabled = false;
            if (rb)
            {
                rb.isKinematic = false;
                rb.AddForce(impulse, ForceMode.VelocityChange);
                rb.AddTorque(Random.onUnitSphere * 6f, ForceMode.VelocityChange);
            }
            GameEvents.RaiseDanger(transform.position, 15f, gameObject);
            Defeated?.Invoke(this);
            yield return new WaitForSeconds(30f);
            Destroy(gameObject);
        }

        void Say(string[] pool, float s) { if (bubble) bubble.Say(pool[Random.Range(0, pool.Length)], s); }
    }
}
