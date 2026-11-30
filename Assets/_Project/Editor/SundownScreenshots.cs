using System.IO;
using SundownCounty.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>Renders review screenshots from fixed street-level viewpoints into &lt;project&gt;/Screenshots.</summary>
    public static class SundownScreenshots
    {
        struct Shot { public string name; public Vector3 pos; public Vector3 look; public float hour; }

        static readonly Shot[] Shots =
        {
            new Shot { name = "01_apartments_sunset", pos = new Vector3(-50, 2.2f, 36), look = new Vector3(-72, 4, 66), hour = 18.2f },
            new Shot { name = "02_door28", pos = new Vector3(-77, 1.7f, 59), look = new Vector3(-79, 1.5f, 66), hour = 18.4f },
            new Shot { name = "03_street_sunset", pos = new Vector3(-17, 1.8f, -40), look = new Vector3(-20, 3, 40), hour = 18.3f },
            new Shot { name = "04_beach_ferris", pos = new Vector3(70, 2f, 0), look = new Vector3(88, 12, -45), hour = 19.4f },
            new Shot { name = "05_store_night", pos = new Vector3(4, 1.8f, -4), look = new Vector3(4, 4, 20), hour = 21.5f },
            new Shot { name = "06_ferris_night", pos = new Vector3(68, 2f, 10), look = new Vector3(88, 15, -45), hour = 21.5f },
            new Shot { name = "07_aerial_day", pos = new Vector3(-150, 90, -150), look = new Vector3(-20, 0, 0), hour = 13f },
        };

        [MenuItem("Sundown County/Capture Review Screenshots", priority = 22)]
        public static void CaptureMenu() { Capture(); EditorUtility.RevealInFinder(OutDir); }

        static string OutDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));

        public static void Capture()
        {
            var scene = EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
            Directory.CreateDirectory(OutDir);
            var cam = Camera.main;
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            // Hide HUD/player so shots show the world.
            var player = GameObject.Find("Player");
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            foreach (var s in Shots)
            {
                cycle.timeOfDay = s.hour;
                cycle.UseRuntimeMaterialClones();
                SundownCounty.UI.WorldTextFontSync.SyncAll();
                cycle.ApplyNow();
                // Fire night-light events so lamps/headlights match the time.
                foreach (var lamp in Object.FindObjectsByType<StreetLamp>()) if (lamp.lamp) lamp.lamp.enabled = DayNightCycle.IsNight;
                cam.transform.position = s.pos;
                cam.transform.LookAt(s.look);
                cam.fieldOfView = s.name.Contains("aerial") ? 50 : 62;
                cam.targetTexture = rt;
                cam.Render();
                cam.Render(); // second render lets temporal/auto effects settle
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, s.name + ".png"), tex.EncodeToPNG());
                cam.targetTexture = null;
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(rt);
            Debug.Log("[Screenshots] Saved to " + OutDir);
            EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath); // discard edits
        }

        /// <summary>Renders the Don Culo cutscene at key moments of each shot (compare with the storyboard).</summary>
        [MenuItem("Sundown County/Capture Cutscene Shots", priority = 23)]
        public static void CaptureCutsceneMenu() { CaptureCutscene(); EditorUtility.RevealInFinder(OutDir); }

        public static void CaptureCutscene()
        {
            EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
            Directory.CreateDirectory(OutDir);
            var cd = Object.FindObjectsByType<SundownCounty.Cinematics.CutsceneDirector>(FindObjectsInactive.Include);
            if (cd.Length == 0) { Debug.LogError("[Screenshots] No cutscene in scene"); return; }
            var d = cd[0];
            var cycle = Object.FindAnyObjectByType<DayNightCycle>();
            cycle.timeOfDay = 18.4f; cycle.UseRuntimeMaterialClones(); cycle.ApplyNow();
            SundownCounty.UI.WorldTextFontSync.SyncAll();
            d.setRoot.SetActive(true);
            var player = GameObject.Find("Player"); if (player) player.SetActive(false);
            var cam = Camera.main;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            float[] times = { 1.0f, 3.6f, 5.0f, 7.6f, 11.6f, 13.6f, 14.7f, 15.15f, 17.0f, 21.5f, 24.5f, 26.8f };
            foreach (float t in times)
            {
                d.props.ResetProps();
                d.SampleAll(t, false);
                var shot = d.shots[Mathf.Max(0, d.CurrentShot)];
                cam.transform.SetPositionAndRotation(shot.transform.position, shot.transform.rotation);
                cam.fieldOfView = shot.fov;
                SundownCounty.UI.WorldTextFontSync.SyncAll();
                cam.targetTexture = rt;
                cam.Render(); cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, $"cut_{t:00.00}s_shot{d.CurrentShot + 1}.png"), tex.EncodeToPNG());
                cam.targetTexture = null; RenderTexture.active = null;
            }
            Object.DestroyImmediate(rt);
            Debug.Log("[Screenshots] Cutscene shots saved to " + OutDir);
            EditorSceneManager.OpenScene(SundownWorldBuilder.ScenePath);
        }
    }
}
