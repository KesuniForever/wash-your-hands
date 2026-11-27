using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Ties one AudioSource to a bus. Remembers the authored volume and keeps
    /// <c>source.volume = authored × bus</c> whenever the bus changes. Added by <see cref="GameAudio.Route"/>.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class AudioBusMember : MonoBehaviour
    {
        [SerializeField] private AudioSource _source;
        [SerializeField] private AudioBus _bus = AudioBus.Sfx;
        [SerializeField, Range(0f, 1f)] private float _authoredVolume = 1f;

        /// <summary>The source this member drives.</summary>
        public AudioSource Source => _source;

        /// <summary>The bus the source is on.</summary>
        public AudioBus Bus => _bus;

        /// <summary>The source's volume before the bus is applied (0..1).</summary>
        public float AuthoredVolume => _authoredVolume;

        /// <summary>Changes the authored volume (fades, ducking) and re-applies the bus.</summary>
        public void SetAuthoredVolume(float volume)
        {
            _authoredVolume = Mathf.Clamp01(volume);
            Apply();
        }

        /// <summary>Moves the source to another bus.</summary>
        public void SetBus(AudioBus bus)
        {
            _bus = bus;
            Apply();
        }

        /// <summary>Writes authored × bus to the source.</summary>
        public void Apply()
        {
            if (_source != null) _source.volume = _authoredVolume * GameAudio.BusVolume(_bus);
        }

        internal void Bind(AudioSource source, AudioBus bus)
        {
            _source = source;
            _authoredVolume = source.volume;
            _bus = bus;
            Apply();
        }

        private void Awake()
        {
            if (_source == null) _source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            GameAudio.VolumesChanged += Apply;
            Apply();
        }

        private void OnDisable() => GameAudio.VolumesChanged -= Apply;
    }
}
