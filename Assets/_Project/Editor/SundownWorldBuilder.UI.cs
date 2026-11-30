using SundownCounty.Core;
using SundownCounty.SaveSystem;
using SundownCounty.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static SundownCounty.EditorTools.BuildKit;

namespace SundownCounty.EditorTools
{
    /// <summary>Save system objects, title/pause/settings menus, minimap + full map.</summary>
    public static partial class SundownWorldBuilder
    {
        static void BuildSaveMenusAndMap()
        {
            // ---- save system + safehouse save point
            var saveGo = new GameObject("SaveManager");
            var sm = saveGo.AddComponent<SaveManager>();
            var shSpawn = GameObject.Find("SafehouseSpawn");
            sm.safehouse = shSpawn ? shSpawn.transform : null;
            var marker = GameObject.Find("SaveMarker");
            if (marker)
            {
                var sp = new GameObject("SavePoint");
                sp.transform.position = marker.transform.position + Vector3.up * 0.8f;
                var bc = sp.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(2.4f, 1.6f, 2.4f);
                sp.AddComponent<SavePoint>();
            }

            // ---- event system (Input System UI module)
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            // ---- menus canvas
            var canvasGo = new GameObject("Menus");
            var canvas = canvasGo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            var menus = canvasGo.AddComponent<GameMenus>();

            GameObject Panel(string name, Color bg)
            {
                var p = new GameObject(name, typeof(RectTransform));
                p.transform.SetParent(canvasGo.transform, false);
                var rt = (RectTransform)p.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var img = p.AddComponent<Image>(); img.color = bg;
                return p;
            }
            void Button(GameObject panel, string name, string label, float y)
            {
                var b = new GameObject(name, typeof(RectTransform));
                b.transform.SetParent(panel.transform, false);
                var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(420, 64); rt.anchoredPosition = new Vector2(0, y);
                var img = b.AddComponent<Image>(); img.color = new Color(0.12f, 0.1f, 0.16f, 0.92f);
                var btn = b.AddComponent<Button>();
                var colors = btn.colors; colors.highlightedColor = new Color(1f, 0.55f, 0.35f); colors.pressedColor = new Color(1f, 0.8f, 0.4f); colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f); btn.colors = colors;
                var t = UIText(b.transform, "Label", new Vector2(0.5f, 0.5f), new Vector2(400, 60), 32, TextAnchor.MiddleCenter, Color.white);
                t.text = label;
            }
            Text Title(GameObject panel, string text, float y, int size, Color c)
            {
                var t = UIText(panel.transform, "Title", new Vector2(0.5f, 0.5f), new Vector2(1600, 160), size, TextAnchor.MiddleCenter, c);
                t.rectTransform.anchoredPosition = new Vector2(0, y); t.text = text; return t;
            }

            var title = Panel("TitlePanel", new Color(0.08f, 0.03f, 0.08f, 0.82f));
            Title(title, "SUNDOWN COUNTY", 300, 110, new Color(1f, 0.55f, 0.35f));
            Title(title, "a small town with big problems", 215, 30, new Color(1f, 0.85f, 0.7f));
            Button(title, "NewGame", "NEW GAME", 60); Button(title, "Continue", "CONTINUE", -20); Button(title, "Quit", "QUIT", -100);
            var status = UIText(title.transform, "Status", new Vector2(0.5f, 0.5f), new Vector2(1200, 50), 24, TextAnchor.MiddleCenter, new Color(0.8f, 0.9f, 0.8f));
            status.rectTransform.anchoredPosition = new Vector2(0, -190);

            var pause = Panel("PausePanel", new Color(0, 0, 0, 0.6f));
            Title(pause, "PAUSED", 280, 80, Color.white);
            Button(pause, "Resume", "RESUME", 140); Button(pause, "Save", "SAVE GAME", 60); Button(pause, "Load", "LOAD GAME", -20);
            Button(pause, "Settings", "SETTINGS", -100); Button(pause, "QuitTitle", "QUIT TO TITLE", -180);

            var settings = Panel("SettingsPanel", new Color(0, 0, 0, 0.7f));
            Title(settings, "SETTINGS", 300, 70, Color.white);
            var stext = UIText(settings.transform, "SettingsText", new Vector2(0.5f, 0.5f), new Vector2(900, 160), 32, TextAnchor.MiddleCenter, Color.white);
            stext.rectTransform.anchoredPosition = new Vector2(0, 170);
            Button(settings, "Quality", "GRAPHICS QUALITY", 40);
            Button(settings, "VolDown", "VOLUME −", -40); Button(settings, "VolUp", "VOLUME +", -110);
            Button(settings, "SensDown", "SENSITIVITY −", -180); Button(settings, "SensUp", "SENSITIVITY +", -250);
            Button(settings, "Back", "BACK", -340);

            menus.titlePanel = title; menus.pausePanel = pause; menus.settingsPanel = settings;
            menus.settingsText = stext; menus.titleStatusText = status;
            title.SetActive(false); pause.SetActive(false); settings.SetActive(false);

