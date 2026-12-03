using System;
using System.Collections.Generic;
using UnityEngine;

namespace SundownCounty
{
    /// <summary>ai_traffic_police.Population: street population, graph navigation, collision response and five levels of pursuit.</summary>
    public sealed class Population
    {
        public readonly County g;
        public readonly List<Vehicle> cars = new List<Vehicle>();
        public readonly List<Pedestrian> peds = new List<Pedestrian>();
        public AirUnit heli;
        /// <summary>Unseeded like the original (SUNDOWN_TRAFFIC_SEED pins it for replays).</summary>
        public readonly PyRandom random;
        public readonly PyRandom appearances = new PyRandom(28409);
        public readonly Sidewalks paths;
        public readonly TrafficFlow flow;
        public double nextBark; float threatCheck;
        float timer, heliDelay, sightTimer; public float dispatch; public bool seen;
        float patrolTimer = 18;
        public float siren;
        public readonly Roadblocks blocks;
        public readonly PatrolCrew units;
        public Vehicle starter;

        public Population(County g)
        {
            this.g = g;
            var seed = Environment.GetEnvironmentVariable("SUNDOWN_TRAFFIC_SEED");
            random = seed != null && long.TryParse(seed, out long s) ? new PyRandom(s) : new PyRandom();
            paths = new Sidewalks(g.world); flow = new TrafficFlow(this);
            blocks = new Roadblocks(this);
            units = new PatrolCrew(this);
        }

        public Vehicle Car(string kind, float x, float z, float yaw = 0, string role = "traffic", string tint = null)
        {
            var car = new Vehicle(g, kind, x, z, yaw, tint ?? random.Choice(Actors.PAINTS), role);
            car.headway = random.UniformF(.8, 1.35);
            car.escapeUntil = 0; car.doorTimer = 0; car.bailing = false;
            car.crewPhase = "drive"; car.officer = null; car.crewTime = 0; car.deployAfter = car.bumpedUntil = 0; car.yieldUntil = 0;
            if (role == "traffic") car.cruise = random.UniformF(8.5, 14.5);
            cars.Add(car); return car;
        }

        public Pedestrian Ped(float x, float z, string role = "walker", int? look = null)
        {
            var p = new Pedestrian(g, x, z, role, look); peds.Add(p); return p;
        }

        public void Fill(bool initial = false)
        {
            var w = g.world; float px = g.pos.x, pz = g.pos.y;
            foreach (var car in new List<Vehicle>(cars))
            {
                float far = Mathx.Dist(car.x, car.z, px, pz);
                if (car == g.car || car == g.entry.target || car.special) continue;
                if ((car.dead && car.deadTime > 12) || (far > 252 && (car.role == "traffic" || car.role == "parked" || car.role == "police" || car.role == "patrol" || car.role == "wreck")))
                {
                    units.Clear(car);
                    car.view.node.Remove(); cars.Remove(car);
                }
            }
            foreach (var p in new List<Pedestrian>(peds))
            {
                if (p.role == "cashier" || p.role == "dealer" || p.role == "sunbather" || p.role == "volley" || p.role == "vendor" || p.role == "house_rival" ||
                    p.exitMotion != null || p.cruiser != null || (p.role == "guard" && !p.dead)) continue;
                if ((p.dead && p.downTime > 7) || Mathx.Dist(p.x, p.z, px, pz) > 183)
                {
                    p.ragdoll?.Remove();
                    p.view.node.Remove(); peds.Remove(p);
                }
            }
            var edges = new List<(Vector2Int a, Vector2Int b)>();
            foreach (var (a, b) in w.edges)
            {
                float d = Mathx.Dist((a.x + b.x) / 2f, (a.y + b.y) / 2f, px, pz);
                if (34 < d && d < 164) edges.Add((a, b));
            }
            if (edges.Count == 0) return;
            int traffic = 0; foreach (var c in cars) if (c.role == "traffic") traffic++;
            int carSpawns = Math.Min(initial ? 16 : 3, Math.Max(0, 16 - traffic));
            for (int n = 0; n < carSpawns; n++)
            {
                var (a, b) = random.Choice(edges);
                if (random.Random() < .5) { var t = a; a = b; b = t; }
                float length = Mathx.Dist(a, b), dx = (b.x - a.x) / length, dz = (b.y - a.y) / length;
                float f = random.UniformF(.20, .80);
                float x = a.x + dx * length * f + dz * 2.45f, z = a.y + dz * length * f - dx * 2.45f;
                bool near = false; foreach (var c in cars) if (Mathx.Dist(x, z, c.x, c.z) < 9) { near = true; break; }
                if (near) continue;
                var nc = Car(random.Choice(new[] { "sedan", "coupe", "sedan", "taxi", "van" }), x, z, Mathx.Heading(dx, dz));
                nc.nodeFrom = a; nc.nodeTo = b; nc.vx = dx * nc.cruise * .75f; nc.vz = dz * nc.cruise * .75f;
            }
            int walkers = 0; foreach (var p in peds) if (p.role == "walker" || p.role == "unhoused") walkers++;
            int pedSpawns = Math.Min(initial ? 25 : 4, Math.Max(0, 24 - walkers));
            for (int n = 0; n < pedSpawns; n++)
            {
                var (a, b) = random.Choice(edges); float f = random.UniformF(.19, .81); float length = Mathx.Dist(a, b);
                float side = random.Choice(new[] { -9.51f, 9.51f });
                float x = a.x + (b.x - a.x) * f + (b.y - a.y) / length * side;
                float z = a.y + (b.y - a.y) * f - (b.x - a.x) / length * side;
                if (!w.Water(x, z) && !w.Wall(x, z, .5f))
                {
                    bool loiters = random.Random() < .09 && CountRole("unhoused") < 3;
                    Ped(x, z, loiters ? "unhoused" : "walker");
                }
            }
        }

