using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// The still figure outside. Each time Bauica comes back to the counter after being away
    /// for a while, the figure stands one step closer: far across the road, then the middle of
    /// the road, then the terrace (concept document, Scene 3 rule: "every time Bauica passes the
    /// counter, the figure stands closer"; game-system-document §4). It only moves while the
    /// player's camera cannot see it, so it is never caught moving.
    /// </summary>
    public sealed class FigureStalker : MonoBehaviour
    {
        [SerializeField] private Transform[] _spots = new Transform[0];
        [SerializeField] private CounterZone _counter;
        [SerializeField] private Camera _playerCamera;
        [SerializeField, Min(0f), Tooltip("Seconds away from the counter needed before the figure steps closer.")]
        private float _awaySecondsToAdvance = 4f;

        private int _index;
        private bool _pending;
        private Renderer[] _renderers;

        /// <summary>Index of the current spot (0 = farthest).</summary>
        public int SpotIndex => _index;

        private void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            if (_spots.Length > 0) Place(0);
        }

        private void OnEnable()
        {
            if (_counter != null) _counter.PlayerReturned += OnReturned;
        }

        private void OnDisable()
        {
            if (_counter != null) _counter.PlayerReturned -= OnReturned;
        }

        private void OnReturned(float secondsAway)
        {
            if (secondsAway >= _awaySecondsToAdvance && _index < _spots.Length - 1) _pending = true;
        }

        private void Update()
        {
            if (_pending && !IsSeen())
            {
                _pending = false;
                Place(_index + 1);
            }

            if (_playerCamera != null)
            {
                Vector3 look = _playerCamera.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
            }
        }

        private bool IsSeen()
        {
            if (_playerCamera == null) return false;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(_playerCamera);
            foreach (Renderer r in _renderers)
            {
                if (r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            }

            return false;
        }

        private void Place(int index)
        {
            _index = Mathf.Clamp(index, 0, _spots.Length - 1);
            transform.position = _spots[_index].position;
        }
    }
}
