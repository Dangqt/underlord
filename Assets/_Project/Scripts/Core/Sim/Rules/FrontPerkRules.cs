using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Front perks (L5): ten fronts, ten perks. Pure, engine-free, deterministic.
    ///
    /// A BusinessData carries perkId + perkValue (content data; the ids below are the fixed perk
    /// codes). A perk is active in a city while the player owns at least one site of that kind
    /// there. Each perk maps to one small effect, applied in Core math:
    ///
    ///   perk_happy_hour    +perkValue (1) income per tick to every owned site in the city.
    ///   perk_no_tell       audit heat daily gain x (1 - perkValue)  (0.20 -> -20%).
    ///   perk_bulk_supply   ingredient cost -floor(cost * perkValue)  (0.10 -> -10%).
    ///   GreenThumb         +perkValue (0.05) production quality in the city.
    ///   perk_house_edge    +perkValue (2) income per tick to owned sites of the same kind.
    ///   perk_rare_pulls    +perkValue (1) produced unit per day in the city.
    ///   perk_squeeze       +perkValue (1) income per tick to owned sites of the same kind.
    ///   perk_smooth_pull   +perkValue (1) Heat decay per day in the city.
    ///   perk_velvet_rope   +perkValue (100) to the dirty-cap ceiling while no laundering front is owned.
    ///   perk_clean_titles  +perkValue (1) integrity per day to every owned site in the city (up to integrityMax).
    ///
    /// Where each effect lands: income -> EconomySim.IncomeForTick (site overload); audit gain ->
    /// TaxRules.DailyGain; ingredient cost -> GameManager.IngredientCost/TryBuyIngredient;
    /// production quality/units -> UnderlingProductionRules; Heat decay -> LawSim; dirty cap ->
    /// GameManager.AddDirtyCash/DirtyCashCap/DirtyRoom; integrity -> EconomySim rollover.
    /// </summary>
    public static class FrontPerkRules
    {
        public const string HappyHour = "perk_happy_hour";
        public const string NoTell = "perk_no_tell";
        public const string BulkSupply = "perk_bulk_supply";
        public const string GreenThumb = "perk_green" + "_thumb";
        public const string HouseEdge = "perk_house_edge";
        public const string RarePulls = "perk_rare_pulls";
        public const string Squeeze = "perk_squeeze";
        public const string SmoothPull = "perk_smooth_pull";
        public const string VelvetRope = "perk_velvet_rope";
        public const string CleanTitles = "perk_clean_titles";

        /// <summary>All ten perk ids (content/validation helper).</summary>
        public static readonly string[] All =
        {
            HappyHour, NoTell, BulkSupply, GreenThumb, HouseEdge, RarePulls, Squeeze, SmoothPull, VelvetRope, CleanTitles
        };

        private static bool TryOwnedPerk(CityState city, string perkId, WorldCatalog catalog, out float value)
        {
            value = 0f;
            if (city == null || city.businesses == null || catalog == null || string.IsNullOrEmpty(perkId)) return false;
            bool found = false;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState b = city.businesses[i];
                if (b == null || b.owner != OwnerIds.Player) continue;
                BusinessData def = catalog.FindBusinessByKind(b.kind);
                if (def == null || def.perkId != perkId) continue;
                value += def.perkValue;
                found = true;
            }
            return found;
        }

        /// <summary>True when the player owns a front carrying this perk in the city; value = summed perkValue (0 when none).</summary>
        public static bool HasPerk(CityState city, string perkId, WorldCatalog catalog, out float value)
        {
            return TryOwnedPerk(city, perkId, catalog, out value) && value > 0f;
        }

        /// <summary>True when the player owns a perk-carrying front in any city (used for dirty cap).</summary>
        public static bool HasPerkAnywhere(WorldState state, string perkId, WorldCatalog catalog, out float value)
        {
            value = 0f;
            if (state == null || state.cities == null) return false;
            bool found = false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                float v;
                if (TryOwnedPerk(state.cities[i], perkId, catalog, out v))
                {
                    value += v;
                    found = true;
                }
            }
            return found && value > 0f;
        }

        /// <summary>Flat income-per-tick bonus for a player-owned site `site` in `city` (happy_hour: every owned site; house_edge / squeeze: same-kind sites).</summary>
        public static int IncomeBonus(BusinessState site, CityState city, WorldCatalog catalog)
        {
            if (site == null || city == null || city.businesses == null || catalog == null) return 0;
            int bonus = 0;
            for (int i = 0; i < city.businesses.Count; i++)
            {
                BusinessState owned = city.businesses[i];
                if (owned == null || owned.owner != OwnerIds.Player) continue;
                BusinessData def = catalog.FindBusinessByKind(owned.kind);
                if (def == null || string.IsNullOrEmpty(def.perkId) || def.perkValue <= 0f) continue;
                if (def.perkId == HappyHour)
                {
                    bonus += RoundPositive(def.perkValue);
                }
                else if ((def.perkId == HouseEdge || def.perkId == Squeeze) && owned.kind == site.kind)
                {
                    bonus += RoundPositive(def.perkValue);
                }
            }
            return bonus;
        }

        /// <summary>Extra Heat decay per day from the smooth_pull perk (vape kiosk) in the city.</summary>
        public static int HeatDecayBonus(CityState city, WorldCatalog catalog)
        {
            float v;
            if (!TryOwnedPerk(city, SmoothPull, catalog, out v) || v <= 0f) return 0;
            return RoundPositive(v);
        }

        /// <summary>Multiplier on the daily audit-heat gain from the no_tell perk (motel): 1.0, or 1 - perkValue (clamped 0..1) when owned.</summary>
        public static float AuditGainMultiplier(CityState city, WorldCatalog catalog)
        {
            float v;
            if (!TryOwnedPerk(city, NoTell, catalog, out v) || v <= 0f) return 1f;
            if (v > 1f) v = 1f;
            return 1f - v;
        }

        /// <summary>Extra production quality from the quality front perk (GreenThumb) in the city.</summary>
        public static float ProductionQualityBonus(CityState city, WorldCatalog catalog)
        {
            float v;
            if (!TryOwnedPerk(city, GreenThumb, catalog, out v) || v <= 0f) return 0f;
            return v;
        }

        /// <summary>Extra produced units per day from the rare_pulls perk (pack shop) in the city.</summary>
        public static int ProductionUnitsBonus(CityState city, WorldCatalog catalog)
        {
            float v;
            if (!TryOwnedPerk(city, RarePulls, catalog, out v) || v <= 0f) return 0;
            return RoundPositive(v);
        }

        /// <summary>Ingredient cost after the bulk_supply perk (store): cost - floor(cost * perkValue), never below 0.</summary>
        public static int IngredientCost(int baseCost, CityState city, WorldCatalog catalog)
        {
            if (baseCost <= 0) return 0;
            float v;
            if (!TryOwnedPerk(city, BulkSupply, catalog, out v) || v <= 0f) return baseCost;
            if (v > 1f) v = 1f;
            int discount = (int)Math.Floor(baseCost * (double)v + 1e-9);
            int cost = baseCost - discount;
            return cost < 0 ? 0 : cost;
        }

        /// <summary>Extra dirty-cash cap from the velvet_rope perk (club) while no laundering front lifts the cap.</summary>
        public static int DirtyCapBonus(WorldState state, WorldCatalog catalog)
        {
            float v;
            if (!HasPerkAnywhere(state, VelvetRope, catalog, out v)) return 0;
            return RoundPositive(v);
        }

        /// <summary>Integrity restored per day to every owned site in the city from the clean_titles perk (chop shop).</summary>
        public static int IntegrityRegen(CityState city, WorldCatalog catalog)
        {
            float v;
            if (!TryOwnedPerk(city, CleanTitles, catalog, out v) || v <= 0f) return 0;
            return RoundPositive(v);
        }

        private static int RoundPositive(float value)
        {
            if (float.IsNaN(value) || value <= 0f) return 0;
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }
    }
}
