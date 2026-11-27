using System;

namespace WashYourHands.Shell
{
    /// <summary>Window modes offered in Settings > Display (design/ux/main-menu-settings.md §5.5).</summary>
    public enum WindowModeOption
    {
        /// <summary>Exclusive fullscreen.</summary>
        Fullscreen = 0,
        /// <summary>Fullscreen window at the desktop size (the default).</summary>
        BorderlessWindow = 1,
        /// <summary>A movable window, smaller than the desktop.</summary>
        Windowed = 2,
    }

    /// <summary>Camera shake setting (§5.5 Accessibility). Read through <c>GameSettings.CameraShakeMultiplier</c>.</summary>
    public enum CameraShakeMode
    {
        /// <summary>Full shake (multiplier 1).</summary>
        On = 0,
        /// <summary>Reduced shake (multiplier from the defaults asset, 0.4).</summary>
        Reduced = 1,
        /// <summary>No shake (multiplier 0).</summary>
        Off = 2,
    }

    /// <summary>Subtitle size setting; 32/40/48 px at 1080p by default.</summary>
    public enum SubtitleSize
    {
        /// <summary>Small (32 px at 1080p).</summary>
        Small = 0,
        /// <summary>Medium (40 px at 1080p), the default.</summary>
        Medium = 1,
        /// <summary>Large (48 px at 1080p).</summary>
        Large = 2,
    }

    /// <summary>The four Settings categories, in menu order. Used by Reset to defaults.</summary>
    public enum SettingsCategory
    {
        /// <summary>Window mode, resolution, VSync, brightness.</summary>
        Display = 0,
        /// <summary>Volumes.</summary>
        Audio = 1,
        /// <summary>Mouse sensitivity and invert Y.</summary>
        Controls = 2,
        /// <summary>Subtitles, flashing, camera shake, sound captions.</summary>
        Accessibility = 3,
    }

    /// <summary>A screen size in pixels. Plain value type so the resolution logic can be unit tested.</summary>
    public readonly struct ScreenSize : IEquatable<ScreenSize>
    {
        /// <summary>Width in pixels.</summary>
        public readonly int Width;

        /// <summary>Height in pixels.</summary>
        public readonly int Height;

        /// <summary>Creates a size.</summary>
        public ScreenSize(int width, int height)
        {
            Width = width;
            Height = height;
        }

        /// <summary>True for the unset value (0 × 0).</summary>
        public bool IsZero => Width <= 0 || Height <= 0;

        /// <inheritdoc/>
        public bool Equals(ScreenSize other) => Width == other.Width && Height == other.Height;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is ScreenSize other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (Width * 397) ^ Height;

        /// <summary>Equality.</summary>
        public static bool operator ==(ScreenSize a, ScreenSize b) => a.Equals(b);

        /// <summary>Inequality.</summary>
        public static bool operator !=(ScreenSize a, ScreenSize b) => !a.Equals(b);

        /// <inheritdoc/>
        public override string ToString() => Width + "x" + Height;
    }

    /// <summary>
    /// An integer slider range with a step (for example 0–100 step 5). Serializable so the
    /// defaults asset can hold it.
    /// </summary>
    [Serializable]
    public struct SliderRange
    {
        /// <summary>Lowest value.</summary>
        public int Min;

        /// <summary>Highest value.</summary>
        public int Max;

        /// <summary>Step between values (at least 1).</summary>
        public int Step;

        /// <summary>Creates a range.</summary>
        public SliderRange(int min, int max, int step)
        {
            Min = min;
            Max = max;
            Step = step;
        }

        /// <summary>Clamps <paramref name="value"/> into the range and snaps it to the nearest step.</summary>
        public int Snap(int value) => SettingsMath.Snap(value, Min, Max, Step);

        /// <summary>The value one step in <paramref name="direction"/> (+1 / −1), clamped.</summary>
        public int StepBy(int value, int direction) => SettingsMath.StepBy(value, direction, Min, Max, Step);

        /// <summary>Position of <paramref name="value"/> along the track, 0..1.</summary>
        public float Fraction(int value) => SettingsMath.Fraction(value, Min, Max);

        /// <summary>The snapped value at track position <paramref name="t"/> (0..1).</summary>
        public int FromFraction(float t) => SettingsMath.FromFraction(t, Min, Max, Step);
    }
}
