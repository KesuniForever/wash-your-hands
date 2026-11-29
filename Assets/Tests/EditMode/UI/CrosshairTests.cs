using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>
    /// Tests for the crosshair (Khelda's playtest no. 9, 29 Nov 2026): a small dot that grows into a ring over
    /// something usable, with no "[Left click] …" text.
    /// </summary>
    public class CrosshairTests
    {
        [Test]
        public void Size_OffTarget_IsTheDot()
        {
            Assert.That(Crosshair.Size(0f, 1f), Is.EqualTo(Crosshair.DotPx).Within(0.001f));
        }

        [Test]
        public void Size_OnTarget_IsTheRing()
        {
            Assert.That(Crosshair.Size(1f, 1f), Is.EqualTo(Crosshair.RingPx).Within(0.001f));
        }

        [Test]
        public void Size_ScalesWithTheScreen()
        {
            Assert.That(Crosshair.Size(1f, 2f), Is.EqualTo(Crosshair.RingPx * 2f).Within(0.001f));
        }

        [Test]
        public void Blend_HalfTheGrowTime_IsHalfway()
        {
            Assert.That(Crosshair.Blend(0f, true, Crosshair.GrowSeconds * 0.5f), Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void Blend_StopsAtTheRing()
        {
            Assert.That(Crosshair.Blend(0f, true, 10f), Is.EqualTo(1f));
        }

        [Test]
        public void Blend_StopsAtTheDot()
        {
            Assert.That(Crosshair.Blend(1f, false, 10f), Is.EqualTo(0f));
        }
    }
}
