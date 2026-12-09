using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The sharp needles on the outer end of a branch (SPEC_ADDENDUM C11). Touching them costs
    /// grip and pushes Momiq back toward the trunk. Nothing else: the game has no health.
    /// Goes on a branch next to BranchBend. The needle part is the last Needle Length units of
    /// the branch, so it moves when the branch bends.
    /// It measures distances itself instead of using a trigger collider, because Momiq's
    /// collider is switched off while he hangs, and shimmying into the needles must hurt too
    /// (his hands are on the branch then, his body is not).
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public class NeedleTip : MonoBehaviour
    {
        [Tooltip("Drag Settings/BranchTuning here (the Needle tips numbers).")]
        [SerializeField] private BranchTuning tuning;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Optional red shape that shows where the needles are. Resized to Needle Length when Play starts.")]
        [SerializeField] private Transform marker;

        // Momiq's body as a line from hips to head with this radius (matches his 1.8 u controller).
        private const float BodyRadius = 0.4f, BodyBottom = 0.4f, BodyTop = 1.4f;
        private const float MarkerExtra = 0.15f; // the red sleeve is this much thicker than the branch

        private CapsuleCollider capsule;
        private GripSystem grip;
        private float nextPrickTime;

        /// <summary>The very end of the branch, in world space.</summary>
        public Vector3 TipPosition => transform.TransformPoint(Capsule.center + Vector3.up * (Capsule.height / 2f));
        /// <summary>From the tip toward the trunk, flat. The push-back direction.</summary>
        public Vector3 Inward => Vector3.ProjectOnPlane(-transform.up, Vector3.up).normalized;

        private CapsuleCollider Capsule => capsule != null ? capsule : capsule = GetComponent<CapsuleCollider>();
        private float BranchRadius => Capsule.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);

        private void Awake()
        {
            if (tuning == null)
            {
                Debug.LogError($"NeedleTip on '{name}': drag Settings/BranchTuning into Tuning.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            if (momiq != null) grip = momiq.GetComponent<GripSystem>();
            FitMarker();
        }

        private void Update()
        {
            if (momiq == null || Time.time < nextPrickTime) return;
            Vector3? hands = momiq.State == MomiqState.Hanging ? momiq.HandPosition : (Vector3?)null;
            if (!Touches(momiq.transform.position, hands)) return;

            nextPrickTime = Time.time + tuning.needleCooldown;
            if (grip != null) grip.LoseGrip(tuning.needleGripCost);
            // Grip may have run out and dropped him; the push applies to whatever state he is in now.
            momiq.KnockBack(Inward, tuning.needleKnockSpeed, tuning.needleKnockHop, tuning.needleKnockTime, tuning.needleHangSlide);
            GameEvents.RaiseNeedlePrick(this);
        }

        /// <summary>
        /// Would Momiq, feet at <paramref name="feet"/> (and hands at <paramref name="hands"/> while
        /// hanging), touch these needles? Public so the branch-reach checker uses the game's rule.
        /// </summary>
        public bool Touches(Vector3 feet, Vector3? hands)
        {
            if (tuning == null) return false;
            GetZone(out Vector3 zoneTip, out Vector3 zoneBack, out float zoneRadius);
            if (hands.HasValue && SegmentDistance(hands.Value, hands.Value, zoneTip, zoneBack) <= zoneRadius) return true;
            Vector3 hips = feet + Vector3.up * BodyBottom, head = feet + Vector3.up * BodyTop;
            return SegmentDistance(hips, head, zoneTip, zoneBack) <= zoneRadius + BodyRadius;
        }

        /// <summary>Sizes the red marker to the needle part. Called on Play and by the scene builder.</summary>
        public void FitMarker()
        {
            if (marker == null || tuning == null) return;
            float length = Mathf.Max(tuning.needleLength, 0.01f);
            float width = 2f * (BranchRadius + MarkerExtra);
            Vector3 parentScale = marker.parent != null ? marker.parent.lossyScale : Vector3.one;
            marker.SetPositionAndRotation(TipPosition - transform.up * (length / 2f), transform.rotation);
            // A Unity capsule is 2 units tall and 1 wide: scale it to the needle part, undoing the branch's own scale.
            marker.localScale = new Vector3(width / parentScale.x, (length / 2f) / parentScale.y, width / parentScale.z);
        }

        // The needle part: the branch's centre line from the end of its rounded tip back
        // Needle Length units, thickened by Needle Thickness past the bark.
        private void GetZone(out Vector3 zoneTip, out Vector3 zoneBack, out float zoneRadius)
        {
            float r = BranchRadius;
            Vector3 tip = TipPosition;
            zoneTip = tip - transform.up * r;
            zoneBack = tip - transform.up * Mathf.Max(tuning.needleLength, r);
            zoneRadius = r + tuning.needleThickness;
        }

        // Shortest distance between segments p1-q1 and p2-q2 (a point is a segment with p == q).
        private static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) return r.magnitude;
            if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        private void OnDrawGizmosSelected()
        {
            if (tuning == null) return;
            GetZone(out Vector3 zoneTip, out Vector3 zoneBack, out float zoneRadius);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(zoneTip, zoneRadius);
            Gizmos.DrawWireSphere(zoneBack, zoneRadius);
            Gizmos.DrawLine(zoneTip, zoneBack);
        }
    }
}
