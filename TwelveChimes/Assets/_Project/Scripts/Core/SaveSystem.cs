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
        private int finishedEvenings;
        private readonly HashSet<string> achievements = new HashSet<string>(StringComparer.Ordinal);

        public int CaughtThisEvening { get; private set; }
        public bool SkippedThisEvening { get; private set; }
        /// <summary>This evening earns no achievements: a tester used the cheat keys.</summary>
        public bool CheatedThisEvening { get; private set; }
        public int FinishedEvenings => finishedEvenings;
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
            if (!dirty) return;
            dirty = false;
            Save();
        }

        public void Save()
        {
            var manager = CheckpointManager.Instance;
            if (manager == null || manager.Current == null) return;
            Write(StageClock.Instance != null ? Mathf.Max(0, StageClock.Instance.StageIndex) : 0, manager.Current.Order, manager.Current.name);
        }

        /// <summary>The ending is over: the next start is a new evening at 7 PM. The found memories stay.</summary>
        public void FinishEvening()
        {
            finishedEvenings++;
            StartNewEvening();
        }

        /// <summary>The next start is 7 PM again, and the found memories stay. Load the scene afterwards.</summary>
        public void StartNewEvening()
        {
            heardOrnaments.Clear();
            CaughtThisEvening = 0;
            SkippedThisEvening = false;
            CheatedThisEvening = false;
            Write(0, 0, "");
            dirty = false;
            enabled = false; // nothing of the old evening may be saved over it
        }

        private void Write(int stage, int checkpointOrder, string checkpointName)
        {
            var data = new SaveData
            {
                scene = SceneManager.GetActiveScene().name,
                stage = stage,
                checkpointOrder = checkpointOrder,
                checkpointName = checkpointName,
                heardOrnaments = new List<string>(heardOrnaments).ToArray(),
                foundMemories = new List<string>(foundMemories).ToArray(),
                finishedEvenings = finishedEvenings,
                caughtThisEvening = CaughtThisEvening,
                skippedThisEvening = SkippedThisEvening,
                cheatedThisEvening = CheatedThisEvening,
                achievements = new List<string>(achievements).ToArray(),
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            };

            string temp = FilePath + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                // Write a temp file first, then swap it in, so a crash mid-write never leaves half a save.
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                // A full disk or a locked file must not stop the game; the next checkpoint tries again.
                Debug.LogWarning($"SaveSystem: could not write {FilePath}: {e.Message}", this);
            }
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

        private SaveData ReadFile()
        {
            if (TestTools.BenchmarkCheckpoint is int order)
                return new SaveData { scene = SceneManager.GetActiveScene().name, checkpointOrder = order, heardOrnaments = new[] { "laylo_wish" } };
            if (!File.Exists(FilePath)) return null;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (data == null || string.IsNullOrEmpty(data.scene)) throw new Exception("the file is empty or not a save");
                if (data.version > CurrentVersion) throw new Exception($"it is from a newer version of the game (v{data.version})");
                data.heardOrnaments ??= Array.Empty<string>();
                data.foundMemories ??= Array.Empty<string>(); // v1 and v2 saves have none
                data.achievements ??= Array.Empty<string>(); // none before v5
                // Before v5 nobody counted, so an evening that had already begun can't prove that he was never caught.
                if (data.version < 5 && (data.checkpointOrder > 0 || data.heardOrnaments.Length > 0)) data.caughtThisEvening = 1;
                data.version = CurrentVersion;
                return data;
            }
            catch (Exception e)
            {
                // Keep the broken file for a look later, and start fresh instead of crashing.
                Debug.LogWarning($"SaveSystem: could not read {FilePath} ({e.Message}). Starting fresh; the file was kept as {fileName}.bad", this);
                try { File.Copy(FilePath, FilePath + ".bad", true); } catch (Exception) { /* nothing more to do */ }
                return null;
            }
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
