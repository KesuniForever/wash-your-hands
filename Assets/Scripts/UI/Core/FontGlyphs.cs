using System.Collections.Generic;
using System.Text;

namespace WashYourHands.UI
{
    /// <summary>
    /// The characters each personal-use theme face lacks, measured on 28 Nov 2026 by comparing every glyph
    /// with the face's .notdef box (design/ux/ui-theme-refresh.md §3). Text drawn in Gamelo or
    /// Identification 05C draws these characters with Kind Sans instead (FallbackText, TrackedText),
    /// so "MALAM 1 · 21.00" keeps its dot.
    /// </summary>
    public static class FontGlyphs
    {
        /// <summary>Characters Gamelo lacks (titles and the big word on the cards).</summary>
        public const string GameloMissing = "·’…▲▼“”‘—–";

        /// <summary>Characters Identification 05C lacks (tagline, card labels, dates). It has capitals only.</summary>
        public const string IdentificationMissing = "·-:'’…%()/▲▼;\"+“”—–";

        /// <summary>True when <paramref name="c"/> is in <paramref name="missing"/>; a null or empty set never falls back.</summary>
        public static bool Needs(char c, string missing) => !string.IsNullOrEmpty(missing) && missing.IndexOf(c) >= 0;

        /// <summary>
        /// Splits <paramref name="text"/> into the longest runs that are all drawn in the primary face
        /// (Fallback false) or all in the fallback face (Fallback true). Null or empty text gives no runs.
        /// </summary>
        public static IReadOnlyList<(string Text, bool Fallback)> Runs(string text, string missing)
        {
            var runs = new List<(string Text, bool Fallback)>();
            if (string.IsNullOrEmpty(text)) return runs;
            var run = new StringBuilder();
            bool current = Needs(text[0], missing);
            foreach (char c in text)
            {
                bool fallback = Needs(c, missing);
                if (fallback != current)
                {
                    runs.Add((run.ToString(), current));
                    run.Clear();
                    current = fallback;
                }

                run.Append(c);
            }

            runs.Add((run.ToString(), current));
            return runs;
        }
    }
}
