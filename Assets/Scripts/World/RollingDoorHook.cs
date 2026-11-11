using UnityEngine;
using WashYourHands.Interaction;

namespace WashYourHands.World
{
    /// <summary>
    /// The hook pole Bauica uses to pull the rolling shutters down. In the greybox each click
    /// moves the shutters one step (open → half → closed → open) so the three scene states
    /// can be tested; the scenes will drive this later.
    /// </summary>
    public sealed class RollingDoorHook : MonoBehaviour, IInteractable
    {
        [SerializeField] private RollingDoor _door;
        [SerializeField, Tooltip("Whether the hook can be used now. The last night allows it only when the story asks.")]
        private bool _usable = true;

        /// <summary>Whether the hook can be used now (no prompt otherwise).</summary>
        public bool Usable
        {
            get => _usable;
            set => _usable = value;
        }

        /// <summary>Raised after the hook moves the shutters, with their new target.</summary>
        public event System.Action<RollingDoor.Position> Used;

        /// <inheritdoc />
        public string PromptKey
        {
            get
            {
                if (!_usable) return null;
                if (_door == null)
                {
                    return "prompt.shutter.half";
                }

                return _door.Target switch
                {
                    RollingDoor.Position.Open => "prompt.shutter.half",
                    RollingDoor.Position.Half => "prompt.shutter.down",
                    _ => "prompt.shutter.up",
                };
            }
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_door != null && _usable)
            {
                _door.Step();
                Used?.Invoke(_door.Target);
            }
        }
    }
}
