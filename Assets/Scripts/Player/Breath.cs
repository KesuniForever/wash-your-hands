using System;

namespace WashYourHands.Player
{
    /// <summary>
    /// Bauica's breath for the short sprint. Sprinting drains it; when it runs out she is
    /// out of breath for a while and cannot sprint, then it refills.
    /// Design: a sprint that saves time but has a cost (design/game-system-document.md §3).
    /// Plain C# so it can be unit tested without a scene.
    /// </summary>
    public sealed class Breath
    {
        private readonly float _sprintSeconds;
        private readonly float _breathlessSeconds;
        private readonly float _refillSeconds;
        private float _breathlessLeft;

        /// <summary>Creates a full breath.</summary>
        /// <param name="sprintSeconds">Seconds of sprint on a full breath.</param>
        /// <param name="breathlessSeconds">Seconds without sprint after the breath runs out.</param>
        /// <param name="refillSeconds">Seconds to refill from empty to full.</param>
        public Breath(float sprintSeconds, float breathlessSeconds, float refillSeconds)
        {
            if (sprintSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(sprintSeconds));
            if (refillSeconds <= 0f) throw new ArgumentOutOfRangeException(nameof(refillSeconds));
            _sprintSeconds = sprintSeconds;
            _breathlessSeconds = Math.Max(0f, breathlessSeconds);
            _refillSeconds = refillSeconds;
            Amount = 1f;
        }

        /// <summary>Breath left, from 0 (empty) to 1 (full).</summary>
        public float Amount { get; private set; }

        /// <summary>True while Bauica is out of breath and cannot sprint.</summary>
        public bool IsBreathless => _breathlessLeft > 0f;

        /// <summary>True if the last <see cref="Tick"/> was a sprinting frame.</summary>
        public bool IsSprinting { get; private set; }

        /// <summary>Raised once when the breath runs out.</summary>
        public event Action BreathlessStarted;

        /// <summary>Advances the breath by <paramref name="deltaSeconds"/>.</summary>
        /// <param name="wantsToSprint">True when the player holds sprint while moving.</param>
        /// <param name="deltaSeconds">Frame time in seconds.</param>
        /// <returns>True if Bauica sprints this frame.</returns>
        public bool Tick(bool wantsToSprint, float deltaSeconds)
        {
            if (deltaSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

            if (IsBreathless)
            {
                _breathlessLeft = Math.Max(0f, _breathlessLeft - deltaSeconds);
                IsSprinting = false;
                return false;
            }

            if (wantsToSprint && Amount > 0f)
            {
                Amount = Math.Max(0f, Amount - deltaSeconds / _sprintSeconds);
                IsSprinting = true;
                if (Amount <= 0f)
                {
                    _breathlessLeft = _breathlessSeconds;
                    BreathlessStarted?.Invoke();
                }

                return true;
            }

            Amount = Math.Min(1f, Amount + deltaSeconds / _refillSeconds);
            IsSprinting = false;
            return false;
        }
    }
}
