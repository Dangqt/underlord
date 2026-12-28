using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>Wave B — result of GameManager.TryCompleteDeal (also returned as a failure with success false + error).</summary>
    public sealed class DealCompleteResult
    {
        public bool success;
        public string error = "";
        /// <summary>Dirty dollars actually added (after the dirty cap).</summary>
        public int paid = 0;
        /// <summary>Units paid for: qty + courtesyUnits (on time).</summary>
        public int paidUnits = 0;
        /// <summary>Extra units paid on time (BalanceConfig.dealCourtesyBonusUnits).</summary>
        public int courtesyUnits = 0;
        /// <summary>Extra dirty dollars from the Curfew bonus (dealCurfewBonusPercent).</summary>
        public int curfewBonus = 0;
        public bool onTime = false;
    }

    /// <summary>
    /// Wave B (v7) — phone deal offers (DealOffer in PlayerProgress.dealOffers, PendingDeal in
    /// PlayerProgress.pendingDeals). Pure, engine-free, deterministic.
    ///
    /// Day rollover (EconomySim -> DealRules.ProcessRollover): expired offers are removed and an
    /// expired event is logged, open pending deals past their deadlineTick become DealStatuses.Expired,
    /// then dealOffersPerDay offers are generated for every owned scheme city: a city where the
    /// player owns a BusinessState whose BusinessData.scheme != None, OR whose crate holds a
    /// product (candidate products = catalog products whose ProductData.scheme is one of the
    /// owned front schemes, plus products present in the city crate; catalog order).
    ///
    /// Offer numbers (all BalanceConfig): qty in dealQtyMin..dealQtyMax, unitPrice =
    /// round(product.baseValue x MarketRules.ModifierFor(city, product) x respect band
    /// [dealPriceBandMin..dealPriceBandMax lerped by respect / respectMax] x (1 +
    /// dealRegularBonusPercent/100 when a regular in that city has this favourite product)),
    /// minimum $1; expiresTick = createdTick + dealOfferLifetimeTicks; districtId picked from
    /// the city's districts; deterministic RNG seeded (cityId, tick, RngSalts.Deal).
    ///
    /// Completion (GameManager.TryCompleteDeal): open deal, tick &lt;= deadlineTick, player carries
    /// qty units of the product (consumed from PlayerProgress.bottles). Pays (qty +
    /// dealCourtesyBonusUnits) x unitPrice dirty cash, +dealCurfewBonusPercent when the tick is in
    /// Curfew (ScheduleRules.IsCurfew). Status becomes Done. TryAcceptDeal moves an unexpired
    /// offer into a PendingDeal with deadlineTick = acceptedTick + dealDeadlineTicks.
    /// </summary>
    public static class DealRules
    {
        /// <summary>Candidate products for a city: owned-front scheme products + products in the city crate (catalog order).</summary>
        public static List<ProductData> CandidateProducts(WorldState state, WorldCatalog catalog, CityState city)
        {
            List<ProductData> list = new List<ProductData>();
            if (state == null || catalog == null || city == null || catalog.products == null) return list;
            List<MoneyScheme> schemes = new List<MoneyScheme>();
            if (city.businesses != null)
            {
                for (int i = 0; i < city.businesses.Count; i++)
                {
                    BusinessState b = city.businesses[i];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = catalog.FindBusinessByKind(b.kind);
                    if (def == null || def.scheme == MoneyScheme.None) continue;
                    if (!schemes.Contains(def.scheme)) schemes.Add(def.scheme);
                }
            }
            for (int p = 0; p < catalog.products.Count; p++)
            {
                ProductData product = catalog.products[p];
                if (product == null || string.IsNullOrEmpty(product.id)) continue;
                bool ok = product.scheme != MoneyScheme.None && schemes.Contains(product.scheme);
                if (!ok && city.crate != null)
                {
                    for (int s = 0; s < city.crate.Count; s++)
                    {
                        BottleStock stack = city.crate[s];
                        if (stack != null && stack.productId == product.id && stack.count > 0) { ok = true; break; }
                    }
                }
                if (ok) list.Add(product);
            }
            return list;
        }

        /// <summary>Unit price for a product in a city (see class summary for the exact formula).</summary>
        public static int UnitPrice(WorldState state, BalanceConfig cfg, WorldCatalog catalog, CityState city, ProductData product)
        {
            if (state == null || state.player == null || cfg == null || city == null || product == null) return 0;
            float market = MarketRules.ModifierFor(city, product.id);
            float respect = state.player.respect;
            if (respect < 0f) respect = 0f;
            float respectMax = cfg.respectMax > 0 ? cfg.respectMax : 1f;
            float fraction = respect / respectMax;
            if (fraction > 1f) fraction = 1f;
            float band = cfg.dealPriceBandMin + (cfg.dealPriceBandMax - cfg.dealPriceBandMin) * fraction;
            float regularMult = 1f;
            if (HasRegularFavourite(state, city.cityId, product.id))
            {
                regularMult = 1f + cfg.dealRegularBonusPercent / 100f;
            }
            double price = (double)product.baseValue * (double)market * (double)band * (double)regularMult;
            int rounded = (int)Math.Round(price, MidpointRounding.AwayFromZero);
            return rounded < 1 ? 1 : rounded;
        }

        private static bool HasRegularFavourite(WorldState state, string cityId, string productId)
        {
            if (state.player == null || state.player.regulars == null) return false;
            for (int i = 0; i < state.player.regulars.Count; i++)
            {
                RegularState r = state.player.regulars[i];
                if (r != null && r.cityId == cityId && r.favouriteProductId == productId) return true;
            }
            return false;
        }

        /// <summary>
        /// Generates up to dealOffersPerDay offers per owned scheme city (capped by dealOfferCap
        /// total open offers) and appends them to PlayerProgress.dealOffers; returns the new offers.
        /// Logs a deal_offered event per offer.
        /// </summary>
        public static List<DealOffer> GenerateOffers(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            List<DealOffer> created = new List<DealOffer>();
            if (state == null || state.player == null || cfg == null || catalog == null || state.cities == null) return created;
            PlayerProgress p = state.player;
            if (p.dealOffers == null) p.dealOffers = new List<DealOffer>();
            int perDay = cfg.dealOffersPerDay < 0 ? 0 : cfg.dealOffersPerDay;
            int cap = cfg.dealOfferCap < 0 ? 0 : cfg.dealOfferCap;
            int qtyMin = cfg.dealQtyMin < 1 ? 1 : cfg.dealQtyMin;
            int qtyMax = cfg.dealQtyMax < qtyMin ? qtyMin : cfg.dealQtyMax;
            int lifetime = cfg.dealOfferLifetimeTicks < 1 ? 1 : cfg.dealOfferLifetimeTicks;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                if (p.dealOffers.Count >= cap) break;
                CityState city = state.cities[ci];
                if (city == null) continue;
                List<ProductData> candidates = CandidateProducts(state, catalog, city);
                if (candidates.Count == 0) continue;
                DeterministicRng rng = DeterministicRng.Create(city.cityId ?? "", tick, RngSalts.Deal);
                CityData cityData = catalog.FindCity(city.cityId);
                int districtCount = cityData != null && cityData.districts != null ? cityData.districts.Count : 0;
                for (int k = 0; k < perDay; k++)
                {
                    if (p.dealOffers.Count >= cap) break;
                    ProductData product = candidates[rng.NextInt(candidates.Count)];
                    int qty = rng.NextRange(qtyMin, qtyMax);
                    string districtId = districtCount > 0 ? (cityData.districts[rng.NextInt(districtCount)].id ?? "") : "";
                    int unitPrice = UnitPrice(state, cfg, catalog, city, product);
                    DealOffer offer = new DealOffer();
                    offer.id = NextOfferId(p.dealOffers);
                    offer.cityId = city.cityId ?? "";
                    offer.districtId = districtId;
                    offer.productId = product.id;
                    offer.qty = qty;
                    offer.unitPrice = unitPrice;
                    offer.createdTick = tick;
                    offer.expiresTick = tick + lifetime;
                    offer.kind = DealKinds.Phone;
                    p.dealOffers.Add(offer);
                    created.Add(offer);
                    SimLog.Add(state, cfg, tick, offer.cityId, WorldEventTypes.DealOffered, "buyer", offer.id,
                        "New order: " + product.displayName + " x" + SimLog.N(qty) + " · $" + SimLog.N(unitPrice) + "/unit"
                        + (districtId.Length > 0 ? " · " + districtId : "") + " · expires in " + SimLog.N(lifetime) + "h");
                }
            }
            return created;
        }

        /// <summary>
        /// Rollover pass: removes expired offers (logs deal_expired), expires open pending deals
        /// past deadlineTick (status Expired + deal_expired), and on a day rollover tick generates
        /// the new offers.
        /// </summary>
        public static void ProcessRollover(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick)
        {
            if (state == null || state.player == null || cfg == null) return;
            PlayerProgress p = state.player;
            if (p.dealOffers == null) p.dealOffers = new List<DealOffer>();
            for (int i = p.dealOffers.Count - 1; i >= 0; i--)
            {
                DealOffer offer = p.dealOffers[i];
                if (offer == null) { p.dealOffers.RemoveAt(i); continue; }
                if (offer.expiresTick <= tick)
                {
                    p.dealOffers.RemoveAt(i);
                    SimLog.Add(state, cfg, tick, offer.cityId, WorldEventTypes.DealExpired, "buyer", offer.id, "Offer expired: " + offer.id + ".");
                }
            }
            if (p.pendingDeals == null) p.pendingDeals = new List<PendingDeal>();
            for (int i = 0; i < p.pendingDeals.Count; i++)
            {
                PendingDeal deal = p.pendingDeals[i];
                if (deal == null) continue;
                if (deal.status == DealStatuses.Open && deal.deadlineTick <= tick)
                {
                    deal.status = DealStatuses.Expired;
                    SimLog.Add(state, cfg, tick, deal.cityId, WorldEventTypes.DealExpired, "buyer", deal.id, "Deal expired: " + deal.id + ".");
                }
            }
            if (GameClock.IsDayRolloverTick(tick, cfg))
            {
                GenerateOffers(state, cfg, catalog, tick);
            }
        }

        /// <summary>Next free "offer_&lt;n&gt;" id for the existing offer list.</summary>
        public static string NextOfferId(List<DealOffer> existing)
        {
            int n = 1;
            while (OfferExists(existing, "offer_" + n)) n++;
            return "offer_" + n;
        }

        /// <summary>Next free "deal_&lt;n&gt;" id for the existing pending deal list.</summary>
        public static string NextDealId(List<PendingDeal> existing)
        {
            int n = 1;
            while (DealExists(existing, "deal_" + n)) n++;
            return "deal_" + n;
        }

        private static bool OfferExists(List<DealOffer> list, string id)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].id == id) return true;
            return false;
        }

        private static bool DealExists(List<PendingDeal> list, string id)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++) if (list[i] != null && list[i].id == id) return true;
            return false;
        }
    }
}
