using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// The family QTE on the last night gets longer and faster (Khelda's playtest no. 24, 30 Nov 2026):
    /// "makin lama makin cepet tp jangan cepet banget yang bikin player kalah terus ... tambah 4 lg".
    /// The first key keeps its own time, then each key is given a little less than the one before,
    /// down to a floor the player can still meet.
    /// </summary>
    public class QteTimingTests
    {
        private const float First = 2f;
        private const float Start = 1.2f;
        private const float End = 0.8f;

        [Test]
        public void FirstKey_KeepsItsOwnTime()
        {
            Assert.That(QteTiming.KeySeconds(0, 10, First, Start, End), Is.EqualTo(First));
        }

        [Test]
        public void SecondKey_GetsTheStartTime()
        {
            Assert.That(QteTiming.KeySeconds(1, 10, First, Start, End), Is.EqualTo(Start).Within(1e-5f));
        }

        [Test]
        public void LastKey_GetsTheEndTime()
        {
            Assert.That(QteTiming.KeySeconds(9, 10, First, Start, End), Is.EqualTo(End).Within(1e-5f));
        }

        [Test]
        public void EachKeyAfterTheFirst_IsFasterThanTheOneBefore()
        {
            for (int i = 2; i < 10; i++)
                Assert.That(QteTiming.KeySeconds(i, 10, First, Start, End), Is.LessThan(QteTiming.KeySeconds(i - 1, 10, First, Start, End)), $"key {i}");
        }

        [Test]
        public void NoKey_IsFasterThanTheEndTime()
        {
            for (int i = 1; i < 10; i++)
                Assert.That(QteTiming.KeySeconds(i, 10, First, Start, End), Is.GreaterThanOrEqualTo(End - 1e-5f), $"key {i}");
        }

        [Test]
        public void TwoKeyRun_SecondKeyGetsTheStartTime()
        {
            Assert.That(QteTiming.KeySeconds(1, 2, First, Start, End), Is.EqualTo(Start).Within(1e-5f));
        }

        [Test]
        public void Run_ListsEveryKeysTime()
        {
            float[] run = QteTiming.Run(10, First, Start, End);
            Assert.That(run.Length, Is.EqualTo(10));
            Assert.That(run[0], Is.EqualTo(First));
            Assert.That(run[9], Is.EqualTo(End).Within(1e-5f));
        }
    }
}
