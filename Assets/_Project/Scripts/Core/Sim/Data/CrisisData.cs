using System;

namespace Underlord.Core
{
    /// <summary>
    /// One choice's effects in a procedural crisis (L7, CrisisRules). Applied by
    /// GameManager.ResolveCrisis via CrisisRules.Resolve: cleanCash / dirtyCash are added (clamped
    /// to >= 0 and, for dirty cash, the dirty cap), heat and auditHeat are added to the player's
    /// current city, morale is added to every active lieutenant (clamped 0..100), siteIntegrity is
    /// added to every player-owned site (clamped 0..BusinessSiteData.integrityMax), and unitLoss
    /// removes units from the current city's crate (front-first across stacks).
    /// </summary>
    [Serializable]
    public class CrisisEffect
    {
        public int cleanCash = 0;
        public int dirtyCash = 0;
        public int heat = 0;
        public int auditHeat = 0;
        public int morale = 0;
        public int siteIntegrity = 0;
        public int unitLoss = 0;
    }

    /// <summary>
    /// A procedural crisis definition (L7, catalog.crises; seeded as CrisisNN.asset). Two choices,
    /// each carrying a CrisisEffect. CrisisRules picks one deterministically on every
    /// crisisIntervalDays day rollover when no crisis is pending; PlayerProgress.pendingCrisisId
    /// persists it until GameManager.ResolveCrisis(choiceIndex).
    /// </summary>
    [Serializable]
    public class CrisisData
    {
        public string id = "";
        public string title = "";
        public string description = "";
        public string choiceAText = "";
        public string choiceBText = "";
        public CrisisEffect choiceA = new CrisisEffect();
        public CrisisEffect choiceB = new CrisisEffect();
    }
}
