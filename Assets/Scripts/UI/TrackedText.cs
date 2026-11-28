using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// IMGUI text with letter spacing (tracking), which GUIStyle has no setting for: each character
    /// is measured and drawn on its own, with <c>tracking</c> pixels added after every one but the
    /// last. Used by the film-poster title and shift cards (Khelda, 27 Nov 2026). Kerning between
    /// pairs is lost, which spaced capitals do not need.
    /// </summary>
    public static class TrackedText
    {
        private static readonly GUIContent s_glyph = new GUIContent();

        /// <summary>Width of <paramref name="text"/> in <paramref name="style"/> with <paramref name="tracking"/> px between letters.</summary>
        public static float Width(string text, GUIStyle style, float tracking)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            float width = 0f;
            for (int i = 0; i < text.Length; i++)
            {
                width += GlyphWidth(text[i], style);
                if (i < text.Length - 1) width += tracking;
            }

            return width;
        }

        /// <summary>
        /// Draws <paramref name="text"/> centred horizontally on <paramref name="centreX"/>, its line
        /// box from <paramref name="top"/> with height <paramref name="height"/>. Uses GUI.color.
        /// </summary>
        public static void DrawCentred(float centreX, float top, float height, string text, GUIStyle style, float tracking)
        {
            if (string.IsNullOrEmpty(text)) return;
            float x = centreX - Width(text, style, tracking) * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                float gw = GlyphWidth(text[i], style);
                s_glyph.text = text[i].ToString();
                GUI.Label(new Rect(x, top, gw + 2f, height), s_glyph, style);
                x += gw + tracking;
            }
        }

        private static float GlyphWidth(char c, GUIStyle style)
        {
            s_glyph.text = c.ToString();
            return style.CalcSize(s_glyph).x - style.padding.horizontal;
        }
    }
}
