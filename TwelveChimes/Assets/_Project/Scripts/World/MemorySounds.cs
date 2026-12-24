using System.Collections.Generic;
using System.Threading.Tasks;
using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// What each memory sounds like: a quiet sound that goes on under the photograph (a ticking clock, the northern wind) and a
    /// single one for one of its lines (the neighbours knock, the red ball bounces). Made from numbers like all sounds here; a
    /// recording in the memory's Ambience slot is played instead of the quiet one.
    /// </summary>
    public static class MemorySounds
    {
        private const float BedSeconds = 12f, Overlap = 0.4f; // the start is blended with what comes after the end, so nothing single may sound there

        private static readonly Dictionary<int, AudioClip> beds = new Dictionary<int, AudioClip>();
        private static readonly Dictionary<int, AudioClip> moments = new Dictionary<int, AudioClip>();
        private static readonly Dictionary<int, Task<(float[], float[])>> making = new Dictionary<int, Task<(float[], float[])>>();

        // The project may start Play mode without reloading the code: clips from the last game would be gone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() { beds.Clear(); moments.Clear(); making.Clear(); }

        /// <summary>The line (0 = the first) that brings the single sound of that year.</summary>
        public static int MomentLine(int year) => year switch
        {
            1968 => 2, 1972 => 2, 1979 => 2, 1980 => 0, 1986 => 2, 1992 => 1, 1997 => 0, 2000 => 2, 2008 => 0, 2018 => 2, 2021 => 0, 2025 => 4, _ => -1,
        };

        /// <summary>Starts making both sounds beside the game: they need about a tenth of a second, and the picture must not wait.</summary>
        public static void Prepare(int year)
        {
            if (!beds.ContainsKey(year) && !making.ContainsKey(year)) making[year] = Task.Run(() => (MakeBed(year), MakeMoment(year)));
        }

        public static AudioClip Bed(int year) { Finish(year); return beds[year]; }
        public static AudioClip Moment(int year) { Finish(year); return moments[year]; }

        private static void Finish(int year)
        {
            if (beds.TryGetValue(year, out AudioClip clip) && clip != null) return;
            beds.Remove(year);
            Prepare(year);
            (float[] bed, float[] moment) = making[year].Result;
            making.Remove(year);
            beds[year] = bed.ToClip("Memory_" + year, BedPeak(year), true);
            moments[year] = moment.ToClip("MemoryMoment_" + year, 0.6f);
        }

        // Sounds that go on without a pause seem louder than single ones: these peaks make all twelve about equally loud.
        private static float BedPeak(int year) => year switch
        {
            1972 or 1997 => 0.5f, 1968 or 1980 or 1992 or 2008 => 0.38f, 1979 or 2021 => 0.28f, 1986 or 2018 => 0.22f, 2000 => 0.14f, 2025 => 0.45f, _ => 0.1f,
        };

        private static float[] MakeBed(int year)
        {
            float[] s = SoundLab.Silence(BedSeconds + Overlap);
            switch (year)
            {
                case 1968: Record(s, year); break;
                case 1972: Clock(s, 1f, 1f); break;
                case 1979: Wind(s, year, 1f); break;
                case 1980: Table(s, year, 1f); break;
                case 1986: Lullaby(s); break;
                case 1992: Table(s, year, 0.8f); break;
                case 1997: Clock(s, 1f, 0.8f); break;
                case 2000: s.Steady(year, 90f, 400f, 0.1f); break; // the fridge, see below
                case 2008: Table(s, year, 0.8f); break;
                case 2018: Lullaby(s); break;
                case 2021: Wind(s, year, 0.7f); break;
                case 2025: // fireworks, streets away
                    s.Steady(year, 60f, 300f, 0.06f);
                    for (int i = 0; i < 13; i++) s.Noise(year + i, 0.5f + i * 0.83f + i % 3 * 0.17f, 0.5f, 60f, 420f, 0.5f + 0.4f * (i % 2), 0.004f);
                    break;
                default: s.Steady(year, 80f, 500f, 0.1f); break;
            }
            s = s.Round(Overlap);
            if (year == 2000) s.Drone(50f, 0.5f).Drone(100f, 0.35f).Drone(150f, 0.1f); // these fit the length exactly
            return s;
        }

        private static float[] MakeMoment(int year)
        {
            float[] s = SoundLab.Silence(2.2f);
            switch (year)
            {
                case 1968: Glass(s, 0.05f, 2100f, 0.8f); Glass(s, 0.38f, 2650f, 0.5f); break; // the glass pine cone
                case 1972: for (int i = 0; i < 4; i++) Knock(s, year + i, 0.05f + i * 0.24f + (i == 3 ? 0.12f : 0f), 1f); break; // the neighbours
                case 1979: // the helmet
                    s.Noise(year, 0.02f, 0.09f, 2500f, 9000f, 1f, 0.0005f).Grains(year, 0.04f, 0.5f, 26, 2500f, 9000f, 0.6f);
                    Glass(s, 0.03f, 1750f, 0.4f);
                    break;
                case 1980: for (int i = 0; i < 5; i++) Glass(s, 0.04f + i * 0.19f + i % 2 * 0.06f, 1700f + i * 230f, 0.75f - i * 0.08f); break; // to everyone
                case 1986: Coo(s, 0.05f, 1f); Coo(s, 0.85f, 0.9f); break;
                case 1992: for (int i = 0; i < 4; i++) Plate(s, year + i, 0.05f + i * 0.42f); break;
                case 1997: // the red ball
                    float at = 0.04f, gap = 0.42f;
                    for (int i = 0; i < 9; i++, at += gap, gap *= 0.72f) s.Tone(at, 0.12f, 410f, 240f, 0.9f * Mathf.Pow(0.8f, i)).Noise(year + i, at, 0.02f, 700f, 3500f, 0.35f * Mathf.Pow(0.8f, i), 0.0005f);
                    break;
                case 2000: foreach (float hz in new[] { 1f, 2.01f, 2.76f, 4.1f }) s.Tone(0.03f, 2f / Mathf.Sqrt(hz), 523f * hz, 523f * hz, 0.6f / hz); break; // twelve o'clock
                case 2008: // the bauble slips off its branch, hangs, and turns
                    s.Grains(year, 0.02f, 0.25f, 14, 1500f, 6000f, 0.35f);
                    Glass(s, 0.3f, 1900f, 0.8f); Glass(s, 0.62f, 1900f, 0.35f); Glass(s, 0.86f, 1900f, 0.18f);
                    break;
                case 2018: Coo(s, 0.05f, 1.25f); Coo(s, 0.6f, 1.4f); Coo(s, 1.2f, 1.15f); break;
                case 2021: // the door, and two boots that stamp the snow off
                    for (int i = 0; i < 26; i++) s.Tone(0.05f + i * 0.024f, 0.03f, 190f + i * 7f, 205f + i * 7f, 0.22f + 0.1f * Mathf.Sin(i * 1.3f));
                    for (int i = 0; i < 2; i++) { Knock(s, year + i, 1f + i * 0.4f, 0.55f); s.Noise(year + 9 + i, 1.01f + i * 0.4f, 0.2f, 900f, 4200f, 0.4f); }
                    break;
                case 2025: // the star
                    float[] notes = { 1568f, 1975.5f, 2349.3f, 3136f };
                    for (int i = 0; i < notes.Length; i++) s.Tone(0.05f + i * 0.13f, 1.5f, notes[i], notes[i], 0.35f, 0.02f).Tone(0.06f + i * 0.13f, 1.5f, notes[i] * 1.004f, notes[i] * 1.004f, 0.3f, 0.03f);
                    break;
            }
            return s;
        }

        // ---------------- The things that sound ----------------

        private static void Clock(float[] s, float perSecond, float volume)
        {
            for (int i = 0; i < BedSeconds * perSecond; i++)
            {
                float at = (i + 0.5f) / perSecond, hz = i % 2 == 0 ? 2900f : 2350f; // tick, tock
                s.Noise(40 + i % 2, at, 0.02f, 1800f, 6500f, volume, 0.0004f).Tone(at, 0.045f, hz, hz * 0.97f, volume * 0.35f, 0.0005f);
            }
        }

        // The northern wind: two bands of noise that swell one after the other.
        private static void Wind(float[] s, int seed, float volume) => s.Steady(seed, 180f, 520f, volume).Steady(seed + 1, 500f, 900f, volume * 0.35f, 2).Steady(seed + 2, 60f, 160f, volume * 0.5f);

        // The crackle of a record, and the end of a slow song far away.
        private static void Record(float[] s, int seed)
        {
            s.Steady(seed, 1500f, 6000f, 0.05f).Grains(seed, 0.05f, BedSeconds, 120, 1200f, 7000f, 0.35f);
            float[] tune = { 392f, 493.9f, 587.3f, 523.3f, 493.9f, 440f, 392f, 293.7f, 329.6f, 392f, 440f, 493.9f, 440f, 370f, 392f };
            for (int i = 0; i < tune.Length; i++) s.Tone(0.5f + i * 0.72f, 0.95f, tune[i], tune[i], 0.28f, 0.03f).Tone(0.5f + i * 0.72f, 0.7f, tune[i] * 2f, tune[i] * 2f, 0.07f, 0.03f);
        }

        private static void Lullaby(float[] s)
        {
            float[] tune = { 659.3f, 784f, 659.3f, 523.3f, 587.3f, 493.9f, 523.3f, 392f, 440f, 523.3f, 659.3f, 587.3f, 493.9f, 587.3f, 523.3f };
            for (int i = 0; i < tune.Length; i++) s.Tone(0.5f + i * 0.72f, 1.1f, tune[i], tune[i], 0.5f, 0.004f).Tone(0.5f + i * 0.72f, 0.5f, tune[i] * 3f, tune[i] * 3f, 0.12f, 0.002f);
        }

        // A laid table: spoons, bowls and a murmur of voices without words.
        private static void Table(float[] s, int seed, float volume)
        {
            s.Steady(seed, 160f, 480f, 0.16f * volume, 3).Steady(seed + 1, 500f, 1100f, 0.06f * volume, 4);
            var random = new System.Random(seed);
            for (int i = 0; i < 16; i++) Glass(s, 0.5f + (float)random.NextDouble() * (BedSeconds - 1f), 1500f + 1700f * (float)random.NextDouble(), volume * (0.1f + 0.2f * (float)random.NextDouble()));
        }

        private static void Glass(float[] s, float at, float hz, float volume)
        {
            foreach (var (times, loud) in new[] { (1f, 0.6f), (2.32f, 0.3f), (4.25f, 0.13f) }) s.Tone(at, 0.9f / Mathf.Sqrt(times), hz * times, hz * times, volume * loud, 0.0008f);
        }

        private static void Knock(float[] s, int seed, float at, float volume) => s.Tone(at, 0.11f, 190f, 120f, volume, 0.001f).Noise(seed, at, 0.05f, 300f, 1800f, volume * 0.5f, 0.0006f);

        private static void Plate(float[] s, int seed, float at)
        {
            s.Noise(seed, at, 0.04f, 500f, 2600f, 0.5f, 0.0006f);
            Glass(s, at, 880f + seed % 4 * 130f, 0.5f);
        }

        // A baby that has something to say.
        private static void Coo(float[] s, float at, float high)
        {
            float hz = 390f * high;
            s.Tone(at, 0.34f, hz, hz * 1.35f, 0.7f, 0.06f).Tone(at, 0.3f, hz * 2f, hz * 2.7f, 0.22f, 0.06f).Tone(at + 0.2f, 0.42f, hz * 1.35f, hz * 1.02f, 0.6f, 0.05f).Tone(at + 0.2f, 0.36f, hz * 2.7f, hz * 2.04f, 0.18f, 0.05f);
        }
    }
}
