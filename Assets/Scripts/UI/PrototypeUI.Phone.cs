using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using WashYourHands.Shell;

namespace WashYourHands.UI
{
    /// <summary>
    /// The phone (design/ux/ui-theme-refresh.md §5.3; mockups phone-hannah.png and phone-gerald-replies.png):
    /// a whole phone at the centre of the screen with a light screen, a status bar with the scene's clock, a
    /// header with the contact, grey incoming bubbles and near-black ones from Bauica, small message times, and a
    /// decorative message field. Replies are numbered outlined boxes picked by click or the 1/2/3 keys. The
    /// notification is a small white banner at the top centre. Everything is drawn with IMGUI and Atkinson.
    /// </summary>
    public sealed partial class PrototypeUI
    {
        private static readonly Color PhoneScreen = new Color(0.98f, 0.98f, 0.973f);   // #FAFAF8
        private static readonly Color PhoneIncoming = new Color(0.914f, 0.914f, 0.925f); // #E9E9EC
        private static readonly Color PhoneDark = new Color(0.11f, 0.11f, 0.118f);      // #1C1C1E
        private static readonly Color PhoneGrey = new Color(0.557f, 0.557f, 0.576f);    // #8E8E93
        private static readonly Color PhoneLine = new Color(0.89f, 0.89f, 0.9f);
        private static readonly Color PhoneAvatar = new Color(0.6f, 0.6f, 0.62f);
        private static readonly Color PhoneLate = new Color(0.85f, 0.25f, 0.2f);

        private string _phoneClock;
        private double _chatOptionsOpenedAt;
        private int _phoneStyleSize = -1;
        private GUIStyle _phBubble;
        private GUIStyle _phBubbleMine;
        private GUIStyle _phName;
        private GUIStyle _phSmall;
        private GUIStyle _phTime;
        private GUIStyle _phClock;
        private GUIStyle _phOption;
        private GUIStyle _phOptionNum;
        private GUIStyle _phInitial;
        private GUIStyle _phHint;
        private GUIStyle _phToastName;
        private GUIStyle _phToastText;

