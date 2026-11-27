using System;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Pure maths for the settings screen (design/ux/main-menu-settings.md §5.5). No engine
    /// references, so every rule here is covered by EditMode tests.
    /// </summary>
    public static class SettingsMath
    {
        /// <summary>The level used for a slider at 0 ("Off").</summary>
        public const float SilentDb = -80f;

        /// <summary>Volume slider (0–100) to decibels: <c>dB = 20·log10(v/100)</c>; v = 0 gives −80 dB.</summary>
        public static float SliderToDb(float value)
        {
            if (value <= 0f) return SilentDb;
            double db = 20.0 * Math.Log10(Math.Min(value, 100f) / 100.0);
            return (float)Math.Max(db, SilentDb);
        }

        /// <summary>Decibels to a linear gain (0..1). −80 dB or lower is silence.</summary>
        public static float DbToLinear(float db) => db <= SilentDb ? 0f : (float)Math.Pow(10.0, db / 20.0);

        /// <summary>Volume slider (0–100) to the linear gain applied to sources (through the dB curve).</summary>
        public static float SliderToLinear(float value) => DbToLinear(SliderToDb(value));

        /// <summary>True when a volume slider value is shown as "Off".</summary>
        public static bool IsOff(int value) => value <= 0;

        /// <summary>
        /// Brightness slider to an exposure offset in EV. The middle of the range is 0 EV; the
        /// ends are ±<paramref name="evRange"/> (0–100 with range 1 gives −1..+1, 50 = 0).
        /// </summary>
        public static float SliderToEv(int value, int min, int max, float evRange)
        {
            if (max <= min) return 0f;
            float half = (max - min) * 0.5f;
            float mid = min + half;
            float v = Clamp(value, min, max);
            return (v - mid) / half * evRange;
        }

        /// <summary>Inverse of <see cref="SliderToEv"/>, snapped to <paramref name="step"/>.</summary>
        public static int EvToSlider(float ev, int min, int max, int step, float evRange)
        {
            if (max <= min || evRange <= 0f) return min;
            float half = (max - min) * 0.5f;
            float v = min + half + Clamp(ev / evRange, -1f, 1f) * half;
            return Snap((int)Math.Round(v, MidpointRounding.AwayFromZero), min, max, step);
        }

        /// <summary>Clamps into [min, max] and snaps to the nearest step counted from <paramref name="min"/>.</summary>
        public static int Snap(int value, int min, int max, int step)
        {
            if (max < min) return min;
            if (step < 1) step = 1;
            int v = Clamp(value, min, max);
            int steps = (int)Math.Round((v - min) / (double)step, MidpointRounding.AwayFromZero);
            return Clamp(min + steps * step, min, max);
        }

        /// <summary>Moves one step in <paramref name="direction"/> (sign only), then snaps and clamps.</summary>
        public static int StepBy(int value, int direction, int min, int max, int step)
        {
            if (step < 1) step = 1;
            int dir = Math.Sign(direction);
            return Snap(Snap(value, min, max, step) + dir * step, min, max, step);
        }

        /// <summary>Position of a value along the track, 0..1.</summary>
        public static float Fraction(int value, int min, int max)
        {
            if (max <= min) return 0f;
            return Clamp((value - min) / (float)(max - min), 0f, 1f);
        }

        /// <summary>The snapped value at a track position (0..1), used for click and drag.</summary>
        public static int FromFraction(float t, int min, int max, int step)
        {
            float v = min + Clamp(t, 0f, 1f) * (max - min);
            return Snap((int)Math.Round(v, MidpointRounding.AwayFromZero), min, max, step);
        }

        /// <summary>Camera shake multiplier: On 1, Reduced <paramref name="reducedMultiplier"/>, Off 0.</summary>
        public static float CameraShakeMultiplier(CameraShakeMode mode, float reducedMultiplier)
        {
            switch (mode)
            {
                case CameraShakeMode.Off: return 0f;
                case CameraShakeMode.Reduced: return Clamp(reducedMultiplier, 0f, 1f);
                default: return 1f;
            }
        }

        /// <summary>Subtitle size to its pixel height at 1080p.</summary>
        public static int SubtitleSizePx(SubtitleSize size, int small, int medium, int large)
        {
            switch (size)
            {
                case SubtitleSize.Small: return small;
                case SubtitleSize.Large: return large;
                default: return medium;
            }
        }

        /// <summary>Mouse sensitivity slider to the look multiplier (v / divisor; 10 / 10 = 1).</summary>
        public static float SensitivityMultiplier(int value, float divisor) => divisor <= 0f ? 1f : value / divisor;

        /// <summary>Opacity percent to 0..1, never below <paramref name="floorPercent"/>.</summary>
        public static float OpacityFromPercent(int percent, int floorPercent) => Clamp(percent, floorPercent, 100) / 100f;

        /// <summary>Calibration swatch value: an sRGB level (0–255) multiplied by 2^EV, capped at 255.</summary>
        public static float SwatchLevel(float srgb, float ev) => Clamp(srgb * (float)Math.Pow(2.0, ev), 0f, 255f);

        /// <summary>Whole seconds left on a countdown (rounded up), never negative. Changes at 1 Hz.</summary>
        public static int SecondsLeft(double elapsed, double total) => (int)Math.Ceiling(Math.Max(0.0, total - elapsed));

        /// <summary>Wraps an option index (for selectors): <paramref name="index"/> + direction, modulo count.</summary>
        public static int Cycle(int index, int direction, int count)
        {
            if (count <= 0) return 0;
            int i = (index + direction) % count;
            return i < 0 ? i + count : i;
        }

        /// <summary>Integer clamp.</summary>
        public static int Clamp(int value, int min, int max) => value < min ? min : (value > max ? max : value);

        /// <summary>Float clamp.</summary>
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
    }
}
