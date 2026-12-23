using System.Collections;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The 10 PM story beat. When Momiq reaches checkpoint 7 the phone rings, Mom answers it at the
    /// table (head down, not watching) and learns that Dad's flight is cancelled. Laylo hears it, runs
    /// to the kitchen and stays there, so from now on the garland changes its lights by itself. Then
    /// Yaltiroq calls up that the legend is a lie.
    /// Momiq can keep climbing while he listens. If he is caught, the part he was hearing starts
    /// again after the respawn. The save remembers each part.
    /// </summary>
    public class StoryCall : MonoBehaviour
    {
        [Tooltip("Drag Settings/StoryCallTuning here.")]
        [SerializeField] private StoryCallTuning tuning;
        [Tooltip("The phone call: Settings/Dialogue/PhoneCall.")]
        [SerializeField] private StoryDialogue call;
        [Tooltip("What Yaltiroq calls up afterwards: Settings/Dialogue/YaltiroqLegend.")]
        [SerializeField] private StoryDialogue legend;
        [Tooltip("The HUD subtitle line.")]
        [SerializeField] private SubtitleUI subtitles;
        [SerializeField] private MomBehaviour mom;
        [Tooltip("Laylo.")]
        [SerializeField] private KidBehaviour kid;
        [Tooltip("The garland's button box. It goes automatic when Laylo leaves.")]
        [SerializeField] private GarlandButton garlandButton;
        [Tooltip("Plays the ringing and the voices' short sounds. A 2D AudioSource on this object.")]
        [SerializeField] private AudioSource voiceSource;
        [Tooltip("One ring. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip ringClip;

        private AudioClip murmurClip, chirpClip;
        private Coroutine routine;
        private bool reached, callHeard, legendHeard;

        /// <summary>Both parts were heard (now or in an earlier session). The 11 PM song waits for this.</summary>
        public bool Finished => callHeard && legendHeard;

        /// <summary>What is happening now, for the F1 overlay.</summary>
        public string Status { get; private set; } = "not yet";

        private void Awake()
        {
            if (tuning == null || call == null || legend == null || subtitles == null || mom == null || kid == null
                || garlandButton == null || voiceSource == null)
            {
                Debug.LogError("StoryCall: fill in every field except Ring Clip.", this);
                enabled = false;
                return;
            }
            if (ringClip == null) ringClip = MakePlaceholderRing();
            murmurClip = MakePlaceholderVoice(0.3f, 170f, 5f);
            chirpClip = MakePlaceholderVoice(0.12f, 900f, 0f);
        }

        private void OnEnable()
        {
            GameEvents.OnCheckpoint += HandleCheckpoint;
            GameEvents.OnRespawned += HandleRespawned;
        }

        private void OnDisable()
        {
            GameEvents.OnCheckpoint -= HandleCheckpoint;
            GameEvents.OnRespawned -= HandleRespawned;
        }

        // The SaveSystem's Start runs earlier, so a loaded save is already known here.
        private void Start()
        {
            var save = SaveSystem.Instance;
            callHeard = save != null && save.HasHeard(call.saveId);
            legendHeard = save != null && save.HasHeard(legend.saveId);
            if (callHeard) LayloLeaves(atOnce: true);
            var manager = CheckpointManager.Instance;
            if (manager != null) HandleCheckpoint(manager.Current);
        }

        private void HandleCheckpoint(Component checkpoint)
        {
            if (reached || !(checkpoint is Checkpoint cp) || cp.Order < tuning.fromCheckpointOrder) return;
            reached = true;
            Begin();
        }

        // Caught or fell off: that part is interrupted, not counted as heard, and starts again.
        private void HandleRespawned()
        {
            if (Interrupt()) Begin();
        }

        /// <summary>The player skipped on to the star: not another word this evening.</summary>
        public void Quiet()
        {
            reached = true;
            Interrupt();
            Status = "skipped";
        }

        private bool Interrupt()
        {
            if (routine == null) return false;
            StopCoroutine(routine);
            routine = null;
            voiceSource.Stop();
            subtitles.Hide(this);
            mom.HangUp();
            return true;
        }

        private void Begin()
        {
            if (callHeard && legendHeard) { Status = "heard"; return; }
            routine = StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            Status = "starting";
            yield return new WaitForSeconds(tuning.startDelay);
            GameEvents.RaiseDialogueStarted(this);

            if (!callHeard)
            {
                Status = "ringing";
                mom.AnswerPhone();
                float giveUp = Time.time + tuning.answerTimeout, nextRing = Time.time;
                while (!mom.OnCall && Time.time < giveUp)
                {
                    if (Time.time >= nextRing)
                    {
                        voiceSource.pitch = 1f;
                        voiceSource.PlayOneShot(ringClip, tuning.ringVolume);
                        nextRing = Time.time + tuning.ringGap;
                    }
                    yield return null;
                }
                voiceSource.Stop(); // answered in the middle of a ring
                Status = "on the phone";
                yield return new WaitForSeconds(tuning.pickUpPause);
                yield return Say(call);
                mom.HangUp();
                callHeard = true;
                Remember(call);
                LayloLeaves(atOnce: false);
            }

            Status = "Yaltiroq";
            yield return new WaitForSeconds(tuning.pauseBeforeLegend);
            yield return Say(legend);
            legendHeard = true;
            Remember(legend);
            Status = "heard";
            routine = null;
            GameEvents.RaiseDialogueFinished(this);
        }

        private IEnumerator Say(StoryDialogue dialogue)
        {
            foreach (StoryDialogue.Line line in dialogue.lines)
            {
                if (string.IsNullOrWhiteSpace(line.text)) continue;
                voiceSource.pitch = line.pitch;
                voiceSource.PlayOneShot(line.muffled ? murmurClip : chirpClip, tuning.voiceVolume);
                subtitles.Show(this, line.speaker, line.color, line.text);
                yield return new WaitForSeconds(dialogue.LineTime(line.text));
                subtitles.Hide(this);
                yield return new WaitForSeconds(dialogue.gapBetweenLines);
            }
        }

        // One watcher fewer, but nobody waits with the lights any more.
        private void LayloLeaves(bool atOnce)
        {
            kid.RunToKitchen(atOnce);
            garlandButton.Automatic = true;
        }

        private static void Remember(StoryDialogue dialogue)
        {
            if (SaveSystem.Instance != null) SaveSystem.Instance.MarkHeard(dialogue.saveId);
        }

        // ---- Placeholder sounds, so the prototype needs no audio files ----
        private const int SampleRate = 44100;

        // An old phone bell: two tones that alternate quickly, for one second.
        private static AudioClip MakePlaceholderRing()
        {
            const float length = 1f;
            var data = new float[(int)(SampleRate * length)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.FloorToInt(t * 20f) % 2 == 0 ? 1050f : 1320f;
                float envelope = Mathf.Min(1f, t * 200f) * Mathf.Min(1f, (length - t) * 8f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * envelope * 0.35f;
            }
            return MakeClip("PlaceholderRing", data);
        }

        // A soft voice-like tone. With a wobble it sounds like talking behind a wall.
        public static AudioClip MakePlaceholderVoice(float length, float frequency, float wobble)
        {
            var data = new float[(int)(SampleRate * length)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SampleRate, x = 2f * Mathf.PI * frequency * t;
                float talk = wobble > 0f ? 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * wobble * 2f * t) : 1f;
                data[i] = (Mathf.Sin(x) + 0.35f * Mathf.Sin(2f * x)) * talk * Mathf.Sin(Mathf.PI * t / length) * 0.4f;
            }
            return MakeClip("PlaceholderVoice", data);
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
