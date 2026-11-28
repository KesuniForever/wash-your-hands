using System;

namespace WashYourHands.UI
{
    /// <summary>
    /// Snaps the corner radius of a rounded box to a small fixed set, so every screen size shares the same few
    /// corner textures instead of making new ones for each height (final /code-review, 28 Nov 2026).
    /// </summary>
    public static class TextureBuckets
    {
        /// <summary>The largest corner radius a texture is made for, in pixels.</summary>
        public const int MaxRadius = 96;

        /// <summary>
        /// The texture radius for a corner of <paramref name="px"/> pixels: exact to the pixel below 16, down to a
        /// multiple of 4 below 48, else down to a multiple of 8, at most <see cref="MaxRadius"/>. Never above
        /// <paramref name="px"/>, so the corners still fit the box. Zero or less gives 0.
        /// </summary>
        public static int Radius(float px)
        {
            if (px <= 0f) return 0;
            int r = (int)Math.Floor(px);
            if (r >= 48) r -= r % 8;
            else if (r >= 16) r -= r % 4;
            return Math.Min(r, MaxRadius);
        }
    }
}
