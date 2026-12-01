using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.UI;

namespace WashYourHands.Shell
{
    /// <summary>One frame of menu navigation (design/ux/main-menu-settings.md §7.1–7.2).</summary>
    public struct ShellNav
    {
        /// <summary>Up / W (with hold repeat).</summary>
        public bool Up;
        /// <summary>Down / S (with hold repeat).</summary>
        public bool Down;
        /// <summary>Left / A (with hold repeat).</summary>
        public bool Left;
        /// <summary>Right / D (with hold repeat).</summary>
        public bool Right;
        /// <summary>Enter, Numpad Enter or Space pressed.</summary>
        public bool Confirm;
        /// <summary>Esc, Tab or Backspace pressed.</summary>
        public bool Back;

        /// <summary>True when any key acted this frame.</summary>
        public bool Any => Up || Down || Left || Right || Confirm || Back;
    }

    /// <summary>One frame of mouse input in GUI coordinates (origin top-left).</summary>
    public struct ShellPointer
    {
        /// <summary>Cursor position in GUI pixels.</summary>
        public Vector2 Position;
        /// <summary>The mouse really moved this frame (a resting cursor never steals focus).</summary>
        public bool Moved;
        /// <summary>Left button went down this frame.</summary>
        public bool Pressed;
        /// <summary>Left button is held.</summary>
        public bool Held;
    }

    /// <summary>
    /// Keyboard and mouse polling for shell screens through the Input System, once per frame,
    /// on unscaled time (works at Time.timeScale = 0). Only binds the keys in §7.1–7.2; never
    /// the debug keys (` F3–F9 P . [ ] \ Home End PageUp PageDown). Right click and the wheel
    /// are ignored. Widgets consume what they use so one press acts once.
    /// </summary>
    public static class ShellInput
    {
        private static int _frame = -1;
        private static ShellNav _nav;
        private static ShellPointer _pointer;
        private static Vector2 _last;
        private static bool _hasLast;
        private static double _blockedUntil;
        private static KeyRepeat _up, _down, _left, _right;

        /// <summary>This frame's navigation (empty once consumed).</summary>
        public static ShellNav Nav
        {
            get
            {
                Poll();
                return _nav;
            }
        }

        /// <summary>This frame's mouse state.</summary>
        public static ShellPointer Pointer
        {
            get
            {
                Poll();
                return _pointer;
            }
        }

        /// <summary>True while input is blocked by <see cref="BlockFor"/>.</summary>
        public static bool Blocked => Time.unscaledTimeAsDouble < _blockedUntil;

        /// <summary>Ignores all shell input for <paramref name="seconds"/> (boot lock 750 ms, fades and loads).</summary>
        public static void BlockFor(float seconds) => _blockedUntil = Math.Max(_blockedUntil, Time.unscaledTimeAsDouble + seconds);

        /// <summary>Clears this frame's keys so nothing else acts on them.</summary>
        public static void ConsumeKeys()
        {
            Poll();
            // Sound pass (sfx-spec §2.1 ui_back): a Back that a shell screen consumes clicks once.
            if (_nav.Back) WashYourHands.Audio.UiSounds.Back();
            _nav = default;
        }

        /// <summary>Clears this frame's click and movement.</summary>
        public static void ConsumePointer()
        {
            Poll();
            _pointer.Pressed = false;
            _pointer.Moved = false;
        }

        /// <summary>Clears keys and pointer for this frame.</summary>
        public static void Consume()
        {
            ConsumeKeys();
            ConsumePointer();
        }

        private static void Poll()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;

            if (_up == null)
            {
                SettingsDefaults d = GameSettings.Defaults;
                _up = new KeyRepeat(d.RepeatDelay, d.RepeatInterval);
                _down = new KeyRepeat(d.RepeatDelay, d.RepeatInterval);
                _left = new KeyRepeat(d.RepeatDelay, d.RepeatInterval);
                _right = new KeyRepeat(d.RepeatDelay, d.RepeatInterval);
            }

            double now = Time.unscaledTimeAsDouble;
            Keyboard k = Keyboard.current;
            _nav = default;
            if (k != null)
            {
                _nav.Up = _up.Update(k.upArrowKey.isPressed || k.wKey.isPressed, now);
                _nav.Down = _down.Update(k.downArrowKey.isPressed || k.sKey.isPressed, now);
                _nav.Left = _left.Update(k.leftArrowKey.isPressed || k.aKey.isPressed, now);
                _nav.Right = _right.Update(k.rightArrowKey.isPressed || k.dKey.isPressed, now);
                _nav.Confirm = k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame;
                _nav.Back = k.escapeKey.wasPressedThisFrame || k.tabKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }

            Mouse m = Mouse.current;
            if (m != null)
            {
                Vector2 p = m.position.ReadValue();
                var gui = new Vector2(p.x, Screen.height - p.y);
                _pointer.Moved = _hasLast && (gui - _last).sqrMagnitude > 0.25f;
                _pointer.Position = gui;
                _pointer.Pressed = m.leftButton.wasPressedThisFrame;
                _pointer.Held = m.leftButton.isPressed;
                _last = gui;
                _hasLast = true;
            }
            else
            {
                _pointer = default;
            }

