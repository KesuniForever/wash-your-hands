using System.Collections.Generic;

namespace WashYourHands.World
{
    /// <summary>
    /// Picks which painted print a prop shows: by the text key it carries (the owner's note has a
    /// print per wording) and by the game language (Khelda's playtest, 29 Nov 2026: the note's words
    /// were a TextMesh on a plain yellow quad, blurry next to the painted poster).
    /// </summary>
    public static class PrintChoice
    {
        /// <summary>
        /// The index of the print made for <paramref name="key"/>. A key with no print of its own
        /// shows the first print, so the prop never goes blank; no prints at all gives -1.
        /// </summary>
        /// <param name="keys">The text key each print was painted for, in order.</param>
        /// <param name="key">The text key the prop carries now.</param>
        public static int IndexOf(IReadOnlyList<string> keys, string key)
        {
            if (keys == null || keys.Count == 0) return -1;
            for (int i = 0; i < keys.Count; i++)
                if (keys[i] == key) return i;
            return 0;
        }

        /// <summary>
        /// Whether the Indonesian print shows: only for the language "id" (the F12 playtest toggle).
        /// Every other language shows the English print; the game ships in "en".
        /// </summary>
        public static bool UsesIndonesian(string language) => language == "id";
    }
}
