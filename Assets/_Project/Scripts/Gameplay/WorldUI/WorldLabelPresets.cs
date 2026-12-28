using System;

namespace Underlord.Gameplay.WorldUI
{
    /// <summary>
    /// Copy presets for the Leap 2 (L5-L7) and Leap 3 (L8-L10) world labels (T-061 follow-up), plus the Hands loop
    /// (Wave A) stations/stash/checkpoint labels: one place for the title / subtitle / prompt-override strings
    /// Mika's wiring binds to <see cref="WorldTitleTag"/> and the interactables, so the builder never hand-copies
    /// copy. Sources: docs/narrative/world-labels-spec.md §7 (L5-L7, Nadia) + docs/notebooks/frankie.md "To Mika -
    /// Leap 2 (L5-L7) runtime interactables" (prompt overrides); docs/narrative/world-labels-spec.md §8 (L8-L10,
    /// Nadia) + docs/narrative/level8-10-syndicate.md §1 (nemesis names / cities / traits) and §4 (evidence nodes
    /// + weights); the Hands loop (hands-on physical labour + logistics plan) section added below follows the same
    /// style (titles <= 16, subtitles <= 44, pills <= 36 with "[E] ").
    ///
    /// Pure and engine-free (no UnityEngine, like WorldLabelFit): plain const strings + static Copy accessors.
    /// Every Copy accessor runs the copy through <see cref="WorldLabelFit.Title"/> / <see cref="WorldLabelFit.Subtitle"/>,
    /// so a preset can never exceed the line caps (title 30, subtitle 44). Copy conformance pass (Nadia, Core =
    /// canonical): every raw *Title / *Subtitle constant now fits its cap untrimmed (longest title 16, longest
    /// subtitle 43) — the fit only guards against future edits. Evidence labels/weights follow CaseFileRules.Labels +
    /// BalanceConfig.evidenceWeights; the case-file board counts RICO case weight (0..20), not a percentage.
    ///
    /// Usage (Mika): <c>WorldLabelPresets.Copy c = WorldLabelPresets.CivicDesk(pillarId); tag.Configure(c.Title, c.Subtitle);</c>
    /// </summary>
    public static class WorldLabelPresets
    {
        // ---- War Room terminal (Interactables/WarRoomTerminal) ----
        public const string WarRoomTitle = "War Room";
        // Copy-conformance: "Lieutenants · civic · convoys · market · quests" was 47 chars and got trimmed to 39 by
        // the fit; "Crew" keeps all five entries inside 44 chars (40) with nothing trimmed.
        public const string WarRoomSubtitle = "Crew \u00B7 civic \u00B7 convoys \u00B7 market \u00B7 quests";   // 40 chars, fits 44 whole
        public const string WarRoomPrompt = "Open the War Room";

        // ---- Chop Bench (Interactables/ChopBench) ----
        public const string ChopBenchTitle = "Chop Bench";
        public const string ChopBenchSubtitle = "Strip \u00B7 sort \u00B7 re-shell";
        public const string ChopBenchPrompt = "Play the Chop Bench";

        // ---- Chop Shop site label (§7 row: Sites/Site_*_chop_shop) and owned state ----
        public const string ChopShopTitle = "Chop Shop";
        public const string ChopShopSubtitle = "Hot Parts \u2014 for sale $480 dirty";
        public const string ChopShopOwnedSubtitle = "Chop Shop \u2014 yours";

        // ---- Chop Shop property sign (Leap 1 property-sign pattern: "For Sale — <name>" / "Property sign · $<ask> dirty") ----
        /// <summary>Prefix shared by every property-sign title ("For Sale — ").</summary>
        public const string SignPrefix = "For Sale \u2014 ";
        public const int ChopShopPriceDirty = 480;
        public const string ChopShopSignTitle = SignPrefix + ChopShopTitle;
        public const string ChopShopSignSubtitle = "Property sign \u00B7 $480 dirty";
        public const string ChopShopPromptBuy = "Buy Chop Shop \u2014 $480 dirty";
        public const string ChopShopPromptOwned = "Chop Shop \u2014 yours";

        // ---- Civic desks (Interactables/CivicDesk_<pillarId>; pillarId values = CivicDeskInteractable.pillarId) ----
        public const string PillarSheriff = "sheriff";
        public const string PillarJudge = "judge";
        public const string PillarMayor = "mayor";
        public const string PillarUnionBoss = "union_boss";

        public const string CivicSheriffTitle = "Sheriff's Desk";
        public const string CivicSheriffSubtitle = "Civic pillar \u2014 county law";
        public const string CivicJudgeTitle = "Judge's Bench";
        public const string CivicJudgeSubtitle = "Civic pillar \u2014 the docket";
        public const string CivicMayorTitle = "Mayor's Office";
        public const string CivicMayorSubtitle = "Civic pillar \u2014 City Hall";
        public const string CivicUnionBossTitle = "Union Hall Desk";
        public const string CivicUnionBossSubtitle = "Civic pillar \u2014 the docks";

