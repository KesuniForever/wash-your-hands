using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// The area behind the counter. Other systems ask whether Bauica is at the counter, and
    /// react when she comes back to it (the figure steps closer; a drawer left open counts).
    /// The box collider only defines the area (trigger, never blocks).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CounterZone : MonoBehaviour
    {
        [SerializeField] private Transform _player;

        private BoxCollider _box;
        private bool _wasInside;

        /// <summary>True while the player stands behind the counter.</summary>
        public bool PlayerInside { get; private set; }

        /// <summary>Seconds since the player last left the counter (0 while inside).</summary>
        public float SecondsAway { get; private set; }

        /// <summary>Raised when the player comes back, with how many seconds they were away.</summary>
        public event System.Action<float> PlayerReturned;

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void Update()
        {
            if (_player == null) return;

            Vector3 local = transform.InverseTransformPoint(_player.position + Vector3.up * 0.5f) - _box.center;
            Vector3 half = _box.size * 0.5f;
            PlayerInside = Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;

            if (PlayerInside)
            {
                if (!_wasInside) PlayerReturned?.Invoke(SecondsAway);
                SecondsAway = 0f;
            }
            else
            {
                SecondsAway += Time.deltaTime;
            }

            _wasInside = PlayerInside;
        }
    }
}
