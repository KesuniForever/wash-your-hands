using System;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.UI;

namespace WashYourHands.World
{
    /// <summary>
    /// Bauica's phone on the office desk. Holds the night's WhatsApp conversations (the
    /// pickup customer, the supplier, the owner). When one comes in, the phone buzzes and
    /// becomes clickable; clicking opens that chat with its history, and Bauica answers with a
    /// reply. A reply can be held back until the player has done what the message asks
    /// (e.g. check the CCTV). Concept document, "Menit pertama" and Night 1.
    /// </summary>
    public sealed class DeskPhone : MonoBehaviour, IInteractable
    {
        /// <summary>One chat thread.</summary>
        [Serializable]
        public sealed class Conversation
        {
            /// <summary>Contact name shown in the chat header (localization key).</summary>
            public string SenderKey;

            /// <summary>Messages before Bauica's reply, oldest first.</summary>
            public ChatLine[] Lines = new ChatLine[0];

            /// <summary>Bauica's reply (localization key).</summary>
            public string ReplyKey;

            /// <summary>Day label for the reply.</summary>
            public string ReplyDayKey = "chat.day.today";

            /// <summary>
            /// The phone's clock while this thread is open, e.g. "21:32" (design/ux/ui-theme-refresh.md §5.3).
            /// Bauica's reply and any later message without its own time show this time too.
            /// </summary>
            public string Clock;
        }

        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private Conversation[] _conversations = new Conversation[0];

        private Collider[] _colliders;
        private int _active = -1;
        private bool[] _replied;
        private bool[] _replyOpen;
        private bool[] _opened;
        private List<ChatLine>[] _after;

        /// <summary>Raised when Bauica sends a reply, with the conversation index.</summary>
        public event Action<int> ReplySent;

        /// <inheritdoc />
        public string PromptKey => "prompt.phone";

        private void Awake()
        {
            _colliders = GetComponentsInChildren<Collider>();
            _replied = new bool[_conversations.Length];
            _replyOpen = new bool[_conversations.Length];
            _opened = new bool[_conversations.Length];
            _after = new List<ChatLine>[_conversations.Length];
            for (int i = 0; i < _after.Length; i++) _after[i] = new List<ChatLine>();
            SetClickable(false);
        }

        /// <summary>True once Bauica has answered conversation <paramref name="index"/>.</summary>
        public bool HasReplied(int index) => _replied[index];

        /// <summary>True once Bauica has opened conversation <paramref name="index"/> on the phone.</summary>
        public bool HasOpened(int index) => _opened[index];

        /// <summary>
        /// A message from conversation <paramref name="index"/> arrives: buzz, toast, and the phone
        /// opens on that chat. With <paramref name="replyOpen"/> false, the reply waits for <see cref="OpenReply"/>.
        /// </summary>
        public void Ring(int index, bool replyOpen = true)
        {
            _active = index;
            _replyOpen[index] = replyOpen;
            SetClickable(true);
            Conversation c = _conversations[index];
            if (c.Lines.Length > 0) _ui.Phone(c.SenderKey, c.Lines[c.Lines.Length - 1].TextKey);
        }

        /// <summary>Allows Bauica to answer conversation <paramref name="index"/>.</summary>
        public void OpenReply(int index) => _replyOpen[index] = true;

        /// <summary>A further message arrives in conversation <paramref name="index"/> after the reply.</summary>
        public void Receive(int index, ChatLine line)
        {
            if (string.IsNullOrEmpty(line.Time)) line.Time = _conversations[index].Clock;
            _after[index].Add(line);
            _active = index;
            _ui.Phone(_conversations[index].SenderKey, line.TextKey);
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_active < 0) return;

            int index = _active;
            _opened[index] = true;
            Conversation c = _conversations[index];
            var lines = new List<ChatLine>(c.Lines);
            if (_replied[index]) lines.Add(new ChatLine { DayKey = c.ReplyDayKey, FromBauica = true, TextKey = c.ReplyKey, Time = c.Clock });
            lines.AddRange(_after[index]);

            bool canReply = !_replied[index] && _replyOpen[index];
            _ui.SetPhoneClock(c.Clock);
            _ui.ShowChat(c.SenderKey, lines, canReply ? c.ReplyKey : null, () =>
            {
                _replied[index] = true;
                ReplySent?.Invoke(index);
            });
        }

        private void SetClickable(bool on)
        {
            foreach (Collider col in _colliders) col.enabled = on;
        }
    }
}
