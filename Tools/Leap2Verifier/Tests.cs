using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;

namespace Underlord.Leap2Verifier
{
    /// <summary>Leap 2 verifier tests: pure prompt-format table, the 5 interactables against the REAL Core sources, contract + static scans.</summary>
    public static partial class Tests
    {
        public static readonly string Leap2Dir = "/Users/honzanovak/underlord/game/Assets/_Project/Scripts/Gameplay/Interactables/Leap2";

        public static void Setup()
        {
            ResetStatics();
        }

        public static void Teardown()
        {
            ResetStatics();
        }

        private static void ResetStatics()
        {
            MinigameDirector.IsActive = false;
            Debug.Clear();
            SetInstance(null);
        }

        public static List<KeyValuePair<string, Action>> All()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            // --- Leap2PromptFormat (pure strings)
            l.Add(T("Format_Money_And_MarketPercent_And_Arrow_Table", Format_Money_And_MarketPercent_And_Arrow_Table));
            l.Add(T("Format_MarketLine_Table", Format_MarketLine_Table));
            l.Add(T("Format_Lab_Civic_Strings_Exact", Format_Lab_Civic_Strings_Exact));
            l.Add(T("Format_PillarName_Table", Format_PillarName_Table));
            l.Add(T("Format_Convoy_Dispatch_Eta_NoRoute_Table", Format_Convoy_Dispatch_Eta_NoRoute_Table));
            l.Add(T("Format_Wiretap_Duration_HoursLeft_Table", Format_Wiretap_Duration_HoursLeft_Table));
            l.Add(T("Format_Fill_Templates_And_WholeHours", Format_Fill_Templates_And_WholeHours));
            // --- LabBenchInteractable
            l.Add(T("LabBench_OwnedLab_PromptCost_UpgradeLevels_ToMaxed", LabBench_OwnedLab_PromptCost_UpgradeLevels_ToMaxed));
            l.Add(T("LabBench_NotOwned_NotLab_Unknown_EmptySite", LabBench_NotOwned_NotLab_Unknown_EmptySite));
            l.Add(T("LabBench_NoGame_And_MinigameGuard", LabBench_NoGame_And_MinigameGuard));
            // --- CivicDeskInteractable
            l.Add(T("CivicDesk_Sheriff_PromptBribe_Interact_Cooldown_Friendly", CivicDesk_Sheriff_PromptBribe_Interact_Cooldown_Friendly));
            l.Add(T("CivicDesk_AllPillars_Names_Override_ExplicitCity", CivicDesk_AllPillars_Names_Override_ExplicitCity));
            l.Add(T("CivicDesk_Failures_UnknownCity_Pillar_NoCash_NoGame", CivicDesk_Failures_UnknownCity_Pillar_NoCash_NoGame));
            // --- ConvoyBoardInteractable
            l.Add(T("ConvoyBoard_DefaultPrompt_Dispatch_FromCrate_Snapshot", ConvoyBoard_DefaultPrompt_Dispatch_FromCrate_Snapshot));
            l.Add(T("ConvoyBoard_ExplicitFields_AutoProduct_NoRoute_Units_Errors", ConvoyBoard_ExplicitFields_AutoProduct_NoRoute_Units_Errors));
            l.Add(T("ConvoyBoard_ActiveConvoys_EnRouteOnly_Copies_NoGame_Minigame", ConvoyBoard_ActiveConvoys_EnRouteOnly_Copies_NoGame_Minigame));
            // --- MarketBoardInteractable
            l.Add(T("MarketBoard_Prompt_Refresh_Lines_And_ReadOnly", MarketBoard_Prompt_Refresh_Lines_And_ReadOnly));
            l.Add(T("MarketBoard_ExplicitCity_Unknown_NoGame_Minigame", MarketBoard_ExplicitCity_Unknown_NoGame_Minigame));
            // --- WiretapInteractable
            l.Add(T("Wiretap_Prompt_Place_Active_Expiry_ShortCash_Extend", Wiretap_Prompt_Place_Active_Expiry_ShortCash_Extend));
            l.Add(T("Wiretap_ExplicitCity_DurationVariants_Unknown_NoGame_Minigame", Wiretap_ExplicitCity_DurationVariants_Unknown_NoGame_Minigame));
            l.Add(T("Prompts_CopyTableOverrides_AllFive", Prompts_CopyTableOverrides_AllFive));
            l.AddRange(PhoneEventTests());
            // --- contract + static scans
            l.Add(T("Contract_Attributes_SerializedFields_Defaults", Contract_Attributes_SerializedFields_Defaults));
            l.Add(T("Static_Leap2Sources_NoStateMutation_NoHardcodedCosts_CoreCalls", Static_Leap2Sources_NoStateMutation_NoHardcodedCosts_CoreCalls));
            return l;
        }

        private static KeyValuePair<string, Action> T(string name, Action action)
        {
            return new KeyValuePair<string, Action>(name, action);
        }

