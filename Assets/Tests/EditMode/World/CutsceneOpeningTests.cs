using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// Tests for the cutscene camera's opening shot (Khelda's playtest no. 18, 29 Nov 2026): the camera turns on
    /// already framed on the first beat's shot, never at a pose nothing has set yet.
    /// </summary>
    public class CutsceneOpeningTests
    {
        private enum Shot { Wide, OverKate, OverCustomer, Two }

        [Test]
        public void FirstShot_IsTheFirstBeatsShot()
        {
            var beats = new[] { Shot.OverKate, Shot.OverCustomer, Shot.Two };
            Assert.That(CutsceneOpening.FirstShot(beats, Shot.Wide), Is.EqualTo(Shot.OverKate));
        }

        [Test]
        public void FirstShot_FollowsTheBeats_WhenTheyOpenElsewhere()
        {
            var beats = new[] { Shot.Two, Shot.OverKate };
            Assert.That(CutsceneOpening.FirstShot(beats, Shot.Wide), Is.EqualTo(Shot.Two));
        }

        [Test]
        public void FirstShot_WithNoBeats_IsTheFallback()
        {
            Assert.That(CutsceneOpening.FirstShot(new Shot[0], Shot.Wide), Is.EqualTo(Shot.Wide));
            Assert.That(CutsceneOpening.FirstShot<Shot>(null, Shot.Wide), Is.EqualTo(Shot.Wide));
        }
    }
}
