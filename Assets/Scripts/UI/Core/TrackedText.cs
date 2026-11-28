using System.Collections.Generic;
using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// IMGUI text with letter spacing (tracking), which GUIStyle has no setting for: each character
    /// is measured and drawn on its own, with <c>tracking</c> pixels added after every one but the
    /// last. Used by the film-poster title and shift cards (Khelda, 27 Nov 2026). Kerning between
    /// pairs is lost, which spaced capitals do not need.
    /// The fallback overloads draw each character the primary face lacks (<see cref="FontGlyphs"/>)
    /// with a second style at the same size and colour (design/ux/ui-theme-refresh.md §5.1).
    /// </summary>
    public static class TrackedText
    {
        private static readonly GUIContent s_glyph = new GUIContent();
        private static readonly Dictionary<char, string> s_chars = new Dictionary<char, string>();


        /// <summary>Width of <paramref name="text"/> in <paramref name="style"/> with <paramref name="tracking"/> px between letters.</summary>
        public static float Width(string text, GUIStyle style, float tracking) => Width(text, style, tracking, null, null);

        /// <summary>
        /// Width of <paramref name="text"/> with <paramref name="tracking"/> px between letters, each character
        /// in <paramref name="missing"/> measured in <paramref name="fallback"/>. A null fallback measures all in <paramref name="style"/>.
        /// </summary>
        public static float Width(string text, GUIStyle style, float tracking, GUIStyle fallback, string missing)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float width = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                width += GlyphWidth(text[i], Pick(text[i], style, fallback, missing));
                if (i < text.Length - 1) width += tracking;
            }

            return width;
        }

        /// <summary>
        /// Draws <paramref name="text"/> centred horizontally on <paramref name="centreX"/>, its line
        /// box from <paramref name="top"/> with height <paramref name="height"/>. Uses GUI.color.
        /// </summary>
        public static void DrawCentred(float centreX, float top, float height, string text, GUIStyle style, float tracking) =>
            DrawCentred(centreX, top, height, text, style, tracking, null, null);

        /// <summary>
        /// Draws <paramref name="text"/> centred like the overload without a fallback, each character in
        /// <paramref name="missing"/> drawn with <paramref name="fallback"/> and moved down by
        /// <paramref name="fallbackNudge"/> × its font size, to sit on the primary face's baseline. Uses GUI.color.
        /// </summary>
        public static void DrawCentred(float centreX, float top, float height, string text, GUIStyle style, float tracking,
            GUIStyle fallback, string missing, float fallbackNudge = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            float x = centreX - Width(text, style, tracking, fallback, missing) * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                GUIStyle face = Pick(text[i], style, fallback, missing);
                float gw = GlyphWidth(text[i], face);
                float dy = face == style ? 0f : fallbackNudge * face.fontSize;
                s_glyph.text = Glyph(text[i]);
                GUI.Label(new Rect(x, top + dy, gw + 2f, height), s_glyph, face);
                x += gw + tracking;
            }
        }

        private static GUIStyle Pick(char c, GUIStyle style, GUIStyle fallback, string missing) =>
            fallback != null && FontGlyphs.Needs(c, missing) ? fallback : style;

        private static float GlyphWidth(char c, GUIStyle style)
        {
            s_glyph.text = Glyph(c);
            return style.CalcSize(s_glyph).x - style.padding.horizontal;
        }

        /// <summary>The one-character string for <paramref name="c"/>, made once and reused, so drawing a title allocates nothing per frame.</summary>
        private static string Glyph(char c)
        {
            if (!s_chars.TryGetValue(c, out string s)) s_chars[c] = s = c.ToString();
            return s;
        }
    }
}
