#if UNITY_EDITOR
using System.Collections.Generic;
using Underlord.Core.Minigames;
using UnityEditor;
using UnityEngine;

namespace Underlord.Core.UnityEditorTools
{
    /// <summary>
    /// Creates (or overwrites, idempotently) the real ScriptableObject content assets the game
    /// runs on and wires them into Assets/_Project/Data/GameDatabase.asset.
    ///
    /// Menu: Underlord/Seed Core Data
    /// Batch: Unity -batchmode -executeMethod Underlord.Core.UnityEditorTools.CoreDataSeeder.Seed
    ///
    /// Assets under Assets/_Project/Data/Core/ (238 core assets + GameDatabase.asset = 239):
    ///   BalanceConfig.asset
    ///   Products/{Bourbon,Herb,Chips,Packs,Envelopes,Pods,Tabs,Parts,LegendGreen,Caps,Elixir,Blocks}.asset (12)
    ///   Ingredients/{EnergyDrink,HotSauce,CoughSyrup,PickleJuice,ChiliHoney,SeedClone,BloomTonic,
    ///     BlueLotus,GhostPepper,CopperSulfate,HoneyResin,MushroomCap}.asset                (12)
    ///   Effects/{BigHead,NeonGlow,Hoppy,Flaming,Munchies,Dreamy,Wired}.asset               (7)
    ///   Businesses/{RustySpur,Diner,Store,CarWash,Bar,MotelHQ,Motel,GrowOp,CardRoom,PackShop,
    ///     Protection,VapeKiosk,Club,ChopShop,CapsCellar,ElixirLab,PressRoom}.asset          (17)
    ///   BusinessSites/ (45): Ashford 12 (…+ AshfordChopShop + AshfordShroomCellar,
    ///     AshfordKitchenLab, AshfordPressRoom), Red Mesa 9 (…+ RedMesaChopShop),
    ///     Millport 8 (…+ MillportChopShop), St. Jude / Timberline / Cedar Crest / Caldera /
    ///     New York 3 each (HQ + two scheme fronts)
    ///   Cities/{Ashford,CityB,Millport,StJude,Timberline,CedarCrest,Caldera,NewYork}.asset  (8)
    ///   Factions/{Reds,IronHogs}.asset                                                     (2)
    ///   Underlinks/{Darlene,Ace,Tex,Rosa,Mick,June,Tobias,Lena,Vivian}.asset              (9)
    ///   Traits/{GreenThumb,CoolHand,FoilThumb,HeavyHand,SteadyHands,SilverTongue}.asset    (6)
    ///   Routes/{AshfordToCityB,CityBToAshford}.asset                                      (2)
    ///   MutationRules/{FlamingGhostPepper,MunchiesMushroom,HoppyBlueLotus}.asset           (3)
    ///   Crises/Crisis01..Crisis08.asset                                                   (8)
    ///   PlayableCharacters/ (20 — narrative update: MacTulley, BridieOkane, TessaMaeKeenan,
    ///     RozKavanagh, DesmondOkane, JulesCorrigan, HartWinslow, DashBeaumont, SimoneBeaumont,
    ///     LornaBouchard, EzraColton, NickyTrevino, ConnieDuchamp, MiloFang, WrenHalloran,
    ///     JoeTeller, InesMontoya, SyMcAllister, PriyaRaman, MoBaptiste)
    /// and Assets/_Project/Data/GameDatabase.asset (lists every asset + the dialogue JSON
    /// TextAssets recruit_darlene, buy_the_spur, recruit_rosa and — once the files exist —
    /// recruit_mick / recruit_june / recruit_tobias / recruit_lena / recruit_vivian).
    ///
    /// Rules the content respects (checked at the end of Seed and logged as errors):
    ///   - The Rusty Spur (kind "dive_bar") is the only BusinessData with launderPerDay > 0 and
    ///     the only site of that kind, so LaunderRules / UnderlingProductionRules see exactly one
    ///     laundering front (the Spur) in Ashford. City B's bar uses kind "bar" (no laundering).
    ///   - The HQ sites (kind "motel_hq", isHQ true) carry askPrice 0: CityControlRules finds them
    ///     through BusinessSiteData.isHQ; the city flips to whoever owns the HQ + >= 60% of sites.
    ///   - Ingredient potencies make the dominant effect well defined: hot_sauce (80) is the top
    ///     big_head ingredient, energy_drink (70) the top neon_glow, pickle_juice (60) the top
    ///     hoppy, bloom_tonic (70) the only munchies ingredient, chili_honey (55) the only flaming
    ///     one; cough_syrup (45, hoppy) is a secondary; seed_clone (potency 0, no effect) is the
    ///     grow starter and contributes no value.
    ///   - L2 botanicals: product herb ("Heartland Green", baseValue 24, baseCost 8, maxIngredients
    ///     2, harvestQuality true — its units keep the produced quality, e.g. 0.95 + 0.15 trait =
    ///     1.10); grow_op ("Back-Room Grow", askPrice 220 dirty, launderPerDay 0) with the site
    ///     ashford_grow in Ashford (Ashford has 8 sites after L3: HQ + 7; captureControlPercent 60 -> owned*100 >= 600 -> 5 of 8 owned incl. HQ = HQ + 4 of the other 7).
    ///   - Darlene (recruitable underling) produces 4 units/day of quality 1.0 of product
    ///     "bourbon" (needs the Spur in the assigned city), wage $15, no trait, dialogue tree
    ///     "recruit_darlene". Rosa (recruitable underling) produces 4 units/day of product "herb"
    ///     at base quality 0.95 with trait "green_thumb" (chemistryMod 0.15 -> quality 1.10),
    ///     needs the grow_op site in the assigned city, wage $12, dialogue tree "recruit_rosa".
    /// Re-running overwrites every field of every generated asset with the values below; asset
    /// GUIDs/references stay stable (assets are loaded and updated in place, never recreated).
    /// </summary>
    public static class CoreDataSeeder
    {
        public const string CoreDataRoot = "Assets/_Project/Data/Core";
        public const string DatabasePath = "Assets/_Project/Data/GameDatabase.asset";
        public const string DialogueFolder = "Assets/_Project/Data/Dialogue";
        public const string PourSfxPath = "Assets/_Project/Audio/SFX/SFX_Pour.wav";

        public const string BalanceConfigPath = CoreDataRoot + "/BalanceConfig.asset";
        // System 9 (T-01): the starting car definition (VehicleAsset -> VehicleData).
        public const string SedanVehiclePath = CoreDataRoot + "/Vehicles/Sedan.asset";
        public const string BourbonPath = CoreDataRoot + "/Products/Bourbon.asset";
        public const string HerbPath = CoreDataRoot + "/Products/Herb.asset";
        public const string ChipsPath = CoreDataRoot + "/Products/Chips.asset";
        public const string PacksPath = CoreDataRoot + "/Products/Packs.asset";
        public const string EnvelopesPath = CoreDataRoot + "/Products/Envelopes.asset";
        public const string PodsPath = CoreDataRoot + "/Products/Pods.asset";
        public const string TabsPath = CoreDataRoot + "/Products/Tabs.asset";
        public const string PartsPath = CoreDataRoot + "/Products/Parts.asset";
        public const string LegendGreenPath = CoreDataRoot + "/Products/LegendGreen.asset";
        // Wave A2: tactile production verticals (cellar caps, house elixir, pressed blocks).
        public const string CapsPath = CoreDataRoot + "/Products/Caps.asset";
        public const string ElixirPath = CoreDataRoot + "/Products/Elixir.asset";
        public const string BlocksPath = CoreDataRoot + "/Products/Blocks.asset";

        public const string EnergyDrinkPath = CoreDataRoot + "/Ingredients/EnergyDrink.asset";
        public const string HotSaucePath = CoreDataRoot + "/Ingredients/HotSauce.asset";
        public const string CoughSyrupPath = CoreDataRoot + "/Ingredients/CoughSyrup.asset";
        public const string PickleJuicePath = CoreDataRoot + "/Ingredients/PickleJuice.asset";
        public const string ChiliHoneyPath = CoreDataRoot + "/Ingredients/ChiliHoney.asset";
        public const string SeedClonePath = CoreDataRoot + "/Ingredients/SeedClone.asset";
        public const string BloomTonicPath = CoreDataRoot + "/Ingredients/BloomTonic.asset";
        public const string BlueLotusPath = CoreDataRoot + "/Ingredients/BlueLotus.asset";
        public const string GhostPepperPath = CoreDataRoot + "/Ingredients/GhostPepper.asset";
        public const string CopperSulfatePath = CoreDataRoot + "/Ingredients/CopperSulfate.asset";
        public const string HoneyResinPath = CoreDataRoot + "/Ingredients/HoneyResin.asset";
        public const string MushroomCapPath = CoreDataRoot + "/Ingredients/MushroomCap.asset";
        // Wave B: everyday mix ingredients (soda, donuts, flu medicine, gasoline).
        public const string SodaPath = CoreDataRoot + "/Ingredients/Soda.asset";
        public const string DonutsPath = CoreDataRoot + "/Ingredients/Donuts.asset";
        public const string FluMedicinePath = CoreDataRoot + "/Ingredients/FluMedicine.asset";
        public const string GasolinePath = CoreDataRoot + "/Ingredients/Gasoline.asset";

        public const string BigHeadPath = CoreDataRoot + "/Effects/BigHead.asset";
        public const string NeonGlowPath = CoreDataRoot + "/Effects/NeonGlow.asset";
        public const string HoppyPath = CoreDataRoot + "/Effects/Hoppy.asset";
        public const string FlamingPath = CoreDataRoot + "/Effects/Flaming.asset";
        public const string MunchiesPath = CoreDataRoot + "/Effects/Munchies.asset";
        public const string DreamyPath = CoreDataRoot + "/Effects/Dreamy.asset";
        public const string WiredPath = CoreDataRoot + "/Effects/Wired.asset";

        public const string RustySpurPath = CoreDataRoot + "/Businesses/RustySpur.asset";
        public const string DinerPath = CoreDataRoot + "/Businesses/Diner.asset";
        public const string StorePath = CoreDataRoot + "/Businesses/Store.asset";
        public const string CarWashPath = CoreDataRoot + "/Businesses/CarWash.asset";
        public const string BarPath = CoreDataRoot + "/Businesses/Bar.asset";
        public const string MotelHQPath = CoreDataRoot + "/Businesses/MotelHQ.asset";
        public const string MotelPath = CoreDataRoot + "/Businesses/Motel.asset";
        public const string GrowOpPath = CoreDataRoot + "/Businesses/GrowOp.asset";
        public const string CardRoomPath = CoreDataRoot + "/Businesses/CardRoom.asset";
        public const string PackShopPath = CoreDataRoot + "/Businesses/PackShop.asset";
        public const string ProtectionPath = CoreDataRoot + "/Businesses/Protection.asset";
        public const string VapeKioskPath = CoreDataRoot + "/Businesses/VapeKiosk.asset";
        public const string ClubPath = CoreDataRoot + "/Businesses/Club.asset";
        public const string ChopShopPath = CoreDataRoot + "/Businesses/ChopShop.asset";
        public const string CapsCellarPath = CoreDataRoot + "/Businesses/CapsCellar.asset";
        public const string ElixirLabPath = CoreDataRoot + "/Businesses/ElixirLab.asset";
        public const string PressRoomPath = CoreDataRoot + "/Businesses/PressRoom.asset";

        public const string AshfordMotelHQPath = CoreDataRoot + "/BusinessSites/AshfordMotelHQ.asset";
        public const string AshfordSpurPath = CoreDataRoot + "/BusinessSites/AshfordSpur.asset";
        public const string AshfordDinerPath = CoreDataRoot + "/BusinessSites/AshfordDiner.asset";
        public const string AshfordHardwarePath = CoreDataRoot + "/BusinessSites/AshfordHardware.asset";
        public const string AshfordCarWashPath = CoreDataRoot + "/BusinessSites/AshfordCarWash.asset";
        public const string AshfordGrowPath = CoreDataRoot + "/BusinessSites/AshfordGrow.asset";
        public const string AshfordVapeKioskPath = CoreDataRoot + "/BusinessSites/AshfordVapeKiosk.asset";
        public const string AshfordPackShopPath = CoreDataRoot + "/BusinessSites/AshfordPackShop.asset";
        public const string CityBHQPath = CoreDataRoot + "/BusinessSites/CityBHQ.asset";
        public const string CityBBarPath = CoreDataRoot + "/BusinessSites/CityBBar.asset";
        public const string CityBStorePath = CoreDataRoot + "/BusinessSites/CityBStore.asset";
        public const string CityBMotelPath = CoreDataRoot + "/BusinessSites/CityBMotel.asset";
        public const string RedMesaCardRoomPath = CoreDataRoot + "/BusinessSites/RedMesaCardRoom.asset";
        public const string RedMesaClubPath = CoreDataRoot + "/BusinessSites/RedMesaClub.asset";
        public const string RedMesaProtectionPath = CoreDataRoot + "/BusinessSites/RedMesaProtection.asset";
        public const string RedMesaVapeKioskPath = CoreDataRoot + "/BusinessSites/RedMesaVapeKiosk.asset";
        public const string MillportHQPath = CoreDataRoot + "/BusinessSites/MillportHQ.asset";
        public const string MillportBarPath = CoreDataRoot + "/BusinessSites/MillportBar.asset";
        public const string MillportStorePath = CoreDataRoot + "/BusinessSites/MillportStore.asset";
        public const string MillportMotelPath = CoreDataRoot + "/BusinessSites/MillportMotel.asset";
        public const string MillportCardRoomPath = CoreDataRoot + "/BusinessSites/MillportCardRoom.asset";
        public const string MillportPackShopPath = CoreDataRoot + "/BusinessSites/MillportPackShop.asset";
        public const string MillportProtectionPath = CoreDataRoot + "/BusinessSites/MillportProtection.asset";
        public const string StJudeHQPath = CoreDataRoot + "/BusinessSites/StJudeHQ.asset";
        public const string StJudeProtectionPath = CoreDataRoot + "/BusinessSites/StJudeProtection.asset";
        public const string StJudeClubPath = CoreDataRoot + "/BusinessSites/StJudeClub.asset";
        public const string TimberlineHQPath = CoreDataRoot + "/BusinessSites/TimberlineHQ.asset";
        public const string TimberlinePackShopPath = CoreDataRoot + "/BusinessSites/TimberlinePackShop.asset";
        public const string TimberlineVapeKioskPath = CoreDataRoot + "/BusinessSites/TimberlineVapeKiosk.asset";
        public const string CedarCrestHQPath = CoreDataRoot + "/BusinessSites/CedarCrestHQ.asset";
        public const string CedarCrestClubPath = CoreDataRoot + "/BusinessSites/CedarCrestClub.asset";
        public const string CedarCrestCardRoomPath = CoreDataRoot + "/BusinessSites/CedarCrestCardRoom.asset";
        public const string CalderaHQPath = CoreDataRoot + "/BusinessSites/CalderaHQ.asset";
        public const string CalderaProtectionPath = CoreDataRoot + "/BusinessSites/CalderaProtection.asset";
        public const string CalderaCardRoomPath = CoreDataRoot + "/BusinessSites/CalderaCardRoom.asset";
        public const string NewYorkHQPath = CoreDataRoot + "/BusinessSites/NewYorkHQ.asset";
        public const string NewYorkClubPath = CoreDataRoot + "/BusinessSites/NewYorkClub.asset";
        public const string NewYorkPackShopPath = CoreDataRoot + "/BusinessSites/NewYorkPackShop.asset";
        public const string AshfordChopShopPath = CoreDataRoot + "/BusinessSites/AshfordChopShop.asset";
        public const string AshfordShroomCellarPath = CoreDataRoot + "/BusinessSites/AshfordShroomCellar.asset";
        public const string AshfordKitchenLabPath = CoreDataRoot + "/BusinessSites/AshfordKitchenLab.asset";
        public const string AshfordPressRoomPath = CoreDataRoot + "/BusinessSites/AshfordPressRoom.asset";
        public const string RedMesaChopShopPath = CoreDataRoot + "/BusinessSites/RedMesaChopShop.asset";
        public const string MillportChopShopPath = CoreDataRoot + "/BusinessSites/MillportChopShop.asset";
        public const string NewYorkProtectionPath = CoreDataRoot + "/BusinessSites/NewYorkProtection.asset";

        public const string AshfordCityPath = CoreDataRoot + "/Cities/Ashford.asset";
        public const string CityBCityPath = CoreDataRoot + "/Cities/CityB.asset";
        public const string MillportCityPath = CoreDataRoot + "/Cities/Millport.asset";
        public const string StJudeCityPath = CoreDataRoot + "/Cities/StJude.asset";
        public const string TimberlineCityPath = CoreDataRoot + "/Cities/Timberline.asset";
        public const string CedarCrestCityPath = CoreDataRoot + "/Cities/CedarCrest.asset";
        public const string CalderaCityPath = CoreDataRoot + "/Cities/Caldera.asset";
        public const string NewYorkCityPath = CoreDataRoot + "/Cities/NewYork.asset";

        public const string RedsFactionPath = CoreDataRoot + "/Factions/Reds.asset";
        public const string IronHogsFactionPath = CoreDataRoot + "/Factions/IronHogs.asset";

        public const string DarleneUnderlinkPath = CoreDataRoot + "/Underlinks/Darlene.asset";
        public const string AceUnderlinkPath = CoreDataRoot + "/Underlinks/Ace.asset";
        public const string TexUnderlinkPath = CoreDataRoot + "/Underlinks/Tex.asset";
        public const string RosaUnderlinkPath = CoreDataRoot + "/Underlinks/Rosa.asset";
        public const string GreenThumbTraitPath = CoreDataRoot + "/Traits/GreenThumb.asset";
        public const string MickUnderlinkPath = CoreDataRoot + "/Underlinks/Mick.asset";
        public const string JuneUnderlinkPath = CoreDataRoot + "/Underlinks/June.asset";
        public const string TobiasUnderlinkPath = CoreDataRoot + "/Underlinks/Tobias.asset";
        public const string LenaUnderlinkPath = CoreDataRoot + "/Underlinks/Lena.asset";
        public const string VivianUnderlinkPath = CoreDataRoot + "/Underlinks/Vivian.asset";
        public const string CoolHandTraitPath = CoreDataRoot + "/Traits/CoolHand.asset";
        public const string FoilThumbTraitPath = CoreDataRoot + "/Traits/FoilThumb.asset";
        public const string HeavyHandTraitPath = CoreDataRoot + "/Traits/HeavyHand.asset";
        public const string SteadyHandsTraitPath = CoreDataRoot + "/Traits/SteadyHands.asset";
        public const string SilverTongueTraitPath = CoreDataRoot + "/Traits/SilverTongue.asset";

        public const string AshfordToCityBRoutePath = CoreDataRoot + "/Routes/AshfordToCityB.asset";
        public const string CityBToAshfordRoutePath = CoreDataRoot + "/Routes/CityBToAshford.asset";
        public const string FlamingGhostMutationPath = CoreDataRoot + "/MutationRules/FlamingGhostPepper.asset";
        public const string MunchiesMushroomMutationPath = CoreDataRoot + "/MutationRules/MunchiesMushroom.asset";
        public const string HoppyBlueLotusMutationPath = CoreDataRoot + "/MutationRules/HoppyBlueLotus.asset";
        public const string Crisis01Path = CoreDataRoot + "/Crises/Crisis01.asset";
        public const string Crisis02Path = CoreDataRoot + "/Crises/Crisis02.asset";
        public const string Crisis03Path = CoreDataRoot + "/Crises/Crisis03.asset";
        public const string Crisis04Path = CoreDataRoot + "/Crises/Crisis04.asset";
        public const string Crisis05Path = CoreDataRoot + "/Crises/Crisis05.asset";
        public const string Crisis06Path = CoreDataRoot + "/Crises/Crisis06.asset";
        public const string Crisis07Path = CoreDataRoot + "/Crises/Crisis07.asset";
        public const string Crisis08Path = CoreDataRoot + "/Crises/Crisis08.asset";

        // Site kinds (BusinessData.kind == BusinessSiteData.kind).
        public const string KindDiveBar = "dive_bar";
        public const string KindDiner = "diner";
        public const string KindStore = "store";
        public const string KindCarWash = "carwash";
        public const string KindBar = "bar";
        public const string KindMotelHQ = "motel_hq";
        public const string KindMotel = "motel";
        public const string KindGrowOp = "grow_op";
        public const string KindCardRoom = "card_room";
        public const string KindPackShop = "pack_shop";
        public const string KindProtection = "protection";
        public const string KindVapeKiosk = "vape_kiosk";
        public const string KindClub = "club";
        public const string KindChopShop = "chop_shop";
        public const string KindCapsCellar = "caps_cellar";
        public const string KindElixirLab = "elixir_lab";
        public const string KindPressRoom = "press_room";

