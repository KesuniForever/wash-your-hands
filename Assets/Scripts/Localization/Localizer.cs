using System;
using UnityEngine;

namespace WashYourHands.Localization
{
    /// <summary>
    /// The game's text source. Holds the CSV table and the current language; components get
    /// text by key through a reference to this asset (no hardcoded player-facing strings).
    /// During the prototype the default is Indonesian for playtests with our pharmacy consultant; the jam release
    /// defaults to English.
    /// </summary>
    [CreateAssetMenu(fileName = "Localizer", menuName = "Wash Your Hands/Localizer")]
    public sealed class Localizer : ScriptableObject
    {
        [SerializeField, Tooltip("CSV with header key,id,en.")]
        private TextAsset _csv;

        // English on screen only (Khelda, 15 Nov 2026: "jangan ada yang bahasa indonesia").
        // The "id" column stays as the writing source and for the F12 playtest toggle.
        [SerializeField, Tooltip("Language used at start: \"id\" or \"en\". The game ships in \"en\".")]
        private string _defaultLanguage = "en";

        [NonSerialized] private StringTable _table;
        [NonSerialized] private string _language;

        /// <summary>Raised after <see cref="Language"/> changes.</summary>
        public event Action LanguageChanged;

        /// <summary>The current language code.</summary>
        public string Language
        {
            get => string.IsNullOrEmpty(_language) ? _defaultLanguage : _language;
            set
            {
                if (value == Language) return;
                _language = value;
                LanguageChanged?.Invoke();
            }
        }

        /// <summary>Text for <paramref name="key"/> in the current language.</summary>
        public string Get(string key) => Table.Get(Language, key);

        /// <summary>Text for <paramref name="key"/> with {0}, {1}... filled from <paramref name="args"/>.</summary>
        public string Format(string key, params object[] args) => string.Format(Get(key), args);

        /// <summary>True when <paramref name="key"/> is in the table.</summary>
        public bool Has(string key) => !string.IsNullOrEmpty(key) && Table.Contains(key);

        /// <summary>Switches between the two shipped languages.</summary>
        public void ToggleLanguage() => Language = Language == "id" ? "en" : "id";

        /// <summary>
        /// Drops the parsed table so the next lookup re-reads the CSV; the language stays. The
        /// editor calls it when a CSV is reimported (Assets/Editor/LocalizerReimport.cs), because
        /// the table otherwise lives until the next domain reload and shows the old text.
        /// </summary>
        public void ReloadTable() => _table = null;

        private StringTable Table
        {
            get
            {
                if (_table == null)
                {
                    _table = new StringTable(_csv != null ? _csv.text : "key,id,en\n");
                }

                return _table;
            }
        }

        private void OnEnable()
        {
            // Re-read the CSV after edits and domain reloads.
            _table = null;
            _language = null;
        }
    }
}
