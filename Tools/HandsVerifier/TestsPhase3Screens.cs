using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Phase 3 UI (PM T-50 + T-53) — Charter &amp; Evidence Board and Contacts &amp; Web Dossier:
    /// pure CharterBoardFormat / ContactsDossierFormat copy + view-models, and real-Core reads
    /// (GameManager.ReturnTrack 8 strips / 3 heads / 3 proofs, TryForceHead refusals + force with
    /// a leverage token, the seeded 68-contact registry from the real PlayableCharacters /
    /// Nemeses assets, own character friendly, filter counts, detail lines).
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> Phase3ScreenTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("CharterFormat_Copy_Strips_Heads_Proofs_Progress_Ready_Next", CharterFormat_Copy_Strips_Heads_Proofs_Progress_Ready_Next));
            l.Add(T("CharterFormat_ForceFeedback_And_Keys_And_NullSafety", CharterFormat_ForceFeedback_And_Keys_And_NullSafety));
            l.Add(T("CharterBoard_RealCore_ReturnTrack_Heads_Force_Refusals_Ready", CharterBoard_RealCore_ReturnTrack_Heads_Force_Refusals_Ready));
            l.Add(T("ContactsFormat_Statuses_Filters_Pips_Detail_Window_Keys", ContactsFormat_Statuses_Filters_Pips_Detail_Window_Keys));
            l.Add(T("ContactsFormat_BuildView_Counts_Window_Empty_NullSafe", ContactsFormat_BuildView_Counts_Window_Empty_NullSafe));
            l.Add(T("ContactsDossier_RealCore_68_Contacts_Self_Friendly_Filters", ContactsDossier_RealCore_68_Contacts_Self_Friendly_Filters));
            l.Add(T("Phase3Screens_Static_SourceGuards", Phase3Screens_Static_SourceGuards));
            return l;
        }

        // ------------------------------------------------------------------ fixtures

        private static WorldCatalog Phase3LadderCatalog(bool withRealContacts)
        {
            WorldCatalog c = NewCatalog();
            c.cities.Clear();
            c.cities.Add(new CityData { id = "ashford", displayName = "Ashford", sceneName = "City_Ashford", unlockLevel = 1, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "city_b", displayName = "Red Mesa", sceneName = "City_B", unlockLevel = 2, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "millport", displayName = "Millport", sceneName = "City_Millport", unlockLevel = 3, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "st_jude", displayName = "St. Jude Parish", sceneName = "City_St_Jude", unlockLevel = 4, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "timberline", displayName = "Timberline", sceneName = "City_Timberline", unlockLevel = 5, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "cedar_crest", displayName = "Cedar Crest", sceneName = "City_Cedar_Crest", unlockLevel = 6, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "caldera", displayName = "Caldera City", sceneName = "City_Caldera", unlockLevel = 7, startingFactionId = "reds" });
            c.cities.Add(new CityData { id = "new_york", displayName = "New York", sceneName = "City_New_York", unlockLevel = 8, startingFactionId = "reds" });
            if (withRealContacts)
            {
                string root = System.IO.Path.Combine(ScriptsDir, "..", "Data", "Core");
                string[] playableFiles = System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "PlayableCharacters"), "*.asset");
                Array.Sort(playableFiles, StringComparer.Ordinal);
                Dictionary<string, PlayableCharacterData> byId = new Dictionary<string, PlayableCharacterData>(StringComparer.Ordinal);
                for (int i = 0; i < playableFiles.Length; i++)
                {
                    Dictionary<string, string> f = RecipeBenchYaml(playableFiles[i]);
                    string id = YStr(f, "id");
                    if (string.IsNullOrEmpty(id)) continue;
                    PlayableCharacterData p = new PlayableCharacterData();
                    p.id = id;
                    p.displayName = YStr(f, "displayName");
                    p.familyId = YStr(f, "familyId");
                    p.startCityId = YStr(f, "startCityId");
                    p.bondId = YStr(f, "bondId");
                    p.bondDisplayName = YStr(f, "bondDisplayName");
                    p.bondCityId = YStr(f, "bondCityId");
                    p.bondIsPlayable = YInt(f, "bondIsPlayable") != 0;
                    c.playableCharacters.Add(p);
                    byId[id] = p;
                    if (!p.bondIsPlayable && !string.IsNullOrEmpty(p.bondId))
                    {
                        BondCharacterData b = new BondCharacterData();
                        b.id = p.bondId;
                        b.displayName = p.bondDisplayName;
                        b.cityId = p.bondCityId;
                        b.ownedBy = id;
                        c.bondCharacters.Add(b);
                    }
                }
                string[] nemFiles = System.IO.Directory.GetFiles(System.IO.Path.Combine(root, "Nemeses"), "*.asset");
                Array.Sort(nemFiles, StringComparer.Ordinal);
                for (int i = 0; i < nemFiles.Length; i++)
                {
                    Dictionary<string, string> f = RecipeBenchYaml(nemFiles[i]);
                    NemesisData n = new NemesisData();
                    n.id = YStr(f, "id");
                    n.displayName = YStr(f, "displayName");
                    n.homeCityId = YStr(f, "homeCityId");
                    if (!string.IsNullOrEmpty(n.id)) c.nemeses.Add(n);
                }
            }
            return c;
        }

        private static GameManager Phase3NewGame(WorldCatalog catalog, out WorldCatalog used)
        {
            used = catalog;
            GameManager gm = new GameManager(NewConfig(), catalog);
            gm.NewGame();
            SetInstance(gm);
            return gm;
        }

        private static List<CharterStripInput> CharterInputs(ReturnTrackView rt)
        {
            List<CharterStripInput> list = new List<CharterStripInput>();
            for (int i = 0; i < rt.strips.Count; i++)
            {
                ReturnTrackStrip s = rt.strips[i];
                CharterStripInput input = new CharterStripInput();
                input.order = s.order;
                input.cityId = s.cityId;
                input.cityName = s.cityName;
                input.clause = s.clause;
                input.label = s.label;
                input.owned = s.owned;
                list.Add(input);
            }
            return list;
        }

        private static List<CharterHeadInput> CharterHeads(ReturnTrackView rt)
        {
            List<CharterHeadInput> list = new List<CharterHeadInput>();
            for (int i = 0; i < rt.heads.Count; i++)
            {
                ReturnTrackHead h = rt.heads[i];
                CharterHeadInput input = new CharterHeadInput();
                input.id = h.id;
                input.houseId = h.houseId;
                input.name = h.name;
                input.title = h.title;
                input.state = h.state;
                input.witnessed = h.witnessed;
                input.forced = h.forced;
                input.leverageAvailable = h.leverageAvailable;
                list.Add(input);
            }
            return list;
        }

        private static List<CharterProofInput> CharterProofs(ReturnTrackView rt)
        {
            List<CharterProofInput> list = new List<CharterProofInput>();
            for (int i = 0; i < rt.proofs.Count; i++)
            {
                ReturnTrackProof p = rt.proofs[i];
                CharterProofInput input = new CharterProofInput();
                input.id = p.id;
                input.label = p.label;
                input.held = p.held;
                list.Add(input);
            }
            return list;
        }

        private static List<ContactInput> ContactInputs(GameManager gm)
        {
            List<ContactInput> list = new List<ContactInput>();
            IReadOnlyList<ContactState> contacts = gm.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                ContactState c = contacts[i];
                if (c == null) continue;
                ContactInput input = new ContactInput();
                input.contactId = c.contactId;
                input.npcId = c.npcId;
                input.name = c.name;
                input.kind = c.kind;
                input.familyTag = c.familyTag;
                input.cityId = c.cityId;
                CityData city = gm.Catalog != null ? gm.Catalog.FindCity(c.cityId) : null;
                input.cityName = city != null && !string.IsNullOrEmpty(city.displayName) ? city.displayName : c.cityId;
                input.status = c.status;
                input.debt = c.debt;
                input.favor = c.favor;
                input.bondMemory = c.bondMemory;
                input.lastTick = c.lastTick;
                list.Add(input);
            }
            return list;
        }

        private static ContactInput Phase3Contact(string id, string name, string kind, string family, string city, string status, int favor, int debt, int memory)
        {
            ContactInput c = new ContactInput();
            c.contactId = id;
            c.npcId = id;
            c.name = name;
            c.kind = kind;
            c.familyTag = family;
            c.cityId = city.ToLowerInvariant().Replace(" ", "_");
            c.cityName = city;
            c.status = status;
            c.favor = favor;
            c.debt = debt;
            c.bondMemory = memory;
            c.lastTick = 30;
            return c;
        }

        private static CharterStripInput Phase3Strip(int order, string city, string clause, bool owned)
        {
            CharterStripInput s = new CharterStripInput();
            s.order = order;
            s.cityId = city.ToLowerInvariant().Replace(" ", "_");
            s.cityName = city;
            s.clause = clause;
            s.label = city + " \u2014 " + clause;
            s.owned = owned;
            return s;
        }

        private static CharterHeadInput Phase3Head(string id, string house, string name, string title, string state, bool witnessed, bool forced, bool leverage)
        {
            CharterHeadInput h = new CharterHeadInput();
            h.id = id;
            h.houseId = house;
            h.name = name;
            h.title = title;
            h.state = state;
            h.witnessed = witnessed;
            h.forced = forced;
            h.leverageAvailable = leverage;
            return h;
        }

        // ------------------------------------------------------------------ 1. CharterBoardFormat pure

        private static void CharterFormat_Copy_Strips_Heads_Proofs_Progress_Ready_Next()
        {
            Check.Equal("THE CHARTER & THE EVIDENCE", CharterBoardFormat.Title, "title");
            Check.Equal("THE READING", CharterBoardFormat.Kicker, "kicker");
            Check.Equal("CHARTER_Panel", CharterBoardFormat.PanelName, "panel name");
            Check.Equal("THE EIGHT STRIPS", CharterBoardFormat.StripsHeading, "strips heading");
            Check.Equal("THE THREE HEADS", CharterBoardFormat.HeadsHeading, "heads heading");
            Check.Equal("COUNTER-CON", CharterBoardFormat.ProofsHeading, "proofs heading");
            Check.Equal("READY FOR THE READING \u2014 eight strips, three heads.", CharterBoardFormat.ReadyBanner, "ready banner");
            Check.Equal("[W/S] head \u00B7 [F] force with leverage \u00B7 [Esc] close", CharterBoardFormat.Hint, "hint");
            Check.True(CharterBoardFormat.Hint.Length <= 64, "hint <= 64");
            Check.Equal("[F] Force with leverage", CharterBoardFormat.ForcePillLabel, "force pill label");
            Check.Equal("No run active.", CharterBoardFormat.NoRunActive, "No run active.");

            Check.Equal("I", CharterBoardFormat.Roman(1), "roman 1");
            Check.Equal("IV", CharterBoardFormat.Roman(4), "roman 4");
            Check.Equal("VIII", CharterBoardFormat.Roman(8), "roman 8");
            Check.Equal("12", CharterBoardFormat.Roman(12), "roman fallback digits");
            Check.Equal("O'Kane", CharterBoardFormat.HouseTag("okane"), "house okane");
            Check.Equal("Beaumont", CharterBoardFormat.HouseTag("beaumont"), "house beaumont");
            Check.Equal("Halloran", CharterBoardFormat.HouseTag("halloran"), "house halloran");
            Check.Equal("\u2014", CharterBoardFormat.HouseTag(""), "house empty -> dash");

            Check.Equal(CharterHeadState.Standing, CharterBoardFormat.StateOf("standing"), "state standing");
            Check.Equal(CharterHeadState.Leverage, CharterBoardFormat.StateOf("leverage"), "state leverage");
            Check.Equal(CharterHeadState.Hostile, CharterBoardFormat.StateOf("hostile"), "state hostile");
            Check.Equal(CharterHeadState.Seated, CharterBoardFormat.StateOf("seated"), "state seated");
            Check.Equal(CharterHeadState.Seated, CharterBoardFormat.StateOf("nonsense"), "unknown state -> seated");
            Check.Equal("leverage", CharterBoardFormat.StateKey(CharterHeadState.Leverage), "state key leverage");
            Check.Equal("Standing \u2014 witnessed, stands by right.", CharterBoardFormat.StateLine(CharterHeadState.Standing), "state line standing");
            Check.Equal("Forced \u2014 leverage (no witness).", CharterBoardFormat.StateLine(CharterHeadState.Leverage), "state line leverage");
            Check.Equal("Hostile \u2014 her city is held, witness unmet.", CharterBoardFormat.StateLine(CharterHeadState.Hostile), "state line hostile");
            Check.Equal("Seated \u2014 witness not yet called.", CharterBoardFormat.StateLine(CharterHeadState.Seated), "state line seated");
            Check.Equal("[x]", CharterBoardFormat.WitnessBox(true, false), "witness box witnessed");
            Check.Equal("[L]", CharterBoardFormat.WitnessBox(false, true), "witness box forced");
            Check.Equal("[ ]", CharterBoardFormat.WitnessBox(false, false), "witness box empty");

            Check.Equal("Strips 8 / 8 \u00B7 Heads 3 / 3 \u00B7 Proofs 2 / 3", CharterBoardFormat.ProgressLine(8, 8, 2, 1, 3, 2, 3), "progress line");
            Check.Equal("Strips 8 / 8 \u00B7 Heads 3 / 3 \u00B7 Proofs 0 / 3", CharterBoardFormat.ProgressLine(9, 8, 3, 2, 3, -1, 3), "progress line clamps");
            Check.Equal("Leverage: no tokens", CharterBoardFormat.LeverageLine(0), "leverage none");
            Check.Equal("Leverage: 1 token", CharterBoardFormat.LeverageLine(1), "leverage 1");
            Check.Equal("Leverage: 2 tokens", CharterBoardFormat.LeverageLine(2), "leverage 2");
            Check.Equal("Leverage: no tokens", CharterBoardFormat.LeverageLine(-3), "leverage negative -> none");
            Check.Equal(CharterBoardFormat.ReadyBanner, CharterBoardFormat.ReadyBannerLine(true), "ready banner line true");
            Check.Equal("", CharterBoardFormat.ReadyBannerLine(false), "ready banner line false");
            Check.Equal("Box 118", CharterBoardFormat.ProofShortLabel("Box 118 \u2014 cage slips signed R.M."), "proof short Box 118");
            Check.Equal("Exhibit 14", CharterBoardFormat.ProofShortLabel("Exhibit 14 \u2014 the 9 October audit"), "proof short Exhibit 14");
            Check.Equal("Yvette's tape", CharterBoardFormat.ProofShortLabel("Yvette's tape \u2014 Kane's hand on the wire"), "proof short Yvette's tape");
            Check.Equal("Plain", CharterBoardFormat.ProofShortLabel("Plain"), "proof short no dash");
            Check.Equal("", CharterBoardFormat.ProofShortLabel(null), "proof short null");

            // strips
            List<CharterStripInput> strips = new List<CharterStripInput>
            {
                Phase3Strip(1, "Ashford", "the first still", true),
                Phase3Strip(2, "Red Mesa", "the first dollar", false),
                Phase3Strip(3, "Millport", "the hands", false),
                Phase3Strip(4, "St. Jude Parish", "the word", false),
                Phase3Strip(5, "Timberline", "the keeping", false),
                Phase3Strip(6, "Cedar Crest", "the arithmetic", false),
                Phase3Strip(7, "Caldera City", "the seal", false),
                Phase3Strip(8, "New York", "the chair", false)
            };
            List<CharterStripView> stripViews = CharterBoardFormat.BuildStrips(strips);
            Check.Equal(8, stripViews.Count, "8 strip views");
            Check.Equal("I", stripViews[0].roman, "strip 1 roman");
            Check.Equal("VIII", stripViews[7].roman, "strip 8 roman");
            Check.Equal("I  Ashford \u2014 the first still", stripViews[0].holderText, "strip 1 holder text");
            Check.Equal("II  \u2014 (empty)", stripViews[1].holderText, "strip 2 empty holder text");
            Check.Equal("owned", stripViews[0].stateTag, "strip 1 stateTag");
            Check.Equal("empty", stripViews[1].stateTag, "strip 2 stateTag");
            Check.True(stripViews[0].owned && !stripViews[1].owned, "owned flags");

            // heads
            List<CharterHeadInput> heads = new List<CharterHeadInput>
            {
                Phase3Head("head_1", "okane", "Siobhan O'Kane", "the Mother of the Corridor", "hostile", false, false, true),
                Phase3Head("head_2", "beaumont", "C\u00E9leste Beaumont", "the Queen of the Strip", "standing", true, false, false),
                Phase3Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", "leverage", false, true, false)
            };
            List<CharterHeadView> headViews = CharterBoardFormat.BuildHeads(heads, 0);
            Check.Equal(3, headViews.Count, "3 head views");
            Check.Equal("Siobhan O'Kane \u2014 the Mother of the Corridor", headViews[0].nameTitle, "head 1 nameTitle");
            Check.Equal("O'Kane", headViews[0].houseTag, "head 1 house tag");
            Check.Equal("Beaumont", headViews[1].houseTag, "head 2 house tag");
            Check.Equal("Halloran", headViews[2].houseTag, "head 3 house tag");
            Check.Equal(CharterHeadState.Hostile, headViews[0].state, "head 1 hostile");
            Check.Equal("Hostile \u2014 her city is held, witness unmet.", headViews[0].stateLine, "head 1 state line");
            Check.Equal("[ ]", headViews[0].witnessBox, "head 1 box");
            Check.True(headViews[0].canForce, "head 1 canForce (leverage token held)");
            Check.True(headViews[0].selected, "head 1 selected");
            Check.False(headViews[1].selected, "head 2 not selected");
            Check.Equal(CharterHeadState.Standing, headViews[1].state, "head 2 standing");
            Check.Equal("[x]", headViews[1].witnessBox, "head 2 box witnessed");
            Check.False(headViews[1].canForce, "head 2 standing cannot be forced");
            Check.Equal(CharterHeadState.Leverage, headViews[2].state, "head 3 leverage");
            Check.Equal("[L]", headViews[2].witnessBox, "head 3 box forced");
            Check.Equal("Forced \u2014 leverage (no witness).", headViews[2].stateLine, "head 3 state line");
            Check.False(headViews[2].canForce, "head 3 forced cannot be forced again");

            // proofs
            List<CharterProofInput> proofs = new List<CharterProofInput>
            {
                new CharterProofInput { id = "proof_box_118", label = "Box 118 \u2014 cage slips signed R.M.", held = true },
                new CharterProofInput { id = "proof_exhibit_14", label = "Exhibit 14 \u2014 the 9 October audit", held = false },
                new CharterProofInput { id = "proof_yvette_tape", label = "Yvette's tape \u2014 Kane's hand on the wire", held = true }
            };
            List<CharterProofView> proofViews = CharterBoardFormat.BuildProofs(proofs);
            Check.Equal(3, proofViews.Count, "3 proof views");
            Check.Equal("[x] Box 118", proofViews[0].line, "proof 1 line");
            Check.Equal("[ ] Exhibit 14", proofViews[1].line, "proof 2 line");
            Check.Equal("[x] Yvette's tape", proofViews[2].line, "proof 3 line");
            Check.Equal("Box 118", proofViews[0].shortLabel, "proof 1 short");
            Check.Equal("Exhibit 14 \u2014 the 9 October audit", proofViews[1].label, "proof 2 full label");
            Check.Equal("[x]", proofViews[0].box, "proof 1 box");
            Check.False(proofViews[1].held, "proof 2 not held");

            // next step: first unowned strip (1..6 held -> Cedar Crest, order 7, fills 7 / 8)
            List<CharterStripInput> sixOwned = new List<CharterStripInput>();
            for (int i = 0; i < strips.Count; i++) sixOwned.Add(Phase3Strip(strips[i].order, strips[i].cityName, strips[i].clause, i < 6));
            Check.Equal("Next: take Caldera City to fill 7 / 8.",
                CharterBoardFormat.NextStep(CharterBoardFormat.BuildStrips(sixOwned), CharterBoardFormat.BuildHeads(heads, 0), proofViews, false),
                "next step = first unowned strip (order 7 Caldera City, fills 7 / 8; Cedar Crest is order 6)");
        }

        // ------------------------------------------------------------------ 2. force feedback, keys, null safety, BuildView

        private static void CharterFormat_ForceFeedback_And_Keys_And_NullSafety()
        {
            Check.Equal("Forced Siobhan O'Kane \u2014 the O'Kane seat stands.",
                CharterBoardFormat.ForceFeedback(true, "Siobhan O'Kane", "okane", ""), "force success head 1");
            Check.Equal("Forced C\u00E9leste Beaumont \u2014 the Beaumont seat stands.",
                CharterBoardFormat.ForceFeedback(true, "C\u00E9leste Beaumont", "beaumont", ""), "force success head 2");
            Check.Equal("Forced Maeve Halloran \u2014 the Halloran seat stands.",
                CharterBoardFormat.ForceFeedback(true, "Maeve Halloran", "halloran", ""), "force success head 3");
            Check.True(CharterBoardFormat.ForceFeedback(true, "C\u00E9leste Beaumont", "beaumont", "").Length <= 64, "force success <= 64");

            Check.Equal("Already stands \u2014 no leverage needed.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "head already stands"), "map already stands");
            Check.Equal("Already forced.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "head already forced"), "map already forced");
            Check.Equal("No leverage token for the O'Kane house.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "no leverage token for the okane house"), "map no token okane");
            Check.Equal("No leverage token for the Beaumont house.", CharterBoardFormat.ForceFeedback(false, "x", "beaumont", "no leverage token for the beaumont house"), "map no token beaumont");
            Check.Equal("Unknown head.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "unknown head: 'head_9'"), "map unknown head");
            Check.Equal("Could not force the head.", CharterBoardFormat.ForceFeedback(false, "x", "okane", ""), "map empty error");
            Check.Equal("Could not force the head.", CharterBoardFormat.ForceFeedback(false, "x", "okane", "state unavailable"), "map state unavailable");
            Check.Equal("some other core error", CharterBoardFormat.ForceFeedback(false, "x", "okane", "some other core error"), "map passthrough");

            Check.Equal(CharterBoardKey.Up, CharterBoardFormat.KeyAction("W", false), "W -> Up");
            Check.Equal(CharterBoardKey.Up, CharterBoardFormat.KeyAction("UpArrow", false), "UpArrow -> Up");
            Check.Equal(CharterBoardKey.Down, CharterBoardFormat.KeyAction("S", false), "S -> Down");
            Check.Equal(CharterBoardKey.Down, CharterBoardFormat.KeyAction("DownArrow", false), "DownArrow -> Down");
            Check.Equal(CharterBoardKey.Force, CharterBoardFormat.KeyAction("F", false), "F -> Force");
            Check.Equal(CharterBoardKey.Close, CharterBoardFormat.KeyAction("Escape", false), "Escape -> Close");
            Check.Equal(CharterBoardKey.None, CharterBoardFormat.KeyAction("Z", false), "Z -> None");
            Check.Equal(CharterBoardKey.None, CharterBoardFormat.KeyAction(null, false), "null -> None");

            // DefaultHeadSelection / WrapSelection
            List<CharterHeadView> hv = CharterBoardFormat.BuildHeads(new List<CharterHeadInput>
            {
                Phase3Head("head_1", "okane", "A", "a", "standing", true, false, false),
                Phase3Head("head_2", "beaumont", "B", "b", "seated", false, false, false),
                Phase3Head("head_3", "halloran", "C", "c", "hostile", false, false, true)
            }, 0);
            Check.Equal(1, CharterBoardFormat.DefaultHeadSelection(hv), "default selects first unsettled head");
            Check.Equal(0, CharterBoardFormat.DefaultHeadSelection(CharterBoardFormat.BuildHeads(new List<CharterHeadInput>
            {
                Phase3Head("head_1", "okane", "A", "a", "standing", true, false, false)
            }, 0)), "all settled -> 0");
            Check.Equal(-1, CharterBoardFormat.DefaultHeadSelection(null), "empty heads -> -1");
            Check.Equal(2, CharterBoardFormat.WrapSelection(0, 3, -1), "wrap 0 -1 -> 2");
            Check.Equal(-1, CharterBoardFormat.WrapSelection(0, 0, 1), "wrap 0 rows -> -1");

            // BuildView: 6 owned strips + missing proofs -> proof next step; heads unsettled; not ready
            List<CharterStripInput> strips = new List<CharterStripInput>();
            string[] cities = { "Ashford", "Red Mesa", "Millport", "St. Jude Parish", "Timberline", "Cedar Crest", "Caldera City", "New York" };
            string[] clauses = { "the first still", "the first dollar", "the hands", "the word", "the keeping", "the arithmetic", "the seal", "the chair" };
            for (int i = 0; i < 8; i++) strips.Add(Phase3Strip(i + 1, cities[i], clauses[i], i < 6));
            List<CharterHeadInput> heads = new List<CharterHeadInput>
            {
                Phase3Head("head_1", "okane", "Siobhan O'Kane", "the Mother of the Corridor", "hostile", false, false, true),
                Phase3Head("head_2", "beaumont", "C\u00E9leste Beaumont", "the Queen of the Strip", "standing", true, false, false),
                Phase3Head("head_3", "halloran", "Maeve Halloran", "the Mountain Mother", "seated", false, false, false)
            };
            List<CharterProofInput> proofs = new List<CharterProofInput>
            {
                new CharterProofInput { id = "proof_box_118", label = "Box 118 \u2014 cage slips signed R.M.", held = true },
                new CharterProofInput { id = "proof_exhibit_14", label = "Exhibit 14 \u2014 the 9 October audit", held = true },
                new CharterProofInput { id = "proof_yvette_tape", label = "Yvette's tape \u2014 Kane's hand on the wire", held = false }
            };
            CharterBoardView view = CharterBoardFormat.BuildView(strips, heads, proofs, 1, -1);
            Check.Equal(0, view.selectedHead, "BuildView clamps -1 -> 0");
            Check.Equal(6, view.fragmentsOwned, "6 strips owned");
            Check.Equal(8, view.fragmentsTotal, "8 strips total");
            Check.Equal(1, view.headsStanding, "1 head standing");
            Check.Equal(0, view.headsForced, "0 heads forced");
            Check.Equal(3, view.headsTotal, "3 heads");
            Check.Equal(2, view.proofsHeld, "2 proofs held");
            Check.Equal(3, view.proofsTotal, "3 proofs");
            Check.False(view.readyForReading, "not ready");
            Check.Equal("Strips 6 / 8 \u00B7 Heads 1 / 3 \u00B7 Proofs 2 / 3", view.progressLine, "view progress line");
            Check.Equal("Leverage: 1 token", view.leverageLine, "view leverage line");
            Check.Equal("", view.readyBanner, "no ready banner");
            Check.Equal("Next: take Caldera City to fill 7 / 8.", view.nextStep, "next step strip Caldera City (order 7, fills 7 / 8)");
            Check.Equal(0, view.strips[0].index, "strip index 0");

            // all strips owned, proof still missing -> proof next step
            for (int i = 0; i < strips.Count; i++) strips[i].owned = true;
            CharterBoardView missingProof = CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0);
            Check.Equal("Next: find the counter-con proofs (2 / 3).", missingProof.nextStep, "next step missing proof");
            Check.Equal("Leverage: no tokens", missingProof.leverageLine, "leverage none");

            // strips + proofs complete, heads unsettled -> head next step
            proofs[2].held = true;
            CharterBoardView missingHead = CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0);
            Check.Equal("Next: settle the O'Kane head (1 / 3).", missingHead.nextStep, "next step unsettled head O'Kane");
            Check.Equal("Strips 8 / 8 \u00B7 Heads 1 / 3 \u00B7 Proofs 3 / 3", missingHead.progressLine, "progress all strips proofs");

            // all strips held and all heads standing/forced -> ready
            heads[0].witnessed = true;
            heads[0].state = "standing";
            heads[0].leverageAvailable = false;
            heads[2].forced = true;
            heads[2].state = "leverage";
            CharterBoardView ready = CharterBoardFormat.BuildView(strips, heads, proofs, 0, 0);
            Check.True(ready.readyForReading, "ready for the reading");
            Check.Equal(CharterBoardFormat.ReadyBanner, ready.readyBanner, "ready banner shown");
            Check.Equal("", ready.nextStep, "no next step when ready");
            Check.Equal(2, ready.headsStanding, "2 heads standing");
            Check.Equal(1, ready.headsForced, "1 head forced");
            Check.Equal("Strips 8 / 8 \u00B7 Heads 3 / 3 \u00B7 Proofs 3 / 3", ready.progressLine, "ready progress line");

            // null safety
            CharterBoardView empty = CharterBoardFormat.BuildView(null, null, null, -4, 5);
            Check.Equal(0, empty.strips.Count, "null strips -> 0");
            Check.Equal(0, empty.heads.Count, "null heads -> 0");
            Check.Equal(0, empty.proofs.Count, "null proofs -> 0");
            Check.Equal(-1, empty.selectedHead, "no heads -> selectedHead -1");
            Check.False(empty.readyForReading, "null view not ready");
            Check.Equal("", empty.nextStep, "null view no next step");
            Check.Equal("Leverage: no tokens", empty.leverageLine, "negative leverage clamps to none");
            Check.Equal(0, CharterBoardFormat.BuildStrips(null).Count, "BuildStrips null");
            Check.Equal(0, CharterBoardFormat.BuildHeads(null, 0).Count, "BuildHeads null");
            Check.Equal(0, CharterBoardFormat.BuildProofs(null).Count, "BuildProofs null");
            Check.Equal("", CharterBoardFormat.Clip(null, 10), "Clip null");
            Check.Equal(64, CharterBoardFormat.Clip(new string('x', 100), 64).Length, "Clip 64");
        }

        // ------------------------------------------------------------------ 3. real Core: ReturnTrack + TryForceHead

        private static void CharterBoard_RealCore_ReturnTrack_Heads_Force_Refusals_Ready()
        {
            WorldCatalog catalog;
            GameManager gm = Phase3NewGame(Phase3LadderCatalog(false), out catalog);
            ReturnTrackView rt = gm.ReturnTrack;
            Check.Equal(8, rt.strips.Count, "8 strips in the real Core view");
            Check.Equal(8, rt.fragmentsTotal, "fragmentsTotal 8");
            Check.Equal(0, rt.fragmentsOwned, "no strips owned at NewGame");
            string[] cities = { "Ashford", "Red Mesa", "Millport", "St. Jude Parish", "Timberline", "Cedar Crest", "Caldera City", "New York" };
            string[] clauses = { "the first still", "the first dollar", "the hands", "the word", "the keeping", "the arithmetic", "the seal", "the chair" };
            for (int i = 0; i < 8; i++)
            {
                Check.Equal(i + 1, rt.strips[i].order, "strip order " + (i + 1));
                Check.Equal("charter_" + (i + 1).ToString(CultureInfo.InvariantCulture), rt.strips[i].id, "strip id " + (i + 1));
                Check.Equal(cities[i], rt.strips[i].cityName, "strip city " + (i + 1));
                Check.Equal(clauses[i], rt.strips[i].clause, "strip clause " + (i + 1));
                Check.Equal(cities[i] + " \u2014 " + clauses[i], rt.strips[i].label, "strip label " + (i + 1));
                Check.False(rt.strips[i].owned, "strip not owned " + (i + 1));
            }
            Check.Equal(3, rt.heads.Count, "3 heads");
            Check.Equal(3, rt.headsTotal, "headsTotal 3");
            Check.Equal("Siobhan O'Kane", rt.heads[0].name, "head 1 name");
            Check.Equal("okane", rt.heads[0].houseId, "head 1 house");
            Check.Equal("C\u00E9leste Beaumont", rt.heads[1].name, "head 2 name");
            Check.Equal("Maeve Halloran", rt.heads[2].name, "head 3 name");
            Check.Equal(3, rt.proofs.Count, "3 proofs");
            Check.Equal("Box 118 \u2014 cage slips signed R.M.", rt.proofs[0].label, "proof 1 label");
            Check.Equal("Exhibit 14 \u2014 the 9 October audit", rt.proofs[1].label, "proof 2 label");
            Check.Equal("Yvette's tape \u2014 Kane's hand on the wire", rt.proofs[2].label, "proof 3 label");
            Check.False(rt.readyForReading, "not ready at NewGame");

            // format the real Core view through the pure formatter
            CharterBoardView view = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, -1);
            Check.Equal(8, view.strips.Count, "formatted 8 strips");
            Check.Equal("I  \u2014 (empty)", view.strips[0].holderText, "formatted strip 1 holder text (unowned at NewGame)");
            Check.Equal("II  \u2014 (empty)", view.strips[1].holderText, "formatted strip 2 empty");
            Check.Equal("VIII  \u2014 (empty)", view.strips[7].holderText, "formatted strip 8 empty");
            Check.Equal("Strips 0 / 8 \u00B7 Heads 0 / 3 \u00B7 Proofs 0 / 3", view.progressLine, "formatted progress at start");
            Check.Equal("Next: take Ashford to fill 1 / 8.", view.nextStep, "next step at start");
            Check.Equal("[ ] Box 118", view.proofs[0].line, "formatted proof 1 unheld");
            Check.Equal(0, view.selectedHead, "default selection clamps to 0");

            // force-head refusals with no token / unknown id
            CoreResult noToken = gm.TryForceHead("head_1");
            Check.False(noToken.success, "force refused without a token");
            Check.Equal("no leverage token for the okane house", noToken.error, "core refusal text");
            Check.Equal("No leverage token for the O'Kane house.", CharterBoardFormat.ForceFeedback(noToken.success, rt.heads[0].name, rt.heads[0].houseId, noToken.error), "mapped no-token feedback");
            CoreResult unknown = gm.TryForceHead("head_9");
            Check.False(unknown.success, "unknown head refused");
            Check.Equal("unknown head: 'head_9'", unknown.error, "core unknown head text");
            Check.Equal("Unknown head.", CharterBoardFormat.ForceFeedback(unknown.success, "", "", unknown.error), "mapped unknown head");
            Check.Equal(0, gm.ReturnTrack.headsForced, "no head forced yet");
            Check.False(gm.ReturnTrack.ruthless, "not ruthless yet");

            // give the O'Kane house a leverage token -> canForce, then force
            gm.State.player.returnTrack.leverageTokens.Add("okane");
            rt = gm.ReturnTrack;
            Check.Equal(1, rt.leverageTokens.Count, "token present");
            CharterBoardView withToken = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, -1);
            Check.True(withToken.heads[0].canForce, "head 1 canForce with the O'Kane token");
            Check.False(withToken.heads[1].canForce, "head 2 cannot be forced (no Beaumont token)");
            Check.Equal("Leverage: 1 token", withToken.leverageLine, "leverage line 1 token");
            CoreResult forced = gm.TryForceHead("head_1");
            Check.True(forced.success, "force with leverage succeeds: " + forced.error);
            Check.Equal("Forced Siobhan O'Kane \u2014 the O'Kane seat stands.", CharterBoardFormat.ForceFeedback(forced.success, rt.heads[0].name, rt.heads[0].houseId, forced.error), "force success feedback");
            rt = gm.ReturnTrack;
            Check.Equal(1, rt.headsForced, "one head forced");
            Check.True(rt.heads[0].forced, "head 1 forced flag");
            Check.Equal("leverage", rt.heads[0].state, "head 1 state leverage");
            Check.True(rt.ruthless, "ruthless after a forced head");
            Check.Equal(0, rt.leverageTokens.Count, "token spent");
            Check.False(rt.heads[0].leverageAvailable, "no longer forceable");
            CharterBoardView forcedView = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, 0);
            Check.Equal("[L]", forcedView.heads[0].witnessBox, "forced head box [L]");
            Check.Equal("Forced \u2014 leverage (no witness).", forcedView.heads[0].stateLine, "forced state line");
            Check.Equal("Leverage: no tokens", forcedView.leverageLine, "leverage line after spending");
            CoreResult again = gm.TryForceHead("head_1");
            Check.False(again.success, "second force refused");
            Check.Equal("head already forced", again.error, "already forced text");
            Check.Equal("Already forced.", CharterBoardFormat.ForceFeedback(again.success, rt.heads[0].name, rt.heads[0].houseId, again.error), "mapped already forced");

            // witnessed head: standing state; forcing it refused even with a token
            gm.State.player.returnTrack.witnessedHeads.Add("head_2");
            gm.State.player.returnTrack.leverageTokens.Add("beaumont");
            rt = gm.ReturnTrack;
            Check.True(rt.heads[1].witnessed, "head 2 witnessed");
            Check.Equal("standing", rt.heads[1].state, "head 2 state standing");
            Check.False(rt.heads[1].leverageAvailable, "standing head is not forceable");
            CoreResult stands = gm.TryForceHead("head_2");
            Check.False(stands.success, "forcing a standing head refused");
            Check.Equal("head already stands", stands.error, "already stands text");
            Check.Equal("Already stands \u2014 no leverage needed.", CharterBoardFormat.ForceFeedback(stands.success, rt.heads[1].name, rt.heads[1].houseId, stands.error), "mapped already stands");
            CharterBoardView stoodView = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, 1);
            Check.Equal("[x]", stoodView.heads[1].witnessBox, "standing head box [x]");
            Check.Equal("Standing \u2014 witnessed, stands by right.", stoodView.heads[1].stateLine, "standing state line");

            // hostile: the head's home city is held by the player
            CityState home = gm.State.FindCity("ashford");
            home.ownerFactionId = OwnerIds.Player;
            rt = gm.ReturnTrack;
            Check.Equal("leverage", rt.heads[0].state, "head 1 stays leverage (forced wins over hostile)");
            // head 3 home is ladder rank 4 = Timberline: hold it -> hostile
            gm.State.FindCity("timberline").ownerFactionId = OwnerIds.Player;
            rt = gm.ReturnTrack;
            Check.Equal("hostile", rt.heads[2].state, "head 3 hostile when its city is held and no witness");
            CharterBoardView hostileView = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, 2);
            Check.Equal("Hostile \u2014 her city is held, witness unmet.", hostileView.heads[2].stateLine, "hostile state line");

            // ready for the reading: all 8 strips + all 3 heads standing/forced
            gm.State.player.returnTrack.fragments.Clear();
            for (int i = 1; i <= 8; i++) gm.State.player.returnTrack.fragments.Add("charter_" + i.ToString(CultureInfo.InvariantCulture));
            gm.State.player.returnTrack.witnessedHeads.Add("head_3");
            gm.State.player.returnTrack.proofs.Add("proof_yvette_tape");
            rt = gm.ReturnTrack;
            Check.True(rt.readyForReading, "readyForReading true with 8 strips + 3 settled heads");
            Check.Equal(8, rt.fragmentsOwned, "8 strips owned");
            Check.Equal(3, rt.headsStanding + rt.headsForced, "3 heads settled");
            CharterBoardView readyView = CharterBoardFormat.BuildView(CharterInputs(rt), CharterHeads(rt), CharterProofs(rt), rt.leverageTokens.Count, 0);
            Check.True(readyView.readyForReading, "formatted ready");
            Check.Equal(CharterBoardFormat.ReadyBanner, readyView.readyBanner, "formatted ready banner");
            Check.Equal("", readyView.nextStep, "no next step when ready");
            Check.Equal("Strips 8 / 8 \u00B7 Heads 3 / 3 \u00B7 Proofs 1 / 3", readyView.progressLine, "formatted ready progress");
            Check.Equal("[x] Yvette's tape", readyView.proofs[2].line, "proof 3 held line");
            Check.Equal("I  Ashford \u2014 the first still", readyView.strips[0].holderText, "owned strip holder text from real Core");

        }

        // ------------------------------------------------------------------ 4. ContactsDossierFormat pure (words / pips / detail)

        private static void ContactsFormat_Statuses_Filters_Pips_Detail_Window_Keys()
        {
            Check.Equal("CONTACTS & THE WEB", ContactsDossierFormat.Title, "title");
            Check.Equal("DOSSIER_Panel", ContactsDossierFormat.PanelName, "panel name");
            Check.Equal("[W/S] contact \u00B7 [Q/E] filter \u00B7 [Esc] close", ContactsDossierFormat.Hint, "hint");
            Check.True(ContactsDossierFormat.Hint.Length <= 64, "hint <= 64");
            Check.Equal("No contacts in this filter.", ContactsDossierFormat.EmptyFilterLine, "empty filter line");
            Check.Equal("No contacts yet.", ContactsDossierFormat.EmptyListLine, "empty list line");
            Check.Equal("No run active.", ContactsDossierFormat.NoRunActive, "no run active");

            Check.Equal("All", ContactsDossierFormat.FilterLabel(ContactFilter.All), "filter All");
            Check.Equal("Mains", ContactsDossierFormat.FilterLabel(ContactFilter.Mains), "filter Mains");
            Check.Equal("Bonds", ContactsDossierFormat.FilterLabel(ContactFilter.Bonds), "filter Bonds");
            Check.Equal("Crew", ContactsDossierFormat.FilterLabel(ContactFilter.Crew), "filter Crew");
            Check.Equal("Rivals", ContactsDossierFormat.FilterLabel(ContactFilter.Rivals), "filter Rivals");
            Check.Equal("All (68)", ContactsDossierFormat.TabLabel(ContactFilter.All, 68), "tab All (68)");
            Check.Equal("Mains (20)", ContactsDossierFormat.TabLabel(ContactFilter.Mains, 20), "tab Mains (20)");
            Check.Equal("Bonds (16)", ContactsDossierFormat.TabLabel(ContactFilter.Bonds, 16), "tab Bonds (16)");
            Check.Equal("Crew (26)", ContactsDossierFormat.TabLabel(ContactFilter.Crew, 26), "tab Crew (26)");
            Check.Equal("Rivals (6)", ContactsDossierFormat.TabLabel(ContactFilter.Rivals, 6), "tab Rivals (6)");
            Check.Equal(ContactFilter.All, ContactsDossierFormat.FilterAt(-1), "FilterAt clamps 0");
            Check.Equal(ContactFilter.Rivals, ContactsDossierFormat.FilterAt(99), "FilterAt clamps 4");
            Check.Equal(ContactFilter.Crew, ContactsDossierFormat.FilterAt(3), "FilterAt 3");
            Check.Equal(3, ContactsDossierFormat.FilterIndex(ContactFilter.Crew), "FilterIndex Crew 3");
            Check.Equal(ContactFilter.Mains, ContactsDossierFormat.FilterForKind("main"), "kind main -> Mains");
            Check.Equal(ContactFilter.Bonds, ContactsDossierFormat.FilterForKind("bond"), "kind bond -> Bonds");
            Check.Equal(ContactFilter.Crew, ContactsDossierFormat.FilterForKind("lieutenant"), "kind lieutenant -> Crew");
            Check.Equal(ContactFilter.Rivals, ContactsDossierFormat.FilterForKind("nemesis"), "kind nemesis -> Rivals");
            Check.Equal(ContactFilter.All, ContactsDossierFormat.FilterForKind("mystery"), "unknown kind -> All");
            Check.Equal("main", ContactsDossierFormat.KindOfFilter(ContactFilter.Mains), "filter kind main");
            Check.Equal("", ContactsDossierFormat.KindOfFilter(ContactFilter.All), "filter kind All empty");
            Check.Equal(ContactFilter.Rivals, ContactsDossierFormat.NextFilter(ContactFilter.Crew, 1), "next filter Crew -> Rivals");
            Check.Equal(ContactFilter.All, ContactsDossierFormat.NextFilter(ContactFilter.Rivals, 1), "next filter wraps");
            Check.Equal(ContactFilter.Rivals, ContactsDossierFormat.NextFilter(ContactFilter.All, -1), "prev filter wraps");

            Check.Equal("Unknown", ContactsDossierFormat.StatusWord("unknown"), "status unknown");
            Check.Equal("Met", ContactsDossierFormat.StatusWord("met"), "status met");
            Check.Equal("Friendly", ContactsDossierFormat.StatusWord("friendly"), "status friendly");
            Check.Equal("Guarded", ContactsDossierFormat.StatusWord("guarded"), "status guarded");
            Check.Equal("Bought", ContactsDossierFormat.StatusWord("bought"), "status bought");
            Check.Equal("Flipped", ContactsDossierFormat.StatusWord("flipped"), "status flipped");
            Check.Equal("Unknown", ContactsDossierFormat.StatusWord("nonsense"), "unknown status -> Unknown");
            Check.Equal(ContactStatusTone.Muted, ContactsDossierFormat.StatusTone("unknown"), "tone unknown muted");
            Check.Equal(ContactStatusTone.Muted, ContactsDossierFormat.StatusTone("met"), "tone met muted");
            Check.Equal(ContactStatusTone.Green, ContactsDossierFormat.StatusTone("friendly"), "tone friendly green");
            Check.Equal(ContactStatusTone.Amber, ContactsDossierFormat.StatusTone("guarded"), "tone guarded amber");
            Check.Equal(ContactStatusTone.Amber, ContactsDossierFormat.StatusTone("bought"), "tone bought amber");
            Check.Equal(ContactStatusTone.Red, ContactsDossierFormat.StatusTone("flipped"), "tone flipped red");
            Check.Equal("Flipped \u2014 your side of the table.", ContactsDossierFormat.StatusMeaning("flipped"), "meaning flipped");
            Check.Equal("Unknown \u2014 not met yet.", ContactsDossierFormat.StatusMeaning("unknown"), "meaning unknown");
            Check.Equal("Friendly \u2014 an ally on your side.", ContactsDossierFormat.StatusMeaning("friendly"), "meaning friendly");
            Check.Equal("Guarded \u2014 watching you closely.", ContactsDossierFormat.StatusMeaning("guarded"), "meaning guarded");
            Check.Equal("Bought \u2014 on your payroll.", ContactsDossierFormat.StatusMeaning("bought"), "meaning bought");
            Check.Equal("Met \u2014 a face you know.", ContactsDossierFormat.StatusMeaning("met"), "meaning met");

            Check.Equal("Main", ContactsDossierFormat.KindWord("main"), "kind main");
            Check.Equal("Bond", ContactsDossierFormat.KindWord("bond"), "kind bond");
            Check.Equal("Crew", ContactsDossierFormat.KindWord("lieutenant"), "kind lieutenant -> Crew");
            Check.Equal("Rival", ContactsDossierFormat.KindWord("nemesis"), "kind nemesis -> Rival");
            Check.Equal("M", ContactsDossierFormat.KindGlyph("main"), "glyph main");
            Check.Equal("B", ContactsDossierFormat.KindGlyph("bond"), "glyph bond");
            Check.Equal("C", ContactsDossierFormat.KindGlyph("lieutenant"), "glyph crew");
            Check.Equal("R", ContactsDossierFormat.KindGlyph("nemesis"), "glyph rival");
            Check.Equal("?", ContactsDossierFormat.KindGlyph("x"), "glyph unknown");
            Check.Equal("crew", ContactsDossierFormat.KindIconId("main"), "icon main");
            Check.Equal("heart", ContactsDossierFormat.KindIconId("bond"), "icon bond");
            Check.Equal("handler", ContactsDossierFormat.KindIconId("lieutenant"), "icon crew");
            Check.Equal("grudge", ContactsDossierFormat.KindIconId("nemesis"), "icon rival");
            Check.Equal("", ContactsDossierFormat.KindIconId("x"), "icon unknown empty");
            Check.Equal("O'Kane", ContactsDossierFormat.FamilyTag("okane"), "family okane");
            Check.Equal("Beaumont", ContactsDossierFormat.FamilyTag("beaumont"), "family beaumont");
            Check.Equal("Halloran", ContactsDossierFormat.FamilyTag("halloran"), "family halloran");
            Check.Equal("\u2014", ContactsDossierFormat.FamilyTag(""), "family empty -> dash");
            Check.Equal("\u2014", ContactsDossierFormat.FamilyTag(null), "family null -> dash");

            Check.Equal("", ContactsDossierFormat.BondPips(2, false), "non-bond no pips");
            Check.Equal("\u25CB\u25CB\u25CB", ContactsDossierFormat.BondPips(0, true), "pips 0");
            Check.Equal("\u2460\u25CB\u25CB", ContactsDossierFormat.BondPips(1, true), "pips 1");
            Check.Equal("\u2460\u2461\u25CB", ContactsDossierFormat.BondPips(2, true), "pips 2");
            Check.Equal("\u2460\u2461\u2462", ContactsDossierFormat.BondPips(3, true), "pips 3");
            Check.Equal("\u2460\u2461\u2462", ContactsDossierFormat.BondPips(9, true), "pips clamp");
            Check.Equal("", ContactsDossierFormat.BondMemoryLine(2, false), "non-bond no memory line");
            Check.Equal("Bond memory 0 / 3 \u2014 not yet", ContactsDossierFormat.BondMemoryLine(0, true), "memory 0 line");
            Check.Equal("Bond memory 1 / 3 \u2014 \u2460 Recognition", ContactsDossierFormat.BondMemoryLine(1, true), "memory 1 line");
            Check.Equal("Bond memory 2 / 3 \u2014 \u2461 The Favour (bought in)", ContactsDossierFormat.BondMemoryLine(2, true), "memory 2 line");
            Check.Equal("Bond memory 3 / 3 \u2014 \u2462 The Truth", ContactsDossierFormat.BondMemoryLine(3, true), "memory 3 line");
            Check.True(ContactsDossierFormat.BondMemoryLine(2, true).Length <= 64, "memory line <= 64");

            Check.Equal("+3 favour \u00B7 debt 2", ContactsDossierFormat.Extras(3, 2), "extras both");
            Check.Equal("+3 favour", ContactsDossierFormat.Extras(3, 0), "extras favour only");
            Check.Equal("debt 2", ContactsDossierFormat.Extras(0, 2), "extras debt only");
            Check.Equal("", ContactsDossierFormat.Extras(0, 0), "extras none");
            Check.Equal("", ContactsDossierFormat.Extras(-1, -2), "extras negative -> none");
            Check.Equal("Favour +3", ContactsDossierFormat.FavourLine(3), "favour line");
            Check.Equal("", ContactsDossierFormat.FavourLine(0), "favour line zero empty");
            Check.Equal("Debt 2", ContactsDossierFormat.DebtLine(2), "debt line");
            Check.Equal("", ContactsDossierFormat.DebtLine(0), "debt line zero empty");
            Check.Equal("Favour +3 \u00B7 Debt 2", ContactsDossierFormat.LinksLine(3, 2), "links line both");
            Check.Equal("Debt 2", ContactsDossierFormat.LinksLine(0, 2), "links line debt only");
            Check.Equal("", ContactsDossierFormat.LinksLine(0, 0), "links line none");

            Check.Equal("Last seen: \u2014", ContactsDossierFormat.LastSeenLine(0, 24), "last seen never");
            Check.Equal("Last seen: day 1", ContactsDossierFormat.LastSeenLine(23, 24), "last seen day 1");
            Check.Equal("Last seen: day 2", ContactsDossierFormat.LastSeenLine(24, 24), "last seen day 2");
            Check.Equal("Last seen: day 3", ContactsDossierFormat.LastSeenLine(55, 24), "last seen day 3");

            // window math (paged scroll, ~12 visible)
            Check.Equal(0, ContactsDossierFormat.WindowStart(0, 68, 12), "window start 0");
            Check.Equal(0, ContactsDossierFormat.WindowStart(11, 68, 12), "window start 0 for row 11");
            Check.Equal(12, ContactsDossierFormat.WindowStart(12, 68, 12), "window start 12 for row 12");
            Check.Equal(56, ContactsDossierFormat.WindowStart(67, 68, 12), "window start 56 for last row (fills the window)");
            Check.Equal(0, ContactsDossierFormat.WindowStart(3, 5, 12), "window start 0 for short list");
            Check.Equal("Contacts 1\u201312 of 68", ContactsDossierFormat.WindowLine(0, 12, 68), "window line 1-12 of 68");
            Check.Equal("Contacts 57\u201368 of 68", ContactsDossierFormat.WindowLine(56, 68, 68), "window line 57-68 of 68");
            Check.Equal("", ContactsDossierFormat.WindowLine(0, 0, 0), "window line empty");
            Check.Equal("4", ContactsDossierFormat.WrapSelection(0, 5, -1).ToString(), "wrap selection backwards");
            Check.Equal(-1, ContactsDossierFormat.WrapSelection(0, 0, 1), "wrap 0 rows");
            Check.Equal("68 contacts \u00B7 5 friendly \u00B7 2 bought \u00B7 1 guarded \u00B7 0 flipped",
                ContactsDossierFormat.Subtitle(68, 5, 1, 2, 0), "subtitle");
            Check.True(ContactsDossierFormat.Subtitle(6800, 500, 100, 200, 100).Length <= 64, "subtitle clipped 64");

            // keys
            Check.Equal(ContactsDossierKey.Up, ContactsDossierFormat.KeyAction("W", false), "W -> Up");
            Check.Equal(ContactsDossierKey.Down, ContactsDossierFormat.KeyAction("DownArrow", false), "DownArrow -> Down");
            Check.Equal(ContactsDossierKey.PrevFilter, ContactsDossierFormat.KeyAction("Q", false), "Q -> PrevFilter");
            Check.Equal(ContactsDossierKey.PrevFilter, ContactsDossierFormat.KeyAction("LeftArrow", false), "Left -> PrevFilter");
            Check.Equal(ContactsDossierKey.NextFilter, ContactsDossierFormat.KeyAction("E", false), "E -> NextFilter");
            Check.Equal(ContactsDossierKey.NextFilter, ContactsDossierFormat.KeyAction("Tab", false), "Tab -> NextFilter");
            Check.Equal(ContactsDossierKey.Close, ContactsDossierFormat.KeyAction("Escape", false), "Escape -> Close");
            Check.Equal(ContactsDossierKey.None, ContactsDossierFormat.KeyAction("Z", false), "Z -> None");
            Check.Equal(ContactsDossierKey.None, ContactsDossierFormat.KeyAction(null, false), "null -> None");
        }

        // ------------------------------------------------------------------ 5. ContactsDossierFormat BuildView

        private static void ContactsFormat_BuildView_Counts_Window_Empty_NullSafe()
        {
            List<ContactInput> contacts = new List<ContactInput>
            {
                Phase3Contact("mac_tulley", "Cormac \u201CMac\u201D Tulley", "main", "okane", "Ashford", "friendly", 0, 0, 0),
                Phase3Contact("bridie_okane", "Bridie O'Kane", "bond", "okane", "Ashford", "friendly", 20, 0, 2),
                Phase3Contact("della_mae", "Della Mae", "bond", "beaumont", "Red Mesa", "met", 10, 0, 1),
                Phase3Contact("lt_01", "Lt. One", "lieutenant", "", "Millport", "guarded", 0, 3, 0),
                Phase3Contact("nem_01", "Don Marchetti", "nemesis", "", "Ashford", "flipped", 0, 2, 0),
                Phase3Contact("other_main", "Other Main", "main", "halloran", "Cedar Crest", "unknown", 0, 0, 0)
            };

            Check.Equal(2, ContactsDossierFormat.CountStatus(contacts, "friendly"), "count friendly 2");
            Check.Equal(1, ContactsDossierFormat.CountStatus(contacts, "flipped"), "count flipped 1");
            Check.Equal(6, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.All), "count All 6");
            Check.Equal(2, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.Mains), "count Mains 2");
            Check.Equal(2, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.Bonds), "count Bonds 2");
            Check.Equal(1, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.Crew), "count Crew 1");
            Check.Equal(1, ContactsDossierFormat.CountForFilter(contacts, ContactFilter.Rivals), "count Rivals 1");
            List<ContactInput> mains = ContactsDossierFormat.ApplyFilter(contacts, ContactFilter.Mains);
            Check.Equal(2, mains.Count, "ApplyFilter Mains 2");
            Check.Equal("mac_tulley", mains[0].contactId, "filter keeps order (mac first)");
            Check.Equal("other_main", mains[1].contactId, "filter keeps order (other main second)");
            Check.Equal(0, ContactsDossierFormat.ApplyFilter(null, ContactFilter.All).Count, "ApplyFilter null -> empty");

            ContactsDossierView view = ContactsDossierFormat.BuildView(contacts, ContactFilter.All, 1, 24);
            Check.Equal("CONTACTS & THE WEB", view.title, "view title");
            Check.Equal("6 contacts \u00B7 2 friendly \u00B7 0 bought \u00B7 1 guarded \u00B7 1 flipped", view.subtitle, "view subtitle from real statuses");
            Check.Equal(6, view.total, "total 6");
            Check.Equal(6, view.filteredTotal, "filtered 6");
            Check.Equal(0, view.filterIndex, "filter index 0");
            Check.Seq(new[] { "All (6)", "Mains (2)", "Bonds (2)", "Crew (1)", "Rivals (1)" }, view.tabs, "five tabs with counts");
            Check.Equal(6, view.rows.Count, "6 rows in window");
            Check.Equal(0, view.windowStart, "windowStart 0");
            Check.Equal(6, view.windowEnd, "windowEnd 6");
            Check.Equal(1, view.selectedIndex, "selected 1");
            Check.Equal("", view.emptyLine, "no empty line");

            ContactRowView row0 = view.rows[0];
            Check.Equal("Cormac \u201CMac\u201D Tulley", row0.name, "row 0 name");
            Check.Equal("M", row0.kindGlyph, "row 0 glyph");
            Check.Equal("Main", row0.kindWord, "row 0 kind word");
            Check.Equal("O'Kane", row0.familyTag, "row 0 family tag");
            Check.Equal("Ashford", row0.cityName, "row 0 city");
            Check.Equal("Friendly", row0.statusWord, "row 0 status word");
            Check.Equal(ContactStatusTone.Green, row0.tone, "row 0 tone green");
            Check.Equal("", row0.extras, "row 0 no extras");
            Check.Equal("", row0.pips, "row 0 no pips");
            Check.Equal("Cormac \u201CMac\u201D Tulley \u00B7 O'Kane \u00B7 Ashford \u00B7 Friendly", row0.line, "row 0 line");
            Check.False(row0.selected, "row 0 not selected");

            ContactRowView row1 = view.rows[1];
            Check.True(row1.selected, "row 1 selected");
            Check.Equal("Bond", row1.kindWord, "row 1 bond");
            Check.Equal("+20 favour", row1.extras, "row 1 extras favour");
            Check.Equal("\u2460\u2461\u25CB", row1.pips, "row 1 pips ①②○");
            Check.Equal("Bridie O'Kane \u00B7 O'Kane \u00B7 Ashford \u00B7 Friendly", row1.line, "row 1 line");

            ContactRowView row3 = view.rows[3];
            Check.Equal("Crew", row3.kindWord, "row 3 crew word");
            Check.Equal("debt 3", row3.extras, "row 3 debt only extras");
            Check.Equal(ContactStatusTone.Amber, row3.tone, "guarded amber");
            Check.Equal("Guarded", row3.statusWord, "row 3 status word");
            Check.Equal("Lt. One \u00B7 Millport \u00B7 Guarded", row3.line, "row 3 line drops the empty family tag");
            ContactRowView row4 = view.rows[4];
            Check.Equal(ContactStatusTone.Red, row4.tone, "flipped red");
            Check.Equal("debt 2", row4.extras, "row 4 extras");
            Check.Equal("Rival", row4.kindWord, "row 4 rival word");

            // detail of the selected bond
            ContactDetailView d = view.detail;
            Check.True(d != null, "detail present");
            Check.Equal("Bridie O'Kane", d.name, "detail name");
            Check.Equal("Bond \u00B7 O'Kane \u00B7 Ashford", d.kindLine, "detail kind line");
            Check.Equal("Friendly", d.statusWord, "detail status word");
            Check.Equal("Friendly \u2014 an ally on your side.", d.statusLine, "detail status line");
            Check.Equal("Favour +20", d.favorLine, "detail favour line");
            Check.Equal("", d.debtLine, "detail debt line empty");
            Check.Equal("Favour +20", d.linksLine, "detail links line");
            Check.Equal("\u2460\u2461\u25CB", d.pips, "detail pips");
            Check.Equal("Bond memory 2 / 3 \u2014 \u2461 The Favour (bought in)", d.bondMemoryLine, "detail bond memory line");
            Check.Equal("Last seen: day 2", d.lastSeenLine, "detail last seen (tick 30 = day 2)");
            Check.True(d.bond, "detail bond flag");

            // filter switch: Bonds -> selected row 0 is Bridie; tabs keep full counts
            ContactsDossierView bonds = ContactsDossierFormat.BuildView(contacts, ContactFilter.Bonds, 0, 24);
            Check.Equal(2, bonds.filteredTotal, "Bonds filter 2");
            Check.Equal(2, bonds.rows.Count, "Bonds rows 2");
            Check.Equal("Bridie O'Kane", bonds.rows[0].name, "Bonds row 0");
            Check.Equal("Della Mae", bonds.rows[1].name, "Bonds row 1");
            Check.Equal("Bond memory 2 / 3 \u2014 \u2461 The Favour (bought in)", bonds.detail.bondMemoryLine, "Bonds detail (row 0 = Bridie) memory 2");
            Check.Equal("\u2460\u2461\u25CB", bonds.detail.pips, "Bonds detail pips 2");
            Check.Equal("\u2460\u25CB\u25CB", bonds.rows[1].pips, "Bonds row 1 (Della) pips 1");
            Check.Equal("+10 favour", bonds.rows[1].extras, "Bonds row 1 extras favour");
            Check.Equal("Della Mae \u00B7 Beaumont \u00B7 Red Mesa \u00B7 Met", bonds.rows[1].line, "Bonds row 1 line");
            Check.Equal("Bonds (2)", bonds.tabs[2], "Mains tab unaffected");
            Check.Equal("All (6)", bonds.tabs[0], "All tab unaffected");
            Check.Equal(2, bonds.filterIndex, "filter index 2");
            Check.Equal("Bonds", bonds.filterLabel, "filter label Bonds");

            // filter with no matches -> empty line; selection clamped to 0
            ContactsDossierView emptyRivals = ContactsDossierFormat.BuildView(contacts, ContactFilter.Rivals, 5, 24);
            Check.Equal(1, emptyRivals.filteredTotal, "Rivals 1");
            Check.Equal(0, emptyRivals.selectedIndex, "selection clamped to 0 when index out of range");
            List<ContactInput> noRivals = new List<ContactInput> { contacts[0], contacts[1] };
            ContactsDossierView noMatch = ContactsDossierFormat.BuildView(noRivals, ContactFilter.Rivals, 0, 24);
            Check.Equal(0, noMatch.filteredTotal, "Rivals filter empty");
            Check.Equal(0, noMatch.rows.Count, "no rows in empty filter");
            Check.Equal("No contacts in this filter.", noMatch.emptyLine, "empty filter line");
            Check.True(noMatch.detail == null, "no detail in empty filter");
            Check.True(noMatch.tabs[4] == "Rivals (0)", "Rivals tab count 0");

            // null / empty list -> No contacts yet.
            ContactsDossierView none = ContactsDossierFormat.BuildView(null, ContactFilter.All, 0, 24);
            Check.Equal(0, none.total, "null list total 0");
            Check.Equal("No contacts yet.", none.emptyLine, "null list empty line");
            Check.Equal(0, none.rows.Count, "null list no rows");
            Check.Equal("0 contacts \u00B7 0 friendly \u00B7 0 bought \u00B7 0 guarded \u00B7 0 flipped", none.subtitle, "null list subtitle counts all zero");
            Check.True(none.tabs[0] == "All (0)", "All tab (0)");
            Check.Equal(0, ContactsDossierFormat.BuildView(new List<ContactInput>(), ContactFilter.All, 0, 24).total, "empty list total 0");

            // paging: 30 contacts, page 12 -> window follows selection
            List<ContactInput> many = new List<ContactInput>();
            for (int i = 0; i < 30; i++) many.Add(Phase3Contact("c" + i, "Contact " + i, i % 2 == 0 ? "main" : "bond", "", "Ashford", "unknown", 0, 0, 0));
            ContactsDossierView page1 = ContactsDossierFormat.BuildView(many, ContactFilter.All, 5, 24);
            Check.Equal(12, page1.rows.Count, "page 1 has 12 rows");
            Check.Equal(0, page1.windowStart, "page 1 start 0");
            Check.Equal(12, page1.windowEnd, "page 1 end 12");
            Check.Equal(5, page1.rows[5].index, "row index absolute 5");
            ContactsDossierView page2 = ContactsDossierFormat.BuildView(many, ContactFilter.All, 15, 24);
            Check.Equal(12, page2.windowStart, "page 2 start 12");
            Check.Equal(24, page2.windowEnd, "page 2 end 24");
            Check.Equal(12, page2.rows[0].index, "page 2 first absolute index 12");
            Check.Equal(15, page2.rows[3].index, "page 2 selected row absolute 15");
            Check.True(page2.rows[3].selected, "page 2 selected row flagged");
            Check.Equal("Contact 15", page2.detail.name, "page 2 detail name");
            ContactsDossierView page3 = ContactsDossierFormat.BuildView(many, ContactFilter.All, 29, 24);
            Check.Equal(18, page3.windowStart, "page 3 start 18 (short last page fills the window)");
            Check.Equal(30, page3.windowEnd, "page 3 end 30");
            Check.Equal(12, page3.rows.Count, "page 3 has 12 rows");
            Check.Equal("Contacts 19\u201330 of 30", ContactsDossierFormat.WindowLine(page3.windowStart, page3.windowEnd, page3.filteredTotal), "page 3 window line");
        }

        // ------------------------------------------------------------------ 6. real Core: 68 contacts

        private static void ContactsDossier_RealCore_68_Contacts_Self_Friendly_Filters()
        {
            WorldCatalog catalog;
            GameManager gm = Phase3NewGame(Phase3LadderCatalog(true), out catalog);
            Check.Equal(20, catalog.playableCharacters.Count, "real catalog: 20 playable mains parsed");
            Check.Equal(16, catalog.bondCharacters.Count, "real catalog: 16 NPC bonds derived from the playables");
            Check.Equal(6, catalog.nemeses.Count, "real catalog: 6 nemeses parsed");
            Check.Equal(68, gm.Contacts.Count, "real Core: 68 contacts (20 + 16 + 26 lieutenants + 6)");

            // own character is friendly once the run has a character (character select path)
            gm.State.player.characterId = "mac_tulley";
            ReturnTrackRules.Ensure(gm.State, gm.Catalog);
            Check.Equal("mac_tulley", gm.ReturnTrack.characterId, "return track synced to the chosen character");
            Check.Equal("okane", gm.ReturnTrack.familyId, "return track familyId synced from the real asset");
            ContactRules.Refresh(gm.State, gm.Config, gm.Catalog, gm.State.tickIndex, null);
            ContactState self = gm.FindContact("mac_tulley");
            Check.True(self != null, "own character is a contact");
            Check.Equal("main", self.kind, "own character kind main");
            Check.Equal("okane", self.familyTag, "own character family okane");
            Check.Equal("friendly", self.status, "own character status friendly");
            Check.Equal("Cormac \"Mac\" Tulley", self.name, "own character name from the real asset");

            List<ContactInput> inputs = ContactInputs(gm);
            Check.Equal(68, inputs.Count, "68 contact inputs");
            int mains = 0, bonds = 0, crew = 0, rivals = 0;
            for (int i = 0; i < inputs.Count; i++)
            {
                if (inputs[i].kind == "main") mains++;
                else if (inputs[i].kind == "bond") bonds++;
                else if (inputs[i].kind == "lieutenant") crew++;
                else if (inputs[i].kind == "nemesis") rivals++;
            }
            Check.Equal(20, mains, "20 mains");
            Check.Equal(16, bonds, "16 bonds");
            Check.Equal(26, crew, "26 crew (lieutenants)");
            Check.Equal(6, rivals, "6 rivals (nemeses)");
            Check.Equal(20, ContactsDossierFormat.CountForFilter(inputs, ContactFilter.Mains), "Mains filter count 20");
            Check.Equal(16, ContactsDossierFormat.CountForFilter(inputs, ContactFilter.Bonds), "Bonds filter count 16");
            Check.Equal(26, ContactsDossierFormat.CountForFilter(inputs, ContactFilter.Crew), "Crew filter count 26");
            Check.Equal(6, ContactsDossierFormat.CountForFilter(inputs, ContactFilter.Rivals), "Rivals filter count 6");
            Check.Equal(68, ContactsDossierFormat.CountForFilter(inputs, ContactFilter.All), "All filter count 68");

            ContactsDossierView view = ContactsDossierFormat.BuildView(inputs, ContactFilter.All, 0, 24);
            Check.Equal(68, view.total, "view total 68");
            Check.Equal(68, view.filteredTotal, "view filtered 68");
            Check.Seq(new[] { "All (68)", "Mains (20)", "Bonds (16)", "Crew (26)", "Rivals (6)" }, view.tabs, "real tab counts");
            Check.Equal(12, view.rows.Count, "first page 12 rows");
            Check.Equal("Contacts 1\u201312 of 68", ContactsDossierFormat.WindowLine(view.windowStart, view.windowEnd, view.filteredTotal), "first page window line");
            int friendly = ContactsDossierFormat.CountStatus(inputs, "friendly");
            int guarded = ContactsDossierFormat.CountStatus(inputs, "guarded");
            int bought = ContactsDossierFormat.CountStatus(inputs, "bought");
            int flipped = ContactsDossierFormat.CountStatus(inputs, "flipped");
            Check.Equal(1, friendly, "only the player's own character is friendly at NewGame");
            Check.Equal(6, guarded, "6 guarded nemeses at NewGame");
            Check.Equal(0, bought, "0 bought");
            Check.Equal(0, flipped, "0 flipped");
            Check.Equal(ContactsDossierFormat.Subtitle(68, friendly, guarded, bought, flipped), view.subtitle, "subtitle matches real counts");
            Check.Equal("68 contacts \u00B7 1 friendly \u00B7 0 bought \u00B7 6 guarded \u00B7 0 flipped", view.subtitle, "real subtitle line");

            // self is the first main row? find the selected row by scanning the filtered main list
            List<ContactInput> mainInputs = ContactsDossierFormat.ApplyFilter(inputs, ContactFilter.Mains);
            int selfIndex = -1;
            for (int i = 0; i < mainInputs.Count; i++) if (mainInputs[i].npcId == "mac_tulley") selfIndex = i;
            Check.True(selfIndex >= 0, "own character found in the Mains filter");
            ContactsDossierView mainView = ContactsDossierFormat.BuildView(inputs, ContactFilter.Mains, selfIndex, 24);
            Check.Equal(20, mainView.filteredTotal, "Mains view 20");
            Check.Equal("Cormac \"Mac\" Tulley", mainView.detail.name, "Mains detail name");
            Check.Equal("Friendly", mainView.detail.statusWord, "Mains detail status word");
            Check.Equal("Friendly \u2014 an ally on your side.", mainView.detail.statusLine, "Mains detail status line");
            Check.True(mainView.detail.kindLine.StartsWith("Main \u00B7 O'Kane \u00B7 "), "Mains detail kind line: " + mainView.detail.kindLine);
            Check.Equal("Main", mainView.detail.kindWord, "Mains detail kind word");
            ContactRowView selfRow = null;
            for (int i = 0; i < mainView.rows.Count; i++) if (mainView.rows[i].selected) selfRow = mainView.rows[i];
            Check.True(selfRow != null, "selected row in the window");
            Check.Equal("Friendly", selfRow.statusWord, "self row status word");
            Check.Equal(ContactStatusTone.Green, selfRow.tone, "self row green");

            // a rival row: nemesis guarded with debt/favor only when non-zero
            ContactsDossierView rivalView = ContactsDossierFormat.BuildView(inputs, ContactFilter.Rivals, 0, 24);
            Check.Equal(6, rivalView.filteredTotal, "Rivals view 6");
            Check.Equal(6, rivalView.rows.Count, "Rivals rows 6");
            Check.Equal("Rival", rivalView.rows[0].kindWord, "Rivals kind word");
            Check.Equal("Guarded", rivalView.rows[0].statusWord, "Rivals status word guarded at NewGame");
            Check.Equal(ContactStatusTone.Amber, rivalView.rows[0].tone, "rival tone amber (guarded)");
        }

        // ------------------------------------------------------------------ 7. source guards

        private static void Phase3Screens_Static_SourceGuards()
        {
            string charterFmt = ReadSource("Gameplay/Economy/CharterBoardFormat.cs");
            string contactsFmt = ReadSource("Gameplay/Economy/ContactsDossierFormat.cs");
            string charterUi = ReadSource("UI/CharterBoardUI.cs");
            string contactsUi = ReadSource("UI/ContactsDossierUI.cs");

            string[] allowedUsings = { "using System;", "using System.Collections.Generic;", "using System.Globalization;", "using System.Text;" };
            string[] charterLines = charterFmt.Split('\n');
            string[] contactLines = contactsFmt.Split('\n');
            for (int i = 0; i < charterLines.Length; i++)
            {
                string line = charterLines[i].Trim();
                if (line.StartsWith("using ")) Check.True(Array.IndexOf(allowedUsings, line) >= 0, "CharterBoardFormat BCL usings only: " + line);
            }
            for (int i = 0; i < contactLines.Length; i++)
            {
                string line = contactLines[i].Trim();
                if (line.StartsWith("using ")) Check.True(Array.IndexOf(allowedUsings, line) >= 0, "ContactsDossierFormat BCL usings only: " + line);
            }
            Check.False(CodeOnly(charterFmt).Contains("UnityEngine"), "CharterBoardFormat has no UnityEngine");
            Check.False(CodeOnly(charterFmt).Contains("Underlord.Core"), "CharterBoardFormat has no Core dependency");
            Check.False(CodeOnly(contactsFmt).Contains("UnityEngine"), "ContactsDossierFormat has no UnityEngine");
            Check.False(CodeOnly(contactsFmt).Contains("Underlord.Core"), "ContactsDossierFormat has no Core dependency");
            Check.False(charterFmt.Contains("System.Random") || charterFmt.Contains("DateTime") || charterFmt.Contains("Guid"), "CharterBoardFormat no dice/clocks");
            Check.False(contactsFmt.Contains("System.Random") || contactsFmt.Contains("DateTime") || contactsFmt.Contains("Guid"), "ContactsDossierFormat no dice/clocks");

            // CharterBoardUI: Meta IScreen, timeScale 0 owned, real Core verbs, no state writes
            Check.True(charterUi.Contains("public sealed class CharterBoardUI : MonoBehaviour, IScreen"), "CharterBoardUI implements IScreen");
            Check.True(charterUi.Contains("RuntimeScreenId = \"charter_board\""), "charter_board screen id");
            Check.True(charterUi.Contains("UILayer.Meta"), "layer Meta");
            Check.True(charterUi.Contains("public bool PausesTime { get { return true; } }"), "PausesTime true (Meta, timeScale 0)");
            Check.True(charterUi.Contains("SortOrderValue = 23") && charterUi.Contains("SortOrder { get { return SortOrderValue; } }"), "SortOrder 23");
            Check.True(charterUi.Contains("public static CharterBoardUI Instance"), "static Instance + OpenIfAvailable");
            Check.True(charterUi.Contains("public static Action OnClosed"), "static OnClosed");
            Check.True(charterUi.Contains("public bool IsVisible { get { return IsOpen; } }"), "IsVisible mirrors IsOpen");
            Check.True(charterUi.Contains("gm.TryForceHead("), "force calls GameManager.TryForceHead");
            Check.True(charterUi.Contains("CharterBoardFormat.ForceFeedback("), "feedback via CharterBoardFormat.ForceFeedback");
            Check.True(charterUi.Contains("CharterBoardFormat.BuildView("), "view via CharterBoardFormat.BuildView");
            Check.True(charterUi.Contains("UIScreenStack.Register(this)") && charterUi.Contains("UIScreenStack.Unregister(this)") && charterUi.Contains("UIScreenStack.Sync(this)"), "UIScreenStack registration + sync");
            Check.True(charterUi.Contains("CHARTER_Panel"), "CHARTER_Panel node name via formatter");
            Check.True(charterUi.Contains("IPointerClickHandler"), "row clicks via EventSystem pointer handler");
            Check.True(charterUi.Contains("ENABLE_LEGACY_INPUT_MANAGER"), "legacy Input guarded");
            Check.True(charterUi.Contains("CharterBoardFormat.KeyAction("), "keys routed through pure KeyAction map");
            Check.True(charterUi.Contains("GameEvents.OnStateReplaced") && charterUi.Contains("GameEvents.OnReturnTrackChanged"), "subscribes to state + return-track events");
            // input ownership: legacy keys only while top; timeScale via the SaveLoadUI/ConfirmModalUI owner pattern
            Check.True(charterUi.Contains("if (!UIScreenStack.IsTop(this)) return;"), "CharterBoardUI legacy keys gated by IsTop");
            Check.True(charterUi.Contains("_inheritedExternalOwner") && charterUi.Contains("UIScreenStack.ExternalTimeScaleOwner") && charterUi.Contains("UIScreenStack.AnyOtherPausingScreen(this)"), "CharterBoardUI inherits/releases the external timeScale owner");
            Check.True(charterUi.Contains("Time.timeScale = 0f;") && charterUi.Contains("Time.timeScale = 1f;"), "CharterBoardUI freezes/restores timeScale inside its ownership helpers");
            Check.True(charterUi.Contains("private void OnDestroy()") && charterUi.Contains("ReleaseTimeScale();"), "CharterBoardUI releases timeScale on OnDisable/OnDestroy");
            Check.False(CodeOnly(charterUi).Contains(".witnessedHeads.Add(") || CodeOnly(charterUi).Contains(".forcedHeads.Add(") || CodeOnly(charterUi).Contains(".fragments.Add("), "CharterBoardUI never writes Core state directly");
            // CharterBoardHotkey lives in its own file (built-player fix: one MonoBehaviour per file, Unity level serialization).
            string charterHotkey = ReadSource("UI/CharterBoardHotkey.cs");
            Check.False(charterUi.Contains("class CharterBoardHotkey"), "CharterBoardHotkey NOT in CharterBoardUI.cs (own file per Unity rule)");
            Check.True(charterHotkey.Contains("class CharterBoardHotkey"), "CharterBoardHotkey in CharterBoardHotkey.cs");
            Check.True(charterHotkey.Contains("KeyCode openKey = KeyCode.J"), "hotkey J");
            Check.True(charterHotkey.Contains("UIScreenRules.WorldInputBlocked"), "hotkey gated by WorldInputBlocked");
            Check.True(charterHotkey.Contains("CharterBoardUI.OpenIfAvailable()"), "hotkey opens the board");

            // ContactsDossierUI: Meta IScreen, read-only, filters/keys/hotkey
            Check.True(contactsUi.Contains("public sealed class ContactsDossierUI : MonoBehaviour, IScreen"), "ContactsDossierUI implements IScreen");
            Check.True(contactsUi.Contains("RuntimeScreenId = \"contacts_dossier\""), "contacts_dossier screen id");
            Check.True(contactsUi.Contains("UILayer.Meta"), "layer Meta");
            Check.True(contactsUi.Contains("public bool PausesTime { get { return true; } }"), "PausesTime true (Meta, timeScale 0)");
            Check.True(contactsUi.Contains("SortOrderValue = 23"), "SortOrder 23");
            Check.True(contactsUi.Contains("public static ContactsDossierUI Instance"), "static Instance + OpenIfAvailable");
            Check.True(contactsUi.Contains("public static Action OnClosed"), "static OnClosed");
            Check.True(contactsUi.Contains("public bool IsVisible { get { return IsOpen; } }"), "IsVisible mirrors IsOpen");
            Check.True(contactsUi.Contains("gm.Contacts"), "reads gm.Contacts");
            Check.True(contactsUi.Contains("ContactsDossierFormat.BuildView("), "view via ContactsDossierFormat.BuildView");
            Check.True(contactsUi.Contains("ContactsDossierFormat.KeyAction("), "keys routed through pure KeyAction map");
            Check.True(contactsUi.Contains("UIScreenStack.Register(this)") && contactsUi.Contains("UIScreenStack.Unregister(this)") && contactsUi.Contains("UIScreenStack.Sync(this)"), "UIScreenStack registration + sync");
            Check.True(contactsUi.Contains("DOSSIER_Panel"), "DOSSIER_Panel node name via formatter");
            Check.True(contactsUi.Contains("IPointerClickHandler"), "row/tab clicks via EventSystem pointer handler");
            Check.True(contactsUi.Contains("ENABLE_LEGACY_INPUT_MANAGER"), "legacy Input guarded");
            Check.True(contactsUi.Contains("GameEvents.OnStateReplaced") && contactsUi.Contains("GameEvents.OnContactsChanged"), "subscribes to state + contacts events");
            // input ownership: legacy keys only while top; timeScale via the SaveLoadUI/ConfirmModalUI owner pattern
            Check.True(contactsUi.Contains("if (!UIScreenStack.IsTop(this)) return;"), "ContactsDossierUI legacy keys gated by IsTop");
            Check.True(contactsUi.Contains("_inheritedExternalOwner") && contactsUi.Contains("UIScreenStack.ExternalTimeScaleOwner") && contactsUi.Contains("UIScreenStack.AnyOtherPausingScreen(this)"), "ContactsDossierUI inherits/releases the external timeScale owner");
            Check.True(contactsUi.Contains("Time.timeScale = 0f;") && contactsUi.Contains("Time.timeScale = 1f;"), "ContactsDossierUI freezes/restores timeScale inside its ownership helpers");
            Check.True(contactsUi.Contains("private void OnDestroy()") && contactsUi.Contains("ReleaseTimeScale();"), "ContactsDossierUI releases timeScale on OnDisable/OnDestroy");
            string contactsCode = CodeOnly(contactsUi);
            Check.False(contactsCode.Contains("gm.Try") || contactsCode.Contains(".contacts.Add(") || contactsCode.Contains(".contacts.Remove(") || contactsCode.Contains("State.contacts"), "dossier is read-only (no Core writes / verbs)");
            string contactsHotkey = ReadSource("UI/ContactsDossierHotkey.cs");
            Check.False(contactsUi.Contains("class ContactsDossierHotkey"), "ContactsDossierHotkey NOT in ContactsDossierUI.cs (own file per Unity rule)");
            Check.True(contactsHotkey.Contains("class ContactsDossierHotkey"), "ContactsDossierHotkey in ContactsDossierHotkey.cs");
            Check.True(contactsHotkey.Contains("KeyCode openKey = KeyCode.O"), "hotkey O");
            Check.True(contactsHotkey.Contains("UIScreenRules.WorldInputBlocked"), "hotkey gated by WorldInputBlocked");
            Check.True(contactsHotkey.Contains("ContactsDossierUI.OpenIfAvailable()"), "hotkey opens the dossier");

            // live-layer panels: IsTop guard, never touch timeScale
            string[] liveUi = { "UI/RecipeBenchUI.cs", "UI/ContainerScreenUI.cs", "UI/VehiclePanelUI.cs" };
            for (int i = 0; i < liveUi.Length; i++)
            {
                string src = ReadSource(liveUi[i]);
                Check.True(src.Contains("if (!UIScreenStack.IsTop(this)) return;"), liveUi[i] + " legacy keys gated by IsTop");
                Check.False(CodeOnly(src).Contains("Time.timeScale"), liveUi[i] + " never touches Time.timeScale");
            }
        }
    }
}
