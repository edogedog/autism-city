using System;
using System.Collections.Generic;
using UnityEngine;
using SundownCounty.Pil;

namespace SundownCounty
{
    /// <summary>shop_art.py: procedural print artwork, glazing and line-of-sight checks shared by the shops.</summary>
    public static class ShopArt
    {
        public static void Lettering(PilDraw d, float x, float y, string label, int size, Ink ink, bool bold = true, bool mono = false, string anchor = "mm")
            => d.Text(x, y, label, Fonts.Get(size, mono, bold), ink, anchor);

        public static void PrintedQuad(Batch mesh, int material, Vector3 center, float width, float height, Vector2 normal)
        {
            float x = center.x, y = center.y, z = center.z, nx = normal.x, nz = normal.y, ux = -nz, uz = nx;
            Vector3 Corner(int side, int top) => new Vector3(x + ux * side * width / 2, y + top * height / 2, z + uz * side * width / 2);
            mesh.Quad(Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1), "ffffff", material, null, new Vector3(nx, 0, nz));
        }

        /// <summary>A mesh lit only by its own enamel texture (no county lighting).</summary>
        public static GameObject IlluminatedSign(Transform parent, PilImage art, (Vector3 center, float width, float height, Vector2 normal)[] faces)
        {
            var mesh = new Batch();
            foreach (var f in faces) PrintedQuad(mesh, 0, f.center, f.width, f.height, f.normal);
            var tex = art.ToTexture("Gulf Arms enamel", true, 8);
            var mat = new Material(Shader.Find("Sundown/Enamel")) { name = "Gulf Arms enamel" };
            mat.SetTexture("_Enamel", tex);
            return Geo.Spawn(mesh, "Gulf Arms illuminated lettering", parent, mat);
        }

        public static GameObject Glazed(Batch mesh, Transform parent, string name, Texture atlas = null)
            => Geo.Spawn(mesh, name, parent, atlas ? Geo.ForAtlas(atlas, true) : Geo.Glass);

        public static PilImage SignCard(string head, string sub, Ink bg, Ink fg, Ink accent)
        {
            var im = new PilImage(512, 148, "RGB", bg); var d = new PilDraw(im);
            d.RoundedRectangle(6, 6, 505, 141, 10, null, accent, 4);
            Lettering(d, 256, 56, head, 49, fg); Lettering(d, 256, 111, sub, 17, accent, mono: true);
            return im;
        }

        public static bool Unobstructed(World world, Vector3 start, Vector3 end)
        {
            var delta = end - start;
            float length = delta.magnitude;
            return length < .08f || world.Trace(start, delta / length, length) >= length - .07f;
        }

        /// <summary>Panda Lens.project: film coordinates in [-1,1] for a point in front of the lens.</summary>
        public static bool Project(Camera cam, Vector3 world, out Vector2 uv)
        {
            var vp = cam.WorldToViewportPoint(world);
            uv = new Vector2(vp.x * 2 - 1, vp.y * 2 - 1);
            return vp.z > 0 && uv.x >= -1 && uv.x <= 1 && uv.y >= -1 && uv.y <= 1;
        }

        public static bool AimedAt(County g, Pedestrian person, float reach = 15f)
        {
            if (!g.aimDown || g.combat.slot == 0 || g.mode != "play" || g.car != null || g.down != null || g.entry.target != null || g.respawnTime != 0 || person.dead || person.ragdoll != null)
                return false;
            float dx = person.x - g.px, dz = person.z - g.pz;
            float distance = Mathx.Hypot(dx, dz);
            if (distance > reach) return false;
            var camera = g.cam; var root = g.renderer.root;
            // Project against the exact frame the player sees, including shoulder offset and camera collision.
            // The reticle can cover a sleeve or apron. An interaction does not require a bullet hit.
            var samples = new List<Vector3>();
            if (person.resting || person.response == "cower")
                foreach (float y in new[] { .48f, 1.03f, 1.57f }) samples.Add(root.InverseTransformPoint(person.view.rig.transform.TransformPoint(new Vector3(0, y, 0))));
            else
                foreach (float h in new[] { .74f, 1.27f, 1.62f, 1.79f }) samples.Add(new Vector3(person.x, person.y + h, person.z));
            var right = root.InverseTransformDirection(camera.transform.right);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue; bool any = false;
            foreach (var s in samples)
                foreach (float side in new[] { -.46f, .46f })
                {
                    var point = new Vector3(s.x + right.x * side, s.y, s.z + right.z * side);
                    if (Project(camera, root.TransformPoint(point), out var uv))
                    {
                        any = true; minX = Mathf.Min(minX, uv.x); maxX = Mathf.Max(maxX, uv.x); minY = Mathf.Min(minY, uv.y); maxY = Mathf.Max(maxY, uv.y);
                    }
                }
            if (!any) return false;
            bool counter = ((person.role == "cashier" || person.role == "dealer") && .35f < g.px - person.x && g.px - person.x < 9.5f && Mathf.Abs(g.pz - person.z) < 4.3f) || (person.role == "vendor" && distance < 8.0f);
            float padX = counter ? .14f : .045f, padY = counter ? .19f : .07f;
            if (!(minX - padX <= 0 && 0 <= maxX + padX && minY - padY <= 0 && 0 <= maxY + padY)) return false;
            var shoulder = new Vector3(g.px, g.py + 1.58f, g.pz);
            for (int i = samples.Count - 1; i >= 0; i--)
                if (Unobstructed(g.world, shoulder, samples[i]) && Unobstructed(g.world, g.eye, samples[i])) return true;
            return false;
        }
    }

    /// <summary>shop_art.Prints: up to 16 printed tiles in a 2048x1024 atlas shared by one shop's signage.</summary>
    public sealed class Prints
    {
        readonly PilImage art = new PilImage(2048, 1024, "RGBA");
        readonly Batch faces = new Batch();
        int count;

        public int Image(PilImage tile, int glow = 24)
        {
            int i = count++;
            if (i >= 16) throw new InvalidOperationException("Shop sign atlas full");
            var t = tile.Convert("RGBA").Resize(256, 256, PilImage.Filter.Lanczos);
            t.PutAlpha(glow);
            art.Paste(t, (i % 8) * 256, (1 - i / 8) * 256);
            return 16 + i;
        }

        public void Face(int material, Vector3 center, float width, float height) => Face(material, center, width, height, new Vector2(1, 0));
        public void Face(int material, Vector3 center, float width, float height, Vector2 normal) => ShopArt.PrintedQuad(faces, material, center, width, height, normal);

        public GameObject Finish(Transform parent, string name)
        {
            var tex = art.ToTexture(name, true, 4);
            return Geo.Spawn(faces, name, parent, Geo.ForAtlas(tex));
        }
    }
}
