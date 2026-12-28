using System;
using Underlord.Gameplay;

namespace Underlord.Leap2Verifier
{
    public static partial class Tests
    {
        // =================================================================== Leap2PromptFormat (pure)

        private static void Format_Money_And_MarketPercent_And_Arrow_Table()
        {
            Check.Equal("$150", Leap2PromptFormat.Money(150), "money 150");
            Check.Equal("$0", Leap2PromptFormat.Money(0), "money 0");
            Check.Equal("$0", Leap2PromptFormat.Money(-5), "negative money clamps to $0");
            Check.Equal("$1234567", Leap2PromptFormat.Money(1234567), "invariant digits");

            Check.Equal(12, Leap2PromptFormat.MarketPercent(1.12f), "1.12 -> +12");
            Check.Equal(-12, Leap2PromptFormat.MarketPercent(0.88f), "0.88 -> -12");
            Check.Equal(-25, Leap2PromptFormat.MarketPercent(0.75f), "0.75 -> -25");
            Check.Equal(30, Leap2PromptFormat.MarketPercent(1.30f), "1.30 -> +30");
            Check.Equal(0, Leap2PromptFormat.MarketPercent(1.0f), "1.0 -> 0");
            Check.Equal(12, Leap2PromptFormat.MarketPercent(1.124f), "1.124 -> 12");
            Check.Equal(13, Leap2PromptFormat.MarketPercent(1.125f), "1.125 -> 13 (away from zero)");
            Check.Equal(-13, Leap2PromptFormat.MarketPercent(0.875f), "0.875 -> -13 (away from zero)");
            Check.Equal(0, Leap2PromptFormat.MarketPercent(0.996f), "0.996 -> 0 (rounds to neutral)");
            Check.Equal(0, Leap2PromptFormat.MarketPercent(1.004f), "1.004 -> 0 (rounds to neutral)");
            Check.Equal(0, Leap2PromptFormat.MarketPercent(float.NaN), "NaN -> 0");
            Check.Equal(0, Leap2PromptFormat.MarketPercent(float.PositiveInfinity), "Infinity -> 0");

            Check.Equal("▲", Leap2PromptFormat.Arrow(1.12f), "up arrow");
            Check.Equal("▼", Leap2PromptFormat.Arrow(0.88f), "down arrow");
            Check.Equal("•", Leap2PromptFormat.Arrow(1.0f), "flat");
            Check.Equal("•", Leap2PromptFormat.Arrow(0.996f), "flat after rounding");
            Check.Equal("•", Leap2PromptFormat.Arrow(float.NaN), "NaN flat");

            Check.Equal("▲", Leap2PromptFormat.UpArrow, "UpArrow constant");
            Check.Equal("▼", Leap2PromptFormat.DownArrow, "DownArrow constant");
            Check.Equal("•", Leap2PromptFormat.FlatMark, "FlatMark constant");
            Check.Equal(0x25B2, (int)Leap2PromptFormat.UpArrow[0], "UpArrow is U+25B2");
            Check.Equal(0x25BC, (int)Leap2PromptFormat.DownArrow[0], "DownArrow is U+25BC");
            Check.Equal(0x2022, (int)Leap2PromptFormat.FlatMark[0], "FlatMark is U+2022");
        }

        private static void Format_MarketLine_Table()
        {
            Check.Equal("Herb ▲ +12%", Leap2PromptFormat.MarketLine("Herb", 1.12f), "up line");
            Check.Equal("Herb ▼ -12%", Leap2PromptFormat.MarketLine("Herb", 0.88f), "down line");
            Check.Equal("Herb ▼ -25%", Leap2PromptFormat.MarketLine("Herb", 0.75f), "down 25");
            Check.Equal("Herb ▲ +30%", Leap2PromptFormat.MarketLine("Herb", 1.30f), "up 30");
            Check.Equal("Herb • 0%", Leap2PromptFormat.MarketLine("Herb", 1.0f), "neutral line");
            Check.Equal("Herb • 0%", Leap2PromptFormat.MarketLine("Herb", 0.996f), "neutral after rounding");
            Check.Equal("? ▲ +12%", Leap2PromptFormat.MarketLine("", 1.12f), "empty label -> ?");
            Check.Equal("? • 0%", Leap2PromptFormat.MarketLine(null, float.NaN), "null label + NaN -> ? • 0%");
            Check.True(Leap2PromptFormat.LabUpgrade(150).Contains("—"), "em dash in lab prompt");
            Check.Equal("Upgrade lab — $150 dirty".IndexOf("—"), Leap2PromptFormat.LabUpgrade(150).IndexOf("—"), "em dash position matches the documented copy");
        }

