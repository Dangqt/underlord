using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave C (v8) — one hired staff member (PlayerProgress.staff, cap BalanceConfig.staffCap 8).
    /// Three roles (StaffRoles) working the same verbs the player uses (StaffRules):
    ///   botanist  assigned siteId (a player-owned production site): starts a slot when the site
    ///             has none, applies manual stages at BotanistQuality(skill) when a stage has grown
    ///             productionStageTicks, harvests ready slots through the GameManager harvest path
    ///   handler   assigned siteId (owned site): starts a slot on a line site with none, collects
    ///             the site's trash (waste &gt; 0), deposits up to staffHandlerMovesPerTick units
    ///             from the city crate into a room / locker / warehouse stash in that city
    ///   dealer    assigned cityId (siteId ""): once a day sells up to staffDealerUnitsPerDay
    ///             units of the best available product from the city crate at DealRules.UnitPrice
    ///             + the preferred-product tip; may be robbed (loses dirty cash) or arrested
    ///             (inactive until inactiveUntilTick, +Heat)
    ///
    ///   id                "staff_01", "staff_02", ...
    ///   role              StaffRoles.Botanist / Handler / Dealer
    ///   displayName       "Botanist 1" .. (placeholder, UI may localise)
    ///   cityId            CityData.id the staff works in
    ///   siteId            business site id (botanist / handler); "" for a dealer
    ///   wagePerDay        clean dollars paid per day (BalanceConfig.staffWage* at hire)
    ///   skill             0.80..1.10 (BalanceConfig.staffSkillMin..Max, deterministic at hire)
    ///   hiredTick         tick of hire
    ///   unpaidDays        consecutive unpaid days (reset on a paid day; quits at staffQuitAfterUnpaidDays)
    ///   active            false once quit (stays in the list as roster history)
    ///   lastActionTick    last tick the staff did anything (0 = never)
    ///   inactiveUntilTick dealer arrest: no dealer sales while tick &lt; inactiveUntilTick (0 = fine)
    /// </summary>
    [Serializable]
    public class StaffMember
    {
        public string id = "";
        public string role = "";
        public string displayName = "";
        public string cityId = "";
        public string siteId = "";
        public int wagePerDay = 0;
        public float skill = 1f;
        public long hiredTick = 0;
        public int unpaidDays = 0;
        public bool active = true;
        public long lastActionTick = 0;
        public long inactiveUntilTick = 0;
        /// <summary>Wave D (v9): optional dealer pouch (ContainerState id of kind "dealer"); when set and stocked, dealer sales come from this pouch instead of the city crate.</summary>
        public string containerId = "";
    }

    /// <summary>Wave C — staff role ids (generic role words used in saves and rules).</summary>
    public static class StaffRoles
    {
        public const string Botanist = "botanist";
        public const string Handler = "handler";
        public const string Dealer = "dealer";

        public static bool IsKnown(string role)
        {
            return role == Botanist || role == Handler || role == Dealer;
        }
    }
}
