using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace TwelveChimes.EditorTools
{
    /// <summary>
    /// While it builds an app, Unity writes notes for its shaders into the picture settings (Assets/Settings, Settings/Quality)
    /// and tidies up materials.
    /// Without this, every build would leave changed files behind, and the next Steam build would refuse because of them.
    /// Use it as: using (new KeptSettings()) { build }.
    /// </summary>
    public sealed class KeptSettings : IDisposable
    {
        private static readonly string[] Folders = { "Assets/Settings", "Assets/_Project/Settings", "Assets/_Project/Art/Materials" };
        private const string ProjectFile = "ProjectSettings/ProjectSettings.asset";
        private readonly Dictionary<string, byte[]> before = new Dictionary<string, byte[]>();

        public KeptSettings()
        {
            AssetDatabase.SaveAssets(); // what somebody has just changed in the Inspector belongs into the build and stays
            foreach (string path in Folders.Where(Directory.Exists).SelectMany(f => Directory.GetFiles(f, "*", SearchOption.AllDirectories)).Where(f => f.EndsWith(".asset") || f.EndsWith(".mat")))
                before[path] = File.ReadAllBytes(path);
            before[ProjectFile] = File.ReadAllBytes(ProjectFile); // the Input System adds itself to its list for the length of the build
        }

        public void Dispose()
        {
            // Flush changes still in memory so Unity cannot write them over the restored files later.
            AssetDatabase.SaveAssets();
            bool changed = false;
            foreach (KeyValuePair<string, byte[]> file in before)
            {
                if (File.Exists(file.Key) && File.ReadAllBytes(file.Key).AsSpan().SequenceEqual(file.Value)) continue;
                File.WriteAllBytes(file.Key, file.Value);
                changed = true;
            }
            if (changed) AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
