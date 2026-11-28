using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using WashYourHands.Shell;

namespace WashYourHands.UI
{
    /// <summary>
    /// The face-to-face dialogue choices (design/ux/ui-theme-refresh.md §5.2; Khelda, 28 Nov 2026: white and
    /// glowing, "rada dreamy tp thriller", short text). A ring with a water drop sits at the centre of the screen
    /// and the options sit around it, up, left, right and down (<see cref="ChoiceRules.Slots"/>). They are picked
    /// with W/A/S/D, the arrows or a click. A key already held when the choices open never picks one
    /// (<see cref="ChoiceRules.PickSlot"/>). The other person's line stays in the subtitle zone with their
    /// name; a prompt with no speaker is a caption above the options. Timed choices show the time left as a ring
    /// that empties clockwise and turns red near the end.
    /// </summary>
    public sealed partial class PrototypeUI
    {
        private static readonly string[] SlotLetters = { "W", "A", "D", "S" }; // by ChoiceSlot: Up, Left, Right, Down

        /// <summary>A ring label fitted to its bar: the text it was made from, the room and base size it was fitted to, and the result.</summary>
        private struct ChoiceFit
        {
            public string Source;
            public float Width;
            public int BasePx;
            public int Px;
        }

        private readonly Rect[] _choiceRects = new Rect[4];
        private readonly KeyState[] _slotKeys = new KeyState[4];
        private readonly string[] _choiceLabels = new string[4];
        private readonly ChoiceFit[] _choiceFits = new ChoiceFit[4];
        private readonly GUIContent[] _choiceContents = { new GUIContent(), new GUIContent(), new GUIContent(), new GUIContent() };
        private readonly GUIContent _choiceMeasure = new GUIContent();
        private Func<string, float> _measureChoiceLabel;
        private string _choiceLabelLanguage;
        private double _choicesOpenedAt;
        private int _choiceFocus = -1;
        private bool _choiceMouseKnown;
        private Vector2 _choiceMouseAt;
        private GUIStyle _choiceLabelStyle;
        private GUIStyle _choiceKeyStyle;
        private GUIStyle _choiceCaptionStyle;

        /// <summary>True when the choices answer someone other than the protagonist, whose line then stays as a subtitle.</summary>
        private bool ChoicesNamed => !string.IsNullOrEmpty(_choicesSpeakerKey) && _choicesSpeakerKey != _protagonistSpeaker && _choicesSpeakerKey != _protagonistThought;

        /// <summary>Where Esc or a click outside goes from a second ring (the hand-overs): back to the first. Null otherwise.</summary>
        private Action _choicesBack;

        /// <summary>
        /// Face-to-face choices where some options hand over a carried drug (design §5.2, "Lebih dari 4"). Each
        /// hand-over's label is the drug's name key (or text already localized). While everything fits in the ring
        /// (<see cref="ChoiceRules.NeedsHandOverGroup"/> is false), each hand-over shows as "Hand over {name}" next to
        /// <paramref name="others"/>. Otherwise the first ring holds one "Hand over" option and the others; picking it
        /// opens a second ring with the drug names, and Esc or a click outside that ring returns to the first ring,
        /// not to the room. Labels are resolved when drawn, so a language change shows at once.
        /// </summary>
        public void ShowChoices(string titleKey, IList<(string key, Action action)> handOvers, IList<(string key, Action action)> others, string speakerKey)
        {
            var drugs = new List<(string, Action)>(handOvers);
            var rest = new List<(string, Action)>(others);

            if (!ChoiceRules.NeedsHandOverGroup(drugs.Count, rest.Count))
            {
                var flat = new List<(string, Action)>(drugs.Count + rest.Count);
                foreach ((string name, Action action) d in drugs) flat.Add((ChoiceRules.HandOverLabel(d.name), d.action));
                flat.AddRange(rest);
                ShowChoices(titleKey, flat, speakerKey);
                return;
            }

            var first = new List<(string, Action)>(rest.Count + 1);
            first.Add(("choice.hand_over_group", OpenDrugs));
            first.AddRange(rest);
            ShowChoices(titleKey, first, speakerKey);

            void OpenDrugs()
            {
                ShowChoices(titleKey, drugs, speakerKey);
                _choicesBack = () => ShowChoices(titleKey, first, speakerKey);
            }
        }

