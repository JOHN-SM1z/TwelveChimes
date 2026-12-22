using UnityEngine;

namespace TwelveChimes.Player
{
    /// <summary>
    /// Shows the player that Momiq is frozen: a slight darkening and a slow "held breath"
    /// pulse. Scales a child Visual object, never the root, because scaling the root would
    /// also resize the CharacterController.
    /// </summary>
    public class MomiqFreezeVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit colour

        [Tooltip("Momiq's controller (on the parent object).")]
        [SerializeField] private MomiqController controller;
        [Tooltip("Same MomiqTuning asset the controller uses.")]
        [SerializeField] private MomiqTuning tuning;
        [Tooltip("The child object holding Momiq's mesh. It gets the pulse.")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Renderers to darken while frozen.")]
        [SerializeField] private Renderer[] renderers;

        private MaterialPropertyBlock block; // made on first use: a field initialiser may not create one
        private Color[] baseColors;
        private Vector3 baseScale;

        private void Awake()
        {
            if (controller == null || tuning == null || visualRoot == null)
            {
                Debug.LogError("MomiqFreezeVisual: fill in Controller, Tuning and Visual Root.", this);
                enabled = false;
                return;
            }

            baseScale = visualRoot.localScale;
            UseRenderers(renderers);
        }

        /// <summary>Darken these from now on. MomiqAnimator hands over the model's renderers when it replaces the capsule.</summary>
        public void UseRenderers(Renderer[] list)
        {
            renderers = list;
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i] != null ? renderers[i].sharedMaterial : null;
                baseColors[i] = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
            }
        }

        private void OnEnable() { if (controller != null) controller.FrozenChanged += Apply; }
        private void OnDisable() { if (controller != null) controller.FrozenChanged -= Apply; }

        private void Update()
        {
            if (!controller.IsFrozen) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * tuning.frozenPulseHz * Mathf.PI * 2f);
            visualRoot.localScale = baseScale * Mathf.Lerp(tuning.frozenPulseScale, 1f, wave);
        }

        private void Apply(bool frozen)
        {
            if (!frozen) visualRoot.localScale = baseScale;
            float brightness = frozen ? tuning.frozenBrightness : 1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Color c = baseColors[i] * brightness;
                c.a = baseColors[i].a;
                block ??= new MaterialPropertyBlock();
                renderers[i].GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                renderers[i].SetPropertyBlock(block);
            }
        }
    }
}
