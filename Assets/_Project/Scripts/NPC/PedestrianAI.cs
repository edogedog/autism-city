using System.Collections;
using SundownCounty.Core;
using SundownCounty.Player;
using SundownCounty.Vehicles;
using UnityEngine;
using UnityEngine.AI;

namespace SundownCounty.NPC
{
    public enum PedState { Walk, Idle, Sit, Talk, Flee, Confront, Down, Dead }
    public enum Personality { Calm, Nervous, Aggressive, Chatty }

    /// <summary>
    /// Civilian finite-state machine on a NavMeshAgent. Event-driven reactions (GameEvents.Danger, hits, bumps,
    /// player cars), personality-dependent behaviour and short-term memory of hostility toward the player.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PedestrianAI : MonoBehaviour, IInteractable, IDamageable
    {
        public Personality personality;
        public SpeechBubble bubble;
        public ProceduralHumanoidAnimator anim;
        public float walkSpeed = 1.4f, runSpeed = 5f;
        [Header("Combat (aggressive civilians)")]
        public GameObject pistol;              // hidden prop in the right hand
        public GameObject muzzleFlash;         // flash quad + light, toggled per shot
        public float maxHealth = 45f;
        [Range(0, 1)] public float drawWeaponChance = 0.5f;

        public float Health { get; private set; }
        public bool IsAlive => State != PedState.Down && State != PedState.Dead;
        public bool IsArmed { get; private set; }
        bool armedDecided;
        float nextShot, nextSwing;
        AudioSource sfx;
        static AudioClip gunshotClip;

        public PedState State { get; private set; }
        public bool Despawnable => State == PedState.Dead && Time.time > stateUntil;
        public float Hostility { get; private set; }

        NavMeshAgent agent;
        Rigidbody rb;
        float stateUntil, nextThink, lastLine;
        Vector3 dangerFrom;
        PedestrianAI partner;
        Transform seat;
        int talkStep; bool talkStarter; (string, string) convo;
        Transform player;
        static VehicleController playerVehicle;

        // ---------------------------------------------------------------- lifecycle
        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            rb = GetComponent<Rigidbody>();
            if (anim) anim.speedSource = () => agent && agent.enabled ? agent.velocity.magnitude : 0f;
        }

        void OnEnable()
        {
            GameEvents.Danger += OnDanger;
            GameEvents.VehicleEntered += OnVehicleEntered;
            GameEvents.VehicleExited += OnVehicleExited;
        }

        void OnDisable()
        {
            GameEvents.Danger -= OnDanger;
            GameEvents.VehicleEntered -= OnVehicleEntered;
            GameEvents.VehicleExited -= OnVehicleExited;
            ReleaseSeat();
        }

        static void OnVehicleEntered(GameObject d, GameObject v) { if (d.CompareTag("Player")) playerVehicle = v.GetComponent<VehicleController>(); }
        static void OnVehicleExited(GameObject d, GameObject v) { if (d.CompareTag("Player")) playerVehicle = null; }

        /// <summary>Called by the manager on (re)spawn.</summary>
        public void Activate(Personality p)
        {
            personality = p;
            Hostility = 0; partner = null; seat = null;
            Health = maxHealth; IsArmed = false; armedDecided = false;
            if (anim) anim.aimOverride = false;
            if (pistol) pistol.SetActive(false);
            if (muzzleFlash) muzzleFlash.SetActive(false);
            if (!sfx) { sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1f; sfx.minDistance = 3f; sfx.maxDistance = 90f; sfx.playOnAwake = false; }
            gunshotClip ??= SynthGunshot();
            if (rb) { rb.isKinematic = true; }
            if (anim) anim.enabled = true;
            agent.enabled = true;
            agent.areaMask = NavMesh.AllAreas;
            agent.SetAreaCost(GameLayers.NavRoadArea, 25f);  // jaywalking is expensive: use crosswalks
            walkSpeed = Random.Range(1.2f, 1.7f);
            runSpeed = personality == Personality.Nervous ? Random.Range(5.5f, 6.2f) : Random.Range(4.4f, 5.4f);
            var p0 = GameObject.FindWithTag("Player"); player = p0 ? p0.transform : null;
            GoWalk();
        }

