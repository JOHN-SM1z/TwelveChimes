using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The twelve chimes as a row of marks at the top of the screen: eleven dots and a star. Each fills up until its
    /// chime strikes, then stays lit. So the player sees how long he still has to hold out, also without sound.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ChimesUI : MonoBehaviour
    {
        [SerializeField] private Finale finale;
        [Tooltip("The marks' filled images, first chime first. Image Type = Filled.")]
        [SerializeField] private Image[] marks;
        [SerializeField] private Color fillingColor = new Color(1f, 1f, 1f, 0.55f);
        [SerializeField] private Color struckColor = new Color(1f, 0.85f, 0.35f);
        [Tooltip("Extra size when a chime strikes, and how long it takes to calm down (s).")]
        [SerializeField] private float popScale = 0.7f;
        [SerializeField] private float popTime = 0.5f;
        [Tooltip("The star keeps pulsing while it listens: extra size, and times per second.")]
        [SerializeField] private float listenScale = 0.35f;
        [SerializeField] private float listenHz = 1f;
        [SerializeField] private float fadeTime = 0.4f;

        private CanvasGroup group;
        private int shown;
        private float struckAt = float.NegativeInfinity;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            if (finale != null && marks != null && marks.Length == Finale.Chimes) return;
            Debug.LogError($"ChimesUI: fill in Finale and {Finale.Chimes} Marks.", this);
            enabled = false;
        }

        private void Update()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, finale.Running ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
            if (finale.Count != shown)
            {
                if (finale.Count > shown) struckAt = Time.time;
                shown = finale.Count;
            }
            float pop = 1f - Mathf.Clamp01((Time.time - struckAt) / popTime);
            for (int i = 0; i < marks.Length; i++)
            {
                bool struck = i < shown;
                marks[i].fillAmount = struck ? 1f : i == shown ? finale.ToNext01 : 0f;
                marks[i].color = struck ? struckColor : fillingColor;
                float size = i == shown - 1 ? 1f + popScale * pop : 1f;
                if (i == marks.Length - 1 && finale.StarListens) size += listenScale * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * listenHz * Time.time));
                marks[i].transform.parent.localScale = Vector3.one * size;
            }
        }
    }
}
