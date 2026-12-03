using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SundownCounty.EditorTools
{
    /// <summary>Builds the single game scene and runs silent batch-mode captures.
    /// Batch use:  Unity.exe -batchmode -projectPath . -executeMethod SundownCounty.EditorTools.SundownSetup.Capture
    ///             -captureShots title,street [-captureDir path] -logFile log.txt
    /// The capture enters play mode with the editor's master audio muted, so nothing is ever heard.</summary>
    [InitializeOnLoad]
    public static class SundownSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/SundownCounty.unity";
        const string CaptureKey = "SundownCapture.active";

        static SundownSetup()
        {
            // Entering play mode reloads the domain; resume watching a capture that is in flight.
            if (SessionState.GetBool(CaptureKey, false)) Watch();
        }

        [MenuItem("Sundown County/Rebuild Scene")]
        public static void BuildScene()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // The county renders off-screen; this camera only clears the back buffer before the finished frame is drawn.
            var display = new GameObject("display");
            var cam = display.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.cullingMask = 0; cam.depth = -100; cam.allowHDR = false; cam.allowMSAA = false;
            display.AddComponent<AudioListener>();
            new GameObject("Sundown County").AddComponent<Boot>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log("[Sundown] scene rebuilt at " + ScenePath);
        }

        /// <summary>Batch entry: (re)build the scene, mute, enter play mode; Boot renders the shots and exits.</summary>
        public static void Capture()
        {
            try
            {
                AssetDatabase.Refresh();
                BuildScene();
                EditorUtility.audioMasterMute = true;
                EditorSceneManager.OpenScene(ScenePath);
                SessionState.SetBool(CaptureKey, true);
                SessionState.SetFloat("SundownCapture.started", (float)EditorApplication.timeSinceStartup);
                Watch();
                EditorApplication.EnterPlaymode();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        static void Watch()
        {
            EditorUtility.audioMasterMute = true;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            EditorUtility.audioMasterMute = true;
            float started = SessionState.GetFloat("SundownCapture.started", 0);
            if (Boot.CaptureResult != 0 || EditorApplication.timeSinceStartup - started > 600)
            {
                int code = Boot.CaptureResult == 1 ? 0 : 1;
                if (Boot.CaptureResult == 0) Debug.LogError("[Sundown] capture timed out");
                SessionState.EraseBool(CaptureKey);
                EditorApplication.update -= Poll;
                EditorApplication.Exit(code);
            }
        }
    }
}
