using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>Feel numbers for the big glass baubles Momiq swings on (Stage 3).</summary>
    [CreateAssetMenu(fileName = "BaubleTuning", menuName = "Twelve Chimes/Bauble Tuning")]
    public class BaubleTuning : ScriptableObject
    {
        [Header("Swing")]
        [Tooltip("Furthest the bauble swings from straight down (degrees).")]
        [Range(5f, 60f)] public float maxAngle = 35f;
        [Tooltip("Pulls the swing back down (u/s²). Same as Momiq's gravity feels natural.")]
        [Min(1f)] public float gravity = 25f;
        [Tooltip("How quickly a swing dies down on its own (per second). 0 = swings forever.")]
        [Min(0f)] public float damping = 0.35f;

        [Header("Momiq on it")]
        [Tooltip("How hard pushing the stick pumps the swing (radians/s²).")]
        [Min(0f)] public float pumpAcceleration = 3.5f;
        [Tooltip("Pushing against the swing's motion brakes it at this fraction of the pump strength.")]
        [Range(0f, 1f)] public float brakeFactor = 0.2f;
        [Tooltip("How much of Momiq's speed goes into the swing when he jumps onto it (0–1).")]
        [Range(0f, 1f)] public float catchNudge = 0.5f;
        [Tooltip("How far out from the cap Momiq hangs (u), so he hangs beside the glass, not inside it.")]
        [Min(0f)] public float hangDistance = 2.5f;

        [Header("Bumping")]
        [Tooltip("When the glass would hit a branch or the trunk it bounces back with this much of its speed.")]
        [Range(0f, 1f)] public float bounce = 0.3f;
        [Tooltip("Volume of the clink when it bumps something.")]
        [Range(0f, 1f)] public float clinkVolume = 0.5f;

        [Header("Mirror view (hold Q / LB next to the glass)")]
        [Tooltip("Untick to remove the mirror view from the game (launch plan A cuts it).")]
        public bool mirrorEnabled = true;
        [Tooltip("How close Momiq's eyes must be to the glass to see into it (u).")]
        [Min(0.5f)] public float mirrorRange = 3f;
        [Tooltip("Height of Momiq's eyes above his feet (u).")]
        [Min(0f)] public float mirrorEyeHeight = 1.5f;
        [Tooltip("How wide the reflection is (degrees). Wider shows more of the room, but smaller.")]
        [Range(30f, 140f)] public float mirrorFieldOfView = 80f;
        [Tooltip("Size of the reflection picture (pixels, square). Low on purpose: it is cheap and looks like curved glass.")]
        [Range(64, 1024)] public int mirrorResolution = 256;
        [Tooltip("Nothing nearer than Momiq's eyes plus this (u) is shown, so he doesn't block his own reflection.")]
        [Min(0f)] public float mirrorSelfClearance = 1f;
    }
}
