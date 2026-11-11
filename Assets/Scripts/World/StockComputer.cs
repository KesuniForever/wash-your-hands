using System;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The stock software on the back-room desk: Bauica's first task each night is
    /// "Check opening stock" (concept document, "Menit pertama"). Each row compares the sales
    /// records, the stock card and the shelf; a row turns red when they disagree, which is how
    /// the player later sees a mismatch from unrecorded stock.
    /// </summary>
    public sealed class StockComputer : MonoBehaviour, IInteractable
    {
        /// <summary>One item tracked by the software.</summary>
        [Serializable]
        public struct Item
        {
            /// <summary>Localization key of the item name.</summary>
            public string NameKey;

            /// <summary>Units at the start of the night.</summary>
            public int Start;

            /// <summary>True for the item the unrecorded sale is taken from.</summary>
            public bool TracksUnrecorded;
        }

        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private Item[] _items = new Item[0];

        /// <summary>True once the opening stock check was finished.</summary>
        public bool OpeningCheckDone { get; private set; }

        /// <summary>Starts a fresh count: the next check animates again (Day 2: Kate's count).</summary>
        public void ResetCheck() => OpeningCheckDone = false;

        /// <summary>Raised once, when the opening check's stamp lands.</summary>
        public event Action OpeningCheckFinished;

        /// <inheritdoc />
        public string PromptKey => OpeningCheckDone ? "prompt.stock_computer" : "prompt.stock_check";

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            var lines = new List<StockLine>();
            foreach (Item item in _items)
            {
                StockDocuments docs = _ledger.Stock;
                lines.Add(new StockLine
                {
                    Name = _localizer.Get(item.NameKey),
                    Recorded = item.TracksUnrecorded ? docs.InSalesBook(item.Start) : item.Start,
                    Card = item.TracksUnrecorded ? docs.OnStockCard(item.Start) : item.Start,
                    Physical = item.TracksUnrecorded ? docs.Physical(item.Start) : item.Start,
                });
            }

            _ui.ShowStock(lines, !OpeningCheckDone, () =>
            {
                if (OpeningCheckDone) return;
                OpeningCheckDone = true;
                OpeningCheckFinished?.Invoke();
            });
        }
    }
}
