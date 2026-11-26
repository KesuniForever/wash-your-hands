using System.Collections.Generic;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// Steps through the debug menu's game speeds (for example 0.1×, 0.25×, 0.5×, 1×, 2×, 4×, 8×)
    /// with the slower and faster keys. The steps need not be sorted. Plain C# so it can be unit
    /// tested (design/quick-specs/debug-mode-2026-11-25.md).
    /// </summary>
    public static class TimeScaleSteps
    {
        private const float Epsilon = 0.0001f;

        /// <summary>
        /// The smallest step above <paramref name="current"/>; the largest step when none is above;
        /// <paramref name="current"/> itself when there are no steps.
        /// </summary>
        public static float Faster(float current, IReadOnlyList<float> steps)
        {
            if (steps == null || steps.Count == 0) return current;
            bool found = false;
            float best = 0f, max = steps[0];
            foreach (float step in steps)
            {
                if (step > max) max = step;
                if (step > current + Epsilon && (!found || step < best))
                {
                    best = step;
                    found = true;
                }
            }

            return found ? best : max;
        }

        /// <summary>
        /// The largest step below <paramref name="current"/>; the smallest step when none is below;
        /// <paramref name="current"/> itself when there are no steps.
        /// </summary>
        public static float Slower(float current, IReadOnlyList<float> steps)
        {
            if (steps == null || steps.Count == 0) return current;
            bool found = false;
            float best = 0f, min = steps[0];
            foreach (float step in steps)
            {
                if (step < min) min = step;
                if (step < current - Epsilon && (!found || step > best))
                {
                    best = step;
                    found = true;
                }
            }

            return found ? best : min;
        }
    }
}
