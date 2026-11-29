namespace WashYourHands.World
{
    /// <summary>When a body's walk shows (<c>WalkCycle</c>): its rules, kept apart so they can be tested.</summary>
    public static class WalkRules
    {
        /// <summary>
        /// Whether the body walks this frame. It starts once it has moved faster than the start speed
        /// for <paramref name="startAfter"/> seconds (<paramref name="movingFor"/>) and stops when its
        /// <paramref name="speed"/> drops below <paramref name="stopSpeed"/>. A body something carries
        /// never walks: it moves, but its legs do not step (Khelda's playtest, 28 Nov 2026: Bauica stood
        /// up on her scooter as it slowed to park).
        /// </summary>
        /// <param name="walking">Whether it walked last frame.</param>
        /// <param name="speed">Its smoothed ground speed (m/s).</param>
        /// <param name="movingFor">Seconds it has kept moving faster than the start speed.</param>
        /// <param name="carried">True while something carries it (a scooter).</param>
        /// <param name="stopSpeed">Ground speed (m/s) below which a walk stops.</param>
        /// <param name="startAfter">Seconds of moving before a walk starts.</param>
        public static bool Walking(bool walking, float speed, float movingFor, bool carried, float stopSpeed, float startAfter)
        {
            if (carried) return false;
            return walking ? speed >= stopSpeed : movingFor >= startAfter;
        }
    }
}
