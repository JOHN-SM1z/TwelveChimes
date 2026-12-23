using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>Timings of Grandma's knit / glance / look loop (SPEC_ADDENDUM.md C4).</summary>
    [CreateAssetMenu(fileName = "GrandmaTuning", menuName = "Twelve Chimes/Grandma Tuning")]
    public class GrandmaTuning : ScriptableObject
    {
        [Header("Knitting (safe: she looks at her lap, needles click)")]
        [Tooltip("Shortest knitting spell (s).")]
        public float knitMin = 4f;
        [Tooltip("Longest knitting spell (s).")]
        public float knitMax = 9f;
        [Tooltip("Needle clicks per second while knitting.")]
        public float clicksPerSecond = 3f;
        [Tooltip("Random timing wobble between clicks (fraction of the gap), so it sounds human.")]
        [Range(0f, 0.5f)] public float clickJitter = 0.15f;
        [Tooltip("Click volume.")]
        [Range(0f, 1f)] public float clickVolume = 0.8f;

        [Header("Clapping (from 11 PM, instead of knitting; as long as a knitting spell)")]
        [Tooltip("Claps per beat of the song. 2 = 3.2 claps per second, close to her needle clicks, so the silence is as easy to hear.")]
        [Range(1, 4)] public int clapsPerBeat = 2;
        [Tooltip("Clap volume. Softer than the dancers' three claps.")]
        [Range(0f, 1f)] public float clapVolume = 0.8f;
        [Tooltip("How far each hand moves out between two claps (units).")]
        [Min(0f)] public float handSpread = 9f;

        [Header("Glance warning (the tell: clicks stop)")]
        [Tooltip("Time (s) between the clicks stopping and her eyes reaching the tree. THIS is the player's cue to freeze.")]
        public float glanceWarning = 0.6f;
        [Tooltip("How far (0–1) her head lifts toward the tree during the warning. Above ~0.1 her wide " +
                 "view cone already reaches the gifts and lower branches before she really looks.")]
        [Range(0f, 0.6f)] public float warningLift = 0.1f;

        [Header("Looking at the tree (danger)")]
        [Tooltip("Shortest look (s).")]
        public float lookMin = 2f;
        [Tooltip("Longest look (s).")]
        public float lookMax = 5f;
        [Tooltip("She looks at the tree near Momiq's height, plus or minus this many units.")]
        public float lookHeightJitter = 10f;
        [Tooltip("She looks at the tree. If Momiq is further to the side of it than this (degrees), on the room detour, she looks " +
                 "just far enough toward him to keep him at this angle. Her sharp sight ends at 40, her cone at 55.")]
        [Range(0f, 55f)] public float lookAside = 30f;
        [Tooltip("How snappily her head turns to the tree once the warning ends. Higher = faster.")]
        public float lookTurnSharpness = 12f;
        [Tooltip("A look longer than this counts as 'long'...")]
        public float longLookThreshold = 4f;
        [Tooltip("...and is always followed by at least this much knitting (s).")]
        public float minKnitAfterLongLook = 6f;

        [Header("Back to knitting")]
        [Tooltip("Time (s) to lower her head back to the knitting.")]
        public float returnTime = 0.4f;
    }
}
