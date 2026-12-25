using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TwelveChimes.Core;
using TwelveChimes.Player;
using TwelveChimes.Watchers;
using UnityEngine;

namespace TwelveChimes.DebugTools
{
    /// <summary>
    /// Writes one CSV per play session (every catch, grip loss, checkpoint, freeze...) plus a
    /// short summary, so each playtest gives hard numbers instead of guesses. The summary is
    /// rewritten after every event, so it survives a crash or force-quit.
    /// Files: Application.persistentDataPath/Playtests/ (F1 then F5 opens the folder).
    /// </summary>
    public class PlaytestLogger : MonoBehaviour
    {
        public static PlaytestLogger Instance { get; private set; }

        [Tooltip("Momiq's controller.")]
        [SerializeField] private MomiqController momiq;
        [Tooltip("Momiq's grip system.")]
        [SerializeField] private GripSystem grip;
        [Tooltip("Also log when playing in the Editor (files start with 'editor_' so you can tell them apart).")]
        [SerializeField] private bool logInEditor = true;
        [Tooltip("Write Momiq's position every this many seconds, to see where players spend their time. 0 = off.")]
        [SerializeField] private float sampleInterval = 5f;
        [Tooltip("A freeze this soon after Grandma starts looking still counts as 'reacted just in time' (s).")]
        [SerializeField] private float lateFreezeWindow = 0.5f;

        private const string FolderName = "Playtests";
        private const string Header = "time_s,event,detail,x,y,z,state,grip,suspicion,grandma_phase";
        private const float BenchmarkSeconds = 45f;
        private const float LoadingSeconds = 0.1f; // the first two pictures still belong to the loading

        private StreamWriter csv;
        private string summaryPath;
        private float sessionStart;
        private float nextSample;
        private float freezeStartedAt;
        private GrandmaBehaviour grandma;
        private float? goalHeight;
        private int checkpointCount; // highest checkpoint Order in the scene, for the summary
        private readonly Stats stats = new Stats();
        private readonly FrameRateLog frameRate = new FrameRateLog();
        private bool frameRateStarted;
        private double benchmarkDeadline;

        // Last known values, so the final session_end row can still be written when Unity destroys
        // Momiq before this logger while the scene closes (destruction order is not guaranteed).
        private Vector3 lastPosition;
        private string lastState = "";
        private float lastGrip;

        public string FolderPath => Path.Combine(TestTools.DataPath, FolderName);
        public string FilePath { get; private set; }

        /// <summary>Running totals for the summary file.</summary>
        private class Stats
        {
            public int catches, gripEmpties, fallsOff, respawns, hangs, debugUses, needlePricks, glassesRung, stompsHanging, catSwats, midnightTries;
            public int freezes, freezesInWarning, freezesJustAfterLook, freezesLateInLook, freezesWhileKnitting;
            public float firstWarningFreeze = -1f, timeToGoal = -1f, maxHeight;
            public readonly SortedDictionary<int, float> timeToCheckpoint = new SortedDictionary<int, float>();
            public readonly List<string> stages = new List<string>();
            public string startedFrom; // null = a fresh start at 7 PM
            public readonly List<string> dialoguesHeard = new List<string>();
            public readonly List<string> assists = new List<string>();
            public readonly List<string> memoriesFound = new List<string>();
            public int catchesBeforeFirstWarningFreeze;
            public int bestCheckpoint;
            public readonly Dictionary<string, int> catchesBy = new Dictionary<string, int>();
        }

