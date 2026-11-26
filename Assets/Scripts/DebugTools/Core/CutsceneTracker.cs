using System;

namespace WashYourHands.DebugTools
{
    /// <summary>The cutscenes and scripted scenes the debug menu can jump to, skip and restart.</summary>
    public enum DebugScene
    {
        /// <summary>No cutscene.</summary>
        None,
        /// <summary>The intro (IntroDirector): Bauica arrives, Kate hands over and leaves.</summary>
        Intro,
        /// <summary>Day 2's cutscene: the customer asks for the night-shift girl.</summary>
        Day2Cutscene,
        /// <summary>Last night: the family at the counter, with the QTE.</summary>
        Family,
        /// <summary>Last night: the owner's WhatsApp, his walk in and his questions.</summary>
        OwnerVisit,
        /// <summary>Ending Terbongkar at dawn: the police at the counter.</summary>
        EndingCaught,
        /// <summary>Ending Terbongkar the same night: the owner confronts her and calls the police.</summary>
        EndingConfront,
        /// <summary>Ending Lolos: Kate takes the blame in the morning.</summary>
        EndingEscaped,
        /// <summary>Ending Mengaku: Bauica confessed in the handover book.</summary>
        EndingConfessed,
    }

    /// <summary>
    /// Reads which scene runs from the directors' own beat names (the strings their <c>Beat</c>
    /// properties return), so the debug menu never keeps a copy of their flow.
    /// </summary>
    public static class SceneDetector
    {
        /// <summary>Beat of Day2Director while its cutscene plays.</summary>
        public const string Day2CutsceneBeat = "cutscene";

        /// <summary>Night1Director's beat once the opening is over and the first task shows.</summary>
        public const string Night1FirstTaskBeat = "stock check";

        /// <summary>LastNightDirector's beat once the owner has come in through the back door.</summary>
        public const string OwnerHereBeat = "owner here";

        /// <summary>
        /// The scene running now, from whether the intro runs, Day 2's beat and the last night's
        /// beat (null when a director is missing).
        /// </summary>
        public static DebugScene FromBeats(bool introRunning, string day2Beat, string lastNightBeat)
        {
            if (introRunning) return DebugScene.Intro;
            if (day2Beat == Day2CutsceneBeat) return DebugScene.Day2Cutscene;
            switch (lastNightBeat)
            {
                case "family": return DebugScene.Family;
                case "owner on his way":
                case OwnerHereBeat: return DebugScene.OwnerVisit;
                case "confrontation": return DebugScene.EndingConfront;
                case "ending: caught": return DebugScene.EndingCaught;
                case "ending: escaped": return DebugScene.EndingEscaped;
                case "ending: confessed": return DebugScene.EndingConfessed;
                default: return DebugScene.None;
            }
        }
    }

    /// <summary>
    /// Remembers the cutscene to restart: the one running now, or the last one seen or started
    /// from the menu. A scene started from the menu stays the current one through the scenes it
    /// passes on the way (the confrontation comes after the owner's visit and ends in the caught
    /// morning), until the game is out of cutscenes again. Plain C# so it can be unit tested.
    /// </summary>
    public sealed class CutsceneTracker
    {
        private DebugScene _previous;
        private bool _pinned;
        private bool _pinnedSeen;
        private float _lastSeenAt;

        /// <summary>The scene to restart: running now, or the last one seen or started.</summary>
        public DebugScene Current { get; private set; }

        /// <summary>The scene the directors report this frame (None between cutscenes).</summary>
        public DebugScene Running => _previous;

        /// <summary>Game time (seconds) when <see cref="Current"/> started.</summary>
        public float StartedAt { get; private set; }

        /// <summary>The menu started <paramref name="scene"/> at game time <paramref name="time"/>.</summary>
        public void Started(DebugScene scene, float time)
        {
            Current = scene;
            StartedAt = time;
            _lastSeenAt = time;
            _pinned = scene != DebugScene.None;
            _pinnedSeen = false;
        }

        /// <summary>
        /// Game seconds <see cref="Current"/> has played at game time <paramref name="now"/>: up to now
        /// while it runs, up to its last frame once it is over (0 before it has been seen).
        /// </summary>
        public float Elapsed(float now)
        {
            float end = Current != DebugScene.None && _previous == Current ? now : _lastSeenAt;
            return Math.Max(0f, end - StartedAt);
        }

        /// <summary>
        /// Where a rewind of <paramref name="seconds"/> lands, in seconds from the scene's start, when
        /// <paramref name="elapsed"/> seconds have played. Never before the start.
        /// </summary>
        public static float RewindTarget(float elapsed, float seconds) => Math.Max(0f, elapsed - seconds);

        /// <summary>Takes the scene the directors report this frame, at game time <paramref name="time"/>.</summary>
        public void Observe(DebugScene detected, float time)
        {
            if (detected != _previous)
            {
                if (detected == DebugScene.None)
                {
                    // Out of cutscenes: a pinned scene is over once it has been seen.
                    if (_pinned && _pinnedSeen) _pinned = false;
                }
                else if (_pinned)
                {
                    if (detected == Current && !_pinnedSeen)
                    {
                        _pinnedSeen = true;
                        StartedAt = time;
                    }
                }
                else if (detected == DebugScene.EndingCaught && _previous == DebugScene.EndingConfront)
                {
                    // The confrontation ends in the caught morning: still the same ending.
                }
                else
                {
                    Current = detected;
                    StartedAt = time;
                }
            }

            _previous = detected;
            if (detected != DebugScene.None && detected == Current) _lastSeenAt = time;
        }
    }
}
