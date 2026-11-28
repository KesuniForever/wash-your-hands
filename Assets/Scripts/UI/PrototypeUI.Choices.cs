using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Shell;

namespace WashYourHands.UI
{
    /// <summary>
    /// The face-to-face dialogue choices (design/ux/ui-theme-refresh.md §5.2; Khelda, 28 Nov 2026: white and
    /// glowing, "rada dreamy tp thriller", short text). A ring with a water drop sits at the centre of the screen
    /// and the options sit around it, up, left, right and down (<see cref="ChoiceRules.Slots"/>). They are picked
    /// with W/A/S/D, the arrows or a click. A key already held when the choices open never picks one
    /// (<see cref="ChoiceRules.AcceptsPress"/>). The other person's line stays in the subtitle zone with their
    /// name; a prompt with no speaker is a caption above the options. Timed choices show the time left as a ring
    /// that empties clockwise and turns red near the end.
    /// </summary>
    public sealed partial class PrototypeUI
    {
        private static readonly string[] SlotLetters = { "W", "A", "D", "S" }; // by ChoiceSlot: Up, Left, Right, Down

        private readonly Rect[] _choiceRects = new Rect[4];
        private double _choicesOpenedAt;
        private int _choiceFocus = -1;
        private GUIStyle _choiceLabelStyle;
        private GUIStyle _choiceKeyStyle;
        private GUIStyle _choiceCaptionStyle;

        /// <summary>True when the choices answer someone other than the protagonist, whose line then stays as a subtitle.</summary>
        private bool ChoicesNamed => !string.IsNullOrEmpty(_choicesSpeakerKey) && _choicesSpeakerKey != _protagonistSpeaker && _choicesSpeakerKey != _protagonistThought;

        /// <summary>Where Esc or a click outside goes from a second ring (the hand-overs): back to the first. Null otherwise.</summary>
        private Action _choicesBack;

        /// <summary>
        /// Face-to-face choices where some options hand over a carried drug (design §5.2, "Lebih dari 4"). Each
        /// hand-over's label is the drug's name alone (a key or text already localized). While everything fits in
        /// the ring (<see cref="ChoiceRules.NeedsHandOverGroup"/> is false), each hand-over shows as
        /// "Hand over {name}" next to <paramref name="others"/>. Otherwise the first ring holds one "Hand over"
        /// option and the others; picking it opens a second ring with the drug names, and Esc or a click outside
        /// that ring returns to the first ring, not to the room.
        /// </summary>
        public void ShowChoices(string titleKey, IList<(string key, Action action)> handOvers, IList<(string key, Action action)> others, string speakerKey)
        {
            var drugs = new List<(string, Action)>(handOvers.Count);
            foreach ((string key, Action action) h in handOvers) drugs.Add((ChoiceText(h.key), h.action));
            var rest = new List<(string, Action)>(others);

            if (!ChoiceRules.NeedsHandOverGroup(drugs.Count, rest.Count))
            {
                var flat = new List<(string, Action)>(drugs.Count + rest.Count);
                foreach ((string name, Action action) d in drugs) flat.Add((_localizer.Format("choice.hand_over", d.name), d.action));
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

        private string ChoiceText(string keyOrText) => _localizer.Has(keyOrText) ? _localizer.Get(keyOrText) : keyOrText;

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

        /// <summary>Starts the input gate for newly opened choices.</summary>
        private void OpenChoiceInput()
        {
            _choicesOpenedAt = Time.unscaledTimeAsDouble;
            _choiceFocus = -1;
            _choicesBack = null;
        }

        /// <summary>Per frame while the choices are open and the game is not paused: the speaker's line, and the keys.</summary>
        private void UpdateChoices()
        {
            // The old list (more than four options) still shows the line in its own title box.
            if (_choices.Count < 2 || _choices.Count > 4) return;
            KeepChoiceLineUp();
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            ChoiceSlot[] slots = ChoiceRules.Slots(_choices.Count);
            for (int i = 0; i < slots.Length; i++)
            {
                if (!SlotPressed(kb, slots[i])) continue;
                _choiceFocus = i;
                if (ChoiceRules.AcceptsPress(_choicesOpenedAt, Time.unscaledTimeAsDouble, true)) PickChoice(i);
                return;
            }
        }

        private static bool SlotPressed(Keyboard kb, ChoiceSlot slot)
        {
            switch (slot)
            {
                case ChoiceSlot.Up: return kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
                case ChoiceSlot.Left: return kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
                case ChoiceSlot.Right: return kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
                default: return kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
            }
        }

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
            if (_choices.Count < 2 || _choices.Count > 4)
            {
                // More than four only comes from callers not yet grouped (design §5.2): keep the old list so nothing breaks.
                DrawChoiceList(w, h);
                return;
            }

            float s = h / 1080f;
            EnsureChoiceStyles(s);
            ChoiceSlot[] slots = ChoiceRules.Slots(_choices.Count);
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float ringR = 46f * s;
            float barW = 500f * s, barH = 60f * s, gapV = 28f * s, gapH = 36f * s; // as in the approved mockup choices-4.png
            for (int i = 0; i < slots.Length; i++) _choiceRects[i] = SlotRect(slots[i], cx, cy, ringR, barW, barH, gapV, gapH);
            var ringRect = new Rect(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
            bool timed = _choicesTimerSeconds > 0f;

            Event e = Event.current;
            if (e.type == EventType.MouseMove || e.type == EventType.MouseDown || e.type == EventType.Repaint)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (_choiceRects[i].Contains(e.mousePosition)) _choiceFocus = i;
                }
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!_choiceRects[i].Contains(e.mousePosition)) continue;
                    e.Use();
                    if (ChoiceRules.AcceptsPress(_choicesOpenedAt, Time.unscaledTimeAsDouble, true)) PickChoice(i);
                    return;
                }

