#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using WashYourHands.Player;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// A fly camera for looking around the set while the game or a cutscene keeps running. It
    /// renders on top of every other camera (depth 100), so whichever camera the game uses stays
    /// exactly as it was; the cost is one extra camera render while it flies. It moves on real
    /// time, so it also flies through a paused frame. Bauica is held still meanwhile.
    /// WASD fly, Q/E down/up, Shift fast, Ctrl slow, mouse look, wheel changes the speed.
    /// Editor and development builds only.
    /// </summary>
    internal sealed class DebugFreeCamera : MonoBehaviour
    {
        private const float DepthOnTop = 100f;

        private Camera _camera;
        private DebugMenuSettings _settings;
        private FirstPersonController _player;
        private bool _holding;
        private float _yaw;
        private float _pitch;

        /// <summary>True while the free camera renders.</summary>
        public bool Active => _camera != null && _camera.enabled;

        /// <summary>Flying speed in metres per second.</summary>
        public float Speed { get; private set; }

        /// <summary>False while the debug menu is open: the mouse belongs to the menu then.</summary>
        public bool AcceptInput { get; set; } = true;

        /// <summary>Starts flying from the camera the game shows now, holding <paramref name="player"/> still.</summary>
        public void Begin(DebugMenuSettings settings, FirstPersonController player)
        {
            _settings = settings;
            _player = player;
            if (_camera == null) _camera = gameObject.AddComponent<Camera>();

            Camera source = ShownCamera();
            if (source != null)
            {
                _camera.CopyFrom(source);   // also copies its position and rotation
                CopyRendering(source);
            }

            _camera.targetTexture = null;
            _camera.depth = DepthOnTop;
            _camera.enabled = true;
            Vector3 euler = transform.eulerAngles;
            _yaw = euler.y;
            _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            Speed = _settings.FreeCameraSpeed;
            KeepHolding();
        }

        /// <summary>Stops flying and gives Bauica back.</summary>
        public void End()
        {
            if (_camera != null) _camera.enabled = false;
            if (_holding && _player != null && _player.InScriptedView) _player.EndScripted();
            _holding = false;
            if (_player != null && !_player.InUiMode) _player.TakeControl();
            _player = null;
        }

        /// <summary>Puts Bauica on the floor under the camera, facing where it faces. False when no floor is below.</summary>
        public bool PlacePlayerBelow()
        {
            if (!Active || _player == null) return false;
            if (!Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore)) return false;
            _player.PlaceAt(hit.point, _yaw);
            return true;
        }

        private void Update()
        {
            if (!Active) return;
            KeepHolding();
            // A game panel (choices, CCTV, a QTE) keeps the mouse for itself.
            if (!AcceptInput || (_player != null && _player.InUiMode)) return;

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 look = mouse.delta.ReadValue() * _settings.FreeCameraLookSensitivity;
                _yaw += look.x;
                _pitch = Mathf.Clamp(_pitch - look.y, -89f, 89f);
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0f) Speed = Mathf.Min(Speed * 1.25f, 50f);
                else if (wheel < 0f) Speed = Mathf.Max(Speed * 0.8f, 0.2f);
            }

            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);

            Keyboard keys = Keyboard.current;
            if (keys == null) return;
            Vector3 move = Vector3.zero;
            if (keys.wKey.isPressed) move += transform.forward;
            if (keys.sKey.isPressed) move -= transform.forward;
            if (keys.dKey.isPressed) move += transform.right;
            if (keys.aKey.isPressed) move -= transform.right;
            if (keys.eKey.isPressed) move += Vector3.up;
            if (keys.qKey.isPressed) move -= Vector3.up;
            float multiplier = keys.leftShiftKey.isPressed ? _settings.FreeCameraFastMultiplier
                : keys.leftCtrlKey.isPressed ? _settings.FreeCameraSlowMultiplier : 1f;
            transform.position += Vector3.ClampMagnitude(move, 1f) * (Speed * multiplier * Time.unscaledDeltaTime);
        }

        /// <summary>Holds Bauica still; a new part may have reset her locks, so this runs every frame.</summary>
        private void KeepHolding()
        {
            if (_player == null || _player.InScriptedView) return;
            _player.BeginScripted();
            _holding = true;
        }

        /// <summary>The camera drawn last to the screen: the one the player sees.</summary>
        private Camera ShownCamera()
        {
            Camera best = null;
            foreach (Camera c in Camera.allCameras)
            {
                if (c == _camera || c.targetTexture != null) continue;
                if (best == null || c.depth > best.depth) best = c;
            }

            return best;
        }

        /// <summary>Post-processing, anti-aliasing and volumes as the game camera has them (URP).</summary>
        private void CopyRendering(Camera source)
        {
            UniversalAdditionalCameraData from = source.GetUniversalAdditionalCameraData();
            UniversalAdditionalCameraData to = _camera.GetUniversalAdditionalCameraData();
            if (from == null || to == null) return;
            to.renderType = CameraRenderType.Base;
            to.renderPostProcessing = from.renderPostProcessing;
            to.antialiasing = from.antialiasing;
            to.renderShadows = from.renderShadows;
            to.volumeLayerMask = from.volumeLayerMask;
            to.volumeTrigger = transform;
        }
    }
}
#endif
