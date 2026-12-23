using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The room detour at 8 PM (Phase 8): Laylo's tinsel strands between the tree and Grandma's glass cabinet, her
    /// crystal glasses, and what happens when Momiq falls off. Shared by every strand and glass. After changing Strand Radius, rebuild the level
    /// (Tools > Twelve Chimes > Build Stage 1 Grey Box): the builder lines the strand's top up with the branch and the counter.
    /// </summary>
    [CreateAssetMenu(fileName = "DetourTuning", menuName = "Twelve Chimes/Detour Tuning")]
    public class DetourTuning : ScriptableObject
    {
        [Header("Tinsel strand")]
        [Tooltip("Thickness of the strand (units, radius). Tinsel is fluffy, so it is wider than a branch (0.5).")]
        [Range(0.3f, 1.5f)] public float strandRadius = 0.8f;
        [Tooltip("Rough length of one piece of the strand (units). Shorter pieces make a rounder curve but more objects.")]
        [Range(2f, 12f)] public float segmentLength = 6f;
        [Tooltip("How far the middle hangs down with nobody on it (units).")]
        [Range(0f, 3f)] public float restSag = 0.8f;
        [Tooltip("How much further it sags under Momiq when he is at the middle (units). Less near the ends, none at them.")]
        [Range(0f, 4f)] public float weightSag = 1.5f;
        [Tooltip("Extra sag while he hangs under it instead of standing on it (1 = the same).")]
        [Range(0.5f, 2f)] public float hangingWeight = 1.2f;

        [Header("Spring")]
        [Tooltip("How fast the strand follows his weight (bounces per second). Higher = stiffer.")]
        [Range(0.3f, 6f)] public float springFrequency = 1.5f;
        [Tooltip("How quickly the bouncing dies out. 1 = no bounce, 0.2 = very bouncy.")]
        [Range(0.05f, 1f)] public float damping = 0.3f;
        [Tooltip("Extra downward speed (units per second, at the middle) when he lands on it or grabs it.")]
        [Range(0f, 10f)] public float landingKick = 3f;
        [Tooltip("Seconds it still counts him as on it after a one-frame break, so it doesn't flicker.")]
        public float contactGrace = 0.15f;

        [Header("Sideways sway")]
        [Tooltip("Sideways swing at the middle while Momiq runs along it (units). Walking gives less, standing still none.")]
        [Range(0f, 1.5f)] public float maxSway = 0.4f;
        [Tooltip("Swings per second.")]
        [Range(0.1f, 2f)] public float swayFrequency = 0.6f;
        [Tooltip("Seconds for the sway to build up to full or die down to nothing.")]
        [Range(0.1f, 5f)] public float swayResponse = 1.2f;
        [Tooltip("Momiq's speed (units per second) that gives the full sway. His run is 6.5, his walk 4.")]
        public float fullSwaySpeed = 6.5f;

        [Header("Falling off")]
        [Tooltip("Falling off the detour, this far below where he left it (units), counts as falling off: back to the last checkpoint " +
                 "instead of climbing from the gifts again.")]
        [Range(2f, 30f)] public float fallReturnDrop = 6f;
        [Tooltip("Nearer to the trunk's middle than this (units) he is at the tree: if a branch is below, it is an ordinary fall.")]
        public float fallReturnAwayFromTrunk = 16f;

        [Header("Finding the way")]
        [Tooltip("Seconds Momiq stands where the branches stop until the message about the tinsel comes.")]
        [Range(0f, 10f)] public float branchesEndHintAfter = 1.5f;

        [Header("Crystal glasses")]
        [Tooltip("A glass rings when Momiq's body comes this close to it (units). He can't walk through it.")]
        [Range(0.05f, 1f)] public float glassTouchDistance = 0.15f;
        [Tooltip("He has to step this much further away (units) before the same glass can ring again.")]
        [Range(0.05f, 2f)] public float glassStepAway = 0.4f;
        [Tooltip("Seconds from the ring until everyone's eyes are on the glass: the time to freeze.")]
        [Range(0.1f, 2f)] public float glassLookDelay = 0.35f;
        [Tooltip("Seconds everyone looks. The same as for a crashing candy (StartleTuning).")]
        [Range(0.5f, 6f)] public float glassLookTime = 2.5f;
        [Tooltip("How far the glass tips when it is bumped (degrees). Looks only.")]
        [Range(0f, 20f)] public float glassRockAngle = 8f;
        [Tooltip("How often it rocks back and forth per second, and how many seconds until it stands still.")]
        [Range(0.5f, 6f)] public float glassRocksPerSecond = 2.5f;
        [Range(0.2f, 4f)] public float glassRockTime = 1.6f;
        [Range(0f, 1f)] public float glassVolume = 0.7f;

        [Header("Wall carpet")]
        [Tooltip("In front of the carpet everyone's suspicion rises this much slower (0.5 = half). Momiq is red and white like the carpet.")]
        [Range(0.1f, 1f)] public float carpetSuspicion = 0.5f;
        [Tooltip("How close to the carpet he has to be (units).")]
        [Range(1f, 10f)] public float carpetReach = 3f;
    }
}
