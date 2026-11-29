using System.Collections;
using UnityEngine;
using WashYourHands.World;

namespace WashYourHands.Prototype
{
    /// <summary>
    /// The busted ending's evidence, cut to cut (Khelda's playtest no. 20, 30 Nov 2026, approved "Setuju,
    /// kerjakan"): each line cuts to the thing it names, the camera pushing in slowly, a document going on to
    /// its page (the recorder's list, the attendance page), then back to Bauica's face (T4) before the next.
    /// A line with no thing of its own stays on her face. Which shot goes with which line:
    /// <see cref="EvidenceInserts"/>. Also the attendance book's printed pages, shown when the book is opened.
    /// </summary>
    public sealed partial class LastNightDirector
    {
        [Header("Evidence inserts (busted ending, playtest no. 20)")]
        [SerializeField, Tooltip("The CCTV monitor in the back room; then the recorder's list of recordings.")]
        private Transform _insertCctv;
        [SerializeField, Tooltip("Bauica's locker, the door opened for the shot, the bag inside.")]
        private Transform _insertBauicaLocker;
        [SerializeField, Tooltip("Bauica's hands at the counter: what she still holds.")]
        private Transform _insertBauicaHands;
        [SerializeField, Tooltip("Kate's locker, open.")]
        private Transform _insertKateLocker;
        [SerializeField, Tooltip("The attendance book on the CCTV desk; then its printed page.")]
        private Transform _insertAttendance;
        [SerializeField, Tooltip("The family's zip bag on the counter.")]
        private Transform _insertPouch;
        [SerializeField, Tooltip("Gerald's face.")]
        private Transform _insertGerald;
        [SerializeField, Min(0.5f), Tooltip("Seconds an insert lasts at least, however short its line.")]
        private float _insertMinSeconds = 2.5f;
        [SerializeField, Min(0.2f), Tooltip("Seconds on a document before the cut to its page.")]
        private float _insertPageAfter = 1.4f;
        [SerializeField, Min(0f), Tooltip("Seconds back on Bauica's face (T4) after each insert.")]
        private float _insertReactionSeconds = 1.1f;
        [SerializeField, Min(0f), Tooltip("Metres the camera pushes in along its forward over an insert (no static shots, Khelda 14 Nov 2026).")]
        private float _insertPushIn = 0.12f;

        [Header("Attendance book pages (playtest no. 20; production/art/props/scripts/gen_attendance_page.py)")]
        [SerializeField, Tooltip("The page as found: Monday night is Bauica's. Indonesian words.")]
        private Texture _attendancePage;
        [SerializeField, Tooltip("The page as found, English words.")]
        private Texture _attendancePageEn;
        [SerializeField, Tooltip("The page once Monday night reads Kate, the initials leaning. Indonesian words.")]
        private Texture _attendancePageAfter;
        [SerializeField, Tooltip("The page once Monday night reads Kate, English words.")]
        private Texture _attendancePageAfterEn;

        /// <summary>The attendance page in the game's language, before or after Monday night is rewritten (null when unset).</summary>
        private Texture AttendancePage(bool rewritten)
        {
            bool indonesian = _localizer != null && _localizer.Language == "id";
            Texture id = rewritten ? _attendancePageAfter : _attendancePage;
            Texture en = rewritten ? _attendancePageAfterEn : _attendancePageEn;
            return indonesian ? (id != null ? id : en) : (en != null ? en : id);
        }

        /// <summary>Reads one evidence line: on the thing it names, then a beat back on Bauica; or on her face only.</summary>
        private IEnumerator ReadEvidence(string key)
        {
            EvidenceShot shot = EvidenceInserts.For(key);
            Transform at = InsertAnchor(shot);
            float reading = _ui.ReadingSeconds(key);
            if (at == null || _endingCamera == null)
            {
                _ui.Say(string.Empty, key, reading + 1f);
                yield return Hold(reading);
                yield break;
            }

            var (onThing, onPage) = EvidenceInserts.Split(shot, reading, _insertMinSeconds, _insertPageAfter);
            PrepareInsert(shot);
            _ui.Say(string.Empty, key, onThing + onPage + _insertReactionSeconds);
            ShootFrom(at, _caughtFocalLength);
            Vector3 start = at.position;
            Vector3 end = at.position + at.forward * _insertPushIn;
            float total = onThing + onPage;
            for (float t = 0f; t < total && !_skipped; t += Time.deltaTime)
            {
                if (onPage > 0f && t >= onThing && !_ui.InsertShown) ShowInsertPage(shot);
                _endingCamera.transform.position = Vector3.Lerp(start, end, t / total);
                yield return null;
            }

            _ui.HideInsert();
            ShootFrom(_caughtCloseShot, _caughtFocalLength);
            yield return Hold(_insertReactionSeconds);
        }

        private Transform InsertAnchor(EvidenceShot shot) => shot switch
        {
            EvidenceShot.Cctv => _insertCctv,
            EvidenceShot.BauicaLocker => _insertBauicaLocker,
            EvidenceShot.BauicaHands => _insertBauicaHands,
            EvidenceShot.KateLocker => _insertKateLocker,
            EvidenceShot.AttendanceBook => _insertAttendance,
            EvidenceShot.Pouch => _insertPouch,
            EvidenceShot.Gerald => _insertGerald,
            _ => null,
        };

        /// <summary>Puts the thing in the state its line reads out: a locker the police opened, the zip bag on the counter.</summary>
        private void PrepareInsert(EvidenceShot shot)
        {
            switch (shot)
            {
                case EvidenceShot.BauicaLocker:
                    _bauicaLocker.OpenNow();
                    break;
                case EvidenceShot.KateLocker:
                    if (_kateLockerHinge != null) _kateLockerHinge.localRotation = Quaternion.Euler(0f, -100f, 0f);
                    break;
                case EvidenceShot.Pouch:
                    _pouch.gameObject.SetActive(true);
                    break;
            }
        }

        private void ShowInsertPage(EvidenceShot shot)
        {
            if (shot == EvidenceShot.Cctv && _cctvMonitor != null) _ui.ShowInsertRecordings(_cctvMonitor.Recordings);
            else if (shot == EvidenceShot.AttendanceBook && AttendancePage(_step3) is Texture page) _ui.ShowInsertPage(page);
        }
    }
}
