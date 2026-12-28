using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>L7 multi-district city: one district definition on CityData.districts.</summary>
    [Serializable]
    public class DistrictData
    {
        public string id = "";
        public string displayName = "";
        public string kind = "";
    }

    /// <summary>L7 district turf state on CityState.districtTurf (control 0..100, owning faction or player).</summary>
    [Serializable]
    public class DistrictState
    {
        public string districtId = "";
        public int control = 0;
        public string ownerFactionId = "";
    }

    /// <summary>L6 regional supply/demand entry on CityState.marketDemand (modifier around 1.0).</summary>
    [Serializable]
    public class ProductDemand
    {
        public string productId = "";
        public float modifier = 1f;
    }

    /// <summary>L6 basic convoy (PlayerProgress.convoys). status: en_route / arrived / intercepted.</summary>
    [Serializable]
    public class ConvoyState
    {
        public string id = "";
        public string productId = "";
        public int units = 0;
        public string fromCityId = "";
        public string toCityId = "";
        public long departTick = 0;
        public long arriveTick = 0;
        public string status = ConvoyStatuses.EnRoute;
    }

    /// <summary>L5/L6 lieutenant (PlayerProgress.lieutenants): id lt_01..lt_26, archetypeId, cityId, morale 0..100, loyalty 0..100, wagePerDay, grudge 0..100, status (active/quit/betrayed/unassigned), traitId.</summary>
    [Serializable]
    public class LieutenantState
    {
        public string id = "";
        public string name = "";
        public string archetypeId = "";
        public string cityId = "";
        public int morale = 0;
        public int loyalty = 0;
        public int wagePerDay = 0;
        public int grudge = 0;
        public string status = LieutenantStatuses.Unassigned;
        public string traitId = "";
    }

    /// <summary>L6 civic pillar state on CityState.pillars: pillarId (sheriff/judge/mayor/union_boss), favor 0..100, state ("cold" | "friendly"), receipts = tick of the last bribe (cooldown).</summary>
    [Serializable]
    public class PillarState
    {
        public string pillarId = "";
        public int favor = 0;
        public string state = "";
        public int receipts = 0;
    }

    /// <summary>L7 faction quest state on PlayerProgress.quests: questId q_&lt;faction&gt;_1..4, progress, target, state (locked/active/completed/claimed).</summary>
    [Serializable]
    public class QuestState
    {
        public string questId = "";
        public int progress = 0;
        public int target = 0;
        public string state = QuestStates.Locked;
    }

    public static class ConvoyStatuses
    {
        public const string EnRoute = "en_route";
        public const string Arrived = "arrived";
        public const string Intercepted = "intercepted";
    }

    public static class LieutenantStatuses
    {
        public const string Active = "active";
        public const string Quit = "quit";
        public const string Betrayed = "betrayed";
        public const string Unassigned = "unassigned";
    }

    /// <summary>The six lieutenant archetypes (round-robin across the 26-strong roster).</summary>
    public static class LieutenantArchetypes
    {
        public const string Bookkeeper = "bookkeeper";
        public const string Enforcer = "enforcer";
        public const string Connector = "connector";
        public const string Chemist = "chemist";
        public const string Driver = "driver";
        public const string Muscle = "muscle";

        public static readonly string[] All = { Bookkeeper, Enforcer, Connector, Chemist, Driver, Muscle };
    }

    /// <summary>The four civic pillars every city carries.</summary>
    public static class PillarIds
    {
        public const string Sheriff = "sheriff";
        public const string Judge = "judge";
        public const string Mayor = "mayor";
        public const string UnionBoss = "union_boss";

        public static readonly string[] All = { Sheriff, Judge, Mayor, UnionBoss };
    }

    public static class QuestStates
    {
        public const string Locked = "locked";
        public const string Active = "active";
        public const string Completed = "completed";
        public const string Claimed = "claimed";
    }
}
