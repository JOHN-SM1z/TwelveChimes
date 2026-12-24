using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.UI;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// A small waltz on an old music box, written for this game. It grows with the climb: alone at 7 PM, then a low string,
    /// soft chords and bells join in, hour by hour. While Momiq is frozen the tune stands still with him and goes on where
    /// it stopped: so in the silence the player hears Grandma's needles start again. It also steps back while she is about to
    /// look and while she looks, like the drum at 11 PM: her warning is a silence, and the tune must not fill it.
    /// From 11 PM the dance takes over. Behind the title it plays by itself, although every other sound stands still there.
    /// </summary>
    public class MusicBox : MonoBehaviour
    {
        [SerializeField] private RoomSoundTuning tuning;
        [SerializeField] private MomiqController momiq;
        [SerializeField] private GrandmaBehaviour grandma;
        [Tooltip("Her warning is a silence too: the chatter at the table stops.")]
        [SerializeField] private GuestBehaviour guest;
        [Tooltip("Optional: a single recorded note, the A above middle C (440 Hz). Empty = made from numbers.")]
        [SerializeField] private AudioClip note;

        // One number per beat, in piano keys (69 = A, 440 Hz). 0 = the note before rings on.
        private static readonly int[] Tune =
        {
            69, 72, 76,  74, 0, 72,  71, 72, 74,  76, 0, 0,  77, 76, 74,  72, 0, 71,  69, 71, 68,  69, 0, 0,
            76, 76, 77,  79, 0, 77,  76, 74, 72,  74, 0, 0,  72, 76, 74,  71, 0, 68,  69, 72, 71,  69, 0, 0,
        };
        // The chord of each bar: its lowest note, and the two above it.
        private static readonly int[,] Chords =
        {
            { 45, 60, 64 }, { 50, 57, 65 }, { 43, 59, 62 }, { 48, 60, 64 }, { 50, 57, 65 }, { 45, 60, 64 }, { 40, 56, 62 }, { 45, 60, 64 },
            { 48, 60, 67 }, { 43, 59, 65 }, { 45, 60, 64 }, { 50, 57, 65 }, { 45, 60, 64 }, { 40, 59, 62 }, { 40, 56, 62 }, { 45, 57, 64 },
        };
        private const int Voices = 12;

        private readonly AudioSource[] voices = new AudioSource[Voices];
        private AudioClip low;
        private int voice, beat;
        private float next, volume = 1f;
        private bool title;

        private void Start()
        {
            if (tuning == null || momiq == null || grandma == null || guest == null)
            {
                Debug.LogError("MusicBox: a field is empty.", this);
                enabled = false;
                return;
            }
            // A steel tooth: a clear tone, two crooked overtones that die quickly, and the click of the pin.
            if (note == null)
                note = SoundLab.Silence(2.4f).Tone(0f, 2.4f, 440f, 440f, 0.6f, 0.001f).Tone(0f, 1.1f, 1322f, 1322f, 0.16f, 0.001f).Tone(0f, 0.5f, 2794f, 2794f, 0.12f, 0.0005f).Tone(0f, 0.2f, 5210f, 5210f, 0.05f, 0.0005f)
                    .Noise(7, 0f, 0.012f, 2500f, 8000f, 0.05f, 0.0003f).ToClip("MusicBoxNote", 0.8f);
            low = SoundLab.Silence(2.6f).Tone(0f, 2.6f, 220f, 220f, 0.6f, 0.02f).Tone(0f, 1.6f, 440f, 440f, 0.2f, 0.015f).Tone(0f, 0.8f, 660f, 660f, 0.07f, 0.01f).ToClip("LowString", 0.8f);
            for (int i = 0; i < Voices; i++)
            {
                voices[i] = gameObject.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }
            next = 6f;
        }

        private void Update()
        {
            if (title != TitleScene.Showing) TurnTitle();
            if (title) { PlayTitle(); return; }
            int hour = StageClock.Instance != null ? StageClock.Instance.StageIndex : 0;
            // At the very end the whole tune comes back.
            bool late = hour >= tuning.silentFrom, ending = late && Cutscene.Playing, over = late && !ending;
            // Frozen: the notes that still ring are held down softly, and no new one comes.
            bool warned = grandma.Phase == GrandmaPhase.GlanceWarning || grandma.Phase == GrandmaPhase.Looking
                || (guest.isActiveAndEnabled && guest.Phase is GuestPhase.GlanceWarning or GuestPhase.Looking);
            float want = over ? 0f : momiq.IsFrozen || (warned && !ending) ? tuning.hushedMusic : 1f;
            volume = Mathf.MoveTowards(volume, want, Time.deltaTime * tuning.hushSpeed);
            foreach (AudioSource v in voices) v.volume = tuning.musicVolume * volume;
            if (over || momiq.IsFrozen) return;
            next -= Time.deltaTime;
            if (next > 0f) return;
            next += 60f / tuning.tempo;
            PlayBeat(ending ? tuning.bellsFrom : hour);
        }

        private void TurnTitle()
        {
            title = TitleScene.Showing;
            beat = 0;
            next = title ? 1.5f : 6f;
            foreach (AudioSource v in voices) v.ignoreListenerPause = title;
        }

        private void PlayTitle()
        {
            bool memory = MemoryCardUI.IsOpen; // seen again from the album: it has its own sound
            volume = Mathf.MoveTowards(volume, memory ? 0f : 1f, Time.unscaledDeltaTime * tuning.hushSpeed);
            foreach (AudioSource v in voices) v.volume = tuning.musicVolume * volume;
            if (memory) return;
            next -= Mathf.Min(Time.unscaledDeltaTime, 0.1f); // a long hitch while loading must not swallow notes
            if (next > 0f) return;
            next += 60f / tuning.tempo;
            PlayBeat(tuning.chordsFrom);
        }

        private void PlayBeat(int hour)
        {
            int bar = beat / 3, third = beat % 3, key = Tune[beat];
            if (key > 0)
            {
                Strike(note, key - 69, 1f);
                if (hour >= tuning.bellsFrom && third == 0) Strike(note, key - 57, 0.28f);
            }
            if (hour >= tuning.lowFrom && third == 0) Strike(low, Chords[bar, 0] - 57, 0.8f);
            if (hour >= tuning.chordsFrom && third > 0)
            {
                Strike(note, Chords[bar, 1] - 69, 0.3f);
                Strike(note, Chords[bar, 2] - 69, 0.3f);
            }
            beat = (beat + 1) % Tune.Length;
            if (beat == 0) next += tuning.restBetween;
        }

        private void Strike(AudioClip clip, int steps, float loud)
        {
            AudioSource v = voices[voice];
            voice = (voice + 1) % Voices;
            v.pitch = Mathf.Pow(2f, steps / 12f);
            v.clip = clip;
            v.Stop();
            v.PlayOneShot(clip, loud * Random.Range(0.85f, 1f));
        }
    }
}
