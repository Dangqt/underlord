using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Regional supply / demand (L6). Pure, engine-free, deterministic.
    ///
    /// CityState.marketDemand holds one ProductDemand { productId, modifier } per product
    /// (modifier 1.0 neutral; seeded 1.0 for every catalog product at NewGame by EnsureDefaults;
    /// a missing entry reads as 1.0, so older saves keep neutral prices).
    ///
    /// MarketRules.Tick (called from EconomySim at each day rollover) walks every product for each
    /// city where the player owns at least one scheme-tagged front (BusinessData.scheme != None):
    ///   roll   = DeterministicRng(cityId, tick, RngSalts.MarketDemand).NextInt(2001) - 1000  (-1000..1000)
    ///   delta  = roll / 1000 * marketMaxStep (0.08)
    ///   next   = modifier + delta + (1 - modifier) * marketMeanReversion (0.10), clamped to
    ///            [marketMinModifier 0.75, marketMaxModifier 1.30], rounded to 3 decimals.
    /// Other cities keep their entries (usually 1.0) — the player's racket is what moves a market.
    ///
    /// GameManager.Sell multiplies the MixCalculator price by the product's modifier in the
    /// player's current city (AdjustedPrice: round AwayFromZero, never negative).
    /// </summary>
    public static class MarketRules
    {
        /// <summary>Adds a 1.0 ProductDemand entry for every catalog product the city is missing. Returns how many were added.</summary>
        public static int EnsureDefaults(CityState city, WorldCatalog catalog)
        {
            if (city == null || catalog == null || catalog.products == null) return 0;
            if (city.marketDemand == null) city.marketDemand = new List<ProductDemand>();
            int added = 0;
            for (int i = 0; i < catalog.products.Count; i++)
            {
                ProductData product = catalog.products[i];
                if (product == null || string.IsNullOrEmpty(product.id)) continue;
                if (FindEntry(city, product.id) != null) continue;
                city.marketDemand.Add(new ProductDemand { productId = product.id, modifier = 1f });
                added++;
            }
            return added;
        }

        private static ProductDemand FindEntry(CityState city, string productId)
        {
            if (city == null || city.marketDemand == null || string.IsNullOrEmpty(productId)) return null;
            for (int i = 0; i < city.marketDemand.Count; i++)
            {
                ProductDemand d = city.marketDemand[i];
                if (d != null && d.productId == productId) return d;
            }
            return null;
        }

        /// <summary>Current demand modifier for a product in a city (1.0 when unknown / no entry).</summary>
        public static float ModifierFor(WorldState state, string cityId, string productId)
        {
            if (state == null) return 1f;
            CityState city = state.FindCity(cityId);
            return ModifierFor(city, productId);
        }

        /// <summary>Current demand modifier for a product in a city (1.0 when unknown / no entry).</summary>
        public static float ModifierFor(CityState city, string productId)
        {
            ProductDemand d = FindEntry(city, productId);
            if (d == null || float.IsNaN(d.modifier) || float.IsInfinity(d.modifier) || d.modifier <= 0f) return 1f;
            return d.modifier;
        }

        /// <summary>Pure one-day step: modifier + step + (1 - modifier) * reversion, clamped and rounded to 3 decimals.</summary>
        public static float Step(float current, float step, BalanceConfig cfg)
        {
            BalanceConfig c = cfg ?? new BalanceConfig();
            float next = current + step + (1f - current) * c.marketMeanReversion;
            if (float.IsNaN(next) || next < c.marketMinModifier) next = c.marketMinModifier;
            if (next > c.marketMaxModifier) next = c.marketMaxModifier;
            return (float)Math.Round(next, 3, MidpointRounding.AwayFromZero);
        }

        /// <summary>True when the player owns at least one scheme-tagged front in the city (the market walks there).</summary>
        public static bool MarketActive(CityState city, WorldCatalog catalog)
        {
            return TaxRules.DirtyFrontCount(city, catalog) > 0;
        }

        /// <summary>
        /// Day rollover: walks every product's demand in every active city. Returns the number of
        /// cities whose market moved. No-op unless tick is a day rollover.
        /// </summary>
        public static int Tick(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || cfg == null || catalog == null || state.cities == null) return 0;
            if (!GameClock.IsDayRolloverTick(tick, cfg)) return 0;
            int moved = 0;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || !MarketActive(city, catalog)) continue;
                EnsureDefaults(city, catalog);
                DeterministicRng rng = DeterministicRng.Create(city.cityId, tick, RngSalts.MarketDemand);
                bool cityMoved = false;
                for (int pi = 0; pi < city.marketDemand.Count; pi++)
                {
                    ProductDemand d = city.marketDemand[pi];
                    if (d == null || string.IsNullOrEmpty(d.productId)) continue;
                    int roll = rng.NextInt(2001) - 1000;
                    float step = (roll / 1000f) * cfg.marketMaxStep;
                    float current = float.IsNaN(d.modifier) || d.modifier <= 0f ? 1f : d.modifier;
                    float next = Step(current, step, cfg);
                    if (Math.Abs(next - current) > 1e-6f) cityMoved = true;
                    d.modifier = next;
                }
                if (cityMoved) moved++;
            }
            return moved;
        }

        /// <summary>Sale price after the city's demand modifier: round(price * modifier) AwayFromZero, never below 0.</summary>
        public static int AdjustedPrice(int basePrice, float modifier)
        {
            if (basePrice <= 0) return 0;
            if (float.IsNaN(modifier) || float.IsInfinity(modifier) || modifier <= 0f) return basePrice;
            double value = basePrice * (double)modifier;
            int rounded = (int)Math.Round(value, MidpointRounding.AwayFromZero);
            return rounded < 0 ? 0 : rounded;
        }
    }
}
