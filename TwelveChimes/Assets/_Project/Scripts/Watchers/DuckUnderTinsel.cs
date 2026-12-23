using TwelveChimes.World;
using UnityEngine;
using UnityEngine.AI;

namespace TwelveChimes.Watchers
{
    /// <summary>
    /// Laylo is taller than her own tinsels hang (Phase 8), and they cross her running loop round the tree. So she
    /// ducks under them. Only her body and head get lower: her route, her speed and when she glances stay the same.
    /// If she stops right under a tinsel, she stays down, also while she glances.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class DuckUnderTinsel : MonoBehaviour
    {
        [Tooltip("Drag Settings/KidTuning here.")]
        [SerializeField] private KidTuning tuning;
        [Tooltip("Her body (the capsule). It gets shorter.")]
        [SerializeField] private Transform body;
        [Tooltip("Her head. It comes down with the body.")]
        [SerializeField] private Transform head;
        [Tooltip("The tinsels she ducks under.")]
        [SerializeField] private TinselStrand[] strands;

        private const int LookAheadSteps = 3; // places on her way where she looks for a tinsel overhead

        private NavMeshAgent agent;
        private Vector3 headStand, bodyStandPos, bodyStandScale;
        private float standingHeight; // the top of her head above the floor
        private float drop;

        /// <summary>How far she is ducking at the moment (units).</summary>
        public float Drop => drop;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            var face = head != null ? head.GetComponentInChildren<Renderer>() : null;
            if (tuning == null || body == null || face == null || strands == null || strands.Length == 0)
            {
                Debug.LogError("DuckUnderTinsel: fill in Tuning, Body, Head (with a mesh) and the Strands.", this);
                enabled = false;
                return;
            }
            headStand = head.localPosition;
            bodyStandPos = body.localPosition;
            bodyStandScale = body.localScale;
            standingHeight = face.bounds.max.y - transform.position.y;
        }

        private void LateUpdate()
        {
            float ceiling = float.PositiveInfinity;
            Vector3 ahead = agent.velocity * tuning.duckLead;
            for (int i = 0; i <= LookAheadSteps; i++)
                foreach (TinselStrand strand in strands)
                    ceiling = Mathf.Min(ceiling, strand.UndersideOver(transform.position + ahead * ((float)i / LookAheadSteps), tuning.duckRoom));

            float room = ceiling - tuning.duckGap - transform.position.y;
            float target = Mathf.Clamp(standingHeight - room, 0f, tuning.duckMax);
            if (Mathf.Approximately(target, drop)) return;
            drop = Mathf.MoveTowards(drop, target, tuning.duckSpeed * Time.deltaTime);

            // As the guest sits down: the head comes down, the feet stay, and the body in between gets shorter.
            // (A capsule primitive is 2 units tall, so its scale is half its height.)
            head.localPosition = headStand - Vector3.up * drop;
            float feet = bodyStandPos.y - bodyStandScale.y;
            float halfHeight = bodyStandScale.y - drop * 0.5f;
            body.localScale = new Vector3(bodyStandScale.x, halfHeight, bodyStandScale.z);
            body.localPosition = new Vector3(bodyStandPos.x, feet + halfHeight, bodyStandPos.z);
        }
    }
}
