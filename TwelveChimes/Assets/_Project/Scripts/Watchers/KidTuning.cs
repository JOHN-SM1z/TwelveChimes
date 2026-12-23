using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// The running kid's feel numbers: how fast she runs her loop, when she stops to glance at
    /// the tree, and her tell (running feet get closer, then a giggle just before the glance).
    /// How fast she notices Momiq is in her own Watcher Tuning (KidWatcherTuning).
    /// Create: right-click in Settings > Create > Twelve Chimes > Kid Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "KidTuning", menuName = "Twelve Chimes/Kid Tuning")]
    public class KidTuning : ScriptableObject
    {
        [Header("Running")]
        [Tooltip("Running speed (units/s). 150 = 2.5 m/s at the game's 60x scale.")]
        public float runSpeed = 150f;
        [Tooltip("She heads for the next point of her loop when this close to the current one (units).")]
        public float waypointReach = 12f;
        [Tooltip("Seconds she waits at the start before her first lap.")]
        public float startDelay = 2f;

        [Header("Ducking under her tinsels (only how she looks)")]
        [Tooltip("She starts to duck this long (s) before she reaches a tinsel.")]
        public float duckLead = 0.25f;
        [Tooltip("How quickly she goes down and comes up again (units/s).")]
        public float duckSpeed = 250f;
        [Tooltip("A tinsel this close to the middle of her counts as over her head (units, along the floor).")]
        public float duckRoom = 14f;
        [Tooltip("Air between her head and the tinsel (units).")]
        public float duckGap = 2f;
        [Tooltip("She can't go down more than this (units).")]
        public float duckMax = 45f;

        [Header("Running feet (the tell: louder = closer to the tree)")]
        [Tooltip("Steps per second while running.")]
        public float stepsPerSecond = 6f;
        [Tooltip("Step volume when she is near the tree.")]
        [Range(0f, 1f)] public float footstepVolumeNear = 0.9f;
        [Tooltip("Step volume when she is far from the tree.")]
        [Range(0f, 1f)] public float footstepVolumeFar = 0.08f;
        [Tooltip("At this distance from the tree (units) or closer, steps are at Near volume.")]
        public float nearDistance = 50f;
        [Tooltip("At this distance from the tree (units) or farther, steps are at Far volume.")]
        public float farDistance = 200f;

        [Header("The garland's button (from 10 PM; the tell: her feet stop, then the click)")]
        [Tooltip("Shortest time between two presses (s).")]
        public float pressGapMin = 12f;
        [Tooltip("Longest time between two presses (s).")]
        public float pressGapMax = 20f;
        [Tooltip("Time (s) from her feet stopping at the button to the click.")]
        public float pressWarning = 0.6f;
        [Tooltip("She stays this long (s) after the click, then runs on.")]
        public float pressRest = 0.4f;
        [Tooltip("No glance at the tree for this long (s) after the click, so the blackout really is a safe moment from her.")]
        public float pressNoGlance = 2f;

        [Header("Glance at the tree (danger, from close range)")]
        [Tooltip("She only glances when this close to the tree (units, along the floor).")]
        public float glanceRange = 70f;
        [Tooltip("Shortest time between two glances (s).")]
        public float glanceGapMin = 4f;
        [Tooltip("Longest time between two glances (s).")]
        public float glanceGapMax = 9f;
        [Tooltip("Time (s) from the giggle to her eyes reaching the tree. The player's cue to freeze. She skids to a stop meanwhile.")]
        public float giggleWarning = 0.4f;
        [Tooltip("Giggle volume.")]
        [Range(0f, 1f)] public float giggleVolume = 0.8f;
        [Tooltip("Shortest glance (s).")]
        public float lookMin = 0.5f;
        [Tooltip("Longest glance (s).")]
        public float lookMax = 1f;
        [Tooltip("She looks at the tree near Momiq's height, plus or minus this many units.")]
        public float lookHeightJitter = 8f;
        [Tooltip("How snappily she turns to the tree. Higher = faster. Kids are quick.")]
        public float lookTurnSharpness = 14f;
    }
}
