using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// A big glass bauble on a string. Momiq grabs its cap and hangs from it; the bauble swings
    /// as a damped pendulum (worked out here, no physics simulation) up to a maximum angle.
    /// Momiq's stick pumps it, and letting go keeps its speed. The glass blocks human sight,
    /// and bounces back with a clink instead of swinging through a branch or the trunk.
    /// Goes on the bauble's root, which sits at the top of the string (the pivot).
    /// Runs before Momiq each frame, so he hangs where the cap is now, not where it was.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class BaubleSwing : MonoBehaviour, ISwingHold, IHoldProvider
    {
        [Tooltip("Drag Settings/BaubleTuning here.")]
        [SerializeField] private BaubleTuning tuning;
        [Tooltip("Child that turns about the pivot; the string, cap and ball are inside it.")]
        [SerializeField] private Transform swing;
        [Tooltip("The cap's collider (Climbable layer): what Momiq grabs.")]
        [SerializeField] private SphereCollider cap;
        [Tooltip("The glass ball's collider (Obstacle layer, so humans can't see through it).")]
        [SerializeField] private SphereCollider ball;
        [Tooltip("Branch the string is tied to. The pivot follows it when it bends. Empty = fixed.")]
        [SerializeField] private Transform hangFrom;
        [Tooltip("What the glass bumps into instead of passing through (Climbable + Obstacle).")]
        [SerializeField] private LayerMask bumpLayers = (1 << 8) | (1 << 11);
        [Tooltip("Plays the clink. Empty = no sound.")]
        [SerializeField] private AudioSource clinkSource;
        [Tooltip("Clink sound. Empty = a placeholder ting.")]
        [SerializeField] private AudioClip clinkClip;

        private const float MinClinkSpeed = 0.3f; // rad/s; slower touches are silent
        private const float ClinkGap = 0.15f;      // s between clinks

        private bool ready;
        private float length;                 // pivot to cap (u)
        private Quaternion restRotation;
        private Vector3 restBallOffset;       // pivot to ball centre at rest, world axes
        private float ballRadius;
        private Vector3 hangLocalPoint;
        private Vector2 angle, rate;          // tilt from straight down, as world x/z (radians)
        private Vector2 pumpThisFrame;
        private float lastClink = float.NegativeInfinity;
        private readonly Collider[] overlaps = new Collider[8];

        public BaubleTuning Tuning => tuning;
        public Collider Cap => cap;
        /// <summary>Centre of the glass ball, where it is now.</summary>
        public Vector3 GlassCenter => ball.transform.TransformPoint(ball.center);
        /// <summary>Radius of the glass ball (u).</summary>
        public float GlassRadius { get { EnsureReady(); return ballRadius; } }
        /// <summary>Current tilt from straight down (degrees).</summary>
        public float AngleDegrees => angle.magnitude * Mathf.Rad2Deg;

        private void Awake()
        {
            if (tuning == null || swing == null || cap == null || ball == null)
            {
                Debug.LogError("BaubleSwing: fill in Tuning, Swing, Cap and Ball.", this);
                enabled = false;
                return;
            }
            EnsureReady();
        }

        /// <summary>Reads the rest pose. Also used by the editor's reach checker outside Play mode.</summary>
        public void EnsureReady()
        {
            if (ready) return;
            restRotation = swing.rotation;
            Vector3 capPoint = cap.transform.TransformPoint(cap.center);
            length = Mathf.Max(0.1f, Vector3.Distance(swing.position, capPoint));
            restBallOffset = ball.transform.TransformPoint(ball.center) - swing.position;
            Vector3 s = ball.transform.lossyScale;
            ballRadius = ball.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            if (hangFrom != null) hangLocalPoint = hangFrom.InverseTransformPoint(transform.position);
            ready = true;
        }

        // The glass is too slippery to stand on, so Momiq's body passes it by: only his hands
        // (the grab check) catch the cap. Sight lines and the swing's own bumps still hit it.
        private void Start()
        {
            var momiq = FindAnyObjectByType<MomiqController>();
            var body = momiq != null ? momiq.GetComponent<CharacterController>() : null;
            if (body == null) return;
            Physics.IgnoreCollision(body, ball, true);
            Physics.IgnoreCollision(body, cap, true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (hangFrom != null) transform.position = hangFrom.TransformPoint(hangLocalPoint);
            Tick(pumpThisFrame, dt);
            pumpThisFrame = Vector2.zero;
        }

        /// <summary>One step of the swing with a pump input. Public so the reach checker swings it the same way.</summary>
        public void Tick(Vector2 pump, float dt)
        {
            EnsureReady();
            Vector2 oldAngle = angle, oldRate = rate;
            Step(ref angle, ref rate, pump, dt, tuning, length);
            bool moving = rate.sqrMagnitude > 1e-6f || angle.sqrMagnitude > 1e-8f;
            if (moving && Bumps(angle))
            {
                angle = oldAngle;
                rate = -oldRate * tuning.bounce;
                Clink(oldRate.magnitude);
            }
            ApplyPose();
        }

        /// <summary>Back to hanging still, straight down.</summary>
        public void ResetSwing()
        {
            EnsureReady();
            angle = rate = Vector2.zero;
            ApplyPose();
        }

        /// <summary>
        /// The pendulum, one step: pulled back toward straight down, slowed by damping, pushed by
        /// the pump, and stopped at the maximum angle. Like a child on a swing, a push only adds
        /// speed going the way it already swings; pushing against the swing just brakes it a
        /// little. So holding a direction builds the swing up over a few swings (it doesn't
        /// simply lean the bauble over), and letting go on the way up is what carries him far.
        /// </summary>
        public static void Step(ref Vector2 angle, ref Vector2 rate, Vector2 pump, float dt, BaubleTuning t, float length)
        {
            float a = angle.magnitude;
            Vector2 dir = a > 1e-6f ? angle / a : Vector2.zero;
            Vector2 acc = -(t.gravity / length) * Mathf.Sin(a) * dir - t.damping * rate;
            if (pump.sqrMagnitude > 1e-6f)
            {
                Vector2 p = Vector2.ClampMagnitude(pump, 1f) * t.pumpAcceleration;
                if (Vector2.Dot(p, rate) < 0f) p *= t.brakeFactor;
                acc += p;
            }
            rate += acc * dt;
            angle += rate * dt;

            float max = t.maxAngle * Mathf.Deg2Rad;
            float m = angle.magnitude;
            if (m > max)
            {
                Vector2 n = angle / m;
                angle = n * max;
                float outward = Vector2.Dot(rate, n);
                if (outward > 0f) rate -= n * outward;
            }
        }

        private static Quaternion PoseRotation(Vector2 tilt)
        {
            float a = tilt.magnitude;
            if (a < 1e-6f) return Quaternion.identity;
            Vector2 d = tilt / a;
            Vector3 bob = new Vector3(Mathf.Sin(a) * d.x, -Mathf.Cos(a), Mathf.Sin(a) * d.y);
            return Quaternion.FromToRotation(Vector3.down, bob);
        }

        private void ApplyPose() => swing.rotation = PoseRotation(angle) * restRotation;

        // Would the glass at this tilt be inside a branch or the trunk? (Its own colliders don't count.)
        private bool Bumps(Vector2 tilt)
        {
            Vector3 center = swing.position + PoseRotation(tilt) * restBallOffset;
            int n = Physics.OverlapSphereNonAlloc(center, ballRadius, overlaps, bumpLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlaps[i] != ball && overlaps[i] != cap) return true;
            return false;
        }

        // ---------------- Momiq ----------------

        public bool TryCreateHold(Collider hit, Vector3 momiqCenter, MomiqTuning momiqTuning, out GrabHold hold)
        {
            hold = null;
            if (hit != cap) return false;
            Vector3 p = cap.transform.TransformPoint(cap.center);
            // He hangs on the side he came from, far enough out to be beside the glass.
            Vector3 outward = Vector3.ProjectOnPlane(momiqCenter - p, Vector3.up);
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.ProjectOnPlane(-swing.forward, Vector3.up);
            if (outward.sqrMagnitude < 1e-4f) outward = Vector3.forward;
            hold = GrabHold.FromPoint(cap, p, outward.normalized, tuning.hangDistance, cap.bounds.extents.x, this);
            return true;
        }

        public Quaternion Tilt => PoseRotation(angle);

        public void Pump(Vector3 worldDirection)
        {
            pumpThisFrame = Vector2.ClampMagnitude(pumpThisFrame + new Vector2(worldDirection.x, worldDirection.z), 1f);
        }

        public void Nudge(Vector3 worldVelocity)
        {
            EnsureReady();
            rate += new Vector2(worldVelocity.x, worldVelocity.z) / length * tuning.catchNudge;
        }

        // ---------------- Sound ----------------

        private static AudioClip placeholderClink;

        private void Clink(float speed)
        {
            if (clinkSource == null || !Application.isPlaying) return;
            if (speed < MinClinkSpeed || Time.time - lastClink < ClinkGap) return;
            lastClink = Time.time;
            clinkSource.pitch = Random.Range(0.95f, 1.1f);
            clinkSource.PlayOneShot(clinkClip != null ? clinkClip : PlaceholderClink(), tuning.clinkVolume * Mathf.Clamp01(speed));
        }

        // A short glassy "ting" until real audio exists.
        private static AudioClip PlaceholderClink()
        {
            if (placeholderClink != null) return placeholderClink;
            const int rate = 44100;
            const float seconds = 0.25f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 18f);
                data[i] = env * (0.6f * Mathf.Sin(2f * Mathf.PI * 2637f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 3951f * t));
            }
            placeholderClink = AudioClip.Create("BaubleClink", n, 1, rate, false);
            placeholderClink.SetData(data, 0);
            return placeholderClink;
        }

        private void OnDrawGizmosSelected()
        {
            if (cap == null || tuning == null) return;
            Gizmos.color = new Color(0.5f, 0.9f, 1f);
            Vector3 pivot = swing != null ? swing.position : transform.position;
            Vector3 capPoint = cap.transform.TransformPoint(cap.center);
            float len = Vector3.Distance(pivot, capPoint);
            float r = len * Mathf.Sin(tuning.maxAngle * Mathf.Deg2Rad);
            float y = pivot.y - len * Mathf.Cos(tuning.maxAngle * Mathf.Deg2Rad);
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24f;
                Vector3 p = new Vector3(pivot.x + Mathf.Cos(a) * r, y, pivot.z + Mathf.Sin(a) * r);
                if (i > 0) Gizmos.DrawLine(prev, p);
                if (i % 6 == 0) Gizmos.DrawLine(pivot, p);
                prev = p;
            }
        }
    }
}
