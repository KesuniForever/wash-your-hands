using System.Collections.Generic;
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
        private static readonly Dictionary<(GUIStyle like, Font font), GUIStyle> s_styles = new Dictionary<(GUIStyle, Font), GUIStyle>();

        /// <summary>
        /// A cached copy of <paramref name="like"/> drawn in <paramref name="font"/> (the fallback face for one
        /// call site). Size, colour, alignment and wrapping are re-read from <paramref name="like"/> on every call.
        /// </summary>
        public static GUIStyle Style(GUIStyle like, Font font)
        {
            if (!s_styles.TryGetValue((like, font), out GUIStyle style))
            {
                style = new GUIStyle(like) { font = font };
                s_styles[(like, font)] = style;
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
            foreach ((string run, bool isFallback) in FontGlyphs.Runs(text, missing)) width += RunWidth(run, isFallback ? fallback : primary);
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
            IReadOnlyList<(string Text, bool Fallback)> runs = fallback == null ? null : FontGlyphs.Runs(text, missing);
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
            foreach ((string run, bool isFallback) in runs)
            {
                GUIStyle face = isFallback ? fallback : primary;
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

        private static float RunWidth(string run, GUIStyle style)
        {
            s_run.text = run;
            return style.CalcSize(s_run).x - style.padding.horizontal;
        }
    }
}
