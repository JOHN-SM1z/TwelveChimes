using UnityEngine;

namespace TwelveChimes.Watchers
{
    /// <summary>Numbers for Mosh the cat (first pass: sleeps, then wakes; no chase yet).</summary>
    [CreateAssetMenu(fileName = "CatTuning", menuName = "Twelve Chimes/Cat Tuning")]
    public class CatTuning : ScriptableObject
    {
        [Header("Sleeping")]
        [Tooltip("Breaths per second while asleep.")]
        [Min(0f)] public float breathsPerSecond = 0.3f;
        [Tooltip("How much his body swells with each breath (0.04 = 4%).")]
        [Range(0f, 0.2f)] public float breathAmount = 0.05f;

        [Header("Waking (the end of Stage 2)")]
        [Tooltip("Wakes when this stage starts (0 = Stage 1, 1 = Stage 2, 2 = Stage 3 at 9 PM).")]
        [Min(0)] public int wakeAtStage = 2;
        [Tooltip("Also wakes when Momiq touches the star (useful while the star sits below his wake-up stage).")]
        public bool wakeOnGoal = false;
        [Tooltip("Seconds to sit up.")]
        [Min(0.1f)] public float wakeDuration = 1.5f;
        [Tooltip("How fast his head follows Momiq once awake (higher = snappier).")]
        [Min(0f)] public float headTurnSharpness = 3f;
        [Tooltip("Volume of the waking 'mrrp'.")]
        [Range(0f, 1f)] public float wakeSoundVolume = 0.8f;
    }
}
