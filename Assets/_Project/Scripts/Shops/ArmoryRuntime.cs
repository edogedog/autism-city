using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>armory.Armory (runtime half): the Gulf Arms dealer, greetings, warnings and the counter.</summary>
    public sealed partial class Armory
    {
        readonly County g;
        public Pedestrian dealer; public bool angry;
        float windup, fireDelay, away, vacant;
        bool entered; double greetAt; string lastGreeting, lastWarning;

        public Armory(County g)
        {
            this.g = g;
            Spawn();
        }

        string Line(string[] clips, string previous)
        {
            var options = new List<string>();
            foreach (var c in clips) if (c != previous) options.Add(c);
            return g.rng.Choice(options);
        }

        void Spawn()
        {
            dealer = g.population.Ped(DEALER.x, DEALER.y, "dealer", 2);
            dealer.yaw = 90; dealer.hp = 78; dealer.hostile = false;
        }

        public void Reset()
        {
            var p = dealer;
            if (p.ragdoll != null) p.ragdoll.Remove();
            p.view.node.Remove(); g.population.peds.Remove(p);
            angry = false; windup = fireDelay = away = vacant = 0;
            Spawn();
        }

        public bool Inside() { var p = g.pos; return X - 9.7f < p.x && p.x < X + 10.6f && Mathf.Abs(p.y - Z) < 6.54f; }

        public bool AtCounter() { var p = g.pos; return Inside() && g.car == null && X - 4.1f < p.x && p.x < X + .7f && Mathf.Abs(p.y - Z) < 3.7f; }

        public void Open()
        {
            if (dealer.dead || dealer.ragdoll != null) { g.Notice("Counter unattended", 1.6f); return; }
            if (angry) { g.Notice("Dealer refuses service", 1.6f); return; }
            g.storeMessage = ""; g.SetMode("shop");
        }

        public void Warn()
        {
            angry = dealer.hostile = true; away = 0;
            lastWarning = Line(VoiceLines.WARNINGS, lastWarning);
            windup = g.Say(dealer, lastWarning) + .18f; fireDelay = 0;
            g.MakePrompt();
        }

        public void ReactToAim()
        {
            if (!angry && ShopArt.AimedAt(g, dealer, 18f)) Warn();
        }

        public void Tick(float dt)
        {
            var p = dealer; float distance = Dist(g.pos, DEALER);
            if (p.dead)
            {
                vacant += dt;
                if (distance > 55 && vacant > 45)
                {
                    if (p.ragdoll != null) p.ragdoll.Remove();
                    p.view.node.Remove(); g.population.peds.Remove(p); angry = false; vacant = 0; Spawn();
                }
                return;
            }
            if (p.ragdoll != null) return;
            if (!angry && distance < 19)
            {
                if (p.hp < 78 && distance < 17) Warn();
                else ReactToAim();
            }
            bool inside = Inside() && g.car == null;
            if (inside && !entered && !angry && g.clock >= greetAt)
            {
                lastGreeting = Line(VoiceLines.GREETINGS, lastGreeting);
                g.Say(p, lastGreeting); greetAt = g.clock + 6;
            }
            entered = inside;
            if (!angry) return;
            bool visible = distance < 20 && g.Sight(new Vector3(p.x, p.y + 1.58f, p.z), 22);
            away = visible ? 0 : away + dt;
            if (away > 8) { angry = p.hostile = false; windup = 0; p.hp = 78; return; }
            windup = Mathf.Max(0, windup - dt); fireDelay -= dt;
            if (visible && windup <= 0 && fireDelay <= 0 && p.view.slot == 1)
            {
                g.combat.EnemyShot(p.view.MuzzleWorld(), 10, 23, p.view, "pistol"); fireDelay = .77f;
            }
        }
    }
}
