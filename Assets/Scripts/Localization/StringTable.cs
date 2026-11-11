using System;
using System.Collections.Generic;
using System.Text;

namespace WashYourHands.Localization
{
    /// <summary>
    /// A two-language text table read from CSV (header: key,id,en). Plain C# so it can be
    /// unit tested. Fields may be quoted; a quoted field can hold commas, line breaks and
    /// doubled quotes (""). The game ships in English and Indonesian
    /// (design/concept-document.md, Bahasa).
    /// </summary>
    public sealed class StringTable
    {
        private readonly Dictionary<string, Dictionary<string, string>> _byLanguage =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Language codes found in the header, in column order (for example "id", "en").</summary>
        public IReadOnlyList<string> Languages { get; }

        /// <summary>Parses CSV text. The first column is the key; every other column is a language.</summary>
        /// <param name="csv">The CSV contents.</param>
        public StringTable(string csv)
        {
            if (csv == null) throw new ArgumentNullException(nameof(csv));

            List<List<string>> rows = ParseRows(csv);
            if (rows.Count == 0) throw new FormatException("CSV has no header row.");

            List<string> header = rows[0];
            var languages = new List<string>();
            for (int c = 1; c < header.Count; c++)
            {
                string code = header[c].Trim();
                languages.Add(code);
                _byLanguage[code] = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            Languages = languages;

            for (int r = 1; r < rows.Count; r++)
            {
                List<string> row = rows[r];
                if (row.Count == 0 || string.IsNullOrWhiteSpace(row[0])) continue;

                string key = row[0].Trim();
                for (int c = 1; c < header.Count && c < row.Count; c++)
                {
                    _byLanguage[languages[c - 1]][key] = row[c];
                }
            }
        }

        /// <summary>
        /// Looks up <paramref name="key"/> in <paramref name="language"/>. Falls back to the
        /// first language with a non-empty value, then to a visible "⟦key⟧" marker so a
        /// missing line is never silently blank.
        /// </summary>
        public string Get(string language, string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (_byLanguage.TryGetValue(language ?? string.Empty, out var table) &&
                table.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value))
            {
                return value;
            }

            foreach (string code in Languages)
            {
                if (_byLanguage[code].TryGetValue(key, out string fallback) && !string.IsNullOrEmpty(fallback))
                {
                    return fallback;
                }
            }

            return "⟦" + key + "⟧";
        }

        /// <summary>True when <paramref name="key"/> exists in any language column.</summary>
        public bool Contains(string key)
        {
            foreach (var table in _byLanguage.Values)
            {
                if (table.ContainsKey(key)) return true;
            }

            return false;
        }

        private static List<List<string>> ParseRows(string csv)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < csv.Length; i++)
            {
                char ch = csv[i];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < csv.Length && csv[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else field.Append(ch);
                    continue;
                }

                switch (ch)
                {
                    case '"': inQuotes = true; break;
                    case ',': row.Add(field.ToString()); field.Clear(); break;
                    case '\r': break;
                    case '\n':
                        row.Add(field.ToString()); field.Clear();
                        rows.Add(row); row = new List<string>();
                        break;
                    default:
                        if (ch != '﻿') field.Append(ch);
                        break;
                }
            }

            if (field.Length > 0 || row.Count > 0)
            {
                row.Add(field.ToString());
                rows.Add(row);
            }

            return rows;
        }
    }
}
