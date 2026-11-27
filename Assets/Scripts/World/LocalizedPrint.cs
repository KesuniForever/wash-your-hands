using UnityEngine;
using WashYourHands.Localization;

namespace WashYourHands.World
{
    /// <summary>
    /// A print on a prop whose words are painted into the picture (the calendar, the office
    /// poster): shows the print of the game language, like <see cref="LocalizedTextMesh"/> does
    /// for loose text. It sets the texture on one material slot of this renderer through a
    /// property block, so the shared material keeps its own print. Khelda's playtest,
    /// 26 Nov 2026: the words used to be a TextMesh laid over a blank print.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class LocalizedPrint : MonoBehaviour
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        [SerializeField] private Localizer _localizer;

        [SerializeField, Min(0), Tooltip("Material slot that shows the print.")]
        private int _slot = 1;

        [SerializeField, Tooltip("Print with Indonesian words (language \"id\", the F12 playtest toggle).")]
        private Texture _indonesian;

        [SerializeField, Tooltip("Print with English words (every other language; the game ships in \"en\").")]
        private Texture _english;

        private Renderer _renderer;
        private MaterialPropertyBlock _block;

        /// <summary>The print the current language shows (English without a localizer).</summary>
        public Texture Current => _localizer != null && _localizer.Language == "id" ? _indonesian : _english;

        private void OnEnable()
        {
            if (_localizer != null) _localizer.LanguageChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (_localizer != null) _localizer.LanguageChanged -= Apply;
        }

        private void Apply()
        {
            Texture print = Current;
            if (print == null) return;
            if (_renderer == null) _renderer = GetComponent<Renderer>();
            if (_slot >= _renderer.sharedMaterials.Length) return;

            _block ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_block, _slot);
            _block.SetTexture(BaseMap, print);
            _renderer.SetPropertyBlock(_block, _slot);
        }
    }
}
