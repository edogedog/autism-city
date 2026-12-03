using System.IO;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>display_mode.py: borderless fullscreen, pointer capture and a consistently scaled game interface.</summary>
    public sealed class Display
    {
        readonly County game; readonly string preferences;
        public bool fullscreen, wanted, focused = true;
        bool? captured, pending; float wait, quiet;
        Vector2Int restore; Vector2Int target;
        public int width, height; public float sx = 1, sy = 1;

        public Display(County g)
        {
            game = g; preferences = Path.Combine(g.cache, "display.json");
            try { wanted = File.Exists(preferences) && File.ReadAllText(preferences).Replace(" ", "").Contains("\"fullscreen\":true"); }
            catch (IOException) { }
            fullscreen = Screen.fullScreenMode == FullScreenMode.FullScreenWindow || Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen;
            Resize(Screen.width, Screen.height);
        }

        public void Resize(int w, int h)
        {
            if (Mathf.Min(w, h) < 2 || (w == width && h == height)) return;
            width = w; height = h;
            float ratio = (w / (float)h) / (16f / 9f); sx = Mathf.Min(1, 1 / ratio); sy = Mathf.Min(1, ratio);
            game.renderer.hudScale = new Vector2(sx, sy);
            if (game.hud != null) game.hud.acc = 1;
            game.pointer.Reset(); quiet = .10f;
            Project();
        }

        /// <summary>Ursina stores a horizontal FOV; the reference 16:9 view keeps its vertical composition on resize.</summary>
        public void Project() => game.renderer.SetFov(game.fov);

        public Vector2 HudPoint(float x, float y) => new Vector2(((x / width - .5f) / sx + .5f) * HUD.W, ((y / height - .5f) / sy + .5f) * HUD.H);

        public void Toggle() { wanted = !wanted; }

        public void Capture()
        {
            bool capture = focused && (game.mode == "play" || game.mode == "wheel" || game.mode == "cinematic");
            if (capture == captured) return;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
            captured = capture; game.pointer.Reset();
        }

        public bool Poll(float dt)
        {
            quiet = Mathf.Max(0, quiet - dt);
            bool foreground = Application.isFocused;
            if (foreground != focused)
            {
                focused = foreground; var g = game; g.pointer.Reset(); quiet = .13f;
                g.aimDown = g.attackDown = g.aiming = false;
                if (!foreground && g.mode == "wheel") g.SetMode("play");
                Capture();
            }
            int w = Screen.width, h = Screen.height;
            if (Mathf.Min(w, h) < 2) return false;
            Resize(w, h);
            if (pending != null)
            {
                wait += dt;
                bool now = Screen.fullScreenMode != FullScreenMode.Windowed;
                if (now == pending.Value && Mathf.Max(Mathf.Abs(w - target.x), Mathf.Abs(h - target.y)) <= 2 && wait >= .08f)
                {
                    fullscreen = pending.Value; pending = null;
                    try { File.WriteAllText(preferences, fullscreen ? "{\"fullscreen\": true}" : "{\"fullscreen\": false}"); } catch (IOException) { }
                }
                else if (wait > 1.8f)
                {
                    wanted = fullscreen = now; pending = null;
                    game.Notice("Display mode unavailable", 2);
                }
            }
            if (focused && pending == null && wanted != fullscreen)
            {
                if (wanted)
                {
                    restore = new Vector2Int(w, h);
                    var info = Screen.mainWindowDisplayInfo;
                    target = new Vector2Int(info.width > 0 ? info.width : Display_.systemWidth, info.height > 0 ? info.height : Display_.systemHeight);
                    Screen.SetResolution(target.x, target.y, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    target = restore.x > 0 ? restore : new Vector2Int(1280, 720);
                    Screen.SetResolution(target.x, target.y, FullScreenMode.Windowed);
                }
                pending = wanted; wait = 0; quiet = .18f;
                game.pointer.Reset();
            }
            return focused;
        }

        static class Display_
        {
            public static int systemWidth => UnityEngine.Display.main.systemWidth;
            public static int systemHeight => UnityEngine.Display.main.systemHeight;
        }

        public Vector2 Motion()
        {
            if (!focused || pending != null || quiet > 0) return Vector2.zero;
            return game.pointer.Delta();
        }
    }
}
