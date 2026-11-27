using System;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Sound captions (sound pass, production/audio/sound-pass/sfx-spec.md §5.2): a gameplay
    /// sound that carries information (counter bell, phone buzz, trace hum, heartbeat) raises a
    /// caption key here, and the subtitle UI draws it as "[bracketed italic]" text. Raising is
    /// a no-op while Settings → Accessibility → Sound captions is Off.
    /// </summary>
    public static class SoundCaptions
    {
        /// <summary>A caption to show; the argument is a strings.csv key such as "caption.bell".</summary>
        public static event Action<string> Raised;

        /// <summary>Shows the caption for <paramref name="key"/> if sound captions are on.</summary>
        public static void Raise(string key)
        {
            if (string.IsNullOrEmpty(key) || !GameSettings.SoundCaptions) return;
            Raised?.Invoke(key);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Raised = null;
    }
}
