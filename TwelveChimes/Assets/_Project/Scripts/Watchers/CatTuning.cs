using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// Numbers for Mosh the cat: sleeping, waking, wandering the room, and the hunt
    /// (curious → stalking → wiggle → pounce). Distances are at the game's 60x scale.
    /// Create: right-click in Settings > Create > Twelve Chimes > Cat Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "CatTuning", menuName = "Twelve Chimes/Cat Tuning")]
    public class CatTuning : ScriptableObject
    {
        [Header("Sleeping")]
        [Tooltip("Breaths per second while asleep.")]
        [Min(0f)] public float breathsPerSecond = 0.3f;
        [Tooltip("How much his body swells with each breath (0.04 = 4%).")]
        [Range(0f, 0.2f)] public float breathAmount = 0.05f;

        [Header("Waking")]
        [Tooltip("Wakes when this stage starts (0 = Stage 1 at 7 PM, 1 = Stage 2, 2 = Stage 3 at 9 PM). Set 0 to meet him low on the tree.")]
        [Min(0)] public int wakeAtStage = 2;
        [Tooltip("Also wakes when Momiq touches the star (useful while the star sits below his wake-up stage).")]
        public bool wakeOnGoal = false;
        [Tooltip("Seconds to sit up.")]
        [Min(0.1f)] public float wakeDuration = 1.5f;
        [Tooltip("How fast his head turns to what he looks at (higher = snappier).")]
        [Min(0f)] public float headTurnSharpness = 6f;
        [Tooltip("Volume of his 'mrrp' (waking, and when he hears Momiq).")]
        [Range(0f, 1f)] public float wakeSoundVolume = 0.8f;

        [Header("Wandering (floor, gifts, armchair)")]
        [Tooltip("Walking speed (units/s). 30 = 0.5 m/s at 60x.")]
        [Min(1f)] public float walkSpeed = 30f;
        [Tooltip("Seconds for a hop up or down (onto the gift, the armchair).")]
        [Min(0.1f)] public float hopTime = 0.5f;
        [Tooltip("How high a hop arcs above the higher end (units).")]
        [Min(0f)] public float hopHeight = 6f;
        [Tooltip("Shortest sit at a spot before moving on (s).")]
        [Min(0f)] public float pauseMin = 2f;
        [Tooltip("Longest sit at a spot (s).")]
        [Min(0f)] public float pauseMax = 5f;

        [Header("Senses (unlike the humans, he sees a FROZEN Momiq)")]
        [Tooltip("He hears Momiq moving (not frozen) within this distance (units).")]
        [Min(0f)] public float hearingRange = 60f;
        [Tooltip("He sees Momiq within this distance, moving or frozen, unless furniture or the trunk is in the way (units).")]
        [Min(0f)] public float sightRange = 40f;
        [Tooltip("Layers that block his sight (Obstacle: trunk, furniture). He sees through the thin branches.")]
        public LayerMask sightBlockers = 1 << 11;

        [Header("The hunt")]
        [Tooltip("Shortest time curious (head up, looking) before he can start stalking (s).")]
        [Min(0f)] public float curiousMin = 0.8f;
        [Tooltip("If he hears but does not see Momiq this long, he goes back to wandering (s).")]
        [Min(0f)] public float curiousTime = 3f;
        [Tooltip("Crouched creeping speed (units/s).")]
        [Min(0f)] public float stalkSpeed = 10f;
        [Tooltip("Shortest stalk, tail flicking, before the wiggle (s). The first half of the warning.")]
        [Min(0f)] public float stalkMinTime = 1.5f;
        [Tooltip("He pounces when Momiq is this close along the floor (units).")]
        [Min(1f)] public float pounceRange = 22f;
        [Tooltip("Highest point he can reach in a pounce, from the floor (units). Phase 3: ~30, he doesn't climb the tree yet.")]
        [Min(0f)] public float reachHeight = 30f;
        [Tooltip("Gives up if he can't reach or see Momiq for this long (s).")]
        [Min(0f)] public float giveUpTime = 5f;
        [Tooltip("After giving up, he ignores a Momiq who is out of reach (above Reach Height) this long (s). A Momiq low enough still gets his attention.")]
        [Min(0f)] public float boredTime = 8f;
        [Tooltip("Tail flicks per second while stalking.")]
        [Min(0f)] public float tailFlickRate = 2.5f;
        [Tooltip("How far the tail flicks (degrees).")]
        [Range(0f, 90f)] public float tailFlickAngle = 35f;
        [Tooltip("The bottom wiggle just before the pounce (s). The last warning: move out of reach now.")]
        [Min(0f)] public float wiggleTime = 0.6f;
        [Tooltip("Wiggles per second.")]
        [Min(0f)] public float wiggleRate = 7f;
        [Tooltip("How far his rear sways in the wiggle (degrees).")]
        [Range(0f, 45f)] public float wiggleAngle = 14f;

        [Header("Candy (a knocked-down candy draws him away)")]
        [Tooltip("Running speed to a candy that crashed down (units/s).")]
        [Min(1f)] public float candyRunSpeed = 70f;
        [Tooltip("Stops this close to the candy to play (units).")]
        [Min(0f)] public float candyStopDistance = 8f;
        [Tooltip("Plays with the candy this long, ignoring Momiq (s). Asleep, he sleeps through the crash.")]
        [Min(0f)] public float candyPlayTime = 6f;
        [Tooltip("Paw bats per second while playing.")]
        [Min(0f)] public float candyBatRate = 3f;

        [Header("Pounce and swat")]
        [Tooltip("Seconds from leaving the floor to reaching where Momiq was.")]
        [Min(0.1f)] public float pounceTime = 0.4f;
        [Tooltip("Extra arc height of the pounce (units).")]
        [Min(0f)] public float pounceArc = 4f;
        [Tooltip("The swat hits if Momiq is still within this distance of his paws when he arrives (units).")]
        [Min(0f)] public float swatRadius = 4f;
        [Tooltip("How hard the swat pushes Momiq (units/s, sideways).")]
        [Min(0f)] public float swatSpeed = 8f;
        [Tooltip("Small upward pop of the swat (units/s).")]
        [Min(0f)] public float swatHop = 3f;
        [Tooltip("Seconds Momiq can't steer after a swat.")]
        [Min(0f)] public float swatNoSteerTime = 0.4f;
        [Tooltip("How fast he falls back down after a pounce (units/s²).")]
        [Min(1f)] public float fallGravity = 150f;
        [Tooltip("He lands at least this far from the trunk (units), clear of the gifts.")]
        [Min(0f)] public float landFromTrunk = 22f;
        [Tooltip("Sits and licks a paw this long after a pounce (s): a safe moment.")]
        [Min(0f)] public float recoverTime = 3f;
        [Tooltip("Volume of the pounce sound.")]
        [Range(0f, 1f)] public float pounceSoundVolume = 0.7f;
    }
}
