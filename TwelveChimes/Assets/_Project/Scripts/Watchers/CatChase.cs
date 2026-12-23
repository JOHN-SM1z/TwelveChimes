using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum ChasePhase { Off, Waiting, Rushing, Climbing, Clinging, Wiggling, Leaping, Slipping, Away, Lost, Scolded }

    /// <summary>
    /// 11:30 PM: Mosh climbs the tree after Momiq. From one checkpoint to the next he comes up the
    /// trunk slowly but without stopping, so waiting is no longer safe. Only the dancers' stomps hold
    /// him: he clings on while the tree shakes, which is just when Momiq can climb unseen.
    /// Close enough, he wiggles and leaps: a hit knocks Momiq down one branch, and Mosh slips back.
    /// A crashing candy sends him down for a while. At the last checkpoint Mom shouts him down, and
    /// everyone looks at the tree: one more time to freeze.
    /// A second one, with its own numbers, is his last chase during the twelve chimes. It has no end checkpoint:
    /// he keeps coming until the star is touched, and he clings on at every chime instead of every stomp.
    /// Goes on Mosh next to CatBehaviour, which lends him out and draws him on the trunk.
    /// </summary>
    [RequireComponent(typeof(CatBehaviour))]
    public class CatChase : MonoBehaviour
    {
        [Tooltip("Drag Settings/CatChaseTuning here.")]
        [SerializeField] private CatChaseTuning tuning;
        [SerializeField] private MomiqController momiq;
        [Tooltip("The trunk he climbs.")]
        [SerializeField] private Transform trunk;
        [Tooltip("The tree's branches, lowest first. A swat knocks Momiq onto the next one down.")]
        [SerializeField] private Transform[] branches;
        [Tooltip("Reaching this checkpoint starts the chase.")]
        [SerializeField] private Checkpoint startsAt;
        [Tooltip("Reaching this checkpoint ends it: Mom shouts him down. Empty = only the star ends it (then Mom and Scolding are not needed).")]
        [SerializeField] private Checkpoint endsAt;
        [Tooltip("He waits while this ornament still has something to tell, unless Momiq climbs on. Empty = he doesn't wait.")]
        [SerializeField] private TalkingOrnament storyFirst;
        [Tooltip("The candy inside the chase. Caught, the chase starts again, so it hangs there again. Optional.")]
        [SerializeField] private CandyOrnament candy;
        [Tooltip("Shouts at him when the last checkpoint is reached.")]
        [SerializeField] private Dancer mom;
        [Tooltip("What Mom shouts (one line): Settings/Dialogue/MoshGetDown.")]
        [SerializeField] private StoryDialogue scolding;
        [SerializeField] private SubtitleUI subtitles;
        [Tooltip("Plays the claws.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("One scratch. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip scratchClip;
        [Tooltip("The growl with the wiggle. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip growlClip;
        [Tooltip("Claws sliding down the bark. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip slideClip;

        private const float LowestPlace = 40f;       // his nose when his tail still touches the floor
        private const float NextBranchHeight = 1.5f; // standing this far above the checkpoint = on a higher branch
        private const float BranchWidth = 1f;        // this far beside a branch's middle line is still on it
        private const float LeapOver = 1f;           // the top of his head ends just above Momiq's feet
        private const float UnderFeet = 0.3f;        // a branch top this far below Momiq's feet is not the one he stands on
        private const float HangingFeet = 0.5f;      // hanging, his own branch is above him, and the next one down almost touches his feet
        private const float MomiqCenterHeight = 0.9f;

        public ChasePhase Phase { get; private set; } = ChasePhase.Off;
        public float PhaseTime => Time.time - phaseStart;
        /// <summary>From the top of Mosh's head up to Momiq's feet (units).</summary>
        public float Gap => momiq.transform.position.y - top;
        public float Reach => tuning.reach;
        public float StartBelow => tuning.startBelow;
        /// <summary>He waits until this ornament has told everything.</summary>
        public TalkingOrnament StoryFirst => storyFirst;
        public bool OnTrunk { get; private set; }
        /// <summary>The last checkpoint is reached and it is quiet: Mosh is off the tree, nobody stares at it any more, no story is left.</summary>
        public bool Finished
        {
            get
            {
                Checkpoint current = CheckpointManager.Instance != null ? CheckpointManager.Instance.Current : null;
                return current != null && endsAt != null && current.Order >= endsAt.Order && Phase == ChasePhase.Off && !mom.Startled
                    && (storyFirst == null || !storyFirst.HasMoreToTell);
            }
        }
        /// <summary>Seconds until he has had enough of the candy.</summary>
        public float AwayTimeLeft => Phase == ChasePhase.Away ? Mathf.Max(0f, tuning.candyTime - PhaseTime) : 0f;
        /// <summary>The closest he came in this chase, not counting leaps (for the playtest log).</summary>
        public float ClosestGap { get; private set; }

        private CatBehaviour cat;
        private float phaseStart, readyAt, nextScratch, stride, lean;
        private float top;                       // height of the top of his head
        private float moveFrom, moveTo;          // of a rush, a leap or a slip
        private Vector3 side = Vector3.forward;  // from the trunk toward him
        private bool starTouched, shouted, slidesOff;

        // The whole tree shakes from a stomp, or a chime strikes: he can only cling on.
        private static bool HoldsOn => TreeShake.HidesMovement || Finale.ChimeRings;

        private float StartHeight => startsAt.SpawnPoint.position.y;

        // Out on the room detour he is as high as a branch, but the whole room away from Mosh's paws.
        private bool MomiqOnTree
        {
            get
            {
                Vector3 away = momiq.transform.position - trunk.position;
                away.y = 0f;
                return away.magnitude <= tuning.treeRadius;
            }
        }

        private void Awake()
        {
            cat = GetComponent<CatBehaviour>();
            bool scolds = endsAt != null;
            if (tuning == null || momiq == null || trunk == null || startsAt == null || branches == null || branches.Length < 2
                || scolds && (mom == null || subtitles == null || scolding == null || scolding.lines == null || scolding.lines.Length == 0))
            {
                Debug.LogError("CatChase: fill in Tuning, Momiq, Trunk, Branches and Starts At. With Ends At also Mom, Scolding (with one line) and Subtitles.", this);
                enabled = false;
                return;
            }
            if (scratchClip == null) scratchClip = MakePlaceholderClaws(0.11f, 1, 1968);
            if (slideClip == null) slideClip = MakePlaceholderClaws(0.7f, 9, 1979);
            if (growlClip == null) growlClip = MakePlaceholderGrowl();
        }

        private void OnEnable()
        {
            GameEvents.OnRespawned += HandleRespawned;
            GameEvents.OnGoalReached += HandleGoal;
            GameEvents.OnLoudNoise += HandleNoise;
        }

        private void OnDisable()
        {
            GameEvents.OnRespawned -= HandleRespawned;
            GameEvents.OnGoalReached -= HandleGoal;
            GameEvents.OnLoudNoise -= HandleNoise;
        }

        private void HandleGoal() => starTouched = true;

        // Something crashed down: he lets go of the tree and is off to play with it.
        private void HandleNoise(Vector3 where, Vector3 from)
        {
            if (Phase == ChasePhase.Off || Phase == ChasePhase.Scolded) return;
            if (OnTrunk) LeaveTrunk();
            cat.PlayWith(where, tuning.candyTime);
            SetPhase(ChasePhase.Away);
        }

        // Caught, or fell off: the whole chase starts again from the checkpoint, candy included. The screen is black now.
        private void HandleRespawned()
        {
            if (Phase == ChasePhase.Off || Phase == ChasePhase.Scolded) return;
            if (candy != null) candy.HangAgain();
            side = FreeSide();
            lean = 0f;
            Wait(); // on the trunk he waits there; sent off by the candy, he comes running again
        }

        private void Update()
        {
            var manager = CheckpointManager.Instance;
            if (manager == null || manager.Current == null) return;
            int order = manager.Current.Order;
            bool over = starTouched || endsAt != null && order >= endsAt.Order;
            if (over && OnTrunk && endsAt == null)
            {
                LeaveTrunk();
                cat.JumpDown(side);
            }
            if (over && !OnTrunk) SetPhase(ChasePhase.Off); // still busy with the candy: nobody to shout at
            else if (over && Phase != ChasePhase.Scolded)
            {
                shouted = false;
                SetPhase(ChasePhase.Scolded);
            }
            if (over && !OnTrunk || order < startsAt.Order) return;
            // His last chase belongs to the chimes. (Its checkpoint can be reached before them by jumping ahead with F2.)
            if (endsAt == null && (Finale.Instance == null || !Finale.Instance.Running)) return;
            if (Phase == ChasePhase.Off) Wait();
            if (!manager.Respawning) Step(); // no swats while the screen fades
            if (OnTrunk) Draw();
        }

        private void Step()
        {
            if (!MomiqOnTree && Phase is ChasePhase.Climbing or ChasePhase.Clinging or ChasePhase.Wiggling)
            {
                LetGo();
                return;
            }
            switch (Phase)
            {
                case ChasePhase.Waiting:
                    // Kosmonavt's story is worth more than a head start. But climbing on without listening starts the chase.
                    bool climbedOn = storyFirst != null && ClimbedOn();
                    if (!climbedOn && storyFirst != null && storyFirst.HasMoreToTell) readyAt = Time.time + tuning.startDelay;
                    if (Time.time < readyAt && !climbedOn) break;
                    if (OnTrunk) SetPhase(ChasePhase.Climbing);
                    else RunUp(top);
                    break;

                case ChasePhase.Away:
                    // Back to where he was, but never closer than at the start of the chase.
                    if (PhaseTime < tuning.candyTime) break;
                    if (!MomiqOnTree) SetPhase(ChasePhase.Lost);
                    else RunUp(Mathf.Min(top, momiq.transform.position.y - tuning.startBelow));
                    break;

                case ChasePhase.Lost:
                    // Back as soon as Momiq is on the tree and high enough for a cat to fit below him.
                    if (!MomiqOnTree) break;
                    if (cat.State == CatState.Pounce || momiq.State == MomiqState.Airborne) break; // he is still falling, or Momiq is
                    if (momiq.transform.position.y >= LowestPlace + tuning.belowAfterFall) RunUp(momiq.transform.position.y - tuning.startBelow);
                    break;

                case ChasePhase.Scolded:
                    lean = Mathf.MoveTowards(lean, 0f, Time.deltaTime / tuning.slipTime);
                    if (!shouted && PhaseTime >= tuning.shoutDelay) Scold();
                    if (PhaseTime < tuning.shoutDelay + tuning.jumpAfterShout) break;
                    LeaveTrunk();
                    cat.JumpDown(side);
                    SetPhase(ChasePhase.Off);
                    break;

                case ChasePhase.Rushing:
                    float r = Mathf.Clamp01(PhaseTime / tuning.rushTime);
                    top = Mathf.Lerp(moveFrom, moveTo, 1f - (1f - r) * (1f - r)); // fast, then slower
                    Claws(tuning.rushScratchEvery, r);
                    if (r >= 1f) SetPhase(ChasePhase.Climbing);
                    break;

                case ChasePhase.Climbing:
                    if (HoldsOn) { SetPhase(ChasePhase.Clinging); break; }
                    if (Gap < 0f) { FollowDown(); break; }
                    top += tuning.climbSpeed * Time.deltaTime;
                    side = Vector3.RotateTowards(side, FreeSide(), tuning.turnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
                    Claws(tuning.scratchEvery, Mathf.InverseLerp(tuning.startBelow, tuning.reach, Gap));
                    ClosestGap = Mathf.Min(ClosestGap, Mathf.Max(0f, Gap));
                    if (Gap <= tuning.reach)
                    {
                        Play(growlClip, tuning.growlVolume);
                        SetPhase(ChasePhase.Wiggling);
                    }
                    break;

                case ChasePhase.Clinging:
                    if (!HoldsOn) SetPhase(ChasePhase.Climbing);
                    break;

                case ChasePhase.Wiggling:
                    if (HoldsOn) SetPhase(ChasePhase.Clinging); // saved by the stomp or the chime: he has to wiggle again
                    else if (Gap < 0f) SetPhase(ChasePhase.Climbing); // Momiq fell past him
                    else if (PhaseTime >= cat.Tuning.wiggleTime)
                    {
                        cat.PlayPounceSound();
                        // Too far up by now? He leaps as high as he can, and misses where everyone can see it.
                        Move(ChasePhase.Leaping, top, Mathf.Min(momiq.transform.position.y, top + tuning.reach + tuning.reachMargin) + LeapOver);
                    }
                    break;

                case ChasePhase.Leaping:
                    float l = Mathf.Clamp01(PhaseTime / tuning.leapTime);
                    top = Mathf.Lerp(moveFrom, moveTo, l);
                    lean = tuning.leapLean * l;
                    if (l < 1f) break;
                    float away = momiq.transform.position.y - moveFrom;
                    bool jumpedOver = tuning.jumpEscapes && momiq.State == MomiqState.Airborne;
                    bool hit = away >= 0f && away <= tuning.reach + tuning.reachMargin && !jumpedOver;
                    if (hit) SwatDown();
                    SlipTo(moveFrom - (hit ? tuning.slipAfterSwat : tuning.slipAfterMiss));
                    break;

                case ChasePhase.Slipping:
                    float s = Mathf.Clamp01(PhaseTime / tuning.slipTime);
                    top = Mathf.Lerp(moveFrom, moveTo, Mathf.SmoothStep(0f, 1f, s));
                    lean = Mathf.MoveTowards(lean, 0f, Time.deltaTime / tuning.slipTime);
                    if (s < 1f) break;
                    if (slidesOff) LetGo();
                    else SetPhase(ChasePhase.Climbing);
                    break;
            }
        }

        private void Wait()
        {
            top = StartHeight - tuning.startBelow;
            readyAt = Time.time + tuning.startDelay;
            SetPhase(ChasePhase.Waiting);
        }

        private void RunUp(float toHeight)
        {
            if (!cat.StartClimb()) return; // asleep: ask again next frame
            OnTrunk = true;
            side = FreeSide();
            lean = 0f;
            Move(ChasePhase.Rushing, LowestPlace, Mathf.Max(LowestPlace, toHeight));
            ClosestGap = tuning.startBelow;
            GameEvents.RaiseCatChase(this);
        }

        private void LeaveTrunk()
        {
            OnTrunk = false;
            GameEvents.RaiseCatChaseEnded(this);
        }

        // "Mosh, get down!": everyone turns to see what he is up to, and Momiq is right above him.
        private void Scold()
        {
            shouted = true;
            mom.CallOut(tuning.shoutWarning + tuning.shoutLook, scolding.lines[0].recording);
            GameEvents.RaiseEveryoneLooks(cat.HeadPosition, tuning.shoutWarning, tuning.shoutLook);
            StartCoroutine(ShowScolding());
        }

        private System.Collections.IEnumerator ShowScolding()
        {
            StoryDialogue.Line line = scolding.lines[0];
            subtitles.Show(this, line.speaker, line.color, line.text);
            yield return new WaitForSeconds(scolding.LineTime(line));
            subtitles.Hide(this);
        }

        // Momiq fell past him. Wait until he has landed, then slide down below him.
        private void FollowDown()
        {
            if (momiq.State == MomiqState.Airborne) return;
            float below = momiq.transform.position.y - tuning.belowAfterFall;
            if (below < top) SlipTo(below);
        }

        // Lower than he fits, he slides off the tree. Clinging there, he would guard the only way up and swat Momiq for ever.
        private void SlipTo(float height)
        {
            slidesOff = height < LowestPlace;
            Play(slideClip, tuning.slideVolume);
            Move(ChasePhase.Slipping, top, Mathf.Max(LowestPlace, height));
        }

        private void LetGo()
        {
            LeaveTrunk();
            cat.JumpDown(side);
            SetPhase(ChasePhase.Lost);
        }

        private void Move(ChasePhase phase, float from, float to)
        {
            top = moveFrom = from;
            moveTo = to;
            SetPhase(phase);
        }

        private void SetPhase(ChasePhase next)
        {
            Phase = next;
            phaseStart = Time.time;
        }

        // ---------------- The swat ----------------

        // Thrown in an arc that ends on the next branch down. A fixed push would send him past it: the
        // branches lie almost under each other, so a little too much means a fall of five or six.
        private void SwatDown()
        {
            Vector3 from = momiq.transform.position;
            int below = BranchUnder(momiq.State == MomiqState.Hanging ? from.y + HangingFeet : from.y - UnderFeet);
            Vector3 to = BranchTop(below) + BranchSide(below) * (TrunkRadius + tuning.landingFromTrunk);
            float time = momiq.FlightTime(tuning.swatHop, from.y - to.y);
            Vector3 across = to - from;
            across.y = 0f;
            cat.Swat(across, across.magnitude / time, tuning.swatHop, time);
        }

        // ---------------- The tree ----------------

        private float TrunkRadius => trunk.lossyScale.x * 0.5f;

        private Vector3 BranchTop(int i) => new Vector3(trunk.position.x, branches[i].position.y + branches[i].lossyScale.x * 0.5f, trunk.position.z);

        private Vector3 BranchSide(int i)
        {
            Vector3 d = branches[i].position - trunk.position;
            d.y = 0f;
            return d.normalized;
        }

        // The highest branch whose top is at or below this height.
        private int BranchUnder(float height)
        {
            for (int i = branches.Length - 1; i > 0; i--)
                if (BranchTop(i).y <= height) return i;
            return 0;
        }

        // Standing on a higher branch than the one the chase starts from. A memory's side branch is as high, but it is only a detour.
        private bool ClimbedOn()
        {
            Vector3 at = momiq.transform.position - trunk.position;
            if (momiq.State != MomiqState.Grounded || momiq.transform.position.y <= StartHeight + NextBranchHeight) return false;
            at.y = 0f;
            return Vector3.Cross(BranchSide(BranchUnder(momiq.transform.position.y + UnderFeet)), at).magnitude < BranchWidth;
        }

        // The branches wind round the trunk like a staircase. Right after the step Momiq is on, there is
        // nothing below for a whole turn: room for a cat, and he comes up beside Momiq, not hidden under him.
        private Vector3 FreeSide()
        {
            int here = Mathf.Max(1, BranchUnder(momiq.transform.position.y + UnderFeet));
            float turn = Vector3.SignedAngle(BranchSide(here - 1), BranchSide(here), Vector3.up);
            return Quaternion.AngleAxis(Mathf.Sign(turn) * tuning.sideAngle, Vector3.up) * BranchSide(here);
        }

        // ---------------- Looks and sounds ----------------

        private void Draw()
        {
            Vector3 toMomiq = momiq.transform.position - trunk.position;
            toMomiq.y = 0f;
            Vector3 outward = toMomiq.sqrMagnitude > 0.01f ? Vector3.Slerp(side, toMomiq.normalized, lean).normalized : side;

            CatTuning look = cat.Tuning;
            bool wiggling = Phase == ChasePhase.Wiggling;
            float flick = wiggling ? look.tailFlickAngle * Mathf.Sin(PhaseTime * look.tailFlickRate * Mathf.PI * 2f) : 0f;
            float sway = wiggling ? look.wiggleAngle * Mathf.Sin(PhaseTime * look.wiggleRate * Mathf.PI * 2f) : tuning.climbSway * Mathf.Sin(stride * Mathf.PI);
            cat.DrawOnTrunk(new Vector3(trunk.position.x, top, trunk.position.z), outward, sway, flick,
                momiq.transform.position + Vector3.up * MomiqCenterHeight);
        }

        // One scratch per reach of the claws: left, right, left...
        private void Claws(float every, float closeness)
        {
            stride += Time.deltaTime / every;
            if (Time.time < nextScratch) return;
            nextScratch = Time.time + every;
            Play(scratchClip, Mathf.Lerp(tuning.scratchVolumeFar, tuning.scratchVolumeNear, closeness));
        }

        private void Play(AudioClip clip, float volume)
        {
            if (voice != null) voice.PlayOneShot(clip, volume);
        }

        // ---------------- Placeholder sounds ----------------
        // Generated so the prototype needs no sound files. Drag real recordings into the clip fields later.

        private const int SampleRate = 44100;

        // Dry, high rasps: nothing like the drum, the claps or the shouts it has to be heard through.
        private static AudioClip MakePlaceholderClaws(float length, int rasps, int seed)
        {
            var data = new float[Mathf.CeilToInt(SampleRate * length)];
            var rng = new System.Random(seed);
            float last = 0f, band = 0f, loudest = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length;
                float inRasp = Mathf.Repeat(u * rasps, 1f);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                band += (noise - last - band) * 0.4f; // no lows (the drum's) and no hiss: small speakers can't play it
                last = noise;
                float ridges = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 95f * i / SampleRate); // bark under the claws
                data[i] = band * ridges * Mathf.Min(1f, inRasp * 10f) * Mathf.Exp(-2f * inRasp) * (1f - 0.6f * u);
                loudest = Mathf.Max(loudest, Mathf.Abs(data[i]));
            }
            for (int i = 0; i < data.Length; i++) data[i] *= 0.95f / loudest;
            return MakeClip("PlaceholderClaws", data);
        }

        private static AudioClip MakePlaceholderGrowl()
        {
            const float length = 0.55f, pitch = 130f;
            var data = new float[Mathf.CeilToInt(SampleRate * length)];
            float turns = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float u = i / (float)data.Length;
                turns += pitch * (1f + 0.25f * u) / SampleRate;
                float a = 2f * Mathf.PI * turns, tone = 0f;
                for (int h = 1; h <= 6; h++) tone += Mathf.Sin(a * h) / h;
                float rattle = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 24f * i / SampleRate);
                data[i] = tone * rattle * Mathf.Min(1f, u * 8f) * Mathf.Min(1f, (1f - u) * 5f) * 0.4f;
            }
            return MakeClip("PlaceholderGrowl", data);
        }

        private static AudioClip MakeClip(string clipName, float[] data)
        {
            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
