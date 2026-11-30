using System.Collections.Generic;
using SundownCounty.Core;
using SundownCounty.Player;
using UnityEngine;

namespace SundownCounty.World
{
    /// <summary>
    /// 24h cycle: sun arc (sunrise 06:00, sunset ~20:00), sun colour/intensity, ambient, fog, sky exposure and
    /// window/neon glow, tuned for long golden-hour sunsets and readable blue nights. Hold T to fast-forward.
    /// Night-glow materials are cloned at runtime so material assets are never modified.
    /// </summary>
    [ExecuteAlways]
    public class DayNightCycle : MonoBehaviour
    {
        public Light sun;
        public Light moon;
        [Range(0, 24)] public float timeOfDay = 18.4f;
        public float realMinutesPerGameDay = 24f;
        public float timeSkipMultiplier = 40f;
        public float sunriseHour = 6f, sunsetHour = 20f;
        public float maxSunElevation = 68f;
        public float sunAzimuth = 255f;            // sunset direction (west-south-west, over the land)
        public Material[] nightEmissiveMaterials;  // windows, neon (glow scales with darkness)

        public static bool IsNight { get; private set; }
        public static float Hour { get; private set; }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        readonly List<(Material mat, Color baseCol)> glow = new List<(Material, Color)>();
        bool clonesMade;
        PlayerInputReader input;

        // Keys over hour-of-day.
        static readonly (float h, Color c)[] SunCol = {
            (5.5f, new Color(1f, 0.45f, 0.3f)), (7.5f, new Color(1f, 0.85f, 0.7f)), (10f, new Color(1f, 0.97f, 0.92f)),
            (16f, new Color(1f, 0.93f, 0.82f)), (18f, new Color(1f, 0.72f, 0.45f)), (19.2f, new Color(1f, 0.5f, 0.28f)),
            (20f, new Color(0.95f, 0.38f, 0.42f)) };
        static readonly (float h, float v)[] SunInt = {
            (5.8f, 0f), (7f, 0.9f), (10f, 1.9f), (15f, 1.9f), (17.5f, 1.5f), (19f, 1.0f), (19.8f, 0.35f), (20.2f, 0f) };
        static readonly (float h, Color c)[] AmbSky = {
            (4.5f, new Color(0.13f, 0.16f, 0.3f)), (6.5f, new Color(0.6f, 0.5f, 0.6f)), (9f, new Color(0.55f, 0.65f, 0.85f)),
            (17f, new Color(0.58f, 0.64f, 0.82f)), (19.3f, new Color(0.62f, 0.5f, 0.62f)), (20.6f, new Color(0.3f, 0.28f, 0.48f)),
            (21.5f, new Color(0.13f, 0.16f, 0.3f)) };
        static readonly (float h, Color c)[] AmbEq = {
            (4.5f, new Color(0.1f, 0.11f, 0.2f)), (6.5f, new Color(0.65f, 0.5f, 0.45f)), (9f, new Color(0.6f, 0.6f, 0.6f)),
            (17f, new Color(0.62f, 0.6f, 0.58f)), (19.3f, new Color(0.72f, 0.52f, 0.45f)), (20.6f, new Color(0.3f, 0.24f, 0.32f)),
            (21.5f, new Color(0.1f, 0.11f, 0.2f)) };
        static readonly (float h, Color c)[] Fog = {
            (4.5f, new Color(0.08f, 0.1f, 0.2f)), (6.5f, new Color(0.9f, 0.7f, 0.62f)), (9f, new Color(0.72f, 0.8f, 0.9f)),
            (17f, new Color(0.78f, 0.8f, 0.86f)), (19.3f, new Color(0.96f, 0.66f, 0.55f)), (20.6f, new Color(0.38f, 0.3f, 0.45f)),
            (21.5f, new Color(0.08f, 0.1f, 0.2f)) };
        static readonly (float h, float v)[] SkyExp = {
            (4.5f, 1.6f), (6.5f, 0.9f), (9f, 1.2f), (18f, 1.15f), (20f, 0.9f), (21.3f, 1.6f) };

        void Start()
        {
            if (Application.isPlaying) UseRuntimeMaterialClones();
        }

        /// <summary>
        /// Swaps the night-glow materials on every renderer for runtime copies so their emission can be animated
        /// without touching the material assets. Called automatically in play mode; tools may call it in edit mode
        /// on a scene they will discard.
        /// </summary>
        public void UseRuntimeMaterialClones()
        {
            if (clonesMade || nightEmissiveMaterials == null) return;
            clonesMade = true;
            var map = new Dictionary<Material, Material>();
            foreach (var m in nightEmissiveMaterials)
            {
                if (!m || map.ContainsKey(m)) continue;
                var clone = new Material(m) { name = m.name + " (Runtime)" };
                map[m] = clone;
                glow.Add((clone, m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black));
            }
            foreach (var r in FindObjectsByType<Renderer>())
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && map.TryGetValue(mats[i], out var c)) { mats[i] = c; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }

