using System.Collections;
using UnityEngine;
using WashYourHands.Audio;
using WashYourHands.Interaction;
using WashYourHands.Items;
using WashYourHands.Player;
using WashYourHands.Shell;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The mortar on the compounding table by the sink, in the back room, out of the customers'
    /// sight (Khelda, 7 Nov 2026). When a remedy prescription is waiting and Bauica has washed
    /// her hands, she grinds and wraps the powders here, then carries the remedy to the counter
    /// where she sets the price (concept document, Night 1). The grind itself plays on black: the screen
    /// fades out, the pestle is heard over the narration, then it fades back with the powders in hand
    /// (Khelda's playtest no. 10, 29 Nov 2026; <see cref="BlackoutBeat"/>).
    /// </summary>
    public sealed class CompoundingStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private DrugData _remedy;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField, Tooltip("When set, hands must be washed here first.")]
        private Sink _sink;
        [SerializeField, Min(0.1f), Tooltip("Seconds the screen stays black while she grinds and folds the powders.")]
        private float _seconds = 3f;

        [SerializeField, Min(0f), Tooltip("Seconds of the fade to black before the grind, and of the fade back after it.")]
        private float _fadeSeconds = 0.5f;

        private const string GrindSound = "int_mortar_grind";

        private bool _busy;
        private AudioSource _grind;
        private AudioBusMember _grindBus;
        private float _grindVolume = 1f;

        /// <summary>True while a remedy is ordered and not yet made.</summary>
        public bool Ordered { get; set; }

        /// <inheritdoc />
        public string PromptKey => _busy ? "prompt.mortar.busy" : Ordered ? "prompt.mortar" : "prompt.mortar.idle";

        private void Awake()
        {
            // Sound pass (sfx-spec §2.5 int_mortar_grind): the pestle loop and its level come from the audio catalog,
            // on a source added to the mortar itself (no scene edit), like the sink's water.
            if (GameSfx.Find(GrindSound) == null) return;
            _grind = gameObject.AddComponent<AudioSource>();
            _grindBus = GameSfx.Configure(_grind, GrindSound);
            if (_grindBus != null) _grindVolume = _grindBus.AuthoredVolume;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_busy) return;
            if (!Ordered)
            {
                _ui.Say("speaker.bauica_thought", "thought.no_remedy", 3f);
                return;
            }

            if (_sink != null && !_sink.HandsClean)
            {
                _ui.Say("speaker.bauica_thought", "thought.wash_first", 3f);
                return;
            }

            if (_carrier == null) return;
            if (_carrier.IsFull)
            {
                _ui.Say("speaker.bauica_thought", "thought.hands_full", 3f);
                return;
            }

            StartCoroutine(Compound(interactor != null ? interactor.GetComponent<FirstPersonController>() : null));
        }

        private IEnumerator Compound(FirstPersonController player)
        {
            _busy = true;
            if (player != null) player.BeginScripted();
            var beat = new BlackoutBeat(_fadeSeconds, _seconds, _fadeSeconds);
            _ui.Say(string.Empty, "narration.compounding", beat.Total);
            if (_grind != null) _grind.Play();
            for (float t = 0f; t < beat.Total; t += Time.deltaTime)
            {
                _ui.SetBlackout(beat.Black(t));
                SetGrindVolume(beat.Volume(t));
                yield return null;
            }

            _ui.SetBlackout(0f);
            if (_grind != null) _grind.Stop();
            SetGrindVolume(1f);
            _busy = false;
            if (player != null) player.EndScripted();
            if (_carrier.TryTake(_remedy))
            {
                Ordered = false;
                if (_sink != null) _sink.HandsClean = false;
            }
            else
            {
                _ui.Say("speaker.bauica_thought", "thought.hands_full", 3f);
            }
        }

        private void SetGrindVolume(float share)
        {
            if (_grindBus != null) _grindBus.SetAuthoredVolume(_grindVolume * share);
            else if (_grind != null) _grind.volume = share;
        }
    }
}
