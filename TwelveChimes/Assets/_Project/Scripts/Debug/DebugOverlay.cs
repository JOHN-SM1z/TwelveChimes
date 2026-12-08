using System.Text;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwelveChimes.DebugTools
{
    /// <summary>
    /// F1 shows the numbers behind the game: Momiq's state, grip, each watcher's suspicion
    /// and phase, the checkpoint and FPS. For tuning and for watching playtests.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        [Tooltip("Momiq's controller.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Momiq's grip system.")]
        [SerializeField] private GripSystem grip;
        [Tooltip("Show the overlay when the game starts.")]
        [SerializeField] private bool visibleOnStart;
        [Tooltip("Text size in pixels.")]
        [SerializeField] private int fontSize = 18;
        [Tooltip("How quickly the FPS number settles (0–1, lower = smoother).")]
        [Range(0.01f, 1f)] [SerializeField] private float fpsSmoothing = 0.1f;

        private bool visible;
        private float smoothedDelta;
        private GUIStyle style;
        private readonly StringBuilder sb = new StringBuilder();

        private void Start() => visible = visibleOnStart;

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) visible = !visible;
            smoothedDelta = Mathf.Lerp(smoothedDelta <= 0f ? Time.unscaledDeltaTime : smoothedDelta, Time.unscaledDeltaTime, fpsSmoothing);
        }

        private void OnGUI()
        {
            if (!visible) return;
            if (style == null)
                style = new GUIStyle(GUI.skin.box) { fontSize = fontSize, alignment = TextAnchor.UpperLeft, richText = true };

            sb.Clear();
            sb.AppendLine("<b>TWELVE CHIMES — debug (F1)</b>");
            sb.AppendLine($"FPS: {(smoothedDelta > 0f ? 1f / smoothedDelta : 0f):0}");
            if (momiq != null)
            {
                sb.AppendLine($"State: {momiq.State}{(momiq.IsFrozen ? "  [FROZEN]" : "")}{(momiq.IsMoving ? "  moving" : "")}");
                sb.AppendLine($"Can grab: {momiq.GrabAllowed}   Height: {momiq.transform.position.y:0.0}");
            }
            if (grip != null) sb.AppendLine($"Grip: {grip.Grip:0}{(grip.IsLow ? "  LOW" : "")}");
            if (CheckpointManager.Instance != null && CheckpointManager.Instance.Current != null)
                sb.AppendLine($"Checkpoint: {CheckpointManager.Instance.Current.name} (order {CheckpointManager.Instance.Current.Order})");

            foreach (Watcher w in Watcher.All)
            {
                sb.Append($"{w.DisplayName}: suspicion {w.Suspicion:0}  seen {w.Visibility * 100f:0}%  {w.Alert}");
                var g = w.GetComponent<GrandmaBehaviour>();
                if (g != null) sb.Append($"  | {g.Phase} {g.PhaseTimeLeft:0.0}s");
                sb.AppendLine();
            }

            GUI.Box(new Rect(10, 10, 620, 40 + 26 * (6 + Watcher.All.Count)), sb.ToString(), style);
        }
    }
}
