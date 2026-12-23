using TwelveChimes.Core;
using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// The star's light. Dim all evening; from the first chime it shines brighter with each one, so the tip of
    /// the tree tells the time too. While it listens (the twelfth chime) it swells and shines fully.
    /// </summary>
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

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock block;
        private float level;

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

        private void Update()
        {
            float target = evening, size = 1f;
            if (finale != null && (finale.StarListens || finale.Phase == FinalePhase.Won))
            {
                target = 1f;
                size = 1f + swell * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * swellsPerSecond * Time.time));
            }
            else if (finale != null && finale.Running)
                target = Mathf.Lerp(finale.Tuning.glowAtStart, 1f, finale.Count / (Finale.Chimes - 1f)) * beforeLast;

            level = Mathf.MoveTowards(level, target, Time.deltaTime / Mathf.Max(0.01f, changeTime));
            block.SetColor(EmissionId, color * (emission * level));
            body.SetPropertyBlock(block);
            body.transform.localScale = Vector3.one * size;
            glow.color = color;
            glow.range = lightRange;
            glow.intensity = lightIntensity * level;
        }
    }
}
