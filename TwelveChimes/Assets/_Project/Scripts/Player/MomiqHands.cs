using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Puts Momiq's hands on what he hangs from. The clips were made for a flat ledge; the game has round
    /// branches that bend, and baubles that swing. Added to the model by MomiqAnimator when the game starts,
    /// because Unity only calls OnAnimatorIK on the object that has the Animator.
    /// </summary>
    public class MomiqHands : MonoBehaviour
    {
        private Animator animator;
        private MomiqAnimator momiq;
        private MomiqAnimationTuning tuning;

        public void Set(MomiqAnimator owner, MomiqAnimationTuning animationTuning)
        {
            momiq = owner;
            tuning = animationTuning;
            animator = GetComponent<Animator>();
        }

        private void OnAnimatorIK(int layer)
        {
            if (momiq == null) return;
            GrabHold hold = momiq.Hold;
            float weight = hold != null && hold.IsValid ? momiq.Grip : 0f;
            Reach(AvatarIKGoal.LeftHand, hold, -1f, weight);
            Reach(AvatarIKGoal.RightHand, hold, 1f, weight);
        }

        private void Reach(AvatarIKGoal hand, GrabHold hold, float side, float weight)
        {
            animator.SetIKPositionWeight(hand, weight);
            if (weight > 0f) animator.SetIKPosition(hand, GripPoint(hold, animator.GetIKPosition(hand), side));
        }

        private Vector3 GripPoint(GrabHold hold, Vector3 clipHand, float side)
        {
            bool cap = hold.Length < 0.01f;
            Vector3 onLine = cap ? hold.A + transform.right * (side * tuning.capHandSpread * 0.5f)
                : hold.PointAt(hold.ClosestT(clipHand));
            if (!cap && momiq.ShimmyBlend > 0f)
                onLine = Vector3.Lerp(onLine, ShimmyPoint(hold, side), momiq.ShimmyBlend);
            float angle = (cap ? tuning.capGripAngle : tuning.gripAngle) * Mathf.Deg2Rad;
            Vector3 toPalm = hold.Outward * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            return onLine + toPalm * (hold.Radius + tuning.palmGap);
        }

        private Vector3 ShimmyPoint(GrabHold hold, float side)
        {
            float length = hold.Length;
            float right = Vector3.Dot(transform.right, hold.Direction) >= 0f ? 1f : -1f;
            float travelled = hold.ClosestT(momiq.HandPosition) * length * right;
            float distance = Mathf.Max(0.01f, tuning.shimmyHandStride);
            float phase = Mathf.Repeat(travelled / distance + (side < 0f ? 0f : 0.5f), 1f);
            const float swingFraction = 0.35f;
            float swing = Mathf.Clamp01(phase / swingFraction);
            // During the rest of the cycle, subtracting phase cancels body travel along the branch.
            float strideOffset = distance * (Mathf.SmoothStep(0f, 1f, swing) - phase - (1f - swingFraction) * 0.5f);
            float along = (travelled + side * tuning.branchHandSpread * 0.5f + strideOffset) * right;
            float lift = Mathf.Sin(Mathf.PI * swing) * tuning.shimmyHandLift;
            return hold.PointAt(along / length) + Vector3.up * lift;
        }
    }
}
