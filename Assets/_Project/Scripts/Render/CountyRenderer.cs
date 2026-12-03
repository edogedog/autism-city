using System;
using UnityEngine;
using UnityEngine.Rendering;
using SundownCounty.Pil;

namespace SundownCounty
{
    /// <summary>rendering.py: the county shaders, district light atlas, moving sun shadows, waterfront mirror, the
    /// local car reflection probe and the bloom chain. Every pass works in display (gamma) space like the original's
    /// framebuffer-srgb false pipeline; only the final hand-off converts for an sRGB back buffer.</summary>
    public sealed class CountyRenderer
    {
        public static readonly Vector3 SUN = new Vector3(-.662f, .278f, .696f);
        public const int WATER_LAYER = 4, FOCUS_LAYER = 30;

        public readonly Transform root;
        public readonly Camera cam, mirrorCam;
        public readonly Light light;
        public readonly GameObject sky, water;
        public readonly ReflectionProbe probe;
        readonly GameObject probeRig;
        readonly Material post, waterMat;
        readonly RenderTexture mirrorRT, probeRT;
        RenderTexture sceneRT, finalRT;
        readonly RenderTexture[] bloom = new RenderTexture[5];
        Texture overlay;
        float horizontalFov = 76f;
        public bool low;

        Vehicle focus; int probePair, probeFrame = -1; float probeDue = -1; Vector3 probeOrigin;
        float hasCarEnv;

        public RenderTexture Final => finalRT;

        public CountyRenderer(Transform parent, Shader surface, Shader skyShader, Shader waterShader, Shader postShader, Texture2D atlas)
        {
            Geo.surfaceShader = surface; Geo.atlas = atlas;
            root = Geo.Node("county geometry", parent).transform;
            Shader.SetGlobalVector("_SunDir", SUN);
            Shader.SetGlobalFloat("_ClockTime", 0);
            Shader.SetGlobalVector("_Eye", new Vector3(0, 6, 0));
            Shader.SetGlobalFloat("_ClipWaterSide", 0);
            Shader.SetGlobalFloat("_LampOn", 0);
            Shader.SetGlobalFloat("_ShotGlow", 0);
            Shader.SetGlobalVector("_ShotPos", Vector3.zero);
            Shader.SetGlobalVector("_LampPos", Vector3.zero);
            Shader.SetGlobalVector("_LampDir", new Vector3(0, 0, 1));
            Shader.SetGlobalFloat("_UseShadow", 1);
            Shader.SetGlobalFloat("_HasCarEnv", 0);
            Shader.SetGlobalVector("_ProbeOrigin", Vector3.zero);

            var camGo = new GameObject("county camera");
            camGo.transform.SetParent(parent, false);
            cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.nearClipPlane = .13f; cam.farClipPlane = 2200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.allowHDR = true; cam.allowMSAA = false;
            cam.cullingMask = ~0;

            // The setting sun: a directional light whose shadows follow the player.
            var lightGo = new GameObject("setting sun");
            lightGo.transform.SetParent(parent, false);
            light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Color.white; light.intensity = 1f;
            light.shadows = LightShadows.Soft;
            light.shadowResolution = LightShadowResolution.Medium;
            light.shadowBias = .05f; light.shadowNormalBias = .4f;
            lightGo.transform.rotation = Quaternion.LookRotation(-SUN);
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null; RenderSettings.fog = false;

            sky = Sky(skyShader);
            water = Ocean(waterShader, out waterMat);
            waterMat.SetFloat("_HasMirror", 0);
            waterMat.SetMatrix("_MirrorProjection", Matrix4x4.identity);
            var flat = new PilImage(2, 2, "RGB", (113, 149, 159));
            waterMat.SetTexture("_MirrorImage", flat.ToTexture("no reflection", false, 1));

            // The car environment cube, captured around the car the camera follows.
            probeRT = new RenderTexture(128, 128, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            { dimension = TextureDimension.Cube, useMipMap = false, autoGenerateMips = false, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "car environment" };
            probeRT.Create();
            probeRig = new GameObject("local reflection probe");
            probeRig.transform.SetParent(parent, false);
            probe = probeRig.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128; probe.hdr = false;
            probe.nearClipPlane = .3f; probe.farClipPlane = 570f;
            probe.cullingMask = ~((1 << WATER_LAYER) | (1 << FOCUS_LAYER));
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor; probe.backgroundColor = Color.black;
            probe.boxProjection = false; probe.size = new Vector3(1, 1, 1); probe.importance = 0;
            probe.realtimeTexture = probeRT;
            Shader.SetGlobalTexture("_CarEnv", probeRT);

            mirrorRT = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "waterfront reflection" };
            mirrorRT.Create();
            var mirrorGo = new GameObject("water reflection camera");
            mirrorGo.transform.SetParent(parent, false);
            mirrorCam = mirrorGo.AddComponent<Camera>();
            mirrorCam.enabled = false;
            mirrorCam.nearClipPlane = .13f; mirrorCam.farClipPlane = 2200f;
            mirrorCam.clearFlags = CameraClearFlags.SolidColor; mirrorCam.backgroundColor = Color.black;
            mirrorCam.cullingMask = ~(1 << WATER_LAYER);
            mirrorCam.allowHDR = false; mirrorCam.allowMSAA = false;
            mirrorCam.targetTexture = mirrorRT;

            post = new Material(postShader) { name = "county post" };
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
        }

