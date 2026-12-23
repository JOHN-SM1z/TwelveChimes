using System;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Game-wide events. Systems shout here instead of holding references to each other,
    /// so a watcher never needs to know the checkpoint system exists (and vice versa).
    /// </summary>
    public static class GameEvents
    {
        /// <summary>A watcher's suspicion reached 100. The argument is the watcher.</summary>
        public static event Action<Component> OnCaught;
        /// <summary>A new, higher checkpoint was reached. The argument is the checkpoint.</summary>
        public static event Action<Component> OnCheckpoint;
        /// <summary>Momiq's grip ran out and he let go.</summary>
        public static event Action OnGripEmpty;
        /// <summary>Momiq fell somewhere with nothing to land on; he should respawn.</summary>
        public static event Action OnFellOff;
        /// <summary>Momiq touched the star.</summary>
        public static event Action OnGoalReached;
        /// <summary>Momiq was put back at a checkpoint (after being caught or falling off).</summary>
        public static event Action OnRespawned;
        /// <summary>A debug key was used (skip, god mode...). Logged so playtest numbers stay honest.</summary>
        public static event Action<string> OnDebugAction;
        /// <summary>An assist from the menu was used or changed (for the playtest log).</summary>
        public static event Action<string> OnAssistUsed;
        /// <summary>Momiq touched needle tips at a branch end. The argument is the tip.</summary>
        public static event Action<Component> OnNeedlePrick;
        /// <summary>Grip ran out while standing next to a hot bulb and Momiq hopped away. The argument is the bulb.</summary>
        public static event Action<Component> OnHeatHop;
        /// <summary>The dancers' stomp hit while Momiq was hanging, and cost him grip.</summary>
        public static event Action OnStompGrip;
        /// <summary>A new stage (hour of the evening) started. The argument is the StageClock.</summary>
        public static event Action<Component> OnStageChanged;
        /// <summary>The game started from the save file. The argument is the checkpoint Momiq was put on.</summary>
        public static event Action<Component> OnSaveLoaded;
        /// <summary>A talking ornament started / finished all its lines. The argument is the TalkingOrnament.</summary>
        public static event Action<Component> OnDialogueStarted;
        public static event Action<Component> OnDialogueFinished;
        /// <summary>Mosh the cat woke up. The argument is the CatBehaviour.</summary>
        public static event Action<Component> OnCatWoke;
        /// <summary>Mosh's pounce knocked Momiq off. The argument is Momiq's controller.</summary>
        public static event Action<Component> OnCatSwat;
        /// <summary>Mosh starts climbing the tree after Momiq / jumps down again. The argument is the CatChase.</summary>
        public static event Action<Component> OnCatChase;
        public static event Action<Component> OnCatChaseEnded;
        /// <summary>Something crashed down by the tree (a knocked candy). Arguments: where it landed, and the point on the tree it fell from.</summary>
        public static event Action<Vector3, Vector3> OnLoudNoise;

        /// <summary>Momiq bumped one of Grandma's crystal glasses. The argument is the CrystalGlass.</summary>
        public static event Action<Component> OnGlassRang;

        /// <summary>Momiq stands in front of the wall carpet for the first time. The argument is the WallCarpet.</summary>
        public static event Action<Component> OnCamouflaged;
        /// <summary>Momiq stands where the branches stop and the way goes on across the room.</summary>
        public static event Action<Component> OnBranchesEnd;

        /// <summary>Everyone turns to the tree (or to a ringing glass). Arguments: the point they look at, seconds until their eyes are on it, seconds they look.</summary>
        public static event Action<Vector3, float, float> OnEveryoneLooks;

        /// <summary>Momiq touched a memory ornament and its card has closed. The argument is the MemoryOrnament.</summary>
        public static event Action<Component> OnMemoryFound;

        /// <summary>7 PM: Laylo has whispered her wish, the climb begins.</summary>
        public static event Action OnWishMade;
        /// <summary>11:59 PM: the finale starts, or starts again after a miss. The argument is the Finale.</summary>
        public static event Action<Component> OnMidnight;
        /// <summary>A chime struck. The argument is its number, 1 to 12.</summary>
        public static event Action<int> OnChime;
        /// <summary>The twelfth chime faded and the star was not touched.</summary>
        public static event Action OnChimesMissed;
        /// <summary>Momiq touched the star before the twelfth chime.</summary>
        public static event Action OnStarTooEarly;

        public static void RaiseCaught(Component watcher) => OnCaught?.Invoke(watcher);
        public static void RaiseCheckpoint(Component checkpoint) => OnCheckpoint?.Invoke(checkpoint);
        public static void RaiseGripEmpty() => OnGripEmpty?.Invoke();
        public static void RaiseFellOff() => OnFellOff?.Invoke();
        public static void RaiseGoalReached() => OnGoalReached?.Invoke();
        public static void RaiseRespawned() => OnRespawned?.Invoke();
        public static void RaiseDebugAction(string what) => OnDebugAction?.Invoke(what);
        public static void RaiseAssistUsed(string what) => OnAssistUsed?.Invoke(what);
        public static void RaiseNeedlePrick(Component tip) => OnNeedlePrick?.Invoke(tip);
        public static void RaiseHeatHop(Component bulb) => OnHeatHop?.Invoke(bulb);
        public static void RaiseStompGrip() => OnStompGrip?.Invoke();
        public static void RaiseStageChanged(Component clock) => OnStageChanged?.Invoke(clock);
        public static void RaiseSaveLoaded(Component checkpoint) => OnSaveLoaded?.Invoke(checkpoint);
        public static void RaiseDialogueStarted(Component ornament) => OnDialogueStarted?.Invoke(ornament);
        public static void RaiseDialogueFinished(Component ornament) => OnDialogueFinished?.Invoke(ornament);
        public static void RaiseCatWoke(Component cat) => OnCatWoke?.Invoke(cat);
        public static void RaiseCatSwat(Component momiq) => OnCatSwat?.Invoke(momiq);
        public static void RaiseCatChase(Component chase) => OnCatChase?.Invoke(chase);
        public static void RaiseCatChaseEnded(Component chase) => OnCatChaseEnded?.Invoke(chase);
        public static void RaiseLoudNoise(Vector3 where, Vector3 from) => OnLoudNoise?.Invoke(where, from);

        public static void RaiseGlassRang(Component glass) => OnGlassRang?.Invoke(glass);

        public static void RaiseCamouflaged(Component carpet) => OnCamouflaged?.Invoke(carpet);
        public static void RaiseBranchesEnd(Component hint) => OnBranchesEnd?.Invoke(hint);

        public static void RaiseEveryoneLooks(Vector3 at, float delay, float seconds) => OnEveryoneLooks?.Invoke(at, delay, seconds);

        public static void RaiseMemoryFound(Component ornament) => OnMemoryFound?.Invoke(ornament);

        public static void RaiseWishMade() => OnWishMade?.Invoke();
        public static void RaiseMidnight(Component finale) => OnMidnight?.Invoke(finale);
        public static void RaiseChime(int number) => OnChime?.Invoke(number);
        public static void RaiseChimesMissed() => OnChimesMissed?.Invoke();
        public static void RaiseStarTooEarly() => OnStarTooEarly?.Invoke();

        // Static events survive between Play sessions when "Reload Domain" is off in
        // Enter Play Mode settings; clearing them stops ghosts of the last session reacting.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForPlaySession()
        {
            OnCaught = null;
            OnCheckpoint = null;
            OnGripEmpty = null;
            OnFellOff = null;
            OnGoalReached = null;
            OnRespawned = null;
            OnDebugAction = null;
            OnAssistUsed = null;
            OnNeedlePrick = null;
            OnHeatHop = null;
            OnStompGrip = null;
            OnStageChanged = null;
            OnSaveLoaded = null;
            OnDialogueStarted = null;
            OnDialogueFinished = null;
            OnCatWoke = null;
            OnCatSwat = null;
            OnCatChase = null;
            OnCatChaseEnded = null;
            OnLoudNoise = null;
            OnGlassRang = null;
            OnCamouflaged = null;
            OnBranchesEnd = null;
            OnEveryoneLooks = null;
            OnMemoryFound = null;
            OnWishMade = null;
            OnMidnight = null;
            OnChime = null;
            OnChimesMissed = null;
            OnStarTooEarly = null;
        }
    }
}
