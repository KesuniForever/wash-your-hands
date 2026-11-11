using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Localization;
using WashYourHands.Player;

namespace WashYourHands.Interaction
{
    /// <summary>
    /// Finds the interactable under the crosshair and uses it on left click. Draws a
    /// prototype crosshair and the on-screen prompt ("[Left click] ...") that the controls
    /// checklist asks for. The prompt is placeholder UI until the real GUI is designed.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private InputActionAsset _controls;
        [SerializeField] private Camera _camera;
        [SerializeField] private Localizer _localizer;
        [SerializeField, Min(0f), Tooltip("How far Bauica can reach, metres from the eye.")]
        private float _reach = 2.5f;

        [SerializeField, Min(0f), Tooltip("Radius of the aiming probe. A thin ray misses thin, low objects such as the counter gate.")]
        private float _probeRadius = 0.12f;

        [SerializeField, Min(0f), Tooltip("Seconds the prompt stays after the aim slips off, so it does not flicker.")]
        private float _stickySeconds = 0.15f;

        [SerializeField] private LayerMask _mask = ~0;

        private FirstPersonController _controller;
        private InputAction _interact;
        private GUIStyle _promptStyle;
        private float _lastSeenTime = float.NegativeInfinity;

        /// <summary>The interactable currently under the crosshair, or null.</summary>
        public IInteractable Current { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<FirstPersonController>();
            _interact = _controls.FindActionMap("Player", true).FindAction("Interact", true);
        }

        private void Update()
        {
            if (!_controller.HasControl || _camera == null)
            {
                Current = null;
                return;
            }

            // Triggers are included on purpose: doors carry a slightly larger trigger box
            // ("AreaKlik") so a click anywhere on or near the door counts.
            Ray ray = _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            IInteractable found = null;
            if (Physics.SphereCast(ray, _probeRadius, out RaycastHit hit, _reach, _mask, QueryTriggerInteraction.Collide))
            {
                found = hit.collider.GetComponentInParent<IInteractable>();

                // No prompt means "not now" (e.g. the owner before Kate has anything to report).
                if (found != null && string.IsNullOrEmpty(found.PromptKey)) found = null;
            }

            if (found != null)
            {
                Current = found;
                _lastSeenTime = Time.time;
            }
            else if (Time.time - _lastSeenTime > _stickySeconds)
            {
                Current = null;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Playtest shortcut: F12 switches Indonesian/English. Not a player control.
            if (Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame && _localizer != null)
            {
                _localizer.ToggleLanguage();
            }
#endif

            if (Current != null && _interact.WasPressedThisFrame() && !_controller.GainedControlThisFrame && !_controller.InteractBlocked)
            {
                Current.Interact(gameObject);
            }
        }

        private void OnGUI()
        {
            _promptStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20,
                normal = { textColor = Color.white },
            };

            float w = Screen.width;
            float h = Screen.height;

            if (_controller.InUiMode || _controller.InScriptedView)
            {
                return;
            }

            if (!_controller.HasControl)
            {
                GUI.Label(new Rect(0f, h * 0.5f - 20f, w, 40f), _localizer.Get("ui.click_to_play"), _promptStyle);
                return;
            }

            GUI.Label(new Rect(w * 0.5f - 10f, h * 0.5f - 15f, 20f, 30f), "·", _promptStyle);

            if (Current != null)
            {
                string action = Current is IHasPromptArgument withArgument
                    ? _localizer.Format(Current.PromptKey, _localizer.Get(withArgument.PromptArgumentKey))
                    : _localizer.Get(Current.PromptKey);
                GUI.Label(new Rect(0f, h * 0.62f, w, 40f), _localizer.Format("ui.prompt", action), _promptStyle);
            }
        }
    }
}
