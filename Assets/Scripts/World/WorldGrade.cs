using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WashYourHands.World
{
    /// <summary>
    /// The world's look per light state (art bible, "Painted Night Shift"): a post-processing profile
    /// on a global Volume plus the matching painted skybox, one pair per <see cref="State"/>. A second,
    /// higher-priority Volume carries only the player's brightness setting as post exposure, so the
    /// state profiles never touch exposure. Lives on PostFX_Global in Greybox_Apotek.
    /// Directors call <see cref="Set"/>; the settings screen sets <see cref="BrightnessEv"/>. Both are
    /// static and safe to call before this object exists (technical-artist polish pass, 26 Nov 2026).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldGrade : MonoBehaviour
    {
        /// <summary>The light states that have their own grade and sky.</summary>
        public enum State
        {
            /// <summary>Night 1: full cold blue grade in the shadows, medium contrast.</summary>
            Night1,
            /// <summary>The last night: Night 1's blue, a quarter less saturation, more contrast.</summary>
            LastNight,
            /// <summary>Day 2: no blue grade, neutral-warm, flat and high-key.</summary>
            Day,
            /// <summary>Escaped (Lolos) morning: pale, slightly cold, low contrast, the clearest frame.</summary>
            EndLolos,
            /// <summary>Confessed (Mengaku) morning: overcast grey-blue, low-medium contrast.</summary>
            EndMengaku,
            /// <summary>Caught (Gagal) morning: neutral, hard, the highest contrast.</summary>
            EndGagal,
        }

        /// <summary>Lowest brightness setting, in EV.</summary>
        public const float MinBrightnessEv = -1f;

        /// <summary>Highest brightness setting, in EV.</summary>
        public const float MaxBrightnessEv = 1f;

        [System.Serializable]
        private struct Look
        {
            public VolumeProfile profile;
            public Material sky;

            [Tooltip("Distance fog colour (exponential squared). Fog level is the main mood axis (art bible §2): " +
                     "the street and the distance carry it, the interior stays readable.")]
            public Color fogColor;

            [Tooltip("Exponential-squared fog density; 0 turns the fog off (fog level 0, the clearest frames).")]
            [Min(0f)] public float fogDensity;
        }

        [Tooltip("State applied in Awake when nothing was requested before this object woke.")]
        [SerializeField] private State _initialState = State.Night1;

        [Header("Volumes (children of PostFX_Global)")]
        [Tooltip("Global, priority 10: the current state's profile.")]
        [SerializeField] private Volume _stateVolume;
        [Tooltip("Global, priority 11: the incoming profile during a blend; weight 0 and disabled otherwise.")]
        [SerializeField] private Volume _blendVolume;
        [Tooltip("Global, priority 50: post exposure only (BrightnessEv). Its profile is built at runtime.")]
        [SerializeField] private Volume _brightnessVolume;

        [Header("Looks (post profile + sky per state)")]
        [SerializeField] private Look _night1;
        [SerializeField] private Look _lastNight;
        [SerializeField] private Look _day;
        [SerializeField] private Look _endLolos;
        [SerializeField] private Look _endMengaku;
        [SerializeField] private Look _endGagal;

        private static WorldGrade s_instance;
        private static bool s_hasRequest;
        private static State s_request;
        private static float s_brightnessEv;

        private VolumeProfile _brightnessProfile;
        private ColorAdjustments _exposure;
        private Material _skyBlend;
        private Look _current;
        private Look _blendTarget;
        private float _blendSeconds;
        private float _blendElapsed;

        /// <summary>The state last applied, or last requested before this object existed.</summary>
        public static State Current { get; private set; } = State.Night1;

        /// <summary>
        /// Player brightness in EV, clamped to <see cref="MinBrightnessEv"/>..<see cref="MaxBrightnessEv"/>,
        /// default 0, applied as post exposure on the brightness Volume. It is a static, so it survives
        /// scene loads and is re-applied in Awake. Saving it between sessions is the settings screen's job.
        /// </summary>
        public static float BrightnessEv
        {
            get => s_brightnessEv;
            set
            {
                s_brightnessEv = Mathf.Clamp(value, MinBrightnessEv, MaxBrightnessEv);
                if (s_instance != null) s_instance.ApplyBrightness();
            }
        }

        /// <summary>
        /// Switches the world to <paramref name="state"/>: its post profile and its sky. With
        /// <paramref name="blendSeconds"/> above 0 both cross-fade over that many unscaled seconds;
        /// 0 cuts. Called before PostFX_Global has woken, the request is kept and applied, as a cut,
        /// in its Awake. A new call during a blend lands the running blend first.
        /// </summary>
        /// <param name="state">The light state to show.</param>
        /// <param name="blendSeconds">Cross-fade length in seconds; 0 or less cuts.</param>
        public static void Set(State state, float blendSeconds = 0f)
        {
            Current = state;
            if (s_instance == null)
            {
                s_hasRequest = true;
                s_request = state;
                return;
            }

            s_instance.Apply(state, blendSeconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // s_instance is not cleared here: with Enter Play Mode Options this can run after Awake. A destroyed instance already reads as null.
            s_hasRequest = false;
            s_brightnessEv = 0f;
            Current = State.Night1;
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Debug.LogWarning("[WorldGrade] A second WorldGrade was found; this one is disabled.", this);
                enabled = false;
                return;
            }

            s_instance = this;
            BuildBrightnessProfile();
            ApplyBrightness();

            State start = s_hasRequest ? s_request : _initialState;
            s_hasRequest = false;
            Current = start;
            Apply(start, 0f);
        }

        private void OnDestroy()
        {
            if (s_instance != this) return;
            s_instance = null;
            if (_exposure != null) Destroy(_exposure);
            if (_brightnessProfile != null) Destroy(_brightnessProfile);
            if (_skyBlend != null) Destroy(_skyBlend);
        }

        private void Update()
        {
            if (_blendSeconds <= 0f) return;

            _blendElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_blendElapsed / _blendSeconds);
            if (_blendVolume != null) _blendVolume.weight = t;
            if (_skyBlend != null && RenderSettings.skybox == _skyBlend) _skyBlend.Lerp(_current.sky, _blendTarget.sky, t);
            ApplyFog(Color.Lerp(_current.fogColor, _blendTarget.fogColor, t), Mathf.Lerp(_current.fogDensity, _blendTarget.fogDensity, t));
            if (t >= 1f) FinishBlend();
        }

        private void Apply(State state, float blendSeconds)
        {
            Look look = LookFor(state);
            FinishBlend();

            if (blendSeconds <= 0f || _blendVolume == null || _stateVolume == null || look.profile == null)
            {
                Cut(look, state);
                return;
            }

            _blendTarget = look;
            _blendSeconds = blendSeconds;
            _blendElapsed = 0f;
            _blendVolume.sharedProfile = look.profile;
            _blendVolume.weight = 0f;
            _blendVolume.enabled = true;

            if (_current.sky != null && look.sky != null && _current.sky != look.sky && _current.sky.shader == look.sky.shader)
            {
                if (_skyBlend == null) _skyBlend = new Material(_current.sky) { name = "Sky_Blend (runtime)", hideFlags = HideFlags.DontSave };
                else _skyBlend.CopyPropertiesFromMaterial(_current.sky);
                RenderSettings.skybox = _skyBlend;
            }
        }

        private void FinishBlend()
        {
            if (_blendSeconds <= 0f) return;
            _blendSeconds = 0f;
            Cut(_blendTarget, Current);
        }

        private void Cut(Look look, State state)
        {
            if (look.profile == null || look.sky == null)
                Debug.LogWarning($"[WorldGrade] {state} is missing its profile or sky on {name}.", this);

            if (_stateVolume != null && look.profile != null) _stateVolume.sharedProfile = look.profile;
            if (_blendVolume != null)
            {
                _blendVolume.weight = 0f;
                _blendVolume.enabled = false;
            }

            if (look.sky != null) RenderSettings.skybox = look.sky;
            ApplyFog(look.fogColor, look.fogDensity);
            _current = look;
        }

        /// <summary>
        /// Exponential-squared distance fog; a density of 0 turns it off. Khelda's playtest, 27 Nov 2026:
        /// the night wants a thick grey-blue fog (references: PS2 survival horror), so the fog moved from a
        /// fixed scene setting to the state, where Day 2 and the clear endings can drop it.
        /// </summary>
        private static void ApplyFog(Color color, float density)
        {
            RenderSettings.fog = density > 0f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = color;
            RenderSettings.fogDensity = density;
        }

        private Look LookFor(State state)
        {
            switch (state)
            {
                case State.LastNight: return _lastNight;
                case State.Day: return _day;
                case State.EndLolos: return _endLolos;
                case State.EndMengaku: return _endMengaku;
                case State.EndGagal: return _endGagal;
                default: return _night1;
            }
        }

        private void BuildBrightnessProfile()
        {
            if (_brightnessVolume == null)
            {
                Debug.LogWarning("[WorldGrade] No brightness Volume assigned; BrightnessEv has no effect.", this);
                return;
            }

            _brightnessProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _brightnessProfile.name = "PP_Brightness (runtime)";
            _brightnessProfile.hideFlags = HideFlags.DontSave;
            _exposure = _brightnessProfile.Add<ColorAdjustments>(false);
            _exposure.postExposure.Override(0f);
            _brightnessVolume.sharedProfile = _brightnessProfile;
        }

        private void ApplyBrightness()
        {
            if (_exposure != null) _exposure.postExposure.Override(s_brightnessEv);
        }
    }
}