        // ---------------------------------------------------------------- FSM
        void Update()
        {
            if (State == PedState.Down || State == PedState.Dead || !agent.enabled || !agent.isOnNavMesh) return;
            if (Time.time >= nextThink) { nextThink = Time.time + 0.25f; Sense(); }
            Hostility = Mathf.Max(0, Hostility - Time.deltaTime * 0.05f);

            switch (State)
            {
                case PedState.Walk:
                    if (!agent.pathPending && agent.remainingDistance < 1.2f) Decide();
                    break;
                case PedState.Idle:
                    if (Time.time > stateUntil) GoWalk();
                    else if (personality != Personality.Aggressive && partner == null && Random.value < 0.01f) TryStartConversation();
                    break;
                case PedState.Sit:
                    if (seat && !agent.pathPending && agent.remainingDistance < 0.6f && anim && anim.enabled) SitDown();
                    if (Time.time > stateUntil) { StandUp(); GoWalk(); }
                    break;
                case PedState.Talk:
                    TickConversation();
                    break;
                case PedState.Flee:
                    if (Time.time > stateUntil) { agent.speed = walkSpeed; GoWalk(); }
                    else if (!agent.pathPending && agent.remainingDistance < 2f) FleeFrom(dangerFrom, false);
                    break;
                case PedState.Confront:
                    TickConfront();
                    break;
            }
        }

        void Decide()
        {
            float r = Random.value;
            var net = PedestrianNetwork.Instance;
            if (r < 0.25f) { State = PedState.Idle; stateUntil = Time.time + Random.Range(3f, 8f); agent.ResetPath(); }
            else if (r < 0.38f && net && net.TryClaimBench(transform.position, 30f, out seat))
            {
                State = PedState.Sit; stateUntil = Time.time + Random.Range(12f, 28f);
                agent.SetDestination(seat.position);
            }
            else if (r < 0.5f && net && net.hangoutPoints.Count > 0)
            {
                var p = net.hangoutPoints[Random.Range(0, net.hangoutPoints.Count)];
                if ((p - transform.position).sqrMagnitude < 70f * 70f) { agent.SetDestination(p + Random.insideUnitSphere * 2f); State = PedState.Walk; }
                else GoWalk();
            }
            else GoWalk();
        }

        void GoWalk()
        {
            StandUp();
            partner = null;
            State = PedState.Walk;
            agent.speed = walkSpeed;
            var net = PedestrianNetwork.Instance;
            Vector3 target = net && net.walkPoints.Count > 0 ? net.RandomWalkPointNear(transform.position, 60f)
                                                            : transform.position + Random.insideUnitSphere * 20f;
            if (agent.isOnNavMesh) agent.SetDestination(target);
        }

        // ---------------------------------------------------------------- senses & reactions
        void Sense()
        {
            if (State == PedState.Flee) return;
            // Player car bearing down on us -> dodge.
            if (playerVehicle)
            {
                var rbv = playerVehicle.GetComponent<Rigidbody>();
                Vector3 to = transform.position - playerVehicle.transform.position;
                if (to.sqrMagnitude < 12f * 12f && rbv.linearVelocity.magnitude > 7f && Vector3.Dot(rbv.linearVelocity.normalized, to.normalized) > 0.6f)
                {
                    Say(NPCLines.Dodge, 2f);
                    FleeFrom(playerVehicle.transform.position, true, 3f);
                }
            }
        }

        void OnDanger(Vector3 pos, float radius, GameObject source)
        {
            if (State == PedState.Down || State == PedState.Dead || !agent.enabled) return;
            float d = Vector3.Distance(pos, transform.position);
            if (d > radius) return;
            bool byPlayer = source && (source.CompareTag("Player") || (playerVehicle && source == playerVehicle.gameObject));
            if (byPlayer) Hostility += 1f;
            if (personality == Personality.Aggressive && byPlayer && d > 5f && Random.value < 0.5f) { Confront(); return; }
            if (State != PedState.Flee) Say(NPCLines.Flee, 2.5f);
            FleeFrom(pos, true, personality == Personality.Nervous ? Random.Range(9f, 14f) : Random.Range(5f, 9f));
        }

