using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Seconds each key of a quick-time event gives the player (Khelda's playtest no. 24, 30 Nov 2026: "makin lama
    /// makin cepet tp jangan cepet banget"). The first key keeps its own, longer time (the player is finding the
    /// keys); from the second key on the time shrinks evenly from a start to an end time, never below the end.
    /// </summary>
    public static class QteTiming
    {
        /// <summary>
        /// Seconds for key <paramref name="index"/> (0 is the first) of a run of <paramref name="count"/> keys:
        /// <paramref name="firstSeconds"/> for the first, then <paramref name="startSeconds"/> on the second down
        /// to <paramref name="endSeconds"/> on the last.
        /// </summary>
        public static float KeySeconds(int index, int count, float firstSeconds, float startSeconds, float endSeconds)
        {
            if (index <= 0) return firstSeconds;
            int steps = count - 2;
            if (steps <= 0) return startSeconds;
            float t = Mathf.Clamp01((index - 1) / (float)steps);
            return Mathf.Lerp(startSeconds, endSeconds, t);
        }

        /// <summary>Seconds for every key of a run of <paramref name="count"/> keys, in order.</summary>
        public static float[] Run(int count, float firstSeconds, float startSeconds, float endSeconds)
        {
            var seconds = new float[Mathf.Max(0, count)];
            for (int i = 0; i < seconds.Length; i++) seconds[i] = KeySeconds(i, seconds.Length, firstSeconds, startSeconds, endSeconds);
            return seconds;
        }
    }
}
