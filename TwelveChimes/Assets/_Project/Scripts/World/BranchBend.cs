using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Stage 2 mechanic: a branch tilts down under Momiq's weight, more the further out he is,
    /// then springs back with a little wobble. It is a damped spring on one angle, not a physics
    /// simulation, so it is cheap and always behaves the same.
    /// Goes on each branch (a capsule whose local Y axis runs from the trunk outwards).
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    [DefaultExecutionOrder(-50)] // bend first, so Momiq's move this frame rides the branch where it is now
    public class BranchBend : MonoBehaviour
    {
        [Tooltip("Drag Settings/BranchTuning here.")]
        [SerializeField] private BranchTuning tuning;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        // Ignore tiny angle changes, so a branch at rest doesn't touch physics every frame.
        private const float SettledAngle = 0.001f, SettledSpeed = 0.01f;
        private const float MaxSpringStep = 1f / 120f; // seconds; small enough for the stiffest spring setting

        private Collider branchCollider;
        private Vector3 pivot, axis, restPosition;
        private Quaternion restRotation;
        private float length;
        private float angle, angularVelocity;
        private float lastContactTime = float.NegativeInfinity;
        private bool hadContact;

        /// <summary>The shared bend settings (the reach checker reads Max Bend).</summary>
        public BranchTuning Tuning => tuning;
        /// <summary>Current tilt in degrees (positive = down). For the debug overlay and tests.</summary>
        public float Angle => angle;

        private void Awake()
        {
            if (tuning == null)
            {
                Debug.LogError($"BranchBend on '{name}': drag Settings/BranchTuning into Tuning.", this);
                enabled = false;
                return;
            }
            branchCollider = GetComponent<CapsuleCollider>();
            restPosition = transform.position;
            restRotation = transform.rotation;
            Vector3 outward = transform.up;                       // capsule axis, trunk → tip
            length = transform.lossyScale.y * 2f;                 // Unity's capsule is 2 units tall
            pivot = restPosition - outward * (length * 0.5f);     // the end that sits in the trunk
            axis = Vector3.Cross(Vector3.up, outward).normalized; // turning about this tips the end down
            if (axis.sqrMagnitude < 0.5f) enabled = false;        // a vertical "branch" can't bend down
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || momiq == null) return;

            float target = 0f;
            float load = LoadOnThisBranch();
            if (load > 0f) lastContactTime = Time.time;
            bool contact = Time.time - lastContactTime <= tuning.contactGrace;
            float along = AlongBranch01(momiq.transform.position);

            if (contact)
            {
                target = tuning.maxBendDegrees * along * Mathf.Max(load, 1f);
                if (!hadContact) angularVelocity += tuning.landingKick * along;
            }
            hadContact = contact;

            // Damped spring toward the target angle. Small fixed steps: one long frame (a hitch,
            // alt-tab) in a single big step would make the spring overshoot and fling the branch.
            float w = 2f * Mathf.PI * tuning.springFrequency;
            int steps = Mathf.CeilToInt(dt / MaxSpringStep);
            float h = dt / steps;
            float next = angle;
            for (int i = 0; i < steps; i++)
            {
                angularVelocity += (w * w * (target - next) - 2f * tuning.damping * w * angularVelocity) * h;
                next += angularVelocity * h;
            }

            bool settled = Mathf.Abs(next - angle) < SettledAngle && Mathf.Abs(angularVelocity) < SettledSpeed
                           && Mathf.Abs(target - next) < SettledAngle;
            if (settled) return;

            angle = next;
            Apply();
        }

        /// <summary>A push on the whole branch (the dancers' stomp): it swings down and springs back. Degrees per second.</summary>
        public void Kick(float degreesPerSecond) => angularVelocity += degreesPerSecond;

        /// <summary>0 = Momiq not on this branch; 1 = standing on it; more while hanging under it.</summary>
        private float LoadOnThisBranch()
        {
            if (momiq.State == MomiqState.Grounded && momiq.GroundCollider == branchCollider) return 1f;
            GrabHold hold = momiq.CurrentHold;
            if (hold != null && hold.Collider == branchCollider) return tuning.hangingWeight;
            return 0f;
        }

        /// <summary>How far out along the branch a point is: 0 at the trunk, 1 at the tip.</summary>
        private float AlongBranch01(Vector3 point)
        {
            Vector3 outward = transform.up;
            Vector3 root = transform.position - outward * (length * 0.5f);
            return Mathf.Clamp01(Vector3.Dot(point - root, outward) / length);
        }

        private void Apply()
        {
            Quaternion tilt = Quaternion.AngleAxis(angle, axis);
            transform.SetPositionAndRotation(pivot + tilt * (restPosition - pivot), tilt * restRotation);
            // Let Momiq's next move and the watchers' sight checks see where the branch is now.
            Physics.SyncTransforms();
        }

        private void OnDisable()
        {
            // Leave the branch straight if the script is switched off mid-bend.
            angle = angularVelocity = 0f;
            if (tuning != null) Apply();
        }
    }
}
