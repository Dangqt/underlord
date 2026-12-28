using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// L8 nemesis state (PlayerProgress.nemeses, 6 entries nem_01..nem_06 seeded at NewGame).
    ///   id          nem_01..nem_06
    ///   archetypeId kingpin | fixer | butcher | ghost | warden | heiress (NemesisArchetypes)
    ///   traitId     skimmer | grudge_keeper | snitch | coup_plotter | kingmaker | cold_blooded
    ///   cityId      the city the nemesis sits in (their seat)
    ///   grudge      0..100 (grows daily; strike / sit-down outcomes move it)
    ///   standing    -100..100 (how the nemesis regards the player)
    ///   truceUntilTick  no skimming/coup/snitching while tick &lt; truceUntilTick
    ///   defeated    true once struck down (a defeated nemesis is dormant and cannot be struck again)
    ///   coupProgress 0..100 (coup_plotter only; reaches nemesisCoupProgressAt -> coup)
    ///   active      false once defeated (or dormant)
    /// </summary>
    [Serializable]
    public class NemesisState
    {
        public string id = "";
        public string archetypeId = "";
        public string displayName = "";
        public string cityId = "";
        public string traitId = "";
        public int grudge = 0;
        public int standing = 0;
        public long truceUntilTick = 0;
        /// <summary>Wave F (v11): tick until which this nemesis refuses another sit-down after paying tribute (SitDownRules; 0 = none).</summary>
        public long tributeCooldownUntilTick = 0;
        public bool defeated = false;
        public int coupProgress = 0;
        public bool active = true;
    }

    /// <summary>
    /// L8 sit-down negotiation state (PlayerProgress.sitDown). active == false when no sit-down is
    /// running; otherwise nemesisId names the counterpart, round is 1..sitDownRounds and both
    /// leverages sit in 0..100. lastOutcome records the most recent move / result id
    /// ("begun", "demand_tribute", "offer_truce", "threaten", "reveal_leverage",
    /// "concede_territory", "walk_out", "tribute", "truce", "breakdown").
    /// </summary>
    [Serializable]
    public class SitDownState
    {
        public bool active = false;
        public string nemesisId = "";
        public int round = 0;
        public int playerLeverage = 0;
        public int nemesisLeverage = 0;
        public string lastOutcome = "";
    }

    /// <summary>L8 shell company (PlayerProgress.shells): tierId (ShellTiers), cityId, formedTick, audited count.</summary>
    [Serializable]
    public class ShellState
    {
        public string tierId = "";
        public string cityId = "";
        public long formedTick = 0;
        public int audited = 0;
    }

    /// <summary>L9 RICO case-file evidence (PlayerProgress.caseFile): id ev_01..ev_10, weight 1..3, tickAcquired.</summary>
    [Serializable]
    public class CaseEvidence
    {
        public string id = "";
        public int weight = 0;
        public long tickAcquired = 0;
    }

    /// <summary>L9 per-storylet cooldown record (PlayerProgress.storyletHistory).</summary>
    [Serializable]
    public class StoryletRecord
    {
        public string storyletId = "";
        public long lastFiredTick = 0;
    }
}
