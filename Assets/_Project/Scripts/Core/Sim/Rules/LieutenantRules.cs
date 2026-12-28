using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>What one day's lieutenant rollover did (returned by LieutenantRules.ProcessDailyRollover; for tests/callers).</summary>
    public struct LieutenantRolloverReport
    {
        /// <summary>Total clean dollars owed to every active lieutenant for the day.</summary>
        public int wagesDue;
        /// <summary>Clean dollars actually paid (0 when the bill could not be covered — all or nothing).</summary>
        public int wagesPaid;
        /// <summary>True when the wage bill was covered (or was 0): nobody went unpaid today.</summary>
        public bool allPaid;
        /// <summary>Ids of lieutenants who betrayed the player at this rollover, in roster order (never null after ProcessDailyRollover).</summary>
        public List<string> betrayedIds;
        /// <summary>Ids of lieutenants who quit at this rollover, in roster order (never null after ProcessDailyRollover).</summary>
        public List<string> quitIds;
    }

    /// <summary>
    /// Lieutenants (L5) + procedural 26-strong roster (L6). Pure, engine-free, deterministic.
    ///
    /// Roster   LieutenantRules.GenerateRoster(seed, cfg): 26 Lieutenants lt_01..lt_26, ids in
    ///          order, the six archetypes round-robin (index % 6 over LieutenantArchetypes.All:
    ///          bookkeeper, enforcer, connector, chemist, driver, muscle), names drawn from fixed
    ///          first/last pools with DeterministicRng("roster", seed, RngSalts.LieutenantRoster),
    ///          wage by archetype (BalanceConfig.lieutenantWage*), morale / loyalty =
    ///          lieutenantStartMorale / lieutenantStartLoyalty, grudge 0, status unassigned,
    ///          cityId "", traitId "". GameManager.CreateNewState seeds it (seed =
    ///          cfg.lieutenantRosterSeed); LoadGame fills an empty roster (EnsureRoster).
    ///
    /// Daily (ProcessDailyRollover, called from EconomySim at day rollover):
    ///   pay    the total wage bill of every active lieutenant is paid from clean cash, all or
    ///          nothing. Paid: morale += lieutenantPaidMoraleGain, loyalty += lieutenantPaidLoyaltyGain,
    ///          grudge -= lieutenantPaidGrudgeRelief (clamped 0..100). Unpaid: morale -=
    ///          lieutenantUnpaidMoralePenalty, loyalty -= lieutenantUnpaidLoyaltyPenalty, grudge +=
    ///          lieutenantUnpaidGrudgeGain.
    ///   risk   each active lieutenant whose morale is below lieutenantLowMoraleThreshold (25)
    ///          rolls DeterministicRng(lieutenantId, tick, RngSalts.LieutenantBetrayal).NextInt(1000):
    ///            roll < lieutenantBetrayalChancePerMille (250)   -> betrays: status "betrayed",
    ///              LieutenantBetrayed event. The betrayal kind is rng.NextInt(3):
    ///                0 steals min(lieutenantBetrayalDirtyCap, floor(dirtyCash * lieutenantBetrayalDirtyFraction))
    ///                  dirty cash, 1 removes up to lieutenantBetrayalUnits units from the lieutenant's
    ///                  city crate (front-first across stacks), 2 knocks lieutenantBetrayalIntegrityLoss
    ///                  off one owned site in that city (first owned site, clamped 0).
    ///            else roll < betrayal + lieutenantQuitChancePerMille (150) -> quits: status "quit",
    ///              LieutenantQuit event.
    ///          The outcome is stable for the same state + tick.
    ///
    /// Passive effects (active lieutenant in the named city — or anywhere for the bookkeeper):
    ///   bookkeeper +lieutenantBookkeeperLaunderPercent% laundering capacity (LaunderRules)
    ///   enforcer   -lieutenantEnforcerRaidReduction scheduled-raid integrity loss in their city (RivalRules)
    ///   muscle     -lieutenantMuscleRaidReduction scheduled-raid integrity loss in their city (RivalRules)
    ///   connector  +lieutenantConnectorSaleBonusPercent% sale price in their city (GameManager.Sell)
    ///   chemist    +lieutenantChemistQualityBonus production quality in their city (UnderlingProductionRules)
    ///   driver     -lieutenantDriverRiskReduction convoy interception risk + weigh-station inspection chance (ConvoyRules / WeighStationRules)
    ///
    /// GameManager: TryHireLieutenant(id, cityId) / TryDismissLieutenant(id) / TryPayLieutenant(id).
    /// </summary>
    public static class LieutenantRules
    {
        public const int RosterSize = 26;

        // Name pools for the procedural roster (content-free of city/scheme names).
        private static readonly string[] FirstNames =
        {
            "Vince", "Marco", "Eddie", "Ray", "Sal", "Frankie", "Lou", "Nico", "Duke", "Otis",
            "Manny", "Curtis", "Hank", "Rocco", "Gino", "Leon", "Miles", "Cecil", "Rudy", "Wes",
            "Abe", "Dario", "Ellis", "Hugo", "Ike", "Jonah"
        };

        private static readonly string[] LastNames =
        {
            "Marlow", "Kastle", "Devereaux", "Pell", "Sorrento", "Boyle", "Hargrove", "Lund", "Castellano", "Fisk",
            "Rourke", "Teague", "Voss", "Whitlock", "Zeller", "Brannigan", "Cobb", "Dunmore", "Eckhart", "Garrity",
            "Hollis", "Ivers", "Jarvis", "Kruger", "Lomax", "Mercer"
        };

        // ------------------------------------------------------------------ roster generation

        /// <summary>Daily wage in clean dollars for an archetype (BalanceConfig.lieutenantWage*; 0 for an unknown archetype).</summary>
        public static int WageFor(string archetypeId, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            switch (archetypeId)
            {
                case LieutenantArchetypes.Bookkeeper: return Math.Max(0, cfg.lieutenantWageBookkeeper);
                case LieutenantArchetypes.Enforcer: return Math.Max(0, cfg.lieutenantWageEnforcer);
                case LieutenantArchetypes.Connector: return Math.Max(0, cfg.lieutenantWageConnector);
                case LieutenantArchetypes.Chemist: return Math.Max(0, cfg.lieutenantWageChemist);
                case LieutenantArchetypes.Driver: return Math.Max(0, cfg.lieutenantWageDriver);
                case LieutenantArchetypes.Muscle: return Math.Max(0, cfg.lieutenantWageMuscle);
                default: return 0;
            }
        }

        /// <summary>Deterministic roster of 26 lieutenants from the config's lieutenantRosterSeed (see GenerateRoster(int, BalanceConfig)).</summary>
        public static List<LieutenantState> GenerateRoster(BalanceConfig cfg)
        {
            if (cfg == null) return new List<LieutenantState>();
            return GenerateRoster(cfg.lieutenantRosterSeed, cfg);
        }

        /// <summary>
        /// Deterministic 26-strong roster: ids lt_01..lt_26, archetypes round-robin across
        /// LieutenantArchetypes.All, names from the fixed pools seeded by (seed, RngSalts.LieutenantRoster),
        /// wage by archetype, morale/loyalty starts, grudge 0, unassigned.
        /// </summary>
        public static List<LieutenantState> GenerateRoster(int seed, BalanceConfig cfg)
        {
            BalanceConfig c = cfg ?? new BalanceConfig();
            DeterministicRng rng = DeterministicRng.Create("roster", seed, RngSalts.LieutenantRoster);
            List<LieutenantState> roster = new List<LieutenantState>(RosterSize);
            int maxMorale = 100;
            int maxLoyalty = 100;
            for (int i = 0; i < RosterSize; i++)
            {
                string archetype = LieutenantArchetypes.All[i % LieutenantArchetypes.All.Length];
                int firstIndex = rng.NextInt(FirstNames.Length);
                int lastIndex = rng.NextInt(LastNames.Length);
                LieutenantState lt = new LieutenantState();
                lt.id = "lt_" + (i + 1).ToString("00", CultureInfo.InvariantCulture);
                lt.name = FirstNames[firstIndex] + " " + LastNames[lastIndex];
                lt.archetypeId = archetype;
                lt.cityId = "";
                lt.morale = Clamp(c.lieutenantStartMorale, 0, maxMorale);
                lt.loyalty = Clamp(c.lieutenantStartLoyalty, 0, maxLoyalty);
                lt.wagePerDay = WageFor(archetype, c);
                lt.grudge = 0;
                lt.status = LieutenantStatuses.Unassigned;
                lt.traitId = "";
                roster.Add(lt);
            }
            return roster;
        }

        /// <summary>Fills an empty roster (old save / legacy state) from GenerateRoster; returns the number added.</summary>
        public static int EnsureRoster(WorldState state, BalanceConfig cfg)
        {
            if (state == null || state.player == null || cfg == null) return 0;
            if (state.player.lieutenants == null) state.player.lieutenants = new List<LieutenantState>();
            if (state.player.lieutenants.Count > 0) return 0;
            List<LieutenantState> roster = GenerateRoster(cfg);
            state.player.lieutenants.AddRange(roster);
            return roster.Count;
        }

        public static LieutenantState Find(PlayerProgress player, string id)
        {
            if (player == null || player.lieutenants == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < player.lieutenants.Count; i++)
            {
                LieutenantState lt = player.lieutenants[i];
                if (lt != null && lt.id == id) return lt;
            }
            return null;
        }

        public static int ActiveCount(PlayerProgress player)
        {
            if (player == null || player.lieutenants == null) return 0;
            int count = 0;
            for (int i = 0; i < player.lieutenants.Count; i++)
            {
                LieutenantState lt = player.lieutenants[i];
                if (lt != null && lt.status == LieutenantStatuses.Active) count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ daily rollover

        /// <summary>Total clean dollars owed to every active lieutenant for one day.</summary>
        public static int TotalWagesDue(PlayerProgress player, BalanceConfig cfg)
        {
            if (player == null || player.lieutenants == null) return 0;
            int total = 0;
            for (int i = 0; i < player.lieutenants.Count; i++)
            {
                LieutenantState lt = player.lieutenants[i];
                if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                total += lt.wagePerDay;
            }
            return total;
        }

        /// <summary>
        /// Daily lieutenant rollover (no-op unless tick is a day rollover): pays wages from clean
        /// cash all-or-nothing, moves morale / loyalty / grudge, then runs the low-morale betrayal
        /// or quit roll. Deterministic; logs lieutenant_betrayed / lieutenant_quit events.
        /// </summary>
        public static LieutenantRolloverReport ProcessDailyRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            LieutenantRolloverReport report = new LieutenantRolloverReport();
            report.betrayedIds = new List<string>();
            report.quitIds = new List<string>();
            if (state == null || cfg == null || state.player == null) return report;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return report;
            PlayerProgress player = state.player;
            if (player.lieutenants == null || player.lieutenants.Count == 0) return report;

            int due = TotalWagesDue(player, cfg);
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
                for (int i = 0; i < player.lieutenants.Count; i++)
                {
                    LieutenantState lt = player.lieutenants[i];
                    if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                    lt.morale = Clamp(lt.morale + cfg.lieutenantPaidMoraleGain, 0, 100);
                    lt.loyalty = Clamp(lt.loyalty + cfg.lieutenantPaidLoyaltyGain, 0, 100);
                    lt.grudge = Clamp(lt.grudge - cfg.lieutenantPaidGrudgeRelief, 0, 100);
                }
            }
            else
            {
                for (int i = 0; i < player.lieutenants.Count; i++)
                {
                    LieutenantState lt = player.lieutenants[i];
                    if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                    lt.morale = Clamp(lt.morale - cfg.lieutenantUnpaidMoralePenalty, 0, 100);
                    lt.loyalty = Clamp(lt.loyalty - cfg.lieutenantUnpaidLoyaltyPenalty, 0, 100);
                    lt.grudge = Clamp(lt.grudge + cfg.lieutenantUnpaidGrudgeGain, 0, 100);
                }
            }

            // Low-morale betrayal / quit roll (deterministic per lieutenant + tick).
            int betrayalChance = Clamp(cfg.lieutenantBetrayalChancePerMille, 0, 1000);
            int quitChance = Clamp(cfg.lieutenantQuitChancePerMille, 0, 1000);
            for (int i = 0; i < player.lieutenants.Count; i++)
            {
                LieutenantState lt = player.lieutenants[i];
                if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                if (lt.morale >= cfg.lieutenantLowMoraleThreshold) continue;
                DeterministicRng rng = DeterministicRng.Create(lt.id, tick, RngSalts.LieutenantBetrayal);
                int roll = rng.NextInt(1000);
                if (roll < betrayalChance)
                {
                    int kind = rng.NextInt(3);
                    string summary = Betray(state, lt, kind, cfg, catalog);
                    lt.status = LieutenantStatuses.Betrayed;
                    report.betrayedIds.Add(lt.id);
                    SimLog.Add(state, cfg, tick, lt.cityId ?? "", WorldEventTypes.LieutenantBetrayed, lt.id, lt.id, summary);
                }
                else if (roll < betrayalChance + quitChance)
                {
                    lt.status = LieutenantStatuses.Quit;
                    report.quitIds.Add(lt.id);
                    SimLog.Add(state, cfg, tick, lt.cityId ?? "", WorldEventTypes.LieutenantQuit, lt.id, lt.id,
                        DisplayName(lt) + " quit: morale " + SimLog.N(lt.morale) + ".");
                }
            }
            return report;
        }

        private static string Betray(WorldState state, LieutenantState lt, int kind, BalanceConfig cfg, WorldCatalog catalog)
        {
            string name = DisplayName(lt);
            string cityLabel = CityLabel(catalog, lt.cityId);
            if (kind == 0)
            {
                int steal = 0;
                if (state.player.dirtyCash > 0)
                {
                    double fraction = cfg.lieutenantBetrayalDirtyFraction;
                    if (fraction < 0.0) fraction = 0.0;
                    if (fraction > 1.0) fraction = 1.0;
                    steal = (int)Math.Floor(state.player.dirtyCash * fraction + 1e-9);
                    if (cfg.lieutenantBetrayalDirtyCap > 0 && steal > cfg.lieutenantBetrayalDirtyCap) steal = cfg.lieutenantBetrayalDirtyCap;
                    if (steal > state.player.dirtyCash) steal = state.player.dirtyCash;
                    if (steal < 0) steal = 0;
                }
                state.player.dirtyCash -= steal;
                return name + " betrayed you in " + cityLabel + ": stole $" + SimLog.N(steal) + " dirty.";
            }
            if (kind == 1)
            {
                int want = Math.Max(0, cfg.lieutenantBetrayalUnits);
                int stolen = 0;
                CityState city = state.FindCity(lt.cityId);
                if (city != null && city.crate != null && want > 0)
                {
                    for (int i = 0; i < city.crate.Count && stolen < want; i++)
                    {
                        BottleStock stack = city.crate[i];
                        if (stack == null || stack.count <= 0) continue;
                        int take = Math.Min(stack.count, want - stolen);
                        stack.count -= take;
                        stolen += take;
                        if (stack.count <= 0)
                        {
                            city.crate.RemoveAt(i);
                            i--;
                        }
                    }
                }
                return name + " betrayed you in " + cityLabel + ": sold " + SimLog.N(stolen) + " units out the back door.";
            }
            int damage = Math.Max(0, cfg.lieutenantBetrayalIntegrityLoss);
            int dropped = 0;
            CityState target = state.FindCity(lt.cityId);
            if (target != null && target.businesses != null && damage > 0)
            {
                for (int i = 0; i < target.businesses.Count; i++)
                {
                    BusinessState b = target.businesses[i];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    int before = b.integrity;
                    b.integrity = Math.Max(0, b.integrity - damage);
                    dropped = before - b.integrity;
                    break;
                }
            }
            return name + " betrayed you in " + cityLabel + ": left a site's integrity at -" + SimLog.N(dropped) + ".";
        }

        // ------------------------------------------------------------------ archetype passives

        private static int ActiveOfArchetype(WorldState state, string cityId, string archetypeId)
        {
            if (state == null || state.player == null || state.player.lieutenants == null) return 0;
            int count = 0;
            for (int i = 0; i < state.player.lieutenants.Count; i++)
            {
                LieutenantState lt = state.player.lieutenants[i];
                if (lt == null || lt.status != LieutenantStatuses.Active) continue;
                if (lt.archetypeId != archetypeId) continue;
                if (!string.IsNullOrEmpty(cityId) && lt.cityId != cityId) continue;
                count++;
            }
            return count;
        }

        /// <summary>Connector in the city: sale price bonus percent (0 when none).</summary>
        public static int ConnectorSaleBonusPercent(WorldState state, string cityId, BalanceConfig cfg)
        {
            if (cfg == null || string.IsNullOrEmpty(cityId)) return 0;
            return ActiveOfArchetype(state, cityId, LieutenantArchetypes.Connector) * Math.Max(0, cfg.lieutenantConnectorSaleBonusPercent);
        }

        /// <summary>Enforcer in the city: scheduled-raid integrity loss reduction (0 when none).</summary>
        public static int EnforcerRaidReduction(WorldState state, string cityId, BalanceConfig cfg)
        {
            if (cfg == null || string.IsNullOrEmpty(cityId)) return 0;
            return ActiveOfArchetype(state, cityId, LieutenantArchetypes.Enforcer) * Math.Max(0, cfg.lieutenantEnforcerRaidReduction);
        }

        /// <summary>Muscle in the city: scheduled-raid integrity loss reduction (0 when none).</summary>
        public static int MuscleRaidReduction(WorldState state, string cityId, BalanceConfig cfg)
        {
            if (cfg == null || string.IsNullOrEmpty(cityId)) return 0;
            return ActiveOfArchetype(state, cityId, LieutenantArchetypes.Muscle) * Math.Max(0, cfg.lieutenantMuscleRaidReduction);
        }

        /// <summary>Chemist in the city: production quality bonus (0 when none).</summary>
        public static float ChemistQualityBonus(WorldState state, string cityId, BalanceConfig cfg)
        {
            if (cfg == null || string.IsNullOrEmpty(cityId)) return 0f;
            int count = ActiveOfArchetype(state, cityId, LieutenantArchetypes.Chemist);
            return count * Math.Max(0f, cfg.lieutenantChemistQualityBonus);
        }

        /// <summary>Driver in the city: convoy / weigh-station risk reduction (0 when none).</summary>
        public static float DriverRiskReduction(WorldState state, string cityId, BalanceConfig cfg)
        {
            if (cfg == null || string.IsNullOrEmpty(cityId)) return 0f;
            int count = ActiveOfArchetype(state, cityId, LieutenantArchetypes.Driver);
            return count * Math.Max(0f, cfg.lieutenantDriverRiskReduction);
        }

        /// <summary>Any active bookkeeper anywhere: laundering capacity bonus percent (0 when none).</summary>
        public static int BookkeeperLaunderPercent(WorldState state, BalanceConfig cfg)
        {
            if (cfg == null) return 0;
            if (ActiveOfArchetype(state, "", LieutenantArchetypes.Bookkeeper) <= 0) return 0;
            return Math.Max(0, cfg.lieutenantBookkeeperLaunderPercent);
        }

        // ------------------------------------------------------------------ helpers

        public static string DisplayName(LieutenantState lt)
        {
            if (lt == null) return "";
            return !string.IsNullOrEmpty(lt.name) ? lt.name : (lt.id ?? "");
        }

        private static string CityLabel(WorldCatalog catalog, string cityId)
        {
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : (cityId ?? "");
        }

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