        int CountRole(string role) { int n = 0; foreach (var p in peds) if (p.role == role) n++; return n; }

        public void Seed()
        {
            starter = Car("coupe", 294.25f, -92.9f, 0, "parked", "ed826d");
            starter.occupied = false; starter.special = true;
            foreach (var (kind, x, z, yaw, a, b) in new[] { ("taxi", 290.45f, -52f, 0f, new Vector2Int(288, -64), new Vector2Int(288, 0)),
                                                            ("sedan", 285.55f, -27f, 180f, new Vector2Int(288, 0), new Vector2Int(288, -64)) })
            {
                var c = Car(kind, x, z, yaw);
                c.nodeFrom = a; c.nodeTo = b;
                var d = Mathx.Direction(yaw); c.vx = d.x * 8; c.vz = d.y * 8;
            }
            Ped(300, -76); Ped(277.4f, -83); Ped(299, -46);
            Ped(297.51f, -111f, "unhoused");
            Fill(true);
        }

        void SpawnPolice()
        {
            var w = g.world; var pos = g.pos;
            var opts = new List<Vector2Int>();
            foreach (var n in w.nodes)
            {
                float d = Mathx.Dist(n, pos);
                if (!(57 < d && d < 108)) continue;
                bool clear = true; foreach (var c in cars) if (Mathx.Dist(n, new Vector2(c.x, c.z)) <= 8) { clear = false; break; }
                if (clear) opts.Add(n);
            }
            if (opts.Count == 0) return;
            var a = g.rng.Choice(opts); var path = w.Route(a, w.Nearest(pos.x, pos.y));
            var b = path.Length > 1 ? path[1] : g.rng.Choice(w.links[a]);
            float span = Mathx.Dist(a, b), dx = (b.x - a.x) / span, dz = (b.y - a.y) / span;
            bool useSwat = g.wanted.Stars >= 4 && !cars.Exists(c => c.kind == "swat" && c.role == "police");
            var nc = Car(useSwat ? "swat" : "cruiser", a.x + dz * 2.5f, a.y - dx * 2.5f, Mathx.Heading(dx, dz), "police");
            nc.nodeFrom = a; nc.nodeTo = b; nc.vx = dx * 8; nc.vz = dz * 8;
        }

