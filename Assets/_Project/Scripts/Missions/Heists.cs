using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mat;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>heists.Stage. The original's args tuple is split into its three typed uses.</summary>
    public sealed class Stage
    {
        public readonly string mode, line; public readonly Vector2 point; public readonly int heat, seconds;
        /// <summary>A dial stage's channel sequence.</summary>
        public readonly int[] dial;
        /// <summary>A take/moving stage's vehicle kind and paint.</summary>
        public readonly string kind, paint;
        /// <summary>A load stage's transfer time in seconds.</summary>
        public readonly float span;

        public Stage(string mode, Vector2 point, string line, int heat = 0, int seconds = 0, int[] dial = null, string kind = null, string paint = null, float span = 0)
        {
            this.mode = mode; this.point = point; this.line = line; this.heat = heat; this.seconds = seconds;
            this.dial = dial ?? new int[0]; this.kind = kind; this.paint = paint; this.span = span;
        }
    }

    /// <summary>heists.py: the playable second dispatch board. The heists own their vehicles, stage timers and signal puzzles.</summary>
    public static class Heists
    {
        public static readonly Job[] STORIES =
        {
            new Job("Glass negative", "Mara / Private collection", "An invitation, a lost photograph and a gallery after dark.", 2850, 6),
            new Job("Cold freight", "Inez / Cold storage", "Two loading bays. One refrigerated van. Keep the cargo intact.", 3150, 7),
            new Job("Dead air", "Sol / Night frequency", "Piece together a lost broadcast at two coastal relay stations.", 3450, 7),
            new Job("Double exposure", "Vega / Picture cars", "Intercept a moving picture car and make a two-car switch.", 3850, 8),
            new Job("The last light", "Mara / Night desk", "Recover both festival seals and carry the final print across the water.", 5600, 9),
        };
        public static readonly string[] CHANNELS = { "CORAL", "TIDE", "MOON", "SUN" };
        public static readonly Vector2[] SEALS = { new Vector2(-128, 72), new Vector2(160, 72) };

        static Vector2 P(float x, float z) => new Vector2(x, z);

        public static readonly Stage[][] PLANS =
        {
            new[]
            {
                new Stage("use", P(281, -33), "Meet the curator by the Lido steps."),
                new Stage("dial", P(-56, 64), "Match the gallery light sequence.", dial: new[] { 1, 3, 0 }),
                new Stage("use", P(-64, 88), "Pick up the silver negative at the loading door.", heat: 2),
                new Stage("evade", World.HOME_DOOR, "Lose the two-star tail before the handoff."),
                new Stage("use", World.HOME_DOOR, "Deliver the negative at Salt House."),
            },
            new[]
            {
                new Stage("take", P(-132, -196), "Collect the tagged Palomar at Port Meridian.", kind: "van", paint: "8dc4be"),
                new Stage("load", P(-64, -214), "Stop the van and load the first cold case.", span: 3.5f),
                new Stage("load", P(0, -269), "Load the second case at the fish market.", heat: 2, seconds: 155, span: 4),
                new Stage("gate", P(112, -192), "Carry the cases over the south causeway."),
                new Stage("load", P(231, -80), "Unload the cold cases at the Miramar depot.", span: 4),
            },
            new[]
            {
                new Stage("use", P(217, 56), "Collect the station pass on Miramar Avenue."),
                new Stage("dial", P(64, 13), "Tune the western repeater.", dial: new[] { 2, 0 }),
                new Stage("dial", P(160, 115), "Tune the island repeater.", seconds: 130, dial: new[] { 3, 1, 2 }),
                new Stage("use", P(288, 174), "Pick up the missing master reel at the pier.", heat: 2),
                new Stage("use", P(299, 33), "Put the master tape on air at the beach booth."),
            },
            new[]
            {
                new Stage("moving", P(224, -128), "Find and take the gold picture cab.", heat: 3, kind: "taxi", paint: "d4ab54"),
                new Stage("gate", P(160, 0), "Take the picture cab through the channel gate."),
                new Stage("swap", P(64, 83), "Stop at the cut marker to release the stand-in."),
                new Stage("take", P(69, 91), "Leave the cab and take the mint stand-in coupe.", seconds: 135, kind: "coupe", paint: "79cbb8"),
                new Stage("gate", P(112, 192), "Drive the stand-in across the north causeway."),
                new Stage("park", P(225, 213), "Park the stand-in at the last camera mark."),
            },
            new[]
            {
                new Stage("seals", SEALS[0], "Collect the two festival seals in either order."),
                new Stage("dial", P(0, 111), "Match the projection booth color sequence.", heat: 4, dial: new[] { 3, 0, 2 }),
                new Stage("take", P(-5, 122), "Take the projection van with the recovered print.", kind: "van", paint: "cf987e"),
                new Stage("gate", P(112, 192), "Cross the north causeway with the print.", heat: 5, seconds: 140),
                new Stage("gate", P(224, 65), "Pass the Miramar marquee before the final reel."),
                new Stage("park", P(288, -152), "Stop at the Salt House screening bay."),
            },
        };

        public static readonly string[] ENDINGS =
        {
            "The gallery print is safe in the darkroom.", "Both cases arrived cold and intact.",
            "The lost broadcast is back on 98.6 FM.", "The stand-in made its final mark.", "The print flickers to life at Salt House.",
        };

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>heist_props.model: reusable hand-built mission scenery. Each prop belongs to an active stage.</summary>
        public static GameObject Model(string kind) => Actors.Shared("heist " + kind + "#prop", () =>
        {
            var m = new Batch();
            if (kind == "dial")
            {
                m.Box(0, .54f, 0, 1.12f, 1.08f, .55f, "4d6870", METAL);
                m.Box(0, 1.17f, 0, 1.38f, .22f, .76f, "b6b0a4", METAL);
                m.Box(0, 1.35f, -.20f, 1.14f, .59f, .15f, "374851", RUBBER);
                string[] lamps = { "ea8c94", "81d6bc", "ac9acc", "efbb79" };
                for (int i = 0; i < lamps.Length; i++)
                {
                    float x = (i - 1.5f) * .22f;
                    m.Box(x, 1.42f, -.105f, .162f, .19f, .043f, lamps[i], NEON);
                    m.Tube(V(x, 1.28f, .12f), V(x, 1.34f, .12f), .062f, .055f, "706a6d", METAL, 10);
                }
                foreach (float x in new[] { -.50f, .50f }) m.Tube(V(x, 1.51f, -.23f), V(x, 2.12f + (x > 0 ? .26f : 0), -.23f), .022f, .011f, "cebfad", METAL, 5);
            }
            else if (kind == "load")
            {
                foreach (var (x, z, y) in new[] { (-.44f, .22f, 0f), (.54f, .20f, 0f), (-.42f, .22f, .65f) })
                {
                    m.Box(x, y + .32f, z, .95f, .60f, .86f, "94b7b1", METAL);
                    m.Box(x, y + .63f, z, .99f, .09f, .88f, "d4dbcb", METAL);
                    foreach (float dx in new[] { -.29f, .29f })
                    {
                        m.Box(x + dx, y + .32f, z, .073f, .62f, .88f, "57656a", RUBBER);
                        m.Box(x + dx, y + .44f, z + .46f, .085f, .095f, .036f, "bab7ad", METAL);
                    }
                    m.Box(x, y + .35f, z + .451f, .27f, .13f, .025f, "8ecbd4", PAINT);
                }
                m.Box(0, .07f, .18f, 2.1f, .15f, 1.17f, "a88b68", BRICK);
            }
            else if (kind == "seal")
            {
                m.Box(0, .44f, 0, .75f, .85f, .75f, "9a8f7d", BRICK);
                m.Box(0, .89f, 0, .85f, .11f, .85f, "dcc7a3", METAL);
                m.Tube(V(0, .96f, 0), V(0, 1.11f, 0), .235f, .21f, "e6c386", METAL, 12);
                m.Tube(V(0, 1.07f, 0), V(0, 1.37f, 0), .12f, .23f, "87eacc", NEON, 6);
                m.Tube(V(0, 1.37f, 0), V(0, 1.51f, 0), .23f, .035f, "e9c78b", METAL, 6);
            }
            else if (kind == "use")
            {
                m.Box(0, .52f, 0, 1.12f, 1.01f, .67f, "57727a", METAL);
                m.Box(0, 1.04f, 0, 1.21f, .09f, .72f, "b5a790", METAL);
                for (int i = 0; i < 2; i++) m.Tube(V(-.11f, 1.10f + i * .075f, 0), V(-.11f, 1.17f + i * .075f, 0), .26f, .26f, "c7b7a6", METAL, 18);
                for (int i = 0; i < 5; i++)
                {
                    double a = i * Math.PI * 2 / 5;
                    float x = (float)(-.11 + .15 * Math.Cos(a)), z = (float)(.15 * Math.Sin(a));
                    m.Tube(V(x, 1.25f, z), V(x, 1.259f, z), .045f, .045f, "535762", RUBBER, 7);
                }
                m.Box(.40f, 1.11f, .10f, .14f, .075f, .23f, "efbb84", PAINT);
            }
            else if (kind == "park" || kind == "gate")
            {
                foreach (float x in new[] { -5.1f, 5.1f })
                {
                    m.Box(x, .095f, 0, .75f, .19f, .75f, "615b60", RUBBER);
                    m.Tube(V(x, .17f, 0), V(x, .81f, 0), .22f, .07f, "e79e68", PAINT, 8);
                    m.Tube(V(x, .46f, 0), V(x, .57f, 0), .165f, .148f, "b3ffe1", NEON, 8);
                }
                foreach (float x in new[] { -3.8f, -2.5f, -1.2f, 0f, 1.2f, 2.5f, 3.8f }) m.Flat(x, .14f, 0, .66f, .22f, "a5efd3", NEON);
            }
            return m;
        });
    }

    /// <summary>heists.HeistRun: one second-board contract in progress.</summary>
    public sealed class HeistRun
    {
        readonly Missions m; readonly County g;
        public readonly int index; readonly Stage[] plan;
        public Vehicle car;
        HashSet<int> seals = new HashSet<int>(); readonly List<GameObject> props = new List<GameObject>();
        public int dialStep, channel;
        float transfer; public bool loading; float cargoFloor;

        public HeistRun(Missions missions, int index)
        {
            m = missions; g = missions.g; this.index = index - 5; plan = Heists.PLANS[this.index];
            Begin(0);
        }

        public Stage Current => plan[m.stage];

        public bool MissingCar
        {
            get { string mode = Current.mode; return car != null && g.car != car && (mode == "load" || mode == "park" || mode == "gate" || mode == "swap"); }
        }

        public void ReleaseCar()
        {
            if (car == null) return;
            car.special = false;
            if (car != g.car)
            {
                g.population.cars.Remove(car);
                car.view.node.Remove();
            }
            car = null;
        }

        public void ClearSites()
        {
            foreach (var node in props) node.Remove();
            props.Clear();
        }

        void DressSite()
        {
            ClearSites();
            var s = Current;
            string kind = s.mode == "swap" ? "park" : s.mode == "seals" ? "seal" : s.mode;
            if (!(kind == "park" || kind == "gate" || kind == "seal" || kind == "use" || kind == "dial" || kind == "load")) return;
            var points = new List<Vector2>();
            if (kind == "seal") { for (int i = 0; i < Heists.SEALS.Length; i++) if (!seals.Contains(i)) points.Add(Heists.SEALS[i]); }
            else points.Add(s.point);
            foreach (var point in points)
            {
                float x = point.x, z = point.y;
                var node = Heists.Model(kind).CopyTo(g.renderer.root);
                if (kind == "park" || kind == "gate")
                {
                    // At east-west crossings the gate spans the north-south axis.
                    var near = g.world.Nearest(x, z);
                    if (Mathf.Abs(x - near.x) > Mathf.Abs(z - near.y)) node.SetH(90);
                }
                else if (kind == "load") x += 2.7f;
                else z += 1.8f;
                node.SetPos(x, g.world.Ground(x, z) + .11f, z); props.Add(node);
            }
        }

        void Begin(int index)
        {
            loading = false; transfer = 0; dialStep = channel = 0;
            if (index == plan.Length)
            {
                g.wanted.Reset();
                m.End(true, Heists.ENDINGS[this.index]);
                return;
            }
            var stage = plan[index];
            m.Set(index, stage.line, stage.point);
            if (stage.mode == "take" || stage.mode == "moving")
            {
                ReleaseCar();
                car = g.population.Car(stage.kind, stage.point.x, stage.point.y, 0, stage.mode == "moving" ? "courier" : "parked", stage.paint);
                car.special = true; car.occupied = stage.mode == "moving";
                car.hp = car.maxHp = this.index != 4 ? 175 : 240;
                if (stage.mode == "moving")
                {
                    car.nodeFrom = new Vector2Int(224, -128); car.nodeTo = new Vector2Int(224, -64); car.cruise = 7.2f;
                }
            }
            if (stage.mode == "seals") NextSeal();
            DressSite();
        }

        void Advance()
        {
            var s = Current;
            if (s.heat != 0) g.wanted.Require(s.heat);
            if (s.seconds != 0) m.timeLeft = s.seconds;
            g.audio.Play("chime", .28f);
            Begin(m.stage + 1);
        }

        void NextSeal()
        {
            Vector2? best = null; float closest = float.MaxValue;
            for (int i = 0; i < Heists.SEALS.Length; i++)
            {
                if (seals.Contains(i)) continue;
                float d = Dist(g.pos, Heists.SEALS[i]);
                if (d < closest) { closest = d; best = Heists.SEALS[i]; }
            }
            if (best != null) m.target = best;
        }

        bool Nearby(float r = 6.5f) => Dist(g.pos, m.target.Value) < r;

        bool Parked() => car != null && g.car == car && Mathf.Abs(car.speed) < 2.4f;

        public string Prompt()
        {
            var s = Current;
            if (s.mode == "seals")
            {
                if (g.car == null)
                    for (int i = 0; i < Heists.SEALS.Length; i++)
                        if (Dist(g.pos, Heists.SEALS[i]) < 6.5f && !seals.Contains(i)) return "E  Pick up festival seal";
            }
            else if (Nearby(8.5f))
            {
                if (s.mode == "dial" || s.mode == "use")
                    return g.car != null ? "F  Exit to interact" : (s.mode == "dial" ? "E  Tune console" : "E  Interact");
                if ((s.mode == "load" || s.mode == "swap" || s.mode == "park") && Parked())
                    return loading ? "Transferring cargo" : "E  " + (s.mode == "load" ? "Transfer cargo" : s.mode == "swap" ? "Make the switch" : "Complete handoff");
            }
            return "";
        }

        public bool Interact()
        {
            var s = Current;
            if (s.mode == "seals" && g.car == null)
            {
                for (int i = 0; i < Heists.SEALS.Length; i++)
                {
                    if (seals.Contains(i) || Dist(g.pos, Heists.SEALS[i]) >= 6.5f) continue;
                    seals.Add(i);
                    if (seals.Count == Heists.SEALS.Length) Advance();
                    else
                    {
                        NextSeal(); DressSite(); g.Notice("First seal recovered", 2);
                    }
                    return true;
                }
            }
            if (!Nearby(8.5f)) return false;
            if (s.mode == "use" || s.mode == "dial")
            {
                if (g.car != null) g.Notice("Park and approach on foot", 2);
                else if (s.mode == "dial") g.SetMode("tuner");
                else Advance();
                return true;
            }
            if (s.mode == "load" || s.mode == "swap" || s.mode == "park")
            {
                if (!Parked()) g.Notice("Stop the marked vehicle inside the beacon", 2);
                else if (s.mode == "load") loading = true;
                else Advance();
                return true;
            }
            return false;
        }

        public void Tune(string key)
        {
            if (key == "escape") { g.SetMode("play"); return; }
            if (key == "left arrow" || key == "a" || key == "right arrow" || key == "d")
                channel = PyMod(channel + (key == "left arrow" || key == "a" ? -1 : 1), Heists.CHANNELS.Length);
            else if (key == "enter" || key == "e" || key == "space")
            {
                if (channel == Current.dial[dialStep])
                {
                    dialStep += 1; g.audio.Play("chime", .19f);
                    if (dialStep == Current.dial.Length)
                    {
                        g.SetMode("play"); Advance();
                    }
                }
                else
                {
                    g.audio.Play("impact", .15f);
                    g.Notice("Different band needed", 1.2f);
                }
            }
            g.hud.acc = 1;
        }

        public void Tick(float dt)
        {
            var s = Current;
            if (car != null && car.dead) { m.End(false, "The marked vehicle was lost."); return; }
            if (index == 1 && cargoFloor != 0 && car != null && car.hp < cargoFloor) { m.End(false, "The cold cases were damaged in transit."); return; }
            if (s.mode == "take" || s.mode == "moving")
            {
                m.target = new Vector2(car.x, car.z);
                if (g.car == car) Advance();
            }
            else if (s.mode == "gate" && g.car == car && Nearby(12)) Advance();
            else if (s.mode == "evade" && g.wanted.Stars == 0) Advance();
            else if (s.mode == "seals")
            {
                NextSeal(); m.instruction = s.line + $"  {seals.Count} / 2";
            }
            else if (s.mode == "load" && loading)
            {
                if (g.car != car || Mathf.Abs(car.speed) > 3.1f || !Nearby(10))
                {
                    loading = false; transfer = 0; m.instruction = s.line; return;
                }
                transfer += dt;
                m.instruction = $"Transferring cold case    {Math.Min(100, (int)(100 * transfer / s.span))}%";
                if (transfer >= s.span)
                {
                    cargoFloor = Mathf.Min(car.hp * .45f, 65);
                    Advance();
                }
            }
        }

        static List<object> Node(Vector2Int n) => new List<object> { (long)n.x, (long)n.y };

        public JObject Snapshot()
        {
            JObject vehicle = null;
            if (car != null && !car.dead)
            {
                var c = car; vehicle = new JObject();
                vehicle["kind"] = c.kind; vehicle["tint"] = c.tint; vehicle["x"] = c.x; vehicle["z"] = c.z; vehicle["yaw"] = c.yaw;
                vehicle["hp"] = c.hp; vehicle["max_hp"] = c.maxHp; vehicle["moving"] = c.role == "courier";
                vehicle["previous"] = Node(c.nodeFrom); vehicle["next"] = c.nodeTo != null ? Node(c.nodeTo.Value) : null;
            }
            var sorted = new List<int>(seals); sorted.Sort();
            var sealList = new List<object>(); foreach (int n in sorted) sealList.Add((long)n);
            var o = new JObject();
            o["job"] = (long)(index + 5); o["stage"] = (long)m.stage; o["timer"] = m.timeLeft.HasValue ? (object)m.timeLeft.Value : null;
            o["vehicle"] = vehicle; o["seals"] = sealList; o["dial"] = (long)dialStep; o["channel"] = (long)channel; o["cargo"] = cargoFloor;
            return o;
        }

        /// <summary>A saved route node, when it still names a junction of the road graph.</summary>
        Vector2Int? RouteNode(object value)
        {
            if (!(value is List<object> pair) || pair.Count != 2) return null;
            if (!Json.IsInt(pair[0], out long x) || !Json.IsInt(pair[1], out long z)) return null;
            var n = new Vector2Int((int)x, (int)z);
            return g.world.links.ContainsKey(n) ? n : (Vector2Int?)null;
        }

        public void Restore(JObject data)
        {
            // Rebuild only this stage. No stage-completion effects, payments or heat triggers are replayed.
            int i = (int)Mathx.Clamp(Json.Int(data["stage"]), 0, plan.Length - 1);
            var original = car;
            if (original != null && original != g.car)
            {
                g.population.cars.Remove(original); original.view.node.Remove();
            }
            car = null;
            seals = new HashSet<int>();
            foreach (var n in Json.Iterate(data.Get("seals", new List<object>())))
                if (Json.IsInt(n, out long sv) && (sv == 0 || sv == 1)) seals.Add((int)sv);
            Begin(i);
            m.timeLeft = data.Get("timer") == null ? (float?)null : (float)Math.Max(.1, Json.Number(data["timer"]));
            cargoFloor = (float)Math.Max(0.0, Json.Number(data.Get("cargo", 0L)));
            long ch = Json.Int(data.Get("channel", 0L)); channel = (int)(((ch % 4) + 4) % 4);
            if (Current.mode == "dial") dialStep = (int)Mathx.Clamp(Json.Int(data.Get("dial", 0L)), 0, Current.dial.Length - 1);
            var saved = data.Get("vehicle");
            if (!Json.Truthy(saved)) return;
            var v = (JObject)saved;
            float vx = (float)Json.Number(v["x"]), vz = (float)Json.Number(v["z"]), vyaw = (float)Json.Number(v["yaw"]);
            if (car == null) car = g.population.Car((string)v["kind"], vx, vz, vyaw, "parked", (string)v["tint"]);
            var c = car; c.x = vx; c.z = vz; c.yaw = vyaw;
            c.y = g.world.Ground(c.x, c.z); c.hp = (float)Json.Number(v["hp"]); c.maxHp = (float)Json.Number(v["max_hp"]);
            c.special = true; c.occupied = Json.Truthy(v.Get("moving")); c.role = c.occupied ? "courier" : "parked";
            if (c.occupied)
            {
                Vector2Int? previous = RouteNode(v.Get("previous")), next = RouteNode(v.Get("next"));
                // A route with no valid start is rebuilt from the nearest junction on the next traffic step.
                if (previous != null) c.nodeFrom = previous.Value;
                c.nodeTo = previous != null ? next : null;
                c.cruise = 7.2f;
            }
            c.view.Update(c, (float)g.clock);
            c.view.SetWear(Mathx.Clamp(1 - c.hp / c.maxHp, 0, 1));
            if (Current.mode == "take" || Current.mode == "moving") m.target = new Vector2(c.x, c.z);
        }
    }
}
