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
    }
}
