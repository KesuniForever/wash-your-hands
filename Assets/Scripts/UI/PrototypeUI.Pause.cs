using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Shell;
using WashYourHands.World;

namespace WashYourHands.UI
{
    /// <summary>
    /// The pause screen of a run (UX spec design/ux/main-menu-settings.md §5.1 PauseScreen,
    /// §7.4 decision D6, §7.5): one opaque #111111 screen replaces the old three-press Esc cycle.
    /// Left, the menu column (Resume, Settings, Restart from Night 1, Main menu, Quit; dev builds
    /// add the debug jumps, the editor Pause/Stop Unity); right, the conversation log (Right
    /// enters, Up/Down and the wheel scroll, Left/Esc leave). Opened by Esc or Tab, by focus loss
    /// and, on WebGL, by cursor-lock loss; the freeze itself is <see cref="ShellPause"/>. Drawn
    /// with the shell IMGUI kit (ShellGui): it acts and paints in the Repaint pass only and reads
    /// every key through ShellInput, so the Esc that closes a child never also closes the pause.
    /// Also here: sound captions and the subtitle settings (Settings → Accessibility).
    /// </summary>
    public sealed partial class PrototypeUI
    {
        private const string IdResume = "resume";
        private const string IdSettings = "settings";
        private const string IdRestart = "restart";
        private const string IdMainMenu = "main_menu";
        private const string IdQuit = "quit";
        private const string IdEditorPause = "editor_pause";
        private const string IdEditorStop = "editor_stop";

        // Layout at 1080p (spec §5.1 PauseScreen): menu column x 96, 480 wide; log pane x 640–1824, y 200–966.
        private const float PauseTop = 200f;
        private const float PauseBottom = 966f;
        private const float PauseColumnX = 96f;
        private const float PauseColumnWidth = 480f;
        private const float LogPaneX = 640f;
        private const float LogPaneRight = 1824f;

        /// <summary>Tuning knob: seconds a sound caption stays in the subtitle stack.</summary>
        private const float CaptionSeconds = 2.5f;
        private const int MaxCaptions = 2;

        // A beat after a gap longer than the slowest beat (0.95 s) starts a new run, which is captioned.
        private const float HeartbeatRunGap = 1.5f;

#if UNITY_WEBGL
        /// <summary>Tuning knob: seconds a mouse Resume waits for the browser to relock before the click gate shows.</summary>
        private const float RelockGraceSeconds = 0.5f;
        private bool _lockWatch;
        private double _relockDeadline;
#endif

        private struct Caption
        {
            public string Key;
            public float Until;
        }

        private readonly MenuColumn _pauseColumn = new MenuColumn();
        private readonly ShellRows _pauseRows = new ShellRows();
        private readonly ShellDialog _pauseDialog = new ShellDialog();
        private readonly List<string> _jumpIds = new List<string>();
        private readonly List<Caption> _captions = new List<Caption>();
        private readonly List<string> _subtitleLines = new List<string>();
        private readonly List<string> _logLines = new List<string>();
        private readonly List<float> _logHeights = new List<float>();
        private SettingsScreen _settings;
        private string _pauseConfirm;
        private bool _pauseGate;
        private bool _logFocused;
        private bool _menuChecked;
        private bool _menuInBuild;
        private AudioClip _bellClip;
        private bool _bellSearched;
        private float _lastHeartbeat = -100f;
        private GUIStyle _subtitleLineStyle;

        /// <summary>True when the MainMenu scene is in the build (checked once).</summary>
        private bool MenuSceneInBuild
        {
            get
            {
                if (!_menuChecked)
                {
                    _menuInBuild = SceneFlow.MenuSceneInBuild;
                    _menuChecked = true;
                }

                return _menuInBuild;
            }
        }

