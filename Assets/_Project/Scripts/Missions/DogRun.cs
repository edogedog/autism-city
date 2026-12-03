using System.Collections.Generic;
using UnityEngine;
using static SundownCounty.Mathx;

namespace SundownCounty
{
    /// <summary>door28_job.DogRun: Door 28. The three driving legs, companion and encounter belong to one contract.
    /// Owner adjustments: the Fuentes crew wait in the alley behind Club La Cueva; "Vengeance" plays from the moment the
    /// player gets control until he is back at door 28; the player has ten minutes to get back to Don; returning plays the
    /// salud scene instead of ending on the doorstep.</summary>
    public sealed class DogRun
    {
        public const string MUSIC = "Audio/story/vengeance";
        public const float MUSIC_GAIN = .46f, MUSIC_DUCKED = .24f, TIME_LIMIT = 600f;

        readonly Missions m; readonly County g;
        public RecordedTake take;
        public ICinematic scene; public MissionDog dog; public readonly List<Pedestrian> rivals = new List<Pedestrian>();
        public FuentesEncounter encounter; public bool manualPause;
        AudioSource music; float musicGain; float overrun;

        static Vector2 DogSeat => new Vector2(Sites.PET.x - .94f, Sites.PET.y - .55f);

        public DogRun(Missions missions)
        {
            m = missions; g = missions.g; take = new RecordedTake(g);
            m.Set(0, "Go to Las Palmas. Press E at green door 28.", Sites.BELL);
        }

        bool At(Vector2 point, float radius)
            => !(g.car != null || g.down != null || g.entry.target != null || g.respawnTime != 0)
               && Mathf.Abs(g.py - g.world.Ground(point.x, point.y)) < 1.05f && Dist(g.pos, point) < radius;

        public string Prompt()
        {
            int stage = m.stage;
            if ((stage == 0 || stage == 8) && Sites.AtDoor28(g)) return stage == 0 ? Sites.RING_BELL : "E  Open door 28 and collect your $300";
            if (stage == 2 && At(Sites.PET, 2.6f)) return "E  Pick up Chispa";
            if (stage == 5 && At(Sites.PORCH, 2.55f)) return DogNear() ? "E  Let Chispa in" : "Wait for Chispa at the door";
            return "";
        }

        bool DogNear() => dog != null && dog.aboard == null && Dist(new Vector2(dog.x, dog.z), Sites.PORCH) < 4.0f;

        public bool Interact()
        {
            string prompt = Prompt();
            if (prompt == "") return false;
            int stage = m.stage;
            if (stage == 0)
            {
                var opening = new DoorScene(g, take); scene = opening; overrun = 0;
                g.CameraFrame(0, true); g.hud.Draw(0, true);
                opening.Begin();
            }
            else if (stage == 2)
            {
                dog.bonded = true; dog.Bark("dog_pickup", .76f);
                m.Set(3, "Take Chispa to a car. He rides in the passenger seat.", Sites.Curb(Sites.PET_LOT));
                g.Notice("Chispa is following you", 2.2f);
            }
            else if (stage == 5 && DogNear())
            {
                encounter = new FuentesEncounter(g, dog, rivals);
                m.Set(6, "Chispa is at the door. Keep him alive.");
            }
            else if (stage == 8)
            {
                // Back in time: the clock stops and the music goes as the door opens.
                m.timeLeft = null;
                take.Stop(); take = new RecordedTake(g, RecordedTake.SALUD, 11.154f, 0f);
                var ending = new SaludScene(g, take); scene = ending; overrun = 0;
                g.CameraFrame(0, true); g.hud.Draw(0, true);
                ending.Begin();
            }
            return true;
        }

        public void AdvanceScene(float seconds, bool focused)
        {
            if (scene == null) return;
            take.SetPaused(!focused || manualPause);
            float t = take.Advance(seconds);
            // A scene may hold a few beats after its recording ends.
            if (t >= take.duration && !take.paused) overrun += Mathf.Max(0, seconds);
            float clock = Mathf.Min(scene.Length, t + overrun);
            if (scene is SaludScene && music != null)
            {
                musicGain = Mathf.Max(0, musicGain - seconds * .75f);
                g.audio.SetDedicatedGain(MUSIC, musicGain);
                if (musicGain <= 0) { music.Stop(); music = null; }
            }
            scene.Pose(clock);
            if (clock < scene.Length) return;
            var finished = scene; scene = null;
            if (finished is SaludScene)
            {
                finished.Close();
                m.End(true, "Don made good on the $300 he promised.", "MISSION PASSED");
                return;
            }
            dog = new MissionDog(g, DogSeat.x, DogSeat.y, DogLost);
            m.Set(1, "Drive to Good Dog Pet Supply across Pelican Channel.", Sites.Curb(Sites.PET_LOT));
            finished.Close(); g.Notice("Good Dog Pet Supply  /  GPS updated", 2.3f);
            m.timeLeft = TIME_LIMIT;
            StartMusic();
        }