        void Steer(Vehicle c, float dt)
        {
            var w = g.world;
            if (c.role == "traffic" || c.role == "patrol") { flow.Drive(c, dt); return; }
            Vector2? dest = c.role == "police" ? g.pos : c.role == "rival" ? c.waypoint : null;
            if (c.nodeTo == null)
            {
                var n0 = w.Nearest(c.x, c.z);
                c.nodeFrom = n0; c.nodeTo = g.rng.Choice(w.links[n0]);
            }
            Vector2Int a = c.nodeFrom, b = c.nodeTo.Value;
            float span = Mathx.Dist(a, b), dx = (b.x - a.x) / span, dz = (b.y - a.y) / span;
            var target = new Vector2(b.x + dz * 2.45f - dx * 2, b.y - dx * 2.45f - dz * 2);
            if (Mathx.Dist(new Vector2(c.x, c.z), target) < 6)
            {
                c.nodeFrom = b;
                Vector2Int nxt;
                if (dest != null)
                {
                    var path = w.Route(b, w.Nearest(dest.Value.x, dest.Value.y));
                    if (path.Length > 1) nxt = path[1];
                    else
                    {
                        nxt = w.links[b][0]; float best = float.MaxValue;
                        foreach (var n in w.links[b]) { float d = Mathx.Dist(n, dest.Value); if (d < best) { best = d; nxt = n; } }
                    }
                }
                else
                {
                    var open = w.links[b].FindAll(n => !blocks.Closed(b, n));
                    var choices = open.Count > 0 ? open : w.links[b];
                    var other = choices.FindAll(n => n != a);
                    nxt = g.rng.Choice(other.Count > 0 ? other : choices);
                }
                c.nodeTo = nxt;
            }
            if (dest != null && Mathx.Dist(new Vector2(c.x, c.z), dest.Value) < 43)
            {
                float ox = c.x, oz = c.z, vx = dest.Value.x - ox, vz = dest.Value.y - oz, sp = Mathx.Hypot(vx, vz);
                if (sp > .1f && w.Trace(new Vector3(ox, c.y + .9f, oz), new Vector3(vx / sp, 0, vz / sp), sp) > sp - 1)
                {
                    bool wet = false; foreach (float t in new[] { .25f, .50f, .75f }) if (w.Water(ox + vx * t, oz + vz * t)) { wet = true; break; }
                    if (!wet) target = dest.Value;
                }
            }
            float desired = Mathx.Heading(target.x - c.x, target.y - c.z), error = Mathx.AngleDiff(desired, c.yaw);
            float speed = c.role == "traffic" || c.role == "rival" || c.role == "courier" || c.role == "patrol" ? c.cruise : Mathf.Min(29, 14 + g.wanted.Stars * 3);
            speed *= 1 - .67f * Mathx.Clamp(Mathf.Abs(error) / 75, 0, 1);
            var f = Mathx.Direction(c.yaw);
            if (c.role == "traffic" || c.role == "courier" || c.role == "patrol")
            {
                if (c.role == "traffic") speed = blocks.TrafficLimit(c, speed);
                foreach (var other in cars)
                {
                    if (other == c || other.dead) continue;
                    float ox = other.x - c.x, oz = other.z - c.z, ahead = ox * f.x + oz * f.y;
                    if (0 < ahead && ahead < 10 + Mathf.Max(c.speed, 0) * .22f && Mathf.Abs(ox * f.y - oz * f.x) < 1.95f) speed = Mathf.Min(speed, Mathf.Max(0, (ahead - 4) * .85f));
                }
            }
            float gas = Mathx.Clamp((speed - c.speed) * .55f, -1, 1);
            c.stuck = Mathf.Abs(c.speed) < 1.3f && speed > 4 ? c.stuck + dt : Mathf.Max(0, c.stuck - dt * 2);
            if (c.stuck > 1.9f)
            {
                gas = -.85f; error = -error;
                if (c.stuck > 3.4f) { c.stuck = 0; c.nodeTo = null; }
            }
            c.Drive(dt, gas, Mathx.Clamp(error / 30, -1, 1));
        }

        public void GunNoise(float x, float z, bool allied = false)
        {
            foreach (var p in peds)
                if (!(allied && p.role == "guard") && Mathx.Dist(x, z, p.x, p.z) < 42) p.Flee(x, z, 6.4f, gun: true);
            foreach (var c in cars)
                if (c.role == "traffic" && c.occupied && !c.dead && Mathx.Dist(x, z, c.x, c.z) < 34) c.escapeUntil = g.clock + 5;
        }

        public void PedestriansSeeAim()
        {
            if (!g.aimDown || g.combat.slot == 0) return;
            bool staff = false;
            foreach (var p in peds) if ((p.role == "cashier" || p.role == "dealer" || p.role == "vendor") && ShopArt.AimedAt(g, p, 18f)) { staff = true; break; }
            if (!staff)
            {
                Pedestrian target = null; float best = float.MaxValue;
                foreach (var p in peds)
                {
                    if (p.role == "cashier" || p.role == "dealer" || p.role == "officer" || p.role == "vendor" || !ShopArt.AimedAt(g, p, 43f)) continue;
                    float d = Mathx.Dist(g.pos, new Vector2(p.x, p.z));
                    if (d < best) { best = d; target = p; }
                }
                target?.Threatened();
            }
            foreach (var c in cars)
            {
                if (c.role != "traffic" || !c.occupied || c.dead || c.kind == "swat" || c.kind == "cruiser" || Mathx.Dist(g.pos, new Vector2(c.x, c.z)) > 23) continue;
                var seat = c.WorldPoint(-c.width * .218f, .08f); var head = new Vector3(seat.x, c.y + c.height * .71f, seat.y);
                if (!ShopArt.Project(g.cam, g.renderer.root.TransformPoint(head), out var uv)) continue;
                if (Mathf.Abs(uv.x) > .093f || Mathf.Abs(uv.y) > .145f || !ShopArt.Unobstructed(g.world, new Vector3(g.px, g.py + 1.5f, g.pz), head)) continue;
                c.escapeUntil = g.clock + 6;
                if (Mathf.Abs(c.speed) < 5.5f) c.bailing = true;
            }
        }

