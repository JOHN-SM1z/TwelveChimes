using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Every number that shapes how Momiq feels. Lives in an asset so John can tune feel
    /// in the Inspector (even during Play mode) without touching code.
    /// Defaults come from CLAUDE.md and SPEC_ADDENDUM.md (C1).
    /// </summary>
    [CreateAssetMenu(fileName = "MomiqTuning", menuName = "Twelve Chimes/Momiq Tuning")]
    public class MomiqTuning : ScriptableObject
    {
        [Header("Ground movement")]
        [Tooltip("Walking speed in units per second.")]
        public float walkSpeed = 4f;
        [Tooltip("Running speed (Run held) in units per second.")]
        public float runSpeed = 6.5f;
        [Tooltip("How fast Momiq speeds up (units/s²). Higher = snappier.")]
        public float acceleration = 20f;
        [Tooltip("How fast Momiq slows down when you let go (units/s²).")]
        public float deceleration = 26f;
        [Tooltip("Fraction of ground control you keep in the air (0 = none, 1 = full).")]
        [Range(0f, 1f)] public float airControl = 0.6f;
        [Tooltip("How fast Momiq turns to face where he walks (degrees per second).")]
        public float turnSpeed = 600f;
        [Tooltip("Below this horizontal speed Momiq counts as standing still (for watchers).")]
        public float movingSpeedThreshold = 0.2f;

        [Header("Jump and gravity")]
        [Tooltip("Height of a full jump in units.")]
        public float jumpHeight = 2.2f;
        [Tooltip("Gravity in units/s². Must be negative.")]
        public float gravity = -25f;
        [Tooltip("Extra gravity while falling. Above 1 makes jumps feel less floaty.")]
        public float fallGravityMultiplier = 1.4f;
        [Tooltip("Fastest Momiq can fall (units/s).")]
        public float maxFallSpeed = 30f;
        [Tooltip("You can still jump this long (s) after walking off an edge.")]
        public float coyoteTime = 0.12f;
        [Tooltip("A jump pressed this long (s) before landing still happens.")]
        public float jumpBuffer = 0.12f;
        [Tooltip("Small downward speed while grounded, keeps Momiq glued to slopes.")]
        public float groundStickSpeed = 2f;

        [Header("Grab")]
        [Tooltip("Layers Momiq can grab (set to Climbable).")]
        public LayerMask climbableLayers = 1 << 8;
        [Tooltip("Height of Momiq's hands above his feet when reaching forward.")]
        public float handHeight = 1.4f;
        [Tooltip("Height of Momiq's head above his feet (origin of the upward grab check).")]
        public float headHeight = 1.7f;
        [Tooltip("Radius of both grab checks.")]
        public float grabRadius = 0.35f;
        [Tooltip("How far the forward grab check reaches.")]
        public float grabForwardDistance = 0.8f;
        [Tooltip("How far the upward grab check reaches (for branches overhead).")]
        public float grabUpDistance = 0.6f;
        [Tooltip("Ignore surfaces whose normal points down at Momiq more than this (dot with up).")]
        public float grabMinNormalUp = -0.5f;
        [Tooltip("Lowest a hold may be, measured from Momiq's feet.")]
        public float grabMinHeight = 0.8f;
        [Tooltip("Highest a hold may be, measured from Momiq's feet.")]
        public float grabMaxHeight = 2.8f;
        [Tooltip("Farthest a hold may be sideways from Momiq's centre.")]
        public float grabMaxHorizontal = 1.8f;
        [Tooltip("How far the forward check reaches for the cap of a glass bauble. The glass keeps his body off, so he leans over it.")]
        public float swingGrabDistance = 2.4f;
        [Tooltip("Farthest the cap may be sideways. A little more than where he hangs on it (BaubleTuning, Hang Distance).")]
        public float swingGrabHorizontal = 3f;
        [Tooltip("Jump pressed on a swinging bauble: he waits for the moment that throws him onto a branch, at most this long (s), then leaps anyway.")]
        public float leapWait = 7f;
        [Tooltip("How fast he pulls himself to a hold he has just caught (u/s), and the shortest and longest time that takes (s).")]
        public float reachSpeed = 9f;
        public float reachTimeMin = 0.06f;
        public float reachTimeMax = 0.2f;
        [Tooltip("Capsules steeper than this (|dot with up|) are not grabbable, e.g. the trunk.")]
        [Range(0f, 1f)] public float maxGrabbableSlope = 0.6f;
        [Tooltip("After dropping from a hold, grabbing is blocked for this long (s).")]
        public float grabCooldownAfterDrop = 0.3f;

        [Header("Catching a hold after a jump (without the Grab key)")]
        [Tooltip("After his own jump Momiq catches a branch or edge by himself. Off = the player must press or hold Grab, as before Dec 23, 2026.")]
        public bool catchAfterJump = true;
        [Tooltip("On the way up he waits until the hold is no higher than this above his feet, so the jump is seen before the catch.")]
        public float catchReach = 2.1f;
        [Tooltip("He also catches holds up to this much lower than the place he jumped from. Anything deeper he falls past, unless Grab is held.")]
        public float catchBelowJump = 0.3f;
        [Tooltip("Grab pressed this soon (s) after a catch doesn't let go: the player only wanted to help.")]
        public float letGoPause = 0.4f;
        [Tooltip("Turning the stick by more than this (degrees) after a catch gives A, S and D their hanging meaning back.")]
        public float caughtStickTurn = 60f;

        [Header("Hanging")]
        [Tooltip("Shimmy speed along a branch or ledge (units/s).")]
        public float shimmySpeed = 1.5f;
        [Tooltip("How far Momiq's feet hang below the hold point.")]
        public float hangDrop = 1.9f;
        [Tooltip("Gap between a branch's surface and Momiq's centre while hanging.")]
        public float hangSideGap = 0.25f;
        [Tooltip("Gap between a box face and Momiq's centre while hanging on its edge.")]
        public float ledgeSideOffset = 0.45f;
        [Tooltip("Shimmy stops this far before a branch tip or box corner.")]
        public float holdEndMargin = 0.5f;
        [Tooltip("How far onto a box top Momiq steps after climbing a ledge.")]
        public float ledgeClimbInset = 0.6f;
        [Tooltip("Stick push (0–1) needed to climb up or drop while hanging.")]
        [Range(0.1f, 1f)] public float hangStickThreshold = 0.5f;

        [Header("Climbing up")]
        [Tooltip("Time (s) of the climb from hanging onto the top of a branch.")]
        public float climbUpDuration = 0.6f;
        [Tooltip("Part of the climb (0–1) spent rising before moving onto the top.")]
        [Range(0.1f, 0.9f)] public float climbRiseFraction = 0.6f;

        [Header("Grip")]
        [Tooltip("Full grip.")]
        public float gripMax = 100f;
        [Tooltip("Grip lost per second while hanging.")]
        public float gripDrainHanging = 8f;
        [Tooltip("Grip lost per second while hanging AND frozen. The core tension: hiding still costs grip.")]
        public float gripDrainHangingFrozen = 12f;
        [Tooltip("Grip regained per second while standing on solid footing.")]
        public float gripRefillStanding = 25f;
        [Tooltip("Grip spent each time Momiq pulls himself up onto a branch.")]
        public float gripClimbUpCost = 5f;
        [Tooltip("Below this grip the ring warns (flashes and pulses).")]
        public float gripLowWarning = 30f;
        [Tooltip("After grip runs out, Momiq can't grab again until grip is back to this.")]
        public float gripRegrabMinimum = 20f;
        [Tooltip("When grip runs out, if nothing is below within this distance, respawn instead of falling forever.")]
        public float gripSafetyNetDistance = 40f;

        [Header("Freeze")]
        [Tooltip("Freeze must be held this long (s) before Momiq is frozen.")]
        public float freezeEnterTime = 0.08f;
        [Tooltip("After letting go of Freeze, Momiq stays frozen this long (s).")]
        public float unfreezeDelay = 0.1f;
        [Tooltip("Brightness multiplier on Momiq's colour while frozen.")]
        [Range(0.3f, 1f)] public float frozenBrightness = 0.85f;
        [Tooltip("Smallest scale of the frozen 'breath' pulse (1 = no pulse).")]
        [Range(0.8f, 1f)] public float frozenPulseScale = 0.98f;
        [Tooltip("Frozen pulse speed in pulses per second.")]
        public float frozenPulseHz = 1f;
    }
}