        /// <summary>
        /// The end panel offers "Main menu" when its button does not carry the run on (a final
        /// ending, or one that only offers the replay): the run is over, so there is no confirm.
        /// </summary>
        private bool EndOffersMainMenu => MenuSceneInBuild &&
            (string.IsNullOrEmpty(_endContinueKey) || !_endContinueKey.StartsWith("ui.continue", System.StringComparison.Ordinal));

        private float LogLineStep => ShellGui.S(GameSettings.SubtitleSizePx1080 * 1.3f);

        /// <summary>Once per frame from Update: Tab, the WebGL lock watch, and the timer hold after Resume.</summary>
        private void PauseUpdate()
        {
            // Esc and Tab are one key (spec §7.4); Tab is the WebGL safety key. Esc comes from MenuRequested.
            if (!ShellPause.IsPaused && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
                RequestPause(PauseReason.Key);
#if UNITY_WEBGL
            WatchCursorLock();
#endif
            if (ShellPause.ResumeHoldActive)
            {
                // Resume hold (spec §7.4): timed choices and QTEs stay still for 500 ms after Resume.
                float dt = Time.deltaTime;
                _chatTimerStarted += dt;
                _choicesTimerStarted += dt;
                _qteKeyStarted += dt;
                _qteLeadUntil += dt;
            }
        }

        // Alt+Tab, the Win key, a click on another monitor, a hidden browser tab: pause, never auto-resume (spec §6.2).
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && ShellPause.FocusAutoPause) RequestPause(PauseReason.Focus);
        }

#if UNITY_WEBGL
        /// <summary>
        /// WebGL (spec §7.5): the browser releasing the cursor lock while the player has control or
        /// a scripted sequence runs opens pause (lock loss with a panel open is expected). After a
        /// mouse Resume, a relock the browser refuses shows the click-to-resume gate.
        /// </summary>
        private void WatchCursorLock()
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (_relockDeadline > 0d)
            {
                if (locked) _relockDeadline = 0d;
                else if (Time.unscaledTimeAsDouble > _relockDeadline)
                {
                    _relockDeadline = 0d;
                    if (_panel == Panel.None && !ShellPause.IsPaused)
                    {
                        RequestPause(PauseReason.Lock);
                        _pauseGate = ShellPause.IsPaused;
                    }
                }
            }
            else if (_lockWatch && !locked && !_controller.InUiMode && !ShellPause.IsPaused)
            {
                RequestPause(PauseReason.Lock);
            }

            _lockWatch = locked && !_controller.InUiMode;
        }
