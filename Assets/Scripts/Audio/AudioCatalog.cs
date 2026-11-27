using System;
using System.Collections.Generic;
using UnityEngine;
using WashYourHands.Shell;

namespace WashYourHands.Audio
{
    /// <summary>
    /// The sound pass's event table (production/audio/sound-pass/sfx-spec.md §2, P0 rows): for each
    /// event id its clip variants, bus, level, pitch and space, plus the voice, footstep, UI and
    /// ambience tuning (direction.md §4, §6, §8). Lives at Assets/Resources/AudioCatalog.asset and is
    /// tuned there; game code only names event ids through <see cref="GameSfx"/>.
    /// Tools > Audio > Build Sound Pass Catalog fills missing ids with the spec's defaults.
    /// </summary>
    [CreateAssetMenu(menuName = "Wash Your Hands/Audio Catalog", fileName = "AudioCatalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        /// <summary>Resources path of the catalog asset.</summary>
        public const string ResourcePath = "AudioCatalog";

        /// <summary>One sound event (sfx-spec §2 row).</summary>
        [Serializable]
        public sealed class Entry
        {
            /// <summary>Event id (sfx-spec §1).</summary>
            [Tooltip("Event id, sfx-spec §1 (snake_case).")] public string Id;
            /// <summary>Variants; one is picked at random, never the same twice in a row.</summary>
            [Tooltip("Variants; one is picked at random, never the same twice in a row.")] public AudioClip[] Clips = new AudioClip[0];
            /// <summary>Volume bus.</summary>
            public AudioBus Bus = AudioBus.Sfx;
            /// <summary>AudioSource volume in dB (sfx-spec "Vol dB").</summary>
            [Range(-60f, 0f), Tooltip("AudioSource volume in dB (sfx-spec 'Vol dB').")] public float VolumeDb = -12f;
            /// <summary>Base pitch.</summary>
            [Range(0.25f, 2f), Tooltip("Base pitch (the narcotics cabinet plays the locker clips at 0.85).")] public float Pitch = 1f;
            /// <summary>Random pitch change per play, as a fraction.</summary>
            [Range(0f, 0.5f), Tooltip("Random pitch change per play, as a fraction (0.03 = ±3 %).")] public float PitchJitter;
            /// <summary>Loops when configured onto a source.</summary>
            public bool Loop;
            /// <summary>0 = 2D. Used when the event plays at a position.</summary>
            [Range(0f, 1f), Tooltip("0 = 2D. Used when the event plays at a position.")] public float SpatialBlend;
            /// <summary>3D min distance, metres.</summary>
            [Min(0f)] public float MinDistance = 1f;
            /// <summary>3D max distance, metres.</summary>
            [Min(0f)] public float MaxDistance = 10f;
            /// <summary>3D rolloff.</summary>
            public AudioRolloffMode Rolloff = AudioRolloffMode.Logarithmic;
            /// <summary>Heard while the game is paused (shell and menu sounds).</summary>
            [Tooltip("Heard while the game is paused (shell and menu sounds).")] public bool IgnoreListenerPause;
            /// <summary>Low-pass cutoff in Hz; 0 = none.</summary>
            [Min(0f), Tooltip("Low-pass cutoff in Hz; 0 = none (Bauica's thoughts: 800).")] public float LowPassHz;
            /// <summary>Fade in and out for loops started and stopped by code.</summary>
            [Min(0f), Tooltip("Fade in and out, seconds, for loops started and stopped by code (sink: 0.15).")] public float FadeSeconds;

            [NonSerialized] internal int LastPick = -1;

            /// <summary>Linear volume of <see cref="VolumeDb"/>.</summary>
            public float Volume => GameSfx.DbToLinear(VolumeDb);
        }

        /// <summary>One speaker's voice (direction.md §8).</summary>
        [Serializable]
        public sealed class VoiceProfile
        {
            /// <summary>Localization speaker key, e.g. speaker.kate.</summary>
            public string SpeakerKey;
            /// <summary>Fundamental in Hz; pitch = F0 / rendered F0.</summary>
            public float F0 = 200f;
            /// <summary>A breath before each spoken line.</summary>
            public bool Breath = true;
            /// <summary>±0.5 semitone per tick (off for the police).</summary>
            public bool Jitter = true;
        }

        /// <summary>Dialogue voice tuning (direction.md §8 typing rule).</summary>
        [Serializable]
        public sealed class VoiceSettings
        {
            /// <summary>The f0 the tick and hm were rendered at.</summary>
            public float RenderedF0 = 200f;
            /// <summary>Typing speed of spoken lines.</summary>
            public float LettersPerSecond = 20f;
            /// <summary>Minimum gap between ticks.</summary>
            public float MinTickGap = 0.045f;
            /// <summary>Per-tick pitch jitter, semitones (±).</summary>
            public float TickJitterSemitones = 0.5f;
            /// <summary>Breath pitch clamp.</summary>
            public float BreathPitchMin = 0.85f;
            /// <summary>Breath pitch clamp.</summary>
            public float BreathPitchMax = 1.15f;
            /// <summary>Lines with at most this many letters use the short hm.</summary>
            public int ShortLineLetters = 12;
            /// <summary>The opening monologue ticks on every Nth letter.</summary>
            public int MonologueTickEvery = 2;
            /// <summary>Subtitles of spoken lines and thoughts type out instead of appearing whole.</summary>
            public bool TypeSubtitles = true;
        }

        /// <summary>Footstep tuning (sfx-spec §2.3).</summary>
        [Serializable]
        public sealed class FootstepSettings
        {
            /// <summary>Metres per step walking.</summary>
            public float WalkStride = 0.7f;
            /// <summary>Metres per step sprinting.</summary>
            public float SprintStride = 0.9f;
            /// <summary>Sprint steps are this much louder (walk -26, sprint -20).</summary>
            public float SprintGainDb = 6f;
        }

        /// <summary>Shell UI sound tuning (sfx-spec §2.1).</summary>
        [Serializable]
        public sealed class UiSettings
        {
            /// <summary>Slider ticks at most this often.</summary>
            public float SliderTicksPerSecond = 15f;
            /// <summary>Slider tick pitch at the minimum value.</summary>
            public float SliderPitchMin = 0.9f;
            /// <summary>Slider tick pitch at the maximum value.</summary>
            public float SliderPitchMax = 1.1f;
        }

        /// <summary>Ambience bed tuning (direction.md §4 D1, §6 A1 and A2).</summary>
        [Serializable]
        public sealed class AmbienceSettings
        {
            /// <summary>A2: shutters open, no filter.</summary>
            public float OpenCutoffHz = 22000f;
            /// <summary>A2: shutters half.</summary>
            public float HalfCutoffHz = 2500f;
            /// <summary>A2: shutters half.</summary>
            public float HalfGainDb = -4f;
            /// <summary>A2: shutters closed.</summary>
            public float ClosedCutoffHz = 600f;
            /// <summary>A2: shutters closed.</summary>
            public float ClosedGainDb = -12f;
            /// <summary>D1 fade.</summary>
            public float CutsceneFadeSeconds = 0.8f;
            /// <summary>D1: shop tone (and trace layer) under cutscenes.</summary>
            public float CutsceneShopToneDb = -6f;
            /// <summary>D1: street under cutscenes.</summary>
            public float CutsceneStreetDb = -4f;
            /// <summary>A1: dB per extra trace.</summary>
            public float TraceStepDb = 3f;
            /// <summary>A1: traces above this count change nothing.</summary>
            public int TraceMaxCount = 6;
            /// <summary>A1: low-pass at one trace.</summary>
            public float TraceBaseCutoffHz = 300f;
            /// <summary>A1: low-pass Hz per extra trace.</summary>
            public float TraceStepCutoffHz = 120f;
            /// <summary>A1: wait for the trace hum to end.</summary>
            public float TraceDelaySeconds = 2f;
            /// <summary>A1: glide time.</summary>
            public float TraceGlideSeconds = 4f;
        }

        /// <summary>Every event.</summary>
        public List<Entry> Entries = new List<Entry>();
        /// <summary>Per-speaker voices; unknown speakers use the default.</summary>
        public List<VoiceProfile> Voices = new List<VoiceProfile>();
        /// <summary>Dialogue voice tuning.</summary>
        public VoiceSettings Voice = new VoiceSettings();
        /// <summary>Footstep tuning.</summary>
        public FootstepSettings Footsteps = new FootstepSettings();
        /// <summary>Shell UI sound tuning.</summary>
        public UiSettings Ui = new UiSettings();
        /// <summary>Ambience tuning.</summary>
        public AmbienceSettings Ambience = new AmbienceSettings();

        private static readonly VoiceProfile DefaultVoice = new VoiceProfile();
        private static AudioCatalog _instance;
        private static bool _loaded;

        [NonSerialized] private Dictionary<string, Entry> _byId;
        [NonSerialized] private Dictionary<AudioClip, Entry> _byClip;

        /// <summary>The catalog from Resources, or null (with one warning) when it is missing.</summary>
        public static AudioCatalog Instance
        {
            get
            {
                if (_loaded) return _instance;
                _loaded = true;
                _instance = Resources.Load<AudioCatalog>(ResourcePath);
                if (_instance == null) Debug.LogWarning("[Audio] Resources/AudioCatalog is missing; sound-pass events are silent (Tools > Audio > Build Sound Pass Catalog).");
                return _instance;
            }
        }

        /// <summary>The entry for <paramref name="id"/>, or null.</summary>
        public Entry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null) Index();
            return _byId.TryGetValue(id, out Entry e) ? e : null;
        }

