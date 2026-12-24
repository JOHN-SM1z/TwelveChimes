using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The star's light. Dim all evening; from the first chime it shines brighter with each one, so the tip of
    /// the tree tells the time too. While it listens (the twelfth chime) it swells and shines fully.
    /// What Momiq climbs to must be seen from everywhere: from afar the star grows, so on the screen it never gets smaller
    /// than it is at that distance. Only a picture, too far away to compare with anything; where it is touched never moves.
    /// </summary>
    [DefaultExecutionOrder(410)] // after the camera has moved
    public class StarGlow : MonoBehaviour
    {
        [Tooltip("The finale. Empty = the star stays dim.")]
        [SerializeField] private Finale finale;
        [Tooltip("The star itself, without its stem: it glows and swells. Its material needs Emission switched on.")]
        [SerializeField] private Renderer body;
        [SerializeField] private Light glow;
        [SerializeField] private Color color = new Color(1f, 0.72f, 0.18f);
        [Tooltip("Before 11:59 PM, as a share of full brightness.")]
        [Range(0f, 1f)] [SerializeField] private float evening = 0.05f;
        [Tooltip("Brightness on the eleventh chime, as a share of full brightness. The twelfth takes the rest, so it stands out.")]
        [Range(0f, 1f)] [SerializeField] private float beforeLast = 0.45f;
        [Tooltip("Full brightness: of the star itself, and of the light around it.")]
        [SerializeField] private float emission = 1.1f;
        [SerializeField] private float lightIntensity = 30f;
        [SerializeField] private float lightRange = 26f;
        [Tooltip("How much it swells while it listens, and how often per second (slow: never a flash).")]
        [SerializeField] private float swell = 0.18f;
        [Range(0f, 2f)] [SerializeField] private float swellsPerSecond = 1f;
        [Tooltip("Seconds to change from one brightness to the next.")]
        [SerializeField] private float changeTime = 0.6f;
        [Header("From afar")]
        [Tooltip("Up to this distance from the camera (units) the star has its true size.")]
        [SerializeField, Min(1f)] private float trueWithin = 32f;
        [Tooltip("It never gets bigger than this many times its true size (the ceiling is near).")]
        [SerializeField, Min(1f)] private float biggest = 3.8f;
        [Tooltip("It rises this far (units) for each time its true size, or it would sink into the tree.")]
        [SerializeField] private float rise = 1.35f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;
        private float level, shine = -1f;
        private Quaternion turned;

        /// <summary>0 to 1: how bright it is now.</summary>
        public float Level => level;

        private void Awake()
        {
            if (body == null || glow == null)
            {
                Debug.LogError("StarGlow: fill in Body and Glow.", this);
                enabled = false;
                return;
            }
            block = new MaterialPropertyBlock();
            level = evening;
        }

        /// <summary>A brightness for the title (0 to 1). Below 0 = the evening decides.</summary>
        public void Shine(float brightness)
        {
            shine = brightness;
            level = brightness >= 0f ? brightness : evening;
        }

        private void LateUpdate()
        {
            float target = evening, size = 1f;
            if (finale != null && (finale.StarListens || finale.Phase == FinalePhase.Won))
            {
                target = 1f;
                size = 1f + swell * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * swellsPerSecond * Time.time));
            }
            else if (finale != null && finale.Running)
                target = Mathf.Lerp(finale.Tuning.glowAtStart, 1f, finale.Count / (Finale.Chimes - 1f)) * beforeLast;

            if (shine >= 0f) target = shine;
            level = Mathf.MoveTowards(level, target, Time.deltaTime / Mathf.Max(0.01f, changeTime));
            block.SetColor(EmissionId, color * (emission * level));
            body.SetPropertyBlock(block);
            Grow(size);
            glow.color = color;
            glow.range = lightRange;
            glow.intensity = lightIntensity * level;
        }

        private void Grow(float size)
        {
            Transform star = body.transform;
            float times = 1f;
            turned = transform.rotation;
            if (Camera.main != null)
            {
                Vector3 toEye = Camera.main.transform.position - transform.position;
                times = Mathf.Clamp(toEye.magnitude / trueWithin, 1f, biggest);
                toEye.y = 0f;
                // From afar it also turns its flat side to the camera, like the ending does close up. It is the same on both sides.
                if (times > 1f && toEye.sqrMagnitude > 1f)
                {
                    Quaternion facing = Quaternion.LookRotation(Vector3.Dot(toEye, transform.forward) < 0f ? -toEye : toEye);
                    turned = Quaternion.Slerp(turned, facing, Mathf.InverseLerp(1f, 1.5f, times));
                }
            }
            star.localScale = Vector3.one * (size * times);
            star.SetPositionAndRotation(transform.position + Vector3.up * ((times - 1f) * rise), turned);
        }
    }
}
