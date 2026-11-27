using System.Collections;
using UnityEngine;
using WashYourHands.Audio;
using WashYourHands.Interaction;
using WashYourHands.Shell;
using WashYourHands.Player;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The WASH YOUR HANDS sink in the back room. On Night 1 it is introduced honestly: a
    /// pharmacist washes her hands before compounding. What washing later does to the stains is
    /// still an open design question (concept document, "Pertanyaan terbuka"), so this only
    /// marks clean hands for the next remedy. Bauica stays at the sink until the wash is done.
    /// </summary>
    public sealed class Sink : MonoBehaviour, IInteractable
    {
        [SerializeField] private PrototypeUI _ui;
        [SerializeField, Min(0.1f)] private float _seconds = 2.5f;
        [SerializeField] private AudioSource _water;
        [SerializeField, Tooltip("The mirror over the sink: when it can show the played character washing, the wash lasts as long as her take.")]
        private SinkMirror _mirror;

        private bool _busy;
        private AudioBusMember _waterBus;
        private float _waterVolume = 1f;
        private float _waterFade;

        /// <summary>True after washing, until the next remedy is made.</summary>
        public bool HandsClean { get; set; }

        /// <inheritdoc />
        public string PromptKey => _busy ? "prompt.sink.busy" : "prompt.sink";

        private void Awake()
        {
            // Sound pass (sfx-spec §2.5 int_sink_water): the water loop and its level come from the audio catalog.
            // The scene gives the sink no AudioSource: add one on the sink itself (no scene edit).
            if (_water == null && GameSfx.Find("int_sink_water") != null) _water = gameObject.AddComponent<AudioSource>();
            _waterBus = GameSfx.Configure(_water, "int_sink_water");
            if (_waterBus != null) _waterVolume = _waterBus.AuthoredVolume;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_busy) return;
            StartCoroutine(Wash(interactor != null ? interactor.GetComponent<FirstPersonController>() : null));
        }

        private IEnumerator Wash(FirstPersonController player)
        {
            _busy = true;
            if (player != null) player.BeginScripted();
            // Kate (B01K) or Bauica (B01): she steps to the sink and the mirror shows her washing, tap to look up.
            bool mirrored = player != null && _mirror != null && _mirror.CanWash;
            float seconds = mirrored ? _mirror.WashSeconds : _seconds;
            StartCoroutine(FadeWater(true));
            _ui.Say(string.Empty, "narration.wash", seconds);
            if (mirrored) yield return _mirror.Wash();
            else yield return new WaitForSeconds(_seconds);
            StartCoroutine(FadeWater(false));
            HandsClean = true;
            _busy = false;
            if (player != null) player.EndScripted();
        }

        // 150 ms fades (catalog FadeSeconds); the loop stops when the wash ends (it used to run on).
        private IEnumerator FadeWater(bool on)
        {
            if (_water == null) yield break;
            if (_waterBus == null)
            {
                if (on) _water.Play();
                else _water.Stop();
                yield break;
            }

            AudioCatalog.Entry e = GameSfx.Find("int_sink_water");
            float seconds = e != null ? e.FadeSeconds : 0f;
            if (on && !_water.isPlaying) _water.Play();
            float target = on ? 1f : 0f;
            while (!Mathf.Approximately(_waterFade, target))
            {
                _waterFade = seconds > 0f ? Mathf.MoveTowards(_waterFade, target, Time.deltaTime / seconds) : target;
                _waterBus.SetAuthoredVolume(_waterVolume * _waterFade);
                yield return null;
            }

            if (!on) _water.Stop();
        }
    }
}
