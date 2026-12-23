using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Looks ahead: if Momiq jumped off his swing right now, would he get up onto something?
    /// Only a short moment near the end of a swing throws him far and high enough, far too short to hit by hand.
    /// So a press of Jump on a swing means "leap when it is time", and this finds the time. The flight uses
    /// the game's own air and grab rules; nothing pulls him toward the branch.
    /// </summary>
    public static class SwingLeap
    {
        private const float Step = 1f / 30f;
        private const float GiveUpBelow = 1f; // lower than this under his start (u), the leap was no use
        private const float FeetRadius = 0.3f;

        /// <param name="feet">Where his feet are now.</param>
        /// <param name="launch">His speed at the moment he lets go, jump included.</param>
        /// <param name="wish">Where the player steers in the air (length 0-1).</param>
        /// <param name="facing">Where he looks if the player doesn't steer.</param>
        /// <param name="from">What he hangs from; it doesn't count as a place to reach.</param>
        public static bool Reaches(Vector3 feet, Vector3 launch, Vector3 wish, Vector3 facing, bool running,
            Vector3 center, Collider from, MomiqTuning tuning)
        {
            Vector3 v = launch;
            float launchSpeed = new Vector3(launch.x, 0f, launch.z).magnitude;
            float startHeight = feet.y;
            Vector3 toward = wish.sqrMagnitude > 0.01f ? wish.normalized : facing;

            while (feet.y > startHeight - GiveUpBelow)
            {
                Vector3 flat = MomiqController.LaunchedSteer(new Vector3(v.x, 0f, v.z), wish, launchSpeed, running, tuning, Step);
                v = new Vector3(flat.x, MomiqController.Fall(v.y, tuning, Step), flat.z);

                if (v.y < 0f && Physics.SphereCast(feet + Vector3.up * (FeetRadius + 0.05f), FeetRadius, Vector3.down, out RaycastHit ground,
                        0.05f - v.y * Step, tuning.climbableLayers, QueryTriggerInteraction.Ignore)
                    && ground.collider != from && ground.normal.y > 0.5f)
                    return ground.point.y > startHeight;

                feet += v * Step;
                if (MomiqController.FindGrab(feet, toward, center, tuning, out GrabHold hold, out float t, from)
                    && hold.Swing == null && hold.PointAt(t).y > startHeight)
                    return true;
            }
            return false;
        }
    }
}
