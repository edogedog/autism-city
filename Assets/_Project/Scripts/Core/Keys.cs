using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace SundownCounty
{
    /// <summary>Ursina's held_keys and key event names on top of the Input System.</summary>
    public static class Keys
    {
        static readonly Dictionary<string, Key> map = new Dictionary<string, Key>
        {
            ["a"] = Key.A, ["b"] = Key.B, ["c"] = Key.C, ["d"] = Key.D, ["e"] = Key.E, ["f"] = Key.F, ["h"] = Key.H, ["l"] = Key.L,
            ["m"] = Key.M, ["s"] = Key.S, ["v"] = Key.V, ["w"] = Key.W, ["space"] = Key.Space, ["tab"] = Key.Tab, ["enter"] = Key.Enter,
            ["escape"] = Key.Escape, ["f1"] = Key.F1, ["f11"] = Key.F11, ["shift"] = Key.LeftShift, ["left shift"] = Key.LeftShift,
            ["right shift"] = Key.RightShift, ["alt"] = Key.LeftAlt, ["left alt"] = Key.LeftAlt, ["right alt"] = Key.RightAlt,
            ["up arrow"] = Key.UpArrow, ["down arrow"] = Key.DownArrow, ["left arrow"] = Key.LeftArrow, ["right arrow"] = Key.RightArrow,
            ["1"] = Key.Digit1, ["2"] = Key.Digit2, ["3"] = Key.Digit3, ["4"] = Key.Digit4, ["5"] = Key.Digit5,
            ["6"] = Key.Digit6, ["7"] = Key.Digit7, ["8"] = Key.Digit8, ["9"] = Key.Digit9, ["0"] = Key.Digit0,
        };
        static readonly string[] Events =
        {
            "a", "b", "c", "d", "e", "f", "h", "l", "m", "s", "v", "w", "space", "tab", "enter", "escape", "f1", "f11",
            "up arrow", "down arrow", "left arrow", "right arrow", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0",
        };

        static ButtonControl Mouse(string name)
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return null;
            return name == "left mouse" ? m.leftButton : name == "right mouse" ? m.rightButton : null;
        }

        public static bool Enabled = true;

        /// <summary>held_keys[name] as 0 or 1.</summary>
        public static float Held(string name)
        {
            if (!Enabled) return 0;
            var b = Mouse(name);
            if (b != null) return b.isPressed ? 1 : 0;
            var k = Keyboard.current;
            if (k == null || !map.TryGetValue(name, out var key)) return 0;
            bool down = k[key].isPressed;
            if (name == "shift") down |= k.rightShiftKey.isPressed;
            if (name == "alt") down |= k.rightAltKey.isPressed;
            if (name == "enter") down |= k.numpadEnterKey.isPressed;
            return down ? 1 : 0;
        }

        public static bool AnyHeld(params string[] names) { foreach (var n in names) if (Held(n) != 0) return true; return false; }

        /// <summary>This frame's events in Ursina's names: "e", "tab up", "left mouse down", "scroll up"...</summary>
        public static List<string> Poll()
        {
            var events = new List<string>();
            if (!Enabled) return events;
            var k = Keyboard.current;
            if (k != null)
                foreach (var name in Events)
                {
                    var c = k[map[name]];
                    bool pressed = c.wasPressedThisFrame, released = c.wasReleasedThisFrame;
                    if (name == "enter") { pressed |= k.numpadEnterKey.wasPressedThisFrame; released |= k.numpadEnterKey.wasReleasedThisFrame; }
                    if (pressed) events.Add(name);
                    if (released) events.Add(name + " up");
                }
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m != null)
            {
                if (m.leftButton.wasPressedThisFrame) events.Add("left mouse down");
                if (m.leftButton.wasReleasedThisFrame) events.Add("left mouse up");
                if (m.rightButton.wasPressedThisFrame) events.Add("right mouse down");
                if (m.rightButton.wasReleasedThisFrame) events.Add("right mouse up");
                float wheel = m.scroll.ReadValue().y;
                if (wheel > 0.01f) events.Add("scroll up");
                else if (wheel < -0.01f) events.Add("scroll down");
            }
            return events;
        }

        /// <summary>The pointer in window pixels with y down, like Panda's get_pointer.</summary>
        public static Vector2 Pointer()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return Vector2.zero;
            var p = m.position.ReadValue();
            return new Vector2(p.x, Screen.height - p.y);
        }
    }
}
