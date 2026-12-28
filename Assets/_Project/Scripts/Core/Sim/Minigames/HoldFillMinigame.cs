using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Template 2 — Hold-to-Fill / Target Line. `def.Rounds` fills (1–3) within one whole-run
    /// hard time limit of `def.DurationSeconds`.
    /// Each round: `PrimaryPress()` starts holding, `Tick` fills at `def.Speed` per second
    /// (Progress 0 → 1, clamped), `PrimaryRelease()` locks the fill. Band centre = `def.BandCenter`,
    /// half-width = `def.BandHalfWidth`; in band → quality 1.0; under the band →
    /// clamp01(Progress / (centre - halfWidth)) * 0.65; over the band →
    /// clamp01(1 - (Progress - (centre + halfWidth)) / (1 - (centre + halfWidth))) * 0.5.
    /// After a release the next round resets Progress to 0 and waits for a fresh press. If the
    /// hard limit expires, every round not yet released scores 0 (failed rounds) and the run ends.
    /// Releasing without holding and pressing while already holding are ignored.
    /// </summary>
    public sealed class HoldFillMinigame : MinigameBase
    {
        private const float UnderBandScale = 0.65f;
        private const float OverBandScale = 0.5f;
        private const float MinRate = 0.05f;
        private const float MinDuration = 0.05f;

        private int _rounds;
        private int _round;
        private float _duration;
        private float _centre;
        private float _halfWidth;
        private float _rate;
        private float _progress;
        private bool _holding;

        protected override int RoundTotal { get { return _rounds; } }
        protected override float TotalSeconds { get { return _duration; } }

        protected override void OnBegin(MinigameDef def, int seed)
        {
            _rounds = def.Rounds > 0 ? def.Rounds : 1;
            _round = 1;
            _duration = def.DurationSeconds > MinDuration ? def.DurationSeconds : MinDuration;
            _centre = MinigameRules.Clamp01(def.BandCenter);
            _halfWidth = MinigameRules.Clamp01(def.BandHalfWidth);
            _rate = def.Speed > MinRate ? def.Speed : MinRate;
            _progress = 0f;
            _holding = false;
        }

        protected override void OnTick(float dt)
        {
            float next = _elapsed + dt;
            if (next >= _duration)
            {
                // Hard time limit: every round not yet released scores 0.
                for (int r = _round; r <= _rounds; r++) RecordRound(0f);
                _holding = false;
                _elapsed = _duration;
                FinishRun(false);
                return;
            }
            _elapsed = next;
            if (_holding)
            {
                _progress += _rate * dt;
                if (_progress > 1f) _progress = 1f;
            }
        }

        protected override void OnPress()
        {
            if (_holding) return; // holding has already begun for this round
            _holding = true;
        }

        protected override void OnRelease()
        {
            if (!_holding) return; // release without a press: ignored
            _holding = false;
            float low = _centre - _halfWidth;
            float high = _centre + _halfWidth;
            float q;
            if (_progress >= low && _progress <= high)
            {
                q = 1f;
            }
            else if (_progress < low)
            {
                q = low > 0f ? MinigameRules.Clamp01(_progress / low) * UnderBandScale : 0f;
            }
            else
            {
                float overSpan = 1f - high;
                q = overSpan > 0f ? MinigameRules.Clamp01(1f - (_progress - high) / overSpan) * OverBandScale : 0f;
            }
            RecordRound(q);
            if (_round >= _rounds)
            {
                FinishRun(false);
            }
            else
            {
                _round++;
                _progress = 0f;
            }
        }

        protected override void FillSnapshot()
        {
            _snap.Round = _finished ? _rounds : _round;
            _snap.Progress = _progress;
            _snap.BandCenter = _centre;
            _snap.BandHalfWidth = _halfWidth;
            _snap.InBand = Abs(_progress - _centre) <= _halfWidth;
            _snap.ActiveIndex = -1;
            _snap.ItemCount = 0;
            _snap.Tell = 0;
        }
    }
}
