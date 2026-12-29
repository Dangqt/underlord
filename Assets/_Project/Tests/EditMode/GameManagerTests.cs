using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    [TestFixture]
    public class GameManagerTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private static DialogueOption Option(WorldCatalog catalog, string treeId, string nodeId, int index)
        {
            DialogueTree tree = catalog.FindDialogueTree(treeId);
            Assert.IsNotNull(tree, "missing tree " + treeId);
            DialogueNode node = tree.FindNode(nodeId);
            Assert.IsNotNull(node, "missing node " + nodeId);
            Assert.IsTrue(index < node.options.Count, "missing option " + index + " in " + treeId + "." + nodeId);
            return node.options[index];
        }

        private static MixedBatch Batch(float quality, params string[] ingredients)
        {
            return new MixedBatch(Slice.ProductBourbon, ingredients, quality);
        }

        // ------------------------------------------------------------------ new game

        [Test]
        public void NewGame_InitialState_ComesFromConfigAndCatalog()
        {
            GameManager gm = Slice.NewGame();
            WorldState s = gm.State;

            Assert.AreEqual(SaveMigration.CurrentVersion, s.schemaVersion);
            Assert.AreEqual(7L, s.tickIndex); // Day 1, 07:00
            Assert.AreEqual(0L, s.lastSimUtc);
            Assert.AreEqual(1, s.player.level);
            Assert.AreEqual(0, s.player.xp);
            Assert.AreEqual(10, s.player.respect);
            Assert.AreEqual(50, s.player.cleanCash);
            Assert.AreEqual(0, s.player.dirtyCash);
            Assert.AreEqual(Slice.Ashford, s.player.homeCityId);
            Assert.AreEqual(Slice.Ashford, s.player.currentCityId);
            Assert.AreEqual(0, s.player.underlings.Count);
            Assert.AreEqual(0, s.player.strikes);
            Assert.AreEqual(0, s.log.Count);

            Assert.AreEqual(2, s.cities.Count);
            CityState ashford = s.FindCity(Slice.Ashford);
            Assert.IsNotNull(ashford);
            Assert.AreEqual(Slice.FactionReds, ashford.ownerFactionId);
            Assert.AreEqual(Slice.UnderlinkAce, ashford.underlinkId);
            Assert.AreEqual(0, ashford.heat);
            Assert.AreEqual(0, ashford.unrest);
            Assert.AreEqual(3, ashford.businesses.Count);
            BusinessState hq = Find(ashford, Slice.HqAshford);
            BusinessState spur = Find(ashford, Slice.SpurAshford);
            BusinessState diner = Find(ashford, Slice.DinerAshford);
            Assert.AreEqual(Slice.FactionReds, hq.owner); // HQ starts with the ruling faction
            Assert.AreEqual(100, hq.integrity);
            Assert.AreEqual(OwnerIds.Neutral, spur.owner); // non-HQ sites start neutral
            Assert.AreEqual(Slice.KindDiveBar, spur.kind);
            Assert.AreEqual(0, spur.stockpile);
            Assert.AreEqual(OwnerIds.Neutral, diner.owner);

            CityState cityB = s.FindCity(Slice.CityB);
            Assert.AreEqual(Slice.FactionBlues, cityB.ownerFactionId);
            Assert.AreEqual(Slice.UnderlinkBruno, cityB.underlinkId);
            Assert.AreEqual(2, cityB.businesses.Count);
        }

        private static BusinessState Find(CityState city, string siteId)
        {
            for (int i = 0; i < city.businesses.Count; i++)
            {
                if (city.businesses[i].siteId == siteId) return city.businesses[i];
            }
            Assert.Fail("site not found: " + siteId);
            return null;
        }

        [Test]
        public void NewGame_UsesConfigStartingCity_NotAHardcodedName()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.startingCityId = Slice.CityB;
            GameManager gm = Slice.NewGame(cfg);
            Assert.AreEqual(Slice.CityB, gm.State.player.homeCityId);
            Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
        }

        [Test]
        public void NewGame_UnknownStartingCity_FallsBackToFirstCatalogCity()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.startingCityId = "no_such_city";
            GameManager gm = Slice.NewGame(cfg);
            Assert.AreEqual(Slice.Ashford, gm.State.player.homeCityId);
        }

        [Test]
        public void NewGame_DefaultConfig_EmptyStartingCityId_StartsInFirstCatalogCity()
        {
            // BalanceConfig().startingCityId is "" — Core holds no city id literal; the first
            // catalog city is the start. Slice.BuildCatalog() lists Ashford first.
            BalanceConfig cfg = new BalanceConfig();
            Assert.AreEqual("", cfg.startingCityId);
            GameManager gm = Slice.NewGame(cfg);
            Assert.AreEqual(Slice.Ashford, gm.State.player.homeCityId);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);

            // Same rule with a catalog whose first city is not Ashford: the first entry wins.
            WorldCatalog catalog = Slice.BuildCatalog();
            CityData first = catalog.cities[0];
            catalog.cities.RemoveAt(0);
            catalog.cities.Insert(0, new CityData
            {
                id = "first_city",
                displayName = "First City",
                startingFactionId = Slice.FactionReds,
                businessSites = new List<string>()
            });
            GameManager gm2 = Slice.NewGame(new BalanceConfig(), catalog);
            Assert.AreEqual("first_city", gm2.State.player.homeCityId);
            Assert.IsNotNull(first);
        }

        [Test]
        public void NewGame_RaisesStateReplacedAndRefreshEvents()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                Assert.AreEqual(1, rec.StateReplacedCount);
                Assert.AreEqual(1, rec.CashCount);
                Assert.AreEqual(1, rec.RespectCount);
                Assert.AreEqual(1, rec.TimeCount);
                Assert.AreEqual(7L, rec.LastTick);
                Assert.AreEqual(2, rec.HeatCount); // one per city
                Assert.AreEqual(1, rec.XpCount);
                Assert.AreEqual(1, rec.BottlesCount); // carried 0, crate 0
                Assert.AreEqual(0, rec.LastCarriedBottles);
                Assert.AreEqual(0, rec.LastCrateBottles);
                Assert.AreEqual(0, rec.TributeDueCount);
                Assert.AreEqual(0, rec.RunEndedCount);
                Assert.AreEqual(RunOutcomes.InProgress, gm.RunOutcome);
                Assert.AreEqual("", gm.RunOutcomeReason);
                Assert.IsFalse(gm.IsRunOver);
            }
        }

        // ------------------------------------------------------------------ sales

        [Test]
        public void Sell_DayPrice_PaysDirtyCash_AndAwardsXp()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.CashCount = 0;
                rec.XpCount = 0;

                SaleResult r = gm.Sell(Batch(1.0f, "hot_sauce")); // day tick 7: 18 + 5 = 23

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(23, r.price);
                Assert.AreEqual(23, r.paid);
                Assert.AreEqual(23, gm.State.player.dirtyCash);
                Assert.AreEqual(Slice.EffectBigHead, r.dominantEffectId);
                Assert.IsTrue(r.firstSaleOfRecipe);
                Assert.AreEqual(6, r.xpAwarded); // 1 any sale + 5 first sale of a new recipe
                Assert.AreEqual(6, gm.State.player.xp);
                Assert.AreEqual(1, r.level);
                Assert.AreEqual(1, rec.CashCount);
                Assert.AreEqual(1, rec.XpCount);
            }
        }

        [Test]
        public void Sell_NightPrice_Is150Percent()
        {
            GameManager gm = Slice.NewGame();
            gm.State.tickIndex = 20; // Day 1, 20:00 night
            SaleResult r = gm.Sell(Batch(1.0f, "hot_sauce")); // 23 * 1.5 = 34.5 -> 35
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(35, r.price);
            Assert.AreEqual(35, gm.State.player.dirtyCash);
        }

        [Test]
        public void Sell_FirstSaleOfRecipe_IsAwardedOnce_PerOrderedRecipeKey()
        {
            GameManager gm = Slice.NewGame();
            SaleResult first = gm.Sell(Batch(1.0f, "hot_sauce", "pickle_juice"));
            Assert.IsTrue(first.firstSaleOfRecipe);
            Assert.AreEqual(6, first.xpAwarded);

            SaleResult second = gm.Sell(Batch(0.8f, "hot_sauce", "pickle_juice")); // same order/recipe, different quality -> same key
            Assert.IsFalse(second.firstSaleOfRecipe);
            Assert.AreEqual(1, second.xpAwarded);
            Assert.AreEqual(7, gm.State.player.xp);

            // Order-sensitive mixing: reversed ingredient order is a different recipe key.
            SaleResult reordered = gm.Sell(Batch(1.0f, "pickle_juice", "hot_sauce"));
            Assert.IsTrue(reordered.firstSaleOfRecipe, "reversed order is its own recipe");
            Assert.AreEqual(6, reordered.xpAwarded);
            Assert.AreEqual(13, gm.State.player.xp);

            SaleResult third = gm.Sell(Batch(1.0f, "hot_sauce")); // new recipe
            Assert.IsTrue(third.firstSaleOfRecipe);
            Assert.AreEqual(6, third.xpAwarded);
            Assert.AreEqual(19, gm.State.player.xp);
            Assert.AreEqual(3, gm.State.player.discoveredRecipeIds.Count);
            Assert.IsTrue(gm.State.player.discoveredRecipeIds.Contains("bourbon|hot_sauce,pickle_juice"));
            Assert.IsTrue(gm.State.player.discoveredRecipeIds.Contains("bourbon|pickle_juice,hot_sauce"));
        }

        [Test]
        public void Sell_DirtyCap_LimitsPayment_ButStillAwardsXp()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(490);
            SaleResult r = gm.Sell(Batch(1.0f, "hot_sauce")); // price 23, only $10 room
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(23, r.price);
            Assert.AreEqual(10, r.paid);
            Assert.AreEqual(500, gm.State.player.dirtyCash);
            Assert.AreEqual(6, r.xpAwarded);

            SaleResult full = gm.Sell(Batch(1.0f, "hot_sauce")); // same recipe again, wallet already at the cap
            Assert.IsTrue(full.success, full.error);
            Assert.AreEqual(0, full.paid);
            Assert.AreEqual(500, gm.State.player.dirtyCash);
            Assert.IsFalse(full.firstSaleOfRecipe);
            Assert.AreEqual(1, full.xpAwarded);
        }

        [Test]
        public void Sell_InvalidBatch_FailsWithoutChangingState()
        {
            GameManager gm = Slice.NewGame();
            string before = StateSnapshot.Dump(gm.State);
            SaleResult r = gm.Sell(Batch(1.0f, "hot_sauce", "pickle_juice", "cough_syrup", "energy_drink"));
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("too many"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
        }

        // ------------------------------------------------------------------ dialogue

        [Test]
        public void Dialogue_CharmDarlene_RequiresRespect30()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                DialogueOption charm = Option(_catalog, Slice.TreeRecruitDarlene, "offer", 0);
                Assert.AreEqual(30, charm.requiresRespect);

                DialogueResult blocked = gm.ApplyDialogueOption(charm, Slice.Darlene);
                Assert.IsFalse(blocked.success);
                Assert.IsTrue(blocked.error.Contains("Respect 30"), blocked.error);
                Assert.AreEqual(10, gm.State.player.respect);
                Assert.AreEqual(0, gm.State.player.underlings.Count);

                gm.AddRespect(20); // -> 30
                rec.WorldEventCount = 0;
                DialogueResult ok = gm.ApplyDialogueOption(charm, Slice.Darlene);

                Assert.IsTrue(ok.success, ok.error);
                Assert.AreEqual(DialogueAction.RecruitWorker, ok.action);
                Assert.AreEqual("charm_accept", ok.nextId);
                Assert.IsTrue(ok.actionExecuted);
                Assert.AreEqual(40, gm.State.player.respect); // +10
                Assert.AreEqual(1, gm.State.player.underlings.Count);
                Assert.AreEqual(Slice.Darlene, gm.State.player.underlings[0].underlingId);
                Assert.AreEqual("", gm.State.player.underlings[0].cityId); // unassigned until TryAssignUnderling
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.WorkerRecruited));
            }
        }

        [Test]
        public void Dialogue_CutInDarlene_Costs100Dirty_CleanCashIsNeverUsed()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(40);
            gm.AddCleanCash(50); // dirty 40, clean 100
            DialogueOption cutIn = Option(_catalog, Slice.TreeRecruitDarlene, "offer", 1);

            // $40 dirty + $100 clean cannot pay a $100 dirty cost.
            string before = StateSnapshot.Dump(gm.State);
            DialogueResult denied = gm.ApplyDialogueOption(cutIn, Slice.Darlene);
            Assert.IsFalse(denied.success);
            Assert.IsTrue(denied.error.Contains("insufficient dirty cash"), denied.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));

            gm.AddDirtyCash(60); // dirty 100, clean 100
            DialogueResult r = gm.ApplyDialogueOption(cutIn, Slice.Darlene);

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(-100, r.cashDelta);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(100, gm.State.player.cleanCash); // untouched
            Assert.AreEqual(15, gm.State.player.respect); // +5
            Assert.AreEqual(1, gm.State.player.underlings.Count);
        }

        [Test]
        public void Dialogue_CutInDarlene_InsufficientDirty_FailsAtomically()
        {
            GameManager gm = Slice.NewGame(); // clean 50, dirty 0
            string before = StateSnapshot.Dump(gm.State);
            DialogueOption cutIn = Option(_catalog, Slice.TreeRecruitDarlene, "offer", 1);

            DialogueResult r = gm.ApplyDialogueOption(cutIn, Slice.Darlene);

            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("insufficient dirty cash"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
        }

        [Test]
        public void Dialogue_CharmRandy_RequiresRespect40_BuysForZeroCash_AddsTakeoverXp()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                DialogueOption charm = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 0);
                Assert.AreEqual(40, charm.requiresRespect);

                DialogueResult blocked = gm.ApplyDialogueOption(charm, Slice.SpurAshford);
                Assert.IsFalse(blocked.success);
                Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);

                gm.AddRespect(30); // -> 40
                rec.WorldEventCount = 0;
                rec.LevelUpCount = 0;
                DialogueResult ok = gm.ApplyDialogueOption(charm, Slice.SpurAshford);

                Assert.IsTrue(ok.success, ok.error);
                Assert.AreEqual(DialogueAction.BuyBusiness, ok.action);
                Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
                Assert.AreEqual(50, gm.State.player.cleanCash); // charm costs no cash
                Assert.AreEqual(0, gm.State.player.dirtyCash);
                Assert.AreEqual(50, gm.State.player.respect); // 40 + 10
                Assert.AreEqual(20, gm.State.player.xp);      // business takeover XP
                Assert.AreEqual(1, gm.State.player.level);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.BusinessBought));
            }
        }

        [Test]
        public void Dialogue_CutInRandy_Costs300DirtyOnly_250DirtyPlusCleanFailsUntouched()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(250);
            gm.AddCleanCash(50); // dirty 250, clean 100 (total 350, but only $250 is dirty)
            DialogueOption cutIn = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 1);

            // §05: The Rusty Spur "Costs $300 dirty". Clean cash must not make up the shortfall.
            string before = StateSnapshot.Dump(gm.State);
            DialogueResult denied = gm.ApplyDialogueOption(cutIn, Slice.SpurAshford);
            Assert.IsFalse(denied.success);
            Assert.IsTrue(denied.error.Contains("insufficient dirty cash"), denied.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
            Assert.AreEqual(250, gm.State.player.dirtyCash);
            Assert.AreEqual(100, gm.State.player.cleanCash);
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);

            gm.AddDirtyCash(50); // dirty 300, clean 100
            DialogueResult r = gm.ApplyDialogueOption(cutIn, Slice.SpurAshford);

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(100, gm.State.player.cleanCash); // untouched
            Assert.AreEqual(15, gm.State.player.respect);   // 10 + 5
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
            Assert.AreEqual(20, gm.State.player.xp);
        }

        [Test]
        public void Dialogue_IntimidateOption_Adds15Heat_ThenIntimidatedPrice200()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(200);
            DialogueOption intimidate = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 2);

            DialogueResult r = gm.ApplyDialogueOption(intimidate);

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(DialogueAction.None, r.action);
            Assert.IsFalse(r.actionExecuted);
            Assert.AreEqual("intimidated", r.nextId);
            Assert.AreEqual(15, gm.GetCity(Slice.Ashford).heat);
            Assert.AreEqual(200, gm.State.player.dirtyCash); // intimidate itself costs no cash

            DialogueOption buy = Option(_catalog, Slice.TreeBuyTheSpur, "intimidated", 0);
            Assert.AreEqual(-200, buy.cashDelta);
            DialogueResult bought = gm.ApplyDialogueOption(buy, Slice.SpurAshford);
            Assert.IsTrue(bought.success, bought.error);
            Assert.AreEqual(OwnerIds.Player, gm.State.FindBusiness(Slice.SpurAshford, out _).owner);
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(50, gm.State.player.cleanCash); // clean cash untouched
        }

        [Test]
        public void Dialogue_EndAndNone_Options()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.WorldEventCount = 0;
                DialogueOption end = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 3);
                DialogueResult r = gm.ApplyDialogueOption(end);
                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(DialogueAction.End, r.action);
                Assert.IsTrue(r.actionExecuted);
                Assert.AreEqual("", r.nextId);
                Assert.AreEqual(0, rec.WorldEventCount);
                Assert.AreEqual(10, gm.State.player.respect);
            }
        }

        [Test]
        public void Dialogue_UnknownAction_AndBadTargets_FailAtomically()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(300);
            string before = StateSnapshot.Dump(gm.State);

            DialogueResult badAction = gm.ApplyDialogueOption(new DialogueOption { action = "Dance" });
            Assert.IsFalse(badAction.success);
            Assert.IsTrue(badAction.error.Contains("unknown dialogue action"), badAction.error);

            DialogueResult nullOption = gm.ApplyDialogueOption(null);
            Assert.IsFalse(nullOption.success);

            DialogueOption recruit = Option(_catalog, Slice.TreeRecruitDarlene, "offer", 1);
            DialogueResult noTarget = gm.ApplyDialogueOption(recruit, null);
            Assert.IsFalse(noTarget.success);
            Assert.IsTrue(noTarget.error.Contains("targetId"), noTarget.error);

            DialogueResult unknownUnderling = gm.ApplyDialogueOption(recruit, "nobody");
            Assert.IsFalse(unknownUnderling.success);
            Assert.IsTrue(unknownUnderling.error.Contains("unknown underling"), unknownUnderling.error);

            DialogueOption buy = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 1);
            DialogueResult noSite = gm.ApplyDialogueOption(buy, "");
            Assert.IsFalse(noSite.success);
            Assert.IsTrue(noSite.error.Contains("targetId"), noSite.error);

            DialogueResult unknownSite = gm.ApplyDialogueOption(buy, "nowhere");
            Assert.IsFalse(unknownSite.success);
            Assert.IsTrue(unknownSite.error.Contains("unknown site"), unknownSite.error);

            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // nothing changed

            // Already owned -> fails without charging.
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            int dirtyAfterBuy = gm.State.player.dirtyCash;
            DialogueResult alreadyOwned = gm.ApplyDialogueOption(buy, Slice.SpurAshford);
            Assert.IsFalse(alreadyOwned.success);
            Assert.IsTrue(alreadyOwned.error.Contains("already owned"), alreadyOwned.error);
            Assert.AreEqual(dirtyAfterBuy, gm.State.player.dirtyCash);
        }

        [Test]
        public void Dialogue_HeatDelta_AppliesToContextCity()
        {
            GameManager gm = Slice.NewGame();
            DialogueOption intimidate = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 2);
            DialogueResult r = gm.ApplyDialogueOption(intimidate, null, Slice.CityB);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(15, gm.GetCity(Slice.CityB).heat);
            Assert.AreEqual(0, gm.GetCity(Slice.Ashford).heat);
        }

        [Test]
        public void Dialogue_HeatDelta_ToUnknownCity_FailsAtomically()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(120);
            gm.AddRespect(20);
            DialogueOption intimidate = Option(_catalog, Slice.TreeBuyTheSpur, "pitch", 2); // heatDelta 15
            string before = StateSnapshot.Dump(gm.State);

            DialogueResult r = gm.ApplyDialogueOption(intimidate, null, "no_such_city");

            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("unknown city"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // respect, cash, heat, everything untouched

            // An unknown context city is harmless when the option carries no heat delta.
            DialogueOption calm = new DialogueOption { action = DialogueActions.EndName, cashDelta = 0, respectDelta = 2, heatDelta = 0 };
            DialogueResult ok = gm.ApplyDialogueOption(calm, null, "no_such_city");
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(32, gm.State.player.respect);
        }

        [Test]
        public void Dialogue_PositiveCashDelta_PaysDirtyCash_RespectClamped()
        {
            GameManager gm = Slice.NewGame();
            gm.AddRespect(90); // -> 100
            DialogueOption bribe = new DialogueOption { action = DialogueActions.EndName, cashDelta = 25, respectDelta = 10, heatDelta = -5 };
            DialogueResult r = gm.ApplyDialogueOption(bribe);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(25, gm.State.player.dirtyCash);
            Assert.AreEqual(100, gm.State.player.respect); // clamped
            Assert.AreEqual(0, gm.GetCity(Slice.Ashford).heat); // clamped at heatMin
        }

        // ------------------------------------------------------------------ buying businesses & city control

        [Test]
        public void BuyBusiness_AtAskingPrice_RequiresDirtyCashOnly_AndAwardsXp20()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.AddDirtyCash(250);
                gm.AddCleanCash(50); // dirty 250, clean 100
                rec.WorldEventCount = 0;
                rec.WorldEvents.Clear();
                rec.XpCount = 0;

                // $250 dirty + $100 clean cannot buy a $300 dirty business.
                string before = StateSnapshot.Dump(gm.State);
                CoreResult denied = gm.TryBuyBusiness(Slice.SpurAshford); // askPrice 300
                Assert.IsFalse(denied.success);
                Assert.IsTrue(denied.error.Contains("insufficient dirty cash"), denied.error);
                Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
                Assert.AreEqual(0, rec.WorldEventCount);
                Assert.AreEqual(0, rec.XpCount);

                gm.AddDirtyCash(50); // dirty 300, clean 100
                CoreResult r = gm.TryBuyBusiness(Slice.SpurAshford);

                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(0, gm.State.player.dirtyCash);
                Assert.AreEqual(100, gm.State.player.cleanCash); // untouched
                BusinessState spur = gm.State.FindBusiness(Slice.SpurAshford, out _);
                Assert.AreEqual(OwnerIds.Player, spur.owner);
                Assert.AreEqual(100, spur.integrity);
                Assert.AreEqual(20, gm.State.player.xp);
                Assert.IsTrue(rec.WorldEvents.Exists(e => e.type == WorldEventTypes.BusinessBought && e.targetId == Slice.SpurAshford));
                Assert.AreEqual(1, rec.XpCount);
            }
        }

        [Test]
        public void BuyBusiness_InsufficientDirtyCash_FailsWithoutChanges()
        {
            GameManager gm = Slice.NewGame(); // $50 clean, $0 dirty; Spur costs $300 dirty
            string before = StateSnapshot.Dump(gm.State);
            CoreResult r = gm.TryBuyBusiness(Slice.SpurAshford);
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("insufficient dirty cash"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State));
        }

        [Test]
        public void TrySpend_StillUsesDirtyFirstThenClean_ForGenericPurchases()
        {
            GameManager gm = Slice.NewGame();
            gm.AddDirtyCash(30); // clean 50, dirty 30
            Assert.IsTrue(gm.TrySpend(50)); // 30 dirty + 20 clean
            Assert.AreEqual(0, gm.State.player.dirtyCash);
            Assert.AreEqual(30, gm.State.player.cleanCash);
            Assert.IsFalse(gm.TrySpend(31)); // only $30 left
            Assert.AreEqual(30, gm.State.player.cleanCash);
        }

        [Test]
        public void BuyBusiness_UnknownOrAlreadyOwned_Fails()
        {
            GameManager gm = Slice.NewGame();
            Assert.IsFalse(gm.TryBuyBusiness("nope").success);
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            CoreResult again = gm.TryBuyBusiness(Slice.SpurAshford, 0);
            Assert.IsFalse(again.success);
            Assert.IsTrue(again.error.Contains("already owned"), again.error);
        }

        [Test]
        public void BuyBusiness_MissingBusinessDataForKind_FailsAtomically_NeverFree()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.businesses.RemoveAll(delegate (BusinessData b) { return b != null && b.kind == Slice.KindDiner; });
            GameManager gm = Slice.NewGame(_cfg, catalog);
            gm.AddDirtyCash(500);
            string before = StateSnapshot.Dump(gm.State);

            CoreResult r = gm.TryBuyBusiness(Slice.DinerAshford); // no BusinessData for kind "diner"

            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("unknown business kind 'diner'"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(gm.State)); // no ownership change, no XP, no cash move
            Assert.AreEqual(OwnerIds.Neutral, gm.State.FindBusiness(Slice.DinerAshford, out _).owner);

            // The explicit-price overload is the caller's contract (price 0 still means free, e.g. HQ/tests).
            Assert.IsTrue(gm.TryBuyBusiness(Slice.DinerAshford, 0).success);
        }

        [Test]
        public void CityControl_HQAlone_IsNotEnough()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.HqAshford, 0);
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(20, gm.State.player.xp);
        }

        [Test]
        public void CityControl_SixtyPercentWithoutHQ_IsNotEnough()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.TryBuyBusiness(Slice.DinerAshford, 0); // 2 of 3 = 66% but no HQ
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(40, gm.State.player.xp);

            // Buying the HQ now completes HQ + 60% -> capture, +100 XP (first capture).
            CoreResult r = gm.TryBuyBusiness(Slice.HqAshford, 0);
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(160, gm.State.player.xp); // 3 takeaways * 20 + 100 first capture
            Assert.AreEqual(2, gm.State.player.level); // 160 >= 100
            Assert.AreEqual(1, gm.State.player.capturedCityIds.Count);
            Assert.AreEqual(Slice.Ashford, gm.State.player.capturedCityIds[0]);
            Assert.IsTrue(gm.State.log.Exists(e => e.type == WorldEventTypes.CityCaptured));
        }

        [Test]
        public void CityControl_CaptureHappensAsSoonAsThresholdIsMet_AndIsCountedOnce()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(1000, gm.TributeQuota());
            gm.TryBuyBusiness(Slice.HqAshford, 0);      // HQ only (33%) -> no capture
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);    // HQ + 2 of 3 sites (66%) -> capture, +100 XP
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(140, gm.State.player.xp);   // 2 * 20 + 100
            gm.TryBuyBusiness(Slice.DinerAshford, 0);   // +20, no second capture bonus
            Assert.AreEqual(160, gm.State.player.xp);
            Assert.AreEqual(1, gm.OwnedCityCount());
            Assert.AreEqual(1500, gm.TributeQuota());

            // Re-evaluating with no change is idempotent (no extra XP, no extra event).
            int logCount = gm.State.log.Count;
            gm.RefreshCityControl(Slice.Ashford);
            Assert.AreEqual(160, gm.State.player.xp);
            Assert.AreEqual(logCount, gm.State.log.Count);
        }

        [Test]
        public void CityControl_UsesConfigCaptureControlPercent()
        {
            BalanceConfig cfg = Slice.NewConfig();
            cfg.captureControlPercent = 100; // need HQ + every site
            GameManager gm = Slice.NewGame(cfg);
            gm.TryBuyBusiness(Slice.HqAshford, 0);
            gm.TryBuyBusiness(Slice.SpurAshford, 0); // HQ + 66% is not enough at 100%
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            gm.TryBuyBusiness(Slice.DinerAshford, 0); // HQ + 100% -> capture
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.AreEqual(160, gm.State.player.xp);
            Assert.IsTrue(CityControl.Controls(gm.GetCity(Slice.Ashford), OwnerIds.Player, _catalog, cfg));
            Assert.IsTrue(CityControl.Controls(gm.GetCity(Slice.Ashford), OwnerIds.Player, _catalog, Slice.NewConfig())); // default 60%: 3 of 3 is enough
        }

        [Test]
        public void CityControl_LosingHQ_FlipsCityBack()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.HqAshford, 0);
            gm.TryBuyBusiness(Slice.SpurAshford, 0);
            gm.TryBuyBusiness(Slice.DinerAshford, 0);
            Assert.AreEqual(OwnerIds.Player, gm.GetCity(Slice.Ashford).ownerFactionId);

            // Simulate a rival taking the HQ back.
            gm.State.FindBusiness(Slice.HqAshford, out _).owner = Slice.FactionReds;
            CoreResult r = gm.RefreshCityControl(Slice.Ashford);

            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            Assert.IsTrue(gm.State.log.Exists(e => e.type == WorldEventTypes.CityLost));
            Assert.AreEqual(0, gm.OwnedCityCount());
        }

        // ------------------------------------------------------------------ crew

        [Test]
        public void Recruit_And_AssignUnderling_Rules()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.underlinks.Add(new UnderlinkData { id = "cousin", displayName = "Cousin", factionId = "", competence = 50 });
            GameManager gm = Slice.NewGame(_cfg, catalog);

            Assert.IsFalse(gm.TryRecruitWorker("nobody").success);
            Assert.IsTrue(gm.TryRecruitWorker(Slice.Darlene).success);
            Assert.IsFalse(gm.TryRecruitWorker(Slice.Darlene).success); // already recruited
            Assert.IsTrue(gm.TryRecruitWorker("cousin").success);
            Assert.AreEqual(2, gm.State.player.underlings.Count);

            // Cannot assign to a city where the player owns no business (Ashford is reds-owned at start
            // and the player owns nothing there yet).
            CoreResult noPresence = gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
            Assert.IsFalse(noPresence.success);
            Assert.IsTrue(noPresence.error.Contains("no business owned in city"), noPresence.error);
            Assert.IsFalse(gm.TryAssignUnderling(Slice.Darlene, "nowhere").success);
            Assert.IsFalse(gm.TryAssignUnderling("nobody", Slice.Ashford).success);

            // Owning just the Spur is enough to assign Darlene to Ashford, even though Ashford is
            // still Reds-owned (M3 slice ruling: no city capture needed for Darlene).
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.AreEqual(Slice.FactionReds, gm.GetCity(Slice.Ashford).ownerFactionId);
            CoreResult assigned = gm.TryAssignUnderling(Slice.Darlene, Slice.Ashford);
            Assert.IsTrue(assigned.success, assigned.error);
            Assert.AreEqual(Slice.Ashford, gm.FindAssignment(Slice.Darlene).cityId);

            // One underling per city.
            CoreResult second = gm.TryAssignUnderling("cousin", Slice.Ashford);
            Assert.IsFalse(second.success);
            Assert.IsTrue(second.error.Contains("already has underling"), second.error);

            // Empty cityId unassigns.
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, "").success);
            Assert.AreEqual("", gm.FindAssignment(Slice.Darlene).cityId);
            Assert.IsTrue(gm.TryAssignUnderling("cousin", Slice.Ashford).success);

            // A business in a rival city (city_b) also allows assignment there.
            Assert.IsTrue(gm.TryBuyBusiness(Slice.StoreCityB, 0).success);
            Assert.AreEqual(Slice.FactionBlues, gm.GetCity(Slice.CityB).ownerFactionId);
            Assert.IsTrue(gm.TryAssignUnderling(Slice.Darlene, Slice.CityB).success);
            Assert.AreEqual(Slice.CityB, gm.FindAssignment(Slice.Darlene).cityId);
        }

        // ------------------------------------------------------------------ time, travel, sleep, catch-up

        [Test]
        public void Travel_LockedCity_Fails_AndUnlockedCity_Advances2TicksAndSaves()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);

            CoreResult locked = gm.Travel(Slice.CityB);
            Assert.IsFalse(locked.success);
            Assert.IsTrue(locked.error.Contains("locked"), locked.error);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);
            Assert.AreEqual(7L, gm.State.tickIndex);
            Assert.IsFalse(saves.HasSave());

            Assert.IsFalse(gm.Travel("nowhere").success);
            gm.AddXp(100); // level 2 unlocks City B
            CoreResult ok = gm.Travel(Slice.CityB);

            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(9L, gm.State.tickIndex); // +2 ticks
            Assert.AreEqual(Slice.CityB, gm.State.player.currentCityId);
            Assert.AreEqual(Slice.Ashford, gm.State.player.homeCityId);
            Assert.IsTrue(saves.HasSave()); // travel autosaves

            Assert.IsFalse(gm.Travel(Slice.CityB).success); // already there
            CoreResult back = gm.Travel(Slice.Ashford);
            Assert.IsTrue(back.success, back.error);
            Assert.AreEqual(11L, gm.State.tickIndex);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);
        }

        [Test]
        public void Travel_UsesAuthoredRouteTicks_ElseConfigTicks()
        {
            WorldCatalog catalog = Slice.BuildCatalog();
            catalog.routes.Add(new RouteData { fromCityId = Slice.CityB, toCityId = Slice.Ashford, travelTicks = 5 });
            GameManager gm = Slice.NewGame(_cfg, catalog);
            Assert.AreEqual(2, gm.TravelTicksFor(Slice.Ashford, Slice.CityB));
            Assert.AreEqual(5, gm.TravelTicksFor(Slice.CityB, Slice.Ashford));

            gm.AddXp(100);
            gm.Travel(Slice.CityB); // tick 9
            gm.Travel(Slice.Ashford); // +5 -> tick 14
            Assert.AreEqual(14L, gm.State.tickIndex);
        }

        [Test]
        public void Sleep_AdvancesToNext07_AndSaves()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);

            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            Assert.AreEqual(7L, gm.State.tickIndex); // Day 1 07:00
            int advanced = gm.Sleep();
            Assert.AreEqual(24, advanced);
            Assert.AreEqual(31L, gm.State.tickIndex); // Day 2 07:00
            Assert.AreEqual(2, GameClock.DayOf(gm.State.tickIndex, _cfg));
            Assert.AreEqual(7, GameClock.HourOf(gm.State.tickIndex, _cfg));
            Assert.IsTrue(saves.HasSave());

            gm.State.tickIndex = 9; // Day 1 09:00 -> Day 2 07:00
            Assert.AreEqual(22, gm.Sleep());
            Assert.AreEqual(31L, gm.State.tickIndex);

            gm.State.tickIndex = 25; // Day 2 01:00 -> Day 2 07:00
            Assert.AreEqual(6, gm.Sleep());
            Assert.AreEqual(31L, gm.State.tickIndex);
        }

        [Test]
        public void AdvanceTick_RaisesTimeEvent_AndAutosavesAtDayRollover()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                MemorySaveStore store = new MemorySaveStore();
                SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
                GameManager gm = new GameManager(_cfg, _catalog, saves);
                gm.NewGame();
                rec.TimeCount = 0;

                gm.AdvanceTick();
                Assert.AreEqual(8L, gm.State.tickIndex);
                Assert.AreEqual(1, rec.TimeCount);
                Assert.AreEqual(8L, rec.LastTick);
                Assert.AreEqual(0, rec.DayRolledCount);
                Assert.IsFalse(saves.HasSave()); // not a rollover

                gm.State.tickIndex = 23;
                gm.AddHeat(Slice.Ashford, 10);
                rec.DayRolledCount = 0;
                rec.HeatCount = 0;
                rec.HeatCityIds.Clear();
                gm.AdvanceTick(); // -> tick 24: day 2 begins, heat decays 10 -> 6 (-3, -1 beat_cops tier)

                Assert.AreEqual(1, rec.DayRolledCount);
                Assert.AreEqual(2, rec.LastDayRolled);
                Assert.IsTrue(rec.HeatCityIds.Contains(Slice.Ashford));
                Assert.AreEqual(6, gm.GetCity(Slice.Ashford).heat);
                Assert.IsTrue(saves.HasSave()); // day rollover autosaves
            }
        }

        [Test]
        public void AdvanceTicks_NegativeOrZero_DoesNothing()
        {
            GameManager gm = Slice.NewGame();
            Assert.AreEqual(0, gm.AdvanceTicks(0));
            Assert.AreEqual(0, gm.AdvanceTicks(-5));
            Assert.AreEqual(7L, gm.State.tickIndex);
        }

        [Test]
        public void OfflineCatchUp_Direct_CapsAt72_AndRaisesEvents()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                gm.State.lastSimUtc = 1000;
                rec.TimeCount = 0;

                int ticks = gm.ApplyOfflineCatchUp(1000 + 3L * 24 * 3600); // 3 days of real time

                Assert.AreEqual(72, ticks);
                Assert.AreEqual(7L + 72, gm.State.tickIndex);
                Assert.AreEqual(1000 + 3L * 24 * 3600, gm.State.lastSimUtc);
                Assert.AreEqual(72, rec.TimeCount);
            }
        }

        [Test]
        public void OfflineCatchUp_PartialTicks_AndFutureClock()
        {
            GameManager gm = Slice.NewGame();
            gm.State.lastSimUtc = 1000;
            Assert.AreEqual(2, gm.ApplyOfflineCatchUp(1025)); // 25 s -> 2 ticks (5 s discarded)
            Assert.AreEqual(9L, gm.State.tickIndex);
            Assert.AreEqual(1025, gm.State.lastSimUtc);

            // Clock tampering: lastSimUtc in the future -> 0 ticks, baseline resynced.
            gm.State.lastSimUtc = 5000;
            long tickBefore = gm.State.tickIndex;
            Assert.AreEqual(0, gm.ApplyOfflineCatchUp(1000));
            Assert.AreEqual(tickBefore, gm.State.tickIndex);
            Assert.AreEqual(1000, gm.State.lastSimUtc);
        }

        [Test]
        public void LoadGame_AppliesOfflineCatchUp_AndBuildsDigest()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);

            long clock = 1000000;
            GameManager gm1 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
            gm1.NewGame();
            Assert.AreEqual(1000000, gm1.State.lastSimUtc);
            gm1.AdvanceTicks(5); // tick 12
            Assert.IsTrue(gm1.SaveNow());
            long savedTick = gm1.State.tickIndex;

            using (EventRecorder rec = new EventRecorder())
            {
                clock = 1000000 + 300; // 300 s -> 30 ticks
                GameManager gm2 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
                SaveLoadResult result = gm2.LoadGame();

                Assert.IsTrue(result.success, result.error);
                Assert.AreEqual(30, result.catchUpTicks);
                Assert.AreEqual(savedTick, result.catchUpFromTick);
                Assert.AreEqual(savedTick + 30, result.catchUpToTick);
                Assert.AreEqual(savedTick + 30, gm2.State.tickIndex);
                Assert.AreEqual(clock, gm2.State.lastSimUtc);
                Assert.AreEqual(1, rec.StateReplacedCount);
                Assert.AreEqual(1, rec.TimeCount); // catch-up is silent; one refresh (time = post-catch-up tick) instead
                Assert.AreEqual(savedTick + 30, rec.LastTick);
                Assert.AreEqual(1, rec.CashCount);
                for (int i = 0; i < result.catchUpEvents.Count; i++)
                {
                    WorldEvent e = result.catchUpEvents[i];
                    Assert.IsTrue(e.tick > result.catchUpFromTick && e.tick <= result.catchUpToTick, "digest event outside window: " + e.tick);
                }
                // The saved baseline was updated after catch-up.
                SaveLoadResult again = saves.Load();
                Assert.IsTrue(again.success, again.error);
                Assert.AreEqual(clock, again.state.lastSimUtc);

                // Same offline ticks replayed on the saved state directly must match gm2's world.
                WorldState replay = StateSnapshot.Clone(gm1.State);
                for (int i = 0; i < 30; i++) WorldSimulator.Tick(replay, _cfg, savedTick + i + 1, _catalog);
                replay.lastSimUtc = clock;
                Assert.AreEqual(StateSnapshot.Dump(replay), StateSnapshot.Dump(gm2.State));
            }
        }

        [Test]
        public void LastLoad_IsNullBeforeLoad_CarriesCatchUpAfterLoad_AndIsClearedByNewGame()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            long clock = 1000000;
            GameManager gm1 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
            Assert.IsNull(gm1.LastLoad); // nothing loaded yet
            gm1.NewGame();
            Assert.IsNull(gm1.LastLoad);
            gm1.AdvanceTicks(5); // tick 12
            Assert.IsTrue(gm1.SaveNow(), saves.LastError);
            Assert.IsNull(gm1.LastLoad); // saving does not touch LastLoad

            // 300 s offline -> 30 ticks of catch-up (lastSimUtc rolled back from the clock at save time).
            clock = 1000000 + 300;
            GameManager gm2 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
            Assert.IsNull(gm2.LastLoad);
            SaveLoadResult result = gm2.LoadGame();

            Assert.IsTrue(result.success, result.error);
            Assert.AreSame(result, gm2.LastLoad);
            Assert.AreEqual(30, gm2.LastLoad.catchUpTicks);
            Assert.AreEqual(12L, gm2.LastLoad.catchUpFromTick);
            Assert.AreEqual(42L, gm2.LastLoad.catchUpToTick);
            Assert.AreEqual(42L, gm2.State.tickIndex);
            Assert.IsNotNull(gm2.LastLoad.catchUpEvents);
            for (int i = 0; i < gm2.LastLoad.catchUpEvents.Count; i++)
            {
                WorldEvent e = gm2.LastLoad.catchUpEvents[i];
                Assert.IsTrue(e.tick > 12L && e.tick <= 42L, "digest event outside the catch-up window: " + e.tick);
            }

            // A new game clears the last load result.
            gm2.NewGame();
            Assert.IsNull(gm2.LastLoad);

            // A graceful load failure is still recorded as the last load result.
            GameManager gm3 = new GameManager(_cfg, _catalog, new SaveSystem(new FakeStateSerializer(), new MemorySaveStore()), delegate { return clock; });
            SaveLoadResult failed = gm3.LoadGame();
            Assert.IsFalse(failed.success);
            Assert.AreSame(failed, gm3.LastLoad);
            Assert.IsTrue(gm3.LastLoad.error.Contains("no save"), gm3.LastLoad.error);

            // No SaveSystem attached: failure result is recorded too.
            GameManager gm4 = Slice.NewGame();
            Assert.IsNull(gm4.LastLoad);
            SaveLoadResult noSaves = gm4.LoadGame();
            Assert.IsFalse(noSaves.success);
            Assert.AreSame(noSaves, gm4.LastLoad);
            gm4.NewGame();
            Assert.IsNull(gm4.LastLoad);
        }

        [Test]
        public void LoadGame_WithFutureLastSimUtc_DoesNotCatchUp()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            long clock = 2000000;
            GameManager gm1 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
            gm1.NewGame();
            gm1.SaveNow();

            using (EventRecorder rec = new EventRecorder())
            {
                clock = 1000000; // system clock moved backwards
                GameManager gm2 = new GameManager(_cfg, _catalog, saves, delegate { return clock; });
                SaveLoadResult result = gm2.LoadGame();
                Assert.IsTrue(result.success, result.error);
                Assert.AreEqual(0, result.catchUpTicks);
                Assert.AreEqual(7L, gm2.State.tickIndex);
                Assert.AreEqual(0, result.catchUpEvents.Count);
            }
        }

        [Test]
        public void LoadGame_WithoutSaveSystemOrSave_Fails_AndKeepsState()
        {
            GameManager noSave = Slice.NewGame();
            string before = StateSnapshot.Dump(noSave.State);
            SaveLoadResult r = noSave.LoadGame();
            Assert.IsFalse(r.success);
            Assert.IsTrue(r.error.Contains("No SaveSystem"), r.error);
            Assert.AreEqual(before, StateSnapshot.Dump(noSave.State));

            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), new MemorySaveStore());
            GameManager gm = Slice.NewGame(_cfg, _catalog, saves);
            string before2 = StateSnapshot.Dump(gm.State);
            SaveLoadResult missing = gm.LoadGame();
            Assert.IsFalse(missing.success);
            Assert.IsTrue(missing.error.Contains("no save"), missing.error);
            Assert.AreEqual(before2, StateSnapshot.Dump(gm.State));
        }

        [Test]
        public void NewGame_AfterSaveLoad_ReplacesStateAndRaisesEvents()
        {
            MemorySaveStore store = new MemorySaveStore();
            SaveSystem saves = new SaveSystem(new FakeStateSerializer(), store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame();
            gm.AdvanceTicks(10);
            gm.AddDirtyCash(200);
            gm.SaveNow();

            gm.NewGame();
            Assert.AreEqual(7L, gm.State.tickIndex);
            Assert.AreEqual(0, gm.State.player.dirtyCash);

            using (EventRecorder rec = new EventRecorder())
            {
                SaveLoadResult r = gm.LoadGame();
                Assert.IsTrue(r.success, r.error);
                Assert.AreEqual(17L, gm.State.tickIndex);
                Assert.AreEqual(200, gm.State.player.dirtyCash);
                Assert.AreEqual(1, rec.StateReplacedCount);
                Assert.AreEqual(200, rec.LastDirty);
                Assert.AreEqual(17L, rec.LastTick);
            }
        }

        // ------------------------------------------------------------------ collection & events

        [Test]
        public void CollectSite_And_CollectCity_MoveStockpileToDirtyCash_RespectingCap()
        {
            GameManager gm = Slice.NewGame();
            gm.TryBuyBusiness(Slice.DinerAshford, 0); // incomePerTick 12
            gm.AdvanceTicks(10); // ticks 8..17: 10 ticks * 12 = 120 (heat 0)
            BusinessState diner = gm.State.FindBusiness(Slice.DinerAshford, out _);
            Assert.AreEqual(120, diner.stockpile);

            gm.AddDirtyCash(490); // cap 500 -> room 10
            int collected = gm.CollectSite(Slice.DinerAshford);
            Assert.AreEqual(10, collected);
            Assert.AreEqual(500, gm.State.player.dirtyCash);
            Assert.AreEqual(110, diner.stockpile); // only what fit was taken

            gm.AddDirtyCash(-500); // empty wallet -> room 500
            int rest = gm.CollectCity(Slice.Ashford);
            Assert.AreEqual(110, rest);
            Assert.AreEqual(110, gm.State.player.dirtyCash);
            Assert.AreEqual(0, diner.stockpile);

            // Not owned / unknown sites collect nothing.
            Assert.AreEqual(0, gm.CollectSite(Slice.HqAshford));
            Assert.AreEqual(0, gm.CollectSite("nowhere"));
            Assert.AreEqual(0, gm.CollectCity("nowhere"));
        }

        [Test]
        public void InteractionPrompt_IsRaisedNullSafe_AndClearedByReset()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                string stateBefore = StateSnapshot.Dump(gm.State);
                rec.PromptCount = 0;

                GameEvents.RaiseInteractionPrompt("Talk to Randy");
                Assert.AreEqual(1, rec.PromptCount);
                Assert.AreEqual("Talk to Randy", rec.LastPrompt);

                GameEvents.RaiseInteractionPrompt(null); // null -> "" (hide prompt)
                Assert.AreEqual(2, rec.PromptCount);
                Assert.AreEqual("", rec.LastPrompt);

                GameEvents.RaiseInteractionPrompt("");
                Assert.AreEqual(3, rec.PromptCount);
                Assert.AreEqual("", rec.LastPrompt);

                // Raising a prompt never touches WorldState.
                Assert.AreEqual(stateBefore, StateSnapshot.Dump(gm.State));

                // Reset clears the subscription; raising afterwards is a null-safe no-op.
                GameEvents.Reset();
                GameEvents.RaiseInteractionPrompt("should not arrive");
                Assert.AreEqual(3, rec.PromptCount);
                Assert.AreEqual("", rec.LastPrompt);
            }
        }

        [Test]
        public void GameEvents_Reset_ClearsSubscribers()
        {
            using (EventRecorder rec = new EventRecorder())
            {
                GameManager gm = Slice.NewGame();
                rec.CashCount = 0;
                rec.TimeCount = 0;
                rec.RespectCount = 0;
                gm.AddCleanCash(1);
                Assert.AreEqual(1, rec.CashCount);

                GameEvents.Reset();
                gm.AddCleanCash(1);
                gm.AddRespect(5);
                gm.AdvanceTick();
                Assert.AreEqual(1, rec.CashCount); // no further callbacks after Reset
                Assert.AreEqual(0, rec.TimeCount);
                Assert.AreEqual(0, rec.RespectCount);
            }
        }
    }
}
