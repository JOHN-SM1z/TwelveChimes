using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// If something goes wrong in a finished game, it is written into errors.txt next to the save, so a player can send it.
    /// Nothing is ever sent by itself. One file, for the last session that had an error.
    /// </summary>
    public static class ErrorLog
    {
        private const string FileName = "errors.txt";
        private const int Most = 20, LongestText = 1500;

        private static readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Begin()
        {
            seen.Clear();
            Application.logMessageReceived -= Take;
            if (!Application.isEditor) Application.logMessageReceived += Take;
        }

        /// <summary>For tests in the Editor too.</summary>
        public static void Take(string text, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (seen.Count >= Most || !seen.Add(text)) return;
            try
            {
                string entry = "";
                if (seen.Count == 1)
                    entry = $"Twelve Chimes {Application.version}, {DateTime.Now:yyyy-MM-dd HH:mm}\n{SystemInfo.operatingSystem} | {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB) | {SystemInfo.processorType} | {SystemInfo.systemMemorySize} MB\n\n";
                string where = StageClock.Instance != null ? $"{StageClock.Instance.TimeText}, {(CheckpointManager.Instance != null && CheckpointManager.Instance.Current != null ? CheckpointManager.Instance.Current.name : "no checkpoint")}" : "starting";
                entry += $"[{Time.realtimeSinceStartup:0} s, {where}] {text}\n{stack}";
                if (entry.Length > LongestText) entry = entry.Substring(0, LongestText);
                if (seen.Count == 1) File.WriteAllText(FilePath, entry + "\n");
                else File.AppendAllText(FilePath, entry + "\n");
            }
            catch (Exception) { /* writing down an error must not cause the next one */ }
        }
    }
}
