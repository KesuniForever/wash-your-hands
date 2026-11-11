using UnityEngine;
using UnityEngine.Serialization;
using WashYourHands.Interaction;

namespace WashYourHands.World
{
    /// <summary>
    /// A door that swings on its hinge when clicked: the storeroom door and the counter's
    /// swing gate (design/concept-document.md, layout decisions v0.13). Put this on the
    /// hinge object; the door leaf is a child whose collider receives the click. A door the
    /// player cannot use (the back door: only the owner has the key) is opened by script only,
    /// with <see cref="SetOpen"/> (Khelda, 10 Nov 2026).
    /// </summary>
    public sealed class HingedDoor : MonoBehaviour, IInteractable
    {
        [SerializeField, Tooltip("Rotation around the hinge when fully open, in degrees.")]
        private float _openAngle = -95f;

        [SerializeField, Min(0.01f), Tooltip("Seconds for a full open or close swing.")]
        private float _swingSeconds = 0.6f;

        [SerializeField, Tooltip("Off: the player cannot open it (no prompt); only scripts can.")]
        private bool _playerCanUse = true;

        [SerializeField, FormerlySerializedAs("_openPrompt"), Tooltip("Localization key for the open prompt.")]
        private string _openPromptKey = "prompt.door.open";

        [SerializeField, FormerlySerializedAs("_closePrompt"), Tooltip("Localization key for the close prompt.")]
        private string _closePromptKey = "prompt.door.close";

        private Quaternion _closedRotation;
        private bool _closedKnown;
        private float _openness;

        /// <summary>True when the door is open or opening.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>True when the door has finished swinging to where it was told to go.</summary>
        public bool Settled => Mathf.Approximately(_openness, IsOpen ? 1f : 0f);

        /// <inheritdoc />
        public string PromptKey => !_playerCanUse ? null : IsOpen ? _closePromptKey : _openPromptKey;

        private void Awake() => RememberClosed();

        private void RememberClosed()
        {
            if (_closedKnown) return;
            _closedRotation = transform.localRotation;
            _closedKnown = true;
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (!_playerCanUse) return;
            IsOpen = !IsOpen;
        }

        /// <summary>Starts swinging the door open or closed (scripted visitors).</summary>
        public void SetOpen(bool open)
        {
            RememberClosed();
            IsOpen = open;
        }

        /// <summary>Shuts the door at once, without the swing (a new part starts).</summary>
        public void CloseNow()
        {
            RememberClosed();
            IsOpen = false;
            _openness = 0f;
            transform.localRotation = _closedRotation;
        }

        private void Update()
        {
            float target = IsOpen ? 1f : 0f;
            if (Mathf.Approximately(_openness, target))
            {
                return;
            }

            _openness = Mathf.MoveTowards(_openness, target, Time.deltaTime / _swingSeconds);
            float eased = Mathf.SmoothStep(0f, 1f, _openness);
            transform.localRotation = _closedRotation * Quaternion.Euler(0f, _openAngle * eased, 0f);
        }
    }
}
