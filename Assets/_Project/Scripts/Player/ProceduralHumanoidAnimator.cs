using UnityEngine;

namespace SundownCounty.Player
{
    /// <summary>
    /// TEMPORARY procedural limb animation for the placeholder primitive characters.
    /// The project has no rigged character models or animation clips yet; when real
    /// models are imported this is replaced by an Animator controller driven by the same
    /// speed/state values.
    /// </summary>
    public class ProceduralHumanoidAnimator : MonoBehaviour
    {
        public Transform body;
        public Transform leftArm, rightArm, leftLeg, rightLeg;
        public float strideFrequency = 1.6f;
        public float maxSwing = 38f;

        /// <summary>Optional external speed source (NPCs). If null, uses PlayerMotor.</summary>
        public System.Func<float> speedSource;
        /// <summary>Hold the right arm up as if aiming (armed NPCs).</summary>
        public bool aimOverride;
        /// <summary>Both hands up (surrendering / being robbed).</summary>
        public bool handsUp;

        PlayerMotor motor;
        float punchUntil;
        /// <summary>Throw a right jab (overrides the right arm for a moment).</summary>
        public void TriggerPunch(float duration = 0.28f) { punchUntil = Time.time + duration; }
        public bool IsPunching => Time.time < punchUntil;
        float phase;
        Vector3 bodyBase;

        void Awake()
        {
            motor = GetComponentInParent<PlayerMotor>();
            if (body) bodyBase = body.localPosition;
        }

        void Update()
        {
            float speed = speedSource != null ? speedSource() : (motor ? motor.PlanarSpeed : 0f);
            bool swim = motor && motor.State == MoveState.Swim;
            bool crouch = motor && motor.IsCrouching;
            bool air = motor && motor.State == MoveState.Airborne;

            phase += Time.deltaTime * strideFrequency * Mathf.Max(speed, 0.0f) * 0.9f;
            float swing = Mathf.Clamp01(speed / 4.5f) * maxSwing;
            float s = Mathf.Sin(phase * Mathf.PI);

            float armL = s * swing, armR = -s * swing, legL = -s * swing, legR = s * swing;
            if (swim) { armL = Mathf.Sin(Time.time * 4f) * 80f - 90f; armR = Mathf.Sin(Time.time * 4f + Mathf.PI) * 80f - 90f; legL = s * 20; legR = -s * 20; }
            if (air) { armL = armR = -35f; legL = -20f; legR = 15f; }
            if (((motor && motor.IsAiming) || aimOverride) && !swim) armR = -85f;
            if (handsUp) { armL = -165f + Mathf.Sin(Time.time * 14f) * 4f; armR = -165f - Mathf.Sin(Time.time * 13f) * 4f; }
            if (Time.time < punchUntil) { armR = -95f; if (rightArm) rightArm.localRotation = Quaternion.Euler(-95f, 0, 0); }

            Apply(leftArm, armL); Apply(rightArm, armR); Apply(leftLeg, legL); Apply(rightLeg, legR);

            if (body)
            {
                float bob = Mathf.Abs(Mathf.Cos(phase * Mathf.PI)) * 0.05f * Mathf.Clamp01(speed / 3f);
                float crouchOffset = crouch ? -0.35f : 0f;
                body.localPosition = Vector3.Lerp(body.localPosition, bodyBase + new Vector3(0, bob + crouchOffset, 0), 12f * Time.deltaTime);
                body.localRotation = Quaternion.Slerp(body.localRotation,
                    Quaternion.Euler(swim ? 70f : Mathf.Clamp01(speed / 7f) * 8f, 0, 0), 8f * Time.deltaTime);
            }
        }

        static void Apply(Transform t, float angle)
        {
            if (!t) return;
            t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(angle, 0, 0), 15f * Time.deltaTime);
        }
    }
}
