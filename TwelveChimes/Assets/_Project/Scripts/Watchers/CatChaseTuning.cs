using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// Numbers for Mosh's chase up the tree at 11:30 PM (CatChase), and in a second asset for his last one at midnight. How he wiggles and flicks his tail
    /// comes from CatTuning, so the warning looks the same as on the floor.
    /// </summary>
    [CreateAssetMenu(fileName = "CatChaseTuning", menuName = "Twelve Chimes/Cat Chase Tuning")]
    public class CatChaseTuning : ScriptableObject
    {
        [Header("The start")]
        [Tooltip("Quiet seconds between the checkpoint (or Kosmonavt's last word) and the first claws.")]
        [Min(0.2f)] public float startDelay = 1f;
        [Tooltip("Seconds for his run up the trunk from the floor.")]
        [Min(0.1f)] public float rushTime = 2f;
        [Tooltip("The chase starts with him this far below the checkpoint (units).")]
        [Min(1f)] public float startBelow = 16f;

        [Header("Climbing")]
        [Tooltip("Climbing speed (units/s). He clings on while the tree shakes, so on average he is about a quarter slower.")]
        [Min(0f)] public float climbSpeed = 0.6f;
        [Tooltip("Where he climbs: this far round the trunk from Momiq's branch, on the side where the next branches are (degrees). The branches leave that side free.")]
        [Range(0f, 180f)] public float sideAngle = 60f;
        [Tooltip("How quickly he follows Momiq round the trunk (degrees/s).")]
        [Min(0f)] public float turnSpeed = 40f;
        [Tooltip("If Momiq falls past him, he slides down to this far below Momiq (units).")]
        [Min(1f)] public float belowAfterFall = 13f;

        [Tooltip("Momiq is on the tree only this close to the trunk's middle (units). Out on the room detour Mosh can't reach him from the trunk.")]
        [Min(1f)] public float treeRadius = 16f;

        [Header("The swat")]
        [Tooltip("He wiggles, then leaps, when Momiq is this close above him (units).")]
        [Min(1f)] public float reach = 6f;
        [Tooltip("The leap still hits if Momiq got this much further away during the wiggle (units). Less than one branch (2.8), so climbing on always saves him.")]
        [Min(0f)] public float reachMargin = 1.5f;
        [Tooltip("Seconds of the leap.")]
        [Min(0.05f)] public float leapTime = 0.25f;
        [Tooltip("How far he leans over to Momiq's side in the leap (0-1).")]
        [Range(0f, 1f)] public float leapLean = 0.5f;
        [Tooltip("Upward speed the swat gives Momiq (units/s). Higher = he clears his own branch more easily.")]
        [Min(0f)] public float swatHop = 6f;
        [Tooltip("Momiq is knocked to this spot on the branch below: units from the trunk.")]
        [Min(1f)] public float landingFromTrunk = 3.6f;
        [Tooltip("After a swat he slips down this far (units): one mistake is not the end.")]
        [Min(0f)] public float slipAfterSwat = 10f;
        [Tooltip("Seconds of that slip.")]
        [Min(0.05f)] public float slipTime = 0.8f;

        [Tooltip("After a miss he slips down this far (units), so he needs a moment before he can leap again. 0 = he tries again at once.")]
        [Min(0f)] public float slipAfterMiss = 0f;
        [Tooltip("A leap misses if Momiq is in the air at that moment. For the finale: on the last branch there is no higher one to climb to.")]
        public bool jumpEscapes = false;

        [Header("Getting rid of him")]
        [Tooltip("A candy crashing down keeps him on the floor this long (s). Then he runs up the trunk again.")]
        [Min(1f)] public float candyTime = 15f;
        [Tooltip("Last checkpoint reached: seconds until Mom shouts at him. Long enough to finish climbing onto the branch.")]
        [Min(0f)] public float shoutDelay = 0.5f;
        [Tooltip("Seconds from her shout until everyone looks at the tree: the player's time to freeze.")]
        [Min(0f)] public float shoutWarning = 0.8f;
        [Tooltip("How long everyone looks (s).")]
        [Min(0f)] public float shoutLook = 3f;
        [Tooltip("Seconds from her shout until he jumps down.")]
        [Min(0f)] public float jumpAfterShout = 1.2f;

        [Header("Sound: the claws get louder as he gets closer")]
        [Tooltip("Seconds between two scratches while he climbs.")]
        [Min(0.05f)] public float scratchEvery = 0.45f;
        [Tooltip("Seconds between two scratches in the run up the trunk.")]
        [Min(0.05f)] public float rushScratchEvery = 0.12f;
        [Range(0f, 1f)] public float scratchVolumeFar = 0.4f;
        [Range(0f, 1f)] public float scratchVolumeNear = 1f;
        [Tooltip("The growl with the wiggle: the last warning.")]
        [Range(0f, 1f)] public float growlVolume = 0.8f;
        [Tooltip("Claws sliding down the bark after a leap.")]
        [Range(0f, 1f)] public float slideVolume = 0.6f;
        [Tooltip("How far his body rocks with each reach of the claws (degrees).")]
        [Range(0f, 20f)] public float climbSway = 4f;
    }
}
