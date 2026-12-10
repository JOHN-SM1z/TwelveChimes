using TwelveChimes.Player;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// Mirror view: while the Mirror button is held and Momiq's eyes are close to a glass bauble,
    /// a small round picture shows what the glass reflects, which is the room behind him. Lets him
    /// check on the humans without turning around. The camera renders only while the picture is
    /// shown, into a small texture, so it costs nothing the rest of the time.
    /// Goes on the "MirrorView" object; its child camera is the mirror camera.
    /// </summary>
    public class MirrorView : MonoBehaviour
    {
        [Tooltip("Drag Settings/BaubleTuning here (mirror numbers and the on/off switch).")]
        [SerializeField] private BaubleTuning tuning;
        [Tooltip("Momiq (the MomiqController in the scene).")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Momiq's MomiqInput (reads the Mirror button).")]
        [SerializeField] private MomiqInput input;
        [Tooltip("The mirror camera (child of this object). Leave it disabled: this script turns it on.")]
        [SerializeField] private Camera mirrorCamera;
        [Tooltip("The round HUD panel to show while looking into the glass.")]
        [SerializeField] private GameObject panel;
        [Tooltip("The picture inside the panel that shows the reflection.")]
        [SerializeField] private RawImage view;

        private BaubleSwing[] baubles;
        private RenderTexture texture;

        /// <summary>True while the reflection is on screen (for tests and the debug overlay).</summary>
        public bool Showing { get; private set; }

        private void Awake()
        {
            if (tuning == null || momiq == null || input == null || mirrorCamera == null || panel == null || view == null)
            {
                Debug.LogError("MirrorView: fill in every field.", this);
                enabled = false;
                return;
            }
            baubles = FindObjectsByType<BaubleSwing>(FindObjectsSortMode.None);
            texture = new RenderTexture(tuning.mirrorResolution, tuning.mirrorResolution, 16) { name = "MirrorView" };
            mirrorCamera.targetTexture = texture;
            mirrorCamera.fieldOfView = tuning.mirrorFieldOfView;
            mirrorCamera.enabled = false;
            view.texture = texture;
            // A reflection is left-right reversed.
            view.uvRect = new Rect(1f, 0f, -1f, 1f);
            panel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (texture != null) texture.Release();
        }

        private void LateUpdate()
        {
            Vector3 eye = momiq.transform.position + Vector3.up * tuning.mirrorEyeHeight;
            Vector3 center = Vector3.zero;
            float radius = 0f;
            bool show = tuning.mirrorEnabled && input.MirrorHeld && NearestGlass(eye, out center, out radius);
            if (show) Aim(eye, center, radius);
            if (show != Showing)
            {
                Showing = show;
                mirrorCamera.enabled = show;
                panel.SetActive(show);
            }
        }

        private bool NearestGlass(Vector3 eye, out Vector3 center, out float radius)
        {
            center = Vector3.zero;
            radius = 0f;
            float best = tuning.mirrorRange;
            bool found = false;
            foreach (var b in baubles)
            {
                if (b == null) continue;
                Vector3 c = b.GlassCenter;
                float r = b.GlassRadius;
                float gap = Vector3.Distance(eye, c) - r;
                if (gap > best) continue;
                best = gap;
                center = c;
                radius = r;
                found = true;
            }
            return found;
        }

        // A curved glass shows a wide view of whatever is behind the one looking into it. Seen
        // from his eyes, the side of the ball facing him reflects the room behind him, so the
        // camera sits on the glass's middle on his side and looks out level, past him.
        // Level (not along the slope of the ball) so the humans below stay in the picture.
        private void Aim(Vector3 eye, Vector3 center, float radius)
        {
            Vector3 outward = Vector3.ProjectOnPlane(eye - center, Vector3.up);
            if (outward.sqrMagnitude < 1e-6f) outward = -momiq.transform.forward;
            outward.Normalize();
            Vector3 surface = center + outward * radius;
            mirrorCamera.transform.SetPositionAndRotation(surface, Quaternion.LookRotation(outward, Vector3.up));
            mirrorCamera.nearClipPlane = Mathf.Max(0.05f, Vector3.Distance(surface, eye) + tuning.mirrorSelfClearance);
        }
    }
}