        /// <summary>The text of a choice label: a key's text, a "Hand over {drug}" label resolved, or raw text as given.</summary>
        private string ChoiceText(string keyOrText)
        {
            if (ChoiceRules.TryHandOver(keyOrText, out string drug)) return _localizer.Format("choice.hand_over", ChoiceText(drug));
            return _localizer.Has(keyOrText) ? _localizer.Get(keyOrText) : keyOrText;
        }

        /// <summary>
        /// The ring label for a choice: its short <c>.short</c> text when the table has one
        /// (design/ux/choice-short-labels.md), otherwise the full text. The spoken line after a pick keeps the full key.
        /// </summary>
        private string Label(string keyOrText) => ChoiceText(ChoiceRules.LabelKey(keyOrText, _localizer.Has));

        /// <summary>
        /// Seconds for a timed ring (design §5.2): <see cref="ChoiceRules.TimedSeconds"/> over the question and the
        /// labels as the ring shows them, short ones included, not the full lines Bauica says after the pick.
        /// </summary>
        public float TimedRingSeconds(string questionKey, IList<string> optionKeys)
        {
            var shown = new List<string>(optionKeys.Count);
            foreach (string key in optionKeys) shown.Add(Label(key));
            return ChoiceRules.TimedSeconds(_localizer.Get(questionKey), shown);
        }

        /// <summary>Esc or a click outside: back to the first ring from a second one, else the choices close.</summary>
        private void ChoicesBackOrClose()
        {
            Action back = _choicesBack;
            ClosePanel();
            back?.Invoke();
        }

        /// <summary>Starts the input gate for newly opened choices and forgets the labels and mouse of the last ones.</summary>
        private void OpenChoiceInput()
        {
            _choicesOpenedAt = Time.unscaledTimeAsDouble;
            _choiceFocus = -1;
            _choicesBack = null;
            _choiceLabelLanguage = null;
            _choiceMouseKnown = false;
            for (int i = 0; i < _choiceFits.Length; i++) _choiceFits[i] = default;
        }

        /// <summary>Per frame while the choices are open and the game is not paused: the speaker's line, and the keys.</summary>
        private void UpdateChoices()
        {
            // The old list (more than four options) still shows the line in its own title box.
            if (_choices.Count < 2 || _choices.Count > 4) return;
            KeepChoiceLineUp();
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            _slotKeys[(int)ChoiceSlot.Up] = Keys(kb.wKey, kb.upArrowKey);
            _slotKeys[(int)ChoiceSlot.Left] = Keys(kb.aKey, kb.leftArrowKey);
            _slotKeys[(int)ChoiceSlot.Right] = Keys(kb.dKey, kb.rightArrowKey);
            _slotKeys[(int)ChoiceSlot.Down] = Keys(kb.sKey, kb.downArrowKey);
            int pick = ChoiceRules.PickSlot(_choices.Count, _slotKeys, _choicesOpenedAt, Time.unscaledTimeAsDouble, ref _choiceFocus);
            if (pick >= 0) PickChoice(pick);
        }

        private static KeyState Keys(KeyControl a, KeyControl b) => new KeyState(a.isPressed || b.isPressed, a.wasPressedThisFrame || b.wasPressedThisFrame);

        /// <summary>
        /// Keeps the other person's line on screen as a subtitle while the choices are open: the line they just said is
        /// extended; if it has already gone (the choices reopened after reading a prescription), it comes back without
        /// a second log entry or voice.
        /// </summary>
        private void KeepChoiceLineUp()
        {
            if (!ChoicesNamed || string.IsNullOrEmpty(_choicesTitleKey)) return;
            for (int i = 0; i < _subtitles.Count; i++)
            {
                Subtitle line = _subtitles[i];
                if (line.SpeakerKey != _choicesSpeakerKey || line.LineKey != _choicesTitleKey) continue;
                line.Until = Mathf.Max(line.Until, Time.time + 0.5f);
                _subtitles[i] = line;
                return;
            }

            _subtitles.RemoveAll(s => s.SpeakerKey == _choicesSpeakerKey);
            _subtitles.Add(new Subtitle { SpeakerKey = _choicesSpeakerKey, LineKey = _choicesTitleKey, Since = Time.time, Until = Time.time + 0.5f });
        }

