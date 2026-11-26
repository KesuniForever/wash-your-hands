using NUnit.Framework;

namespace WashYourHands.DebugTools.Tests
{
    /// <summary>Tests for the debug menu's speed steps (design/quick-specs/debug-mode-2026-11-25.md).</summary>
    public class TimeScaleStepsTests
    {
        private static readonly float[] Steps = { 0.1f, 0.25f, 0.5f, 1f, 2f, 4f, 8f };

        [Test]
        public void FasterFromNormal_GoesToTwo()
        {
            Assert.That(TimeScaleSteps.Faster(1f, Steps), Is.EqualTo(2f));
        }

        [Test]
        public void SlowerFromNormal_GoesToHalf()
        {
            Assert.That(TimeScaleSteps.Slower(1f, Steps), Is.EqualTo(0.5f));
        }

        [Test]
        public void FasterAtTop_StaysAtTop()
        {
            Assert.That(TimeScaleSteps.Faster(8f, Steps), Is.EqualTo(8f));
        }

        [Test]
        public void SlowerAtBottom_StaysAtBottom()
        {
            Assert.That(TimeScaleSteps.Slower(0.1f, Steps), Is.EqualTo(0.1f));
        }

        [Test]
        public void BetweenSteps_SnapsToTheNeighbours()
        {
            // 3× (e.g. left by a fast-forward) is between 2× and 4×.
            Assert.That(TimeScaleSteps.Faster(3f, Steps), Is.EqualTo(4f));
            Assert.That(TimeScaleSteps.Slower(3f, Steps), Is.EqualTo(2f));
        }

        [Test]
        public void UnsortedSteps_StillStepInOrder()
        {
            float[] unsorted = { 4f, 0.5f, 1f, 2f };
            Assert.That(TimeScaleSteps.Faster(1f, unsorted), Is.EqualTo(2f));
            Assert.That(TimeScaleSteps.Slower(1f, unsorted), Is.EqualTo(0.5f));
        }

        [Test]
        public void NoSteps_KeepsCurrentSpeed()
        {
            Assert.That(TimeScaleSteps.Faster(1.5f, new float[0]), Is.EqualTo(1.5f));
            Assert.That(TimeScaleSteps.Slower(1.5f, null), Is.EqualTo(1.5f));
        }
    }
}
