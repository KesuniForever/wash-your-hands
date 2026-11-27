#if UNITY_EDITOR || DEVELOPMENT_BUILD
using WashYourHands.Localization;

namespace WashYourHands.UI
{
    /// <summary>
    /// Debug-menu hooks into the prototype UI (DebugTools/DebugMenu.cs). Compiled only in the
    /// Editor and development builds.
    /// </summary>
    public sealed partial class PrototypeUI
    {
        /// <summary>
        /// True hides the HUD, subtitles, panels and letterbox for a clean screenshot. The black
        /// fades and the Esc log/menu still draw, so the game never looks stuck.
        /// </summary>
        internal bool DebugHideHud { get; set; }

        /// <summary>True while a cutscene shows the black bars.</summary>
        internal bool DebugCinematic => _cinematic;

        /// <summary>True while the pause screen is open (it froze the game itself).</summary>
        internal bool DebugOverlayOpen => WashYourHands.Shell.ShellPause.IsPaused;

        /// <summary>The localizer the UI reads, for the menu's language switch.</summary>
        internal Localizer DebugLocalizer => _localizer;
    }
}
#endif
