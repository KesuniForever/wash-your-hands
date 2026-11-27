using System;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.World;

namespace WashYourHands.Shell
{
    /// <summary>Where a display Apply is in its keep/revert cycle.</summary>
    public enum DisplayApplyState
    {
        /// <summary>Nothing in flight.</summary>
        Idle,
        /// <summary>Applied; waiting the verify frames before checking the real size.</summary>
        Verifying,
        /// <summary>The new mode works; the keep/revert countdown is running.</summary>
        AwaitingConfirm,
    }

    /// <summary>
    /// The settings service (design/ux/main-menu-settings.md §5.5, §8, §9). Loads from
    /// PlayerPrefs (<c>wyh.settings.*</c>) and applies before the first scene loads, applies
    /// every change live, and exposes read-only values the game reads. The UI never writes to
    /// Screen or audio directly; it calls the setters here.
    /// </summary>
    public static class GameSettings
    {
        /// <summary>PlayerPrefs key prefix.</summary>
        public const string KeyPrefix = "wyh.settings.";

        /// <summary>Setting keys (PlayerPrefs suffixes and the <see cref="Changed"/> payload).</summary>
        public static class Keys
        {
            /// <summary>Window mode, or the whole display block (mode + resolution) in <see cref="Changed"/>.</summary>
            public const string Display = "display";
            /// <summary>Window mode.</summary>
            public const string WindowMode = "window_mode";
            /// <summary>Resolution width.</summary>
            public const string ResolutionWidth = "resolution_w";
            /// <summary>Resolution height.</summary>
            public const string ResolutionHeight = "resolution_h";
            /// <summary>VSync.</summary>
            public const string VSync = "vsync";
            /// <summary>Brightness.</summary>
            public const string Brightness = "brightness";
            /// <summary>Master volume.</summary>
            public const string MasterVolume = "volume_master";
            /// <summary>Music volume.</summary>
            public const string MusicVolume = "volume_music";
            /// <summary>Sound effects volume.</summary>
            public const string SfxVolume = "volume_sfx";
            /// <summary>Voice volume.</summary>
            public const string VoiceVolume = "volume_voice";
            /// <summary>Ambience volume.</summary>
            public const string AmbienceVolume = "volume_ambience";
            /// <summary>Mouse sensitivity.</summary>
            public const string MouseSensitivity = "mouse_sensitivity";
            /// <summary>Invert mouse Y.</summary>
            public const string InvertY = "invert_y";
            /// <summary>Subtitle size.</summary>
            public const string SubtitleSize = "subtitle_size";
            /// <summary>Subtitle box opacity.</summary>
            public const string SubtitleOpacity = "subtitle_opacity";
            /// <summary>Reduce VHS and flashing.</summary>
            public const string ReduceFlashing = "reduce_flashing";
            /// <summary>Camera shake.</summary>
            public const string CameraShake = "camera_shake";
            /// <summary>Sound captions.</summary>
            public const string SoundCaptions = "sound_captions";
        }

        private static SettingsDefaults _d;
        private static bool _loaded;

        private static WindowModeOption _mode, _pendingMode, _prevMode;
        private static ScreenSize _res, _pendingRes, _prevRes;
        private static DisplayApplyState _state;
        private static int _verifyFrame;
        private static double _keepDeadline;

        private static bool _vsync, _invertY, _reduceFlashing, _captions;
        private static int _brightness, _master, _music, _sfx, _voice, _ambience, _sensitivity, _subOpacity;
        private static SubtitleSize _subSize;
        private static CameraShakeMode _shake;

        /// <summary>Raised with a <see cref="Keys"/> value after a setting changes (and after a display apply, confirm or revert, with <see cref="Keys.Display"/>).</summary>
        public static event Action<string> Changed;

        /// <summary>Raised when an applied display mode did not take; the previous mode is already back.</summary>
        public static event Action DisplayFailed;

        /// <summary>The defaults asset (a code-default instance if the asset is missing).</summary>
        public static SettingsDefaults Defaults
        {
            get
            {
                EnsureLoaded();
                return _d;
            }
        }

        /// <summary>True on WebGL, where the Display category only has Brightness.</summary>
        public static bool IsWebGL =>
#if UNITY_WEBGL
            true;
#else
            false;
#endif