        private void Awake()
        {
            if (!TestTools.On || Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
        }

        private void OnEnable()
        {
            if (Application.isEditor && !logInEditor) { enabled = false; return; }
            if (momiq == null || grip == null) { Debug.LogError("PlaytestLogger: fill in Momiq and Grip.", this); enabled = false; return; }
            var goal = FindFirstObjectByType<Goal>();
            goalHeight = goal != null ? goal.transform.position.y : null;
            if (!OpenFiles())
            {
                if (TestTools.Benchmark) Application.Quit(3);
                enabled = false;
                return;
            }
            checkpointCount = 0;
            foreach (var cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None)) checkpointCount = Mathf.Max(checkpointCount, cp.Order);

            GameEvents.OnCaught += HandleCaught;
            GameEvents.OnGripEmpty += HandleGripEmpty;
            GameEvents.OnFellOff += HandleFellOff;
            GameEvents.OnCheckpoint += HandleCheckpoint;
            GameEvents.OnStageChanged += HandleStage;
            GameEvents.OnSaveLoaded += HandleSaveLoaded;
            GameEvents.OnDialogueStarted += HandleDialogueStarted;
            GameEvents.OnDialogueFinished += HandleDialogueFinished;
            GameEvents.OnMemoryFound += HandleMemoryFound;
            GameEvents.OnCatWoke += HandleCatWoke;
            GameEvents.OnCatSwat += HandleCatSwat;
            GameEvents.OnCatChase += HandleCatChase;
            GameEvents.OnCatChaseEnded += HandleCatChaseEnded;
            GameEvents.OnGoalReached += HandleGoal;
            GameEvents.OnRespawned += HandleRespawned;
            GameEvents.OnDebugAction += HandleDebug;
            GameEvents.OnAssistUsed += HandleAssist;
            GameSettings.OnChanged += NoteAssists;
            GameEvents.OnNeedlePrick += HandleNeedle;
            GameEvents.OnHeatHop += HandleHeat;
            GameEvents.OnGlassRang += HandleGlass;
            GameEvents.OnStompGrip += HandleStomp;
            GameEvents.OnMidnight += HandleMidnight;
            GameEvents.OnChimesMissed += HandleChimesMissed;
            GameEvents.OnStarTooEarly += HandleTooEarly;
            momiq.FrozenChanged += HandleFrozen;
            momiq.StateChanged += HandleState;
        }

