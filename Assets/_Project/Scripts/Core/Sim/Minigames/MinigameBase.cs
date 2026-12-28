using System;

namespace Underlord.Core.Minigames
{
    /// <summary>Domain-separation salts for the deterministic minigame RNG streams (def.Id, seed, salt).</summary>
    internal static class MinigameSalts
    {
        public const int TimingBarBand = 7101;
        public const int ClickSortSequence = 7102;
        public const int SpotTheTellTells = 7103;
    }

    /// <summary>
    /// Shared engine-free state machine for the four minigame templates: running/finished flags,
    /// the dt clamp (0.25 s), input guards (everything is a no-op before Begin and after finish),
    /// round-quality bookkeeping (mean, perfect, failed), Cancel and Result assembly. Subclasses
    /// implement OnBegin / OnTick / OnPress / OnRelease / OnSelect / FillSnapshot.
    /// </summary>
    public abstract class MinigameBase : IMinigame
    {
        /// <summary>Largest dt one Tick() call may advance (a long frame never skips a whole round).</summary>
        public const float MaxTickStep = 0.25f;

        protected MinigameDef _def;
        protected MinigameSnapshot _snap;
        protected MinigameResult _res;
        protected bool _running;
        protected bool _finished;
        protected float _elapsed;
        protected float _qualitySum;
        protected int _perfectRounds;
        protected int _failedRounds;
        protected float _lastRoundQuality;

        protected MinigameBase()
        {
            _snap.ActiveIndex = -1;
        }

        public MinigameDef Def { get { return _def; } }
        public bool IsRunning { get { return _running; } }
        public bool IsFinished { get { return _finished; } }
        public MinigameSnapshot Snapshot { get { return _snap; } }
        public MinigameResult Result { get { return _res; } }

        /// <summary>Number of rounds the final quality is averaged over (the template's effective round count).</summary>
        protected abstract int RoundTotal { get; }

        /// <summary>Whole-run length in seconds (Snapshot.TimeRemaining = TotalSeconds - elapsed while running).</summary>
        protected abstract float TotalSeconds { get; }

        /// <summary>Initialise template fields from def + seed. Called after the base reset, before the first RefreshSnapshot.</summary>
        protected abstract void OnBegin(MinigameDef def, int seed);

        /// <summary>Advance by a clamped dt in (0, MaxTickStep].</summary>
        protected abstract void OnTick(float dt);

        /// <summary>PrimaryPress while running (default: ignored).</summary>
        protected virtual void OnPress()
        {
        }

        /// <summary>PrimaryRelease while running (default: ignored).</summary>
        protected virtual void OnRelease()
        {
        }

        /// <summary>Select(index) while running (default: ignored).</summary>
        protected virtual void OnSelect(int index)
        {
        }

        /// <summary>Fill the template-specific snapshot fields (Round, Progress, BandCenter, BandHalfWidth, InBand, ActiveIndex, ItemCount, Tell).</summary>
        protected abstract void FillSnapshot();

        /// <summary>
        /// Starts (or restarts) a run from def + seed, resetting every field and publishing the
        /// first snapshot. A null def is a no-op (state untouched).
        /// </summary>
        public void Begin(MinigameDef def, int seed)
        {
            if (def == null) return;
            _def = def;
            _running = true;
            _finished = false;
            _elapsed = 0f;
            _qualitySum = 0f;
            _perfectRounds = 0;
            _failedRounds = 0;
            _lastRoundQuality = 0f;
            _snap = new MinigameSnapshot();
            _snap.ActiveIndex = -1;
            _snap.Running = true;
            _res = new MinigameResult();
            OnBegin(def, seed);
            RefreshSnapshot();
        }

        /// <summary>Advances time. dt &lt;= 0 / NaN is ignored; dt is clamped to MaxTickStep (0.25 s). No-op unless running.</summary>
        public void Tick(float dt)
        {
            if (!_running || _finished) return;
            if (float.IsNaN(dt) || dt <= 0f) return;
            if (dt > MaxTickStep) dt = MaxTickStep;
            OnTick(dt);
            if (!_finished) RefreshSnapshot();
        }

        /// <summary>Primary action. No-op unless running.</summary>
        public void PrimaryPress()
        {
            if (!_running || _finished) return;
            OnPress();
            if (!_finished) RefreshSnapshot();
        }

        /// <summary>Release (HoldFill locks the fill; other templates ignore it). No-op unless running.</summary>
        public void PrimaryRelease()
        {
            if (!_running || _finished) return;
            OnRelease();
            if (!_finished) RefreshSnapshot();
        }

        /// <summary>Select an index (ClickSort slot / SpotTheTell 0 approve, 1 flag). No-op unless running.</summary>
        public void Select(int index)
        {
            if (!_running || _finished) return;
            OnSelect(index);
            if (!_finished) RefreshSnapshot();
        }

        /// <summary>Ends the run as cancelled: IsFinished true, Result.Cancelled true, Quality 0, Success false. No-op unless running.</summary>
        public void Cancel()
        {
            if (!_running || _finished) return;
            FinishRun(true);
        }

        /// <summary>Returns the current Result (default before a finish, the final verdict after). Pure read.</summary>
        public MinigameResult SubmitResult()
        {
            return _res;
        }

        /// <summary>Records one resolved round (clamped 0..1): adds to the mean and tracks last / perfect (1.0) / failed (0).</summary>
        protected void RecordRound(float quality)
        {
            float q = MinigameRules.Clamp01(quality);
            _qualitySum += q;
            _lastRoundQuality = q;
            if (q >= 1f) _perfectRounds++;
            if (q <= 0f) _failedRounds++;
        }

        /// <summary>Ends the run, fills Result from the accumulated rounds and publishes the final snapshot. Idempotent.</summary>
        protected void FinishRun(bool cancelled)
        {
            if (_finished) return;
            _running = false;
            _finished = true;
            float quality = 0f;
            if (!cancelled && RoundTotal > 0) quality = MinigameRules.Clamp01(_qualitySum / RoundTotal);
            _res.DefId = _def != null ? (_def.Id ?? "") : "";
            _res.Quality = quality;
            _res.Success = !cancelled && quality >= MinigameRules.SuccessThreshold;
            _res.Cancelled = cancelled;
            _res.ElapsedSeconds = _elapsed;
            _res.PerfectRounds = _perfectRounds;
            _res.FailedRounds = _failedRounds;
            _res.HeatRisk = _def != null ? _def.HeatRisk : 0f;
            RefreshSnapshot();
        }

        /// <summary>Recomputes the snapshot: common time fields, then the template's FillSnapshot.</summary>
        protected void RefreshSnapshot()
        {
            if (_def == null) return;
            _snap.Running = _running;
            _snap.Finished = _finished;
            _snap.ElapsedSeconds = _elapsed;
            float remaining = TotalSeconds - _elapsed;
            _snap.TimeRemaining = _finished || remaining < 0f ? 0f : remaining;
            _snap.Rounds = RoundTotal;
            _snap.LastRoundQuality = _lastRoundQuality;
            FillSnapshot();
        }

        protected static float Abs(float value)
        {
            return value < 0f ? -value : value;
        }
    }
}
