using System.Collections.Generic;

namespace WashYourHands.World
{
    /// <summary>
    /// Where the intro road's median lamps stand along the road. IntroRoad lights each one and the
    /// painted dressing puts a lamp post under each light (Khelda's playtest no. 2, 29 Nov 2026), so
    /// both read the positions from here.
    /// </summary>
    public static class RoadLamps
    {
        /// <summary>
        /// The lamps' positions along the road (m): every <paramref name="spacing"/> through the lamp
        /// at <paramref name="at"/>, from <paramref name="from"/> (included) up to <paramref name="to"/>.
        /// </summary>
        /// <param name="at">One lamp's position along the road.</param>
        /// <param name="spacing">Distance between lamps.</param>
        /// <param name="from">Start of the road.</param>
        /// <param name="to">End of the road.</param>
        public static List<float> Along(float at, float spacing, float from, float to)
        {
            var lamps = new List<float>();
            if (spacing <= 0f) return lamps;
            // The first lamp at or after the start; each one from it by whole spacings (no drift).
            float first = at - (float)System.Math.Floor((at - from) / spacing) * spacing;
            for (int i = 0; first + i * spacing < to; i++) lamps.Add(first + i * spacing);
            return lamps;
        }

        /// <summary>The lamp nearest <paramref name="target"/> (the broken one); NaN when there are none.</summary>
        /// <param name="lamps">The lamps' positions along the road.</param>
        /// <param name="target">Where the broken lamp should be.</param>
        public static float Nearest(IReadOnlyList<float> lamps, float target)
        {
            float nearest = float.NaN, best = float.MaxValue;
            if (lamps == null) return nearest;
            foreach (float z in lamps)
            {
                float d = System.Math.Abs(z - target);
                if (d < best)
                {
                    best = d;
                    nearest = z;
                }
            }

            return nearest;
        }
    }
}
