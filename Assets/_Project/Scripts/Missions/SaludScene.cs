using System;
using UnityEngine;
using static SundownCounty.Mat;
using static SundownCounty.PeopleDetail;

namespace SundownCounty
{
    /// <summary>Owner adjustment: the end of Door 28. Seen from inside the apartment, the player opens door 28 and steps in;
    /// Don comes over, grabs his shoulder hard, presses a shot glass into his hand and pours tequila while he rambles and
    /// laughs through the recorded "salud" take. On "Salud!" they clink glasses and drink, and the contract is passed.
    /// Positions are local to door 28 (the same frame as DoorScene), seconds follow the recording.</summary>
    public sealed class SaludScene : ICinematic
    {
        public const float END = 12.45f;
        // Cues in the take.
        const float GRAB = 2.5f, LET_GO = 3.9f, POCKET = 4.15f, HANDOVER = 4.65f, POUR_A = 4.8f, POUR_B = 6.0f,
                    SECOND = 6.1f, POUR2_A = 6.55f, POUR2_B = 7.6f, RAISE = 9.75f, CLINK = 10.4f, DRINK = 10.6f, DOWN = 11.4f;
        public static readonly float[] CUTS = { 0f, 2.35f, 4.05f, 6.15f, 9.70f };
        const float MOUTH = .19f;

        static readonly Vector2 PLAYER_FROM = new Vector2(.05f, -.75f), PLAYER_TO = new Vector2(-.05f, 1.15f);
        static readonly Vector2 DON_FROM = new Vector2(.95f, 3.7f), DON_TO = new Vector2(.10f, 1.78f);
        // Player right-wrist targets (body-local, facing +Z).
        static readonly Vector3 HANG = new Vector3(.28f, .90f, .07f), HAND = new Vector3(.2f, 1.1f, .3f), CHEST = new Vector3(.17f, 1.13f, .27f),
                                UP = new Vector3(.2f, 1.46f, .4f), LIPS = new Vector3(.06f, 1.48f, .25f), LOW = new Vector3(.22f, 1.02f, .22f),
                                DOOR_PUSH = new Vector3(-.12f, 1.06f, .48f), LEFT_HANG = new Vector3(-.28f, .90f, .07f);
        // Don's wrist targets (body-local).
        static readonly Vector3 REST_L = new Vector3(-.30f, 1.0f, .17f), REST_R = new Vector3(.32f, .94f, .10f), POCKET_R = new Vector3(.24f, .98f, .13f),
                                HOLD2 = new Vector3(.17f, 1.12f, .33f), RAISE_R = new Vector3(.22f, 1.52f, .42f), LIPS_R = new Vector3(.05f, 1.47f, .25f),
                                LOW_R = new Vector3(.25f, 1.08f, .28f);

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Ease(float a, float b, float t) => DoorScene.Ease(a, b, t);
        static Vector3 Mix(Vector3 a, Vector3 b, float u) => a + (b - a) * u;
        static Vector3 Into(Vector3 target, Vector3 pos, float yaw) => Quaternion.Euler(0, -yaw, 0) * (target - pos);
        static Vector3 Out(Vector3 local, Vector3 pos, float yaw) => pos + Quaternion.Euler(0, yaw, 0) * local;

