using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// A note in the world, such as the owner's note by the stock monitor ("Stok harus cocok. Saya cek
    /// tiap pagi."), the first layer of the hints in the concept document. Clicked, its words show in the
    /// subtitle bar under its label ("Gerald's note: …"), not as a paper close-up (Khelda's playtest no. 17,
    /// 29 Nov 2026). With no label it keeps the paper close-up: the March calendar in the back room, which
    /// no. 17 did not cover.
    /// </summary>
    public sealed class ReadableNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private string _textKey = "world.sticky";
        [SerializeField] private string _promptKey = "prompt.read_note";

        [SerializeField, Tooltip("Who the words are shown as in the subtitle bar (localization key). Empty: a paper close-up instead.")]
        private string _labelKey = "speaker.owner_note";

        /// <inheritdoc />
        public string PromptKey => _promptKey;

        /// <summary>What the note says (localization key); the owner's note changes on the last night.</summary>
        public string TextKey
        {
            get => _textKey;
            set => _textKey = value;
        }

        /// <summary>
        /// Shows the note's words in the subtitle bar and returns the seconds they need to be read; with no label,
        /// opens the paper close-up instead and returns 0 (the player closes it).
        /// </summary>
        public float Read()
        {
            if (!string.IsNullOrEmpty(_labelKey)) return _ui.ShowNote(_labelKey, _textKey);
            _ui.ShowPaper(_textKey);
            return 0f;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor) => Read();
    }
}
