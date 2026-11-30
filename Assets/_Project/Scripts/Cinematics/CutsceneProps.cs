using UnityEngine;

namespace SundownCounty.Cinematics
{
    /// <summary>
    /// Time-driven props for the Don Culo scene: the door that gets busted open and the beer bottle that is thrown
    /// and smashes against the wall at <see cref="impactTime"/>.
    /// </summary>
    public class CutsceneProps : MonoBehaviour
    {
        [Header("Door")]
        public Transform doorHinge;
        public float doorBurstTime = 3.0f;
        public float doorOpenAngle = 98f;

        [Header("Bottle")]
        public CutsceneActor thrower;
        public GameObject bottleInHand;
        public Transform thrownBottle;
        public float releaseTime = 14.85f;
        public float impactTime = 15.1f;
        public Vector3 impactPoint;
        public float arcHeight = 0.35f;
        public GameObject brokenAftermath;   // stain + shards left on the floor (static)
        public Material glassMaterial;

        Vector3 releasePoint;
        bool releaseCached, shattered;

        public void ResetProps()
        {
            releaseCached = false; shattered = false;
            if (doorHinge) doorHinge.localRotation = Quaternion.identity;
            if (bottleInHand) bottleInHand.SetActive(true);
            if (thrownBottle) thrownBottle.gameObject.SetActive(false);
            if (brokenAftermath) brokenAftermath.SetActive(false);
        }

        public void Sample(float t, bool spawnPhysics)
        {
            // Door: slammed open with a bounce, then hangs open.
            if (doorHinge)
            {
                float ang = 0f;
                if (t >= doorBurstTime)
                {
                    float d = t - doorBurstTime;
                    float swing = Mathf.Clamp01(d / 0.22f);
                    ang = doorOpenAngle * (1f - Mathf.Pow(1f - swing, 3f));
                    if (d > 0.22f) ang = doorOpenAngle - Mathf.Sin((d - 0.22f) * 14f) * 9f * Mathf.Exp(-(d - 0.22f) * 5f);
                }
                doorHinge.localRotation = Quaternion.Euler(0, ang, 0);
            }

            // Bottle.
            if (!thrownBottle) return;
            bool inFlight = t >= releaseTime && t < impactTime;
            if (bottleInHand) bottleInHand.SetActive(t < releaseTime);
            if (t >= releaseTime && !releaseCached && bottleInHand)
            {
                // Where the hand was at release (sample the thrower at that instant, then restore).
                if (thrower) { thrower.Sample(releaseTime); releasePoint = bottleInHand.transform.position; thrower.Sample(t); }
                else releasePoint = bottleInHand.transform.position;
                releaseCached = true;
            }
            thrownBottle.gameObject.SetActive(inFlight);
            if (inFlight)
            {
                float u = Mathf.InverseLerp(releaseTime, impactTime, t);
                Vector3 pos = Vector3.Lerp(releasePoint, impactPoint, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * arcHeight;
                thrownBottle.position = pos;
                thrownBottle.rotation = Quaternion.Euler(u * 900f, u * 300f, 0);
            }
            if (brokenAftermath) brokenAftermath.SetActive(t >= impactTime);
            if (t >= impactTime && !shattered)
            {
                shattered = true;
                if (spawnPhysics) Shatter();
            }
        }

        void Shatter()
        {
            for (int i = 0; i < 14; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = "GlassShard";
                Destroy(s.GetComponent<Collider>());
                s.AddComponent<BoxCollider>().size = Vector3.one;
                s.transform.position = impactPoint + Random.insideUnitSphere * 0.08f;
                s.transform.localScale = new Vector3(Random.Range(0.02f, 0.06f), Random.Range(0.01f, 0.03f), Random.Range(0.02f, 0.07f));
                s.transform.rotation = Random.rotation;
                if (glassMaterial) s.GetComponent<Renderer>().sharedMaterial = glassMaterial;
                var rb = s.AddComponent<Rigidbody>();
                rb.mass = 0.05f;
                Vector3 away = (Vector3.ProjectOnPlane(Random.onUnitSphere, Vector3.right) + Vector3.right * 1.5f).normalized; // off the left wall (−x), back into the room
                rb.linearVelocity = away * Random.Range(1.5f, 4f) + Vector3.up * Random.Range(0.5f, 2f);
                rb.angularVelocity = Random.onUnitSphere * 20f;
                Destroy(s, 8f);
            }
        }
    }
}
