using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Narrative update — the 20 playable characters, their 20 bonds (16 NPCs + 4 playable
    /// cross-links), character-select start rules (CharacterSelectRules), the start-boon resolver
    /// (BoonRules) and the v4 save fields. The fixture below mirrors the canonical content of
    /// story-bible sections 4-6 and CoreDataSeeder (verified against the real seeded assets by
    /// the seedcheck harness).
    /// </summary>
    [TestFixture]
    public class PlayableCharacterTests
    {
        private const string Grw = "grow";
        private const string CardTable = "card_table";
        private const string ChopLab = "chop_lab";
        private const string BarAlc = "bar_alc";
        private const string GrowSiteAshford = "ashford_grow_x";
        private const string GrowSiteCityB = "city_b_grow_x";
        private const string ChopSiteAshford = "ashford_chop_x";
        private const string CardsSiteCityB = "city_b_cards_x";

        private BalanceConfig _cfg;
        private WorldCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameEvents.Reset();
            _cfg = Slice.NewConfig();
            _cfg.rivalExpansionBaseChancePerMille = 0;
            _cfg.undercoverChancePerMille = 0;
            _catalog = BuildCatalog();
        }

        [TearDown]
        public void TearDown()
        {
            GameEvents.Reset();
        }

        // ------------------------------------------------------------------ fixture

        private static readonly string[] AllIds =
        {
            "mac_tulley", "bridie_okane", "tessa_mae_keenan", "roz_kavanagh", "desmond_okane", "jules_corrigan",
            "hart_winslow", "dash_beaumont", "simone_beaumont", "lorna_bouchard", "ezra_colton", "nicky_trevino",
            "connie_duchamp", "milo_fang", "wren_halloran", "joe_teller", "ines_montoya", "sy_mcallister",
            "priya_raman", "mo_baptiste"
        };

        private static readonly int[] AllAges =
        {
            47, 23, 31, 44, 29, 58, 70, 34, 26, 19, 62, 38, 55, 21, 25, 66, 36, 61, 33, 49
        };

        private static PlayableCharacterData C(string id, string displayName, string shortName, string roleTag, int age, string pronoun,
            string familyId, string familyDisplay, MoneyScheme scheme, string homeProduct, string startCity, int tier,
            string standingBand, string skill, string boonId, string boonName, string boonText,
            string bondId, bool bondIsPlayable, string bondDisplayName, string bondCity, string bondGlance)
        {
            return new PlayableCharacterData
            {
                id = id,
                displayName = displayName,
                shortName = shortName,
                roleTag = roleTag,
                age = age,
                pronoun = pronoun,
                familyId = familyId,
                familyDisplay = familyDisplay,
                mainScheme = scheme,
                homeProductId = homeProduct,
                startCityId = startCity,
                tier = tier,
                standingBand = standingBand,
                standingLine = "line " + id,
                skill = skill,
                boonId = boonId,
                boonName = boonName,
                boonText = boonText,
                bondName = bondDisplayName,
                bondCityId = bondCity,
                bondId = bondId,
                bondIsPlayable = bondIsPlayable,
                bondDisplayName = bondDisplayName,
                bondModelKey = "Char_" + bondId,
                bondGlance = bondGlance,
                secret = "secret " + id,
                bio = "bio " + id,
                voiceLine = "voice " + id,
                modelKey = "Char_" + id
            };
        }

        private static void AddCity(WorldCatalog c, string id, int unlockLevel, string neighbor)
        {
            CityData city = new CityData();
            city.id = id;
            city.displayName = id;
            city.sceneName = "";
            city.unlockLevel = unlockLevel;
            city.neighbors = new List<string> { neighbor };
            city.startingFactionId = Slice.FactionReds;
            city.businessSites = new List<string>();
            city.threat = 2;
            c.cities.Add(city);
        }

        private static void AddSite(WorldCatalog c, string siteId, string cityId, string kind, int incomePerTick)
        {
            c.sites.Add(new BusinessSiteData { siteId = siteId, cityId = cityId, kind = kind, incomePerTick = incomePerTick, integrityMax = 100, isHQ = false, sceneBindingId = siteId });
            CityData city = c.FindCity(cityId);
            city.businessSites.Add(siteId);
        }

        private static WorldCatalog BuildCatalog()
        {
            WorldCatalog c = Slice.BuildCatalog();

            // 6 more corridor cities (unlock levels continue the ladder: 3..8).
            AddCity(c, "millport", 3, Slice.Ashford);
            AddCity(c, "st_jude", 4, "millport");
            AddCity(c, "timberline", 5, "st_jude");
            AddCity(c, "cedar_crest", 6, "timberline");
            AddCity(c, "caldera", 7, "cedar_crest");
            AddCity(c, "new_york", 8, "caldera");

            // Products for the three families: Gambling base + Bud harvest base.
            c.products.Add(new ProductData { id = "chips", displayName = "House Chips", baseCost = 12, baseValue = 30, maxIngredients = 3, scheme = MoneyScheme.Gambling });
            c.products.Add(new ProductData { id = "herb", displayName = "Heartland Green", baseCost = 8, baseValue = 24, maxIngredients = 2, harvestQuality = true, scheme = MoneyScheme.Bud });

            // Businesses: home-production grow room (lab), a Gambling front, an Alcohol front and a chop-shop lab.
            c.businesses.Add(new BusinessData { id = "grow_biz", displayName = "Grow Room", kind = Grw, askPrice = 220, scheme = MoneyScheme.Bud, hasLab = true });
            c.businesses.Add(new BusinessData { id = "card_table_biz", displayName = "Card Table", kind = CardTable, askPrice = 420, scheme = MoneyScheme.Gambling });
            c.businesses.Add(new BusinessData { id = "chop_lab_biz", displayName = "Chop Lab", kind = ChopLab, askPrice = 480, scheme = MoneyScheme.Contraband, hasLab = true });
            c.businesses.Add(new BusinessData { id = "bar_alc_biz", displayName = "Bar", kind = BarAlc, askPrice = 300, scheme = MoneyScheme.Alcohol });

            AddSite(c, GrowSiteAshford, Slice.Ashford, Grw, 10);
            AddSite(c, GrowSiteCityB, Slice.CityB, Grw, 10);
            AddSite(c, ChopSiteAshford, Slice.Ashford, ChopLab, 10);
            AddSite(c, CardsSiteCityB, Slice.CityB, CardTable, 100);

            // Bud producer (homeProductionSiteKind = grow) so BoonRules can resolve the home production kind.
            c.underlinks.Add(new UnderlinkData
            {
                id = "producer_bud", displayName = "Bud Producer", factionId = "", competence = 70, dialogueTreeId = "",
                bottlesPerDay = 4, bottleQuality = 0.95f, productionProductId = "herb", wagePerDay = 12, productionSiteKind = Grw
            });

            // One authored route so travel / convoy ticks and interdiction risk are deterministic.
            c.routes.Add(new RouteData { fromCityId = Slice.Ashford, toCityId = Slice.CityB, travelTicks = 2, baseInterdictionRisk = 0.2f });
            c.routes.Add(new RouteData { fromCityId = Slice.CityB, toCityId = Slice.Ashford, travelTicks = 2, baseInterdictionRisk = 0.2f });

            c.playableCharacters.Add(C("mac_tulley", "Cormac \"Mac\" Tulley", "Mac", "The Still Hand", 47, "he/him", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "ashford", 1, "Bottom 10%", "Still-master", "still_hand", "Still Hand", "Pour/shake window +15%; one bottle.", "bridie_okane", true, "Bridie O'Kane", "ashford", "She knows the raid that took him"));
            c.playableCharacters.Add(C("bridie_okane", "Bridie O'Kane", "Bridie", "The Golden Distiller", 23, "she/her", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "ashford", 1, "Top 10%", "World-class on paper", "chemists_palette", "Chemist's Palette", "Product quality +10%.", "griff_doyle", false, "Griff Doyle", "ashford", "The cousin who really runs her still"));
            c.playableCharacters.Add(C("tessa_mae_keenan", "Tessa Mae Keenan", "Tessa", "The Strip Bartender", 31, "she/her", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "city_b", 2, "Bottom 10%", "Bartender's memory", "regulars", "Regulars", "Day sales +10%; +10 Respect.", "rosie_quintero", false, "Rosie Quintero", "city_b", "Her old partner-in-shifts"));
            c.playableCharacters.Add(C("roz_kavanagh", "Rosalind \"Roz\" Kavanagh", "Roz", "The Dockman's Daughter", 44, "she/her", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "millport", 4, "Middle", "Union bookkeeper", "the_clipboard", "The Clipboard", "Site buyouts cost 10% less.", "hattie_brennan", false, "Hattie Brennan", "millport", "The steward who trained her"));
            c.playableCharacters.Add(C("desmond_okane", "Desmond \"Dess\" O'Kane", "Dess", "The Prodigal Grandson", 29, "he/him", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "st_jude", 3, "Upper", "Ex-seminarian", "confessional", "Confessional", "Respect gains +25%; Charm gates one rung less.", "simone_beaumont", true, "Simone Beaumont", "st_jude", "The heiress who reads ledgers"));
            c.playableCharacters.Add(C("jules_corrigan", "Julian \"Jules\" Corrigan", "Jules", "The Campus Wholesaler", 58, "he/him", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "cedar_crest", 3, "Middle", "Lifelong salesman", "frat_route", "Frat Route", "Night sales +10%; a crate of the home product.", "gwen_corrigan", false, "Gwen Corrigan", "cedar_crest", "His ex-wife, the bookstore"));
            c.playableCharacters.Add(C("hart_winslow", "Hartley \"Hart\" Winslow", "Hart", "The Old Lion", 70, "he/him", "okane", "O'Kane", MoneyScheme.Alcohol, "bourbon", "caldera", 5, "Top 10%", "Statehouse lawyer", "courtroom_read", "Courtroom Read", "Bribes cost 15% less; starts with 20 Respect.", "lavinia_cross", false, "Lavinia Cross", "caldera", "The court reporter who typed his trial"));
            c.playableCharacters.Add(C("dash_beaumont", "Dashiell \"Dash\" Beaumont", "Dash", "The Crown Prince", 34, "he/him", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "city_b", 2, "Top 10%", "Card prodigy / heir", "cold_deck", "Cold Deck", "Spot-the-Tell windows +15%; $100 and +10 Heat.", "connie_duchamp", true, "Connie Duchamp", "caldera", "The cage boss who reads his numbers"));
            c.playableCharacters.Add(C("simone_beaumont", "Simone Beaumont", "Simone", "The Boat Queen's Daughter", 26, "she/her", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "st_jude", 3, "Top 10%", "Riverboat cage boss", "river_markers", "River Markers", "Starts at 25 Respect; Charm gates cost 10% less.", "desmond_okane", true, "Desmond O'Kane", "st_jude", "The seminarian who knows the Parish"));
            c.playableCharacters.Add(C("lorna_bouchard", "Lorna \"Lucky\" Bouchard", "Lucky", "The River Rat", 19, "she/her", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "millport", 4, "Bottom 10%", "Raw card-counting prodigy", "second_deal", "Second Deal", "Card Stack window +15%; home product sells +10%.", "et_landry", false, "Et Landry", "millport", "The croupier who taught her father"));
            c.playableCharacters.Add(C("ezra_colton", "Ezra \"Preacher\" Colton", "Preacher", "The Banned Bookmaker", 62, "he/him", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "timberline", 1, "Middle", "Oddsman / bookmaker", "long_odds", "Long Odds", "Night sales +10%.", "ruthie_callahan", false, "Ruthie Callahan", "timberline", "The feed-store owner"));
            c.playableCharacters.Add(C("nicky_trevino", "Nicolette \"Nicky\" Trevino", "Nicky", "The Poker Society Fixer", 38, "she/her", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "cedar_crest", 3, "Middle", "Event planner / room-reader", "tell", "Tell", "Spot-the-Tell windows +15% wider.", "beck_shore", false, "Beck Shore", "cedar_crest", "The student host who runs her games"));
            c.playableCharacters.Add(C("connie_duchamp", "Constance \"Connie\" Duchamp", "Connie", "The Cage Boss", 55, "she/her", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "caldera", 5, "Upper", "Card-counter / cage boss", "cage_sense", "Cage Sense", "House-edge scheme income +10%; Click/Sort windows +10%.", "sylvie_marchand", false, "Sylvie Marchand", "caldera", "The bank teller's daughter"));
            c.playableCharacters.Add(C("milo_fang", "Milo Fang", "Milo", "The Bet-Taker", 21, "he/him", "beaumont", "Beaumont", MoneyScheme.Gambling, "chips", "new_york", 6, "Bottom 10%", "Street odds", "bookies_ear", "Bookie's Ear", "Night sales +10%.", "romy_fang", false, "Romy Fang", "new_york", "His sister, the laundry"));
            c.playableCharacters.Add(C("wren_halloran", "Wren Halloran", "Wren", "The Heir Apparent", 25, "she/her", "halloran", "Halloran", MoneyScheme.Bud, "herb", "timberline", 1, "Top 10%", "Botanist (degree)", "botany_degree", "Botany Degree", "Harvest quality +10%; one extra recipe.", "tansy_halloran", false, "Tansy Halloran", "timberline", "Her cousin and apprentice"));
            c.playableCharacters.Add(C("joe_teller", "Josiah \"Joe\" Teller", "Joe", "The Old Grower", 66, "he/him", "halloran", "Halloran", MoneyScheme.Bud, "herb", "ashford", 1, "Lower", "Veteran grower", "the_old_rooms", "The Old Rooms", "Grow-site purchases cost 10% less; one free grow-room upgrade.", "abel_teller", false, "Abel Teller", "ashford", "His grandson, the laundry boy"));
            c.playableCharacters.Add(C("ines_montoya", "Ines Montoya", "Ines", "The Dockside Chemist", 36, "she/her", "halloran", "Halloran", MoneyScheme.Bud, "herb", "millport", 4, "Bottom 10%", "Extraction chemist", "chemists_kit", "Chemist's Kit", "First batch +1 quality tier; one free lab-kit upgrade.", "trix_salazar", false, "Trix Salazar", "millport", "The crane operator with the keys"));
            c.playableCharacters.Add(C("sy_mcallister", "Silas \"Sy\" McAllister", "Sy", "The Bunker Runner", 61, "he/him", "halloran", "Halloran", MoneyScheme.Bud, "herb", "timberline", 1, "Lower", "Mountain guide / runner", "pass_runner", "Pass Runner", "Convoys and travel -1 tick; smuggling risk -10%.", "tam_weir", false, "Tam Weir", "timberline", "The Last Chance's owner"));
            c.playableCharacters.Add(C("priya_raman", "Priya Raman", "Priya", "The Disgraced Professor", 33, "she/her", "halloran", "Halloran", MoneyScheme.Bud, "herb", "cedar_crest", 3, "Upper", "Research biochemist", "lab_method", "Lab Method", "New recipes +10% value; one recipe card.", "kiran_raman", false, "Kiran Raman", "cedar_crest", "Her brother, the grad student"));
            c.playableCharacters.Add(C("mo_baptiste", "Moreau \"Mo\" Baptiste", "Mo", "The Pantry Chef", 49, "he/him", "halloran", "Halloran", MoneyScheme.Bud, "herb", "new_york", 6, "Middle", "Pantry chef / botanist", "rare_palate", "Rare Palate", "All products sell +10%; starts with a quality ingredient.", "mel_osei", false, "Mel Osei", "new_york", "The garden lawyer"));

            // Derive the 16 NPC bond characters exactly like GameDatabaseAsset.BuildCatalog does.
            for (int i = 0; i < c.playableCharacters.Count; i++)
            {
                PlayableCharacterData main = c.playableCharacters[i];
                if (main.bondIsPlayable || string.IsNullOrEmpty(main.bondId)) continue;
                c.bondCharacters.Add(new BondCharacterData
                {
                    id = main.bondId,
                    displayName = main.bondDisplayName,
                    cityId = main.bondCityId,
                    glance = main.bondGlance,
                    modelKey = main.bondModelKey,
                    ownedBy = main.id
                });
            }
            return c;
        }

        private GameManager NewGame(string characterId)
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame(characterId);
            return gm;
        }

        private GameManager LegacyGame()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            return gm;
        }

        // ------------------------------------------------------------------ catalog content (20 mains)

        [Test]
        public void Catalog_Has20PlayableCharacters_WithCanonicalIds()
        {
            Assert.AreEqual(20, _catalog.playableCharacters.Count);
            for (int i = 0; i < AllIds.Length; i++)
            {
                Assert.IsNotNull(_catalog.FindPlayableCharacter(AllIds[i]), "missing playable character " + AllIds[i]);
            }
            Assert.IsNull(_catalog.FindPlayableCharacter("nope"));
            Assert.IsNull(_catalog.FindPlayableCharacter(null));
        }

        [Test]
        public void Catalog_Families_Are7_7_6_AndMatchSchemesAndHomeProducts()
        {
            int okane = 0, beaumont = 0, halloran = 0;
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData ch = _catalog.playableCharacters[i];
                if (ch.familyId == "okane") { okane++; Assert.AreEqual("O'Kane", ch.familyDisplay); Assert.AreEqual(MoneyScheme.Alcohol, ch.mainScheme); Assert.AreEqual("bourbon", ch.homeProductId); }
                else if (ch.familyId == "beaumont") { beaumont++; Assert.AreEqual("Beaumont", ch.familyDisplay); Assert.AreEqual(MoneyScheme.Gambling, ch.mainScheme); Assert.AreEqual("chips", ch.homeProductId); }
                else if (ch.familyId == "halloran") { halloran++; Assert.AreEqual("Halloran", ch.familyDisplay); Assert.AreEqual(MoneyScheme.Bud, ch.mainScheme); Assert.AreEqual("herb", ch.homeProductId); }
                else Assert.Fail("unknown familyId " + ch.familyId + " on " + ch.id);
            }
            Assert.AreEqual(7, okane);
            Assert.AreEqual(7, beaumont);
            Assert.AreEqual(6, halloran);
        }

        [Test]
        public void Catalog_StartCityDistribution_Is3_2_3_2_3_3_2_2()
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                string city = _catalog.playableCharacters[i].startCityId;
                counts[city] = (counts.ContainsKey(city) ? counts[city] : 0) + 1;
            }
            Assert.AreEqual(3, counts["ashford"]);
            Assert.AreEqual(2, counts["city_b"]);
            Assert.AreEqual(3, counts["millport"]);
            Assert.AreEqual(2, counts["st_jude"]);
            Assert.AreEqual(3, counts["timberline"]);
            Assert.AreEqual(3, counts["cedar_crest"]);
            Assert.AreEqual(2, counts["caldera"]);
            Assert.AreEqual(2, counts["new_york"]);
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData ch = _catalog.playableCharacters[i];
                Assert.IsNotNull(_catalog.FindCity(ch.startCityId), ch.id + " start city exists");
                Assert.IsTrue(ch.tier >= 1 && ch.tier <= 6, ch.id + " tier 1..6");
            }
        }

        [Test]
        public void Catalog_StandingBands_MatchTheSpread()
        {
            Dictionary<string, int> bands = new Dictionary<string, int>();
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                string band = _catalog.playableCharacters[i].standingBand;
                bands[band] = (bands.ContainsKey(band) ? bands[band] : 0) + 1;
            }
            Assert.AreEqual(5, bands["Bottom 10%"]);
            Assert.AreEqual(2, bands["Lower"]);
            Assert.AreEqual(5, bands["Middle"]);
            Assert.AreEqual(3, bands["Upper"]);
            Assert.AreEqual(5, bands["Top 10%"]);
        }

        [Test]
        public void Catalog_Ages_MatchTheTwentyCanonAges()
        {
            for (int i = 0; i < AllIds.Length; i++)
            {
                PlayableCharacterData ch = _catalog.FindPlayableCharacter(AllIds[i]);
                Assert.AreEqual(AllAges[i], ch.age, AllIds[i] + " age");
            }
        }

        [Test]
        public void Catalog_RequiredFieldsAreFilled_AndModelKeysAreCharId()
        {
            HashSet<string> boons = new HashSet<string>();
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData ch = _catalog.playableCharacters[i];
                Assert.IsFalse(string.IsNullOrEmpty(ch.displayName), ch.id + " displayName");
                Assert.IsFalse(string.IsNullOrEmpty(ch.shortName), ch.id + " shortName");
                Assert.IsFalse(string.IsNullOrEmpty(ch.roleTag), ch.id + " roleTag");
                Assert.IsFalse(string.IsNullOrEmpty(ch.pronoun), ch.id + " pronoun");
                Assert.IsFalse(string.IsNullOrEmpty(ch.standingLine), ch.id + " standingLine");
                Assert.IsFalse(string.IsNullOrEmpty(ch.skill), ch.id + " skill");
                Assert.IsFalse(string.IsNullOrEmpty(ch.boonId), ch.id + " boonId");
                Assert.IsFalse(string.IsNullOrEmpty(ch.boonName), ch.id + " boonName");
                Assert.IsFalse(string.IsNullOrEmpty(ch.boonText), ch.id + " boonText");
                Assert.IsFalse(string.IsNullOrEmpty(ch.secret), ch.id + " secret");
                Assert.IsFalse(string.IsNullOrEmpty(ch.bio), ch.id + " bio");
                Assert.IsFalse(string.IsNullOrEmpty(ch.voiceLine), ch.id + " voiceLine");
                Assert.AreEqual("Char_" + ch.id, ch.modelKey, ch.id + " modelKey");
                Assert.IsTrue(BoonRules.IsKnownBoon(ch.boonId), ch.id + " boonId resolves: " + ch.boonId);
                Assert.IsTrue(boons.Add(ch.boonId), "boon id unique: " + ch.boonId);
            }
            Assert.AreEqual(20, boons.Count);
        }

        // ------------------------------------------------------------------ the 20 bonds

        [Test]
        public void Bonds_EveryMainHasABond_AndThe16NpcBondsAreUnique()
        {
            int cross = 0;
            HashSet<string> npcBonds = new HashSet<string>();
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                PlayableCharacterData ch = _catalog.playableCharacters[i];
                Assert.IsFalse(string.IsNullOrEmpty(ch.bondId), ch.id + " has a bondId");
                Assert.IsFalse(string.IsNullOrEmpty(ch.bondDisplayName), ch.id + " bondDisplayName");
                Assert.IsFalse(string.IsNullOrEmpty(ch.bondGlance), ch.id + " bondGlance");
                Assert.AreEqual("Char_" + ch.bondId, ch.bondModelKey, ch.id + " bondModelKey");
                Assert.AreEqual(ch.bondDisplayName, ch.bondName, ch.id + " bondDisplayName mirrors bondName");
                Assert.IsNotNull(_catalog.FindCity(ch.bondCityId), ch.id + " bond city exists");
                Assert.AreNotEqual(ch.id, ch.bondId, ch.id + " bond is not itself");
                if (ch.bondIsPlayable)
                {
                    cross++;
                    Assert.IsNotNull(_catalog.FindPlayableCharacter(ch.bondId), ch.id + " cross-link points at a playable id");
                    Assert.IsNull(_catalog.FindBondCharacter(ch.bondId), ch.id + " cross-link is not in bondCharacters");
                }
                else
                {
                    Assert.IsTrue(npcBonds.Add(ch.bondId), "NPC bond id unique: " + ch.bondId);
                    Assert.IsNull(_catalog.FindPlayableCharacter(ch.bondId), ch.bondId + " NPC bond is not a playable id");
                    BondCharacterData bond = _catalog.FindBondCharacter(ch.bondId);
                    Assert.IsNotNull(bond, "bondCharacters has " + ch.bondId);
                    Assert.AreEqual(ch.id, bond.ownedBy);
                    Assert.AreEqual(ch.bondCityId, bond.cityId);
                    Assert.AreEqual("Char_" + ch.bondId, bond.modelKey);
                }
            }
            Assert.AreEqual(4, cross, "4 playable cross-link bonds");
            Assert.AreEqual(16, npcBonds.Count, "16 NPC bonds");
            Assert.AreEqual(16, _catalog.bondCharacters.Count);
            Assert.IsNull(_catalog.FindBondCharacter("nope"));
            Assert.IsNull(_catalog.FindBondCharacter(null));
        }

        [Test]
        public void Bonds_CrossLinksAreMacBridie_DashConnie_SimoneDesmond_WithSimoneDesmondReciprocal()
        {
            Assert.AreEqual("bridie_okane", _catalog.FindPlayableCharacter("mac_tulley").bondId);
            Assert.AreEqual("connie_duchamp", _catalog.FindPlayableCharacter("dash_beaumont").bondId);
            Assert.AreEqual("simone_beaumont", _catalog.FindPlayableCharacter("desmond_okane").bondId);
            Assert.AreEqual("desmond_okane", _catalog.FindPlayableCharacter("simone_beaumont").bondId);
            Assert.AreEqual("simone_beaumont", _catalog.FindPlayableCharacter("desmond_okane").bondId, "Simone and Desmond are each other's bond");
            // Mac and Dash's bonds are playable but not reciprocal (Bridie pairs with Griff, Connie with Sylvie).
            Assert.AreEqual("griff_doyle", _catalog.FindPlayableCharacter("bridie_okane").bondId);
            Assert.AreEqual("sylvie_marchand", _catalog.FindPlayableCharacter("connie_duchamp").bondId);
        }

        [Test]
        public void Bonds_CanonCityMapping()
        {
            Assert.AreEqual("ashford", _catalog.FindPlayableCharacter("mac_tulley").bondCityId);
            Assert.AreEqual("ashford", _catalog.FindPlayableCharacter("bridie_okane").bondCityId);
            Assert.AreEqual("city_b", _catalog.FindPlayableCharacter("tessa_mae_keenan").bondCityId);
            Assert.AreEqual("millport", _catalog.FindPlayableCharacter("roz_kavanagh").bondCityId);
            Assert.AreEqual("st_jude", _catalog.FindPlayableCharacter("desmond_okane").bondCityId);
            Assert.AreEqual("cedar_crest", _catalog.FindPlayableCharacter("jules_corrigan").bondCityId);
            Assert.AreEqual("caldera", _catalog.FindPlayableCharacter("hart_winslow").bondCityId);
            Assert.AreEqual("caldera", _catalog.FindPlayableCharacter("dash_beaumont").bondCityId);
            Assert.AreEqual("st_jude", _catalog.FindPlayableCharacter("simone_beaumont").bondCityId);
            Assert.AreEqual("millport", _catalog.FindPlayableCharacter("lorna_bouchard").bondCityId);
            Assert.AreEqual("timberline", _catalog.FindPlayableCharacter("ezra_colton").bondCityId);
            Assert.AreEqual("cedar_crest", _catalog.FindPlayableCharacter("nicky_trevino").bondCityId);
            Assert.AreEqual("caldera", _catalog.FindPlayableCharacter("connie_duchamp").bondCityId);
            Assert.AreEqual("new_york", _catalog.FindPlayableCharacter("milo_fang").bondCityId);
            Assert.AreEqual("timberline", _catalog.FindPlayableCharacter("wren_halloran").bondCityId);
            Assert.AreEqual("ashford", _catalog.FindPlayableCharacter("joe_teller").bondCityId);
            Assert.AreEqual("millport", _catalog.FindPlayableCharacter("ines_montoya").bondCityId);
            Assert.AreEqual("timberline", _catalog.FindPlayableCharacter("sy_mcallister").bondCityId);
            Assert.AreEqual("cedar_crest", _catalog.FindPlayableCharacter("priya_raman").bondCityId);
            Assert.AreEqual("new_york", _catalog.FindPlayableCharacter("mo_baptiste").bondCityId);
        }

        // ------------------------------------------------------------------ NewGame(characterId)

        [Test]
        public void NewGame_WithCharacter_SetsCharacterIdHomeAndCurrentCity()
        {
            GameManager gm = NewGame("dash_beaumont");
            PlayerProgress p = gm.State.player;
            Assert.AreEqual("dash_beaumont", p.characterId);
            Assert.AreEqual("city_b", p.homeCityId);
            Assert.AreEqual("city_b", p.currentCityId);
            Assert.AreEqual(1, p.unlockedCityIds.Count);
            Assert.AreEqual("city_b", p.unlockedCityIds[0]);
        }

        [Test]
        public void NewGame_WithCharacter_RecordsTheOther19AsRivalClaimants()
        {
            GameManager gm = NewGame("mac_tulley");
            List<RivalClaimant> rivals = gm.State.player.rivalClaimants;
            Assert.AreEqual(19, rivals.Count);
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < rivals.Count; i++)
            {
                Assert.AreNotEqual("mac_tulley", rivals[i].characterId, "the chosen character is not their own rival");
                Assert.IsTrue(seen.Add(rivals[i].characterId), "rival unique: " + rivals[i].characterId);
                PlayableCharacterData def = _catalog.FindPlayableCharacter(rivals[i].characterId);
                Assert.IsNotNull(def);
                Assert.AreEqual(def.startCityId, rivals[i].cityId, rivals[i].characterId + " rival claims their start city");
            }
            Assert.IsTrue(seen.Contains("bridie_okane"));
            Assert.IsTrue(seen.Contains("mo_baptiste"));
        }

        [Test]
        public void NewGame_Parameterless_IsLegacy_NoCharacterNoBoons()
        {
            GameManager gm = LegacyGame();
            PlayerProgress p = gm.State.player;
            Assert.AreEqual("", p.characterId);
            Assert.AreEqual("ashford", p.currentCityId);
            Assert.AreEqual(50, p.cleanCash);
            Assert.AreEqual(10, p.respect);
            Assert.AreEqual(0, p.bottles.Count);
            Assert.AreEqual(0, p.ingredients.Count);
            Assert.AreEqual(0, p.discoveredRecipeIds.Count);
            Assert.AreEqual(0, p.unlockedCityIds.Count);
            Assert.AreEqual(0, p.rivalClaimants.Count);
            Assert.AreEqual(0, gm.State.FindCity("city_b").heat);
            Assert.AreEqual(1f, BoonRules.SalePriceMultiplier(p, _cfg, _catalog, "bourbon", true, null, false));
            Assert.AreEqual(300, BoonRules.SiteBuyPrice(300, Slice.KindDiveBar, p, _cfg, _catalog));
            Assert.AreEqual(40, BoonRules.CharmGateRespect(40, p, _cfg, _catalog));
            Assert.AreEqual(100, BoonRules.BribeCost(100, p, _cfg, _catalog));
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "mash_pour"));
            Assert.AreEqual(1f, BoonRules.SiteIncomeMultiplier(p, _cfg, _catalog, _catalog.FindBusinessByKind(CardTable)));
        }

        [Test]
        public void NewGame_UnknownCharacter_Throws()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            Assert.Throws<ArgumentException>(delegate { gm.NewGame("nobody_here"); });
            Assert.IsNull(gm.State, "a failed NewGame leaves no half-built state");
        }

        [Test]
        public void NewGame_T5StartCity_IsPreUnlocked_AndTravelWorksAtLevel1_WhileALockedCityRefuses()
        {
            GameManager gm = NewGame("hart_winslow");
            Assert.AreEqual("caldera", gm.State.player.currentCityId);
            Assert.AreEqual(1, gm.State.player.level);
            PlayerProgress p = gm.State.player;
            CityData caldera = _catalog.FindCity("caldera");
            CityData newYork = _catalog.FindCity("new_york");
            Assert.AreEqual(7, caldera.unlockLevel);
            Assert.IsTrue(CharacterSelectRules.IsCityUnlocked(p, caldera), "start city pre-unlocked despite unlockLevel 7");
            Assert.IsFalse(CharacterSelectRules.IsCityUnlocked(p, newYork), "other locked city still gated by level");
            CoreResult locked = gm.Travel("new_york");
            Assert.IsFalse(locked.success);
            Assert.IsTrue(locked.error.Contains("locked"), locked.error);
            CoreResult ok = gm.Travel(Slice.Ashford);
            Assert.IsTrue(ok.success, ok.error);
            Assert.AreEqual(Slice.Ashford, gm.State.player.currentCityId);
        }

        // ------------------------------------------------------------------ start boons

        [Test]
        public void StartBoon_ColdDeck_GivesCashAndHeat()
        {
            GameManager gm = NewGame("dash_beaumont");
            Assert.AreEqual(150, gm.State.player.cleanCash);
            Assert.AreEqual(10, gm.State.FindCity("city_b").heat);
            Assert.AreEqual(10, gm.State.player.respect, "no Respect boon");
        }

        [Test]
        public void StartBoon_CourtroomRead_RiverMarkers_Regulars_GiveRespect()
        {
            Assert.AreEqual(30, NewGame("hart_winslow").State.player.respect);
            Assert.AreEqual(35, NewGame("simone_beaumont").State.player.respect);
            Assert.AreEqual(20, NewGame("tessa_mae_keenan").State.player.respect);
            Assert.AreEqual(10, NewGame("mac_tulley").State.player.respect, "no Respect boon");
        }

        [Test]
        public void StartBoon_StillHand_GivesOneBottle_AndFratRoute_GivesACrate()
        {
            GameManager mac = NewGame("mac_tulley");
            Assert.AreEqual(1, BottleStocks.CountOf(mac.State.player.bottles, "bourbon", 100, null));
            GameManager jules = NewGame("jules_corrigan");
            Assert.AreEqual(6, BottleStocks.CountOf(jules.State.player.bottles, "bourbon", 100, null));
            Assert.AreEqual(0, NewGame("tessa_mae_keenan").State.player.bottles.Count);
        }

        [Test]
        public void StartBoon_RarePalate_GivesTheHighestValueIngredient()
        {
            GameManager gm = NewGame("mo_baptiste");
            Assert.AreEqual(1, IngredientStocks.CountOf(gm.State.player.ingredients, "chili_honey"), "highest valueAdd ingredient in the fixture");
            Assert.AreEqual(1, IngredientStocks.Total(gm.State.player.ingredients));
        }

        [Test]
        public void StartBoon_BotanyDegree_AndLabMethod_KnowOneBaseRecipe_AndCreditItsXp()
        {
            GameManager wren = NewGame("wren_halloran");
            Assert.AreEqual(1, wren.State.player.discoveredRecipeIds.Count);
            Assert.AreEqual("herb|", wren.State.player.discoveredRecipeIds[0]);
            Assert.AreEqual(_cfg.xpFirstSaleNewRecipe, wren.State.player.xp);
            Assert.AreEqual(_cfg.xpFirstSaleNewRecipe, NewGame("priya_raman").State.player.xp);
            Assert.AreEqual(0, NewGame("mac_tulley").State.player.discoveredRecipeIds.Count);
        }

        // ------------------------------------------------------------------ sale boons

        [Test]
        public void Sale_ChemistsPalette_AddsTenPercent()
        {
            GameManager legacy = LegacyGame();
            Assert.AreEqual(18, SellBourbon(legacy));
            GameManager bridie = NewGame("bridie_okane");
            Assert.AreEqual(20, SellBourbon(bridie), "18 x 1.10 = 19.8 -> 20"); // 19.8 away from zero = 20
        }

        [Test]
        public void Sale_Regulars_OnlyDaySales_And_LongOddsFratRouteBookiesEar_OnlyNightSales()
        {
            GameManager legacy = LegacyGame();
            Assert.AreEqual(18, SellBourbon(legacy));
            Assert.AreEqual(27, SellBourbonAtNight(legacy));

            GameManager tessa = NewGame("tessa_mae_keenan");
            Assert.AreEqual(20, SellBourbon(tessa), "day +10%");
            Assert.AreEqual(27, SellBourbonAtNight(tessa), "no night bonus");

            string[] nightBoonChars = { "ezra_colton", "jules_corrigan", "milo_fang" };
            for (int i = 0; i < nightBoonChars.Length; i++)
            {
                GameManager g = NewGame(nightBoonChars[i]);
                Assert.AreEqual(18, SellBourbon(g), nightBoonChars[i] + " day unchanged");
                Assert.AreEqual(30, SellBourbonAtNight(g), nightBoonChars[i] + " night 27 x 1.10 = 29.7 -> 30");
            }
        }

        [Test]
        public void Sale_SecondDeal_BoostsOnlyTheHomeProduct()
        {
            GameManager lucky = NewGame("lorna_bouchard");
            Assert.AreEqual(33, Sell(lucky, "chips"), "chips 30 x 1.10 = 33");
            Assert.AreEqual(18, Sell(lucky, "bourbon"), "other product unchanged");
        }

        [Test]
        public void Sale_RarePalate_BoostsAllProducts()
        {
            GameManager mo = NewGame("mo_baptiste");
            Assert.AreEqual(20, Sell(mo, "bourbon"));
            Assert.AreEqual(33, Sell(mo, "chips"));
            Assert.AreEqual(26, Sell(mo, "herb"), "24 x 1.10 = 26.4 -> 26");
        }

        [Test]
        public void Sale_BotanyDegree_BoostsHarvestProductOnly()
        {
            GameManager wren = NewGame("wren_halloran");
            Assert.AreEqual(26, Sell(wren, "herb"), "harvest product 24 x 1.10 = 26.4 -> 26");
            Assert.AreEqual(18, Sell(wren, "bourbon"), "non-harvest product unchanged");
        }

        [Test]
        public void Sale_ChemistsKit_FirstBatchOfANewRecipeGainsOneQualityTier()
        {
            GameManager ines = NewGame("ines_montoya");
            // First sale of the plain herb recipe: quality tier 100 -> 120, 24 x 1.2 = 28.8 -> 29.
            Assert.AreEqual(29, Sell(ines, "herb"));
            // Same recipe again: no boost, 24.
            Assert.AreEqual(24, Sell(ines, "herb"));
            // A new recipe (herb + hot_sauce): 29 x 1.2 = 34.8 -> 35.
            Assert.AreEqual(35, Sell(ines, "herb", "hot_sauce"));
            Assert.AreEqual(29, Sell(ines, "herb", "hot_sauce"));
        }

        [Test]
        public void Sale_LabMethod_BoostsOnlyTheFirstSaleOfANewRecipe()
        {
            GameManager priya = NewGame("priya_raman");
            // The base herb recipe is pre-known, so its first sale is not new: 24.
            Assert.AreEqual(24, Sell(priya, "herb"));
            // A brand-new recipe (herb 24 + hot_sauce 5 = 29): 29 x 1.10 = 31.9 -> 32.
            Assert.AreEqual(32, Sell(priya, "herb", "hot_sauce"));
            Assert.AreEqual(29, Sell(priya, "herb", "hot_sauce"));
        }

        // ------------------------------------------------------------------ discounts / gates / respect

        [Test]
        public void Buy_Clipboard_DiscountsEverySite()
        {
            GameManager roz = NewGame("roz_kavanagh");
            roz.AddDirtyCash(270);
            CoreResult r = roz.TryBuyBusiness(Slice.SpurAshford); // askPrice 300
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(0, roz.State.player.dirtyCash, "paid 270");

            GameManager legacy = LegacyGame();
            legacy.AddDirtyCash(299);
            Assert.IsFalse(legacy.TryBuyBusiness(Slice.SpurAshford).success, "legacy pays the full 300");
            legacy.AddDirtyCash(1);
            Assert.IsTrue(legacy.TryBuyBusiness(Slice.SpurAshford).success);
        }

        [Test]
        public void Buy_OldRooms_DiscountsOnlyTheHomeProductionKind()
        {
            GameManager joe = NewGame("joe_teller");
            joe.AddDirtyCash(198);
            CoreResult grow = joe.TryBuyBusiness(GrowSiteAshford); // 220 x 0.9 = 198
            Assert.IsTrue(grow.success, grow.error);
            Assert.AreEqual(0, joe.State.player.dirtyCash);

            GameManager joe2 = NewGame("joe_teller");
            joe2.AddDirtyCash(299);
            Assert.IsFalse(joe2.TryBuyBusiness(Slice.SpurAshford).success, "non-grow site keeps its full price");
        }

        [Test]
        public void Bribe_CourtroomRead_CostsFifteenPercentLess()
        {
            GameManager hart = NewGame("hart_winslow");
            hart.AddDirtyCash(85);
            CoreResult r = hart.TryBribePillar(Slice.Ashford, "sheriff");
            Assert.IsTrue(r.success, r.error);
            Assert.AreEqual(0, hart.State.player.dirtyCash, "100 x 0.85 = 85");

            GameManager legacy = LegacyGame();
            legacy.AddDirtyCash(99);
            Assert.IsFalse(legacy.TryBribePillar(Slice.Ashford, "sheriff").success, "legacy pays 100");
        }

        [Test]
        public void Respect_Confessional_AmplifiesPositiveGainsOnly()
        {
            GameManager desmond = NewGame("desmond_okane");
            Assert.AreEqual(10, desmond.State.player.respect);
            Assert.AreEqual(20, desmond.AddRespect(8), "8 x 1.25 = 10");
            Assert.AreEqual(16, desmond.AddRespect(-4), "penalties are not amplified");

            GameManager legacy = LegacyGame();
            Assert.AreEqual(18, legacy.AddRespect(8));
        }

        [Test]
        public void CharmGate_Confessional_OneRungLess_And_RiverMarkers_TenPercentLess()
        {
            DialogueOption option = new DialogueOption { text = "Charm", requiresRespect = 40, cashDelta = 0, respectDelta = 0, heatDelta = 0, action = DialogueActions.EndName, nextId = "" };

            // Confessional: gate 40 - 10 = 30. Start 10 + 16 Respect (x1.25 = 20) = 30 -> passes.
            GameManager desmond = NewGame("desmond_okane");
            desmond.AddRespect(16);
            Assert.AreEqual(30, desmond.State.player.respect);
            Assert.IsTrue(desmond.ApplyDialogueOption(option).success, "30 meets the reduced gate of 30");

            // River Markers: gate round(40 x 0.9) = 36. Start 35 -> fails; +1 -> 36 passes.
            GameManager simone = NewGame("simone_beaumont");
            Assert.AreEqual(35, simone.State.player.respect);
            Assert.IsFalse(simone.ApplyDialogueOption(option).success, "35 < 36");
            simone.AddRespect(1);
            Assert.IsTrue(simone.ApplyDialogueOption(option).success, "36 meets the reduced gate of 36");

            // Legacy: full gate 40.
            GameManager legacy = LegacyGame();
            legacy.AddRespect(36);
            Assert.AreEqual(46, legacy.State.player.respect);
            legacy.State.player.respect = 39;
            Assert.IsFalse(legacy.ApplyDialogueOption(option).success, "legacy needs the full 40");
        }

        // ------------------------------------------------------------------ lab / income / travel / convoy

        [Test]
        public void LabUpgrade_ChemistsKit_FirstAnyLabIsFree_TheOldRooms_FirstHomeKindOnly()
        {
            // Ines (Chemist's Kit): first lab upgrade is free on a chop-shop lab.
            GameManager ines = NewGame("ines_montoya");
            ines.AddDirtyCash(480);
            Assert.IsTrue(ines.TryBuyBusiness(ChopSiteAshford).success);
            Assert.AreEqual(0, ines.State.player.dirtyCash);
            CoreResult up = ines.TryUpgradeLab(ChopSiteAshford);
            Assert.IsTrue(up.success, up.error);
            Assert.AreEqual(1, ines.State.FindBusiness(ChopSiteAshford, out CityState inesCity).labLevel);
            // Second upgrade (another lab) is no longer free: costs 150.
            ines.AddDirtyCash(220);
            Assert.IsTrue(ines.TryBuyBusiness(GrowSiteAshford).success);
            CoreResult second = ines.TryUpgradeLab(GrowSiteAshford);
            Assert.IsFalse(second.success, "second lab upgrade costs 150");
            Assert.IsTrue(second.error.Contains("150"), second.error);

            // Joe (The Old Rooms): grow-room upgrade is free; a non-grow lab (chop shop) is not.
            GameManager joe = NewGame("joe_teller");
            joe.AddDirtyCash(198);
            Assert.IsTrue(joe.TryBuyBusiness(GrowSiteAshford).success);
            CoreResult growUp = joe.TryUpgradeLab(GrowSiteAshford);
            Assert.IsTrue(growUp.success, growUp.error);
            Assert.IsFalse(joe.TryUpgradeLab(GrowSiteAshford).success, "second grow-room upgrade costs 350");

            GameManager joe2 = NewGame("joe_teller");
            joe2.AddDirtyCash(480);
            Assert.IsTrue(joe2.TryBuyBusiness(ChopSiteAshford).success);
            CoreResult chopUp = joe2.TryUpgradeLab(ChopSiteAshford);
            Assert.IsFalse(chopUp.success, "a chop-shop lab is not a grow room: costs 150");
            Assert.IsTrue(chopUp.error.Contains("150"), chopUp.error);

            // Legacy: the first lab upgrade costs 150.
            GameManager legacy = LegacyGame();
            legacy.AddDirtyCash(220);
            Assert.IsTrue(legacy.TryBuyBusiness(GrowSiteAshford).success);
            CoreResult legacyUp = legacy.TryUpgradeLab(GrowSiteAshford);
            Assert.IsFalse(legacyUp.success, "legacy pays 150 for the first lab upgrade");
            Assert.IsTrue(legacyUp.error.Contains("150"), legacyUp.error);
        }

        [Test]
        public void Income_CageSense_BoostsHomeSchemeSitesOnly()
        {
            GameManager connie = NewGame("connie_duchamp");
            GameManager legacy = LegacyGame();
            Scenario scenario = new Scenario();
            BusinessSiteData tableSite = new BusinessSiteData { siteId = "s_table", cityId = "city_b", kind = CardTable, incomePerTick = 100, integrityMax = 100 };
            BusinessSiteData barSite = new BusinessSiteData { siteId = "s_bar", cityId = "city_b", kind = BarAlc, incomePerTick = 100, integrityMax = 100 };
            BusinessState table = new BusinessState { siteId = "s_table", kind = CardTable, owner = OwnerIds.Player, integrity = 100 };
            BusinessState bar = new BusinessState { siteId = "s_bar", kind = BarAlc, owner = OwnerIds.Player, integrity = 100 };
            CityState city = connie.State.FindCity("city_b");
            CityState legacyCity = legacy.State.FindCity("city_b");

            Assert.AreEqual(100, EconomySim.IncomeForTick(tableSite, table, legacyCity, legacy.State, _cfg, _catalog));
            int gambling = EconomySim.IncomeForTick(tableSite, table, city, connie.State, _cfg, _catalog);
            int alcohol = EconomySim.IncomeForTick(barSite, bar, city, connie.State, _cfg, _catalog);
            Assert.AreEqual(110, gambling, "Gambling home scheme +10%");
            Assert.AreEqual(100, alcohol, "other schemes unchanged");
        }

        [Test]
        public void TravelAndConvoy_PassRunner_OneTickLess_AndTenPercentLessRisk()
        {
            GameManager sy = NewGame("sy_mcallister");
            GameManager legacy = LegacyGame();
            Assert.AreEqual(2, legacy.TravelTicksFor(Slice.Ashford, Slice.CityB));
            Assert.AreEqual(1, sy.TravelTicksFor(Slice.Ashford, Slice.CityB), "2 - 1 = 1 tick");

            float legacyRisk = ConvoyRules.RouteRisk(legacy.State, _catalog, _cfg, Slice.Ashford, Slice.CityB);
            float syRisk = ConvoyRules.RouteRisk(sy.State, _catalog, _cfg, Slice.Ashford, Slice.CityB);
            Assert.AreEqual(0.2f, legacyRisk, 1e-4f);
            Assert.AreEqual(0.18f, syRisk, 1e-4f, "0.2 x 0.9");

            BottleStocks.Add(legacy.State.FindCity(Slice.Ashford).crate, "bourbon", 100, 5);
            BottleStocks.Add(sy.State.FindCity(Slice.Ashford).crate, "bourbon", 100, 5);
            long legacyTick = legacy.State.tickIndex;
            long syTick = sy.State.tickIndex;
            Assert.IsTrue(legacy.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "bourbon", 2).success);
            Assert.IsTrue(sy.TryDispatchConvoy(Slice.Ashford, Slice.CityB, "bourbon", 2).success);
            Assert.AreEqual(legacyTick + 2, legacy.State.player.convoys[0].arriveTick, "legacy convoy 2 ticks");
            Assert.AreEqual(syTick + 1, sy.State.player.convoys[0].arriveTick, "Pass Runner convoy 1 tick");
        }

        // ------------------------------------------------------------------ minigame helpers

        [Test]
        public void MinigameWindows_StillHand_PourAndShakeHoldFillOnly()
        {
            GameManager mac = NewGame("mac_tulley");
            PlayerProgress p = mac.State.player;
            Assert.AreEqual(1.15f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "mash_pour"), 1e-4f);
            Assert.AreEqual(1.15f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "bottle_fill"), 1e-4f);
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "still_pressure"), 1e-4f, "timing bar is not a pour/shake hold");
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "card_stack"), 1e-4f);
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "unknown_minigame"), 1e-4f);
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(LegacyGame().State.player, _cfg, _catalog, "mash_pour"), 1e-4f);
        }

        [Test]
        public void MinigameWindows_ColdDeckAndTell_AllSpotTheTell()
        {
            string[] chars = { "dash_beaumont", "nicky_trevino" };
            for (int i = 0; i < chars.Length; i++)
            {
                PlayerProgress p = NewGame(chars[i]).State.player;
                Assert.AreEqual(1.15f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "jar_burp"), 1e-4f, chars[i]);
                Assert.AreEqual(1.15f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "bouncer_check"), 1e-4f, chars[i]);
                Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(p, _cfg, _catalog, "card_stack"), 1e-4f, chars[i]);
            }
        }

        [Test]
        public void MinigameWindows_SecondDeal_CardStackOnly_And_CageSense_EveryClickSort()
        {
            PlayerProgress lucky = NewGame("lorna_bouchard").State.player;
            Assert.AreEqual(1.15f, BoonRules.MinigameWindowMultiplier(lucky, _cfg, _catalog, "card_stack"), 1e-4f);
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(lucky, _cfg, _catalog, "chip_skim"), 1e-4f, "only the card-stack table");
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(lucky, _cfg, _catalog, "slot_rig"), 1e-4f);

            PlayerProgress connie = NewGame("connie_duchamp").State.player;
            Assert.AreEqual(1.10f, BoonRules.MinigameWindowMultiplier(connie, _cfg, _catalog, "card_stack"), 1e-4f);
            Assert.AreEqual(1.10f, BoonRules.MinigameWindowMultiplier(connie, _cfg, _catalog, "leaf_trim"), 1e-4f, "every ClickSort");
            Assert.AreEqual(1f, BoonRules.MinigameWindowMultiplier(connie, _cfg, _catalog, "slot_rig"), 1e-4f, "timing bar unchanged");
        }

        [Test]
        public void MinigameRetries_LongOdds_HasOneFreeRetry()
        {
            Assert.AreEqual(1, BoonRules.MinigameFreeRetries(NewGame("ezra_colton").State.player, _cfg, _catalog));
            Assert.AreEqual(0, BoonRules.MinigameFreeRetries(NewGame("mac_tulley").State.player, _cfg, _catalog));
            Assert.AreEqual(0, BoonRules.MinigameFreeRetries(LegacyGame().State.player, _cfg, _catalog));
        }

        [Test]
        public void BoonRules_KnownBoonIds_AreExactly20()
        {
            Assert.AreEqual(20, BoonRules.KnownBoonIds.Count);
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < BoonRules.KnownBoonIds.Count; i++)
            {
                Assert.IsTrue(seen.Add(BoonRules.KnownBoonIds[i]), "unique boon id " + BoonRules.KnownBoonIds[i]);
                Assert.IsTrue(BoonRules.IsKnownBoon(BoonRules.KnownBoonIds[i]));
            }
            Assert.IsFalse(BoonRules.IsKnownBoon(""));
            Assert.IsFalse(BoonRules.IsKnownBoon(null));
            Assert.IsFalse(BoonRules.IsKnownBoon("nope"));
            for (int i = 0; i < _catalog.playableCharacters.Count; i++)
            {
                Assert.IsTrue(BoonRules.IsKnownBoon(_catalog.playableCharacters[i].boonId), _catalog.playableCharacters[i].id);
            }
        }

        // ------------------------------------------------------------------ save / migration

        [Test]
        public void Save_RoundTrip_PreservesCharacterUnlockedCitiesAndRivals()
        {
            MemorySaveStore store = new MemorySaveStore();
            FakeStateSerializer serializer = new FakeStateSerializer();
            SaveSystem saves = new SaveSystem(serializer, store);
            GameManager gm = new GameManager(_cfg, _catalog, saves);
            gm.NewGame("hart_winslow");

            Assert.IsTrue(saves.Save(gm.State), "save");
            SaveLoadResult result = saves.Load();
            Assert.IsTrue(result.success, result.error);
            Assert.IsFalse(result.migrated);
            Assert.AreEqual(11, result.fromSchemaVersion);
            Assert.AreEqual(StateSnapshot.Dump(gm.State), StateSnapshot.Dump(result.state), "v4 state with a character round-trips deep-equal");
            Assert.AreEqual("hart_winslow", result.state.player.characterId);
            Assert.AreEqual(1, result.state.player.unlockedCityIds.Count);
            Assert.AreEqual("caldera", result.state.player.unlockedCityIds[0]);
            Assert.AreEqual(19, result.state.player.rivalClaimants.Count);
        }

        [Test]
        public void Save_MigrateV3ToV4_DefaultsCharacterFields()
        {
            WorldState v3 = GameManager.CreateNewState(_cfg, _catalog);
            v3.schemaVersion = 3;
            v3.player.characterId = null;
            v3.player.unlockedCityIds = null;
            v3.player.rivalClaimants = null;

            WorldState migrated = SaveMigration.Migrate(v3);

            Assert.AreEqual(SaveMigration.CurrentVersion, migrated.schemaVersion);
            Assert.AreEqual("", migrated.player.characterId);
            Assert.AreEqual(0, migrated.player.unlockedCityIds.Count);
            Assert.AreEqual(0, migrated.player.rivalClaimants.Count);
        }

        // ------------------------------------------------------------------ helpers

        private int Sell(GameManager gm, string productId, params string[] ingredientIds)
        {
            List<string> ids = new List<string>(ingredientIds ?? new string[0]);
            SaleResult r = gm.Sell(new MixedBatch(productId, ids, _cfg.shakeQualityStandard));
            Assert.IsTrue(r.success, r.error);
            return r.price;
        }

        private int SellBourbon(GameManager gm)
        {
            return Sell(gm, Slice.ProductBourbon);
        }

        private int SellBourbonAtNight(GameManager gm)
        {
            // NewGame starts at tick 7 (07:00). Night starts at nightStartHour (19:00) = tick 19.
            gm.AdvanceTicks(12);
            Assert.AreEqual(19, gm.State.tickIndex);
            Assert.IsTrue(GameClock.IsNight(gm.State.tickIndex, _cfg));
            return SellBourbon(gm);
        }

        private sealed class Scenario
        {
        }
    }
}
