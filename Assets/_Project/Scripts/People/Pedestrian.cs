using UnityEngine;

namespace SundownCounty
{
    /// <summary>ai_traffic_police.Pedestrian: walkers, shop staff, guards, officers and mission characters.</summary>
    public sealed partial class Pedestrian
    {
        // Four outfit families, including extra residents in the three deeper complexion palettes.
        public static readonly int[] RESIDENT_LOOKS = BuildLooks();
        static int[] BuildLooks()
        {
            var l = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 36; i++) l.Add(i);
            l.AddRange(new[] { 5, 6, 10, 14, 15, 23, 24, 28 });
            return l.ToArray();
        }

        public readonly County game;
        public float x, y, z, yaw, phase, panic, hp, fall, downTime, vx, vz, vy, nextShot;
        public string role;
        public bool dead;
        public Vector2 dest, fear, post; public Vector2? streetFrom, streetTo; public bool crossing;
        public bool fighter, fighting, struck, staged, knifeDrawn; public string storyName;
        public float swing, stagger, threatTime, nextSwing; public int swingSide = 1;
        public double bumpAfter;
        public float walkSpeed;
        public int look;
        public Ragdoll ragdoll;
        public bool hostile, resting; public string speech; public double speechStart;
        public float recoverAt, rise; public Vehicle hitCar;
        public (Vector2 from, Vector2 to, float t, float yaw)? exitMotion;
        public float hands;
        // Ordinary walkers get one draw-or-retreat decision per encounter, independent of appearance.
        public bool armed;
        public string response = "";
        public double reactionUntil = -1, handsUntil = -1, freezeUntil = -1, surrenderUntil = -1;
        public bool approached; public double askAfter;
        public Vehicle cruiser;
        public float flank;
        public Vector3? previousFoot;
        public readonly HumanView view;

        public Pedestrian(County g, float x, float z, string role = "walker", int? look = null)
        {
            game = g; this.x = x; this.z = z; this.role = role;
            y = g.world.Ground(x, z); yaw = g.rng.RandRange(360);
            phase = (float)(g.rng.Random() * 6); panic = 0; dead = false;
            hp = role == "guard" || role == "officer" ? 66 : 38;
            nextShot = g.rng.UniformF(1.2, 2.9);
            dest = new Vector2(x, z); fear = new Vector2(x, z);
            post = new Vector2(x, z); fighter = g.population.random.Random() < .5;
            walkSpeed = g.rng.UniformF(1.15, 1.8);
            if (look == null) this.look = role == "walker" || role == "unhoused" ? g.population.appearances.Choice(RESIDENT_LOOKS) : g.rng.RandRange(30);
            else this.look = look.Value;
            armed = role == "walker";
            view = new HumanView(g.renderer.root, this.look, role);
            NewDest();
            view.Pose(x, y, z, yaw, phase, 0, slot: role == "guard" ? 2 : 0);
        }

        public void NewDest() => game.population.paths.Next(this);

        public void Bark(params string[] clips)
        {
            var g = game;
            if (Mathx.Dist(g.pos, new Vector2(x, z)) < 19 && g.clock >= g.subtitleUntil && g.clock >= g.population.nextBark)
            {
                g.Say(this, g.rng.Choice(clips)); g.population.nextBark = g.clock + 2.3;
            }
        }

        public void Flee(float fx, float fz, float duration = 6f, bool gun = false)
        {
            if (dead || role == "cashier" || role == "dealer" || role == "officer" || role == "vendor" || role == "house_rival" || response == "defend" || response == "cower") return;
            bool first = panic < .15f || fighting;
            fighting = false; swing = 0; fear = new Vector2(fx, fz); panic = Mathf.Max(duration, panic);
            if (gun) threatTime = Mathf.Max(threatTime, duration);
            if (first && role != "sunbather" && role != "volley")
            {
                if (!crossing) { streetTo = null; NewDest(); }
                if (gun) Bark("street_help", "street_run");
            }
        }

