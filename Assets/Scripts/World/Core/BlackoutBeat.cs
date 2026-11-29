namespace WashYourHands.World
{
    /// <summary>
    /// A beat played on black (Khelda's playtest no. 10, 29 Nov 2026: the grind at the mortar): the screen fades to
    /// black, holds black while the action is heard, then fades back. Its sound plays at full level until the last
    /// fade and dies away with it. Times are seconds from the start of the beat.
    /// </summary>
    public readonly struct BlackoutBeat
    {
        private readonly float _fadeIn;
        private readonly float _hold;
        private readonly float _fadeOut;

        /// <summary>A beat of <paramref name="fadeIn"/> to black, <paramref name="hold"/> on black, then <paramref name="fadeOut"/> back.</summary>
        public BlackoutBeat(float fadeIn, float hold, float fadeOut)
        {
            _fadeIn = fadeIn > 0f ? fadeIn : 0f;
            _hold = hold > 0f ? hold : 0f;
            _fadeOut = fadeOut > 0f ? fadeOut : 0f;
        }

        /// <summary>Seconds from the first fade to the screen being clear again.</summary>
        public float Total => _fadeIn + _hold + _fadeOut;

        /// <summary>How black the screen is at <paramref name="t"/>: 0 clear, 1 black.</summary>
        public float Black(float t)
        {
            if (t < _fadeIn) return t <= 0f ? 0f : t / _fadeIn;
            if (t < _fadeIn + _hold) return 1f;
            return FadeOutShare(t);
        }

        /// <summary>The sound's share of its level at <paramref name="t"/>: full until the last fade, then down to 0.</summary>
        public float Volume(float t) => t < _fadeIn + _hold ? 1f : FadeOutShare(t);

        private float FadeOutShare(float t)
        {
            if (t >= Total || _fadeOut <= 0f) return 0f;
            return 1f - (t - _fadeIn - _hold) / _fadeOut;
        }
    }
}
