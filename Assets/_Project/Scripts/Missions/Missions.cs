using System;
using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>missions.Job: one dispatch-board contract.</summary>
    public sealed class Job
    {
        public readonly string name, contact, tagline; public readonly int reward, minutes;
        public Job(string name, string contact, string tagline, int reward, int minutes)
        {
            this.name = name; this.contact = contact; this.tagline = tagline; this.reward = reward; this.minutes = minutes;
        }
    }

    /// <summary>missions.py: street contracts and the second dispatch board. Each contract owns and cleans up its temporary actors.</summary>
    public sealed class Missions
    {
        public static readonly Job[] JOBS = BuildJobs();

        static Job[] BuildJobs()
        {
            var jobs = new List<Job>
            {
                new Job("Door 28", "Don Culo / Las Palmas", "A doorbell, a missing dog and a $300 favor.", 300, 6),
                new Job("Dirty receipt", "Inez / Back office", "Collect the cash and lose the tail before reaching the garage.", 850, 5),
                new Job("The midnight loop", "Vega / Slipstream", "Beat two local drivers on a circuit across Pelican Channel.", 1100, 4),
                new Job("Dockside static", "Sol / Night desk", "Silence the port crew and take their transmitter.", 1400, 5),
                new Job("Pink slip", "Inez / Back office", "Take a marked coupe through a county lockdown.", 2200, 5),
            };
            jobs.AddRange(Heists.STORIES);
            return jobs.ToArray();
        }

        public static readonly Vector2[] RACE =
        {
            new Vector2(288, -8), new Vector2(288, 192), new Vector2(160, 192), new Vector2(64, 192),
            new Vector2(64, 0), new Vector2(160, 0), new Vector2(288, 0), new Vector2(288, -64),
        };
        public static readonly Vector2 BANK = new Vector2(-64, 72), DOCK = new Vector2(-64, -204), TRANSMITTER = new Vector2(-71, -204);
        public static readonly Vector2 FINAL_CAR = new Vector2(-127, -252), FINAL_EXIT = new Vector2(225, 252);

        public readonly County g;
        public int? active; public int stage; public Vector2? target;
        public string instruction = ""; public float? timeLeft;
        public List<Pedestrian> guards = new List<Pedestrian>(); public List<Vehicle> rivals = new List<Vehicle>();
        public HeistRun heist; public DogRun dogJob;
        public Dictionary<Vehicle, int> raceProgress = new Dictionary<Vehicle, int>();
        public Vehicle vip; public int place = 1; public int last = -1;
        public string result = "", resultHeading = ""; public bool success, bag; public float raceCountdown;

        public Missions(County g) { this.g = g; }

        public void Set(int stage, string text, Vector2? target = null)
        {
            this.stage = stage; instruction = text; this.target = target;
        }

        public MissionDog companion
        {
            get
            {
                var dog = dogJob?.dog;
                return dog != null && !(dog.dead || dog.gone) ? dog : null;
            }
        }

        public string Door28Prompt()
        {
            var car = g.car;
            if (car != null && (active == null || (dogJob != null && (stage == 0 || stage == 8))))
                if (Mathf.Abs(car.speed) < 3 && car.z < Sites.BELL.y + 1 && Dist(g.pos, Sites.BELL) < 17)
                    return "F  Exit car  /  E at green door 28";
            if (dogJob != null) return dogJob.Prompt();
            if (Sites.AtDoor28(g)) return active == null ? Sites.RING_BELL : "Door 28  /  Finish your current contract first";
            return "";
        }

        public bool InteractDoor28()
        {
            if (dogJob == null)
            {
                if (!Sites.AtDoor28(g)) return false;
                if (active != null)
                {
                    g.Notice("Finish your current contract or drop it in the pause menu.", 3);
                    return true;
                }
                Start(0, announce: false);
            }
            // A walk-up starts the contract and rings the bell on this same keypress.
            return dogJob.Interact();
        }

        public void Start(int index, bool announce = true)
        {
            Cleanup(); active = index; last = index; bag = false;
            timeLeft = null; g.mode = "play";
            if (index == 0) dogJob = new DogRun(this);
            else if (index == 1) Set(0, "Collect the cash at the Crown Financial loading bay.", BANK);
            else if (index == 2) Set(0, "Bring a car to the starting grid on Ocean Drive.", new Vector2(288, -64));
            else if (index == 3) Set(0, "Meet Sol at the port entrance.", DOCK);
            else if (index == 4)
            {
                vip = g.population.Car("coupe", FINAL_CAR.x, FINAL_CAR.y, 0, "parked", "d972ae");
                vip.special = true; vip.occupied = false;
                vip.hp = vip.maxHp = 185;
                Set(0, "Find the reinforced rose Caldera at Port Meridian.", FINAL_CAR);
            }
            else heist = new HeistRun(this, index);
            if (announce)
            {
                g.Notice(JOBS[index].name.ToUpperInvariant(), 2.7f); g.audio.Play("chime", .45f);
            }
        }

        public void Cleanup()
        {
            if (dogJob != null) { dogJob.Close(); dogJob = null; }
            if (heist != null) { heist.ClearSites(); heist.ReleaseCar(); heist = null; }
            foreach (var c in rivals)
            {
                if (c == g.car) { c.special = false; continue; }
                c.special = false;
                if (!c.dead) { c.role = "traffic"; c.waypoint = null; }
            }
            rivals = new List<Vehicle>(); raceProgress = new Dictionary<Vehicle, int>(); raceCountdown = 0;
            foreach (var p in guards)
                if (!p.dead) { p.role = "walker"; p.panic = 4; }
            guards = new List<Pedestrian>();
            if (vip != null) vip.special = false;
            vip = null;
        }

        public void End(bool win, string detail, string headline = null)
        {
            if (active == null) return;
            int index = active.Value; last = index;
            success = win; result = detail;
            resultHeading = !string.IsNullOrEmpty(headline) ? headline : (win ? "CONTRACT CLEARED" : "CONTRACT CLOSED");
            if (win)
            {
                g.cash += JOBS[index].reward;
                if (!g.completed.Contains(index)) g.completed.Add(index);
                g.audio.Play("chime", .62f);
                if (index == 4) g.wanted.Reset();
            }
            Cleanup(); active = null; target = null; timeLeft = null;
            g.mode = "result"; g.Save(); g.SyncMouse();
        }

        public void Cancel()
        {
            if (active != null) End(false, "Contract dropped. The dispatch line stays open.");
        }

        public void RaceBegin()
        {
            var player = g.car;
            player.x = 293; player.z = -66; player.yaw = 0;
            player.y = g.world.Ground(player.x, player.z);
            player.vx = player.vz = player.vy = player.speed = player.steer = 0;
            player.view.Update(player, (float)g.clock);
            g.camYaw = 0;
            var grid = new[] { new Vector2(284.8f, -65), new Vector2(289.1f, -65) };
            for (int i = 0; i < grid.Length; i++)
            {
                var c = g.population.Car(i == 0 ? "coupe" : "sedan", grid[i].x, grid[i].y, 0, "rival");
                c.special = true; c.waypoint = RACE[0]; c.nodeFrom = new Vector2Int(288, -64); c.nodeTo = new Vector2Int(288, 0);
                c.cruise = 17.1f + i * 1.65f; rivals.Add(c); raceProgress[c] = 0;
            }
            Set(1, "Pass all eight turquoise gates. Finish first.", RACE[0]);
            timeLeft = 190; raceCountdown = 3.0f;
        }

        public void Tick(float dt)
        {
            var i = active;
            if (i == null) return;
            if (raceCountdown > 0)
            {
                raceCountdown = Mathf.Max(0, raceCountdown - dt);
                instruction = "On the grid  /  " + Math.Max(1, (int)(raceCountdown + .99));
                if (raceCountdown == 0)
                {
                    g.Notice("GO  /  Cross all eight gates", 1.2f); g.audio.Play("chime", .44f);
                }
                return;
            }
            if (timeLeft != null)
            {
                timeLeft -= dt;
                if (timeLeft <= 0)
                {
                    // Owner adjustment: Door 28 gives ten minutes from the briefing to get back to Don.
                    if (dogJob != null) End(false, "You didn't make it back to Don within ten minutes.", "MISSION FAILED");
                    else End(false, "The clock ran out.");
                    return;
                }
            }
            if (heist != null) { heist.Tick(dt); return; }
            var p = g.pos; var car = g.car;
            bool near(Vector2 t, float r = 9) => Dist(p, t) < r;
            if (dogJob != null) { dogJob.Tick(dt); return; }
            if (i == 1)
            {
                if (stage == 0 && near(BANK))
                {
                    bag = true; g.wanted.Require(2);
                    Set(1, "Get into a car and shake the two-star pursuit.", World.GARAGE);
                    g.Notice("Cash collected  /  county alerted", 2);
                }
                else if (stage == 1 && car != null && g.wanted.Stars == 0)
                    Set(2, "Deliver the cash to the Calle Sol garage.", World.GARAGE);
                else if (stage == 2 && car != null && near(World.GARAGE) && g.wanted.Stars == 0)
                    End(true, "Inez counted every bill.");
            }
            else if (i == 2)
            {
                if (stage == 0)
                {
                    if (car != null && near(new Vector2(288, -64), 12)) RaceBegin();
                    return;
                }
                foreach (var c in rivals)
                {
                    int progress = raceProgress[c];
                    if (c.dead || c.role != "rival" || progress >= RACE.Length) continue;
                    if (Dist(new Vector2(c.x, c.z), RACE[progress]) < 11)
                    {
                        progress += 1; raceProgress[c] = progress;
                        if (progress < RACE.Length) c.waypoint = RACE[progress];
                        else { End(false, "A rival crossed the finish first."); return; }
                    }
                }
                int r = stage - 1, ahead = 0;
                foreach (var kv in raceProgress)
                {
                    var c = kv.Key; int v = kv.Value;
                    if (c.dead || c.role != "rival") continue;
                    if (v > r || (v == r && Dist(new Vector2(c.x, c.z), RACE[r]) < Dist(p, RACE[r]))) ahead++;
                }
                place = 1 + ahead;
                instruction = $"Checkpoint {r + 1} / 8     Position {place} / 3";
                if (car != null && near(RACE[r], 11))
                {
                    if (r + 1 == RACE.Length) { End(true, "First across the line at Miramar."); return; }
                    Set(stage + 1, $"Checkpoint {r + 2} / 8  •  Position {place} / 3", RACE[r + 1]);
                    g.audio.Play("chime", .27f);
                }
            }
            else if (i == 3)
            {
                if (stage == 0 && near(DOCK, 14))
                {
                    guards = new List<Pedestrian>();
                    foreach (var (x, z) in new[] { (-72f, -215f), (-57f, -220f), (-70f, -237f) }) guards.Add(g.population.Ped(x, z, "guard"));
                    Set(1, "Clear the port crew. Use cover between shots.", new Vector2(-64, -222));
                    g.Notice("Ambush at Port Meridian", 2);
                }
                else if (stage == 1)
                {
                    var live = guards.FindAll(q => !q.dead);
                    instruction = $"Clear the port crew  /  {live.Count} remaining";
                    if (live.Count > 0) target = new Vector2(live[0].x, live[0].z);
                    else Set(2, "Collect the transmitter at the yellow marker.", TRANSMITTER);
                }
                else if (stage == 2 && near(TRANSMITTER, 6)) End(true, "Sol has the frequency back.");
            }
            else
            {
                if (vip == null || vip.dead) { End(false, "The marked Caldera was lost."); return; }
                if (stage == 0 && car == vip)
                {
                    g.wanted.Require(4); timeLeft = 130;
                    Set(1, "Cross the south causeway in the marked Caldera.", new Vector2(112, -192));
                }
                else if (stage == 1 && car == vip && near(new Vector2(112, -192), 13))
                    Set(2, "Deliver the Caldera to the north beach handoff.", FINAL_EXIT);
                else if (stage == 2 && car == vip && near(FINAL_EXIT, 11))
                    End(true, "The Caldera is off the county register.");
            }
        }
    }
}
