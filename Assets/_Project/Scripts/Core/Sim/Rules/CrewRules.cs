using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>What one day's crew rollover did (returned by CrewRules.ProcessDailyRollover; for tests/callers).</summary>
    public struct CrewRolloverReport
    {
        /// <summary>Total clean dollars the whole hired crew is owed for the day.</summary>
        public int wagesDue;
        /// <summary>Clean dollars actually paid (0 when the bill could not be covered — all or nothing).</summary>
        public int wagesPaid;
        /// <summary>True when the wage bill was covered (or was 0): nobody went unpaid today.</summary>
        public bool allPaid;
        /// <summary>How many crew members quit at this rollover.</summary>
        public int quitCount;
        /// <summary>Ids of the crew members that quit, in roster order (never null).</summary>
        public List<string> quitUnderlingIds;
    }

    /// <summary>
    /// Crew loyalty & daily wages v1 (L2). Pure, engine-free, deterministic; called once per day
    /// rollover from EconomySim (before underling production) and by GameManager at recruit /
    /// load time.
    ///
    /// Per hired crew member (PlayerProgress.underlings entry — assigned or idle):
    ///   wage      CrewRules.WageOf: the assignment's wagePerDay when > 0, else the UnderlinkData
    ///             wagePerDay when > 0, else BalanceConfig.crewDefaultWagePerDay (0 = no wage).
    ///             TryRecruitWorker seeds assignment.wagePerDay from the data at recruit time.
    ///   payday    At a day rollover the total wage bill over every hired crew member is paid
    ///             from clean cash — all or nothing:
    ///               cleanCash >= total (or total == 0): deduct total; daysUnpaid = 0;
    ///                 loyalty += crewPaidLoyaltyGain + TraitData.loyaltyDeltaPerDay (clamped);
    ///               otherwise: nothing is deducted; daysUnpaid++; loyalty -= crewUnpaidLoyaltyPenalty.
    ///   quit      A crew member whose loyalty is at or below crewQuitLoyalty on two consecutive
    ///             daily check-ins quits at that rollover: the entry is removed from
    ///             player.underlings (un-assigned AND un-recruited — TryRecruitWorker accepts the
    ///             id again afterwards), so they produce nothing that day, and a worker_quit
    ///             WorldEvent is logged. A paid day that lifts loyalty above the threshold breaks
    ///             the streak.
    ///   output    UnderlingProductionRules asks OutputUnits: loyalty below
    ///             crewLowLoyaltyThreshold (30) scales the daily output by
    ///             crewLowLoyaltyOutputPercent (50, floored); otherwise full output.
    ///   quality   ProductionQuality: bottleQuality + TraitData.chemistryMod (traitId), clamped to
    ///             [0, shakeQualityHigh] — the trait bonus is the first live use of the TraitData
    ///             contract.
    ///
    /// Pre-L2 saves: EnsureDefaults fills a missing assignment wage from UnderlinkData.wagePerDay
    /// (and a wholly missing crew record defaults to crewStartLoyalty); SaveMigration.Normalise
    /// clamps the fields to their ranges.
    /// </summary>
    public static class CrewRules
    {
        /// <summary>Consecutive daily check-ins at or below BalanceConfig.crewQuitLoyalty before a crew member quits (previous day + today; 2 is the implemented rule).</summary>
        public const int QuitCheckIns = 2;

        /// <summary>The TraitData for an underling's traitId (null when it has none / the catalog has no such trait).</summary>
        public static TraitData TraitOf(UnderlinkData def, WorldCatalog catalog)
        {
            if (def == null || string.IsNullOrEmpty(def.traitId) || catalog == null) return null;
            return catalog.FindTrait(def.traitId);
        }

        /// <summary>Daily wage a newly recruited underling starts on: data wage, else the config fallback (0 = none).</summary>
        public static int ResolveStartingWage(UnderlinkData def, BalanceConfig cfg)
        {
            if (def != null && def.wagePerDay > 0) return def.wagePerDay;
            if (cfg != null && cfg.crewDefaultWagePerDay > 0) return cfg.crewDefaultWagePerDay;
            return 0;
        }

        /// <summary>Daily wage of a hired crew member: assignment wage, else data wage, else config fallback (0 = none).</summary>
        public static int WageOf(UnderlingAssignment assignment, UnderlinkData def, BalanceConfig cfg)
        {
            if (assignment != null && assignment.wagePerDay > 0) return assignment.wagePerDay;
            if (def != null && def.wagePerDay > 0) return def.wagePerDay;
            if (cfg != null && cfg.crewDefaultWagePerDay > 0) return cfg.crewDefaultWagePerDay;
            return 0;
        }

        /// <summary>Total clean dollars owed to every hired crew member for one day.</summary>
        public static int TotalWagesDue(PlayerProgress player, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (player == null || player.underlings == null) return 0;
            int total = 0;
            for (int i = 0; i < player.underlings.Count; i++)
            {
                UnderlingAssignment a = player.underlings[i];
                if (a == null || string.IsNullOrEmpty(a.underlingId)) continue;
                UnderlinkData def = catalog != null ? catalog.FindUnderlink(a.underlingId) : null;
                total += WageOf(a, def, cfg);
            }
            return total;
        }

        /// <summary>
        /// Units a crew member produces per day: baseUnitsPerDay, or — when loyalty is below
        /// crewLowLoyaltyThreshold — baseUnitsPerDay * crewLowLoyaltyOutputPercent / 100 (floored).
        /// </summary>
        public static int OutputUnits(UnderlingAssignment assignment, int baseUnitsPerDay, BalanceConfig cfg)
        {
            if (baseUnitsPerDay <= 0) return 0;
            if (assignment == null || cfg == null) return baseUnitsPerDay;
            if (assignment.loyalty < cfg.crewLowLoyaltyThreshold)
            {
                int percent = ClampInt(cfg.crewLowLoyaltyOutputPercent, 0, 100);
                return baseUnitsPerDay * percent / 100;
            }
            return baseUnitsPerDay;
        }

        /// <summary>
        /// Quality of a producer's output: UnderlinkData.bottleQuality + TraitData.chemistryMod
        /// (traitId), clamped to [0, BalanceConfig.shakeQualityHigh]. NaN / negative become 0.
        /// </summary>
        public static float ProductionQuality(UnderlinkData def, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (def == null) return 0f;
            float quality = def.bottleQuality;
            TraitData trait = TraitOf(def, catalog);
            if (trait != null) quality += trait.chemistryMod;
            if (float.IsNaN(quality) || quality < 0f) return 0f;
            float high = cfg != null && cfg.shakeQualityHigh > 0f ? cfg.shakeQualityHigh : 1.2f;
            if (quality > high) quality = high;
            return quality;
        }

        /// <summary>
        /// The daily crew rollover (no-op unless tick is a day rollover): pays the wage bill from
        /// clean cash (all or nothing), moves loyalty, removes quitters and logs worker_quit.
        /// Deterministic; foots the whole crew in roster order. Does not touch production — the
        /// caller runs UnderlingProductionRules after this so quitters and the new loyalty apply
        /// to the same day's output.
        /// </summary>
        public static CrewRolloverReport ProcessDailyRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            CrewRolloverReport report = new CrewRolloverReport();
            report.quitUnderlingIds = new List<string>();
            if (state == null || cfg == null || catalog == null || state.player == null) return report;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return report;
            PlayerProgress player = state.player;
            if (player.underlings == null || player.underlings.Count == 0) return report;

            int count = player.underlings.Count;
            bool[] atQuitLoyaltyBefore = new bool[count];
            for (int i = 0; i < count; i++)
            {
                UnderlingAssignment a = player.underlings[i];
                atQuitLoyaltyBefore[i] = a != null && a.loyalty <= cfg.crewQuitLoyalty;
            }

            int due = TotalWagesDue(player, catalog, cfg);
            report.wagesDue = due;
            bool paid = due <= 0 || player.cleanCash >= due;
            report.allPaid = paid;
            if (paid)
            {
                if (due > 0)
                {
                    player.cleanCash -= due;
                    report.wagesPaid = due;
                }
                for (int i = 0; i < count; i++)
                {
                    UnderlingAssignment a = player.underlings[i];
                    if (a == null || string.IsNullOrEmpty(a.underlingId)) continue;
                    UnderlinkData def = catalog.FindUnderlink(a.underlingId);
                    TraitData trait = TraitOf(def, catalog);
                    int gain = cfg.crewPaidLoyaltyGain + (trait != null ? trait.loyaltyDeltaPerDay : 0);
                    a.daysUnpaid = 0;
                    a.loyalty = ClampInt(a.loyalty + gain, cfg.crewLoyaltyMin, cfg.crewLoyaltyMax);
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    UnderlingAssignment a = player.underlings[i];
                    if (a == null || string.IsNullOrEmpty(a.underlingId)) continue;
                    a.daysUnpaid++;
                    a.loyalty = ClampInt(a.loyalty - cfg.crewUnpaidLoyaltyPenalty, cfg.crewLoyaltyMin, cfg.crewLoyaltyMax);
                }
            }

            // Quits: at or below crewQuitLoyalty on two consecutive daily check-ins (QuitCheckIns).
            for (int i = player.underlings.Count - 1; i >= 0; i--)
            {
                UnderlingAssignment a = player.underlings[i];
                if (a == null)
                {
                    player.underlings.RemoveAt(i);
                    continue;
                }
                bool atQuitNow = a.loyalty <= cfg.crewQuitLoyalty;
                bool quits = QuitCheckIns <= 1 ? atQuitNow : (atQuitLoyaltyBefore[i] && atQuitNow);
                if (!quits) continue;
                string id = a.underlingId ?? "";
                report.quitUnderlingIds.Insert(0, id);
                report.quitCount++;
                player.underlings.RemoveAt(i);
                UnderlinkData def = catalog.FindUnderlink(id);
                string name = def != null && !string.IsNullOrEmpty(def.displayName) ? def.displayName : id;
                SimLog.Add(state, cfg, tick, player.homeCityId, WorldEventTypes.WorkerQuit, id, id,
                    name + " quit: loyalty at " + SimLog.N(cfg.crewQuitLoyalty) + " for two days straight.");
            }
            return report;
        }

        /// <summary>
        /// Fills the L2 crew fields of a state loaded from an older save: a missing assignment
        /// wage is taken from UnderlinkData.wagePerDay, and a crew record that deserialised with
        /// no crew data at all (loyalty &lt;= 0, never unpaid, missing wage) starts at
        /// crewStartLoyalty. Returns the number of fields repaired (0 for up-to-date saves).
        /// </summary>
        public static int EnsureDefaults(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || cfg == null || catalog == null || state.player == null || state.player.underlings == null) return 0;
            int repaired = 0;
            for (int i = 0; i < state.player.underlings.Count; i++)
            {
                UnderlingAssignment a = state.player.underlings[i];
                if (a == null || string.IsNullOrEmpty(a.underlingId)) continue;
                UnderlinkData def = catalog.FindUnderlink(a.underlingId);
                bool wageMissing = a.wagePerDay <= 0 && def != null && def.wagePerDay > 0;
                if (!wageMissing) continue;
                a.wagePerDay = def.wagePerDay;
                repaired++;
                if (a.daysUnpaid == 0 && a.loyalty <= 0)
                {
                    a.loyalty = ClampInt(cfg.crewStartLoyalty, cfg.crewLoyaltyMin, cfg.crewLoyaltyMax);
                    repaired++;
                }
            }
            return repaired;
        }

        /// <summary>
        /// Sanity problems of the crew tunables in a BalanceConfig (empty list = valid). Used by
        /// the content seeder (logs each as an error) and by tests.
        /// </summary>
        public static List<string> ValidateConfig(BalanceConfig cfg)
        {
            List<string> problems = new List<string>();
            if (cfg == null)
            {
                problems.Add("BalanceConfig is null");
                return problems;
            }
            if (cfg.crewLoyaltyMin < 0) problems.Add("crewLoyaltyMin must be >= 0");
            if (cfg.crewLoyaltyMax <= cfg.crewLoyaltyMin) problems.Add("crewLoyaltyMax must be greater than crewLoyaltyMin");
            if (cfg.crewStartLoyalty < cfg.crewLoyaltyMin || cfg.crewStartLoyalty > cfg.crewLoyaltyMax) problems.Add("crewStartLoyalty must be within [crewLoyaltyMin, crewLoyaltyMax]");
            if (cfg.crewPaidLoyaltyGain < 0) problems.Add("crewPaidLoyaltyGain must be >= 0");
            if (cfg.crewUnpaidLoyaltyPenalty <= 0) problems.Add("crewUnpaidLoyaltyPenalty must be > 0");
            if (cfg.crewLowLoyaltyThreshold < cfg.crewLoyaltyMin || cfg.crewLowLoyaltyThreshold > cfg.crewLoyaltyMax) problems.Add("crewLowLoyaltyThreshold must be within [crewLoyaltyMin, crewLoyaltyMax]");
            if (cfg.crewLowLoyaltyOutputPercent < 0 || cfg.crewLowLoyaltyOutputPercent > 100) problems.Add("crewLowLoyaltyOutputPercent must be within 0..100");
            if (cfg.crewQuitLoyalty < cfg.crewLoyaltyMin || cfg.crewQuitLoyalty > cfg.crewLoyaltyMax) problems.Add("crewQuitLoyalty must be within [crewLoyaltyMin, crewLoyaltyMax]");
            if (cfg.crewDefaultWagePerDay < 0) problems.Add("crewDefaultWagePerDay must be >= 0");
            return problems;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
