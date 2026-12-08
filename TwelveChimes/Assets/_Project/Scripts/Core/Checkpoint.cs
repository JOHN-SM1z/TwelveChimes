using TwelveChimes.Player;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// A trigger box. When Momiq walks into it, it becomes his respawn point, but only if
    /// its Order is higher than the current one, so falling past an old checkpoint never
    /// sends him backwards.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("Higher = further up the climb. The highest one touched wins.")]
        [SerializeField] private int order;
        [Tooltip("Where Momiq's feet are placed on respawn. Empty = this object's position.")]
        [SerializeField] private Transform spawnPoint;

        public int Order => order;
        public Transform SpawnPoint => spawnPoint != null ? spawnPoint : transform;

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponent<MomiqController>() == null) return;
            if (CheckpointManager.Instance != null) CheckpointManager.Instance.Reach(this);
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.6f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawSphere(SpawnPoint.position, 0.3f);
        }
    }
}
