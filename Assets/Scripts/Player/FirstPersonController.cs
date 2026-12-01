using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Localization;
using WashYourHands.Shell;

namespace WashYourHands.Player
{
    /// <summary>
    /// Bauica's slow first-person walk and mouse look. Control only runs while the cursor is
    /// locked to the game; a left click takes it back. Esc and I are passed on as requests
    /// (<see cref="MenuRequested"/>, <see cref="InventoryRequested"/>) for the UI to answer;
    /// with nobody listening, Esc just frees the cursor (design/game-system-document.md §3).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private FirstPersonSettings _settings;
        [SerializeField] private InputActionAsset _controls;
        [SerializeField] private Transform _cameraPivot;
        [SerializeField] private Localizer _localizer;

        private CharacterController _body;
        private readonly WashYourHands.Audio.FootstepCadence _footsteps = new WashYourHands.Audio.FootstepCadence();
        private InputActionMap _map;
        private InputAction _move;
        private InputAction _look;
        private InputAction _interact;
        private InputAction _pause;
        private InputAction _inventory;
        private InputAction _sprint;
        private Breath _breath;
        private float _pitch;
        private float _verticalVelocity;
        private bool _uiMode;
        private int _scriptedLocks;
        private bool _blockInteract;
        private float _blockInteractMinUntil;

        /// <summary>Seconds a click stays ignored after control returns, even if released at once.</summary>
        private const float BlockInteractMinSeconds = 0.12f;

        /// <summary>
        /// True while the player walks and looks: the cursor is locked to the game and no
        /// on-screen panel (dialogue, prescription, CCTV) is open.
        /// </summary>
        public bool HasControl => Cursor.lockState == CursorLockMode.Locked && !_uiMode && _scriptedLocks == 0;

        /// <summary>True while a panel holds the cursor (not a pause).</summary>
        public bool InUiMode => _uiMode;

        /// <summary>
        /// True while Bauica is held still: a scripted glance (see <see cref="GlanceAt"/>) or a
        /// hands-busy action such as washing or grinding (see <see cref="BeginScripted"/>).
        /// </summary>
        public bool InScriptedView => _scriptedLocks > 0;

        /// <summary>
        /// Holds Bauica still for a scripted moment or a hands-busy action: no walking, looking
        /// or clicking until <see cref="EndScripted"/>. The wash must finish before anything
        /// else can be touched (Khelda, 7 Nov 2026). Calls nest.
        /// </summary>
        public void BeginScripted() => _scriptedLocks++;

        /// <summary>Ends one <see cref="BeginScripted"/>.</summary>
        public void EndScripted() => _scriptedLocks = Mathf.Max(0, _scriptedLocks - 1);

        /// <summary>Drops every scripted lock (a new part starts from a clean state).</summary>
        public void ResetScripted() => _scriptedLocks = 0;

        /// <summary>Moves the player to <paramref name="position"/> looking along <paramref name="yaw"/>, level (a new part starts).</summary>
        public void PlaceAt(Vector3 position, float yaw)
        {
            if (_body != null) _body.enabled = false;
            transform.position = position;
            SetView(yaw, 0f);
            if (_body != null) _body.enabled = true;
        }

        /// <summary>
        /// Raised when Esc is pressed, in or out of a panel. The prototype UI answers with the
        /// conversation log, then the temporary menu (Khelda, 7 Nov 2026). Panels themselves
        /// never close on Esc: in a browser it also releases the mouse.
        /// </summary>
        public event System.Action MenuRequested;

        /// <summary>Raised when the inventory key (I) is pressed.</summary>
        public event System.Action InventoryRequested;

        /// <summary>
        /// True during the frame in which a click took control back. Interaction ignores that
        /// click, so taking control never also opens a door.
        /// </summary>
        public bool GainedControlThisFrame { get; private set; }

        /// <summary>
        /// True from the moment control returns (a panel closed, or a click to play) until the
        /// left button is released. The click that closed a panel arrives at the input system a
        /// frame later, so without this it would re-open whatever the crosshair is on.
        /// </summary>
        public bool InteractBlocked => _blockInteract;