        private static void Format_Lab_Civic_Strings_Exact()
        {
            Check.Equal("Upgrade lab — $150 dirty", Leap2PromptFormat.LabUpgrade(150), "lab upgrade cost");
            Check.Equal("Upgrade lab — $350 dirty", Leap2PromptFormat.LabUpgrade(350), "lab upgrade cost 350");
            Check.Equal("Upgrade lab — $700 dirty", Leap2PromptFormat.LabUpgrade(700), "lab upgrade cost 700");
            Check.Equal("Upgrade lab — $0 dirty", Leap2PromptFormat.LabUpgrade(-1), "negative cost clamps to $0");
            Check.Equal("Lab — maxed (Lv 3)", Leap2PromptFormat.LabMaxed(3), "lab maxed 3");
            Check.Equal("Lab — maxed (Lv 0)", Leap2PromptFormat.LabMaxed(-2), "negative level clamps to 0");
            Check.Equal("Not your site", Leap2PromptFormat.LabNotYourSite, "not your site copy");
            Check.Equal("Not a lab site", Leap2PromptFormat.LabNotALab, "not a lab copy");

            Check.Equal("Bribe the Sheriff — $100", Leap2PromptFormat.Bribe("Sheriff", 100), "bribe sheriff");
            Check.Equal("Bribe the Sheriff — in your pocket", Leap2PromptFormat.BribeInPocket("Sheriff"), "bribe in pocket");
            Check.Equal("Bribe the Pillar — $100", Leap2PromptFormat.Bribe("", 100), "empty name -> Pillar");
            Check.Equal("Bribe the Pillar — in your pocket", Leap2PromptFormat.BribeInPocket(null), "null name -> Pillar");
            Check.Equal("Check market demand", Leap2PromptFormat.MarketPrompt, "market prompt copy");
        }

        private static void Format_PillarName_Table()
        {
            Check.Equal("Sheriff", Leap2PromptFormat.PillarName("sheriff"), "sheriff");
            Check.Equal("Judge", Leap2PromptFormat.PillarName("judge"), "judge");
            Check.Equal("Mayor", Leap2PromptFormat.PillarName("mayor"), "mayor");
            Check.Equal("Union Boss", Leap2PromptFormat.PillarName("union_boss"), "union boss");
            Check.Equal("king", Leap2PromptFormat.PillarName("king"), "unknown id passes through");
            Check.Equal("Pillar", Leap2PromptFormat.PillarName(""), "empty -> Pillar");
            Check.Equal("Pillar", Leap2PromptFormat.PillarName(null), "null -> Pillar");
        }

        private static void Format_Convoy_Dispatch_Eta_NoRoute_Table()
        {
            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", Leap2PromptFormat.Dispatch(4, "Herb", "Red Mesa", 2, 1), "dispatch default");
            Check.Equal("Dispatch 2 Bourbon to Ashford — ETA 4h", Leap2PromptFormat.Dispatch(2, "Bourbon", "Ashford", 4, 1), "dispatch 2/4h");
            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", Leap2PromptFormat.Dispatch(4, "Herb", "Red Mesa", 3, 2), "3 ticks at 2/h -> 2h (ceil)");
            Check.Equal("Dispatch 4 Herb to Red Mesa — ETA 2h", Leap2PromptFormat.Dispatch(4, "Herb", "Red Mesa", 2, 0), "ticksPerHour 0 treated as 1");
            Check.Equal("Dispatch 0 Herb to Red Mesa — ETA 2h", Leap2PromptFormat.Dispatch(0, "Herb", "Red Mesa", 2, 1), "0 units shown as-is");
            Check.Equal("Dispatch 0 Herb to Red Mesa — ETA 2h", Leap2PromptFormat.Dispatch(-3, "Herb", "Red Mesa", 2, 1), "negative units clamp to 0");
            Check.Equal("Dispatch 1 ? to ? — ETA 0h", Leap2PromptFormat.Dispatch(1, "", null, 0, 1), "empty labels -> ?; 0 ticks -> 0h");

            Check.Equal("2h", Leap2PromptFormat.Eta(2, 1), "eta 2");
            Check.Equal("1h", Leap2PromptFormat.Eta(1, 2), "eta 1 tick at 2/h -> 1h (ceil)");
            Check.Equal("18h", Leap2PromptFormat.Eta(72, 4), "eta 72 ticks at 4/h -> 18h");
            Check.Equal("3h", Leap2PromptFormat.Eta(5, 2), "eta 5 ticks at 2/h -> 3h (ceil)");
            Check.Equal("0h", Leap2PromptFormat.Eta(0, 1), "eta 0");
            Check.Equal("0h", Leap2PromptFormat.Eta(-7, 1), "eta negative -> 0h");

            Check.Equal("No route to Red Mesa", Leap2PromptFormat.NoRoute("Red Mesa"), "no route");
            Check.Equal("No route to ?", Leap2PromptFormat.NoRoute(""), "no route empty label");
        }

