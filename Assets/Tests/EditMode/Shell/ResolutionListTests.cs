using System.Collections.Generic;
using NUnit.Framework;

namespace WashYourHands.Shell.Tests
{
    /// <summary>Tests for the Resolution selector list (design/ux/main-menu-settings.md §5.5, §6.2).</summary>
    public class ResolutionListTests
    {
        private static readonly ScreenSize Desktop = new ScreenSize(1920, 1080);
        private static readonly ScreenSize Minimum = new ScreenSize(1280, 720);
        private static readonly ScreenSize WindowedFallback = new ScreenSize(1280, 720);

        private static List<ScreenSize> Reported() => new List<ScreenSize>
        {
            new ScreenSize(800, 600),
            new ScreenSize(1280, 720),
            new ScreenSize(1920, 1080),
            new ScreenSize(1920, 1080), // same size, another refresh rate
            new ScreenSize(1600, 900),
            new ScreenSize(1280, 1024),
            new ScreenSize(1024, 768),
        };

        [Test]
        public void Build_Fullscreen_DedupsFiltersAndSortsHighToLow()
        {
            List<ScreenSize> list = ResolutionList.Build(Reported(), Desktop, false, Minimum);
            Assert.That(list, Is.EqualTo(new[]
            {
                new ScreenSize(1920, 1080),
                new ScreenSize(1600, 900),
                new ScreenSize(1280, 1024),
                new ScreenSize(1280, 720),
            }));
        }

        [Test]
        public void Build_Windowed_DropsSizesAtOrAboveTheDesktop()
        {
            List<ScreenSize> list = ResolutionList.Build(Reported(), Desktop, true, Minimum);
            Assert.That(list, Has.No.Member(new ScreenSize(1920, 1080)));
            Assert.That(list[0], Is.EqualTo(new ScreenSize(1600, 900)));
        }

        [Test]
        public void Build_NothingLargeEnough_IsEmpty()
        {
            var small = new List<ScreenSize> { new ScreenSize(800, 600) };
            Assert.That(ResolutionList.Build(small, Desktop, false, Minimum), Is.Empty);
        }

        [Test]
        public void Choose_SwitchingToWindowedFromNative_Picks1280x720()
        {
            List<ScreenSize> windowed = ResolutionList.Build(Reported(), Desktop, true, Minimum);
            Assert.That(ResolutionList.Choose(windowed, Desktop, WindowedFallback), Is.EqualTo(new ScreenSize(1280, 720)));
        }

        [Test]
        public void Choose_KeepsAnAvailableSize()
        {
            List<ScreenSize> list = ResolutionList.Build(Reported(), Desktop, false, Minimum);
            Assert.That(ResolutionList.Choose(list, new ScreenSize(1600, 900), WindowedFallback), Is.EqualTo(new ScreenSize(1600, 900)));
        }

        [Test]
        public void Choose_NeitherAvailable_PicksTheLargest()
        {
            var list = new List<ScreenSize> { new ScreenSize(1600, 900), new ScreenSize(1366, 768) };
            Assert.That(ResolutionList.Choose(list, Desktop, WindowedFallback), Is.EqualTo(new ScreenSize(1600, 900)));
        }

        [Test]
        public void IndexOf_MissingSize_IsMinusOne()
        {
            List<ScreenSize> list = ResolutionList.Build(Reported(), Desktop, false, Minimum);
            Assert.That(ResolutionList.IndexOf(list, new ScreenSize(2560, 1440)), Is.EqualTo(-1));
        }
    }
}
