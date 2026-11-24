using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The stock card next to the narcotics cabinet, or the sales book at the counter
    /// (concept document, "Mengarang dokumen"; a fact from our pharmacy consultant). Both open as a 2D paper
    /// close-up. Once something was taken unrecorded, Bauica can fake an entry: the stock card's
    /// "out" column, or a fake sale with the same item and quantity. Each faked document is one
    /// lie stain. A wrong number hums as a trace at once.
    /// </summary>
    public sealed class FakeableDocument : MonoBehaviour, IInteractable
    {
        /// <summary>Which document this is.</summary>
        public enum Kind { StockCard, SalesBook }

        [SerializeField] private Kind _kind;
        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField, Tooltip("Units the item started the night with (stock card only).")]
        private int _startStock = 10;
        [SerializeField, Tooltip("Quantities Bauica can write.")]
        private int[] _amountOptions = { 1, 2, 3 };

        /// <summary>Raised after Bauica fakes this document.</summary>
        public event Action<FakeableDocument> Written;

        /// <summary>Which document this is.</summary>
        public Kind DocumentKind => _kind;

        /// <inheritdoc />
        public string PromptKey => _kind == Kind.StockCard ? "prompt.stock_card" : "prompt.sales_book";

        private int? WrittenAmount => _kind == Kind.StockCard ? _ledger.Stock.StockCardOut : _ledger.Stock.SalesBookOut;

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            var choices = new List<(string, Action)>();
            if (_ledger.Stock.CanWrite && !WrittenAmount.HasValue)
            {
                foreach (int amount in _amountOptions)
                {
                    int n = amount;
                    string key = _kind == Kind.StockCard ? "doc.stock_card.write" : "doc.sales_book.write";
                    choices.Add((_localizer.Format(key, n), () => Write(n)));
                }
            }

            _ui.ShowPaperText(_kind == Kind.StockCard ? StockCardText() : SalesBookText(), choices);
        }

        private void Write(int amount)
        {
            bool ok = _kind == Kind.StockCard ? _ledger.Stock.WriteStockCard(amount) : _ledger.Stock.WriteSalesBook(amount);
            if (!ok) return;

            _ledger.AddLieStain();
            if (amount != _ledger.Stock.TakenUnrecorded)
            {
                _ledger.AddTrace(_kind == Kind.StockCard ? "trace.stock_card_wrong" : "trace.sales_book_wrong");
                _ui.Say("speaker.bauica_thought", "mutter.stock_mismatch", 4f);
            }

            Written?.Invoke(this);
        }

        private string StockCardText()
        {
            var sb = new StringBuilder();
            sb.AppendLine(_localizer.Get("doc.stock_card.title"));
            sb.AppendLine(_localizer.Get("doc.stock_card.item"));
            sb.AppendLine();
            sb.AppendLine(_localizer.Get("doc.stock_card.header"));
            sb.AppendLine($"01-11     {_startStock}       –        {_startStock}      ✓");
            if (_ledger.Stock.StockCardOut.HasValue)
            {
                int n = _ledger.Stock.StockCardOut.Value;
                sb.AppendLine($"07-11     –        {n}        {_startStock - n}      B.");
            }
            else if (_ledger.Stock.CanWrite)
            {
                sb.AppendLine();
                sb.AppendLine(_localizer.Get("doc.stock_card.blank"));
            }

            return sb.ToString();
        }

        private string SalesBookText()
        {
            var sb = new StringBuilder();
            // The date comes from the string table, not the system clock (dialogue final, 12 Nov 2026).
            sb.AppendLine(_localizer.Format("doc.sales_book.title", _localizer.Get("title.date.mon")));
            sb.AppendLine();
            if (_ledger.RemedySold) sb.AppendLine(_localizer.Get("doc.sales_book.remedy"));
            if (_ledger.Stock.SalesBookOut.HasValue)
            {
                sb.AppendLine(_localizer.Format("doc.sales_book.fake_line", _ledger.Stock.SalesBookOut.Value));
            }

            if (!_ledger.RemedySold && !_ledger.Stock.SalesBookOut.HasValue)
            {
                sb.AppendLine(_localizer.Get("doc.sales_book.empty"));
            }

            if (_ledger.Stock.CanWrite && !_ledger.Stock.SalesBookOut.HasValue)
            {
                sb.AppendLine();
                sb.AppendLine(_localizer.Get("doc.sales_book.blank"));
            }

            return sb.ToString();
        }
    }
}
