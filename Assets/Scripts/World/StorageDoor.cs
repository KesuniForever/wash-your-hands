using System;
using System.Collections;
using UnityEngine;
using WashYourHands.Interaction;
using WashYourHands.Items;
using WashYourHands.Night;
using WashYourHands.Audio;

namespace WashYourHands.World
{
    /// <summary>
    /// A hinged door in front of stored items: Bauica's locker with her bag (concept document:
    /// the bag holds her dark stock and the abortion pills), or the locked narcotics cabinet in
    /// the prescription-drug storeroom. Items inside are only reachable while it is open. When a
    /// camera watches it (CAM 01 on the locker), every opening is recorded. Leaving it open when
    /// going back to the counter is a trace.
    /// </summary>
    public sealed class StorageDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform _hinge;
        [SerializeField, Tooltip("Degrees around Y when open.")]
        private float _openAngle = -100f;
        [SerializeField, Min(0.05f)] private float _moveSeconds = 0.45f;
        [SerializeField] private ItemPickup[] _contents = new ItemPickup[0];
        [SerializeField] private AudioSource _sound;
        [SerializeField] private NightLedger _ledger;

        [Header("Prompts (localization keys)")]
        [SerializeField] private string _openPromptKey = "prompt.locker.open";
        [SerializeField] private string _closePromptKey = "prompt.locker.close";

        [Header("Camera (optional)")]
        [SerializeField] private RecLight _recLight;
        [SerializeField, Tooltip("Trace recorded by the camera on each opening; empty when no camera watches.")]
        private string _recordedTraceKey;

        [Header("Left open (optional)")]
        [SerializeField, Tooltip("Trace when Bauica returns to the counter with this still open; empty for none.")]
        private string _leftOpenTraceKey;

        private Quaternion _closed;
        private bool _busy;
        private bool _leftOpenCounted;
        private Func<bool> _lockedWhile;
        private string _lockedPromptKey;
        private Action _lockedTried;

        /// <summary>True while the door is open.</summary>
        public bool IsOpen { get; private set; }

        /// <inheritdoc />
        public string PromptKey => IsOpen ? _closePromptKey : Locked ? _lockedPromptKey : _openPromptKey;

        private bool Locked => _lockedWhile != null && _lockedWhile();

        /// <summary>
        /// Keeps the door shut while <paramref name="lockedWhile"/> is true (Day 2: Kate has no
        /// key to Bauica's locker). A click then shows <paramref name="promptKey"/> and only calls
        /// <paramref name="onTried"/>.
        /// </summary>
        public void SetLock(Func<bool> lockedWhile, string promptKey, Action onTried)
        {
            _lockedWhile = lockedWhile;
            _lockedPromptKey = promptKey;
            _lockedTried = onTried;
        }

        private void Awake()
        {
            if (_hinge != null) _closed = _hinge.localRotation;
            SetContentsReachable(false);
        }

        /// <inheritdoc />
        public void Interact(GameObject interactor)
        {
            if (_busy) return;
            if (!IsOpen && Locked)
            {
                _lockedTried?.Invoke();
                return;
            }

            PlayDoorSound(!IsOpen);
            StartCoroutine(Swing(!IsOpen));
        }

        /// <summary>Shuts the door at once, without recording (a new night starts).</summary>
        public void CloseNow()
        {
            StopAllCoroutines();
            _busy = false;
            if (_hinge != null) _hinge.localRotation = _closed;
            IsOpen = false;
            _leftOpenCounted = false;
            SetContentsReachable(false);
            if (_recLight != null) _recLight.Recording = false;
        }

        /// <summary>
        /// Opens the door at once for a cutscene shot (the busted ending shows the bag inside, Khelda's
        /// playtest no. 20): no sound, no trace, no CAM 01 record, the contents left out of reach.
        /// </summary>
        public void OpenNow()
        {
            StopAllCoroutines();
            _busy = false;
            if (_hinge != null) _hinge.localRotation = _closed * Quaternion.Euler(0f, _openAngle, 0f);
            IsOpen = true;
        }

        /// <summary>
        /// Called when Bauica returns to the counter. A door left open becomes a trace, once per opening.
        /// </summary>
        public void CheckLeftOpen()
        {
            if (!IsOpen || _leftOpenCounted || string.IsNullOrEmpty(_leftOpenTraceKey)) return;
            _leftOpenCounted = true;
            _ledger.AddTrace(_leftOpenTraceKey);
        }

        private IEnumerator Swing(bool open)
        {
            _busy = true;
            if (open) SetContentsReachable(true);

            Quaternion from = _hinge != null ? _hinge.localRotation : Quaternion.identity;
            Quaternion to = open ? _closed * Quaternion.Euler(0f, _openAngle, 0f) : _closed;
            float t = 0f;
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / _moveSeconds);
                if (_hinge != null) _hinge.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }

            IsOpen = open;
            _busy = false;

            if (open)
            {
                if (_recLight != null) _recLight.Recording = true;
                if (!string.IsNullOrEmpty(_recordedTraceKey)) _ledger.RecordCam01(_recordedTraceKey);
            }
            else
            {
                SetContentsReachable(false);
                _leftOpenCounted = false;
                if (_recLight != null) _recLight.Recording = false;
            }
        }

        // Sound pass (sfx-spec §2.5 int_locker_open / int_locker_close): separate open and close clips
        // from the audio catalog; the narcotics cabinet uses its own entries (pitch 0.85). The old
        // single _sound is the fallback when the catalog has no clip.
        private void PlayDoorSound(bool opening)
        {
            string prefix = _openPromptKey != null && _openPromptKey.StartsWith("prompt.cabinet") ? "int_cabinet_" : "int_locker_";
            Vector3 at = _sound != null ? _sound.transform.position : transform.position;
            if (GameSfx.Play(prefix + (opening ? "open" : "close"), at) == null && _sound != null) _sound.Play();
        }

        private void SetContentsReachable(bool reachable)
        {
            foreach (ItemPickup item in _contents)
            {
                // Items stay visible behind the door; they can only be clicked while it is open.
                if (item != null) item.SetReachable(reachable);
            }
        }
    }
}
