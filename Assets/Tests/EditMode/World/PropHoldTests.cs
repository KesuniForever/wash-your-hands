using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>Tests for props held in a hand: the attendant's broom in the intro (Khelda, 28 Nov 2026).</summary>
    public class PropHoldTests
    {
        private const float Eps = 1e-4f;

        // Broom: from the pivot, the handle reaches 0.45 m up to its top end; a fist keeps 0.05 m below it.
        private const float TopReach = 0.45f;
        private const float Margin = 0.05f;
        private const float MaxSlide = 0.45f;

        [Test]
        public void BroomSlide_GroundReachable_KeepsTheGroundSlide()
        {
            Assert.That(PropHold.BroomSlide(-0.1f, 0.15f, TopReach, Margin, MaxSlide), Is.EqualTo(-0.1f).Within(Eps));
        }

        [Test]
        public void BroomSlide_TopFistPastTheTopEnd_TheHandsWin()
        {
            // 28 Nov: the left fist sat 0.37 m above the old handle's top end. The slide that keeps it on the handle is 0.15 - 0.40.
            Assert.That(PropHold.BroomSlide(-0.4f, 0.15f, TopReach, Margin, MaxSlide), Is.EqualTo(-0.25f).Within(Eps));
        }

        [Test]
        public void BroomSlide_AboveTheMost_StopsThere()
        {
            Assert.That(PropHold.BroomSlide(0.8f, 0f, TopReach, Margin, MaxSlide), Is.EqualTo(MaxSlide).Within(Eps));
        }

        [Test]
        public void BroomSlide_HandsNeedMoreThanTheMost_TheHandsWin()
        {
            Assert.That(PropHold.BroomSlide(-1f, 1f, TopReach, Margin, MaxSlide), Is.EqualTo(0.6f).Within(Eps));
        }
    }
}
