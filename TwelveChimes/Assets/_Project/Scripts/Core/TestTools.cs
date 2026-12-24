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
    }
}
