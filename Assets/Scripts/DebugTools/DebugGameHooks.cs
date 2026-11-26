#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Text;
using UnityEngine;
using WashYourHands.Night;
using WashYourHands.Player;
using WashYourHands.Prototype;
using WashYourHands.UI;
using Object = UnityEngine.Object;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// The debug menu's handle on the running game: finds the directors, the UI, the ledger and
    /// the player in the loaded scene, and turns menu buttons into calls on their own methods
    /// (the same path F6/F7/F8 use), never a copy of their flow. Editor and development builds only.
    /// </summary>
    internal sealed class DebugGameHooks
    {
        /// <summary>The intro cutscene, or null.</summary>
        public IntroDirector Intro { get; private set; }

        /// <summary>Night 1, which also owns the part jumps; null in a scene without the game.</summary>
        public Night1Director Night1 { get; private set; }

        /// <summary>Day 2, or null.</summary>
        public Day2Director Day2 { get; private set; }

        /// <summary>Night 2, or null.</summary>
        public Night2Director Night2 { get; private set; }

        /// <summary>The last night and the endings, or null.</summary>
        public LastNightDirector LastNight { get; private set; }

        /// <summary>The prototype UI, or null.</summary>
        public PrototypeUI Ui { get; private set; }

        /// <summary>What the night recorded against Bauica, or null.</summary>
        public NightLedger Ledger { get; private set; }

        /// <summary>The first-person player, or null.</summary>
        public FirstPersonController Player { get; private set; }

        /// <summary>True when the loaded scene runs the game (Night 1 owns the jumps).</summary>
        public bool HasGame => Night1 != null;

        /// <summary>Finds everything again (after a scene load).</summary>
        public void Find()
        {
            Intro = Find<IntroDirector>();
            Night1 = Find<Night1Director>();
            Day2 = Find<Day2Director>();
            Night2 = Find<Night2Director>();
            LastNight = Find<LastNightDirector>();
            Ui = Find<PrototypeUI>();
            Ledger = Find<NightLedger>();
            Player = Find<FirstPersonController>();
        }

        private static T Find<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

        // ------------------------------------------------------------------ reading

        /// <summary>The cutscene the directors report now.</summary>
        public DebugScene DetectScene() => SceneDetector.FromBeats(
            Intro != null && Intro.Running,
            Day2 != null ? Day2.Beat : null,
            LastNight != null ? LastNight.Beat : null);

        /// <summary>True while a monologue (black screen, typed lines, shift card) holds the screen.</summary>
        public bool MonologueActive => Ui != null && Ui.MonologueActive;

        /// <summary>True when the player can act: not held by a script, no cutscene, no monologue, or a panel waits for input.</summary>
        public bool PlayerMustAct =>
            Ui != null && (Ui.PanelOpen ||
                           (Player != null && !Player.InScriptedView && !Ui.DebugCinematic && !Ui.MonologueActive));

        /// <summary>Every director's beat on one line, for the stats and the bug report.</summary>
        public string BeatsLine()
        {
            return "Malam 1: " + (Night1 != null ? Night1.DebugBeat : "—") +
                   " | Siang 2: " + (Day2 != null ? Day2.Beat : "—") +
                   " | Malam 2: " + (Night2 != null ? Night2.Beat : "—") +
                   " | Malam terakhir: " + (LastNight != null ? LastNight.Beat : "—");
        }

        // ------------------------------------------------------------------ jumps

        /// <summary>Stops every part (as F6/F7/F8 do) and runs <paramref name="begin"/>. False without the game.</summary>
        public bool Jump(Action begin)
        {
            if (Night1 == null || begin == null) return false;
            if (Ui != null) Ui.StopMonologue();
            Night1.DebugJump(begin);
            return true;
        }

        /// <summary>Day 2 from its start (= F6).</summary>
        public bool JumpDay2() => Day2 != null && Jump(Day2.Begin);

        /// <summary>Day 2's cutscene on its own, then Night 2.</summary>
        public bool JumpDay2Cutscene() => Day2 != null && Jump(Day2.DebugPlayCutscene);

        /// <summary>Night 2 from its start (= F7).</summary>
        public bool JumpNight2() => Night2 != null && Jump(Night2.Begin);

        /// <summary>The last night from its start (= F8).</summary>
        public bool JumpLastNight() => LastNight != null && Jump(LastNight.Begin);

        /// <summary>The last night from a later point.</summary>
        public bool JumpLastNight(LastNightDirector.DebugStart start) =>
            LastNight != null && Jump(() => LastNight.DebugBegin(start));

        /// <summary>A morning ending straight away.</summary>
        public bool JumpEnding(LastNightDirector.DebugEnding ending) =>
            LastNight != null && Jump(() => LastNight.DebugPlayEnding(ending));

        // ------------------------------------------------------------------ cutscenes

        /// <summary>
        /// Skips <paramref name="scene"/> the way its own director would (the hold-to-skip flag), or
        /// clicks a monologue on. False when the scene has no skip (the menu fast-forwards instead).
        /// </summary>
        public bool TrySkip(DebugScene scene)
        {
            if (MonologueActive)
            {
                Ui.AdvanceMonologue();
                return true;
            }

            bool cinematic = Ui != null && Ui.DebugCinematic;
            switch (scene)
            {
                case DebugScene.Intro:
                    if (Intro == null || !Intro.Running) return false;
                    Intro.DebugSkip();
                    return true;
                case DebugScene.Day2Cutscene:
                    if (Day2 == null || !cinematic) return false;
                    Day2.DebugSkip();
                    return true;
                case DebugScene.EndingCaught:
                case DebugScene.EndingConfront:
                case DebugScene.EndingEscaped:
                case DebugScene.EndingConfessed:
                    if (LastNight == null || !cinematic) return false;
                    LastNight.DebugSkip();
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------ story state

        /// <summary>Owner suspicion now (0 without the game).</summary>
        public int Suspicion => Ledger != null ? Ledger.OwnerSuspicion : 0;

        /// <summary>
        /// Sets the owner's suspicion to <paramref name="value"/> (never below 0): reasons are
        /// dropped from the end, or <paramref name="reasonKey"/> is added, one per point.
        /// </summary>
        public void SetSuspicion(int value, string reasonKey)
        {
            value = Mathf.Max(0, value);
            Edit(s =>
            {
                while (s.Reasons.Count > value) s.Reasons.RemoveAt(s.Reasons.Count - 1);
                while (s.Reasons.Count < value) s.Reasons.Add(reasonKey);
                s.Suspicion = value;
            });
        }

        /// <summary>Sets whether a remedy was sold at 5× (the Day 2 complaint and the Night 2 question follow from it).</summary>
        public void SetMarkup(bool charged) => Edit(s =>
        {
            s.Markup = charged;
            if (charged) s.Remedy = true;
        });

        /// <summary>Opens a morphine mismatch of <paramref name="units"/> (no documents faked), or clears it.</summary>
        public void SetMismatch(bool open, int units) => Edit(s =>
        {
            bool closed = s.Stock.Closed;
            var fresh = new StockDocuments();
            if (open) fresh.Take(Mathf.Max(1, units));
            s.Stock.CopyFrom(fresh);
            if (closed) s.Stock.Close();
        });

        /// <summary>Adds <paramref name="delta"/> lie stains (never below 0).</summary>
        public void AddLieStains(int delta) => Edit(s => s.LieStains = Mathf.Max(0, s.LieStains + delta));

        /// <summary>Adds <paramref name="delta"/> CAM 01 recordings of Bauica at her bag (never below 0).</summary>
        public void AddCam01(int delta) => Edit(s => s.Cam01 = Mathf.Max(0, s.Cam01 + delta));

        /// <summary>Clears everything the ledger recorded.</summary>
        public void ResetStory()
        {
            if (Ledger != null) Ledger.Restore(new NightLedger.State());
        }

        private void Edit(Action<NightLedger.State> change)
        {
            if (Ledger == null) return;
            NightLedger.State s = Ledger.Snapshot();
            change(s);
            Ledger.Restore(s);
        }

        // ------------------------------------------------------------------ report

        /// <summary>Ledger, beats and the player's position as text, for the stats and the bug report.</summary>
        public string StoryLines()
        {
            var sb = new StringBuilder();
            sb.AppendLine(BeatsLine());
            if (Ledger != null)
            {
                sb.Append("Kecurigaan ").Append(Ledger.OwnerSuspicion);
                if (LastNight != null) sb.Append(" (level ").Append(LastNight.DebugLevel).Append(')');
                sb.Append(" · 5×: ").Append(Ledger.MarkupCharged ? "ya" : "tidak")
                  .Append(" · selisih stok: ").Append(Ledger.Stock.MismatchOpen ? "ya" : "tidak")
                  .Append(" · noda ").Append(Ledger.LieStains)
                  .Append(" · CAM 01 ").Append(Ledger.Cam01Recordings)
                  .Append(" · jejak ").Append(Ledger.Traces.Count).AppendLine();
            }

            if (Player != null)
            {
                Vector3 p = Player.transform.position;
                sb.Append("Bauica (").Append(p.x.ToString("F2")).Append(", ").Append(p.y.ToString("F2")).Append(", ")
                  .Append(p.z.ToString("F2")).Append(") arah ").Append(Player.transform.eulerAngles.y.ToString("F0")).Append('°');
            }

            return sb.ToString();
        }
    }
}
#endif
