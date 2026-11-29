using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>
    /// Tests for the phone body rectangle (design/ux/ui-theme-refresh.md §5.3): centred on screen, from 20 % to 80 % of
    /// the height (Khelda's playtest no. 7, 29 Nov 2026).
    /// </summary>
    public class PhoneLayoutTests
    {
        [Test]
        public void Phone_1080_IsCentredFromTwentyToEightyPercent()
        {
            RectF r = PhoneLayout.Body(1920f, 1080f);
            Assert.That(r.Y, Is.EqualTo(216f).Within(0.01f));
            Assert.That(r.Y + r.H, Is.EqualTo(864f).Within(0.01f));
            Assert.That(r.W, Is.EqualTo(648f * 0.48f).Within(0.01f));
            Assert.That(r.X + r.W * 0.5f, Is.EqualTo(960f).Within(0.01f));
            Assert.That(r.Y + r.H * 0.5f, Is.EqualTo(540f).Within(0.01f));
        }

        [Test]
        public void Phone_NarrowScreen_StaysInsideKeepsItsShapeAndCentre()
        {
            RectF r = PhoneLayout.Body(300f, 1080f);
            Assert.That(r.X, Is.GreaterThanOrEqualTo(0f));
            Assert.That(r.X + r.W, Is.LessThanOrEqualTo(300f));
            Assert.That(r.W / r.H, Is.EqualTo(PhoneLayout.Aspect).Within(0.001f));
            Assert.That(r.Y + r.H * 0.5f, Is.EqualTo(540f).Within(0.01f));
        }

        [Test]
        public void Phone_720_ScalesWithHeight()
        {
            Assert.That(PhoneLayout.Body(1280f, 720f).H, Is.EqualTo(432f).Within(0.01f));
        }

        [Test]
        public void Phone_UltraWide_IsCentredAndSizedByHeight()
        {
            RectF r = PhoneLayout.Body(2560f, 1080f);
            Assert.That(r.H, Is.EqualTo(648f).Within(0.01f));
            Assert.That(r.X + r.W * 0.5f, Is.EqualTo(1280f).Within(0.01f));
        }
    }
}
