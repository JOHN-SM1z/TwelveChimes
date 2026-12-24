using System;
using System.Collections.Generic;
using System.IO;
using TwelveChimes.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Autosave. Checkpoint progress and completed ornament dialogue are written to a small JSON
    /// file in Application.persistentDataPath. On start Momiq is put back on the saved checkpoint,
    /// the StageClock picks the matching hour, and completed dialogue is remembered.
    /// Steam Cloud will sync this same file later.
    /// </summary>
    // Runs before the StageClock's Start, so the clock already sees the loaded checkpoint.
    [DefaultExecutionOrder(-50)]
    public class SaveSystem : MonoBehaviour
    {
        [Serializable]
        public class SaveData
        {
            public int version = CurrentVersion;
            public string scene;
            public int stage;           // 0 = Stage 1 (7 PM)
            public int checkpointOrder; // the best checkpoint reached
            public string checkpointName;
            // IDs of heard dialogues: ornaments, and since Phase 4 also story scenes (same list, so old saves still fit).
            public string[] heardOrnaments = Array.Empty<string>();
            public string[] foundMemories = Array.Empty<string>(); // IDs of touched memory ornaments (since v3)
            public int finishedEvenings; // how often the star was touched (since v4)
            public int caughtThisEvening;          // (since v5)
            public bool skippedThisEvening;        // "Skip this climb" was used (since v5)
            public bool cheatedThisEvening;        // a cheat key of the test versions was used (since v5)
            public string[] achievements = Array.Empty<string>(); // IDs, see Achievements.cs (since v5)
            public string savedAt;      // local time, only for people reading the file
        }

        // Raise when the file layout changes, and migrate older data in ReadFile.
        public const int CurrentVersion = 5;
        public const string SaveProblem = "Could not save. Check free disk space.";
        public const string HeldNote = "Your saved evening can't be opened yet. The game keeps trying.";
        private const double SaveRetrySeconds = 2d;

        [Tooltip("File name inside Application.persistentDataPath.")]
        [SerializeField] private string fileName = "save.json";
        [Tooltip("Load the save when you press Play in the Editor. Turn off to always start at 7 PM while testing (saving still happens).")]
        [SerializeField] private bool loadInEditor = true;

        public static SaveSystem Instance { get; private set; }
        public string FilePath => Path.Combine(TestTools.DataPath, fileName);
        /// <summary>What was loaded at start, or null if the game started fresh.</summary>
        public SaveData Loaded { get; private set; }

        private readonly HashSet<string> heardOrnaments = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> foundMemories = new HashSet<string>(StringComparer.Ordinal);
        private bool dirty;
        private double retrySaveAt;
        private double readAgainAt;
        private int finishedEvenings;
        private readonly HashSet<string> achievements = new HashSet<string>(StringComparer.Ordinal);

        public int CaughtThisEvening { get; private set; }
        public bool SkippedThisEvening { get; private set; }
        /// <summary>This evening earns no achievements: a tester used the cheat keys.</summary>
        public bool CheatedThisEvening { get; private set; }
        public int FinishedEvenings => finishedEvenings;
        /// <summary>The evening is over, but that could not be written yet. It is tried again every two seconds.</summary>
        public bool EndingSavePending { get; private set; }
        /// <summary>The version of the save that was read at the start, 0 without one.</summary>
        public int LoadedVersion { get; private set; }
        /// <summary>There is a save, but another program was holding it at the start. The title waits for it.</summary>
        public bool Held { get; private set; }
        public void MarkCheated() { CheatedThisEvening = true; dirty = true; }
        public bool HasEarned(string achievement) => achievements.Contains(achievement);

        /// <summary>Remembers an achievement. False if he had it already.</summary>
        public bool Earn(string achievement)
        {
            if (!achievements.Add(achievement)) return false;
            dirty = true;
            return true;
        }

        public bool HasHeardOrnament(string saveId) => HasHeard(saveId);
        /// <summary>Was this dialogue (an ornament's or a story scene's) heard to the end?</summary>
        public bool HasHeard(string saveId) => !string.IsNullOrEmpty(saveId) && heardOrnaments.Contains(saveId);

        /// <summary>Remembers a dialogue as heard and saves at the end of the frame.</summary>
        public void MarkHeard(string saveId)
        {
            if (!string.IsNullOrWhiteSpace(saveId) && heardOrnaments.Add(saveId)) dirty = true;
        }

        public bool HasFoundMemory(string saveId) => !string.IsNullOrEmpty(saveId) && foundMemories.Contains(saveId);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("SaveSystem: there are two in the scene. Keep one.", this);
                enabled = false;
                return;
            }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void OnEnable()
        {
            GameEvents.OnCheckpoint += MarkDirty;
            GameEvents.OnStageChanged += MarkDirty;
            GameEvents.OnDialogueFinished += RecordHeardOrnament;
            GameEvents.OnMemoryFound += RecordMemory;
            GameEvents.OnCaught += RecordCaught;
            GameEvents.OnAssistUsed += RecordAssist;
        }

        private void OnDisable()
        {
            GameEvents.OnCheckpoint -= MarkDirty;
            GameEvents.OnStageChanged -= MarkDirty;
            GameEvents.OnDialogueFinished -= RecordHeardOrnament;
            GameEvents.OnMemoryFound -= RecordMemory;
            GameEvents.OnCaught -= RecordCaught;
            GameEvents.OnAssistUsed -= RecordAssist;
        }

        private void Start()
        {
            if (Application.isEditor && !loadInEditor) return;
            SaveData data = ReadFile();
            if (data == null) return;
            // Whatever else is wrong with the save: the memories he found stay in the album.
            foundMemories.UnionWith(data.foundMemories);
            finishedEvenings = data.finishedEvenings;
            achievements.UnionWith(data.achievements);

            string scene = SceneManager.GetActiveScene().name;
            if (data.scene != scene)
            {
                Debug.Log($"SaveSystem: the save is for scene '{data.scene}', this is '{scene}'. Starting fresh here.", this);
                return;
            }

            Checkpoint target = FindCheckpoint(data.checkpointOrder, data.checkpointName);
            if (target == null || CheckpointManager.Instance == null) return;
            if (target.Order != data.checkpointOrder)
                Debug.LogWarning($"SaveSystem: checkpoint {data.checkpointOrder} is gone from the scene; using {target.name} instead.", this);

            heardOrnaments.UnionWith(data.heardOrnaments);
            CaughtThisEvening = data.caughtThisEvening;
            SkippedThisEvening = data.skippedThisEvening;
            CheatedThisEvening = data.cheatedThisEvening;
            // A new evening after the ending: only the memories came along. Nothing to continue.
            if (data.checkpointOrder == 0 && heardOrnaments.Count == 0) return;
            Loaded = data;
            CheckpointManager.Instance.RestoreTo(target);
            GameEvents.RaiseSaveLoaded(target);
        }

        // A checkpoint and the stage it starts arrive in the same frame, so the file is written
        // once at the end of the frame, with both.
        private void MarkDirty(Component _) => dirty = true;

        private void RecordCaught(Component _) { CaughtThisEvening++; dirty = true; }

        private void RecordAssist(string what) { if (what == "skip_this_climb") { SkippedThisEvening = true; dirty = true; } }

        private void RecordHeardOrnament(Component source)
        {
            if (source is TalkingOrnament ornament) MarkHeard(ornament.SaveId);
        }

        private void RecordMemory(Component source)
        {
            if (source is MemoryOrnament memory && !string.IsNullOrWhiteSpace(memory.Story.saveId)
                && foundMemories.Add(memory.Story.saveId)) dirty = true;
        }

        private void LateUpdate()
        {
            if (dirty && Time.unscaledTimeAsDouble >= retrySaveAt) Save();
        }

        private void OnApplicationQuit()
        {
            if (dirty && isActiveAndEnabled) Save();
        }

        public void Save()
        {
            if (EndingSavePending) dirty = !StartNewEvening();
            else
            {
                var manager = CheckpointManager.Instance;
                if (manager == null || manager.Current == null) return;
                dirty = !Write(StageClock.Instance != null ? Mathf.Max(0, StageClock.Instance.StageIndex) : 0, manager.Current.Order, manager.Current.name);
            }
            retrySaveAt = dirty ? Time.unscaledTimeAsDouble + SaveRetrySeconds : 0d;
        }

        /// <summary>The ending is over: the next start is a new evening at 7 PM. The found memories stay.</summary>
        public void FinishEvening()
        {
            finishedEvenings++;
            EndingSavePending = true;
            Save();
        }

        /// <summary>The next start is 7 PM again, and the found memories stay. Load the scene afterwards.</summary>
        public bool StartNewEvening()
        {
            if (!Write(0, 0, "", newEvening: true)) return false;
            heardOrnaments.Clear();
            CaughtThisEvening = 0;
            SkippedThisEvening = false;
            CheatedThisEvening = false;
            EndingSavePending = false;
            dirty = false;
            enabled = false; // nothing of the old evening may be saved over it
            return true;
        }

        private bool Write(int stage, int checkpointOrder, string checkpointName, bool newEvening = false)
        {
            try { TakeOverHeld(); }
            catch (Exception e)
            {
                if (SafeFile.IsHeld(e)) return false; // still held: writing would fail, too
                Held = false;                         // it can be reached, but it is broken: SafeFile keeps a copy
            }
            var data = new SaveData
            {
                scene = SceneManager.GetActiveScene().name,
                stage = stage,
                checkpointOrder = checkpointOrder,
                checkpointName = checkpointName,
                heardOrnaments = newEvening ? Array.Empty<string>() : new List<string>(heardOrnaments).ToArray(),
                foundMemories = new List<string>(foundMemories).ToArray(),
                finishedEvenings = finishedEvenings,
                caughtThisEvening = newEvening ? 0 : CaughtThisEvening,
                skippedThisEvening = !newEvening && SkippedThisEvening,
                cheatedThisEvening = !newEvening && CheatedThisEvening,
                achievements = new List<string>(achievements).ToArray(),
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            return SafeFile.Write(FilePath, data);
        }

        /// <summary>For the title: true as soon as a held save can be opened. Then load the scene again.</summary>
        public bool ReadableAgain()
        {
            if (!Held || Time.unscaledTimeAsDouble < readAgainAt) return false;
            readAgainAt = Time.unscaledTimeAsDouble + SaveRetrySeconds;
            if (OldSaves.Unfinished)
            {
                OldSaves.Bring();
                return !OldSaves.Unfinished;
            }
            try { File.ReadAllText(FilePath); return true; }
            catch (Exception e) { return !SafeFile.IsHeld(e); }
        }

        // He began a new evening while the save was held. Its evening is kept as a copy (SafeFile), and what stays for good
        // comes along: memories, finished evenings, achievements.
        private void TakeOverHeld()
        {
            if (!Held) return;
            if (OldSaves.Unfinished) OldSaves.Bring();
            SaveData old = File.Exists(FilePath) ? Parse(File.ReadAllText(FilePath)) : null;
            Held = false;
            if (old == null) return;
            SafeFile.MarkUnread(FilePath);
            foundMemories.UnionWith(old.foundMemories);
            achievements.UnionWith(old.achievements);
            finishedEvenings += old.finishedEvenings;
        }

        /// <summary>Deletes the save file. The next start begins at 7 PM under the tree.</summary>
        public void DeleteSave()
        {
            dirty = false;
            enabled = false; // or the end of this frame would write it again
            DeleteFile(FilePath);
        }

        public static void DeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"SaveSystem: could not delete {path}: {e.Message}");
            }
        }

        // A benchmark measures the hour itself. With the stories still to come, the dance and the chase would only begin after it.
        private static string[] HeardBefore(int order)
        {
            var heard = new List<string> { "laylo_wish" };
            if (order > 7) heard.AddRange(new[] { "phone_call", "yaltiroq_legend" });
            if (order > 8) heard.Add("kosmonavt_1979");
            return heard.ToArray();
        }

        private SaveData ReadFile()
        {
            if (TestTools.BenchmarkCheckpoint is int order)
                return new SaveData { scene = SceneManager.GetActiveScene().name, checkpointOrder = order, heardOrnaments = HeardBefore(order) };
            Held = OldSaves.Unfinished;
            if (!File.Exists(FilePath)) return null;
            try
            {
                SaveData data = Parse(SafeFile.ReadText(FilePath));
                // Before v5 nobody counted, so an evening that had already begun can't prove that he was never caught.
                LoadedVersion = data.version;
                if (data.version < 5 && (data.checkpointOrder > 0 || data.heardOrnaments.Length > 0)) data.caughtThisEvening = 1;
                data.version = CurrentVersion;
                return data;
            }
            catch (Exception e)
            {
                // Start fresh instead of crashing. Before the first save there is a copy of the file for a look later.
                Debug.LogWarning($"SaveSystem: could not read {FilePath} ({e.Message}). Starting fresh; the file will be kept as {fileName}.bad", this);
                SafeFile.MarkUnread(FilePath);
                Held = SafeFile.IsHeld(e);
                return null;
            }
        }

        private static SaveData Parse(string json)
        {
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || string.IsNullOrEmpty(data.scene)) throw new Exception("the file is empty or not a save");
            if (data.version > CurrentVersion) throw new Exception($"it is from a newer version of the game (v{data.version})");
            data.heardOrnaments ??= Array.Empty<string>();
            data.foundMemories ??= Array.Empty<string>(); // v1 and v2 saves have none
            data.achievements ??= Array.Empty<string>(); // none before v5
            return data;
        }

        // The saved checkpoint, or if the scene changed since, the highest one below it.
        private static Checkpoint FindCheckpoint(int order, string checkpointName)
        {
            Checkpoint best = null;
            foreach (Checkpoint cp in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            {
                if (cp.Order > order) continue;
                // Two can share an Order (Part Way). The later one only counts if the save names it.
                if (cp.Order == order && cp.PartWay > 0 && cp.name != checkpointName) continue;
                if (best == null || cp.IsBeyond(best)) best = cp;
            }
            return best;
        }
    }
}
