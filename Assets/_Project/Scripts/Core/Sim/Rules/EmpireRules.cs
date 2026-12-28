using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// One step of the Empire milestone ladder (L3 → L8, the post-tutorial climb of the Heartland
    /// Corridor). Plain data, not saved. Read-only copy for an (unwired) empire panel.
    ///   Id      stable step code (e.g. "open_card_room")
    ///   Level   the ladder level the step belongs to (3..8)
    ///   Title   objective title
    ///   Detail  one-line hint
    /// </summary>
    public sealed class EmpireStepDef
    {
        public string Id = "";
        public int Level = 3;
        public string Title = "";
        public string Detail = "";

        public EmpireStepDef()
        {
        }

        public EmpireStepDef(string id, int level, string title, string detail)
        {
            Id = id ?? "";
            Level = level;
            Title = title ?? "";
            Detail = detail ?? "";
        }
    }

    /// <summary>
    /// The L3 → L8 empire milestone ladder (14 pure steps) — the long arc after the 13-step
    /// Autonomy Arc (StoryRules, untouched by this). No UI hookup, no save field: every predicate
    /// is computed from real state + catalog data on demand.
    ///
    /// Data-driven: no scheme content id or underling id ever appears in a
    /// predicate — schemes resolve through BusinessData.scheme (catalog.FindBusinessByScheme /
    /// FindBusinessByScheme-style lookups), scheme products through the producing underling whose
    /// productionSiteKind maps to a BusinessData of that scheme, and the city ladder through the
    /// catalog's cities ordered by unlockLevel (rank 0 = the home city, rank 1 = unlock 2, ...
    /// rank 7 = unlock 8). The step ids/copy are fixed strings (see StructureTests: this file is
    /// exempt from the raw content-literal scan the same way StoryRules is for city ids).
    ///
    /// Steps (index, id, level):
    ///   0  open_card_room   L3  own a player-owned front of the Gambling scheme
    ///   1  first_chips      L3  a recipe for the Gambling scheme's product has been sold
    ///                           (or dirty cash >= BalanceConfig.dirtyCap, 500)
    ///   2  travel_redmesa   L3  currentCityId == ladder city rank 1
    ///   3  take_redmesa     L3  capturedCityIds contains ladder city rank 1
    ///   4  millport         L3  currentCityId == ladder city rank 2
    ///   5  take_millport    L3  capturedCityIds contains ladder city rank 2
    ///   6  three_fronts     L4  player-owned fronts in >= 3 distinct schemes
    ///   7  wanted_2         L4  LawRules.WantedLevel >= 2 (Heat >= 60) in any city
    ///   8  st_jude          L4  currentCityId == ladder city rank 3
    ///   9  timberline       L5  currentCityId == ladder city rank 4
    ///   10 cedar_crest      L6  currentCityId == ladder city rank 5
    ///   11 caldera          L7  currentCityId == ladder city rank 6
    ///   12 seven_schemes    L8  a player-owned front in every scheme the catalog carries
    ///   13 new_york         L8  NEVER satisfied — the final teaser (the last ladder city)
    /// </summary>
    public static class EmpireRules
    {
        /// <summary>Number of steps in the empire ladder (14).</summary>
        public const int StepCount = 14;

        /// <summary>Highest step index (13 = the final teaser, never satisfied).</summary>
        public const int MaxStepIndex = StepCount - 1;

        private const int ThreeFronts = 3;
        private const int WantedTwo = 2;

        // Ladder ranks (cities ordered by CityData.unlockLevel ascending, ties in catalog order):
        // rank 0 = home (unlock 1), rank 1..6 = the unlock 2..7 cities, rank 7 = unlock 8 (teaser).
        private const int RankOne = 1;
        private const int RankTwo = 2;
        private const int RankThree = 3;
        private const int RankFour = 4;
        private const int RankFive = 5;
        private const int RankSix = 6;

        private static readonly EmpireStepDef[] StepDefs =
        {
            new EmpireStepDef("open_card_room", 3, "Open a card room",
                "Buy a back-room card room with dirty cash — the first gambling front beyond the still."),
            new EmpireStepDef("first_chips", 3, "Sell your first house chips",
                "Put the card-room hand to work, collect the chips and sell them at the counter (or bank $500 dirty)."),
            new EmpireStepDef("travel_redmesa", 3, "Travel to Red Mesa",
                "Open the world map (M) and take the highway out of Ashford."),
            new EmpireStepDef("take_redmesa", 3, "Take Red Mesa",
                "Own the HQ and 60% of the sites to flip the city."),
            new EmpireStepDef("millport", 3, "Travel to Millport",
                "Level 3 opens the road to the port."),
            new EmpireStepDef("take_millport", 3, "Take Millport",
                "Same rule: the HQ plus 60% of the sites."),
            new EmpireStepDef("three_fronts", 4, "Run three fronts",
                "Own a front in at least three different schemes."),
            new EmpireStepDef("wanted_2", 4, "Make the wanted list",
                "Let a city's Heat reach 60 — two stars, and the law starts paying attention."),
            new EmpireStepDef("st_jude", 4, "Reach St. Jude Parish",
                "Level 4 opens the road to the parish."),
            new EmpireStepDef("timberline", 5, "Reach Timberline",
                "Level 5 opens the road into the mountains."),
            new EmpireStepDef("cedar_crest", 6, "Reach Cedar Crest",
                "Level 6 opens the road to the college town."),
            new EmpireStepDef("caldera", 7, "Reach Caldera City",
                "Level 7 opens the road to the state capital."),
            new EmpireStepDef("seven_schemes", 8, "Run all seven schemes",
                "A front in every scheme the catalog carries."),
            new EmpireStepDef("new_york", 8, "New York waits",
                "The last node of the Heartland Corridor — a horizon, not yet a deliverable.")
        };

        /// <summary>The 14 steps in order (index 0..13). Read-only; treat the defs as immutable.</summary>
        public static readonly IReadOnlyList<EmpireStepDef> Steps = Array.AsReadOnly(StepDefs);

        /// <summary>Index of a step id, or -1 when unknown.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < StepDefs.Length; i++)
            {
                if (StepDefs[i].Id == id) return i;
            }
            return -1;
        }

        /// <summary>Step definition at an index in 0..StepCount-1, or null out of range.</summary>
        public static EmpireStepDef StepAt(int index)
        {
            if (index < 0 || index >= StepCount) return null;
            return StepDefs[index];
        }

        /// <summary>True for the final teaser (index 13): never satisfied.</summary>
        public static bool IsFinalTeaser(int index)
        {
            return index == MaxStepIndex;
        }

        // ------------------------------------------------------------------ city ladder (data-driven)

        /// <summary>
        /// The catalog's cities ordered by CityData.unlockLevel ascending (ties keep catalog order):
        /// rank 0 is the unlockLevel-1 home city, rank 1 the unlock-2 city (Red Mesa), ..., rank 7
        /// the unlock-8 city. Null when the rank is past the catalog's city count.
        /// </summary>
        public static CityData LadderCity(WorldCatalog catalog, int rank)
        {
            if (catalog == null || catalog.cities == null || rank < 0) return null;
            List<CityData> ordered = new List<CityData>();
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                CityData c = catalog.cities[i];
                if (c == null) continue;
                int at = ordered.Count;
                for (int j = 0; j < ordered.Count; j++)
                {
                    if (c.unlockLevel < ordered[j].unlockLevel)
                    {
                        at = j;
                        break;
                    }
                }
                ordered.Insert(at, c);
            }
            return rank < ordered.Count ? ordered[rank] : null;
        }

        /// <summary>Number of cities on the ladder (catalog.cities count, nulls excluded).</summary>
        public static int LadderCityCount(WorldCatalog catalog)
        {
            if (catalog == null || catalog.cities == null) return 0;
            int count = 0;
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                if (catalog.cities[i] != null) count++;
            }
            return count;
        }

        // ------------------------------------------------------------------ scheme helpers (data-driven)

        /// <summary>The producer underling of a scheme: the first UnderlinkData with a productionProductId and a productionSiteKind whose BusinessData carries that scheme.</summary>
        public static UnderlinkData SchemeProducer(WorldCatalog catalog, MoneyScheme scheme)
        {
            if (catalog == null || catalog.underlinks == null || scheme == MoneyScheme.None) return null;
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                UnderlinkData u = catalog.underlinks[i];
                if (u == null || string.IsNullOrEmpty(u.productionSiteKind) || string.IsNullOrEmpty(u.productionProductId)) continue;
                BusinessData front = catalog.FindBusinessByKind(u.productionSiteKind);
                if (front == null || front.scheme != scheme) continue;
                if (catalog.FindProduct(u.productionProductId) == null) continue;
                return u;
            }
            return null;
        }

        /// <summary>The product a scheme sells (the scheme producer's productionProductId), or "" when the catalog has none.</summary>
        public static string SchemeProductId(WorldCatalog catalog, MoneyScheme scheme)
        {
            UnderlinkData producer = SchemeProducer(catalog, scheme);
            return producer != null ? (producer.productionProductId ?? "") : "";
        }

        /// <summary>True when the player owns at least one site whose BusinessData carries this scheme.</summary>
        public static bool OwnsSchemeFront(WorldState state, WorldCatalog catalog, MoneyScheme scheme)
        {
            if (state == null || state.cities == null || catalog == null || scheme == MoneyScheme.None) return false;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || city.businesses == null) continue;
                for (int bi = 0; bi < city.businesses.Count; bi++)
                {
                    BusinessState b = city.businesses[bi];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = catalog.FindBusinessByKind(b.kind);
                    if (def != null && def.scheme == scheme) return true;
                }
            }
            return false;
        }

        /// <summary>How many distinct schemes (MoneyScheme.None excluded) the player owns at least one front in.</summary>
        public static int SchemeFrontCount(WorldState state, WorldCatalog catalog)
        {
            if (state == null || state.cities == null || catalog == null) return 0;
            List<MoneyScheme> seen = new List<MoneyScheme>();
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || city.businesses == null) continue;
                for (int bi = 0; bi < city.businesses.Count; bi++)
                {
                    BusinessState b = city.businesses[bi];
                    if (b == null || b.owner != OwnerIds.Player) continue;
                    BusinessData def = catalog.FindBusinessByKind(b.kind);
                    if (def == null || def.scheme == MoneyScheme.None) continue;
                    if (!seen.Contains(def.scheme)) seen.Add(def.scheme);
                }
            }
            return seen.Count;
        }

        /// <summary>How many distinct non-None schemes the catalog's business types carry (7 in the full content set).</summary>
        public static int CatalogSchemeCount(WorldCatalog catalog)
        {
            if (catalog == null || catalog.businesses == null) return 0;
            List<MoneyScheme> seen = new List<MoneyScheme>();
            for (int i = 0; i < catalog.businesses.Count; i++)
            {
                BusinessData def = catalog.businesses[i];
                if (def == null || def.scheme == MoneyScheme.None) continue;
                if (!seen.Contains(def.scheme)) seen.Add(def.scheme);
            }
            return seen.Count;
        }

        // ------------------------------------------------------------------ predicates

        /// <summary>Pure predicate for one step (false for out-of-range index, null inputs and the final teaser).</summary>
        public static bool IsSatisfied(int index, WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || cfg == null || catalog == null || state.player == null) return false;
            if (index < 0 || index >= StepCount) return false;
            PlayerProgress player = state.player;
            switch (index)
            {
                case 0: return OwnsSchemeFront(state, catalog, MoneyScheme.Gambling);
                case 1: return FirstSchemeSaleDone(player, cfg, catalog, MoneyScheme.Gambling);
                case 2: return InLadderCity(player, catalog, RankOne);
                case 3: return CapturedLadderCity(player, catalog, RankOne);
                case 4: return InLadderCity(player, catalog, RankTwo);
                case 5: return CapturedLadderCity(player, catalog, RankTwo);
                case 6: return SchemeFrontCount(state, catalog) >= ThreeFronts;
                case 7: return WantedAtLeast(state, cfg, WantedTwo);
                case 8: return InLadderCity(player, catalog, RankThree);
                case 9: return InLadderCity(player, catalog, RankFour);
                case 10: return InLadderCity(player, catalog, RankFive);
                case 11: return InLadderCity(player, catalog, RankSix);
                case 12: return CatalogSchemeCount(catalog) > 0 && SchemeFrontCount(state, catalog) >= CatalogSchemeCount(catalog);
                default: return false; // index 13: the final teaser, never satisfied
            }
        }

        /// <summary>
        /// Index of the first step at or after fromIndex whose predicate is false (StepCount when
        /// every step from fromIndex on is satisfied — impossible in the current content because
        /// the final teaser never completes). fromIndex is clamped to &lt;= StepCount.
        /// </summary>
        public static int FirstUnmetIndex(WorldState state, BalanceConfig cfg, WorldCatalog catalog, int fromIndex = 0)
        {
            if (fromIndex < 0) fromIndex = 0;
            if (fromIndex >= StepCount) return StepCount;
            for (int i = fromIndex; i < StepCount; i++)
            {
                if (!IsSatisfied(i, state, cfg, catalog)) return i;
            }
            return StepCount;
        }

        private static bool InLadderCity(PlayerProgress player, WorldCatalog catalog, int rank)
        {
            CityData city = LadderCity(catalog, rank);
            if (city == null || string.IsNullOrEmpty(city.id) || string.IsNullOrEmpty(player.currentCityId)) return false;
            return player.currentCityId == city.id;
        }

        private static bool CapturedLadderCity(PlayerProgress player, WorldCatalog catalog, int rank)
        {
            CityData city = LadderCity(catalog, rank);
            if (city == null || string.IsNullOrEmpty(city.id) || player.capturedCityIds == null) return false;
            for (int i = 0; i < player.capturedCityIds.Count; i++)
            {
                if (player.capturedCityIds[i] == city.id) return true;
            }
            return false;
        }

        private static bool FirstSchemeSaleDone(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog, MoneyScheme scheme)
        {
            string productId = SchemeProductId(catalog, scheme);
            if (!string.IsNullOrEmpty(productId) && player.discoveredRecipeIds != null)
            {
                // RecipeKey of a plain unit is "productId|" — every recipe of that product starts with it.
                string prefix = MixCalculator.RecipeKey(new MixedBatch(productId, null, 1f));
                for (int i = 0; i < player.discoveredRecipeIds.Count; i++)
                {
                    string recipe = player.discoveredRecipeIds[i];
                    if (!string.IsNullOrEmpty(recipe) && recipe.StartsWith(prefix, StringComparison.Ordinal)) return true;
                }
            }
            return player.dirtyCash >= cfg.dirtyCap;
        }

        private static bool WantedAtLeast(WorldState state, BalanceConfig cfg, int wanted)
        {
            if (state.cities == null) return false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city != null && LawRules.WantedLevelForHeat(city.heat, cfg) >= wanted) return true;
            }
            return false;
        }
    }
}
