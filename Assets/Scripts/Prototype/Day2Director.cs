using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Customers;
using WashYourHands.Items;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// Day 2 (concept document, "Alur babak"): a short day shift played as Kate, the day-shift
    /// coworker, in daylight. Kate counts the stock and finds the morphine mismatch if Night 1
    /// left one; a mother complains about the 5× remedy in front of the owner, only if Bauica
    /// charged it; then a cutscene with black bars: the abortion-pill customer comes without a
    /// message, asking for "the night-shift girl", and the owner and Kate exchange a look (no
    /// points). Night 1's choices carry over through the shared <see cref="NightLedger"/>, and
    /// Night 2's questions follow from what happened here. Throwaway sequencing.
    /// </summary>
    public sealed partial class Day2Director : MonoBehaviour
    {
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private FirstPersonController _player;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField] private Night2Director _night2;

        [Header("Places and people")]
        [SerializeField, Tooltip("Where Kate starts her shift (the office desk).")]
        private Transform _spawn;
        [SerializeField] private StockComputer _stockComputer;
        [SerializeField] private OwnerNpc _owner;
        [SerializeField, Tooltip("On the owner: Kate reports the mismatch to him.")]
        private ScriptedTalk _ownerTalk;
        [SerializeField, Tooltip("The mother who paid 5× on Night 1 (Day 2 complaint).")]
        private Customer _complaintCustomer;
        [SerializeField, Tooltip("The abortion-pill customer, who starts the cutscene.")]
        private ScriptedTalk _cutsceneCustomer;
        [SerializeField] private CounterBell _bell;
        [SerializeField, Tooltip("Night 1 things that must not be around in the day (its customers).")]
        private GameObject[] _hideAtDayStart = new GameObject[0];

        [Header("Cutscene")]
        [SerializeField, Min(0f), Tooltip("Seconds from play to black before the cutscene (Khelda, 27 Nov 2026).")]
        private float _cutsceneFadeOutSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("Seconds from black into the cutscene's first shot.")]
        private float _cutsceneFadeInSeconds = 0.9f;
        [SerializeField] private Camera _cutsceneCamera;
        [SerializeField, Tooltip("Kate seen from outside, behind the counter, for the cutscene.")]
        private Transform _kateBody;
        [SerializeField, Min(0.2f)] private float _skipHoldSeconds = 1f;

        [Header("Cutscene take (mocap B06, take-log 24 Nov 2026)")]
        [SerializeField, Tooltip("Plays Kate's recorded take on the cutscene body. Empty: she stands still and lines follow reading time.")]
        private MocapActor _kateActor;
        [SerializeField, Tooltip("B06: Kate answers, asks, then turns to the owner.")]
        private MocapTake _kateTake = new MocapTake();
        [SerializeField, Tooltip("Where Kate stands for the take; its forward faces the customer.")]
        private Transform _kateAnchor;
        [SerializeField, Tooltip("Where the owner stands when he comes out and sees her go: in Kate's eyeline at the end of the take.")]
        private Transform _ownerWitnessSpot;
        [SerializeField, Tooltip("Seconds into the take for each beat: c1, k1, c2, k2, pause, c3, she leaves, owner_who, k3, look, end. From the B06 recording's audio.")]
        private float[] _takeCues = { 0.3f, 2.6f, 8.6f, 14.6f, 18.0f, 19.8f, 25.6f, 30.6f, 34.6f, 38.0f, 42.8f };

        [Header("The customer's and the owner's takes (mocap B05, B07, 26 Nov 2026)")]
        [SerializeField, Tooltip("The customer's body (Model_Hannah under her stand-in). Empty: she stands on her idle loop.")]
        private MocapActor _customerBody;
        [SerializeField, Tooltip("B05: she asks for the night-shift girl, steps in, says why, freezes, looks at the counter, steps back.")]
        private MocapTake _customerTake = new MocapTake();
        [SerializeField, Tooltip("Where B05 plays: her counter spot, facing Kate.")]
        private Transform _customerAnchor;
        [SerializeField, Tooltip("Second of B05 when Kate's take starts: Lia acted to the same cues, so her beats then land on Kate's.")]
        private float _customerTakeStart = 10.4f;
        [SerializeField, Tooltip("The owner's body (Model_Gerald under his stand-in). Empty: his stand-in turns to Kate by code.")]
        private MocapActor _ownerBody;
        [SerializeField, Tooltip("B07: he watches her go, sweeps his eyes to Kate, \"Who was that?\", and listens to her answer.")]
        private MocapTake _ownerTake = new MocapTake();
        [SerializeField, Tooltip("Where B07 plays: his hips land on the witness spot and his head finds Kate as he asks.")]
        private Transform _ownerAnchor;
        [SerializeField, Tooltip("Second of B07 when he asks \"Who was that?\": it lands on Kate's owner_who cue.")]
        private float _ownerAsksAt = 19f;
        [SerializeField, Tooltip("Second of B07 where Lia's hold ends: the take keeps this pose after it.")]
        private float _ownerHold = 26.5f;

        [Header("Cutscene shots (Khelda, 10 Nov 2026)")]
        [SerializeField, Tooltip("Behind Kate's shoulder, on the customer's face (she speaks).")]
        private Transform _shotOverKate;
        [SerializeField, Tooltip("Behind the customer's shoulder, on Kate's face (Kate speaks).")]
        private Transform _shotOverCustomer;
        [SerializeField, Tooltip("Side-on: both of them, the counter between them (the silence).")]
        private Transform _shotTwo;
        [SerializeField, Range(10f, 80f)] private float _overShoulderFov = 40f;
        [SerializeField, Range(10f, 80f), Tooltip("\"The one from yesterday didn't work\": closer on her face.")]
        private float _closeUpFov = 27f;
        [SerializeField, Range(10f, 80f)] private float _twoShotFov = 50f;
        [SerializeField, Tooltip("From the terrace: the customer going, the owner who came out, and Kate turning to him (take only). Empty: the wide shot.")]
        private Transform _shotEnd;
        [SerializeField, Range(10f, 80f)] private float _endFov = 45f;
        [SerializeField, Min(0f), Tooltip("The two-shot creeps in this far while it holds, metres.")]
        private float _twoShotPush = 0.3f;
        [SerializeField, Min(0.1f)] private float _twoShotPushSeconds = 8f;

        [Header("Handheld camera (Khelda, 11 Nov 2026)")]
        [SerializeField, Min(0f), Tooltip("How far the cutscene camera tilts, degrees.")]
        private float _handheldDegrees = 0.5f;
        [SerializeField, Min(0f), Tooltip("How far the cutscene camera drifts, metres.")]
        private float _handheldMetres = 0.012f;
        [SerializeField, Min(0f)] private float _handheldSpeed = 0.75f;
        [SerializeField, Min(0f), Tooltip("Shake on the close-up, times the normal amount.")]
        private float _closeUpShake = 1.6f;
        [SerializeField, Min(0f)] private float _twoShotShake = 1.3f;
        [SerializeField, Min(0f)] private float _wideShake = 0.6f;

        [Header("Not Kate's")]
        [SerializeField, Tooltip("Bauica's locker: locked while Kate is played.")]
        private StorageDoor _bauicaLocker;

        [Header("Daylight")]
        [SerializeField] private Light _sun;
        [SerializeField] private Light[] _nightOnlyLights = new Light[0];
        [SerializeField] private Color _daySky = new Color(0.62f, 0.75f, 0.88f);
        [SerializeField] private Color _dayAmbient = new Color(0.5f, 0.53f, 0.56f);
        [SerializeField] private Color _sunColor = new Color(1f, 0.96f, 0.88f);
        [SerializeField, Min(0f)] private float _sunIntensity = 1.1f;
        [SerializeField] private Vector3 _sunEuler = new Vector3(55f, 160f, 0f);

        [Header("Pacing")]
        [SerializeField, Min(0f)] private float _pause = 6f;
        [SerializeField, Min(1f), Tooltip("Calm seconds stuck before Kate thinks a hint; it repeats after twice this.")]
        private float _hintSeconds = 20f;

        /// <summary>Suspicion reason: the 5× complaint reached the owner (Day 2).</summary>
        public const string ComplaintReason = "reason.d2_complaint";

        /// <summary>Suspicion reason: Kate found the morphine mismatch and told the owner (Day 2).</summary>
        public const string MismatchReason = "reason.d2_mismatch";

        private enum Shot { Wide, OverKate, OverKateClose, OverCustomer, Two, End }

        /// <summary>The cutscene on Kate's take (B06), beat by beat; a null key is the customer leaving.</summary>
        private static readonly (string speaker, string key, Shot shot)[] TakeBeats =
        {
            (DayCustomer, "line.cut.c1", Shot.OverKate),
            ("speaker.kate", "line.cut.k1", Shot.OverCustomer),
            (DayCustomer, "line.cut.c2", Shot.OverKateClose),
            ("speaker.kate", "line.cut.k2", Shot.OverCustomer),
            (string.Empty, "narration.cut.pause", Shot.Two),
            (DayCustomer, "line.cut.c3", Shot.Two),
            (null, null, Shot.End),
            ("speaker.owner", "line.cut.owner_who", Shot.End),
            ("speaker.kate", "line.cut.k3", Shot.End),
            (string.Empty, "narration.cut.look", Shot.End),
        };

        /// <summary>The cutscene without a take: its lines, read at reading time.</summary>
        private static readonly (string speaker, string key, Shot shot)[] ReadingBeats =
        {
            (DayCustomer, "line.cut.c1", Shot.OverKate),
            ("speaker.kate", "line.cut.k1", Shot.OverCustomer),
            (DayCustomer, "line.cut.c2", Shot.OverKateClose),
            ("speaker.kate", "line.cut.k2", Shot.OverCustomer),
            (string.Empty, "narration.cut.pause", Shot.Two),
            (DayCustomer, "line.cut.c3", Shot.Two),
        };

        private string _beat = "-";
        private bool _skipped;
        private float _skipHeld;
        private bool _wideKnown;
        private Vector3 _widePosition;
        private Quaternion _wideRotation;
        private float _wideFov;
        private Coroutine _push;
        private Coroutine _handheld;
        private Vector3 _shotPosition;
        private Quaternion _shotRotation = Quaternion.identity;
        private Vector3 _pushOffset;
        private float _shake = 1f;

        private bool _cutsceneHomeKnown;
        private Vector3 _cutsceneHome;
        private Quaternion _cutsceneHomeRotation;

        private bool _nightSaved;
        private float _nightSunIntensity;
        private Color _nightSunColor;
        private Quaternion _nightSunRotation;
        private Color _nightAmbient;
        private bool _nightFog;
        private Color _nightSky;
        private CameraClearFlags _nightClear;

        /// <summary>The current beat, for the debug overlay and tests.</summary>
        public string Beat => _beat;

        private void Awake()
        {
            // Kate has no key to the other locker, whenever she is the one played.
            if (_bauicaLocker != null)
            {
                _bauicaLocker.SetLock(() => _ui.ProtagonistSpeaker == "speaker.kate", "prompt.locker.other",
                    () => _ui.Say("speaker.kate_thought", "thought.kate.other_locker", 4f));
            }
        }

        /// <summary>Starts Day 2 (from the end of Night 1, or the F6 shortcut).</summary>
        public void Begin()
        {
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        /// <summary>Hannah's label on Day 2: Kate does not know her name (Khelda, 12 Nov 2026).</summary>
        private const string DayCustomer = "speaker.pickup_customer_d2";

        private IEnumerator Run()
        {
            _beat = "to day";
            yield return _ui.FadeBlackout(1f, 0.8f);
            PrepareDay();
            // Whose day this is, in her own words; then the owner says her name (Khelda, 11 Nov 2026).
            _beat = "kate monologue";
            _ui.SetBlackout(0f);
            yield return _ui.PlayMonologue(new[] { "mono.d2.1", "mono.d2.2" }, PrototypeUI.KateVoice,
                "title.card.day_shift", "title.date.tue", "title.card.kate");

            // 1. Kate's count, at the same desk Bauica used.
            _beat = "kate counts stock";
            _ui.Say("speaker.owner", "line.d2.owner_morning", 5f);
            _ui.SetObjective("obj.day2_stock");
            yield return Nudge(() => _stockComputer.OpeningCheckDone && !_ui.PanelOpen, "thought.kate.stock_where");
            _ui.SetObjective(null);

            if (_ledger.Stock.MismatchOpen)
            {
                // Night 1 left the morphine documents unfaked or wrong: Kate finds it and tells the owner.
                _beat = "kate reports the mismatch";
                yield return _ui.SayLines(new[] { ("speaker.kate_thought", "thought.kate.stock_short") });
                _ui.SetObjective("obj.day2_report");
                bool talked = false;
                Action onTalked = () => talked = true;
                _ownerTalk.Talked += onTalked;
                _ownerTalk.Available = true;
                yield return Nudge(() => talked, "thought.kate.tell_owner");
                _ownerTalk.Talked -= onTalked;
                _ui.SetObjective(null);
                yield return _ui.SayLines(new[]
                {
                    ("speaker.kate", "line.kate.report"),
                    ("speaker.owner", "line.owner.report_q"),
                    ("speaker.kate", "line.kate.report_a"),
                    ("speaker.owner", "line.owner.report_end"),
                });
                _ledger.AddOwnerSuspicion(MismatchReason);
            }
            else
            {
                _ui.Say("speaker.kate_thought", "thought.kate.stock_ok", 4f);
            }

            // 2. The 5× remedy comes back as a complaint, in front of the owner.
            if (_ledger.MarkupCharged && _complaintCustomer != null)
            {
                yield return Calm(_pause);
                _beat = "mother complains";
                bool done = false;
                Action<Customer, Customer.Outcome> onResolved = (c, o) => done = true;
                _complaintCustomer.Resolved += onResolved;
                _complaintCustomer.Arrive();
                yield return new WaitUntil(() => !_complaintCustomer.Arriving);
                yield return Nudge(() => _complaintCustomer.TalkedTo || done, "thought.customer_waiting");
                yield return new WaitUntil(() => done);
                _complaintCustomer.Resolved -= onResolved;
                _ledger.AddOwnerSuspicion(ComplaintReason);
            }

            // 3. She comes without a message, asking for the night shift: the cutscene.
            yield return Calm(_pause);
            _beat = "night-shift girl arrives";
            bool clicked = false;
            Action onClicked = () => clicked = true;
            _cutsceneCustomer.Talked += onClicked;
            Transform visitor = _cutsceneCustomer.transform;
            if (!_cutsceneHomeKnown)
            {
                _cutsceneHome = visitor.position;
                _cutsceneHomeRotation = visitor.rotation;
                _cutsceneHomeKnown = true;
            }

            // She walks up from the street like everyone else; nothing to click until she is there.
            _cutsceneCustomer.Available = false;
            _cutsceneCustomer.gameObject.SetActive(true);
            yield return StreetWalk.WalkIn(visitor, _cutsceneHome, _cutsceneHomeRotation, Vector3.left,
                new Vector3(0f, 0f, -0.3f), StreetWalk.DefaultSpeed, 3.5f, 10f, null);
            _cutsceneCustomer.Available = true;
            if (_bell != null) _bell.Ring();
            _ui.Say(DayCustomer, "line.cut.greet", 4f);
            yield return Nudge(() => clicked, "thought.customer_waiting");
            _cutsceneCustomer.Talked -= onClicked;
            yield return Cutscene();

            _beat = "to night 2";
            if (_night2 != null) _night2.Begin();
        }

        /// <summary>Daylight, Kate at the desk with empty hands, the owner already in.</summary>
        private void PrepareDay()
        {
            foreach (GameObject go in _hideAtDayStart) if (go != null) go.SetActive(false);
            if (_carrier != null) _carrier.ReturnAll();
            _ledger.Stock.Close();   // Kate can read the stock card and sales book, not write them
            _ui.CloseAll();
            _ui.SetObjective(null);
            _ui.SetProtagonist("speaker.kate", "speaker.kate_thought");
            if (_bauicaLocker != null) _bauicaLocker.CloseNow();
            ApplyDaylight();
            _player.ResetScripted();
            if (_spawn != null) _player.PlaceAt(_spawn.position, _spawn.eulerAngles.y);

            _stockComputer.ResetCheck();
            if (_owner != null) _owner.StandAtPost();
            if (_ownerTalk != null) _ownerTalk.Available = false;
            if (_cutsceneCustomer != null) _cutsceneCustomer.gameObject.SetActive(false);
            if (_kateBody != null) _kateBody.gameObject.SetActive(false);
            if (_cutsceneCamera != null) _cutsceneCamera.enabled = false;
        }

        /// <summary>Daylight: the sun up, night-only lights off, a day sky (Day 2 and the morning epilogues).</summary>
        public void ApplyDaylight()
        {
            if (!_nightSaved)
            {
                _nightSaved = true;
                if (_sun != null) { _nightSunIntensity = _sun.intensity; _nightSunColor = _sun.color; _nightSunRotation = _sun.transform.rotation; }
                _nightAmbient = RenderSettings.ambientLight;
                _nightFog = RenderSettings.fog;
                if (Camera.main != null) { _nightSky = Camera.main.backgroundColor; _nightClear = Camera.main.clearFlags; }
            }

            if (_sun != null)
            {
                _sun.intensity = _sunIntensity;
                _sun.color = _sunColor;
                _sun.transform.rotation = Quaternion.Euler(_sunEuler);
            }

            foreach (Light l in _nightOnlyLights) if (l != null) l.enabled = false;
            RenderSettings.ambientLight = _dayAmbient;
            RenderSettings.fog = false;
            if (Camera.main != null) Camera.main.backgroundColor = _daySky;
            WorldGrade.Set(WorldGrade.State.Day); // WorldGrade (polish 26 Nov)
        }

        /// <summary>Puts the night back as it was before <see cref="ApplyDaylight"/> (the last night).</summary>
        public void RestoreNight()
        {
            if (!_nightSaved) return;
            if (_sun != null) { _sun.intensity = _nightSunIntensity; _sun.color = _nightSunColor; _sun.transform.rotation = _nightSunRotation; }
            foreach (Light l in _nightOnlyLights) if (l != null) l.enabled = true;
            RenderSettings.ambientLight = _nightAmbient;
            RenderSettings.fog = _nightFog;
            if (Camera.main != null) { Camera.main.backgroundColor = _nightSky; Camera.main.clearFlags = _nightClear; }
        }

        /// <summary>
        /// The Day 2 cutscene (concept document, "Cutscene"): black bars, skippable by holding the
        /// left mouse button. Nothing in it is a choice, so nothing is played. It is cut like a
        /// conversation (Khelda, 10 Nov 2026): over Kate's shoulder when the customer speaks, over
        /// the customer's when Kate does, closer on "the one from yesterday didn't work", and a
        /// slow two-shot for the silence and her answer. All shots stay on one side of the line
        /// between them, so the two never swap sides on screen.
        /// </summary>
        private IEnumerator Cutscene()
        {
            _beat = "cutscene";
            _skipped = false;
            _skipHeld = 0f;
            _player.BeginScripted();
            // From play into the cutscene through black (Khelda's playtest, 27 Nov 2026): the cut
            // to the cutscene camera and the bodies taking their first poses happen unseen.
            yield return _ui.FadeBlackout(1f, _cutsceneFadeOutSeconds);
            _ui.SetCinematic(true);
            _ui.SetSkipProgress(0f);
            bool takePlays = _kateActor != null && _kateTake.IsSet;
            if (takePlays)
            {
                _kateActor.Play(_kateTake, _kateAnchor);
                // Her B05 runs beside Kate's B06 (the first cut hides the change from her idle).
                if (_customerBody != null && _customerTake.IsSet) _customerBody.Play(_customerTake, _customerAnchor, _customerTakeStart);
                // The owner is in the storeroom: he only comes out to see her go (dialogue/siang-2.md, line.cut.owner_who).
                if (_owner != null && _ownerWitnessSpot != null) _owner.gameObject.SetActive(false);
            }
            else if (_kateBody != null)
            {
                _kateBody.gameObject.SetActive(true);
            }

            if (_cutsceneCamera != null)
            {
                RememberWide();
                // Framed on the first beat's shot while the screen is still black (Khelda's playtest
                // no. 18, 29 Nov 2026): on the first cutscene the camera otherwise turned on at a pose
                // nothing had set (the scene's origin, on the floor) until the first cue cut away.
                Cut(OpeningShot(takePlays));
                _cutsceneCamera.enabled = true;
                if (_handheld != null) StopCoroutine(_handheld);
                _handheld = StartCoroutine(Handheld());
            }

            StartCoroutine(_ui.FadeBlackout(0f, _cutsceneFadeInSeconds));
            if (takePlays) yield return TakeLines();
            else yield return ReadingLines();

            yield return _ui.FadeBlackout(1f, 1f);
            _ui.SetCinematic(false);
            if (_cutsceneCamera != null)
            {
                if (_handheld != null) { StopCoroutine(_handheld); _handheld = null; }
                Cut(Shot.Wide);
                _cutsceneCamera.transform.SetPositionAndRotation(_widePosition, _wideRotation);
                _cutsceneCamera.enabled = false;
            }
            if (_kateActor != null) _kateActor.Stop();
            if (_customerBody != null) _customerBody.Stop();
            if (_ownerBody != null) _ownerBody.Stop();
            if (_kateBody != null) _kateBody.gameObject.SetActive(false);
            _cutsceneCustomer.gameObject.SetActive(false);
            if (_owner != null) _owner.gameObject.SetActive(false);
            _player.EndScripted();
            _ui.SetProtagonist("speaker.bauica", "speaker.bauica_thought");
        }

        /// <summary>
        /// The cutscene on Kate's recorded take (B06): every beat starts at the second Lia performed
        /// it, so the subtitles sit on her body. The customer leaves, the owner comes out and sees
        /// her go, asks "Siapa tadi?", and the take's own turn carries Kate's answer to him. When set,
        /// the customer acts on her take B05 until she turns to go, and the owner on B07 (26 Nov 2026).
        /// </summary>
        private IEnumerator TakeLines()
        {
            var beats = TakeBeats;
            float ownerAsksCue = TakeCue(Array.FindIndex(beats, b => b.key == "line.cut.owner_who"));
            bool ownerTake = false;
            Shot? current = null;
            for (int i = 0; i < beats.Length && !_skipped; i++)
            {
                yield return HoldUntilTake(TakeCue(i));
                if (_skipped) break;
                (string speaker, string key, Shot shot) = beats[i];
                if (shot != current) { Cut(shot); current = shot; }

                if (key == null)
                {
                    // She leaves: off her take on the cut (her stand-in set where her body stood), then
                    // the usual walk off. The owner comes out and watches her go.
                    if (_customerBody != null && _customerTake.IsSet && _customerBody.Current == _customerTake)
                        _customerBody.StopInPlace(_cutsceneCustomer.transform);
                    StartCoroutine(WalkOff(_cutsceneCustomer.transform, Vector3.right, 20f));
                    ShowOwnerWitness();
                    ownerTake = PlayOwnerTake(ownerAsksCue);
                    continue;
                }

                // On his take his head already turns to Kate; only his stand-in is turned by code.
                if (!ownerTake && key == "line.cut.owner_who" && _owner != null && _owner.gameObject.activeInHierarchy && _kateBody != null)
                    StartCoroutine(_owner.TurnToward(_kateBody.position));
                float gap = TakeCue(i + 1) - TakeCue(i);
                _ui.Say(speaker, key, Mathf.Max(gap, _ui.ReadingSeconds(key)) + 0.3f);
            }

            yield return HoldUntilTake(TakeCue(beats.Length));
        }

        /// <summary>Second <paramref name="index"/> of <see cref="_takeCues"/>; past the end, the take's length.</summary>
        private float TakeCue(int index)
        {
            if (_takeCues != null && index < _takeCues.Length) return _takeCues[index];
            return _kateActor != null ? _kateActor.Length : 0f;
        }

        /// <summary>Waits until the take reaches <paramref name="seconds"/> (skippable like any hold).</summary>
        private IEnumerator HoldUntilTake(float seconds)
        {
            float wait = seconds - _kateActor.Seconds;
            if (wait > 0f) yield return Hold(wait);
        }

        /// <summary>
        /// B07 on the owner's body as he comes out, started so that "Who was that?" lands on Kate's
        /// <paramref name="asksCue"/> (he is already out of the storeroom, watching her go). False
        /// without the body, the take or the anchor (his stand-in is then turned by code).
        /// </summary>
        private bool PlayOwnerTake(float asksCue)
        {
            if (_ownerBody == null || !_ownerTake.IsSet || _ownerAnchor == null || _owner == null || !_owner.gameObject.activeInHierarchy)
                return false;
            _ownerBody.Play(_ownerTake, _ownerAnchor, Mathf.Max(0f, _ownerAsksAt - (asksCue - _kateActor.Seconds)));
            _ownerBody.FreezeAt(_ownerHold);
            return true;
        }

        /// <summary>The owner, out of the storeroom, at the spot in Kate's eyeline, watching the customer leave.</summary>
        private void ShowOwnerWitness()
        {
            if (_owner == null || _ownerWitnessSpot == null) return;
            Transform owner = _owner.transform;
            Vector3 spot = _ownerWitnessSpot.position;
            spot.y = owner.position.y;
            Vector3 look = _cutsceneCustomer.transform.position - spot;
            look.y = 0f;
            owner.SetPositionAndRotation(spot, look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : _ownerWitnessSpot.rotation);
            _owner.gameObject.SetActive(true);
        }

        /// <summary>The cutscene without a take: lines follow reading time and Kate turns by code.</summary>
        private IEnumerator ReadingLines()
        {
            Shot? current = null;
            foreach ((string speaker, string key, Shot shot) in ReadingBeats)
            {
                if (_skipped) break;
                if (shot != current) { Cut(shot); current = shot; }
                float seconds = _ui.ReadingSeconds(key);
                _ui.Say(speaker, key, seconds + 1f);
                yield return Hold(seconds);
            }

            if (!_skipped)
            {
                // She leaves; the two who stayed look at each other (the wide shot sees Kate and the owner).
                Cut(Shot.Wide);
                StartCoroutine(WalkOff(_cutsceneCustomer.transform, Vector3.right, 20f));
                yield return Hold(1.2f);
            }

            if (!_skipped)
            {
                _ui.Say(string.Empty, "narration.cut.look", 6f);
                if (_owner != null && _kateBody != null) StartCoroutine(_owner.TurnToward(_kateBody.position));
                yield return Hold(0.8f);
                if (_owner != null && _kateBody != null) yield return TurnBody(_kateBody, _owner.transform.position);
                yield return Hold(2.5f);
            }
        }

        /// <summary>The shot the cutscene opens on: the first beat's, on the take or without it.</summary>
        private static Shot OpeningShot(bool takePlays) =>
            CutsceneOpening.FirstShot(Array.ConvertAll(takePlays ? TakeBeats : ReadingBeats, b => b.shot), Shot.Wide);

        /// <summary>The cutscene camera's own pose in the scene is the wide shot (Kate, the owner, the counter).</summary>
        private void RememberWide()
        {
            if (_wideKnown) return;
            _wideKnown = true;
            _widePosition = _cutsceneCamera.transform.position;
            _wideRotation = _cutsceneCamera.transform.rotation;
            _wideFov = _cutsceneCamera.fieldOfView;
        }

        /// <summary>A hard cut to <paramref name="shot"/>; a missing anchor keeps the wide shot.</summary>
        private void Cut(Shot shot)
        {
            if (_cutsceneCamera == null || !_wideKnown) return;
            if (_push != null) { StopCoroutine(_push); _push = null; }
            _pushOffset = Vector3.zero;

            Transform anchor = shot == Shot.OverKate || shot == Shot.OverKateClose ? _shotOverKate
                : shot == Shot.OverCustomer ? _shotOverCustomer
                : shot == Shot.Two ? _shotTwo
                : shot == Shot.End ? _shotEnd
                : null;
            if (anchor == null)
            {
                _shotPosition = _widePosition;
                _shotRotation = _wideRotation;
                _cutsceneCamera.fieldOfView = _wideFov;
                _shake = _wideShake;
                ApplyShot();
                return;
            }

            _shotPosition = anchor.position;
            _shotRotation = anchor.rotation;
            _cutsceneCamera.fieldOfView = shot == Shot.OverKateClose ? _closeUpFov : shot == Shot.Two ? _twoShotFov
                : shot == Shot.End ? _endFov : _overShoulderFov;
            _shake = shot == Shot.OverKateClose ? _closeUpShake : shot == Shot.Two ? _twoShotShake
                : shot == Shot.End ? _wideShake : 1f;
            if (shot == Shot.Two && _twoShotPush > 0f) _push = StartCoroutine(PushIn(_shotRotation * Vector3.forward * _twoShotPush, _twoShotPushSeconds));
            ApplyShot();
        }

        /// <summary>Creeps the camera forward by <paramref name="offset"/> over <paramref name="seconds"/> (a cut away stops it).</summary>
        private IEnumerator PushIn(Vector3 offset, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _pushOffset = offset * Mathf.SmoothStep(0f, 1f, t / seconds);
                yield return null;
            }

            _pushOffset = offset;
        }

        /// <summary>Keeps the cutscene camera alive: a hand holding it, never a tripod.</summary>
        private IEnumerator Handheld()
        {
            while (true)
            {
                ApplyShot();
                yield return null;
            }
        }

        /// <summary>The current shot, its push-in, and a slow hand-held drift on top (smooth noise, no jitter).</summary>
        private void ApplyShot()
        {
            float t = Time.time * _handheldSpeed;
            float Noise(float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f;
            // Settings (front-end shell, 26 Nov): Camera shake scales the hand-held amplitude only
            // (Off = static horizon); the shot, its push-in and the lens are unchanged.
            float shake = _shake * WashYourHands.Shell.GameSettings.CameraShakeMultiplier;
            Vector3 drift = new Vector3(Noise(3.1f), Noise(17.7f), 0f) * (_handheldMetres * shake);
            Quaternion tilt = Quaternion.Euler(
                Noise(41.3f) * _handheldDegrees * shake,
                Noise(59.9f) * _handheldDegrees * shake,
                Noise(77.2f) * _handheldDegrees * shake * 0.4f);
            _cutsceneCamera.transform.SetPositionAndRotation(_shotPosition + _pushOffset + _shotRotation * drift, _shotRotation * tilt);
        }

        /// <summary>Waits, unless the player holds the left button long enough to skip.</summary>
        private IEnumerator Hold(float seconds)
        {
            for (float t = 0f; t < seconds && !_skipped; t += Time.deltaTime)
            {
                bool held = Mouse.current != null && Mouse.current.leftButton.isPressed;
                _skipHeld = held ? _skipHeld + Time.deltaTime : 0f;
                _ui.SetSkipProgress(_skipHeld / _skipHoldSeconds);
                if (_skipHeld >= _skipHoldSeconds) _skipped = true;
                yield return null;
            }
        }

        /// <summary>
        /// She turns into <paramref name="direction"/> and keeps walking until she is out of every
        /// shot (Khelda's playtest, 27 Nov 2026: she used to stop after a few steps and stand in
        /// frame to the end of the cutscene). The cutscene's end puts her away; the walk stops
        /// on its own after <paramref name="maxSeconds"/>, far down the street. Her WalkCycle steps.
        /// </summary>
        private static IEnumerator WalkOff(Transform who, Vector3 direction, float maxSeconds)
        {
            Quaternion way = Quaternion.LookRotation(direction);
            for (float t = 0f; t < maxSeconds && who.gameObject.activeInHierarchy; t += Time.deltaTime)
            {
                who.rotation = Quaternion.RotateTowards(who.rotation, way, StreetWalk.TurnDegreesPerSecond * Time.deltaTime);
                who.position += direction * (1.2f * Time.deltaTime);
                yield return null;
            }
        }

        private static IEnumerator TurnBody(Transform body, Vector3 point)
        {
            Vector3 dir = point - body.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) yield break;
            Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
            while (Quaternion.Angle(body.rotation, goal) > 0.5f)
            {
                body.rotation = Quaternion.RotateTowards(body.rotation, goal, 180f * Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>Waits for <paramref name="done"/>; after a calm while Kate thinks a hint.</summary>
        private IEnumerator Nudge(Func<bool> done, string thoughtKey)
        {
            float wait = _hintSeconds;
            while (!done())
            {
                float t = 0f;
                while (t < wait && !done())
                {
                    if (!_ui.PanelOpen) t += Time.deltaTime;
                    yield return null;
                }

                if (done()) yield break;
                _ui.Say("speaker.kate_thought", thoughtKey, 5f);
                wait = _hintSeconds * 2f;
            }
        }

        private IEnumerator Calm(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                if (!_ui.PanelOpen) t += Time.deltaTime;
                yield return null;
            }
        }
    }
}
