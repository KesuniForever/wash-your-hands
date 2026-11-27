using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Every default value and tuning knob for the settings (design/ux/main-menu-settings.md
    /// §5.5). One data asset, so no gameplay or UI value is hardcoded in code. The asset lives
    /// at <c>Assets/Settings/Gameplay/SettingsDefaults.asset</c> and is reached through
    /// <see cref="ShellConfig"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "SettingsDefaults", menuName = "Wash Your Hands/Settings Defaults")]
    public sealed class SettingsDefaults : ScriptableObject
    {
        /// <summary>Default window mode.</summary>
        [field: Header("Display"), SerializeField] public WindowModeOption WindowMode { get; private set; } = WindowModeOption.BorderlessWindow;

        /// <summary>Default VSync.</summary>
        [field: SerializeField] public bool VSync { get; private set; } = true;

        /// <summary>Frame cap while VSync is off (tuning knob, not a setting).</summary>
        [field: SerializeField] public int VSyncOffFrameCap { get; private set; } = 120;

        /// <summary>Smallest resolution offered.</summary>
        [field: SerializeField] public Vector2Int MinimumResolution { get; private set; } = new Vector2Int(1280, 720);

        /// <summary>Size picked when switching to Windowed while native is chosen.</summary>
        [field: SerializeField] public Vector2Int WindowedFallback { get; private set; } = new Vector2Int(1280, 720);

        /// <summary>Seconds the keep/revert dialog waits before reverting.</summary>
        [field: SerializeField] public float KeepSeconds { get; private set; } = 15f;

        /// <summary>Frames to wait after Apply before checking the actual size.</summary>
        [field: SerializeField] public int VerifyFrames { get; private set; } = 2;

        /// <summary>Default brightness slider value (50 = no change).</summary>
        [field: Header("Brightness"), SerializeField] public int Brightness { get; private set; } = 50;

        /// <summary>Brightness slider range.</summary>
        [field: SerializeField] public SliderRange BrightnessRange { get; private set; } = new SliderRange(0, 100, 5);

        /// <summary>EV offset at either end of the brightness slider (±1).</summary>
        [field: SerializeField] public float BrightnessEvRange { get; private set; } = 1f;

        /// <summary>sRGB levels of the three calibration squares at 0 EV.</summary>
        [field: SerializeField] public Vector3 SwatchLevels { get; private set; } = new Vector3(6f, 12f, 24f);

        /// <summary>Default master volume.</summary>
        [field: Header("Audio"), SerializeField] public int MasterVolume { get; private set; } = 80;

        /// <summary>Default music volume.</summary>
        [field: SerializeField] public int MusicVolume { get; private set; } = 100;

        /// <summary>Default sound effects volume.</summary>
        [field: SerializeField] public int SfxVolume { get; private set; } = 100;

        /// <summary>Default voice volume (breaths, "hm", typewriter ticks).</summary>
        [field: SerializeField] public int VoiceVolume { get; private set; } = 100;

        /// <summary>Default ambience volume.</summary>
        [field: SerializeField] public int AmbienceVolume { get; private set; } = 100;

        /// <summary>Volume slider range.</summary>
        [field: SerializeField] public SliderRange VolumeRange { get; private set; } = new SliderRange(0, 100, 5);

        /// <summary>Shortest time between two Sound effects previews, in seconds.</summary>
        [field: SerializeField] public float SfxPreviewInterval { get; private set; } = 0.3f;

        /// <summary>Default mouse sensitivity slider value.</summary>
        [field: Header("Controls"), SerializeField] public int MouseSensitivity { get; private set; } = 10;

        /// <summary>Mouse sensitivity slider range.</summary>
        [field: SerializeField] public SliderRange SensitivityRange { get; private set; } = new SliderRange(1, 30, 1);

        /// <summary>Sensitivity multiplier = value / divisor.</summary>
        [field: SerializeField] public float SensitivityDivisor { get; private set; } = 10f;

        /// <summary>Default invert Y.</summary>
        [field: SerializeField] public bool InvertY { get; private set; }

        /// <summary>Default subtitle size.</summary>
        [field: Header("Accessibility"), SerializeField] public SubtitleSize SubtitleSize { get; private set; } = SubtitleSize.Medium;

        /// <summary>Subtitle pixel heights at 1080p for Small, Medium, Large.</summary>
        [field: SerializeField] public Vector3Int SubtitlePx1080 { get; private set; } = new Vector3Int(32, 40, 48);

        /// <summary>Default subtitle box opacity, percent.</summary>
        [field: SerializeField] public int SubtitleOpacity { get; private set; } = 75;

        /// <summary>Subtitle box opacity range (the 65 % floor keeps 4.5:1 over white).</summary>
        [field: SerializeField] public SliderRange SubtitleOpacityRange { get; private set; } = new SliderRange(65, 100, 5);

        /// <summary>Default Reduce VHS and flashing.</summary>
        [field: SerializeField] public bool ReduceFlashing { get; private set; }

        /// <summary>Default camera shake.</summary>
        [field: SerializeField] public CameraShakeMode CameraShake { get; private set; } = CameraShakeMode.On;

        /// <summary>Shake multiplier for Reduced.</summary>
        [field: SerializeField] public float ReducedShakeMultiplier { get; private set; } = 0.4f;

        /// <summary>Default Sound captions.</summary>
        [field: SerializeField] public bool SoundCaptions { get; private set; } = true;

        /// <summary>Seconds before a held navigation key repeats.</summary>
        [field: Header("Menu navigation"), SerializeField] public float RepeatDelay { get; private set; } = 0.4f;

        /// <summary>Seconds between repeats of a held navigation key.</summary>
        [field: SerializeField] public float RepeatInterval { get; private set; } = 0.1f;
    }
}
