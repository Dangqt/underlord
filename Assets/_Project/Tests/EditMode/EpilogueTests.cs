using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// Phase 3 (schemaVersion 13) — per-character epilogues: 80 authored lines (20 playable
    /// mains x 4 endings, non-empty, ≤ 220 chars, unique), EndingRules.Epilogue /
    /// GameManager.EndingEpilogue lookups and the generic fallback for legacy runs.
    /// </summary>
    [TestFixture]
    public class EpilogueTests
    {
        private static readonly string[] Endings =
        {
            RunOutcomes.EndingUntouchable, RunOutcomes.EndingKingpin, RunOutcomes.EndingFall, RunOutcomes.EndingGhost
        };

        private static readonly string[] Characters =
        {
            "mac_tulley", "bridie_okane", "tessa_mae_keenan", "roz_kavanagh", "desmond_okane", "jules_corrigan", "hart_winslow",
            "dash_beaumont", "simone_beaumont", "lorna_bouchard", "ezra_colton", "nicky_trevino", "connie_duchamp", "milo_fang",
            "wren_halloran", "joe_teller", "ines_montoya", "sy_mcallister", "priya_raman", "mo_baptiste"
        };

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

        [Test]
        public void All20Characters_HaveFourAuthoredEpilogues_Within220Chars_AndAll80AreDistinct()
        {
            Assert.AreEqual(20, CharacterEpilogues.Count);
            HashSet<string> seen = new HashSet<string>();
            int total = 0;
            for (int c = 0; c < Characters.Length; c++)
            {
                for (int e = 0; e < Endings.Length; e++)
                {
                    string line = CharacterEpilogues.Epilogue(Endings[e], Characters[c]);
                    Assert.IsFalse(string.IsNullOrEmpty(line), Characters[c] + " x " + Endings[e] + " is empty");
                    Assert.IsTrue(line.Length <= 220, Characters[c] + " x " + Endings[e] + " is " + line.Length + " chars: " + line);
                    Assert.AreNotEqual(CharacterEpilogues.Generic(Endings[e]), line, Characters[c] + " x " + Endings[e] + " must be a per-character line");
                    Assert.IsTrue(CharacterEpilogues.Has(Endings[e], Characters[c]));
                    Assert.IsTrue(seen.Add(line), "duplicate epilogue line: " + line);
                    total++;
                }
            }
            Assert.AreEqual(80, total);
        }

        [Test]
        public void Epilogue_FallsBackToTheGenericLine_ForUnknownCharacters_LegacyRuns_AndUnknownEndings()
        {
            for (int e = 0; e < Endings.Length; e++)
            {
                Assert.AreEqual(CharacterEpilogues.Generic(Endings[e]), CharacterEpilogues.Epilogue(Endings[e], ""), "legacy run");
                Assert.AreEqual(CharacterEpilogues.Generic(Endings[e]), CharacterEpilogues.Epilogue(Endings[e], null), "null character");
                Assert.AreEqual(CharacterEpilogues.Generic(Endings[e]), CharacterEpilogues.Epilogue(Endings[e], "not_a_character"));
                Assert.AreEqual(CharacterEpilogues.Generic(Endings[e]), EndingRules.Epilogue(Endings[e], ""));
                Assert.AreEqual(CharacterEpilogues.Generic(Endings[e]), EndingRules.GenericEpilogue(Endings[e]));
                Assert.IsTrue(CharacterEpilogues.Generic(Endings[e]).Length > 40);
            }
            Assert.AreEqual("", CharacterEpilogues.Epilogue("ending_nope", "mac_tulley"));
            Assert.AreEqual("", CharacterEpilogues.Generic("ending_nope"));
            Assert.AreEqual("", EndingRules.Epilogue(RunOutcomes.InProgress, "mac_tulley"), "InProgress is not an ending");
            Assert.IsFalse(CharacterEpilogues.Has(RunOutcomes.EndingUntouchable, "not_a_character"));
            Assert.IsFalse(CharacterEpilogues.Has("ending_nope", "mac_tulley"));
        }

        [Test]
        public void EndingRules_Epilogue_And_GameManager_EndingEpilogue_FollowTheRunCharacter()
        {
            GameManager gm = new GameManager(_cfg, _catalog);
            gm.NewGame();
            Assert.AreEqual("", gm.EndingEpilogue, "no epilogue while the run is in progress");

            gm.State.player.characterId = "mac_tulley";
            gm.State.player.runOutcome = RunOutcomes.EndingUntouchable;
            Assert.AreEqual(CharacterEpilogues.Epilogue(RunOutcomes.EndingUntouchable, "mac_tulley"), gm.EndingEpilogue);
            Assert.AreNotEqual(gm.EndingEpilogueGeneric(RunOutcomes.EndingUntouchable), gm.EndingEpilogue);
            Assert.IsTrue(gm.EndingEpilogue.Contains("Mac"));

            gm.State.player.runOutcome = RunOutcomes.EndingGhost;
            Assert.AreEqual(CharacterEpilogues.Epilogue(RunOutcomes.EndingGhost, "mac_tulley"), gm.EndingEpilogue);
            Assert.AreEqual(EndingRules.Epilogue(RunOutcomes.EndingGhost, null, gm.State), gm.EndingEpilogue,
                "the 3-arg EndingRules.Epilogue falls back to the state's characterId");
            Assert.AreEqual(CharacterEpilogues.Epilogue(RunOutcomes.EndingGhost, "dash_beaumont"), EndingRules.Epilogue(RunOutcomes.EndingGhost, "dash_beaumont", gm.State),
                "an explicit characterId wins over the state");

            gm.State.player.characterId = ""; // legacy run
            Assert.AreEqual(CharacterEpilogues.Generic(RunOutcomes.EndingGhost), gm.EndingEpilogue);
            gm.State.player.characterId = "ghost_id";
            Assert.AreEqual(CharacterEpilogues.Generic(RunOutcomes.EndingGhost), gm.EndingEpilogue, "unknown character -> generic");
            gm.State.player.runOutcome = RunOutcomes.Won;
            Assert.AreEqual("", gm.EndingEpilogue, "Won is not one of the four endings");
        }

        [Test]
        public void GenericEpilogues_AreTheFixedEndingCopy()
        {
            Assert.IsTrue(CharacterEpilogues.GenericIronDon.Contains("reporters you own"));
            Assert.IsTrue(CharacterEpilogues.GenericKingpin.Contains("clean suit"));
            Assert.IsTrue(CharacterEpilogues.GenericFall.Contains("smells like smoke"));
            Assert.IsTrue(CharacterEpilogues.GenericGhost.Contains("passport is new"));
            for (int e = 0; e < Endings.Length; e++)
            {
                string generic = CharacterEpilogues.Generic(Endings[e]);
                Assert.IsTrue(generic.Length <= 220, Endings[e] + " generic epilogue is " + generic.Length + " chars");
                Assert.IsFalse(generic.Contains("Ashford"), "Core copy avoids city-id literals");
            }
        }
    }
}