            if (now < _blockedUntil)
            {
                _nav = default;
                _pointer.Pressed = false;
                _pointer.Held = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _frame = -1;
            _nav = default;
            _pointer = default;
            _hasLast = false;
            _blockedUntil = 0;
            _up = _down = _left = _right = null;
        }
    }

    /// <summary>Type roles from §5.0.</summary>
    public enum ShellTextRole
    {
        /// <summary>Game title (GameTitlePx: 124 px Gamelo since 28 Nov 2026).</summary>
        GameTitle,
        /// <summary>48 px (screen titles).</summary>
        ScreenTitle,
        /// <summary>36 px (menu items, labels, body).</summary>
        Body,
        /// <summary>32 px (log lines).</summary>
        Small,
        /// <summary>28 px (footer, version, credits body; Kind Sans text is raised to MenuMinPx).</summary>
        Footer,
    }

    /// <summary>
    /// Which <see cref="ShellTheme"/> face shell text is drawn in (design/ux/main-menu-settings.md §5.0,
    /// design/ux/ui-theme-refresh.md §5.1). Set with <see cref="ShellGui.UseFace"/>; Body by default.
    /// </summary>
    public enum ShellFace
    {
        /// <summary>Atkinson Hyperlegible Next (Font, SemiBoldFont): boot warning, dialog body, log, subtitle preview.</summary>
        Body,
        /// <summary>Kind Sans Thin (MenuFont): menu rows, Settings, Credits, pause, dialog title and buttons, footer. Never bold; at least MenuMinPx.</summary>
        Menu,
        /// <summary>
        /// Identification 05C (LabelFont). Unused since 28 Nov 2026: Khelda swapped the tagline to Atkinson
        /// SemiBold (its capitals are only 0.26 em). Kept for a label face; characters it lacks draw in the menu face.
        /// </summary>
        Label,
        /// <summary>Gamelo (DisplayFont): the game title. Characters it lacks are drawn in the menu face.</summary>
        Display,
    }

    /// <summary>
    /// IMGUI drawing helpers for the shell (§5.0): scale = Screen.height / 1080, whole-pixel
    /// font sizes, the theme's colours and font. Draw calls only paint during Repaint.
    /// </summary>
    public static class ShellGui
    {
        private static ShellTheme _fallbackTheme;
        private static GUIStyle _style;
        private static ShellFace _face = ShellFace.Body;
        private static readonly GUIContent Content = new GUIContent();

        /// <summary>The theme asset (a code-default theme if the asset is missing).</summary>
        public static ShellTheme Theme
        {
            get
            {
                ShellConfig c = ShellConfig.Instance;
                if (c != null && c.Theme != null) return c.Theme;
                if (_fallbackTheme == null) _fallbackTheme = ScriptableObject.CreateInstance<ShellTheme>();
                return _fallbackTheme;
            }
        }

        /// <summary>Screen.height / 1080, no floor.</summary>
        public static float Scale => Screen.height / Mathf.Max(1f, Theme.ReferenceHeight);

        /// <summary>A 1080p length in screen pixels.</summary>
        public static float S(float px1080) => px1080 * Scale;

        /// <summary>A 1080p font size in whole screen pixels.</summary>
        public static int FontPx(int px1080) => Mathf.Max(1, Mathf.RoundToInt(px1080 * Scale));

        /// <summary>The 1080p size of a type role.</summary>
        public static int RolePx(ShellTextRole role)
        {
            ShellTheme t = Theme;
            switch (role)
            {
                case ShellTextRole.GameTitle: return t.GameTitlePx;
                case ShellTextRole.ScreenTitle: return t.ScreenTitlePx;
                case ShellTextRole.Small: return t.SmallPx;
                case ShellTextRole.Footer: return t.FooterPx;
                default: return t.BodyPx;
            }
        }

        /// <summary>True during the Repaint event (the only pass shell screens act and paint in).</summary>
        public static bool IsRepaint => Event.current != null && Event.current.type == EventType.Repaint;

        /// <summary>The whole screen.</summary>
        public static Rect ScreenRect => new Rect(0f, 0f, Screen.width, Screen.height);

        /// <summary>The screen minus the 5 % safe zone on each side.</summary>
        public static Rect SafeRect
        {
            get
            {
                float sx = Screen.width * Theme.SafeZone;
                float sy = Screen.height * Theme.SafeZone;
                return new Rect(sx, sy, Screen.width - 2f * sx, Screen.height - 2f * sy);
            }
        }

