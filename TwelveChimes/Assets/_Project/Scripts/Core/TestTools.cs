using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TwelveChimes.Core
{
    /// <summary>
    /// Is this a version for testing? Then the F1 overlay, the cheat keys, the playtest log and the start option -testrun work.
    /// The version that is sold has none of them: TC_TEST_TOOLS is only passed on by the test builds (PlaytestBuilder).
    /// </summary>
    public static class TestTools
    {
#if UNITY_EDITOR || TC_TEST_TOOLS
        public static bool On => true;
#else
        public static bool On => false;
#endif

        public static bool Benchmark => BenchmarkCheckpoint.HasValue;
        public static int? BenchmarkCheckpoint { get; private set; }
        public static string BenchmarkQuality { get; private set; }
        public static float? BenchmarkSeconds { get; private set; } // -seconds, or the usual length
        public static string DataPath => benchmarkPath ?? Application.persistentDataPath;

        private static string benchmarkPath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ConfigureBenchmark()
        {
            if (!On || Application.isEditor) return;
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-benchmark");
            if (flag < 0) return;
            benchmarkPath = Path.Combine(Application.temporaryCachePath, "Benchmarks", Guid.NewGuid().ToString("N"));
            if (flag + 2 >= args.Length || !int.TryParse(args[flag + 1], out int checkpoint) || checkpoint < 0 ||
                Array.IndexOf(PictureSettings.Levels, args[flag + 2]) < 0)
            {
                Debug.LogError("Usage: -benchmark <checkpoint order> <Low|Medium|High>");
                Application.Quit(2);
                return;
            }

            BenchmarkCheckpoint = checkpoint;
            BenchmarkQuality = args[flag + 2];
            int length = Array.IndexOf(args, "-seconds");
            if (length >= 0 && length + 1 < args.Length && int.TryParse(args[length + 1], out int seconds) && seconds > 0) BenchmarkSeconds = seconds;
            Application.runInBackground = true;
            Debug.Log($"Benchmark checkpoint {checkpoint}, {BenchmarkQuality}. Results: {benchmarkPath}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BlockBenchmarkInput()
        {
            if (!Benchmark) return;
            foreach (InputDevice device in InputSystem.devices) InputSystem.DisableDevice(device);
            InputSystem.onDeviceChange += (device, change) =>
            {
                if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                    InputSystem.DisableDevice(device);
            };
        }
    }
}
