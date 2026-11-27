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
