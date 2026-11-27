using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Localization;

namespace WashYourHands.Shell
{
    /// <summary>
    /// The shell's single entry asset, loaded from Resources (<c>Assets/Scripts/Shell/Resources/ShellConfig.asset</c>)
    /// so settings load before the first scene and any scene (MainMenu or Greybox_Apotek played
    /// directly) finds the same references: defaults, theme, the Localizer and the controls asset.
    /// </summary>
    [CreateAssetMenu(fileName = "ShellConfig", menuName = "Wash Your Hands/Shell Config")]
    public sealed class ShellConfig : ScriptableObject
    {
        /// <summary>Resources path of the config asset.</summary>
        public const string ResourcePath = "ShellConfig";

        [SerializeField] private SettingsDefaults _defaults;
        [SerializeField] private ShellTheme _theme;
        [SerializeField] private Localizer _localizer;
        [SerializeField, Tooltip("WYH_Controls; the KeyList and footer hints read its bindings.")]
        private InputActionAsset _controls;

        private static ShellConfig _instance;
        private static bool _missingLogged;

        /// <summary>The loaded config, or null when the asset is missing (logged once).</summary>
        public static ShellConfig Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<ShellConfig>(ResourcePath);
                    if (_instance == null && !_missingLogged)
                    {
                        _missingLogged = true;
                        Debug.LogError("[Shell] Resources/" + ResourcePath + " is missing; settings use code defaults.");
                    }
                }

                return _instance;
            }
        }

        /// <summary>Settings defaults asset.</summary>
        public SettingsDefaults Defaults => _defaults;

        /// <summary>Shell theme asset.</summary>
        public ShellTheme Theme => _theme;

        /// <summary>The game's Localizer (Assets/Settings/Gameplay/Localizer.asset).</summary>
        public Localizer Localizer => _localizer;

        /// <summary>The WYH_Controls input actions asset.</summary>
        public InputActionAsset Controls => _controls;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _missingLogged = false;
        }
    }

    /// <summary>
    /// Text lookup for shell code. Goes through the same Localizer asset every scene uses; a
    /// missing Localizer shows the key so QA catches it.
    /// </summary>
    public static class ShellText
    {
        /// <summary>The game's Localizer, or null.</summary>
        public static Localizer Localizer => ShellConfig.Instance != null ? ShellConfig.Instance.Localizer : null;

        /// <summary>Text for <paramref name="key"/>.</summary>
        public static string Get(string key)
        {
            Localizer l = Localizer;
            return l != null ? l.Get(key) : key;
        }

        /// <summary>Text for <paramref name="key"/> with {0}, {1}... filled in.</summary>
        public static string Format(string key, params object[] args)
        {
            Localizer l = Localizer;
            return l != null ? l.Format(key, args) : key;
        }
    }
}
