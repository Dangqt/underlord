using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// The four reusable minigame templates (T-067): every one of the 32 money-making minigames
    /// (28 T-067 defs + 4 Contraband defs of L5) is one of these driven by a <see cref="MinigameDef"/>.
    ///   TimingBar   tap when the ping-pong needle crosses the sweet band
    ///   HoldFill    hold to fill to the target line, release in the band
    ///   ClickSort   pick the lit slot before the round window closes
    ///   SpotTheTell approve a clean item or flag a suspicious one before the window closes
    /// </summary>
    public enum MinigameTemplate
    {
        TimingBar = 0,
        HoldFill = 1,
        ClickSort = 2,
        SpotTheTell = 3
    }

    /// <summary>
    /// The money-making schemes. The 32-def minigame catalog is spread across all eight (4 each:
    /// Alcohol..Brothel were the 28 T-067 defs; Contraband = 7 is the L5 4th vertical — the chop
    /// shop — with its own 4 defs, the Chop Bench chain). None = -1 is the "no scheme" tag
    /// (neutral catalog content such as a diner or an HQ does not run a scheme). Real schemes
    /// keep values 0..7.
    /// </summary>
    public enum MoneyScheme
    {
        None = -1,
        Alcohol = 0,
        Bud = 1,
        Gambling = 2,
        PackOpening = 3,
        Protection = 4,
        Vape = 5,
        Brothel = 6,
        Contraband = 7
    }

    /// <summary>
    /// Content definition of one minigame (plain data, not saved). The catalogue
    /// (<see cref="MinigameCatalog"/>) holds 32 of these in a read-only list; treat the instances
    /// as immutable.
    ///
    /// Field notes:
    ///   Speed             difficulty curve (TimingBar needle sweeps/s, HoldFill fill rate/s;
    ///                     ClickSort/SpotTheTell only display a nominal value — their window is
    ///                     DurationSeconds / Rounds)
    ///   BandHalfWidth     normalised 0..1 (TimingBar / HoldFill sweet band half-width)
    ///   BandCenter        normalised 0..1 (HoldFill target line; TimingBar round-1 sweet-spot
    ///                     centre — later TimingBar rounds vary it deterministically in 0.3..0.7)
    ///   HeatRisk          0..1: how much Heat a failure risks (see MinigameRules.HeatPenalty)
    ///   ItemCount         EXTRA field (not in the original contract list; the contract's list
    ///                     omitted it): ClickSort slots (3..6) and SpotTheTell items (4..5).
    ///                     ClickSort: Rounds = picks, ItemCount = slots. SpotTheTell: Rounds ==
    ///                     ItemCount in the catalogue. 0 = template default (ClickSort 4,
    ///                     SpotTheTell = Rounds).
    /// </summary>
    public sealed class MinigameDef
    {
        public string Id = "";
        public MoneyScheme Scheme = MoneyScheme.Alcohol;
        public MinigameTemplate Template = MinigameTemplate.TimingBar;
        public string DisplayName = "";
        public string Verb = "";
        public string Flavor = "";
        public float DurationSeconds = 6f;
        public int Rounds = 1;
        public float Speed = 1f;
        public float BandHalfWidth = 0.1f;
        public float BandCenter = 0.5f;
        public float HeatRisk = 0f;
        public string PrimaryHint = "";
        public string IconKey = "";
        public string SfxIn = "";
        public string SfxOut = "";
        public int ItemCount = 0;

        public MinigameDef()
        {
        }
    }

    /// <summary>
    /// Read-only view of a minigame for the presenter / HUD (value type: take a copy with
    /// <c>IMinigame.Snapshot</c>). All timings are real seconds of <c>Tick(dt)</c> time.
    /// Before Begin(): Running/Finished false, Round 0, Rounds 0, ActiveIndex -1.
    /// After a finish/cancel: Running false, Finished true, TimeRemaining 0.
    /// </summary>
    public struct MinigameSnapshot
    {
        public bool Running;
        public bool Finished;
        public float ElapsedSeconds;
        public float TimeRemaining;
        /// <summary>1-based current round (0 before Begin). For SpotTheTell this is the item being judged.</summary>
        public int Round;
        public int Rounds;
        /// <summary>TimingBar: needle 0..1. HoldFill: fill 0..1. ClickSort/SpotTheTell: current round time fraction 0..1.</summary>
        public float Progress;
        public float BandCenter;
        public float BandHalfWidth;
        /// <summary>True iff |Progress - BandCenter| &lt;= BandHalfWidth (TimingBar/HoldFill always false for ClickSort/SpotTheTell).</summary>
        public bool InBand;
        /// <summary>ClickSort/SpotTheTell: lit target index (0..ItemCount-1) / current item index; else -1.</summary>
        public int ActiveIndex;
        /// <summary>ClickSort/SpotTheTell: slot/item count; else 0.</summary>
        public int ItemCount;
        /// <summary>SpotTheTell: 0 = clean/approve, 1..2 = suspicious tell category for the current item; else 0.</summary>
        public int Tell;
        /// <summary>0..1 quality of the last completed round (0 before any round has completed).</summary>
        public float LastRoundQuality;
    }

    /// <summary>Outcome of one finished (or cancelled) minigame run. Before a finish all fields are default.</summary>
    public struct MinigameResult
    {
        public string DefId;
        /// <summary>0..1 final quality (mean of the round qualities; 0 when cancelled).</summary>
        public float Quality;
        /// <summary>Quality &gt;= MinigameRules.SuccessThreshold (0.5) and not cancelled.</summary>
        public bool Success;
        public bool Cancelled;
        public float ElapsedSeconds;
        public int PerfectRounds;
        public int FailedRounds;
        public float HeatRisk;

        /// <summary>True once the run has a verdict (Success, Cancelled, or failed).</summary>
        public bool IsDecided
        {
            get { return Success || Cancelled; }
        }
    }

    /// <summary>
    /// One running minigame instance. Engine-free and deterministic: the same def + seed + input
    /// timeline always produces the same snapshots and result. Drive it from the presenter:
    /// <c>Begin(def, seed)</c> → <c>Tick(dt)</c> every frame → <c>PrimaryPress()</c> /
    /// <c>PrimaryRelease()</c> / <c>Select(index)</c> from input → read <c>Snapshot</c>; when
    /// <c>IsFinished</c> read <c>Result</c>. Tick dt is clamped to 0.25 s; every method is a no-op
    /// before Begin and after finish (except Begin, which starts a fresh run on the same instance).
    /// </summary>
    public interface IMinigame
    {
        MinigameDef Def { get; }
        bool IsRunning { get; }
        bool IsFinished { get; }
        MinigameSnapshot Snapshot { get; }
        MinigameResult Result { get; }

        /// <summary>Starts (or restarts) a run. A null def is a no-op; otherwise all state resets.</summary>
        void Begin(MinigameDef def, int seed);
        /// <summary>Advances time by dt seconds (clamped to 0.25 s; dt &lt;= 0 or NaN is ignored). No-op unless running.</summary>
        void Tick(float dt);
        /// <summary>TimingBar: hit. HoldFill: start holding. ClickSort: pick ActiveIndex (correct). SpotTheTell: approve (choose 0).</summary>
        void PrimaryPress();
        /// <summary>HoldFill: release (locks the fill). Ignored by the other templates.</summary>
        void PrimaryRelease();
        /// <summary>ClickSort: pick slot index (correct iff == ActiveIndex). SpotTheTell: 0 = approve, 1 = flag/reject.</summary>
        void Select(int index);
        /// <summary>Ends the run with Result.Cancelled = true and Quality 0. No-op before Begin or after finish.</summary>
        void Cancel();
        /// <summary>
        /// Convenience for a runner/presenter that submits on finish: returns the same value as
        /// Result (default before a finish). Pure read — never mutates state and never touches
        /// GameManager (the runner applies MinigameRules.HeatPenalty / HeatRelief itself).
        /// </summary>
        MinigameResult SubmitResult();
    }
}