        void FleeFrom(Vector3 from, bool fresh, float duration = 0f)
        {
            StandUp();
            if (partner) { var p = partner; partner = null; if (p.State == PedState.Talk) p.GoWalk(); }
            dangerFrom = from;
            if (fresh) { State = PedState.Flee; stateUntil = Time.time + duration; }
            agent.speed = runSpeed;
            Vector3 away = transform.position - from; away.y = 0;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            Vector3 dir = Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * away.normalized;
            Vector3 target = transform.position + dir * 18f;
            if (NavMesh.SamplePosition(target, out var hit, 8f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
        }

        void Confront()
        {
            StandUp();
            ReleasePartner();
            // Armed/aggressive civilians: coin flip (once per provocation streak) between pulling a gun with the
            // signature line, or squaring up for a fistfight. Personality-driven, never appearance-driven.
            if (!armedDecided)
            {
                armedDecided = true;
                IsArmed = pistol && Random.value < drawWeaponChance;
            }
            State = PedState.Confront;
            if (IsArmed)
            {
                stateUntil = Time.time + 14f;
                if (pistol) pistol.SetActive(true);
                if (anim) anim.aimOverride = true;
                Say(NPCLines.SignatureLine, 3f);
                nextShot = Time.time + 0.9f;
                agent.speed = walkSpeed;
            }
            else
            {
                stateUntil = Time.time + 9f;
                agent.speed = runSpeed * 0.85f;
                Say(NPCLines.Provoked, 3f);
                nextSwing = Time.time + 0.6f;
            }
        }

        void TickConfront()
        {
            if (!player || Time.time > stateUntil || (player.position - transform.position).sqrMagnitude > 45f * 45f) { EndConfront(); return; }
            var ph = player.GetComponent<PlayerHealth>();
            if (ph && !ph.IsAlive) { EndConfront(); return; }
            float d = Vector3.Distance(player.position, transform.position);
            if (IsArmed)
            {
                // Hold a firing distance, face the player, shoot on a rhythm.
                if (d > 14f) agent.SetDestination(player.position);
                else if (d < 5f) { Vector3 back = transform.position + (transform.position - player.position).normalized * 3f; agent.SetDestination(back); }
                else agent.ResetPath();
                Face(player.position);
                if (Time.time >= nextShot && d < 30f)
                {
                    nextShot = Time.time + Random.Range(0.9f, 1.5f);
                    FireAt(ph);
                }
            }
            else
            {
                if (d > 1.4f) agent.SetDestination(player.position);
                else
                {
                    agent.ResetPath(); Face(player.position);
                    if (Time.time >= nextSwing)
                    {
                        nextSwing = Time.time + Random.Range(1.0f, 1.4f);
                        if (anim) anim.TriggerPunch();
                        if (ph && player.parent == null) ph.TakeDamage(new DamageInfo { Amount = 6f, Point = player.position + Vector3.up, Direction = transform.forward, Source = gameObject });
                    }
                }
            }
        }

        void FireAt(PlayerHealth ph)
        {
            if (!player) return;
            Vector3 muzzle = pistol ? pistol.transform.position : transform.position + Vector3.up * 1.4f;
            Vector3 target = player.position + Vector3.up * 1.2f;
            float dist = Vector3.Distance(muzzle, target);
            float hitChance = Mathf.Lerp(0.6f, 0.15f, dist / 30f);
            bool inCar = player.parent != null;
            bool clear = !Physics.Linecast(muzzle, target, out var block, ~((1 << GameLayers.Pedestrian)), QueryTriggerInteraction.Ignore)
                         || block.collider.transform.IsChildOf(player.root);
            if (clear && Random.value < hitChance && ph && !inCar)
                ph.TakeDamage(new DamageInfo { Amount = 7f, Point = target, Direction = (target - muzzle).normalized, Source = gameObject });
            if (sfx && gunshotClip) { sfx.pitch = Random.Range(0.9f, 1.1f); sfx.PlayOneShot(gunshotClip); }
            if (muzzleFlash) StartCoroutine(Flash());
            GameEvents.RaiseDanger(transform.position, 35f, gameObject);  // everyone else runs
        }

        IEnumerator Flash()
        {
            muzzleFlash.SetActive(true);
            yield return new WaitForSeconds(0.05f);
            muzzleFlash.SetActive(false);
        }

        void EndConfront()
        {
            if (pistol) pistol.SetActive(false);
            armedDecided = false; IsArmed = false;
            if (anim) anim.aimOverride = false;
            agent.speed = walkSpeed;
            GoWalk();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health -= info.Amount;
            bool byPlayer = info.Source && info.Source.CompareTag("Player");
            if (byPlayer) GameEvents.RaiseCrime(Health <= 0f ? CrimeType.Murder : CrimeType.Assault, transform.position, info.Source);
            if (Health <= 0f)
            {
                StartCoroutine(KnockDown(info.Direction * 5f, info.Source ? info.Source : gameObject));
                return;
            }
            if (byPlayer) Hostility += 2f;
            Say(NPCLines.Bumped, 1.5f);
            if (personality == Personality.Aggressive && byPlayer) { if (State != PedState.Confront) Confront(); }
            else FleeFrom(info.Source ? info.Source.transform.position : transform.position, true, Random.Range(6f, 10f));
        }

        static AudioClip SynthGunshot()
        {
            const int rate = 22050; int len = rate / 3;
            var d = new float[len]; var rnd = new System.Random(11);
            float lp = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float n = (float)rnd.NextDouble() * 2 - 1;
                lp = lp * 0.55f + n * 0.45f;
                float env = Mathf.Exp(-t * 18f) * (t < 0.004f ? t / 0.004f : 1f);
                d[i] = Mathf.Clamp((lp * 1.4f + Mathf.Sin(2 * Mathf.PI * 70f * t) * Mathf.Exp(-t * 30f)) * env, -1f, 1f);
            }
            var c = AudioClip.Create("Gunshot", len, 1, rate, false); c.SetData(d, 0); return c;
        }

        /// <summary>Forwarded from the hit trigger: cars knock us down, the player shoves us.</summary>
        public void OnHitTrigger(Collider other)
        {
            if (State == PedState.Down || State == PedState.Dead) return;
            var vrb = other.attachedRigidbody;
            if (vrb && vrb.GetComponent<VehicleController>())
            {
                float speed = vrb.linearVelocity.magnitude;
                if (speed > 3f)
                {
                    // Hit-and-run by the player is a crime (fatal above ~54 km/h).
                    if (player && player.parent && vrb.transform == player.GetComponentInParent<VehicleController>()?.transform)
                        GameEvents.RaiseCrime(speed > 15f ? CrimeType.Murder : CrimeType.Assault, transform.position, player.gameObject);
                    StartCoroutine(KnockDown(vrb.linearVelocity, vrb.gameObject)); return;
                }
            }
            if (other.CompareTag("Player"))
            {
                var motor = other.GetComponent<PlayerMotor>();
                if (motor && motor.PlanarSpeed > 3.5f) Bumped();
            }
        }

        void Bumped()
        {
            Hostility += 1f;
            if (personality == Personality.Aggressive && Hostility >= 2f) { Confront(); return; }
            Say(personality == Personality.Aggressive ? NPCLines.Rude : NPCLines.Bumped, 2.5f);
            if (personality == Personality.Nervous) FleeFrom(player ? player.position : transform.position, true, 4f);
        }

        IEnumerator KnockDown(Vector3 carVelocity, GameObject car)
        {
            float severity = carVelocity.magnitude;
            StandUp();
            ReleasePartner();
            State = PedState.Down;
            agent.enabled = false;
            if (anim) anim.enabled = false;
            rb.isKinematic = false;
            rb.AddForce(carVelocity * 0.55f + Vector3.up * Mathf.Min(6f, severity * 0.35f), ForceMode.VelocityChange);
            rb.AddTorque(Random.onUnitSphere * 8f, ForceMode.VelocityChange);
            GameEvents.RaiseDanger(transform.position, 20f, car);
            Hostility += 2f;
            yield return new WaitForSeconds(3.5f);
            if (severity > 15f || Health <= 0f) { State = PedState.Dead; stateUntil = Time.time + 20f; yield break; } // ~54 km/h+ or beaten/shot out
            // Get back up.
            rb.isKinematic = true;
            Vector3 p = transform.position;
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) transform.position = hit.position;
            agent.enabled = true;
            if (agent.isOnNavMesh) agent.Warp(transform.position);
            if (anim) anim.enabled = true;
            Say(NPCLines.HitSurvived, 3f);
            if (personality == Personality.Aggressive) Confront();
            else FleeFrom(car ? car.transform.position : p, true, 6f);
        }

