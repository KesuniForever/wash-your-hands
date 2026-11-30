using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using WashYourHands.Customers;
using WashYourHands.Items;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// Runs Night 1 as a greybox prototype (version 2), following design/concept-document.md
    /// v0.17 ("Alur babak", "Menit pertama", "Kecurigaan owner", "Mengarang dokumen").
    /// Night 1 is the onboarding night and a tour: each task introduces one place (office desk,
    /// phone, sink and compounding table, counter, storeroom, CCTV, then the narcotics cabinet
    /// or the locker). One thing happens at a time, the next beat only starts
    /// after the current task is done and a calm pause has passed (no time spent in panels
    /// counts), and customers never walk out (Khelda's playtest, 7 Nov 2026).
    /// Direction comes just in time, one step at a time (Khelda, 7 Nov 2026): the bell, the
    /// phone buzz and the owner's message are the direction; the task line names a single next
    /// step only for multi-step jobs, and only once the previous step is done (a remedy's task
    /// appears after the prescription is read); reminders fire where the action matters (hands
    /// at the mortar); a task never names the answer (no drug name, no number); and Bauica only
    /// thinks a hint out loud when the player has been stuck for a calm while (Philipp Stenger:
    /// conditional tutorials; Pascal Luban: objective before teaching, feedback right after the
    /// action). Help shrinks on later nights. Throwaway sequencing.
    /// </summary>
    public sealed partial class Night1Director : MonoBehaviour
    {
        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private CounterZone _counter;
        [SerializeField] private Transform _player;

        [Header("Office")]
        [SerializeField] private StockComputer _stockComputer;
        [SerializeField, Tooltip("Conversations: 0 pickup customer, 1 supplier, 2 owner.")]
        private DeskPhone _phone;
        [SerializeField] private CctvMonitor _cctv;
        [SerializeField] private Sink _sink;
        [SerializeField, Tooltip("The poster above the monitor; Bauica's eyes rest on it after the first reply.")]
        private Transform _posterFocus;
        [SerializeField, Min(0f)] private float _posterGlanceRange = 5f;
        [SerializeField, Min(0.1f)] private float _posterTurnSeconds = 0.8f;
        [SerializeField, Min(0f)] private float _posterHoldSeconds = 1.8f;

        [Header("Storage")]
        [SerializeField] private StorageDoor _bauicaLocker;
        [SerializeField] private StorageDoor _narcoticsCabinet;
        [SerializeField] private CompoundingStation _mortar;
        [SerializeField, Tooltip("Bauica's inventory, to know when she has fetched something.")]
        private ItemCarrier _carrier;
        [SerializeField, Tooltip("Place key of the storeroom shelf, where the driver's drug is.")]
        private string _storeroomPlaceKey = "place.storeroom_shelf";

        [Header("People")]
        [SerializeField] private OwnerNpc _owner;
        [SerializeField] private Customer _remedyCustomer;
        [SerializeField, Tooltip("A legitimate prescription for a prescription-only drug: introduces the storeroom.")]
        private Customer _driverCustomer;
        [SerializeField] private Customer _regularOne;
        [SerializeField] private Customer _regularTwo;
        [SerializeField] private Customer _pickupCustomer;
        [SerializeField, Tooltip("The morphine from the narcotics cabinet (pharmacy stock).")]
        private DrugData _pharmacyMorphine;
        [SerializeField, Min(1)] private int _morphineUnits = 2;
        [SerializeField, Tooltip("The ordered parcel in Bauica's bag (the pickup).")]
        private DrugData _parcel;

        [Header("The owner's glance (mocap B02, 26 Nov 2026)")]
        [SerializeField, Tooltip("The owner's body (Model_Gerald under his stand-in). Empty: his stand-in turns to Bauica as before.")]
        private MocapActor _ownerBody;
        [SerializeField, Tooltip("B02: hands on a box on the shelf, a slow turn to Bauica, a stare, then \"Usually?\". Its YawOffset turns his head to the anchor's forward at the line.")]
        private MocapTake _ownerGlanceTake = new MocapTake();
        [SerializeField, Tooltip("Moved at runtime onto the owner's spot and turned toward Bauica, so his stare finds her wherever she stands.")]
        private Transform _ownerGlanceAnchor;
        [SerializeField, Tooltip("Second of B02 when the glance beat starts (his hands are still on the box; he turns about a second later).")]
        private float _ownerGlanceStart = 10.8f;
        [SerializeField, Tooltip("Second of B02 when he says \"Usually?\": the owner's lines start there.")]
        private float _ownerUsuallyAt = 17f;
        [SerializeField, Tooltip("Second of B02 where Lia's hold ends: the take keeps this pose after it.")]
        private float _ownerGlanceHold = 24.5f;

        [Header("Intro")]
        [SerializeField, Tooltip("The intro cutscene (shop part); without it Night 1 opens with the three lines on black.")]
        private IntroDirector _intro;

        [Header("Next parts")]
        [SerializeField] private Day2Director _day2;
        [SerializeField] private Night2Director _night2;
        [SerializeField] private LastNightDirector _lastNight;

        [Header("Calm pauses (seconds outside panels)")]
        [SerializeField, Min(0f), Tooltip("The opening card: \"Terinspirasi dari kejadian nyata…\".")]
        private float _disclaimerSeconds = 5.5f;
        [SerializeField, Min(1f), Tooltip("Calm seconds stuck on a step before Bauica thinks a hint; it repeats after twice this.")]
        private float _waitingHintSeconds = 20f;
        [SerializeField, Min(0f)] private float _shortPause = 4f;
        [SerializeField, Min(0f)] private float _pause = 9f;
        [SerializeField, Min(0f)] private float _longPause = 14f;
        [SerializeField, Min(0f), Tooltip("Time to fake the documents before the last customer comes, unless both are done sooner.")]
        private float _documentsGrace = 35f;
        [SerializeField, Min(0f)] private float _glanceHold = 2.5f;
        [SerializeField, Min(10f), Tooltip("Bauica mutters about the mismatch after standing idle this long.")]
        private float _idleMutterSeconds = 60f;

        private float _startTime;
        private string _beat = "-";
        private Customer _current;
        private bool _currentResolved;
        private Customer.Outcome _currentOutcome;
        private bool _deadlinePassed;
        private Vector3 _lastPlayerPos;
        private float _idle;
        private FirstPersonController _openingHold;

        private void Start()
        {
            _startTime = Time.time;
            foreach (Customer c in new[] { _remedyCustomer, _driverCustomer, _regularOne, _regularTwo, _pickupCustomer })
            {
                if (c == null) continue;
                c.gameObject.SetActive(false);
                c.Resolved += OnResolved;
            }

            if (_owner != null) _owner.gameObject.SetActive(false);
            if (_counter != null)
            {
                _counter.PlayerReturned += _ =>
                {
                    if (_bauicaLocker != null) _bauicaLocker.CheckLeftOpen();
                    if (_narcoticsCabinet != null) _narcoticsCabinet.CheckLeftOpen();
                };
            }

            if (_player != null) _lastPlayerPos = _player.position;
            _ui.SetDebugProvider(DebugText);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Playtest jumps in the Esc menu, the same as F6/F7/F8 (Khelda, 10 Nov 2026).
            if (_day2 != null) _ui.AddDebugJump("menu.jump_day2", () => JumpTo(_day2.Begin));
            if (_night2 != null) _ui.AddDebugJump("menu.jump_night2", () => JumpTo(_night2.Begin));
            if (_lastNight != null) _ui.AddDebugJump("menu.jump_lastnight", () => JumpTo(_lastNight.Begin));
#endif
            StartCoroutine(Run());
        }

        /// <summary>Stops whatever part is running and starts another (playtest jumps only).</summary>
        private void JumpTo(System.Action begin)
        {
            StopLaterParts();
            begin();
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Playtest shortcut: F5 restarts the prototype. Not a player control.
            if (Keyboard.current != null && Keyboard.current.f5Key.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }

            // Playtest shortcuts: F6 jumps to Day 2, F7 to Night 2, F8 to the last night, keeping
            // whatever was played before.
            if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame && _day2 != null) JumpTo(_day2.Begin);
            if (Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame && _night2 != null) JumpTo(_night2.Begin);
            if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame && _lastNight != null) JumpTo(_lastNight.Begin);