        /// <summary>Safe fallback copy for a null / empty / unknown pillar id (never null, always fits).</summary>
        public const string CivicFallbackTitle = "Civic Desk";
        public const string CivicFallbackSubtitle = "Civic pillar";

        // §7 copy-table overrides for CivicDeskInteractable.promptBribe / .promptInPocket ({name} / {favor} tokens).
        public const string CivicDeskPromptBribe = "Court the {name}";
        public const string CivicDeskPromptInPocket = "{name} in your pocket \u2014 {favor}";

        // ---- Lab Bench (Interactables/LabUpgrade) ----
        public const string LabBenchTitle = "Lab Bench";
        public const string LabBenchSubtitle = "Upgrade the lab (L1\u2013L3)";
        // §7 copy-table overrides for LabBenchInteractable.promptUpgrade / .promptMaxed ({cost} / {level} tokens).
        public const string LabBenchPromptUpgrade = "Upgrade the lab";
        public const string LabBenchPromptMaxed = "Lab at max level \u2014 Level {level}";

        // ---- Convoy Board (Interactables/ConvoyBoard) ----
        public const string ConvoyBoardTitle = "Convoy Board";
        public const string ConvoyBoardSubtitle = "Dispatch \u00B7 track \u00B7 inspect";
        /// <summary>§7 override for ConvoyBoardInteractable.promptDispatch (the built-in dispatch line is 40 chars with "[E] ").</summary>
        public const string ConvoyBoardPrompt = "Open the convoy board";

        // ---- Market Board (Interactables/MarketBoard) ----
        public const string MarketBoardTitle = "Market Board";
        public const string MarketBoardSubtitle = "Demand \u00B7 prices \u00B7 crazes";
        /// <summary>§7 override for MarketBoardInteractable.prompt.</summary>
        public const string MarketBoardPrompt = "Read the market board";

        // ---- Wiretap / Phone Junction (Interactables/Wiretap) ----
        public const string WiretapTitle = "Phone Junction";
        public const string WiretapSubtitle = "Wiretap \u2014 listen or leave it";
        /// <summary>§7 override for WiretapInteractable.promptPlace.</summary>
        public const string WiretapPromptPlace = "Plant a wiretap";
        /// <summary>§7 override for WiretapInteractable.promptActive.</summary>
        public const string WiretapPromptActive = "Check the wiretap";

        // ---- Weigh Station (Interactables/WeighStation, optional highway trigger) ----
        public const string WeighStationTitle = "Weigh Station";
        public const string WeighStationSubtitle = "State Troopers \u2014 inspections on the highway";
        public const string WeighStationPrompt = "Face the inspection";

        // ===================================================================================== L8–L10 (Leap 3, world-labels-spec.md §8)
        // §8 copy (Nadia). Every title below is <= 16 chars (§8 rule) and every base subtitle <= 36; the dismissed
        // evidence state reaches 44 (the enforced WorldLabelFit.SubtitleMaxChars). Dynamic states / numbers are the
        // owning component's job (§8: "the tag only renders it"); braces below mark those tokens.

        // ---- Rival's Table: one per nemesis (Interactables/NemesisTable_nem_01..06) ----
        public const string RivalTableTitle = "Rival's Table";
        public const string RivalTableSubtitleRequested = "Sit-Down requested";
        public const string RivalTableFallbackSubtitle = "Unknown rival";
        // §8 subtitle pattern "<Boss> \u00B7 <City> \u00B7 <Trait>". CANONICAL data = the seeded Core Nemesis assets
        // (Data/Core/Nemeses/Nem01..06.asset, CoreDataSeeder.cs SetNemesis nem_01..nem_06, Resources/Characters/
        // nemeses.json): id, display name, archetype, signature trait and home city are the seeded values. (Nadia is
        // aligning level8-10-syndicate.md §1 and world-labels-spec.md §8 to the same canonical names; the earlier
        // narrative names Tex Harlan / Odessa Pike / Delphine Marchetti / Silas Rourke / Dov Kessler / Con Tull are
        // superseded.) Trait words are the level8-10-syndicate.md §1.1 trait display names; cities are the CityData
        // display names shortened where needed to keep the line inside 44 chars (St. Jude Parish -> St. Jude).
        public const string Nem01Subtitle = "Don Marchetti \u00B7 Ashford \u00B7 Skimmer";           // nem_01 kingpin ashford skimmer (33)
        public const string Nem02Subtitle = "Sylvia Vane \u00B7 Red Mesa \u00B7 Grudge Keeper";      // nem_02 fixer city_b grudge_keeper (38)
        public const string Nem03Subtitle = "Big Earl \u00B7 Millport \u00B7 Snitch";                // nem_03 butcher millport snitch (28)
        public const string Nem04Subtitle = "The Ghost \u00B7 St. Jude \u00B7 Coup Plotter";          // nem_04 ghost st_jude coup_plotter (35)
        public const string Nem05Subtitle = "Warden Kroll \u00B7 Timberline \u00B7 Kingmaker";        // nem_05 warden timberline kingmaker (37)
        public const string Nem06Subtitle = "Heiress Calloway \u00B7 New York \u00B7 Cold Blooded";   // nem_06 heiress new_york cold_blooded (42)
        public const int NemesisCount = 6;
        public const string RivalTablePromptSitDown = "Call a Sit-Down";
        public const string RivalTablePromptAtWar = "Call a Sit-Down \u2014 at war";
        public const string RivalTablePromptDefeated = "Empty table \u2014 {city} is yours";

