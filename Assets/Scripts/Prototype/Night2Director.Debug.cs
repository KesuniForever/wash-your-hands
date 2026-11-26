#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace WashYourHands.Prototype
{
    /// <summary>
    /// Debug-menu hooks into Night 2 (DebugTools/DebugMenu.cs,
    /// design/quick-specs/debug-mode-2026-11-25.md). Compiled only in the Editor and development
    /// builds.
    /// </summary>
    public sealed partial class Night2Director
    {
        /// <summary>
        /// Forgets Night 2's beat after a jump stopped it, so the debug menu's beat line does not
        /// show a beat from a night that is no longer running.
        /// </summary>
        internal void DebugClearBeat() => _beat = "-";
    }
}
#endif
