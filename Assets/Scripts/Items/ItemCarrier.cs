using System.Collections.Generic;
using UnityEngine;
using WashYourHands.Localization;
using WashYourHands.Player;

namespace WashYourHands.Items
{
    /// <summary>
    /// What Bauica carries: up to <see cref="Capacity"/> different items (3 by default, so she
    /// can bring the look-alike boxes from the storeroom to the counter, but has to put back
    /// what she does not need). Each item remembers the spot it came from; clicking that spot
    /// again puts it back. The I key opens the list (PrototypeUI). Shows a prototype
    /// "Carrying: ..." line until the 3D hands exist (design/game-system-document.md §2).
    /// </summary>
    public sealed class ItemCarrier : MonoBehaviour
    {
        /// <summary>One carried item and the spot it was taken from (null if made, e.g. the remedy).</summary>
        public readonly struct Entry
        {
            /// <summary>The carried item.</summary>
            public readonly DrugData Item;

            /// <summary>The spot it came from, or null.</summary>
            public readonly ItemPickup Source;

            /// <summary>Creates an entry.</summary>
            public Entry(DrugData item, ItemPickup source)
            {
                Item = item;
                Source = source;
            }
        }

        [SerializeField] private Localizer _localizer;
        [SerializeField] private FirstPersonController _controller;
        [SerializeField, Min(1), Tooltip("How many different items Bauica can carry at once.")]
        private int _capacity = 3;

        private readonly List<Entry> _items = new List<Entry>();
        private GUIStyle _style;

        /// <summary>How many different items Bauica can carry at once.</summary>
        public int Capacity => _capacity;

        /// <summary>How many items she carries now.</summary>
        public int Count => _items.Count;

        /// <summary>The carried items, oldest first.</summary>
        public IReadOnlyList<Entry> Items => _items;

        /// <summary>True when Bauica carries nothing.</summary>
        public bool HandsEmpty => _items.Count == 0;

        /// <summary>True when no more items fit.</summary>
        public bool IsFull => _items.Count >= _capacity;

        /// <summary>True when <paramref name="item"/> is among the carried items.</summary>
        public bool Holds(DrugData item) => IndexOf(item) >= 0;

        /// <summary>The spot <paramref name="item"/> was taken from, or null.</summary>
        public ItemPickup SourceOf(DrugData item)
        {
            int i = IndexOf(item);
            return i >= 0 ? _items[i].Source : null;
        }

        /// <summary>Adds <paramref name="item"/> if there is room and it is not carried yet.</summary>
        /// <param name="item">The item to carry.</param>
        /// <param name="source">The spot it came from, so it can be put back there.</param>
        /// <returns>True if the item was taken.</returns>
        public bool TryTake(DrugData item, ItemPickup source = null)
        {
            if (item == null || IsFull || Holds(item)) return false;
            _items.Add(new Entry(item, source));
            return true;
        }

        /// <summary>Removes <paramref name="item"/> (put back, or handed to a customer).</summary>
        /// <returns>True if it was carried.</returns>
        public bool Remove(DrugData item)
        {
            int i = IndexOf(item);
            if (i < 0) return false;
            _items.RemoveAt(i);
            return true;
        }

        /// <summary>Puts everything back where it came from (a new shift starts with empty hands).</summary>
        public void ReturnAll()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                Entry entry = _items[i];
                if (entry.Source != null) entry.Source.Interact(null);   // a held item's spot takes it back
                else _items.RemoveAt(i);
            }

            _items.Clear();
        }

        private int IndexOf(DrugData item)
        {
            if (item == null) return -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Item == item) return i;
            }

            return -1;
        }

        private void OnGUI()
        {
            if (_items.Count == 0 || _controller == null || !_controller.HasControl) return;

            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, fontSize = 16, wordWrap = true };
            var names = new string[_items.Count];
            for (int i = 0; i < _items.Count; i++) names[i] = _localizer.Get(_items[i].Item.NameKey);
            string text = _localizer.Format("ui.carrying", string.Join(", ", names), _items.Count, _capacity);
            GUI.Label(new Rect(Screen.width * 0.2f, Screen.height - 70f, Screen.width * 0.6f, 50f), text, _style);
        }
    }
}
