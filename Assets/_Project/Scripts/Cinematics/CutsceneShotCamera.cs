using UnityEngine;

namespace SundownCounty.Cinematics
{
    /// <summary>
    /// One cutscene shot: a Cinemachine camera whose position and look-at target drift slowly across the shot
    /// (subtle dolly/pan), with Cinemachine handheld noise layered on top for a GTA-style operated feel.
    /// </summary>
    public class CutsceneShotCamera : MonoBehaviour
    {
        public float start, end;
        public Vector3 posStart, posEnd, lookStart, lookEnd;
        public float fov = 50f;

        public bool Contains(float t) => t >= start && t < end;

        public void Sample(float t)
        {
            float u = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
            Vector3 p = Vector3.Lerp(posStart, posEnd, u);
            Vector3 l = Vector3.Lerp(lookStart, lookEnd, u);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(l - p, Vector3.up));
        }
    }
}
