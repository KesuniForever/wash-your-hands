using UnityEngine;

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
        /// <summary>§5.0 game title: +9 % letter spacing (title-card style).</summary>
        private const float TitleTracking = 0.09f;

        // Khelda 27 Nov (#19): behind the menu, a long shot of the shop row at night. Every other
        // shop is shut, only Sahaja is lit, Bauica stands at the counter. A dark layer over the
        // left (menu column) and the footer keeps the menu text readable (§5.0 contrast).
        private const string BackdropPath = "Menu/MenuBackdrop";
        /// <summary>The point of the still the slow push-in closes on (Sahaja's counter), 0..1 from the top left.</summary>
        private static readonly Vector2 BackdropFocus = new Vector2(0.62f, 0.55f);
        /// <summary>How far the push-in goes (4 %), scaled by the camera shake setting (Off = a still).</summary>
        private const float BackdropPush = 0.04f;
        /// <summary>One slow in-and-out of the push-in.</summary>
        private const float BackdropPushSeconds = 70f;
        /// <summary>Opacity of the dark layer over the menu column and the footer (0.93: the shut goldsmith's sign behind the title no longer reads through).</summary>
        private const float ShadeAlpha = 0.93f;
        /// <summary>Width of the fade from the column's dark layer to the open picture (1080p px).</summary>
        private const float ShadeFade1080 = 560f;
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

        // Per-character title cache (rebuilt when the text or the screen height changes).
        private string _titleSource;
        private int _titleHeight = -1;
        private string[] _titleChars = new string[0];
        private float[] _titleWidths = new float[0];

        /// <summary>Moves focus to a row (<see cref="IdPlay"/>, <see cref="IdSettings"/>...) on the next draw.</summary>
        public void FocusItem(string id) => _focusPending = id;

        /// <summary>Draws and handles the menu. Call from OnGUI every frame while it is the current screen.</summary>
        public MainMenuChoice Draw()
        {
            if (!ShellGui.IsRepaint) return MainMenuChoice.None;

            // §3.3 / §7.2: Esc, Tab and Backspace do nothing at the root.
            if (ShellInput.Nav.Back) ShellInput.ConsumeKeys();

            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            float colX = Mathf.Round(ShellGui.S(ColumnX1080));
            float colW = Mathf.Round(ShellGui.S(ColumnWidth1080));
            float inset = ShellGui.S(t.TextInset);
            // The title is wider than the 480 px column ("HANDS" ran onto the lit wall): the solid layer covers it.
            float solidRight = Mathf.Max(colX + colW, colX + inset + TitleWidth(t) + ShellGui.S(TitleShadePad1080));
            DrawBackdrop(colX + colW, solidRight, t);

            float titleH = ShellGui.S(t.GameTitlePx * 1.25f);
            float titleTop = Mathf.Round(Screen.height * TitleCentreY - titleH * 0.5f);
            DrawTitle(colX + inset, titleTop, titleH, t);
            float taglineH = ShellGui.S(t.SmallPx * 1.5f);
            ShellGui.Text(new Rect(colX + inset, titleTop + titleH, Screen.width - colX - inset, taglineH),
                ShellText.Get("menu.main.tagline"), t.SmallPx, t.Secondary);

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
            GUI.color = shade;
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
            _rows.Clear();
            _rows.Action(IdPlay, ShellText.Get("menu.main.play"));
            _rows.Action(IdSettings, ShellText.Get("menu.settings"));
            _rows.Action(IdCredits, ShellText.Get("menu.main.credits"));
#if !UNITY_WEBGL
            _rows.Action(IdQuit, ShellText.Get("menu.quit"));
#endif
        }

        /// <summary>
        /// Draws the uppercase title one character at a time to fake the +9 % letter spacing IMGUI
        /// lacks (kerning pairs are lost, which is invisible at this size in the placeholder font).
        /// </summary>
        private void DrawTitle(float x, float y, float h, ShellTheme t)
        {
            string text = ShellText.Get("title.game");
            if (string.IsNullOrEmpty(text)) return;
            if (!ReferenceEquals(text, _titleSource) || Screen.height != _titleHeight) RebuildTitle(text, t);

            float tracking = ShellGui.FontPx(t.GameTitlePx) * TitleTracking;
            for (int i = 0; i < _titleChars.Length; i++)
            {
                float w = _titleWidths[i];
                ShellGui.Text(new Rect(Mathf.Round(x), y, w + 2f, h), _titleChars[i], t.GameTitlePx, t.Text, true);
                x += w + tracking;
            }
        }

        /// <summary>The drawn width of the tracked title, as <see cref="DrawTitle"/> lays it out.</summary>
        private float TitleWidth(ShellTheme t)
        {
            string text = ShellText.Get("title.game");
            if (string.IsNullOrEmpty(text)) return 0f;
            if (!ReferenceEquals(text, _titleSource) || Screen.height != _titleHeight) RebuildTitle(text, t);
            float tracking = ShellGui.FontPx(t.GameTitlePx) * TitleTracking;
            float w = 0f;
            for (int i = 0; i < _titleWidths.Length; i++) w += _titleWidths[i] + (i > 0 ? tracking : 0f);
            return w;
        }

        private void RebuildTitle(string text, ShellTheme t)
        {
            _titleSource = text;
            _titleHeight = Screen.height;
            string upper = text.ToUpperInvariant();
            _titleChars = new string[upper.Length];
            _titleWidths = new float[upper.Length];
            for (int i = 0; i < upper.Length; i++)
            {
                _titleChars[i] = upper[i].ToString();
                _titleWidths[i] = ShellGui.TextWidth(_titleChars[i], t.GameTitlePx, true);
            }
        }
    }
}