        private void OnDisable()
        {
            GameEvents.OnCaught -= HandleCaught;
            GameEvents.OnGripEmpty -= HandleGripEmpty;
            GameEvents.OnFellOff -= HandleFellOff;
            GameEvents.OnCheckpoint -= HandleCheckpoint;
            GameEvents.OnStageChanged -= HandleStage;
            GameEvents.OnSaveLoaded -= HandleSaveLoaded;
            GameEvents.OnDialogueStarted -= HandleDialogueStarted;
            GameEvents.OnDialogueFinished -= HandleDialogueFinished;
            GameEvents.OnMemoryFound -= HandleMemoryFound;
            GameEvents.OnCatWoke -= HandleCatWoke;
            GameEvents.OnCatSwat -= HandleCatSwat;
            GameEvents.OnCatChase -= HandleCatChase;
            GameEvents.OnCatChaseEnded -= HandleCatChaseEnded;
            GameEvents.OnGoalReached -= HandleGoal;
            GameEvents.OnRespawned -= HandleRespawned;
            GameEvents.OnDebugAction -= HandleDebug;
            GameEvents.OnAssistUsed -= HandleAssist;
            GameSettings.OnChanged -= NoteAssists;
            GameEvents.OnNeedlePrick -= HandleNeedle;
            GameEvents.OnHeatHop -= HandleHeat;
            GameEvents.OnGlassRang -= HandleGlass;
            GameEvents.OnStompGrip -= HandleStomp;
            GameEvents.OnMidnight -= HandleMidnight;
            GameEvents.OnChimesMissed -= HandleChimesMissed;
            GameEvents.OnStarTooEarly -= HandleTooEarly;
            if (momiq != null)
            {
                momiq.FrozenChanged -= HandleFrozen;
                momiq.StateChanged -= HandleState;
            }
            CloseFiles();
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Start()
        {
            if (TestTools.Benchmark) benchmarkDeadline = Time.realtimeSinceStartupAsDouble + (TestTools.BenchmarkSeconds ?? BenchmarkSeconds);
            grandma = FindAnyObjectByType<GrandmaBehaviour>();
            if (csv != null) Write("session_start", $"{Application.version} {Application.platform} {DateTime.Now:yyyy-MM-dd HH:mm}");
            NoteAssists();
        }

        private void Update()
        {
            if (benchmarkDeadline > 0 && Time.realtimeSinceStartupAsDouble >= benchmarkDeadline)
            {
                CloseFiles();
                Application.Quit();
                return;
            }
            if (csv == null) return;
            // The first stage starts without an event (a new game, or a loaded save).
            if (!frameRateStarted && StageClock.Instance != null && StageClock.Instance.Current != null) StartFrameRateStage();
            if (!UI.MenuUI.IsOpen && Time.timeSinceLevelLoad > LoadingSeconds && frameRate.AddFrame(Time.unscaledDeltaTime)) Write("stop", $"{Time.unscaledDeltaTime * 1000f:0} ms");
            stats.maxHeight = Mathf.Max(stats.maxHeight, momiq.transform.position.y);
            if (sampleInterval > 0f && Time.time >= nextSample)
            {
                nextSample = Time.time + sampleInterval;
                Write("sample", "");
            }
        }

        // ---------------- Event handlers ----------------

        private void HandleCaught(Component watcher)
        {
            stats.catches++;
            if (stats.firstWarningFreeze < 0f) stats.catchesBeforeFirstWarningFreeze++;
            string who = (watcher as Watcher)?.DisplayName ?? watcher.name;
            stats.catchesBy[who] = stats.catchesBy.TryGetValue(who, out int n) ? n + 1 : 1;
            Write("caught", who);
        }

        private void HandleGripEmpty() { stats.gripEmpties++; Write("grip_empty", ""); }
        private void HandleFellOff() { stats.fallsOff++; Write("fell_off", ""); }
        private void HandleRespawned() { stats.respawns++; Write("respawned", ""); }
        private void HandleDebug(string what) { stats.debugUses++; Write("debug", what); }

        // Times and catches mean something else with an assist on.
        private void HandleAssist(string what)
        {
            stats.assists.Add($"{what} at {Now:0} s");
            Write("assist", what);
        }

        private string assistsNow = "";
        private void NoteAssists()
        {
            GameSettings.Data s = GameSettings.Current;
            var ci = CultureInfo.InvariantCulture;
            string now = "";
            if (s.suspicion < 1f) now += $" suspicion x{s.suspicion.ToString("0.##", ci)}";
            if (s.gripLoss < 1f) now += $" grip loss x{s.gripLoss.ToString("0.##", ci)}";
            if (s.freezeByPress) now += " freeze by press";
            if (now == assistsNow) return;
            assistsNow = now;
            HandleAssist(now == "" ? "all off" : now.Trim());
        }

        private void HandleStomp() { stats.stompsHanging++; Write("stomp_grip", ""); }
        private void HandleHeat(Component bulb) => Write("heat_hop", bulb != null ? bulb.name : "");
        private void HandleGlass(Component glass) { stats.glassesRung++; Write("glass_rang", glass != null ? glass.name : ""); }
        private void HandleNeedle(Component tip) { stats.needlePricks++; Write("needle_prick", tip != null ? tip.name : ""); }

        private void HandleCheckpoint(Component checkpoint)
        {
            var cp = checkpoint as Checkpoint;
            int order = cp != null ? cp.Order : 0;
            stats.bestCheckpoint = Mathf.Max(stats.bestCheckpoint, order);
            if (!stats.timeToCheckpoint.ContainsKey(order)) stats.timeToCheckpoint[order] = Now;
            Write("checkpoint", $"{checkpoint.name} order {order}");
        }

        private void StartFrameRateStage()
        {
            frameRateStarted = true;
            StageClock clock = StageClock.Instance;
            frameRate.StartStage($"{clock.TimeText} {clock.Current.title}");
        }

        private void HandleSaveLoaded(Component checkpoint)
        {
            stats.startedFrom = checkpoint != null ? checkpoint.name : "save";
            Write("save_loaded", stats.startedFrom);
        }

        // Whether testers stay to listen, or walk on, tells us if the talking ornaments land.
        private void HandleDialogueStarted(Component ornament) => Write("dialogue_start", ornament.name);

        private void HandleDialogueFinished(Component ornament)
        {
            stats.dialoguesHeard.Add(ornament.name);
            Write("dialogue_end", ornament.name);
        }

        private void HandleMemoryFound(Component ornament)
        {
            stats.memoriesFound.Add(ornament.name);
            Write("memory_found", ornament.name);
        }

        private void HandleCatWoke(Component cat) => Write("cat_woke", "");
        private void HandleCatSwat(Component _) { stats.catSwats++; Write("cat_swat", ""); }
        private void HandleCatChase(Component _) => Write("cat_chase_start", "");
        private void HandleCatChaseEnded(Component chase) =>
            Write("cat_chase_end", chase is CatChase c ? $"closest {c.ClosestGap.ToString("0.0", CultureInfo.InvariantCulture)} u" : "");

        private void HandleStage(Component clock)
        {
            var c = clock as StageClock;
            string what = c != null && c.Current != null ? $"{c.TimeText} {c.Current.title}" : clock.name;
            stats.stages.Add($"{what} at {Now:0} s");
            StartFrameRateStage();
            Write("stage", what);
        }

        // How many tries the finale takes tells us whether the last chase is fair.
        private void HandleMidnight(Component _) { stats.midnightTries++; Write("midnight_start", $"try {stats.midnightTries}"); }
        private void HandleChimesMissed() => Write("chimes_missed", "");
        private void HandleTooEarly() => Write("star_too_early", "");

        private void HandleGoal()
        {
            if (stats.timeToGoal < 0f) stats.timeToGoal = Now;
            Write("goal", "");
        }

        private void HandleState(MomiqState state)
        {
            if (state != MomiqState.Hanging) return;
            stats.hangs++;
            Write("hang_start", momiq.CurrentHold?.Collider != null ? momiq.CurrentHold.Collider.name : "");
        }

        // A freeze is sorted by what Grandma was doing when it started. Freezing in the
        // warning (clicks stopped, she has not looked yet) is the sign a player has learned
        // the tell; freezing well into her look means they reacted to seeing her turn.
        private void HandleFrozen(bool frozen)
        {
            if (!frozen)
            {
                Write("freeze_end", (Now - freezeStartedAt).ToString("0.00", CultureInfo.InvariantCulture) + " s");
                return;
            }
            freezeStartedAt = Now;
            stats.freezes++;
            string kind = "no_grandma";
            if (grandma != null)
            {
                switch (grandma.Phase)
                {
                    case GrandmaPhase.GlanceWarning:
                        kind = "in_warning";
                        stats.freezesInWarning++;
                        if (stats.firstWarningFreeze < 0f) stats.firstWarningFreeze = Now;
                        break;
                    case GrandmaPhase.Looking when grandma.PhaseElapsed <= lateFreezeWindow:
                        kind = "just_after_look";
                        stats.freezesJustAfterLook++;
                        break;
                    case GrandmaPhase.Looking:
                        kind = "late_in_look";
                        stats.freezesLateInLook++;
                        break;
                    default:
                        kind = "while_knitting";
                        stats.freezesWhileKnitting++;
                        break;
                }
            }
            Write("freeze_start", kind);
        }

        // ---------------- Files ----------------

        // Time.time reads 0 while the Editor leaves Play mode; never let the log's clock go backwards.
        private float lastNow;
        private float Now => lastNow = Mathf.Max(lastNow, Time.time - sessionStart);

        private bool OpenFiles()
        {
            try
            {
                Directory.CreateDirectory(FolderPath);
                string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
                string prefix = Application.isEditor ? "editor" : "play";
                FilePath = Path.Combine(FolderPath, $"{prefix}_{stamp}.csv");
                summaryPath = Path.Combine(FolderPath, $"{prefix}_{stamp}_summary.txt");
                csv = new StreamWriter(FilePath, false, new UTF8Encoding(false)) { AutoFlush = true };
                csv.WriteLine(Header);
                sessionStart = Time.time;
                return true;
            }
            catch (Exception e)
            {
                // Logging must never stop a playtest; say why and carry on without it.
                Debug.LogWarning($"PlaytestLogger: could not create log files in {FolderPath}: {e.Message}", this);
                csv = null;
                return false;
            }
        }

        private void CloseFiles()
        {
            if (csv == null) return;
            Write("session_end", "");
            csv.Dispose();
            csv = null;
        }

        private void Write(string evt, string detail)
        {
            if (csv == null) return;
            if (momiq != null)
            {
                lastPosition = momiq.transform.position;
                lastState = momiq.State + (momiq.IsFrozen ? "+frozen" : "");
            }
            if (grip != null) lastGrip = grip.Grip;
            Vector3 p = lastPosition;
            float suspicion = 0f;
            foreach (Watcher w in Watcher.All) suspicion = Mathf.Max(suspicion, w.Suspicion);
            var ci = CultureInfo.InvariantCulture;
            csv.WriteLine(string.Join(",",
                Now.ToString("0.00", ci), evt, Csv(detail),
                p.x.ToString("0.0", ci), p.y.ToString("0.0", ci), p.z.ToString("0.0", ci),
                lastState,
                lastGrip.ToString("0", ci), suspicion.ToString("0", ci),
                grandma != null ? grandma.Phase.ToString() : ""));
            if (evt != "sample") WriteSummary();
        }

        private static string Csv(string s) => s.Contains(",") || s.Contains("\"") ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

        private void WriteSummary()
        {
            string T(float t) => t < 0f ? "not reached" : $"{Mathf.FloorToInt(t / 60f)}:{Mathf.FloorToInt(t % 60f):00} (m:ss)";
            var sb = new StringBuilder();
            sb.AppendLine("Twelve Chimes playtest summary");
            sb.AppendLine($"Log file:               {Path.GetFileName(FilePath)}");
            sb.AppendLine($"Session length:         {T(Now)}");
            sb.AppendLine($"Best checkpoint:        {stats.bestCheckpoint}");
            string goalHeightNote = goalHeight.HasValue ? $" (star center: {goalHeight.Value:0.0} u)" : "";
            sb.AppendLine($"Highest point reached:  {stats.maxHeight:0.0} u{goalHeightNote}");
            for (int order = 1; order <= checkpointCount; order++)
                sb.AppendLine($"Time to checkpoint {order}:   {T(stats.timeToCheckpoint.TryGetValue(order, out float reached) ? reached : -1f)}");
            sb.AppendLine($"Started from:           {stats.startedFrom ?? "the beginning (no save)"}");
            sb.AppendLine($"Ornaments heard out:    {(stats.dialoguesHeard.Count > 0 ? string.Join(", ", stats.dialoguesHeard) : "none")}");
            sb.AppendLine($"Memories found:         {(stats.memoriesFound.Count > 0 ? string.Join(", ", stats.memoriesFound) : "none")}");
            sb.AppendLine($"Assists used:           {(stats.assists.Count > 0 ? string.Join(", ", stats.assists) : "none")}");
            sb.AppendLine($"Stages started:         {(stats.stages.Count > 0 ? string.Join(", ", stats.stages) : "only the first")}");
            sb.AppendLine($"Time to the star:       {T(stats.timeToGoal)}");
            sb.AppendLine();
            string byWho = string.Join(", ", stats.catchesBy.Select(kv => $"{kv.Key} {kv.Value}"));
            sb.AppendLine($"Caught:                 {stats.catches}{(stats.catches > 0 ? $" ({byWho})" : "")}");
            sb.AppendLine($"Grip ran out:           {stats.gripEmpties}");
            sb.AppendLine($"Fell off (safety net):  {stats.fallsOff}");
            sb.AppendLine($"Needle pricks:          {stats.needlePricks}");
            sb.AppendLine($"Crystal glasses rung:   {stats.glassesRung}");
            sb.AppendLine($"Stomps while hanging:   {stats.stompsHanging}");
            sb.AppendLine($"Knocked down by Mosh:   {stats.catSwats}");
            if (stats.midnightTries > 0) sb.AppendLine($"Tries at midnight:      {stats.midnightTries}");
            sb.AppendLine($"Branch grabs:           {stats.hangs}");
            sb.AppendLine();
            sb.AppendLine($"Freezes:                {stats.freezes}");
            sb.AppendLine($"  in the warning (clicks stopped, before she looked): {stats.freezesInWarning}");
            sb.AppendLine($"  just after she looked (first {lateFreezeWindow:0.0} s):           {stats.freezesJustAfterLook}");
            sb.AppendLine($"  late in her look (probably caught moving):         {stats.freezesLateInLook}");
            sb.AppendLine($"  while she was knitting (not needed):               {stats.freezesWhileKnitting}");
            sb.AppendLine($"First freeze in the warning: {T(stats.firstWarningFreeze)}, after {stats.catchesBeforeFirstWarningFreeze} catch(es)");
            sb.AppendLine();
            sb.AppendLine($"Frame rate (target 60) at {Screen.width} x {Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.processorType}:");
            if (TestTools.Benchmark) sb.AppendLine($"  {QualitySettings.names[QualitySettings.GetQualityLevel()]} quality, VSync {(QualitySettings.vSyncCount > 0 ? "on" : "off")}");
            frameRate.AppendTo(sb);
            sb.AppendLine();
            sb.AppendLine(stats.debugUses > 0
                ? $"DEBUG KEYS USED {stats.debugUses} time(s): times and counts after that are not a fair run."
                : "Debug keys not used.");
            try { File.WriteAllText(summaryPath, sb.ToString()); }
            catch (Exception e) { Debug.LogWarning($"PlaytestLogger: could not write summary: {e.Message}", this); }
        }
    }
}
