using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.Pil
{
    /// <summary>Minimal TrueType reader (cmap 4, glyf, hmtx, kern) for the bundled DejaVu faces.</summary>
    public sealed class TrueTypeFace
    {
        readonly byte[] d;
        readonly int glyf, loca, hmtx, cmap4, kern;
        readonly bool longLoca;
        public readonly int unitsPerEm, numGlyphs, numHMetrics, ascender, descender;
        readonly Dictionary<int, int> glyphCache = new Dictionary<int, int>();
        readonly Dictionary<long, int> kernPairs = new Dictionary<long, int>();

        public TrueTypeFace(byte[] bytes)
        {
            d = bytes;
            int numTables = U16(4);
            int head = 0, maxp = 0, hhea = 0, cmap = 0;
            for (int i = 0; i < numTables; i++)
            {
                int rec = 12 + 16 * i;
                string tag = "" + (char)d[rec] + (char)d[rec + 1] + (char)d[rec + 2] + (char)d[rec + 3];
                int off = (int)U32(rec + 8);
                switch (tag)
                {
                    case "head": head = off; break;
                    case "maxp": maxp = off; break;
                    case "hhea": hhea = off; break;
                    case "hmtx": hmtx = off; break;
                    case "cmap": cmap = off; break;
                    case "loca": loca = off; break;
                    case "glyf": glyf = off; break;
                    case "kern": kern = off; break;
                }
            }
            unitsPerEm = U16(head + 18);
            longLoca = S16(head + 50) != 0;
            numGlyphs = U16(maxp + 4);
            ascender = S16(hhea + 4);
            descender = S16(hhea + 6);
            numHMetrics = U16(hhea + 34);
            int nSub = U16(cmap + 2);
            for (int i = 0; i < nSub; i++)
            {
                int platform = U16(cmap + 4 + 8 * i), encoding = U16(cmap + 6 + 8 * i);
                int off = cmap + (int)U32(cmap + 8 + 8 * i);
                if (U16(off) == 4 && ((platform == 3 && encoding == 1) || platform == 0)) { cmap4 = off; if (platform == 3) break; }
            }
            if (kern != 0 && U16(kern) == 0)
            {
                int n = U16(kern + 2), p = kern + 4;
                for (int t = 0; t < n; t++)
                {
                    int length = U16(p + 2), coverage = U16(p + 4);
                    if ((coverage >> 8) == 0 && (coverage & 1) != 0)
                    {
                        int pairs = U16(p + 6);
                        for (int k = 0; k < pairs; k++)
                        {
                            int q = p + 14 + 6 * k;
                            kernPairs[((long)U16(q) << 16) | (uint)U16(q + 2)] = S16(q + 4);
                        }
                    }
                    p += length;
                }
            }
        }

        int U16(int o) => (d[o] << 8) | d[o + 1];
        int S16(int o) => (short)((d[o] << 8) | d[o + 1]);
        uint U32(int o) => ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3];

        public int GlyphIndex(int code)
        {
            if (glyphCache.TryGetValue(code, out int g)) return g;
            g = 0;
            if (cmap4 != 0 && code < 0x10000)
            {
                int segX2 = U16(cmap4 + 6), ends = cmap4 + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
                for (int s = 0; s < segX2 / 2; s++)
                {
                    if (U16(ends + 2 * s) < code) continue;
                    int start = U16(starts + 2 * s);
                    if (start > code) break;
                    int delta = S16(deltas + 2 * s), range = U16(ranges + 2 * s);
                    if (range == 0) g = (code + delta) & 0xffff;
                    else
                    {
                        int at = ranges + 2 * s + range + 2 * (code - start);
                        int raw = U16(at);
                        g = raw == 0 ? 0 : (raw + delta) & 0xffff;
                    }
                    break;
                }
            }
            glyphCache[code] = g;
            return g;
        }

        public int Advance(int glyph) => U16(hmtx + 4 * Math.Min(glyph, numHMetrics - 1));
        public int Kerning(int left, int right) => kernPairs.TryGetValue(((long)left << 16) | (uint)right, out int v) ? v : 0;

        int GlyphOffset(int g, out int length)
        {
            int a, b;
            if (longLoca) { a = (int)U32(loca + 4 * g); b = (int)U32(loca + 4 * g + 4); }
            else { a = U16(loca + 2 * g) * 2; b = U16(loca + 2 * g + 2) * 2; }
            length = b - a;
            return glyf + a;
        }

        public struct Pt { public float x, y; public bool on; public Pt(float x, float y, bool on) { this.x = x; this.y = y; this.on = on; } }

        /// <summary>Contours in font units (y up), composite glyphs flattened.</summary>
        public void Outline(int g, List<List<Pt>> contours, int depth = 0)
        {
            if (depth > 6 || g >= numGlyphs) return;
            int o = GlyphOffset(g, out int length);
            if (length <= 0) return;
            int n = S16(o);
            if (n >= 0)
            {
                var endPts = new int[n];
                for (int i = 0; i < n; i++) endPts[i] = U16(o + 10 + 2 * i);
                int count = n > 0 ? endPts[n - 1] + 1 : 0;
                int p = o + 10 + 2 * n;
                p += 2 + U16(p);
                var flags = new byte[count];
                for (int i = 0; i < count;)
                {
                    byte f = d[p++]; flags[i++] = f;
                    if ((f & 8) != 0) { int rep = d[p++]; while (rep-- > 0 && i < count) flags[i++] = f; }
                }
                var xs = new int[count]; var ys = new int[count];
                int v = 0;
                for (int i = 0; i < count; i++)
                {
                    byte f = flags[i];
                    if ((f & 2) != 0) { int dx = d[p++]; v += (f & 16) != 0 ? dx : -dx; }
                    else if ((f & 16) == 0) { v += S16(p); p += 2; }
                    xs[i] = v;
                }
                v = 0;
                for (int i = 0; i < count; i++)
                {
                    byte f = flags[i];
                    if ((f & 4) != 0) { int dy = d[p++]; v += (f & 32) != 0 ? dy : -dy; }
                    else if ((f & 32) == 0) { v += S16(p); p += 2; }
                    ys[i] = v;
                }
                int s = 0;
                for (int c = 0; c < n; c++)
                {
                    var list = new List<Pt>();
                    for (int i = s; i <= endPts[c]; i++) list.Add(new Pt(xs[i], ys[i], (flags[i] & 1) != 0));
                    s = endPts[c] + 1;
                    if (list.Count > 0) contours.Add(list);
                }
            }
            else
            {
                int p = o + 10;
                while (true)
                {
                    int flags = U16(p), glyph = U16(p + 2); p += 4;
                    float dx, dy;
                    if ((flags & 1) != 0) { dx = S16(p); dy = S16(p + 2); p += 4; }
                    else { dx = (sbyte)d[p]; dy = (sbyte)d[p + 1]; p += 2; }
                    float a = 1, b = 0, c2 = 0, e = 1;
                    if ((flags & 8) != 0) { a = e = F2Dot14(p); p += 2; }
                    else if ((flags & 0x40) != 0) { a = F2Dot14(p); e = F2Dot14(p + 2); p += 4; }
                    else if ((flags & 0x80) != 0) { a = F2Dot14(p); b = F2Dot14(p + 2); c2 = F2Dot14(p + 4); e = F2Dot14(p + 6); p += 8; }
                    var sub = new List<List<Pt>>();
                    Outline(glyph, sub, depth + 1);
                    if ((flags & 2) == 0) { dx = 0; dy = 0; }
                    foreach (var contour in sub)
                    {
                        for (int i = 0; i < contour.Count; i++)
                        {
                            var q = contour[i];
                            contour[i] = new Pt(a * q.x + c2 * q.y + dx, b * q.x + e * q.y + dy, q.on);
                        }
                        contours.Add(contour);
                    }
                    if ((flags & 0x20) == 0) break;
                }
            }
        }

        float F2Dot14(int o) => S16(o) / 16384f;
    }

    public sealed class GlyphBitmap
    {
        public int left, top, w, h, advance;  // top = rows above the baseline (FreeType bitmap_top)
        public byte[] alpha;
    }

    /// <summary>A face at a pixel size (ImageFont.truetype(name, size)): hinted-style integer advances and
    /// FreeType's rounded ascender/descender, glyphs rasterized with exact area coverage.</summary>
    public sealed class PilFont
    {
        public readonly TrueTypeFace face;
        public readonly int size;
        readonly float scale;
        public readonly int ascender, descender;
        readonly Dictionary<int, GlyphBitmap> glyphs = new Dictionary<int, GlyphBitmap>();

        public PilFont(TrueTypeFace face, int size)
        {
            this.face = face; this.size = size;
            scale = size / (float)face.unitsPerEm;
            ascender = Mathf.CeilToInt(face.ascender * scale - 1e-4f);
            descender = Mathf.FloorToInt(face.descender * scale + 1e-4f);
        }

        public int AdvancePx(int glyph) => Mathf.RoundToInt(face.Advance(glyph) * scale);
        public int KernPx(int left, int right) { int k = face.Kerning(left, right); return k == 0 ? 0 : Mathf.RoundToInt(k * scale); }

        /// <summary>ImageDraw.textlength: the pen advance in pixels.</summary>
        public float TextLength(string text)
        {
            int pen = 0, prev = -1;
            foreach (char ch in text)
            {
                int g = face.GlyphIndex(ch);
                if (prev >= 0) pen += KernPx(prev, g);
                pen += AdvancePx(g);
                prev = g;
            }
            return pen;
        }

        static readonly List<List<TrueTypeFace.Pt>> scratch = new List<List<TrueTypeFace.Pt>>();

        public GlyphBitmap Glyph(int g)
        {
            if (glyphs.TryGetValue(g, out var bmp)) return bmp;
            bmp = new GlyphBitmap { advance = AdvancePx(g) };
            scratch.Clear();
            face.Outline(g, scratch);
            if (scratch.Count == 0) { bmp.alpha = new byte[0]; glyphs[g] = bmp; return bmp; }
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var c in scratch) foreach (var p in c)
            {
                minX = Math.Min(minX, p.x * scale); maxX = Math.Max(maxX, p.x * scale);
                minY = Math.Min(minY, p.y * scale); maxY = Math.Max(maxY, p.y * scale);
            }
            int left = Mathf.FloorToInt(minX), right = Mathf.CeilToInt(maxX), top = Mathf.CeilToInt(maxY), bottom = Mathf.FloorToInt(minY);
            int w = right - left + 2, h = top - bottom + 1;
            var acc = new float[w * h + 4];
            var raster = new Raster(acc, w, h);
            foreach (var c in scratch)
            {
                int n = c.Count;
                // Walk the quadratic outline: implied on-curve points sit between consecutive off-curve points.
                int startIdx = -1;
                for (int i = 0; i < n; i++) if (c[i].on) { startIdx = i; break; }
                Vector2 Map(float x, float y) => new Vector2(x * scale - left, top - y * scale);
                Vector2 first;
                if (startIdx < 0) { first = Map((c[0].x + c[1 % n].x) / 2, (c[0].y + c[1 % n].y) / 2); startIdx = 0; }
                else first = Map(c[startIdx].x, c[startIdx].y);
                Vector2 cur = first;
                Vector2? ctrl = null;
                for (int k = 1; k <= n; k++)
                {
                    var p = c[(startIdx + k) % n];
                    var q = Map(p.x, p.y);
                    if (p.on)
                    {
                        if (ctrl.HasValue) { raster.Quad(cur, ctrl.Value, q); ctrl = null; }
                        else raster.Line(cur, q);
                        cur = q;
                    }
                    else
                    {
                        if (ctrl.HasValue)
                        {
                            var mid = (ctrl.Value + q) * .5f;
                            raster.Quad(cur, ctrl.Value, mid);
                            cur = mid;
                        }
                        ctrl = q;
                    }
                }
                if (ctrl.HasValue) raster.Quad(cur, ctrl.Value, first);
                else if (cur != first) raster.Line(cur, first);
            }
            var alpha = new byte[w * h];
            float sum = 0;
            for (int i = 0; i < w * h; i++)
            {
                sum += acc[i];
                float a = Math.Min(1f, Math.Abs(sum));
                alpha[i] = (byte)(a * 255f + .5f);
            }
            bmp.left = left; bmp.top = top; bmp.w = w; bmp.h = h; bmp.alpha = alpha;
            glyphs[g] = bmp;
            return bmp;
        }

        /// <summary>Signed-area accumulation rasterizer (font-rs style).</summary>
        struct Raster
        {
            readonly float[] acc; readonly int w, h;
            public Raster(float[] acc, int w, int h) { this.acc = acc; this.w = w; this.h = h; }

            public void Quad(Vector2 a, Vector2 b, Vector2 c)
            {
                float devx = a.x - 2 * b.x + c.x, devy = a.y - 2 * b.y + c.y;
                float devsq = devx * devx + devy * devy;
                if (devsq < .333f) { Line(a, c); return; }
                int n = 1 + (int)Math.Floor(Math.Sqrt(Math.Sqrt(devsq * 9f)));
                Vector2 p = a;
                for (int i = 1; i <= n; i++)
                {
                    float t = i / (float)n, u = 1 - t;
                    var q = u * u * a + 2 * u * t * b + t * t * c;
                    Line(p, q); p = q;
                }
            }

            public void Line(Vector2 p0, Vector2 p1)
            {
                if (p0.y == p1.y) return;
                float dir;
                if (p0.y < p1.y) dir = 1; else { dir = -1; (p0, p1) = (p1, p0); }
                float dxdy = (p1.x - p0.x) / (p1.y - p0.y);
                float x = p0.x;
                int y0 = (int)Math.Floor(p0.y);
                if (p0.y < 0) { x -= p0.y * dxdy; }
                int yEnd = Math.Min(h, (int)Math.Ceiling(p1.y));
                for (int y = Math.Max(0, y0); y < yEnd; y++)
                {
                    int linestart = y * w;
                    float dy = Math.Min(y + 1f, p1.y) - Math.Max(y, p0.y);
                    float xnext = x + dxdy * dy;
                    float d = dy * dir;
                    float x0 = x, x1 = xnext;
                    if (x0 > x1) (x0, x1) = (x1, x0);
                    x0 = Mathf.Clamp(x0, 0, w - 1.001f); x1 = Mathf.Clamp(x1, 0, w - 1.001f);
                    float x0floor = (float)Math.Floor(x0);
                    int x0i = (int)x0floor;
                    float x1ceil = (float)Math.Ceiling(x1);
                    int x1i = (int)x1ceil;
                    if (x1i <= x0i + 1)
                    {
                        float xmf = .5f * (x0 + x1) - x0floor;
                        acc[linestart + x0i] += d - d * xmf;
                        acc[linestart + x0i + 1] += d * xmf;
                    }
                    else
                    {
                        float s = 1f / (x1 - x0);
                        float x0f = x0 - x0floor;
                        float a0 = .5f * s * (1 - x0f) * (1 - x0f);
                        float x1f = x1 - x1ceil + 1;
                        float am = .5f * s * x1f * x1f;
                        acc[linestart + x0i] += d * a0;
                        if (x1i == x0i + 2) acc[linestart + x0i + 1] += d * (1 - a0 - am);
                        else
                        {
                            float a1 = s * (1.5f - x0f);
                            acc[linestart + x0i + 1] += d * (a1 - a0);
                            for (int xi = x0i + 2; xi < x1i - 1; xi++) acc[linestart + xi] += d * s;
                            float a2 = a1 + (x1i - x0i - 3) * s;
                            acc[linestart + x1i - 1] += d * (1 - a2 - am);
                        }
                        acc[linestart + x1i] += d * am;
                    }
                    x = xnext;
                }
            }
        }
    }

    /// <summary>geometry.font(size, mono, bold): the bundled DejaVu faces, loaded once from Resources/Type.</summary>
    public static class Fonts
    {
        static readonly Dictionary<string, TrueTypeFace> faces = new Dictionary<string, TrueTypeFace>();
        static readonly Dictionary<(int, bool, bool), PilFont> cache = new Dictionary<(int, bool, bool), PilFont>();

        public static PilFont Get(int size, bool mono = false, bool bold = false)
        {
            if (cache.TryGetValue((size, mono, bold), out var f)) return f;
            string family = (mono ? "DejaVuSansMono" : "DejaVuSans") + (bold ? "-Bold" : "");
            if (!faces.TryGetValue(family, out var face))
            {
                var asset = Resources.Load<TextAsset>("Type/" + family);
                face = new TrueTypeFace(asset.bytes);
                faces[family] = face;
            }
            f = new PilFont(face, Math.Max(1, size));
            cache[(size, mono, bold)] = f;
            return f;
        }
    }
}
