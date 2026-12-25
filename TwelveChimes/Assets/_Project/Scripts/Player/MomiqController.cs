using System;
using TwelveChimes.Core;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Player
{
    public enum MomiqState { Grounded, Airborne, Hanging, Climbing }

    /// <summary>
    /// Moves Momiq: walk, run, jump, grab, hang, shimmy, climb up, and freeze.
    /// Frozen is a flag on top of the state (not a fifth state), so "frozen while hanging"
    /// is simply Hanging + IsFrozen, which is exactly what the grip rules need.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(MomiqInput))]
    public class MomiqController : MonoBehaviour
    {
        [Tooltip("Drag Settings/MomiqTuning here. All feel numbers live in that asset.")]
        [SerializeField] private MomiqTuning tuning;
        [Tooltip("Camera that movement is relative to. Empty = the Main Camera.")]
        [SerializeField] private Transform cameraTransform;
        [Tooltip("Draw the grab checks and current hold in the Scene view.")]
        [SerializeField] private bool drawGizmos = true;

        private CharacterController controller;
        private MomiqInput input;

        private Vector3 velocity;
        private float lastGroundedTime = float.NegativeInfinity;
        private float lastJumpPressedTime = float.NegativeInfinity;
        private float grabCooldownUntil;

        // After a jump of his own he catches a hold by himself, without the Grab key. Not after a fall, a drop or a swat:
        // then only holding Grab saves him.
        private bool ownJump;
        private Collider standingOn;   // what he stood on last, also in the moment of the jump
        private Collider jumpedFrom;
        private float jumpedFromHeight;

        // How he was pushing when he caught the hold. Until he lets go of that direction it still means "that way",
        // not "let go" (S) or "slide along" (A, D).
        private Vector2 caughtStick;
        private bool caughtByJump;
        private float caughtTime = float.NegativeInfinity;

        // He pulls himself to a hold over a moment instead of being there at once.
        private Vector3 reachFrom;
        private Quaternion reachFromRotation;
        private float reachTime;
        private bool climbAfterReach;

        private float freezeHeldTime;
        private float freezeReleasedTime;

        private GrabHold hold;
        private float holdT;

        // What Momiq stands on and where his feet are on it, so a bending branch (or, later, a
        // swinging bauble) carries him along instead of dropping away from under his feet.
        private Transform platform;
        private Vector3 platformLocalFeet;

        private float knockedUntil = float.NegativeInfinity; // no steering while being pushed back

        // Leaving a swinging bauble: he flies with its speed (air steering can't brake that back
        // down to walking speed), and that one bauble can't be re-grabbed for a moment.
        private Vector3 swingVelocity;
        private Vector3 lastBeside;
        private float launchSpeed;
        private bool leapWanted; // Jump was pressed on a swing: he leaps as soon as the leap gets him somewhere
        private Vector3 leapToward; // where he leaps to; also in the air, until he is somewhere (zero = no leap)
        private float leapWantedTime;
        private Collider justReleased;
        private float justReleasedUntil;

        private Vector3 climbStart, climbEnd;
        private float climbStartTime;

        private bool movedThisFrame;
        private bool carried; // in somebody's hand

        public MomiqState State { get; private set; } = MomiqState.Airborne;
        public bool IsFrozen { get; private set; }
        /// <summary>True when a watcher should see Momiq as moving this frame.</summary>
        public bool IsMoving { get; private set; }
        /// <summary>Somebody has noticed him: he goes stiff, too late, until he stands at the checkpoint again.</summary>
        public bool Caught { get; set; }
        /// <summary>The GripSystem turns this off after a grip-out fall until grip refills.</summary>
        public bool GrabAllowed { get; set; } = true;
        public GrabHold CurrentHold => State == MomiqState.Hanging ? hold : null;
        /// <summary>What he is pulling himself up onto, or null when he isn't climbing up. It carries his weight meanwhile.</summary>
        public Collider ClimbCollider => State == MomiqState.Climbing && hold != null ? hold.Collider : null;
        /// <summary>His speed on foot and in the air (zero while hanging or climbing up).</summary>
        public Vector3 Velocity => velocity;
        /// <summary>Actual horizontal movement from the last grounded Move, excluding platform motion.</summary>
        public float GroundTravelSpeed { get; private set; }
        /// <summary>In the air after letting go of a swinging bauble.</summary>
        public bool LeaptOffSwing => State == MomiqState.Airborne && launchSpeed > 0f;
        /// <summary>Shimmying this frame: -1 = fully to his left, 1 = to his right, 0 = not.</summary>
        public float ShimmyDirection { get; private set; }
        /// <summary>How far the climb-up move is, 0 to 1 (0 when he isn't climbing up).</summary>
        public float ClimbProgress { get; private set; }
        /// <summary>Tag of whatever Momiq is standing on ("Branch", "Bauble"...), or null.</summary>
        public string GroundTag { get; private set; }
        /// <summary>The collider Momiq is standing on, or null. Branches use it to know they carry him.</summary>
        public Collider GroundCollider { get; private set; }

        public event Action<MomiqState> StateChanged;
        public event Action<bool> FrozenChanged;
        public event Action Teleported;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            input = GetComponent<MomiqInput>();
            if (tuning == null)
            {
                Debug.LogError("MomiqController: the Tuning field is empty. Drag Settings/MomiqTuning into it.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            movedThisFrame = false;
            ShimmyDirection = 0f;
            GroundTravelSpeed = 0f;
            ClimbProgress = 0f;
            UpdateFreeze(); // also in the hand: whoever is caught in the middle of a climb goes stiff now
            if (carried) { IsMoving = false; return; }
            if (input.JumpPressed) lastJumpPressedTime = Time.time;

            switch (State)
            {
                case MomiqState.Grounded:
                case MomiqState.Airborne: UpdateFreeMovement(dt); break;
                case MomiqState.Hanging: UpdateHanging(dt); break;
                case MomiqState.Climbing: UpdateClimbing(); break;
            }

            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            IsMoving = movedThisFrame || State == MomiqState.Climbing
                       || (State != MomiqState.Hanging && !IsFrozen && flat.magnitude > tuning.movingSpeedThreshold);
        }

        // ---------------- Freeze ----------------

        private void UpdateFreeze()
        {
            // You can't freeze halfway through pulling yourself onto a branch.
            bool wants = (input.FreezeHeld || Caught) && State != MomiqState.Climbing;

            if (wants) { freezeHeldTime += Time.deltaTime; freezeReleasedTime = 0f; }
            else { freezeReleasedTime += Time.deltaTime; freezeHeldTime = 0f; }

            bool frozen = IsFrozen;
            if (!IsFrozen && wants && (Caught || freezeHeldTime >= tuning.freezeEnterTime)) frozen = true;
            else if (IsFrozen && !wants && (freezeReleasedTime >= tuning.unfreezeDelay || State == MomiqState.Climbing)) frozen = false;

            if (frozen == IsFrozen) return;
            IsFrozen = frozen;
            FrozenChanged?.Invoke(IsFrozen);
        }

        // ---------------- Ground and air ----------------

        private void UpdateFreeMovement(float dt)
        {
            bool grounded = State == MomiqState.Grounded;
            if (grounded) lastGroundedTime = Time.time;
            if (grounded) FollowPlatform();

            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);

            if (Time.time < knockedUntil)
            {
                movedThisFrame = true; // being flung about is movement a watcher can see
            }
            else if (IsFrozen)
            {
                // A frozen ornament is stiff: it stops dead on the ground, and in the air
                // it just falls with whatever momentum it had, with no steering.
                if (grounded) horizontal = Vector3.zero;
            }
            else if (!grounded && launchSpeed > 0f)
            {
                Vector3 wish = CameraRelative(input.Move);
                horizontal = LaunchedSteer(horizontal, wish, launchSpeed, input.RunHeld, tuning, dt);
                Vector3 look = wish.sqrMagnitude > 0.0001f ? wish : leapToward;
                if (look.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look, Vector3.up), tuning.turnSpeed * dt);
            }
            else
            {
                Vector3 wish = CameraRelative(input.Move);
                horizontal = Steer(horizontal, wish, input.RunHeld, grounded, tuning, dt);

                if (wish.sqrMagnitude > 0.0001f)
                {
                    Quaternion face = Quaternion.LookRotation(wish, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, face, tuning.turnSpeed * dt);
                }

                bool jumpBuffered = Time.time - lastJumpPressedTime <= tuning.jumpBuffer;
                bool canCoyoteJump = Time.time - lastGroundedTime <= tuning.coyoteTime;
                if (jumpBuffered && canCoyoteJump && velocity.y <= 0.01f)
                {
                    velocity.y = JumpSpeed;
                    lastJumpPressedTime = float.NegativeInfinity;
                    lastGroundedTime = float.NegativeInfinity;
                    grounded = false;
                    movedThisFrame = true;
                    BeginOwnJump(standingOn);
                }
            }

            if (grounded && velocity.y < 0f) velocity.y = -tuning.groundStickSpeed;
            else velocity.y = Fall(velocity.y, tuning, dt);

            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            GroundTag = null;
            GroundCollider = null;
            Vector3 beforeMove = transform.position;
            CollisionFlags flags = controller.Move(velocity * dt);
            bool nowGrounded = (flags & CollisionFlags.Below) != 0;
            if (nowGrounded)
            {
                Vector3 travel = transform.position - beforeMove;
                GroundTravelSpeed = new Vector2(travel.x, travel.z).magnitude / dt;
            }
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f; // bonk head, start falling

            SetState(nowGrounded ? MomiqState.Grounded : MomiqState.Airborne);
            platform = nowGrounded && GroundCollider != null ? GroundCollider.transform : null;
            if (nowGrounded) standingOn = GroundCollider;
            if (platform != null) platformLocalFeet = platform.InverseTransformPoint(transform.position);

            // Grab next to a candy ornament knocks it down instead of grabbing (no grip needed).
            bool knocked = !IsFrozen && State == MomiqState.Grounded && input.GrabPressed
                           && CandyOrnament.TryKnockNear(transform.position + controller.center);
            if (knocked) movedThisFrame = true; // a swipe of the arm: watchers see it
            else if (!IsFrozen && GrabAllowed && Time.time >= grabCooldownUntil)
            {
                // Press Grab to grab; or keep it held while falling past a branch to catch it.
                bool tryGrab = input.GrabPressed || (State == MomiqState.Airborne && input.GrabHeld);
                bool caught = tryGrab && TryGrab();
                if (!caught && State == MomiqState.Airborne && ownJump && tuning.catchAfterJump) TryCatch();
            }
        }

        /// <summary>One frame of gravity in the air. Static so the editor's reach checker flies the same arc.</summary>
        public static float Fall(float verticalSpeed, MomiqTuning tuning, float dt)
        {
            float g = tuning.gravity * (verticalSpeed < 0f ? tuning.fallGravityMultiplier : 1f);
            return Mathf.Max(verticalSpeed + g * dt, -tuning.maxFallSpeed);
        }

        /// <summary>Walking, running and air steering, one frame. Static so the editor's reach checker moves the same way.</summary>
        public static Vector3 Steer(Vector3 horizontal, Vector3 wish, bool running, bool grounded, MomiqTuning tuning, float dt)
        {
            Vector3 target = wish * (running ? tuning.runSpeed : tuning.walkSpeed);
            float rate = target.sqrMagnitude > 0.0001f ? tuning.acceleration : tuning.deceleration;
            if (!grounded) rate *= tuning.airControl;
            return Vector3.MoveTowards(horizontal, target, rate * dt);
        }

        /// <summary>
        /// Air steering after leaving a swing: the stick adds speed as usual, but nothing brakes
        /// him below the speed he left the swing with, so a good swing carries him further than a jump.
        /// </summary>
        public static Vector3 LaunchedSteer(Vector3 horizontal, Vector3 wish, float launchSpeed, bool running, MomiqTuning tuning, float dt)
        {
            float limit = Mathf.Max(launchSpeed, running ? tuning.runSpeed : tuning.walkSpeed);
            return Vector3.ClampMagnitude(horizontal + wish * (tuning.acceleration * tuning.airControl * dt), limit);
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y <= 0.5f) return;
            GroundTag = hit.collider.tag;
            GroundCollider = hit.collider;
        }

        /// <summary>Move with whatever he stands on, if it moved since last frame.</summary>
        private void FollowPlatform()
        {
            if (platform == null) return;
            Vector3 carried = platform.TransformPoint(platformLocalFeet) - transform.position;
            if (carried.sqrMagnitude > 1e-8f) controller.Move(carried);
        }

        private Vector3 CameraRelative(Vector2 stick)
        {
            Transform cam = cameraTransform != null ? cameraTransform : transform;
            Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
            Vector3 wish = forward * stick.y + right * stick.x;
            return wish.sqrMagnitude > 1f ? wish.normalized : wish;
        }

        // ---------------- Grab ----------------

        private bool TryGrab()
        {
            Collider ignore = Time.time < justReleasedUntil ? justReleased : null;
            if (!FindGrab(transform.position, transform.forward, controller.center, tuning, out GrabHold candidate, out float t, ignore))
                return false;
            EnterHang(candidate, t);
            return true;
        }

        // Directions tried around the one he is heading in, so a jump that is aimed a little to the side still catches.
        private static readonly float[] CatchTurns = { 0f, 35f, -35f, 70f, -70f };

        private float JumpSpeed => Mathf.Sqrt(2f * -tuning.gravity * tuning.jumpHeight);

        private void BeginOwnJump(Collider from)
        {
            ownJump = true;
            jumpedFrom = from;
            jumpedFromHeight = transform.position.y;
        }

        /// <summary>
        /// The catch at the top of his own jump: anything he could grab that is not lower than where he jumped from.
        /// He waits until his hands are level with it (or he starts to fall), so the jump is seen before the catch.
        /// </summary>
        private bool TryCatch()
        {
            Vector3 wish = CameraRelative(input.Move);
            // Without a key held: where he leapt to (that is what the forecast in SwingLeap looked at), or where he looks.
            Vector3 ahead = wish.sqrMagnitude > 0.01f ? wish.normalized
                : LeaptOffSwing && leapToward != Vector3.zero ? leapToward : transform.forward;
            Collider ignore = Time.time < justReleasedUntil ? justReleased : jumpedFrom;
            if (!FindCatch(transform.position, ahead, velocity.y, jumpedFromHeight, controller.center, tuning, ignore, out GrabHold found, out float t))
                return false;
            EnterHang(found, t);
            return true;
        }

        /// <summary>
        /// The catch rule in one place: what would he catch here, flying up or down at this speed after a jump from that height?
        /// Static so the forecast of a leap (SwingLeap) uses exactly this rule.
        /// </summary>
        public static bool FindCatch(Vector3 feet, Vector3 ahead, float verticalSpeed, float jumpedFromHeight, Vector3 controllerCenter,
            MomiqTuning tuning, Collider ignore, out GrabHold hold, out float holdT)
        {
            foreach (float turn in CatchTurns)
            {
                Vector3 toward = Quaternion.AngleAxis(turn, Vector3.up) * ahead;
                if (!FindGrab(feet, toward, controllerCenter, tuning, out hold, out holdT, ignore)) continue;
                float height = hold.PointAt(holdT).y;
                if (height < jumpedFromHeight - tuning.catchBelowJump) continue;
                if (verticalSpeed > 0f && height - feet.y > tuning.catchReach) continue;
                return true;
            }
            hold = null;
            holdT = 0f;
            return false;
        }

        /// <summary>
        /// The grab rules in one place: could Momiq, with feet at <paramref name="feet"/> and
        /// facing <paramref name="forward"/>, grab something right now? Public and static so
        /// the editor's branch-reach checker tests level layouts with exactly the game's rules.
        /// </summary>
        public static bool FindGrab(Vector3 feet, Vector3 forward, Vector3 controllerCenter, MomiqTuning tuning,
            out GrabHold hold, out float holdT, Collider ignore = null)
        {
            hold = null;
            holdT = 0f;
            Vector3 hand = feet + Vector3.up * tuning.handHeight;
            Vector3 head = feet + Vector3.up * tuning.headHeight;
            Vector3 center = feet + controllerCenter;

            // Two checks: forward for branches in front, upward for branches overhead
            // (jumping up under a branch is the most common move, a forward-only check misses it).
            bool fwdHit = Physics.SphereCast(hand, tuning.grabRadius, forward, out RaycastHit fwd,
                tuning.grabForwardDistance, tuning.climbableLayers, QueryTriggerInteraction.Ignore);
            bool upHit = Physics.SphereCast(head, tuning.grabRadius, Vector3.up, out RaycastHit up,
                tuning.grabUpDistance, tuning.climbableLayers, QueryTriggerInteraction.Ignore);

            RaycastHit first = default, second = default;
            int count = 0;
            if (fwdHit && upHit)
            {
                bool fwdCloser = fwd.distance <= up.distance;
                first = fwdCloser ? fwd : up;
                second = fwdCloser ? up : fwd;
                count = 2;
            }
            else if (fwdHit) { first = fwd; count = 1; }
            else if (upHit) { first = up; count = 1; }

            // The cap of a glass bauble: the glass keeps his body away from it, so he leans over it and reaches further.
            if (count == 0 && Physics.SphereCast(hand, tuning.grabRadius, forward, out RaycastHit far, tuning.swingGrabDistance,
                    tuning.climbableLayers, QueryTriggerInteraction.Ignore) && far.collider.GetComponentInParent<IHoldProvider>() != null)
            {
                first = far;
                count = 1;
            }

            for (int i = 0; i < count; i++)
            {
                RaycastHit h = i == 0 ? first : second;
                if (ignore != null && h.collider == ignore) continue;
                // Skip flat undersides facing down at us (the bottom of a box or shelf). Round
                // holds (branches, a bauble's cap) are exempt: they are held by their middle, and
                // the upward check always hits one overhead on its underside.
                bool roundHold = h.collider is CapsuleCollider || h.collider is SphereCollider;
                if (!roundHold && Vector3.Dot(h.normal, Vector3.up) < tuning.grabMinNormalUp) continue;
                if (!GrabHold.TryCreate(h.collider, h.point, center, tuning, out GrabHold candidate)) continue;

                float t = candidate.ClosestT(hand);
                Vector3 p = candidate.PointAt(t);
                float height = p.y - feet.y;
                float sideways = Vector3.ProjectOnPlane(p - feet, Vector3.up).magnitude;
                if (height < tuning.grabMinHeight || height > tuning.grabMaxHeight) continue;
                if (sideways > (candidate.Swing != null ? tuning.swingGrabHorizontal : tuning.grabMaxHorizontal)) continue;

                hold = candidate;
                holdT = t;
                return true;
            }
            return false;
        }

        private void EnterHang(GrabHold newHold, float t)
        {
            hold = newHold;
            holdT = t;
            hold.Swing?.Nudge(velocity); // jumping onto a bauble sets it swinging
            caughtStick = input.Move.magnitude > tuning.hangStickThreshold ? input.Move : Vector2.zero;
            caughtByJump = ownJump;
            caughtTime = Time.time;
            velocity = Vector3.zero;
            swingVelocity = Vector3.zero;
            leapWanted = false;
            // While hanging or climbing, the hold places Momiq directly; the CharacterController
            // would otherwise push him out of the branch he is holding.
            controller.enabled = false;
            reachFrom = transform.position;
            reachFromRotation = transform.rotation;
            reachTime = Mathf.Clamp(Vector3.Distance(reachFrom, hold.HangFeetPosition(holdT, tuning)) / tuning.reachSpeed, tuning.reachTimeMin, tuning.reachTimeMax);
            climbAfterReach = false;
            lastBeside = hold.HangFeetPosition(holdT, tuning);
            SnapToHold();
            SetState(MomiqState.Hanging);
        }

        private bool Reaching => Time.time - caughtTime < reachTime;

        // ---------------- Hanging ----------------

        private void UpdateHanging(float dt)
        {
            if (hold == null || !hold.IsValid) { Drop(); return; }
            if (hold.Swing != null) { UpdateSwinging(dt); return; }

            if (IsFrozen) climbAfterReach = false; // he has changed his mind: no climb when Freeze is let go
            if (Reaching)
            {
                climbAfterReach |= input.JumpPressed && !IsFrozen;
                movedThisFrame = true;
            }
            else if (!IsFrozen)
            {
                Vector2 stick = input.Move;
                Vector3 facing = -hold.Outward;
                Vector3 right = Vector3.Cross(Vector3.up, facing);

                bool stillPushing = StillPushingAsCaught(stick);
                if (stick.y > tuning.hangStickThreshold || input.JumpPressed || climbAfterReach || stillPushing && caughtByJump) { StartClimbUp(); return; }
                if (stick.y < -tuning.hangStickThreshold && !stillPushing || LetGoPressed) { Drop(); return; }

                float length = hold.Length;
                if (length > 0.01f && Mathf.Abs(stick.x) > 0.1f && !stillPushing)
                {
                    float alongLine = Vector3.Dot(right, hold.Direction); // +1 if pushing right moves toward B
                    float before = holdT;
                    holdT = Mathf.Clamp01(holdT + stick.x * alongLine * tuning.shimmySpeed * dt / length);
                    movedThisFrame = !Mathf.Approximately(before, holdT);
                    if (movedThisFrame) ShimmyDirection = Mathf.Clamp(stick.x, -1f, 1f);
                }
            }

            SnapToHold(); // also follows a branch that bends or swings
        }

        // Jumping with the camera beside or in front of him, the key that leads to the branch can be A, S or D. As long as
        // he keeps pushing it, he wants to go on that way.
        private bool StillPushingAsCaught(Vector2 stick)
        {
            if (caughtStick == Vector2.zero) return false;
            if (stick.magnitude > tuning.hangStickThreshold && Vector2.Angle(stick, caughtStick) < tuning.caughtStickTurn) return true;
            caughtStick = Vector2.zero;
            return false;
        }

        // Somebody who presses Grab at the top of a jump, a moment after he has caught on by himself, doesn't want to let go.
        private bool LetGoPressed => input.GrabPressed && Time.time - caughtTime > tuning.letGoPause;

        // On a bauble: the stick pumps the swing (toward where you push). Jump makes him leap at the next
        // good moment, with a jump on top of the swing's speed; until then he keeps swinging that way by himself.
        // Grab lets go at once, without a jump. Frozen, he just rides it and forgets about leaping.
        private void UpdateSwinging(float dt)
        {
            if (IsFrozen) leapWanted = false;
            else
            {
                if (LetGoPressed) { LetGo(jump: false); return; }
                Vector3 steer = CameraRelative(input.Move), wish = steer;
                if (input.JumpPressed && !leapWanted)
                {
                    leapWanted = true;
                    leapWantedTime = Time.time;
                    leapToward = -hold.Outward;
                }
                if (leapWanted)
                {
                    if (steer.sqrMagnitude > 0.01f) leapToward = steer.normalized;
                    else wish = leapToward;
                    Vector3 launch = swingVelocity + Vector3.up * JumpSpeed;
                    if (Time.time - leapWantedTime > tuning.leapWait
                        || SwingLeap.Reaches(transform.position, launch, steer, leapToward, input.RunHeld, controller.center, hold.Collider, tuning))
                    {
                        LetGo(jump: true);
                        return;
                    }
                }
                if (wish.sqrMagnitude > 0.01f)
                {
                    hold.Swing.Pump(wish);
                    movedThisFrame = true;
                }
            }
            // The swing's own speed: while he still reaches for the cap, his own position moves differently.
            Vector3 beside = hold.HangFeetPosition(holdT, tuning);
            swingVelocity = Reaching ? Vector3.zero : (beside - lastBeside) / dt;
            lastBeside = beside;
            SnapToHold();
        }

        private void LetGo(bool jump)
        {
            Collider from = hold.Collider;
            Vector3 toward = leapToward;
            Drop();
            if (jump)
            {
                leapToward = toward;
                velocity.y += JumpSpeed;
                BeginOwnJump(from);
            }
            movedThisFrame = true;
        }

        private void SnapToHold()
        {
            Vector3 at = hold.HangFeetPosition(holdT, tuning);
            Quaternion facing = Quaternion.LookRotation(-hold.Outward, Vector3.up);
            if (Reaching)
            {
                float p = Mathf.SmoothStep(0f, 1f, (Time.time - caughtTime) / reachTime);
                at = Vector3.Lerp(reachFrom, at, p);
                facing = Quaternion.Slerp(reachFromRotation, facing, p);
            }
            transform.SetPositionAndRotation(at, facing);
        }

        /// <summary>Where his hands are on the branch while hanging (his feet position otherwise).</summary>
        public Vector3 HandPosition => State == MomiqState.Hanging && hold != null ? hold.PointAt(holdT) : transform.position;

        /// <summary>
        /// Pushed by a hazard (needle tips). On his feet or in the air: a small hop in direction
        /// <paramref name="push"/>, with no steering for <paramref name="duration"/> s. Hanging: he slides
        /// <paramref name="hangSlide"/> u along the branch that way instead, still holding on.
        /// </summary>
        public void KnockBack(Vector3 push, float speed, float hop, float duration, float hangSlide)
        {
            push = Vector3.ProjectOnPlane(push, Vector3.up);
            if (push.sqrMagnitude < 1e-6f) push = -transform.forward;
            push.Normalize();

            switch (State)
            {
                case MomiqState.Hanging:
                    float step = hangSlide / Mathf.Max(hold.Length, 0.01f);
                    float up = Mathf.Clamp01(holdT + step), down = Mathf.Clamp01(holdT - step);
                    Vector3 here = hold.PointAt(holdT);
                    holdT = Vector3.Dot(hold.PointAt(up) - here, push) >= Vector3.Dot(hold.PointAt(down) - here, push) ? up : down;
                    SnapToHold();
                    movedThisFrame = true;
                    break;

                case MomiqState.Grounded:
                case MomiqState.Airborne:
                    velocity = push * speed + Vector3.up * Mathf.Max(velocity.y, hop);
                    knockedUntil = Time.time + duration;
                    ownJump = false;
                    SetState(MomiqState.Airborne);
                    movedThisFrame = true;
                    break;
                // Climbing: the climb-up move finishes first; the grip cost still applies.
            }
        }

        /// <summary>
        /// Swatted by Mosh: knocked off whatever he is on (he lets go if hanging or climbing up),
        /// pushed along <paramref name="push"/>, and can't steer for <paramref name="duration"/> s.
        /// He falls to the branch below; holding Grab can still catch a lower branch.
        /// </summary>
        public void Swat(Vector3 push, float speed, float hop, float duration)
        {
            if (State == MomiqState.Hanging || State == MomiqState.Climbing) Drop();
            KnockBack(push, speed, hop, duration, 0f);
            // Not the branch he was just knocked off: a short grab pause lets him clear it first.
            grabCooldownUntil = Time.time + tuning.grabCooldownAfterDrop;
            GameEvents.RaiseCatSwat(this);
        }

        /// <summary>Seconds in the air when he is thrown up at <paramref name="hop"/> u/s and lands <paramref name="drop"/> u lower.</summary>
        public float FlightTime(float hop, float drop)
        {
            float rise = hop * hop / (-2f * tuning.gravity);
            float fall = Mathf.Max(0f, rise + drop);
            return hop / -tuning.gravity + Mathf.Sqrt(2f * fall / (-tuning.gravity * tuning.fallGravityMultiplier));
        }

        /// <summary>Let go of the hold. Used by the drop input and by GripSystem when grip runs out.</summary>
        public void Drop()
        {
            if (State != MomiqState.Hanging && State != MomiqState.Climbing) return;
            bool swinging = State == MomiqState.Hanging && hold != null && hold.Swing != null;
            if (swinging)
            {
                // Off a swing he keeps its speed, and only that bauble is out of reach for a moment.
                velocity = swingVelocity;
                justReleased = hold.Collider;
                justReleasedUntil = Time.time + tuning.grabCooldownAfterDrop;
            }
            else
            {
                velocity = Vector3.zero;
                grabCooldownUntil = Time.time + tuning.grabCooldownAfterDrop;
            }
            hold = null;
            leapToward = Vector3.zero;
            controller.enabled = true;
            SetState(MomiqState.Airborne);
            launchSpeed = swinging ? new Vector3(velocity.x, 0f, velocity.z).magnitude : 0f;
        }

        // ---------------- Climbing up ----------------

        private void StartClimbUp()
        {
            climbStart = transform.position;
            climbEnd = hold.StandFeetPosition(holdT);
            climbStartTime = Time.time;
            SetState(MomiqState.Climbing);
        }

        private void UpdateClimbing()
        {
            float p = Mathf.Clamp01((Time.time - climbStartTime) / Mathf.Max(tuning.climbUpDuration, 0.01f));
            float rise = tuning.climbRiseFraction;
            ClimbProgress = p;
            // The hold may move meanwhile (a sagging tinsel strand): aim at where its top is now, or he ends up inside it.
            if (hold.IsValid) climbEnd = hold.StandFeetPosition(holdT);

            // Rise first, then move onto the top, so Momiq doesn't drag through the branch.
            Vector3 corner = new Vector3(climbStart.x, climbEnd.y, climbStart.z);
            transform.position = p < rise
                ? Vector3.Lerp(climbStart, corner, Mathf.SmoothStep(0f, 1f, p / rise))
                : Vector3.Lerp(corner, climbEnd, Mathf.SmoothStep(0f, 1f, (p - rise) / (1f - rise)));

            if (p < 1f) return;
            hold = null;
            velocity = Vector3.zero;
            controller.enabled = true;
            SetState(MomiqState.Grounded);
        }

        // ---------------- Shared ----------------

        /// <summary>Instantly moves Momiq (used by checkpoints/respawn). Position is his feet.</summary>
        public void Teleport(Vector3 feetPosition, Quaternion rotation)
        {
            hold = null;
            velocity = Vector3.zero;
            controller.enabled = false;
            transform.SetPositionAndRotation(feetPosition, rotation);
            controller.enabled = true;
            launchSpeed = 0f;
            ownJump = false;
            // A checkpoint starts a new movement state even if Momiq was already airborne.
            lastGroundedTime = float.NegativeInfinity;
            lastJumpPressedTime = float.NegativeInfinity;
            knockedUntil = float.NegativeInfinity;
            grabCooldownUntil = float.NegativeInfinity;
            justReleased = null;
            justReleasedUntil = float.NegativeInfinity;
            platform = null;
            standingOn = null;
            GroundCollider = null;
            GroundTag = null;
            GroundTravelSpeed = 0f;
            IsMoving = false;
            carried = false;
            Caught = false;
            SetState(MomiqState.Airborne);
            Teleported?.Invoke();
        }

        /// <summary>Held in a hand, with his feet here. Teleport puts him down again.</summary>
        public void Carry(Vector3 feetPosition)
        {
            if (!carried)
            {
                carried = true;
                hold = null;
                platform = null;
                controller.enabled = false;
                SetState(MomiqState.Airborne);
            }
            velocity = Vector3.zero;
            transform.position = feetPosition;
        }

        private void SetState(MomiqState next)
        {
            if (next == State) return;
            State = next;
            platform = null; // re-found after the next grounded move
            if (next != MomiqState.Airborne)
            {
                launchSpeed = 0f;
                ownJump = false;
            }
            StateChanged?.Invoke(State);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || tuning == null) return;
            Vector3 feet = transform.position;
            Vector3 hand = feet + Vector3.up * tuning.handHeight;
            Vector3 head = feet + Vector3.up * tuning.headHeight;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(hand + transform.forward * tuning.grabForwardDistance, tuning.grabRadius);
            Gizmos.DrawLine(hand, hand + transform.forward * tuning.grabForwardDistance);
            Gizmos.DrawWireSphere(head + Vector3.up * tuning.grabUpDistance, tuning.grabRadius);
            Gizmos.DrawLine(head, head + Vector3.up * tuning.grabUpDistance);

            if (hold != null && hold.IsValid)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(hold.A, hold.B);
                Gizmos.DrawSphere(hold.PointAt(holdT), 0.1f);
            }
        }
    }
}
