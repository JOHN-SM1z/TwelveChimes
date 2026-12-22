using TwelveChimes.Player;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// A ring that floats beside Momiq and empties as grip drains. Hidden when grip is full
    /// and he is not hanging. When grip is low it turns amber AND pulses, so the warning
    /// does not rely on colour alone. In the heat of a garland bulb it trembles.
    /// </summary>
    public class GripRingUI : MonoBehaviour
    {
        [Tooltip("Momiq's grip system.")]
        [SerializeField] private GripSystem grip;
        [Tooltip("Momiq's controller (to know when he is hanging).")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("The filled ring image (Image Type: Filled, Radial 360).")]
        [SerializeField] private Image fill;
        [Tooltip("CanvasGroup on the ring, used to fade it in and out.")]
        [SerializeField] private CanvasGroup group;
        [Tooltip("Camera used to place the ring next to Momiq. Empty = Main Camera.")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Where the ring sits relative to Momiq's feet, in world units.")]
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.4f, 0f);
        [Tooltip("Normal ring colour.")]
        [SerializeField] private Color normalColor = Color.white;
        [Tooltip("Colour when grip is low.")]
        [SerializeField] private Color lowColor = new Color(1f, 0.6f, 0.1f);
        [Tooltip("How fast the ring fades in/out (alpha per second).")]
        [SerializeField] private float fadeSpeed = 4f;
        [Tooltip("Low-grip pulse speed (pulses per second) and size (extra scale).")]
        [SerializeField] private float lowPulseHz = 3f;
        [SerializeField] private float lowPulseScale = 0.15f;
        [Tooltip("In the heat the ring trembles: how far (share of its size) and how fast.")]
        [SerializeField] private float heatTremble = 0.12f;
        [SerializeField] private float heatTrembleSpeed = 14f;

        private RectTransform rect;

        private void Awake()
        {
            rect = (RectTransform)transform;
            if (grip == null || momiq == null || fill == null || group == null)
            {
                Debug.LogError("GripRingUI: fill in Grip, Momiq, Fill and Group.", this);
                enabled = false;
            }
        }

        private void OnEnable() { if (grip != null) grip.OnGripChanged += HandleGrip; }
        private void OnDisable() { if (grip != null) grip.OnGripChanged -= HandleGrip; }

        private void Start()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            HandleGrip(grip.Grip01);
        }

        private void HandleGrip(float grip01) => fill.fillAmount = grip01;

        private void LateUpdate()
        {
            bool hot = grip.HeatDrain > 0f;
            bool show = hot || momiq.State == MomiqState.Hanging || grip.Grip01 < 0.999f;
            group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.deltaTime);

            bool low = grip.IsLow;
            fill.color = low ? lowColor : normalColor;
            float pulse = low ? 1f + lowPulseScale * (0.5f + 0.5f * Mathf.Sin(Time.time * lowPulseHz * Mathf.PI * 2f)) : 1f;
            rect.localScale = Vector3.one * pulse;

            if (viewCamera == null) return;
            Vector3 screen = viewCamera.WorldToScreenPoint(momiq.transform.position + worldOffset);
            bool inFront = screen.z > 0f;
            if (!inFront) group.alpha = 0f;
            if (hot)
            {
                float reach = heatTremble * rect.rect.height * rect.lossyScale.y, t = Time.time * heatTrembleSpeed;
                screen += new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * (2f * reach);
            }
            rect.position = screen;
        }
    }
}