        /// <summary>The first entry that lists <paramref name="clip"/>, or null (routes scene sources to their bus).</summary>
        public Entry FindByClip(AudioClip clip)
        {
            if (clip == null) return null;
            if (_byClip == null) Index();
            return _byClip.TryGetValue(clip, out Entry e) ? e : null;
        }

        /// <summary>The voice of <paramref name="speakerKey"/>; a *_thought key falls back to its speaker.</summary>
        public VoiceProfile VoiceFor(string speakerKey)
        {
            VoiceProfile p = FindVoice(speakerKey);
            if (p == null && speakerKey != null && speakerKey.EndsWith("_thought", StringComparison.Ordinal))
                p = FindVoice(speakerKey.Substring(0, speakerKey.Length - "_thought".Length));
            return p ?? DefaultVoice;
        }

        private VoiceProfile FindVoice(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (VoiceProfile v in Voices)
            {
                if (v != null && v.SpeakerKey == key) return v;
            }

            return null;
        }

        private void Index()
        {
            _byId = new Dictionary<string, Entry>();
            _byClip = new Dictionary<AudioClip, Entry>();
            foreach (Entry e in Entries)
            {
                if (e == null || string.IsNullOrEmpty(e.Id)) continue;
                _byId[e.Id] = e;
                if (e.Clips == null) continue;
                foreach (AudioClip c in e.Clips)
                {
                    if (c != null && !_byClip.ContainsKey(c)) _byClip[c] = e;
                }
            }
        }

        private void OnValidate()
        {
            _byId = null;
            _byClip = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            _loaded = false;
        }
    }
}
