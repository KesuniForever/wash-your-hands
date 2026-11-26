#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace WashYourHands.Prototype
{
    /// <summary>
    /// Debug-menu hooks into Night 1 (DebugTools/DebugMenu.cs,
    /// design/quick-specs/debug-mode-2026-11-25.md). Compiled only in the Editor and development
    /// builds, like the F5–F8 shortcuts.
    /// </summary>
    public sealed partial class Night1Director
    {
        /// <summary>Night 1's current beat ("-" before it starts), for the debug menu.</summary>
        internal string DebugBeat => _beat;

        /// <summary>
        /// Stops Night 1 and every later part the way F6/F7/F8 do, then runs
        /// <paramref name="begin"/> (a part's Begin, or a debug start of a scene inside it).
        /// The stopped parts' beats are cleared first, so the menu's beat line only shows the
        /// part that is running (the beats are display-only; no game logic reads them).
        /// </summary>
        internal void DebugJump(System.Action begin)
        {
            _beat = "-";
            if (_day2 != null) _day2.DebugClearBeat();
            if (_night2 != null) _night2.DebugClearBeat();
            JumpTo(begin);
        }
    }
}
#endif
