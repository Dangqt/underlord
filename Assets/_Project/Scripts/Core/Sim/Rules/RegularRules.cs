using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>Wave B — what a sale did to the city's regulars (returned by RegularRules.RecordSale).</summary>
    public sealed class RegularSaleOutcome
    {
        public bool matched = false;
        public bool created = false;
        public bool servedDemanding = false;
        public bool hooked = false;
        public bool becameDemanding = false;
        public RegularState regular = null;
    }

    /// <summary>
    /// Wave B (v7) — customer preferences and regulars. Pure, engine-free, deterministic.
    ///
    /// Preferences (CityState.preferences, one ProductPreference per catalog product):
    ///   EnsurePreferences seeds each weight to preferenceDefaultWeight (1.0) except products
    ///   whose ProductData.scheme equals the city's featured scheme (first non-None scheme among
    ///   its sites' BusinessData.scheme) which get preferenceHomeSchemeWeight (1.25).
    ///   SalePreferenceBonusPercent returns preferenceSaleBonusPercent (10) when the product's
    ///   weight is &gt; 1 (GameManager.Sell adds it to the price).
    ///
    /// Regulars (PlayerProgress.regulars, cap regularCap 64):
    ///   RecordSale(cityId, productId, effectId): finds the first regular in that city whose
    ///   favouriteProductId == productId OR favouriteEffectId == effectId. A matching sale adds
    ///   +regularDependencePerSale (4) — or +regularDependencePerSaleBoth (8) when BOTH match —
    ///   clamped 0..100, sets lastServedTick. If a regular has demanding == true, serving them
    ///   clears demanding (SaleResult / DemandingTipPercent pays regularDemandingTipPercent 20%
    ///   more when a matching demanding regular exists). When dependence reaches regularHookedAt
    ///   (60) the outcome reports hooked; at regularDemandingAt (70) the regular becomes demanding.
    ///   If no regular matches and the list is below regularCap, a new RegularState is created
    ///   (id regular_&lt;n&gt;, displayName "Regular &lt;n&gt;", favourite = this sale's product and
    ///   effect). ProcessDailyRollover lowers every regular's dependence by regularDependenceDecay
    ///   (1) per day (demanding stays set until the regular is served or... see Serve note).
    /// </summary>
    public static class RegularRules
    {
        /// <summary>Seeds CityState.preferences when empty (one ProductPreference per catalog product).</summary>
        public static void EnsurePreferences(CityState city, CityData cityData, WorldCatalog catalog, BalanceConfig cfg)
        {
            if (city == null) return;
            if (city.preferences == null) city.preferences = new List<ProductPreference>();
            if (city.preferences.Count > 0) return;
            if (catalog == null || catalog.products == null) return;
            BalanceConfig c = cfg ?? new BalanceConfig();
            MoneyScheme featured = FeaturedScheme(cityData, catalog);
            for (int i = 0; i < catalog.products.Count; i++)
            {
                ProductData p = catalog.products[i];
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                ProductPreference pref = new ProductPreference();
                pref.productId = p.id;
                pref.weight = (featured != MoneyScheme.None && p.scheme == featured) ? c.preferenceHomeSchemeWeight : c.preferenceDefaultWeight;
                city.preferences.Add(pref);
            }
        }

        /// <summary>The city's featured scheme: the first non-None BusinessData.scheme among its sites, else None.</summary>
        public static MoneyScheme FeaturedScheme(CityData cityData, WorldCatalog catalog)
        {
            if (cityData == null || cityData.businessSites == null || catalog == null) return MoneyScheme.None;
            for (int i = 0; i < cityData.businessSites.Count; i++)
            {
                BusinessSiteData site = catalog.FindSite(cityData.businessSites[i]);
                if (site == null) continue;
                BusinessData def = catalog.FindBusinessByKind(site.kind);
                if (def != null && def.scheme != MoneyScheme.None) return def.scheme;
            }
            return MoneyScheme.None;
        }

        /// <summary>Preference weight for a product in a city (1 when absent).</summary>
        public static float PreferenceWeight(CityState city, string productId)
        {
            if (city == null || city.preferences == null || string.IsNullOrEmpty(productId)) return 1f;
            for (int i = 0; i < city.preferences.Count; i++)
            {
                ProductPreference pref = city.preferences[i];
                if (pref != null && pref.productId == productId) return pref.weight;
            }
            return 1f;
        }

        /// <summary>Extra percent added to a sale price for a preferred product: preferenceSaleBonusPercent when weight &gt; 1, else 0.</summary>
        public static int SalePreferenceBonusPercent(CityState city, BalanceConfig cfg, string productId)
        {
            if (city == null || cfg == null) return 0;
            float weight = PreferenceWeight(city, productId);
            if (weight <= 1f) return 0;
            // The tunable is the flat bonus percent for any preferred product (weight > 1).
            return cfg.preferenceSaleBonusPercent;
        }

        public static RegularState FindRegular(WorldState state, string regularId)
        {
            if (state == null || state.player == null || state.player.regulars == null || string.IsNullOrEmpty(regularId)) return null;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r != null && r.id == regularId) return r;
            }
            return null;
        }

        /// <summary>First regular in the city whose favourite product OR favourite effect matches (list order), else null.</summary>
        public static RegularState FindMatch(WorldState state, string cityId, string productId, string effectId)
        {
            if (state == null || state.player == null || state.player.regulars == null || string.IsNullOrEmpty(cityId)) return null;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r == null || r.cityId != cityId) continue;
                bool productMatch = !string.IsNullOrEmpty(productId) && r.favouriteProductId == productId;
                bool effectMatch = !string.IsNullOrEmpty(effectId) && r.favouriteEffectId == effectId;
                if (productMatch || effectMatch) return r;
            }
            return null;
        }

        /// <summary>First demanding regular in a city (list order), else null.</summary>
        public static RegularState FirstDemanding(WorldState state, string cityId)
        {
            if (state == null || state.player == null || state.player.regulars == null) return null;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r != null && r.demanding && r.cityId == cityId) return r;
            }
            return null;
        }

        /// <summary>regularDemandingTipPercent when a demanding regular in the city matches this product / effect, else 0.</summary>
        public static int DemandingTipPercent(WorldState state, BalanceConfig cfg, string cityId, string productId, string effectId)
        {
            if (state == null || state.player == null || state.player.regulars == null || cfg == null) return 0;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r == null || !r.demanding || r.cityId != cityId) continue;
                bool productMatch = !string.IsNullOrEmpty(productId) && r.favouriteProductId == productId;
                bool effectMatch = !string.IsNullOrEmpty(effectId) && r.favouriteEffectId == effectId;
                if (productMatch || effectMatch) return cfg.regularDemandingTipPercent;
            }
            return 0;
        }

        /// <summary>Records a sale (or deal) against the city's regulars; see the class summary for the rules.</summary>
        public static RegularSaleOutcome RecordSale(WorldState state, BalanceConfig cfg, WorldCatalog catalog, string cityId, string productId, string effectId, long tick)
        {
            RegularSaleOutcome outcome = new RegularSaleOutcome();
            if (state == null || state.player == null || cfg == null || string.IsNullOrEmpty(cityId) || string.IsNullOrEmpty(productId)) return outcome;
            PlayerProgress p = state.player;
            if (p.regulars == null) p.regulars = new List<RegularState>();
            string effect = effectId ?? "";
            RegularState regular = FindMatch(state, cityId, productId, effect);
            bool productMatch;
            bool effectMatch;
            if (regular == null)
            {
                int cap = cfg.regularCap < 0 ? 0 : cfg.regularCap;
                if (p.regulars.Count >= cap) return outcome;
                int n = p.regulars.Count + 1;
                string id = "regular_" + n;
                while (FindRegular(state, id) != null) { n++; id = "regular_" + n; }
                regular = new RegularState();
                regular.id = id;
                regular.cityId = cityId;
                regular.displayName = "Regular " + n;
                regular.favouriteProductId = productId;
                regular.favouriteEffectId = effect;
                regular.dependence = 0;
                regular.lastServedTick = tick;
                regular.demanding = false;
                p.regulars.Add(regular);
                outcome.created = true;
                productMatch = true;
                effectMatch = false;
            }
            else
            {
                productMatch = regular.favouriteProductId == productId;
                effectMatch = !string.IsNullOrEmpty(effect) && regular.favouriteEffectId == effect;
            }

            int before = regular.dependence;
            bool wasDemanding = regular.demanding;
            if (wasDemanding)
            {
                regular.demanding = false;
                outcome.servedDemanding = true;
            }
            int gain = (productMatch && effectMatch) ? cfg.regularDependencePerSaleBoth : cfg.regularDependencePerSale;
            int dep = before + gain;
            if (dep > 100) dep = 100;
            if (dep < 0) dep = 0;
            regular.dependence = dep;
            regular.lastServedTick = tick;

            if (before < cfg.regularHookedAt && dep >= cfg.regularHookedAt) outcome.hooked = true;
            if (!wasDemanding && dep >= cfg.regularDemandingAt)
            {
                regular.demanding = true;
                outcome.becameDemanding = true;
            }
            outcome.matched = true;
            outcome.regular = regular;
            return outcome;
        }

        /// <summary>Day rollover: every regular loses regularDependenceDecay dependence (floored at 0).</summary>
        public static void ProcessDailyRollover(WorldState state, BalanceConfig cfg, long tick)
        {
            if (state == null || state.player == null || cfg == null || state.player.regulars == null) return;
            int decay = cfg.regularDependenceDecay < 0 ? 0 : cfg.regularDependenceDecay;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r == null) continue;
                int d = r.dependence - decay;
                if (d < 0) d = 0;
                r.dependence = d;
            }
        }
    }
}
