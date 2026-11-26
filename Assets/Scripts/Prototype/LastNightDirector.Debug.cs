#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// Debug-menu hooks into the last night (DebugTools/DebugMenu.cs,
    /// design/quick-specs/debug-mode-2026-11-25.md): start it at a later point, finish the chain,
    /// call the owner, play an ending straight away. Every start runs the night's own coroutines
    /// (<see cref="Evening"/>, <see cref="Chain"/>, <see cref="OwnerVisit"/>, the endings); only
    /// the state the skipped part would have left is set here. Compiled only in the Editor and
    /// development builds.
    /// </summary>
    public sealed partial class LastNightDirector
    {
        /// <summary>Where a debug start of the last night begins.</summary>
        internal enum DebugStart
        {
            /// <summary>The family walks up at once (no owner's note, no wait).</summary>
            Family,
            /// <summary>Shutters already down: the chain, step 2 first.</summary>
            Chain,
            /// <summary>The chain, with the owner's WhatsApp sent at once.</summary>
            OwnerVisit,
            /// <summary>Every chain step done and the owner gone: the handover book offers blame or confess.</summary>
            Handover,
        }

        /// <summary>The morning endings.</summary>
        internal enum DebugEnding
        {
            /// <summary>Terbongkar at dawn, with the evidence the undone chain leaves.</summary>
            Caught,
            /// <summary>Lolos: the handover book blames Kate.</summary>
            Escaped,
            /// <summary>Mengaku: the handover book confesses.</summary>
            Confessed,
        }

        /// <summary>The owner's level the night reads now (0 low, 1 medium, 2 high, 3 believes nothing).</summary>
        internal int DebugLevel => Level();

        /// <summary>Suspicion at which the owner believes nothing (level 3).</summary>
        internal int DebugSuspicionLimit => _suspicionLimit;

        /// <summary>True while the chain runs (shutters down, before morning).</summary>
        internal bool DebugInChain => _doorClosed && !_morning && _beat != "-";

        /// <summary>Skips the cutscene part that is playing, as holding the left button for a second does.</summary>
        internal void DebugSkip() => _skipped = true;

        /// <summary>
        /// Starts the last night at <paramref name="start"/>. Call through
        /// <see cref="Night1Director.DebugJump"/> so the other parts stop first. The ending's
        /// "replay the last night" button replays from the state at this call.
        /// </summary>
        internal void DebugBegin(DebugStart start)
        {
            _start = _ledger.Snapshot();
            StopAllCoroutines();
            Hook();
            StartCoroutine(DebugRun(start));
        }

        /// <summary>Plays <paramref name="ending"/> straight away from a fresh last night.</summary>
        internal void DebugPlayEnding(DebugEnding ending)
        {
            _start = _ledger.Snapshot();
            StopAllCoroutines();
            Hook();
            StartCoroutine(DebugEndingRun(ending));
        }

        /// <summary>Marks every chain step done and the owner's visit over (during the chain).</summary>
        internal void DebugFinishChain()
        {
            _bagTaken = true;
            if (_carryingBag) _carrier.Remove(_bagItem);
            _carryingBag = false;
            _bag.gameObject.SetActive(false);
            _step2 = _step3 = _step4 = true;
            if (_kateLockerStash != null) _kateLockerStash.SetActive(true);
            _kateLockerOpen = false;
            _kateLockerLocked = true;
            _kateCodeKnown = true;
            if (_kateLockerHinge != null) _kateLockerHinge.localRotation = Quaternion.identity;
            if (_cctvMonitor != null)
            {
                foreach (CctvRecordings.Clip clip in _cctvMonitor.Recordings.Clips) if (clip.ShowsBauica) clip.Deleted = true;
            }

            _pouchOnCounter = false;
            _pouch.gameObject.SetActive(false);
            _ownerComing = _ownerGone = true;
            UpdateKatePrompt();
        }

        /// <summary>Sends the owner's WhatsApp now, if the chain runs and he has not come yet.</summary>
        internal bool DebugCallOwner()
        {
            if (!DebugInChain || _ownerComing) return false;
            StartCoroutine(OwnerVisit());
            return true;
        }

        private IEnumerator DebugRun(DebugStart start)
        {
            _beat = "to night";
            yield return _ui.FadeBlackout(1f, 0.3f);
            PrepareNight();
            _ui.SetBlackout(0f);
            if (start == DebugStart.Family)
            {
                yield return Evening();
            }
            else
            {
                DebugCloseShop();
                if (start == DebugStart.Handover) DebugFinishChain();
                if (start == DebugStart.OwnerVisit) StartCoroutine(OwnerVisit());
            }

            yield return Chain();
        }

        private IEnumerator DebugEndingRun(DebugEnding ending)
        {
            _beat = "to night";
            yield return _ui.FadeBlackout(1f, 0.3f);
            PrepareNight();
            DebugCloseShop();
            _doorClosed = true;
            if (ending != DebugEnding.Caught) DebugFinishChain();
            switch (ending)
            {
                case DebugEnding.Caught: yield return Caught(Evidence()); break;
                case DebugEnding.Escaped: yield return Escaped(); break;
                default: yield return Confessed(); break;
            }
        }

        /// <summary>What the evening leaves behind: shutters down, the dark car out, the figure across the road.</summary>
        private void DebugCloseShop()
        {
            _rollingDoor.Snap(RollingDoor.Position.Closed);
            if (_darkCar != null) _darkCar.SetActive(true);
            PlaceFigure(_figureFar);
        }
    }
}
#endif
