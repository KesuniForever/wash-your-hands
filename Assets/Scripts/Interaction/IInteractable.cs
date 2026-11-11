using UnityEngine;

namespace WashYourHands.Interaction
{
    /// <summary>
    /// Something Bauica can use with a left click while looking at it
    /// (design/game-system-document.md §3: left click for every interaction).
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// Localization key of the short verb phrase shown after "[Left click]", for example
        /// "prompt.door.open". The interactor turns it into text (Assets/Localization/strings.csv).
        /// </summary>
        string PromptKey { get; }

        /// <summary>Performs the interaction.</summary>
        /// <param name="interactor">The object doing the interaction, normally the player.</param>
        void Interact(GameObject interactor);
    }
}
