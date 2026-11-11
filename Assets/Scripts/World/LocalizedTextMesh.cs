using UnityEngine;
using WashYourHands.Localization;

namespace WashYourHands.World
{
    /// <summary>
    /// Text in the game world (poster, wallpaper, sticky note) that follows the language the
    /// player picked (concept document, "Menit pertama": world text follows the game language).
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public sealed class LocalizedTextMesh : MonoBehaviour
    {
        [SerializeField] private Localizer _localizer;
        [SerializeField] private string _key;

        private TextMesh _text;

        /// <summary>The text's localization key; setting it shows the new text at once (the owner's note changes).</summary>
        public string Key
        {
            get => _key;
            set
            {
                _key = value;
                Apply();
            }
        }

        private void OnEnable()
        {
            _text = GetComponent<TextMesh>();
            if (_localizer != null) _localizer.LanguageChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (_localizer != null) _localizer.LanguageChanged -= Apply;
        }

        private void Apply()
        {
            if (_text != null && _localizer != null) _text.text = _localizer.Get(_key);
        }
    }
}
