using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// One bulb of the garland. It only shows what the Garland tells it: how bright it is, how big,
    /// and whether it may cast real light. It is a child of its branch, so it bends with it, and it
    /// has no collider: it never blocks sight or climbing.
    /// </summary>
    public class GarlandBulb : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private const float LitLevel = 0.5f; // brighter than half = counts as lit

        [Tooltip("0 = string A, 1 = string B. The two strings light up in turns.")]
        [Range(0, 1)] [SerializeField] private int stringIndex;
        [Tooltip("The glass ball's renderer. Its material needs Emission switched on.")]
        [SerializeField] private Renderer glass;
        [Tooltip("The bulb's real light (a Point light, no shadows).")]
        [SerializeField] private Light pointLight;

        private MaterialPropertyBlock block;
        private Vector3 glassScale;
        private float litTime;

        public int StringIndex => stringIndex;
        /// <summary>0 = dark, 1 = fully lit.</summary>
        public float Level { get; private set; }
        public bool IsLit => CountsAsLit(Level);
        public static bool CountsAsLit(float level) => level >= LitLevel;
        public Vector3 Position => transform.position;
        /// <summary>The branch it grows on.</summary>
        public Transform Branch => transform.parent;
        /// <summary>Lit for long enough to burn. It is cool again the moment it goes out.</summary>
        public bool IsHot { get; private set; }

        private void Awake()
        {
            if (glass == null || pointLight == null)
            {
                Debug.LogError($"GarlandBulb '{name}': fill in Glass and Point Light.", this);
                enabled = false;
                return;
            }
            block = new MaterialPropertyBlock();
            glassScale = glass.transform.localScale;
            pointLight.enabled = false; // dark until the Garland switches on at 10 PM
        }

        public void Show(float level, bool castLight, GarlandTuning tuning)
        {
            if (!enabled) return;
            Level = level;
            litTime = IsLit ? litTime + Time.deltaTime : 0f;
            IsHot = IsLit && litTime >= tuning.warmUpTime;
            block.SetColor(EmissionId, tuning.litColor * (tuning.emission * level));
            glass.SetPropertyBlock(block);
            glass.transform.localScale = glassScale * (1f + tuning.litSwell * level);
            pointLight.enabled = castLight && level > 0f;
            pointLight.color = tuning.litColor;
            pointLight.range = tuning.lightRange;
            pointLight.intensity = tuning.lightIntensity * level;
        }

        /// <summary>
        /// Distance from the bulb to the nearest part of Momiq, who stands or hangs upright with his
        /// feet at <paramref name="feet"/>. Static so the editor's checker measures the same way.
        /// </summary>
        public static float DistanceToBody(Vector3 bulb, Vector3 feet, float bodyHeight)
        {
            Vector3 nearest = feet;
            nearest.y = Mathf.Clamp(bulb.y, feet.y, feet.y + bodyHeight);
            return Vector3.Distance(bulb, nearest);
        }
    }
}
