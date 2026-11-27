using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Runs the front end in the MainMenu scene (design/ux/main-menu-settings.md §3.1–3.4, §4,
    /// §10): BootWarning (once per launch, never after a return from a run) → black fade 200 ms →
    /// MainMenu ↔ Settings / Credits by hard cuts. Play and Quit go through <see cref="SceneFlow"/>.
    /// Owns the screens, the Sound effects preview source and the focus-loss audio pause. Draws
    /// with IMGUI; acts and paints in the Repaint pass only, like every shell screen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FrontEndHost : MonoBehaviour
    {
        private enum State { Boot, FadeToMenu, Menu, Settings, Credits }

        /// <summary>§10: Boot → MainMenu is a linear black fade of 200 ms, then a cut.</summary>
        private const float BootFadeSeconds = 0.2f;

        [SerializeField, Tooltip("Played by the Sound effects slider in Settings (Assets/Audio/SFX/counter_bell.wav).")]
        private AudioClip _sfxPreviewClip;

        private readonly BootWarningScreen _boot = new BootWarningScreen();
        private readonly MainMenuScreen _menu = new MainMenuScreen();
        private readonly CreditsScreen _credits = new CreditsScreen();
        private readonly SettingsScreen _settings = new SettingsScreen();

        private State _state;
        private float _fadeStart;
        private AudioSource _sfx;
        private bool _listenerPausedByUs;
        private bool _sfxPausedByUs;
        private AudioSource _music;
        private bool _musicPausedByUs;

        private void Awake()
        {
            GameSettings.EnsureLoaded();

            _sfx = gameObject.AddComponent<AudioSource>();
            _sfx.playOnAwake = false;
            _sfx.ignoreListenerPause = true;
            _sfx.spatialBlend = 0f;
            _sfx.volume = 1f;
            GameAudio.Route(_sfx, AudioBus.Sfx);

            // Sound pass (sfx-spec §2.9 mus_menu_loop): the menu loop from the audio catalog, Music bus, heard while paused.
            AudioBusMember music = WashYourHands.Audio.GameSfx.CreateSource("mus_menu_loop", gameObject);
            _music = music != null ? music.Source : null;

            _settings.SfxPreview = PlaySfxPreview;
            _settings.Closed += OnSettingsClosed;
            _credits.Closed += OnCreditsClosed;
        }

        private void Start()
        {
            if (_music != null && _music.clip != null) _music.Play();
            FreeCursor();
            if (!SceneFlow.BootAcknowledged && !SceneFlow.ReturnedFromRun)
            {
                _state = State.Boot;
                _boot.Open();
            }
            else
            {
                EnterMenu(MainMenuScreen.IdPlay);
            }
        }

        private void Update()
        {
            // A run can hand over a locked, hidden cursor; the front end is mouse-driven.
            if (Cursor.lockState != CursorLockMode.None || !Cursor.visible) FreeCursor();
        }

        private void OnGUI()
        {
            if (!ShellGui.IsRepaint) return;
            if (SceneFlow.IsTransitioning) ShellInput.Consume();

            // A screen change paints its first frame on the frame of its trigger (§14): the closer
            // already consumed the input, so the new screen draws once more in the same pass.
            State before = _state;
            DrawState();
            if (_state != before) DrawState();
        }

        private void DrawState()
        {
            switch (_state)
            {
                case State.Boot:
                    if (_boot.Draw())
                    {
                        _state = State.FadeToMenu;
                        _fadeStart = Time.unscaledTime;
                    }

                    break;

                case State.FadeToMenu:
                {
                    ShellInput.Consume();
                    float k = Mathf.Clamp01((Time.unscaledTime - _fadeStart) / BootFadeSeconds);
                    if (k >= 1f)
                    {
                        _boot.Close();
                        EnterMenu(MainMenuScreen.IdPlay);
                        break;
                    }

                    _boot.Draw();
                    ShellGui.Fill(ShellGui.ScreenRect, new Color(0f, 0f, 0f, k));
                    break;
                }

                case State.Menu:
                    HandleMenu(_menu.Draw());
                    break;

                case State.Settings:
                    _settings.Draw();
                    break;

                case State.Credits:
                    _credits.Draw();
                    break;
            }
        }

        private void HandleMenu(MainMenuChoice choice)
        {
            switch (choice)
            {
                case MainMenuChoice.Play:
                    SceneFlow.StartRun();
                    break;
                case MainMenuChoice.Settings:
                    _state = State.Settings;
                    _settings.Open();
                    break;
                case MainMenuChoice.Credits:
                    _state = State.Credits;
                    _credits.Open();
                    break;
                case MainMenuChoice.Quit:
                    SceneFlow.Quit();
                    break;
            }
        }

        private void EnterMenu(string focusId)
        {
            _state = State.Menu;
            _menu.FocusItem(focusId);
        }

        private void OnSettingsClosed() => EnterMenu(MainMenuScreen.IdSettings);

        private void OnCreditsClosed() => EnterMenu(MainMenuScreen.IdCredits);

        private void PlaySfxPreview()
        {
            if (_sfxPreviewClip != null && _sfx != null) _sfx.PlayOneShot(_sfxPreviewClip);
        }

        /// <summary>§6.2: on focus loss the front end's audio pauses; it resumes when focus returns.</summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                if (!AudioListener.pause)
                {
                    AudioListener.pause = true;
                    _listenerPausedByUs = true;
                }

                if (_sfx != null && _sfx.isPlaying)
                {
                    _sfx.Pause();
                    _sfxPausedByUs = true;
                }

                if (_music != null && _music.isPlaying)
                {
                    _music.Pause();
                    _musicPausedByUs = true;
                }

                return;
            }

            ResumeAudio();
            FreeCursor();
        }

        private void ResumeAudio()
        {
            if (_listenerPausedByUs)
            {
                AudioListener.pause = false;
                _listenerPausedByUs = false;
            }

            if (_sfxPausedByUs)
            {
                if (_sfx != null) _sfx.UnPause();
                _sfxPausedByUs = false;
            }

            if (_musicPausedByUs)
            {
                if (_music != null) _music.UnPause();
                _musicPausedByUs = false;
            }
        }

        private void OnDestroy()
        {
            ResumeAudio();
            _settings.Closed -= OnSettingsClosed;
            _credits.Closed -= OnCreditsClosed;
            if (_settings.IsOpen) _settings.Close();
        }

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
