using NUnit.Framework;

namespace WashYourHands.World.Tests
{
    /// <summary>
    /// Tests for picking one of a prop's painted prints by its text key: the owner's note on the
    /// back-room wall has a print per wording (Khelda's playtest, 29 Nov 2026).
    /// </summary>
    public class PrintChoiceTests
    {
        private static readonly string[] NoteKeys = { "world.sticky", "world.sticky.ln", "world.sticky.ln_high" };

        [Test]
        public void IndexOf_KnownKey_ReturnsItsPrint()
        {
            Assert.That(PrintChoice.IndexOf(NoteKeys, "world.sticky.ln_high"), Is.EqualTo(2));
        }

        [Test]
        public void IndexOf_UnknownKey_FallsBackToTheFirstPrint()
        {
            Assert.That(PrintChoice.IndexOf(NoteKeys, "world.sticky.other"), Is.EqualTo(0));
        }

        [Test]
        public void IndexOf_NoKey_FallsBackToTheFirstPrint()
        {
            Assert.That(PrintChoice.IndexOf(NoteKeys, null), Is.EqualTo(0));
        }

        [Test]
        public void IndexOf_NoPrints_ReturnsMinusOne()
        {
            Assert.That(PrintChoice.IndexOf(new string[0], "world.sticky"), Is.EqualTo(-1));
        }

        [Test]
        public void UsesIndonesian_OnlyForIndonesian()
        {
            Assert.That(PrintChoice.UsesIndonesian("id"), Is.True);
            Assert.That(PrintChoice.UsesIndonesian("en"), Is.False);
            Assert.That(PrintChoice.UsesIndonesian(null), Is.False);
        }
    }
}
