using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace WashYourHands.World
{
    /// <summary>
    /// One recorded take (mocap) for a cutscene body: a Humanoid clip with its root baked into the
    /// pose, plus the turn that points it the right way. A take keeps the direction the actor faced
    /// the phone in the recording room, so <see cref="YawOffset"/> turns that recorded direction into
    /// the anchor's forward (start yaw per take: production/art/mocap/take-log.md, 24 Nov 2026).
    /// </summary>
    [Serializable]
    public sealed class MocapTake
    {
        [Tooltip("The Humanoid clip (Assets/Art/Characters/Kate/Animations/Mocap).")]
        public AnimationClip Clip;

        [Tooltip("Degrees added around Y so the body faces the anchor's forward when the take starts.")]
        public float YawOffset;

        /// <summary>True when there is a clip to play.</summary>
        public bool IsSet => Clip != null;
    }

    /// <summary>
    /// A cutscene body that plays one <see cref="MocapTake"/> at a time from an anchor in the shop.
    /// Directors read <see cref="Seconds"/> to time subtitles to the take, so each line lands on the
    /// beat the actor performed it. The take holds its last frame until <see cref="Stop"/>.
    /// </summary>
    public sealed class MocapActor : MonoBehaviour
    {
        [SerializeField, Tooltip("The model's Animator (a child of this object).")]
        private Animator _animator;

        [SerializeField, Tooltip("NPC bodies: after Stop, go back to the place under the stand-in this object had before the first take (the stand-in keeps being moved by its director).")]
        private bool _returnHome;

        private PlayableGraph _graph;
        private AnimationClipPlayable _playable;
        private Quaternion _restLocalRotation = Quaternion.identity;
        private Vector3 _homeLocalPosition;
        private Quaternion _homeLocalRotation = Quaternion.identity;
        private bool _restKnown;
        private NpcIdle _idle;
        private float _freezeAt = float.PositiveInfinity;

        /// <summary>Seconds into the current take; 0 when nothing plays.</summary>
        public float Seconds => _graph.IsValid() ? (float)_playable.GetTime() : 0f;

        /// <summary>Length of the current take in seconds; 0 when nothing plays.</summary>
        public float Length { get; private set; }

        /// <summary>True while a take plays or holds its last frame.</summary>
        public bool IsPlaying => _graph.IsValid();

        /// <summary>The take that plays now (null when stopped), so a user can tell whether it still owns the body.</summary>
        public MocapTake Current { get; private set; }

        /// <summary>
        /// A bone of the body (for props held in a hand); null without a Humanoid Animator.
        /// </summary>
        public Transform Bone(HumanBodyBones bone) =>
            _animator != null && _animator.isHuman ? _animator.GetBoneTransform(bone) : null;

        /// <summary>
        /// The way the body faces now, flat on the ground: square to the line from the left hip to
        /// the right (the same measure as NpcScenePlacement.TakeYaw). Zero without a Humanoid body.
        /// </summary>
        public Vector3 BodyForward
        {
            get
            {
                Transform left = Bone(HumanBodyBones.LeftUpperLeg);
                Transform right = Bone(HumanBodyBones.RightUpperLeg);
                if (left == null || right == null) return Vector3.zero;
                Vector3 across = right.position - left.position;
                across.y = 0f;
                return across.sqrMagnitude > 0.000001f ? Vector3.Cross(across.normalized, Vector3.up) : Vector3.zero;
            }
        }

        /// <summary>
        /// Shows the body at <paramref name="anchor"/> (null: where it already is) and plays
        /// <paramref name="take"/> from its first frame. Does nothing without a clip or an Animator.
        /// </summary>
        public void Play(MocapTake take, Transform anchor) => Play(take, anchor, 0f);

        /// <summary>
        /// Like <see cref="Play(MocapTake, Transform)"/>, but the take starts
        /// <paramref name="startSeconds"/> in (a shot that joins the performance mid-way).
        /// </summary>
        public void Play(MocapTake take, Transform anchor, float startSeconds)
        {
            Stop();
            if (take == null || !take.IsSet || _animator == null) return;
            if (!_restKnown)
            {
                _restLocalRotation = _animator.transform.localRotation;
                _homeLocalPosition = transform.localPosition;
                _homeLocalRotation = transform.localRotation;
                _idle = _animator.GetComponent<NpcIdle>();
                _restKnown = true;
            }

            // An NPC's idle loop drives the same Animator; the take owns it until Stop.
            if (_idle != null)
            {
                _idle.Held = true;
                _idle.Pause();
            }
            if (anchor != null) transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            _animator.transform.localRotation = Quaternion.Euler(0f, take.YawOffset, 0f);
            gameObject.SetActive(true);
            _animator.applyRootMotion = false;
            // Props follow her hands even when no camera sees her (the pen in the intro).
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _playable = AnimationPlayableUtilities.PlayClip(_animator, take.Clip, out _graph);
            if (startSeconds > 0f) _playable.SetTime(Mathf.Min(startSeconds, take.Clip.length));
            WalkCycle.RaiseOn(_animator);   // a walk fading out blends into the take
            Length = take.Clip.length;
            Current = take;
        }

        /// <summary>
        /// Holds the take's pose once it reaches <paramref name="seconds"/> (the actor's hold ended
        /// before the clip did: she steps out of the part after it). Cleared by the next
        /// <see cref="Play(MocapTake, Transform, float)"/> or <see cref="Stop"/>.
        /// </summary>
        public void FreezeAt(float seconds)
        {
            if (_graph.IsValid()) _freezeAt = seconds;
        }

        /// <summary>
        /// Ends an NPC take without a jump: moves <paramref name="standIn"/> (the object this body
        /// goes home under) to the spot under the hips, turned the way the body faces, then
        /// <see cref="Stop"/>s. The idle loop carries on from that place; only the pose changes.
        /// Without a stand-in or a Humanoid body it simply stops.
        /// </summary>
        public void StopInPlace(Transform standIn)
        {
            Transform hips = Bone(HumanBodyBones.Hips);
            Vector3 forward = BodyForward;
            if (standIn != null && hips != null && IsPlaying)
            {
                Vector3 spot = new Vector3(hips.position.x, standIn.position.y, hips.position.z);
                Quaternion turn = forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward, Vector3.up) : standIn.rotation;
                standIn.SetPositionAndRotation(spot, turn);
            }

            Stop();
        }

        private void Update()
        {
            if (!_graph.IsValid() || Seconds < _freezeAt) return;
            _playable.SetTime(_freezeAt);
            _playable.SetSpeed(0d);
            _freezeAt = float.PositiveInfinity;
        }

        /// <summary>
        /// Jumps the take to <paramref name="seconds"/> without a blend: a cut inside a repeated
        /// movement, between two moments whose poses match (B01K: the hand rubbing, 8.0 to 15.03).
        /// </summary>
        public void Seek(float seconds)
        {
            if (!_graph.IsValid()) return;
            _playable.SetTime(Mathf.Clamp(seconds, 0f, Length));
        }

        /// <summary>Stops time in the take (it holds the pose) or lets it run again.</summary>
        public void Freeze(bool frozen)
        {
            if (_graph.IsValid()) _playable.SetSpeed(frozen ? 0d : 1d);
        }

        /// <summary>
        /// Plays the take faster or slower (1 = as recorded); <see cref="Seconds"/> stays in the
        /// take's own time. <see cref="Freeze"/>(false) sets it back to 1.
        /// </summary>
        public void SetSpeed(float speed)
        {
            if (_graph.IsValid()) _playable.SetSpeed(Mathf.Max(0f, speed));
        }

        /// <summary>
        /// Stops the take; the body goes back to its rest pose and turn. An NPC body (with
        /// <c>_returnHome</c>) also goes back to its place under its stand-in and resumes its
        /// <see cref="NpcIdle"/> loop.
        /// </summary>
        public void Stop()
        {
            if (_graph.IsValid()) _graph.Destroy();
            Length = 0f;
            Current = null;
            _freezeAt = float.PositiveInfinity;
            if (!_restKnown || _animator == null) return;
            _animator.transform.localRotation = _restLocalRotation;
            if (_returnHome) transform.SetLocalPositionAndRotation(_homeLocalPosition, _homeLocalRotation);
            if (_idle == null) return;
            _idle.Held = false;
            if (_idle.isActiveAndEnabled) _idle.Resume();
        }

        private void OnDisable() => Stop();

        private void OnDestroy() => Stop();
    }
}
