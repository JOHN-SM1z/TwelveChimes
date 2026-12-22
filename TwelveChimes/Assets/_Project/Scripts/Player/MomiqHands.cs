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
            Vector3 a = hold.A, line = hold.B - a;
            bool cap = line.sqrMagnitude < 1e-4f;
            // Along the branch his hands move as in the clip (that is the shimmy); up and in, they stay on it.
            Vector3 onLine = cap ? a + transform.right * (side * tuning.capHandSpread * 0.5f) : a + Vector3.Project(clipHand - a, line);
            float angle = (cap ? tuning.capGripAngle : tuning.gripAngle) * Mathf.Deg2Rad;
            Vector3 toPalm = hold.Outward * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            return onLine + toPalm * (hold.Radius + tuning.palmGap);
        }
    }
}
