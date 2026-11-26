#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// Debug-menu hooks into Day 2 (DebugTools/DebugMenu.cs): play the cutscene on its own, skip
    /// it. Compiled only in the Editor and development builds.
    /// </summary>
    public sealed partial class Day2Director
    {
        /// <summary>
        /// Plays Day 2's cutscene straight away: the day is set up as Day 2 starts it, the customer
        /// already stands at the counter, then the cutscene runs and Night 2 follows as usual.
        /// Call through <see cref="Night1Director.DebugJump"/> so the other parts stop first.
        /// </summary>
        internal void DebugPlayCutscene()
        {
            StopAllCoroutines();
            StartCoroutine(DebugCutsceneRun());
        }

        /// <summary>Skips the running cutscene, as holding the left button for a second does.</summary>
        internal void DebugSkip() => _skipped = true;

        /// <summary>Forgets the beat of a run that was stopped from outside (a jump), so it does not look like it still plays.</summary>
        internal void DebugClearBeat() => _beat = "-";

        private IEnumerator DebugCutsceneRun()
        {
            _beat = "to day";
            yield return _ui.FadeBlackout(1f, 0.3f);
            PrepareDay();
            _ui.SetBlackout(0f);

            // Where Run() leaves her: at the counter, done walking in from the street.
            Transform visitor = _cutsceneCustomer.transform;
            if (!_cutsceneHomeKnown)
            {
                _cutsceneHome = visitor.position;
                _cutsceneHomeRotation = visitor.rotation;
                _cutsceneHomeKnown = true;
            }

            visitor.SetPositionAndRotation(_cutsceneHome, _cutsceneHomeRotation);
            _cutsceneCustomer.Available = false;
            _cutsceneCustomer.gameObject.SetActive(true);
            yield return Cutscene();

            _beat = "to night 2";
            if (_night2 != null) _night2.Begin();
        }
    }
}
#endif
