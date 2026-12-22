using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The 11 PM song and what it does to the tree: claps, then a stomp that shakes every branch.
    /// Used by DanceMusic (the beat), TreeShake (the effect), DanceRing and Dancer (the people).
    /// </summary>
    [CreateAssetMenu(fileName = "DanceTuning", menuName = "Twelve Chimes/Dance Tuning")]
    public class DanceTuning : ScriptableObject
    {
        [Header("The song")]
        [Tooltip("Seconds from one stomp to the next.")]
        [Min(2f)] public float stompEvery = 5f;
        [Tooltip("Beats from one stomp to the next. 8 beats in 5 s = one beat every 0.625 s.")]
        [Range(4, 16)] public int beatsPerStomp = 8;
        [Tooltip("The last beats before the stomp are claps: the warning. 3 claps = 1.9 s.")]
        [Range(1, 3)] public int claps = 3;
        [Tooltip("Seconds of quiet before the song starts (at 11 PM, or when the phone call is over).")]
        [Min(0f)] public float startDelay = 2f;

        [Header("The shake")]
        [Tooltip("Seconds the tree shakes after a stomp. People notice nothing Momiq does in this time: every ornament is moving.")]
        [Min(0f)] public float shakeTime = 1.2f;
        [Tooltip("Grip lost if he is hanging when the stomp hits. Standing costs nothing.")]
        [Min(0f)] public float hangGripCost = 15f;
        [Tooltip("How hard each jolt pushes the branches (degrees per second). Looks only: Momiq rides along.")]
        [Range(0f, 120f)] public float joltKick = 45f;
        [Tooltip("Seconds between jolts while the tree shakes. 0.4 fits the branches' own wobble.")]
        [Min(0.1f)] public float joltGap = 0.4f;
        [Tooltip("How hard the last clap makes the branches tremble (degrees per second). Earlier claps are softer, so the player sees the stomp coming.")]
        [Range(0f, 60f)] public float clapTremble = 12f;

        [Header("The garland follows the beat")]
        [Tooltip("When it switches by itself (Laylo has left), the garland changes mode on every this many stomps.")]
        [Min(1)] public int garlandEveryStomps = 2;

        [Header("The ring")]
        [Tooltip("Radius of the ring (units).")]
        [Min(5f)] public float ringRadius = 25f;
        [Tooltip("Where the guest stands when they form the ring (degrees, 90 = the north side).")]
        [Range(0f, 360f)] public float ringStartAngle = 90f;
        [Tooltip("How far the ring turns per beat (degrees).")]
        [Range(0f, 90f)] public float turnPerBeat = 20f;
        [Tooltip("Seconds for the ring to stop or start turning.")]
        [Min(0f)] public float ringStopTime = 0.25f;
        [Tooltip("Walking speed to the dance floor (units per second, 60 = 1 m/s).")]
        [Min(1f)] public float walkSpeed = 60f;
        [Tooltip("Mom's moment with Laylo in the kitchen before they come out (s).")]
        [Min(0f)] public float fetchPause = 0.8f;
        [Tooltip("Hop height on each beat (units).")]
        [Min(0f)] public float hopHeight = 3f;
        [Tooltip("The jump that lands on the stomp (units).")]
        [Min(0f)] public float jumpHeight = 12f;
        [Tooltip("Arm angles from hanging down (degrees): walking, dancing, raised by the claps or a shout.")]
        [Range(0f, 180f)] public float armLow = 8f;
        [Range(0f, 180f)] public float armDancing = 45f;
        [Range(0f, 180f)] public float armUp = 165f;
        [Tooltip("How quickly the arms move. Higher = snappier.")]
        [Min(1f)] public float armSharpness = 14f;

        [Header("A dancer looks at the tree")]
        [Tooltip("Seconds of dancing between two looks (random between min and max).")]
        [Min(0f)] public float lookGapMin = 4f;
        [Min(0f)] public float lookGapMax = 8f;
        [Tooltip("Shout to look (s): the player's time to freeze.")]
        [Min(0f)] public float shoutWarning = 0.6f;
        [Tooltip("How long the look lasts (s).")]
        [Min(0f)] public float lookMin = 1.5f;
        [Min(0f)] public float lookMax = 2.5f;
        [Tooltip("How far they already turn during the shout (0-1).")]
        [Range(0f, 1f)] public float warningTurn = 0.15f;
        [Tooltip("How quickly they turn. Higher = snappier.")]
        [Min(1f)] public float lookTurnSharpness = 8f;
        [Tooltip("They look at Momiq's height, give or take this much (units).")]
        [Min(0f)] public float lookHeightJitter = 10f;
        [Tooltip("Seconds to turn back to the dance.")]
        [Min(0f)] public float lookReturnTime = 0.5f;

        [Header("Volume")]
        [Tooltip("The drum is this much quieter from a warning until the look is over, so the player hears who it is. 1 = no change.")]
        [Range(0f, 1f)] public float hushedDrum = 0.35f;
        [Range(0f, 1f)] public float shoutVolume = 0.9f;
        [Range(0f, 1f)] public float drumVolume = 0.35f;
        [Range(0f, 1f)] public float clapVolume = 0.7f;
        [Range(0f, 1f)] public float stompVolume = 1f;
    }
}
