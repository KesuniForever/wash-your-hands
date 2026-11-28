using System;
using UnityEngine;
using WashYourHands.Interaction;

namespace WashYourHands.World
{
    /// <summary>
    /// Something the player can use only when the story asks for it (Day 2: Kate reporting to
    /// the owner, the customer who starts the cutscene; the last night: the bag, Kate's locker,
    /// the attendance book, the handover book). Clicking raises
    /// <see cref="Talked"/>; a director decides what happens. While unavailable it shows no
    /// prompt at all.
    /// </summary>
    public sealed class ScriptedTalk : MonoBehaviour, IInteractable
    {
        [SerializeField, Tooltip("Prompt shown while talking is possible.")]
        private string _promptKey = "prompt.talk";
        [SerializeField, Tooltip("Whether the player can talk right now.")]
        private bool _available;
        [SerializeField, Tooltip("Stays usable after a click (a director turns it off), instead of once per call.")]
        private bool _stayAvailable;
        [SerializeField, Tooltip("Aimable only while available: otherwise it sits on Ignore Raycast so the crosshair " +
                                 "reaches what is inside or behind it (Bauica's bag over her Night 1 stock).")]
        private bool _aimableOnlyWhileAvailable;

        // Unity's built-in layers; the player's aim probe skips Ignore Raycast.
        private const int DefaultLayer = 0;
        private const int IgnoreRaycastLayer = 2;

        /// <summary>Raised when the player clicks while talking is possible.</summary>
        public event Action Talked;

        /// <summary>Whether the player can talk right now.</summary>
        public bool Available
        {
            get => _available;
            set
            {
                _available = value;
                ApplyAimable();
            }
        }

        /// <summary>Keeps it usable after a click (the director decides when it stops).</summary>
        public bool StayAvailable
        {
            get => _stayAvailable;
            set => _stayAvailable = value;
        }

        /// <inheritdoc />
        /// <remarks>Null while talking is not possible, so no prompt shows at all.</remarks>
        public string PromptKey => _available ? _promptKey : null;

        /// <summary>Changes the prompt (localization key), e.g. "Open the padlock" then "Put the bag in".</summary>
        public void SetPrompt(string promptKey) => _promptKey = promptKey;

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (!_available) return;
            if (!_stayAvailable) Available = false;
            Talked?.Invoke();
        }

        private void Awake() => ApplyAimable();

        // The bag's collider sat on Ignore Raycast for good, so a real click never reached it on
        // the last night (Khelda playtest 27 Nov, #11). Now it is aimable exactly while usable.
        private void ApplyAimable()
        {
            if (!_aimableOnlyWhileAvailable) return;
            int layer = _available ? DefaultLayer : IgnoreRaycastLayer;
            if (gameObject.layer != layer) gameObject.layer = layer;
        }
    }
}
