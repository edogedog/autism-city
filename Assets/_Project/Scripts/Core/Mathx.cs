using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>world.py's helpers. Game coordinates are metres, Y up, yaw in degrees clockwise from +Z (same as Unity).</summary>
    public static class Mathx
    {
        public const float TAU = Mathf.PI * 2f;

        public static float Clamp(float x, float low, float high) => Math.Max(low, Math.Min(high, x));
        public static double Clamp(double x, double low, double high) => Math.Max(low, Math.Min(high, x));
        public static float Approach(float a, float b, float amount) => a + Clamp(b - a, -amount, amount);
        /// <summary>Python's (target-current+180)%360-180 with a floored modulo.</summary>
        public static float AngleDiff(float target, float current) => PyMod(target - current + 180f, 360f) - 180f;
        public static float Heading(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        public static Vector2 Direction(float yaw) { float r = yaw * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(r), Mathf.Cos(r)); }
        public static float Dist(Vector2 a, Vector2 b) => Hypot(a.x - b.x, a.y - b.y);
        public static float Dist(float ax, float az, float bx, float bz) => Hypot(ax - bx, az - bz);
        public static float Hypot(float x, float y) => (float)Math.Sqrt((double)x * x + (double)y * y);
        public static float Coast(float z) => (float)(354 + 7 * Math.Sin(z * .019) + 3 * Math.Sin(z * .041));
        public static float PyMod(float a, float b) { float r = a % b; if (r != 0 && (r < 0) != (b < 0)) r += b; return r; }
        public static double PyMod(double a, double b) { double r = a % b; if (r != 0 && (r < 0) != (b < 0)) r += b; return r; }
        public static int PyMod(int a, int b) { int r = a % b; if (r != 0 && (r < 0) != (b < 0)) r += b; return r; }
        public static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);
        public static int Floor(float x) => (int)Math.Floor(x);
        public static int Floor(double x) => (int)Math.Floor(x);
        /// <summary>Python round(): banker's rounding to the nearest even integer.</summary>
        public static int PyRound(double x) => (int)Math.Round(x, MidpointRounding.ToEven);
        public static float Smoothstep(float a, float b, float x) { float t = Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3f - 2f * t); }
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public static string District(float x, float z)
        {
            if (x > 303) return "Coral Strand";
            if (x > 120) return "Miramar Beach";
            if (x > 80) return "Pelican Channel";
            if (x < -505 && z < 80) return "Salt Flats";
            if (z < -128) return "Port Meridian";
            if (x < -251 && z > 90) return "Palmetto Gardens";
            if (x < -245) return "Calle Sol";
            return "Crown Financial";
        }

        /// <summary>Parses 'rrggbb' (optionally '#'-prefixed) into a byte colour, like geometry.rgb.</summary>
        static readonly Dictionary<string, Color32> hexCache = new Dictionary<string, Color32>();
        public static Color32 Hex(string c)
        {
            if (hexCache.TryGetValue(c, out var v)) return v;
            string s = c.TrimStart('#');
            byte r = Convert.ToByte(s.Substring(0, 2), 16), g = Convert.ToByte(s.Substring(2, 2), 16), b = Convert.ToByte(s.Substring(4, 2), 16);
            byte a = s.Length >= 8 ? Convert.ToByte(s.Substring(6, 2), 16) : (byte)255;
            v = new Color32(r, g, b, a);
            hexCache[c] = v;
            return v;
        }

        public static Color HexColor(string c, float alpha = 1f) { var k = Hex(c); return new Color(k.r / 255f, k.g / 255f, k.b / 255f, alpha); }
        public static Color Rgb(int r, int g, int b, int a = 255) => new Color(r / 255f, g / 255f, b / 255f, a / 255f);

        /// <summary>Panda3D (y-up-left) H/P/R in degrees to a Unity rotation. Unity Euler(x=-P, y=-H, z=-R) applies the
        /// same roll, pitch, heading order Panda composes.</summary>
        public static Quaternion Hpr(float h, float p, float r) => Quaternion.Euler(-p, -h, -r);
        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    }
}
