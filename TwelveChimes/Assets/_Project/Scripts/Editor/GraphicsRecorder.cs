using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// Makes the lists for GraphicsReady. 1) Build the recorder: a development version, because only that can record; never give
    /// it to anybody. 2) Run it at several hours with "-benchmark 5 High -seconds 18 -trace folder". 3) Collect the recordings.
    /// Needed again after changes to shaders, materials or the picture settings; an old list does no harm, it only helps less.
    /// </summary>
    public static class GraphicsRecorder
    {
        public const string ListFolder = "Assets/_Project/Settings/Graphics";
        private const string ScenePath = "Assets/_Project/Scenes/Stage1_UnderTree.unity";
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "GraphicsRecorder"));

        [MenuItem("Tools/Twelve Chimes/Graphics/1. Build the Recorder for this Mac")]
        private static void BuildFromMenu() => EditorUtility.DisplayDialog("Graphics recorder", Build(BuildTarget.StandaloneOSX), "OK");

        [MenuItem("Tools/Twelve Chimes/Graphics/2. Collect Recordings...")]
        private static void CollectFromMenu()
        {
            string folder = EditorUtility.OpenFolderPanel("Folder with the recordings", Root, "");
            if (!string.IsNullOrEmpty(folder)) EditorUtility.DisplayDialog("Graphics recorder", Collect(folder), "OK");
        }

        public static string Build(BuildTarget target)
        {
            bool mac = target == BuildTarget.StandaloneOSX;
            string path = Path.Combine(Root, mac ? "Mac/Recorder.app" : "Windows/Recorder.exe");
            using var kept = new KeptSettings();
            BuildSummary summary = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath }, target = target, targetGroup = BuildTargetGroup.Standalone, locationPathName = path,
                options = BuildOptions.Development, extraScriptingDefines = new[] { "TC_TEST_TOOLS" },
            }).summary;
            return $"Recorder: {summary.result}, {summary.totalErrors} error(s), {summary.totalSize / 1048576f:0} MB: {path}";
        }

        /// <summary>Puts all recordings of one computer type and quality together into one list.</summary>
        public static string Collect(string folder)
        {
            Directory.CreateDirectory(ListFolder);
            var lists = new Dictionary<string, GraphicsStateCollection>();
            string[] files = Directory.GetFiles(folder, "*.graphicsstate", SearchOption.AllDirectories);
            foreach (string file in files)
            {
                var recording = new GraphicsStateCollection(file);
                string name = $"{recording.runtimePlatform}_{recording.graphicsDeviceType}_{recording.qualityLevelName}";
                if (!lists.TryGetValue(name, out GraphicsStateCollection list))
                    lists[name] = list = new GraphicsStateCollection
                    {
                        runtimePlatform = recording.runtimePlatform, graphicsDeviceType = recording.graphicsDeviceType,
                        qualityLevelName = recording.qualityLevelName,
                    };
                var variants = new List<GraphicsStateCollection.ShaderVariant>();
                recording.GetVariants(variants);
                foreach (GraphicsStateCollection.ShaderVariant variant in variants)
                {
                    if (variant.shader == null) continue;
                    var states = new List<GraphicsStateCollection.GraphicsState>();
                    recording.GetGraphicsStatesForVariant(variant, states);
                    list.AddVariant(variant.shader, variant.passId, variant.keywords);
                    foreach (GraphicsStateCollection.GraphicsState state in states) list.AddGraphicsStateForVariant(variant, state);
                }
            }
            foreach (KeyValuePair<string, GraphicsStateCollection> list in lists)
            {
                string path = $"{ListFolder}/{list.Key}.graphicsstate";
                list.Value.SaveToFile(path);
                AssetDatabase.ImportAsset(path);
            }
            return $"{files.Length} recordings: " + string.Join("; ", lists.Select(l => $"{l.Key}: {l.Value.variantCount} variants, {l.Value.totalGraphicsStateCount} states"));
        }
    }
}