        // ---- Sit-Down Booth (Interactables/SitDownBooth) ----
        public const string SitDownBoothTitle = "Sit-Down Booth";
        public const string SitDownBoothSubtitle = "Talk it out \u00B7 or don't";
        public const string SitDownBoothPromptTake = "Take the booth";
        public const string SitDownBoothPromptFree = "The booth is free tonight";

        // ---- Shell Office (Interactables/ShellOffice) ----
        public const string ShellOfficeTitle = "Shell Office";
        public const string ShellOfficeSubtitle = "Paper companies, clean money";
        public const string ShellOfficeSubtitleFormed = "2 of 4 shells formed";
        public const string ShellOfficeSubtitleFormedTemplate = "{formed} of {total} shells formed";
        public const string ShellOfficePromptOpen = "Open the shell office";

        // ---- Cash Drop (Interactables/LaunderDrop) ----
        public const string CashDropTitle = "Cash Drop";
        public const string CashDropSubtitle = "Shell laundry \u00B7 Tier II capacity";
        public const string CashDropSubtitleNoShell = "No shell formed yet";
        public const string CashDropPromptLaunder = "Launder cash";
        public const string CashDropPromptNoShell = "No shell \u2014 form a Corner Store";

        // ---- Case File Board (Interactables/CaseFileBoard) ----
        // RICO case weight is 0..20 (sum of BalanceConfig.evidenceWeights {3,2,2,3,2,2,2,2,1,1}); Core thresholds:
        // lawTierRicoCaseWeight 12 (RICO Task Force tier), caseWeightFallThreshold 18 (EndingRules fall). There is no
        // percentage in Core. Worst-case fill ("Known evidence · 10 of 10 · weight 20/20") is 40 chars -> fits 44;
        // the 2-digit weight in the old "{known} of {total} nodes · weight {weight}/20" wording overflowed (45).
        public const string CaseFileBoardTitle = "Case File Board";
        public const string CaseFileBoardSubtitle = "Known evidence \u00B7 3 of 10 \u00B7 weight 7/20";   // 38 chars (3 nodes, weight 3+2+2)
        public const string CaseFileBoardSubtitleTemplate = "Known evidence \u00B7 {known} of {total} \u00B7 weight {weight}/20";
        public const int CaseFileWeightTotal = 20;
        public const string CaseFileBoardPromptRead = "Read the case file";

        // ---- Evidence nodes (Interactables/EvidenceNode_ev_01..10) ----
        // CANONICAL copy = Core CaseFileRules.Labels + BalanceConfig.evidenceWeights {3,2,2,3,2,2,2,2,1,1} (total 20):
        //   ev_01 wiretap transcript (3) · ev_02 undercover buyer (2) · ev_03 convoy manifest (2) · ev_04 informant
        //   statement (3) · ev_05 shell ledger (2) · ev_06 bribe receipts (2) · ev_07 RICO seizure record (2) ·
        //   ev_08 coup witness statement (2) · ev_09 sit-down witness (1) · ev_10 booking sheet (1).
        // Subtitle = "<label, first letter capitalised> · weight N" (base 23-33 chars, all fit 44).
        public const string EvidenceTitle = "Evidence";
        public const string EvidenceFallbackSubtitle = "Unknown evidence";
        public const string EvidenceStateKnown = "Known";
        public const string EvidenceStateDismissed = "Dismissed";
        public const int EvidenceNodeCount = 10;
        public const int EvidenceWeightTotal = 20;
        public const string Ev01Subtitle = "Wiretap transcript \u00B7 weight 3";       // ev_01
        public const string Ev02Subtitle = "Undercover buyer \u00B7 weight 2";         // ev_02
        public const string Ev03Subtitle = "Convoy manifest \u00B7 weight 2";          // ev_03
        public const string Ev04Subtitle = "Informant statement \u00B7 weight 3";      // ev_04
        public const string Ev05Subtitle = "Shell ledger \u00B7 weight 2";             // ev_05
        public const string Ev06Subtitle = "Bribe receipts \u00B7 weight 2";           // ev_06
        public const string Ev07Subtitle = "RICO seizure record \u00B7 weight 2";      // ev_07
        public const string Ev08Subtitle = "Coup witness statement \u00B7 weight 2";   // ev_08
        public const string Ev09Subtitle = "Sit-down witness \u00B7 weight 1";         // ev_09
        public const string Ev10Subtitle = "Booking sheet \u00B7 weight 1";            // ev_10
        public const string EvidencePromptWork = "Work the evidence";
        public const string EvidencePromptDismissed = "Dismissed \u2014 sweep the tap";

