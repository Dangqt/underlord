#if UNITY_EDITOR
// UNITY_EDITOR guard (same as MapScreenFormatTests / RecipeBenchTests): CharterBoardFormat lives
// in Scripts/Gameplay/Economy (namespace Underlord.UI, assembly UL.Gameplay, pure BCL).
// Tools/CoreVerifier compiles Tests/EditMode/** without the gameplay assembly, so this file is
// compiled out there; Unity's EditMode Test Runner + the real-DLL EditMode csc check compile it in.
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.UI;

namespace Underlord.Core.Tests
{
    /// <summary>Pure EditMode fixture for the Charter &amp; Evidence Board formatter (PM T-50).</summary>
    [TestFixture]
    public class CharterBoardFormatTests
    {
        private static CharterStripInput Strip(int order, string city, string clause, bool owned)
        {
            return new CharterStripInput { order = order, cityName = city, clause = clause, label = city + " \u2014 " + clause, owned = owned };
        }

        private static CharterHeadInput Head(string id, string house, string name, string title, string state, bool witnessed, bool forced, bool leverage)
        {
            return new CharterHeadInput { id = id, houseId = house, name = name, title = title, state = state, witnessed = witnessed, forced = forced, leverageAvailable = leverage };
        }

        [Test]
        public void Copy_Strips_Heads_Proofs()
        {
            Assert.AreEqual("THE CHARTER & THE EVIDENCE", CharterBoardFormat.Title);
            Assert.AreEqual("THE READING", CharterBoardFormat.Kicker);
            Assert.AreEqual("[W/S] head \u00B7 [F] force with leverage \u00B7 [Esc] close", CharterBoardFormat.Hint);
            Assert.AreEqual("READY FOR THE READING \u2014 eight strips, three heads.", CharterBoardFormat.ReadyBanner);
            Assert.AreEqual("Strips 8 / 8 \u00B7 Heads 3 / 3 \u00B7 Proofs 2 / 3", CharterBoardFormat.ProgressLine(8, 8, 2, 1, 3, 2, 3));
            Assert.AreEqual("Leverage: 1 token", CharterBoardFormat.LeverageLine(1));
            Assert.AreEqual("Leverage: no tokens", CharterBoardFormat.LeverageLine(0));
            Assert.AreEqual("I", CharterBoardFormat.Roman(1));
            Assert.AreEqual("VIII", CharterBoardFormat.Roman(8));
            Assert.AreEqual("O'Kane", CharterBoardFormat.HouseTag("okane"));
            Assert.AreEqual("Beaumont", CharterBoardFormat.HouseTag("beaumont"));
            Assert.AreEqual("Halloran", CharterBoardFormat.HouseTag("halloran"));

            List<CharterStripView> strips = CharterBoardFormat.BuildStrips(new List<CharterStripInput>
            {
                Strip(1, "Ashford", "the first still", true),
                Strip(2, "Red Mesa", "the first dollar", false)
            });
            Assert.AreEqual(2, strips.Count);
            Assert.AreEqual("I  Ashford \u2014 the first still", strips[0].holderText);
            Assert.AreEqual("II  \u2014 (empty)", strips[1].holderText);
            Assert.AreEqual("owned", strips[0].stateTag);
            Assert.AreEqual("empty", strips[1].stateTag);

            List<CharterHeadView> heads = CharterBoardFormat.BuildHeads(new List<CharterHeadInput>
            {
                Head("head_1", "okane", "Siobhan O'Kane", "the Mother of the Corridor", "hostile", false, false, true),
                Head("head_2", "beaumont", "C\u00E9leste Beaumont", "the Queen of the Strip", "standing", true, false, false),
                Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", "leverage", false, true, false)
            }, 0);
            Assert.AreEqual("Siobhan O'Kane \u2014 the Mother of the Corridor", heads[0].nameTitle);
            Assert.AreEqual(CharterHeadState.Hostile, heads[0].state);
            Assert.AreEqual("[ ]", heads[0].witnessBox);
            Assert.IsTrue(heads[0].canForce, "token available, not standing/forced");
            Assert.IsTrue(heads[0].selected);
            Assert.AreEqual(CharterHeadState.Standing, heads[1].state);
            Assert.AreEqual("[x]", heads[1].witnessBox);
            Assert.IsFalse(heads[1].canForce);
            Assert.AreEqual(CharterHeadState.Leverage, heads[2].state);
            Assert.AreEqual("[L]", heads[2].witnessBox);
            Assert.AreEqual("Forced \u2014 leverage (no witness).", heads[2].stateLine);

            List<CharterProofView> proofs = CharterBoardFormat.BuildProofs(new List<CharterProofInput>
            {
                new CharterProofInput { id = "proof_box_118", label = "Box 118 \u2014 cage slips signed R.M.", held = true },
                new CharterProofInput { id = "proof_exhibit_14", label = "Exhibit 14 \u2014 the 9 October audit", held = false },
                new CharterProofInput { id = "proof_yvette_tape", label = "Yvette's tape \u2014 Kane's hand on the wire", held = true }
            });
            Assert.AreEqual("[x] Box 118", proofs[0].line);
            Assert.AreEqual("[ ] Exhibit 14", proofs[1].line);
            Assert.AreEqual("[x] Yvette's tape", proofs[2].line);
        }

