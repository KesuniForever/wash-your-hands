using NUnit.Framework;
using WashYourHands.World;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// When a body's walk shows (<see cref="WalkRules.Walking"/>). Khelda's playtest, 28 Nov 2026:
    /// Bauica stood up on her scooter as it slowed to park, because the walk saw her body move.
    /// </summary>
    public class WalkRulesTests
    {
        private const float StopSpeed = 0.15f;
        private const float StartAfter = 0.12f;

        [Test]
        public void Walking_StandingStill_StaysStill()
        {
            Assert.IsFalse(WalkRules.Walking(false, 0f, 0f, false, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_MovingLongEnough_Starts()
        {
            Assert.IsTrue(WalkRules.Walking(false, 1.2f, 0.2f, false, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_AShortNudge_DoesNotStart()
        {
            Assert.IsFalse(WalkRules.Walking(false, 1.2f, 0.05f, false, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_StillMoving_KeepsWalking()
        {
            Assert.IsTrue(WalkRules.Walking(true, 1.2f, 0.5f, false, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_SlowsBelowTheStopSpeed_Stops()
        {
            Assert.IsFalse(WalkRules.Walking(true, 0.1f, 0f, false, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_CarriedAtWalkingSpeed_NeverStarts()
        {
            // The scooter slowing to park moves her body at walking speed for over a second.
            Assert.IsFalse(WalkRules.Walking(false, 1.2f, 1.5f, true, StopSpeed, StartAfter));
        }

        [Test]
        public void Walking_CarriedWhileWalking_Stops()
        {
            Assert.IsFalse(WalkRules.Walking(true, 1.2f, 1.5f, true, StopSpeed, StartAfter));
        }
    }
}
