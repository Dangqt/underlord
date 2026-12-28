using System;
using System.Collections.Generic;
using NUnit.Framework;
using Underlord.Core;
using Underlord.Core.Minigames;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-067 + L5: the engine-free minigame core — 32 defs in 8 schemes (the 7 T-067 schemes +
    /// Contraband) across 4 templates, the
    /// IMinigame contract (Begin/Tick/PrimaryPress/PrimaryRelease/Select/Cancel), the four
    /// template rules, MinigameRules (success threshold, Heat penalty/relief, quality labels)
    /// and the catalogue/factory. Pure C#, no Unity, no GameManager.
    /// </summary>
    [TestFixture]
    public class MinigameTests
    {
        private static readonly MoneyScheme[] AllSchemes =
        {
            MoneyScheme.Alcohol, MoneyScheme.Bud, MoneyScheme.Gambling, MoneyScheme.PackOpening,
            MoneyScheme.Protection, MoneyScheme.Vape, MoneyScheme.Brothel, MoneyScheme.Contraband
        };

        private static readonly string[][] ExpectedIdsByScheme =
        {
            new[] { "still_pressure", "mash_pour", "bottle_fill", "crate_pack" },
            new[] { "soil_tamp", "uv_humidity", "leaf_trim", "jar_burp" },
            new[] { "slot_rig", "card_stack", "chip_skim", "dice_switch" },
            new[] { "foil_rip", "slow_roll", "sleeve_grade", "bulk_repack" },
            new[] { "shakedown", "envelope_collect", "warning_knock", "bribe_fold" },
            new[] { "syringe_fill", "coil_wrap", "label_print", "counter_distraction" },
            new[] { "bouncer_check", "mood_dimmer", "panic_clear", "tab_split" },
            new[] { "contraband_vin_scrub", "contraband_torch_weld", "contraband_parts_bin_sort", "contraband_buyers_eye" }
        };

        private static readonly MinigameTemplate[] AllTemplates =
        {
            MinigameTemplate.TimingBar, MinigameTemplate.HoldFill,
            MinigameTemplate.ClickSort, MinigameTemplate.SpotTheTell
        };

        // ------------------------------------------------------------------ helpers

        private static MinigameDef Def(string id)
        {
            MinigameDef def = MinigameCatalog.Get(id);
            Assert.IsNotNull(def, "catalogue is missing def id '" + id + "'");
            return def;
        }

        private static IMinigame Start(string defId, int seed)
        {
            MinigameDef def = Def(defId);
            IMinigame mg = MinigameFactory.Create(def);
            mg.Begin(def, seed);
            Assert.IsTrue(mg.IsRunning, "Begin must start the run for " + defId);
            return mg;
        }

        private static IMinigame StartTemplate(MinigameTemplate template, int seed)
        {
            MinigameDef def = null;
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                if (MinigameCatalog.All[i].Template == template) { def = MinigameCatalog.All[i]; break; }
            }
            Assert.IsNotNull(def, "catalogue has no def for template " + template);
            IMinigame mg = MinigameFactory.Create(def);
            mg.Begin(def, seed);
            return mg;
        }

        private static void TickUntilFinished(IMinigame mg, float step)
        {
            int guard = 0;
            while (!mg.IsFinished && guard++ < 200000) mg.Tick(step);
            Assert.IsTrue(mg.IsFinished, "minigame '" + (mg.Def != null ? mg.Def.Id : "?") + "' never finished within the tick guard");
        }

        private static void PlayPerfectTimingBar(IMinigame mg)
        {
            int guard = 0;
            while (!mg.IsFinished && guard++ < 200000)
            {
                if (mg.Snapshot.InBand) mg.PrimaryPress();
                else mg.Tick(0.01f);
            }
            Assert.IsTrue(mg.IsFinished, "TimingBar perfect play did not finish");
        }

        private static void PlayPerfectHoldFill(IMinigame mg)
        {
            int guard = 0;
            while (!mg.IsFinished && guard++ < 200)
            {
                mg.PrimaryPress();
                int inner = 0;
                while (!mg.IsFinished && !mg.Snapshot.InBand && inner++ < 100000) mg.Tick(0.01f);
                if (!mg.IsFinished) mg.PrimaryRelease();
            }
            Assert.IsTrue(mg.IsFinished, "HoldFill perfect play did not finish");
        }

        private static void PlayPerfectClickSort(IMinigame mg)
        {
            int guard = 0;
            while (!mg.IsFinished && guard++ < 10000) mg.PrimaryPress();
            Assert.IsTrue(mg.IsFinished, "ClickSort perfect play did not finish");
        }

        private static void PlayPerfectSpotTheTell(IMinigame mg)
        {
            int guard = 0;
            while (!mg.IsFinished && guard++ < 10000)
            {
                if (mg.Snapshot.Tell == 0) mg.PrimaryPress();
                else mg.Select(1);
            }
            Assert.IsTrue(mg.IsFinished, "SpotTheTell perfect play did not finish");
        }

        private static void PlayPerfect(IMinigame mg)
        {
            switch (mg.Def.Template)
            {
                case MinigameTemplate.TimingBar: PlayPerfectTimingBar(mg); break;
                case MinigameTemplate.HoldFill: PlayPerfectHoldFill(mg); break;
                case MinigameTemplate.ClickSort: PlayPerfectClickSort(mg); break;
                case MinigameTemplate.SpotTheTell: PlayPerfectSpotTheTell(mg); break;
                default: Assert.Fail("unknown template"); break;
            }
        }

        private static string Dump(IMinigame mg)
        {
            return StateSnapshot.Dump(mg.Snapshot) + "|" + StateSnapshot.Dump(mg.Result);
        }

        /// <summary>Band centres of a TimingBar run, one per round (by letting each round expire without pressing).</summary>
        private static List<float> TimingBarCentres(string defId, int seed)
        {
            IMinigame mg = Start(defId, seed);
            int rounds = mg.Snapshot.Rounds;
            List<float> centres = new List<float>();
            centres.Add(mg.Snapshot.BandCenter);
            int guard = 0;
            while (mg.IsRunning && guard++ < 100000)
            {
                mg.Tick(0.25f);
                if (mg.Snapshot.Round > centres.Count) centres.Add(mg.Snapshot.BandCenter);
            }
            Assert.AreEqual(rounds, centres.Count, "expected one band centre per round");
            return centres;
        }

        /// <summary>The Tell sequence of a SpotTheTell run (always approves to advance).</summary>
        private static List<int> TellsOf(string defId, int seed)
        {
            IMinigame mg = Start(defId, seed);
            int rounds = mg.Snapshot.Rounds;
            List<int> tells = new List<int>();
            for (int i = 0; i < rounds && !mg.IsFinished; i++)
            {
                tells.Add(mg.Snapshot.Tell);
                mg.Select(0);
            }
            Assert.AreEqual(rounds, tells.Count, "expected one tell per judged item");
            return tells;
        }

        // ------------------------------------------------------------------ catalogue

        [Test]
        public void Catalog_Has48Defs_AcrossEightSchemes_WithUniqueIds()
        {
            Assert.AreEqual(48, MinigameCatalog.Count);
            Assert.IsNotNull(MinigameCatalog.All);
            Assert.AreEqual(48, MinigameCatalog.All.Count);
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                Assert.IsNotNull(def, "def " + i + " is null");
                Assert.IsFalse(string.IsNullOrEmpty(def.Id), "def " + i + " has no id");
                Assert.IsTrue(ids.Add(def.Id), "duplicate def id " + def.Id);
            }
            Assert.AreEqual(48, ids.Count);
            // None = -1 (the "no scheme" tag for catalog content) + the 8 real schemes 0..7.
            Assert.AreEqual(9, Enum.GetValues(typeof(MoneyScheme)).Length);
            Assert.AreEqual(-1, (int)MoneyScheme.None);
            Assert.AreEqual(4, Enum.GetValues(typeof(MinigameTemplate)).Length);
            Assert.AreEqual(0, (int)MinigameTemplate.TimingBar);
            Assert.AreEqual(1, (int)MinigameTemplate.HoldFill);
            Assert.AreEqual(2, (int)MinigameTemplate.ClickSort);
            Assert.AreEqual(3, (int)MinigameTemplate.SpotTheTell);
            Assert.AreEqual(0, (int)MoneyScheme.Alcohol);
            Assert.AreEqual(6, (int)MoneyScheme.Brothel);
            Assert.AreEqual(7, (int)MoneyScheme.Contraband);
        }

        [Test]
        public void Catalog_OrderedBySchemeThenListedOrder()
        {
            int cursor = 0;
            for (int s = 0; s < AllSchemes.Length; s++)
            {
                for (int k = 0; k < 4; k++)
                {
                    MinigameDef def = MinigameCatalog.All[cursor];
                    Assert.AreEqual(AllSchemes[s], def.Scheme, "def " + cursor + " scheme");
                    Assert.AreEqual(ExpectedIdsByScheme[s][k], def.Id, "def " + cursor + " id");
                    cursor++;
                }
            }
            Assert.AreEqual(32, cursor);
        }

        [Test]
        public void Catalog_OriginalFourPerSchemeComeFirst_HandsAddToBudAndContraband()
        {
            for (int s = 0; s < AllSchemes.Length; s++)
            {
                IReadOnlyList<MinigameDef> list = MinigameCatalog.ForScheme(AllSchemes[s]);
                int expected = AllSchemes[s] == MoneyScheme.Bud ? 16 : (AllSchemes[s] == MoneyScheme.Contraband ? 8 : 4);
                Assert.AreEqual(expected, list.Count, AllSchemes[s] + " count");
                for (int i = 0; i < list.Count; i++)
                {
                    Assert.AreEqual(AllSchemes[s], list[i].Scheme, list[i].Id + " scheme");
                }
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(ExpectedIdsByScheme[s][i], list[i].Id, AllSchemes[s] + " order (original four)");
                }
            }
        }

        [Test]
        public void Catalog_HandsDefs_Are16AcrossTheFourVerticals()
        {
            string[] expected =
            {
                "hands_tent_plant", "hands_tent_water", "hands_tent_trim", "hands_tent_cure",
                "hands_shroom_substrate", "hands_shroom_mist", "hands_shroom_pin", "hands_shroom_flush",
                "hands_chem_mix", "hands_oven_bake", "hands_shatter_scrape", "hands_crystal_pack",
                "hands_vat_soak", "hands_press_brick", "hands_block_dry", "hands_block_stamp"
            };
            MinigameTemplate[] templates =
            {
                MinigameTemplate.ClickSort, MinigameTemplate.HoldFill, MinigameTemplate.TimingBar, MinigameTemplate.ClickSort,
                MinigameTemplate.ClickSort, MinigameTemplate.HoldFill, MinigameTemplate.SpotTheTell, MinigameTemplate.ClickSort,
                MinigameTemplate.ClickSort, MinigameTemplate.TimingBar, MinigameTemplate.HoldFill, MinigameTemplate.ClickSort,
                MinigameTemplate.HoldFill, MinigameTemplate.TimingBar, MinigameTemplate.SpotTheTell, MinigameTemplate.ClickSort
            };
            for (int i = 0; i < expected.Length; i++)
            {
                MinigameDef def = MinigameCatalog.Get(expected[i]);
                Assert.IsNotNull(def, "missing hands def " + expected[i]);
                Assert.AreEqual(MinigameCatalog.All[32 + i], def, "hands block appends in doc order");
                Assert.AreEqual(templates[i], def.Template, expected[i] + " template");
                Assert.AreEqual(expected[i], def.IconKey);
            }
            int hands = 0;
            for (int i = 0; i < MinigameCatalog.All.Count; i++) if (MinigameCatalog.All[i].Id.StartsWith("hands_")) hands++;
            Assert.AreEqual(16, hands);
            // ProductionLines maps every line/stage to one of the 16 hands defs.
            string[] lines = { "bud", "shroom", "elixir", "block" };
            for (int l = 0; l < lines.Length; l++)
            {
                for (int st = 0; st < 4; st++)
                {
                    MinigameDef def = MinigameCatalog.Get(ProductionLines.MinigameIdFor(lines[l], st));
                    Assert.IsNotNull(def, "ProductionLines.MinigameIdFor " + lines[l] + " stage " + st);
                }
            }
        }

        [Test]
        public void Catalog_ExactIdsPerScheme_MatchTheBrief()
        {
            for (int s = 0; s < AllSchemes.Length; s++)
            {
                IReadOnlyList<MinigameDef> list = MinigameCatalog.ForScheme(AllSchemes[s]);
                for (int k = 0; k < 4; k++)
                {
                    MinigameDef def = Def(ExpectedIdsByScheme[s][k]);
                    Assert.AreEqual(AllSchemes[s], def.Scheme);
                    Assert.AreSame(def, list[k], "ForScheme must return the same def instances as All/Get");
                    Assert.AreSame(def, MinigameCatalog.Get(def.Id));
                }
            }
            Assert.AreEqual(0, MinigameCatalog.ForScheme(MoneyScheme.Alcohol)[0].Id.CompareTo("still_pressure"));
        }

        [Test]
        public void Catalog_EveryDefHasSaneFields()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef d = MinigameCatalog.All[i];
                string where = d.Id + ": ";
                Assert.IsTrue(d.DisplayName.Length > 0, where + "DisplayName");
                Assert.IsTrue(d.Verb.Length > 0, where + "Verb");
                Assert.IsTrue(d.Flavor.Length > 0, where + "Flavor");
                Assert.IsTrue(d.PrimaryHint.Length > 0, where + "PrimaryHint");
                Assert.AreEqual(d.Id, d.IconKey, where + "IconKey == Id");
                Assert.AreEqual(MinigameCatalog.SfxOpen, d.SfxIn, where + "SfxIn");
                Assert.AreEqual(MinigameCatalog.SfxWin, d.SfxOut, where + "SfxOut");
                Assert.IsTrue(d.DurationSeconds >= 3f && d.DurationSeconds <= 10f, where + "DurationSeconds " + d.DurationSeconds);
                Assert.IsTrue(d.Rounds >= 1, where + "Rounds " + d.Rounds);
                Assert.IsTrue(d.Speed >= 0.4f && d.Speed <= 1.6f, where + "Speed " + d.Speed);
                Assert.IsTrue(d.BandHalfWidth >= 0.05f && d.BandHalfWidth <= 0.2f, where + "BandHalfWidth " + d.BandHalfWidth);
                Assert.IsTrue(d.BandCenter >= 0.3f && d.BandCenter <= 0.8f, where + "BandCenter " + d.BandCenter);
                Assert.IsTrue(d.HeatRisk >= 0f && d.HeatRisk <= 1f, where + "HeatRisk " + d.HeatRisk);
                switch (d.Template)
                {
                    case MinigameTemplate.TimingBar:
                        Assert.IsTrue(d.Rounds >= 1 && d.Rounds <= 6, where + "TimingBar rounds");
                        Assert.IsTrue(d.BandHalfWidth >= 0.08f && d.BandHalfWidth <= 0.16f, where + "TimingBar half-width");
                        Assert.IsTrue(d.BandCenter >= 0.3f && d.BandCenter <= 0.7f, where + "TimingBar round-1 centre " + d.BandCenter);
                        Assert.AreEqual(MinigameCatalog.HintTimingBar, d.PrimaryHint, where + "hint");
                        Assert.AreEqual(0, d.ItemCount, where + "ItemCount unused");
                        break;
                    case MinigameTemplate.HoldFill:
                        Assert.IsTrue(d.Rounds >= 1 && d.Rounds <= 3, where + "HoldFill rounds");
                        Assert.IsTrue(d.BandCenter >= 0.60f && d.BandCenter <= 0.80f, where + "HoldFill centre " + d.BandCenter);
                        Assert.AreEqual(MinigameCatalog.HintHoldFill, d.PrimaryHint, where + "hint");
                        Assert.AreEqual(0, d.ItemCount, where + "ItemCount unused");
                        break;
                    case MinigameTemplate.ClickSort:
                        Assert.IsTrue(d.ItemCount >= 3 && d.ItemCount <= 6, where + "ClickSort slots " + d.ItemCount);
                        Assert.IsTrue(d.Rounds >= 4 && d.Rounds <= 10, where + "ClickSort picks " + d.Rounds);
                        Assert.AreEqual(MinigameCatalog.HintClickSort, d.PrimaryHint, where + "hint");
                        break;
                    case MinigameTemplate.SpotTheTell:
                        Assert.IsTrue(d.ItemCount >= 4 && d.ItemCount <= 6, where + "SpotTheTell items " + d.ItemCount);
                        Assert.AreEqual(d.ItemCount, d.Rounds, where + "SpotTheTell Rounds == ItemCount");
                        Assert.AreEqual(MinigameCatalog.HintSpotTheTell, d.PrimaryHint, where + "hint");
                        break;
                    default:
                        Assert.Fail(where + "unknown template");
                        break;
                }
            }
        }

        [Test]
        public void Catalog_TemplateMix_Is10_16_16_6()
        {
            int timing = 0, hold = 0, click = 0, tell = 0;
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                switch (MinigameCatalog.All[i].Template)
                {
                    case MinigameTemplate.TimingBar: timing++; break;
                    case MinigameTemplate.HoldFill: hold++; break;
                    case MinigameTemplate.ClickSort: click++; break;
                    case MinigameTemplate.SpotTheTell: tell++; break;
                }
            }
            Assert.AreEqual(10, timing, "TimingBar defs (7 + 3 hands)");
            Assert.AreEqual(16, hold, "HoldFill defs (12 + 4 hands)");
            Assert.AreEqual(16, click, "ClickSort defs (9 + 7 hands)");
            Assert.AreEqual(6, tell, "SpotTheTell defs (4 + 2 hands)");
            Assert.AreEqual(48, timing + hold + click + tell);
        }

        [Test]
        public void Catalog_ContrabandDefs_ChopBenchCopy_MatchesNarrative()
        {
            // Nadia's docs/narrative/level5-7-statewide.md §1 "Chop station minigame copy": one
            // station (the Chop Bench), 4 defs — one per template — scheme Contraband.
            IReadOnlyList<MinigameDef> list = MinigameCatalog.ForScheme(MoneyScheme.Contraband);
            Assert.AreEqual(8, list.Count, "Contraband has the 4 Chop Bench defs + the 4 press hands defs");

            MinigameDef scrub = Def("contraband_vin_scrub");
            Assert.AreEqual(MoneyScheme.Contraband, scrub.Scheme);
            Assert.AreEqual(MinigameTemplate.TimingBar, scrub.Template, "the timing-bar title is the canonical example");
            Assert.AreEqual("VIN Scrub & Re-Shell", scrub.DisplayName);
            Assert.AreEqual("SCRUB", scrub.Verb);
            Assert.AreEqual("Scrub the VIN and re-shell the door before the yard wakes.", scrub.Flavor);

            MinigameDef weld = Def("contraband_torch_weld");
            Assert.AreEqual(MoneyScheme.Contraband, weld.Scheme);
            Assert.AreEqual(MinigameTemplate.HoldFill, weld.Template);
            Assert.AreEqual("Torch & Weld", weld.DisplayName);
            Assert.AreEqual("HOLD", weld.Verb);

            MinigameDef sort = Def("contraband_parts_bin_sort");
            Assert.AreEqual(MoneyScheme.Contraband, sort.Scheme);
            Assert.AreEqual(MinigameTemplate.ClickSort, sort.Template);
            Assert.AreEqual("Parts Bin Sort", sort.DisplayName);
            Assert.AreEqual("SORT", sort.Verb);

            MinigameDef eye = Def("contraband_buyers_eye");
            Assert.AreEqual(MoneyScheme.Contraband, eye.Scheme);
            Assert.AreEqual(MinigameTemplate.SpotTheTell, eye.Template);
            Assert.AreEqual("Buyer's Eye", eye.DisplayName);
            Assert.AreEqual("JUDGE", eye.Verb);

            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(MoneyScheme.Contraband, list[i].Scheme, list[i].Id);
                Assert.IsTrue(list[i].Id.StartsWith("contraband_"), "contraband id convention: " + list[i].Id);
            }
            Assert.AreSame(scrub, list[0]);
            Assert.AreSame(weld, list[1]);
            Assert.AreSame(sort, list[2]);
            Assert.AreSame(eye, list[3]);
            // The four press hands_* defs follow the Chop Bench block on the same scheme.
            Assert.AreEqual("hands_vat_soak", list[4].Id);
            Assert.AreEqual("hands_press_brick", list[5].Id);
            Assert.AreEqual("hands_block_dry", list[6].Id);
            Assert.AreEqual("hands_block_stamp", list[7].Id);

            // Result-banner copy (Nadia's docs/narrative/level5-7-statewide.md §1, UI-side strings,
            // not fields on MinigameDef): success "Parts are clean — Hot Parts ready for the crate.",
            // fail "The VIN's still showing — the crate's worth scrap."
        }

        [Test]
        public void Catalog_BriefValues_AreExact()
        {
            MinigameDef still = Def("still_pressure");
            Assert.AreEqual("Copper Still Pressure", still.DisplayName);
            Assert.AreEqual(MinigameTemplate.TimingBar, still.Template);
            Assert.AreEqual(4, still.Rounds);
            Assert.AreEqual(1.05f, still.Speed, 1e-5f);
            Assert.AreEqual(0.12f, still.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.8f, still.HeatRisk, 1e-5f);
            Assert.AreEqual(0.5f, still.BandCenter, 1e-5f);
            Assert.AreEqual(6f, still.DurationSeconds, 1e-5f);

            MinigameDef mash = Def("mash_pour");
            Assert.AreEqual(MinigameTemplate.HoldFill, mash.Template);
            Assert.AreEqual(1, mash.Rounds);
            Assert.AreEqual(0.70f, mash.BandCenter, 1e-5f);
            Assert.AreEqual(0.10f, mash.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.55f, mash.Speed, 1e-5f);
            Assert.AreEqual(6f, mash.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.3f, mash.HeatRisk, 1e-5f);

            MinigameDef bottle = Def("bottle_fill");
            Assert.AreEqual(MinigameTemplate.HoldFill, bottle.Template);
            Assert.AreEqual(2, bottle.Rounds);
            Assert.AreEqual(0.78f, bottle.BandCenter, 1e-5f);
            Assert.AreEqual(0.07f, bottle.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.62f, bottle.Speed, 1e-5f);
            Assert.AreEqual(8f, bottle.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.2f, bottle.HeatRisk, 1e-5f);

            MinigameDef crate = Def("crate_pack");
            Assert.AreEqual(MinigameTemplate.ClickSort, crate.Template);
            Assert.AreEqual(6, crate.ItemCount);
            Assert.AreEqual(6, crate.Rounds);
            Assert.AreEqual(8f, crate.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.2f, crate.HeatRisk, 1e-5f);
            Assert.AreEqual(1.0f, crate.Speed, 1e-5f);

            MinigameDef uv = Def("uv_humidity");
            Assert.AreEqual(MinigameTemplate.HoldFill, uv.Template);
            Assert.AreEqual(2, uv.Rounds);
            Assert.AreEqual(0.65f, uv.BandCenter, 1e-5f);
            Assert.AreEqual(0.09f, uv.BandHalfWidth, 1e-5f);

            MinigameDef jar = Def("jar_burp");
            Assert.AreEqual(MinigameTemplate.SpotTheTell, jar.Template);
            Assert.AreEqual(4, jar.ItemCount);
            Assert.AreEqual(4, jar.Rounds);
            Assert.AreEqual(8f, jar.DurationSeconds, 1e-5f);

            MinigameDef slot = Def("slot_rig");
            Assert.AreEqual(MinigameTemplate.TimingBar, slot.Template);
            Assert.AreEqual(3, slot.Rounds);
            Assert.AreEqual(0.10f, slot.BandHalfWidth, 1e-5f);

            MinigameDef card = Def("card_stack");
            Assert.AreEqual(MinigameTemplate.ClickSort, card.Template);
            Assert.AreEqual(4, card.ItemCount);
            Assert.AreEqual(8, card.Rounds);
            Assert.AreEqual(8f, card.DurationSeconds, 1e-5f);

            MinigameDef chip = Def("chip_skim");
            Assert.AreEqual(5, chip.ItemCount);
            Assert.AreEqual(7, chip.Rounds);
            Assert.AreEqual(8f, chip.DurationSeconds, 1e-5f);

            MinigameDef dice = Def("dice_switch");
            Assert.AreEqual(MinigameTemplate.TimingBar, dice.Template);
            Assert.AreEqual(2, dice.Rounds);
            Assert.AreEqual(0.08f, dice.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.7f, dice.HeatRisk, 1e-5f);

            MinigameDef foil = Def("foil_rip");
            Assert.AreEqual(MinigameTemplate.TimingBar, foil.Template);
            Assert.AreEqual(3, foil.Rounds);
            Assert.AreEqual(0.11f, foil.BandHalfWidth, 1e-5f);

            MinigameDef slow = Def("slow_roll");
            Assert.AreEqual(MinigameTemplate.HoldFill, slow.Template);
            Assert.AreEqual(2, slow.Rounds);
            Assert.AreEqual(0.68f, slow.BandCenter, 1e-5f);
            Assert.AreEqual(0.08f, slow.BandHalfWidth, 1e-5f);

            MinigameDef sleeve = Def("sleeve_grade");
            Assert.AreEqual(2, sleeve.Rounds);
            Assert.AreEqual(0.75f, sleeve.BandCenter, 1e-5f);
            Assert.AreEqual(0.06f, sleeve.BandHalfWidth, 1e-5f);

            MinigameDef bulk = Def("bulk_repack");
            Assert.AreEqual(MinigameTemplate.HoldFill, bulk.Template);
            Assert.AreEqual(1, bulk.Rounds);
            Assert.AreEqual(0.72f, bulk.BandCenter, 1e-5f);
            Assert.AreEqual(0.07f, bulk.BandHalfWidth, 1e-5f);

            MinigameDef shake = Def("shakedown");
            Assert.AreEqual(MinigameTemplate.TimingBar, shake.Template);
            Assert.AreEqual(4, shake.Rounds);
            Assert.AreEqual(0.12f, shake.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.9f, shake.HeatRisk, 1e-5f);
            Assert.AreEqual(0.9f, shake.Speed, 1e-5f);

            MinigameDef env = Def("envelope_collect");
            Assert.AreEqual(MinigameTemplate.ClickSort, env.Template);
            Assert.AreEqual(4, env.ItemCount);
            Assert.AreEqual(5, env.Rounds);
            Assert.AreEqual(7f, env.DurationSeconds, 1e-5f);

            MinigameDef knock = Def("warning_knock");
            Assert.AreEqual(MinigameTemplate.TimingBar, knock.Template);
            Assert.AreEqual(1, knock.Rounds);
            Assert.AreEqual(0.09f, knock.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.8f, knock.HeatRisk, 1e-5f);

            MinigameDef bribe = Def("bribe_fold");
            Assert.AreEqual(MinigameTemplate.HoldFill, bribe.Template);
            Assert.AreEqual(1, bribe.Rounds);
            Assert.AreEqual(0.70f, bribe.BandCenter, 1e-5f);
            Assert.AreEqual(0.08f, bribe.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.7f, bribe.HeatRisk, 1e-5f);

            MinigameDef syringe = Def("syringe_fill");
            Assert.AreEqual(MinigameTemplate.HoldFill, syringe.Template);
            Assert.AreEqual(2, syringe.Rounds);
            Assert.AreEqual(0.72f, syringe.BandCenter, 1e-5f);
            Assert.AreEqual(0.07f, syringe.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0.5f, syringe.Speed, 1e-5f);

            MinigameDef coil = Def("coil_wrap");
            Assert.AreEqual(MinigameTemplate.HoldFill, coil.Template);
            Assert.AreEqual(1, coil.Rounds);
            Assert.AreEqual(0.66f, coil.BandCenter, 1e-5f);
            Assert.AreEqual(0.08f, coil.BandHalfWidth, 1e-5f);

            MinigameDef label = Def("label_print");
            Assert.AreEqual(MinigameTemplate.HoldFill, label.Template);
            Assert.AreEqual(2, label.Rounds);
            Assert.AreEqual(0.74f, label.BandCenter, 1e-5f);
            Assert.AreEqual(0.07f, label.BandHalfWidth, 1e-5f);

            MinigameDef distraction = Def("counter_distraction");
            Assert.AreEqual(MinigameTemplate.ClickSort, distraction.Template);
            Assert.AreEqual(4, distraction.ItemCount);
            Assert.AreEqual(5, distraction.Rounds);
            Assert.AreEqual(6f, distraction.DurationSeconds, 1e-5f);

            MinigameDef bouncer = Def("bouncer_check");
            Assert.AreEqual(MinigameTemplate.SpotTheTell, bouncer.Template);
            Assert.AreEqual(5, bouncer.ItemCount);
            Assert.AreEqual(5, bouncer.Rounds);
            Assert.AreEqual(9f, bouncer.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.8f, bouncer.HeatRisk, 1e-5f);

            MinigameDef dimmer = Def("mood_dimmer");
            Assert.AreEqual(MinigameTemplate.HoldFill, dimmer.Template);
            Assert.AreEqual(3, dimmer.Rounds);
            Assert.AreEqual(0.70f, dimmer.BandCenter, 1e-5f);
            Assert.AreEqual(0.09f, dimmer.BandHalfWidth, 1e-5f);

            MinigameDef panic = Def("panic_clear");
            Assert.AreEqual(MinigameTemplate.ClickSort, panic.Template);
            Assert.AreEqual(5, panic.ItemCount);
            Assert.AreEqual(6, panic.Rounds);
            Assert.AreEqual(8f, panic.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.9f, panic.HeatRisk, 1e-5f);

            MinigameDef tab = Def("tab_split");
            Assert.AreEqual(MinigameTemplate.SpotTheTell, tab.Template);
            Assert.AreEqual(4, tab.ItemCount);
            Assert.AreEqual(4, tab.Rounds);
            Assert.AreEqual(8f, tab.DurationSeconds, 1e-5f);
            Assert.AreEqual(0.6f, tab.HeatRisk, 1e-5f);
        }

        [Test]
        public void Catalog_Get_ReturnsDefOrNull()
        {
            Assert.AreSame(MinigameCatalog.All[0], MinigameCatalog.Get("still_pressure"));
            Assert.AreSame(MinigameCatalog.All[27], MinigameCatalog.Get("tab_split"));
            Assert.IsNull(MinigameCatalog.Get("no_such_game"));
            Assert.IsNull(MinigameCatalog.Get(""));
            Assert.IsNull(MinigameCatalog.Get(null));
            Assert.IsNull(MinigameCatalog.Get("STILL_PRESSURE"), "ids are case-sensitive");
        }

        [Test]
        public void Catalog_ListsAreReadOnly_AndForSchemeUnknownValueIsEmpty()
        {
            Assert.IsTrue(((ICollection<MinigameDef>)MinigameCatalog.All).IsReadOnly, "All must be read-only");
            for (int s = 0; s < AllSchemes.Length; s++)
            {
                Assert.IsTrue(((ICollection<MinigameDef>)MinigameCatalog.ForScheme(AllSchemes[s])).IsReadOnly, AllSchemes[s] + " list must be read-only");
            }
            Assert.AreEqual(0, MinigameCatalog.ForScheme((MoneyScheme)99).Count);
            Assert.AreEqual(0, MinigameCatalog.ForScheme((MoneyScheme)(-1)).Count);
        }

        // ------------------------------------------------------------------ factory

        [Test]
        public void Factory_CreateTemplate_ReturnsTheMatchingSealedConcreteType()
        {
            IMinigame timing = MinigameFactory.Create(MinigameTemplate.TimingBar);
            IMinigame hold = MinigameFactory.Create(MinigameTemplate.HoldFill);
            IMinigame click = MinigameFactory.Create(MinigameTemplate.ClickSort);
            IMinigame tell = MinigameFactory.Create(MinigameTemplate.SpotTheTell);
            Assert.IsTrue(timing is TimingBarMinigame);
            Assert.IsTrue(hold is HoldFillMinigame);
            Assert.IsTrue(click is ClickSortMinigame);
            Assert.IsTrue(tell is SpotTheTellMinigame);
            Assert.IsTrue(typeof(TimingBarMinigame).IsSealed);
            Assert.IsTrue(typeof(HoldFillMinigame).IsSealed);
            Assert.IsTrue(typeof(ClickSortMinigame).IsSealed);
            Assert.IsTrue(typeof(SpotTheTellMinigame).IsSealed);
            Assert.IsTrue(timing is IMinigame && hold is IMinigame && click is IMinigame && tell is IMinigame);
            Assert.AreNotSame(timing, MinigameFactory.Create(MinigameTemplate.TimingBar), "Create allocates a new instance each call");
        }

        [Test]
        public void Factory_CreateDef_MatchesTemplate_ForAllDefs()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                switch (def.Template)
                {
                    case MinigameTemplate.TimingBar: Assert.IsTrue(mg is TimingBarMinigame, def.Id); break;
                    case MinigameTemplate.HoldFill: Assert.IsTrue(mg is HoldFillMinigame, def.Id); break;
                    case MinigameTemplate.ClickSort: Assert.IsTrue(mg is ClickSortMinigame, def.Id); break;
                    case MinigameTemplate.SpotTheTell: Assert.IsTrue(mg is SpotTheTellMinigame, def.Id); break;
                    default: Assert.Fail(def.Id + " unknown template"); break;
                }
                Assert.IsFalse(mg.IsRunning, def.Id + " starts idle");
                Assert.IsFalse(mg.IsFinished, def.Id + " starts unfinished");
                Assert.IsNull(mg.Def, def.Id + " has no def before Begin");
            }
        }

        [Test]
        public void Factory_NullDef_ThrowsArgumentNull_AndUnknownTemplateThrows()
        {
            Assert.Throws<ArgumentNullException>(delegate { MinigameFactory.Create((MinigameDef)null); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { MinigameFactory.Create((MinigameTemplate)99); });
            Assert.Throws<ArgumentOutOfRangeException>(delegate { MinigameFactory.Create((MinigameTemplate)(-1)); });
        }

        // ------------------------------------------------------------------ lifecycle guards

        [Test]
        public void FreshInstance_BeforeBegin_SnapshotAndResultAreIdle()
        {
            IMinigame mg = MinigameFactory.Create(MinigameTemplate.ClickSort);
            Assert.IsNull(mg.Def);
            Assert.IsFalse(mg.IsRunning);
            Assert.IsFalse(mg.IsFinished);
            MinigameSnapshot s = mg.Snapshot;
            Assert.IsFalse(s.Running);
            Assert.IsFalse(s.Finished);
            Assert.AreEqual(0f, s.ElapsedSeconds, 1e-6f);
            Assert.AreEqual(0f, s.TimeRemaining, 1e-6f);
            Assert.AreEqual(0, s.Round);
            Assert.AreEqual(0, s.Rounds);
            Assert.AreEqual(-1, s.ActiveIndex);
            Assert.AreEqual(0, s.ItemCount);
            Assert.AreEqual(0, s.Tell);
            Assert.AreEqual(0f, s.Progress, 1e-6f);
            Assert.IsFalse(s.InBand);
            MinigameResult r = mg.Result;
            Assert.IsNull(r.DefId);
            Assert.AreEqual(0f, r.Quality, 1e-6f);
            Assert.IsFalse(r.Success);
            Assert.IsFalse(r.Cancelled);
            Assert.IsFalse(r.IsDecided);
        }

        [Test]
        public void Begin_NullDef_IsNoOp_AndLeavesStateUntouched()
        {
            IMinigame mg = Start("still_pressure", 1);
            mg.Tick(0.25f);
            string before = Dump(mg);
            MinigameDef kept = mg.Def;
            mg.Begin(null, 9);
            Assert.AreSame(kept, mg.Def, "null def must not replace the def");
            Assert.IsTrue(mg.IsRunning, "null def must not stop the running game");
            Assert.AreEqual(before, Dump(mg), "null def is a no-op");

            IMinigame idle = MinigameFactory.Create(MinigameTemplate.HoldFill);
            idle.Begin(null, 9);
            Assert.IsFalse(idle.IsRunning);
            Assert.IsFalse(idle.IsFinished);
            Assert.IsNull(idle.Def);
        }

        [Test]
        public void AllTemplates_BeforeBegin_InputsTickAndCancelAreNoOps()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = MinigameFactory.Create(AllTemplates[t]);
                string before = Dump(mg);
                mg.PrimaryPress();
                mg.PrimaryRelease();
                mg.Select(0);
                mg.Select(1);
                mg.Select(3);
                mg.Tick(0.1f);
                mg.Tick(1f);
                mg.Cancel();
                Assert.AreEqual(before, Dump(mg), AllTemplates[t] + ": inputs before Begin must be no-ops");
                Assert.IsFalse(mg.IsRunning, AllTemplates[t].ToString());
                Assert.IsFalse(mg.IsFinished, AllTemplates[t] + ": Cancel before Begin is a no-op");
            }
        }

        // ------------------------------------------------------------------ TimingBar

        [Test]
        public void TimingBar_PerfectPlay_IsQualityOne_Success()
        {
            string[] ids = { "still_pressure", "slot_rig", "dice_switch", "foil_rip", "shakedown", "warning_knock" };
            for (int i = 0; i < ids.Length; i++)
            {
                MinigameDef def = Def(ids[i]);
                IMinigame mg = Start(def.Id, 7);
                PlayPerfectTimingBar(mg);
                MinigameResult r = mg.Result;
                Assert.AreEqual(def.Id, r.DefId);
                Assert.AreEqual(1f, r.Quality, 1e-4f, def.Id + " perfect quality");
                Assert.IsTrue(r.Success, def.Id + " success");
                Assert.IsFalse(r.Cancelled, def.Id);
                Assert.IsTrue(r.IsDecided, def.Id);
                Assert.AreEqual(def.Rounds, r.PerfectRounds, def.Id + " perfect rounds");
                Assert.AreEqual(0, r.FailedRounds, def.Id + " failed rounds");
                Assert.AreEqual(def.HeatRisk, r.HeatRisk, 1e-5f, def.Id + " heat risk");
                Assert.IsTrue(r.ElapsedSeconds > 0f && r.ElapsedSeconds <= mg.Snapshot.Rounds * (2f / def.Speed) + 0.01f, def.Id + " elapsed");
                Assert.IsFalse(mg.IsRunning);
                Assert.IsTrue(mg.IsFinished);
                Assert.IsTrue(mg.Snapshot.Finished);
                Assert.AreEqual(0f, mg.Snapshot.TimeRemaining, 1e-6f);
                Assert.AreEqual(def.Rounds, mg.Snapshot.Round);
                Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f);
            }
        }

        [Test]
        public void TimingBar_AllMiss_Timeout_IsQualityZero_Failure_AllRoundsFailed()
        {
            MinigameDef def = Def("still_pressure");
            IMinigame mg = Start(def.Id, 3);
            TickUntilFinished(mg, 0.25f);
            MinigameResult r = mg.Result;
            Assert.AreEqual(0f, r.Quality, 1e-6f);
            Assert.IsFalse(r.Success);
            Assert.IsFalse(r.Cancelled);
            Assert.IsFalse(r.IsDecided, "a plain failure is neither success nor cancel");
            Assert.AreEqual(0, r.PerfectRounds);
            Assert.AreEqual(def.Rounds, r.FailedRounds);
            Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f);
            // Window = max(0.9, 2 / 1.05) = 1.90476 s; 4 rounds -> 7.619 s.
            Assert.AreEqual(def.Rounds * (2f / def.Speed), r.ElapsedSeconds, 1e-3f, "elapsed runs the full windows");
            Assert.AreEqual(0f, mg.Snapshot.TimeRemaining, 1e-6f);
        }

        [Test]
        public void TimingBar_PressOutsideBand_ScoresPartialQuality()
        {
            MinigameDef def = Def("warning_knock"); // R1, centre 0.5, half-width 0.09, speed 1.0, window 2.0 s
            IMinigame mg = Start(def.Id, 1);
            Assert.IsFalse(mg.Snapshot.InBand);
            mg.Tick(0.25f); // needle 0.25, dist 0.25 -> 1 - (0.25-0.09)/0.40 = 0.6 -> * 0.6 = 0.36
            Assert.AreEqual(0.25f, mg.Snapshot.Progress, 1e-4f, "needle after 0.25 s at speed 1.0");
            Assert.IsFalse(mg.Snapshot.InBand);
            mg.PrimaryPress();
            MinigameResult r = mg.Result;
            Assert.AreEqual(0.36f, r.Quality, 1e-3f, "near-miss formula: clamp01(1 - (dist - hw)/0.40) * 0.6");
            Assert.AreEqual(0.36f, mg.Snapshot.LastRoundQuality, 1e-3f);
            Assert.IsFalse(r.Success, "0.36 is below the 0.5 threshold");
            Assert.AreEqual(0, r.PerfectRounds);
            Assert.AreEqual(0, r.FailedRounds, "a partial hit is not a failed (zero) round");
            Assert.AreEqual(0.25f, r.ElapsedSeconds, 1e-4f, "pressing ends the run at the press time");

            // Far miss: needle 0.95 -> dist 0.45 -> 1 - (0.45-0.09)/0.40 = 0.1 -> 0.06.
            IMinigame far = Start(def.Id, 1);
            far.Tick(0.25f);
            far.Tick(0.25f);
            far.Tick(0.25f);
            far.Tick(0.2f); // elapsed 0.95
            Assert.AreEqual(0.95f, far.Snapshot.Progress, 1e-4f);
            far.PrimaryPress();
            Assert.AreEqual(0.06f, far.Result.Quality, 1e-3f);
            Assert.AreEqual(0, far.Result.FailedRounds, "0.06 is still above zero");
        }

        [Test]
        public void TimingBar_RoundOneBandIsDefCentre_LaterRoundsInRange()
        {
            MinigameDef def = Def("still_pressure");
            IMinigame mg = Start(def.Id, 11);
            Assert.AreEqual(1, mg.Snapshot.Round);
            Assert.AreEqual(def.BandCenter, mg.Snapshot.BandCenter, 1e-5f, "round 1 uses def.BandCenter");
            Assert.AreEqual(def.BandHalfWidth, mg.Snapshot.BandHalfWidth, 1e-5f);
            List<float> centres = TimingBarCentres(def.Id, 11);
            Assert.AreEqual(4, centres.Count);
            Assert.AreEqual(def.BandCenter, centres[0], 1e-5f);
            for (int i = 1; i < centres.Count; i++)
            {
                Assert.IsTrue(centres[i] >= 0.3f && centres[i] <= 0.7f, "round " + (i + 1) + " centre " + centres[i]);
            }
        }

        [Test]
        public void TimingBar_SameSeed_SameBandCentres_AndDifferentSeedDiffers()
        {
            List<float> a = TimingBarCentres("still_pressure", 11);
            List<float> b = TimingBarCentres("still_pressure", 11);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i], b[i], 1e-6f, "same seed, same round " + (i + 1) + " centre");

            HashSet<string> distinct = new HashSet<string>();
            for (int seed = 1; seed <= 10; seed++)
            {
                List<float> c = TimingBarCentres("still_pressure", seed);
                string key = "";
                for (int i = 0; i < c.Count; i++) key += c[i].ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ";";
                distinct.Add(key);
            }
            Assert.IsTrue(distinct.Count >= 2, "different seeds must produce different band centre sequences");
        }

        [Test]
        public void TimingBar_NeedlePingPongs_AndSnapshotInBandMatchesBand()
        {
            MinigameDef def = Def("slot_rig"); // speed 1.1 -> window 1.818 s, centre 0.5, hw 0.10
            IMinigame mg = Start(def.Id, 5);
            float peak = 0f;
            bool sawInBand = false;
            bool sawOutOfBand = true;
            float last = 0f;
            int guard = 0;
            while (mg.IsRunning && guard++ < 1000)
            {
                MinigameSnapshot s = mg.Snapshot;
                Assert.IsTrue(s.Progress >= 0f && s.Progress <= 1f, "needle stays in 0..1");
                Assert.AreEqual(Math.Abs(s.Progress - s.BandCenter) <= s.BandHalfWidth, s.InBand, "InBand == |Progress - BandCenter| <= BandHalfWidth");
                if (s.Progress > peak) peak = s.Progress;
                if (s.InBand) sawInBand = true;
                last = s.Progress;
                mg.Tick(0.05f);
            }
            Assert.IsTrue(peak >= 0.95f, "needle reaches near 1.0, peaked at " + peak);
            Assert.IsTrue(sawInBand, "needle crosses the band on the way up or down");
            Assert.IsTrue(sawOutOfBand);
            Assert.IsTrue(mg.IsFinished, "the window expires without a press");
            Assert.IsTrue(last >= 0f && last <= 1f);
        }

        [Test]
        public void TimingBar_PressAdvancesRound_AndRestartsNeedleAtZero()
        {
            MinigameDef def = Def("still_pressure");
            IMinigame mg = Start(def.Id, 3);
            float window = 2f / def.Speed;
            int guard = 0;
            while (!mg.Snapshot.InBand && guard++ < 1000) mg.Tick(0.01f);
            Assert.IsTrue(mg.Snapshot.InBand);
            float pressedAt = mg.Snapshot.ElapsedSeconds;
            mg.PrimaryPress();
            Assert.IsTrue(mg.IsRunning);
            Assert.AreEqual(2, mg.Snapshot.Round);
            Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f);
            Assert.AreEqual(0f, mg.Snapshot.Progress, 1e-6f, "the next round starts with the needle at 0");
            Assert.AreEqual(window, mg.Snapshot.ElapsedSeconds, 1e-4f, "the timeline jumps to the next round boundary");
            Assert.IsTrue(pressedAt < window);
            Assert.AreEqual(-1, mg.Snapshot.ActiveIndex);
            Assert.AreEqual(0, mg.Snapshot.ItemCount);
            Assert.AreEqual(0, mg.Snapshot.Tell);
        }

        // ------------------------------------------------------------------ HoldFill

        [Test]
        public void HoldFill_PerfectPlay_IsQualityOne_Success()
        {
            string[] ids = { "mash_pour", "bottle_fill", "mood_dimmer" };
            for (int i = 0; i < ids.Length; i++)
            {
                MinigameDef def = Def(ids[i]);
                IMinigame mg = Start(def.Id, 21);
                PlayPerfectHoldFill(mg);
                MinigameResult r = mg.Result;
                Assert.AreEqual(def.Id, r.DefId);
                Assert.AreEqual(1f, r.Quality, 1e-4f, def.Id + " perfect quality");
                Assert.IsTrue(r.Success, def.Id);
                Assert.IsFalse(r.Cancelled, def.Id);
                Assert.AreEqual(def.Rounds, r.PerfectRounds, def.Id + " perfect rounds");
                Assert.AreEqual(0, r.FailedRounds, def.Id);
                Assert.AreEqual(def.HeatRisk, r.HeatRisk, 1e-5f);
                Assert.IsTrue(r.ElapsedSeconds > 0f && r.ElapsedSeconds <= def.DurationSeconds + 0.01f, def.Id + " elapsed within the hard limit");
                Assert.IsTrue(mg.IsFinished && !mg.IsRunning);
                Assert.AreEqual(0f, mg.Snapshot.TimeRemaining, 1e-6f);
                Assert.AreEqual(def.Rounds, mg.Snapshot.Round);
                Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f);
            }
        }

        [Test]
        public void HoldFill_UnderFill_QualityFormula()
        {
            MinigameDef def = Def("bribe_fold"); // R1, centre 0.70, half-width 0.08, speed 0.6, 5 s
            IMinigame mg = Start(def.Id, 1);
            mg.PrimaryPress();
            mg.Tick(0.25f);
            mg.Tick(0.25f); // 0.5 s at 0.6/s -> progress 0.30 < low 0.62 -> clamp01(0.30/0.62) * 0.65
            Assert.AreEqual(0.30f, mg.Snapshot.Progress, 1e-4f);
            Assert.IsFalse(mg.Snapshot.InBand);
            mg.PrimaryRelease();
            float expected = (0.30f / (0.70f - 0.08f)) * 0.65f;
            Assert.AreEqual(expected, mg.Result.Quality, 1e-3f, "under-fill formula");
            Assert.AreEqual(expected, mg.Snapshot.LastRoundQuality, 1e-3f);
            Assert.IsFalse(mg.Result.Success, "under-fill at 0.30 is below 0.5");
            Assert.AreEqual(0, mg.Result.FailedRounds, "a positive partial fill is not a failed round");

            // Zero fill: press and release with no time -> quality 0 and a failed round.
            IMinigame zero = Start(def.Id, 1);
            zero.PrimaryPress();
            zero.PrimaryRelease();
            Assert.AreEqual(0f, zero.Result.Quality, 1e-6f);
            Assert.AreEqual(1, zero.Result.FailedRounds);
            Assert.IsFalse(zero.Result.Success);
        }

        [Test]
        public void HoldFill_OverFill_QualityFormula_AndFullOverfillIsZero()
        {
            MinigameDef def = Def("bulk_repack"); // R1, centre 0.72, half-width 0.07 -> high 0.79; speed 0.6, 5 s
            // Partial overfill: 6 ticks x 0.25 s = 1.5 s -> progress 0.90.
            IMinigame mg = Start(def.Id, 1);
            mg.PrimaryPress();
            for (int i = 0; i < 6; i++) mg.Tick(0.25f);
            Assert.AreEqual(0.90f, mg.Snapshot.Progress, 1e-4f);
            Assert.IsFalse(mg.Snapshot.InBand);
            mg.PrimaryRelease();
            float expected = (1f - (0.90f - 0.79f) / (1f - 0.79f)) * 0.5f;
            Assert.AreEqual(expected, mg.Result.Quality, 1e-3f, "over-fill formula");
            Assert.AreEqual(0, mg.Result.FailedRounds, "0.238 is above zero");

            // Full overfill: progress clamps at 1.0 -> quality 0, failed round.
            IMinigame full = Start(def.Id, 1);
            full.PrimaryPress();
            for (int i = 0; i < 8; i++) full.Tick(0.25f); // 2.0 s -> 1.2 -> clamped 1.0
            Assert.AreEqual(1f, full.Snapshot.Progress, 1e-5f, "fill clamps at 1.0");
            full.PrimaryRelease();
            Assert.AreEqual(0f, full.Result.Quality, 1e-6f);
            Assert.AreEqual(1, full.Result.FailedRounds);
            Assert.IsFalse(full.Result.Success);
        }

        [Test]
        public void HoldFill_TimeLimitExpires_UnreleasedRoundsScoreZero()
        {
            MinigameDef def = Def("bottle_fill"); // R2, 8 s hard limit
            IMinigame never = Start(def.Id, 1);
            TickUntilFinished(never, 0.25f);
            Assert.AreEqual(0f, never.Result.Quality, 1e-6f);
            Assert.IsFalse(never.Result.Success);
            Assert.AreEqual(2, never.Result.FailedRounds, "both rounds expire unresolved");
            Assert.AreEqual(0, never.Result.PerfectRounds);
            Assert.AreEqual(8f, never.Result.ElapsedSeconds, 1e-3f, "ends exactly at the hard limit");
            Assert.AreEqual(0f, never.Snapshot.TimeRemaining, 1e-6f);

            // Holding through the limit without releasing also fails every remaining round.
            IMinigame holding = Start(def.Id, 1);
            holding.PrimaryPress();
            TickUntilFinished(holding, 0.25f);
            Assert.AreEqual(0f, holding.Result.Quality, 1e-6f);
            Assert.AreEqual(2, holding.Result.FailedRounds);

            // Round 1 released in band, round 2 left to expire -> quality 0.5 (2 rounds: 1.0 and 0).
            IMinigame half = Start(def.Id, 1);
            half.PrimaryPress();
            int guard = 0;
            while (!half.Snapshot.InBand && guard++ < 100000) half.Tick(0.01f);
            half.PrimaryRelease();
            Assert.IsTrue(half.IsRunning);
            Assert.AreEqual(2, half.Snapshot.Round);
            Assert.AreEqual(0f, half.Snapshot.Progress, 1e-6f, "next round resets the fill");
            TickUntilFinished(half, 0.25f);
            Assert.AreEqual(0.5f, half.Result.Quality, 1e-4f);
            Assert.IsTrue(half.Result.Success, "0.5 meets the success threshold");
            Assert.AreEqual(1, half.Result.PerfectRounds);
            Assert.AreEqual(1, half.Result.FailedRounds);
        }

        [Test]
        public void HoldFill_RepeatedPressAndReleaseWithoutPress_AreIgnored()
        {
            MinigameDef def = Def("mash_pour"); // R1, centre 0.70, half-width 0.10, speed 0.55
            IMinigame mg = Start(def.Id, 1);
            mg.PrimaryRelease(); // no press yet: ignored
            Assert.IsTrue(mg.IsRunning);
            Assert.AreEqual(0f, mg.Snapshot.Progress, 1e-6f);
            mg.PrimaryPress();   // starts holding
            string holding = StateSnapshot.Dump(mg.Snapshot);
            mg.PrimaryPress();   // already holding: ignored
            Assert.AreEqual(holding, StateSnapshot.Dump(mg.Snapshot), "a second press while holding changes nothing");
            mg.Tick(0.25f);      // progress 0.1375 while holding once, not twice
            Assert.AreEqual(0.55f * 0.25f, mg.Snapshot.Progress, 1e-4f, "fills at the def speed (not doubled by the repeat press)");
            mg.PrimaryRelease(); // locks
            Assert.IsTrue(mg.IsFinished);
            Assert.AreEqual((0.1375f / (0.70f - 0.10f)) * 0.65f, mg.Result.Quality, 1e-3f);
            mg.PrimaryRelease(); // after finish / not holding: ignored
            Assert.AreEqual(1, mg.Snapshot.Rounds);
        }

        [Test]
        public void HoldFill_MultiRound_ResetsProgressEachRound()
        {
            MinigameDef def = Def("mood_dimmer"); // R3
            IMinigame mg = Start(def.Id, 4);
            for (int round = 1; round <= 3; round++)
            {
                Assert.AreEqual(round, mg.Snapshot.Round);
                Assert.AreEqual(0f, mg.Snapshot.Progress, 1e-6f, "round " + round + " starts empty");
                mg.PrimaryPress();
                int guard = 0;
                while (!mg.Snapshot.InBand && guard++ < 100000) mg.Tick(0.01f);
                Assert.IsTrue(mg.Snapshot.InBand, "round " + round + " reached the band");
                Assert.IsTrue(mg.Snapshot.Progress >= 0.60f && mg.Snapshot.Progress <= 0.79f, "in band between low and high");
                mg.PrimaryRelease();
                Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-5f);
            }
            Assert.IsTrue(mg.IsFinished);
            Assert.AreEqual(1f, mg.Result.Quality, 1e-4f);
            Assert.AreEqual(3, mg.Result.PerfectRounds);
        }

        [Test]
        public void HoldFill_Snapshot_ReportsBandInBandAndRound()
        {
            MinigameDef def = Def("mash_pour");
            IMinigame mg = Start(def.Id, 1);
            MinigameSnapshot s = mg.Snapshot;
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(1, s.Rounds);
            Assert.AreEqual(0.70f, s.BandCenter, 1e-5f);
            Assert.AreEqual(0.10f, s.BandHalfWidth, 1e-5f);
            Assert.AreEqual(0f, s.Progress, 1e-6f);
            Assert.IsFalse(s.InBand);
            Assert.AreEqual(-1, s.ActiveIndex);
            Assert.AreEqual(0, s.ItemCount);
            Assert.AreEqual(0, s.Tell);

            mg.PrimaryPress();
            mg.Tick(0.01f);
            while (mg.Snapshot.Progress < 0.60f) mg.Tick(0.01f);
            Assert.IsTrue(mg.Snapshot.InBand, "0.60 is the low edge of 0.70 +/- 0.10");
            while (mg.Snapshot.Progress <= 0.80f) mg.Tick(0.01f);
            Assert.IsFalse(mg.Snapshot.InBand, "above 0.80 is out of band");
        }

        // ------------------------------------------------------------------ ClickSort

        [Test]
        public void ClickSort_PerfectPlay_IsQualityOne_Success()
        {
            string[] ids = { "crate_pack", "soil_tamp", "leaf_trim", "card_stack", "chip_skim", "envelope_collect", "counter_distraction", "panic_clear" };
            for (int i = 0; i < ids.Length; i++)
            {
                MinigameDef def = Def(ids[i]);
                IMinigame mg = Start(def.Id, 17);
                PlayPerfectClickSort(mg);
                MinigameResult r = mg.Result;
                Assert.AreEqual(def.Id, r.DefId);
                Assert.AreEqual(1f, r.Quality, 1e-4f, def.Id + " perfect quality");
                Assert.IsTrue(r.Success, def.Id);
                Assert.AreEqual(def.Rounds, r.PerfectRounds, def.Id + " perfect rounds");
                Assert.AreEqual(0, r.FailedRounds, def.Id);
                Assert.AreEqual(def.ItemCount, mg.Snapshot.ItemCount, def.Id + " item count");
                Assert.AreEqual(def.Rounds, mg.Snapshot.Rounds, def.Id + " round count");
                Assert.AreEqual(def.Rounds, mg.Snapshot.Round, def.Id + " ends on the last round");
                Assert.IsTrue(r.ElapsedSeconds >= 0f && r.ElapsedSeconds <= def.DurationSeconds + 0.01f, def.Id + " elapsed");
                Assert.AreEqual(def.HeatRisk, r.HeatRisk, 1e-5f);
            }
        }

        [Test]
        public void ClickSort_SelectActiveIndex_IsCorrect_AndPrimaryPressPicksActive()
        {
            MinigameDef def = Def("soil_tamp"); // 4 slots, 4 picks, 6 s -> 1.5 s window
            IMinigame mg = Start(def.Id, 5);
            int first = mg.Snapshot.ActiveIndex;
            Assert.IsTrue(first >= 0 && first < 4, "ActiveIndex is a valid slot");
            mg.Select(first);
            Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f, "Select(ActiveIndex) at t=0 is perfect");
            Assert.AreEqual(2, mg.Snapshot.Round);
            int second = mg.Snapshot.ActiveIndex;
            Assert.AreNotEqual(first, second, "no same slot twice in a row");
            mg.PrimaryPress();
            Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f, "PrimaryPress picks ActiveIndex");
            Assert.AreEqual(3, mg.Snapshot.Round);
            mg.Select(mg.Snapshot.ActiveIndex);
            Assert.AreEqual(4, mg.Snapshot.Round);
            mg.Select(mg.Snapshot.ActiveIndex);
            Assert.IsTrue(mg.IsFinished);
            Assert.AreEqual(1f, mg.Result.Quality, 1e-4f);
            Assert.AreEqual(4, mg.Result.PerfectRounds);
        }

        [Test]
        public void ClickSort_WrongSelect_ScoresZero_FailedRound_ThenCorrectRecovers()
        {
            MinigameDef def = Def("soil_tamp"); // 4 slots, 4 picks
            IMinigame mg = Start(def.Id, 5);
            int wrong = (mg.Snapshot.ActiveIndex + 1) % 4;
            mg.Select(wrong);
            Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f);
            Assert.AreEqual(2, mg.Snapshot.Round);
            mg.PrimaryPress();
            mg.PrimaryPress();
            mg.PrimaryPress();
            Assert.IsTrue(mg.IsFinished);
            Assert.AreEqual(0.75f, mg.Result.Quality, 1e-4f, "3 perfect rounds and 1 wrong round -> 0.75");
            Assert.AreEqual(3, mg.Result.PerfectRounds);
            Assert.AreEqual(1, mg.Result.FailedRounds);
            Assert.IsTrue(mg.Result.Success);
        }

        [Test]
        public void ClickSort_OutOfRangeSelect_IsIgnored()
        {
            IMinigame mg = Start("soil_tamp", 5);
            string before = Dump(mg);
            mg.Select(-1);
            mg.Select(4);
            mg.Select(99);
            Assert.AreEqual(before, Dump(mg), "a select outside 0..ItemCount-1 is ignored");
            Assert.AreEqual(1, mg.Snapshot.Round);
            mg.PrimaryPress();
            Assert.AreEqual(2, mg.Snapshot.Round, "the game still responds to valid input");
        }

        [Test]
        public void ClickSort_PartialCredit_DependsOnRemainingWindowTime()
        {
            MinigameDef def = Def("crate_pack"); // 6 picks, 8 s -> window 8/6
            IMinigame mg = Start(def.Id, 2);
            mg.Tick(0.25f);
            float window = def.DurationSeconds / def.Rounds;
            Assert.AreEqual(0.25f / window, mg.Snapshot.Progress, 1e-4f, "Progress = round time fraction");
            mg.PrimaryPress();
            float expected = 0.75f + 0.25f * (1f - 0.25f / window);
            Assert.AreEqual(expected, mg.Snapshot.LastRoundQuality, 1e-4f, "quality falls with the remaining window");
            Assert.IsTrue(expected < 1f);
            Assert.AreEqual(0, mg.Result.Quality, 1e-6f, "still running: Result is default");
            Assert.AreEqual(0, mg.Result.PerfectRounds, "0.95 is not a perfect round");
        }

        [Test]
        public void ClickSort_Timeout_ScoresZero_FailedRound()
        {
            MinigameDef def = Def("soil_tamp"); // 4 picks, 6 s -> 1.5 s window, 6.0 s total
            IMinigame mg = Start(def.Id, 8);
            TickUntilFinished(mg, 0.25f);
            Assert.AreEqual(0f, mg.Result.Quality, 1e-6f);
            Assert.IsFalse(mg.Result.Success);
            Assert.AreEqual(4, mg.Result.FailedRounds);
            Assert.AreEqual(0, mg.Result.PerfectRounds);
            Assert.AreEqual(6f, mg.Result.ElapsedSeconds, 1e-3f);
            Assert.AreEqual(4, mg.Snapshot.Round);
        }

        [Test]
        public void ClickSort_Sequence_NeverRepeatsTheSameSlotTwiceInARow()
        {
            string[] ids = { "crate_pack", "soil_tamp", "leaf_trim", "card_stack", "chip_skim", "envelope_collect", "counter_distraction", "panic_clear" };
            for (int d = 0; d < ids.Length; d++)
            {
                MinigameDef def = Def(ids[d]);
                for (int seed = 1; seed <= 15; seed++)
                {
                    IMinigame mg = Start(def.Id, seed);
                    int prev = -1;
                    int rounds = 0;
                    while (!mg.IsFinished)
                    {
                        int active = mg.Snapshot.ActiveIndex;
                        Assert.IsTrue(active >= 0 && active < def.ItemCount, def.Id + " seed " + seed + " ActiveIndex " + active);
                        Assert.AreNotEqual(prev, active, def.Id + " seed " + seed + " repeated slot " + active + " on round " + mg.Snapshot.Round);
                        prev = active;
                        rounds++;
                        mg.PrimaryPress();
                    }
                    Assert.AreEqual(def.Rounds, rounds, def.Id + " seed " + seed + " round count");
                }
            }
        }

        [Test]
        public void ClickSort_Snapshot_ReportsActiveIndexItemCountAndTimeFraction()
        {
            MinigameDef def = Def("card_stack"); // 4 slots, 8 picks, 8 s -> 1.0 s window
            IMinigame mg = Start(def.Id, 3);
            MinigameSnapshot s = mg.Snapshot;
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(8, s.Rounds);
            Assert.AreEqual(4, s.ItemCount);
            Assert.IsTrue(s.ActiveIndex >= 0 && s.ActiveIndex < 4);
            Assert.AreEqual(0f, s.Progress, 1e-6f);
            Assert.AreEqual(0f, s.BandCenter, 1e-6f);
            Assert.AreEqual(0f, s.BandHalfWidth, 1e-6f);
            Assert.IsFalse(s.InBand);
            Assert.AreEqual(0, s.Tell);
            mg.Tick(0.25f);
            Assert.AreEqual(0.25f, mg.Snapshot.Progress, 1e-4f);
            mg.Tick(0.25f);
            Assert.AreEqual(0.50f, mg.Snapshot.Progress, 1e-4f);
            mg.Tick(0.25f);
            mg.Tick(0.25f); // 1.0 s -> window expires -> round 2
            Assert.AreEqual(2, mg.Snapshot.Round);
            Assert.AreEqual(0f, mg.Snapshot.Progress, 1e-4f);
            Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f, "the expired round scored 0");
            Assert.IsFalse(mg.Snapshot.InBand, "ClickSort never reports InBand");
        }

        // ------------------------------------------------------------------ SpotTheTell

        [Test]
        public void SpotTheTell_PerfectPlay_IsQualityOne_Success()
        {
            string[] ids = { "jar_burp", "bouncer_check", "tab_split" };
            for (int i = 0; i < ids.Length; i++)
            {
                MinigameDef def = Def(ids[i]);
                IMinigame mg = Start(def.Id, 23);
                PlayPerfectSpotTheTell(mg);
                MinigameResult r = mg.Result;
                Assert.AreEqual(def.Id, r.DefId);
                Assert.AreEqual(1f, r.Quality, 1e-4f, def.Id + " perfect quality");
                Assert.IsTrue(r.Success, def.Id);
                Assert.AreEqual(def.Rounds, r.PerfectRounds, def.Id + " perfect rounds");
                Assert.AreEqual(0, r.FailedRounds, def.Id);
                Assert.AreEqual(def.ItemCount, mg.Snapshot.ItemCount, def.Id);
                Assert.AreEqual(def.Rounds, mg.Snapshot.Rounds, def.Id);
                Assert.AreEqual(def.Rounds, mg.Snapshot.Round, def.Id);
                Assert.IsTrue(r.ElapsedSeconds >= 0f && r.ElapsedSeconds <= def.DurationSeconds + 0.01f, def.Id);
                Assert.AreEqual(def.HeatRisk, r.HeatRisk, 1e-5f);
            }
        }

        [Test]
        public void SpotTheTell_PrimaryPressIsApprove()
        {
            bool foundClean = false;
            bool foundSuspicious = false;
            for (int seed = 1; seed <= 40 && !(foundClean && foundSuspicious); seed++)
            {
                IMinigame mg = Start("jar_burp", seed);
                int tell = mg.Snapshot.Tell;
                if (tell == 0)
                {
                    foundClean = true;
                    mg.PrimaryPress();
                    Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f, "approving a clean item is correct");
                    Assert.AreEqual(2, mg.Snapshot.Round);
                }
                else
                {
                    foundSuspicious = true;
                    mg.PrimaryPress();
                    Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f, "approving a suspicious item is wrong");
                    Assert.AreEqual(2, mg.Snapshot.Round);
                }
                Assert.IsTrue(tell >= 0 && tell <= 2);
            }
            Assert.IsTrue(foundClean, "expected at least one clean item across 40 seeds");
            Assert.IsTrue(foundSuspicious, "expected at least one suspicious item across 40 seeds");
        }

        [Test]
        public void SpotTheTell_WrongDecisions_ScoreZero_FailedRounds()
        {
            MinigameDef def = Def("bouncer_check"); // 5 items, 9 s
            IMinigame mg = Start(def.Id, 6);
            for (int i = 0; i < 5; i++)
            {
                int tell = mg.Snapshot.Tell;
                mg.Select(tell == 0 ? 1 : 0); // always the wrong call
                Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f, "round " + (i + 1));
                if (i < 4) Assert.AreEqual(i + 2, mg.Snapshot.Round, "next item after round " + (i + 1));
                else Assert.AreEqual(5, mg.Snapshot.Round, "finished on the last item");
            }
            Assert.IsTrue(mg.IsFinished);
            Assert.AreEqual(0f, mg.Result.Quality, 1e-6f);
            Assert.IsFalse(mg.Result.Success);
            Assert.AreEqual(5, mg.Result.FailedRounds);
            Assert.AreEqual(0, mg.Result.PerfectRounds);
        }

        [Test]
        public void SpotTheTell_FlagOnSuspicious_IsCorrect_AndFlagOnCleanIsWrong()
        {
            int tested = 0;
            for (int seed = 1; seed <= 40 && tested < 2; seed++)
            {
                IMinigame mg = Start("jar_burp", seed);
                int tell = mg.Snapshot.Tell;
                if (tell > 0)
                {
                    mg.Select(1);
                    Assert.AreEqual(1f, mg.Snapshot.LastRoundQuality, 1e-4f, "flagging a suspicious item is correct");
                    tested++;
                }
                else if (tested == 0)
                {
                    mg.Select(1);
                    Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f, "flagging a clean item is wrong");
                    tested++;
                }
            }
            Assert.IsTrue(tested >= 1, "expected to exercise a flag decision");
        }

        [Test]
        public void SpotTheTell_Timeout_ScoresZero_FailedRounds()
        {
            MinigameDef def = Def("tab_split"); // 4 items, 8 s -> 2 s window
            IMinigame mg = Start(def.Id, 2);
            TickUntilFinished(mg, 0.25f);
            Assert.AreEqual(0f, mg.Result.Quality, 1e-6f);
            Assert.IsFalse(mg.Result.Success);
            Assert.AreEqual(4, mg.Result.FailedRounds);
            Assert.AreEqual(0, mg.Result.PerfectRounds);
            Assert.AreEqual(8f, mg.Result.ElapsedSeconds, 1e-3f);
            Assert.AreEqual(4, mg.Snapshot.Round);
        }

        [Test]
        public void SpotTheTell_SelectOtherIndex_IsIgnored()
        {
            IMinigame mg = Start("jar_burp", 3);
            string before = Dump(mg);
            mg.Select(2);
            mg.Select(-1);
            mg.Select(99);
            Assert.AreEqual(before, Dump(mg), "only 0 (approve) and 1 (flag) are decisions");
            Assert.AreEqual(1, mg.Snapshot.Round);
        }

        [Test]
        public void SpotTheTell_Tells_AreZeroOneOrTwo_WithAboutSixtyPercentClean()
        {
            MinigameDef def = Def("bouncer_check"); // 5 items per run
            int clean = 0, cat1 = 0, cat2 = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                List<int> tells = TellsOf(def.Id, seed);
                for (int i = 0; i < tells.Count; i++)
                {
                    if (tells[i] == 0) clean++;
                    else if (tells[i] == 1) cat1++;
                    else if (tells[i] == 2) cat2++;
                    else Assert.Fail("tell outside 0..2: " + tells[i]);
                }
            }
            int total = clean + cat1 + cat2;
            Assert.AreEqual(1000, total);
            float cleanFraction = clean / (float)total;
            Assert.IsTrue(cleanFraction > 0.50f && cleanFraction < 0.70f, "clean fraction ~60%, got " + cleanFraction);
            Assert.IsTrue(cat1 > 0 && cat2 > 0, "both suspicious tell categories occur");
        }

        [Test]
        public void SpotTheTell_SameSeed_SameTells_AndDifferentSeedDiffersForAtLeastOne()
        {
            List<int> a = TellsOf("bouncer_check", 9);
            List<int> b = TellsOf("bouncer_check", 9);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i], b[i], "same seed, same tell " + i);

            HashSet<string> distinct = new HashSet<string>();
            for (int seed = 1; seed <= 10; seed++)
            {
                List<int> tells = TellsOf("bouncer_check", seed);
                string key = "";
                for (int i = 0; i < tells.Count; i++) key += tells[i];
                distinct.Add(key);
            }
            Assert.IsTrue(distinct.Count >= 2, "different seeds must produce different tell sequences");
        }

        [Test]
        public void SpotTheTell_Snapshot_ReportsTellActiveIndexItemCountAndProgress()
        {
            MinigameDef def = Def("jar_burp"); // 4 items, 8 s -> 2 s window
            IMinigame mg = Start(def.Id, 4);
            MinigameSnapshot s = mg.Snapshot;
            Assert.AreEqual(1, s.Round);
            Assert.AreEqual(4, s.Rounds);
            Assert.AreEqual(4, s.ItemCount);
            Assert.AreEqual(0, s.ActiveIndex, "item 0 is judged first");
            Assert.IsTrue(s.Tell >= 0 && s.Tell <= 2);
            Assert.AreEqual(0f, s.Progress, 1e-6f);
            Assert.AreEqual(0f, s.BandCenter, 1e-6f);
            Assert.AreEqual(0f, s.BandHalfWidth, 1e-6f);
            Assert.IsFalse(s.InBand);
            mg.Tick(0.25f);
            mg.Tick(0.25f); // 0.5 s of 2.0 s -> 25%
            Assert.AreEqual(0.25f, mg.Snapshot.Progress, 1e-4f);
            mg.Tick(0.25f);
            mg.Tick(0.25f); // 1.0 s -> 50%
            Assert.AreEqual(0.50f, mg.Snapshot.Progress, 1e-4f);
            mg.Tick(0.25f);
            mg.Tick(0.25f);
            mg.Tick(0.25f);
            mg.Tick(0.25f); // 2.0 s -> window expires -> item 2
            Assert.AreEqual(2, mg.Snapshot.Round);
            Assert.AreEqual(1, mg.Snapshot.ActiveIndex, "second item index = Round - 1");
            Assert.AreEqual(0f, mg.Snapshot.Progress, 1e-4f);
            Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f, "the expired item scored 0");
            Assert.IsFalse(mg.Snapshot.InBand, "SpotTheTell never reports InBand");
        }

        // ------------------------------------------------------------------ common contract

        [Test]
        public void Common_Tick_ZeroNegativeAndNaN_AreIgnored()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = StartTemplate(AllTemplates[t], 1);
                string before = Dump(mg);
                mg.Tick(0f);
                mg.Tick(-0.5f);
                mg.Tick(-100f);
                mg.Tick(float.NaN);
                Assert.AreEqual(before, Dump(mg), AllTemplates[t] + ": dt <= 0 / NaN must not advance");
                Assert.IsTrue(mg.IsRunning);
            }
        }

        [Test]
        public void Common_Tick_ClampsHugeDeltaToQuarterSecond()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                MinigameDef def = null;
                for (int i = 0; i < MinigameCatalog.All.Count; i++)
                {
                    if (MinigameCatalog.All[i].Template == AllTemplates[t]) { def = MinigameCatalog.All[i]; break; }
                }
                IMinigame huge = MinigameFactory.Create(def);
                huge.Begin(def, 1);
                huge.Tick(100f);
                IMinigame step = MinigameFactory.Create(def);
                step.Begin(def, 1);
                step.Tick(0.25f);
                Assert.AreEqual(0.25f, huge.Snapshot.ElapsedSeconds, 1e-5f, AllTemplates[t] + ": huge dt clamps to 0.25 s");
                Assert.AreEqual(Dump(step), Dump(huge), AllTemplates[t] + ": Tick(100) == Tick(0.25)");
                Assert.IsTrue(huge.IsRunning, AllTemplates[t] + ": one clamped tick does not end the game");

                IMinigame over = MinigameFactory.Create(def);
                over.Begin(def, 1);
                over.Tick(0.3f);
                Assert.AreEqual(0.25f, over.Snapshot.ElapsedSeconds, 1e-5f, AllTemplates[t] + ": 0.3 clamps to 0.25");
            }
        }

        [Test]
        public void Common_TickAfterFinish_IsNoOp()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = StartTemplate(AllTemplates[t], 1);
                TickUntilFinished(mg, 0.25f);
                string after = Dump(mg);
                mg.Tick(0.25f);
                mg.Tick(10f);
                mg.PrimaryPress();
                mg.PrimaryRelease();
                mg.Select(0);
                Assert.AreEqual(after, Dump(mg), AllTemplates[t] + ": everything after finish is a no-op");
                Assert.IsTrue(mg.IsFinished);
                Assert.IsFalse(mg.IsRunning);
            }
        }

        [Test]
        public void Common_Cancel_SetsFinishedCancelledQualityZero()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = StartTemplate(AllTemplates[t], 2);
                mg.Tick(0.25f);
                MinigameSnapshot before = mg.Snapshot;
                mg.Cancel();
                MinigameResult r = mg.Result;
                Assert.IsTrue(mg.IsFinished, AllTemplates[t] + ": Cancel finishes the run");
                Assert.IsFalse(mg.IsRunning, AllTemplates[t].ToString());
                Assert.IsTrue(r.Cancelled, AllTemplates[t] + ": Cancelled");
                Assert.AreEqual(0f, r.Quality, 1e-6f, AllTemplates[t] + ": cancelled quality is 0");
                Assert.IsFalse(r.Success, AllTemplates[t].ToString());
                Assert.AreEqual(mg.Def.Id, r.DefId, AllTemplates[t].ToString());
                Assert.AreEqual(mg.Def.HeatRisk, r.HeatRisk, 1e-5f, AllTemplates[t].ToString());
                Assert.AreEqual(before.ElapsedSeconds, r.ElapsedSeconds, 1e-5f, AllTemplates[t] + ": ElapsedSeconds is the time played before Cancel");
                Assert.IsTrue(mg.Snapshot.Finished, AllTemplates[t].ToString());
                Assert.IsFalse(mg.Snapshot.Running, AllTemplates[t].ToString());
                Assert.AreEqual(0f, mg.Snapshot.TimeRemaining, 1e-6f, AllTemplates[t] + ": cancelled run has no time left");
            }

            // Cancel after a perfect round still reports Quality 0 (but keeps the round bookkeeping).
            IMinigame timing = Start("still_pressure", 3);
            int guard = 0;
            while (!timing.Snapshot.InBand && guard++ < 1000) timing.Tick(0.01f);
            timing.PrimaryPress(); // round 1: perfect
            timing.Tick(0.1f);
            float elapsed = timing.Snapshot.ElapsedSeconds;
            timing.Cancel();
            Assert.AreEqual(0f, timing.Result.Quality, 1e-6f);
            Assert.IsTrue(timing.Result.Cancelled);
            Assert.AreEqual(1, timing.Result.PerfectRounds, "round bookkeeping before the cancel is kept");
            Assert.AreEqual(elapsed, timing.Result.ElapsedSeconds, 1e-4f);
        }

        [Test]
        public void Common_Cancel_AfterFinish_IsNoOp()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = StartTemplate(AllTemplates[t], 3);
                TickUntilFinished(mg, 0.25f);
                string after = Dump(mg);
                mg.Cancel();
                Assert.AreEqual(after, Dump(mg), AllTemplates[t] + ": Cancel after a natural finish must not mark it cancelled");
                Assert.IsFalse(mg.Result.Cancelled);
            }
        }

        [Test]
        public void Common_Begin_ResetsStateAndIsReusable()
        {
            MinigameDef def = Def("still_pressure");

            IMinigame fresh = MinigameFactory.Create(def);
            fresh.Begin(def, 5);

            IMinigame mg = MinigameFactory.Create(def);
            mg.Begin(def, 5);
            mg.Tick(0.3f);
            mg.PrimaryPress();
            mg.Tick(0.5f);
            Assert.IsTrue(mg.IsRunning);
            Assert.AreNotEqual(StateSnapshot.Dump(fresh.Snapshot), StateSnapshot.Dump(mg.Snapshot));

            mg.Begin(def, 5); // restart mid-run
            Assert.AreSame(def, mg.Def);
            Assert.IsTrue(mg.IsRunning);
            Assert.IsFalse(mg.IsFinished);
            Assert.AreEqual(StateSnapshot.Dump(fresh.Snapshot), StateSnapshot.Dump(mg.Snapshot), "Begin resets the snapshot");
            Assert.AreEqual(StateSnapshot.Dump(fresh.Result), StateSnapshot.Dump(mg.Result), "Begin resets the result");

            PlayPerfectTimingBar(fresh);
            PlayPerfectTimingBar(mg);
            Assert.AreEqual(StateSnapshot.Dump(fresh.Result), StateSnapshot.Dump(mg.Result), "same def+seed replays identically after a restart");

            mg.Begin(def, 5); // restart after a finish
            Assert.AreEqual(0f, mg.Snapshot.ElapsedSeconds, 1e-6f);
            Assert.AreEqual(1, mg.Snapshot.Round);
            Assert.AreEqual(0f, mg.Snapshot.LastRoundQuality, 1e-6f);
            Assert.IsNull(mg.Result.DefId, "Result is cleared until the next finish");
            Assert.IsFalse(mg.Result.Success);
        }

        [Test]
        public void Common_ResultIsFilledOnlyOnFinish()
        {
            IMinigame mg = Start("mash_pour", 1);
            mg.PrimaryPress();
            int guard = 0;
            while (!mg.Snapshot.InBand && guard++ < 100000) mg.Tick(0.01f);
            Assert.IsTrue(mg.Snapshot.InBand, "reached the band");
            Assert.IsTrue(mg.IsRunning);
            Assert.IsNull(mg.Result.DefId, "Result stays default while running");
            Assert.AreEqual(0f, mg.Result.Quality, 1e-6f);
            mg.PrimaryRelease();
            Assert.AreEqual("mash_pour", mg.Result.DefId);
            Assert.IsTrue(mg.Result.Success, "in band -> 1.0");
            Assert.IsFalse(mg.Result.Cancelled);
            Assert.IsTrue(mg.Result.IsDecided);
            Assert.AreEqual(mg.Snapshot.ElapsedSeconds, mg.Result.ElapsedSeconds, 1e-5f);
            Assert.AreEqual(mg.Snapshot.LastRoundQuality, mg.Result.Quality, 1e-5f, "single-round quality == last round quality");
            Assert.AreEqual(0.3f, mg.Result.HeatRisk, 1e-5f);
        }

        [Test]
        public void Common_TimeRemaining_IsMonotonicNonIncreasing_Idle()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                mg.Begin(def, 1);
                float prev = mg.Snapshot.TimeRemaining;
                Assert.IsTrue(prev > 0f, def.Id + ": TimeRemaining starts positive");
                int steps = 0;
                while (!mg.IsFinished && steps++ < 10000)
                {
                    mg.Tick(0.25f);
                    float now = mg.Snapshot.TimeRemaining;
                    Assert.IsTrue(now <= prev + 0.0001f, def.Id + ": TimeRemaining must not increase (" + prev + " -> " + now + ")");
                    Assert.IsTrue(now >= 0f, def.Id + ": TimeRemaining never negative");
                    prev = now;
                }
                Assert.IsTrue(mg.IsFinished, def.Id);
                Assert.AreEqual(0f, prev, 1e-6f, def.Id + ": TimeRemaining ends at 0");
            }
        }

        [Test]
        public void Common_TimeRemaining_IsMonotonicNonIncreasing_PerfectPlay()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                mg.Begin(def, 9);
                float prev = mg.Snapshot.TimeRemaining;
                Assert.IsTrue(prev > 0f, def.Id);
                int steps = 0;
                while (!mg.IsFinished && steps++ < 200000)
                {
                    MinigameSnapshot s = mg.Snapshot;
                    switch (def.Template)
                    {
                        case MinigameTemplate.TimingBar:
                            if (s.InBand) mg.PrimaryPress(); else mg.Tick(0.05f);
                            break;
                        case MinigameTemplate.HoldFill:
                            mg.PrimaryPress();
                            if (!mg.IsFinished && !mg.Snapshot.InBand) mg.Tick(0.05f);
                            else if (!mg.IsFinished) mg.PrimaryRelease();
                            break;
                        case MinigameTemplate.ClickSort:
                            mg.PrimaryPress();
                            break;
                        case MinigameTemplate.SpotTheTell:
                            if (s.Tell == 0) mg.PrimaryPress(); else mg.Select(1);
                            break;
                    }
                    float now = mg.Snapshot.TimeRemaining;
                    Assert.IsTrue(now <= prev + 0.0001f, def.Id + ": TimeRemaining must not increase on a playing step");
                    Assert.IsTrue(now >= 0f, def.Id);
                    prev = now;
                }
                Assert.IsTrue(mg.IsFinished, def.Id);
                Assert.IsTrue(mg.Result.Success, def.Id + ": perfect play succeeds");
            }
        }

        [Test]
        public void Common_InBand_MatchesBandFormula_AllDefs()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                mg.Begin(def, 4);
                for (int step = 0; step < 10 && !mg.IsFinished; step++)
                {
                    MinigameSnapshot s = mg.Snapshot;
                    bool usesBand = def.Template == MinigameTemplate.TimingBar || def.Template == MinigameTemplate.HoldFill;
                    if (usesBand)
                    {
                        bool expected = Math.Abs(s.Progress - s.BandCenter) <= s.BandHalfWidth;
                        Assert.AreEqual(expected, s.InBand, def.Id + ": InBand == |Progress - BandCenter| <= BandHalfWidth");
                        Assert.IsTrue(s.BandHalfWidth > 0f, def.Id + ": TimingBar/HoldFill report their band");
                    }
                    else
                    {
                        Assert.AreEqual(0f, s.BandCenter, 1e-6f, def.Id + ": no band for click/tell templates");
                        Assert.AreEqual(0f, s.BandHalfWidth, 1e-6f, def.Id + ": no band width for click/tell templates");
                        Assert.IsFalse(s.InBand, def.Id + ": click/tell never report InBand");
                    }
                    mg.Tick(0.1f);
                }
            }
        }

        // ------------------------------------------------------------------ whole-catalogue sweeps

        [Test]
        public void EveryDef_PerfectPlay_ReachesQualityOneSuccess()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                mg.Begin(def, 12345);
                int rounds = mg.Snapshot.Rounds;
                Assert.IsTrue(rounds >= def.Rounds || def.Template == MinigameTemplate.SpotTheTell, def.Id + " round count");
                PlayPerfect(mg);
                MinigameResult r = mg.Result;
                Assert.IsTrue(r.Success, def.Id + ": perfect play must succeed");
                Assert.AreEqual(1f, r.Quality, 1e-3f, def.Id + ": perfect play quality");
                Assert.AreEqual(rounds, r.PerfectRounds, def.Id + ": every round perfect");
                Assert.AreEqual(0, r.FailedRounds, def.Id + ": no failed rounds");
                Assert.AreEqual(def.Id, r.DefId, def.Id);
                Assert.AreEqual(def.HeatRisk, r.HeatRisk, 1e-5f, def.Id);
                Assert.IsFalse(r.Cancelled, def.Id);
            }
        }

        [Test]
        public void EveryDef_IdleReachesFailureZeroQuality_AllRoundsFailed()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame mg = MinigameFactory.Create(def);
                mg.Begin(def, 777);
                int rounds = mg.Snapshot.Rounds;
                Assert.IsTrue(rounds >= 1, def.Id);
                TickUntilFinished(mg, 0.25f);
                MinigameResult r = mg.Result;
                Assert.AreEqual(0f, r.Quality, 1e-6f, def.Id + ": no input scores 0");
                Assert.IsFalse(r.Success, def.Id);
                Assert.IsFalse(r.Cancelled, def.Id);
                Assert.AreEqual(rounds, r.FailedRounds, def.Id + ": every round failed");
                Assert.AreEqual(0, r.PerfectRounds, def.Id);
                Assert.AreEqual(def.Id, r.DefId, def.Id);
                Assert.IsTrue(r.ElapsedSeconds > 0f && r.ElapsedSeconds <= def.DurationSeconds + 40f, def.Id + ": elapsed is sane");
                Assert.IsTrue(mg.IsFinished && !mg.IsRunning, def.Id);
            }
        }

        [Test]
        public void EveryDef_SameSeed_ProducesIdenticalTrajectory()
        {
            for (int i = 0; i < MinigameCatalog.All.Count; i++)
            {
                MinigameDef def = MinigameCatalog.All[i];
                IMinigame a = MinigameFactory.Create(def);
                IMinigame b = MinigameFactory.Create(def);
                a.Begin(def, 4242);
                b.Begin(def, 4242);
                Assert.AreEqual(Dump(a), Dump(b), def.Id + ": same Begin state");
                int steps = 0;
                while (!a.IsFinished && steps++ < 200000)
                {
                    ScriptStep(a);
                    ScriptStep(b);
                    Assert.AreEqual(Dump(a), Dump(b), def.Id + ": trajectories diverge at step " + steps);
                }
                Assert.IsTrue(a.IsFinished, def.Id);
                Assert.AreEqual(Dump(a), Dump(b), def.Id + ": final snapshot + result identical");
            }
        }

        /// <summary>A fixed, snapshot-driven input script used by the determinism sweep (same snapshot -> same input).</summary>
        private static void ScriptStep(IMinigame mg)
        {
            MinigameSnapshot s = mg.Snapshot;
            switch (mg.Def.Template)
            {
                case MinigameTemplate.TimingBar:
                    if (s.InBand) mg.PrimaryPress();
                    else
                    {
                        mg.Tick(0.07f);
                        if (s.Round % 2 == 0 && s.Progress > 0.8f) mg.PrimaryPress();
                    }
                    break;
                case MinigameTemplate.HoldFill:
                    if (s.Progress == 0f) mg.PrimaryPress();
                    mg.Tick(0.07f);
                    if (mg.Snapshot.InBand || mg.Snapshot.Progress > 0.85f) mg.PrimaryRelease();
                    break;
                case MinigameTemplate.ClickSort:
                    if (s.Round % 3 == 0) mg.Select((s.ActiveIndex + 1) % s.ItemCount); // deliberate wrong pick
                    else mg.PrimaryPress();
                    break;
                case MinigameTemplate.SpotTheTell:
                    if (s.Tell == 0) mg.PrimaryPress();
                    else mg.Select(mg.Snapshot.Round % 4 == 0 ? 0 : 1); // sometimes wrong
                    break;
            }
        }

        [Test]
        public void Common_SubmitResult_ReturnsTheSameResultAsResult_WithoutMutating()
        {
            for (int t = 0; t < AllTemplates.Length; t++)
            {
                IMinigame mg = StartTemplate(AllTemplates[t], 6);
                Assert.AreEqual(StateSnapshot.Dump(mg.Result), StateSnapshot.Dump(mg.SubmitResult()), AllTemplates[t].ToString() + ": before finish both are the default result");
                TickUntilFinished(mg, 0.25f);
                string resultText = StateSnapshot.Dump(mg.Result);
                MinigameResult submitted = mg.SubmitResult();
                Assert.AreEqual(resultText, StateSnapshot.Dump(submitted), AllTemplates[t].ToString() + ": SubmitResult == Result after finish");
                Assert.AreEqual(mg.Result.DefId, submitted.DefId);
                Assert.AreEqual(mg.Result.Quality, submitted.Quality, 1e-6f);
                Assert.AreEqual(mg.Result.Success, submitted.Success);
                Assert.AreEqual(mg.Result.Cancelled, submitted.Cancelled);
                Assert.AreEqual(mg.Result.FailedRounds, submitted.FailedRounds);
                Assert.AreEqual(mg.Result.PerfectRounds, submitted.PerfectRounds);
                Assert.AreEqual(mg.Result.HeatRisk, submitted.HeatRisk, 1e-6f);
                Assert.AreEqual(mg.Result.ElapsedSeconds, submitted.ElapsedSeconds, 1e-6f);
                Assert.AreEqual(resultText, StateSnapshot.Dump(mg.Result), AllTemplates[t].ToString() + ": SubmitResult must not mutate Result");
            }
        }

        // ------------------------------------------------------------------ MinigameRules

        [Test]
        public void Rules_SuccessThreshold_IsHalf()
        {
            Assert.AreEqual(0.5f, MinigameRules.SuccessThreshold, 1e-6f);
            Assert.AreEqual(1, MinigameRules.MinHeatPenalty);
            Assert.AreEqual(10, MinigameRules.MaxHeatPenalty);
        }

        [Test]
        public void Rules_HeatPenalty_Table()
        {
            Assert.AreEqual(0, MinigameRules.HeatPenalty(new MinigameResult { Success = true, Quality = 0.7f, HeatRisk = 0.9f }), "success -> 0");
            Assert.AreEqual(0, MinigameRules.HeatPenalty(new MinigameResult { Cancelled = true, Quality = 0f, HeatRisk = 1f }), "cancel -> 0");
            Assert.AreEqual(10, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 1f }), "risk 1, miss -> 10");
            Assert.AreEqual(9, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 0.9f }), "risk 0.9, miss -> 9");
            Assert.AreEqual(6, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.3f, HeatRisk = 0.8f }), "0.8 * 5 * 0.7 * 2 = 5.6 -> 6");
            Assert.AreEqual(3, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 0.3f }), "0.3 * 5 * 1 * 2 = 3.0 -> 3");
            Assert.AreEqual(2, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.4f, HeatRisk = 0.2f }), "0.2 * 5 * 0.6 * 2 = 1.2 -> 2");
            Assert.AreEqual(1, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.4f, HeatRisk = 0.1f }), "0.1 * 5 * 0.6 * 2 = 0.6 -> 1");
            Assert.AreEqual(6, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.49f, HeatRisk = 1f }), "5 * 0.51 * 2 = 5.1 -> 6");
            Assert.AreEqual(5, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.5f, HeatRisk = 1f }), "0.5 exactly is a fail flag -> 5 * 0.5 * 2 = 5");
        }

        [Test]
        public void Rules_HeatPenalty_ClampsTo1Through10_AndIsFloatFriendly()
        {
            Assert.AreEqual(1, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 0f }), "zero risk, miss -> clamped up to 1");
            Assert.AreEqual(1, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 0.05f }), "0.5 -> ceil 1");
            Assert.AreEqual(1, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = -1f }), "negative risk clamps to 0 -> min 1");
            Assert.AreEqual(10, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 5f }), "risk above 1 clamps -> 10");
            Assert.AreEqual(10, MinigameRules.HeatPenalty(new MinigameResult { Quality = -1f, HeatRisk = 1f }), "quality below 0 clamps -> 10");
            Assert.AreEqual(0, MinigameRules.HeatPenalty(new MinigameResult { Success = true, Quality = -1f, HeatRisk = 1f }), "success wins even with odd fields");
            // Float representation of 0.3f is slightly above 0.3: the tolerance keeps this at exactly 3.
            Assert.AreEqual(3, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0f, HeatRisk = 0.3f }));
            Assert.AreEqual(3, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.25f, HeatRisk = 0.4f }), "0.4 * 5 * 0.75 * 2 = 3.0 -> 3");
            Assert.AreEqual(5, MinigameRules.HeatPenalty(new MinigameResult { Quality = 0.5f, HeatRisk = 1f }), "5.0 -> 5");
        }

        [Test]
        public void Rules_HeatPenalty_FromRealRuns()
        {
            IMinigame miss = Start("still_pressure", 1); // risk 0.8
            TickUntilFinished(miss, 0.25f);
            Assert.AreEqual(8, MinigameRules.HeatPenalty(miss.Result), "risk 0.8, quality 0 -> 8");

            IMinigame perfect = Start("shakedown", 2); // risk 0.9
            PlayPerfectTimingBar(perfect);
            Assert.AreEqual(0, MinigameRules.HeatPenalty(perfect.Result), "success -> 0");
            Assert.AreEqual(5, MinigameRules.HeatRelief(perfect.Result, 5), "perfect success relieves the full max");

            IMinigame partial = Start("warning_knock", 1); // risk 0.8
            partial.Tick(0.25f);
            partial.PrimaryPress(); // quality 0.36
            float expected = 0.8f * 5f * (1f - 0.36f) * 2f; // 5.12 -> 6
            Assert.AreEqual(6, MinigameRules.HeatPenalty(partial.Result), "0.8 * 5 * 0.64 * 2 = 5.12 -> 6 (got raw " + expected + ")");

            IMinigame cancelled = Start("shakedown", 1);
            cancelled.Cancel();
            Assert.AreEqual(0, MinigameRules.HeatPenalty(cancelled.Result), "cancel -> no Heat");
            Assert.AreEqual(0, MinigameRules.HeatRelief(cancelled.Result, 5), "cancel -> no relief");
        }

        [Test]
        public void Rules_HeatRelief_Table()
        {
            Assert.AreEqual(5, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 1f }, 5), "success 1.0, max 5 -> 5");
            Assert.AreEqual(3, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 0.5f }, 5), "ceil(5 * 0.5) = 3");
            Assert.AreEqual(6, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 0.75f }, 8), "ceil(8 * 0.75) = 6");
            Assert.AreEqual(3, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 0.6f }, 5), "ceil(5 * 0.6) = 3");
            Assert.AreEqual(3, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 1f }, 3), "clamped to maxRelief");
            Assert.AreEqual(8, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 0.8f }, 10), "ceil(10 * 0.8) = 8");
            Assert.AreEqual(1, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 0.5f }, 1), "ceil(1 * 0.5) = 1");
            Assert.AreEqual(0, MinigameRules.HeatRelief(new MinigameResult { Success = false, Quality = 1f }, 5), "failure -> 0");
            Assert.AreEqual(0, MinigameRules.HeatRelief(new MinigameResult { Cancelled = true, Success = false, Quality = 0f }, 5), "cancel -> 0");
            Assert.AreEqual(0, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 1f }, 0), "maxRelief 0 -> 0");
            Assert.AreEqual(0, MinigameRules.HeatRelief(new MinigameResult { Success = true, Quality = 1f }, -3), "negative maxRelief -> 0");
        }

        [Test]
        public void Rules_QualityLabel_Table()
        {
            Assert.AreEqual("MISS", MinigameRules.QualityLabel(0f));
            Assert.AreEqual("MISS", MinigameRules.QualityLabel(-0.2f));
            Assert.AreEqual("MISS", MinigameRules.QualityLabel(0.4999f));
            Assert.AreEqual("OK", MinigameRules.QualityLabel(0.5f));
            Assert.AreEqual("OK", MinigameRules.QualityLabel(0.6f));
            Assert.AreEqual("OK", MinigameRules.QualityLabel(0.79f));
            Assert.AreEqual("GREAT", MinigameRules.QualityLabel(0.8f));
            Assert.AreEqual("GREAT", MinigameRules.QualityLabel(0.9f));
            Assert.AreEqual("GREAT", MinigameRules.QualityLabel(0.94f));
            Assert.AreEqual("GREAT", MinigameRules.QualityLabel(0.9499f));
            Assert.AreEqual("PERFECT", MinigameRules.QualityLabel(0.95f));
            Assert.AreEqual("PERFECT", MinigameRules.QualityLabel(1f));
            Assert.AreEqual("PERFECT", MinigameRules.QualityLabel(1.5f));
            Assert.AreEqual("MISS", MinigameRules.QualityLabel(float.NaN));
        }
    }
}
