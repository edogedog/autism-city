using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>Constant rotation (Ferris wheel, fans, signs).</summary>
    public class Rotator : MonoBehaviour
    {
        public Vector3 degreesPerSecond = new Vector3(0, 0, 6);
        public bool keepChildrenUpright; // Ferris wheel cabins (children named "Cabin*") hang level
        Quaternion uprightRot;

        void Awake() { uprightRot = transform.parent ? transform.parent.rotation : Quaternion.identity; }

        void Update()
        {
            transform.Rotate(degreesPerSecond * Time.deltaTime, Space.Self);
            if (!keepChildrenUpright) return;
            foreach (Transform c in transform)
                if (c.name.StartsWith("Cabin")) c.rotation = uprightRot;
        }
    }
}
