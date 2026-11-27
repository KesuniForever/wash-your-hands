using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using WashYourHands.Localization;
using WashYourHands.Shell;

namespace WashYourHands.Night
{
    /// <summary>
    /// What the night has recorded against Bauica: traces (design/game-system-document.md §1),
    /// lie stains, the owner's hidden suspicion with its reasons (concept document, "Kecurigaan
    /// owner"), the 5× remedy price, the stock documents and CAM 01 footage. Every new trace plays
    /// the low hum (§4: one distinctive hum per trace, no HUD).
    /// </summary>
    public sealed class NightLedger : MonoBehaviour
    {
        [SerializeField, Tooltip("2D source for the trace hum.")]
        private AudioSource _traceSting;

        private readonly List<string> _traces = new List<string>();
        private readonly List<string> _suspicionReasons = new List<string>();

        /// <summary>Localization keys of the traces left so far, in order.</summary>
        public IReadOnlyList<string> Traces => _traces;

        /// <summary>Number of lie stains on Bauica's hands.</summary>
        public int LieStains { get; private set; }

        /// <summary>The owner's hidden suspicion (no meter; he shows it in the world).</summary>
        public int OwnerSuspicion { get; private set; }

        /// <summary>Localization keys of what raised the owner's suspicion, one per point.</summary>
        public IReadOnlyList<string> SuspicionReasons => _suspicionReasons;

        /// <summary>Customers who grew uneasy (running, stalling, walking out). Not the owner's suspicion.</summary>
        public int CustomerUnease { get; private set; }

        /// <summary>True once a remedy was sold at 5×: the customer complains to the owner (Night 2).</summary>
        public bool MarkupCharged { get; private set; }

        /// <summary>True once a remedy was sold; the sales book logs it at the normal price.</summary>
        public bool RemedySold { get; private set; }

        /// <summary>Times CAM 01 recorded Bauica at her bag. Footage is evidence until deleted.</summary>
        public int Cam01Recordings { get; private set; }

        /// <summary>The unrecorded stock and the documents that may cover it.</summary>
        public StockDocuments Stock { get; } = new StockDocuments();

        /// <summary>Raised after a trace is added, with its key.</summary>
        public event Action<string> TraceAdded;

        /// <summary>Records a trace and plays the trace hum.</summary>
        public void AddTrace(string traceKey)
        {
            _traces.Add(traceKey);
            if (_traceSting != null)
            {
                _traceSting.Play();
                // Settings (front-end shell, 26 Nov): a caption for the trace hum (only when Sound captions is On).
                SoundCaptions.Raise("caption.trace");
            }
            TraceAdded?.Invoke(traceKey);
        }

        /// <summary>Adds a lie stain (a dirty choice was made).</summary>
        public void AddLieStain() => LieStains++;

        /// <summary>Raises the owner's suspicion by one point for <paramref name="reasonKey"/>.</summary>
        public void AddOwnerSuspicion(string reasonKey)
        {
            OwnerSuspicion++;
            _suspicionReasons.Add(reasonKey);
        }

        /// <summary>A customer grew uneasy.</summary>
        public void AddCustomerUnease() => CustomerUnease++;

        /// <summary>A remedy was sold, at the normal price or at 5×.</summary>
        public void SellRemedy(bool markup)
        {
            RemedySold = true;
            if (markup) MarkupCharged = true;
        }

        /// <summary>CAM 01 recorded Bauica at her bag: footage plus a trace.</summary>
        public void RecordCam01(string traceKey)
        {
            Cam01Recordings++;
            AddTrace(traceKey);
        }

        /// <summary>A copy of everything recorded so far, to replay a part from the same state.</summary>
        public sealed class State
        {
            internal readonly List<string> Traces = new List<string>();
            internal readonly List<string> Reasons = new List<string>();
            internal int LieStains, Suspicion, Unease, Cam01;
            internal bool Markup, Remedy;
            internal readonly StockDocuments Stock = new StockDocuments();
        }

        /// <summary>Copies the current state (the last night keeps one to replay from).</summary>
        public State Snapshot()
        {
            var s = new State { LieStains = LieStains, Suspicion = OwnerSuspicion, Unease = CustomerUnease, Cam01 = Cam01Recordings, Markup = MarkupCharged, Remedy = RemedySold };
            s.Traces.AddRange(_traces);
            s.Reasons.AddRange(_suspicionReasons);
            s.Stock.CopyFrom(Stock);
            return s;
        }

        /// <summary>Puts back a state taken with <see cref="Snapshot"/>.</summary>
        public void Restore(State s)
        {
            if (s == null) return;
            _traces.Clear();
            _traces.AddRange(s.Traces);
            _suspicionReasons.Clear();
            _suspicionReasons.AddRange(s.Reasons);
            LieStains = s.LieStains;
            OwnerSuspicion = s.Suspicion;
            CustomerUnease = s.Unease;
            Cam01Recordings = s.Cam01;
            MarkupCharged = s.Markup;
            RemedySold = s.Remedy;
            Stock.CopyFrom(s.Stock);
        }

        /// <summary>End-of-Night-1 summary for the prototype: suspicion now, what waits for Night 2, evidence for morning.</summary>
        public string Summary(Localizer localizer)
        {
            var sb = new StringBuilder();
            sb.AppendLine(localizer.Format("summary.suspicion", OwnerSuspicion));
            foreach (string key in _suspicionReasons) sb.AppendLine("  · " + localizer.Get(key));

            sb.AppendLine(localizer.Get("summary.pending"));
            bool any = false;
            if (MarkupCharged) { sb.AppendLine("  · " + localizer.Get("pending.markup")); any = true; }
            if (Stock.MismatchOpen) { sb.AppendLine("  · " + localizer.Get("pending.mismatch")); any = true; }
            if (!any) sb.AppendLine("  · " + localizer.Get("pending.none"));

            sb.AppendLine(localizer.Get("summary.evidence"));
            sb.AppendLine("  · " + (Cam01Recordings > 0
                ? localizer.Format("evidence.cam01", Cam01Recordings)
                : localizer.Get("evidence.none")));

            sb.AppendLine(localizer.Format("summary.stains", LieStains));
            sb.AppendLine(localizer.Format("summary.traces", _traces.Count));
            foreach (string key in _traces) sb.AppendLine("  · " + localizer.Get(key));
            return sb.ToString();
        }
    }
}