        [Test]
        public void BuildView_NextStep_Ready_And_ForceFeedback()
        {
            string[] cities = { "Ashford", "Red Mesa", "Millport", "St. Jude Parish", "Timberline", "Cedar Crest", "Caldera City", "New York" };
            string[] clauses = { "the first still", "the first dollar", "the hands", "the word", "the keeping", "the arithmetic", "the seal", "the chair" };
            List<CharterStripInput> strips = new List<CharterStripInput>();
            for (int i = 0; i < 8; i++) strips.Add(Strip(i + 1, cities[i], clauses[i], i < 6));
            List<CharterHeadInput> heads = new List<CharterHeadInput>
            {
                Head("head_1", "okane", "Siobhan O'Kane", "the Mother of the Corridor", "hostile", false, false, true),
                Head("head_2", "beaumont", "C\u00E9leste Beaumont", "the Queen of the Strip", "standing", true, false, false),
                Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", "seated", false, false, false)
            };
            List<CharterProofInput> proofs = new List<CharterProofInput>
            {
                new CharterProofInput { id = "proof_box_118", held = true, label = "Box 118 \u2014 cage slips signed R.M." },
                new CharterProofInput { id = "proof_exhibit_14", held = true, label = "Exhibit 14 \u2014 the 9 October audit" },
                new CharterProofInput { id = "proof_yvette_tape", held = false, label = "Yvette's tape \u2014 Kane's hand on the wire" }
            };
            CharterBoardView view = CharterBoardFormat.BuildView(strips, heads, proofs, 1, -1);
            Assert.AreEqual(0, view.selectedHead);
            Assert.IsFalse(view.readyForReading);
            Assert.AreEqual("Strips 6 / 8 \u00B7 Heads 1 / 3 \u00B7 Proofs 2 / 3", view.progressLine);
            Assert.AreEqual("Next: take Caldera City to fill 7 / 8.", view.nextStep);
            Assert.AreEqual("Leverage: 1 token", view.leverageLine);
            for (int i = 0; i < strips.Count; i++) strips[i].owned = true;
            Assert.AreEqual("Next: find the counter-con proofs (2 / 3).", CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0).nextStep);
            proofs[2].held = true;
            Assert.AreEqual("Next: settle the O'Kane head (1 / 3).", CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0).nextStep);
            heads[0].witnessed = true;
            heads[0].state = "standing";
            heads[2].forced = true;
            heads[2].state = "leverage";
            CharterBoardView ready = CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0);
            Assert.IsTrue(ready.readyForReading);
            Assert.AreEqual(CharterBoardFormat.ReadyBanner, ready.readyBanner);
            Assert.AreEqual("", ready.nextStep);

            Assert.AreEqual("Forced Siobhan O'Kane \u2014 the O'Kane seat stands.", CharterBoardFormat.ForceFeedback(true, "Siobhan O'Kane", "okane", ""));
            Assert.AreEqual("Already stands \u2014 no leverage needed.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "head already stands"));
            Assert.AreEqual("Already forced.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "head already forced"));
            Assert.AreEqual("No leverage token for the Beaumont house.", CharterBoardFormat.ForceFeedback(false, "x", "beaumont", "no leverage token for the beaumont house"));
            Assert.AreEqual("Unknown head.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "unknown head: 'x'"));
            Assert.AreEqual(CharterBoardKey.Force, CharterBoardFormat.KeyAction("F", false));
            Assert.AreEqual(CharterBoardKey.Close, CharterBoardFormat.KeyAction("Escape", false));

            CharterBoardView empty = CharterBoardFormat.BuildView(null, null, null, -1, 0);
            Assert.AreEqual(0, empty.strips.Count + empty.heads.Count + empty.proofs.Count);
            Assert.AreEqual(-1, empty.selectedHead);
            Assert.IsFalse(empty.readyForReading);
            Assert.AreEqual(-1, CharterBoardFormat.DefaultHeadSelection(null));
        }
    }
}
#endif
