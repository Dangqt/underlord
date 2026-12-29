using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// City identity traits — CityTraitRules percent math (integer, half away from zero),
    /// defaults (no trait = no modifier), the UI line, and each wired lever through the real
    /// Core API: sale payout + sale XP (GameManager.Sell), tribute quota + tribute XP
    /// (TributeRules), Heat gains (GameManager.AddHeat / assault / resisted frisk / tribute
    /// strike), launder capacity (LaunderRules.CityCapacity), plus the seeder source table.
    /// </summary>
    [TestFixture]
    public class CityTraitTests
    {
        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _cfg.curfewSuspicionPerTick = 0;
            _catalog = Slice.BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        private GameManager NewGame(BalanceConfig cfg = null)
        {
            GameManager gm = new GameManager(cfg ?? _cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        private static CityData Trait(string id, string name, string line, int sale, int tribute, int heat, int xp, int launder)
        {
            return new CityData
            {
                id = id, displayName = name, traitId = name.ToLowerInvariant().Replace(" ", "_"), traitName = name, traitLine = line,
                salePricePct = sale, tributePct = tribute, heatGainPct = heat, xpPct = xp, launderPct = launder
            };
        }

        // ------------------------------------------------------------------ pure math

        [Test]
        public void Defaults_NoTrait_MeansNoModifier()
        {
            CityData city = new CityData();
            Assert.IsFalse(CityTraitRules.HasTrait(city));
            Assert.AreEqual(123, CityTraitRules.ApplySalePrice(123, city));
            Assert.AreEqual(1000, CityTraitRules.ApplyTribute(1000, city));
            Assert.AreEqual(25, CityTraitRules.ApplyHeatDelta(25, city));
            Assert.AreEqual(-5, CityTraitRules.ApplyHeatDelta(-5, city));
            Assert.AreEqual(7, CityTraitRules.ApplyXp(7, city));
            Assert.AreEqual(250, CityTraitRules.ApplyLaunder(250, city));
            Assert.AreEqual("", CityTraitRules.LineFor(city));
            Assert.AreEqual("", CityTraitRules.FlavorFor(city));
            // null city is safe too
            Assert.AreEqual(123, CityTraitRules.ApplySalePrice(123, null));
            Assert.AreEqual(25, CityTraitRules.ApplyHeatDelta(25, null));
            Assert.AreEqual("", CityTraitRules.LineFor(null));
        }

        [Test]
        public void PercentOf_RoundsHalfAwayFromZero_WithIntegerMath()
        {
            Assert.AreEqual(0, CityTraitRules.PercentOf(0, 50));
            Assert.AreEqual(0, CityTraitRules.PercentOf(10, 0));
            Assert.AreEqual(2, CityTraitRules.PercentOf(10, 15), "10 x 15% = 1.5 -> 2");
            Assert.AreEqual(3, CityTraitRules.PercentOf(25, 10), "25 x 10% = 2.5 -> 3");
            Assert.AreEqual(1, CityTraitRules.PercentOf(5, 10), "0.5 -> 1");
            Assert.AreEqual(0, CityTraitRules.PercentOf(4, 10), "0.4 -> 0");
            Assert.AreEqual(5, CityTraitRules.PercentOf(100, 5));
            Assert.AreEqual(-3, CityTraitRules.PercentOf(10, -25), "-2.5 -> -3 (away from zero)");
            Assert.AreEqual(-2, CityTraitRules.PercentOf(-10, 15), "-1.5 -> -2");
            Assert.AreEqual(63, CityTraitRules.PercentOf(250, 25), "62.5 -> 63");
        }

        [Test]
        public void ApplySalePrice_AndApplyTribute_RoundAndClamp()
        {
            CityData boom = Trait("b", "Boom", "", 15, 25, 0, 0, 0);
            Assert.AreEqual(115, CityTraitRules.ApplySalePrice(100, boom));
            Assert.AreEqual(38, CityTraitRules.ApplySalePrice(33, boom), "33 + 4.95 -> 33 + 5");
            Assert.AreEqual(1250, CityTraitRules.ApplyTribute(1000, boom));
            Assert.AreEqual(1063, CityTraitRules.ApplyTribute(850, boom), "850 + 212.5 -> 1063");

            CityData harbor = Trait("h", "Harbor", "", -5, -10, 0, 0, 0);
            Assert.AreEqual(17, CityTraitRules.ApplySalePrice(18, harbor), "18 - 0.9 -> 17");
            Assert.AreEqual(9, CityTraitRules.ApplySalePrice(10, harbor), "10 - 0.5 -> 9");
            Assert.AreEqual(1, CityTraitRules.ApplySalePrice(1, harbor), "1 - 0.05 rounds to 1");
            Assert.AreEqual(0, CityTraitRules.ApplySalePrice(1, Trait("z", "Zero", "", -50, 0, 0, 0, 0)), "1 - 0.5 -> 0 (half away from zero)");
            Assert.AreEqual(1350, CityTraitRules.ApplyTribute(1500, harbor));
            Assert.AreEqual(100, CityTraitRules.ApplySalePrice(100, null), "null city -> unchanged");
        }

        [Test]
        public void ApplyHeatDelta_ScalesGainsOnly_NeverDecayOrRelief()
        {
            CityData hot = Trait("x", "Hot", "", 0, 0, 25, 0, 0);
            Assert.AreEqual(25, CityTraitRules.ApplyHeatDelta(20, hot), "20 + 5");
            Assert.AreEqual(13, CityTraitRules.ApplyHeatDelta(10, hot), "10 + 2.5 -> 13");
            Assert.AreEqual(-20, CityTraitRules.ApplyHeatDelta(-20, hot), "negative deltas are never scaled");
            Assert.AreEqual(0, CityTraitRules.ApplyHeatDelta(0, hot));
            Assert.AreEqual(-3, CityTraitRules.ApplyHeatDelta(-3, hot), "relief passes through untouched");

            CityData quiet = Trait("q", "Quiet", "", 0, 0, -25, 0, 0);
            Assert.AreEqual(15, CityTraitRules.ApplyHeatDelta(20, quiet), "20 - 5");
            Assert.AreEqual(19, CityTraitRules.ApplyHeatDelta(25, quiet), "25 - 6.25 -> 19");
            Assert.AreEqual(-10, CityTraitRules.ApplyHeatDelta(-10, quiet));
        }

        [Test]
        public void ApplyXp_AndApplyLaunder()
        {
            CityData college = Trait("c", "College", "", 0, 0, 0, 25, 25);
            Assert.AreEqual(6, CityTraitRules.ApplyXp(5, college), "5 + 1.25 -> 6");
            Assert.AreEqual(13, CityTraitRules.ApplyXp(10, college), "10 + 2.5 -> 13");
            Assert.AreEqual(0, CityTraitRules.ApplyXp(0, college));
            Assert.AreEqual(-5, CityTraitRules.ApplyXp(-5, college), "negative xp passes through");
            Assert.AreEqual(313, CityTraitRules.ApplyLaunder(250, college), "250 + 62.5 -> 313");
            Assert.AreEqual(0, CityTraitRules.ApplyLaunder(0, college), "no fronts stay 0");

            CityData mill = Trait("m", "Mill", "", 0, 0, 0, 0, 10);
            Assert.AreEqual(220, CityTraitRules.ApplyLaunder(200, mill));
        }

        [Test]
        public void LineFor_FormatsNameAndModifiersInFixedOrder_AndFlavorFor()
        {
            CityData all = Trait("a", "Mega", "Line one.", 15, -10, 25, 10, 20);
            Assert.AreEqual("Mega \u2014 sale prices +15% \u00b7 tribute -10% \u00b7 heat +25% \u00b7 XP +10% \u00b7 launder +20%", CityTraitRules.LineFor(all));
            Assert.AreEqual("Line one.", CityTraitRules.FlavorFor(all));

            CityData boom = Trait("b", "Boomtown", "pays fast", 15, 0, 15, 0, 0);
            Assert.AreEqual("Boomtown \u2014 sale prices +15% \u00b7 heat +15%", CityTraitRules.LineFor(boom));

            CityData silent = new CityData { traitId = "named", traitName = "", traitLine = "x" };
            Assert.AreEqual("named", CityTraitRules.LineFor(silent), "no modifiers -> just the name (traitId fallback)");
            Assert.IsTrue(CityTraitRules.HasTrait(silent));
            Assert.AreEqual("", CityTraitRules.FlavorFor(new CityData()));
        }

        // ------------------------------------------------------------------ wired levers (GameManager / Core)

        [Test]
        public void Sell_PayoutAndXp_UseTheCurrentCityTrait_Once()
        {
            _catalog.FindCity(Slice.Ashford).salePricePct = 15;
            _catalog.FindCity(Slice.Ashford).xpPct = 25;
            GameManager gm = NewGame();
            SaleResult r = gm.Sell(new MixedBatch(Slice.ProductBourbon, new string[0], 1.0f));
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(18, r.basePrice, "MixCalculator price unchanged (trait is not inside the mix price)");
            Assert.AreEqual(21, r.price, "18 + 15% (2.7 -> 3)");
            Assert.AreEqual(21, r.paid);
            Assert.AreEqual(21, gm.State.player.dirtyCash);
            Assert.AreEqual(8, r.xpAwarded, "xpPerSale 1 + first-recipe 5 = 6, +25% (1.5 -> 2) = 8");
            Assert.AreEqual(8, gm.State.player.xp);

            // a negative sale trait lowers the payout
            _catalog.FindCity(Slice.Ashford).salePricePct = -10;
            _catalog.FindCity(Slice.Ashford).xpPct = 0;
            GameManager gm2 = NewGame();
            SaleResult r2 = gm2.Sell(new MixedBatch(Slice.ProductBourbon, new string[0], 1.0f));
            Assert.AreEqual(16, r2.price, "18 - 10% (1.8 -> 2)");
            Assert.AreEqual(6, r2.xpAwarded, "no xp trait");
        }

        [Test]
        public void TributeQuota_UsesTheCurrentCityTrait_ForQuotaStatusAndPayment()
        {
            _catalog.FindCity(Slice.CityB).tributePct = 10;
            _catalog.FindCity(Slice.CityB).xpPct = 25;
            GameManager gm = NewGame();
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            Assert.AreEqual(1000, gm.TributeQuota(), "Ashford: no tribute trait");
            Assert.AreEqual(1000, TributeRules.Quota(gm.State, _cfg, _catalog));

            Assert.IsTrue(gm.Travel(Slice.CityB).success);
            Assert.AreEqual(1100, gm.TributeQuota(), "Red Mesa +10% on the base 1000");
            Assert.AreEqual(1100, TributeRules.Quota(gm.State, _cfg, _catalog));
            Assert.AreEqual(1000, TributeRules.Quota(gm.State, _cfg), "without a catalog: the trait-free base");
            gm.State.tickIndex = 150;
            Assert.AreEqual(1100, gm.TributeStatus.quota, "the prompt quotes the trait-adjusted quota");

            gm.State.player.cleanCash = 1099;
            CoreResult refused = gm.TryPayTributeClean();
            Assert.IsFalse(refused.success);
            Assert.AreEqual("not enough clean cash (need $1100)", refused.error);

            gm.State.player.cleanCash = 5000;
            CoreResult paid = gm.TryPayTributeClean();
            Assert.IsTrue(paid.success, paid.error);
            Assert.AreEqual(3900, gm.State.player.cleanCash, "5000 - 1100");
            Assert.AreEqual(63, gm.State.player.xp, "xpTributeHit 50 + 25% (12.5 -> 13) = 63");
        }

        [Test]
        public void TributeDueTick_AutoPath_UsesTheCityTrait_AndDefaultsWhenShort()
        {
            _catalog.FindCity(Slice.CityB).tributePct = 10;
            GameManager gm = NewGame();
            gm.State.player.unlockedCityIds.Add(Slice.CityB);
            Assert.IsTrue(gm.Travel(Slice.CityB).success);
            gm.State.player.cleanCash = 1050; // covers the base 1000 but not 1100
            gm.State.tickIndex = 165;
            gm.AdvanceTick(); // tick 166: EconomySim -> ProcessIfDue(state, cfg, tick, catalog)
            Assert.AreEqual(1, gm.State.player.strikes, "1100 due in Red Mesa; 1050 short -> default");
            Assert.AreEqual(1050, gm.State.player.cleanCash);
        }

        [Test]
        public void AddHeat_ScalesGainsOnly_AndNegativeDeltasPassThrough()
        {
            _catalog.FindCity(Slice.Ashford).heatGainPct = 25; // hotter
            _catalog.FindCity(Slice.CityB).heatGainPct = -25; // quieter
            GameManager gm = NewGame();
            Assert.AreEqual(25, gm.AddHeat(Slice.Ashford, 20), "20 + 25%");
            Assert.AreEqual(13, gm.AddHeat(Slice.Ashford, 10) - 25, "10 + 2.5 -> 13");
            Assert.AreEqual(38 - 5, gm.AddHeat(Slice.Ashford, -5), "a negative delta is applied as-is");

            Assert.AreEqual(15, gm.AddHeat(Slice.CityB, 20), "20 - 25%");
            gm.AddHeat(Slice.Ashford, 0);
            Assert.AreEqual(33, gm.GetCity(Slice.Ashford).heat);
            // Intimidate goes through AddHeat too: heatOnIntimidate 15 at +25% -> 19 (3.75 -> 4)
            gm.GetCity(Slice.Ashford).heat = 0;
            Assert.AreEqual(19, gm.Intimidate(Slice.Ashford), "Intimidate uses the trait-scaled AddHeat");
        }

        [Test]
        public void HeatGains_Assault_ResistedFrisk_AndTributeStrike_UseTheCityTrait()
        {
            _catalog.FindCity(Slice.Ashford).heatGainPct = 25;
            GameManager gm = NewGame();
            // Get city trait also via rules directly (default catalog): assault shove 10 -> 13
            Assert.IsTrue(gm.TryAssaultOfficer(false));
            Assert.AreEqual(13, gm.GetCity(Slice.Ashford).heat, "assaultShoveHeat 10 + 25% (2.5 -> 3)");
            int heatAdded;
            string state;
            gm.State.FindCity(Slice.Ashford).heat = 0;
            Assert.IsTrue(InvestigationRules.TryAssaultOfficer(gm.State, _cfg, 7, Slice.Ashford, true, out heatAdded, out state, _catalog));
            Assert.AreEqual(31, heatAdded, "assaultLethalHeatGain 25 + 25% (6.25 -> 6) = 31");
            Assert.AreEqual(31, gm.GetCity(Slice.Ashford).heat);

            // resisted frisk: assaultShoveHeat 10 -> 13
            GameManager gm2 = NewGame();
            FriskResult frisk = gm2.ResolveFrisk(true);
            Assert.AreEqual("resisted_wanted", frisk.outcome);
            Assert.AreEqual(13, frisk.heatAdded);
            Assert.AreEqual(13, gm2.GetCity(Slice.Ashford).heat);

            // tribute strike Heat (home city trait +25%): strikeHeat 25 -> 31
            WorldState state3 = GameManager.CreateNewState(_cfg, _catalog);
            state3.FindCity(Slice.Ashford).heat = 0;
            TributeOutcome outcome = TributeRules.ProcessIfDue(state3, _cfg, 166, _catalog);
            Assert.AreEqual(TributeOutcome.Missed, outcome);
            Assert.AreEqual(31, state3.FindCity(Slice.Ashford).heat, "strikeHeat 25 + 25% -> 31");
        }

        [Test]
        public void LaunderCapacity_UsesTheCityTrait()
        {
            _catalog.FindCity(Slice.Ashford).launderPct = 25;
            GameManager gm = NewGame();
            Assert.IsTrue(gm.TryBuyBusiness(Slice.SpurAshford, 0).success);
            CityState ashford = gm.GetCity(Slice.Ashford);
            Assert.AreEqual(313, LaunderRules.CityCapacity(gm.State, ashford, _catalog, _cfg), "250 + 25% (62.5 -> 63)");
            Assert.AreEqual(313, LaunderRules.DailyCapacity(gm.State, _catalog, _cfg));
            Assert.AreEqual(313, LaunderRules.RemainingCapacity(gm.State, _catalog, _cfg, gm.State.tickIndex));
            gm.AddDirtyCash(500);
            Assert.AreEqual(313, gm.Launder(1000), "manual Launder converts the trait-adjusted capacity");
            Assert.AreEqual(187, gm.State.player.dirtyCash);

            _catalog.FindCity(Slice.Ashford).launderPct = -50;
            GameManager gm2 = NewGame();
            Assert.IsTrue(gm2.TryBuyBusiness(Slice.SpurAshford, 0).success);
            Assert.AreEqual(125, LaunderRules.CityCapacity(gm2.State, gm2.GetCity(Slice.Ashford), _catalog, _cfg), "250 - 50%");
        }

        // ------------------------------------------------------------------ seeder table

        private static string FindSeederPath()
        {
            List<string> roots = new List<string>();
            roots.Add(AppContext.BaseDirectory);
            try { roots.Add(Directory.GetCurrentDirectory()); } catch (Exception) { }
            for (int r = 0; r < roots.Count; r++)
            {
                string dir = roots[r];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Assets", "_Project", "Scripts", "Core", "Unity", "Editor", "CoreDataSeeder.cs");
                    if (File.Exists(candidate)) return candidate;
                    candidate = Path.Combine(dir, "game", "Assets", "_Project", "Scripts", "Core", "Unity", "Editor", "CoreDataSeeder.cs");
                    if (File.Exists(candidate)) return candidate;
                    DirectoryInfo parent = Directory.GetParent(dir);
                    if (parent == null) break;
                    dir = parent.FullName;
                }
            }
            return null;
        }

        [Test]
        public void Seeder_Source_AssignsTheTraitTable_ForAllEightCities()
        {
            string path = FindSeederPath();
            Assert.IsNotNull(path, "CoreDataSeeder.cs not found");
            string text = File.ReadAllText(path);
            string[] cityIds = { "ashford", "city_b", "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };
            string[] traitIds = { "home_turf", "boomtown", "harbor_town", "quiet_parish", "company_mill", "college_town", "foundry", "big_apple" };
            HashSet<string> seenTraitIds = new HashSet<string>();
            MatchCollection ids = Regex.Matches(text, "\\b([A-Za-z_][A-Za-z0-9_]*)\\.id = \"([a-z_]+)\";");
            Dictionary<string, string> varByCity = new Dictionary<string, string>();
            for (int i = 0; i < ids.Count; i++)
            {
                string cityId = ids[i].Groups[2].Value;
                if (Array.IndexOf(cityIds, cityId) >= 0) varByCity[cityId] = ids[i].Groups[1].Value;
            }
            Assert.AreEqual(8, varByCity.Count, "all 8 cities assigned in the seeder");
            for (int c = 0; c < cityIds.Length; c++)
            {
                string v = varByCity[cityIds[c]];
                int windowLength = Math.Min(1600, text.Length - text.IndexOf(v + ".id = \"" + cityIds[c] + "\";"));
                string window = text.Substring(text.IndexOf(v + ".id = \"" + cityIds[c] + "\";"), windowLength);
                Match trait = Regex.Match(window, "\\b" + Regex.Escape(v) + "\\.traitId = \"([a-z_]+)\";");
                Assert.IsTrue(trait.Success, cityIds[c] + " has no traitId in the seeder");
                Assert.AreEqual(traitIds[c], trait.Groups[1].Value, cityIds[c] + " traitId");
                Assert.IsTrue(seenTraitIds.Add(trait.Groups[1].Value), "duplicate traitId " + trait.Groups[1].Value);
                Assert.IsTrue(Regex.IsMatch(window, "\\b" + Regex.Escape(v) + "\\.traitName = \"[^\"]+\";"), cityIds[c] + " traitName missing");
                Assert.IsTrue(Regex.IsMatch(window, "\\b" + Regex.Escape(v) + "\\.traitLine = \"[^\"]+\";"), cityIds[c] + " traitLine missing");
                for (int k = 0; k < 5; k++)
                {
                    string field = new[] { "salePricePct", "tributePct", "heatGainPct", "xpPct", "launderPct" }[k];
                    Assert.IsTrue(Regex.IsMatch(window, "\\b" + Regex.Escape(v) + "\\." + field + " = -?[0-9]+;"), cityIds[c] + " " + field + " missing");
                }
            }
            // the seeder validates the traits too (unique ids, non-empty names/lines, ranges)
            Assert.IsTrue(text.Contains("duplicate traitId"), "seeder validation checks unique traitIds");
            Assert.IsTrue(text.Contains("ValidateTraitPct"), "seeder validation checks the percent ranges");
        }
    }
}
