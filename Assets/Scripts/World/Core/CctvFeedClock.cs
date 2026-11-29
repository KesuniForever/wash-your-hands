namespace WashYourHands.World
{
    /// <summary>
    /// When the back-room CCTV monitor redraws its live feeds (Khelda's playtest no. 3, 29 Nov 2026:
    /// the monitor was black next to the lit PC screen). The feeds run at a CCTV frame rate, only
    /// while someone near can see the screen, and not while the close-up already runs the cameras.
    /// </summary>
    public static class CctvFeedClock
    {
        /// <summary>True when the next feed frame is due.</summary>
        /// <param name="now">Time now (s).</param>
        /// <param name="lastDrawn">When the feeds were last drawn (s); negative infinity if never.</param>
        /// <param name="fps">Feed frames a second.</param>
        public static bool Due(float now, float lastDrawn, float fps)
        {
            if (fps <= 0f) return false;
            return now - lastDrawn >= 1f / fps;
        }

        /// <summary>True when the screen should show live feeds at all.</summary>
        /// <param name="closeUpOpen">The CCTV close-up is open (it runs the cameras itself).</param>
        /// <param name="seen">The screen is in some camera's view.</param>
        /// <param name="distance">Distance from the viewer to the screen (m).</param>
        /// <param name="range">Farthest distance the feeds still run (m).</param>
        public static bool Wanted(bool closeUpOpen, bool seen, float distance, float range)
        {
            return !closeUpOpen && seen && distance <= range;
        }

        /// <summary>True while the REC dot is lit: the first half of each blink.</summary>
        /// <param name="time">Time now (s).</param>
        /// <param name="period">One blink, on and off (s).</param>
        public static bool RecDotOn(float time, float period)
        {
            if (period <= 0f) return true;
            float t = time % period;
            if (t < 0f) t += period;
            return t < period * 0.5f;
        }
    }
}
