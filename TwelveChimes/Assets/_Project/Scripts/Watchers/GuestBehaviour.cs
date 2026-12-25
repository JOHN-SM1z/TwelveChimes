using TwelveChimes.Player;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    public enum GuestPhase { Doorbell, Arriving, SittingDown, Chatting, GlanceWarning, Looking, Returning, StandingUp }

    /// <summary>
    /// The 9 PM guest. Switched on by the StageClock: the doorbell rings, she walks in from the
    /// hall and sits at the table. Then her loop: Chatting (table chatter plays, she faces the
    /// table) → Glance warning (the chatter suddenly goes quiet, her head starts to turn) →
    /// Looking at the tree → back to chatting. Like Grandma's needles: sound stops = freeze now.
    /// She only notices Momiq while looking. Reuses Watcher.cs; walks on the room's NavMesh.
    /// </summary>
    [RequireComponent(typeof(Watcher))]
    [RequireComponent(typeof(NavMeshAgent))]
    public class GuestBehaviour : MonoBehaviour, IRoutine
    {
        [Tooltip("Drag Settings/GuestTuning here.")]
        [SerializeField] private GuestTuning tuning;
        [Tooltip("The head transform that turns. The Watcher's Eyes should be a child of it.")]
        [SerializeField] private Transform head;
        [Tooltip("The body mesh (a capsule). It gets shorter when she sits, keeping its bottom on the floor.")]
        [SerializeField] private Transform body;
        [Tooltip("Her chair at the table (on the NavMesh). She walks here and sits.")]
        [SerializeField] private Transform seatSpot;
        [Tooltip("Where she looks while chatting (across the table).")]
        [SerializeField] private Transform chatLookTarget;
        [Tooltip("The tree trunk. She looks at it near Momiq's height.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays the table chatter (looped). Its clip can stay empty: a placeholder murmur is generated.")]
        [SerializeField] private AudioSource chatterSource;
        [Tooltip("Plays the doorbell.")]
        [SerializeField] private AudioSource bellSource;
        [Tooltip("The doorbell sound. Empty = a placeholder ding-dong is generated.")]
        [SerializeField] private AudioClip doorbellClip;

        private const int SampleRate = 44100;
        private const float ArriveSlack = 0.5f;
        // Switched on in the first moments of the level = a save loaded straight into 9 PM:
        // she has long since arrived, so skip the doorbell and start seated.
        private const float LoadedSeatedWindow = 0.5f;

        private NavMeshAgent agent;
        private Watcher watcher;
        private StartleReaction startle;
        private GuestPhase phase;
        private float phaseStart, phaseDuration;
        private Vector3 headStand, bodyStandPos, bodyStandScale;
        private Quaternion fromBody, fromHead;
        private Vector3 lookPoint;

        public GuestPhase Phase => phase;
        public float PhaseTimeLeft => Mathf.Max(0f, phaseStart + phaseDuration - Time.time);
        public float PhaseElapsed => Time.time - phaseStart;
        /// <summary>Chatter loudness now (0 = silent). The tell for tests and the debug overlay.</summary>
        public float ChatterVolume => chatterSource != null ? chatterSource.volume : 0f;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            watcher = GetComponent<Watcher>();
            startle = GetComponent<StartleReaction>();
            if (tuning == null || head == null || body == null || seatSpot == null || chatLookTarget == null
                || treeTarget == null || chatterSource == null || bellSource == null)
            {
                Debug.LogError("GuestBehaviour: fill in Tuning, Head, Body, Seat Spot, Chat Look Target, Tree Target, " +
                               "Chatter Source and Bell Source.", this);
                enabled = false;
                return;
            }
            headStand = head.localPosition;
            bodyStandPos = body.localPosition;
            bodyStandScale = body.localScale;
            if (doorbellClip == null) doorbellClip = MakePlaceholderDoorbell();
            if (chatterSource.clip == null) chatterSource.clip = MakePlaceholderChatter();
            chatterSource.loop = true;
            chatterSource.volume = 0f;
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (!agent.isOnNavMesh)
            {
                Debug.LogError("GuestBehaviour: the guest is not standing on a NavMesh. Rebuild the scene " +
                               "(Tools > Twelve Chimes > Build Stage 1 Grey Box).", this);
                enabled = false;
                return;
            }
            agent.speed = tuning.walkSpeed;
            chatterSource.Play();

            if (Time.timeSinceLevelLoad < LoadedSeatedWindow)
            {
                agent.Warp(seatSpot.position);
                agent.isStopped = true;
                agent.updateRotation = false;
                transform.rotation = FlatLookRotation(chatLookTarget.position);
                SetSit(1f);
                StartChatting();
                return;
            }
            bellSource.PlayOneShot(doorbellClip, tuning.doorbellVolume);
            SetPhase(GuestPhase.Doorbell, tuning.doorbellToWalk);
        }

        private void Update()
        {
            float t = Mathf.Clamp01(PhaseElapsed / Mathf.Max(phaseDuration, 0.01f));
            // A crash silences the table too, so the chatter never says "safe" while she stares.
            bool startled = startle != null && startle.Active;
            float chatterTarget = phase == GuestPhase.Chatting && !startled ? tuning.chatterVolume : 0f;
            chatterSource.volume = Mathf.MoveTowards(chatterSource.volume, chatterTarget,
                tuning.chatterVolume / Mathf.Max(0.01f, tuning.chatterFadeTime) * Time.deltaTime);

            switch (phase)
            {
                case GuestPhase.Doorbell:
                    if (t >= 1f)
                    {
                        agent.isStopped = false;
                        agent.updateRotation = true;
                        agent.SetDestination(seatSpot.position);
                        SetPhase(GuestPhase.Arriving, 0f);
                    }
                    break;

                case GuestPhase.Arriving:
                    head.localRotation = Quaternion.Euler(tuning.walkHeadDown, 0f, 0f);
                    if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + ArriveSlack)
                    {
                        agent.isStopped = true;
                        agent.velocity = Vector3.zero;
                        agent.updateRotation = false;
                        fromBody = transform.rotation;
                        SetPhase(GuestPhase.SittingDown, tuning.sitTime);
                    }
                    break;

                case GuestPhase.SittingDown:
                    float s = Mathf.SmoothStep(0f, 1f, t);
                    transform.rotation = Quaternion.Slerp(fromBody, FlatLookRotation(chatLookTarget.position), s);
                    SetSit(s);
                    if (t >= 1f) StartChatting();
                    break;

                case GuestPhase.StandingUp:
                    SetSit(1f - Mathf.SmoothStep(0f, 1f, t));
                    break;

                case GuestPhase.Chatting:
                    head.rotation = LookRotationTo(chatLookTarget.position);
                    if (t >= 1f) EnterGlanceWarning();
                    break;

                case GuestPhase.GlanceWarning:
                    // The chatter has gone quiet; her head starts to turn. Not facing the tree yet.
                    head.rotation = Quaternion.Slerp(fromHead, LookRotationTo(lookPoint), tuning.warningTurn * Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) SetPhase(GuestPhase.Looking, Random.Range(tuning.lookMin, Mathf.Max(tuning.lookMin, tuning.lookMax)));
                    break;

                case GuestPhase.Looking:
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(lookPoint),
                        1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    if (t >= 1f)
                    {
                        fromHead = head.rotation;
                        SetPhase(GuestPhase.Returning, tuning.returnTime);
                    }
                    break;

                case GuestPhase.Returning:
                    head.rotation = Quaternion.Slerp(fromHead, LookRotationTo(chatLookTarget.position), Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) StartChatting();
                    break;
            }
        }

        /// <summary>11 PM: she gets up to dance. A look at the tree is finished first.</summary>
        public bool TryStop(bool atOnce)
        {
            if (!atOnce)
            {
                if (phase == GuestPhase.Chatting) SetPhase(GuestPhase.StandingUp, tuning.sitTime);
                bool onHerFeet = phase == GuestPhase.Arriving || (phase == GuestPhase.StandingUp && PhaseTimeLeft <= 0f);
                if (!onHerFeet) return false;
            }
            SetSit(0f);
            chatterSource.Stop();
            enabled = false;
            return true;
        }

        private void StartChatting() =>
            SetPhase(GuestPhase.Chatting, Random.Range(tuning.chatMin, Mathf.Max(tuning.chatMin, tuning.chatMax)));

        private void EnterGlanceWarning()
        {
            fromHead = head.rotation;
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            SetPhase(GuestPhase.GlanceWarning, tuning.glanceWarning);
        }

        private void SetPhase(GuestPhase next, float duration)
        {
            phase = next;
            // Chatting or walking she is busy with the people at the table; only the look sees Momiq.
            watcher.Attentive = next == GuestPhase.Looking;
            watcher.AboutToLook = next == GuestPhase.GlanceWarning;
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        // 0 = standing, 1 = seated. The head drops by Sit Drop; the body capsule gets that much
        // shorter with its bottom kept on the floor (a capsule's height is 2 × its Y scale).
        private void SetSit(float amount)
        {
            float drop = tuning.sitDrop * amount;
            head.localPosition = headStand - Vector3.up * drop;
            float bottom = bodyStandPos.y - bodyStandScale.y;
            float halfHeight = Mathf.Max(0.1f, bodyStandScale.y - drop / 2f);
            body.localScale = new Vector3(bodyStandScale.x, halfHeight, bodyStandScale.z);
            body.localPosition = new Vector3(bodyStandPos.x, bottom + halfHeight, bodyStandPos.z);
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

        // Placeholder sounds so the prototype needs no audio files. Drag real recordings into
        // Doorbell Clip and the Chatter Source's clip later.
        /// <summary>Ding-dong. The ending rings the same bell.</summary>
        public static AudioClip MakePlaceholderDoorbell()
        {
            const float length = 1.6f, secondNoteAt = 0.55f;
            int samples = Mathf.CeilToInt(SampleRate * length);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)SampleRate;
                float ding = Mathf.Sin(2f * Mathf.PI * 784f * time) * Mathf.Exp(-time * 4f);
                float t2 = time - secondNoteAt;
                float dong = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 622f * t2) * Mathf.Exp(-t2 * 3f) : 0f;
                data[i] = (ding + dong) * 0.4f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderDoorbell", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // A soft murmur of voices: low buzzy tones whose pitch and loudness wobble like syllables.
        private static AudioClip MakePlaceholderChatter()
        {
            const float length = 4f;
            int samples = Mathf.CeilToInt(SampleRate * length);
            var data = new float[samples];
            var rng = new System.Random(2026);
            float[] pitch = { 180f, 230f };
            float[] phaseAcc = new float[2];
            float[] syllable = new float[2];
            float[] nextChange = new float[2];
            float[] target = new float[2];
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)SampleRate;
                float sum = 0f;
                for (int v = 0; v < 2; v++)
                {
                    if (time >= nextChange[v])
                    {
                        target[v] = rng.NextDouble() < 0.25 ? 0f : 0.4f + (float)rng.NextDouble() * 0.6f;
                        nextChange[v] = time + 0.08f + (float)rng.NextDouble() * 0.15f;
                    }
                    syllable[v] = Mathf.Lerp(syllable[v], target[v], 0.002f);
                    float f = pitch[v] * (1f + 0.08f * Mathf.Sin(time * (3f + v)));
                    phaseAcc[v] += f / SampleRate;
                    float wave = Mathf.Sin(2f * Mathf.PI * phaseAcc[v]) * 0.6f + Mathf.Sin(4f * Mathf.PI * phaseAcc[v]) * 0.25f;
                    sum += wave * syllable[v];
                }
                // Fade the loop's ends so it repeats without a click.
                float edge = Mathf.Clamp01(Mathf.Min(time, length - time) / 0.05f);
                data[i] = sum * 0.3f * edge;
            }
            AudioClip clip = AudioClip.Create("PlaceholderChatter", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
