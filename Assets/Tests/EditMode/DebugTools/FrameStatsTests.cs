using NUnit.Framework;

namespace WashYourHands.DebugTools.Tests
{
    /// <summary>Tests for the debug menu's FPS maths (design/quick-specs/debug-mode-2026-11-25.md).</summary>
    public class FrameStatsTests
    {
        private const float Frame60 = 1f / 60f;

        private static FrameStats Filled(float windowSeconds, float delta, int frames)
        {
            var stats = new FrameStats(windowSeconds);
            for (int i = 0; i < frames; i++) stats.Add(delta);
            return stats;
        }

        [Test]
        public void SteadySixtyFps_ReportsSixtyFpsAndSixteenMs()
        {
            // Arrange / Act
            FrameStats stats = Filled(1f, Frame60, 60);

            // Assert
            Assert.That(stats.AverageFps, Is.EqualTo(60f).Within(0.01f));
            Assert.That(stats.AverageMs, Is.EqualTo(16.667f).Within(0.01f));
        }

        [Test]
        public void TwoSecondsOfFrames_KeepsOnlyTheLastWindow()
        {
            // Arrange / Act: 120 frames at 60 FPS into a 1 s window.
            FrameStats stats = Filled(1f, Frame60, 120);

            // Assert: about one second of frames is left.
            Assert.That(stats.Count, Is.InRange(60, 61));
            Assert.That(stats.AverageFps, Is.EqualTo(60f).Within(0.01f));
        }

        [Test]
        public void OneHitch_ShowsAsWorstFrame()
        {
            // Arrange
            FrameStats stats = Filled(1f, Frame60, 30);

            // Act: a 100 ms hitch.
            stats.Add(0.1f);

            // Assert
            Assert.That(stats.WorstMs, Is.EqualTo(100f).Within(0.01f));
            Assert.That(stats.BestMs, Is.EqualTo(16.667f).Within(0.01f));
        }

        [Test]
        public void HitchOlderThanWindow_DropsOut()
        {
            // Arrange
            var stats = new FrameStats(1f);
            stats.Add(0.1f);

            // Act: 1.5 s of smooth frames after it.
            for (int i = 0; i < 90; i++) stats.Add(Frame60);

            // Assert
            Assert.That(stats.WorstMs, Is.EqualTo(16.667f).Within(0.01f));
        }

        [Test]
        public void ZeroNegativeAndInfiniteFrames_AreIgnored()
        {
            // Arrange
            var stats = new FrameStats(1f);

            // Act
            stats.Add(0f);
            stats.Add(-0.5f);
            stats.Add(float.PositiveInfinity);
            stats.Add(float.NaN);

            // Assert
            Assert.That(stats.Count, Is.EqualTo(0));
            Assert.That(stats.AverageFps, Is.EqualTo(0f));
        }

        [Test]
        public void FullBuffer_DropsOldestInsteadOfGrowing()
        {
            // Arrange: room for 4 frames, a window far longer than they fill.
            var stats = new FrameStats(100f, 4);

            // Act
            for (int i = 0; i < 10; i++) stats.Add(0.01f);

            // Assert
            Assert.That(stats.Count, Is.EqualTo(4));
            Assert.That(stats.AverageMs, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void Clear_ForgetsEveryFrame()
        {
            // Arrange
            FrameStats stats = Filled(1f, Frame60, 30);

            // Act
            stats.Clear();

            // Assert
            Assert.That(stats.Count, Is.EqualTo(0));
            Assert.That(stats.WorstMs, Is.EqualTo(0f));
        }
    }
}
