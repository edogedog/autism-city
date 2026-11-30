using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.CameraSystem
{
    /// <summary>
    /// GTA-style third-person camera: free 360° orbit, collision avoidance, over-the-shoulder aim,
    /// scroll distance, vehicle follow mode with auto-align behind the car, C = recenter, V = wide view.
    /// Switching targets never snaps: yaw is preserved and the pivot/distance blend smoothly.
    /// (Gameplay camera is custom for precise control; Cinemachine is used for cinematics.)
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Target")]
        public Transform target;                 // player root
        public PlayerInputReader input;

        [Header("On foot")]
        public float pivotHeight = 1.6f;
        public float distance = 4.2f;
        public float minDistance = 2.2f, maxDistance = 8f;
        public float minPitch = -40f, maxPitch = 75f;
        public float fov = 60f;

        [Header("Aim (over the shoulder)")]
        public float aimDistance = 1.7f;
        public Vector3 aimShoulder = new Vector3(0.65f, 0.05f, 0f);
        public float aimFov = 48f;

        [Header("Vehicle")]
        public float vehiclePivotHeight = 1.7f;
        public float vehicleDistance = 6.8f;
        public float vehicleFov = 64f;
        public float autoAlignDelay = 1.4f;
        public float autoAlignSpeed = 2.2f;

        [Header("Wide view (V)")]
        public float wideExtraDistance = 3.5f;
        public float wideExtraFov = 10f;

        [Header("Smoothing / collision")]
        public float pivotSmoothTime = 0.08f;
        public float vehiclePivotSmoothTime = 0.05f;
        public float distanceSharpness = 8f;
        public float collisionRadius = 0.25f;
        public LayerMask collisionMask = ~0;

        Camera cam;
        Rigidbody vehicle;               // non-null while driving
        float yaw, pitch = 12f;
        float currentDistance, currentFov, currentHeight;
        Vector3 pivot, pivotVel, shoulder;
        float lastManualLook = -10f;
        bool wide, recentering;
        float transitionBlend = 1f;      // eases pivot smoothing after a target switch

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (target) { yaw = target.eulerAngles.y; pivot = target.position + Vector3.up * pivotHeight; }
            currentDistance = distance; currentFov = fov; currentHeight = pivotHeight;
        }

        public void SetVehicle(Rigidbody rb) { vehicle = rb; transitionBlend = 0f; }
        public void SetOnFoot() { vehicle = null; transitionBlend = 0f; }
        public float Yaw => yaw;

        /// <summary>Point the camera's crosshair at a world position (scripted aim, tests, lock-on).</summary>
        public void AimAt(Vector3 worldPoint)
        {
            Vector3 d = worldPoint - transform.position;
            if (d.sqrMagnitude < 0.01f) return;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, minPitch, maxPitch);
            lastManualLook = Time.time;
        }

        /// <summary>Weapon recoil: kick the view up (and a little sideways).</summary>
        public void AddRecoil(float pitchUp, float yawJitter)
        {
            pitch = Mathf.Clamp(pitch - pitchUp, minPitch, maxPitch);
            yaw += yawJitter;
            lastManualLook = Time.time;
        }

        /// <summary>Place the camera behind a target immediately (after cutscenes / respawns) — no swoop from the old spot.</summary>
        public void SnapBehind(Transform t)
        {
            yaw = t.eulerAngles.y; pitch = 12f; recentering = false;
            pivot = t.position + Vector3.up * pivotHeight; pivotVel = Vector3.zero;
            currentHeight = pivotHeight; currentDistance = distance;
            transitionBlend = 1f;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            transform.SetPositionAndRotation(pivot + rot * Vector3.back * distance, rot);
        }

        void LateUpdate()
        {
            if (!target || !input) return;
            float dt = Time.deltaTime;
            bool driving = vehicle != null;
            bool aiming = !driving && input.Aim;

            // --- input ---
            Vector2 look = input.Look;
            if (look.sqrMagnitude > 0.0001f) { lastManualLook = Time.time; recentering = false; }
            yaw += look.x;
            pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            if (input.Zoom != 0 && !aiming)
            {
                if (driving) vehicleDistance = Mathf.Clamp(vehicleDistance - Mathf.Sign(input.Zoom) * 0.6f, 4f, 12f);
                else distance = Mathf.Clamp(distance - Mathf.Sign(input.Zoom) * 0.5f, minDistance, maxDistance);
            }
            if (input.WidePressed) wide = !wide;
            if (input.RecenterPressed) recentering = true;

            // --- auto align / recenter ---
            Transform follow = driving ? vehicle.transform : target;
            float targetYaw = follow.eulerAngles.y;
            if (driving)
            {
                Vector3 v = vehicle.linearVelocity; v.y = 0;
                float fwdSpeed = Vector3.Dot(v, vehicle.transform.forward);
                // When reversing quickly, look forward along the car anyway (GTA behaviour).
                if (v.magnitude > 3f && Time.time - lastManualLook > autoAlignDelay && fwdSpeed > 0f)
                {
                    float k = Mathf.Clamp01(v.magnitude / 15f) * autoAlignSpeed;
                    yaw = Mathf.LerpAngle(yaw, Quaternion.LookRotation(v).eulerAngles.y, k * dt);
                    pitch = Mathf.Lerp(pitch, 10f, k * 0.5f * dt);
                }
            }
            if (recentering)
            {
                yaw = Mathf.LerpAngle(yaw, targetYaw, 10f * dt);
                pitch = Mathf.Lerp(pitch, 10f, 10f * dt);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, targetYaw)) < 0.5f) recentering = false;
            }

            // --- pivot (smooth, eased after target switches) ---
            transitionBlend = Mathf.MoveTowards(transitionBlend, 1f, dt * 1.5f);
            float wantHeight = driving ? vehiclePivotHeight : pivotHeight;
            currentHeight = Mathf.Lerp(currentHeight, wantHeight, 6f * dt);
            Vector3 wantPivot = follow.position + Vector3.up * currentHeight;
            float smooth = Mathf.Lerp(0.35f, driving ? vehiclePivotSmoothTime : pivotSmoothTime, transitionBlend);
            pivot = Vector3.SmoothDamp(pivot, wantPivot, ref pivotVel, smooth, Mathf.Infinity, dt);

            // --- distance / fov / shoulder ---
            float wantDist = driving ? vehicleDistance : (aiming ? aimDistance : distance);
            float wantFov = driving ? vehicleFov : (aiming ? aimFov : fov);
            if (wide && !aiming) { wantDist += wideExtraDistance; wantFov += wideExtraFov; }
            if (driving) wantFov += Mathf.Clamp01(vehicle.linearVelocity.magnitude / 40f) * 8f; // speed FOV kick
            shoulder = Vector3.Lerp(shoulder, aiming ? aimShoulder : Vector3.zero, 10f * dt);
            currentFov = Mathf.Lerp(currentFov, wantFov, 6f * dt);
            if (cam) cam.fieldOfView = currentFov;

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 shoulderWorld = rot * shoulder;
            Vector3 origin = pivot + shoulderWorld;
            Vector3 dir = rot * Vector3.back;

            // --- collision: sphere cast from pivot, ignoring the followed object ---
            float allowed = wantDist;
            var hitsAll = Physics.SphereCastAll(origin, collisionRadius, dir, wantDist, collisionMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hitsAll)
            {
                if (h.collider.transform.IsChildOf(target) || (driving && h.collider.transform.IsChildOf(vehicle.transform))) continue;
                if (h.distance <= 0f) continue;
                allowed = Mathf.Min(allowed, Mathf.Max(0.4f, h.distance - 0.05f));
            }
            // Pull in fast when blocked, ease out slowly when clear.
            float sharp = allowed < currentDistance ? 25f : distanceSharpness * 0.5f;
            currentDistance = Mathf.Lerp(currentDistance, Mathf.Min(allowed, wantDist), sharp * dt);
            if (allowed < currentDistance) currentDistance = allowed;

            transform.SetPositionAndRotation(origin + dir * currentDistance, rot);
        }
    }
}
