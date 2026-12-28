using System;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// Template 3 — Quick Click / Drag Sort. `def.ItemCount` slots (ItemCount field on the def;
    /// default 4) and `def.Rounds` picks. Each round lights one slot (ActiveIndex) from a
    /// deterministic sequence drawn at Begin from (def.Id, seed) that never repeats the same
    /// index twice in a row when ItemCount &gt; 1. Round window = DurationSeconds / Rounds.
    /// `PrimaryPress()` (picks the lit slot) or `Select(ActiveIndex)` → quality
    /// 0.75 + 0.25 * (fraction of the round window still remaining), so an instant pick is 1.0.
    /// `Select(i != ActiveIndex)` → quality 0 and a failed round; an out-of-range index is
    /// ignored. Window expiry → quality 0 and a failed round. Overall Quality = mean.
    /// </summary>
    public sealed class ClickSortMinigame : MinigameBase
    {
        private const float BaseQuality = 0.75f;
        private const float SpeedBonus = 0.25f;
        private const int DefaultItemCount = 4;
        private const float MinDuration = 0.05f;

        private int _itemCount;
        private int _rounds;
        private int _round;
        private float _window;
        private float _roundStart;
        private int[] _sequence = new int[1];

        protected override int RoundTotal { get { return _rounds; } }
        protected override float TotalSeconds { get { return _rounds * _window; } }

        protected override void OnBegin(MinigameDef def, int seed)
        {
            _itemCount = def.ItemCount > 0 ? def.ItemCount : DefaultItemCount;
            _rounds = def.Rounds > 0 ? def.Rounds : 1;
            float duration = def.DurationSeconds > MinDuration ? def.DurationSeconds : MinDuration;
            _window = duration / _rounds;
            _round = 1;
            _roundStart = 0f;
            _sequence = new int[_rounds];
            DeterministicRng rng = DeterministicRng.Create(def.Id ?? "", seed, MinigameSalts.ClickSortSequence);
            int prev = -1;
            for (int i = 0; i < _rounds; i++)
            {
                int pick = rng.NextInt(_itemCount);
                if (_itemCount > 1 && pick == prev)
                {
                    // No slot twice in a row: step forward by 1..ItemCount-1 (still deterministic).
                    pick = (pick + 1 + rng.NextInt(_itemCount - 1)) % _itemCount;
                }
                _sequence[i] = pick;
                prev = pick;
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
            PickCorrect();
        }

        protected override void OnSelect(int index)
        {
            if (index < 0 || index >= _itemCount) return; // not a slot: ignored
            if (index == _sequence[_round - 1])
            {
                PickCorrect();
            }
            else
            {
                RecordRound(0f);
                Advance();
            }
        }

        private void PickCorrect()
        {
            // Exact round-local elapsed: _roundStart is stored as the same float that _elapsed was set to in
            // Advance(), so a press at the very start of a round reads exactly 0 (no FMA re-multiply residual).
            float roundElapsed = _elapsed - _roundStart;
            if (roundElapsed < 0f) roundElapsed = 0f;
            float remainingFraction = MinigameRules.Clamp01(1f - roundElapsed / _window);
            RecordRound(BaseQuality + SpeedBonus * remainingFraction);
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
                _elapsed = _roundStart; // the next round starts with a full window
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
            _snap.ActiveIndex = _sequence[_round - 1];
            _snap.ItemCount = _itemCount;
            _snap.Tell = 0;
        }
    }
}