        private static void Format_Fill_Templates_And_WholeHours()
        {
            Check.Equal("fallback", Leap2PromptFormat.Fill("", "fallback"), "empty template -> fallback");
            Check.Equal("fallback", Leap2PromptFormat.Fill(null, "fallback"), "null template -> fallback");
            Check.Equal("", Leap2PromptFormat.Fill("", null), "empty template + null fallback -> empty");
            Check.Equal("Court the {name}", Leap2PromptFormat.Fill("Court the {name}", "fallback"), "no token pairs -> template verbatim");
            Check.Equal("Court the Sheriff", Leap2PromptFormat.Fill("Court the {name}", "fallback", "{name}", "Sheriff"), "{name} filled");
            Check.Equal("Sheriff in your pocket — 64", Leap2PromptFormat.Fill("{name} in your pocket — {favor}", "fallback", "{name}", "Sheriff", "{favor}", "64"), "two tokens filled");
            Check.Equal("Upgrade the lab — $150", Leap2PromptFormat.Fill("Upgrade the lab — {cost}", "fallback", "{cost}", "$150"), "{cost} filled");
            Check.Equal("x {unknown} $150", Leap2PromptFormat.Fill("x {unknown} {cost}", "fallback", "{cost}", "$150"), "unknown token left verbatim");
            Check.Equal("", Leap2PromptFormat.Fill("{name}", "fallback", "{name}", null), "null value -> empty string");
            Check.Equal("a {a} b", Leap2PromptFormat.Fill("a {a} b", "fallback", "{a}"), "odd token list: dangling token ignored");
            Check.Equal("plain", Leap2PromptFormat.Fill("plain", "fallback"), "template without tokens kept");
            Check.Equal("Ship 4 Herb to Red Mesa (2h)", Leap2PromptFormat.Fill("Ship {units} {product} to {city} ({eta})", "fb",
                "{units}", "4", "{product}", "Herb", "{city}", "Red Mesa", "{eta}", Leap2PromptFormat.Eta(2, 1)), "convoy template + Eta");

            Check.Equal("72", Leap2PromptFormat.WholeHours(72, 1), "whole hours 72");
            Check.Equal("18", Leap2PromptFormat.WholeHours(70, 4), "whole hours ceil 70/4 = 18");
            Check.Equal("0", Leap2PromptFormat.WholeHours(0, 1), "whole hours 0");
            Check.Equal("0", Leap2PromptFormat.WholeHours(-3, 1), "negative -> 0");
            Check.Equal("5", Leap2PromptFormat.WholeHours(5, 0), "ticksPerHour 0 treated as 1");
        }

        private static void Format_Wiretap_Duration_HoursLeft_Table()
        {
            Check.Equal("Place wiretap — $150 clean (3 d)", Leap2PromptFormat.PlaceWiretap(150, 72, 1, 24), "72 ticks = 3 d");
            Check.Equal("Place wiretap — $150 clean (2 d)", Leap2PromptFormat.PlaceWiretap(150, 48, 1, 24), "48 ticks = 2 d");
            Check.Equal("Place wiretap — $150 clean (30h)", Leap2PromptFormat.PlaceWiretap(150, 30, 1, 24), "30 ticks -> 30h");
            Check.Equal("Place wiretap — $150 clean (18h)", Leap2PromptFormat.PlaceWiretap(150, 72, 4, 24), "72 ticks at 4/h, 96/day -> 18h");
            Check.Equal("Place wiretap — $150 clean (0h)", Leap2PromptFormat.PlaceWiretap(150, 0, 1, 24), "0 ticks -> 0h");
            Check.Equal("Place wiretap — $0 clean (3 d)", Leap2PromptFormat.PlaceWiretap(-10, 72, 1, 24), "negative cost clamps to $0");

            Check.Equal("2 d", Leap2PromptFormat.Duration(48, 1, 24), "duration 2 days");
            Check.Equal("49h", Leap2PromptFormat.Duration(49, 1, 24), "duration just over 2 days -> hours");
            Check.Equal("25h", Leap2PromptFormat.Duration(49, 2, 24), "49 ticks at 2/h (48/day) -> 25h (ceil)");
            Check.Equal("0h", Leap2PromptFormat.Duration(-1, 1, 24), "negative duration -> 0h");
            Check.Equal("4 d", Leap2PromptFormat.Duration(96, 1, 24), "96 ticks = 4 d");

            Check.Equal("Wiretap active — 72h left", Leap2PromptFormat.WiretapActive(72, 1), "active 72h");
            Check.Equal("Wiretap active — 62h left", Leap2PromptFormat.WiretapActive(62, 1), "active 62h");
            Check.Equal("Wiretap active — 18h left", Leap2PromptFormat.WiretapActive(70, 4), "70 ticks at 4/h -> 18h (ceil)");
            Check.Equal("Wiretap active — 0h left", Leap2PromptFormat.WiretapActive(0, 1), "active 0h");
            Check.Equal("Wiretap active — 0h left", Leap2PromptFormat.WiretapActive(-5, 1), "negative left -> 0h");
            Check.Equal("3h", Leap2PromptFormat.HoursLeft(5, 2), "hours left 5 ticks at 2/h -> 3h");
            Check.Equal("0h", Leap2PromptFormat.HoursLeft(0, 1), "hours left 0");
        }
    }
}
