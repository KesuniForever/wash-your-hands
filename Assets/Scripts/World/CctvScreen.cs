using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// The back-room CCTV monitor's own screen: the recorder's live view, CAM 01 (back room) and
    /// CAM 02 (terrace) beside the two dead channels (Khelda's playtest no. 3, 29 Nov 2026: the
    /// monitor was black next to the lit PC screen, "setidaknya mirip2 layar komputer yang
    /// sebelah"). The feeds draw a few frames a second, only while the viewer is near and can see
    /// the screen; while the close-up is open its cameras already run, so this one waits. The REC
    /// dots blink once a second (under the 3 Hz flash limit).
    /// </summary>
    public sealed class CctvScreen : MonoBehaviour
    {
        [SerializeField, Tooltip("The CCTV monitor this screen belongs to (its close-up runs the cameras itself).")]
        private CctvMonitor _monitor;
        [SerializeField, Tooltip("The cameras whose feeds the screen shows (their render textures are on the feed panes).")]
        private Camera[] _cameras = new Camera[0];
        [SerializeField, Tooltip("The screen's background: the feeds only run while it is in view.")]
        private Renderer _screen;
        [SerializeField, Tooltip("The blinking REC dots.")]
        private Renderer[] _recDots = new Renderer[0];
        [SerializeField, Min(0f), Tooltip("Feed frames a second (CCTV stutter; 0 stops the feeds).")]
        private float _fps = 8f;
        [SerializeField, Min(0.5f), Tooltip("Farthest the viewer can be for the feeds to run (m).")]
        private float _range = 7f;
        [SerializeField, Min(0.1f), Tooltip("One REC blink, on and off (s).")]
        private float _blink = 1f;

        private float _lastDrawn = float.NegativeInfinity;

        private void Update()
        {
            bool on = CctvFeedClock.RecDotOn(Time.time, _blink);
            foreach (Renderer dot in _recDots)
                if (dot != null && dot.enabled != on) dot.enabled = on;

            Camera viewer = Camera.main;
            if (viewer == null || _screen == null) return;
            bool closeUp = _monitor != null && _monitor.Watching;
            float distance = Vector3.Distance(viewer.transform.position, _screen.transform.position);
            if (!CctvFeedClock.Wanted(closeUp, _screen.isVisible, distance, _range)) return;
            if (!CctvFeedClock.Due(Time.time, _lastDrawn, _fps)) return;

            _lastDrawn = Time.time;
            foreach (Camera cam in _cameras)
                if (cam != null && !cam.enabled && cam.targetTexture != null) cam.Render();
        }
    }
}
