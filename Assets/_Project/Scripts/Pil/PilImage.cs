using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty.Pil
{
    /// <summary>A Pillow colour: '#rrggbb[aa]', (r,g,b[,a]) or a Color32.</summary>
    public readonly struct Ink
    {
        public readonly byte r, g, b, a;
        public Ink(int r, int g, int b, int a = 255) { this.r = (byte)r; this.g = (byte)g; this.b = (byte)b; this.a = (byte)a; }
        public static implicit operator Ink(string s) { var c = Mathx.Hex(s); return new Ink(c.r, c.g, c.b, c.a); }
        public static implicit operator Ink((int r, int g, int b) t) => new Ink(t.r, t.g, t.b);
        public static implicit operator Ink((int r, int g, int b, int a) t) => new Ink(t.r, t.g, t.b, t.a);
        public static implicit operator Ink(Color32 c) => new Ink(c.r, c.g, c.b, c.a);
        public static Ink Gray(int v) => new Ink(v, v, v, 255);
        public bool Same(Ink o) => r == o.r && g == o.g && b == o.b && a == o.a;
        public Color32 C => new Color32(r, g, b, a);
    }

    /// <summary>Pillow Image subset. Pixels are stored top row first, 4 bytes each ("L" masks use the red byte).</summary>
    public sealed class PilImage
    {
        public readonly int w, h;
        public readonly string mode;
        public readonly byte[] px;

        public PilImage(int w, int h, string mode = "RGBA", Ink? fill = null)
        {
            this.w = Math.Max(1, w); this.h = Math.Max(1, h); this.mode = mode;
            px = new byte[this.w * this.h * 4];
            var c = fill ?? (mode == "RGBA" ? new Ink(0, 0, 0, 0) : new Ink(0, 0, 0, 255));
            byte a = mode == "RGBA" ? c.a : (byte)255;
            if (mode == "L") { c = new Ink(c.r, c.r, c.r, 255); }
            if (c.r != 0 || c.g != 0 || c.b != 0 || a != 0)
                for (int i = 0; i < px.Length; i += 4) { px[i] = c.r; px[i + 1] = c.g; px[i + 2] = c.b; px[i + 3] = a; }
        }

        public bool HasAlpha => mode == "RGBA";

        public PilImage Copy()
        {
            var o = new PilImage(w, h, mode);
            Buffer.BlockCopy(px, 0, o.px, 0, px.Length);
            return o;
        }

        public PilImage Convert(string to)
        {
            var o = new PilImage(w, h, to);
            Buffer.BlockCopy(px, 0, o.px, 0, px.Length);
            if (to != "RGBA") for (int i = 3; i < o.px.Length; i += 4) o.px[i] = 255;
            if (to == "L")
                for (int i = 0; i < o.px.Length; i += 4)
                {
                    int l = (px[i] * 299 + px[i + 1] * 587 + px[i + 2] * 114) / 1000;
                    o.px[i] = o.px[i + 1] = o.px[i + 2] = (byte)l;
                }
            return o;
        }

        public void PutAlpha(int alpha) { for (int i = 3; i < px.Length; i += 4) px[i] = (byte)alpha; }

        public PilImage Crop(int x0, int y0, int x1, int y1)
        {
            var o = new PilImage(x1 - x0, y1 - y0, mode);
            for (int y = 0; y < o.h; y++)
            {
                int sy = y + y0;
                if (sy < 0 || sy >= h) continue;
                for (int x = 0; x < o.w; x++)
                {
                    int sx = x + x0;
                    if (sx < 0 || sx >= w) continue;
                    int s = (sy * w + sx) * 4, d = (y * o.w + x) * 4;
                    o.px[d] = px[s]; o.px[d + 1] = px[s + 1]; o.px[d + 2] = px[s + 2]; o.px[d + 3] = px[s + 3];
                }
            }
            return o;
        }

        static int Blend(int mask, int a, int b)
        {
            int tmp = (b - a) * mask + 128;
            return a + (((tmp >> 8) + tmp) >> 8);
        }

        /// <summary>Image.paste(src, (x, y)) and paste(src, (x, y), mask): every band blends through the mask.</summary>
        public void Paste(PilImage src, int x, int y, PilImage mask = null)
        {
            for (int j = 0; j < src.h; j++)
            {
                int dy = y + j;
                if (dy < 0 || dy >= h) continue;
                for (int i = 0; i < src.w; i++)
                {
                    int dx = x + i;
                    if (dx < 0 || dx >= w) continue;
                    int s = (j * src.w + i) * 4, d = (dy * w + dx) * 4;
                    if (mask == null)
                    {
                        px[d] = src.px[s]; px[d + 1] = src.px[s + 1]; px[d + 2] = src.px[s + 2];
                        px[d + 3] = HasAlpha ? (src.HasAlpha ? src.px[s + 3] : (byte)255) : (byte)255;
                    }
                    else
                    {
                        int m = mask.mode == "L" ? mask.px[s] : mask.px[s + 3];
                        if (m == 0) continue;
                        px[d] = (byte)Blend(m, px[d], src.px[s]);
                        px[d + 1] = (byte)Blend(m, px[d + 1], src.px[s + 1]);
                        px[d + 2] = (byte)Blend(m, px[d + 2], src.px[s + 2]);
                        if (HasAlpha) px[d + 3] = (byte)Blend(m, px[d + 3], src.HasAlpha ? src.px[s + 3] : 255);
                    }
                }
            }
        }

        /// <summary>Image.alpha_composite(src, dest): straight-alpha "over".</summary>
        public void AlphaComposite(PilImage src, int x = 0, int y = 0)
        {
            for (int j = 0; j < src.h; j++)
            {
                int dy = y + j;
                if (dy < 0 || dy >= h) continue;
                for (int i = 0; i < src.w; i++)
                {
                    int dx = x + i;
                    if (dx < 0 || dx >= w) continue;
                    int s = (j * src.w + i) * 4, d = (dy * w + dx) * 4;
                    uint sa = src.px[s + 3];
                    if (sa == 0) continue;
                    // ImagingAlphaComposite: integer arithmetic with 7 extra bits and rounded divisions.
                    uint blend = px[d + 3] * (255 - sa), outa255 = sa * 255 + blend;
                    uint coef1 = sa * 255 * 255 * (1u << 7) / outa255, coef2 = 255 * (1u << 7) - coef1;
                    for (int k = 0; k < 3; k++)
                    {
                        uint tmp = src.px[s + k] * coef1 + px[d + k] * coef2 + (0x80u << 7);
                        px[d + k] = (byte)(((tmp >> 8) + tmp) >> 8 >> 7);
                    }
                    uint ta = outa255 + 0x80;
                    px[d + 3] = (byte)(((ta >> 8) + ta) >> 8);
                }
            }
        }

        static int MulDiv255(int a, int b) { int tmp = a * b + 128; return ((tmp >> 8) + tmp) >> 8; }

        /// <summary>convert('RGBa'): premultiply, as Pillow does before resampling an RGBA image.</summary>
        public PilImage Premultiplied()
        {
            var o = Copy();
            for (int i = 0; i < o.px.Length; i += 4)
            {
                int a = o.px[i + 3];
                o.px[i] = (byte)MulDiv255(o.px[i], a); o.px[i + 1] = (byte)MulDiv255(o.px[i + 1], a); o.px[i + 2] = (byte)MulDiv255(o.px[i + 2], a);
            }
            return o;
        }

        /// <summary>convert('RGBA') from 'RGBa'.</summary>
        public void Unpremultiply()
        {
            for (int i = 0; i < px.Length; i += 4)
            {
                int a = px[i + 3];
                if (a == 255 || a == 0) continue;
                for (int k = 0; k < 3; k++) px[i + k] = (byte)Math.Min(255, 255 * px[i + k] / a);
            }
        }

        /// <summary>Image.transform(size, AFFINE, data, BICUBIC) with Pillow's cubic kernel, edge clipping and truncation.</summary>
        public PilImage TransformAffineBicubic(int ow, int oh, double[] a)
        {
            var src = HasAlpha ? Premultiplied() : this;
            var o = new PilImage(ow, oh, mode);
            int bands = mode == "L" ? 1 : 4;
            double Cubic(double v1, double v2, double v3, double v4, double d)
            {
                double p1 = v2, p2 = -v1 + v3, p3 = 2 * (v1 - v2) + v3 - v4, p4 = -v1 + v2 - v3 + v4;
                return p1 + d * (p2 + d * (p3 + d * p4));
            }
            for (int y = 0; y < oh; y++)
                for (int x = 0; x < ow; x++)
                {
                    double xin = a[0] * (x + .5) + a[1] * (y + .5) + a[2], yin = a[3] * (x + .5) + a[4] * (y + .5) + a[5];
                    if (xin < 0 || xin >= src.w || yin < 0 || yin >= src.h) continue;
                    xin -= .5; yin -= .5;
                    int xi = (int)Math.Floor(xin), yi = (int)Math.Floor(yin);
                    double dx = xin - xi, dy = yin - yi; xi--; yi--;
                    int cx(int v) => v < 0 ? 0 : v >= src.w ? src.w - 1 : v;
                    int x0 = cx(xi), x1 = cx(xi + 1), x2 = cx(xi + 2), x3 = cx(xi + 3);
                    int dst = (y * ow + x) * 4;
                    for (int b = 0; b < bands; b++)
                    {
                        double Row(int row) { int r = row * src.w; return Cubic(src.px[(r + x0) * 4 + b], src.px[(r + x1) * 4 + b], src.px[(r + x2) * 4 + b], src.px[(r + x3) * 4 + b], dx); }
                        double v1 = Row(yi < 0 ? 0 : yi >= src.h ? src.h - 1 : yi);
                        double v2 = yi + 1 >= 0 && yi + 1 < src.h ? Row(yi + 1) : v1;
                        double v3 = yi + 2 >= 0 && yi + 2 < src.h ? Row(yi + 2) : v2;
                        double v4 = yi + 3 >= 0 && yi + 3 < src.h ? Row(yi + 3) : v3;
                        double v = Cubic(v1, v2, v3, v4, dy);
                        o.px[dst + b] = v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)v;
                    }
                    if (bands == 1) { o.px[dst + 1] = o.px[dst + 2] = o.px[dst]; o.px[dst + 3] = 255; }
                }
            if (HasAlpha) o.Unpremultiply();
            return o;
        }

        // ---- resampling (Pillow's convolution resize) ----
        public enum Filter { Nearest, Bilinear, Lanczos }

        static double Sinc(double x) { if (x == 0) return 1; x *= Math.PI; return Math.Sin(x) / x; }
        static double FilterValue(Filter f, double x)
        {
            if (f == Filter.Bilinear) { x = Math.Abs(x); return x < 1 ? 1 - x : 0; }
            if (-3 <= x && x < 3) return Sinc(x) * Sinc(x / 3);
            return 0;
        }

        static void Coeffs(int inSize, int outSize, Filter f, out int[] bounds, out double[] weights, out int kmax)
        {
            double scale = inSize / (double)outSize, filterscale = Math.Max(1, scale);
            double support = (f == Filter.Bilinear ? 1 : 3) * filterscale;
            kmax = (int)Math.Ceiling(support) * 2 + 1;
            bounds = new int[outSize * 2];
            weights = new double[outSize * kmax];
            for (int xx = 0; xx < outSize; xx++)
            {
                double center = (xx + .5) * scale, ww = 0, ss = 1 / filterscale;
                int xmin = (int)(center - support + .5); if (xmin < 0) xmin = 0;
                int xmax = (int)(center + support + .5); if (xmax > inSize) xmax = inSize;
                xmax -= xmin;
                for (int x = 0; x < xmax; x++) { double wv = FilterValue(f, (x + xmin - center + .5) * ss); weights[xx * kmax + x] = wv; ww += wv; }
                for (int x = 0; x < xmax; x++) if (ww != 0) weights[xx * kmax + x] /= ww;
                bounds[xx * 2] = xmin; bounds[xx * 2 + 1] = xmax;
            }
        }

        public PilImage Resize(int nw, int nh, Filter f = Filter.Bilinear)
        {
            if (f == Filter.Nearest)
            {
                var n = new PilImage(nw, nh, mode);
                for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++)
                {
                    int sx = Math.Min(w - 1, (int)((x + .5) * w / nw)), sy = Math.Min(h - 1, (int)((y + .5) * h / nh));
                    Buffer.BlockCopy(px, (sy * w + sx) * 4, n.px, (y * nw + x) * 4, 4);
                }
                return n;
            }
            // Horizontal pass into a float buffer, then vertical.
            Coeffs(w, nw, f, out var bx, out var wx, out int kx);
            var tmp = new float[nw * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < nw; x++)
                {
                    int xmin = bx[x * 2], xn = bx[x * 2 + 1];
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int k = 0; k < xn; k++)
                    {
                        double wv = wx[x * kx + k]; int s = (y * w + xmin + k) * 4;
                        r += px[s] * wv; g += px[s + 1] * wv; b += px[s + 2] * wv; a += px[s + 3] * wv;
                    }
                    int d = (y * nw + x) * 4;
                    tmp[d] = Clamp8(r); tmp[d + 1] = Clamp8(g); tmp[d + 2] = Clamp8(b); tmp[d + 3] = Clamp8(a);
                }
            Coeffs(h, nh, f, out var by, out var wy, out int ky);
            var o = new PilImage(nw, nh, mode);
            for (int y = 0; y < nh; y++)
            {
                int ymin = by[y * 2], yn = by[y * 2 + 1];
                for (int x = 0; x < nw; x++)
                {
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int k = 0; k < yn; k++)
                    {
                        double wv = wy[y * ky + k]; int s = ((ymin + k) * nw + x) * 4;
                        r += tmp[s] * wv; g += tmp[s + 1] * wv; b += tmp[s + 2] * wv; a += tmp[s + 3] * wv;
                    }
                    int d = (y * nw + x) * 4;
                    o.px[d] = (byte)Clamp8(r); o.px[d + 1] = (byte)Clamp8(g); o.px[d + 2] = (byte)Clamp8(b); o.px[d + 3] = (byte)Clamp8(a);
                }
            }
            return o;
        }

        static float Clamp8(double v) { v = Math.Round(v); return (float)(v < 0 ? 0 : v > 255 ? 255 : v); }

        /// <summary>Image.rotate(angle, resample=BILINEAR) without expand: counter-clockwise about the centre, black outside.</summary>
        public PilImage Rotate(float angle)
        {
            double t = -(Mathx.PyMod((double)angle, 360.0)) * Math.PI / 180;
            double a = Math.Round(Math.Cos(t), 15), b = Math.Round(Math.Sin(t), 15), d = Math.Round(-Math.Sin(t), 15), e = a;
            double cx = w / 2.0, cy = h / 2.0;
            double c = a * -cx + b * -cy + cx, f = d * -cx + e * -cy + cy;
            var o = new PilImage(w, h, mode);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double xin = a * (x + .5) + b * (y + .5) + c, yin = d * (x + .5) + e * (y + .5) + f;
                    if (xin < 0 || yin < 0 || xin >= w || yin >= h) continue;
                    xin -= .5; yin -= .5;
                    int x0 = (int)Math.Floor(xin), y0 = (int)Math.Floor(yin);
                    double fx = xin - x0, fy = yin - y0;
                    int dst = (y * w + x) * 4;
                    for (int k = 0; k < 4; k++)
                    {
                        double v00 = Sample(x0, y0, k), v10 = Sample(x0 + 1, y0, k), v01 = Sample(x0, y0 + 1, k), v11 = Sample(x0 + 1, y0 + 1, k);
                        double v = (v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy;
                        // bilinear_filter32RGB stores (UINT8)v: truncation, not rounding.
                        o.px[dst + k] = v <= 0 ? (byte)0 : v >= 255 ? (byte)255 : (byte)v;
                    }
                }
            return o;
        }

        double Sample(int x, int y, int k)
        {
            x = Math.Max(0, Math.Min(w - 1, x)); y = Math.Max(0, Math.Min(h - 1, y));
            return px[(y * w + x) * 4 + k];
        }

        /// <summary>ImageFilter.GaussianBlur(radius) as a separable gaussian with sigma = radius.</summary>
        public PilImage GaussianBlur(float radius)
        {
            int r = Mathf.CeilToInt(radius * 3);
            var k = new float[2 * r + 1]; float sum = 0;
            for (int i = -r; i <= r; i++) { k[i + r] = Mathf.Exp(-i * i / (2 * radius * radius)); sum += k[i + r]; }
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            var tmp = new float[w * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 4; c++)
            {
                float v = 0;
                for (int i = -r; i <= r; i++) v += k[i + r] * px[(y * w + Math.Max(0, Math.Min(w - 1, x + i))) * 4 + c];
                tmp[(y * w + x) * 4 + c] = v;
            }
            var o = new PilImage(w, h, mode);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) for (int c = 0; c < 4; c++)
            {
                float v = 0;
                for (int i = -r; i <= r; i++) v += k[i + r] * tmp[(Math.Max(0, Math.Min(h - 1, y + i)) * w + x) * 4 + c];
                o.px[(y * w + x) * 4 + c] = (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
            }
            return o;
        }

        /// <summary>Uploads like rendering.upload: rows flipped so texture v=0 is the image bottom.</summary>
        public void WriteTo(Texture2D tex)
        {
            var data = tex.GetPixelData<byte>(0);
            int stride = w * 4;
            for (int y = 0; y < h; y++)
                Unity.Collections.NativeArray<byte>.Copy(px, (h - 1 - y) * stride, data, y * stride, stride);
            tex.Apply(tex.mipmapCount > 1, false);
        }

        public Texture2D ToTexture(string name, bool mipmaps = false, int aniso = 1, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipmaps, true) { name = name, wrapMode = wrap, anisoLevel = aniso };
            tex.filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Bilinear;
            WriteTo(tex);
            return tex;
        }
    }
}
