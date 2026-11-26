#if UNITY_EDITOR || DEVELOPMENT_BUILD
namespace WashYourHands.Prototype
{
    /// <summary>
    /// Debug-menu hooks into the intro (DebugTools/DebugMenu.cs). Compiled only in the Editor and
    /// development builds.
    /// </summary>
    public sealed partial class IntroDirector
    {
        /// <summary>Skips the running intro, exactly as holding the left button for a second does.</summary>
        internal void DebugSkip()
        {
            if (_running) _skipped = true;
        }
    }
}
#endif
