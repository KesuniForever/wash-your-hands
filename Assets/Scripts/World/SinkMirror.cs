using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using WashYourHands.Player;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// The small mirror over the back-room sink. It reflects whichever character is played and
    /// nothing else (concept document, "Cermin"; lore/town-and-pharmacy.md), close, blurred and low
    /// resolution (art bible, "Cermin"). A small camera behind the glass sees the room from the
    /// viewer's reflected eye, framed exactly by the glass, so the picture on the glass is the
    /// reflection. The played character's body stands where the player stands and only that camera
    /// sees it. At the sink the body plays the washing take (Kate: B01K).
    /// <para>Only Kate has a body and a take so far. While Bauica is played the glass stays a dull
    /// plate, until her model and her take (B01) exist.</para>
    /// </summary>
    public sealed class SinkMirror : MonoBehaviour
    {
        [Header("Who looks")]
        [SerializeField, Tooltip("Says who is played (ProtagonistSpeaker).")]
        private PrototypeUI _ui;
        [SerializeField] private FirstPersonController _player;
        [SerializeField, Tooltip("The player's eye (her camera).")]
        private Transform _viewer;
        [SerializeField, Tooltip("The reflection is drawn only while the eye is this close to the glass (m).")]
        private float _liveDistance = 2.2f;

        [Header("Glass")]
        [SerializeField, Tooltip("A Unity Quad: its visible face looks into the room.")]
        private Renderer _glass;
        [SerializeField, Tooltip("The camera behind the glass (disabled in the scene; it draws only while live).")]
        private Camera _camera;
        [SerializeField, Tooltip("Pixels of the reflection: low on purpose (blurred, art bible).")]
        private Vector2Int _resolution = new Vector2Int(96, 128);
        [SerializeField, Tooltip("A dull tint over the reflection.")]
        private Color _tint = new Color(0.78f, 0.82f, 0.8f);
        [SerializeField, Tooltip("The glass when it reflects nobody (Bauica until her model exists).")]
        private Color _dull = new Color(0.16f, 0.18f, 0.18f);

        [Header("Kate")]
        [SerializeField, Tooltip("ProtagonistSpeaker while Kate is played.")]
        private string _kateSpeaker = "speaker.kate";
        [SerializeField, Tooltip("Kate's body (the cutscene body, shared: used only while no cutscene holds it).")]
        private MocapActor _kate;
        [SerializeField, Tooltip("B01K. The yaw turns Lia's recorded facing to the anchor's forward.")]
        private MocapTake _kateWash = new MocapTake { YawOffset = 129f };
        [SerializeField, Tooltip("Standing still, hands at her sides (seconds of B01K).")]
        private float _idleAt = 0.5f;

        [Header("Washing (seconds of B01K)")]
        [SerializeField, Tooltip("Where the washer stands; its forward faces the glass.")]
        private Transform _standSpot;
        [SerializeField, Min(0.1f)] private float _stepSeconds = 0.6f;
        [SerializeField, Tooltip("Just before her right hand goes to the tap.")]
        private float _washFrom = 4.0f;
        [SerializeField, Tooltip("A cut inside the rubbing, between two matching poses (0.8 cm apart): 10 s of rubbing become 3.")]
        private Vector2 _rubCut = new Vector2(8.0f, 15.03f);
        [SerializeField, Tooltip("Tap off, then she looks up into the mirror: the player has control again.")]
        private float _washTo = 22.8f;

        private RenderTexture _texture;
        private Material _glassMaterial;
        private Renderer[] _kateRenderers;
        private bool _ownsKate;
        private bool _washing;
        private bool _live;

        /// <summary>True when the player's wash is shown in the mirror (Kate, with her take).</summary>
        public bool CanWash => isActiveAndEnabled && KatePlayed && _kate != null && _kateWash.IsSet && _standSpot != null && _player != null;

        /// <summary>How long a mirrored wash holds the player, step to the sink included.</summary>
        public float WashSeconds => _stepSeconds + (_rubCut.x - _washFrom) + (_washTo - _rubCut.y);

        private bool KatePlayed => _ui != null && _ui.ProtagonistSpeaker == _kateSpeaker;

        private void Awake()
        {
            if (_glass != null) _glassMaterial = _glass.material;
            if (_kate != null) _kateRenderers = _kate.GetComponentsInChildren<Renderer>(true);
            SetLive(false);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            ReleaseKate();
            SetLive(false);
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
            }
        }

        /// <summary>
        /// The mirrored wash: the player steps to the sink facing the glass, and Kate's reflection
        /// washes (B01K, from the tap to her look up into the mirror). The caller holds the player.
        /// </summary>
        public IEnumerator Wash()
        {
            if (!CanWash) yield break;
            _washing = true;
            Vector3 glass = _glass != null ? _glass.transform.position : transform.position;
            yield return _player.StepTo(_standSpot.position, glass, _stepSeconds);
            _ownsKate = true;
            _kate.Play(_kateWash, _standSpot, _washFrom);
            while (_kate.Current == _kateWash && _kate.Seconds < _rubCut.x) yield return null;
            if (_kate.Current == _kateWash) _kate.Seek(_rubCut.y);
            while (_kate.Current == _kateWash && _kate.Seconds < _washTo) yield return null;
            // The take runs on (her hands back at her sides) and holds its last frame while she walks.
            _washing = false;
        }

        private void LateUpdate()
        {
            bool live = KatePlayed && _viewer != null && _glass != null && _camera != null && EyeInFront(out _);
            if (live != _live) SetLive(live);
            if (!live)
            {
                if (_ownsKate && !_washing) ReleaseKate();
                return;
            }

            FollowPlayer();
            Frame();
        }

        private bool EyeInFront(out float distance)
        {
            Vector3 n = GlassNormal;
            Vector3 toEye = _viewer.position - _glass.transform.position;
            distance = Vector3.Dot(toEye, n);
            return distance > 0.1f && toEye.sqrMagnitude < _liveDistance * _liveDistance;
        }

        /// <summary>Into the room: a Unity Quad's visible face looks along its −Z.</summary>
        private Vector3 GlassNormal => -_glass.transform.forward;

        /// <summary>Kate stands where the player stands, turned the way she looks (hands at her sides).</summary>
        private void FollowPlayer()
        {
            if (_kate == null || !_kateWash.IsSet || _player == null) return;
            if (_washing) return;
            bool free = !_player.InScriptedView;
            if (!free)
            {
                if (_ownsKate) ReleaseKate();
                return;
            }

            if (!_ownsKate || _kate.Current != _kateWash)
            {
                // A cutscene may hold the body: take it only when nobody shows it.
                if (_kate.gameObject.activeSelf && _kate.Current != _kateWash) return;
                _kate.Play(_kateWash, null, _idleAt);
                _kate.Freeze(true);
                _ownsKate = true;
            }

            Transform p = _player.transform;
            _kate.transform.SetPositionAndRotation(p.position, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
        }

        private void ReleaseKate()
        {
            if (_kate != null && _ownsKate && _kate.Current == _kateWash)
            {
                _kate.Stop();
                _kate.gameObject.SetActive(false);
            }

            _ownsKate = false;
            ShowKateTo(null);
        }

        /// <summary>Puts the camera at the reflected eye, framed off-axis by the glass rectangle.</summary>
        private void Frame()
        {
            Transform g = _glass.transform;
            Vector3 n = GlassNormal;
            Vector3 eye = _viewer.position;
            Vector3 centre = g.position;
            float d = Vector3.Dot(eye - centre, n);
            Vector3 reflected = eye - 2f * d * n;

            _camera.transform.SetPositionAndRotation(reflected, Quaternion.LookRotation(n, g.up));
            Vector3 right = _camera.transform.right;
            Vector3 up = _camera.transform.up;
            Vector3 halfX = g.right * (g.lossyScale.x * 0.5f);
            Vector3 halfY = g.up * (g.lossyScale.y * 0.5f);
            float l = float.MaxValue, r = float.MinValue, b = float.MaxValue, t = float.MinValue;
            foreach (Vector3 corner in new[] { centre - halfX - halfY, centre + halfX - halfY, centre - halfX + halfY, centre + halfX + halfY })
            {
                Vector3 c = corner - reflected;
                float x = Vector3.Dot(c, right);
                float y = Vector3.Dot(c, up);
                l = Mathf.Min(l, x);
                r = Mathf.Max(r, x);
                b = Mathf.Min(b, y);
                t = Mathf.Max(t, y);
            }

            // The near plane is the glass itself: the wall behind it is never drawn.
            float near = Mathf.Max(0.01f, d);
            _camera.nearClipPlane = near;
            _camera.farClipPlane = near + 20f;
            _camera.projectionMatrix = Matrix4x4.Frustum(l, r, b, t, near, near + 20f);
        }

        private void SetLive(bool live)
        {
            _live = live;
            if (_camera != null)
            {
                if (live && _texture == null)
                {
                    _texture = new RenderTexture(_resolution.x, _resolution.y, 16, RenderTextureFormat.ARGB32)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        name = "SinkMirror",
                    };
                }

                _camera.targetTexture = live ? _texture : null;
                _camera.enabled = live;
            }

            if (_glassMaterial == null) return;
            // Seen from behind the glass the picture is flipped left to right: the glass undoes it.
            _glassMaterial.SetTexture("_BaseMap", live ? _texture : null);
            _glassMaterial.SetTextureScale("_BaseMap", live ? new Vector2(-1f, 1f) : Vector2.one);
            _glassMaterial.SetTextureOffset("_BaseMap", live ? new Vector2(1f, 0f) : Vector2.zero);
            _glassMaterial.SetColor("_BaseColor", live ? _tint : _dull);
        }

        /// <summary>The reflected body is drawn by the mirror's camera only: the player never sees it directly.</summary>
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            ShowKateTo(_ownsKate && _kate != null && _kate.Current == _kateWash ? camera : null);
        }

        /// <param name="camera">null: no hiding (the body is not the mirror's).</param>
        private void ShowKateTo(Camera camera)
        {
            if (_kateRenderers == null) return;
            bool hide = camera != null && camera != _camera;
            foreach (Renderer r in _kateRenderers)
            {
                if (r != null) r.forceRenderingOff = hide;
            }
        }
    }
}
