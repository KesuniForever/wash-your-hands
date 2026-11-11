using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Wall-mounted fan (consultant's request, design/gdd/game-concept.md v0.13): spins its blades
    /// and slowly sweeps left and right. Its hum is an AudioSource on the same object.
    /// </summary>
    public sealed class WallFan : MonoBehaviour
    {
        [SerializeField, Tooltip("The part that sweeps left and right.")]
        private Transform _head;

        [SerializeField, Tooltip("The blade hub; spins around its local Z axis.")]
        private Transform _blades;

        [SerializeField, Min(0f)] private float _bladeRpm = 300f;
        [SerializeField, Min(0f), Tooltip("Half of the sweep angle, degrees.")]
        private float _sweepDegrees = 35f;
        [SerializeField, Min(0.1f), Tooltip("Seconds for one full left-right-left sweep.")]
        private float _sweepSeconds = 9f;

        private Quaternion _headRest;
        private float _phase;

        private void Awake()
        {
            if (_head != null)
            {
                _headRest = _head.localRotation;
            }

            // Different fans start at different points of their sweep.
            _phase = Random.value * _sweepSeconds;
        }

        private void Update()
        {
            if (_blades != null)
            {
                _blades.Rotate(0f, 0f, _bladeRpm * 6f * Time.deltaTime, Space.Self);
            }

            if (_head != null)
            {
                _phase += Time.deltaTime;
                float angle = Mathf.Sin(_phase / _sweepSeconds * Mathf.PI * 2f) * _sweepDegrees;
                _head.localRotation = _headRest * Quaternion.Euler(0f, angle, 0f);
            }
        }
    }
}
