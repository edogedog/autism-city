using UnityEngine;

namespace SundownCounty.Vehicles
{
    public enum VehicleBodyStyle { Sports, Sedan, Muscle, SUV, Pickup, Police }

    /// <summary>Data-driven vehicle tuning. Add a new car = new asset (+ optional model).</summary>
    [CreateAssetMenu(menuName = "Sundown County/Vehicle Definition", fileName = "Vehicle_")]
    public class VehicleDefinition : ScriptableObject
    {
        public string displayName = "Vehicle";
        public VehicleBodyStyle bodyStyle = VehicleBodyStyle.Sedan;
        public Color paint = Color.white;
        public int price = 0;

        [Header("Dimensions (m)")]
        public float length = 4.6f;
        public float width = 1.9f;
        public float bodyHeight = 0.75f;
        public float cabinHeight = 0.6f;
        public float wheelRadius = 0.36f;
        public float wheelbase = 2.7f;

        [Header("Handling")]
        public float mass = 1400f;
        public float motorTorque = 1500f;
        public float brakeTorque = 3500f;
        public float handbrakeTorque = 6000f;
        public float maxSteerAngle = 34f;
        public float highSpeedSteerAngle = 12f;
        public float topSpeedKmh = 170f;
        public bool allWheelDrive = false;
        public float centerOfMassHeight = -0.35f;
        public float downforce = 40f;
        public float forwardGrip = 1.6f;
        public float sidewaysGrip = 1.9f;
        [Range(0.2f, 1f)] public float handbrakeRearGrip = 0.45f;
        public float suspensionDistance = 0.22f;
        public float suspensionSpring = 35000f;
        public float suspensionDamper = 4500f;

        [Header("Durability / audio")]
        public float maxHealth = 1000f;
        public float engineBasePitch = 0.8f;
        public float engineMaxPitch = 2.3f;
    }
}
