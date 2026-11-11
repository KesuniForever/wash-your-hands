using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// The red REC light on a CCTV camera. It blinks while the camera records something that
    /// will count against Bauica (design/game-system-document.md §4: "lampu REC berkedip").
    /// </summary>
    public sealed class RecLight : MonoBehaviour
    {
        [SerializeField] private Renderer _lamp;
        [SerializeField, Min(0.05f)] private float _blinkSeconds = 0.5f;

        private bool _recording;
        private float _timer;

        /// <summary>True while the light blinks.</summary>
        public bool Recording
        {
            get => _recording;
            set
            {
                _recording = value;
                _timer = 0f;
                if (_lamp != null) _lamp.enabled = value;
            }
        }

        private void Awake()
        {
            if (_lamp != null) _lamp.enabled = false;
        }

        private void Update()
        {
            if (!_recording || _lamp == null) return;

            _timer += Time.deltaTime;
            if (_timer >= _blinkSeconds)
            {
                _timer = 0f;
                _lamp.enabled = !_lamp.enabled;
            }
        }
    }
}