        // Overriding the sampled cubemap during its capture avoids any read/write feedback.
        void BeginCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (c.cameraType != CameraType.Reflection) return;
            var cmd = CommandBufferPool.Get("probe capture state");
            cmd.SetGlobalFloat("_HasCarEnv", 0);
            ctx.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
        }

        void EndCamera(ScriptableRenderContext ctx, Camera c)
        {
            if (c.cameraType != CameraType.Reflection) return;
            var cmd = CommandBufferPool.Get("probe capture state");
            cmd.SetGlobalFloat("_HasCarEnv", hasCarEnv);
            ctx.ExecuteCommandBuffer(cmd); CommandBufferPool.Release(cmd);
        }

        GameObject Sky(Shader shader)
        {
            var m = new Batch(); m.Box(0, 0, 0, 1800, 1800, 1800, "ffffff");
            var mat = new Material(shader) { name = "painted sunset" };
            var n = Geo.Spawn(m, "painted sunset", root.parent, mat);
            var r = n.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return n;
        }

        GameObject Ocean(Shader shader, out Material mat)
        {
            var m = new Batch();
            for (int x = -1088; x < 1088; x += 32)
                for (int z = -896; z < 896; z += 32)
                    m.Flat(x + 16, -.83f, z + 16, 32, 32, "ffffff");
            mat = new Material(shader) { name = "tidal water" };
            var n = Geo.Spawn(m, "tidal water", root.parent, mat);
            var r = n.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            n.layer = WATER_LAYER;
            return n;
        }

        public void ReflectCars(float t, Vehicle car)
        {
            if (car != focus)
            {
                if (focus != null && focus.view.node) focus.view.node.SetLayerRecursive(0);
                focus = car; probeDue = -1; probePair = 0;
                if (car != null) car.view.node.SetLayerRecursive(FOCUS_LAYER);
            }
            if (car == null) { hasCarEnv = 0; Shader.SetGlobalFloat("_HasCarEnv", 0); return; }
            hasCarEnv = 1; Shader.SetGlobalFloat("_HasCarEnv", 1);
            int frame = Time.frameCount;
            if (frame == probeFrame) return;
            probeFrame = frame;
            if (probeDue < 0)
            {
                probeOrigin = new Vector3(car.x, car.y + car.height * .66f, car.z);
                probeDue = t + .18f;
                Capture();
            }
            else if (t >= probeDue || probePair != 0)
            {
                // The original draws two cube faces per frame over three frames; all six are drawn on the first.
                if (probePair == 0) { probeOrigin = new Vector3(car.x, car.y + car.height * .66f, car.z); Capture(); }
                probePair = (probePair + 1) % 3;
                if (probePair == 0) probeDue = t + .12f;
            }
            else return;
            probeRig.transform.position = probeOrigin;
            Shader.SetGlobalVector("_ProbeOrigin", probeOrigin);
        }

