using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// One-click playtest builds of Stage 1, into TwelveChimes/Builds/Playtest_&lt;date&gt;/.
    /// Menu: Tools > Twelve Chimes > Build Playtest > Mac / Windows.
    /// Phase previews use their own output folders and bundle versions.
    /// Release builds (no "Development Build" label); the F1 overlay and playtest log still work.
    /// </summary>
    public static class PlaytestBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_UnderTree.unity";
        private const string AppName = "Twelve Chimes";

        [MenuItem("Tools/Twelve Chimes/Build Playtest/Mac")]
        private static void BuildMacFromMenu() => ShowResult(BuildTarget.StandaloneOSX);

        [MenuItem("Tools/Twelve Chimes/Build Playtest/Windows")]
        private static void BuildWindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64);

        private const string Phase2Folder = "Phase2", Phase2Version = "0.2.0";

        [MenuItem("Tools/Twelve Chimes/Build Phase 2 Preview/Mac")]
        private static void BuildPhase2MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase2Folder, Phase2Version);

        /// <summary>For scripts: the Phase 2 preview for Mac.</summary>
        public static string BuildPhase2Mac(out bool ok, out string outputPath) =>
            Build(BuildTarget.StandaloneOSX, out ok, out outputPath, Phase2Folder, Phase2Version);

        private const string Phase3Folder = "Phase3", Phase3Version = "0.3.0";

        [MenuItem("Tools/Twelve Chimes/Build Phase 3 Preview/Mac")]
        private static void BuildPhase3MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase3Folder, Phase3Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 3 Preview/Windows")]
        private static void BuildPhase3WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase3Folder, Phase3Version);

        public static void BatchBuildPhase3Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase3Folder, Phase3Version);

        public static void BatchBuildPhase3Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase3Folder, Phase3Version);

        private const string Phase4Folder = "Phase4", Phase4Version = "0.4.0";

        [MenuItem("Tools/Twelve Chimes/Build Phase 4 Preview/Mac")]
        private static void BuildPhase4MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase4Folder, Phase4Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 4 Preview/Windows")]
        private static void BuildPhase4WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase4Folder, Phase4Version);

        public static void BatchBuildPhase4Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase4Folder, Phase4Version);

        public static void BatchBuildPhase4Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase4Folder, Phase4Version);

        private const string Phase5Folder = "Phase5", Phase5Version = "0.5.1";

        [MenuItem("Tools/Twelve Chimes/Build Phase 5 Preview/Mac")]
        private static void BuildPhase5MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase5Folder, Phase5Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 5 Preview/Windows")]
        private static void BuildPhase5WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase5Folder, Phase5Version);

        public static void BatchBuildPhase5Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase5Folder, Phase5Version);

        public static void BatchBuildPhase5Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase5Folder, Phase5Version);

        private const string Phase7Folder = "Phase7", Phase7Version = "0.7.1";

        [MenuItem("Tools/Twelve Chimes/Build Phase 7 Preview/Mac")]
        private static void BuildPhase7MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase7Folder, Phase7Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 7 Preview/Windows")]
        private static void BuildPhase7WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase7Folder, Phase7Version);

        public static void BatchBuildPhase7Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase7Folder, Phase7Version);

        public static void BatchBuildPhase7Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase7Folder, Phase7Version);

        private const string Phase8Folder = "Phase8", Phase8Version = "0.8.0";

        [MenuItem("Tools/Twelve Chimes/Build Phase 8 Preview/Mac")]
        private static void BuildPhase8MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase8Folder, Phase8Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 8 Preview/Windows")]
        private static void BuildPhase8WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase8Folder, Phase8Version);

        public static void BatchBuildPhase8Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase8Folder, Phase8Version);

        public static void BatchBuildPhase8Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase8Folder, Phase8Version);

        private const string Phase10Folder = "Phase10", Phase10Version = "0.9.0";

        [MenuItem("Tools/Twelve Chimes/Build Phase 10 Preview/Mac")]
        private static void BuildPhase10MacFromMenu() => ShowResult(BuildTarget.StandaloneOSX, Phase10Folder, Phase10Version);

        [MenuItem("Tools/Twelve Chimes/Build Phase 10 Preview/Windows")]
        private static void BuildPhase10WindowsFromMenu() => ShowResult(BuildTarget.StandaloneWindows64, Phase10Folder, Phase10Version);

        public static void BatchBuildPhase10Mac() => BatchBuild(BuildTarget.StandaloneOSX, Phase10Folder, Phase10Version);

        public static void BatchBuildPhase10Windows() => BatchBuild(BuildTarget.StandaloneWindows64, Phase10Folder, Phase10Version);

        /// <summary>Command line: Unity -batchmode -quit -projectPath ... -executeMethod TwelveChimes.EditorTools.PlaytestBuilder.BatchBuildMac</summary>
        public static void BatchBuildMac() => BatchBuild(BuildTarget.StandaloneOSX);

        /// <summary>Command line, as above, with BatchBuildWindows.</summary>
        public static void BatchBuildWindows() => BatchBuild(BuildTarget.StandaloneWindows64);

        private static void BatchBuild(BuildTarget target, string folder = "Playtest", string version = null)
        {
            string message = Build(target, out bool ok, out _, folder, version);
            Debug.Log("PLAYTEST BUILD: " + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void ShowResult(BuildTarget target, string folder = "Playtest", string version = null)
        {
            string message = Build(target, out bool ok, out string path, folder, version);
            Debug.Log(message);
            EditorUtility.DisplayDialog("Playtest build", message, "OK");
            if (ok) EditorUtility.RevealInFinder(path);
        }

        public static string Build(BuildTarget target, out bool ok, out string outputPath, string folder = "Playtest", string version = null)
        {
            ok = false;
            outputPath = null;
            bool mac = target == BuildTarget.StandaloneOSX;
            string platform = mac ? "Mac" : "Windows";

            if (!File.Exists(ScenePath))
                return "Stage1_UnderTree is missing. Run Tools > Twelve Chimes > Build Stage 1 Grey Box first.";
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                return mac
                    ? "Mac Build Support is not installed for this Unity version."
                    : "Windows Build Support (Mono) is not installed. Unity Hub > Installs > ⚙ next to 6000.3 > Add modules > Windows Build Support (Mono).";

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds",
                $"{folder}_{DateTime.Now:yyyy-MM-dd}", platform));
            outputPath = Path.Combine(root, mac ? AppName + ".app" : AppName + ".exe");

            // Universal (Apple silicon + Intel) so testers with older Intel Macs can play too.
            if (mac) UnityEditor.OSXStandalone.UserBuildSettings.architecture = OSArchitecture.x64ARM64;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                locationPathName = outputPath,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { "TC_TEST_TOOLS" }, // F1, cheat keys, the log and -testrun (TestTools.cs)
            };
            // The version shows in the playtest log. Set only for this build, then put back,
            // so the project's own version number doesn't change.
            string oldVersion = PlayerSettings.bundleVersion;
            if (version != null) PlayerSettings.bundleVersion = version;
            BuildSummary summary;
            using var kept = new KeptSettings();
            try { summary = BuildPipeline.BuildPlayer(options).summary; }
            finally { PlayerSettings.bundleVersion = oldVersion; }
            ok = summary.result == BuildResult.Succeeded;
            return ok
                ? $"{platform} {folder} build ready: {outputPath} ({summary.totalSize / (1024f * 1024f):0} MB, {summary.totalTime.TotalSeconds:0} s)."
                : $"{platform} build {summary.result} with {summary.totalErrors} error(s). See the Console.";
        }
    }
}
