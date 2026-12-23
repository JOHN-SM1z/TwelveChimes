using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// How Momiq's moves look. Nothing here changes how he plays: speeds, jump height and climb time are in MomiqTuning.
    /// </summary>
    [CreateAssetMenu(fileName = "MomiqAnimationTuning", menuName = "Twelve Chimes/Momiq Animation Tuning")]
    public class MomiqAnimationTuning : ScriptableObject
    {
        [Header("Steps")]
        [Tooltip("Speed (u/s) at which the Walk clip's feet don't slide when it plays at normal pace.")]
        public float walkClipSpeed = 1.8f;
        [Tooltip("Speed (u/s) at which the Run clip's feet don't slide when it plays at normal pace.")]
        public float runClipSpeed = 3.8f;
        [Tooltip("Shimmy speed (u/s) that matches the Shimmy clips at normal pace.")]
        public float shimmyClipSpeed = 0.3f;
        [Tooltip("Never play a clip faster than this. Lower = calmer legs, but his feet slide more.")]
        public float maxPace = 2.3f;
        [Tooltip("How quickly his legs follow a change of speed (s).")]
        public float speedSmoothing = 0.08f;

        [Tooltip("How far (u) he is drawn below where the game has him. Closes the small gap Unity keeps between a character and the ground.")]
        public float sink = 0.05f;

        [Tooltip("Maximum horizontal correction (u) while a foot is planted. Larger errors let the foot follow the clip.")]
        [Min(0f)] public float footPlantDistance = 0.2f;

        [Header("Blending from one move to the next (s)")]
        [Tooltip("Into a jump. Short, because the jump itself starts at once.")]
        public float jumpBlend = 0.06f;
        [Tooltip("Into falling.")]
        public float fallBlend = 0.2f;
        [Tooltip("Into standing, walking and running (also landing).")]
        public float groundBlend = 0.12f;
        [Tooltip("Into hanging, and between hanging still and shimmying.")]
        public float hangBlend = 0.12f;
        [Tooltip("Into the climb-up move.")]
        public float climbBlend = 0.05f;
        [Tooltip("In the air for less than this (s), he keeps walking: a trembling branch can drop away for a moment.")]
        public float airDelay = 0.08f;
        [Tooltip("Rising faster than this (u/s) counts as a jump, slower as a fall.")]
        public float jumpMinRise = 3f;

        [Header("Hands while hanging")]
        [Tooltip("Where on a round branch his palms rest: 0 = the side facing him, 90 = the very top.")]
        [Range(0f, 90f)] public float gripAngle = 35f;
        [Tooltip("Gap (u) between his wrist and the surface, so the mitten doesn't sink into the branch.")]
        public float palmGap = 0.08f;
        [Tooltip("How far his body is drawn from where the game has him while hanging: x = right, y = up, z = toward the branch.")]
        public Vector3 hangBodyOffset = new Vector3(0f, 0.2f, 0.04f);
        [Tooltip("How quickly his hands take hold and let go (s).")]
        public float gripBlend = 0.1f;
        [Tooltip("Farther than this (u) from what he held, his hands let go at once: he was moved to a checkpoint.")]
        public float letGoDistance = 4f;

        [Tooltip("Standing distance (u) between the mittens while shimmying.")]
        [Min(0f)] public float branchHandSpread = 0.74f;
        [Tooltip("Distance (u) a mitten travels between planted holds during a shimmy.")]
        [Min(0.01f)] public float shimmyHandStride = 0.85f;
        [Tooltip("Height (u) a mitten lifts to reach the next hold.")]
        [Min(0f)] public float shimmyHandLift = 0.1f;

        [Header("Holding the cap of a glass bauble")]
        [Tooltip("How far apart (u) his hands are on the cap.")]
        public float capHandSpread = 0.4f;
        [Tooltip("Where on the cap his palms rest: 0 = the side facing him, 90 = the top.")]
        [Range(-45f, 90f)] public float capGripAngle = 5f;
        [Tooltip("How far his body is drawn from where the game has him, so that he lies against the glass: x = right, y = up, z = toward the cap.")]
        public Vector3 capBodyOffset = new Vector3(0f, 0.62f, 0.29f);
        [Tooltip("How far (degrees) he leans over the glass.")]
        public float capLean = 44f;

        [Header("Standing up at the end of a climb")]
        [Tooltip("How high his ankles are above his soles (u).")]
        public float ankleHeight = 0.16f;
        [Tooltip("How far he may be lowered onto the branch (u), and how fast (u/s).")]
        public float crouchMax = 0.7f;
        public float crouchSpeed = 12f;

        [Header("Weight: leaning")]
        [Tooltip("Lean (degrees) per u/s² of speeding up or braking.")]
        public float leanPerPush = 0.45f;
        [Tooltip("Lean forward (degrees) per u/s of speed.")]
        public float leanPerSpeed = 0.7f;
        [Tooltip("Lean into a turn (degrees) per u/s of speed at one full turn per second.")]
        public float leanPerTurn = 1.6f;
        [Tooltip("In the air: tips forward (degrees) per u/s of falling.")]
        public float leanPerFall = 0.7f;
        public float leanMax = 12f;
        [Tooltip("How slowly the lean follows (s).")]
        [Min(0.01f)] public float leanTime = 0.09f;

        [Header("Weight: landing")]
        [Tooltip("Landing slower than this (u/s) doesn't bend his knees; at the second number they bend as far as they can.")]
        public float landSoft = 3f;
        public float landHard = 20f;
        [Tooltip("How fast his hips sink after the hardest landing (u/s).")]
        public float landPush = 9f;
        public float landDipMax = 0.34f;
        [Tooltip("How quickly he straightens up again (swings per second), and how much it is damped (1 = no bounce).")]
        public float landBounce = 2.6f;
        public float landDamping = 0.75f;

        [Header("Weight: hanging")]
        [Tooltip("How hard his legs swing (degrees/s per u/s he arrives with).")]
        public float hangSwingPush = 42f;
        public float hangSwingRate = 1.1f;
        public float hangSwingDamping = 0.22f;
        public float hangSwingMax = 32f;
        public float shimmySway = 60f;
    }
}
