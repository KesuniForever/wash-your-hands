using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// Tests for the grind beat at the mortar (Khelda's playtest no. 10, 29 Nov 2026): fade to black, hold black with
    /// the grinding sound, fade back; the sound dies away with the last fade.
    /// </summary>
    public class BlackoutBeatTests
    {
        private const float FadeIn = 0.5f;
        private const float Hold = 3f;
        private const float FadeOut = 0.5f;

        private static readonly BlackoutBeat Beat = new BlackoutBeat(FadeIn, Hold, FadeOut);

        [Test]
        public void Total_IsTheThreeParts()
        {
            Assert.That(Beat.Total, Is.EqualTo(4f).Within(0.0001f));
        }

        [TestCase(0f, 0f)]
        [TestCase(0.25f, 0.5f)]
        [TestCase(0.5f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(3.5f, 1f)]
        [TestCase(3.75f, 0.5f)]
        [TestCase(4f, 0f)]
        [TestCase(9f, 0f)]
        public void Black_FadesInHoldsAndFadesOut(float t, float expected)
        {
            Assert.That(Beat.Black(t), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(0f, 1f)]
        [TestCase(2f, 1f)]
        [TestCase(3.5f, 1f)]
        [TestCase(3.75f, 0.5f)]
        [TestCase(4f, 0f)]
        public void Volume_FullUntilTheLastFadeThenDiesAway(float t, float expected)
        {
            Assert.That(Beat.Volume(t), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void ZeroFades_CutStraightToBlackAndBack()
        {
            var cut = new BlackoutBeat(0f, 2f, 0f);
            Assert.That(cut.Black(0f), Is.EqualTo(1f));
            Assert.That(cut.Black(2f), Is.EqualTo(0f));
        }
    }
}
