using NUnit.Framework;

namespace WashYourHands.Shell.Tests
{
    /// <summary>Tests for column focus and key repeat (design/ux/main-menu-settings.md §7.1, §12).</summary>
    public class MenuNavigationTests
    {
        // Window mode, Resolution, Apply (disabled), VSync, Brightness, swatch (text), Reset.
        private static readonly bool[] DisplayRows = { true, true, false, true, true, false, true };

        [Test]
        public void Move_Down_SkipsTheDisabledApplyRow()
        {
            Assert.That(MenuNavigation.Move(1, 1, DisplayRows), Is.EqualTo(3));
        }

        [Test]
        public void Move_Up_SkipsTheDisabledApplyRow()
        {
            Assert.That(MenuNavigation.Move(3, -1, DisplayRows), Is.EqualTo(1));
        }

        [Test]
        public void Move_WrapsAtBothEnds()
        {
            Assert.That(MenuNavigation.Move(6, 1, DisplayRows), Is.EqualTo(0));
            Assert.That(MenuNavigation.Move(0, -1, DisplayRows), Is.EqualTo(6));
        }

        [Test]
        public void Move_NoSelectableRows_IsMinusOne()
        {
            Assert.That(MenuNavigation.Move(0, 1, new[] { false, false }), Is.EqualTo(-1));
        }

        [Test]
        public void Valid_FallsForwardFromANonSelectableRow()
        {
            Assert.That(MenuNavigation.Valid(2, DisplayRows), Is.EqualTo(3));
            Assert.That(MenuNavigation.Valid(-1, DisplayRows), Is.EqualTo(0));
            Assert.That(MenuNavigation.Valid(4, DisplayRows), Is.EqualTo(4));
        }

        [Test]
        public void KeyRepeat_FiresOnPressThenAfterDelayThenEveryInterval()
        {
            var repeat = new KeyRepeat(0.4, 0.1);
            Assert.That(repeat.Update(true, 0.0), Is.True, "press");
            Assert.That(repeat.Update(true, 0.2), Is.False, "inside the delay");
            Assert.That(repeat.Update(true, 0.4), Is.True, "first repeat at 400 ms");
            Assert.That(repeat.Update(true, 0.45), Is.False);
            Assert.That(repeat.Update(true, 0.5), Is.True, "every 100 ms");
        }

        [Test]
        public void KeyRepeat_ReleaseAndPressAgain_FiresAtOnce()
        {
            var repeat = new KeyRepeat(0.4, 0.1);
            repeat.Update(true, 0.0);
            Assert.That(repeat.Update(false, 0.1), Is.False);
            Assert.That(repeat.Update(true, 0.15), Is.True);
        }

        [Test]
        public void KeyRepeat_LongFrame_DoesNotBurst()
        {
            var repeat = new KeyRepeat(0.4, 0.1);
            repeat.Update(true, 0.0);
            Assert.That(repeat.Update(true, 2.0), Is.True);
            Assert.That(repeat.Update(true, 2.01), Is.False);
        }
    }
}
