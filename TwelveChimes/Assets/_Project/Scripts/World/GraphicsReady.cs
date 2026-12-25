using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UI;

namespace TwelveChimes.World
{
    /// <summary>
    /// The first time the game runs on a computer, the graphics card has to prepare everything it draws. Without this it would do
    /// so in the middle of the game, and every new thing would stop the picture for a moment. Here it happens while the scene
    /// loads, from a list of what the game needs (GraphicsRecorder in the Editor folder makes it). Later starts are quick.
    /// The letters get ready here too.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public class GraphicsReady : MonoBehaviour
    {
        [Tooltip("One list per computer type and picture quality. Made by Tools > Twelve Chimes > Graphics.")]
        [SerializeField] private GraphicsStateCollection[] lists;

        private const int LetterSize = 32;

        private void Awake()
        {
            if (Application.isEditor) return; // the Editor prepares its own pictures
            Prepare(true);
            PrepareLetters();
            QualitySettings.activeQualityLevelChanged += HandleQuality;
        }

        private void OnDestroy() => QualitySettings.activeQualityLevelChanged -= HandleQuality;

        // A line break is not in our letters, so the first text with two lines makes the computer look through all its own fonts:
        // a third of a second on a Mac that starts the game for the first time.
        private static void PrepareLetters()
        {
            Stopwatch watch = Stopwatch.StartNew();
            Font[] fonts = FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => t.font).Where(f => f != null && f.dynamic).Distinct().ToArray();
            foreach (Font font in fonts)
                foreach (FontStyle style in new[] { FontStyle.Normal, FontStyle.Bold, FontStyle.Italic, FontStyle.BoldAndItalic }) font.RequestCharactersInTexture("A\n", LetterSize, style);
            UnityEngine.Debug.Log($"Letters ready: {fonts.Length} fonts, {watch.ElapsedMilliseconds} ms.");
        }

        // Somebody is looking at the settings now, so the picture must go on meanwhile.
        private void HandleQuality(int before, int now) => Prepare(false);

        private void Prepare(bool wait)
        {
            string quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
            GraphicsStateCollection list = lists?.FirstOrDefault(l => l != null && l.runtimePlatform == Application.platform &&
                l.graphicsDeviceType == SystemInfo.graphicsDeviceType && l.qualityLevelName == quality);
            if (list == null || list.isWarmedUp) return;
            Stopwatch watch = Stopwatch.StartNew();
            Unity.Jobs.JobHandle work = list.WarmUp();
            if (wait) work.Complete();
            UnityEngine.Debug.Log($"Graphics ready: {list.totalGraphicsStateCount} graphics states for {quality}, {(wait ? $"{watch.ElapsedMilliseconds} ms" : "in the background")}.");
        }
    }
}
