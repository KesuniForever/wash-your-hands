using System;
using UnityEngine;
using WashYourHands.Localization;

namespace WashYourHands.World
{
    /// <summary>
    /// A painted print whose words change with the story as well as the language: the owner's note
    /// on the back-room wall ("Stock must match. I check every morning.", then the last night's
    /// wording). Like <see cref="LocalizedPrint"/>, it sets the texture on one material slot through a
    /// property block. Khelda's playtest, 29 Nov 2026: the words were a blurry TextMesh on a plain quad.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class KeyedPrint : MonoBehaviour
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        /// <summary>One wording's print, in both languages.</summary>
        [Serializable]
        public struct Print
        {
            /// <summary>The text key this print was painted for (strings.csv).</summary>
            public string Key;
            /// <summary>The print with Indonesian words.</summary>
            public Texture Indonesian;
            /// <summary>The print with English words.</summary>
            public Texture English;
        }

        [SerializeField] private Localizer _localizer;

        [SerializeField, Min(0), Tooltip("Material slot that shows the print.")]
        private int _slot;

        [SerializeField, Tooltip("The text key the prop carries now.")]
        private string _key = "world.sticky";

        [SerializeField] private Print[] _prints = Array.Empty<Print>();

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private string[] _keys;

        /// <summary>The text key shown; setting it shows that wording's print at once.</summary>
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
            if (_localizer != null) _localizer.LanguageChanged += Apply;
            Apply();
        }

        private void OnDisable()
        {
            if (_localizer != null) _localizer.LanguageChanged -= Apply;
        }

        private void Apply()
        {
            if (_keys == null || _keys.Length != _prints.Length)
            {
                _keys = new string[_prints.Length];
                for (int i = 0; i < _prints.Length; i++) _keys[i] = _prints[i].Key;
            }

            int index = PrintChoice.IndexOf(_keys, _key);
            if (index < 0) return;
            Print p = _prints[index];
            Texture print = PrintChoice.UsesIndonesian(_localizer != null ? _localizer.Language : null) ? p.Indonesian : p.English;
            if (print == null) print = p.English != null ? p.English : p.Indonesian;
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
