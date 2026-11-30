using SundownCounty.Core;
using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.Combat
{
    /// <summary>
    /// Unarmed melee: left click / RT throws a jab. Soft-locks onto the nearest target in front, hits anything
    /// IDamageable (enemies, civilians), knocks them back, and makes nearby civilians react.
    /// </summary>
    public class PlayerMelee : MonoBehaviour
    {
        public float damage = 22f;
        public float cooldown = 0.42f;
        public float reach = 1.0f;
        public float hitRadius = 0.65f;
        public float softLockRange = 2.6f;

        PlayerInputReader input;
        PlayerMotor motor;
        ProceduralHumanoidAnimator anim;
        float nextPunch, hitAt = -1f;
        readonly Collider[] hits = new Collider[16];
        AudioSource audioSrc;
        static AudioClip thud;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            motor = GetComponent<PlayerMotor>();
            anim = GetComponent<ProceduralHumanoidAnimator>();
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f; audioSrc.playOnAwake = false; audioSrc.volume = 0.7f;
            thud ??= SynthThud();
        }

        void Update()
        {
            if (!motor || !motor.enabled) return;
            var guns = GetComponent<SundownCounty.Weapons.PlayerWeapons>();
            if (guns && guns.IsArmed) return;
            if (input.AttackPressed && !input.Aim && Time.time >= nextPunch && motor.State != MoveState.Swim)
            {
                nextPunch = Time.time + cooldown;
                SoftLock();
                if (anim) anim.TriggerPunch();
                hitAt = Time.time + 0.12f;
            }
            if (hitAt > 0 && Time.time >= hitAt) { hitAt = -1f; ResolveHit(); }
        }

        void SoftLock()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, softLockRange, hits, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; Transform target = null;
            for (int i = 0; i < n; i++)
            {
                var d = hits[i].GetComponentInParent<IDamageable>();
                if (d == null || !d.IsAlive || hits[i].transform.IsChildOf(transform)) continue;
                Vector3 to = hits[i].transform.position - transform.position; to.y = 0;
                if (Vector3.Angle(transform.forward, to) > 75f) continue;
                if (to.sqrMagnitude < best) { best = to.sqrMagnitude; target = hits[i].transform; }
            }
            if (target)
            {
                Vector3 to = target.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            }
        }

        void ResolveHit()
        {
            Vector3 c = transform.position + Vector3.up * 1.25f + transform.forward * reach;
            int n = Physics.OverlapSphereNonAlloc(c, hitRadius, hits, ~0, QueryTriggerInteraction.Collide);
            bool landed = false;
            var done = new System.Collections.Generic.HashSet<IDamageable>();
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                var d = hits[i].GetComponentInParent<IDamageable>();
                if (d == null || !d.IsAlive || done.Contains(d)) continue;
                done.Add(d);
                d.TakeDamage(new DamageInfo { Amount = damage, Point = c, Direction = transform.forward, Source = gameObject });
                landed = true;
            }
            if (landed)
            {
                audioSrc.pitch = Random.Range(0.85f, 1.15f);
                audioSrc.PlayOneShot(thud);
                GameEvents.RaiseDanger(c, 7f, gameObject);
            }
        }

        static AudioClip SynthThud()
        {
            const int rate = 22050; int len = rate / 6;
            var d = new float[len]; var rnd = new System.Random(3);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate, env = Mathf.Exp(-t * 30f);
                d[i] = (Mathf.Sin(2 * Mathf.PI * 90f * t) * 0.8f + ((float)rnd.NextDouble() * 2 - 1) * 0.35f) * env;
            }
            var c = AudioClip.Create("PunchThud", len, 1, rate, false); c.SetData(d, 0); return c;
        }
    }
}
