using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>Mood of the "While you were away…" report, picked from the events logged while the player was gone.</summary>
    public enum DigestMood
    {
        Quiet = 0,
        Money = 1,
        Rival = 2,
        Trouble = 3,
        Jail = 4,
        Tribute = 5,
        Other = 6
    }

    /// <summary>
    /// Pure, engine-free copy for the away digest's personality pass and decision block (no
    /// UnityEngine types; only BCL + Core WorldEventTypes / CrisisData / CrisisRules). The existing
    /// DigestFormat keeps the row text (PhoneFormat.EventLine) unchanged; this class adds:
    ///   - a header line that reacts to what happened while the player was away (MoodOf + HeaderLine
    ///     + HeaderFor: quiet night, money, rival moves, trouble, jail, tribute),
    ///   - the decision caption ("The city kept moving. One thing needs you now." / "Nothing needs
    ///     you — yet."),
    ///   - the pending-crisis decision block copy: title, prompt, "[1] …" / "[2] …" choice labels
    ///     from CrisisData, the stakes text and the short outcome line ("Settled: Refuse — Heat +15.").
    /// Node names are the runtime-built children AwayDigestUI creates inside AWAY_Panel.
    /// </summary>
    public static class AwayDigestFormat
    {
        // ------------------------------------------------------------------ node names (AwayDigestUI)

        public const string HeaderNodeName = "AWAY_Header";
        public const string CaptionNodeName = "AWAY_Caption";
        public const string DecisionNodeName = "AWAY_Decision";
        public const string DecisionOutlineNodeName = "AWAY_Decision_Outline";
        public const string DecisionKickerNodeName = "AWAY_Decision_Kicker";
        public const string DecisionTitleNodeName = "AWAY_Decision_Title";
        public const string DecisionPromptNodeName = "AWAY_Decision_Prompt";
        public const string ChoiceANodeName = "AWAY_Choice_A";
        public const string ChoiceALabelNodeName = "AWAY_Choice_A_Label";
        public const string ChoiceBNodeName = "AWAY_Choice_B";
        public const string ChoiceBLabelNodeName = "AWAY_Choice_B_Label";
        public const string OutcomeNodeName = "AWAY_Outcome";

        // ------------------------------------------------------------------ copy

        public const int ChoiceMaxChars = 48;
        public const int TitleMaxChars = 48;
        public const int PromptMaxChars = 96;

        /// <summary>Card kicker above the crisis title inside AWAY_Decision.</summary>
        public const string DecisionKicker = "A DECISION WAITS";
        /// <summary>Closing caption while a crisis still waits on the player.</summary>
        public const string CaptionPending = "The city kept moving. One thing needs you now.";
        /// <summary>Closing caption when nothing needs the player.</summary>
        public const string CaptionNone = "Nothing needs you \u2014 yet.";
        public const string OutcomePrefix = "Settled: ";
        public const string FallbackTitle = "Crisis";
        public const string FallbackPrompt = "The city wants an answer.";
        public const string FallbackChoiceA = "Choice A";
        public const string FallbackChoiceB = "Choice B";
        public const string KeyPrefixA = "[1] ";
        public const string KeyPrefixB = "[2] ";
        public const string Separator = " \u2014 ";
        public const string Dot = " \u00B7 ";
        public const string Ellipsis = "\u2026";

        // ---- header lines ----
        public const string QuietPrefix = "A quiet night in ";
        public const string QuietDefault = "A quiet night in the Heartland.";
        public const string PendingQuietPrefix = "Trouble waited for you in ";
        public const string PendingQuietDefault = "Trouble waited for you.";
        public const string MoneyLine = "The till kept ringing while you were gone.";
        public const string RivalLine = "A rival made a move while you were gone.";
        public const string TroubleLine = "Trouble left a calling card while you were out.";
        public const string JailLine = "You woke up in a cell \u2014 the city didn't wait.";
        public const string TributeLine = "The bosses back East tapped their watches.";
        public const string OtherLine = "The city kept moving while you were gone.";

        // ------------------------------------------------------------------ header / mood

        /// <summary>
        /// Classifies the away events into one mood. Priority: Jail &gt; Trouble &gt; Tribute &gt; Rival
        /// &gt; Money &gt; Other (an event type this table does not know) &gt; Quiet (no events).
        /// Null / empty events and events with an empty type are ignored; null entries are skipped.
        /// </summary>
        public static DigestMood MoodOf(IReadOnlyList<WorldEvent> events)
        {
            if (events == null || events.Count == 0) return DigestMood.Quiet;
            bool jail = false, trouble = false, tribute = false, rival = false, money = false, other = false;
            for (int i = 0; i < events.Count; i++)
            {
                WorldEvent e = events[i];
                if (e == null) continue;
                string type = e.type != null ? e.type.Trim() : "";
                if (type.Length == 0) continue;
                switch (type)
                {
                    case WorldEventTypes.Jailed:
                        jail = true;
                        break;
                    // ---- trouble: law, raids, heat, audits, crew / crew-adjacent losses
                    case WorldEventTypes.CopStop:
                    case WorldEventTypes.LawRaid:
                    case WorldEventTypes.RicoSeizure:
                    case WorldEventTypes.EvidenceFiled:
                    case WorldEventTypes.IrsNotice:
                    case WorldEventTypes.IrsAudit:
                    case WorldEventTypes.UndercoverBuyer:
                    case WorldEventTypes.WiretapPlaced:
                    case WorldEventTypes.Investigating:
                    case WorldEventTypes.WantedEscalated:
                    case WorldEventTypes.WantedDeadOrAlive:
                    case WorldEventTypes.AssaultOfficer:
                    case WorldEventTypes.ResistedArrest:
                    case WorldEventTypes.FriskCaught:
                    case WorldEventTypes.ConvoyIntercepted:
                    case WorldEventTypes.WeighStationInspection:
                    case WorldEventTypes.DealerRobbed:
                    case WorldEventTypes.DealerArrested:
                    case WorldEventTypes.StaffUnpaid:
                    case WorldEventTypes.StaffQuit:
                    case WorldEventTypes.WorkerQuit:
                    case WorldEventTypes.LieutenantBetrayed:
                    case WorldEventTypes.LieutenantQuit:
                    case WorldEventTypes.CityLost:
                    case WorldEventTypes.NemesisStrike:
                    case WorldEventTypes.NemesisCoup:
                    case WorldEventTypes.NemesisSkim:
                    case WorldEventTypes.NemesisSnitch:
                    case WorldEventTypes.ShellAudited:
                    case WorldEventTypes.Crisis:
                        trouble = true;
                        break;
                    // ---- tribute trouble with the bosses
                    case WorldEventTypes.TributeMissed:
                    case WorldEventTypes.TributeStalled:
                    case WorldEventTypes.TributeDefaulted:
                        tribute = true;
                        break;
                    // ---- rival moves
                    case WorldEventTypes.RivalRaid:
                    case WorldEventTypes.RivalExpand:
                        rival = true;
                        break;
                    // ---- money / gain / progress
                    case WorldEventTypes.Laundered:
                    case WorldEventTypes.DealerSold:
                    case WorldEventTypes.DealOffered:
                    case WorldEventTypes.DealAccepted:
                    case WorldEventTypes.DealCompleted:
                    case WorldEventTypes.SlotStage:
                    case WorldEventTypes.SlotDone:
                    case WorldEventTypes.TrashCollected:
                    case WorldEventTypes.BankInterest:
                    case WorldEventTypes.BankDeposit:
                    case WorldEventTypes.BankWithdraw:
                    case WorldEventTypes.TributePaid:
                    case WorldEventTypes.BusinessBought:
                    case WorldEventTypes.CityCaptured:
                    case WorldEventTypes.CityFlipped:
                    case WorldEventTypes.SiteFlipped:
                    case WorldEventTypes.QuestCompleted:
                    case WorldEventTypes.HeadSecured:
                    case WorldEventTypes.ProofFound:
                    case WorldEventTypes.ContactMet:
                    case WorldEventTypes.ContactFlipped:
                    case WorldEventTypes.CharterFragmentFound:
                    case WorldEventTypes.ShellFormed:
                    case WorldEventTypes.ShellLaundered:
                    case WorldEventTypes.StaffHired:
                    case WorldEventTypes.LieutenantHired:
                    case WorldEventTypes.WorkerRecruited:
                    case WorldEventTypes.LabUpgraded:
                    case WorldEventTypes.RegularHooked:
                    case WorldEventTypes.VehicleDriven:
                    case WorldEventTypes.VehicleRefueled:
                    case WorldEventTypes.Packed:
                    case WorldEventTypes.Unpacked:
                    case WorldEventTypes.ContainerCreated:
                    case WorldEventTypes.ItemMoved:
                    case WorldEventTypes.StoryletResolved:
                    case WorldEventTypes.EvidenceDismissed:
                    case WorldEventTypes.FriskPassed:
                    case WorldEventTypes.Evaded:
                    case WorldEventTypes.CrisisResolved:
                    case WorldEventTypes.NemesisDefeated:
                        money = true;
                        break;
                    default:
                        other = true;
                        break;
                }
            }
            if (jail) return DigestMood.Jail;
            if (trouble) return DigestMood.Trouble;
            if (tribute) return DigestMood.Tribute;
            if (rival) return DigestMood.Rival;
            if (money) return DigestMood.Money;
            return other ? DigestMood.Other : DigestMood.Quiet;
        }

        /// <summary>
        /// Punchy header line for a mood: Quiet -&gt; "A quiet night in Ashford." (empty city -&gt; "A
        /// quiet night in the Heartland."), plus one line per mood. Never null, single line.
        /// </summary>
        public static string HeaderLine(DigestMood mood, string cityName)
        {
            switch (mood)
            {
                case DigestMood.Money: return MoneyLine;
                case DigestMood.Rival: return RivalLine;
                case DigestMood.Trouble: return TroubleLine;
                case DigestMood.Jail: return JailLine;
                case DigestMood.Tribute: return TributeLine;
                case DigestMood.Other: return OtherLine;
                default:
                    string city = (cityName ?? "").Trim();
                    return city.Length == 0 ? QuietDefault : QuietPrefix + city + ".";
            }
        }

        /// <summary>
        /// Header for the away events + pending crisis state: a quiet stretch with a crisis still
        /// waiting reads "Trouble waited for you in Ashford." (city empty -&gt; "Trouble waited for you."),
        /// otherwise the mood line.
        /// </summary>
        public static string HeaderFor(IReadOnlyList<WorldEvent> events, bool pendingCrisis, string cityName)
        {
            DigestMood mood = MoodOf(events);
            if (pendingCrisis && mood == DigestMood.Quiet)
            {
                string city = (cityName ?? "").Trim();
                return city.Length == 0 ? PendingQuietDefault : PendingQuietPrefix + city + ".";
            }
            return HeaderLine(mood, cityName);
        }

        // ------------------------------------------------------------------ decision caption + block

        /// <summary>"The city kept moving. One thing needs you now." while a crisis is pending, else "Nothing needs you — yet.".</summary>
        public static string CaptionFor(bool pendingCrisis)
        {
            return pendingCrisis ? CaptionPending : CaptionNone;
        }

        /// <summary>Crisis title for AWAY_Decision_Title: trimmed title, else trimmed id, else "Crisis" (clipped to TitleMaxChars).</summary>
        public static string DecisionTitle(CrisisData crisis)
        {
            string t = crisis != null && crisis.title != null ? crisis.title.Trim() : "";
            if (t.Length == 0 && crisis != null && crisis.id != null) t = crisis.id.Trim();
            if (t.Length == 0) t = FallbackTitle;
            return Clip(t, TitleMaxChars);
        }

        /// <summary>Crisis prompt for AWAY_Decision_Prompt: trimmed description, else the fallback line (clipped to PromptMaxChars).</summary>
        public static string DecisionPrompt(CrisisData crisis)
        {
            string d = crisis != null && crisis.description != null ? crisis.description.Trim() : "";
            if (d.Length == 0) d = FallbackPrompt;
            return Clip(d, PromptMaxChars);
        }

        /// <summary>
        /// Choice button label with the number key: "[1] Pay them off" / "[2] Refuse" (empty text
        /// -&gt; "Choice A" / "Choice B"; clipped to ChoiceMaxChars after the "[n] " prefix).
        /// </summary>
        public static string ChoiceLabel(int choiceIndex, string choiceText)
        {
            int idx = choiceIndex == 1 ? 1 : 0;
            string text = (choiceText ?? "").Trim();
            if (text.Length == 0) text = idx == 0 ? FallbackChoiceA : FallbackChoiceB;
            text = Clip(text, ChoiceMaxChars);
            return (idx == 0 ? KeyPrefixA : KeyPrefixB) + text;
        }

        /// <summary>
        /// Outcome line for a resolved choice: "Settled: Refuse — Heat +15." (label + the choice's
        /// visible stakes, mirroring WarRoomFormat.CrisisStakesText). Null crisis -&gt; "".
        /// </summary>
        public static string OutcomeLine(CrisisData crisis, int choiceIndex)
        {
            if (crisis == null) return "";
            CrisisEffect fx = CrisisRules.EffectFor(crisis, choiceIndex);
            string label = choiceIndex == 1 ? (crisis.choiceBText ?? "").Trim() : (crisis.choiceAText ?? "").Trim();
            if (label.Length == 0) label = choiceIndex == 1 ? FallbackChoiceB : FallbackChoiceA;
            return OutcomeLine(label, fx != null ? fx.cleanCash : 0, fx != null ? fx.dirtyCash : 0, fx != null ? fx.heat : 0,
                fx != null ? fx.auditHeat : 0, fx != null ? fx.morale : 0, fx != null ? fx.siteIntegrity : 0, fx != null ? fx.unitLoss : 0);
        }

        /// <summary>Outcome line from raw effect numbers: "Settled: &lt;choice&gt; — &lt;stakes&gt;.".</summary>
        public static string OutcomeLine(string choiceText, int cleanCash, int dirtyCash, int heat, int auditHeat, int morale, int siteIntegrity, int unitLoss)
        {
            string label = (choiceText ?? "").Trim();
            if (label.Length == 0) label = FallbackChoiceA;
            string stakes = StakesText(cleanCash, dirtyCash, heat, auditHeat, morale, siteIntegrity, unitLoss);
            return OutcomePrefix + Clip(label, ChoiceMaxChars) + Separator + stakes + ".";
        }

        /// <summary>
        /// Visible stakes from a Core CrisisEffect: "-$150 clean · no Heat · morale +1". Zero money
        /// deltas are omitted, zero Heat reads "no Heat"; the rest follow the sign of the number.
        /// Mirrors WarRoomFormat.CrisisStakesText so this helper stays BCL + Core only.
        /// </summary>
        public static string StakesText(int cleanCash, int dirtyCash, int heat, int auditHeat, int morale, int siteIntegrity, int unitLoss)
        {
            List<string> parts = new List<string>();
            if (cleanCash != 0) parts.Add(SignedMoney(cleanCash) + " clean");
            if (dirtyCash != 0) parts.Add(SignedMoney(dirtyCash) + " dirty");
            parts.Add(heat == 0 ? "no Heat" : "Heat " + SignedNumber(heat));
            if (auditHeat != 0) parts.Add("audit heat " + SignedNumber(auditHeat));
            if (morale != 0) parts.Add("morale " + SignedNumber(morale));
            if (siteIntegrity != 0) parts.Add("site integrity " + SignedNumber(siteIntegrity));
            if (unitLoss != 0) parts.Add("units " + SignedNumber(-Math.Abs(unitLoss)));
            return string.Join(Dot, parts.ToArray());
        }

        /// <summary>"$1,234" for positive, "-$150" for negative ("+$150" is written "$150" here like WarRoomFormat.SignedMoney: "-$150" / "+$150").</summary>
        public static string SignedMoney(int amount)
        {
            if (amount < 0) return "-$" + (-(long)amount).ToString("N0", CultureInfo.InvariantCulture);
            return "+$" + amount.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>"+15" / "-3" (0 -&gt; "+0").</summary>
        public static string SignedNumber(int value)
        {
            return (value >= 0 ? "+" : "-") + Math.Abs((long)value).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Clips text to maxChars (maxChars &lt;= 0 -&gt; ""; null -&gt; ""; longer: maxChars - 1 chars + "…").</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null || maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            return text.Substring(0, maxChars - 1) + Ellipsis;
        }
    }
}
