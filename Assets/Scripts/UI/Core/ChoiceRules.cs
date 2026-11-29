using System;
using System.Collections.Generic;

namespace WashYourHands.UI
{
    /// <summary>Where a choice bar sits around the centre ring (design/ux/ui-theme-refresh.md §5.2).</summary>
    public enum ChoiceSlot { Up, Left, Right, Down }

    /// <summary>The keys of one choice slot this frame: whether any is down, and whether one went down this frame.</summary>
    public readonly struct KeyState
    {
        /// <summary>A key for the slot is down (held or just pressed).</summary>
        public readonly bool Down;

        /// <summary>A key for the slot went down this frame (a fresh press, not a key held from before).</summary>
        public readonly bool Fresh;

        /// <summary>Makes a key state.</summary>
        public KeyState(bool down, bool fresh)
        {
            Down = down;
            Fresh = fresh;
        }
    }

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

        /// <summary>The slot of option <paramref name="index"/> out of <paramref name="count"/>, as in <see cref="Slots"/>, without making an array.</summary>
        public static ChoiceSlot SlotAt(int count, int index)
        {
            ChoiceSlot[] slots = count == 2 ? Two : count == 3 ? Three : count == 4 ? Four : null;
            if (slots == null) throw new ArgumentOutOfRangeException(nameof(count), count, "Choices take 2 to 4 slots.");
            if (index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index), index, "No option there.");
            return slots[index];
        }

        /// <summary>
        /// The option the keys pick this frame, or -1. <paramref name="bySlot"/> holds the keys of each slot, indexed by
        /// <see cref="ChoiceSlot"/>. Every slot whose key is down goes through <see cref="AcceptsPress"/>, so a key held
        /// from before the choices opened never picks. A fresh press moves <paramref name="focus"/> to its option even
        /// inside the delay; a held key leaves it.
        /// </summary>
        public static int PickSlot(int count, KeyState[] bySlot, double openedAt, double now, ref int focus)
        {
            for (int i = 0; i < count; i++)
            {
                KeyState key = bySlot[(int)SlotAt(count, i)];
                // A tap can go down and up within one frame: fresh but no longer down. It still counts.
                if (!key.Down && !key.Fresh) continue;
                if (key.Fresh) focus = i;
                if (AcceptsPress(openedAt, now, key.Fresh)) return i;
            }

            return -1;
        }

        /// <summary>
        /// The highlighted option after a GUI event: the option under the mouse (-1 for none) when the mouse moved,
        /// otherwise <paramref name="focus"/> unchanged, so a resting mouse never takes the highlight back from the keys.
        /// </summary>
        public static int FocusAfterMouse(int focus, bool mouseMoved, int under) => mouseMoved ? under : focus;

        /// <summary>
        /// <paramref name="text"/> cut from the end until it fits <paramref name="available"/> with "…" after it, as
        /// measured by <paramref name="measure"/>; whole when it already fits. At least its first character stays
        /// (unless that is a space). A space left before the "…" is trimmed. Null or empty comes back as given.
        /// </summary>
        public static string Ellipsize(string text, Func<string, float> measure, float available)
        {
            if (string.IsNullOrEmpty(text) || measure(text) <= available) return text;
            string cut = text;
            while (cut.Length > 1 && measure(cut + Ellipsis) > available) cut = cut.Substring(0, cut.Length - 1);
            return cut.TrimEnd() + Ellipsis;
        }

        /// <summary>The character that ends a label cut to fit.</summary>
        public const string Ellipsis = "…";

        private const string HandOverKey = "choice.hand_over";
        private const char HandOverJoin = '\u001F';

        /// <summary>
        /// The label of a single "Hand over {drug}" option: the format key and the drug's key (or text) joined, so the
        /// UI resolves both when it draws and a language change shows at once (design §5.2).
        /// </summary>
        public static string HandOverLabel(string drugKeyOrText) => HandOverKey + HandOverJoin + drugKeyOrText;

        /// <summary>True when <paramref name="label"/> was made by <see cref="HandOverLabel"/>; <paramref name="drug"/> is then its drug key or text.</summary>
        public static bool TryHandOver(string label, out string drug)
        {
            drug = null;
            if (label == null || label.Length <= HandOverKey.Length || label[HandOverKey.Length] != HandOverJoin || !label.StartsWith(HandOverKey, StringComparison.Ordinal)) return false;
            drug = label.Substring(HandOverKey.Length + 1);
            return true;
        }

        /// <summary>True when the hand-overs must fold into one "Hand over" option: more than 4 options in all.</summary>
        public static bool NeedsHandOverGroup(int handOvers, int others) => handOvers + others > 4;

        /// <summary>
        /// Who the choices' title is said by, in the subtitle bar under the ring (Khelda's playtest no. 11, 29 Nov 2026):
        /// the named speaker when there is one, otherwise the protagonist's thought ("What do I charge for the powders?").
        /// </summary>
        public static string TitleSpeaker(string speakerKey, string protagonistThought) =>
            string.IsNullOrEmpty(speakerKey) ? protagonistThought : speakerKey;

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
        /// <paramref name="minPx"/>; when the minimum is above the base, the base wins. A width of zero or less keeps
        /// the base size; no room at all gives the minimum.
        /// </summary>
        public static int FitPx(float widthAtBase, float available, int basePx, int minPx)
        {
            if (widthAtBase <= 0f) return basePx;
            int floor = Math.Min(minPx, basePx);
            int px = (int)Math.Floor(basePx * available / widthAtBase);
            return Math.Max(floor, Math.Min(basePx, px));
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
