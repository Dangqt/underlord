#if UNITY_EDITOR
// UNITY_EDITOR guard (same as WarRoomFormatTests / SyndicateFormatTests): CharacterSelectFormat
// lives in the UL.Gameplay assembly (namespace Underlord.UI,
// Scripts/Gameplay/Economy/CharacterSelectFormat.cs) so this EditMode assembly (UL.Core +
// UL.Gameplay) can test it directly. Tools/CoreVerifier compiles Tests/EditMode/** engine-free
// WITHOUT the gameplay assembly, so this file is compiled out there; Unity's EditMode assembly
// defines UNITY_EDITOR, and Tools/WarRoomVerifier defines it too, so the same fixture runs in
// Unity's Test Runner and offline.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure text tests for CharacterSelectFormat (the 20 playable characters, story-bible sections 4-6).</summary>
    [TestFixture]
    public class CharacterSelectFormatTests
    {
        [Test]
        public void Frame_CopyAndErrors()
        {
            Assert.AreEqual("CHARACTER SELECT", CharacterSelectFormat.Kicker);
            Assert.AreEqual("WHO IS COMING BACK?", CharacterSelectFormat.Title);
            Assert.IsTrue(CharacterSelectFormat.Subtitle.IndexOf("corridor", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("[A/D] family · [W/S] pick · [1-3] jump · [Enter] Start · [Esc] Back", CharacterSelectFormat.NavHint);
            Assert.AreEqual(CharacterSelectFormat.NavHint, CharacterSelectFormat.FooterHint);
            Assert.AreEqual("Back", CharacterSelectFormat.BackLabel);
            Assert.AreEqual("Start", CharacterSelectFormat.StartLabel);
            Assert.AreEqual("No character selected", CharacterSelectFormat.ErrorNoSelection);
            Assert.AreEqual("Character data not loaded", CharacterSelectFormat.ErrorDataNotLoaded);
            Assert.AreEqual("Char_", CharacterSelectFormat.ModelKeyPrefix);
            Assert.AreEqual(20, CharacterSelectFormat.CharacterCount);
            Assert.AreEqual(3, CharacterSelectFormat.FamilyIds.Length);
            Assert.AreEqual("okane", CharacterSelectFormat.FamilyIds[0]);
            Assert.AreEqual("beaumont", CharacterSelectFormat.FamilyIds[1]);
            Assert.AreEqual("halloran", CharacterSelectFormat.FamilyIds[2]);
        }

        [Test]
        public void Roster_TwentyIdsInStoryBibleOrder()
        {
            string[] ids = CharacterSelectFormat.AllIds();
            Assert.AreEqual(20, ids.Length);
            Assert.AreEqual("mac_tulley", ids[0]);
            Assert.AreEqual("hart_winslow", ids[6]);
            Assert.AreEqual("dash_beaumont", ids[7]);
            Assert.AreEqual("milo_fang", ids[13]);
            Assert.AreEqual("wren_halloran", ids[14]);
            Assert.AreEqual("mo_baptiste", ids[19]);
            HashSet<string> unique = new HashSet<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.IsTrue(unique.Add(ids[i]), "duplicate id " + ids[i]);
                Assert.IsTrue(CharacterSelectFormat.IsValid(ids[i]), "valid " + ids[i]);
                Assert.AreEqual(i, CharacterSelectFormat.RosterIndex(ids[i]), "roster index " + ids[i]);
                Assert.AreEqual(ids[i], CharacterSelectFormat.IdAt(i), "IdAt " + i);
            }
            Assert.AreEqual(20, unique.Count);
            Assert.AreEqual(-1, CharacterSelectFormat.RosterIndex("nobody"));
            Assert.AreEqual(-1, CharacterSelectFormat.RosterIndex(null));
            Assert.AreEqual("", CharacterSelectFormat.IdAt(-1));
            Assert.AreEqual("", CharacterSelectFormat.IdAt(20));
            Assert.IsFalse(CharacterSelectFormat.IsValid("nobody"));
            Assert.IsFalse(CharacterSelectFormat.IsValid(null));
        }

        [Test]
        public void Families_CountsSchemesAndHeaders()
        {
            Assert.AreEqual("O'Kane", CharacterSelectFormat.FamilyName("okane"));
            Assert.AreEqual("Beaumont", CharacterSelectFormat.FamilyName("beaumont"));
            Assert.AreEqual("Halloran", CharacterSelectFormat.FamilyName("halloran"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyName("nobody"));
            Assert.AreEqual("Spirits (Alcohol)", CharacterSelectFormat.FamilyScheme("okane"));
            Assert.AreEqual("Gambling", CharacterSelectFormat.FamilyScheme("beaumont"));
            Assert.AreEqual("Botanicals (Bud)", CharacterSelectFormat.FamilyScheme("halloran"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyScheme(null));
            Assert.AreEqual(7, CharacterSelectFormat.FamilyCount("okane"));
            Assert.AreEqual(7, CharacterSelectFormat.FamilyCount("beaumont"));
            Assert.AreEqual(6, CharacterSelectFormat.FamilyCount("halloran"));
            Assert.AreEqual(0, CharacterSelectFormat.FamilyCount("nobody"));
            Assert.AreEqual(7 + 7 + 6, CharacterSelectFormat.FamilyCount("okane") + CharacterSelectFormat.FamilyCount("beaumont") + CharacterSelectFormat.FamilyCount("halloran"));
            Assert.AreEqual("O'KANE — 7 playable · Spirits (Alcohol)", CharacterSelectFormat.FamilyHeader("okane"));
            Assert.AreEqual("BEAUMONT — 7 playable · Gambling", CharacterSelectFormat.FamilyHeader("beaumont"));
            Assert.AreEqual("HALLORAN — 6 playable · Botanicals (Bud)", CharacterSelectFormat.FamilyHeader("halloran"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyHeader("nobody"));
            Assert.AreEqual("Main scheme: Gambling", CharacterSelectFormat.FamilySchemeLine("beaumont"));
            Assert.AreEqual("", CharacterSelectFormat.FamilySchemeLine("nobody"));
            Assert.AreEqual(0, CharacterSelectFormat.FamilyIndex("okane"));
            Assert.AreEqual(2, CharacterSelectFormat.FamilyIndex("halloran"));
            Assert.AreEqual(-1, CharacterSelectFormat.FamilyIndex("nobody"));
            Assert.AreEqual(0, CharacterSelectFormat.FamilyStartIndex("okane"));
            Assert.AreEqual(7, CharacterSelectFormat.FamilyStartIndex("beaumont"));
            Assert.AreEqual(14, CharacterSelectFormat.FamilyStartIndex("halloran"));
            // roster is grouped by family column: 7 / 7 / 6
            for (int i = 0; i < 20; i++)
            {
                string id = CharacterSelectFormat.IdAt(i);
                string expected = i < 7 ? "okane" : (i < 14 ? "beaumont" : "halloran");
                Assert.AreEqual(expected, CharacterSelectFormat.FamilyOf(id), "family of roster index " + i);
                Assert.AreEqual(expected, CharacterSelectFormat.FamilyOfRosterIndex(i), "FamilyOfRosterIndex " + i);
            }
            Assert.AreEqual("", CharacterSelectFormat.FamilyOf("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyOfRosterIndex(20));
            Assert.AreEqual("mac_tulley", CharacterSelectFormat.FamilyMembers("okane")[0]);
            Assert.AreEqual("hart_winslow", CharacterSelectFormat.FamilyMembers("okane")[6]);
            Assert.AreEqual(7, CharacterSelectFormat.FamilyMembers("beaumont").Length);
            Assert.AreEqual(6, CharacterSelectFormat.FamilyMembers("halloran").Length);
            Assert.AreEqual("mo_baptiste", CharacterSelectFormat.FamilyMembers("halloran")[5]);
            Assert.AreEqual(0, CharacterSelectFormat.FamilyMembers("nobody").Length);
        }

        [Test]
        public void Roster_StartingDistributionMatchesStoryBible()
        {
            // start city counts: Ashford 3, Red Mesa 2, Millport 3, St. Jude 2, Timberline 3, Cedar Crest 3, Caldera 2, New York 2
            Dictionary<string, int> byCity = new Dictionary<string, int>();
            Dictionary<string, int> byTier = new Dictionary<string, int>();
            Dictionary<string, int> byStanding = new Dictionary<string, int>();
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                string city = CharacterSelectFormat.StartCityId(ids[i]);
                byCity[city] = (byCity.ContainsKey(city) ? byCity[city] : 0) + 1;
                string tier = CharacterSelectFormat.Tier(ids[i]).ToString();
                byTier[tier] = (byTier.ContainsKey(tier) ? byTier[tier] : 0) + 1;
                string st = CharacterSelectFormat.StandingId(ids[i]);
                byStanding[st] = (byStanding.ContainsKey(st) ? byStanding[st] : 0) + 1;
            }
            Assert.AreEqual(3, byCity["ashford"]);
            Assert.AreEqual(2, byCity["city_b"]);
            Assert.AreEqual(3, byCity["millport"]);
            Assert.AreEqual(2, byCity["st_jude"]);
            Assert.AreEqual(3, byCity["timberline"]);
            Assert.AreEqual(3, byCity["cedar_crest"]);
            Assert.AreEqual(2, byCity["caldera"]);
            Assert.AreEqual(2, byCity["new_york"]);
            Assert.AreEqual(6, byTier["1"]);
            Assert.AreEqual(2, byTier["2"]);
            Assert.AreEqual(5, byTier["3"]);
            Assert.AreEqual(3, byTier["4"]);
            Assert.AreEqual(2, byTier["5"]);
            Assert.AreEqual(2, byTier["6"]);
            Assert.AreEqual(5, byStanding["bottom10"]);
            Assert.AreEqual(2, byStanding["lower"]);
            Assert.AreEqual(5, byStanding["middle"]);
            Assert.AreEqual(3, byStanding["upper"]);
            Assert.AreEqual(5, byStanding["top10"]);
            // city -> tier is fixed by the story bible
            Assert.AreEqual(1, CharacterSelectFormat.Tier("mac_tulley"));
            Assert.AreEqual(1, CharacterSelectFormat.Tier("bridie_okane"));
            Assert.AreEqual(2, CharacterSelectFormat.Tier("tessa_mae_keenan"));
            Assert.AreEqual(4, CharacterSelectFormat.Tier("roz_kavanagh"));
            Assert.AreEqual(3, CharacterSelectFormat.Tier("desmond_okane"));
            Assert.AreEqual(3, CharacterSelectFormat.Tier("jules_corrigan"));
            Assert.AreEqual(5, CharacterSelectFormat.Tier("hart_winslow"));
            Assert.AreEqual(2, CharacterSelectFormat.Tier("dash_beaumont"));
            Assert.AreEqual(3, CharacterSelectFormat.Tier("simone_beaumont"));
            Assert.AreEqual(4, CharacterSelectFormat.Tier("lorna_bouchard"));
            Assert.AreEqual(1, CharacterSelectFormat.Tier("ezra_colton"));
            Assert.AreEqual(3, CharacterSelectFormat.Tier("nicky_trevino"));
            Assert.AreEqual(5, CharacterSelectFormat.Tier("connie_duchamp"));
            Assert.AreEqual(6, CharacterSelectFormat.Tier("milo_fang"));
            Assert.AreEqual(1, CharacterSelectFormat.Tier("wren_halloran"));
            Assert.AreEqual(1, CharacterSelectFormat.Tier("joe_teller"));
            Assert.AreEqual(4, CharacterSelectFormat.Tier("ines_montoya"));
            Assert.AreEqual(1, CharacterSelectFormat.Tier("sy_mcallister"));
            Assert.AreEqual(3, CharacterSelectFormat.Tier("priya_raman"));
            Assert.AreEqual(6, CharacterSelectFormat.Tier("mo_baptiste"));
        }

        [Test]
        public void Characters_NamesRolesAgesAndSchemes()
        {
            string[] expectedNames =
            {
                "Cormac \"Mac\" Tulley", "Bridie O'Kane", "Tessa Mae Keenan", "Rosalind \"Roz\" Kavanagh", "Desmond \"Dess\" O'Kane",
                "Julian \"Jules\" Corrigan", "Hartley \"Hart\" Winslow", "Dashiell \"Dash\" Beaumont", "Simone Beaumont", "Lorna \"Lucky\" Bouchard",
                "Ezra \"Preacher\" Colton", "Nicolette \"Nicky\" Trevino", "Constance \"Connie\" Duchamp", "Milo Fang", "Wren Halloran",
                "Josiah \"Joe\" Teller", "Ines Montoya", "Silas \"Sy\" McAllister", "Priya Raman", "Moreau \"Mo\" Baptiste"
            };
            string[] expectedRoles =
            {
                "The Still Hand", "The Golden Distiller", "The Strip Bartender", "The Dockman's Daughter", "The Prodigal Grandson",
                "The Campus Wholesaler", "The Old Lion", "The Crown Prince", "The Boat Queen's Daughter", "The River Rat",
                "The Banned Bookmaker", "The Poker Society Fixer", "The Cage Boss", "The Bet-Taker", "The Heir Apparent",
                "The Old Grower", "The Dockside Chemist", "The Bunker Runner", "The Disgraced Professor", "The Pantry Chef"
            };
            int[] expectedAges = { 47, 23, 31, 44, 29, 58, 70, 34, 26, 19, 62, 38, 55, 21, 25, 66, 36, 61, 33, 49 };
            string[] ids = CharacterSelectFormat.AllIds();
            HashSet<string> names = new HashSet<string>();
            HashSet<string> roles = new HashSet<string>();
            HashSet<string> skills = new HashSet<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.AreEqual(expectedNames[i], CharacterSelectFormat.DisplayName(ids[i]), "name " + ids[i]);
                Assert.AreEqual(expectedRoles[i], CharacterSelectFormat.RoleTag(ids[i]), "role " + ids[i]);
                Assert.AreEqual(expectedAges[i], CharacterSelectFormat.Age(ids[i]), "age " + ids[i]);
                Assert.IsTrue(names.Add(CharacterSelectFormat.DisplayName(ids[i])), "unique name " + ids[i]);
                Assert.IsTrue(roles.Add(CharacterSelectFormat.RoleTag(ids[i])), "unique role " + ids[i]);
                Assert.IsTrue(skills.Add(CharacterSelectFormat.Skill(ids[i])), "unique skill " + ids[i]);
            }
            Assert.AreEqual("Spirits (Alcohol)", CharacterSelectFormat.SchemeOf("mac_tulley"));
            Assert.AreEqual("Spirits (Alcohol)", CharacterSelectFormat.SchemeOf("hart_winslow"));
            Assert.AreEqual("Gambling", CharacterSelectFormat.SchemeOf("dash_beaumont"));
            Assert.AreEqual("Gambling", CharacterSelectFormat.SchemeOf("milo_fang"));
            Assert.AreEqual("Botanicals (Bud)", CharacterSelectFormat.SchemeOf("wren_halloran"));
            Assert.AreEqual("Botanicals (Bud)", CharacterSelectFormat.SchemeOf("mo_baptiste"));
            Assert.AreEqual("", CharacterSelectFormat.SchemeOf("nobody"));
            Assert.AreEqual("Still-master (rusty)", CharacterSelectFormat.Skill("mac_tulley"));
            Assert.AreEqual("Chemistry PhD (never poured)", CharacterSelectFormat.Skill("bridie_okane"));
            Assert.AreEqual("Statehouse lawyer", CharacterSelectFormat.Skill("hart_winslow"));
            Assert.AreEqual("Raw card-counting prodigy", CharacterSelectFormat.Skill("lorna_bouchard"));
            Assert.AreEqual("Research biochemist", CharacterSelectFormat.Skill("priya_raman"));
            Assert.AreEqual("", CharacterSelectFormat.DisplayName("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.RoleTag(null));
            Assert.AreEqual(0, CharacterSelectFormat.Age("nobody"));
        }

        [Test]
        public void StartLines_AndTierStars()
        {
            Assert.AreEqual("\u2605", CharacterSelectFormat.Stars(1));
            Assert.AreEqual("\u2605\u2605", CharacterSelectFormat.Stars(2));
            Assert.AreEqual("\u2605\u2605\u2605", CharacterSelectFormat.Stars(3));
            Assert.AreEqual("\u2605\u2605\u2605\u2605", CharacterSelectFormat.Stars(4));
            Assert.AreEqual("\u2605\u2605\u2605\u2605\u2605", CharacterSelectFormat.Stars(5));
            Assert.AreEqual("\u2605\u2605\u2605\u2605\u2605", CharacterSelectFormat.Stars(6));
            Assert.AreEqual("", CharacterSelectFormat.Stars(0));
            Assert.AreEqual("", CharacterSelectFormat.Stars(-2));
            Assert.AreEqual("Start: Ashford · T1 ★", CharacterSelectFormat.StartLine("mac_tulley"));
            Assert.AreEqual("Start: Ashford · T1 ★", CharacterSelectFormat.StartLine("bridie_okane"));
            Assert.AreEqual("Start: Red Mesa · T2 ★★", CharacterSelectFormat.StartLine("tessa_mae_keenan"));
            Assert.AreEqual("Start: Millport · T4 ★★★★", CharacterSelectFormat.StartLine("roz_kavanagh"));
            Assert.AreEqual("Start: St. Jude Parish · T3 ★★★", CharacterSelectFormat.StartLine("desmond_okane"));
            Assert.AreEqual("Start: Cedar Crest · T3 ★★★", CharacterSelectFormat.StartLine("jules_corrigan"));
            Assert.AreEqual("Start: Caldera City · T5 ★★★★★", CharacterSelectFormat.StartLine("hart_winslow"));
            Assert.AreEqual("Start: New York · T6 ★★★★★", CharacterSelectFormat.StartLine("milo_fang"));
            Assert.AreEqual("T1 ★", CharacterSelectFormat.TierLabel("wren_halloran"));
            Assert.AreEqual("T6 ★★★★★", CharacterSelectFormat.TierLabel("mo_baptiste"));
            Assert.AreEqual("", CharacterSelectFormat.TierLabel("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.StartLine("nobody"));
            Assert.AreEqual("Ashford", CharacterSelectFormat.StartCityName("joe_teller"));
            Assert.AreEqual("New York", CharacterSelectFormat.StartCityName("mo_baptiste"));
            Assert.AreEqual("", CharacterSelectFormat.StartCityName("nobody"));
            Assert.AreEqual("city_b", CharacterSelectFormat.StartCityId("dash_beaumont"));
            Assert.AreEqual("", CharacterSelectFormat.StartCityId("nobody"));
            Assert.AreEqual(0, CharacterSelectFormat.Tier("nobody"));
        }

        [Test]
        public void CardLines_AllFieldsForEveryCharacter()
        {
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                Assert.IsTrue(CharacterSelectFormat.ModelKey(id) == "Char_" + id, "model key " + id);
                Assert.IsTrue(CharacterSelectFormat.Bio(id).Length > 40, "bio " + id);
                Assert.IsTrue(CharacterSelectFormat.BoonName(id).Length > 2, "boon name " + id);
                Assert.IsTrue(CharacterSelectFormat.BoonDesc(id).Length > 20, "boon desc " + id);
                Assert.IsTrue(CharacterSelectFormat.BondName(id).Length > 2, "bond name " + id);
                Assert.IsTrue(CharacterSelectFormat.BondCityId(id).Length > 0, "bond city " + id);
                Assert.IsTrue(CharacterSelectFormat.StandingBand(id).Length > 0, "standing band " + id);
                Assert.IsTrue(CharacterSelectFormat.StandingNote(id).Length > 10, "standing note " + id);
                string[] lines = CharacterSelectFormat.CardLines(id, true);
                Assert.AreEqual(8, lines.Length, "card lines " + id);
                Assert.AreEqual("> " + CharacterSelectFormat.DisplayName(id) + " · " + CharacterSelectFormat.RoleTag(id), lines[0]);
                Assert.AreEqual(CharacterSelectFormat.MetaLine(id), lines[1]);
                Assert.AreEqual(CharacterSelectFormat.StartLine(id), lines[2]);
                Assert.AreEqual(CharacterSelectFormat.StandingLine(id), lines[3]);
                Assert.AreEqual(CharacterSelectFormat.SkillLine(id), lines[4]);
                Assert.AreEqual(CharacterSelectFormat.BoonLine(id), lines[5]);
                Assert.AreEqual(CharacterSelectFormat.BondLine(id), lines[6]);
                Assert.AreEqual(CharacterSelectFormat.Bio(id), lines[7]);
            }
            Assert.AreEqual(0, CharacterSelectFormat.CardLines("nobody", true).Length);
        }

        [Test]
        public void Mac_AndBridie_CardCopy()
        {
            Assert.AreEqual("> Cormac \"Mac\" Tulley · The Still Hand", CharacterSelectFormat.TitleLine("mac_tulley", true));
            Assert.AreEqual("Cormac \"Mac\" Tulley · The Still Hand", CharacterSelectFormat.TitleLine("mac_tulley", false));
            Assert.AreEqual("47 · O'Kane · Spirits (Alcohol)", CharacterSelectFormat.MetaLine("mac_tulley"));
            Assert.AreEqual("Standing: Bottom 10% — released last week after seven years, with $12 and a suit that no longer fits.", CharacterSelectFormat.StandingLine("mac_tulley"));
            Assert.AreEqual("Skill: Still-master (rusty)", CharacterSelectFormat.SkillLine("mac_tulley"));
            Assert.AreEqual("Boon — Still Hand: the sweet-spot window on the pour/shake minigame is 15% wider; starts with one bottle of the old O'Kane wash.", CharacterSelectFormat.BoonLine("mac_tulley"));
            Assert.AreEqual("Bond: Bridie O'Kane · Ashford · playable cross-link — she knows the raid that took him", CharacterSelectFormat.BondLine("mac_tulley"));
            Assert.IsTrue(CharacterSelectFormat.BondIsPlayable("mac_tulley"));
            Assert.AreEqual("Role: The Still Hand", CharacterSelectFormat.RoleLine("mac_tulley"));
            Assert.IsTrue(CharacterSelectFormat.Bio("mac_tulley").StartsWith("Grew up two doors from the alley still", System.StringComparison.Ordinal));
            Assert.AreEqual("> Cormac \"Mac\" Tulley · The Still Hand | 47 · O'Kane · Spirits (Alcohol) | Start: Ashford · T1 ★ | Bottom 10%", CharacterSelectFormat.RowLine("mac_tulley", true));
            // Bridie: Top 10%, bond is an NPC (Griff)
            Assert.AreEqual("23 · O'Kane · Spirits (Alcohol)", CharacterSelectFormat.MetaLine("bridie_okane"));
            Assert.AreEqual("Top 10%", CharacterSelectFormat.StandingBand("bridie_okane"));
            Assert.AreEqual("Bond: Griffin \"Griff\" Doyle · Ashford · NPC — the cousin who really runs her still", CharacterSelectFormat.BondLine("bridie_okane"));
            Assert.IsFalse(CharacterSelectFormat.BondIsPlayable("bridie_okane"));
            Assert.IsTrue(CharacterSelectFormat.BoonLine("bridie_okane").StartsWith("Boon — Chemist's Palette: product quality gains +10%", System.StringComparison.Ordinal));
            Assert.IsTrue(CharacterSelectFormat.Bio("bridie_okane").StartsWith("Groomed from twelve", System.StringComparison.Ordinal));
        }

        [Test]
        public void Bonds_FourPlayableCrossLinks()
        {
            string[] ids = CharacterSelectFormat.AllIds();
            int playable = 0;
            for (int i = 0; i < ids.Length; i++) if (CharacterSelectFormat.BondIsPlayable(ids[i])) playable++;
            Assert.AreEqual(4, playable);
            Assert.IsTrue(CharacterSelectFormat.BondIsPlayable("mac_tulley"));
            Assert.IsTrue(CharacterSelectFormat.BondIsPlayable("desmond_okane"));
            Assert.IsTrue(CharacterSelectFormat.BondIsPlayable("dash_beaumont"));
            Assert.IsTrue(CharacterSelectFormat.BondIsPlayable("simone_beaumont"));
            Assert.IsFalse(CharacterSelectFormat.BondIsPlayable("hart_winslow"));
            Assert.IsFalse(CharacterSelectFormat.BondIsPlayable("nobody"));
            Assert.AreEqual("Bond: Simone Beaumont · St. Jude Parish · playable cross-link — the heiress who reads ledgers", CharacterSelectFormat.BondLine("desmond_okane"));
            Assert.AreEqual("Bond: Connie Duchamp · Caldera City · playable cross-link — the cage boss who reads his numbers", CharacterSelectFormat.BondLine("dash_beaumont"));
            Assert.AreEqual("Bond: Desmond O'Kane · St. Jude Parish · playable cross-link — the seminarian who knows the Parish", CharacterSelectFormat.BondLine("simone_beaumont"));
            Assert.AreEqual("Bond: Lavinia Cross · Caldera City · NPC — the court reporter who typed his trial", CharacterSelectFormat.BondLine("hart_winslow"));
            Assert.AreEqual("Bond: Romy Fang · New York · NPC — his sister, the laundry", CharacterSelectFormat.BondLine("milo_fang"));
            Assert.AreEqual("Bond: Imelda \"Mel\" Osei · New York · NPC — the garden lawyer", CharacterSelectFormat.BondLine("mo_baptiste"));
        }

        [Test]
        public void ModelKeys_AndTheoTokens()
        {
            string[] ids = CharacterSelectFormat.AllIds();
            HashSet<string> keys = new HashSet<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                string key = CharacterSelectFormat.ModelKey(ids[i]);
                Assert.AreEqual("Char_" + ids[i], key);
                Assert.IsTrue(keys.Add(key), "unique model key " + key);
            }
            Assert.AreEqual(20, keys.Count);
            Assert.AreEqual("Char_hart_winslow", CharacterSelectFormat.ModelKey("hart_winslow"));
            Assert.AreEqual("Char_mac_tulley", CharacterSelectFormat.ModelKey("  mac_tulley  "));
            Assert.AreEqual("", CharacterSelectFormat.ModelKey(""));
            Assert.AreEqual("", CharacterSelectFormat.ModelKey(null));
            // names contain no whitespace that would break the Resources path
            for (int i = 0; i < ids.Length; i++) Assert.IsTrue(ids[i].IndexOf(' ') < 0, "id has no whitespace: " + ids[i]);
        }

        [Test]
        public void StandingTones_AndFamilyTones()
        {
            Assert.AreEqual(WarTone.Muted, CharacterSelectFormat.StandingTone("bottom10"));
            Assert.AreEqual(WarTone.Muted, CharacterSelectFormat.StandingTone("lower"));
            Assert.AreEqual(WarTone.Cream, CharacterSelectFormat.StandingTone("middle"));
            Assert.AreEqual(WarTone.Amber, CharacterSelectFormat.StandingTone("upper"));
            Assert.AreEqual(WarTone.Green, CharacterSelectFormat.StandingTone("top10"));
            Assert.AreEqual(WarTone.Neutral, CharacterSelectFormat.StandingTone("nobody"));
            Assert.AreEqual(WarTone.Neutral, CharacterSelectFormat.StandingTone(null));
            Assert.AreEqual(WarTone.Muted, CharacterSelectFormat.StandingToneOf("mac_tulley"));
            Assert.AreEqual(WarTone.Green, CharacterSelectFormat.StandingToneOf("bridie_okane"));
            Assert.AreEqual(WarTone.Green, CharacterSelectFormat.StandingToneOf("hart_winslow"));
            Assert.AreEqual(WarTone.Amber, CharacterSelectFormat.StandingToneOf("connie_duchamp"));
            Assert.AreEqual(WarTone.Muted, CharacterSelectFormat.StandingToneOf("joe_teller"));
            Assert.AreEqual(WarTone.Neutral, CharacterSelectFormat.StandingToneOf("nobody"));
            Assert.AreEqual(WarTone.Amber, CharacterSelectFormat.FamilyTone("okane"));
            Assert.AreEqual(WarTone.Green, CharacterSelectFormat.FamilyTone("beaumont"));
            Assert.AreEqual(WarTone.Cream, CharacterSelectFormat.FamilyTone("halloran"));
            Assert.AreEqual(WarTone.Neutral, CharacterSelectFormat.FamilyTone("nobody"));
            // never colour-only: every band has its word too
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++) Assert.IsTrue(CharacterSelectFormat.StandingBand(ids[i]).Length > 2, "standing word " + ids[i]);
        }

        [Test]
        public void Selection_HintsAndConfirmLabel()
        {
            Assert.AreEqual("[Enter] Start as Cormac \"Mac\" Tulley · [Esc] Back", CharacterSelectFormat.Hint("mac_tulley"));
            Assert.AreEqual("[Enter] Start as Hartley \"Hart\" Winslow · [Esc] Back", CharacterSelectFormat.Hint("hart_winslow"));
            Assert.AreEqual("[Enter] Start · [Esc] Back", CharacterSelectFormat.Hint(""));
            Assert.AreEqual("[Enter] Start · [Esc] Back", CharacterSelectFormat.Hint("nobody"));
            Assert.AreEqual("[Enter] Start · [Esc] Back", CharacterSelectFormat.Hint((string)null));
            Assert.AreEqual("Start as Priya Raman", CharacterSelectFormat.ConfirmLabel("priya_raman"));
            Assert.AreEqual("Start as Moreau \"Mo\" Baptiste", CharacterSelectFormat.ConfirmLabel("mo_baptiste"));
            Assert.AreEqual("", CharacterSelectFormat.ConfirmLabel("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.ConfirmLabel((string)null));
            Assert.AreEqual("> ", CharacterSelectFormat.SelectionMarker(true));
            Assert.AreEqual("", CharacterSelectFormat.SelectionMarker(false));
        }

        [Test]
        public void Navigation_WrapClampStepAndFamilyColumn()
        {
            Assert.AreEqual(0, CharacterSelectFormat.WrapIndex(0, 20));
            Assert.AreEqual(19, CharacterSelectFormat.WrapIndex(-1, 20));
            Assert.AreEqual(0, CharacterSelectFormat.WrapIndex(20, 20));
            Assert.AreEqual(0, CharacterSelectFormat.WrapIndex(-20, 20));
            Assert.AreEqual(19, CharacterSelectFormat.WrapIndex(-21, 20));
            Assert.AreEqual(0, CharacterSelectFormat.WrapIndex(5, 0));
            Assert.AreEqual(19, CharacterSelectFormat.StepIndex(0, -1, 20));
            Assert.AreEqual(0, CharacterSelectFormat.StepIndex(19, 1, 20));
            Assert.AreEqual(3, CharacterSelectFormat.StepIndex(1, 2, 7));
            Assert.AreEqual(0, CharacterSelectFormat.StepIndex(1, 2, 0));
            Assert.AreEqual(-1, CharacterSelectFormat.ClampIndex(3, 0));
            Assert.AreEqual(0, CharacterSelectFormat.ClampIndex(-5, 20));
            Assert.AreEqual(19, CharacterSelectFormat.ClampIndex(99, 20));
            Assert.AreEqual(4, CharacterSelectFormat.ClampIndex(4, 20));
            // Tab / 1-3 family jump keeps the slot where possible (O'Kane 7, Beaumont 7, Halloran 6)
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("dash_beaumont"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("mac_tulley"), 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("mac_tulley"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("dash_beaumont"), -1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("wren_halloran"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("dash_beaumont"), 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("bridie_okane"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("simone_beaumont"), -1));
            // O'Kane slot 6 (Hart) -> Beaumont has 7 -> slot 6 is Milo; -> Halloran has 6 -> slot clamps to 5 (Mo)
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("milo_fang"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("hart_winslow"), 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("mo_baptiste"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("milo_fang"), 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("jules_corrigan"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("mo_baptiste"), 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("wren_halloran"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("mac_tulley"), -1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("dash_beaumont"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("wren_halloran"), -1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("connie_duchamp"), CharacterSelectFormat.StepFamily(CharacterSelectFormat.RosterIndex("mo_baptiste"), -1));
            // out-of-range indices clamp to the first/last roster slot, then switch column in that slot
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("dash_beaumont"), CharacterSelectFormat.StepFamily(-5, 1));
            Assert.AreEqual(CharacterSelectFormat.RosterIndex("jules_corrigan"), CharacterSelectFormat.StepFamily(99, 1));
        }

        [Test]
        public void Cards_ResolveRowTextAndDetailOverlay()
        {
            // table -> card
            CharacterSelectFormat.CharacterCard mac = CharacterSelectFormat.CardOf("mac_tulley");
            Assert.IsTrue(mac.valid);
            Assert.AreEqual("mac_tulley", mac.id);
            Assert.AreEqual("Cormac \"Mac\" Tulley", mac.name);
            Assert.AreEqual("The Still Hand", mac.roleTag);
            Assert.AreEqual(47, mac.age);
            Assert.AreEqual("O'Kane", mac.familyName);
            Assert.AreEqual("Spirits (Alcohol)", mac.scheme);
            Assert.AreEqual("Ashford", mac.cityName);
            Assert.AreEqual(1, mac.tier);
            Assert.AreEqual("Bottom 10%", mac.standingBand);
            Assert.AreEqual("Still-master (rusty)", mac.skill);
            Assert.AreEqual("Still Hand", mac.boonName);
            Assert.AreEqual("Bridie O'Kane", mac.bondName);
            Assert.AreEqual("Ashford", mac.bondCityName);
            Assert.IsTrue(mac.bondPlayable);
            Assert.IsFalse(CharacterSelectFormat.CardOf("nobody").valid);
            // row text: 4 lines, marker on the selected row
            string row = CharacterSelectFormat.CardRowText("mac_tulley", true);
            string[] rowLines = row.Split('\n');
            Assert.AreEqual(4, rowLines.Length);
            Assert.AreEqual("> Cormac \"Mac\" Tulley · The Still Hand", rowLines[0]);
            Assert.AreEqual("47 · O'Kane · Spirits (Alcohol) · Start: Ashford · T1 ★ · Bottom 10%", rowLines[1]);
            Assert.IsTrue(rowLines[2].StartsWith("Boon — Still Hand:", System.StringComparison.Ordinal));
            Assert.AreEqual(CharacterSelectFormat.Bio("mac_tulley"), rowLines[3]);
            Assert.IsFalse(CharacterSelectFormat.CardRowText("mac_tulley", false).StartsWith(">", System.StringComparison.Ordinal));
            Assert.AreEqual("", CharacterSelectFormat.CardRowText("nobody", true));
            // detail text: the 8 card lines, never the selection marker
            string detail = CharacterSelectFormat.DetailText("mac_tulley");
            Assert.AreEqual(8, detail.Split('\n').Length);
            Assert.IsTrue(detail.StartsWith("Cormac \"Mac\" Tulley · The Still Hand\n47 · O'Kane · Spirits (Alcohol)\nStart: Ashford · T1 ★\nStanding: Bottom 10% — ", System.StringComparison.Ordinal));
            Assert.IsTrue(detail.IndexOf("Bond: Bridie O'Kane · Ashford · playable cross-link — ", System.StringComparison.Ordinal) >= 0);
            Assert.AreEqual("", CharacterSelectFormat.DetailText("nobody"));
            // Core overlay: non-empty Core values win, empty/zero Core values fall back to the table
            CharacterSelectFormat.CharacterCard over = CharacterSelectFormat.Resolve("mac_tulley", "Core Name", "", 0, "", "", "", 0,
                "Lower", "core standing line", "", "", "core boon text", "", "", false, "", "core bio");
            Assert.IsTrue(over.valid);
            Assert.AreEqual("Core Name", over.name);
            Assert.AreEqual("The Still Hand", over.roleTag);
            Assert.AreEqual(47, over.age);
            Assert.AreEqual("O'Kane", over.familyName);
            Assert.AreEqual("Spirits (Alcohol)", over.scheme);
            Assert.AreEqual("Ashford", over.cityName);
            Assert.AreEqual(1, over.tier);
            Assert.AreEqual("Lower", over.standingBand);
            Assert.AreEqual("lower", over.standingId);
            Assert.AreEqual("core standing line", over.standingLine);
            Assert.AreEqual("Still-master (rusty)", over.skill);
            Assert.AreEqual("Still Hand", over.boonName);
            Assert.AreEqual("core boon text", over.boonDesc);
            Assert.AreEqual("Bridie O'Kane", over.bondName);
            Assert.AreEqual(true, over.bondPlayable);
            Assert.AreEqual("core bio", over.bio);
            Assert.AreEqual("Start as Core Name", CharacterSelectFormat.ConfirmLabel(over));
            Assert.AreEqual("[Enter] Start as Core Name · [Esc] Back", CharacterSelectFormat.Hint(over));
            Assert.AreEqual(WarTone.Muted, CharacterSelectFormat.StandingToneOf(over));
            // an id outside the table can still be shown from Core data alone
            CharacterSelectFormat.CharacterCard unknown = CharacterSelectFormat.Resolve("core_only", "Core Only", "The Cipher", 30, "Beaumont", "Gambling", "Red Mesa", 2,
                "Middle", "line", "skill", "Boon", "desc", "Bond", "Red Mesa", false, "note", "bio");
            Assert.IsTrue(unknown.valid);
            Assert.AreEqual("Core Only", unknown.name);
            Assert.AreEqual(2, unknown.tier);
            Assert.AreEqual(8, CharacterSelectFormat.CardLines(unknown, true).Length);
            Assert.AreEqual("> Core Only · The Cipher", CharacterSelectFormat.CardLines(unknown, true)[0]);
            Assert.AreEqual(WarTone.Cream, CharacterSelectFormat.StandingToneOf(unknown));
            CharacterSelectFormat.CharacterCard empty = CharacterSelectFormat.Resolve("", "", "", 0, "", "", "", 0, "", "", "", "", "", "", "", false, "", "");
            Assert.IsFalse(empty.valid);
            Assert.AreEqual(0, CharacterSelectFormat.CardLines(empty, true).Length);
            Assert.AreEqual("", CharacterSelectFormat.CardRowText(empty, true));
            Assert.AreEqual("", CharacterSelectFormat.DetailText(empty));
            Assert.AreEqual("", CharacterSelectFormat.ConfirmLabel(empty));
            Assert.AreEqual("[Enter] Start · [Esc] Back", CharacterSelectFormat.Hint(empty));
            Assert.AreEqual(WarTone.Neutral, CharacterSelectFormat.StandingToneOf((CharacterSelectFormat.CharacterCard)null));
            // explicit-count family header
            Assert.AreEqual("O'KANE — 5 playable · Spirits (Alcohol)", CharacterSelectFormat.FamilyHeader("okane", 5));
            Assert.AreEqual("HALLORAN — 0 playable · Botanicals (Bud)", CharacterSelectFormat.FamilyHeader("halloran", 0));
            Assert.AreEqual("", CharacterSelectFormat.FamilyHeader("nobody", 3));
        }

        [Test]
        public void CompactCardAndDetailStripHelpers()
        {
            CharacterSelectFormat.CharacterCard mac = CharacterSelectFormat.CardOf("mac_tulley");
            // family header pieces + counter chip
            Assert.AreEqual("O'KANE", CharacterSelectFormat.FamilyUpper("okane"));
            Assert.AreEqual("BEAUMONT", CharacterSelectFormat.FamilyUpper("beaumont"));
            Assert.AreEqual("HALLORAN", CharacterSelectFormat.FamilyUpper("halloran"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyUpper("nobody"));
            Assert.AreEqual("7 playable · Spirits (Alcohol)", CharacterSelectFormat.FamilyCountLine("okane", 7));
            Assert.AreEqual("0 playable · Gambling", CharacterSelectFormat.FamilyCountLine("beaumont", 0));
            Assert.AreEqual("6 playable · Botanicals (Bud)", CharacterSelectFormat.FamilyCountLine("halloran", 6));
            Assert.AreEqual("", CharacterSelectFormat.FamilyCountLine("nobody", 4));
            Assert.AreEqual("20 playable · 3 houses", CharacterSelectFormat.CounterLine(20, 3));
            Assert.AreEqual("1 playable · 1 house", CharacterSelectFormat.CounterLine(1, 1));
            Assert.AreEqual("0 playable", CharacterSelectFormat.CounterLine(0, 0));
            Assert.AreEqual("0 playable · 1 house", CharacterSelectFormat.CounterLine(-3, 1), "negative counts clamp");
            // card line 1: name — role, no selection marker, clipped to HeadlineMaxChars with an ellipsis
            Assert.AreEqual("Cormac \"Mac\" Tulley — The Still Hand", CharacterSelectFormat.CardHeadline(mac));
            Assert.AreEqual("Cormac \"Mac\" Tulley — The Still Hand", CharacterSelectFormat.CardHeadline("mac_tulley"));
            string longest = CharacterSelectFormat.CardHeadline("nicky_trevino");
            Assert.AreEqual(CharacterSelectFormat.HeadlineMaxChars, longest.Length, "51-char headline clipped to 44: " + longest);
            Assert.IsTrue(longest.EndsWith("\u2026", System.StringComparison.Ordinal), longest);
            Assert.IsFalse(longest.StartsWith(">", System.StringComparison.Ordinal), "compact card has no > marker");
            Assert.AreEqual("", CharacterSelectFormat.CardHeadline("nobody"));
            // card line 2: age · scheme · start city · tier stars
            Assert.AreEqual("47 · Spirits (Alcohol) · Ashford · T1 ★", CharacterSelectFormat.CardSubline(mac));
            Assert.AreEqual("34 · Gambling · " + CharacterSelectFormat.StartCityName("dash_beaumont") + " · T2 ★★", CharacterSelectFormat.CardSubline("dash_beaumont"));
            Assert.AreEqual("", CharacterSelectFormat.CardSubline("nobody"));
            Assert.AreEqual("Cormac \"Mac\" Tulley — The Still Hand\n47 · Spirits (Alcohol) · Ashford · T1 ★", CharacterSelectFormat.CardCompactText(mac));
            Assert.AreEqual(CharacterSelectFormat.CardCompactText(mac), CharacterSelectFormat.CardCompactText("mac_tulley"));
            Assert.AreEqual(2, CharacterSelectFormat.CardCompactText(mac).Split('\n').Length, "compact card is exactly two lines (no bio/boon/skill)");
            Assert.IsFalse(CharacterSelectFormat.CardCompactText(mac).Contains(CharacterSelectFormat.Bio("mac_tulley")), "no bio in the compact card");
            Assert.AreEqual("", CharacterSelectFormat.CardCompactText("nobody"));
            // medallion initials: first + last word, nicknames skipped
            Assert.AreEqual("CT", CharacterSelectFormat.DetailInitials(mac));
            Assert.AreEqual("BO", CharacterSelectFormat.DetailInitials("bridie_okane"));
            Assert.AreEqual("DO", CharacterSelectFormat.DetailInitials("desmond_okane"));
            Assert.AreEqual("MB", CharacterSelectFormat.DetailInitials("mo_baptiste"));
            Assert.AreEqual("", CharacterSelectFormat.DetailInitials("nobody"));
            CharacterSelectFormat.CharacterCard one = CharacterSelectFormat.Resolve("solo", "Cher", "", 0, "", "", "", 0, "", "", "", "", "", "", "", false, "", "");
            Assert.AreEqual("CH", CharacterSelectFormat.DetailInitials(one), "one-word name -> first two letters");
            // detail strip lines
            Assert.AreEqual("Family: O'Kane · Standing: Bottom 10%", CharacterSelectFormat.DetailFamilyStanding(mac));
            Assert.AreEqual("Bond: Bridie O'Kane · Ashford · playable cross-link", CharacterSelectFormat.DetailBondLine(mac));
            Assert.AreEqual("Bond: Griffin \"Griff\" Doyle · Ashford · NPC", CharacterSelectFormat.DetailBondLine("bridie_okane"));
            Assert.AreEqual("Bio: " + CharacterSelectFormat.Bio("mac_tulley"), CharacterSelectFormat.DetailBioLine(mac));
            Assert.AreEqual("", CharacterSelectFormat.DetailFamilyStanding("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.DetailBondLine("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.DetailBioLine("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.DetailInitials((CharacterSelectFormat.CharacterCard)null));
        }

        [Test]
        public void NullAndBogusInputsAreSafe()
        {
            Assert.AreEqual("", CharacterSelectFormat.TitleLine((string)null, true));
            Assert.AreEqual("", CharacterSelectFormat.MetaLine("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.StandingLine((string)null));
            Assert.AreEqual("", CharacterSelectFormat.SkillLine("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.BoonLine((string)null));
            Assert.AreEqual("", CharacterSelectFormat.BondLine("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.RoleLine((string)null));
            Assert.AreEqual("", CharacterSelectFormat.RowLine("nobody", true));
            Assert.AreEqual("", CharacterSelectFormat.Bio("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.BondCityId("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.StandingBand("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.StandingNote("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.BoonName("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.BoonDesc("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.BondName("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.Skill(null));
        }

        [Test]
        public void LineupCopy_FamilyCardsTabsAndDossierLabels()
        {
            // constants
            Assert.AreEqual("START CITY", CharacterSelectFormat.StartCityKicker);
            Assert.AreEqual("drag \u21bb rotate", CharacterSelectFormat.RotateHint);
            Assert.AreEqual("\u25c0 BACK [Esc]", CharacterSelectFormat.BackButtonLabel);
            Assert.AreEqual("\u25b6 ", CharacterSelectFormat.CtaPrefix);
            Assert.AreEqual("\u25b6", CharacterSelectFormat.SelectedMarker);
            Assert.AreEqual("SKILL", CharacterSelectFormat.DossierLabels.Skill);
            Assert.AreEqual("BOON", CharacterSelectFormat.DossierLabels.Boon);
            Assert.AreEqual("BOND", CharacterSelectFormat.DossierLabels.Bond);
            Assert.AreEqual("BIO", CharacterSelectFormat.DossierLabels.Bio);
            Assert.AreEqual("STANDING", CharacterSelectFormat.DossierLabels.Standing);
            Assert.AreEqual("START CITY", CharacterSelectFormat.DossierLabels.StartCity);
            Assert.AreEqual("FAMILY", CharacterSelectFormat.DossierLabels.Family);
            // family mottos: one per family, unique, non-empty; unknown -> ""
            string[] ids = CharacterSelectFormat.FamilyIds;
            HashSet<string> mottos = new HashSet<string>();
            for (int i = 0; i < ids.Length; i++)
            {
                string m = CharacterSelectFormat.FamilyMotto(ids[i]);
                Assert.IsTrue(m.Length > 10, "motto " + ids[i]);
                Assert.IsTrue(mottos.Add(m), "unique motto " + ids[i]);
                Assert.AreEqual(m, CharacterSelectFormat.FamilyMotto("  " + ids[i].ToUpperInvariant() + " "), "motto is case/space tolerant " + ids[i]);
            }
            Assert.AreEqual("", CharacterSelectFormat.FamilyMotto("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.FamilyMotto(null));
            // crest tab sub-lines: "7 · Spirits (Alcohol)" / "7 · Gambling" / "6 · Botanicals (Bud)"
            Assert.AreEqual("7 \u00b7 Spirits (Alcohol)", CharacterSelectFormat.FamilyTabLine("okane", 7));
            Assert.AreEqual("7 \u00b7 Gambling", CharacterSelectFormat.FamilyTabLine("beaumont", 7));
            Assert.AreEqual("6 \u00b7 Botanicals (Bud)", CharacterSelectFormat.FamilyTabLine("halloran", 6));
            Assert.AreEqual("0 \u00b7 Gambling", CharacterSelectFormat.FamilyTabLine("beaumont", -3), "negative count clamps");
            Assert.AreEqual("", CharacterSelectFormat.FamilyTabLine("nobody", 4));
            Assert.AreEqual("", CharacterSelectFormat.FamilyTabLine(null, 4));
            // family card scheme caption from the existing scheme copy
            Assert.AreEqual("Spirits \u2014 Alcohol", CharacterSelectFormat.FamilySchemeCaption("okane"));
            Assert.AreEqual("Gambling", CharacterSelectFormat.FamilySchemeCaption("beaumont"));
            Assert.AreEqual("Botanicals \u2014 Bud", CharacterSelectFormat.FamilySchemeCaption("halloran"));
            Assert.AreEqual("", CharacterSelectFormat.FamilySchemeCaption("nobody"));
            Assert.AreEqual("", CharacterSelectFormat.FamilySchemeCaption(null));
            // counter chip
            Assert.AreEqual("20/20", CharacterSelectFormat.CounterChip(20, 20));
            Assert.AreEqual("0/20", CharacterSelectFormat.CounterChip(0, 20));
            Assert.AreEqual("0/0", CharacterSelectFormat.CounterChip(-4, -1), "negative counts clamp");
            Assert.AreEqual("7/20", CharacterSelectFormat.CounterChip(7, 20));
        }

        [Test]
        public void StandingPips_CtaAndStartCityLine()
        {
            // standing band word -> pips
            Assert.AreEqual(1, CharacterSelectFormat.StandingPipCount("Bottom 10%"));
            Assert.AreEqual(2, CharacterSelectFormat.StandingPipCount("Lower"));
            Assert.AreEqual(3, CharacterSelectFormat.StandingPipCount("Middle"));
            Assert.AreEqual(4, CharacterSelectFormat.StandingPipCount("Upper"));
            Assert.AreEqual(5, CharacterSelectFormat.StandingPipCount("Top 10%"));
            // band id -> same pips
            Assert.AreEqual(1, CharacterSelectFormat.StandingPipCount("bottom10"));
            Assert.AreEqual(2, CharacterSelectFormat.StandingPipCount("lower"));
            Assert.AreEqual(3, CharacterSelectFormat.StandingPipCount("middle"));
            Assert.AreEqual(4, CharacterSelectFormat.StandingPipCount("upper"));
            Assert.AreEqual(5, CharacterSelectFormat.StandingPipCount("top10"));
            Assert.AreEqual(3, CharacterSelectFormat.StandingPipCount("  MIDDLE "), "case/space tolerant");
            Assert.AreEqual(0, CharacterSelectFormat.StandingPipCount("nobody"));
            Assert.AreEqual(0, CharacterSelectFormat.StandingPipCount(""));
            Assert.AreEqual(0, CharacterSelectFormat.StandingPipCount(null));
            // every character has 1..5 pips
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                int byBand = CharacterSelectFormat.StandingPipCount(CharacterSelectFormat.StandingBand(ids[i]));
                int byId = CharacterSelectFormat.StandingPipCount(CharacterSelectFormat.StandingId(ids[i]));
                Assert.IsTrue(byBand >= 1 && byBand <= 5, "pips 1..5 for " + ids[i]);
                Assert.AreEqual(byBand, byId, "band and id agree for " + ids[i]);
            }
            // pip glyph string: always 5 glyphs, filled then empty; "" for <= 0
            Assert.AreEqual("", CharacterSelectFormat.StandingPipText(0));
            Assert.AreEqual("", CharacterSelectFormat.StandingPipText(-2));
            Assert.AreEqual("\u25ae\u25af\u25af\u25af\u25af", CharacterSelectFormat.StandingPipText(1));
            Assert.AreEqual("\u25ae\u25ae\u25ae\u25af\u25af", CharacterSelectFormat.StandingPipText(3));
            Assert.AreEqual("\u25ae\u25ae\u25ae\u25ae\u25ae", CharacterSelectFormat.StandingPipText(5));
            Assert.AreEqual("\u25ae\u25ae\u25ae\u25ae\u25ae", CharacterSelectFormat.StandingPipText(9), "clamps to 5");
            Assert.AreEqual(5, CharacterSelectFormat.StandingPipText(4).Length);
            // CTA label: "START AS " + upper-cased name
            Assert.AreEqual("START AS DARLENE", CharacterSelectFormat.CtaLabel("Darlene"));
            Assert.AreEqual("START AS CORMAC \"MAC\" TULLEY", CharacterSelectFormat.CtaLabel("Cormac \"Mac\" Tulley"));
            Assert.AreEqual("START AS PRIYA RAMAN", CharacterSelectFormat.CtaLabel("  Priya Raman  "));
            Assert.AreEqual("", CharacterSelectFormat.CtaLabel(""));
            Assert.AreEqual("", CharacterSelectFormat.CtaLabel("   "));
            Assert.AreEqual("", CharacterSelectFormat.CtaLabel(null));
            Assert.AreEqual("\u25b6 START AS WREN HALLORAN", CharacterSelectFormat.CtaButtonLabel("Wren Halloran"));
            Assert.AreEqual("", CharacterSelectFormat.CtaButtonLabel(""));
            Assert.AreEqual("", CharacterSelectFormat.CtaButtonLabel(null));
            // start-city card line + tier stars
            CharacterSelectFormat.CharacterCard mac = CharacterSelectFormat.CardOf("mac_tulley");
            Assert.AreEqual("ASHFORD \u00b7 TIER 1", CharacterSelectFormat.StartCityCardLine(mac));
            Assert.AreEqual("CALDERA CITY \u00b7 TIER 5", CharacterSelectFormat.StartCityCardLine(CharacterSelectFormat.CardOf("hart_winslow")));
            Assert.AreEqual("NEW YORK \u00b7 TIER 6", CharacterSelectFormat.StartCityCardLine(CharacterSelectFormat.CardOf("mo_baptiste")));
            Assert.AreEqual("T1 \u2605", CharacterSelectFormat.StartCityTierStars(mac));
            Assert.AreEqual("T6 \u2605\u2605\u2605\u2605\u2605", CharacterSelectFormat.StartCityTierStars(CharacterSelectFormat.CardOf("milo_fang")));
            Assert.AreEqual("", CharacterSelectFormat.StartCityCardLine((CharacterSelectFormat.CharacterCard)null));
            Assert.AreEqual("", CharacterSelectFormat.StartCityTierStars((CharacterSelectFormat.CharacterCard)null));
            CharacterSelectFormat.CharacterCard empty = CharacterSelectFormat.Resolve("empty_card", "", "", 0, "", "", "", 0, "", "", "", "", "", "", "", false, "", "");
            Assert.AreEqual("", CharacterSelectFormat.StartCityCardLine(empty));
            Assert.AreEqual("", CharacterSelectFormat.StartCityTierStars(empty));
        }

        [Test]
        public void StartCityCell_AndDossierValues()
        {
            // deterministic 3x3 cell: always 0..8, stable across calls, differs across cities
            HashSet<int> cells = new HashSet<int>();
            string[] ids = CharacterSelectFormat.AllIds();
            for (int i = 0; i < ids.Length; i++)
            {
                CharacterSelectFormat.CharacterCard card = CharacterSelectFormat.CardOf(ids[i]);
                int cell = CharacterSelectFormat.StartCityCell(card.cityName, card.tier);
                Assert.IsTrue(cell >= 0 && cell <= 8, "cell range " + ids[i]);
                Assert.AreEqual(cell, CharacterSelectFormat.StartCityCell(card.cityName, card.tier), "cell deterministic " + ids[i]);
                cells.Add(cell);
            }
            Assert.IsTrue(cells.Count >= 4, "the 3x3 grid highlights more than one cell across the roster: " + cells.Count);
            Assert.AreEqual(0, CharacterSelectFormat.StartCityCell("", 0));
            Assert.AreEqual(0, CharacterSelectFormat.StartCityCell(null, -2));
            Assert.AreEqual(0, CharacterSelectFormat.StartCityCell(null, 0));
            Assert.AreEqual(CharacterSelectFormat.StartCityCell("ashford", 1), CharacterSelectFormat.StartCityCell("  ASHFORD ", 1), "same cell regardless of case/space");
            Assert.IsTrue(CharacterSelectFormat.StartCityCell("ashford", 2) >= 0 && CharacterSelectFormat.StartCityCell("ashford", 2) <= 8);
            // dossier values for the story-bible card
            CharacterSelectFormat.CharacterCard mac = CharacterSelectFormat.CardOf("mac_tulley");
            Assert.AreEqual("Still-master (rusty)", CharacterSelectFormat.DossierSkill(mac));
            Assert.AreEqual("Still Hand \u2014 the sweet-spot window on the pour/shake minigame is 15% wider; starts with one bottle of the old O'Kane wash.", CharacterSelectFormat.DossierBoon(mac));
            Assert.AreEqual("Bridie O'Kane \u00b7 Ashford \u00b7 playable cross-link", CharacterSelectFormat.DossierBond(mac));
            Assert.AreEqual("Bottom 10% \u2014 released last week after seven years, with $12 and a suit that no longer fits.", CharacterSelectFormat.DossierStanding(mac));
            Assert.AreEqual(CharacterSelectFormat.Bio("mac_tulley"), CharacterSelectFormat.DossierBio(mac));
            CharacterSelectFormat.CharacterCard bridie = CharacterSelectFormat.CardOf("bridie_okane");
            Assert.AreEqual("Griffin \"Griff\" Doyle \u00b7 Ashford \u00b7 NPC", CharacterSelectFormat.DossierBond(bridie));
            Assert.AreEqual("Chemistry PhD (never poured)", CharacterSelectFormat.DossierSkill(bridie));
            Assert.IsTrue(CharacterSelectFormat.DossierBoon(bridie).StartsWith("Chemist's Palette \u2014 product quality gains +10%", System.StringComparison.Ordinal));
            Assert.IsTrue(CharacterSelectFormat.DossierStanding(bridie).StartsWith("Top 10% \u2014 Siobhan's youngest granddaughter", System.StringComparison.Ordinal));
            // every character: dossier rows are non-empty and the standing word always leads
            for (int i = 0; i < ids.Length; i++)
            {
                CharacterSelectFormat.CharacterCard card = CharacterSelectFormat.CardOf(ids[i]);
                Assert.IsTrue(CharacterSelectFormat.DossierSkill(card).Length > 0, "dossier skill " + ids[i]);
                Assert.IsTrue(CharacterSelectFormat.DossierBoon(card).Length > 20, "dossier boon " + ids[i]);
                Assert.IsTrue(CharacterSelectFormat.DossierBond(card).Length > 10, "dossier bond " + ids[i]);
                Assert.IsTrue(CharacterSelectFormat.DossierStanding(card).StartsWith(card.standingBand, System.StringComparison.Ordinal), "dossier standing word first " + ids[i]);
                Assert.IsTrue(CharacterSelectFormat.DossierBio(card).Length > 40, "dossier bio " + ids[i]);
            }
            // null cards are safe
            Assert.AreEqual("", CharacterSelectFormat.DossierSkill(null));
            Assert.AreEqual("", CharacterSelectFormat.DossierBoon(null));
            Assert.AreEqual("", CharacterSelectFormat.DossierBond(null));
            Assert.AreEqual("", CharacterSelectFormat.DossierStanding(null));
            Assert.AreEqual("", CharacterSelectFormat.DossierBio(null));
            // empty strings / partial fields
            CharacterSelectFormat.CharacterCard partial = CharacterSelectFormat.Resolve("partial", "Pat", "", 0, "", "", "", 0, "", "", "", "", "", "", "", false, "", "");
            Assert.AreEqual("Pat", partial.name);
            Assert.IsFalse(CharacterSelectFormat.DossierBond(partial).Length > 0 && CharacterSelectFormat.DossierBond(partial).Contains("playable"));
            Assert.AreEqual("", CharacterSelectFormat.DossierBond(partial));
        }
    }
}
#endif
