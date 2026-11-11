using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// A note in the world that opens as a 2D close-up when clicked, such as the owner's note
    /// by the stock monitor ("Stok harus cocok. Saya cek tiap pagi."), the first layer of the
    /// hints in the concept document.
    /// </summary>
    public sealed class ReadableNote : MonoBehaviour, IInteractable
    {
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private string _textKey = "world.sticky";
        [SerializeField] private string _promptKey = "prompt.read_note";

        /// <inheritdoc />
        public string PromptKey => _promptKey;

        /// <summary>What the note says (localization key); the owner's note changes on the last night.</summary>
        public string TextKey
        {
            get => _textKey;
            set => _textKey = value;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor) => _ui.ShowPaper(_textKey);
    }
}
