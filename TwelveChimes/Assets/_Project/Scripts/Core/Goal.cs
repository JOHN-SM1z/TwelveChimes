using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>The star. It only answers on the twelfth chime (Finale); touching it then ends the climb.</summary>
    [RequireComponent(typeof(Collider))]
    public class Goal : MonoBehaviour
    {
        [Tooltip("The midnight finale, which says when the star listens. Empty = it always does.")]
        [SerializeField] private Finale finale;

        private bool reached;
        private bool Listens => finale == null || finale.StarListens;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (reached || other.GetComponent<MomiqController>() == null) return;
            if (Listens) Touch();
            else GameEvents.RaiseStarTooEarly();
        }

        // Already touching it when the twelfth chime strikes counts too.
        private void OnTriggerStay(Collider other)
        {
            if (!reached && Listens && other.GetComponent<MomiqController>() != null) Touch();
        }

        private void Touch()
        {
            reached = true;
            GameEvents.RaiseGoalReached();
        }
    }
}
