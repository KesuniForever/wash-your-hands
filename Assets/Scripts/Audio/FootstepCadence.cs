using UnityEngine;

namespace WashYourHands.Audio
{
    /// <summary>
    /// Bauica's footsteps (sfx-spec §2.3 plr_footstep, T9): a distance accumulator that plays a
    /// step every stride walked (0.7 m walking, 0.9 m sprinting, from the catalog), with random
    /// variants that never repeat back to back. The caller skips it while scripted.
    /// </summary>
    public sealed class FootstepCadence
    {
        private float _travelled;

        /// <summary>Adds <paramref name="metres"/> walked; true when a step is due.</summary>
        public bool Advance(float metres, bool sprinting, float walkStride, float sprintStride)
        {
            if (metres <= 0f) return false;
            _travelled += metres;
            float stride = Mathf.Max(0.05f, sprinting ? sprintStride : walkStride);
            if (_travelled < stride) return false;
            _travelled -= stride;
            if (_travelled > stride) _travelled = 0f;
            return true;
        }

        /// <summary>Forgets the distance walked since the last step.</summary>
        public void Reset() => _travelled = 0f;

        /// <summary>Advances by this frame's movement and plays a step when due.</summary>
        public void Step(float metres, bool sprinting)
        {
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null) return;
            AudioCatalog.FootstepSettings f = c.Footsteps;
            if (Advance(metres, sprinting, f.WalkStride, f.SprintStride))
                GameSfx.Play("plr_footstep", null, 1f, sprinting ? f.SprintGainDb : 0f);
        }
    }
}
