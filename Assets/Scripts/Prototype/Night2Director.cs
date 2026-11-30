using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using WashYourHands.Localization;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.UI;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// Night 2 (concept document, "Alur babak"): Bauica is off. Black screen, her inner voice,
    /// and the phone. She tells the customer not to come; the supplier checks in; the owner
    /// tests her with timed questions (concept document, "Kecurigaan owner", triggers 2–4):
    /// who came looking for her, then the 5× complaint and the morphine mismatch only if Night 1
    /// and Day 2 produced them. Nervous = the answer contradicts what the owner already knows,
    /// or time runs out (she stammers). Past midnight the customer writes that her friend has
    /// died. Ends on a summary of the owner's suspicion and what it means for the last night.
    /// Throwaway sequencing.
    /// </summary>
    public sealed partial class Night2Director : MonoBehaviour
    {
        [SerializeField] private Localizer _localizer;
        [SerializeField] private PrototypeUI _ui;
        [SerializeField] private NightLedger _ledger;
        [SerializeField] private FirstPersonController _player;
        [SerializeField] private LastNightDirector _lastNight;

        [Header("Pacing")]
        [SerializeField, Min(0f)] private float _titleSeconds = 3.5f;
        [SerializeField, Min(0f)] private float _typingSeconds = 1.6f;
        [SerializeField, Min(0f)] private float _readPause = 1.6f;

        private string _beat = "-";

        /// <summary>The current beat, for tests.</summary>
        public string Beat => _beat;

        /// <summary>Starts Night 2 (from the end of Day 2, or the F7 shortcut).</summary>
        public void Begin()
        {
            StopAllCoroutines();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            _beat = "black";
            _player.BeginScripted();
            _ui.CloseAll();
            _ui.SetCinematic(false);
            _ui.SetProtagonist("speaker.bauica", "speaker.bauica_thought");
            _ui.SetObjective(null);
            _ui.SetBlackout(1f);
            _ui.ShowTitleCard("title.card.day_off", "title.card.bauica", "title.date.tue_night", _titleSeconds);
            yield return new WaitForSeconds(_titleSeconds);
            yield return _ui.SayLines(new[] { ("speaker.bauica_thought", "thought.n2.1"), ("speaker.bauica_thought", "thought.n2.2") });

            // 1. The customer has been writing since the afternoon.
            _beat = "customer chat";
            // Phone times (design/ux/ui-theme-refresh.md §5.3): Tuesday 10 March, Bauica's night off at home.
            // Hannah has written since around noon ("tadi siang"): 13:20, 18:05 and 21:12; Bauica picks the phone up at 21:18.
            _ui.SetPhoneClock("21:18");
            _ui.ShowPhone("speaker.pickup_customer", new[] { Theirs("chat.n2.p1", "13:20"), Theirs("chat.n2.p2", "18:05"), Theirs("chat.n2.p3", "21:12") });
            yield return Reply("chat.n2.reply_off");
            yield return Incoming("chat.n2.p4");
            yield return new WaitForSeconds(_readPause);

            // 2. The supplier.
            _beat = "supplier chat";
            _ui.SetPhoneClock("21:20"); // the supplier wrote at 20:30
            _ui.ShowPhone("speaker.supplier", new[] { Theirs("chat.n2.s1", "20:30") });
            yield return Reply("chat.n2.s_reply");
            yield return Incoming("chat.n2.s2");
            yield return new WaitForSeconds(_readPause);

            // 3. The owner tests her. Each question gives the facts he holds; the convincing
            //    answer is the one that does not contradict them.
            _beat = "owner chat";
            _ui.SetPhoneClock("21:24"); // Gerald writes now
            _ui.ShowPhone("speaker.owner", null);
            yield return Incoming("chat.n2.o1");
            yield return Test("chat.n2.o1", new[] { ("chat.n2.o1.a", false), ("chat.n2.o1.b", true), ("chat.n2.o1.c", false) },
                "chat.n2.o1.ok", "chat.n2.o1.cold", "reason.n2_who_nervous");

            if (_ledger.MarkupCharged)
            {
                yield return new WaitForSeconds(_readPause);
                yield return Incoming("chat.n2.o2");
                CountOnce(Day2Director.ComplaintReason);
                yield return Test("chat.n2.o2", new[] { ("chat.n2.o2.a", false), ("chat.n2.o2.b", true), ("chat.n2.o2.c", false) },
                    "chat.n2.o2.ok", "chat.n2.o2.cold", "reason.n2_markup_nervous");
            }

            if (_ledger.Stock.MismatchOpen)
            {
                yield return new WaitForSeconds(_readPause);
                yield return Incoming("chat.n2.o3");
                CountOnce(Day2Director.MismatchReason);
                yield return Test("chat.n2.o3", new[] { ("chat.n2.o3.a", false), ("chat.n2.o3.b", false), ("chat.n2.o3.c", true) },
                    "chat.n2.o3.ok", "chat.n2.o3.cold", "reason.n2_mismatch_nervous");
            }

            yield return new WaitForSeconds(_readPause * 2f);
            _ui.ClosePanel();

            // 4. Past midnight: the news.
            _beat = "the news";
            _ui.Say(string.Empty, "narration.n2.late", 3.5f);
            yield return new WaitForSeconds(3.5f);
            // Past midnight: the evening's messages are now "Yesterday"; the new ones arrive at 00:52.
            _ui.SetPhoneClock("00:52");
            _ui.ShowPhone("speaker.pickup_customer", new[]
            {
                Theirs("chat.n2.p1", "13:20", Yesterday), Theirs("chat.n2.p2", "18:05", Yesterday), Theirs("chat.n2.p3", "21:12", Yesterday),
                Mine("chat.n2.reply_off", "21:18", Yesterday), Theirs("chat.n2.p4", "21:18", Yesterday),
            });
            yield return Incoming("chat.n2.p5");
            yield return Incoming("chat.n2.p6");
            yield return Incoming("chat.n2.p7", _typingSeconds * 2.5f);
            yield return new WaitForSeconds(3f);
            _ui.Say(string.Empty, "narration.n2.deleted", 4f);
            yield return new WaitForSeconds(4f);
            _ui.ClosePanel();
            yield return _ui.SayLines(new[] { ("speaker.bauica_thought", "thought.n2.3"), ("speaker.bauica_thought", "thought.n2.4") });
            yield return new WaitForSeconds(1.5f);

            _beat = "end";
            _ui.ShowEnd(Summary(), _lastNight != null ? "ui.continue_lastnight" : null, _lastNight != null ? (Action)_lastNight.Begin : null);
        }

        /// <summary>
        /// Day 2 already counts what the owner learned there; this covers the F7 shortcut,
        /// which skips Day 2 but still asks the question.
        /// </summary>
        private void CountOnce(string reasonKey)
        {
            foreach (string r in _ledger.SuspicionReasons) if (r == reasonKey) return;
            _ledger.AddOwnerSuspicion(reasonKey);
        }

        private const string Today = "chat.day.today";
        private const string Yesterday = "chat.day.yesterday";

        /// <summary>A message from the other side; with no <paramref name="time"/>, the phone stamps its clock when it lands.</summary>
        private static ChatLine Theirs(string key, string time = null, string dayKey = Today) =>
            new ChatLine { DayKey = dayKey, FromBauica = false, TextKey = key, Time = time };

        /// <summary>A message from Bauica; with no <paramref name="time"/>, the phone stamps its clock when it is sent.</summary>
        private static ChatLine Mine(string key, string time = null, string dayKey = Today) =>
            new ChatLine { DayKey = dayKey, FromBauica = true, TextKey = key, Time = time };

        /// <summary>The other side types for a moment, then the message lands.</summary>
        private IEnumerator Incoming(string key, float typingSeconds = -1f)
        {
            _ui.SetPhoneTyping(true);
            yield return new WaitForSeconds(typingSeconds < 0f ? _typingSeconds : typingSeconds);
            _ui.SetPhoneTyping(false);
            _ui.AddPhoneLine(Theirs(key));
        }

        /// <summary>One reply to send (not timed).</summary>
        private IEnumerator Reply(string key)
        {
            bool sent = false;
            _ui.SetPhoneOptions(new List<(string, Action)> { (key, () => sent = true) });
            yield return new WaitUntil(() => sent);
            _ui.AddPhoneLine(Mine(key));
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>
        /// A timed answer to the owner. Contradicting what he knows, or running out of time
        /// (Bauica stammers), is nervous: +1 suspicion and a cold reply.
        /// </summary>
        private IEnumerator Test(string questionKey, (string key, bool convincing)[] options, string okKey, string coldKey, string nervousReason)
        {
            const int Waiting = -2, TimedOut = -1;
            int chosen = Waiting;
            var choices = new List<(string, Action)>();
            var keys = new List<string>();
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                choices.Add((options[i].key, () => chosen = index));
                keys.Add(options[i].key);
            }

            _ui.SetPhoneOptions(choices, _ui.TimedSeconds(questionKey, keys), () => chosen = TimedOut);
            yield return new WaitUntil(() => chosen != Waiting);

            bool nervous = chosen == TimedOut || !options[chosen].convincing;
            _ui.AddPhoneLine(Mine(chosen == TimedOut ? "chat.n2.stammer" : options[chosen].key));
            if (nervous) _ledger.AddOwnerSuspicion(nervousReason);
            yield return new WaitForSeconds(0.8f);
            yield return Incoming(nervous ? coldKey : okKey);
        }

        /// <summary>The owner's suspicion so far, its level, and what the last night will hold.</summary>
        private string Summary()
        {
            var sb = new StringBuilder();
            sb.AppendLine(_localizer.Get("summary.n2.title"));
            sb.AppendLine();
            int suspicion = _ledger.OwnerSuspicion;
            sb.AppendLine(_localizer.Format("summary.suspicion", suspicion));
            foreach (string reason in _ledger.SuspicionReasons) sb.AppendLine("  · " + _localizer.Get(reason));
            string level = suspicion >= 7 ? "over" : suspicion >= 5 ? "high" : suspicion >= 3 ? "medium" : "low";
            sb.AppendLine(_localizer.Format("summary.n2.level", _localizer.Get("level." + level)));
            sb.AppendLine("  · " + _localizer.Get("summary.n2.lastnight_" + level));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // F5 restarts only in dev builds (Night1Director.Update), so only they mention it (release 1.0.0).
            sb.AppendLine();
            sb.AppendLine(_localizer.Get("summary.restart"));
#endif
            return sb.ToString();
        }
    }
}
