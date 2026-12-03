using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SundownCounty
{
    /// <summary>Scene entry point: main.py's make_game and the Ursina update/input hooks. With -captureShots it renders named
    /// views to PNG files in silence and quits (used by the batch-mode checks).</summary>
    public sealed class Boot : MonoBehaviour
    {
        /// <summary>0 while a capture runs, 1 when it finished, 2 when it failed.</summary>
        public static int CaptureResult;

        County county; bool capturing;

        static string Arg(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        static bool Flag(string[] args, params string[] names)
        {
            foreach (var a in args) foreach (var n in names) if (string.Equals(a, n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            string shots = Arg(args, "-captureShots");
            if (shots != null)
            {
                AudioListener.volume = 0; AudioListener.pause = true; capturing = true;
                CaptureResult = 0;
                yield return Capture(shots.Split(','), Arg(args, "-captureDir") ?? Path.Combine(Application.dataPath, "..", "Captures"));
                yield break;
            }
            bool low = Flag(args, "-low", "--low");
#if !UNITY_EDITOR
            // main.py opens a 1280x720 window (960x540 with --low); Display switches to fullscreen when display.json asks.
            if (Screen.fullScreenMode == FullScreenMode.Windowed) Screen.SetResolution(low ? 960 : 1280, low ? 540 : 720, FullScreenMode.Windowed);
#endif
            string cache = Application.persistentDataPath;
            Directory.CreateDirectory(cache);
            Debug.Log("Sundown County / preparing the county...");
            county = new County(transform, cache, low, false, Flag(args, "-mute", "--mute"));
        }

        void Update()
        {
            if (county == null || capturing) return;
            foreach (var key in Keys.Poll()) county.Input(key);
            county.Frame(Time.deltaTime);
            county.renderer.Render(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
        }

        void OnGUI()
        {
            if (county != null && Event.current.type == EventType.Repaint) county.renderer.Present(new Rect(0, 0, Screen.width, Screen.height));
        }

        void OnApplicationQuit()
        {
            if (county != null && !capturing) county.Save();
        }

        void OnDestroy() => county?.Dispose();

        // ---- batch captures ----
        IEnumerator Capture(string[] shots, string dir)
        {
            // A fresh data folder keeps captures independent of the player's campaign.
            string cache = Path.Combine(Application.temporaryCachePath, "capture");
            bool ok = Try(() =>
            {
                if (Directory.Exists(cache)) Directory.Delete(cache, true);
                Directory.CreateDirectory(cache);
                county = new County(transform, cache, false, true, true);
            });
            yield return null; yield return null;
            if (ok)
                foreach (var shot in shots)
                {
                    ok &= Try(() => Shoot(shot.Trim(), dir));
                    yield return null;
                }
            Debug.Log(ok ? "[Sundown] capture finished" : "[Sundown] capture FAILED");
            CaptureResult = ok ? 1 : 2;
#if !UNITY_EDITOR
            Application.Quit(ok ? 0 : 1);
#endif
        }

        static bool Try(Action step)
        {
            try { step(); return true; }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        void Manual(Vector3 eye, Vector3 dest, float fov, Vector2 at)
        {
            var g = county;
            g.hud.Attach(false);
            g.city.StreamProps(at.x, at.y);
            var cam = g.renderer.cam.transform;
            cam.position = eye; cam.LookAt(dest, Vector3.up);
            g.fov = fov; g.display.Project();
            g.city.Cutaway(at.x, at.y, eye.y);
            g.renderer.Frame(eye, new Vector3(at.x, g.world.Ground(at.x, at.y) + 1.28f, at.y), 3f, null, null);
        }

        void Game(string mode)
        {
            var g = county;
            g.hud.Attach(true);
            if (g.mode != mode) g.SetMode(mode);
            g.city.StreamProps(g.pos.x, g.pos.y);
            g.CameraFrame(1 / 60f, true); g.hud.Draw(0, true);
        }

        void Door28(float t)
        {
            var g = county;
            if (g.missions.dogJob == null || g.missions.dogJob.scene == null)
            {
                if (g.mode != "play") g.SetMode("play");
                g.px = Sites.BELL.x; g.pz = Sites.BELL.y; g.py = g.world.Ground(g.px, g.pz); g.yaw = g.camYaw = 0;
                g.missions.Start(0, false);
                if (!g.missions.dogJob.Interact()) throw new InvalidOperationException("door 28 did not open");
            }
            g.hud.Attach(true);
            g.missions.dogJob.scene.Pose(t);
            g.CameraFrame(0, true); g.hud.Draw(0, true);
        }

        void Salud(float t)
        {
            var g = county;
            if (g.missions.dogJob == null || !(g.missions.dogJob.scene is SaludScene))
            {
                if (g.mode != "play") g.SetMode("play");
                g.missions.Start(0, false);
                g.missions.dogJob.SkipTo(8);
                if (!g.missions.dogJob.Interact()) throw new InvalidOperationException("door 28 did not open for the salud scene");
            }
            g.hud.Attach(true);
            g.missions.dogJob.scene.Pose(t);
            g.CameraFrame(0, true); g.hud.Draw(0, true);
        }

        float fightClock;

        /// <summary>Plays the La Cueva encounter in fixed steps up to the given number of seconds, the player standing at
        /// the door and unhurt, then frames the alley.</summary>
        void Fight(float seconds, bool reverse)
        {
            var g = county;
            if (g.missions.dogJob == null || g.missions.dogJob.encounter == null)
            {
                if (g.mode != "play") g.SetMode("play");
                g.missions.Start(0, false);
                g.missions.dogJob.SkipTo(5);
                g.city.StreamProps(g.px, g.pz);
                if (!g.missions.dogJob.Interact()) throw new InvalidOperationException("the alley door did not take the dog");
                fightClock = 0;
            }
            var step = typeof(County).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            while (fightClock < seconds)
            {
                g.invuln = 999; g.health = 100;
                step.Invoke(g, new object[] { 1 / 60f }); fightClock += 1 / 60f;
            }
            var e = g.missions.dogJob.encounter;
            Debug.Log($"[Sundown] fight {seconds:0.0}s phase {e?.phase} stage {g.missions.stage} gunner {(e?.gunner == null ? "none" : e.gunner.dead ? "dead" : "up")} instruction '{g.missions.instruction}'");
            if (reverse) Manual(new Vector3(-349.6f, 1.9f, 36.5f), new Vector3(-350.4f, 1.1f, 23f), 66, new Vector2(-349.5f, 28));
            else Manual(new Vector3(-348.6f, 2.1f, 14.2f), new Vector3(-350.6f, 1.2f, 27f), 64, new Vector2(-349.5f, 22));
        }

        void Shoot(string name, string dir)
        {
            var g = county; Vector2 at = World.SPAWN;
            if (name.StartsWith("envelope:", StringComparison.Ordinal))
            {
                // Loudness per 100 ms of a recording, for timing cuts to the voice track.
                var clip = Resources.Load<AudioClip>(name.Substring(9));
                var data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
                var sb = new System.Text.StringBuilder($"[Sundown] envelope {name.Substring(9)} length {clip.length:0.000}s\n");
                int win = clip.frequency / 10 * clip.channels;
                for (int s = 0; s < data.Length; s += win)
                {
                    double acc = 0; int end = Math.Min(data.Length, s + win);
                    for (int i = s; i < end; i++) acc += data[i] * data[i];
                    double db = 20 * Math.Log10(Math.Sqrt(acc / Math.Max(1, end - s)) + 1e-9);
                    sb.Append((s / (double)(clip.frequency * clip.channels)).ToString("00.0", System.Globalization.CultureInfo.InvariantCulture)).Append(' ')
                      .Append(new string('#', Math.Max(0, (int)((db + 60) / 2)))).Append('\n');
                }
                Debug.Log(sb.ToString());
                return;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (name.StartsWith("door28@", StringComparison.Ordinal))
                Door28(float.Parse(name.Substring(7), inv));
            else if (name.StartsWith("salud@", StringComparison.Ordinal))
                Salud(float.Parse(name.Substring(6), inv));
            else if (name.StartsWith("fight@", StringComparison.Ordinal))
                Fight(float.Parse(name.Substring(6), inv), false);
            else if (name.StartsWith("fightback@", StringComparison.Ordinal))
                Fight(float.Parse(name.Substring(10), inv), true);
            else
                switch (name)
                {
                    case "title": Game("title"); break;
                    case "play": Game("play"); break;
                    case "map": Game("map"); break;
                    case "dispatch": Game("dispatch"); break;
                    case "pause": Game("pause"); break;
                    case "sim":
                    {
                        // 30 seconds of fixed-step play (traffic, police, pedestrians, the player) to catch runtime faults.
                        if (g.mode != "play") g.SetMode("play");
                        var step = typeof(County).GetMethod("Step", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        for (int i = 0; i < 1800; i++) step.Invoke(g, new object[] { 1 / 60f });
                        Game("play"); break;
                    }
                    case "street":
                    {
                        float py = g.world.Ground(at.x, at.y); var f = Mathx.Direction(-6);
                        Manual(new Vector3(at.x - f.x * 5.2f, py + 2.35f, at.y - f.y * 5.2f), new Vector3(at.x + f.x * 6, py + 1.3f, at.y + f.y * 6), 76, at); break;
                    }
                    case "aerial": Manual(new Vector3(120, 210, -330), new Vector3(120, 0, 10), 70, at); break;
                    case "pier": Manual(new Vector3(296, 9, 132), new Vector3(336, 8, 163), 76, new Vector2(305, 150)); break;
                    case "armory": Manual(new Vector3(214, 4, 14), new Vector3(195, 2.5f, 31), 76, new Vector2(205, 20)); break;
                    case "market":
                    {
                        var m = Sites.MARKETS[0];
                        Manual(new Vector3(m.x + 16, 3.2f, m.z - 12), new Vector3(m.x, 2.2f, m.z), 76, new Vector2(m.x + 14, m.z - 10)); break;
                    }
                    case "door28":
                        Manual(new Vector3(Sites.AX + 4, 2.6f, Sites.AZ - 9), new Vector3(Sites.AX, 2.4f, Sites.AZ), 70, Sites.BELL); break;
                    case "brick":
                        Manual(new Vector3(Sites.AX + 24, 5.5f, Sites.AZ - 22), new Vector3(Sites.AX, 11, Sites.AZ + 22), 72, Sites.BELL); break;
                    case "club":
                        Manual(new Vector3(-344.5f, 3.4f, -3.5f), new Vector3(-357, 3.2f, 20), 72, new Vector2(-350, 6)); break;
                    case "alley":
                        Manual(new Vector3(-349.2f, 1.75f, 13.2f), new Vector3(-350.6f, 1.3f, 26), 66, new Vector2(-349.5f, 20)); break;
                    default: throw new ArgumentException("unknown shot " + name);
                }
            const int W = 1280, H = 720;
            // Batch mode reports its own window size; the interface must be laid out for the capture's frame.
            g.display.Resize(W, H);
            g.renderer.Render(W, H);
            var rt = g.renderer.Final;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, name.Replace('@', '_') + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[Sundown] saved " + path);
        }
    }
}
