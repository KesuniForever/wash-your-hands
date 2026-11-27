using System.Collections.Generic;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Builds the Resolution selector list (design/ux/main-menu-settings.md §5.5): unique sizes,
    /// at least the minimum, high to low; in Windowed only sizes smaller than the desktop.
    /// </summary>
    public static class ResolutionList
    {
        /// <summary>
        /// Filters and sorts <paramref name="available"/>. Duplicates (same size at other refresh
        /// rates) collapse to one entry. Sorted by width, then height, largest first.
        /// </summary>
        /// <param name="available">Every size the display reports.</param>
        /// <param name="desktop">The desktop size.</param>
        /// <param name="windowed">True for Windowed: keep only sizes smaller than the desktop in both axes.</param>
        /// <param name="minimum">Smallest size offered (1280 × 720).</param>
        public static List<ScreenSize> Build(IEnumerable<ScreenSize> available, ScreenSize desktop, bool windowed, ScreenSize minimum)
        {
            var seen = new HashSet<ScreenSize>();
            var list = new List<ScreenSize>();
            if (available == null) return list;

            foreach (ScreenSize s in available)
            {
                if (s.IsZero) continue;
                if (s.Width < minimum.Width || s.Height < minimum.Height) continue;
                if (windowed && !(s.Width < desktop.Width && s.Height < desktop.Height)) continue;
                if (seen.Add(s)) list.Add(s);
            }

            list.Sort((a, b) => a.Width != b.Width ? b.Width.CompareTo(a.Width) : b.Height.CompareTo(a.Height));
            return list;
        }

        /// <summary>Index of <paramref name="size"/> in <paramref name="list"/>, or −1.</summary>
        public static int IndexOf(IReadOnlyList<ScreenSize> list, ScreenSize size)
        {
            if (list == null) return -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == size) return i;
            }

            return -1;
        }

        /// <summary>
        /// Picks <paramref name="wanted"/> if the list has it, else <paramref name="fallback"/>
        /// (1280 × 720 when switching to Windowed from native), else the largest entry. Returns
        /// <paramref name="wanted"/> unchanged when the list is empty.
        /// </summary>
        public static ScreenSize Choose(IReadOnlyList<ScreenSize> list, ScreenSize wanted, ScreenSize fallback)
        {
            if (list == null || list.Count == 0) return wanted;
            if (IndexOf(list, wanted) >= 0) return wanted;
            if (IndexOf(list, fallback) >= 0) return fallback;
            return list[0];
        }
    }
}
