using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// IMGUI tint colours (GUI.color, GUIStyle text colours) for the browser build.
    /// The project renders in Linear colour space. On Windows, Unity converts an IMGUI tint from sRGB to
    /// linear before drawing it. The WebGL player does not, so every tint came out lighter there:
    /// #131312 on Windows read as #494949 in the browser, the dark menu shade turned grey and the black
    /// fades turned white (Khelda, 1 Dec 2026, WebGL rc3).
    /// <see cref="Fix"/> does that conversion on WebGL only. Pass every tint through it once, where it is
    /// set. Never pass a colour read back from GUI.color or from another style: that one is converted already.
    /// </summary>
    public static class UiColor
    {
        /// <summary>
        /// The tint to give IMGUI so it shows as <paramref name="c"/> on screen. Converts sRGB to linear on
        /// the WebGL player in Linear colour space. Everywhere else, including the Editor, it returns
        /// <paramref name="c"/> unchanged. Alpha is never changed.
        /// </summary>
        public static Color Fix(Color c)
        {
            return LinearBlend ? c.linear : c;
        }

        /// <summary>
        /// True on the WebGL player in Linear colour space. There IMGUI blends in linear space and reads a
        /// texture's values as they are, so a grey texture drawn with alpha lifts black far more than on
        /// Windows: the CCTV grain turned the black of CAM 02 to 62 against 13 in the Editor (Khelda, 1 Dec 2026).
        /// False everywhere else, including the Editor.
        /// </summary>
        public static bool LinearBlend
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return QualitySettings.activeColorSpace == ColorSpace.Linear;
#else
                return false;
#endif
            }
        }
    }
}