        void LeaveThreatenedCar(Vehicle c, float dt)
        {
            c.EntryBrake(dt);
            if (Mathx.Hypot(c.vx, c.vz) > .48f) return;
            var seat = c.WorldPoint(-c.width * .218f, .08f); var outside = c.WorldPoint(-c.width * .5f - .77f, .37f);
            var e = StreetContacts.EscapePoint(g, outside.x, outside.y, c.y, c);
            var person = Ped(seat.x, seat.y, "walker", c.view.driverLook); person.exitMotion = (seat, e, 0f, c.yaw);
            person.Flee(g.pos.x, g.pos.y, gun: true); person.streetTo = null;
            c.occupied = c.bailing = false; c.role = "parked"; c.doorTimer = .56f; c.view.OpenDoor(1);
            c.view.Update(c, (float)g.clock);
        }

        void FootContact(float dt)
        {
            if (g.car != null || g.down != null || g.respawnTime != 0 || g.entry.target != null || g.pier.Riding) return;
            var prev = g.previousFoot ?? new Vector3(g.px, g.py, g.pz); float ox = prev.x, oz = prev.z;
            float moved = Mathx.Hypot(g.px - ox, g.pz - oz);
            if (moved < .001f) return;
            foreach (var p in peds)
            {
                if (p.dead || p.ragdoll != null || p.exitMotion != null || p.resting || p.staged || Mathf.Abs(p.y - g.py) > .85f) continue;
                float dx = p.x - g.px, dz = p.z - g.pz, d = Mathx.Hypot(dx, dz);
                if (d >= .66f) continue;
                if (d < .001f) { dx = g.px - ox; dz = g.pz - oz; d = moved; }
                float nx = dx / d, nz = dz / d, overlap = .67f - Mathx.Hypot(p.x - g.px, p.z - g.pz);
                float push = p.role == "cashier" || p.role == "dealer" ? 0f : overlap * .74f;
                float xx = p.x + push * nx, zz = p.z + push * nz;
                if (!g.world.Water(xx, zz) && !g.world.Wall(xx, zz, .32f, p.y + .45f)) { p.x = xx; p.z = zz; }
                else push = 0;
                xx = g.px - (overlap - push) * nx; zz = g.pz - (overlap - push) * nz;
                if (!g.world.Wall(xx, zz, .35f, g.py + .36f)) { g.px = xx; g.pz = zz; }
                if (moved / dt > 3 && g.clock >= p.bumpAfter && p.role != "cashier" && p.role != "dealer")
                {
                    p.bumpAfter = g.clock + 1; p.stagger = .39f; p.vx += nx * 1.9f; p.vz += nz * 1.9f;
                    p.Bark("street_watch", "street_hell");
                }
                g.PosePlayer();
            }
        }

        public void BeginFrame()
        {
            g.previousFoot = new Vector3(g.px, g.py, g.pz);
            var dog = g.missions.companion;
            if (dog != null) dog.previousFoot = new Vector3(dog.x, dog.node.GetPos().y, dog.z);
            foreach (var c in cars) c.oldPose = (c.x, c.y, c.z, c.yaw);
            foreach (var p in peds) p.previousFoot = new Vector3(p.x, p.y, p.z);
        }

        void Contacts(float dt = 1f / 60)
        {
            TrafficFlow.Separate(this);
            foreach (var c in new List<Vehicle>(cars)) if (!c.dead) StreetContacts.ImpactPeople(this, c, dt);
            FootContact(dt);
        }

