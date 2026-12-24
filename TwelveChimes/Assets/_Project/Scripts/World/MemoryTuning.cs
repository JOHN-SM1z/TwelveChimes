using UnityEngine;

namespace TwelveChimes.World
{
    /// <summary>
    /// How memory ornaments look and feel; the same for all of them. The stories are in Settings/Dialogue.
    /// Create: right-click in Settings > Create > Twelve Chimes > Memory Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "MemoryTuning", menuName = "Twelve Chimes/Memory Tuning")]
    public class MemoryTuning : ScriptableObject
    {
        [Header("The ornament")]
        [Tooltip("Momiq touches it when his middle is this close to its centre (u).")]
        [Min(0.1f)] public float touchReach = 1.2f;
        [Tooltip("How much it swells while it waits to be found (0.08 = 8%).")]
        [Range(0f, 0.5f)] public float pulseAmount = 0.08f;
        [Tooltip("Swells per second.")]
        [Min(0f)] public float pulseRate = 0.6f;
        [Tooltip("Its glow while it waits. Once found it stops glowing.")]
        [ColorUsage(false, true)] public Color glow = new Color(1.1f, 0.75f, 0.25f);

        [Header("The card (the game is paused; these are real seconds)")]
        [Tooltip("Fade in and out (s).")]
        [Min(0.01f)] public float fadeTime = 0.5f;
        [Tooltip("The year stands alone this long before the first line (s).")]
        [Min(0f)] public float leadIn = 1.5f;
        [Tooltip("Jump skips the memory, but not in the first moments, so a jump onto the ornament doesn't skip it by accident (s).")]
        [Min(0f)] public float skipAfter = 1f;
        [Tooltip("Volume of the little chime when the card opens.")]
        [Range(0f, 1f)] public float chimeVolume = 0.5f;
        [Tooltip("Volume of the short sound at the start of each line.")]
        [Range(0f, 1f)] public float voiceVolume = 0.5f;
        [Tooltip("Volume of the quiet sound under the photograph (a clock, the wind).")]
        [Range(0f, 1f)] public float ambienceVolume = 0.6f;
        [Tooltip("Volume of the single sound in the story (the neighbours knock).")]
        [Range(0f, 1f)] public float momentVolume = 0.6f;
        [Tooltip("The single sound comes this long after its line (s), so it doesn't cover the voice.")]
        [Min(0f)] public float momentAfter = 1f;

        [Header("Back in the game")]
        [Tooltip("Nobody's suspicion rises for this long after the card closes (s): time to remember where you were.")]
        [Min(0f)] public float graceAfter = 1f;
    }
}
