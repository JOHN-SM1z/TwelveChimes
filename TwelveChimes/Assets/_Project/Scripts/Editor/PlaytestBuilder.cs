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

        /// <summary>Command line: Unity -batchmode -quit -projectPath ... -executeMethod TwelveChimes.EditorTools.PlaytestBuilder.BatchBuildMac</summary>
        public static void BatchBuildMac() => BatchBuild(BuildTarget.StandaloneOSX);

        /// <summary>Command line, as above, with BatchBuildWindows.</summary>
        public static void BatchBuildWindows() => BatchBuild(BuildTarget.StandaloneWindows64);

        private static void BatchBuild(BuildTarget target)
        {
            string message = Build(target, out bool ok, out _);
            Debug.Log("PLAYTEST BUILD: " + message);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static void ShowResult(BuildTarget target)
        {
            string message = Build(target, out bool ok, out string path);
            Debug.Log(message);
            EditorUtility.DisplayDialog("Playtest build", message, "OK");
            if (ok) EditorUtility.RevealInFinder(path);
        }

        public static string Build(BuildTarget target, out bool ok, out string outputPath)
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
                $"Playtest_{DateTime.Now:yyyy-MM-dd}", platform));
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
            };
            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            ok = summary.result == BuildResult.Succeeded;
            return ok
                ? $"{platform} playtest build ready: {outputPath} ({summary.totalSize / (1024f * 1024f):0} MB, {summary.totalTime.TotalSeconds:0} s)."
                : $"{platform} build {summary.result} with {summary.totalErrors} error(s). See the Console.";
        }
    }
}
