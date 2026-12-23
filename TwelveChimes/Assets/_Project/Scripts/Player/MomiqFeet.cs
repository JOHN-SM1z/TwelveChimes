using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>Keeps each sole in place through the middle of its stance while the body moves.</summary>
    public class MomiqFeet : MonoBehaviour
    {
        private static readonly int MoveState = Animator.StringToHash("Move");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private const float PlantStart = 0.31f;
        private const float WalkPlantEnd = 0.62f;
        private const float RunPlantEnd = 0.47f;
        private const float Fade = 0.05f;

        private struct FootPlant
        {
            public Transform ground;
            public Vector3 localPoint;
            public float enteredAt;
            public int cycle;
        }

        private Animator animator;
        private MomiqController controller;
        private MomiqTuning movement;
        private MomiqAnimationTuning tuning;
        private FootPlant left, right;

        public void Set(MomiqController owner, MomiqTuning movementTuning, MomiqAnimationTuning animationTuning)
        {
            controller = owner;
            movement = movementTuning;
            tuning = animationTuning;
            animator = GetComponent<Animator>();
        }

        private void OnAnimatorIK(int layer)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(layer);
            Collider ground = controller.GroundCollider;
            float speed = animator.GetFloat(SpeedId);
            if (controller.State != MomiqState.Grounded || controller.IsFrozen || ground == null ||
                speed <= movement.movingSpeedThreshold || tuning.footPlantDistance <= 0f ||
                state.shortNameHash != MoveState || animator.IsInTransition(layer))
            {
                left = right = default;
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                return;
            }

            float runBlend = Mathf.InverseLerp(movement.walkSpeed, movement.runSpeed, speed);
            float end = Mathf.Lerp(WalkPlantEnd, RunPlantEnd, runBlend);
            float weight = Mathf.InverseLerp(movement.movingSpeedThreshold, movement.walkSpeed, speed);
            // The original walk and run clips put the right foot down half a cycle after the left.
            Plant(AvatarIKGoal.LeftFoot, ref left, ground.transform, state.normalizedTime, end, weight);
            Plant(AvatarIKGoal.RightFoot, ref right, ground.transform, state.normalizedTime + 0.5f, end, weight);
        }

        private void Plant(AvatarIKGoal foot, ref FootPlant plant, Transform ground, float time, float end, float weight)
        {
            int cycle = Mathf.FloorToInt(time);
            float phase = time - cycle;
            if (phase < PlantStart || phase >= end)
            {
                plant = default;
                animator.SetIKPositionWeight(foot, 0f);
                return;
            }

            Vector3 animated = animator.GetIKPosition(foot);
            if (plant.ground != ground || plant.cycle != cycle)
                plant = new FootPlant { ground = ground, cycle = cycle, localPoint = ground.InverseTransformPoint(animated), enteredAt = phase };

            Vector3 correction = Vector3.ProjectOnPlane(ground.TransformPoint(plant.localPoint) - animated, Vector3.up);
            float distance = correction.magnitude;
            // Keep the clip's lift and let it take over when a fast turn would stretch the leg.
            float reach = 1f - Mathf.InverseLerp(tuning.footPlantDistance * 0.5f, tuning.footPlantDistance, distance);
            float blend = Mathf.Min(Mathf.Clamp01((phase - plant.enteredAt) / Fade), Mathf.Clamp01((end - phase) / Fade));
            animator.SetIKPositionWeight(foot, weight * blend * reach);
            animator.SetIKPosition(foot, animated + correction);
        }
    }
}
