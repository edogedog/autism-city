using System.Collections.Generic;
using SundownCounty.Missions;
using SundownCounty.Police;
using SundownCounty.Traffic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SundownCounty.UI
{
    /// <summary>
    /// Top-down minimap (rotates with the camera heading) and full neighbourhood map on M. Blips live on a map-only
    /// layer (the gameplay camera never renders them): player arrow, objective, police units, plus a GPS route drawn
    /// along the road graph to the current objective.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        public Camera mapCamera;
        public RawImage miniImage, bigImage;
        public Transform playerBlip, objectiveBlip;
        public GameObject policeBlipTemplate;
        public LineRenderer gpsLine;
        public float miniSize = 75f, bigSize = 215f;
        public Vector3 bigCenter = new Vector3(-30f, 0f, 0f);
        public float height = 150f, blipHeight = 90f;

        public bool BigMapOpen { get; private set; }
        Transform player; Camera mainCam;
        readonly List<GameObject> policeBlips = new List<GameObject>();
        float nextRoute;

        void Start()
        {
            var p = GameObject.FindWithTag("Player"); player = p ? p.transform : null;
            mainCam = Camera.main;
            if (bigImage) bigImage.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!player || !mapCamera) return;
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame && SundownCounty.Player.PlayerInputReader.InputEnabled) ToggleBigMap();

            float yaw = mainCam ? mainCam.transform.eulerAngles.y : 0f;
            if (BigMapOpen)
            {
                mapCamera.orthographicSize = bigSize;
                mapCamera.transform.SetPositionAndRotation(bigCenter + Vector3.up * height, Quaternion.Euler(90f, 0f, 0f));
            }
            else
            {
                mapCamera.orthographicSize = miniSize;
                mapCamera.transform.SetPositionAndRotation(player.position + Vector3.up * height, Quaternion.Euler(90f, yaw, 0f));
            }

            float scale = BigMapOpen ? 2.8f : 1f;
            if (playerBlip)
            {
                playerBlip.position = new Vector3(player.position.x, blipHeight, player.position.z);
                Vector3 fwd = player.forward; fwd.y = 0;
                if (player.parent) fwd = player.parent.forward;
                if (fwd.sqrMagnitude > 0.01f) playerBlip.rotation = Quaternion.LookRotation(fwd.normalized);
                playerBlip.localScale = Vector3.one * scale;
            }
            var target = MissionManager.CurrentTarget;
            if (objectiveBlip)
            {
                objectiveBlip.gameObject.SetActive(target.HasValue);
                if (target.HasValue) { objectiveBlip.position = new Vector3(target.Value.x, blipHeight - 1f, target.Value.z); objectiveBlip.localScale = new Vector3(scale, 1f, scale); }
            }
            UpdatePolice(scale);
            if (Time.time > nextRoute) { nextRoute = Time.time + 1f; UpdateRoute(target); }
        }

        public void ToggleBigMap()
        {
            BigMapOpen = !BigMapOpen;
            if (bigImage) bigImage.gameObject.SetActive(BigMapOpen);
            if (miniImage) miniImage.gameObject.SetActive(!BigMapOpen);
        }

        void UpdatePolice(float scale)
        {
            int i = 0;
            if (policeBlipTemplate)
                foreach (var u in PoliceUnit.All)
                {
                    if (!u) continue;
                    if (i >= policeBlips.Count) policeBlips.Add(Instantiate(policeBlipTemplate, transform));
                    var b = policeBlips[i++];
                    b.SetActive(true);
                    b.transform.position = new Vector3(u.transform.position.x, blipHeight - 0.5f, u.transform.position.z);
                    b.transform.localScale = new Vector3(scale, 1f, scale) * (Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? 1f : 0.7f);
                }
            for (; i < policeBlips.Count; i++) policeBlips[i].SetActive(false);
        }

        void UpdateRoute(Vector3? target)
        {
            if (!gpsLine) return;
            var net = TrafficNetwork.Instance;
            if (!target.HasValue || !net) { gpsLine.positionCount = 0; return; }
            var route = net.FindPath(net.NearestJunction(player.position), net.NearestJunction(target.Value));
            var pts = new List<Vector3> { player.position };
            foreach (var j in route) pts.Add(net.junctions[j].position);
            pts.Add(target.Value);
            gpsLine.positionCount = pts.Count;
            for (int k = 0; k < pts.Count; k++) gpsLine.SetPosition(k, new Vector3(pts[k].x, blipHeight - 2f, pts[k].z));
            gpsLine.widthMultiplier = BigMapOpen ? 5f : 3f;
        }
    }
}
