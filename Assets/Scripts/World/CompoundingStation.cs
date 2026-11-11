using System.Collections;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.Items;
using WashYourHands.Player;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The mortar on the compounding table by the sink, in the back room, out of the customers'
    /// sight (Khelda, 7 Nov 2026). When a remedy prescription is waiting and Bauica has washed
    /// her hands, she grinds and wraps the powders here, then carries the remedy to the counter
    /// where she sets the price (concept document, Night 1).
    /// </summary>
    public sealed class CompoundingStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private DrugData _remedy;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField, Tooltip("When set, hands must be washed here first.")]
        private Sink _sink;
        [SerializeField, Min(0.1f)] private float _seconds = 3f;

        private bool _busy;

        /// <summary>True while a remedy is ordered and not yet made.</summary>
        public bool Ordered { get; set; }

        /// <inheritdoc />
        public string PromptKey => _busy ? "prompt.mortar.busy" : Ordered ? "prompt.mortar" : "prompt.mortar.idle";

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
            _ui.Say(string.Empty, "narration.compounding", _seconds);
            yield return new WaitForSeconds(_seconds);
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
    }
}