        void Capture()
        {
            probeRig.transform.position = probeOrigin;
            if (!low) probe.RenderProbe(probeRT);
        }

        public void BakeLights(World world, System.Collections.Generic.List<(float x, float z, string c)> emitters)
        {
            var image = new PilImage(624, 512, "RGB");
            var d = new PilDraw(image);
            foreach (var (x, z, c) in emitters)
            {
                float px = (x + 832) / 2, py = 512 - (z + 512) / 2;
                d.Ellipse(px - 5, py - 12, px + 5, py + 12, c);
            }
            foreach (var p in world.props)
                if (p.kind == "lamp")
                {
                    float px = (p.x + 832) / 2, py = 512 - (p.z + 512) / 2;
                    d.Ellipse(px - 2, py - 2, px + 2, py + 2, (171, 120, 79));
                }
            Shader.SetGlobalTexture("_Lightfield", image.GaussianBlur(3.0f).ToTexture("district lightfield", false, 1));
            var shore = new PilImage(1024, 3, "RGB");
            d = new PilDraw(shore);
            foreach (var (x, z, c) in emitters)
            {
                int band = x < 85 ? 0 : (x < 213 ? 1 : 2);
                var k = Mathx.Hex(c);
                for (int j = -6; j < 7; j++)
                {
                    double fall = Math.Exp(-Math.Abs(j) * .28);
                    d.Point((int)(z + 512 + j), 2 - band, ((int)(k.r * fall), (int)(k.g * fall), (int)(k.b * fall)));
                }
            }
            foreach (var b in world.buildings)
                if (b.x > 0)
                {
                    int band = b.x < 84 ? 0 : b.x < 213 ? 1 : 2;
                    for (int off = -8; off < 9; off += 4) d.Point((int)(b.z + 512 + off), 2 - band, (135, 114, 129));
                }
            waterMat.SetTexture("_Shoreglow", shore.ToTexture("shore glow", false, 1));
        }

        /// <summary>Ursina stores a horizontal fov. display_mode.project keeps the reference 16:9 view's vertical
        /// composition at any window shape, so the vertical angle comes from the 16:9 reference.</summary>
        public void SetFov(float horizontal) { horizontalFov = horizontal; ApplyFov(); }

        void ApplyFov()
        {
            float aspect = sceneRT ? sceneRT.width / (float)sceneRT.height : Screen.width / (float)Mathf.Max(1, Screen.height);
            cam.aspect = aspect;
            cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(horizontalFov, 16f / 9f);
        }

        public void SetShot(float glow, Vector3 pos) { Shader.SetGlobalFloat("_ShotGlow", glow); Shader.SetGlobalVector("_ShotPos", pos); }
        public void SetShotGlow(float glow) => Shader.SetGlobalFloat("_ShotGlow", glow);

        public void SetOverlay(Texture texture) => overlay = texture;

        /// <summary>The interface card's scale about the screen centre (display_mode keeps it 16:9).</summary>
        public Vector2 hudScale = Vector2.one;

