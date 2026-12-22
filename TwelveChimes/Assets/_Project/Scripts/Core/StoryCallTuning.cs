using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Timing and volume of the 10 PM phone call. The lines are in Settings/Dialogue.
    /// Create: right-click in Settings > Create > Twelve Chimes > Story Call Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "StoryCallTuning", menuName = "Twelve Chimes/Story Call Tuning")]
    public class StoryCallTuning : ScriptableObject
    {
        [Tooltip("The call starts when Momiq reaches a checkpoint with this Order.")]
        public int fromCheckpointOrder = 7;
        [Tooltip("Seconds from the checkpoint (or from a respawn, if he was caught during the call) to the first ring.")]
        [Min(0f)] public float startDelay = 2f;
        [Tooltip("Seconds from one ring to the next, until Mom answers.")]
        [Min(0.5f)] public float ringGap = 2f;
        [Tooltip("Volume of the ringing phone.")]
        [Range(0f, 1f)] public float ringVolume = 0.5f;
        [Tooltip("Mom normally needs up to about 6 s to reach the phone. If something keeps her longer than this (s), the call starts anyway.")]
        [Min(1f)] public float answerTimeout = 20f;
        [Tooltip("Pause (s) after picking up, before the first line.")]
        [Min(0f)] public float pickUpPause = 0.8f;
        [Tooltip("Quiet (s) after the call, before Yaltiroq calls up.")]
        [Min(0f)] public float pauseBeforeLegend = 3f;
        [Tooltip("Volume of the short sound at the start of each line.")]
        [Range(0f, 1f)] public float voiceVolume = 0.5f;
    }
}
