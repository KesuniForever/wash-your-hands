using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WashYourHands.Shell
{
    /// <summary>
    /// The credits (design/ux/main-menu-settings.md §5.1 CreditsScreen, §6.2, §7.1, §12): a
    /// centred 960 px area scrolled by hand (mouse wheel 3 lines per notch, Up/Down one line),
    /// static ▲/▼ "more" markers, and one Back row (focused). Esc, Tab, Backspace or Back leave.
    /// Blocks in order: Made by, Characters, 3D assets (incl. the two CC BY 4.0 NVIDIA models),
    /// Audio, Fonts, Tools, Thanks, then the jam line. Every string comes from the Localizer.
    /// </summary>
    public sealed class CreditsScreen
    {
        /// <summary>Scroll area width at 1080p (§5.1: "Scroll area: centred, 960 px wide").</summary>
        private const float AreaWidth1080 = 960f;

        /// <summary>Back row width at 1080p (the menu column width, §5.1 MainMenu).</summary>
        private const float BackWidth1080 = 480f;

        /// <summary>Lines scrolled per wheel notch (§7.1).</summary>
        private const int WheelLines = 3;

        /// <summary>Lines scrolled per Up/Down step (repeats like menu navigation).</summary>
        private const int KeyLines = 1;

        /// <summary>Raw wheel delta of one notch on Windows; smaller per-frame values count as one notch.</summary>
        private const float WheelNotch = 120f;

        private const string IdBack = "back";

        /// <summary>Block keys in display order: credits.&lt;block&gt;.title / .body.</summary>
        private static readonly string[] Blocks = { "made_by", "characters", "assets", "audio", "fonts", "tools", "thanks" };

        private static readonly string[] TitleKeys = BuildKeys(".title");
        private static readonly string[] BodyKeys = BuildKeys(".body");

        private readonly MenuColumn _column = new MenuColumn();
        private readonly ShellRows _rows = new ShellRows();
        private float _scroll;

        /// <summary>True between <see cref="Open"/> and leaving.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Raised once when the player leaves Credits (Back row, Esc, Tab or Backspace).</summary>
        public event Action Closed;

        /// <summary>Opens at the top of the list with focus on Back (§4: scroll position starts at the top).</summary>
        public void Open()
        {
            IsOpen = true;
            _scroll = 0f;
            _column.ResetFocus();
            ShellInput.Consume();
        }

        /// <summary>Leaves Credits and raises <see cref="Closed"/>.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ShellInput.Consume();
            Closed?.Invoke();
        }

        /// <summary>
        /// Draws and handles the screen. Call from the host's OnGUI every frame while open. All of it
        /// is in the menu face (Kind Sans, §5.0), so the body is raised from 28 px to MenuMinPx.
        /// </summary>
        public void Draw()
        {
            if (!IsOpen || !ShellGui.IsRepaint) return;
            using (ShellGui.UseFace(ShellFace.Menu)) DrawInMenuFace();
        }

        private void DrawInMenuFace()
        {
            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            ShellNav nav = ShellInput.Nav;
            if (nav.Back)
            {
                ShellInput.ConsumeKeys();
                Close();
                return;
            }

            Rect safe = ShellGui.SafeRect;
            float rowH = ShellGui.S(t.RowHeight);
            float gap = ShellGui.S(t.GroupGap);
            ShellGui.Text(new Rect(safe.x, safe.y, safe.width, rowH), ShellText.Get("credits.title"), t.ScreenTitlePx, t.Text, true);

            float areaW = Mathf.Round(ShellGui.S(AreaWidth1080));
            float left = Mathf.Round((Screen.width - areaW) * 0.5f);
            float markerH = ShellGui.S(t.FooterPx * 1.5f);
            float backTop = Mathf.Round(safe.yMax - rowH);
            float viewTop = Mathf.Round(safe.y + rowH + gap * 0.5f + markerH);
            float viewBottom = Mathf.Round(backTop - gap * 0.5f - markerH);
            var view = new Rect(left, viewTop, areaW, Mathf.Max(0f, viewBottom - viewTop));

            float line = ShellGui.TextHeight("Ag", areaW, t.FooterPx);
            float content = ContentHeight(areaW, t);
            float max = Mathf.Max(0f, content - view.height);

            int lines = 0;
            if (nav.Up || nav.Down)
            {
                lines = nav.Up ? -KeyLines : KeyLines;
                ShellInput.ConsumeKeys();
            }

            lines += WheelSteps() * WheelLines;
            _scroll = Mathf.Clamp(_scroll + lines * line, 0f, max);

            GUI.BeginClip(view);
            DrawContent(areaW, -Mathf.Round(_scroll), view.height, t);
            GUI.EndClip();

            if (_scroll > 0.5f)
                ShellGui.Text(new Rect(left, viewTop - markerH, areaW, markerH), Marker("credits.more_above", '▲'),
                    t.FooterPx, t.Secondary, false, TextAnchor.MiddleCenter);
            if (_scroll < max - 0.5f)
                ShellGui.Text(new Rect(left, viewBottom, areaW, markerH), Marker("credits.more_below", '▼'),
                    t.FooterPx, t.Secondary, false, TextAnchor.MiddleCenter);

            _rows.Clear();
            _rows.Action(IdBack, ShellText.Get("credits.back"));
            MenuEvent e = _column.Run(new Rect(safe.x, backTop, Mathf.Round(ShellGui.S(BackWidth1080)), rowH), _rows,
                ColumnFocus.Active, true);
            if (e.Kind == MenuEventKind.Activated && e.Id == IdBack) Close();
        }

        private static float ContentHeight(float width, ShellTheme t)
        {
            float gap = ShellGui.S(t.GroupGap);
            float h = 0f;
            for (int i = 0; i < Blocks.Length; i++)
            {
                h += ShellGui.TextHeight(ShellText.Get(TitleKeys[i]), width, t.BodyPx, true);
                h += ShellGui.TextHeight(ShellText.Get(BodyKeys[i]), width, t.FooterPx);
                h += gap;
            }

            return h + ShellGui.TextHeight(ShellText.Get("credits.jam"), width, t.FooterPx);
        }

        /// <summary>Draws the blocks inside the clip (coordinates relative to it), skipping what is out of view.</summary>
        private static void DrawContent(float width, float y, float viewH, ShellTheme t)
        {
            float gap = ShellGui.S(t.GroupGap);
            for (int i = 0; i < Blocks.Length; i++)
            {
                string title = ShellText.Get(TitleKeys[i]);
                float h = ShellGui.TextHeight(title, width, t.BodyPx, true);
                if (y + h > 0f && y < viewH)
                    ShellGui.Text(new Rect(0f, y, width, h), title, t.BodyPx, t.Text, true, TextAnchor.UpperLeft, true);
                y += h;

                string body = ShellText.Get(BodyKeys[i]);
                h = ShellGui.TextHeight(body, width, t.FooterPx);
                if (y + h > 0f && y < viewH)
                    ShellGui.Text(new Rect(0f, y, width, h), body, t.FooterPx, t.Text, false, TextAnchor.UpperLeft, true);
                y += h + gap;
            }

            string jam = ShellText.Get("credits.jam");
            float jh = ShellGui.TextHeight(jam, width, t.FooterPx);
            if (y + jh > 0f && y < viewH)
                ShellGui.Text(new Rect(0f, y, width, jh), jam, t.FooterPx, t.Text, false, TextAnchor.UpperLeft, true);
        }

        /// <summary>
        /// §6.2: when the font lacks ▲/▼, show the plain "more above/below" text
        /// (<c>credits.more_above.plain</c>, <c>credits.more_below.plain</c>) instead.
        /// The theme font (Atkinson Hyperlegible Next) has no ▲/▼, and Unity's
        /// <see cref="Font.HasCharacter"/> also counts the OS fallback fonts, which a WebGL build
        /// does not have, so a theme font always gets the plain text. The glyph check is kept only
        /// for the built-in font.
        /// </summary>
        private static string Marker(string key, char glyph)
        {
            if (ShellGui.Theme.Font != null) return ShellText.Get(key + ".plain");
            Font f = GUI.skin.font;
            if (f == null || f.HasCharacter(glyph)) return ShellText.Get(key);
            return ShellText.Get(key + ".plain");
        }

        /// <summary>Wheel notches this frame: + scrolls down. Ignored while shell input is blocked.</summary>
        private static int WheelSteps()
        {
            Mouse m = Mouse.current;
            if (m == null || ShellInput.Blocked || SceneFlow.IsTransitioning) return 0;
            float y = m.scroll.ReadValue().y;
            if (Mathf.Approximately(y, 0f)) return 0;
            int notches = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(y) / WheelNotch));
            return y > 0f ? -notches : notches;
        }

        private static string[] BuildKeys(string suffix)
        {
            var keys = new string[Blocks.Length];
            for (int i = 0; i < Blocks.Length; i++) keys[i] = "credits." + Blocks[i] + suffix;
            return keys;
        }
    }
}
