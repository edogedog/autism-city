using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>fuentes_encounter.py: play the doorway encounter with the same dog and residents used in live combat.
    /// Owner adjustments: the encounter plays at the alley door of Club La Cueva (the bungalow's door-local choreography is
    /// kept, see Sites.Club); every bite draws blood; the crew shout once Chispa is through; Nico throws one green bottle
    /// instead of drawing a knife; five seconds after the crew come out a masked shotgunner with twice their health kicks
    /// open the fire exit, walks up and fires, and drops his shotgun when he dies.</summary>
    public sealed class FuentesEncounter
    {
        static Vector2 Spot(float x, float z) => Sites.Club(x, z);

        static readonly (string name, int look, float x, float z, float flank)[] CREW =
        {
            ("Rafa", 4, -.54f, 1.49f, -1.23f), ("Nico", 12, .93f, 2.77f, 1.35f), ("Tomás", 19, -.62f, 3.98f, .12f),
        };
        /// <summary>The crew member who carries a bottle instead of a knife.</summary>
        public const int THROWER = 1;
        public const float GUNNER_DELAY = 5f, GUNNER_HP = 84f, BOTTLE_DAMAGE = 15f;
        // Right-wrist targets of the throw, local to the thrower's body (facing +Z).
        static readonly Vector3 HOLD = new Vector3(.27f, 1.04f, .2f), WIND = new Vector3(.30f, 1.66f, -.17f),
                                RELEASE = new Vector3(.19f, 1.47f, .5f), FOLLOW = new Vector3(.15f, .98f, .42f);
        const float WINDUP = .5f, RELEASE_AT = .6f, RECOVER = .95f;
        static readonly string[] REDS = { "8a1c1c", "6e1414", "a32424" }, GREENS = { "3f7a52", "2f6845", "6fa37a", "dfe8d2" };

        readonly County g; readonly MissionDog dog; readonly List<Pedestrian> rivals;
        public string phase = "threshold"; public float age; int index; float reaction;
        int backRoute; readonly int[] exits = new int[CREW.Length];
        public bool watching; readonly Vector2 startPos; readonly FuentesDoor door;
        // Owner additions. A separate generator keeps the county's own random sequence identical to the original.
        readonly PyRandom spray = new PyRandom(2828);
        readonly List<GameObject> stains = new List<GameObject>();
        float sinceEmerge = -1;
        GameObject bottle; Vector3 bottlePos, bottleVel, spinAxis; float throwClock = -1, bottleAge; bool throwReady, thrown, flying;
        public Pedestrian gunner; public bool reinforced; int gunnerStep; float gunnerClock, nextBlast, kick, gunnerAim, advanced;
        public ShotgunPickup pickup;

        public FuentesEncounter(County game, MissionDog dog, List<Pedestrian> rivals)
        {
            g = game; this.dog = dog; this.rivals = rivals;
            watching = !(game.aimDown || game.attackDown);
            startPos = game.pos;
            door = game.city.fuentesDoor;
            door.pending = false; door.Open(0); door.OpenFire(0);
            for (int i = 0; i < CREW.Length; i++)
            {
                var (name, look, x, z, flank) = CREW[i];
                var at = Spot(x, z);
                var p = game.population.Ped(at.x, at.y, "house_rival", look);
                p.storyName = name; p.hp = 42; p.fighter = true; p.flank = flank; p.yaw = 151 + i * 26 + Sites.CLUB_TURN;
                p.staged = true; p.post = Spot(flank, -2.36f); p.nextSwing = .75f + .38f * i;
                rivals.Add(p);
            }
            dog.released = true; dog.trail.Clear(); dog.Bark("dog_warning", .77f, 1.06f);
        }

        public (Vector3 eye, Vector3 dest, float lens)? Camera()
        {
            if (!watching || phase == "fight") return null;
            var d = dog;
            if (g.car != null || g.down != null || g.respawnTime != 0 || g.aimDown || g.attackDown || Dist(g.pos, startPos) > .45f)
            {
                watching = false;
                return null;
            }
            var local = Sites.ClubLocal(d.x, d.z);
            if (phase == "emerge")
            {
                if (age > 1.45f)
                {
                    watching = false;
                    return null;
                }
                return (Sites.Club3(-2.27f, 1.11f, -3.78f), Sites.Club3(-.16f, 1.16f, .14f), 57);
            }
            if (phase == "threshold" || phase == "opening" || (phase == "charge" && local.y < .36f))
                return (Sites.Club3(2.29f, 1.18f, -3.45f), Sites.Club3(local.x, .71f, Mathf.Max(local.y, -.69f)), 65);
            // A low reverse angle keeps the dog and the residents' reactions in one frame.
            var target = Sites.Club3(local.x * .52f, .86f + .22f * d.lift, local.y * .60f + 2.78f * .40f);
            return (Sites.Club3(2.62f, 1.05f, .62f + Mathx.Clamp(local.y - 2, 0, 2) * .19f), target, 72);
        }

        void PhaseTo(string next)
        {
            phase = next; age = 0;
            if (next == "emerge") sinceEmerge = 0;
        }

        void IdleCast(float dt)
        {
            for (int i = 0; i < CREW.Length && i < rivals.Count; i++)
            {
                var p = rivals[i];
                if (p.dead || p.ragdoll != null || !p.staged) continue;
                p.yaw += AngleDiff(Heading(dog.x - p.x, dog.z - p.z), p.yaw) * Mathf.Min(1, dt * 6.5f);
                p.stagger = Mathf.Max(0, p.stagger - dt);
                float nx = p.x + p.vx * dt, nz = p.z + p.vz * dt;
                if (!g.world.Wall(nx, nz, .30f, p.y + .5f)) { p.x = nx; p.z = nz; }
                float decay = (float)Math.Exp(-dt * 5.4);
                p.vx *= decay; p.vz *= decay;
                p.view.Pose(p.x, p.y, p.z, p.yaw, (float)g.clock, 0, stagger: Mathf.Min(1, p.stagger * 2.7f), hands: phase == "escape" ? .48f : 0,
                            wrist: i == THROWER ? HOLD : (Vector3?)null);
                if (i == THROWER) HoldBottle(p);
            }
        }

        void Charge(float dt)
        {
            var d = dog;
            if (index >= CREW.Length)
            {
                g.missions.instruction = "Chispa is heading for the back room.";
                Shout();
                PhaseTo("escape"); return;
            }
            var p = rivals[index];
            if (p.dead || p.ragdoll != null)
            {
                d.lift = 0; index += 1; reaction = 0; return;
            }
            if (reaction > 0)
            {
                reaction = Mathf.Max(0, reaction - dt);
                d.lift = .38f * Mathf.Sin(Mathf.PI * reaction / .35f);
                d.WalkTo(new Vector2(p.x, p.z), dt, .46f, 1.35f);
                if (reaction == 0) index += 1;
                return;
            }
            float gap = Dist(new Vector2(d.x, d.z), new Vector2(p.x, p.z));
            d.lift = .28f * Mathx.Clamp((1.22f - gap) / .78f, 0, 1);
            d.WalkTo(new Vector2(p.x, p.z), dt, .44f, 4.35f);
            float dx = p.x - d.x, dz = p.z - d.z; gap = Hypot(dx, dz);
            if (gap < .56f)
            {
                d.yaw = Heading(dx, dz);
                p.Damage(6, dx / Mathf.Max(.05f, gap), dz / Mathf.Max(.05f, gap), 2.85f);
                p.stagger = .69f;
                reaction = .35f;
                d.Bark("dog_warning", new[] { .79f, .71f, .67f }[index], new[] { .98f, 1.11f, .94f }[index]);
                Blood(p, dx / Mathf.Max(.05f, gap), dz / Mathf.Max(.05f, gap));
            }
        }

        /// <summary>The first crew member still standing yells the recorded line.</summary>
        void Shout()
        {
            for (int i = 0; i < CREW.Length && i < rivals.Count; i++)
                if (!rivals[i].dead) { g.Say(rivals[i], "cartel_dog"); return; }
        }

        void Emerge(float dt)
        {
            for (int i = 0; i < CREW.Length && i < rivals.Count; i++)
            {
                var p = rivals[i];
                bool bottleMan = i == THROWER;
                if (p.dead || p.ragdoll != null || !p.staged || age < i * .54f || (bottleMan && throwReady)) continue;
                if (!bottleMan) p.knifeDrawn = true;
                float lane = new[] { -.25f, .25f, .04f }[i];
                var goals = new[] { Spot(lane, 1.10f), Spot(lane, -.62f), p.post };
                var goal = goals[exits[i]];
                float dx = goal.x - p.x, dz = goal.y - p.z;
                float gap = Hypot(dx, dz), step = Mathf.Min(gap, dt * 3.1f);
                if (gap > .015f)
                {
                    float nx = p.x + dx / gap * step, nz = p.z + dz / gap * step;
                    if (!g.world.Wall(nx, nz, .24f, p.y + .46f)) { p.x = nx; p.z = nz; }
                    p.yaw += AngleDiff(Heading(dx, dz), p.yaw) * Mathf.Min(1, dt * 12);
                }
                p.phase += dt * 8.6f;
                if (bottleMan)
                {
                    p.view.Pose(p.x, p.y, p.z, p.yaw, p.phase, .78f, wrist: HOLD); HoldBottle(p);
                }
                else p.view.Pose(p.x, p.y, p.z, p.yaw, p.phase, .78f, knife: true);
                if (gap < .12f)
                {
                    exits[i] += 1;
                    if (exits[i] == goals.Length)
                    {
                        if (bottleMan) throwReady = true;
                        else { p.staged = false; p.fighting = true; }
                    }
                }
            }
            bool done = true;
            for (int i = 0; i < CREW.Length && i < rivals.Count; i++)
            {
                var p = rivals[i];
                if (!(p.dead || !p.staged || (i == THROWER && throwReady))) { done = false; break; }
            }
            if (done) PhaseTo("fight");
        }

        public void Tick(float dt)
        {
            age += dt; var d = dog;
            Specials(dt);
            if (phase == "fight") return;
            if (phase == "emerge") { Emerge(dt); return; }
            IdleCast(dt);
            if (phase == "threshold")
            {
                var goal = Spot(.10f, -.43f);
                d.WalkTo(goal, dt, .035f, 3.95f);
                if (Dist(new Vector2(d.x, d.z), goal) < .09f)
                {
                    g.audio.Play("impact", .56f, .73f);
                    PhaseTo("opening");
                }
            }
            else if (phase == "opening")
            {
                float u = Mathf.Min(1, age / .33f);
                door.Open(1 - (1 - u) * (1 - u));
                d.lift = .22f * Mathf.Sin(Mathf.PI * u); d.WalkTo(Spot(.08f, .38f), dt, .06f, 2.6f);
                if (u >= 1)
                {
                    g.missions.instruction = "Chispa is inside La Cueva's back room.";
                    d.lift = 0; PhaseTo("charge");
                }
            }
            else if (phase == "charge") Charge(dt);
            else if (phase == "escape")
            {
                var route = new[] { Spot(.54f, 5.32f), Spot(1.05f, 5.71f), Spot(3.20f, 5.81f) };
                var goal = route[backRoute]; d.lift = 0; d.WalkTo(goal, dt, .04f, 5.8f);
                if (Dist(new Vector2(d.x, d.z), goal) < .095f)
                {
                    backRoute += 1;
                    if (backRoute == route.Length)
                    {
                        d.Bark("dog_warning", .31f, .91f); d.Disappear();
                        PhaseTo("emerge");
                        g.missions.instruction = "Rafa and Tomás have knives. Nico is holding a bottle.";
                    }
                }
            }
        }

        /// <summary>Everything that keeps running after the crew are loose: the throw, the bottle, the shotgunner.</summary>
        void Specials(float dt)
        {
            if (sinceEmerge >= 0) sinceEmerge += dt;
            Thrower(dt);
            Flight(dt);
            if (!reinforced && sinceEmerge >= GUNNER_DELAY) SpawnGunner();
            if (gunner != null) Gunner(dt);
            pickup?.Tick(dt);
        }

        /// <summary>After the fight is won the dropped shotgun and a bottle still in the air keep updating.</summary>
        public void Linger(float dt)
        {
            Flight(dt);
            if (gunner != null && gunner.dead && pickup == null) pickup = new ShotgunPickup(g, new Vector2(gunner.x, gunner.z), gunner.yaw);
            pickup?.Tick(dt);
        }

        // ---- blood ----

        void Blood(Pedestrian p, float nx, float nz)
        {
            var at = new Vector3(p.x, p.y + .95f + spray.UniformF(-.15, .25), p.z);
            for (int k = 0; k < 12; k++)
            {
                var v = new Vector3(nx * spray.UniformF(.4, 2.3) + spray.UniformF(-1.1, 1.1), spray.UniformF(.5, 2.9), nz * spray.UniformF(.4, 2.3) + spray.UniformF(-1.1, 1.1));
                g.combat.Spark(at, v, REDS[k % 3], spray.UniformF(.03, .065), spray.UniformF(.4, .8), "paint");
            }
            float reach = spray.UniformF(.15, .45);
            Splat(p.x + nx * reach, p.z + nz * reach, spray.UniformF(.16, .30));
            if (spray.Random() < .65) { reach += spray.UniformF(.35, .7); Splat(p.x + nx * reach, p.z + nz * reach, spray.UniformF(.07, .13)); }
        }

        float StainHeight(float x, float z)
        {
            // The back room floor sits a little higher than the alley asphalt.
            float floor = Sites.ClubLocal(x, z).y > .05f ? .142f : .134f;
            return Mathf.Max(g.world.Ground(x, z), floor) + .006f + .0007f * (stains.Count % 12);
        }

        void Splat(float x, float z, float radius)
        {
            var m = new Batch(); float y = StainHeight(x, z);
            int n = 11; var rim = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                double a = k * Math.PI * 2 / n; float r = radius * spray.UniformF(.62, 1.18);
                rim[k] = new Vector3(x + r * (float)Math.Sin(a), y, z + r * (float)Math.Cos(a));
            }
            var c = new Vector3(x, y, z);
            for (int k = 0; k < n; k++)
            {
                var a = rim[k]; var b = rim[(k + 1) % n];
                m.Quad(c, b, a, c, k % 3 == 0 ? (Tint)"5c0f0f" : (Tint)"6b1212", Mat.PAINT, null, Vector3.up);
            }
            for (int k = 0; k < 6; k++)
            {
                double a = spray.Uniform(0, Math.PI * 2); float r = radius * spray.UniformF(1.15, 2.1), s = radius * spray.UniformF(.08, .18);
                float dx = x + r * (float)Math.Sin(a), dz = z + r * (float)Math.Cos(a);
                m.Quad(new Vector3(dx - s, y, dz), new Vector3(dx, y, dz + s), new Vector3(dx + s, y, dz), new Vector3(dx, y, dz - s), "641111", Mat.PAINT, null, Vector3.up);
            }
            stains.Add(Door28Sets.Attach(m, g.renderer.root.gameObject, "blood on the floor"));
        }

        void Litter(Vector3 at, float radius)
        {
            var m = new Batch(); float y = StainHeight(at.x, at.z);
            for (int k = 0; k < 16; k++)
            {
                double a = spray.Uniform(0, Math.PI * 2); float r = radius * Mathf.Sqrt(spray.UniformF(0, 1)), s = spray.UniformF(.012, .035);
                float x = at.x + r * (float)Math.Sin(a), z = at.z + r * (float)Math.Cos(a);
                m.Quad(new Vector3(x - s, y, z - s * .4f), new Vector3(x + s * .3f, y, z + s), new Vector3(x + s, y, z - s * .2f), new Vector3(x - s, y, z - s * .4f),
                       GREENS[k % GREENS.Length], Mat.GLASS, null, Vector3.up);
            }
            m.Flat(at.x, y - .001f, at.z, radius * 1.1f, radius * .8f, "6d5a2c");
            stains.Add(Door28Sets.Attach(m, g.renderer.root.gameObject, "broken bottle"));
        }

        // ---- the bottle ----

        void HoldBottle(Pedestrian p)
        {
            if (thrown || p.view.articulated == null) return;
            var palm = p.view.articulated[1].palm;
            if (bottle == null)
            {
                bottle = Actors.Shared("green beer bottle#crew", () => { var m = new Batch(); Don.Bottle(m); return m; }).CopyTo(palm);
                bottle.SetLayerRecursive(p.view.node.layer);
            }
            // Held by the neck with the body pointing along the forearm, ready to swing or throw.
            bottle.SetPos(0, -.01f, .17f); bottle.SetHpr(0, 90, 0);
        }

        void Thrower(float dt)
        {
            if (!throwReady || rivals.Count <= THROWER) return;
            var p = rivals[THROWER];
            if (p.dead || p.ragdoll != null || !p.staged) return;
            var target = g.BodyPoint;
            float dx = target.x - p.x, dz = target.z - p.z, distance = Hypot(dx, dz);
            p.yaw += AngleDiff(Heading(dx, dz), p.yaw) * Mathf.Min(1, dt * 8);
            p.stagger = Mathf.Max(0, p.stagger - dt);
            if (throwClock < 0 && g.respawnTime == 0 && distance < 22 && ShopArt.Unobstructed(g.world, new Vector3(p.x, p.y + 1.5f, p.z), target))
                throwClock = 0;
            var wrist = HOLD; float twist = 0;
            if (throwClock >= 0)
            {
                throwClock += dt; float t = throwClock;
                if (t < WINDUP)
                {
                    float u = DoorScene.Ease(0, WINDUP, t); wrist = Vector3.Lerp(HOLD, WIND, u); twist = 24 * u;
                }
                else if (t < RELEASE_AT)
                {
                    float u = (t - WINDUP) / (RELEASE_AT - WINDUP); wrist = Vector3.Lerp(WIND, RELEASE, u); twist = 24 - 46 * u;
                }
                else
                {
                    float u = DoorScene.Ease(RELEASE_AT, RECOVER, t); wrist = Vector3.Lerp(RELEASE, FOLLOW, u); twist = -22 * (1 - u);
                }
            }
            p.view.Pose(p.x, p.y, p.z, p.yaw, p.phase, 0, stagger: Mathf.Min(1, p.stagger * 2.7f), wrist: wrist);
            // Positive twist draws the throwing shoulder back.
            p.view.rig.SetH(-twist);
            if (!thrown)
            {
                HoldBottle(p);
                if (throwClock >= RELEASE_AT - .03f) Release(p);
            }
            if (throwClock >= RECOVER)
            {
                // One bottle only; afterwards he comes in with his fists.
                p.staged = false; p.fighting = true; p.knifeDrawn = false; p.nextSwing = .45f;
            }
        }

        void Release(Pedestrian p)
        {
            thrown = true; flying = true; bottleAge = 0;
            if (bottle == null)
            {
                bottle = Actors.Shared("green beer bottle#crew", () => { var m = new Batch(); Don.Bottle(m); return m; }).CopyTo(g.renderer.root);
                bottle.transform.position = new Vector3(p.x, p.y + 1.55f, p.z);
            }
            bottle.transform.SetParent(g.renderer.root, true);
            bottlePos = bottle.transform.position;
            // Aimed at where the player is at the moment of release, with no lead: moving sideways dodges it.
            var target = g.BodyPoint;
            var flat = new Vector2(target.x - bottlePos.x, target.z - bottlePos.z);
            float time = Mathf.Max(.22f, flat.magnitude / 11f);
            bottleVel = new Vector3(flat.x / time, (target.y - bottlePos.y) / time + .5f * 9.8f * time, flat.y / time);
            spinAxis = Vector3.Cross(Vector3.up, new Vector3(flat.x, 0, flat.y));
            spinAxis = spinAxis.sqrMagnitude > 1e-6f ? spinAxis.normalized : Vector3.right;
            g.audio.Play("punch", .16f, 1.7f);
        }

        bool StrikesPlayer(Vector3 at)
        {
            if (g.car != null)
            {
                var c = g.car;
                return Vector3.Distance(at, new Vector3(c.x, c.y + .9f, c.z)) < 1.5f;
            }
            // A capsule from the hips to the top of the head.
            float y = Mathf.Clamp(at.y, g.py + .45f, g.py + 1.72f);
            return Vector3.Distance(at, new Vector3(g.px, y, g.pz)) < .42f;
        }

        void Flight(float dt)
        {
            if (!flying) return;
            bottleAge += dt;
            const int STEPS = 3; float h = dt / STEPS;
            for (int s = 0; s < STEPS; s++)
            {
                bottleVel.y -= 9.8f * h;
                var next = bottlePos + bottleVel * h;
                if (g.respawnTime <= 0 && StrikesPlayer(next)) { Shatter(next, true); return; }
                float ground = g.world.Ground(next.x, next.z) + .14f;
                if (next.y <= ground) { next.y = ground; Shatter(next, false); return; }
                if (g.world.Wall(next.x, next.z, .04f, next.y)) { Shatter(bottlePos, false); return; }
                bottlePos = next;
            }
            if (bottleAge > 3f) { Shatter(bottlePos, false); return; }
            bottle.transform.position = bottlePos;
            bottle.transform.rotation = Quaternion.AngleAxis(bottleAge * 880f, spinAxis);
        }

        void Shatter(Vector3 at, bool struck)
        {
            flying = false;
            if (bottle != null) { bottle.Remove(); bottle = null; }
            if (struck)
            {
                if (g.car != null) g.car.Damage(4);
                else g.Hurt(BOTTLE_DAMAGE);
            }
            g.audio.Play("glass_break", Mathx.Clamp(.95f - Vector3.Distance(at, g.BodyPoint) * .025f, .3f, .95f), spray.UniformF(.94, 1.08));
            for (int k = 0; k < 15; k++)
            {
                var v = new Vector3(spray.UniformF(-2.4, 2.4), spray.UniformF(.6, 3.3), spray.UniformF(-2.4, 2.4));
                g.combat.Spark(at, v, GREENS[k % GREENS.Length], spray.UniformF(.018, .042), spray.UniformF(.35, .7), "paint");
            }
            for (int k = 0; k < 5; k++)
                g.combat.Spark(at, new Vector3(spray.UniformF(-1.5, 1.5), spray.UniformF(.4, 2.1), spray.UniformF(-1.5, 1.5)), "d9b45c", spray.UniformF(.03, .05), .42f, "paint");
            float gx = struck ? g.pos.x + spray.UniformF(-.3, .3) : at.x, gz = struck ? g.pos.y + spray.UniformF(-.3, .3) : at.z;
            Litter(new Vector3(gx, 0, gz), .42f);
        }

        // ---- the masked shotgunner ----

        void SpawnGunner()
        {
            reinforced = true;
            var at = Sites.FIRE_DOOR;
            gunner = g.population.Ped(at.x, at.y, "house_rival", PeopleDetail.MASKED);
            gunner.storyName = "Masked shooter"; gunner.hp = GUNNER_HP; gunner.fighter = true; gunner.staged = true;
            gunner.yaw = 90; gunner.post = Sites.FIRE_STEP; gunner.x = at.x; gunner.z = at.y; gunner.y = g.world.Ground(at.x, at.y);
            rivals.Add(gunner);
            gunnerStep = 0; gunnerClock = 0; nextBlast = .5f; advanced = 0;
            g.audio.Play("impact", .74f, .56f);
            g.Notice("La Cueva fire exit  /  shotgun!", 2.2f);
        }

        bool Stride(Pedestrian p, float dx, float dz, float speed, float dt)
        {
            float length = Hypot(dx, dz);
            if (length < .001f || speed <= 0) return false;
            float nx = p.x + dx / length * speed * dt, nz = p.z + dz / length * speed * dt;
            if (g.world.Wall(nx, nz, .30f, p.y + .44f)) return false;
            p.x = nx; p.z = nz; p.y = g.world.Ground(nx, nz);
            return true;
        }

        void Gunner(float dt)
        {
            var p = gunner;
            if (p.dead || p.ragdoll != null)
            {
                if (p.dead && pickup == null) pickup = new ShotgunPickup(g, new Vector2(p.x, p.z), p.yaw);
                return;
            }
            gunnerClock += dt; kick = Mathf.Max(0, kick - dt * 4.5f);
            p.stagger = Mathf.Max(0, p.stagger - dt);
            p.view.FadeFlash(dt);
            var body = g.BodyPoint; float dx = body.x - p.x, dz = body.z - p.z, distance = Hypot(dx, dz);
            float speed = 0, aimGoal = 1, facing = Heading(dx, dz);
            if (gunnerStep == 0)
            {
                // The fire exit bangs open and he strides out of the recess onto the alley.
                door.OpenFire(DoorScene.Ease(0, .3f, gunnerClock));
                var a = Sites.FIRE_DOOR; var b = Sites.FIRE_STEP;
                float u = DoorScene.Ease(.2f, 1f, gunnerClock);
                p.x = Mathf.Lerp(a.x, b.x, u); p.z = Mathf.Lerp(a.y, b.y, u); p.y = g.world.Ground(p.x, p.z);
                speed = gunnerClock > .2f && u < 1 ? 2.6f : 0;
                facing = u < .7f ? Heading(b.x - a.x, b.y - a.y) : facing; aimGoal = .35f;
                if (gunnerClock >= 1f) { gunnerStep = 1; gunnerClock = 0; }
            }
            else if (gunnerStep == 1)
            {
                // A few paces toward the player with the gun coming up, then he plants his feet.
                if (distance > 6f && advanced < 2.5f && Stride(p, dx, dz, 2.3f, dt)) { speed = 2.3f; advanced += 2.3f * dt; }
                aimGoal = .8f;
                if (advanced >= 2.5f || distance <= 6f || gunnerClock > 1.4f) { gunnerStep = 2; gunnerClock = 0; nextBlast = .5f; }
            }
            else
            {
                bool sight = g.respawnTime <= 0 && g.Sight(new Vector3(p.x, p.y + 1.45f, p.z), 30f);
                bool hold = g.car != null || distance > 30f;
                if (!hold && (!sight || distance > 14f) && Stride(p, dx, dz, 2.4f, dt)) { speed = 2.4f; aimGoal = .6f; }
                nextBlast -= dt;
                bool inRange = sight && distance < (g.car != null ? 20f : 30f);
                if (nextBlast <= 0 && inRange && p.stagger <= .1f)
                {
                    Blast(p, distance);
                    nextBlast = spray.UniformF(1.6, 2.2);
                }
                else if (nextBlast <= 0) nextBlast = .25f;
            }
            p.yaw += AngleDiff(facing, p.yaw) * Mathf.Min(1, dt * 9);
            gunnerAim = Approach(gunnerAim, aimGoal, dt * 4);
            p.phase += dt * speed * 3.2f;
            p.view.Pose(p.x, p.y, p.z, p.yaw, p.phase, Mathf.Min(1, speed * .6f), aim: gunnerAim, slot: 4, kick: kick,
                        aimpoint: gunnerAim > .5f ? body : (Vector3?)null, stagger: Mathf.Min(1f, p.stagger * 3f));
        }

        void Blast(Pedestrian p, float distance)
        {
            var start = p.view.MuzzleWorld();
            p.view.FlashShot(spray.RandRange(360), 1.45f);
            g.audio.Play("shotgun", .95f, .9f);
            g.population.GunNoise(start.x, start.z, true);
            g.shake = Mathf.Max(g.shake, Mathx.Clamp(.36f - distance * .012f, .08f, .3f));
            kick = 1;
            var body = g.BodyPoint;
            bool hit = spray.Random() < Mathf.Max(.25f, .85f - distance * .03f);
            for (int k = 0; k < 3; k++)
            {
                float off = hit ? .25f : 1.5f;
                var end = body + new Vector3(spray.UniformF(-off, off), spray.UniformF(-off * .6f, off * .6f), spray.UniformF(-off, off));
                g.combat.Tracer(start, end, "ffb48a", .022f);
            }
            if (hit)
            {
                float damage = Mathf.Lerp(20f, 6f, Mathf.InverseLerp(6f, 20f, distance));
                if (g.car != null) g.car.Damage(damage * .76f);
                else g.Hurt(damage);
            }
        }

        /// <summary>Removes the stains, the flying bottle and an untaken shotgun when the contract closes.</summary>
        public void Dispose()
        {
            foreach (var s in stains) if (s) s.Remove();
            stains.Clear();
            if (bottle != null) { bottle.Remove(); bottle = null; }
            flying = false;
            pickup?.Remove();
        }
    }

    /// <summary>The masked shooter's pump shotgun where he fell. Walking over it adds the shotgun and twelve shells.</summary>
    public sealed class ShotgunPickup
    {
        readonly County g; readonly GameObject node; readonly Vector2 at; readonly float yaw; float age;
        public bool taken;

        public ShotgunPickup(County g, Vector2 near, float yaw)
        {
            this.g = g; this.yaw = yaw;
            // Clear of the body so the gun can be seen and reached.
            var side = Mathx.Direction(yaw + 90);
            at = new Vector2(near.x + side.x * .55f, near.y + side.y * .55f);
            if (g.world.Wall(at.x, at.y, .2f, .3f)) at = near;
            node = Geo.Node("dropped pump shotgun", g.renderer.root);
            var (body, moving) = Actors.HandItem(4);
            var gun = body.CopyTo(node);
            if (moving) moving.CopyTo(gun);
            Place(1);
        }

        void Place(float drop)
        {
            float floor = Mathf.Abs(at.x - Sites.HOUSE_LOT.x) < 22 && at.y > 10.75f && at.y < 53 ? .134f : .03f;
            node.SetPos(at.x, g.world.Ground(at.x, at.y) + floor + .055f + .95f * drop, at.y);
            node.SetHpr(-yaw + 35, 0, 90 - 70 * drop);
        }

        public void Tick(float dt)
        {
            if (taken) return;
            age += dt;
            float fall = Mathf.Max(0, 1 - age / .38f); Place(fall * fall);
            if (g.car == null && g.down == null && g.respawnTime <= 0 && Mathx.Dist(g.pos, at) < 1.3f && Mathf.Abs(g.py - g.world.Ground(at.x, at.y)) < 1.2f)
            {
                taken = true; node.Remove();
                bool had = g.ownsShotgun;
                g.ownsShotgun = true;
                g.combat.ammo[4] = Math.Min(Combat.MAX_AMMO[4], g.combat.ammo[4] + 12);
                g.audio.Play("chime", .4f, 1.2f);
                g.Notice(had ? "Shotgun shells  +12" : "Pump shotgun picked up  /  +12 shells     5 to equip", 2.8f);
            }
        }

        public void Remove()
        {
            if (!taken && node) node.Remove();
            taken = true;
        }
    }
}
