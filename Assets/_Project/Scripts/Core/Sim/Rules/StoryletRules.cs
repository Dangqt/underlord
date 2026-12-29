using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>
    /// Storylets / side stories (L9). Pure, engine-free, deterministic. StoryletData keeps its
    /// original empty-schema fields (id, preconditions, cooldownTicks, priority, dialogueTreeId,
    /// worldEffects); the strings carry a small rule grammar:
    ///
    /// Preconditions (every entry must hold — AND; an unknown precondition fails closed):
    ///   day>=N            GameClock.DayOf(tick, cfg) >= N
    ///   sites>=N          player-owned business sites across all cities >= N
    ///   controls>=N       distinct captured cities (player.capturedCityIds) >= N
    ///   dirty>=N          player.dirtyCash >= N
    ///   clean>=N          player.cleanCash >= N
    ///   heat_any>=N       any city's Heat >= N
    ///   audit_any>=N      any city's auditHeat >= N
    ///   evidence>=N       case file weight (CaseFileRules.TotalWeight) >= N
    ///   shells>=N         PlayerProgress.shells count >= N
    ///   crisis_resolved>=N  PlayerProgress.crisesResolved >= N
    ///   lieutenant:<archetypeId>  an active lieutenant of that archetype exists
    ///   trait:<traitId>   a recruited underling whose UnderlinkData.traitId matches, or a lieutenant whose traitId matches
    ///   nemesis_defeated>=N  defeated nemeses >= N
    ///   finale            PlayerProgress.finaleComplete
    ///   not_finale        !PlayerProgress.finaleComplete
    ///
    /// Cooldown: a StoryletRecord { storyletId, lastFiredTick } is written when the director offers
    /// the storylet. cooldownTicks &lt; 0 → offered only once ever; 0 → may be offered again as
    /// soon as it is resolved; N → eligible again at tick >= lastFiredTick + N.
    ///
    /// worldEffects (choice 0 = take the deal, choice 1 = decline):
    ///   an entry prefixed "alt:" applies ONLY when choice == 1 (prefix stripped); every other
    ///   entry applies ONLY when choice == 0. Effect forms:
    ///     dirty:+N | clean:+N | heat:+N (current city) | audit:+N (current city)
    ///     respect:+N | morale:+N (active lieutenants) | grudge:+N / standing:+N (active nemeses)
    ///     evidence:ev_XX  (CaseFileRules.AddEvidence)
    ///     units:<productId>:+N  (adds N units of the product to the current city's crate)
    ///   Unknown effect strings are ignored.
    ///
    /// StoryletDirector.Evaluate(state, cfg, catalog, tick) picks at most one storylet into
    /// PlayerProgress.pendingStoryletId when nothing is pending (highest priority first, catalog
    /// order on ties) and logs StoryletOffered; GameManager.TryResolveStorylet(storyletId, choice)
    /// calls StoryletRules.Resolve, clears pending and logs StoryletResolved.
    /// </summary>
    public static class StoryletRules
    {
        public static StoryletRecord HistoryOf(PlayerProgress player, string storyletId)
        {
            if (player == null || player.storyletHistory == null || string.IsNullOrEmpty(storyletId)) return null;
            for (int i = 0; i < player.storyletHistory.Count; i++)
            {
                StoryletRecord r = player.storyletHistory[i];
                if (r != null && r.storyletId == storyletId) return r;
            }
            return null;
        }

        /// <summary>True when the storylet is off cooldown at this tick (never-fired, cooldown elapsed, or repeatable).</summary>
        public static bool OffCooldown(PlayerProgress player, StoryletData def, long tick)
        {
            if (def == null) return false;
            StoryletRecord record = HistoryOf(player, def.id);
            if (record == null) return true;
            if (def.cooldownTicks < 0) return false;
            if (def.cooldownTicks == 0) return true;
            return tick >= record.lastFiredTick + def.cooldownTicks;
        }

        /// <summary>True when all preconditions hold and the storylet is off cooldown at this tick.</summary>
        public static bool IsEligible(WorldState state, BalanceConfig cfg, WorldCatalog catalog, StoryletData def, long tick)
        {
            if (state == null || state.player == null || cfg == null || def == null) return false;
            if (!OffCooldown(state.player, def, tick)) return false;
            if (def.preconditions == null) return true;
            for (int i = 0; i < def.preconditions.Count; i++)
            {
                if (!CheckPrecondition(state, cfg, catalog, def.preconditions[i], tick)) return false;
            }
            return true;
        }

        /// <summary>Evaluates one precondition string (see the class summary). Unknown / empty → false.</summary>
        public static bool CheckPrecondition(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string precondition, long tick)
        {
            if (state == null || state.player == null || cfg == null || string.IsNullOrEmpty(precondition)) return false;
            PlayerProgress p = state.player;
            string text = precondition.Trim();
            if (text == "finale") return p.finaleComplete;
            if (text == "not_finale") return !p.finaleComplete;
            if (text.StartsWith("lieutenant:", StringComparison.Ordinal))
            {
                string archetype = text.Substring("lieutenant:".Length);
                if (p.lieutenants == null) return false;
                for (int i = 0; i < p.lieutenants.Count; i++)
                {
                    LieutenantState lt = p.lieutenants[i];
                    if (lt != null && lt.status == LieutenantStatuses.Active && lt.archetypeId == archetype) return true;
                }
                return false;
            }
            if (text.StartsWith("trait:", StringComparison.Ordinal))
            {
                string traitId = text.Substring("trait:".Length);
                if (string.IsNullOrEmpty(traitId)) return false;
                if (p.underlings != null && catalog != null)
                {
                    for (int i = 0; i < p.underlings.Count; i++)
                    {
                        UnderlingAssignment a = p.underlings[i];
                        if (a == null) continue;
                        UnderlinkData def = catalog.FindUnderlink(a.underlingId);
                        if (def != null && def.traitId == traitId) return true;
                    }
                }
                if (p.lieutenants != null)
                {
                    for (int i = 0; i < p.lieutenants.Count; i++)
                    {
                        LieutenantState lt = p.lieutenants[i];
                        if (lt != null && lt.status == LieutenantStatuses.Active && lt.traitId == traitId) return true;
                    }
                }
                return false;
            }
            string key;
            int threshold;
            if (!TryParseThreshold(text, out key, out threshold)) return false;
            switch (key)
            {
                case "day": return GameClock.DayOf(tick, cfg) >= threshold;
                case "sites": return OwnedSiteCount(state) >= threshold;
                case "controls": return DistinctCaptured(p) >= threshold;
                case "dirty": return p.dirtyCash >= threshold;
                case "clean": return p.cleanCash >= threshold;
                case "heat_any": return AnyCity(state, true) >= threshold;
                case "audit_any": return AnyCity(state, false) >= threshold;
                case "evidence": return CaseFileRules.TotalWeight(state) >= threshold;
                case "shells": return ShellRules.Count(state) >= threshold;
                case "crisis_resolved": return p.crisesResolved >= threshold;
                case "nemesis_defeated": return DefeatedNemeses(p) >= threshold;
                default: return false;
            }
        }

        private static bool TryParseThreshold(string text, out string key, out int threshold)
        {
            key = "";
            threshold = 0;
            int at = text.IndexOf(">=", StringComparison.Ordinal);
            if (at <= 0) return false;
            key = text.Substring(0, at);
            return int.TryParse(text.Substring(at + 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out threshold);
        }

        private static int OwnedSiteCount(WorldState state)
        {
            if (state.cities == null) return 0;
            int owned = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city == null || city.businesses == null) continue;
                for (int j = 0; j < city.businesses.Count; j++)
                {
                    BusinessState b = city.businesses[j];
                    if (b != null && b.owner == OwnerIds.Player) owned++;
                }
            }
            return owned;
        }

        private static int DistinctCaptured(PlayerProgress p)
        {
            if (p.capturedCityIds == null) return 0;
            int count = 0;
            for (int i = 0; i < p.capturedCityIds.Count; i++)
            {
                string id = p.capturedCityIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                bool seen = false;
                for (int j = 0; j < i; j++)
                {
                    if (p.capturedCityIds[j] == id) { seen = true; break; }
                }
                if (!seen) count++;
            }
            return count;
        }

        private static int AnyCity(WorldState state, bool heat)
        {
            if (state.cities == null) return 0;
            int best = 0;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState c = state.cities[i];
                if (c == null) continue;
                int value = heat ? c.heat : c.auditHeat;
                if (value > best) best = value;
            }
            return best;
        }

        private static int DefeatedNemeses(PlayerProgress p)
        {
            if (p.nemeses == null) return 0;
            int count = 0;
            for (int i = 0; i < p.nemeses.Count; i++)
            {
                NemesisState n = p.nemeses[i];
                if (n != null && n.defeated) count++;
            }
            return count;
        }

        /// <summary>Picks the highest-priority eligible storylet (catalog order on ties), or null.</summary>
        public static StoryletData Pick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null || catalog == null || catalog.storylets == null) return null;
            StoryletData best = null;
            for (int i = 0; i < catalog.storylets.Count; i++)
            {
                StoryletData def = catalog.storylets[i];
                if (def == null || string.IsNullOrEmpty(def.id)) continue;
                if (!IsEligible(state, cfg, catalog, def, tick)) continue;
                if (best == null || def.priority > best.priority) best = def;
            }
            return best;
        }

        /// <summary>Applies the chosen branch of a storylet and clears the pending id. Caller logs the event.</summary>
        public static CoreResult Resolve(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string storyletId, int choice, long tick)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return CoreResult.Fail("storylet state unavailable");
            if (choice != 0 && choice != 1) return CoreResult.Fail("choice must be 0 or 1");
            string pending = state.player.pendingStoryletId ?? "";
            if (string.IsNullOrEmpty(pending)) return CoreResult.Fail("no storylet pending");
            if (pending != storyletId) return CoreResult.Fail("storylet not pending: '" + (storyletId ?? "") + "'");
            StoryletData def = catalog.FindStorylet(storyletId);
            if (def == null) return CoreResult.Fail("unknown storylet: '" + (storyletId ?? "") + "'");
            if (def.worldEffects != null)
            {
                for (int i = 0; i < def.worldEffects.Count; i++)
                {
                    string raw = def.worldEffects[i];
                    if (string.IsNullOrEmpty(raw)) continue;
                    string effect = raw.Trim();
                    bool alt = effect.StartsWith("alt:", StringComparison.Ordinal);
                    if (alt) effect = effect.Substring(4);
                    if (alt != (choice == 1)) continue;
                    ApplyEffect(state, cfg, catalog, effect, tick);
                }
            }
            state.player.pendingStoryletId = "";
            return CoreResult.Ok();
        }

        /// <summary>Applies one effect token (see the class summary). Unknown tokens are ignored.</summary>
        public static void ApplyEffect(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string effect, long tick)
        {
            if (state == null || state.player == null || cfg == null || string.IsNullOrEmpty(effect)) return;
            string token = effect.Trim();
            if (token.StartsWith("evidence:", StringComparison.Ordinal))
            {
                CaseFileRules.AddEvidence(state, cfg, token.Substring("evidence:".Length), tick);
                return;
            }
            if (token.StartsWith("units:", StringComparison.Ordinal))
            {
                string[] parts = token.Split(':');
                if (parts.Length < 3) return;
                int units = ParseInt(parts[2]);
                if (units <= 0 || catalog == null) return;
                ProductData product = catalog.FindProduct(parts[1]);
                if (product == null) return;
                CityState city = state.FindCity(state.player.currentCityId);
                if (city == null) return;
                if (city.crate == null) city.crate = new List<BottleStock>();
                BottleStocks.Add(city.crate, product.id, MixCalculator.StandardQualityPercent(cfg), units);
                return;
            }
            int colon = token.IndexOf(':');
            if (colon <= 0) return;
            string key = token.Substring(0, colon);
            int delta = ParseInt(token.Substring(colon + 1));
            if (delta == 0) return;
            PlayerProgress p = state.player;
            switch (key)
            {
                case "dirty":
                {
                    long next = (long)p.dirtyCash + delta;
                    if (next < 0) next = 0;
                    if (delta > 0 && catalog != null && !LaunderRules.HasLaunderingFront(state, catalog))
                    {
                        int cap = Math.Max(0, cfg.dirtyCap) + FrontPerkRules.DirtyCapBonus(state, catalog);
                        if (next > cap) next = cap;
                    }
                    p.dirtyCash = next > int.MaxValue ? int.MaxValue : (int)next;
                    break;
                }
                case "clean":
                {
                    long next = (long)p.cleanCash + delta;
                    p.cleanCash = next < 0 ? 0 : (next > int.MaxValue ? int.MaxValue : (int)next);
                    break;
                }
                case "heat":
                {
                    CityState city = state.FindCity(p.currentCityId);
                    if (city != null)
                    {
                        int heatDelta = CityTraitRules.ApplyHeatDelta(delta, catalog != null ? catalog.FindCity(city.cityId) : null);
                        city.heat = Clamp(city.heat + heatDelta, cfg.heatMin, cfg.heatMax);
                    }
                    break;
                }
                case "audit":
                {
                    CityState city = state.FindCity(p.currentCityId);
                    if (city != null)
                    {
                        int max = cfg.auditHeatMax > 0 ? cfg.auditHeatMax : AuditRules.AuditHeatCap;
                        city.auditHeat = Clamp(city.auditHeat + delta, 0, max);
                    }
                    break;
                }
                case "respect":
                    p.respect = Clamp(p.respect + delta, cfg.respectMin, cfg.respectMax);
                    break;
                case "morale":
                    if (p.lieutenants != null)
                    {
                        for (int i = 0; i < p.lieutenants.Count; i++)
                        {
                            LieutenantState lt = p.lieutenants[i];
                            if (lt != null && lt.status == LieutenantStatuses.Active) lt.morale = Clamp(lt.morale + delta, 0, 100);
                        }
                    }
                    break;
                case "grudge":
                    if (p.nemeses != null)
                    {
                        for (int i = 0; i < p.nemeses.Count; i++)
                        {
                            NemesisState n = p.nemeses[i];
                            if (n != null && n.active && !n.defeated) n.grudge = Clamp(n.grudge + delta, 0, 100);
                        }
                    }
                    break;
                case "standing":
                    if (p.nemeses != null)
                    {
                        for (int i = 0; i < p.nemeses.Count; i++)
                        {
                            NemesisState n = p.nemeses[i];
                            if (n != null && n.active && !n.defeated) n.standing = Clamp(n.standing + delta, -100, 100);
                        }
                    }
                    break;
            }
        }

        private static int ParseInt(string text)
        {
            int value;
            if (int.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            return 0;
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
