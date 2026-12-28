using System;
using System.Collections.Generic;
using Underlord.Core.Minigames;

namespace Underlord.Core
{
    /// <summary>
    /// Narrative update — start boons for the 20 playable characters (story-bible sections 4-6).
    /// A character's PlayableCharacterData.boonId is resolved here into generic BalanceConfig
    /// magnitudes (no boon number lives in this file) and applied at the rule sites:
    ///
    ///   still_hand       pour/shake HoldFill window multiplier (Alcohol) + one starting plain
    ///                    bottle of the home product
    ///   chemists_palette product quality price factor (+ the "names every variant" clause is copy)
    ///   regulars         day sales factor + starting Respect (+ HUD budget hint is copy)
    ///   the_clipboard    site ask-price discount (every kind) (+ fixer-info clause has no Core cost)
    ///   confessional     Respect gain factor + RequiresRespect gated by one rung less
    ///   frat_route       night sales factor + a starting crate of the home product
    ///   courtroom_read   pillar bribe discount + starting Respect
    ///   cold_deck        Spot-the-Tell window multiplier + starting cash + starting Heat
    ///   river_markers    starting Respect + RequiresRespect gate factor
    ///   second_deal      card_stack ClickSort window multiplier + home-product sales factor
    ///   long_odds        night sales factor + free failed-minigame retries per day
    ///   tell             Spot-the-Tell window multiplier (dialogue hints are copy)
    ///   cage_sense       home-scheme site income factor + every ClickSort window multiplier
    ///   bookies_ear      night sales factor (world-feed intel is copy)
    ///   botany_degree    harvested-product quality price factor + one pre-known base recipe
    ///   the_old_rooms    home-production-kind site discount + first lab upgrade on that kind free
    ///   chemists_kit     first batch of a new recipe gains one quality tier + first lab upgrade free
    ///   pass_runner      travel and convoy ticks -1 (min 1) + convoy interdiction risk factor
    ///   lab_method       first sale of a new recipe value factor + one pre-known base recipe
    ///   rare_palate      all-product sales factor + one starting ingredient (highest valueAdd)
    ///
    /// Copy-only / proposal clauses (no Core state to drive them): the still naming recipe
    /// variants, the HUD budget hint, fixer information pricing, dialogue tells, the world feed
    /// intel, the "one known customer". They are listed in docs/notebooks/sal.md.
    /// </summary>
    public static class BoonRules
    {
        public const string StillHand = "still_hand";
        public const string ChemistsPalette = "chemists_palette";
        public const string Regulars = "regulars";
        public const string TheClipboard = "the_clipboard";
        public const string Confessional = "confessional";
        public const string FratRoute = "frat_route";
        public const string CourtroomRead = "courtroom_read";
        public const string ColdDeck = "cold_deck";
        public const string RiverMarkers = "river_markers";
        public const string SecondDeal = "second_deal";
        public const string LongOdds = "long_odds";
        public const string Tell = "tell";
        public const string CageSense = "cage_sense";
        public const string BookiesEar = "bookies_ear";
        public const string BotanyDegree = "botany_degree";
        public const string TheOldRooms = "the_old_rooms";
        public const string ChemistsKit = "chemists_kit";
        public const string PassRunner = "pass_runner";
        public const string LabMethod = "lab_method";
        public const string RarePalate = "rare_palate";

        /// <summary>Minigame def id of the Click/Sort card-stack table (Second Deal).</summary>
        public const string CardStackMinigameId = "card_stack";

        private static readonly string[] AllBoonIds =
        {
            StillHand, ChemistsPalette, Regulars, TheClipboard, Confessional, FratRoute, CourtroomRead,
            ColdDeck, RiverMarkers, SecondDeal, LongOdds, Tell, CageSense, BookiesEar, BotanyDegree,
            TheOldRooms, ChemistsKit, PassRunner, LabMethod, RarePalate
        };

