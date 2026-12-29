using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// Saved state of one business site. owner is OwnerIds.Player, OwnerIds.Neutral or a
    /// faction id. integrity is 0..site.integrityMax; stockpile is uncollected income in
    /// whole dollars accrued for player-owned sites up to the stockpile cap.
    /// </summary>
    [Serializable]
    public class BusinessState
    {
        public string siteId = "";
        public string kind = "";
        public string owner = "";
        public int integrity = 0;
        public int stockpile = 0;
        /// <summary>L5 multi-stage lab level 0..3 on lab-capable sites (BusinessData.hasLab); schemaVersion 2, default 0.</summary>
        public int labLevel = 0;
        /// <summary>Wave A (v5): bags of waste 0..wasteCapPerSite (default 50); +units produced at the day rollover for player-owned lab-capable sites; cleared by trash collection (WasteRules).</summary>
        public int waste = 0;
        /// <summary>Wave A (v5): site care careMax..0 (default 100), derived from waste by WasteRules.CareFor: clamp(careMax - waste * carePenaltyPerWaste, 0, careMax).</summary>
        public int care = 100;
        /// <summary>Wave A2 (v6): tactile multi-stage production slots on this site (ProductionSlot; max BalanceConfig.productionMaxSlotsPerSite; CultivationRules / CookRules).</summary>
        public List<ProductionSlot> productionSlots = new List<ProductionSlot>();
        /// <summary>Interior grid-placed furniture, storage compartments, and scheme tools owned inside this property.</summary>
        public List<PlacedFurniture> placedFurniture = new List<PlacedFurniture>();
    }
}
