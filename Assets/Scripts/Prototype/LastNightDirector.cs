using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Items;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The last night and the three endings (concept document, "Alur babak", "Rantai malam
    /// terakhir", "Kecurigaan owner", "Dosa dan penebusan"). The family asks "Ini obat dari sini,
    /// kan?" (QTE), Bauica lowers the shutters halfway, the supplier calls, she closes them and
    /// works the chain in any order: Kate's padlock code from the calendar, her bag into Kate's
    /// locker, the attendance book (step 3, a placeholder proposal), the CCTV footage (ticked and
    /// deleted on the monitor's RECORDINGS tab), then
    /// the handover book. The owner's WhatsApp comes after step 4, 3 or 2 by suspicion level; he
    /// walks in, checks what his level says, asks about the shutters (timed), and leaves or
    /// confronts her. Morning: caught, escaped or confessed. Throwaway sequencing.
    /// The family, the owner and the morning officer act on their recorded takes when set (mocap
    /// B08 to B11c and A13 to A18, 26 Nov 2026): each line starts at the second the actor performed
    /// it, the code walks stay the walks, and every take ends where its body stands or behind a cut.
    /// </summary>
    public sealed partial class LastNightDirector : MonoBehaviour
    {
        private enum Ending { None, Caught, Escaped, Confessed }

        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private FirstPersonController _player;
        [SerializeField] private ItemCarrier _carrier;
        [SerializeField, Tooltip("Day 2 holds the daylight and the night it replaced.")]
        private Day2Director _day2;

        [Header("Places")]
        [SerializeField] private Transform _spawn;
        [SerializeField] private RollingDoor _rollingDoor;
        [SerializeField] private RollingDoorHook _hook;
        [SerializeField] private ReadableNote _ownerNote;

        [SerializeField, Min(0.1f), Tooltip("Seconds Bauica's view takes to turn to the owner's note at 21.00, before its words show.")]
        private float _noteGlanceSeconds = 0.8f;
        [SerializeField, Tooltip("The note's text on the monitor, changed with it.")]
        private LocalizedTextMesh _ownerNoteText;
        [SerializeField, Tooltip("The note's painted print on the wall, changed with it (29 Nov 2026).")]
        private KeyedPrint _ownerNotePrint;
        [SerializeField] private StorageDoor _bauicaLocker;
        [SerializeField, Tooltip("Bauica's bag in her locker: its contents go to Kate's locker (step 2).")]
        private ScriptedTalk _bag;
        [SerializeField] private DrugData _bagItem;
        [SerializeField, Tooltip("Night 1 things in Bauica's locker that are inside her bag tonight.")]
        private GameObject[] _insideBag = new GameObject[0];
        [SerializeField] private ScriptedTalk _kateLocker;
        [SerializeField] private Transform _kateLockerHinge;
        [SerializeField, Tooltip("What Bauica leaves in Kate's locker, shown after step 2.")]
        private GameObject _kateLockerStash;
        [SerializeField, Tooltip("Step 3, a placeholder proposal: the attendance book.")]
        private ScriptedTalk _attendanceBook;
        [SerializeField, Tooltip("The CCTV monitor: its RECORDINGS tab is where step 4 happens.")]
        private CctvMonitor _cctvMonitor;
        [SerializeField] private ScriptedTalk _handoverBook;
        [SerializeField, Tooltip("The empty zip bag the family leaves on the counter.")]
        private ScriptedTalk _pouch;
        [SerializeField, Tooltip("Things from earlier parts that are not around tonight.")]
        private GameObject[] _hideAtNightStart = new GameObject[0];

        [Header("People and the street")]
        [SerializeField] private ScriptedTalk _family;
        [SerializeField] private OwnerNpc _owner;
        [SerializeField] private CounterBell _bell;
        [SerializeField] private GameObject _darkCar;
        [SerializeField] private Transform _figure;
        [SerializeField] private Transform _figureFar;
        [SerializeField, Min(0.1f), Tooltip("Seconds the figure by the car takes to fade in during the supplier call.")]
        private float _figureFadeSeconds = 2.5f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private Renderer[] _figureFadeRenderers;
        private Material[][] _figureFadeOriginals;
        private readonly List<Material> _figureFadeCopies = new List<Material>();
        [SerializeField] private Transform _figureDoor;
        [SerializeField] private GameObject _police;
        [SerializeField, Tooltip("Gerald's phone in his right hand: up from \"I'm calling the police\" (B11c), and while he reads it in the morning (A14/A15). Khelda #15, 27 Nov 2026.")]
        private HandProp _ownerPhone;
        [SerializeField, Min(0f), Tooltip("Seconds after the calls-the-police cue of B11c when the phone is in his hand (his hand comes up from the pocket).")]
        private float _ownerPhoneAfterCue = 3.5f;
        [SerializeField, Tooltip("Bauica sitting in the back-office chair, head down, while Kate reads the book (Mengaku). Khelda #20, 27 Nov 2026.")]
        private GameObject _bauicaSeated;

        [Header("Fingertip (Khelda's playtest #9, 27 Nov 2026)")]
        [SerializeField, Tooltip("Bauica lifts her hand and looks at the stained fingertip while the narration says it. Empty: the line alone.")]
        private FingertipLook _fingertip;

        [Header("Morning")]
        [SerializeField] private Camera _endingCamera;
        [SerializeField] private GameObject _kateBody;
        [SerializeField] private GameObject _bauicaBody;
        [SerializeField, Tooltip("Where Kate stands to read the handover book.")]
        private Transform _morningSpot;

        [Header("Morning take (mocap A16, shots L4/M4, take-log 24 Nov 2026)")]
        [SerializeField, Tooltip("Plays Kate's recorded take on the morning body. Empty: she stands behind the counter.")]
        private MocapActor _kateActor;
        private CarriedBag _kateBag;
        [SerializeField, Tooltip("A16: Kate walks in to the counter and asks \"Ada apa, Pak?\" (Lolos and Mengaku).")]
        private MocapTake _kateArrives = new MocapTake();
        [SerializeField, Tooltip("Where Kate starts on the terrace; its forward is the way she walks in.")]
        private Transform _kateArrivalAnchor;
        [SerializeField, Tooltip("Where the owner waits for her, behind the counter.")]
        private Transform _ownerArrivalSpot;
        [SerializeField, Tooltip("Where the police officer stands while Kate walks in, out of her way.")]
        private Transform _policeArrivalSpot;
        [SerializeField, Tooltip("Camera for her arrival: over the owner's shoulder (shot list L4/M4).")]
        private Transform _arrivalShot;
        [SerializeField, Min(1f), Tooltip("Arrival shot lens in mm on a 36 mm wide gate (35 mm on every shot, Khelda 14 Nov 2026).")]
        private float _arrivalFocalLength = 35f;
        [SerializeField, Tooltip("Seconds into the take for the three lines (the owner calls her, \"Ada apa, Pak?\", the reply), then the take's end. From the A16 recording's audio.")]
        private float[] _arrivalCues = { 6.0f, 9.6f, 11.6f, 15.0f };

        [Header("Caught take (mocap A11, shot T4, take-log 25 Nov 2026)")]
        [SerializeField, Tooltip("Plays Bauica's recorded take behind the counter. Empty: the grey stand-in.")]
        private MocapActor _bauicaActor;
        [SerializeField, Tooltip("A11: she looks straight at the police, breathes out, then her head goes down slowly and stays down.")]
        private MocapTake _bauicaCaught = new MocapTake();
        [SerializeField, Tooltip("Where she stands behind the counter; its forward faces the police.")]
        private Transform _bauicaCaughtAnchor;
        [SerializeField, Tooltip("Second of A11 when her head starts to go down: it lands on the narration \"One by one, it is all read out\".")]
        private float _bauicaHeadDownAt = 12.8f;
        [SerializeField, Tooltip("T4: frontal, level, Bauica medium at the counter; the camera cuts here for the evidence and back to the wide for the police's last line.")]
        private Transform _caughtCloseShot;
        [SerializeField, Min(1f), Tooltip("T4 lens in mm on a 36 mm wide gate (35 mm on every shot, Khelda 14 Nov 2026).")]
        private float _caughtFocalLength = 35f;

        [Header("Led away (mocap A12, shot T9, take-log 25 Nov 2026)")]
        [SerializeField, Tooltip("A12: head down, wrists together in front, she walks off in short, even steps.")]
        private MocapTake _bauicaLedAway = new MocapTake();
        [SerializeField, Tooltip("Where A12 starts on the terrace; its forward is the way she walks.")]
        private Transform _ledAwayAnchor;
        [SerializeField, Tooltip("Second of A12 the shot opens on: she is already walking.")]
        private float _ledAwayFrom = 2.5f;
        [SerializeField, Min(0.5f), Tooltip("T9 lasts this long, then a hard cut to black (shot list: 4 s).")]
        private float _ledAwaySeconds = 4f;
        [SerializeField, Tooltip("T9: static wide from across the road, the morning bookend of intro shot 12.")]
        private Transform _ledAwayShot;
        [SerializeField, Tooltip("The second police officer, shown only in T9 (the first is the morning officer).")]
        private GameObject _policeSecond;
        [SerializeField, Tooltip("The officers walk this far ahead of her (x) and behind her (y), along her way (m).")]
        private Vector2 _escortGap = new Vector2(1.1f, 1.1f);
        [SerializeField, Tooltip("Where Pak Gerald stays, at the shop's opening.")]
        private Transform _ownerLedAwaySpot;
        [SerializeField, Tooltip("The handcuffs (Khelda 24 Nov 2026): one cuff per wrist and the chain between, shown only in T9.")]
        private Transform _cuffLeft;
        [SerializeField] private Transform _cuffRight;
        [SerializeField, Tooltip("A Unity Cylinder (2 units long), stretched between the cuffs.")]
        private Transform _cuffChain;
        [SerializeField, Tooltip("Each cuff sits this far past the wrist joint, toward the hand (m): any nearer and the jacket sleeve hides it.")]
        private float _cuffPastWrist = 0.02f;

        [Header("The family's takes (mocap B08, B09a, B09b, take-log 26 Nov 2026)")]
        [SerializeField, Tooltip("Kakak Mika's body (Model_KakakMika under the family stand-in). Empty: the family talks on her idle loop as before.")]
        private MocapActor _familyBody;
        [SerializeField, Tooltip("Where her takes play, at the counter and facing it. With B08 set her walk in ends on this spot, close enough to set the zip bag on the counter.")]
        private Transform _familyAnchor;
        [SerializeField, Tooltip("B08: she rings the bell, \"Permisi.\", asks for the one on duty, says who died, sets the zip bag down, \"Ini obat dari sini, kan?\". Empty: none of her takes play.")]
        private MocapTake _familyAsks = new MocapTake();
        [SerializeField, Tooltip("Second of B08 the take starts on when she reaches the counter (she stands still).")]
        private float _familyAsksFrom = 3f;
        [SerializeField, Tooltip("Seconds into B08: her hand on the bell, \"Permisi.\", where she holds still until Bauica answers, and where the take picks up then.")]
        private float[] _familyGreetCues = { 4.6f, 8f, 9f, 10.4f };
        [SerializeField, Tooltip("Seconds into B08 for line.ln.family.1, line.ln.bauica.1, line.ln.family.2, narration.ln.pouch_down and line.ln.family.3. From the B08 recording's audio.")]
        private float[] _familyAsksCues = { 11f, 14f, 19f, 27f, 35f };
        [SerializeField, Tooltip("Second of B08 when her hand sets the zip bag on the counter: the bag shows there.")]
        private float _familyPouchAt = 29.6f;
        [SerializeField, Tooltip("Second of B08 where Lia's hold ends: the take keeps this pose through the QTE.")]
        private float _familyAsksHold = 38.8f;
        [SerializeField, Tooltip("Where B09a and B09b play: placed so her hips start where B08's hold left them. Empty: the B08 anchor.")]
        private Transform _familyAnswerAnchor;
        [SerializeField, Tooltip("B09a (QTE passed): she listens, glances at the bag, \"…Kalau begitu, saya cari tahu sendiri.\", hears the condolence, turns and takes two steps away.")]
        private MocapTake _familyCalm = new MocapTake();
        [SerializeField, Tooltip("Second of B09a the take starts on when the QTE is passed.")]
        private float _familyCalmFrom = 7.5f;
        [SerializeField, Tooltip("Seconds into B09a for line.ln.bauica.calm, line.ln.family.calm and line.ln.bauica.condolence, then where she has turned and taken her first step (the code walk off takes over there, before she reaches the second family member).")]
        private float[] _familyCalmCues = { 8f, 17f, 22f, 29f };
        [SerializeField, Tooltip("B09b (QTE failed): \"Muka Mbak nggak bisa bohong…\", \"…Nomornya ada di pintu.\", she ignores \"Kak, tunggu…\", turns and walks away.")]
        private MocapTake _familyThreat = new MocapTake();
        [SerializeField, Tooltip("Second of B09b the take starts on when the QTE is failed.")]
        private float _familyThreatFrom = 6f;
        [SerializeField, Tooltip("Seconds into B09b for line.ln.bauica.shaky, line.ln.family.threat, line.ln.family.fail_owner and line.ln.bauica.wait, then where she has turned and taken her first steps (the code walk off takes over there, before she reaches the second family member).")]
        private float[] _familyThreatCues = { 7f, 11f, 21f, 33f, 38.8f };
        [SerializeField, Tooltip("The second family member's holder (Model_Keluarga, no takes). When she leaves her take he stays where he stands and turns down the terrace, then walks off with her.")]
        private Transform _familyCompanion;

        [Header("The owner's visit (mocap B10, B11a, B11b, B11c, take-log 26 Nov 2026)")]
        [SerializeField, Tooltip("Pak Gerald's body (Model_Gerald under the owner stand-in). Empty: he turns and talks on his idle loop as before.")]
        private MocapActor _ownerBody;
        [SerializeField, Tooltip("Where B10 plays: his hips land on the end of his walk in and he faces Bauica (she is put in front of him).")]
        private Transform _ownerAskAnchor;
        [SerializeField, Tooltip("B10 from after his steps (his walk in stays the code walk): \"Kenapa pintu gulungnya ditutup?…\", the phone held out, then he listens.")]
        private MocapTake _ownerAsks = new MocapTake();
        [SerializeField, Tooltip("Seconds into B10: where the take starts (his steps are over), then where he asks about the shutters.")]
        private float[] _ownerAskCues = { 10f, 11f };
        [SerializeField, Tooltip("Where B11a, B11b and B11c play: the same spot, facing Bauica.")]
        private Transform _ownerLeaveAnchor;
        [SerializeField, Tooltip("B11a (calm answer): \"Hm.\" and a nod, a glance at the shutters, \"…Saya pulang.\", he listens and nods.")]
        private MocapTake _ownerLeavesCalm = new MocapTake();
        [SerializeField, Tooltip("Seconds into B11a: where it starts, line.ln.owner_door_ok, line.ln.owner_leave, line.ln.owner_leave_answer, then where he turns to go (his walk out stays the code walk).")]
        private float[] _ownerCalmCues = { 4f, 5f, 13.5f, 23f, 26.5f };
        [SerializeField, Tooltip("B11b (nervous answer): a cold stare, \"…Begitu.\", his chin to the shutters, \"Besok pagi kita bicara.\", he listens.")]
        private MocapTake _ownerLeavesCold = new MocapTake();
        [SerializeField, Tooltip("Seconds into B11b: where it starts, line.ln.owner_door_cold, line.ln.owner_leave_cold, line.ln.owner_leave_answer, then where he turns to go (his walk out stays the code walk).")]
        private float[] _ownerColdCues = { 4.5f, 7f, 13.5f, 22.5f, 25f };
        [SerializeField, Tooltip("B11c (he catches her): \"Cukup.\", \"Saya sudah nggak percaya sama kamu.\", he listens, \"Duduk.\" with a pointing hand, \"Saya telepon polisi.\" with the phone up.")]
        private MocapTake _ownerCatches = new MocapTake();
        [SerializeField, Tooltip("Seconds into B11c: where it starts, his first line, line.ln.stammer, line.ln.owner_calls_police, then where the night ends (the phone is up). When he found something, his question is asked as before and the take starts at its second part.")]
        private float[] _ownerCatchCues = { 3f, 5f, 15f, 23f, 30f };
        [SerializeField, Tooltip("Second of B11c where its second part starts (the cut point after he listens), just before \"Duduk.\".")]
        private float _ownerCatchPart2 = 21.5f;

        [Header("The morning's other takes (mocap A13, A14, A15, A17, A18, take-log 26 Nov 2026)")]
        [SerializeField, Tooltip("A13 (Terbongkar, T3): he looks from Bauica to the police, \"Ini orangnya, Pak.\". Empty: he stands at his post.")]
        private MocapTake _ownerThisIsHer = new MocapTake();
        [SerializeField, Tooltip("Where A13 plays: behind the counter by the swing door; his head finds the police as he speaks.")]
        private Transform _ownerThisIsHerAnchor;
        [SerializeField, Tooltip("Second of A13 when he says \"Ini orangnya, Pak.\": it lands on line.end.caught.owner1.")]
        private float _ownerThisIsHerAt = 20f;
        [SerializeField, Tooltip("A14, Lolos (L3): he looks up from his phone, \"Kate.\", \"Sini sebentar.\", back to the phone.")]
        private MocapTake _ownerCallsKate = new MocapTake();
        [SerializeField, Tooltip("A14, Mengaku (M3): he looks up from his phone, \"Kate.\", \"Kamu baca ini dulu.\" with a tap on the counter.")]
        private MocapTake _ownerCallsKateBook = new MocapTake();
        [SerializeField, Tooltip("Where A14 and A15 play: behind the counter, facing Kate at the counter; close enough that his tap lands on it.")]
        private Transform _ownerArrivalAnchor;
        [SerializeField, Tooltip("Second of A14 when he says \"Kate.\" (Lolos, Mengaku): it lands on the first arrival cue.")]
        private Vector2 _ownerCallsKateAt = new Vector2(10f, 11f);
        [SerializeField, Tooltip("A15, Mengaku (M5): \"Polisinya sudah di sini.\", a look to the back office, back to Kate.")]
        private MocapTake _ownerPoliceAreHere = new MocapTake();
        [SerializeField, Tooltip("Where A15 plays: placed so his hips start where A14 left them. Empty: the A14 anchor.")]
        private Transform _ownerPoliceAreHereAnchor;
        [SerializeField, Tooltip("Second of A15 when he says the police are here: it lands on the third arrival cue.")]
        private float _ownerPoliceAreHereAt = 7f;
        [SerializeField, Min(0f), Tooltip("A15 takes over from A14 this many seconds before that line (his tap is done).")]
        private float _ownerPoliceAreHereLead = 1.1f;
        [SerializeField, Tooltip("The morning officer's body (Model_Polisi under Pagi_Polisi). Empty: he stands on his idle loop.")]
        private MocapActor _policeBody;
        [SerializeField, Tooltip("A17 (Terbongkar, T8): \"Silakan ikut kami ke kantor.\", then he turns to the terrace, palm out.")]
        private MocapTake _policeComeWithUs = new MocapTake();
        [SerializeField, Tooltip("Where A17 plays: his morning spot on the customer side, facing Bauica.")]
        private Transform _policeComeWithUsAnchor;
        [SerializeField, Tooltip("Seconds into A17: where it starts (on the cut to the wide), his line, then where his palm has been out long enough for T9.")]
        private float[] _policeComeWithUsCues = { 4f, 5f, 9.8f };
        [SerializeField, Tooltip("A18 (Lolos, L5): \"Saudari Kate?\", his palm toward the counter, \"Silakan baca dulu buku serah terima semalam.\".")]
        private MocapTake _policeReads = new MocapTake();
        [SerializeField, Tooltip("Where A18 plays: his arrival spot, facing Kate at the counter.")]
        private Transform _policeReadsAnchor;
        [SerializeField, Tooltip("Seconds into A18: where it starts (he stands still), then \"Saudari Kate?\" (it lands on the third arrival cue). The still part between them is slowed to fill Kate's walk in.")]
        private float[] _policeReadsCues = { 2f, 5f };
        [SerializeField, Min(0f), Tooltip("A18 runs at its recorded speed from this many seconds before his line.")]
        private float _policeReadsLead = 0.5f;
        [SerializeField, Min(0f), Tooltip("Seconds a line cued to an NPC take stays up past the next cue (or its reading time).")]
        private float _takeLineLinger = 0.3f;

        [Header("Tuning")]
        [SerializeField] private string _kateLockerCode = "1403";
        [SerializeField, Min(1)] private int _suspicionLimit = 7;
        [SerializeField, Min(0f)] private float _titleSeconds = 3.5f;
        [SerializeField, Min(0f)] private float _familyDelay = 10f;
        [SerializeField, Min(1f), Tooltip("Seconds from the owner's WhatsApp to him walking in.")]
        private float _ownerTravelSeconds = 40f;
        [SerializeField, Min(30f), Tooltip("If his step never comes, he notices the shut shop after this long anyway.")]
        private float _ownerFallbackSeconds = 420f;
        [SerializeField, Min(0f), Tooltip("QTE lead-in: the first key shows, its timer still full (Khelda, 10 Nov 2026).")]
        private float _qteLeadSeconds = 1f;
        [SerializeField, Min(0.3f)] private float _qteFirstKeySeconds = 2f;
        [SerializeField, Min(0.3f), Tooltip("Seconds for the second key; each later key gets a little less (Khelda's playtest no. 24, 30 Nov 2026: \"makin lama makin cepet\").")]
        private float _qteKeySecondsStart = 1.2f;
        [SerializeField, Min(0.3f), Tooltip("Seconds for the last key, the fastest (\"jangan cepet banget yang bikin player kalah terus\").")]
        private float _qteKeySecondsEnd = 0.8f;
        [SerializeField, Min(1), Tooltip("Keys in the family QTE, drawn at random from Q W E A S D every time (Khelda, 27 Nov 2026: the fixed A D S D was too easy; 30 Nov, playtest no. 24: four more, 10).")]
        private int _familyQteLength = 10;
        [SerializeField, Min(0.5f), Tooltip("Seconds to delete one recording; the four with Bauica take 12 s.")]
        private float _deleteSecondsPerClip = 3f;
        [SerializeField, Range(0f, 1f), Tooltip("Breath below this when the owner walks in = still out of breath.")]
        private float _breathlessBelow = 0.5f;
        [SerializeField, Min(0.8f), Tooltip("How far from the owner Bauica stands when they talk, metres.")]
        private float _meetDistance = 1.4f;
        [SerializeField, Min(1f)] private float _hintSeconds = 25f;
        [SerializeField, Min(0.2f)] private float _skipHoldSeconds = 1f;

        private string _beat = "-";
        private NightLedger.State _start;
        private Ending _ending;
        private readonly List<string> _endReasons = new List<string>();

        private bool _doorClosed, _morning;
        private bool _bagTaken, _carryingBag, _step2, _step3, _step4;
        private bool _kateLockerOpen, _kateLockerLocked = true, _kateCodeKnown, _wrongCodeHinted, _padlockSeen;
        private bool _deleting, _deleteRunning, _figureOnScreen;
        private readonly List<CctvRecordings.Clip> _deleteQueue = new List<CctvRecordings.Clip>();
        private float _deleteProgress;
        private bool _pouchOnCounter, _patientStain, _figureAtDoor;
        private bool _ownerComing, _ownerHere, _ownerGone;
        private float _chainStarted;
        private string _epiloguePage;
        private bool _pageRead;
        private bool _skipped;
        private float _skipHeld;
        private bool _policeHomeKnown, _endingCameraHomeKnown;
        private Vector3 _policeHome, _endingCameraHome;
        private Quaternion _policeHomeRotation, _endingCameraHomeRotation;
        private float _endingCameraHomeFov;
        private bool _hooked;
        private bool _ledAway;
        private bool _familyHomeKnown;
        private Vector3 _familyHome;
        private Quaternion _familyHomeRotation;
        private bool _companionHomeKnown;
        private Vector3 _companionHome;
        private Quaternion _companionHomeRotation;

        /// <summary>The current beat, for tests.</summary>
        public string Beat => _beat;

        /// <summary>Starts the last night from what the earlier parts left (end of Night 2, or F8).</summary>
        public void Begin()
        {
            _start = _ledger.Snapshot();
            Restart();
        }

        /// <summary>Plays the last night again from the same start (the ending's button).</summary>
        public void Replay()
        {
            if (_start != null) _ledger.Restore(_start);
            Restart();
        }

        /// <summary>Stops the last night where it is (test shortcuts), giving earlier parts their things back.</summary>
        public void Stop()
        {
            StopAllCoroutines();
            _beat = "-";
            foreach (GameObject go in _insideBag) if (go != null) go.SetActive(true);
            if (_kateLockerStash != null) _kateLockerStash.SetActive(false);
            if (_cctvMonitor != null) _cctvMonitor.ResetRecordings();
        }

        private void Update()
        {
            // Before the shutters are down the bag answers a click with a thought instead of
            // staying silent, so it never looks like it is not there (Khelda, 10 Nov 2026).
            if (_beat == "-" || _doorClosed || _morning) return;
            _bag.Available = _bauicaLocker.IsOpen && !_bagTaken && !_player.InScriptedView;
        }

        private void Restart()
        {
            StopAllCoroutines();
            Hook();
            StartCoroutine(Run());
        }

        private void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            _bag.Talked += OnBag;
            _kateLocker.Talked += OnKateLocker;
            _attendanceBook.Talked += OnAttendance;
            _handoverBook.Talked += OnHandover;
            _pouch.Talked += OnPouch;
        }

        private string Thought => _ui.ProtagonistThought;

        private string Me => _ui.ProtagonistSpeaker;

        private IEnumerator Run()
        {
            _beat = "to night";
            yield return _ui.FadeBlackout(1f, 0.6f);
            PrepareNight();
            _ui.ShowTitleCard("title.card.final_shift", "title.card.bauica", "title.date.wed", _titleSeconds);
            yield return new WaitForSeconds(0.2f);
            _ui.SetBlackout(0f);
            yield return new WaitForSeconds(_titleSeconds);

            // 21.00: the owner's note, worded by his suspicion. Bauica glances at it and its words show as dialogue,
            // not a paper pop-up (Khelda's playtest no. 17, 29 Nov 2026).
            _beat = "owner's note";
            float read = _ui.ReadingSeconds(_ownerNote.TextKey);
            StartCoroutine(_player.GlanceAt(_ownerNote.transform.position, _noteGlanceSeconds, read));
            yield return new WaitForSeconds(_noteGlanceSeconds);
            _ownerNote.Read();
            yield return new WaitForSeconds(read);
            yield return _ui.SayLines(new[] { (Thought, "thought.ln.start1"), (Thought, "thought.ln.start2") });
            yield return Calm(_familyDelay);

            yield return Evening();
            yield return Chain();
        }

        /// <summary>The family, the shutters half down, the supplier's call, the shutters down.</summary>
        private IEnumerator Evening()
        {
            yield return Family();
            yield return Shutter(RollingDoor.Position.Half, "obj.ln_shutter_half", "thought.ln.shutter_half");
            yield return SupplierCall();
            yield return Shutter(RollingDoor.Position.Closed, "obj.ln_shutter_down", null);
            yield return _ui.SayLines(new[] { (Thought, "thought.ln.closed") });
        }

        /// <summary>The chain, in any order, until morning (or until the owner catches her).</summary>
        private IEnumerator Chain()
        {
            _beat = "chain";
            _doorClosed = true;
            _chainStarted = Time.time;
            while (!_morning)
            {
                RefreshSpots();
                if (!_ownerHere) _ui.SetObjective(NextObjective());
                if (_step2 && !_figureAtDoor) { _figureAtDoor = true; PlaceFigure(_figureDoor); }
                if (!_ownerComing && OwnerTriggered()) StartCoroutine(OwnerVisit());
                yield return null;
            }
        }

        // ---------------------------------------------------------------- setup

        private void PrepareNight()
        {
            ClearEndingStage(); // an ending cut short must not leave its bodies in the next one (playtest no. 21)
            _ui.CloseAll();
            _ui.SetObjective(null);
            _ui.SetCinematic(false);
            _ui.SetSkipProgress(-1f);
            _ui.SetProtagonist("speaker.bauica", "speaker.bauica_thought");
            _player.ResetScripted();
            if (_day2 != null) _day2.RestoreNight();
            WorldGrade.Set(WorldGrade.State.LastNight); // WorldGrade (polish 26 Nov)
            _carrier.ReturnAll();
            _ledger.Stock.Close();
            foreach (GameObject go in _insideBag) if (go != null) go.SetActive(false);
            if (_kateLockerStash != null) _kateLockerStash.SetActive(false);
            FillRecordings();

            foreach (GameObject go in _hideAtNightStart) if (go != null) go.SetActive(false);
            _rollingDoor.Snap(RollingDoor.Position.Open);
            _hook.Usable = false;
            _bauicaLocker.CloseNow();
            _bag.gameObject.SetActive(true);
            if (_kateLockerHinge != null) _kateLockerHinge.localRotation = Quaternion.identity;

            foreach (ScriptedTalk spot in new[] { _bag, _kateLocker, _attendanceBook, _handoverBook, _pouch })
            {
                spot.Available = false;
                spot.StayAvailable = true;
            }

            _family.StayAvailable = false;
            _family.Available = false;
            _family.gameObject.SetActive(false);
            _pouch.gameObject.SetActive(false);
            if (_owner != null) _owner.gameObject.SetActive(false);
            // The dark car is parked across the road from the start of the night, engine running, so
            // the player knows someone is watching before she knows who (Khelda, 27 Nov 2026).
            if (_darkCar != null) _darkCar.SetActive(true);
            RestoreFigureLook();
            if (_ownerPhone != null) _ownerPhone.Show(false);
            if (_bauicaSeated != null) _bauicaSeated.SetActive(false);
            if (_police != null) _police.SetActive(false);
            if (_endingCamera != null) _endingCamera.enabled = false;
            if (_kateBody != null) _kateBody.SetActive(false);
            if (_bauicaBody != null) _bauicaBody.SetActive(false);
            if (_fingertip != null) { _fingertip.Hide(); _fingertip.Heal(); }
            if (_figure != null)
            {
                var stalker = _figure.GetComponent<FigureStalker>();
                if (stalker != null) stalker.enabled = false;
                _figure.gameObject.SetActive(false);
            }

            int s = _ledger.OwnerSuspicion;
            _ownerNote.TextKey = s >= 5 ? "world.sticky.ln_high" : "world.sticky.ln";
            if (_ownerNoteText != null) _ownerNoteText.Key = _ownerNote.TextKey;
            if (_ownerNotePrint != null) _ownerNotePrint.Key = _ownerNote.TextKey;
            _player.PlaceAt(_spawn.position, _spawn.eulerAngles.y);

            _ending = Ending.None;
            _endReasons.Clear();
            _doorClosed = _morning = false;
            _bagTaken = _carryingBag = _step2 = _step3 = _step4 = false;
            _kateLockerOpen = false;
            _kateLockerLocked = true;
            _kateCodeKnown = false;
            _wrongCodeHinted = _padlockSeen = false;
            _deleting = _deleteRunning = _figureOnScreen = false;
            _deleteQueue.Clear();
            _deleteProgress = 0f;
            _pouchOnCounter = _patientStain = _figureAtDoor = false;
            _ownerComing = _ownerHere = _ownerGone = false;
            _epiloguePage = null;
            _pageRead = false;
            UpdateKatePrompt();
        }

        // ---------------------------------------------------------------- the family

        private IEnumerator Family()
        {
            _beat = "family";
            Transform family = _family.transform;
            if (!_familyHomeKnown)
            {
                _familyHome = family.position;
                _familyHomeRotation = family.rotation;
                _familyHomeKnown = true;
            }

            // The second member goes back to his place beside her (her last exit may have moved him).
            if (_familyCompanion != null)
            {
                if (!_companionHomeKnown)
                {
                    _companionHome = _familyCompanion.localPosition;
                    _companionHomeRotation = _familyCompanion.localRotation;
                    _companionHomeKnown = true;
                }

                _familyCompanion.SetLocalPositionAndRotation(_companionHome, _companionHomeRotation);
            }

            // She walks up from the street (Khelda, 10 Nov 2026); the bell rings once she is there.
            // On her take (B08) the walk ends at the counter itself and her hand rings the bell.
            bool onTake = _familyBody != null && _familyAnchor != null && _familyAsks.IsSet;
            Vector3 stop = onTake ? new Vector3(_familyAnchor.position.x, _familyHome.y, _familyAnchor.position.z) : _familyHome;
            Quaternion facing = onTake ? Quaternion.Euler(0f, _familyAnchor.eulerAngles.y, 0f) : _familyHomeRotation;
            _family.Available = false;
            _family.gameObject.SetActive(true);
            yield return StreetWalk.WalkIn(family, stop, facing, Vector3.left,
                new Vector3(0f, 0f, -0.3f), StreetWalk.DefaultSpeed, 3.5f, 10f, null);
            if (onTake)
            {
                _familyBody.Play(_familyAsks, _familyAnchor, _familyAsksFrom);
                yield return UntilTake(_familyBody, _familyAsks, Cue(_familyGreetCues, 0));
                if (_bell != null) _bell.Ring();
                yield return UntilTake(_familyBody, _familyAsks, Cue(_familyGreetCues, 1));
                _ui.Say("speaker.family", "line.ln.family.greet", 4f);
                // She waits, still, for Bauica to come to the counter.
                _familyBody.FreezeAt(Cue(_familyGreetCues, 2));
                _family.Available = true;
            }
            else
            {
                _family.Available = true;
                if (_bell != null) _bell.Ring();
                _ui.Say("speaker.family", "line.ln.family.greet", 4f);
            }

            bool clicked = false;
            Action onClicked = () => clicked = true;
            _family.Talked += onClicked;
            yield return Nudge(() => clicked, "thought.ln.someone_at_counter");
            _family.Talked -= onClicked;

            _player.BeginScripted();
            if (onTake && _familyBody.Current == _familyAsks)
            {
                yield return FamilyAsksOnTake();
            }
            else
            {
                yield return _ui.SayLines(new[]
                {
                    ("speaker.family", "line.ln.family.1"), (Me, "line.ln.bauica.1"),
                    ("speaker.family", "line.ln.family.2"), (string.Empty, "narration.ln.pouch_down"),
                });
                _pouch.gameObject.SetActive(true);
                _pouchOnCounter = true;
                yield return _ui.SayLines(new[] { ("speaker.family", "line.ln.family.3") });
            }

            // She looks down at her own hand while the narration names the stain, then back up to the family.
            if (_fingertip != null) yield return _fingertip.Raise(_player);
            yield return _ui.SayLines(new[] { (string.Empty, "narration.ln.stain") });
            _patientStain = true;
            if (_fingertip != null) yield return _fingertip.Lower(_player);
            yield return _ui.SayLines(new[] { (Me, "line.ln.bauica.lie") });
            _ledger.AddLieStain();
            yield return _ui.SayLines(new[] { ("speaker.family", "line.ln.family.4") });

            bool? ok = null;
            // Ten keys, each a little faster than the one before (playtest no. 24).
            _ui.ShowQte("ui.qte.family", RandomQte(_familyQteLength, new System.Random()), _qteLeadSeconds,
                QteTiming.Run(_familyQteLength, _qteFirstKeySeconds, _qteKeySecondsStart, _qteKeySecondsEnd), r => ok = r);
            yield return new WaitUntil(() => ok.HasValue || !_ui.QteRunning);
            // Her answer plays on B09a or B09b from where B08 left her (both start standing still).
            MocapTake answer = ok == true ? _familyCalm : _familyThreat;
            float[] answerCues = ok == true ? _familyCalmCues : _familyThreatCues;
            bool answerOnTake = onTake && answer.IsSet;
            if (answerOnTake)
            {
                _familyBody.Play(answer, _familyAnswerAnchor != null ? _familyAnswerAnchor : _familyAnchor,
                    ok == true ? _familyCalmFrom : _familyThreatFrom);
            }
            if (ok == true)
            {
                var lines = new[] { (Me, "line.ln.bauica.calm"), ("speaker.family", "line.ln.family.calm"), (Me, "line.ln.bauica.condolence") };
                yield return answerOnTake ? LinesOnTake(_familyBody, answer, lines, answerCues, 0) : _ui.SayLines(lines);
            }
            else
            {
                // Lia also performs line.ln.family.fail_owner (dialogue/malam-terakhir.md): on her take it is said too.
                yield return answerOnTake
                    ? LinesOnTake(_familyBody, answer, new[]
                    {
                        (Me, "line.ln.bauica.shaky"), ("speaker.family", "line.ln.family.threat"),
                        ("speaker.family", "line.ln.family.fail_owner"), (Me, "line.ln.bauica.wait"),
                    }, answerCues, 0)
                    : _ui.SayLines(new[] { (Me, "line.ln.bauica.shaky"), ("speaker.family", "line.ln.family.threat"), (Me, "line.ln.bauica.wait") });
                _ledger.AddOwnerSuspicion("reason.ln_family_qte");
            }

            _player.EndScripted();
            _pouch.Available = true;
            if (answerOnTake) StartCoroutine(FamilyLeavesOnTake(answer, Cue(answerCues, ok == true ? 3 : 4)));
            else StartCoroutine(WalkOff(_family.transform));
            yield return new WaitForSeconds(2.5f);
        }

        /// <summary>
        /// B08 from where she waited: each line starts at the second Lia performed it, and the zip
        /// bag shows on the counter when her hand sets it there. Her hold then lasts through the QTE.
        /// </summary>
        private IEnumerator FamilyAsksOnTake()
        {
            _familyBody.Seek(Cue(_familyGreetCues, 3));
            _familyBody.FreezeAt(_familyAsksHold);
            _familyBody.Freeze(false);
            yield return LinesOnTake(_familyBody, _familyAsks, new[]
            {
                ("speaker.family", "line.ln.family.1"), (Me, "line.ln.bauica.1"),
                ("speaker.family", "line.ln.family.2"), (string.Empty, "narration.ln.pouch_down"),
            }, _familyAsksCues, 0, false);
            yield return UntilTake(_familyBody, _familyAsks, _familyPouchAt);
            _pouch.gameObject.SetActive(true);
            _pouchOnCounter = true;
            yield return LinesOnTake(_familyBody, _familyAsks, new[] { ("speaker.family", "line.ln.family.3") }, _familyAsksCues, 4);
        }

        /// <summary>
        /// She turns and steps away on her take; once she is under way she is off it where she
        /// stands, turns down the terrace and the usual walk off carries her away. The second
        /// family member shares her stand-in: he is kept where he stands while it moves and turns
        /// under her, turns down the terrace on the spot, then walks off with her.
        /// </summary>
        private IEnumerator FamilyLeavesOnTake(MocapTake take, float stepsOverAt)
        {
            yield return UntilTake(_familyBody, take, stepsOverAt);
            Transform family = _family.transform;
            Transform companion = _familyCompanion;
            Vector3 companionAt = companion != null ? companion.position : Vector3.zero;
            Quaternion companionTurn = companion != null ? companion.rotation : Quaternion.identity;
            Vector3 companionBody = Vector3.zero;
            if (companion != null)
            {
                Animator body = companion.GetComponentInChildren<Animator>();
                companionBody = body != null ? companion.InverseTransformPoint(body.transform.position) : Vector3.zero;
            }

            if (_familyBody.Current == take) _familyBody.StopInPlace(family);
            if (companion != null) companion.SetPositionAndRotation(companionAt, companionTurn);

            Quaternion way = Quaternion.LookRotation(Vector3.right);
            Vector3 pivot = companion != null ? companion.TransformPoint(companionBody) : Vector3.zero;
            Quaternion companionFacing = companionTurn;
            while (Quaternion.Angle(family.rotation, way) > 0.5f || (companion != null && Quaternion.Angle(companionFacing, way) > 0.5f))
            {
                float step = StreetWalk.TurnDegreesPerSecond * Time.deltaTime;
                family.rotation = Quaternion.RotateTowards(family.rotation, way, step);
                if (companion != null)
                {
                    companionFacing = Quaternion.RotateTowards(companionFacing, way, step);
                    companion.rotation = companionFacing;
                    companion.position += pivot - companion.TransformPoint(companionBody);
                }

                yield return null;
            }

            family.rotation = way;
            yield return WalkOff(family);
        }

        private IEnumerator Shutter(RollingDoor.Position position, string objectiveKey, string thoughtKey)
        {
            _beat = "shutters " + position;
            if (thoughtKey != null) yield return _ui.SayLines(new[] { (Thought, thoughtKey) });
            _ui.SetObjective(objectiveKey);
            _hook.Usable = true;
            yield return Nudge(() => _rollingDoor.Target == position, "thought.ln.hook_where");
            _hook.Usable = false;
            _ui.SetObjective(null);
            yield return new WaitUntil(() => _rollingDoor.Settled);
        }

        private IEnumerator SupplierCall()
        {
            _beat = "supplier call";
            yield return Calm(3f);
            // The car has been there all night; only the figure by it fades in, past the half-shut shutter.
            StartCoroutine(FadeInFigure(_figureFar, _figureFadeSeconds));
            _ui.Phone("speaker.supplier", "phone.ln.calling", 4f);
            yield return new WaitForSeconds(2.5f);
            yield return _ui.SayLines(new[]
            {
                ("speaker.supplier_call", "line.ln.sup.1"), (Me, "line.ln.sup.b1"),
                ("speaker.supplier_call", "line.ln.sup.2"), (Me, "line.ln.sup.b2"),
                ("speaker.supplier_call", "line.ln.sup.3"), ("speaker.supplier_call", "line.ln.sup.4"),
                (string.Empty, "narration.ln.call_ends"),
                (Thought, "thought.ln.after_call1"), (Thought, "thought.ln.after_call2"),
            });
        }

        // ---------------------------------------------------------------- the chain

        private void RefreshSpots()
        {
            bool free = _doorClosed && !_morning && !_ownerHere;
            _bag.Available = free && _bauicaLocker.IsOpen && !_bagTaken;
            _kateLocker.Available = free;
            _attendanceBook.Available = free;
            _handoverBook.Available = free;
            _pouch.Available = !_morning && !_ownerHere && _pouchOnCounter && !_player.InScriptedView;
        }

        /// <summary>One task at a time, in the chain's order (concept document, onboarding rules).</summary>
        private string NextObjective()
        {
            if (_carryingBag) return "obj.ln_bag";
            if (!_step2) return "obj.ln_get_bag";
            if (_kateLockerOpen) return "obj.ln_lock";
            if (!_step3) return "obj.ln_attendance";
            if (!_step4) return "obj.ln_footage";
            return "obj.ln_handover";
        }

        private void OnBag()
        {
            if (!_bauicaLocker.IsOpen || _bagTaken) return;
            if (!_doorClosed)
            {
                _ui.Say(Thought, "thought.ln.bag_not_yet", 4f);
                return;
            }

            if (!_carrier.TryTake(_bagItem))
            {
                _ui.Say(Thought, "thought.hands_full", 3f);
                return;
            }

            _bagTaken = true;
            _carryingBag = true;
            _bag.gameObject.SetActive(false);
            _ui.Say(Thought, "thought.ln.bag_taken", 4f);
            UpdateKatePrompt();
        }

        private void OnKateLocker()
        {
            if (_kateLockerLocked)
            {
                // Once the code has worked, the padlock opens with one click (Khelda, 10 Nov 2026).
                if (_kateCodeKnown)
                {
                    Unlock();
                    return;
                }

                if (!_padlockSeen) { _padlockSeen = true; _ui.Say(Thought, "thought.ln.padlock", 3f); }
                _ui.ShowPadlock("ui.padlock_title", _kateLockerCode.Length, TryCode);
                return;
            }

            if (_carryingBag)
            {
                _carrier.Remove(_bagItem);
                _carryingBag = false;
                _step2 = true;
                _ledger.AddLieStain();
                if (_kateLockerStash != null) _kateLockerStash.SetActive(true);
                _ui.Say(Thought, "thought.ln.bag_in", 4f);
            }
            else if (!_step2)
            {
                // Open but nothing to put in yet: no closing it by accident (it would lock again).
                _ui.Say(Thought, "thought.ln.kate_need_bag", 4f);
            }
            else
            {
                _kateLockerOpen = false;
                _kateLockerLocked = true;
                StartCoroutine(SwingKateLocker(false));
                _ui.Say(Thought, "thought.ln.locked_again", 3f);
            }

            UpdateKatePrompt();
        }

        private bool TryCode(string code)
        {
            if (code == _kateLockerCode)
            {
                _kateCodeKnown = true;
                Unlock();
                _ui.Say(Thought, "thought.ln.padlock_open", 3f);
                return true;
            }

            if (!_wrongCodeHinted)
            {
                _wrongCodeHinted = true;
                _ui.Say(Thought, "thought.ln.padlock_wrong", 5f);
            }

            return false;
        }

        private void Unlock()
        {
            _kateLockerLocked = false;
            _kateLockerOpen = true;
            StartCoroutine(SwingKateLocker(true));
            UpdateKatePrompt();
        }

        private void UpdateKatePrompt()
        {
            _kateLocker.SetPrompt(_kateLockerLocked ? (_kateCodeKnown ? "prompt.ln.open_kate" : "prompt.ln.padlock")
                : _carryingBag ? "prompt.ln.put_bag"
                : !_step2 ? "prompt.ln.look_kate"
                : "prompt.ln.lock");
        }

        private IEnumerator SwingKateLocker(bool open)
        {
            if (_kateLockerHinge == null) yield break;
            Quaternion from = _kateLockerHinge.localRotation;
            Quaternion to = open ? Quaternion.Euler(0f, -100f, 0f) : Quaternion.identity;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                _kateLockerHinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            _kateLockerHinge.localRotation = to;
        }

        /// <summary>Step 3 (placeholder proposal): Monday night's attendance is rewritten as Kate's.</summary>
        private void OnAttendance()
        {
            var choices = new List<(string, Action)>();
            if (!_step3)
            {
                choices.Add((_localizer.Get("doc.attendance.write"), () =>
                {
                    _step3 = true;
                    _ledger.AddLieStain();
                    _ui.Say(Thought, "thought.ln.attendance_done", 5f);
                }));
            }

            // The printed page (playtest no. 20); the composed text only when no page is set.
            Texture page = AttendancePage(_step3);
            if (page != null) _ui.ShowPaperImage(page, choices);
            else _ui.ShowPaperText(_localizer.Get(_step3 ? "doc.attendance.after" : "doc.attendance.before"), choices);
        }

        /// <summary>
        /// Step 4 happens on the CCTV monitor's RECORDINGS tab (Khelda, 10 Nov 2026): the player
        /// ticks the clips she is in and deletes them; each takes a few seconds while the owner is
        /// on his way. A clip with Bauica left behind is still evidence; deleting one without her
        /// only costs time.
        /// </summary>
        private void FillRecordings()
        {
            if (_cctvMonitor == null) return;
            CctvRecordings rec = _cctvMonitor.Recordings;
            rec.Reset();
            rec.Add("cctv.del.n1_cam01", "cctv.prev.n1_cam01", true);
            rec.Add("cctv.del.n1_cam02", "cctv.prev.n1_cam02", true);
            rec.Add("cctv.del.d2_cam01", "cctv.prev.d2_cam01", false);
            rec.Add("cctv.del.ln_cam01", "cctv.prev.ln_cam01", true);
            rec.Add("cctv.del.ln_cam02", "cctv.prev.ln_cam02", true);
            rec.OnDelete = OnDeleteClips;
        }

        private void OnDeleteClips(List<CctvRecordings.Clip> clips)
        {
            if (_morning || _ownerHere || _deleting) return;
            _deleteQueue.Clear();
            foreach (CctvRecordings.Clip clip in clips) if (!clip.Deleted) _deleteQueue.Add(clip);
            if (_deleteQueue.Count == 0) return;
            _deleting = true;
            _deleteProgress = 0f;
            CctvRecordings rec = _cctvMonitor.Recordings;
            rec.Progress = 0f;
            rec.StatusKey = "cctv.del.running";
            if (!_deleteRunning) StartCoroutine(Delete());
        }

        /// <summary>Runs only while the CCTV screen is open; leaving pauses it, and the screen stays on the deletion (the owner can see it).</summary>
        private IEnumerator Delete()
        {
            _deleteRunning = true;
            CctvRecordings rec = _cctvMonitor.Recordings;
            float total = _deleteQueue.Count * _deleteSecondsPerClip;
            while (_deleting)
            {
                if (!_ui.CctvOpen || _ownerHere) { yield return null; continue; }

                _deleteProgress += Time.deltaTime / total;
                rec.Progress = Mathf.Clamp01(_deleteProgress);
                int done = Mathf.Min(_deleteQueue.Count, Mathf.FloorToInt(_deleteProgress * _deleteQueue.Count + 0.0001f));
                for (int i = 0; i < done; i++) { _deleteQueue[i].Deleted = true; _deleteQueue[i].Ticked = false; }

                if (!_figureOnScreen && _deleteProgress >= 0.5f)
                {
                    // Horror moment 2: on the live CAM 02 corner, someone stands still in front of the shutters.
                    _figureOnScreen = true;
                    PlaceFigure(_figureDoor);
                    _figureAtDoor = true;
                    rec.StatusKey = "cctv.del.figure";
                    _ui.Say(string.Empty, "narration.ln.figure_screen", 4f);
                }

                if (_deleteProgress >= 1f)
                {
                    _deleting = false;
                    rec.Progress = -1f;
                    _deleteQueue.Clear();
                    _step4 = !rec.Clips.Exists(c => c.ShowsBauica && !c.Deleted);
                    rec.StatusKey = _step4 ? "cctv.del.done" : "cctv.del.partial";
                    _ui.Say(Thought, _step4 ? "thought.ln.footage_gone" : "thought.ln.footage_left", 4f);
                    break;
                }

                yield return null;
            }

            _deleteRunning = false;
        }

        private void OnPouch()
        {
            _pouchOnCounter = false;
            _pouch.gameObject.SetActive(false);
            _ui.Say(Thought, "thought.ln.pouch", 4f);
        }

        private void OnHandover()
        {
            if (_epiloguePage != null)
            {
                // Morning, as Kate: she reads what Bauica wrote.
                _ui.ShowPaper(_epiloguePage, () => _pageRead = true);
                return;
            }

            if (_morning || _ownerHere) return;
            if (!_ownerGone)
            {
                _ui.Say(Thought, "thought.ln.handover_early", 5f);
                if (!_ownerComing) StartCoroutine(OwnerVisit());
                return;
            }

            List<string> evidence = Evidence();
            if (evidence.Count > 0)
            {
                // The book is the point of no return: Bauica names what is still undone.
                _ui.Say(Thought, WhisperFor(evidence[0]), 5f);
                _ui.ShowPaperText(_localizer.Get("doc.handover.blank"), new List<(string, Action)>
                {
                    (_localizer.Get("doc.handover.wait_morning"), () => StartCoroutine(Caught(Evidence()))),
                });
                return;
            }

            _ui.ShowPaperText(_localizer.Get("doc.handover.blank"), new List<(string, Action)>
            {
                (_localizer.Get("doc.handover.blame"), () => StartCoroutine(Escaped())),
                (_localizer.Get("doc.handover.confess"), () => StartCoroutine(Confessed())),
            });
        }

        /// <summary>What would point at Bauica if morning came now (concept document, "Dosa dan penebusan").</summary>
        private List<string> Evidence()
        {
            var list = new List<string>();
            if (!_step4) list.Add("evidence.ln.footage");
            if (_carryingBag) list.Add("evidence.ln.bag_carried");
            else if (!_step2) list.Add("evidence.ln.bag");
            if (_kateLockerOpen) list.Add("evidence.ln.kate_locker");
            if (!_step3) list.Add("evidence.ln.attendance");
            if (_pouchOnCounter) list.Add("evidence.ln.pouch");
            if (_ledger.OwnerSuspicion >= _suspicionLimit) list.Add("evidence.ln.suspicion");
            return list;
        }

        private static string WhisperFor(string evidenceKey) => evidenceKey.Replace("evidence.ln.", "whisper.ln.");

        /// <summary>
        /// A run of <paramref name="length"/> keys from <see cref="PrototypeUI.QteKeys"/> (Q W E A S D),
        /// never the same key twice in a row, so each press needs a fresh look.
        /// </summary>
        internal static Key[] RandomQte(int length, System.Random random)
        {
            Key[] pool = PrototypeUI.QteKeys;
            var keys = new Key[Mathf.Max(0, length)];
            for (int i = 0; i < keys.Length; i++)
            {
                Key key;
                do key = pool[random.Next(pool.Length)];
                while (i > 0 && key == keys[i - 1]);
                keys[i] = key;
            }

            return keys;
        }

        private void PlaceFigure(Transform spot)
        {
            if (_figure == null || spot == null) return;
            _figure.gameObject.SetActive(true);
            _figure.SetPositionAndRotation(spot.position, spot.rotation);
        }

        /// <summary>
        /// Places the figure at <paramref name="spot"/> and fades it in over <paramref name="seconds"/>
        /// (Khelda, 27 Nov 2026: it appears, it does not pop in). Its materials are swapped for
        /// see-through copies while it fades, then given back.
        /// </summary>
        private IEnumerator FadeInFigure(Transform spot, float seconds)
        {
            PlaceFigure(spot);
            if (_figure == null || spot == null) yield break;
            RestoreFigureLook();
            _figureFadeRenderers = _figure.GetComponentsInChildren<Renderer>();
            _figureFadeOriginals = new Material[_figureFadeRenderers.Length][];
            for (int i = 0; i < _figureFadeRenderers.Length; i++)
            {
                Renderer r = _figureFadeRenderers[i];
                _figureFadeOriginals[i] = r.sharedMaterials;
                var copies = new Material[r.sharedMaterials.Length];
                for (int m = 0; m < copies.Length; m++)
                {
                    if (r.sharedMaterials[m] == null) continue;
                    copies[m] = SeeThrough(new Material(r.sharedMaterials[m]));
                    _figureFadeCopies.Add(copies[m]);
                }

                r.sharedMaterials = copies;
            }

            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetFigureAlpha(Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }

            RestoreFigureLook();
        }

        private void SetFigureAlpha(float alpha)
        {
            foreach (Material m in _figureFadeCopies)
            {
                if (m == null || !m.HasProperty(BaseColorId)) continue;
                Color c = m.GetColor(BaseColorId);
                c.a = alpha;
                m.SetColor(BaseColorId, c);
            }
        }

        /// <summary>Gives the figure its own materials back after (or in the middle of) a fade.</summary>
        private void RestoreFigureLook()
        {
            if (_figureFadeRenderers != null && _figureFadeOriginals != null)
            {
                for (int i = 0; i < _figureFadeRenderers.Length; i++)
                {
                    if (_figureFadeRenderers[i] != null) _figureFadeRenderers[i].sharedMaterials = _figureFadeOriginals[i];
                }
            }

            foreach (Material m in _figureFadeCopies) if (m != null) Destroy(m);
            _figureFadeCopies.Clear();
            _figureFadeRenderers = null;
            _figureFadeOriginals = null;
        }

        /// <summary>Turns a URP Lit material copy into an alpha-blended one.</summary>
        private static Material SeeThrough(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return m;
        }

        // ---------------------------------------------------------------- the owner

        private int Level()
        {
            int s = _ledger.OwnerSuspicion;
            return s >= _suspicionLimit ? 3 : s >= 5 ? 2 : s >= 3 ? 1 : 0;
        }

        /// <summary>His WhatsApp comes after step 4, 3 or 2 by level (concept document, "Kecurigaan owner").</summary>
        private bool OwnerTriggered()
        {
            if (Time.time - _chainStarted > _ownerFallbackSeconds) return true;
            switch (Level())
            {
                case 3: return true;
                case 2: return _step2;
                case 1: return _step3;
                default: return _step4;
            }
        }

        private void WhisperUnfinished(bool first)
        {
            string key = _carryingBag ? "whisper.ln.bag_carried"
                : _pouchOnCounter ? "whisper.ln.pouch"
                : _kateLockerOpen ? "whisper.ln.kate_locker"
                : _bauicaLocker.IsOpen ? "whisper.ln.my_locker"
                : _deleting ? "whisper.ln.cctv"
                : first ? "whisper.ln.calm" : null;
            if (key != null) _ui.Say(Thought, key, 4f);
        }

        private IEnumerator OwnerVisit()
        {
            _ownerComing = true;
            _beat = "owner on his way";
            _ui.Phone("speaker.owner", "chat.ln.owner_coming", 7f);
            yield return new WaitForSeconds(1.5f);
            WhisperUnfinished(true);
            bool second = false;
            for (float t = 0f; t < _ownerTravelSeconds; t += Time.deltaTime)
            {
                if (!second && t >= _ownerTravelSeconds * 0.6f) { second = true; WhisperUnfinished(false); }
                yield return null;
            }

            // He lets himself in through the back door.
            _beat = "owner here";
            _ownerHere = true;
            _ui.CloseAll();
            _ui.SetObjective(null);
            bool breathless = _player.Breath != null && (_player.Breath.IsBreathless || _player.Breath.Amount < _breathlessBelow);
            _player.BeginScripted();
            _ui.Say(string.Empty, "narration.ln.backdoor", 3f);
            yield return _owner.WalkIn();

            // Bauica goes to meet him: a short cut to face to face, wherever she was.
            yield return _ui.FadeBlackout(1f, 0.3f);
            Vector3 o = _owner.transform.position;
            _player.PlaceAt(new Vector3(o.x - _meetDistance, _player.transform.position.y, o.z), 90f);
            yield return _owner.TurnToward(_player.transform.position);
            yield return _ui.FadeBlackout(0f, 0.3f);

            // His eyes sweep the room: what he checks depends on his level.
            string found = null;
            foreach ((Transform spot, Func<string> check) in ChecksFor(Level()))
            {
                if (spot != null) yield return _owner.TurnToward(spot.position);
                yield return new WaitForSeconds(0.7f);
                found = check();
                if (found != null) break;
            }

            if (found != null) { yield return Confront(found, found.Replace("line.ln.owner_finds_", "evidence.ln.seen_")); yield break; }
            yield return _owner.TurnToward(_player.transform.position);
            if (Level() == 3) { yield return Confront("line.ln.owner_believes_nothing", "evidence.ln.suspicion"); yield break; }

            if (breathless)
            {
                yield return _ui.SayLines(new[] { ("speaker.owner", "line.ln.owner_breath"), (Me, "line.ln.breath_answer") });
                _ledger.AddOwnerSuspicion("reason.ln_breathless");
            }

            // Why is a 24-hour pharmacy shut? A timed answer, face to face (trigger 6). On his take
            // (B10) he asks it where Gerald does; his walk in stayed the code walk.
            if (PlayOn(_ownerBody, _ownerAsks, _ownerAskAnchor, Cue(_ownerAskCues, 0)))
                yield return UntilTake(_ownerBody, _ownerAsks, Cue(_ownerAskCues, 1));
            _ui.Say("speaker.owner", "line.ln.owner_door", 14f);
            var options = new[] { ("line.ln.door.a", true), ("line.ln.door.b", false), ("line.ln.door.c", false) };
            int chosen = -2;
            var choices = new List<(string, Action)>();
            var keys = new List<string>();
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                choices.Add((options[i].Item1, () => chosen = index));
                keys.Add(options[i].Item1);
            }

            // His question stays up in the bar as the ring's title (no "Answer Gerald" caption over the ring: playtest no. 11).
            _ui.ShowTimedChoices("line.ln.owner_door", choices, _ui.TimedRingSeconds("line.ln.owner_door", keys), () => chosen = -1, "speaker.owner");
            yield return new WaitUntil(() => chosen != -2);
            bool nervous = chosen == -1 || !options[chosen].Item2;
            yield return _ui.SayLines(new[] { (Me, chosen == -1 ? "line.ln.stammer" : options[chosen].Item1) });
            if (nervous) _ledger.AddOwnerSuspicion("reason.ln_door_nervous");

            // His reply and goodbye on B11a (calm) or B11b (cold), from the same spot.
            MocapTake leave = nervous ? _ownerLeavesCold : _ownerLeavesCalm;
            float[] leaveCues = nervous ? _ownerColdCues : _ownerCalmCues;
            bool onLeave = PlayOn(_ownerBody, leave, _ownerLeaveAnchor, Cue(leaveCues, 0));
            var reply = new[] { ("speaker.owner", nervous ? "line.ln.owner_door_cold" : "line.ln.owner_door_ok") };
            yield return onLeave ? LinesOnTake(_ownerBody, leave, reply, leaveCues, 1) : _ui.SayLines(reply);

            if (_ledger.OwnerSuspicion >= _suspicionLimit) { yield return Confront("line.ln.owner_believes_nothing", "evidence.ln.suspicion"); yield break; }

            var goodbye = new[] { ("speaker.owner", nervous ? "line.ln.owner_leave_cold" : "line.ln.owner_leave"), (Me, "line.ln.owner_leave_answer") };
            if (onLeave && _ownerBody.Current == leave)
            {
                yield return LinesOnTake(_ownerBody, leave, goodbye, leaveCues, 2);
                // He turns to go on the take after this; his walk out stays the code walk.
                yield return UntilTake(_ownerBody, leave, Cue(leaveCues, 4));
            }
            else
            {
                yield return _ui.SayLines(goodbye);
            }

            // Off his take where he stands, facing where he faces, so the walk out starts without a jump.
            if (_ownerBody != null && _ownerBody.IsPlaying) _ownerBody.StopInPlace(_owner.transform);
            _player.EndScripted();
            _ownerHere = false;
            yield return _owner.WalkOut();
            _ownerGone = true;
            _beat = "chain (owner gone)";
            _ui.Say(Thought, "thought.ln.owner_gone", 4f);
        }

        /// <summary>Counter always; lockers from "medium"; the CCTV desk from "high" (concept document table).</summary>
        private IEnumerable<(Transform, Func<string>)> ChecksFor(int level)
        {
            yield return (_handoverBook.transform, () =>
                _carryingBag ? "line.ln.owner_finds_bag" : _pouchOnCounter ? "line.ln.owner_finds_pouch" : null);
            if (level >= 1)
            {
                yield return (_kateLocker.transform, () =>
                    _kateLockerOpen ? "line.ln.owner_finds_kate_locker" : _bauicaLocker.IsOpen ? "line.ln.owner_finds_locker" : null);
            }

            if (level >= 2)
            {
                yield return (_cctvMonitor.transform, () => _deleting ? "line.ln.owner_finds_cctv" : null);
            }
        }

        private IEnumerator Confront(string ownerLineKey, string reasonKey)
        {
            _beat = "confrontation";
            _morning = true;
            var lines = new[] { ("speaker.owner", ownerLineKey), (Me, "line.ln.stammer"), ("speaker.owner", "line.ln.owner_calls_police") };
            if (_ownerBody != null && _ownerCatches.IsSet && _ownerLeaveAnchor != null)
            {
                // B11c: "Cukup. Saya sudah nggak percaya sama kamu." is its first part. When he found
                // something he asks about it as before, turns to her, and only the second part plays.
                bool fromStart = ownerLineKey == "line.ln.owner_believes_nothing";
                if (!fromStart)
                {
                    if (_ownerBody.IsPlaying) _ownerBody.StopInPlace(_owner.transform);
                    yield return _ui.SayLines(new[] { lines[0], lines[1] });
                    yield return _owner.TurnToward(_player.transform.position);
                }

                _ownerBody.Play(_ownerCatches, _ownerLeaveAnchor, fromStart ? Cue(_ownerCatchCues, 0) : _ownerCatchPart2);
                StartCoroutine(OwnerPhoneUpAt(Cue(_ownerCatchCues, 3) + _ownerPhoneAfterCue));
                if (fromStart) yield return LinesOnTake(_ownerBody, _ownerCatches, lines, _ownerCatchCues, 1);
                else yield return LinesOnTake(_ownerBody, _ownerCatches, new[] { lines[2] }, _ownerCatchCues, 3);
                yield return UntilTake(_ownerBody, _ownerCatches, Cue(_ownerCatchCues, 4));
            }
            else
            {
                yield return _ui.SayLines(lines);
                if (_ownerPhone != null) _ownerPhone.Show(true);
            }

            // What he saw comes first; the same thing is not listed twice.
            var reasons = new List<string> { reasonKey };
            string sameThing = reasonKey == "evidence.ln.seen_pouch" ? "evidence.ln.pouch"
                : reasonKey == "evidence.ln.seen_kate_locker" ? "evidence.ln.kate_locker"
                : reasonKey == "evidence.ln.seen_bag" ? "evidence.ln.bag_carried" : null;
            foreach (string e in Evidence()) if (!reasons.Contains(e) && e != sameThing) reasons.Add(e);
            yield return Caught(reasons, true);
        }

        /// <summary>Puts the phone in Gerald's hand once B11c reaches <paramref name="seconds"/> (or at once when it stops).</summary>
        private IEnumerator OwnerPhoneUpAt(float seconds)
        {
            yield return UntilTake(_ownerBody, _ownerCatches, seconds);
            if (_ownerPhone != null && _ending == Ending.None) _ownerPhone.Show(true);
        }

        // ---------------------------------------------------------------- endings

        private IEnumerator Caught(List<string> reasons, bool atNight = false)
        {
            _morning = true;
            _beat = "ending: caught";
            _ending = Ending.Caught;
            _endReasons.Clear();
            _endReasons.AddRange(reasons);
            yield return ToMorning(atNight ? "narration.end.caught.night" : "narration.end.caught.dawn", null, kateMorning: false);

            MorningScene(bauicaAtCounter: true);
            var opening = new[] { ("speaker.police", "line.end.caught.police1"), ("speaker.owner", "line.end.caught.owner1") };
            PlayCaughtTake(opening);
            PlayOwnerThisIsHer(opening);
            yield return CutsceneLines(opening);
            // T4: her head goes down while everything is read out (shot list, ending A). Each line cuts to
            // the thing it names and back to her face (playtest no. 20, LastNightDirector.Inserts.cs).
            ShootFrom(_caughtCloseShot, _caughtFocalLength);
            yield return CutsceneLines(new[] { (string.Empty, "narration.end.caught.evidence") });
            foreach (string r in _endReasons)
            {
                if (_skipped) break;
                yield return ReadEvidence(r);
            }

            _ui.HideInsert();
            ShootWide();
            yield return PoliceComeWithUs();
            yield return LedAway();
            yield return EndCutscene(true);

            yield return _ui.SayLines(new[] { ("speaker.bauica_thought", "thought.end.caught.hands"), (string.Empty, "narration.end.caught.supplier") });
            _ui.Phone("speaker.supplier", "chat.end.caught.supplier", 6f);
            yield return new WaitForSeconds(5f);
            ShowEnding();
        }

        private IEnumerator Escaped()
        {
            _morning = true;
            _beat = "ending: escaped";
            _ending = Ending.Escaped;
            _ledger.AddLieStain();
            yield return ToMorning("narration.end.escaped.write", "thought.end.escaped.hands", kateMorning: true);

            MorningScene(bauicaAtCounter: false);
            PlayArrivalTakes(_ownerCallsKate, _ownerCallsKateAt.x, policeReads: true);
            yield return ArrivalLines(new[]
            {
                ("speaker.owner", "line.end.escaped.owner1"), ("speaker.kate", "line.end.escaped.kate1"), ("speaker.police", "line.end.escaped.police1"),
            });
            yield return EndCutscene(false);
            yield return KateReads("page.escaped");
            yield return _ui.SayLines(new[] { (Thought, "thought.end.escaped.kate1"), (Thought, "thought.end.escaped.kate2") });

            _player.BeginScripted();
            yield return _ui.FadeBlackout(1f, 1.2f);
            yield return _ui.SayLines(new[]
            {
                ("speaker.police", "line.end.escaped.arrest1"), ("speaker.police", "line.end.escaped.arrest2"),
                (string.Empty, "narration.end.escaped.hands"),
            });
            ShowEnding();
        }

        private IEnumerator Confessed()
        {
            _morning = true;
            _beat = "ending: confessed";
            _ending = Ending.Confessed;
            yield return ToMorning("narration.end.confessed.write", "narration.end.confessed.hands", kateMorning: true);

            MorningScene(bauicaAtCounter: false);
            if (PlayArrivalTakes(_ownerCallsKateBook, _ownerCallsKateAt.y, policeReads: false)) StartCoroutine(OwnerPoliceAreHere());
            yield return ArrivalLines(new[]
            {
                ("speaker.owner", "line.end.confessed.owner1"), ("speaker.kate", "line.end.escaped.kate1"), ("speaker.owner", "line.end.confessed.owner2"),
            });
            yield return EndCutscene(false);
            yield return KateReads("page.confessed");
            yield return _ui.SayLines(new[] { (Thought, "thought.end.confessed.kate1"), (Thought, "thought.end.confessed.kate2") });

            _player.BeginScripted();
            yield return _ui.FadeBlackout(1f, 1.2f);
            _ui.SetProtagonist("speaker.bauica", "speaker.bauica_thought");
            yield return _ui.SayLines(new[]
            {
                ("speaker.bauica_thought", "thought.end.confessed.b1"), ("speaker.bauica_thought", "thought.end.confessed.b2"),
                ("speaker.bauica_thought", "thought.end.confessed.b3"),
            });
            _ui.ShowTitle("title.months_later", _titleSeconds, display: true);
            yield return new WaitForSeconds(_titleSeconds);
            _ui.SetPhoneClock("02:14"); // months later, a message from an unknown number in the small hours
            _ui.ShowPhone("speaker.unknown_number", null);
            _ui.SetPhoneTyping(true);
            yield return new WaitForSeconds(1.8f);
            _ui.SetPhoneTyping(false);
            _ui.AddPhoneLine(new ChatLine { DayKey = "chat.day.today", FromBauica = false, TextKey = "chat.end.confessed.supplier" });
            yield return new WaitForSeconds(4.5f);
            _ui.CloseAll();
            ShowEnding();
        }

        /// <summary>
        /// Black, a line over the black, then the morning shift card: "PAGI · Kate" when the epilogue
        /// is played as Kate, the date alone in the failure ending (Khelda, 12 Nov 2026).
        /// </summary>
        private IEnumerator ToMorning(string narrationKey, string secondKey, bool kateMorning)
        {
            _ui.CloseAll();
            _ui.SetObjective(null);
            _player.ResetScripted();
            _player.BeginScripted();
            foreach (ScriptedTalk spot in new[] { _bag, _kateLocker, _attendanceBook, _handoverBook, _pouch }) spot.Available = false;
            yield return _ui.FadeBlackout(1f, 1.2f);
            var lines = new List<(string, string)> { (string.Empty, narrationKey) };
            if (secondKey != null) lines.Add((secondKey.StartsWith("thought") ? "speaker.bauica_thought" : string.Empty, secondKey));
            yield return _ui.SayLines(lines);
            _ui.ShowTitleCard("title.card.morning", kateMorning ? "title.card.kate" : null, "title.date.thu", _titleSeconds);
            yield return new WaitForSeconds(_titleSeconds);
        }

        /// <summary>Daylight, shutters up, the owner and a police officer at the counter.</summary>
        private void MorningScene(bool bauicaAtCounter)
        {
            // Behind black: whatever take the night left playing ends, so each body is back under its stand-in.
            StopNpcTakes();
            if (_day2 != null) _day2.ApplyDaylight();
            WorldGrade.Set(_ending == Ending.Caught ? WorldGrade.State.EndGagal : _ending == Ending.Escaped ? WorldGrade.State.EndLolos : WorldGrade.State.EndMengaku); // WorldGrade (polish 26 Nov)
            _rollingDoor.Snap(RollingDoor.Position.Open);
            if (_darkCar != null) _darkCar.SetActive(false);
            if (_figure != null) _figure.gameObject.SetActive(false);
            _family.gameObject.SetActive(false);
            if (_ownerPhone != null) _ownerPhone.Show(false);
            if (_bauicaSeated != null) _bauicaSeated.SetActive(_ending == Ending.Confessed);
            if (_owner != null) _owner.StandAtPost();
            if (_police != null)
            {
                if (!_policeHomeKnown)
                {
                    _policeHome = _police.transform.position;
                    _policeHomeRotation = _police.transform.rotation;
                    _policeHomeKnown = true;
                }
                _police.transform.SetPositionAndRotation(_policeHome, _policeHomeRotation);
                _police.SetActive(true);
            }
            if (_endingCamera != null && !_endingCameraHomeKnown)
            {
                _endingCameraHome = _endingCamera.transform.position;
                _endingCameraHomeRotation = _endingCamera.transform.rotation;
                _endingCameraHomeFov = _endingCamera.fieldOfView;
                _endingCameraHomeKnown = true;
            }

            bool kateWalksIn = !bauicaAtCounter && _kateActor != null && _kateArrives.IsSet;
            if (kateWalksIn)
            {
                // Kate comes in for her shift (A16); the owner waits for her and the officer stands aside.
                _kateActor.Play(_kateArrives, _kateArrivalAnchor);
                ShowKateBag(true);
                if (_owner != null) StandOn(_owner.transform, _ownerArrivalSpot);
                if (_police != null) StandOn(_police.transform, _policeArrivalSpot);
                if (_endingCamera != null && _arrivalShot != null)
                {
                    _endingCamera.transform.SetPositionAndRotation(_arrivalShot.position, _arrivalShot.rotation);
                    float halfWide = Mathf.Atan(18f / _arrivalFocalLength);
                    _endingCamera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(halfWide) / _endingCamera.aspect) * Mathf.Rad2Deg;
                }
            }
            else if (_kateBody != null)
            {
                _kateBody.SetActive(!bauicaAtCounter);
            }

            if (_bauicaBody != null) _bauicaBody.SetActive(bauicaAtCounter);
            if (_endingCamera != null) _endingCamera.enabled = true;
            _skipped = false;
            _skipHeld = 0f;
            _ui.SetCinematic(true);
            _ui.SetSkipProgress(0f);
            _ui.SetBlackout(0f);
        }

        private IEnumerator CutsceneLines(IList<(string speaker, string key)> lines)
        {
            foreach ((string speaker, string key) in lines)
            {
                if (_skipped) yield break;
                float seconds = _ui.ReadingSeconds(key);
                _ui.Say(speaker, key, seconds + 1f);
                yield return Hold(seconds);
            }
        }

        /// <summary>
        /// Kate's arrival lines on her recorded take (A16): each line starts at its second in
        /// <see cref="_arrivalCues"/>, so "Ada apa, Pak?" lands when she asks it at the counter.
        /// Without a take the lines follow reading time.
        /// </summary>
        private IEnumerator ArrivalLines(IList<(string speaker, string key)> lines)
        {
            if (_kateActor == null || !_kateActor.IsPlaying)
            {
                yield return CutsceneLines(lines);
                yield break;
            }

            float end = ArrivalCue(lines.Count);
            for (int i = 0; i < lines.Count && !_skipped; i++)
            {
                float at = ArrivalCue(i);
                float wait = at - _kateActor.Seconds;
                if (wait > 0f) yield return Hold(wait);
                if (_skipped) yield break;
                (string speaker, string key) = lines[i];
                float reading = _ui.ReadingSeconds(key);
                float gap = i + 1 < lines.Count ? ArrivalCue(i + 1) - at : reading;
                _ui.Say(speaker, key, Mathf.Max(gap, reading) + 0.3f);
                end = Mathf.Max(end, at + reading);
            }

            float rest = end - _kateActor.Seconds;
            if (rest > 0f && !_skipped) yield return Hold(rest);
        }

        /// <summary>Second <paramref name="index"/> of <see cref="_arrivalCues"/>; past the end, the take's length.</summary>
        private float ArrivalCue(int index)
        {
            if (_arrivalCues != null && index < _arrivalCues.Length) return _arrivalCues[index];
            return _kateActor != null ? _kateActor.Length : 0f;
        }

        /// <summary>
        /// Bauica's body plays A11 behind the counter instead of the grey stand-in, started so her
        /// head begins to go down just as the lines in <paramref name="before"/> have been read.
        /// Lia's take is about 21 s; on a long list of evidence its last frame (head down) holds.
        /// </summary>
        private bool PlayCaughtTake(IList<(string speaker, string key)> before)
        {
            if (_bauicaActor == null || _bauicaCaught == null || !_bauicaCaught.IsSet || _bauicaCaughtAnchor == null) return false;
            float lead = 0f;
            foreach (var (_, key) in before) lead += _ui.ReadingSeconds(key);
            _bauicaActor.Play(_bauicaCaught, _bauicaCaughtAnchor, Mathf.Max(0f, _bauicaHeadDownAt - lead));
            if (_bauicaBody != null) _bauicaBody.SetActive(false);
            return true;
        }

        /// <summary>
        /// A13 on the owner's body behind the counter, started so "Ini orangnya, Pak." lands on
        /// line.end.caught.owner1 after the lines in <paramref name="opening"/> before it are read
        /// (the cut from the morning card hides the change from his idle). False without the take.
        /// </summary>
        private bool PlayOwnerThisIsHer(IList<(string speaker, string key)> opening)
        {
            float lead = 0f;
            foreach (var (_, key) in opening)
            {
                if (key == "line.end.caught.owner1") break;
                lead += _ui.ReadingSeconds(key);
            }

            return PlayOn(_ownerBody, _ownerThisIsHer, _ownerThisIsHerAnchor, Mathf.Max(0f, _ownerThisIsHerAt - lead));
        }

        /// <summary>
        /// T8 on the officer's take (A17), started on the cut to the wide: "Silakan ikut kami ke
        /// kantor." lands where he says it, and T9 waits until his palm has been out. Without the
        /// take the line follows reading time.
        /// </summary>
        private IEnumerator PoliceComeWithUs()
        {
            var line = new[] { ("speaker.police", "line.end.caught.police2") };
            if (_skipped || !PlayOn(_policeBody, _policeComeWithUs, _policeComeWithUsAnchor, Cue(_policeComeWithUsCues, 0)))
            {
                yield return CutsceneLines(line);
                yield break;
            }

            yield return HoldUntilTake(_policeBody, _policeComeWithUs, Cue(_policeComeWithUsCues, 1));
            yield return CutsceneLines(line);
            yield return HoldUntilTake(_policeBody, _policeComeWithUs, Cue(_policeComeWithUsCues, 2));
        }

        /// <summary>
        /// While Kate walks in on A16: the owner's A14 (<paramref name="ownerTake"/>, started so
        /// "Kate." at <paramref name="kateAt"/> lands on the first arrival cue) and, in Lolos, the
        /// officer's A18. Both bodies start on the cut from the morning card. True when the owner's
        /// take plays.
        /// </summary>
        private bool PlayArrivalTakes(MocapTake ownerTake, float kateAt, bool policeReads)
        {
            if (_kateActor == null || _kateActor.Current != _kateArrives) return false;
            if (policeReads && PlayOn(_policeBody, _policeReads, _policeReadsAnchor, Cue(_policeReadsCues, 0)))
                StartCoroutine(PoliceReadsOnCue());
            bool plays = PlayOn(_ownerBody, ownerTake, _ownerArrivalAnchor, Mathf.Max(0f, kateAt - ArrivalCue(0)));
            // A14 opens on him reading his phone (Khelda #15): it stays in his hand through the scene.
            if (plays && _ownerPhone != null) _ownerPhone.Show(true);
            return plays;
        }

        /// <summary>
        /// A18's still part is slowed to fill Kate's walk in, then the take runs as recorded from
        /// <see cref="_policeReadsLead"/> before "Saudari Kate?", so the line lands on the third arrival cue.
        /// </summary>
        private IEnumerator PoliceReadsOnCue()
        {
            float lineAt = Cue(_policeReadsCues, 1);
            float fullSpeedAt = ArrivalCue(2) - _policeReadsLead;
            float stillLeft = lineAt - _policeReadsLead - _policeBody.Seconds;
            float kateLeft = fullSpeedAt - _kateActor.Seconds;
            if (stillLeft > 0f && kateLeft > stillLeft) _policeBody.SetSpeed(stillLeft / kateLeft);
            while (!_skipped && _kateActor.Current == _kateArrives && _kateActor.Seconds < fullSpeedAt) yield return null;
            if (_policeBody.Current == _policeReads) _policeBody.SetSpeed(1f);
        }

        /// <summary>
        /// Mengaku: A15 takes over from A14 once his tap on the counter is done, so "Polisinya
        /// sudah di sini." lands on the third arrival cue and he looks to the back office after it.
        /// </summary>
        private IEnumerator OwnerPoliceAreHere()
        {
            if (!_ownerPoliceAreHere.IsSet) yield break;
            float switchAt = ArrivalCue(2) - _ownerPoliceAreHereLead;
            while (!_skipped && _kateActor.Current == _kateArrives && _kateActor.Seconds < switchAt) yield return null;
            if (_skipped || _kateActor.Current != _kateArrives) yield break;
            PlayOn(_ownerBody, _ownerPoliceAreHere, _ownerPoliceAreHereAnchor != null ? _ownerPoliceAreHereAnchor : _ownerArrivalAnchor,
                Mathf.Max(0f, _ownerPoliceAreHereAt - _ownerPoliceAreHereLead));
            // A15 opens with his hand back at his belly: the phone is put away with it.
            if (_ownerPhone != null) _ownerPhone.Show(false);
        }

        /// <summary>Ends the family's, the owner's and the officer's takes at once (behind black or a cut); each body goes back under its stand-in.</summary>
        private void StopNpcTakes()
        {
            foreach (MocapActor body in new[] { _familyBody, _ownerBody, _policeBody })
            {
                if (body != null && body.IsPlaying) body.Stop();
            }
        }

        /// <summary>
        /// Plays <paramref name="take"/> on <paramref name="body"/> at <paramref name="anchor"/> from
        /// <paramref name="from"/> seconds. False (nothing changes) without the body, the clip or the anchor.
        /// </summary>
        private static bool PlayOn(MocapActor body, MocapTake take, Transform anchor, float from)
        {
            if (body == null || take == null || !take.IsSet || anchor == null) return false;
            body.Play(take, anchor, from);
            return true;
        }

        /// <summary>Waits until <paramref name="body"/>'s <paramref name="take"/> reaches <paramref name="seconds"/>; at once when that take does not play.</summary>
        private static IEnumerator UntilTake(MocapActor body, MocapTake take, float seconds)
        {
            while (body != null && body.Current == take && body.Seconds < seconds) yield return null;
        }

        /// <summary>Like <see cref="UntilTake"/> in a cutscene: holding the left button skips it, as in <see cref="Hold"/>.</summary>
        private IEnumerator HoldUntilTake(MocapActor body, MocapTake take, float seconds)
        {
            while (!_skipped && body != null && body.Current == take && body.Seconds < seconds)
            {
                TickSkip();
                yield return null;
            }
        }

        /// <summary>
        /// Says <paramref name="lines"/> on an NPC take (night beats): line i starts when the take
        /// reaches <paramref name="cues"/>[<paramref name="firstCue"/> + i] and stays up until the next
        /// cue (at least its reading time). Then waits for the last line to be read, unless
        /// <paramref name="waitLast"/> is false. A take that stops playing lets the rest follow at once.
        /// </summary>
        private IEnumerator LinesOnTake(MocapActor body, MocapTake take, IList<(string speaker, string key)> lines,
            float[] cues, int firstCue, bool waitLast = true)
        {
            float reading = 0f;
            for (int i = 0; i < lines.Count; i++)
            {
                int c = firstCue + i;
                float at = Cue(cues, c);
                yield return UntilTake(body, take, at);
                (string speaker, string key) = lines[i];
                reading = _ui.ReadingSeconds(key);
                float gap = cues != null && c + 1 < cues.Length ? cues[c + 1] - at : reading;
                _ui.Say(speaker, key, Mathf.Max(gap, reading) + _takeLineLinger);
                if (body == null || body.Current != take) yield return new WaitForSeconds(reading);
            }

            if (waitLast && body != null && body.Current == take) yield return new WaitForSeconds(reading);
        }

        /// <summary>Cue <paramref name="index"/> of <paramref name="cues"/>; 0 when the list is shorter (the take then starts on its first frame and lines follow at once).</summary>
        private static float Cue(float[] cues, int index) => cues != null && index >= 0 && index < cues.Length ? cues[index] : 0f;

        /// <summary>Cuts the ending camera to <paramref name="shot"/> with a lens of <paramref name="focalLength"/> mm (36 mm gate, the horizontal view kept on any screen).</summary>
        private void ShootFrom(Transform shot, float focalLength)
        {
            if (_endingCamera == null || shot == null) return;
            _endingCamera.transform.SetPositionAndRotation(shot.position, shot.rotation);
            float halfWide = Mathf.Atan(18f / focalLength);
            _endingCamera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(halfWide) / _endingCamera.aspect) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// T9 (shot list, ending A): a static wide from across the road. Bauica walks off along the
        /// terrace between the two officers, wrists cuffed in front of her, head down (A12); Pak
        /// Gerald stays at the opening. Then a hard cut to black (no fades in the endings).
        /// Without her body or the take the shot is left out.
        /// </summary>
        private IEnumerator LedAway()
        {
            if (_skipped || _ledAwayShot == null || _ledAwayAnchor == null || _bauicaActor == null
                || _bauicaLedAway == null || !_bauicaLedAway.IsSet) yield break;
            _bauicaActor.Play(_bauicaLedAway, _ledAwayAnchor, _ledAwayFrom);
            if (_bauicaBody != null) _bauicaBody.SetActive(false);
            // On the cut the owner and the officer leave their takes: here the code places and walks them.
            StopNpcTakes();
            if (_owner != null) StandOn(_owner.transform, _ownerLedAwaySpot);
            ShowLedAway(true);
            ShootFrom(_ledAwayShot, _caughtFocalLength);
            yield return Hold(_ledAwaySeconds);
            _ui.SetBlackout(1f);
            ShowLedAway(false);
        }

        /// <summary>Shows or hides what only T9 has: the second officer and the handcuffs.</summary>
        private void ShowLedAway(bool show)
        {
            _ledAway = show;
            if (show && _police != null) _police.SetActive(true);
            if (_policeSecond != null) _policeSecond.SetActive(show);
            foreach (Transform t in new[] { _cuffLeft, _cuffRight, _cuffChain })
            {
                if (t != null) t.gameObject.SetActive(show);
            }
        }

        private void LateUpdate()
        {
            if (!_ledAway || _bauicaActor == null || _bauicaActor.Current != _bauicaLedAway) return;
            Transform hips = _bauicaActor.Bone(HumanBodyBones.Hips);
            if (hips != null && _ledAwayAnchor != null)
            {
                // The officers keep her pace: one ahead of her, one behind, on her line.
                Vector3 way = _ledAwayAnchor.forward;
                way.y = 0f;
                way.Normalize();
                float yaw = Quaternion.LookRotation(way).eulerAngles.y;
                if (_police != null) Escort(_police.transform, hips.position + way * _escortGap.x, yaw);
                if (_policeSecond != null) Escort(_policeSecond.transform, hips.position - way * _escortGap.y, yaw);
            }

            FitCuffs();
        }

        private static void Escort(Transform officer, Vector3 at, float yaw)
        {
            at.y = officer.position.y;
            officer.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }

        /// <summary>Each cuff rings its wrist just past the sleeve; the chain spans the gap between them.</summary>
        private void FitCuffs()
        {
            Vector3 left = Vector3.zero, right = Vector3.zero;
            bool l = Cuff(_cuffLeft, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, ref left);
            bool r = Cuff(_cuffRight, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, ref right);
            if (!l || !r || _cuffChain == null) return;
            Vector3 span = right - left;
            float length = span.magnitude;
            if (length < 0.001f) return;
            _cuffChain.SetPositionAndRotation((left + right) * 0.5f, Quaternion.FromToRotation(Vector3.up, span / length));
            Vector3 s = _cuffChain.localScale;
            _cuffChain.localScale = new Vector3(s.x, length * 0.5f, s.z);
        }

        private bool Cuff(Transform cuff, HumanBodyBones forearm, HumanBodyBones hand, ref Vector3 at)
        {
            Transform arm = _bauicaActor.Bone(forearm);
            Transform wrist = _bauicaActor.Bone(hand);
            if (cuff == null || arm == null || wrist == null) return false;
            Vector3 along = (wrist.position - arm.position).normalized;
            at = wrist.position + along * _cuffPastWrist;
            cuff.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, along));
            return true;
        }

        /// <summary>Cuts the ending camera back to its own wide framing.</summary>
        private void ShootWide()
        {
            if (_endingCamera == null || !_endingCameraHomeKnown) return;
            _endingCamera.transform.SetPositionAndRotation(_endingCameraHome, _endingCameraHomeRotation);
            _endingCamera.fieldOfView = _endingCameraHomeFov;
        }

        /// <summary>Moves a standing greybox body onto <paramref name="spot"/>'s floor position and heading, keeping its own height.</summary>
        private static void StandOn(Transform body, Transform spot)
        {
            if (body == null || spot == null) return;
            Vector3 p = spot.position;
            p.y = body.position.y;
            body.SetPositionAndRotation(p, Quaternion.Euler(0f, spot.eulerAngles.y, 0f));
        }

        private IEnumerator EndCutscene(bool toBlack)
        {
            yield return Hold(1.2f);
            yield return _ui.FadeBlackout(1f, 1f);
            _ui.SetCinematic(false);
            if (_endingCamera != null)
            {
                _endingCamera.enabled = false;
                if (_endingCameraHomeKnown)
                {
                    _endingCamera.transform.SetPositionAndRotation(_endingCameraHome, _endingCameraHomeRotation);
                    _endingCamera.fieldOfView = _endingCameraHomeFov;
                }
            }
            ClearEndingStage();
            if (!toBlack) yield return null;
        }

        /// <summary>
        /// Takes everything an ending puts on stage off it: Bauica's recorded body (A11 at the counter, A12 on the
        /// terrace), the second officer and the cuffs, the takes, Gerald's phone, an evidence insert. Run when an
        /// ending's cutscene ends, and again when a last night starts: an ending cut short (a debug jump to
        /// another ending) left Bauica standing beside Gerald in front of Kate (Khelda's playtest no. 21).
        /// </summary>
        private void ClearEndingStage()
        {
            if (_kateActor != null) _kateActor.Stop();
            StopNpcTakes();
            if (_ownerPhone != null) _ownerPhone.Show(false);
            ShowLedAway(false);
            if (_bauicaActor != null)
            {
                _bauicaActor.Stop();
                _bauicaActor.gameObject.SetActive(false);
            }

            ShowKateBag(false);
            if (_kateBody != null) _kateBody.SetActive(false);
            if (_bauicaBody != null) _bauicaBody.SetActive(false);
            _ui.HideInsert();
        }

        /// <summary>
        /// Kate's bag (the intro's, on the same body) while she walks in on A16 in Lolos and Mengaku: she comes
        /// from home for her shift, and Lia recorded the take with a bag on her shoulder, so her left hand holds
        /// the strap (Khelda's playtest no. 22, 30 Nov 2026). Hidden again when the ending's stage is cleared.
        /// </summary>
        private void ShowKateBag(bool on)
        {
            if (_kateActor == null) return;
            if (_kateBag == null) _kateBag = _kateActor.GetComponentInChildren<CarriedBag>(true);
            if (_kateBag != null) _kateBag.gameObject.SetActive(on);
        }

        /// <summary>Morning, played as Kate: she walks to the counter and reads the handover book.</summary>
        private IEnumerator KateReads(string pageKey)
        {
            _ui.SetProtagonist("speaker.kate", "speaker.kate_thought");
            _player.ResetScripted();
            _player.PlaceAt(_morningSpot.position, _morningSpot.eulerAngles.y);
            _epiloguePage = pageKey;
            _pageRead = false;
            _handoverBook.Available = true;
            yield return _ui.FadeBlackout(0f, 1f);
            _ui.SetObjective("obj.end.read_handover");
            yield return Nudge(() => _pageRead, "thought.end.read_where");
            _ui.SetObjective(null);
            _handoverBook.Available = false;
            _epiloguePage = null;
        }

        private void ShowEnding()
        {
            _beat = "end";
            string id = _ending == Ending.Caught ? "caught" : _ending == Ending.Escaped ? "escaped" : "confessed";
            var sb = new StringBuilder();
            sb.AppendLine(_localizer.Get("ending." + id + ".title"));
            sb.AppendLine(_localizer.Get("ending." + id + ".desc"));
            sb.AppendLine();
            sb.AppendLine(_localizer.Format("summary.suspicion", _ledger.OwnerSuspicion));
            foreach (string reason in _ledger.SuspicionReasons) sb.AppendLine("  · " + _localizer.Get(reason));
            if (_ending == Ending.Caught)
            {
                sb.AppendLine(_localizer.Get("ending.evidence"));
                foreach (string r in _endReasons) sb.AppendLine("  · " + _localizer.Get(r));
            }

            sb.AppendLine(_localizer.Format("ending.stains", _ledger.LieStains));
            if (_patientStain) sb.AppendLine(_localizer.Get(_ending == Ending.Escaped ? "ending.patient_moved" : "ending.patient_kept"));
            sb.AppendLine();
            sb.AppendLine(_localizer.Get("ending.replay_hint"));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F5 restarts only in dev builds (Night1Director.Update), so only they mention it (release 1.0.0).
            sb.AppendLine(_localizer.Get("summary.restart"));
#endif
            _player.ResetScripted();
            _ui.SetCinematic(false);
            _ui.ShowEnd(sb.ToString(), "ui.replay_lastnight", Replay);
        }

        // ---------------------------------------------------------------- helpers

        private IEnumerator WalkOff(Transform who)
        {
            foreach (Collider c in who.GetComponentsInChildren<Collider>()) c.enabled = false;
            who.rotation = Quaternion.LookRotation(Vector3.right);
            float walked = 0f;
            float unseen = 0f;
            Renderer[] renderers = who.GetComponentsInChildren<Renderer>();
            while (walked < 12f)
            {
                float step = 1.2f * Time.deltaTime;
                who.position += Vector3.right * step;
                walked += step;
                unseen = Seen(renderers) ? 0f : unseen + Time.deltaTime;
                if (walked >= 3.5f && unseen >= 0.25f) break;
                yield return null;
            }

            foreach (Collider c in who.GetComponentsInChildren<Collider>()) c.enabled = true;
            who.gameObject.SetActive(false);
        }

        private static bool Seen(Renderer[] renderers)
        {
            Camera viewer = Camera.main;
            if (viewer == null) return false;
            Plane[] planes = GeometryUtility.CalculateFrustumPlanes(viewer);
            foreach (Renderer r in renderers) if (r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            return false;
        }

        /// <summary>Waits, unless the player holds the left button long enough to skip the cutscene.</summary>
        private IEnumerator Hold(float seconds)
        {
            for (float t = 0f; t < seconds && !_skipped; t += Time.deltaTime)
            {
                TickSkip();
                yield return null;
            }
        }

        /// <summary>One frame of the skip: holding the left button long enough skips the cutscene.</summary>
        private void TickSkip()
        {
            bool held = Mouse.current != null && Mouse.current.leftButton.isPressed;
            _skipHeld = held ? _skipHeld + Time.deltaTime : 0f;
            _ui.SetSkipProgress(_skipHeld / _skipHoldSeconds);
            if (_skipHeld >= _skipHoldSeconds) _skipped = true;
        }

        /// <summary>Waits for <paramref name="done"/>; after a calm while Bauica (or Kate) thinks a hint.</summary>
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
                _ui.Say(Thought, thoughtKey, 5f);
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
