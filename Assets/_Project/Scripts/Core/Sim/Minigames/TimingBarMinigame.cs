using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Template 1 — Timing Bar / Needle. `def.Rounds` hits (one per round).
    /// The needle ping-pongs 0 → 1 → 0 at `def.Speed` sweeps per second and restarts at 0 each
    /// round. Round 1's sweet band is `def.BandCenter`; later rounds pick a deterministic centre
    /// in [0.3, 0.7] from (def.Id, seed). Half-width = `def.BandHalfWidth`.
    /// Round window = max(0.9 s, 2 / max(0.2, Speed)) — one full sweep, so the needle crosses the
    /// band twice per round; if the window elapses with no press the round scores 0 and counts a
    /// failed round.
    /// `PrimaryPress()`: quality 1.0 when |needle - centre| &lt;= half-width, else
    /// clamp01(1 - (dist - halfWidth) / 0.40) * 0.6. PerfectRounds++ when 1.0; FailedRounds++
    /// when 0. Overall Quality = mean of the round qualities. Deterministic from (def, seed).
    /// </summary>
    public sealed class TimingBarMinigame : MinigameBase
    {
        private const float MinCentre = 0.3f;
        private const float MaxCentre = 0.7f;
        private const int CentreSteps = 400;           // 0.3 + 0.4 * (0..400)/400 = 0.30..0.70
        private const float MinSpeed = 0.2f;
        private const float MinWindowSeconds = 0.9f;
        private const float NearMissRange = 0.40f;     // distance past the band edge that scores 0
        private const float NearMissScale = 0.6f;      // best near-miss quality

        private int _rounds;
        private int _round;
        private float _window;
        private float _speed;
        private float _halfWidth;
        private float[] _centres = new float[1];

        protected override int RoundTotal { get { return _rounds; } }
        protected override float TotalSeconds { get { return _rounds * _window; } }

        protected override void OnBegin(MinigameDef def, int seed)
        {
            _rounds = def.Rounds > 0 ? def.Rounds : 1;
            _speed = def.Speed > MinSpeed ? def.Speed : MinSpeed;
            _window = 2f / _speed;
            if (_window < MinWindowSeconds) _window = MinWindowSeconds;
            _halfWidth = MinigameRules.Clamp01(def.BandHalfWidth);
            _round = 1;
            _centres = new float[_rounds];
            _centres[0] = MinigameRules.Clamp01(def.BandCenter);
            DeterministicRng rng = DeterministicRng.Create(def.Id ?? "", seed, MinigameSalts.TimingBarBand);
            for (int i = 1; i < _rounds; i++)
            {
                _centres[i] = MinCentre + (MaxCentre - MinCentre) * (rng.NextInt(CentreSteps + 1) / (float)CentreSteps);
            }
        }

        protected override void OnTick(float dt)
        {
            float boundary = _round * _window; // end of the current round
            float next = _elapsed + dt;
            if (next >= boundary)
            {
                // The round window elapsed with no press: quality 0, failed round, next round.
                RecordRound(0f);
                _elapsed = boundary;
                if (_round >= _rounds)
                {
                    FinishRun(false);
                }
                else
                {
                    _round++;
                }
                return;
            }
            _elapsed = next;
        }

        protected override void OnPress()
        {
            float p = Needle();
            float c = _centres[_round - 1];
            float dist = Abs(p - c);
            float q;
            if (dist <= _halfWidth)
            {
                q = 1f;
            }
            else
            {
                q = MinigameRules.Clamp01(1f - (dist - _halfWidth) / NearMissRange) * NearMissScale;
            }
            RecordRound(q);
            if (_round >= _rounds)
            {
                FinishRun(false);
            }
            else
            {
                _round++;
                _elapsed = (_round - 1) * _window; // the next round starts with the needle at 0
            }
        }

        protected override void FillSnapshot()
        {
            int round = _finished ? _rounds : _round;
            _snap.Round = round;
            _snap.Progress = Needle();
            _snap.BandCenter = _centres[round - 1];
            _snap.BandHalfWidth = _halfWidth;
            _snap.InBand = Abs(_snap.Progress - _snap.BandCenter) <= _halfWidth;
            _snap.ActiveIndex = -1;
            _snap.ItemCount = 0;
            _snap.Tell = 0;
        }

        /// <summary>Current needle position 0..1 (triangle wave of the sweeps since the round started).</summary>
        private float Needle()
        {
            float t = _elapsed - (_round - 1) * _window;
            if (t < 0f) t = 0f;
            if (t > _window) t = _window;
            float phase = _speed * t;
            float m = phase % 2f;
            if (m < 0f) m += 2f;
            return m <= 1f ? m : 2f - m;
        }
    }
}