        public void Threatened()
        {
            var g = game;
            if (dead || ragdoll != null || exitMotion != null || role == "dealer" || role == "cashier" || role == "vendor" || role == "officer" || role == "house_rival") return;
            if (response.Length > 0 && g.clock < reactionUntil)
            {
                reactionUntil = g.clock + 5.2;
                if (response == "flee") { panic = Mathf.Max(panic, 5.2f); threatTime = Mathf.Max(threatTime, 5.2f); }
                return;
            }
            if (role == "sunbather" || role == "volley") { role = "walker"; resting = false; view.rig.SetPos(0, 0, 0); }
            double roll = g.population.random.Random();
            response = armed && roll < .5 ? "defend" : (armed ? (.5 <= roll && roll < .7) : roll < .2) ? "cower" : "flee";
            reactionUntil = g.clock + 5.2; fighting = false; swing = 0; fear = g.pos;
            threatTime = panic = 5.2f; crossing = false; streetTo = null; NewDest();
            string[] clips;
            if (response == "defend") { nextShot = .92f; clips = new[] { "street_angry1", "street_angry2", "street_angry3" }; }
            else if (response == "cower") clips = new[] { "street_mercy", "street_help" };
            else
            {
                hands = Mathf.Max(.25f, hands); handsUntil = g.clock + 2.1; freezeUntil = g.clock + .57;
                clips = new[] { "street_mercy", "street_scream", "street_help" };
            }
            if (response == "defend" || Mathx.Dist(g.pos, new Vector2(x, z)) < 27f)
            {
                g.Say(this, g.rng.Choice(clips)); g.population.nextBark = g.clock + 2.3;
            }
        }

        public void Punched(float dx, float dz)
        {
            stagger = .38f;
            if (role == "cashier" || role == "dealer" || role == "guard" || role == "officer" || role == "vendor" || dead) return;
            if (fighter && threatTime <= 0)
            {
                panic = 0; fighting = true; nextSwing = .42f;
                Bark("street_back", "street_fight");
            }
            else
            {
                panic = 0; Flee(game.pos.x, game.pos.y); Bark("street_hell", "street_help");
            }
        }

        public void Damage(float amount, float dx, float dz, float power = 2, bool credit = false)
        {
            if (dead) return;
            hp -= amount;
            if (role != "guard" && role != "officer" && role != "cashier" && role != "dealer" && role != "vendor" && role != "house_rival") panic = Mathf.Max(panic, 3f);
            vx += dx * power; vz += dz * power;
            if (hp <= 0)
            {
                dead = true; downTime = 0;
                if (credit) game.loot.Drop(this);
                if (ragdoll == null) ragdoll = new Ragdoll(this, dx, dz, power);
                if (role == "guard") game.audio.Play("impact", .24f);
            }
        }

        public void HitByCar(float damage, float dx, float dz, float power, Vehicle car)
        {
            Damage(damage, dx, dz, power, credit: car == game.car); hitCar = car;
            if (ragdoll == null) ragdoll = new Ragdoll(this, dx, dz, power);
            downTime = 0; recoverAt = Mathf.Min(2f, .72f + power * .11f); rise = 0;
        }

        void Speak() { if (speech != null) view.SpeakPose(game.audio.Mouth(speech, (float)(game.clock - speechStart))); }

