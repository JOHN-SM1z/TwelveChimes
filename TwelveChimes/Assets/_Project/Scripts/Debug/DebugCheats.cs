using TwelveChimes.Core;
using TwelveChimes.Watchers;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwelveChimes.DebugTools
{
    /// <summary>
    /// Debug keys for testing and for rescuing a stuck playtester. They only work while the
    /// F1 overlay is open, so a tester can't trigger them by accident.
    /// F2 next checkpoint · F3 watchers blind on/off · F4 half speed on/off · F5 open the log folder ·
    /// F6 delete the save and start over at 7 PM · F7 next garland light mode (from 10 PM) ·
    /// F8 the next chime strikes now (from 11:59 PM).
    /// Every use is written to the playtest log.
    /// </summary>
    public class DebugCheats : MonoBehaviour
    {
        [Tooltip("The debug overlay. Keys only work while it is visible.")]
        [SerializeField] private DebugOverlay overlay;
        [Tooltip("Game speed when F4 slow motion is on.")]
        [Range(0.1f, 1f)] [SerializeField] private float slowTimeScale = 0.5f;

        private void Awake()
        {
            if (!TestTools.On) { enabled = false; return; }
            if (overlay == null) { Debug.LogError("DebugCheats: fill in Overlay.", this); enabled = false; }
        }

        private void OnDisable()
        {
            // Never leave the game blind or slowed after this object goes away.
            Watcher.Blind = false;
            Time.timeScale = 1f;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !overlay.IsVisible) return;
            if (UI.MemoryCardUI.IsOpen) return; // the game is paused: skipping or changing the speed now would break the pause
            if (UI.MenuUI.IsOpen) return;
            if (Cutscene.Playing) return; // a story scene has Momiq and the camera: Jump goes on

            // First of all: what a cheat reaches must not count as an achievement.
            if (SaveSystem.Instance != null && (kb.f2Key.wasPressedThisFrame || kb.f3Key.wasPressedThisFrame || kb.f4Key.wasPressedThisFrame
                || kb.f7Key.wasPressedThisFrame || kb.f8Key.wasPressedThisFrame)) SaveSystem.Instance.MarkCheated();

            if (kb.f2Key.wasPressedThisFrame)
            {
                bool moved = CheckpointManager.Instance != null && CheckpointManager.Instance.SkipToNextCheckpoint();
                GameEvents.RaiseDebugAction(moved ? "skip_to_next_checkpoint" : "skip_failed_no_higher_checkpoint");
            }
            if (kb.f3Key.wasPressedThisFrame)
            {
                Watcher.Blind = !Watcher.Blind;
                GameEvents.RaiseDebugAction(Watcher.Blind ? "grandma_blind_on" : "grandma_blind_off");
            }
            if (kb.f4Key.wasPressedThisFrame)
            {
                Time.timeScale = Mathf.Approximately(Time.timeScale, 1f) ? slowTimeScale : 1f;
                GameEvents.RaiseDebugAction($"time_scale_{Time.timeScale:0.0#}");
            }
            if (kb.f5Key.wasPressedThisFrame && PlaytestLogger.Instance != null)
            {
                System.IO.Directory.CreateDirectory(PlaytestLogger.Instance.FolderPath);
                // Uri escapes the spaces in "Application Support" so the Finder/Explorer opens it.
                Application.OpenURL(new System.Uri(PlaytestLogger.Instance.FolderPath).AbsoluteUri);
            }
            if (kb.f7Key.wasPressedThisFrame && World.Garland.Instance != null)
            {
                World.Garland.Instance.NextMode();
                GameEvents.RaiseDebugAction("garland_mode_" + World.Garland.Instance.Mode);
            }
            if (kb.f8Key.wasPressedThisFrame && Finale.Instance != null && Finale.Instance.SkipToNextChime())
                GameEvents.RaiseDebugAction("next_chime");
            if (kb.f6Key.wasPressedThisFrame && SaveSystem.Instance != null)
            {
                GameEvents.RaiseDebugAction("start_over");
                SaveSystem.Instance.DeleteSave();
                UI.MenuUI.SkipTitle = true;
                // Reloading the scene puts everything back as at 7 PM (Mom away, clock, checkpoints).
                UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            }
        }
    }
}