        // ---------------------------------------------------------------- social
        void TryStartConversation()
        {
            var hits = Physics.OverlapSphere(transform.position, 3.5f, 1 << GameLayers.Pedestrian, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                var other = h.GetComponentInParent<PedestrianAI>();
                if (!other || other == this || other.State != PedState.Idle || other.partner) continue;
                convo = NPCLines.Conversations[Random.Range(0, NPCLines.Conversations.Length)];
                BeginTalk(other, true, convo); other.BeginTalk(this, false, convo);
                return;
            }
        }

        void BeginTalk(PedestrianAI other, bool starter, (string, string) c)
        {
            partner = other; talkStarter = starter; convo = c; talkStep = 0;
            State = PedState.Talk; stateUntil = Time.time + 1f;
            agent.ResetPath();
        }

        void TickConversation()
        {
            if (!partner || partner.partner != this) { GoWalk(); return; }
            Face(partner.transform.position);
            if (Time.time < stateUntil) return;
            if (talkStep == 0 && talkStarter) Say(convo.Item1, 3f);
            if (talkStep == 1 && !talkStarter) Say(convo.Item2, 3f);
            talkStep++; stateUntil = Time.time + 3f;
            if (talkStep > 2) GoWalk();
        }

        void ReleasePartner() { if (partner) { var p = partner; partner = null; if (p.partner == this) p.GoWalk(); } }

