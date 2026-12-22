using System;
using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The beat of the 11 PM dance: drum, drum, clap, clap, clap, STOMP. It only keeps time and makes the
    /// sound; TreeShake listens to it. The StageClock switches this object on at 11 PM, but the song waits
    /// until the sad phone call is over.
    /// </summary>
    [DefaultExecutionOrder(-60)] // the beat first, then the branches (-50), then Momiq: all in the same frame
    public class DanceMusic : MonoBehaviour
    {
        [Tooltip("Drag Settings/DanceTuning here.")]
        [SerializeField] private DanceTuning tuning;
        [Tooltip("The phone call. The song waits for it to finish. Empty = don't wait.")]
        [SerializeField] private StoryCall storyCall;
        [Tooltip("The garland's button box: its automatic switching follows the beat while the song plays. Empty = it keeps its own time.")]
        [SerializeField] private GarlandButton garlandButton;
        [Tooltip("Plays the beat. 2D: the rhythm must be clear wherever Momiq is.")]
        [SerializeField] private AudioSource source;
        [Tooltip("Sounds. Empty = generated placeholders.")]
        [SerializeField] private AudioClip drumClip;
        [SerializeField] private AudioClip clapClip;
        [SerializeField] private AudioClip stompClip;

        private float songTime; // game time, so pausing (a memory card) pauses the song too
        private float quietTime;
        private int lastBeat;

        /// <summary>A clap before the stomp: 1 = the first one.</summary>
        public event Action<int> Clapped;
        public event Action Stomped;

        public bool Playing { get; private set; }
        /// <summary>Stomps so far (for tests and the F1 overlay).</summary>
        public int Stomps { get; private set; }
        public float TimeToStomp => Playing ? tuning.stompEvery - songTime % tuning.stompEvery : float.PositiveInfinity;
        public bool WaitingForCall => !Playing && CallPending;

        private float BeatLength => tuning.stompEvery / tuning.beatsPerStomp;
        private bool CallPending => storyCall != null && storyCall.isActiveAndEnabled && !storyCall.Finished;

        private void Awake()
        {
            if (tuning == null || source == null)
            {
                Debug.LogError("DanceMusic: fill in Tuning and Source.", this);
                enabled = false;
                return;
            }
            if (drumClip == null) drumClip = MakePlaceholder("PlaceholderDrum", 0.18f, 150f, 22f, 0.15f);
            if (clapClip == null) clapClip = MakePlaceholder("PlaceholderClap", 0.12f, 1100f, 45f, 0.85f);
            if (stompClip == null) stompClip = MakePlaceholder("PlaceholderStomp", 0.6f, 58f, 7f, 0.2f);
        }

        private void OnDisable()
        {
            Playing = false;
            if (garlandButton != null) garlandButton.FollowsMusic = false;
        }

        private void Update()
        {
            if (!Playing)
            {
                quietTime = CallPending ? 0f : quietTime + Time.deltaTime;
                if (quietTime >= tuning.startDelay) StartSong();
                return;
            }
            songTime += Time.deltaTime;
            int beat = Mathf.FloorToInt(songTime / BeatLength);
            while (lastBeat < beat) PlayBeat(++lastBeat);
        }

        private void StartSong()
        {
            Playing = true;
            songTime = 0f;
            lastBeat = 0;
            Stomps = 0;
            if (garlandButton != null) garlandButton.FollowsMusic = true;
            source.PlayOneShot(drumClip, tuning.drumVolume);
        }

        private void PlayBeat(int beat)
        {
            int inBar = beat % tuning.beatsPerStomp;
            int clap = inBar - (tuning.beatsPerStomp - tuning.claps) + 1;
            if (inBar == 0)
            {
                Stomps++;
                source.PlayOneShot(stompClip, tuning.stompVolume);
                Stomped?.Invoke();
                if (garlandButton != null && Stomps % tuning.garlandEveryStomps == 0) garlandButton.SwitchOnBeat();
            }
            else if (clap >= 1)
            {
                source.PlayOneShot(clapClip, tuning.clapVolume);
                Clapped?.Invoke(clap);
            }
            else source.PlayOneShot(drumClip, tuning.drumVolume);
        }

        // A hit: a tone that drops and dies away, mixed with noise. Low and long = a stomp on the floor,
        // short and noisy = a clap.
        private static AudioClip MakePlaceholder(string clipName, float length, float frequency, float decay, float noise)
        {
            const int sampleRate = 44100;
            const float attack = 0.002f; // a hard start without a click
            var data = new float[Mathf.CeilToInt(sampleRate * length)];
            var rng = new System.Random(23);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)sampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * frequency * (t - 0.6f * t * t));
                float hiss = (float)rng.NextDouble() * 2f - 1f;
                float fadeOut = Mathf.Clamp01((length - t) * 50f);
                data[i] = Mathf.Lerp(tone, hiss, noise) * Mathf.Exp(-t * decay) * Mathf.Min(1f, t / attack) * fadeOut * 0.9f;
            }
            AudioClip clip = AudioClip.Create(clipName, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
