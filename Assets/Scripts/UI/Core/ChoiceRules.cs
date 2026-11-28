using System;
using System.Collections.Generic;

namespace WashYourHands.UI
{
    /// <summary>Where a choice bar sits around the centre ring (design/ux/ui-theme-refresh.md §5.2).</summary>
    public enum ChoiceSlot { Up, Left, Right, Down }

    /// <summary>
    /// The rules of the 4-way dialogue choices (design/ux/ui-theme-refresh.md §5.2): which slots a count of
    /// options takes, when hand-overs fold into one "Hand over" option, the input gate that ignores keys
    /// already held when the choices open, the late part of a timer, and label fitting.
    /// </summary>
    public static class ChoiceRules
    {
        /// <summary>Seconds after the choices open before a fresh key press or click counts.</summary>
        public const double PressDelay = 0.25;

        /// <summary>The last part of a timer, as a fraction left, drawn red.</summary>
        public const float LateFraction = 0.3f;

        private static readonly ChoiceSlot[] Two = { ChoiceSlot.Left, ChoiceSlot.Right };
        private static readonly ChoiceSlot[] Three = { ChoiceSlot.Left, ChoiceSlot.Right, ChoiceSlot.Down };
        private static readonly ChoiceSlot[] Four = { ChoiceSlot.Up, ChoiceSlot.Left, ChoiceSlot.Right, ChoiceSlot.Down };

        /// <summary>
        /// The slots for <paramref name="count"/> options, in code order: 2 left and right, 3 left, right and
        /// down, 4 up, left, right and down. A fresh array each call.
        /// </summary>
        public static ChoiceSlot[] Slots(int count)
        {
            switch (count)
            {
                case 2: return (ChoiceSlot[])Two.Clone();
                case 3: return (ChoiceSlot[])Three.Clone();
                case 4: return (ChoiceSlot[])Four.Clone();
                default: throw new ArgumentOutOfRangeException(nameof(count), count, "Choices take 2 to 4 slots.");
            }
        }

        /// <summary>True when the hand-overs must fold into one "Hand over" option: more than 4 options in all.</summary>
        public static bool NeedsHandOverGroup(int handOvers, int others) => handOvers + others > 4;

        /// <summary>
        /// True when a press counts: it is a fresh press (down this frame, so a key held from before the
        /// choices opened never counts) made at least <see cref="PressDelay"/> seconds after they opened.
        /// </summary>
        public static bool AcceptsPress(double openedAt, double now, bool freshPress) => freshPress && now - openedAt >= PressDelay;

        /// <summary>True when <paramref name="left"/> (the fraction of time left) is in the red part.</summary>
        public static bool IsLate(float left) => left <= LateFraction;

        /// <summary>
        /// The font size that fits a label measured <paramref name="widthAtBase"/> px wide at
        /// <paramref name="basePx"/> into <paramref name="available"/> px, never above the base nor below
        /// <paramref name="minPx"/>. A width of zero or less keeps the base size.
        /// </summary>
        public static int FitPx(float widthAtBase, float available, int basePx, int minPx)
        {
            if (widthAtBase <= 0f) return basePx;
            int px = (int)Math.Floor(basePx * available / widthAtBase);
            return Math.Max(minPx, Math.Min(basePx, px));
        }

        /// <summary>
        /// Seconds for a timed answer: 3 + 0.05 per character of <paramref name="question"/> and of each option as the
        /// player sees it in <paramref name="shown"/> (the short ring label when there is one, design §5.2), clamped to
        /// 6–12 (decided with Khelda, 7 Nov 2026). Null text counts as empty.
        /// </summary>
        public static float TimedSeconds(string question, IEnumerable<string> shown)
        {
            int chars = question?.Length ?? 0;
            foreach (string text in shown) chars += text?.Length ?? 0;
            return Math.Max(6f, Math.Min(12f, 3f + 0.05f * chars));
        }

        /// <summary>Suffix of the short ring label for a choice key (design/ux/choice-short-labels.md).</summary>
        public const string ShortSuffix = ".short";

        /// <summary>
        /// The key to draw in the ring for <paramref name="keyOrText"/>: its <c>.short</c> key when
        /// <paramref name="has"/> knows that key, otherwise <paramref name="keyOrText"/> unchanged (a key without a
        /// short label, or raw text such as a drug name). Null or empty comes back as given.
        /// </summary>
        public static string LabelKey(string keyOrText, Func<string, bool> has)
        {
            if (string.IsNullOrEmpty(keyOrText)) return keyOrText;
            string shortKey = keyOrText + ShortSuffix;
            return has(shortKey) ? shortKey : keyOrText;
        }
    }
}