        public void Update(float dt)
        {
            timer -= dt;
            if (timer <= 0) { Fill(); timer = 1; }
            dispatch -= dt; heliDelay = Mathf.Max(0, heliDelay - dt);
            int stars = g.wanted.Stars;
            patrolTimer -= dt;
            if (patrolTimer <= 0 && stars == 0)
            {
                patrolTimer = 27;
                if (!cars.Exists(c => c.role == "patrol"))
                {
                    var choices = new List<(Vector2Int a, Vector2Int b)>();
                    foreach (var (a, b) in g.world.edges)
                    {
                        float d = Mathx.Dist(a, g.pos);
                        if (!(68 < d && d < 125)) continue;
                        bool clear = true; foreach (var v in cars) if (Mathx.Dist(a, new Vector2(v.x, v.z)) <= 7) { clear = false; break; }
                        if (clear) choices.Add((a, b));
                    }
                    if (choices.Count > 0)
                    {
                        var (a, b) = g.rng.Choice(choices); float bearing = Mathx.Heading(b.x - a.x, b.y - a.y);
                        var patrol = Car("cruiser", a.x, a.y, bearing, "patrol");
                        patrol.occupied = true; patrol.nodeFrom = a; patrol.nodeTo = b; patrol.cruise = 9;
                    }
                }
            }
            if (stars != 0)
                foreach (var c in cars)
                    if (c.role == "patrol" && !c.dead && g.Sight(new Vector3(c.x, c.y + 1.2f, c.z), 49)) c.role = "police";
            blocks.Step(dt);
            var police = cars.FindAll(c => c.role == "police" && !c.dead);
            if (stars != 0 && dispatch <= 0 && (g.wanted.quiet < 7.5f || police.Count == 0) && police.Count < Math.Min(5, stars))
            {
                SpawnPolice(); dispatch = 3.2f;
            }
            foreach (var c in new List<Vehicle>(cars))
            {
                if (c.dead)
                {
                    if (c.officer != null) units.Clear(c);
                    float before = c.deadTime; c.deadTime += dt;
                    if (c.y > -.44f && c.deadTime < 7 && (int)(before * 3) != (int)(c.deadTime * 3) && Mathx.Dist(new Vector2(c.x, c.z), g.pos) < 90)
                        g.combat.Spark(new Vector3(c.x, c.y + c.height * .72f, c.z + .55f), new Vector3(.15f, 1.85f, .25f), "71697a", .65f, 1.17f, "smoke");
                    continue;
                }
                if (c.doorTimer > 0)
                {
                    c.doorTimer = Mathf.Max(0, c.doorTimer - dt);
                    c.view.OpenDoor(Mathf.Min(1, c.doorTimer * 3));
                }
                if (c.bailing && c.role == "traffic" && c != g.entry.target) { LeaveThreatenedCar(c, dt); continue; }
                if (c == g.entry.target) { c.EntryBrake(dt); continue; }
                if ((c.role == "police" || c.officer != null) && units.Step(c, dt)) continue;
                if (c == g.car || (c.role == "rival" && g.missions.raceCountdown > 0)) continue;
                if (c.role == "police" && stars == 0) { c.role = "patrol"; c.cruise = 10; }
                if (c.role == "traffic" || c.role == "police" || c.role == "rival" || c.role == "courier" || c.role == "patrol") Steer(c, dt);
                else if (Mathf.Abs(c.vx) + Mathf.Abs(c.vz) > .1f || c.y > g.world.Ground(c.x, c.z) + .13f) c.Drive(dt, 0, 0, true);
            }
            threatCheck -= dt;
            if (threatCheck <= 0) { threatCheck = .10f; PedestriansSeeAim(); }
            foreach (var p in new List<Pedestrian>(peds)) p.Update(dt);
            Contacts(dt);
            if (stars >= 5 && heli == null && heliDelay <= 0) heli = new AirUnit(g);
            if (heli != null)
            {
                if (heli.dead || stars < 5)
                {
                    if (!heli.dead) heli.node.Remove();
                    heli = null; heliDelay = 19;
                }
                else heli.Update(dt);
            }
            sightTimer -= dt;
            if (sightTimer <= 0)
            {
                sightTimer = .28f;
                var unitsSeen = new List<Vector3>();
                foreach (var c in police) if (c.occupied) unitsSeen.Add(new Vector3(c.x, c.y + 1.25f, c.z));
                foreach (var p in peds) if (p.role == "officer" && !p.dead && p.ragdoll == null) unitsSeen.Add(new Vector3(p.x, p.y + 1.56f, p.z));
                if (heli != null) unitsSeen.Add(new Vector3(heli.x, heli.y, heli.z));
                seen = false; foreach (var u in unitsSeen) if (g.Sight(u, u.y < 15 ? 48 : 73)) { seen = true; break; }
                float near = 140; bool any = false;
                foreach (var u in unitsSeen) { float d = Mathx.Dist(new Vector2(u.x, u.z), g.pos); near = any ? Mathf.Min(near, d) : d; any = true; }
                siren = Mathx.Clamp(1 - near / 105, 0, 1);
            }
            g.wanted.Update(dt, seen);
        }
    }
}