        /// <summary>Closes the choices, then runs option <paramref name="index"/>.</summary>
        private void PickChoice(int index)
        {
            Action action = _choices[index].action;
            _choicesTimerSeconds = 0f;
            _choicesOnTimeout = null;
            ClosePanel();
            action?.Invoke();
        }

        private void EnsureChoiceStyles(float s)
        {
            if (_choiceLabelStyle == null)
            {
                ShellTheme theme = ShellGui.Theme;
                Font semi = theme.SemiBoldFont != null ? theme.SemiBoldFont : theme.Font;
                _choiceLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = semi, fontStyle = theme.SemiBoldFont != null ? FontStyle.Normal : FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                    wordWrap = false, richText = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0),
                };
                _choiceKeyStyle = new GUIStyle(_choiceLabelStyle) { font = theme.Font, fontStyle = FontStyle.Normal };
                _choiceCaptionStyle = new GUIStyle(_choiceKeyStyle) { wordWrap = true, clipping = TextClipping.Overflow };
                foreach (GUIStyle style in new[] { _choiceLabelStyle, _choiceKeyStyle, _choiceCaptionStyle })
                {
                    style.normal.textColor = Color.white;
                    style.hover.textColor = Color.white;
                }
            }

            _choiceKeyStyle.fontSize = Mathf.Max(14, Mathf.RoundToInt(22f * s));
            _choiceCaptionStyle.fontSize = Mathf.Max(19, Mathf.RoundToInt(30f * s));
        }

        private void DrawChoices(float w, float h)
        {
            int count = _choices.Count;
            if (count < 2 || count > 4)
            {
                // More than four only comes from callers not yet grouped (design §5.2): keep the old list so nothing breaks.
                DrawChoiceList(w, h);
                return;
            }

            float s = h / 1080f;
            EnsureChoiceStyles(s);
            float cx = w * 0.5f, cy = h * 0.5f, ringR = 46f * s;
            float barW = 500f * s, barH = 60f * s, gapV = 28f * s, gapH = 36f * s; // as in the approved mockup choices-4.png
            for (int i = 0; i < count; i++) _choiceRects[i] = SlotRect(ChoiceRules.SlotAt(count, i), cx, cy, ringR, barW, barH, gapV, gapH);
            var ringRect = new Rect(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
            bool timed = _choicesTimerSeconds > 0f;

            Event e = Event.current;
            if (HandleChoiceMouse(e, count, ringRect, timed) || e.type != EventType.Repaint) return;

            DrawChoiceCentre(count, cx, cy, ringR, ringRect, timed, s);
            RefreshChoiceLabels(count);
            for (int i = 0; i < count; i++) DrawChoiceBar(i, ChoiceRules.SlotAt(count, i), i == _choiceFocus, s);
            DrawChoiceCaption(w, h, count, cy, ringR, gapV, timed, s);
        }

        /// <summary>
        /// The mouse over the ring: it moves the highlight only when it moves (<see cref="ChoiceRules.FocusAfterMouse"/>),
        /// a click on a bar picks it, and a click outside the bars and the ring goes back or closes (untimed only). Clicks
        /// share the keys' gate (<see cref="ChoiceRules.AcceptsPress"/>). True when the event was used and drawing stops.
        /// </summary>
        private bool HandleChoiceMouse(Event e, int count, Rect ringRect, bool timed)
        {
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDown || e.type == EventType.Repaint)
            {
                bool moved = !_choiceMouseKnown || e.mousePosition != _choiceMouseAt;
                _choiceMouseKnown = true;
                _choiceMouseAt = e.mousePosition;
                _choiceFocus = ChoiceRules.FocusAfterMouse(_choiceFocus, moved, BarUnder(e.mousePosition, count));
            }

            if (e.type != EventType.MouseDown || e.button != 0) return false;
            int bar = BarUnder(e.mousePosition, count);
            if (bar < 0 && (timed || ringRect.Contains(e.mousePosition))) return false;
            e.Use();
            if (!ChoiceRules.AcceptsPress(_choicesOpenedAt, Time.unscaledTimeAsDouble, true)) return true;
            if (bar >= 0) PickChoice(bar);
            else ChoicesBackOrClose();
            return true;
        }

        private int BarUnder(Vector2 point, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_choiceRects[i].Contains(point)) return i;
            }

            return -1;
        }

        /// <summary>Thin lines from the ring to each option, the faint halo, the dark disc, the ring, the water drop and, when timed, the time left.</summary>
        private void DrawChoiceCentre(int count, float cx, float cy, float ringR, Rect ringRect, bool timed, float s)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            float line = Mathf.Max(1f, 1.5f * s);
            for (int i = 0; i < count; i++) GUI.DrawTexture(ConnectorRect(ChoiceRules.SlotAt(count, i), _choiceRects[i], cx, cy, ringR, line), Texture2D.whiteTexture);

            float halo = 20f * s;
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(ringRect.x - halo, ringRect.y - halo, ringRect.width + halo * 2f, ringRect.height + halo * 2f), GlowSkin.Disc);
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(ringRect, GlowSkin.Disc);
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(ringRect, GlowSkin.Ring);
            float drop = 44f * s;
            GUI.DrawTexture(new Rect(cx - drop * 0.5f, cy - drop * 0.5f, drop, drop), GlowSkin.Drop);
            if (!timed) return;
            float left = Mathf.Clamp01(1f - (Time.time - _choicesTimerStarted) / _choicesTimerSeconds);
            Color arc = ChoiceRules.IsLate(left) ? new Color(0.92f, 0.26f, 0.2f) : new Color(1f, 1f, 1f, 0.95f);
            GlowSkin.DrawArc(cx, cy, ringR + 9f * s, left, arc, Mathf.Max(2f, 4f * s));
        }

        /// <summary>Resolves the ring labels again when the choices opened or the language changed since the last draw.</summary>
        private void RefreshChoiceLabels(int count)
        {
            string language = _localizer.Language;
            if (_choiceLabelLanguage == language) return;
            for (int i = 0; i < count; i++) _choiceLabels[i] = Label(_choices[i].label);
            _choiceLabelLanguage = language;
        }

        /// <summary>The prompt as a caption above the options when nobody named asked it, and the "click outside" hint when untimed.</summary>
        private void DrawChoiceCaption(float w, float h, int count, float cy, float ringR, float gapV, bool timed, float s)
        {
            if (!ChoicesNamed && !string.IsNullOrEmpty(_choicesTitleKey))
            {
                float top = (ChoiceRules.SlotAt(count, 0) == ChoiceSlot.Up ? _choiceRects[0].y : cy - ringR - gapV) - 64f * s;
                GUI.color = new Color(1f, 1f, 1f, 0.8f);
                GUI.Label(new Rect(w * 0.2f, top, w * 0.6f, 48f * s), _localizer.Get(_choicesTitleKey), _choiceCaptionStyle);
            }

            GUI.color = Color.white;
            if (!timed) GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        private static Rect SlotRect(ChoiceSlot slot, float cx, float cy, float ringR, float barW, float barH, float gapV, float gapH)
        {
            switch (slot)
            {
                case ChoiceSlot.Up: return new Rect(cx - barW * 0.5f, cy - ringR - gapV - barH, barW, barH);
                case ChoiceSlot.Down: return new Rect(cx - barW * 0.5f, cy + ringR + gapV, barW, barH);
                case ChoiceSlot.Left: return new Rect(cx - ringR - gapH - barW, cy - barH * 0.5f, barW, barH);
                default: return new Rect(cx + ringR + gapH, cy - barH * 0.5f, barW, barH);
            }
        }

        private static Rect ConnectorRect(ChoiceSlot slot, Rect bar, float cx, float cy, float ringR, float t)
        {
            switch (slot)
            {
                case ChoiceSlot.Up: return new Rect(cx - t * 0.5f, bar.yMax, t, cy - ringR - bar.yMax);
                case ChoiceSlot.Down: return new Rect(cx - t * 0.5f, cy + ringR, t, bar.y - cy - ringR);
                case ChoiceSlot.Left: return new Rect(bar.xMax, cy - t * 0.5f, cx - ringR - bar.xMax, t);
                default: return new Rect(cx + ringR, cy - t * 0.5f, bar.x - cx - ringR, t);
            }
        }

        /// <summary>
        /// Option <paramref name="i"/>: a soft dark backing, a faint white fill (brighter when focused), a white glow, a
        /// hairline with a bracket at each corner, the key letter at the end nearest the ring, and the label fitted to the bar.
        /// </summary>
        private void DrawChoiceBar(int i, ChoiceSlot slot, bool focused, float s)
        {
            Rect bar = _choiceRects[i];
            GlowSkin.DrawGlow(bar, new Color(0f, 0f, 0f, 0.4f));
            GlowSkin.DrawGlow(bar, new Color(1f, 1f, 1f, focused ? 0.3f : 0.12f));
            GUI.color = new Color(1f, 1f, 1f, focused ? 1f : 0.7f);
            GlowSkin.DrawOutline(bar, Mathf.Max(1f, 1.5f * s));
            GUI.color = Color.white;
            GlowSkin.DrawCorners(bar, 14f * s, Mathf.Max(2f, 3f * s));

            // The key letter sits at the end nearest the ring (left end for up, down and right; right end for left).
            float keyW = 30f * s, pad = 14f * s;
            bool keyRight = slot == ChoiceSlot.Left;
            var keyRect = new Rect(keyRight ? bar.xMax - pad - keyW : bar.x + pad, bar.y, keyW, bar.height);
            GUI.color = new Color(1f, 1f, 1f, focused ? 0.9f : 0.55f);
            GUI.Label(keyRect, SlotLetters[(int)slot], _choiceKeyStyle);

            var labelRect = new Rect(keyRight ? bar.x + pad : bar.x + pad * 2f + keyW, bar.y, bar.width - keyW - pad * 3f, bar.height);
            FitChoiceLabel(i, labelRect.width, Mathf.Max(20, Mathf.RoundToInt(32f * s)), Mathf.Max(16, Mathf.RoundToInt(24f * s)));
            GUI.color = new Color(1f, 1f, 1f, focused ? 1f : 0.9f);
            GUI.Label(labelRect, _choiceContents[i], _choiceLabelStyle);
            GUI.color = Color.white;
        }

        /// <summary>
        /// Fits label <paramref name="i"/> into <paramref name="width"/> px: shrinks it from <paramref name="basePx"/>
        /// towards <paramref name="minPx"/> (<see cref="ChoiceRules.FitPx"/>), then cuts it with "…"
        /// (<see cref="ChoiceRules.Ellipsize"/>). Measured again only when the text, room or size changed; leaves the
        /// label style at the fitted size.
        /// </summary>
        private void FitChoiceLabel(int i, float width, int basePx, int minPx)
        {
            string text = _choiceLabels[i] ?? string.Empty;
            ChoiceFit fit = _choiceFits[i];
            if (fit.Source == text && Mathf.Approximately(fit.Width, width) && fit.BasePx == basePx)
            {
                _choiceLabelStyle.fontSize = fit.Px;
                return;
            }

            _measureChoiceLabel ??= MeasureChoiceLabel;
            _choiceLabelStyle.fontSize = basePx;
            int px = ChoiceRules.FitPx(MeasureChoiceLabel(text), width, basePx, minPx);
            _choiceLabelStyle.fontSize = px;
            _choiceContents[i].text = ChoiceRules.Ellipsize(text, _measureChoiceLabel, width);
            _choiceFits[i] = new ChoiceFit { Source = text, Width = width, BasePx = basePx, Px = px };
        }

        private float MeasureChoiceLabel(string text)
        {
            _choiceMeasure.text = text;
            return _choiceLabelStyle.CalcSize(_choiceMeasure).x;
        }
    }
}
