using SundownCounty.World;
using UnityEngine;

namespace SundownCounty.Player
{
    public enum MoveState { Idle, Walk, Run, Sprint, Crouch, Airborne, Swim }

    /// <summary>
    /// Third-person on-foot locomotion: walk / run / sprint, jump, crouch, swim.
    /// Movement is camera-relative; while aiming the character strafes facing the camera.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        [Header("Speeds (m/s)")]
        public float walkSpeed = 1.9f;
        public float runSpeed = 4.6f;
        public float sprintSpeed = 7.4f;
        public float crouchSpeed = 1.7f;
        public float aimSpeed = 2.4f;
        public float swimSpeed = 2.3f;
        public float swimSprintSpeed = 3.8f;

        [Header("Feel")]
        public float acceleration = 14f;
        public float airControl = 0.35f;
        public float turnSpeed = 720f;
        public float jumpHeight = 1.15f;
        public float gravity = -22f;

        [Header("Crouch")]
        public float standHeight = 1.8f;
        public float crouchHeight = 1.15f;

        [Header("Swim")]
        public float swimDepth = 1.25f; // how far below surface the root floats while swimming

        public MoveState State { get; private set; }
        public Vector3 Velocity => velocity;
        public float PlanarSpeed => new Vector3(velocity.x, 0, velocity.z).magnitude;
        public bool IsCrouching { get; private set; }
        public bool IsAiming { get; private set; }
        /// <summary>Face the camera direction without slowing down (hip-firing).</summary>
        public bool FaceCameraOverride { get; set; }
        /// <summary>Grounded with a short grace period (CharacterController.isGrounded flickers frame to frame).</summary>
        public bool IsGrounded => controller.isGrounded || Time.time - lastGroundedTime < groundedGrace;
        public float groundedGrace = 0.15f;
        float lastGroundedTime = -10f;

        CharacterController controller;
        PlayerInputReader input;
        Transform cam;
        Vector3 velocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<PlayerInputReader>();
        }

        void OnEnable() { velocity = Vector3.zero; }

        void Update()
        {
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            float dt = Time.deltaTime;

            Vector3 fwd = cam ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : transform.forward;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 wish = fwd * input.Move.y + right * input.Move.x;
            float wishMag = Mathf.Clamp01(wish.magnitude);
            if (wishMag > 0.001f) wish /= wish.magnitude;

            if (controller.isGrounded) lastGroundedTime = Time.time;
            IsAiming = input.Aim;
            bool swimming = WaterVolume.TryGetSurface(transform.position, out float surfaceY)
                            && transform.position.y < surfaceY - swimDepth + 0.05f;

            if (input.CrouchPressed && !swimming) ToggleCrouch();

            if (swimming)
            {
                if (IsCrouching) SetCrouch(false);
                float spd = input.Sprint ? swimSprintSpeed : swimSpeed;
                Vector3 target = wish * spd * wishMag;
                velocity.x = Mathf.MoveTowards(velocity.x, target.x, acceleration * 0.5f * dt);
                velocity.z = Mathf.MoveTowards(velocity.z, target.z, acceleration * 0.5f * dt);
                // Buoyancy: spring the body toward the floating depth.
                float targetY = surfaceY - swimDepth;
                velocity.y = Mathf.Lerp(velocity.y, (targetY - transform.position.y) * 4f, 6f * dt);
                State = MoveState.Swim;
            }
            else
            {
                float spd;
                if (IsAiming) spd = aimSpeed;
                else if (IsCrouching) spd = crouchSpeed;
                else if (input.Walk) spd = walkSpeed;
                else if (input.Sprint) spd = sprintSpeed;
                else spd = runSpeed;

                Vector3 target = wish * spd * wishMag;
                bool grounded = IsGrounded;
                float accel = grounded ? acceleration : acceleration * airControl;
                velocity.x = Mathf.MoveTowards(velocity.x, target.x, accel * dt);
                velocity.z = Mathf.MoveTowards(velocity.z, target.z, accel * dt);

                if (grounded)
                {
                    if (velocity.y < 0 && controller.isGrounded) velocity.y = -2f; // stick to slopes/steps
                    if (input.JumpPressed)
                    {
                        if (IsCrouching) SetCrouch(false);
                        else { velocity.y = Mathf.Sqrt(2f * jumpHeight * -gravity); lastGroundedTime = -10f; }
                    }
                }
                velocity.y += gravity * dt;

                float planar = PlanarSpeed;
                if (!grounded) State = MoveState.Airborne;
                else if (IsCrouching) State = MoveState.Crouch;
                else if (planar < 0.15f) State = MoveState.Idle;
                else if (planar < (walkSpeed + runSpeed) * 0.5f) State = MoveState.Walk;
                else if (planar < (runSpeed + sprintSpeed) * 0.5f) State = MoveState.Run;
                else State = MoveState.Sprint;
            }

            controller.Move(velocity * dt);

            // Facing: toward camera while aiming, otherwise toward movement.
            Vector3 face = (IsAiming || FaceCameraOverride) ? fwd : new Vector3(velocity.x, 0, velocity.z);
            if (face.sqrMagnitude > 0.04f)
            {
                Quaternion want = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnSpeed * dt);
            }
        }

        void ToggleCrouch() => SetCrouch(!IsCrouching);

        void SetCrouch(bool crouch)
        {
            if (!crouch)
            {
                // Don't stand up into a ceiling.
                Vector3 bottom = transform.position + Vector3.up * controller.radius;
                if (Physics.SphereCast(bottom, controller.radius * 0.9f, Vector3.up, out _,
                        standHeight - controller.radius, ~0, QueryTriggerInteraction.Ignore))
                    return;
            }
            IsCrouching = crouch;
            float h = crouch ? crouchHeight : standHeight;
            controller.height = h;
            controller.center = new Vector3(0, h * 0.5f, 0);
        }

        /// <summary>Instantly move the player (respawn, vehicle exit, cutscenes).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool was = controller.enabled;
            controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            controller.enabled = was;
            velocity = Vector3.zero;
        }
    }
}
