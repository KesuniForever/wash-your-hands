using System;
using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>Tests for the 4-way choice rules (design/ux/ui-theme-refresh.md §5.2).</summary>
    public class ChoiceRulesTests
    {
        [TestCase(2, new[] { ChoiceSlot.Left, ChoiceSlot.Right })]
        [TestCase(3, new[] { ChoiceSlot.Left, ChoiceSlot.Right, ChoiceSlot.Down })]
        [TestCase(4, new[] { ChoiceSlot.Up, ChoiceSlot.Left, ChoiceSlot.Right, ChoiceSlot.Down })]
        public void Slots_FollowTheCount(int count, ChoiceSlot[] expected)
        {
            Assert.That(ChoiceRules.Slots(count), Is.EqualTo(expected));
        }

        [TestCase(1)]
        [TestCase(5)]
        public void Slots_OutsideTwoToFour_Throws(int count)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoiceRules.Slots(count));
        }

        [TestCase(3, 3, true)]
        [TestCase(3, 2, true)]
        [TestCase(3, 1, false)]
        [TestCase(2, 2, false)]
        public void HandOverGroup_OnlyAboveFour(int handOvers, int others, bool expected)
        {
            Assert.That(ChoiceRules.NeedsHandOverGroup(handOvers, others), Is.EqualTo(expected));
        }

        [Test]
        public void Press_TooSoonAfterOpening_IsIgnored()
        {
            Assert.That(ChoiceRules.AcceptsPress(10.0, 10.2, true), Is.False);
        }

        [Test]
        public void Press_HeldNotFresh_IsIgnored()
        {
            Assert.That(ChoiceRules.AcceptsPress(10.0, 11.0, false), Is.False);
        }

        [Test]
        public void Press_FreshAfterDelay_Counts()
        {
            Assert.That(ChoiceRules.AcceptsPress(10.0, 10.25, true), Is.True);
        }

        [Test]
        public void Late_AtThirtyPercent()
        {
            Assert.That(ChoiceRules.IsLate(0.3f), Is.True);
            Assert.That(ChoiceRules.IsLate(0.31f), Is.False);
        }

        [Test]
        public void FitPx_ShrinksToFit()
        {
            Assert.That(ChoiceRules.FitPx(600f, 450f, 32, 24), Is.EqualTo(24));
        }

        [Test]
        public void FitPx_NeverAboveBase()
        {
            Assert.That(ChoiceRules.FitPx(200f, 450f, 32, 24), Is.EqualTo(32));
        }

        [Test]
        public void FitPx_ClampsToMin()
        {
            Assert.That(ChoiceRules.FitPx(2000f, 450f, 32, 24), Is.EqualTo(24));
        }

        [Test]
        public void FitPx_PartialShrink()
        {
            Assert.That(ChoiceRules.FitPx(500f, 450f, 32, 24), Is.EqualTo(28));
        }

        [Test]
        public void LabelKey_PrefersTheShortKey()
        {
            Func<string, bool> has = k => k == "line.ln.door.a" || k == "line.ln.door.a.short";
            Assert.That(ChoiceRules.LabelKey("line.ln.door.a", has), Is.EqualTo("line.ln.door.a.short"));
        }

        [Test]
        public void LabelKey_WithoutShortKey_KeepsTheKey()
        {
            Func<string, bool> has = k => k == "choice.read_prescription";
            Assert.That(ChoiceRules.LabelKey("choice.read_prescription", has), Is.EqualTo("choice.read_prescription"));
        }

        [Test]
        public void LabelKey_RawText_StaysRaw()
        {
            Func<string, bool> has = k => false;
            Assert.That(ChoiceRules.LabelKey("Kloravin 500 mg", has), Is.EqualTo("Kloravin 500 mg"));
        }

        [Test]
        public void TimedSeconds_CountsTheQuestionAndTheShownLabels()
        {
            // 3 + 0.05 × (100 + 20 + 20) = 10 s.
            Assert.That(ChoiceRules.TimedSeconds(new string('q', 100), new[] { new string('a', 20), new string('b', 20) }), Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void TimedSeconds_ClampsToSixAndTwelve()
        {
            Assert.That(ChoiceRules.TimedSeconds(string.Empty, new[] { "a" }), Is.EqualTo(6f));
            Assert.That(ChoiceRules.TimedSeconds(new string('q', 400), new string[0]), Is.EqualTo(12f));
        }

        [Test]
        public void LabelKey_Empty_StaysEmpty()
        {
            Func<string, bool> has = k => true;
            Assert.That(ChoiceRules.LabelKey(string.Empty, has), Is.EqualTo(string.Empty));
            Assert.That(ChoiceRules.LabelKey(null, has), Is.Null);
        }
    }
}
