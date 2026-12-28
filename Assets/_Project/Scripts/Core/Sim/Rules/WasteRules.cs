using System;

namespace Underlord.Core
{
    /// <summary>
    /// Wave A — site waste and care. A BusinessState carries:
    ///   waste  0..wasteCapPerSite (default 50) — bags produced at the day rollover by a
    ///          player-owned lab-capable site (grow room / chop shop) that saw underling
    ///          production in its city: +units produced that day, capped.
    ///   care   careMax..0 (default 100) — derived from waste by CareFor:
    ///          care = clamp(careMax - waste * carePenaltyPerWaste, 0, careMax)
    ///          (default: care = 100 - waste * 2, so waste 0 = 100, waste 50 = 0)
    /// GameManager.TryCollectTrash / TryCollectTrashSite pays
    /// waste * trashCashPerBag dirty cash (default $4 a bag), resets waste to 0 and care to
    /// careMax (100). Pure helpers only here; no engine types.
    /// </summary>
    public static class WasteRules
    {
        /// <summary>Structural fallback cap used by SaveMigration.Normalise (no BalanceConfig at hand).</summary>
        public const int DefaultWasteCap = 50;
        /// <summary>Structural fallback care maximum used by SaveMigration.Normalise.</summary>
        public const int DefaultCareMax = 100;

        /// <summary>waste clamped into 0..wasteCapPerSite (default cap 50).</summary>
        public static int ClampWaste(int waste, BalanceConfig cfg)
        {
            int cap = cfg != null ? cfg.wasteCapPerSite : DefaultWasteCap;
            if (cap < 0) cap = 0;
            if (waste < 0) return 0;
            return waste > cap ? cap : waste;
        }

        /// <summary>Care for a waste amount: clamp(careMax - waste * carePenaltyPerWaste, 0, careMax). Default 100 - waste*2.</summary>
        public static int CareFor(int waste, BalanceConfig cfg)
        {
            int max = cfg != null ? cfg.careMax : DefaultCareMax;
            if (max < 0) max = 0;
            int penalty = cfg != null ? cfg.carePenaltyPerWaste : 2;
            if (penalty < 0) penalty = 0;
            long care = (long)max - (long)waste * penalty;
            if (care < 0) care = 0;
            if (care > max) care = max;
            return (int)care;
        }

        /// <summary>Adds `units` bags of waste (capped) and refreshes care. No-op for units &lt;= 0.</summary>
        public static void AddWaste(BusinessState business, int units, BalanceConfig cfg)
        {
            if (business == null || units <= 0) return;
            business.waste = ClampWaste(business.waste + units, cfg);
            business.care = CareFor(business.waste, cfg);
        }

        /// <summary>Empties a site: waste 0 and care back to careMax (called after trash is collected).</summary>
        public static void ClearWaste(BusinessState business, BalanceConfig cfg)
        {
            if (business == null) return;
            business.waste = 0;
            int max = cfg != null ? cfg.careMax : DefaultCareMax;
            business.care = max < 0 ? 0 : max;
        }
    }
}
