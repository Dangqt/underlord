using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free text formatting for the burner phone (no UnityEngine types), so every
    /// string the phone shows is deterministic and can be covered by EditMode tests.
    ///
    /// Rules: money/cash reuse HudFormat (invariant culture, "$1,234"); day/clock comes from
    /// GameClock; the next tribute tick comes from GameClock.TributeDueTick / TicksPerWeek; quota
    /// values are passed in from TributeRules (never computed here); XP/level lines come from
    /// ProgressionSystem and BalanceConfig.levelXpThresholds. No balance numbers live in this file.
    /// </summary>
    public static class PhoneFormat
    {
        public const string EmptyFeedLine = "No messages yet.";
        public const string EmptyStockLine = "No ingredients";
        public const string Separator = " \u00B7 ";

        // ------------------------------------------------------------------ world-event feed rows (hud-spec §22)

        /// <summary>
        /// Semantic tone of a world-event row (the views map it to the palette: Good = green /
        /// gain, Bad = red, Alert = amber, Neutral = plain). Colour is never the only signal -
        /// the bracketed tag and the words carry the meaning.
        /// </summary>
        public enum EventTone
        {
            Neutral = 0,
            Good = 1,
            Bad = 2,
            Alert = 3
        }

        // hud-spec §22 event-row tags: bracketed ASCII tokens, not an icon font.
        public const string NoTag = "";
        public const string TagTrouble = "[!]"; // raid, IRS, wiretap, jail, undercover, interception, shell audit, RICO seizure, evidence filed
        public const string TagGain = "[+]";    // arrivals, lab, completed quest, capture, rival boss defeated, evidence dismissed, story resolved
        public const string TagCash = "[$]";    // cash movement: tribute paid, laundered, bribes, shell formed / laundered
        public const string TagTravel = "[>]";  // travel / convoy / leaving the roster, neutral moves
        public const string TagCrisis = "[?]";  // crisis / market shift / a choice (sit-down, side story, ending)

        /// <summary>Header line: "Day 1 · 07:00" (HudFormat.DayClock).</summary>
        public static string HeaderLine(long tick, BalanceConfig cfg)
        {
            return HudFormat.DayClock(tick, cfg);
        }

        /// <summary>"Clean $50 · Dirty $0".</summary>
        public static string CashLine(int cleanCash, int dirtyCash)
        {
            return "Clean " + HudFormat.Money(cleanCash) + Separator + "Dirty " + HudFormat.Money(dirtyCash);
        }

        /// <summary>"Respect 10".</summary>
        public static string RespectLine(int respect)
        {
            return HudFormat.Stat("Respect", respect);
        }

        /// <summary>"Heat 0 · Ashford" (city omitted when the name is empty).</summary>
        public static string HeatLine(string cityName, int heat)
        {
            string line = HudFormat.Stat("Heat", heat);
            return string.IsNullOrEmpty(cityName) ? line : line + Separator + cityName;
        }

        /// <summary>"Respect 10 · Heat 0 · Ashford".</summary>
        public static string StatsLine(int respect, int heat, string cityName)
        {
            return RespectLine(respect) + Separator + HeatLine(cityName, heat);
        }

        /// <summary>
        /// Next tribute tick strictly after nowTick (the tribute for a due tick is processed inside
        /// that tick, so at tick 166 the next due tick is 166 + one week = 334). Built only from
        /// GameClock.TributeDueTick / TicksPerWeek; tick 0 = Day 1 00:00.
        /// </summary>
        public static long NextTributeTick(long nowTick, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            long first = GameClock.TributeDueTick(cfg);
            if (nowTick < first) return first;
            long week = GameClock.TicksPerWeek(cfg);
            if (week <= 0) return first;
            long weeksAhead = (nowTick - first) / week + 1;
            if (weeksAhead > int.MaxValue) weeksAhead = int.MaxValue;
            return GameClock.TributeDueTick((int)weeksAhead, cfg);
        }

        /// <summary>"Tribute due Day 7 · 22:00 · $1,000 clean" for the next due tick after nowTick.</summary>
        public static string TributeLine(long nowTick, int quota, BalanceConfig cfg)
        {
            long dueTick = NextTributeTick(nowTick, cfg);
            return "Tribute due " + HudFormat.DayClock(dueTick, cfg) + Separator + HudFormat.Money(quota) + " clean";
        }

        /// <summary>Feed line raised by OnTributeDue: "Tribute due: $1,000 clean".</summary>
        public static string TributeNoticeLine(int quota)
        {
            return "Tribute due: " + HudFormat.Money(quota) + " clean";
        }

        /// <summary>
        /// "Level 1 · 0 XP · 100 XP to Level 2"; at the top threshold "Level 5 · 1000 XP · max level".
        /// Level and thresholds come from ProgressionSystem + BalanceConfig.levelXpThresholds.
        /// </summary>
        public static string XpLine(int xp, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            int level = ProgressionSystem.LevelForXp(xp, cfg);
            string head = "Level " + level.ToString(CultureInfo.InvariantCulture)
                + Separator + xp.ToString(CultureInfo.InvariantCulture) + " XP";
            if (ProgressionSystem.IsMaxLevel(xp, cfg))
            {
                return head + Separator + "max level";
            }
            int toNext = ProgressionSystem.XpToNextLevel(xp, cfg);
            return head + Separator + toNext.ToString(CultureInfo.InvariantCulture)
                + " XP to Level " + (level + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Carried ingredient stock line (T-035/T-038): "Stock: Energy Drink ×2 · Hot Sauce ×1"
        /// in stack order (acquisition order); names come from WorldCatalog.FindIngredient
        /// (displayName, falling back to the id). Empty / all-zero stocks -> "No ingredients".
        /// null entries and non-positive counts are skipped.
        /// </summary>
        public static string StockLine(IReadOnlyList<IngredientStock> stocks, WorldCatalog catalog)
        {
            if (stocks == null || stocks.Count == 0) return EmptyStockLine;
            string body = "";
            int shown = 0;
            for (int i = 0; i < stocks.Count; i++)
            {
                IngredientStock stock = stocks[i];
                if (stock == null || stock.count <= 0 || string.IsNullOrEmpty(stock.ingredientId)) continue;
                string name = null;
                if (catalog != null)
                {
                    IngredientData def = catalog.FindIngredient(stock.ingredientId);
                    if (def != null && !string.IsNullOrEmpty(def.displayName)) name = def.displayName;
                }
                if (string.IsNullOrEmpty(name)) name = stock.ingredientId;
                if (shown > 0) body += Separator;
                body += name + " \u00D7" + stock.count.ToString(CultureInfo.InvariantCulture);
                shown++;
            }
            return shown == 0 ? EmptyStockLine : "Stock: " + body;
        }

        /// <summary>
        /// One feed row: "[Day 1 · 07:00] ...". Legacy and unknown event types keep the original
        /// behaviour byte for byte: the trimmed evt.summary, falling back to the raw evt.type,
        /// then "World event" (no tag, no clipping, empty line never dropped). The Leap 2 (L5-L7),
        /// Leap 3 (L8-L10), Wave A (trash_collected), Wave A2 (slot_stage, slot_done) and
        /// Wave B (deal_offered, deal_accepted, deal_completed, deal_expired, regular_hooked,
        /// regular_demanding), Wave C/D (staff_*, dealer_*, packed, unpacked, container_created,
        /// item_moved), Wave E (investigating, frisk_passed, frisk_caught, wanted_escalated,
        /// resisted_arrest, assault_officer, wanted_dead_or_alive, evaded), Wave F (bank_deposit,
        /// bank_withdraw, bank_interest), Wave G2 (tribute_stalled, tribute_defaulted,
        /// vehicle_driven, vehicle_refueled, vehicle_out_of_fuel) and Wave P3 (charter_fragment_found,
        /// proof_found, head_secured, contact_met, contact_flipped) event types render as
        /// "[Day 1 · 07:00] &lt;tag&gt; &lt;text&gt;": &lt;tag&gt; from
        /// EventTag ([!] [+] [$] [&gt;] [?], hud-spec §22), &lt;text&gt; = the trimmed evt.summary
        /// or, when the summary is empty, the clean fallback copy from EventCopy (never the raw
        /// type id); tag + text are clipped to HudFormat.EventTextMaxChars (64) with "…" - the
        /// "[Day · HH:MM] " prefix is not counted. A null event formats to "" (no row); a null
        /// cfg throws ArgumentNullException (unchanged).
        /// </summary>
        public static string EventLine(WorldEvent evt, BalanceConfig cfg)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg));
            if (evt == null) return "";

            string type = NormaliseType(evt.type);
            EventKind kind = KindOf(type);
            if (!kind.feedTagged)
            {
                // Legacy / unknown types: unchanged output (summary -> raw type -> "World event").
                string body = evt.summary != null ? evt.summary.Trim() : "";
                if (body.Length == 0 && evt.type != null) body = evt.type.Trim();
                if (body.Length == 0) body = "World event";
                return "[" + HudFormat.DayClock(evt.tick, cfg) + "] " + body;
            }

            string text = evt.summary != null ? evt.summary.Trim() : "";
            if (text.Length == 0) text = kind.copy;
            int budget = HudFormat.EventTextMaxChars - (kind.tag.Length + 1);
            if (budget < 1) budget = 1;
            string row = kind.tag + " " + HudFormat.Clip(text, budget);
            return "[" + HudFormat.DayClock(evt.tick, cfg) + "] " + row;
        }

        /// <summary>
        /// Bracketed tag for a WorldEventTypes value (hud-spec §22: [!] trouble, [+] gain,
        /// [$] cash movement, [&gt;] travel / convoy / leaving the roster, [?] crisis / choice);
        /// "" for null, blank or unknown types. Classifies all 88 WorldEventTypes - 14 legacy,
        /// 16 Leap 2 (L5-L7), 18 Leap 3 (L8-L10), 1 Wave A (trash_collected), 2 Wave A2
        /// production-slot events (slot_stage, slot_done), 6 Wave B deal / regular events
        /// (deal_offered, deal_accepted, deal_completed, deal_expired, regular_hooked,
        /// regular_demanding), 10 Wave C/D staff / dealer / packing / container events
        /// (staff_hired, staff_unpaid, staff_quit, dealer_sold, dealer_robbed, dealer_arrested,
        /// packed, unpacked, container_created, item_moved), 8 Wave E law / investigation events
        /// (investigating, frisk_passed, frisk_caught, wanted_escalated, resisted_arrest,
        /// assault_officer, wanted_dead_or_alive, evaded), 3 Wave F bank events (bank_deposit,
        /// bank_withdraw, bank_interest) and 5 Wave G2 tribute / system 9 vehicle events
        /// (tribute_stalled, tribute_defaulted, vehicle_driven, vehicle_refueled,
        /// vehicle_out_of_fuel) and 5 Wave P3 charter / contacts events (charter_fragment_found,
        /// proof_found, head_secured, contact_met, contact_flipped) - for any UI that wants
        /// event-style rows; only the tagged types (Leap 2 / Leap 3 / Wave A / Wave A2 / Wave B /
        /// Wave C-D / Wave E / Wave F / Wave G2 / Wave P3) get the tag in EventLine (legacy feed
        /// rows unchanged).
        /// </summary>
        public static string EventTag(string type)
        {
            return KindOf(NormaliseType(type)).tag;
        }

        /// <summary>Semantic tone of a WorldEventTypes value (Neutral for null / blank / unknown).</summary>
        public static EventTone EventToneOf(string type)
        {
            return KindOf(NormaliseType(type)).tone;
        }

        /// <summary>
        /// Clean fallback display text for a Leap 2 / Leap 3 / Wave A / Wave A2 / Wave B / Wave C-D / Wave E / Wave F / Wave G2 / Wave P3 event type used when its
        /// WorldEvent.summary is empty (worded after docs/narrative/level5-7-statewide.md §8,
        /// docs/narrative/level8-10-syndicate.md §1-§4 and docs/design/hands-loop.md §5 where
        /// they name the case); "" for legacy
        /// and unknown types (they keep the raw-type fallback in EventLine). Never contains a tag
        /// and at most 60 characters, so "[!] " + copy fits within HudFormat.EventTextMaxChars.
        /// </summary>
        public static string EventCopy(string type)
        {
            return KindOf(NormaliseType(type)).copy;
        }

        // ------------------------------------------------------------------ event-type table

        private struct EventKind
        {
            public string tag;
            public EventTone tone;
            public bool feedTagged; // true = Leap 2 / Leap 3 type: tagged row + clean copy in EventLine
            public string copy;     // clean fallback text for an empty summary ("" = none)
        }

        private static string NormaliseType(string type)
        {
            return type != null ? type.Trim() : "";
        }

        private static EventKind KindOf(string type)
        {
            switch (type)
            {
                // ---- Leap 2 (L5-L7) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.LabUpgraded:
                    return Tagged(TagGain, EventTone.Good, "Lab upgraded \u2014 a cleaner cook, better quality.");
                case WorldEventTypes.IrsNotice:
                    return Tagged(TagTrouble, EventTone.Alert, "IRS notice: your books have attracted attention.");
                case WorldEventTypes.IrsAudit:
                    return Tagged(TagTrouble, EventTone.Bad, "Forensic IRS audit: dirty cash seized.");
                case WorldEventTypes.UndercoverBuyer:
                    return Tagged(TagTrouble, EventTone.Bad, "Undercover buyer! You sold to a vice cop.");
                case WorldEventTypes.WiretapPlaced:
                    return Tagged(TagTrouble, EventTone.Bad, "Wiretap planted: the phones are being listened to.");
                case WorldEventTypes.LieutenantBetrayed:
                    return Tagged(TagTrouble, EventTone.Bad, "A lieutenant betrayed you.");
                case WorldEventTypes.LieutenantQuit:
                    return Tagged(TagTrouble, EventTone.Bad, "A lieutenant quit: morale hit bottom.");
                case WorldEventTypes.LieutenantHired:
                    return Tagged(TagGain, EventTone.Good, "Lieutenant hired \u2014 on the payroll.");
                case WorldEventTypes.LieutenantDismissed:
                    return Tagged(TagTravel, EventTone.Neutral, "Lieutenant dismissed \u2014 off the payroll.");
                case WorldEventTypes.ConvoyIntercepted:
                    return Tagged(TagTrouble, EventTone.Bad, "Convoy intercepted on the highway.");
                case WorldEventTypes.ConvoyArrived:
                    return Tagged(TagGain, EventTone.Good, "Convoy arrived \u2014 the cargo is in the crate.");
                case WorldEventTypes.WeighStationInspection:
                    return Tagged(TagTrouble, EventTone.Alert, "Weigh station ahead \u2014 troopers inspecting trucks.");
                case WorldEventTypes.PillarBribed:
                    return Tagged(TagCash, EventTone.Neutral, "Civic pillar bribed \u2014 favor bought.");
                case WorldEventTypes.QuestCompleted:
                    return Tagged(TagGain, EventTone.Good, "Faction quest complete \u2014 reward claimed.");
                case WorldEventTypes.Crisis:
                    return Tagged(TagCrisis, EventTone.Alert, "Crisis \u2014 a decision is waiting in the War Room.");
                case WorldEventTypes.CrisisResolved:
                    return Tagged(TagGain, EventTone.Good, "Crisis resolved \u2014 the dust settles.");

                // ---- Leap 3 (L8-L10) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.NemesisSkim:
                    return Tagged(TagTrouble, EventTone.Bad, "A rival skims your take: dirty cash is leaking.");
                case WorldEventTypes.NemesisSnitch:
                    return Tagged(TagTrouble, EventTone.Alert, "A rival is talking to the Feds \u2014 Heat is climbing.");
                case WorldEventTypes.NemesisCoup:
                    return Tagged(TagTrouble, EventTone.Bad, "Coup! A rival moves on your sites \u2014 defend them.");
                case WorldEventTypes.NemesisStrike:
                    return Tagged(TagTrouble, EventTone.Bad, "Strike failed \u2014 the grudge grows deeper.");
                case WorldEventTypes.NemesisDefeated:
                    return Tagged(TagGain, EventTone.Good, "A rival boss is defeated \u2014 their city is open.");
                case WorldEventTypes.SitDownBegun:
                    return Tagged(TagCrisis, EventTone.Alert, "Sit-Down begun \u2014 the booth is booked for two.");
                case WorldEventTypes.SitDownMove:
                    return Tagged(TagCrisis, EventTone.Alert, "Sit-down round: a move is on the table.");
                case WorldEventTypes.SitDownResult:
                    return Tagged(TagCrisis, EventTone.Alert, "The sit-down ends: terms, a truce or a cold booth.");
                case WorldEventTypes.ShellFormed:
                    return Tagged(TagCash, EventTone.Good, "Shell formed: the company is open for business.");
                case WorldEventTypes.ShellLaundered:
                    return Tagged(TagCash, EventTone.Good, "Laundered through a shell \u2014 the books read like rent.");
                case WorldEventTypes.ShellAudited:
                    return Tagged(TagTrouble, EventTone.Bad, "Shell audited: a clerk read the books too closely.");
                case WorldEventTypes.LawRaid:
                    return Tagged(TagTrouble, EventTone.Bad, "Raid on your site \u2014 integrity drops, the file grows.");
                case WorldEventTypes.RicoSeizure:
                    return Tagged(TagTrouble, EventTone.Bad, "RICO task force seized assets from your books.");
                case WorldEventTypes.EvidenceFiled:
                    return Tagged(TagTrouble, EventTone.Bad, "Evidence filed: the case against you grows.");
                case WorldEventTypes.EvidenceDismissed:
                    return Tagged(TagGain, EventTone.Good, "Evidence dismissed \u2014 the case file gets lighter.");
                case WorldEventTypes.EndingReached:
                    return Tagged(TagCrisis, EventTone.Alert, "Ending reached \u2014 the final chapter begins.");
                case WorldEventTypes.StoryletOffered:
                    return Tagged(TagCrisis, EventTone.Alert, "Side story offered \u2014 check the notice board.");
                case WorldEventTypes.StoryletResolved:
                    return Tagged(TagGain, EventTone.Good, "Side story resolved \u2014 the dust settles.");

                // ---- Wave A (hands loop) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.TrashCollected:
                    return Tagged(TagCash, EventTone.Good, "Trash collected \u2014 the yard is clean again.");

                // ---- Wave A2 (production slots) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.SlotStage:
                    return Tagged(TagGain, EventTone.Good, "A production slot moved to the next stage.");
                case WorldEventTypes.SlotDone:
                    return Tagged(TagGain, EventTone.Good, "A production slot is ready to harvest.");

                // ---- Wave B (phone deals / regulars) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.DealOffered:
                    return Tagged(TagCrisis, EventTone.Alert, "A new order is waiting on your phone.");
                case WorldEventTypes.DealAccepted:
                    return Tagged(TagTravel, EventTone.Neutral, "Order accepted \u2014 deliver it before the deadline.");
                case WorldEventTypes.DealCompleted:
                    return Tagged(TagCash, EventTone.Good, "Delivery done \u2014 paid in dirty cash.");
                case WorldEventTypes.DealExpired:
                    return Tagged(TagTrouble, EventTone.Alert, "A deal expired \u2014 the window closed.");
                case WorldEventTypes.RegularHooked:
                    return Tagged(TagGain, EventTone.Good, "A regular is hooked on your product.");
                case WorldEventTypes.RegularDemanding:
                    return Tagged(TagTrouble, EventTone.Alert, "A regular is demanding \u2014 serve them or they walk.");

                // ---- Wave D (staff, dealers, packing, containers) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.StaffHired:
                    return Tagged(TagGain, EventTone.Good, "Staff hired \u2014 on the payroll now.");
                case WorldEventTypes.StaffUnpaid:
                    return Tagged(TagTrouble, EventTone.Alert, "Wages short \u2014 the staff went unpaid.");
                case WorldEventTypes.StaffQuit:
                    return Tagged(TagTrouble, EventTone.Bad, "A staff member quit \u2014 unpaid too long.");
                case WorldEventTypes.DealerSold:
                    return Tagged(TagCash, EventTone.Good, "Dealer sold stock \u2014 dirty cash in.");
                case WorldEventTypes.DealerRobbed:
                    return Tagged(TagTrouble, EventTone.Bad, "A dealer was robbed on the route.");
                case WorldEventTypes.DealerArrested:
                    return Tagged(TagTrouble, EventTone.Bad, "A dealer was arrested \u2014 off the route.");
                case WorldEventTypes.Packed:
                    return Tagged(TagGain, EventTone.Good, "Stock packed \u2014 bagged and ready to move.");
                case WorldEventTypes.Unpacked:
                    return Tagged(TagTravel, EventTone.Neutral, "Pack unpacked \u2014 back to loose stock.");
                case WorldEventTypes.ContainerCreated:
                    return Tagged(TagGain, EventTone.Good, "A storage container was placed.");
                case WorldEventTypes.ItemMoved:
                    return Tagged(TagTravel, EventTone.Neutral, "Stock moved between containers.");

                // ---- Wave E (law / investigation / wanted ladder) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.Investigating:
                    return Tagged(TagTrouble, EventTone.Alert, "Investigating \u2014 a detective is asking around.");
                case WorldEventTypes.FriskPassed:
                    return Tagged(TagGain, EventTone.Good, "Frisk passed \u2014 clean.");
                case WorldEventTypes.FriskCaught:
                    return Tagged(TagTrouble, EventTone.Bad, "Frisked and caught \u2014 contraband seized.");
                case WorldEventTypes.WantedEscalated:
                    return Tagged(TagTrouble, EventTone.Bad, "Wanted \u2014 a warrant is out for your arrest.");
                case WorldEventTypes.ResistedArrest:
                    return Tagged(TagTrouble, EventTone.Bad, "Resisted arrest \u2014 the Heat is climbing.");
                case WorldEventTypes.AssaultOfficer:
                    return Tagged(TagTrouble, EventTone.Bad, "Assaulted an officer \u2014 the Heat is climbing.");
                case WorldEventTypes.WantedDeadOrAlive:
                    return Tagged(TagTrouble, EventTone.Bad, "Wanted Dead or Alive \u2014 every cop has your photo.");
                case WorldEventTypes.Evaded:
                    return Tagged(TagGain, EventTone.Good, "Evaded \u2014 the warrant went cold.");

                // ---- Wave F (bank) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.BankDeposit:
                    return Tagged(TagCash, EventTone.Good, "Bank deposit \u2014 clean cash moved to the vault.");
                case WorldEventTypes.BankWithdraw:
                    return Tagged(TagCash, EventTone.Neutral, "Bank withdrawal \u2014 cash back in hand.");
                case WorldEventTypes.BankInterest:
                    return Tagged(TagGain, EventTone.Good, "Bank interest paid \u2014 the vault pays its rent.");

                // ---- Wave G2 (tribute prompt T-33 / system 9 vehicles T-01) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.TributeStalled:
                    return Tagged(TagTrouble, EventTone.Alert, "Tribute stalled \u2014 the deadline moved, at a price.");
                case WorldEventTypes.TributeDefaulted:
                    return Tagged(TagTrouble, EventTone.Bad, "Tribute defaulted \u2014 enforcement is at the door.");
                case WorldEventTypes.VehicleDriven:
                    return Tagged(TagTravel, EventTone.Neutral, "Engine running \u2014 you hit the road.");
                case WorldEventTypes.VehicleRefueled:
                    return Tagged(TagCash, EventTone.Neutral, "Tank filled.");
                case WorldEventTypes.VehicleOutOfFuel:
                    return Tagged(TagTrouble, EventTone.Alert, "Out of fuel \u2014 the tank is dry.");

                // ---- Wave P3 (Charter & Evidence Board / Contacts & Web Dossier) event types: tagged row, tone, clean fallback copy
                case WorldEventTypes.CharterFragmentFound:
                    return Tagged(TagGain, EventTone.Good, "Charter strip found \u2014 the board grows by one.");
                case WorldEventTypes.ProofFound:
                    return Tagged(TagGain, EventTone.Good, "Counter-con proof found \u2014 the case is armed.");
                case WorldEventTypes.HeadSecured:
                    return Tagged(TagGain, EventTone.Good, "A head stands for the Reading \u2014 witness secured.");
                case WorldEventTypes.ContactMet:
                    return Tagged(TagTravel, EventTone.Neutral, "A new contact steps onto the board.");
                case WorldEventTypes.ContactFlipped:
                    return Tagged(TagGain, EventTone.Good, "A contact flipped to your side of the table.");

                // ---- legacy event types: tag + tone for other UI; EventLine output unchanged
                case WorldEventTypes.RivalExpand: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.RivalRaid: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.SiteFlipped: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.CityFlipped: return Legacy(TagTrouble, EventTone.Alert);
                case WorldEventTypes.CityLost: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.CityCaptured: return Legacy(TagGain, EventTone.Good);
                case WorldEventTypes.TributePaid: return Legacy(TagCash, EventTone.Good);
                case WorldEventTypes.TributeMissed: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.Laundered: return Legacy(TagCash, EventTone.Good);
                case WorldEventTypes.BusinessBought: return Legacy(TagGain, EventTone.Good);
                case WorldEventTypes.WorkerRecruited: return Legacy(TagGain, EventTone.Good);
                case WorldEventTypes.WorkerQuit: return Legacy(TagTrouble, EventTone.Bad);
                case WorldEventTypes.CopStop: return Legacy(TagTrouble, EventTone.Alert);
                case WorldEventTypes.Jailed: return Legacy(TagTrouble, EventTone.Bad);

                default: return Legacy(NoTag, EventTone.Neutral);
            }
        }

        private static EventKind Tagged(string tag, EventTone tone, string copy)
        {
            EventKind kind = new EventKind();
            kind.tag = tag;
            kind.tone = tone;
            kind.feedTagged = true;
            kind.copy = copy;
            return kind;
        }

        private static EventKind Legacy(string tag, EventTone tone)
        {
            EventKind kind = new EventKind();
            kind.tag = tag;
            kind.tone = tone;
            kind.feedTagged = false;
            kind.copy = "";
            return kind;
        }
    }
}