        /// <summary>True when boonId is one of the 20 boon ids resolved by this class.</summary>
        public static bool IsKnownBoon(string boonId)
        {
            if (string.IsNullOrEmpty(boonId)) return false;
            for (int i = 0; i < AllBoonIds.Length; i++)
            {
                if (string.Equals(AllBoonIds[i], boonId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>All 20 known boon ids (catalog / test helper).</summary>
        public static IList<string> KnownBoonIds { get { return Array.AsReadOnly(AllBoonIds); } }

        /// <summary>The active boon id for a player's chosen character, or "" (legacy run / unknown id / blank boon).</summary>
        public static string ActiveBoonId(PlayerProgress player, WorldCatalog catalog)
        {
            if (player == null || catalog == null || string.IsNullOrEmpty(player.characterId)) return "";
            PlayableCharacterData character = catalog.FindPlayableCharacter(player.characterId);
            return character != null ? (character.boonId ?? "") : "";
        }

        private static bool Has(PlayerProgress player, WorldCatalog catalog, string boonId)
        {
            return string.Equals(ActiveBoonId(player, catalog), boonId, StringComparison.Ordinal);
        }

        private static PlayableCharacterData CharacterOf(PlayerProgress player, WorldCatalog catalog)
        {
            if (player == null || catalog == null || string.IsNullOrEmpty(player.characterId)) return null;
            return catalog.FindPlayableCharacter(player.characterId);
        }

        // ------------------------------------------------------------------ NewGame start boons

        /// <summary>
        /// Applies the one-time start boons of a character to a fresh state (called by
        /// CharacterSelectRules.Apply from GameManager.NewGame(characterId)):
        /// Cold Deck (+cash +Heat in the start city), Courtroom Read / River Markers / Regulars
        /// (+Respect), Still Hand (one plain home-product bottle), Frat Route (a crate of plain
        /// home-product bottles), Rare Palate (one highest-valueAdd ingredient) and Botany Degree /
        /// Lab Method (the base home-product recipe pre-known + its first-sale recipe XP).
        /// </summary>
        public static void ApplyStartBoons(WorldState state, BalanceConfig cfg, WorldCatalog catalog, PlayableCharacterData character)
        {
            if (state == null || state.player == null || cfg == null || catalog == null || character == null) return;
            PlayerProgress p = state.player;
            string boon = character.boonId ?? "";

            if (boon == ColdDeck)
            {
                long cash = (long)p.cleanCash + Math.Max(0, cfg.boonStartCash);
                p.cleanCash = cash > int.MaxValue ? int.MaxValue : (int)cash;
                string cityId = !string.IsNullOrEmpty(p.currentCityId) ? p.currentCityId : character.startCityId;
                CityState home = state.FindCity(cityId);
                if (home != null && cfg.boonStartHeat != 0)
                {
                    int next = home.heat + cfg.boonStartHeat;
                    if (next < cfg.heatMin) next = cfg.heatMin;
                    if (next > cfg.heatMax) next = cfg.heatMax;
                    home.heat = next;
                }
            }
            else if (boon == CourtroomRead)
            {
                p.respect = ClampRespect(p.respect + cfg.boonStartRespect, cfg);
            }
            else if (boon == RiverMarkers)
            {
                p.respect = ClampRespect(p.respect + cfg.boonStartRespectMajor, cfg);
            }
            else if (boon == Regulars)
            {
                p.respect = ClampRespect(p.respect + cfg.boonStartRespectMinor, cfg);
            }
            else if (boon == StillHand || boon == FratRoute)
            {
                ProductData product = catalog.FindProduct(character.homeProductId);
                if (product != null)
                {
                    int qualityPercent;
                    if (MixCalculator.TryQualityPercent(cfg.shakeQualityStandard, product, cfg, out qualityPercent))
                    {
                        if (p.bottles == null) p.bottles = new List<BottleStock>();
                        int count = boon == FratRoute ? cfg.boonStartCrateBottles : cfg.boonStartBottles;
                        if (count > 0) BottleStocks.Add(p.bottles, product.id, qualityPercent, count);
                    }
                }
            }
            else if (boon == RarePalate)
            {
                IngredientData best = HighestValueIngredient(catalog);
                if (best != null && cfg.boonStartIngredientCount > 0)
                {
                    if (p.ingredients == null) p.ingredients = new List<IngredientStock>();
                    IngredientStocks.Add(p.ingredients, best.id, cfg.boonStartIngredientCount);
                }
            }
            else if (boon == BotanyDegree || boon == LabMethod)
            {
                if (!string.IsNullOrEmpty(character.homeProductId) && catalog.FindProduct(character.homeProductId) != null)
                {
                    string key = MixCalculator.RecipeKey(new MixedBatch(character.homeProductId, null, cfg.shakeQualityStandard));
                    if (p.discoveredRecipeIds == null) p.discoveredRecipeIds = new List<string>();
                    if (!p.discoveredRecipeIds.Contains(key))
                    {
                        p.discoveredRecipeIds.Add(key);
                        bool leveledUp;
                        ProgressionSystem.AwardXp(p, cfg.xpFirstSaleNewRecipe, cfg, out leveledUp);
                    }
                }
            }
        }

        private static int ClampRespect(int value, BalanceConfig cfg)
        {
            if (value < cfg.respectMin) return cfg.respectMin;
            if (value > cfg.respectMax) return cfg.respectMax;
            return value;
        }

        /// <summary>The catalog ingredient with the highest valueAdd (ties: lower id, ordinal), or null.</summary>
        public static IngredientData HighestValueIngredient(WorldCatalog catalog)
        {
            if (catalog == null || catalog.ingredients == null) return null;
            IngredientData best = null;
            for (int i = 0; i < catalog.ingredients.Count; i++)
            {
                IngredientData ing = catalog.ingredients[i];
                if (ing == null || string.IsNullOrEmpty(ing.id)) continue;
                if (best == null || ing.valueAdd > best.valueAdd
                    || (ing.valueAdd == best.valueAdd && string.CompareOrdinal(ing.id, best.id) < 0))
                {
                    best = ing;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ sale pricing (GameManager.Sell)

        /// <summary>
        /// Price multiplier from the character's boon for one sale: all-product factor
        /// (Rare Palate), home-product factor (Second Deal), day factor (Regulars), night factor
        /// (Long Odds / Frat Route / Bookie's Ear), quality factor (Chemist's Palette — every
        /// product; Botany Degree — harvest-quality products only), new-recipe value factor
        /// (Lab Method) and the first-batch quality tier step (Chemist's Kit). 1 when no boon
        /// applies or no character is chosen. `mix` is the MixCalculator result for the batch.
        /// </summary>
        public static float SalePriceMultiplier(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog, string productId, bool isNewRecipe, MixResult mix, bool isNight)
        {
            if (player == null || cfg == null || catalog == null) return 1f;
            string boon = ActiveBoonId(player, catalog);
            if (string.IsNullOrEmpty(boon)) return 1f;
            PlayableCharacterData character = CharacterOf(player, catalog);
            bool homeProduct = character != null && !string.IsNullOrEmpty(productId) && productId == character.homeProductId;

            float mult = 1f;
            if (boon == RarePalate) mult *= cfg.boonAllSalesMult;
            if (boon == SecondDeal && homeProduct) mult *= cfg.boonHomeProductSalesMult;
            if (boon == Regulars && !isNight) mult *= cfg.boonDaySalesMult;
            if ((boon == LongOdds || boon == FratRoute || boon == BookiesEar) && isNight) mult *= cfg.boonNightSalesMult;
            if (boon == ChemistsPalette) mult *= cfg.boonQualityMult;
            if (boon == BotanyDegree)
            {
                ProductData product = catalog.FindProduct(productId);
                if (product != null && product.harvestQuality) mult *= cfg.boonQualityMult;
            }
            if (boon == LabMethod && isNewRecipe) mult *= cfg.boonNewRecipeValueMult;
            if (boon == ChemistsKit && isNewRecipe && mix != null)
            {
                mult *= FirstBatchMultiplier(cfg, catalog, productId, mix.quality);
            }
            return mult;
        }

        /// <summary>Price factor of the Chemist's Kit first-batch quality step: next shake tier, or one tier step for harvest products.</summary>
        private static float FirstBatchMultiplier(BalanceConfig cfg, WorldCatalog catalog, string productId, float quality)
        {
            if (cfg.boonFirstBatchQualitySteps <= 0) return 1f;
            float current = quality > 0f ? quality : 1f;
            ProductData product = catalog.FindProduct(productId);
            float target = current;
            if (MixCalculator.UsesShakeQuality(product))
            {
                float[] ladder = { cfg.shakeQualityLow, cfg.shakeQualityStandard, cfg.shakeQualityHigh };
                for (int step = 0; step < cfg.boonFirstBatchQualitySteps; step++)
                {
                    float next = target;
                    for (int i = 0; i < ladder.Length; i++)
                    {
                        if (ladder[i] > target + 1e-4f) { next = ladder[i]; break; }
                    }
                    if (next <= target + 1e-4f) break;
                    target = next;
                }
            }
            else
            {
                float stepSize = Math.Max(0f, cfg.shakeQualityHigh - cfg.shakeQualityStandard);
                target = current + stepSize * cfg.boonFirstBatchQualitySteps;
                float max = MixCalculator.MaxQuality(product, cfg);
                if (target > max) target = max;
            }
            if (target <= current) return 1f;
            return target / current;
        }

        // ------------------------------------------------------------------ site purchase / upgrades / bribes

        /// <summary>Discounted site ask price: The Clipboard (every kind) and The Old Rooms (the character's home production-site kind only).</summary>
        public static int SiteBuyPrice(int askPrice, string siteKind, PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (askPrice <= 0 || cfg == null) return askPrice;
            string boon = ActiveBoonId(player, catalog);
            if (boon == TheClipboard) return Discount(askPrice, cfg.boonSiteBuyDiscount);
            if (boon == TheOldRooms && catalog != null && !string.IsNullOrEmpty(siteKind) && siteKind == HomeProductionSiteKind(catalog, player))
            {
                return Discount(askPrice, cfg.boonSiteBuyDiscount);
            }
            return askPrice;
        }

        /// <summary>Pillar bribe cost: Courtroom Read takes boonBribeDiscount off.</summary>
        public static int BribeCost(int baseCost, PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (baseCost <= 0 || cfg == null) return baseCost;
            return Has(player, catalog, CourtroomRead) ? Discount(baseCost, cfg.boonBribeDiscount) : baseCost;
        }

        /// <summary>
        /// Lab upgrade cost: 0 when the first lab upgrade is free (boonFreeLabUpgrade) for the
        /// boon's eligible scope — Chemist's Kit: any lab-capable owned site; The Old Rooms: the
        /// home production-site kind only. Free only while no owned business has a lab upgrade yet.
        /// </summary>
        public static int LabUpgradeCost(int baseCost, BusinessState business, WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (baseCost < 0 || business == null || cfg == null || state == null || state.player == null) return baseCost;
            if (!cfg.boonFreeLabUpgrade) return baseCost;
            string boon = ActiveBoonId(state.player, catalog);
            if (boon != ChemistsKit && boon != TheOldRooms) return baseCost;
            if (boon == TheOldRooms)
            {
                string kind = HomeProductionSiteKind(catalog, state.player);
                if (string.IsNullOrEmpty(kind) || business.kind != kind) return baseCost;
            }
            if (AnyOwnedLabUpgrade(state)) return baseCost;
            return 0;
        }

        private static bool AnyOwnedLabUpgrade(WorldState state)
        {
            if (state.cities == null) return false;
            for (int ci = 0; ci < state.cities.Count; ci++)
            {
                CityState city = state.cities[ci];
                if (city == null || city.businesses == null) continue;
                for (int bi = 0; bi < city.businesses.Count; bi++)
                {
                    BusinessState b = city.businesses[bi];
                    if (b != null && b.owner == OwnerIds.Player && b.labLevel > 0) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The site kind a character's home product is produced at (the catalog producer whose
        /// productionProductId == the character's homeProductId and productionSiteKind is set),
        /// or "" when none is authored.
        /// </summary>
        public static string HomeProductionSiteKind(WorldCatalog catalog, PlayerProgress player)
        {
            PlayableCharacterData character = CharacterOf(player, catalog);
            if (character == null || string.IsNullOrEmpty(character.homeProductId) || catalog == null || catalog.underlinks == null) return "";
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                UnderlinkData u = catalog.underlinks[i];
                if (u == null) continue;
                if (u.productionProductId == character.homeProductId && !string.IsNullOrEmpty(u.productionSiteKind)) return u.productionSiteKind;
            }
            return "";
        }

        private static int Discount(int price, float fraction)
        {
            if (fraction <= 0f) return price;
            double f = fraction > 1f ? 1.0 : (double)fraction;
            int discounted = (int)Math.Round(price * (1.0 - f), MidpointRounding.AwayFromZero);
            return discounted < 0 ? 0 : discounted;
        }

        // ------------------------------------------------------------------ respect / dialogue gates

        /// <summary>Scales positive Respect gains (Confessional: boonRespectGainMult); negative deltas pass through untouched.</summary>
        public static int RespectGain(int delta, PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (delta <= 0 || cfg == null) return delta;
            if (!Has(player, catalog, Confessional)) return delta;
            return (int)Math.Round(delta * (double)cfg.boonRespectGainMult, MidpointRounding.AwayFromZero);
        }

        /// <summary>The Respect a dialogue RequiresRespect gate actually needs: Confessional -one rung (boonCharmGateRung), River Markers x boonCharmGateMult.</summary>
        public static int CharmGateRespect(int requiresRespect, PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (requiresRespect <= 0 || cfg == null) return requiresRespect;
            string boon = ActiveBoonId(player, catalog);
            if (boon == Confessional)
            {
                int reduced = requiresRespect - cfg.boonCharmGateRung;
                return reduced < 0 ? 0 : reduced;
            }
            if (boon == RiverMarkers)
            {
                float factor = cfg.boonCharmGateMult;
                if (factor < 0f) factor = 0f;
                return (int)Math.Round(requiresRespect * (double)factor, MidpointRounding.AwayFromZero);
            }
            return requiresRespect;
        }

        // ------------------------------------------------------------------ site income / travel / convoys

        /// <summary>Income factor for an owned site: Cage Sense multiplies sites whose BusinessData.scheme is the character's main scheme.</summary>
        public static float SiteIncomeMultiplier(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog, BusinessData def)
        {
            if (def == null || cfg == null) return 1f;
            if (!Has(player, catalog, CageSense)) return 1f;
            PlayableCharacterData character = CharacterOf(player, catalog);
            if (character == null) return 1f;
            return def.scheme == character.mainScheme ? cfg.boonHouseIncomeMult : 1f;
        }

        /// <summary>Travel / convoy travel ticks after boons: Pass Runner adds boonTravelTicksDelta (never below 1; 0 stays 0 = no route).</summary>
        public static int AdjustTravelTicks(int ticks, PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (ticks <= 0 || cfg == null) return ticks;
            if (!Has(player, catalog, PassRunner)) return ticks;
            int adjusted = ticks + cfg.boonTravelTicksDelta;
            return adjusted < 1 ? 1 : adjusted;
        }

        /// <summary>Convoy interdiction risk factor: Pass Runner scales by boonConvoyRiskMult.</summary>
        public static float ConvoyRiskMultiplier(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (cfg == null) return 1f;
            return Has(player, catalog, PassRunner) ? cfg.boonConvoyRiskMult : 1f;
        }

        // ------------------------------------------------------------------ minigame helpers (Gameplay reads these)

        /// <summary>
        /// Window-width multiplier for one of the 32 money-making minigames (Gameplay's runner
        /// multiplies its round / sweet-spot window by this):
        ///   Still Hand — HoldFill defs of the Alcohol scheme;
        ///   Tell / Cold Deck — every SpotTheTell def;
        ///   Second Deal — the card_stack ClickSort def;
        ///   Cage Sense — every ClickSort def.
        /// Returns 1 when no boon applies, the id is unknown or no character is chosen.
        /// </summary>
        public static float MinigameWindowMultiplier(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog, string minigameId)
        {
            if (cfg == null) return 1f;
            string boon = ActiveBoonId(player, catalog);
            if (string.IsNullOrEmpty(boon)) return 1f;
            MinigameDef def = MinigameCatalog.Get(minigameId);
            if (def == null) return 1f;
            switch (boon)
            {
                case StillHand:
                    return def.Scheme == MoneyScheme.Alcohol && def.Template == MinigameTemplate.HoldFill ? cfg.boonMinigameWindowMult : 1f;
                case Tell:
                case ColdDeck:
                    return def.Template == MinigameTemplate.SpotTheTell ? cfg.boonMinigameWindowMult : 1f;
                case SecondDeal:
                    return string.Equals(def.Id, CardStackMinigameId, StringComparison.Ordinal) ? cfg.boonMinigameWindowMult : 1f;
                case CageSense:
                    return def.Template == MinigameTemplate.ClickSort ? cfg.boonClickSortWindowMult : 1f;
                default:
                    return 1f;
            }
        }

        /// <summary>Free retries of a failed minigame per day for the character (Long Odds: boonFreeMinigameRetries), else 0.</summary>
        public static int MinigameFreeRetries(PlayerProgress player, BalanceConfig cfg, WorldCatalog catalog)
        {
            if (cfg == null) return 0;
            return Has(player, catalog, LongOdds) ? cfg.boonFreeMinigameRetries : 0;
        }
    }
}
