using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TwelveChimes.Core
{
    /// <summary>
    /// The picture: quality, sharpness, frame rate, blur, grain and brightness. Kept in picture.json, apart from the other
    /// settings, because it belongs to this computer and must never travel to another one. Full screen and the size of the
    /// window are not here: Unity remembers those by itself.
    /// </summary>
    public static class PictureSettings
    {
        [Serializable]
        public class Data
        {
            public string quality = "";      // the name of a quality level; empty = not chosen yet, so the computer decides
            public float sharpness = 1f;     // share of the window's pixels that are really drawn
            public bool vSync = true;
            public int frameLimit = 60;      // counts only without VSync; 0 = none
            public bool blur = true;
            public bool grain = true;
            public float brightness = 0f;    // in stops: +1 is twice the light
        }

        /// <summary>The quality levels a player can choose, from the fastest to the finest.</summary>
        public static readonly string[] Levels = { "Low", "Medium", "High" };

        /// <summary>Pictures per second a player can choose. 0 = no limit.</summary>
        public static readonly int[] FrameLimits = { 30, 60, 120, 0 };

        private const string FileName = "picture.json";
        private const int MostSizes = 10, LeastHeight = 720;
        // Graphics memory in MB. A GTX 1060 with 6 GB gets High, built-in graphics Medium or Low.
        private const int MemoryForHigh = 5700, MemoryForMedium = 1900;

        public static Data Current { get; private set; } = new Data();

        /// <summary>After every change.</summary>
        public static event Action OnChanged;

        public static string FilePath => Path.Combine(TestTools.DataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            OnChanged = null;
            Current = SafeFile.Read<Data>(FilePath) ?? new Data();
            if (Array.IndexOf(Levels, Current.quality) < 0) Choose(TestTools.BenchmarkQuality ?? Suggested(SystemInfo.graphicsMemorySize));
            Use();
        }

        /// <summary>What suits a graphics card with this much memory (MB).</summary>
        public static string Suggested(int memory) => memory >= MemoryForHigh ? "High" : memory >= MemoryForMedium ? "Medium" : "Low";

        /// <summary>A quality level brings the other choices that make sense with it; each can still be changed.</summary>
        public static void Choose(string level)
        {
            Current.quality = level;
            Current.sharpness = level == "Low" ? 0.8f : 1f;
            Current.blur = level != "Low";
        }

        /// <summary>Call after changing something in Current: uses it, tells everyone, and saves.</summary>
        public static void Apply()
        {
            Use();
            OnChanged?.Invoke();
            SafeFile.Write(FilePath, Current);
        }

        /// <summary>Full screen in the screen's own size, or a window that leaves room around it. Unity remembers it.</summary>
        public static void FullScreen(bool on)
        {
            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (on) { Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow); return; }
            int up = Mathf.Min(height * 3 / 4, 1080);
            Screen.SetResolution(Mathf.Min(up * 16 / 9, width * 9 / 10), up, FullScreenMode.Windowed);
        }

        /// <summary>The sizes this screen can show, the biggest first.</summary>
        public static List<Vector2Int> Sizes()
        {
            var sizes = new List<Vector2Int>();
            foreach (Resolution r in Screen.resolutions)
            {
                var size = new Vector2Int(r.width, r.height);
                if (r.height >= LeastHeight && !sizes.Contains(size)) sizes.Add(size);
            }
            sizes.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));
            if (sizes.Count > MostSizes) sizes.RemoveRange(MostSizes, sizes.Count - MostSizes);
            return sizes;
        }

        private static void Use()
        {
            // In the Editor this would change the project's own files.
            if (Application.isEditor) return;
            int level = Array.IndexOf(QualitySettings.names, Current.quality);
            if (level < 0) Debug.LogWarning($"PictureSettings: there is no quality level '{Current.quality}'.");
            else if (level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, true);
            // After the level, because each level brings its own.
            QualitySettings.vSyncCount = Current.vSync ? 1 : 0;
            Application.targetFrameRate = Current.vSync || Current.frameLimit <= 0 ? -1 : Current.frameLimit;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline) pipeline.renderScale = Mathf.Clamp(Current.sharpness, 0.4f, 1f);
        }
    }
}
