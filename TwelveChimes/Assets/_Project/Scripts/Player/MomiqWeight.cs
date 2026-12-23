using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Gives Momiq's body weight: he leans into speeding up, braking and turning, his knees give when he lands, and
    /// his legs swing when he catches a branch. It only moves the picture of him, never where the game has him.
    /// MomiqAnimator adds it when the game starts, asks it once per frame and places the model.
    /// </summary>
    public class MomiqWeight : MonoBehaviour
    {
        private MomiqController controller;
        private MomiqAnimationTuning tuning;

        private Vector3 lastVelocity, lastAirVelocity, push;
        private float lastYaw, turnRate;
        private float dip, dipSpeed;     // how far his hips have sunk (u)
        private float swing, swingSpeed; // legs under the branch (degrees), + = forward
        private MomiqState lastState;

        /// <summary>His lean, around his feet, in his own directions.</summary>
        public Quaternion Lean { get; private set; } = Quaternion.identity;
        /// <summary>How far his hips are lowered right now (u). His feet stay where they are, so his knees bend.</summary>
        public float Dip => Mathf.Max(0f, dip);
        /// <summary>How far his legs have swung forward under the hold (degrees).</summary>
        public float Swing => swing;

        public void Set(MomiqController owner, MomiqAnimationTuning animationTuning)
        {
            controller = owner;
            tuning = animationTuning;
            lastYaw = owner.transform.eulerAngles.y;
        }

        /// <summary>Once per frame, also while frozen: a stiff ornament keeps its lean, it doesn't straighten up.</summary>
        public void Tick(float dt)
        {
            MomiqState state = controller.State;
            Vector3 velocity = controller.Velocity;
            if (state != lastState) Changed(state);
            if (state == MomiqState.Airborne) lastAirVelocity = velocity;

            if (!controller.IsFrozen)
            {
                UpdateLean(state, velocity, dt);
                Spring(ref dip, ref dipSpeed, tuning.landBounce, tuning.landDamping, dt);
                Spring(ref swing, ref swingSpeed, tuning.hangSwingRate, tuning.hangSwingDamping, dt);
                if (state == MomiqState.Hanging) swingSpeed += controller.ShimmyDirection == 0f ? 0f : Mathf.Sin(Time.time * 9f) * tuning.shimmySway * dt;
                swing = Mathf.Clamp(swing, -tuning.hangSwingMax, tuning.hangSwingMax);
                dip = Mathf.Clamp(dip, -0.05f, tuning.landDipMax);
            }
            lastVelocity = velocity;
            lastState = state;
        }

        private void Changed(MomiqState now)
        {
            if (now == MomiqState.Grounded && lastState == MomiqState.Airborne)
            {
                float hard = Mathf.InverseLerp(tuning.landSoft, tuning.landHard, -lastAirVelocity.y);
                dipSpeed += hard * tuning.landPush;
            }
            else if (now == MomiqState.Hanging)
            {
                float forward = Vector3.Dot(lastAirVelocity, controller.transform.forward);
                swingSpeed = Mathf.Clamp(forward * tuning.hangSwingPush, -260f, 260f);
            }
            else if (now != MomiqState.Climbing) { swing = 0f; swingSpeed = 0f; }
        }

        private void UpdateLean(MomiqState state, Vector3 velocity, float dt)
        {
            float yaw = controller.transform.eulerAngles.y;
            turnRate = Mathf.Lerp(turnRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, 1f - Mathf.Exp(-dt / 0.08f));
            lastYaw = yaw;

            Vector3 change = (velocity - lastVelocity) / dt;
            change.y = 0f;
            bool onFoot = state == MomiqState.Grounded && lastState == MomiqState.Grounded;
            push = Vector3.Lerp(push, onFoot ? change : Vector3.zero, 1f - Mathf.Exp(-dt / tuning.leanTime));

            Vector3 own = controller.transform.InverseTransformDirection(push);
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float pitch = own.z * tuning.leanPerPush + (state == MomiqState.Grounded ? speed * tuning.leanPerSpeed : 0f);
            float roll = -own.x * tuning.leanPerPush - Mathf.Clamp(turnRate / 360f, -1f, 1f) * speed * tuning.leanPerTurn;
            if (state == MomiqState.Airborne) pitch = Mathf.Clamp(-velocity.y * tuning.leanPerFall, -tuning.leanMax, tuning.leanMax) * Mathf.Clamp01(speed / 4f);
            Quaternion target = Quaternion.Euler(Mathf.Clamp(pitch, -tuning.leanMax, tuning.leanMax), 0f, Mathf.Clamp(roll, -tuning.leanMax, tuning.leanMax));
            Lean = Quaternion.Slerp(Lean, target, 1f - Mathf.Exp(-dt / tuning.leanTime));
        }

        // A damped spring back to zero. Stepped finely, so a slow frame doesn't make it jump.
        private static void Spring(ref float x, ref float v, float perSecond, float damping, float dt)
        {
            float w = perSecond * 2f * Mathf.PI;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.005f));
            float h = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                v += (-w * w * x - 2f * damping * w * v) * h;
                x += v * h;
            }
        }
    }
}
