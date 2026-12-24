using TwelveChimes.UI;
using UnityEngine;
using UnityEngine.UI;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The New Year's Eve clock. Each stage of the climb is an hour of the evening (7 PM under
    /// the tree, 8 PM lower branches, ...). A stage starts when Momiq reaches its first
    /// checkpoint: the HUD time jumps, and the people of that stage are switched on (Mom in
    /// Stage 2). Stages never go back, because checkpoints only count upward.
    /// </summary>
    public class StageClock : MonoBehaviour
    {
        [System.Serializable]
        public class Stage
        {
            [Tooltip("Shown with the time when the stage starts, e.g. 'Lower branches'.")]
            public string title;
            [Tooltip("Clock hour, 24-hour style (19 = 7 PM, 20 = 8 PM).")]
            [Range(0, 23)] public int hour;
            [Tooltip("Clock minute.")]
            [Range(0, 59)] public int minute;
            [Tooltip("The stage starts when Momiq reaches a checkpoint with this Order or higher.")]
            public int fromCheckpointOrder;
            [Tooltip("Switched on when this stage starts (e.g. Mom). Leave them switched OFF in the scene.")]
            public GameObject[] switchOn;
        }

        [Tooltip("The stages, in order. The first one is active from the start.")]
        [SerializeField] private Stage[] stages;
        [Tooltip("HUD text that shows the time.")]
        [SerializeField] private Text clockText;
        [Tooltip("The small clock next to it. May stay empty.")]
        [SerializeField] private ClockFaceUI clockFace;

        public static StageClock Instance { get; private set; }
        private int shownHour, shownMinute;

        /// <summary>0 = Stage 1. -1 before Start.</summary>
        public int StageIndex { get; private set; } = -1;
        public Stage Current => StageIndex >= 0 && StageIndex < stages.Length ? stages[StageIndex] : null;
        /// <summary>In English, for the logs. On the screen: Words.Time.</summary>
        public string TimeText => Current != null ? FormatTime(Current.hour, Current.minute) : "";

        private void Awake()
        {
            if (stages == null || stages.Length == 0)
            {
                Debug.LogError("StageClock: add at least one stage.", this);
                enabled = false;
                return;
            }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            GameEvents.OnCheckpoint += HandleCheckpoint;
            Words.Changed += WriteTime;
        }

        private void OnDisable()
        {
            GameEvents.OnCheckpoint -= HandleCheckpoint;
            Words.Changed -= WriteTime;
        }

        private void Start()
        {
            // Starting higher up (a loaded save) starts in that checkpoint's stage, quietly.
            var manager = CheckpointManager.Instance;
            int best = manager != null && manager.Current != null ? manager.Current.Order : 0;
            GoTo(StageFor(best), announce: false);
        }

        private void HandleCheckpoint(Component checkpoint)
        {
            if (!(checkpoint is Checkpoint cp)) return;
            int stage = StageFor(cp.Order);
            if (stage > StageIndex) GoTo(stage, announce: true);
        }

        private int StageFor(int checkpointOrder)
        {
            int found = 0;
            for (int i = 0; i < stages.Length; i++)
                if (checkpointOrder >= stages[i].fromCheckpointOrder) found = i;
            return found;
        }

        /// <summary>"11:30 PM, The top": where the evening is at a checkpoint (for the menu).</summary>
        public string Describe(int checkpointOrder)
        {
            Stage stage = stages[StageFor(checkpointOrder)];
            return $"{Words.Time(stage.hour, stage.minute)}, {Words.Get(stage.title)}";
        }

        private void GoTo(int index, bool announce)
        {
            // Switch on everyone from the stages passed on the way (skipping a stage still brings its people).
            for (int i = StageIndex + 1; i <= index; i++)
                if (stages[i].switchOn != null)
                    foreach (GameObject go in stages[i].switchOn)
                        if (go != null) go.SetActive(true);

            StageIndex = index;
            if (Current != null) ShowTime(Current.hour, Current.minute);
            if (announce) GameEvents.RaiseStageChanged(this);
        }

        /// <summary>Only the text on the screen, for the ending (12:07 AM). No stage starts.</summary>
        public void ShowTime(int hour, int minute)
        {
            shownHour = hour;
            shownMinute = minute;
            WriteTime();
            if (clockFace != null) clockFace.Show(hour, minute);
        }

        private void WriteTime() { if (clockText != null) clockText.text = Words.Time(shownHour, shownMinute); }

        /// <summary>19, 0 → "7:00 PM".</summary>
        public static string FormatTime(int hour, int minute)
        {
            int h = hour % 12;
            if (h == 0) h = 12;
            return $"{h}:{minute:00} {(hour < 12 ? "AM" : "PM")}";
        }
    }
}
