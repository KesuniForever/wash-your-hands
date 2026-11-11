namespace WashYourHands.Night
{
    /// <summary>
    /// The stock mismatch from serving a regular out of the narcotics cabinet without logging it,
    /// and the two documents that can cover it (design/concept-document.md, "Mengarang dokumen":
    /// a fact from our pharmacy consultant). Covered only when both the stock card and the sales book are faked with
    /// the number actually taken. Plain C# so the rule can be unit tested.
    /// </summary>
    public sealed class StockDocuments
    {
        /// <summary>Units taken from pharmacy stock without a record.</summary>
        public int TakenUnrecorded { get; private set; }

        /// <summary>The "out" number written on the stock card, or null if not faked.</summary>
        public int? StockCardOut { get; private set; }

        /// <summary>The quantity written in the sales book, or null if not faked.</summary>
        public int? SalesBookOut { get; private set; }

        /// <summary>True once the night is over: the documents can be read, no longer written.</summary>
        public bool Closed { get; private set; }

        /// <summary>True once something was taken, so there is something to fake, until the night closes.</summary>
        public bool CanWrite => TakenUnrecorded > 0 && !Closed;

        /// <summary>Closes the night's documents (the day shift only reads them).</summary>
        public void Close() => Closed = true;

        /// <summary>Takes over every value of <paramref name="other"/> (replaying a part).</summary>
        public void CopyFrom(StockDocuments other)
        {
            if (other == null) return;
            TakenUnrecorded = other.TakenUnrecorded;
            StockCardOut = other.StockCardOut;
            SalesBookOut = other.SalesBookOut;
            Closed = other.Closed;
        }

        /// <summary>True when nothing was taken, or both documents match what was taken.</summary>
        public bool IsCovered => TakenUnrecorded == 0 ||
                                 (StockCardOut == TakenUnrecorded && SalesBookOut == TakenUnrecorded);

        /// <summary>True while a mismatch exists that the documents do not cover.</summary>
        public bool MismatchOpen => !IsCovered;

        /// <summary>Stock left on the shelf for an item that started at <paramref name="start"/>.</summary>
        public int Physical(int start) => start - TakenUnrecorded;

        /// <summary>Stock the stock card claims.</summary>
        public int OnStockCard(int start) => start - (StockCardOut ?? 0);

        /// <summary>Stock the sales records claim.</summary>
        public int InSalesBook(int start) => start - (SalesBookOut ?? 0);

        /// <summary>Records units taken without logging them.</summary>
        public void Take(int amount)
        {
            if (amount > 0) TakenUnrecorded += amount;
        }

        /// <summary>Fakes the stock card. A document can be written once.</summary>
        /// <returns>True if written; false if already written or nothing to cover.</returns>
        public bool WriteStockCard(int amount)
        {
            if (!CanWrite || StockCardOut.HasValue || amount <= 0) return false;
            StockCardOut = amount;
            return true;
        }

        /// <summary>Fakes the sales book. A document can be written once.</summary>
        /// <returns>True if written; false if already written or nothing to cover.</returns>
        public bool WriteSalesBook(int amount)
        {
            if (!CanWrite || SalesBookOut.HasValue || amount <= 0) return false;
            SalesBookOut = amount;
            return true;
        }
    }
}
