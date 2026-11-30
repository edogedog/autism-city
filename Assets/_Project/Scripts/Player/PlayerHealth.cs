using System.Collections;
using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.Player
{
    /// <summary>Player health, death and respawn at the nearest/assigned respawn point.</summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        public float maxHealth = 100f;
        public float respawnDelay = 3f;
        public Transform respawnPoint;
        public float fallDamageMinSpeed = 14f;
        public float fallDamagePerMs = 9f;

        public float Health { get; private set; }
        public bool IsAlive => Health > 0f;

        PlayerMotor motor;
        CharacterController controller;
        float lastVerticalSpeed;

        void Awake()
        {
            Health = maxHealth;
            motor = GetComponent<PlayerMotor>();
            controller = GetComponent<CharacterController>();
        }

        void Update()
        {
            if (!IsAlive || motor == null || !motor.enabled) return;
            // Fall damage: compare speed just before landing.
            if (controller.isGrounded && lastVerticalSpeed < -fallDamageMinSpeed)
                TakeDamage(new DamageInfo { Amount = (-lastVerticalSpeed - fallDamageMinSpeed) * fallDamagePerMs, Point = transform.position });
            lastVerticalSpeed = controller.isGrounded ? 0f : controller.velocity.y;
            if (transform.position.y < -40f) TakeDamage(new DamageInfo { Amount = 9999 });
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health = Mathf.Max(0, Health - info.Amount);
            if (Health <= 0) StartCoroutine(DieRoutine());
        }

        public void Heal(float amount) { if (IsAlive) Health = Mathf.Min(maxHealth, Health + amount); }
        public void SetHealth(float value) { Health = Mathf.Clamp(value, 1f, maxHealth); }

        IEnumerator DieRoutine()
        {
            GameEvents.RaisePlayerDied(gameObject);
            if (motor) motor.enabled = false;
            yield return new WaitForSeconds(respawnDelay);
            Health = maxHealth;
            if (motor)
            {
                motor.enabled = true;
                Vector3 pos = respawnPoint ? respawnPoint.position : Vector3.up;
                Quaternion rot = respawnPoint ? respawnPoint.rotation : Quaternion.identity;
                motor.Teleport(pos, rot);
            }
            GameEvents.RaisePlayerRespawned(gameObject);
        }
    }
}
