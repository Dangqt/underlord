using System;

namespace Underlord.Core
{
    /// <summary>
    /// Engine-free underlink data (plan.html section 06): rival lieutenants per city and the
    /// player's recruitable crew. Stats are 0..100. Player-recruitable crew (e.g. Darlene) use
    /// factionId "" and link to a dialogue tree through dialogueTreeId.
    ///
    /// Production fields (additive; UnderlingProductionRules reads them — rival lieutenants leave
    /// bottlesPerDay 0 / productionProductId ""): a recruited underling assigned to a city adds
    /// bottlesPerDay units of productionProductId (any catalog product — bottles or harvest units)
    /// at bottleQuality to that city's back-room crate at each day rollover. Which site the
    /// producer needs in the assigned city:
    ///   productionSiteKind "" — a player-owned laundering front there (the default slice rule:
    ///                           a player-owned site whose BusinessData.launderPerDay > 0);
    ///   productionSiteKind X  — a player-owned site there whose BusinessData.kind == X
    ///                           (content authors the kind; e.g. a grow-op front).
    /// bottleQuality is the producer's base quality; a TraitData.chemistryMod (traitId) is added
    /// on top by CrewRules.ProductionQuality.
    ///
    /// Crew fields (L2 additive): wagePerDay (0 = no wage; seeded onto the hired assignment at
    /// recruit time), traitId ("" = no TraitData; looked up through WorldCatalog.FindTrait),
    /// productionSiteKind (see above, "" = laundering-front rule).
    /// </summary>
    [Serializable]
    public class UnderlinkData
    {
        public string id = "";
        public string displayName = "";
        public string factionId = "";
        public int aggression = 0;
        public int greed = 0;
        public int competence = 0;
        public string dialogueTreeId = "";
        public int bottlesPerDay = 0;
        public float bottleQuality = 1.0f;
        public string productionProductId = "";
        public int wagePerDay = 0;
        public string traitId = "";
        public string productionSiteKind = "";
    }
}
