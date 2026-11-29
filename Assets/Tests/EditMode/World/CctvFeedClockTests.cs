using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// Tests for when the back-room CCTV monitor redraws its live feeds (Khelda's playtest no. 3,
    /// 29 Nov 2026: the monitor was black next to the lit PC screen): a few frames a second, only
    /// while someone near can see it, and never while the close-up already runs the cameras.
    /// </summary>
    public class CctvFeedClockTests
    {
        private const float Fps = 8f;

        [Test]
        public void Due_NeverDrawn_IsDue()
        {
            Assert.That(CctvFeedClock.Due(3f, float.NegativeInfinity, Fps), Is.True);
        }

        [Test]
        public void Due_SoonerThanAFrame_IsNotDue()
        {
            Assert.That(CctvFeedClock.Due(10.1f, 10f, Fps), Is.False);
        }

        [Test]
        public void Due_AFrameLater_IsDue()
        {
            Assert.That(CctvFeedClock.Due(10.125f, 10f, Fps), Is.True);
        }

        [Test]
        public void Due_NoFrameRate_IsNeverDue()
        {
            Assert.That(CctvFeedClock.Due(10f, float.NegativeInfinity, 0f), Is.False);
        }

        [Test]
        public void Wanted_SeenFromNearby_IsWanted()
        {
            Assert.That(CctvFeedClock.Wanted(false, true, 2f, 6f), Is.True);
        }

        [Test]
        public void Wanted_WhileTheCloseUpRunsTheCameras_IsNotWanted()
        {
            Assert.That(CctvFeedClock.Wanted(true, true, 2f, 6f), Is.False);
        }

        [Test]
        public void Wanted_NotSeen_IsNotWanted()
        {
            Assert.That(CctvFeedClock.Wanted(false, false, 2f, 6f), Is.False);
        }

        [Test]
        public void Wanted_TooFarAway_IsNotWanted()
        {
            Assert.That(CctvFeedClock.Wanted(false, true, 6.5f, 6f), Is.False);
        }

        [Test]
        public void RecDot_FirstHalfOfItsBlink_IsOn()
        {
            Assert.That(CctvFeedClock.RecDotOn(4.2f, 1f), Is.True);
        }

        [Test]
        public void RecDot_SecondHalfOfItsBlink_IsOff()
        {
            Assert.That(CctvFeedClock.RecDotOn(4.7f, 1f), Is.False);
        }
    }
}
