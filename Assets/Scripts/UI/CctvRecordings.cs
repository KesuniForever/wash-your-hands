using System;
using System.Collections.Generic;

namespace WashYourHands.UI
{
    /// <summary>
    /// What the CCTV screen's RECORDINGS tab lists. The tab is visible from Night 1, so on the last
    /// night the player already knows where deleting is (Khelda, 10 Nov 2026). A part of the game
    /// fills the clips and decides what "Delete" does; without <see cref="OnDelete"/> the delete
    /// button only makes the protagonist think <see cref="RefuseThoughtKey"/>.
    /// </summary>
    public sealed class CctvRecordings
    {
        /// <summary>One recording on the recorder.</summary>
        public sealed class Clip
        {
            /// <summary>Localization key of the list line, e.g. "CAM 01 · Monday night · back room".</summary>
            public string LabelKey;

            /// <summary>Localization key of what the clip shows when it is played.</summary>
            public string PreviewKey;

            /// <summary>Whether Bauica can be seen in it (it counts as evidence until deleted).</summary>
            public bool ShowsBauica;

            /// <summary>Ticked for deletion in the list.</summary>
            public bool Ticked;

            /// <summary>Already deleted: stays in the list, greyed out.</summary>
            public bool Deleted;
        }

        /// <summary>The recordings, oldest first.</summary>
        public readonly List<Clip> Clips = new List<Clip>();

        /// <summary>Runs with the ticked clips once the deletion is confirmed; null = deleting is refused.</summary>
        public Action<List<Clip>> OnDelete;

        /// <summary>Thought shown when the player presses delete but <see cref="OnDelete"/> is null.</summary>
        public string RefuseThoughtKey;

        /// <summary>Deletion progress 0–1 while a deletion runs; negative when none runs.</summary>
        public float Progress = -1f;

        /// <summary>Localization key of the status line under the list (running, done...), or null.</summary>
        public string StatusKey;

        /// <summary>True while a deletion runs (ticking and deleting are locked).</summary>
        public bool Busy => Progress >= 0f;

        /// <summary>Clears the list and the deletion state.</summary>
        public void Reset()
        {
            Clips.Clear();
            OnDelete = null;
            RefuseThoughtKey = null;
            Progress = -1f;
            StatusKey = null;
        }

        /// <summary>Adds one clip and returns it.</summary>
        public Clip Add(string labelKey, string previewKey, bool showsBauica)
        {
            var clip = new Clip { LabelKey = labelKey, PreviewKey = previewKey, ShowsBauica = showsBauica };
            Clips.Add(clip);
            return clip;
        }
    }
}