        /// <summary>Capture and test support: jump the contract to a later stage with the state that stage expects.</summary>
        public void SkipTo(int stage)
        {
            if (scene != null) { var open = scene; scene = null; open.Close(); }
            if (stage == 5)
            {
                var at = Sites.Club(-.7f, -1.7f);
                if (dog == null) dog = new MissionDog(g, at.x, at.y, DogLost);
                dog.bonded = true;
                g.px = Sites.PORCH.x; g.pz = Sites.PORCH.y; g.py = g.world.Ground(g.px, g.pz); g.yaw = g.camYaw = -90;
                m.timeLeft = TIME_LIMIT;
                m.Set(5, "Park. Walk Chispa up the alley to the back door by the dumpster.", Sites.PORCH);
            }
            else if (stage == 8)
            {
                m.timeLeft = null;
                g.px = Sites.BELL.x; g.pz = Sites.BELL.y; g.py = g.world.Ground(g.px, g.pz); g.yaw = g.camYaw = 0;
                m.Set(8, "Park and open door 28 to collect your $300.", Sites.BELL);
            }
        }

        void StartMusic()
        {
            if (g.audio.muted || g.offscreen) return;
            music = g.audio.Dedicated(MUSIC, Sound.Channel.Music, MUSIC_GAIN);
            if (music == null) return;
            musicGain = MUSIC_GAIN; music.loop = true; music.time = 0; music.Play();
        }

        void DogLost()
        {
            if (m.dogJob == this) m.End(false, "Chispa was killed.", "MISSION FAILED");
        }

        public void Tick(float dt)
        {
            int stage = m.stage; var c = g.car;
            if (music != null)
            {
                // Duck under spoken lines.
                float want = g.audio.Voicing ? MUSIC_DUCKED : MUSIC_GAIN;
                musicGain += (want - musicGain) * Mathf.Min(1, dt * 3.5f);
                g.audio.SetDedicatedGain(MUSIC, musicGain);
            }
            if (dog != null && !dog.gone)
            {
                dog.Animate(dt);
                if (!dog.released)
                {
                    if (dog.bonded) dog.Follow(dt);
                    else dog.WalkTo(DogSeat, dt);
                }
            }
            if (encounter != null && stage != 6) encounter.Linger(dt);
            if (stage == 1 && c != null && Dist(g.pos, Sites.Curb(Sites.PET_LOT)) < 16)
                m.Set(2, "Park and collect Chispa at the Good Dog pickup window.", Sites.PET);
            else if (stage == 3 && c != null && dog.aboard != null)
                m.Set(4, "Drive Chispa to Club La Cueva on Calle Sol.", Sites.CLUB_CURB);
            else if (stage == 4 && c != null && dog.aboard == c && Dist(g.pos, Sites.CLUB_CURB) < 16)
                m.Set(5, "Park. Walk Chispa up the alley to the back door by the dumpster.", Sites.PORCH);
            else if (stage == 6)
            {
                encounter.Tick(dt);
                if (encounter.phase != "fight") return;
                var live = rivals.FindAll(p => !p.dead);
                if (live.Count > 0 || !encounter.reinforced)
                {
                    int left = live.Count + (encounter.reinforced ? 0 : 1);
                    m.instruction = "Stand your ground  /  " + left + " of the Fuentes crew left";
                    m.target = live.Count > 0 ? new Vector2(live[0].x, live[0].z) : Sites.FIRE_STEP;
                }
                else
                {
                    m.Set(7, "Drive back to Las Palmas to collect your $300.", Sites.Curb(Sites.APARTMENT_LOT));
                    g.Notice("Return to Don  /  GPS updated", 2);
                }
            }
            else if (stage == 7 && c != null && Dist(g.pos, Sites.Curb(Sites.APARTMENT_LOT)) < 16)
                m.Set(8, "Park and open door 28 to collect your $300.", Sites.BELL);
        }

        public void Close()
        {
            if (scene != null)
            {
                var open = scene; scene = null; open.Close();
            }
            take.Stop();
            if (music != null) { music.Stop(); music = null; }
            g.audio.StopDedicated(MUSIC);
            if (dog != null) { dog.Disappear(); dog = null; }
            if (encounter != null)
            {
                g.city.fuentesDoor.Reset(g.pos.x, g.pos.y); encounter.Dispose(); encounter = null;
            }
            foreach (var p in rivals)
            {
                if (p.ragdoll != null) p.ragdoll.Remove();
                p.view.node.Remove();
                g.population.peds.Remove(p);
            }
            rivals.Clear();
        }
    }
}
