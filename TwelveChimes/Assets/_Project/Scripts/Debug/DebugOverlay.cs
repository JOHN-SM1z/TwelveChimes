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

        private CatBehaviour cat; // found on first use
        private CatChase chase;
        private StoryCall storyCall;
        private World.DanceMusic dance; // off until 11 PM
        private DanceRing danceRing;

        private bool visible;
        public bool IsVisible => visible;
        private float smoothedDelta;
        private GUIStyle style;
        private readonly StringBuilder sb = new StringBuilder();

        private void Awake() { if (!TestTools.On) enabled = false; }

        private void Start()
        {
            visible = visibleOnStart;
            storyCall = FindAnyObjectByType<StoryCall>();
            dance = FindAnyObjectByType<World.DanceMusic>(FindObjectsInactive.Include);
            danceRing = FindAnyObjectByType<DanceRing>(FindObjectsInactive.Include);
        }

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

            var garland = TwelveChimes.World.Garland.Instance;
            if (garland != null)
                sb.AppendLine($"Garland: {(garland.Blackout ? "<b>BLACKOUT</b>" : garland.Mode.ToString())}, {(!garland.InSection ? "Momiq is below it" : garland.MomiqLit ? "<b>LIT</b>" : "DARK")}{(garland.MomiqInHeat ? " <b>HOT</b>" : "")}   suspicion x{TwelveChimes.World.Garland.Exposure:0.0#}");

            int found = 0;
            foreach (var memory in World.MemoryOrnament.All) if (memory.Found) found++;
            sb.AppendLine($"Memories found: {found} of {World.MemoryOrnament.All.Count}");
            if (storyCall != null) sb.AppendLine($"Phone call: {storyCall.Status}");

            if (dance != null && dance.isActiveAndEnabled)
                sb.AppendLine($"Song: {(dance.WaitingForCall ? "waits for the phone call" : !dance.Playing ? "about to start" : !dance.StompsOn ? "drum only" : $"stomp in {dance.TimeToStomp:0.0}s")}{(danceRing != null ? $"  dancers: {danceRing.Status}" : "")}{(World.TreeShake.HidesMovement ? "  <b>SHAKING: nobody notices you</b>" : "")}");

            var finale = Finale.Instance;
            if (finale != null && finale.Phase != FinalePhase.Waiting)
                sb.AppendLine($"Midnight: <b>{finale.Phase}</b>, chime {finale.Count} of {Finale.Chimes}{(finale.TimeToNext > 0f ? $", {finale.TimeToNext:0.0}s to {(finale.StarListens ? "the end" : "the next")}" : "")}");

            foreach (Watcher w in Watcher.All)
            {
                sb.Append($"{w.DisplayName}: suspicion {w.Suspicion:0}  seen {w.Visibility * 100f:0}%  {w.Alert}");
                var g = w.GetComponent<GrandmaBehaviour>();
                if (g != null) sb.Append($"  | {g.Phase} {g.PhaseTimeLeft:0.0}s");
                var dancer = w.GetComponent<Dancer>();
                bool dances = dancer != null && dancer.Phase != DancerPhase.Routine;
                if (dances) sb.Append($"  | {dancer.Phase}{(dancer.TurnedAway ? $" {dancer.PhaseTimeLeft:0.0}s" : "")}");
                var mom = w.GetComponent<MomBehaviour>();
                if (mom != null && !dances) sb.Append($"  | {mom.Phase}{(mom.Phase == MomPhase.Walking ? "" : $" {mom.PhaseTimeLeft:0.0}s")}  steps {mom.FootstepVolume * 100f:0}%");
                var guest = w.GetComponent<GuestBehaviour>();
                if (guest != null && !dances) sb.Append($"  | {guest.Phase} {guest.PhaseTimeLeft:0.0}s  chatter {guest.ChatterVolume * 100f:0}%");
                var kid = w.GetComponent<KidBehaviour>();
                if (kid != null && !dances) sb.Append($"  | {kid.Phase}  {kid.DistanceToTree:0} u from the tree  steps {kid.FootstepVolume * 100f:0}%{(float.IsInfinity(kid.TimeToPress) ? "" : $"  button in {Mathf.Max(0f, kid.TimeToPress):0}s")}");
                var startle = w.GetComponent<StartleReaction>();
                if (startle != null && startle.Active) sb.Append(startle.Looking ? "  <b>STARTLED: staring at the tree</b>" : "  (startled)");
                sb.AppendLine();
            }
            if (cat == null) cat = FindAnyObjectByType<CatBehaviour>();
            // Two chases, never at the same time: 11:30 PM and midnight.
            if (cat != null && (chase == null || chase.Phase == ChasePhase.Off))
                foreach (CatChase c in cat.GetComponents<CatChase>()) if (chase == null || c.Phase != ChasePhase.Off) chase = c;
            if (TwelveChimes.World.WallCarpet.HidesMomiq) sb.AppendLine($"In front of the carpet: suspicion x{TwelveChimes.World.WallCarpet.Exposure:0.0#}");
            int candiesUp = 0;
            foreach (var c in TwelveChimes.World.CandyOrnament.All) if (!c.Knocked) candiesUp++;
            if (TwelveChimes.World.CandyOrnament.All.Count > 0) sb.AppendLine($"Candies hanging: {candiesUp} of {TwelveChimes.World.CandyOrnament.All.Count}");
            if (chase != null && chase.Phase != ChasePhase.Off)
                sb.AppendLine($"Mosh's chase: {chase.Phase} {chase.PhaseTime:0.0}s{(chase.OnTrunk ? $"  <b>{chase.Gap:0.0} u below you</b> (leaps at {chase.Reach:0})" : chase.Phase == ChasePhase.Away ? $"  back in {chase.AwayTimeLeft:0.0}s" : "")}  swats {cat.Swats}");
            else if (cat != null) sb.AppendLine($"Mosh: {cat.State} {cat.StateTime:0.0}s{(cat.HearsMomiq ? "  hears you" : "")}{(cat.SeesMomiq ? "  SEES you" : "")}  swats {cat.Swats}");

            sb.AppendLine();
            sb.AppendLine($"F2 next checkpoint   F3 watchers blind: {(Watcher.Blind ? "<b>ON</b>" : "off")}   " +
                          $"F4 speed: {Time.timeScale:0.0#}x   F5 open logs   F6 start over   F7 garland   F8 next chime");
            if (PlaytestLogger.Instance != null && PlaytestLogger.Instance.FilePath != null)
                sb.AppendLine($"Log: {System.IO.Path.GetFileName(PlaytestLogger.Instance.FilePath)}");

            var content = new GUIContent(sb.ToString());
            const float width = 640f;
            GUI.Box(new Rect(10, 10, width, style.CalcHeight(content, width) + 10f), content, style);
        }
    }
}
