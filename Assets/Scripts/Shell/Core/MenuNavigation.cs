using System;
using System.Collections.Generic;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Focus movement in a menu column: wraps at the ends and skips rows that cannot take focus
    /// (disabled Apply, text, gaps). design/ux/main-menu-settings.md §7.1, §12 focus order.
    /// </summary>
    public static class MenuNavigation
    {
        /// <summary>
        /// The next selectable index from <paramref name="current"/> in <paramref name="direction"/>
        /// (+1 down, −1 up), wrapping. Returns −1 when no row is selectable.
        /// </summary>
        public static int Move(int current, int direction, IReadOnlyList<bool> selectable)
        {
            if (selectable == null || selectable.Count == 0) return -1;
            int count = selectable.Count;
            int dir = direction < 0 ? -1 : 1;
            int start = current < 0 || current >= count ? (dir > 0 ? -1 : count) : current;
            for (int n = 1; n <= count; n++)
            {
                int i = ((start + dir * n) % count + count) % count;
                if (selectable[i]) return i;
            }

            return -1;
        }

        /// <summary>
        /// <paramref name="preferred"/> when it is selectable, otherwise the next selectable row
        /// after it (wrapping), otherwise −1.
        /// </summary>
        public static int Valid(int preferred, IReadOnlyList<bool> selectable)
        {
            if (selectable == null || selectable.Count == 0) return -1;
            if (preferred >= 0 && preferred < selectable.Count && selectable[preferred]) return preferred;
            return Move(preferred < 0 ? -1 : preferred, 1, selectable);
        }
    }

    /// <summary>
    /// Hold-to-repeat for one navigation key: fires on press, again after <c>delay</c>
    /// (400 ms), then every <c>interval</c> (100 ms). Time is passed in, so it runs on
    /// unscaled time in the game and on fixed numbers in tests.
    /// </summary>
    public sealed class KeyRepeat
    {
        private readonly double _delay;
        private readonly double _interval;
        private bool _down;
        private double _next;

        /// <summary>Creates a repeater.</summary>
        /// <param name="delay">Seconds before the first repeat.</param>
        /// <param name="interval">Seconds between repeats.</param>
        public KeyRepeat(double delay, double interval)
        {
            _delay = Math.Max(0.0, delay);
            _interval = Math.Max(0.01, interval);
        }

        /// <summary>Feed the key state once per frame. Returns true when the key should act this frame.</summary>
        /// <param name="held">The key is down this frame.</param>
        /// <param name="now">Current time in seconds (unscaled).</param>
        public bool Update(bool held, double now)
        {
            if (!held)
            {
                _down = false;
                return false;
            }

            if (!_down)
            {
                _down = true;
                _next = now + _delay;
                return true;
            }

            if (now < _next) return false;

            _next += _interval;
            if (_next <= now) _next = now + _interval; // a long frame must not fire a burst
            return true;
        }

        /// <summary>Forgets the held state (the next held frame counts as a fresh press).</summary>
        public void Reset() => _down = false;
    }
}
