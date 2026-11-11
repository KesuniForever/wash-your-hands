using UnityEngine;
using WashYourHands.Interaction;

namespace WashYourHands.Items
{
    /// <summary>
    /// A spot that holds one kind of item: a box on a shelf, or a packet in Bauica's bag.
    /// Click to take it (if there is room, see <see cref="ItemCarrier"/>); click the spot again
    /// while carrying it to put it back. A single packet hides while carried, but its empty spot
    /// stays clickable so it can be returned.
    /// </summary>
    public sealed class ItemPickup : MonoBehaviour, IInteractable, IHasPromptArgument
    {
        [SerializeField] private DrugData _item;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField, Tooltip("Hide this object while the item is carried (single packets). Shelf stock stays visible.")]
        private bool _hideWhenTaken;
        [SerializeField, Tooltip("Optional visual to hide instead of the whole object.")]
        private GameObject _visual;
        [SerializeField, Tooltip("Localization key of where this spot is, shown in the inventory (e.g. place.storeroom_shelf).")]
        private string _placeKey;

        private bool _reachable = true;

        /// <summary>The item this spot holds.</summary>
        public DrugData Item => _item;

        /// <summary>Localization key of where this spot is, or empty.</summary>
        public string PlaceKey => _placeKey;

        /// <summary>True when the single item from this spot is carried or gone.</summary>
        public bool IsTaken { get; private set; }

        /// <summary>True when the single item from this spot was handed to a customer.</summary>
        public bool IsConsumed { get; private set; }

        /// <inheritdoc />
        public string PromptKey
        {
            get
            {
                if (_carrier == null) return "prompt.take";
                if (_carrier.Holds(_item)) return "prompt.put_back";
                return _carrier.IsFull ? "prompt.hands_full" : "prompt.take";
            }
        }

        /// <inheritdoc />
        public string PromptArgumentKey => _item != null ? _item.NameKey : "item.unknown";

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_carrier == null || _item == null || IsConsumed) return;

            if (_carrier.Holds(_item))
            {
                _carrier.Remove(_item);
                SetTaken(false);
            }
            else if (_carrier.TryTake(_item, this))
            {
                SetTaken(true);
            }
        }

        /// <summary>
        /// The carried item was handed to a customer. A single packet is gone for good; shelf
        /// stock has more boxes, so the spot stays.
        /// </summary>
        public void Consume()
        {
            if (_hideWhenTaken) IsConsumed = true;
            SetTaken(_hideWhenTaken);
        }

        /// <summary>Lets a cabinet or locker door allow or block clicks on this spot.</summary>
        public void SetReachable(bool reachable)
        {
            _reachable = reachable;
            Refresh();
        }

        private void SetTaken(bool taken)
        {
            IsTaken = taken;
            Refresh();
        }

        private void Refresh()
        {
            bool hidden = _hideWhenTaken && IsTaken;
            GameObject visual = _visual != null ? _visual : gameObject;
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true)) r.enabled = !hidden;

            // The empty spot stays clickable while the item is carried, so it can be put back.
            bool clickable = _reachable && !IsConsumed;
            foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = clickable;
        }
    }
}
