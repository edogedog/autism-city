using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.Weapons
{
    /// <summary>
    /// Pooled bullet impacts: a short-lived puff (dust/sparks or blood) plus a bullet hole on hard surfaces.
    /// Materials are assigned by the world builder (URP Lit/emissive) via <see cref="Configure"/>.
    /// </summary>
    public class ImpactEffects : MonoBehaviour
    {
        public Material dustMaterial, bloodMaterial, holeMaterial, flashMaterial;
        public int poolSize = 48;

        static ImpactEffects instance;
        public static Material FlashMaterial => instance ? instance.flashMaterial : null;

        class Puff { public Transform t; public float until, size; public Renderer r; }
        readonly List<Puff> puffs = new List<Puff>();
        readonly Queue<Transform> holes = new Queue<Transform>();
        int nextPuff;

        void Awake()
        {
            instance = this;
            for (int i = 0; i < poolSize; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(p.GetComponent<Collider>());
                p.name = "ImpactPuff"; p.transform.SetParent(transform, false); p.SetActive(false);
                puffs.Add(new Puff { t = p.transform, r = p.GetComponent<Renderer>() });
            }
        }

        public static void Spawn(Vector3 point, Vector3 normal, bool flesh)
        {
            if (!instance) return;
            instance.DoSpawn(point, normal, flesh);
        }

        void DoSpawn(Vector3 point, Vector3 normal, bool flesh)
        {
            var p = puffs[nextPuff]; nextPuff = (nextPuff + 1) % puffs.Count;
            p.t.position = point + normal * 0.05f;
            p.size = flesh ? 0.25f : 0.18f;
            p.until = Time.time + (flesh ? 0.25f : 0.18f);
            p.r.sharedMaterial = flesh ? bloodMaterial : dustMaterial;
            p.t.gameObject.SetActive(true);
            if (!flesh && holeMaterial)
            {
                Transform h;
                if (holes.Count >= 40) h = holes.Dequeue();
                else
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(go.GetComponent<Collider>());
                    go.name = "BulletHole"; go.transform.SetParent(transform, false);
                    go.GetComponent<Renderer>().sharedMaterial = holeMaterial;
                    go.transform.localScale = Vector3.one * 0.07f;
                    h = go.transform;
                }
                h.SetPositionAndRotation(point + normal * 0.004f, Quaternion.LookRotation(-normal));
                holes.Enqueue(h);
            }
        }

        void Update()
        {
            foreach (var p in puffs)
            {
                if (!p.t.gameObject.activeSelf) continue;
                float left = p.until - Time.time;
                if (left <= 0) { p.t.gameObject.SetActive(false); continue; }
                p.t.localScale = Vector3.one * p.size * (1.6f - left * 3f);
            }
        }
    }
}