                if (!timed && !ringRect.Contains(e.mousePosition))
                {
                    e.Use();
                    ChoicesBackOrClose();
                    return;
                }
            }

            if (e.type != EventType.Repaint) return;

            // Thin lines from the ring to each option.
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            float line = Mathf.Max(1f, 1.5f * s);
            for (int i = 0; i < slots.Length; i++) GUI.DrawTexture(ConnectorRect(slots[i], _choiceRects[i], cx, cy, ringR, line), Texture2D.whiteTexture);

            // The centre: a faint round halo, a soft dark disc, the ring and the water drop outline.
            float halo = 20f * s;
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(new Rect(ringRect.x - halo, ringRect.y - halo, ringRect.width + halo * 2f, ringRect.height + halo * 2f), GlowSkin.Disc);
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(ringRect, GlowSkin.Disc);
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(ringRect, GlowSkin.Ring);
            float drop = 44f * s;
            GUI.DrawTexture(new Rect(cx - drop * 0.5f, cy - drop * 0.5f, drop, drop), GlowSkin.Drop);
            if (timed)
            {
                float left = Mathf.Clamp01(1f - (Time.time - _choicesTimerStarted) / _choicesTimerSeconds);
                Color arc = ChoiceRules.IsLate(left) ? new Color(0.92f, 0.26f, 0.2f) : new Color(1f, 1f, 1f, 0.95f);
                GlowSkin.DrawArc(cx, cy, ringR + 9f * s, left, arc, Mathf.Max(2f, 4f * s));
            }

            for (int i = 0; i < slots.Length; i++)
            {
                string label = Label(_choices[i].label);
                DrawChoiceBar(_choiceRects[i], slots[i], label, i == _choiceFocus, s);
            }

            if (!ChoicesNamed && !string.IsNullOrEmpty(_choicesTitleKey))
            {
                float top = (slots[0] == ChoiceSlot.Up ? _choiceRects[0].y : cy - ringR - gapV) - 64f * s;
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
        /// One option: a soft dark backing, a faint white fill (brighter when focused), a white glow, a hairline
        /// with a bracket at each corner, the key letter at the end nearest the ring, and the label fitted to the bar.
        /// </summary>
        private void DrawChoiceBar(Rect bar, ChoiceSlot slot, string text, bool focused, float s)
        {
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
            int basePx = Mathf.Max(20, Mathf.RoundToInt(32f * s));
            int minPx = Mathf.Max(16, Mathf.RoundToInt(24f * s));
            var content = new GUIContent(text);
            _choiceLabelStyle.fontSize = basePx;
            float width = _choiceLabelStyle.CalcSize(content).x;
            _choiceLabelStyle.fontSize = ChoiceRules.FitPx(width, labelRect.width, basePx, minPx);
            if (_choiceLabelStyle.CalcSize(content).x > labelRect.width)
            {
                string cut = text;
                while (cut.Length > 1 && _choiceLabelStyle.CalcSize(new GUIContent(cut + "…")).x > labelRect.width) cut = cut.Substring(0, cut.Length - 1);
                content.text = cut.TrimEnd() + "…";
            }

            GUI.color = new Color(1f, 1f, 1f, focused ? 1f : 0.9f);
            GUI.Label(labelRect, content, _choiceLabelStyle);
            GUI.color = Color.white;
        }
    }
}
