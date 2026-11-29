namespace WashYourHands.UI
{
    /// <summary>
    /// The crosshair (Khelda's playtest no. 9, 29 Nov 2026): no "[Left click] …" text any more. A small dot, which
    /// grows into a ring while the player looks at something they can use, so the room is explored, not read off a
    /// label. Sizes are pixels at 1080 p, scaled by the screen height.
    /// </summary>
    public static class Crosshair
    {
        /// <summary>The dot's diameter at 1080 p, looking at nothing usable.</summary>
        public const float DotPx = 6f;

        /// <summary>The ring's diameter at 1080 p, looking at something usable.</summary>
        public const float RingPx = 22f;

        /// <summary>Seconds the dot takes to grow into the ring, or the ring to shrink back.</summary>
        public const float GrowSeconds = 0.12f;

        /// <summary>
        /// The crosshair's diameter in pixels: <paramref name="blend"/> 0 is the dot, 1 the ring, at a screen
        /// <paramref name="scale"/> (height / 1080).
        /// </summary>
        public static float Size(float blend, float scale) => (DotPx + (RingPx - DotPx) * Clamp01(blend)) * scale;

        /// <summary>
        /// Moves <paramref name="current"/> (0 dot, 1 ring) towards the ring while <paramref name="onTarget"/>, else
        /// towards the dot, over <see cref="GrowSeconds"/>; it stops at 0 and 1.
        /// </summary>
        public static float Blend(float current, bool onTarget, float deltaSeconds)
        {
            float step = deltaSeconds / GrowSeconds;
            return Clamp01(onTarget ? current + step : current - step);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
