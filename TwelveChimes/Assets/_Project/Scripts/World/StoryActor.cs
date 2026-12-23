using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// Somebody who only plays in a story scene (Dad at the door, Laylo at 7 PM): walks in a straight line, turns,
    /// and looks at a point. Has no Watcher, so nobody here can see Momiq.
    /// </summary>
    public class StoryActor : MonoBehaviour
    {
        [SerializeField] private Transform head;
        [Tooltip("How fast they turn (higher = faster).")]
        [SerializeField] private float turnSharpness = 6f;
        [Tooltip("Small up and down while walking (units), and steps per second.")]
        [SerializeField] private float stepHeight = 1.5f;
        [SerializeField] private float stepsPerSecond = 2.5f;

        private const float RiseSpeed = 60f; // units per second, for getting up from her knees

        private Vector3 spot, lookPoint;
        private float speed, walked, ground;

        public bool Arrived => (Flat(transform.position) - Flat(spot)).sqrMagnitude < 0.01f;

        private void Awake()
        {
            if (head != null) return;
            Debug.LogError("StoryActor: fill in Head.", this);
            enabled = false;
        }

        /// <summary>Is there at once. The height of <paramref name="where"/> counts too: below the floor = kneeling.</summary>
        public void StandAt(Vector3 where, Vector3 lookAt)
        {
            spot = where;
            ground = where.y;
            lookPoint = lookAt;
            transform.SetPositionAndRotation(where, Facing(lookAt));
            head.rotation = Quaternion.LookRotation(lookAt - head.position);
        }

        /// <summary>Walks there, then looks at <paramref name="lookAt"/>.</summary>
        public void WalkTo(Vector3 where, float unitsPerSecond, Vector3 lookAt)
        {
            spot = where;
            speed = unitsPerSecond;
            lookPoint = lookAt;
        }

        private void Update()
        {
            float turn = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
            ground = Mathf.MoveTowards(ground, spot.y, RiseSpeed * Time.deltaTime);
            if (!Arrived)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Facing(spot), turn);
                head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.identity, turn);
                walked += Time.deltaTime;
                Vector3 next = Vector3.MoveTowards(Flat(transform.position), Flat(spot), speed * Time.deltaTime);
                next.y = ground + stepHeight * Mathf.Abs(Mathf.Sin(Mathf.PI * stepsPerSecond * walked));
                transform.position = next;
                return;
            }
            transform.position = new Vector3(spot.x, ground, spot.z);
            transform.rotation = Quaternion.Slerp(transform.rotation, Facing(lookPoint), turn);
            head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(lookPoint - head.position), turn);
        }

        private Quaternion Facing(Vector3 point)
        {
            Vector3 flat = Flat(point) - Flat(transform.position);
            return flat.sqrMagnitude < 0.01f ? transform.rotation : Quaternion.LookRotation(flat);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