        static void TequilaBottle(Batch m)
        {
            // Origin at the grip, mouth MOUTH above it.
            Loft(m, 0, 0, new[] { (-.125f, .036f, .036f, 0f), (-.12f, .043f, .043f, 0f), (.045f, .043f, .043f, 0f), (.075f, .036f, .036f, 0f),
                (.1f, .016f, .016f, 0f), (.168f, .014f, .014f, 0f), (.172f, .017f, .017f, 0f), (.185f, .017f, .017f, 0f) }, "d6e6df", GLASS, 16);
            Loft(m, 0, 0, new[] { (-.118f, .039f, .039f, 0f), (.02f, .039f, .039f, 0f) }, "d79a3c", PAINT, 14);
            Loft(m, 0, 0, new[] { (-.085f, .0442f, .0442f, 0f), (-.01f, .0442f, .0442f, 0f) }, "efe3c2", PAINT, 16);
            Loft(m, 0, 0, new[] { (-.07f, .0446f, .0446f, 0f), (-.055f, .0446f, .0446f, 0f) }, "b8362f", PAINT, 16);
            Loft(m, 0, 0, new[] { (-.03f, .0446f, .0446f, 0f), (-.022f, .0446f, .0446f, 0f) }, "3f7a46", PAINT, 16);
            m.Tube(V(0, .178f, 0), V(0, .2f, 0), .019f, .018f, "6b3a22", PAINT, 10);
        }

        static void ShotGlass(Batch m)
        {
            m.Tube(V(0, 0, 0), V(0, .012f, 0), .021f, .0215f, "e3ece9", GLASS, 12);
            Loft(m, 0, 0, new[] { (.012f, .0215f, .0215f, 0f), (.064f, .026f, .026f, 0f) }, "e3ece9", GLASS, 14);
            Loft(m, 0, 0, new[] { (.063f, .0262f, .0262f, 0f), (.066f, .0262f, .0262f, 0f) }, "f4f8f6", GLASS, 14);
        }

        readonly County g; readonly RecordedTake take;
        readonly GameObject stage; readonly Don don;
        readonly GameObject bottle, stream; readonly GameObject[] glasses = new GameObject[2], fills = new GameObject[2];
        readonly ShaderSwap castStage = new ShaderSwap(), castPlayer = new ShaderSwap();
        public bool closedInterior => false;
        public float Length => Mathf.Max(END, take.duration + .9f);
        public float t { get; private set; }
        public int shot;
        float lastCue = -1;

        public SaludScene(County g, RecordedTake take)
        {
            this.g = g; this.take = take;
            stage = Geo.Node("Door 28 salud", g.renderer.root); stage.SetPos(Sites.AX, .13f, Sites.AZ);
            don = new Don(stage); don.glass.Hide();
            bottle = Actors.Shared("tequila bottle#salud", () => { var m = new Batch(); TequilaBottle(m); return m; }).CopyTo(stage);
            for (int i = 0; i < 2; i++)
            {
                glasses[i] = Actors.Shared("shot glass#salud", () => { var m = new Batch(); ShotGlass(m); return m; }).CopyTo(stage);
                fills[i] = Actors.Shared("tequila shot#salud", () => { var m = new Batch(); m.Tube(V(0, 0, 0), V(0, 1, 0), .0195f, .021f, "d99b39", PAINT, 12); return m; }).CopyTo(glasses[i]);
                fills[i].SetPos(0, .012f, 0);
            }
            stream = Actors.Shared("tequila stream#salud", () => { var m = new Batch(); m.Tube(V(0, 0, 0), V(0, 0, 1), .0045f, .0035f, "e0a64a", PAINT, 6); return m; }).CopyTo(stage);
            stream.Hide();
            castStage.Apply(stage); castPlayer.Apply(g.player.node);
            g.ResetActions(); g.audio.Stop(); g.subtitle = ""; g.subtitleUntil = g.clock; g.toastTime = 0;
            g.SetMode("cinematic"); g.marker.Hide(); g.gate.Hide();
            g.player.node.Show(); g.CameraMask(g.player.node, true);
            Pose(0);
        }

        public void Begin() => take.Start();

        // ---- blocking ----

        static Vector3 PlayerAt(float t)
        {
            var p = Vector2.Lerp(PLAYER_FROM, PLAYER_TO, Ease(.6f, 2.2f, t));
            return new Vector3(p.x, 0, p.y);
        }

        static Vector3 DonAt(float t)
        {
            var p = Vector2.Lerp(DON_FROM, DON_TO, Ease(.8f, 2.5f, t));
            return new Vector3(p.x, 0, p.y);
        }

