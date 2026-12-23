using System;
using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Momiq's grip (0–100). Hanging drains it, hanging while frozen drains it faster,
    /// standing refills it. An assist in the menu makes every loss smaller. Heat (a lit garland bulb) drains it everywhere. At 0 he lets go. This is what turns "freeze when watched"
    /// from a free action into a choice.
    /// </summary>
    [RequireComponent(typeof(MomiqController))]
    public class GripSystem : MonoBehaviour
    {
        [Tooltip("Same MomiqTuning asset the controller uses.")]
        [SerializeField] private MomiqTuning tuning;
        [Tooltip("Layers that count as 'something to land on' for the safety-net check.")]
        [SerializeField] private LayerMask groundLayers = (1 << 8) | (1 << 11);

        private MomiqController controller;
        private float lastReported = -1f;

        public float Grip { get; private set; }
        public float Grip01 => tuning != null && tuning.gripMax > 0f ? Grip / tuning.gripMax : 0f;
        public bool IsLow => tuning != null && Grip <= tuning.gripLowWarning;

        /// <summary>Grip lost per second to heat right now. The Garland sets it; 0 = not in the heat.</summary>
        public float HeatDrain { get; set; }

        private static float Assist => GameSettings.Current.gripLoss;

        /// <summary>Grip as 0–1, sent whenever it changes. For the grip ring.</summary>
        public event Action<float> OnGripChanged;

        private void Awake()
        {
            controller = GetComponent<MomiqController>();
            if (tuning == null)
            {
                Debug.LogError("GripSystem: the Tuning field is empty. Drag Settings/MomiqTuning into it.", this);
                enabled = false;
                return;
            }
            Grip = tuning.gripMax;
        }

        private void OnEnable() => controller.StateChanged += HandleStateChanged;
        private void OnDisable() => controller.StateChanged -= HandleStateChanged;

        private void Start() => Report();

        private void Update()
        {
            float dt = Time.deltaTime;
            if (HeatDrain > 0f)
            {
                Grip = Mathf.Max(0f, Grip - HeatDrain * Assist * dt);
                if (Grip <= 0f) controller.GrabAllowed = false; // same rule as letting go: no grab with empty hands
            }
            switch (controller.State)
            {
                case MomiqState.Hanging:
                    float drain = controller.IsFrozen ? tuning.gripDrainHangingFrozen : tuning.gripDrainHanging;
                    Grip = Mathf.Max(0f, Grip - drain * Assist * dt);
                    if (Grip <= 0f) RunOutOfGrip();
                    break;

                case MomiqState.Grounded when HeatDrain <= 0f:
                    Grip = Mathf.Min(tuning.gripMax, Grip + tuning.gripRefillStanding * dt);
                    if (!controller.GrabAllowed && Grip >= tuning.gripRegrabMinimum) controller.GrabAllowed = true;
                    break;
            }
            Report();
        }

        private void HandleStateChanged(MomiqState state)
        {
            if (state == MomiqState.Climbing) Grip = Mathf.Max(0f, Grip - tuning.gripClimbUpCost * Assist);
        }

        private void RunOutOfGrip()
        {
            controller.Drop();
            controller.GrabAllowed = false; // no instant re-grab: stops a fall-grab-fall loop
            GameEvents.RaiseGripEmpty();

            // Nothing below to land on: respawn rather than fall forever.
            Vector3 origin = transform.position + Vector3.up * 0.5f;
            if (!Physics.Raycast(origin, Vector3.down, tuning.gripSafetyNetDistance, groundLayers, QueryTriggerInteraction.Ignore))
                GameEvents.RaiseFellOff();
        }

        /// <summary>Take grip away at once (needle tips). If he is hanging and it hits 0, he lets go.</summary>
        public void LoseGrip(float amount)
        {
            Grip = Mathf.Max(0f, Grip - amount * Assist);
            if (Grip <= 0f && controller.State == MomiqState.Hanging) RunOutOfGrip();
            Report();
        }

        /// <summary>Full grip and grabbing allowed again. Used on respawn.</summary>
        public void ResetGrip()
        {
            Grip = tuning.gripMax;
            controller.GrabAllowed = true;
            Report();
        }

        private void Report()
        {
            float g = Grip01;
            if (Mathf.Approximately(g, lastReported)) return;
            lastReported = g;
            OnGripChanged?.Invoke(g);
        }
    }
}
