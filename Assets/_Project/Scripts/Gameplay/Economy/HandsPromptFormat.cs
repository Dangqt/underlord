using System;
using System.Globalization;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Pure, engine-free copy for the Wave A "hands" interactables (TrashCollectorInteractable,
    /// StashContainerInteractable), the shop / warehouse hours refusals on ShopCounterInteractable
    /// and the day-schedule HUD lines. One home for every string; no Unity types and no Core
    /// access - callers pass the already-resolved numbers / hours from BalanceConfig.
    ///
    /// Label titles mirror WorldLabelPresets.Hands(key) titles (the single copy home for the world
    /// labels; the strings are repeated here as plain constants so this formatter stays pure BCL -
    /// no UnityEngine, no WorldUI dependency - and Tools/HandsVerifier asserts the parity):
    /// "Trash Collector", "Stash Locker", "Room Stash", "Trunk", "Warehouse Stash". Copy follows
    /// docs/design/hands-loop.md §1.2 / §1.4 / §5 where it names the case:
    ///   trash prompt      "Recycle the trash"   (empty: "Nothing to collect — yard clean.")
    ///   trash preview     "Trash Collector — 6 bags · $24" / "Trash Collector — yard clean"
    ///   stash open        "Open the stash locker" / "Open the room stash" / "Open the trunk" / "Open the warehouse stash"
    ///   stash status      "Stash Locker — 12/48"
    ///   shop hours        "Shop closed — opens 08:00" · "Shops are shut — open 08:00 to 18:00."
    ///   warehouse hours   "Warehouse closed — opens 18:00" · "The warehouse is open 18:00 to 21:00."
    ///   hour clock        "08:00" (24 h, U+2014 em dash, U+00B7 dot separators)
    /// Hours come from BalanceConfig (shopsOpenHour 8, shopsCloseHour 18, warehouseOpenHour 18,
    /// curfewHour 21) - never hardcoded - via HourClock(hour).
    /// </summary>
    public static class HandsPromptFormat
    {
        public const string TrashCollectPrompt = "Recycle the trash";
        public const string TrashEmpty = "Nothing to collect \u2014 yard clean.";
        public const string TrashYardClean = "yard clean";
        public const string TrashTitle = "Trash Collector";          // = WorldLabelPresets.TrashCollectorTitle
        public const string StashLockerTitle = "Stash Locker";       // = WorldLabelPresets.StashLockerTitle
        public const string RoomStashTitle = "Room Stash";           // = WorldLabelPresets.RoomStashTitle
        public const string TrunkTitle = "Trunk";                    // = WorldLabelPresets.TrunkTitle
        public const string WarehouseStashTitle = "Warehouse Stash"; // = WorldLabelPresets.WarehouseStashTitle

        public const string StashFull = "Stash full \u2014 sell, move, or upgrade.";
        public const string StashNothingToDeposit = "Nothing in the crate to stash.";
        public const string StashEmpty = "The stash is empty.";
        public const string StashFallbackTitle = "Stash";

        public const string Separator = " \u2014 "; // " — "
        public const string Dot = " \u00B7 ";      // " · "

        /// <summary>"1 bag" / "6 bags" (0 or less -> "0 bags").</summary>
        public static string Bags(int bags)
        {
            int n = bags < 0 ? 0 : bags;
            return n.ToString(CultureInfo.InvariantCulture) + (n == 1 ? " bag" : " bags");
        }

        /// <summary>"$24" (whole dollars with invariant thousands separators; negative clamps to $0).</summary>
        public static string Money(int dollars)
        {
            return "$" + (dollars < 0 ? 0 : dollars).ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Trash collector status / preview line: "Trash Collector — 6 bags · $24" (title defaults
        /// to the label preset "Trash Collector" when empty); no waste -> "Trash Collector — yard clean".
        /// </summary>
        public static string TrashPreview(string title, int bags, int payout)
        {
            string name = string.IsNullOrEmpty(title) ? TrashTitle : title;
            if (bags <= 0) return name + Separator + TrashYardClean;
            return name + Separator + Bags(bags) + Dot + Money(payout);
        }

        /// <summary>24-hour clock text for an hour-of-day: 8 -> "08:00", 18 -> "18:00", 0 -> "00:00" (wraps mod 24).</summary>
        public static string HourClock(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>Prompt while the shops are shut: "Shop closed — opens 08:00" (hours from BalanceConfig.shopsOpenHour).</summary>
        public static string ShopClosed(int shopsOpenHour)
        {
            return "Shop closed" + Separator + "opens " + HourClock(shopsOpenHour);
        }

        /// <summary>Refusal when a purchase is attempted while the shops are shut: "Shops are shut — open 08:00 to 18:00."</summary>
        public static string ShopShut(int shopsOpenHour, int shopsCloseHour)
        {
            return "Shops are shut" + Separator + "open " + HourClock(shopsOpenHour) + " to " + HourClock(shopsCloseHour) + ".";
        }

        /// <summary>Prompt while the warehouse is shut: "Warehouse closed — opens 18:00" (hours from BalanceConfig.warehouseOpenHour).</summary>
        public static string WarehouseClosed(int warehouseOpenHour)
        {
            return "Warehouse closed" + Separator + "opens " + HourClock(warehouseOpenHour);
        }

        /// <summary>Refusal when the warehouse is used outside Dusk: "The warehouse is open 18:00 to 21:00."</summary>
        public static string WarehouseShut(int warehouseOpenHour, int warehouseCloseHour)
        {
            return "The warehouse is open " + HourClock(warehouseOpenHour) + " to " + HourClock(warehouseCloseHour) + ".";
        }

        /// <summary>Label title for a StashKinds value: "Stash Locker" / "Room Stash" / "Trunk" / "Warehouse Stash" (unknown -> "Stash").</summary>
        public static string StashTitle(string kind)
        {
            switch (kind)
            {
                case "locker": return StashLockerTitle;
                case "room": return RoomStashTitle;
                case "trunk": return TrunkTitle;
                case "warehouse": return WarehouseStashTitle;
                default: return StashFallbackTitle;
            }
        }

        /// <summary>Prompt for a stash that does not exist yet (first Interact creates it): "Open the stash locker" etc.</summary>
        public static string StashOpenPrompt(string kind)
        {
            switch (kind)
            {
                case "locker": return "Open the stash locker";
                case "room": return "Open the room stash";
                case "trunk": return "Open the trunk";
                case "warehouse": return "Open the warehouse stash";
                default: return "Open the stash";
            }
        }

        /// <summary>Prompt / status line for an existing stash: "Stash Locker — 12/48" (count / capacity clamped to >= 0).</summary>
        public static string StashStatus(string kind, int count, int capacity)
        {
            int c = count < 0 ? 0 : count;
            int cap = capacity < 0 ? 0 : capacity;
            return StashTitle(kind) + Separator + c.ToString(CultureInfo.InvariantCulture) + "/" + cap.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Stash prompt: exists ? "Stash Locker — 12/48" : "Open the stash locker".</summary>
        public static string StashPrompt(string kind, bool exists, int count, int capacity)
        {
            return exists ? StashStatus(kind, count, capacity) : StashOpenPrompt(kind);
        }

        /// <summary>Core's deposit mismatch text, built locally so the interactable can refuse before touching the crate: "stash 'stash_1' holds 'herb'".</summary>
        public static string StashHolds(string stashId, string heldProductId)
        {
            return "stash '" + (stashId ?? "") + "' holds '" + (heldProductId ?? "") + "'";
        }

        // ------------------------------------------------------------------ Wave A2 production stations
        // Copy for ProductionStationInteractable (H-16). The seven station prompts mirror the
        // WorldLabelPresets Hands-loop constants (parity asserted in Tools/HandsVerifier; the
        // constants are repeated here so this formatter stays pure BCL). Every prompt fits the
        // 36-char pill with "[E] " for the preset station names and real product names.

        public const string GrowTentPrompt = "Tend the Grow Tent";               // = WorldLabelPresets.GrowTentPrompt
        public const string ShroomChamberPrompt = "Mist the Shroom Chamber";     // = WorldLabelPresets.ShroomChamberPrompt
        public const string ChemStationPrompt = "Cook at the Chem Station";      // = WorldLabelPresets.ChemStationPrompt
        public const string LabOvenPrompt = "Bake in the Lab Oven";              // = WorldLabelPresets.LabOvenPrompt
        public const string ShatterBenchPrompt = "Work the Shatter Bench";       // = WorldLabelPresets.ShatterBenchPrompt
        public const string SoakVatPrompt = "Soak at the Vat";                   // = WorldLabelPresets.SoakVatPrompt
        public const string BrickPressPrompt = "Press a Brick";                  // = WorldLabelPresets.BrickPressPrompt

        public const string ProductionReadyLabel = "Ready";
        public const string ProductionStageFallbackLabel = "Stage";
        public const string ProductionDefaultStation = "Station";
        public const string ProductionNoSlotSuffix = "no slot";
        public const string ProductionStartFallback = "Start a production slot";
        public const string ProductionHarvestFallback = "Harvest";
        public const string ProductionHarvestPrefix = "Harvest ";
        public const string ProductionAutoPrefix = "Auto \u2014 lab Lv ";      // "Auto — lab Lv 1"
        public const string ProductionAutoSuffix = "Auto";

        /// <summary>
        /// Stage action prompt for a ProductionLines line / stage 0..3: bud -> "Tend the Grow Tent",
        /// shroom -> "Mist the Shroom Chamber", elixir -> 0 "Cook at the Chem Station" / 1 "Bake in the
        /// Lab Oven" / 2-3 "Work the Shatter Bench", block -> 0 "Soak at the Vat" / 1-3 "Press a
        /// Brick". "" for an unknown line or a stage outside 0..3.
        /// </summary>
        public static string ProductionStagePrompt(string lineId, int stage)
        {
            if (stage < 0 || stage > 3) return "";
            switch (lineId)
            {
                case "bud": return GrowTentPrompt;
                case "shroom": return ShroomChamberPrompt;
                case "elixir":
                    if (stage == 0) return ChemStationPrompt;
                    if (stage == 1) return LabOvenPrompt;
                    return ShatterBenchPrompt;
                case "block":
                    return stage == 0 ? SoakVatPrompt : BrickPressPrompt;
                default: return "";
            }
        }

        /// <summary>"Start the &lt;line&gt; line" (e.g. "Start the bud line"); blank line -> "Start a production slot".</summary>
        public static string ProductionStartPrompt(string lineId)
        {
            string id = (lineId ?? "").Trim();
            return id.Length == 0 ? ProductionStartFallback : "Start the " + id + " line";
        }

        /// <summary>"Harvest &lt;Product&gt;" (e.g. "Harvest Heartland Green"); blank -> "Harvest".</summary>
        public static string ProductionHarvestPrompt(string productName)
        {
            string name = (productName ?? "").Trim();
            return name.Length == 0 ? ProductionHarvestFallback : ProductionHarvestPrefix + name;
        }

        /// <summary>"Auto — lab Lv &lt;n&gt;" (the lab level the auto-completed stage needs).</summary>
        public static string ProductionAutoPrompt(int labLevel)
        {
            return ProductionAutoPrefix + (labLevel < 0 ? 0 : labLevel).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Care verb for a TendKinds value: water "Water", mist "Spritz", heat "Heat", cool "Chill", vent "Air out", else "Tend".</summary>
        public static string ProductionTendVerb(string kind)
        {
            switch (kind)
            {
                case "water": return "Water";
                case "mist": return "Spritz";
                case "heat": return "Heat";
                case "cool": return "Chill";
                case "vent": return "Air out";
                default: return "Tend";
            }
        }

        /// <summary>Tend prompt: "&lt;verb&gt; the &lt;station&gt;" (e.g. "Water the Grow Tent", "Spritz the Shroom Chamber").</summary>
        public static string ProductionTendPrompt(string kind, string stationName)
        {
            string name = string.IsNullOrEmpty(stationName) ? ProductionDefaultStation : stationName;
            return ProductionTendVerb(kind) + " the " + name;
        }

        /// <summary>
        /// Secondary status line: "Grow Tent — Flower · 3/8 ticks · 78% · Lv 1" (auto appends
        /// " · Auto"; progress clamps to 0..stageTicks, stageTicks >= 1, percent/lab >= 0; a
        /// blank stage label falls back to "Stage").
        /// </summary>
        public static string ProductionStatus(string stationName, string stageLabel, int progressTicks, int stageTicks, int purityPercent, int labLevel, bool auto)
        {
            string name = string.IsNullOrEmpty(stationName) ? ProductionDefaultStation : stationName;
            string label = string.IsNullOrEmpty(stageLabel) ? ProductionStageFallbackLabel : stageLabel;
            int ticks = stageTicks < 1 ? 1 : stageTicks;
            int progress = progressTicks < 0 ? 0 : (progressTicks > ticks ? ticks : progressTicks);
            int percent = purityPercent < 0 ? 0 : purityPercent;
            int lab = labLevel < 0 ? 0 : labLevel;
            string text = name + Separator + label + Dot
                + progress.ToString(CultureInfo.InvariantCulture) + "/" + ticks.ToString(CultureInfo.InvariantCulture) + " ticks" + Dot
                + percent.ToString(CultureInfo.InvariantCulture) + "%" + Dot + "Lv " + lab.ToString(CultureInfo.InvariantCulture);
            return auto ? text + Dot + ProductionAutoSuffix : text;
        }

        /// <summary>Status line when the line has no slot at the site: "Grow Tent — no slot".</summary>
        public static string ProductionNoSlot(string stationName)
        {
            string name = string.IsNullOrEmpty(stationName) ? ProductionDefaultStation : stationName;
            return name + Separator + ProductionNoSlotSuffix;
        }

        /// <summary>Upper-cases the first character of a stage name ("flower" -> "Flower"); "" stays "".</summary>
        public static string Capitalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (char.IsUpper(text[0])) return text;
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        // ------------------------------------------------------------------ Wave B demanding regulars
        // Copy for DemandingCustomerDirector / DemandingCustomerBrain (system 4, hands-loop §2.3).

        public const string RegularFallbackTitle = "Regular";
        public const string DemandingWantsPrefix = "Wants ";
        public const string DemandingFallbackProduct = "a fix";
        public const string DemandingTipSuffix = "% tip";
        public const string DemandingReasonTooFar = "too far";
        public const string DemandingReasonTimeout = "timeout";

        /// <summary>Nameplate / label title for a demanding regular: the regular's displayName, else "Regular".</summary>
        public static string DemandingTitle(string displayName)
        {
            string name = (displayName ?? "").Trim();
            return name.Length == 0 ? RegularFallbackTitle : name;
        }

        /// <summary>
        /// Subtitle line for a demanding regular: "Wants Heartland Green · +20% tip" (blank product ->
        /// "a fix"; tipPercent &lt;= 0 -> "Wants &lt;product&gt;", no tip suffix). U+00B7 dot separator.
        /// </summary>
        public static string DemandingWantsLine(string productName, int tipPercent)
        {
            string name = (productName ?? "").Trim();
            if (name.Length == 0) name = DemandingFallbackProduct;
            if (tipPercent <= 0) return DemandingWantsPrefix + name;
            return DemandingWantsPrefix + name + Dot + "+" + tipPercent.ToString(CultureInfo.InvariantCulture) + DemandingTipSuffix;
        }

        /// <summary>One Debug.Log line when a demanding regular gives up: "Demanding regular 'Regular 2' gave up (timeout)."</summary>
        public static string DemandingGaveUpLine(string regularName, string reason)
        {
            string name = (regularName ?? "").Trim();
            if (name.Length == 0) name = RegularFallbackTitle;
            string why = string.IsNullOrEmpty(reason) ? DemandingReasonTimeout : reason;
            return "Demanding regular '" + name + "' gave up (" + why + ").";
        }
    }
}
