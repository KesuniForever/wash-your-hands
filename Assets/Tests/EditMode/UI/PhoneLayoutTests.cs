using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>Tests for the phone body rectangle (design/ux/ui-theme-refresh.md §5.3): it ends at 70 % of the height.</summary>
    public class PhoneLayoutTests
    {
        [Test]
        public void Phone_1080_EndsAtSeventyPercent()
        {
            RectF r = PhoneLayout.Body(1920f, 1080f);
            Assert.That(r.Y, Is.EqualTo(54f).Within(0.01f));
            Assert.That(r.Y + r.H, Is.EqualTo(756f).Within(0.01f));
            Assert.That(r.W, Is.EqualTo(702f * 0.48f).Within(0.01f));
            Assert.That(r.X + r.W * 0.5f, Is.EqualTo(960f).Within(0.01f));
        }

        [Test]
        public void Phone_NarrowScreen_StaysInsideAndKeepsItsShape()
        {
            RectF r = PhoneLayout.Body(300f, 1080f);
            Assert.That(r.X, Is.GreaterThanOrEqualTo(0f));
            Assert.That(r.X + r.W, Is.LessThanOrEqualTo(300f));
            Assert.That(r.W / r.H, Is.EqualTo(PhoneLayout.Aspect).Within(0.001f));
            Assert.That(r.Y, Is.EqualTo(54f).Within(0.01f));
        }

        [Test]
        public void Phone_720_ScalesWithHeight()
        {
            Assert.That(PhoneLayout.Body(1280f, 720f).H, Is.EqualTo(468f).Within(0.01f));
        }
    }
}
