using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// Values for the debug menu (DebugMenu.cs): its keys, speeds, stats colours, free camera and
    /// teleport spots. Only the Editor and development builds read it. The class itself is always
    /// compiled (it is data only) so the asset in Resources never has a missing script in a
    /// release build. Source: design/quick-specs/debug-mode-2026-11-25.md, "Tuning Knobs".
    /// </summary>
    [CreateAssetMenu(fileName = "DebugMenuSettings", menuName = "Wash Your Hands/Debug Menu Settings")]
    public sealed class DebugMenuSettings : ScriptableObject
    {
        /// <summary>Where the debug menu loads this asset from, under a Resources folder.</summary>
        public const string ResourcePath = "DebugMenuSettings";

        /// <summary>A place Bauica can be moved to from the menu.</summary>
        [Serializable]
        public struct TeleportSpot
        {
            /// <summary>Button label in the menu.</summary>
            public string Label;

            /// <summary>Where her feet go, in world space.</summary>
            public Vector3 Position;

            /// <summary>Which way she faces, in degrees around Y.</summary>
            public float Yaw;
        }

        /// <summary>Opens and closes the debug menu.</summary>
        [Header("Keys (none is a game control: the game uses WASD, mouse, Esc, I, Shift, F5-F8, F11, F12)")]
        [Tooltip("Opens and closes the debug menu.")]
        public Key MenuKey = Key.Backquote;

        /// <summary>Cycles the stats overlay: FPS only, full stats, off.</summary>
        [Tooltip("Cycles the stats overlay: FPS only, full stats, off.")]
        public Key StatsKey = Key.F3;

        /// <summary>Turns the free camera on and off.</summary>
        [Tooltip("Turns the free camera on and off.")]
        public Key FreeCameraKey = Key.F4;

        /// <summary>Saves a screenshot without the debug menu on it.</summary>
        [Tooltip("Saves a screenshot without the debug menu on it.")]
        public Key ScreenshotKey = Key.F9;

        /// <summary>Pauses and resumes the game.</summary>
        [Tooltip("Pauses and resumes the game.")]
        public Key PauseKey = Key.P;

        /// <summary>Plays one frame while paused.</summary>
        [Tooltip("Plays one frame while paused.")]
        public Key StepKey = Key.Period;

        /// <summary>One speed step slower.</summary>
        [Tooltip("One speed step slower.")]
        public Key SlowerKey = Key.LeftBracket;

        /// <summary>One speed step faster.</summary>
        [Tooltip("One speed step faster.")]
        public Key FasterKey = Key.RightBracket;

        /// <summary>Back to normal speed (1×).</summary>
        [Tooltip("Back to normal speed (1x).")]
        public Key NormalSpeedKey = Key.Backslash;

        /// <summary>Restarts the current cutscene.</summary>
        [Tooltip("Restarts the current cutscene.")]
        public Key RestartCutsceneKey = Key.Home;

        /// <summary>Skips the current cutscene (or fast-forwards a scene that has no skip).</summary>
        [Tooltip("Skips the current cutscene, or fast-forwards a scene that has no skip.")]
        public Key SkipCutsceneKey = Key.End;

        /// <summary>Fast-forwards <see cref="SeekSeconds"/> of game time.</summary>
        [Tooltip("Fast-forwards SeekSeconds of game time.")]
        public Key SeekKey = Key.PageDown;

        /// <summary>
        /// Rewinds <see cref="SeekSeconds"/>: the cutscene restarts and fast-forwards to that many
        /// seconds before where it was (coroutine cutscenes cannot play backwards).
        /// </summary>
        [Tooltip("Rewinds SeekSeconds: restarts the cutscene and fast-forwards to that many seconds before where it was.")]
        public Key RewindKey = Key.PageUp;

        /// <summary>Game speeds the slower/faster keys step through.</summary>
        [Header("Speed")]
        [Tooltip("Game speeds the slower/faster keys step through.")]
        public float[] TimeScales = { 0.1f, 0.25f, 0.5f, 1f, 2f, 4f, 8f };

        /// <summary>Game speed while fast-forwarding (a jump or "+5 s"). Unity allows up to 100.</summary>
        [Tooltip("Game speed while fast-forwarding. Unity allows up to 100.")]
        [Range(2f, 100f)] public float FastForwardScale = 12f;

        /// <summary>Game seconds one press of the seek key fast-forwards.</summary>
        [Tooltip("Game seconds one press of the seek key fast-forwards.")]
        [Range(1f, 60f)] public float SeekSeconds = 5f;

        /// <summary>A fast-forward that has not reached its point after this many real seconds gives up.</summary>
        [Tooltip("A fast-forward that has not reached its point after this many real seconds gives up.")]
        [Range(5f, 120f)] public float FastForwardMaxRealSeconds = 30f;

        /// <summary>Seconds between the keys the "QTE always succeeds" helper presses.</summary>
        [Tooltip("Seconds between the keys the 'QTE always succeeds' helper presses.")]
        [Range(0f, 1f)] public float AutoQteKeySeconds = 0.35f;

        /// <summary>FPS and frame times are averaged over this many real seconds.</summary>
        [Header("Stats")]
        [Tooltip("FPS and frame times are averaged over this many real seconds.")]
        [Range(0.25f, 5f)] public float StatsWindowSeconds = 1f;

        /// <summary>FPS at or above this shows green.</summary>
        [Tooltip("FPS at or above this shows green.")]
        [Min(1f)] public float GoodFps = 55f;

        /// <summary>FPS at or above this (and below good) shows yellow; below it, red.</summary>
        [Tooltip("FPS at or above this (and below GoodFps) shows yellow; below it, red.")]
        [Min(1f)] public float OkFps = 30f;

        /// <summary>FPS caps the menu offers (besides the project's default), to test a slow machine.</summary>
        [Tooltip("FPS caps the menu offers besides the default, to test a slow machine.")]
        public int[] FrameRateCaps = { 30, 60 };

        /// <summary>Flying speed in metres per second (the mouse wheel changes it while flying).</summary>
        [Header("Free camera")]
        [Tooltip("Flying speed in metres per second; the mouse wheel changes it while flying.")]
        [Min(0.1f)] public float FreeCameraSpeed = 3f;

        /// <summary>Speed multiplier while Shift is held.</summary>
        [Tooltip("Speed multiplier while Shift is held.")]
        [Min(1f)] public float FreeCameraFastMultiplier = 4f;

        /// <summary>Speed multiplier while Ctrl is held.</summary>
        [Tooltip("Speed multiplier while Ctrl is held.")]
        [Range(0.01f, 1f)] public float FreeCameraSlowMultiplier = 0.25f;

        /// <summary>Degrees of turn per pixel of mouse movement.</summary>
        [Tooltip("Degrees of turn per pixel of mouse movement.")]
        [Min(0.01f)] public float FreeCameraLookSensitivity = 0.1f;

        /// <summary>
        /// Owner suspicion values the menu sets in one click. They mirror the thresholds in
        /// LastNightDirector.Level(): 3 = medium, 5 = high, 7 = the limit (he believes nothing).
        /// </summary>
        [Header("Story state")]
        [Tooltip("Suspicion values set in one click; mirror LastNightDirector.Level(): 3 medium, 5 high, 7 limit.")]
        public int[] SuspicionPresets = { 0, 3, 5, 7 };

        /// <summary>Morphine units the "stock mismatch" toggle takes (Night 1 takes 2: Night1Director._morphineUnits).</summary>
        [Tooltip("Morphine units the 'stock mismatch' toggle takes (Night 1 takes 2).")]
        [Min(1)] public int MismatchUnits = 2;

        /// <summary>Reason key recorded for suspicion added from the menu (shown as is: it has no translation on purpose).</summary>
        [Tooltip("Reason key recorded for suspicion added from the menu.")]
        public string DebugReasonKey = "reason.debug";

        /// <summary>Teleport buttons, in menu order.</summary>
        [Header("Places (Greybox_Apotek, measured 25 Nov 2026, clear of walls)")]
        [Tooltip("Teleport buttons, in menu order.")]
        public TeleportSpot[] TeleportSpots =
        {
            new TeleportSpot { Label = "Meja kantor (CCTV, telepon)", Position = new Vector3(6.75f, 0.05f, 4.85f), Yaw = 0f },
            new TeleportSpot { Label = "Belakang konter", Position = new Vector3(6.0f, 0.05f, 1.25f), Yaw = 180f },
            new TeleportSpot { Label = "Buku serah terima", Position = new Vector3(1.6f, 0.05f, 1.35f), Yaw = 220f },
            new TeleportSpot { Label = "Wastafel & cermin", Position = new Vector3(3.5f, 0.05f, 5.1f), Yaw = 270f },
            new TeleportSpot { Label = "Loker Bauica & Kate", Position = new Vector3(6.35f, 0.05f, 4.2f), Yaw = 180f },
            new TeleportSpot { Label = "Gudang obat keras (lemari narkotika)", Position = new Vector3(1.3f, 0.05f, 6.1f), Yaw = 0f },
            new TeleportSpot { Label = "Teras depan", Position = new Vector3(3.0f, 0.05f, -0.7f), Yaw = 0f },
        };

        /// <summary>Screenshot folder: next to Assets in the Editor, under the persistent data path in a build.</summary>
        [Header("Output")]
        [Tooltip("Screenshot folder: next to Assets in the Editor, under the persistent data path in a build.")]
        public string ScreenshotFolder = "Screenshots";

        /// <summary>The menu closes after a jump, so the jump's result is in view.</summary>
        [Tooltip("The menu closes after a jump, so its result is in view.")]
        public bool CloseMenuAfterJump = true;
    }
}
