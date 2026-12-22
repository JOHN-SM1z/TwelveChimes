using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum CatState { Asleep, Waking, Wandering, Curious, Stalking, Wiggle, Pounce, Recover, ChaseCandy, PlayCandy, Climbing }

    /// <summary>A place Mosh wanders to, and the places he can go from there.</summary>
    [System.Serializable]
    public class CatSpot
    {
        [Tooltip("Where his feet go. Above the floor (gift, armrest) = he hops up to it.")]
        public Transform point;
        [Tooltip("Spots he can go to from here (their numbers in the Spots list). Keep the straight line or hop between them clear of furniture.")]
        public int[] next;
    }

    /// <summary>
    /// Mosh the cat. Sleeps on the armchair until his stage, wakes, then: Wandering (floor, the
    /// big gift, the armrest) → Curious (heard Momiq move nearby, or saw him) → Stalking
    /// (crouched, creeping, tail flicking) → Wiggle → Pounce. A pounce that reaches Momiq swats
    /// him off what he is on: a fall to the branch below, not a catch. Then Mosh sits and licks
    /// a paw (Recover) and wanders again.
    /// Unlike the humans he sees a FROZEN Momiq within Sight Range, so freezing doesn't save
    /// you from him: getting out of reach does (he reaches only up to Reach Height).
    /// A loud crash (a candy ornament knocked down) sends him running to it to play
    /// (ChaseCandy → PlayCandy), ignoring Momiq for a while.
    /// At 11:30 PM CatChase borrows him to climb the tree (Climbing) and gives him back with JumpDown.
    /// Spot 0 must be where he sleeps.
    /// </summary>
    public class CatBehaviour : MonoBehaviour
    {
        [Tooltip("Mosh's numbers.")]
        [SerializeField] private CatTuning tuning;
        [Tooltip("The body (an unscaled pivot pointing nose-wards along +Z, mesh and tail inside). Its pose in the scene is the sleeping pose.")]
        [SerializeField] private Transform body;
        [Tooltip("The head (with ears). Its pose in the scene is the sleeping pose.")]
        [SerializeField] private Transform head;
        [Tooltip("The tail's pivot, at the base of the tail (a child of Body). Its local up arrow is the tail's direction.")]
        [SerializeField] private Transform tail;
        [Tooltip("Where he goes in the room. Spot 0 is where he sleeps.")]
        [SerializeField] private CatSpot[] spots;
        [Tooltip("The tree trunk: he faces it when he sits, and never walks into it.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays his sounds. Optional.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("The 'mrrp' (waking, hearing Momiq). Empty = a generated placeholder.")]
        [SerializeField] private AudioClip wakeClip;
        [Tooltip("The pounce sound. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip pounceClip;

        // Body shape at the game's scale (Mosh is ~27 u long). Poses: how high the body pivot
        // sits, its nose-up pitch, where the head is, where the tail points.
        private struct Pose
        {
            public float bodyY, pitch, headUp, headForward, tailPitch;
            public Pose(float bodyY, float pitch, float headUp, float headForward, float tailPitch)
            { this.bodyY = bodyY; this.pitch = pitch; this.headUp = headUp; this.headForward = headForward; this.tailPitch = tailPitch; }
        }
        // Tail pitch: 0 = straight up out of his back, -90 = straight back, below -90 = drooping.
        private static readonly Pose Sit = new Pose(10f, -50f, 22f, 6f, -100f);   // tail lies on the floor
        private static readonly Pose Stand = new Pose(8f, 0f, 13f, 15f, -40f);    // tail up
        private static readonly Pose Crouch = new Pose(5f, 4f, 7f, 15f, -95f);    // tail low and straight back
        private const float PoseSharpness = 10f;
        private const float HopThreshold = 1f;       // spots more than this apart in height are hopped to
        private const float HopDropArc = 0.25f;      // a big drop (the armrest) arcs higher, so he clears the edge he leaves
        private const float OnFloorHeight = 1f;
        private const float PawHeight = 6f;          // his paws reach this far above his feet in a pounce
        private const float MinTrunkDistance = 8f;   // he never walks closer to the trunk's centre than this
        private const float MomiqCenterHeight = 0.9f;
        private const float EarHeight = 12f;
        // On the trunk: nose up, belly to the bark.
        private const float ClimbHug = 6.5f;         // from the middle of the trunk to the middle of his body
        private const float ClimbHeadForward = 15f, ClimbHeadOut = 1.5f, HeadRadius = 5f, ClimbTailPitch = -75f;

        public CatState State { get; private set; } = CatState.Asleep;
        public float StateTime => Time.time - stateStart;
        public bool SeesMomiq { get; private set; }
        public bool HearsMomiq { get; private set; }
        /// <summary>How many pounces reached Momiq (for tests and the debug overlay).</summary>
        public int Swats { get; private set; }
        public Vector3 Feet => feet;
        public CatTuning Tuning => tuning;
        public Vector3 HeadPosition => head.position;

        private Vector3 sleepBodyPos, sleepHeadPos, bodyScale;
        private Quaternion sleepBodyRot, sleepHeadRot, tailSleepRot;
        private float wakeT, stateStart, pauseUntil, lastNoticedLow, ignoreHighUntil;
        private Vector3 feet, facing = Vector3.forward;
        private int spot;                       // index of the spot he is at, -1 = between spots
        private bool moving, moveHop;
        private Vector3 moveFrom, moveTo;
        private float moveT, moveDuration;
        private int moveTarget;
        private Vector3 pounceFrom, pounceTo, landFrom, landTo;
        private float fallDuration;
        private bool falling;
        private Pose pose;
        private bool candyCalling;
        private Vector3 candyPoint;
        private float candyUntil = float.NegativeInfinity; // plays at least until then

        private void Awake()
        {
            if (tuning == null || body == null || head == null || tail == null || treeTarget == null
                || spots == null || spots.Length == 0 || spots[0].point == null)
            {
                Debug.LogError("CatBehaviour: fill in Tuning, Body, Head, Tail, Tree Target and at least one Spot (Spot 0 = where he sleeps).", this);
                enabled = false;
                return;
            }
            sleepBodyPos = body.position; sleepBodyRot = body.rotation; bodyScale = body.localScale;
            sleepHeadPos = head.position; sleepHeadRot = head.rotation;
            tailSleepRot = tail.localRotation;
            feet = spots[0].point.position;
            spot = 0;
            facing = FlatTo(treeTarget.position);
            pose = Sit;
            if (wakeClip == null) wakeClip = MakePlaceholderMrrp();
            if (pounceClip == null) pounceClip = MakePlaceholderPounce();
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        private void OnEnable()
        {
            GameEvents.OnGoalReached += HandleGoal;
            GameEvents.OnLoudNoise += HandleNoise;
        }

        private void OnDisable()
        {
            GameEvents.OnGoalReached -= HandleGoal;
            GameEvents.OnLoudNoise -= HandleNoise;
        }

        // A crash by the tree: he runs to it (after finishing a pounce already in the air).
        private void HandleNoise(Vector3 where, Vector3 from)
        {
            if (State == CatState.Asleep || State == CatState.Waking || State == CatState.Climbing) return;
            candyPoint = new Vector3(where.x, 0f, where.z);
            candyCalling = true;
        }

        private void HandleGoal()
        {
            if (tuning.wakeOnGoal) WakeUp();
        }

        private void Update()
        {
            // Checked every frame rather than on the stage event, so a game loaded at a later
            // stage also finds him awake.
            var clock = StageClock.Instance;
            if (State == CatState.Asleep && clock != null && clock.StageIndex >= tuning.wakeAtStage)
                WakeUp(instantly: Time.timeSinceLevelLoad < 1f);

            if (State == CatState.Asleep)
            {
                float breath = 1f + tuning.breathAmount * Mathf.Sin(Time.time * tuning.breathsPerSecond * Mathf.PI * 2f);
                // Wider and taller, not longer: the body points along its z axis.
                body.localScale = new Vector3(bodyScale.x * breath, bodyScale.y * breath, bodyScale.z);
                return;
            }
            if (State == CatState.Waking)
            {
                wakeT = Mathf.MoveTowards(wakeT, 1f, Time.deltaTime / tuning.wakeDuration);
                ComputePose(Sit, 0f, out Vector3 bodyPos, out Quaternion bodyRot, out Vector3 headPos);
                float t = Mathf.SmoothStep(0f, 1f, wakeT);
                body.SetPositionAndRotation(Vector3.Lerp(sleepBodyPos, bodyPos, t), Quaternion.Slerp(sleepBodyRot, bodyRot, t));
                head.SetPositionAndRotation(Vector3.Lerp(sleepHeadPos, headPos, t), Quaternion.Slerp(sleepHeadRot, Quaternion.LookRotation(facing), t));
                tail.localRotation = Quaternion.Slerp(tailSleepRot, Quaternion.Euler(Sit.tailPitch, 0f, 0f), t);
                if (wakeT >= 1f) StartWandering();
                return;
            }

            if (State == CatState.Climbing) return; // CatChase moves him

            Sense();
            if (candyCalling && State != CatState.Pounce)
            {
                candyCalling = false;
                if (moving && !moveHop) { moving = false; spot = -1; }
                SetState(CatState.ChaseCandy);
            }
            Pose want = Stand;
            float flick = 0f, wiggle = 0f;
            Vector3? lookAt = null;

            switch (State)
            {
                case CatState.Wandering:
                    if (moving) StepMove();
                    else if (Time.time >= pauseUntil) MoveToNextSpot();
                    want = moving ? Stand : Sit;
                    // A hop is finished before anything else; otherwise a sound or a sight interrupts him.
                    if (!(moving && moveHop) && (HearsMomiq || SeesMomiq) && (MomiqLow || Time.time >= ignoreHighUntil)) EnterCurious();
                    break;

                case CatState.Curious:
                    lookAt = MomiqCenter;
                    want = Sit;
                    if (moving) { StepMove(); want = Stand; }
                    else if (SeesMomiq && MomiqLow && StateTime >= tuning.curiousMin) SetState(CatState.Stalking);
                    else if (StateTime >= tuning.curiousMin && HearsMomiq && MomiqLow)
                    {
                        // Heard but not seen: get up and go toward the sound.
                        want = Stand;
                        ApproachMomiq(tuning.walkSpeed * 0.5f);
                    }
                    // Up out of reach (only watched) or gone quiet: he loses interest.
                    else if (Time.time - Mathf.Max(lastNoticedLow, stateStart) > tuning.curiousTime) GiveUp();
                    break;

                case CatState.Stalking:
                    lookAt = MomiqCenter;
                    want = Crouch;
                    flick = tuning.tailFlickAngle * Mathf.Sin(StateTime * tuning.tailFlickRate * Mathf.PI * 2f);
                    if (moving) { StepMove(); break; }
                    bool inRange = FlatDistance(feet, momiq.transform.position) <= tuning.pounceRange;
                    // Creeps on until he both sees Momiq and is close enough. Heard behind the trunk,
                    // he creeps toward the sound, which also takes him round the trunk into view.
                    if (!(inRange && SeesMomiq) && (SeesMomiq || HearsMomiq)) ApproachMomiq(tuning.stalkSpeed);
                    else Face(momiq.transform.position);
                    if (CanReach && StateTime >= tuning.stalkMinTime) SetState(CatState.Wiggle);
                    else if (Time.time - lastNoticedLow > tuning.giveUpTime) GiveUp();
                    break;

                case CatState.Wiggle:
                    lookAt = MomiqCenter;
                    want = Crouch;
                    Face(momiq.transform.position);
                    flick = tuning.tailFlickAngle * Mathf.Sin(StateTime * tuning.tailFlickRate * Mathf.PI * 2f);
                    wiggle = tuning.wiggleAngle * Mathf.Sin(StateTime * tuning.wiggleRate * Mathf.PI * 2f);
                    if (StateTime >= tuning.wiggleTime) StartPounce();
                    break;

                case CatState.Pounce:
                    want = Stand;
                    StepPounce();
                    break;

                case CatState.Recover:
                    want = Sit;
                    if (StateTime >= tuning.recoverTime) StartWandering();
                    break;

                case CatState.ChaseCandy:
                    lookAt = candyPoint;
                    if (moving) { StepMove(); break; }
                    if (!OnFloor)
                    {
                        int down = FloorNeighbour();
                        StartMove(down);
                        break;
                    }
                    MoveOnFloorToward(candyPoint, tuning.candyRunSpeed);
                    // (Or after a while, if the candy rolled in close to the trunk where he can't get right up to it.)
                    if (FlatDistance(feet, candyPoint) <= tuning.candyStopDistance + 0.5f || StateTime >= tuning.candyPlayTime)
                        SetState(CatState.PlayCandy);
                    break;

                case CatState.PlayCandy:
                    lookAt = candyPoint;
                    want = Crouch;
                    Face(candyPoint);
                    // Bats at it: quick sideways twitches of the front end.
                    wiggle = tuning.wiggleAngle * 0.6f * Mathf.Sin(StateTime * tuning.candyBatRate * Mathf.PI * 2f);
                    flick = tuning.tailFlickAngle * 0.5f * Mathf.Sin(StateTime * tuning.tailFlickRate * Mathf.PI);
                    if (StateTime >= tuning.candyPlayTime && Time.time >= candyUntil) StartWandering();
                    break;
            }

            ApplyPose(want, flick, wiggle, lookAt);
        }

        // ---------------- Senses ----------------

        private Vector3 MomiqCenter => momiq.transform.position + Vector3.up * MomiqCenterHeight;

        private bool MomiqLow => momiq != null && MomiqCenter.y <= tuning.reachHeight;

        private bool CanReach => SeesMomiq && MomiqLow
                                 && FlatDistance(feet, momiq.transform.position) <= tuning.pounceRange;

        private void Sense()
        {
            if (momiq == null) { SeesMomiq = HearsMomiq = false; return; }
            Vector3 eye = head.position, target = MomiqCenter;
            float distance = Vector3.Distance(eye, target);
            // Heard from a fixed ear height, so sitting up or crouching doesn't move the edge of his hearing.
            HearsMomiq = momiq.IsMoving && Vector3.Distance(feet + Vector3.up * EarHeight, target) <= tuning.hearingRange;
            SeesMomiq = distance <= tuning.sightRange
                        && !Physics.Linecast(eye, target, tuning.sightBlockers, QueryTriggerInteraction.Ignore);
            bool low = target.y <= tuning.reachHeight;
            if ((HearsMomiq || SeesMomiq) && low) lastNoticedLow = Time.time;
        }

        // ---------------- States ----------------

        public void WakeUp() => WakeUp(false);

        private void WakeUp(bool instantly)
        {
            if (State != CatState.Asleep) return;
            body.localScale = bodyScale;
            SetState(CatState.Waking);
            wakeT = instantly ? 1f : 0f;
            if (!instantly && voice != null) voice.PlayOneShot(wakeClip, tuning.wakeSoundVolume);
            GameEvents.RaiseCatWoke(this);
        }

        private void StartWandering()
        {
            pose = State == CatState.Waking ? Sit : pose;
            SetState(CatState.Wandering);
            pauseUntil = Time.time + Random.Range(tuning.pauseMin, Mathf.Max(tuning.pauseMin, tuning.pauseMax));
            if (spot < 0 && !moving) StartMove(NearestSpot(floorOnly: OnFloor));
        }

        private void EnterCurious()
        {
            if (moving && !moveHop) { moving = false; spot = -1; } // stop where he is
            if (voice != null) voice.PlayOneShot(wakeClip, tuning.wakeSoundVolume * 0.5f);
            SetState(CatState.Curious);
        }

        // Back to wandering. A Momiq up out of reach doesn't draw him straight back in.
        private void GiveUp()
        {
            ignoreHighUntil = Time.time + tuning.boredTime;
            StartWandering();
        }

        private void StartPounce()
        {
            pounceFrom = feet;
            pounceTo = MomiqCenter - Vector3.up * PawHeight;
            falling = false;
            spot = -1;
            PlayPounceSound();
            SetState(CatState.Pounce);
        }

        private void StepPounce()
        {
            if (!falling)
            {
                float t = Mathf.Clamp01(StateTime / tuning.pounceTime);
                feet = Vector3.Lerp(pounceFrom, pounceTo, t) + Vector3.up * (tuning.pounceArc * 4f * t * (1f - t));
                Face(pounceTo);
                if (t < 1f) return;

                Vector3 paw = feet + Vector3.up * PawHeight;
                if (momiq != null && Vector3.Distance(paw, MomiqCenter) <= tuning.swatRadius + MomiqCenterHeight)
                    Swat(SwatDirection(), tuning.swatSpeed, tuning.swatHop, tuning.swatNoSteerTime);
                StartFall();
                return;
            }
            float f = Mathf.Clamp01(StateTime / fallDuration);
            Vector3 across = Vector3.Lerp(landFrom, landTo, f);
            feet = new Vector3(across.x, landFrom.y * (1f - f * f), across.z); // falls faster and faster
            if (f >= 1f)
            {
                feet = landTo;
                SetState(CatState.Recover);
            }
        }

        // Back to the floor, clear of the trunk and gifts.
        private void StartFall()
        {
            landFrom = feet;
            Vector3 flat = new Vector3(feet.x - treeTarget.position.x, 0f, feet.z - treeTarget.position.z);
            if (flat.sqrMagnitude < 1e-4f) flat = -facing;
            if (flat.magnitude < tuning.landFromTrunk) flat = flat.normalized * tuning.landFromTrunk;
            landTo = new Vector3(treeTarget.position.x + flat.x, 0f, treeTarget.position.z + flat.z);
            fallDuration = Mathf.Sqrt(2f * Mathf.Max(0.1f, feet.y) / tuning.fallGravity);
            falling = true;
            stateStart = Time.time;
        }

        /// <summary>Knocks Momiq off what he is on (see MomiqController.Swat) and counts it.</summary>
        public void Swat(Vector3 push, float speed, float hop, float noSteerTime)
        {
            Swats++;
            momiq.Swat(push, speed, hop, noSteerTime);
        }

        public void PlayPounceSound()
        {
            if (voice != null) voice.PlayOneShot(pounceClip, tuning.pounceSoundVolume);
        }

        // Branches stick straight out of the trunk, so the paw knocks Momiq ACROSS the branch
        // (a push along it would only slide him along and he'd stay on).
        private Vector3 SwatDirection()
        {
            Vector3 radial = momiq.transform.position - treeTarget.position;
            radial.y = 0f;
            if (radial.sqrMagnitude < 1e-4f) return pounceTo - pounceFrom;
            Vector3 across = Vector3.Cross(Vector3.up, radial).normalized;
            return Vector3.Dot(pounceTo - pounceFrom, across) >= 0f ? across : -across;
        }

        // ---------------- On the trunk (CatChase) ----------------

        /// <summary>CatChase takes over: from now on only DrawOnTrunk moves him. False while he sleeps or is just waking.</summary>
        public bool StartClimb()
        {
            if (!enabled || State == CatState.Asleep || State == CatState.Waking) return false;
            moving = false;
            candyCalling = false;
            candyUntil = float.NegativeInfinity;
            spot = -1;
            SeesMomiq = HearsMomiq = false;
            SetState(CatState.Climbing);
            return true;
        }

        /// <summary>
        /// One frame on the trunk. <paramref name="noseHeight"/>: the middle of the trunk at the height of the top of his head;
        /// <paramref name="outward"/>: the side he is on; <paramref name="sway"/> and <paramref name="flick"/> turn his body and tail (degrees).
        /// </summary>
        public void DrawOnTrunk(Vector3 noseHeight, Vector3 outward, float sway, float flick, Vector3 lookAt)
        {
            Quaternion rotation = Quaternion.AngleAxis(sway, outward) * Quaternion.LookRotation(Vector3.up, outward);
            Vector3 middle = noseHeight + outward * ClimbHug + Vector3.down * (ClimbHeadForward + HeadRadius);
            body.SetPositionAndRotation(middle, rotation);
            Vector3 headPos = middle + rotation * new Vector3(0f, ClimbHeadOut, ClimbHeadForward);
            head.SetPositionAndRotation(headPos, Quaternion.LookRotation(lookAt - headPos, outward));
            tail.localRotation = Quaternion.Euler(0f, flick, 0f) * Quaternion.Euler(ClimbTailPitch, 0f, 0f);
        }

        /// <summary>Off to a candy that crashed down, from the tree or the floor, and busy with it for this long.</summary>
        public void PlayWith(Vector3 crashedAt, float seconds)
        {
            if (State == CatState.Climbing) JumpDown(FlatTo(crashedAt));
            HandleNoise(crashedAt, crashedAt);
            candyUntil = Time.time + seconds;
        }

        /// <summary>The climb is over: he lets go on this side of the trunk, lands on the floor and wanders again.</summary>
        public void JumpDown(Vector3 outward)
        {
            if (State != CatState.Climbing) return;
            feet = body.position;
            facing = -outward;
            pose = new Pose(0f, -90f, ClimbHeadForward, -ClimbHeadOut, ClimbTailPitch); // just as he hung there
            SetState(CatState.Pounce);
            StartFall();
        }

        private void SetState(CatState next)
        {
            State = next;
            stateStart = Time.time;
        }

        // ---------------- Moving ----------------

        private bool OnFloor => feet.y < OnFloorHeight;

        private void MoveToNextSpot()
        {
            if (spot < 0) { StartMove(NearestSpot(floorOnly: OnFloor)); return; }
            int[] next = spots[spot].next;
            if (next == null || next.Length == 0) { pauseUntil = Time.time + tuning.pauseMax; return; }
            int pick = next[Random.Range(0, next.Length)];
            if (pick >= 0 && pick < spots.Length && spots[pick].point != null) StartMove(pick);
        }

        private void StartMove(int to)
        {
            moveFrom = feet;
            moveTo = spots[to].point.position;
            moveHop = Mathf.Abs(moveTo.y - moveFrom.y) > HopThreshold;
            moveDuration = moveHop ? tuning.hopTime : Mathf.Max(0.05f, FlatDistance(moveFrom, moveTo) / tuning.walkSpeed);
            moveT = 0f;
            moveTarget = to;
            moving = true;
            spot = -1;
            Face(moveTo);
        }

        private void StepMove()
        {
            moveT = Mathf.MoveTowards(moveT, 1f, Time.deltaTime / moveDuration);
            feet = Vector3.Lerp(moveFrom, moveTo, moveT);
            if (moveHop) feet += Vector3.up * ((tuning.hopHeight + HopDropArc * Mathf.Abs(moveTo.y - moveFrom.y)) * 4f * moveT * (1f - moveT));
            if (moveT < 1f) return;
            moving = false;
            spot = moveTarget;
            feet = moveTo;
            pauseUntil = Time.time + Random.Range(tuning.pauseMin, Mathf.Max(tuning.pauseMin, tuning.pauseMax));
            if (State == CatState.Wandering && feet.y < OnFloorHeight) facing = FlatTo(treeTarget.position);
        }

        // Creep along the floor toward the point under Momiq. On a perch he first hops down.
        private void ApproachMomiq(float speed)
        {
            if (!OnFloor)
            {
                int down = FloorNeighbour();
                if (down >= 0) StartMove(down);
                return;
            }
            MoveOnFloorToward(new Vector3(momiq.transform.position.x, 0f, momiq.transform.position.z), speed);
        }

        // One frame of walking along the floor toward a point, never into the trunk.
        private void MoveOnFloorToward(Vector3 goal, float speed)
        {
            goal.y = 0f;
            Vector3 next = Vector3.MoveTowards(feet, goal, speed * Time.deltaTime);
            Vector3 fromTrunk = new Vector3(next.x - treeTarget.position.x, 0f, next.z - treeTarget.position.z);
            if (fromTrunk.magnitude < MinTrunkDistance && fromTrunk.sqrMagnitude > 1e-4f)
                next = new Vector3(treeTarget.position.x, 0f, treeTarget.position.z) + fromTrunk.normalized * MinTrunkDistance;
            Face(goal);
            feet = next;
            spot = -1;
        }

        // The next spot on his way down to the floor: a floor spot next to this one, or else the
        // spot this one leads to first (the armrest leads to its front edge, then the floor).
        private int FloorNeighbour()
        {
            if (spot >= 0 && spots[spot].next != null)
            {
                foreach (int n in spots[spot].next)
                    if (n >= 0 && n < spots.Length && spots[n].point != null && spots[n].point.position.y < OnFloorHeight) return n;
                foreach (int n in spots[spot].next)
                    if (n >= 0 && n < spots.Length && spots[n].point != null && spots[n].point.position.y < feet.y - HopThreshold) return n;
            }
            return NearestSpot(floorOnly: true);
        }

        private int NearestSpot(bool floorOnly)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i].point == null) continue;
                Vector3 p = spots[i].point.position;
                if (floorOnly && p.y >= OnFloorHeight) continue;
                float d = Vector3.Distance(feet, p);
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        private void Face(Vector3 point)
        {
            Vector3 d = FlatTo(point);
            if (d.sqrMagnitude > 1e-4f) facing = d;
        }

        private Vector3 FlatTo(Vector3 point)
        {
            Vector3 d = point - feet;
            d.y = 0f;
            return d.sqrMagnitude < 1e-6f ? facing : d.normalized;
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------------- Pose ----------------

        private void ComputePose(Pose p, float wiggle, out Vector3 bodyPos, out Quaternion bodyRot, out Vector3 headPos)
        {
            Quaternion yaw = Quaternion.LookRotation(facing, Vector3.up);
            bodyPos = feet + Vector3.up * p.bodyY;
            bodyRot = yaw * Quaternion.Euler(0f, wiggle, 0f) * Quaternion.Euler(p.pitch, 0f, 0f);
            headPos = feet + Vector3.up * p.headUp + facing * p.headForward;
        }

        private void ApplyPose(Pose want, float flick, float wiggle, Vector3? lookAt)
        {
            float k = 1f - Mathf.Exp(-PoseSharpness * Time.deltaTime);
            pose.bodyY = Mathf.Lerp(pose.bodyY, want.bodyY, k);
            pose.pitch = Mathf.Lerp(pose.pitch, want.pitch, k);
            pose.headUp = Mathf.Lerp(pose.headUp, want.headUp, k);
            pose.headForward = Mathf.Lerp(pose.headForward, want.headForward, k);
            pose.tailPitch = Mathf.Lerp(pose.tailPitch, want.tailPitch, k);

            ComputePose(pose, wiggle, out Vector3 bodyPos, out Quaternion bodyRot, out Vector3 headPos);
            body.SetPositionAndRotation(bodyPos, bodyRot);
            Vector3 look = lookAt.HasValue ? lookAt.Value - headPos : facing;
            Quaternion headWant = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look, Vector3.up) : head.rotation;
            head.SetPositionAndRotation(headPos, Quaternion.Slerp(head.rotation, headWant,
                1f - Mathf.Exp(-tuning.headTurnSharpness * Time.deltaTime)));
            tail.localRotation = Quaternion.Euler(0f, flick, 0f) * Quaternion.Euler(pose.tailPitch, 0f, 0f);
        }

        // ---------------- Placeholder sounds ----------------
        // Generated so the prototype needs no sound files. Drag real recordings into the clip fields later.

        private const int SampleRate = 44100;
        private const float MrrpLength = 0.35f, PounceLength = 0.25f;

        // A short rising "mrrp".
        private static AudioClip MakePlaceholderMrrp()
        {
            int samples = Mathf.CeilToInt(SampleRate * MrrpLength);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                float freq = Mathf.Lerp(320f, 620f, u * u);                    // pitch rises like a question
                phase += 2f * Mathf.PI * freq / SampleRate;
                float trill = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 28f * u * MrrpLength); // the rolled "rr"
                float envelope = Mathf.Sin(Mathf.PI * u);
                data[i] = (Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f)) * trill * envelope * 0.4f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderMrrp", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A quick soft "fft" of paws leaving the floor.
        private static AudioClip MakePlaceholderPounce()
        {
            int samples = Mathf.CeilToInt(SampleRate * PounceLength);
            var data = new float[samples];
            var rng = new System.Random(1968);
            float noise = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)samples;
                noise = Mathf.Lerp(noise, (float)rng.NextDouble() * 2f - 1f, Mathf.Lerp(0.5f, 0.05f, u));
                data[i] = noise * Mathf.Exp(-u * 6f) * 0.6f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderPounce", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
