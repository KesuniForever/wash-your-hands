using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// Untracked IMGUI text in a face that lacks some characters (Gamelo, Identification 05C;
    /// design/ux/ui-theme-refresh.md §3, §5.1). The text is split into runs (<see cref="FontGlyphs.Runs"/>)
    /// and each run the primary face lacks is drawn with the fallback face (Kind Sans) at the same size
    /// and colour, so "MALAM 1 · 21.00" keeps its dot. Shared by the shell screens (ShellGui) and the cards.
    /// </summary>
    public static class FallbackText
    {
        private static readonly GUIContent s_run = new GUIContent();
        // Keyed weakly by the style it copies: when a caller rebuilds its style (a new screen height), the old copies go
        // with the old style instead of piling up. The inner key is the font's instance id (0 for none).
        private static readonly ConditionalWeakTable<GUIStyle, Dictionary<int, GUIStyle>> s_styles = new ConditionalWeakTable<GUIStyle, Dictionary<int, GUIStyle>>();
        private static readonly Dictionary<(string text, string missing), IReadOnlyList<(string Text, bool Fallback)>> s_runs =
            new Dictionary<(string, string), IReadOnlyList<(string Text, bool Fallback)>>();
        private const int RunCacheSize = 64;

        /// <summary>
        /// A cached copy of <paramref name="like"/> drawn in <paramref name="font"/> (the fallback face for one
        /// call site). Size, colour, alignment and wrapping are re-read from <paramref name="like"/> on every call.
        /// </summary>
        public static GUIStyle Style(GUIStyle like, Font font)
        {
            Dictionary<int, GUIStyle> copies = s_styles.GetOrCreateValue(like);
            int fontId = font != null ? font.GetInstanceID() : 0;
            if (!copies.TryGetValue(fontId, out GUIStyle style))
            {
                style = new GUIStyle(like) { font = font };
                copies[fontId] = style;
            }

            style.fontSize = like.fontSize;
            style.fontStyle = font != null ? FontStyle.Normal : like.fontStyle;
            style.alignment = like.alignment;
            style.wordWrap = like.wordWrap;
            style.normal.textColor = like.normal.textColor;
            style.hover.textColor = like.hover.textColor;
            return style;
        }

        /// <summary>Width of <paramref name="text"/>, each run in <paramref name="missing"/> measured in <paramref name="fallback"/>.</summary>
        public static float Width(string text, GUIStyle primary, GUIStyle fallback, string missing)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            if (fallback == null) return RunWidth(text, primary);
            float width = 0f;
            IReadOnlyList<(string Text, bool Fallback)> runs = Runs(text, missing);
            for (int i = 0; i < runs.Count; i++) width += RunWidth(runs[i].Text, runs[i].Fallback ? fallback : primary);
            return width;
        }

        /// <summary>
        /// Draws <paramref name="text"/> in <paramref name="r"/> on one line, placed by <paramref name="primary"/>'s
        /// alignment (horizontal and vertical parts). Runs in <paramref name="missing"/> use <paramref name="fallback"/>;
        /// a null fallback draws one plain label. Uses GUI.color.
        /// </summary>
        public static void Draw(Rect r, string text, GUIStyle primary, GUIStyle fallback, string missing)
        {
            if (string.IsNullOrEmpty(text)) return;
            IReadOnlyList<(string Text, bool Fallback)> runs = fallback == null ? null : Runs(text, missing);
            if (runs == null || (runs.Count == 1 && !runs[0].Fallback))
            {
                GUI.Label(r, text, primary);
                return;
            }

            int anchor = (int)primary.alignment;
            int column = anchor % 3;
            var leftAligned = (TextAnchor)(anchor - column);
            float total = Width(text, primary, fallback, missing);
            float x = column == 0 ? r.x + primary.padding.left
                : column == 1 ? r.center.x - total * 0.5f
                : r.xMax - primary.padding.right - total;
            for (int i = 0; i < runs.Count; i++)
            {
                string run = runs[i].Text;
                GUIStyle face = runs[i].Fallback ? fallback : primary;
                float w = RunWidth(run, face);
                TextAnchor was = face.alignment;
                bool wrapped = face.wordWrap;
                face.alignment = leftAligned;
                face.wordWrap = false;
                s_run.text = run;
                GUI.Label(new Rect(x - face.padding.left, r.y, w + face.padding.horizontal + 2f, r.height), s_run, face);
                face.alignment = was;
                face.wordWrap = wrapped;
                x += w;
            }
        }

        /// <summary>
        /// <see cref="FontGlyphs.Runs"/>, remembered for the texts drawn lately (menu rows and card lines repeat every
        /// frame), so drawing allocates nothing after the first frame. Forgets everything past <see cref="RunCacheSize"/> texts.
        /// </summary>
        private static IReadOnlyList<(string Text, bool Fallback)> Runs(string text, string missing)
        {
            if (s_runs.TryGetValue((text, missing), out IReadOnlyList<(string Text, bool Fallback)> runs)) return runs;
            if (s_runs.Count >= RunCacheSize) s_runs.Clear();
            runs = FontGlyphs.Runs(text, missing);
            s_runs[(text, missing)] = runs;
            return runs;
        }

        private static float RunWidth(string run, GUIStyle style)
        {
            s_run.text = run;
            return style.CalcSize(s_run).x - style.padding.horizontal;
        }
    }
}