        // ---- Notice Board (Interactables/StoryletBoard) ----
        public const string NoticeBoardTitle = "Notice Board";
        public const string NoticeBoardSubtitle = "Side work, odd jobs, small wars";
        public const string NoticeBoardPromptCheck = "Check the notice board";
        public const string NoticeBoardPromptActive = "Notice board \u2014 {count} active";

        // ---- New York Gate (Interactables/NYGate) ----
        public const string NewYorkGateTitle = "New York Gate";
        public const string NewYorkGateSubtitle = "The old neighborhood \u2014 Act IV";
        public const string NewYorkGatePromptFly = "Fly east \u2014 New York";
        public const string NewYorkGatePromptLocked = "New York \u2014 requires Level {level}";

        // ---- Commission Phone (Interactables/CommissionTelephone) ----
        public const string CommissionPhoneTitle = "Commission Phone";
        public const string CommissionPhoneSubtitle = "The East Coast wants its cut";
        public const string CommissionPhonePromptAnswer = "Answer the Commission";

        // ---- Mod Terminal (Interactables/ModsTerminal) ----
        public const string ModTerminalTitle = "Mod Terminal";
        public const string ModTerminalSubtitle = "Loaded overrides from Mods/";
        public const string ModTerminalPromptView = "View loaded mods";
        public const string ModTerminalPromptNone = "View loaded mods \u2014 {count} loaded";

        // ===================================================================================== Hands loop (Wave A)
        // Hands-on physical labour + logistics loop (user plan, 9 steps). New interactables / props; copy in the
        // world-label style (§1-§8): title <= 16, subtitle <= 44, pill <= 36 including "[E] ". Wave A production
        // stations, inventory / trash / stash, and Wave C stubs (checkpoint, own car, dealer post). "{name}" /
        // "{count}" / "{price}" braces (if any) mark tokens the owning component fills; the constants below are the
        // full prompt lines for the default state (no "[E] " prefix - WorldLabelFit.Pill adds it).

        // ---- production stations ----
        public const string GrowTentTitle = "Grow Tent";
        public const string GrowTentSubtitle = "Water \u00B7 feed \u00B7 watch the light";
        public const string GrowTentPrompt = "Tend the Grow Tent";

        public const string ShroomChamberTitle = "Shroom Chamber";
        public const string ShroomChamberSubtitle = "Mist \u00B7 vent \u00B7 flush";
        public const string ShroomChamberPrompt = "Mist the Shroom Chamber";

        public const string ChemStationTitle = "Chem Station";
        public const string ChemStationSubtitle = "Measure \u00B7 mix \u00B7 heat";
        public const string ChemStationPrompt = "Cook at the Chem Station";

        public const string LabOvenTitle = "Lab Oven";
        public const string LabOvenSubtitle = "Bake \u00B7 watch the gauge";
        public const string LabOvenPrompt = "Bake in the Lab Oven";

        public const string ShatterBenchTitle = "Shatter Bench";
        public const string ShatterBenchSubtitle = "Scrape \u00B7 shatter \u00B7 brick";
        public const string ShatterBenchPrompt = "Work the Shatter Bench";

        public const string SoakVatTitle = "Soak Vat";
        public const string SoakVatSubtitle = "Soak \u00B7 strain \u00B7 press";
        public const string SoakVatPrompt = "Soak at the Vat";

        public const string BrickPressTitle = "Brick Press";
        public const string BrickPressSubtitle = "Load \u00B7 press \u00B7 cure";
        public const string BrickPressPrompt = "Press a Brick";

        // ---- inventory / trash / stash (Cash Drop already exists above as §8 CashDrop) ----
        public const string TrashCollectorTitle = "Trash Collector";
        public const string TrashCollectorSubtitle = "Bag it \u00B7 recycle it \u00B7 get paid";
        public const string TrashCollectorPrompt = "Recycle the trash";

        public const string TrashBagTitle = "Trash Bag";
        public const string TrashBagSubtitle = "Bag the waste";
        public const string TrashBagPrompt = "Grab the trash bag";

        public const string StashLockerTitle = "Stash Locker";
        public const string StashLockerSubtitle = "Store \u00B7 take \u00B7 count";
        public const string StashLockerPrompt = "Open the stash locker";

        public const string StorageLockerTitle = "Storage Locker";
        public const string StorageLockerSubtitle = "Store what you can't carry";
        public const string StorageLockerPrompt = "Open the storage locker";

        public const string RoomStashTitle = "Room Stash";
        public const string RoomStashSubtitle = "Your room \u00B7 limited space";
        public const string RoomStashPrompt = "Open your room stash";

        public const string WarehouseStashTitle = "Warehouse Stash";
        public const string WarehouseStashSubtitle = "Big space \u00B7 big rent";
        public const string WarehouseStashPrompt = "Open the warehouse stash";

        public const string TrunkTitle = "Trunk";
        public const string TrunkSubtitle = "In the car \u00B7 small stash";
        public const string TrunkPrompt = "Open the trunk";

        // ---- Wave C stubs (highway / vehicles / dealer routes) ----
        public const string CheckpointTitle = "Checkpoint";
        public const string CheckpointSubtitle = "Troopers \u2014 bags and trunks";
        public const string CheckpointPrompt = "Stop at the checkpoint";

