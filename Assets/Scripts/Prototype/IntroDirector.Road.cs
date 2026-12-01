using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The intro's road part (design/narrative/storyboard/intro-shot-list.md, "In the game — shots
    /// 3–5 on the town road", Khelda 25 Nov 2026: "Bangun shot 3–5"). The game opens on seq 3:
    /// a low diagonal drone at her left sinks and pushes in to her left shoulder while oncoming
    /// traffic passes and her first line runs as a subtitle; seq 4 rides on the bike at chest
    /// height and glances down to the watch (8:45) while the focus pulls to the dial; seq 5 rides
    /// ahead of her facing back, pushes in while the visor comes down, and holds on the empty road
    /// and the flickering lamp after she throttles past. The bike holds a steady 30 km/h across
    /// all three cuts, linear, until the throttle (the v5 fix). Bauica rides on G01 (the calm loop)
    /// and A01 (the watch, the visor, the throttle; at 1.5× in seq 5). Every shot is 35 mm with a
    /// level horizon. Without the road or A01 the intro opens in the shop as before.
    /// </summary>
    public sealed partial class IntroDirector
    {
        private enum RoadShot { None, Drone, Watch, Front }

        [Header("Road shots 3–5 (intro-shot-list.md, 25 Nov 2026)")]
        [SerializeField, Tooltip("The town road. Empty: the intro opens in the shop, after the typed first line.")]
        private IntroRoad _road;
        [SerializeField, Tooltip("G01: riding along, the calm loop (seq 3). Empty: A01 from its start.")]
        private MocapTake _roadLoopTake = new MocapTake();
        [SerializeField, Tooltip("Second of G01 when seq 3 cuts in (the calm opening of the loop).")]
        private float _roadLoopStart;
        [SerializeField, Tooltip("A child of the bike: where G01's root rides, so her hips sit on the seat.")]
        private Transform _roadLoopMark;
        [SerializeField, Tooltip("A01: the watch, the visor down, the throttle (seq 4 and 5).")]
        private MocapTake _roadWatchTake = new MocapTake();
        [SerializeField, Tooltip("A child of the bike: where A01's root rides.")]
        private Transform _roadWatchMark;
        [SerializeField, Min(1f), Tooltip("Her steady speed across the three cuts (km/h).")]
        private float _roadKmh = 30f;
        [SerializeField, Min(0f), Tooltip("Her surge after the throttle (m/s²).")]
        private float _throttleAccel = 7f;
        [SerializeField, Range(0f, 0.3f), Tooltip("Height of each cinematic bar (PrototypeUI's letterbox): framing is measured in the picture between them.")]
        private float _letterbox = 0.11f;

        [Header("Seq 3: the low diagonal drone")]
        [SerializeField, Min(0.5f)] private float _droneSeconds = 4f;
        [SerializeField, Tooltip("At the cut: tilt down (°), height (m), her helmet's place in the picture (x, y from the bottom left, 0–1).")]
        private Vector4 _droneFrom = new Vector4(28f, 6.5f, 0.64f, 0.34f);
        [SerializeField, Tooltip("At the end: sunk and pushed in to her left shoulder.")]
        private Vector4 _droneTo = new Vector4(16f, 2.4f, 0.64f, 0.40f);
        [SerializeField, Tooltip("The drone's turn to the road (°): behind her on her left, looking ahead and across.")]
        private float _droneYaw = 45f;
        [SerializeField, Tooltip("Her helmet above the road (m): the point the drone keeps framed.")]
        private float _helmetHeight = 1.4f;
        [SerializeField, Tooltip("Seconds into seq 3 when her first line (mono.n1.1) comes as a subtitle.")]
        private float _roadLineAt = 0.5f;

        [Header("Seq 4: the watch")]
        [SerializeField, Min(0.5f)] private float _watchShotSeconds = 2f;
        [SerializeField, Tooltip("Second of A01 when seq 4 cuts in (her left wrist is about to come up).")]
        private float _watchStart = 8.5f;
        [SerializeField, Tooltip("The camera from her chest bone: ahead along the road (x) and up (y), m.")]
        private Vector2 _chestCamera = new Vector2(0.06f, 0.04f);
        [SerializeField, Tooltip("Pitch down (°) while she still looks at the road.")]
        private float _roadPitch = 1f;
        [SerializeField, Tooltip("Seconds into the shot the glance starts (x) and how long it takes (y).")]
        private Vector2 _glance = new Vector2(0.15f, 1.2f);
        [SerializeField, Min(0f), Tooltip("How far the camera creeps toward the watch (m).")]
        private float _watchCreep = 0.07f;
        [SerializeField, Min(0.5f)] private float _watchFStop = 2.8f;
        [SerializeField, Min(1f), Tooltip("Focus on the road before it pulls to the dial (m).")]
        private float _roadFocus = 15f;
        [SerializeField, Min(0.005f), Tooltip("Near clip for the shot on her chest (m).")]
        private float _watchNearClip = 0.02f;
        [SerializeField, Range(0f, 1f), Tooltip("How far the glance swings round onto the dial's face: 0 stays on the chest line (the dial was seen edge-on, Khelda 26 Nov), 1 looks straight down onto it.")]
        private float _watchFaceOn = 0.85f;
        [SerializeField, Min(0.05f), Tooltip("Camera to the dial at the end of the glance (m).")]
        private float _watchDistance = 0.2f;

        [Header("Seq 5: from the front")]
        [SerializeField, Min(0.1f), Tooltip("A01 speed in seq 5 (Lia is slower than the card, as A04B).")]
        private float _frontSpeed = 1.5f;
        [SerializeField, Tooltip("Second of A01 when her hand pulls the visor down.")]
        private float _visorDownAt = 14.1f;
        [SerializeField, Tooltip("Second of A01 when she opens the throttle.")]
        private float _throttleAt = 16f;
        [SerializeField, Min(0f), Tooltip("Seconds the shot holds after the throttle (she is gone, the lamp flickers).")]
        private float _frontTail = 1.2f;
        [SerializeField, Tooltip("Camera ahead of her at the cut (x) and at the throttle (y), m.")]
        private Vector2 _frontDistance = new Vector2(5.6f, 3.3f);
        [SerializeField, Tooltip("Camera to her left (m): she rides past on its left and lands on the left third.")]
        private float _frontSide = 0.8f;
        [SerializeField] private float _frontHeight = 1.6f;
        [SerializeField, Tooltip("Pitch down (°): headroom and a little of the front tyre.")]
        private float _frontPitch = 5f;
        [SerializeField, Tooltip("Shake: metres (x), degrees (y). No roll: level horizon.")]
        private Vector2 _frontShake = new Vector2(0.006f, 0.35f);
        [SerializeField, Min(0f), Tooltip("After she passes, the camera brakes (m/s²)...")]
        private float _frontBrake = 11f;
        [SerializeField, Min(0f), Tooltip("...and creeps back toward the flickering lamp (m/s).")]
        private float _frontCreep = 0.7f;
        [SerializeField, Min(0f), Tooltip("A soft cool fill beside the lens in seq 5, so her eyes read (previs 03A FaceFill).")]
        private float _faceFill = 1.5f;
        [SerializeField, Min(0.5f)] private float _faceFillRange = 5f;

        [Header("Helmet visor and watch")]
        [SerializeField, Tooltip("The visor, a child of the helmet, modelled down (black). Open in seq 3–4, pulled down in seq 5.")]
        private Transform _visor;
        [SerializeField, Tooltip("Turn from the closed visor to the open one (its own axes).")]
        private Vector3 _visorOpenEuler = new Vector3(-75f, 0f, 0f);
        [SerializeField, Min(0.05f)] private float _visorSeconds = 0.3f;
        [SerializeField, Tooltip("The watch (8:45), worn on her body's left wrist in every cutscene.")]
        private Transform _watch;
        private bool _watchUnshaded;
        [SerializeField, Tooltip("Height of the watch case's top in the watch's own space (m). Face parts above it are spread in the browser build.")]
        private float _watchCaseTop = 0.009f;
        [SerializeField, Min(1f), Tooltip("Browser build only: how many times further above the case top the dial, marks and hands sit, so they do not flicker through each other 3 km from the origin.")]
        private float _webGLWatchFaceSpread = 4f;
        [SerializeField, Tooltip("The watch from the LeftHand bone, in the bone's axes (m).")]
        private Vector3 _watchOffset;
        [SerializeField, Tooltip("The watch's turn from the LeftHand bone.")]
        private Vector3 _watchEuler;

        private RoadShot _roadShot;
        private float _roadStart;
        private bool _roadRiding;
        private Quaternion _bikeOnRoad = Quaternion.identity;
        private float _frontCamAt;
        private float _frontCamSpeed;
        private float _visorDown;
        private Quaternion _visorClosed = Quaternion.identity;
        private bool _visorKnown;
        private float _cameraHomeNear;
        private bool _postWas;
        private Light _fill;
        private Volume _focusVolume;
        private VolumeProfile _focusProfile;
        private DepthOfField _focus;

        /// <summary>
        /// True when the intro opens on the town road (seq 3–5); then its first line is a subtitle
        /// on the road, not the typed card on black.
        /// </summary>
        public bool OpensOnRoad =>
            _road != null && _road.IsReady && _bauicaBody != null && _bike != null && _roadWatchTake.IsSet &&
            _bikeFrom != null && _bikePark != null;

        private float RoadSpeed => _roadKmh / 3.6f;

        /// <summary>Second of A01 when seq 5 cuts in: it runs on from where seq 4 left it.</summary>
        private float FrontStart => _watchStart + _watchShotSeconds;

        /// <summary>Seconds into seq 5 when she opens the throttle.</summary>
        private float ThrottleInFront => Mathf.Max(0.1f, (_throttleAt - FrontStart) / _frontSpeed);

        /// <summary>Seconds from the first road cut to the throttle.</summary>
        private float ThrottleOnRoad => _droneSeconds + _watchShotSeconds + ThrottleInFront;

        /// <summary>Metres she has ridden <paramref name="t"/> seconds after seq 3 cut in.</summary>
        private float RoadDistance(float t)
        {
            float s = RoadSpeed * t;
            float after = t - ThrottleOnRoad;
            if (after > 0f) s += 0.5f * _throttleAccel * after * after;
            return s;
        }

        private IEnumerator RoadShots()
        {
            _road.Show(true);
            _road.ShowTraffic(true);
            _road.SetTrafficTime(0f);
            _roadStart = Time.time;
            _roadRiding = true;
            _riding = true;
            // The bike's own forward is the way it rides in shot 6; turn that onto the road.
            Vector3 travel = Quaternion.Inverse(_bikeFrom.rotation) * (_bikePark.position - _bikeFrom.position);
            travel.y = 0f;
            _bikeOnRoad = travel.sqrMagnitude > 0.0001f
                ? Quaternion.Inverse(Quaternion.LookRotation(travel.normalized, Vector3.up))
                : Quaternion.identity;
            PlaceBikeOnRoad();
            SetVisor(0f);

            // Seq 3: the drone. G01's calm loop (A01's still start without it).
            bool loop = _roadLoopTake.IsSet;
            PlayBauica(loop ? _roadLoopTake : _roadWatchTake, RoadMark(), loop ? _roadLoopStart : 0f);
            CutRoad(RoadShot.Drone, _droneSeconds);
            yield return HoldShot(_roadLineAt);
            if (!_skipped) _ui.Say("speaker.bauica_thought", "mono.n1.1", _ui.ReadingSeconds("mono.n1.1") + 0.6f);
            yield return HoldShot(_droneSeconds);
            if (_skipped) yield break;

            // Seq 4: the watch. Her wrist comes up; the focus pulls from the road to the dial.
            _road.ShowTraffic(false);
            if (_bauicaBody.Current == _roadWatchTake) _bauicaBody.Seek(_watchStart);
            else PlayBauica(_roadWatchTake, RoadMark(), _watchStart);
            _cameraHomeNear = _camera.nearClipPlane;
            _camera.nearClipPlane = _watchNearClip;
            SetFocus(true, _roadFocus);
            CutRoad(RoadShot.Watch, _watchShotSeconds);
            yield return HoldShot(_watchShotSeconds);
            SetFocus(false, _roadFocus);
            _camera.nearClipPlane = _cameraHomeNear;
            if (_skipped) yield break;

            // Seq 5: from the front. Time runs on across the cut; Lia's tempo is sped up.
            _bauicaBody.Seek(FrontStart);
            _bauicaBody.SetSpeed(_frontSpeed);
            _road.SetFlicker(true);
            _frontCamAt = RoadDistance(Time.time - _roadStart) + _frontDistance.x;
            _frontCamSpeed = RoadSpeed;
            CutRoad(RoadShot.Front, ThrottleInFront + _frontTail);
            yield return HoldShot(ThrottleInFront + _frontTail);
        }

        /// <summary>Leaves the road: hidden, its fog swapped back, the camera's own settings back.</summary>
        private void EndRoad()
        {
            if (_roadShot == RoadShot.Watch && _cameraKnown) _camera.nearClipPlane = _cameraHomeNear;
            _roadShot = RoadShot.None;
            _roadRiding = false;
            SetFill(false);
            if (_road != null) _road.Show(false);
            if (_focusVolume != null) SetFocus(false, _roadFocus);
            if (_bauicaBody != null && _bauicaBody.IsPlaying) _bauicaBody.SetSpeed(1f);
        }

        private void CutRoad(RoadShot shot, float seconds)
        {
            _shot = null;
            _roadShot = shot;
            SetFill(shot == RoadShot.Front);
            _shotStart = Time.time;
            _shotSeconds = seconds;
            ApplyRoadCamera();
        }

        /// <summary>The bike's mark for the take she rides on now (G01 and A01 sit differently on the seat).</summary>
        private Transform RoadMark()
        {
            Transform mark = _bauicaBody != null && _bauicaBody.Current == _roadLoopTake ? _roadLoopMark : _roadWatchMark;
            return mark != null ? mark : _bauicaRideMark;
        }

        /// <summary>Puts the bike on her lane where she is now, and her body on its seat.</summary>
        private void PlaceBikeOnRoad()
        {
            float t = Time.time - _roadStart;
            _bike.SetPositionAndRotation(_road.Lane(RoadDistance(t)), _road.Heading * _bikeOnRoad);
            _road.SetTrafficTime(t);
            if (_bauicaBody == null) return;
            MocapTake take = _bauicaBody.Current;
            if (take != null && (take == _roadLoopTake || take == _roadWatchTake))
            {
                Transform mark = RoadMark();
                if (mark != null) Place(_bauicaBody.transform, mark);
            }
        }

        /// <summary>Runs from LateUpdate while the road shots play: the bike, her body on it, the visor.</summary>
        private void UpdateRoad()
        {
            PlaceBikeOnRoad();
            FollowSeat();
            if (_bauicaBody != null && _bauicaBody.Current == _roadWatchTake && _bauicaBody.Seconds >= _visorDownAt)
                SetVisor(Mathf.Min(1f, _visorDown + Time.deltaTime / _visorSeconds));
        }

        /// <summary>The watch rides on her body's left wrist whenever the body is shown.</summary>
        private void WearWatch()
        {
            if (_watch == null || _bauicaBody == null) return;
            Transform wrist = _bauicaBody.Bone(HumanBodyBones.LeftHand);
            if (wrist == null) return;
            if (_watch.parent != wrist) _watch.SetParent(wrist, false);
            if (!_watchUnshaded && Application.platform == RuntimePlatform.WebGLPlayer) UnshadeWatch();
            _watch.SetLocalPositionAndRotation(_watchOffset, Quaternion.Euler(_watchEuler));
        }

        /// <summary>
        /// Browser build only, two fixes for the watch shot (Khelda, 1 Dec 2026, rc6/rc7: "jam masih glitch"):
        /// the watch neither casts nor receives shadows, as it is 4 cm wide, smaller than a few shadow-map texels,
        /// and the case shadowed the dial in sharp wedges. And the face's layers (dial, marks, hands, pin) sit
        /// <see cref="_webGLWatchFaceSpread"/> times further above the case top: the road is 3 km from the origin,
        /// where a float position is only good to about 0.25 mm, and the dial 0.5 mm above the case flickered
        /// through it. Parts at or below the case top (the case, the strap) stay. Windows keeps both as they are.
        /// </summary>
        private void UnshadeWatch()
        {
            _watchUnshaded = true;
            foreach (Renderer part in _watch.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                part.receiveShadows = false;
                Vector3 p = part.transform.localPosition;
                if (p.y > _watchCaseTop)
                    part.transform.localPosition = new Vector3(p.x, _watchCaseTop + (p.y - _watchCaseTop) * _webGLWatchFaceSpread, p.z);
            }
        }

        /// <summary>0 = visor up (her eyes show), 1 = down (solid black).</summary>
        private void SetVisor(float down)
        {
            _visorDown = Mathf.Clamp01(down);
            if (_visor == null) return;
            if (!_visorKnown)
            {
                _visorClosed = _visor.localRotation;
                _visorKnown = true;
            }

            float k = Mathf.SmoothStep(0f, 1f, _visorDown);
            _visor.localRotation = Quaternion.Slerp(_visorClosed * Quaternion.Euler(_visorOpenEuler), _visorClosed, k);
        }

        private void ApplyRoadCamera()
        {
            if (_roadShot == RoadShot.None || _camera == null || _road == null) return;
            float t = Time.time - _shotStart;
            float u = Mathf.Clamp01(t / Mathf.Max(0.1f, _shotSeconds));
            Quaternion heading = _road.Heading;
            Vector3 forward = heading * Vector3.forward;
            Vector3 right = heading * Vector3.right;
            Vector3 position;
            Quaternion rotation;
            ApplyLens();

            switch (_roadShot)
            {
                case RoadShot.Drone:
                {
                    // Solved like the previs: the ray through her helmet's place in the picture
                    // meets the helmet, with the drone at the given height.
                    float e = Mathf.SmoothStep(0f, 1f, u);
                    Vector4 f = Vector4.Lerp(_droneFrom, _droneTo, e);
                    rotation = heading * Quaternion.Euler(f.x, _droneYaw, 0f);
                    float tanH = 18f / _focalLength;
                    float tanV = tanH / Mathf.Max(0.5f, _camera.aspect);
                    float y = _letterbox + f.w * (1f - 2f * _letterbox);
                    Vector3 ray = rotation * new Vector3((f.z - 0.5f) * 2f * tanH, (y - 0.5f) * 2f * tanV, 1f);
                    Vector3 helmet = _bike.position + Vector3.up * _helmetHeight;
                    float height = _road.transform.position.y + f.y;
                    position = ray.y < -0.001f ? helmet - ray * ((helmet.y - height) / ray.y) : helmet - forward * 6f + Vector3.up * f.y;
                    break;
                }

                case RoadShot.Watch:
                {
                    Transform chest = _bauicaBody.Bone(HumanBodyBones.UpperChest);
                    if (chest == null) chest = _bauicaBody.Bone(HumanBodyBones.Chest);
                    Vector3 from = chest != null ? chest.position : _bike.position + Vector3.up * 1.32f;
                    from += forward * _chestCamera.x + Vector3.up * _chestCamera.y;
                    Transform hand = _bauicaBody.Bone(HumanBodyBones.LeftHand);
                    Vector3 dial = _watch != null ? _watch.position : hand != null ? hand.position : from + forward;
                    float g = Mathf.SmoothStep(0f, 1f, (t - _glance.x) / Mathf.Max(0.05f, _glance.y));
                    // The road's small judder, every few frames.
                    // Settings (front-end shell, 26 Nov): Camera shake scales the judder (Off = none).
                    float judder = (Mathf.PerlinNoise(Time.time * 9f, 7.3f) - 0.5f) * 0.004f * WashYourHands.Shell.GameSettings.CameraShakeMultiplier;
                    // The glance swings round the watch from the chest line onto the dial's face (its
                    // up), so 8:45 reads; from the chest alone the dial was seen edge-on.
                    Vector3 chestSide = from - dial;
                    Vector3 face = _watch != null ? _watch.up : Vector3.up;
                    Vector3 side = chestSide.sqrMagnitude > 0.0001f ? chestSide.normalized : face;
                    Vector3 onFace = Vector3.Slerp(side, face, _watchFaceOn).normalized;
                    Vector3 look = Vector3.Slerp(side, onFace, g).normalized;
                    float distance = Mathf.Lerp(chestSide.magnitude, Mathf.Min(chestSide.magnitude, _watchDistance), g) - _watchCreep * g;
                    position = dial + look * Mathf.Max(_watchNearClip * 3f, distance) + Vector3.up * judder;
                    Quaternion road = heading * Quaternion.Euler(_roadPitch, 0f, 0f);
                    Vector3 toDial = dial - position;
                    Vector3 lookUp = Mathf.Abs(Vector3.Dot(toDial.normalized, Vector3.up)) > 0.97f ? forward : Vector3.up;
                    Quaternion onDial = toDial.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(toDial, lookUp) : road;
                    rotation = Quaternion.Slerp(road, onDial, g);
                    SetFocus(true, Mathf.Lerp(_roadFocus, toDial.magnitude, Mathf.Clamp01(g * 1.15f)));
                    break;
                }

                default:
                {
                    // Ahead of her, facing back: pushes in until the throttle, then brakes and
                    // creeps back toward the flickering lamp while she surges past on its left.
                    float her = RoadDistance(Time.time - _roadStart);
                    if (t <= ThrottleInFront)
                    {
                        float d = Mathf.Lerp(_frontDistance.x, _frontDistance.y, Mathf.SmoothStep(0f, 1f, t / ThrottleInFront));
                        _frontCamAt = her + d;
                        _frontCamSpeed = RoadSpeed + (_frontDistance.y - _frontDistance.x) / ThrottleInFront;
                    }
                    else
                    {
                        _frontCamSpeed = Mathf.Max(-_frontCreep, _frontCamSpeed - _frontBrake * Time.deltaTime);
                        _frontCamAt += _frontCamSpeed * Time.deltaTime;
                    }

                    float n = Time.time;
                    float Wave(float a, float b, float p1, float p2) =>
                        0.65f * Mathf.Sin(2f * Mathf.PI * a * n + p1) + 0.35f * Mathf.Sin(2f * Mathf.PI * b * n + p2);
                    // Settings (front-end shell, 26 Nov): Camera shake scales the front shake (Off = static horizon).
                    Vector2 frontShake = _frontShake * WashYourHands.Shell.GameSettings.CameraShakeMultiplier;
                    Vector3 shake = new Vector3(Wave(1.1f, 4.1f, 2.2f, 0.3f), Wave(1.7f, 3.3f, 4.4f, 1.9f), Wave(1.3f, 3.7f, 0.8f, 5.1f)) * frontShake.x;
                    position = _road.Lane(_frontCamAt) - right * _frontSide + Vector3.up * _frontHeight + heading * shake;
                    rotation = heading * Quaternion.Euler(_frontPitch + Wave(1.2f, 3.1f, 3.3f, 2.7f) * frontShake.y,
                        180f + Wave(0.9f, 2.7f, 5.9f, 4.2f) * frontShake.y, 0f);
                    break;
                }
            }

            _camera.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>35 mm on a full-frame sensor: the horizontal view stays the same on any screen.</summary>
        private void ApplyLens()
        {
            float aspect = Mathf.Max(0.5f, _camera.aspect);
            float halfH = Mathf.Atan(18f / _focalLength);
            _camera.fieldOfView = 2f * Mathf.Atan(Mathf.Tan(halfH) / aspect) * Mathf.Rad2Deg;
        }

        /// <summary>The cool fill beside the lens (made the first time it is needed).</summary>
        private void SetFill(bool on)
        {
            if (!on && _fill == null) return;
            if (_fill == null)
            {
                var go = new GameObject("Intro_IsiWajah", typeof(Light));
                go.transform.SetParent(_camera.transform, false);
                go.transform.localPosition = new Vector3(0.3f, 0.4f, 0.2f);
                _fill = go.GetComponent<Light>();
                _fill.type = LightType.Point;
                _fill.color = new Color(0.6f, 0.72f, 1f);
                _fill.shadows = LightShadows.None;
            }

            _fill.intensity = _faceFill;
            _fill.range = _faceFillRange;
            _fill.enabled = on;
        }

        /// <summary>Depth of field for the watch shot: on with the focus at <paramref name="distance"/> (m), or off.</summary>
        private void SetFocus(bool on, float distance)
        {
            if (!on && _focusVolume == null) return;
            if (_focusVolume == null)
            {
                var go = new GameObject("Intro_FokusJam");
                go.transform.SetParent(transform, false);
                _focusVolume = go.AddComponent<Volume>();
                _focusVolume.isGlobal = true;
                _focusVolume.priority = 100f;
                _focusProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                _focus = _focusProfile.Add<DepthOfField>(true);
                // Bokeh everywhere but mobile. The browser build used Gaussian (polish 26 Nov), which only blurs the
                // far field, so the watch shot looked unlike the Editor (Khelda, 1 Dec 2026: "samain kyk yang di unity").
                _focus.mode.Override(Application.isMobilePlatform ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Bokeh);
                _focus.focalLength.Override(_focalLength);
                _focus.aperture.Override(_watchFStop);
                _focusVolume.sharedProfile = _focusProfile;
                _postWas = _camera.GetUniversalAdditionalCameraData().renderPostProcessing;
            }

            _focus.focusDistance.Override(Mathf.Max(0.05f, distance));
            if (_focus.mode.value == DepthOfFieldMode.Gaussian) { _focus.gaussianStart.Override(distance + 0.5f); _focus.gaussianEnd.Override(distance + 4f); } // polish 26 Nov: Gaussian blurs the far field only
            _focusVolume.weight = on ? 1f : 0f;
            UniversalAdditionalCameraData data = _camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = on || _postWas;
        }

        private void DestroyFocus()
        {
            if (_focusProfile != null) Destroy(_focusProfile);
        }
    }
}