        // ---------------------------------------------------------------- read-only values for the game

        /// <summary>Global camera shake multiplier: On 1, Reduced 0.4, Off 0. Every shake source multiplies by this.</summary>
        public static float CameraShakeMultiplier => SettingsMath.CameraShakeMultiplier(CameraShake, Defaults.ReducedShakeMultiplier);

        /// <summary>Subtitle (and log) text size in px at 1080p: 32 / 40 / 48. Multiply by Screen.height / 1080.</summary>
        public static int SubtitleSizePx1080
        {
            get
            {
                Vector3Int px = Defaults.SubtitlePx1080;
                return SettingsMath.SubtitleSizePx(SubtitleSize, px.x, px.y, px.z);
            }
        }

        /// <summary>Subtitle box opacity, 0.65..1 (default 0.75).</summary>
        public static float SubtitleBoxOpacity => SettingsMath.OpacityFromPercent(SubtitleOpacity, Defaults.SubtitleOpacityRange.Min);

        /// <summary>Look sensitivity multiplier (slider / 10; default 1). Multiply the controller's LookSensitivity by it.</summary>
        public static float MouseSensitivityMultiplier => SettingsMath.SensitivityMultiplier(MouseSensitivity, Defaults.SensitivityDivisor);

        /// <summary>Brightness as an exposure offset, −1..+1 EV (0 = no change).</summary>
        public static float BrightnessEv
        {
            get
            {
                SliderRange r = Defaults.BrightnessRange;
                return SettingsMath.SliderToEv(Brightness, r.Min, r.Max, Defaults.BrightnessEvRange);
            }
        }

        // ---------------------------------------------------------------- typed settings

        /// <summary>VSync on/off. Live; with VSync off the frame rate is capped (defaults asset). No effect on WebGL.</summary>
        public static bool VSync
        {
            get { EnsureLoaded(); return _vsync; }
            set { EnsureLoaded(); if (Set(ref _vsync, value, Keys.VSync)) { ApplyVSync(); Raise(Keys.VSync); } }
        }

        /// <summary>Brightness slider, 0–100 step 5 (50 = no change). Live.</summary>
        public static int Brightness
        {
            get { EnsureLoaded(); return _brightness; }
            set { EnsureLoaded(); if (Set(ref _brightness, _d.BrightnessRange.Snap(value), Keys.Brightness)) { ApplyBrightness(); Raise(Keys.Brightness); } }
        }

        /// <summary>Master volume slider, 0–100 step 5. Live.</summary>
        public static int MasterVolume
        {
            get { EnsureLoaded(); return _master; }
            set { SetVolume(ref _master, value, Keys.MasterVolume); }
        }

        /// <summary>Music volume slider, 0–100 step 5. Live.</summary>
        public static int MusicVolume
        {
            get { EnsureLoaded(); return _music; }
            set { SetVolume(ref _music, value, Keys.MusicVolume); }
        }

        /// <summary>Sound effects volume slider, 0–100 step 5 (also drives the Ui bus). Live.</summary>
        public static int SfxVolume
        {
            get { EnsureLoaded(); return _sfx; }
            set { SetVolume(ref _sfx, value, Keys.SfxVolume); }
        }

        /// <summary>Voice volume slider, 0–100 step 5. Live.</summary>
        public static int VoiceVolume
        {
            get { EnsureLoaded(); return _voice; }
            set { SetVolume(ref _voice, value, Keys.VoiceVolume); }
        }

        /// <summary>Ambience volume slider, 0–100 step 5. Live.</summary>
        public static int AmbienceVolume
        {
            get { EnsureLoaded(); return _ambience; }
            set { SetVolume(ref _ambience, value, Keys.AmbienceVolume); }
        }

        /// <summary>Mouse sensitivity slider, 1–30 step 1 (10 = ×1). Live.</summary>
        public static int MouseSensitivity
        {
            get { EnsureLoaded(); return _sensitivity; }
            set { EnsureLoaded(); if (Set(ref _sensitivity, _d.SensitivityRange.Snap(value), Keys.MouseSensitivity)) Raise(Keys.MouseSensitivity); }
        }