        public const string YourCarTitle = "Your Car";
        public const string YourCarSubtitle = "Trunk \u00B7 fuel \u00B7 drive";
        public const string YourCarPrompt = "Get in your car";

        public const string DealerPostTitle = "Dealer Post";
        public const string DealerPostSubtitle = "Assign a dealer route";
        public const string DealerPostPrompt = "Assign a dealer route";

        // ---- keyed lookup fallback (WorldLabelPresets.Hands) ----
        public const string HandsFallbackTitle = "Station";
        public const string HandsFallbackSubtitle = "Unknown station";
        public const int HandsPresetCount = 17;

        /// <summary>
        /// A fitted (title, subtitle) pair. Both lines are non-null and already pass WorldLabelFit.Title / Subtitle:
        /// title &lt;= WorldLabelFit.TitleMaxChars (30), subtitle &lt;= WorldLabelFit.SubtitleMaxChars (44).
        /// </summary>
        public readonly struct Copy
        {
            public readonly string Title;
            public readonly string Subtitle;

            public Copy(string title, string subtitle)
            {
                Title = title ?? string.Empty;
                Subtitle = subtitle ?? string.Empty;
            }

            public override string ToString()
            {
                return "[" + Title + " | " + Subtitle + "]";
            }
        }

        // ===================================================================================== fitted pairs

        /// <summary>War Room terminal: "War Room" / "Crew · civic · convoys · market · quests" (40 chars, fits 44 untrimmed).</summary>
        public static Copy WarRoom { get { return Make(WarRoomTitle, WarRoomSubtitle); } }

        /// <summary>Chop Bench station: "Chop Bench" / "Strip · sort · re-shell".</summary>
        public static Copy ChopBench { get { return Make(ChopBenchTitle, ChopBenchSubtitle); } }

        /// <summary>Chop Shop site label (§7 row): "Chop Shop" / "Hot Parts — for sale $480 dirty".</summary>
        public static Copy ChopShop { get { return Make(ChopShopTitle, ChopShopSubtitle); } }

        /// <summary>Chop Shop site label once the player owns it: "Chop Shop" / "Chop Shop — yours".</summary>
        public static Copy ChopShopOwned { get { return Make(ChopShopTitle, ChopShopOwnedSubtitle); } }

        /// <summary>
        /// Property-sign label following the Leap 1 sign pattern ("For Sale — <name>" / "Property sign · $480 dirty").
        /// <paramref name="cityDisplayName"/> null / empty / whitespace -> "For Sale — Chop Shop";
        /// otherwise "For Sale — &lt;City&gt; Chop Shop" (e.g. "For Sale — Red Mesa Chop Shop", 29 chars). Fitted either way.
        /// </summary>
        public static Copy ChopShopSign(string cityDisplayName = null)
        {
            string city = WorldLabelFit.Normalize(cityDisplayName);
            string title = city.Length == 0 ? ChopShopSignTitle : SignPrefix + city + " " + ChopShopTitle;
            return Make(title, ChopShopSignSubtitle);
        }

        /// <summary>
        /// Civic desk label for a pillar id: sheriff / judge / mayor / union_boss (case-insensitive, trimmed).
        /// Null, empty or unknown ids return the safe fallback ("Civic Desk" / "Civic pillar").
        /// </summary>
        public static Copy CivicDesk(string pillarId)
        {
            string id = WorldLabelFit.Normalize(pillarId).ToLowerInvariant();
            switch (id)
            {
                case PillarSheriff: return Make(CivicSheriffTitle, CivicSheriffSubtitle);
                case PillarJudge: return Make(CivicJudgeTitle, CivicJudgeSubtitle);
                case PillarMayor: return Make(CivicMayorTitle, CivicMayorSubtitle);
                case PillarUnionBoss: return Make(CivicUnionBossTitle, CivicUnionBossSubtitle);
                default: return Make(CivicFallbackTitle, CivicFallbackSubtitle);
            }
        }

        /// <summary>True for the four pillar ids CivicDesk knows (case-insensitive; trimmed).</summary>
        public static bool IsKnownPillar(string pillarId)
        {
            string id = WorldLabelFit.Normalize(pillarId).ToLowerInvariant();
            return id == PillarSheriff || id == PillarJudge || id == PillarMayor || id == PillarUnionBoss;
        }

        /// <summary>The four civic pillar ids in §7 order: sheriff, judge, mayor, union_boss (fresh array, safe to mutate).</summary>
        public static string[] PillarIds()
        {
            return new string[] { PillarSheriff, PillarJudge, PillarMayor, PillarUnionBoss };
        }

        /// <summary>Lab Bench station: "Lab Bench" / "Upgrade the lab (L1–L3)".</summary>
        public static Copy LabBench { get { return Make(LabBenchTitle, LabBenchSubtitle); } }

        /// <summary>Convoy Board station: "Convoy Board" / "Dispatch · track · inspect" (pair ConvoyBoardPrompt with it).</summary>
        public static Copy ConvoyBoard { get { return Make(ConvoyBoardTitle, ConvoyBoardSubtitle); } }

