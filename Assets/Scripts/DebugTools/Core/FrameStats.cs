using System;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// Frame times over a sliding window of real seconds: average FPS, average, best and worst
    /// frame time. Fed with unscaled frame deltas, so a paused or sped-up game still reports what
    /// the machine renders. Plain C# so the maths can be unit tested
    /// (design/quick-specs/debug-mode-2026-11-25.md).
    /// </summary>
    public sealed class FrameStats
    {
        private readonly float[] _samples;
        private int _start;
        private int _count;
        private double _total;

        /// <summary>
        /// Creates stats over the last <paramref name="windowSeconds"/> of frames, keeping at most
        /// <paramref name="capacity"/> frames (enough for 1 s at 2000 FPS by default).
        /// </summary>
        public FrameStats(float windowSeconds, int capacity = 2048)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            WindowSeconds = windowSeconds > 0f ? windowSeconds : 1f;
            _samples = new float[capacity];
        }

        /// <summary>The length of the window, in seconds.</summary>
        public float WindowSeconds { get; }

        /// <summary>Frames inside the window.</summary>
        public int Count => _count;

        /// <summary>Frames per second over the window (0 before the first frame).</summary>
        public float AverageFps => _total > 0.0 ? (float)(_count / _total) : 0f;

        /// <summary>Average frame time in milliseconds over the window.</summary>
        public float AverageMs => _count > 0 ? (float)(_total / _count * 1000.0) : 0f;

        /// <summary>The longest frame in the window, in milliseconds (a hitch shows here).</summary>
        public float WorstMs
        {
            get
            {
                float worst = 0f;
                for (int i = 0; i < _count; i++) worst = Math.Max(worst, _samples[(_start + i) % _samples.Length]);
                return worst * 1000f;
            }
        }

        /// <summary>The shortest frame in the window, in milliseconds.</summary>
        public float BestMs
        {
            get
            {
                if (_count == 0) return 0f;
                float best = float.MaxValue;
                for (int i = 0; i < _count; i++) best = Math.Min(best, _samples[(_start + i) % _samples.Length]);
                return best * 1000f;
            }
        }

        /// <summary>
        /// Adds one frame of <paramref name="deltaSeconds"/>. Zero, negative and non-finite
        /// values are ignored. The oldest frames drop out while the rest still fill the window.
        /// </summary>
        public void Add(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds)) return;
            if (_count == _samples.Length) RemoveOldest();
            _samples[(_start + _count) % _samples.Length] = deltaSeconds;
            _count++;
            _total += deltaSeconds;
            while (_count > 1 && _total - _samples[_start] >= WindowSeconds) RemoveOldest();
        }

        /// <summary>Forgets every frame (after a scene load, for example).</summary>
        public void Clear()
        {
            _start = 0;
            _count = 0;
            _total = 0.0;
        }

        private void RemoveOldest()
        {
            _total -= _samples[_start];
            _start = (_start + 1) % _samples.Length;
            _count--;
            if (_count == 0) _total = 0.0;
        }
    }
}
