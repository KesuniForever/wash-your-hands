using System;
using System.Collections.Generic;
using UnityEngine;

namespace WashYourHands.UI
{
    /// <summary>
    /// Printed pages and the busted ending's document inserts (Khelda's playtest no. 20, 30 Nov 2026).
    /// A paper close-up can show a printed page (the attendance book) instead of composed text, with the
    /// writing choices under it. During a cutscene an insert shows a document full screen, read-only and
    /// under the subtitles: a printed page, or the recorder's list of recordings. An insert opens no panel,
    /// so the cutscene keeps its controls and nothing on it can be clicked.
    /// </summary>
    public sealed partial class PrototypeUI
    {
        // The page and its writing choices sit above the subtitles (a thought said as the book opens).
        private const float PageScreenShare = 0.62f;
        private const float PageCentreY = 0.45f;
        private const float InsertPageShare = 0.74f;

        private Texture _paperImage;
        private Texture _insertPage;
        private CctvRecordings _insertRecordings;

        /// <summary>
        /// Opens a 2D paper close-up of a printed <paramref name="page"/>, with optional writing choices
        /// (labels already localized) under it. Choosing one closes the page, then runs its action.
        /// </summary>
        public void ShowPaperImage(Texture page, IList<(string label, Action action)> choices, Action onClose = null)
        {
            ShowPaperText(string.Empty, choices, onClose);
            _paperImage = page;
        }

        /// <summary>True while a cutscene insert is on screen.</summary>
        public bool InsertShown => _insertPage != null || _insertRecordings != null;

        /// <summary>Shows a printed page full screen, read-only, until <see cref="HideInsert"/>.</summary>
        public void ShowInsertPage(Texture page)
        {
            _insertRecordings = null;
            _insertPage = page;
        }

        /// <summary>Shows the recorder's list of <paramref name="recordings"/>, read-only, until <see cref="HideInsert"/>.</summary>
        public void ShowInsertRecordings(CctvRecordings recordings)
        {
            _insertPage = null;
            _insertRecordings = recordings;
        }

        /// <summary>Takes the cutscene insert off the screen.</summary>
        public void HideInsert()
        {
            _insertPage = null;
            _insertRecordings = null;
        }

        private void DrawPaperImage(float w, float h)
        {
            float pageH = Mathf.Min(h * PageScreenShare, _paperImage.height);
            float pageW = pageH * _paperImage.width / _paperImage.height;
            float choiceW = Mathf.Max(pageW, 460f);

            var buttonHeights = new float[_paperChoices.Count];
            float extra = _paperChoices.Count > 0 ? 12f : 0f;
            for (int i = 0; i < _paperChoices.Count; i++)
            {
                buttonHeights[i] = Mathf.Max(40f, _buttonStyle.CalcHeight(new GUIContent(_paperChoices[i].label), choiceW));
                extra += buttonHeights[i] + 8f;
            }

            var page = new Rect(w * 0.5f - pageW * 0.5f, h * PageCentreY - (pageH + extra) * 0.5f, pageW, pageH);
            var whole = new Rect(w * 0.5f - Mathf.Max(pageW, choiceW) * 0.5f, page.y, Mathf.Max(pageW, choiceW), pageH + extra);
            if (ClickedOutside(whole)) { ClosePanel(); return; }

            GUI.color = UiColor.Fix(new Color(0f, 0f, 0f, 0.6f));
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(page, _paperImage, ScaleMode.ScaleToFit);

            float by = page.yMax + 12f;
            for (int i = 0; i < _paperChoices.Count; i++)
            {
                var buttonRect = new Rect(w * 0.5f - choiceW * 0.5f, by, choiceW, buttonHeights[i]);
                if (GUI.Button(buttonRect, _paperChoices[i].label, _buttonStyle))
                {
                    Action action = _paperChoices[i].action;
                    ClosePanel();
                    action?.Invoke();
                    return;
                }

                by += buttonHeights[i] + 8f;
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        private void DrawInsert(float w, float h)
        {
            if (!InsertShown) return;
            GUI.color = UiColor.Fix(new Color(0f, 0f, 0f, 0.72f));
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (_insertPage != null)
            {
                // A little above the middle, so the line under it stays clear of the page.
                float pageH = Mathf.Min(h * InsertPageShare, _insertPage.height);
                float pageW = pageH * _insertPage.width / _insertPage.height;
                GUI.DrawTexture(new Rect(w * 0.5f - pageW * 0.5f, h * 0.45f - pageH * 0.5f, pageW, pageH), _insertPage, ScaleMode.ScaleToFit);
                return;
            }

            DrawRecordingsInsert(w, h);
        }

        /// <summary>
        /// The recorder's list as Gerald and the police see it in the morning: each clip, the deleted ones
        /// marked, the ones that still show Bauica in red, and what the first of those shows.
        /// </summary>
        private void DrawRecordingsInsert(float w, float h)
        {
            var mono = new GUIStyle(_bubbleStyle) { fontSize = 20, wordWrap = true };
            mono.normal.textColor = UiColor.Fix(new Color(0.75f, 0.9f, 0.78f));
            var head = new GUIStyle(mono) { wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset(10, 10, 0, 0) };
            List<CctvRecordings.Clip> clips = _insertRecordings.Clips;

            float rectW = Mathf.Min(900f, w * 0.6f);
            float rowH = 46f;
            float rectH = 70f + clips.Count * rowH + 120f;
            var rect = new Rect(w * 0.5f - rectW * 0.5f, h * 0.45f - rectH * 0.5f, rectW, rectH);
            GUI.color = UiColor.Fix(new Color(0.04f, 0.06f, 0.05f));
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            float pad = 20f;
            GUI.Label(new Rect(rect.x + pad, rect.y + 14f, rect.width - 2f * pad, 32f), _localizer.Get("cctv.del.title"), head);

            float y = rect.y + 60f;
            string shown = null;
            foreach (CctvRecordings.Clip clip in clips)
            {
                bool evidence = clip.ShowsBauica && !clip.Deleted;
                string label = clip.Deleted
                    ? "[–]  " + _localizer.Get(clip.LabelKey) + "  " + _localizer.Get("ui.cctv.deleted")
                    : (evidence ? "●  " : "    ") + _localizer.Get(clip.LabelKey);
                mono.normal.textColor = UiColor.Fix(clip.Deleted ? new Color(0.45f, 0.55f, 0.48f)
                    : evidence ? new Color(1f, 0.5f, 0.45f) : new Color(0.75f, 0.9f, 0.78f));
                GUI.Label(new Rect(rect.x + pad, y, rect.width - 2f * pad, rowH), label, mono);
                if (evidence && shown == null) shown = _localizer.Get(clip.PreviewKey);
                y += rowH;
            }

            mono.normal.textColor = UiColor.Fix(new Color(0.75f, 0.9f, 0.78f));
            if (shown != null) GUI.Label(new Rect(rect.x + pad, y + 10f, rect.width - 2f * pad, rect.yMax - y - 20f), shown, mono);
        }
    }
}
