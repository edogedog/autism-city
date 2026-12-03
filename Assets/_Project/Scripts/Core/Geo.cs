using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace SundownCounty
{
    /// <summary>Scene-graph helpers standing in for Panda3D NodePaths: batches become GameObjects that render with the
    /// county surface shader; per-node shader inputs become material property blocks. Heading, pitch and roll are
    /// stored per node like Panda's componentwise transforms, so set_p keeps the heading and roll last given.</summary>
    public static class Geo
    {
        public static Shader surfaceShader;
        public static Texture2D atlas;
        static Material surface, glass;
        static readonly Dictionary<Texture, Material> atlasMaterials = new Dictionary<Texture, Material>();
        static readonly Dictionary<Texture, Material> atlasGlass = new Dictionary<Texture, Material>();

        public static Material Surface => surface ??= MakeSurface(atlas, false);
        public static Material Glass => glass ??= MakeSurface(atlas, true);

        public static Material MakeSurface(Texture tex, bool isGlass)
        {
            var m = new Material(surfaceShader) { name = isGlass ? "county glass" : "county surface" };
            m.SetTexture("_Atlas", tex);
            if (isGlass)
            {
                m.SetFloat("_GlassAlpha", 1);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.renderQueue = 3005;
            }
            return m;
        }

        public static Material ForAtlas(Texture tex, bool isGlass = false)
        {
            var map = isGlass ? atlasGlass : atlasMaterials;
            if (!map.TryGetValue(tex, out var m)) map[tex] = m = MakeSurface(tex, isGlass);
            return m;
        }

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static GameObject Node(string name, GameObject parent) => Node(name, parent ? parent.transform : null);

        /// <summary>Batch.node(name) reparented under parent.</summary>
        public static GameObject Spawn(Batch b, string name, Transform parent, Material mat = null)
        {
            var go = Node(name, parent);
            if (b.Empty) return go;
            return Attach(go, b.ToMesh(name), mat);
        }

        public static GameObject SpawnMesh(Mesh mesh, string name, Transform parent, Material mat = null)
            => Attach(Node(name, parent), mesh, mat);

        static GameObject Attach(GameObject go, Mesh mesh, Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat ?? Surface;
            mr.shadowCastingMode = ShadowCastingMode.TwoSided;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        // ---- lru_cache'd meshes: templates live under an inactive root and copy_to instantiates them ----
        static Transform templates;
        public static Transform Templates
        {
            get
            {
                if (!templates) { var go = new GameObject("lru templates"); go.SetActive(false); Object.DontDestroyOnLoad(go); templates = go.transform; }
                return templates;
            }
        }

        public static GameObject Template(Batch b, string name, Material mat = null) => Spawn(b, name, Templates, mat);

        /// <summary>NodePath.copy_to(parent).</summary>
        public static GameObject CopyTo(this GameObject template, Transform parent)
        {
            var go = Object.Instantiate(template, parent, false);
            go.name = template.name;
            return go;
        }

        public static GameObject CopyTo(this GameObject template, GameObject parent) => CopyTo(template, parent.transform);

        // ---- componentwise transforms ----
        sealed class Hpr3 { public float h, p, r; }
        static readonly ConditionalWeakTable<Transform, Hpr3> hprs = new ConditionalWeakTable<Transform, Hpr3>();

        static Hpr3 State(Transform t)
        {
            if (hprs.TryGetValue(t, out var s)) return s;
            var e = t.localEulerAngles;
            s = new Hpr3 { h = Wrap(-e.y), p = Wrap(-e.x), r = Wrap(-e.z) };
            hprs.Add(t, s);
            return s;
        }

        static float Wrap(float a) { a = Mathx.PyMod(a + 180f, 360f) - 180f; return Mathf.Abs(a) < 1e-4f ? 0f : a; }

        static void Apply(Transform t, Hpr3 s) => t.localRotation = Mathx.Hpr(s.h, s.p, s.r);

        public static void SetPos(this GameObject go, float x, float y, float z) => go.transform.localPosition = new Vector3(x, y, z);
        public static void SetPos(this GameObject go, Vector3 p) => go.transform.localPosition = p;
        public static Vector3 GetPos(this GameObject go) => go.transform.localPosition;
        public static void SetX(this GameObject go, float x) { var p = go.transform.localPosition; p.x = x; go.transform.localPosition = p; }
        public static void SetY(this GameObject go, float y) { var p = go.transform.localPosition; p.y = y; go.transform.localPosition = p; }
        public static void SetZ(this GameObject go, float z) { var p = go.transform.localPosition; p.z = z; go.transform.localPosition = p; }

        /// <summary>Panda set_h(h): heading about +Y, counter-clockwise from above, keeping pitch and roll.</summary>
        public static void SetH(this GameObject go, float h) { var s = State(go.transform); s.h = h; Apply(go.transform, s); }
        public static void SetP(this GameObject go, float p) { var s = State(go.transform); s.p = p; Apply(go.transform, s); }
        public static void SetR(this GameObject go, float r) { var s = State(go.transform); s.r = r; Apply(go.transform, s); }
        public static void SetHpr(this GameObject go, float h, float p, float r) { var s = State(go.transform); s.h = h; s.p = p; s.r = r; Apply(go.transform, s); }
        public static float GetH(this GameObject go) => State(go.transform).h;
        public static float GetP(this GameObject go) => State(go.transform).p;
        public static float GetR(this GameObject go) => State(go.transform).r;

        public static void SetScale(this GameObject go, float s) => go.transform.localScale = new Vector3(s, s, s);
        public static void SetScale(this GameObject go, float x, float y, float z) => go.transform.localScale = new Vector3(x, y, z);

        /// <summary>look_at(other, point): +Z towards a point given in other's space (null = world), no roll.</summary>
        public static void LookAt(this GameObject go, Transform other, Vector3 point)
        {
            var t = go.transform;
            var world = other ? other.TransformPoint(point) : point;
            var local = t.parent ? t.parent.InverseTransformPoint(world) : world;
            LookDir(go, local - t.localPosition);
        }

        /// <summary>Orient +Z along a direction in the parent's space, the way look_at resolves heading and pitch.</summary>
        public static void LookDir(this GameObject go, Vector3 d)
        {
            if (d.sqrMagnitude < 1e-12f) return;
            var s = State(go.transform);
            s.h = Mathf.Atan2(-d.x, d.z) * Mathf.Rad2Deg;
            s.p = Mathf.Atan2(d.y, Mathf.Sqrt(d.x * d.x + d.z * d.z)) * Mathf.Rad2Deg;
            s.r = 0;
            Apply(go.transform, s);
        }

        /// <summary>set_quat(other.get_quat()).</summary>
        public static void SetQuatFrom(this GameObject go, GameObject other)
        {
            var a = State(other.transform); var s = State(go.transform);
            s.h = a.h; s.p = a.p; s.r = a.r;
            go.transform.localRotation = other.transform.localRotation;
        }

        /// <summary>set_hpr(other, h, p, r): orientation expressed relative to another node.</summary>
        public static void SetHpr(this GameObject go, Transform other, float h, float p, float r)
        {
            var t = go.transform;
            var world = (other ? other.rotation : Quaternion.identity) * Mathx.Hpr(h, p, r);
            t.rotation = world;
            hprs.Remove(t);
        }

        /// <summary>set_quat(q): a raw local rotation (Panda composes quaternions left to right; callers pass Unity order).</summary>
        public static void SetQuat(this GameObject go, Quaternion q) { go.transform.localRotation = q; hprs.Remove(go.transform); }

        /// <summary>get_relative_point(other, point).</summary>
        public static Vector3 RelativePoint(this GameObject go, Transform other, Vector3 point)
        {
            var world = other ? other.TransformPoint(point) : point;
            return go.transform.InverseTransformPoint(world);
        }

        /// <summary>get_pos(other).</summary>
        public static Vector3 GetPos(this GameObject go, Transform other)
            => other ? other.InverseTransformPoint(go.transform.position) : go.transform.position;

        public static void Show(this GameObject go) { if (!go.activeSelf) go.SetActive(true); }
        public static void Hide(this GameObject go) { if (go.activeSelf) go.SetActive(false); }
        public static bool IsHidden(this GameObject go) => !go.activeSelf;
        public static void Show(this GameObject go, bool visible) { if (visible) go.Show(); else go.Hide(); }

        /// <summary>remove_node: detached at once so later child walks no longer see it.</summary>
        public static void Remove(this GameObject go)
        {
            if (!go) return;
            go.SetActive(false);
            go.transform.SetParent(null, false);
            Object.Destroy(go);
        }

        static readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

        /// <summary>set_shader_input on a node: applies to every renderer underneath.</summary>
        public static void SetInput(this GameObject go, string name, float value)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(block);
                block.SetFloat(name, value);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>set_color_scale on a node.</summary>
        public static void SetColorScale(this GameObject go, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(block);
                // A vector, not a colour: the county shaders work in display space, so no linear conversion.
                block.SetVector("_ColorScale", new Vector4(c.r, c.g, c.b, c.a));
                r.SetPropertyBlock(block);
            }
        }

        public static void SetColorScale(this GameObject go, float r, float g, float b, float a = 1) => SetColorScale(go, new Color(r, g, b, a));

        public static void SetLayerRecursive(this GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        public static void SetShadowMode(this GameObject go, ShadowCastingMode mode)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
        }
    }
}
