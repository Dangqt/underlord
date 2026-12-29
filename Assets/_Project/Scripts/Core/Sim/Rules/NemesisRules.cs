using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>The six nemesis archetypes (L8 contract ids, order = index 0..5).</summary>
    public static class NemesisArchetypes
    {
        public const string Kingpin = "kingpin";
        public const string Fixer = "fixer";
        public const string Butcher = "butcher";
        public const string Ghost = "ghost";
        public const string Warden = "warden";
        public const string Heiress = "heiress";

        public static readonly string[] All = { Kingpin, Fixer, Butcher, Ghost, Warden, Heiress };
    }

    /// <summary>The six nemesis traits (L8 contract ids, order = index 0..5; paired with the archetypes).</summary>
    public static class NemesisTraits
    {
        public const string Skimmer = "skimmer";
        public const string GrudgeKeeper = "grudge_keeper";
        public const string Snitch = "snitch";
        public const string CoupPlotter = "coup_plotter";
        public const string Kingmaker = "kingmaker";
        public const string ColdBlooded = "cold_blooded";

        public static readonly string[] All = { Skimmer, GrudgeKeeper, Snitch, CoupPlotter, Kingmaker, ColdBlooded };
    }

    /// <summary>
    /// Nemeses (L8). Pure, engine-free, deterministic.
    ///
    /// Roster: NemesisRules.GenerateRoster(cfg, catalog) — 6 NemesisState entries nem_01..nem_06
    /// from WorldCatalog.nemeses (the seeder's 6 NemesisData assets; a catalog without nemeses
    /// seeds none). Archetypes kingpin, fixer, butcher, ghost, warden, heiress and traits skimmer,
    /// grudge_keeper, snitch, coup_plotter, kingmaker, cold_blooded in that order; the seat
    /// (cityId) is NemesisData.homeCityId or, when empty, the ladder city of the nemesis' index
    /// (EmpireRules.LadderCity: nem_01 -> rank 0, nem_02 -> rank 1, ...). grudge starts
    /// at nemesisStartGrudge, standing at nemesisStartStanding, active true, defeated false.
    ///
    /// Daily (ProcessDailyRollover, called from EconomySim at day rollover): every active,
    /// undefeated nemesis gains nemesisDailyGrudgeGain grudge (x nemesisGrudgeKeeperMultiplier for
    /// grudge_keeper; clamped 0..100). While tick &lt; truceUntilTick (a sit-down truce) the trait
    /// behaviour is paused. Otherwise, in the nemesis' city:
    ///   skimmer       steals floor(nemesisSkimPercent% of the player-owned stockpile in the city)
    ///                 from the stockpiles (NemesisSkim event)
    ///   snitch        city Heat +nemesisSnitchHeatPerDay, auditHeat +nemesisSnitchAuditPerDay
    ///                 (NemesisSnitch event) and a roll (per mille, salt NemesisSnitch) files the
    ///                 informant statement ev_04
    ///   coup_plotter  coupProgress += nemesisCoupProgressPerDay; at >= nemesisCoupProgressAt:
    ///                 owned sites in the city lose nemesisCoupIntegrityLoss integrity (clamped 0),
    ///                 one owned non-HQ site flips to the nemesis (owner = nemesis id), coupProgress
    ///                 resets to 0, the coup witness statement ev_08 is filed (NemesisCoup event)
    ///   kingmaker     city rivalAggressionBonus += nemesisKingmakerBonusPerDay (capped at
    ///                 nemesisKingmakerBonusCap)
    ///   grudge_keeper / cold_blooded: no extra daily action (cold_blooded only blunts strikes).
    ///
    /// Strike (NemesisRules.Strike; GameManager.TryStrikeNemesis): the nemesis must exist, be
    /// active and not defeated, not be in a truce, and the player must have nemesisStrikeDirtyCost
    /// (150) dirty cash. It costs that cash + nemesisStrikeHeatCost (10) Heat in their city, adds
    /// nemesisStrikeGrudgeGain (15) grudge, then rolls
    /// DeterministicRng(nemesisId, tick, RngSalts.NemesisStrike).NextInt(1000) against
    /// nemesisStrikeBaseChancePerMille (600) minus nemesisColdBloodedStrikeReduction (250) for a
    /// cold_blooded nemesis. Success: defeated = true, active = false, coupProgress = 0, reward
    /// nemesisDefeatDirtyReward (300) dirty + nemesisDefeatRespectReward (10) Respect, event
    /// NemesisDefeated. Failure: event NemesisStrike ("Strike on &lt;Name&gt; failed — grudge rises.").
    /// </summary>
    public static class NemesisRules
    {
        public const int RosterSize = 6;

        private static readonly string[] FallbackNames =
        {
            "Don Marchetti", "Sylvia Vane", "Big Earl", "The Ghost", "Warden Kroll", "Heiress Calloway"
        };

        /// <summary>Generates the 6-nemesis roster from the catalog's NemesisData (empty when the catalog has none).</summary>
        public static List<NemesisState> GenerateRoster(BalanceConfig cfg, WorldCatalog catalog)
        {
            List<NemesisState> roster = new List<NemesisState>();
            if (cfg == null || catalog == null || catalog.nemeses == null || catalog.nemeses.Count == 0) return roster;
            int ladderCount = EmpireRules.LadderCityCount(catalog);
            for (int i = 0; i < catalog.nemeses.Count && i < RosterSize; i++)
            {
                NemesisData def = catalog.nemeses[i];
                if (def == null) continue;
                NemesisState n = new NemesisState();
                n.id = string.IsNullOrEmpty(def.id) ? "nem_" + (i + 1).ToString("00", CultureInfo.InvariantCulture) : def.id;
                n.archetypeId = string.IsNullOrEmpty(def.archetypeId) ? NemesisArchetypes.All[i % NemesisArchetypes.All.Length] : def.archetypeId;
                n.traitId = string.IsNullOrEmpty(def.traitId) ? NemesisTraits.All[i % NemesisTraits.All.Length] : def.traitId;
                n.displayName = string.IsNullOrEmpty(def.displayName) ? FallbackNames[i % FallbackNames.Length] : def.displayName;
                string cityId = def.homeCityId ?? "";
                if (string.IsNullOrEmpty(cityId) && ladderCount > 0)
                {
                    CityData city = EmpireRules.LadderCity(catalog, Math.Min(i, ladderCount - 1));
                    if (city != null) cityId = city.id ?? "";
                }
                n.cityId = cityId;
                n.grudge = Clamp(cfg.nemesisStartGrudge, 0, 100);
                n.standing = Clamp(cfg.nemesisStartStanding, -100, 100);
                n.truceUntilTick = 0;
                n.defeated = false;
                n.coupProgress = 0;
                n.active = true;
                roster.Add(n);
            }
            return roster;
        }

        /// <summary>Fills an empty nemesis roster from the catalog (NewGame / LoadGame); returns entries added.</summary>
        public static int EnsureRoster(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return 0;
            if (state.player.nemeses == null) state.player.nemeses = new List<NemesisState>();
            if (state.player.nemeses.Count > 0) return 0;
            List<NemesisState> roster = GenerateRoster(cfg, catalog);
            state.player.nemeses.AddRange(roster);
            return roster.Count;
        }

        public static NemesisState Find(PlayerProgress player, string nemesisId)
        {
            if (player == null || player.nemeses == null || string.IsNullOrEmpty(nemesisId)) return null;
            for (int i = 0; i < player.nemeses.Count; i++)
            {
                NemesisState n = player.nemeses[i];
                if (n != null && n.id == nemesisId) return n;
            }
            return null;
        }

        /// <summary>True while the nemesis is bound by a sit-down truce (tick &lt; truceUntilTick).</summary>
        public static bool InTruce(NemesisState nemesis, long tick)
        {
            return nemesis != null && tick < nemesis.truceUntilTick;
        }

        /// <summary>Wave F: true while the nemesis still refuses sit-downs after a tribute (tick &lt; tributeCooldownUntilTick).</summary>
        public static bool InTributeCooldown(NemesisState nemesis, long tick)
        {
            return nemesis != null && tick < nemesis.tributeCooldownUntilTick;
        }

        /// <summary>Strike success chance per mille: nemesisStrikeBaseChancePerMille, minus nemesisColdBloodedStrikeReduction for cold_blooded.</summary>
        public static int StrikeChancePerMille(NemesisState nemesis, BalanceConfig cfg)
        {
            if (nemesis == null || cfg == null) return 0;
            int chance = cfg.nemesisStrikeBaseChancePerMille;
            if (nemesis.traitId == NemesisTraits.ColdBlooded) chance -= cfg.nemesisColdBloodedStrikeReduction;
            return Clamp(chance, 0, 1000);
        }

        /// <summary>
        /// Day rollover: grudge growth for every active nemesis and the per-trait behaviour for
        /// those not in a truce. Logs NemesisSkim / NemesisSnitch / NemesisCoup events. Returns
        /// the number of trait actions taken.
        /// </summary>
        public static int ProcessDailyRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || state.player.nemeses == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int actions = 0;
            for (int i = 0; i < state.player.nemeses.Count; i++)
            {
                NemesisState n = state.player.nemeses[i];
                if (n == null || !n.active || n.defeated) continue;
                int gain = Math.Max(0, cfg.nemesisDailyGrudgeGain);
                if (n.traitId == NemesisTraits.GrudgeKeeper) gain *= Math.Max(1, cfg.nemesisGrudgeKeeperMultiplier);
                n.grudge = Clamp(n.grudge + gain, 0, 100);

                if (InTruce(n, tick)) continue;
                CityState city = state.FindCity(n.cityId);
                if (city == null) continue;

                if (n.traitId == NemesisTraits.Skimmer)
                {
                    int stock = PlayerStockpileIn(city);
                    if (stock <= 0) continue;
                    int skim = (int)((long)stock * Math.Max(0, cfg.nemesisSkimPercent) / 100);
                    if (skim <= 0) continue;
                    SkimFromStockpiles(city, skim);
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.NemesisSkim, n.id, OwnerIds.Player,
                        n.displayName + " skimmed $" + SimLog.N(skim) + " from your sites in " + CityLabel(catalog, city.cityId) + ".");
                    actions++;
                }
                else if (n.traitId == NemesisTraits.Snitch)
                {
                    int snitchHeat = CityTraitRules.ApplyHeatDelta(Math.Max(0, cfg.nemesisSnitchHeatPerDay), catalog != null ? catalog.FindCity(city.cityId) : null);
                    city.heat = Clamp(city.heat + snitchHeat, cfg.heatMin, cfg.heatMax);
                    int auditMax = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditRules.AuditHeatCap;
                    city.auditHeat = Clamp(city.auditHeat + Math.Max(0, cfg.nemesisSnitchAuditPerDay), 0, auditMax);
                    DeterministicRng rng = DeterministicRng.Create(city.cityId ?? "", tick, RngSalts.NemesisSnitch);
                    bool leaks = rng.NextInt(1000) < Clamp(cfg.nemesisSnitchEvidenceChancePerMille, 0, 1000);
                    SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.NemesisSnitch, n.id, OwnerIds.Player,
                        n.displayName + " is talking in " + CityLabel(catalog, city.cityId) + ": Heat +" + SimLog.N(cfg.nemesisSnitchHeatPerDay) + ", audit heat +" + SimLog.N(cfg.nemesisSnitchAuditPerDay) + ".");
                    if (leaks) CaseFileRules.AddEvidence(state, cfg, "ev_04", tick);
                    actions++;
                }
                else if (n.traitId == NemesisTraits.CoupPlotter)
                {
                    n.coupProgress = Clamp(n.coupProgress + Math.Max(0, cfg.nemesisCoupProgressPerDay), 0, Math.Max(0, cfg.nemesisCoupProgressAt));
                    if (n.coupProgress >= cfg.nemesisCoupProgressAt && cfg.nemesisCoupProgressAt > 0)
                    {
                        int loss = Math.Max(0, cfg.nemesisCoupIntegrityLoss);
                        BusinessState flip = null;
                        int damaged = 0;
                        if (city.businesses != null)
                        {
                            for (int b = 0; b < city.businesses.Count; b++)
                            {
                                BusinessState site = city.businesses[b];
                                if (site == null || site.owner != OwnerIds.Player) continue;
                                if (loss > 0)
                                {
                                    int before = site.integrity;
                                    site.integrity = Math.Max(0, site.integrity - loss);
                                    damaged++;
                                }
                                BusinessSiteData siteDef = catalog != null ? catalog.FindSite(site.siteId) : null;
                                if (flip == null && (siteDef == null || !siteDef.isHQ)) flip = site;
                            }
                            if (flip == null)
                            {
                                for (int b = 0; b < city.businesses.Count; b++)
                                {
                                    BusinessState site = city.businesses[b];
                                    if (site != null && site.owner == OwnerIds.Player) { flip = site; break; }
                                }
                            }
                        }
                        string flippedLabel = "";
                        if (flip != null)
                        {
                            flip.owner = n.id;
                            flippedLabel = SiteLabel(catalog, flip);
                        }
                        n.coupProgress = 0;
                        CaseFileRules.AddEvidence(state, cfg, "ev_08", tick);
                        SimLog.Add(state, cfg, tick, city.cityId, WorldEventTypes.NemesisCoup, n.id, flip != null ? flip.siteId : "",
                            n.displayName + " launched a coup in " + CityLabel(catalog, city.cityId) + ": " + SimLog.N(damaged) + " site(s) hit" + (flip != null ? ", " + flippedLabel + " flipped" : "") + ".");
                        actions++;
                    }
                }
                else if (n.traitId == NemesisTraits.Kingmaker)
                {
                    int cap = Math.Max(0, cfg.nemesisKingmakerBonusCap);
                    if (city.rivalAggressionBonus < cap)
                    {
                        city.rivalAggressionBonus = Math.Min(cap, city.rivalAggressionBonus + Math.Max(0, cfg.nemesisKingmakerBonusPerDay));
                        actions++;
                    }
                }
            }
            return actions;
        }

        /// <summary>
        /// Strike attempt against a nemesis (see class summary). Validates and applies the cost,
        /// the roll and the reward. Logs NemesisStrike (failure) or NemesisDefeated (success).
        /// </summary>
        public static CoreResult Strike(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string nemesisId, long tick)
        {
            if (state == null || state.player == null || cfg == null) return CoreResult.Fail("nemesis state unavailable");
            NemesisState n = Find(state.player, nemesisId);
            if (n == null) return CoreResult.Fail("unknown nemesis: '" + (nemesisId ?? "") + "'");
            if (n.defeated || !n.active) return CoreResult.Fail("already defeated: '" + nemesisId + "'");
            if (InTruce(n, tick)) return CoreResult.Fail("truce active until tick " + n.truceUntilTick.ToString(CultureInfo.InvariantCulture));
            int cost = Math.Max(0, cfg.nemesisStrikeDirtyCost);
            if (state.player.dirtyCash < cost)
            {
                return CoreResult.Fail("insufficient dirty cash: need $" + cost.ToString(CultureInfo.InvariantCulture) + ", have $" + state.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
            }
            state.player.dirtyCash -= cost;
            CityState city = state.FindCity(n.cityId);
            if (city != null && cfg.nemesisStrikeHeatCost > 0)
            {
                int strikeHeat = CityTraitRules.ApplyHeatDelta(cfg.nemesisStrikeHeatCost, catalog != null ? catalog.FindCity(city.cityId) : null);
                city.heat = Clamp(city.heat + strikeHeat, cfg.heatMin, cfg.heatMax);
            }
            n.grudge = Clamp(n.grudge + Math.Max(0, cfg.nemesisStrikeGrudgeGain), 0, 100);

            DeterministicRng rng = DeterministicRng.Create(n.id, tick, RngSalts.NemesisStrike);
            int roll = rng.NextInt(1000);
            int chance = StrikeChancePerMille(n, cfg);
            string cityLabel = CityLabel(catalog, n.cityId);
            if (roll >= chance)
            {
                SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.NemesisStrike, n.id, OwnerIds.Player,
                    "Strike on " + n.displayName + " failed - grudge rises.");
                return CoreResult.Ok();
            }

            n.defeated = true;
            n.active = false;
            n.coupProgress = 0;
            int reward = Math.Max(0, cfg.nemesisDefeatDirtyReward);
            if (reward > 0)
            {
                long next = (long)state.player.dirtyCash + reward;
                if (!LaunderRules.HasLaunderingFront(state, catalog) && catalog != null)
                {
                    int cap = Math.Max(0, cfg.dirtyCap) + FrontPerkRules.DirtyCapBonus(state, catalog);
                    if (next > cap) next = cap;
                }
                if (next > int.MaxValue) next = int.MaxValue;
                state.player.dirtyCash = (int)next;
            }
            int respect = Math.Max(0, cfg.nemesisDefeatRespectReward);
            if (respect > 0)
            {
                state.player.respect = Clamp(state.player.respect + respect, cfg.respectMin, cfg.respectMax);
            }
            SimLog.Add(state, cfg, tick, n.cityId ?? "", WorldEventTypes.NemesisDefeated, n.id, OwnerIds.Player,
                n.displayName + " defeated in " + cityLabel + ": +$" + SimLog.N(reward) + ", +" + SimLog.N(respect) + " Respect.");
            return CoreResult.Ok();
        }

        private static int PlayerStockpileIn(CityState city)
        {
            if (city == null || city.businesses == null) return 0;
            long total = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b != null && b.owner == OwnerIds.Player && b.stockpile > 0) total += b.stockpile;
            }
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        private static void SkimFromStockpiles(CityState city, int amount)
        {
            int remaining = amount;
            for (int i = 0; i < city.businesses.Count && remaining > 0; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player || b.stockpile <= 0) continue;
                int take = Math.Min(b.stockpile, remaining);
                b.stockpile -= take;
                remaining -= take;
            }
        }

        private static string SiteLabel(WorldCatalog catalog, BusinessState business)
        {
            BusinessData def = catalog != null ? catalog.FindBusinessByKind(business.kind) : null;
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return business.siteId ?? "";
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
