using UnityEngine;
using WashYourHands.Audio;
using WashYourHands.Shell;

namespace WashYourHands.World
{
    /// <summary>
    /// The front rolling shutters. Their position tells the night's story: fully open in
    /// Scene 1, halfway down to just above the display counter in Scene 2, closed by Bauica in
    /// Scene 3 (design/concept-document.md v0.13). Each shutter is a box scaled between a
    /// fixed top edge and a moving bottom edge.
    /// </summary>
    public sealed class RollingDoor : MonoBehaviour
    {
        /// <summary>The three positions used by the scenes.</summary>
        public enum Position
        {
            /// <summary>Rolled up into the drum (Scene 1).</summary>
            Open,

            /// <summary>Bottom edge just above the display counter (Scene 2).</summary>
            Half,

            /// <summary>Down to the floor (Scene 3).</summary>
            Closed,
        }

        [SerializeField] private Transform[] _shutters = new Transform[0];
        [SerializeField, Tooltip("Height of the shutter's top edge (bottom of the drum), metres.")]
        private float _topY = 2.7f;
        [SerializeField] private float _openBottomY = 2.66f;
        [SerializeField, Tooltip("Just above the 1.0 m display counter.")]
        private float _halfBottomY = 1.2f;
        [SerializeField] private float _closedBottomY = 0f;
        [SerializeField, Min(0.01f), Tooltip("How fast the bottom edge moves, metres per second.")]
        private float _speed = 1.2f;
        [SerializeField] private Position _startPosition = Position.Open;

        private float _bottomY;

        /// <summary>The position the shutters are moving to, or resting at.</summary>
        public Position Target { get; private set; }

        private void Awake()
        {
            Target = _startPosition;
            _bottomY = BottomFor(Target);
            Apply();
        }

        /// <summary>Starts moving the shutters to <paramref name="position"/>.</summary>
        public void MoveTo(Position position)
        {
            Target = position;
        }

        /// <summary>Puts the shutters at <paramref name="position"/> at once (a new night or morning starts).</summary>
        public void Snap(Position position)
        {
            StopMoveSound(false);
            Target = position;
            _bottomY = BottomFor(position);
            Apply();
        }

        /// <summary>True once the shutters have reached their target.</summary>
        public bool Settled => Mathf.Approximately(_bottomY, BottomFor(Target));

        /// <summary>Bottom edge from closed (0) to open (1): the street filter's input (direction.md A2).</summary>
        public float OpenFraction => Mathf.InverseLerp(_closedBottomY, _openBottomY, _bottomY);

        /// <summary>Where the half position sits on the <see cref="OpenFraction"/> scale.</summary>
        public float HalfFraction => Mathf.InverseLerp(_closedBottomY, _openBottomY, _halfBottomY);

        /// <summary>Moves one step down (Open → Half → Closed), and from Closed back up to Open.</summary>
        public void Step()
        {
            Target = Target switch
            {
                Position.Open => Position.Half,
                Position.Half => Position.Closed,
                _ => Position.Open,
            };
        }

        private void Update()
        {
            float goal = BottomFor(Target);
            if (Mathf.Approximately(_bottomY, goal))
            {
                return;
            }

            if (!_moving) StartMoveSound();
            _bottomY = Mathf.MoveTowards(_bottomY, goal, _speed * Time.deltaTime);
            Apply();
            if (Mathf.Approximately(_bottomY, goal)) StopMoveSound(true);
        }

        // Sound pass (sfx-spec §2.7 wld_shutter_move / wld_shutter_stop): the move loop runs while the
        // shutters travel; settling at half clanks, at the floor thuds; opening and Snap are silent.
        private AudioBusMember _moveSound;
        private bool _moving;

        private void StartMoveSound()
        {
            _moving = true;
            if (_moveSound == null) _moveSound = GameSfx.CreateSource("wld_shutter_move", gameObject);
            if (_moveSound != null && _moveSound.Source.clip != null) _moveSound.Source.Play();
        }

        private void StopMoveSound(bool settled)
        {
            _moving = false;
            if (_moveSound != null) _moveSound.Source.Stop();
            if (!settled || Target == Position.Open) return;
            GameSfx.Play(Target == Position.Half ? "wld_shutter_stop_half" : "wld_shutter_stop_floor", transform.position);
        }

        private float BottomFor(Position position) => position switch
        {
            Position.Open => _openBottomY,
            Position.Half => _halfBottomY,
            _ => _closedBottomY,
        };

        private void Apply()
        {
            float height = Mathf.Max(0.02f, _topY - _bottomY);
            foreach (Transform shutter in _shutters)
            {
                if (shutter == null)
                {
                    continue;
                }

                Vector3 position = shutter.localPosition;
                shutter.localPosition = new Vector3(position.x, _bottomY + height * 0.5f, position.z);
                Vector3 scale = shutter.localScale;
                shutter.localScale = new Vector3(scale.x, height, scale.z);
            }
        }
    }
}
