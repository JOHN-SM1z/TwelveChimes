using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The 11 PM song and what it does to the tree: claps, then a stomp that shakes every branch.
    /// Used by DanceMusic (the beat) and TreeShake (the effect).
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

        [Header("Volume")]
        [Range(0f, 1f)] public float drumVolume = 0.35f;
        [Range(0f, 1f)] public float clapVolume = 0.7f;
        [Range(0f, 1f)] public float stompVolume = 1f;
    }
}