        /// <summary>Market Board station: "Market Board" / "Demand · prices · crazes" (pair MarketBoardPrompt with it).</summary>
        public static Copy MarketBoard { get { return Make(MarketBoardTitle, MarketBoardSubtitle); } }

        /// <summary>Wiretap box: "Phone Junction" / "Wiretap — listen or leave it".</summary>
        public static Copy Wiretap { get { return Make(WiretapTitle, WiretapSubtitle); } }

        /// <summary>Optional highway weigh station: "Weigh Station" / "State Troopers — inspections on the highway".</summary>
        public static Copy WeighStation { get { return Make(WeighStationTitle, WeighStationSubtitle); } }

        // ===================================================================================== L8–L10 fitted pairs

        /// <summary>
        /// Rival's Table for nemesis index 1..6 (1 = nem_01 Don Marchetti … 6 = nem_06 Heiress Calloway; the nem_XX id number).
        /// Out-of-range indices return the safe fallback ("Rival's Table" / "Unknown rival").
        /// <paramref name="sitDownRequested"/> switches the subtitle to "Sit-Down requested" (§8 state).
        /// </summary>
        public static Copy RivalTable(int index, bool sitDownRequested = false)
        {
            if (index < 1 || index > NemesisCount) return RivalTableFallback(sitDownRequested);
            return Make(RivalTableTitle, sitDownRequested ? RivalTableSubtitleRequested : NemesisSubtitle(index));
        }

        /// <summary>
        /// Rival's Table for a nemesis id "nem_01".."nem_06" (case-insensitive, trimmed). Also accepts the six
        /// archetype ids as aliases: butcher, warden, heiress, ghost, fixer, kingpin. Unknown / null / empty ->
        /// safe fallback ("Rival's Table" / "Unknown rival"), never null.
        /// </summary>
        public static Copy RivalTable(string nemesisId, bool sitDownRequested = false)
        {
            int index = ResolveNemesisIndex(nemesisId);
            if (index == 0) return RivalTableFallback(sitDownRequested);
            return Make(RivalTableTitle, sitDownRequested ? RivalTableSubtitleRequested : NemesisSubtitle(index));
        }

        /// <summary>True for nem_01..nem_06 and the six archetype aliases (butcher, warden, heiress, ghost, fixer, kingpin).</summary>
        public static bool IsKnownNemesis(string idOrArchetype)
        {
            return ResolveNemesisIndex(idOrArchetype) != 0;
        }

        /// <summary>The six nemesis ids in §1 order: nem_01..nem_06 (fresh array, safe to mutate).</summary>
        public static string[] NemesisIds()
        {
            return new string[] { "nem_01", "nem_02", "nem_03", "nem_04", "nem_05", "nem_06" };
        }

        /// <summary>Sit-Down Booth: "Sit-Down Booth" / "Talk it out · or don't".</summary>
        public static Copy SitDownBooth { get { return Make(SitDownBoothTitle, SitDownBoothSubtitle); } }

        /// <summary>Shell Office: "Shell Office" / "Paper companies, clean money".</summary>
        public static Copy ShellOffice { get { return Make(ShellOfficeTitle, ShellOfficeSubtitle); } }

        /// <summary>Cash Drop: "Cash Drop" / "Shell laundry · Tier II capacity".</summary>
        public static Copy CashDrop { get { return Make(CashDropTitle, CashDropSubtitle); } }

        /// <summary>Case File Board: "Case File Board" / "Known evidence · 3 of 10 · weight 7/20" (weight-based, 0..20; Core thresholds 12 / 18).</summary>
        public static Copy CaseFileBoard { get { return Make(CaseFileBoardTitle, CaseFileBoardSubtitle); } }

        /// <summary>
        /// Evidence node for "ev_01".."ev_10" (case-insensitive, trimmed): "Evidence" / "&lt;label&gt; · weight N"
        /// (Core CaseFileRules.Labels + BalanceConfig.evidenceWeights). <paramref name="dismissed"/> swaps the
        /// weight for the state word: "&lt;label&gt; · Dismissed" (a dismissed node's weight no longer counts in
        /// the case file, and appending to the weighted line overflowed 44 on ev_08: 45 -> clamped). Longest
        /// dismissed line is 34 chars (ev_08). Unknown / null / empty -> fallback ("Evidence" / "Unknown evidence").
        /// </summary>
        public static Copy Evidence(string evId, bool dismissed = false)
        {
            int index = ResolveEvidenceIndex(evId);
            if (index == 0) return Make(EvidenceTitle, EvidenceFallbackSubtitle);
            if (dismissed) return Make(EvidenceTitle, EvidenceLabel(index) + " \u00B7 " + EvidenceStateDismissed);
            return Make(EvidenceTitle, EvidenceSubtitle(index));
        }

        /// <summary>True for ev_01..ev_10 (case-insensitive; trimmed).</summary>
        public static bool IsKnownEvidence(string evId)
        {
            return ResolveEvidenceIndex(evId) != 0;
        }

