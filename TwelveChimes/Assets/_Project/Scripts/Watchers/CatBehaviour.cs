using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Watchers
{
    public enum CatState { Asleep, Waking, Awake }

    /// <summary>
    /// Mosh the cat, first pass. Sleeps curled on the armchair through Stages 1 and 2 (breathing
    /// slowly), wakes at the end of Stage 2, sits up and watches Momiq. Not a watcher yet: the
    /// full cat (stalking, pouncing) is Phase 3.
    /// The sitting pose comes from two marker objects, so it can be adjusted in the Scene view.
    /// </summary>
    public class CatBehaviour : MonoBehaviour
    {
        [Tooltip("Mosh's numbers.")]
        [SerializeField] private CatTuning tuning;
        [Tooltip("The body (an unscaled pivot pointing nose-wards along +Z, mesh and tail inside). Its pose in the scene is the sleeping pose.")]
        [SerializeField] private Transform body;
        [Tooltip("The head (with ears). Its pose in the scene is the sleeping pose.")]
        [SerializeField] private Transform head;
        [Tooltip("Empty object marking where the body sits once awake.")]
        [SerializeField] private Transform awakeBodyPose;
        [Tooltip("Empty object marking where the head sits once awake.")]
        [SerializeField] private Transform awakeHeadPose;
        [Tooltip("Momiq, for the head to follow once awake.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Plays the waking sound. Optional.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("The waking sound. Empty = a generated placeholder 'mrrp'.")]
        [SerializeField] private AudioClip wakeClip;

        public CatState State { get; private set; } = CatState.Asleep;

        private Vector3 sleepBodyPos, sleepHeadPos, bodyScale;
        private Quaternion sleepBodyRot, sleepHeadRot;
        private float wakeT;

        private void Awake()
        {
            if (tuning == null || body == null || head == null || awakeBodyPose == null || awakeHeadPose == null)
            {
                Debug.LogError("CatBehaviour: fill in Tuning, Body, Head and both Awake poses.", this);
                enabled = false;
                return;
            }
            sleepBodyPos = body.position; sleepBodyRot = body.rotation; bodyScale = body.localScale;
            sleepHeadPos = head.position; sleepHeadRot = head.rotation;
        }

        private void OnEnable() => GameEvents.OnGoalReached += HandleGoal;
        private void OnDisable() => GameEvents.OnGoalReached -= HandleGoal;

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

            switch (State)
            {
                case CatState.Asleep:
                    float breath = 1f + tuning.breathAmount * Mathf.Sin(Time.time * tuning.breathsPerSecond * Mathf.PI * 2f);
                    // Wider and taller, not longer: the body points along its z axis.
                    body.localScale = new Vector3(bodyScale.x * breath, bodyScale.y * breath, bodyScale.z);
                    break;
                case CatState.Waking:
                    wakeT = Mathf.MoveTowards(wakeT, 1f, Time.deltaTime / tuning.wakeDuration);
                    ApplyPose(Mathf.SmoothStep(0f, 1f, wakeT));
                    if (wakeT >= 1f) State = CatState.Awake;
                    break;
                case CatState.Awake:
                    LookAtMomiq();
                    break;
            }
        }

        public void WakeUp() => WakeUp(false);

        private void WakeUp(bool instantly)
        {
            if (State != CatState.Asleep) return;
            body.localScale = bodyScale;
            State = CatState.Waking;
            wakeT = instantly ? 1f : 0f;
            if (instantly) ApplyPose(1f);
            else if (voice != null) voice.PlayOneShot(wakeClip != null ? wakeClip : MakePlaceholderMrrp(), tuning.wakeSoundVolume);
            GameEvents.RaiseCatWoke(this);
        }

        private void ApplyPose(float t)
        {
            body.SetPositionAndRotation(Vector3.Lerp(sleepBodyPos, awakeBodyPose.position, t),
                Quaternion.Slerp(sleepBodyRot, awakeBodyPose.rotation, t));
            head.SetPositionAndRotation(Vector3.Lerp(sleepHeadPos, awakeHeadPose.position, t),
                Quaternion.Slerp(sleepHeadRot, awakeHeadPose.rotation, t));
        }

        private void LookAtMomiq()
        {
            if (momiq == null) return;
            Vector3 to = momiq.transform.position + Vector3.up - head.position;
            if (to.sqrMagnitude < 0.01f) return;
            Quaternion want = Quaternion.LookRotation(to);
            head.rotation = Quaternion.Slerp(head.rotation, want, 1f - Mathf.Exp(-tuning.headTurnSharpness * Time.deltaTime));
        }

        // A short rising "mrrp" so the prototype needs no sound files.
        private const int SampleRate = 44100;
        private const float MrrpLength = 0.35f;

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
    }
}
