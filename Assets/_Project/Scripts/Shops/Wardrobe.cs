using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>clothing_store.Wardrobe: the playable Mariposa fitting room.</summary>
    public sealed class Wardrobe
    {
        static float X => Sites.BOUTIQUE.x;
        static float Z => Sites.BOUTIQUE.z;

        readonly County g;
        public Outfit equipped = Outfits.DEFAULT; public HashSet<string> owned = new HashSet<string>(); public int page;
        HumanView preview; Outfit? applied;

        public Wardrobe(County g) { this.g = g; }

        public bool Inside()
        {
            var p = g.pos;
            return g.car == null && Mathf.Abs(p.y - Z) < 6.75f && Mathf.Abs(p.x - X) < 8.5f;
        }

        public bool AtCounter()
        {
            var p = g.pos;
            return Inside() && X - 4.95f <= p.x && p.x < X + .3f && Mathf.Abs(p.y - Z) < 4.1f;
        }

        public void Apply()
        {
            if (applied == equipped || (applied == null && equipped == Outfits.DEFAULT)) { applied = equipped; return; }
            var old = g.player; g.player = new HumanView(g.renderer.root, 0, "player", equipped);
            g.player.SetVest(g.vestOn); g.PosePlayer(); old.node.Remove();
            if (g.car != null) g.player.node.Hide();
            applied = equipped;
        }

        public void Open()
        {
            if (!AtCounter()) return;
            page = 0; g.storeMessage = ""; g.SetMode("clothing"); ShowPreview();
        }

        public void ShowPreview()
        {
            ClosePreview(); var group = Outfits.CATALOG[page];
            int idx = Mathx.PyMod(g.hud.selection, group.Length); var fit = equipped.With(page, group[idx].key);
            preview = new HumanView(g.renderer.root, 0, "player", fit);
            preview.Pose(X + .8f, .12f, Z + 2.05f, 161, 0, 0); g.player.node.Hide();
            g.CameraFrame(0, true);
        }

        public void ClosePreview()
        {
            if (preview != null) { preview.node.Remove(); preview = null; }
            if (g.car == null) g.player.node.Show();
        }

        public (Vector3 eye, Vector3 dest) Camera() => (new Vector3(X + 1.22f, 1.33f, Z - 2.29f), new Vector3(X - .16f, 1.06f, Z + 2.07f));

        public void Tab(int step)
        {
            page = Mathx.PyMod(page + step, Outfits.CATALOG.Length); g.hud.selection = 0; g.storeMessage = ""; ShowPreview();
        }

        public void Buy(int index)
        {
            if (g.mode != "clothing" || !AtCounter() || index < 0 || index >= Outfits.CATALOG[page].Length) return;
            var (key, label, cost) = Outfits.CATALOG[page][index]; g.hud.selection = index; ShowPreview();
            if (owned.Contains(key) || key == "") cost = 0;
            if (g.cash < cost) { g.storeMessage = "Insufficient cash"; return; }
            if (key != "") owned.Add(key);
            g.cash -= cost; equipped = equipped.With(page, key);
            Apply(); g.player.node.Hide(); g.storeMessage = label + " equipped"; g.audio.Play("chime", .20f); g.Save();
        }
    }
}