        /// <summary>The ten evidence node ids in §4 order: ev_01..ev_10 (fresh array, safe to mutate).</summary>
        public static string[] EvidenceNodeIds()
        {
            return new string[] { "ev_01", "ev_02", "ev_03", "ev_04", "ev_05", "ev_06", "ev_07", "ev_08", "ev_09", "ev_10" };
        }

        /// <summary>Notice Board (Interactables/StoryletBoard): "Notice Board" / "Side work, odd jobs, small wars".</summary>
        public static Copy NoticeBoard { get { return Make(NoticeBoardTitle, NoticeBoardSubtitle); } }

        /// <summary>New York Gate: "New York Gate" / "The old neighborhood — Act IV".</summary>
        public static Copy NewYorkGate { get { return Make(NewYorkGateTitle, NewYorkGateSubtitle); } }

        /// <summary>Commission Phone: "Commission Phone" / "The East Coast wants its cut".</summary>
        public static Copy CommissionPhone { get { return Make(CommissionPhoneTitle, CommissionPhoneSubtitle); } }

        /// <summary>Mod Terminal: "Mod Terminal" / "Loaded overrides from Mods/".</summary>
        public static Copy ModTerminal { get { return Make(ModTerminalTitle, ModTerminalSubtitle); } }

        private static Copy RivalTableFallback(bool sitDownRequested)
        {
            return Make(RivalTableTitle, sitDownRequested ? RivalTableSubtitleRequested : RivalTableFallbackSubtitle);
        }

        private static int ResolveNemesisIndex(string idOrArchetype)
        {
            string id = WorldLabelFit.Normalize(idOrArchetype).ToLowerInvariant();
            switch (id)
            {
                case "nem_01": case "kingpin": return 1;
                case "nem_02": case "fixer": return 2;
                case "nem_03": case "butcher": return 3;
                case "nem_04": case "ghost": return 4;
                case "nem_05": case "warden": return 5;
                case "nem_06": case "heiress": return 6;
                default: return 0;
            }
        }

        private static string NemesisSubtitle(int index)
        {
            switch (index)
            {
                case 1: return Nem01Subtitle;
                case 2: return Nem02Subtitle;
                case 3: return Nem03Subtitle;
                case 4: return Nem04Subtitle;
                case 5: return Nem05Subtitle;
                case 6: return Nem06Subtitle;
                default: return RivalTableFallbackSubtitle;
            }
        }

        private static int ResolveEvidenceIndex(string evId)
        {
            string id = WorldLabelFit.Normalize(evId).ToLowerInvariant();
            switch (id)
            {
                case "ev_01": return 1;
                case "ev_02": return 2;
                case "ev_03": return 3;
                case "ev_04": return 4;
                case "ev_05": return 5;
                case "ev_06": return 6;
                case "ev_07": return 7;
                case "ev_08": return 8;
                case "ev_09": return 9;
                case "ev_10": return 10;
                default: return 0;
            }
        }

        private static string EvidenceLabel(int index)
        {
            string subtitle = EvidenceSubtitle(index);
            int sep = subtitle.IndexOf(" \u00B7 ", StringComparison.Ordinal);
            return sep < 0 ? subtitle : subtitle.Substring(0, sep);
        }

        private static string EvidenceSubtitle(int index)
        {
            switch (index)
            {
                case 1: return Ev01Subtitle;
                case 2: return Ev02Subtitle;
                case 3: return Ev03Subtitle;
                case 4: return Ev04Subtitle;
                case 5: return Ev05Subtitle;
                case 6: return Ev06Subtitle;
                case 7: return Ev07Subtitle;
                case 8: return Ev08Subtitle;
                case 9: return Ev09Subtitle;
                case 10: return Ev10Subtitle;
                default: return EvidenceFallbackSubtitle;
            }
        }

        // ===================================================================================== Hands loop (Wave A) fitted pairs

        /// <summary>Grow Tent production station: "Grow Tent" / "Water · feed · watch the light".</summary>
        public static Copy GrowTent { get { return Make(GrowTentTitle, GrowTentSubtitle); } }
        /// <summary>Shroom Chamber production station: "Shroom Chamber" / "Mist · vent · flush".</summary>
        public static Copy ShroomChamber { get { return Make(ShroomChamberTitle, ShroomChamberSubtitle); } }
        /// <summary>Chem Station production station: "Chem Station" / "Measure · mix · heat".</summary>
        public static Copy ChemStation { get { return Make(ChemStationTitle, ChemStationSubtitle); } }
        /// <summary>Lab Oven production station: "Lab Oven" / "Bake · watch the gauge".</summary>
        public static Copy LabOven { get { return Make(LabOvenTitle, LabOvenSubtitle); } }
        /// <summary>Shatter Bench production station: "Shatter Bench" / "Scrape · shatter · brick".</summary>
        public static Copy ShatterBench { get { return Make(ShatterBenchTitle, ShatterBenchSubtitle); } }
        /// <summary>Soak Vat production station: "Soak Vat" / "Soak · strain · press".</summary>
        public static Copy SoakVat { get { return Make(SoakVatTitle, SoakVatSubtitle); } }
        /// <summary>Brick Press production station: "Brick Press" / "Load · press · cure".</summary>
        public static Copy BrickPress { get { return Make(BrickPressTitle, BrickPressSubtitle); } }

