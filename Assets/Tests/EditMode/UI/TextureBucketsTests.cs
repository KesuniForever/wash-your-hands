using System.Collections.Generic;
using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>
    /// Tests for the rounded-corner radius buckets: every screen size shares a small, fixed set of corner
    /// textures, and a bucket never rounds up past the radius asked for (it must fit the rectangle).
    /// </summary>
    public class TextureBucketsTests
    {
        [Test]
        public void Radius_SmallStaysExactToThePixel()
        {
            Assert.That(TextureBuckets.Radius(7.4f), Is.EqualTo(7));
        }

        [Test]
        public void Radius_MiddleSnapsDownToFour()
        {
            Assert.That(TextureBuckets.Radius(34.67f), Is.EqualTo(32));
        }

        [Test]
        public void Radius_LargeSnapsDownToEightAndCapsAt96()
        {
            Assert.That(TextureBuckets.Radius(52.5f), Is.EqualTo(48));
            Assert.That(TextureBuckets.Radius(500f), Is.EqualTo(96));
        }

        [Test]
        public void Radius_ZeroOrLess_IsZero()
        {
            Assert.That(TextureBuckets.Radius(-3f), Is.EqualTo(0));
        }

        [Test]
        public void Radius_AcrossEveryScreen_IsASmallSetNeverAboveTheInput()
        {
            var seen = new HashSet<int>();
            for (float px = 0f; px <= 150f; px += 0.05f)
            {
                int r = TextureBuckets.Radius(px);
                Assert.That(r, Is.LessThanOrEqualTo(px + 1e-3f));
                seen.Add(r);
            }

            Assert.That(seen.Count, Is.LessThanOrEqualTo(32));
        }
    }
}
