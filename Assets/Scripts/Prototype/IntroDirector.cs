using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Localization;
using WashYourHands.Player;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The intro cutscene, shop part: shots 6–12 of the approved previs (v6c,
    /// design/narrative/storyboard/intro-shot-list.md). Bauica rides in, the parking attendant
    /// stares and greets her, she walks to the swing door while Kate looks up from the handover
    /// book, the pen passes from Kate's hand to hers, Kate nods and leaves through the swing door,
    /// CAM 02 sees the attendant go home at nine, and the camera tracks back from Bauica alone
    /// behind the counter until the title cuts in. Kate moves on her recorded takes (A19 writing,
    /// A04 the pen, A06 the exit; production/art/mocap/take-log.md). Bauica has her own body
    /// (25 Nov 2026) riding in (A02), taking the helmet off (A03, the helmet follows her head and
    /// hands), taking the pen and signing in the insert (A04B), at the counter (A05) and alone
    /// (A07); her walk to the door and the bike are grey-box stand-ins moved by code until they have
    /// takes. The attendant's body stops and stares (A08), greets her (A09), and says goodbye and
    /// walks off (A10) on his own takes (26 Nov 2026); without them his stand-in is moved by code.
    /// It opens on the town road, shots 3–5 (IntroDirector.Road.cs, 25 Nov 2026); shots 1–2 are cut
    /// from the game. Every shot moves and is shot on 35 mm (Khelda, 14 Nov 2026). Hold the left
    /// button to skip, like the other cutscenes.
    /// </summary>
    public sealed partial class IntroDirector : MonoBehaviour
    {
        /// <summary>One shot: the camera glides from one mark to another (or arcs round a pivot).</summary>
        [Serializable]
        public sealed class CameraMove
        {
            [Tooltip("Camera pose when the shot cuts in.")]
            public Transform From;

            [Tooltip("Camera pose when the shot ends.")]
            public Transform To;

            [Tooltip("Optional: the camera arcs round this point instead of gliding straight.")]
            public Transform Pivot;

            [Min(0.1f), Tooltip("Length of the shot in seconds.")]
            public float Seconds = 4f;

            [Min(0f), Tooltip("Hand-held drift, times the base amount (0 = rails).")]
            public float Handheld = 0.4f;
        }

        private enum PenHolder { None, Kate, Bauica }

        private enum HelmetHolder { StandIn, Head, Lifting, Hands, LeftHand, Parked }

        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private FirstPersonController _player;
        [SerializeField, Tooltip("The shared cutscene camera; its own pose and lens are put back afterwards.")]
        private Camera _camera;
        [SerializeField, Min(10f), Tooltip("Lens of every shot (full-frame mm).")]
        private float _focalLength = 35f;
        [SerializeField, Tooltip("Gameplay starts here, first person, facing the shutters (intro v4).")]
        private Transform _playerStart;
        [SerializeField, Tooltip("Everything only the intro shows: the stand-ins, the bike, the book and pen.")]
        private GameObject _cast;
        [SerializeField, Tooltip("Background behind the open sky at night (the shared camera is also used by day).")]
        private Color _nightSky = new Color(0.01f, 0.012f, 0.02f);

        [Header("Kate's takes")]
        [SerializeField] private MocapActor _kate;
        [SerializeField, Tooltip("A19: writing in the handover book, then a look up toward the door.")]
        private MocapTake _writeTake = new MocapTake();
        [SerializeField, Tooltip("A04: she signs, pushes the book over and holds the pen out.")]
        private MocapTake _penTake = new MocapTake();
        [SerializeField, Tooltip("A06: a nod, then out through the swing door.")]
        private MocapTake _leaveTake = new MocapTake();
        [SerializeField, Tooltip("Where Kate writes and hands over the pen (faces the street).")]
        private Transform _kateDesk;
        [SerializeField, Tooltip("Where A06 starts (faces Bauica, the swing door ahead).")]
        private Transform _kateLeave;
        [SerializeField, Tooltip("Second of A19 when her head comes up from the book.")]
        private float _writeLookUp = 13.8f;
        [SerializeField, Tooltip("Seconds into shot 9 when she looks up (Bauica is on her way to the door).")]
        private float _lookUpIntoShot = 0.8f;
        [SerializeField, Tooltip("Second of A04 when the insert cuts in.")]
        private float _penStart = 2f;
        [SerializeField, Tooltip("Second of A06 when shot 10 cuts in (just before the nod).")]
        private float _leaveStart = 1.6f;

        [Header("Pen pass (seconds of A04)")]
        [SerializeField] private float _kateSigns = 2.6f;
        [SerializeField] private float _bookPushFrom = 2.8f;
        [SerializeField] private float _bookPushTo = 3.3f;
        [SerializeField, Tooltip("How far the book slides toward Bauica.")]
        private Vector3 _bookPush = new Vector3(0.15f, 0f, 0f);
        [SerializeField] private float _handReaches = 3.6f;
        [SerializeField] private float _handGrips = 4.2f;
        [SerializeField, Tooltip("Kate opens her fingers: the pen is Bauica's.")]
        private float _kateLetsGo = 5.2f;
        [SerializeField] private float _handSigns = 5.9f;
        [SerializeField] private float _handLifts = 6.5f;

        [Header("Kate leaves (seconds of A06)")]
        [SerializeField] private float _nod = 2f;
        [SerializeField, Tooltip("Bauica looks back at the road once Kate is behind her.")]
        private float _bauicaLooksBack = 6.6f;
        [SerializeField, Tooltip("Her right hand pushes the swing door: it starts opening outward at once.")]
        private float _doorPush = 7.3f;
        [SerializeField, Tooltip("She is past the leaf: the door swings shut behind her.")]
        private float _doorShut = 10.9f;
        [SerializeField, Tooltip("Kate has left the frame: Bauica's last line comes.")]
        private float _kateGone = 11.9f;

        [Header("Bauica's takes")]
        [SerializeField, Tooltip("Bauica's cutscene body (Char_Bauica). While one of her takes plays, the grey stand-in hides. Empty: the stand-in plays every shot.")]
        private MocapActor _bauicaBody;
        [SerializeField, Tooltip("A05: she answers Kate's nod, looks down at the book, then up at the road (shot 10).")]
        private MocapTake _bauicaWatchTake = new MocapTake();
        [SerializeField, Tooltip("Second of A05 when shot 10 cuts in: her nod lands just after Kate's.")]
        private float _bauicaWatchStart = 7.7f;
        [SerializeField, Tooltip("A07: she watches the attendant go, then stares at the road (shots 11 and 12).")]
        private MocapTake _bauicaAloneTake = new MocapTake();
        [SerializeField, Tooltip("Second of A07 held while CAM 02 runs (she faces the shop front, where he stands).")]
        private float _bauicaCctvPose = 1f;
        [SerializeField, Tooltip("Second of A07 when the last shot cuts in: still watching him, she turns to the road 2.3 s later.")]
        private float _bauicaAloneStart = 12.6f;
        [SerializeField, Tooltip("A02: riding in, the handlebar straightens, the scooter stops and she rocks forward (shot 6).")]
        private MocapTake _bauicaRideTake = new MocapTake();
        [SerializeField, Tooltip("Second of A02 when shot 6 cuts in: her stop lands as the bike stops.")]
        private float _bauicaRideStart = 17.4f;
        [SerializeField, Tooltip("A child of the bike: where her body's root rides, so her hips sit on the seat.")]
        private Transform _bauicaRideMark;
        [SerializeField, Tooltip("A03: the helmet comes off with both hands, a flick of the head, then \"Yeah.\" (shots 7 and 8).")]
        private MocapTake _bauicaGreetTake = new MocapTake();
        [SerializeField, Tooltip("Second of A03 when shot 8 cuts in (the helmet is coming up off her head); shot 7 plays the seconds before it, off screen.")]
        private float _bauicaGreetStart = 6f;
        [SerializeField, Tooltip("Seconds of A03: both hands take the helmet (x), the right hand lets go of it (y).")]
        private Vector2 _helmetGrip = new Vector2(4.6f, 11.2f);
        [SerializeField, Tooltip("The helmet on her body's head: offset from the Head bone, in the bone's axes.")]
        private Vector3 _helmetHeadOffset;
        [SerializeField, Tooltip("The helmet on her body's head: turn from the Head bone.")]
        private Vector3 _helmetHeadEuler;
        [SerializeField, Tooltip("A04B: her right hand takes the pen and signs (the insert, shot 9b).")]
        private MocapTake _bauicaPenTake = new MocapTake();
        [SerializeField, Tooltip("Where her body stands for the insert (only her arm is in frame).")]
        private Transform _bauicaPenMark;
        [SerializeField, Tooltip("Second of A04B when the insert cuts in, chosen so she takes the pen as Kate lets go.")]
        private float _bauicaPenStart = 5.6f;
        [SerializeField, Min(0.1f), Tooltip("A04B speed in the insert: Lia's tempo was about twice the card's, spoken cues slowed it.")]
        private float _bauicaPenSpeed = 1.5f;
        [SerializeField, Tooltip("Seconds of A04B: her hand sets off for the pen (x) and is on it (y).")]
        private Vector2 _penReach = new Vector2(8.3f, 9.4f);
        [SerializeField, Tooltip("Seconds of A04B: she carries the pen to the book (x) and starts signing (y).")]
        private Vector2 _penToBook = new Vector2(11f, 12.2f);
        [SerializeField, Tooltip("Second of A04B when her signature shows on the page.")]
        private float _penSignatureAt = 12.6f;
        [SerializeField, Tooltip("Seconds of A04B: her hand lifts off the book (x to y); her arm is her own again.")]
        private Vector2 _penLift = new Vector2(16.4f, 17.4f);
        [SerializeField, Tooltip("Her finger lands this far from Kate's (the pen's middle), toward her own shoulder (m).")]
        private float _penGripAlong = 0.09f;
        [SerializeField, Min(0.01f), Tooltip("Seconds the pen takes to settle from Kate's fingers into hers.")]
        private float _penHandover = 0.25f;

        [Header("The attendant's takes (26 Nov 2026)")]
        [SerializeField, Tooltip("The attendant's body (Model_TukangParkir under his stand-in). While one of his takes plays, no code walks or turns his stand-in. Empty: the stand-in moves as before.")]
        private MocapActor _attendantBody;
        [SerializeField, Tooltip("A08: he stops sweeping, his head comes up and he stares at her (shot 7).")]
        private MocapTake _attendantStareTake = new MocapTake();
        [SerializeField, Tooltip("Second of A08 when shot 7 cuts in: he stops sweeping just after the cut.")]
        private float _attendantStareStart = 10.7f;
        [SerializeField, Tooltip("A09: \"Evening. Alone again tonight?\" with a small nod; only his head moves (shot 8).")]
        private MocapTake _attendantGreetTake = new MocapTake();
        [SerializeField, Tooltip("Second of A09 when shot 8 cuts in, chosen so his nod lands just after the greeting shows.")]
        private float _attendantGreetStart = 4.6f;
        [SerializeField, Tooltip("His sweeping spot for A08 and A09, turned so his head finds Bauica by the bike. His stand-in is set here too, so the broom stays in his hands.")]
        private Transform _attendantStareMark;
        [SerializeField, Tooltip("A10: he walks up to the shop front, says goodbye, turns and walks off (CAM 02, then the last shot).")]
        private MocapTake _attendantByeTake = new MocapTake();
        [SerializeField, Tooltip("Where A10 plays: he says goodbye there, facing Bauica behind the counter.")]
        private Transform _attendantByeMark;
        [SerializeField, Tooltip("Second of A10 when CAM 02 cuts in (just before he walks up to the shop front).")]
        private float _attendantByeStart = 7.5f;
        [SerializeField, Tooltip("Seconds of A10: he says goodbye (x), Bauica answers (y), he turns to go (z). CAM 02 cuts away its tail after z.")]
        private Vector3 _attendantByeBeats = new Vector3(12.2f, 15.2f, 17f);
        [SerializeField, Tooltip("Second of A10 where Lia's hold ends: the take keeps this pose after it.")]
        private float _attendantByeHold = 26.5f;
        [SerializeField, Tooltip("While A10 plays the broom hangs from his left hand: its turn from the way he faces (24 on x hangs the handle straight down).")]
        private Vector3 _broomCarryEuler = new Vector3(24f, 0f, 0f);
        [SerializeField, Tooltip("The broom handle's direction toward its top, in Sapu_Pivot's own axes (the pivot sits at his hands).")]
        private Vector3 _broomHandleAxis = new Vector3(0f, 0.904f, -0.427f);
        [SerializeField, Min(0.1f), Tooltip("From the pivot down the handle to the bristles' tips (m): the broom is slid along his grip until they touch the ground.")]
        private float _broomLength = 1.03f;
        [SerializeField, Tooltip("The handle's lean from the ground while he holds it, least (x) and most (y), degrees.")]
        private Vector2 _broomLean = new Vector2(50f, 80f);
        [SerializeField, Min(0f), Tooltip("From the pivot up the handle to its top end (m). The handle was lengthened 28 Nov 2026 so his higher fist is on it, not above it.")]
        private float _broomTopReach = 0.45f;
        [SerializeField, Min(0f), Tooltip("His higher fist keeps at least this far below the handle's top end (m); the bristles lift a little before it slides off.")]
        private float _broomGripMargin = 0.05f;

        [Header("Hands, helmet, walk (Khelda's playtest, 26 Nov 2026)")]
        [SerializeField, Tooltip("Puts her body's hands on the grips, the counter top and the helmet (the takes were recorded on stand-in furniture).")]
        private HandReach _bauicaHands;
        [SerializeField, Tooltip("The scooter's grips (children of the bike), for G01, A01 and A02.")]
        private HandGoal _gripLeft;
        [SerializeField] private HandGoal _gripRight;
        [SerializeField, Tooltip("Seconds of A01 her left hand is off its grip: the watch (from ±8.6), then the visor (±14.0), back for the throttle (±16).")]
        private Vector2 _watchHandOff = new Vector2(8.4f, 15.7f);
        [SerializeField, Tooltip("Plants her feet on the scooter's floorboard while she rides (Khelda's playtest, 27 Nov: they hung above it, toes through the leg shield).")]
        private FootPlant _bauicaFeet;
        [SerializeField, Tooltip("A child of the bike on its floorboard: up is the floor, forward the bike's front; her ankles stay inside the half size.")]
        private Transform _bikeFloor;
        [SerializeField, Tooltip("Half the floorboard area her ankles may stand on, along the bike's right (x) and forward (y), m.")]
        private Vector2 _bikeFloorHalfSize = new Vector2(0.16f, 0.05f);
        [SerializeField, Tooltip("The counter's glass top, for A05 and A07 (Lia leaned on a lower table: the hands sank into the glass).")]
        private HandGoal _counterTop;
        [SerializeField, Tooltip("Where her hands hold the helmet (children of the helmet): from the grab in A03 to the walk to the door.")]
        private HandGoal _helmetHoldLeft;
        [SerializeField] private HandGoal _helmetHoldRight;
        [SerializeField, Tooltip("Seconds of A03: the helmet is lifted clear of her head (x), then brought round in front of her face (y), then carried by the hands again (z). Lia lifted it only 14 cm, so carried by the hands alone it sank back through her head (26 Nov).")]
        private Vector3 _helmetLift = new Vector3(6.6f, 7.8f, 9.4f);
        [SerializeField, Tooltip("Clear of her head: up (y) and forward (z) from where it is worn, along her head and the way her body faces (m).")]
        private Vector3 _helmetClearOffset = new Vector3(0f, 0.27f, 0.03f);
        [SerializeField, Tooltip("In front of her face, before the hands carry it down (m).")]
        private Vector3 _helmetFrontOffset = new Vector3(0f, 0.04f, 0.3f);
        [SerializeField, Tooltip("Tilt (degrees, front edge up) when clear (x) and in front of her face (y).")]
        private Vector2 _helmetTilt = new Vector2(-18f, -55f);
        [SerializeField, Min(0f), Tooltip("Once off, the helmet's centre keeps this far from the line through her neck and head (m).")]
        private float _helmetKeepOut = 0.27f;
        [SerializeField, Tooltip("Her walk from the bike to the swing door: Lia's walk in Kate's A06 (same performer, Humanoid), played on Bauica's body. Empty: the grey stand-in walks.")]
        private MocapTake _bauicaWalkTake = new MocapTake();
        [SerializeField, Tooltip("Where the walk's take plays (placed so its straight stretch ends at the door).")]
        private Transform _bauicaWalkMark;
        [SerializeField, Tooltip("Second of A06 where her walk starts (after Kate's nod and turn).")]
        private float _bauicaWalkStart = 9.2f;
        [SerializeField, Min(0.1f), Tooltip("A06 speed for her walk (Lia walked slowly in the small room).")]
        private float _bauicaWalkSpeed = 1.25f;

        [Header("Stand-ins and props")]
        [SerializeField, Tooltip("Bauica's stand-in (pivot on the ground).")]
        private Transform _bauica;
        [SerializeField, Tooltip("Her helmet, a child of the stand-in, on her head at the start.")]
        private Transform _helmet;
        [SerializeField, Tooltip("Where she leaves the helmet on the scooter, off screen before she walks to the door (a child of the scooter; Khelda, 28 Nov 2026: carried in one hand it hung into her hip). Empty: she carries it in her left hand.")]
        private Transform _helmetParkMark;
        [SerializeField, Tooltip("Where the helmet ends up, in her hand (a child of the stand-in).")]
        private Transform _helmetInHand;
        [SerializeField] private Transform _attendant;
        [SerializeField, Tooltip("The broom, a child of the attendant, pivoting at his hands.")]
        private Transform _broom;
        [SerializeField] private Transform _bike;
        [SerializeField, Tooltip("A child of the bike: where the rider's pivot sits.")]
        private Transform _seat;
        [SerializeField, Tooltip("Bauica's grey hand in the insert (the hand is at the pivot, the arm behind it).")]
        private Transform _bauicaHand;
        [SerializeField, Tooltip("The arm points from here to the hand.")]
        private Transform _handElbow;
        [SerializeField] private Transform _pen;
        [SerializeField] private Transform _book;
        [SerializeField] private GameObject _kateSignature;
        [SerializeField] private GameObject _bauicaSignature;
        [SerializeField, Tooltip("The swing door's hinge (it swings out for Kate, in for Bauica).")]
        private Transform _swingDoorHinge;
        [SerializeField, Min(0f)] private float _swingOutAngle = 80f;
        [SerializeField, Min(0f)] private float _swingInAngle = 70f;
        [SerializeField, Min(0.05f), Tooltip("A pushed door: fast at first, then slowing (seconds).")]
        private float _doorOpenSeconds = 0.6f;
        [SerializeField, Min(0.05f), Tooltip("The spring hinge pulls it shut (seconds).")]
        private float _doorShutSeconds = 0.8f;
        [SerializeField, Tooltip("Furthest the leaf can swing out: past this it would go into the counter end.")]
        private float _doorMaxAngle = 90f;
        [SerializeField, Tooltip("Leaf length from the hinge, and its top above the hinge (m).")]
        private Vector2 _doorLeafSize = new Vector2(0.84f, 1.0f);
        [SerializeField, Tooltip("CAM 02, the terrace camera facing the road.")]
        private Camera _cctvCamera;

        [Header("Marks")]
        [SerializeField] private Transform _bikeFrom;
        [SerializeField] private Transform _bikePark;
        [SerializeField, Min(0.1f)] private float _bikeSeconds = 3.6f;
        [SerializeField, Tooltip("Bauica standing by the bike, after the cut to the attendant.")]
        private Transform _bauicaOffBike;
        [SerializeField, Tooltip("Her walk from the bike to the swing door.")]
        private Transform[] _toDoorPath = new Transform[0];
        [SerializeField, Tooltip("Her place behind the counter, on Kate's left.")]
        private Transform _bauicaCounter;
        [SerializeField, Tooltip("Where she stands alone in the last shot; gameplay starts there.")]
        private Transform _bauicaAlone;
        [SerializeField] private Transform _attendantSweep;
        [SerializeField, Tooltip("The attendant's walk under CAM 02: to the shop front, then away.")]
        private Transform[] _attendantToShop = new Transform[0];
        [SerializeField] private Transform[] _attendantAway = new Transform[0];
        [SerializeField, Tooltip("His walk across the last shot, out of frame left.")]
        private Transform[] _attendantOut = new Transform[0];
        [SerializeField, Tooltip("A point on the road: where Bauica stares at the end.")]
        private Transform _roadAhead;

        [Header("Shots")]
        [SerializeField, Tooltip("6 Tiba: crane down from the sign as she parks.")]
        private CameraMove _arrive = new CameraMove { Seconds = 4.5f };
        [SerializeField, Tooltip("7: slow push-in on the attendant as he stops and turns.")]
        private CameraMove _stare = new CameraMove { Seconds = 2.5f };
        [SerializeField, Tooltip("8 Sapaan: arc round her as the helmet comes off.")]
        private CameraMove _greet = new CameraMove { Seconds = 6f };
        [SerializeField, Tooltip("9: over Kate's shoulder, a slow pull back as Bauica walks to the door.")]
        private CameraMove _toDoor = new CameraMove { Seconds = 3.5f };
        [SerializeField, Tooltip("9b: insert on the counter, a slow push down onto the book.")]
        private CameraMove _insert = new CameraMove { Seconds = 5f, Handheld = 0.25f };
        [SerializeField, Tooltip("10 Etalase: slow push from the road toward the counter.")]
        private CameraMove _counter = new CameraMove { Seconds = 13f };
        [SerializeField, Min(0f), Tooltip("11: CAM 02 (static, its own lens) holds this long after he turns to go.")]
        private float _cctvTail = 0.5f;
        [SerializeField, Tooltip("12 Sendiri: long track back across the road with a slight rise.")]
        private CameraMove _alone = new CameraMove { Seconds = 9f, Handheld = 0.2f };

        [Header("Timing inside shots")]
        [SerializeField] private float _greetLineAt = 1.6f;
        [SerializeField] private float _monoLineAt = 0.4f;
        [SerializeField, Min(0.1f), Tooltip("The attendant's walking speed (Bauica's walk is timed to her shot).")]
        private float _walkSpeed = 1f;
        [SerializeField] private float _titleAt = 3f;
        [SerializeField] private float _blackAt = 6.5f;
        [SerializeField] private float _titleGoneAt = 8.5f;
        [SerializeField, Range(0f, 1f), Tooltip("The shot is dimmed under the title so the small lines read.")]
        private float _titleDim = 0.5f;
        [SerializeField] private Color _titleColor = new Color(0.949f, 0.788f, 0.298f);

        [Header("CAM 02 look")]
        [SerializeField, Min(1f)] private float _cctvFps = 8f;
        [SerializeField, Range(0f, 1f)] private float _grain = 0.16f;

        [Tooltip("Browser build only: the grain's strength as a share of Grain. The browser blends the grain in linear space, which lifts black much more; 0.3 brings CAM 02's black and road back near the Editor's (1 Dec 2026).")]
        [SerializeField, Range(0f, 1f)] private float _webGLGrainScale = 0.3f;

        [Header("Feel")]
        [SerializeField, Min(0f)] private float _handheldMetres = 0.012f;
        [SerializeField, Min(0f)] private float _handheldDegrees = 0.35f;
        [SerializeField, Min(0.01f)] private float _handheldSpeed = 0.35f;
        [SerializeField, Min(0.1f)] private float _skipHoldSeconds = 1f;

        private const string AttendantSpeaker = "speaker.parking_attendant";

        private bool _skipped;
        private float _skipHeld;
        private bool _locked;
        private bool _running;

        private CameraMove _shot;
        private float _shotStart;
        private float _shotSeconds;
        private bool _cameraKnown;
        private Vector3 _cameraHomePos;
        private Quaternion _cameraHomeRot;
        private float _cameraHomeFov;
        private bool _cameraHomeEnabled;
        private CameraClearFlags _cameraHomeClear;
        private Color _cameraHomeBackground;

        private bool _riding;
        private WalkCycle _bauicaWalkCycle;
        private CarriedBag _kateBag;
        private bool _sweeping;
        private Quaternion _broomRest;
        private Vector3 _broomRestPos;
        private Vector3 _helmetOnHead;
        private Quaternion _helmetOnHeadRot;
        private Vector3 _bookRest;
        private Quaternion _bookRestRot;
        private Quaternion _doorClosed;
        private Vector3 _doorLeafLocal = Vector3.right;
        private float _doorScripted;
        private float _doorAngle;
        private bool _doorFollowsKate;
        private bool _restKnown;

        // Kate's parts the swing door's leaf must not pass through: bone to bone, with a radius (m).
        private static readonly (HumanBodyBones from, HumanBodyBones to, float radius)[] DoorBody =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Hips, 0.13f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.08f),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.08f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.055f),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.055f),
            (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, 0.045f),
            (HumanBodyBones.RightFoot, HumanBodyBones.RightToes, 0.045f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.04f),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.04f),
            (HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleDistal, 0.02f),
            (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleDistal, 0.02f),
        };

        private const float DoorHalfThickness = 0.02f;
        private PenHolder _penHolder;
        private HelmetHolder _helmetHolder;
        private Vector3 _helmetRelPos;
        private Quaternion _helmetRelRot = Quaternion.identity;
        // The insert with her body: the nudge that lands her finger on the pen, then on the page.
        private bool _bauicaPens;
        private bool _gripFixed;
        private bool _signFixed;
        private Vector3 _gripNudge;
        private Vector3 _signNudge;
        private float _penHandedAt;
        private Vector3 _penHandFrom;
        private Quaternion _penHandFromRot = Quaternion.identity;

        private bool _cctvOn;
        private bool _micOn;
        private bool _cctvWasEnabled;
        private RenderTexture _ownFeed;
        private RenderTexture _held;
        private float _nextFrame;
        private Texture2D _grainTexture;

        private bool _black;
        private float _dim;
        private bool _titleOn;
        private GUIStyle _titleStyle;
        private int _titleBuiltForHeight = -1;
        private GUIStyle _taglineStyle;
        private GUIStyle _estStyle;
        private Font _titleFallbackFont;
        private string _titleMissing;
        private GUIStyle _osdStyle;

        /// <summary>True when every piece the intro needs is assigned (else Night 1 opens the old way).</summary>
        public bool IsReady =>
            _ui != null && _localizer != null && _player != null && _camera != null && _cast != null &&
            _kate != null && _writeTake.IsSet && _penTake.IsSet && _leaveTake.IsSet &&
            _kateDesk != null && _kateLeave != null && _bauica != null && _attendant != null && _bike != null &&
            _bauicaCounter != null && _bauicaAlone != null && _playerStart != null &&
            _arrive.From != null && _stare.From != null && _greet.From != null && _toDoor.From != null &&
            _insert.From != null && _counter.From != null && _alone.From != null;

        /// <summary>True while the intro runs.</summary>
        public bool Running => _running;

        /// <summary>True when the player skipped the last run.</summary>
        public bool Skipped => _skipped;

        private void Awake()
        {
            RememberRest();
            if (_cast != null) _cast.SetActive(false);
        }

        /// <summary>
        /// Plays the intro from the road (shots 3–5, when <see cref="OpensOnRoad"/>) or from shot 6
        /// to the title, then leaves the screen black with the player placed behind the counter.
        /// Call <see cref="ClearBlack"/> once something else covers it (the shift card).
        /// </summary>
        public IEnumerator Play()
        {
            if (!IsReady) yield break;
            BeginCommon();
            if (OpensOnRoad) yield return RoadShots();
            EndRoad();
            if (!_skipped)
            {
                BeginShop();
                yield return Arrive();
            }

            if (!_skipped) yield return Stare();
            if (!_skipped) yield return Greet();
            if (!_skipped) yield return ToDoor();
            if (!_skipped) yield return PenPass();
            if (!_skipped) yield return KateLeaves();
            if (!_skipped) yield return Cctv();
            if (!_skipped) yield return Alone();
            Finish(true);
        }

        /// <summary>Lifts the black the intro ends on.</summary>
        public void ClearBlack()
        {
            _black = false;
            _titleOn = false;
        }

        /// <summary>Stops the intro where it is and puts everything back (playtest jumps).</summary>
        public void Abort()
        {
            if (!_running) return;
            Finish(false);
            _black = false;
        }

        // ------------------------------------------------------------------ shots

        /// <summary>What every opening needs: the player held, the bars, the cutscene camera, the cast shown.</summary>
        private void BeginCommon()
        {
            RememberRest();
            _running = true;
            _skipped = false;
            _skipHeld = 0f;
            _player.BeginScripted();
            _locked = true;
            _ui.SetCinematic(true);
            _ui.SetSkipProgress(0f);

            _cameraHomePos = _camera.transform.position;
            _cameraHomeRot = _camera.transform.rotation;
            _cameraHomeFov = _camera.fieldOfView;
            _cameraHomeEnabled = _camera.enabled;
            _cameraHomeClear = _camera.clearFlags;
            _cameraHomeBackground = _camera.backgroundColor;
            _cameraHomeNear = _camera.nearClipPlane;
            _cameraKnown = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = _nightSky;
            _camera.enabled = true;

            _black = false;
            _dim = 0f;
            _titleOn = false;
            _cctvOn = false;

            _cast.SetActive(true);
        }

        /// <summary>Shot 6 and the shop: the bike rides in, Kate writes, the attendant sweeps.</summary>
        private void BeginShop()
        {
            Place(_bike, _bikeFrom);
            _bauica.gameObject.SetActive(true);
            HideBauicaBody();
            _riding = true;
            FollowSeat();
            ReturnHelmet(false);
            // Her body rides in on A02 when it has the take (the stand-in otherwise).
            if (_bauicaRideMark != null) PlayBauica(_bauicaRideTake, _bauicaRideMark, _bauicaRideStart);
            StopAttendant();
            Place(_attendant, _attendantSweep);
            _sweeping = true;
            if (_bauicaHand != null) _bauicaHand.gameObject.SetActive(false);
            if (_book != null) _book.SetLocalPositionAndRotation(_bookRest, _bookRestRot);
            if (_kateSignature != null) _kateSignature.SetActive(false);
            if (_bauicaSignature != null) _bauicaSignature.SetActive(false);
            _penHolder = PenHolder.Kate;
            SetDoor(0f);

            // A19 starts so that her head comes up in shot 9, as Bauica walks to the door.
            float before = _arrive.Seconds + _stare.Seconds + _greet.Seconds;
            ShowKateBag(true);
            _kate.Play(_writeTake, _kateDesk, Mathf.Max(0f, _writeLookUp - _lookUpIntoShot - before));
            Cut(_arrive);
        }

        private IEnumerator Arrive()
        {
            StartCoroutine(Glide(_bike, _bikeFrom, _bikePark, _bikeSeconds, true));
            yield return HoldShot(_arrive.Seconds);
        }

        private IEnumerator Stare()
        {
            Cut(_stare);
            // Off screen, she gets off the bike; the cut to him hides it (previs v1).
            _riding = false;
            Place(_bauica, _bauicaOffBike);
            // Her body starts A03 off screen here, so the helmet is coming off as shot 8 cuts in.
            bool body = PlayBauica(_bauicaGreetTake, _bauicaOffBike, Mathf.Max(0f, _bauicaGreetStart - _stare.Seconds));
            _bauica.gameObject.SetActive(!body);
            if (!body) ReturnHelmet(false);
            // His body stops and stares on A08 (the head finds her); without it his stand-in turns to her.
            bool attendant = PlayAttendantOnMark(_attendantStareTake, _attendantStareMark, _attendantStareStart);
            yield return HoldShot(0.3f);
            _sweeping = false;
            if (!attendant) StartCoroutine(TurnTo(_attendant, _bauica.position, 1.4f));
            yield return HoldShot(_stare.Seconds);
        }

        private IEnumerator Greet()
        {
            Cut(_greet);
            // He greets her on A09 from the same spot (his nod lands with the line).
            PlayAttendantOnMark(_attendantGreetTake, _attendantStareMark, _attendantGreetStart);
            // A03 lifts the helmet off on her body; the stand-in's helmet is moved by code.
            bool body = _bauicaBody != null && _bauicaBody.Current == _bauicaGreetTake && _bauicaGreetTake.IsSet;
            yield return HoldShot(0.5f);
            if (!body) StartCoroutine(HelmetOff(1f));
            yield return HoldShot(_greetLineAt);
            const string greet = "line.intro.attendant_greet";
            float reading = _ui.ReadingSeconds(greet);
            _ui.Say(AttendantSpeaker, greet, reading + 1.2f);
            yield return Hold(reading * 0.85f);
            if (!_skipped) _ui.Say("speaker.bauica", "line.intro.bauica_yes", 2.2f);
            yield return HoldShot(_greet.Seconds);
        }

        private IEnumerator ToDoor()
        {
            // He is out of every shot until CAM 02: his body goes back to its idle there.
            StopAttendant();
            // Off screen she leaves the helmet on the scooter, and her body walks to the door on the
            // Mixamo walk: the take ends where she stands, and the body is moved along the marks (the
            // WalkCycle on her model plays the steps and faces the way). Khelda, 28 Nov 2026.
            bool parked = ParkHelmet();
            bool steps = parked && _bauicaBody != null && _bauicaBody.IsPlaying &&
                         _bauicaBody.GetComponentInChildren<WalkCycle>(true) != null;
            // Without a place for the helmet, her body walks on Lia's A06 with it in her left hand.
            bool walks = !parked && _bauicaWalkMark != null && PlayBauica(_bauicaWalkTake, _bauicaWalkMark, _bauicaWalkStart);
            if (steps)
            {
                _bauicaBody.StopInPlace(_bauicaBody.transform);
                // Her hands held the helmet: at the cut they let go, instead of reaching for it on the seat.
                if (_bauicaHands != null)
                {
                    _bauicaHands.Hold(null, null);
                    _bauicaHands.Snap();
                }
            }
            else if (walks)
            {
                _bauicaBody.SetSpeed(_bauicaWalkSpeed);
            }
            else
            {
                if (_bauicaBody != null && _bauicaBody.IsPlaying)
                {
                    HideBauicaBody();
                    _bauica.gameObject.SetActive(true);
                }

                if (!parked) ReturnHelmet(true);
            }

            Cut(_toDoor);
            Transform walker = steps ? _bauicaBody.transform : walks ? null : _bauica;
            if (walker != null) StartCoroutine(Walk(walker, _toDoorPath, PathSpeed(walker.position, _toDoorPath, _toDoor.Seconds - 0.3f)));
            yield return HoldShot(_monoLineAt);
            _ui.Say("speaker.bauica_thought", "mono.n1.2", _ui.ReadingSeconds("mono.n1.2") + 0.6f);
            yield return HoldShot(_toDoor.Seconds - 0.45f);
            StartCoroutine(SwingDoor(-_swingInAngle, 0.4f));
            yield return HoldShot(_toDoor.Seconds);
        }

        private IEnumerator PenPass()
        {
            StopHelpers();
            SetDoor(0f);
            // She has put the helmet down off screen: it goes back to her hidden stand-in, unless it
            // waits on the scooter (CAM 02 still sees it there).
            if (_helmetHolder != HelmetHolder.Parked) ReturnHelmet(true);
            // Only hands in the insert: her stand-in waits, hidden, at her place behind the counter.
            Place(_bauica, _bauicaCounter);
            _bauica.gameObject.SetActive(false);
            _kate.Play(_penTake, _kateDesk, _penStart);
            _penHolder = PenHolder.Kate;
            // Her body's arm (A04B, sped up to Kate's tempo) takes the pen; without it, the grey hand.
            bool body = _bauicaPenMark != null && PlayBauica(_bauicaPenTake, _bauicaPenMark, _bauicaPenStart);
            _bauicaPens = body;
            _gripFixed = _signFixed = false;
            if (body) _bauicaBody.SetSpeed(_bauicaPenSpeed);
            Transform hand = body ? null : _bauicaHand;
            if (hand != null)
            {
                hand.gameObject.SetActive(true);
                AimArm(hand.position);
            }

            Cut(_insert);
            yield return HoldUntilTake(_kateSigns);
            if (_kateSignature != null) _kateSignature.SetActive(true);
            yield return HoldUntilTake(_bookPushFrom);
            if (_book != null)
                StartCoroutine(GlideLocal(_book, _bookRest, _bookRest + _book.parent.InverseTransformVector(_bookPush), _bookPushTo - _bookPushFrom));
            if (body)
            {
                yield return HoldUntilTake(_kateLetsGo);
                HandPenToBauica();
                yield return HoldUntilTake(PenKateSeconds(_penSignatureAt));
                if (_bauicaSignature != null) _bauicaSignature.SetActive(true);
                yield return HoldUntilTake(_penStart + _insert.Seconds);
                _bauicaPens = false;
                yield break;
            }

            yield return HoldUntilTake(_handReaches);
            if (hand != null && _pen != null)
                StartCoroutine(MoveHand(hand.position, _pen.position - _pen.up * 0.035f, _handGrips - _handReaches));
            yield return HoldUntilTake(_kateLetsGo);
            _penHolder = PenHolder.Bauica;
            yield return HoldUntilTake(_kateLetsGo + 0.15f);
            if (hand != null) StartCoroutine(MoveHand(hand.position, SignaturePoint(), _handSigns - _kateLetsGo - 0.15f));
            yield return HoldUntilTake(_handSigns);
            if (hand != null) StartCoroutine(Scribble(hand, 0.6f));
            yield return HoldUntilTake(_handSigns + 0.5f);
            if (_bauicaSignature != null) _bauicaSignature.SetActive(true);
            yield return HoldUntilTake(_handLifts);
            if (hand != null) StartCoroutine(MoveHand(hand.position, hand.position + new Vector3(0.12f, 0.16f, 0.12f), 0.6f));
            yield return HoldUntilTake(_penStart + _insert.Seconds);
        }

        private IEnumerator KateLeaves()
        {
            StopHelpers();
            if (_bauicaHand != null) _bauicaHand.gameObject.SetActive(false);
            LayPenOnBook();
            Place(_bauica, _bauicaCounter);
            // With her body, A05 carries the nod and the look back; the stand-in only turns.
            bool body = PlayBauica(_bauicaWatchTake, _bauicaCounter, _bauicaWatchStart);
            _bauica.gameObject.SetActive(!body);
            _kate.Play(_leaveTake, _kateLeave, _leaveStart);
            _doorFollowsKate = true;
            Cut(_counter, (_kateGone - _leaveStart) + _ui.ReadingSeconds("mono.n1.3") + 0.6f);

            yield return HoldUntilTake(_nod);
            Transform hips = _kate.Bone(HumanBodyBones.Hips);
            if (!body && hips != null) StartCoroutine(TurnTo(_bauica, hips.position, 0.5f));
            yield return HoldUntilTake(_bauicaLooksBack);
            if (!body && _roadAhead != null) StartCoroutine(TurnTo(_bauica, _roadAhead.position, 0.9f));
            // The door moves with her hand; where her legs or hips reach the leaf, they push it on.
            yield return HoldUntilTake(_doorPush);
            StartCoroutine(SwingDoor(_swingOutAngle, _doorOpenSeconds, true));
            yield return HoldUntilTake(_doorShut);
            StartCoroutine(SwingDoor(0f, _doorShutSeconds));
            yield return HoldUntilTake(_kateGone);
            _ui.Say("speaker.bauica_thought", "mono.n1.3", _ui.ReadingSeconds("mono.n1.3") + 0.6f);
            yield return HoldShot(_shotSeconds);
            _doorFollowsKate = false;
            _kate.Stop();
            ShowKateBag(false);
            _kate.gameObject.SetActive(false);
        }

        private IEnumerator Cctv()
        {
            if (_cctvCamera == null) yield break;
            StopHelpers();
            SetDoor(0f);
            _shot = null;
            _shotStart = Time.time;
            StartFeed();
            // The recorder's own 4:3 picture, without the film bars.
            _ui.SetCinematic(false);
            if (_bauicaAlone != null) Place(_bauica, _bauicaAlone);
            // A07 holds one pose here (toward the attendant); the last shot picks the take up later on.
            if (_bauicaAlone != null && PlayBauica(_bauicaAloneTake, _bauicaAlone, _bauicaCctvPose)) _bauicaBody.Freeze(true);

            const string bye = "line.intro.attendant_bye";
            // With his body, A10 carries the whole visit (the last steps up to the shop front, the
            // goodbye, the turn to go, his walk off in the last shot) and the lines land where Lia
            // said them; his stand-in waits on the mark, so nothing moves him twice.
            if (PlayAttendantOnMark(_attendantByeTake, _attendantByeMark, _attendantByeStart))
            {
                _attendantBody.FreezeAt(_attendantByeHold);
                yield return HoldUntilAttendant(_attendantByeBeats.x);
                _micOn = true;
                if (!_skipped) _ui.Say(AttendantSpeaker, bye, _ui.ReadingSeconds(bye) + 1.2f);
                yield return HoldUntilAttendant(_attendantByeBeats.y);
                _micOn = false;
                if (!_skipped) _ui.Say("speaker.bauica", "line.intro.bauica_yes", 2.2f);
                yield return HoldUntilAttendant(_attendantByeBeats.z);
                yield return Hold(_cctvTail);
                StopFeed();
                _ui.SetCinematic(true);
                yield break;
            }

            // He walks to the shop front, looks up at the counter and says goodbye; she answers off
            // screen. He turns to go just before the cut, so the last shot picks up his walk.
            if (_attendantToShop.Length > 0)
            {
                Place(_attendant, _attendantToShop[0]);
                Coroutine walk = StartCoroutine(Walk(_attendant, _attendantToShop, _walkSpeed, 1));
                yield return walk;
            }

            if (_bauicaAlone != null) yield return Hold(0.2f);
            if (_bauicaAlone != null && !_skipped) StartCoroutine(TurnTo(_attendant, _bauicaAlone.position, 0.5f));
            yield return Hold(0.5f);
            float reading = _ui.ReadingSeconds(bye);
            _micOn = true;
            if (!_skipped) _ui.Say(AttendantSpeaker, bye, reading + 1.2f);
            yield return Hold(reading * 0.85f);
            _micOn = false;
            if (!_skipped) _ui.Say("speaker.bauica", "line.intro.bauica_yes", 2.2f);
            yield return Hold(0.7f);
            if (_attendantAway.Length > 0) StartCoroutine(Walk(_attendant, _attendantAway, _walkSpeed));
            yield return Hold(_cctvTail);

            StopFeed();
            _ui.SetCinematic(true);
        }

        private IEnumerator Alone()
        {
            StopHelpers();
            Place(_bauica, _bauicaAlone);
            bool body = _bauicaBody != null && _bauicaAloneTake.IsSet;
            if (body && _bauicaBody.Current == _bauicaAloneTake)
            {
                // Same take as on CAM 02: jump to her watching him go (the cut hides the jump).
                _bauicaBody.Seek(_bauicaAloneStart);
                _bauicaBody.Freeze(false);
            }
            else if (body)
            {
                body = PlayBauica(_bauicaAloneTake, _bauicaAlone, _bauicaAloneStart);
            }

            Cut(_alone);
            // He carries on from where CAM 02 left him and walks out of frame left (on his body,
            // A10 keeps playing: its own steps take him off to the left, so the stand-in stays put).
            bool attendantWalks = _attendantBody != null && _attendantByeTake.IsSet && _attendantBody.Current == _attendantByeTake;
            if (!attendantWalks && _attendantOut.Length > 0) StartCoroutine(Walk(_attendant, _attendantOut, _walkSpeed));

            // She watches him go, then stares ahead (previs v3); the title cuts in on the track out.
            // With her body, A07 does both: Lia watches to her right, then looks back at the road.
            yield return HoldShot(0.3f);
            if (!body) StartCoroutine(Watch(_bauica, _attendant, 1.9f));
            yield return HoldShot(2.3f);
            if (!body && _roadAhead != null) StartCoroutine(TurnTo(_bauica, _roadAhead.position, 0.8f));
            yield return HoldShot(_titleAt);
            _titleOn = true;
            _dim = _titleDim;
            WashYourHands.Audio.GameSfx.Play("mus_title_dung_1"); // Sound pass (sfx-spec §2.9): the title cuts in.
            yield return HoldShot(_blackAt);
            _black = true;
            WashYourHands.Audio.GameSfx.Play("mus_title_dung_2"); // Sound pass: the hard cut to black (D8).
            yield return HoldShot(_titleGoneAt);
            _titleOn = false;
            yield return HoldShot(_alone.Seconds);
        }

        /// <summary>
        /// Plays a Bauica take on her cutscene body at <paramref name="anchor"/> and hides the grey
        /// stand-in. False (stand-in kept, body hidden) when there is no body or the take is empty.
        /// </summary>
        private bool PlayBauica(MocapTake take, Transform anchor, float startSeconds)
        {
            if (_bauicaBody == null || take == null || !take.IsSet)
            {
                HideBauicaBody();
                return false;
            }

            _bauicaBody.Play(take, anchor, startSeconds);
            _bauica.gameObject.SetActive(false);
            // A new take starts on a cut: her hands are already where they belong, not travelling there.
            if (_bauicaHands != null) _bauicaHands.Snap();
            if (_bauicaFeet != null) _bauicaFeet.Snap();
            return true;
        }

        private void HideBauicaBody()
        {
            if (_bauicaBody == null) return;
            _bauicaBody.Stop();
            _bauicaBody.gameObject.SetActive(false);
        }

        /// <summary>
        /// Sets the attendant's stand-in on <paramref name="mark"/> and plays <paramref name="take"/>
        /// on his body from there. False (nothing changed) without a body, a clip or a mark: the
        /// stand-in then moves as before.
        /// </summary>
        private bool PlayAttendantOnMark(MocapTake take, Transform mark, float startSeconds)
        {
            if (_attendantBody == null || take == null || !take.IsSet || mark == null) return false;
            Place(_attendant, mark);
            _attendantBody.Play(take, mark, startSeconds);
            return true;
        }

        /// <summary>Ends the attendant's take (his body goes back to its sweep loop) and puts the broom back.</summary>
        private void StopAttendant()
        {
            if (_attendantBody != null) _attendantBody.Stop();
            if (_broom != null && _restKnown) _broom.SetLocalPositionAndRotation(_broomRestPos, _broomRest);
        }

        /// <summary>While A10 plays, the broom hangs from his left hand, turned the way he faces.</summary>
        private void CarryBroom()
        {
            if (_broom == null || _attendantBody == null || !_attendantByeTake.IsSet || _attendantBody.Current != _attendantByeTake) return;
            Transform hand = _attendantBody.Bone(HumanBodyBones.LeftHand);
            Vector3 forward = _attendantBody.BodyForward;
            if (hand == null || forward.sqrMagnitude < 0.0001f) return;
            _broom.SetPositionAndRotation(hand.position, Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(_broomCarryEuler));
        }

        /// <summary>Waits until the attendant's take reaches <paramref name="seconds"/> (skippable like any hold).</summary>
        private IEnumerator HoldUntilAttendant(float seconds)
        {
            float wait = seconds - _attendantBody.Seconds;
            if (wait > 0f) yield return Hold(wait);
        }

        private void Finish(bool placePlayer)
        {
            StopAllCoroutines();
            EndRoad();
            if (_visor != null) SetVisor(1f);
            _shot = null;
            StopFeed();
            if (_cameraKnown)
            {
                _camera.transform.SetPositionAndRotation(_cameraHomePos, _cameraHomeRot);
                _camera.fieldOfView = _cameraHomeFov;
                _camera.nearClipPlane = _cameraHomeNear;
                _camera.clearFlags = _cameraHomeClear;
                _camera.backgroundColor = _cameraHomeBackground;
                _camera.enabled = _cameraHomeEnabled;
            }

            if (_kate != null)
            {
                _kate.Stop();
                ShowKateBag(false);
                _kate.gameObject.SetActive(false);
            }

            HideBauicaBody();
            ReturnHelmet(false);
            StopAttendant();
            _doorFollowsKate = false;
            SetDoor(0f);
            _riding = false;
            CarryBauica();
            _sweeping = false;
            if (_cast != null) _cast.SetActive(false);
            _ui.SetCinematic(false);
            _ui.SetSkipProgress(0f);
            _dim = 0f;
            _titleOn = false;
            _black = true;
            if (placePlayer && _playerStart != null) _player.PlaceAt(_playerStart.position, _playerStart.eulerAngles.y);
            if (_locked)
            {
                _player.EndScripted();
                _locked = false;
            }

            _running = false;
        }

        // ------------------------------------------------------------------ helpers

        private void RememberRest()
        {
            if (_restKnown) return;
            _restKnown = true;
            if (_broom != null)
            {
                _broomRest = _broom.localRotation;
                _broomRestPos = _broom.localPosition;
            }

            if (_helmet != null)
            {
                _helmetOnHead = _helmet.localPosition;
                _helmetOnHeadRot = _helmet.localRotation;
            }

            if (_book != null)
            {
                _bookRest = _book.localPosition;
                _bookRestRot = _book.localRotation;
            }

            if (_swingDoorHinge != null)
            {
                _doorClosed = _swingDoorHinge.localRotation;
                // Which way the closed leaf points from the hinge, in the hinge's own axes.
                Renderer leaf = _swingDoorHinge.GetComponentInChildren<Renderer>();
                if (leaf != null)
                {
                    Vector3 local = _swingDoorHinge.InverseTransformPoint(leaf.bounds.center);
                    local.y = 0f;
                    if (local.sqrMagnitude > 0.0001f) _doorLeafLocal = local.normalized;
                }
            }
        }

        /// <summary>Stops the moves of the last shot (people keep where they are).</summary>
        private void StopHelpers()
        {
            StopAllCoroutines();
            _micOn = false;
        }

        /// <summary>While she rides, her body's walk stays off: it moves with the bike, her legs do not step.</summary>
        private void CarryBauica()
        {
            if (_bauicaBody == null) return;
            if (_bauicaWalkCycle == null) _bauicaWalkCycle = _bauicaBody.GetComponentInChildren<WalkCycle>(true);
            if (_bauicaWalkCycle != null) _bauicaWalkCycle.Carried = _riding;
        }

        /// <summary>
        /// Kate's bag shows in the intro: she is going home at the end of her shift (Khelda, 28 Nov
        /// 2026, "Ya, intro saja"). The same body plays Day 2, where she is on shift and her bag stays in
        /// her locker (playtest #5, 27 Nov), so it is hidden again when she leaves. The morning endings
        /// show it again while she walks in from home (LastNightDirector.ShowKateBag, playtest no. 22).
        /// </summary>
        private void ShowKateBag(bool on)
        {
            if (_kate == null) return;
            if (_kateBag == null) _kateBag = _kate.GetComponentInChildren<CarriedBag>(true);
            if (_kateBag != null) _kateBag.gameObject.SetActive(on);
        }

        private void Cut(CameraMove move) => Cut(move, move.Seconds);

        private void Cut(CameraMove move, float seconds)
        {
            _shot = move;
            _shotStart = Time.time;
            _shotSeconds = seconds;
            ApplyCamera();
        }

        private void LateUpdate()
        {
            if (!_running) return;
            // On the bike she is carried: her legs must not step as it slows to park (Khelda, 28 Nov 2026).
            CarryBauica();
            if (_roadRiding)
            {
                UpdateRoad();
            }
            else if (_riding)
            {
                FollowSeat();
                // Her body rides on the bike: its root follows the mark under the seat.
                if (_bauicaBody != null && _bauicaRideMark != null && _bauicaBody.Current == _bauicaRideTake)
                    Place(_bauicaBody.transform, _bauicaRideMark);
            }

            UpdateHelmet();
            AimBauicaHands();
            WearWatch();
            FitPenArm();
            // His body holds the broom in both hands; only the grey stand-in has it swung by code.
            if (!HoldBroom() && _sweeping && _broom != null)
                _broom.localRotation = _broomRest * Quaternion.Euler(0f, Mathf.Sin(Time.time * 5.2f) * 22f, 0f);
            CarryBroom();
            UpdatePen();
            if (_doorFollowsKate) TurnDoor(Mathf.Min(Mathf.Max(_doorScripted, DoorClearance(_doorAngle)), _doorMaxAngle));
            if (_roadShot != RoadShot.None) ApplyRoadCamera();
            else ApplyCamera();
            if (_cctvOn && Time.time >= _nextFrame) GrabFrame();
        }

        private void FollowSeat()
        {
            if (_seat != null) _bauica.SetPositionAndRotation(_seat.position, _seat.rotation);
        }

        /// <summary>The shot's glide at this moment, with a hand-held drift on top (level horizon, no roll).</summary>
        private void ApplyCamera()
        {
            if (_shot == null || _shot.From == null || _camera == null) return;
            float u = Mathf.Clamp01((Time.time - _shotStart) / Mathf.Max(0.1f, _shotSeconds));
            float e = Mathf.SmoothStep(0f, 1f, u);
            Transform to = _shot.To != null ? _shot.To : _shot.From;
            Vector3 pos;
            if (_shot.Pivot != null)
            {
                Vector3 pivot = _shot.Pivot.position;
                pos = pivot + Vector3.Slerp(_shot.From.position - pivot, to.position - pivot, e);
            }
            else
            {
                pos = Vector3.Lerp(_shot.From.position, to.position, e);
            }

            // An arc keeps its eye on the pivot; a glide turns from one framing to the other.
            Quaternion rot = _shot.Pivot != null && (_shot.Pivot.position - pos).sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(_shot.Pivot.position - pos, Vector3.up)
                : Quaternion.Slerp(_shot.From.rotation, to.rotation, e);
            float t = Time.time * _handheldSpeed;
            float Noise(float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f;
            // Settings (front-end shell, 26 Nov): Camera shake scales the hand-held amplitude only
            // (Off = static horizon); the move, the 35 mm lens and the framing are unchanged.
            float amount = _shot.Handheld * WashYourHands.Shell.GameSettings.CameraShakeMultiplier;
            Vector3 drift = new Vector3(Noise(3.1f), Noise(17.7f), 0f) * (_handheldMetres * amount);
            Quaternion sway = Quaternion.Euler(Noise(41.3f) * _handheldDegrees * amount, Noise(59.9f) * _handheldDegrees * amount, 0f);
            _camera.transform.SetPositionAndRotation(pos + rot * drift, rot * sway);
            ApplyLens();
        }

        private void UpdatePen()
        {
            if (_pen == null) return;
            if (_penHolder == PenHolder.Kate)
            {
                if (PenInHand(_kate, out Vector3 pos, out Quaternion rot)) _pen.SetPositionAndRotation(pos, rot);
            }
            else if (_penHolder == PenHolder.Bauica && _bauicaPens && PenInHand(_bauicaBody, out Vector3 pos, out Quaternion rot))
            {
                // Out of Kate's fingers into hers: the pen settles in her grip instead of jumping.
                float k = Mathf.SmoothStep(0f, 1f, (Time.time - _penHandedAt) / _penHandover);
                if (k < 1f)
                {
                    pos = Vector3.Lerp(_penHandFrom, pos, k);
                    rot = Quaternion.Slerp(_penHandFromRot, rot, k);
                }

                _pen.SetPositionAndRotation(pos, rot);
            }
            else if (_penHolder == PenHolder.Bauica && _bauicaHand != null)
            {
                Vector3 forward = _bauicaHand.forward;
                Vector3 up = Vector3.Slerp(forward, Vector3.down, 0.45f).normalized;
                _pen.position = _bauicaHand.position + Vector3.down * 0.012f;
                _pen.rotation = Quaternion.FromToRotation(Vector3.up, -up);
            }
        }

        // The ballpoint (Mesh_Pena_Ballpoint) is 14 cm long, pivot in the middle, tip at its -y end;
        // fingers pinch it 2 cm from the tip.
        private const float PenHalfLength = 0.07f;
        private const float PenGripFromTip = 0.02f;
        private static readonly Vector3[] PenRing = new Vector3[7];

        /// <summary>
        /// The pen held in a body's right hand: through the ring of its thumb and index finger, pinched near
        /// the tip and rising over the web of the hand (<see cref="PropHold.PenInRing"/>). A body without
        /// finger bones holds it at the index knuckle, its tip toward the fingers.
        /// </summary>
        private static bool PenInHand(MocapActor actor, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (actor == null) return false;
            Transform hand = actor.Bone(HumanBodyBones.RightHand);
            Transform index = actor.Bone(HumanBodyBones.RightIndexProximal);
            if (hand == null || index == null) return false;
            Vector3 along = (index.position - hand.position).normalized;
            Vector3 tipHint = Vector3.Slerp(along, Vector3.down, 0.35f).normalized;

            Transform indexMid = actor.Bone(HumanBodyBones.RightIndexIntermediate);
            Transform indexEnd = actor.Bone(HumanBodyBones.RightIndexDistal);
            Transform thumbBase = actor.Bone(HumanBodyBones.RightThumbProximal);
            Transform thumbMid = actor.Bone(HumanBodyBones.RightThumbIntermediate);
            Transform thumbEnd = actor.Bone(HumanBodyBones.RightThumbDistal);
            if (indexMid == null || indexEnd == null || thumbBase == null || thumbMid == null || thumbEnd == null)
            {
                position = index.position + along * 0.01f + Vector3.down * 0.012f;
                rotation = Quaternion.FromToRotation(Vector3.up, -tipHint);
                return true;
            }

            Vector3 indexTip = FingerTip(indexMid, indexEnd);
            Vector3 thumbTip = FingerTip(thumbMid, thumbEnd);
            PenRing[0] = index.position;
            PenRing[1] = indexMid.position;
            PenRing[2] = indexEnd.position;
            PenRing[3] = indexTip;
            PenRing[4] = thumbTip;
            PenRing[5] = thumbEnd.position;
            PenRing[6] = thumbMid.position;
            Vector3 web = Vector3.Lerp(index.position, thumbBase.position, 0.4f);
            PropHold.PenInRing(PenRing, (indexTip + thumbTip) * 0.5f, web, tipHint, PenGripFromTip, PenHalfLength,
                out position, out Vector3 tip);
            rotation = Quaternion.FromToRotation(Vector3.up, -tip);
            return true;
        }

        /// <summary>A fingertip: past the last joint by most of the middle bone's length.</summary>
        private static Vector3 FingerTip(Transform middle, Transform last) =>
            last.position + (last.position - middle.position) * 0.8f;

        private void HandPenToBauica()
        {
            if (_pen != null)
            {
                _penHandFrom = _pen.position;
                _penHandFromRot = _pen.rotation;
            }

            _penHandedAt = Time.time;
            _penHolder = PenHolder.Bauica;
        }

        /// <summary>Kate's take second (A04) at which her body's A04B reaches <paramref name="bauicaSeconds"/>.</summary>
        private float PenKateSeconds(float bauicaSeconds) =>
            _penStart + (bauicaSeconds - _bauicaPenStart) / _bauicaPenSpeed;

        /// <summary>
        /// The insert with her body: Lia took the pen from a mug and signed at her own table, so the
        /// take's hand misses the game's pen and book by a few centimetres. Only her arm is in frame,
        /// so the whole body slides under it: while her hand reaches, it eases onto the pen in Kate's
        /// fingers; while she carries the pen, onto the signing line; when she lifts, back to the mark.
        /// </summary>
        private void FitPenArm()
        {
            if (!_bauicaPens || _bauicaBody == null || _bauicaPenMark == null || _bauicaBody.Current != _bauicaPenTake) return;
            Transform index = _bauicaBody.Bone(HumanBodyBones.RightIndexProximal);
            if (index == null) return;
            float t = _bauicaBody.Seconds;
            Vector3 mark = _bauicaPenMark.position;
            // Where her finger would be on the mark, without this frame's slide.
            Vector3 free = index.position - (_bauicaBody.transform.position - mark);
            Vector3 nudge = Vector3.zero;
            if (t >= _penReach.x && t < _penReach.y)
            {
                nudge = (GripPoint() - free) * Ease(_penReach, t);
            }
            else if (t >= _penReach.y && t < _penToBook.x)
            {
                if (!_gripFixed) { _gripNudge = GripPoint() - free; _gripFixed = true; }
                nudge = _gripNudge;
            }
            else if (t >= _penToBook.x && t < _penToBook.y)
            {
                nudge = Vector3.Lerp(_gripNudge, SignaturePoint() - free, Ease(_penToBook, t));
            }
            else if (t >= _penToBook.y && t < _penLift.y)
            {
                if (!_signFixed) { _signNudge = SignaturePoint() - free; _signFixed = true; }
                nudge = t < _penLift.x ? _signNudge : Vector3.Lerp(_signNudge, Vector3.zero, Ease(_penLift, t));
            }

            _bauicaBody.transform.position = mark + nudge;
        }

        /// <summary>
        /// Where her finger takes the pen: beside Kate's (Kate holds it by the middle), on the side
        /// toward her own shoulder, so the two hands meet without passing through each other.
        /// </summary>
        private Vector3 GripPoint()
        {
            if (_pen == null) return Vector3.zero;
            Transform shoulder = _bauicaBody != null ? _bauicaBody.Bone(HumanBodyBones.RightUpperArm) : null;
            Vector3 toHer = shoulder != null ? shoulder.position - _pen.position : Vector3.zero;
            toHer.y = 0f;
            return _pen.position + toHer.normalized * _penGripAlong + Vector3.up * 0.012f;
        }

        private static float Ease(Vector2 window, float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(window.x, window.y, t));

        private void LayPenOnBook()
        {
            _penHolder = PenHolder.None;
            if (_pen == null || _book == null) return;
            // Left lying on the page by her signature.
            Vector3 by = _bauicaSignature != null ? _bauicaSignature.transform.position : _book.position;
            _pen.position = by + new Vector3(-0.06f, 0.006f, -0.03f);
            _pen.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0.35f, 0f, -1f).normalized);
        }

        /// <summary>
        /// Where Bauica's hand signs: just above the "Received by" line, the pen ending on the last
        /// letters of her name (the open handover book writes the name from 6 mm into the line).
        /// </summary>
        private Vector3 SignaturePoint()
        {
            Transform line = _bauicaSignature != null ? _bauicaSignature.transform : _kateSignature != null ? _kateSignature.transform : _book;
            return line != null ? line.position + new Vector3(-0.035f, 0.05f, 0.03f) : Vector3.zero;
        }

        private void AimArm(Vector3 handPosition)
        {
            if (_bauicaHand == null) return;
            _bauicaHand.position = handPosition;
            if (_handElbow == null) return;
            Vector3 along = handPosition - _handElbow.position;
            if (along.sqrMagnitude > 0.0001f) _bauicaHand.rotation = Quaternion.LookRotation(along.normalized, Vector3.up);
        }

        private IEnumerator MoveHand(Vector3 from, Vector3 to, float seconds)
        {
            seconds = Mathf.Max(0.05f, seconds);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                AimArm(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
                yield return null;
            }

            AimArm(to);
        }

        private IEnumerator Scribble(Transform hand, float seconds)
        {
            Vector3 start = hand.position;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                AimArm(start + new Vector3(-0.05f * k, 0f, Mathf.Sin(k * Mathf.PI * 6f) * 0.006f));
                yield return null;
            }
        }

        private IEnumerator HelmetOff(float seconds)
        {
            if (_helmet == null || _helmetInHand == null) yield break;
            Vector3 from = _helmet.localPosition;
            Quaternion fromRot = _helmet.localRotation;
            Vector3 lift = from + new Vector3(0f, 0.18f, 0.05f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Vector3 a = Vector3.Lerp(from, lift, k);
                Vector3 b = Vector3.Lerp(lift, _helmetInHand.localPosition, k);
                _helmet.localPosition = Vector3.Lerp(a, b, k);
                _helmet.localRotation = Quaternion.Slerp(fromRot, _helmetInHand.localRotation, k);
                yield return null;
            }

            _helmet.SetLocalPositionAndRotation(_helmetInHand.localPosition, _helmetInHand.localRotation);
        }

        /// <summary>Leaves the helmet on the scooter at <see cref="_helmetParkMark"/>; false without one.</summary>
        private bool ParkHelmet()
        {
            if (_helmet == null || _helmetParkMark == null) return false;
            _helmet.SetParent(_helmetParkMark, false);
            _helmet.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            _helmetHolder = HelmetHolder.Parked;
            return true;
        }

        /// <summary>Puts the helmet back on the stand-in: on its head, or in its hand.</summary>
        private void ReturnHelmet(bool inHand)
        {
            _helmetHolder = HelmetHolder.StandIn;
            if (_helmet == null) return;
            if (_helmet.parent != _bauica) _helmet.SetParent(_bauica, false);
            if (inHand && _helmetInHand != null)
                _helmet.SetLocalPositionAndRotation(_helmetInHand.localPosition, _helmetInHand.localRotation);
            else
                _helmet.SetLocalPositionAndRotation(_helmetOnHead, _helmetOnHeadRot);
        }

        /// <summary>
        /// While her body plays A02 or A03 the helmet follows it: on the head, then in both hands as
        /// she lifts it off, then in her left hand alone (the seconds in <see cref="_helmetGrip"/>).
        /// Each hand-over keeps the helmet where it is, so it never jumps.
        /// </summary>
        private void UpdateHelmet()
        {
            if (_helmet == null || _bauicaBody == null || !_bauicaBody.IsPlaying) return;
            MocapTake take = _bauicaBody.Current;
            HelmetHolder want;
            if (take == _bauicaRideTake || take == _roadLoopTake || take == _roadWatchTake)
            {
                want = HelmetHolder.Head;
            }
            else if (take == _bauicaGreetTake)
            {
                float t = _bauicaBody.Seconds;
                // With a place for it on the scooter, both hands keep it to the cut (ToDoor parks it).
                want = t < _helmetGrip.x ? HelmetHolder.Head
                    : t < _helmetLift.z ? HelmetHolder.Lifting
                    : t < _helmetGrip.y || _helmetParkMark != null ? HelmetHolder.Hands
                    : HelmetHolder.LeftHand;
            }
            else if (take == _bauicaWalkTake && _bauicaWalkTake.IsSet)
            {
                want = HelmetHolder.LeftHand;
            }
            else
            {
                return;
            }

            if (_helmet.parent != _cast.transform) _helmet.SetParent(_cast.transform, true);
            if (want != _helmetHolder)
            {
                // Picked up without being seen on her head first: start from where it would sit there.
                if ((want == HelmetHolder.Hands || want == HelmetHolder.Lifting) &&
                    _helmetHolder != HelmetHolder.Head && _helmetHolder != HelmetHolder.Lifting) PlaceHelmetOnHead();
                // The hands take the helmet where the take's hands are at the grab; from then on
                // they stay on those spots of the helmet (AimBauicaHands).
                if (want == HelmetHolder.Lifting || (want == HelmetHolder.Hands && _helmetHolder != HelmetHolder.Lifting))
                    GripHelmetWhereHandsAre();
                HelmetHolder frame = want == HelmetHolder.Lifting ? HelmetHolder.Hands : want;
                if (want != HelmetHolder.Head && HelmetFrame(frame, out Vector3 grabAt, out Quaternion grabTurn))
                {
                    Quaternion inverse = Quaternion.Inverse(grabTurn);
                    _helmetRelPos = inverse * (_helmet.position - grabAt);
                    _helmetRelRot = inverse * _helmet.rotation;
                }

                _helmetHolder = want;
            }

            if (_helmetHolder == HelmetHolder.Head)
            {
                PlaceHelmetOnHead();
            }
            else if (_helmetHolder == HelmetHolder.Lifting)
            {
                LiftHelmet(_bauicaBody.Seconds);
            }
            else if (HelmetFrame(_helmetHolder, out Vector3 at, out Quaternion turn))
            {
                _helmet.SetPositionAndRotation(at + turn * _helmetRelPos, turn * _helmetRelRot);
                KeepHelmetOffHead();
            }
        }

        /// <summary>
        /// A03 between the grab and the carry: the helmet rises straight off her head until it is
        /// clear, comes round in front of her face, then eases into where her hands carry it. Her
        /// hands follow it (<see cref="AimBauicaHands"/>), not the other way round.
        /// </summary>
        private void LiftHelmet(float t)
        {
            Transform head = _bauicaBody.Bone(HumanBodyBones.Head);
            if (head == null) return;
            Vector3 up = head.up;
            Vector3 facing = Vector3.ProjectOnPlane(_bauicaBody.BodyForward, up);
            if (facing.sqrMagnitude < 0.0001f) facing = Vector3.ProjectOnPlane(head.forward, up);
            if (facing.sqrMagnitude < 0.0001f) return;
            Quaternion frame = Quaternion.LookRotation(facing.normalized, up);

            float clear = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_helmetGrip.x, _helmetLift.x, t));
            float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_helmetLift.x, _helmetLift.y, t));
            Vector3 offset = Vector3.Lerp(Vector3.Lerp(Vector3.zero, _helmetClearOffset, clear), _helmetFrontOffset, front);
            float tilt = Mathf.Lerp(Mathf.Lerp(0f, _helmetTilt.x, clear), _helmetTilt.y, front);

            Vector3 position = head.position + head.rotation * _helmetHeadOffset + frame * offset;
            Quaternion rotation = Quaternion.AngleAxis(tilt, frame * Vector3.right) * head.rotation * Quaternion.Euler(_helmetHeadEuler);

            // Then down into her hands' carry, the same hold the next part keeps.
            float carry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_helmetLift.y, _helmetLift.z, t));
            if (carry > 0f && HelmetFrame(HelmetHolder.Hands, out Vector3 at, out Quaternion turn))
            {
                position = Vector3.Lerp(position, at + turn * _helmetRelPos, carry);
                rotation = Quaternion.Slerp(rotation, turn * _helmetRelRot, carry);
            }

            _helmet.SetPositionAndRotation(position, rotation);
            if (t >= _helmetLift.x) KeepHelmetOffHead();
        }

        /// <summary>Moves the helmet's two hold goals (its children) onto her hands as the take has them now.</summary>
        private void GripHelmetWhereHandsAre()
        {
            if (_bauicaHands == null) return;
            if (_helmetHoldLeft != null && _bauicaHands.Pose(true, out Vector3 lp, out Vector3 lf, out Vector3 lb))
                _helmetHoldLeft.transform.SetPositionAndRotation(lp, Quaternion.LookRotation(lf, lb));
            if (_helmetHoldRight != null && _bauicaHands.Pose(false, out Vector3 rp, out Vector3 rf, out Vector3 rb))
                _helmetHoldRight.transform.SetPositionAndRotation(rp, Quaternion.LookRotation(rf, rb));
        }

        /// <summary>
        /// Once the helmet is off, its centre never comes closer than <see cref="_helmetKeepOut"/>
        /// to the line from her neck to the middle of her head: it slides round her face instead of
        /// passing through it.
        /// </summary>
        private void KeepHelmetOffHead()
        {
            Transform head = _bauicaBody.Bone(HumanBodyBones.Head);
            Transform neck = _bauicaBody.Bone(HumanBodyBones.Neck);
            if (head == null || _helmetKeepOut <= 0f) return;
            Vector3 top = head.position + head.up * 0.1f;
            Vector3 bottom = neck != null ? neck.position : head.position - head.up * 0.1f;
            Vector3 centre = _helmet.position;
            Vector3 line = top - bottom;
            float along = line.sqrMagnitude > 0.000001f ? Mathf.Clamp01(Vector3.Dot(centre - bottom, line) / line.sqrMagnitude) : 0f;
            Vector3 nearest = bottom + line * along;
            Vector3 away = centre - nearest;
            if (away.sqrMagnitude >= _helmetKeepOut * _helmetKeepOut) return;
            Vector3 push = away.sqrMagnitude > 0.000001f ? away.normalized : _bauicaBody.BodyForward;
            _helmet.position = nearest + push * _helmetKeepOut;
        }

        /// <summary>
        /// Where her body's hands belong for the take it plays: the grips while she rides, the
        /// counter top while she leans on it, the helmet while she holds it. A hand the take lifts
        /// away on purpose (the watch, the visor) lets go by itself (<see cref="HandGoal.LetGoBeyond"/>).
        /// </summary>
        private void AimBauicaHands()
        {
            if (_bauicaHands == null || _bauicaBody == null) return;
            if (!_bauicaBody.IsPlaying)
            {
                // No take (her idle or the walk): nothing to hold, so her hands follow the body.
                _bauicaHands.Hold(null, null);
                return;
            }

            MocapTake take = _bauicaBody.Current;
            HandGoal left = null;
            HandGoal right = null;
            bool riding = take == _roadLoopTake || take == _roadWatchTake || take == _bauicaRideTake;
            if (_bauicaFeet != null) _bauicaFeet.Plant(riding ? _bikeFloor : null, _bikeFloorHalfSize);
            if (riding)
            {
                left = _gripLeft;
                right = _gripRight;
                // A01: her left hand leaves the grip to read the watch, then to pull the visor down.
                float t = _bauicaBody.Seconds;
                if (take == _roadWatchTake && t >= _watchHandOff.x && t < _watchHandOff.y) left = null;
            }
            else if (take == _bauicaWatchTake || take == _bauicaAloneTake)
            {
                left = right = _counterTop;
            }
            else if (take == _bauicaGreetTake || take == _bauicaWalkTake)
            {
                if (_helmetHolder == HelmetHolder.Lifting || _helmetHolder == HelmetHolder.Hands)
                {
                    left = _helmetHoldLeft;
                    right = _helmetHoldRight;
                }
                else if (_helmetHolder == HelmetHolder.LeftHand)
                {
                    left = _helmetHoldLeft;
                }
            }

            _bauicaHands.Hold(left, right);
        }

        /// <summary>
        /// His body holds the broom: the handle runs through both his fists, slid along them until
        /// the bristles touch the ground, but never so far that his higher fist leaves the top of the
        /// handle (<see cref="PropHold.BroomSlide"/>; the broom used to be swung by code beside his hands).
        /// False when there is no body to hold it (the stand-in's broom is swung as before) or while
        /// A10 carries it in one hand (<see cref="CarryBroom"/>).
        /// </summary>
        private bool HoldBroom()
        {
            if (_broom == null || _attendantBody == null || !_attendantBody.isActiveAndEnabled) return false;
            if (_attendantByeTake.IsSet && _attendantBody.Current == _attendantByeTake) return false;
            if (!Fist(HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, out Vector3 left) ||
                !Fist(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, out Vector3 right)) return false;

            Vector3 high = left.y >= right.y ? left : right;
            Vector3 low = left.y >= right.y ? right : left;
            Vector3 axis = high - low;
            // Hands together: no line to put the handle on; it keeps its last hold.
            if (axis.magnitude < 0.06f) return true;
            // Lia's fists sit close on the handle, so their line can lie almost flat; a sweeping
            // broom leans between 50° and 80°, keeping the way the take points it.
            Vector3 flat = Vector3.ProjectOnPlane(axis, Vector3.up);
            if (flat.sqrMagnitude < 0.000001f) flat = _attendantBody.BodyForward;
            float rise = Mathf.Clamp(Mathf.Atan2(axis.y, flat.magnitude) * Mathf.Rad2Deg, _broomLean.x, _broomLean.y) * Mathf.Deg2Rad;
            axis = (flat.normalized * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise)).normalized;

            Vector3 middle = (high + low) * 0.5f;
            float groundSlide = (_attendant.position.y - middle.y) / axis.y + _broomLength;
            float slide = PropHold.BroomSlide(groundSlide, Vector3.Dot(high - middle, axis), _broomTopReach, _broomGripMargin, 0.45f);
            Vector3 pivot = middle + axis * slide;

            Vector3 lean = Vector3.ProjectOnPlane(axis, Vector3.up);
            Vector3 across = lean.sqrMagnitude > 0.0001f ? Vector3.Cross(Vector3.up, lean) : Vector3.Cross(Vector3.up, _attendantBody.BodyForward);
            if (across.sqrMagnitude < 0.0001f) return true;
            across.Normalize();
            Vector3 localAxis = _broomHandleAxis.normalized;
            Vector3 localFront = Vector3.Cross(Vector3.right, localAxis).normalized;
            Quaternion turn = Quaternion.LookRotation(Vector3.Cross(across, axis), axis) * Quaternion.Inverse(Quaternion.LookRotation(localFront, localAxis));
            _broom.SetPositionAndRotation(pivot, turn);
            return true;
        }

        /// <summary>The middle of one of the attendant's fists: halfway from the wrist to the middle knuckle.</summary>
        private bool Fist(HumanBodyBones wrist, HumanBodyBones knuckle, out Vector3 point)
        {
            Transform w = _attendantBody.Bone(wrist);
            Transform k = _attendantBody.Bone(knuckle);
            point = w != null ? (k != null ? Vector3.Lerp(w.position, k.position, 0.6f) : w.position) : Vector3.zero;
            return w != null;
        }

        private void PlaceHelmetOnHead()
        {
            Transform head = _bauicaBody.Bone(HumanBodyBones.Head);
            if (head == null) return;
            _helmet.SetPositionAndRotation(head.position + head.rotation * _helmetHeadOffset,
                head.rotation * Quaternion.Euler(_helmetHeadEuler));
        }

        /// <summary>
        /// Where a hand-held helmet is carried from: her left hand, or the point between both hands
        /// turned with the line from her left hand to her right.
        /// </summary>
        private bool HelmetFrame(HelmetHolder holder, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            Transform left = _bauicaBody.Bone(HumanBodyBones.LeftHand);
            if (left == null) return false;
            if (holder == HelmetHolder.LeftHand)
            {
                position = left.position;
                rotation = left.rotation;
                return true;
            }

            Transform right = _bauicaBody.Bone(HumanBodyBones.RightHand);
            if (right == null) return false;
            Vector3 across = right.position - left.position;
            if (across.sqrMagnitude < 0.0001f) return false;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, across.normalized);
            if (up.sqrMagnitude < 0.0001f) return false;
            position = (left.position + right.position) * 0.5f;
            rotation = Quaternion.LookRotation(Vector3.Cross(across, up).normalized, up.normalized);
            return true;
        }

        /// <summary>Sets the angle the director asks for (positive swings out to the street).</summary>
        private void SetDoor(float angle)
        {
            _doorScripted = angle;
            TurnDoor(angle);
        }

        private void TurnDoor(float angle)
        {
            _doorAngle = angle;
            if (_swingDoorHinge != null) _swingDoorHinge.localRotation = _doorClosed * Quaternion.Euler(0f, angle, 0f);
        }

        /// <summary>
        /// Swings the door from where it is. <paramref name="pushed"/>: it moves at once and slows down,
        /// like a door a hand shoves; otherwise it eases in and out (the spring hinge, or Bauica's hand).
        /// </summary>
        private IEnumerator SwingDoor(float toAngle, float seconds, bool pushed = false)
        {
            if (_swingDoorHinge == null) yield break;
            float from = _doorAngle;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                float k = pushed ? 1f - (1f - u) * (1f - u) * (1f - u) : Mathf.SmoothStep(0f, 1f, u);
                SetDoor(Mathf.Lerp(from, toAngle, k));
                yield return null;
            }

            SetDoor(toAngle);
        }

        /// <summary>
        /// The least swing-out angle that keeps the leaf off Kate: a part of her touching the leaf's
        /// inner face pushes it further, a part already past the leaf lets it close. float.MinValue
        /// while nothing of her touches it.
        /// </summary>
        private float DoorClearance(float angle)
        {
            float need = float.MinValue;
            if (_kate == null || !_kate.IsPlaying || _swingDoorHinge == null) return need;
            Transform parent = _swingDoorHinge.parent;
            Quaternion closed = (parent != null ? parent.rotation : Quaternion.identity) * _doorClosed;
            Vector3 along = closed * _doorLeafLocal;
            Vector3 opens = closed * (Quaternion.Euler(0f, 90f, 0f) * _doorLeafLocal);
            Vector3 hinge = _swingDoorHinge.position;
            foreach (var (from, to, radius) in DoorBody)
            {
                Transform a = _kate.Bone(from);
                Transform b = _kate.Bone(to);
                if (a == null || b == null) continue;
                for (int i = 0; i <= 2; i++)
                {
                    Vector3 d = Vector3.Lerp(a.position, b.position, i * 0.5f) - hinge;
                    if (d.y < -radius || d.y > _doorLeafSize.y + radius) continue;
                    float x = Vector3.Dot(d, along);
                    float z = Vector3.Dot(d, opens);
                    float r = Mathf.Sqrt(x * x + z * z);
                    if (r < 0.1f || r > _doorLeafSize.x + radius) continue;
                    float phi = Mathf.Atan2(z, x) * Mathf.Rad2Deg;
                    float margin = Mathf.Asin(Mathf.Min(1f, (DoorHalfThickness + radius) / r)) * Mathf.Rad2Deg;
                    // Still inside the shop, or already past the leaf: no push.
                    if (phi + margin <= 0f || phi > angle + margin) continue;
                    need = Mathf.Max(need, phi + margin);
                }
            }

            return need;
        }

        private static void Place(Transform who, Transform mark)
        {
            if (who != null && mark != null) who.SetPositionAndRotation(mark.position, mark.rotation);
        }

        private static IEnumerator Glide(Transform who, Transform from, Transform to, float seconds, bool easeOutOnly)
        {
            if (who == null || from == null || to == null) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                float e = easeOutOnly ? 1f - (1f - u) * (1f - u) : Mathf.SmoothStep(0f, 1f, u);
                who.SetPositionAndRotation(Vector3.Lerp(from.position, to.position, e), Quaternion.Slerp(from.rotation, to.rotation, e));
                yield return null;
            }

            Place(who, to);
        }

        private static IEnumerator GlideLocal(Transform who, Vector3 from, Vector3 to, float seconds)
        {
            seconds = Mathf.Max(0.05f, seconds);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                who.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }

            who.localPosition = to;
        }

        /// <summary>Walks along the marks from <paramref name="first"/> on, turning to face the way.</summary>
        private static IEnumerator Walk(Transform who, Transform[] path, float speed, int first = 0)
        {
            if (who == null || path == null) yield break;
            for (int i = first; i < path.Length; i++)
            {
                if (path[i] == null) continue;
                Vector3 goal = path[i].position;
                goal.y = who.position.y;
                while ((goal - who.position).sqrMagnitude > 0.0004f)
                {
                    Vector3 step = Vector3.MoveTowards(who.position, goal, speed * Time.deltaTime);
                    Vector3 dir = step - who.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.000001f)
                        who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(dir.normalized), 360f * Time.deltaTime);
                    who.position = step;
                    yield return null;
                }
            }
        }

        /// <summary>The speed that walks the path in <paramref name="seconds"/>.</summary>
        private static float PathSpeed(Vector3 start, Transform[] path, float seconds)
        {
            float length = 0f;
            Vector3 at = start;
            foreach (Transform mark in path)
            {
                if (mark == null) continue;
                Vector3 p = mark.position;
                p.y = at.y;
                length += Vector3.Distance(at, p);
                at = p;
            }

            return Mathf.Max(0.3f, length / Mathf.Max(0.5f, seconds));
        }

        private static IEnumerator TurnTo(Transform who, Vector3 point, float seconds)
        {
            if (who == null) yield break;
            Vector3 dir = point - who.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) yield break;
            Quaternion from = who.rotation;
            Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                who.rotation = Quaternion.Slerp(from, goal, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }

            who.rotation = goal;
        }

        /// <summary>Keeps <paramref name="who"/> turned toward <paramref name="target"/> for a while.</summary>
        private static IEnumerator Watch(Transform who, Transform target, float seconds)
        {
            if (who == null || target == null) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Vector3 dir = target.position - who.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f)
                    who.rotation = Quaternion.RotateTowards(who.rotation, Quaternion.LookRotation(dir.normalized), 120f * Time.deltaTime);
                yield return null;
            }
        }

        private IEnumerator HoldShot(float seconds)
        {
            float wait = seconds - (Time.time - _shotStart);
            if (wait > 0f) yield return Hold(wait);
        }

        private IEnumerator HoldUntilTake(float seconds)
        {
            float wait = seconds - _kate.Seconds;
            if (wait > 0f) yield return Hold(wait);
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

        // ------------------------------------------------------------------ CAM 02 and the title

        private void StartFeed()
        {
            _cctvWasEnabled = _cctvCamera.enabled;
            if (_cctvCamera.targetTexture == null)
            {
                _ownFeed = new RenderTexture(640, 480, 16);
                _cctvCamera.targetTexture = _ownFeed;
            }

            RenderTexture src = _cctvCamera.targetTexture;
            if (_held == null || _held.width != src.width || _held.height != src.height)
            {
                if (_held != null) _held.Release();
                _held = new RenderTexture(src.width, src.height, 0);
            }

            _cctvCamera.enabled = true;
            _nextFrame = 0f;
            _cctvOn = true;
        }

        private void StopFeed()
        {
            if (!_cctvOn) return;
            _cctvOn = false;
            _micOn = false;
            if (_cctvCamera != null)
            {
                _cctvCamera.enabled = _cctvWasEnabled;
                if (_ownFeed != null && _cctvCamera.targetTexture == _ownFeed) _cctvCamera.targetTexture = null;
            }

            if (_ownFeed != null)
            {
                _ownFeed.Release();
                _ownFeed = null;
            }
        }

        /// <summary>A security recorder's frame rate: the picture only changes a few times a second.</summary>
        private void GrabFrame()
        {
            _nextFrame = Time.time + 1f / _cctvFps;
            if (_cctvCamera != null && _cctvCamera.targetTexture != null && _held != null)
                Graphics.Blit(_cctvCamera.targetTexture, _held);
        }

        private void OnDestroy()
        {
            if (_held != null) _held.Release();
            if (_ownFeed != null) _ownFeed.Release();
            if (_grainTexture != null) Destroy(_grainTexture);
            DestroyFocus();
        }

        private void OnGUI()
        {
            // Drawn under the prototype UI, so subtitles and the letterbox stay on top.
            GUI.depth = 10;
            if (!_cctvOn && !_black && _dim <= 0f && !_titleOn) return;
            if (Event.current.type != EventType.Repaint) return;
            BuildStyles();
            float w = Screen.width;
            float h = Screen.height;

            if (_cctvOn) DrawFeed(w, h);
            if (_dim > 0f) Fill(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, _dim));
            if (_black) Fill(new Rect(0f, 0f, w, h), Color.black);
            if (_titleOn) DrawTitle(w, h);
            GUI.color = Color.white;
        }

        private void DrawFeed(float w, float h)
        {
            Fill(new Rect(0f, 0f, w, h), Color.black);
            float fh = h;
            float fw = h * 4f / 3f;
            if (fw > w)
            {
                fw = w;
                fh = w * 3f / 4f;
            }

            var frame = new Rect((w - fw) * 0.5f, (h - fh) * 0.5f, fw, fh);
            if (_held != null)
            {
                GUI.color = UiColor.Fix(new Color(0.82f, 0.92f, 0.84f));
                GUI.DrawTexture(frame, _held, ScaleMode.ScaleAndCrop, false);
            }

            if (_grainTexture == null) BuildGrain();
            GUI.color = UiColor.Fix(new Color(1f, 1f, 1f, UiColor.LinearBlend ? _grain * _webGLGrainScale : _grain));
            float ox = Mathf.Floor(Time.time * _cctvFps) * 0.371f % 1f;
            float oy = Mathf.Floor(Time.time * _cctvFps) * 0.613f % 1f;
            // Settings (front-end shell, 26 Nov): Reduce VHS and flashing drops the moving grain (the VHS
            // noise); the 4:3 frame, the held picture and the timestamp stay.
            if (!WashYourHands.Shell.GameSettings.ReduceFlashing)
                GUI.DrawTextureWithTexCoords(frame, _grainTexture, new Rect(ox, oy, fw / 160f, fh / 160f));

            GUI.color = Color.white;
            float pad = fh * 0.04f;
            GUI.Label(new Rect(frame.x + pad, frame.y + pad, fw - pad * 2f, fh * 0.08f), _localizer.Get("intro.cctv.stamp"), _osdStyle);
            if (_micOn && Mathf.FloorToInt(Time.time * 2.5f) % 2 == 0)
            {
                var right = new GUIStyle(_osdStyle) { alignment = TextAnchor.UpperRight };
                GUI.Label(new Rect(frame.x + pad, frame.y + pad, fw - pad * 2f, fh * 0.08f), _localizer.Get("intro.cctv.mic"), right);
            }
        }

        private void DrawTitle(float w, float h)
        {
            GUI.color = UiColor.Fix(_titleColor);
            string title = _localizer.Get("title.game").ToUpperInvariant();
            // The game's display face (Gamelo since 28 Nov 2026, design/ux/ui-theme-refresh.md §5.1), tracked like the
            // shift cards but tighter, as Gamelo is condensed; kept inside 82 % of the width. Characters Gamelo lacks fall back to Kind Sans.
            GUIStyle titleFallback = _titleFallbackFont == null ? null : WashYourHands.UI.FallbackText.Style(_titleStyle, _titleFallbackFont);
            float track = 0.04f * _titleStyle.fontSize;
            float width = WashYourHands.UI.TrackedText.Width(title, _titleStyle, track, titleFallback, _titleMissing);
            if (width > w * 0.82f)
            {
                _titleStyle.fontSize = Mathf.Max(24, Mathf.FloorToInt(_titleStyle.fontSize * w * 0.82f / width));
                track = 0.04f * _titleStyle.fontSize;
            }

            float titleH = _titleStyle.fontSize * 1.25f;
            float y = h * 0.5f - titleH * 0.75f;
            WashYourHands.UI.TrackedText.DrawCentred(w * 0.5f, y, titleH, title, _titleStyle, track, titleFallback, _titleMissing, WashYourHands.UI.FontGlyphs.GameloFallbackNudge);
            y += titleH;
            // The lines under it in Atkinson SemiBold, like the shift cards' small lines (Khelda's pick C, 28 Nov 2026).
            float tagH = _taglineStyle.fontSize * 1.6f;
            GUI.Label(new Rect(0f, y, w, tagH), Spaced(_localizer.Get("intro.title.tagline")), _taglineStyle);
            y += tagH;
            GUI.Label(new Rect(0f, y, w, _estStyle.fontSize * 1.6f), Spaced(_localizer.Get("intro.title.est")), _estStyle);
        }

        private void BuildStyles()
        {
            int h = Screen.height;
            if (_titleStyle == null || _titleBuiltForHeight != h)
            {
                _titleBuiltForHeight = h;
                // The title in the game's display face (ShellTheme.DisplayFont), the lines under it in the screen font.
                WashYourHands.Shell.ShellTheme theme = WashYourHands.Shell.ShellGui.Theme;
                Font display = theme.DisplayFont != null ? theme.DisplayFont : theme.SemiBoldFont;
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = display,
                    fontSize = Mathf.RoundToInt(h * 0.13f),
                    fontStyle = display != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                };
                _titleStyle.normal.textColor = Color.white;
                Font small = theme.SemiBoldFont != null ? theme.SemiBoldFont : theme.Font;
                _titleFallbackFont = theme.MenuFont != null ? theme.MenuFont : theme.Font;
                _titleMissing = theme.DisplayFont != null ? WashYourHands.UI.FontGlyphs.GameloMissing : null;
                _taglineStyle = new GUIStyle(_titleStyle) { font = small, fontStyle = theme.SemiBoldFont != null ? FontStyle.Normal : FontStyle.Bold, alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.032f) };
                _estStyle = new GUIStyle(_taglineStyle) { fontSize = Mathf.RoundToInt(h * 0.022f) };
                _osdStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.Max(14, Mathf.RoundToInt(h * 0.03f)),
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = false,
                };
                _osdStyle.normal.textColor = UiColor.Fix(new Color(0.92f, 0.95f, 0.92f));
            }
        }

        private void BuildGrain()
        {
            const int size = 128;
            // In the browser the texture is linear and holds the greys already converted to linear, so IMGUI
            // shows each grain dot as grey as on Windows (UiColor.LinearBlend).
            bool linear = UiColor.LinearBlend;
            _grainTexture = new Texture2D(size, size, TextureFormat.RGBA32, false, linear)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
            };
            var random = new System.Random(9032100);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)random.Next(0, 256);
                if (linear) v = (byte)Mathf.RoundToInt(255f * Mathf.GammaToLinearSpace(v / 255f));
                pixels[i] = new Color32(v, v, v, (byte)random.Next(60, 256));
            }

            _grainTexture.SetPixels32(pixels);
            _grainTexture.Apply();
        }

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = UiColor.Fix(color);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        /// <summary>"So they're clean" → "S O   T H E Y ' R E   C L E A N" (the previs title's small lines).</summary>
        private static string Spaced(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in text.ToUpperInvariant())
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(c == ' ' ? "  " : c.ToString());
            }

            return sb.ToString();
        }
    }
}