        // ------------------------------------------------------------------ fixture

        internal static BalanceConfig NewConfig()
        {
            BalanceConfig cfg = new BalanceConfig();
            cfg.startingCityId = "ashford";
            cfg.startingCleanCash = 200;
            cfg.startingDirtyCash = 500;
            cfg.dirtyCap = 5000;
            return cfg;
        }

        internal static WorldCatalog NewCatalog()
        {
            WorldCatalog c = new WorldCatalog();
            c.cities.Add(new CityData
            {
                id = "ashford",
                displayName = "Ashford",
                sceneName = "City_Ashford",
                unlockLevel = 1,
                neighbors = new List<string> { "redmesa" },
                startingFactionId = "reds",
                businessSites = new List<string> { "ashford_grow", "ashford_spur" }
            });
            c.cities.Add(new CityData
            {
                id = "redmesa",
                displayName = "Red Mesa",
                sceneName = "City_B",
                unlockLevel = 1,
                neighbors = new List<string> { "ashford" },
                startingFactionId = "reds",
                businessSites = new List<string> { "redmesa_bar" }
            });
            c.cities.Add(new CityData
            {
                id = "farcity",
                displayName = "Far City",
                sceneName = "",
                unlockLevel = 1,
                neighbors = new List<string>(),
                startingFactionId = "reds",
                businessSites = new List<string>()
            });
            c.factions.Add(new FactionData { id = "reds", displayName = "The Reds", startingCityId = "ashford" });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_grow", cityId = "ashford", kind = "grow_op", integrityMax = 100 });
            c.sites.Add(new BusinessSiteData { siteId = "ashford_spur", cityId = "ashford", kind = "dive_bar", integrityMax = 100 });
            c.sites.Add(new BusinessSiteData { siteId = "redmesa_bar", cityId = "redmesa", kind = "dive_bar", integrityMax = 100 });
            c.businesses.Add(new BusinessData { id = "grow_op", displayName = "Back-Room Grow", kind = "grow_op", hasLab = true });
            c.businesses.Add(new BusinessData { id = "dive_bar", displayName = "Dive Bar", kind = "dive_bar", hasLab = false });
            c.products.Add(new ProductData { id = "herb", displayName = "Herb", baseCost = 20, baseValue = 30, harvestQuality = true });
            c.products.Add(new ProductData { id = "bourbon", displayName = "Bourbon", baseCost = 10, baseValue = 18 });
            return c;
        }

        internal static GameManager NewGame()
        {
            return NewGame(NewConfig());
        }

        internal static GameManager NewGame(BalanceConfig cfg)
        {
            GameManager gm = new GameManager(cfg, NewCatalog());
            gm.NewGame();
            return gm;
        }

        internal static void SetInstance(GameManager gm)
        {
            PropertyInfo p = typeof(GameManager).GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            if (p == null) throw new Exception("GameManager.Instance property not found");
            p.SetValue(null, gm);
        }

        internal static void Own(GameManager gm, string siteId)
        {
            BusinessState b = gm.State.FindBusiness(siteId, out _);
            if (b == null) throw new Exception("fixture has no site " + siteId);
            b.owner = OwnerIds.Player;
        }

        internal static PillarState Pillar(GameManager gm, string cityId, string pillarId)
        {
            PillarState p = CivicRules.FindPillar(gm.State.FindCity(cityId), pillarId);
            if (p == null) throw new Exception("fixture has no pillar " + cityId + "/" + pillarId);
            return p;
        }

        internal static void SetDemand(GameManager gm, string cityId, string productId, float modifier)
        {
            CityState city = gm.State.FindCity(cityId);
            for (int i = 0; i < city.marketDemand.Count; i++)
            {
                if (city.marketDemand[i] != null && city.marketDemand[i].productId == productId)
                {
                    city.marketDemand[i].modifier = modifier;
                    return;
                }
            }
            throw new Exception("fixture has no demand entry for " + cityId + "/" + productId);
        }

        internal static void SetField(object target, string fieldName, object value)
        {
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null)
                {
                    f.SetValue(target, value);
                    return;
                }
                t = t.BaseType;
            }
            throw new Exception("no field " + fieldName + " on " + target.GetType().Name);
        }

        internal static object GetField(object target, string fieldName)
        {
            Type t = target.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(target);
                t = t.BaseType;
            }
            throw new Exception("no field " + fieldName + " on " + target.GetType().Name);
        }

        internal static string ReadLeap2(string fileName)
        {
            return System.IO.File.ReadAllText(System.IO.Path.Combine(Leap2Dir, fileName));
        }

        internal static string CodeOnly(string source)
        {
            string[] lines = source.Split('\n');
            List<string> kept = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].TrimStart();
                if (trimmed.StartsWith("//")) continue;
                kept.Add(lines[i]);
            }
            return string.Join("\n", kept);
        }
    }
}
