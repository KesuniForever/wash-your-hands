using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>
    /// The one place for the shell's look (design/ux/main-menu-settings.md §5.0, art bible §7):
    /// font, colours and metrics at the 1080p reference. Asset:
    /// <c>Assets/Settings/Gameplay/ShellTheme.asset</c>, reached through <see cref="ShellConfig"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ShellTheme", menuName = "Wash Your Hands/Shell Theme")]
    public sealed class ShellTheme : ScriptableObject
    {
        /// <summary>Shell font. Null = Unity's built-in font, with Bold standing in for SemiBold.</summary>
        [field: SerializeField, Tooltip("Null = Unity's built-in font; Bold stands in for SemiBold.")]
        public Font Font { get; private set; }

        /// <summary>
        /// SemiBold face of <see cref="Font"/> (headings, focused rows). Null = <see cref="Font"/>
        /// drawn with <see cref="FontStyle.Bold"/>, which Unity synthesises when the file has no bold.
        /// </summary>
        [field: SerializeField, Tooltip("SemiBold face. Null = Font drawn as Bold.")]
        public Font SemiBoldFont { get; private set; }

        /// <summary>
        /// The game's display face: the title "WASH YOUR HANDS", the intro title and the big word on every
        /// title card (Gamelo since 28 Nov 2026, replacing Cormorant Garamond; design/ux/ui-theme-refresh.md
        /// §5.1). Personal-use font, git-ignored. Null = <see cref="SemiBoldFont"/>.
        /// </summary>
        [field: SerializeField, Tooltip("Title and card display face (Gamelo). Null = SemiBold face.")]
        public Font DisplayFont { get; private set; }

        /// <summary>
        /// Identification 05C (capitals only; personal-use font, git-ignored). Unused since 28 Nov 2026: its caps
        /// were too small at the sizes the cards and the tagline allow, so Khelda moved the card lines, the intro's
        /// small lines and the main menu tagline to Atkinson SemiBold (design/ux/ui-theme-refresh.md §5.1). Kept
        /// so the face can come back without re-importing. Null = <see cref="Font"/>.
        /// </summary>
        [field: SerializeField, Tooltip("Identification 05C. Unused since 28 Nov 2026 (Atkinson SemiBold instead). Null = Font.")]
        public Font LabelFont { get; private set; }

        /// <summary>
        /// Menu face: main menu rows, Settings, Credits, pause, confirm buttons and the footer (Kind Sans,
        /// Thin only, so never drawn bold; design/ux/ui-theme-refresh.md §5.1). Personal-use font,
        /// git-ignored. Null = <see cref="Font"/>.
        /// </summary>
        [field: SerializeField, Tooltip("Menu face (Kind Sans Thin; never bold). Null = Font.")]
        public Font MenuFont { get; private set; }

        /// <summary>Screen background, #111111.</summary>
        [field: SerializeField] public Color Background { get; private set; } = new Color32(0x11, 0x11, 0x11, 0xFF);

        /// <summary>Text and highlight bar, #F2EFE8.</summary>
        [field: SerializeField] public Color Text { get; private set; } = new Color32(0xF2, 0xEF, 0xE8, 0xFF);

        /// <summary>Secondary text (footer, tagline, disabled), #A3A19D.</summary>
        [field: SerializeField] public Color Secondary { get; private set; } = new Color32(0xA3, 0xA1, 0x9D, 0xFF);

        /// <summary>Log pane background, #181818.</summary>
        [field: SerializeField] public Color LogBackground { get; private set; } = new Color32(0x18, 0x18, 0x18, 0xFF);

        /// <summary>Subtitle box colour (alpha comes from the opacity setting).</summary>
        [field: SerializeField] public Color SubtitleBox { get; private set; } = Color.black;

        /// <summary>Reference screen height; scale = Screen.height / this.</summary>
        [field: SerializeField] public float ReferenceHeight { get; private set; } = 1080f;

        /// <summary>Game title size at 1080p.</summary>
        [field: SerializeField] public int GameTitlePx { get; private set; } = 64;

        /// <summary>Smallest Kind Sans text at 1080p (thin strokes break up below it; design/ux/ui-theme-refresh.md §5.1).</summary>
        [field: SerializeField] public int MenuMinPx { get; private set; } = 30;

        /// <summary>
        /// Main menu tagline at 1080p: Atkinson SemiBold capitals tracked 0.32 em, the same as the card's small
        /// lines (Khelda, 28 Nov 2026: "Ikut ganti"; design/ux/ui-theme-refresh.md §5.1).
        /// </summary>
        [field: SerializeField] public int TaglinePx { get; private set; } = 26;

        /// <summary>Main menu rows (Kind Sans) at 1080p (mockup D).</summary>
        [field: SerializeField] public int MainMenuPx { get; private set; } = 46;

        /// <summary>Screen title size at 1080p.</summary>
        [field: SerializeField] public int ScreenTitlePx { get; private set; } = 48;

        /// <summary>Menu items, labels, values and body text at 1080p.</summary>
        [field: SerializeField] public int BodyPx { get; private set; } = 36;

        /// <summary>Tagline and log lines at 1080p.</summary>
        [field: SerializeField] public int SmallPx { get; private set; } = 32;

        /// <summary>Footer hints, version, credits body at 1080p (the smallest allowed).</summary>
        [field: SerializeField] public int FooterPx { get; private set; } = 28;

        /// <summary>Row height at 1080p.</summary>
        [field: SerializeField] public float RowHeight { get; private set; } = 64f;

        /// <summary>Text inset inside a row at 1080p.</summary>
        [field: SerializeField] public float TextInset { get; private set; } = 24f;

        /// <summary>Gap between row groups at 1080p.</summary>
        [field: SerializeField] public float GroupGap { get; private set; } = 32f;

        /// <summary>Line height of read-only list lines (KeyList) at 1080p.</summary>
        [field: SerializeField] public float ListLineHeight { get; private set; } = 46f;

        /// <summary>Safe zone on each side, as a fraction of the screen.</summary>
        [field: SerializeField] public float SafeZone { get; private set; } = 0.05f;

        /// <summary>Width of the pane-focus marker at 1080p.</summary>
        [field: SerializeField] public float PaneMarkerWidth { get; private set; } = 6f;

        /// <summary>Dialog and focused-pane border width at 1080p.</summary>
        [field: SerializeField] public float BorderWidth { get; private set; } = 2f;

        /// <summary>Dialog width at 1080p.</summary>
        [field: SerializeField] public float DialogWidth { get; private set; } = 720f;

        /// <summary>Where the value area starts in a row, as a fraction of the row width.</summary>
        [field: SerializeField] public float ValueSplit { get; private set; } = 0.52f;

        /// <summary>Slider track thickness at 1080p.</summary>
        [field: SerializeField] public float TrackHeight { get; private set; } = 4f;

        /// <summary>Slider knob size at 1080p.</summary>
        [field: SerializeField] public float KnobSize { get; private set; } = 16f;

        /// <summary>Width kept for a slider's number at 1080p.</summary>
        [field: SerializeField] public float SliderNumberWidth { get; private set; } = 110f;

        /// <summary>Settings block: category column width at 1080p.</summary>
        [field: SerializeField] public float SettingsCategoryWidth { get; private set; } = 360f;

        /// <summary>Settings block: gap between the panes at 1080p.</summary>
        [field: SerializeField] public float SettingsPaneGap { get; private set; } = 48f;

        /// <summary>Settings block: options pane width at 1080p.</summary>
        [field: SerializeField] public float SettingsOptionsWidth { get; private set; } = 880f;

        /// <summary>Calibration swatch square size at 1080p.</summary>
        [field: SerializeField] public float SwatchSize { get; private set; } = 64f;
    }
}
