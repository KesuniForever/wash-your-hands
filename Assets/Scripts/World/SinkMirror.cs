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
    /// sees it. At the sink the body plays the washing take (Kate: B01K; Bauica: B01, 25 Nov 2026).
    /// <para>A character without a body or a take leaves the glass a dull plate.</para>
    /// </summary>
    public sealed class SinkMirror : MonoBehaviour
    {
        /// <summary>One character the glass can show: her body, her washing take and its marks.</summary>
        private sealed class Washer
        {
            public string Speaker;
            public MocapActor Body;
            public MocapTake Take;
            public float IdleAt;
            public float WashFrom;
            public Vector2 RubCut;
            public float WashTo;
            public Renderer[] Renderers;

            public bool IsSet => Body != null && Take != null && Take.IsSet;

            public bool Shows => IsSet && Body.Current == Take;

            public float WashSeconds(float step) => step + (RubCut.x - WashFrom) + (WashTo - RubCut.y);
        }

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
        [SerializeField, Tooltip("The glass when it reflects nobody (a character without a body or a take).")]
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

        [Header("Bauica (seconds of B01)")]
        [SerializeField, Tooltip("ProtagonistSpeaker while Bauica is played.")]
        private string _bauicaSpeaker = "speaker.bauica";
        [SerializeField, Tooltip("Bauica's mirror body (her own: no cutscene uses it).")]
        private MocapActor _bauica;
        [SerializeField, Tooltip("B01. The yaw turns Lia's recorded facing to the anchor's forward.")]
        private MocapTake _bauicaWash = new MocapTake { YawOffset = 168f };
        [SerializeField, Tooltip("Shown while she walks: the flat look she holds after washing, head level.")]
        private float _bauicaIdleAt = 18f;
        [SerializeField, Tooltip("Just before her right hand goes to the tap.")]
        private float _bauicaWashFrom = 3.3f;
        [SerializeField, Tooltip("A cut inside the rubbing, between two matching poses (4 cm over both hands, both index fingers and the head): 6.5 s of rubbing become 4.")]
        private Vector2 _bauicaRubCut = new Vector2(8.97f, 11.57f);
        [SerializeField, Tooltip("Tap off, her head comes up to the mirror and holds: the player has control again.")]
        private float _bauicaWashTo = 16.5f;

        private RenderTexture _texture;
        private Material _glassMaterial;
        private Washer _kateWasher;
        private Washer _bauicaWasher;
        private Washer _owned;
        private bool _washing;
        private bool _live;

        /// <summary>True when the player's wash is shown in the mirror (the played character has a body and a take).</summary>
        public bool CanWash => isActiveAndEnabled && Played != null && _standSpot != null && _player != null;

        /// <summary>How long a mirrored wash holds the player, step to the sink included.</summary>
        public float WashSeconds => Played != null ? Played.WashSeconds(_stepSeconds) : 0f;

        /// <summary>The character played now, if the glass can show her.</summary>
        private Washer Played
        {
            get
            {
                if (_ui == null) return null;
                string speaker = _ui.ProtagonistSpeaker;
                if (_kateWasher != null && _kateWasher.IsSet && speaker == _kateWasher.Speaker) return _kateWasher;
                if (_bauicaWasher != null && _bauicaWasher.IsSet && speaker == _bauicaWasher.Speaker) return _bauicaWasher;
                return null;
            }
        }

        private void Awake()
        {
            if (_glass != null) _glassMaterial = _glass.material;
            _kateWasher = new Washer
            {
                Speaker = _kateSpeaker, Body = _kate, Take = _kateWash, IdleAt = _idleAt,
                WashFrom = _washFrom, RubCut = _rubCut, WashTo = _washTo,
                Renderers = _kate != null ? _kate.GetComponentsInChildren<Renderer>(true) : null,
            };
            _bauicaWasher = new Washer
            {
                Speaker = _bauicaSpeaker, Body = _bauica, Take = _bauicaWash, IdleAt = _bauicaIdleAt,
                WashFrom = _bauicaWashFrom, RubCut = _bauicaRubCut, WashTo = _bauicaWashTo,
                Renderers = _bauica != null ? _bauica.GetComponentsInChildren<Renderer>(true) : null,
            };
            SetLive(false);
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += OnBeginCamera;

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Release();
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
        /// The mirrored wash: the player steps to the sink facing the glass, and the played
        /// character's reflection washes (from the tap to her look up into the mirror). The caller
        /// holds the player.
        /// </summary>
        public IEnumerator Wash()
        {
            Washer w = Played;
            if (!CanWash || w == null) yield break;
            _washing = true;
            Vector3 glass = _glass != null ? _glass.transform.position : transform.position;
            yield return _player.StepTo(_standSpot.position, glass, _stepSeconds);
            if (_owned != null && _owned != w) Release();
            _owned = w;
            w.Body.Play(w.Take, _standSpot, w.WashFrom);
            while (w.Body.Current == w.Take && w.Body.Seconds < w.RubCut.x) yield return null;
            if (w.Body.Current == w.Take) w.Body.Seek(w.RubCut.y);
            while (w.Body.Current == w.Take && w.Body.Seconds < w.WashTo) yield return null;
            // The take runs on and holds its last frame while she walks.
            _washing = false;
        }

        private void LateUpdate()
        {
            Washer w = Played;
            bool live = w != null && _viewer != null && _glass != null && _camera != null && EyeInFront(out _);
            if (live != _live) SetLive(live);
            // The played character changed: the other body goes back.
            if (_owned != null && _owned != w && !_washing) Release();
            if (!live)
            {
                if (_owned != null && !_washing) Release();
                return;
            }

            FollowPlayer(w);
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

        /// <summary>The body stands where the player stands, turned the way she looks.</summary>
        private void FollowPlayer(Washer w)
        {
            if (_player == null || _washing) return;
            if (_player.InScriptedView)
            {
                if (_owned != null) Release();
                return;
            }

            if (_owned != w || !w.Shows)
            {
                // A cutscene may hold the body: take it only when nobody shows it.
                if (w.Body.gameObject.activeSelf && w.Body.Current != w.Take) return;
                w.Body.Play(w.Take, null, w.IdleAt);
                w.Body.Freeze(true);
                _owned = w;
            }

            Transform p = _player.transform;
            w.Body.transform.SetPositionAndRotation(p.position, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
        }

        private void Release()
        {
            Washer w = _owned;
            _owned = null;
            if (w == null) return;
            if (w.Shows)
            {
                w.Body.Stop();
                w.Body.gameObject.SetActive(false);
            }

            ShowTo(w, null);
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
            ShowTo(_owned, _owned != null && _owned.Shows ? camera : null);
        }

        /// <param name="camera">null: no hiding (the body is not the mirror's).</param>
        private void ShowTo(Washer w, Camera camera)
        {
            if (w == null || w.Renderers == null) return;
            bool hide = camera != null && camera != _camera;
            foreach (Renderer r in w.Renderers)
            {
                if (r != null) r.forceRenderingOff = hide;
            }
        }
    }
}
