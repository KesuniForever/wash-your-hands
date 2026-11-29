using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WashYourHands.Shell
{
    /// <summary>
    /// The Settings screen (design/ux/main-menu-settings.md §5.1, §5.5): categories on the left
    /// (Display, Audio, Controls, Accessibility, Back), options on the right. A plain class any
    /// host owns: the main menu and the pause screen call <see cref="Open"/>, then
    /// <see cref="Draw"/> from OnGUI until <see cref="Closed"/> fires. All changes go through
    /// <see cref="GameSettings"/>; leaving saves and drops a pending display change.
    /// </summary>
    public sealed class SettingsScreen
    {
        private enum Pane { Categories, Options }
        private enum DialogKind { None, Reset, Keep }

        private const string IdDisplay = "display";
        private const string IdAudio = "audio";
        private const string IdControls = "controls";
        private const string IdAccessibility = "accessibility";
        private const string IdBack = "back";

        private readonly MenuColumn _categories = new MenuColumn();
        private readonly MenuColumn _options = new MenuColumn();
        private readonly ShellRows _categoryRows = new ShellRows();
        private readonly ShellRows _optionRows = new ShellRows();
        private readonly ShellDialog _dialog = new ShellDialog();
        private readonly string[] _keyLabels = new string[8];
        private readonly string[] _keyValues = new string[8];
        private readonly Action<Rect, bool> _drawSwatch;
        private readonly Func<string> _keepBody;
        private readonly Func<int> _keepSeconds;

        private Pane _pane;
        private SettingsCategory _category;
        private DialogKind _dialogKind;
        private SettingsCategory _resetCategory;
        private List<ScreenSize> _resolutions = new List<ScreenSize>();
        private double _lastSfxPreview = double.NegativeInfinity;
        private bool _failedNotice;

        /// <summary>Creates the screen (closed).</summary>
        public SettingsScreen()
        {
            _drawSwatch = DrawSwatch;
            _keepBody = () => ShellText.Format("settings.display.keep.countdown", GameSettings.KeepSecondsLeft);
            _keepSeconds = () => GameSettings.KeepSecondsLeft;
        }

        /// <summary>True between <see cref="Open"/> and leaving.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>Raised once when the player leaves Settings (Esc from the categories, or Back).</summary>
        public event Action Closed;

        /// <summary>
        /// Played when the Sound effects slider changes (at most once per 300 ms). The host points
        /// it at the counter bell; the sound must use <c>ignoreListenerPause</c>, for example
        /// <c>() =&gt; GameAudio.PlayShellOneShot(bellClip, AudioBus.Sfx)</c>.
        /// </summary>
        public Action SfxPreview { get; set; }

        /// <summary>Opens on Display with focus on its first row (§5.1).</summary>
        public void Open()
        {
            GameSettings.EnsureLoaded();
            IsOpen = true;
            _pane = Pane.Options;
            _category = SettingsCategory.Display;
            _categories.Focus = 0;
            _options.ResetFocus();
            _dialog.Close();
            _dialogKind = DialogKind.None;
            _failedNotice = false;
            GameSettings.DiscardPendingDisplay();
            RefreshResolutions();
            BuildKeyList();
            GameSettings.DisplayFailed -= OnDisplayFailed;
            GameSettings.DisplayFailed += OnDisplayFailed;
            ShellInput.Consume();
        }

        /// <summary>Leaves Settings: drops a pending display change, saves, raises <see cref="Closed"/>.</summary>
        public void Close()
        {
            if (!IsOpen) return;
            if (GameSettings.DisplayState != DisplayApplyState.Idle) GameSettings.RevertDisplay();
            GameSettings.DiscardPendingDisplay();
            GameSettings.Save();
            GameSettings.DisplayFailed -= OnDisplayFailed;
            _dialog.Close();
            _dialogKind = DialogKind.None;
            IsOpen = false;
            ShellInput.Consume();
            Closed?.Invoke();
        }

        /// <summary>
        /// Draws and handles the screen. Call from the host's OnGUI every frame while open. Menu face
        /// (Kind Sans, §5.0) except the subtitle preview, which shows the real subtitle face.
        /// </summary>
        public void Draw()
        {
            if (!IsOpen || !ShellGui.IsRepaint) return;
            using (ShellGui.UseFace(ShellFace.Menu)) DrawInMenuFace();
        }

        private void DrawInMenuFace()
        {
            SyncKeepDialog();
            if (_dialog.IsOpen)
            {
                HandleDialog(_dialog.Draw());
                return;
            }

            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();

            ShellNav nav = ShellInput.Nav;
            if (nav.Any || ShellInput.Pointer.Pressed) _failedNotice = false;
            if (nav.Back)
            {
                ShellInput.ConsumeKeys();
                if (_pane == Pane.Options)
                {
                    _pane = Pane.Categories;
                }
                else
                {
                    Close();
                    return;
                }
            }
            else if (_pane == Pane.Categories && nav.Right && _categories.FocusedId(_categoryRows) != IdBack)
            {
                ShellInput.ConsumeKeys();
                _pane = Pane.Options;
                _options.ResetFocus();
            }

            float blockW = ShellGui.S(t.SettingsCategoryWidth + t.SettingsPaneGap + t.SettingsOptionsWidth);
            float left = Mathf.Round((Screen.width - blockW) * 0.5f);
            Rect safe = ShellGui.SafeRect;
            ShellGui.Text(new Rect(left, safe.y, blockW, ShellGui.S(t.RowHeight)), ShellText.Get("settings.title"),
                t.ScreenTitlePx, t.Text, true);
            float top = safe.y + ShellGui.S(t.RowHeight * 2f);
            float footerTop = safe.yMax - ShellGui.S(t.FooterPx * 1.5f);
            float bottom = footerTop - ShellGui.S(t.GroupGap);
            var catRect = new Rect(left, top, ShellGui.S(t.SettingsCategoryWidth), bottom - top);
            var optRect = new Rect(left + ShellGui.S(t.SettingsCategoryWidth + t.SettingsPaneGap), top,
                ShellGui.S(t.SettingsOptionsWidth), bottom - top);

            BuildCategoryRows();
            MenuEvent ce = _categories.Run(catRect, _categoryRows,
                _pane == Pane.Categories ? ColumnFocus.Active : ColumnFocus.Marker, _pane == Pane.Categories);
            if (!IsOpen) return;
            HandleCategoryEvent(ce);
            if (!IsOpen) return;
            FollowCategoryFocus();

            BuildOptionRows();
            MenuEvent oe = _options.Run(optRect, _optionRows,
                _pane == Pane.Options ? ColumnFocus.Active : ColumnFocus.Marker, _pane == Pane.Options);
            HandleOptionEvent(oe);

            string focusedOption = _options.FocusedId(_optionRows);
            if (_category == SettingsCategory.Accessibility && _pane == Pane.Options &&
                (focusedOption == "subtitle_size" || focusedOption == "subtitle_opacity"))
            {
                DrawSubtitlePreview(optRect, optRect.y + _options.ContentHeight + ShellGui.S(t.GroupGap));
            }

            if (_failedNotice)
            {
                float h = ShellGui.S(t.BodyPx * 1.5f);
                ShellGui.Text(new Rect(left, bottom - h, blockW, h), ShellText.Get("settings.display.failed"), t.BodyPx, t.Text);
            }

            ShellGui.Footer(ShellText.Format("settings.hint",
                ShellGui.KeyCap(Key.Escape), ShellGui.KeyCap(Key.LeftArrow, Key.RightArrow), ShellGui.KeyCap(Key.Enter)));
        }

        // ------------------------------------------------------------------ categories

        private void BuildCategoryRows()
        {
            _categoryRows.Clear();
            _categoryRows.Action(IdDisplay, ShellText.Get("settings.cat.display"));
            _categoryRows.Action(IdAudio, ShellText.Get("settings.cat.audio"));
            _categoryRows.Action(IdControls, ShellText.Get("settings.cat.controls"));
            _categoryRows.Action(IdAccessibility, ShellText.Get("settings.cat.accessibility"));
            _categoryRows.Gap();
            _categoryRows.Action(IdBack, ShellText.Get("settings.back"));
        }

        private void HandleCategoryEvent(MenuEvent e)
        {
            switch (e.Kind)
            {
                case MenuEventKind.Hovered:
                case MenuEventKind.Clicked:
                    _pane = Pane.Categories;
                    break;
                case MenuEventKind.Activated:
                    if (e.Id == IdBack)
                    {
                        Close();
                        return;
                    }

                    _category = CategoryFromId(e.Id, _category);
                    _pane = Pane.Options;
                    _options.ResetFocus();
                    break;
            }
        }

        private void FollowCategoryFocus()
        {
            string id = _categories.FocusedId(_categoryRows);
            if (id == null || id == IdBack) return;
            SettingsCategory c = CategoryFromId(id, _category);
            if (c == _category) return;
            _category = c;
            _options.ResetFocus();
        }

        private static SettingsCategory CategoryFromId(string id, SettingsCategory fallback)
        {
            switch (id)
            {
                case IdDisplay: return SettingsCategory.Display;
                case IdAudio: return SettingsCategory.Audio;
                case IdControls: return SettingsCategory.Controls;
                case IdAccessibility: return SettingsCategory.Accessibility;
                default: return fallback;
            }
        }

        private static string CategoryLabel(SettingsCategory c)
        {
            switch (c)
            {
                case SettingsCategory.Audio: return ShellText.Get("settings.cat.audio");
                case SettingsCategory.Controls: return ShellText.Get("settings.cat.controls");
                case SettingsCategory.Accessibility: return ShellText.Get("settings.cat.accessibility");
                default: return ShellText.Get("settings.cat.display");
            }
        }

        // ------------------------------------------------------------------ options

        private void BuildOptionRows()
        {
            ShellTheme t = ShellGui.Theme;
            SettingsDefaults d = GameSettings.Defaults;
            ShellRows rows = _optionRows;
            rows.Clear();
            switch (_category)
            {
                case SettingsCategory.Display:
                {
#if !UNITY_WEBGL
                    WindowModeOption pm = GameSettings.PendingWindowMode;
                    ScreenSize pr = GameSettings.PendingResolution;
                    rows.Selector("window_mode", ShellText.Get("settings.display.window_mode"),
                        ModeName(pm) + (pm != GameSettings.WindowMode ? " *" : string.Empty));
                    rows.Selector("resolution", ShellText.Get("settings.display.resolution"),
                        ShellText.Format("settings.display.resolution_value", pr.Width, pr.Height) +
                        (pr != GameSettings.Resolution ? " *" : string.Empty));
                    bool pending = GameSettings.HasPendingDisplay;
                    rows.Action("apply", ShellText.Get("settings.display.apply"), pending,
                        pending ? null : ShellText.Get("settings.display.no_changes"));
                    rows.Selector("vsync", ShellText.Get("settings.display.vsync"), OnOff(GameSettings.VSync));
#endif
                    int b = GameSettings.Brightness;
                    rows.Slider("brightness", ShellText.Get("settings.display.brightness"), b, d.BrightnessRange, b.ToString());
                    rows.Custom(t.SwatchSize + 40f, _drawSwatch);
#if UNITY_WEBGL
                    rows.Text(ShellText.Get("settings.display.webgl_fullscreen"), secondary: true, wrap: true);
#endif
                    break;
                }
                case SettingsCategory.Audio:
                    VolumeRow(rows, "master", "settings.audio.master", GameSettings.MasterVolume, d);
                    VolumeRow(rows, "music", "settings.audio.music", GameSettings.MusicVolume, d);
                    VolumeRow(rows, "sfx", "settings.audio.sfx", GameSettings.SfxVolume, d);
                    VolumeRow(rows, "voice", "settings.audio.voice", GameSettings.VoiceVolume, d);
                    VolumeRow(rows, "ambience", "settings.audio.ambience", GameSettings.AmbienceVolume, d);
                    break;
                case SettingsCategory.Controls:
                {
                    int s = GameSettings.MouseSensitivity;
                    rows.Slider("sensitivity", ShellText.Get("settings.controls.sensitivity"), s, d.SensitivityRange, s.ToString());
                    rows.Selector("invert_y", ShellText.Get("settings.controls.invert_y"), OnOff(GameSettings.InvertY));
                    rows.Gap();
                    rows.Text(ShellText.Get("settings.controls.list_title"), px1080: t.SmallPx, bold: true);
                    for (int i = 0; i < _keyLabels.Length; i++) rows.Text(_keyLabels[i], _keyValues[i], t.SmallPx);
                    rows.Text(ShellText.Get("settings.controls.note"), px1080: t.SmallPx, secondary: true);
                    break;
                }
                case SettingsCategory.Accessibility:
                {
                    rows.Selector("subtitle_size", ShellText.Get("settings.access.subtitle_size"), SizeName(GameSettings.SubtitleSize));
                    int o = GameSettings.SubtitleOpacity;
                    rows.Slider("subtitle_opacity", ShellText.Get("settings.access.subtitle_opacity"), o, d.SubtitleOpacityRange,
                        ShellText.Format("settings.value.percent", o));
                    rows.Selector("reduce_flashing", ShellText.Get("settings.access.reduce_flashing"), OnOff(GameSettings.ReduceFlashing));
                    rows.Selector("camera_shake", ShellText.Get("settings.access.camera_shake"), ShakeName(GameSettings.CameraShake));
                    rows.Selector("captions", ShellText.Get("settings.access.captions"), OnOff(GameSettings.SoundCaptions));
                    break;
                }
            }

            rows.Gap();
            rows.Action("reset", ShellText.Get("settings.reset"));
        }

        private static void VolumeRow(ShellRows rows, string id, string labelKey, int value, SettingsDefaults d)
        {
            string text = SettingsMath.IsOff(value) ? ShellText.Get("settings.off") : ShellText.Format("settings.value.percent", value);
            rows.Slider(id, ShellText.Get(labelKey), value, d.VolumeRange, text);
        }

        private void HandleOptionEvent(MenuEvent e)
        {
            if (e.Kind == MenuEventKind.Hovered || e.Kind == MenuEventKind.Clicked)
            {
                _pane = Pane.Options;
                return;
            }

            if (e.Kind == MenuEventKind.None) return;
            _pane = Pane.Options;
            switch (e.Id)
            {
                case "window_mode":
                    GameSettings.PendingWindowMode = (WindowModeOption)SettingsMath.Cycle((int)GameSettings.PendingWindowMode, e.Delta, 3);
                    RefreshResolutions();
                    break;
                case "resolution":
                {
                    int i = Mathf.Max(0, ResolutionList.IndexOf(_resolutions, GameSettings.PendingResolution));
                    if (_resolutions.Count > 0)
                        GameSettings.PendingResolution = _resolutions[SettingsMath.Cycle(i, e.Delta, _resolutions.Count)];
                    break;
                }
                case "apply":
                    GameSettings.ApplyPendingDisplay();
                    break;
                case "vsync":
                    GameSettings.VSync = !GameSettings.VSync;
                    break;
                case "brightness":
                    GameSettings.Brightness = e.Value;
                    break;
                case "master":
                    GameSettings.MasterVolume = e.Value;
                    break;
                case "music":
                    GameSettings.MusicVolume = e.Value;
                    break;
                case "sfx":
                    GameSettings.SfxVolume = e.Value;
                    PreviewSfx();
                    break;
                case "voice":
                    GameSettings.VoiceVolume = e.Value;
                    break;
                case "ambience":
                    GameSettings.AmbienceVolume = e.Value;
                    break;
                case "sensitivity":
                    GameSettings.MouseSensitivity = e.Value;
                    break;
                case "invert_y":
                    GameSettings.InvertY = !GameSettings.InvertY;
                    break;
                case "subtitle_size":
                    GameSettings.SubtitleSize = (SubtitleSize)SettingsMath.Cycle((int)GameSettings.SubtitleSize, e.Delta, 3);
                    break;
                case "subtitle_opacity":
                    GameSettings.SubtitleOpacity = e.Value;
                    break;
                case "reduce_flashing":
                    GameSettings.ReduceFlashing = !GameSettings.ReduceFlashing;
                    break;
                case "camera_shake":
                    GameSettings.CameraShake = (CameraShakeMode)SettingsMath.Cycle((int)GameSettings.CameraShake, e.Delta, 3);
                    break;
                case "captions":
                    GameSettings.SoundCaptions = !GameSettings.SoundCaptions;
                    break;
                case "reset":
                    if (e.Kind != MenuEventKind.Activated) break;
                    _resetCategory = _category;
                    _dialogKind = DialogKind.Reset;
                    _dialog.Open(ShellText.Format("settings.confirm.reset", CategoryLabel(_category)), null,
                        ShellText.Get("settings.confirm.reset_yes"), ShellText.Get("menu.confirm.cancel"));
                    break;
            }
        }

        private void PreviewSfx()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - _lastSfxPreview < GameSettings.Defaults.SfxPreviewInterval) return;
            _lastSfxPreview = now;
            SfxPreview?.Invoke();
        }

        // ------------------------------------------------------------------ dialogs

        private void SyncKeepDialog()
        {
            bool awaiting = GameSettings.DisplayState == DisplayApplyState.AwaitingConfirm;
            if (awaiting && _dialogKind != DialogKind.Keep)
            {
                _dialogKind = DialogKind.Keep;
                _dialog.OpenTimed(ShellText.Get("settings.display.keep.title"), _keepBody,
                    ShellText.Get("settings.display.keep.yes"), ShellText.Get("settings.display.keep.no"), _keepSeconds);
            }
            else if (!awaiting && _dialogKind == DialogKind.Keep)
            {
                _dialog.Close();
                _dialogKind = DialogKind.None;
                RefreshResolutions();
            }
        }

        private void HandleDialog(DialogResult result)
        {
            if (result == DialogResult.None) return;
            DialogKind kind = _dialogKind;
            _dialogKind = DialogKind.None;
            if (kind == DialogKind.Keep)
            {
                if (result == DialogResult.Confirm) GameSettings.ConfirmDisplay();
                else GameSettings.RevertDisplay();
                RefreshResolutions();
            }
            else if (kind == DialogKind.Reset && result == DialogResult.Confirm)
            {
                GameSettings.ResetCategory(_resetCategory);
                RefreshResolutions();
            }
        }

        private void OnDisplayFailed() => _failedNotice = true;

        // ------------------------------------------------------------------ drawing helpers

        private void DrawSwatch(Rect r, bool highlighted)
        {
            ShellTheme t = ShellGui.Theme;
            SettingsDefaults d = GameSettings.Defaults;
            float inset = ShellGui.S(t.TextInset);
            float sq = Mathf.Round(ShellGui.S(t.SwatchSize));
            float pad = Mathf.Round(ShellGui.S(8f));
            float y = r.y + Mathf.Round((r.height - sq - 2f * pad) * 0.5f);
            var back = new Rect(r.x + inset, y, 3f * sq + 4f * pad, sq + 2f * pad);
            ShellGui.Fill(back, Color.black);
            float ev = GameSettings.BrightnessEv;
            Vector3 levels = d.SwatchLevels;
            for (int i = 0; i < 3; i++)
            {
                float v = SettingsMath.SwatchLevel(levels[i], ev) / 255f;
                ShellGui.Fill(new Rect(back.x + pad + i * (sq + pad), back.y + pad, sq, sq), new Color(v, v, v, 1f));
            }

            float textX = back.xMax + inset;
            ShellGui.Text(new Rect(textX, r.y, r.xMax - inset - textX, r.height), ShellText.Get("settings.display.brightness_hint"),
                t.BodyPx, t.Text, false, TextAnchor.MiddleLeft, true);
        }

        private static void DrawSubtitlePreview(Rect pane, float y)
        {
            // In-game subtitles stay Atkinson (§5.0), so the preview does too.
            using (ShellGui.UseFace(ShellFace.Body)) DrawSubtitlePreviewBox(pane, y);
        }

        private static void DrawSubtitlePreviewBox(Rect pane, float y)
        {
            ShellTheme t = ShellGui.Theme;
            int px = GameSettings.SubtitleSizePx1080;
            string text = ShellText.Get("settings.access.subtitle_preview");
            float padX = ShellGui.S(24f);
            float padY = ShellGui.S(12f);
            float w = Mathf.Min(pane.width, ShellGui.TextWidth(text, px) + 2f * padX);
            float h = ShellGui.FontPx(px) * 1.3f + 2f * padY;
            var box = new Rect(Mathf.Round(pane.x + (pane.width - w) * 0.5f), Mathf.Round(y), Mathf.Round(w), Mathf.Round(h));
            Color c = t.SubtitleBox;
            c.a = GameSettings.SubtitleBoxOpacity;
            ShellGui.Fill(box, c);
            ShellGui.Text(box, text, px, t.Text, false, TextAnchor.MiddleCenter);
        }

        private void RefreshResolutions()
        {
#if !UNITY_WEBGL
            _resolutions = GameSettings.ResolutionOptions(GameSettings.PendingWindowMode);
#endif
        }

        private void BuildKeyList()
        {
            InputActionAsset a = ShellConfig.Instance != null ? ShellConfig.Instance.Controls : null;
            string leftClick = ShellText.Get("settings.controls.key.left_click");
            _keyLabels[0] = ShellText.Get("settings.controls.move");
            _keyValues[0] = ShellGui.BindingName(a, "Player/Move", _keyLabels[0]);
            _keyLabels[1] = ShellText.Get("settings.controls.look");
            _keyValues[1] = ShellText.Get("settings.controls.key.mouse");
            _keyLabels[2] = ShellText.Get("settings.controls.interact");
            _keyValues[2] = leftClick;
            _keyLabels[3] = ShellText.Get("settings.controls.sprint");
            _keyValues[3] = ShellText.Format("settings.controls.key.hold", ShellGui.BindingName(a, "Player/Sprint", _keyLabels[3]));
            _keyLabels[4] = ShellText.Get("settings.controls.inventory");
            _keyValues[4] = ShellGui.BindingName(a, "Player/Inventory", _keyLabels[4]);
            _keyLabels[5] = ShellText.Get("settings.controls.menu");
            _keyValues[5] = ShellText.Format("settings.controls.key.or",
                ShellGui.BindingName(a, "Player/Pause", ShellGui.KeyName(Key.Escape)), ShellGui.KeyName(Key.Tab));
            _keyLabels[6] = ShellText.Get("settings.controls.qte");
            // QTE keys are not in WYH_Controls yet (the directors read Q and E directly), so the layout names are used.
            _keyValues[6] = string.Join(", ", ShellGui.KeyName(Key.Q), ShellGui.KeyName(Key.E), leftClick);
            _keyLabels[7] = ShellText.Get("settings.controls.close_up");
            _keyValues[7] = ShellText.Get("settings.controls.key.click_outside");
        }

        private static string OnOff(bool on) => ShellText.Get(on ? "settings.on" : "settings.off");

        private static string ModeName(WindowModeOption m)
        {
            switch (m)
            {
                case WindowModeOption.Fullscreen: return ShellText.Get("settings.display.mode.fullscreen");
                case WindowModeOption.Windowed: return ShellText.Get("settings.display.mode.windowed");
                default: return ShellText.Get("settings.display.mode.borderless");
            }
        }

        private static string SizeName(SubtitleSize s)
        {
            switch (s)
            {
                case SubtitleSize.Small: return ShellText.Get("settings.access.size.s");
                case SubtitleSize.Large: return ShellText.Get("settings.access.size.l");
                default: return ShellText.Get("settings.access.size.m");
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
