using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// Mom's feel numbers: how she walks between the kitchen and the table, how often she
    /// stops to glance at the tree, and how her footsteps warn the player.
    /// Create: right-click in Settings > Create > Twelve Chimes > Mom Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "MomTuning", menuName = "Twelve Chimes/Mom Tuning")]
    public class MomTuning : ScriptableObject
    {
        [Header("Walking")]
        [Tooltip("Walking speed (units/s). 60 = 1 m/s at the game's 60x scale.")]
        public float walkSpeed = 60f;
        [Tooltip("How far she looks down while walking (degrees). 0 = straight ahead.")]
        [Range(0f, 45f)] public float walkHeadDown = 10f;
        [Tooltip("Seconds she stays in the kitchen when the level starts, before her first walk.")]
        public float startDelay = 3f;

        [Header("In the kitchen (out of sight)")]
        [Tooltip("Shortest time in the kitchen (s).")]
        public float kitchenMin = 5f;
        [Tooltip("Longest time in the kitchen (s).")]
        public float kitchenMax = 10f;

        [Header("At the table (busy, facing the table)")]
        [Tooltip("Shortest time at the table (s).")]
        public float tableMin = 2f;
        [Tooltip("Longest time at the table (s).")]
        public float tableMax = 4f;

        [Header("Footsteps (the tell: louder = closer to the tree)")]
        [Tooltip("Steps per second while walking.")]
        public float stepsPerSecond = 2f;
        [Tooltip("Step volume when she is near the tree.")]
        [Range(0f, 1f)] public float footstepVolumeNear = 1f;
        [Tooltip("Step volume when she is far away (in the kitchen).")]
        [Range(0f, 1f)] public float footstepVolumeFar = 0.08f;
        [Tooltip("At this distance from the tree (units) or closer, steps are at Near volume.")]
        public float nearDistance = 90f;
        [Tooltip("At this distance from the tree (units) or farther, steps are at Far volume.")]
        public float farDistance = 230f;

        [Header("Glance at the tree (danger)")]
        [Tooltip("Chance (0–1) that she stops to look at the tree on a walk.")]
        [Range(0f, 1f)] public float glanceChance = 0.5f;
        [Tooltip("She may stop anywhere between this part of the walk...")]
        [Range(0f, 1f)] public float glanceFrom = 0.3f;
        [Tooltip("...and this part (0 = start of the walk, 1 = the end).")]
        [Range(0f, 1f)] public float glanceTo = 0.7f;
        [Tooltip("Time (s) between her footsteps stopping and her eyes reaching the tree. The player's cue to freeze.")]
        public float glanceWarning = 0.6f;
        [Tooltip("How far (0–1) she turns toward the tree during the warning.")]
        [Range(0f, 0.6f)] public float warningTurn = 0.15f;
        [Tooltip("Shortest look (s).")]
        public float lookMin = 2.5f;
        [Tooltip("Longest look (s).")]
        public float lookMax = 4f;
        [Tooltip("She looks at the tree near Momiq's height, plus or minus this many units.")]
        public float lookHeightJitter = 10f;
        [Tooltip("How snappily she turns to the tree once the warning ends. Higher = faster.")]
        public float lookTurnSharpness = 8f;
        [Tooltip("Time (s) to turn her head back before walking on.")]
        public float returnTime = 0.5f;

        [Header("9 PM: guests are here")]
        [Tooltip("From this stage on she is busier (0 = 7 PM, 1 = 8 PM, 2 = 9 PM).")]
        public int busyFromStage = 2;
        [Tooltip("Shortest time in the kitchen while busy (s). She carries dishes out more often.")]
        public float busyKitchenMin = 2f;
        [Tooltip("Longest time in the kitchen while busy (s).")]
        public float busyKitchenMax = 4f;

        [Header("The phone message (story beat, a safe window)")]
        [Tooltip("On this table visit after the busy stage starts, she stops to read her phone instead. 0 = never.")]
        public int phoneOnVisit = 2;
        [Tooltip("How long she reads and smiles at her phone (s). She looks down the whole time.")]
        public float phoneTime = 6f;
        [Tooltip("How far she looks down at the phone (degrees).")]
        [Range(0f, 80f)] public float phoneHeadDown = 50f;
        [Tooltip("Volume of the phone's buzz.")]
        [Range(0f, 1f)] public float phoneBuzzVolume = 0.5f;
    }
}