        public void Frame(Vector3 eye, Vector3 target, float t, Vehicle car, Vehicle focusCar = null, bool enclosed = false)
        {
            ReflectCars(t, car ?? focusCar);
            Shader.SetGlobalVector("_Eye", eye);
            Shader.SetGlobalFloat("_ClockTime", t);
            sky.SetPos(eye);
            if (!low)
            {
                float ex = eye.x, ey = eye.y, ez = eye.z;
                float shore = Mathf.Min(Mathf.Min(Mathf.Abs(ex - 84), Mathf.Abs(ex - 140)), Mathf.Min(Mathf.Min(Mathf.Abs(ex - Mathx.Coast(ez)), Mathf.Abs(ex - World.WEST)), Mathf.Abs(Mathf.Abs(ez) - World.NORTH)));
                mirrorActive = shore < 118 && !enclosed;
                waterMat.SetFloat("_HasMirror", mirrorActive ? 1 : 0);
                if (mirrorActive)
                {
                    var at = cam.transform.rotation * Vector3.forward;
                    float mirroredY = -1.66f - ey;
                    mirrorCam.transform.position = new Vector3(ex, mirroredY, ez);
                    var look = new Vector3(ex + at.x, mirroredY - at.y, ez + at.z) - mirrorCam.transform.position;
                    if (look.sqrMagnitude > 1e-10f) mirrorCam.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                    mirrorCam.fieldOfView = cam.fieldOfView; mirrorCam.aspect = cam.aspect;
                    waterMat.SetMatrix("_MirrorProjection", mirrorCam.projectionMatrix * mirrorCam.worldToCameraMatrix);
                }
            }
            bool on = car != null && car.lights && !car.dead;
            Shader.SetGlobalFloat("_LampOn", on ? 1 : 0);
            if (on)
            {
                var dir = Mathx.Direction(car.yaw);
                Shader.SetGlobalVector("_LampPos", new Vector3(car.x + 2 * dir.x, car.y + .85f, car.z + 2 * dir.y));
                Shader.SetGlobalVector("_LampDir", new Vector3(dir.x, -.085f, dir.y));
            }
        }

        bool mirrorActive;

        void EnsureTargets(int w, int h)
        {
            if (sceneRT && sceneRT.width == w && sceneRT.height == h) return;
            foreach (var rt in new[] { sceneRT, finalRT }) if (rt) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            foreach (var rt in bloom) if (rt) { rt.Release(); UnityEngine.Object.Destroy(rt); }
            sceneRT = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "unclipped scene color", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            finalRT = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "finished frame", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            int[] div = { 2, 2, 2, 4, 4 };
            string[] names = { "soft threshold", "near horizontal", "near vertical", "wide horizontal", "wide vertical" };
            for (int i = 0; i < 5; i++)
                bloom[i] = new RenderTexture(Mathf.Max(1, w / div[i]), Mathf.Max(1, h / div[i]), 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                { name = names[i], filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            sceneRT.Create(); finalRT.Create(); foreach (var rt in bloom) rt.Create();
            ApplyFov();
        }

        static void Submit(Camera c, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(c, request)) RenderPipeline.SubmitRenderRequest(c, request);
            else { c.targetTexture = target; c.Render(); c.targetTexture = null; }
        }

        /// <summary>Draws the mirror, the scene, the bloom chain and the interface card into the finished frame.</summary>
        public void Render(int width, int height)
        {
            EnsureTargets(width, height);
            if (!low && mirrorActive)
            {
                Shader.SetGlobalFloat("_ClipWaterSide", 1);
                Submit(mirrorCam, mirrorRT);
                Shader.SetGlobalFloat("_ClipWaterSide", 0);
                waterMat.SetTexture("_MirrorImage", mirrorRT);
            }
            Submit(cam, sceneRT);
            var read = (Texture)sceneRT;
            Vector2[] axes = { Vector2.zero, new Vector2(1.25f, 0), new Vector2(0, 1.25f), new Vector2(3.7f, 0), new Vector2(0, 2.5f) };
            for (int i = 0; i < 5; i++)
            {
                if (i == 0) Graphics.Blit(read, bloom[0], post, 0);
                else { post.SetVector("_Axis", axes[i]); Graphics.Blit(read, bloom[i], post, 1); }
                read = bloom[i];
            }
            post.SetTexture("_TightGlow", bloom[2]); post.SetTexture("_WideGlow", bloom[4]);
            Graphics.Blit(sceneRT, finalRT, post, 2);
            if (overlay) { post.SetVector("_HudScale", hudScale); Graphics.Blit(overlay, finalRT, post, 3); }
        }

        /// <summary>Shows the finished frame on the back buffer (called from OnGUI repaint).</summary>
        public void Present(Rect screen)
        {
            if (!finalRT) return;
            post.SetFloat("_ToLinear", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0);
            Graphics.DrawTexture(screen, finalRT, post, 4);
        }
    }
}