        public void Update(float dt)
        {
            var g = game; var w = g.world; float px = g.pos.x, pz = g.pos.y;
            if (ragdoll != null)
            {
                downTime += dt; ragdoll.Step(dt); var hips = ragdoll.p[0];
                x = hips.x; z = hips.z; y = Mathf.Max(w.Ground(x, z), hips.y - .70f);
                if (!dead && downTime >= recoverAt)
                {
                    var e = StreetContacts.EscapePoint(g, x, z, y, hitCar); x = e.x; z = e.y;
                    y = w.Ground(x, z); ragdoll.Remove(); ragdoll = null;
                    view.rig.Show(); rise = .32f; vx = vz = 0; panic = 4;
                }
                return;
            }
            if (rise > 0)
            {
                rise = Mathf.Max(0, rise - dt);
                view.Pose(x, y, z, yaw, 0, 0, fall: rise * 2.3f);
                return;
            }
            if (staged) return;
            if (exitMotion != null)
            {
                var (a, b, t0, eyaw) = exitMotion.Value; float t = Mathf.Min(1, t0 + dt / .43f), u = t * t * (3 - 2 * t);
                x = a.x + (b.x - a.x) * u; z = a.y + (b.y - a.y) * u;
                y = w.Ground(x, z); yaw = eyaw - 78 * u;
                view.Pose(x, y - .25f * (1 - u), z, yaw, t * 7, .48f, stagger: .75f);
                exitMotion = t >= 1 ? null : ((Vector2, Vector2, float, float)?)(a, b, t, eyaw);
                return;
            }
            if (role == "cashier" || role == "dealer")
            {
                yaw += Mathx.AngleDiff(Mathx.Heading(px - x, pz - z), yaw) * Mathf.Min(dt * 7f, 1f);
                view.Pose(x, y, z, yaw, (float)g.clock, 0, hands: hands, aim: hostile ? 1 : 0, slot: hostile ? 1 : 0, aimpoint: hostile ? g.BodyPoint : (Vector3?)null);
                Speak();
                view.FadeFlash(dt);
                return;
            }
            if (role == "vendor")
            {
                bool raising = g.clock < surrenderUntil;
                hands = Mathx.Approach(hands, raising ? 1 : 0, dt * (raising ? 7 : 2.6f));
                float ddx = post.x - x, ddz = post.y - z, gap = Mathx.Hypot(ddx, ddz);
                if (gap > .06f)
                {
                    float k = Mathf.Min(1, dt * 1.45f / gap), nx = x + ddx * k, nz = z + ddz * k;
                    if (!w.Wall(nx, nz, .28f, y + .4f)) { x = nx; z = nz; }
                    else if (Mathx.Dist(g.pos, post) > 22) { x = post.x; z = post.y; }
                }
                panic = stagger = 0;
                float bearing = hands > .02f ? Mathx.Heading(px - x, pz - z) : 180f;
                yaw += Mathx.AngleDiff(bearing, yaw) * Mathf.Min(dt * 8f, 1f);
                y = w.Ground(x, z); view.Pose(x, y, z, yaw, (float)g.clock, gap > .3f ? .5f : 0f, hands: hands);
                Speak();
                return;
            }
            if (role == "sunbather" || role == "volley")
            {
                if (panic <= 0 && !fighting && stagger <= 0) return;
                role = "walker"; resting = false; view.rig.SetPos(0, 0, 0); streetTo = null; NewDest();
            }
            panic = Mathf.Max(0, panic - dt); threatTime = Mathf.Max(0, threatTime - dt);
            stagger = Mathf.Max(0, stagger - dt); nextSwing = Mathf.Max(0, nextSwing - dt);
            float aiming = 0; bool shoot = false; float punch = 0; bool boxing = false; float slash = 0;
            float distance = Mathx.Hypot(px - x, pz - z);
            if (response.Length > 0 && g.clock >= reactionUntil)
            {
                response = ""; view.rig.SetPos(0, 0, 0); streetTo = null; NewDest();
            }
            if (role == "officer" && cruiser != null && g.population.units.Returning(this)) return;
            if (role == "officer" && cruiser == null && g.wanted.Stars == 0)
            {
                view.Pose(x, y, z, yaw, phase, 0); return;
            }
            if (response == "cower")
            {
                view.Cower(x, y, z, yaw, (float)g.clock + phase);
                Speak();
                return;
            }
            hands = Mathx.Approach(hands, response == "flee" && g.clock < handsUntil ? 1 : 0, dt * 6f);
            float dx, dz, speed;
            if (role == "officer" || (role == "guard" && threatTime <= 0) || response == "defend")
            {
                dx = px - x; dz = pz - z; aiming = 1; speed = distance > (role == "officer" ? 13 : 21) ? 2.5f : 0f;
                nextShot -= dt;
                if ((role != "officer" || g.wanted.Stars != 0 || cruiser == null) && distance < 48 && nextShot <= 0)
                {
                    shoot = true; nextShot = g.rng.UniformF(1.3, 2.6);
                }
            }
            else if (role == "unhoused" && !fighting && panic <= 0 && response.Length == 0)
            {
                if (distance > 10) approached = false;
                if (distance < 4.7f && g.car == null && !approached && g.clock >= askAfter && g.clock >= g.subtitleUntil)
                {
                    g.Say(this, g.rng.Choice(new[] { "street_change", "street_beer" })); approached = true; askAfter = g.clock + 26;
                }
                if (distance < 6f) { dx = px - x; dz = pz - z; }
                else { var d = Mathx.Direction(yaw); dx = d.x; dz = d.y; }
                speed = 0;
            }
            else if (role == "house_rival" && (g.car != null || g.respawnTime != 0 || distance > 24f))
            {
                dx = post.x - x; dz = post.y - z;
                speed = Mathx.Hypot(dx, dz) > .28f ? 1.8f : 0f; boxing = true;
            }
            else if (role == "house_rival" || (fighting && g.car == null && g.respawnTime == 0 && distance < 6.5f && threatTime <= 0))
            {
                dx = px - x; dz = pz - z;
                if (role == "house_rival" && distance > 1.48f)
                {
                    // Approach from the assigned side so all three can reach the porch.
                    float fl = flank * Mathf.Min(1, (distance - 1.48f) * .65f);
                    float ndx = dx + dz / distance * fl, ndz = dz - dx / distance * fl; dx = ndx; dz = ndz;
                }
                speed = distance > 1.0f ? 2.7f : 0f; boxing = true;
                bool blade = knifeDrawn;
                float duration = blade ? .65f : .43f;
                if (blade && stagger > .12f) swing = 0;
                if (distance < (blade ? 1.67f : 1.52f) && nextSwing <= 0 && stagger <= 0 && swing == 0)
                {
                    swing = duration; struck = false; swingSide *= -1;
                    nextSwing = blade ? g.rng.UniformF(1.40, 1.93) : g.rng.UniformF(.92, 1.45);
                }
                if (swing > 0)
                {
                    swing = Mathf.Max(0, swing - dt); float age = duration - swing;
                    if (blade)
                    {
                        speed *= .22f;
                        if (age < .24f) slash = -Mathf.Sin(Mathf.PI * .5f * age / .24f);
                        else if (age < .40f) slash = -Mathf.Cos(Mathf.PI * (age - .24f) / .16f);
                        else slash = .5f + .5f * Mathf.Cos(Mathf.PI * (age - .40f) / .25f);
                    }
                    else punch = swingSide * Mathf.Sin(Mathf.PI * age / duration);
                    if (age >= (blade ? .34f : .18f) && !struck)
                    {
                        struck = true;
                        if (distance <= (blade ? 1.74f : 1.59f) && Mathf.Abs(y - g.py) < 1f && ShopArt.Unobstructed(w, new Vector3(x, y + 1.2f, z), g.BodyPoint))
                        {
                            g.Hurt(blade ? 9f : 6f); g.audio.Play(blade ? "impact" : "punch", .35f);
                        }
                    }
                }
            }
            else
            {
                if (fighting) { fighting = false; streetTo = null; NewDest(); }
                if (Mathx.Dist(new Vector2(x, z), dest) < .25f) NewDest();
                dx = dest.x - x; dz = dest.y - z;
                speed = panic != 0 ? 4.8f : (crossing ? Mathf.Max(2.6f, walkSpeed) : walkSpeed);
                if (g.population.paths.Waiting(this, g.population.cars)) speed = 0;
                if (g.clock < freezeUntil) { dx = px - x; dz = pz - z; speed = 0; }
            }
            speed *= Mathf.Max(0, 1 - stagger * 3f);
            float length = Mathx.Hypot(dx, dz);
            if (length > .001f)
            {
                dx /= length; dz /= length;
                yaw += Mathx.AngleDiff(Mathx.Heading(dx, dz), yaw) * Mathf.Min(1, dt * 9);
            }
            float move = Mathf.Min(speed * dt, length); vx *= Mathf.Exp(-8 * dt); vz *= Mathf.Exp(-8 * dt);
            float mx = x + dx * move + vx * dt, mz = z + dz * move + vz * dt;
            if (boxing && g.population.paths.InUnmarkedLane(mx, mz) && !g.population.paths.InUnmarkedLane(x, z)) { mx = x; mz = z; speed = 0; }
            if (!w.Wall(mx, mz, .30f, y + .44f) && !w.Water(mx, mz)) { x = mx; z = mz; }
            else if (aiming == 0) { streetTo = null; NewDest(); }
            y = w.Ground(x, z); phase += dt * speed * 3.2f;
            bool sidearm = response == "defend" || role == "officer";
            view.Pose(x, y, z, yaw, phase, Mathf.Min(1, speed * .60f), aim: aiming,
                      slot: aiming != 0 ? (sidearm ? 1 : 2) : 0, aimpoint: aiming != 0 ? g.BodyPoint : (Vector3?)null,
                      stagger: Mathf.Min(1f, stagger * 3f), punch: punch, boxing: boxing, hands: hands, cant: response == "defend" ? 56f : 0f,
                      knife: knifeDrawn, slash: slash);
            Speak();
            if (aiming != 0)
            {
                view.FadeFlash(dt);
                if (shoot) g.combat.EnemyShot(view.MuzzleWorld(), 5, 48, view, sidearm ? "pistol" : "rifle");
            }
        }
    }
}
