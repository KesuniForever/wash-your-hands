using NUnit.Framework;

namespace WashYourHands.DebugTools.Tests
{
    /// <summary>
    /// Tests for how the debug menu reads the running cutscene from the directors' beats and which
    /// one it restarts (design/quick-specs/debug-mode-2026-11-25.md).
    /// </summary>
    public class CutsceneTrackerTests
    {
        [TestCase(true, "-", "-", DebugScene.Intro)]
        [TestCase(false, "cutscene", "-", DebugScene.Day2Cutscene)]
        [TestCase(false, "to night 2", "family", DebugScene.Family)]
        [TestCase(false, null, "owner on his way", DebugScene.OwnerVisit)]
        [TestCase(false, null, "owner here", DebugScene.OwnerVisit)]
        [TestCase(false, null, "confrontation", DebugScene.EndingConfront)]
        [TestCase(false, null, "ending: caught", DebugScene.EndingCaught)]
        [TestCase(false, null, "ending: escaped", DebugScene.EndingEscaped)]
        [TestCase(false, null, "ending: confessed", DebugScene.EndingConfessed)]
        [TestCase(false, "kate counts stock", "chain", DebugScene.None)]
        [TestCase(false, null, null, DebugScene.None)]
        public void FromBeats_MapsEachBeatToItsScene(bool introRunning, string day2Beat, string lastNightBeat, DebugScene expected)
        {
            Assert.That(SceneDetector.FromBeats(introRunning, day2Beat, lastNightBeat), Is.EqualTo(expected));
        }

        [Test]
        public void SceneSeenInGame_BecomesCurrentWithItsStartTime()
        {
            // Arrange
            var tracker = new CutsceneTracker();

            // Act
            tracker.Observe(DebugScene.None, 0f);
            tracker.Observe(DebugScene.Family, 12f);

            // Assert
            Assert.That(tracker.Current, Is.EqualTo(DebugScene.Family));
            Assert.That(tracker.Running, Is.EqualTo(DebugScene.Family));
            Assert.That(tracker.StartedAt, Is.EqualTo(12f));
        }

        [Test]
        public void SceneEnds_StaysCurrentForRestart()
        {
            // Arrange
            var tracker = new CutsceneTracker();
            tracker.Observe(DebugScene.Day2Cutscene, 5f);

            // Act
            tracker.Observe(DebugScene.None, 40f);

            // Assert
            Assert.That(tracker.Running, Is.EqualTo(DebugScene.None));
            Assert.That(tracker.Current, Is.EqualTo(DebugScene.Day2Cutscene));
        }

        [Test]
        public void CaughtMorningAfterConfrontation_StaysTheConfrontation()
        {
            // Arrange
            var tracker = new CutsceneTracker();
            tracker.Observe(DebugScene.EndingConfront, 1f);

            // Act
            tracker.Observe(DebugScene.EndingCaught, 9f);

            // Assert
            Assert.That(tracker.Current, Is.EqualTo(DebugScene.EndingConfront));
            Assert.That(tracker.StartedAt, Is.EqualTo(1f));
        }

        [Test]
        public void StartedFromMenu_KeepsThroughTheScenesOnTheWay()
        {
            // Arrange: the menu starts the confrontation; the owner's visit plays first.
            var tracker = new CutsceneTracker();
            tracker.Started(DebugScene.EndingConfront, 0f);

            // Act
            tracker.Observe(DebugScene.None, 0.5f);
            tracker.Observe(DebugScene.OwnerVisit, 3f);
            tracker.Observe(DebugScene.EndingConfront, 20f);
            tracker.Observe(DebugScene.EndingCaught, 30f);

            // Assert: still the confrontation, timed from when it really began.
            Assert.That(tracker.Current, Is.EqualTo(DebugScene.EndingConfront));
            Assert.That(tracker.StartedAt, Is.EqualTo(20f));
        }

        [Test]
        public void StartedSceneOver_LetsTheNextSceneTakeOver()
        {
            // Arrange
            var tracker = new CutsceneTracker();
            tracker.Started(DebugScene.Day2Cutscene, 0f);
            tracker.Observe(DebugScene.Day2Cutscene, 1f);
            tracker.Observe(DebugScene.None, 30f);

            // Act: later, the last night's family arrives.
            tracker.Observe(DebugScene.Family, 200f);

            // Assert
            Assert.That(tracker.Current, Is.EqualTo(DebugScene.Family));
        }
    }
}