        /// <summary>Invert mouse Y. Live.</summary>
        public static bool InvertY
        {
            get { EnsureLoaded(); return _invertY; }
            set { EnsureLoaded(); if (Set(ref _invertY, value, Keys.InvertY)) Raise(Keys.InvertY); }
        }

        /// <summary>Subtitle size. Live.</summary>
        public static SubtitleSize SubtitleSize
        {
            get { EnsureLoaded(); return _subSize; }
            set
            {
                EnsureLoaded();
                int v = (int)_subSize;
                if (Set(ref v, SettingsMath.Clamp((int)value, 0, 2), Keys.SubtitleSize)) { _subSize = (SubtitleSize)v; Raise(Keys.SubtitleSize); }
            }
        }

        /// <summary>Subtitle box opacity percent, 65–100 step 5. Live.</summary>
        public static int SubtitleOpacity
        {
            get { EnsureLoaded(); return _subOpacity; }
            set { EnsureLoaded(); if (Set(ref _subOpacity, _d.SubtitleOpacityRange.Snap(value), Keys.SubtitleOpacity)) Raise(Keys.SubtitleOpacity); }
        }

        /// <summary>Reduce VHS and flashing. Live; read by the VHS/flash effects.</summary>
        public static bool ReduceFlashing
        {
            get { EnsureLoaded(); return _reduceFlashing; }
            set { EnsureLoaded(); if (Set(ref _reduceFlashing, value, Keys.ReduceFlashing)) Raise(Keys.ReduceFlashing); }
        }

        /// <summary>Camera shake mode. Live; the game reads <see cref="CameraShakeMultiplier"/>.</summary>
        public static CameraShakeMode CameraShake
        {
            get { EnsureLoaded(); return _shake; }
            set
            {
                EnsureLoaded();
                int v = (int)_shake;
                if (Set(ref v, SettingsMath.Clamp((int)value, 0, 2), Keys.CameraShake)) { _shake = (CameraShakeMode)v; Raise(Keys.CameraShake); }
            }
        }

        /// <summary>Sound captions on/off ([bracketed] captions for key sounds). Live.</summary>
        public static bool SoundCaptions
        {
            get { EnsureLoaded(); return _captions; }
            set { EnsureLoaded(); if (Set(ref _captions, value, Keys.SoundCaptions)) Raise(Keys.SoundCaptions); }
        }

        // ---------------------------------------------------------------- display (pending → apply → keep/revert)

        /// <summary>The window mode in use.</summary>
        public static WindowModeOption WindowMode { get { EnsureLoaded(); return _mode; } }

        /// <summary>The resolution in use.</summary>
        public static ScreenSize Resolution { get { EnsureLoaded(); return _res; } }

        /// <summary>The window mode chosen in Settings but not applied yet. Setting it re-picks the pending resolution for the new mode's list.</summary>
        public static WindowModeOption PendingWindowMode
        {
            get { EnsureLoaded(); return _pendingMode; }
            set
            {
                EnsureLoaded();
                if (value == _pendingMode) return;
                _pendingMode = value;
                bool fromNative = _pendingRes == DesktopSize();
                ScreenSize fallback = ToSize(_d.WindowedFallback);
                List<ScreenSize> list = ResolutionOptions(value);
                _pendingRes = value == WindowModeOption.Windowed && fromNative
                    ? ResolutionList.Choose(list, fallback, fallback)
                    : ResolutionList.Choose(list, _pendingRes, value == WindowModeOption.Windowed ? fallback : DesktopSize());
                Raise(Keys.Display);
            }
        }

        /// <summary>The resolution chosen in Settings but not applied yet.</summary>
        public static ScreenSize PendingResolution
        {
            get { EnsureLoaded(); return _pendingRes; }
            set { EnsureLoaded(); if (value == _pendingRes) return; _pendingRes = value; Raise(Keys.Display); }
        }

        /// <summary>True while the pending mode or resolution differs from the one in use (enables Apply).</summary>
        public static bool HasPendingDisplay { get { EnsureLoaded(); return _pendingMode != _mode || _pendingRes != _res; } }

        /// <summary>Where the last Apply is in its cycle.</summary>
        public static DisplayApplyState DisplayState => _state;

