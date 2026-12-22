namespace TwelveChimes.Watchers
{
    /// <summary>Someone's everyday routine (Mom, the guest, Laylo) that the 11 PM dance can end.</summary>
    public interface IRoutine
    {
        /// <summary>
        /// Asked every frame until it answers yes. No = "one moment": a look at the tree is finished first
        /// and the guest stands up first. After a yes the routine is switched off for good.
        /// <paramref name="atOnce"/> = a loaded save: never wait.
        /// </summary>
        bool TryStop(bool atOnce);
    }
}
