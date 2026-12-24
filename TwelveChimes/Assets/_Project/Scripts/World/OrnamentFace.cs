using TwelveChimes.Player;
using TwelveChimes.UI;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The painted face of a talking ornament. The mouth moves while the subtitles show a line of his, the eyes blink, and
    /// he turns on his string toward Momiq when Momiq is near. A picture only: when he talks is up to TalkingOrnament and
    /// the story scenes.
    /// </summary>
    public class OrnamentFace : MonoBehaviour
    {
        [Tooltip("His name as it stands in the subtitles.")]
        [SerializeField] private string speaker;
        [Tooltip("What turns toward Momiq (round its upright axis). Empty = he keeps looking the same way.")]
        [SerializeField] private Transform turns;
        [SerializeField] private Transform[] eyes;
        [Tooltip("The closed mouth, a painted smile.")]
        [SerializeField] private Transform[] smiles;
        [Tooltip("The open mouth. Opens and closes by its height.")]
        [SerializeField] private Transform[] mouths;
        [Tooltip("He notices Momiq within this distance (units).")]
        [SerializeField] private float near = 16f;
        [Tooltip("He turns this far from where he hangs (degrees), and this fast (seconds to get there).")]
        [SerializeField] private float turnMost = 75f, turnTime = 0.6f;
        [Tooltip("How far he rocks on his string while he talks (degrees).")]
        [SerializeField] private float rock = 3f;

        private MomiqController momiq;
        private Quaternion hangs;
        private Vector3 eyeSize, mouthSize;
        private float turn, turnSpeed, open, blinkAt, rocking;

        private void Awake()
        {
            momiq = FindAnyObjectByType<MomiqController>();
            if (turns != null) hangs = turns.localRotation;
            eyeSize = eyes[0].localScale;
            mouthSize = mouths[0].localScale;
            blinkAt = Time.time + Random.Range(1f, 4f);
        }

        private void LateUpdate()
        {
            bool talks = SubtitleUI.Speaks(speaker);
            float t = Time.time;
            // Two waves that never fit together look more like syllables than like a machine.
            float want = talks ? Mathf.Clamp01(0.15f + 0.6f * Mathf.Abs(Mathf.Sin(t * 9.1f)) + 0.35f * Mathf.Sin(t * 5.3f)) : 0f;
            open = Mathf.MoveTowards(open, want, Time.deltaTime * 9f);
            bool shut = open < 0.06f;
            foreach (Transform m in mouths)
            {
                if (m.gameObject.activeSelf == shut) m.gameObject.SetActive(!shut);
                m.localScale = new Vector3(mouthSize.x * Mathf.Lerp(1f, 0.82f, open), mouthSize.y * Mathf.Max(open, 0.06f), mouthSize.z);
            }
            foreach (Transform s in smiles) if (s.gameObject.activeSelf != shut) s.gameObject.SetActive(shut);

            const float blink = 0.13f;
            float since = t - blinkAt, lid = since < 0f || since > blink ? 1f : Mathf.Lerp(0.08f, 1f, Mathf.Abs(since / blink * 2f - 1f));
            if (since > blink) blinkAt = t + Random.Range(1.6f, 5f);
            foreach (Transform e in eyes) e.localScale = new Vector3(eyeSize.x, eyeSize.y * lid, eyeSize.z);

            if (turns == null) return;
            float to = 0f;
            Vector3 way = momiq == null ? Vector3.zero : momiq.transform.position - turns.position;
            if (way.magnitude < near)
            {
                way.y = 0f;
                Vector3 front = turns.parent.rotation * hangs * Vector3.forward;
                front.y = 0f;
                if (way.sqrMagnitude > 0.2f) to = Mathf.Clamp(Vector3.SignedAngle(front, way, Vector3.up), -turnMost, turnMost);
            }
            turn = Mathf.SmoothDampAngle(turn, to, ref turnSpeed, turnTime);
            rocking = Mathf.MoveTowards(rocking, talks ? 1f : 0f, Time.deltaTime * 1.5f);
            turns.localRotation = Quaternion.Euler(0f, turn, 0f) * hangs * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.1f) * rock * rocking);
        }
    }
}
