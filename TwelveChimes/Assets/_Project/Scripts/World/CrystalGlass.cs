using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// One of Grandma's crystal glasses in the cabinet (Phase 8). Momiq can't walk through it. Touching it makes it rock and
    /// ring, and everyone in the room looks at it: bump one, then freeze. Mosh doesn't come running and the dance goes on
    /// (GameEvents.OnEveryoneLooks, not OnLoudNoise): it is a "ting", not a crash.
    /// It rings once per touch. Momiq has to step away from it before it can ring again.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public class CrystalGlass : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here (the Crystal glasses numbers).")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("The part you see. It rocks; the collider stays where it is.")]
        [SerializeField] private Transform body;
        [Tooltip("Plays the ring. All glasses can share one: it moves to the glass that rings.")]
        [SerializeField] private AudioSource voice;
        [Tooltip("The ring. Empty = a generated placeholder.")]
        [SerializeField] private AudioClip ringClip;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private static AudioClip placeholderRing;

        private CapsuleCollider capsule;
        private CharacterController momiqBody;
        private Quaternion restRotation;
        private Vector3 rockAxis;
        private float rangAt = float.NegativeInfinity;
        private bool touching;

        private float Radius => capsule.radius;
        private float Top => transform.position.y + capsule.center.y + capsule.height / 2f;
        private Vector3 Middle => new Vector3(transform.position.x, (transform.position.y + Top) / 2f, transform.position.z);

        private void Awake()
        {
            capsule = GetComponent<CapsuleCollider>();
            if (tuning == null || body == null)
            {
                Debug.LogError($"CrystalGlass on '{name}': fill in Tuning and Body.", this);
                enabled = false;
                return;
            }
            restRotation = body.localRotation;
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (momiq != null) momiqBody = momiq.GetComponent<CharacterController>();
        }

        private void Update()
        {
            Rock();
            if (momiqBody == null) return;

            float gap = Gap(out Vector3 away);
            if (touching)
            {
                touching = gap < tuning.glassTouchDistance + tuning.glassStepAway;
                return;
            }
            if (gap > tuning.glassTouchDistance) return;
            touching = true;
            Ring(away);
        }

        // Free space between Momiq's body and the glass, sideways. Infinite when he is above or below it.
        private float Gap(out Vector3 away)
        {
            Vector3 feet = momiq.transform.position;
            away = transform.position - feet;
            away.y = 0f;
            if (feet.y > Top || feet.y + momiqBody.height < transform.position.y) return float.PositiveInfinity;
            return away.magnitude - Radius - momiqBody.radius;
        }

        private void Ring(Vector3 away)
        {
            rangAt = Time.time;
            rockAxis = away.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, away.normalized) : Vector3.right;
            if (voice != null)
            {
                voice.transform.position = Middle;
                voice.pitch = Random.Range(0.95f, 1.06f); // no two glasses sound the same
                voice.PlayOneShot(ringClip != null ? ringClip : PlaceholderRing(), tuning.glassVolume);
            }
            GameEvents.RaiseGlassRang(this);
            GameEvents.RaiseEveryoneLooks(Middle, tuning.glassLookDelay, tuning.glassLookTime);
        }

        // Tips away from him first, then rocks back and forth and comes to rest: the ring can be seen too.
        private void Rock()
        {
            float t = Time.time - rangAt;
            if (t > tuning.glassRockTime)
            {
                body.localRotation = restRotation;
                return;
            }
            float fade = 1f - t / tuning.glassRockTime;
            float angle = tuning.glassRockAngle * fade * fade * Mathf.Sin(t * tuning.glassRocksPerSecond * Mathf.PI * 2f);
            body.rotation = Quaternion.AngleAxis(angle, rockAxis) * (transform.rotation * restRotation);
        }

        // ---------------- Placeholder sound ----------------

        // Thin crystal: a clear high note with uneven overtones that hangs in the air.
        private static AudioClip PlaceholderRing()
        {
            if (placeholderRing != null) return placeholderRing;
            const int rate = 44100;
            const float seconds = 1.8f;
            float[] tones = { 1760f, 4080f, 7150f };
            float[] loudness = { 0.55f, 0.3f, 0.15f };
            var data = new float[(int)(rate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float sum = 0f;
                for (int k = 0; k < tones.Length; k++)
                    sum += loudness[k] * Mathf.Sin(2f * Mathf.PI * tones[k] * t) * Mathf.Exp(-t * (2.5f + 3f * k));
                data[i] = sum * Mathf.Clamp01((seconds - t) / 0.1f); // no click at the end
            }
            placeholderRing = AudioClip.Create("PlaceholderCrystalRing", data.Length, 1, rate, false);
            placeholderRing.SetData(data, 0);
            return placeholderRing;
        }
    }
}