        static float Facing(Vector3 from, Vector3 to) => Mathx.Heading(to.x - from.x, to.z - from.z);

        static float Blend(float a, float b, float u) => a + Mathx.AngleDiff(b, a) * u;

        /// <summary>Where the clink happens: between them, at chest height.</summary>
        static Vector3 ClinkPoint(Vector3 player, Vector3 don) => new Vector3((player.x + don.x) / 2 + .03f, 1.43f, (player.z + don.z) / 2);

        Vector3 PlayerWrist(float t, Vector3 pos, float yaw, out bool held)
        {
            held = t >= POCKET + .15f;
            if (t < POCKET + .15f) return HANG;
            var clink = Into(ClinkPoint(pos, DonAt(t)), pos, yaw);
            if (t < HANDOVER) return Mix(HANG, HAND, Ease(POCKET + .15f, HANDOVER - .05f, t));
            if (t < SECOND) return HAND + V(0, .006f * Mathf.Sin(t * 5), 0);
            if (t < RAISE) return Mix(HAND, CHEST, Ease(SECOND, SECOND + .5f, t)) + V(.01f * Mathf.Sin(t * 2.3f), .008f * Mathf.Sin(t * 3.1f), 0);
            if (t < CLINK - .2f) return Mix(CHEST, UP, Ease(RAISE, CLINK - .25f, t));
            if (t < DRINK) return Mix(UP, clink, Ease(CLINK - .2f, CLINK - .02f, t));
            if (t < DOWN) return Mix(clink, LIPS, Ease(DRINK, DRINK + .35f, t));
            return Mix(LIPS, LOW, Ease(DOWN, DOWN + .5f, t));
        }

        Vector3 DonRight(float t, Vector3 pos, float yaw, Vector3 shoulder, Vector3 handover, Vector3 clink)
        {
            float shake = Ease(GRAB + .25f, GRAB + .4f, t) * (1 - Ease(LET_GO - .2f, LET_GO, t));
            var grip = shoulder + V(0, .018f * Mathf.Sin(t * 21) * shake, .012f * Mathf.Sin(t * 17 + 1) * shake);
            if (t < GRAB) return REST_R + V(0, 0, .04f * Mathf.Sin(t * 8.9f) * Ease(.8f, 1.1f, t) * (1 - Ease(2.2f, 2.5f, t)));
            if (t < LET_GO) return Mix(REST_R, grip, Ease(GRAB, GRAB + .25f, t));
            if (t < POCKET) return Mix(grip, POCKET_R, Ease(LET_GO, POCKET, t));
            if (t < HANDOVER) return Mix(POCKET_R, handover, Ease(POCKET + .05f, HANDOVER, t));
            if (t < SECOND) return Mix(handover, POCKET_R, Ease(HANDOVER + .1f, SECOND, t));
            if (t < POUR2_A) return Mix(POCKET_R, HOLD2, Ease(SECOND, POUR2_A, t));
            if (t < RAISE)
            {
                // Rambling with the glass: emphatic little beats on the words.
                float beat = Ease(POUR2_B, POUR2_B + .4f, t);
                return HOLD2 + V(.05f * Mathf.Sin(t * 3.7f), .07f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.3f), .03f * Mathf.Sin(t * 2.9f)) * beat;
            }
            if (t < CLINK - .2f) return Mix(HOLD2, RAISE_R, Ease(RAISE, CLINK - .25f, t));
            if (t < DRINK) return Mix(RAISE_R, clink, Ease(CLINK - .2f, CLINK - .02f, t));
            if (t < DOWN) return Mix(clink, LIPS_R, Ease(DRINK, DRINK + .35f, t));
            return Mix(LIPS_R, LOW_R, Ease(DOWN, DOWN + .55f, t));
        }

