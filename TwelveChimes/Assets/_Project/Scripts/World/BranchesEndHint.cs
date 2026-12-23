using TwelveChimes.Core;
using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Up to here the way was always the next branch. Where they stop, a message says that the tinsel leads on (GameEvents.OnBranchesEnd).
    /// Only once per evening, only after he has stood there for a moment, and not if he has found the tinsel by himself.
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
            if (under.IsChildOf(wayOn)) { enabled = false; return; }
            stoodFor = OnLastBranch(under) ? stoodFor + Time.deltaTime : 0f;
            if (stoodFor < tuning.branchesEndHintAfter) return;
            GameEvents.RaiseBranchesEnd(this);
            enabled = false;
        }

        private bool OnLastBranch(Transform under)
        {
            foreach (Transform branch in lastBranches)
                if (branch != null && under.IsChildOf(branch)) return true;
            return false;
        }
    }
}
