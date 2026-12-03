using UnityEngine;

namespace SundownCounty
{
    /// <summary>provisions.py: snack purchases, sprint stamina and an equipable cigarette pack.</summary>
    public sealed class Provisions
    {
        public static readonly (string key, string name, int price)[] GOODS =
            { ("beer", "Cold lager", 5), ("chips", "Citrus corn chips", 3), ("cigarettes", "Cigarette pack / 5", 8) };

        readonly County g;
        public float stamina = 100, boost; public int pack; public bool equipped;
        public float puff; public bool exhausted; public Market market;

        public Provisions(County g) { this.g = g; }

        public void Open(Market market)
        {
            if (!market.CanSell()) { g.Notice(market.Prompt(), 1.6f); return; }
            this.market = market; g.storeMessage = ""; g.SetMode("groceries");
        }

        public void Buy(int i)
        {
            if (g.mode != "groceries" || market == null || !market.CanSell() || i < 0 || i >= GOODS.Length) return;
            Eat(GOODS[i].key);
        }

        public void Eat(string key)
        {
            int cost = key == "chips" || key == "popcorn" ? 3 : key == "beer" ? 5 : 8;
            string msg;
            if (g.cash < cost) msg = "Insufficient cash";
            else if (key == "cigarettes" && pack > 94) msg = "Pack is full";
            else
            {
                g.cash -= cost;
                if (key == "cigarettes") { pack += 5; msg = pack + " cigarettes  /  6 Equip, left click to smoke"; }
                else
                {
                    int gain = key == "beer" ? 5 : 8;
                    g.health = Mathf.Min(100, g.health + gain);
                    if (key == "beer") { stamina = Mathf.Min(100, stamina + 9); exhausted = exhausted && stamina < 15; }
                    msg = key == "beer" ? "Lager  /  +5 HP, +9 stamina" : key == "chips" ? "Chips  /  +8 HP" : "Hot popcorn  /  +8 HP";
                }
                g.audio.Play("chime", .22f); g.Save();
            }
            g.storeMessage = msg; g.Notice(msg, 2.1f);
        }

        public void Equip()
        {
            if (pack == 0 && !equipped) { g.Notice("Buy cigarettes at 9 Eleven", 1.6f); return; }
            if (equipped) { Stow(); return; }
            g.combat.Choose(0); g.attackDown = g.aimDown = false; equipped = true;
            g.Notice("Cigarettes  /  Left mouse to smoke", 1.8f); g.PosePlayer(); g.Save();
        }

        public void Stow() { equipped = false; puff = 0; }

        public void Smoke()
        {
            if (puff != 0 || !equipped || pack <= 0) return;
            pack -= 1; puff = 2.8f; boost = 18;
            stamina = Mathf.Min(100, stamina + 5); g.Notice("Stamina boost  /  18 seconds", 1.8f); g.Save();
        }

        public bool StaminaStep(bool request, float dt)
        {
            if (stamina <= .05f) exhausted = true;
            if (stamina >= 15) exhausted = false;
            bool sprint = request && !exhausted;
            float rate = sprint ? (boost > 0 ? -4.0f : -7.0f) : (boost > 0 ? 12f : 7f);
            stamina = Mathx.Clamp(stamina + rate * dt, 0, 100);
            return sprint;
        }

        public float Draw
        {
            get
            {
                if (puff == 0) return 0;
                float age = 2.8f - puff;
                return Mathf.Min(1, Mathf.Min(age * 3, Mathf.Max(0, (2.20f - age) * 3)));
            }
        }

        public void Tick(float dt)
        {
            boost = Mathf.Max(0, boost - dt);
            if (g.car != null || g.pier.Riding || g.down != null || g.entry.target != null || g.respawnTime != 0)
            {
                Stow(); StaminaStep(false, dt); return;
            }
            if (puff != 0)
            {
                float old = puff; puff = Mathf.Max(0, puff - dt);
                if (.2f < puff && puff < 1.35f && (int)(old * 7) != (int)(puff * 7))
                {
                    var forward = g.player.node.transform.localRotation * Vector3.forward;
                    float fx = forward.x, fz = forward.z;
                    g.combat.Spark(new Vector3(g.px + fx * .21f, g.py + 1.57f, g.pz + fz * .21f), new Vector3(fx * .27f, .56f, fz * .27f), "c1b8ad", .077f, .72f, "smoke");
                }
                if (puff == 0 && pack == 0) Stow();
            }
        }
    }
}
