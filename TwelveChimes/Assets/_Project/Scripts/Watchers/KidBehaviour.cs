using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    public enum KidPhase { Waiting, Running, Giggle, Glancing, ToButton, Pressing, Leaving, Gone }

    /// <summary>
    /// The running kid (Laylo). She runs a loop round the tree and the table, fast, on the room's
    /// NavMesh. When she is close to the tree and her next glance is due, she giggles, skids to a
    /// stop and glances at the tree for a moment, then runs on. The tell: her running feet get
    /// louder as she comes closer, then the giggle comes just before the glance.
    /// From 10 PM she also breaks off every 12-20 s to press the garland's button: her feet stop,
    /// then the click, then the lights change.
    /// After the phone call (StoryCall) she runs to the kitchen and stays there, until Mom fetches her for the dance.
    /// She only notices Momiq during the glance, but from close range and fast (her own Watcher Tuning).
    /// </summary>
    [RequireComponent(typeof(Watcher))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class KidBehaviour : MonoBehaviour, IRoutine
    {
        [Tooltip("Drag Settings/KidTuning here.")]
        [SerializeField] private KidTuning tuning;
        [Tooltip("The head transform that turns. The Watcher's Eyes should be a child of it.")]
        [SerializeField] private Transform head;
        [Tooltip("Her running loop, in order (on the NavMesh). After the last point she starts again at the first.")]
        [SerializeField] private Transform[] loop;
        [Tooltip("The tree trunk. She glances at it near Momiq's height.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("The garland's button box. Empty = she never presses it.")]
        [SerializeField] private GarlandButton garlandButton;
        [Tooltip("Where she goes after the phone call (out of sight, on the NavMesh).")]
        [SerializeField] private Transform kitchenSpot;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays her footsteps and giggle.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("One running footstep. Empty = a placeholder tap is generated.")]
        [SerializeField] private AudioClip stepClip;
        [Tooltip("The giggle. Empty = a placeholder giggle is generated.")]
        [SerializeField] private AudioClip giggleClip;

        private const int SampleRate = 44100;
        private const float ButtonReach = 6f; // close enough to the button's stand spot (u)
        private const float RunningSpeedFloor = 20f; // below this (u/s) she is skidding to a stop: no steps

        private NavMeshAgent agent;
        private Watcher watcher;
        private KidPhase phase;
        private float phaseStart, phaseDuration;
        private int target;
        private float nextGlanceTime, nextStepTime;
        private Vector3 lookPoint;
        private float nextPressTime = float.PositiveInfinity; // infinity = the button doesn't work yet
        private bool pressed;
        private bool started, sentAway, sentAwayAtOnce;

        public KidPhase Phase => phase;
        public float PhaseTimeLeft => Mathf.Max(0f, phaseStart + phaseDuration - Time.time);
        public float PhaseElapsed => Time.time - phaseStart;
        public float DistanceToTree => FlatDistance(transform.position, treeTarget.position);
        /// <summary>Seconds until the next click; infinity before 10 PM.</summary>
        public float TimeToPress => nextPressTime - Time.time;
        /// <summary>How loud her steps are right now (0–1), from her distance to the tree.</summary>
        public float FootstepVolume => Mathf.Lerp(tuning.footstepVolumeNear, tuning.footstepVolumeFar,
            Mathf.InverseLerp(tuning.nearDistance, tuning.farDistance, DistanceToTree));

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            watcher = GetComponent<Watcher>();
            if (tuning == null || head == null || treeTarget == null || kitchenSpot == null || voiceSource == null || loop == null || loop.Length < 2)
            {
                Debug.LogError("KidBehaviour: fill in Tuning, Head, Tree Target, Kitchen Spot, Voice Source and at least 2 Loop points.", this);
                enabled = false;
                return;
            }
            if (stepClip == null) stepClip = MakePlaceholderStep();
            if (giggleClip == null) giggleClip = MakePlaceholderGiggle();
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (!agent.isOnNavMesh)
            {
                Debug.LogError("KidBehaviour: the kid is not standing on a NavMesh. Rebuild the scene " +
                               "(Tools > Twelve Chimes > Build Stage 1 Grey Box).", this);
                enabled = false;
                return;
            }
            started = true;
            agent.speed = tuning.runSpeed;
            if (sentAway) { Leave(); return; } // a loaded save: the call was before
            agent.autoBraking = false; // she runs through her loop points, not stopping at each
            target = NearestLoopPoint();
            nextGlanceTime = Time.time + tuning.startDelay + Random.Range(tuning.glanceGapMin, Mathf.Max(tuning.glanceGapMin, tuning.glanceGapMax));
            SetPhase(KidPhase.Waiting, tuning.startDelay);
        }

        private void Update()
        {
            PlanPress();
            float t = Mathf.Clamp01(PhaseElapsed / Mathf.Max(phaseDuration, 0.01f));
            switch (phase)
            {
                case KidPhase.Waiting:
                    if (t >= 1f) Run();
                    break;

                case KidPhase.Running:
                    head.localRotation = Quaternion.identity;
                    PlaySteps();
                    if (!agent.pathPending && agent.remainingDistance <= tuning.waypointReach)
                    {
                        target = (target + 1) % loop.Length;
                        agent.SetDestination(loop[target].position);
                    }
                    if (TimeToPress <= TravelTimeToButton()) GoToButton();
                    else if (Time.time >= nextGlanceTime && DistanceToTree <= tuning.glanceRange) EnterGiggle();
                    break;

                case KidPhase.ToButton:
                    head.localRotation = Quaternion.identity;
                    PlaySteps();
                    // Her real distance and speed, not the agent's remaining distance: that can still be
                    // the old path's in the first frames, and she must not click while skidding past.
                    if (FlatDistance(transform.position, garlandButton.StandSpot) <= ButtonReach
                        && agent.velocity.magnitude < RunningSpeedFloor)
                    {
                        agent.isStopped = true;
                        agent.updateRotation = false;
                        pressed = false;
                        SetPhase(KidPhase.Pressing, tuning.pressWarning + tuning.pressRest);
                    }
                    break;

                case KidPhase.Pressing:
                    float turn = 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime);
                    Vector3 button = garlandButton.transform.position;
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(button), turn);
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(button), turn);
                    if (!pressed && PhaseElapsed >= tuning.pressWarning)
                    {
                        pressed = true;
                        garlandButton.Press();
                        nextPressTime = Time.time + RandomPressGap();
                        nextGlanceTime = Mathf.Max(nextGlanceTime, Time.time + tuning.pressNoGlance);
                    }
                    if (t >= 1f)
                    {
                        target = NearestLoopPoint(); // run on from here, not back to where she broke off
                        Run();
                    }
                    break;

                case KidPhase.Leaving:
                    head.localRotation = Quaternion.identity;
                    PlaySteps();
                    if (FlatDistance(transform.position, kitchenSpot.position) <= tuning.waypointReach) StayInKitchen();
                    break;

                case KidPhase.Giggle:
                    // Skidding to a stop (the agent brakes), turning toward the tree; not looking yet.
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(lookPoint),
                        1f - Mathf.Exp(-tuning.lookTurnSharpness * 0.5f * Time.deltaTime));
                    if (t >= 1f)
                    {
                        agent.velocity = Vector3.zero;
                        SetPhase(KidPhase.Glancing, Random.Range(tuning.lookMin, Mathf.Max(tuning.lookMin, tuning.lookMax)));
                    }
                    break;

                case KidPhase.Glancing:
                    float k = 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime);
                    transform.rotation = Quaternion.Slerp(transform.rotation, FlatLookRotation(lookPoint), k);
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(lookPoint), k);
                    if (t >= 1f)
                    {
                        nextGlanceTime = Time.time + Random.Range(tuning.glanceGapMin, Mathf.Max(tuning.glanceGapMin, tuning.glanceGapMax));
                        Run();
                    }
                    break;
            }
        }

        /// <summary>
        /// The story: she leaves the room for good. <paramref name="atOnce"/> = she is already in the
        /// kitchen (a loaded save), instead of running there.
        /// </summary>
        public void RunToKitchen(bool atOnce)
        {
            if (sentAway) return;
            sentAway = true;
            sentAwayAtOnce = atOnce;
            if (started) Leave();
        }

        /// <summary>11 PM: Mom fetches her from the kitchen.</summary>
        public bool TryStop(bool atOnce)
        {
            if (!atOnce && phase != KidPhase.Gone) return false;
            enabled = false;
            return true;
        }

        private void Leave()
        {
            if (sentAwayAtOnce)
            {
                agent.Warp(kitchenSpot.position);
                StayInKitchen();
                return;
            }
            agent.autoBraking = true;
            agent.isStopped = false;
            agent.updateRotation = true;
            agent.SetDestination(kitchenSpot.position);
            nextStepTime = Time.time;
            SetPhase(KidPhase.Leaving, 0f);
        }

        private void StayInKitchen()
        {
            agent.isStopped = true;
            head.localRotation = Quaternion.identity;
            SetPhase(KidPhase.Gone, 0f);
            watcher.enabled = false; // one watcher fewer, also for the HUD's eyes
        }

        // The countdown starts when the garland comes on, and stops if it ever goes away.
        private void PlanPress()
        {
            bool works = !sentAway && garlandButton != null && garlandButton.Works;
            if (!works) nextPressTime = float.PositiveInfinity;
            else if (float.IsPositiveInfinity(nextPressTime)) nextPressTime = Time.time + RandomPressGap();
        }

        private float RandomPressGap() => Random.Range(tuning.pressGapMin, Mathf.Max(tuning.pressGapMin, tuning.pressGapMax));

        // She leaves early enough that the click itself comes on time, wherever in her loop she is.
        private float TravelTimeToButton() => garlandButton == null ? 0f
            : FlatDistance(transform.position, garlandButton.StandSpot) / Mathf.Max(1f, tuning.runSpeed) + tuning.pressWarning;

        private void GoToButton()
        {
            agent.autoBraking = true; // unlike her loop points, she stops here
            agent.SetDestination(garlandButton.StandSpot);
            SetPhase(KidPhase.ToButton, 0f);
        }

        private void Run()
        {
            agent.autoBraking = false;
            agent.isStopped = false;
            agent.updateRotation = true;
            agent.SetDestination(loop[target].position);
            nextStepTime = Time.time;
            SetPhase(KidPhase.Running, 0f);
        }

        private void EnterGiggle()
        {
            agent.isStopped = true;     // brakes at the agent's acceleration: a short skid
            agent.updateRotation = false;
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            voiceSource.PlayOneShot(giggleClip, tuning.giggleVolume);
            SetPhase(KidPhase.Giggle, tuning.giggleWarning);
        }

        private void SetPhase(KidPhase next, float duration)
        {
            phase = next;
            // Running she watches where she is going; only the glance sees Momiq.
            watcher.Attentive = next == KidPhase.Glancing;
            watcher.AboutToLook = next == KidPhase.Giggle;
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        private void PlaySteps()
        {
            if (Time.time < nextStepTime || agent.velocity.magnitude < RunningSpeedFloor) return;
            voiceSource.pitch = Random.Range(0.95f, 1.1f);
            voiceSource.PlayOneShot(stepClip, FootstepVolume);
            nextStepTime = Time.time + 1f / Mathf.Max(0.1f, tuning.stepsPerSecond);
        }

        private int NearestLoopPoint()
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < loop.Length; i++)
            {
                if (loop[i] == null) continue;
                float d = FlatDistance(transform.position, loop[i].position);
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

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

        // Placeholder sounds so the prototype needs no audio files. Drag real recordings into
        // Step Clip and Giggle Clip later.
        private static AudioClip MakePlaceholderStep()
        {
            const float length = 0.06f;
            int samples = Mathf.CeilToInt(SampleRate * length);
            var data = new float[samples];
            var rng = new System.Random(2018);
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)SampleRate;
                float envelope = Mathf.Exp(-time * 70f);
                float tone = Mathf.Sin(2f * Mathf.PI * 140f * time);
                data[i] = (tone * 0.6f + ((float)rng.NextDouble() * 2f - 1f) * 0.3f) * envelope;
            }
            AudioClip clip = AudioClip.Create("PlaceholderKidStep", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Four quick rising "hee" notes with a little wobble.
        private static AudioClip MakePlaceholderGiggle()
        {
            const int notes = 4;
            const float noteLength = 0.09f, gap = 0.035f;
            float length = notes * (noteLength + gap);
            int samples = Mathf.CeilToInt(SampleRate * length);
            var data = new float[samples];
            float phaseAcc = 0f;
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)SampleRate;
                int note = Mathf.Min(notes - 1, (int)(time / (noteLength + gap)));
                float inNote = time - note * (noteLength + gap);
                if (inNote > noteLength) { data[i] = 0f; continue; }
                float f = (720f + note * 60f) * (1f + 0.04f * Mathf.Sin(2f * Mathf.PI * 30f * time));
                phaseAcc += f / SampleRate;
                float envelope = Mathf.Sin(Mathf.PI * inNote / noteLength);
                data[i] = (Mathf.Sin(2f * Mathf.PI * phaseAcc) + 0.3f * Mathf.Sin(4f * Mathf.PI * phaseAcc)) * envelope * 0.35f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderGiggle", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
