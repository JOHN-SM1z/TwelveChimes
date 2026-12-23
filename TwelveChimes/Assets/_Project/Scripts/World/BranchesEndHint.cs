using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Up to here the way was always the next branch. Where they stop, the hint line says that the tinsel leads on
    /// (ControlHintsUI, for as long as he stands there), until he has found the tinsel.
    /// </summary>
    public class BranchesEndHint : MonoBehaviour
    {
        [Tooltip("Drag Settings/DetourTuning here (Finding the way).")]
        [SerializeField] private DetourTuning tuning;
        [Tooltip("The last branch, and the dead ends that can be reached from it.")]
        [SerializeField] private Transform[] lastBranches;
        [Tooltip("The tinsel that leads on.")]
        [SerializeField] private Transform wayOn;
        [Tooltip("Momiq. Empty = found automatically.")]
        [SerializeField] private MomiqController momiq;

        private float stoodFor;
        private bool found; // he has been on the tinsel

        /// <summary>He stands where the branches stop and has not found the tinsel yet (ControlHintsUI says where to go).</summary>
        public bool Waiting => !found && stoodFor >= tuning.branchesEndHintAfter;

        private void Awake()
        {
            if (tuning != null && wayOn != null && lastBranches != null && lastBranches.Length > 0) return;
            Debug.LogError("BranchesEndHint: fill in Tuning, Last Branches and Way On.", this);
            enabled = false;
        }

        private void Start()
        {
            if (momiq == null) momiq = FindAnyObjectByType<MomiqController>();
        }

        private void Update()
        {
            if (momiq == null || momiq.State != MomiqState.Grounded || momiq.GroundCollider == null) return;
            Transform under = momiq.GroundCollider.transform;
            if (under.IsChildOf(wayOn)) { found = true; enabled = false; return; }
            stoodFor = OnLastBranch(under) ? stoodFor + Time.deltaTime : 0f;
        }

        private bool OnLastBranch(Transform under)
        {
            foreach (Transform branch in lastBranches)
                if (branch != null && under.IsChildOf(branch)) return true;
            return false;
        }
    }
}
