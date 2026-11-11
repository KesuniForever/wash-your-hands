namespace WashYourHands.Interaction
{
    /// <summary>
    /// Optional companion to <see cref="IInteractable"/> for prompts with a blank, such as
    /// "Ambil {0}" / "Take {0}". The argument is itself a localization key (an item name).
    /// </summary>
    public interface IHasPromptArgument
    {
        /// <summary>Localization key whose text fills {0} in the prompt.</summary>
        string PromptArgumentKey { get; }
    }
}
