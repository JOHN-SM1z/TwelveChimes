using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Falling off the room detour (Phase 8) away from the tree. Below is only the floor, about 44 u down, so instead of
    /// starting again from the gifts it counts as falling off, like running out of grip: back to the last checkpoint
    /// (GameEvents.RaiseFellOff). Near the tree a fall stays an ordinary fall, because the branches below may catch him.
    /// So does a fall that ends on another part of the detour.
    /// </summary>
    public class DetourFall : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here.")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("Everything Momiq can stand on or hang from on the detour: the parent objects of the strands and of the cabinet.")]
        [SerializeField] private Transform[] parts;
        [Tooltip("The tree's trunk. Falls nearer to it than Fall Return Away From Trunk are left alone.")]
        [SerializeField] private Transform trunk;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private bool armed;
        private float leftAtHeight;

        private void Awake()
        {
            if (tuning == null || trunk == null || parts == null || parts.Length == 0)
            {
                Debug.LogError($"DetourFall on '{name}': fill in Tuning, Trunk and Parts.", this);
                enabled = false;
            }
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        // Running out of grip over the floor already sends him back; don't send him twice.
        private void OnEnable() => GameEvents.OnFellOff += Disarm;
        private void OnDisable() => GameEvents.OnFellOff -= Disarm;
        private void Disarm() => armed = false;

        private void Update()
        {
            if (momiq == null) return;
            if (momiq.State != MomiqState.Airborne)
            {
                Collider under = null;
                if (momiq.State == MomiqState.Grounded) under = momiq.GroundCollider;
                else if (momiq.CurrentHold != null) under = momiq.CurrentHold.Collider;
                armed = OnDetour(under);
                if (armed) leftAtHeight = momiq.transform.position.y;
                return;
            }

            if (!armed) return;
            Vector3 away = momiq.transform.position - trunk.position;
            away.y = 0f;
            if (away.magnitude < tuning.fallReturnAwayFromTrunk) return;
            if (momiq.transform.position.y > leftAtHeight - tuning.fallReturnDrop) return;
            // From a shelf onto the counter below: he lands on the detour, so he hasn't fallen off it.
            if (Physics.Raycast(momiq.transform.position, Vector3.down, out RaycastHit below, leftAtHeight, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && OnDetour(below.collider)) return;
            armed = false;
            GameEvents.RaiseFellOff();
        }

        private bool OnDetour(Collider c)
        {
            if (c == null) return false;
            foreach (Transform part in parts)
                if (part != null && c.transform.IsChildOf(part)) return true;
            return false;
        }
    }
}
