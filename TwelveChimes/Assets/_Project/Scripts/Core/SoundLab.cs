using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Makes sounds from numbers: noise, tones and filters. Every sound in the game can come from here until somebody
    /// records a real one, so nothing has to be downloaded. The same seed always gives the same sound.
    /// </summary>
    public static class SoundLab
    {
        public const int Rate = 44100;

        public static float[] Silence(float seconds) => new float[Mathf.Max(1, Mathf.RoundToInt(seconds * Rate))];

        /// <summary>Adds a burst of noise between two pitches (Hz) that starts at <paramref name="at"/> and dies away.</summary>
        public static float[] Noise(this float[] s, int seed, float at, float seconds, float low, float high, float volume, float attack = 0.002f)
        {
            var random = new System.Random(seed);
            int from = Mathf.RoundToInt(at * Rate), n = Mathf.RoundToInt(seconds * Rate);
            // Two passes of each filter: one alone lets too much through beside the band.
            float lp1 = 0f, lp2 = 0f, hp1 = 0f, hp2 = 0f;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * high / Rate), b = 1f - Mathf.Exp(-2f * Mathf.PI * low / Rate);
            float loud = Mathf.Sqrt(Rate * 0.5f / Mathf.Max(high - low, 50f)); // a narrow band would be much quieter
            for (int i = 0; i < n && from + i < s.Length; i++)
            {
                float x = (float)(random.NextDouble() * 2.0 - 1.0);
                lp1 += a * (x - lp1);
                lp2 += a * (lp1 - lp2);
                hp1 += b * (lp2 - hp1);
                float band = lp2 - hp1;
                hp2 += b * (band - hp2);
                s[from + i] += (band - hp2) * loud * volume * Envelope(i / (float)Rate, seconds, attack);
            }
            return s;
        }

        /// <summary>Adds a tone that slides from one pitch to another (Hz) and dies away.</summary>
        public static float[] Tone(this float[] s, float at, float seconds, float fromHz, float toHz, float volume, float attack = 0.002f)
        {
            int from = Mathf.RoundToInt(at * Rate), n = Mathf.RoundToInt(seconds * Rate);
            double phase = 0;
            for (int i = 0; i < n && from + i < s.Length; i++)
            {
                float t = i / (float)n;
                phase += 2.0 * Mathf.PI * Mathf.Lerp(fromHz, toHz, t) / Rate;
                s[from + i] += Mathf.Sin((float)phase) * volume * Envelope(i / (float)Rate, seconds, attack);
            }
            return s;
        }

        /// <summary>Adds noise between two pitches (Hz) that goes on and on, slowly louder and softer.</summary>
        public static float[] Steady(this float[] s, int seed, float low, float high, float volume, int waves = 1)
        {
            var random = new System.Random(seed);
            float lp1 = 0f, lp2 = 0f, hp1 = 0f, hp2 = 0f, a = 1f - Mathf.Exp(-2f * Mathf.PI * high / Rate), b = 1f - Mathf.Exp(-2f * Mathf.PI * low / Rate);
            float loud = Mathf.Sqrt(Rate * 0.5f / Mathf.Max(high - low, 50f));
            for (int i = 0; i < s.Length; i++)
            {
                float x = (float)(random.NextDouble() * 2.0 - 1.0);
                lp1 += a * (x - lp1);
                lp2 += a * (lp1 - lp2);
                hp1 += b * (lp2 - hp1);
                float band = lp2 - hp1;
                hp2 += b * (band - hp2);
                s[i] += (band - hp2) * loud * volume * (1f - 0.35f * Mathf.Cos(i / (float)s.Length * Mathf.PI * 2f * waves + seed));
            }
            return s;
        }

        /// <summary>Adds a tone that never dies away.</summary>
        public static float[] Drone(this float[] s, float hz, float volume)
        {
            for (int i = 0; i < s.Length; i++) s[i] += Mathf.Sin((float)(2.0 * System.Math.PI * hz * i / Rate % (2.0 * System.Math.PI))) * volume;
            return s;
        }

        /// <summary>Adds many tiny clicks (crackling needles, crinkling foil).</summary>
        public static float[] Grains(this float[] s, int seed, float at, float seconds, int count, float low, float high, float volume)
        {
            var random = new System.Random(seed);
            for (int g = 0; g < count; g++)
            {
                float t = at + (float)System.Math.Pow(random.NextDouble(), 1.5) * seconds;
                float v = volume * (0.3f + 0.7f * (float)random.NextDouble());
                s.Noise(seed * 31 + g, t, 0.004f + 0.01f * (float)random.NextDouble(), low, high, v, 0.0005f);
            }
            return s;
        }

        /// <summary>Cuts off the last part and blends it into the start, so the sound can go round and round without a click.</summary>
        public static float[] Round(this float[] s, float overlap)
        {
            int over = Mathf.Clamp(Mathf.RoundToInt(overlap * Rate), 1, s.Length / 2);
            var round = new float[s.Length - over];
            System.Array.Copy(s, round, round.Length);
            for (int i = 0; i < over; i++)
            {
                float t = i / (float)over;
                round[i] = s[i] * Mathf.Sqrt(t) + s[round.Length + i] * Mathf.Sqrt(1f - t);
            }
            return round;
        }

        /// <summary>Loudest point to <paramref name="peak"/>, and a clean start and end.</summary>
        public static AudioClip ToClip(this float[] s, string name, float peak = 0.8f, bool loop = false)
        {
            float max = 1e-5f;
            foreach (float x in s) max = Mathf.Max(max, Mathf.Abs(x));
            int fade = loop ? 0 : Mathf.Min(s.Length / 4, 200);
            for (int i = 0; i < s.Length; i++) s[i] *= peak / max * (fade == 0 ? 1f : Mathf.Clamp01((s.Length - 1 - i) / (float)fade));
            var clip = AudioClip.Create(name, s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        private static float Envelope(float t, float seconds, float attack)
        {
            float rise = attack > 0f ? Mathf.Clamp01(t / attack) : 1f;
            return rise * Mathf.Exp(-5f * t / seconds);
        }
    }
}
