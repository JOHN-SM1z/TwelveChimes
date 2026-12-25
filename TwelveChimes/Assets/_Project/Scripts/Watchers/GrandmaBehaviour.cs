using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum GrandmaPhase { Knitting, GlanceWarning, Looking, Returning, Clapping, Watching }

    /// <summary>
    /// Grandma's loop: Knitting (looks at her lap, needles click) → Glance warning (clicks
    /// stop, head starts to lift) → Looking at the tree → back to Knitting.
    /// The silence before the look is the game's core lesson: sound stops = freeze now.
    /// At 11 PM she watches the dancers and claps along instead of knitting. Same lesson: claps stop = freeze.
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
        [Header("11 PM: clapping along")]
        [Tooltip("The song (the Dance object). Empty = she always knits.")]
        [SerializeField] private DanceMusic dance;
        [Tooltip("The middle of the dance floor: she watches the dancers while she claps.")]
        [SerializeField] private Transform danceTarget;
        [Tooltip("Her hands, placed where they meet. Switched off until she claps.")]
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [Tooltip("One clap. Empty = a placeholder is generated.")]
        [SerializeField] private AudioClip clapClip;

        private const int PlaceholderSampleRate = 44100;
        private const float PlaceholderClickLength = 0.03f;

        private GrandmaPhase phase;
        private float phaseStart, phaseDuration;
        private float nextClickTime;
        private bool lastLookWasLong;
        private Quaternion fromRotation;
        private Vector3 lookPoint;
        private StartleReaction startle;
        private Watcher watcher;
        private bool clapsAlong;
        private Vector3 watchPoint;
        private int lastClap;
        private Vector3 leftHandMeets, rightHandMeets;
        private float handsApart; // 0 = together, 1 = fully apart

        public GrandmaPhase Phase => phase;
        /// <summary>Her needles click: not while a crash has her staring.</summary>
        public bool Knits => phase == GrandmaPhase.Knitting && (startle == null || !startle.Active);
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
            watcher = GetComponent<Watcher>();
            if (dance == null) return;
            if (danceTarget == null || leftHand == null || rightHand == null)
            {
                Debug.LogError("GrandmaBehaviour: with Dance filled in, she also needs Dance Target, Left Hand and Right Hand.", this);
                dance = null;
                return;
            }
            if (clapClip == null) clapClip = MakePlaceholderClap();
            leftHandMeets = leftHand.localPosition;
            rightHandMeets = rightHand.localPosition;
            ShowHands(false);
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

            if (clapsAlong) MoveHands();

            switch (phase)
            {
                case GrandmaPhase.Clapping:
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(danceTarget.position), 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    PlayClaps();
                    if (t >= 1f) EnterGlanceWarning();
                    break;

                case GrandmaPhase.Watching:
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(watchPoint), 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    break;

                case GrandmaPhase.Knitting:
                    if (dance != null && dance.Playing) { StartClapping(); break; }
                    head.rotation = LookRotationTo(lapTarget.position);
                    PlayClicks();
                    if (t >= 1f) EnterGlanceWarning();
                    break;

                case GrandmaPhase.GlanceWarning:
                    // Head lifts a little: a visible hint. She sees nothing yet.
                    Quaternion partial = Quaternion.Slerp(fromRotation, LookRotationTo(lookPoint), tuning.warningLift);
                    head.rotation = Quaternion.Slerp(fromRotation, partial, Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) EnterLooking();
                    break;

                case GrandmaPhase.Looking:
                    head.rotation = Quaternion.Slerp(head.rotation, LookRotationTo(lookPoint), 1f - Mathf.Exp(-tuning.lookTurnSharpness * Time.deltaTime));
                    if (t >= 1f) EnterReturning();
                    break;

                case GrandmaPhase.Returning:
                    head.rotation = Quaternion.Slerp(fromRotation, LookRotationTo((clapsAlong ? danceTarget : lapTarget).position), Mathf.SmoothStep(0f, 1f, t));
                    if (t >= 1f) EnterKnitting();
                    break;
            }
        }

        /// <summary>From midnight on: she stays in her chair and looks at a point (the TV, Dad, the star).</summary>
        public void Watch(Vector3 point)
        {
            watchPoint = point;
            clapsAlong = false; // or her hands would hang in the air, stopped in the middle of a clap
            if (leftHand != null && rightHand != null) ShowHands(false);
            SetPhase(GrandmaPhase.Watching, 0f);
        }

        // The song has begun: she puts the knitting away and claps for as long as she would have knitted.
        private void StartClapping()
        {
            clapsAlong = true;
            ShowHands(true);
            SetPhase(GrandmaPhase.Clapping, PhaseTimeLeft);
        }

        // Also "back to clapping" from 11 PM on.
        private void EnterKnitting()
        {
            float min = lastLookWasLong ? Mathf.Max(tuning.knitMin, tuning.minKnitAfterLongLook) : tuning.knitMin;
            SetPhase(clapsAlong ? GrandmaPhase.Clapping : GrandmaPhase.Knitting, Random.Range(min, Mathf.Max(min, tuning.knitMax)));
            nextClickTime = Time.time;
        }

        private void EnterGlanceWarning()
        {
            fromRotation = head.rotation;
            // Pick where she will look now, so the warning lift already points that way.
            float y = momiq != null ? momiq.transform.position.y + 1f : treeTarget.position.y;
            y += Random.Range(-tuning.lookHeightJitter, tuning.lookHeightJitter);
            lookPoint = new Vector3(treeTarget.position.x, Mathf.Max(0f, y), treeTarget.position.z);
            if (momiq != null) lookPoint = TurnedToward(lookPoint, momiq.transform.position);
            if (clapsAlong) dance.Hush(tuning.glanceWarning); // the player must be able to hear that her claps stopped
            SetPhase(GrandmaPhase.GlanceWarning, tuning.glanceWarning);
        }

        // The tree, or on the room detour a point beside it, so he can't walk out of her view over there. Furniture still hides him.
        private Vector3 TurnedToward(Vector3 tree, Vector3 him)
        {
            Vector3 eyes = head.position, toTree = tree - eyes, toHim = him - eyes;
            toTree.y = toHim.y = 0f;
            float aside = Vector3.SignedAngle(toTree, toHim, Vector3.up);
            float turn = Mathf.Sign(aside) * Mathf.Max(0f, Mathf.Abs(aside) - tuning.lookAside);
            Vector3 flat = Quaternion.AngleAxis(turn, Vector3.up) * toTree;
            return new Vector3(eyes.x + flat.x, tree.y, eyes.z + flat.z);
        }

        private void EnterLooking()
        {
            float duration = Random.Range(tuning.lookMin, tuning.lookMax);
            lastLookWasLong = duration > tuning.longLookThreshold;
            if (clapsAlong) dance.Hush(duration);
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
            // She only notices Momiq during the look itself. Her wide cone reaches the gifts and the floor while her head
            // is still on its way up or down again: she used to notice him there before the warning was over.
            watcher.Attentive = next == GrandmaPhase.Looking;
            watcher.AboutToLook = next == GrandmaPhase.GlanceWarning;
            if (next == GrandmaPhase.Clapping) lastClap = ClapNumber; // she joins in on the next beat, not between two
            phaseStart = Time.time;
            phaseDuration = duration;
        }

        private int ClapNumber => Mathf.FloorToInt(dance.Beat * tuning.clapsPerBeat);

        private void PlayClaps()
        {
            int clap = ClapNumber;
            if (clap == lastClap) return;
            lastClap = clap;
            if (clickSource == null || (startle != null && startle.Active)) return;
            clickSource.pitch = Random.Range(0.96f, 1.05f);
            clickSource.PlayOneShot(clapClip, tuning.clapVolume);
        }

        // Her hands meet exactly on each clap. When she stops, they stay apart: the silence, for the eye.
        private void MoveHands()
        {
            bool claps = phase == GrandmaPhase.Clapping && (startle == null || !startle.Active);
            float target = claps ? Mathf.Abs(Mathf.Sin(Mathf.PI * dance.Beat * tuning.clapsPerBeat)) : 1f;
            handsApart = claps ? target : Mathf.MoveTowards(handsApart, target, Time.deltaTime * 8f);
            leftHand.localPosition = leftHandMeets + Vector3.left * (handsApart * tuning.handSpread);
            rightHand.localPosition = rightHandMeets + Vector3.right * (handsApart * tuning.handSpread);
        }

        private void ShowHands(bool on)
        {
            leftHand.gameObject.SetActive(on);
            rightHand.gameObject.SetActive(on);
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

        // A small dry clap of old hands: a very short burst of noise, brighter and shorter than the dancers' claps.
        private static AudioClip MakePlaceholderClap()
        {
            const float length = 0.05f;
            var data = new float[Mathf.CeilToInt(PlaceholderSampleRate * length)];
            var rng = new System.Random(1945);
            float previous = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float time = i / (float)PlaceholderSampleRate;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                data[i] = (noise - previous * 0.6f) * 0.6f * Mathf.Exp(-time * 90f);
                previous = noise;
            }
            AudioClip clip = AudioClip.Create("PlaceholderGrandmaClap", data.Length, 1, PlaceholderSampleRate, false);
            clip.SetData(data, 0);
            return clip;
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