        /// <summary>The left wrist that hangs the bottle mouth just over a glass, and the bottle's axis at full tilt.</summary>
        static Vector3 PourWrist(Vector3 glassTop, Vector3 pos, float yaw, out Vector3 axis)
        {
            var side = glassTop - pos; side.y = 0; side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.forward;
            const float tilt = 118 * Mathf.Deg2Rad;
            axis = (side * Mathf.Sin(tilt) + Vector3.up * Mathf.Cos(tilt)).normalized;
            var mouth = glassTop + Vector3.up * .06f - side * .012f;
            return Into(mouth - axis * MOUTH, pos, yaw);
        }

        Vector3 Local(Vector3 world) => world - stage.transform.position;

        static Vector3 GripPoint(Transform palm) => palm.TransformPoint(0, -.02f, .045f);

        void PlaceGlass(int i, Vector3 grip, float fill, Vector3? drinker, float tip)
        {
            var axis = Vector3.up;
            if (drinker.HasValue && tip > 0)
            {
                var toward = drinker.Value - grip; toward.y = 0;
                if (toward.sqrMagnitude > 1e-6f) axis = Vector3.Slerp(Vector3.up, toward.normalized, .88f * tip);
            }
            glasses[i].Show();
            glasses[i].transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            glasses[i].transform.localPosition = grip - axis * .028f;
            fills[i].SetScale(1, Mathf.Max(.0005f, fill * .046f), 1);
            if (fill <= .001f) fills[i].Hide(); else fills[i].Show();
        }

