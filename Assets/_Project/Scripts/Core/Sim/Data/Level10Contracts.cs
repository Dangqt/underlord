using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    // Level 10 North Star empty-schema contracts (plan.html sections 9.8 and 9.9).
    // Fields only, no logic, created now so Level 10 is content authoring rather than a rewrite.
    // L2 crew v1 is the first live reader of TraitData: CrewRules reads chemistryMod (produced
    // quality: bottleQuality + chemistryMod) and loyaltyDeltaPerDay (added to the paid-day loyalty
    // gain); skimPercent / combatMod / snitchMultiplier stay empty-schema hooks.
    // L6: MixCalculator reads MutationRuleData (baseEffectId + ingredientId -> resultingEffectId +
    // crazeWeight); RouteData.weighStations is read by the convoy/weigh-station rules (L7);
    // StoryletData stays an empty-schema hook.

    [Serializable]
    public class MutationRuleData
    {
        public string baseEffectId = "";
        public string ingredientId = "";
        public string resultingEffectId = "";
        public float crazeWeight = 0f;
    }

    [Serializable]
    public class TraitData
    {
        public string id = "";
        public int loyaltyDeltaPerDay = 0;
        public float skimPercent = 0f;
        public float combatMod = 0f;
        public float chemistryMod = 0f;
        public float snitchMultiplier = 0f;
    }

    [Serializable]
    public class StoryletData
    {
        public string id = "";
        public List<string> preconditions = new List<string>();
        public int cooldownTicks = 0;
        public int priority = 0;
        public string dialogueTreeId = "";
        public List<string> worldEffects = new List<string>();
    }

    [Serializable]
    public class RouteData
    {
        public string fromCityId = "";
        public string toCityId = "";
        public int travelTicks = 0;
        public float baseInterdictionRisk = 0f;
        public string ambushFactionId = "";
        /// <summary>L7: weigh stations on the route (names; each is one inspection check per convoy).</summary>
        public List<string> weighStations = new List<string>();
    }
}
