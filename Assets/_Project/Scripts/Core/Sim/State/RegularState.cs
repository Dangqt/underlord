using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave B (v7) — a phone deal offer (PlayerProgress.dealOffers). Generated at the day
    /// rollover by DealRules for each owned scheme city; removed when accepted, declined or
    /// expired (expiresTick &lt;= tick).
    ///   id          "offer_&lt;n&gt;" (unique within the player's open offers)
    ///   cityId      CityState.cityId the buyer is in
    ///   districtId  a CityData.districts id of that city ("" when the city has none)
    ///   productId   ProductData.id the buyer wants
    ///   qty         1..dealQtyMax units
    ///   unitPrice   whole dollars per unit (baseValue x market modifier x respect band x regular bonus)
    ///   createdTick tick the offer was generated
    ///   expiresTick createdTick + BalanceConfig.dealOfferLifetimeTicks
    ///   kind        DealKinds.Phone ("phone")
    /// </summary>
    [Serializable]
    public class DealOffer
    {
        public string id = "";
        public string cityId = "";
        public string districtId = "";
        public string productId = "";
        public int qty = 1;
        public int unitPrice = 0;
        public long createdTick = 0;
        public long expiresTick = 0;
        public string kind = "";
    }

    /// <summary>
    /// Wave B — an accepted deal (PlayerProgress.pendingDeals). The player hands `qty` units of
    /// productId over before deadlineTick; status DealStatuses.Open / Done / Expired.
    /// paidUnits = qty + dealCourtesyBonusUnits when completed on time.
    /// </summary>
    [Serializable]
    public class PendingDeal
    {
        public string id = "";
        public string offerId = "";
        public string cityId = "";
        public string productId = "";
        public int qty = 1;
        public int unitPrice = 0;
        public long acceptedTick = 0;
        public long deadlineTick = 0;
        public string status = "";
    }

    /// <summary>
    /// Wave B (v7) — a repeat customer (PlayerProgress.regulars, cap regularCap 64). Created
    /// when a sale or deal matches no existing regular in that city (favourite = that sale's
    /// product and effect); dependence rises on matching sales (product OR effect +4, both +8),
    /// decays -1/day, hooked at regularHookedAt (60), demanding at regularDemandingAt (70).
    /// Serving a demanding regular (a matching sale) pays regularDemandingTipPercent more and
    /// clears demanding; DemandRegular(cityId) returns the first demanding regular.
    /// </summary>
    [Serializable]
    public class RegularState
    {
        public string id = "";
        public string cityId = "";
        public string displayName = "";
        public string favouriteProductId = "";
        public string favouriteEffectId = "";
        public int dependence = 0;
        public long lastServedTick = 0;
        public bool demanding = false;
    }

    /// <summary>
    /// Wave B — one product preference weight in a city (CityState.preferences): weight 1.0 is
    /// neutral (preferenceDefaultWeight); the city's featured scheme products carry
    /// preferenceHomeSchemeWeight (1.25) and selling them adds preferenceSaleBonusPercent to
    /// the price (RegularRules.SalePreferenceBonusPercent).
    /// </summary>
    [Serializable]
    public class ProductPreference
    {
        public string productId = "";
        public float weight = 1f;
    }

    /// <summary>Wave B — PendingDeal.status values.</summary>
    public static class DealStatuses
    {
        public const string Open = "open";
        public const string Done = "done";
        public const string Expired = "expired";
    }

    /// <summary>Wave B — DealOffer.kind values.</summary>
    public static class DealKinds
    {
        public const string Phone = "phone";
    }
}
