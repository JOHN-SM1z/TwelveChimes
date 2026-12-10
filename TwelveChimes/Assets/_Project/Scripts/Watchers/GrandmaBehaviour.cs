using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum GrandmaPhase { Knitting, GlanceWarning, Looking, Returning }

    /// <summary>
    /// Grandma's loop: Knitting (looks at her lap, needles click) → Glance warning (clicks
    /// stop, head starts to lift) → Looking at the tree → back to Knitting.
    /// The silence before the look is the game's core lesson: sound stops = freeze now.
    /// </summary>
    [RequireComponent(typeof(Watcher))]
    public class GrandmaBehaviour : MonoBehaviour
    {
        [Tooltip("Drag Settings/GrandmaTuning here.")]
        [SerializeField] private GrandmaTuning tuning;
        [Tooltip("The head transform that turns. The Watcher's Eyes should be a child of it.")]
        [SerializeField] private Transform head;
        [Tooltip("Point on her lap she looks at while knitting.")]
        [SerializeField] private Transform lapTarget;
        [Tooltip("The tree trunk. She looks at it near Momiq's height.")]
        [SerializeField] private Transform treeTarget;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays the needle clicks. Leave its clip empty: clicks use the clip below.")]
        [SerializeField] private AudioSource clickSource;
        [Tooltip("One needle click. Empty = a placeholder click is generated.")]
        [SerializeField] private AudioClip clickClip;

        private const int PlaceholderSampleRate = 44100;
        private const float PlaceholderClickLength = 0.03f;

        private GrandmaPhase phase;
        private float phaseStart, phaseDuration;
        private float nextClickTime;
        private bool lastLookWasLong;
        private Quaternion fromRotation;
        private Vector3 lookPoint;
        private StartleReaction startle;

        public GrandmaPhase Phase => phase;
        public float PhaseTimeLeft => Mathf.Max(0f, phaseStart + phaseDuration - Time.time);
        public float PhaseElapsed => Time.time - phaseStart;

        private void Awake()
        {
            if (tuning == null || head == null || lapTarget == null || treeTarget == null)
            {
                Debug.LogError("GrandmaBehaviour: fill in Tuning, Head, Lap Target and Tree Target.", this);
                enabled = false;
                return;
            }
            if (clickClip == null) clickClip = MakePlaceholderClick();
            startle = GetComponent<StartleReaction>();
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            head.rotation = LookRotationTo(lapTarget.position);
            EnterKnitting();
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.time - phaseStart) / Mathf.Max(phaseDuration, 0.01f));

            switch (phase)
            {
                case GrandmaPhase.Knitting:
                    head.rotation = LookRotationTo(lapTarget.position);
                    PlayClicks();
                    if (t >= 1f) EnterGlanceWarning();
                    break;

                case GrandmaPhase.GlanceWarning:
                    // Head lifts a little: a visible hint, but the cone is not on the tree yet.
                    Quaternion partial = Quaternion.Slerp(fromRotation, LookRotationTo(lookPoint), tuning.warningLift);
                    head.rotation = Quaternion.Slerp(fromRotation, partial, Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) EnterLooking();
                    break;

                case GrandmaPhase.Looking:
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(lookPoint), 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    if (t >= 1f) EnterReturning();
                    break;

                case GrandmaPhase.Returning:
                    head.rotation = Quaternion.Slerp(fromRotation, LookRotationTo(lapTarget.position), Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) EnterKnitting();
                    break;
            }
        }

        private void EnterKnitting()
        {
            float min = lastLookWasLong ? Mathf.Max(tuning.knitMin, tuning.minKnitAfterLongLook) : tuning.knitMin;
            SetPhase(GrandmaPhase.Knitting, Random.Range(min, Mathf.Max(min, tuning.knitMax)));
            nextClickTime = Time.time;
        }

        private void EnterGlanceWarning()
        {
            fromRotation = head.rotation;
            // Pick where she will look now, so the warning lift already points that way.
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            SetPhase(GrandmaPhase.GlanceWarning, tuning.glanceWarning);
        }

        private void EnterLooking()
        {
            float duration = Random.Range(tuning.lookMin, tuning.lookMax);
            lastLookWasLong = duration > tuning.longLookThreshold;
            SetPhase(GrandmaPhase.Looking, duration);
        }

        private void EnterReturning()
        {
            fromRotation = head.rotation;
            SetPhase(GrandmaPhase.Returning, tuning.returnTime);
        }

        private void SetPhase(GrandmaPhase next, float duration)
        {
            phase = next;
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        private void PlayClicks()
        {
            if (clickSource == null || Time.time < nextClickTime) return;
            if (startle != null && startle.Active) return; // a crash stops her knitting: no false "safe" clicks
            clickSource.pitch = Random.Range(0.95f, 1.08f);
            clickSource.PlayOneShot(clickClip, tuning.clickVolume);
            float gap = 1f / Mathf.Max(0.1f, tuning.clicksPerSecond);
            nextClickTime = Time.time + gap * (1f + Random.Range(-tuning.clickJitter, tuning.clickJitter));
        }

        private Quaternion LookRotationTo(Vector3 point)
        {
            Vector3 d = point - head.position;
            return d.sqrMagnitude < 1e-6f ? head.rotation : Quaternion.LookRotation(d, Vector3.up);
        }

        // A short, bright "tick" so the prototype needs no sound files. Replace with a real
        // recording of knitting needles later (drag it into Click Clip).
        private static AudioClip MakePlaceholderClick()
        {
            int samples = Mathf.CeilToInt(PlaceholderSampleRate * PlaceholderClickLength);
            var data = new float[samples];
            var rng = new System.Random(1968);
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)PlaceholderSampleRate;
                float envelope = Mathf.Exp(-time * 220f);
                float tone = Mathf.Sin(2f * Mathf.PI * 3200f * time) * 0.6f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.4f;
                data[i] = (tone + noise) * envelope;
            }
            AudioClip clip = AudioClip.Create("PlaceholderNeedleClick", samples, 1, PlaceholderSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