        /// <summary>Trash Collector prop: "Trash Collector" / "Bag it · recycle it · get paid".</summary>
        public static Copy TrashCollector { get { return Make(TrashCollectorTitle, TrashCollectorSubtitle); } }
        /// <summary>Trash Bag pickup: "Trash Bag" / "Bag the waste".</summary>
        public static Copy TrashBag { get { return Make(TrashBagTitle, TrashBagSubtitle); } }
        /// <summary>Stash Locker: "Stash Locker" / "Store · take · count".</summary>
        public static Copy StashLocker { get { return Make(StashLockerTitle, StashLockerSubtitle); } }
        /// <summary>Storage Locker: "Storage Locker" / "Store what you can't carry".</summary>
        public static Copy StorageLocker { get { return Make(StorageLockerTitle, StorageLockerSubtitle); } }
        /// <summary>Room Stash: "Room Stash" / "Your room · limited space".</summary>
        public static Copy RoomStash { get { return Make(RoomStashTitle, RoomStashSubtitle); } }
        /// <summary>Warehouse Stash: "Warehouse Stash" / "Big space · big rent".</summary>
        public static Copy WarehouseStash { get { return Make(WarehouseStashTitle, WarehouseStashSubtitle); } }
        /// <summary>Trunk (car boot): "Trunk" / "In the car · small stash".</summary>
        public static Copy Trunk { get { return Make(TrunkTitle, TrunkSubtitle); } }

        /// <summary>Checkpoint (Wave C stub): "Checkpoint" / "Troopers — bags and trunks".</summary>
        public static Copy Checkpoint { get { return Make(CheckpointTitle, CheckpointSubtitle); } }
        /// <summary>Your Car (Wave C stub): "Your Car" / "Trunk · fuel · drive".</summary>
        public static Copy YourCar { get { return Make(YourCarTitle, YourCarSubtitle); } }
        /// <summary>Dealer Post (Wave C stub): "Dealer Post" / "Assign a dealer route".</summary>
        public static Copy DealerPost { get { return Make(DealerPostTitle, DealerPostSubtitle); } }

        /// <summary>
        /// Hands loop preset by snake_case key: grow_tent, shroom_chamber, chem_station, lab_oven, shatter_bench,
        /// soak_vat, brick_press, trash_collector, trash_bag, stash_locker, storage_locker, room_stash,
        /// warehouse_stash, trunk, checkpoint, your_car, dealer_post (case-insensitive, trimmed). Unknown / null /
        /// empty -> safe fallback ("Station" / "Unknown station").
        /// </summary>
        public static Copy Hands(string key)
        {
            switch (WorldLabelFit.Normalize(key).ToLowerInvariant())
            {
                case "grow_tent": return GrowTent;
                case "shroom_chamber": return ShroomChamber;
                case "chem_station": return ChemStation;
                case "lab_oven": return LabOven;
                case "shatter_bench": return ShatterBench;
                case "soak_vat": return SoakVat;
                case "brick_press": return BrickPress;
                case "trash_collector": return TrashCollector;
                case "trash_bag": return TrashBag;
                case "stash_locker": return StashLocker;
                case "storage_locker": return StorageLocker;
                case "room_stash": return RoomStash;
                case "warehouse_stash": return WarehouseStash;
                case "trunk": return Trunk;
                case "checkpoint": return Checkpoint;
                case "your_car": return YourCar;
                case "dealer_post": return DealerPost;
                default: return Make(HandsFallbackTitle, HandsFallbackSubtitle);
            }
        }

        /// <summary>True for the 17 Hands loop keys understood by <see cref="Hands"/> (case-insensitive; trimmed).</summary>
        public static bool IsKnownHands(string key)
        {
            string k = WorldLabelFit.Normalize(key).ToLowerInvariant();
            switch (k)
            {
                case "grow_tent": case "shroom_chamber": case "chem_station": case "lab_oven": case "shatter_bench":
                case "soak_vat": case "brick_press": case "trash_collector": case "trash_bag": case "stash_locker":
                case "storage_locker": case "room_stash": case "warehouse_stash": case "trunk": case "checkpoint":
                case "your_car": case "dealer_post":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The 17 Hands loop keys in declaration order (fresh array, safe to mutate).</summary>
        public static string[] HandsKeys()
        {
            return new string[]
            {
                "grow_tent", "shroom_chamber", "chem_station", "lab_oven", "shatter_bench", "soak_vat", "brick_press",
                "trash_collector", "trash_bag", "stash_locker", "storage_locker", "room_stash", "warehouse_stash", "trunk",
                "checkpoint", "your_car", "dealer_post"
            };
        }

        private static Copy Make(string title, string subtitle)
        {
            return new Copy(WorldLabelFit.Title(title), WorldLabelFit.Subtitle(subtitle));
        }
    }
}
