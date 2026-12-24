using System;
using System.IO;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The folder of the save has the company's name in it. Until the first Steam version that name was Unity's own
    /// "DefaultCompany". Whoever played a test version keeps the evening, the memories and the settings: they are copied once,
    /// before anything reads them. The old files stay where they are.
    /// </summary>
    public static class OldSaves
    {
        public const string OldCompany = "DefaultCompany", OldProduct = "TwelveChimes";
        private static readonly string[] Files = { "save.json", "settings.json" };

        /// <summary>Called by GameSettings before it reads its file.</summary>
        public static void Bring()
        {
            string now = TestTools.DataPath;
            if (now != Application.persistentDataPath) return;
            // Windows and the Mac both keep it as <somewhere>/<company>/<product>; a Mac without Unity as unity.<company>.<product>.
            string home = Application.platform == RuntimePlatform.WindowsPlayer || Directory.GetParent(now)?.Name == Application.companyName
                ? Directory.GetParent(now)?.Parent?.FullName : Directory.GetParent(now)?.FullName;
            if (home == null) return;
            Bring(now, Path.Combine(home, OldCompany, OldProduct), Path.Combine(home, $"unity.{OldCompany}.{OldProduct}"));
        }

        /// <summary>From the first old folder that has anything. Never over a file that is already there.</summary>
        public static int Bring(string now, params string[] olds)
        {
            int copied = 0;
            try
            {
                foreach (string file in Files) if (File.Exists(Path.Combine(now, file))) return 0; // this folder is in use already
                foreach (string old in olds)
                {
                    if (string.Equals(Path.GetFullPath(old), Path.GetFullPath(now), StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (string file in Files)
                    {
                        string from = Path.Combine(old, file);
                        if (!File.Exists(from)) continue;
                        Directory.CreateDirectory(now);
                        File.Copy(from, Path.Combine(now, file));
                        copied++;
                    }
                    if (copied > 0) break;
                }
            }
            catch (Exception e) { Debug.LogWarning($"OldSaves: the old files could not be copied. {e.Message}"); }
            return copied;
        }
    }
}