        /// <summary>Fills a rectangle with a colour.</summary>
        public static void Fill(Rect r, Color c)
        {
            if (!IsRepaint) return;
            Color old = GUI.color;
            GUI.color = UiColor.Fix(c);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Draws a border of <paramref name="width1080"/> (at least 1 px) inside <paramref name="r"/>.</summary>
        public static void Frame(Rect r, float width1080, Color c)
        {
            float w = Mathf.Max(1f, Mathf.Round(S(width1080)));
            Fill(new Rect(r.x, r.y, r.width, w), c);
            Fill(new Rect(r.x, r.yMax - w, r.width, w), c);
            Fill(new Rect(r.x, r.y, w, r.height), c);
            Fill(new Rect(r.xMax - w, r.y, w, r.height), c);
        }

        /// <summary>Fills the screen with the theme background (#111111).</summary>
        public static void Background() => Fill(ScreenRect, Theme.Background);

        /// <summary>The shared label style set up for one draw.</summary>
        public static GUIStyle Style(int px1080, bool bold, Color color, TextAnchor anchor, bool wrap)
        {
            if (_style == null)
            {
                _style = new GUIStyle
                {
                    richText = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                };
            }

            ShellTheme t = Theme;
            Font face = FaceFont(_face, t);
            if (face != null)
            {
                // Kind Sans, Identification 05C and Gamelo each ship one weight: never a synthetic bold (§5.1).
                _style.font = face;
                _style.fontStyle = FontStyle.Normal;
            }
            else
            {
                // The art bible's SemiBold: use the real SemiBold file when the theme has one,
                // otherwise let Bold stand in (built-in font, or a theme with only one face).
                // An empty MenuFont or LabelFont lands here too (Atkinson), and an empty DisplayFont
                // drawn bold gives SemiBold, so a clean clone without the personal-use fonts reads.
                Font semiBold = bold ? t.SemiBoldFont : null;
                _style.font = semiBold != null ? semiBold : t.Font;
                _style.fontStyle = bold && semiBold == null ? FontStyle.Bold : FontStyle.Normal;
            }

            // §5.0: no menu-face text below MenuMinPx at 1080p (Kind Sans Thin breaks up smaller).
            _style.fontSize = FontPx(_face == ShellFace.Menu ? Mathf.Max(px1080, t.MenuMinPx) : px1080);
            _style.normal.textColor = UiColor.Fix(color);
            _style.alignment = anchor;
            _style.wordWrap = wrap;
            return _style;
        }

        /// <summary>
        /// Draws text in the current face (<see cref="UseFace"/>). <paramref name="px1080"/> is the 1080p
        /// size; bold stands in for SemiBold in the Body face and is ignored in the others. One-line text in
        /// Gamelo or Identification draws the characters those fonts lack in the menu face.
        /// </summary>
        public static void Text(Rect r, string text, int px1080, Color color, bool bold = false,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool wrap = false)
        {
            if (!IsRepaint || string.IsNullOrEmpty(text)) return;
            GUIStyle style = Style(px1080, bold, color, anchor, wrap);
            string missing = wrap ? null : MissingGlyphs();
            if (missing != null)
            {
                FallbackText.Draw(r, text, style, GlyphFallback(style), missing);
                return;
            }

            Content.text = text;
            GUI.Label(r, Content, style);
        }

        /// <summary>Height of wrapped text in screen pixels, in the current face.</summary>
        public static float TextHeight(string text, float width, int px1080, bool bold = false)
        {
            Content.text = text ?? string.Empty;
            return Style(px1080, bold, Color.white, TextAnchor.UpperLeft, true).CalcHeight(Content, width);
        }

        /// <summary>Width of one line of text in screen pixels, in the current face.</summary>
        public static float TextWidth(string text, int px1080, bool bold = false)
        {
            GUIStyle style = Style(px1080, bold, Color.white, TextAnchor.MiddleLeft, false);
            string missing = MissingGlyphs();
            if (missing != null) return FallbackText.Width(text, style, GlyphFallback(style), missing);
            Content.text = text ?? string.Empty;
            return style.CalcSize(Content).x;
        }

        /// <summary>The face text calls use now (Body unless a <see cref="UseFace"/> scope is open).</summary>
        public static ShellFace Face => _face;

        /// <summary>
        /// Draws shell text in <paramref name="face"/> until the returned scope is disposed:
        /// <c>using (ShellGui.UseFace(ShellFace.Menu)) { ... }</c>. Scopes nest.
        /// </summary>
        public static FaceScope UseFace(ShellFace face) => new FaceScope(face);

        /// <summary>An open <see cref="UseFace"/> scope; disposing it restores the previous face.</summary>
        public readonly struct FaceScope : IDisposable
        {
            private readonly ShellFace _previous;

            internal FaceScope(ShellFace face)
            {
                _previous = _face;
                _face = face;
            }

            /// <summary>Puts the previous face back.</summary>
            public void Dispose() => _face = _previous;
        }

        /// <summary>The theme font of <paramref name="face"/>; null means the Body (Atkinson) handling.</summary>
        private static Font FaceFont(ShellFace face, ShellTheme t)
        {
            switch (face)
            {
                case ShellFace.Menu: return t.MenuFont;
                case ShellFace.Label: return t.LabelFont;
                case ShellFace.Display: return t.DisplayFont;
                default: return null;
            }
        }

        /// <summary>
        /// The characters the current face's font lacks (ui-theme-refresh.md §3), or null when nothing
        /// needs the fallback: the Body and Menu faces (Kind Sans only lacks ▲/▼, which the shell never
        /// draws in it), or a Label or Display face whose font is not set (Atkinson has them all).
        /// </summary>
        private static string MissingGlyphs()
        {
            ShellTheme t = Theme;
            if (_face == ShellFace.Display && t.DisplayFont != null) return FontGlyphs.GameloMissing;
            if (_face == ShellFace.Label && t.LabelFont != null) return FontGlyphs.IdentificationMissing;
            return null;
        }

        /// <summary>The fallback face for missing characters: Kind Sans, else Atkinson, at the same size and colour.</summary>
        private static GUIStyle GlyphFallback(GUIStyle like)
        {
            ShellTheme t = Theme;
            return FallbackText.Style(like, t.MenuFont != null ? t.MenuFont : t.Font);
        }

        /// <summary>The keyboard layout's name for <paramref name="key"/> (AZERTY-safe).</summary>
        public static string KeyName(Key key)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return key.ToString();
            string name = k[key].displayName;
            return string.IsNullOrEmpty(name) ? key.ToString() : name;
        }

