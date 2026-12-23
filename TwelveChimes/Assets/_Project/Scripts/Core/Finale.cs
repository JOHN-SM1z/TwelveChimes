using System.Collections;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Core
{
    public enum FinalePhase { Waiting, LeadIn, Chiming, StarListens, Missed, Won }

    /// <summary>
    /// 11:59 PM, the only free minute of the game. The song stops, everyone goes to the TV and nobody looks at
    /// the tree any more. Then the clock on the TV strikes twelve, and the star only answers on the
    /// twelfth chime. Missed, or fallen off: the chimes start again (Soat miscounted).
    /// Starts when Soat has said everything, or when Momiq climbs on without listening.
    /// </summary>
    // After the checkpoints and the StageClock, before the star's glow and the HUD read it.
    [DefaultExecutionOrder(5)]
    public class Finale : MonoBehaviour
    {
        public const int Chimes = 12;

        [Tooltip("Drag Settings/FinaleTuning here.")]
        [SerializeField] private FinaleTuning tuning;
        [SerializeField] private MomiqController momiq;
        [Tooltip("The 11:55 PM checkpoint. The finale can start once it is reached.")]
        [SerializeField] private Checkpoint lastStop;
        [Tooltip("The finale's own checkpoint, at the same place. Reaching it moves the clock to 11:59 PM.")]
        [SerializeField] private Checkpoint midnight;

        [Header("What has to be over first")]
        [SerializeField] private StoryCall storyCall;
        [SerializeField] private CatChase chase;
        [SerializeField] private TalkingOrnament soat;

        [Header("Everyone to the TV")]
        [SerializeField] private DanceMusic music;
        [SerializeField] private DanceRing dancers;
        [SerializeField] private GrandmaBehaviour grandma;
        [SerializeField] private Television television;
        [Tooltip("The garland stops changing: only the chimes ring now.")]
        [SerializeField] private GarlandButton garlandButton;
        [Tooltip("What Mom calls (one line): Settings/Dialogue/ToTheTv.")]
        [SerializeField] private StoryDialogue callToTv;

        [Header("The chimes")]
        [Tooltip("What the ornaments say: line 1 on the first chime, line 2 on the second... An empty line = nobody speaks.")]
        [SerializeField] private StoryDialogue countingAlong;
        [Tooltip("What Soat says when the last chime was missed (one line).")]
        [SerializeField] private StoryDialogue miscounted;
        [SerializeField] private SubtitleUI subtitles;
        [Tooltip("Plays the bell. 2D: it must be clear wherever Momiq is.")]
        [SerializeField] private AudioSource bell;
        [Tooltip("Plays the short voice sounds. A second source, because their pitch must not bend the bell.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("One chime. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip chimeClip;

        [Header("The star")]
        [SerializeField] private Transform star;

        private const float NextBranchHeight = 1.5f; // standing this far above the checkpoint = on a higher branch
        private const float StarAboveFeet = 1.5f;

        public static Finale Instance { get; private set; }
        public FinaleTuning Tuning => tuning;
        public FinalePhase Phase { get; private set; } = FinalePhase.Waiting;
        /// <summary>Chimes so far, 0 to 12.</summary>
        public int Count { get; private set; }
        public bool StarListens => Phase == FinalePhase.StarListens;
        /// <summary>From 11:59 PM until the star is touched.</summary>
        public bool Running => Phase != FinalePhase.Waiting && Phase != FinalePhase.Won;
        /// <summary>"Skip this climb" can go to the star: from 11:59 PM on, also while skipped stories are still being told.</summary>
        public bool CanSkip => Running || Phase == FinalePhase.Waiting && CheckpointManager.Instance != null && CheckpointManager.Instance.Current == midnight;
        /// <summary>Seconds until the next chime (after the twelfth: until the star stops listening).</summary>
        public float TimeToNext => Phase == FinalePhase.StarListens ? tuning.listenTime - (time - LastChimeAt)
            : Phase == FinalePhase.LeadIn || Phase == FinalePhase.Chiming ? ChimeAt(Count + 1) - time : 0f;
        /// <summary>0 to 1: how far the clock is on its way to the next chime.</summary>
        public float ToNext01 => Phase == FinalePhase.LeadIn ? Mathf.Clamp01(time / tuning.leadIn)
            : Phase == FinalePhase.Chiming ? 1f - Mathf.Clamp01(TimeToNext / tuning.chimeEvery) : 0f;
        /// <summary>A chime has just struck: Mosh clings on.</summary>
        public static bool ChimeRings => Instance != null && Instance.Count > 0 && Instance.Running
            && Instance.time - Instance.ChimeAt(Instance.Count) < Instance.tuning.clingTime;

        private float time; // since 11:59 PM, in game time: a pause also stops the clock
        private float quietTime;
        private AudioClip murmurClip, chirpClip;
        private Coroutine talking;
        private bool loaded;

        private float ChimeAt(int number) => tuning.leadIn + (number - 1) * tuning.chimeEvery;
        private float LastChimeAt => ChimeAt(Chimes);

        private void Awake()
        {
            if (tuning == null || momiq == null || lastStop == null || midnight == null || storyCall == null || chase == null || soat == null
                || music == null || dancers == null || grandma == null || television == null || garlandButton == null || callToTv == null
                || star == null || countingAlong == null || miscounted == null || subtitles == null || bell == null || voice == null)
            {
                Debug.LogError("Finale: fill in every field except Chime Clip.", this);
                enabled = false;
                return;
            }
            if (chimeClip == null) chimeClip = MakePlaceholderChime();
            murmurClip = StoryCall.MakePlaceholderVoice(0.3f, 170f, 5f);
            chirpClip = StoryCall.MakePlaceholderVoice(0.12f, 900f, 0f);
        }

        private void OnEnable()
        {
            Instance = this;
            GameEvents.OnRespawned += HandleRespawned;
            GameEvents.OnGoalReached += HandleGoal;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            Watcher.EveryoneAtTheTv = false;
            GameEvents.OnRespawned -= HandleRespawned;
            GameEvents.OnGoalReached -= HandleGoal;
            StopTalking();
        }

        private void Start() => loaded = CheckpointManager.Instance != null && CheckpointManager.Instance.Current == midnight;

        private void Update()
        {
            if (Phase == FinalePhase.Waiting)
            {
                if (!CanBegin()) { quietTime = 0f; return; }
                quietTime += Time.deltaTime;
                if (quietTime >= (loaded ? 0f : tuning.startDelay)) Begin(atOnce: loaded); // a loaded save goes straight on
                return;
            }
            // While the screen fades out and in, the clock waits for him.
            if (Phase == FinalePhase.Won || Phase == FinalePhase.Missed || CheckpointManager.Instance.Respawning) return;

            time += Time.deltaTime;
            if (Count < Chimes && time >= ChimeAt(Count + 1)) Strike();
            if (Phase == FinalePhase.StarListens && time - LastChimeAt >= tuning.listenTime) StartCoroutine(Miss());
        }

        private bool CanBegin()
        {
            var manager = CheckpointManager.Instance;
            if (manager == null || manager.Current == null || manager.Current.Order < lastStop.Order || manager.Respawning) return false;
            // One story at a time: the subtitle line has no queue.
            if (!storyCall.Finished || !chase.Finished) return false;
            bool climbedOn = momiq.State == MomiqState.Grounded && momiq.transform.position.y > lastStop.SpawnPoint.position.y + NextBranchHeight;
            return soat.Heard || climbedOn || manager.Current == midnight;
        }

        // At once = they are at the TV already.
        private void Begin(bool atOnce)
        {
            soat.Quiet();
            CheckpointManager.Instance.Reach(midnight);
            Watcher.EveryoneAtTheTv = true;
            music.Stop();
            garlandButton.Automatic = false;
            if (Garland.Instance != null) Garland.Instance.SetMode(GarlandMode.Steady);
            television.ShowClock();
            dancers.GoToTheTv(television, atOnce);
            grandma.Watch(television.Screen.position);
            Restart();
            Say(callToTv, 0);
        }

        private void Restart()
        {
            StopTalking();
            Phase = FinalePhase.LeadIn;
            time = 0f;
            Count = 0;
            television.SetClock(0);
            GameEvents.RaiseMidnight(this);
        }

        private void Strike()
        {
            Count++;
            Phase = Count == Chimes ? FinalePhase.StarListens : FinalePhase.Chiming;
            bell.PlayOneShot(chimeClip, tuning.chimeVolume);
            television.SetClock(Count);
            if (Count <= countingAlong.lines.Length) Say(countingAlong, Count - 1);
            GameEvents.RaiseChime(Count);
        }

        // Too late. Soat takes the blame, and the checkpoint puts everything back (HandleRespawned).
        private IEnumerator Miss()
        {
            Phase = FinalePhase.Missed;
            GameEvents.RaiseChimesMissed();
            yield return new WaitForSeconds(tuning.missedPause);
            Say(miscounted, 0);
            yield return new WaitForSeconds(miscounted.LineTime(miscounted.lines[0]));
            CheckpointManager.Instance.Retry();
        }

        // Missed, or fallen off the tree: the chimes start again. The screen is black now.
        private void HandleRespawned()
        {
            if (!Running) return;
            StopAllCoroutines();
            Restart();
        }

        private void HandleGoal()
        {
            StopAllCoroutines();
            StopTalking();
            Phase = FinalePhase.Won;
        }

        /// <summary>Debug (F8): the next chime strikes now.</summary>
        public bool SkipToNextChime()
        {
            if (Phase != FinalePhase.LeadIn && Phase != FinalePhase.Chiming) return false;
            time = ChimeAt(Count + 1);
            return true;
        }

        /// <summary>"Skip this climb" in the menu, at midnight: Momiq is at the star and the last chime has struck.</summary>
        public void SkipToTheStar()
        {
            if (!CanSkip || star == null) return;
            StopAllCoroutines(); // also the end of a missed try
            if (Phase == FinalePhase.Waiting)
            {
                storyCall.Quiet();
                if (chase.StoryFirst != null) chase.StoryFirst.Quiet();
                Begin(atOnce: true);
            }
            time = LastChimeAt;
            Count = Chimes - 1;
            Strike();
            // His feet this far below its middle: the star touches him, as after a jump.
            momiq.Teleport(star.position + Vector3.down * StarAboveFeet, momiq.transform.rotation);
        }

        private void Say(StoryDialogue dialogue, int index)
        {
            StoryDialogue.Line line = dialogue.lines[index];
            StopTalking();
            if (string.IsNullOrWhiteSpace(line.text)) return;
            talking = StartCoroutine(ShowLine(line, dialogue.LineTime(line)));
        }

        private IEnumerator ShowLine(StoryDialogue.Line line, float seconds)
        {
            line.PlayVoice(voice, line.muffled ? murmurClip : chirpClip, tuning.voiceVolume);
            subtitles.Show(this, line.speaker, line.color, line.text);
            yield return new WaitForSeconds(seconds);
            subtitles.Hide(this);
            talking = null;
        }

        private void StopTalking()
        {
            if (talking != null) StopCoroutine(talking);
            talking = null;
            if (voice != null) voice.Stop();
            if (subtitles != null) subtitles.Hide(this);
        }

        // A big clock bell: a low strike with bell-like (not whole-number) overtones that ring out slowly.
        private static AudioClip MakePlaceholderChime()
        {
            const int rate = 44100;
            const float length = 4f, pitch = 196f;
            float[] ratio = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.74f, 4.1f };
            float[] loud = { 0.35f, 0.5f, 0.3f, 0.2f, 0.35f, 0.15f, 0.08f };
            float[] fade = { 0.7f, 1f, 1.2f, 1.6f, 2f, 3.2f, 5f };
            var data = new float[(int)(rate * length)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, sum = 0f;
                for (int k = 0; k < ratio.Length; k++) sum += loud[k] * Mathf.Sin(2f * Mathf.PI * pitch * ratio[k] * t) * Mathf.Exp(-fade[k] * t);
                data[i] = sum * Mathf.Min(1f, t * 500f) * Mathf.Min(1f, (length - t) * 4f) * 0.5f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderBell", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
