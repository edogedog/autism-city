using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>ai_traffic_police.Wanted: witnessed crimes raise a score that maps onto five stars.</summary>
    public sealed class Wanted
    {
        static readonly float[] THRESHOLDS = { 1, 22, 48, 78, 112 };
        static readonly float[] REQUIRE = { 0, 1, 22, 48, 78, 112 };
        static readonly Dictionary<string, float> RATES = new Dictionary<string, float>
        { ["noise"] = 5.5f, ["assault"] = 2.8f, ["theft"] = 5f, ["traffic"] = 7f, ["blast"] = 3f, ["unit"] = 1.4f };

        public float score, quiet; public bool seen;
        public float pending, reportDelay;
        public readonly Dictionary<string, double> eventGates = new Dictionary<string, double>();

        public int Stars { get { int n = 0; foreach (float q in THRESHOLDS) if (score >= q) n++; return n; } }

        public void Crime(float amount) { score = Mathf.Min(138, score + amount); quiet = 0; }

        public void Require(int stars) { score = Mathf.Max(score, REQUIRE[stars]); quiet = 0; }

        public bool Incident(County g, float x, float z, float value, string kind, object subject = null, bool direct = false)
        {
            // Reports are a game-world event. An isolated incident has no ambient dispatcher.
            if (g.clock < (eventGates.TryGetValue(kind, out var gate) ? gate : -1)) return false;
            float height = g.world.Ground(x, z) + 1.22f;
            bool Observes(float ox, float oy, float oz, float eyeY, float limit)
            {
                float ground = oy + eyeY;
                var from = new Vector3(ox, ground, oz); var to = new Vector3(x, height, z);
                float gap = Vector3.Distance(from, to);
                if (gap > limit) return false;
                if (gap < .55f) return true;
                var ray = (to - from) / gap;
                return g.world.Trace(from, ray, gap) >= gap - .32f;
            }
            bool unit = direct;
            if (!unit)
                foreach (var c in g.population.cars)
                    if (c.occupied && c != subject && !c.dead && (c.role == "police" || c.role == "patrol" || c.role == "block") && Observes(c.x, c.y, c.z, 1.24f, 39f)) { unit = true; break; }
            var heli = g.population.heli;
            if (!unit)
                foreach (var p in g.population.peds)
                    if (p != subject && p.role == "officer" && !p.dead && p.ragdoll == null && Observes(p.x, p.y, p.z, 1.56f, 39f)) { unit = true; break; }
            if (!unit && heli != null && !heli.dead) unit = Observes(heli.x, heli.y, heli.z, .5f, 55f);
            if (!unit && (kind == "noise" || kind == "traffic")) return false;
            bool observed = unit;
            if (!observed)
                foreach (var p in g.population.peds)
                    if (p != subject && !p.dead && p.ragdoll == null && p.exitMotion == null && p.role != "guard" && Observes(p.x, p.y, p.z, 1.55f, kind != "blast" ? 22f : 32f)) { observed = true; break; }
            if (!observed) return false;
            eventGates[kind] = g.clock + (RATES.TryGetValue(kind, out var rate) ? rate : 3f);
            if (unit) Crime(value);
            else
            {
                if (pending == 0) reportDelay = 1.55f;
                pending = Mathf.Max(pending, value);
            }
            return true;
        }

        public void Reset() { score = 0; quiet = 0; seen = false; pending = 0; reportDelay = 0; eventGates.Clear(); }

        public void Update(float dt, bool seenNow)
        {
            seen = seenNow;
            if (pending != 0)
            {
                reportDelay -= dt;
                if (reportDelay <= 0) { Crime(pending); pending = 0; }
            }
            if (score == 0) return;
            quiet = seenNow ? 0 : quiet + dt;
            if (quiet > 7.5f) score = Mathf.Max(0, score - dt * (Stars > 1 ? 8.5f : 5.0f));
        }
    }

    /// <summary>ai_traffic_police.AirUnit: the five-star helicopter that circles and fires on the player.</summary>
    public sealed class AirUnit
    {
        readonly County g;
        public float x, z, y = 38, t, hp = 160, nextShot = 3; public bool dead;
        public readonly GameObject node, rotor, tail;

        public AirUnit(County g)
        {
            this.g = g; x = g.pos.x + 76; z = g.pos.y - 67;
            (node, rotor, tail) = Actors.Helicopter(g.renderer.root);
        }

        public void Update(float dt)
        {
            t += dt; float px = g.pos.x, pz = g.pos.y;
            float tx = px + 26 * Mathf.Sin(t * .25f), tz = pz + 26 * Mathf.Cos(t * .25f);
            x = Mathx.Approach(x, tx, dt * 22); z = Mathx.Approach(z, tz, dt * 22);
            float roof = 0;
            foreach (var b in g.world.NearbyBuildings(x, z, 8))
                if (Mathf.Abs(x - b.x) < b.w / 2 + 5 && Mathf.Abs(z - b.z) < b.d / 2 + 5) roof = Mathf.Max(roof, b.h);
            y = Mathx.Approach(y, Mathf.Max(22 + 2 * Mathf.Sin(t), roof + 4), dt * 15);
            node.SetPos(x, y, z); node.SetH(-Mathx.Heading(px - x, pz - z));
            node.SetR(Mathf.Sin(t * .7f) * 5); rotor.SetH(t * 860); tail.SetP(t * 1090);
            nextShot -= dt;
            if (nextShot <= 0)
            {
                g.combat.EnemyShot(new Vector3(x, y + .35f, z), 7, 82);
                nextShot = 1.4f;
            }
        }

        public void Damage(float dmg, bool credit = false)
        {
            hp -= dmg;
            if (hp <= 0 && !dead)
            {
                dead = true; g.combat.Burst(new Vector3(x, y, z), true); node.Remove();
            }
        }
    }
}
