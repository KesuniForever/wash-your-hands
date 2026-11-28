using System.Linq;
using NUnit.Framework;

namespace WashYourHands.UI.Tests
{
    /// <summary>
    /// Tests for the glyph fallback sets and the run splitter (design/ux/ui-theme-refresh.md §3, §5.1):
    /// characters Gamelo or Identification 05C lack are drawn with Kind Sans.
    /// </summary>
    public class FontGlyphsTests
    {
        [Test]
        public void Gamelo_FallsBackOnlyForTheMiddleDot()
        {
            Assert.That("MALAM 1 · 21.00".Where(c => FontGlyphs.Needs(c, FontGlyphs.GameloMissing)), Is.EqualTo(new[] { '·' }));
        }

        [Test]
        public void Identification_FallsBackForHyphenDotAndApostrophe()
        {
            Assert.That("SAHAJA 24-HOUR PHARMACY · SO THEY'RE CLEAN".Where(c => FontGlyphs.Needs(c, FontGlyphs.IdentificationMissing)).Distinct(),
                Is.EquivalentTo(new[] { '-', '·', '\'' }));
        }

        [Test]
        public void Identification_KeepsCommaDigitsAndFullStop()
        {
            Assert.That("MONDAY, 9 MARCH 21.00".Any(c => FontGlyphs.Needs(c, FontGlyphs.IdentificationMissing)), Is.False);
        }

        [Test]
        public void NullOrEmptySet_NeverFallsBack()
        {
            Assert.That(FontGlyphs.Needs('·', null), Is.False);
            Assert.That(FontGlyphs.Needs('·', ""), Is.False);
        }

        [Test]
        public void Runs_SplitAroundFallbackGlyphs()
        {
            Assert.That(FontGlyphs.Runs("MALAM 1 · 21.00", FontGlyphs.GameloMissing),
                Is.EqualTo(new[] { ("MALAM 1 ", false), ("·", true), (" 21.00", false) }));
        }

        [Test]
        public void Runs_MergeNeighbouringFallbackGlyphs()
        {
            Assert.That(FontGlyphs.Runs("A-:B", FontGlyphs.IdentificationMissing),
                Is.EqualTo(new[] { ("A", false), ("-:", true), ("B", false) }));
        }

        [Test]
        public void Runs_AllFallback_IsOneFallbackRun()
        {
            Assert.That(FontGlyphs.Runs("·", FontGlyphs.GameloMissing), Is.EqualTo(new[] { ("·", true) }));
        }

        [Test]
        public void Runs_StartingOnAFallbackGlyph_SplitsAfterIt()
        {
            Assert.That(FontGlyphs.Runs("“A", FontGlyphs.GameloMissing), Is.EqualTo(new[] { ("“", true), ("A", false) }));
        }

        [Test]
        public void Runs_NoMissingSet_IsOnePrimaryRun()
        {
            Assert.That(FontGlyphs.Runs("A·B", null), Is.EqualTo(new[] { ("A·B", false) }));
        }

        [Test]
        public void Runs_NullOrEmptyText_IsEmpty()
        {
            Assert.That(FontGlyphs.Runs(null, FontGlyphs.GameloMissing), Is.Empty);
            Assert.That(FontGlyphs.Runs("", FontGlyphs.GameloMissing), Is.Empty);
        }
    }
}
