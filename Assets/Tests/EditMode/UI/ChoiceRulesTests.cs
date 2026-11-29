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
        public void FitPx_MinAboveBase_StaysAtBase()
        {
            Assert.That(ChoiceRules.FitPx(2000f, 450f, 20, 24), Is.EqualTo(20));
        }

        [Test]
        public void FitPx_NoRoom_GoesToMin()
        {
            Assert.That(ChoiceRules.FitPx(300f, 0f, 32, 24), Is.EqualTo(24));
        }

        [Test]
        public void FitPx_ExactFit_KeepsBase()
        {
            Assert.That(ChoiceRules.FitPx(450f, 450f, 32, 24), Is.EqualTo(32));
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SlotAt_MatchesSlots(int count)
        {
            ChoiceSlot[] slots = ChoiceRules.Slots(count);
            for (int i = 0; i < count; i++) Assert.That(ChoiceRules.SlotAt(count, i), Is.EqualTo(slots[i]));
        }

        [Test]
        public void SlotAt_OutsideTheCount_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ChoiceRules.SlotAt(2, 2));
        }

        private static KeyState[] Keys(ChoiceSlot slot, bool down, bool fresh)
        {
            var keys = new KeyState[4];
            keys[(int)slot] = new KeyState(down, fresh);
            return keys;
        }

        [Test]
        public void PickSlot_HeldKey_NeverPicksNorMovesFocus()
        {
            int focus = 2;
            Assert.That(ChoiceRules.PickSlot(4, Keys(ChoiceSlot.Up, true, false), 10.0, 15.0, ref focus), Is.EqualTo(-1));
            Assert.That(focus, Is.EqualTo(2));
        }

        [Test]
        public void PickSlot_FreshAfterDelay_PicksAndFocusesThatOption()
        {
            int focus = -1;
            Assert.That(ChoiceRules.PickSlot(3, Keys(ChoiceSlot.Left, true, true), 10.0, 10.5, ref focus), Is.EqualTo(0));
            Assert.That(focus, Is.EqualTo(0));
        }

        [Test]
        public void PickSlot_TapDownAndUpInOneFrame_StillPicks()
        {
            int focus = -1;
            Assert.That(ChoiceRules.PickSlot(4, Keys(ChoiceSlot.Right, false, true), 10.0, 11.0, ref focus), Is.EqualTo(2));
        }

        [Test]
        public void PickSlot_FreshInsideDelay_OnlyFocuses()
        {
            int focus = -1;
            Assert.That(ChoiceRules.PickSlot(4, Keys(ChoiceSlot.Down, true, true), 10.0, 10.1, ref focus), Is.EqualTo(-1));
            Assert.That(focus, Is.EqualTo(3));
        }

        [Test]
        public void PickSlot_SlotNotShown_IsIgnored()
        {
            int focus = -1;
            Assert.That(ChoiceRules.PickSlot(2, Keys(ChoiceSlot.Up, true, true), 10.0, 11.0, ref focus), Is.EqualTo(-1));
            Assert.That(focus, Is.EqualTo(-1));
        }

        [Test]
        public void FocusAfterMouse_RestingMouse_KeepsKeyboardFocus()
        {
            Assert.That(ChoiceRules.FocusAfterMouse(0, false, 2), Is.EqualTo(0));
        }

        [Test]
        public void FocusAfterMouse_MovedOntoABar_TakesIt()
        {
            Assert.That(ChoiceRules.FocusAfterMouse(0, true, 2), Is.EqualTo(2));
        }

        [Test]
        public void FocusAfterMouse_MovedOffEveryBar_Clears()
        {
            Assert.That(ChoiceRules.FocusAfterMouse(2, true, -1), Is.EqualTo(-1));
        }

        private static float TenPerChar(string s) => s.Length * 10f;

        [Test]
        public void Ellipsize_Fits_StaysWhole()
        {
            Assert.That(ChoiceRules.Ellipsize("abcd", TenPerChar, 40f), Is.EqualTo("abcd"));
        }

        [Test]
        public void Ellipsize_TooLong_CutsAndEndsInEllipsis()
        {
            Assert.That(ChoiceRules.Ellipsize("abcdefgh", TenPerChar, 55f), Is.EqualTo("abcd…"));
        }

        [Test]
        public void Ellipsize_CutAtASpace_TrimsIt()
        {
            Assert.That(ChoiceRules.Ellipsize("ab cdef", TenPerChar, 45f), Is.EqualTo("ab…"));
        }

        [Test]
        public void Ellipsize_OneCharWiderThanTheBar_KeepsItsFirstChar()
        {
            Assert.That(ChoiceRules.Ellipsize("WW", TenPerChar, 5f), Is.EqualTo("W…"));
        }

        [Test]
        public void Ellipsize_Empty_StaysEmpty()
        {
            Assert.That(ChoiceRules.Ellipsize(string.Empty, TenPerChar, 5f), Is.EqualTo(string.Empty));
        }

        [Test]
        public void HandOverLabel_RoundTrips()
        {
            string label = ChoiceRules.HandOverLabel("item.kloravin.name");
            Assert.That(ChoiceRules.TryHandOver(label, out string drug), Is.True);
            Assert.That(drug, Is.EqualTo("item.kloravin.name"));
        }

        [Test]
        public void HandOverLabel_PlainKey_IsNotOne()
        {
            Assert.That(ChoiceRules.TryHandOver("choice.leave_be", out _), Is.False);
            Assert.That(ChoiceRules.TryHandOver("choice.hand_over_group", out _), Is.False);
            Assert.That(ChoiceRules.TryHandOver("choice.hand_over", out _), Is.False);
            Assert.That(ChoiceRules.TryHandOver(null, out _), Is.False);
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

        [TestCase(null)]
        [TestCase("")]
        public void TitleSpeaker_NobodyNamed_IsTheProtagonistsThought(string speaker)
        {
            Assert.That(ChoiceRules.TitleSpeaker(speaker, "speaker.bauica_thought"), Is.EqualTo("speaker.bauica_thought"));
        }

        [Test]
        public void TitleSpeaker_SomeoneNamed_IsThem()
        {
            Assert.That(ChoiceRules.TitleSpeaker("speaker.customer", "speaker.bauica_thought"), Is.EqualTo("speaker.customer"));
        }
    }
}
