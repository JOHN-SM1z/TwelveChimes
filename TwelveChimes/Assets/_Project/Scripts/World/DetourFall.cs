using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Falls that would cost far too much count as falling off, like running out of grip: back to the last checkpoint
    /// (GameEvents.RaiseFellOff). There are two:
    /// - Off the room detour (Phase 8), unless another part of it is below, or near the tree a branch.
    /// - Down the tree past the place where branches are left out for the detour. There is no way back up there but the whole
    ///   detour again, and that from every later hour too.
    /// </summary>
    public class DetourFall : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here.")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("Everything Momiq can stand on or hang from on the detour: the parent objects of the strands and of the cabinet.")]
        [SerializeField] private Transform[] parts;
        [Tooltip("The tree's trunk. Nearer to it than Fall Return Away From Trunk, a branch below counts as a landing.")]
        [SerializeField] private Transform trunk;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("The height (units) where branches are left out of the tree. Falling past it from above counts as falling off. 0 = the tree has no gap.")]
        [SerializeField] private float gapHeight;

        private const float CatchReach = 0.8f; // how far to the side a part can be and still catch him (u)

        private bool leftDetour;                                // what he stood on or hung from last was part of the detour
        private float leftAtHeight = float.NegativeInfinity;    // and how high he was then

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

        // Running out of grip over the floor already sends him back; don't send him twice. And after a respawn he starts anew.
        private void OnEnable()
        {
            GameEvents.OnFellOff += Forget;
            GameEvents.OnRespawned += Forget;
        }

        private void OnDisable()
        {
            GameEvents.OnFellOff -= Forget;
            GameEvents.OnRespawned -= Forget;
        }

        private void Forget()
        {
            leftDetour = false;
            leftAtHeight = float.NegativeInfinity;
        }

        private void Update()
        {
            if (momiq == null) return;
            if (momiq.State != MomiqState.Airborne)
            {
                Collider under = null;
                if (momiq.State == MomiqState.Grounded) under = momiq.GroundCollider;
                else if (momiq.CurrentHold != null) under = momiq.CurrentHold.Collider;
                leftDetour = OnDetour(under);
                leftAtHeight = momiq.transform.position.y;
                return;
            }
            Vector3 away = momiq.transform.position - trunk.position;
            away.y = 0f;
            bool nearTree = away.magnitude < tuning.fallReturnAwayFromTrunk;
            if (FellThroughGap(nearTree) || FellOffDetour(nearTree)) GameEvents.RaiseFellOff();
        }

        // Out in the room this height means nothing: from the high shelf down to the counter he is still on the detour.
        private bool FellThroughGap(bool nearTree) =>
            gapHeight > 0f && leftAtHeight > gapHeight && momiq.transform.position.y < gapHeight && (nearTree || !leftDetour);

        private bool FellOffDetour(bool nearTree)
        {
            if (!leftDetour || momiq.transform.position.y > leftAtHeight - tuning.fallReturnDrop) return false;
            // From a shelf onto the counter, or from one carpet row to a lower one: he lands on the detour or can still catch
            // it, so he hasn't fallen off it. As wide as his reach, because hanging he is beside the row, not above it.
            bool somethingBelow = Physics.SphereCast(momiq.transform.position + Vector3.up * CatchReach, CatchReach, Vector3.down,
                out RaycastHit below, leftAtHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return !somethingBelow || !OnDetour(below.collider) && !(nearTree && below.collider.CompareTag("Branch"));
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
