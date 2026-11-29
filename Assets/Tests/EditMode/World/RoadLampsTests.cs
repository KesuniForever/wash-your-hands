using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// Tests for where the intro road's median lamps stand: the code lights them and the painted
    /// dressing (Khelda's playtest no. 2, 29 Nov 2026) puts a lamp post under each light, so both
    /// read the same positions.
    /// </summary>
    public class RoadLampsTests
    {
        private const float Tolerance = 0.0001f;

        [Test]
        public void Along_StartsAtTheFirstLampOnTheRoad()
        {
            var lamps = RoadLamps.Along(2f, 12f, -60f, 230f);

            Assert.That(lamps[0], Is.EqualTo(-58f).Within(Tolerance));
        }

        [Test]
        public void Along_PassesThroughTheGivenLamp()
        {
            var lamps = RoadLamps.Along(2f, 12f, -60f, 230f);

            Assert.That(lamps, Has.Some.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void Along_StopsBeforeTheEndOfTheRoad()
        {
            var lamps = RoadLamps.Along(2f, 12f, -60f, 230f);

            Assert.That(lamps.Count, Is.EqualTo(24));
            Assert.That(lamps[lamps.Count - 1], Is.EqualTo(218f).Within(Tolerance));
        }

        [Test]
        public void Along_LampOnTheStart_IsIncluded()
        {
            var lamps = RoadLamps.Along(0f, 10f, 0f, 30f);

            Assert.That(lamps, Is.EqualTo(new[] { 0f, 10f, 20f }).Within(Tolerance));
        }

        [Test]
        public void Along_NoSpacing_GivesNoLamps()
        {
            Assert.That(RoadLamps.Along(2f, 0f, -60f, 230f), Is.Empty);
        }

        [Test]
        public void Nearest_PicksTheClosestLamp()
        {
            var lamps = RoadLamps.Along(2f, 12f, -60f, 230f);

            Assert.That(RoadLamps.Nearest(lamps, 31f), Is.EqualTo(26f).Within(Tolerance));
        }

        [Test]
        public void Nearest_NoLamps_IsNotANumber()
        {
            Assert.That(float.IsNaN(RoadLamps.Nearest(new float[0], 26f)), Is.True);
        }
    }
}
