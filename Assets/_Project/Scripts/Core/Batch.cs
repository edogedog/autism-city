using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SundownCounty
{
    /// <summary>geometry.py's material ids. The id rides in the vertex colour's alpha byte and picks an atlas tile.</summary>
    public static class Mat
    {
        public const int ASPHALT = 0, CEMENT = 1, PLASTER = 2, WINDOWS = 3, DECO = 4, SAND = 5, LEAF = 6, METAL = 7;
        public const int NEON = 8, RUBBER = 9, SKIN = 10, PAINT = 11, GRASS = 12, BRICK = 13, GLASS = 14, STRIPE = 15;
        public static readonly string[] SIGNS =
        {
            "SOLERA", "CORAL", "ORBIT", "LIDO", "MIRAGE", "VISTA", "LUNA", "AZURE",
            "PALMA", "SANDS", "PORT 09", "MOTEL", "AUTO", "RADIO", "OASIS", "SUNDOWN",
        };
        public static int Sign(string title) { int i = Array.IndexOf(SIGNS, title); return i < 0 ? -1 : 16 + i; }
    }

    /// <summary>A vertex tint: a hex string, a byte colour or an (r,g,b) tuple, like geometry.rgb accepts.</summary>
    public readonly struct Tint
    {
        public readonly Color32 c;
        public Tint(Color32 c) { this.c = c; }
        public static implicit operator Tint(string s) => new Tint(Mathx.Hex(s));
        public static implicit operator Tint(Color32 c) => new Tint(c);
        public static implicit operator Tint((int r, int g, int b) t) => new Tint(new Color32((byte)t.r, (byte)t.g, (byte)t.b, 255));
    }

    /// <summary>geometry.Batch: batched indexed geometry. Every vertex carries position, normal, colour (rgb + material id)
    /// and a texture coordinate; meshes render two-sided.</summary>
    public sealed class Batch
    {
        public readonly List<Vector3> pos = new List<Vector3>();
        public readonly List<Vector3> nrm = new List<Vector3>();
        public readonly List<Color32> col = new List<Color32>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> idx = new List<int>();
        public int Count => pos.Count;
        public bool Empty => idx.Count == 0;

        public void Clear() { pos.Clear(); nrm.Clear(); col.Clear(); uv.Clear(); idx.Clear(); }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Tint tint, int mat = Mat.PAINT, Vector2? uvs = null, Vector3? n = null)
        {
            Vector3 normal;
            if (n == null)
            {
                Vector3 u = b - a, v = d - a;
                double nx = (double)u.y * v.z - (double)u.z * v.y, ny = (double)u.z * v.x - (double)u.x * v.z, nz = (double)u.x * v.y - (double)u.y * v.x;
                double size = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (size == 0) size = 1;
                normal = new Vector3((float)(nx / size), (float)(ny / size), (float)(nz / size));
            }
            else normal = n.Value;
            Vector2 st = uvs ?? new Vector2(1, 1);
            var k = new Color32(tint.c.r, tint.c.g, tint.c.b, (byte)mat);
            int i = pos.Count;
            pos.Add(a); pos.Add(b); pos.Add(c); pos.Add(d);
            nrm.Add(normal); nrm.Add(normal); nrm.Add(normal); nrm.Add(normal);
            col.Add(k); col.Add(k); col.Add(k); col.Add(k);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(st.x, 0)); uv.Add(st); uv.Add(new Vector2(0, st.y));
            idx.Add(i); idx.Add(i + 1); idx.Add(i + 2); idx.Add(i); idx.Add(i + 2); idx.Add(i + 3);
        }

        public void Flat(float x, float y, float z, float w, float d, Tint tint, int mat = Mat.PAINT, float repeat = 1)
        {
            float a = x - w / 2, b = x + w / 2, c = z - d / 2, e = z + d / 2;
            Quad(new Vector3(a, y, c), new Vector3(b, y, c), new Vector3(b, y, e), new Vector3(a, y, e), tint, mat,
                new Vector2(w / repeat, d / repeat), new Vector3(0, 1, 0));
        }

        public void Box(float x, float y, float z, float w, float h, float d, Tint tint, int mat = Mat.PAINT, float repeat = 3.3f, Tint? roof = null)
        {
            float a = x - w / 2, b = x + w / 2, c = z - d / 2, e = z + d / 2, k = y - h / 2, l = y + h / 2;
            float vRep = Math.Max(1, Mathx.PyRound(h / (double)repeat));
            Side(a, c, b, c, new Vector3(0, 0, -1), w);
            Side(b, c, b, e, new Vector3(1, 0, 0), d);
            Side(b, e, a, e, new Vector3(0, 0, 1), w);
            Side(a, e, a, c, new Vector3(-1, 0, 0), d);
            Flat(x, l, z, w, d, roof ?? tint, mat == Mat.DECO || mat == Mat.WINDOWS ? Mat.CEMENT : mat, repeat);
            Quad(new Vector3(a, k, e), new Vector3(b, k, e), new Vector3(b, k, c), new Vector3(a, k, c), tint, Mat.PAINT, null, new Vector3(0, -1, 0));

            void Side(float p0, float p1, float q0, float q1, Vector3 n, float length)
            {
                Quad(new Vector3(p0, k, p1), new Vector3(q0, k, q1), new Vector3(q0, l, q1), new Vector3(p0, l, p1), tint, mat,
                    new Vector2(Math.Max(1, Mathx.PyRound(length / (double)repeat)), vRep), n);
            }
        }

        public void Tube(Vector3 a, Vector3 b, float r0, float r1, Tint tint, int mat = Mat.PAINT, int sides = 8, bool cap = true)
        {
            double ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z;
            double size = Math.Sqrt(ux * ux + uy * uy + uz * uz); if (size == 0) size = 1;
            ux /= size; uy /= size; uz /= size;
            double vx, vy, vz;
            if (Math.Abs(uy) < .9) { vx = uz; vy = 0; vz = -ux; } else { vx = 0; vy = uz; vz = -uy; }
            double vl = Math.Sqrt(vx * vx + vy * vy + vz * vz); if (vl == 0) vl = 1;
            vx /= vl; vy /= vl; vz /= vl;
            double wx = uy * vz - uz * vy, wy = uz * vx - ux * vz, wz = ux * vy - uy * vx;
            var ringP = new Vector3[sides]; var ringQ = new Vector3[sides]; var ringN = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                double ang = k * (Math.PI * 2) / sides, co = Math.Cos(ang), si = Math.Sin(ang);
                var vec = new Vector3((float)(co * vx + si * wx), (float)(co * vy + si * wy), (float)(co * vz + si * wz));
                ringP[k] = a + r0 * vec; ringQ[k] = b + r1 * vec; ringN[k] = vec;
            }
            var axis = new Vector3((float)ux, (float)uy, (float)uz);
            for (int k = 0; k < sides; k++)
            {
                int m = (k + 1) % sides;
                Quad(ringP[k], ringP[m], ringQ[m], ringQ[k], tint, mat, null, (ringN[k] + ringN[m]) * .5f);
                if (cap)
                {
                    Quad(b, ringQ[k], ringQ[m], b, tint, mat, null, axis);
                    Quad(a, ringP[m], ringP[k], a, tint, mat, null, -axis);
                }
            }
        }

        /// <summary>Appends another batch, offset by a translation (used when merging streamed pieces).</summary>
        public void Append(Batch other)
        {
            int baseIndex = pos.Count;
            pos.AddRange(other.pos); nrm.AddRange(other.nrm); col.AddRange(other.col); uv.AddRange(other.uv);
            foreach (int i in other.idx) idx.Add(baseIndex + i);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (pos.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(idx, 0, true);
            mesh.UploadMeshData(false);
            return mesh;
        }
    }
}
