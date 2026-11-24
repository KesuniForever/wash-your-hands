using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using WashYourHands.Items;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.Player;

namespace WashYourHands.UI
{
    /// <summary>One message in the phone's chat history (localization keys).</summary>
    [Serializable]
    public struct ChatLine
    {
        /// <summary>Day separator shown above this message when it changes, e.g. "chat.day.two_days_ago".</summary>
        public string DayKey;

        /// <summary>True for Bauica's own messages (right side).</summary>
        public bool FromBauica;

        /// <summary>Localization key of the message text.</summary>
        public string TextKey;
    }

    /// <summary>One row of the stock software: what the records, the stock card and the shelf say.</summary>
    public struct StockLine
    {
        /// <summary>Item name, already localized.</summary>
        public string Name;

        /// <summary>Stock according to the sales records.</summary>
        public int Recorded;

        /// <summary>Stock according to the stock card.</summary>
        public int Card;

        /// <summary>Stock actually on the shelf.</summary>
        public int Physical;

        /// <summary>True when all three agree.</summary>
        public bool Matches => Recorded == Card && Card == Physical;
    }

    /// <summary>
    /// Placeholder UI for the prototypes, drawn with IMGUI: title card, subtitles, the phone
    /// toast and chat, dialogue choices, 2D paper close-ups (with optional writing choices), the
    /// stock software, the CCTV screen, the inventory (I), the end summary, the current task line
    /// and a hidden debug overlay (F11). Panels free the cursor; a click outside a panel closes
    /// it (design/game-system-document.md §3).
    /// Esc opens the conversation log over everything and freezes the game; Esc again opens a
    /// temporary playtest menu (resume, restart, pause or stop Unity); a third Esc closes it
    /// (Khelda, 7 Nov 2026). Temporary: in a browser the first Esc only releases the mouse, so
    /// the jam build needs another key. Replaced when the real GUI is designed.
    /// </summary>
    public sealed class PrototypeUI : MonoBehaviour
    {
        private enum Panel { None, Choices, Paper, Cctv, Chat, Stock, End, Inventory, Padlock, Qte, Work }

        private enum Overlay { None, Log, Menu }

        /// <summary>A line on screen: who says it, its key, and when it started and ends.</summary>
        private struct Subtitle
        {
            public string SpeakerKey;
            public string LineKey;
            public float Since;
            public float Until;
        }

        private enum LogKind { Spoken, Thought, Narration, MessageIn, MessageOut, Task }

        /// <summary>One line of the conversation log, kept as keys so F12 re-translates it.</summary>
        private struct LogEntry
        {
            public LogKind Kind;
            public string SpeakerKey;
            public string TextKey;
        }

        [SerializeField] private Localizer _localizer;
        [SerializeField] private FirstPersonController _controller;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private AudioSource _phoneBuzz;
        [SerializeField, Tooltip("2D source for the heartbeat under timed answers.")]
        private AudioSource _heartbeat;
        [SerializeField] private AudioClip _heartbeatClip;
        [SerializeField, Tooltip("Bauica's inventory, listed by the I panel.")]
        private ItemCarrier _carrier;
        [SerializeField, Min(1), Tooltip("Most subtitles on screen at once (film-style stack).")]
        private int _maxSubtitles = 3;
        [SerializeField, Min(0f), Tooltip("Seconds a line stays up after the next line of an exchange starts.")]
        private float _subtitleLinger = 1.2f;
        [SerializeField, Min(10), Tooltip("Oldest log lines are dropped past this many.")]
        private int _logLimit = 200;
        [SerializeField, Min(0.05f), Tooltip("Seconds between stock rows appearing during a check.")]
        private float _stockRowSeconds = 0.45f;

        private readonly List<Subtitle> _subtitles = new List<Subtitle>();
        private readonly List<Subtitle> _subtitleOrder = new List<Subtitle>();
        private string _phoneSender;
        private string _phoneText;
        private float _phoneUntil;
        private string _titleKey;
        private string _titleNameKey;
        private string _titleDateKey;
        private float _titleUntil;
        private float _titleSeconds;
        private bool _titleStaysBlack;

        // A title that stays black keeps its black this much longer, so the next black screen
        // takes over without a frame of the world in between.
        private const float TitleBlackGrace = 0.25f;

        private bool _monoActive;
        private string _monoText;
        private int _monoShown;
        private float _monoAlpha;
        private float _monoBlack;
        private bool _monoWaiting;
        private bool _monoAdvance;
        private Color _monoColor;
        private string _cardTitle;
        private string _cardName;
        private string _cardDate;
        private float _cardAlpha;
        private GUIStyle _monoStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _cardDateStyle;
        private GUIStyle _cardNameStyle;
        private string _objectiveKey;

        private Panel _panel;
        private string _choicesTitleKey;
        private readonly List<(string label, Action action)> _choices = new List<(string, Action)>();
        private string _paperText;
        private readonly List<(string label, Action action)> _paperChoices = new List<(string, Action)>();
        private Texture _cctvA;
        private Texture _cctvB;
        private CctvRecordings _cctvRec;
        private bool _cctvRecTab;
        private int _cctvPreview = -1;
        private bool _cctvConfirm;
        private string _chatSenderKey;
        private readonly List<ChatLine> _chat = new List<ChatLine>();
        private string _chatReplyKey;
        private Action _chatOnReply;
        private readonly List<StockLine> _stock = new List<StockLine>();
        private float _stockStarted;
        private bool _stockAnimate;
        private bool _stockFinishedRaised;
        private Action _stockOnFinished;
        private Action _onClose;
        private string _endText;
        private bool _showDebug;
        private Func<string> _debugProvider;
        private readonly List<(string key, Action action)> _debugJumps = new List<(string key, Action action)>();
        private Overlay _overlay;
        private string _protagonistSpeaker = "speaker.bauica";
        private string _protagonistThought = "speaker.bauica_thought";
        private bool _cinematic;
        private float _skipProgress = -1f;
        private float _blackout;
        private Action _endContinue;
        private string _endContinueKey;
        private bool _chatModal;
        private bool _chatTyping;
        private readonly List<(string label, Action action)> _chatOptions = new List<(string, Action)>();
        private float _chatTimerSeconds;
        private float _chatTimerStarted;
        private Action _chatOnTimeout;
        private float _nextHeartbeat;
        private float _savedTimeScale = 1f;
        private readonly List<LogEntry> _log = new List<LogEntry>();
        private Vector2 _logScroll;
        private bool _logScrollToEnd;

        // Timed choices face to face (the owner's question on the last night).
        private float _choicesTimerSeconds;
        private float _choicesTimerStarted;
        private Action _choicesOnTimeout;

        // Padlock (Kate's locker).
        private string _padlockTitleKey;
        private int[] _padlock = new int[0];
        private Func<string, bool> _padlockTry;
        private float _padlockWrongUntil;

        // Quick-time event: press the shown keys in order, each in time.
        private static readonly Key[] QteKeys = { Key.W, Key.A, Key.S, Key.D };
        private string _qteTitleKey;
        private Key[] _qteSequence = new Key[0];
        private int _qteIndex;
        private float _qteKeySeconds;
        private float _qteFirstKeySeconds;
        private float _qteKeyStarted;
        private float _qteLeadUntil;
        private float _qtePopStarted;
        private Action<bool> _qteDone;

        // A screen with a task running on it (deleting CCTV footage).
        private string _workText;
        private float _workProgress = -1f;
        private readonly List<(string label, Action action)> _workChoices = new List<(string, Action)>();

        private GUIStyle _subtitleStyle;
        private GUIStyle _boxStyle;
        private GUIStyle _paperStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bubbleStyle;
        private GUIStyle _centerSmallStyle;
        private GUIStyle _stockStyle;
        private GUIStyle _stampStyle;
        private GUIStyle _objectiveStyle;
        private GUIStyle _logStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _leftSmallStyle;
        private GUIStyle _lightSmallStyle;
        private GUIStyle _headingStyle;

        /// <summary>True while a panel, the log or the menu holds the cursor (timers wait).</summary>
        public bool PanelOpen => _panel != Panel.None || _overlay != Overlay.None;

        /// <summary>Text for a localization key in the current language.</summary>
        public string Text(string key) => _localizer.Get(key);

        /// <summary>Localized text with {0}, {1}... filled in.</summary>
        public string Format(string key, params object[] args) => _localizer.Format(key, args);

        /// <summary>
        /// Sets the current task shown small in the top-left corner (Night 1 onboarding: one
        /// task at a time, objective before teaching; Pascal Luban, Core System). Null or empty
        /// hides it. A new task is also written to the log.
        /// </summary>
        public void SetObjective(string textKey)
        {
            if (!string.IsNullOrEmpty(textKey) && textKey != _objectiveKey) AddLog(LogKind.Task, null, textKey);
            _objectiveKey = textKey;
        }

        /// <summary>
        /// Shows a spoken line as a subtitle and writes it to the log. <paramref name="speakerKey"/>
        /// may be empty for narration.
        /// </summary>
        public void Say(string speakerKey, string lineKey, float seconds = 4f)
        {
            if (string.IsNullOrEmpty(lineKey)) return;
            speakerKey ??= string.Empty;

            // World objects think "as Bauica"; when someone else is played (Kate), it is their thought.
            if (speakerKey == "speaker.bauica_thought") speakerKey = _protagonistThought;

            // Film-style: lines stack instead of wiping each other; one line per speaker.
            seconds = Mathf.Max(seconds, ReadingSeconds(lineKey));
            _subtitles.RemoveAll(s => s.SpeakerKey == speakerKey);
            _subtitles.Add(new Subtitle { SpeakerKey = speakerKey, LineKey = lineKey, Since = Time.time, Until = Time.time + seconds });
            while (_subtitles.Count > _maxSubtitles) _subtitles.RemoveAt(0);

            LogKind kind = string.IsNullOrEmpty(speakerKey) ? LogKind.Narration
                : speakerKey.EndsWith("_thought") ? LogKind.Thought : LogKind.Spoken;
            AddLog(kind, speakerKey, lineKey);
        }

        /// <summary>Seconds a line needs to be read comfortably.</summary>
        public float ReadingSeconds(string lineKey) => Mathf.Clamp(1.4f + 0.055f * _localizer.Get(lineKey).Length, 2f, 7f);

        /// <summary>
        /// Says lines one after another, each held long enough to read; the previous line
        /// lingers a moment, so a reply never wipes what came before (Khelda, 7 Nov 2026).
        /// </summary>
        public IEnumerator SayLines(IList<(string speakerKey, string textKey)> lines)
        {
            foreach ((string speakerKey, string textKey) in lines)
            {
                if (string.IsNullOrEmpty(textKey)) continue;
                float seconds = ReadingSeconds(textKey);
                Say(speakerKey, textKey, seconds + _subtitleLinger);
                yield return new WaitForSeconds(seconds);
            }
        }

