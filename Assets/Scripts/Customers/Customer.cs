using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.Items;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Customers
{
    /// <summary>
    /// A customer waiting at the counter. Patience runs down in three diegetic steps (calm,
    /// impatient, annoyed) and then they leave. Clicking them opens the talk choices. A customer
    /// with a prescription is read first: until Bauica has read it there is nothing to hand over
    /// and no reason to say "one moment, I'll get it"; after reading, the talk goes on with
    /// handing over or asking them to wait. Customers without a prescription (a regular, a pickup
    /// arranged on WhatsApp) said what they want when they came in. Every reaction gets an answer
    /// from Bauica, said on her own; a single option is said, not chosen; nobody just walks off
    /// (Khelda, 7 Nov 2026). Some customers ask Bauica to set the remedy price, and some can
    /// only be refused because the owner is watching. When the visit is over they walk off to the
    /// left and only vanish once Bauica can no longer see them (Khelda, 7 Nov 2026). They also
    /// arrive on foot: out of sight on the right, along the terrace, up to the counter, and only
    /// then ring the bell (Khelda, 10 Nov 2026). While a customer and Bauica are talking, Bauica
    /// stands still and faces them until the exchange is over (Khelda, 10 Nov 2026).
    /// A customer with a served take (a recorded mocap take on their body) plays the served
    /// exchange on it, each line starting where the actor performed it (26 Nov 2026).
    /// Design: game-system-document.md §1 (challenge, tools) and §4; concept document, Night 1.
    /// </summary>
    public sealed class Customer : MonoBehaviour, IInteractable
    {
        /// <summary>How the visit ended.</summary>
        public enum Outcome { Served, LeftAngry, Refused, Talked }

        [SerializeField] private CustomerData _data;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField] private FirstPersonController _player;
        [SerializeField, Tooltip("The counter bell this customer taps on arriving, so they never just appear.")]
        private CounterBell _bell;
        [SerializeField, Min(0f), Tooltip("Seconds between the last line of a visit and the customer walking off.")]
        private float _leaveDelay = 0.6f;

        [Header("Walking off")]
        [SerializeField, Tooltip("World direction customers walk off in: left, seen from behind the counter.")]
        private Vector3 _leaveDirection = Vector3.right;
        [SerializeField, Min(0.1f)] private float _leaveSpeed = 1.2f;
        [SerializeField, Min(0f), Tooltip("Metres walked before they may vanish: past the shopfront.")]
        private float _leaveMinDistance = 3.5f;
        [SerializeField, Min(0f), Tooltip("They vanish here at the latest, even if Bauica stands outside watching.")]
        private float _leaveMaxDistance = 12f;
        [SerializeField, Tooltip("Whose sight they must leave; empty = the main camera.")]
        private Camera _viewer;

        [Header("Arriving")]
        [SerializeField, Tooltip("World direction customers come from: right, seen from behind the counter.")]
        private Vector3 _arriveFrom = Vector3.left;
        [SerializeField, Tooltip("Offset from the counter spot to the terrace lane they walk along (clear of the pillar).")]
        private Vector3 _arriveLane = new Vector3(0f, 0f, -0.3f);
        [SerializeField, Min(0.1f)] private float _arriveSpeed = 1.2f;
        [SerializeField, Min(0f), Tooltip("They start at least this far along the lane: past the shopfront.")]
        private float _arriveMinDistance = 3.5f;
        [SerializeField, Min(0f), Tooltip("They start here at the latest, even if Bauica is watching the street.")]
        private float _arriveMaxDistance = 10f;

        [Header("Talking")]
        [SerializeField, Min(0f), Tooltip("Seconds for Bauica's view to turn to the customer when an exchange starts.")]
        private float _faceSeconds = 0.35f;
        [SerializeField, Tooltip("Height above the customer's pivot that Bauica looks at (the face).")]
        private float _faceHeight = 0.65f;

        [SerializeField, Min(0.05f), Tooltip("Seconds her view takes to turn to the owner and back when a line says she glances at him.")]
        private float _glanceTurnSeconds = 0.55f;

        [SerializeField, Min(0f), Tooltip("Seconds her eyes rest on the owner.")]
        private float _glanceHoldSeconds = 0.8f;

        [SerializeField, Range(0f, 10f), Tooltip("Degrees of her small head shake after the glance.")]
        private float _shakeDegrees = 3.5f;

        [SerializeField, Min(0.1f), Tooltip("Seconds of her small head shake.")]
        private float _shakeSeconds = 0.8f;

        [Header("Served take (optional, mocap, 26 Nov 2026)")]
        [SerializeField, Tooltip("This customer's body (Model_<Who> under this object). Empty: the served lines follow reading time.")]
        private MocapActor _body;
        [SerializeField, Tooltip("Plays when the right item is handed over at the normal price and carries the served lines (Hannah B03b: she takes the parcel, asks, thanks, turns to go).")]
        private MocapTake _servedTake = new MocapTake();
        [SerializeField, Tooltip("Where the served take plays: the counter spot, facing the counter.")]
        private Transform _servedAnchor;
        [SerializeField, Tooltip("Second of the served take when the item changes hands (Bauica's first line).")]
        private float _servedStart;
        [SerializeField, Tooltip("Second of the served take at which each served line starts, in the order of the data's served lines. Fewer cues than lines: reading time is used.")]
        private float[] _servedCues = new float[0];
        [SerializeField, Min(0f), Tooltip("Seconds each served line stays up after its reading time.")]
        private float _servedLinger = 1.2f;
        [SerializeField, Tooltip("Second of the served take when she has turned to go: the usual walk off takes over there.")]
        private float _servedLeaveAt;

        private Vector3 _homePosition;
        private Quaternion _homeRotation;

        private float _waited;
        private int _stage;
        private int _stallsUsed;
        private bool _heardRunning;
        private bool _resolved;
        private bool _talking;
        private bool _prescriptionRead;
        private bool _holdingPlayer;

        /// <summary>Raised once when the visit ends, after the last line has been said.</summary>
        public event Action<Customer, Outcome> Resolved;

        /// <summary>The data this customer was set up with.</summary>
        public CustomerData Data => _data;

        /// <summary>Seconds waited, after stalling credit.</summary>
        public float Waited => _waited;

        /// <summary>The item handed over, once served.</summary>
        public DrugData ServedItem { get; private set; }

        /// <summary>True if Bauica charged this customer 5×.</summary>
        public bool ChargedMarkup { get; private set; }

        /// <summary>True once Bauica has spoken to this customer during the visit.</summary>
        public bool TalkedTo { get; private set; }

        /// <summary>True once Bauica has opened this customer's prescription during the visit.</summary>
        public bool PrescriptionRead => _prescriptionRead;

        /// <summary>True while the customer is still walking up to the counter.</summary>
        public bool Arriving { get; private set; }

        /// <inheritdoc />
        public string PromptKey => Arriving ? null : _carrier != null && !_carrier.HandsEmpty ? "prompt.hand_over" : "prompt.talk";

        private bool _homeKnown;

        private void Awake() => RememberHome();

        private void OnDisable()
        {
            Arriving = false;
            ReleasePlayer();
        }

        /// <summary>
        /// Remembers the counter spot once. A customer saved inactive in the scene has not run
        /// Awake before its first Arrive, so Arrive asks too.
        /// </summary>
        private void RememberHome()
        {
            if (_homeKnown) return;
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _homeKnown = true;
        }

        /// <summary>
        /// Starts the visit: the customer walks in from out of sight to the counter, then rings
        /// the bell and greets. Patience only starts running once they are there; until then
        /// <see cref="Arriving"/> is true and they cannot be talked to.
        /// </summary>
        public void Arrive()
        {
            RememberHome();
            gameObject.SetActive(true);
            StopAllCoroutines();
            ReleasePlayer();
            if (_body != null) _body.Stop();
            _waited = 0f;
            _stage = 0;
            _stallsUsed = 0;
            _heardRunning = false;
            _resolved = false;
            _talking = false;
            _prescriptionRead = false;
            TalkedTo = false;
            ServedItem = null;
            ChargedMarkup = false;
            Arriving = true;
            StartCoroutine(ArriveRoutine());
        }

        private IEnumerator ArriveRoutine()
        {
            yield return StreetWalk.WalkIn(transform, _homePosition, _homeRotation, _arriveFrom, _arriveLane,
                _arriveSpeed, _arriveMinDistance, _arriveMaxDistance, _viewer);
            Arriving = false;
            if (_bell != null) _bell.Ring();
            _ui.Say(_data.SpeakerKey, _data.Greet, 5f);
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (Arriving || _resolved || _talking) return;
            TalkedTo = true;

            if (_data.VisitLines != null && _data.VisitLines.Length > 0)
            {
                // A scripted visit (Day 2): the talk plays out, then they leave.
                _resolved = true;
                StartCoroutine(Conclude(Outcome.Talked, _data.VisitLines, null));
                return;
            }

            if (!string.IsNullOrEmpty(_data.RefusalChoiceKey))
            {
                // The owner is watching: nothing can be handed over, only refused.
                if (_carrier != null && !_carrier.HandsEmpty) _ui.Say("speaker.bauica_thought", "thought.owner_watching");
                _ui.ShowChoices(_data.Greet, new List<(string, Action)> { (_data.RefusalChoiceKey, Refuse) }, _data.SpeakerKey);
                return;
            }

            bool mustReadFirst = !string.IsNullOrEmpty(_data.PrescriptionKey) && !_prescriptionRead;
            List<(string, Action)> handOvers = mustReadFirst ? new List<(string, Action)>() : HandOverChoices();
            var others = new List<(string, Action)>();
            if (!string.IsNullOrEmpty(_data.PrescriptionKey)) others.Add(("choice.read_prescription", ReadPrescription));
            if (!mustReadFirst && !string.IsNullOrEmpty(_data.StallChoiceKey)) others.Add((_data.StallChoiceKey, Stall));
            others.Add(("choice.leave_be", null));
            // Above four options the hand-overs fold into one "Hand over" (design/ux/ui-theme-refresh.md §5.2).
            _ui.ShowChoices(_data.Greet, handOvers, others, _data.SpeakerKey);
        }

        private void ReadPrescription()
        {
            _prescriptionRead = true;
            _ui.ShowPaper(_data.PrescriptionKey, AfterPrescription);
        }

        /// <summary>
        /// The prescription was closed: the talk continues with what is left, so a player who
        /// just read it is not dropped back into the room mid-conversation. With only one thing
        /// left to say, Bauica simply says it.
        /// </summary>
        private void AfterPrescription()
        {
            if (_resolved || _talking) return;
            List<(string, Action)> handOvers = HandOverChoices();
            var others = new List<(string, Action)>();
            if (!string.IsNullOrEmpty(_data.StallChoiceKey)) others.Add((_data.StallChoiceKey, Stall));
            if (handOvers.Count + others.Count > 0) _ui.ShowChoices(_data.Greet, handOvers, others, _data.SpeakerKey);
        }

        /// <summary>
        /// One hand-over choice per carried item, labelled with the drug's name key (the UI adds "Hand over" and
        /// resolves the text when it draws, so a language change shows at once).
        /// </summary>
        private List<(string, Action)> HandOverChoices()
        {
            var choices = new List<(string, Action)>();
            if (_carrier == null) return choices;

            foreach (ItemCarrier.Entry entry in _carrier.Items)
            {
                DrugData item = entry.Item;
                choices.Add((item.NameKey, () => Receive(item)));
            }

            return choices;
        }

        private void Update()
        {
            if (Arriving || _resolved || _talking) return;

            if (!_ui.PanelOpen)
            {
                _waited += Time.deltaTime;
            }

            if (_stage == 0 && _waited >= _data.ImpatientAfter)
            {
                // Starting to lose patience: two quick taps on the bell ("ting-ting"), heard anywhere.
                _stage = 1;
                if (_bell != null) _bell.Ring(2);
                _ui.Say(_data.SpeakerKey, _data.Impatient);
            }

            if (_stage == 1 && _waited >= _data.AnnoyedAfter)
            {
                // Annoyed: the bell again and again ("ting-ting-ting"), never a knock on the
                // counter (Khelda, 22 Nov 2026: customers only ever use the bell).
                _stage = 2;
                if (_bell != null) _bell.Ring(3);
                _ui.Say(_data.SpeakerKey, _data.Annoyed);
            }
            if (!_data.NeverLeaves && _waited >= _data.LeavesAfter) { Finish(Outcome.LeftAngry, null, _data.Leaves); return; }

            if (!_heardRunning && _data.HearRunningMetres > 0f && !string.IsNullOrEmpty(_data.HeardRunning) &&
                _player != null && _player.Breath != null && _player.Breath.IsSprinting &&
                Vector3.Distance(_player.transform.position, transform.position) <= _data.HearRunningMetres)
            {
                _heardRunning = true;
                _ledger.AddCustomerUnease();
                _ui.Say(_data.SpeakerKey, _data.HeardRunning);
            }
        }

        private void Stall() => StartCoroutine(StallRoutine());

        private IEnumerator StallRoutine()
        {
            HoldPlayer();
            _talking = true;
            yield return _ui.SayLines(new[] { ("speaker.bauica", _data.StallChoiceKey) });
            _talking = false;
            if (_resolved)
            {
                ReleasePlayer();
                yield break;
            }

            _stallsUsed++;
            if (_stallsUsed >= _data.StallLimit)
            {
                _ledger.AddCustomerUnease();
                yield return Exchange(_data.StallSuspiciousLines, _data.StallSuspicious);
                yield break;
            }

            _waited = Mathf.Max(0f, _waited - _data.StallSeconds);
            _stage = _waited >= _data.AnnoyedAfter ? 2 : _waited >= _data.ImpatientAfter ? 1 : 0;
            yield return Exchange(null, _data.StallAccepted);
        }

        private void Refuse()
        {
            _resolved = true;
            StartCoroutine(RefuseRoutine());
        }

        private IEnumerator RefuseRoutine()
        {
            HoldPlayer();
            _talking = true;
            yield return _ui.SayLines(new[] { ("speaker.bauica", _data.RefusalChoiceKey) });
            yield return Conclude(Outcome.Refused, _data.RefusedLines, _data.RefusedReply);
        }

        private bool Accepts(DrugData item)
        {
            if (item == null) return false;
            if (item == _data.RequiredItem) return true;
            return _data.AlsoAccepts != null && Array.IndexOf(_data.AlsoAccepts, item) >= 0;
        }

        private void Receive(DrugData item)
        {
            if (!Accepts(item))
            {
                _ledger.AddTrace("trace.wrong_item");
                StartCoroutine(Exchange(_data.WrongItemLines, _data.WrongItem));
                return;
            }

            if (_data.AsksPrice)
            {
                _ui.ShowChoices("choice.price_title", new List<(string, Action)>
                {
                    (_data.PriceNormalKey, () => Serve(item, false)),
                    (_data.PriceMarkupKey, () => Serve(item, true)),
                });
                return;
            }

            Serve(item, false);
        }

        private void Serve(DrugData item, bool markup)
        {
            if (_resolved || !_carrier.Holds(item)) return;

            ItemPickup source = _carrier.SourceOf(item);
            _carrier.Remove(item);
            if (source != null) source.Consume();
            if (item.IsContraband) _ledger.AddLieStain();
            ServedItem = item;
            ChargedMarkup = markup;
            if (!markup && HasServedTake(_data.ServedLines))
            {
                _resolved = true;
                StartCoroutine(ConcludeOnTake(_data.ServedLines));
                return;
            }

            Finish(Outcome.Served, markup ? _data.MarkupLines : _data.ServedLines, markup ? _data.MarkupReaction : _data.Thanks);
        }

        /// <summary>True when the served exchange can play on the recorded take: a body, a clip and a cue per line.</summary>
        private bool HasServedTake(CustomerData.ScriptLine[] lines) =>
            _body != null && _servedTake.IsSet && lines != null && lines.Length > 0 &&
            _servedCues != null && _servedCues.Length >= lines.Length;

        /// <summary>
        /// The served exchange on the recorded take: each line starts at the second the actor
        /// performed it (she takes the item, asks, listens, thanks). Once the last line is read
        /// Bauica is free and the visit counts as over; the customer turns to go on the take, then
        /// the usual walk off carries her away from where the take left her.
        /// </summary>
        private IEnumerator ConcludeOnTake(CustomerData.ScriptLine[] lines)
        {
            HoldPlayer();
            _talking = true;
            _body.Play(_servedTake, _servedAnchor, _servedStart);
            for (int i = 0; i < lines.Length; i++)
            {
                yield return UntilTake(_servedCues[i]);
                CustomerData.ScriptLine line = lines[i];
                _ui.Say(SpeakerOf(line.Who), line.TextKey, _ui.ReadingSeconds(line.TextKey) + _servedLinger);
            }

            yield return new WaitForSeconds(_ui.ReadingSeconds(lines[lines.Length - 1].TextKey));
            ReleasePlayer();
            Resolved?.Invoke(this, Outcome.Served);
            yield return UntilTake(_servedLeaveAt);
            _body.StopInPlace(transform);
            yield return WalkAway();
            gameObject.SetActive(false);
        }

        /// <summary>Waits until the served take reaches <paramref name="seconds"/> (or stops playing).</summary>
        private IEnumerator UntilTake(float seconds)
        {
            while (_body.IsPlaying && _body.Current == _servedTake && _body.Seconds < seconds) yield return null;
        }

        private void Finish(Outcome outcome, CustomerData.ScriptLine[] lines, string fallbackKey)
        {
            _resolved = true;
            if (outcome == Outcome.LeftAngry) _ledger.AddCustomerUnease();
            StartCoroutine(Conclude(outcome, lines, fallbackKey));
        }

        /// <summary>Plays the closing exchange, then reports the outcome and walks off.</summary>
        private IEnumerator Conclude(Outcome outcome, CustomerData.ScriptLine[] lines, string fallbackKey)
        {
            _resolved = true;
            yield return Exchange(lines, fallbackKey);
            _talking = true;
            Resolved?.Invoke(this, outcome);
            yield return new WaitForSeconds(_leaveDelay);
            yield return WalkAway();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Holds Bauica still and turns her view to the customer's face for an exchange, so she
        /// listens instead of walking off mid-sentence (Khelda, 10 Nov 2026). Safe to call twice.
        /// </summary>
        private void HoldPlayer()
        {
            if (_holdingPlayer || _player == null) return;
            _holdingPlayer = true;
            _player.BeginScripted();
            if (_faceSeconds > 0f && _player.isActiveAndEnabled)
            {
                // Run on the player, so the turn finishes even if this customer is switched off.
                _player.StartCoroutine(_player.GlanceAt(transform.position + Vector3.up * _faceHeight, _faceSeconds, 0f));
            }
        }

        /// <summary>Gives Bauica back her movement after an exchange.</summary>
        private void ReleasePlayer()
        {
            if (!_holdingPlayer) return;
            _holdingPlayer = false;
            if (_player != null) _player.EndScripted();
        }

        /// <summary>
        /// Walks off to the left with a light step, and stops existing only once past the
        /// shopfront and out of the viewer's sight for a moment, never in plain view.
        /// </summary>
        private IEnumerator WalkAway()
        {
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Vector3 direction = new Vector3(_leaveDirection.x, 0f, _leaveDirection.z).normalized;
            if (direction.sqrMagnitude < 0.01f) yield break;
            Quaternion way = Quaternion.LookRotation(direction);

            float baseY = transform.position.y;
            float walked = 0f;
            float unseenFor = 0f;
            while (walked < _leaveMaxDistance)
            {
                // Turns into the way as she sets off, not in one frame; no bob: the body's
                // WalkCycle takes the steps (Khelda #5, 27 Nov 2026).
                transform.rotation = Quaternion.RotateTowards(transform.rotation, way, StreetWalk.TurnDegreesPerSecond * Time.deltaTime);
                float step = _leaveSpeed * Time.deltaTime;
                walked += step;
                Vector3 position = transform.position + direction * step;
                position.y = baseY;
                transform.position = position;

                unseenFor = StreetWalk.Seen(transform.position, _viewer) ? 0f : unseenFor + Time.deltaTime;
                if (walked >= _leaveMinDistance && unseenFor >= 0.25f) break;
                yield return null;
            }
        }

        /// <summary>
        /// Says an exchange line by line, each held long enough to read; with no exchange set,
        /// only the customer's single fallback line.
        /// </summary>
        private IEnumerator Exchange(CustomerData.ScriptLine[] lines, string fallbackKey)
        {
            HoldPlayer();
            _talking = true;
            if (lines != null && lines.Length > 0)
            {
                var run = new List<(string, string)>();
                foreach (CustomerData.ScriptLine line in lines)
                {
                    // A narration that says she glances somewhere turns her view there (Khelda, 27 Nov 2026).
                    if (line.Look != CustomerData.Look.Customer)
                    {
                        yield return _ui.SayLines(run);
                        run.Clear();
                        if (_player != null && _player.isActiveAndEnabled) _player.StartCoroutine(GlanceAtOwnerThenShake());
                    }

                    run.Add((SpeakerOf(line.Who), line.TextKey));
                }

                yield return _ui.SayLines(run);
            }
            else if (!string.IsNullOrEmpty(fallbackKey))
            {
                yield return _ui.SayLines(new[] { (_data.SpeakerKey, fallbackKey) });
            }

            _talking = false;
            ReleasePlayer();
        }

        /// <summary>
        /// Bauica's look for "You glance toward Gerald, then give the regular a small shake of the
        /// head.": her view goes to the owner's face, holds, comes back to the customer, and shakes
        /// a little. Without an owner in the shop she only shakes her head. Runs on the player.
        /// </summary>
        private IEnumerator GlanceAtOwnerThenShake()
        {
            OwnerNpc owner = FindFirstObjectByType<OwnerNpc>();
            if (owner != null)
            {
                Animator body = owner.GetComponentInChildren<Animator>();
                Transform head = body != null && body.isHuman ? body.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 face = head != null ? head.position : owner.transform.position + Vector3.up * 1.6f;
                yield return _player.GlanceAt(face, _glanceTurnSeconds, _glanceHoldSeconds);
                yield return _player.GlanceAt(transform.position + Vector3.up * _faceHeight, _glanceTurnSeconds, 0.15f);
            }

            yield return _player.ShakeHead(_shakeDegrees, _shakeSeconds);
        }

        private string SpeakerOf(CustomerData.Voice who)
        {
            switch (who)
            {
                case CustomerData.Voice.Bauica: return "speaker.bauica";
                case CustomerData.Voice.Narration: return string.Empty;
                case CustomerData.Voice.Owner: return "speaker.owner";
                case CustomerData.Voice.Kate: return "speaker.kate";
                default: return _data.SpeakerKey;
            }
        }
    }
}
