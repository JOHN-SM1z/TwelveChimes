using System;
using UnityEngine;

namespace TwelveChimes.UI
{
    /// <summary>
    /// The choices the settings pages offer.
    /// Create: right-click in Settings > Create > Twelve Chimes > Menu Tuning.
    /// </summary>
    [CreateAssetMenu(fileName = "MenuTuning", menuName = "Twelve Chimes/Menu Tuning")]
    public class MenuTuning : ScriptableObject
    {
        [Serializable]
        public struct Level
        {
            [Tooltip("The word in the menu.")]
            public string name;
            [Tooltip("What the game's own number is multiplied by.")]
            [Min(0f)] public float value;
        }

        [Header("Assists")]
        [Tooltip("How fast people get suspicious. The first one should be 1: the game as it was tuned.")]
        public Level[] suspicion = { L("Normal", 1f), L("Slower", 0.6f), L("Very slow", 0.3f) };
        [Tooltip("How fast grip runs out (hanging, heat, needles, stomps).")]
        public Level[] gripLoss = { L("Normal", 1f), L("Less", 0.66f), L("Much less", 0.33f) };

        [Header("Settings")]
        [Tooltip("Size of the spoken lines.")]
        public Level[] subtitleSize = { L("Normal", 1f), L("Big", 1.3f), L("Very big", 1.6f) };
        [Tooltip("Look speed: from, to and step (1 = 100%).")]
        [Min(0.1f)] public float lookSpeedMin = 0.4f;
        [Min(0.1f)] public float lookSpeedMax = 2f;
        [Min(0.05f)] public float lookSpeedStep = 0.2f;
        [Tooltip("Volume goes from 0 to 100% in this many steps.")]
        [Min(1)] public int volumeSteps = 10;

        [Header("Photo album")]
        [Tooltip("Size of the year under a small photograph.")]
        [Min(8)] public int albumYearSize = 30;

        private static Level L(string name, float value) => new Level { name = name, value = value };
    }
}
