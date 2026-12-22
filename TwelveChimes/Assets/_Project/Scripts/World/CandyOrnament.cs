using System.Collections.Generic;
using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// A candy ornament hanging on a thread. Momiq knocks it down with Grab while standing next
    /// to it. It falls, crashes on the floor, and the crash (GameEvents.OnLoudNoise) sends Mosh
    /// running to it, but also makes every person look at the tree at once: knock it, then freeze.
    /// One use: it stays on the floor.
    /// </summary>
    public class CandyOrnament : MonoBehaviour
    {
        [Tooltip("Drag Settings/CandyTuning here.")]
        [SerializeField] private CandyTuning tuning;
        [Tooltip("The candy itself (falls when knocked).")]
        [SerializeField] private Transform candy;
        [Tooltip("The thread it hangs on (hidden when knocked).")]
        [SerializeField] private GameObject thread;
        [Tooltip("Plays the crash. Optional.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("The crash sound. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip crashClip;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private static readonly List<CandyOrnament> all = new List<CandyOrnament>();
        public static IReadOnlyList<CandyOrnament> All => all;

        public bool Knocked { get; private set; }
        public bool Landed { get; private set; }
        public Vector3 LandPoint { get; private set; }
        /// <summary>Is Momiq close enough that Grab knocks this candy down?</summary>
        public bool InReach { get; private set; }

        private Vector3 velocity, spinAxis, baseScale, fallFrom;
        private Renderer[] renderers;
        private Transform homeParent;
        private Vector3 homePosition, homeVoice;
        private Quaternion homeRotation;

        private void Awake()
        {
            if (tuning == null || candy == null)
            {
                Debug.LogError("CandyOrnament: fill in Tuning and Candy.", this);
                enabled = false;
                return;
            }
            baseScale = candy.localScale;
            homeParent = candy.parent;
            homePosition = candy.localPosition;
            homeRotation = candy.localRotation;
            if (voice != null) homeVoice = voice.transform.position;
            renderers = candy.GetComponentsInChildren<Renderer>();
            if (crashClip == null) crashClip = MakePlaceholderCrash();
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        /// <summary>
        /// Knocks down the nearest hanging candy within reach of <paramref name="bodyCenter"/>.
        /// Returns false if none is in reach. Called by MomiqController when Grab is pressed.
        /// </summary>
        public static bool TryKnockNear(Vector3 bodyCenter)
        {
            CandyOrnament best = null;
            float bestDistance = float.MaxValue;
            foreach (CandyOrnament c in all)
            {
                if (c.Knocked || !c.enabled) continue;
                float d = Vector3.Distance(bodyCenter, c.candy.position);
                if (d <= c.tuning.knockReach && d < bestDistance) { best = c; bestDistance = d; }
            }
            if (best == null) return false;
            best.Knock(bodyCenter);
            return true;
        }

        private void Knock(Vector3 from)
        {
            Knocked = true;
            InReach = false;
            fallFrom = candy.position;
            candy.localScale = baseScale;
            candy.SetParent(null, true); // free of the (bending) branch
            if (thread != null) thread.SetActive(false);
            Vector3 away = candy.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = candy.forward;
            velocity = away.normalized * tuning.knockSpeed + Vector3.up * tuning.knockHop;
            spinAxis = Vector3.Cross(Vector3.up, away).normalized;
        }

        /// <summary>Back on its thread, as if it had never been knocked down (the chase starts again).</summary>
        public void HangAgain()
        {
            if (!Knocked) return;
            Knocked = Landed = false;
            if (voice != null) voice.transform.position = homeVoice; // first: the crash moved it to the floor, and the thread may hang on it
            candy.SetParent(homeParent, false);
            candy.localPosition = homePosition;
            candy.localRotation = homeRotation;
            candy.localScale = baseScale;
            if (thread != null) thread.SetActive(true);
        }

        private void Update()
        {
            if (!Knocked)
            {
                InReach = momiq != null && Vector3.Distance(momiq.transform.position + Vector3.up * MomiqMiddle, candy.position) <= tuning.knockReach;
                float pulse = InReach ? 1f + tuning.pulseAmount * (0.5f + 0.5f * Mathf.Sin(Time.time * tuning.pulseRate * Mathf.PI * 2f)) : 1f;
                candy.localScale = baseScale * pulse;
                return;
            }
            if (Landed) return;

            float dt = Time.deltaTime;
            velocity.y -= tuning.fallGravity * dt;
            Vector3 step = velocity * dt;
            float half = HalfHeight();
            // Land on the first floor or furniture top below (checked along this frame's fall).
            if (velocity.y < 0f && Physics.Raycast(candy.position, Vector3.down, out RaycastHit hit,
                    half - step.y + 0.01f, tuning.landingLayers, QueryTriggerInteraction.Ignore))
            {
                Land(hit.point, half);
                return;
            }
            candy.position += step;
            candy.Rotate(spinAxis, tuning.spinSpeed * dt, Space.World);
        }

        private void Land(Vector3 ground, float half)
        {
            Landed = true;
            // Comes to rest lying on its side.
            candy.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(candy.forward, Vector3.up).sqrMagnitude > 1e-4f
                ? Vector3.ProjectOnPlane(candy.forward, Vector3.up) : Vector3.forward, Vector3.up);
            candy.position = ground;
            candy.position += Vector3.up * (candy.position.y - Bottom());
            LandPoint = ground;
            if (voice != null)
            {
                voice.transform.position = ground;
                voice.PlayOneShot(crashClip, tuning.crashVolume);
            }
            GameEvents.RaiseLoudNoise(ground, fallFrom);
        }

        private const float MomiqMiddle = 0.9f;

        private float HalfHeight()
        {
            return candy.position.y - Bottom();
        }

        private float Bottom()
        {
            float bottom = float.MaxValue;
            foreach (Renderer r in renderers) bottom = Mathf.Min(bottom, r.bounds.min.y);
            return renderers.Length == 0 ? candy.position.y : bottom;
        }

        // ---------------- Placeholder sound ----------------
        // Generated so the prototype needs no sound files. Drag a real recording into Crash Clip later.

        private const int SampleRate = 44100;
        private const float CrashLength = 0.6f;

        // A glassy clatter: a few bright ringing tones over a short burst of noise.
        private static AudioClip MakePlaceholderCrash()
        {
            int samples = Mathf.CeilToInt(SampleRate * CrashLength);
            var data = new float[samples];
            var rng = new System.Random(1968);
            float[] tones = { 2350f, 3170f, 4410f, 5230f };
            for (int i = 0; i < samples; i++)
            {
                float time = i / (float)SampleRate;
                float ring = 0f;
                for (int k = 0; k < tones.Length; k++) ring += Mathf.Sin(2f * Mathf.PI * tones[k] * time) * Mathf.Exp(-time * (6f + 3f * k));
                float noise = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-time * 25f);
                data[i] = (ring * 0.18f + noise * 0.5f) * 0.9f;
            }
            AudioClip clip = AudioClip.Create("PlaceholderCandyCrash", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
