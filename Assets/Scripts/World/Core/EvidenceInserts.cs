using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>The thing an evidence line of the busted ending cuts to.</summary>
    public enum EvidenceShot
    {
        /// <summary>No thing of its own: the line stays on Bauica's face (T4).</summary>
        BauicaFace,
        /// <summary>The CCTV monitor in the back room, then the recorder's list of recordings.</summary>
        Cctv,
        /// <summary>Bauica's locker, open, the bag inside.</summary>
        BauicaLocker,
        /// <summary>Bauica's hands at the counter: what she still holds.</summary>
        BauicaHands,
        /// <summary>Kate's locker, open, the padlock off.</summary>
        KateLocker,
        /// <summary>The attendance book on the CCTV desk, then its printed page.</summary>
        AttendanceBook,
        /// <summary>The family's zip bag on the counter.</summary>
        Pouch,
        /// <summary>Gerald's face.</summary>
        Gerald,
    }

    /// <summary>
    /// Which shot each evidence line of the busted ending cuts to, and for how long (Khelda's playtest no. 20,
    /// 30 Nov 2026: "kalau CCTV diomongin, shot ke CCTV", "cut to cut, muka Bawika terus ... visualnya", approved
    /// "Setuju, kerjakan"). The keys are the evidence lines LastNightDirector reads out: Evidence() and the
    /// lines of what Gerald saw at the confrontation. A line with no thing of its own stays on Bauica.
    /// </summary>
    public static class EvidenceInserts
    {
        /// <summary>The shot for the evidence line <paramref name="key"/>.</summary>
        public static EvidenceShot For(string key) => key switch
        {
            "evidence.ln.footage" or "evidence.ln.seen_cctv" => EvidenceShot.Cctv,
            "evidence.ln.bag" or "evidence.ln.seen_locker" => EvidenceShot.BauicaLocker,
            "evidence.ln.bag_carried" or "evidence.ln.seen_bag" => EvidenceShot.BauicaHands,
            "evidence.ln.kate_locker" or "evidence.ln.seen_kate_locker" => EvidenceShot.KateLocker,
            "evidence.ln.attendance" => EvidenceShot.AttendanceBook,
            "evidence.ln.pouch" or "evidence.ln.seen_pouch" => EvidenceShot.Pouch,
            "evidence.ln.suspicion" => EvidenceShot.Gerald,
            _ => EvidenceShot.BauicaFace,
        };

        /// <summary>True for the documents: after a beat on the thing, the insert cuts on to its page.</summary>
        public static bool HasPage(EvidenceShot shot) => shot == EvidenceShot.Cctv || shot == EvidenceShot.AttendanceBook;

        /// <summary>
        /// How long the insert stays on the thing, then on its page. The whole insert lasts the line's reading
        /// time, at least <paramref name="minSeconds"/>. A document cuts to its page after
        /// <paramref name="pageAfter"/> seconds, or halfway through when the insert is shorter than twice that.
        /// </summary>
        public static (float onThing, float onPage) Split(EvidenceShot shot, float readingSeconds, float minSeconds, float pageAfter)
        {
            float total = Mathf.Max(readingSeconds, minSeconds);
            if (!HasPage(shot)) return (total, 0f);
            float onThing = Mathf.Min(pageAfter, total * 0.5f);
            return (onThing, total - onThing);
        }
    }
}
