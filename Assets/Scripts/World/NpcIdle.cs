using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace WashYourHands.World
{
    /// <summary>
    /// Keeps an NPC body moving between its scripted takes: plays one looping Humanoid clip on the
    /// model's Animator while this object is enabled, so the Tripo model never stands in its bind
    /// pose. Each body starts part-way into the loop, so two NPCs on screen do not move in step.
    /// A director that plays a recorded take on the same Animator calls <see cref="Pause"/> first
    /// and <see cref="Resume"/> after (placement: Assets/Editor/NpcScenePlacement.cs, 26 Nov 2026).
    /// </summary>
    public sealed class NpcIdle : MonoBehaviour
    {
        [SerializeField, Tooltip("The model's Animator (a child of the stand-in it replaced).")]
        private Animator _animator;

        [SerializeField, Tooltip("A looping Humanoid clip (Hannah_B03a_WaitLoop for customers).")]
        private AnimationClip _clip;

        [SerializeField, Range(0f, 1f), Tooltip("Where in the loop this body starts, as a fraction of its length.")]
        private float _startFraction;

        private PlayableGraph _graph;

        /// <summary>True while the loop drives the body.</summary>
        public bool IsPlaying => _graph.IsValid();

        /// <summary>
        /// Set by <see cref="MocapActor"/> while a recorded take owns the body: <see cref="Resume"/>
        /// (and re-enabling the object) then does nothing until the take stops.
        /// </summary>
        public bool Held { get; set; }

        /// <summary>The clip this body loops (null when none is set).</summary>
        public AnimationClip Clip => _clip;

        private void OnEnable() => Resume();

        private void OnDisable() => Pause();

        private void OnDestroy() => Pause();

        /// <summary>
        /// Starts the loop again from <c>_startFraction</c>. Does nothing while it already plays,
        /// or without a clip or an Animator.
        /// </summary>
        public void Resume()
        {
            if (Held || _graph.IsValid() || _animator == null || _clip == null) return;
            _animator.applyRootMotion = false;
            AnimationClipPlayable playable = AnimationPlayableUtilities.PlayClip(_animator, _clip, out _graph);
            playable.SetTime(_startFraction * _clip.length);
            WalkCycle.RaiseOn(_animator);   // a walk fading out stays over the loop
        }

        /// <summary>Stops the loop so another graph (a recorded take) can drive the body.</summary>
        public void Pause()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
