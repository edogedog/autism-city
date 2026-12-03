using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.Pil
{
    /// <summary>ImageDraw subset with Pillow's write rules: shapes replace pixels (no anti-aliasing) unless the draw
    /// was opened in blend mode (Draw(rgbImage, 'RGBA')); text and bitmaps blend every band through their mask.</summary>
    public sealed class PilDraw
    {
        public readonly PilImage im;
        readonly bool blend;

        public PilDraw(PilImage im, bool blend = false) { this.im = im; this.blend = blend; }

        // ---- pixel writes ----
        void Put(int x, int y, Ink c)
        {
            if ((uint)x >= (uint)im.w || (uint)y >= (uint)im.h) return;
            int i = (y * im.w + x) * 4;
            var p = im.px;
            if (blend)
            {
                int a = c.a;
                p[i] = (byte)((p[i] * (255 - a) + c.r * a + 127) / 255);
                p[i + 1] = (byte)((p[i + 1] * (255 - a) + c.g * a + 127) / 255);
                p[i + 2] = (byte)((p[i + 2] * (255 - a) + c.b * a + 127) / 255);
                return;
            }
            if (im.mode == "L") { p[i] = p[i + 1] = p[i + 2] = c.r; p[i + 3] = 255; return; }
            p[i] = c.r; p[i + 1] = c.g; p[i + 2] = c.b; p[i + 3] = im.HasAlpha ? c.a : (byte)255;
        }

        void HLine(int x0, int y, int x1, Ink c)
        {
            if (y < 0 || y >= im.h) return;
            if (x0 > x1) (x0, x1) = (x1, x0);
            x0 = Math.Max(0, x0); x1 = Math.Min(im.w - 1, x1);
            for (int x = x0; x <= x1; x++) Put(x, y, c);
        }

        static int ROUND_UP(double f) => (int)(f >= 0.0 ? Math.Floor(f + 0.5) : -Math.Floor(Math.Abs(f) + 0.5));
        static int ROUND_DOWN(double f) => (int)(f >= 0.0 ? Math.Ceiling(f - 0.5) : -Math.Ceiling(Math.Abs(f) - 0.5));

        void BresenhamLine(int x0, int y0, int x1, int y1, Ink c)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1, dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                Put(x0, y0, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        // ---- rectangles ----
        public void Rectangle(float fx0, float fy0, float fx1, float fy1, Ink? fill = null, Ink? outline = null, int width = 1)
        {
            if (fill.HasValue) RectFill((int)fx0, (int)fy0, (int)fx1, (int)fy1, fill.Value);
            if (outline.HasValue && !(fill.HasValue && fill.Value.Same(outline.Value)) && width != 0)
            {
                int x0 = (int)fx0, y0 = (int)fy0, x1 = (int)fx1, y1 = (int)fy1;
                if (y0 > y1) (y0, y1) = (y1, y0);
                if (x0 > x1) (x0, x1) = (x1, x0);
                for (int i = 0; i < width; i++)
                {
                    HLine(x0, y0 + i, x1, outline.Value);
                    HLine(x0, y1 - i, x1, outline.Value);
                    for (int y = y0 + width; y <= y1 - width; y++) { Put(x1 - i, y, outline.Value); Put(x0 + i, y, outline.Value); }
                }
            }
        }

        void RectFill(int x0, int y0, int x1, int y1, Ink c)
        {
            if (y0 > y1) (y0, y1) = (y1, y0);
            if (x0 > x1) (x0, x1) = (x1, x0);
            for (int y = Math.Max(0, y0); y <= Math.Min(im.h - 1, y1); y++) HLine(x0, y, x1, c);
        }

        public void RoundedRectangle(float x0, float y0, float x1, float y1, float radius, Ink? fill = null, Ink? outline = null, int width = 1)
        {
            float d = radius * 2;
            bool fullX = d >= x1 - x0 - 1;
            if (fullX) d = x1 - x0;
            bool fullY = d >= y1 - y0 - 1;
            if (fullY) d = y1 - y0;
            if (fullX && fullY) { Ellipse(x0, y0, x1, y1, fill, outline, width); return; }
            if (d == 0) { Rectangle(x0, y0, x1, y1, fill, outline, width); return; }
            float r = (float)Math.Floor(d / 2);
            var parts = new List<(float, float, float, float, float, float)>();
            if (fullX) { parts.Add((x0, y0, x0 + d, y0 + d, 180, 360)); parts.Add((x0, y1 - d, x0 + d, y1, 0, 180)); }
            else if (fullY) { parts.Add((x0, y0, x0 + d, y0 + d, 90, 270)); parts.Add((x1 - d, y0, x1, y0 + d, 270, 90)); }
            else
            {
                parts.Add((x0, y0, x0 + d, y0 + d, 180, 270)); parts.Add((x1 - d, y0, x1, y0 + d, 270, 360));
                parts.Add((x1 - d, y1 - d, x1, y1, 0, 90)); parts.Add((x0, y1 - d, x0 + d, y1, 90, 180));
            }
            if (fill.HasValue)
            {
                foreach (var p in parts) Pieslice(p.Item1, p.Item2, p.Item3, p.Item4, p.Item5, p.Item6, fill, null);
                if (fullX) Rectangle(x0, y0 + r + 1, x1, y1 - r - 1, fill);
                else Rectangle(x0 + r + 1, y0, x1 - r - 1, y1, fill);
                if (!fullX && !fullY)
                {
                    Rectangle(x0, y0 + r + 1, x0 + r, y1 - r - 1, fill);
                    Rectangle(x1 - r, y0 + r + 1, x1, y1 - r - 1, fill);
                }
            }
            if (outline.HasValue && !(fill.HasValue && fill.Value.Same(outline.Value)) && width != 0)
            {
                foreach (var p in parts) Arc(p.Item1, p.Item2, p.Item3, p.Item4, p.Item5, p.Item6, outline.Value, width);
                if (!fullX)
                {
                    Rectangle(x0 + r + 1, y0, x1 - r - 1, y0 + width - 1, outline);
                    Rectangle(x0 + r + 1, y1 - width + 1, x1 - r - 1, y1, outline);
                }
                if (!fullY)
                {
                    Rectangle(x0, y0 + r + 1, x0 + width - 1, y1 - r - 1, outline);
                    Rectangle(x1 - width + 1, y0 + r + 1, x1, y1 - r - 1, outline);
                }
            }
        }

        // ---- ellipses, arcs and slices: pixel (i, j) is tested at its integer coordinate like Pillow's ellipse ----
        static bool InEllipse(double i, double j, double cx, double cy, double rx, double ry)
        {
            if (rx <= 0 || ry <= 0) return false;
            double u = (i - cx) / rx, v = (j - cy) / ry;
            return u * u + v * v <= 1.0;
        }

        static bool AngleIn(double i, double j, double cx, double cy, double start, double end)
        {
            if (end - start >= 360) return true;
            start = Mathx.PyMod(start, 360.0); end = Mathx.PyMod(end, 360.0);
            if (end < start) end += 360;
            double a = Math.Atan2(j - cy, i - cx) * 180 / Math.PI;
            a = Mathx.PyMod(a, 360.0);
            if (a < start) a += 360;
            return a <= end;
        }

        void EllipseShape(float x0, float y0, float x1, float y1, Ink c, int width, bool filled, double start = 0, double end = 360, bool slice = false)
        {
            if (x1 < x0) (x0, x1) = (x1, x0);
            if (y1 < y0) (y0, y1) = (y1, y0);
            double cx = (x0 + x1) / 2.0, cy = (y0 + y1) / 2.0, rx = (x1 - x0) / 2.0 + .5, ry = (y1 - y0) / 2.0 + .5;
            double irx = rx - width, iry = ry - width;
            int ix0 = Math.Max(0, (int)Math.Floor(x0)), ix1 = Math.Min(im.w - 1, (int)Math.Ceiling(x1));
            int iy0 = Math.Max(0, (int)Math.Floor(y0)), iy1 = Math.Min(im.h - 1, (int)Math.Ceiling(y1));
            bool full = end - start >= 360;
            for (int j = iy0; j <= iy1; j++)
                for (int i = ix0; i <= ix1; i++)
                {
                    if (!InEllipse(i, j, cx, cy, rx, ry)) continue;
                    if (!filled && InEllipse(i, j, cx, cy, irx, iry)) continue;
                    if (!full && !AngleIn(i, j, cx, cy, start, end)) continue;
                    Put(i, j, c);
                }
            if (slice && !filled && !full)
            {
                // Pie outline: the two radii.
                foreach (double ang in new[] { start, end })
                {
                    double t = ang * Math.PI / 180;
                    BresenhamLine((int)Math.Round(cx), (int)Math.Round(cy), (int)Math.Round(cx + Math.Cos(t) * (rx - .5)), (int)Math.Round(cy + Math.Sin(t) * (ry - .5)), c);
                }
            }
        }

        public void Ellipse(float x0, float y0, float x1, float y1, Ink? fill = null, Ink? outline = null, int width = 1)
        {
            if (fill.HasValue) EllipseShape(x0, y0, x1, y1, fill.Value, 0, true);
            if (outline.HasValue && !(fill.HasValue && fill.Value.Same(outline.Value)) && width != 0) EllipseShape(x0, y0, x1, y1, outline.Value, width, false);
        }

        public void Arc(float x0, float y0, float x1, float y1, float start, float end, Ink fill, int width = 1)
        {
            EllipseShape(x0, y0, x1, y1, fill, width, false, start, end);
        }

        public void Pieslice(float x0, float y0, float x1, float y1, float start, float end, Ink? fill = null, Ink? outline = null, int width = 1)
        {
            if (fill.HasValue) EllipseShape(x0, y0, x1, y1, fill.Value, 0, true, start, end);
            if (outline.HasValue && !(fill.HasValue && fill.Value.Same(outline.Value)) && width != 0)
                EllipseShape(x0, y0, x1, y1, outline.Value, width, false, start, end, true);
        }

        // ---- polygons and lines ----
        public void Polygon(IList<Vector2> pts, Ink? fill = null, Ink? outline = null, int width = 1)
        {
            if (fill.HasValue) PolygonFill(pts, fill.Value);
            if (outline.HasValue && !(fill.HasValue && fill.Value.Same(outline.Value)) && width != 0)
            {
                for (int k = 0; k < pts.Count; k++)
                {
                    var a = pts[k]; var b = pts[(k + 1) % pts.Count];
                    Segment(a.x, a.y, b.x, b.y, outline.Value, width);
                }
            }
        }

        public void Polygon(Ink? fill, params (float x, float y)[] pts)
        {
            var list = new List<Vector2>(pts.Length);
            foreach (var p in pts) list.Add(new Vector2(p.x, p.y));
            Polygon(list, fill);
        }

        void PolygonFill(IList<Vector2> pts, Ink c)
        {
            int n = pts.Count;
            if (n == 0) return;
            var xs = new double[n]; var ys = new double[n];
            double ymin = double.MaxValue, ymax = double.MinValue;
            for (int k = 0; k < n; k++)
            {
                xs[k] = ROUND_UP(pts[k].x); ys[k] = ROUND_UP(pts[k].y);
                ymin = Math.Min(ymin, ys[k]); ymax = Math.Max(ymax, ys[k]);
            }
            var hits = new List<double>();
            for (int y = Math.Max(0, (int)ymin); y <= Math.Min(im.h - 1, (int)ymax); y++)
            {
                hits.Clear();
                for (int k = 0; k < n; k++)
                {
                    int m = (k + 1) % n;
                    double ya = ys[k], yb = ys[m];
                    if (ya == yb) continue;
                    double lo = Math.Min(ya, yb), hi = Math.Max(ya, yb);
                    if (y < lo || y >= hi) { if (!(y == hi && hi == ymax)) continue; }
                    double t = (y - ya) / (yb - ya);
                    hits.Add(xs[k] + t * (xs[m] - xs[k]));
                }
                hits.Sort();
                for (int k = 0; k + 1 < hits.Count; k += 2) HLine((int)Math.Ceiling(hits[k] - .5), y, (int)Math.Floor(hits[k + 1] + .5), c);
            }
            // Pillow also paints the boundary itself.
            for (int k = 0; k < n; k++)
            {
                int m = (k + 1) % n;
                BresenhamLine((int)xs[k], (int)ys[k], (int)xs[m], (int)ys[m], c);
            }
        }

        void Segment(float fx0, float fy0, float fx1, float fy1, Ink c, int width)
        {
            int x0 = (int)fx0, y0 = (int)fy0, x1 = (int)fx1, y1 = (int)fy1;
            if (width <= 1) { BresenhamLine(x0, y0, x1, y1, c); return; }
            int dx = x1 - x0, dy = y1 - y0;
            if (dx == 0 && dy == 0) { Put(x0, y0, c); return; }
            double big = Math.Sqrt((double)dx * dx + (double)dy * dy), small = (width - 1) / 2.0;
            double ratioMax = ROUND_UP(small) / big, ratioMin = ROUND_DOWN(small) / big;
            int dxmin = ROUND_DOWN(ratioMin * dy), dxmax = ROUND_DOWN(ratioMax * dy);
            int dymin = ROUND_DOWN(ratioMin * dx), dymax = ROUND_DOWN(ratioMax * dx);
            var quad = new List<Vector2>
            {
                new Vector2(x0 - dxmin, y0 + dymax), new Vector2(x1 - dxmin, y1 + dymax),
                new Vector2(x1 + dxmax, y1 - dymin), new Vector2(x0 + dxmax, y0 - dymin),
            };
            PolygonFill(quad, c);
        }

        public void Line(float x0, float y0, float x1, float y1, Ink fill, int width = 1) => Segment(x0, y0, x1, y1, fill, width);

        public void Line(IList<Vector2> pts, Ink fill, int width = 1)
        {
            for (int k = 0; k + 1 < pts.Count; k++) Segment(pts[k].x, pts[k].y, pts[k + 1].x, pts[k + 1].y, fill, width);
        }

        public void Point(float x, float y, Ink fill) => Put((int)x, (int)y, fill);

        // ---- text ----
        public static float TextLength(string text, PilFont font) => font.TextLength(text);

        /// <summary>ImageDraw.text with Pillow's anchors (l/m/r + a/t/m/s/b/d).</summary>
        public void Text(float x, float y, string text, PilFont font, Ink fill, string anchor = "la", int strokeWidth = 0, Ink? strokeFill = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (strokeWidth > 0)
            {
                DrawText(x, y, text, font, strokeFill ?? fill, anchor, strokeWidth);
                DrawText(x, y, text, font, fill, anchor, 0);
            }
            else DrawText(x, y, text, font, fill, anchor, 0);
        }

        void DrawText(float x, float y, string text, PilFont font, Ink ink, string anchor, int stroke)
        {
            // Layout: hinted integer advances plus kerning.
            int n = text.Length;
            var gl = new int[n]; var pen = new int[n];
            int pos = 0, prev = -1, yMax = 0, yMin = 0;
            for (int i = 0; i < n; i++)
            {
                int g = font.face.GlyphIndex(text[i]);
                if (prev >= 0) pos += font.KernPx(prev, g);
                gl[i] = g; pen[i] = pos;
                var bmp = font.Glyph(g);
                if (bmp.w > 0) { yMax = Math.Max(yMax, bmp.top + stroke); yMin = Math.Min(yMin, bmp.top - bmp.h - stroke); }
                pos += bmp.advance;
                prev = g;
            }
            int xAnchor = anchor[0] == 'm' ? (pos * 32 + 32) >> 6 : anchor[0] == 'r' ? pos : 0;
            int asc = font.ascender, desc = font.descender;
            int yAnchor;
            switch (anchor.Length > 1 ? anchor[1] : 'a')
            {
                case 't': yAnchor = yMax; break;
                case 'm': yAnchor = ((asc + desc) * 32 + 32) >> 6; break;
                case 's': yAnchor = 0; break;
                case 'b': yAnchor = yMin; break;
                case 'd': yAnchor = desc; break;
                default: yAnchor = asc; break;
            }
            int originX = (int)x - xAnchor, baseline = (int)y + yAnchor;
            for (int i = 0; i < n; i++)
            {
                var bmp = font.Glyph(gl[i]);
                if (bmp.w == 0) continue;
                int gx = originX + pen[i] + bmp.left, gy = baseline - bmp.top;
                if (stroke > 0) Bitmap(Dilate(bmp, stroke), gx - stroke, gy - stroke, bmp.w + 2 * stroke, ink);
                else Bitmap(bmp.alpha, gx, gy, bmp.w, ink);
            }
        }

        static byte[] Dilate(GlyphBitmap bmp, int r)
        {
            int w = bmp.w + 2 * r, h = bmp.h + 2 * r;
            var o = new byte[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int best = 0;
                    for (int dy = -r; dy <= r; dy++)
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (dx * dx + dy * dy > r * r + r) continue;
                            int sx = x - r + dx, sy = y - r + dy;
                            if (sx < 0 || sy < 0 || sx >= bmp.w || sy >= bmp.h) continue;
                            best = Math.Max(best, bmp.alpha[sy * bmp.w + sx]);
                        }
                    o[y * w + x] = (byte)best;
                }
            return o;
        }

        static int Blend8(int mask, int a, int b)
        {
            int tmp = (b - a) * mask + 128;
            return a + (((tmp >> 8) + tmp) >> 8);
        }

        /// <summary>draw_bitmap: ImagingFill2, a solid ink pasted through an 8-bit mask.</summary>
        public void Bitmap(byte[] mask, int x, int y, int mw, Ink ink)
        {
            int mh = mw == 0 ? 0 : mask.Length / mw;
            var p = im.px;
            for (int j = 0; j < mh; j++)
            {
                int dy = y + j;
                if (dy < 0 || dy >= im.h) continue;
                for (int i = 0; i < mw; i++)
                {
                    int dx = x + i;
                    if (dx < 0 || dx >= im.w) continue;
                    int m = mask[j * mw + i];
                    if (m == 0) continue;
                    int d = (dy * im.w + dx) * 4;
                    if (blend)
                    {
                        m = m * ink.a / 255;
                        p[d] = (byte)Blend8(m, p[d], ink.r); p[d + 1] = (byte)Blend8(m, p[d + 1], ink.g); p[d + 2] = (byte)Blend8(m, p[d + 2], ink.b);
                        continue;
                    }
                    p[d] = (byte)Blend8(m, p[d], ink.r); p[d + 1] = (byte)Blend8(m, p[d + 1], ink.g); p[d + 2] = (byte)Blend8(m, p[d + 2], ink.b);
                    if (im.HasAlpha) p[d + 3] = (byte)Blend8(m, p[d + 3], ink.a);
                }
            }
        }
    }
}
