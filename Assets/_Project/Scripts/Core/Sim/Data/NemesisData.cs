using System;

namespace Underlord.Core
{
    /// <summary>
    /// L8 nemesis content definition (seeded as NemesisAsset; WorldCatalog.nemeses). The 6 seeded
    /// entries are nem_01..nem_06 with archetypes in order kingpin, fixer, butcher, ghost, warden,
    /// heiress and traits in order skimmer, grudge_keeper, snitch, coup_plotter, kingmaker,
    /// cold_blooded. homeCityId is the nemesis' seat ("" falls back to the ladder rank of the
    /// nemesis' index). Pure data, never saved (saves keep NemesisState.id only).
    /// </summary>
    [Serializable]
    public class NemesisData
    {
        public string id = "";
        public string archetypeId = "";
        public string displayName = "";
        public string traitId = "";
        public string homeCityId = "";
        public string description = "";
    }
}