        /// <summary>Whole seconds left before the keep dialog reverts (0 when not counting).</summary>
        public static int KeepSecondsLeft =>
            _state == DisplayApplyState.AwaitingConfirm
                ? SettingsMath.SecondsLeft(0.0, _keepDeadline - Time.realtimeSinceStartupAsDouble)
                : 0;

        /// <summary>Unique resolutions for <paramref name="mode"/>: at least the minimum, high to low, Windowed below the desktop. Never empty.</summary>
        public static List<ScreenSize> ResolutionOptions(WindowModeOption mode)
        {
            EnsureLoaded();
            var available = new List<ScreenSize>();
            foreach (Resolution r in Screen.resolutions) available.Add(new ScreenSize(r.width, r.height));
            List<ScreenSize> list = ResolutionList.Build(available, DesktopSize(), mode == WindowModeOption.Windowed, ToSize(_d.MinimumResolution));
            if (list.Count == 0) list.Add(new ScreenSize(Screen.width, Screen.height));
            return list;
        }

        /// <summary>Drops the pending mode and resolution (leaving Settings does this).</summary>
        public static void DiscardPendingDisplay()
        {
            EnsureLoaded();
            _pendingMode = _mode;
            _pendingRes = _res;
        }

        /// <summary>
        /// Applies the pending mode and resolution together. After the verify frames the state
        /// becomes <see cref="DisplayApplyState.AwaitingConfirm"/> (show the keep dialog), or the old
        /// mode comes back and <see cref="DisplayFailed"/> fires. Times out to revert by itself.
        /// </summary>
        /// <returns>False when there is nothing to apply, an apply is already running, or on WebGL.</returns>
        public static bool ApplyPendingDisplay()
        {
            EnsureLoaded();
            if (IsWebGL || !HasPendingDisplay || _state != DisplayApplyState.Idle) return false;
            _prevMode = _mode;
            _prevRes = _res;
            _mode = _pendingMode;
            _res = _pendingRes;
            SetScreen(_mode, _res);
            _state = DisplayApplyState.Verifying;
            _verifyFrame = Time.frameCount + Mathf.Max(1, _d.VerifyFrames);
            Raise(Keys.Display);
            return true;
        }

        /// <summary>Keep: saves the applied mode and resolution.</summary>
        public static void ConfirmDisplay()
        {
            if (_state == DisplayApplyState.Idle) return;
            _state = DisplayApplyState.Idle;
            WriteDisplayPrefs();
            Raise(Keys.Display);
        }

        /// <summary>Revert: restores the mode and resolution from before Apply.</summary>
        public static void RevertDisplay()
        {
            if (_state == DisplayApplyState.Idle) return;
            RevertInternal();
        }

        // ---------------------------------------------------------------- persistence

        /// <summary>Resets one category to the defaults asset. Display mode/resolution go through Apply and the keep dialog.</summary>
        public static void ResetCategory(SettingsCategory category)
        {
            EnsureLoaded();
            switch (category)
            {
                case SettingsCategory.Display:
                    VSync = _d.VSync;
                    Brightness = _d.Brightness;
                    if (!IsWebGL)
                    {
                        _pendingMode = _d.WindowMode;
                        _pendingRes = DefaultResolution(_pendingMode);
                        ApplyPendingDisplay();
                    }

                    break;
                case SettingsCategory.Audio:
                    MasterVolume = _d.MasterVolume;
                    MusicVolume = _d.MusicVolume;
                    SfxVolume = _d.SfxVolume;
                    VoiceVolume = _d.VoiceVolume;
                    AmbienceVolume = _d.AmbienceVolume;
                    break;
                case SettingsCategory.Controls:
                    MouseSensitivity = _d.MouseSensitivity;
                    InvertY = _d.InvertY;
                    break;
                case SettingsCategory.Accessibility:
                    SubtitleSize = _d.SubtitleSize;
                    SubtitleOpacity = _d.SubtitleOpacity;
                    ReduceFlashing = _d.ReduceFlashing;
                    CameraShake = _d.CameraShake;
                    SoundCaptions = _d.SoundCaptions;
                    break;
            }
        }