        /// <summary>
        /// Bauica's breath for the short sprint. Other systems read it: a sprinting Bauica is
        /// noisy (customers notice), and a breathless one hides badly.
        /// </summary>
        public Breath Breath => _breath;

        private void Awake()
        {
            _body = GetComponent<CharacterController>();
            _map = _controls.FindActionMap("Player", true);
            _move = _map.FindAction("Move", true);
            _look = _map.FindAction("Look", true);
            _interact = _map.FindAction("Interact", true);
            _pause = _map.FindAction("Pause", true);
            _inventory = _map.FindAction("Inventory", false);
            _sprint = _map.FindAction("Sprint", true);
            _breath = new Breath(_settings.SprintSeconds, _settings.BreathlessSeconds, _settings.BreathRefillSeconds);

            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(0f, _settings.EyeHeight, 0f);
            }
        }

        private void OnEnable() => _map?.Enable();

        private void OnDisable() => _map?.Disable();

        private void Update()
        {
            GainedControlThisFrame = false;

            if (_blockInteract && Time.unscaledTime >= _blockInteractMinUntil &&
                !_interact.IsPressed() && !_interact.WasPressedThisFrame())
            {
                _blockInteract = false;
            }

            if (_pause.WasPressedThisFrame())
            {
                if (MenuRequested != null)
                {
                    MenuRequested.Invoke();
                }
                else if (!_uiMode)
                {
                    ReleaseControl();
                }
            }
            else if (_inventory != null && _inventory.WasPressedThisFrame())
            {
                InventoryRequested?.Invoke();
            }
            else if (!_uiMode && Cursor.lockState != CursorLockMode.Locked && _interact.WasPressedThisFrame())
            {
                TakeControl();
            }

            ApplyGravity();

            if (!HasControl)
            {
                _breath.Tick(false, Time.deltaTime);
                // Off during a scripted step (StepTo), which places her itself.
                if (_body.enabled) _body.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
                return;
            }

            Vector2 move = _move.ReadValue<Vector2>();
            bool wantsToSprint = _sprint.IsPressed() && move.y > 0.1f;
            bool sprinting = _breath.Tick(wantsToSprint, Time.deltaTime);

            Look(_look.ReadValue<Vector2>());
            Walk(move, sprinting ? _settings.SprintMultiplier : 1f);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            // Prototype stand-in for the breathing sound, dev builds only (release 1.0.0). The final
            // feedback is diegetic (audio), per design/game-system-document.md §4: no HUD meters.
            if (_breath == null || !HasControl)
            {
                return;
            }

            if (_breath.IsBreathless)
            {
                GUI.Label(new Rect(20f, Screen.height - 40f, 400f, 30f), _localizer != null ? _localizer.Get("debug.breathless") : "breathless");
            }
        }
