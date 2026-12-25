using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// The version for Steam, into TwelveChimes/Builds/Steam_&lt;version&gt;/. It has no F1 overlay, no cheat keys, no playtest log and no
    /// -testrun (TestTools). It refuses to build while something is missing that players would notice or that can't be changed
    /// after the release. Menu: Tools > Twelve Chimes > Build Steam > Check / Mac / Windows.
    /// </summary>
    public static class SteamBuild
    {
        internal const string ScenePath = "Assets/_Project/Scenes/Stage1_UnderTree.unity";
        private const string AppName = "Twelve Chimes";
        private const long LeastFreeMegabytes = 2000;

        [MenuItem("Tools/Twelve Chimes/Build Steam/Check")]
        private static void CheckFromMenu()
        {
            string report = Report();
            Debug.Log(report);
            EditorUtility.DisplayDialog("Ready for Steam?", report, "OK");
        }

        [MenuItem("Tools/Twelve Chimes/Build Steam/Mac")]
        private static void MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX);

        [MenuItem("Tools/Twelve Chimes/Build Steam/Windows")]
        private static void WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64);

        private static void ShowResult(BuildTarget target)
        {
            string message = Build(target, out bool ok, out string path);
            Debug.Log(message);
            EditorUtility.DisplayDialog("Steam build", message, "OK");
            if (ok) EditorUtility.RevealInFinder(path);
        }

        public static string Report()
        {
            List<string> missing = Missing();
            return FormatReport(missing);
        }

        private static string FormatReport(List<string> missing) =>
            missing.Count == 0 ? "Everything a Steam build needs is there." : "Not ready for a Steam build:\n- " + string.Join("\n- ", missing);

        /// <summary>What is in the way, in words for John. Empty = go ahead.</summary>
        public static List<string> Missing()
        {
            List<string> missing = MissingNames();
            missing.AddRange(MissingInProject());
            return missing;
        }

        /// <summary>The names that can't change after the release on Steam. ItchBuild sets its own for the length of its build.</summary>
        private static List<string> MissingNames()
        {
            var missing = new List<string>();
            if (PlayerSettings.companyName.Trim() == "" || PlayerSettings.companyName == "DefaultCompany")
                missing.Add("The studio's name is not set: Edit > Project Settings > Player > Company Name. The save folder is named after it, so it can't change after the release.");
            if (PlayerSettings.productName != AppName)
                missing.Add($"The window's title is still '{PlayerSettings.productName}'. Type '{AppName}' into Product Name, right below Company Name. Change both on the same day: the save folder is named after them.");
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
            if (id.IndexOf("template", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("DefaultCompany", StringComparison.OrdinalIgnoreCase) >= 0)
                missing.Add($"The Mac's name for the app is still Unity's example ({id}): Project Settings > Player > Other Settings > Bundle Identifier, for example com.studio.twelvechimes.");
            if (id == ItchBuild.MacIdentifier) // left behind if Unity crashed in the middle of an itch.io build
                missing.Add($"The names of the itch.io version ({id}) are still in Project Settings > Player: Company Name, Product Name, Version and Bundle Identifier. Set the ones for Steam.");
            return missing;
        }

        /// <summary>What every version for players needs, whichever shop it goes to.</summary>
        internal static List<string> MissingInProject()
        {
            var missing = new List<string>();
            if (!File.Exists(ScenePath)) missing.Add("The level is missing. Run Tools > Twelve Chimes > Build Stage 1 Grey Box.");
            if (!MomiqModelSetup.FilesPresent || !MomiqModelSetup.FilesLinked) missing.Add("Momiq's model is not on this computer, so he would be a grey capsule (see Art/Characters/README.md).");
            if (PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any).All(i => i == null)) missing.Add("There is no app icon. Run Tools > Twelve Chimes > Draw the App Icon.");
            string words = LanguageChecker.Run();
            if (!words.StartsWith("All translations")) missing.Add($"Translations: {words.Split('\n')[0]} (Tools > Twelve Chimes > Check Translations)");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isDirty) missing.Add($"The open scene '{scene.name}' has unsaved changes. Review them before building.");
            }
            // Imported objects (such as font atlases) can be dirty in memory without any source edits.
            // Check writable Unity assets and importer settings directly, without serializing them.
            var unsavedPaths = Resources.FindObjectsOfTypeAll<UnityEngine.Object>()
                .Where(asset => EditorUtility.IsPersistent(asset) && EditorUtility.IsDirty(asset)
                    && (asset is AssetImporter || AssetDatabase.IsNativeAsset(asset)))
                .Select(AssetDatabase.GetAssetPath)
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal)
                    || path.StartsWith("ProjectSettings/", StringComparison.Ordinal))
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();
            if (unsavedPaths.Length > 0)
                missing.Add("Review and save these unsaved assets before building: " + string.Join(", ", unsavedPaths));
            string changes = Git("status --porcelain");
            if (changes == null) missing.Add("Git could not be asked whether everything is saved.");
            else if (changes.Trim() != "") missing.Add("Some changes are not committed. A version for players must be one that can be found again on GitHub.");
            long free = FreeMegabytes();
            if (free >= 0 && free < LeastFreeMegabytes) missing.Add($"The disk is nearly full: {free} MB free, a build needs {LeastFreeMegabytes} MB.");
            return missing;
        }

        public static string Build(BuildTarget target, out bool ok, out string outputPath)
        {
            ok = false;
            outputPath = null;
            List<string> missing = Missing();
            if (missing.Count > 0) return FormatReport(missing);
            return Make(target, "Steam", out ok, out outputPath);
        }

        /// <summary>The build itself, without test tools, into Builds/&lt;shop&gt;_&lt;version&gt;/. The caller has checked what is missing.</summary>
        internal static string Make(BuildTarget target, string shop, out bool ok, out string outputPath)
        {
            ok = false;
            outputPath = null;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target)) return "Unity's module for this system is not installed (Unity Hub > Installs > Add modules).";

            bool mac = target == BuildTarget.StandaloneOSX;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", $"{shop}_{PlayerSettings.bundleVersion}", mac ? "Mac" : "Windows"));
            // An older build of the same version could leave files in the new one, and they would be uploaded with it.
            if (Directory.Exists(root)) return $"There is a build of version {PlayerSettings.bundleVersion} already: {root}\nRaise the version ({(shop == "Steam" ? "Project Settings > Player > Version" : "Version in ItchBuild.cs")}), or move that folder away.";
            outputPath = Path.Combine(root, mac ? AppName + ".app" : AppName + ".exe");
            if (mac) UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;
            BuildSummary summary;
            using (new KeptSettings())
                summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath }, target = target, targetGroup = BuildTargetGroup.Standalone, locationPathName = outputPath, options = BuildOptions.None
                }).summary;
            ok = summary.result == BuildResult.Succeeded;
            if (!ok)
            {
                // Half a build must not look like a finished one. The folder was not there before (see above), so all of it is ours.
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception e) { Debug.LogWarning($"Half a build is left in {root}: {e.Message}"); }
                return $"The build {summary.result} with {summary.totalErrors} error(s). See the Console.";
            }
            // Unity's notes for the developer, which it has just made itself.
            foreach (string folder in Directory.GetDirectories(root).Where(d => d.EndsWith("_DoNotShip") || d.EndsWith("_ButDontShipItWithYourGame"))) Directory.Delete(folder, true);
            return $"{shop} build {PlayerSettings.bundleVersion} is ready: {outputPath} ({summary.totalSize / (1024f * 1024f):0} MB). Commit {Git("rev-parse --short HEAD")?.Trim()}.";
        }

        private static long FreeMegabytes()
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Application.dataPath))).AvailableFreeSpace / (1024 * 1024); }
            catch (Exception) { return -1; } // unknown is not "full"
        }

        private static string Git(string arguments)
        {
            try
            {
                using var git = Process.Start(new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..")), RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
                });
                string text = git.StandardOutput.ReadToEnd();
                git.WaitForExit(10000);
                return git.ExitCode == 0 ? text : null;
            }
            catch (Exception) { return null; }
        }
    }
}