        /// <summary>Writes PlayerPrefs to disk (IndexedDB on WebGL). Call on leaving Settings and on boot Continue.</summary>
        public static void Save()
        {
            EnsureLoaded();
            PlayerPrefs.Save();
        }

        /// <summary>Loads and applies the settings if that has not happened yet. Runs automatically before the first scene.</summary>
        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            ShellConfig config = ShellConfig.Instance;
            _d = config != null ? config.Defaults : null;
            if (_d == null) _d = ScriptableObject.CreateInstance<SettingsDefaults>();

            Load();
            ApplyAll();
            if (Application.isPlaying) GameSettingsRunner.Ensure();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _d = null;
            _state = DisplayApplyState.Idle;
            Changed = null;
            DisplayFailed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot() => EnsureLoaded();

        /// <summary>Per-frame display verification and keep timeout (unscaled; runs while paused).</summary>
        internal static void Tick()
        {
            if (_state == DisplayApplyState.Verifying && Time.frameCount >= _verifyFrame)
            {
                if (DisplayMatches(_mode, _res))
                {
                    _state = DisplayApplyState.AwaitingConfirm;
                    _keepDeadline = Time.realtimeSinceStartupAsDouble + _d.KeepSeconds;
                    Raise(Keys.Display);
                }
                else
                {
                    RevertInternal();
                    DisplayFailed?.Invoke();
                }
            }
            else if (_state == DisplayApplyState.AwaitingConfirm && Time.realtimeSinceStartupAsDouble >= _keepDeadline)
            {
                RevertInternal();
            }
        }

        private static void Load()
        {
            _vsync = GetBool(Keys.VSync, _d.VSync);
            _brightness = _d.BrightnessRange.Snap(GetInt(Keys.Brightness, _d.Brightness));
            _master = _d.VolumeRange.Snap(GetInt(Keys.MasterVolume, _d.MasterVolume));
            _music = _d.VolumeRange.Snap(GetInt(Keys.MusicVolume, _d.MusicVolume));
            _sfx = _d.VolumeRange.Snap(GetInt(Keys.SfxVolume, _d.SfxVolume));
            _voice = _d.VolumeRange.Snap(GetInt(Keys.VoiceVolume, _d.VoiceVolume));
            _ambience = _d.VolumeRange.Snap(GetInt(Keys.AmbienceVolume, _d.AmbienceVolume));
            _sensitivity = _d.SensitivityRange.Snap(GetInt(Keys.MouseSensitivity, _d.MouseSensitivity));
            _invertY = GetBool(Keys.InvertY, _d.InvertY);
            _subSize = (SubtitleSize)SettingsMath.Clamp(GetInt(Keys.SubtitleSize, (int)_d.SubtitleSize), 0, 2);
            _subOpacity = _d.SubtitleOpacityRange.Snap(GetInt(Keys.SubtitleOpacity, _d.SubtitleOpacity));
            _reduceFlashing = GetBool(Keys.ReduceFlashing, _d.ReduceFlashing);
            _shake = (CameraShakeMode)SettingsMath.Clamp(GetInt(Keys.CameraShake, (int)_d.CameraShake), 0, 2);
            _captions = GetBool(Keys.SoundCaptions, _d.SoundCaptions);

            _mode = (WindowModeOption)SettingsMath.Clamp(GetInt(Keys.WindowMode, (int)_d.WindowMode), 0, 2);
            var saved = new ScreenSize(GetInt(Keys.ResolutionWidth, 0), GetInt(Keys.ResolutionHeight, 0));
            if (saved.IsZero)
            {
                _res = DefaultResolution(_mode);
            }
            else if (ResolutionList.IndexOf(ResolutionOptions(_mode), saved) < 0)
            {
                // The monitor changed: native size in Borderless window, and overwrite the saved value (§6.2).
                _mode = WindowModeOption.BorderlessWindow;
                _res = DesktopSize();
                WriteDisplayPrefs();
            }
            else
            {
                _res = saved;
            }

            _pendingMode = _mode;
            _pendingRes = _res;
            _state = DisplayApplyState.Idle;
        }

