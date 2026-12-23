using System;
using TwelveChimes.Core;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The beat of the 11 PM dance: drum, drum, clap, clap, clap, STOMP. It only keeps time and makes the
    /// sound; TreeShake, the dancers and Grandma listen to it. The StageClock switches this object on at
    /// 11 PM, but the song waits until the sad phone call is over. The claps and stomps belong to the
    /// dancers: until they dance there is only the drum.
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
        [Tooltip("The dancers. Claps and stomps only come while they dance. Empty = always.")]
        [SerializeField] private DanceRing ring;
        [Tooltip("Plays the beat. 2D: the rhythm must be clear wherever Momiq is.")]
        [SerializeField] private AudioSource source;
        [Tooltip("Sounds. Empty = generated placeholders.")]
        [SerializeField] private AudioClip drumClip;
        [SerializeField] private AudioClip clapClip;
        [SerializeField] private AudioClip stompClip;

        private float songTime; // game time, so pausing (a memory card) pauses the song too
        private float quietTime;
        private int lastBeat;
        private int clapsThisBar, bars;
        private float hushedUntil;

        /// <summary>A clap before the stomp: 1 = the first one.</summary>
        public event Action<int> Clapped;
        public event Action Stomped;

        public bool Playing { get; private set; }
        /// <summary>Stomps so far (for tests and the F1 overlay).</summary>
        public int Stomps { get; private set; }
        public bool StompsOn => Playing && (ring == null || ring.Dancing);
        public float TimeToStomp => StompsOn ? tuning.stompEvery - songTime % tuning.stompEvery : float.PositiveInfinity;
        public bool WaitingForCall => !Playing && CallPending;

        public float BeatLength => tuning.stompEvery / tuning.beatsPerStomp;
        /// <summary>Beats since the song began, with fractions: 4.5 = halfway between the 4th and the 5th beat.</summary>
        public float Beat => Playing ? songTime / BeatLength : 0f;
        /// <summary>0 = no claps yet in this bar, 1 = all of them: the stomp comes next.</summary>
        public float ClapProgress => clapsThisBar / (float)tuning.claps;
        public bool LandsOnStomp => clapsThisBar == tuning.claps;
        public bool Hushed => Time.time < hushedUntil;
        /// <summary>A quieter drum for the next seconds: someone is about to look, and the player must hear it.</summary>
        public void Hush(float seconds) => hushedUntil = Mathf.Max(hushedUntil, Time.time + seconds);

        /// <summary>The song is over for good (11:59 PM: only the chimes ring).</summary>
        public void Stop() => enabled = false;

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
            if (clapClip == null) clapClip = MakePlaceholder("PlaceholderClap", 0.12f, 700f, 40f, 0.4f); // duller than Grandma's dry claps, so hers stay clear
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
            Stomps = clapsThisBar = bars = 0;
            if (garlandButton != null) garlandButton.FollowsMusic = true;
            Drum();
        }

        private void Drum() => source.PlayOneShot(drumClip, tuning.drumVolume * (Hushed ? tuning.hushedDrum : 1f));

        private void PlayBeat(int beat)
        {
            int inBar = beat % tuning.beatsPerStomp;
            int clap = inBar - (tuning.beatsPerStomp - tuning.claps) + 1;
            if (inBar == 0)
            {
                bars++;
                // Only after all its claps: a stomp never comes without its full warning.
                bool stomp = LandsOnStomp;
                clapsThisBar = 0;
                if (stomp)
                {
                    Stomps++;
                    source.PlayOneShot(stompClip, tuning.stompVolume);
                    Stomped?.Invoke();
                }
                else Drum();
                // Counted in bars, so the lights keep changing while nobody dances.
                if (garlandButton != null && bars % tuning.garlandEveryStomps == 0) garlandButton.SwitchOnBeat();
            }
            else if (clap >= 1 && clap == clapsThisBar + 1 && StompsOn)
            {
                clapsThisBar++;
                source.PlayOneShot(clapClip, tuning.clapVolume);
                Clapped?.Invoke(clap);
            }
            else Drum();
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