        public void Pose(float t)
        {
            this.t = t; shot = Mathf.Max(0, Array.FindLastIndex(CUTS, c => c <= t));
            Cue(t);
            g.city.donDoor.SetH(100 * Ease(.15f, .95f, t));
            var pPos = PlayerAt(t); var dPos = DonAt(t);
            float pYaw = Blend(0, Facing(pPos, DON_TO), Ease(1.9f, 2.5f, t));
            float walkYaw = Facing(V(DON_FROM.x, 0, DON_FROM.y), V(DON_TO.x, 0, DON_TO.y));
            float dYaw = Blend(walkYaw, Facing(dPos, pPos), Ease(2.1f, 2.6f, t));
            float drinkTip = Ease(DRINK + .2f, DRINK + .5f, t) * (1 - Ease(DOWN, DOWN + .35f, t));

            // The player: pushes the door, walks in, takes the glass, toasts and drinks.
            var stagePos = stage.transform.position;
            var pWorld = stagePos + pPos;
            float moving = Ease(.55f, .8f, t) * (1 - Ease(1.95f, 2.25f, t));
            float push = Ease(.05f, .3f, t) * (1 - Ease(.85f, 1.25f, t));
            var right = PlayerWrist(t, pPos, pYaw, out bool holding);
            g.player.Pose(pWorld.x, pWorld.y, pWorld.z, pYaw, t * 8.5f, moving, wrist: right, leftWrist: Mix(LEFT_HANG, DOOR_PUSH, push));
            float grabbed = Ease(GRAB + .2f, GRAB + .35f, t) * (1 - Ease(LET_GO - .15f, LET_GO + .1f, t));
            g.player.rig.SetR(3.2f * grabbed * Mathf.Sin(t * 21) + (float)(Math.Sin(t * 1.8) * .6));
            g.player.rig.SetP(-2.5f * grabbed + 13 * drinkTip);
            g.player.rig.SetH((float)(Math.Sin(t * 1.37) * 2));
            var playerGrip = Local(GripPoint(g.player.articulated[1].palm.transform));
            var playerMouth = Local(g.player.rig.transform.TransformPoint(0, 1.52f, .17f));

            // Don: walks over, grabs the shoulder, hands over a glass, pours twice, rambles, toasts and drinks.
            var shoulder = Into(Out(V(-.24f, 1.40f, .03f), pPos, pYaw), dPos, dYaw);
            var handover = Into(Out(HAND + V(0, 0, .06f), pPos, pYaw), dPos, dYaw);
            var clink = Into(ClinkPoint(pPos, dPos), dPos, dYaw);
            var rightD = DonRight(t, dPos, dYaw, shoulder, handover, clink);
            float step = Ease(.8f, 1.0f, t) * (1 - Ease(2.3f, 2.55f, t));
            float level = take.Mouth(t);
            float headPitch = 24 * Ease(DRINK + .2f, DRINK + .5f, t) * (1 - Ease(DOWN, DOWN + .4f, t));
            float headTurn = (float)(5 * Math.Sin(t * 1.33)) * Ease(POUR2_B, POUR2_B + .5f, t) * (1 - Ease(RAISE, RAISE + .3f, t));
            // First pass places the right hand (and Don's own glass) so the second pour can aim at it.
            don.Pose(t, dPos, dYaw, headTurn, REST_L, rightD, level, step, null, false, headPitch);
            var donGrip = Local(GripPoint(don.Palm(1).transform));
            var donMouth = Local(don.head.transform.TransformPoint(0, .08f, .17f));

            // Glass 1 travels from Don's pocket to the player's hand; glass 2 comes out for Don himself.
            float fill1 = Ease(POUR_A + .15f, POUR_B - .1f, t) * (1 - Ease(DRINK + .3f, DRINK + .6f, t));
            float fill2 = Ease(POUR2_A + .15f, POUR2_B - .1f, t) * (1 - Ease(DRINK + .3f, DRINK + .6f, t));
            float clinkTilt = Ease(CLINK - .2f, CLINK, t) * (1 - Ease(CLINK + .05f, DRINK, t));
            if (t < POCKET - .05f) glasses[0].Hide();
            else if (t < HANDOVER) PlaceGlass(0, donGrip, 0, null, 0);
            else PlaceGlass(0, playerGrip, fill1, t >= DRINK ? playerMouth : (Vector3?)(playerGrip + (donGrip - playerGrip) * 10), t >= DRINK ? drinkTip : clinkTilt * .14f);
            if (t < SECOND + .1f) glasses[1].Hide();
            else PlaceGlass(1, donGrip, fill2, t >= DRINK ? donMouth : (Vector3?)(donGrip + (playerGrip - donGrip) * 10), t >= DRINK ? drinkTip : clinkTilt * .14f);

            // The bottle in his left hand: two pours, otherwise held upright at his side.
            float pour1 = Ease(POUR_A - .2f, POUR_A + .1f, t) * (1 - Ease(POUR_B - .1f, POUR_B + .2f, t));
            float pour2 = Ease(POUR2_A - .2f, POUR2_A + .1f, t) * (1 - Ease(POUR2_B - .1f, POUR2_B + .2f, t));
            Vector3 leftD = REST_L, axis = Vector3.up; float pour = 0; int target = -1;
            if (pour1 > 0 || pour2 > 0)
            {
                target = pour1 > 0 ? 0 : 1; pour = Mathf.Max(pour1, pour2);
                var top = (target == 0 ? playerGrip : donGrip) + V(0, .04f, 0);
                var wrist = PourWrist(top, dPos, dYaw, out var full);
                leftD = Mix(REST_L, wrist, pour); axis = Vector3.Slerp(Vector3.up, full, pour);
            }
            else leftD = REST_L + V(.03f * Mathf.Sin(t * 2.1f), .02f * Mathf.Sin(t * 3.3f), 0) * Ease(POUR2_B, POUR2_B + .4f, t) * (1 - Ease(RAISE, RAISE + .3f, t));
            don.Pose(t, dPos, dYaw, headTurn, leftD, rightD, level, step, null, false, headPitch);
            var bottleGrip = Local(GripPoint(don.Palm(0).transform));
            bottle.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            bottle.transform.localPosition = bottleGrip;
            if (target >= 0 && pour > .9f)
            {
                var mouth = bottleGrip + axis * MOUTH;
                var surface = glasses[target].transform.localPosition + V(0, .012f + .046f * (target == 0 ? fill1 : fill2), 0);
                var span = surface - mouth;
                if (span.magnitude > .01f)
                {
                    stream.Show(); stream.transform.localPosition = mouth;
                    stream.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, span.normalized);
                    stream.SetScale(1, 1, span.magnitude);
                }
                else stream.Hide();
            }
            else stream.Hide();
        }

        /// <summary>One-shot sounds as the take crosses each cue (silent when a capture seeks).</summary>
        void Cue(float t)
        {
            void at(float when, string clip, float vol, float pitch = 1)
            {
                if (lastCue < when && when <= t && t - when < .5f) g.audio.Play(clip, vol, pitch);
            }
            at(GRAB + .22f, "grab", .62f);
            at(POUR_A + .12f, "pour", .42f);
            at(POUR2_A + .12f, "pour", .38f, 1.08f);
            at(CLINK, "glass_clink", .8f);
            lastCue = t;
        }

        public (Vector3 eye, Vector3 dest, float lens) Camera()
        {
            int i = shot; float start = CUTS[i], end = i < CUTS.Length - 1 ? CUTS[i + 1] : Length;
            float u = Mathx.Clamp((t - start) / (end - start), 0, 1), f = .48f * u + .52f * u * u * (3 - 2 * u);
            var pPos = PlayerAt(Mathf.Max(t, 2.3f)); float pYaw = Facing(pPos, DON_TO);
            Vector3 e, target; float fov;
            switch (i)
            {
                case 0: e = Mix(V(2.75f, 1.62f, 4.65f), V(2.55f, 1.60f, 4.35f), f); target = Mix(V(0, 1.3f, .55f), V(.05f, 1.35f, 1.25f), f); fov = 58; break;
                case 1: e = Mix(V(-2.35f, 1.56f, 1.95f), V(-2.20f, 1.56f, 1.85f), f); target = V(.08f, 1.45f, 1.55f); fov = 46; break;
                case 2:
                {
                    target = Out(HAND + V(0, .03f, .06f), pPos, pYaw);
                    e = target + Mix(V(-.75f, .22f, .35f), V(-.68f, .2f, .3f), f); fov = 38; break;
                }
                case 3:
                {
                    e = Mix(Out(V(.38f, 1.66f, -.62f), pPos, pYaw), Out(V(.34f, 1.65f, -.5f), pPos, pYaw), f);
                    target = DON_TO.x * Vector3.right + DON_TO.y * Vector3.forward + V(0, 1.58f, 0); fov = 44; break;
                }
                default: e = Mix(V(2.25f, 1.52f, 1.35f), V(2.10f, 1.50f, 1.45f), f); target = V(.06f, 1.46f, 1.5f); fov = 44; break;
            }
            e.x += .018f * Mathf.Sin(t * 1.63f); e.y += .011f * Mathf.Sin(t * 2.07f + .6f);
            target.x += .015f * Mathf.Sin(t * 1.45f); target.y += .01f * Mathf.Sin(t * 2.23f);
            return (Sites.CinematicPoint(e), Sites.CinematicPoint(target), fov);
        }

        public void Close()
        {
            take.Stop(); g.city.chunkRoot.gameObject.Show(); g.city.donDoor.SetH(0); castStage.Restore(); stage.Remove();
            castPlayer.Restore(); g.px = Sites.BELL.x; g.pz = Sites.BELL.y - .46f; g.py = g.world.Ground(g.px, g.pz);
            g.yaw = g.camYaw = 180; g.camPitch = -9; g.rig.anchor = null;
            g.grounded = true; g.velocityY = 0; g.PosePlayer(0);
            if (g.mode == "cinematic") g.SetMode("play");
            g.accumulator = 0; g.CameraFrame(0, true); g.MakePrompt();
        }
    }
}
