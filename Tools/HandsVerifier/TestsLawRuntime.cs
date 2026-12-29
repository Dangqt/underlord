using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using Underlord.Gameplay.WorldUI;
using Underlord.UI;
using UnityEngine;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// System 8 — law-enforcement runtime: pure LawPromptFormat copy, pure CheckpointFlow state
    /// machine (deterministic with injected time / fixed street roll), and the real SearchInteractable
    /// against the real Core (NewGame -> AddProductUnits / ResolveFrisk / TryAssaultOfficer /
    /// ReportSuspicion / InvestigationRules.ScanContraband).
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> LawRuntimeTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("LawFormat_StateLines_Timer_Prompts_Outcomes_Table_And_Fit", LawFormat_StateLines_Timer_Prompts_Outcomes_Table_And_Fit));
            l.Add(T("CheckpointFlow_Defaults_Clamps_Idle_Throttle_Forced_And_Roll", CheckpointFlow_Defaults_Clamps_Idle_Throttle_Forced_And_Roll));
            l.Add(T("CheckpointFlow_Active_Timer_City_Jail_StateReplace_Cooldown", CheckpointFlow_Active_Timer_City_Jail_StateReplace_Cooldown));
            l.Add(T("CheckpointFlow_PromptActive_Chase_By_State_And_Distance", CheckpointFlow_PromptActive_Chase_By_State_And_Distance));
            l.Add(T("CheckpointFlow_StreetRoll_Deterministic_And_Fnv1a", CheckpointFlow_StreetRoll_Deterministic_And_Fnv1a));
            l.Add(T("CheckpointFlow_NearestSpotIndex_Radius_Filter", CheckpointFlow_NearestSpotIndex_Radius_Filter));
            l.Add(T("CheckpointFlow_EndActiveEarly_SearchResolved_Cooldown", CheckpointFlow_EndActiveEarly_SearchResolved_Cooldown));
            l.Add(T("LawSearch_RealCore_Cooperate_Caught_Passed_Confiscate_Fine_Jail", LawSearch_RealCore_Cooperate_Caught_Passed_Confiscate_Fine_Jail));
            l.Add(T("LawSearch_RealCore_Resist_Assault_States_Heat_Suspicion", LawSearch_RealCore_Resist_Assault_States_Heat_Suspicion));
            l.Add(T("LawSearch_Prompt_Override_Unavailable_Minigame_NoGame_Kind_Events", LawSearch_Prompt_Override_Unavailable_Minigame_NoGame_Kind_Events));
            l.Add(T("LawSearch_AltHintLine_Gated_With_Prompt_And_Rendered_Under_The_Pill", LawSearch_AltHintLine_Gated_With_Prompt_And_Rendered_Under_The_Pill));
            l.Add(T("LawRuntime_Static_SourceGuards", LawRuntime_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ helpers

        private static CheckpointObservation LawObs(string state = "clear", bool game = true, string city = "ashford",
            bool jailed = false, bool playerPresent = true, float distance = 20f)
        {
            CheckpointObservation o = new CheckpointObservation();
            o.gameActive = game;
            o.investigationState = state;
            o.cityId = city;
            o.jailed = jailed;
            o.playerPresent = playerPresent;
            o.distanceToPlayer = distance;
            return o;
        }

        private static CheckpointFlow NewCheckpointFlow(int chancePerMille = 0, float check = 1.5f, float despawn = 90f,
            float cooldown = 30f, float searchRange = 3f)
        {
            CheckpointFlow flow = new CheckpointFlow();
            flow.StreetChancePerMille = chancePerMille;
            flow.CheckSeconds = check;
            flow.DespawnSeconds = despawn;
            flow.CooldownSeconds = cooldown;
            flow.SearchRange = searchRange;
            return flow;
        }

        private static int LawLogCount(GameManager gm, string type)
        {
            int n = 0;
            for (int i = 0; i < gm.State.log.Count; i++)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) n++;
            }
            return n;
        }

        private static string LawLastLog(GameManager gm, string type)
        {
            for (int i = gm.State.log.Count - 1; i >= 0; i--)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == type) return gm.State.log[i].summary ?? "";
            }
            return "";
        }

        private static int CityHeat(GameManager gm, string cityId)
        {
            CityState city = gm.State.FindCity(cityId);
            return city != null ? city.heat : -1;
        }

        private static SearchInteractable NewSearch(string name = "Search", string kind = null, string checkpointId = null)
        {
            SearchInteractable s = Attach<SearchInteractable>(name);
            if (kind != null) SetField(s, "kind", kind);
            if (checkpointId != null) SetField(s, "checkpointId", checkpointId);
            return s;
        }

        // ------------------------------------------------------------------ 1. pure copy

        private static void LawFormat_StateLines_Timer_Prompts_Outcomes_Table_And_Fit()
        {
            // checkpoint preset parity (WorldLabelPresets.Hands("checkpoint"))
            WorldLabelPresets.Copy preset = WorldLabelPresets.Hands("checkpoint");
            Check.Equal(preset.Title, LawPromptFormat.CheckpointTitle, "checkpoint title parity with WorldLabelPresets");
            Check.Equal(preset.Subtitle, LawPromptFormat.CheckpointSubtitle, "checkpoint subtitle parity");
            Check.Equal("Checkpoint", LawPromptFormat.CheckpointTitle, "checkpoint title copy");
            Check.Equal("Troopers \u2014 bags and trunks", LawPromptFormat.CheckpointSubtitle, "checkpoint subtitle copy");

            // state lines
            Check.Equal("Clear \u2014 nobody is looking", LawPromptFormat.StateLine("clear"), "clear line");
            Check.Equal("Investigating \u2014 troopers are watching", LawPromptFormat.StateLine("investigating"), "investigating line");
            Check.Equal("Under Arrest", LawPromptFormat.StateLine("under_arrest"), "under_arrest line");
            Check.Equal("WANTED \u2014 officers chase with tasers", LawPromptFormat.StateLine("wanted"), "wanted line");
            Check.Equal("WANTED DEAD OR ALIVE \u2014 lethal force", LawPromptFormat.StateLine("wanted_dead_or_alive"), "wanted_dead_or_alive line");
            Check.Equal(LawPromptFormat.ClearLine, LawPromptFormat.StateLine("  investigating ".Substring(0, 0)), "empty state -> clear line");
            Check.Equal(LawPromptFormat.InvestigatingLine, LawPromptFormat.StateLine("  investigating  "), "state line trims");
            Check.Equal(LawPromptFormat.ClearLine, LawPromptFormat.StateLine("unknown_state"), "unknown state -> clear line");
            Check.Equal(LawPromptFormat.ClearLine, LawPromptFormat.StateLine(null), "null state -> clear line");
            string[] states = { "clear", "investigating", "under_arrest", "wanted", "wanted_dead_or_alive" };
            for (int i = 0; i < states.Length; i++)
            {
                Check.True(LawPromptFormat.StateLine(states[i]).Length <= LawPromptFormat.RowMaxChars, "state line <= 64: " + states[i]);
                Check.True(LawPromptFormat.StateLine(states[i]).Length > 0, "state line non-empty: " + states[i]);
            }

            // wanted timer line
            Check.Equal("WANTED \u00B7 12h left", LawPromptFormat.WantedTimerLine(12), "wanted timer 12");
            Check.Equal("WANTED \u00B7 0h left", LawPromptFormat.WantedTimerLine(0), "wanted timer 0");
            Check.Equal("WANTED \u00B7 0h left", LawPromptFormat.WantedTimerLine(-5), "wanted timer negative clamps to 0");
            Check.Equal("WANTED \u00B7 24h left", LawPromptFormat.WantedTimerLine(24), "wanted timer 24");
            Check.True(LawPromptFormat.WantedTimerLine(12).Length <= LawPromptFormat.RowMaxChars, "wanted timer <= 64");
            Check.True(LawPromptFormat.WantedTimerLine(long.MaxValue).Length <= LawPromptFormat.RowMaxChars, "wanted timer huge <= 64");
            Check.Equal("WANTED \u00B7 9223372036854775807h left", LawPromptFormat.WantedTimerLine(long.MaxValue), "wanted timer huge fits without clipping");

            // search prompts (<= 32 chars: pill <= 36 with "[E] ")
            Check.Equal("Face the search", LawPromptFormat.FriskPrompt("body", 0), "body clean prompt");
            Check.Equal("Face the search \u2014 6 units", LawPromptFormat.FriskPrompt("body", 6), "body contraband prompt");
            Check.Equal("Face the search \u2014 1 unit", LawPromptFormat.FriskPrompt("body", 1), "body singular unit prompt");
            Check.Equal("Search the vehicle", LawPromptFormat.FriskPrompt("vehicle", 0), "vehicle clean prompt");
            Check.Equal("Search the vehicle \u2014 6 units", LawPromptFormat.FriskPrompt("vehicle", 6), "vehicle contraband prompt");
            Check.Equal("Search the vehicle \u2014 6 units", LawPromptFormat.FriskPrompt("  VEHICLE ", 6), "vehicle kind trims + case-insensitive");
            Check.Equal("Face the search \u2014 6 units", LawPromptFormat.FriskPrompt(null, 6), "null kind -> body");
            Check.Equal("Face the search", LawPromptFormat.FriskPrompt("trunk", 0), "unknown kind -> body");
            Check.Equal("Face the search", LawPromptFormat.FriskPrompt("body", -3), "negative contraband -> no suffix");
            Check.Equal("Face the search", LawPromptFormat.FriskPrompt("body", int.MaxValue), "huge count falls back to the base prompt (<= 32)");
            Check.True(LawPromptFormat.FriskPrompt("vehicle", int.MaxValue).Length <= LawPromptFormat.PromptMaxChars, "vehicle huge count <= 32");
            string[] kindsForFit = { "body", "vehicle" };
            int[] counts = { 0, 1, 6, 12, 99, 120, 9999, int.MaxValue };
            for (int k = 0; k < kindsForFit.Length; k++)
            {
                for (int c = 0; c < counts.Length; c++)
                {
                    string prompt = LawPromptFormat.FriskPrompt(kindsForFit[k], counts[c]);
                    Check.True(prompt.Length <= LawPromptFormat.PromptMaxChars, "prompt <= 32 (" + prompt.Length + "): " + prompt);
                    Check.True(("[E] " + prompt).Length <= 36, "pill <= 36: [E] " + prompt);
                }
            }
            Check.True(LawPromptFormat.IsVehicleKind("vehicle"), "IsVehicleKind vehicle");
            Check.False(LawPromptFormat.IsVehicleKind("body"), "IsVehicleKind body");
            Check.False(LawPromptFormat.IsVehicleKind(null), "IsVehicleKind null");
            Check.Equal("1 unit", LawPromptFormat.Units(1), "Units(1) singular");
            Check.Equal("2 units", LawPromptFormat.Units(2), "Units(2) plural");
            Check.Equal("0 units", LawPromptFormat.Units(0), "Units(0)");
            Check.Equal("0 units", LawPromptFormat.Units(-4), "Units negative clamps");

            // alternative keys line
            Check.Equal("[E] Cooperate \u00B7 [R] Run \u00B7 [F] Shove \u00B7 [G] Strike", LawPromptFormat.AltKeysLine, "alt keys line");
            Check.True(LawPromptFormat.AltKeysLine.Length <= LawPromptFormat.RowMaxChars, "alt keys line <= 64");
            Check.True(LawPromptFormat.AltKeysLine.Contains("[E] Cooperate") && LawPromptFormat.AltKeysLine.Contains("[R] Run") && LawPromptFormat.AltKeysLine.Contains("[F] Shove") && LawPromptFormat.AltKeysLine.Contains("[G] Strike"), "alt keys line lists all four keys");
            Check.Equal("Run the checkpoint", LawPromptFormat.RunPrompt, "run prompt");
            Check.Equal("Shove past", LawPromptFormat.ShovePrompt, "shove prompt");

            // frisk outcome lines
            Check.Equal("Frisk: clean \u2014 on your way.", LawPromptFormat.FriskOutcomeLine("passed", 0, 0, 0, "clear"), "passed line");
            Check.Equal("Frisk: 6 units seized \u00B7 fined $120 \u00B7 8h", LawPromptFormat.FriskOutcomeLine("caught", 6, 120, 8, "under_arrest"), "caught line (example)");
            Check.Equal("Frisk: 6 units seized \u00B7 8h", LawPromptFormat.FriskCaughtLine(6, 0, 8), "caught line without fine");
            Check.Equal("Frisk: 6 units seized \u00B7 fined $120", LawPromptFormat.FriskCaughtLine(6, 120, 0), "caught line without jail");
            Check.Equal("Frisk: 6 units seized", LawPromptFormat.FriskCaughtLine(6, 0, 0), "caught line units only");
            Check.Equal("Frisk: 1 unit seized \u00B7 fined $5 \u00B7 8h", LawPromptFormat.FriskCaughtLine(1, 5, 8), "caught line singular unit");
            Check.Equal("Frisk: 0 units seized", LawPromptFormat.FriskCaughtLine(-2, -1, -1), "caught line negative inputs clamp");
            Check.Equal("You ran \u2014 WANTED.", LawPromptFormat.FriskOutcomeLine("resisted_wanted", 0, 0, 0, "wanted"), "resisted line");
            Check.Equal("You ran \u2014 WANTED DEAD OR ALIVE.", LawPromptFormat.FriskOutcomeLine("resisted_wanted", 0, 0, 0, "wanted_dead_or_alive"), "resisted lethal line");
            Check.Equal("You ran \u2014 WANTED.", LawPromptFormat.FriskOutcomeLine("resisted_wanted", 0, 0, 0, "under_arrest"), "resisted non-WDoA state -> WANTED line");
            Check.Equal("", LawPromptFormat.FriskOutcomeLine("", 0, 0, 0, ""), "unknown outcome -> empty");
            Check.Equal("", LawPromptFormat.FriskOutcomeLine(null, 0, 0, 0, null), "null outcome -> empty");
            Check.True(LawPromptFormat.FriskOutcomeLine("caught", int.MaxValue, int.MaxValue, int.MaxValue, "under_arrest").Length <= LawPromptFormat.RowMaxChars, "huge caught line <= 64");
            Check.Equal(64, LawPromptFormat.FriskOutcomeLine("caught", int.MaxValue, int.MaxValue, int.MaxValue, "under_arrest").Length, "max int caught line is exactly 64 chars");
            Check.Equal("short", LawPromptFormat.ClipRow("short"), "ClipRow leaves short text");
            string longRow = new string('x', 70);
            Check.Equal(64, LawPromptFormat.ClipRow(longRow).Length, "ClipRow cuts to 64");
            Check.True(LawPromptFormat.ClipRow(longRow).EndsWith("\u2026", StringComparison.Ordinal), "ClipRow ends with ellipsis");
            Check.Equal("", LawPromptFormat.ClipRow(null), "ClipRow null -> empty");

            // assault outcome lines
            Check.Equal("You shoved a trooper \u2014 WANTED.", LawPromptFormat.AssaultOutcomeLine(false, "wanted"), "shove outcome line");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", LawPromptFormat.AssaultOutcomeLine(true, "wanted_dead_or_alive"), "lethal outcome line");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", LawPromptFormat.AssaultOutcomeLine(false, "wanted_dead_or_alive"), "shove while already WDoA -> lethal line");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", LawPromptFormat.AssaultOutcomeLine(true, "wanted"), "lethal flag wins over state");
            Check.True(LawPromptFormat.LethalOutcomeLine.Length <= LawPromptFormat.RowMaxChars, "lethal line <= 64");
            Check.True(LawPromptFormat.ShoveOutcomeLine.Length <= LawPromptFormat.RowMaxChars, "shove line <= 64");
        }

        // ------------------------------------------------------------------ 2. idle / throttle / forced / roll

        private static void CheckpointFlow_Defaults_Clamps_Idle_Throttle_Forced_And_Roll()
        {
            CheckpointFlow flow = new CheckpointFlow();
            Check.Equal(CheckpointFlowState.Idle, flow.State, "starts Idle");
            Check.Equal(1.5f, flow.CheckSeconds, "default CheckSeconds 1.5");
            Check.Equal(90f, flow.DespawnSeconds, "default DespawnSeconds 90");
            Check.Equal(30f, flow.CooldownSeconds, "default CooldownSeconds 30");
            Check.Equal(3f, flow.SearchRange, "default SearchRange 3");
            Check.Equal(60, flow.StreetChancePerMille, "default StreetChancePerMille 60");
            Check.False(flow.HasActive, "no active checkpoint at start");
            Check.Equal(0, flow.CheckCount, "CheckCount 0");
            Check.Equal(0, flow.SpawnedCount, "SpawnedCount 0");
            Check.Equal("", flow.CheckpointId, "CheckpointId empty");
            Check.False(flow.PromptActive || flow.Pursue, "no flags at start");

            // clamps
            flow.CheckSeconds = 0.001f;
            Check.Equal(0.5f, flow.CheckSeconds, "CheckSeconds clamps low to 0.5");
            flow.CheckSeconds = float.NaN;
            Check.Equal(1.5f, flow.CheckSeconds, "CheckSeconds NaN -> 1.5");
            flow.DespawnSeconds = -10f;
            Check.Equal(1f, flow.DespawnSeconds, "DespawnSeconds clamps to 1");
            flow.CooldownSeconds = -3f;
            Check.Equal(0f, flow.CooldownSeconds, "CooldownSeconds clamps to 0");
            flow.SearchRange = 0f;
            Check.Equal(0.5f, flow.SearchRange, "SearchRange clamps to 0.5");
            flow.StreetChancePerMille = -5;
            Check.Equal(0, flow.StreetChancePerMille, "StreetChancePerMille clamps to 0");
            flow.StreetChancePerMille = 5000;
            Check.Equal(1000, flow.StreetChancePerMille, "StreetChancePerMille clamps to 1000");

            // state helpers
            Check.True(CheckpointFlow.IsForcedState("investigating"), "forced: investigating");
            Check.True(CheckpointFlow.IsForcedState("wanted"), "forced: wanted");
            Check.True(CheckpointFlow.IsForcedState("wanted_dead_or_alive"), "forced: wanted_dead_or_alive");
            Check.False(CheckpointFlow.IsForcedState("clear"), "not forced: clear");
            Check.False(CheckpointFlow.IsForcedState("under_arrest"), "not forced: under_arrest");
            Check.False(CheckpointFlow.IsForcedState(""), "not forced: empty");
            Check.False(CheckpointFlow.IsForcedState(null), "not forced: null");
            Check.False(CheckpointFlow.IsForcedState("WANTED"), "not forced: unknown case (Core ids are lower snake)");
            Check.True(CheckpointFlow.IsWantedState("wanted"), "wanted state");
            Check.True(CheckpointFlow.IsWantedState("wanted_dead_or_alive"), "wdo state");
            Check.False(CheckpointFlow.IsWantedState("investigating"), "investigating is not wanted");
            Check.False(CheckpointFlow.IsWantedState("clear"), "clear is not wanted");
            Check.False(CheckpointFlow.IsWantedState(null), "null is not wanted");

            // clear + chance 0: never spawns (throttle counts the checks, no checkpoint)
            CheckpointFlow calm = NewCheckpointFlow(0);
            for (int i = 0; i < 12; i++)
            {
                CheckpointStep s = calm.Tick(0.5f, LawObs("clear"));
                Check.False(s.spawn, "clear + chance 0: no spawn at " + (i + 1) + " half-seconds");
                Check.Equal(CheckpointFlowState.Idle, s.state, "stays Idle");
            }
            Check.Equal(4, calm.CheckCount, "6 s in 0.5 s steps / 1.5 s = 4 checks");
            Check.Equal(0, calm.SpawnedCount, "no checkpoint spawned");
            Check.Equal(0f, calm.CheckAccumulator, "accumulator reset on the last check");

            // no game: stays Idle, checks do not count
            CheckpointFlow noGame = NewCheckpointFlow(1000);
            CheckpointObservation off = LawObs("wanted", false);
            CheckpointStep g = noGame.Tick(5f, off);
            Check.False(g.spawn, "no game: no spawn");
            Check.Equal(CheckpointFlowState.Idle, g.state, "no game: Idle");
            Check.Equal(0, noGame.CheckCount, "no game: no checks counted");

            // NaN / negative / zero dt advances nothing
            CheckpointFlow quiet = NewCheckpointFlow(1000);
            quiet.Tick(float.NaN, LawObs("clear"));
            quiet.Tick(-2f, LawObs("clear"));
            quiet.Tick(0f, LawObs("clear"));
            Check.Equal(0, quiet.CheckCount, "bad dt: no check");
            CheckpointStep late = quiet.Tick(1.4f, LawObs("clear"));
            Check.False(late.spawn, "1.4 s < 1.5 s throttle: no spawn yet");
            CheckpointStep onTime = quiet.Tick(0.1f, LawObs("clear"));
            Check.True(onTime.spawn, "1.5 s: street roll (chance 1000) spawns");
            Check.Equal(CheckpointFlowReason.StreetRoll, onTime.reason, "street roll reason");
            Check.Equal(CheckpointFlowState.Active, onTime.state, "Active");
            Check.Equal("checkpoint_1", onTime.checkpointId, "checkpoint id checkpoint_1");
            Check.Equal("ashford", onTime.cityId, "checkpoint city ashford");
            Check.False(quiet.SpawnForced, "street roll is not forced");

            // forced states: spawn on the very first check, reason Forced, no roll needed
            string[] forcedStates = { "investigating", "wanted", "wanted_dead_or_alive" };
            for (int i = 0; i < forcedStates.Length; i++)
            {
                CheckpointFlow f = NewCheckpointFlow(0);
                CheckpointStep first = f.Tick(1.0f, LawObs(forcedStates[i]));
                Check.False(first.spawn, forcedStates[i] + ": still throttled at 1.0 s");
                CheckpointStep spawn = f.Tick(0.5f, LawObs(forcedStates[i]));
                Check.True(spawn.spawn, forcedStates[i] + ": forced spawn at the first check");
                Check.Equal(CheckpointFlowReason.Forced, spawn.reason, forcedStates[i] + ": reason Forced");
                Check.True(f.SpawnForced, forcedStates[i] + ": SpawnForced true");
                Check.Equal(1, f.SpawnedCount, forcedStates[i] + ": SpawnedCount 1");
                Check.Equal("checkpoint_1", f.CheckpointId, forcedStates[i] + ": id checkpoint_1");
                Check.True(f.HasActive, forcedStates[i] + ": HasActive");
            }

            // jailed: neither forced spawns nor street rolls while jailed
            CheckpointFlow jailed = NewCheckpointFlow(1000);
            CheckpointStep j1 = jailed.Tick(1.5f, LawObs("wanted", jailed: true));
            Check.False(j1.spawn, "jailed + wanted: no spawn");
            Check.Equal(1, jailed.CheckCount, "jailed: the check still counts");
            CheckpointStep j2 = jailed.Tick(1.5f, LawObs("clear", jailed: true));
            Check.False(j2.spawn, "jailed + chance 1000: no spawn");
            Check.Equal(CheckpointFlowState.Idle, jailed.State, "jailed: Idle");

            // once out of jail with a forced state: next check spawns
            CheckpointStep free = jailed.Tick(1.5f, LawObs("investigating", jailed: false));
            Check.True(free.spawn, "out of jail + investigating: spawn");
            Check.Equal(CheckpointFlowReason.Forced, free.reason, "forced after jail");
        }

        // ------------------------------------------------------------------ 3. active lifecycle

        private static void CheckpointFlow_Active_Timer_City_Jail_StateReplace_Cooldown()
        {
            // timeout -> cooldown -> idle -> next spawn after cooldown + a full check
            CheckpointFlow flow = NewCheckpointFlow(1000, 1.5f, 10f, 30f);
            CheckpointObservation obs = LawObs("clear");
            CheckpointStep s1 = flow.Tick(1.5f, obs);
            Check.True(s1.spawn, "spawned");
            Check.Equal(0f, flow.ActiveTime, "ActiveTime 0 on spawn");
            CheckpointStep a1 = flow.Tick(9.9f, obs);
            Check.False(a1.despawn, "9.9 s of 10 s: still Active");
            Check.Equal(CheckpointFlowState.Active, a1.state, "still Active");
            Check.Equal(9.9f, flow.ActiveTime, "ActiveTime 9.9");
            CheckpointStep a2 = flow.Tick(0.1f, obs);
            Check.True(a2.despawn, "10 s: despawn");
            Check.Equal(CheckpointFlowReason.Timeout, a2.reason, "reason Timeout");
            Check.Equal(CheckpointFlowState.Cooldown, a2.state, "Cooldown");
            Check.Equal(30f, flow.CooldownRemaining, "CooldownRemaining 30");
            Check.Equal("", flow.CheckpointId, "id cleared");
            Check.Equal("", flow.ActiveCityId, "city cleared");
            Check.False(flow.HasActive, "HasActive false");
            Check.False(flow.PromptActive || flow.Pursue, "flags cleared on cooldown");

            CheckpointStep c1 = flow.Tick(20f, obs);
            Check.Equal(CheckpointFlowState.Cooldown, c1.state, "20 s into cooldown: still Cooldown");
            Check.False(c1.spawn, "no spawn during cooldown");
            Check.Equal(10f, flow.CooldownRemaining, "CooldownRemaining 10");
            CheckpointStep c2 = flow.Tick(9.5f, obs);
            Check.Equal(CheckpointFlowState.Cooldown, c2.state, "29.5 s: still Cooldown");
            Check.Equal(0.5f, flow.CooldownRemaining, "CooldownRemaining 0.5");
            CheckpointStep c3 = flow.Tick(0.5f, obs);
            Check.Equal(CheckpointFlowState.Idle, c3.state, "30 s: Idle");
            Check.False(c3.spawn, "no spawn on the cooldown-expiry tick");
            Check.Equal(0f, flow.CooldownRemaining, "CooldownRemaining 0");
            Check.Equal(0f, flow.CheckAccumulator, "accumulator restarts after cooldown");

            CheckpointStep n1 = flow.Tick(1.0f, obs);
            Check.Equal(CheckpointFlowState.Idle, n1.state, "1.0 s after cooldown: throttled");
            CheckpointStep n2 = flow.Tick(0.5f, obs);
            Check.True(n2.spawn, "cooldown + checkSeconds: next spawn");
            Check.Equal("checkpoint_2", n2.checkpointId, "second id checkpoint_2");
            Check.Equal(2, flow.SpawnedCount, "SpawnedCount 2");
            Check.Equal(0f, flow.ActiveTime, "ActiveTime reset on the new spawn");

            // city change closes the checkpoint
            CheckpointFlow travel = NewCheckpointFlow(1000);
            Check.True(travel.Tick(1.5f, LawObs("clear", city: "ashford")).spawn, "spawned in ashford");
            CheckpointStep left = travel.Tick(0.1f, LawObs("clear", city: "city_b"));
            Check.True(left.despawn, "city change: despawn");
            Check.Equal(CheckpointFlowReason.LeftCity, left.reason, "reason LeftCity");
            Check.Equal(CheckpointFlowState.Cooldown, left.state, "Cooldown after LeftCity");
            Check.Equal(30f, travel.CooldownRemaining, "CooldownRemaining 30 after LeftCity");
            Check.Equal("", travel.ActiveCityId, "ActiveCityId cleared");

            // jail closes the checkpoint
            CheckpointFlow cuffed = NewCheckpointFlow(1000);
            Check.True(cuffed.Tick(1.5f, LawObs("clear")).spawn, "spawned");
            CheckpointStep jailed = cuffed.Tick(0.1f, LawObs("clear", jailed: true));
            Check.True(jailed.despawn, "jailed while Active: despawn");
            Check.Equal(CheckpointFlowReason.Jailed, jailed.reason, "reason Jailed");
            Check.Equal(CheckpointFlowState.Cooldown, jailed.state, "Cooldown after Jailed");

            // state replaced: despawn + Idle, cooldown dropped
            CheckpointFlow replaced = NewCheckpointFlow(1000);
            Check.True(replaced.Tick(1.5f, LawObs("clear")).spawn, "spawned");
            CheckpointObservation replacedObs = LawObs("clear");
            replacedObs.stateReplaced = true;
            CheckpointStep r1 = replaced.Tick(0.1f, replacedObs);
            Check.True(r1.despawn, "state replaced: despawn");
            Check.Equal(CheckpointFlowReason.StateReplaced, r1.reason, "reason StateReplaced");
            Check.Equal(CheckpointFlowState.Idle, r1.state, "Idle after state replace");
            Check.Equal(0f, replaced.CooldownRemaining, "cooldown dropped");
            Check.Equal("", replaced.CheckpointId, "id cleared");
            Check.Equal(1, replaced.SpawnedCount, "SpawnedCount kept (ids keep increasing)");

            CheckpointObservation replacedIdle = LawObs("clear");
            replacedIdle.stateReplaced = true;
            CheckpointStep r2 = replaced.Tick(0.1f, replacedIdle);
            Check.False(r2.despawn, "state replaced while Idle: nothing to despawn");
            Check.Equal(CheckpointFlowState.Idle, r2.state, "still Idle");
            Check.Equal(1, replaced.CheckCount, "CheckCount kept across the replace (not reset, no new check yet)");

            CheckpointFlow replacedCooldown = NewCheckpointFlow(0);
            replacedCooldown.OnSpawnResult(true);
            CheckpointStep rc = replacedCooldown.Tick(0.1f, replacedIdle);
            Check.Equal(CheckpointFlowState.Idle, rc.state, "state replaced in Idle: Idle");

            // game disappears while Active
            CheckpointFlow lost = NewCheckpointFlow(1000);
            Check.True(lost.Tick(1.5f, LawObs("clear")).spawn, "spawned");
            CheckpointStep gone = lost.Tick(0.1f, LawObs("clear", game: false));
            Check.True(gone.despawn, "game inactive: despawn");
            Check.Equal(CheckpointFlowReason.GameInactive, gone.reason, "reason GameInactive");
            Check.Equal(CheckpointFlowState.Idle, gone.state, "Idle");
            Check.Equal(0f, lost.CooldownRemaining, "no cooldown when the game disappears");

            // spawn failure: Active -> Cooldown straight away; stray OnSpawnResult while Idle ignored
            CheckpointFlow failed = NewCheckpointFlow(1000);
            Check.True(failed.Tick(1.5f, LawObs("clear")).spawn, "spawn admitted");
            failed.OnSpawnResult(true);
            Check.Equal(CheckpointFlowState.Active, failed.State, "OnSpawnResult(true) keeps Active");
            failed.OnSpawnResult(false);
            Check.Equal(CheckpointFlowState.Cooldown, failed.State, "OnSpawnResult(false) -> Cooldown");
            Check.Equal(30f, failed.CooldownRemaining, "full cooldown after a failed spawn");
            Check.Equal("", failed.CheckpointId, "id cleared after a failed spawn");
            failed.OnSpawnResult(false);
            Check.Equal(CheckpointFlowState.Cooldown, failed.State, "stray OnSpawnResult ignored");

            // ResetFlow clears the active checkpoint / timers / cooldown, keeps counters
            CheckpointFlow resetFlow = NewCheckpointFlow(1000);
            resetFlow.Tick(1.5f, LawObs("clear"));
            resetFlow.ResetFlow();
            Check.Equal(CheckpointFlowState.Idle, resetFlow.State, "ResetFlow -> Idle");
            Check.False(resetFlow.HasActive, "ResetFlow clears the checkpoint");
            Check.Equal("", resetFlow.CheckpointId, "ResetFlow clears the id");
            Check.Equal(0f, resetFlow.ActiveTime, "ResetFlow clears ActiveTime");
            Check.Equal(1, resetFlow.SpawnedCount, "ResetFlow keeps SpawnedCount");
        }

        // ------------------------------------------------------------------ 4. prompt / chase flags

        private static void CheckpointFlow_PromptActive_Chase_By_State_And_Distance()
        {
            // wanted: chase when far, prompt (and no chase) within searchRange; boundary 3.0 is in range
            CheckpointFlow wanted = NewCheckpointFlow(0, 1.5f, 90f, 30f, 3f);
            CheckpointStep spawn = wanted.Tick(1.5f, LawObs("wanted", distance: 20f));
            Check.True(spawn.spawn, "wanted spawns (forced)");
            Check.True(spawn.chase, "spawn tick far: chase");
            Check.False(spawn.promptActive, "spawn tick far: no prompt");

            CheckpointStep far = wanted.Tick(0.1f, LawObs("wanted", distance: 20f));
            Check.True(far.chase, "wanted, 20 m: chase");
            Check.False(far.promptActive, "wanted, 20 m: prompt off");
            Check.True(wanted.Pursue && !wanted.PromptActive, "flow flags: Pursue true, PromptActive false");

            CheckpointStep edgeOut = wanted.Tick(0.1f, LawObs("wanted", distance: 3.01f));
            Check.True(edgeOut.chase, "3.01 m: still chasing (just outside range)");
            Check.False(edgeOut.promptActive, "3.01 m: prompt off");

            CheckpointStep edgeIn = wanted.Tick(0.1f, LawObs("wanted", distance: 3f));
            Check.True(edgeIn.promptActive, "3.0 m: prompt on (inclusive)");
            Check.False(edgeIn.chase, "3.0 m: chase stops");
            Check.False(wanted.Pursue && wanted.PromptActive, "flow flags: Pursue false, PromptActive true");

            CheckpointStep close = wanted.Tick(0.1f, LawObs("wanted", distance: 1.2f));
            Check.True(close.promptActive && !close.chase, "1.2 m: prompt on, no chase");

            CheckpointStep missing = wanted.Tick(0.1f, LawObs("wanted", playerPresent: false, distance: 0f));
            Check.False(missing.promptActive, "player missing: prompt off");
            Check.True(missing.chase, "player missing: chase on (wanted)");

            // wanted_dead_or_alive: same chase behaviour
            CheckpointFlow lethal = NewCheckpointFlow(0);
            CheckpointStep l1 = lethal.Tick(1.5f, LawObs("wanted_dead_or_alive", distance: 10f));
            Check.True(l1.spawn && l1.chase && !l1.promptActive, "wdo far: spawn + chase");
            CheckpointStep l2 = lethal.Tick(0.1f, LawObs("wanted_dead_or_alive", distance: 2f));
            Check.True(l2.promptActive && !l2.chase, "wdo near: prompt, no chase");

            // investigating: stands (never chases), prompt only in range
            CheckpointFlow inv = NewCheckpointFlow(0);
            CheckpointStep i1 = inv.Tick(1.5f, LawObs("investigating", distance: 20f));
            Check.True(i1.spawn, "investigating spawns (forced)");
            Check.False(i1.chase, "investigating far: no chase");
            Check.False(i1.promptActive, "investigating far: no prompt");
            CheckpointStep i2 = inv.Tick(0.1f, LawObs("investigating", distance: 2.5f));
            Check.True(i2.promptActive, "investigating near: prompt on");
            Check.False(i2.chase, "investigating near: never chases");

            // clear (street checkpoint): stands, prompt in range only
            CheckpointFlow street = NewCheckpointFlow(1000);
            CheckpointStep c1 = street.Tick(1.5f, LawObs("clear", distance: 20f));
            Check.True(c1.spawn, "street checkpoint spawns on the roll");
            Check.False(c1.chase, "clear far: no chase");
            CheckpointStep c2 = street.Tick(0.1f, LawObs("clear", distance: 1f));
            Check.True(c2.promptActive, "clear near: prompt on");
            Check.False(c2.chase, "clear near: no chase");

            // custom search range
            CheckpointFlow tight = NewCheckpointFlow(0, 1.5f, 90f, 30f, 1.5f);
            tight.Tick(1.5f, LawObs("wanted", distance: 10f));
            Check.True(tight.Tick(0.1f, LawObs("wanted", distance: 2f)).chase, "custom searchRange 1.5: 2 m still chases");
            Check.True(tight.Tick(0.1f, LawObs("wanted", distance: 1.5f)).promptActive, "custom searchRange 1.5: 1.5 m in range");
        }

        // ------------------------------------------------------------------ 5. street roll + FNV

        private static void CheckpointFlow_StreetRoll_Deterministic_And_Fnv1a()
        {
            // FNV-1a 32-bit reference values
            Check.Equal(2166136261u, CheckpointFlow.Fnv1a(""), "FNV-1a offset basis (empty)");
            Check.Equal(2166136261u, CheckpointFlow.Fnv1a(null), "FNV-1a null hashes as empty");
            Check.Equal(0xe40c292cu, CheckpointFlow.Fnv1a("a"), "FNV-1a 'a'");
            Check.Equal(0xbf9cf968u, CheckpointFlow.Fnv1a("foobar"), "FNV-1a 'foobar'");
            Check.Equal(CheckpointFlow.Fnv1a("ashford"), CheckpointFlow.Fnv1a("ashford"), "FNV-1a deterministic");

            // boundaries
            for (int i = 0; i < 200; i++)
            {
                Check.False(CheckpointFlow.StreetRoll("ashford", i, 0), "chance 0 never rolls");
                Check.False(CheckpointFlow.StreetRoll("ashford", i, -10), "negative chance never rolls");
                Check.True(CheckpointFlow.StreetRoll("ashford", i, 1000), "chance 1000 always rolls");
                Check.True(CheckpointFlow.StreetRoll("ashford", i, 1500), "chance > 1000 always rolls");
            }

            // bucket boundary: bucket = hash % 1000; chance = bucket -> false, bucket + 1 -> true
            int index = -1;
            int bucket = -1;
            for (int i = 0; i < 200; i++)
            {
                int b = (int)(CheckpointFlow.Fnv1a("ashford#checkpoint#" + i) % 1000u);
                if (b >= 10 && b <= 990)
                {
                    index = i;
                    bucket = b;
                    break;
                }
            }
            Check.True(index >= 0, "found a mid-range bucket index");
            Check.False(CheckpointFlow.StreetRoll("ashford", index, bucket), "chance == bucket: no hit");
            Check.True(CheckpointFlow.StreetRoll("ashford", index, bucket + 1), "chance == bucket + 1: hit");

            // rate over many checks ~ chancePerMille (60 -> ~6 %), deterministic and city-dependent
            int hits = 0;
            int firstHit = -1;
            for (int i = 1; i <= 5000; i++)
            {
                if (CheckpointFlow.StreetRoll("ashford", i, 60))
                {
                    hits++;
                    if (firstHit < 0) firstHit = i;
                }
            }
            Check.True(hits > 220 && hits < 380, "chance 60 over 5000 checks: ~300 hits, got " + hits);
            int hitsAgain = 0;
            int firstAgain = -1;
            for (int i = 1; i <= 5000; i++)
            {
                if (CheckpointFlow.StreetRoll("ashford", i, 60))
                {
                    hitsAgain++;
                    if (firstAgain < 0) firstAgain = i;
                }
            }
            Check.Equal(hits, hitsAgain, "street roll deterministic");
            Check.Equal(firstHit, firstAgain, "first hit deterministic");
            Check.Equal(CheckpointFlow.StreetRoll("ashford", 77, 60), CheckpointFlow.StreetRoll("ashford", 77, 60), "single roll deterministic");

            int otherCityHits = 0;
            for (int i = 1; i <= 5000; i++)
            {
                if (CheckpointFlow.StreetRoll("city_b", i, 60)) otherCityHits++;
            }
            Check.True(otherCityHits > 220 && otherCityHits < 380, "other city rate similar, got " + otherCityHits);
            bool sequencesDiffer = false;
            for (int i = 1; i <= 200 && !sequencesDiffer; i++)
            {
                if (CheckpointFlow.StreetRoll("ashford", i, 500) != CheckpointFlow.StreetRoll("city_b", i, 500)) sequencesDiffer = true;
            }
            Check.True(sequencesDiffer, "different cities give different roll sequences");

            // null / empty city hashes as "" and still works deterministically
            Check.Equal(CheckpointFlow.StreetRoll("", 5, 500), CheckpointFlow.StreetRoll(null, 5, 500), "null city = empty city");

            // flow-level: street check count feeds the roll (first check index is 1)
            CheckpointFlow flow = NewCheckpointFlow(60);
            int spawnedAt = -1;
            for (int i = 1; i <= 400 && spawnedAt < 0; i++)
            {
                CheckpointStep s = flow.Tick(1.5f, LawObs("clear"));
                if (s.spawn)
                {
                    spawnedAt = i;
                    Check.Equal(CheckpointFlowReason.StreetRoll, s.reason, "flow spawn is a street roll");
                    Check.Equal(i, flow.CheckCount, "CheckCount == check index that spawned");
                }
            }
            Check.True(spawnedAt >= 1 && spawnedAt <= 400, "street roll eventually spawns within 400 checks");
            for (int i = 1; i < spawnedAt; i++)
            {
                Check.False(CheckpointFlow.StreetRoll("ashford", i, 60), "no earlier check index rolled a hit (" + i + ")");
            }
            Check.True(CheckpointFlow.StreetRoll("ashford", spawnedAt, 60), "the spawning index rolled a hit");
        }

        // ------------------------------------------------------------------ 6. nearest spot + radius

        private static void CheckpointFlow_NearestSpotIndex_Radius_Filter()
        {
            List<float> xs = new List<float> { 0f, 10f, 0f };
            List<float> zs = new List<float> { 0f, 0f, 10f };
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(9f, 1f, xs, zs, 14f), "nearest to (9,1) in radius is spot 1");
            Check.Equal(0, CheckpointFlow.NearestSpotIndex(1f, 1f, xs, zs, 14f), "nearest to (1,1) is spot 0");
            Check.Equal(-1, CheckpointFlow.NearestSpotIndex(20f, 20f, xs, zs, 5f), "outside radius: -1");
            Check.Equal(-1, CheckpointFlow.NearestSpotIndex(20f, 20f, xs, zs, 15f), "radius 15: nearest is 22.4 m away -> -1");
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(20f, 20f, xs, zs, 23f), "radius 23: spot 1 and spot 2 tie at 22.4 m -> lowest index 1");
            Check.Equal(0, CheckpointFlow.NearestSpotIndex(0.2f, 0f, xs, zs, 0.5f), "tiny radius still finds spot 0");
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(9f, 1f, xs, zs, 0f), "maxDistance <= 0 means no limit");
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(9f, 1f, xs, zs, -3f), "negative maxDistance means no limit");

            List<float> nanX = new List<float> { float.NaN, 4f, float.PositiveInfinity };
            List<float> nanZ = new List<float> { 0f, 4f, 0f };
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(0f, 0f, nanX, nanZ, 100f), "NaN / Infinity spots skipped");
            Check.Equal(-1, CheckpointFlow.NearestSpotIndex(0f, 0f, new List<float>(), new List<float>(), 10f), "no spots -> -1");
            Check.Equal(-1, CheckpointFlow.NearestSpotIndex(0f, 0f, null, null, 10f), "null spots -> -1");
            Check.Equal(-1, CheckpointFlow.NearestSpotIndex(0f, 0f, new List<float> { float.NaN }, new List<float> { float.NaN }, 10f), "all NaN -> -1");
            Check.Equal(1, CheckpointFlow.NearestSpotIndex(9f, 1f, new List<float> { 0f, 10f, 99f }, zs, 100f), "mismatched list lengths use the shorter count");
        }

        // ------------------------------------------------------------------ 7. real Core: cooperate -> caught / passed

        private static void LawSearch_RealCore_Cooperate_Caught_Passed_Confiscate_Fine_Jail()
        {
            // clean carry -> passed, state clear
            GameManager clean = NewGame();
            SearchInteractable s = NewSearch("SearchClean");
            Check.Equal("Face the search", s.GetPromptText(), "clean prompt");
            Check.Equal(0, s.ContrabandUnits, "clean: 0 contraband units");
            int resolvedCount = 0;
            FriskResult seen = null;
            s.Resolved += r => { resolvedCount++; seen = r; };
            s.Interact();
            Check.Equal("passed", s.LastOutcome, "clean: outcome passed");
            Check.True(s.LastFrisk != null, "LastFrisk recorded");
            Check.True(s.LastResult.success, "LastResult ok");
            Check.Equal("", s.LastError, "no error");
            Check.Equal("clear", s.LastFrisk.newState, "clean: state stays clear");
            Check.Equal(0, s.LastFrisk.confiscatedHotbarUnits + s.LastFrisk.confiscatedTrunkUnits, "clean: nothing confiscated");
            Check.Equal(0, s.LastFrisk.fine, "clean: no fine");
            Check.Equal(0, s.LastFrisk.jailTicks, "clean: no jail");
            Check.Equal("Frisk: clean \u2014 on your way.", s.LastLine, "clean outcome line");
            Check.Equal(s.LastLine, s.StatusLine, "StatusLine shows the last outcome");
            Check.Equal(1, resolvedCount, "Resolved raised once");
            Check.True(ReferenceEquals(s.LastFrisk, seen), "Resolved carries the FriskResult");
            Check.Equal("clear", clean.InvestigationState, "clean game: state clear");
            Check.False(clean.IsJailed, "clean game: not jailed");
            Check.Equal(1, LawLogCount(clean, WorldEventTypes.FriskPassed), "frisk_passed logged");
            Check.Equal(0, LawLogCount(clean, WorldEventTypes.FriskCaught), "no frisk_caught on a clean frisk");
            Check.Equal(0, clean.InvestigationHeat, "clean frisk adds no suspicion");

            // contraband in the hotbar -> caught: confiscation + fine + jail + under_arrest
            GameManager gm = NewGame();
            SearchInteractable hot = NewSearch("SearchHot");
            CoreResult add = gm.AddProductUnits("herb", 1.0f, null, 6);
            Check.True(add.success, "fixture: 6 loose units added to the hotbar");
            Check.Equal(6, gm.BottleCount, "fixture: 6 carried");
            Check.Equal(6, hot.ContrabandUnits, "contraband preview: 6 units");
            Check.Equal("Face the search \u2014 6 units", hot.GetPromptText(), "prompt shows the contraband count");
            int dirtyBefore = gm.State.player.dirtyCash;
            long tickBefore = gm.State.tickIndex;
            Check.Equal(500, dirtyBefore, "fixture: starting dirty cash 500");
            hot.Interact();
            Check.Equal("caught", hot.LastOutcome, "contraband: outcome caught");
            Check.Equal("under_arrest", hot.LastFrisk.newState, "caught: state under_arrest");
            Check.Equal(6, hot.LastFrisk.confiscatedHotbarPackUnits, "caught: 6 hotbar pack units confiscated");
            Check.Equal(6, hot.LastFrisk.confiscatedHotbarUnits, "caught: 6 loose units confiscated");
            Check.Equal(0, hot.LastFrisk.confiscatedTrunkUnits, "caught: no trunk units");
            Check.Equal(100, hot.LastFrisk.fine, "caught: fine = 20 % of 500 = $100");
            Check.Equal(8, hot.LastFrisk.jailTicks, "caught: jail 8 ticks");
            Check.Equal("under_arrest", gm.InvestigationState, "Core state under_arrest");
            Check.True(gm.IsJailed, "Core: player jailed");
            Check.Equal(tickBefore + 8, gm.JailUntilTick, "jail until tick + 8");
            Check.Equal(0, gm.BottleCount, "caught: carried units confiscated");
            Check.Equal(400, gm.State.player.dirtyCash, "caught: fine deducted from dirty cash");
            Check.Equal("Frisk: 6 units seized \u00B7 fined $100 \u00B7 8h", hot.LastLine, "caught outcome line");
            Check.Equal(1, LawLogCount(gm, WorldEventTypes.FriskCaught), "frisk_caught logged");
            Check.Equal("Caught in Ashford: confiscated 6 units, fined $100, jailed 8 ticks.", LawLastLog(gm, WorldEventTypes.FriskCaught), "frisk_caught Core summary");
            Check.Equal("Face the search", hot.GetPromptText(), "after confiscation the prompt shows no count");
            Check.Equal(0, hot.ContrabandUnits, "after confiscation: 0 contraband units");
            Check.True(hot.LastResult.success, "caught is still a successful Core call");

            // a second cooperate while jailed/under_arrest with an empty hotbar -> passed (state kept by Core rules)
            hot.Interact();
            Check.Equal("passed", hot.LastOutcome, "empty hotbar: passed");
            Check.True(hot.LastResult.success, "passed ok");

            // fine cap (friskFineCap 250) and cap-limited dirty cash
            BalanceConfig cfg2 = NewConfig();
            cfg2.startingDirtyCash = 5000;
            cfg2.dirtyCap = 100000;
            GameManager rich = NewGame(cfg2);
            Check.True(rich.AddProductUnits("herb", 1.0f, null, 2).success, "fixture: 2 loose units");
            SearchInteractable fat = NewSearch("SearchFat");
            fat.Interact();
            Check.Equal("caught", fat.LastOutcome, "rich: caught");
            Check.Equal(250, fat.LastFrisk.fine, "fine capped at friskFineCap 250 (20 % of 5000 = 1000)");
            Check.Equal(2, fat.LastFrisk.confiscatedHotbarPackUnits, "rich: 2 pack units confiscated");
            Check.Equal("Frisk: 2 units seized \u00B7 fined $250 \u00B7 8h", fat.LastLine, "rich caught line");
        }

        // ------------------------------------------------------------------ 8. real Core: resist / assault

        private static void LawSearch_RealCore_Resist_Assault_States_Heat_Suspicion()
        {
            // Resist(): ResolveFrisk(true) -> wanted + Heat + 2 suspicion
            GameManager gm = NewGame();
            SearchInteractable s = NewSearch("SearchResist");
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 3).success, "fixture: 3 units carried");
            s.Resist();
            Check.Equal("resisted_wanted", s.LastOutcome, "resist: outcome resisted_wanted");
            Check.Equal("wanted", s.LastFrisk.newState, "resist: state wanted");
            Check.Equal("wanted", gm.InvestigationState, "Core state wanted");
            Check.True(gm.IsWanted, "Core: IsWanted");
            Check.False(gm.IsWantedDeadOrAlive, "Core: not lethal yet");
            Check.Equal(10, s.LastFrisk.heatAdded, "resist: heat + assaultShoveHeat 10");
            Check.Equal(10, CityHeat(gm, "ashford"), "resist: city heat 10");
            Check.Equal(2, gm.InvestigationHeat, "resist: +2 suspicion from the director's ReportSuspicion");
            Check.Equal(3, gm.BottleCount, "resist: nothing confiscated");
            Check.Equal(500, gm.State.player.dirtyCash, "resist: no fine");
            Check.Equal("You ran \u2014 WANTED.", s.LastLine, "resist outcome line");
            Check.True(s.LastResult.success, "resist result ok");
            Check.True(LawLogCount(gm, WorldEventTypes.ResistedArrest) == 1, "resisted_arrest logged");
            Check.True(LawLogCount(gm, WorldEventTypes.WantedEscalated) == 1, "wanted_escalated logged");
            Check.Equal(0, LawLogCount(gm, WorldEventTypes.FriskCaught), "resist does not frisk");
            Check.True(gm.WantedUntilTick > gm.State.tickIndex, "wanted timer set");

            // Resist while wanted_dead_or_alive stays lethal: line + state
            GameManager gm2 = NewGame();
            SearchInteractable s2 = NewSearch("SearchResistLethal");
            Check.True(s2.Assault(true), "lethal assault accepted");
            Check.Equal("wanted_dead_or_alive", gm2.InvestigationState, "lethal assault: WDoA");
            s2.Resist();
            Check.Equal("resisted_wanted", s2.LastOutcome, "resist in WDoA: resisted_wanted");
            Check.Equal("wanted_dead_or_alive", gm2.InvestigationState, "resist in WDoA stays WDoA");
            Check.Equal("You ran \u2014 WANTED DEAD OR ALIVE.", s2.LastLine, "WDoA resist line");
            Check.Equal(2, gm2.InvestigationHeat, "one resist in WDoA: +2 suspicion");

            // Assault(false) = shove: Heat +10, wanted
            GameManager gm3 = NewGame();
            SearchInteractable s3 = NewSearch("SearchShove");
            int assaulted = 0; bool lastLethalArg = true; bool lastAccepted = false;
            s3.Assaulted += (lethal, accepted) => { assaulted++; lastLethalArg = lethal; lastAccepted = accepted; };
            Check.True(s3.Assault(false), "shove accepted");
            Check.Equal("wanted", gm3.InvestigationState, "shove: wanted");
            Check.Equal(10, CityHeat(gm3, "ashford"), "shove: heat +10");
            Check.True(s3.LastAssaultAccepted, "LastAssaultAccepted true");
            Check.False(s3.LastAssaultLethal, "LastAssaultLethal false");
            Check.Equal("You shoved a trooper \u2014 WANTED.", s3.LastLine, "shove outcome line");
            Check.True(s3.LastResult.success, "shove result ok");
            Check.Equal(1, assaulted, "Assaulted raised once");
            Check.False(lastLethalArg, "Assaulted lethal arg false");
            Check.True(lastAccepted, "Assaulted accepted true");
            Check.Equal(1, LawLogCount(gm3, WorldEventTypes.AssaultOfficer), "assault_officer logged");
            Check.Equal(1, LawLogCount(gm3, WorldEventTypes.WantedEscalated), "wanted_escalated logged");
            Check.Equal("Shoved an officer in Ashford \u2014 Heat +10.", LawLastLog(gm3, WorldEventTypes.AssaultOfficer), "assault_officer Core summary (shove)");
            Check.False(gm3.IsJailed, "shove does not jail immediately");
            Check.Equal(0, gm3.InvestigationHeat, "shove does not add suspicion");

            // Assault(false) while already WDoA keeps WDoA and reports the lethal line
            Check.True(s3.Assault(true), "lethal assault accepted (after shove)");
            Check.Equal("wanted_dead_or_alive", gm3.InvestigationState, "lethal assault: WDoA");
            Check.Equal(35, CityHeat(gm3, "ashford"), "shove 10 + lethal 25 heat");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", s3.LastLine, "lethal outcome line");
            Check.True(s3.LastAssaultLethal, "LastAssaultLethal true");
            Check.Equal(2, LawLogCount(gm3, WorldEventTypes.AssaultOfficer), "assault_officer logged twice");
            Check.Equal("Assaulted an officer (lethal) in Ashford \u2014 Heat +25.", LawLastLog(gm3, WorldEventTypes.AssaultOfficer), "assault_officer Core summary (lethal)");
            Check.Equal(1, LawLogCount(gm3, WorldEventTypes.WantedDeadOrAlive), "wanted_dead_or_alive logged by the lethal assault");
            Check.True(s3.Assault(false), "shove while WDoA still accepted");
            Check.Equal("wanted_dead_or_alive", gm3.InvestigationState, "shove does not downgrade WDoA");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", s3.LastLine, "shove while WDoA reports the lethal line");
            Check.Equal(3, LawLogCount(gm3, WorldEventTypes.AssaultOfficer), "assault_officer logged three times");
            Check.Equal("Shoved an officer in Ashford \u2014 Heat +10.", LawLastLog(gm3, WorldEventTypes.AssaultOfficer), "last assault summary is the shove");
            Check.Equal(3, assaulted, "Assaulted raised for every accepted assault");

            // Assault(true) from a fresh clear game: WDoA straight away
            GameManager gm4 = NewGame();
            SearchInteractable s4 = NewSearch("SearchLethal");
            Check.True(s4.Assault(true), "lethal accepted from clear");
            Check.Equal("wanted_dead_or_alive", gm4.InvestigationState, "lethal from clear: WDoA");
            Check.True(gm4.IsWantedDeadOrAlive && gm4.IsWanted, "Core flags WDoA + wanted");
            Check.Equal(25, CityHeat(gm4, "ashford"), "lethal: heat +25");
            Check.Equal("Lethal force authorised \u2014 WANTED DEAD OR ALIVE.", s4.LastLine, "lethal line");
            Check.Equal(1, LawLogCount(gm4, WorldEventTypes.AssaultOfficer), "assault_officer logged");
            Check.Equal(1, LawLogCount(gm4, WorldEventTypes.WantedDeadOrAlive), "wanted_dead_or_alive logged");
            Check.Equal(0, LawLogCount(gm4, WorldEventTypes.WantedEscalated), "no wanted_escalated on a lethal hit");
            Check.Equal("Assaulted an officer (lethal) in Ashford \u2014 Heat +25.", LawLastLog(gm4, WorldEventTypes.AssaultOfficer), "lethal assault summary");
        }

        // ------------------------------------------------------------------ 9. prompt edges / gating / events

        private static void LawSearch_Prompt_Override_Unavailable_Minigame_NoGame_Kind_Events()
        {
            // vehicle kind + override + Configure
            GameManager gm = NewGame();
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 2).success, "fixture: 2 units");
            SearchInteractable v = NewSearch("SearchVehicle", "vehicle", "checkpoint_3");
            Check.Equal("vehicle", v.Kind, "vehicle kind");
            Check.Equal("checkpoint_3", v.CheckpointId, "checkpoint id");
            Check.Equal("Search the vehicle \u2014 2 units", v.GetPromptText(), "vehicle contraband prompt");
            SetField(v, "promptOverride", "Step out \u2014 hands up");
            Check.Equal("Step out \u2014 hands up", v.GetPromptText(), "prompt override wins");
            SetField(v, "promptOverride", "");
            SearchInteractable odd = NewSearch("SearchOdd", "  VEHICLE ");
            Check.Equal("vehicle", odd.Kind, "kind trims + case-insensitive");
            SearchInteractable blank = NewSearch("SearchBlank");
            blank.Configure("", "checkpoint_9");
            Check.Equal("body", blank.Kind, "blank kind -> body (Configure)");
            Check.Equal("checkpoint_9", blank.CheckpointId, "Configure checkpoint id");
            blank.Configure("vehicle", "checkpoint_10", "Freeze");
            Check.Equal("vehicle", blank.Kind, "Configure vehicle");
            Check.Equal("Freeze", blank.GetPromptText(), "Configure override");

            // IsAvailable = false: prompt hidden, all actions are quiet no-ops (no Core call, no events)
            GameManager gm2 = NewGame();
            SearchInteractable s = NewSearch("SearchOff");
            Check.True(gm2.AddProductUnits("herb", 1.0f, null, 4).success, "fixture: 4 units");
            int resolved = 0; int assaulted = 0;
            s.Resolved += r => resolved++;
            s.Assaulted += (l, a) => assaulted++;
            s.IsAvailable = false;
            Check.Equal("", s.GetPromptText(), "unavailable: prompt hidden");
            FriskResult r1 = s.Cooperate();
            Check.True(r1 == null, "unavailable: Cooperate returns null");
            Check.False(s.LastResult.success, "unavailable: LastResult fail");
            Check.Equal("search unavailable", s.LastError, "unavailable: LastError");
            s.Interact();
            Check.True(s.Resist() == null, "unavailable: Resist returns null");
            Check.False(s.Assault(false), "unavailable: Assault false");
            Check.Equal("search unavailable", s.LastError, "unavailable: Assault LastError");
            Check.Equal(0, resolved + assaulted, "unavailable: no events");
            Check.Equal(4, gm2.BottleCount, "unavailable: nothing confiscated");
            Check.Equal("clear", gm2.InvestigationState, "unavailable: state untouched");
            Check.Equal(0, LawLogCount(gm2, WorldEventTypes.FriskPassed) + LawLogCount(gm2, WorldEventTypes.FriskCaught), "unavailable: nothing logged");
            s.IsAvailable = true;
            Check.Equal("Face the search \u2014 4 units", s.GetPromptText(), "available again: prompt returns");

            // minigame active: prompt hidden, all actions no-ops
            Check.True(MinigameDirector.TryBegin("still_pressure"), "fixture: real minigame active");
            Check.Equal("", s.GetPromptText(), "minigame: prompt hidden");
            Check.True(s.Cooperate() == null, "minigame: Cooperate no-op");
            Check.Equal("minigame active", s.LastError, "minigame: LastError");
            Check.False(s.Assault(true), "minigame: Assault no-op");
            Check.Equal("minigame active", s.LastError, "minigame: Assault LastError");
            Check.Equal(4, gm2.BottleCount, "minigame: nothing confiscated");
            Check.Equal("clear", gm2.InvestigationState, "minigame: state untouched");
            MinigameDirector.Cancel();
            Check.Equal("Face the search \u2014 4 units", s.GetPromptText(), "minigame over: prompt returns");

            // cooperating with contraband (4 units): caught, Resolved fired, suspicion reset to arrestSuspicionReset
            s.Cooperate();
            Check.Equal(1, resolved, "Resolved raised on cooperate");
            Check.Equal(0, assaulted, "no Assaulted on cooperate");
            Check.Equal("caught", s.LastOutcome, "cooperate with 4 carried units: caught");
            Check.Equal("under_arrest", gm2.InvestigationState, "caught: under_arrest");
            Check.Equal(10, gm2.InvestigationHeat, "caught: suspicion reset to arrestSuspicionReset 10");

            // no game: prompt "", every action fails, StatusLine ""
            GameManager keep = GameManager.Instance;
            SetInstance(null);
            SearchInteractable idle = NewSearch("SearchNoGame");
            Check.Equal("", idle.GetPromptText(), "no game: prompt empty");
            Check.Equal(0, idle.ContrabandUnits, "no game: contraband 0");
            Check.Equal("", idle.StatusLine, "no game: StatusLine empty");
            Check.True(idle.Cooperate() == null, "no game: Cooperate null");
            Check.False(idle.LastResult.success, "no game: LastResult fail");
            Check.Equal("no active game", idle.LastError, "no game: LastError");
            Check.True(idle.Resist() == null, "no game: Resist null");
            Check.False(idle.Assault(false), "no game: Assault false");
            Check.Equal("no active game", idle.LastError, "no game: Assault LastError");
            SetInstance(keep);

            // StatusLine before any action = the state line for the current investigation state
            GameManager gm3 = NewGame();
            SearchInteractable fresh = NewSearch("SearchFresh");
            Check.Equal("Clear \u2014 nobody is looking", fresh.StatusLine, "StatusLine before any action = state line (clear)");
            fresh.Assault(false);
            Check.Equal("You shoved a trooper \u2014 WANTED.", fresh.StatusLine, "StatusLine = last outcome line");
            Check.Equal("WANTED \u2014 officers chase with tasers", LawPromptFormat.StateLine(gm3.InvestigationState), "Core state wanted matches the state line");
        }

        // ------------------------------------------------------------------ 9b. alt hint line (world label pill, IInteractAltHint)

        private static void LawSearch_AltHintLine_Gated_With_Prompt_And_Rendered_Under_The_Pill()
        {
            GameManager gm = NewGame();
            Check.True(gm.AddProductUnits("herb", 1.0f, null, 2).success, "alt fixture: 2 units");
            SearchInteractable s = NewSearch("SearchAlt");
            Check.True(s is IInteractAltHint, "alt: SearchInteractable implements IInteractAltHint");
            IInteractAltHint hint = (IInteractAltHint)s;
            Check.Equal("[E] Cooperate \u00B7 [R] Run \u00B7 [F] Shove \u00B7 [G] Strike", s.AltHintLine, "alt: AltKeysLine while the prompt is live");
            Check.Equal(LawPromptFormat.AltKeysLine, hint.AltHintLine, "alt: interface property returns the same line");
            Check.True(s.HasAltHint, "alt: HasAltHint true while live");
            Check.Equal("Face the search \u2014 2 units", s.GetPromptText(), "alt: contraband prompt live alongside");
            Check.Equal(48, s.AltHintLine.Length, "alt: line is 48 chars");
            Check.True(WorldLabelFit.Fits(s.AltHintLine, WorldLabelFit.AltHintMaxChars), "alt: line fits the 56-char alt-hint cap");
            Check.Equal(s.AltHintLine, WorldLabelFit.AltHint(s.AltHintLine), "alt: passes WorldLabelFit.AltHint unchanged");

            // promptOverride replaces the pill text only; the [R]/[F]/[G] keys stay live
            SetField(s, "promptOverride", "Step out \u2014 hands up");
            Check.Equal("Step out \u2014 hands up", s.GetPromptText(), "alt: prompt override wins");
            Check.Equal(LawPromptFormat.AltKeysLine, s.AltHintLine, "alt: override keeps the alt-keys line");

            // IsAvailable = false: prompt and alt line empty together (same gate as CheckpointSpawner.PollAlternativeKeys)
            s.IsAvailable = false;
            Check.Equal("", s.GetPromptText(), "alt: unavailable prompt empty");
            Check.Equal("", s.AltHintLine, "alt: unavailable alt line empty");
            Check.False(s.HasAltHint, "alt: HasAltHint false when unavailable");
            Check.Equal("", hint.AltHintLine, "alt: interface empty when unavailable");
            s.IsAvailable = true;
            Check.Equal(LawPromptFormat.AltKeysLine, s.AltHintLine, "alt: available again");

            // minigame active: both empty
            Check.True(MinigameDirector.TryBegin("still_pressure"), "alt fixture: real minigame active");
            Check.Equal("", s.GetPromptText(), "alt: minigame prompt empty");
            Check.Equal("", s.AltHintLine, "alt: minigame alt line empty");
            Check.False(s.HasAltHint, "alt: HasAltHint false during a minigame");
            MinigameDirector.Cancel();
            Check.Equal(LawPromptFormat.AltKeysLine, s.AltHintLine, "alt: minigame over -> line returns");

            // vehicle kind: same keys line
            SearchInteractable v = NewSearch("SearchAltVehicle", "vehicle", "checkpoint_2");
            Check.Equal("Search the vehicle \u2014 2 units", v.GetPromptText(), "alt: vehicle prompt");
            Check.Equal(LawPromptFormat.AltKeysLine, v.AltHintLine, "alt: vehicle kind same alt line");

            // no game: both empty
            GameManager keep = GameManager.Instance;
            SetInstance(null);
            SearchInteractable idle = NewSearch("SearchAltNoGame");
            Check.Equal("", idle.GetPromptText(), "alt: no game prompt empty");
            Check.Equal("", idle.AltHintLine, "alt: no game alt line empty");
            Check.False(idle.HasAltHint, "alt: no game HasAltHint false");
            SetInstance(keep);
            Check.Equal(LawPromptFormat.AltKeysLine, idle.AltHintLine, "alt: game restored -> line returns");

            // source guards: the alt hint is declared by SearchInteractable and rendered by WorldLabelWidget
            string src = ReadSource("Gameplay/Interactables/Hands/SearchInteractable.cs");
            Check.True(src.Contains("IInteractAltHint"), "alt: SearchInteractable declares IInteractAltHint");
            Check.True(src.Contains("LawPromptFormat.AltKeysLine"), "alt: line comes from LawPromptFormat.AltKeysLine");
            string widgetSrc = ReadSource("Gameplay/WorldUI/WorldLabelWidget.cs");
            Check.True(widgetSrc.Contains("as IInteractAltHint"), "alt: WorldLabelWidget reads IInteractAltHint");
            Check.True(widgetSrc.Contains("WorldLabelFit.AltHint("), "alt: WorldLabelWidget fits the alt line");
            Check.True(widgetSrc.Contains("\"AltHint\"") && widgetSrc.Contains("\"AltHintOutline\""), "alt: WorldLabelWidget builds AltHint + AltHintOutline TextMeshes");
            string ifaceSrc = ReadSource("Gameplay/WorldUI/IInteractAltHint.cs");
            Check.True(ifaceSrc.Contains("public interface IInteractAltHint") && ifaceSrc.Contains("string AltHintLine { get; }"), "alt: IInteractAltHint contract");
        }

        // ------------------------------------------------------------------ 10. static guards

        private static void CheckpointFlow_EndActiveEarly_SearchResolved_Cooldown()
        {
            CheckpointFlow flow = NewCheckpointFlow(check: 1.5f, despawn: 90f, cooldown: 30f);
            CheckpointObservation idle = LawObs("clear", distance: 20f);
            Check.False(flow.EndActiveEarly(), "idle: EndActiveEarly is a no-op");
            Check.Equal(CheckpointFlowState.Idle, flow.State, "still Idle");

            CheckpointStep spawnStep = flow.Tick(1.5f, LawObs("investigating", distance: 20f));
            Check.True(spawnStep.spawn, "forced checkpoint spawns");
            Check.Equal(CheckpointFlowState.Active, flow.State, "spawned Active");
            flow.Tick(1f, LawObs("clear", distance: 1f));
            Check.True(flow.PromptActive, "prompt active in range");

            Check.True(flow.EndActiveEarly(), "active: EndActiveEarly ends the checkpoint");
            Check.Equal(CheckpointFlowState.Cooldown, flow.State, "Active -> Cooldown (search resolved)");
            Check.False(flow.HasActive, "HasActive false");
            Check.False(flow.PromptActive || flow.Pursue, "flags cleared");
            Check.Equal(30f, flow.CooldownRemaining, "cooldown restarts at CooldownSeconds");
            Check.Equal("", flow.CheckpointId, "checkpoint id cleared");
            Check.False(flow.EndActiveEarly(), "cooldown: EndActiveEarly is a no-op");

            CheckpointStep step = flow.Tick(0.1f, idle);
            Check.Equal(CheckpointFlowState.Cooldown, step.state, "Tick after EndActiveEarly stays in Cooldown");
            Check.False(step.spawn, "no immediate respawn");
            Check.False(step.despawn, "already despawned");
        }

        private static void LawRuntime_Static_SourceGuards()
        {
            string searchSrc = ReadSource("Gameplay/Interactables/Hands/SearchInteractable.cs");
            string formatSrc = ReadSource("Gameplay/Economy/LawPromptFormat.cs");
            string flowSrc = ReadSource("Gameplay/AI/CheckpointFlow.cs");
            string spawnerSrc = ReadSource("Gameplay/AI/CheckpointSpawner.cs");

            string searchCode = string.Join("\n", Array.FindAll(searchSrc.Split('\n'), l => !l.TrimStart().StartsWith("//")));
            string formatCode = string.Join("\n", Array.FindAll(formatSrc.Split('\n'), l => !l.TrimStart().StartsWith("//")));
            string flowCode = string.Join("\n", Array.FindAll(flowSrc.Split('\n'), l => !l.TrimStart().StartsWith("//")));
            string spawnerCode = string.Join("\n", Array.FindAll(spawnerSrc.Split('\n'), l => !l.TrimStart().StartsWith("//")));

            // SearchInteractable contract
            Check.True(searchSrc.Contains("[DisallowMultipleComponent]") && searchSrc.Contains("[RequireComponent(typeof(BoxCollider))]"), "SearchInteractable attributes");
            Check.True(searchSrc.Contains("SearchInteractable : MonoBehaviour, IInteractable"), "SearchInteractable implements IInteractable");
            Check.True(searchSrc.Contains("public string GetPromptText()") && searchSrc.Contains("public void Interact()"), "GetPromptText + Interact");
            Check.True(searchSrc.Contains("public FriskResult Cooperate()") && searchSrc.Contains("public FriskResult Resist()") && searchSrc.Contains("public bool Assault(bool lethal)"), "Cooperate / Resist / Assault public");
            Check.True(searchSrc.Contains("gm.ResolveFrisk(resisted)"), "cooperate/resist go through GameManager.ResolveFrisk");
            Check.True(searchSrc.Contains("gm.TryAssaultOfficer(lethal)"), "assault goes through GameManager.TryAssaultOfficer");
            Check.True(searchSrc.Contains("gm.ReportSuspicion(bump)"), "resist adds suspicion through GameManager.ReportSuspicion");
            Check.True(searchSrc.Contains("InvestigationRules.ScanContraband(gm.State)"), "contraband preview via read-only InvestigationRules.ScanContraband");
            Check.True(searchSrc.Contains("LawPromptFormat.FriskPrompt(Kind, ContrabandUnits)") && searchSrc.Contains("LawPromptFormat.FriskOutcomeLine(") && searchSrc.Contains("LawPromptFormat.AssaultOutcomeLine(") && searchSrc.Contains("LawPromptFormat.StateLine("), "copy routed through LawPromptFormat");
            Check.True(searchSrc.Contains("if (!IsAvailable || MinigameDirector.IsActive) return \"\"") || searchSrc.Contains("if (!IsAvailable || MinigameDirector.IsActive) return \"\";"), "prompt gated by IsAvailable + MinigameDirector.IsActive");

            // no direct state writes / dice / clocks in any of the four files
            string[] forbidden = { "player.investigationState =", "player.investigationHeat =", "city.heat =", "city.heat +=", "AddHeat", "AddDirtyCash", "AddCleanCash", "jailUntilTick =", "wantedUntilTick =", "RegularRules.RecordSale", "System.Random", "new Random", "Random.", "DateTime", "Guid", "PlayerPrefs", "WorldEventTypes." };
            string[][] codes = { new[] { "SearchInteractable", searchCode }, new[] { "LawPromptFormat", formatCode }, new[] { "CheckpointFlow", flowCode }, new[] { "CheckpointSpawner", spawnerCode } };
            for (int i = 0; i < codes.Length; i++)
            {
                for (int k = 0; k < forbidden.Length; k++)
                {
                    Check.False(codes[i][1].Contains(forbidden[k]), codes[i][0] + " code must not contain '" + forbidden[k] + "'");
                }
            }

            // LawPromptFormat: pure BCL (no UnityEngine, no Core)
            Check.True(formatSrc.StartsWith("using System;\nusing System.Globalization;\n"), "LawPromptFormat uses only System + System.Globalization");
            Check.False(formatCode.Contains("UnityEngine"), "LawPromptFormat code has no UnityEngine");
            Check.False(formatCode.Contains("Underlord.Core"), "LawPromptFormat code has no Core dependency");
            Check.True(formatSrc.Contains("public static string StateLine(") && formatSrc.Contains("public static string FriskPrompt(") && formatSrc.Contains("public static string FriskOutcomeLine(") && formatSrc.Contains("public static string AssaultOutcomeLine(") && formatSrc.Contains("public static string WantedTimerLine("), "LawPromptFormat helpers present");

            // CheckpointFlow: pure, no Unity types
            Check.False(flowCode.Contains("UnityEngine"), "CheckpointFlow has no UnityEngine dependency");
            Check.False(flowCode.Contains("MonoBehaviour"), "CheckpointFlow is not a MonoBehaviour");
            Check.True(flowSrc.Contains("public CheckpointStep Tick(float dt, CheckpointObservation obs)"), "CheckpointFlow.Tick(dt, obs)");
            Check.True(flowSrc.Contains("public void OnSpawnResult(bool ok)") && flowSrc.Contains("public void ResetFlow()"), "OnSpawnResult + ResetFlow");
            Check.True(flowSrc.Contains("Idle = 0") && flowSrc.Contains("Active = 1") && flowSrc.Contains("Cooldown = 2"), "flow states present");
            Check.True(flowSrc.Contains("public static bool StreetRoll(") && flowSrc.Contains("public static bool IsForcedState(") && flowSrc.Contains("public static bool IsWantedState(") && flowSrc.Contains("public static int NearestSpotIndex("), "pure helpers present");

            // CheckpointSpawner: thin runtime root over the flow + SearchInteractable + cop bodies
            Check.True(spawnerSrc.Contains("[DisallowMultipleComponent]") && spawnerSrc.Contains("public sealed class CheckpointSpawner : MonoBehaviour"), "CheckpointSpawner is a disallow-multiple MonoBehaviour");
            Check.True(spawnerCode.Contains("public sealed class CheckpointTrooperBrain : NpcBrain"), "CheckpointTrooperBrain : NpcBrain in the same file");
            Check.True(spawnerSrc.Contains("CharacterAssembler.SpawnCop("), "spawns trooper bodies via CharacterAssembler.SpawnCop");
            Check.True(spawnerSrc.Contains("WorldLabelPresets.Hands(\"checkpoint\")"), "checkpoint label copy from WorldLabelPresets.Hands(\"checkpoint\")");
            Check.True(spawnerSrc.Contains("WorldTitleTag") && spawnerSrc.Contains("WorldLabelDirector.Scan("), "WorldTitleTag + WorldLabelDirector.Scan");
            Check.True(spawnerSrc.Contains("SearchInteractable") && spawnerSrc.Contains("BoxCollider") && spawnerSrc.Contains("NavMeshAgent"), "SearchInteractable + BoxCollider + NavMeshAgent created at runtime");
            Check.True(spawnerSrc.Contains("GameEvents.OnStateReplaced += HandleStateReplaced") && spawnerSrc.Contains("GameEvents.OnStateReplaced -= HandleStateReplaced"), "subscribes/unsubscribes OnStateReplaced");
            Check.True(spawnerSrc.Contains("_search.Resist()") && spawnerSrc.Contains("_search.Assault(false)") && spawnerSrc.Contains("_search.Assault(true)"), "alternative keys call Resist / Assault(false) / Assault(true)");
            Check.True(spawnerSrc.Contains("Input.GetKeyDown(resistKey)") && spawnerSrc.Contains("Input.GetKeyDown(shoveKey)") && spawnerSrc.Contains("Input.GetKeyDown(strikeKey)"), "keys read with Input.GetKeyDown");
            Check.False(spawnerCode.Contains("gm.ResolveFrisk(") || spawnerCode.Contains("gm.TryAssaultOfficer(") || spawnerCode.Contains("gm.ReportSuspicion("), "spawner itself never calls Core frisk/assault/suspicion verbs (SearchInteractable owns them)");
            Check.True(spawnerSrc.Contains("CheckpointFlow _flow") || spawnerSrc.Contains("readonly CheckpointFlow _flow"), "spawner drives the pure CheckpointFlow");
        }
    }
}