#endif

        /// <summary>
        /// Frees the cursor for an on-screen panel and stops walking and looking. Unlike a
        /// pause, closing the panel with <see cref="ExitUiMode"/> hands control straight back.
        /// </summary>
        public void EnterUiMode()
        {
            _uiMode = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Closes UI mode and returns control. The closing click never also interacts.</summary>
        public void ExitUiMode()
        {
            _uiMode = false;
            TakeControl();
        }

        /// <summary>Locks the cursor to the game and gives the player control.</summary>
        public void TakeControl()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GainedControlThisFrame = true;
            _blockInteract = true;
            _blockInteractMinUntil = Time.unscaledTime + BlockInteractMinSeconds;
        }

        /// <summary>
        /// A short scripted beat: turns Bauica's view smoothly toward <paramref name="point"/>,
        /// holds it, then gives control back. Used once, when her eyes rest on the poster after
        /// the first reply (concept document, "Menit pertama", 0:55).
        /// </summary>
        public IEnumerator GlanceAt(Vector3 point, float turnSeconds, float holdSeconds)
        {
            BeginScripted();
            Vector3 eye = _cameraPivot != null ? _cameraPivot.position : transform.position;
            Vector3 direction = point - eye;
            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float flat = new Vector2(direction.x, direction.z).magnitude;
            float targetPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg, _settings.MinPitch, _settings.MaxPitch);
            float startYaw = transform.eulerAngles.y;
            float startPitch = _pitch;

            for (float t = 0f; t < turnSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / turnSeconds);
                SetView(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k));
                yield return null;
            }

            SetView(targetYaw, targetPitch);
            yield return new WaitForSeconds(holdSeconds);
            EndScripted();
        }

        /// <summary>
        /// A small "no" with the head: the view swings left and right twice, fading out, then
        /// settles where it was (Khelda's playtest, 27 Nov 2026).
        /// </summary>
        public IEnumerator ShakeHead(float degrees, float seconds)
        {
            BeginScripted();
            float yaw = transform.eulerAngles.y;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                SetView(yaw + Mathf.Sin(k * Mathf.PI * 4f) * degrees * (1f - k), _pitch);
                yield return null;
            }

            SetView(yaw, _pitch);
            EndScripted();
        }

        /// <summary>
        /// A scripted step for a hands-busy spot (the sink mirror): glides the player's feet to
        /// <paramref name="feet"/> and turns the view to <paramref name="lookAt"/>. The caller holds
        /// her first with <see cref="BeginScripted"/>.
        /// </summary>
        public IEnumerator StepTo(Vector3 feet, Vector3 lookAt, float seconds)
        {
            if (_body != null) _body.enabled = false;
            Vector3 from = transform.position;
            Vector3 eyeAtEnd = feet + Vector3.up * _settings.EyeHeight;
            Vector3 direction = lookAt - eyeAtEnd;
            float targetYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float flat = new Vector2(direction.x, direction.z).magnitude;
            float targetPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, flat) * Mathf.Rad2Deg, _settings.MinPitch, _settings.MaxPitch);
            float startYaw = transform.eulerAngles.y;
            float startPitch = _pitch;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                transform.position = Vector3.Lerp(from, feet, k);
                SetView(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k));
                yield return null;
            }

            transform.position = feet;
            SetView(targetYaw, targetPitch);
            if (_body != null) _body.enabled = true;
        }

        private void SetView(float yaw, float pitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            _pitch = pitch;
            if (_cameraPivot != null) _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        /// <summary>Frees the cursor and pauses player control.</summary>
        public void ReleaseControl()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ApplyGravity()
        {
            if (_body.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity += _settings.Gravity * Time.deltaTime;
        }

        private void Look(Vector2 delta)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Chrome's pointer lock now and then reports a jump of hundreds of pixels in one frame; drop it
            // instead of snapping the view (FirstPersonSettings.WebGLMaxLookDeltaPx).
            float maxDelta = _settings.WebGLMaxLookDeltaPx;
            if (maxDelta > 0f && delta.sqrMagnitude > maxDelta * maxDelta) return;
#endif
            // Settings (front-end shell, 26 Nov): the player's Mouse sensitivity multiplies the tuned
            // LookSensitivity, and Invert Y flips the pitch only (design/ux/main-menu-settings.md).
            float sensitivity = _settings.LookSensitivity * GameSettings.MouseSensitivityMultiplier;
            float pitchSign = GameSettings.InvertY ? -1f : 1f;
            transform.Rotate(0f, delta.x * sensitivity, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - delta.y * sensitivity * pitchSign, _settings.MinPitch, _settings.MaxPitch);

            if (_cameraPivot != null)
            {
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void Walk(Vector2 input, float speedMultiplier)
        {
            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            direction = Vector3.ClampMagnitude(direction, 1f);
            Vector3 velocity = direction * (_settings.WalkSpeed * speedMultiplier) + Vector3.up * _verticalVelocity;
            _body.Move(velocity * Time.deltaTime);

            // Sound pass (sfx-spec §2.3 plr_footstep): a step every stride actually walked; none while scripted.
            Vector3 moved = _body.velocity;
            moved.y = 0f;
            if (!InScriptedView && _body.isGrounded) _footsteps.Step(moved.magnitude * Time.deltaTime, speedMultiplier > 1f);
        }
    }
}
