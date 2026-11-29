using System.Collections.Generic;
using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Placing props held in a hand so they stay in the fist: the parking attendant's broom and the
    /// handover pen in the intro (Khelda's playtest, 28 Nov 2026).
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

        /// <summary>
        /// Where a pen sits in a hand that pinches it: through the ring of thumb and index finger
        /// (Khelda's playtest, 28 Nov 2026: the intro pen lay beside Kate's ring of fingers and came out of
        /// the back of Bauica's hand). Through the ring alone the pen would stand along the ring's axis;
        /// along the line from the web of the hand to the pinch alone it would lie through the palm.
        /// It runs halfway between the two, so it rises over the web, and the point
        /// <paramref name="gripFromTip"/> from its tip sits at the pinch.
        /// </summary>
        /// <param name="ring">Points around the hole between thumb and index, in order (index knuckle to
        /// fingertip, then thumb tip back to its base). Either winding.</param>
        /// <param name="pinch">Where the thumb tip and the index tip meet.</param>
        /// <param name="web">The web of the hand, between the index knuckle and the thumb's base.</param>
        /// <param name="tipHint">Roughly where the tip points (toward the fingers and down). It picks which way
        /// along the ring's axis the tip goes, and stands in for the axis when the ring has no area.</param>
        /// <param name="gripFromTip">How far from the tip the fingers pinch (m).</param>
        /// <param name="halfLength">Half the pen's length (m); its pivot is in its middle.</param>
        /// <param name="centre">The pen's pivot.</param>
        /// <param name="tipDirection">The unit direction from the pivot to the tip.</param>
        public static void PenInRing(IReadOnlyList<Vector3> ring, Vector3 pinch, Vector3 web, Vector3 tipHint,
            float gripFromTip, float halfLength, out Vector3 centre, out Vector3 tipDirection)
        {
            Vector3 axis = RingNormal(ring);
            axis = axis.sqrMagnitude > 1e-14f ? axis.normalized : tipHint.normalized;
            if (Vector3.Dot(axis, tipHint) < 0f) axis = -axis;

            Vector3 webToPinch = pinch - web;
            Vector3 tip = webToPinch.sqrMagnitude > 1e-12f ? axis + webToPinch.normalized : axis;
            tipDirection = tip.sqrMagnitude > 1e-12f ? tip.normalized : axis;
            centre = pinch - tipDirection * (halfLength - gripFromTip);
        }

        /// <summary>A closed loop's normal by Newell's method (its length is twice the loop's area).</summary>
        private static Vector3 RingNormal(IReadOnlyList<Vector3> ring)
        {
            Vector3 n = Vector3.zero;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % ring.Count];
                n += new Vector3((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y));
            }

            return n;
        }
    }
}
