using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>The star. Touching it ends the prototype climb.</summary>
    [RequireComponent(typeof(Collider))]
    public class Goal : MonoBehaviour
    {
        private bool reached;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (reached || other.GetComponent<MomiqController>() == null) return;
            reached = true;
            GameEvents.RaiseGoalReached();
        }
    }
}
