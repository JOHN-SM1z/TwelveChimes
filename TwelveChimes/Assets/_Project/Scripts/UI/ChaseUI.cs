using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.UI
{
    /// <summary>
    /// How close Mosh is while he chases Momiq up the tree: a cat's face that climbs a line toward a white
    /// dot (Momiq). The camera looks at Momiq, so the player rarely sees the cat below him.
    /// The mark on the line is where he leaps. In the wiggle the face shakes and grows (not only colour).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ChaseUI : MonoBehaviour
    {
        [Tooltip("Mosh's chase.")]
        [SerializeField] private CatChase chase;
        [Tooltip("The line. Its top end is Momiq, its bottom end is where the chase starts.")]
        [SerializeField] private RectTransform line;
        [Tooltip("The cat's face, a child of the line.")]
        [SerializeField] private UnityEngine.UI.Image face;
        [Tooltip("The mark where he leaps, a child of the line.")]
        [SerializeField] private RectTransform leapMark;
        [SerializeField] private Color calmColor = Color.white;
        [SerializeField] private Color leapColor = new Color(1f, 0.35f, 0.2f);
        [Tooltip("Shake in the wiggle: degrees, times per second, and extra size.")]
        [SerializeField] private float shakeAngle = 18f;
        [SerializeField] private float shakeHz = 7f;
        [SerializeField] private float shakeScale = 0.4f;
        [Tooltip("Fade in / out time (s).")]
        [SerializeField] private float fadeTime = 0.3f;

        private CanvasGroup group;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            if (chase != null && line != null && face != null && leapMark != null) return;
            Debug.LogError("ChaseUI: fill in Chase, Line, Face and Leap Mark.", this);
            enabled = false;
        }

        private void Update()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, chase.OnTrunk ? 1f : 0f, Time.deltaTime / Mathf.Max(fadeTime, 0.01f));
            if (!chase.OnTrunk) return;

            Place(leapMark, chase.Reach);
            Place(face.rectTransform, chase.Gap);
            bool leaps = chase.Phase == ChasePhase.Wiggling || chase.Phase == ChasePhase.Leaping;
            face.color = leaps ? leapColor : calmColor;
            face.rectTransform.localScale = Vector3.one * (leaps ? 1f + shakeScale : 1f);
            face.rectTransform.localRotation = Quaternion.Euler(0f, 0f, leaps ? shakeAngle * Mathf.Sin(Time.time * shakeHz * Mathf.PI * 2f) : 0f);
        }

        private void Place(RectTransform what, float below) =>
            what.anchoredPosition = new Vector2(0f, -Mathf.Clamp01(below / chase.StartBelow) * line.rect.height);
    }
}
