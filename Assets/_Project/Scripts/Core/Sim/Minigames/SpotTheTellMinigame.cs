using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Template 4 — Spot-the-Tell / Match. `def.ItemCount` items are judged one by one
    /// (Rounds == ItemCount when def.Rounds &lt;= 0 or &gt; ItemCount; the catalogue keeps them equal).
    /// Each judged item gets a deterministic Tell from (def.Id, seed): 0 (clean) about 60 % of the
    /// time, else 1 or 2 (suspicious tell categories) about 40 %. Round window =
    /// DurationSeconds / rounds.
    /// Correct decision — approve (`PrimaryPress()` or `Select(0)`) when Tell == 0, flag
    /// (`Select(1)`) when Tell &gt; 0 — scores 0.75 + 0.25 * (fraction of the window remaining).
    /// A wrong decision or a timeout scores 0 and counts a failed round. Any other Select index
    /// is ignored. Overall Quality = mean of the judgements.
    /// </summary>
    public sealed class SpotTheTellMinigame : MinigameBase
    {
        private const float BaseQuality = 0.75f;
        private const float SpeedBonus = 0.25f;
        private const int CleanPercent = 60;
        private const int TellCategories = 2;
        private const int DefaultItemCount = 4;
        private const float MinDuration = 0.05f;

        private int _itemCount;
        private int _rounds;
        private int _round;
        private float _window;
        private float _roundStart;
        private int[] _tells = new int[1];

        protected override int RoundTotal { get { return _rounds; } }
        protected override float TotalSeconds { get { return _rounds * _window; } }

        protected override void OnBegin(MinigameDef def, int seed)
        {
            int fallbackItems = def.Rounds > 0 ? def.Rounds : DefaultItemCount;
            _itemCount = def.ItemCount > 0 ? def.ItemCount : fallbackItems;
            int judged = def.Rounds <= 0 || def.Rounds > _itemCount ? _itemCount : def.Rounds;
            _rounds = judged > 0 ? judged : 1;
            float duration = def.DurationSeconds > MinDuration ? def.DurationSeconds : MinDuration;
            _window = duration / _rounds;
            _round = 1;
            _roundStart = 0f;
            _tells = new int[_rounds];
            DeterministicRng rng = DeterministicRng.Create(def.Id ?? "", seed, MinigameSalts.SpotTheTellTells);
            for (int i = 0; i < _rounds; i++)
            {
                int roll = rng.NextInt(100);
                if (roll < CleanPercent)
                {
                    _tells[i] = 0;
                }
                else
                {
                    _tells[i] = 1 + rng.NextInt(TellCategories);
                }
            }
        }

        protected override void OnTick(float dt)
        {
            float boundary = _round * _window;
            float next = _elapsed + dt;
            if (next >= boundary)
            {
                RecordRound(0f);
                _elapsed = boundary;
                if (_round >= _rounds)
                {
                    FinishRun(false);
                }
                else
                {
                    _round++;
                    _roundStart = _elapsed;
                }
                return;
            }
            _elapsed = next;
        }

        protected override void OnPress()
        {
            Decide(0); // PrimaryPress = approve
        }

        protected override void OnSelect(int index)
        {
            if (index != 0 && index != 1) return; // 0 = approve, 1 = flag; anything else is ignored
            Decide(index);
        }

        private void Decide(int decision)
        {
            int tell = _tells[_round - 1];
            bool correct = decision == 0 ? tell == 0 : tell > 0;
            float q = 0f;
            if (correct)
            {
                float roundElapsed = _elapsed - _roundStart;
                if (roundElapsed < 0f) roundElapsed = 0f;
                float remainingFraction = MinigameRules.Clamp01(1f - roundElapsed / _window);
                q = BaseQuality + SpeedBonus * remainingFraction;
            }
            RecordRound(q);
            Advance();
        }

        private void Advance()
        {
            if (_round >= _rounds)
            {
                FinishRun(false);
            }
            else
            {
                _round++;
                _roundStart = (_round - 1) * _window;
                _elapsed = _roundStart; // the next item starts with a full window
            }
        }

        protected override void FillSnapshot()
        {
            _snap.Round = _round;
            float roundElapsed = _finished ? _window : _elapsed - _roundStart;
            _snap.Progress = MinigameRules.Clamp01(roundElapsed / _window);
            _snap.BandCenter = 0f;
            _snap.BandHalfWidth = 0f;
            _snap.InBand = false;
            _snap.ActiveIndex = _round - 1;
            _snap.ItemCount = _itemCount;
            _snap.Tell = _tells[_round - 1];
        }
    }
}