#endif
            MutterWhenIdle();
        }

        private IEnumerator Run()
        {
            const int Pickup = 0, Supplier = 1, Owner = 2;

            // 1. Office. The very first objective is named up front (Pascal: objective before
            //    teaching); the monitor's reminder and the owner's note say it too.
            // The opening card (concept document, "Alur babak": Pembuka), then the night.
            _beat = "title";
            // Bauica is held from the first frame and the disclaimer stays black into her first
            // line, so the opening never shows the office or "Click to play" before the game
            // starts (Khelda, 24 Nov 2026).
            HoldForOpening();
            _ui.ShowTitle("title.disclaimer", _disclaimerSeconds, true);
            yield return new WaitForSeconds(_disclaimerSeconds);
            if (_intro != null && _intro.IsReady)
            {
                // The intro (intro-shot-list.md v6c): it fades in from the disclaimer's black on the
                // town road (shots 3–5, her first line as a subtitle there), or, without the road,
                // her first line typed on black, then the shop. Lines 2 and 3 fall inside the shop
                // shots and the title cuts in over the last one. It ends on black, where the shift
                // card names who is played.
                Coroutine intro = null;
                string[] firstLine = _intro.OpensOnRoad ? new string[0] : new[] { "mono.n1.1" };
                yield return _ui.PlayMonologue(firstLine, PrototypeUI.BauicaVoice, null, null,
                    onFadeIn: () =>
                    {
                        intro = StartCoroutine(_intro.Play());
                        ReleaseOpening();
                    });
                if (intro != null) yield return intro;
                Coroutine card = StartCoroutine(_ui.PlayMonologue(new string[0], PrototypeUI.BauicaVoice,
                    "title.card.night_shift", "title.date.mon", "title.card.bauica"));
                _intro.ClearBlack();
                yield return card;
            }
            else
            {
                // Who we are, in her own words, before the title (Khelda, 11 Nov 2026).
                // Three lines that keep the secret (mono.n1.4 dropped, concept v0.23), the game title, then
                // the shift card naming who is played (Khelda, 12 Nov 2026).
                yield return _ui.PlayMonologue(new[] { "mono.n1.1", "mono.n1.2", "mono.n1.3" }, PrototypeUI.BauicaVoice,
                    "title.card.night_shift", "title.date.mon", "title.card.bauica", "title.game");
            }

            ReleaseOpening();

            _beat = "stock check";
            _ui.SetObjective("obj.stock_check");
            _ui.Say("speaker.bauica_thought", "thought.start_shift", 5f);
            yield return new WaitUntil(() => _stockComputer.OpeningCheckDone && !_ui.PanelOpen);
            _ui.SetObjective(null);

            // 2. Phone: the buzz and the message toast are the direction. No task line.
            yield return Calm(_shortPause);
            _beat = "customer chat";
            _phone.Ring(Pickup);
            yield return NudgeUntil(() => _phone.HasReplied(Pickup) && !_ui.PanelOpen, "thought.phone_unanswered");
            yield return GlanceAtPoster();
            yield return Calm(_shortPause);
            _ui.Say("speaker.bauica_thought", "thought.after_chat", 5f);

            // 3. The remedy: prescription first, then the mortar (hands are caught there), then the hand-over.
            yield return Calm(_pause);
            _beat = "remedy customer";
            if (_sink != null) _sink.HandsClean = false;
            yield return PrescriptionVisit(_remedyCustomer, () => _mortar.Ordered = true,
                "obj.remedy_make", () => !_mortar.Ordered, "obj.remedy_hand");
            _mortar.Ordered = false;
            if (_currentOutcome == Customer.Outcome.Served) _ledger.SellRemedy(_remedyCustomer.ChargedMarkup);

            // 4. Phone: the supplier asks about stock.
            yield return Calm(_pause);
            _beat = "supplier chat";
            _phone.Ring(Supplier);
            yield return NudgeUntil(() => _phone.HasReplied(Supplier) && !_ui.PanelOpen, "thought.phone_unanswered");

            // 5. Storeroom. The task never names the drug: reading the prescription is the challenge.
            yield return Calm(_pause);
            _beat = "driver (storeroom)";
            yield return PrescriptionVisit(_driverCustomer, null, "obj.driver_fetch", CarriesFromStoreroom, "obj.driver_hand");

            // 6. CCTV: the owner's message is the direction; Bauica only thinks it if she does not go and look.
            yield return Calm(_pause);
            _beat = "owner chat (cctv)";
            _phone.Ring(Owner, _cctv == null);

            // Already checked before the message? Bauica remembers, but looks again in case she
            // missed something, so the player sees once more what CAM 01 covers (Khelda, 7 Nov 2026).
            bool checkedBefore = _cctv != null && _cctv.EverViewed;
            int viewsAtMessage = _cctv != null ? _cctv.ViewCount : 0;
            System.Func<bool> lookedNow = () => _cctv == null || (_cctv.ViewCount > viewsAtMessage && !_ui.PanelOpen);
            if (checkedBefore)
            {
                yield return CalmUntil(() => lookedNow() || (_phone.HasOpened(Owner) && !_ui.PanelOpen), _waitingHintSeconds);
                if (!lookedNow()) _ui.Say("speaker.bauica_thought", "thought.cctv_recheck", 6f);
            }

            yield return NudgeUntil(lookedNow, checkedBefore ? "thought.cctv_recheck" : "thought.cctv_first");
            _phone.OpenReply(Owner);
            _ui.Say("speaker.bauica_thought", "thought.cctv_seen", 6f);
            yield return NudgeUntil(() => _phone.HasReplied(Owner) && !_ui.PanelOpen, "thought.phone_unanswered");
            yield return new WaitForSeconds(2f);
            _phone.Receive(Owner, new ChatLine { DayKey = "chat.day.today", FromBauica = false, TextKey = "chat.owner.2" });

            // 7. The owner drops by; a regular gives Bauica's habit away. Suspicion +1, always.
            yield return Calm(_longPause);
            _beat = "owner arrives";
            Coroutine walkIn = StartCoroutine(_owner.WalkIn());
            yield return _ui.SayLines(new[] { ("speaker.owner", "owner.arrive"), ("speaker.bauica", "line.bauica.owner_greet") });
            yield return walkIn;
            yield return Calm(_shortPause);

            _beat = "regular one (owner watching)";
            yield return CustomerArrives(_regularOne);
            yield return EndOfVisit();

            // The regular's "you usually let me" sticks: the owner glances, asks, and only half
            // believes Bauica's excuse (Khelda, 7 Nov 2026).
            _beat = "owner glance";
            yield return new WaitForSeconds(1f);
            _ui.Say(string.Empty, "narration.owner_glance", _glanceHold + 1f);
            _ledger.AddOwnerSuspicion("reason.owner_glance");
            // On his body, B02 carries the pause, the slow turn and the stare; his line lands where
            // Gerald says it. Without it, his stand-in turns and holds the look.
            if (PlayOwnerGlance()) yield return new WaitUntil(() => !_ownerBody.IsPlaying || _ownerBody.Seconds >= _ownerUsuallyAt);
            else yield return _owner.Glance(_glanceHold);
            yield return _ui.SayLines(new[]
            {
                ("speaker.owner", "line.owner.usually"),
                ("speaker.bauica", "line.bauica.owner_excuse"),
                ("speaker.owner", "owner.leave"),
                ("speaker.bauica", "line.bauica.owner_bye"),
            });
            // Off the take where he stands, facing where he faces, so his walk out starts without a jump.
            if (_ownerBody != null && _ownerBody.Current == _ownerGlanceTake) _ownerBody.StopInPlace(_owner.transform);
            yield return _owner.WalkOut();

            // 8. The second regular, once the owner is gone. Bauica's dilemma is voiced once she
            //    has heard the request: the narcotics cabinet, or her own bag.
            yield return Calm(_pause);
            _beat = "regular two";
            yield return CustomerArrives(_regularTwo);
            yield return new WaitUntil(() => _currentResolved || (_regularTwo.TalkedTo && !_ui.PanelOpen));
            if (!_currentResolved) _ui.Say("speaker.bauica_thought", "thought.regular2", 6f);
            yield return EndOfVisit();
            if (_currentOutcome == Customer.Outcome.Served && _regularTwo.ServedItem == _pharmacyMorphine)
            {
                _ledger.Stock.Take(_morphineUnits);
                _ui.SetObjective("obj.fake_docs");
                yield return new WaitForSeconds(1f);
                _ui.Say("speaker.bauica_thought", "thought.fake_docs", 6f);
                StartCoroutine(ClearDocsTaskWhenDone());
                yield return CalmUntil(() => DocsWritten, _documentsGrace);
            }

            // 9. The pickup. The parcel's place was planted after her message; a hint only if
            //    Bauica does not fetch it. Faking is still possible until she has left. Handed
            //    over, the exchange plays on Hannah's take B03b (the pickup customer's served take).
            yield return Calm(_pause);
            _beat = "pickup customer";
            yield return CustomerArrives(_pickupCustomer);
            if (_ledger.Stock.MismatchOpen && !_currentResolved) _ui.Say("speaker.bauica_thought", "thought.docs_deadline", 6f);
            yield return NudgeUntil(() => _currentResolved || (_carrier != null && _carrier.Holds(_parcel)), "thought.parcel_where");
            yield return EndOfVisit();

            // Deadline: the last customer of Night 1 has left.
            _deadlinePassed = true;
            if (_ledger.Stock.MismatchOpen)
            {
                _ledger.AddTrace("trace.mismatch_open");
                _ui.Say("speaker.bauica_thought", "mutter.stock_mismatch", 4f);
                yield return new WaitForSeconds(4f);
            }

            _beat = "end";
            yield return new WaitForSeconds(3f);
            string end = _localizer.Get("summary.title") + "\n\n" + _ledger.Summary(_localizer);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F5 restarts only in dev builds (Update below), so only they mention it (release 1.0.0).
            end += "\n" + _localizer.Get("summary.restart");
#endif
            _ui.ShowEnd(end, _day2 != null ? "ui.continue_day2" : null, _day2 != null ? (System.Action)_day2.Begin : null);
        }

        /// <summary>Waits until <paramref name="seconds"/> have passed with no panel open.</summary>
        private IEnumerator Calm(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                if (!_ui.PanelOpen) t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>Waits until <paramref name="done"/> is true, or <paramref name="maxSeconds"/> of calm have passed.</summary>
        private IEnumerator CalmUntil(System.Func<bool> done, float maxSeconds)
        {
            float t = 0f;
            while (t < maxSeconds && !done())
            {
                if (!_ui.PanelOpen) t += Time.deltaTime;
                yield return null;
            }
        }

        /// <summary>
        /// A customer arrives. The counter bell is the announcement, so no task line; if Bauica
        /// has not come to talk after a calm while, she notices out loud once (later, the
        /// customer's own impatient "ting-ting" does the reminding).
        /// </summary>
        private IEnumerator CustomerArrives(Customer customer)
        {
            _current = customer;
            _currentResolved = false;
            customer.Arrive();
            // They walk up from the street first; the bell and the waiting start at the counter.
            yield return new WaitUntil(() => !customer.Arriving || !customer.gameObject.activeInHierarchy);
            yield return CalmUntil(() => customer.TalkedTo || _currentResolved, _waitingHintSeconds);
            if (!customer.TalkedTo && !_currentResolved) _ui.Say("speaker.bauica_thought", "thought.customer_waiting", 5f);
        }

        /// <summary>
        /// A customer with a prescription, one step at a time: nothing until it is read; then the
        /// task names where to get or make the item; once she has it, the task says to hand it
        /// over (and goes back if she puts it down).
        /// </summary>
        private IEnumerator PrescriptionVisit(Customer customer, System.Action onRead, string fetchTaskKey,
            System.Func<bool> fetched, string handTaskKey)
        {
            // Over once the item changes hands: the goodbyes that follow need no task line.
            System.Func<bool> over = () => _currentResolved || customer.ServedItem != null;
            yield return CustomerArrives(customer);
            yield return new WaitUntil(() => over() || (customer.PrescriptionRead && !_ui.PanelOpen));
            if (!over()) onRead?.Invoke();
            while (!over())
            {
                _ui.SetObjective(fetchTaskKey);
                yield return new WaitUntil(() => over() || fetched());
                if (over()) break;
                _ui.SetObjective(handTaskKey);
                yield return new WaitUntil(() => over() || !fetched());
            }

            _ui.SetObjective(null);
            yield return EndOfVisit();
        }

        /// <summary>Waits until the current visit is resolved, then clears the task line.</summary>
        private IEnumerator EndOfVisit()
        {
            yield return new WaitUntil(() => _currentResolved);
            yield return new WaitForSeconds(2.5f);
            _current = null;
            _ui.SetObjective(null);
        }

        /// <summary>
        /// Waits for <paramref name="done"/>. After each calm stretch without it, Bauica thinks the
        /// hint: first after the waiting-hint time, then every twice that (Philipp Stenger:
        /// conditional tutorial when a step is not done in time).
        /// </summary>
        private IEnumerator NudgeUntil(System.Func<bool> done, string thoughtKey)
        {
            float wait = _waitingHintSeconds;
            while (!done())
            {
                yield return CalmUntil(done, wait);
                if (done()) yield break;
                _ui.Say("speaker.bauica_thought", thoughtKey, 5f);
                wait = _waitingHintSeconds * 2f;
            }
        }

        /// <summary>
        /// The first minute's irony (concept document, "Menit pertama", 0:55): right after
        /// Bauica answers "Oke, Kak, ditunggu.", her eyes rest on the poster for a moment.
        /// </summary>
        /// <summary>Holds Bauica still for the opening (the disclaimer and her first line).</summary>
        private void HoldForOpening()
        {
            if (_openingHold != null || _player == null) return;
            _openingHold = _player.GetComponent<FirstPersonController>();
            if (_openingHold != null) _openingHold.BeginScripted();
        }

        /// <summary>Ends <see cref="HoldForOpening"/> once something else holds her (the intro), or the opening is over.</summary>
        private void ReleaseOpening()
        {
            if (_openingHold == null) return;
            _openingHold.EndScripted();
            _openingHold = null;
        }

        private IEnumerator GlanceAtPoster()
        {
            if (_posterFocus == null || _player == null) yield break;
            var controller = _player.GetComponent<FirstPersonController>();
            if (controller == null || Vector3.Distance(_player.position, _posterFocus.position) > _posterGlanceRange) yield break;
            yield return controller.GlanceAt(_posterFocus.position, _posterTurnSeconds, _posterHoldSeconds);
        }

        /// <summary>
        /// Plays B02 on the owner's body from his spot: the anchor is set where he stands and turned
        /// toward Bauica, so the stare (and his line) is aimed at her. False without the body, the
        /// take or the anchor.
        /// </summary>
        private bool PlayOwnerGlance()
        {
            if (_ownerBody == null || !_ownerGlanceTake.IsSet || _ownerGlanceAnchor == null || _owner == null) return false;
            Transform owner = _owner.transform;
            Vector3 toHer = _player != null ? _player.position - owner.position : owner.forward;
            toHer.y = 0f;
            Quaternion facing = toHer.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toHer.normalized, Vector3.up) : owner.rotation;
            _ownerGlanceAnchor.SetPositionAndRotation(owner.position, facing);
            _ownerBody.Play(_ownerGlanceTake, _ownerGlanceAnchor, _ownerGlanceStart);
            _ownerBody.FreezeAt(_ownerGlanceHold);
            return true;
        }

        private bool DocsWritten => _ledger.Stock.StockCardOut.HasValue && _ledger.Stock.SalesBookOut.HasValue;

        private IEnumerator ClearDocsTaskWhenDone()
        {
            yield return new WaitUntil(() => DocsWritten || _deadlinePassed);
            if (DocsWritten) _ui.SetObjective(null);
        }

        private bool CarriesFromStoreroom()
        {
            if (_carrier == null) return true;
            foreach (ItemCarrier.Entry entry in _carrier.Items)
            {
                if (entry.Source != null && entry.Source.PlaceKey == _storeroomPlaceKey) return true;
            }

            return false;
        }

        private void OnResolved(Customer customer, Customer.Outcome outcome)
        {
            if (customer != _current) return;
            _currentOutcome = outcome;
            _currentResolved = true;
        }

        /// <summary>Stops Night 1 and any later part that is running (test shortcuts only).</summary>
        private void StopLaterParts()
        {
            EndNight1Now();
            if (_day2 != null) _day2.StopAllCoroutines();
            if (_night2 != null) _night2.StopAllCoroutines();
            if (_lastNight != null) _lastNight.Stop();
        }

        /// <summary>Stops Night 1 where it is (test shortcuts only).</summary>
        private void EndNight1Now()
        {
            StopAllCoroutines();
            ReleaseOpening();
            if (_intro != null) _intro.Abort();
            _deadlinePassed = true;
            _current = null;
            foreach (Customer c in new[] { _remedyCustomer, _driverCustomer, _regularOne, _regularTwo, _pickupCustomer })
            {
                if (c != null) c.gameObject.SetActive(false);
            }

            if (_owner != null) _owner.gameObject.SetActive(false);
            _ui.SetObjective(null);
        }

        private void MutterWhenIdle()
        {
            if (_player == null) return;

            if ((_player.position - _lastPlayerPos).sqrMagnitude > 0.0025f)
            {
                _lastPlayerPos = _player.position;
                _idle = 0f;
                return;
            }

            _idle += Time.deltaTime;
            if (_idle < _idleMutterSeconds) return;
            _idle = 0f;
            if (_ledger.Stock.MismatchOpen && !_deadlinePassed) _ui.Say("speaker.bauica_thought", "mutter.stock_mismatch", 4f);
        }

        private string DebugText()
        {
            StockDocuments s = _ledger.Stock;
            string customer = _current != null
                ? $"{_localizer.Get(_current.Data.SpeakerKey)}: {_current.Waited:F0}s"
                : "-";
            return $"t = {Time.time - _startTime:F0}s · beat: {_beat}\ncustomer: {customer}\n" +
                   $"owner suspicion: {_ledger.OwnerSuspicion} · unease: {_ledger.CustomerUnease}\n" +
                   $"stock taken {s.TakenUnrecorded} · card {s.StockCardOut?.ToString() ?? "-"} · book {s.SalesBookOut?.ToString() ?? "-"} · covered {s.IsCovered}\n" +
                   $"locker open: {(_bauicaLocker != null && _bauicaLocker.IsOpen)} · cabinet open: {(_narcoticsCabinet != null && _narcoticsCabinet.IsOpen)}\n" +
                   $"at counter: {(_counter != null && _counter.PlayerInside)}";
        }
    }
}
