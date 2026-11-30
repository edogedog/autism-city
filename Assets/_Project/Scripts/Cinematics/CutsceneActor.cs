using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.Cinematics
{
    [Serializable]
    public struct ActorKey
    {
        public float time;
        public Vector2 pos;     // world XZ
        public float yaw;
        public string pose;
        public ActorKey(float t, float x, float z, float yaw, string pose) { time = t; pos = new Vector2(x, z); this.yaw = yaw; this.pose = pose; }
    }

    /// <summary>
    /// Plays a keyframed performance on a primitive rig, sampled from cutscene time (driven by CutsceneDirector so it
    /// stays locked to the Timeline/audio). Layers: keyed pose blend → automatic walk cycle → "improvised" noise
    /// (stronger while the character is loud) → lip-sync jaw. Poses are stepped at <see cref="poseStepFps"/> for a
    /// slightly rotoscoped, hand-animated feel while root motion and cameras stay smooth.
    /// </summary>
    public class CutsceneActor : MonoBehaviour
    {
        public List<ActorKey> keys = new List<ActorKey>();
        public float groundY = 0.16f;
        public float blendTime = 0.35f;
        [Header("Lip sync (loudness 0..1 over time)")]
        public AnimationCurve loudness = new AnimationCurve();
        public float lipSyncStart = 2f;
        public float maxJawAngle = 24f;
        [Header("Feel")]
        public float lifeAmount = 1f;
        public float poseStepFps = 20f;
        public Transform mouthInner;

        readonly Transform[] joints = new Transform[CutscenePoses.Count];
        readonly Quaternion[] rest = new Quaternion[CutscenePoses.Count];
        readonly Vector3[] a = new Vector3[CutscenePoses.Count], b = new Vector3[CutscenePoses.Count], pose = new Vector3[CutscenePoses.Count];
        Transform hips; Vector3 hipsRest; Vector3 mouthBase = Vector3.one;
        bool resolved;
        float seed;

        void Resolve()
        {
            if (resolved) return;
            for (int i = 0; i < CutscenePoses.Count; i++)
            {
                joints[i] = FindDeep(transform, CutscenePoses.JointNames[i]);
                if (joints[i]) rest[i] = joints[i].localRotation;
            }
            hips = FindDeep(transform, "Hips");
            if (mouthInner) mouthBase = mouthInner.localScale;
            if (hips) hipsRest = hips.localPosition;
            seed = (name.GetHashCode() & 1023) * 0.37f;
            resolved = true;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        public float Loudness(float t) => loudness != null && loudness.length > 0 ? Mathf.Clamp01(loudness.Evaluate(t)) : 0f;

        /// <summary>Pose the actor for cutscene time t (seconds).</summary>
        public void Sample(float t)
        {
            Resolve();
            if (keys.Count == 0) return;

            // --- root (smooth) ---
            int k = 0;
            while (k < keys.Count - 1 && keys[k + 1].time <= t) k++;
            var k0 = keys[k];
            var k1 = k < keys.Count - 1 ? keys[k + 1] : k0;
            float seg = Mathf.Max(0.0001f, k1.time - k0.time);
            float u = k1.time > k0.time ? Mathf.Clamp01((t - k0.time) / seg) : 0f;
            float su = Mathf.SmoothStep(0, 1, u);
            Vector2 p = Vector2.Lerp(k0.pos, k1.pos, su);
            float yaw = Mathf.LerpAngle(k0.yaw, k1.yaw, Mathf.SmoothStep(0, 1, Mathf.Clamp01(u * 1.6f)));
            transform.SetPositionAndRotation(new Vector3(p.x, groundY, p.y), Quaternion.Euler(0, yaw, 0));

            // Walk phase from distance travelled up to now (approximate: speed of current segment).
            float speed = (k1.pos - k0.pos).magnitude / seg;
            bool walking = speed > 0.25f && u > 0f && u < 1f;
            float walkPhase = (k0.time + u * seg) * speed * 2.6f;

            // --- stepped pose time (rotoscope feel) ---
            float tp = poseStepFps > 0 ? Mathf.Floor(t * poseStepFps) / poseStepFps : t;

            // Blend from previous key's pose into the current key's pose over blendTime after the key time.
            var prev = k > 0 ? keys[k - 1] : k0;
            float bu = Mathf.Clamp01((tp - k0.time) / blendTime);
            CutscenePoses.Get(prev.pose, tp, a);
            CutscenePoses.Get(k0.pose, tp, b);
            float sb = Mathf.SmoothStep(0, 1, bu);
            for (int i = 0; i < CutscenePoses.Count; i++) pose[i] = Vector3.Lerp(a[i], b[i], sb);

            // --- walk cycle ---
            if (walking)
            {
                float s = Mathf.Sin(walkPhase);
                pose[CutscenePoses.LLeg].x += s * 26f; pose[CutscenePoses.RLeg].x -= s * 26f;
                pose[CutscenePoses.LShin].x += Mathf.Max(0, Mathf.Sin(walkPhase - 1.2f)) * 38f;
                pose[CutscenePoses.RShin].x += Mathf.Max(0, Mathf.Sin(walkPhase + Mathf.PI - 1.2f)) * 38f;
                if (!CutscenePoses.OwnsArms(k0.pose)) { pose[CutscenePoses.LArm].x -= s * 18f; pose[CutscenePoses.RArm].x += s * 18f; }
            }

            // --- improvised life: breathing, sway, agitation that follows the voice ---
            float loud = t >= lipSyncStart ? Loudness(t) : 0f;
            float agit = lifeAmount * (0.6f + loud * 2.2f);
            float n(float f, float o) => (Mathf.PerlinNoise(tp * f + seed, o) - 0.5f) * 2f;
            pose[CutscenePoses.Spine] += new Vector3(n(0.7f, 1) * 2.5f, n(0.5f, 2) * 4f, n(0.6f, 3) * 2f) * agit;
            pose[CutscenePoses.Head] += new Vector3(n(1.6f, 4) * 5f, n(1.1f, 5) * 8f, n(1.3f, 6) * 4f) * agit;
            pose[CutscenePoses.LArm] += new Vector3(n(1.2f, 7) * 5f, 0, n(1.0f, 8) * 4f) * agit;
            pose[CutscenePoses.RArm] += new Vector3(n(1.25f, 9) * 5f, 0, n(1.05f, 10) * 4f) * agit;

            // --- lip sync ---
            float jaw = loud > 0.08f ? Mathf.Lerp(3f, maxJawAngle, loud) : 0f;
            pose[CutscenePoses.Jaw] = new Vector3(jaw, 0, 0);
            if (mouthInner) mouthInner.localScale = Vector3.Scale(mouthBase, new Vector3(1f, Mathf.Lerp(0.6f, 2.6f, jaw / Mathf.Max(1f, maxJawAngle)), 1f));

            for (int i = 0; i < CutscenePoses.Count; i++)
                if (joints[i]) joints[i].localRotation = rest[i] * Quaternion.Euler(pose[i]);

            if (hips)
            {
                float bob = walking ? Mathf.Abs(Mathf.Cos(walkPhase)) * 0.035f : 0f;
                float breathe = Mathf.Sin(tp * 1.7f + seed) * 0.006f;
                float stomp = loud * 0.02f * Mathf.Abs(n(3f, 11));
                hips.localPosition = hipsRest + new Vector3(0, bob + breathe - stomp, 0);
            }
        }

        public Transform Joint(string name) { Resolve(); return FindDeep(transform, name); }
    }
}
