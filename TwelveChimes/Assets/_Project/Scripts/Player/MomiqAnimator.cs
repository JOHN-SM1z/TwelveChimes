using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Shows Momiq's model and plays the move that fits what MomiqController is doing. It only looks at the
    /// controller and never moves Momiq, so the game plays the same with or without the model.
    /// The model's files are not in the public repository. Without them the grey capsule stays.
    /// </summary>
    [DefaultExecutionOrder(50)] // after MomiqController, so the pose belongs to this frame's state
    public class MomiqAnimator : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PaceId = Animator.StringToHash("Pace");
        private static readonly int ShimmyPaceId = Animator.StringToHash("ShimmyPace");
        private static readonly int ClimbTimeId = Animator.StringToHash("ClimbTime");
        private static readonly int StandTimeId = Animator.StringToHash("StandTime");

        private static readonly int MoveState = Animator.StringToHash("Move");
        private static readonly int JumpState = Animator.StringToHash("Jump");
        private static readonly int BigJumpState = Animator.StringToHash("BigJump");
        private static readonly int FallState = Animator.StringToHash("Fall");
        private static readonly int HangState = Animator.StringToHash("HangIdle");
        private static readonly int ShimmyLeftState = Animator.StringToHash("ShimmyLeft");
        private static readonly int ShimmyRightState = Animator.StringToHash("ShimmyRight");
        private static readonly int ClimbUpState = Animator.StringToHash("ClimbUp");
        private static readonly int ClimbStandState = Animator.StringToHash("ClimbStand");

        [Tooltip("Momiq's controller (on this object).")]
        [SerializeField] private MomiqController controller;
        [Tooltip("Same MomiqTuning asset the controller uses.")]
        [SerializeField] private MomiqTuning tuning;
        [Tooltip("Settings/MomiqAnimationTuning.")]
        [SerializeField] private MomiqAnimationTuning animationTuning;
        [Tooltip("Darkens the model while frozen (on this object).")]
        [SerializeField] private MomiqFreezeVisual freezeVisual;
        [Tooltip("Art/Characters/Momiq/Momiq.fbx. Empty = the grey capsule stays.")]
        [SerializeField] private GameObject modelPrefab;
        [Tooltip("Art/Characters/Momiq/Momiq.controller.")]
        [SerializeField] private RuntimeAnimatorController moves;
        [Tooltip("The model is put under this object (Visual).")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("The grey capsule and its nose. Hidden when the model is there.")]
        [SerializeField] private GameObject standIn;

        private Animator animator;
        private Transform model;
        private MomiqWeight weight;
        private Transform leftFoot, rightFoot;
        private float crouched; // how far the model is lowered so that a crouching Momiq has his feet on the ground
        private int current;
        private float airTime;
        private bool jumped;

        /// <summary>What his hands hold, also for the first part of a climb. Null = nothing.</summary>
        public GrabHold Hold { get; private set; }
        /// <summary>0 = hands follow the clip, 1 = hands on the branch.</summary>
        public float Grip { get; private set; }
        public float ShimmyBlend { get; private set; }
        public Vector3 HandPosition => controller.HandPosition;

        private void Awake()
        {
            if (controller == null || tuning == null || animationTuning == null || visualRoot == null)
            {
                Debug.LogError("MomiqAnimator: fill in Controller, Tuning, Animation Tuning and Visual Root.", this);
                enabled = false;
                return;
            }
            if (modelPrefab == null || moves == null)
            {
                Debug.Log("Momiq is the grey capsule: his model files are not in this copy of the project, or were put in while Unity was open. See Assets/_Project/Art/Characters/README.md.", this);
                enabled = false;
                return;
            }

            model = Instantiate(modelPrefab, visualRoot, false).transform;
            model.name = "Model";
            foreach (Transform t in model.GetComponentsInChildren<Transform>()) t.gameObject.layer = gameObject.layer;
            animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = moves;
            animator.applyRootMotion = false; // the game moves him, the clips play in place
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            model.gameObject.AddComponent<MomiqHands>().Set(this, animationTuning);
            weight = model.gameObject.AddComponent<MomiqWeight>();
            weight.Set(controller, animationTuning);
            model.gameObject.AddComponent<MomiqFeet>().Set(controller, tuning, animationTuning, weight);

            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (standIn != null) standIn.SetActive(false);
            if (freezeVisual != null) freezeVisual.UseRenderers(model.GetComponentsInChildren<Renderer>());
            current = MoveState;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            weight.Tick(dt);
            UpdateGrip(dt);
            bool hanging = controller.State == MomiqState.Hanging;
            if (!hanging) ShimmyBlend = 0f;
            else if (!controller.IsFrozen)
            {
                float target = Mathf.Abs(controller.ShimmyDirection) >= 0.01f ? 1f : 0f;
                ShimmyBlend = Mathf.MoveTowards(ShimmyBlend, target, dt / Mathf.Max(animationTuning.hangBlend, 0.01f));
            }

            // A frozen ornament is stiff: whatever he was doing stops, also in mid-air. Only a blend that has
            // already begun runs out (about 0.1 s), or he would stand there halfway between two poses.
            animator.speed = controller.IsFrozen && !animator.IsInTransition(0) ? 0f : 1f;
            if (controller.IsFrozen) return;

            switch (controller.State)
            {
                case MomiqState.Grounded: airTime = 0f; ShowSteps(dt); break;
                case MomiqState.Airborne: ShowAir(dt); break;
                case MomiqState.Hanging: airTime = 0f; ShowHanging(); break;
                case MomiqState.Climbing: airTime = 0f; ShowClimb(); break;
            }
            jumped &= controller.State == MomiqState.Airborne;
        }

        // At the end of a climb the clip draws him curled up in the air above the branch, because it was made for a wide
        // ledge. Here he crouches on the branch and stands up from there.
        private void LateUpdate()
        {
            if (leftFoot == null || rightFoot == null || Time.deltaTime <= 0f || controller.IsFrozen && crouched <= 0f) return;
            float target = 0f;
            if (controller.State == MomiqState.Climbing && controller.ClimbProgress > tuning.climbRiseFraction * 0.7f)
            {
                float soles = Mathf.Min(leftFoot.position.y, rightFoot.position.y) - animationTuning.ankleHeight;
                target = Mathf.Clamp(soles - controller.transform.position.y, 0f, animationTuning.crouchMax);
            }
            crouched = Mathf.MoveTowards(crouched, target, animationTuning.crouchSpeed * Time.deltaTime);
            if (crouched > 0f) model.position += Vector3.down * crouched; // UpdateGrip puts it back next frame
        }

        private void ShowSteps(float dt)
        {
            float speed = controller.GroundTravelSpeed;
            animator.SetFloat(SpeedId, speed, animationTuning.speedSmoothing, dt);

            // His legs keep up with the ground: the clip plays faster the faster he goes.
            float blend = Mathf.InverseLerp(tuning.walkSpeed, tuning.runSpeed, speed);
            float natural = Mathf.Lerp(animationTuning.walkClipSpeed, animationTuning.runClipSpeed, blend);
            float moving = Mathf.InverseLerp(0f, tuning.walkSpeed, speed);
            animator.SetFloat(PaceId, Mathf.Lerp(1f, Mathf.Clamp(speed / natural, 1f, animationTuning.maxPace), moving));
            Play(MoveState, animationTuning.groundBlend);
        }

        private void ShowAir(float dt)
        {
            airTime += dt;
            if (!jumped && controller.Velocity.y > animationTuning.jumpMinRise)
            {
                jumped = true;
                Play(controller.LeaptOffSwing ? BigJumpState : JumpState, animationTuning.jumpBlend);
                return;
            }
            // The somersault off a bauble plays to its end; an ordinary jump turns into a fall at the top.
            if (current == BigJumpState && !Finished(BigJumpState)) return;
            if (current == JumpState && controller.Velocity.y > 0f) return;
            if (airTime >= animationTuning.airDelay) Play(FallState, animationTuning.fallBlend);
        }

        private void ShowHanging()
        {
            float side = controller.ShimmyDirection;
            if (Mathf.Abs(side) < 0.01f) { Play(HangState, animationTuning.hangBlend); return; }
            animator.SetFloat(ShimmyPaceId, Mathf.Clamp(Mathf.Abs(side) * tuning.shimmySpeed / animationTuning.shimmyClipSpeed, 0.5f, animationTuning.maxPace));
            Play(side < 0f ? ShimmyLeftState : ShimmyRightState, animationTuning.hangBlend);
        }

        // Pull up while he rises, stand up while he steps onto the top. Both follow the game's own climb.
        private void ShowClimb()
        {
            float p = controller.ClimbProgress, rise = tuning.climbRiseFraction;
            bool rising = p < rise;
            // Two separate clocks: the pull-up must hold its last pose while it blends into standing up.
            animator.SetFloat(ClimbTimeId, Mathf.Clamp01(p / rise));
            animator.SetFloat(StandTimeId, Mathf.Clamp01((p - rise) / (1f - rise)));
            Play(rising ? ClimbUpState : ClimbStandState, animationTuning.climbBlend);
        }

        private void UpdateGrip(float dt)
        {
            bool hanging = controller.State == MomiqState.Hanging;
            if (hanging) Hold = controller.CurrentHold;
            float time = controller.State == MomiqState.Climbing ? tuning.climbUpDuration * tuning.climbRiseFraction : animationTuning.gripBlend;
            Grip = Mathf.MoveTowards(Grip, hanging ? 1f : 0f, dt / Mathf.Max(time, 0.01f));
            // A respawn takes him away at once; fading out would pull his body and arms toward the old hold.
            if (Hold != null && !hanging && (!Hold.IsValid || HoldDistance() > animationTuning.letGoDistance)) Grip = 0f;
            if (Grip <= 0f) Hold = null;

            ISwingHold swing = Hold != null && Hold.IsValid ? Hold.Swing : null;
            Vector3 hangOffset = swing != null ? animationTuning.capBodyOffset : animationTuning.hangBodyOffset;
            model.localPosition = Vector3.Lerp(Vector3.down * animationTuning.sink, hangOffset, Grip);
            model.localRotation = Quaternion.Slerp(weight.Lean, Quaternion.identity, Grip);
            if (swing == null)
            {
                if (Hold == null || !Hold.IsValid) return;
                // His legs swing under the branch: he turns around his hands.
                Vector3 hands = Hold.PointAt(Hold.ClosestT(model.position));
                model.RotateAround(hands, visualRoot.right, -weight.Swing * Grip);
                return;
            }
            // On a bauble the game keeps him upright beside the glass. He is drawn lying against it,
            // and he leans with it as it swings.
            Vector3 cap = Hold.PointAt(0f);
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, swing.Tilt, Grip);
            Quaternion lean = visualRoot.rotation * Quaternion.Euler(animationTuning.capLean * Grip, 0f, 0f);
            model.SetPositionAndRotation(cap + tilt * (model.position - cap), tilt * lean);
        }

        private float HoldDistance()
        {
            Vector3 feet = controller.transform.position;
            return Vector3.Distance(feet, Hold.PointAt(Hold.ClosestT(feet)));
        }

        private bool Finished(int state)
        {
            if (animator.IsInTransition(0)) return false;
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash != state || info.normalizedTime >= 1f;
        }

        private void Play(int state, float blend)
        {
            if (state == current) return;
            current = state;
            animator.CrossFadeInFixedTime(state, blend, 0, 0f);
        }
    }
}
