using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WashYourHands.Shell
{
    /// <summary>Why the pause screen opened (UX spec design/ux/main-menu-settings.md §4, §9 PauseOpened).</summary>
    public enum PauseReason
    {
        /// <summary>Esc or Tab.</summary>
        Key,
        /// <summary>The window or the browser tab lost focus.</summary>
        Focus,
        /// <summary>WebGL: the browser released the cursor lock.</summary>
        Lock,
    }

    /// <summary>
    /// The global pause of a run (UX spec design/ux/main-menu-settings.md §7.4, decision D6):
    /// <c>Time.timeScale = 0</c>, <c>AudioListener.pause = true</c>, and a flag for everything
    /// driven by unscaled time (the monologue typewriter, title and shift cards, cutscene
    /// hold-to-skip), which reads <see cref="IsPaused"/> or steps by <see cref="UnscaledDelta"/>.
    /// After Resume, active timers (timed choices, QTEs) hold still while
    /// <see cref="ResumeHoldActive"/>. This class owns the state only; the pause screen is drawn
    /// by the game UI (UI/PrototypeUI.Pause.cs).
    /// </summary>
    public static class ShellPause
    {
        /// <summary>Tuning knob (spec §7.4): unscaled seconds that active timers stay still after Resume.</summary>
        public const float ResumeHoldSeconds = 0.5f;

        /// <summary>Tuning knob (spec §4): a second pause trigger this soon after the first is ignored (WebGL lock loss plus Esc).</summary>
        public const float DebounceSeconds = 0.25f;

        private static float _savedTimeScale = 1f;
        private static double _holdUntil;
        private static double _changedAt = double.NegativeInfinity;

        /// <summary>True while the pause screen (or the WebGL click-to-resume gate) holds the game frozen.</summary>
        public static bool IsPaused { get; private set; }

        /// <summary>Why the current (or last) pause opened.</summary>
        public static PauseReason Reason { get; private set; }

        /// <summary>
        /// Focus loss opens the pause screen (spec §6.2). On by default; automated playtests in an
        /// unfocused editor may switch it off.
        /// </summary>
        public static bool FocusAutoPause { get; set; } = true;

        /// <summary>Raised after the game froze, with the reason.</summary>
        public static event Action<PauseReason> Opened;

        /// <summary>Raised after the game runs again.</summary>
        public static event Action Closed;

        /// <summary>True for <see cref="ResumeHoldSeconds"/> (unscaled) after a Resume: timers do not run yet.</summary>
        public static bool ResumeHoldActive => !IsPaused && Time.unscaledTimeAsDouble < _holdUntil;

        /// <summary>True within <see cref="DebounceSeconds"/> of the last open or close.</summary>
        public static bool InDebounce => Time.unscaledTimeAsDouble - _changedAt < DebounceSeconds;

        /// <summary><c>Time.unscaledDeltaTime</c>, or 0 while paused: for loops that run on unscaled time.</summary>
        public static float UnscaledDelta => IsPaused ? 0f : Time.unscaledDeltaTime;

        /// <summary>Freezes time and audio. Returns false when already paused.</summary>
        public static bool Open(PauseReason reason)
        {
            if (IsPaused) return false;
            IsPaused = true;
            Reason = reason;
            _changedAt = Time.unscaledTimeAsDouble;
            _holdUntil = 0d;
            _savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            Opened?.Invoke(reason);
            return true;
        }

        /// <summary>
        /// Lets time and audio run again. With <paramref name="hold"/>, active timers then hold
        /// for <see cref="ResumeHoldSeconds"/>. Returns false when not paused.
        /// </summary>
        public static bool Close(bool hold = true)
        {
            if (!IsPaused) return false;
            IsPaused = false;
            _changedAt = Time.unscaledTimeAsDouble;
            _holdUntil = hold ? _changedAt + ResumeHoldSeconds : 0d;
            Time.timeScale = _savedTimeScale > 0f ? _savedTimeScale : 1f;
            AudioListener.pause = false;
            Closed?.Invoke();
            return true;
        }

        // A new scene never starts paused: SceneFlow has already unfrozen time before the load.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            IsPaused = false;
            _holdUntil = 0d;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsPaused = false;
            Reason = PauseReason.Key;
            FocusAutoPause = true;
            _savedTimeScale = 1f;
            _holdUntil = 0d;
            _changedAt = double.NegativeInfinity;
            Opened = null;
            Closed = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
    }
}
