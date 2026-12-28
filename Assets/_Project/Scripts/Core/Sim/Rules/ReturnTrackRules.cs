using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.Core
{
    /// <summary>State words of a head on the Charter &amp; Evidence Board (ReturnTrackHead.state).</summary>
    public static class ReturnHeadStates
    {
        public const string Seated = "seated";       // not standing yet; the house's city is not held
        public const string Hostile = "hostile";     // her city is held but the witness condition is unmet
        public const string Standing = "standing";   // witnessed — stands for the reading by right
        public const string Leverage = "leverage";   // forced past with a leverage token (ruthless reading)
    }

    /// <summary>One Charter strip row of the board (read-only view).</summary>
    public sealed class ReturnTrackStrip
    {
        public string id = "";
        public int order = 0;
        public string cityId = "";
        public string cityName = "";
        public string clause = "";
        public string label = "";
        public bool owned = false;
    }

    /// <summary>One counter-con proof row of the board (read-only view).</summary>
    public sealed class ReturnTrackProof
    {
        public string id = "";
        public string label = "";
        public bool held = false;
    }

    /// <summary>One head row of the board (read-only view).</summary>
    public sealed class ReturnTrackHead
    {
        public string id = "";
        public string houseId = "";
        public string name = "";
        public string title = "";
        public string label = "";
        public bool witnessed = false;
        public bool forced = false;
        public string state = ReturnHeadStates.Seated;
        public bool leverageAvailable = false;
    }

    /// <summary>Read-only snapshot of the Charter &amp; Evidence Board (GameManager.ReturnTrack).</summary>
    public sealed class ReturnTrackView
    {
        public string characterId = "";
        public string familyId = "";
        public List<ReturnTrackStrip> strips = new List<ReturnTrackStrip>();
        public int fragmentsOwned = 0;
        public int fragmentsTotal = 8;
        public List<ReturnTrackProof> proofs = new List<ReturnTrackProof>();
        public int proofsHeld = 0;
        public int proofsTotal = 3;
        public List<ReturnTrackHead> heads = new List<ReturnTrackHead>();
        public int headsStanding = 0;
        public int headsForced = 0;
        public int headsTotal = 3;
        public List<string> leverageTokens = new List<string>();
        /// <summary>True when any head was forced with a leverage token (Iron Don and Legitimate Tycoon are locked).</summary>
        public bool ruthless = false;
        /// <summary>All 8 strips held and every head either standing (witnessed) or forced (leverage) — The Reading opens.</summary>
        public bool readyForReading = false;
    }

    /// <summary>
    /// Phase 3 (v13) — the Return track: 8 Charter strips, 3 Heads, 3 counter-con proofs and
    /// leverage tokens. Pure, deterministic, engine-free; called from GameManager.
    ///
    /// The board fills through existing gameplay (ReturnTrackRules.Refresh, run on every
    /// GameManager refresh / tick):
    ///   Charter strips (charter_1..charter_8, one per corridor city in ladder order
    ///     EmpireRules.LadderCity rank 0..7): the player controls that city
    ///     (ownerFactionId == player) → charter_fragment_found.
    ///   Proofs (counter-con):
    ///     proof_box_118      a shell company has been formed (ShellRules.Count >= 1) — proof_found
    ///     proof_exhibit_14   the RICO case file holds at least returnProofEvidenceCount pieces
    ///                        of evidence (CaseFileRules.Count) — proof_found
    ///     proof_yvette_tape  at least returnProofStoryletCount storylets resolved
    ///                        (PlayerProgress.storyletHistory) — proof_found
    ///   Heads (heads of the three houses; home cities are ladder ranks 0, 1 and 4 —
    ///     O'Kane / Beaumont / Halloran per story-bible §8.1):
    ///     head_1 Siobhan O'Kane   controls rank 0 AND Respect >= returnHeadRespect
    ///     head_2 Céleste Beaumont controls rank 1 AND proof_box_118 held
    ///     head_3 Maeve Halloran   controls rank 4 AND proof_exhibit_14 held
    ///     → head_secured, head goes to witnessedHeads (state "standing").
    ///   Leverage tokens: every defeated nemesis mints one token, in house order
    ///     (okane → beaumont → halloran; at most one per house). GameManager.TryForceHead
    ///     spends a token for that head's house to put the head in forcedHeads (state
    ///     "leverage"): a forced head makes the reading ruthless — Iron Don and Legitimate
    ///     Tycoon are locked (ReturnTrackRules.IsEndingLockedByReading). The legacy
    ///     EndingRules evaluation is NOT gated by the track, so the existing endings and win
    ///     conditions keep working unchanged.
    ///
    /// ReadyForReading = all 8 strips held AND every head witnessed or forced.
    /// </summary>
    public static class ReturnTrackRules
    {
        public const string FragmentPrefix = "charter_";
        public const string HeadPrefix = "head_";
        public const string ProofBox118 = "proof_box_118";
        public const string ProofExhibit14 = "proof_exhibit_14";
        public const string ProofYvetteTape = "proof_yvette_tape";
        public const int FragmentCount = 8;
        public const int HeadCount = 3;
        public const int ProofCount = 3;

        // The eight Charter clauses, in corridor ladder order (story-bible §7).
        private static readonly string[] Clauses =
        {
            "the first still", "the first dollar", "the hands", "the word",
            "the keeping", "the arithmetic", "the seal", "the chair"
        };

        // The three Heads of the houses (story-bible §8.1) and the ladder rank of each house's city.
        private static readonly string[] HeadIds = { "head_1", "head_2", "head_3" };
        private static readonly string[] HeadHouses = { "okane", "beaumont", "halloran" };
        private static readonly string[] HouseLabels = { "O'Kane", "Beaumont", "Halloran" };
        private static readonly string[] HeadNames = { "Siobhan O'Kane", "C\u00e9leste Beaumont", "Maeve Halloran" };
        private static readonly string[] HeadTitles = { "the Mother of the Corridor", "the Queen of the Strip", "the Mountain Mother" };
        private static readonly int[] HeadHomeRank = { 0, 1, 4 };

        private static readonly string[] ProofIds = { ProofBox118, ProofExhibit14, ProofYvetteTape };
        private static readonly string[] ProofLabels =
        {
            "Box 118 \u2014 cage slips signed R.M.",
            "Exhibit 14 \u2014 the 9 October audit",
            "Yvette's tape \u2014 Kane's hand on the wire"
        };

        /// <summary>Display label of a house id ("okane" -> "O'Kane", "beaumont" -> "Beaumont", "halloran" -> "Halloran"); unknown ids pass through.</summary>
        public static string HouseLabel(string houseId)
        {
            for (int i = 0; i < HeadHouses.Length; i++) if (HeadHouses[i] == houseId) return HouseLabels[i];
            return houseId ?? "";
        }

        /// <summary>"charter_N" for a 1-based strip order 1..8.</summary>
        public static string FragmentId(int order)
        {
            return FragmentPrefix + order.ToString(CultureInfo.InvariantCulture);
        }

        public static bool IsKnownFragment(string id)
        {
            for (int i = 1; i <= FragmentCount; i++) if (FragmentId(i) == id) return true;
            return false;
        }

        public static bool IsKnownProof(string id)
        {
            for (int i = 0; i < ProofIds.Length; i++) if (ProofIds[i] == id) return true;
            return false;
        }

        public static int HeadIndex(string headId)
        {
            for (int i = 0; i < HeadIds.Length; i++) if (HeadIds[i] == headId) return i;
            return -1;
        }

        public static string HeadIdForHouse(string houseId)
        {
            for (int i = 0; i < HeadHouses.Length; i++) if (HeadHouses[i] == houseId) return HeadIds[i];
            return "";
        }

        /// <summary>Null-safe setup: creates the track, repairs null lists and syncs characterId / familyId.</summary>
        public static void Ensure(WorldState state, WorldCatalog catalog)
        {
            if (state == null || state.player == null) return;
            if (state.player.returnTrack == null) state.player.returnTrack = new ReturnTrackState();
            ReturnTrackState rt = state.player.returnTrack;
            if (rt.fragments == null) rt.fragments = new List<string>();
            if (rt.proofs == null) rt.proofs = new List<string>();
            if (rt.witnessedHeads == null) rt.witnessedHeads = new List<string>();
            if (rt.forcedHeads == null) rt.forcedHeads = new List<string>();
            if (rt.leverageTokens == null) rt.leverageTokens = new List<string>();
            rt.characterId = state.player.characterId ?? "";
            PlayableCharacterData def = catalog != null && rt.characterId.Length > 0 ? catalog.FindPlayableCharacter(rt.characterId) : null;
            rt.familyId = def != null ? (def.familyId ?? "") : (rt.familyId ?? "");
            if (rt.leverageMinted < 0) rt.leverageMinted = 0;
        }

        /// <summary>
        /// Fills the board from the live state (see the class summary for the triggers). Returns
        /// true when anything changed; new WorldEvents are logged to state.log and appended to
        /// `events` (so GameManager can raise them on the bus).
        /// </summary>
        public static bool Refresh(WorldState state, BalanceConfig cfg, WorldCatalog catalog, long tick, List<WorldEvent> events)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return false;
            Ensure(state, catalog);
            ReturnTrackState rt = state.player.returnTrack;
            bool changed = false;
            string cityId = state.player.currentCityId ?? "";

            // 1. Charter strips: one per corridor city the player controls (ladder order).
            for (int order = 1; order <= FragmentCount; order++)
            {
                string fragmentId = FragmentId(order);
                if (rt.fragments.Contains(fragmentId)) continue;
                CityData city = EmpireRules.LadderCity(catalog, order - 1);
                if (city == null) continue;
                CityState cs = state.FindCity(city.id);
                if (cs == null || cs.ownerFactionId != OwnerIds.Player) continue;
                rt.fragments.Add(fragmentId);
                changed = true;
                string label = StripLabel(city, order - 1);
                LogEvent(state, cfg, tick, city.id, WorldEventTypes.CharterFragmentFound,
                    "Charter strip found \u2014 " + label + ".", events);
            }

            // 2. Counter-con proofs.
            if (!rt.proofs.Contains(ProofBox118) && ShellRules.Count(state) >= 1)
            {
                rt.proofs.Add(ProofBox118);
                changed = true;
                LogEvent(state, cfg, tick, cityId, WorldEventTypes.ProofFound, "Proof found \u2014 " + ProofLabels[0] + ".", events);
            }
            if (!rt.proofs.Contains(ProofExhibit14) && CaseFileRules.Count(state) >= Math.Max(1, cfg.returnProofEvidenceCount))
            {
                rt.proofs.Add(ProofExhibit14);
                changed = true;
                LogEvent(state, cfg, tick, cityId, WorldEventTypes.ProofFound, "Proof found \u2014 " + ProofLabels[1] + ".", events);
            }
            int storylets = state.player.storyletHistory != null ? state.player.storyletHistory.Count : 0;
            if (!rt.proofs.Contains(ProofYvetteTape) && storylets >= Math.Max(1, cfg.returnProofStoryletCount))
            {
                rt.proofs.Add(ProofYvetteTape);
                changed = true;
                LogEvent(state, cfg, tick, cityId, WorldEventTypes.ProofFound, "Proof found \u2014 " + ProofLabels[2] + ".", events);
            }

            // 3. Heads: each stands when her house's witness condition is met.
            for (int h = 0; h < HeadCount; h++)
            {
                string headId = HeadIds[h];
                if (rt.witnessedHeads.Contains(headId) || rt.forcedHeads.Contains(headId)) continue;
                if (!HeadWitnessCondition(state, cfg, catalog, h)) continue;
                rt.witnessedHeads.Add(headId);
                changed = true;
                LogEvent(state, cfg, tick, cityId, WorldEventTypes.HeadSecured,
                    "Head secured \u2014 " + HeadNames[h] + " " + HeadTitles[h] + " stands for the reading.", events);
            }

            // 4. Leverage tokens: one per defeated nemesis, in house order.
            int defeated = 0;
            if (state.player.nemeses != null)
            {
                for (int i = 0; i < state.player.nemeses.Count; i++)
                {
                    NemesisState n = state.player.nemeses[i];
                    if (n != null && n.defeated) defeated++;
                }
            }
            int target = defeated < HeadCount ? defeated : HeadCount;
            while (rt.leverageMinted < target)
            {
                string house = HeadHouses[rt.leverageMinted % HeadCount];
                rt.leverageTokens.Add(house);
                rt.leverageMinted++;
                changed = true;
            }

            return changed;
        }

        /// <summary>The witness condition of head index h (0 O'Kane, 1 Beaumont, 2 Halloran).</summary>
        public static bool HeadWitnessCondition(WorldState state, BalanceConfig cfg, WorldCatalog catalog, int headIndex)
        {
            if (state == null || state.player == null || cfg == null || catalog == null) return false;
            if (headIndex < 0 || headIndex >= HeadCount) return false;
            CityData city = EmpireRules.LadderCity(catalog, HeadHomeRank[headIndex]);
            if (city == null) return false;
            CityState cs = state.FindCity(city.id);
            if (cs == null || cs.ownerFactionId != OwnerIds.Player) return false;
            ReturnTrackState rt = state.player.returnTrack;
            bool hasProofBox = rt != null && rt.proofs != null && rt.proofs.Contains(ProofBox118);
            bool hasProofExhibit = rt != null && rt.proofs != null && rt.proofs.Contains(ProofExhibit14);
            if (headIndex == 0) return state.player.respect >= cfg.returnHeadRespect;
            if (headIndex == 1) return hasProofBox;
            return hasProofExhibit;
        }

        /// <summary>
        /// Spends a leverage token for the head's house to force the head (state "leverage").
        /// Refusals: "unknown head: '…'", "head already stands", "head already forced",
        /// "no leverage token for the &lt;house&gt; house".
        /// </summary>
        public static CoreResult TryForceHead(WorldState state, BalanceConfig cfg, string headId, List<WorldEvent> events = null)
        {
            if (state == null || state.player == null) return CoreResult.Fail("state unavailable");
            int h = HeadIndex(headId);
            if (h < 0) return CoreResult.Fail("unknown head: '" + (headId ?? "") + "'");
            if (state.player.returnTrack == null) state.player.returnTrack = new ReturnTrackState();
            ReturnTrackState rt = state.player.returnTrack;
            if (rt.witnessedHeads == null) rt.witnessedHeads = new List<string>();
            if (rt.forcedHeads == null) rt.forcedHeads = new List<string>();
            if (rt.leverageTokens == null) rt.leverageTokens = new List<string>();
            if (rt.witnessedHeads.Contains(headId)) return CoreResult.Fail("head already stands");
            if (rt.forcedHeads.Contains(headId)) return CoreResult.Fail("head already forced");
            string house = HeadHouses[h];
            int tokenIndex = -1;
            for (int i = 0; i < rt.leverageTokens.Count; i++) if (rt.leverageTokens[i] == house) { tokenIndex = i; break; }
            if (tokenIndex < 0) return CoreResult.Fail("no leverage token for the " + house + " house");
            rt.leverageTokens.RemoveAt(tokenIndex);
            rt.forcedHeads.Add(headId);
            return CoreResult.Ok();
        }

        /// <summary>
        /// True when the Reading's ruthless rule locks this ending: any forced head locks Iron Don
        /// (ending_untouchable) and Legitimate Tycoon (ending_kingpin); King of Ashes and The
        /// Ghost stay open. Advisory for the Reading UI — EndingRules.Evaluate is unchanged.
        /// </summary>
        public static bool IsEndingLockedByReading(WorldState state, string endingId)
        {
            if (state == null || state.player == null || state.player.returnTrack == null) return false;
            ReturnTrackState rt = state.player.returnTrack;
            if (rt.forcedHeads == null || rt.forcedHeads.Count == 0) return false;
            return endingId == RunOutcomes.EndingUntouchable || endingId == RunOutcomes.EndingKingpin;
        }

        /// <summary>Read-only snapshot for the Charter &amp; Evidence Board (GameManager.ReturnTrack).</summary>
        public static ReturnTrackView BuildView(WorldState state, BalanceConfig cfg, WorldCatalog catalog)
        {
            ReturnTrackView view = new ReturnTrackView();
            view.fragmentsTotal = FragmentCount;
            view.proofsTotal = ProofCount;
            view.headsTotal = HeadCount;
            if (state == null || state.player == null) return view;
            Ensure(state, catalog);
            ReturnTrackState rt = state.player.returnTrack;
            view.characterId = rt.characterId ?? "";
            view.familyId = rt.familyId ?? "";

            for (int i = 0; i < FragmentCount; i++)
            {
                string id = FragmentId(i + 1);
                CityData city = catalog != null ? EmpireRules.LadderCity(catalog, i) : null;
                ReturnTrackStrip strip = new ReturnTrackStrip();
                strip.id = id;
                strip.order = i + 1;
                strip.cityId = city != null ? (city.id ?? "") : "";
                strip.cityName = city != null ? (city.displayName ?? "") : "";
                strip.clause = Clauses[i];
                strip.label = StripLabel(city, i);
                strip.owned = rt.fragments.Contains(id);
                if (strip.owned) view.fragmentsOwned++;
                view.strips.Add(strip);
            }
            for (int i = 0; i < ProofCount; i++)
            {
                ReturnTrackProof proof = new ReturnTrackProof();
                proof.id = ProofIds[i];
                proof.label = ProofLabels[i];
                proof.held = rt.proofs.Contains(ProofIds[i]);
                if (proof.held) view.proofsHeld++;
                view.proofs.Add(proof);
            }
            bool allHeadsSettled = true;
            for (int h = 0; h < HeadCount; h++)
            {
                string headId = HeadIds[h];
                ReturnTrackHead head = new ReturnTrackHead();
                head.id = headId;
                head.houseId = HeadHouses[h];
                head.name = HeadNames[h];
                head.title = HeadTitles[h];
                head.label = HeadNames[h] + " \u2014 " + HeadTitles[h];
                head.witnessed = rt.witnessedHeads.Contains(headId);
                head.forced = rt.forcedHeads.Contains(headId);
                head.leverageAvailable = !head.witnessed && !head.forced && rt.leverageTokens.Contains(HeadHouses[h]);
                bool controlsHome = false;
                CityData home = catalog != null ? EmpireRules.LadderCity(catalog, HeadHomeRank[h]) : null;
                if (home != null)
                {
                    CityState cs = state.FindCity(home.id);
                    controlsHome = cs != null && cs.ownerFactionId == OwnerIds.Player;
                }
                if (head.forced) head.state = ReturnHeadStates.Leverage;
                else if (head.witnessed) head.state = ReturnHeadStates.Standing;
                else head.state = controlsHome ? ReturnHeadStates.Hostile : ReturnHeadStates.Seated;
                if (head.witnessed) view.headsStanding++;
                if (head.forced) view.headsForced++;
                if (!head.witnessed && !head.forced) allHeadsSettled = false;
                view.heads.Add(head);
            }
            view.leverageTokens.AddRange(rt.leverageTokens);
            view.ruthless = view.headsForced > 0;
            view.readyForReading = view.fragmentsOwned >= FragmentCount && allHeadsSettled;
            return view;
        }

        private static string StripLabel(CityData city, int index)
        {
            string clause = Clauses[index];
            string cityName = city != null ? (city.displayName ?? "") : "";
            return cityName.Length > 0 ? cityName + " \u2014 " + clause : clause;
        }

        private static void LogEvent(WorldState state, BalanceConfig cfg, long tick, string cityId, string type, string summary, List<WorldEvent> events)
        {
            WorldEvent evt = new WorldEvent(tick, cityId ?? "", type, OwnerIds.Player, "", summary);
            state.AddEvent(evt, cfg.maxEventLogEntries);
            if (events != null) events.Add(evt);
        }
    }
}
