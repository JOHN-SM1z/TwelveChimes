using System;
using System.Collections.Generic;
using TwelveChimes.World;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The game's side of the achievements: it notices them and remembers them in the save. Steam only has to be told
    /// (IAchievementService), which comes with the Steam version. The IDs are what gets typed into Steamworks: never change
    /// one after the release. Using the assists costs nothing; only "nobody saw him" can't be had with a skipped climb.
    /// </summary>
    public class Achievements : MonoBehaviour
    {
        /// <summary>Steam (or another shop) plugs in here.</summary>
        public interface IService { void Unlock(string id); }

        public const string FirstBranch = "FIRST_BRANCH";      // reached the tree at 8 PM
        public const string AcrossTheRoom = "ACROSS_THE_ROOM"; // over the tinsel, the cabinet and the carpet, back to the tree
        public const string LightsOn = "LIGHTS_ON";            // reached 10 PM
        public const string FirstMemory = "FIRST_MEMORY";
        public const string AllMemories = "ALL_MEMORIES";      // all twelve
        public const string OutOfReach = "OUT_OF_REACH";       // Mosh gave up at 11:55 PM without one hit
        public const string TwelfthChime = "TWELFTH_CHIME";    // touched the star in time
        public const string NobodySaw = "NOBODY_SAW";          // a whole evening without being caught

        public static readonly string[] All = { FirstBranch, AcrossTheRoom, LightsOn, FirstMemory, AllMemories, OutOfReach, TwelfthChime, NobodySaw };

        /// <summary>Set by the Steam version before the first scene. Null = only remembered in the save.</summary>
        public static IService Service { get; set; }

        [Tooltip("The checkpoint that starts 8 PM (Order).")]
        [SerializeField] private int firstBranchOrder = 2;
        [Tooltip("The checkpoint at the end of the way through the room.")]
        [SerializeField] private Checkpoint afterTheRoom;
        [Tooltip("The checkpoint that starts 10 PM (Order).")]
        [SerializeField] private int lightsOrder = 6;

        [Tooltip("The checkpoints where Mosh starts to climb after him, and where he gives up (Order).")]
        [SerializeField] private int chaseFrom = 9, chaseTo = 10;

        private const int KnownSince = 5; // the version of the save that first wrote achievements down

        private int swats = -1; // hits since the chase began; -1 = he did not climb it from its beginning
        private bool skipping;  // the next checkpoint is one he is carried to

        private void OnEnable()
        {
            GameEvents.OnCheckpoint += HandleCheckpoint;
            GameEvents.OnMemoryFound += HandleMemory;
            GameEvents.OnCatSwat += HandleSwat;
            GameEvents.OnSaveLoaded += HandleLoaded;
            GameEvents.OnGoalReached += HandleStar;
            GameEvents.OnRespawned += HandleRespawned;
            GameEvents.OnAssistUsed += HandleAssist;
        }

        private void OnDisable()
        {
            GameEvents.OnCheckpoint -= HandleCheckpoint;
            GameEvents.OnMemoryFound -= HandleMemory;
            GameEvents.OnCatSwat -= HandleSwat;
            GameEvents.OnSaveLoaded -= HandleLoaded;
            GameEvents.OnGoalReached -= HandleStar;
            GameEvents.OnRespawned -= HandleRespawned;
            GameEvents.OnAssistUsed -= HandleAssist;
        }

        private void Start()
        {
            SaveSystem save = SaveSystem.Instance;
            if (save == null) return;
            // Saves from before version 5 know what he did, but not that it was worth something. (Asks the save and not the
            // ornaments: they may not have looked into it yet.) Newer saves know it: in a test version an evening
            // with cheat keys must not earn something after all, once the next evening begins. The sold version has no such keys and
            // looks at every save, or a memory a tester once found with them could never count again.
            if (save.LoadedVersion < KnownSince || !TestTools.On)
            {
                int found = 0;
                foreach (MemoryOrnament memory in MemoryOrnament.All) if (save.HasFoundMemory(memory.Story.saveId)) found++;
                if (found > 0) Earn(FirstMemory);
                if (found > 0 && found == MemoryOrnament.All.Count) Earn(AllMemories);
                if (save.FinishedEvenings > 0) Earn(TwelfthChime);
            }
            // Steam may have missed some: earned without a connection, or before the Steam version.
            if (Service == null) return;
            foreach (string id in All) if (SaveSystem.Instance.HasEarned(id)) Service.Unlock(id);
        }

        private static void Earn(string id)
        {
            SaveSystem save = SaveSystem.Instance;
            if (save == null || save.CheatedThisEvening || !save.Earn(id)) return;
            Service?.Unlock(id);
        }

        private void HandleCheckpoint(Component source)
        {
            if (!(source is Checkpoint checkpoint)) return;
            if (checkpoint.Order == chaseFrom) swats = 0;
            if (skipping) { skipping = false; return; } // he didn't climb to this one; the next ones count again
            if (checkpoint.Order >= firstBranchOrder) Earn(FirstBranch);
            if (checkpoint == afterTheRoom) Earn(AcrossTheRoom);
            if (checkpoint.Order >= lightsOrder) Earn(LightsOn);
            if (checkpoint.Order == chaseTo && swats == 0) Earn(OutOfReach);
        }

        private static void HandleMemory(Component _)
        {
            Earn(FirstMemory);
            foreach (MemoryOrnament memory in MemoryOrnament.All) if (!memory.Found) return;
            Earn(AllMemories);
        }

        private void HandleSwat(Component _) { if (swats >= 0) swats++; }

        private void HandleAssist(string what) { if (what == "skip_this_climb") skipping = true; }

        // Caught during the chase: Mosh starts all over again, so the hits do, too.
        private void HandleRespawned()
        {
            Checkpoint current = CheckpointManager.Instance != null ? CheckpointManager.Instance.Current : null;
            if (swats > 0 && current != null && current.Order == chaseFrom) swats = 0;
        }

        // A saved evening that begins at the start of the chase.
        private void HandleLoaded(Component source) { if (source is Checkpoint checkpoint && checkpoint.Order == chaseFrom) swats = 0; }

        private static void HandleStar()
        {
            Earn(TwelfthChime);
            SaveSystem save = SaveSystem.Instance;
            if (save != null && save.CaughtThisEvening == 0 && !save.SkippedThisEvening) Earn(NobodySaw);
        }
    }
}