        /// <summary>A keycap for footer hints, for example "[Esc]" or "[Left/Right]".</summary>
        public static string KeyCap(params Key[] keys)
        {
            var names = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++) names[i] = KeyName(keys[i]);
            return "[" + string.Join("/", names) + "]";
        }

        /// <summary>
        /// Display string of an action's bindings (<c>InputAction.GetBindingDisplayString</c>), for
        /// example <c>"Player/Inventory"</c>. Returns <paramref name="fallback"/> when missing.
        /// </summary>
        public static string BindingName(InputActionAsset asset, string actionPath, string fallback)
        {
            InputAction action = asset != null ? asset.FindAction(actionPath) : null;
            if (action == null) return fallback;
            string s = action.GetBindingDisplayString();
            return string.IsNullOrEmpty(s) ? fallback : s;
        }

        /// <summary>Draws the footer hint line (28 px, secondary) at the bottom of the safe area.</summary>
        public static void Footer(string text)
        {
            ShellTheme t = Theme;
            Rect safe = SafeRect;
            float h = S(t.FooterPx * 1.5f);
            Text(new Rect(safe.x, safe.yMax - h, safe.width, h), text, t.FooterPx, t.Secondary);
        }
    }

    /// <summary>Row types for <see cref="MenuColumn"/>.</summary>
    public enum ShellRowKind
    {
        /// <summary>Activates on Enter / click.</summary>
        Action,
        /// <summary><c>&lt; value &gt;</c>: Left/Right step, Enter and click step forward.</summary>
        Selector,
        /// <summary>Track + fill + number; Left/Right step, click/drag snaps; Enter and wheel do nothing.</summary>
        Slider,
        /// <summary>Read-only text (optionally label + value).</summary>
        Text,
        /// <summary>Group gap (32 px).</summary>
        Gap,
        /// <summary>Caller-drawn area (swatch, preview).</summary>
        Custom,
    }

    /// <summary>One row description. Filled each frame through <see cref="ShellRows"/>.</summary>
    public sealed class ShellRow
    {
        /// <summary>Row type.</summary>
        public ShellRowKind Kind;
        /// <summary>Caller id returned in <see cref="MenuEvent.Id"/>.</summary>
        public string Id;
        /// <summary>Label text.</summary>
        public string Label;
        /// <summary>Value text (selector value, slider number, action note, list value).</summary>
        public string Value;
        /// <summary>False = drawn dim and skipped by the keyboard.</summary>
        public bool Enabled;
        /// <summary>Draw in the secondary colour.</summary>
        public bool Secondary;
        /// <summary>Draw bold (SemiBold stand-in).</summary>
        public bool Bold;
        /// <summary>Wrap text rows to the column width.</summary>
        public bool Wrap;
        /// <summary>Font size at 1080p; 0 = body size.</summary>
        public int TextPx;
        /// <summary>Height at 1080p; 0 = the default for the kind.</summary>
        public float Height;
        /// <summary>Slider range.</summary>
        public SliderRange Range;
        /// <summary>Slider value.</summary>
        public int SliderValue;
        /// <summary>Draw callback for Custom rows: (rect, highlighted).</summary>
        public Action<Rect, bool> OnDraw;

        /// <summary>True when the row can take focus.</summary>
        public bool Selectable => Enabled && (Kind == ShellRowKind.Action || Kind == ShellRowKind.Selector || Kind == ShellRowKind.Slider);
    }

    /// <summary>A pooled, per-frame list of rows (no per-frame allocation once warm).</summary>
    public sealed class ShellRows
    {
        private readonly List<ShellRow> _rows = new List<ShellRow>();
        private readonly List<bool> _mask = new List<bool>();
        private int _count;

        /// <summary>Number of rows this frame.</summary>
        public int Count => _count;

        /// <summary>Row at <paramref name="index"/>.</summary>
        public ShellRow this[int index] => _rows[index];

        /// <summary>Starts a new frame's list.</summary>
        public void Clear() => _count = 0;

        /// <summary>Adds an action row.</summary>
        public ShellRow Action(string id, string label, bool enabled = true, string value = null)
        {
            ShellRow r = Next(ShellRowKind.Action, id, label);
            r.Enabled = enabled;
            r.Value = value;
            return r;
        }

        /// <summary>Adds a selector row showing <c>&lt; value &gt;</c>.</summary>
        public ShellRow Selector(string id, string label, string value, bool enabled = true)
        {
            ShellRow r = Next(ShellRowKind.Selector, id, label);
            r.Enabled = enabled;
            r.Value = value;
            return r;
        }

        /// <summary>Adds a slider row.</summary>
        public ShellRow Slider(string id, string label, int value, SliderRange range, string valueText)
        {
            ShellRow r = Next(ShellRowKind.Slider, id, label);
            r.SliderValue = value;
            r.Range = range;
            r.Value = valueText;
            return r;
        }

        /// <summary>Adds a read-only text row (label, optional value in the value column).</summary>
        public ShellRow Text(string label, string value = null, int px1080 = 0, bool secondary = false,
            bool bold = false, bool wrap = false, float height1080 = 0f)
        {
            ShellRow r = Next(ShellRowKind.Text, null, label);
            r.Value = value;
            r.TextPx = px1080;
            r.Secondary = secondary;
            r.Bold = bold;
            r.Wrap = wrap;
            r.Height = height1080;
            return r;
        }

        /// <summary>Adds a group gap (default 32 px).</summary>
        public ShellRow Gap(float height1080 = 0f)
        {
            ShellRow r = Next(ShellRowKind.Gap, null, null);
            r.Height = height1080;
            return r;
        }

        /// <summary>Adds a caller-drawn area of <paramref name="height1080"/>.</summary>
        public ShellRow Custom(float height1080, Action<Rect, bool> draw, string id = null)
        {
            ShellRow r = Next(ShellRowKind.Custom, id, null);
            r.Height = height1080;
            r.OnDraw = draw;
            return r;
        }

        /// <summary>Index of the row with <paramref name="id"/>, or −1.</summary>
        public int IndexOf(string id)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_rows[i].Id == id) return i;
            }

            return -1;
        }

        internal List<bool> SelectableMask()
        {
            _mask.Clear();
            for (int i = 0; i < _count; i++) _mask.Add(_rows[i].Selectable);
            return _mask;
        }

        private ShellRow Next(ShellRowKind kind, string id, string label)
        {
            if (_count == _rows.Count) _rows.Add(new ShellRow());
            ShellRow r = _rows[_count++];
            r.Kind = kind;
            r.Id = id;
            r.Label = label;
            r.Value = null;
            r.Enabled = true;
            r.Secondary = false;
            r.Bold = false;
            r.Wrap = false;
            r.TextPx = 0;
            r.Height = 0f;
            r.SliderValue = 0;
            r.Range = default;
            r.OnDraw = null;
            return r;
        }
    }

    /// <summary>How a column shows its focused row.</summary>
    public enum ColumnFocus
    {
        /// <summary>Inverted highlight bar (the column has focus).</summary>
        Active,
        /// <summary>6 px left marker + bold (the other pane has focus).</summary>
        Marker,
        /// <summary>No focus shown.</summary>
        None,
    }

    /// <summary>What happened in a column this frame.</summary>
    public enum MenuEventKind
    {
        /// <summary>Nothing.</summary>
        None,
        /// <summary>An action row was activated (Enter, Space, click).</summary>
        Activated,
        /// <summary>A selector stepped by <see cref="MenuEvent.Delta"/> (wrap it yourself).</summary>
        Changed,
        /// <summary>A slider got <see cref="MenuEvent.Value"/> (already snapped).</summary>
        SliderSet,
        /// <summary>The mouse moved over a row (switch pane focus to this column).</summary>
        Hovered,
        /// <summary>A click on a row that has no action (switch pane focus).</summary>
        Clicked,
    }

    /// <summary>A column event.</summary>
    public struct MenuEvent
    {
        /// <summary>Event type.</summary>
        public MenuEventKind Kind;
        /// <summary>Row id.</summary>
        public string Id;
        /// <summary>Row index.</summary>
        public int Index;
        /// <summary>Selector step (+1 / −1).</summary>
        public int Delta;
        /// <summary>New slider value.</summary>
        public int Value;
    }

    /// <summary>
    /// A vertical menu column (§5.0): full-row hit targets, the inverted highlight bar that
    /// jumps instantly, moves only on real mouse movement, never disappears and wraps; disabled
    /// rows are skipped. Call <see cref="Run"/> once per Repaint.
    /// </summary>
    public sealed class MenuColumn
    {
        private readonly List<Rect> _rects = new List<Rect>();
        private int _dragIndex = -1;
        private Rect _area;

        /// <summary>Focused row index (−1 = first selectable on the next Run).</summary>
        public int Focus { get; set; } = -1;

        /// <summary>Height used by the last Run's rows, in screen pixels.</summary>
        public float ContentHeight { get; private set; }

        /// <summary>Id of the focused row, or null.</summary>
        public string FocusedId(ShellRows rows) => Focus >= 0 && Focus < rows.Count ? rows[Focus].Id : null;

        /// <summary>Moves focus to the row with <paramref name="id"/> if present.</summary>
        public void FocusId(ShellRows rows, string id)
        {
            int i = rows.IndexOf(id);
            if (i >= 0) Focus = i;
        }

        /// <summary>Focus goes back to the first selectable row on the next Run.</summary>
        public void ResetFocus()
        {
            Focus = -1;
            _dragIndex = -1;
        }

        /// <summary>Lays out, handles input (keyboard only when <paramref name="keyboard"/>), and draws the rows.</summary>
        public MenuEvent Run(Rect area, ShellRows rows, ColumnFocus focus, bool keyboard)
        {
            Layout(area, rows);
            List<bool> mask = rows.SelectableMask();
            Focus = MenuNavigation.Valid(Focus, mask);
            int focusBefore = Focus;

            MenuEvent ev = keyboard ? HandleKeys(rows, mask) : default;
            if (ev.Kind == MenuEventKind.None) ev = HandlePointer(rows);
            // Sound pass (sfx-spec §2.1): the one UI-sound hook for every shell column (move, confirm, slider tick).
            WashYourHands.Audio.UiSounds.OnColumn(focusBefore, Focus, ev.Kind, ev.Id, SliderFraction(rows, ev));
            Draw(rows, focus);
            return ev;
        }

        private static float SliderFraction(ShellRows rows, MenuEvent ev)
        {
            if (ev.Kind != MenuEventKind.SliderSet || ev.Index < 0 || ev.Index >= rows.Count) return 0.5f;
            SliderRange range = rows[ev.Index].Range;
            return range.Max > range.Min ? Mathf.Clamp01((ev.Value - range.Min) / (float)(range.Max - range.Min)) : 0.5f;
        }

        private void Layout(Rect area, ShellRows rows)
        {
            ShellTheme t = ShellGui.Theme;
            _area = area;
            _rects.Clear();
            float y = area.y;
            float inset = ShellGui.S(t.TextInset);
            for (int i = 0; i < rows.Count; i++)
            {
                ShellRow r = rows[i];
                float h;
                if (r.Kind == ShellRowKind.Gap) h = ShellGui.S(r.Height > 0f ? r.Height : t.GroupGap);
                else if (r.Kind == ShellRowKind.Text && r.Wrap)
                    h = ShellGui.TextHeight(r.Label, area.width - 2f * inset, r.TextPx > 0 ? r.TextPx : t.BodyPx, r.Bold) + ShellGui.S(12f);
                else if (r.Height > 0f) h = ShellGui.S(r.Height);
                else h = ShellGui.S(r.Kind == ShellRowKind.Text ? t.ListLineHeight : t.RowHeight);
                _rects.Add(new Rect(area.x, Mathf.Round(y), area.width, Mathf.Round(h)));
                y += h;
            }

            ContentHeight = y - area.y;
        }

        private MenuEvent HandleKeys(ShellRows rows, List<bool> mask)
        {
            ShellNav nav = ShellInput.Nav;
            if (!nav.Any) return default;

            if (nav.Up || nav.Down)
            {
                int next = MenuNavigation.Move(Focus, nav.Up ? -1 : 1, mask);
                if (next >= 0) Focus = next;
                ShellInput.ConsumeKeys();
                return default;
            }

            if (Focus < 0) return default;
            ShellRow row = rows[Focus];
            if (nav.Left || nav.Right)
            {
                int dir = nav.Right ? 1 : -1;
                if (row.Kind == ShellRowKind.Selector)
                {
                    ShellInput.ConsumeKeys();
                    return Event(MenuEventKind.Changed, row, dir, 0);
                }

                if (row.Kind == ShellRowKind.Slider)
                {
                    ShellInput.ConsumeKeys();
                    int v = row.Range.StepBy(row.SliderValue, dir);
                    return v != row.SliderValue ? Event(MenuEventKind.SliderSet, row, 0, v) : default;
                }
            }

            if (nav.Confirm)
            {
                if (row.Kind == ShellRowKind.Action)
                {
                    ShellInput.ConsumeKeys();
                    return Event(MenuEventKind.Activated, row, 0, 0);
                }

                if (row.Kind == ShellRowKind.Selector)
                {
                    ShellInput.ConsumeKeys();
                    return Event(MenuEventKind.Changed, row, 1, 0);
                }
            }

            return default;
        }

        private MenuEvent HandlePointer(ShellRows rows)
        {
            ShellPointer p = ShellInput.Pointer;
            if (_dragIndex >= 0)
            {
                if (p.Held && _dragIndex < rows.Count && rows[_dragIndex].Kind == ShellRowKind.Slider)
                {
                    ShellRow dragged = rows[_dragIndex];
                    int v = dragged.Range.FromFraction(TrackFraction(_rects[_dragIndex], p.Position.x));
                    ShellInput.ConsumePointer();
                    return v != dragged.SliderValue ? Event(MenuEventKind.SliderSet, dragged, 0, v) : default;
                }

                _dragIndex = -1;
            }

            int hit = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Selectable && _rects[i].Contains(p.Position))
                {
                    hit = i;
                    break;
                }
            }

            if (hit < 0) return default;
            ShellRow row = rows[hit];
            Rect r = _rects[hit];

            if (p.Pressed)
            {
                Focus = hit;
                ShellInput.ConsumePointer();
                switch (row.Kind)
                {
                    case ShellRowKind.Action:
                        return Event(MenuEventKind.Activated, row, 0, 0);
                    case ShellRowKind.Selector:
                    {
                        float arrow = ShellGui.S(56f);
                        float valueX = r.x + r.width * ShellGui.Theme.ValueSplit;
                        int dir = p.Position.x >= valueX && p.Position.x < valueX + arrow ? -1 : 1;
                        return Event(MenuEventKind.Changed, row, dir, 0);
                    }
                    case ShellRowKind.Slider:
                    {
                        TrackSpan(r, out float x0, out float x1);
                        float grab = ShellGui.S(ShellGui.Theme.KnobSize);
                        if (p.Position.x >= x0 - grab && p.Position.x <= x1 + grab)
                        {
                            _dragIndex = hit;
                            int v = row.Range.FromFraction(TrackFraction(r, p.Position.x));
                            return Event(MenuEventKind.SliderSet, row, 0, v);
                        }

                        return Event(MenuEventKind.Clicked, row, 0, 0);
                    }
                }
            }

            if (p.Moved)
            {
                Focus = hit;
                return Event(MenuEventKind.Hovered, row, 0, 0);
            }

            return default;
        }

        private void Draw(ShellRows rows, ColumnFocus focus)
        {
            ShellTheme t = ShellGui.Theme;
            float inset = ShellGui.S(t.TextInset);
            for (int i = 0; i < rows.Count; i++)
            {
                ShellRow row = rows[i];
                if (row.Kind == ShellRowKind.Gap) continue;
                Rect r = _rects[i];
                bool focused = i == Focus && row.Selectable;
                bool bar = focused && focus == ColumnFocus.Active;
                bool marker = focused && focus == ColumnFocus.Marker;
                Color fg = bar ? t.Background : (row.Enabled && !row.Secondary ? t.Text : t.Secondary);
                int px = row.TextPx > 0 ? row.TextPx : t.BodyPx;
                bool bold = row.Bold || marker;

                if (bar) ShellGui.Fill(r, t.Text);
                if (marker) ShellGui.Fill(new Rect(r.x, r.y, Mathf.Max(1f, Mathf.Round(ShellGui.S(t.PaneMarkerWidth))), r.height), t.Text);

                float valueX = r.x + r.width * t.ValueSplit;
                var labelRect = new Rect(r.x + inset, r.y, r.width - 2f * inset, r.height);
                var valueRect = new Rect(valueX, r.y, r.xMax - inset - valueX, r.height);
                switch (row.Kind)
                {
                    case ShellRowKind.Custom:
                        row.OnDraw?.Invoke(r, bar);
                        break;
                    case ShellRowKind.Text:
                        if (row.Value != null)
                        {
                            ShellGui.Text(new Rect(labelRect.x, r.y, valueX - labelRect.x, r.height), row.Label, px, fg, bold);
                            ShellGui.Text(valueRect, row.Value, px, fg, bold);
                        }
                        else
                        {
                            ShellGui.Text(labelRect, row.Label, px, fg, bold,
                                row.Wrap ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, row.Wrap);
                        }

                        break;
                    case ShellRowKind.Action:
                        ShellGui.Text(labelRect, row.Label, px, fg, bold);
                        if (!string.IsNullOrEmpty(row.Value)) ShellGui.Text(valueRect, row.Value, px, fg, bold);
                        break;
                    case ShellRowKind.Selector:
                        ShellGui.Text(labelRect, row.Label, px, fg, bold);
                        ShellGui.Text(valueRect, "<", px, fg, bold, TextAnchor.MiddleLeft);
                        ShellGui.Text(valueRect, ">", px, fg, bold, TextAnchor.MiddleRight);
                        ShellGui.Text(valueRect, row.Value, px, fg, bold, TextAnchor.MiddleCenter);
                        break;
                    case ShellRowKind.Slider:
                    {
                        ShellGui.Text(labelRect, row.Label, px, fg, bold);
                        float numberW = ShellGui.S(t.SliderNumberWidth);
                        ShellGui.Text(new Rect(r.xMax - inset - numberW, r.y, numberW, r.height), row.Value, px, fg, bold, TextAnchor.MiddleRight);
                        TrackSpan(r, out float x0, out float x1);
                        float th = Mathf.Max(1f, Mathf.Round(ShellGui.S(t.TrackHeight)));
                        float cy = r.y + r.height * 0.5f;
                        float f = row.Range.Fraction(row.SliderValue);
                        Color track = bar ? new Color(t.Background.r, t.Background.g, t.Background.b, 0.35f) : t.Secondary;
                        Color fill = bar ? t.Background : t.Text;
                        ShellGui.Fill(new Rect(x0, cy - th * 0.5f, x1 - x0, th), track);
                        ShellGui.Fill(new Rect(x0, cy - th * 0.5f, (x1 - x0) * f, th), fill);
                        float k = Mathf.Round(ShellGui.S(t.KnobSize));
                        ShellGui.Fill(new Rect(Mathf.Round(x0 + (x1 - x0) * f - k * 0.5f), Mathf.Round(cy - k * 0.5f), k, k), fill);
                        break;
                    }
                }
            }
        }

        private static void TrackSpan(Rect r, out float x0, out float x1)
        {
            ShellTheme t = ShellGui.Theme;
            float inset = ShellGui.S(t.TextInset);
            x0 = r.x + r.width * t.ValueSplit + ShellGui.S(t.KnobSize) * 0.5f;
            x1 = r.xMax - inset - ShellGui.S(t.SliderNumberWidth) - ShellGui.S(t.TextInset);
            if (x1 < x0 + 1f) x1 = x0 + 1f;
        }

        private static float TrackFraction(Rect r, float x)
        {
            TrackSpan(r, out float x0, out float x1);
            return Mathf.Clamp01((x - x0) / (x1 - x0));
        }

        private MenuEvent Event(MenuEventKind kind, ShellRow row, int delta, int value)
        {
            return new MenuEvent { Kind = kind, Id = row.Id, Index = Focus, Delta = delta, Value = value };
        }
    }

    /// <summary>Dialog outcome.</summary>
    public enum DialogResult
    {
        /// <summary>Still open.</summary>
        None,
        /// <summary>Cancel, Revert, Esc/Tab/Backspace, or the countdown ran out.</summary>
        Cancel,
        /// <summary>The action row (Main menu, Quit, Reset, Keep...).</summary>
        Confirm,
    }

    /// <summary>
    /// Modal dialog (§5.1 ConfirmDialog / DisplayKeepDialog): hides the content behind, 720 px
    /// box with a 2 px border, rows Cancel (focused) then the action. The timed form shows a
    /// live countdown and returns Cancel when it reaches 0.
    /// </summary>
    public sealed class ShellDialog
    {
        private readonly MenuColumn _column = new MenuColumn();
        private readonly ShellRows _rows = new ShellRows();
        private string _title;
        private string _body;
        private string _confirm;
        private string _cancel;
        private Func<string> _bodyProvider;
        private Func<int> _secondsLeft;

        /// <summary>True while the dialog is showing.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Opens a confirm dialog. Cancel is focused.</summary>
        public void Open(string title, string body, string confirmLabel, string cancelLabel)
        {
            _title = title;
            _body = body;
            _bodyProvider = null;
            _secondsLeft = null;
            _confirm = confirmLabel;
            _cancel = cancelLabel;
            _column.ResetFocus();
            IsOpen = true;
            ShellInput.Consume();
        }

        /// <summary>
        /// Opens a timed dialog (keep/revert). <paramref name="cancelLabel"/> (Revert) is first and
        /// focused; when <paramref name="secondsLeft"/> reaches 0 the dialog returns Cancel.
        /// </summary>
        public void OpenTimed(string title, Func<string> body, string confirmLabel, string cancelLabel, Func<int> secondsLeft)
        {
            Open(title, null, confirmLabel, cancelLabel);
            _bodyProvider = body;
            _secondsLeft = secondsLeft;
        }

        /// <summary>Closes without a result.</summary>
        public void Close() => IsOpen = false;

        /// <summary>
        /// Draws and handles the dialog. Call from OnGUI; acts only during Repaint. Title and buttons
        /// use the menu face, the body text Atkinson (§5.0: long sentences stay in the most legible face).
        /// </summary>
        public DialogResult Draw()
        {
            using (ShellGui.UseFace(ShellFace.Menu)) return DrawInMenuFace();
        }

        private DialogResult DrawInMenuFace()
        {
            if (!IsOpen || !ShellGui.IsRepaint) return DialogResult.None;
            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            if (_secondsLeft != null && _secondsLeft() <= 0)
            {
                Close();
                return DialogResult.Cancel;
            }

            if (ShellInput.Nav.Back)
            {
                ShellInput.ConsumeKeys();
                Close();
                return DialogResult.Cancel;
            }

            string body = _bodyProvider != null ? _bodyProvider() : _body;
            float w = ShellGui.S(t.DialogWidth);
            float pad = ShellGui.S(t.TextInset);
            float innerW = w - 2f * pad;
            float titleH = ShellGui.TextHeight(_title, innerW, t.ScreenTitlePx, true);
            float bodyH = 0f;
            if (!string.IsNullOrEmpty(body))
            {
                using (ShellGui.UseFace(ShellFace.Body)) bodyH = ShellGui.TextHeight(body, innerW, t.BodyPx) + ShellGui.S(8f);
            }
            float rowsH = ShellGui.S(t.RowHeight) * 2f;
            float h = pad + titleH + ShellGui.S(12f) + bodyH + ShellGui.S(t.GroupGap) + rowsH + pad;
            var box = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round((Screen.height - h) * 0.5f), Mathf.Round(w), Mathf.Round(h));

            ShellGui.Fill(box, t.Background);
            ShellGui.Frame(box, t.BorderWidth, t.Text);
            float y = box.y + pad;
            ShellGui.Text(new Rect(box.x + pad, y, innerW, titleH), _title, t.ScreenTitlePx, t.Text, true, TextAnchor.UpperLeft, true);
            y += titleH + ShellGui.S(12f);
            if (bodyH > 0f)
            {
                using (ShellGui.UseFace(ShellFace.Body))
                    ShellGui.Text(new Rect(box.x + pad, y, innerW, bodyH), body, t.BodyPx, t.Text, false, TextAnchor.UpperLeft, true);
                y += bodyH;
            }

            y += ShellGui.S(t.GroupGap);
            float border = Mathf.Max(1f, Mathf.Round(ShellGui.S(t.BorderWidth)));
            var rowsRect = new Rect(box.x + border, y, box.width - 2f * border, rowsH);

            _rows.Clear();
            _rows.Action("cancel", _cancel);
            _rows.Action("confirm", _confirm);
            MenuEvent ev = _column.Run(rowsRect, _rows, ColumnFocus.Active, true);
            if (ev.Kind == MenuEventKind.Activated)
            {
                Close();
                return ev.Id == "confirm" ? DialogResult.Confirm : DialogResult.Cancel;
            }

            return DialogResult.None;
        }
    }
}
