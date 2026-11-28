using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WashYourHands.Audio
{
    /// <summary>
    /// The abstract dialogue voice (sfx-spec §2.2 vo_breath / vo_hm / vo_tick / vo_tick_thought,
    /// direction.md §8): a spoken line starts with a breath; at breath end the hm plays and the
    /// subtitle types at 20 letters per second with a tick per letter or digit, pitched per
    /// speaker. Thoughts tick only, low-passed. Narration (no speaker) and captions are silent.
    /// <c>PrototypeUI.Say</c> calls <see cref="BeginLine"/>; its subtitle drawing asks <see cref="Typed"/>.
    /// </summary>
    public static class DialogueVoice
    {
        private sealed class Line
        {
            public string Speaker;
            public string Text;
            public float Since;
            public float TypeStart;
            public int Typed;
            public float Ratio;
            public bool Thought;
            public bool Jitter;
            public bool HmPending;
            public float NextTickAt;
        }

        private static readonly List<Line> Lines = new List<Line>();
        private static string _monoText;
        private static int _monoTyped;
        private static int _monoLetters;
        private static float _monoNextTick;

        /// <summary>A line was just shown for <paramref name="speakerKey"/> at time <paramref name="since"/> (Time.time).</summary>
        public static void BeginLine(string speakerKey, string text, float since)
        {
            if (string.IsNullOrEmpty(speakerKey) || string.IsNullOrEmpty(text)) return;
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null) return;

            Lines.RemoveAll(l => l.Speaker == speakerKey);
            AudioCatalog.VoiceProfile p = c.VoiceFor(speakerKey);
            AudioCatalog.VoiceSettings v = c.Voice;
            bool thought = speakerKey.EndsWith("_thought", StringComparison.Ordinal);
            var line = new Line
            {
                Speaker = speakerKey,
                Text = text,
                Since = since,
                TypeStart = since,
                Ratio = p.F0 / Mathf.Max(1f, v.RenderedF0),
                Thought = thought,
                Jitter = p.Jitter,
                HmPending = !thought,
            };

            if (!thought && p.Breath)
            {
                AudioSource b = GameSfx.Play("vo_breath", null, Mathf.Clamp(line.Ratio, v.BreathPitchMin, v.BreathPitchMax));
                if (b != null && b.clip != null) line.TypeStart = since + b.clip.length / Mathf.Max(0.1f, b.pitch);
            }

            Lines.Add(line);
        }

        /// <summary>
        /// The part of <paramref name="text"/> typed so far for the subtitle of
        /// <paramref name="speakerKey"/> shown at <paramref name="since"/>; the whole text when it is
        /// not a voiced line, is done, or typing is off.
        /// </summary>
        public static string Typed(string speakerKey, float since, string text)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(speakerKey)) return text;
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null || !c.Voice.TypeSubtitles) return text;
            foreach (Line l in Lines)
            {
                if (l.Speaker != speakerKey || !Mathf.Approximately(l.Since, since)) continue;
                int n = Mathf.Min(Mathf.Max(l.Typed, Visible(l, c.Voice)), text.Length);
                return n >= text.Length ? text : text.Substring(0, n);
            }

            return text;
        }

        /// <summary>
        /// The opening monologue typed to <paramref name="shown"/> letters (it keeps its own 34 per
        /// second): a tick on every second letter; a click that shows the rest is silent.
        /// </summary>
        public static void Monologue(string text, int shown)
        {
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null || string.IsNullOrEmpty(text)) return;
            if (!ReferenceEquals(text, _monoText) || shown < _monoTyped)
            {
                _monoText = text;
                _monoTyped = 0;
                _monoLetters = 0;
            }

            AudioCatalog.VoiceSettings v = c.Voice;
            float ratio = c.VoiceFor("speaker.bauica").F0 / Mathf.Max(1f, v.RenderedF0);
            bool skipped = shown - _monoTyped > 3;
            float now = Time.unscaledTime;
            while (_monoTyped < shown && _monoTyped < text.Length)
            {
                char ch = text[_monoTyped++];
                if (!char.IsLetterOrDigit(ch)) continue;
                if (_monoLetters++ % Mathf.Max(1, v.MonologueTickEvery) != 0 || skipped || now < _monoNextTick) continue;
                _monoNextTick = now + v.MinTickGap;
                GameSfx.Play("vo_tick", null, ratio * Semitones(Random.Range(-v.TickJitterSemitones, v.TickJitterSemitones)));
            }
        }

        /// <summary>The hm variant (0-based) for a line: 1 for a question, 2 for "!" or a short line, else 0.</summary>
        public static int HmVariant(string text, int shortLineLetters)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            string t = text.TrimEnd(' ', '"', '\'', '”', '’', ')');
            int letters = 0;
            foreach (char ch in text)
            {
                if (char.IsLetterOrDigit(ch)) letters++;
            }

            if (t.EndsWith("?", StringComparison.Ordinal)) return 1;
            if (t.EndsWith("!", StringComparison.Ordinal) || letters <= shortLineLetters) return 2;
            return 0;
        }

        /// <summary>
        /// Shows every line still typing in full at once, silently (Khelda's playtest, 27 Nov 2026:
        /// a click lets the player read ahead). Only the typing ends: each subtitle still stays up
        /// for its own time and the next line still waits for its cue, so nothing runs ahead of the
        /// bodies on screen. Returns true when a line was still typing.
        /// </summary>
        public static bool CompleteTyping()
        {
            bool any = false;
            foreach (Line l in Lines)
            {
                if (l.Typed >= l.Text.Length) continue;
                l.Typed = l.Text.Length;
                l.HmPending = false;
                any = true;
            }

            return any;
        }

        /// <summary>Drops every line (a new scene).</summary>
        public static void Clear()
        {
            Lines.Clear();
            _monoText = null;
        }

        /// <summary>Plays due hms and ticks. Called every frame by <see cref="SoundPassHost"/>.</summary>
        internal static void Tick()
        {
            if (Lines.Count == 0) return;
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null)
            {
                Lines.Clear();
                return;
            }

            AudioCatalog.VoiceSettings v = c.Voice;
            float now = Time.time;
            for (int i = Lines.Count - 1; i >= 0; i--)
            {
                Line l = Lines[i];
                if (l.HmPending && now >= l.TypeStart)
                {
                    l.HmPending = false;
                    GameSfx.Play("vo_hm", null, l.Ratio, 0f, HmVariant(l.Text, v.ShortLineLetters));
                }

                int visible = Visible(l, v);
                while (l.Typed < visible)
                {
                    char ch = l.Text[l.Typed++];
                    if (!char.IsLetterOrDigit(ch) || now < l.NextTickAt) continue;
                    l.NextTickAt = now + v.MinTickGap;
                    float st = l.Jitter ? Random.Range(-v.TickJitterSemitones, v.TickJitterSemitones) : 0f;
                    GameSfx.Play(l.Thought ? "vo_tick_thought" : "vo_tick", null, l.Ratio * Semitones(st));
                }

                if (l.Typed >= l.Text.Length && !l.HmPending) Lines.RemoveAt(i);
            }
        }

        private static int Visible(Line l, AudioCatalog.VoiceSettings v) =>
            Mathf.Clamp(Mathf.FloorToInt((Time.time - l.TypeStart) * v.LettersPerSecond), 0, l.Text.Length);

        private static float Semitones(float st) => Mathf.Pow(2f, st / 12f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();
    }
}
