using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    public enum DancerPhase { Routine, Walking, Dancing, Shouting, Looking, Returning, Watching }

    /// <summary>
    /// Mom, Laylo or the guest at 11 PM. DanceRing takes them out of their routine, brings them to the
    /// dance floor and tells them when to look. Dancing they see nothing. The tell: a shout ("Hey!", each
    /// in their own voice) with one arm up, while the ring stands still; then they look at the tree.
    /// The claps before a stomp lift everyone's arms, so the stomp can be seen coming too.
    /// </summary>
    [DefaultExecutionOrder(10)] // after the person's own routine has started, and after DanceRing moved the ring
    [RequireComponent(typeof(Watcher))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class Dancer : MonoBehaviour
    {
        [Tooltip("Drag Settings/DanceTuning here.")]
        [SerializeField] private DanceTuning tuning;
        [Tooltip("The song (the Dance object).")]
        [SerializeField] private DanceMusic music;
        [Tooltip("The head transform that turns. The Watcher's Eyes should be a child of it.")]
        [SerializeField] private Transform head;
        [Tooltip("The arms' shoulder points. Switched off until the dance; an arm hangs straight down at zero rotation.")]
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [Tooltip("The tree trunk. They look at it near Momiq's height.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays the shout. 2D: it must be clear wherever Momiq is.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("The shout. Empty = a generated placeholder at the pitch below.")]
        [SerializeField] private AudioClip shoutClip;
        [Tooltip("The placeholder shout's pitch (Hz). Different for everyone, so the ear knows who will look.")]
        [SerializeField] private float shoutPitch = 330f;
        [Tooltip("The placeholder shouts twice, short ('hey-hey!'). For Laylo.")]
        [SerializeField] private bool shoutTwice;

        private const float CallGap = 0.06f;      // between the two shouts of a call (s)
        private const float ArriveDistance = 4f; // this close to the spot counts as there (u)

        private NavMeshAgent agent;
        private Watcher watcher;
        private StartleReaction startle;
        private IRoutine routine;
        private bool ready;
        private float phaseStart, phaseDuration;
        private Vector3 walkTarget, ringSpot, ringCentre, lookPoint;
        private float walkSpeed;
        private Quaternion fromBody, fromHead;
        private float lookSeconds, callingUntil = float.NegativeInfinity;

        public DancerPhase Phase { get; private set; } = DancerPhase.Routine;
        public string DisplayName => watcher != null ? watcher.DisplayName : name;
        public float PhaseTimeLeft => Mathf.Max(0f, phaseStart + phaseDuration - Time.time);
        /// <summary>From the shout until they are back in the dance.</summary>
        public bool TurnedAway => Phase == DancerPhase.Shouting || Phase == DancerPhase.Looking || Phase == DancerPhase.Returning;
        /// <summary>A crash at the tree has them staring: nobody dances then.</summary>
        public bool Startled => startle != null && startle.Active;
        public bool Arrived => Phase == DancerPhase.Walking && FlatDistance(transform.position, walkTarget) <= ArriveDistance;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            watcher = GetComponent<Watcher>();
            startle = GetComponent<StartleReaction>();
            routine = GetComponent<IRoutine>();
            if (tuning == null || music == null || head == null || leftArm == null || rightArm == null || treeTarget == null
                || voiceSource == null || routine == null)
            {
                Debug.LogError("Dancer: fill in every field except Momiq and Shout Clip. It also needs a routine on the same object " +
                               "(MomBehaviour, GuestBehaviour or KidBehaviour).", this);
                enabled = false;
                return;
            }
            if (shoutClip == null) shoutClip = MakePlaceholderShout(shoutPitch, shoutTwice);
            ShowArms(false);
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            ready = true;
        }

        /// <summary>Ends the everyday routine. Ask every frame until it says yes.</summary>
        public bool TakeOver(bool atOnce)
        {
            if (Phase != DancerPhase.Routine) return true;
            if (!ready || !routine.TryStop(atOnce)) return false;
            watcher.enabled = true; // Laylo's was off while she was in the kitchen
            watcher.Attentive = watcher.AboutToLook = false; // the routine may have been stopped in the middle of either
            ShowArms(true);
            return true;
        }

        /// <summary><paramref name="speed"/> 0 = the usual walking speed.</summary>
        public void WalkTo(Vector3 spot, float speed = 0f)
        {
            walkTarget = spot;
            walkSpeed = speed > 0f ? speed : tuning.walkSpeed;
            // Taken out of the ring in the middle of a hop: the NavMesh is on the floor.
            if (!agent.enabled) transform.position = new Vector3(transform.position.x, ringSpot.y, transform.position.z);
            agent.enabled = true;
            agent.autoBraking = true;
            agent.updateRotation = true;
            agent.isStopped = false;
            agent.SetDestination(spot);
            SetPhase(DancerPhase.Walking, 0f);
        }

        /// <summary>From now on MoveWithRing moves them, not the NavMesh. <paramref name="atOnce"/> = stand there right away.</summary>
        public void JoinRing(Vector3 spot, Vector3 centre, bool atOnce)
        {
            agent.enabled = false;
            MoveWithRing(spot, centre);
            if (atOnce) transform.SetPositionAndRotation(spot, FlatLookRotation(spot, centre));
            SetPhase(DancerPhase.Dancing, 0f);
        }

        /// <summary>From midnight on: stands here and looks at a point (the TV, Dad, the star). <paramref name="atOnce"/> = is there right away.</summary>
        public void Watch(Vector3 spot, Vector3 point, bool atOnce)
        {
            JoinRing(spot, point, atOnce);
            lookPoint = point;
            SetPhase(DancerPhase.Watching, 0f);
        }

        public void MoveWithRing(Vector3 spot, Vector3 centre)
        {
            ringSpot = spot;
            ringCentre = centre;
        }

        /// <summary>Shout, then look at the tree for <paramref name="seconds"/>, then dance on.</summary>
        public void Look(float seconds)
        {
            lookSeconds = seconds;
            fromBody = transform.rotation;
            fromHead = head.rotation;
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            voiceSource.PlayOneShot(shoutClip, tuning.shoutVolume);
            SetPhase(DancerPhase.Shouting, tuning.shoutWarning);
        }

        /// <summary>Calls out twice ("Mosh! Get down!"), the drum gets quieter, and one arm stays up for <paramref name="seconds"/>.</summary>
        public void CallOut(float seconds, AudioClip recording)
        {
            callingUntil = Time.time + seconds;
            music.Hush(seconds);
            if (recording != null) voiceSource.PlayOneShot(recording, tuning.shoutVolume);
            else StartCoroutine(ShoutAgainAndAgain());
        }

        private System.Collections.IEnumerator ShoutAgainAndAgain()
        {
            voiceSource.PlayOneShot(shoutClip, tuning.shoutVolume);
            yield return new WaitForSeconds(shoutClip.length + CallGap);
            voiceSource.PlayOneShot(shoutClip, tuning.shoutVolume);
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - phaseStart) / Mathf.Max(phaseDuration, 0.01f));
            float turn = 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime);
            switch (Phase)
            {
                case DancerPhase.Routine:
                    return;

                case DancerPhase.Walking:
                    if (!Startled) agent.speed = walkSpeed; // a startle sets it to 0 and back to the routine's speed
                    head.localRotation = Quaternion.identity;
                    break;

                case DancerPhase.Dancing:
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(transform.position, ringCentre), turn);
                    head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.identity, turn);
                    break;

                case DancerPhase.Watching:
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(transform.position, lookPoint), turn);
                    head.rotation = Quaternion.Slerp(head.rotation, HeadRotationTo(lookPoint), turn);
                    break;

                case DancerPhase.Shouting:
                    // A small turn that points where the look will go. Not seeing yet.
                    float lift = tuning.warningTurn * Mathf.SmoothStep(0f, 1f, t);
                    transform.rotation = Quaternion.Slerp(fromBody, FlatLookRotation(transform.position, lookPoint), lift);
                    head.rotation = Quaternion.Slerp(fromHead, HeadRotationTo(lookPoint), lift);
                    if (t >= 1f) SetPhase(DancerPhase.Looking, lookSeconds);
                    break;

                case DancerPhase.Looking:
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(transform.position, lookPoint), turn);
                    head.rotation = Quaternion.Slerp(head.rotation, HeadRotationTo(lookPoint), turn);
                    if (t >= 1f)
                    {
                        fromBody = transform.rotation;
                        fromHead = head.localRotation;
                        SetPhase(DancerPhase.Returning, tuning.lookReturnTime);
                    }
                    break;

                case DancerPhase.Returning:
                    float back = Mathf.SmoothStep(0f, 1f, t);
                    transform.rotation = Quaternion.Slerp(fromBody, FlatLookRotation(transform.position, ringCentre), back);
                    head.localRotation = Quaternion.Slerp(fromHead, Quaternion.identity, back);
                    if (t >= 1f) SetPhase(DancerPhase.Dancing, 0f);
                    break;
            }
            if (Phase != DancerPhase.Walking) StepToTheBeat();
            PoseArms();
        }

        // Small hops on the beat and one big jump that lands on the stomp. Whoever is looking stands still:
        // from the tree, that is how you spot them.
        private void StepToTheBeat()
        {
            float hop = 0f;
            if (!TurnedAway && !Startled && Phase != DancerPhase.Watching)
                hop = Mathf.Sin(Mathf.PI * Mathf.Repeat(music.Beat, 1f)) * (music.LandsOnStomp ? tuning.jumpHeight : tuning.hopHeight);
            Vector3 flat = transform.position;
            flat.y = ringSpot.y;
            flat = Vector3.MoveTowards(flat, ringSpot, tuning.walkSpeed * Time.deltaTime);
            transform.position = flat + Vector3.up * hop;
        }

        private void PoseArms()
        {
            bool dancing = Phase == DancerPhase.Dancing && !Startled;
            float snap = 1f - Mathf.Exp(-tuning.armSharpness * Time.deltaTime);
            float both = dancing ? Mathf.Lerp(tuning.armDancing, tuning.armUp, music.ClapProgress) : tuning.armLow;
            bool shouts = TurnedAway && Phase != DancerPhase.Returning || Time.time < callingUntil;
            float waving = shouts ? tuning.armUp : both; // "Hey!": one arm up
            leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, Quaternion.Euler(0f, 0f, -both), snap);
            rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, Quaternion.Euler(0f, 0f, waving), snap);
        }

        private void ShowArms(bool on)
        {
            leftArm.gameObject.SetActive(on);
            rightArm.gameObject.SetActive(on);
        }

        private void SetPhase(DancerPhase next, float duration)
        {
            Phase = next;
            watcher.Attentive = next == DancerPhase.Looking;
            watcher.AboutToLook = next == DancerPhase.Shouting;
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        private Quaternion FlatLookRotation(Vector3 from, Vector3 point)
        {
            Vector3 d = point - from;
            d.y = 0f;
            return d.sqrMagnitude < 1e-6f ? transform.rotation : Quaternion.LookRotation(d, Vector3.up);
        }

        private Quaternion HeadRotationTo(Vector3 point)
        {
            Vector3 d = point - head.position;
            return d.sqrMagnitude < 1e-6f ? head.rotation : Quaternion.LookRotation(d, Vector3.up);
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // "Hey!": a bright voice-like tone that jumps up and falls again. Replace with recordings later.
        private static AudioClip MakePlaceholderShout(float pitch, bool twice)
        {
            const int sampleRate = 44100;
            float one = twice ? 0.16f : 0.32f, gap = twice ? 0.06f : 0f;
            float length = twice ? 2f * one + gap : one;
            var data = new float[Mathf.CeilToInt(sampleRate * length)];
            float turns = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                bool second = twice && t >= one + gap;
                float x = (second ? t - one - gap : t) / one; // 0-1 through this "hey"
                if (x > 1f) continue;                         // the gap between the two
                float glide = 0.85f + 0.35f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, x * 1.4f)) + (second ? 0.12f : 0f);
                turns += pitch * glide / sampleRate;
                float a = 2f * Mathf.PI * turns;
                float voice = 0.55f * Mathf.Sin(a) + 0.35f * Mathf.Sin(2f * a) + 0.25f * Mathf.Sin(3f * a) + 0.12f * Mathf.Sin(4f * a);
                data[i] = voice * Mathf.Min(1f, x * 12f) * Mathf.Min(1f, (1f - x) * 3f) * 0.7f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderShout", data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
