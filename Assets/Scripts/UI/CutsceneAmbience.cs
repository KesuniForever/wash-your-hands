using UnityEngine;
using WashYourHands.Audio;
using WashYourHands.Prototype;
using WashYourHands.Shell;

namespace WashYourHands.UI
{
    /// <summary>
    /// Ducks the room's loops (the wall fans' hum) while a cutscene plays, and brings them back when
    /// it ends. Khelda's playtest, 26 Nov 2026: the fan droned under every cutscene; the cutscenes
    /// get music later (<see cref="_cutsceneMusic"/>, empty for now). A cutscene is the black bars,
    /// or the intro running (its CCTV part drops the bars for the recorder's 4:3 picture).
    /// </summary>
    public sealed class CutsceneAmbience : MonoBehaviour
    {
        [SerializeField, Tooltip("Shows the cutscene's black bars.")]
        private PrototypeUI _ui;

        [SerializeField, Tooltip("The intro: a cutscene for its whole length, bars or not.")]
        private IntroDirector _intro;

        [SerializeField, Tooltip("Loops that go quiet under cutscenes (the wall fans).")]
        private AudioSource[] _ducked = new AudioSource[0];

        [SerializeField, Range(0f, 1f), Tooltip("Their volume during a cutscene, as a share of their own (0 = silent).")]
        private float _duckedShare;

        [SerializeField, Min(0.01f), Tooltip("Seconds the fade takes, either way.")]
        private float _fadeSeconds = 0.8f;

        [SerializeField, Tooltip("Music under cutscenes, when there is some (loops; plays while a cutscene plays). Empty for now.")]
        private AudioSource _cutsceneMusic;

        private float[] _volumes;
        private AudioBusMember[] _members;
        private AudioBusMember _music;
        private float _musicVolume;
        private float _musicShare;
        private float _share = 1f;
        private bool _inCutscene;

        /// <summary>
        /// True while a cutscene plays, as this component judges it: the black bars, the intro, or a
        /// part opening on black (the disclaimer, an opening monologue; Khelda's playtest, 27 Nov 2026).
        /// </summary>
        public bool InCutscene => (_ui != null && (_ui.Cinematic || _ui.OpeningBlack)) || (_intro != null && _intro.Running);

        private bool _primed;

        private void Awake()
        {
            // Sound pass: the fans sit on the Ambience bus, so the duck goes through their bus member
            // (authored x bus) instead of writing source.volume, which the bus would overwrite.
            _volumes = new float[_ducked.Length];
            _members = new AudioBusMember[_ducked.Length];
            for (int i = 0; i < _ducked.Length; i++)
            {
                _members[i] = GameAudio.Route(_ducked[i], AudioBus.Ambience);
                _volumes[i] = _members[i] != null ? _members[i].AuthoredVolume : 0f;
            }

            // mus_cutscene_bed (sfx-spec §2.9) from the audio catalog when the slot is empty; it fades with the duck.
            if (_cutsceneMusic == null)
            {
                AudioBusMember created = GameSfx.CreateSource("mus_cutscene_bed", gameObject);
                if (created != null) _cutsceneMusic = created.Source;
            }

            if (_cutsceneMusic != null)
            {
                _music = GameAudio.Route(_cutsceneMusic, AudioBus.Music);
                _musicVolume = _music.AuthoredVolume;
                _music.SetAuthoredVolume(0f);
            }
        }

        private void OnDisable()
        {
            _share = 1f;
            Apply();
            _musicShare = 0f;
            if (_music != null) _music.SetAuthoredVolume(0f);
            if (_cutsceneMusic != null) _cutsceneMusic.Stop();
        }

        private void Update()
        {
            bool now = InCutscene;
            if (!_primed)
            {
                // A scene that opens on black starts with the room already quiet, not fading out of the fan.
                _primed = true;
                if (now)
                {
                    _share = _duckedShare;
                    Apply();
                }
            }

            if (now && !_inCutscene && _cutsceneMusic != null && _cutsceneMusic.clip != null && !_cutsceneMusic.isPlaying) _cutsceneMusic.Play();
            _inCutscene = now;
            if (_music != null)
            {
                float musicTarget = now ? 1f : 0f;
                if (!Mathf.Approximately(_musicShare, musicTarget))
                {
                    _musicShare = Mathf.MoveTowards(_musicShare, musicTarget, Time.unscaledDeltaTime / _fadeSeconds);
                    _music.SetAuthoredVolume(_musicVolume * _musicShare);
                    if (_musicShare <= 0f) _cutsceneMusic.Stop();
                }
            }

            float target = now ? _duckedShare : 1f;
            if (Mathf.Approximately(_share, target)) return;
            _share = Mathf.MoveTowards(_share, target, Time.unscaledDeltaTime / _fadeSeconds);
            Apply();
        }

        private void Apply()
        {
            if (_volumes == null) return;
            for (int i = 0; i < _ducked.Length; i++)
            {
                if (_members[i] != null) _members[i].SetAuthoredVolume(_volumes[i] * _share);
            }
        }
    }
}
