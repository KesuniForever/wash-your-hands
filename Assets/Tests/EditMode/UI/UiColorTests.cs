using NUnit.Framework;
using UnityEngine;

namespace WashYourHands.UI.Tests
{
    /// <summary>
    /// Tests for the WebGL IMGUI tint fix (Khelda, 1 Dec 2026: the menu shade and the black fades showed white
    /// in the browser). Outside the WebGL player the tint must pass through unchanged, so Windows looks as before.
    /// </summary>
    public class UiColorTests
    {
        private static readonly Color MenuShade = new Color(0.0745f, 0.0745f, 0.0706f, 0.93f);

        [Test]
        public void Fix_InTheEditor_ReturnsTheSameColour()
        {
            Color fixedColour = UiColor.Fix(MenuShade);
            Assert.That(fixedColour.r, Is.EqualTo(MenuShade.r).Within(1e-6f));
            Assert.That(fixedColour.g, Is.EqualTo(MenuShade.g).Within(1e-6f));
            Assert.That(fixedColour.b, Is.EqualTo(MenuShade.b).Within(1e-6f));
        }

        [Test]
        public void LinearBlend_InTheEditor_IsFalse()
        {
            Assert.That(UiColor.LinearBlend, Is.False);
        }

        [Test]
        public void Fix_KeepsAlpha()
        {
            Assert.That(UiColor.Fix(MenuShade).a, Is.EqualTo(MenuShade.a).Within(1e-6f));
        }
    }
}
