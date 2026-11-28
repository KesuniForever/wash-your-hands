using System;
using UnityEditor;
using WashYourHands.Localization;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Keeps every <see cref="Localizer"/> in step with its CSV in the editor (Claude, 27 Nov 2026).
    /// A Localizer parses its CSV once and keeps the table until the next domain reload, so an
    /// edit to Assets/Localization/strings.csv did not show in Play mode: a new credits line was
    /// missing while the file had it. When any .csv is imported, this drops each Localizer's
    /// table; the next lookup reads the new text. Editor only; builds always parse the shipped file.
    /// </summary>
    internal sealed class LocalizerReimport : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!AnyCsv(imported) && !AnyCsv(moved)) return;

            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(Localizer)))
            {
                var localizer = AssetDatabase.LoadAssetAtPath<Localizer>(AssetDatabase.GUIDToAssetPath(guid));
                if (localizer != null) localizer.ReloadTable();
            }
        }

        private static bool AnyCsv(string[] paths)
        {
            foreach (string path in paths)
            {
                if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }
    }
}
