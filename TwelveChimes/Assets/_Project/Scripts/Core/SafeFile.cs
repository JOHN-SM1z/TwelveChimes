using System;
using System.IO;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>Small JSON files next to the save, written so that a crash or a full disk never leaves half a file.</summary>
    public static class SafeFile
    {
        /// <summary>Null when there is no such file, or when it can't be read.</summary>
        public static T Read<T>(string path) where T : class, new()
        {
            if (!File.Exists(path)) return null;
            try
            {
                var data = new T();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(path), data);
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