        private static void ApplyAll()
        {
            ApplyVSync();
            ApplyBrightness();
            ApplyAudio();
#if !UNITY_EDITOR && !UNITY_WEBGL
            if (!DisplayMatches(_mode, _res)) SetScreen(_mode, _res);
#endif
        }

        private static void ApplyVSync()
        {
#if !UNITY_WEBGL
            QualitySettings.vSyncCount = _vsync ? 1 : 0;
            Application.targetFrameRate = _vsync ? -1 : Mathf.Max(30, _d.VSyncOffFrameCap);
#endif
        }

        private static void ApplyBrightness()
        {
            WorldGrade.BrightnessEv = BrightnessEv;
        }

        private static void ApplyAudio()
        {
            GameAudio.SetLevels(
                SettingsMath.SliderToLinear(_master),
                SettingsMath.SliderToLinear(_music),
                SettingsMath.SliderToLinear(_sfx),
                SettingsMath.SliderToLinear(_voice),
                SettingsMath.SliderToLinear(_ambience));
        }

        private static void SetVolume(ref int field, int value, string key)
        {
            EnsureLoaded();
            if (Set(ref field, _d.VolumeRange.Snap(value), key))
            {
                ApplyAudio();
                Raise(key);
            }
        }

        private static void RevertInternal()
        {
            _mode = _prevMode;
            _res = _prevRes;
            _pendingMode = _mode;
            _pendingRes = _res;
            _state = DisplayApplyState.Idle;
            SetScreen(_mode, _res);
            Raise(Keys.Display);
        }

        private static void SetScreen(WindowModeOption mode, ScreenSize size)
        {
            if (IsWebGL || size.IsZero) return;
            Screen.SetResolution(size.Width, size.Height, ToFullScreenMode(mode));
        }

        private static bool DisplayMatches(WindowModeOption mode, ScreenSize size)
        {
#if UNITY_EDITOR
            // The Game view ignores Screen.SetResolution, so the editor always "succeeds".
            return true;
#else
            return Screen.width == size.Width && Screen.height == size.Height && Screen.fullScreenMode == ToFullScreenMode(mode);
#endif
        }

        private static FullScreenMode ToFullScreenMode(WindowModeOption mode)
        {
            switch (mode)
            {
                case WindowModeOption.Fullscreen: return FullScreenMode.ExclusiveFullScreen;
                case WindowModeOption.Windowed: return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;
            }
        }

        private static ScreenSize DefaultResolution(WindowModeOption mode)
        {
            ScreenSize fallback = ToSize(_d.WindowedFallback);
            return ResolutionList.Choose(ResolutionOptions(mode), mode == WindowModeOption.Windowed ? fallback : DesktopSize(), fallback);
        }

        private static ScreenSize DesktopSize()
        {
            int w = Display.main != null ? Display.main.systemWidth : 0;
            int h = Display.main != null ? Display.main.systemHeight : 0;
            if (w <= 0 || h <= 0)
            {
                Resolution c = Screen.currentResolution;
                return new ScreenSize(c.width, c.height);
            }

            return new ScreenSize(w, h);
        }

        private static void WriteDisplayPrefs()
        {
            PlayerPrefs.SetInt(KeyPrefix + Keys.WindowMode, (int)_mode);
            PlayerPrefs.SetInt(KeyPrefix + Keys.ResolutionWidth, _res.Width);
            PlayerPrefs.SetInt(KeyPrefix + Keys.ResolutionHeight, _res.Height);
        }

        private static ScreenSize ToSize(Vector2Int v) => new ScreenSize(v.x, v.y);

        private static bool Set(ref bool field, bool value, string key)
        {
            if (field == value) return false;
            field = value;
            PlayerPrefs.SetInt(KeyPrefix + key, value ? 1 : 0);
            return true;
        }

        private static bool Set(ref int field, int value, string key)
        {
            if (field == value) return false;
            field = value;
            PlayerPrefs.SetInt(KeyPrefix + key, value);
            return true;
        }

        private static int GetInt(string key, int fallback) => PlayerPrefs.GetInt(KeyPrefix + key, fallback);

        private static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(KeyPrefix + key, fallback ? 1 : 0) != 0;

        private static void Raise(string key) => Changed?.Invoke(key);
    }
}
