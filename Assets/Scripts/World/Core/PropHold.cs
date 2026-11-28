using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Placing props held in a hand so they stay in the fist: the parking attendant's broom in the
    /// intro (Khelda's playtest, 28 Nov 2026).
    /// </summary>
    public static class PropHold
    {
        /// <summary>
        /// How far a broom's pivot slides along its handle from the middle of the two fists (m, toward
        /// the top). <paramref name="groundSlide"/> puts the bristles on the ground, and is kept unless
        /// it is above <paramref name="maxSlide"/> or would leave the higher fist (at
        /// <paramref name="highFistAlong"/> from the middle) closer than <paramref name="margin"/> to the
        /// handle's top end, <paramref name="topReach"/> above the pivot. The hands win over the ground:
        /// the bristles lift a little rather than a fist holding air above the handle.
        /// </summary>
        public static float BroomSlide(float groundSlide, float highFistAlong, float topReach, float margin, float maxSlide)
        {
            float least = highFistAlong - (topReach - margin);
            return Mathf.Max(least, Mathf.Min(maxSlide, groundSlide));
        }
    }
}
