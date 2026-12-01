using UnityEngine;

namespace WashYourHands.Player
{
    /// <summary>
    /// Tuning values for Bauica's first-person controller. They live in an asset so a
    /// playtest can change them without touching code.
    /// Source: design/game-system-document.md §2 (camera) and §3 (controls).
    /// </summary>
    [CreateAssetMenu(fileName = "FirstPersonSettings", menuName = "Wash Your Hands/First Person Settings")]
    public sealed class FirstPersonSettings : ScriptableObject
    {
        /// <summary>Walking speed in metres per second. Raised from 1.5 to 1.7 after playtest #1 ("jangan terlalu lambat").</summary>
        [Tooltip("Walking speed in metres per second. Raised from 1.5 to 1.7 after playtest #1.")]
        [Min(0f)] public float WalkSpeed = 1.7f;

        /// <summary>Sprint speed as a multiple of <see cref="WalkSpeed"/>.</summary>
        [Tooltip("Sprint speed as a multiple of the walk speed.")]
        [Min(1f)] public float SprintMultiplier = 1.6f;

        /// <summary>Seconds of sprint on a full breath. Sprinting is short on purpose: it has a cost.</summary>
        [Tooltip("Seconds of sprint on a full breath.")]
        [Min(0.1f)] public float SprintSeconds = 3f;

        /// <summary>Seconds Bauica is out of breath (no sprint) after using the whole breath.</summary>
        [Tooltip("Seconds Bauica is out of breath after using the whole breath. No sprint during this time.")]
        [Min(0f)] public float BreathlessSeconds = 3f;

        /// <summary>Seconds to refill a full breath while not sprinting.</summary>
        [Tooltip("Seconds to refill a full breath while not sprinting.")]
        [Min(0.1f)] public float BreathRefillSeconds = 4f;

        /// <summary>Degrees of camera rotation per pixel of mouse movement.</summary>
        [Tooltip("Degrees of camera rotation per pixel of mouse movement.")]
        [Min(0f)] public float LookSensitivity = 0.08f;

        /// <summary>
        /// Browser build only: a mouse movement larger than this in one frame, in pixels, is ignored.
        /// Chrome's pointer lock sometimes reports a jump of hundreds of pixels, which snapped the view
        /// (Khelda, 1 Dec 2026, WebGL rc3: "arah pandangnya tiba-tiba berubah"). A real flick stays under it.
        /// 0 turns the filter off.
        /// </summary>
        [Tooltip("Browser build only: per-frame mouse movement above this many pixels is a pointer-lock glitch and is ignored. 0 = off.")]
        [Min(0f)] public float WebGLMaxLookDeltaPx = 300f;

        /// <summary>Lowest camera pitch in degrees (looking down is positive in Unity, so this is the upward limit).</summary>
        [Tooltip("Upward pitch limit in degrees.")]
        public float MinPitch = -80f;

        /// <summary>Highest camera pitch in degrees (the downward limit).</summary>
        [Tooltip("Downward pitch limit in degrees.")]
        public float MaxPitch = 80f;

        /// <summary>Camera height above the floor, in metres.</summary>
        [Tooltip("Camera height above the floor, in metres.")]
        [Min(0f)] public float EyeHeight = 1.55f;

        /// <summary>Downward acceleration in metres per second squared.</summary>
        [Tooltip("Downward acceleration in metres per second squared.")]
        public float Gravity = -9.81f;
    }
}
