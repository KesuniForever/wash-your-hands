using UnityEngine;
using WashYourHands.Shell;

namespace WashYourHands.Audio
{
    /// <summary>
    /// Shell UI sounds (sfx-spec §2.1 ui_move / ui_confirm / ui_back / ui_slider_tick): one hook in
    /// <c>MenuColumn.Run</c> and one in <c>ShellInput.ConsumeKeys</c> (ShellGui.cs) cover every
    /// shell screen. The catalog marks them <c>ignoreListenerPause</c>, so they play in the pause menu.
    /// </summary>
    public static class UiSounds
    {
        private static float _lastSliderTick = float.NegativeInfinity;

        /// <summary>
        /// Called once per column run: an activation confirms, a selector step or a focus change
        /// moves, a slider step ticks on the bus of the group it adjusts.
        /// </summary>
        public static void OnColumn(int focusBefore, int focusAfter, MenuEventKind kind, string rowId, float sliderFraction)
        {
            switch (kind)
            {
                case MenuEventKind.Activated:
                    Confirm();
                    return;
                case MenuEventKind.SliderSet:
                    SliderTick(rowId, sliderFraction);
                    return;
                case MenuEventKind.Changed:
                    Move();
                    return;
            }

            if (focusAfter != focusBefore && focusAfter >= 0 && focusBefore >= 0) Move();
        }

        /// <summary>Focus moved.</summary>
        public static void Move() => GameSfx.Play("ui_move");

        /// <summary>Select, apply, New Game.</summary>
        public static void Confirm() => GameSfx.Play("ui_confirm");

        /// <summary>Back, cancel, close.</summary>
        public static void Back() => GameSfx.Play("ui_back");

        /// <summary>A slider moved one step; pitch follows the value; the Voice slider plays the voice tick.</summary>
        public static void SliderTick(string rowId, float fraction)
        {
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null) return;
            AudioCatalog.UiSettings u = c.Ui;
            float now = Time.unscaledTime;
            if (now - _lastSliderTick < 1f / Mathf.Max(1f, u.SliderTicksPerSecond)) return;
            _lastSliderTick = now;
            float pitch = Mathf.Lerp(u.SliderPitchMin, u.SliderPitchMax, Mathf.Clamp01(fraction));
            switch (rowId)
            {
                case "voice":
                    GameSfx.Play("ui_slider_tick_voice", null, pitch);
                    break;
                case "music":
                    GameSfx.Play("ui_slider_tick", null, pitch, 0f, -1, AudioBus.Music);
                    break;
                case "ambience":
                    GameSfx.Play("ui_slider_tick", null, pitch, 0f, -1, AudioBus.Ambience);
                    break;
                default:
                    GameSfx.Play("ui_slider_tick", null, pitch);
                    break;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _lastSliderTick = float.NegativeInfinity;
    }
}
