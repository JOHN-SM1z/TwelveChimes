using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// How much branches bend under Momiq and how they spring back. Shared by every branch.
    /// After changing Max Bend, run Tools > Twelve Chimes > Check Branch Reach.
    /// </summary>
    [CreateAssetMenu(fileName = "BranchTuning", menuName = "Twelve Chimes/Branch Tuning")]
    public class BranchTuning : ScriptableObject
    {
        [Header("Bend")]
        [Tooltip("Degrees a branch tilts down with Momiq at its tip. Half-way out = half this. " +
                 "4° drops the tip of a 14 u branch by about 1 u.")]
        [Range(0f, 15f)] public float maxBendDegrees = 4f;
        [Tooltip("Extra bend while he hangs under it (1 = same as standing).")]
        [Range(0.5f, 2f)] public float hangingWeight = 1.2f;

        [Header("Spring")]
        [Tooltip("How fast the branch moves to its bent or rest angle (wobbles per second). Higher = stiffer.")]
        [Range(0.5f, 8f)] public float springFrequency = 2.5f;
        [Tooltip("How quickly wobbling dies out. 1 = no wobble, 0.2 = very bouncy.")]
        [Range(0.05f, 1f)] public float damping = 0.35f;
        [Tooltip("Extra downward swing (degrees per second, at the tip) when Momiq lands on or grabs the branch.")]
        [Range(0f, 60f)] public float landingKick = 15f;
        [Tooltip("Seconds the branch still counts him as on it after a one-frame break, so it doesn't flicker.")]
        public float contactGrace = 0.15f;

        [Header("Needle tips (sharp ends of branches)")]
        [Tooltip("How far back from the end of each branch the needles go (units). The red part of the branch.")]
        public float needleLength = 1.6f;
        [Tooltip("How far the needles stick out past the bark (units). Coming closer than this counts as touching.")]
        public float needleThickness = 0.2f;
        [Tooltip("Grip lost per prick (SPEC_ADDENDUM C11: 30).")]
        public float needleGripCost = 30f;
        [Tooltip("Push-back speed toward the trunk (units/s).")]
        public float needleKnockSpeed = 5f;
        [Tooltip("Small hop with the push-back (units/s upward).")]
        public float needleKnockHop = 3f;
        [Tooltip("Seconds of no steering after a prick.")]
        public float needleKnockTime = 0.3f;
        [Tooltip("While hanging: how far (units) he slides back along the branch instead.")]
        public float needleHangSlide = 1.5f;
        [Tooltip("Seconds before the same tip can prick again.")]
        public float needleCooldown = 1f;
    }
}
