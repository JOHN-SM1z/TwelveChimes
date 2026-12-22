using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace TwelveChimes.DebugTools
{
    /// <summary>
    /// Counts how long every frame took, per stage of the evening, so a tester's summary file shows
    /// whether the game held 60 FPS on their PC and at which hour it got slow. VSync is on, so the
    /// average stops at the screen's own rate; the slowest 1% is the number to look at.
    /// </summary>
    public class FrameRateLog
    {
        private const float BinSeconds = 0.0005f; // half a millisecond is fine enough to tell 60 from 55 FPS
        private const int Bins = 400;             // up to 0.2 s; anything longer lands in the last bin
        private const float SlowShare = 0.01f;
        private const float SkipSeconds = 1f;     // loading and switching people on is not "playing"
        private const int MinFrames = 60;

        private class Stage
        {
            public string title;
            public readonly int[] bins = new int[Bins];
            public int frames;
            public double seconds;
        }

        private readonly List<Stage> stages = new List<Stage>();
        private Stage current;
        private float skip;

        public void StartStage(string title)
        {
            current = new Stage { title = title };
            stages.Add(current);
            skip = SkipSeconds;
        }

        /// <summary>Call once per frame with Time.unscaledDeltaTime.</summary>
        public void AddFrame(float seconds)
        {
            if (current == null) return;
            if (skip > 0f) { skip -= seconds; return; }
            current.bins[Mathf.Clamp((int)(seconds / BinSeconds), 0, Bins - 1)]++;
            current.frames++;
            current.seconds += seconds;
        }

        public void AppendTo(StringBuilder sb)
        {
            foreach (Stage s in stages)
            {
                if (s.frames < MinFrames) continue;
                sb.AppendLine($"  {s.title}: average {s.frames / s.seconds:0} FPS, slowest 1% {1f / SlowestSeconds(s):0} FPS ({s.seconds:0} s)");
            }
        }

        // The frame time that only 1% of the frames were slower than.
        private static float SlowestSeconds(Stage s)
        {
            int left = Mathf.Max(1, Mathf.CeilToInt(s.frames * SlowShare));
            for (int i = Bins - 1; i >= 0; i--)
            {
                left -= s.bins[i];
                if (left <= 0) return (i + 0.5f) * BinSeconds;
            }
            return BinSeconds;
        }
    }
}
