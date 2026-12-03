using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>cash_pickups.py: spendable cash dropped by individual NPCs and collected once on foot.</summary>
    public sealed class WalletDrops
    {
        sealed class Bundle { public GameObject node; public float x, z, initialY, vx, vz; public int value; public float age; }

        readonly County g; readonly PyRandom rng = new PyRandom(9331);
        readonly List<Bundle> items = new List<Bundle>();
        readonly GameObject model;

        public WalletDrops(County g)
        {
            this.g = g;
            var m = new Batch();
            for (int j = 0; j < 3; j++)
                m.Box(.011f * j, .013f * j, .008f * j, .31f, .013f, .154f, j % 2 != 0 ? "95ac77" : "b2be89");
            m.Box(.01f, .046f, .014f, .062f, .068f, .160f, "e6d2a1");
            model = Geo.Template(m, "loose cash");
        }

        public void Drop(Pedestrian p)
        {
            if (rng.Random() > .7) return;
            var n = model.CopyTo(g.renderer.root); n.SetPos(p.x, p.y + .68f, p.z); n.SetScale(1.35f); n.SetH(rng.UniformF(0, 360));
            float vx = rng.UniformF(-1.7, 1.7), vz = rng.UniformF(-1.7, 1.7); int value = rng.RandInt(6, 41);
            items.Add(new Bundle { node = n, x = p.x, z = p.z, initialY = p.y + .68f, vx = vx, vz = vz, value = value });
            if (items.Count > 48) { items[0].node.Remove(); items.RemoveAt(0); }
        }

        public void Clear()
        {
            foreach (var item in items) item.node.Remove();
            items.Clear();
        }

        public void Tick(float dt)
        {
            foreach (var b in new List<Bundle>(items))
            {
                b.age += dt; float y;
                if (b.age < .68f)
                {
                    float xx = b.x + b.vx * dt, zz = b.z + b.vz * dt;
                    if (!g.world.Wall(xx, zz, .12f, b.initialY)) { b.x = xx; b.z = zz; }
                    y = Mathf.Max(g.world.Ground(b.x, b.z) + .1f, b.initialY + 1.25f * b.age - 4.85f * b.age * b.age);
                }
                else y = g.world.Ground(b.x, b.z) + .14f + .055f * Mathf.Sin(3.8f * b.age);
                b.node.SetPos(b.x, y, b.z); b.node.SetH(b.node.GetH() + dt * 36);
                bool pickup = b.age > .55f && g.car == null && g.down == null && g.respawnTime == 0 && Dist(g.pos, new Vector2(b.x, b.z)) < 1.48f && Mathf.Abs(g.py - y) < 1.25f;
                if (pickup || b.age > 110)
                {
                    if (pickup)
                    {
                        g.cash += b.value; g.audio.Play("chime", .24f); g.Notice("Cash picked up  +$" + b.value, 1.5f); g.Save();
                    }
                    b.node.Remove(); items.Remove(b);
                }
            }
        }
    }
}
