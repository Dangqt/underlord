using System;
using System.Collections.Generic;

namespace Underlord.Core.Minigames
{
    /// <summary>
    /// THE 48 money-making minigames: the 28 T-067 defs (7 schemes × 4: Alcohol → Bud → Gambling →
    /// PackOpening → Protection → Vape → Brothel), the 4 Contraband defs of the L5 chop-bench
    /// vertical (<see cref="MoneyScheme.Contraband"/> = 7) and the 16 Wave A2 hands_* defs of the
    /// tactile production verticals (12 on Bud, 4 on Contraband). Each one a
    /// <see cref="MinigameDef"/> driven by one of the 4 templates
    /// (TimingBar 7 · HoldFill 12 · ClickSort 9 · SpotTheTell 4).
    /// Ordered by <see cref="MoneyScheme"/> (Alcohol → … → Brothel → Contraband) and, inside a
    /// scheme, in the brief's listed order. The Contraband ids are `contraband_*` (added with
    /// L5; Nadia's copy: Chop Bench · VIN Scrub &amp; Re-Shell · Torch &amp; Weld · Parts Bin Sort ·
    /// Buyer's Eye).
    ///
    /// Read-only: <see cref="All"/> and <see cref="ForScheme"/> return cached read-only lists of
    /// the shared def instances — treat the defs as immutable content.
    /// SfxIn is "mg_open" for every def; SfxOut is "mg_win" (the runner plays "mg_fail" instead
    /// when a finished Result.Success is false). IconKey == Id.
    /// ClickSort/SpotTheTell defs carry nominal BandCenter 0.5 / BandHalfWidth 0.10 (unused by
    /// those templates; their snapshot always reports band 0 and InBand false) so every def keeps
    /// the same sane field ranges.
    /// </summary>
    public static class MinigameCatalog
    {
        public const int Count = 48;

        public const string SfxOpen = "mg_open";
        public const string SfxWin = "mg_win";
        public const string SfxFail = "mg_fail";

        public const string HintTimingBar = "SPACE / CLICK";
        public const string HintHoldFill = "HOLD SPACE / CLICK";
        public const string HintClickSort = "CLICK THE LIT SLOT";
        public const string HintSpotTheTell = "APPROVE / FLAG";

        private static readonly IReadOnlyList<MinigameDef> Empty = Array.AsReadOnly(new MinigameDef[0]);
        private static readonly MinigameDef[] Defs = BuildDefs();
        private static readonly IReadOnlyList<MinigameDef> AllDefs = Array.AsReadOnly(Defs);
        private static readonly IReadOnlyList<MinigameDef>[] DefsByScheme = BuildByScheme();

        /// <summary>All 32 defs, read-only, ordered by scheme then listed order.</summary>
        public static IReadOnlyList<MinigameDef> All { get { return AllDefs; } }

