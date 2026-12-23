using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The room's own voice: a quiet hum, wind and snow at the window, now and then a creak of the tree. All made from
    /// numbers when the game starts; put recordings into the fields to use real ones.
    /// </summary>
    public class RoomSound : MonoBehaviour
    {
        [SerializeField] private RoomSoundTuning tuning;
        [Tooltip("Plays the hum everywhere.")]
        [SerializeField] private AudioSource room;
        [Tooltip("Stands at the window.")]
        [SerializeField] private AudioSource window;
        [Tooltip("Creaks somewhere on the trunk near Momiq.")]
        [SerializeField] private AudioSource tree;
        [SerializeField] private Transform momiq;
        [Tooltip("Optional recordings. Empty = made from numbers.")]
        [SerializeField] private AudioClip hum, wind, creak;

        private float gust, gustUntil, nextGust, nextCreak;

        private void Start()
        {
            if (tuning == null || room == null || window == null || tree == null)
            {
                Debug.LogError("RoomSound: a field is empty.", this);
                enabled = false;
                return;
            }
            if (hum == null) hum = Loop("Hum", 6f, s =>
            {
                s.Steady(1, 40f, 170f, 0.5f);
                for (int i = 1; i <= 3; i++) s.Drone(50f * i, 0.11f / i);
            }, 0.5f);
            if (wind == null) wind = Loop("Wind", 9f, s => { s.Steady(2, 180f, 700f, 0.6f, 2); s.Steady(3, 2200f, 5200f, 0.12f, 3); }, 0.7f);
            if (creak == null) creak = Creak();
            Play(room, hum, tuning.humVolume);
            window.minDistance = tuning.windNear;
            window.maxDistance = tuning.windFar;
            Play(window, wind, 0f);
            nextGust = Time.time + 4f;
            nextCreak = Time.time + Random.Range(tuning.creakEvery.x, tuning.creakEvery.y);
        }

        private void Update()
        {
            if (Time.time > nextGust)
            {
                gustUntil = Time.time + Random.Range(2f, 4.5f);
                nextGust = gustUntil + Random.Range(tuning.gustEvery.x, tuning.gustEvery.y);
            }
            gust = Mathf.MoveTowards(gust, Time.time < gustUntil ? 1f : 0f, Time.deltaTime * 0.5f);
            window.volume = tuning.windVolume * Mathf.Lerp(0.45f, 1f, gust);
            window.pitch = Mathf.Lerp(0.92f, 1.1f, gust);
            if (Time.time < nextCreak || momiq == null) return;
            nextCreak = Time.time + Random.Range(tuning.creakEvery.x, tuning.creakEvery.y);
            tree.transform.position = new Vector3(0f, momiq.position.y + Random.Range(-14f, 14f), 0f);
            tree.pitch = Random.Range(0.75f, 1.15f);
            tree.PlayOneShot(creak, tuning.creakVolume);
        }

        private static void Play(AudioSource source, AudioClip clip, float volume)
        {
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.Play();
        }

        // Longer than it plays, and the extra end laid over the start, so nobody hears where it begins again.
        private static AudioClip Loop(string name, float seconds, System.Action<float[]> fill, float peak)
        {
            const float overlap = 1f;
            float[] s = SoundLab.Silence(seconds + overlap);
            fill(s);
            int n = Mathf.RoundToInt(seconds * SoundLab.Rate), over = s.Length - n;
            var round = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i < over ? i / (float)over : 1f;
                round[i] = i < over ? s[i] * Mathf.Sqrt(t) + s[n + i] * Mathf.Sqrt(1f - t) : s[i];
            }
            return round.ToClip(name, peak, true);
        }

        // Wood that gives way in small steps: a row of quick knocks, each ringing in the same dull tone.
        private static AudioClip Creak()
        {
            float[] s = SoundLab.Silence(0.9f);
            var random = new System.Random(5);
            float at = 0.02f, gap = 0.055f;
            for (int i = 0; i < 22 && at < 0.75f; i++)
            {
                float loud = Mathf.Sin(Mathf.PI * i / 22f) * (0.6f + 0.4f * (float)random.NextDouble());
                s.Noise(50 + i, at, 0.03f, 250f, 900f, loud, 0.001f);
                s.Tone(at, 0.05f, 310f + i * 4f, 290f + i * 4f, loud * 0.5f, 0.001f);
                gap *= 0.95f;
                at += gap * (0.8f + 0.4f * (float)random.NextDouble());
            }
            return s.ToClip("Creak", 0.7f);
        }
    }
}
