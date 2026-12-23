using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Numbers for the midnight finale (Finale): the lead-in, the twelve chimes and the star.
    /// Mosh's last chase has its own asset, Settings/FinaleCatTuning.
    /// </summary>
    [CreateAssetMenu(fileName = "FinaleTuning", menuName = "Twelve Chimes/Finale Tuning")]
    public class FinaleTuning : ScriptableObject
    {
        [Header("The start")]
        [Tooltip("Quiet seconds between Soat's last word (or Momiq climbing on) and 11:59 PM.")]
        [Min(0f)] public float startDelay = 1f;
        [Tooltip("Seconds from 11:59 PM to the first chime: the song stops and everyone goes to the TV. " +
                 "Mosh starts on the first chime, so keep Start Delay in FinaleCatTuning the same.")]
        [Min(1f)] public float leadIn = 6f;

        [Header("The chimes")]
        [Tooltip("Seconds from one chime to the next. All twelve take 11 of these.")]
        [Min(1f)] public float chimeEvery = 4.5f;
        [Tooltip("Mosh clings on this long at every chime (s), as he does when the dancers stomp.")]
        [Min(0f)] public float clingTime = 1f;
        [Range(0f, 1f)] public float chimeVolume = 0.9f;
        [Tooltip("The short voice sounds of the ornaments who count along.")]
        [Range(0f, 1f)] public float voiceVolume = 0.5f;

        [Header("The star")]
        [Tooltip("The star answers for this long from the twelfth chime (s). Longer = kinder.")]
        [Min(0.5f)] public float listenTime = 4.5f;
        [Tooltip("How bright the star is before the first chime, as a share of its brightness on the eleventh.")]
        [Range(0f, 1f)] public float glowAtStart = 0.15f;

        [Header("Missed")]
        [Tooltip("Seconds of silence after the last chime before Soat says that he miscounted.")]
        [Min(0f)] public float missedPause = 0.6f;
    }
}
