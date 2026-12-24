using System;
using System.IO;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// What the player chose in the menus: language, sound, look, subtitles, assists and keys. Kept in settings.json next to
    /// the save, so a new evening never changes it. Full screen is not here: Unity remembers that by itself.
    /// </summary>
    public static class GameSettings
    {
        [Serializable]
        public class Data
        {
            public string language = ""; // "en", "uz" or "ru"; empty = not chosen yet
            public float volume = 1f;
            public float lookSpeed = 1f;
            public bool lookUpDownReversed;
            public float subtitleSize = 1f;
            // Assists: 1 = the game as it was tuned.
            public float suspicion = 1f;
            public float gripLoss = 1f;
            public bool freezeByPress;
            public string keys = ""; // the Input System's own text for changed keys; empty = none
        }

        private const string FileName = "settings.json";

        public static Data Current { get; private set; } = new Data();

        /// <summary>After every change.</summary>
        public static event Action OnChanged;

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            OnChanged = null;
            Current = new Data();
            if (File.Exists(FilePath))
            {
                try { JsonUtility.FromJsonOverwrite(File.ReadAllText(FilePath), Current); }
                catch (Exception e)
                {
                    Debug.LogWarning($"GameSettings: {FileName} can't be read, so the normal settings are used. {e.Message}");
                    Current = new Data();
                }
            }
            AudioListener.volume = Current.volume;
            Words.Begin(Current.language);
        }

        /// <summary>Call after changing something in Current: applies it, tells everyone, and saves.</summary>
        public static void Apply()
        {
            AudioListener.volume = Current.volume;
            Words.Use(Current.language);
            OnChanged?.Invoke();
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(Current, true)); }
            catch (Exception e) { Debug.LogWarning($"GameSettings: could not save {FileName}. {e.Message}"); }
        }
    }
}
