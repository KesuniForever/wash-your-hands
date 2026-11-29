using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace WashYourHands.World
{
    /// <summary>
    /// A walk for an NPC body (Khelda's playtest #5/#6, 27 Nov 2026: the customers and the owner slid
    /// along the ground with no walk). Whenever the body moves along the ground, a looping walk clip
    /// (Mixamo, in place, retargeted through the Humanoid avatar) fades in over whatever drives the body
    /// (its <see cref="NpcIdle"/> loop or a recorded take), plays at the rate that matches how fast the
    /// body moves so the feet do not slide, and fades back out when it stops. The walkers' code only
    /// moves the body; this sees the movement, so every walk in the game gets it.
    /// Two graphs on one Animator blend by their output weights, and the one made last is on top: so
    /// <see cref="NpcIdle"/> and <see cref="MocapActor"/> call <see cref="RaiseOn"/> after making theirs.
    /// </summary>
    public sealed class WalkCycle : MonoBehaviour
    {
        [SerializeField, Tooltip("The body's Humanoid Animator (on this object).")]
        private Animator _animator;

        [SerializeField, Tooltip("A looping Humanoid walk (Mixamo, with its root motion: its speed is read from it).")]
        private AnimationClip _clip;

        [SerializeField, Min(0.1f), Tooltip("Metres per second the clip walks at when played as recorded. Used when the clip has no root motion to read it from.")]
        private float _clipSpeed = 1.3f;

        [SerializeField, Min(0.01f), Tooltip("Seconds the walk takes to fade in or out.")]
        private float _blendSeconds = 0.35f;

        [SerializeField, Range(0.3f, 1f), Tooltip("Slowest rate the clip plays at (a slow shuffle still steps).")]
        private float _minRate = 0.6f;

        [SerializeField, Range(1f, 2f), Tooltip("Fastest rate the clip plays at.")]
        private float _maxRate = 1.5f;

        /// <summary>Ground speed (m/s) above which the body walks.</summary>
        private const float StartSpeed = 0.3f;
        /// <summary>Ground speed (m/s) below which it stops walking.</summary>
        private const float StopSpeed = 0.15f;
        /// <summary>Ground speed (m/s) above which a move is a placement (a cut, a take's anchor), not a step.</summary>
        private const float TeleportSpeed = 2.5f;
        /// <summary>Seconds over which the measured speed settles.</summary>
        private const float SpeedSmoothing = 0.12f;
        /// <summary>Seconds the body must keep moving before it walks: a small nudge in one frame is not a step.</summary>
        private const float StartAfter = 0.12f;

        private PlayableGraph _graph;
        private AnimationClipPlayable _playable;
        private AnimationPlayableOutput _output;
        private Vector3 _lastPosition;
        private bool _hasLast;
        private float _speed;
        private float _movingFor;
        private float _weight;
        private bool _walking;
        private double _time;
        private Vector3 _heading;
        private Quaternion _baseLocal;
        private Quaternion _appliedLocal;
        private bool _turned;

        /// <summary>True while the walk shows on the body (fading in, walking or fading out).</summary>
        public bool Showing => _weight > 0f;

        /// <summary>
        /// True while something carries the body (her scooter): it moves, but its legs do not step, and a
        /// walk that shows fades out. Set by whoever moves it (Khelda's playtest, 28 Nov 2026: Bauica stood
        /// up on her scooter as it slowed to park).
        /// </summary>
        public bool Carried { get; set; }

        /// <summary>
        /// Puts the walk of <paramref name="animator"/> (if it has one and it shows) back on top of a
        /// graph that was just made on the same Animator.
        /// </summary>
        public static void RaiseOn(Animator animator)
        {
            if (animator != null && animator.TryGetComponent(out WalkCycle cycle)) cycle.Raise();
        }

        /// <summary>Makes the walk's graph again, so it is the last one made and blends over the others.</summary>
        public void Raise()
        {
            if (!_graph.IsValid()) return;
            _time = _playable.GetTime();
            Build();
        }

        private void OnEnable()
        {
            _hasLast = false;
            _speed = 0f;
            _movingFor = 0f;
        }

        private void OnDisable() => Clear();

        private void OnDestroy() => Clear();

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _animator == null || _clip == null) return;

            Vector3 position = transform.position;
            if (_hasLast)
            {
                Vector3 moved = position - _lastPosition;
                moved.y = 0f;
                float now = moved.magnitude / dt;
                if (now > TeleportSpeed) _speed = 0f;   // placed, not walked
                else
                {
                    _speed = Mathf.Lerp(_speed, now, 1f - Mathf.Exp(-dt / SpeedSmoothing));
                    if (now > StopSpeed)
                    {
                        Vector3 way = moved / moved.magnitude;
                        _heading = _heading.sqrMagnitude < 0.5f ? way : Vector3.Slerp(_heading, way, 1f - Mathf.Exp(-dt / SpeedSmoothing)).normalized;
                    }
                }
            }
            _lastPosition = position;
            _hasLast = true;

            _movingFor = _speed > StartSpeed ? _movingFor + dt : 0f;
            _walking = WalkRules.Walking(_walking, _speed, _movingFor, Carried, StopSpeed, StartAfter);
            _weight = Mathf.MoveTowards(_weight, _walking ? 1f : 0f, dt / _blendSeconds);

            if (_weight <= 0f)
            {
                Clear();
                return;
            }

            if (!_graph.IsValid())
            {
                _time = 0d;
                Build();
            }

            if (_walking) _playable.SetSpeed(Mathf.Clamp(_speed / ClipSpeed(), _minRate, _maxRate));
            float w = Mathf.SmoothStep(0f, 1f, _weight);
            _output.SetWeight(w);
            FaceHeading(w);
        }

        /// <summary>
        /// The walk faces this object's forward, but a body's rest turn is set for its idle and takes
        /// (their recordings face other ways). So while the walk shows, this object turns toward where the
        /// body is going, as far as the walk is blended in, and back to the turn the others set after.
        /// </summary>
        private void FaceHeading(float weight)
        {
            if (!_turned || Quaternion.Angle(transform.localRotation, _appliedLocal) > 0.01f)
                _baseLocal = transform.localRotation;   // set by a take, a reset or the rest pose: that is the turn to come back to
            if (_heading.sqrMagnitude < 0.5f) return;

            Quaternion walkWorld = Quaternion.LookRotation(_heading, Vector3.up);
            Quaternion walkLocal = transform.parent != null ? Quaternion.Inverse(transform.parent.rotation) * walkWorld : walkWorld;
            _appliedLocal = Quaternion.Slerp(_baseLocal, walkLocal, weight);
            transform.localRotation = _appliedLocal;
            _turned = true;
        }

        /// <summary>The clip's own walking speed, from its root motion when it has some.</summary>
        private float ClipSpeed()
        {
            Vector3 v = _clip.averageSpeed;
            v.y = 0f;
            float fromClip = v.magnitude * (_animator.isHuman ? _animator.humanScale : 1f);
            return fromClip > 0.2f ? fromClip : _clipSpeed;
        }

        private void Build()
        {
            float weight = _output.IsOutputValid() ? _output.GetWeight() : 0f;
            double speed = _playable.IsValid() ? _playable.GetSpeed() : 1d;
            if (_graph.IsValid()) _graph.Destroy();
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _playable = AnimationPlayableUtilities.PlayClip(_animator, _clip, out _graph);
            _playable.SetTime(_time);
            _playable.SetSpeed(speed);
            _output = (AnimationPlayableOutput)_graph.GetOutput(0);
            _output.SetWeight(weight);
        }

        private void Clear()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_turned && Quaternion.Angle(transform.localRotation, _appliedLocal) <= 0.01f) transform.localRotation = _baseLocal;
            _turned = false;
            _weight = 0f;
            _walking = false;
            _heading = Vector3.zero;
        }
    }
}
