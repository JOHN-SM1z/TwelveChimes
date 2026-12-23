using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// A strand of Laylo's tinsel stretched from the tree to Grandma's glass cabinet (Phase 8, the room detour).
    /// Momiq walks on it like a branch, or hangs under it. It is a chain of capsule pieces along a curve: it hangs a
    /// little, sags more under Momiq (most in the middle, not at all at the ends) and swings sideways while he moves on it.
    /// Each end follows its anchor, so the end tied to a branch rides that branch's bend. The level builder makes the
    /// pieces; this script only moves them.
    /// </summary>
    [DefaultExecutionOrder(-49)] // after BranchBend (-50): the tied end has to know where its branch is this frame
    public class TinselStrand : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here.")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("The strand's middle line starts here: an empty object under the branch it is tied to, so it bends with the branch.")]
        [SerializeField] private Transform startAnchor;
        [Tooltip("The strand's middle line ends here (on the cabinet's counter).")]
        [SerializeField] private Transform endAnchor;
        [Tooltip("The capsule pieces from start to end. Each needs a CapsuleCollider and a kinematic Rigidbody.")]
        [SerializeField] private CapsuleCollider[] pieces;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private const float SettledSag = 0.001f, SettledSpeed = 0.01f, SettledSway = 0.001f;
        private const float MaxSpringStep = 1f / 120f; // seconds, as in BranchBend: a long frame must not fling the strand
        private const float LoadEndMargin = 0.02f;     // keeps the dip's lowest point off the very ends (no divide by zero)

        private Vector3[] points;
        private float dip, dipVelocity, loadAt = 0.5f;
        private float sway, swayPhase;
        private float lastContactTime = float.NegativeInfinity;
        private bool hadContact, placed;
        private Vector3 lastStart, lastEnd;

        /// <summary>How far the strand hangs below its straight line at the moment, at its lowest point (units).</summary>
        public float Dip => dip;

        /// <summary>Is this collider one of the strand's pieces?</summary>
        public bool Owns(Collider c)
        {
            if (c == null || pieces == null) return false;
            for (int i = 0; i < pieces.Length; i++)
                if (pieces[i] == c) return true;
            return false;
        }

        /// <summary>
        /// How high the strand's underside is over a point on the floor: its lowest part within <paramref name="within"/>
        /// units, measured along the floor. Infinity if no part is that close.
        /// </summary>
        public float UndersideOver(Vector3 point, float within)
        {
            float lowest = float.PositiveInfinity;
            if (points == null) return lowest;
            var p = new Vector2(point.x, point.z);
            for (int i = 0; i < points.Length - 1; i++)
            {
                var a = new Vector2(points[i].x, points[i].z);
                Vector2 ab = new Vector2(points[i + 1].x, points[i + 1].z) - a;
                float u = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                if ((a + ab * u - p).sqrMagnitude > within * within) continue;
                lowest = Mathf.Min(lowest, Mathf.Min(points[i].y, points[i + 1].y) - tuning.strandRadius);
            }
            return lowest;
        }

        /// <summary>Puts the pieces where the strand hangs with nobody on it. The level builder calls this, so the
        /// strand is in place in the Scene view and for the level checks, not only in Play mode.</summary>
        public void PlaceAtRest()
        {
            dip = dipVelocity = sway = 0f;
            Apply();
        }

        private void Awake()
        {
            if (tuning == null || startAnchor == null || endAnchor == null || pieces == null || pieces.Length == 0)
            {
                Debug.LogError($"TinselStrand on '{name}': fill in Tuning, both anchors and the pieces.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
            Apply();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || momiq == null) return;

            float load = Load();
            if (load > 0f)
            {
                lastContactTime = Time.time;
                loadAt = Mathf.Clamp(Along01(momiq.transform.position), LoadEndMargin, 1f - LoadEndMargin);
            }
            bool contact = Time.time - lastContactTime <= tuning.contactGrace;
            if (contact && !hadContact) dipVelocity += tuning.landingKick * Middle(loadAt);
            hadContact = contact;
            float target = contact ? tuning.weightSag * Middle(loadAt) * Mathf.Max(load, 1f) : 0f;

            // Damped spring toward the target sag, in small fixed steps like BranchBend.
            float w = 2f * Mathf.PI * tuning.springFrequency;
            int steps = Mathf.CeilToInt(dt / MaxSpringStep);
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                dipVelocity += (w * w * (target - dip) - 2f * tuning.damping * w * dipVelocity) * h;
                dip += dipVelocity * h;
            }

            // Sideways sway grows with his speed on the strand and dies down when he stops or leaves.
            float speed = 0f;
            if (contact)
            {
                Vector3 v = momiq.Velocity;
                v.y = 0f;
                speed = v.magnitude;
            }
            float swayTarget = tuning.maxSway * Mathf.Clamp01(speed / Mathf.Max(tuning.fullSwaySpeed, 0.01f));
            sway = Mathf.MoveTowards(sway, swayTarget, tuning.maxSway / tuning.swayResponse * dt);
            if (sway > 0f) swayPhase = Mathf.Repeat(swayPhase + tuning.swayFrequency * dt, 1f);

            bool anchorsMoved = startAnchor.position != lastStart || endAnchor.position != lastEnd;
            bool still = !contact && Mathf.Abs(dip) < SettledSag && Mathf.Abs(dipVelocity) < SettledSpeed && sway < SettledSway;
            if (still && !anchorsMoved && placed) return;
            Apply();
        }

        /// <summary>0 = Momiq not on the strand; 1 = standing on it or climbing up onto it; more while hanging under it.</summary>
        private float Load()
        {
            if (momiq.State == MomiqState.Grounded && Owns(momiq.GroundCollider)) return 1f;
            // Without this the strand would spring up through him while he pulls himself onto it.
            if (Owns(momiq.ClimbCollider)) return 1f;
            GrabHold hold = momiq.CurrentHold;
            if (hold != null && Owns(hold.Collider)) return tuning.hangingWeight;
            return 0f;
        }

        /// <summary>How far along the strand a point is: 0 at the start anchor, 1 at the end anchor.</summary>
        private float Along01(Vector3 point)
        {
            Vector3 a = startAnchor.position, ab = endAnchor.position - a;
            float sq = ab.sqrMagnitude;
            return sq > 0f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / sq) : 0f;
        }

        private void Apply()
        {
            int n = pieces.Length;
            if (points == null || points.Length != n + 1) points = new Vector3[n + 1];
            Vector3 a = startAnchor.position, b = endAnchor.position;
            lastStart = a;
            lastEnd = b;
            Vector3 flat = b - a;
            flat.y = 0f;
            Vector3 side = flat.sqrMagnitude > 0f ? Vector3.Cross(Vector3.up, flat).normalized : Vector3.zero;
            float swing = sway * Mathf.Sin(swayPhase * 2f * Mathf.PI);
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n;
                float down = tuning.restSag * Middle(u) + dip * Peak(u, loadAt);
                points[i] = Vector3.Lerp(a, b, u) + Vector3.down * down + side * (swing * Middle(u));
            }

            float radius = tuning.strandRadius;
            for (int i = 0; i < n; i++)
            {
                Vector3 from = points[i], to = points[i + 1];
                Vector3 dir = to - from;
                float length = dir.magnitude;
                if (length < 0.0001f) continue;
                Transform t = pieces[i].transform;
                t.SetPositionAndRotation((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir / length));
                // A capsule primitive is 2 units tall and 1 wide. Each piece is one radius longer at both ends, so the round
                // ends overlap the next piece and the walking surface has no notch at the joints.
                t.localScale = new Vector3(radius * 2f, (length + radius * 2f) * 0.5f, radius * 2f);
            }
            placed = true;
            // Let Momiq's next move and the watchers' sight checks see where the strand is now.
            Physics.SyncTransforms();
        }

        /// <summary>1 at the middle, 0 at both ends.</summary>
        private static float Middle(float u) => 4f * u * (1f - u);

        /// <summary>A rope pressed down at one point: straight from each end to that point (1 there, 0 at the ends).</summary>
        private static float Peak(float u, float at) => u <= at ? u / at : (1f - u) / (1f - at);
    }
}