        /// <summary>Buzzes the phone and shows a message toast from <paramref name="senderKey"/>.</summary>
        public void Phone(string senderKey, string messageKey, float seconds = 7f)
        {
            _phoneSender = senderKey;
            _phoneText = messageKey;
            _phoneUntil = Time.time + seconds;
            if (_phoneBuzz != null) _phoneBuzz.Play();
            AddLog(LogKind.MessageIn, senderKey, messageKey);
        }

        /// <summary>
        /// Shows a full-screen title card that fades out over its last second. With
        /// <paramref name="staysBlack"/> only the words fade and the screen stays black, for a part
        /// that opens on black (the opening disclaimer, then Bauica's first line): the world never
        /// shows in between.
        /// </summary>
        public void ShowTitle(string textKey, float seconds, bool staysBlack = false)
        {
            _titleKey = textKey;
            _titleNameKey = null;
            _titleDateKey = null;
            _titleSeconds = Mathf.Max(1f, seconds);
            _titleUntil = Time.time + _titleSeconds;
            _titleStaysBlack = staysBlack;
        }

        /// <summary>
        /// Shows a full-screen shift card (Khelda, 12 Nov 2026): the shift label in small spaced
        /// capitals, the name of the character being played, then the date. <paramref name="nameKey"/>
        /// may be null (the failure-ending morning is a cutscene, so nobody is named). Fades out over
        /// its last second, like <see cref="ShowTitle"/>.
        /// </summary>
        public void ShowTitleCard(string labelKey, string nameKey, string dateKey, float seconds)
        {
            ShowTitle(labelKey, seconds);
            _titleNameKey = nameKey;
            _titleDateKey = dateKey;
        }

        /// <summary>Text colour of Bauica's opening monologue (warm).</summary>
        public static readonly Color BauicaVoice = new Color(1f, 0.86f, 0.5f);

        /// <summary>Text colour of Kate's opening monologue (cool).</summary>
        public static readonly Color KateVoice = new Color(0.86f, 0.92f, 1f);

        private const float MonologueCharsPerSecond = 34f;

        /// <summary>True while an opening monologue or its title card covers the screen.</summary>
        public bool MonologueActive => _monoActive;

        /// <summary>
        /// The opening of a part (Khelda, 11 Nov 2026): a black screen, the played character
        /// introducing herself in first person, one typed line per click, then a small title card
        /// (<paramref name="titleKey"/> in spaced capitals, <paramref name="dateKey"/> under it;
        /// either may be null) that fades into the world. The player cannot move meanwhile.
        /// With <paramref name="nameKey"/> the card becomes a shift card (Khelda, 12 Nov 2026):
        /// shift label, the played character's name, then the date. <paramref name="introTitleKey"/>,
        /// when given, is shown alone first (the game title before the first shift card).
        /// <paramref name="onFadeIn"/>, when given, runs as the black starts to fade, so a cutscene
        /// can begin under it (the intro: Bauica's first line on black, then the shop).
        /// </summary>
        public IEnumerator PlayMonologue(string[] lineKeys, Color color, string titleKey, string dateKey,
            string nameKey = null, string introTitleKey = null, Action onFadeIn = null)
        {
            StopMonologue();
            _monoActive = true;
            _monoAdvance = false;
            _monoColor = color;
            _monoBlack = 1f;
            _monoText = null;
            _cardTitle = null;
            _cardName = null;
            _cardDate = null;
            _cardAlpha = 0f;
            _controller.BeginScripted();

            foreach (string key in lineKeys)
            {
                _monoText = _localizer.Get(key);
                _monoShown = 0;
                _monoAlpha = 1f;
                _monoWaiting = false;
                float typed = 0f;
                yield return null;
                while (_monoShown < _monoText.Length)
                {
                    typed += Time.unscaledDeltaTime * MonologueCharsPerSecond;
                    _monoShown = MonologueClicked() ? _monoText.Length : Mathf.Min(_monoText.Length, (int)typed);
                    yield return null;
                }

                _monoWaiting = true;
                yield return null;
                while (!MonologueClicked()) yield return null;
                _monoWaiting = false;
                for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
                {
                    _monoAlpha = 1f - t / 0.3f;
                    yield return null;
                }

                _monoAlpha = 0f;
            }

            _monoText = null;
            if (!string.IsNullOrEmpty(introTitleKey))
            {
                // The game title on its own, faded out again before the shift card.
                _cardTitle = Spaced(_localizer.Get(introTitleKey));
                for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
                {
                    _cardAlpha = t / 0.7f;
                    yield return null;
                }

                _cardAlpha = 1f;
                for (float t = 0f; t < 2.2f && !MonologueClicked(); t += Time.unscaledDeltaTime) yield return null;
                for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
                {
                    _cardAlpha = 1f - t / 0.5f;
                    yield return null;
                }

                _cardAlpha = 0f;
                _cardTitle = null;
            }

            bool card = !string.IsNullOrEmpty(titleKey) || !string.IsNullOrEmpty(dateKey);
            if (card)
            {
                _cardTitle = string.IsNullOrEmpty(titleKey) ? null : Spaced(_localizer.Get(titleKey));
                _cardName = string.IsNullOrEmpty(nameKey) ? null : _localizer.Get(nameKey);
                string date = string.IsNullOrEmpty(dateKey) ? null : _localizer.Get(dateKey);
                _cardDate = date == null ? null : (_cardName != null ? date : Spaced(date));
                for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
                {
                    _cardAlpha = t / 0.7f;
                    yield return null;
                }

                _cardAlpha = 1f;
                for (float t = 0f; t < 2.6f && !MonologueClicked(); t += Time.unscaledDeltaTime) yield return null;
            }

            // The card and the black fade together, into the world.
            onFadeIn?.Invoke();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
            {
                _cardAlpha = card ? 1f - Mathf.Clamp01(t / 0.6f) : 0f;
                _monoBlack = 1f - t;
                yield return null;
            }

            StopMonologue();
        }

        /// <summary>Ends a monologue at once (a playtest jump, or a new part taking over).</summary>
        public void StopMonologue()
        {
            if (!_monoActive) return;
            _monoActive = false;
            _monoText = null;
            _cardTitle = null;
            _cardName = null;
            _cardDate = null;
            _controller.EndScripted();
        }

        /// <summary>Advances the monologue as a left click would (automated playtests; the Game view may be unfocused).</summary>
        public void AdvanceMonologue() => _monoAdvance = true;

        private bool MonologueClicked()
        {
            bool clicked = _monoAdvance ||
                (_overlay == Overlay.None && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
            _monoAdvance = false;
            return clicked;
        }

        /// <summary>"Wash Your Hands" → "W A S H   Y O U R   H A N D S" (the cinematic title look).</summary>
        private static string Spaced(string text)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in text.ToUpperInvariant())
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(c == ' ' ? ' ' : c);
            }

