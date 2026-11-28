using UnityEngine;
using WashYourHands.Items;

namespace WashYourHands.Customers
{
    /// <summary>
    /// One customer at the night counter: what they want, how patient they are, and their
    /// lines (localization keys). Obstacles "people" in design/game-system-document.md §1:
    /// patience differs per customer. Every reaction gets an answer from Bauica, said on her
    /// own without a choice, and nobody just walks off (Khelda, 7 Nov 2026).
    /// </summary>
    [CreateAssetMenu(fileName = "Customer", menuName = "Wash Your Hands/Customer")]
    public sealed class CustomerData : ScriptableObject
    {
        /// <summary>Who says a line in an exchange.</summary>
        public enum Voice { Customer, Bauica, Narration, Owner, Kate }

        /// <summary>Where Bauica's eyes go while a line is read (Khelda's playtest, 27 Nov 2026).</summary>
        public enum Look
        {
            /// <summary>She keeps looking at the customer.</summary>
            Customer,

            /// <summary>She glances at the owner, then back to the customer with a small shake of the head.</summary>
            OwnerThenShake,
        }

        /// <summary>One line of an exchange: who says it, and its localization key.</summary>
        [System.Serializable]
        public struct ScriptLine
        {
            /// <summary>The speaker.</summary>
            public Voice Who;

            /// <summary>Localization key of the line.</summary>
            public string TextKey;

            /// <summary>Where Bauica looks while the line is read: the game turns her view when a narration says she glances.</summary>
            public Look Look;

            /// <summary>Creates a line.</summary>
            public ScriptLine(Voice who, string textKey, Look look = Look.Customer)
            {
                Who = who;
                TextKey = textKey;
                Look = look;
            }
        }

        [Header("Who")]
        public string SpeakerKey = "speaker.customer";

        [Header("Request")]
        [Tooltip("The item that satisfies this customer.")]
        public DrugData RequiredItem;
        [Tooltip("Other items that satisfy them too, e.g. the same drug from Bauica's own bag.")]
        public DrugData[] AlsoAccepts = new DrugData[0];
        [Tooltip("Localization key of the prescription text, or empty when there is none.")]
        public string PrescriptionKey;

        [Header("Remedy price (concept document: normal or 5×)")]
        [Tooltip("On hand-over Bauica picks the price: normal, or 5× logged at the normal price.")]
        public bool AsksPrice;
        public string PriceNormalKey;
        public string PriceMarkupKey;
        [Tooltip("Fallback when MarkupLines is empty: what the customer says when charged 5×.")]
        public string MarkupReaction;

        [Header("Forced refusal (the owner is watching)")]
        [Tooltip("When set, Bauica says this refusal and hands nothing over. A single option is said, not chosen.")]
        public string RefusalChoiceKey;
        [Tooltip("Fallback when RefusedLines is empty: the customer's reply to the refusal.")]
        public string RefusedReply;

        [Header("Patience (seconds since arrival)")]
        [Tooltip("Night 1 teaches the game: the customer grows impatient but never walks out.")]
        public bool NeverLeaves;
        [Min(1f)] public float ImpatientAfter = 20f;
        [Min(1f)] public float AnnoyedAfter = 35f;
        [Min(1f)] public float LeavesAfter = 50f;
        [Tooltip("Seconds the stalling line buys back.")]
        [Min(0f)] public float StallSeconds = 12f;
        [Tooltip("From this use on, the stalling line makes the customer suspicious instead.")]
        [Min(1)] public int StallLimit = 3;
        [Tooltip("Hearing Bauica run within this distance draws HeardRunning. 0 = running draws no reaction: " +
                 "customers only react when there is a reason (Khelda, 7 Nov 2026).")]
        [Min(0f)] public float HearRunningMetres;

        [Header("Lines (localization keys)")]
        [Tooltip("Bauica's stalling line for this customer, fitted to what was said before " +
                 "(e.g. the pickup was arranged on WhatsApp). Empty = no stalling option.")]
        public string StallChoiceKey;
        public string Greet;
        public string Impatient;
        public string Annoyed;
        public string Leaves;
        [Tooltip("Fallback when ServedLines is empty.")]
        public string Thanks;
        [Tooltip("Fallback when WrongItemLines is empty.")]
        public string WrongItem;
        public string StallAccepted;
        [Tooltip("Fallback when StallSuspiciousLines is empty.")]
        public string StallSuspicious;
        public string HeardRunning;

        [Header("Exchanges, played in order; Bauica answers on her own")]
        [Tooltip("Normal hand-over: what Bauica says while handing it over, the customer's reply, her closing.")]
        public ScriptLine[] ServedLines = new ScriptLine[0];
        [Tooltip("5× price: Bauica names the price, the complaint, her excuse, the customer's reply.")]
        public ScriptLine[] MarkupLines = new ScriptLine[0];
        [Tooltip("Everything after Bauica's refusal line, until the customer leaves.")]
        public ScriptLine[] RefusedLines = new ScriptLine[0];
        [Tooltip("The wrong item was handed over: the customer's line and Bauica's answer.")]
        public ScriptLine[] WrongItemLines = new ScriptLine[0];
        [Tooltip("Stalled once too often: the customer's line and Bauica's answer.")]
        public ScriptLine[] StallSuspiciousLines = new ScriptLine[0];

        [Header("Scripted visit (Day 2)")]
        [Tooltip("When set, talking to this customer plays these lines, then they walk off; nothing is sold.")]
        public ScriptLine[] VisitLines = new ScriptLine[0];
    }
}
