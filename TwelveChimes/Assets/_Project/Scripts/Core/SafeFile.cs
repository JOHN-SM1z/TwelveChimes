using System;
using System.IO;
using System.Threading;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>Small JSON files next to the save, written so that a crash or a full disk never leaves half a file.</summary>
    public static class SafeFile
    {
        private const int Attempts = 8, AttemptWait = 100; // ms: under a second in all, and only when a file is held

        /// <summary>The text of a file. A virus scanner or a cloud drive can hold a file for a moment: then it tries again.</summary>
        public static string ReadText(string path) => Patiently(() => File.ReadAllText(path));

        /// <summary>Does something with files, and again a little later when another program is holding one.</summary>
        public static T Patiently<T>(Func<T> work)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return work(); }
                catch (Exception e) when (attempt < Attempts && IsHeld(e)) { Thread.Sleep(AttemptWait); }
            }
        }

        /// <summary>Nothing is wrong with the file itself, it only can't be reached now.</summary>
        public static bool IsHeld(Exception e) =>
            e is UnauthorizedAccessException || (e is IOException && !(e is FileNotFoundException) && !(e is DirectoryNotFoundException));

        /// <summary>Null when there is no such file, or when it can't be read.</summary>
        public static T Read<T>(string path) where T : class, new()
        {
            if (!File.Exists(path)) return null;
            try
            {
                var data = new T();
                JsonUtility.FromJsonOverwrite(ReadText(path), data);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"{Path.GetFileName(path)} can't be read, so the normal values are used. {e.Message}");
                return null;
            }
        }

        /// <summary>False when it could not be written: the game goes on, and the next change tries again.</summary>
        public static bool Write(string path, object data)
        {
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not save {Path.GetFileName(path)}. {e.Message}");
                return false;
            }
        }
    }
}
