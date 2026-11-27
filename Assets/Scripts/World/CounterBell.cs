using System.Collections;
using UnityEngine;
using WashYourHands.Shell;

namespace WashYourHands.World
{
    /// <summary>
    /// The service bell on the counter, on the customers' side. A customer taps it once when
    /// they arrive, so Bauica hears that someone came in wherever she is: customers are
    /// announced, never a jump scare. When they start to lose patience they tap it twice
    /// ("ting-ting"), which tells her without any UI (Khelda, 7 Nov 2026). The sound is mostly
    /// 3D, so its direction and loudness tell her how far the counter is.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class CounterBell : MonoBehaviour
    {
        [SerializeField, Tooltip("The bell's ding. Placeholder synthesized clip until real SFX.")]
        private AudioClip _ding;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.9f;
        [SerializeField, Range(0f, 0.2f), Tooltip("Random pitch change per ring, so repeats do not sound identical.")]
        private float _pitchJitter = 0.03f;
        [SerializeField, Min(0.05f), Tooltip("Seconds between taps when rung more than once.")]
        private float _repeatGap = 0.18f;
        [SerializeField, Tooltip("Optional: the button on top, pushed down while the bell rings.")]
        private Transform _plunger;
        [SerializeField, Min(0f)] private float _plungerTravel = 0.006f;
        [SerializeField, Min(0.01f)] private float _plungerSeconds = 0.12f;

        private AudioSource _source;
        private Vector3 _plungerRest;
        private float _pressedUntil = float.NegativeInfinity;

        /// <summary>How many taps the bell has made since the scene started (debug and tests).</summary>
        public int TimesRung { get; private set; }

        /// <summary>
        /// Taps the bell <paramref name="times"/> times: once when a customer arrives, twice when
        /// they start to lose patience.
        /// </summary>
        public void Ring(int times = 1)
        {
            if (_source == null || _ding == null || times < 1) return;
            // Settings (front-end shell, 26 Nov): a caption for the bell (shown only when Sound captions is On).
            SoundCaptions.Raise(times >= 2 ? "caption.bell_twice" : "caption.bell");
            if (times == 1) Tap();
            else StartCoroutine(TapRepeatedly(times));
        }

        private IEnumerator TapRepeatedly(int times)
        {
            for (int i = 0; i < times; i++)
            {
                if (i > 0) yield return new WaitForSeconds(_repeatGap);
                Tap();
            }
        }

        private void Tap()
        {
            _source.pitch = 1f + Random.Range(-_pitchJitter, _pitchJitter);
            _source.PlayOneShot(_ding, _volume);
            _pressedUntil = Time.time + _plungerSeconds;
            TimesRung++;
        }

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            if (_plunger != null) _plungerRest = _plunger.localPosition;
        }

        private void Update()
        {
            if (_plunger == null) return;
            bool pressed = Time.time < _pressedUntil;
            _plunger.localPosition = _plungerRest + (pressed ? Vector3.down * _plungerTravel : Vector3.zero);
        }
    }
}
