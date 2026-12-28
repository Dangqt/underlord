using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>State of a house head on the Charter &amp; Evidence Board (mirrors Core ReturnHeadStates).</summary>
    public enum CharterHeadState
    {
        Seated = 0,
        Hostile = 1,
        Standing = 2,
        Leverage = 3
    }

    /// <summary>Logical actions of the Charter &amp; Evidence Board (CharterBoardFormat.KeyAction maps key names to these).</summary>
    public enum CharterBoardKey
    {
        None = 0,
        Up = 1,
        Down = 2,
        Force = 3,
        Close = 4
    }

    /// <summary>Plain input for one Charter strip holder (built from Core ReturnTrackView.strips by the UI).</summary>
    public sealed class CharterStripInput
    {
        public int order;
        public string cityId = "";
        public string cityName = "";
        public string clause = "";
        public string label = "";
        public bool owned;
    }

    /// <summary>Plain input for one head row (built from Core ReturnTrackView.heads).</summary>
    public sealed class CharterHeadInput
    {
        public string id = "";
        public string houseId = "";
        public string name = "";
        public string title = "";
        /// <summary>Core state word: seated / hostile / standing / leverage.</summary>
        public string state = "";
        public bool witnessed;
        public bool forced;
        public bool leverageAvailable;
    }

    /// <summary>Plain input for one counter-con proof row (built from Core ReturnTrackView.proofs).</summary>
    public sealed class CharterProofInput
    {
        public string id = "";
        public string label = "";
        public bool held;
    }

    /// <summary>One of the eight strip-holder cards (roman numeral, city, clause, owned / empty).</summary>
    public sealed class CharterStripView
    {
        public int index;
        public int order;
        public string roman = "";
        public string cityId = "";
        public string cityName = "";
        public string clause = "";
        public string label = "";
        public bool owned;
        /// <summary>One-line holder text: "I  Ashford — the first still" (owned) / "II  — (empty)" (unowned).</summary>
        public string holderText = "";
        /// <summary>"owned" / "empty".</summary>
        public string stateTag = "";
    }

    /// <summary>One head row of the board.</summary>
    public sealed class CharterHeadView
    {
        public int index;
        public string id = "";
        public string houseId = "";
        /// <summary>House tag: O'Kane / Beaumont / Halloran.</summary>
        public string houseTag = "";
        public string name = "";
        public string title = "";
        /// <summary>"Siobhan O'Kane — the Mother of the Corridor".</summary>
        public string nameTitle = "";
        public CharterHeadState state = CharterHeadState.Seated;
        /// <summary>"seated" / "hostile" / "standing" / "leverage".</summary>
        public string stateKey = "";
        /// <summary>Copy line: "Standing — witnessed, stands by right." / "Forced — leverage (no witness)." / ...</summary>
        public string stateLine = "";
        /// <summary>"[x]" witnessed, "[L]" forced with leverage, "[ ]" neither.</summary>
        public string witnessBox = "[ ]";
        public bool witnessed;
        public bool forced;
        /// <summary>True when a leverage token for this house is held and the head is neither standing nor forced.</summary>
        public bool canForce;
        public bool selected;
    }

    /// <summary>One counter-con proof row.</summary>
    public sealed class CharterProofView
    {
        public int index;
        public string id = "";
        /// <summary>Short label before " — ": "Box 118" / "Exhibit 14" / "Yvette's tape".</summary>
        public string shortLabel = "";
        /// <summary>Core label ("Box 118 — cage slips signed R.M.").</summary>
        public string label = "";
        /// <summary>"[x]" held / "[ ]" missing.</summary>
        public string box = "[ ]";
        /// <summary>"[x] Box 118" / "[ ] Exhibit 14".</summary>
        public string line = "";
        public bool held;
    }

    /// <summary>The whole board view-model (built by CharterBoardFormat.BuildView).</summary>
    public sealed class CharterBoardView
    {
        public string title = CharterBoardFormat.Title;
        public string kicker = CharterBoardFormat.Kicker;
        /// <summary>"Strips 8 / 8 · Heads 3 / 3 · Proofs 2 / 3".</summary>
        public string progressLine = "";
        public List<CharterStripView> strips = new List<CharterStripView>();
        public List<CharterHeadView> heads = new List<CharterHeadView>();
        public List<CharterProofView> proofs = new List<CharterProofView>();
        /// <summary>"Leverage: 1 token" / "Leverage: no tokens".</summary>
        public string leverageLine = "";
        /// <summary>"READY FOR THE READING — eight strips, three heads." when every strip is held and every head is standing or forced; else "".</summary>
        public string readyBanner = "";
        /// <summary>Next-step hint when not ready (first unowned strip, else missing proof, else unsettled head); "" when ready.</summary>
        public string nextStep = "";
        public string hint = CharterBoardFormat.Hint;
        public int fragmentsOwned;
        public int fragmentsTotal;
        public int headsStanding;
        public int headsForced;
        public int headsTotal;
        public int proofsHeld;
        public int proofsTotal;
        public int leverageTokens;
        public bool readyForReading;
        public int selectedHead;
    }

    /// <summary>
    /// Pure, engine-free copy + view-model builders for the Phase 3 Charter &amp; Evidence Board
    /// (PM T-50): the eight strip holders, the three house heads with witness checkboxes (and
    /// leverage overrides), the counter-con proofs and the Reading readiness. No UnityEngine and
    /// no Core types: CharterBoardUI maps Core's ReturnTrackView into the plain inputs here and
    /// calls GameManager.TryForceHead for the force action.
    ///
    /// Copy: title THE CHARTER &amp; THE EVIDENCE, kicker THE READING, progress
    /// "Strips 8 / 8 · Heads 3 / 3 · Proofs 2 / 3", strips I..VIII ("I  Ashford — the first
    /// still" / "II  — (empty)"), heads ("Siobhan O'Kane — the Mother of the Corridor", house tag
    /// O'Kane / Beaumont / Halloran, witness box [x] / [L] / [ ], state line), proofs
    /// "[x] Box 118" / "[ ] Exhibit 14", leverage line "Leverage: 1 token", ready banner
    /// "READY FOR THE READING — eight strips, three heads.", next step "Next: take Cedar Crest to
    /// fill 7 / 8.", force feedback "Forced Siobhan O'Kane — the O'Kane seat stands." / Core
    /// error mapping, hint "[W/S] head · [F] force with leverage · [Esc] close".
    ///
    /// Every row / feedback line is clipped to RowMaxChars (64); null-safe everywhere.
    /// </summary>
    public static class CharterBoardFormat
    {
        // ------------------------------------------------------------------ copy / limits

        public const int RowMaxChars = 64;
        public const int FeedbackMaxChars = 64;
        public const int HintMaxChars = 64;

        public const string Title = "THE CHARTER & THE EVIDENCE";
        public const string Kicker = "THE READING";
        public const string StripsHeading = "THE EIGHT STRIPS";
        public const string HeadsHeading = "THE THREE HEADS";
        public const string ProofsHeading = "COUNTER-CON";
        public const string PanelName = "CHARTER_Panel";
        public const string Hint = "[W/S] head \u00B7 [F] force with leverage \u00B7 [Esc] close";
        public const string ForcePillLabel = "[F] Force with leverage";
        public const string ReadyBanner = "READY FOR THE READING \u2014 eight strips, three heads.";
        public const string EmptyHolderSuffix = "  \u2014 (empty)";
        public const string EmptyLine = "\u2014";
        public const string Dot = " \u00B7 ";
        public const string Separator = " \u2014 ";

        public const string StateSeatedKey = "seated";
        public const string StateHostileKey = "hostile";
        public const string StateStandingKey = "standing";
        public const string StateLeverageKey = "leverage";

        public const string StateLineSeated = "Seated \u2014 witness not yet called.";
        public const string StateLineHostile = "Hostile \u2014 her city is held, witness unmet.";
        public const string StateLineStanding = "Standing \u2014 witnessed, stands by right.";
        public const string StateLineLeverage = "Forced \u2014 leverage (no witness).";

        public const string WitnessBoxHeld = "[x]";
        public const string WitnessBoxForced = "[L]";
        public const string WitnessBoxEmpty = "[ ]";

        public const string LeveragePrefix = "Leverage: ";
        public const string LeverageNone = "no tokens";
        public const string NextPrefix = "Next: ";
        public const string NextStripVerb = "take ";
        public const string NextStripFill = " to fill ";
        public const string NextProofLine = "find the counter-con proofs";
        public const string NextHeadLine = "settle the ";
        public const string NextHeadSuffix = " head";
        public const string NoRunActive = "No run active.";
        public const string CouldNotForce = "Could not force the head.";
        public const string UnknownHead = "Unknown head.";
        public const string AlreadyStands = "Already stands \u2014 no leverage needed.";
        public const string AlreadyForced = "Already forced.";

        // ------------------------------------------------------------------ simple helpers

        /// <summary>Roman numeral of an order (1..8 -> I..VIII; other values -> the arabic number). </summary>
        public static string Roman(int order)
        {
            switch (order)
            {
                case 1: return "I";
                case 2: return "II";
                case 3: return "III";
                case 4: return "IV";
                case 5: return "V";
                case 6: return "VI";
                case 7: return "VII";
                case 8: return "VIII";
                case 9: return "IX";
                case 10: return "X";
                default: return order.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>House tag of a house id ("okane" -> "O'Kane", "beaumont" -> "Beaumont", "halloran" -> "Halloran"; unknown passes through, "" -> "—").</summary>
        public static string HouseTag(string houseId)
        {
            string id = (houseId ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case "okane": return "O'Kane";
                case "beaumont": return "Beaumont";
                case "halloran": return "Halloran";
                case "": return EmptyLine;
                default: return (houseId ?? "").Trim();
            }
        }

        /// <summary>Maps a Core head state word to the enum (unknown / empty -> Seated).</summary>
        public static CharterHeadState StateOf(string coreState)
        {
            switch ((coreState ?? "").Trim().ToLowerInvariant())
            {
                case StateStandingKey: return CharterHeadState.Standing;
                case StateLeverageKey: return CharterHeadState.Leverage;
                case StateHostileKey: return CharterHeadState.Hostile;
                default: return CharterHeadState.Seated;
            }
        }

        /// <summary>Stable string key of a head state ("seated" / "hostile" / "standing" / "leverage").</summary>
        public static string StateKey(CharterHeadState state)
        {
            switch (state)
            {
                case CharterHeadState.Standing: return StateStandingKey;
                case CharterHeadState.Leverage: return StateLeverageKey;
                case CharterHeadState.Hostile: return StateHostileKey;
                default: return StateSeatedKey;
            }
        }

        /// <summary>State copy line for a head row.</summary>
        public static string StateLine(CharterHeadState state)
        {
            switch (state)
            {
                case CharterHeadState.Standing: return StateLineStanding;
                case CharterHeadState.Leverage: return StateLineLeverage;
                case CharterHeadState.Hostile: return StateLineHostile;
                default: return StateLineSeated;
            }
        }

        /// <summary>Witness checkbox of a head: "[x]" witnessed, "[L]" forced with leverage, "[ ]" neither.</summary>
        public static string WitnessBox(bool witnessed, bool forced)
        {
            if (witnessed) return WitnessBoxHeld;
            if (forced) return WitnessBoxForced;
            return WitnessBoxEmpty;
        }

        /// <summary>Progress line: "Strips 8 / 8 · Heads 3 / 3 · Proofs 2 / 3" (heads = standing + forced, clamped to total).</summary>
        public static string ProgressLine(int stripsOwned, int stripsTotal, int headsStanding, int headsForced, int headsTotal, int proofsHeld, int proofsTotal)
        {
            int so = Clamp(stripsOwned, 0, stripsTotal);
            int st = stripsTotal < 0 ? 0 : stripsTotal;
            int hs = Clamp(headsStanding, 0, headsTotal) + Clamp(headsForced, 0, headsTotal);
            int ht = headsTotal < 0 ? 0 : headsTotal;
            if (hs > ht) hs = ht;
            int ph = Clamp(proofsHeld, 0, proofsTotal);
            int pt = proofsTotal < 0 ? 0 : proofsTotal;
            return Clip("Strips " + so.ToString(CultureInfo.InvariantCulture) + " / " + st.ToString(CultureInfo.InvariantCulture)
                + Dot + "Heads " + hs.ToString(CultureInfo.InvariantCulture) + " / " + ht.ToString(CultureInfo.InvariantCulture)
                + Dot + "Proofs " + ph.ToString(CultureInfo.InvariantCulture) + " / " + pt.ToString(CultureInfo.InvariantCulture), RowMaxChars);
        }

        /// <summary>"Leverage: 1 token" / "Leverage: 2 tokens" / "Leverage: no tokens".</summary>
        public static string LeverageLine(int tokens)
        {
            if (tokens <= 0) return LeveragePrefix + LeverageNone;
            return LeveragePrefix + tokens.ToString(CultureInfo.InvariantCulture) + (tokens == 1 ? " token" : " tokens");
        }

        /// <summary>Ready banner text when readyForReading, else "".</summary>
        public static string ReadyBannerLine(bool ready)
        {
            return ready ? ReadyBanner : "";
        }

        /// <summary>Short proof label: the part of the Core label before " — " ("Box 118 — cage slips signed R.M." -> "Box 118").</summary>
        public static string ProofShortLabel(string label)
        {
            string text = (label ?? "").Trim();
            if (text.Length == 0) return "";
            int cut = text.IndexOf(" \u2014 ", StringComparison.Ordinal);
            return cut > 0 ? text.Substring(0, cut).Trim() : text;
        }

        // ------------------------------------------------------------------ view builders

        /// <summary>Builds the strip holder cards (order = input.order, 1..8; roman numeral, owned/empty holder text).</summary>
        public static List<CharterStripView> BuildStrips(IList<CharterStripInput> strips)
        {
            List<CharterStripView> views = new List<CharterStripView>();
            if (strips == null) return views;
            for (int i = 0; i < strips.Count; i++)
            {
                CharterStripInput src = strips[i];
                if (src == null) continue;
                CharterStripView view = new CharterStripView();
                view.index = views.Count;
                view.order = src.order > 0 ? src.order : views.Count + 1;
                view.roman = Roman(view.order);
                view.cityId = src.cityId ?? "";
                view.cityName = src.cityName ?? "";
                view.clause = src.clause ?? "";
                view.label = src.label ?? "";
                view.owned = src.owned;
                view.stateTag = view.owned ? "owned" : "empty";
                view.holderText = view.owned
                    ? Clip(view.roman + "  " + view.cityName + Separator + view.clause, RowMaxChars)
                    : Clip(view.roman + EmptyHolderSuffix, RowMaxChars);
                views.Add(view);
            }
            return views;
        }

        /// <summary>Builds the three head rows (state enum/key/line, witness box, canForce = !standing &amp;&amp; !forced &amp;&amp; leverageAvailable).</summary>
        public static List<CharterHeadView> BuildHeads(IList<CharterHeadInput> heads, int selectedIndex)
        {
            List<CharterHeadView> views = new List<CharterHeadView>();
            if (heads == null) return views;
            for (int i = 0; i < heads.Count; i++)
            {
                CharterHeadInput src = heads[i];
                if (src == null) continue;
                CharterHeadView view = new CharterHeadView();
                view.index = views.Count;
                view.id = src.id ?? "";
                view.houseId = src.houseId ?? "";
                view.houseTag = HouseTag(src.houseId);
                view.name = src.name ?? "";
                view.title = src.title ?? "";
                view.nameTitle = Clip(view.name + Separator + view.title, RowMaxChars);
                view.witnessed = src.witnessed;
                view.forced = src.forced;
                if (view.forced) view.state = CharterHeadState.Leverage;
                else if (view.witnessed) view.state = CharterHeadState.Standing;
                else view.state = StateOf(src.state);
                view.stateKey = StateKey(view.state);
                view.stateLine = StateLine(view.state);
                view.witnessBox = WitnessBox(view.witnessed, view.forced);
                view.canForce = !view.witnessed && !view.forced && src.leverageAvailable;
                view.selected = view.index == selectedIndex;
                views.Add(view);
            }
            return views;
        }

        /// <summary>Builds the counter-con proof rows ("[x] Box 118" / "[ ] Exhibit 14").</summary>
        public static List<CharterProofView> BuildProofs(IList<CharterProofInput> proofs)
        {
            List<CharterProofView> views = new List<CharterProofView>();
            if (proofs == null) return views;
            for (int i = 0; i < proofs.Count; i++)
            {
                CharterProofInput src = proofs[i];
                if (src == null) continue;
                CharterProofView view = new CharterProofView();
                view.index = views.Count;
                view.id = src.id ?? "";
                view.label = src.label ?? "";
                view.shortLabel = ProofShortLabel(view.label);
                view.held = src.held;
                view.box = view.held ? WitnessBoxHeld : WitnessBoxEmpty;
                view.line = Clip(view.box + " " + view.shortLabel, RowMaxChars);
                views.Add(view);
            }
            return views;
        }

        /// <summary>Default selected head: first unsettled head (seated or hostile), else first forceable head, else 0; -1 when there are no heads.</summary>
        public static int DefaultHeadSelection(IList<CharterHeadView> heads)
        {
            if (heads == null || heads.Count == 0) return -1;
            for (int i = 0; i < heads.Count; i++)
            {
                CharterHeadView h = heads[i];
                if (h != null && h.state != CharterHeadState.Standing && h.state != CharterHeadState.Leverage) return i;
            }
            for (int i = 0; i < heads.Count; i++)
            {
                if (heads[i] != null && heads[i].canForce) return i;
            }
            return 0;
        }

        /// <summary>Wraps a selection index by delta over count rows (-1 when count &lt;= 0).</summary>
        public static int WrapSelection(int current, int count, int delta)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) current = 0;
            int next = (current + delta) % count;
            if (next < 0) next += count;
            return next;
        }

        /// <summary>
        /// Next-step hint when the board is not ready: first unowned strip ("Next: take Cedar
        /// Crest to fill 7 / 8."), else first missing proof ("Next: find the counter-con proofs (2
        /// / 3)."), else first unsettled head ("Next: settle the O'Kane head (1 / 3)."); "" when
        /// ready or nothing actionable.
        /// </summary>
        public static string NextStep(IList<CharterStripView> strips, IList<CharterHeadView> heads, IList<CharterProofView> proofs, bool ready)
        {
            if (ready) return "";
            if (strips != null)
            {
                int owned = 0;
                int total = 0;
                for (int i = 0; i < strips.Count; i++)
                {
                    if (strips[i] == null) continue;
                    total++;
                    if (strips[i].owned) owned++;
                }
                for (int i = 0; i < strips.Count; i++)
                {
                    CharterStripView s = strips[i];
                    if (s == null || s.owned) continue;
                    string city = string.IsNullOrEmpty(s.cityName) ? "the next city" : s.cityName;
                    int fill = owned + 1;
                    if (fill > total) fill = total;
                    return Clip(NextPrefix + NextStripVerb + city + NextStripFill + fill.ToString(CultureInfo.InvariantCulture)
                        + " / " + total.ToString(CultureInfo.InvariantCulture) + ".", RowMaxChars);
                }
            }
            if (proofs != null)
            {
                int held = 0;
                int total = proofs.Count;
                for (int i = 0; i < proofs.Count; i++) if (proofs[i] != null && proofs[i].held) held++;
                if (held < total)
                {
                    return Clip(NextPrefix + NextProofLine + " (" + held.ToString(CultureInfo.InvariantCulture) + " / "
                        + total.ToString(CultureInfo.InvariantCulture) + ").", RowMaxChars);
                }
            }
            if (heads != null)
            {
                int settled = 0;
                int total = heads.Count;
                for (int i = 0; i < heads.Count; i++)
                {
                    CharterHeadView h = heads[i];
                    if (h != null && (h.state == CharterHeadState.Standing || h.state == CharterHeadState.Leverage)) settled++;
                }
                for (int i = 0; i < heads.Count; i++)
                {
                    CharterHeadView h = heads[i];
                    if (h == null || h.state == CharterHeadState.Standing || h.state == CharterHeadState.Leverage) continue;
                    return Clip(NextPrefix + NextHeadLine + h.houseTag + NextHeadSuffix + " (" + settled.ToString(CultureInfo.InvariantCulture)
                        + " / " + total.ToString(CultureInfo.InvariantCulture) + ").", RowMaxChars);
                }
            }
            return "";
        }

        /// <summary>
        /// Feedback line for GameManager.TryForceHead: success "Forced Siobhan O'Kane — the O'Kane
        /// seat stands."; failure mapped from the Core error ("head already stands" -> "Already
        /// stands — no leverage needed.", "head already forced" -> "Already forced.", "no leverage
        /// token for the &lt;house&gt; house" -> "No leverage token for the &lt;House&gt; house.",
        /// "unknown head" -> "Unknown head."). Never null; clipped to 64.
        /// </summary>
        public static string ForceFeedback(bool success, string headName, string headHouseId, string coreError)
        {
            if (success)
            {
                string name = (headName ?? "").Trim();
                if (name.Length == 0) name = "the head";
                return Clip("Forced " + name + Separator + "the " + HouseTag(headHouseId) + " seat stands.", FeedbackMaxChars);
            }
            string err = (coreError ?? "").Trim();
            if (err.Length == 0) return CouldNotForce;
            string lower = err.ToLowerInvariant();
            if (lower.IndexOf("already stands", StringComparison.Ordinal) >= 0) return AlreadyStands;
            if (lower.IndexOf("already forced", StringComparison.Ordinal) >= 0) return AlreadyForced;
            if (lower.IndexOf("no leverage token for the", StringComparison.Ordinal) >= 0)
            {
                int start = lower.IndexOf("no leverage token for the", StringComparison.Ordinal) + "no leverage token for the".Length;
                int end = lower.IndexOf(" house", start, StringComparison.Ordinal);
                if (end > start)
                {
                    string houseId = lower.Substring(start, end - start).Trim();
                    string tag = HouseTag(houseId);
                    if (!string.IsNullOrEmpty(tag) && tag != EmptyLine)
                        return Clip("No leverage token for the " + tag + " house.", FeedbackMaxChars);
                }
                return Clip(err, FeedbackMaxChars);
            }
            if (lower.IndexOf("unknown head", StringComparison.Ordinal) >= 0) return UnknownHead;
            if (lower.IndexOf("state unavailable", StringComparison.Ordinal) >= 0) return CouldNotForce;
            return Clip(err, FeedbackMaxChars);
        }

        /// <summary>
        /// Builds the whole board view-model from the plain inputs: strips, heads (selected index
        /// clamped), proofs, progress line, leverage line, ready banner, next step and hint.
        /// Null-safe (null lists -> empty sections).
        /// </summary>
        public static CharterBoardView BuildView(IList<CharterStripInput> strips, IList<CharterHeadInput> heads, IList<CharterProofInput> proofs, int leverageTokens, int selectedHead)
        {
            CharterBoardView view = new CharterBoardView();
            view.strips = BuildStrips(strips);
            view.heads = BuildHeads(heads, selectedHead);
            view.proofs = BuildProofs(proofs);

            int fragmentsOwned = 0;
            for (int i = 0; i < view.strips.Count; i++) if (view.strips[i].owned) fragmentsOwned++;
            int standing = 0;
            int forced = 0;
            for (int i = 0; i < view.heads.Count; i++)
            {
                if (view.heads[i].state == CharterHeadState.Standing) standing++;
                else if (view.heads[i].state == CharterHeadState.Leverage) forced++;
            }
            int proofsHeld = 0;
            for (int i = 0; i < view.proofs.Count; i++) if (view.proofs[i].held) proofsHeld++;

            view.fragmentsOwned = fragmentsOwned;
            view.fragmentsTotal = view.strips.Count;
            view.headsStanding = standing;
            view.headsForced = forced;
            view.headsTotal = view.heads.Count;
            view.proofsHeld = proofsHeld;
            view.proofsTotal = view.proofs.Count;
            view.leverageTokens = leverageTokens < 0 ? 0 : leverageTokens;
            view.readyForReading = view.strips.Count > 0 && fragmentsOwned >= view.strips.Count && view.heads.Count > 0 && (standing + forced) >= view.heads.Count;
            if (view.heads.Count == 0) view.selectedHead = -1;
            else
            {
                int sel = selectedHead;
                if (sel < 0) sel = 0;
                if (sel >= view.heads.Count) sel = view.heads.Count - 1;
                view.selectedHead = sel;
                for (int i = 0; i < view.heads.Count; i++) view.heads[i].selected = i == sel;
            }
            view.progressLine = ProgressLine(fragmentsOwned, view.fragmentsTotal, standing, forced, view.headsTotal, proofsHeld, view.proofsTotal);
            view.leverageLine = LeverageLine(view.leverageTokens);
            view.readyBanner = ReadyBannerLine(view.readyForReading);
            view.nextStep = NextStep(view.strips, view.heads, view.proofs, view.readyForReading);
            view.hint = Hint;
            return view;
        }

        // ------------------------------------------------------------------ keys

        /// <summary>
        /// Maps a key name (KeyCode.ToString(): "W", "UpArrow", "S", "DownArrow", "F", "Escape")
        /// to a board action: W/Up = Up, S/Down = Down, F = Force, Escape = Close; else None.
        /// </summary>
        public static CharterBoardKey KeyAction(string keyName, bool shift)
        {
            switch ((keyName ?? "").Trim().ToLowerInvariant())
            {
                case "w":
                case "up":
                case "uparrow":
                    return CharterBoardKey.Up;
                case "s":
                case "down":
                case "downarrow":
                    return CharterBoardKey.Down;
                case "f":
                    return CharterBoardKey.Force;
                case "escape":
                case "esc":
                    return CharterBoardKey.Close;
                default:
                    return CharterBoardKey.None;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static int Clamp(int value, int min, int max)
        {
            if (max < min) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>Clips text to maxChars: maxChars &lt;= 0 -> ""; longer text -> maxChars - 1 chars (trailing space trimmed) + "…"; null -> "".</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null) return "";
            if (maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            string head = text.Substring(0, maxChars - 1).TrimEnd();
            return head + "\u2026";
        }
    }
}
