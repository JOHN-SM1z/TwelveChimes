using System;
using System.Collections.Generic;
using TwelveChimes.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// The version for itch.io, into TwelveChimes/Builds/Itch_&lt;version&gt;/. Like the Steam version it has no F1 overlay, no cheat keys,
    /// no playtest log and no -testrun. The studio's name isn't chosen yet, so this build brings its own names, only for its own
    /// length: the project stays as it is, and OldSaves brings the evening over when the Steam version comes.
    /// Afterwards Store/itch/pack.sh makes the archives. Menu: Tools > Twelve Chimes > Build itch.io > Check / Mac / Windows.
    /// </summary>
    public static class ItchBuild
    {
        /// <summary>Raise it for every version that players get. The last one before itch.io was 0.9.4.</summary>
        private const string Version = "0.9.5";
        internal const string MacIdentifier = "io.itch.twelvechimes"; // two apps with the same one confuse the Mac, and Unity's example is used by many

        [MenuItem("Tools/Twelve Chimes/Build itch.io/Check")]
        private static void CheckFromMenu()
        {
            string report = Report(SteamBuild.MissingInProject());
            Debug.Log(report);
            EditorUtility.DisplayDialog("Ready for itch.io?", report, "OK");
        }

        [MenuItem("Tools/Twelve Chimes/Build itch.io/Mac")]
        private static void MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX);

        [MenuItem("Tools/Twelve Chimes/Build itch.io/Windows")]
        private static void WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64);

        /// <summary>Command line: Unity -batchmode -quit -projectPath ... -executeMethod TwelveChimes.EditorTools.ItchBuild.BatchBuildMac</summary>
        public static void BatchBuildMac() => BatchBuild(BuildTarget.StandaloneOSX);

        /// <summary>Command line, as above, with BatchBuildWindows.</summary>
        public static void BatchBuildWindows() => BatchBuild(BuildTarget.StandaloneWindows64);

        private static void BatchBuild(BuildTarget target)
        {
            EditorSceneManager.OpenScene(SteamBuild.ScenePath); // the check of the translations reads the open scene
            string message = Build(target, out bool ok, out _);
            Debug.Log("ITCH BUILD: " + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void ShowResult(BuildTarget target)
        {
            string message = Build(target, out bool ok, out string path);
            Debug.Log(message);
            EditorUtility.DisplayDialog("itch.io build", message, "OK");
            if (ok) EditorUtility.RevealInFinder(path);
        }

        private static string Report(List<string> missing) =>
            missing.Count == 0 ? $"Everything the itch.io build {Version} needs is there." : "Not ready for an itch.io build:\n- " + string.Join("\n- ", missing);

        public static string Build(BuildTarget target, out bool ok, out string outputPath)
        {
            ok = false;
            outputPath = null;
            List<string> missing = SteamBuild.MissingInProject();
            if (missing.Count > 0) return Report(missing);

            string company = PlayerSettings.companyName, product = PlayerSettings.productName, version = PlayerSettings.bundleVersion;
            string identifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone);
            using var kept = new KeptSettings();
            try
            {
                PlayerSettings.companyName = OldSaves.ItchCompany;
                PlayerSettings.productName = OldSaves.ItchProduct;
                PlayerSettings.bundleVersion = Version;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, MacIdentifier);
                return SteamBuild.Make(target, "Itch", out ok, out outputPath);
            }
            finally
            {
                PlayerSettings.companyName = company;
                PlayerSettings.productName = product;
                PlayerSettings.bundleVersion = version;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, identifier);
            }
        }
    }
}
