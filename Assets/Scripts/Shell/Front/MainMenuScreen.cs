using UnityEngine;
using WashYourHands.UI;

namespace WashYourHands.Shell
{
    /// <summary>What the player picked on the main menu this frame.</summary>
    public enum MainMenuChoice
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>Play: fade and load the game.</summary>
        Play,
        /// <summary>Open Settings.</summary>
        Settings,
        /// <summary>Open Credits.</summary>
        Credits,
        /// <summary>Quit (no confirm on the main menu; absent on WebGL).</summary>
        Quit,
    }

    /// <summary>
    /// The main menu root (design/ux/main-menu-settings.md §5.1 MainMenu, §3.3, §12): the game
    /// title in title-card style at y ≈ 30 %, the tagline, then Play · Settings · Credits · Quit
    /// from y = 50 % in a 480 px column at x = 192, and the studio and version in the footer.
    /// Esc, Tab and Backspace do nothing here (Esc never quits). Quit is compiled out on WebGL.
    /// </summary>
    public sealed class MainMenuScreen
    {
        /// <summary>Row id of Play.</summary>
        public const string IdPlay = "play";
        /// <summary>Row id of Settings.</summary>
        public const string IdSettings = "settings";
        /// <summary>Row id of Credits.</summary>
        public const string IdCredits = "credits";
        /// <summary>Row id of Quit.</summary>
        public const string IdQuit = "quit";

        // §5.1 MainMenu wireframe.
        private const float ColumnX1080 = 192f;
        private const float ColumnWidth1080 = 480f;
        private const float TitleCentreY = 0.30f;
        private const float FirstRowY = 0.50f;

        // Mockup D (design/ux/mockups/ui-theme-refresh/menu-D-backdrop-G.png, Khelda 28 Nov): Gamelo title
        // with no extra spacing, then a small, widely spaced tagline under it. Identification 05C read far
        // too small (caps 0.26 em), so Khelda swapped it for Atkinson ("Ikut ganti", 28 Nov), the same
        // uppercase SemiBold tracked line as the title cards' small lines (PrototypeUI, "C Atkinson").
        /// <summary>Tagline letter spacing as a fraction of its font size (the cards use 9.8 px at 31 px ≈ 0.32).</summary>
        private const float TaglineTracking = 0.32f;
        /// <summary>How far the tagline's line box is pulled up into the title's line box (1080p px).</summary>
        private const float TaglineRise1080 = 20f;

        // Khelda 27 Nov (#19): behind the menu, a long shot of the shop row at night. Every other
        // shop is shut, only Sahaja is lit, Bauica stands at the counter. A dark layer over the
        // left (menu column) and the footer keeps the menu text readable (§5.0 contrast).
        // 28 Nov (design/ux/ui-theme-refresh.md §5.4): render G, the shop moved to the right half so
        // it sits whole outside the dark layer. Render C is kept at Assets/Art/Menu/MenuBackdrop_C_2026-11-27.png.
        private const string BackdropPath = "Menu/MenuBackdrop";
        /// <summary>
        /// The point of the still the slow push-in closes on, 0..1 from the top left: Bauica at
        /// Sahaja's counter, measured on render G (1262, 630 of 1920×1080).
        /// </summary>
        private static readonly Vector2 BackdropFocus = new Vector2(0.66f, 0.58f);
        /// <summary>How far the push-in goes (4 %), scaled by the camera shake setting (Off = a still).</summary>
        private const float BackdropPush = 0.04f;
        /// <summary>One slow in-and-out of the push-in.</summary>
        private const float BackdropPushSeconds = 70f;
        /// <summary>Opacity of the dark layer over the menu column and the footer (0.93: the shut goldsmith's sign behind the title no longer reads through).</summary>
        private const float ShadeAlpha = 0.93f;
        /// <summary>
        /// Width of the fade from the column's dark layer to the open picture (1080p px). 360 on
        /// render G: the fade ends by x ≈ 1032, just left of Sahaja's front (x ≈ 1040), so the
        /// shop stays fully lit (§5.4). Was 560 on render C.
        /// </summary>
        private const float ShadeFade1080 = 360f;
        /// <summary>The solid dark layer reaches at least this far past the title's last letter (1080p px), so a long title never runs onto the lit wall.</summary>
        private const float TitleShadePad1080 = 40f;
        /// <summary>Shortest fade once the solid layer has been pushed out by the title (1080p px).</summary>
        private const float MinShadeFade1080 = 240f;
        /// <summary>Height of the footer's dark layer (1080p px).</summary>
        private const float FooterShade1080 = 190f;

        private Texture2D _backdrop;
        private bool _backdropLoaded;
        private Texture2D _rampRight;
        private Texture2D _rampUp;

        private readonly MenuColumn _column = new MenuColumn();
        private readonly ShellRows _rows = new ShellRows();
        private string _focusPending = IdPlay;

        // Uppercase copies of the title and tagline (rebuilt when the localized text changes).
        private string _titleSource;
        private string _title = string.Empty;
        private string _taglineSource;
        private string _tagline = string.Empty;

        /// <summary>Moves focus to a row (<see cref="IdPlay"/>, <see cref="IdSettings"/>...) on the next draw.</summary>
        public void FocusItem(string id) => _focusPending = id;

        /// <summary>
        /// Draws and handles the menu. Call from OnGUI every frame while it is the current screen.
        /// Faces (§5.0): title Gamelo, tagline Atkinson SemiBold (uppercase, tracked), rows and footer Kind Sans.
        /// </summary>
        public MainMenuChoice Draw()
        {
            if (!ShellGui.IsRepaint) return MainMenuChoice.None;
            using (ShellGui.UseFace(ShellFace.Menu)) return DrawInMenuFace();
        }

        private MainMenuChoice DrawInMenuFace()
        {
            // §3.3 / §7.2: Esc, Tab and Backspace do nothing at the root.
            if (ShellInput.Nav.Back) ShellInput.ConsumeKeys();

            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            float colX = Mathf.Round(ShellGui.S(ColumnX1080));
            float colW = Mathf.Round(ShellGui.S(ColumnWidth1080));
            float inset = ShellGui.S(t.TextInset);
            string title = Upper("title.game", ref _titleSource, ref _title);
            float titleW;
            using (ShellGui.UseFace(ShellFace.Display)) titleW = ShellGui.TextWidth(title, t.GameTitlePx, true);
            // The title is wider than the 480 px column ("HANDS" ran onto the lit wall): the solid layer covers it.
            float solidRight = Mathf.Max(colX + colW, colX + inset + titleW + ShellGui.S(TitleShadePad1080));
            DrawBackdrop(colX + colW, solidRight, t);

            float titleH = ShellGui.S(t.GameTitlePx * 1.25f);
            float titleTop = Mathf.Round(Screen.height * TitleCentreY - titleH * 0.5f);
            using (ShellGui.UseFace(ShellFace.Display))
                ShellGui.Text(new Rect(colX + inset, titleTop, Screen.width - colX - inset, titleH), title, t.GameTitlePx, t.Text, true);
            float taglineH = ShellGui.S(t.TaglinePx * 1.5f);
            float taglineTop = Mathf.Round(titleTop + titleH - ShellGui.S(TaglineRise1080));
            using (ShellGui.UseFace(ShellFace.Body))
            {
                // Uppercase Atkinson SemiBold with letter spacing (TrackedText draws it a letter at a time).
                GUIStyle style = ShellGui.Style(t.TaglinePx, true, t.Secondary, TextAnchor.MiddleLeft, false);
                string tagline = Upper("menu.main.tagline", ref _taglineSource, ref _tagline);
                float tracking = TaglineTracking * style.fontSize;
                float taglineW = TrackedText.Width(tagline, style, tracking);
                if (ShellGui.IsRepaint)
                    TrackedText.DrawCentred(colX + inset + taglineW * 0.5f, taglineTop, taglineH, tagline, style, tracking);
            }

            BuildRows();
            if (_focusPending != null)
            {
                _column.FocusId(_rows, _focusPending);
                _focusPending = null;
            }

            float top = Mathf.Round(Screen.height * FirstRowY);
            MenuEvent e = _column.Run(new Rect(colX, top, colW, _rows.Count * ShellGui.S(t.RowHeight)), _rows,
                ColumnFocus.Active, true);

            Rect safe = ShellGui.SafeRect;
            float footerH = ShellGui.S(t.FooterPx * 1.5f);
            var footer = new Rect(safe.x, safe.yMax - footerH, safe.width, footerH);
            ShellGui.Text(footer, ShellText.Get("menu.main.studio"), t.FooterPx, t.Secondary);
            ShellGui.Text(footer, ShellText.Format("menu.main.version", Application.version), t.FooterPx, t.Secondary,
                false, TextAnchor.MiddleRight);

            if (e.Kind != MenuEventKind.Activated) return MainMenuChoice.None;
            switch (e.Id)
            {
                case IdPlay: return MainMenuChoice.Play;
                case IdSettings: return MainMenuChoice.Settings;
                case IdCredits: return MainMenuChoice.Credits;
                case IdQuit: return MainMenuChoice.Quit;
                default: return MainMenuChoice.None;
            }
        }

        /// <summary>
        /// The shop-row still, cover-fitted with a slow push-in toward Sahaja, then the dark layer:
        /// solid up to <paramref name="solidRight"/> (the column or the title, whichever reaches further),
        /// fading out by <paramref name="columnRight"/> + <see cref="ShadeFade1080"/> (so the shop stays
        /// as lit as before), and a fade up from the bottom edge behind the footer. Without the texture
        /// the plain theme background stays.
        /// </summary>
        private void DrawBackdrop(float columnRight, float solidRight, ShellTheme t)
        {
            if (!_backdropLoaded)
            {
                _backdrop = Resources.Load<Texture2D>(BackdropPath);
                _backdropLoaded = true;
            }
            if (_backdrop == null) return;

            float sw = Screen.width;
            float sh = Screen.height;
            float cover = Mathf.Max(sw / _backdrop.width, sh / _backdrop.height);
            var rest = new Rect((sw - _backdrop.width * cover) * 0.5f, (sh - _backdrop.height * cover) * 0.5f,
                _backdrop.width * cover, _backdrop.height * cover);
            float phase = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / BackdropPushSeconds);
            float k = 1f + BackdropPush * phase * GameSettings.CameraShakeMultiplier;
            // Scaled about the focus point, so the picture still covers the screen (k ≥ 1).
            var focus = new Vector2(rest.x + BackdropFocus.x * rest.width, rest.y + BackdropFocus.y * rest.height);
            var r = new Rect(focus.x - (focus.x - rest.x) * k, focus.y - (focus.y - rest.y) * k, rest.width * k, rest.height * k);
            GUI.DrawTexture(r, _backdrop, ScaleMode.StretchToFill);

            if (_rampRight == null) _rampRight = Ramp(true);
            if (_rampUp == null) _rampUp = Ramp(false);
            Color shade = t.Background;
            shade.a = ShadeAlpha;
            ShellGui.Fill(new Rect(0f, 0f, solidRight, sh), shade);
            Color old = GUI.color;
            GUI.color = UiColor.Fix(shade);
            float fade = Mathf.Max(ShellGui.S(MinShadeFade1080), columnRight + ShellGui.S(ShadeFade1080) - solidRight);
            GUI.DrawTexture(new Rect(solidRight, 0f, fade, sh), _rampRight, ScaleMode.StretchToFill);
            float footerH = ShellGui.S(FooterShade1080);
            GUI.DrawTexture(new Rect(0f, sh - footerH, sw, footerH), _rampUp, ScaleMode.StretchToFill);
            GUI.color = old;
        }

        /// <summary>A 256-step white ramp, opaque at the left (or the bottom) and clear at the other end.</summary>
        private static Texture2D Ramp(bool towardRight)
        {
            var tex = new Texture2D(towardRight ? 256 : 1, towardRight ? 1 : 256, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int i = 0; i < 256; i++)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, i / 255f);
                tex.SetPixel(towardRight ? i : 0, towardRight ? 0 : i, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        private void BuildRows()
        {
            // Mockup D: the main menu rows are larger than the other shell rows (MainMenuPx, 46 px).
            int px = ShellGui.Theme.MainMenuPx;
            _rows.Clear();
            _rows.Action(IdPlay, ShellText.Get("menu.main.play")).TextPx = px;
            _rows.Action(IdSettings, ShellText.Get("menu.settings")).TextPx = px;
            _rows.Action(IdCredits, ShellText.Get("menu.main.credits")).TextPx = px;
#if !UNITY_WEBGL
            _rows.Action(IdQuit, ShellText.Get("menu.quit")).TextPx = px;
#endif
        }

        /// <summary>The uppercase form of <paramref name="key"/>'s text, rebuilt only when the text changes.</summary>
        private static string Upper(string key, ref string source, ref string upper)
        {
            string text = ShellText.Get(key);
            if (!ReferenceEquals(text, source))
            {
                source = text;
                upper = string.IsNullOrEmpty(text) ? string.Empty : text.ToUpperInvariant();
            }

            return upper;
        }
    }
}
