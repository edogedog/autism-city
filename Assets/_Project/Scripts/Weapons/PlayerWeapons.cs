using System.Collections;
using System.Collections.Generic;
using SundownCounty.Audio;
using SundownCounty.CameraSystem;
using SundownCounty.Core;
using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.Weapons
{
    [System.Serializable]
    public class OwnedWeapon
    {
        public WeaponDefinition def;
        public int mag;
        public int reserve;
    }

    /// <summary>
    /// The player's firearms: ownership + ammo, switching (1–4 / Q, 0 or ` = fists), LMB fire (hold for automatics),
    /// RMB over-the-shoulder aim, R reload. Shots aim at the crosshair from the camera, then trace from the muzzle so
    /// walls block bullets. Recoil kicks the camera; gunfire is loud (civilians flee, police hear it).
    /// </summary>
    public class PlayerWeapons : MonoBehaviour
    {
        public WeaponDefinition[] catalog;        // all guns in the game (shop uses this too)
        public Transform modelsRoot;              // children named by weapon id (shown when equipped)
        public Transform muzzleFallback;
        public LayerMask hitMask = ~0;

        public List<OwnedWeapon> owned = new List<OwnedWeapon>();
        public OwnedWeapon Current { get; private set; }
        public bool IsArmed => Current != null;
        public bool IsReloading { get; private set; }
        public event System.Action Changed;
        public static event System.Action<Vector3, GameObject> ShotFired; // (position, shooter) — wanted system listens

        PlayerInputReader input;
        PlayerMotor motor;
        ProceduralHumanoidAnimator anim;
        ThirdPersonCamera cam;
        AudioSource sfx;
        float nextShot, lastShotTime = -10f;
        Light flashLight;
        GameObject flashObj;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            motor = GetComponent<PlayerMotor>();
            anim = GetComponent<ProceduralHumanoidAnimator>();
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.spatialBlend = 0.6f; sfx.playOnAwake = false; sfx.volume = 0.9f;
        }

        void Start()
        {
            cam = FindAnyObjectByType<ThirdPersonCamera>();
            ShowModel();
        }

        // ---------------------------------------------------------------- ownership
        public bool Owns(WeaponDefinition d) => Find(d) != null;
        public OwnedWeapon Find(WeaponDefinition d) { foreach (var o in owned) if (o.def == d) return o; return null; }

        public void Give(WeaponDefinition d, int extraMags = 0)
        {
            var o = Find(d);
            if (o == null) { o = new OwnedWeapon { def = d, mag = d.magSize, reserve = d.startReserve }; owned.Add(o); owned.Sort((a, b) => a.def.kind.CompareTo(b.def.kind)); }
            o.reserve += extraMags * d.magSize;
            Equip(o);
        }

        public void AddAmmo(WeaponDefinition d, int rounds) { var o = Find(d); if (o != null) { o.reserve += rounds; Changed?.Invoke(); } }

        public void Equip(OwnedWeapon o)
        {
            StopAllCoroutines(); IsReloading = false;
            Current = o;
            ShowModel();
            Changed?.Invoke();
        }

        public void Holster() => Equip(null);

        void ShowModel()
        {
            if (!modelsRoot) return;
            foreach (Transform m in modelsRoot) m.gameObject.SetActive(Current != null && m.name == Current.def.id);
        }

        Transform Muzzle()
        {
            if (Current != null && modelsRoot)
            {
                var m = modelsRoot.Find(Current.def.id);
                var tip = m ? m.Find("Muzzle") : null;
                if (tip) return tip;
            }
            return muzzleFallback ? muzzleFallback : transform;
        }

        // ---------------------------------------------------------------- update
        void Update()
        {
            if (!motor || !motor.enabled) { if (anim) anim.aimOverride = false; return; }

            // Switching.
            if (input.SlotPressed == 0) Holster();
            else if (input.SlotPressed > 0)
            {
                foreach (var o in owned) if ((int)o.def.kind == input.SlotPressed) { Equip(o); break; }
            }
            if (input.NextWeaponPressed) Cycle();

            if (Current == null) { if (anim) anim.aimOverride = false; motor.FaceCameraOverride = false; return; }

            bool aiming = input.Aim;
            bool wantFire = Current.def.automatic ? input.AttackHeld : input.AttackPressed;
            bool recentlyFired = Time.time - lastShotTime < 0.6f;
            motor.FaceCameraOverride = recentlyFired || wantFire;
            if (anim) anim.aimOverride = aiming || recentlyFired || wantFire;

            if (input.ReloadPressed) TryReload();
            if (wantFire && !IsReloading && Time.time >= nextShot && motor.State != MoveState.Swim)
            {
                if (Current.mag > 0) Fire(aiming);
                else { if (input.AttackPressed) sfx.PlayOneShot(SynthAudio.Click); TryReload(); }
            }
        }

        void Cycle()
        {
            if (owned.Count == 0) return;
            int i = Current == null ? -1 : owned.IndexOf(Current);
            i++;
            if (i >= owned.Count) Holster(); else Equip(owned[i]);
        }

        public void TryReload()
        {
            if (Current == null || IsReloading || Current.mag >= Current.def.magSize || Current.reserve <= 0) return;
            StartCoroutine(Reload(Current));
        }

        IEnumerator Reload(OwnedWeapon w)
        {
            IsReloading = true; Changed?.Invoke();
            yield return new WaitForSeconds(w.def.reloadTime);
            int need = w.def.magSize - w.mag, take = Mathf.Min(need, w.reserve);
            w.mag += take; w.reserve -= take;
            IsReloading = false; Changed?.Invoke();
        }

        // ---------------------------------------------------------------- firing
        public void Fire(bool aiming)
        {
            var d = Current.def;
            nextShot = Time.time + 1f / d.fireRate;
            lastShotTime = Time.time;
            Current.mag--;

            Camera c = Camera.main;
            Vector3 origin = c ? c.transform.position : transform.position + Vector3.up * 1.5f;
            Vector3 fwd = c ? c.transform.forward : transform.forward;
            Transform muzzle = Muzzle();
            float spread = aiming ? d.aimSpread : d.hipSpread;
            if (motor.PlanarSpeed > 2f) spread *= 1.6f;

            for (int p = 0; p < d.pellets; p++)
            {
                Vector3 dir = Quaternion.AngleAxis(Random.Range(0f, spread), Random.onUnitSphere) * fwd;
                // Where the crosshair ray lands (skip our own body), then trace from the muzzle to it.
                Vector3 aimPoint = origin + dir * d.range;
                var camHits = Physics.RaycastAll(origin, dir, d.range, hitMask, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                foreach (var h in camHits)
                    if (!h.collider.transform.IsChildOf(transform) && h.distance < best && Vector3.Dot(h.point - transform.position, fwd) > 0.3f) { best = h.distance; aimPoint = h.point; }
                Vector3 from = muzzle.position;
                Vector3 shotDir = (aimPoint - from).normalized;
                if (Physics.Raycast(from, shotDir, out var hit, d.range, hitMask, QueryTriggerInteraction.Collide) && !hit.collider.transform.IsChildOf(transform))
                {
                    var dmg = hit.collider.GetComponentInParent<IDamageable>();
                    if (dmg != null && (!hit.collider.isTrigger || hit.collider.GetComponent<SundownCounty.NPC.PedestrianHitTrigger>()))
                    {
                        dmg.TakeDamage(new DamageInfo { Amount = d.damage, Point = hit.point, Direction = shotDir, Source = gameObject });
                        ImpactEffects.Spawn(hit.point, hit.normal, true);
                    }
                    else if (!hit.collider.isTrigger)
                    {
                        ImpactEffects.Spawn(hit.point, hit.normal, false);
                        if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForceAtPosition(shotDir * d.damage * 0.4f, hit.point, ForceMode.Impulse);
                    }
                }
            }

            // Feedback.
            sfx.pitch = Random.Range(0.94f, 1.06f);
            sfx.PlayOneShot(d.kind == WeaponKind.Shotgun ? SynthAudio.Shotgun : d.kind == WeaponKind.SMG ? SynthAudio.SMG : d.kind == WeaponKind.Rifle ? SynthAudio.Rifle : SynthAudio.Pistol);
            if (cam) cam.AddRecoil(d.recoilKick * (aiming ? 0.7f : 1f), Random.Range(-0.4f, 0.4f) * d.recoilKick);
            StartCoroutine(Flash(muzzle));
            GameEvents.RaiseDanger(transform.position, 35f, gameObject);
            ShotFired?.Invoke(transform.position, gameObject);
            GameEvents.RaiseCrime(CrimeType.Gunfire, transform.position, gameObject);
            Changed?.Invoke();
            if (Current.mag == 0 && Current.reserve > 0) TryReload();
        }

        IEnumerator Flash(Transform muzzle)
        {
            if (!flashObj)
            {
                flashObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flashObj.name = "PlayerMuzzleFlash";
                Destroy(flashObj.GetComponent<Collider>());
                flashObj.transform.localScale = new Vector3(0.14f, 0.14f, 0.25f);
                var mat = ImpactEffects.FlashMaterial;
                if (mat) flashObj.GetComponent<Renderer>().sharedMaterial = mat;
                flashLight = flashObj.AddComponent<Light>();
                flashLight.type = LightType.Point; flashLight.range = 6f; flashLight.intensity = 8f; flashLight.color = new Color(1f, 0.8f, 0.45f);
            }
            flashObj.transform.SetPositionAndRotation(muzzle.position, Quaternion.LookRotation(Camera.main ? Camera.main.transform.forward : transform.forward));
            flashObj.SetActive(true);
            yield return new WaitForSeconds(0.04f);
            flashObj.SetActive(false);
        }
    }
}