#endif

        /// <summary>Opens the pause screen, unless already paused, during a scene change, or within the 250 ms debounce.</summary>
        private void RequestPause(PauseReason reason)
        {
            if (ShellPause.IsPaused || SceneFlow.IsTransitioning || ShellPause.InDebounce) return;
            if (!isActiveAndEnabled || _controller == null || _localizer == null) return;
            if (!ShellPause.Open(reason)) return;

            _pauseGate = false;
            _logFocused = false;
            _logScrollToEnd = true;
            _pauseConfirm = null;
            _pauseColumn.ResetFocus();
            _pauseDialog.Close();
            // Pause during hold-to-skip resets the skip (spec §6.2).
            if (_skipProgress > 0f) _skipProgress = 0f;
            if (!_controller.InUiMode) _controller.EnterUiMode();
#if UNITY_WEBGL
            _relockDeadline = 0d;
#endif
            // The press that opened the pause never also acts on it.
            ShellInput.Consume();
        }

        /// <summary>
        /// Resume. On WebGL a keyboard resume cannot relock the cursor (no user gesture), so the
        /// click-to-resume gate shows first, with time still frozen (spec §7.5).
        /// </summary>
        private void ResumeFromPause(bool byMouse)
        {
#if UNITY_WEBGL
            if (!byMouse && _panel == Panel.None)
            {
                _pauseGate = true;
                return;
            }
#endif
            ClosePause();
        }

        /// <summary>Lets the game run again and returns to the panel underneath, or to the game.</summary>
        private void ClosePause()
        {
            _pauseGate = false;
            _logFocused = false;
            _pauseDialog.Close();
            if (!ShellPause.Close()) return;
            // A close-up or the inventory under the pause keeps the cursor free (spec §6.2).
            if (_panel == Panel.None) _controller.ExitUiMode();
#if UNITY_WEBGL
            _relockDeadline = _panel == Panel.None ? Time.unscaledTimeAsDouble + RelockGraceSeconds : 0d;
#endif
            ShellInput.Consume();
        }

        /// <summary>From OnDisable: a scene change, F5 or leaving Play mode never leaves the game frozen.</summary>
        private void ReleasePause()
        {
            _pauseGate = false;
            if (_settings != null && _settings.IsOpen) _settings.Close();
            _pauseDialog.Close();
            ShellPause.Close(false);
        }

        /// <summary>Restart from Night 1 (confirmed): a black fade, then a clean reload of the game scene.</summary>
        private void Restart() => SceneFlow.RestartRun();

        /// <summary>The pause screen, its Settings, its confirm dialog and the WebGL gate. Acts and paints in Repaint only.</summary>
        private void DrawPause()
        {
            if (!ShellGui.IsRepaint) return;
            if (SceneFlow.IsTransitioning)
            {
                // Fades and loads ignore all input (spec §7.3).
                ShellGui.Background();
                return;
            }

            if (_settings != null && _settings.IsOpen)
            {
                _settings.Draw();
                return;
            }

            if (_pauseDialog.IsOpen)
            {
                HandlePauseDialog(_pauseDialog.Draw());
                return;
            }

            if (_pauseGate)
            {
                DrawResumeGate();
                return;
            }

            // Pause title, rows and hint in the menu face (Kind Sans, main-menu-settings.md §5.0);
            // the log pane switches back to Atkinson inside DrawLogPane.
            using (ShellGui.UseFace(ShellFace.Menu)) DrawPauseMenu();
        }

        private void DrawPauseMenu()
        {
            ShellTheme t = ShellGui.Theme;
            ShellGui.Background();
            Rect safe = ShellGui.SafeRect;
            ShellGui.Text(new Rect(safe.x, safe.y, safe.width, ShellGui.S(t.ScreenTitlePx * 1.6f)), _localizer.Get("menu.pause.title"),
                t.ScreenTitlePx, t.Text, true);

            ShellNav nav = ShellInput.Nav;
            bool clicked = ShellInput.Pointer.Pressed;
            bool hasLog = _log.Count > 0;
            if (!hasLog) _logFocused = false;
            if (_logFocused)
            {
                if (nav.Back || nav.Left)
                {
                    ShellInput.ConsumeKeys();
                    _logFocused = false;
                }
                else if (nav.Up || nav.Down)
                {
                    ShellInput.ConsumeKeys();
                    _logScroll.y += (nav.Up ? -1f : 1f) * LogLineStep;
                }
            }
            else if (nav.Back)
            {
                ShellInput.ConsumeKeys();
                // WebGL: the Esc that released the lock can arrive after the lock loss opened pause (spec §6.2).
                if (!ShellPause.InDebounce)
                {
                    ResumeFromPause(false);
                    return;
                }
            }
            else if (nav.Right && hasLog)
            {
                ShellInput.ConsumeKeys();
                _logFocused = true;
            }

            BuildPauseRows();
            var column = new Rect(ShellGui.S(PauseColumnX), ShellGui.S(PauseTop), ShellGui.S(PauseColumnWidth), ShellGui.S(PauseBottom - PauseTop));
            MenuEvent ev = _pauseColumn.Run(column, _pauseRows, _logFocused ? ColumnFocus.Marker : ColumnFocus.Active, !_logFocused);

            var pane = new Rect(ShellGui.S(LogPaneX), ShellGui.S(PauseTop), ShellGui.S(LogPaneRight - LogPaneX), ShellGui.S(PauseBottom - PauseTop));
            ShellPointer pointer = ShellInput.Pointer;
            if (pointer.Pressed && hasLog && pane.Contains(pointer.Position))
            {
                ShellInput.ConsumePointer();
                _logFocused = true;
            }

            DrawLogPane(pane, _logFocused);
            if (!_logFocused)
                ShellGui.Footer(_localizer.Format("menu.pause.hint", ShellGui.KeyCap(Key.Escape), ShellGui.KeyCap(Key.RightArrow)));

            if (ev.Kind == MenuEventKind.Hovered || ev.Kind == MenuEventKind.Clicked) _logFocused = false;
            else if (ev.Kind == MenuEventKind.Activated)
            {
                _logFocused = false;
                OnPauseRow(ev.Id, clicked && !nav.Confirm);
            }
        }

        private void BuildPauseRows()
        {
            ShellTheme t = ShellGui.Theme;
            _pauseRows.Clear();
            _pauseRows.Action(IdResume, _localizer.Get("menu.resume"));
            _pauseRows.Action(IdSettings, _localizer.Get("menu.settings"));
            _pauseRows.Action(IdRestart, _localizer.Get("menu.restart"));
            int main = 3;
            if (MenuSceneInBuild)
            {
                _pauseRows.Action(IdMainMenu, _localizer.Get("menu.main_menu"));
                main++;
            }
#if !UNITY_WEBGL
            _pauseRows.Action(IdQuit, _localizer.Get("menu.quit"));
            main++;
#endif
            int debugRows = Debug.isDebugBuild ? _debugJumps.Count : 0;
#if UNITY_EDITOR
            debugRows += 2;
#endif
            if (debugRows == 0) return;

            // Dev builds (spec §6.1): a divider, then the playtest jumps and the editor's Pause/Stop.
            // Rows squeeze when they would run past the column's bottom (more jumps than planned).
            float room = PauseBottom - PauseTop - main * t.RowHeight - t.GroupGap - t.ListLineHeight;
            float debugRowH = Mathf.Clamp(room / debugRows, 40f, t.RowHeight);
            _pauseRows.Gap();
            _pauseRows.Text(_localizer.Get("menu.debug_divider"), null, t.FooterPx, true);
            while (_jumpIds.Count < _debugJumps.Count) _jumpIds.Add("jump" + _jumpIds.Count);
            if (Debug.isDebugBuild)
            {
                for (int i = 0; i < _debugJumps.Count; i++)
                    _pauseRows.Action(_jumpIds[i], _localizer.Get(_debugJumps[i].key)).Height = debugRowH;
            }
#if UNITY_EDITOR
            _pauseRows.Action(IdEditorPause, _localizer.Get("menu.editor_pause")).Height = debugRowH;
            _pauseRows.Action(IdEditorStop, _localizer.Get("menu.editor_stop")).Height = debugRowH;
#endif
        }

        private void OnPauseRow(string id, bool byMouse)
        {
            switch (id)
            {
                case IdResume:
                    ResumeFromPause(byMouse);
                    return;
                case IdSettings:
                    PauseSettings().Open();
                    return;
                case IdRestart:
                    OpenPauseConfirm(IdRestart, "menu.confirm.restart", "menu.confirm.restart_yes");
                    return;
                case IdMainMenu:
                    OpenPauseConfirm(IdMainMenu, "menu.confirm.main_menu", "menu.confirm.main_menu_yes");
                    return;
                case IdQuit:
                    OpenPauseConfirm(IdQuit, "menu.confirm.quit", "menu.confirm.quit_yes");
                    return;
#if UNITY_EDITOR
                case IdEditorPause:
                    UnityEditor.EditorApplication.isPaused = true;
                    return;
                case IdEditorStop:
                    ShellPause.Close(false);
                    UnityEditor.EditorApplication.isPlaying = false;
                    return;
#endif
            }

            int jump = _jumpIds.IndexOf(id);
            if (jump >= 0 && jump < _debugJumps.Count)
            {
                // A playtest jump: close the pause, then run it (Khelda, 10 Nov 2026).
                ClosePause();
                _debugJumps[jump].action?.Invoke();
            }
        }

        private void OpenPauseConfirm(string id, string titleKey, string confirmKey)
        {
            _pauseConfirm = id;
            _pauseDialog.Open(_localizer.Get(titleKey), _localizer.Get("menu.confirm.lost"), _localizer.Get(confirmKey), _localizer.Get("menu.confirm.cancel"));
        }

        private void HandlePauseDialog(DialogResult result)
        {
            if (result == DialogResult.None) return;
            string id = _pauseConfirm;
            _pauseConfirm = null;
            if (result != DialogResult.Confirm)
            {
                _pauseColumn.FocusId(_pauseRows, id);
                return;
            }

            // The world stays frozen through the fade; SceneFlow unfreezes it before the load.
            switch (id)
            {
                case IdRestart: Restart(); break;
                case IdMainMenu: SceneFlow.ReturnToMenu(); break;
                case IdQuit: SceneFlow.Quit(); break;
            }
        }

        /// <summary>WebGL gate (spec §5.1 ClickToResumeGate): a left click relocks and resumes; Esc or Tab goes back to the pause screen.</summary>
        private void DrawResumeGate()
        {
            ShellTheme t = ShellGui.Theme;
            Color cover = t.Background;
            cover.a = 0.8f;
            ShellGui.Fill(ShellGui.ScreenRect, cover);
            ShellGui.Text(ShellGui.ScreenRect, _localizer.Get("menu.click_to_resume"), t.BodyPx, t.Text, false, TextAnchor.MiddleCenter);
            if (ShellInput.Nav.Back)
            {
                ShellInput.ConsumeKeys();
                _pauseGate = false;
                return;
            }

            if (ShellInput.Pointer.Pressed)
            {
                ShellInput.ConsumePointer();
                ClosePause();
            }
        }

        /// <summary>
        /// The conversation log inside the pause screen (spec §5.1): #181818, a 2 px border when it
        /// has focus, opened scrolled to the newest line, "Nothing has been said yet." when empty.
        /// Lines follow the subtitle size setting.
        /// </summary>
        private void DrawLogPane(Rect pane, bool focused)
        {
            // Log lines are subtitles read back: Atkinson, like the subtitles (§5.0).
            using (ShellGui.UseFace(ShellFace.Body)) DrawLogPaneBody(pane, focused);
        }

        private void DrawLogPaneBody(Rect pane, bool focused)
        {
            ShellTheme t = ShellGui.Theme;
            ShellGui.Fill(pane, t.LogBackground);
            if (focused) ShellGui.Frame(pane, t.BorderWidth, t.Text);
            float pad = ShellGui.S(t.TextInset);
            float headH = ShellGui.S(t.SmallPx * 1.6f);
            ShellGui.Text(new Rect(pane.x + pad, pane.y + ShellGui.S(8f), pane.width - 2f * pad, headH), _localizer.Get("log.title"), t.SmallPx, t.Secondary, true);
            var view = new Rect(pane.x + pad, pane.y + headH + ShellGui.S(16f), pane.width - 2f * pad, pane.height - headH - ShellGui.S(16f) - pad);
            if (_log.Count == 0)
            {
                ShellGui.Text(view, _localizer.Get("menu.log.empty"), t.SmallPx, t.Secondary, false, TextAnchor.UpperLeft, true);
                return;
            }

            _logLines.Clear();
            _logHeights.Clear();
            float total = 0f;
            for (int i = 0; i < _log.Count; i++)
            {
                string line = LogLine(_log[i]);
                float lineH = _logStyle.CalcHeight(new GUIContent(line), view.width) + ShellGui.S(8f);
                _logLines.Add(line);
                _logHeights.Add(lineH);
                total += lineH;
            }

            float maxScroll = Mathf.Max(0f, total - view.height);
            if (_logScrollToEnd)
            {
                _logScroll.y = maxScroll;
                _logScrollToEnd = false;
            }

            // The wheel scrolls the log, 3 lines per notch (spec §7.1).
            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (wheel != 0f) _logScroll.y -= Mathf.Sign(wheel) * 3f * LogLineStep;
            _logScroll.y = Mathf.Clamp(_logScroll.y, 0f, maxScroll);

            GUI.BeginClip(view);
            float y = -_logScroll.y;
            for (int i = 0; i < _logLines.Count; i++)
            {
                if (y + _logHeights[i] >= 0f && y <= view.height)
                    GUI.Label(new Rect(0f, y, view.width, _logHeights[i]), _logLines[i], _logStyle);
                y += _logHeights[i];
            }

            GUI.EndClip();
        }

        private SettingsScreen PauseSettings()
        {
            if (_settings != null) return _settings;
            _settings = new SettingsScreen { SfxPreview = PlaySfxPreview };
            // Back from Settings returns to the pause screen with focus on "Settings" (spec §4).
            _settings.Closed += () => _pauseColumn.FocusId(_pauseRows, IdSettings);
            return _settings;
        }

        /// <summary>The Sound effects slider's preview: the counter bell, on the Sfx bus, heard while paused.</summary>
        private void PlaySfxPreview()
        {
            if (!_bellSearched)
            {
                _bellSearched = true;
                _bellClip = FindBellClip();
            }

            if (_bellClip != null) GameAudio.PlayShellOneShot(_bellClip, AudioBus.Sfx);
        }

        private static AudioClip FindBellClip()
        {
            CounterBell bell = FindAnyObjectByType<CounterBell>();
            if (bell == null) return null;
            // CounterBell (World/, another slice) keeps its clip private: read the serialized field.
            FieldInfo ding = typeof(CounterBell).GetField("_ding", BindingFlags.Instance | BindingFlags.NonPublic);
            return ding != null ? ding.GetValue(bell) as AudioClip : null;
        }

        /// <summary>The phone buzz, with its sound caption.</summary>
        private void PlayPhoneBuzz()
        {
            if (_phoneBuzz == null) return;
            _phoneBuzz.Play();
            SoundCaptions.Raise("caption.phone");
        }

        // A caption shows in the subtitle stack for a moment and is never written to the log.
        private void OnSoundCaption(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _captions.RemoveAll(c => c.Key == key);
            _captions.Add(new Caption { Key = key, Until = Time.time + CaptionSeconds });
            while (_captions.Count > MaxCaptions) _captions.RemoveAt(0);
        }

        // The strings carry their own brackets ("[Phone buzzes]"); captions are italic and dim.
        private string CaptionText(string key) => "<i><color=#d6d2c8>" + _localizer.Get(key) + "</color></i>";

        /// <summary>Subtitle and log line size from Settings (32/40/48 px at 1080p, scaled by height).</summary>
        private void ApplySubtitleSettings(float screenHeight)
        {
            int px = Mathf.Max(1, Mathf.RoundToInt(GameSettings.SubtitleSizePx1080 * screenHeight / 1080f));
            if (_subtitleLineStyle == null)
            {
                _subtitleLineStyle = new GUIStyle(_subtitleStyle);
                _subtitleLineStyle.hover.textColor = _subtitleLineStyle.normal.textColor;
                // Art bible §7: subtitles are screen text (layer 4) in the shell font, so they
                // match the preview in Settings → Accessibility. Null keeps the built-in font.
                // The log pane sits beside the pause menu and repeats those lines: same font.
                if (ShellGui.Theme.Font != null)
                {
                    _subtitleLineStyle.font = ShellGui.Theme.Font;
                    _logStyle.font = ShellGui.Theme.Font;
                }
            }

            _subtitleLineStyle.fontSize = px;
            _logStyle.fontSize = px;
        }
    }
}
