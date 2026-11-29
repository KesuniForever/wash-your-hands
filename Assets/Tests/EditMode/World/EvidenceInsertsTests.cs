using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// The busted ending cuts to the thing each evidence line names (Khelda's playtest no. 20, 30 Nov 2026):
    /// "kalau CCTV diomongin, shot ke CCTV", the locker for the locker, "visualnya jangan kayak ngeliatin mukanya
    /// Bawika mulu". The keys are the ones LastNightDirector reads out (Evidence() and the confront lines).
    /// </summary>
    public class EvidenceInsertsTests
    {
        private const float Min = 2.5f;
        private const float PageAfter = 1.4f;

        [TestCase("evidence.ln.footage", EvidenceShot.Cctv)]
        [TestCase("evidence.ln.seen_cctv", EvidenceShot.Cctv)]
        [TestCase("evidence.ln.bag", EvidenceShot.BauicaLocker)]
        [TestCase("evidence.ln.seen_locker", EvidenceShot.BauicaLocker)]
        [TestCase("evidence.ln.bag_carried", EvidenceShot.BauicaHands)]
        [TestCase("evidence.ln.seen_bag", EvidenceShot.BauicaHands)]
        [TestCase("evidence.ln.kate_locker", EvidenceShot.KateLocker)]
        [TestCase("evidence.ln.seen_kate_locker", EvidenceShot.KateLocker)]
        [TestCase("evidence.ln.attendance", EvidenceShot.AttendanceBook)]
        [TestCase("evidence.ln.pouch", EvidenceShot.Pouch)]
        [TestCase("evidence.ln.seen_pouch", EvidenceShot.Pouch)]
        [TestCase("evidence.ln.suspicion", EvidenceShot.Gerald)]
        public void EveryEvidenceLine_CutsToTheThingItNames(string key, EvidenceShot expected)
        {
            Assert.That(EvidenceInserts.For(key), Is.EqualTo(expected));
        }

        [TestCase("evidence.ln.sales_line")]
        [TestCase("")]
        [TestCase(null)]
        public void ALineWithNoThingOfItsOwn_StaysOnBauicasFace(string key)
        {
            Assert.That(EvidenceInserts.For(key), Is.EqualTo(EvidenceShot.BauicaFace));
        }

        [Test]
        public void OnlyTheDocuments_GoOnToTheirPage()
        {
            foreach (EvidenceShot shot in System.Enum.GetValues(typeof(EvidenceShot)))
            {
                bool document = shot == EvidenceShot.Cctv || shot == EvidenceShot.AttendanceBook;
                Assert.That(EvidenceInserts.HasPage(shot), Is.EqualTo(document), shot.ToString());
            }
        }

        [Test]
        public void AThing_StaysOnScreenForTheLine_AtLeastTheMinimum()
        {
            Assert.That(EvidenceInserts.Split(EvidenceShot.KateLocker, 3.2f, Min, PageAfter), Is.EqualTo((3.2f, 0f)));
            Assert.That(EvidenceInserts.Split(EvidenceShot.Pouch, 1.0f, Min, PageAfter), Is.EqualTo((Min, 0f)));
        }

        [Test]
        public void ADocument_CutsToItsPage_AfterABeatOnTheThing()
        {
            var (onThing, onPage) = EvidenceInserts.Split(EvidenceShot.AttendanceBook, 4f, Min, PageAfter);
            Assert.That(onThing, Is.EqualTo(PageAfter));
            Assert.That(onPage, Is.EqualTo(4f - PageAfter).Within(1e-5f));
        }

        [Test]
        public void AShortDocumentLine_SplitsItsTimeInHalf()
        {
            var (onThing, onPage) = EvidenceInserts.Split(EvidenceShot.Cctv, 1.0f, Min, PageAfter);
            Assert.That(onThing, Is.EqualTo(Min * 0.5f));
            Assert.That(onPage, Is.EqualTo(Min * 0.5f));
        }
    }
}