        /// <summary>The def with this id, or null when unknown / null / empty.</summary>
        public static MinigameDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (string.Equals(Defs[i].Id, id, StringComparison.Ordinal)) return Defs[i];
            }
            return null;
        }

        /// <summary>The 4 defs of one scheme, in listed order (read-only; empty for None, an unknown scheme value, or outside 0..7).</summary>
        public static IReadOnlyList<MinigameDef> ForScheme(MoneyScheme scheme)
        {
            int index = (int)scheme;
            if (index < 0 || index >= DefsByScheme.Length) return Empty;
            IReadOnlyList<MinigameDef> list = DefsByScheme[index];
            return list ?? Empty;
        }

        private static IReadOnlyList<MinigameDef>[] BuildByScheme()
        {
            int schemes = 8; // real schemes 0..7 (Alcohol..Brothel + Contraband); None = -1 has no list
            List<MinigameDef>[] lists = new List<MinigameDef>[schemes];
            for (int s = 0; s < schemes; s++) lists[s] = new List<MinigameDef>();
            for (int i = 0; i < Defs.Length; i++)
            {
                int s = (int)Defs[i].Scheme;
                if (s >= 0 && s < schemes) lists[s].Add(Defs[i]);
            }
            IReadOnlyList<MinigameDef>[] result = new IReadOnlyList<MinigameDef>[schemes];
            for (int s = 0; s < schemes; s++) result[s] = Array.AsReadOnly(lists[s].ToArray());
            return result;
        }

        private static MinigameDef Make(
            string id, MoneyScheme scheme, MinigameTemplate template,
            string displayName, string verb, string flavor,
            float durationSeconds, int rounds, int itemCount, float speed,
            float bandHalfWidth, float bandCenter, float heatRisk)
        {
            MinigameDef def = new MinigameDef();
            def.Id = id;
            def.Scheme = scheme;
            def.Template = template;
            def.DisplayName = displayName;
            def.Verb = verb;
            def.Flavor = flavor;
            def.DurationSeconds = durationSeconds;
            def.Rounds = rounds;
            def.ItemCount = itemCount;
            def.Speed = speed;
            def.BandHalfWidth = bandHalfWidth;
            def.BandCenter = bandCenter;
            def.HeatRisk = heatRisk;
            def.PrimaryHint = HintFor(template);
            def.IconKey = id;
            def.SfxIn = SfxOpen;
            def.SfxOut = SfxWin;
            return def;
        }

        private static string HintFor(MinigameTemplate template)
        {
            switch (template)
            {
                case MinigameTemplate.TimingBar: return HintTimingBar;
                case MinigameTemplate.HoldFill: return HintHoldFill;
                case MinigameTemplate.ClickSort: return HintClickSort;
                case MinigameTemplate.SpotTheTell: return HintSpotTheTell;
                default: return "";
            }
        }

        private static MinigameDef[] BuildDefs()
        {
            const MinigameTemplate TB = MinigameTemplate.TimingBar;
            const MinigameTemplate HF = MinigameTemplate.HoldFill;
            const MinigameTemplate CS = MinigameTemplate.ClickSort;
            const MinigameTemplate ST = MinigameTemplate.SpotTheTell;
            // Nominal band for the two templates that do not use one (keeps every def in range).
            const float NominalHalfWidth = 0.10f;
            const float NominalCentre = 0.5f;

            return new[]
            {
                // ---------------------------------------------------------------- Alcohol (4)
                Make("still_pressure", MoneyScheme.Alcohol, TB,
                    "Copper Still Pressure", "TAP", "Vent the steam before the pipe bursts.",
                    6f, 4, 0, 1.05f, 0.12f, 0.5f, 0.8f),
                Make("mash_pour", MoneyScheme.Alcohol, HF,
                    "Mash Pour & Mix", "POUR", "Hold the pour on the mark and let the mash settle.",
                    6f, 1, 0, 0.55f, 0.10f, 0.70f, 0.3f),
                Make("bottle_fill", MoneyScheme.Alcohol, HF,
                    "Bottle Fill & Wax Seal", "FILL", "Fill to the shoulder, then wax the cap clean.",
                    8f, 2, 0, 0.62f, 0.07f, 0.78f, 0.2f),
                Make("crate_pack", MoneyScheme.Alcohol, CS,
                    "Crate Pack", "PACK", "Pack the lit slot before the crate leaves.",
                    8f, 6, 6, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),

                // ---------------------------------------------------------------- Bud (4)
                Make("soil_tamp", MoneyScheme.Bud, CS,
                    "Soil Tamp & Seed Drop", "TAMP", "Tamp each pot and drop the seed on the beat.",
                    6f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("uv_humidity", MoneyScheme.Bud, HF,
                    "UV & Humidity Slider", "HOLD", "Hold the dial on the sweet spot until the leaves perk up.",
                    7f, 2, 0, 0.58f, 0.09f, 0.65f, 0.2f),
                Make("leaf_trim", MoneyScheme.Bud, CS,
                    "Leaf Trim Flick", "TRIM", "Flick the lit leaf before it sugars over.",
                    7f, 6, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("jar_burp", MoneyScheme.Bud, ST,
                    "Jar Cure Burp", "JUDGE", "Check each jar and burp the ones that look off.",
                    8f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),

                // ---------------------------------------------------------------- Gambling (4)
                Make("slot_rig", MoneyScheme.Gambling, TB,
                    "Slot Rig", "HIT", "Hit the reel where the payout hides.",
                    6f, 3, 0, 1.1f, 0.10f, 0.5f, 0.45f),
                Make("card_stack", MoneyScheme.Gambling, CS,
                    "Card Stack Shuffle", "STACK", "Stack the lit card in the shuffle.",
                    8f, 8, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.4f),
                Make("chip_skim", MoneyScheme.Gambling, CS,
                    "Chip Count & Skim", "COUNT", "Count the chips and skim without a blink.",
                    8f, 7, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.5f),
                Make("dice_switch", MoneyScheme.Gambling, TB,
                    "Dice Switch", "SWAP", "Switch the dice before the shake settles.",
                    5f, 2, 0, 1.15f, 0.08f, 0.5f, 0.7f),

                // ---------------------------------------------------------------- PackOpening (4)
                Make("foil_rip", MoneyScheme.PackOpening, TB,
                    "Foil Rip & Reveal", "RIP", "Rip the foil on the beat and reveal the hit.",
                    6f, 3, 0, 1.0f, 0.11f, 0.5f, 0.1f),
                Make("slow_roll", MoneyScheme.PackOpening, HF,
                    "Slow-Roll Peel", "PEEL", "Peel slowly and stop on the money line.",
                    7f, 2, 0, 0.6f, 0.08f, 0.68f, 0.1f),
                Make("sleeve_grade", MoneyScheme.PackOpening, HF,
                    "Sleeve & Grade", "HOLD", "Hold at the grade line, then sleeve it.",
                    7f, 2, 0, 0.65f, 0.06f, 0.75f, 0.1f),
                Make("bulk_repack", MoneyScheme.PackOpening, HF,
                    "Bulk Repack", "HOLD", "Repack the bulk lot without denting a corner.",
                    5f, 1, 0, 0.6f, 0.07f, 0.72f, 0.1f),

                // ---------------------------------------------------------------- Protection (4)
                Make("shakedown", MoneyScheme.Protection, TB,
                    "Eye-Contact Shake-Down", "TAP", "Catch the eye contact and break the mark.",
                    7f, 4, 0, 0.9f, 0.12f, 0.5f, 0.9f),
                Make("envelope_collect", MoneyScheme.Protection, CS,
                    "Envelope Collect", "GRAB", "Grab the lit envelope before the door opens.",
                    7f, 5, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.6f),
                Make("warning_knock", MoneyScheme.Protection, TB,
                    "Warning Knock", "KNOCK", "Knock hard at the right beat.",
                    4f, 1, 0, 1.0f, 0.09f, 0.5f, 0.8f),
                Make("bribe_fold", MoneyScheme.Protection, HF,
                    "Bribe Fold", "HOLD", "Fold the bribe to the exact thickness.",
                    5f, 1, 0, 0.6f, 0.08f, 0.70f, 0.7f),

                // ---------------------------------------------------------------- Vape (4)
                Make("syringe_fill", MoneyScheme.Vape, HF,
                    "E-Liquid Syringe Fill", "HOLD", "Fill the syringe to the line, no bubbles.",
                    7f, 2, 0, 0.5f, 0.07f, 0.72f, 0.3f),
                Make("coil_wrap", MoneyScheme.Vape, HF,
                    "Coil Wrap & Wick", "HOLD", "Hold the wrap on the mark and wick it clean.",
                    5f, 1, 0, 0.6f, 0.08f, 0.66f, 0.2f),
                Make("label_print", MoneyScheme.Vape, HF,
                    "Custom Label Print", "HOLD", "Stop the label at the cut line.",
                    7f, 2, 0, 0.58f, 0.07f, 0.74f, 0.2f),
                Make("counter_distraction", MoneyScheme.Vape, CS,
                    "Counter Distraction", "TAP", "Tap the lit drop before the clerk looks up.",
                    6f, 5, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.5f),

                // ---------------------------------------------------------------- Brothel (4)
                Make("bouncer_check", MoneyScheme.Brothel, ST,
                    "Door Bouncer Check", "CHECK", "Read the room: nod the regulars through, bounce the tells.",
                    9f, 5, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.8f),
                Make("mood_dimmer", MoneyScheme.Brothel, HF,
                    "Mood & Lighting Dimmer", "HOLD", "Hold the dimmer on the mood line, three times over.",
                    8f, 3, 0, 0.6f, 0.09f, 0.70f, 0.4f),
                Make("panic_clear", MoneyScheme.Brothel, CS,
                    "Back-Room Panic Clear", "CLEAR", "Clear the lit slot before the knock comes.",
                    8f, 6, 5, 1.1f, NominalHalfWidth, NominalCentre, 0.9f),
                Make("tab_split", MoneyScheme.Brothel, ST,
                    "Tab & Hush-Money Split", "JUDGE", "Split the tab and swallow the hush money.",
                    8f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.6f),

                // ---------------------------------------------------------------- Contraband (4) — L5, Chop Bench
                Make("contraband_vin_scrub", MoneyScheme.Contraband, TB,
                    "VIN Scrub & Re-Shell", "SCRUB", "Scrub the VIN and re-shell the door before the yard wakes.",
                    7f, 4, 0, 0.95f, 0.11f, 0.5f, 0.7f),
                Make("contraband_torch_weld", MoneyScheme.Contraband, HF,
                    "Torch & Weld", "HOLD", "Hold the torch steady along the seam until the weld sets.",
                    6f, 2, 0, 0.6f, 0.08f, 0.70f, 0.5f),
                Make("contraband_parts_bin_sort", MoneyScheme.Contraband, CS,
                    "Parts Bin Sort", "SORT", "Sort the lit part into the right bin before the next crate lands.",
                    8f, 6, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.4f),
                Make("contraband_buyers_eye", MoneyScheme.Contraband, ST,
                    "Buyer's Eye", "JUDGE", "Read the buyer: nod the clean parts through, flag the tells.",
                    8f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.4f),

                // ---------------------------------------------------------------- hands_* — Wave A2 tactile production (16)
                // 4 per vertical: bud (grow tent), shroom (cellar chamber), elixir (bench/oven), block (press).
                // The four doc stage-3 "Sequence" steps run on ClickSort in v1 (no 5th template).
                Make("hands_tent_plant", MoneyScheme.Bud, CS,
                    "Tent Plant & Tuck", "PLANT", "Tuck each cutting into its tray before the lamp warms.",
                    7f, 6, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_tent_water", MoneyScheme.Bud, HF,
                    "Tent Water & Feed", "WATER", "Hold the feed steady until the trays read damp, not drowned.",
                    7f, 2, 0, 0.60f, 0.08f, 0.70f, 0.2f),
                Make("hands_tent_trim", MoneyScheme.Bud, TB,
                    "Tent Trim", "TRIM", "Flick the fan leaf at the green band — early is hay.",
                    7f, 4, 0, 1.0f, 0.10f, 0.5f, 0.2f),
                Make("hands_tent_cure", MoneyScheme.Bud, CS,
                    "Jar Cure & Burp", "CURE", "Burp the jars in order until the cure settles clean.",
                    8f, 6, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_shroom_substrate", MoneyScheme.Bud, CS,
                    "Substrate Mix", "MIX", "Layer cake, casing, moisture — in that order, no shortcuts.",
                    7f, 6, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_shroom_mist", MoneyScheme.Bud, HF,
                    "Chamber Mist", "MIST", "Hold the mister on the cool band until the threads take.",
                    7f, 2, 0, 0.58f, 0.08f, 0.72f, 0.2f),
                Make("hands_shroom_pin", MoneyScheme.Bud, ST,
                    "Pin Check", "PIN", "Read each block: pin the bright knots, leave the fuzz alone.",
                    8f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_shroom_flush", MoneyScheme.Bud, CS,
                    "Flush & Pick", "FLUSH", "Soak, drain, pick — the flush is on a count of four.",
                    8f, 6, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_chem_mix", MoneyScheme.Bud, CS,
                    "Bench Mix", "MIX", "Pour the base, the catalyst, the colour — one beaker each.",
                    7f, 6, 5, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_oven_bake", MoneyScheme.Bud, TB,
                    "Oven Bake", "BAKE", "Hold the oven at the amber band until the timer ticks over.",
                    8f, 3, 0, 0.90f, 0.11f, 0.5f, 0.2f),
                Make("hands_shatter_scrape", MoneyScheme.Bud, HF,
                    "Shatter & Scrape", "SCRAPE", "Press the scraper flat and draw — one clean sheet, no crumbs.",
                    7f, 2, 0, 0.60f, 0.07f, 0.72f, 0.3f),
                Make("hands_crystal_pack", MoneyScheme.Bud, CS,
                    "Pack the Vials", "PACK", "Lid, label, rack — pack the vials in shelf order.",
                    8f, 6, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_vat_soak", MoneyScheme.Contraband, HF,
                    "Vat Soak", "SOAK", "Hold the vat at the line until the colour takes right through.",
                    8f, 2, 0, 0.55f, 0.08f, 0.70f, 0.3f),
                Make("hands_press_brick", MoneyScheme.Contraband, TB,
                    "Press the Block", "PRESS", "Pull the lever at the edge of the band — early and it crumbles.",
                    7f, 4, 0, 1.0f, 0.10f, 0.5f, 0.3f),
                Make("hands_block_dry", MoneyScheme.Contraband, ST,
                    "Rack Dry", "DRY", "Read the racks: turn the damp ones, leave the cracked ones.",
                    8f, 4, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f),
                Make("hands_block_stamp", MoneyScheme.Contraband, CS,
                    "Stamp & Wrap", "STAMP", "Stamp the marks in order and wrap before the ink dries.",
                    8f, 6, 4, 1.0f, NominalHalfWidth, NominalCentre, 0.2f)
            };
        }
    }
}
