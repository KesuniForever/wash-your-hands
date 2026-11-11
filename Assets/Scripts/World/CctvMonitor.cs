using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The stock and CCTV monitor on the back-room desk. Opens a 2D close-up with two tabs: LIVE
    /// (the CAM 01 back room and CAM 02 terrace feeds) and RECORDINGS (the recorder's footage).
    /// It is the only CCTV object; there is no separate keyboard to use (Khelda, 10 Nov 2026).
    /// While Bauica watches, nobody is at the counter (design/game-system-document.md §1, tools:
    /// CCTV monitor).
    /// </summary>
    public sealed class CctvMonitor : MonoBehaviour, IInteractable
    {
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private Camera _cam01;
        [SerializeField] private Camera _cam02;

        [Header("Everyday recordings (before the last night)")]
        [SerializeField] private string _cam01LabelKey = "cctv.del.n1_cam01";
        [SerializeField] private string _cam02LabelKey = "cctv.del.n1_cam02";
        [SerializeField] private string _recordingPreviewKey = "cctv.clip.recording";
        [SerializeField] private string _refuseThoughtKey = "thought.cctv.no_delete";

        /// <summary>True while the close-up is open.</summary>
        public bool Watching { get; private set; }

        /// <inheritdoc />
        public string PromptKey => "prompt.cctv";

        /// <summary>True once Bauica has looked at the CCTV at least once.</summary>
        public bool EverViewed { get; private set; }

        /// <summary>How many times Bauica has looked at the CCTV, so a check can be asked for again.</summary>
        public int ViewCount { get; private set; }

        /// <summary>The recorder's footage, shown in the RECORDINGS tab. A part of the game may refill it.</summary>
        public CctvRecordings Recordings { get; } = new CctvRecordings();

        private void Awake()
        {
            SetFeeds(false);
            ResetRecordings();
        }

        /// <summary>
        /// Back to the everyday list: Monday night's two cameras, still recording, and a delete
        /// button that only makes the protagonist think twice.
        /// </summary>
        public void ResetRecordings()
        {
            Recordings.Reset();
            Recordings.Add(_cam01LabelKey, _recordingPreviewKey, false);
            Recordings.Add(_cam02LabelKey, _recordingPreviewKey, false);
            Recordings.RefuseThoughtKey = _refuseThoughtKey;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            SetFeeds(true);
            Watching = true;
            EverViewed = true;
            ViewCount++;
            _ui.ShowCctv(_cam01 != null ? _cam01.targetTexture : null, _cam02 != null ? _cam02.targetTexture : null, Recordings, () =>
            {
                Watching = false;
                SetFeeds(false);
            });
        }

        private void SetFeeds(bool on)
        {
            if (_cam01 != null) _cam01.enabled = on;
            if (_cam02 != null) _cam02.enabled = on;
        }
    }
}
