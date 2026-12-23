using System.Collections;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Remembers Momiq's best checkpoint and puts him back there when he is caught
    /// (in the story: a human picks up the "fallen" ornament and puts it back) or falls off.
    /// </summary>
    public class CheckpointManager : MonoBehaviour
    {
        public static CheckpointManager Instance { get; private set; }

        [Tooltip("Momiq's controller.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Momiq's grip system (reset to full on respawn).")]
        [SerializeField] private GripSystem grip;
        [Tooltip("Where the climb starts (usually Order 0 on the floor).")]
        [SerializeField] private Checkpoint startCheckpoint;
        [Tooltip("A full-screen black image's CanvasGroup used to fade out and in. Optional.")]
        [SerializeField] private CanvasGroup fadeOverlay;
        [Tooltip("The hand that picks him up and puts him back. Empty = only the black screen.")]
        [SerializeField] private CatchHand hand;
        [Tooltip("Fade to black / back time (s).")]
        [SerializeField] private float fadeTime = 0.4f;
        [Tooltip("If Momiq ever drops below this height, respawn him (falling out of the world).")]
        [SerializeField] private float killHeight = -30f;

        private bool respawning;

        public Checkpoint Current { get; private set; }
        /// <summary>True while the screen fades out and in for a respawn.</summary>
        public bool Respawning => respawning;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("CheckpointManager: there are two in the scene. Keep one.", this);
                enabled = false;
                return;
            }
            Instance = this;
            // Set here, not in Start, so a loaded save (SaveSystem.Start) can replace it.
            Current = startCheckpoint;
            if (momiq == null || grip == null)
                Debug.LogError("CheckpointManager: fill in Momiq and Grip.", this);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            GameEvents.OnCaught += HandleCaught;
            GameEvents.OnFellOff += HandleFellOff;
        }

        private void OnDisable()
        {
            GameEvents.OnCaught -= HandleCaught;
            GameEvents.OnFellOff -= HandleFellOff;
        }

        private void Start()
        {
            if (fadeOverlay != null) fadeOverlay.alpha = 0f;
        }

        private void Update()
        {
            if (!respawning && momiq != null && momiq.transform.position.y < killHeight) StartRespawn();
        }

        public void Reach(Checkpoint checkpoint)
        {
            if (Current != null && !checkpoint.IsBeyond(Current)) return;
            Current = checkpoint;
            GameEvents.RaiseCheckpoint(checkpoint);
        }

        /// <summary>
        /// Loading a save: make this the current checkpoint and put Momiq on it, quietly
        /// (no "Checkpoint" message, no fade).
        /// </summary>
        public void RestoreTo(Checkpoint checkpoint)
        {
            if (checkpoint == null) return;
            Current = checkpoint;
            Transform spawn = checkpoint.SpawnPoint;
            momiq.Teleport(spawn.position, spawn.rotation);
            grip.ResetGrip();
        }

        /// <summary>
        /// "Skip this climb" in the menu, and F2: make the next checkpoint up the current one and move Momiq there.
        /// Returns false if there is no higher checkpoint.
        /// </summary>
        public bool SkipToNextCheckpoint()
        {
            if (respawning) return false;
            Checkpoint next = Next();
            if (next == null) return false;
            Reach(next);
            StartRespawn();
            return true;
        }

        public bool HasNext => Next() != null;

        private Checkpoint Next()
        {
            Checkpoint next = null;
            foreach (Checkpoint cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
                if ((Current == null || cp.IsBeyond(Current)) && (next == null || next.IsBeyond(cp))) next = cp;
            return next;
        }

        /// <summary>Back to the current checkpoint, although nobody caught him (the last chime was missed).</summary>
        public void Retry() => StartRespawn();

        private void HandleCaught(Component watcher) => StartRespawn(watcher);
        private void HandleFellOff() => StartRespawn();

        private void StartRespawn(Component caughtBy = null)
        {
            if (respawning || Current == null) return;
            StartCoroutine(Respawn(caughtBy));
        }

        private IEnumerator Respawn(Component caughtBy)
        {
            respawning = true;
            bool held = caughtBy != null && hand != null && hand.Take(momiq, caughtBy);
            if (held) yield return new WaitForSeconds(hand.TakeTime);
            yield return Fade(0f, 1f);

            Transform spawn = Current.SpawnPoint;
            momiq.Teleport(spawn.position, spawn.rotation);
            grip.ResetGrip();
            Watcher.ResetAll();
            GameEvents.RaiseRespawned();
            if (held) hand.PutBack();

            yield return Fade(1f, 0f);
            respawning = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            if (fadeOverlay == null || fadeTime <= 0f) yield break;
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                fadeOverlay.alpha = Mathf.Lerp(from, to, t / fadeTime);
                yield return null;
            }
            fadeOverlay.alpha = to;
        }
    }
}
