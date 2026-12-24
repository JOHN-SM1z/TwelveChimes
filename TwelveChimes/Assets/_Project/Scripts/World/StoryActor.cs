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

        [Tooltip("On their knees the head comes this far forward and down (units), and these hands are folded. Empty = the arms hang.")]
        [SerializeField] private Vector3 lean;
        [SerializeField] private GameObject[] foldedHands;

        private const float KneelsBelow = 20f; // units under the floor: all the way down on their knees
        private const float RiseSpeed = 60f; // units per second, for getting up from her knees

        private Vector3 spot, lookPoint, headAt;
        private float speed, walked, ground;

        public bool Arrived => (Flat(transform.position) - Flat(spot)).sqrMagnitude < 0.01f;

        private void Awake()
        {
            if (head != null) { headAt = head.localPosition; return; }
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
            Bend();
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
            Bend();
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

        private void Bend()
        {
            float knees = Mathf.InverseLerp(0f, -KneelsBelow, ground);
            head.localPosition = headAt + lean * knees;
            if (foldedHands != null) foreach (GameObject hand in foldedHands) if (hand != null && hand.activeSelf != knees > 0.9f) hand.SetActive(knees > 0.9f);
        }

        private Quaternion Facing(Vector3 point)
        {
            Vector3 flat = Flat(point) - Flat(transform.position);
            return flat.sqrMagnitude < 0.01f ? transform.rotation : Quaternion.LookRotation(flat);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