        private static readonly string[] ReplyNumbers = { "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        private static readonly GUIContent s_oneLine = new GUIContent();
        private readonly GUIContent _phoneMeasure = new GUIContent();
        private readonly Dictionary<string, Contact> _contacts = new Dictionary<string, Contact>();
        private float[] _phoneReplyHeights = new float[4];
        private string _toastLineSource;
        private float _toastLineWidth;
        private int _toastLinePx;
        private string _toastLine;

        /// <summary>A contact's name and initial as shown, and the language they were resolved in.</summary>
        private struct Contact
        {
            public string Language;
            public string Name;
            public string Initial;
        }

        /// <summary>
        /// The time on the phone's status bar for the scene now playing (for example "23:47"); null or empty shows
        /// no clock. Messages added with <see cref="AddPhoneLine"/> without their own time take this one.
        /// </summary>
        public void SetPhoneClock(string time) => _phoneClock = time;

        /// <summary>The contact's name on the phone: <c>phone.contact.*</c> when it exists (e.g. "Gerald" with no title), else the speaker's name.</summary>
        private string ContactName(string speakerKey) => ContactOf(speakerKey).Name;

        /// <summary>The letter in the contact's grey circle: <c>phone.initial.*</c> when it exists, else the first letter of the name's last word.</summary>
        private string ContactInitial(string speakerKey) => ContactOf(speakerKey).Initial;

        /// <summary>A contact's name and initial, resolved once per language and remembered (the phone draws them every frame).</summary>
        private Contact ContactOf(string speakerKey)
        {
            if (string.IsNullOrEmpty(speakerKey)) return new Contact { Name = string.Empty, Initial = "?" };
            string language = _localizer.Language;
            if (_contacts.TryGetValue(speakerKey, out Contact contact) && contact.Language == language) return contact;
            string suffix = SpeakerSuffix(speakerKey);
            string nameKey = "phone.contact." + suffix;
            string name = _localizer.Has(nameKey) ? _localizer.Get(nameKey) : _localizer.Get(speakerKey);
            contact = new Contact { Language = language, Name = name, Initial = InitialOf("phone.initial." + suffix, name) };
            _contacts[speakerKey] = contact;
            return contact;
        }

        private string InitialOf(string initialKey, string name)
        {
            if (_localizer.Has(initialKey)) return _localizer.Get(initialKey);
            name = name.Trim();
            if (name.Length == 0) return "?";
            int space = name.LastIndexOf(' ');
            return char.ToUpperInvariant(name[space + 1]).ToString();
        }

        private static string SpeakerSuffix(string speakerKey) =>
            speakerKey != null && speakerKey.StartsWith("speaker.", StringComparison.Ordinal) ? speakerKey.Substring(8) : speakerKey ?? string.Empty;

        /// <summary>The 1/2/3 keys (and the keypad) pick a reply while the phone shows replies (Update).</summary>
        private void UpdatePhoneKeys()
        {
            Keyboard kb = Keyboard.current;
            int count = PhoneReplyCount;
            if (kb == null || count == 0) return;
            for (int i = 0; i < Mathf.Min(count, 3); i++)
            {
                bool pressed = i == 0 ? kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame
                    : i == 1 ? kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame
                    : kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                if (!pressed) continue;
                if (ChoiceRules.AcceptsPress(_chatOptionsOpenedAt, Time.unscaledTimeAsDouble, true)) PickPhoneReply(i);
                return;
            }
        }

        /// <summary>How many numbered replies show: Night 1's single reply, or the options set by a director.</summary>
        private int PhoneReplyCount => !string.IsNullOrEmpty(_chatReplyKey) ? 1 : _chatOptions.Count;

        private string PhoneReplyText(int i) =>
            !string.IsNullOrEmpty(_chatReplyKey) ? _localizer.Get(_chatReplyKey)
            : _localizer.Has(_chatOptions[i].label) ? _localizer.Get(_chatOptions[i].label) : _chatOptions[i].label;

        /// <summary>Sends reply <paramref name="i"/>: Night 1's reply closes the phone, Night 2's options hand over to the director.</summary>
        private void PickPhoneReply(int i)
        {
            if (!string.IsNullOrEmpty(_chatReplyKey))
            {
                AddLog(LogKind.MessageOut, _chatSenderKey, _chatReplyKey);
                Action reply = _chatOnReply;
                _chatReplyKey = null;
                _chatOnReply = null;
                ClosePanel();
                reply?.Invoke();
                return;
            }

            Action action = _chatOptions[i].action;
            ClearPhoneOptions();
            action?.Invoke();
        }

        private void EnsurePhoneStyles(float s)
        {
            int size = Mathf.RoundToInt(s * 1000f);
            if (size == _phoneStyleSize && _phBubble != null) return;
            _phoneStyleSize = size;

            ShellTheme theme = ShellGui.Theme;
            Font regular = theme.Font;
            Font semi = theme.SemiBoldFont != null ? theme.SemiBoldFont : theme.Font;
            FontStyle semiStyle = theme.SemiBoldFont != null ? FontStyle.Normal : FontStyle.Bold;
            int Px(float basePx, int minPx) => Mathf.Max(minPx, Mathf.RoundToInt(basePx * s));
            GUIStyle Make(Font font, FontStyle fontStyle, float basePx, int minPx, Color color, TextAnchor anchor, bool wrap)
            {
                var style = new GUIStyle(GUI.skin.label)
                {
                    font = font, fontStyle = fontStyle, fontSize = Px(basePx, minPx), alignment = anchor, wordWrap = wrap,
                    richText = false, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Overflow,
                };
                style.normal.textColor = UiColor.Fix(color);
                style.hover.textColor = UiColor.Fix(color);
                return style;
            }

            _phBubble = Make(regular, FontStyle.Normal, 19f, 15, PhoneDark, TextAnchor.UpperLeft, true);
            _phBubble.padding = new RectOffset(Px(13f, 9), Px(13f, 9), Px(9f, 6), Px(9f, 6));
            _phBubbleMine = new GUIStyle(_phBubble);
            _phBubbleMine.normal.textColor = Color.white;
            _phBubbleMine.hover.textColor = Color.white;
            _phName = Make(semi, semiStyle, 20f, 15, PhoneDark, TextAnchor.MiddleLeft, false);
            _phSmall = Make(regular, FontStyle.Normal, 14f, 12, PhoneGrey, TextAnchor.MiddleLeft, false);
            _phTime = Make(regular, FontStyle.Normal, 13f, 11, PhoneGrey, TextAnchor.UpperLeft, false);
            _phClock = Make(semi, semiStyle, 16f, 12, PhoneDark, TextAnchor.MiddleLeft, false);
            _phOption = Make(regular, FontStyle.Normal, 17f, 14, PhoneDark, TextAnchor.MiddleLeft, true);
            _phOption.padding = new RectOffset(Px(34f, 26), Px(12f, 9), Px(8f, 6), Px(8f, 6));
            _phOptionNum = Make(regular, FontStyle.Normal, 15f, 12, PhoneGrey, TextAnchor.MiddleCenter, false);
            _phInitial = Make(semi, semiStyle, 17f, 13, Color.white, TextAnchor.MiddleCenter, false);
            _phHint = Make(regular, FontStyle.Normal, 16f, 13, new Color(0.63f, 0.63f, 0.65f), TextAnchor.MiddleLeft, false);
            _phToastName = Make(semi, semiStyle, 17f, 14, PhoneDark, TextAnchor.MiddleLeft, false);
            _phToastText = Make(regular, FontStyle.Normal, 15f, 13, new Color(0.23f, 0.23f, 0.24f), TextAnchor.MiddleLeft, false);
        }

        private void DrawChat(float w, float h)
        {
            float s = h / 1080f;
            EnsurePhoneStyles(s);
            RectF b = PhoneLayout.Body(w, h);
            var body = new Rect(b.X, b.Y, b.W, b.H);
            if (!_chatModal && ClickedOutside(body))
            {
                // The same gate as a reply: a stray click just after the phone opened does not close it.
                if (ChoiceRules.AcceptsPress(_chatOptionsOpenedAt, Time.unscaledTimeAsDouble, true)) ClosePanel();
                return;
            }

            Event e = Event.current;
            bool repaint = e.type == EventType.Repaint;
            float bezel = 9f * s;
            var screen = new Rect(body.x + bezel, body.y + bezel, body.width - bezel * 2f, body.height - bezel * 2f);
            DrawPhoneBody(w, h, body, screen, s, repaint);
            DrawPhoneStatusBar(screen, s, repaint);
            float headerBottom = DrawPhoneHeader(screen, s, repaint);
            float barTop = screen.yMax - 60f * s;
            if (repaint) DrawPhoneMessageField(screen, barTop, s);
            if (!DrawPhoneReplies(e, screen, barTop, s, repaint, out float optionsTop)) return;

            var area = new Rect(screen.x, headerBottom, screen.width, optionsTop - 6f * s - headerBottom);
            if (area.height > 0f) DrawPhoneMessages(area, s, repaint);
            GUI.color = Color.white;
            if (!_chatModal) GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        /// <summary>The darkened world behind (no blur in IMGUI), the soft halo of the light screen, the handset and its screen.</summary>
        private void DrawPhoneBody(float w, float h, Rect body, Rect screen, float s, bool repaint)
        {
            GUI.color = UiColor.Fix(new Color(0f, 0f, 0f, _chatModal ? 0.9f : 0.6f));
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (!repaint) return;

            // A soft round halo from the light screen: a few faint rounded layers, wider each time.
            for (int i = 3; i >= 1; i--)
            {
                float spread = i * 9f * s;
                GlowSkin.DrawRounded(new Rect(body.x - spread, body.y - spread, body.width + spread * 2f, body.height + spread * 2f), 52f * s + spread, new Color(1f, 1f, 1f, 0.025f));
            }

            GlowSkin.DrawRounded(new Rect(body.x - 1.5f * s, body.y - 1.5f * s, body.width + 3f * s, body.height + 3f * s), 54f * s, new Color(0.24f, 0.24f, 0.25f));
            GlowSkin.DrawRounded(body, 52f * s, new Color(0.04f, 0.04f, 0.045f));
            GlowSkin.DrawRounded(screen, 44f * s, PhoneScreen);
        }

        /// <summary>The bottom of the screen: a hairline, the decorative message field and the send button. Repaint only.</summary>
        private void DrawPhoneMessageField(Rect screen, float barTop, float s)
        {
            GUI.color = UiColor.Fix(PhoneLine);
            GUI.DrawTexture(new Rect(screen.x, barTop, screen.width, Mathf.Max(1f, s)), Texture2D.whiteTexture);
            var field = new Rect(screen.x + 12f * s, barTop + 10f * s, screen.width - 70f * s, 36f * s);
            GlowSkin.DrawRounded(field, 18f * s, new Color(0.78f, 0.78f, 0.8f), Mathf.Max(1f, 1.5f * s));
            GUI.Label(new Rect(field.x + 14f * s, field.y, field.width - 20f * s, field.height), _localizer.Get("phone.message_hint"), _phHint);
            var send = new Rect(screen.xMax - 50f * s, barTop + 9f * s, 38f * s, 38f * s);
            GUI.color = UiColor.Fix(PhoneDark);
            GUI.DrawTexture(send, GlowSkin.Disc);
            GUI.color = Color.white;
            float arrow = 20f * s;
            GUI.DrawTexture(new Rect(send.center.x - arrow * 0.45f, send.center.y - arrow * 0.5f, arrow, arrow), GlowSkin.SendArrow);
        }

        /// <summary>
        /// The numbered replies above the message field, with a thin time bar above them when timed.
        /// <paramref name="optionsTop"/> is where they start. False when a click picked a reply and drawing stops.
        /// </summary>
        private bool DrawPhoneReplies(Event e, Rect screen, float barTop, float s, bool repaint, out float optionsTop)
        {
            int count = PhoneReplyCount;
            float optionW = screen.width - 24f * s;
            float optionsH = MeasurePhoneReplies(count, optionW, s);
            bool timed = _chatOptions.Count > 0 && _chatTimerSeconds > 0f;
            if (timed) optionsH += 11f * s;
            optionsTop = barTop - 8f * s - optionsH;
            float oy = optionsTop;
            if (timed)
            {
                if (repaint) DrawPhoneTimeBar(new Rect(screen.x + 12f * s, oy, optionW, 3f * s));
                oy += 11f * s;
            }

            for (int i = 0; i < count; i++)
            {
                if (DrawPhoneReply(e, i, new Rect(screen.x + 12f * s, oy, optionW, _phoneReplyHeights[i]), s, repaint)) return false;
                oy += _phoneReplyHeights[i] + 7f * s;
            }

            return true;
        }

        /// <summary>Measures each reply box into <c>_phoneReplyHeights</c>; returns their height with the gaps.</summary>
        private float MeasurePhoneReplies(int count, float optionW, float s)
        {
            if (_phoneReplyHeights.Length < count) _phoneReplyHeights = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                _phoneMeasure.text = PhoneReplyText(i);
                _phoneReplyHeights[i] = Mathf.Max(38f * s, _phOption.CalcHeight(_phoneMeasure, optionW));
                total += _phoneReplyHeights[i] + 7f * s;
            }

            return total;
        }

        /// <summary>The time left on a timed reply as a thin bar in <paramref name="bar"/>, red near the end. Repaint only.</summary>
        private void DrawPhoneTimeBar(Rect bar)
        {
            float left = Mathf.Clamp01(1f - (Time.time - _chatTimerStarted) / _chatTimerSeconds);
            GUI.color = UiColor.Fix(PhoneLine);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = UiColor.Fix(ChoiceRules.IsLate(left) ? PhoneLate : PhoneDark);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * left, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>Reply <paramref name="i"/>: an outlined box, filled under the mouse, its number and text. True when a click on it was used.</summary>
        private bool DrawPhoneReply(Event e, int i, Rect box, float s, bool repaint)
        {
            bool hover = box.Contains(e.mousePosition);
            if (repaint)
            {
                if (hover) GlowSkin.DrawRounded(box, 12f * s, PhoneIncoming);
                GlowSkin.DrawRounded(box, 12f * s, PhoneDark, Mathf.Max(1f, 1.6f * s));
            }

            GUI.Label(new Rect(box.x, box.y, 30f * s, box.height), i < ReplyNumbers.Length ? ReplyNumbers[i] : (i + 1).ToString(), _phOptionNum);
            GUI.Label(box, PhoneReplyText(i), _phOption);
            if (e.type != EventType.MouseDown || e.button != 0 || !hover) return false;
            e.Use();
            if (ChoiceRules.AcceptsPress(_chatOptionsOpenedAt, Time.unscaledTimeAsDouble, true)) PickPhoneReply(i);
            return true;
        }

        private void DrawPhoneStatusBar(Rect screen, float s, bool repaint)
        {
            float barH = 40f * s;
            if (repaint)
            {
                var notch = new Rect(screen.center.x - 44f * s, screen.y + 9f * s, 88f * s, 24f * s);
                GlowSkin.DrawRounded(notch, 12f * s, new Color(0.04f, 0.04f, 0.045f));

                // Signal: four rising bars; battery: an outline, its fill and the nub.
                float right = screen.xMax - 26f * s;
                var battery = new Rect(right - 22f * s, screen.y + barH * 0.5f - 5.5f * s, 22f * s, 11f * s);
                GlowSkin.DrawRounded(battery, 3f * s, PhoneDark, Mathf.Max(1f, 1.3f * s));
                GUI.color = UiColor.Fix(PhoneDark);
                GUI.DrawTexture(new Rect(battery.x + 2.5f * s, battery.y + 2.5f * s, (battery.width - 5f * s) * 0.7f, battery.height - 5f * s), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(battery.xMax + 1f * s, battery.center.y - 2f * s, 2f * s, 4f * s), Texture2D.whiteTexture);
                float barW = 3f * s;
                float x = battery.x - 10f * s - barW * 4f - 2f * s * 3f;
                for (int i = 0; i < 4; i++)
                {
                    float bh = (4f + i * 2.5f) * s;
                    GUI.DrawTexture(new Rect(x + i * (barW + 2f * s), battery.yMax - bh, barW, bh), Texture2D.whiteTexture);
                }

                GUI.color = Color.white;
            }

            if (!string.IsNullOrEmpty(_phoneClock)) GUI.Label(new Rect(screen.x + 30f * s, screen.y + 2f * s, 80f * s, barH), _phoneClock, _phClock);
        }

        /// <summary>The back arrow, the contact's grey circle, name and status. Returns where the messages start.</summary>
        private float DrawPhoneHeader(Rect screen, float s, bool repaint)
        {
            float top = screen.y + 40f * s;
            float height = 62f * s;
            float cy = top + height * 0.5f;
            if (repaint)
            {
                GUI.color = UiColor.Fix(PhoneDark);
                GUI.DrawTexture(new Rect(screen.x + 10f * s, cy - 12f * s, 16f * s, 24f * s), GlowSkin.Chevron);
                GUI.color = UiColor.Fix(PhoneAvatar);
                GUI.DrawTexture(new Rect(screen.x + 34f * s, cy - 18f * s, 36f * s, 36f * s), GlowSkin.Disc);
                GUI.color = UiColor.Fix(PhoneLine);
                GUI.DrawTexture(new Rect(screen.x, top + height, screen.width, Mathf.Max(1f, s)), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            GUI.Label(new Rect(screen.x + 34f * s, cy - 18f * s, 36f * s, 36f * s), ContactInitial(_chatSenderKey), _phInitial);
            float textX = screen.x + 80f * s;
            float textW = screen.xMax - 12f * s - textX;
            GUI.Label(new Rect(textX, cy - 21f * s, textW, 24f * s), ContactName(_chatSenderKey), _phName);
            GUI.Label(new Rect(textX, cy + 3f * s, textW, 18f * s), _localizer.Get(_chatTyping ? "ui.typing" : "phone.status.online"), _phSmall);
            return top + height + Mathf.Max(1f, s);
        }

        /// <summary>Day separators, bubbles, times and the typing bubble, bottom-aligned so the newest is always in view.</summary>
        private void DrawPhoneMessages(Rect area, float s, bool repaint)
        {
            float maxBubble = area.width * 0.72f;
            float gap = 8f * s;
            float total = MeasurePhoneMessages(maxBubble, s);

            GUI.BeginGroup(area);
            float y = Mathf.Min(gap, area.height - total);
            string lastDay = null;
            foreach (ChatLine line in _chat)
            {
                if (!string.IsNullOrEmpty(line.DayKey) && line.DayKey != lastDay)
                {
                    lastDay = line.DayKey;
                    y = DrawPhoneDay(line.DayKey, y, area.width, s);
                }

                y = DrawPhoneBubble(line, y, area.width, maxBubble, s, repaint) + gap;
            }

            if (_chatTyping) DrawTypingBubble(y, s, repaint);
            GUI.EndGroup();
        }

        /// <summary>The height of every day separator, bubble, time and the typing bubble, with the gaps.</summary>
        private float MeasurePhoneMessages(float maxBubble, float s)
        {
            float gap = 8f * s, timeH = 16f * s, dayH = 28f * s;
            float total = gap;
            string lastDay = null;
            foreach (ChatLine line in _chat)
            {
                if (!string.IsNullOrEmpty(line.DayKey) && line.DayKey != lastDay) { lastDay = line.DayKey; total += dayH; }
                _phoneMeasure.text = _localizer.Get(line.TextKey);
                GUIStyle style = line.FromBauica ? _phBubbleMine : _phBubble;
                total += style.CalcHeight(_phoneMeasure, maxBubble) + (string.IsNullOrEmpty(line.Time) ? 0f : timeH) + gap;
            }

            if (_chatTyping) total += 32f * s + gap;
            return total;
        }

        /// <summary>A day separator ("Today", "Yesterday") centred at <paramref name="y"/>; returns the y below it.</summary>
        private float DrawPhoneDay(string dayKey, float y, float width, float s)
        {
            float dayH = 28f * s;
            _phSmall.alignment = TextAnchor.MiddleCenter;
            GUI.Label(new Rect(0f, y, width, dayH), _localizer.Get(dayKey), _phSmall);
            _phSmall.alignment = TextAnchor.MiddleLeft;
            return y + dayH;
        }

        /// <summary>One message: its bubble (right and dark from Bauica, left and grey with the contact's circle otherwise) and its time. Returns the y below it.</summary>
        private float DrawPhoneBubble(ChatLine line, float y, float width, float maxBubble, float s, bool repaint)
        {
            float avatar = 24f * s, timeH = 16f * s;
            GUIStyle style = line.FromBauica ? _phBubbleMine : _phBubble;
            _phoneMeasure.text = _localizer.Get(line.TextKey);
            float bubbleH = style.CalcHeight(_phoneMeasure, maxBubble);
            float bubbleW = Mathf.Min(maxBubble, style.CalcSize(_phoneMeasure).x + 2f);
            float x = line.FromBauica ? width - 12f * s - bubbleW : 12f * s + avatar + 8f * s;
            var bubble = new Rect(x, y, bubbleW, bubbleH);
            if (repaint) GlowSkin.DrawRounded(bubble, 15f * s, line.FromBauica ? PhoneDark : PhoneIncoming);
            if (!line.FromBauica) DrawPhoneAvatar(new Rect(12f * s, bubble.yMax - avatar, avatar, avatar), repaint);
            GUI.Label(bubble, _phoneMeasure, style);
            y += bubbleH;
            if (string.IsNullOrEmpty(line.Time)) return y;
            _phTime.alignment = line.FromBauica ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            GUI.Label(new Rect(bubble.x + 4f * s, y + 3f * s, bubble.width - 8f * s, timeH), line.Time, _phTime);
            return y + timeH;
        }

        /// <summary>The contact's small grey circle with their initial, beside an incoming bubble.</summary>
        private void DrawPhoneAvatar(Rect face, bool repaint)
        {
            if (repaint)
            {
                GUI.color = UiColor.Fix(PhoneAvatar);
                GUI.DrawTexture(face, GlowSkin.Disc);
                GUI.color = Color.white;
            }

            int px = _phInitial.fontSize;
            _phInitial.fontSize = Mathf.Max(10, Mathf.RoundToInt(px * 0.72f));
            GUI.Label(face, ContactInitial(_chatSenderKey), _phInitial);
            _phInitial.fontSize = px;
        }

        /// <summary>The "typing" bubble at <paramref name="y"/>: the contact's circle and three dots that breathe one after another.</summary>
        private void DrawTypingBubble(float y, float s, bool repaint)
        {
            float avatar = 24f * s;
            var bubble = new Rect(12f * s + avatar + 8f * s, y, 56f * s, 32f * s);
            GlowSkin.DrawRounded(bubble, 15f * s, PhoneIncoming);
            DrawPhoneAvatar(new Rect(12f * s, bubble.yMax - avatar, avatar, avatar), repaint);
            GUI.color = UiColor.Fix(PhoneGrey);
            float dot = 7f * s;
            for (int i = 0; i < 3; i++)
            {
                float lift = Mathf.Max(0f, Mathf.Sin((Time.unscaledTime * 6f) - i * 0.9f)) * 2f * s;
                GUI.DrawTexture(new Rect(bubble.x + 12f * s + i * (dot + 5f * s), bubble.center.y - dot * 0.5f - lift, dot, dot), GlowSkin.Disc);
            }

            GUI.color = Color.white;
        }

        /// <summary>A notification while the phone is away: a small white banner at the top centre with the contact and one line of the message.</summary>
        private void DrawPhoneToast(float w, float h)
        {
            // While the phone itself is open the message is already on screen; the banner would only peek out behind it.
            if (Time.time >= _phoneUntil || string.IsNullOrEmpty(_phoneText) || _panel == Panel.Chat) return;
            float s = h / 1080f;
            EnsurePhoneStyles(s);
            float alpha = Mathf.Clamp01((_phoneUntil - Time.time) / 0.4f);
            float bw = Mathf.Max(0f, Mathf.Min(520f * s, w - 32f));
            var banner = new Rect((w - bw) * 0.5f, 20f * s, bw, 72f * s);
            GlowSkin.DrawGlow(banner, new Color(0f, 0f, 0f, 0.35f * alpha));
            GlowSkin.DrawRounded(banner, 18f * s, new Color(PhoneScreen.r, PhoneScreen.g, PhoneScreen.b, 0.97f * alpha));
            var circle = new Rect(banner.x + 14f * s, banner.center.y - 20f * s, 40f * s, 40f * s);
            GUI.color = UiColor.Fix(new Color(PhoneAvatar.r, PhoneAvatar.g, PhoneAvatar.b, alpha));
            if (Event.current.type == EventType.Repaint) GUI.DrawTexture(circle, GlowSkin.Disc);
            GUI.color = UiColor.Fix(new Color(1f, 1f, 1f, alpha));
            GUI.Label(circle, ContactInitial(_phoneSender), _phInitial);
            float textX = circle.xMax + 12f * s;
            float textW = banner.xMax - 16f * s - textX;
            GUI.Label(new Rect(textX, banner.y + 10f * s, textW, 26f * s), ContactName(_phoneSender), _phToastName);
            GUI.Label(new Rect(textX, banner.y + 36f * s, textW, 24f * s), ToastLine(_localizer.Get(_phoneText), textW), _phToastText);
            GUI.color = Color.white;
        }

        /// <summary>The toast's one line (<see cref="OneLine"/>), cut again only when the text, width or size changed.</summary>
        private string ToastLine(string text, float width)
        {
            int px = _phToastText.fontSize;
            if (text == _toastLineSource && Mathf.Approximately(width, _toastLineWidth) && px == _toastLinePx) return _toastLine;
            _toastLine = OneLine(text, _phToastText, width);
            _toastLineSource = text;
            _toastLineWidth = width;
            _toastLinePx = px;
            return _toastLine;
        }

        /// <summary><paramref name="text"/> cut to one line of <paramref name="width"/>, ending in "…" when cut.</summary>
        private static string OneLine(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            text = text.Replace('\n', ' ');
            if (Width(text, style) <= width) return text;
            int lo = 0, hi = text.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Width(text.Substring(0, mid).TrimEnd() + ChoiceRules.Ellipsis, style) <= width) lo = mid;
                else hi = mid - 1;
            }

            return text.Substring(0, lo).TrimEnd() + ChoiceRules.Ellipsis;
        }

        private static float Width(string text, GUIStyle style)
        {
            s_oneLine.text = text;
            return style.CalcSize(s_oneLine).x;
        }
    }
}
