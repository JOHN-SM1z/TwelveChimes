using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    public enum MomPhase { InKitchen, Walking, AtTable, GlanceWarning, Looking, Returning, ReadingPhone, OnCall }

    /// <summary>
    /// Mom's loop: waits in the kitchen (out of sight) → walks to the table → busy at the table
    /// → walks back to the kitchen. On some walks she stops halfway and looks at the tree.
    /// The tell: her footsteps get louder as she comes closer, and they STOP just before she
    /// looks (like Grandma's needles). She only sees Momiq during the look itself. Where she looks is the Watcher's Eyes, a child of Head.
    /// She walks on the baked NavMesh (NavMeshAgent), so furniture can move later without code.
    /// From 9 PM (Busy) she carries dishes out more often, and once stops at the table to read a
    /// phone message and smile: the story beat, and a safe window because she looks down.
    /// The 10 PM call (StoryCall): she goes straight to the table, without a glance, and talks head down.
    /// </summary>
    [RequireComponent(typeof(Watcher))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class MomBehaviour : MonoBehaviour, IRoutine
    {
        [Tooltip("Drag Settings/MomTuning here.")]
        [SerializeField] private MomTuning tuning;
        [Tooltip("The head transform that turns. The Watcher's Eyes should be a child of it.")]
        [SerializeField] private Transform head;
        [Tooltip("Where she waits in the kitchen (out of sight, on the NavMesh).")]
        [SerializeField] private Transform kitchenSpot;
        [Tooltip("Where she stands at the table (on the NavMesh).")]
        [SerializeField] private Transform tableSpot;
        [Tooltip("Point on the table top she looks at while busy there.")]
        [SerializeField] private Transform tableLookTarget;
        [Tooltip("The tree trunk. She looks at it near Momiq's height.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays her footsteps. Leave its clip empty: steps use the clip below.")]
        [SerializeField] private AudioSource stepSource;
        [Tooltip("One footstep. Empty = a placeholder thud is generated.")]
        [SerializeField] private AudioClip stepClip;
        [Tooltip("The dish she carries to the table at 9 PM. Optional; leave it switched off in the scene.")]
        [SerializeField] private GameObject dish;
        [Tooltip("The phone in her hand during the phone message. Optional; leave it switched off in the scene.")]
        [SerializeField] private GameObject phone;
        [Tooltip("The phone's buzz. Empty = a placeholder buzz is generated.")]
        [SerializeField] private AudioClip phoneBuzzClip;

        private const int PlaceholderSampleRate = 44100;
        private const float PlaceholderStepLength = 0.12f;
        private const float ArriveSlack = 0.5f;      // units past the stopping distance that still count as "there"
        private const float WalkingSpeedFloor = 1f;  // below this (u/s) she is not really walking: no step sounds

        private NavMeshAgent agent;
        private Watcher watcher;
        private MomPhase phase;
        private float phaseStart, phaseDuration;
        private bool headingToTable;
        private float glanceAtRemaining = -1f; // stop for a glance when this much of the walk is left; -1 = no glance
        private float nextStepTime;
        private Quaternion fromBody, fromHead;
        private Vector3 lookPoint;
        private int busyTableVisits;
        private bool phoneRinging; // the story call: from the first ring until she hangs up

        public MomPhase Phase => phase;
        public float PhaseTimeLeft => Mathf.Max(0f, phaseStart + phaseDuration - Time.time);
        public float PhaseElapsed => Time.time - phaseStart;
        /// <summary>True from the busy stage (9 PM) on: shorter kitchen breaks, dishes, the phone message.</summary>
        public bool Busy => StageClock.Instance != null && StageClock.Instance.StageIndex >= tuning.busyFromStage;
        /// <summary>True while she is on the story call at the table, looking down.</summary>
        public bool OnCall => phase == MomPhase.OnCall;
        public bool CarryingDish => dish != null && dish.activeSelf;
        /// <summary>How loud her steps are right now (0–1), from her distance to the tree.</summary>
        public float FootstepVolume => Mathf.Lerp(tuning.footstepVolumeNear, tuning.footstepVolumeFar,
            Mathf.InverseLerp(tuning.nearDistance, tuning.farDistance, FlatDistance(transform.position, treeTarget.position)));

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            watcher = GetComponent<Watcher>();
            if (tuning == null || head == null || kitchenSpot == null || tableSpot == null || tableLookTarget == null || treeTarget == null)
            {
                Debug.LogError("MomBehaviour: fill in Tuning, Head, Kitchen Spot, Table Spot, Table Look Target and Tree Target.", this);
                enabled = false;
                return;
            }
            if (stepClip == null) stepClip = MakePlaceholderStep();
            if (phoneBuzzClip == null) phoneBuzzClip = MakePlaceholderBuzz();
            if (dish != null) dish.SetActive(false);
            if (phone != null) phone.SetActive(false);
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (!agent.isOnNavMesh)
            {
                Debug.LogError("MomBehaviour: Mom is not standing on a NavMesh. Rebuild the scene " +
                               "(Tools > Twelve Chimes > Build Stage 1 Grey Box) or bake the Room's NavMesh Surface.", this);
                enabled = false;
                return;
            }
            agent.speed = tuning.walkSpeed;
            SetPhase(MomPhase.InKitchen, tuning.startDelay);
            headingToTable = true;
        }

        private void Update()
        {
            if (phoneRinging) GoToPhone();
            float t = Mathf.Clamp01(PhaseElapsed / Mathf.Max(phaseDuration, 0.01f));

            switch (phase)
            {
                case MomPhase.InKitchen:
                    LookAhead();
                    if (t >= 1f) StartWalk(toTable: true);
                    break;

                case MomPhase.AtTable:
                    TurnBodyTowards(tableLookTarget.position, 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    head.rotation = LookRotationTo(tableLookTarget.position);
                    if (t >= 1f) StartWalk(toTable: false);
                    break;

                case MomPhase.ReadingPhone:
                    // Head down at the phone the whole time: she sees nothing (Attentive stays off).
                    TurnBodyTowards(tableLookTarget.position, 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    head.localRotation = Quaternion.Euler(tuning.phoneHeadDown, 0f, 0f);
                    if (t >= 1f)
                    {
                        if (phone != null) phone.SetActive(false);
                        StartWalk(toTable: false);
                    }
                    break;

                case MomPhase.OnCall:
                    // Head down like with the message, until StoryCall says HangUp.
                    TurnBodyTowards(tableLookTarget.position, 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    head.localRotation = Quaternion.Euler(tuning.phoneHeadDown, 0f, 0f);
                    break;

                case MomPhase.Walking:
                    LookAhead();
                    PlaySteps();
                    if (glanceAtRemaining > 0f && !agent.pathPending && agent.remainingDistance <= glanceAtRemaining)
                        EnterGlanceWarning();
                    else if (Arrived())
                        Arrive();
                    break;

                case MomPhase.GlanceWarning:
                    // Footsteps have stopped; she starts to turn. Not facing the tree yet.
                    float lift = tuning.warningTurn * Mathf.SmoothStep(0f, 1f, t);
                    transform.rotation = Quaternion.Slerp(fromBody, FlatLookRotation(lookPoint), lift);
                    head.rotation = Quaternion.Slerp(fromHead, LookRotationTo(lookPoint), lift);
                    if (t >= 1f) SetPhase(MomPhase.Looking, Random.Range(tuning.lookMin, tuning.lookMax));
                    break;

                case MomPhase.Looking:
                    float k = 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime);
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(lookPoint), k);
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(lookPoint), k);
                    if (t >= 1f) EnterReturning();
                    break;

                case MomPhase.Returning:
                    // Turn back to the way she was walking, so the look ends when this ends.
                    float back = Mathf.SmoothStep(0f, 1f, t);
                    transform.rotation = Quaternion.Slerp(fromBody, FlatLookRotation(agent.steeringTarget), back);
                    head.localRotation = Quaternion.Slerp(fromHead, WalkingHeadPose, back);
                    if (t >= 1f) ResumeWalk();
                    break;
            }
        }

        /// <summary>The phone rings: she goes to the table and answers. Check OnCall for "she picked up".</summary>
        public void AnswerPhone() => phoneRinging = true;

        /// <summary>The call is over (or was interrupted): back to her routine.</summary>
        public void HangUp()
        {
            phoneRinging = false;
            if (phase != MomPhase.OnCall) return;
            if (phone != null) phone.SetActive(false);
            StartWalk(toTable: false);
        }

        /// <summary>11 PM: she goes dancing. A look at the tree is finished first.</summary>
        public bool TryStop(bool atOnce)
        {
            if (!atOnce && (phase == MomPhase.GlanceWarning || phase == MomPhase.Looking || phase == MomPhase.Returning)) return false;
            if (dish != null) dish.SetActive(false);
            if (phone != null) phone.SetActive(false);
            enabled = false;
            return true;
        }

        // Whatever she was doing, she heads for the phone. A look at the tree that has already begun
        // is finished first: cutting it short would break the rule that her steps stop before a look.
        private void GoToPhone()
        {
            switch (phase)
            {
                case MomPhase.AtTable:
                case MomPhase.ReadingPhone:
                    PickUp();
                    break;
                case MomPhase.InKitchen:
                    StartWalk(toTable: true);
                    if (dish != null) dish.SetActive(false);
                    break;
                case MomPhase.Walking when !headingToTable:
                    StartWalk(toTable: true);
                    if (dish != null) dish.SetActive(false);
                    break;
            }
            glanceAtRemaining = -1f;
        }

        private void PickUp()
        {
            if (phone != null) phone.SetActive(true);
            SetPhase(MomPhase.OnCall, 0f);
        }

        private void StartWalk(bool toTable)
        {
            headingToTable = toTable;
            Vector3 destination = (toTable ? tableSpot : kitchenSpot).position;
            // Decide now whether this walk has a glance, and where along it.
            float length = FlatDistance(transform.position, destination);
            glanceAtRemaining = Random.value < tuning.glanceChance
                ? length * (1f - Random.Range(tuning.glanceFrom, Mathf.Max(tuning.glanceFrom, tuning.glanceTo)))
                : -1f;
            agent.updateRotation = true;
            agent.isStopped = false;
            agent.SetDestination(destination);
            if (dish != null) dish.SetActive(toTable && Busy);
            nextStepTime = Time.time;
            SetPhase(MomPhase.Walking, 0f);
        }

        private void Arrive()
        {
            agent.isStopped = true;
            agent.updateRotation = false;
            if (dish != null) dish.SetActive(false); // put down on the table
            if (!headingToTable)
            {
                float min = Busy ? tuning.busyKitchenMin : tuning.kitchenMin;
                float max = Busy ? tuning.busyKitchenMax : tuning.kitchenMax;
                SetPhase(MomPhase.InKitchen, Random.Range(min, Mathf.Max(min, max)));
                return;
            }
            if (phoneRinging) { PickUp(); return; }
            if (Busy && ++busyTableVisits == tuning.phoneOnVisit)
            {
                if (phone != null) phone.SetActive(true);
                if (stepSource != null) stepSource.PlayOneShot(phoneBuzzClip, tuning.phoneBuzzVolume);
                SetPhase(MomPhase.ReadingPhone, tuning.phoneTime);
                return;
            }
            SetPhase(MomPhase.AtTable, Random.Range(tuning.tableMin, Mathf.Max(tuning.tableMin, tuning.tableMax)));
        }

        private void EnterGlanceWarning()
        {
            glanceAtRemaining = -1f;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;  // stop on the spot, so the steps really stop
            agent.updateRotation = false;
            fromBody = transform.rotation;
            fromHead = head.rotation;
            // Pick where she will look now, so the warning turn already points that way.
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            SetPhase(MomPhase.GlanceWarning, tuning.glanceWarning);
        }

        private void EnterReturning()
        {
            fromBody = transform.rotation;
            fromHead = head.localRotation;
            SetPhase(MomPhase.Returning, tuning.returnTime);
        }

        private void ResumeWalk()
        {
            agent.updateRotation = true;
            agent.isStopped = false;
            nextStepTime = Time.time;
            SetPhase(MomPhase.Walking, 0f);
        }

        private bool Arrived() =>
            !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + ArriveSlack;

        private void SetPhase(MomPhase next, float duration)
        {
            phase = next;
            // She only notices Momiq while actually looking at the tree. Walking she watches her
            // step and the plates; that is what makes the footsteps-stop warning safe to react to.
            watcher.Attentive = next == MomPhase.Looking;
            watcher.AboutToLook = next == MomPhase.GlanceWarning;
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        private void PlaySteps()
        {
            if (stepSource == null || Time.time < nextStepTime || agent.velocity.magnitude < WalkingSpeedFloor) return;
            stepSource.pitch = Random.Range(0.92f, 1.06f);
            stepSource.PlayOneShot(stepClip, FootstepVolume);
            nextStepTime = Time.time + 1f / Mathf.Max(0.1f, tuning.stepsPerSecond);
        }

        private Quaternion WalkingHeadPose => Quaternion.Euler(tuning.walkHeadDown, 0f, 0f);

        private void LookAhead() => head.localRotation = WalkingHeadPose;

        private void TurnBodyTowards(Vector3 point, float amount) =>
            transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(point), amount);

        private Quaternion FlatLookRotation(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.sqrMagnitude < 1e-6f ? transform.rotation : Quaternion.LookRotation(d, Vector3.up);
        }

        private Quaternion LookRotationTo(Vector3 point)
        {
            Vector3 d = point - head.position;
            return d.sqrMagnitude < 1e-6f ? head.rotation : Quaternion.LookRotation(d, Vector3.up);
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // Two short buzzes of a phone on vibrate. Replace with a recording later (Phone Buzz Clip).
        private static AudioClip MakePlaceholderBuzz()
        {
            const float length = 0.7f, buzz = 0.22f, gap = 0.12f;
            int samples = Mathf.CeilToInt(PlaceholderSampleRate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)PlaceholderSampleRate;
                bool on = time < buzz || (time > buzz + gap && time < 2f * buzz + gap);
                data[i] = on ? Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 160f * time)) * 0.25f : 0f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderPhoneBuzz", samples, 1, PlaceholderSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A short low "thud" so the prototype needs no sound files. Replace with a real recorded
        // footstep later (drag it into Step Clip).
        private static AudioClip MakePlaceholderStep()
        {
            int samples = Mathf.CeilToInt(PlaceholderSampleRate * PlaceholderStepLength);
            var data = new float[samples];
            var rng = new System.Random(1979);
            float noise = 0f;
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)PlaceholderSampleRate;
                float envelope = Mathf.Exp(-time * 40f);
                float tone = Mathf.Sin(2f * Mathf.PI * 75f * time) * 0.7f + Mathf.Sin(2f * Mathf.PI * 150f * time) * 0.2f;
                noise = Mathf.Lerp(noise, (float)rng.NextDouble() * 2f - 1f, 0.08f); // soft, low-passed scuff
                data[i] = (tone + noise * 0.5f) * envelope;
            }
            AudioClip clip = AudioClip.Create("PlaceholderFootstep", samples, 1, PlaceholderSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
