using System.Collections.Generic;

namespace WashYourHands.World
{
    /// <summary>
    /// The shot a cutscene camera is framed on before it turns on (Khelda's playtest no. 18, 29 Nov 2026): the
    /// first beat's shot, so the fade from black opens on it. Without this the camera showed, for the first
    /// cue's fraction of a second, a pose nothing had set yet (the scene's origin, on the floor).
    /// </summary>
    public static class CutsceneOpening
    {
        /// <summary>The first of <paramref name="shots"/>; <paramref name="none"/> when there are none.</summary>
        public static T FirstShot<T>(IReadOnlyList<T> shots, T none)
        {
            return shots != null && shots.Count > 0 ? shots[0] : none;
        }
    }
}
