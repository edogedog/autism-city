using SundownCounty.Audio;
using UnityEngine;

namespace SundownCounty.Economy
{
    /// <summary>A stack of cash lying around (robbery payouts, drops). Walk over it to collect.</summary>
    public class CashPickup : MonoBehaviour
    {
        public int value = 50;
        public float collectRadius = 1.4f;
        public float lifetime = 120f;
        Transform player; PlayerWallet wallet; float born;

        void Start()
        {
            born = Time.time;
            var p = GameObject.FindWithTag("Player");
            if (p) { player = p.transform; wallet = p.GetComponent<PlayerWallet>(); }
        }

        void Update()
        {
            transform.Rotate(0, 90f * Time.deltaTime, 0, Space.World);
            if (Time.time - born > lifetime) { Destroy(gameObject); return; }
            if (!player || !wallet || player.parent != null) return;
            if ((player.position + Vector3.up * 0.9f - transform.position).sqrMagnitude < collectRadius * collectRadius)
            {
                wallet.Add(value);
                AudioSource.PlayClipAtPoint(SynthAudio.Pickup, transform.position, 0.8f);
                Destroy(gameObject);
            }
        }

        /// <summary>Spawn a cash stack (primitive placeholder) at a point.</summary>
        public static CashPickup Spawn(Vector3 pos, int value, Material mat)
        {
            var go = new GameObject("Cash_$" + value);
            go.transform.position = pos;
            for (int i = 0; i < 3; i++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(go.transform, false);
                b.transform.localPosition = new Vector3(Random.Range(-0.03f, 0.03f), i * 0.025f, Random.Range(-0.03f, 0.03f));
                b.transform.localRotation = Quaternion.Euler(0, Random.Range(-20f, 20f), 0);
                b.transform.localScale = new Vector3(0.16f, 0.02f, 0.08f);
                if (mat) b.GetComponent<Renderer>().sharedMaterial = mat;
            }
            var c = go.AddComponent<CashPickup>(); c.value = value;
            return c;
        }
    }
}
