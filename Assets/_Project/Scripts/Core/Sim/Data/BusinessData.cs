using System;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free business-type data (plan.html section 06). Matched to a BusinessState by
    /// `kind` (BusinessState.kind == BusinessData.kind). The Rusty Spur is the slice's one
    /// entry: askPrice $300, launderPerDay $250, respectReqCharm 40.
    ///
    /// scheme (L3 additive field, default MoneyScheme.None): which of the seven money-making
    /// schemes this business type is a front for (the Rusty Spur -> Alcohol, the grow op -> Bud,
    /// the card room -> Gambling, ...); None for neutral businesses (diner, store, motel, HQ).
    /// Rules read it through WorldCatalog.FindBusinessByScheme — no scheme id ever appears in
    /// Sim rules as a literal.
    /// </summary>
    [Serializable]
    public class BusinessData
    {
        public string id = "";
        public string displayName = "";
        public string kind = "";
        public int askPrice = 0;
        public int launderPerDay = 0;
        public int respectReqCharm = 0;
        public int intimidateDiscount = 0;
        public int heatOnIntimidate = 0;
        public MoneyScheme scheme = MoneyScheme.None;
        /// <summary>L5 front perk id (PerkIds.* in FrontPerkRules; "" = no perk) and its magnitude.</summary>
        public string perkId = "";
        public float perkValue = 0f;
        /// <summary>L5 multi-stage lab: true for the grow-op and chop-shop kinds (LabRules.UpgradeCost / QualityBonus).</summary>
        public bool hasLab = false;
        /// <summary>Wave A2 (v6): the tactile production line this business kind runs (ProductionLines.Bud / Shroom / Elixir / Block), "" when it is not a production site. Data-driven so TryStartSlot never names a site kind.</summary>
        public string lineId = "";
    }
}
