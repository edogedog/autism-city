using System;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>corner_store.Market: a staffed 9 Eleven with sliding doors, groceries and a register that can be robbed.</summary>
    public sealed class Market
    {
        public readonly Address site;
        readonly GameObject roof, pile; readonly GameObject[] doors;
        readonly County g;
        public float progress, cooldown, cashTime, downTime, slide;
        public bool paid, away, started, threatened;
        public Pedestrian clerk;

        public Market(County g, Address site)
        {
            this.site = site; var view = g.city.marketViews[site]; roof = view.roof; pile = view.pile; doors = view.doors;
            this.g = g;
            Spawn();
        }

        void Spawn()
        {
            int[] looks = { 3, 13, 8, 18 };
            clerk = g.population.Ped(site.x - 5.55f, site.z + .30f, "cashier", looks[Array.IndexOf(Sites.MARKETS, site)]);
            clerk.yaw = 90; clerk.view.Pose(clerk.x, clerk.y, clerk.z, 90, 0, 0);
        }

        public void Restore(float cooldown)
        {
            threatened = false; this.cooldown = cooldown; paid = cooldown > 0; away = started = false;
            progress = cashTime = 0;
            if (clerk.dead || clerk.ragdoll != null || clerk.hp < 38)
            {
                if (clerk.ragdoll != null) clerk.ragdoll.Remove();
                clerk.view.node.Remove(); g.population.peds.Remove(clerk); Spawn();
            }
            clerk.speech = null; clerk.hands = 0; pile.Hide();
        }

        public bool AtCounter()
        {
            var p = g.pos;
            return g.car == null && site.Inside(p.x, p.y) && site.x - 5.1f < g.px && g.px < site.x + .9f && Mathf.Abs(g.pz - site.z) < 2.75f;
        }

        public bool CanSell() => AtCounter() && !(clerk.dead || clerk.ragdoll != null || started || threatened || clerk.hands > .15f);

        public string Prompt()
        {
            if (clerk.dead || clerk.ragdoll != null) return "Counter unattended";
            if (paid)
            {
                if (cooldown <= 0) return "Till empty  /  return after leaving the block";
                return "Till empty  /  restock in " + (int)Math.Ceiling(cooldown) + "s";
            }
            if (started) return "Cashier is opening the register";
            return AtCounter() ? "E  Buy groceries   /   Right mouse  Aim" : "Sales counter inside";
        }

        public void ReactToAim()
        {
            bool aim = ShopArt.AimedAt(g, clerk, 16f);
            if (aim && !threatened)
            {
                clerk.hands = Mathf.Max(.32f, clerk.hands);
                if (!paid && !started)
                {
                    started = true; progress = 0;
                    g.Say(clerk, "clerk_voice");
                    g.Notice("9 Eleven  /  Cashier is opening the register", 1.2f);
                }
                g.MakePrompt();
            }
            threatened = aim;
        }

        public void Tick(float dt)
        {
            var p = clerk; float X = site.x, Z = site.z;
            float door = g.car == null ? Mathx.Clamp(1 - (Dist(g.pos, new Vector2(X + 7.5f, Z)) - 2.9f) / 2.5f, 0, 1) : 0;
            slide += Mathx.Clamp(door - slide, -dt * 2.5f, dt * 3.7f);
            for (int k = 0; k < 2 && k < doors.Length; k++) { int side = k == 0 ? -1 : 1; doors[k].SetZ(Z + side * (.699f + 1.28f * slide)); }
            cooldown = Mathf.Max(0, cooldown - dt); cashTime = Mathf.Max(0, cashTime - dt);
            if (cashTime <= 0) pile.Hide();
            bool far = Dist(g.pos, new Vector2(X, Z)) > 24;
            if (far) away = true;
            if (p.dead)
            {
                progress = 0; started = false; downTime += dt;
                if (far && downTime > 36)
                {
                    if (p.ragdoll != null) p.ragdoll.Remove();
                    p.view.node.Remove(); g.population.peds.Remove(p); downTime = 0; Spawn();
                }
                return;
            }
            if (paid && cooldown <= 0 && away) { paid = false; threatened = false; }
            if (!far) ReactToAim();
            else threatened = false;
            if (started)
            {
                if (far || g.car != null || g.down != null || g.respawnTime != 0 || p.ragdoll != null) { started = false; progress = 0; }
                else
                {
                    progress += dt; p.hands = Mathx.Clamp(p.hands + dt * 4.2f, 0, 1);
                    if (progress >= CornerStore.HANDOFF)
                    {
                        int amount = g.rng.RandInt(45, 95); g.cash += amount; g.wanted.Require(2);
                        started = false; paid = true; away = false; cooldown = CornerStore.RESTOCK; cashTime = 3.4f; progress = 0;
                        pile.Show(); g.audio.Play("chime", .27f); g.Notice("Register  +$" + amount + "    /    Store alarm", 2.2f);
                        g.MakePrompt(); g.Save();
                    }
                }
            }
            else if (threatened) p.hands = Mathf.Min(1, p.hands + dt * 4.2f);
            else if (cashTime <= 0) p.hands = Mathf.Max(0, p.hands - dt * 2);
            if (cashTime > 0) pile.SetX(X - 4.11f + .48f * Mathf.Min(1, (3.4f - cashTime) * 3));
        }
    }
}
