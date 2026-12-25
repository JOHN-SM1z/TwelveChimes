using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// How a human notices Momiq. Distances are at the game's 60x scale
    /// (1 unit ≈ 1.7 cm in the real room). Defaults from CLAUDE.md / SPEC_ADDENDUM.md B1 + C3.
    /// </summary>
    [CreateAssetMenu(fileName = "WatcherTuning", menuName = "Twelve Chimes/Watcher Tuning")]
    public class WatcherTuning : ScriptableObject
    {
        [Header("Sight")]
        [Tooltip("How far this person can notice Momiq (units). 260 ≈ 4.3 m.")]
        public float viewDistance = 260f;
        [Tooltip("Full width of the view cone in degrees.")]
        [Range(10f, 180f)] public float fovDegrees = 110f;
        [Tooltip("The outer part of the cone (degrees, each side) where suspicion grows at half speed.")]
        public float coneEdgeDegrees = 15f;
        [Tooltip("Layers that block sight (Climbable + Obstacle).")]
        public LayerMask blockingLayers = (1 << 8) | (1 << 11);
        [Tooltip("How often sight is checked (seconds).")]
        public float checkInterval = 0.1f;

        [Header("Suspicion")]
        [Tooltip("Suspicion gained per second when Momiq moves in plain view at mid range.")]
        public float baseRate = 35f;
        [Tooltip("A look starts softly: suspicion grows from nothing to its full speed over this time (s). 0 = full speed at once.")]
        [Min(0f)] public float focusTime = 0.5f;
        [Tooltip("Closer than this, suspicion grows faster.")]
        public float closeDistance = 60f;
        [Tooltip("Multiplier when closer than Close Distance.")]
        public float closeMultiplier = 1.5f;
        [Tooltip("Farther than this, suspicion grows slower.")]
        public float farDistance = 180f;
        [Tooltip("Multiplier when farther than Far Distance.")]
        public float farMultiplier = 0.75f;
        [Tooltip("Multiplier in the outer edge of the cone.")]
        public float edgeMultiplier = 0.5f;
        [Tooltip("Multiplier when Momiq is visible, standing still but NOT frozen (awake ornaments fidget).")]
        public float stillUnfrozenMultiplier = 0.3f;
        [Tooltip("How strongly this person notices anything, in any light. 1 = normal. (The 10 PM garland adds its own Lit / Dark multipliers: Settings/GarlandTuning.)")]
        public float lightMultiplier = 1f;
        [Tooltip("Suspicion lost per second when Momiq is frozen or out of sight.")]
        public float decayRate = 20f;
        [Tooltip("Pause (s) after Momiq stops being seen before suspicion starts falling.")]
        public float decayDelay = 0.5f;
        [Tooltip("Suspicion at or above this shows as 'suspicious' (yellow).")]
        public float suspiciousThreshold = 50f;
        [Tooltip("After a respawn, suspicion can't rise for this long (s). It starts while the picture is still black (0.4 s fade).")]
        public float graceAfterRespawn = 2f;
    }
}
