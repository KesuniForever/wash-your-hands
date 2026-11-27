using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>
    /// The photosensitivity warning shown once per launch before anything flashes
    /// (design/ux/main-menu-settings.md §5.1 BootWarning, §3.3, §6.1, §12). A centred 1100 px
    /// column: title, body, then "Reduce VHS and flashing", "Camera shake" and Continue (focused).
    /// Input is ignored for the first 750 ms; Esc, Tab and Backspace do nothing here.
    /// A plain class the front-end host owns, drawn from its OnGUI like <see cref="SettingsScreen"/>.
    /// </summary>
    public sealed class BootWarningScreen
    {
        /// <summary>Column width at 1080p (§5.1: "Column: centred, 1100 px wide").</summary>
        private const float ColumnWidth1080 = 1100f;

        /// <summary>Input lock from the first frame the warning is on screen (§3.3, §6.1).</summary>
        private const float InputLockSeconds = 0.75f;

        private const string IdReduceFlashing = "reduce_flashing";
        private const string IdCameraShake = "camera_shake";
        private const string IdContinue = "continue";

        private readonly MenuColumn _column = new MenuColumn();
        private readonly ShellRows _rows = new ShellRows();
        private bool _lockArmed;
        private bool _focusPending;

        /// <summary>True between <see cref="Open"/> and <see cref="Close"/>.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Opens the warning with focus on Continue. The 750 ms lock starts on the first drawn frame.</summary>
        public void Open()
        {
            GameSettings.EnsureLoaded();
            IsOpen = true;
            _lockArmed = false;
            _focusPending = true;
            _column.ResetFocus();
        }

        /// <summary>Closes the warning (the host calls this once its fade to the menu is done).</summary>
        public void Close() => IsOpen = false;

        /// <summary>
        /// Draws and handles the warning. Call from OnGUI every frame while open. Returns true on the
        /// frame Continue is chosen; the two settings are saved by then. The screen stays open (and
        /// keeps drawing) until the host calls <see cref="Close"/>, so the host can fade over it.
        /// </summary>
        public bool Draw()
        {
            if (!IsOpen || !ShellGui.IsRepaint) return false;

            if (!_lockArmed)
            {
                _lockArmed = true;
                ShellInput.BlockFor(InputLockSeconds);
            }

            // §7.2: Esc, Tab and Backspace do nothing on the boot warning. Swallow them so nothing else acts.
            if (ShellInput.Nav.Back) ShellInput.ConsumeKeys();

            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            float colW = Mathf.Round(ShellGui.S(ColumnWidth1080));
            float left = Mathf.Round((Screen.width - colW) * 0.5f);
            float inset = ShellGui.S(t.TextInset);
            float textW = colW - 2f * inset;
            float gap = ShellGui.S(t.GroupGap);
            float titleH = ShellGui.S(t.RowHeight);
            string body = ShellText.Get("boot.warning.body");
            float bodyH = ShellGui.TextHeight(body, textW, t.BodyPx);

            BuildRows();
            float rowsH = 3f * ShellGui.S(t.RowHeight);
            float total = titleH + gap + bodyH + gap + rowsH;
            Rect safe = ShellGui.SafeRect;
            float top = Mathf.Round(Mathf.Max(safe.y, (Screen.height - total) * 0.5f));

            ShellGui.Text(new Rect(left + inset, top, textW, titleH), ShellText.Get("boot.warning.title"),
                t.ScreenTitlePx, t.Text, true);
            float bodyTop = top + titleH + gap;
            ShellGui.Text(new Rect(left + inset, bodyTop, textW, bodyH), body, t.BodyPx, t.Text, false,
                TextAnchor.UpperLeft, true);

            if (_focusPending)
            {
                _focusPending = false;
                _column.FocusId(_rows, IdContinue);
            }

            MenuEvent e = _column.Run(new Rect(left, Mathf.Round(bodyTop + bodyH + gap), colW, rowsH), _rows,
                ColumnFocus.Active, true);
            return Handle(e);
        }

        private void BuildRows()
        {
            _rows.Clear();
            _rows.Selector(IdReduceFlashing, ShellText.Get("settings.access.reduce_flashing"),
                ShellText.Get(GameSettings.ReduceFlashing ? "settings.on" : "settings.off"));
            _rows.Selector(IdCameraShake, ShellText.Get("settings.access.camera_shake"), ShakeName(GameSettings.CameraShake));
            _rows.Action(IdContinue, ShellText.Get("boot.continue"));
        }

        private static bool Handle(MenuEvent e)
        {
            switch (e.Kind)
            {
                case MenuEventKind.Changed when e.Id == IdReduceFlashing:
                    GameSettings.ReduceFlashing = !GameSettings.ReduceFlashing;
                    return false;
                case MenuEventKind.Changed when e.Id == IdCameraShake:
                    GameSettings.CameraShake = (CameraShakeMode)SettingsMath.Cycle((int)GameSettings.CameraShake, e.Delta, 3);
                    return false;
                case MenuEventKind.Activated when e.Id == IdContinue:
                    GameSettings.Save();
                    SceneFlow.BootAcknowledged = true;
                    ShellInput.Consume();
                    return true;
                default:
                    return false;
            }
        }

        private static string ShakeName(CameraShakeMode m)
        {
            switch (m)
            {
                case CameraShakeMode.Reduced: return ShellText.Get("settings.access.shake.reduced");
                case CameraShakeMode.Off: return ShellText.Get("settings.access.shake.off");
                default: return ShellText.Get("settings.access.shake.on");
            }
        }
    }
}
