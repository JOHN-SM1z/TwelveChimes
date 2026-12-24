using System;
using TwelveChimes.Core;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.UI
{
    /// <summary>
    /// Short messages at the bottom of the screen ("Checkpoint", "Grandma saw you", "You
    /// reached the star!"), so playtesters understand what just happened without being told.
    /// </summary>
    public class HudMessageUI : MonoBehaviour
    {
        [Tooltip("The Text that shows the message.")]
        [SerializeField] private Text text;
        [Tooltip("How long a message stays (s).")]
        [SerializeField] private float showTime = 2.5f;
        [Tooltip("Fade-out time at the end (s).")]
        [SerializeField] private float fadeTime = 0.5f;
        [Tooltip("Messages. {0} in Caught is replaced by the watcher's name.")]
        [SerializeField] private string caughtMessage = "{0} saw you move. Back to the last checkpoint.";
        [SerializeField] private string checkpointMessage = "Checkpoint";
        [SerializeField] private string gripEmptyMessage = "Grip lost!";
        [Tooltip("A long fall that would have ended on the floor.")]
        [SerializeField] private string fellOffMessage = "A long fall! Back to the last checkpoint.";
        [SerializeField] private string goalMessage = "You touched the star!";
        [SerializeField] private string needleMessage = "Ouch! Needles.";
        [SerializeField] private string heatMessage = "Too hot! Rest away from lit bulbs.";
        [SerializeField] private string glassMessage = "The crystal rang! Everyone looks: freeze.";
        [SerializeField] private string carpetMessage = "Red and white, like you: here they notice you more slowly.";
        [SerializeField] private string stompMessage = "The stomp shook your grip. Don't hang on the beat.";
        [Tooltip("{0} = the time, {1} = the stage title.")]
        [SerializeField] private string stageMessage = "{0}  ·  {1}";
        [Tooltip("Shown when the game continues from the save. {0} = the time, {1} = the stage title.")]
        [SerializeField] private string loadedMessage = "Continuing at {0}  ·  {1}";
        [Tooltip("What the player has to do, right after Laylo's wish.")]
        [SerializeField] private string wishMessage = "Climb the tree. Touch the star on the twelfth chime.";
        [Tooltip("The star was touched before the twelfth chime.")]
        [SerializeField] private string tooEarlyMessage = "Not yet. The star listens on the twelfth chime.";
        [Tooltip("The twelfth chime.")]
        [SerializeField] private string starListensMessage = "The star is listening. Jump and touch it!";
        [SerializeField] private string catWokeMessage = "Mosh the cat is awake.";
        [SerializeField] private string catChaseMessage = "Mosh is climbing after you! Keep going up.";
        [SerializeField] private string catSwatMessage = "Mosh knocked you down!";

        private float shownAt = float.NegativeInfinity;
        private string shown; // the English text
        private Func<string> write; // what stands on the screen, in the player's language
        private bool over; // the star was touched: nothing more to say
        private int stageShownFrame = -1; // a new stage starts on a checkpoint: its message beats "Checkpoint"
        private string queued; // waits for the current message to finish instead of cutting it off

        private void Awake()
        {
            if (text == null) { Debug.LogError("HudMessageUI: fill in Text.", this); enabled = false; return; }
            text.text = string.Empty;
        }

        private void OnEnable()
        {
            GameEvents.OnCaught += HandleCaught;
            GameEvents.OnCheckpoint += HandleCheckpoint;
            GameEvents.OnGripEmpty += HandleGripEmpty;
            GameEvents.OnGoalReached += HandleGoal;
            GameEvents.OnNeedlePrick += HandleNeedle;
            GameEvents.OnHeatHop += HandleHeat;
            GameEvents.OnGlassRang += HandleGlass;
            GameEvents.OnCamouflaged += HandleCarpet;
            GameEvents.OnFellOff += HandleFellOff;
            GameEvents.OnStompGrip += HandleStomp;
            GameEvents.OnStageChanged += HandleStage;
            GameEvents.OnSaveLoaded += HandleLoaded;
            GameEvents.OnCatWoke += HandleCatWoke;
            GameEvents.OnCatChase += HandleCatChase;
            GameEvents.OnCatSwat += HandleCatSwat;
            GameEvents.OnStarTooEarly += HandleTooEarly;
            GameEvents.OnChime += HandleChime;
            GameEvents.OnWishMade += HandleWish;
            Words.Changed += Write;
        }

        private void OnDisable()
        {
            GameEvents.OnCaught -= HandleCaught;
            GameEvents.OnCheckpoint -= HandleCheckpoint;
            GameEvents.OnGripEmpty -= HandleGripEmpty;
            GameEvents.OnGoalReached -= HandleGoal;
            GameEvents.OnNeedlePrick -= HandleNeedle;
            GameEvents.OnHeatHop -= HandleHeat;
            GameEvents.OnGlassRang -= HandleGlass;
            GameEvents.OnCamouflaged -= HandleCarpet;
            GameEvents.OnFellOff -= HandleFellOff;
            GameEvents.OnStompGrip -= HandleStomp;
            GameEvents.OnStageChanged -= HandleStage;
            GameEvents.OnSaveLoaded -= HandleLoaded;
            GameEvents.OnCatWoke -= HandleCatWoke;
            GameEvents.OnCatChase -= HandleCatChase;
            GameEvents.OnCatSwat -= HandleCatSwat;
            GameEvents.OnStarTooEarly -= HandleTooEarly;
            GameEvents.OnChime -= HandleChime;
            GameEvents.OnWishMade -= HandleWish;
            Words.Changed -= Write;
        }

        private void HandleCaught(Component watcher)
        {
            var w = watcher as Watchers.Watcher;
            string who = w != null ? w.DisplayName : "Someone";
            Show(caughtMessage, () => Words.Format(caughtMessage, Words.Get(who)));
        }

        private void HandleCheckpoint(Component _)
        {
            if (Time.frameCount != stageShownFrame) Show(checkpointMessage);
        }
        private void HandleGripEmpty() => Show(gripEmptyMessage);
        private void HandleGoal() { Show(goalMessage); over = true; }
        private void HandleNeedle(Component _) => Show(needleMessage);
        private void HandleHeat(Component _) => Show(heatMessage);
        private void HandleGlass(Component _) => Show(glassMessage);
        private void HandleCarpet(Component _) => ShowAfterCurrent(carpetMessage);
        // Out of grip over the floor is both at once: "Grip lost!" says why.
        private void HandleFellOff() { if (Time.time - shownAt > 0.1f || shown != gripEmptyMessage) Show(fellOffMessage); }
        private void HandleStomp() => Show(stompMessage);

        private void HandleStage(Component clock)
        {
            if (!(clock is StageClock c) || c.Current == null) return;
            StageClock.Stage stage = c.Current;
            Show(stageMessage, () => WithHour(stageMessage, stage));
            stageShownFrame = Time.frameCount;
        }

        // Waking at a loaded later stage happens in the first second: no message for that.
        private void HandleCatWoke(Component _)
        {
            // At 9 PM he wakes right as the "9:00 PM · Glass belt" message appears: let it finish.
            if (Time.timeSinceLevelLoad > 1f) ShowAfterCurrent(catWokeMessage);
        }

        private void HandleCatChase(Component _) => ShowAfterCurrent(catChaseMessage); // after "11:30 PM"
        private void HandleCatSwat(Component _) => Show(catSwatMessage);
        private void HandleWish() => Show(wishMessage);
        private void HandleTooEarly() => Show(tooEarlyMessage);
        private void HandleChime(int number) { if (number == Finale.Chimes) Show(starListensMessage); }

        // The save is loaded before the clock has picked its hour, so wait one frame for it.
        private void HandleLoaded(Component _) => StartCoroutine(ShowLoadedNextFrame());

        private System.Collections.IEnumerator ShowLoadedNextFrame()
        {
            yield return null;
            var c = StageClock.Instance;
            StageClock.Stage stage = c != null ? c.Current : null;
            if (stage != null) Show(loadedMessage, () => WithHour(loadedMessage, stage));
        }

        private static string WithHour(string message, StageClock.Stage stage) => Words.Format(message, Words.Time(stage.hour, stage.minute), Words.Get(stage.title));

        private void Show(string message) => Show(message, () => Words.Get(message));

        private void Show(string message, Func<string> translated)
        {
            if (over) return;
            shown = message;
            write = translated;
            Write();
            shownAt = Time.time;
        }

        private void Write() { if (write != null) text.text = write(); }

        private void ShowAfterCurrent(string message)
        {
            if (Time.time - shownAt >= showTime) Show(message);
            else queued = message;
        }

        private void Update()
        {
            if (queued != null && Time.time - shownAt >= showTime)
            {
                Show(queued);
                queued = null;
            }
            float age = Time.time - shownAt;
            float alpha = Mathf.Clamp01((showTime - age) / Mathf.Max(fadeTime, 0.01f));
            Color c = text.color;
            c.a = alpha;
            text.color = c;
        }
    }
}