            return sb.ToString();
        }

        private void EnsureCardStyles()
        {
            if (_monoStyle != null) return;
            _monoStyle = new GUIStyle(_subtitleStyle) { fontSize = 24, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false };
            _cardTitleStyle = new GUIStyle(_subtitleStyle) { fontSize = 30, alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false };
            _cardDateStyle = new GUIStyle(_subtitleStyle) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false };
            _cardNameStyle = new GUIStyle(_subtitleStyle) { fontSize = 36, alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = false };
        }

        /// <summary>
        /// The shift card's three lines, centred: a small spaced label, the played character's
        /// name, then the date. Any line may be null. Uses the current GUI.color alpha.
        /// </summary>
        private void DrawShiftCard(float w, float h, string label, string name, string date)
        {
            EnsureCardStyles();
            float mid = h * 0.5f;
            bool hasName = name != null;
            if (label != null)
            {
                _cardDateStyle.normal.textColor = new Color(0.56f, 0.83f, 0.8f);
                _cardDateStyle.fontSize = 14;
                GUI.Label(new Rect(0f, mid - (hasName ? 64f : 30f), w, 24f), label, _cardDateStyle);
            }

            if (hasName)
            {
                _cardNameStyle.normal.textColor = new Color(0.95f, 0.95f, 0.92f);
                GUI.Label(new Rect(0f, mid - 36f, w, 50f), name, _cardNameStyle);
            }

            if (date != null)
            {
                _cardDateStyle.normal.textColor = new Color(0.66f, 0.66f, 0.64f);
                _cardDateStyle.fontSize = 16;
                GUI.Label(new Rect(0f, mid + (hasName ? 18f : -4f), w, 26f), date, _cardDateStyle);
            }

            _cardDateStyle.fontSize = 15;
        }

        private void DrawMonologue(float w, float h)
        {
            EnsureCardStyles();

            GUI.color = new Color(0f, 0f, 0f, _monoBlack);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);

            if (!string.IsNullOrEmpty(_monoText))
            {
                // The box is sized for the whole line, so the text does not shift while it types.
                var full = new GUIContent(_monoText);
                float width = Mathf.Min(w * 0.62f, _monoStyle.CalcSize(full).x + 4f);
                float height = _monoStyle.CalcHeight(full, width);
                _monoStyle.normal.textColor = _monoColor;
                _monoStyle.hover.textColor = _monoColor;
                GUI.color = new Color(1f, 1f, 1f, _monoAlpha);
                GUI.Label(new Rect((w - width) * 0.5f, h * 0.46f - height * 0.5f, width, height), _monoText.Substring(0, Mathf.Min(_monoShown, _monoText.Length)), _monoStyle);
                if (_monoWaiting)
                {
                    _cardDateStyle.normal.textColor = new Color(0.55f, 0.55f, 0.55f);
                    GUI.Label(new Rect(0f, h - 72f, w, 30f), _localizer.Get("ui.mono_continue"), _cardDateStyle);
                }
            }

            if (_cardAlpha > 0f && _cardName != null)
            {
                GUI.color = new Color(1f, 1f, 1f, _cardAlpha);
                DrawShiftCard(w, h, _cardTitle, _cardName, _cardDate);
            }
            else if (_cardAlpha > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, _cardAlpha);
                bool both = _cardTitle != null && _cardDate != null;
                if (_cardTitle != null)
                {
                    _cardTitleStyle.normal.textColor = new Color(0.93f, 0.93f, 0.9f);
                    GUI.Label(new Rect(0f, h * 0.5f - (both ? 44f : 22f), w, 44f), _cardTitle, _cardTitleStyle);
                }

                if (_cardDate != null)
                {
                    _cardDateStyle.normal.textColor = both ? new Color(0.62f, 0.62f, 0.6f) : new Color(0.93f, 0.93f, 0.9f);
                    _cardDateStyle.fontSize = both ? 15 : 22;
                    GUI.Label(new Rect(0f, h * 0.5f + (both ? 10f : -15f), w, 30f), _cardDate, _cardDateStyle);
                    _cardDateStyle.fontSize = 15;
                }
            }

            GUI.color = Color.white;
        }

        /// <summary>
        /// Opens a list of choices. Choosing one closes the panel, then runs its action. A label
        /// is a localization key, or text already localized (e.g. "Hand over Kloravin 500 mg").
        /// </summary>
        public void ShowChoices(string titleKey, IList<(string key, Action action)> choices)
        {
            // One option is not a choice: it is simply said, like any other line (Khelda, 7 Nov 2026).
            if (choices.Count == 1)
            {
                choices[0].action?.Invoke();
                return;
            }

            Open(Panel.Choices, null);
            _choicesTitleKey = titleKey;
            _choices.Clear();
            _choices.AddRange(choices);
            _choicesTimerSeconds = 0f;
            _choicesOnTimeout = null;
        }

        /// <summary>
        /// Timed choices face to face (concept document, "Jawaban berwaktu", trigger 6): a thin
        /// bar and a quickening heartbeat; the panel cannot be dismissed, and when time runs out
        /// it closes and <paramref name="onTimeout"/> runs.
        /// </summary>
        public void ShowTimedChoices(string titleKey, IList<(string key, Action action)> choices, float seconds, Action onTimeout)
        {
            Open(Panel.Choices, null);
            _choicesTitleKey = titleKey;
            _choices.Clear();
            _choices.AddRange(choices);
            _choicesTimerSeconds = seconds;
            _choicesTimerStarted = Time.time;
            _choicesOnTimeout = onTimeout;
            _nextHeartbeat = Time.time;
        }

        /// <summary>
        /// Opens a padlock with <paramref name="digits"/> wheels. "Open" calls
        /// <paramref name="onTry"/> with the code; true closes the padlock, false shakes it.
        /// </summary>
        public void ShowPadlock(string titleKey, int digits, Func<string, bool> onTry, Action onClose = null)
        {
            Open(Panel.Padlock, onClose);
            _padlockTitleKey = titleKey;
            _padlock = new int[Mathf.Max(1, digits)];
            _padlockTry = onTry;
            _padlockWrongUntil = 0f;
        }

        /// <summary>Tries <paramref name="code"/> on the open padlock, as if dialled and "Open" pressed (tests).</summary>
        public bool TryPadlock(string code)
        {
            if (_panel != Panel.Padlock || code == null) return false;
            for (int i = 0; i < _padlock.Length && i < code.Length; i++) _padlock[i] = Mathf.Clamp(code[i] - '0', 0, 9);
            return SubmitPadlock();
        }

        /// <summary>
        /// A quick-time event: the keys appear one at a time. It opens with a lead-in of
        /// <paramref name="leadSeconds"/> (the first key pops in, its timer still full, a wrong key
        /// is ignored) so the player notices it (Khelda, 10 Nov 2026). Then the first key must be
        /// pressed within <paramref name="firstKeySeconds"/> and each later one within
        /// <paramref name="secondsPerKey"/>. A wrong key or running out of time fails it.
        /// </summary>
        public void ShowQte(string titleKey, Key[] sequence, float leadSeconds, float firstKeySeconds, float secondsPerKey, Action<bool> onDone)
        {
            Open(Panel.Qte, null);
            _qteTitleKey = titleKey;
            _qteSequence = sequence ?? new Key[0];
            _qteIndex = 0;
            _qteFirstKeySeconds = Mathf.Max(0.3f, firstKeySeconds);
            _qteKeySeconds = Mathf.Max(0.3f, secondsPerKey);
            _qteLeadUntil = Time.time + Mathf.Max(0f, leadSeconds);
            _qteKeyStarted = _qteLeadUntil;
            _qtePopStarted = Time.time;
            _qteDone = onDone;
            _nextHeartbeat = Time.time;
            if (_qteSequence.Length == 0) FinishQte(true);
        }

        private bool QteInLead => Time.time < _qteLeadUntil;

        private float QteKeyLimit => _qteIndex == 0 ? _qteFirstKeySeconds : _qteKeySeconds;

        /// <summary>True while a quick-time event runs.</summary>
        public bool QteRunning => _panel == Panel.Qte;

        /// <summary>The key the running quick-time event waits for.</summary>
        public Key QteExpected => _panel == Panel.Qte && _qteIndex < _qteSequence.Length ? _qteSequence[_qteIndex] : Key.None;

        /// <summary>Feeds one key press to the running quick-time event (also used by tests).</summary>
        public void QteInput(Key key)
        {
            if (_panel != Panel.Qte) return;
            if (key != _qteSequence[_qteIndex])
            {
                // During the lead-in a wrong key is not a failure yet: the player is still finding the keys.
                if (!QteInLead) FinishQte(false);
                return;
            }

            _qteIndex++;
            _qteLeadUntil = 0f;
            _qteKeyStarted = Time.time;
            _qtePopStarted = Time.time;
            if (_qteIndex >= _qteSequence.Length) FinishQte(true);
        }

        /// <summary>
        /// Opens a screen showing a running task (deleting CCTV footage) with optional buttons.
        /// Clicking outside leaves it, and <paramref name="onClose"/> runs.
        /// </summary>
        public void ShowWork(string text, IList<(string label, Action action)> choices, Action onClose)
        {
            Open(Panel.Work, onClose);
            _workText = text;
            _workProgress = -1f;
            _workChoices.Clear();
            if (choices != null) _workChoices.AddRange(choices);
        }

        /// <summary>Changes the text of the open work screen.</summary>
        public void SetWorkText(string text) => _workText = text;

        /// <summary>Progress bar of the work screen (0–1); negative hides it.</summary>
        public void SetWorkProgress(float progress) => _workProgress = progress;

        /// <summary>True while the work screen is open.</summary>
        public bool WorkOpen => _panel == Panel.Work;

        private bool SubmitPadlock()
        {
            string code = string.Concat(_padlock);
            if (_padlockTry != null && _padlockTry(code))
            {
                ClosePanel();
                return true;
            }

            _padlockWrongUntil = Time.time + 1.2f;
            return false;
        }

        private void FinishQte(bool ok)
        {
            Action<bool> done = _qteDone;
            _qteDone = null;
            ClosePanel();
            done?.Invoke(ok);
        }

        /// <summary>Opens a 2D paper close-up (a prescription, a note) from a localization key.</summary>
        public void ShowPaper(string textKey, Action onClose = null)
        {
            ShowPaperText(_localizer.Get(textKey), null, onClose);
        }

        /// <summary>
        /// Opens a 2D paper close-up with text already composed, and optional writing choices
        /// (labels already localized). Choosing one closes the paper, then runs its action.
        /// </summary>
        public void ShowPaperText(string text, IList<(string label, Action action)> choices, Action onClose = null)
        {
            Open(Panel.Paper, onClose);
            _paperText = text;
            _paperChoices.Clear();
            if (choices != null) _paperChoices.AddRange(choices);
        }

        /// <summary>
        /// Opens the CCTV screen: a LIVE tab with the two camera feeds and a RECORDINGS tab with
        /// <paramref name="recordings"/> (tick clips, delete them after a confirmation). It opens on
        /// RECORDINGS while a deletion is running.
        /// </summary>
        public void ShowCctv(Texture cam01, Texture cam02, CctvRecordings recordings, Action onClose)
        {
            Open(Panel.Cctv, onClose);
            _cctvA = cam01;
            _cctvB = cam02;
            _cctvRec = recordings;
            _cctvRecTab = recordings != null && recordings.Busy;
            _cctvPreview = -1;
            _cctvConfirm = false;
        }

        /// <summary>True while the CCTV screen is open.</summary>
        public bool CctvOpen => _panel == Panel.Cctv;

        /// <summary>True while the CCTV screen shows its RECORDINGS tab.</summary>
        public bool CctvRecordingsShown => _panel == Panel.Cctv && _cctvRecTab;

        /// <summary>Switches the open CCTV screen to RECORDINGS (true) or LIVE (false), as a click on the tab does (tests).</summary>
        public void ShowCctvTab(bool recordings)
        {
            if (_panel != Panel.Cctv) return;
            _cctvRecTab = recordings && _cctvRec != null;
            _cctvConfirm = false;
        }

        /// <summary>Presses the RECORDINGS tab's delete button, and confirms when <paramref name="confirm"/> is set (tests).</summary>
        public void PressCctvDelete(bool confirm)
        {
            if (!CctvRecordingsShown) return;
            PressDelete();
            if (confirm && _cctvConfirm) ConfirmDelete();
        }

        private void PressDelete()
        {
            if (_cctvRec == null || _cctvRec.Busy || TickedClips().Count == 0) return;
            if (_cctvRec.OnDelete == null)
            {
                if (!string.IsNullOrEmpty(_cctvRec.RefuseThoughtKey)) Say(_protagonistThought, _cctvRec.RefuseThoughtKey, 4f);
                return;
            }

            _cctvConfirm = true;
        }

        private void ConfirmDelete()
        {
            _cctvConfirm = false;
            List<CctvRecordings.Clip> ticked = TickedClips();
            if (ticked.Count > 0) _cctvRec.OnDelete?.Invoke(ticked);
        }

        private List<CctvRecordings.Clip> TickedClips()
        {
            var list = new List<CctvRecordings.Clip>();
            if (_cctvRec == null) return list;
            foreach (CctvRecordings.Clip clip in _cctvRec.Clips) if (clip.Ticked && !clip.Deleted) list.Add(clip);
            return list;
        }

        /// <summary>
        /// Opens the phone chat with its history. When <paramref name="replyKey"/> is set, a reply
        /// button sends it, closes the phone and runs <paramref name="onReply"/>.
        /// </summary>
        public void ShowChat(string senderKey, IList<ChatLine> lines, string replyKey, Action onReply)
        {
            Open(Panel.Chat, null);
            _chatModal = false;
            _chatTyping = false;
            ClearPhoneOptions();
            _chatSenderKey = senderKey;
            _chat.Clear();
            _chat.AddRange(lines);
            _chatReplyKey = replyKey;
            _chatOnReply = onReply;
        }

        /// <summary>
        /// Opens the stock software. With <paramref name="animate"/> the rows appear one by one
        /// and a stamp lands at the end; <paramref name="onFinished"/> runs when the stamp shows.
        /// </summary>
        public void ShowStock(IList<StockLine> lines, bool animate, Action onFinished)
        {
            Open(Panel.Stock, null);
            _stock.Clear();
            _stock.AddRange(lines);
            _stockAnimate = animate;
            _stockStarted = Time.time;
            _stockFinishedRaised = false;
            _stockOnFinished = onFinished;
        }

        /// <summary>Opens the inventory list (also on the I key).</summary>
        public void ShowInventory() => Open(Panel.Inventory, null);

        /// <summary>
        /// Shows an end-of-part summary. With <paramref name="continueKey"/> a button carries on to
        /// the next part and runs <paramref name="onContinue"/>; without it, it stays until a restart.
        /// </summary>
        public void ShowEnd(string text, string continueKey = null, Action onContinue = null)
        {
            Open(Panel.End, null);
            _endText = text;
            _endContinueKey = continueKey;
            _endContinue = onContinue;
        }

        /// <summary>
        /// Who the player is: their own lines show without a name and their thoughts in italics
        /// (Bauica at night, Kate on Day 2).
        /// </summary>
        public void SetProtagonist(string speakerKey, string thoughtKey)
        {
            _protagonistSpeaker = speakerKey;
            _protagonistThought = thoughtKey;
        }

        /// <summary>The player character's speaker key.</summary>
        public string ProtagonistSpeaker => _protagonistSpeaker;

        /// <summary>The player character's thought speaker key.</summary>
        public string ProtagonistThought => _protagonistThought;

        /// <summary>Cutscene mode: black bars, subtitles inside the lower bar, no task line or hints.</summary>
        public void SetCinematic(bool on)
        {
            _cinematic = on;
            if (!on) _skipProgress = -1f;
        }

        /// <summary>Shows the hold-to-skip hint with its progress (0–1); a negative value hides it.</summary>
        public void SetSkipProgress(float progress) => _skipProgress = progress;

        /// <summary>Covers the world with black (0 = none, 1 = fully black). Panels and subtitles stay on top.</summary>
        public void SetBlackout(float alpha) => _blackout = Mathf.Clamp01(alpha);

        /// <summary>Fades the black cover to <paramref name="to"/> over <paramref name="seconds"/>.</summary>
        public IEnumerator FadeBlackout(float to, float seconds)
        {
            float from = _blackout;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _blackout = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }

            _blackout = Mathf.Clamp01(to);
        }

        /// <summary>
        /// Opens the phone full screen on a chat that cannot be closed by clicking outside
        /// (Night 2: Bauica is at home, the phone is all there is).
        /// </summary>
        public void ShowPhone(string senderKey, IList<ChatLine> lines)
        {
            if (_panel != Panel.Chat) Open(Panel.Chat, null);
            _chatModal = true;
            _chatSenderKey = senderKey;
            _chat.Clear();
            if (lines != null) _chat.AddRange(lines);
            _chatReplyKey = null;
            _chatOnReply = null;
            _chatTyping = false;
            ClearPhoneOptions();
            if (_phoneBuzz != null) _phoneBuzz.Play();
        }

        /// <summary>A new message in the open phone chat (logged as sent or received).</summary>
        public void AddPhoneLine(ChatLine line)
        {
            _chat.Add(line);
            AddLog(line.FromBauica ? LogKind.MessageOut : LogKind.MessageIn, _chatSenderKey, line.TextKey);
        }

        /// <summary>Shows or hides the other side's "typing…" bubble.</summary>
        public void SetPhoneTyping(bool typing) => _chatTyping = typing;

        /// <summary>
        /// Reply options at the bottom of the phone. With <paramref name="seconds"/> above 0 a thin
        /// time bar runs and the heartbeat quickens; when it runs out <paramref name="onTimeout"/>
        /// runs instead (concept document, "Kecurigaan owner": timed answers).
        /// </summary>
        public void SetPhoneOptions(IList<(string key, Action action)> options, float seconds = 0f, Action onTimeout = null)
        {
            _chatOptions.Clear();
            _chatOptions.AddRange(options);
            _chatTimerSeconds = seconds;
            _chatTimerStarted = Time.time;
            _chatOnTimeout = onTimeout;
            _nextHeartbeat = Time.time;
        }

        /// <summary>Removes the reply options and stops any timer.</summary>
        public void ClearPhoneOptions()
        {
            _chatOptions.Clear();
            _chatTimerSeconds = 0f;
            _chatOnTimeout = null;
        }

        /// <summary>True while the phone shows reply options.</summary>
        public bool PhoneAwaitsReply => _panel == Panel.Chat && _chatOptions.Count > 0;

        /// <summary>
        /// Seconds for a timed answer: 3 + 0.05 per character of the question and all options,
        /// clamped to 6–12 (decided with Khelda, 7 Nov 2026).
        /// </summary>
        public float TimedSeconds(string questionKey, IList<string> optionKeys)
        {
            int chars = _localizer.Get(questionKey).Length;
            foreach (string key in optionKeys) chars += _localizer.Get(key).Length;
            return Mathf.Clamp(3f + 0.05f * chars, 6f, 12f);
        }

        /// <summary>Supplies the text of the F11 debug overlay.</summary>
        public void SetDebugProvider(Func<string> provider) => _debugProvider = provider;

        /// <summary>
        /// Adds a playtest jump to the Esc menu, under the restart button (for example "start Day 2"),
        /// so a playtest can begin at any part without replaying from Night 1 (Khelda, 10 Nov 2026).
        /// Picking it closes the menu, then runs <paramref name="jump"/>.
        /// </summary>
        public void AddDebugJump(string labelKey, Action jump)
        {
            if (jump != null && !string.IsNullOrEmpty(labelKey)) _debugJumps.Add((labelKey, jump));
        }

        /// <summary>Closes the open panel and returns control to the player.</summary>
        public void ClosePanel()
        {
            if (_panel == Panel.None || _panel == Panel.End) return;

            Action callback = _onClose;
            _panel = Panel.None;
            _onClose = null;
            _controller.ExitUiMode();
            callback?.Invoke();
        }

        /// <summary>Closes any panel, the end summary included (a new part starts).</summary>
        public void CloseAll()
        {
            StopMonologue();
            if (_panel == Panel.End)
            {
                _panel = Panel.None;
                _endContinue = null;
                _endContinueKey = null;
                _controller.ExitUiMode();
                return;
            }

            ClosePanel();
        }

        private void Open(Panel panel, Action onClose)
        {
            if (_panel != Panel.None && _panel != Panel.End) ClosePanel();
            if (panel != Panel.Chat) _chatModal = false;
            _panel = panel;
            _onClose = onClose;
            _controller.EnterUiMode();
        }

        private void OnEnable()
        {
            if (_controller == null) return;
            _controller.MenuRequested += OnMenuKey;
            _controller.InventoryRequested += OnInventoryKey;
        }

        private void OnDisable()
        {
            if (_controller != null)
            {
                _controller.MenuRequested -= OnMenuKey;
                _controller.InventoryRequested -= OnInventoryKey;
            }

            // A restart (F5) or leaving Play mode while the log is open must not keep the game frozen.
            if (_overlay != Overlay.None) RestoreTime();
        }

        /// <summary>Esc: log, then menu, then back to the game.</summary>
        private void OnMenuKey()
        {
            switch (_overlay)
            {
                case Overlay.None: OpenOverlay(); break;
                case Overlay.Log: _overlay = Overlay.Menu; break;
                default: CloseOverlay(); break;
            }
        }

        /// <summary>I: opens or closes the inventory, but never over another panel.</summary>
        private void OnInventoryKey()
        {
            if (_overlay != Overlay.None || _carrier == null) return;
            if (_panel == Panel.Inventory) ClosePanel();
            else if (_panel == Panel.None) ShowInventory();
        }

        private void OpenOverlay()
        {
            _overlay = Overlay.Log;
            _logScrollToEnd = true;
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (!_controller.InUiMode) _controller.EnterUiMode();
        }

        private void CloseOverlay()
        {
            if (_overlay == Overlay.None) return;
            _overlay = Overlay.None;
            RestoreTime();
            if (_panel == Panel.None) _controller.ExitUiMode();
        }

        private void RestoreTime()
        {
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            AudioListener.pause = false;
        }

        private void AddLog(LogKind kind, string speakerKey, string textKey)
        {
            if (string.IsNullOrEmpty(textKey)) return;
            if (_log.Count > 0)
            {
                LogEntry last = _log[_log.Count - 1];
                if (last.Kind == kind && last.SpeakerKey == speakerKey && last.TextKey == textKey) return;
            }

            _log.Add(new LogEntry { Kind = kind, SpeakerKey = speakerKey, TextKey = textKey });
            if (_log.Count > _logLimit) _log.RemoveAt(0);
        }

        private bool StockStampShown => !_stockAnimate || Time.time - _stockStarted >= (_stock.Count + 1) * _stockRowSeconds;

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame) _showDebug = !_showDebug;
#endif
            if (_panel == Panel.Chat && _chatOptions.Count > 0 && _chatTimerSeconds > 0f)
            {
                float elapsed = Time.time - _chatTimerStarted;
                if (elapsed >= _chatTimerSeconds)
                {
                    Action timeout = _chatOnTimeout;
                    ClearPhoneOptions();
                    timeout?.Invoke();
                }
                else Heartbeat(elapsed / _chatTimerSeconds);
            }

            if (_panel == Panel.Choices && _choicesTimerSeconds > 0f && _overlay == Overlay.None)
            {
                float elapsed = Time.time - _choicesTimerStarted;
                if (elapsed >= _choicesTimerSeconds)
                {
                    Action timeout = _choicesOnTimeout;
                    _choicesTimerSeconds = 0f;
                    _choicesOnTimeout = null;
                    ClosePanel();
                    timeout?.Invoke();
                }
                else Heartbeat(elapsed / _choicesTimerSeconds);
            }

            if (_panel == Panel.Qte && _overlay == Overlay.None)
            {
                if (!QteInLead && Time.time - _qteKeyStarted >= QteKeyLimit) FinishQte(false);
                else
                {
                    Heartbeat(0.7f);
                    if (Keyboard.current != null)
                    {
                        foreach (Key key in QteKeys)
                        {
                            if (Keyboard.current[key].wasPressedThisFrame) { QteInput(key); break; }
                        }
                    }
                }
            }

            if (_panel == Panel.Stock && !_stockFinishedRaised && StockStampShown)
            {
                _stockFinishedRaised = true;
                _stockOnFinished?.Invoke();
            }
        }

        /// <summary>One heartbeat when due; it quickens as <paramref name="urgency"/> goes from 0 to 1.</summary>
        private void Heartbeat(float urgency)
        {
            if (Time.time < _nextHeartbeat || _heartbeat == null || _heartbeatClip == null) return;
            _heartbeat.PlayOneShot(_heartbeatClip);
            _nextHeartbeat = Time.time + Mathf.Lerp(0.95f, 0.4f, Mathf.Clamp01(urgency));
        }

        private void BuildStyles()
        {
            if (_subtitleStyle != null) return;

            _subtitleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, wordWrap = true, richText = true };
            _subtitleStyle.normal.textColor = new Color(1f, 0.95f, 0.8f);
            _boxStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(16, 16, 14, 14) };
            _paperStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(28, 28, 24, 24) };
            _paperStyle.normal.textColor = new Color(0.12f, 0.12f, 0.14f);
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 8, 8), wordWrap = true };
            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            _titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 30, wordWrap = true };
            _titleStyle.normal.textColor = new Color(0.92f, 0.92f, 0.9f);
            _bubbleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, padding = new RectOffset(10, 10, 8, 8) };
            _bubbleStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
            _centerSmallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            _centerSmallStyle.normal.textColor = new Color(0.65f, 0.68f, 0.7f);
            _stockStyle = new GUIStyle(GUI.skin.label) { fontSize = 17 };
            _stockStyle.normal.textColor = new Color(0.1f, 0.12f, 0.15f);
            _stampStyle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            _objectiveStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            _objectiveStyle.normal.textColor = new Color(0.85f, 0.85f, 0.8f, 0.9f);
            _logStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true, richText = true };
            _logStyle.normal.textColor = new Color(0.93f, 0.93f, 0.92f);
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.LowerRight };
            _hintStyle.normal.textColor = new Color(0.85f, 0.85f, 0.8f, 0.75f);
            _leftSmallStyle = new GUIStyle(_centerSmallStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 14 };
            _lightSmallStyle = new GUIStyle(_smallStyle);
            _lightSmallStyle.normal.textColor = new Color(0.75f, 0.78f, 0.8f);
            _headingStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 6, 2, 2), clipping = TextClipping.Overflow };
            _headingStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);

            // Labels must not change colour under the mouse (the skin's hover colour is light).
            foreach (GUIStyle s in new[] { _subtitleStyle, _paperStyle, _smallStyle, _titleStyle, _bubbleStyle, _centerSmallStyle, _stockStyle, _objectiveStyle, _logStyle, _hintStyle, _leftSmallStyle, _lightSmallStyle, _headingStyle })
            {
                s.hover.textColor = s.normal.textColor;
            }
        }

        private void OnGUI()
        {
            if (_localizer == null || _controller == null) return;
            BuildStyles();

            float w = Screen.width;
            float h = Screen.height;

            if (_blackout > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, _blackout);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            if (_overlay != Overlay.None)
            {
                // The log and the menu cover everything; panels underneath wait, untouched.
                if (_overlay == Overlay.Log) DrawLog(w, h);
                else DrawMenu(w, h);
                return;
            }

            if (_cinematic) DrawLetterbox(w, h);

            if (_panel == Panel.None && _controller.HasControl && !_cinematic && _blackout < 0.5f)
            {
                int count = _carrier != null ? _carrier.Count : 0;
                int capacity = _carrier != null ? _carrier.Capacity : 0;
                GUI.Label(new Rect(w - 520f, h - 44f, 500f, 30f), _localizer.Format("ui.hints", count, capacity), _hintStyle);
            }

            // On the dark CCTV screen a thought must stay readable (e.g. "Don't delete it"): draw it on top.
            bool subtitlesOnTop = _panel == Panel.Cctv;
            if (!subtitlesOnTop) DrawSubtitles(w, h);

            if (!string.IsNullOrEmpty(_objectiveKey) && _panel == Panel.None && !_cinematic && _blackout < 0.5f)
            {
                var objective = new GUIContent(_localizer.Format("ui.objective", _localizer.Get(_objectiveKey)));
                float objectiveH = Mathf.Max(30f, _objectiveStyle.CalcHeight(objective, w * 0.45f));
                GUI.Label(new Rect(24f, 18f, w * 0.45f, objectiveH), objective, _objectiveStyle);
            }

            if (Time.time < _phoneUntil && !string.IsNullOrEmpty(_phoneText))
            {
                string text = _localizer.Format("ui.phone", _localizer.Get(_phoneSender)) + "\n" + _localizer.Get(_phoneText);
                var toast = new GUIContent(text);
                GUI.Box(new Rect(w - 380f, 20f, 360f, Mathf.Max(90f, _boxStyle.CalcHeight(toast, 360f))), toast, _boxStyle);
            }

            switch (_panel)
            {
                case Panel.Choices: DrawChoices(w, h); break;
                case Panel.Paper: DrawPaper(w, h); break;
                case Panel.Cctv: DrawCctv(w, h); break;
                case Panel.Chat: DrawChat(w, h); break;
                case Panel.Stock: DrawStock(w, h); break;
                case Panel.End: DrawEnd(w, h); break;
                case Panel.Inventory: DrawInventory(w, h); break;
                case Panel.Padlock: DrawPadlock(w, h); break;
                case Panel.Qte: DrawQte(w, h); break;
                case Panel.Work: DrawWork(w, h); break;
            }

            if (subtitlesOnTop) DrawSubtitles(w, h);

            float titleEnds = _titleUntil + (_titleStaysBlack ? TitleBlackGrace : 0f);
            if (Time.time < titleEnds && !string.IsNullOrEmpty(_titleKey))
            {
                float alpha = Mathf.Clamp01(_titleUntil - Time.time);
                GUI.color = new Color(0f, 0f, 0f, _titleStaysBlack ? 1f : alpha);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                if (_titleDateKey != null)
                    DrawShiftCard(w, h, Spaced(_localizer.Get(_titleKey)),
                        _titleNameKey == null ? null : _localizer.Get(_titleNameKey), _localizer.Get(_titleDateKey));
                else
                    GUI.Label(new Rect(0f, 0f, w, h), _localizer.Get(_titleKey), _titleStyle);
                GUI.color = Color.white;
            }

            if (_monoActive) DrawMonologue(w, h);

            if (_showDebug)
            {
                string text = (_debugProvider != null ? _debugProvider() + "\n" : string.Empty) +
                              (_ledger != null ? _ledger.Summary(_localizer) : string.Empty);
                GUI.Box(new Rect(10f, 10f, 420f, 420f), "DEBUG (F11)\n" + text, _boxStyle);
            }
        }

        private void DrawChoices(float w, float h)
        {
            // Heights follow the text, so a long line or a long English label is never cut.
            float panelWidth = Mathf.Min(640f, w * 0.8f);
            float buttonWidth = panelWidth - 32f;
            var title = new GUIContent(_localizer.Get(_choicesTitleKey));
            float titleHeight = _boxStyle.CalcHeight(title, panelWidth);
            var labels = new string[_choices.Count];
            var heights = new float[_choices.Count];
            float buttonsHeight = 0f;
            for (int i = 0; i < _choices.Count; i++)
            {
                labels[i] = _localizer.Has(_choices[i].label) ? _localizer.Get(_choices[i].label) : _choices[i].label;
                heights[i] = Mathf.Max(42f, _buttonStyle.CalcHeight(new GUIContent(labels[i]), buttonWidth));
                buttonsHeight += heights[i] + 8f;
            }

            bool timed = _choicesTimerSeconds > 0f;
            float height = titleHeight + buttonsHeight + 10f + (timed ? 14f : 0f);
            var rect = new Rect((w - panelWidth) * 0.5f, Mathf.Min(h * 0.45f, h - height - 50f), panelWidth, height);
            if (!timed && ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.Box(rect, title, _boxStyle);
            float y = rect.y + titleHeight;
            if (timed)
            {
                // The same thin bar as the phone: no numbers.
                float left = Mathf.Clamp01(1f - (Time.time - _choicesTimerStarted) / _choicesTimerSeconds);
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(rect.x + 16f, y, buttonWidth, 4f), Texture2D.whiteTexture);
                GUI.color = left > 0.3f ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.85f, 0.25f, 0.2f);
                GUI.DrawTexture(new Rect(rect.x + 16f, y, buttonWidth * left, 4f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                y += 14f;
            }
            for (int i = 0; i < _choices.Count; i++)
            {
                if (GUI.Button(new Rect(rect.x + 16f, y, buttonWidth, heights[i]), labels[i], _buttonStyle))
                {
                    Action action = _choices[i].action;
                    _choicesTimerSeconds = 0f;
                    _choicesOnTimeout = null;
                    ClosePanel();
                    action?.Invoke();
                    return;
                }

                y += heights[i] + 8f;
            }

            if (!timed) GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        /// <summary>Kate's padlock: digit wheels with up/down buttons and "Open".</summary>
        private void DrawPadlock(float w, float h)
        {
            float pw = 120f + _padlock.Length * 64f;
            const float ph = 300f;
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            bool wrong = Time.time < _padlockWrongUntil;
            float shake = wrong ? Mathf.Sin(Time.time * 60f) * 6f * (_padlockWrongUntil - Time.time) : 0f;
            rect.x += shake;
            GUI.color = new Color(0.55f, 0.5f, 0.38f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 10f, pw - 20f, 30f), _localizer.Get(_padlockTitleKey), _headingStyle);

            float x = rect.x + 60f;
            for (int i = 0; i < _padlock.Length; i++)
            {
                if (GUI.Button(new Rect(x, rect.y + 60f, 52f, 40f), "▲", _buttonStyle)) _padlock[i] = (_padlock[i] + 1) % 10;
                GUI.color = new Color(0.12f, 0.12f, 0.12f);
                GUI.DrawTexture(new Rect(x, rect.y + 108f, 52f, 60f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x, rect.y + 108f, 52f, 60f), _padlock[i].ToString(), _titleStyle);
                if (GUI.Button(new Rect(x, rect.y + 176f, 52f, 40f), "▼", _buttonStyle)) _padlock[i] = (_padlock[i] + 9) % 10;
                x += 64f;
            }

            if (GUI.Button(new Rect(rect.x + 60f, rect.y + 236f, pw - 120f, 44f), _localizer.Get(wrong ? "ui.padlock_wrong" : "ui.padlock_open"), _buttonStyle))
            {
                SubmitPadlock();
                return;
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        /// <summary>The quick-time event: the key to press, big, and a bar running out under it.</summary>
        private void DrawQte(float w, float h)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, h * 0.28f, w, 40f), _localizer.Get(_qteTitleKey), _titleStyle);

            if (_qteIndex >= _qteSequence.Length) return;

            // Each key pops in (bigger at the start of the lead-in) so the eye catches it.
            float pop = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - _qtePopStarted) / 0.25f));
            float size = 120f * Mathf.Lerp(_qteIndex == 0 ? 0.55f : 0.85f, 1f, pop);
            var box = new Rect(w * 0.5f - size * 0.5f, h * 0.4f + 60f - size * 0.5f, size, size);
            GUI.color = new Color(0.08f, 0.08f, 0.09f, 0.9f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            var letter = new GUIStyle(_titleStyle) { fontSize = Mathf.RoundToInt(64f * size / 120f), fontStyle = FontStyle.Bold };
            GUI.Label(box, _qteSequence[_qteIndex].ToString(), letter);
            box = new Rect(w * 0.5f - 60f, h * 0.4f, 120f, 120f);

            float left = QteInLead ? 1f : Mathf.Clamp01(1f - (Time.time - _qteKeyStarted) / QteKeyLimit);
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(new Rect(box.x, box.yMax + 12f, box.width, 5f), Texture2D.whiteTexture);
            GUI.color = left > 0.3f ? new Color(0.9f, 0.9f, 0.85f) : new Color(0.85f, 0.25f, 0.2f);
            GUI.DrawTexture(new Rect(box.x, box.yMax + 12f, box.width * left, 5f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            // Dots: how many keys are left.
            float dotsW = _qteSequence.Length * 18f;
            for (int i = 0; i < _qteSequence.Length; i++)
            {
                GUI.color = i < _qteIndex ? new Color(0.8f, 0.8f, 0.75f) : new Color(1f, 1f, 1f, 0.25f);
                GUI.DrawTexture(new Rect(w * 0.5f - dotsW * 0.5f + i * 18f + 4f, box.yMax + 30f, 10f, 10f), Texture2D.whiteTexture);
            }

            GUI.color = Color.white;
        }

        /// <summary>A monitor screen with a running task (deleting footage), its progress and buttons.</summary>
        private void DrawWork(float w, float h)
        {
            float pw = Mathf.Min(640f, w * 0.85f);
            var mono = new GUIStyle(_bubbleStyle) { fontSize = 17, padding = new RectOffset(18, 18, 16, 16) };
            mono.normal.textColor = new Color(0.75f, 0.9f, 0.78f);
            mono.hover.textColor = mono.normal.textColor;
            float textH = mono.CalcHeight(new GUIContent(_workText), pw);
            float ph = textH + (_workProgress >= 0f ? 40f : 0f) + _workChoices.Count * 50f + 20f;
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.04f, 0.06f, 0.05f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x, rect.y, pw, textH), _workText, mono);
            float y = rect.y + textH;
            if (_workProgress >= 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(rect.x + 18f, y + 10f, pw - 36f, 12f), Texture2D.whiteTexture);
                GUI.color = new Color(0.55f, 0.85f, 0.6f);
                GUI.DrawTexture(new Rect(rect.x + 18f, y + 10f, (pw - 36f) * Mathf.Clamp01(_workProgress), 12f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                y += 40f;
            }

            for (int i = 0; i < _workChoices.Count; i++)
            {
                string label = _localizer.Has(_workChoices[i].label) ? _localizer.Get(_workChoices[i].label) : _workChoices[i].label;
                if (GUI.Button(new Rect(rect.x + 18f, y + i * 50f, pw - 36f, 42f), label, _buttonStyle))
                {
                    Action action = _workChoices[i].action;
                    _workChoices.Clear();
                    action?.Invoke();
                    return;
                }
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        /// <summary>
        /// Film-style subtitles: every line still on screen stays, Bauica's above the other
        /// speaker's. Her own lines carry no name (cinematic); her thoughts are in italics;
        /// everyone else is named. A dark band keeps them readable over bright signs in the world.
        /// </summary>
        private void DrawSubtitles(float w, float h)
        {
            _subtitles.RemoveAll(s => Time.time >= s.Until);
            if (_subtitles.Count == 0) return;

            _subtitleOrder.Clear();
            _subtitleOrder.AddRange(_subtitles);
            _subtitleOrder.Sort((a, b) =>
            {
                int byVoice = SubtitleRank(a.SpeakerKey).CompareTo(SubtitleRank(b.SpeakerKey));
                return byVoice != 0 ? byVoice : a.Since.CompareTo(b.Since);
            });

            float width = w * 0.7f;
            float y = _cinematic ? h * 0.975f : h * 0.87f;
            for (int i = _subtitleOrder.Count - 1; i >= 0; i--)
            {
                var content = new GUIContent(SubtitleText(_subtitleOrder[i]));
                float lineHeight = _subtitleStyle.CalcHeight(content, width);
                float bandWidth = Mathf.Min(width, _subtitleStyle.CalcSize(content).x + 28f);
                y -= lineHeight + 6f;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(w * 0.5f - bandWidth * 0.5f, y - 2f, bandWidth, lineHeight + 4f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(w * 0.5f - width * 0.5f, y, width, lineHeight), content, _subtitleStyle);
            }
        }

        private int SubtitleRank(string speakerKey)
        {
            if (string.IsNullOrEmpty(speakerKey)) return 0;
            if (speakerKey == _protagonistThought) return 1;
            return speakerKey == _protagonistSpeaker ? 2 : 3;
        }

        private string SubtitleText(Subtitle s)
        {
            string text = _localizer.Get(s.LineKey);
            if (string.IsNullOrEmpty(s.SpeakerKey)) return "<i><color=#c8c8c8>" + text + "</color></i>";
            if (s.SpeakerKey == _protagonistThought) return "<i><color=#b8c8d0>" + text + "</color></i>";
            if (s.SpeakerKey == _protagonistSpeaker) return "<color=#ffffff>" + text + "</color>";
            return "<color=#f2d9a6>" + _localizer.Get(s.SpeakerKey) + ":</color> " + text;
        }

        private void DrawPaper(float w, float h)
        {
            const float paperWidth = 500f;
            float textHeight = Mathf.Clamp(_paperStyle.CalcHeight(new GUIContent(_paperText), paperWidth) + 12f, 140f, 560f);

            // Buttons grow with their text, so a long writing choice is never cut.
            var buttonHeights = new float[_paperChoices.Count];
            float extra = _paperChoices.Count > 0 ? 12f : 0f;
            for (int i = 0; i < _paperChoices.Count; i++)
            {
                buttonHeights[i] = Mathf.Max(40f, _buttonStyle.CalcHeight(new GUIContent(_paperChoices[i].label), paperWidth - 48f));
                extra += buttonHeights[i] + 8f;
            }
            var rect = new Rect(w * 0.5f - paperWidth * 0.5f, h * 0.5f - (textHeight + extra) * 0.5f, paperWidth, textHeight + extra);
            if (ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.96f, 0.94f, 0.88f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x, rect.y, rect.width, textHeight), _paperText, _paperStyle);

            float by = rect.y + textHeight;
            for (int i = 0; i < _paperChoices.Count; i++)
            {
                var buttonRect = new Rect(rect.x + 24f, by, rect.width - 48f, buttonHeights[i]);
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

        private void DrawCctv(float w, float h)
        {
            float feedW = Mathf.Min(560f, w * 0.42f);
            float feedH = feedW * 0.75f;
            var rect = new Rect(w * 0.5f - feedW - 15f, h * 0.5f - feedH * 0.5f, feedW * 2f + 30f, feedH + 50f);
            var tabs = new Rect(rect.x, rect.y - 48f, rect.width, 38f);
            var whole = new Rect(rect.x, tabs.y, rect.width, rect.yMax - tabs.y);

            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;

            if (_cctvConfirm)
            {
                // The list stays visible, greyed and not clickable, under the recorder's question.
                if (_cctvRec != null)
                {
                    GUI.enabled = false;
                    DrawCctvRecordings(rect);
                    GUI.enabled = true;
                    GUI.color = new Color(0f, 0f, 0f, 0.55f);
                    GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }

                DrawCctvConfirm(w, h);
                return;
            }

            if (ClickedOutside(whole)) { ClosePanel(); return; }

            if (_cctvRec != null)
            {
                // Tabs like the recorder's own menu: the player learns on Night 1 that RECORDINGS exists.
                if (CctvTab(new Rect(tabs.x, tabs.y, 170f, 36f), "ui.cctv.tab_live", !_cctvRecTab)) { _cctvRecTab = false; }
                if (CctvTab(new Rect(tabs.x + 180f, tabs.y, 170f, 36f), "ui.cctv.tab_rec", _cctvRecTab)) { _cctvRecTab = true; }
            }

            if (_cctvRecTab && _cctvRec != null) DrawCctvRecordings(rect);
            else
            {
                if (_cctvA != null) GUI.DrawTexture(new Rect(rect.x, rect.y + 30f, feedW, feedH), _cctvA, ScaleMode.StretchToFill);
                if (_cctvB != null) GUI.DrawTexture(new Rect(rect.x + feedW + 30f, rect.y + 30f, feedW, feedH), _cctvB, ScaleMode.StretchToFill);
                GUI.Label(new Rect(rect.x, rect.y, feedW, 26f), "CAM 01  ● REC", _smallStyle);
                GUI.Label(new Rect(rect.x + feedW + 30f, rect.y, feedW, 26f), "CAM 02  ● REC", _smallStyle);
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        private bool CctvTab(Rect r, string labelKey, bool selected)
        {
            GUI.color = selected ? new Color(0.55f, 0.85f, 0.6f) : new Color(0.7f, 0.7f, 0.7f);
            bool clicked = GUI.Button(r, _localizer.Get(labelKey), _buttonStyle);
            GUI.color = Color.white;
            return clicked;
        }

        /// <summary>The recorder's footage: tick clips, click one to see what it shows, delete the ticked ones.</summary>
        private void DrawCctvRecordings(Rect rect)
        {
            var mono = new GUIStyle(_bubbleStyle) { fontSize = 16 };
            mono.normal.textColor = new Color(0.75f, 0.9f, 0.78f);
            var row = new GUIStyle(_buttonStyle) { fontSize = 16 };

            GUI.color = new Color(0.04f, 0.06f, 0.05f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;

            float pad = 16f;
            float listW = rect.width * 0.56f;
            float sideX = rect.x + listW + pad;
            float sideW = rect.xMax - sideX - pad;
            GUI.Label(new Rect(rect.x + pad, rect.y + 8f, listW, 26f), _localizer.Get("cctv.del.title"), mono);

            float y = rect.y + 42f;
            bool busy = _cctvRec.Busy;
            for (int i = 0; i < _cctvRec.Clips.Count; i++)
            {
                CctvRecordings.Clip clip = _cctvRec.Clips[i];
                string label = clip.Deleted
                    ? "[–]  " + _localizer.Get(clip.LabelKey) + "  " + _localizer.Get("ui.cctv.deleted")
                    : (clip.Ticked ? "[x]  " : "[  ]  ") + _localizer.Get(clip.LabelKey);
                GUI.enabled = !clip.Deleted && !busy;
                GUI.color = i == _cctvPreview ? new Color(0.75f, 0.95f, 0.8f) : Color.white;
                if (GUI.Button(new Rect(rect.x + pad, y, listW - pad, 38f), label, row))
                {
                    clip.Ticked = !clip.Ticked;
                    _cctvPreview = i;
                }

                GUI.color = Color.white;
                GUI.enabled = true;
                y += 44f;
            }

            // The terrace feed stays live in the corner, even while deleting.
            float liveH = Mathf.Min(sideW * 0.75f, rect.height * 0.45f);
            float liveW = liveH / 0.75f;
            var live = new Rect(rect.xMax - pad - liveW, rect.y + 34f, liveW, liveH);
            GUI.Label(new Rect(live.x, rect.y + 8f, liveW, 24f), _localizer.Get("ui.cctv.live_corner"), mono);
            if (_cctvB != null) GUI.DrawTexture(live, _cctvB, ScaleMode.StretchToFill);

            string preview = _cctvPreview >= 0 && _cctvPreview < _cctvRec.Clips.Count
                ? (_cctvRec.Clips[_cctvPreview].Deleted ? _localizer.Get("ui.cctv.deleted") : _localizer.Get(_cctvRec.Clips[_cctvPreview].PreviewKey))
                : _localizer.Get("ui.cctv.pick_preview");
            GUI.Label(new Rect(live.x, live.yMax + 10f, liveW, rect.yMax - live.yMax - 20f), preview, mono);

            float bottom = rect.yMax - 56f;
            if (busy)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(rect.x + pad, bottom + 6f, listW - pad, 12f), Texture2D.whiteTexture);
                GUI.color = new Color(0.55f, 0.85f, 0.6f);
                GUI.DrawTexture(new Rect(rect.x + pad, bottom + 6f, (listW - pad) * Mathf.Clamp01(_cctvRec.Progress), 12f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            else
            {
                GUI.enabled = TickedClips().Count > 0;
                if (GUI.Button(new Rect(rect.x + pad, bottom, 280f, 42f), _localizer.Get("ui.cctv.delete"), _buttonStyle)) PressDelete();
                GUI.enabled = true;
            }

            if (!string.IsNullOrEmpty(_cctvRec.StatusKey))
            {
                float sx = busy ? rect.x + pad : rect.x + pad + 296f;
                GUI.Label(new Rect(sx, busy ? bottom + 20f : bottom, rect.xMax - sx - pad, 50f), _localizer.Get(_cctvRec.StatusKey), mono);
            }
        }

        /// <summary>The recorder's own "are you sure?" before files are gone for good.</summary>
        private void DrawCctvConfirm(float w, float h)
        {
            var mono = new GUIStyle(_bubbleStyle) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            mono.normal.textColor = new Color(0.75f, 0.9f, 0.78f);
            var box = new Rect(w * 0.5f - 250f, h * 0.5f - 95f, 500f, 190f);
            if (ClickedOutside(box)) { _cctvConfirm = false; return; }

            GUI.color = new Color(0.04f, 0.06f, 0.05f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(box.x + 16f, box.y + 12f, box.width - 32f, 100f), _localizer.Format("ui.cctv.confirm", TickedClips().Count), mono);
            if (GUI.Button(new Rect(box.x + 24f, box.yMax - 62f, 210f, 44f), _localizer.Get("ui.cctv.confirm_no"), _buttonStyle)) _cctvConfirm = false;
            if (GUI.Button(new Rect(box.xMax - 234f, box.yMax - 62f, 210f, 44f), _localizer.Get("ui.cctv.confirm_yes"), _buttonStyle)) ConfirmDelete();
        }

        private void DrawChat(float w, float h)
        {
            float pw = 400f;
            float ph = Mathf.Min(680f, h * 0.9f);
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (!_chatModal && ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, _chatModal ? 0.9f : 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.07f, 0.09f, 0.1f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.12f, 0.2f, 0.18f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 48f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, 32f), _localizer.Get(_chatSenderKey), _headingStyle);

            // Bottom area: the Night 1 reply button, or Night 2's reply options with their time bar.
            float buttonW = rect.width - 28f;
            float bottom = 0f;
            var optionLabels = new string[_chatOptions.Count];
            var optionHeights = new float[_chatOptions.Count];
            for (int i = 0; i < _chatOptions.Count; i++)
            {
                optionLabels[i] = _localizer.Has(_chatOptions[i].label) ? _localizer.Get(_chatOptions[i].label) : _chatOptions[i].label;
                optionHeights[i] = Mathf.Max(40f, _buttonStyle.CalcHeight(new GUIContent(optionLabels[i]), buttonW));
                bottom += optionHeights[i] + 6f;
            }

            bool timed = _chatOptions.Count > 0 && _chatTimerSeconds > 0f;
            if (timed) bottom += 14f;
            if (!string.IsNullOrEmpty(_chatReplyKey)) bottom = 56f;
            bottom += 10f;

            // Messages, scrolled so the newest is always visible.
            var area = new Rect(rect.x, rect.y + 52f, rect.width, rect.height - 52f - bottom);
            float maxBubble = rect.width * 0.72f;
            float total = 8f;
            string lastDay = null;
            foreach (ChatLine line in _chat)
            {
                if (!string.IsNullOrEmpty(line.DayKey) && line.DayKey != lastDay) { lastDay = line.DayKey; total += 26f; }
                total += _bubbleStyle.CalcHeight(new GUIContent(_localizer.Get(line.TextKey)), maxBubble) + 8f;
            }

            if (_chatTyping) total += 40f;
            GUI.BeginGroup(area);
            float y = Mathf.Min(8f, area.height - total);
            lastDay = null;
            foreach (ChatLine line in _chat)
            {
                if (!string.IsNullOrEmpty(line.DayKey) && line.DayKey != lastDay)
                {
                    lastDay = line.DayKey;
                    GUI.Label(new Rect(0f, y, rect.width, 22f), _localizer.Get(line.DayKey), _centerSmallStyle);
                    y += 26f;
                }

                var content = new GUIContent(_localizer.Get(line.TextKey));
                float bubbleH = _bubbleStyle.CalcHeight(content, maxBubble);
                float bubbleW = Mathf.Min(maxBubble, _bubbleStyle.CalcSize(content).x + 4f);
                float x = line.FromBauica ? rect.width - 14f - bubbleW : 14f;
                GUI.color = line.FromBauica ? new Color(0.13f, 0.33f, 0.25f) : new Color(0.2f, 0.22f, 0.24f);
                GUI.DrawTexture(new Rect(x, y, bubbleW, bubbleH), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x, y, bubbleW, bubbleH), content, _bubbleStyle);
                y += bubbleH + 8f;
            }

            if (_chatTyping)
            {
                var typing = new GUIContent(_localizer.Get("ui.typing"));
                float tw = _bubbleStyle.CalcSize(typing).x + 4f;
                GUI.color = new Color(0.2f, 0.22f, 0.24f);
                GUI.DrawTexture(new Rect(14f, y, tw, 32f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(14f, y, tw, 32f), typing, _bubbleStyle);
            }

            GUI.EndGroup();

            if (!string.IsNullOrEmpty(_chatReplyKey))
            {
                var buttonRect = new Rect(rect.x + 14f, rect.yMax - 56f, buttonW, 42f);
                if (GUI.Button(buttonRect, _localizer.Format("ui.reply", _localizer.Get(_chatReplyKey)), _buttonStyle))
                {
                    AddLog(LogKind.MessageOut, _chatSenderKey, _chatReplyKey);
                    Action action = _chatOnReply;
                    _chatReplyKey = null;
                    _chatOnReply = null;
                    ClosePanel();
                    action?.Invoke();
                    return;
                }
            }
            else if (_chatOptions.Count > 0)
            {
                float oy = rect.yMax - bottom + 4f;
                if (timed)
                {
                    // A thin bar, no numbers: the only meter in the game (owner tests only).
                    float left = Mathf.Clamp01(1f - (Time.time - _chatTimerStarted) / _chatTimerSeconds);
                    GUI.color = new Color(1f, 1f, 1f, 0.15f);
                    GUI.DrawTexture(new Rect(rect.x + 14f, oy, buttonW, 4f), Texture2D.whiteTexture);
                    GUI.color = left > 0.3f ? new Color(0.85f, 0.85f, 0.8f) : new Color(0.85f, 0.25f, 0.2f);
                    GUI.DrawTexture(new Rect(rect.x + 14f, oy, buttonW * left, 4f), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    oy += 14f;
                }

                for (int i = 0; i < _chatOptions.Count; i++)
                {
                    if (GUI.Button(new Rect(rect.x + 14f, oy, buttonW, optionHeights[i]), optionLabels[i], _buttonStyle))
                    {
                        Action action = _chatOptions[i].action;
                        ClearPhoneOptions();
                        action?.Invoke();
                        return;
                    }

                    oy += optionHeights[i] + 6f;
                }
            }

            if (!_chatModal) GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        /// <summary>Cutscene black bars, with the hold-to-skip hint in the lower one.</summary>
        private void DrawLetterbox(float w, float h)
        {
            float bar = h * 0.11f;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, w, bar), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0f, h - bar, w, bar), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (_skipProgress < 0f) return;

            var hint = new GUIContent(_localizer.Get("ui.skip_hold"));
            GUI.Label(new Rect(w - 330f, h - 30f, 310f, 24f), hint, _hintStyle);
            if (_skipProgress > 0f)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.7f);
                GUI.DrawTexture(new Rect(w - 220f, h - 8f, 200f * Mathf.Clamp01(_skipProgress), 3f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }

        private void DrawStock(float w, float h)
        {
            float pw = Mathf.Min(720f, w * 0.85f);
            float ph = 150f + _stock.Count * 34f + 90f;
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.86f, 0.89f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.16f, 0.32f, 0.42f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 40f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var header = new GUIStyle(_stockStyle);
            header.normal.textColor = Color.white;
            header.hover.textColor = Color.white;
            GUI.Label(new Rect(rect.x + 14f, rect.y + 9f, rect.width - 28f, 26f), _localizer.Get("stock.window_title"), header);

            float c0 = rect.x + 20f;
            float c1 = rect.x + pw * 0.46f;
            float c2 = rect.x + pw * 0.61f;
            float c3 = rect.x + pw * 0.76f;
            float c4 = rect.x + pw * 0.9f;
            float y = rect.y + 56f;
            GUI.Label(new Rect(c0, y, pw * 0.4f, 26f), _localizer.Get("stock.col.item"), _stockStyle);
            GUI.Label(new Rect(c1, y, 120f, 26f), _localizer.Get("stock.col.recorded"), _stockStyle);
            GUI.Label(new Rect(c2, y, 120f, 26f), _localizer.Get("stock.col.card"), _stockStyle);
            GUI.Label(new Rect(c3, y, 120f, 26f), _localizer.Get("stock.col.physical"), _stockStyle);
            y += 36f;

            int visible = _stockAnimate ? Mathf.Min(_stock.Count, Mathf.FloorToInt((Time.time - _stockStarted) / _stockRowSeconds)) : _stock.Count;
            bool allMatch = true;
            for (int i = 0; i < _stock.Count; i++)
            {
                if (!_stock[i].Matches) allMatch = false;
                if (i >= visible) continue;

                StockLine line = _stock[i];
                var style = new GUIStyle(_stockStyle);
                style.normal.textColor = line.Matches ? _stockStyle.normal.textColor : new Color(0.75f, 0.08f, 0.08f);
                style.hover.textColor = style.normal.textColor;
                GUI.Label(new Rect(c0, y, pw * 0.42f, 26f), line.Name, style);
                GUI.Label(new Rect(c1, y, 120f, 26f), line.Recorded.ToString(), style);
                GUI.Label(new Rect(c2, y, 120f, 26f), line.Card.ToString(), style);
                GUI.Label(new Rect(c3, y, 120f, 26f), line.Physical.ToString(), style);
                GUI.Label(new Rect(c4, y, 60f, 26f), line.Matches ? "✓" : "✗", style);
                y += 34f;
            }

            if (StockStampShown)
            {
                // One line, sized to the text: "STOCK MATCHES" wrapped and was clipped in a fixed 320 px box.
                _stampStyle.normal.textColor = allMatch ? new Color(0.1f, 0.5f, 0.2f) : new Color(0.75f, 0.08f, 0.08f);
                _stampStyle.hover.textColor = _stampStyle.normal.textColor;
                var stamp = new GUIContent(_localizer.Get(allMatch ? "stock.stamp.ok" : "stock.stamp.mismatch"));
                Vector2 size = _stampStyle.CalcSize(stamp);
                float stampW = Mathf.Min(pw - 40f, size.x + 32f);
                var stampRect = new Rect(rect.x + pw * 0.5f - stampW * 0.5f, rect.yMax - 86f, stampW, size.y + 12f);
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(-6f, stampRect.center);
                GUI.Label(stampRect, stamp, _stampStyle);
                GUI.matrix = m;
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("ui.click_outside_back"), _subtitleStyle);
        }

        private void DrawEnd(float w, float h)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            float pw = Mathf.Min(660f, w * 0.9f);
            var content = new GUIContent(_endText);
            float buttonH = string.IsNullOrEmpty(_endContinueKey) ? 0f : 56f;
            float ph = Mathf.Min(h - 40f - buttonH, _boxStyle.CalcHeight(content, pw) + 8f);
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - (ph + buttonH) * 0.5f, pw, ph);
            GUI.color = new Color(0.08f, 0.09f, 0.1f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Box(rect, content, _boxStyle);

            if (buttonH > 0f && GUI.Button(new Rect(rect.x, rect.yMax + 12f, pw, 44f), _localizer.Get(_endContinueKey), _buttonStyle))
            {
                Action next = _endContinue;
                _endContinue = null;
                _endContinueKey = null;
                _panel = Panel.None;
                _controller.ExitUiMode();
                next?.Invoke();
            }
        }

        private void DrawInventory(float w, float h)
        {
            int capacity = _carrier != null ? _carrier.Capacity : 0;
            int count = _carrier != null ? _carrier.Count : 0;
            const float rowH = 62f;
            float pw = Mathf.Min(540f, w * 0.85f);
            float ph = 56f + capacity * (rowH + 8f) + 56f;
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { ClosePanel(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.09f, 0.1f, 0.11f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, pw - 32f, 32f), _localizer.Format("inv.title", count, capacity), _headingStyle);

            float y = rect.y + 56f;
            for (int i = 0; i < capacity; i++)
            {
                var row = new Rect(rect.x + 16f, y, pw - 32f, rowH);
                GUI.color = i < count ? new Color(0.17f, 0.2f, 0.21f) : new Color(0.12f, 0.13f, 0.14f);
                GUI.DrawTexture(row, Texture2D.whiteTexture);
                GUI.color = Color.white;
                if (i < count)
                {
                    ItemCarrier.Entry entry = _carrier.Items[i];
                    GUI.Label(new Rect(row.x + 6f, row.y + 4f, row.width - 12f, 30f), _localizer.Get(entry.Item.NameKey), _headingStyle);
                    if (entry.Source != null && !string.IsNullOrEmpty(entry.Source.PlaceKey))
                    {
                        string place = _localizer.Format("inv.from", _localizer.Get(entry.Source.PlaceKey));
                        GUI.Label(new Rect(row.x + 12f, row.y + 34f, row.width - 18f, 24f), place, _leftSmallStyle);
                    }
                }
                else
                {
                    GUI.Label(row, _localizer.Get("inv.empty_slot"), _centerSmallStyle);
                }

                y += rowH + 8f;
            }

            GUI.Label(new Rect(rect.x + 18f, y + 2f, pw - 36f, 48f), _localizer.Get("inv.how_back"), _lightSmallStyle);
            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("inv.close"), _subtitleStyle);
        }

        private void DrawLog(float w, float h)
        {
            float pw = Mathf.Min(760f, w * 0.88f);
            float ph = Mathf.Min(h * 0.84f, 700f);
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { CloseOverlay(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.07f, 0.08f, 0.09f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, pw - 32f, 32f), _localizer.Get("log.title"), _headingStyle);

            var view = new Rect(rect.x + 18f, rect.y + 54f, pw - 36f, ph - 54f - 60f);
            float innerW = view.width - 22f;
            var lines = new string[_log.Count];
            var heights = new float[_log.Count];
            float total = 0f;
            for (int i = 0; i < _log.Count; i++)
            {
                lines[i] = LogLine(_log[i]);
                heights[i] = _logStyle.CalcHeight(new GUIContent(lines[i]), innerW) + 6f;
                total += heights[i];
            }

            if (_log.Count == 0) GUI.Label(view, _localizer.Get("log.empty"), _centerSmallStyle);

            if (_logScrollToEnd)
            {
                _logScroll.y = Mathf.Max(0f, total - view.height);
                _logScrollToEnd = false;
            }

            _logScroll = GUI.BeginScrollView(view, _logScroll, new Rect(0f, 0f, innerW, Mathf.Max(total, view.height)));
            float y = 0f;
            for (int i = 0; i < lines.Length; i++)
            {
                GUI.Label(new Rect(0f, y, innerW, heights[i]), lines[i], _logStyle);
                y += heights[i];
            }

            GUI.EndScrollView();
            GUI.Label(new Rect(rect.x + 18f, rect.yMax - 48f, pw - 36f, 40f), _localizer.Get("log.footer"), _centerSmallStyle);
        }

        private string LogLine(LogEntry e)
        {
            string text = _localizer.Get(e.TextKey);
            switch (e.Kind)
            {
                case LogKind.Thought:
                    return "<color=#9aa4aa><i>" + _localizer.Get(e.SpeakerKey) + ": " + text + "</i></color>";
                case LogKind.Narration:
                    return "<color=#8f8f8f><i>" + text + "</i></color>";
                case LogKind.MessageIn:
                    return "<color=#7fc4a8>" + _localizer.Format("log.message_from", _localizer.Get(e.SpeakerKey)) + "</color> " + text;
                case LogKind.MessageOut:
                    return "<color=#b6dfa0>" + _localizer.Format("log.message_to", _localizer.Get(e.SpeakerKey)) + "</color> " + text;
                case LogKind.Task:
                    return "<color=#d8c27a>" + _localizer.Format("ui.objective", text) + "</color>";
                default:
                    string color = e.SpeakerKey == "speaker.bauica" ? "#b6dfa0" : "#f2d9a6";
                    return "<color=" + color + "><b>" + _localizer.Get(e.SpeakerKey) + ":</b></color> " + text;
            }
        }

        private void DrawMenu(float w, float h)
        {
            var buttons = new List<(string key, Action action)>
            {
                ("menu.resume", CloseOverlay),
                ("menu.log", () => { _overlay = Overlay.Log; _logScrollToEnd = true; }),
                ("menu.restart", Restart),
            };
            foreach ((string key, Action action) jump in _debugJumps)
            {
                buttons.Add((jump.key, () => { CloseOverlay(); jump.action(); }));
            }
#if UNITY_EDITOR
            buttons.Add(("menu.editor_pause", () => UnityEditor.EditorApplication.isPaused = true));
            buttons.Add(("menu.editor_stop", () => { RestoreTime(); UnityEditor.EditorApplication.isPlaying = false; }));
#elif !UNITY_WEBGL
            buttons.Add(("menu.quit", Application.Quit));
#endif
            float pw = Mathf.Min(460f, w * 0.85f);
            // Rows shrink on a short screen so every button still fits.
            float row = Mathf.Clamp((h * 0.9f - 116f) / buttons.Count, 34f, 52f);
            float ph = 96f + buttons.Count * row + 20f;
            var rect = new Rect(w * 0.5f - pw * 0.5f, h * 0.5f - ph * 0.5f, pw, ph);
            if (ClickedOutside(rect)) { CloseOverlay(); return; }

            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
            GUI.color = new Color(0.08f, 0.09f, 0.1f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 16f, rect.y + 12f, pw - 32f, 32f), _localizer.Get("menu.title"), _headingStyle);
            GUI.Label(new Rect(rect.x + 18f, rect.y + 46f, pw - 36f, 26f), _localizer.Get("menu.paused"), _leftSmallStyle);

            for (int i = 0; i < buttons.Count; i++)
            {
                var buttonRect = new Rect(rect.x + 16f, rect.y + 86f + i * row, pw - 32f, row - 8f);
                if (GUI.Button(buttonRect, _localizer.Get(buttons[i].key), _buttonStyle))
                {
                    buttons[i].action?.Invoke();
                    return;
                }
            }

            GUI.Label(new Rect(0f, h - 40f, w, 30f), _localizer.Get("menu.footer"), _subtitleStyle);
        }

        private void Restart()
        {
            RestoreTime();
            _overlay = Overlay.None;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private static bool ClickedOutside(Rect rect)
        {
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && !rect.Contains(e.mousePosition))
            {
                e.Use();
                return true;
            }

            return false;
        }
    }
}
