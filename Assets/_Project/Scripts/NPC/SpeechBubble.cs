using UnityEngine;

namespace SundownCounty.NPC
{
    /// <summary>Floating line of dialogue above a character's head (billboard). Placeholder for voice audio.</summary>
    public class SpeechBubble : MonoBehaviour
    {
        public TextMesh text;
        public float visibleDistance = 28f;
        float hideAt;
        Transform cam;

        void Awake() { if (text) text.text = ""; }

        public void Say(string line, float seconds = 3f)
        {
            if (!text) return;
            text.text = Wrap(line, 28);
            hideAt = Time.time + seconds;
            text.gameObject.SetActive(true);
        }

        public bool IsSpeaking => text && text.gameObject.activeSelf && Time.time < hideAt;

        void LateUpdate()
        {
            if (!text) return;
            if (Time.time > hideAt) { if (text.gameObject.activeSelf) text.gameObject.SetActive(false); return; }
            if (!cam && Camera.main) cam = Camera.main.transform;
            if (!cam) return;
            bool near = (cam.position - transform.position).sqrMagnitude < visibleDistance * visibleDistance;
            text.GetComponent<MeshRenderer>().enabled = near;
            text.transform.rotation = cam.rotation;
        }

        static string Wrap(string s, int width)
        {
            if (s.Length <= width) return s;
            var sb = new System.Text.StringBuilder(); int col = 0;
            foreach (var word in s.Split(' '))
            {
                if (col + word.Length > width && col > 0) { sb.Append('\n'); col = 0; }
                else if (col > 0) { sb.Append(' '); col++; }
                sb.Append(word); col += word.Length;
            }
            return sb.ToString();
        }
    }
}
