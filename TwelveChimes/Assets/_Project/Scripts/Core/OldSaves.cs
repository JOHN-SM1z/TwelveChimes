using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The folder of the save has the company's and the game's name in it. The test versions used Unity's own "DefaultCompany",
    /// the version on itch.io the game's name twice, because the studio had no name yet. Whoever played one of them keeps the
    /// evening, the memories and the settings: they are copied once, before anything reads them. The old files stay where they are.
    /// </summary>
    public static class OldSaves
    {
        public const string OldCompany = "DefaultCompany", OldProduct = "TwelveChimes";
        /// <summary>Used by ItchBuild. Never change them once a version is on itch.io, or its players lose their evening.</summary>
        public const string ItchCompany = "Twelve Chimes", ItchProduct = "Twelve Chimes";

        private static readonly (string company, string product)[] Earlier = { (ItchCompany, ItchProduct), (OldCompany, OldProduct) }; // the newest first
        private const string CompleteFile = ".legacy-import-complete";
        private static readonly string[] Files = { "save.json", "settings.json" };

        /// <summary>An old file is there but could not be copied. The title tries again until a new evening is saved.</summary>
        public static bool Unfinished { get; private set; }

        /// <summary>Called by GameSettings before it reads its file.</summary>
        public static void Bring()
        {
            string now = TestTools.DataPath;
            if (now != Application.persistentDataPath) return;
            // Windows and the Mac both keep it as <somewhere>/<company>/<product>; a Mac without Unity as unity.<company>.<product>.
            string home = Application.platform == RuntimePlatform.WindowsPlayer || Directory.GetParent(now)?.Name == Application.companyName
                ? Directory.GetParent(now)?.Parent?.FullName : Directory.GetParent(now)?.FullName;
            if (home == null) return;
            Bring(now, Earlier.SelectMany(e => new[] { Path.Combine(home, e.company, e.product), Path.Combine(home, $"unity.{e.company}.{e.product}") }).ToArray());
        }

        /// <summary>Copies each missing file from the first old folder that contains it. An interrupted import can resume.</summary>
        public static int Bring(string now, params string[] olds)
        {
            int copied = 0;
            bool failed = false;
            int attempts = Unfinished ? 1 : SafeFile.Attempts; // tried again while the title is open: that must not make it stutter
            Unfinished = false;
            try
            {
                now = Path.GetFullPath(now);
                string complete = Path.Combine(now, CompleteFile);
                if (File.Exists(complete)) return 0;

                foreach (string file in Files)
                {
                    string to = Path.Combine(now, file);
                    if (File.Exists(to)) continue;
                    foreach (string old in olds)
                    {
                        if (string.Equals(Path.GetFullPath(old), now, StringComparison.OrdinalIgnoreCase)) continue;
                        string from = Path.Combine(old, file);
                        if (!File.Exists(from)) continue;
                        Directory.CreateDirectory(now);
                        string pending = $"{to}.{Guid.NewGuid():N}.importing";
                        try
                        {
                            SafeFile.Patiently(() => { File.Copy(from, pending, true); return true; }, attempts);
                            SafeFile.Patiently(() => { File.Move(pending, to); return true; }, attempts);
                            copied++;
                        }
                        catch (Exception e)
                        {
                            failed = true; // the other file may still work
                            Debug.LogWarning($"OldSaves: {file} could not be copied. {e.Message}");
                        }
                        finally { SaveSystem.DeleteFile(pending); }
                        break;
                    }
                }
                // A player can delete their save later without importing the preview save again.
                if (!failed && Directory.Exists(now)) File.WriteAllText(complete, string.Empty);
            }
            catch (Exception e) { Debug.LogWarning($"OldSaves: the old files could not be copied. {e.Message}"); }
            Unfinished = failed;
            return copied;
        }
    }
}