        void Update()
        {
            if (Application.isPlaying)
            {
                if (!input) input = FindAnyObjectByType<PlayerInputReader>();
                float mult = input && input.TimeSkipHeld ? timeSkipMultiplier : 1f;
                timeOfDay += Time.deltaTime * mult * 24f / (realMinutesPerGameDay * 60f);
                if (timeOfDay >= 24f) timeOfDay -= 24f;
            }
            Apply();
        }

        public void ApplyNow() => Apply();

        void Apply()
        {
            float h = timeOfDay;
            Hour = h;
            // Sun arc: elevation follows a sine between sunrise and sunset; azimuth sweeps east -> west.
            float dayT = Mathf.InverseLerp(sunriseHour, sunsetHour, h);
            float elev;
            if (h >= sunriseHour && h <= sunsetHour) elev = Mathf.Sin(dayT * Mathf.PI) * maxSunElevation;
            else
            {
                float nightLen = 24f - (sunsetHour - sunriseHour);
                float nt = ((h - sunsetHour + 24f) % 24f) / nightLen;
                elev = -Mathf.Sin(nt * Mathf.PI) * 50f;
            }
            float az = Mathf.Lerp(sunAzimuth - 180f, sunAzimuth, Mathf.Clamp01(dayT));
            float sunI = Eval(SunInt, h);
            if (sun)
            {
                // Keep the light just above the horizon while it still shines; otherwise let it truly set so the sky darkens.
                sun.transform.rotation = Quaternion.Euler(sunI > 0.01f ? Mathf.Max(elev, 2f) : elev, az, 0);
                sun.color = Eval(SunCol, h);
                sun.intensity = sunI;
                sun.enabled = sunI > 0.01f;
            }
            float night = Mathf.Clamp01(1f - sunI / 0.5f);
            if (moon)
            {
                moon.transform.rotation = Quaternion.Euler(40f, az + 140f, 0);
                moon.intensity = 0.45f * night;
                moon.enabled = moon.intensity > 0.01f;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Eval(AmbSky, h);
            RenderSettings.ambientEquatorColor = Eval(AmbEq, h);
            RenderSettings.ambientGroundColor = Eval(AmbEq, h) * 0.45f;
            RenderSettings.fogColor = Eval(Fog, h);
            if (sun) RenderSettings.sun = sun;
            if ((Application.isPlaying || clonesMade) && RenderSettings.skybox && RenderSettings.skybox.HasProperty("_Exposure"))
{
                RenderSettings.skybox.SetFloat("_Exposure", Eval(SkyExp, h));
                if (RenderSettings.skybox.HasProperty("_SkyTint"))
                    RenderSettings.skybox.SetColor("_SkyTint", Color.Lerp(new Color(0.5f, 0.55f, 0.65f), new Color(0.15f, 0.25f, 0.75f), night));
            }

            foreach (var (mat, baseCol) in glow)
                if (mat) mat.SetColor(EmissionId, baseCol * Mathf.Lerp(0.06f, 1f, night));

            bool isNight = night > 0.6f;
            if (isNight != IsNight) { IsNight = isNight; GameEvents.RaiseNightChanged(isNight); }
        }

        static float Eval((float h, float v)[] keys, float h)
        {
            int last = keys.Length - 1;
            if (h <= keys[0].h || h >= keys[last].h)
            {
                // Wrap across midnight between last and first key.
                float span = keys[0].h + 24f - keys[last].h;
                float t = ((h - keys[last].h + 24f) % 24f) / span;
                return Mathf.Lerp(keys[last].v, keys[0].v, Mathf.SmoothStep(0, 1, t));
            }
            for (int i = 0; i < last; i++)
                if (h <= keys[i + 1].h)
                    return Mathf.Lerp(keys[i].v, keys[i + 1].v, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(keys[i].h, keys[i + 1].h, h)));
            return keys[last].v;
        }

        static Color Eval((float h, Color c)[] keys, float h)
        {
            int last = keys.Length - 1;
            if (h <= keys[0].h || h >= keys[last].h)
            {
                float span = keys[0].h + 24f - keys[last].h;
                float t = ((h - keys[last].h + 24f) % 24f) / span;
                return Color.Lerp(keys[last].c, keys[0].c, Mathf.SmoothStep(0, 1, t));
            }
            for (int i = 0; i < last; i++)
                if (h <= keys[i + 1].h)
                    return Color.Lerp(keys[i].c, keys[i + 1].c, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(keys[i].h, keys[i + 1].h, h)));
            return keys[last].c;
        }
    }
}
