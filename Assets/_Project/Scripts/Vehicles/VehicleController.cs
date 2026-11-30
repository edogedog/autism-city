using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.Vehicles
{
    [System.Serializable]
    public class VehicleWheel
    {
        public WheelCollider collider;
        public Transform visual;
        public bool steer;
        public bool drive;
        public bool rear;
    }

    /// <summary>
    /// Rigidbody + WheelCollider car. Driven by whoever sets <see cref="Throttle"/>/<see cref="Steer"/>
    /// (player via VehicleEntry, later traffic AI). Handbrake drift, lights, brake lights, damage.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour, IDamageable
    {
        public VehicleDefinition definition;
        [Tooltip("Set for hand-placed world vehicles so the save system can persist them.")]
        public string persistentId;
        public bool Owned { get; set; }
        public VehicleWheel[] wheels;
        public Light[] headlights;
        public Renderer[] brakeLightRenderers;
        public Renderer[] headlightRenderers;
        public Transform driverSeat;
        public Transform driverExit;
        public Transform passengerExit;

        // Inputs (-1..1)
        public float Throttle { get; set; }
        public float Steer { get; set; }
        public bool Handbrake { get; set; }
        public bool HasDriver { get; set; }

        public float SpeedKmh => rb ? rb.linearVelocity.magnitude * 3.6f : 0f;
        public float ForwardSpeed => rb ? Vector3.Dot(rb.linearVelocity, transform.forward) : 0f;
        public float EngineLoad { get; private set; }
        public float Health { get; private set; }
        public bool IsAlive => Health > 0f;
        public bool IsBraking { get; private set; }
        public bool LightsOn { get; private set; }

        Rigidbody rb;
        MaterialPropertyBlock mpb;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        bool nightLights;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            mpb = new MaterialPropertyBlock();
            var d = definition;
            Health = d ? d.maxHealth : 1000f;
            if (d)
            {
                rb.mass = d.mass;
                rb.centerOfMass = new Vector3(0, d.centerOfMassHeight, 0.1f);
            }
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            ConfigureWheels();
            SetLights(false);
        }

        void OnEnable() { GameEvents.NightChanged += OnNight; }
        void OnDisable() { GameEvents.NightChanged -= OnNight; }
        void OnNight(bool night) { nightLights = night; }

        void ConfigureWheels()
        {
            if (!definition) return;
            foreach (var w in wheels)
            {
                if (!w.collider) continue;
                w.collider.radius = definition.wheelRadius;
                w.collider.suspensionDistance = definition.suspensionDistance;
                w.collider.mass = 20f;
                var spring = w.collider.suspensionSpring;
                spring.spring = definition.suspensionSpring;
                spring.damper = definition.suspensionDamper;
                spring.targetPosition = 0.5f;
                w.collider.suspensionSpring = spring;
                SetGrip(w, 1f);
            }
        }

        void SetGrip(VehicleWheel w, float sideMul)
        {
            var f = w.collider.forwardFriction;
            f.extremumSlip = 0.4f; f.extremumValue = 1f; f.asymptoteSlip = 0.8f; f.asymptoteValue = 0.5f;
            f.stiffness = definition.forwardGrip;
            w.collider.forwardFriction = f;
            var s = w.collider.sidewaysFriction;
            s.extremumSlip = 0.25f; s.extremumValue = 1f; s.asymptoteSlip = 0.5f; s.asymptoteValue = 0.75f;
            s.stiffness = definition.sidewaysGrip * sideMul;
            w.collider.sidewaysFriction = s;
        }

        void FixedUpdate()
        {
            if (!definition) return;
            float speed = rb.linearVelocity.magnitude;
            float fwd = ForwardSpeed;
            float topSpeed = definition.topSpeedKmh / 3.6f;
            bool alive = IsAlive;

            float throttle = HasDriver && alive ? Throttle : 0f;
            float steerInput = HasDriver ? Steer : 0f;

            // Throttle vs brake: pressing against the direction of travel brakes first, then reverses.
            float motor = 0f, brake = 0f;
            IsBraking = false;
            if (throttle > 0.05f)
            {
                if (fwd < -1f) { brake = definition.brakeTorque * throttle; IsBraking = true; }
                else motor = throttle;
            }
            else if (throttle < -0.05f)
            {
                if (fwd > 1f) { brake = definition.brakeTorque * -throttle; IsBraking = true; }
                else if (fwd > -topSpeed * 0.3f) motor = throttle * 0.6f;
            }
            else
            {
                brake = HasDriver ? definition.brakeTorque * 0.03f : definition.brakeTorque * 0.5f; // engine braking / parked
            }
            if (Mathf.Abs(fwd) > topSpeed && Mathf.Sign(motor) == Mathf.Sign(fwd)) motor = 0f;

            float steerAngle = Mathf.Lerp(definition.maxSteerAngle, definition.highSpeedSteerAngle, Mathf.Clamp01(speed / 35f)) * steerInput;
            int driven = 0;
            foreach (var w in wheels) if (w.drive || definition.allWheelDrive) driven++;
            float torquePerWheel = driven > 0 ? definition.motorTorque * motor / driven : 0f;
            bool hb = HasDriver && Handbrake;

            foreach (var w in wheels)
            {
                if (!w.collider) continue;
                if (w.steer) w.collider.steerAngle = Mathf.Lerp(w.collider.steerAngle, steerAngle, 0.25f);
                w.collider.motorTorque = (w.drive || definition.allWheelDrive) ? torquePerWheel : 0f;
                float b = brake;
                if (hb && w.rear) b = definition.handbrakeTorque;
                w.collider.brakeTorque = b;
                if (w.rear) SetGrip(w, hb ? definition.handbrakeRearGrip : 1f);
            }

            // Downforce keeps the car planted at speed; light anti-roll via angular damping.
            rb.AddForce(-transform.up * definition.downforce * speed);
            EngineLoad = Mathf.Lerp(EngineLoad, Mathf.Abs(motor), 0.1f);
        }

        void Update()
        {
            foreach (var w in wheels)
            {
                if (!w.collider || !w.visual) continue;
                w.collider.GetWorldPose(out var pos, out var rot);
                w.visual.SetPositionAndRotation(pos, rot);
            }
            bool wantLights = LightsOn || (HasDriver && nightLights);
            foreach (var l in headlights) if (l) l.enabled = wantLights;
            SetEmission(headlightRenderers, wantLights ? new Color(4f, 3.8f, 3.2f) : new Color(0.3f, 0.3f, 0.28f));
            Color brakeCol = IsBraking ? new Color(6f, 0.1f, 0.05f) : (wantLights ? new Color(1.5f, 0.05f, 0.02f) : new Color(0.2f, 0f, 0f));
            SetEmission(brakeLightRenderers, brakeCol);
        }

        public void ToggleLights() => SetLights(!LightsOn);
        void SetLights(bool on) { LightsOn = on; }

        void SetEmission(Renderer[] rs, Color c)
        {
            if (rs == null) return;
            foreach (var r in rs)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, c);
                r.SetPropertyBlock(mpb);
            }
        }

        void OnCollisionEnter(Collision c)
        {
            float impact = c.impulse.magnitude / Mathf.Max(1f, rb.mass); // ≈ delta-v (m/s)
            if (impact > 3f) TakeDamage(new DamageInfo { Amount = (impact - 3f) * 40f, Point = c.GetContact(0).point });
            if (impact > 6f) GameEvents.RaiseDanger(c.GetContact(0).point, 18f, gameObject); // loud crash scares people nearby
        }

        public void TakeDamage(DamageInfo info)
        {
            if (!IsAlive) return;
            Health = Mathf.Max(0f, Health - info.Amount);
        }

        public void Repair() { Health = definition ? definition.maxHealth : 1000f; }
        public void SetHealth(float h) { Health = Mathf.Max(0f, h); }
    }
}
