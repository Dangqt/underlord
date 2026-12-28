using System;

namespace Underlord.Core
{
    /// <summary>
    /// Civic pillars (L6). Pure, engine-free, deterministic.
    ///
    /// Every city carries four pillars (CityState.pillars, PillarIds.All): sheriff, judge, mayor,
    /// union_boss. Each PillarState holds favor 0..pillarFavorMax (100), state ("cold" below
    /// pillarFavorThreshold 50, "friendly" at or above it) and receipts (tick of the last bribe;
    /// initialised to -pillarBribeCooldownTicks so the first bribe is always allowed).
    ///
    ///   Bribe        GameManager.TryBribePillar(cityId, pillarId): costs pillarBribeCost (100)
    ///                dirty cash, +pillarBribeFavorGain (25) favor, sets receipts = tick; the next
    ///                bribe in that city needs pillarBribeCooldownTicks (24) ticks. Logs pillar_bribed.
    ///   sheriff      favor >= threshold -> heat decay +sheriffFavorHeatDecayBonus (2) per day
    ///                (LawSim).
    ///   judge        favor >= threshold -> jail sentence jailTicks - judgeFavorJailReduction
    ///                (8 -> 4, at least 1) in LawRules.ProcessRollover; also halves a forensic
    ///                audit seizure (AuditRules).
    ///   mayor        favor >= threshold -> +mayorFavorIncomePercent (5%) site income in the city
    ///                (EconomySim income accrual, floored).
    ///   union_boss   favor >= threshold -> +unionFavorYieldPercent (10%) production yield (units,
    ///                rounded up) for producers whose front is a protection/contraband scheme in
    ///                that city (UnderlingProductionRules).
    /// </summary>
    public static class CivicRules
    {
        public const string StateCold = "cold";
        public const string StateFriendly = "friendly";

        private static readonly BalanceConfig Defaults = new BalanceConfig();

        /// <summary>Makes sure the city carries all four pillars (adds missing ones at favor 0, cold, receipts = -cooldown).</summary>
        public static void EnsurePillars(CityState city, BalanceConfig cfg)
        {
            if (city == null) return;
            if (city.pillars == null) city.pillars = new System.Collections.Generic.List<PillarState>();
            BalanceConfig c = cfg ?? Defaults;
            for (int i = 0; i < PillarIds.All.Length; i++)
            {
                string id = PillarIds.All[i];
                bool found = false;
                for (int p = 0; p < city.pillars.Count; p++)
                {
                    PillarState existing = city.pillars[p];
                    if (existing != null && existing.pillarId == id) { found = true; break; }
                }
                if (found) continue;
                city.pillars.Add(new PillarState
                {
                    pillarId = id,
                    favor = 0,
                    state = StateCold,
                    receipts = -Math.Max(0, c.pillarBribeCooldownTicks)
                });
            }
        }

        /// <summary>The pillar state for pillarId (sheriff/judge/mayor/union_boss) in a city, or null.</summary>
        public static PillarState FindPillar(CityState city, string pillarId)
        {
            if (city == null || city.pillars == null || string.IsNullOrEmpty(pillarId)) return null;
            for (int i = 0; i < city.pillars.Count; i++)
            {
                PillarState p = city.pillars[i];
                if (p != null && p.pillarId == pillarId) return p;
            }
            return null;
        }

        /// <summary>True when the pillar's favor is at or above pillarFavorThreshold ("friendly").</summary>
        public static bool FavorActive(CityState city, string pillarId, BalanceConfig cfg)
        {
            PillarState p = FindPillar(city, pillarId);
            if (p == null) return false;
            BalanceConfig c = cfg ?? Defaults;
            return p.favor >= c.pillarFavorThreshold;
        }

        /// <summary>Sheriff favor >= threshold: extra Heat decay per day (0 when not friendly).</summary>
        public static int HeatDecayBonus(CityState city, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (!FavorActive(city, PillarIds.Sheriff, cfg)) return 0;
            return Math.Max(0, cfg.sheriffFavorHeatDecayBonus);
        }

        /// <summary>Jail sentence in ticks for a city: jailTicks, reduced by judgeFavorJailReduction while the judge is friendly (never below 1).</summary>
        public static int JailTicksFor(CityState city, BalanceConfig cfg)
        {
            BalanceConfig c = cfg ?? Defaults;
            int baseTicks = Math.Max(0, c.jailTicks);
            if (!FavorActive(city, PillarIds.Judge, c)) return baseTicks;
            int reduced = baseTicks - Math.Max(0, c.judgeFavorJailReduction);
            if (baseTicks > 0 && reduced < 1) reduced = 1;
            if (reduced < 0) reduced = 0;
            return reduced;
        }

        /// <summary>Mayor favor >= threshold: extra site income percent in the city (0 when not friendly).</summary>
        public static int IncomeBonusPercent(CityState city, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (!FavorActive(city, PillarIds.Mayor, cfg)) return 0;
            return Math.Max(0, cfg.mayorFavorIncomePercent);
        }

        /// <summary>Union boss favor >= threshold: extra production yield percent in the city (0 when not friendly).</summary>
        public static int YieldBonusPercent(CityState city, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (!FavorActive(city, PillarIds.UnionBoss, cfg)) return 0;
            return Math.Max(0, cfg.unionFavorYieldPercent);
        }

        /// <summary>Why a bribe of `pillar` at `tick` cannot happen ("cooldown: N ticks left"), or "" when allowed.</summary>
        public static string BribeBlocker(PillarState pillar, BalanceConfig cfg, long tick)
        {
            if (pillar == null) return "unknown pillar";
            BalanceConfig c = cfg ?? Defaults;
            long cooldownEnd = (long)pillar.receipts + Math.Max(0, c.pillarBribeCooldownTicks);
            if (tick < cooldownEnd) return "cooldown: " + (cooldownEnd - tick).ToString(System.Globalization.CultureInfo.InvariantCulture) + " ticks left";
            return "";
        }

        /// <summary>Applies one bribe to the pillar (favor + gain clamped, receipts = tick, state recomputed). No cash handling — GameManager charges pillarBribeCost.</summary>
        public static void ApplyBribe(PillarState pillar, BalanceConfig cfg, long tick)
        {
            if (pillar == null) return;
            BalanceConfig c = cfg ?? Defaults;
            int maxFavor = c.pillarFavorMax > 0 ? c.pillarFavorMax : 100;
            long favor = (long)pillar.favor + Math.Max(0, c.pillarBribeFavorGain);
            pillar.favor = favor > maxFavor ? maxFavor : (int)favor;
            if (pillar.favor < 0) pillar.favor = 0;
            pillar.receipts = tick > int.MaxValue ? int.MaxValue : (tick < int.MinValue ? int.MinValue : (int)tick);
            pillar.state = pillar.favor >= c.pillarFavorThreshold ? StateFriendly : StateCold;
        }

        /// <summary>Repairs one pillar's fields (Normalise / migration): non-null strings, favor 0..max, state recomputed.</summary>
        public static void NormalisePillar(PillarState pillar)
        {
            if (pillar == null) return;
            pillar.pillarId = pillar.pillarId ?? "";
            pillar.state = pillar.state ?? StateCold;
            if (pillar.favor < 0) pillar.favor = 0;
            if (pillar.favor > Defaults.pillarFavorMax) pillar.favor = Defaults.pillarFavorMax;
            pillar.state = pillar.favor >= Defaults.pillarFavorThreshold ? StateFriendly : StateCold;
        }
    }
}