        // ---------------------------------------------------------------- sitting
        void SitDown()
        {
            if (!seat) return;
            agent.ResetPath();
            transform.SetPositionAndRotation(seat.position, seat.rotation);
            if (anim)
            {
                anim.enabled = false;
                if (anim.leftLeg) anim.leftLeg.localRotation = Quaternion.Euler(-90, 0, 0);
                if (anim.rightLeg) anim.rightLeg.localRotation = Quaternion.Euler(-90, 0, 0);
                if (anim.body) anim.body.localPosition = new Vector3(0, -0.42f, 0);
            }
        }

        void StandUp()
        {
            if (anim && !anim.enabled && State != PedState.Down)
            {
                anim.enabled = true;
                if (anim.body) anim.body.localPosition = Vector3.zero;
            }
            ReleaseSeat();
        }

        void ReleaseSeat()
        {
            if (seat && PedestrianNetwork.Instance) PedestrianNetwork.Instance.ReleaseBench(seat);
            seat = null;
        }

        // ---------------------------------------------------------------- helpers
        void Face(Vector3 p)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 6f * Time.deltaTime);
        }

        void Say(string[] pool, float seconds)
        {
            if (!bubble || Time.time - lastLine < 2f) return;
            lastLine = Time.time;
            bubble.Say(pool[Random.Range(0, pool.Length)], seconds);
        }

        void Say(string line, float seconds) { if (bubble) { lastLine = Time.time; bubble.Say(line, seconds); } }

        public void SayCarjacked(Vector3 thief)
        {
            Say(NPCLines.Carjacked, 3.5f);
            Hostility += 2f;
            if (personality == Personality.Aggressive && Random.value < 0.5f) Confront();
            else FleeFrom(thief, true, 7f);
        }

        // ---------------------------------------------------------------- IInteractable (E to talk)
        public InteractKey Key => InteractKey.Interact;
        public string Prompt => "Press E to talk";
        public Transform InteractionPoint => transform;
        public bool CanInteract(GameObject who) => State == PedState.Walk || State == PedState.Idle || State == PedState.Sit;
        public void Interact(GameObject who)
        {
            if (State != PedState.Sit) { agent.ResetPath(); State = PedState.Idle; stateUntil = Time.time + 4f; }
            Face(who.transform.position);
            bool rude = personality == Personality.Aggressive || Hostility > 1.5f;
            Say(rude ? NPCLines.Rude : NPCLines.Greet, 4f);
        }
    }
}