            // ---- minimap
            var cam = Camera.main;
            cam.cullingMask &= ~(1 << GameLayers.MapOnly);
            EnsureFolder("Assets/_Project/Data");
            string rtPath = "Assets/_Project/Data/MinimapRT.renderTexture";
            AssetDatabase.DeleteAsset(rtPath);
            var rtex = new RenderTexture(384, 384, 16, RenderTextureFormat.ARGB32) { name = "MinimapRT" };
            AssetDatabase.CreateAsset(rtex, rtPath);
            var mapCamGo = new GameObject("MinimapCamera");
            var mapCam = mapCamGo.AddComponent<Camera>();
            mapCam.orthographic = true; mapCam.orthographicSize = 75f; mapCam.nearClipPlane = 1f; mapCam.farClipPlane = 400f;
            mapCam.clearFlags = CameraClearFlags.SolidColor; mapCam.backgroundColor = new Color(0.08f, 0.12f, 0.18f);
            mapCam.cullingMask = (1 << 0) | (1 << GameLayers.Vehicle) | (1 << GameLayers.MapOnly);
            mapCam.targetTexture = rtex; mapCam.depth = -10;
            var mdata = mapCam.GetUniversalAdditionalCameraData(); mdata.renderPostProcessing = false; mdata.renderShadows = false;
            var mm = mapCamGo.AddComponent<Minimap>();
            mm.mapCamera = mapCam;

            var blips = Group("MapBlips", null).transform;
            var white = Mat("BlipPlayer", Color.white, 0.2f, 0, new Color(2.5f, 2.5f, 2.5f));
            var pb = Group("PlayerBlip", blips).transform;
            Box("Body", pb, Vector3.zero, new Vector3(3f, 0.3f, 4.5f), white, false);
            Box("Nose", pb, new Vector3(0, 0, 3.2f), new Vector3(1.4f, 0.3f, 2f), white, false);
            var ob = Prim(PrimitiveType.Cylinder, "ObjectiveBlip", blips, Vector3.zero, new Vector3(9f, 0.2f, 9f), Mat("BlipObjective", new Color(1f, 0.85f, 0.2f), 0.2f, 0, new Color(3f, 2.4f, 0.4f)));
            var police = Prim(PrimitiveType.Cylinder, "PoliceBlip", blips, Vector3.zero, new Vector3(6f, 0.2f, 6f), Mat("BlipPolice", new Color(0.9f, 0.1f, 0.2f), 0.2f, 0, new Color(3f, 0.2f, 0.6f)));
            police.SetActive(false);
            var gpsGo = Group("GPSRoute", blips);
            var lr = gpsGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = Mat("GPSLine", new Color(1f, 0.75f, 0.2f), 0.2f, 0, new Color(2.5f, 1.8f, 0.3f));
            lr.widthMultiplier = 3f; lr.positionCount = 0; lr.numCornerVertices = 2; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameLayers.SetLayerRecursive(blips.gameObject, GameLayers.MapOnly);
            mm.playerBlip = pb; mm.objectiveBlip = ob.transform; mm.policeBlipTemplate = police; mm.gpsLine = lr;

            var hud = Object.FindAnyObjectByType<HUDController>();
            var g = hud.gameplayGroup.transform;
            RawImage MapImage(Transform parent, string name, Vector2 anchor, float size, bool border)
            {
                if (border)
                {
                    var bgo = new GameObject(name + "Border", typeof(RectTransform)); bgo.transform.SetParent(parent, false);
                    var brt = (RectTransform)bgo.transform; brt.anchorMin = brt.anchorMax = anchor; brt.sizeDelta = new Vector2(size + 10, size + 10);
                    bgo.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
                }
                var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
                var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = anchor; rt.sizeDelta = new Vector2(size, size);
                var ri = go.AddComponent<RawImage>(); ri.texture = rtex; ri.raycastTarget = false;
                return ri;
            }
            mm.miniImage = MapImage(g, "Minimap", new Vector2(0.095f, 0.17f), 280f, true);
            mm.bigImage = MapImage(hud.transform, "BigMap", new Vector2(0.5f, 0.5f), 900f, true);
            // The big map's border object sits outside; toggle both via the image's parent visibility in Minimap.
            var bigBorder = hud.transform.Find("BigMapBorder"); if (bigBorder) { bigBorder.SetParent(mm.bigImage.transform, true); bigBorder.SetAsFirstSibling(); }
            mm.bigImage.gameObject.SetActive(false);
            // Health sits above the minimap now.
            hud.healthText.rectTransform.anchorMin = hud.healthText.rectTransform.anchorMax = new Vector2(0.095f, 0.335f);
            hud.healthText.alignment = TextAnchor.MiddleCenter;
            hud.controlsText.text += "\nM map · Esc pause menu · save at the safehouse marker";
        }
    }
}
