using System;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure decision rules for the alive-NPC presence layer driven by NpcCharacterPresenter (BCL
    /// only - no UnityEngine, no Core, no allocations, no clocks, no dice). Every method is a
    /// deterministic function of its arguments; the presenter owns the timers and transforms and
    /// feeds the numbers in, and CharacterWalkAnimator does the actual posing:
    ///
    ///   * Look-at hysteresis: start when the player is within 4.5 m, keep until 5.5 m, then
    ///     release (ShouldLookAt). The band stops boundary flicker while the player strafes.
    ///   * Greet: a wave on the rising edge of "player within 3.0 m" (exit at 3.4 m), at most once
    ///     per 20 s, never during dialogue or while another gesture is playing (IsNearForGreet,
    ///     ShouldGreet).
    ///   * Dialogue talk loop: while the NPC's DialogueRunner is open, a "talk" gesture every
    ///     1.4 s, phase-staggered per instance (TalkStaggerSeconds, OpenTalkSchedule, ShouldTalk,
    ///     NextTalkTime - catch-up is clamped so a long frame never fires a burst).
    ///   * Shop sale: the best presenter within 8 m of the sale point plays "sale" once - the
    ///     Shopkeeper preset (not a custom recipe / fixed model) has priority inside the range,
    ///     otherwise the nearest one wins, ties keep the incumbent (InSaleRange,
    ///     IsBetterSaleTarget, IsShopkeeperPreset).
    ///   * RetrySeconds: the slow probe cadence for re-resolving the player / dialogue runner /
    ///     sale points (never per-frame lookups).
    ///
    /// Planar distance is XZ only (same floor, ignore height), passed in as squared metres.
    /// </summary>
    public static class NpcPresenceRules
    {
        // ---- gesture kinds passed to CharacterWalkAnimator.PlayGesture
        /// <summary>Gesture kind for a completed shop sale.</summary>
        public const string SaleGestureKind = "sale";
        /// <summary>Gesture kind while this NPC is in dialogue.</summary>
        public const string TalkGestureKind = "talk";
        /// <summary>Gesture kind when the player first walks up to the NPC.</summary>
        public const string GreetGestureKind = "wave";

        // ---- look-at hysteresis (metres, planar)
        /// <summary>Planar distance within which the NPC starts looking at the player.</summary>
        public const float LookAtEnterMeters = 4.5f;
        /// <summary>Planar distance beyond which an established look-at is released.</summary>
        public const float LookAtExitMeters = 5.5f;
        public const float LookAtEnterSqr = LookAtEnterMeters * LookAtEnterMeters;
        public const float LookAtExitSqr = LookAtExitMeters * LookAtExitMeters;

        // ---- greet (wave)
        /// <summary>Planar distance within which the player counts as "arrived" (rising edge).</summary>
        public const float GreetEnterMeters = 3f;
        /// <summary>Planar distance beyond which the "near" latch resets (hysteresis band).</summary>
        public const float GreetExitMeters = 3.4f;
        public const float GreetEnterSqr = GreetEnterMeters * GreetEnterMeters;
        public const float GreetExitSqr = GreetExitMeters * GreetExitMeters;
        /// <summary>Minimum seconds between two greet gestures of the same NPC.</summary>
        public const float GreetCooldownSeconds = 20f;

        // ---- dialogue talk loop
        /// <summary>Seconds between two "talk" gestures while a dialogue is open.</summary>
        public const float TalkGesturePeriodSeconds = 1.4f;

        // ---- shop sale
        /// <summary>Planar distance from the sale point within which a presenter reacts to a sale.</summary>
        public const float SaleGestureRangeMeters = 8f;
        public const float SaleGestureRangeSqr = SaleGestureRangeMeters * SaleGestureRangeMeters;

        // ---- slow probe cadence (player / dialogue runner / SalePoint rescan)
        /// <summary>Seconds between two re-resolution attempts of a missing reference.</summary>
        public const float RetrySeconds = 2f;

        // ------------------------------------------------------------------ distance helpers

        /// <summary>Squared planar (x/z) distance between two points. No square root, no allocation.</summary>
        public static float PlanarDistanceSqr(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return dx * dx + dz * dz;
        }

        /// <summary>Planar (x/z) distance between two points (NaN in, NaN out).</summary>
        public static float PlanarDistance(float ax, float az, float bx, float bz)
        {
            float sq = PlanarDistanceSqr(ax, az, bx, bz);
            if (float.IsNaN(sq)) return float.NaN;
            return sq > 0f ? (float)Math.Sqrt(sq) : 0f;
        }

        // ------------------------------------------------------------------ look-at

        /// <summary>
        /// Hysteresis for the player look-at: a looking NPC keeps looking while the player is within
        /// LookAtExitMeters (5.5 m); an idle one starts looking within LookAtEnterMeters (4.5 m).
        /// NaN (or an unknown position) always returns false.
        /// </summary>
        public static bool ShouldLookAt(bool looking, float planarDistSq)
        {
            if (float.IsNaN(planarDistSq)) return false;
            return looking ? planarDistSq <= LookAtExitSqr : planarDistSq <= LookAtEnterSqr;
        }

        // ------------------------------------------------------------------ greet

        /// <summary>
        /// Updates the "player is near" latch for the greet gesture with hysteresis: enters at
        /// GreetEnterMeters (3.0 m), stays latched until the player is farther than GreetExitMeters
        /// (3.4 m). NaN returns false.
        /// </summary>
        public static bool IsNearForGreet(bool wasNear, float planarDistSq)
        {
            if (float.IsNaN(planarDistSq)) return false;
            return wasNear ? planarDistSq <= GreetExitSqr : planarDistSq <= GreetEnterSqr;
        }

        /// <summary>
        /// True only on the rising edge of "player within GreetEnterMeters" (wasNear false), when
        /// no dialogue is open, no other gesture is playing and the cooldown has elapsed.
        /// secondsSinceLastGreet is now - lastGreetAt (the first approach with an old latch passes).
        /// </summary>
        public static bool ShouldGreet(bool wasNear, bool dialogueOpen, bool gesturePlaying, float planarDistSq, float secondsSinceLastGreet)
        {
            if (wasNear || dialogueOpen || gesturePlaying) return false;
            if (float.IsNaN(planarDistSq) || planarDistSq > GreetEnterSqr) return false;
            if (float.IsNaN(secondsSinceLastGreet)) return false;
            return secondsSinceLastGreet >= GreetCooldownSeconds;
        }

        // ------------------------------------------------------------------ dialogue talk loop

        /// <summary>
        /// Per-instance phase offset in [0, period) for the talk loop (deterministic hash of the
        /// instance key - so two NPCs opened at the same moment do not gesture in lock-step).
        /// Invalid period (&lt;= 0, NaN, Infinity) returns 0.
        /// </summary>
        public static float TalkStaggerSeconds(int key, float period)
        {
            if (!(period > 0f) || float.IsInfinity(period)) return 0f;
            uint h = (uint)key;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return (h % 1000u) * 0.001f * period;
        }

        /// <summary>
        /// First talk-gesture time when a dialogue opens at <paramref name="now"/>: now + stagger,
        /// with the stagger clamped into [0, period]. Invalid period returns now (fires at once).
        /// </summary>
        public static float OpenTalkSchedule(float now, float staggerSeconds, float period)
        {
            if (!(period > 0f) || float.IsInfinity(period)) return now;
            float s = staggerSeconds;
            if (!(s > 0f) || float.IsInfinity(s)) s = 0f;
            if (s > period) s = period;
            return now + s;
        }

        /// <summary>True when the dialogue is open and the scheduled talk time has been reached.</summary>
        public static bool ShouldTalk(bool dialogueOpen, float now, float nextTalkAt)
        {
            if (!dialogueOpen) return false;
            if (float.IsNaN(now) || float.IsNaN(nextTalkAt)) return false;
            return now >= nextTalkAt;
        }

        /// <summary>
        /// Next talk-gesture time after one was played at <paramref name="now"/>: keeps the grid
        /// (scheduled + period) while the next slot is at least half a period away; when the play
        /// was late by more than half a period (long frame / pause) the next one is now + period -
        /// a late wake never fires a quick follow-up or a burst of gestures.
        /// </summary>
        public static float NextTalkTime(float now, float scheduled, float period)
        {
            if (!(period > 0f) || float.IsInfinity(period)) period = TalkGesturePeriodSeconds;
            if (float.IsNaN(now)) return scheduled + period;
            float next = scheduled + period;
            if (float.IsNaN(next) || next - now < period * 0.5f) next = now + period;
            return next;
        }

        // ------------------------------------------------------------------ shop sale

        /// <summary>True when a presenter at planarDistSq from the sale point is within SaleGestureRangeMeters (8 m).</summary>
        public static bool InSaleRange(float planarDistSq)
        {
            return !float.IsNaN(planarDistSq) && planarDistSq <= SaleGestureRangeSqr;
        }

        /// <summary>
        /// Whether a candidate should replace the current best sale-gesture target: candidates
        /// outside 8 m never win; the first in-range candidate wins; a Shopkeeper preset inside the
        /// range beats any non-shopkeeper; otherwise the strictly nearest one wins (ties keep the
        /// incumbent so the pick is order-stable for distinct distances).
        /// </summary>
        public static bool IsBetterSaleTarget(bool candidateIsShopkeeper, float candidateDistSq, bool hasBest, bool bestIsShopkeeper, float bestDistSq)
        {
            if (!InSaleRange(candidateDistSq)) return false;
            if (!hasBest) return true;
            if (candidateIsShopkeeper != bestIsShopkeeper) return candidateIsShopkeeper;
            if (float.IsNaN(bestDistSq)) return true;
            return candidateDistSq < bestDistSq;
        }

        /// <summary>True when the presenter really is the Shopkeeper preset (presetIsShopkeeper = preset == Shopkeeper; not a custom recipe or a fixed Char_* model).</summary>
        public static bool IsShopkeeperPreset(bool presetIsShopkeeper, bool useCustomRecipe, bool useCustomModel)
        {
            return presetIsShopkeeper && !useCustomRecipe && !useCustomModel;
        }
    }
}