        [MenuItem("Underlord/Seed Core Data", false, 130)]
        public static void Seed()
        {
            int errors = 0;

            // ------------------------------------------------------------------ effects
            EffectAsset bigHead = LoadOrCreate<EffectAsset>(BigHeadPath);
            bigHead.id = "big_head";
            bigHead.displayName = "Big Head";
            bigHead.durationSec = 12f;
            bigHead.headScale = 1.6f;
            bigHead.glowEmission = 0f;
            bigHead.hopHeight = 0f;
            EditorUtility.SetDirty(bigHead);

            EffectAsset neonGlow = LoadOrCreate<EffectAsset>(NeonGlowPath);
            neonGlow.id = "neon_glow";
            neonGlow.displayName = "Neon Glow";
            neonGlow.durationSec = 15f;
            neonGlow.headScale = 1f;
            neonGlow.glowEmission = 1.8f;
            neonGlow.hopHeight = 0f;
            EditorUtility.SetDirty(neonGlow);

            EffectAsset hoppy = LoadOrCreate<EffectAsset>(HoppyPath);
            hoppy.id = "hoppy";
            hoppy.displayName = "Hoppy";
            hoppy.durationSec = 10f;
            hoppy.headScale = 1f;
            hoppy.glowEmission = 0f;
            hoppy.hopHeight = 0.6f;
            EditorUtility.SetDirty(hoppy);

            // L2 botanicals line: Flaming (amber glow) and Munchies (the case of the munchies).
            EffectAsset flaming = LoadOrCreate<EffectAsset>(FlamingPath);
            flaming.id = "flaming";
            flaming.displayName = "Flaming";
            flaming.durationSec = 20f;
            flaming.headScale = 1f;
            flaming.glowEmission = 2f;
            flaming.hopHeight = 0f;
            EditorUtility.SetDirty(flaming);

            EffectAsset munchies = LoadOrCreate<EffectAsset>(MunchiesPath);
            munchies.id = "munchies";
            munchies.displayName = "Munchies";
            munchies.durationSec = 18f;
            munchies.headScale = 1f;
            munchies.glowEmission = 0f;
            munchies.hopHeight = 0.18f;
            EditorUtility.SetDirty(munchies);

            // L6 mutation chemistry: the two mutated effects (dreamy / wired).
            EffectAsset dreamy = LoadOrCreate<EffectAsset>(DreamyPath);
            dreamy.id = "dreamy";
            dreamy.displayName = "Dreamy";
            dreamy.durationSec = 25f;
            dreamy.headScale = 1f;
            dreamy.glowEmission = 0.8f;
            dreamy.hopHeight = 0.1f;
            EditorUtility.SetDirty(dreamy);

            EffectAsset wired = LoadOrCreate<EffectAsset>(WiredPath);
            wired.id = "wired";
            wired.displayName = "Wired";
            wired.durationSec = 22f;
            wired.headScale = 1f;
            wired.glowEmission = 2.2f;
            wired.hopHeight = 0.4f;
            EditorUtility.SetDirty(wired);

            // ------------------------------------------------------------------ product
            ProductAsset bourbon = LoadOrCreate<ProductAsset>(BourbonPath);
            bourbon.id = "bourbon";
            bourbon.displayName = "Small-batch bourbon";
            bourbon.baseCost = 10;
            bourbon.baseValue = 18;
            bourbon.maxIngredients = 3;
            bourbon.scheme = MoneyScheme.Alcohol;
            EditorUtility.SetDirty(bourbon);

            // L2 botanicals: harvest-quality product (units keep the produced quality, e.g. 1.10).
            ProductAsset herb = LoadOrCreate<ProductAsset>(HerbPath);
            herb.id = "herb";
            herb.displayName = "Heartland Green";
            herb.baseCost = 8;
            herb.baseValue = 24;
            herb.maxIngredients = 2;
            herb.harvestQuality = true;
            herb.lineId = "bud";
            herb.scheme = MoneyScheme.Bud;
            EditorUtility.SetDirty(herb);

            // L3/L4: one harvest-quality product per remaining scheme (sold as units like herb).
            ProductAsset chips = LoadOrCreate<ProductAsset>(ChipsPath);
            chips.id = "chips";
            chips.displayName = "House Chips";
            chips.baseCost = 8;
            chips.baseValue = 32;
            chips.maxIngredients = 2;
            chips.harvestQuality = true;
            chips.scheme = MoneyScheme.Gambling;
            EditorUtility.SetDirty(chips);

            ProductAsset packs = LoadOrCreate<ProductAsset>(PacksPath);
            packs.id = "packs";
            packs.displayName = "Sealed Packs";
            packs.baseCost = 8;
            packs.baseValue = 28;
            packs.maxIngredients = 2;
            packs.harvestQuality = true;
            packs.scheme = MoneyScheme.PackOpening;
            EditorUtility.SetDirty(packs);

            ProductAsset envelopes = LoadOrCreate<ProductAsset>(EnvelopesPath);
            envelopes.id = "envelopes";
            envelopes.displayName = "Protection Envelopes";
            envelopes.baseCost = 8;
            envelopes.baseValue = 34;
            envelopes.maxIngredients = 2;
            envelopes.harvestQuality = true;
            envelopes.scheme = MoneyScheme.Protection;
            EditorUtility.SetDirty(envelopes);

            ProductAsset pods = LoadOrCreate<ProductAsset>(PodsPath);
            pods.id = "pods";
            pods.displayName = "House Pods";
            pods.baseCost = 8;
            pods.baseValue = 26;
            pods.maxIngredients = 2;
            pods.harvestQuality = true;
            pods.scheme = MoneyScheme.Vape;
            EditorUtility.SetDirty(pods);

            ProductAsset tabs = LoadOrCreate<ProductAsset>(TabsPath);
            tabs.id = "tabs";
            tabs.displayName = "VIP Lounge Tabs";
            tabs.baseCost = 8;
            tabs.baseValue = 40;
            tabs.maxIngredients = 2;
            tabs.harvestQuality = true;
            tabs.scheme = MoneyScheme.Brothel;
            EditorUtility.SetDirty(tabs);

            // L5: the Contraband vertical's product (chop shop).
            ProductAsset parts = LoadOrCreate<ProductAsset>(PartsPath);
            parts.id = "parts";
            parts.displayName = "Hot Parts";
            parts.baseCost = 8;
            parts.baseValue = 46;
            parts.maxIngredients = 2;
            parts.harvestQuality = true;
            parts.scheme = MoneyScheme.Contraband;
            EditorUtility.SetDirty(parts);

            // L6: the Legend line - legendCapable accepts quality up to maxLegendQuality (1.5);
            // a batch >= legendThreshold (1.25) is a Legend batch (+25% value).
            ProductAsset legendGreen = LoadOrCreate<ProductAsset>(LegendGreenPath);
            legendGreen.id = "legend_green";
            legendGreen.displayName = "Legend Green";
            legendGreen.baseCost = 20;
            legendGreen.baseValue = 140;
            legendGreen.maxIngredients = 4;
            legendGreen.harvestQuality = true;
            legendGreen.legendCapable = true;
            EditorUtility.SetDirty(legendGreen);

            // Wave A2: the three new tactile-production products (harvest quality; lineId maps them
            // to their vertical — bud uses the existing herb product).
            ProductAsset caps = LoadOrCreate<ProductAsset>(CapsPath);
            caps.id = "caps";
            caps.displayName = "Cellar Caps";
            caps.baseCost = 10;
            caps.baseValue = 34;
            caps.maxIngredients = 2;
            caps.harvestQuality = true;
            caps.lineId = "shroom";
            caps.scheme = MoneyScheme.Bud;
            EditorUtility.SetDirty(caps);

            ProductAsset elixir = LoadOrCreate<ProductAsset>(ElixirPath);
            elixir.id = "elixir";
            elixir.displayName = "House Elixir";
            elixir.baseCost = 14;
            elixir.baseValue = 52;
            elixir.maxIngredients = 2;
            elixir.harvestQuality = true;
            elixir.lineId = "elixir";
            elixir.scheme = MoneyScheme.Bud;
            EditorUtility.SetDirty(elixir);

            ProductAsset blocks = LoadOrCreate<ProductAsset>(BlocksPath);
            blocks.id = "blocks";
            blocks.displayName = "Pressed Blocks";
            blocks.baseCost = 16;
            blocks.baseValue = 60;
            blocks.maxIngredients = 3;
            blocks.harvestQuality = true;
            blocks.lineId = "block";
            blocks.scheme = MoneyScheme.Contraband;
            EditorUtility.SetDirty(blocks);

            // ------------------------------------------------------------------ ingredients
            // Potencies: hot_sauce 80 (top big_head) > energy_drink 70 (top neon_glow) =
            // bloom_tonic 70 (only munchies) > pickle_juice 60 (top hoppy) > chili_honey 55 (only
            // flaming) > cough_syrup 45 (hoppy); seed_clone 0 has no effect (grow starter).
            AudioClip pourSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(PourSfxPath);
            IngredientAsset energyDrink = LoadOrCreate<IngredientAsset>(EnergyDrinkPath);
            SetIngredient(energyDrink, "energy_drink", "Energy Drink", 3, 4, 70, "neon_glow", "#B6FF3B", pourSfx);

            IngredientAsset hotSauce = LoadOrCreate<IngredientAsset>(HotSaucePath);
            SetIngredient(hotSauce, "hot_sauce", "Hot Sauce", 4, 5, 80, "big_head", "#E03A1E", pourSfx);

            IngredientAsset coughSyrup = LoadOrCreate<IngredientAsset>(CoughSyrupPath);
            SetIngredient(coughSyrup, "cough_syrup", "Cough Syrup", 5, 6, 45, "hoppy", "#B03BE0", pourSfx);

            IngredientAsset pickleJuice = LoadOrCreate<IngredientAsset>(PickleJuicePath);
            SetIngredient(pickleJuice, "pickle_juice", "Pickle Juice", 3, 3, 60, "hoppy", "#9DB23C", pourSfx);

            // L2: chili_honey becomes the bourbon-line Flaming mix-in (valueAdd 5, effect flaming).
            IngredientAsset chiliHoney = LoadOrCreate<IngredientAsset>(ChiliHoneyPath);
            SetIngredient(chiliHoney, "chili_honey", "Chili Honey", 6, 5, 55, "flaming", "#E8A02B", pourSfx);

            // L2 botanicals line: clone cuttings (grow starter, no value/effect) + bloom tonic.
            IngredientAsset seedClone = LoadOrCreate<IngredientAsset>(SeedClonePath);
            SetIngredient(seedClone, "seed_clone", "Clone Cuttings", 6, 0, 0, "", "#5E8C3A", pourSfx);

            IngredientAsset bloomTonic = LoadOrCreate<IngredientAsset>(BloomTonicPath);
            SetIngredient(bloomTonic, "bloom_tonic", "Bloom Tonic", 7, 5, 70, "munchies", "#C86BFF", pourSfx);

            // L6 mutation chemistry seeds: five ingredients (potencies stay below the top-potency
            // ingredient of each base effect) that trigger the three MutationRuleData assets.
            IngredientAsset blueLotus = LoadOrCreate<IngredientAsset>(BlueLotusPath);
            SetIngredient(blueLotus, "blue_lotus", "Blue Lotus", 8, 6, 45, "dreamy", "#3B6BFF", pourSfx);
            IngredientAsset ghostPepper = LoadOrCreate<IngredientAsset>(GhostPepperPath);
            SetIngredient(ghostPepper, "ghost_pepper", "Ghost Pepper", 7, 5, 50, "wired", "#F2F2E6", pourSfx);
            IngredientAsset copperSulfate = LoadOrCreate<IngredientAsset>(CopperSulfatePath);
            SetIngredient(copperSulfate, "copper_sulfate", "Copper Sulfate", 4, 2, 30, "hoppy", "#2FA8A0", pourSfx);
            IngredientAsset honeyResin = LoadOrCreate<IngredientAsset>(HoneyResinPath);
            SetIngredient(honeyResin, "honey_resin", "Honey Resin", 6, 4, 40, "munchies", "#C98A2B", pourSfx);
            IngredientAsset mushroomCap = LoadOrCreate<IngredientAsset>(MushroomCapPath);
            SetIngredient(mushroomCap, "mushroom_cap", "Mushroom Cap", 5, 3, 35, "munchies", "#8B6F4E", pourSfx);

            // Wave B everyday mix ingredients (campus-safe skins; potencies stay below the top
            // ingredient of each base effect so they can trigger mutation rules without stealing
            // the dominant effect): soda 35 sugared, donuts 38 fuzzy, flu_medicine 42 heavy_lidded,
            // gasoline 48 paranoid.
            IngredientAsset ingSoda = LoadOrCreate<IngredientAsset>(SodaPath);
            SetIngredient(ingSoda, "soda", "Soda Pop", 2, 2, 35, "sugared", "#37B6E9", pourSfx);
            IngredientAsset ingDonuts = LoadOrCreate<IngredientAsset>(DonutsPath);
            SetIngredient(ingDonuts, "donuts", "Day-Old Donuts", 3, 4, 38, "fuzzy", "#D9A066", pourSfx);
            IngredientAsset ingFluMedicine = LoadOrCreate<IngredientAsset>(FluMedicinePath);
            SetIngredient(ingFluMedicine, "flu_medicine", "Flu Medicine", 4, 4, 42, "heavy_lidded", "#7E57C2", pourSfx);
            IngredientAsset ingGasoline = LoadOrCreate<IngredientAsset>(GasolinePath);
            SetIngredient(ingGasoline, "gasoline", "Gasoline", 3, 3, 48, "paranoid", "#C9A227", pourSfx);

            // ------------------------------------------------------------------ business types
            // The Rusty Spur is the slice's one takeover target and the only laundering front.
            BusinessAsset rustySpur = LoadOrCreate<BusinessAsset>(RustySpurPath);
            SetBusiness(rustySpur, "rusty_spur", "The Rusty Spur", KindDiveBar, 300, 250, 40, 100, 15, MoneyScheme.Alcohol);

            BusinessAsset diner = LoadOrCreate<BusinessAsset>(DinerPath);
            SetBusiness(diner, "diner", "Diner", KindDiner, 400, 0, 40, 100, 15, MoneyScheme.None);

            BusinessAsset store = LoadOrCreate<BusinessAsset>(StorePath);
            SetBusiness(store, "store", "Corner Store", KindStore, 350, 0, 40, 100, 15, MoneyScheme.None);

            BusinessAsset carWash = LoadOrCreate<BusinessAsset>(CarWashPath);
            SetBusiness(carWash, "car_wash", "Car Wash", KindCarWash, 500, 0, 40, 100, 15, MoneyScheme.None);

            BusinessAsset bar = LoadOrCreate<BusinessAsset>(BarPath);
            SetBusiness(bar, "bar", "Dive Bar", KindBar, 450, 0, 40, 100, 15, MoneyScheme.None);

            // HQ: askPrice 0 - an HQ is taken over by events/dialogue, not bought for cash.
            BusinessAsset motelHQ = LoadOrCreate<BusinessAsset>(MotelHQPath);
            SetBusiness(motelHQ, "motel_hq", "Motel HQ", KindMotelHQ, 0, 0, 40, 100, 15, MoneyScheme.None);

            BusinessAsset motel = LoadOrCreate<BusinessAsset>(MotelPath);
            SetBusiness(motel, "motel", "Motel", KindMotel, 350, 0, 40, 100, 15, MoneyScheme.None);

            // L2: the grow-op front (Back-Room Grow) - $220 dirty, no laundering (the Spur stays the
            // one laundering front); owning it is Rosa's production site gate in that city.
            BusinessAsset growOp = LoadOrCreate<BusinessAsset>(GrowOpPath);
            SetBusiness(growOp, "grow_op", "Back-Room Grow", KindGrowOp, 220, 0, 40, 100, 15, MoneyScheme.Bud);
            growOp.lineId = "bud";

            // L3/L4: the five remaining scheme fronts. kind == business id == BusinessData.id; the
            // scheme tag (MoneyScheme) is what EmpireRules and the UI resolve — never a kind literal.
            BusinessAsset cardRoom = LoadOrCreate<BusinessAsset>(CardRoomPath);
            SetBusiness(cardRoom, KindCardRoom, "Back-Room Card Room", KindCardRoom, 420, 0, 40, 100, 15, MoneyScheme.Gambling);

            BusinessAsset packShop = LoadOrCreate<BusinessAsset>(PackShopPath);
            SetBusiness(packShop, KindPackShop, "Pack & Card Shop", KindPackShop, 360, 0, 40, 100, 15, MoneyScheme.PackOpening);

            BusinessAsset protection = LoadOrCreate<BusinessAsset>(ProtectionPath);
            SetBusiness(protection, KindProtection, "Protection Racket", KindProtection, 380, 0, 40, 100, 15, MoneyScheme.Protection);

            BusinessAsset vapeKiosk = LoadOrCreate<BusinessAsset>(VapeKioskPath);
            SetBusiness(vapeKiosk, KindVapeKiosk, "Vape Kiosk", KindVapeKiosk, 300, 0, 40, 100, 15, MoneyScheme.Vape);

            BusinessAsset club = LoadOrCreate<BusinessAsset>(ClubPath);
            SetBusiness(club, KindClub, "VIP Lounge", KindClub, 520, 0, 40, 100, 15, MoneyScheme.Brothel);

            // L5: Contraband vertical - the chop shop (front + lab-capable site kind).
            BusinessAsset chopShop = LoadOrCreate<BusinessAsset>(ChopShopPath);
            SetBusiness(chopShop, KindChopShop, "Chop Shop", KindChopShop, 480, 0, 40, 100, 15, MoneyScheme.Contraband);
            chopShop.hasLab = true;
            EditorUtility.SetDirty(chopShop);

            // Wave A2: the three new tactile-production sites (one business kind each).
            //   caps_cellar (Cellar)  - shroom line, $320, manual stations only (no lab)
            //   elixir_lab (House Elixir Lab) - elixir line, $520, lab-capable (shatter/pack + auto stages)
            //   press_room (Press Room) - block line, $460, manual press only (no lab)
            BusinessAsset capsCellar = LoadOrCreate<BusinessAsset>(CapsCellarPath);
            SetBusiness(capsCellar, KindCapsCellar, "Cellar", KindCapsCellar, 320, 0, 40, 100, 15, MoneyScheme.Bud);
            capsCellar.lineId = "shroom";
            EditorUtility.SetDirty(capsCellar);

            BusinessAsset elixirLab = LoadOrCreate<BusinessAsset>(ElixirLabPath);
            SetBusiness(elixirLab, KindElixirLab, "House Elixir Lab", KindElixirLab, 520, 0, 40, 100, 15, MoneyScheme.Bud);
            elixirLab.lineId = "elixir";
            elixirLab.hasLab = true;
            EditorUtility.SetDirty(elixirLab);

            BusinessAsset pressRoom = LoadOrCreate<BusinessAsset>(PressRoomPath);
            SetBusiness(pressRoom, KindPressRoom, "Press Room", KindPressRoom, 460, 0, 40, 100, 15, MoneyScheme.Contraband);
            pressRoom.lineId = "block";
            EditorUtility.SetDirty(pressRoom);

            // L5: the ten front perks (ids from FrontPerkRules; perks sit on BusinessData).
            SetPerk(rustySpur, "perk_happy_hour", 1f);
            SetPerk(motel, "perk_no_tell", 0.20f);
            SetPerk(store, "perk_bulk_supply", 0.10f);
            SetPerk(growOp, "perk_green_thumb", 0.05f);
            SetPerk(cardRoom, "perk_house_edge", 2f);
            SetPerk(packShop, "perk_rare_pulls", 1f);
            SetPerk(protection, "perk_squeeze", 1f);
            SetPerk(vapeKiosk, "perk_smooth_pull", 1f);
            SetPerk(club, "perk_velvet_rope", 100f);
            SetPerk(chopShop, "perk_clean_titles", 1f);
            growOp.hasLab = true;
            EditorUtility.SetDirty(growOp);

            // ------------------------------------------------------------------ business sites
            // siteId is the id string; sceneBindingId == siteId so CityRuntimeBinder matches the
            // scene BusinessSite components. incomePerTick is small dollars per tick (accrues into
            // BusinessState.stockpile up to a 3-day cap once the site is player-owned).
            BusinessSiteAsset ashfordMotelHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordMotelHQPath),
                "ashford_motel_hq", "ashford", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset ashfordSpur = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordSpurPath),
                "ashford_spur", "ashford", KindDiveBar, 25, 100, false, null);
            BusinessSiteAsset ashfordDiner = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordDinerPath),
                "ashford_diner", "ashford", KindDiner, 12, 100, false, null);
            BusinessSiteAsset ashfordHardware = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordHardwarePath),
                "ashford_hardware", "ashford", KindStore, 10, 100, false, null);
            BusinessSiteAsset ashfordCarWash = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordCarWashPath),
                "ashford_carwash", "ashford", KindCarWash, 15, 100, false, null);
            BusinessSiteAsset ashfordGrow = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordGrowPath),
                "ashford_grow", "ashford", KindGrowOp, 14, 100, false, null);
            BusinessSiteAsset ashfordShroomCellar = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordShroomCellarPath),
                "ashford_shroom_cellar", "ashford", KindCapsCellar, 8, 100, false, null);
            BusinessSiteAsset ashfordKitchenLab = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordKitchenLabPath),
                "ashford_kitchen_lab", "ashford", KindElixirLab, 10, 100, false, null);
            BusinessSiteAsset ashfordPressRoom = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordPressRoomPath),
                "ashford_press_room", "ashford", KindPressRoom, 12, 100, false, null);
            BusinessSiteAsset ashfordVapeKiosk = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordVapeKioskPath),
                "ashford_vape_kiosk", "ashford", KindVapeKiosk, 2, 100, false, null);
            BusinessSiteAsset ashfordPackShop = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordPackShopPath),
                "ashford_pack_shop", "ashford", KindPackShop, 2, 100, false, null);

            BusinessSiteAsset citybHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(CityBHQPath),
                "cityb_hq", "city_b", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset citybBar = SetSite(LoadOrCreate<BusinessSiteAsset>(CityBBarPath),
                "cityb_bar", "city_b", KindBar, 20, 100, false, null);
            BusinessSiteAsset citybStore = SetSite(LoadOrCreate<BusinessSiteAsset>(CityBStorePath),
                "cityb_store", "city_b", KindStore, 10, 100, false, null);
            BusinessSiteAsset citybMotel = SetSite(LoadOrCreate<BusinessSiteAsset>(CityBMotelPath),
                "cityb_motel", "city_b", KindMotel, 12, 100, false, null);
            // L3: Red Mesa scheme fronts (incomePerTick -> daily at Heat 0: card room 4 -> $96, club
            // 5 -> $120, protection 4 -> $96, vape kiosk 2 -> $48; Ashford's pack shop 2 -> $48).
            BusinessSiteAsset redMesaCardRoom = SetSite(LoadOrCreate<BusinessSiteAsset>(RedMesaCardRoomPath),
                "redmesa_card_room", "city_b", KindCardRoom, 4, 100, false, null);
            BusinessSiteAsset redMesaClub = SetSite(LoadOrCreate<BusinessSiteAsset>(RedMesaClubPath),
                "redmesa_club", "city_b", KindClub, 5, 100, false, null);
            BusinessSiteAsset redMesaProtection = SetSite(LoadOrCreate<BusinessSiteAsset>(RedMesaProtectionPath),
                "redmesa_protection", "city_b", KindProtection, 4, 100, false, null);
            BusinessSiteAsset redMesaVapeKiosk = SetSite(LoadOrCreate<BusinessSiteAsset>(RedMesaVapeKioskPath),
                "redmesa_vape_kiosk", "city_b", KindVapeKiosk, 2, 100, false, null);

            // L4: Millport (unlock 3) - 7 sites: HQ, bar, store, motel + card room, pack shop, protection.
            BusinessSiteAsset millportHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportHQPath),
                "millport_hq", "millport", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset millportBar = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportBarPath),
                "millport_bar", "millport", KindBar, 20, 100, false, null);
            BusinessSiteAsset millportStore = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportStorePath),
                "millport_store", "millport", KindStore, 10, 100, false, null);
            BusinessSiteAsset millportMotel = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportMotelPath),
                "millport_motel", "millport", KindMotel, 12, 100, false, null);
            BusinessSiteAsset millportCardRoom = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportCardRoomPath),
                "millport_card_room", "millport", KindCardRoom, 4, 100, false, null);
            BusinessSiteAsset millportPackShop = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportPackShopPath),
                "millport_pack_shop", "millport", KindPackShop, 2, 100, false, null);
            BusinessSiteAsset millportProtection = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportProtectionPath),
                "millport_protection", "millport", KindProtection, 4, 100, false, null);

            // L4+: the five simulated-only corridor cities (unlock 4..8, sceneName ""), 3 sites each
            // (HQ + two scheme fronts) - capture needs HQ + 1 other site (2 of 3, 67% >= 60%).
            BusinessSiteAsset stJudeHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(StJudeHQPath),
                "st_jude_hq", "st_jude", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset stJudeProtection = SetSite(LoadOrCreate<BusinessSiteAsset>(StJudeProtectionPath),
                "st_jude_protection", "st_jude", KindProtection, 4, 100, false, null);
            BusinessSiteAsset stJudeClub = SetSite(LoadOrCreate<BusinessSiteAsset>(StJudeClubPath),
                "st_jude_club", "st_jude", KindClub, 5, 100, false, null);

            BusinessSiteAsset timberlineHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(TimberlineHQPath),
                "timberline_hq", "timberline", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset timberlinePackShop = SetSite(LoadOrCreate<BusinessSiteAsset>(TimberlinePackShopPath),
                "timberline_pack_shop", "timberline", KindPackShop, 2, 100, false, null);
            BusinessSiteAsset timberlineVapeKiosk = SetSite(LoadOrCreate<BusinessSiteAsset>(TimberlineVapeKioskPath),
                "timberline_vape_kiosk", "timberline", KindVapeKiosk, 2, 100, false, null);

            BusinessSiteAsset cedarCrestHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(CedarCrestHQPath),
                "cedar_crest_hq", "cedar_crest", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset cedarCrestClub = SetSite(LoadOrCreate<BusinessSiteAsset>(CedarCrestClubPath),
                "cedar_crest_club", "cedar_crest", KindClub, 5, 100, false, null);
            BusinessSiteAsset cedarCrestCardRoom = SetSite(LoadOrCreate<BusinessSiteAsset>(CedarCrestCardRoomPath),
                "cedar_crest_card_room", "cedar_crest", KindCardRoom, 4, 100, false, null);

            BusinessSiteAsset calderaHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(CalderaHQPath),
                "caldera_hq", "caldera", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset calderaProtection = SetSite(LoadOrCreate<BusinessSiteAsset>(CalderaProtectionPath),
                "caldera_protection", "caldera", KindProtection, 4, 100, false, null);
            BusinessSiteAsset calderaCardRoom = SetSite(LoadOrCreate<BusinessSiteAsset>(CalderaCardRoomPath),
                "caldera_card_room", "caldera", KindCardRoom, 4, 100, false, null);

            BusinessSiteAsset newYorkHQ = SetSite(LoadOrCreate<BusinessSiteAsset>(NewYorkHQPath),
                "new_york_hq", "new_york", KindMotelHQ, 0, 100, true, null);
            BusinessSiteAsset newYorkClub = SetSite(LoadOrCreate<BusinessSiteAsset>(NewYorkClubPath),
                "new_york_club", "new_york", KindClub, 5, 100, false, null);
            BusinessSiteAsset newYorkPackShop = SetSite(LoadOrCreate<BusinessSiteAsset>(NewYorkPackShopPath),
                "new_york_pack_shop", "new_york", KindPackShop, 2, 100, false, null);
            // L10: one more New York site (protection racket) so all four NY districts hold a site (42 sites).
            BusinessSiteAsset newYorkProtection = SetSite(LoadOrCreate<BusinessSiteAsset>(NewYorkProtectionPath),
                "new_york_protection", "new_york", KindProtection, 4, 100, false, null);

            // L5: the chop-shop front sites (Contraband; 4/tick -> $96/day at Heat 0).
            BusinessSiteAsset ashfordChopShop = SetSite(LoadOrCreate<BusinessSiteAsset>(AshfordChopShopPath),
                "ashford_chop_shop", "ashford", KindChopShop, 4, 100, false, null);
            BusinessSiteAsset redMesaChopShop = SetSite(LoadOrCreate<BusinessSiteAsset>(RedMesaChopShopPath),
                "redmesa_chop_shop", "city_b", KindChopShop, 4, 100, false, null);
            BusinessSiteAsset millportChopShop = SetSite(LoadOrCreate<BusinessSiteAsset>(MillportChopShopPath),
                "millport_chop_shop", "millport", KindChopShop, 4, 100, false, null);

            // L7: district placement for the five multi-district cities.
            SetDistrict(ashfordMotelHQ, "motel_row");
            SetDistrict(ashfordSpur, "downtown");
            SetDistrict(ashfordDiner, "downtown");
            SetDistrict(ashfordHardware, "downtown");
            SetDistrict(ashfordCarWash, "industrial");
            SetDistrict(ashfordGrow, "cannery_row");
            SetDistrict(ashfordVapeKiosk, "downtown");
            SetDistrict(ashfordPackShop, "downtown");
            SetDistrict(ashfordChopShop, "industrial");
            SetDistrict(ashfordShroomCellar, "industrial");
            SetDistrict(ashfordKitchenLab, "cannery_row");
            SetDistrict(ashfordPressRoom, "industrial");
            SetDistrict(citybHQ, "old_town");
            SetDistrict(citybBar, "strip");
            SetDistrict(citybStore, "old_town");
            SetDistrict(citybMotel, "strip");
            SetDistrict(redMesaCardRoom, "strip");
            SetDistrict(redMesaClub, "strip");
            SetDistrict(redMesaProtection, "old_town");
            SetDistrict(redMesaVapeKiosk, "airstrip");
            SetDistrict(redMesaChopShop, "yards");
            SetDistrict(millportHQ, "upland");
            SetDistrict(millportBar, "harbor");
            SetDistrict(millportStore, "harbor");
            SetDistrict(millportMotel, "rail_yard");
            SetDistrict(millportCardRoom, "upland");
            SetDistrict(millportPackShop, "harbor");
            SetDistrict(millportProtection, "docks");
            SetDistrict(millportChopShop, "docks");
            SetDistrict(stJudeHQ, "chapel");
            SetDistrict(stJudeProtection, "commons");
            SetDistrict(stJudeClub, "orchards");
            SetDistrict(timberlineHQ, "camp");
            SetDistrict(timberlinePackShop, "camp");
            SetDistrict(timberlineVapeKiosk, "ridge");
            // L10: the last three cities' districts and the New York site placement.
            SetDistrict(cedarCrestHQ, "hills");
            SetDistrict(cedarCrestClub, "town_square");
            SetDistrict(cedarCrestCardRoom, "campus");
            SetDistrict(calderaHQ, "capitol");
            SetDistrict(calderaProtection, "foundry");
            SetDistrict(calderaCardRoom, "crater");
            SetDistrict(newYorkHQ, "midtown");
            SetDistrict(newYorkClub, "penthouse_row");
            SetDistrict(newYorkPackShop, "harbor_yard");
            SetDistrict(newYorkProtection, "subway_row");

            // ------------------------------------------------------------------ factions
            FactionAsset reds = LoadOrCreate<FactionAsset>(RedsFactionPath);
            reds.id = "reds";
            reds.displayName = "Reds";
            reds.color = Hex("#C0392B");
            reds.startingCityId = "ashford";
            reds.rivalUnderlinkId = "ace";
            reds.aggressionBias = 10;
            EditorUtility.SetDirty(reds);

            FactionAsset ironHogs = LoadOrCreate<FactionAsset>(IronHogsFactionPath);
            ironHogs.id = "iron_hogs";
            ironHogs.displayName = "Iron Hogs MC";
            ironHogs.color = Hex("#8C5A2B");
            ironHogs.startingCityId = "city_b";
            ironHogs.rivalUnderlinkId = "tex";
            ironHogs.aggressionBias = 15;
            EditorUtility.SetDirty(ironHogs);

            // ------------------------------------------------------------------ underlinks
            UnderlinkAsset darlene = LoadOrCreate<UnderlinkAsset>(DarleneUnderlinkPath);
            darlene.id = "darlene";
            darlene.displayName = "Darlene";
            darlene.factionId = "";
            darlene.aggression = 0;
            darlene.greed = 0;
            darlene.competence = 70;
            darlene.dialogueTreeId = "recruit_darlene";
            darlene.bottlesPerDay = 4;
            darlene.bottleQuality = 1.0f;
            darlene.productionProductId = "bourbon";
            darlene.wagePerDay = 15;
            darlene.traitId = "";
            darlene.productionSiteKind = ""; // "" = the laundering front (the Spur) in the assigned city
            EditorUtility.SetDirty(darlene);

            UnderlinkAsset ace = LoadOrCreate<UnderlinkAsset>(AceUnderlinkPath);
            ace.id = "ace";
            ace.displayName = "Ace";
            ace.factionId = "reds";
            ace.aggression = 45;
            ace.greed = 40;
            ace.competence = 40;
            ace.dialogueTreeId = "";
            ace.bottlesPerDay = 0;
            ace.bottleQuality = 1.0f;
            ace.productionProductId = "";
            ace.wagePerDay = 0;
            ace.traitId = "";
            ace.productionSiteKind = "";
            EditorUtility.SetDirty(ace);

            UnderlinkAsset tex = LoadOrCreate<UnderlinkAsset>(TexUnderlinkPath);
            tex.id = "tex";
            tex.displayName = "Tex";
            tex.factionId = "iron_hogs";
            tex.aggression = 55;
            tex.greed = 35;
            tex.competence = 45;
            tex.dialogueTreeId = "";
            tex.bottlesPerDay = 0;
            tex.bottleQuality = 1.0f;
            tex.productionProductId = "";
            tex.wagePerDay = 0;
            tex.traitId = "";
            tex.productionSiteKind = "";
            EditorUtility.SetDirty(tex);

            // L2: Rosa the botanist - 4 herb units/day at base quality 0.95 + trait chemistryMod 0.15
            // (= 1.10), needs the grow_op site in her assigned city, wage $12, Green Thumb trait.
            UnderlinkAsset rosa = LoadOrCreate<UnderlinkAsset>(RosaUnderlinkPath);
            rosa.id = "rosa";
            rosa.displayName = "Rosa";
            rosa.factionId = "";
            rosa.aggression = 0;
            rosa.greed = 0;
            rosa.competence = 65;
            rosa.dialogueTreeId = "recruit_rosa";
            rosa.bottlesPerDay = 4;
            rosa.bottleQuality = 0.95f;
            rosa.productionProductId = "herb";
            rosa.wagePerDay = 12;
            rosa.traitId = "green_thumb";
            rosa.productionSiteKind = KindGrowOp;
            EditorUtility.SetDirty(rosa);

            // L3/L4: one producer per remaining scheme (same shape as Rosa: 4 units/day, quality
            // 0.95 + trait chemistryMod 0.10 -> 1.05, their own scheme front as production site).
            UnderlinkAsset mick = LoadOrCreate<UnderlinkAsset>(MickUnderlinkPath);
            SetSchemeProducer(mick, "mick", "Mick", 65, "recruit_mick", "chips", 14, "cool_hand", KindCardRoom);

            UnderlinkAsset june = LoadOrCreate<UnderlinkAsset>(JuneUnderlinkPath);
            SetSchemeProducer(june, "june", "June", 60, "recruit_june", "packs", 12, "foil_thumb", KindPackShop);

            UnderlinkAsset tobias = LoadOrCreate<UnderlinkAsset>(TobiasUnderlinkPath);
            SetSchemeProducer(tobias, "tobias", "Tobias", 60, "recruit_tobias", "envelopes", 16, "heavy_hand", KindProtection);

            UnderlinkAsset lena = LoadOrCreate<UnderlinkAsset>(LenaUnderlinkPath);
            SetSchemeProducer(lena, "lena", "Lena", 65, "recruit_lena", "pods", 12, "steady_hands", KindVapeKiosk);

            UnderlinkAsset vivian = LoadOrCreate<UnderlinkAsset>(VivianUnderlinkPath);
            SetSchemeProducer(vivian, "vivian", "Vivian", 70, "recruit_vivian", "tabs", 18, "silver_tongue", KindClub);

            // ------------------------------------------------------------------ traits
            // First live use of the TraitData contract (Level 10 hook): Green Thumb = +0.15
            // chemistryMod on the producer's output quality.
            TraitAsset greenThumb = LoadOrCreate<TraitAsset>(GreenThumbTraitPath);
            greenThumb.id = "green_thumb";
            greenThumb.loyaltyDeltaPerDay = 0;
            greenThumb.skimPercent = 0f;
            greenThumb.combatMod = 0f;
            greenThumb.chemistryMod = 0.15f;
            greenThumb.snitchMultiplier = 0f;
            EditorUtility.SetDirty(greenThumb);

            // L3/L4: one chemistryMod 0.10 trait per scheme producer (0.95 + 0.10 = 1.05 quality).
            TraitAsset coolHand = LoadOrCreate<TraitAsset>(CoolHandTraitPath);
            SetTrait(coolHand, "cool_hand", 0.10f);
            TraitAsset foilThumb = LoadOrCreate<TraitAsset>(FoilThumbTraitPath);
            SetTrait(foilThumb, "foil_thumb", 0.10f);
            TraitAsset heavyHand = LoadOrCreate<TraitAsset>(HeavyHandTraitPath);
            SetTrait(heavyHand, "heavy_hand", 0.10f);
            TraitAsset steadyHands = LoadOrCreate<TraitAsset>(SteadyHandsTraitPath);
            SetTrait(steadyHands, "steady_hands", 0.10f);
            TraitAsset silverTongue = LoadOrCreate<TraitAsset>(SilverTongueTraitPath);
            SetTrait(silverTongue, "silver_tongue", 0.10f);

            // ------------------------------------------------------------------ cities
            CityAsset ashford = LoadOrCreate<CityAsset>(AshfordCityPath);
            ashford.id = "ashford";
            ashford.displayName = "Ashford";
            ashford.sceneName = "City_Ashford";
            ashford.unlockLevel = 1;
            ashford.neighbors = new List<string> { "city_b" };
            ashford.startingFactionId = "reds";
            ashford.businessSites = new List<string> { "ashford_motel_hq", "ashford_spur", "ashford_diner", "ashford_hardware", "ashford_carwash", "ashford_grow", "ashford_vape_kiosk", "ashford_pack_shop", "ashford_chop_shop", "ashford_shroom_cellar", "ashford_kitchen_lab", "ashford_press_room" };
            ashford.mapPosition = new Vector2(0.22f, 0.62f);
            ashford.threat = 2;
            ashford.traitId = "home_turf";
            ashford.traitName = "Home Turf";
            ashford.traitLine = "You know every dirt road and every cop on the take.";
            ashford.salePricePct = 0;
            ashford.tributePct = 0;
            ashford.heatGainPct = -10;
            ashford.xpPct = 10;
            ashford.launderPct = 0;
            ashford.districts = new List<DistrictData>
            {
                new DistrictData { id = "downtown", displayName = "Downtown", kind = "commercial" },
                new DistrictData { id = "motel_row", displayName = "Motel Row", kind = "hospitality" },
                new DistrictData { id = "industrial", displayName = "Industrial", kind = "industrial" },
                new DistrictData { id = "cannery_row", displayName = "Cannery Row", kind = "industrial" }
            };
            EditorUtility.SetDirty(ashford);

            CityAsset cityB = LoadOrCreate<CityAsset>(CityBCityPath);
            cityB.id = "city_b";
            cityB.displayName = "Red Mesa"; // plan.html section 9.2: second city - desert highway & casino strip
            cityB.sceneName = "City_B";
            cityB.unlockLevel = 2;
            cityB.neighbors = new List<string> { "ashford", "millport" };
            cityB.startingFactionId = "iron_hogs";
            cityB.businessSites = new List<string>
            {
                "cityb_hq", "cityb_bar", "cityb_store", "cityb_motel",
                "redmesa_card_room", "redmesa_club", "redmesa_protection", "redmesa_vape_kiosk",
                "redmesa_chop_shop"
            };
            cityB.mapPosition = new Vector2(0.58f, 0.40f);
            cityB.threat = 3;
            cityB.traitId = "boomtown";
            cityB.traitName = "Boomtown";
            cityB.traitLine = "The Strip pays fast and the sheriffs notice faster.";
            cityB.salePricePct = 15;
            cityB.tributePct = 0;
            cityB.heatGainPct = 15;
            cityB.xpPct = 0;
            cityB.launderPct = 0;
            cityB.districts = new List<DistrictData>
            {
                new DistrictData { id = "old_town", displayName = "Old Town", kind = "residential" },
                new DistrictData { id = "strip", displayName = "The Strip", kind = "casino" },
                new DistrictData { id = "yards", displayName = "The Yards", kind = "industrial" },
                new DistrictData { id = "airstrip", displayName = "The Airstrip", kind = "industrial" }
            };
            EditorUtility.SetDirty(cityB);

            // L3/L4: the 8-node corridor ladder - ashford(1) <-> city_b(2) <-> millport(3) <->
            // st_jude(4) <-> timberline(5) <-> cedar_crest(6) <-> caldera(7) <-> new_york(8).
            // T-17: all eight corridor cities have scenes (F1: CityStructureBuilder built the six
            // new city scenes; the names match the Assets/_Project/Scenes/City_*.unity files).
            // All six sit under the Iron Hogs / Tex so the corridor is contested like Red Mesa.
            CityAsset millport = LoadOrCreate<CityAsset>(MillportCityPath);
            millport.id = "millport";
            millport.displayName = "Millport";
            millport.sceneName = "City_Millport";
            millport.unlockLevel = 3;
            millport.neighbors = new List<string> { "city_b", "st_jude" };
            millport.startingFactionId = "iron_hogs";
            millport.businessSites = new List<string>
            {
                "millport_hq", "millport_bar", "millport_store", "millport_motel",
                "millport_card_room", "millport_pack_shop", "millport_protection",
                "millport_chop_shop"
            };
            millport.mapPosition = new Vector2(0.74f, 0.60f);
            millport.threat = 3;
            millport.traitId = "harbor_town";
            millport.traitName = "Harbor Town";
            millport.traitLine = "Docks, bookkeepers and a union that knows how to wash money.";
            millport.salePricePct = -5;
            millport.tributePct = 0;
            millport.heatGainPct = 0;
            millport.xpPct = 0;
            millport.launderPct = 25;
            millport.districts = new List<DistrictData>
            {
                new DistrictData { id = "harbor", displayName = "Harbor", kind = "waterfront" },
                new DistrictData { id = "docks", displayName = "Docks", kind = "industrial" },
                new DistrictData { id = "upland", displayName = "Upland", kind = "residential" },
                new DistrictData { id = "rail_yard", displayName = "Rail Yard", kind = "industrial" }
            };
            EditorUtility.SetDirty(millport);

            CityAsset stJude = LoadOrCreate<CityAsset>(StJudeCityPath);
            stJude.id = "st_jude";
            stJude.displayName = "St. Jude Parish";
            stJude.sceneName = "City_St_Jude";
            stJude.unlockLevel = 4;
            stJude.neighbors = new List<string> { "millport", "timberline" };
            stJude.startingFactionId = "iron_hogs";
            stJude.businessSites = new List<string> { "st_jude_hq", "st_jude_protection", "st_jude_club" };
            stJude.mapPosition = new Vector2(0.86f, 0.78f);
            stJude.threat = 2;
            stJude.traitId = "quiet_parish";
            stJude.traitName = "Quiet Parish";
            stJude.traitLine = "A judge on a riverboat and a parish that keeps its voice down.";
            stJude.salePricePct = -10;
            stJude.tributePct = 0;
            stJude.heatGainPct = -25;
            stJude.xpPct = 0;
            stJude.launderPct = 0;
            stJude.districts = new List<DistrictData>
            {
                new DistrictData { id = "chapel", displayName = "Chapel", kind = "civic" },
                new DistrictData { id = "commons", displayName = "Commons", kind = "residential" },
                new DistrictData { id = "orchards", displayName = "Orchards", kind = "rural" }
            };
            EditorUtility.SetDirty(stJude);

            CityAsset timberline = LoadOrCreate<CityAsset>(TimberlineCityPath);
            timberline.id = "timberline";
            timberline.displayName = "Timberline";
            timberline.sceneName = "City_Timberline";
            timberline.unlockLevel = 5;
            timberline.neighbors = new List<string> { "st_jude", "cedar_crest" };
            timberline.startingFactionId = "iron_hogs";
            timberline.businessSites = new List<string> { "timberline_hq", "timberline_pack_shop", "timberline_vape_kiosk" };
            timberline.mapPosition = new Vector2(0.62f, 0.88f);
            timberline.threat = 4;
            timberline.traitId = "company_mill";
            timberline.traitName = "Company Mill";
            timberline.traitLine = "The company owns the mill, the store and most of your attention.";
            timberline.salePricePct = 0;
            timberline.tributePct = -10;
            timberline.heatGainPct = 0;
            timberline.xpPct = 0;
            timberline.launderPct = 10;
            timberline.districts = new List<DistrictData>
            {
                new DistrictData { id = "mill", displayName = "The Mill", kind = "industrial" },
                new DistrictData { id = "camp", displayName = "Camp", kind = "residential" },
                new DistrictData { id = "ridge", displayName = "The Ridge", kind = "wild" }
            };
            EditorUtility.SetDirty(timberline);

            CityAsset cedarCrest = LoadOrCreate<CityAsset>(CedarCrestCityPath);
            cedarCrest.id = "cedar_crest";
            cedarCrest.displayName = "Cedar Crest";
            cedarCrest.sceneName = "City_Cedar_Crest";
            cedarCrest.unlockLevel = 6;
            cedarCrest.neighbors = new List<string> { "timberline", "caldera" };
            cedarCrest.startingFactionId = "iron_hogs";
            cedarCrest.businessSites = new List<string> { "cedar_crest_hq", "cedar_crest_club", "cedar_crest_card_room" };
            cedarCrest.mapPosition = new Vector2(0.40f, 0.84f);
            cedarCrest.threat = 3;
            cedarCrest.traitId = "college_town";
            cedarCrest.traitName = "College Town";
            cedarCrest.traitLine = "Trust-fund money, hungry students and a professor who reads ledgers.";
            cedarCrest.salePricePct = 0;
            cedarCrest.tributePct = 10;
            cedarCrest.heatGainPct = 0;
            cedarCrest.xpPct = 25;
            cedarCrest.launderPct = 0;
            cedarCrest.districts = new List<DistrictData>
            {
                new DistrictData { id = "campus", displayName = "Campus", kind = "college" },
                new DistrictData { id = "town_square", displayName = "Town Square", kind = "commercial" },
                new DistrictData { id = "hills", displayName = "The Hills", kind = "residential" }
            };
            EditorUtility.SetDirty(cedarCrest);

            CityAsset caldera = LoadOrCreate<CityAsset>(CalderaCityPath);
            caldera.id = "caldera";
            caldera.displayName = "Caldera City";
            caldera.sceneName = "City_Caldera";
            caldera.unlockLevel = 7;
            caldera.neighbors = new List<string> { "cedar_crest", "new_york" };
            caldera.startingFactionId = "iron_hogs";
            caldera.businessSites = new List<string> { "caldera_hq", "caldera_protection", "caldera_card_room" };
            caldera.mapPosition = new Vector2(0.20f, 0.34f);
            caldera.threat = 4;
            caldera.traitId = "foundry";
            caldera.traitName = "Foundry";
            caldera.traitLine = "The statehouse listens to the smoke, and the smoke pays.";
            caldera.salePricePct = 20;
            caldera.tributePct = 10;
            caldera.heatGainPct = 25;
            caldera.xpPct = 0;
            caldera.launderPct = 0;
            caldera.districts = new List<DistrictData>
            {
                new DistrictData { id = "capitol", displayName = "Capitol", kind = "civic" },
                new DistrictData { id = "crater", displayName = "The Crater", kind = "industrial" },
                new DistrictData { id = "foundry", displayName = "Foundry Row", kind = "industrial" }
            };
            EditorUtility.SetDirty(caldera);

            CityAsset newYork = LoadOrCreate<CityAsset>(NewYorkCityPath);
            newYork.id = "new_york";
            newYork.displayName = "New York";
            newYork.sceneName = "City_New_York";
            newYork.unlockLevel = 8;
            newYork.neighbors = new List<string> { "caldera" };
            newYork.startingFactionId = "iron_hogs";
            newYork.businessSites = new List<string> { "new_york_hq", "new_york_club", "new_york_pack_shop", "new_york_protection" };
            newYork.mapPosition = new Vector2(0.92f, 0.22f);
            newYork.threat = 5;
            newYork.traitId = "big_apple";
            newYork.traitName = "The Big Apple";
            newYork.traitLine = "The biggest stage and the hungriest Commission — everything costs more here.";
            newYork.salePricePct = 30;
            newYork.tributePct = 25;
            newYork.heatGainPct = 20;
            newYork.xpPct = 15;
            newYork.launderPct = 0;
            newYork.districts = new List<DistrictData>
            {
                new DistrictData { id = "midtown", displayName = "Midtown", kind = "commercial" },
                new DistrictData { id = "penthouse_row", displayName = "Penthouse Row", kind = "hospitality" },
                new DistrictData { id = "harbor_yard", displayName = "Harbor Yard", kind = "industrial" },
                new DistrictData { id = "subway_row", displayName = "Subway Row", kind = "underground" }
            };
            EditorUtility.SetDirty(newYork);

            // ------------------------------------------------------------------ routes (Ashford <-> City B, 2 ticks)
            RouteAsset toCityB = LoadOrCreate<RouteAsset>(AshfordToCityBRoutePath);
            toCityB.fromCityId = "ashford";
            toCityB.toCityId = "city_b";
            toCityB.travelTicks = 2;
            toCityB.baseInterdictionRisk = 0f;
            toCityB.ambushFactionId = "";
            toCityB.weighStations = new List<string> { "Route 9 Weigh Station" };
            EditorUtility.SetDirty(toCityB);

            RouteAsset toAshford = LoadOrCreate<RouteAsset>(CityBToAshfordRoutePath);
            toAshford.fromCityId = "city_b";
            toAshford.toCityId = "ashford";
            toAshford.travelTicks = 2;
            toAshford.baseInterdictionRisk = 0f;
            toAshford.ambushFactionId = "";
            toAshford.weighStations = new List<string> { "Route 9 Weigh Station" };
            EditorUtility.SetDirty(toAshford);

            // System 9 (T-01): the starting car. GameManager.CreateNewState/NewGame and LoadGame
            // (for v11 saves) call VehicleRules.EnsureStartingVehicle: one VehicleState from the
            // catalog's first VehicleData in the home city, with its trunk stash.
            VehicleAsset sedan = LoadOrCreate<VehicleAsset>(SedanVehiclePath);
            sedan.id = "sedan";
            sedan.kind = "car";
            sedan.displayName = "The Sedan";
            sedan.plate = "HRL-0413";
            sedan.fuelStart = 60;
            sedan.speed = 60;
            EditorUtility.SetDirty(sedan);

            // ------------------------------------------------------------------ mutation rules (L6)
            MutationRuleAsset flamingGhost = LoadOrCreate<MutationRuleAsset>(FlamingGhostMutationPath);
            SetMutationRule(flamingGhost, "flaming", "ghost_pepper", "wired", 0.25f);
            MutationRuleAsset munchiesMushroom = LoadOrCreate<MutationRuleAsset>(MunchiesMushroomMutationPath);
            SetMutationRule(munchiesMushroom, "munchies", "mushroom_cap", "dreamy", 0.25f);
            MutationRuleAsset hoppyBlueLotus = LoadOrCreate<MutationRuleAsset>(HoppyBlueLotusMutationPath);
            SetMutationRule(hoppyBlueLotus, "hoppy", "blue_lotus", "dreamy", 0.20f);

            // ------------------------------------------------------------------ procedural crises (L7)
            CrisisAsset[] crisisAssets =
            {
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis01Path), "crisis_01", "Shakedown crew", "A crew of freelancers wants a cut of the corner.",
                    "Pay them off", "Refuse", 0, -150, 0, 0, 0, 0, 0, 0, 0, 15, 0, 0, 0, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis02Path), "crisis_02", "Warehouse fire", "One of the back rooms went up in smoke.",
                    "Rebuild quietly", "Cut corners", -200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, -15, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis03Path), "crisis_03", "Tax man cometh", "The state auditor is asking questions about the books.",
                    "Cooperate", "Stonewall", 0, 0, 0, -15, 0, 0, 0, 0, 0, 0, 20, 0, 0, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis04Path), "crisis_04", "Rival poaching", "A rival crew is offering your best people better money.",
                    "Match their offer", "Let them talk", 0, -100, 0, 0, 10, 0, 0, 0, 0, 0, 0, -10, 0, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis05Path), "crisis_05", "Street rumor", "Word on the street is someone is talking to the cops.",
                    "Buy silence", "Ignore it", 0, -75, -10, 0, 0, 0, 0, 0, 0, 10, 0, 0, 0, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis06Path), "crisis_06", "Supply hiccup", "The last shipment never showed up.",
                    "Rush order", "Ration", -150, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis07Path), "crisis_07", "Loyalty test", "The crew wants to see you show up for them.",
                    "Show up", "Stay home", -100, 0, 0, 0, 15, 0, 0, 0, 0, 0, 0, -15, 0, 0),
                SetCrisis(LoadOrCreate<CrisisAsset>(Crisis08Path), "crisis_08", "Police sweep", "The precinct is doing a weekend sweep.",
                    "Lay low", "Bribe the desk", -50, 0, -15, 0, 0, 0, 0, 0, -120, -5, 0, 0, 0, 0)
            };

            // ------------------------------------------------------------------ L8-L10 content (mutation chemistry, storylets, nemeses)
            // 18 new effects, 28 new ingredients, 22 new mutation rules -> 25 effects, 40 ingredients, 25 rules;
            // 12 storylets (side_01..side_12); 6 nemeses (nem_01..nem_06).
            EffectAsset fxSparkling = SetEffect(CorePath("Effects", "Sparkling"), "sparkling", "Sparkling", 16f, 1f, 1.6f, 0.3f);
            EffectAsset fxFoggy = SetEffect(CorePath("Effects", "Foggy"), "foggy", "Foggy", 24f, 1f, 0.4f, 0f);
            EffectAsset fxGiggly = SetEffect(CorePath("Effects", "Giggly"), "giggly", "Giggly", 18f, 1f, 0.2f, 0.45f);
            EffectAsset fxHeavyLidded = SetEffect(CorePath("Effects", "HeavyLidded"), "heavy_lidded", "Heavy-Lidded", 26f, 1f, 0f, 0f);
            EffectAsset fxSugared = SetEffect(CorePath("Effects", "Sugared"), "sugared", "Sugared", 14f, 1f, 0.6f, 0.2f);
            EffectAsset fxFocused = SetEffect(CorePath("Effects", "Focused"), "focused", "Focused", 20f, 1f, 0.3f, 0f);
            EffectAsset fxParanoid = SetEffect(CorePath("Effects", "Paranoid"), "paranoid", "Paranoid", 22f, 1f, 1.2f, 0.35f);
            EffectAsset fxEuphoric = SetEffect(CorePath("Effects", "Euphoric"), "euphoric", "Euphoric", 24f, 1f, 2.4f, 0.25f);
            EffectAsset fxMellow = SetEffect(CorePath("Effects", "Mellow"), "mellow", "Mellow", 25f, 1f, 0.1f, 0f);
            EffectAsset fxFuzzy = SetEffect(CorePath("Effects", "Fuzzy"), "fuzzy", "Fuzzy", 18f, 1f, 0.5f, 0.15f);
            EffectAsset fxCrisp = SetEffect(CorePath("Effects", "Crisp"), "crisp", "Crisp", 12f, 1f, 0.9f, 0f);
            EffectAsset fxLucid = SetEffect(CorePath("Effects", "Lucid"), "lucid", "Lucid", 20f, 1f, 1.4f, 0f);
            EffectAsset fxFiery = SetEffect(CorePath("Effects", "Fiery"), "fiery", "Fiery", 16f, 1f, 2f, 0.1f);
            EffectAsset fxFrosty = SetEffect(CorePath("Effects", "Frosty"), "frosty", "Frosty", 15f, 1f, 1f, 0.05f);
            EffectAsset fxVelvety = SetEffect(CorePath("Effects", "Velvety"), "velvety", "Velvety", 23f, 1f, 0.7f, 0f);
            EffectAsset fxChaotic = SetEffect(CorePath("Effects", "Chaotic"), "chaotic", "Chaotic", 14f, 1f, 2.6f, 0.5f);
            EffectAsset fxSerene = SetEffect(CorePath("Effects", "Serene"), "serene", "Serene", 27f, 1f, 0.3f, 0f);
            EffectAsset fxStatic = SetEffect(CorePath("Effects", "Static"), "static", "Static", 10f, 1f, 1.8f, 0.4f);
            // Wave B: 3 mutation-chain effects (ids match Frankie's CustomerEffects / EffectMotion).
            EffectAsset fxAntiGravity = SetEffect(CorePath("Effects", "AntiGravity"), "anti_gravity", "Anti-Gravity", 24f, 1f, 0.4f, 0.9f);
            EffectAsset fxShrinking = SetEffect(CorePath("Effects", "Shrinking"), "shrinking", "Shrinking", 26f, 0.55f, 0.2f, 0f);
            EffectAsset fxExplosive = SetEffect(CorePath("Effects", "Explosive"), "explosive", "Explosive", 18f, 1f, 2.8f, 1.2f);
            IngredientAsset ingMintShiver = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "MintShiver"));
            SetIngredient(ingMintShiver, "mint_shiver", "Mint Shiver", 4, 3, 50, "frosty", "#7FE3D4", pourSfx);
            IngredientAsset ingEmberRoot = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "EmberRoot"));
            SetIngredient(ingEmberRoot, "ember_root", "Ember Root", 5, 4, 50, "fiery", "#E0602B", pourSfx);
            IngredientAsset ingHushMoss = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "HushMoss"));
            SetIngredient(ingHushMoss, "hush_moss", "Hush Moss", 5, 3, 40, "mellow", "#6B8E5A", pourSfx);
            IngredientAsset ingFizzPowder = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "FizzPowder"));
            SetIngredient(ingFizzPowder, "fizz_powder", "Fizz Powder", 4, 4, 50, "sparkling", "#F2D14B", pourSfx);
            IngredientAsset ingCloudBerry = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "CloudBerry"));
            SetIngredient(ingCloudBerry, "cloud_berry", "Cloud Berry", 6, 4, 45, "foggy", "#A9B7D0", pourSfx);
            IngredientAsset ingTicklePeel = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "TicklePeel"));
            SetIngredient(ingTicklePeel, "tickle_peel", "Tickle Peel", 3, 3, 50, "giggly", "#F59A3C", pourSfx);
            IngredientAsset ingDrowseNectar = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "DrowseNectar"));
            SetIngredient(ingDrowseNectar, "drowse_nectar", "Drowse Nectar", 7, 5, 55, "heavy_lidded", "#8D6E63", pourSfx);
            IngredientAsset ingCandyRind = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "CandyRind"));
            SetIngredient(ingCandyRind, "candy_rind", "Candy Rind", 3, 2, 35, "sugared", "#F06CA8", pourSfx);
            IngredientAsset ingClearRoot = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "ClearRoot"));
            SetIngredient(ingClearRoot, "clear_root", "Clear Root", 8, 5, 60, "focused", "#7FC8F8", pourSfx);
            IngredientAsset ingJitterBean = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "JitterBean"));
            SetIngredient(ingJitterBean, "jitter_bean", "Jitter Bean", 4, 4, 65, "paranoid", "#6B4226", pourSfx);
            IngredientAsset ingGlowCap = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "GlowCap"));
            SetIngredient(ingGlowCap, "glow_cap", "Glow Cap", 9, 6, 68, "euphoric", "#C9F26B", pourSfx);
            IngredientAsset ingSilkPetal = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "SilkPetal"));
            SetIngredient(ingSilkPetal, "silk_petal", "Silk Petal", 7, 5, 44, "velvety", "#E7A6C8", pourSfx);
            IngredientAsset ingStaticHerb = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "StaticHerb"));
            SetIngredient(ingStaticHerb, "static_herb", "Static Herb", 5, 4, 45, "static", "#B0A8FF", pourSfx);
            IngredientAsset ingStormSalt = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "StormSalt"));
            SetIngredient(ingStormSalt, "storm_salt", "Storm Salt", 4, 4, 50, "chaotic", "#5C6BC0", pourSfx);
            IngredientAsset ingCalmLeaf = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "CalmLeaf"));
            SetIngredient(ingCalmLeaf, "calm_leaf", "Calm Leaf", 6, 3, 40, "serene", "#9CCC65", pourSfx);
            IngredientAsset ingBrightBark = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "BrightBark"));
            SetIngredient(ingBrightBark, "bright_bark", "Bright Bark", 4, 3, 35, "crisp", "#FFD54F", pourSfx);
            IngredientAsset ingSaneSage = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "SaneSage"));
            SetIngredient(ingSaneSage, "sane_sage", "Sane Sage", 9, 6, 60, "lucid", "#A5D6A7", pourSfx);
            IngredientAsset ingFuzzFig = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "FuzzFig"));
            SetIngredient(ingFuzzFig, "fuzz_fig", "Fuzz Fig", 4, 3, 30, "fuzzy", "#D7A86E", pourSfx);
            IngredientAsset ingAmberDrop = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "AmberDrop"));
            SetIngredient(ingAmberDrop, "amber_drop", "Amber Drop", 6, 4, 62, "neon_glow", "#FFB300", pourSfx);
            IngredientAsset ingVelvetDust = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "VelvetDust"));
            SetIngredient(ingVelvetDust, "velvet_dust", "Velvet Dust", 7, 4, 42, "velvety", "#8E24AA", pourSfx);
            IngredientAsset ingEmberFlake = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "EmberFlake"));
            SetIngredient(ingEmberFlake, "ember_flake", "Ember Flake", 4, 3, 40, "fiery", "#FF7043", pourSfx);
            IngredientAsset ingFrostShard = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "FrostShard"));
            SetIngredient(ingFrostShard, "frost_shard", "Frost Shard", 4, 3, 42, "frosty", "#81D4FA", pourSfx);
            IngredientAsset ingHoneyGlaze = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "HoneyGlaze"));
            SetIngredient(ingHoneyGlaze, "honey_glaze", "Honey Glaze", 5, 4, 46, "sugared", "#FFC107", pourSfx);
            IngredientAsset ingPipSeed = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "PipSeed"));
            SetIngredient(ingPipSeed, "pip_seed", "Pip Seed", 3, 3, 40, "crisp", "#AED581", pourSfx);
            IngredientAsset ingMurkRoot = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "MurkRoot"));
            SetIngredient(ingMurkRoot, "murk_root", "Murk Root", 5, 3, 38, "foggy", "#607D8B", pourSfx);
            IngredientAsset ingSparkSeed = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "SparkSeed"));
            SetIngredient(ingSparkSeed, "spark_seed", "Spark Seed", 4, 3, 42, "sparkling", "#FFE082", pourSfx);
            IngredientAsset ingChantSeed = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "ChantSeed"));
            SetIngredient(ingChantSeed, "chant_seed", "Chant Seed", 5, 2, 36, "serene", "#80CBC4", pourSfx);
            IngredientAsset ingHushPowder = LoadOrCreate<IngredientAsset>(CorePath("Ingredients", "HushPowder"));
            SetIngredient(ingHushPowder, "hush_powder", "Hush Powder", 6, 3, 44, "mellow", "#BCAAA4", pourSfx);

            // ------------------------------------------------------------------ order-sensitive reactions (pour order)
            // MixCalculator order rule O1: an ingredient poured DIRECTLY BEFORE its reaction partner
            // adds reactionBonusValue to the batch value (positive = reaction, negative = clash).
            // Reversing the pair, or putting a third ingredient between them, loses the reaction.
            // Pairs are chosen so no existing seeded recipe/bot mix sits on one by accident; see
            // docs/design/mixing-order.md for the discoverable table.
            SetReaction(chiliHoney, "hot_sauce", 6);          // Slow Burn: Chili Honey -> Hot Sauce
            SetReaction(blueLotus, "cloud_berry", 5);        // Lotus Fog: Blue Lotus -> Cloud Berry
            SetReaction(ingMintShiver, "blue_lotus", 5);     // Frosted Lotus: Mint Shiver -> Blue Lotus
            SetReaction(energyDrink, "jitter_bean", 5);      // Jitter Rush: Energy Drink -> Jitter Bean
            SetReaction(ingGasoline, "ember_root", 5);       // Wildfire: Gasoline -> Ember Root
            SetReaction(ingEmberRoot, "chili_honey", 4);     // Ember Honey: Ember Root -> Chili Honey
            SetReaction(honeyResin, "bloom_tonic", 4);       // Resin Bloom: Honey Resin -> Bloom Tonic
            SetReaction(copperSulfate, "flu_medicine", -3);  // Metallic Curdle (clash): Copper Sulfate -> Flu Medicine
            SetReaction(ingGlowCap, "soda", -4);             // Fizz Kills the Glow (clash): Glow Cap -> Soda Pop
            MutationRuleAsset mrBigHeadFrosty = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "BigHeadFrosty"));
            SetMutationRule(mrBigHeadFrosty, "big_head", "mint_shiver", "frosty", 0.2f);
            MutationRuleAsset mrBigHeadFiery = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "BigHeadFiery"));
            SetMutationRule(mrBigHeadFiery, "big_head", "ember_root", "fiery", 0.2f);
            MutationRuleAsset mrBigHeadMellow = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "BigHeadMellow"));
            SetMutationRule(mrBigHeadMellow, "big_head", "hush_moss", "mellow", 0.15f);
            MutationRuleAsset mrNeonSparkling = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "NeonSparkling"));
            SetMutationRule(mrNeonSparkling, "neon_glow", "fizz_powder", "sparkling", 0.25f);
            MutationRuleAsset mrNeonFoggy = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "NeonFoggy"));
            SetMutationRule(mrNeonFoggy, "neon_glow", "cloud_berry", "foggy", 0.2f);
            MutationRuleAsset mrNeonParanoid = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "NeonParanoid"));
            SetMutationRule(mrNeonParanoid, "neon_glow", "jitter_bean", "paranoid", 0.3f);
            MutationRuleAsset mrHoppyGiggly = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "HoppyGiggly"));
            SetMutationRule(mrHoppyGiggly, "hoppy", "tickle_peel", "giggly", 0.2f);
            MutationRuleAsset mrHoppySerene = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "HoppySerene"));
            SetMutationRule(mrHoppySerene, "hoppy", "calm_leaf", "serene", 0.2f);
            MutationRuleAsset mrFlamingSugared = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "FlamingSugared"));
            SetMutationRule(mrFlamingSugared, "flaming", "candy_rind", "sugared", 0.15f);
            MutationRuleAsset mrFlamingChaotic = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "FlamingChaotic"));
            SetMutationRule(mrFlamingChaotic, "flaming", "storm_salt", "chaotic", 0.3f);
            MutationRuleAsset mrMunchiesHeavyLidded = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "MunchiesHeavyLidded"));
            SetMutationRule(mrMunchiesHeavyLidded, "munchies", "drowse_nectar", "heavy_lidded", 0.2f);
            MutationRuleAsset mrMunchiesEuphoric = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "MunchiesEuphoric"));
            SetMutationRule(mrMunchiesEuphoric, "munchies", "glow_cap", "euphoric", 0.25f);
            MutationRuleAsset mrMunchiesFuzzy = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "MunchiesFuzzy"));
            SetMutationRule(mrMunchiesFuzzy, "munchies", "fuzz_fig", "fuzzy", 0.15f);
            MutationRuleAsset mrDreamyVelvety = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "DreamyVelvety"));
            SetMutationRule(mrDreamyVelvety, "dreamy", "silk_petal", "velvety", 0.2f);
            MutationRuleAsset mrDreamyFoggy = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "DreamyFoggy"));
            SetMutationRule(mrDreamyFoggy, "dreamy", "murk_root", "foggy", 0.2f);
            MutationRuleAsset mrDreamyVelvetDust = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "DreamyVelvetDust"));
            SetMutationRule(mrDreamyVelvetDust, "dreamy", "velvet_dust", "velvety", 0.25f);
            MutationRuleAsset mrWiredStatic = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "WiredStatic"));
            SetMutationRule(mrWiredStatic, "wired", "static_herb", "static", 0.25f);
            MutationRuleAsset mrWiredCrisp = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "WiredCrisp"));
            SetMutationRule(mrWiredCrisp, "wired", "bright_bark", "crisp", 0.2f);
            MutationRuleAsset mrWiredSerene = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "WiredSerene"));
            SetMutationRule(mrWiredSerene, "wired", "chant_seed", "serene", 0.15f);
            MutationRuleAsset mrBigHeadSparkling = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "BigHeadSparkling"));
            SetMutationRule(mrBigHeadSparkling, "big_head", "spark_seed", "sparkling", 0.15f);
            MutationRuleAsset mrHoppySugared = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "HoppySugared"));
            SetMutationRule(mrHoppySugared, "hoppy", "honey_glaze", "sugared", 0.15f);
            MutationRuleAsset mrNeonEuphoric = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "NeonEuphoric"));
            SetMutationRule(mrNeonEuphoric, "neon_glow", "amber_drop", "euphoric", 0.2f);
            // Wave B daily-ingredient chains (depth 1) and second-depth rules (depth 2 reachable:
            // hoppy+soda->anti_gravity then anti_gravity+donuts->explosive; munchies+donuts->
            // shrinking then shrinking+soda->anti_gravity; dreamy+flu_medicine->shrinking).
            MutationRuleAsset mrHoppySoda = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "HoppySoda"));
            SetMutationRule(mrHoppySoda, "hoppy", "soda", "anti_gravity", 0.25f);
            MutationRuleAsset mrMunchiesDonuts = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "MunchiesDonuts"));
            SetMutationRule(mrMunchiesDonuts, "munchies", "donuts", "shrinking", 0.25f);
            MutationRuleAsset mrFlamingGasoline = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "FlamingGasoline"));
            SetMutationRule(mrFlamingGasoline, "flaming", "gasoline", "explosive", 0.30f);
            MutationRuleAsset mrDreamyFlu = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "DreamyFlu"));
            SetMutationRule(mrDreamyFlu, "dreamy", "flu_medicine", "shrinking", 0.20f);
            MutationRuleAsset mrAntiGravityDonuts = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "AntiGravityDonuts"));
            SetMutationRule(mrAntiGravityDonuts, "anti_gravity", "donuts", "explosive", 0.30f);
            MutationRuleAsset mrShrinkingSoda = LoadOrCreate<MutationRuleAsset>(CorePath("MutationRules", "ShrinkingSoda"));
            SetMutationRule(mrShrinkingSoda, "shrinking", "soda", "anti_gravity", 0.20f);
            // Storylet cooldownTicks is in TICKS (24 ticks = 1 day): 36-72 ticks = 1.5-3 days for the
            // repeatable side stories; -1 = once ever (Side03/08/09/12).
            StoryletAsset slSide01 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side01"));
            SetStorylet(slSide01, "side_01", new[] { "day>=3", "sites>=1" }, 48, 10, new[] { "dirty:+80", "alt:respect:+2" });
            StoryletAsset slSide02 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side02"));
            SetStorylet(slSide02, "side_02", new[] { "day>=5", "sites>=2", "crisis_resolved>=1" }, 48, 12, new[] { "clean:+150", "alt:dirty:+60" });
            StoryletAsset slSide03 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side03"));
            SetStorylet(slSide03, "side_03", new[] { "controls>=1" }, -1, 20, new[] { "dirty:+120", "heat:+5", "alt:respect:+3" });
            StoryletAsset slSide04 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side04"));
            SetStorylet(slSide04, "side_04", new[] { "day>=7", "dirty>=500" }, 72, 15, new[] { "clean:+200", "audit:+5", "alt:heat:+10" });
            StoryletAsset slSide05 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side05"));
            SetStorylet(slSide05, "side_05", new[] { "evidence>=4" }, 48, 18, new[] { "dirty:+200", "evidence:ev_09", "alt:respect:+2" });
            StoryletAsset slSide06 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side06"));
            SetStorylet(slSide06, "side_06", new[] { "shells>=1" }, 48, 16, new[] { "dirty:+150", "alt:audit:-5" });
            StoryletAsset slSide07 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side07"));
            SetStorylet(slSide07, "side_07", new[] { "lieutenant:connector" }, 72, 14, new[] { "dirty:+100", "morale:+5", "alt:respect:+2" });
            StoryletAsset slSide08 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side08"));
            SetStorylet(slSide08, "side_08", new[] { "trait:green_thumb" }, -1, 12, new[] { "units:herb:+3", "alt:dirty:+50" });
            StoryletAsset slSide09 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side09"));
            SetStorylet(slSide09, "side_09", new[] { "nemesis_defeated>=1" }, -1, 22, new[] { "respect:+5", "dirty:+150", "alt:clean:+100" });
            StoryletAsset slSide10 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side10"));
            SetStorylet(slSide10, "side_10", new[] { "day>=10", "heat_any>=40" }, 36, 17, new[] { "clean:+120", "heat:-10", "alt:dirty:+80" });
            StoryletAsset slSide11 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side11"));
            SetStorylet(slSide11, "side_11", new[] { "evidence>=12", "shells>=1" }, 48, 19, new[] { "clean:+250", "alt:respect:+4" });
            StoryletAsset slSide12 = LoadOrCreate<StoryletAsset>(CorePath("Storylets", "Side12"));
            SetStorylet(slSide12, "side_12", new[] { "finale" }, -1, 25, new[] { "dirty:+200", "respect:+5", "alt:clean:+100" });
            NemesisAsset nmNem01 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem01"));
            SetNemesis(nmNem01, "nem_01", "kingpin", "Don Marchetti", "skimmer", "ashford", "Old-money kingpin of Ashford; takes his cut off the top.");
            NemesisAsset nmNem02 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem02"));
            SetNemesis(nmNem02, "nem_02", "fixer", "Sylvia Vane", "grudge_keeper", "city_b", "A fixer in Red Mesa who never forgets a slight.");
            NemesisAsset nmNem03 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem03"));
            SetNemesis(nmNem03, "nem_03", "butcher", "Big Earl", "snitch", "millport", "Runs the docks in Millport and talks to anyone who pays.");
            NemesisAsset nmNem04 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem04"));
            SetNemesis(nmNem04, "nem_04", "ghost", "The Ghost", "coup_plotter", "st_jude", "Nobody has seen the Ghost of St. Jude — but the parish plots.");
            NemesisAsset nmNem05 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem05"));
            SetNemesis(nmNem05, "nem_05", "warden", "Warden Kroll", "kingmaker", "timberline", "The Warden brokers power for the rival crews in Timberline.");
            NemesisAsset nmNem06 = LoadOrCreate<NemesisAsset>(CorePath("Nemeses", "Nem06"));
            SetNemesis(nmNem06, "nem_06", "heiress", "Heiress Calloway", "cold_blooded", "new_york", "Old money in New York; impossible to rattle, hard to strike.");

            // ------------------------------------------------------------------ playable characters (narrative update: 20 mains, story-bible sections 4-6)
            List<PlayableCharacterAsset> characterAssets = new List<PlayableCharacterAsset>();
            characterAssets.Add(AddCharacter("MacTulley", new PlayableCharacterData {
                id = "mac_tulley", displayName = "Cormac \"Mac\" Tulley", shortName = "Mac",
                roleTag = "The Still Hand", age = 47, pronoun = "he/him",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "ashford", tier = 1,
                standingBand = "Bottom 10%", standingLine = "out last week after seven years; $12 and a suit that no longer fits", skill = "Still-master (trade-trained, rusty)",
                boonId = "still_hand", boonName = "Still Hand", boonText = "Pour/shake minigame window 15% wider; starts with one bottle of the old O'Kane wash.",
                bondName = "Bridie O'Kane", bondCityId = "ashford", secret = "Kessler's office arranged the raid to make an example of the O'Kanes; Siobhan knew and let him go. He is back for the signature on the order.",
                bondId = "bridie_okane", bondIsPlayable = true, bondDisplayName = "Bridie O'Kane", bondModelKey = "Char_bridie_okane", bondGlance = "She knows the raid that took him",
                bio = "Grew up two doors from the alley still behind The Rusty Spur and gave seven years to a raid that needed a name. He came home to a changed Ashford, his mother's copper pot, and one question: whose signature is on the order.", voiceLine = "The wash doesn't care who I was. It cares what I did last."
            }));
            characterAssets.Add(AddCharacter("BridieOkane", new PlayableCharacterData {
                id = "bridie_okane", displayName = "Bridie O'Kane", shortName = "Bridie",
                roleTag = "The Golden Distiller", age = 23, pronoun = "she/her",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "ashford", tier = 1,
                standingBand = "Top 10%", standingLine = "Siobhan's youngest granddaughter: doctorate, trust fund, lab with her name on the door", skill = "World-class on paper (chemistry), untested — never poured a bottle for anyone not paid to drink it",
                boonId = "chemists_palette", boonName = "Chemist's Palette", boonText = "Product quality +10%; the still names every recipe variant at a glance (proposal).",
                bondName = "Griff Doyle", bondCityId = "ashford", secret = "The recipe book's last page is a partnership clause with the old Underlord; Bridie is heir to the original wash.",
                bondId = "griff_doyle", bondIsPlayable = false, bondDisplayName = "Griff Doyle", bondModelKey = "Char_griff_doyle", bondGlance = "The cousin who really runs her still",
                bio = "The O'Kane family's crown jewel, back from Cambridge with a chemistry doctorate and a thesis nobody saw her bench-test. Siobhan says the only way to inherit the chair is to build something with her own hands, so Bridie has chosen the alley behind The Rusty Spur.", voiceLine = "Show me the wash and I'll show you the ester profile — then we'll see who's been reading their own labels."
            }));
            characterAssets.Add(AddCharacter("TessaMaeKeenan", new PlayableCharacterData {
                id = "tessa_mae_keenan", displayName = "Tessa Mae Keenan", shortName = "Tessa",
                roleTag = "The Strip Bartender", age = 31, pronoun = "she/her",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "city_b", tier = 2,
                standingBand = "Bottom 10%", standingLine = "eleven weeks behind on rent, living in her sedan behind the Starlite with her six-year-old", skill = "Bartender's memory — reads faces, remembers tabs, measures by wrist",
                boonId = "regulars", boonName = "Regulars", boonText = "Shows customer budget/preference on approach (proposal); day sales +10%; starts with +10 Respect.",
                bondName = "Rosie Quintero", bondCityId = "city_b", secret = "Her mother was Céleste's favourite dealer; she holds an old marker on the Queen, never called.",
                bondId = "rosie_quintero", bondIsPlayable = false, bondDisplayName = "Rosie Quintero", bondModelKey = "Char_rosie_quintero", bondGlance = "Her old partner-in-shifts; keeps her daughter",
                bio = "O'Kane on her mother's side and Red Mesa on her tongue: ten years pouring on the Strip, a bar's books kept in her head, and a till she never owned ten percent of. Back on the Strip to open her own place with no credit, a kid in the back booth, and a head full of what people want before they ask.", voiceLine = "You'll have the usual — I remember what you drink before you do."
            }));
            characterAssets.Add(AddCharacter("RozKavanagh", new PlayableCharacterData {
                id = "roz_kavanagh", displayName = "Rosalind \"Roz\" Kavanagh", shortName = "Roz",
                roleTag = "The Dockman's Daughter", age = 44, pronoun = "she/her",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "millport", tier = 4,
                standingBand = "Middle", standingLine = "a union pension, a ridge house, a reputation that survives", skill = "Trade — accounting, shipping, union hall",
                boonId = "the_clipboard", boonName = "The Clipboard", boonText = "Site buyouts cost 10% less; information from city fixers costs 25% less.",
                bondName = "Hattie Brennan", bondCityId = "millport", secret = "Original pension books in her coat lining.",
                bondId = "hattie_brennan", bondIsPlayable = false, bondDisplayName = "Hattie Brennan", bondModelKey = "Char_hattie_brennan", bondGlance = "The steward who trained her",
                bio = "O'Kane's Millport shipping clerk for ten years, she kept the corridor's crates moving through Local 312 until she found the pension skim ran through her own family. Exiled to rail accounts, she is back on the waterfront with a clipboard and a bus ticket.", voiceLine = "I don't want a favour, I want a manifest that adds up."
            }));
            characterAssets.Add(AddCharacter("DesmondOkane", new PlayableCharacterData {
                id = "desmond_okane", displayName = "Desmond \"Dess\" O'Kane", shortName = "Dess",
                roleTag = "The Prodigal Grandson", age = 29, pronoun = "he/him",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "st_jude", tier = 3,
                standingBand = "Upper", standingLine = "the O'Kane name, a good education, and a bus ticket home to a requiem", skill = "Trained (seminary: languages, persuasion, reading people)",
                boonId = "confessional", boonName = "Confessional", boonText = "Respect gains +25%; Charm gates cost one rung less.",
                bondName = "Simone Beaumont", bondCityId = "st_jude", secret = "His father did not die in a card game. He died carrying a copy of the Caldera Charter back from the riverboat.",
                bondId = "simone_beaumont", bondIsPlayable = true, bondDisplayName = "Simone Beaumont", bondModelKey = "Char_simone_beaumont", bondGlance = "The heiress who reads ledgers",
                bio = "Siobhan's grandson, sent to a seminary in St. Louis after his father died in the Caldera mess. He left two years short of vows and came back to the Parish for a requiem with the family's sins by heart and one question about his father.", voiceLine = "Let us begin with the thing you least want to say out loud."
            }));
            characterAssets.Add(AddCharacter("JulesCorrigan", new PlayableCharacterData {
                id = "jules_corrigan", displayName = "Julian \"Jules\" Corrigan", shortName = "Jules",
                roleTag = "The Campus Wholesaler", age = 58, pronoun = "he/him",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "cedar_crest", tier = 3,
                standingBand = "Middle", standingLine = "a modest house, the van, fifteen years of clean books", skill = "Trade — salesman's patter, thirty years of it",
                boonId = "frat_route", boonName = "Frat Route", boonText = "Night sales +10%; starts with a crate of bourbon and one known customer.",
                bondName = "Gwen Corrigan", bondCityId = "cedar_crest", secret = "He has the bank slips showing the freeze was a Kessler office set-up.",
                bondId = "gwen_corrigan", bondIsPlayable = false, bondDisplayName = "Gwen Corrigan", bondModelKey = "Char_gwen_corrigan", bondGlance = "His ex-wife, the bookstore",
                bio = "The O'Kanes' man in the college town for fifteen years after thirty years selling party bottles to fraternities. A new family bookkeeper found a rounding error and froze everything he had; he is back with one van, one loyal driver, and a memory for what every club president still owes him.", voiceLine = "Fifteen years of clean books in this town — and I still never had to sell a lie, just a bottle."
            }));
            characterAssets.Add(AddCharacter("HartWinslow", new PlayableCharacterData {
                id = "hart_winslow", displayName = "Hartley \"Hart\" Winslow", shortName = "Hart",
                roleTag = "The Old Lion", age = 70, pronoun = "he/him",
                familyId = "okane", familyDisplay = "O'Kane", mainScheme = MoneyScheme.Alcohol,
                homeProductId = "bourbon", startCityId = "caldera", tier = 5,
                standingBand = "Top 10%", standingLine = "a townhouse on the square, a Rolodex of every favour, a name that still opens doors", skill = "World-class (law, statehouse politics, knowing who holds the paper)",
                boonId = "courtroom_read", boonName = "Courtroom Read", boonText = "Bribes and civic-pillar favours cost 15% less; starts with 20 Respect.",
                bondName = "Lavinia Cross", bondCityId = "caldera", secret = "The sealed exhibit is the original Caldera transfer order with Kessler's signature.",
                bondId = "lavinia_cross", bondIsPlayable = false, bondDisplayName = "Lavinia Cross", bondModelKey = "Char_lavinia_cross", bondGlance = "The court reporter who typed his trial",
                bio = "The O'Kanes' lawyer at the statehouse for thirty years, till a manufactured audit and eighteen months in minimum security took his licence. Back in the capital with a bus ticket and a suit, he still knows how to walk into a room and know who is lying.", voiceLine = "Your Honour, let's not pretend either of us has to be told who holds the paper."
            }));
            characterAssets.Add(AddCharacter("DashBeaumont", new PlayableCharacterData {
                id = "dash_beaumont", displayName = "Dashiell \"Dash\" Beaumont", shortName = "Dash",
                roleTag = "The Crown Prince", age = 34, pronoun = "he/him",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "city_b", tier = 2,
                standingBand = "Top 10%", standingLine = "Céleste's eldest son; doors open, allowance stopped", skill = "World-class card prodigy; charm; never told no",
                boonId = "cold_deck", boonName = "Cold Deck", boonText = "Spot-the-Tell windows 15% more forgiving; starts with $100 and +10 Heat.",
                bondName = "Connie Duchamp", bondCityId = "caldera", secret = "Exile was Kessler's idea; his captain, Rollo Manning, bankrupted his card room.",
                bondId = "connie_duchamp", bondIsPlayable = true, bondDisplayName = "Connie Duchamp", bondModelKey = "Char_connie_duchamp", bondGlance = "The cage boss who reads his numbers",
                bio = "Born with a perfect memory for cards and a trust fund for everything else. With Céleste ill and his allowance stopped, he is back on the Strip with a bus ticket and a debt to prove he is more than his mother's name.", voiceLine = "Every table's a stage, sweetheart — I just need the house to deal me in again."
            }));
            characterAssets.Add(AddCharacter("SimoneBeaumont", new PlayableCharacterData {
                id = "simone_beaumont", displayName = "Simone Beaumont", shortName = "Simone",
                roleTag = "The Boat Queen's Daughter", age = 26, pronoun = "she/her",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "st_jude", tier = 3,
                standingBand = "Top 10%", standingLine = "her late father's riverboat gaming floor, a house in the Parish, and a name the gentry still answers to", skill = "World-class — cash cages, riverboat gaming, reading old money",
                boonId = "river_markers", boonName = "River Markers", boonText = "Starts at 25 Respect; Charm gates cost 10% less.",
                bondName = "Desmond O'Kane", bondCityId = "st_jude", secret = "The bill of sale carries Clive Barrowman's initials in the margin.",
                bondId = "desmond_okane", bondIsPlayable = true, bondDisplayName = "Desmond O'Kane", bondModelKey = "Char_desmond_okane", bondGlance = "The seminarian who knows the Parish",
                bio = "Céleste's late brother's daughter, raised on the riverboats and trained to count a cash cage before she could drive. The state seized the boat and sold it out from under her; she is back in the Parish with a head full of markers and a bill of sale she intends to tear up.", voiceLine = "Sweetheart, I've counted the cage at this house before you were old enough to sign for the markers."
            }));
            characterAssets.Add(AddCharacter("LornaBouchard", new PlayableCharacterData {
                id = "lorna_bouchard", displayName = "Lorna \"Lucky\" Bouchard", shortName = "Lucky",
                roleTag = "The River Rat", age = 19, pronoun = "she/her",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "millport", tier = 4,
                standingBand = "Bottom 10%", standingLine = "a duffel and her father's deck", skill = "Raw prodigy — six-deck count, a wrist that deals seconds",
                boonId = "second_deal", boonName = "Second Deal", boonText = "Card Stack window +15%; chips sell +10%.",
                bondName = "Et Landry", bondCityId = "millport", secret = "She holds the original riverboat licence.",
                bondId = "et_landry", bondIsPlayable = false, bondDisplayName = "Et Landry", bondModelKey = "Char_et_landry", bondGlance = "The croupier who taught her father",
                bio = "Raised in the wash and noise of the St. Jude riverboats, she could count a six-deck shoe before she could ride a bike. After her croupier father drowned, she went on the road with his deck and a duffel bag, chasing the old croupier who taught him.", voiceLine = "The cards don't care how I look, they just tell me what they're doing — and they talk."
            }));
            characterAssets.Add(AddCharacter("EzraColton", new PlayableCharacterData {
                id = "ezra_colton", displayName = "Ezra \"Preacher\" Colton", shortName = "Preacher",
                roleTag = "The Banned Bookmaker", age = 62, pronoun = "he/him",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "timberline", tier = 1,
                standingBand = "Middle", standingLine = "a warm room, a little truck, a reputation as the best oddsman in the hills", skill = "Trade — odds, sports, reading a whole room's tells",
                boonId = "long_odds", boonName = "Long Odds", boonText = "Night sales +10%; a lucky token (one free retry of a failed minigame/day) (proposal).",
                bondName = "Ruthie Callahan", bondCityId = "timberline", secret = "He kept the Commission's election ledger — the real reason he was banned — under the feed-store cellar.",
                bondId = "ruthie_callahan", bondIsPlayable = false, bondDisplayName = "Ruthie Callahan", bondModelKey = "Char_ruthie_callahan", bondGlance = "The feed-store owner",
                bio = "Ezra ran the biggest sports book in the corridor out of a Red Mesa motel until the Commission shut it down over a statehouse election. He chose a mountain town with one traffic light, and has run a quiet poker game in the back of a feed store ever since.", voiceLine = "Take your time, partner. The odds aren't going anywhere."
            }));
            characterAssets.Add(AddCharacter("NickyTrevino", new PlayableCharacterData {
                id = "nicky_trevino", displayName = "Nicolette \"Nicky\" Trevino", shortName = "Nicky",
                roleTag = "The Poker Society Fixer", age = 38, pronoun = "she/her",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "cedar_crest", tier = 3,
                standingBand = "Middle", standingLine = "a neat condo near campus, a \"consulting\" invoice, a name for the best nights", skill = "Trade — event planning, odds-setting, reading a room of young men with money",
                boonId = "tell", boonName = "Tell", boonText = "Spot-the-Tell windows 15% wider; dialogue tells hinted (proposal).",
                bondName = "Beck Shore", bondCityId = "cedar_crest", secret = "The list includes half the college trustees and Kessler's own lawyer.",
                bondId = "beck_shore", bondIsPlayable = false, bondDisplayName = "Beck Shore", bondModelKey = "Char_beck_shore", bondGlance = "The student host who runs her games",
                bio = "The Beaumonts' event coordinator in the college town, she ran underground poker nights for fraternities and young money until a campus scandal made her the fall girl. She is back because the students with the deepest pockets never left.", voiceLine = "Everything's a negotiation, sweetheart — even the part where you think you're leaving."
            }));
            characterAssets.Add(AddCharacter("ConnieDuchamp", new PlayableCharacterData {
                id = "connie_duchamp", displayName = "Constance \"Connie\" Duchamp", shortName = "Connie",
                roleTag = "The Cage Boss", age = 55, pronoun = "she/her",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "caldera", tier = 5,
                standingBand = "Upper", standingLine = "thirty years of cage money, a house off the square, a count to carry across a room", skill = "World-class — cash cages, card counts, odds",
                boonId = "cage_sense", boonName = "Cage Sense", boonText = "House-edge scheme income +10%; Click/Sort windows +10%.",
                bondName = "Sylvie Marchand", bondCityId = "caldera", secret = "She knows Rollo Manning is Kessler's mole in the Beaumonts.",
                bondId = "sylvie_marchand", bondIsPlayable = false, bondDisplayName = "Sylvie Marchand", bondModelKey = "Char_sylvie_marchand", bondGlance = "The bank teller's daughter",
                bio = "Beaumont's cage boss and a card-counter who counted herself out of poverty. She reported a discrepancy between the count and Céleste's numbers and was banned from every Red Mesa table for it; now she runs the family's capital card room, harder and colder.", voiceLine = "I don't guess. I count the shoe, the room, and you."
            }));
            characterAssets.Add(AddCharacter("MiloFang", new PlayableCharacterData {
                id = "milo_fang", displayName = "Milo Fang", shortName = "Milo",
                roleTag = "The Bet-Taker", age = 21, pronoun = "he/him",
                familyId = "beaumont", familyDisplay = "Beaumont", mainScheme = MoneyScheme.Gambling,
                homeProductId = "chips", startCityId = "new_york", tier = 6,
                standingBand = "Bottom 10%", standingLine = "$50 clean, a duffel, his old bed behind the dryers", skill = "Street odds — numbers, odds, a memory for who owes what",
                boonId = "bookies_ear", boonName = "Bookie's Ear", boonText = "World feed reveals extra intel daily (proposal); night sales +10%.",
                bondName = "Romy Fang", bondCityId = "new_york", secret = "The original ledger shows Aurelius Kane's own hand in the twenty-year-old theft.",
                bondId = "romy_fang", bondIsPlayable = false, bondDisplayName = "Romy Fang", bondModelKey = "Char_romy_fang", bondGlance = "His sister, the laundry",
                bio = "The Beaumonts' runner in the old neighbourhood, Milo took bets from the Commission's own clerks and got caught with the wrong ledger. He was sent home to New York with $50 and a smile by the same people who once paid him to stand on the corner.", voiceLine = "Two-to-one the house blinks first — and I'll give you better odds than that."
            }));
            characterAssets.Add(AddCharacter("WrenHalloran", new PlayableCharacterData {
                id = "wren_halloran", displayName = "Wren Halloran", shortName = "Wren",
                roleTag = "The Heir Apparent", age = 25, pronoun = "she/her",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "timberline", tier = 1,
                standingBand = "Top 10%", standingLine = "Maeve's chosen granddaughter: botany degree, trust fund, bunker leased in her name", skill = "World-class (botany, pedigree, a grower's eye)",
                boonId = "botany_degree", boonName = "Botany Degree", boonText = "Harvested herb quality +10%; starts knowing one extra Bud recipe.",
                bondName = "Tansy Halloran", bondCityId = "timberline", secret = "Her own mother, Briar, signed the lease on Kessler's instruction.",
                bondId = "tansy_halloran", bondIsPlayable = false, bondDisplayName = "Tansy Halloran", bondModelKey = "Char_tansy_halloran", bondGlance = "Her cousin and apprentice",
                bio = "The valley's golden grandchild, groomed since childhood to run the green family, came back from a year abroad to find the north bunker raided and her name on a lease she never signed. Maeve says she is back to be the heir; Wren says she is back for her greenhouse.", voiceLine = "It's a simple plant — if you'd stop explaining it to me and let me show you the root structure."
            }));
            characterAssets.Add(AddCharacter("JoeTeller", new PlayableCharacterData {
                id = "joe_teller", displayName = "Josiah \"Joe\" Teller", shortName = "Joe",
                roleTag = "The Old Grower", age = 66, pronoun = "he/him",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "ashford", tier = 1,
                standingBand = "Lower", standingLine = "a bad back, a rented room, a county record; the mountain treats him as a relic", skill = "Rusty trade — four decades growing; knows every forgotten room in Ashford",
                boonId = "the_old_rooms", boonName = "The Old Rooms", boonText = "Grow-site purchases cost 10% less; starts with one free grow-room upgrade.",
                bondName = "Abel Teller", bondCityId = "ashford", secret = "The dairy-cellar seed vault holds the original Halloran strain, older than \"Heartland Green\".",
                bondId = "abel_teller", bondIsPlayable = false, bondDisplayName = "Abel Teller", bondModelKey = "Char_abel_teller", bondGlance = "His grandson, the laundry boy",
                bio = "An old Halloran grower from the first bunker days, Joe did a stretch for the Ashford Nine bust. He is back after twelve years with a bad back and an encyclopedic knowledge of every forgotten room in town where a quiet grow could start again.", voiceLine = "There's a room behind every wall in this town, kid. I just happen to remember where they all are."
            }));
            characterAssets.Add(AddCharacter("InesMontoya", new PlayableCharacterData {
                id = "ines_montoya", displayName = "Ines Montoya", shortName = "Ines",
                roleTag = "The Dockside Chemist", age = 36, pronoun = "she/her",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "millport", tier = 4,
                standingBand = "Bottom 10%", standingLine = "no savings, a voided contract, a bruised arm", skill = "Extraction chemist; no credential that transfers",
                boonId = "chemists_kit", boonName = "Chemist's Kit", boonText = "First batch of any recipe gains +1 quality tier; starts with a free lab-kit upgrade.",
                bondName = "Trix Salazar", bondCityId = "millport", secret = "Her Legend-batch formula; the Triad's lab runs the stolen notes.",
                bondId = "trix_salazar", bondIsPlayable = false, bondDisplayName = "Trix Salazar", bondModelKey = "Char_trix_salazar", bondGlance = "The crane operator with the keys",
                bio = "Halloran's lab chemist, Ines ran the extraction lab in a Millport container yard until the Red Lotus Triad bought the yard and made her redundant. She is back at the docks with one lab kit, a grudge, and people who still owe her favours.", voiceLine = "Give me a container, a power line and an hour — I'll name it when it works."
            }));
            characterAssets.Add(AddCharacter("SyMcAllister", new PlayableCharacterData {
                id = "sy_mcallister", displayName = "Silas \"Sy\" McAllister", shortName = "Sy",
                roleTag = "The Bunker Runner", age = 61, pronoun = "he/him",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "timberline", tier = 1,
                standingBand = "Lower", standingLine = "a trailer at the foot of the pass, a bad knee and a county record for a raid he was only driving through", skill = "Rusty trade — mountain guide, tracker, twenty years of pass runs",
                boonId = "pass_runner", boonName = "Pass Runner", boonText = "Convoys and travel take 1 tick less (minimum 1); smuggling risk −10%.",
                bondName = "Tam Weir", bondCityId = "timberline", secret = "The old smugglers' tunnel under the pass is still open — Sy can move anything anywhere.",
                bondId = "tam_weir", bondIsPlayable = false, bondDisplayName = "Tam Weir", bondModelKey = "Char_tam_weir", bondGlance = "The Last Chance's owner",
                bio = "A mountain guide and ex-militia tracker who ran grow crates over the snowbound pass for twenty years. Charged as the mastermind of a raid he was only driving through, he did four years in county while the real owners stayed warm.", voiceLine = "Road's closed by the pass, they say. Never been a road yet that couldn't be walked."
            }));
            characterAssets.Add(AddCharacter("PriyaRaman", new PlayableCharacterData {
                id = "priya_raman", displayName = "Priya Raman", shortName = "Priya",
                roleTag = "The Disgraced Professor", age = 33, pronoun = "she/her",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "cedar_crest", tier = 3,
                standingBand = "Upper", standingLine = "a tenure-track lab, a good address, a bright future — until the college took it all back", skill = "World-class (biochemistry; a published researcher)",
                boonId = "lab_method", boonName = "Lab Method", boonText = "Bonus effect / mutation chance +10% on new recipes; starts with one recipe card.",
                bondName = "Kiran Raman", bondCityId = "cedar_crest", secret = "Her original research shows how to make a batch that never loses quality — the \"amber notebook\" everyone is hunting.",
                bondId = "kiran_raman", bondIsPlayable = false, bondDisplayName = "Kiran Raman", bondModelKey = "Char_kiran_raman", bondGlance = "Her brother, the grad student",
                bio = "A young biochemist at Cedar Crest College whose lab was quietly shut down when her heirloom-botanical research stopped being funded. She went to the Hallorans for funding, got used as a scapegoat, and lost tenure; now she runs a tiny grow shop off-campus and waits for the university to blink.", voiceLine = "Your sample's contaminated, your syntax is sloppy, and those are the nicest things I'll say today."
            }));
            characterAssets.Add(AddCharacter("MoBaptiste", new PlayableCharacterData {
                id = "mo_baptiste", displayName = "Moreau \"Mo\" Baptiste", shortName = "Mo",
                roleTag = "The Pantry Chef", age = 49, pronoun = "he/him",
                familyId = "halloran", familyDisplay = "Halloran", mainScheme = MoneyScheme.Bud,
                homeProductId = "herb", startCityId = "new_york", tier = 6,
                standingBand = "Middle", standingLine = "good walk-up, lifelong trade, a name whispered in the right kitchens", skill = "Trade — botanist's palate, cook's hands",
                boonId = "rare_palate", boonName = "Rare Palate", boonText = "All products sell +10%; starts with a quality ingredient.",
                bondName = "Mel Osei", bondCityId = "new_york", secret = "Mo kept the Commission's kitchen books — the \"pantry ledger\" listing every payment Kessler took.",
                bondId = "mel_osei", bondIsPlayable = false, bondDisplayName = "Mel Osei", bondModelKey = "Char_mel_osei", bondGlance = "The garden lawyer",
                bio = "The Hallorans' East Coast pantry chef, Mo supplied the Commission's own kitchen and their private members' clubs. He carried a warning back to the mountain, was blamed for the leak, and sent home to New York with a bus ticket and a key to a closed community garden.", voiceLine = "You don't sell the green to a kitchen like that — you introduce it."
            }));

            // ------------------------------------------------------------------ balance config
            BalanceConfigAsset balance = LoadOrCreate<BalanceConfigAsset>(BalanceConfigPath);
            balance.config = new BalanceConfig();
            balance.config.startingCityId = "ashford"; // asset data value; Core code defaults to "" (first catalog city)
            EditorUtility.SetDirty(balance);

            // ------------------------------------------------------------------ dialogue TextAssets
            TextAsset recruitDarleneJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DialogueFolder + "/recruit_darlene.json");
            TextAsset buyTheSpurJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DialogueFolder + "/buy_the_spur.json");
            // L2: recruit_rosa.json is authored by narrative (L2-02) and may land after this
            // seeder runs — register it when present, warn (never error) when it is missing.
            TextAsset recruitRosaJson = AssetDatabase.LoadAssetAtPath<TextAsset>(DialogueFolder + "/recruit_rosa.json");
            // L3: the five scheme-recruit trees are authored by narrative — register each one that
            // exists as a TextAsset; warn (never error) for the ones that are not imported yet.
            string[] schemeRecruitJsonNames = { "recruit_mick", "recruit_june", "recruit_tobias", "recruit_lena", "recruit_vivian" };
            List<TextAsset> schemeRecruitJson = new List<TextAsset>();
            for (int i = 0; i < schemeRecruitJsonNames.Length; i++)
            {
                TextAsset tree = AssetDatabase.LoadAssetAtPath<TextAsset>(DialogueFolder + "/" + schemeRecruitJsonNames[i] + ".json");
                if (tree != null) schemeRecruitJson.Add(tree);
                else Debug.LogWarning("[CoreDataSeeder] " + schemeRecruitJsonNames[i] + ".json not imported yet; it will be registered on the next seed once the file exists.");
            }
            if (recruitDarleneJson == null)
            {
                Debug.LogError("[CoreDataSeeder] missing dialogue TextAsset at " + DialogueFolder + "/recruit_darlene.json");
                errors++;
            }
            if (buyTheSpurJson == null)
            {
                Debug.LogError("[CoreDataSeeder] missing dialogue TextAsset at " + DialogueFolder + "/buy_the_spur.json");
                errors++;
            }

            // ------------------------------------------------------------------ database
            GameDatabaseAsset db = LoadOrCreate<GameDatabaseAsset>(DatabasePath);
            db.balanceConfig = balance;
            db.cities = new List<CityAsset> { ashford, cityB, millport, stJude, timberline, cedarCrest, caldera, newYork };
            db.factions = new List<FactionAsset> { reds, ironHogs };
            db.underlinks = new List<UnderlinkAsset> { darlene, ace, tex, rosa, mick, june, tobias, lena, vivian };
            db.businessSites = new List<BusinessSiteAsset>
            {
                ashfordMotelHQ, ashfordSpur, ashfordDiner, ashfordHardware, ashfordCarWash, ashfordGrow, ashfordVapeKiosk, ashfordPackShop,
                ashfordShroomCellar, ashfordKitchenLab, ashfordPressRoom,
                citybHQ, citybBar, citybStore, citybMotel, redMesaCardRoom, redMesaClub, redMesaProtection, redMesaVapeKiosk,
                millportHQ, millportBar, millportStore, millportMotel, millportCardRoom, millportPackShop, millportProtection,
                stJudeHQ, stJudeProtection, stJudeClub,
                timberlineHQ, timberlinePackShop, timberlineVapeKiosk,
                cedarCrestHQ, cedarCrestClub, cedarCrestCardRoom,
                calderaHQ, calderaProtection, calderaCardRoom,
                newYorkHQ, newYorkClub, newYorkPackShop, newYorkProtection,
                ashfordChopShop, redMesaChopShop, millportChopShop
            };
            db.businesses = new List<BusinessAsset>
            {
                rustySpur, diner, store, carWash, bar, motelHQ, motel, growOp, cardRoom, packShop, protection, vapeKiosk, club, chopShop,
                capsCellar, elixirLab, pressRoom
            };
            db.products = new List<ProductAsset> { bourbon, herb, chips, packs, envelopes, pods, tabs, parts, legendGreen, caps, elixir, blocks };
            db.ingredients = new List<IngredientAsset> { energyDrink, hotSauce, coughSyrup, pickleJuice, chiliHoney, seedClone, bloomTonic, blueLotus, ghostPepper, copperSulfate, honeyResin, mushroomCap, ingMintShiver, ingEmberRoot, ingHushMoss, ingFizzPowder, ingCloudBerry, ingTicklePeel, ingDrowseNectar, ingCandyRind, ingClearRoot, ingJitterBean, ingGlowCap, ingSilkPetal, ingStaticHerb, ingStormSalt, ingCalmLeaf, ingBrightBark, ingSaneSage, ingFuzzFig, ingAmberDrop, ingVelvetDust, ingEmberFlake, ingFrostShard, ingHoneyGlaze, ingPipSeed, ingMurkRoot, ingSparkSeed, ingChantSeed, ingHushPowder, ingSoda, ingDonuts, ingFluMedicine, ingGasoline };
            db.effects = new List<EffectAsset> { bigHead, neonGlow, hoppy, flaming, munchies, dreamy, wired, fxSparkling, fxFoggy, fxGiggly, fxHeavyLidded, fxSugared, fxFocused, fxParanoid, fxEuphoric, fxMellow, fxFuzzy, fxCrisp, fxLucid, fxFiery, fxFrosty, fxVelvety, fxChaotic, fxSerene, fxStatic, fxAntiGravity, fxShrinking, fxExplosive };
            db.dialogueJsonFiles = new List<TextAsset>();
            if (recruitDarleneJson != null) db.dialogueJsonFiles.Add(recruitDarleneJson);
            if (buyTheSpurJson != null) db.dialogueJsonFiles.Add(buyTheSpurJson);
            if (recruitRosaJson != null) db.dialogueJsonFiles.Add(recruitRosaJson);
            for (int i = 0; i < schemeRecruitJson.Count; i++) db.dialogueJsonFiles.Add(schemeRecruitJson[i]);
            db.routes = new List<RouteAsset> { toCityB, toAshford };
            db.mutationRules = new List<MutationRuleAsset> { flamingGhost, munchiesMushroom, hoppyBlueLotus, mrBigHeadFrosty, mrBigHeadFiery, mrBigHeadMellow, mrNeonSparkling, mrNeonFoggy, mrNeonParanoid, mrHoppyGiggly, mrHoppySerene, mrFlamingSugared, mrFlamingChaotic, mrMunchiesHeavyLidded, mrMunchiesEuphoric, mrMunchiesFuzzy, mrDreamyVelvety, mrDreamyFoggy, mrDreamyVelvetDust, mrWiredStatic, mrWiredCrisp, mrWiredSerene, mrBigHeadSparkling, mrHoppySugared, mrNeonEuphoric, mrHoppySoda, mrMunchiesDonuts, mrFlamingGasoline, mrDreamyFlu, mrAntiGravityDonuts, mrShrinkingSoda };
            db.traits = new List<TraitAsset> { greenThumb, coolHand, foilThumb, heavyHand, steadyHands, silverTongue };
            db.storylets = new List<StoryletAsset> { slSide01, slSide02, slSide03, slSide04, slSide05, slSide06, slSide07, slSide08, slSide09, slSide10, slSide11, slSide12 };
            db.nemeses = new List<NemesisAsset> { nmNem01, nmNem02, nmNem03, nmNem04, nmNem05, nmNem06 };
            db.crises = new List<CrisisAsset>(crisisAssets);
            db.playableCharacters = characterAssets;
            db.vehicles = new List<VehicleAsset> { sedan };
            EditorUtility.SetDirty(db);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // ------------------------------------------------------------------ verify what the game will actually see
            WorldCatalog catalog = db.BuildCatalog();
            BalanceConfig cfg = db.BuildBalanceConfig();
            errors += Validate(catalog, cfg);

            Debug.Log("[CoreDataSeeder] seeded: cities=" + catalog.cities.Count
                + " products=" + catalog.products.Count
                + " ingredients=" + catalog.ingredients.Count
                + " effects=" + catalog.effects.Count
                + " businesses=" + catalog.businesses.Count
                + " sites=" + catalog.sites.Count
                + " underlinks=" + catalog.underlinks.Count
                + " vehicles=" + catalog.vehicles.Count
                + " dialogues=" + catalog.dialogueTrees.Count
                + " factions=" + catalog.factions.Count
                + " routes=" + catalog.routes.Count
                + " traits=" + catalog.traits.Count
                + " mutations=" + catalog.mutationRules.Count
                + " crises=" + catalog.crises.Count
                + " storylets=" + catalog.storylets.Count
                + " nemeses=" + catalog.nemeses.Count
                + " characters=" + catalog.playableCharacters.Count
                + " errors=" + errors);
        }

        // ===================================================================== asset helpers

        private static IngredientAsset SetIngredient(IngredientAsset a, string id, string displayName, int cost, int valueAdd, int potency, string effectId, string colorHex, AudioClip pourSfx)
        {
            a.id = id;
            a.displayName = displayName;
            a.cost = cost;
            a.valueAdd = valueAdd;
            a.potency = potency;
            a.effectId = effectId;
            a.liquidColor = Hex(colorHex);
            if (pourSfx != null) a.pourSfx = pourSfx;
            // Order layer (pour order): reset every seed; reaction pairs are assigned in SetReaction below.
            a.reactionPartnerId = "";
            a.reactionBonusValue = 0;
            EditorUtility.SetDirty(a);
            return a;
        }

        /// <summary>Order-sensitive mixing reaction pair: `a` poured directly before `partnerId` adds bonus to the batch value (negative = clash).</summary>
        private static void SetReaction(IngredientAsset a, string partnerId, int bonus)
        {
            a.reactionPartnerId = partnerId ?? "";
            a.reactionBonusValue = bonus;
            EditorUtility.SetDirty(a);
        }

        private static BusinessAsset SetBusiness(BusinessAsset a, string id, string displayName, string kind, int askPrice, int launderPerDay, int respectReqCharm, int intimidateDiscount, int heatOnIntimidate, MoneyScheme scheme)
        {
            a.id = id;
            a.displayName = displayName;
            a.kind = kind;
            a.askPrice = askPrice;
            a.launderPerDay = launderPerDay;
            a.respectReqCharm = respectReqCharm;
            a.intimidateDiscount = intimidateDiscount;
            a.heatOnIntimidate = heatOnIntimidate;
            a.scheme = scheme;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static UnderlinkAsset SetSchemeProducer(UnderlinkAsset a, string id, string displayName, int competence, string dialogueTreeId, string productId, int wagePerDay, string traitId, string productionSiteKind)
        {
            a.id = id;
            a.displayName = displayName;
            a.factionId = "";
            a.aggression = 0;
            a.greed = 0;
            a.competence = competence;
            a.dialogueTreeId = dialogueTreeId;
            a.bottlesPerDay = 4;
            a.bottleQuality = 0.95f;
            a.productionProductId = productId;
            a.wagePerDay = wagePerDay;
            a.traitId = traitId;
            a.productionSiteKind = productionSiteKind;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static TraitAsset SetTrait(TraitAsset a, string id, float chemistryMod)
        {
            a.id = id;
            a.loyaltyDeltaPerDay = 0;
            a.skimPercent = 0f;
            a.combatMod = 0f;
            a.chemistryMod = chemistryMod;
            a.snitchMultiplier = 0f;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static PlayableCharacterAsset AddCharacter(string assetName, PlayableCharacterData data)
        {
            PlayableCharacterAsset a = LoadOrCreate<PlayableCharacterAsset>(CorePath("PlayableCharacters", assetName));
            if (data != null && string.IsNullOrEmpty(data.modelKey)) data.modelKey = "Char_" + data.id;
            if (data != null && string.IsNullOrEmpty(data.bondDisplayName)) data.bondDisplayName = data.bondName;
            if (data != null && string.IsNullOrEmpty(data.bondModelKey) && !string.IsNullOrEmpty(data.bondId)) data.bondModelKey = "Char_" + data.bondId;
            a.CopyFrom(data);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static string CorePath(string folder, string name)
        {
            return CoreDataRoot + "/" + folder + "/" + name + ".asset";
        }

        private static EffectAsset SetEffect(string assetPath, string id, string displayName, float durationSec, float headScale, float glowEmission, float hopHeight)
        {
            EffectAsset a = LoadOrCreate<EffectAsset>(assetPath);
            a.id = id;
            a.displayName = displayName;
            a.durationSec = durationSec;
            a.headScale = headScale;
            a.glowEmission = glowEmission;
            a.hopHeight = hopHeight;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static StoryletAsset SetStorylet(StoryletAsset a, string id, string[] preconditions, int cooldownTicks, int priority, string[] worldEffects)
        {
            a.id = id;
            a.preconditions = new List<string>(preconditions ?? new string[0]);
            a.cooldownTicks = cooldownTicks;
            a.priority = priority;
            a.dialogueTreeId = "";
            a.worldEffects = new List<string>(worldEffects ?? new string[0]);
            EditorUtility.SetDirty(a);
            return a;
        }

        private static NemesisAsset SetNemesis(NemesisAsset a, string id, string archetypeId, string displayName, string traitId, string homeCityId, string description)
        {
            a.id = id;
            a.archetypeId = archetypeId;
            a.displayName = displayName;
            a.traitId = traitId;
            a.homeCityId = homeCityId;
            a.description = description;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static void SetPerk(BusinessAsset a, string perkId, float perkValue)
        {
            a.perkId = perkId;
            a.perkValue = perkValue;
            EditorUtility.SetDirty(a);
        }

        private static BusinessSiteAsset SetDistrict(BusinessSiteAsset a, string districtId)
        {
            a.districtId = districtId;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static MutationRuleAsset SetMutationRule(MutationRuleAsset a, string baseEffectId, string ingredientId, string resultingEffectId, float crazeWeight)
        {
            a.baseEffectId = baseEffectId;
            a.ingredientId = ingredientId;
            a.resultingEffectId = resultingEffectId;
            a.crazeWeight = crazeWeight;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static CrisisAsset SetCrisis(CrisisAsset a, string id, string title, string description, string choiceAText, string choiceBText,
            int aClean, int aDirty, int aHeat, int aAudit, int aMorale, int aIntegrity, int aUnits,
            int bClean, int bDirty, int bHeat, int bAudit, int bMorale, int bIntegrity, int bUnits)
        {
            CrisisData d = new CrisisData();
            d.id = id;
            d.title = title;
            d.description = description;
            d.choiceAText = choiceAText;
            d.choiceBText = choiceBText;
            d.choiceA = new CrisisEffect { cleanCash = aClean, dirtyCash = aDirty, heat = aHeat, auditHeat = aAudit, morale = aMorale, siteIntegrity = aIntegrity, unitLoss = aUnits };
            d.choiceB = new CrisisEffect { cleanCash = bClean, dirtyCash = bDirty, heat = bHeat, auditHeat = bAudit, morale = bMorale, siteIntegrity = bIntegrity, unitLoss = bUnits };
            a.data = d;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static BusinessSiteAsset SetSite(BusinessSiteAsset a, string siteId, string cityId, string kind, int incomePerTick, int integrityMax, bool isHQ, string sceneBindingId)
        {
            a.siteId = siteId;
            a.cityId = cityId;
            a.kind = kind;
            a.incomePerTick = incomePerTick;
            a.integrityMax = integrityMax;
            a.isHQ = isHQ;
            a.sceneBindingId = string.IsNullOrEmpty(sceneBindingId) ? siteId : sceneBindingId;
            EditorUtility.SetDirty(a);
            return a;
        }

        private static T LoadOrCreate<T>(string assetPath) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existing != null) return existing;
            EnsureFolder(FolderOf(assetPath));
            T created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, assetPath);
            return created;
        }

        private static string FolderOf(string assetPath)
        {
            int slash = assetPath.LastIndexOf('/');
            return slash > 0 ? assetPath.Substring(0, slash) : "Assets";
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) || AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Color Hex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c))
            {
                Debug.LogWarning("[CoreDataSeeder] bad hex colour '" + hex + "', using magenta");
                c = Color.magenta;
            }
            c.a = 1f;
            return c;
        }

        // ===================================================================== validation

        /// <summary>Validates one playable character's bond fields (story-bible section 6); collects the cross-link count and NPC bond ids.</summary>
        private static bool ValidateBond(WorldCatalog catalog, PlayableCharacterData ch, ref int crossLinks, List<string> npcBondIds)
        {
            bool ok = true;
            if (string.IsNullOrEmpty(ch.bondId)) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' has no bondId"); return false; }
            if (ch.bondId == ch.id) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' bondId points at itself"); ok = false; }
            if (string.IsNullOrEmpty(ch.bondDisplayName)) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' has no bondDisplayName"); ok = false; }
            if (string.IsNullOrEmpty(ch.bondGlance)) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' has no bondGlance"); ok = false; }
            if (ch.bondModelKey != "Char_" + ch.bondId) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' bondModelKey must be 'Char_" + ch.bondId + "'"); ok = false; }
            if (catalog.FindCity(ch.bondCityId) == null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' bondCityId '" + ch.bondCityId + "' does not exist"); ok = false; }
            if (ch.bondIsPlayable)
            {
                crossLinks++;
                PlayableCharacterData target = catalog.FindPlayableCharacter(ch.bondId);
                if (target == null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' cross-link bond '" + ch.bondId + "' is not a playable character"); ok = false; }
            }
            else
            {
                if (catalog.FindPlayableCharacter(ch.bondId) != null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' NPC bond '" + ch.bondId + "' collides with a playable id"); ok = false; }
                if (npcBondIds.Contains(ch.bondId)) { Debug.LogError("[CoreDataSeeder] NPC bond id '" + ch.bondId + "' is used by more than one main"); ok = false; }
                else npcBondIds.Add(ch.bondId);
            }
            return ok;
        }

        /// <summary>City trait percent must stay inside +-limit (limit 50 = -50..+50, 200 = -50..+200).</summary>
        private static int ValidateTraitPct(string cityId, string field, int value, int maxUp)
        {
            if (value < -50 || value > maxUp)
            {
                Debug.LogError("[CoreDataSeeder] city '" + cityId + "' trait " + field + " = " + value + " is out of range [-50.." + maxUp + "]");
                return 1;
            }
            return 0;
        }

        private static int Validate(WorldCatalog catalog, BalanceConfig cfg)
        {
            int errors = 0;

            // Required lists must be present and non-empty (named in the error).
            if (catalog.cities == null || catalog.cities.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: cities"); errors++; }
            if (catalog.factions == null || catalog.factions.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: factions"); errors++; }
            if (catalog.underlinks == null || catalog.underlinks.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: underlinks"); errors++; }
            if (catalog.sites == null || catalog.sites.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: businessSites"); errors++; }
            if (catalog.businesses == null || catalog.businesses.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: businesses"); errors++; }
            if (catalog.products == null || catalog.products.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: products"); errors++; }
            if (catalog.ingredients == null || catalog.ingredients.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: ingredients"); errors++; }
            if (catalog.effects == null || catalog.effects.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: effects"); errors++; }
            if (catalog.routes == null || catalog.routes.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: routes"); errors++; }
            if (catalog.dialogueTrees == null || catalog.dialogueTrees.Count == 0) { Debug.LogError("[CoreDataSeeder] empty list: dialogues (dialogueJsonFiles not parsed)"); errors++; }
            if (cfg == null || cfg.levelXpThresholds == null || cfg.levelXpThresholds.Count == 0) { Debug.LogError("[CoreDataSeeder] BalanceConfig.levelXpThresholds is empty"); errors++; }

            // Cities -> faction, sites, scene names.
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                CityData city = catalog.cities[i];
                if (catalog.FindFaction(city.startingFactionId) == null)
                {
                    Debug.LogError("[CoreDataSeeder] city '" + city.id + "' startingFactionId '" + city.startingFactionId + "' has no FactionAsset");
                    errors++;
                }
                for (int s = 0; s < city.businessSites.Count; s++)
                {
                    BusinessSiteData site = catalog.FindSite(city.businessSites[s]);
                    if (site == null) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' lists unknown business site '" + city.businessSites[s] + "'"); errors++; }
                }
                // City identity traits (docs/design/city-traits.md): every city carries a unique
                // traitId, a name, a one-line flavour and sane percent ranges.
                if (string.IsNullOrEmpty(city.traitId)) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' has no traitId"); errors++; }
                else
                {
                    for (int j = 0; j < i; j++)
                    {
                        if (catalog.cities[j] != null && catalog.cities[j].traitId == city.traitId)
                        {
                            Debug.LogError("[CoreDataSeeder] duplicate traitId '" + city.traitId + "' on cities '" + catalog.cities[j].id + "' and '" + city.id + "'");
                            errors++;
                        }
                    }
                }
                if (string.IsNullOrEmpty(city.traitName)) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' trait has no traitName"); errors++; }
                if (string.IsNullOrEmpty(city.traitLine)) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' trait has no traitLine"); errors++; }
                errors += ValidateTraitPct(city.id, "salePricePct", city.salePricePct, 50);
                errors += ValidateTraitPct(city.id, "tributePct", city.tributePct, 50);
                errors += ValidateTraitPct(city.id, "heatGainPct", city.heatGainPct, 50);
                errors += ValidateTraitPct(city.id, "xpPct", city.xpPct, 50);
                errors += ValidateTraitPct(city.id, "launderPct", city.launderPct, 200);
            }

            // Sites -> kind must resolve to a BusinessData (TryBuyBusiness(siteId) fails on unknown kinds).
            int launderingSites = 0;
            for (int i = 0; i < catalog.sites.Count; i++)
            {
                BusinessSiteData site = catalog.sites[i];
                BusinessData def = catalog.FindBusinessByKind(site.kind);
                if (def == null) { Debug.LogError("[CoreDataSeeder] site '" + site.siteId + "' kind '" + site.kind + "' has no BusinessAsset"); errors++; continue; }
                if (def.launderPerDay > 0)
                {
                    launderingSites++;
                    if (site.kind != KindDiveBar || site.siteId != "ashford_spur")
                    {
                        Debug.LogError("[CoreDataSeeder] laundering front must be the Spur only, found on site '" + site.siteId + "' kind '" + site.kind + "'");
                        errors++;
                    }
                }
            }
            if (launderingSites != 1) { Debug.LogError("[CoreDataSeeder] expected exactly 1 laundering site (the Spur), found " + launderingSites); errors++; }

            // Factions -> rival underlinks of the right faction.
            for (int i = 0; i < catalog.factions.Count; i++)
            {
                FactionData f = catalog.factions[i];
                UnderlinkData u = catalog.FindUnderlink(f.rivalUnderlinkId);
                if (u == null) { Debug.LogError("[CoreDataSeeder] faction '" + f.id + "' rivalUnderlinkId '" + f.rivalUnderlinkId + "' has no UnderlinkAsset"); errors++; }
                else if (u.factionId != f.id) { Debug.LogError("[CoreDataSeeder] faction '" + f.id + "' rival underlink '" + u.id + "' belongs to '" + u.factionId + "'"); errors++; }
            }

            // Ingredients -> effects (an empty effectId is allowed: a non-effect ingredient such as
            // the grow starter), production -> product.
            for (int i = 0; i < catalog.ingredients.Count; i++)
            {
                IngredientData ing = catalog.ingredients[i];
                if (string.IsNullOrEmpty(ing.effectId)) continue;
                if (catalog.FindEffect(ing.effectId) == null) { Debug.LogError("[CoreDataSeeder] ingredient '" + ing.id + "' effectId '" + ing.effectId + "' has no EffectAsset"); errors++; }
            }
            UnderlinkData darlene = catalog.FindUnderlink("darlene");
            if (darlene == null) { Debug.LogError("[CoreDataSeeder] Darlene UnderlinkAsset missing"); errors++; }
            else
            {
                if (catalog.FindProduct(darlene.productionProductId) == null) { Debug.LogError("[CoreDataSeeder] Darlene productionProductId '" + darlene.productionProductId + "' has no ProductAsset"); errors++; }
                if (catalog.FindDialogueTree(darlene.dialogueTreeId) == null) { Debug.LogError("[CoreDataSeeder] Darlene dialogueTreeId '" + darlene.dialogueTreeId + "' has no DialogueTree"); errors++; }
                if (darlene.bottlesPerDay <= 0) { Debug.LogError("[CoreDataSeeder] Darlene bottlesPerDay must be > 0"); errors++; }
                if (darlene.wagePerDay <= 0) { Debug.LogError("[CoreDataSeeder] Darlene wagePerDay must be > 0"); errors++; }
            }

            // L2 botanicals line: product, ingredients, effects, grow-op front/site, botanist, trait.
            ProductData herbProduct = catalog.FindProduct("herb");
            if (herbProduct == null) { Debug.LogError("[CoreDataSeeder] herb ProductAsset missing"); errors++; }
            else if (!herbProduct.harvestQuality) { Debug.LogError("[CoreDataSeeder] herb must have harvestQuality = true"); errors++; }

            string[] requiredIngredients = { "seed_clone", "bloom_tonic", "chili_honey" };
            for (int i = 0; i < requiredIngredients.Length; i++)
            {
                if (catalog.FindIngredient(requiredIngredients[i]) == null) { Debug.LogError("[CoreDataSeeder] ingredient '" + requiredIngredients[i] + "' missing"); errors++; }
            }
            if (catalog.FindEffect("flaming") == null) { Debug.LogError("[CoreDataSeeder] effect 'flaming' missing"); errors++; }
            if (catalog.FindEffect("munchies") == null) { Debug.LogError("[CoreDataSeeder] effect 'munchies' missing"); errors++; }

            BusinessData growDef = catalog.FindBusinessByKind(KindGrowOp);
            if (growDef == null) { Debug.LogError("[CoreDataSeeder] business kind 'grow_op' missing"); errors++; }
            else if (growDef.launderPerDay != 0) { Debug.LogError("[CoreDataSeeder] grow_op must not launder (the Spur is the only laundering front)"); errors++; }
            BusinessSiteData growSite = catalog.FindSite("ashford_grow");
            if (growSite == null) { Debug.LogError("[CoreDataSeeder] business site 'ashford_grow' missing"); errors++; }
            else
            {
                if (growSite.kind != KindGrowOp) { Debug.LogError("[CoreDataSeeder] ashford_grow kind must be grow_op, is '" + growSite.kind + "'"); errors++; }
                CityData ashfordCity = catalog.FindCity(growSite.cityId);
                if (ashfordCity == null || ashfordCity.businessSites == null || !ashfordCity.businessSites.Contains("ashford_grow"))
                {
                    Debug.LogError("[CoreDataSeeder] city '" + growSite.cityId + "' does not list ashford_grow");
                    errors++;
                }
            }

            if (catalog.FindTrait("green_thumb") == null) { Debug.LogError("[CoreDataSeeder] TraitAsset 'green_thumb' missing (catalog.traits)"); errors++; }

            UnderlinkData rosa = catalog.FindUnderlink("rosa");
            if (rosa == null) { Debug.LogError("[CoreDataSeeder] Rosa UnderlinkAsset missing"); errors++; }
            else
            {
                if (catalog.FindProduct(rosa.productionProductId) == null) { Debug.LogError("[CoreDataSeeder] Rosa productionProductId '" + rosa.productionProductId + "' has no ProductAsset"); errors++; }
                if (rosa.bottlesPerDay <= 0) { Debug.LogError("[CoreDataSeeder] Rosa bottlesPerDay must be > 0"); errors++; }
                if (rosa.wagePerDay <= 0) { Debug.LogError("[CoreDataSeeder] Rosa wagePerDay must be > 0"); errors++; }
                if (string.IsNullOrEmpty(rosa.traitId) || catalog.FindTrait(rosa.traitId) == null) { Debug.LogError("[CoreDataSeeder] Rosa traitId '" + rosa.traitId + "' has no TraitAsset"); errors++; }
                if (string.IsNullOrEmpty(rosa.productionSiteKind) || catalog.FindBusinessByKind(rosa.productionSiteKind) == null) { Debug.LogError("[CoreDataSeeder] Rosa productionSiteKind '" + rosa.productionSiteKind + "' has no BusinessAsset"); errors++; }
                if (catalog.FindDialogueTree(rosa.dialogueTreeId) == null)
                {
                    Debug.LogWarning("[CoreDataSeeder] Rosa dialogue tree '" + rosa.dialogueTreeId + "' is not loaded yet (recruit_rosa.json pending from narrative); it will be picked up on the next seed once the file exists.");
                }
            }

            // Crew tunables must be sane (CrewRules.ValidateConfig).
            List<string> crewProblems = CrewRules.ValidateConfig(cfg);
            for (int i = 0; i < crewProblems.Count; i++)
            {
                Debug.LogError("[CoreDataSeeder] BalanceConfig crew tunable: " + crewProblems[i]);
                errors++;
            }

            // L3/L4: every scheme has a front business, sites of that kind, and (for the five new
            // scheme families) a producer underlink keyed by productionSiteKind with a harvest
            // product, a trait, a wage and a dialogue tree.
            MoneyScheme[] allSchemes = { MoneyScheme.Alcohol, MoneyScheme.Bud, MoneyScheme.Gambling, MoneyScheme.PackOpening, MoneyScheme.Protection, MoneyScheme.Vape, MoneyScheme.Brothel, MoneyScheme.Contraband };
            for (int i = 0; i < allSchemes.Length; i++)
            {
                MoneyScheme scheme = allSchemes[i];
                BusinessData front = catalog.FindBusinessByScheme(scheme);
                if (front == null) { Debug.LogError("[CoreDataSeeder] no BusinessAsset tagged with scheme " + scheme); errors++; continue; }
                int frontSites = 0;
                for (int s = 0; s < catalog.sites.Count; s++) if (catalog.sites[s].kind == front.kind) frontSites++;
                if (frontSites == 0) { Debug.LogError("[CoreDataSeeder] scheme " + scheme + " front kind '" + front.kind + "' has no sites"); errors++; }
                if (scheme == MoneyScheme.Alcohol || scheme == MoneyScheme.Contraband) continue; // Alcohol: the Spur's producer uses the laundering-front rule; Contraband has no producer underlink
                UnderlinkData producer = null;
                for (int u = 0; u < catalog.underlinks.Count; u++)
                {
                    UnderlinkData cand = catalog.underlinks[u];
                    if (cand != null && cand.productionSiteKind == front.kind) { producer = cand; break; }
                }
                if (producer == null) { Debug.LogError("[CoreDataSeeder] scheme " + scheme + " front '" + front.kind + "' has no producer underlink (productionSiteKind)"); errors++; continue; }
                ProductData schemeProduct = catalog.FindProduct(producer.productionProductId);
                if (schemeProduct == null) { Debug.LogError("[CoreDataSeeder] producer '" + producer.id + "' productionProductId '" + producer.productionProductId + "' has no ProductAsset"); errors++; }
                else if (!schemeProduct.harvestQuality) { Debug.LogError("[CoreDataSeeder] scheme product '" + schemeProduct.id + "' must be harvestQuality"); errors++; }
                if (producer.bottlesPerDay <= 0) { Debug.LogError("[CoreDataSeeder] producer '" + producer.id + "' bottlesPerDay must be > 0"); errors++; }
                if (producer.wagePerDay <= 0) { Debug.LogError("[CoreDataSeeder] producer '" + producer.id + "' wagePerDay must be > 0"); errors++; }
                if (string.IsNullOrEmpty(producer.traitId) || catalog.FindTrait(producer.traitId) == null) { Debug.LogError("[CoreDataSeeder] producer '" + producer.id + "' traitId '" + producer.traitId + "' has no TraitAsset"); errors++; }
                if (string.IsNullOrEmpty(producer.dialogueTreeId)) { Debug.LogError("[CoreDataSeeder] producer '" + producer.id + "' has no dialogueTreeId"); errors++; }
                else if (catalog.FindDialogueTree(producer.dialogueTreeId) == null)
                {
                    Debug.LogWarning("[CoreDataSeeder] producer '" + producer.id + "' dialogue tree '" + producer.dialogueTreeId + "' is not loaded yet (its recruit JSON is pending from narrative); it will be picked up on the next seed.");
                }
            }

            // L3/L4: the 8-node corridor ladder — every city's neighbors exist, unlockLevel is 1..8
            // strictly ascending in catalog order (so EmpireRules' unlock-sorted ladder is well
            // defined).
            if (catalog.cities.Count != 8) { Debug.LogError("[CoreDataSeeder] expected 8 cities (L3/L4 corridor), found " + catalog.cities.Count); errors++; }
            int previousUnlock = 0;
            for (int i = 0; i < catalog.cities.Count; i++)
            {
                CityData city = catalog.cities[i];
                if (city.unlockLevel <= previousUnlock) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' unlockLevel " + city.unlockLevel + " must be strictly greater than the previous city's (" + previousUnlock + ")"); errors++; }
                previousUnlock = city.unlockLevel;
                if (city.unlockLevel != i + 1) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' unlockLevel " + city.unlockLevel + " should equal its ladder rank " + (i + 1)); errors++; }
                if (city.neighbors != null)
                {
                    for (int n = 0; n < city.neighbors.Count; n++)
                    {
                        if (catalog.FindCity(city.neighbors[n]) == null) { Debug.LogError("[CoreDataSeeder] city '" + city.id + "' neighbor '" + city.neighbors[n] + "' does not exist"); errors++; }
                    }
                }
            }

            // L5-L7 content: Contraband vertical, labs, front perks, Legend line, mutation
            // chemistry, districts, weigh stations, crises.
            BusinessData chopShopDef = catalog.FindBusinessByScheme(MoneyScheme.Contraband);
            if (chopShopDef == null) { Debug.LogError("[CoreDataSeeder] no BusinessAsset tagged with scheme Contraband"); errors++; }
            else
            {
                if (chopShopDef.kind != KindChopShop) { Debug.LogError("[CoreDataSeeder] chop_shop kind must be '" + KindChopShop + "'"); errors++; }
                if (chopShopDef.askPrice != 480) { Debug.LogError("[CoreDataSeeder] chop_shop askPrice must be 480"); errors++; }
                if (!chopShopDef.hasLab) { Debug.LogError("[CoreDataSeeder] chop_shop must be lab-capable (hasLab)"); errors++; }
                if (chopShopDef.perkId != FrontPerkRules.CleanTitles) { Debug.LogError("[CoreDataSeeder] chop_shop perk must be " + FrontPerkRules.CleanTitles); errors++; }
            }
            string[] chopSiteIds = { "ashford_chop_shop", "redmesa_chop_shop", "millport_chop_shop" };
            for (int i = 0; i < chopSiteIds.Length; i++)
            {
                BusinessSiteData chopSite = catalog.FindSite(chopSiteIds[i]);
                if (chopSite == null) { Debug.LogError("[CoreDataSeeder] chop shop site '" + chopSiteIds[i] + "' missing"); errors++; }
                else
                {
                    if (chopSite.kind != KindChopShop) { Debug.LogError("[CoreDataSeeder] chop site '" + chopSiteIds[i] + "' kind must be chop_shop"); errors++; }
                    if (chopSite.incomePerTick != 4) { Debug.LogError("[CoreDataSeeder] chop site '" + chopSiteIds[i] + "' incomePerTick must be 4"); errors++; }
                    CityData chopCity = catalog.FindCity(chopSite.cityId);
                    if (chopCity == null || chopCity.businessSites == null || !chopCity.businessSites.Contains(chopSiteIds[i]))
                    {
                        Debug.LogError("[CoreDataSeeder] city '" + chopSite.cityId + "' does not list " + chopSiteIds[i]);
                        errors++;
                    }
                }
            }
            ProductData partsProduct = catalog.FindProduct("parts");
            if (partsProduct == null) { Debug.LogError("[CoreDataSeeder] parts ProductAsset missing"); errors++; }
            else
            {
                if (partsProduct.baseValue != 46) { Debug.LogError("[CoreDataSeeder] parts baseValue must be 46"); errors++; }
                if (!partsProduct.harvestQuality) { Debug.LogError("[CoreDataSeeder] parts must be harvestQuality"); errors++; }
                if (partsProduct.maxIngredients != 2) { Debug.LogError("[CoreDataSeeder] parts maxIngredients must be 2"); errors++; }
                if (partsProduct.scheme != MoneyScheme.Contraband) { Debug.LogError("[CoreDataSeeder] parts scheme must be Contraband"); errors++; }
            }
            ProductData legendProduct = catalog.FindProduct("legend_green");
            if (legendProduct == null) { Debug.LogError("[CoreDataSeeder] legend_green ProductAsset missing"); errors++; }
            else
            {
                if (legendProduct.baseValue != 140) { Debug.LogError("[CoreDataSeeder] legend_green baseValue must be 140"); errors++; }
                if (!legendProduct.harvestQuality) { Debug.LogError("[CoreDataSeeder] legend_green must be harvestQuality"); errors++; }
                if (legendProduct.maxIngredients != 4) { Debug.LogError("[CoreDataSeeder] legend_green maxIngredients must be 4"); errors++; }
                if (!legendProduct.legendCapable) { Debug.LogError("[CoreDataSeeder] legend_green must be legendCapable"); errors++; }
            }
            string[] mutationIngredients = { "blue_lotus", "ghost_pepper", "copper_sulfate", "honey_resin", "mushroom_cap" };
            for (int i = 0; i < mutationIngredients.Length; i++)
            {
                if (catalog.FindIngredient(mutationIngredients[i]) == null) { Debug.LogError("[CoreDataSeeder] ingredient '" + mutationIngredients[i] + "' missing"); errors++; }
            }
            if (catalog.FindEffect("dreamy") == null) { Debug.LogError("[CoreDataSeeder] effect 'dreamy' missing"); errors++; }
            if (catalog.FindEffect("wired") == null) { Debug.LogError("[CoreDataSeeder] effect 'wired' missing"); errors++; }
            if (catalog.mutationRules == null || catalog.mutationRules.Count != 31) { Debug.LogError("[CoreDataSeeder] expected 31 mutation rules, found " + (catalog.mutationRules != null ? catalog.mutationRules.Count : 0)); errors++; }
            else
            {
                for (int i = 0; i < catalog.mutationRules.Count; i++)
                {
                    MutationRuleData rule = catalog.mutationRules[i];
                    if (catalog.FindEffect(rule.baseEffectId) == null) { Debug.LogError("[CoreDataSeeder] mutation rule baseEffectId '" + rule.baseEffectId + "' has no EffectAsset"); errors++; }
                    if (catalog.FindEffect(rule.resultingEffectId) == null) { Debug.LogError("[CoreDataSeeder] mutation rule resultingEffectId '" + rule.resultingEffectId + "' has no EffectAsset"); errors++; }
                    if (catalog.FindIngredient(rule.ingredientId) == null) { Debug.LogError("[CoreDataSeeder] mutation rule ingredientId '" + rule.ingredientId + "' has no IngredientAsset"); errors++; }
                }
            }
            int perkCount = 0;
            int labCount = 0;
            for (int i = 0; i < catalog.businesses.Count; i++)
            {
                BusinessData b = catalog.businesses[i];
                if (!string.IsNullOrEmpty(b.perkId))
                {
                    perkCount++;
                    if (System.Array.IndexOf(FrontPerkRules.All, b.perkId) < 0) { Debug.LogError("[CoreDataSeeder] business '" + b.kind + "' has unknown perkId '" + b.perkId + "'"); errors++; }
                }
                if (b.hasLab) labCount++;
            }
            if (perkCount != 10) { Debug.LogError("[CoreDataSeeder] expected 10 front perks, found " + perkCount); errors++; }
            if (labCount != 3) { Debug.LogError("[CoreDataSeeder] expected 3 lab-capable businesses (grow_op, chop_shop, elixir_lab), found " + labCount); errors++; }

            // L7: districts cover the five multi-district cities (all their sites placed), weigh
            // stations sit on the routes, 8 crises with two choices.
            string[] districtCityIds = { "ashford", "city_b", "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
            int[] districtCounts = { 4, 4, 4, 3, 3, 3, 3, 4 };
            int districtTotal = 0;
            for (int i = 0; i < districtCityIds.Length; i++)
            {
                CityData city = catalog.FindCity(districtCityIds[i]);
                if (city == null || city.districts == null || city.districts.Count != districtCounts[i])
                {
                    Debug.LogError("[CoreDataSeeder] city '" + districtCityIds[i] + "' must carry " + districtCounts[i] + " districts");
                    errors++;
                    continue;
                }
                districtTotal += city.districts.Count;
                for (int s = 0; s < city.businessSites.Count; s++)
                {
                    BusinessSiteData site = catalog.FindSite(city.businessSites[s]);
                    if (site == null) continue;
                    bool placed = false;
                    for (int d = 0; d < city.districts.Count; d++)
                    {
                        if (city.districts[d] != null && city.districts[d].id == site.districtId) { placed = true; break; }
                    }
                    if (!placed) { Debug.LogError("[CoreDataSeeder] site '" + site.siteId + "' in district city '" + city.id + "' has no valid districtId"); errors++; }
                }
            }
            if (districtTotal < 24) { Debug.LogError("[CoreDataSeeder] expected at least 24 districts across the 8 cities, found " + districtTotal); errors++; }
            if (catalog.sites.Count != 45) { Debug.LogError("[CoreDataSeeder] expected 45 sites (42 + 3 tactile-production sites), found " + catalog.sites.Count); errors++; }
            if (catalog.products.Count != 12) { Debug.LogError("[CoreDataSeeder] expected 12 products, found " + catalog.products.Count); errors++; }
            if (catalog.businesses.Count != 17) { Debug.LogError("[CoreDataSeeder] expected 17 businesses, found " + catalog.businesses.Count); errors++; }
            // Wave A2: one product and one business per production line (bud/shroom/elixir/block),
            // the three new Ashford sites exist with the right kinds, and no other product/business
            // claims a line.
            string[] lineIds = { "bud", "shroom", "elixir", "block" };
            for (int l = 0; l < lineIds.Length; l++)
            {
                int lineProducts = 0, lineBusinesses = 0;
                for (int i = 0; i < catalog.products.Count; i++) if (catalog.products[i] != null && catalog.products[i].lineId == lineIds[l]) lineProducts++;
                for (int i = 0; i < catalog.businesses.Count; i++) if (catalog.businesses[i] != null && catalog.businesses[i].lineId == lineIds[l]) lineBusinesses++;
                if (lineProducts != 1) { Debug.LogError("[CoreDataSeeder] production line '" + lineIds[l] + "' must have exactly 1 product, found " + lineProducts); errors++; }
                if (lineBusinesses != 1) { Debug.LogError("[CoreDataSeeder] production line '" + lineIds[l] + "' must have exactly 1 business, found " + lineBusinesses); errors++; }
            }
            string[] lineSiteIds = { "ashford_shroom_cellar", "ashford_kitchen_lab", "ashford_press_room" };
            for (int i = 0; i < lineSiteIds.Length; i++)
            {
                BusinessSiteData lineSite = catalog.FindSite(lineSiteIds[i]);
                if (lineSite == null) { Debug.LogError("[CoreDataSeeder] tactile-production site '" + lineSiteIds[i] + "' missing"); errors++; }
                else
                {
                    CityData lineCity = catalog.FindCity(lineSite.cityId);
                    if (lineCity == null || lineCity.businessSites == null || !lineCity.businessSites.Contains(lineSiteIds[i]))
                    {
                        Debug.LogError("[CoreDataSeeder] city '" + lineSite.cityId + "' does not list " + lineSiteIds[i]);
                        errors++;
                    }
                    BusinessData lineDef = catalog.FindBusinessByKind(lineSite.kind);
                    if (lineDef == null || string.IsNullOrEmpty(lineDef.lineId)) { Debug.LogError("[CoreDataSeeder] site '" + lineSiteIds[i] + "' kind '" + lineSite.kind + "' has no production line"); errors++; }
                }
            }
            if (catalog.ingredients.Count != 44) { Debug.LogError("[CoreDataSeeder] expected 44 ingredients, found " + catalog.ingredients.Count); errors++; }
            // Order-sensitive mixing: every authored reaction partner must exist, never be the
            // ingredient itself, and carry a non-zero value delta.
            int reactionPairCount = 0;
            for (int i = 0; i < catalog.ingredients.Count; i++)
            {
                IngredientData ing = catalog.ingredients[i];
                if (string.IsNullOrEmpty(ing.reactionPartnerId)) { if (ing.reactionBonusValue != 0) { Debug.LogError("[CoreDataSeeder] ingredient '" + ing.id + "' has a reaction bonus without a reactionPartnerId"); errors++; } continue; }
                if (catalog.FindIngredient(ing.reactionPartnerId) == null) { Debug.LogError("[CoreDataSeeder] ingredient '" + ing.id + "' reactionPartnerId '" + ing.reactionPartnerId + "' has no IngredientAsset"); errors++; }
                if (ing.reactionPartnerId == ing.id) { Debug.LogError("[CoreDataSeeder] ingredient '" + ing.id + "' reacts with itself"); errors++; }
                if (ing.reactionBonusValue == 0) { Debug.LogError("[CoreDataSeeder] ingredient '" + ing.id + "' reaction pair has a zero bonus"); errors++; }
                reactionPairCount++;
            }
            if (reactionPairCount != 9) { Debug.LogError("[CoreDataSeeder] expected 9 order reaction pairs, found " + reactionPairCount); errors++; }
            if (catalog.effects.Count != 28) { Debug.LogError("[CoreDataSeeder] expected 28 effects, found " + catalog.effects.Count); errors++; }
            for (int i = 0; i < catalog.effects.Count; i++)
            {
                // every effect must be reachable: either an ingredient carries it directly or a mutation rule results in it.
                string effectId = catalog.effects[i].id;
                bool reachable = false;
                for (int g = 0; g < catalog.ingredients.Count && !reachable; g++) if (catalog.ingredients[g].effectId == effectId) reachable = true;
                for (int r = 0; r < catalog.mutationRules.Count && !reachable; r++) if (catalog.mutationRules[r].resultingEffectId == effectId) reachable = true;
                if (!reachable) { Debug.LogError("[CoreDataSeeder] effect '" + effectId + "' is unreachable (no ingredient and no mutation rule produces it)"); errors++; }
            }
            // Wave B (v7): everyday ingredients, 3 chain effects and the 6 chain rules.
            string[] everyday = { "soda", "donuts", "flu_medicine", "gasoline" };
            for (int i = 0; i < everyday.Length; i++)
            {
                IngredientData ing = catalog.FindIngredient(everyday[i]);
                if (ing == null) { Debug.LogError("[CoreDataSeeder] everyday ingredient '" + everyday[i] + "' missing"); errors++; }
                else if (catalog.FindEffect(ing.effectId) == null) { Debug.LogError("[CoreDataSeeder] everyday ingredient '" + everyday[i] + "' effect '" + ing.effectId + "' missing"); errors++; }
            }
            string[] chainEffects = { "anti_gravity", "shrinking", "explosive" };
            for (int i = 0; i < chainEffects.Length; i++)
            {
                if (catalog.FindEffect(chainEffects[i]) == null) { Debug.LogError("[CoreDataSeeder] chain effect '" + chainEffects[i] + "' missing"); errors++; }
            }
            string[] expectedChainRules =
            {
                "hoppy|soda|anti_gravity", "munchies|donuts|shrinking", "flaming|gasoline|explosive",
                "dreamy|flu_medicine|shrinking", "anti_gravity|donuts|explosive", "shrinking|soda|anti_gravity"
            };
            for (int i = 0; i < expectedChainRules.Length; i++)
            {
                string[] parts = expectedChainRules[i].Split('|');
                MutationRuleData rule = catalog.FindMutationRule(parts[0], parts[1]);
                if (rule == null || rule.resultingEffectId != parts[2])
                {
                    Debug.LogError("[CoreDataSeeder] chain mutation rule " + expectedChainRules[i] + " missing");
                    errors++;
                }
            }
            // L9: 12 storylets side_01..side_12, each with preconditions and world effects.
            if (catalog.storylets == null || catalog.storylets.Count != 12) { Debug.LogError("[CoreDataSeeder] expected 12 storylets, found " + (catalog.storylets != null ? catalog.storylets.Count : 0)); errors++; }
            else
            {
                for (int i = 1; i <= 12; i++)
                {
                    string sid = "side_" + (i < 10 ? "0" + i : i.ToString());
                    StoryletData def = catalog.FindStorylet(sid);
                    if (def == null) { Debug.LogError("[CoreDataSeeder] storylet '" + sid + "' missing"); errors++; continue; }
                    if (def.preconditions == null || def.preconditions.Count == 0) { Debug.LogError("[CoreDataSeeder] storylet '" + sid + "' has no preconditions"); errors++; }
                    if (def.worldEffects == null || def.worldEffects.Count == 0) { Debug.LogError("[CoreDataSeeder] storylet '" + sid + "' has no worldEffects"); errors++; }
                    // cooldownTicks is read as TICKS (24 ticks/day): -1 = once ever, otherwise 1..1440 (at most 60 days).
                    if (def.cooldownTicks < -1 || def.cooldownTicks > 1440) { Debug.LogError("[CoreDataSeeder] storylet '" + sid + "' cooldownTicks " + def.cooldownTicks + " must be -1 (once) or within 1..1440 ticks"); errors++; }
                }
            }
            // L8: 6 nemeses nem_01..nem_06 in contract order, each with a valid seat.
            if (catalog.nemeses == null || catalog.nemeses.Count != 6) { Debug.LogError("[CoreDataSeeder] expected 6 nemeses, found " + (catalog.nemeses != null ? catalog.nemeses.Count : 0)); errors++; }
            else
            {
                for (int i = 0; i < 6; i++)
                {
                    NemesisData n = catalog.nemeses[i];
                    string nid = "nem_0" + (i + 1);
                    if (n == null || n.id != nid) { Debug.LogError("[CoreDataSeeder] nemesis " + i + " must be '" + nid + "'"); errors++; continue; }
                    if (n.archetypeId != NemesisArchetypes.All[i]) { Debug.LogError("[CoreDataSeeder] nemesis '" + nid + "' archetypeId must be '" + NemesisArchetypes.All[i] + "'"); errors++; }
                    if (n.traitId != NemesisTraits.All[i]) { Debug.LogError("[CoreDataSeeder] nemesis '" + nid + "' traitId must be '" + NemesisTraits.All[i] + "'"); errors++; }
                    if (catalog.FindCity(n.homeCityId) == null) { Debug.LogError("[CoreDataSeeder] nemesis '" + nid + "' homeCityId '" + n.homeCityId + "' does not exist"); errors++; }
                }
            }
            BusinessSiteData nyProtection = catalog.FindSite("new_york_protection");
            if (nyProtection == null || nyProtection.districtId != "subway_row") { Debug.LogError("[CoreDataSeeder] new_york_protection site missing or not in subway_row"); errors++; }
            for (int i = 0; i < catalog.routes.Count; i++)
            {
                RouteData r = catalog.routes[i];
                if (r.weighStations == null || r.weighStations.Count == 0) { Debug.LogError("[CoreDataSeeder] route '" + r.fromCityId + "->" + r.toCityId + "' has no weigh station"); errors++; }
            }
            if (catalog.crises == null || catalog.crises.Count != 8) { Debug.LogError("[CoreDataSeeder] expected 8 crises, found " + (catalog.crises != null ? catalog.crises.Count : 0)); errors++; }
            else
            {
                for (int i = 0; i < catalog.crises.Count; i++)
                {
                    CrisisData c = catalog.crises[i];
                    if (string.IsNullOrEmpty(c.id) || c.choiceA == null || c.choiceB == null || string.IsNullOrEmpty(c.choiceAText) || string.IsNullOrEmpty(c.choiceBText))
                    {
                        Debug.LogError("[CoreDataSeeder] crisis " + i + " is incomplete");
                        errors++;
                    }
                }
            }

            // Narrative update: 20 playable characters — unique ids, families 7/7/6, city distribution
            // 3/2/3/2/3/3/2/2, start + bond cities exist, home product exists, boon id resolved, model key.
            if (catalog.playableCharacters == null || catalog.playableCharacters.Count != 20)
            {
                Debug.LogError("[CoreDataSeeder] expected 20 playable characters, found " + (catalog.playableCharacters != null ? catalog.playableCharacters.Count : 0));
                errors++;
            }
            else
            {
                int okane = 0, beaumont = 0, halloran = 0;
                int crossLinks = 0;
                List<string> npcBondIds = new List<string>();
                Dictionary<string, int> charCityCounts = new Dictionary<string, int>();
                for (int i = 0; i < catalog.playableCharacters.Count; i++)
                {
                    PlayableCharacterData ch = catalog.playableCharacters[i];
                    if (ch == null || string.IsNullOrEmpty(ch.id)) { Debug.LogError("[CoreDataSeeder] playable character " + i + " has no id"); errors++; continue; }
                    for (int j = 0; j < i; j++)
                    {
                        if (catalog.playableCharacters[j] != null && catalog.playableCharacters[j].id == ch.id)
                        {
                            Debug.LogError("[CoreDataSeeder] duplicate playable character id '" + ch.id + "'");
                            errors++;
                            break;
                        }
                    }
                    if (ch.familyId == "okane") okane++;
                    else if (ch.familyId == "beaumont") beaumont++;
                    else if (ch.familyId == "halloran") halloran++;
                    else { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' has unknown familyId '" + ch.familyId + "'"); errors++; }
                    if (catalog.FindCity(ch.startCityId) == null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' startCityId '" + ch.startCityId + "' does not exist"); errors++; }
                    if (catalog.FindCity(ch.bondCityId) == null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' bondCityId '" + ch.bondCityId + "' does not exist"); errors++; }
                    if (catalog.FindProduct(ch.homeProductId) == null) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' homeProductId '" + ch.homeProductId + "' does not exist"); errors++; }
                    if (!BoonRules.IsKnownBoon(ch.boonId)) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' boonId '" + ch.boonId + "' is not resolved by BoonRules"); errors++; }
                    if (ch.modelKey != "Char_" + ch.id) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' modelKey must be 'Char_" + ch.id + "'"); errors++; }
                    if (ch.tier < 1 || ch.tier > 6) { Debug.LogError("[CoreDataSeeder] playable character '" + ch.id + "' tier must be 1..6"); errors++; }
                    if (!ValidateBond(catalog, ch, ref crossLinks, npcBondIds)) errors++;
                    int prev;
                    charCityCounts.TryGetValue(ch.startCityId ?? "", out prev);
                    charCityCounts[ch.startCityId ?? ""] = prev + 1;
                }
                if (okane != 7 || beaumont != 7 || halloran != 6) { Debug.LogError("[CoreDataSeeder] playable character families must be 7/7/6, found " + okane + "/" + beaumont + "/" + halloran); errors++; }
                if (crossLinks != 4) { Debug.LogError("[CoreDataSeeder] expected 4 playable cross-link bonds, found " + crossLinks); errors++; }
                if (npcBondIds.Count != 16) { Debug.LogError("[CoreDataSeeder] expected 16 distinct NPC bond characters, found " + npcBondIds.Count); errors++; }
                string[] charCities = { "ashford", "city_b", "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
                int[] charCityExpected = { 3, 2, 3, 2, 3, 3, 2, 2 };
                for (int i = 0; i < charCities.Length; i++)
                {
                    int count;
                    charCityCounts.TryGetValue(charCities[i], out count);
                    if (count != charCityExpected[i]) { Debug.LogError("[CoreDataSeeder] playable character start-city distribution: '" + charCities[i] + "' has " + count + " (expected " + charCityExpected[i] + ")"); errors++; }
                }
            }

            // Dialogue trees the game expects by id.
            if (catalog.FindDialogueTree("recruit_darlene") == null) { Debug.LogError("[CoreDataSeeder] dialogue tree 'recruit_darlene' missing"); errors++; }
            if (catalog.FindDialogueTree("buy_the_spur") == null) { Debug.LogError("[CoreDataSeeder] dialogue tree 'buy_the_spur' missing"); errors++; }

            // Routes -> known cities.
            for (int i = 0; i < catalog.routes.Count; i++)
            {
                RouteData r = catalog.routes[i];
                if (catalog.FindCity(r.fromCityId) == null || catalog.FindCity(r.toCityId) == null)
                {
                    Debug.LogError("[CoreDataSeeder] route '" + r.fromCityId + "' -> '" + r.toCityId + "' references an unknown city");
                    errors++;
                }
            }
            return errors;
        }
    }
}
#endif
