using UnityEngine;

namespace SundownCounty.Cinematics
{
    /// <summary>
    /// Pose library for cutscene actors (rig joints: Spine, Head, Jaw, LArm, LFore, RArm, RFore, LLeg, LShin, RLeg, RShin).
    /// Euler degrees. Arm X −90 = forward, −180 = straight up; LArm Z −90 / RArm Z +90 = out to the side.
    /// Some poses are animated (oscillate with time) for waving / shaking gestures.
    /// </summary>
    public static class CutscenePoses
    {
        public const int Spine = 0, Head = 1, Jaw = 2, LArm = 3, LFore = 4, RArm = 5, RFore = 6, LLeg = 7, LShin = 8, RLeg = 9, RShin = 10, Count = 11;
        public static readonly string[] JointNames = { "Spine", "Head", "Jaw", "LArm", "LFore", "RArm", "RFore", "LLeg", "LShin", "RLeg", "RShin" };

        /// <summary>True if the pose drives the arms itself (no walk arm-swing added).</summary>
        public static bool OwnsArms(string pose) => pose != "Idle" && pose != "PlayerIdle" && pose != "PlayerWalk";

        public static void Get(string pose, float t, Vector3[] o)
        {
            for (int i = 0; i < Count; i++) o[i] = Vector3.zero;
            float s3 = Mathf.Sin(t * Mathf.PI * 2f * 3f), s2 = Mathf.Sin(t * Mathf.PI * 2f * 2f), s1 = Mathf.Sin(t * Mathf.PI * 2f * 0.8f);
            switch (pose)
            {
                case "DonIdleBottle":   // bottle held up at the chest in the LEFT hand
                    o[Spine] = new Vector3(4, 0, 0);
                    o[LArm] = new Vector3(-22, 0, -10); o[LFore] = new Vector3(-75, 0, 0);
                    o[RArm] = new Vector3(0, 0, 9); o[RFore] = new Vector3(-18, 0, 0);
                    break;
                case "WaveIn":          // beckoning the player in with the right hand
                    o[Spine] = new Vector3(6, 0, 0); o[Head] = new Vector3(-6, 0, 0);
                    o[LArm] = new Vector3(-22, 0, -10); o[LFore] = new Vector3(-75, 0, 0);
                    o[RArm] = new Vector3(-105, 0, 28); o[RFore] = new Vector3(-45 + s3 * 35f, 0, 0);
                    break;
                case "PresentRoom":     // big sweeping "look at this" arm
                    o[Spine] = new Vector3(2, 0, 0); o[Head] = new Vector3(0, s1 * 12f, 0);
                    o[LArm] = new Vector3(-22, 0, -10); o[LFore] = new Vector3(-75, 0, 0);
                    o[RArm] = new Vector3(-80, 0, 55 + s1 * 20f); o[RFore] = new Vector3(-12, 0, 0);
                    break;
                case "PointDown":       // pointing angrily at the mess on the carpet
                    o[Spine] = new Vector3(12, 0, 0); o[Head] = new Vector3(4, 0, 0);
                    o[LArm] = new Vector3(-30, 0, -14); o[LFore] = new Vector3(-60, 0, 0);
                    o[RArm] = new Vector3(-58 + s2 * 8f, 0, 10); o[RFore] = new Vector3(-6, 0, 0);
                    break;
                case "ArmsUp":          // both arms thrown up, yelling at the ceiling
                    o[Spine] = new Vector3(-9, 0, 0); o[Head] = new Vector3(-16, s3 * 4f, 0);
                    o[LArm] = new Vector3(-158 + s3 * 8f, 0, -26); o[LFore] = new Vector3(-28, 0, 0);
                    o[RArm] = new Vector3(-158 - s3 * 8f, 0, 26); o[RFore] = new Vector3(-28, 0, 0);
                    break;
                case "ArmsWave":        // furious arm waving
                    o[Spine] = new Vector3(4, s2 * 6f, 0); o[Head] = new Vector3(-4, s2 * 8f, 0);
                    o[LArm] = new Vector3(-115 + s3 * 28f, 0, -30); o[LFore] = new Vector3(-40 + s3 * 20f, 0, 0);
                    o[RArm] = new Vector3(-115 - s3 * 28f, 0, 30); o[RFore] = new Vector3(-40 - s3 * 20f, 0, 0);
                    break;
                case "ThrowWindup":     // bottle (left hand) cocked back over the head
                    o[Spine] = new Vector3(-14, 18, 0); o[Head] = new Vector3(-4, -10, 0);
                    o[LArm] = new Vector3(-172, 0, -12); o[LFore] = new Vector3(-78, 0, 0);
                    o[RArm] = new Vector3(-40, 0, 30); o[RFore] = new Vector3(-30, 0, 0);
                    break;
                case "ThrowRelease":    // follow-through
                    o[Spine] = new Vector3(22, -16, 0); o[Head] = new Vector3(4, 8, 0);
                    o[LArm] = new Vector3(-55, 0, -6); o[LFore] = new Vector3(-4, 0, 0);
                    o[RArm] = new Vector3(8, 0, 34); o[RFore] = new Vector3(-20, 0, 0);
                    break;
                case "Fists":           // seething, fists clenched, shoulders up
                    o[Spine] = new Vector3(8, 0, 0); o[Head] = new Vector3(6, s2 * 3f, 0);
                    o[LArm] = new Vector3(-28, 0, -24); o[LFore] = new Vector3(-62, 0, 0);
                    o[RArm] = new Vector3(-28, 0, 24); o[RFore] = new Vector3(-62, 0, 0);
                    break;
                case "PointAtPlayer":   // jabbing finger at the player
                    o[Spine] = new Vector3(6, 0, 0); o[Head] = new Vector3(2, 0, 0);
                    o[LArm] = new Vector3(-8, 0, -12); o[LFore] = new Vector3(-20, 0, 0);
                    o[RArm] = new Vector3(-88 + s3 * 7f, 0, 4); o[RFore] = new Vector3(-6 + s3 * 6f, 0, 0);
                    break;
                case "Shoo":            // "go, go!" flicking hand toward the door
                    o[Spine] = new Vector3(4, 0, 0);
                    o[LArm] = new Vector3(-8, 0, -12); o[LFore] = new Vector3(-20, 0, 0);
                    o[RArm] = new Vector3(-70, 0, 34); o[RFore] = new Vector3(-30 + s3 * 40f, 0, 0);
                    break;
                // ---------------- player
                case "PlayerRingBell":
                    o[RArm] = new Vector3(-84, 0, -6); o[RFore] = new Vector3(-12, 0, 0);
                    o[LArm] = new Vector3(0, 0, -6); o[LFore] = new Vector3(-10, 0, 0);
                    break;
                case "PlayerFlinch":
                    o[Spine] = new Vector3(-10, 0, 0); o[Head] = new Vector3(8, 0, 0);
                    o[LArm] = new Vector3(-100, 0, -18); o[LFore] = new Vector3(-115, 0, 0);
                    o[RArm] = new Vector3(-100, 0, 18); o[RFore] = new Vector3(-115, 0, 0);
                    break;
                case "PlayerHandsUp":   // "whoa, easy"
                    o[LArm] = new Vector3(-55, 0, -38); o[LFore] = new Vector3(-85, 0, 0);
                    o[RArm] = new Vector3(-55, 0, 38); o[RFore] = new Vector3(-85, 0, 0);
                    break;
                case "PlayerNod":
                    o[Head] = new Vector3(10 + s2 * 12f, 0, 0);
                    o[LArm] = new Vector3(0, 0, -6); o[LFore] = new Vector3(-12, 0, 0);
                    o[RArm] = new Vector3(0, 0, 6); o[RFore] = new Vector3(-12, 0, 0);
                    break;
                case "PlayerIdle":
                default: // Idle
                    o[Spine] = new Vector3(2, 0, 0);
                    o[LArm] = new Vector3(0, 0, -6); o[LFore] = new Vector3(-10, 0, 0);
                    o[RArm] = new Vector3(0, 0, 6); o[RFore] = new Vector3(-10, 0, 0);
                    break;
            }
        }
    }
}
