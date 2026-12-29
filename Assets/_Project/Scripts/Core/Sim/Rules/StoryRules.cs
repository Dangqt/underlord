using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    /// <summary>
    /// One step of the Autonomy Arc storyline (plan.html section 04 "Storyline — the autonomy
    /// arc", T-050). Plain data, NOT saved: the save stores only PlayerProgress.storyStepIndex
    /// (the 0-based index into StoryRules.Steps the player has reached).
    ///   Id            stable step code ("setup", "first_sale", ... "heartland") — the HUD, the
    ///                 tests and docs/narrative/storyline.md key on it
    ///   Chapter       1..7 (chapter <see cref="StoryRules"/> constant per step)
    ///   ChapterTitle  "THE SUIT" ... "THE HEARTLAND" (the HUD prepends "CH N · ")
    ///   Title         objective title shown by the tracker
    ///   Detail        one-line hint under the objective
    ///   AutonomyLabel "what now runs without you" line under the objective
    /// </summary>
    public sealed class StoryStepDef
    {
        public string Id = "";
        public int Chapter = 1;
        public string ChapterTitle = "";
        public string Title = "";
        public string Detail = "";
        public string AutonomyLabel = "";

        public StoryStepDef()
        {
        }

        public StoryStepDef(string id, int chapter, string chapterTitle, string title, string detail, string autonomyLabel)
        {
            Id = id ?? "";
            Chapter = chapter;
            ChapterTitle = chapterTitle ?? "";
            Title = title ?? "";
            Detail = detail ?? "";
            AutonomyLabel = autonomyLabel ?? "";
        }
    }

    /// <summary>
    /// The Autonomy Arc story rules (T-050): 13 ordered tracker steps in 7 chapters. Each chapter
    /// hands a job the player used to do over to the operation; the step's predicate reads real
    /// Core state only, and the step is done when that work runs without the player.
    ///
    /// Steps (index, id, chapter):
    ///   0  setup             CH 1 · THE SUIT        ingredient + a bottle (carried or in any crate)
    ///   1  first_sale        CH 1 · THE SUIT        a recipe has been sold (discoveredRecipeIds; fallback dirtyCash &gt; 0)
    ///   2  dirty_100         CH 1 · THE SUIT        dirtyCash &gt;= BalanceConfig.darleneCutInCost (100)
    ///   3  recruit_darlene   CH 2 · THE FIRST HAND  the producing underling (catalog UnderlinkData with
    ///                                               bottlesPerDay &gt; 0 — never an id literal) is recruited
    ///   4  assign_darlene    CH 2 · THE FIRST HAND  that underling is assigned to a city (cityId non-empty)
    ///   5  buy_spur          CH 3 · THE FRONT       player owns a laundering front (LaunderRules.HasLaunderingFront)
    ///   6  first_launder     CH 3 · THE FRONT       PlayerProgress.totalLaundered &gt; 0
    ///   7  tribute           CH 4 · THE TRIBUTE     RunOutcome == Won (the first weekly tribute was paid)
    ///   8  take_ashford      CH 5 · THE TURF        capturedCityIds contains homeCityId
    ///   9  level_2           CH 6 · THE MAP         level &gt;= 2 (ProgressionSystem.LevelForXp; player.level)
    ///   10 travel_other      CH 6 · THE MAP         currentCityId != homeCityId (state has &gt;= 2 cities)
    ///   11 take_second_city  CH 6 · THE MAP         a captured city other than the home city has an underling assigned
    ///   12 heartland         CH 7 · THE HEARTLAND   NEVER satisfied — the North Star teaser (index stays 12)
    ///
    /// Sticky/monotonic: GameManager.RefreshStory() only ever asks this class for the first unmet
    /// step at/after the saved index, so predicates never skip ahead and the index never regresses.
    /// City- and underling-agnostic: ids/names in the copy are player-facing strings only; every
    /// predicate resolves cities from state ids (homeCityId / capturedCityIds / currentCityId) and
    /// the producing underling from the catalog (bottlesPerDay &gt; 0), never from a literal.
    /// </summary>
    public static class StoryRules
    {
        /// <summary>Total number of steps including the never-completing CH 7 teaser (13).</summary>
        public const int StepCount = 13;

        /// <summary>Highest reachable story step index (12 = the CH 7 teaser); StoryStepIndex never exceeds it.</summary>
        public const int MaxStepIndex = StepCount - 1;

        /// <summary>The level the "level_2" step asks for (compared with ProgressionSystem.LevelForXp / player.level).</summary>
        public const int LevelTwo = 2;

        // Player-facing tracker copy, in exact step order. This is the single source the HUD
        // tracker renders (StoryTrackerUI reads GameManager.StoryStep; docs/narrative/storyline.md
        // mirrors these strings). The proper nouns here are display text only — no predicate in
        // this file compares against them (see the StructureTests scans).
        private static readonly StoryStepDef[] StepDefs =
        {
            new StoryStepDef(
                "setup", 1, "THE SUIT",
                "Buy base bourbon and an ingredient at the Hardware Store",
                "Hardware Store: W/A/S/D pick, Enter buy. Base bourbon $10, then the mix-ins.",
                "You are the whole operation"),
            new StoryStepDef(
                "first_sale", 1, "THE SUIT",
                "Mix a bottle at the alley still and sell it to a customer",
                "Alley still: E loads the base and collects, hold X to pour, tap S to shake; sell at the till.",
                "Still hands-on"),
            new StoryStepDef(
                "dirty_100", 1, "THE SUIT",
                "Save up $100 dirty cash",
                "Sell bottles — dirty cash stops at the cap until you own a front.",
                "Still hands-on"),
            new StoryStepDef(
                "recruit_darlene", 2, "THE FIRST HAND",
                "Recruit Darlene to your side",
                "Darlene keeps the Rusty Spur's back room. Cut her in, or earn her respect.",
                "One pair of hands: yours"),
            new StoryStepDef(
                "assign_darlene", 2, "THE FIRST HAND",
                "Put Darlene to work in the back room",
                "Press E at the crate behind the Rusty Spur bar.",
                "Production runs without you (4 bottles/day)"),
            new StoryStepDef(
                "buy_spur", 3, "THE FRONT",
                "Buy The Rusty Spur from Randy",
                "Randy tends the bar. Intimidate him, cut him in, or charm him.",
                "A front of your own"),
            new StoryStepDef(
                "first_launder", 3, "THE FRONT",
                "Let the Spur launder your dirty cash at rollover",
                "Sleep in your motel bed (E) to reach the next morning.",
                "Laundering runs without you ($250/day)"),
            new StoryStepDef(
                "tribute", 4, "THE TRIBUTE",
                "Pay the $1,000 clean tribute by Day 7, 22:00",
                "Clean cash only. The bosses back East are watching.",
                "A boss, not a hand"),
            new StoryStepDef(
                "take_ashford", 5, "THE TURF",
                "Take Ashford: own the HQ and at least 60% of its businesses",
                "Buy the motel HQ and enough sites to flip the city.",
                "A city that runs while you sleep"),
            new StoryStepDef(
                "level_2", 6, "THE MAP",
                "Reach Level 2 to open the road out of Ashford",
                "XP comes from sales, first recipes, buyouts and the tribute.",
                "A name beyond one town"),
            new StoryStepDef(
                "travel_other", 6, "THE MAP",
                "Travel to another city on the world map (M)",
                "Press M, pick a city with A/D, then Enter to travel.",
                "Two operations, one suit"),
            new StoryStepDef(
                "take_second_city", 6, "THE MAP",
                "Take a second city and leave a lieutenant in charge",
                "Same rule: HQ plus 60% of the businesses, then assign your underling there.",
                "Two cities running without you"),
            new StoryStepDef(
                "heartland", 7, "THE HEARTLAND",
                "The Heartland waits",
                "Eight cities, five verticals, a machine that runs without you. (North Star — not built yet.)",
                "The machine runs itself")
        };

        /// <summary>The 13 ordered steps (index 0..12 = StoryStepDef.Id order above). Read-only; StepCount entries.</summary>
        public static readonly IReadOnlyList<StoryStepDef> Steps = Array.AsReadOnly(StepDefs);

        /// <summary>True for the final CH 7 teaser step (index 12): a horizon, never auto-completes.</summary>
        public static bool IsFinalTeaser(int index)
        {
            return index == MaxStepIndex;
        }

        /// <summary>Step definition at an index in 0..StepCount-1, or null when out of range.</summary>
        public static StoryStepDef StepAt(int index)
        {
            if (index < 0 || index >= StepCount) return null;
            return StepDefs[index];
        }

        /// <summary>
        /// Pure predicate for one step: true when the work that step describes has been done
        /// according to real Core state. False for an out-of-range index, for null state/config/
        /// catalog and always for the CH 7 teaser (index 12). Never mutates anything.
        /// </summary>
        public static bool IsSatisfied(int index, WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (state == null || cfg == null || catalog == null || state.player == null) return false;
            if (index < 0 || index >= StepCount) return false;
            PlayerProgress player = state.player;
            switch (index)
            {
                case 0: return SetupDone(player, state);
                case 1: return FirstSaleDone(player);
                case 2: return player.dirtyCash >= cfg.darleneCutInCost;
                case 3: return FindProducingAssignment(player, catalog) != null;
                case 4:
                    UnderlingAssignment assignment = FindProducingAssignment(player, catalog);
                    return assignment != null && !string.IsNullOrEmpty(assignment.cityId);
                case 5: return LaunderRules.HasLaunderingFront(state, catalog);
                case 6: return player.totalLaundered > 0L;
                case 7: return RunOutcomes.Normalise(player.runOutcome) == RunOutcomes.Won;
                case 8: return CapturedHomeCity(player);
                case 9: return ProgressionSystem.LevelForXp(player.xp, cfg) >= LevelTwo || player.level >= LevelTwo;
                case 10: return InAnotherCity(state, player);
                case 11: return CapturedSecondCityWithUnderling(state, player);
                default: return false; // index 12: CH 7 · THE HEARTLAND — final teaser, never auto-completes
            }
        }

        /// <summary>
        /// Index of the first step at or after <paramref name="fromIndex"/> whose predicate is
        /// false — i.e. the step the player is working on. Steps are tested strictly in order from
        /// fromIndex, so a later step being satisfied early never skips the current one.
        /// Returns StepCount (13) when every step from fromIndex on is satisfied; in v2 the CH 7
        /// teaser never completes, so for any fromIndex &lt;= MaxStepIndex the result is at most
        /// MaxStepIndex (12). fromIndex is clamped to &lt;= StepCount.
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

        // ------------------------------------------------------------------ predicates

        private static bool SetupDone(PlayerProgress player, WorldState state)
        {
            if (IngredientStocks.Total(player.ingredients) < 1) return false;
            if (BottleStocks.Total(player.bottles) >= 1) return true;
            if (state.cities == null) return false;
            for (int i = 0; i < state.cities.Count; i++)
            {
                CityState city = state.cities[i];
                if (city != null && BottleStocks.Total(city.crate) >= 1) return true;
            }
            return false;
        }

        private static bool FirstSaleDone(PlayerProgress player)
        {
            if (player.discoveredRecipeIds != null && player.discoveredRecipeIds.Count > 0) return true;
            return player.dirtyCash > 0; // fallback for a state that has street cash but no recipe bookkeeping
        }

        /// <summary>The producing underling from the catalog: the first UnderlinkData with bottlesPerDay &gt; 0 (no id literal).</summary>
        private static UnderlinkData FindProducingUnderling(WorldCatalog catalog)
        {
            if (catalog.underlinks == null) return null;
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                UnderlinkData underlink = catalog.underlinks[i];
                if (underlink != null && underlink.bottlesPerDay > 0 && !string.IsNullOrEmpty(underlink.id)) return underlink;
            }
            return null;
        }

        private static UnderlingAssignment FindProducingAssignment(PlayerProgress player, WorldCatalog catalog)
        {
            UnderlinkData producer = FindProducingUnderling(catalog);
            if (producer == null || player.underlings == null) return null;
            for (int i = 0; i < player.underlings.Count; i++)
            {
                UnderlingAssignment assignment = player.underlings[i];
                if (assignment != null && assignment.underlingId == producer.id) return assignment;
            }
            return null;
        }

        private static bool CapturedHomeCity(PlayerProgress player)
        {
            string home = player.homeCityId;
            if (string.IsNullOrEmpty(home) || player.capturedCityIds == null) return false;
            for (int i = 0; i < player.capturedCityIds.Count; i++)
            {
                if (player.capturedCityIds[i] == home) return true;
            }
            return false;
        }

        private static bool InAnotherCity(WorldState state, PlayerProgress player)
        {
            if (state.cities == null || state.cities.Count < 2) return false;
            if (string.IsNullOrEmpty(player.homeCityId) || string.IsNullOrEmpty(player.currentCityId)) return false;
            return player.currentCityId != player.homeCityId;
        }

        private static bool CapturedSecondCityWithUnderling(WorldState state, PlayerProgress player)
        {
            if (player.capturedCityIds == null || player.underlings == null) return false;
            string home = player.homeCityId ?? "";
            for (int i = 0; i < player.capturedCityIds.Count; i++)
            {
                string captured = player.capturedCityIds[i];
                if (string.IsNullOrEmpty(captured) || captured == home) continue;
                if (state.FindCity(captured) == null) continue;
                for (int j = 0; j < player.underlings.Count; j++)
                {
                    UnderlingAssignment assignment = player.underlings[j];
                    if (assignment != null && !string.IsNullOrEmpty(assignment.underlingId) && assignment.cityId == captured) return true;
                }
            }
            return false;
        }
    }
}
