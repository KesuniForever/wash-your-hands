namespace WashYourHands.UI
{
    /// <summary>A rectangle in screen pixels, without UnityEngine (x and y from the top left).</summary>
    public readonly struct RectF
    {
        /// <summary>Left edge.</summary>
        public readonly float X;

        /// <summary>Top edge.</summary>
        public readonly float Y;

        /// <summary>Width.</summary>
        public readonly float W;

        /// <summary>Height.</summary>
        public readonly float H;

        /// <summary>Makes a rectangle from its left, top, width and height.</summary>
        public RectF(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }
    }

    /// <summary>
    /// Where the phone sits on screen (design/ux/ui-theme-refresh.md §5.3): centred, its top at 5 % of the
    /// height and its bottom at 70 %, so a subtitle said while it is up stays below its messages (Khelda's
    /// playtest #10, 27 Nov 2026). Its width follows a phone's shape: 0.48 of its height.
    /// </summary>
    public static class PhoneLayout
    {
        /// <summary>Top of the phone, as a fraction of the screen height.</summary>
        public const float Top = 0.05f;

        /// <summary>Bottom of the phone, as a fraction of the screen height.</summary>
        public const float Bottom = 0.70f;

        /// <summary>Width over height of the phone body.</summary>
        public const float Aspect = 0.48f;

        /// <summary>The widest the phone may be, as a share of the screen width, on a narrow screen.</summary>
        public const float MaxWidth = 0.92f;

        /// <summary>
        /// The phone body's rectangle on a <paramref name="screenW"/> × <paramref name="screenH"/> screen. On a screen
        /// too narrow for it, it shrinks to <see cref="MaxWidth"/> of the width, keeping its shape and its top.
        /// </summary>
        public static RectF Body(float screenW, float screenH)
        {
            float y = screenH * Top;
            float h = screenH * Bottom - y;
            float w = h * Aspect;
            if (w > screenW * MaxWidth)
            {
                // A narrow screen: the phone shrinks, keeping its shape and its top.
                w = screenW * MaxWidth;
                h = w / Aspect;
            }

            return new RectF((screenW - w) * 0.5f, y, w, h);
        }
    }
}
