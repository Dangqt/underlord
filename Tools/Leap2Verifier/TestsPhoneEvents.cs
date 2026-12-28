using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using Underlord.UI;

namespace Underlord.Leap2Verifier
{
    /// <summary>
    /// Leap 2 feed formatting tests: every WorldEventTypes value is classified (tag + tone), the
    /// 16 Leap 2 types get a tagged row (clean fallback copy when the summary is empty, clipped to
    /// 64 chars) and the 14 legacy types keep the old EventLine output byte for byte.
    /// Exercises the REAL UI sources (HudFormat.cs, PhoneFormat.cs, DigestFormat.cs) + real Core.
    /// </summary>
    public static partial class Tests
    {
        private static BalanceConfig PhoneCfg()
        {
            return new BalanceConfig(); // defaults: tick 7 = Day 1 · 07:00, tick 0 = Day 1 · 00:00
        }

        // The 16 event types Leap 2 Core added: feed rows get tag + clip + clean fallback copy.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] Leap2Table =
        {
            ("lab_upgraded", "[+]", PhoneFormat.EventTone.Good, "Lab upgraded \u2014 a cleaner cook, better quality."),
            ("irs_notice", "[!]", PhoneFormat.EventTone.Alert, "IRS notice: your books have attracted attention."),
            ("irs_audit", "[!]", PhoneFormat.EventTone.Bad, "Forensic IRS audit: dirty cash seized."),
            ("undercover_buyer", "[!]", PhoneFormat.EventTone.Bad, "Undercover buyer! You sold to a vice cop."),
            ("wiretap_placed", "[!]", PhoneFormat.EventTone.Bad, "Wiretap planted: the phones are being listened to."),
            ("lieutenant_betrayed", "[!]", PhoneFormat.EventTone.Bad, "A lieutenant betrayed you."),
            ("lieutenant_quit", "[!]", PhoneFormat.EventTone.Bad, "A lieutenant quit: morale hit bottom."),
            ("lieutenant_hired", "[+]", PhoneFormat.EventTone.Good, "Lieutenant hired \u2014 on the payroll."),
            ("lieutenant_dismissed", "[>]", PhoneFormat.EventTone.Neutral, "Lieutenant dismissed \u2014 off the payroll."),
            ("convoy_intercepted", "[!]", PhoneFormat.EventTone.Bad, "Convoy intercepted on the highway."),
            ("convoy_arrived", "[+]", PhoneFormat.EventTone.Good, "Convoy arrived \u2014 the cargo is in the crate."),
            ("weigh_station_inspection", "[!]", PhoneFormat.EventTone.Alert, "Weigh station ahead \u2014 troopers inspecting trucks."),
            ("pillar_bribed", "[$]", PhoneFormat.EventTone.Neutral, "Civic pillar bribed \u2014 favor bought."),
            ("quest_completed", "[+]", PhoneFormat.EventTone.Good, "Faction quest complete \u2014 reward claimed."),
            ("crisis", "[?]", PhoneFormat.EventTone.Alert, "Crisis \u2014 a decision is waiting in the War Room."),
            ("crisis_resolved", "[+]", PhoneFormat.EventTone.Good, "Crisis resolved \u2014 the dust settles."),
        };

        // The 14 pre-Leap-2 event types: feed rows must stay exactly what the old formatter produced.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone)[] LegacyTable =
        {
            ("rival_expand", "[!]", PhoneFormat.EventTone.Bad),
            ("rival_raid", "[!]", PhoneFormat.EventTone.Bad),
            ("site_flipped", "[!]", PhoneFormat.EventTone.Bad),
            ("city_flipped", "[!]", PhoneFormat.EventTone.Alert),
            ("tribute_paid", "[$]", PhoneFormat.EventTone.Good),
            ("tribute_missed", "[!]", PhoneFormat.EventTone.Bad),
            ("cop_stop", "[!]", PhoneFormat.EventTone.Alert),
            ("laundered", "[$]", PhoneFormat.EventTone.Good),
            ("business_bought", "[+]", PhoneFormat.EventTone.Good),
            ("worker_recruited", "[+]", PhoneFormat.EventTone.Good),
            ("worker_quit", "[!]", PhoneFormat.EventTone.Bad),
            ("jailed", "[!]", PhoneFormat.EventTone.Bad),
            ("city_captured", "[+]", PhoneFormat.EventTone.Good),
            ("city_lost", "[!]", PhoneFormat.EventTone.Bad),
        };

        // The 18 L8-L10 (Leap 3) event types: tagged rows + clean fallback copy, worded after
        // docs/narrative/level8-10-syndicate.md §1-§4 (nemesis / sit-down / shells / law ladder /
        // case file / endings / storylets) and docs/narrative/hud-spec.md §23.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] L8L10Table =
        {
            ("nemesis_skim", "[!]", PhoneFormat.EventTone.Bad, "A rival skims your take: dirty cash is leaking."),
            ("nemesis_snitch", "[!]", PhoneFormat.EventTone.Alert, "A rival is talking to the Feds \u2014 Heat is climbing."),
            ("nemesis_coup", "[!]", PhoneFormat.EventTone.Bad, "Coup! A rival moves on your sites \u2014 defend them."),
            ("nemesis_strike", "[!]", PhoneFormat.EventTone.Bad, "Strike failed \u2014 the grudge grows deeper."),
            ("nemesis_defeated", "[+]", PhoneFormat.EventTone.Good, "A rival boss is defeated \u2014 their city is open."),
            ("sitdown_begun", "[?]", PhoneFormat.EventTone.Alert, "Sit-Down begun \u2014 the booth is booked for two."),
            ("sitdown_move", "[?]", PhoneFormat.EventTone.Alert, "Sit-down round: a move is on the table."),
            ("sitdown_result", "[?]", PhoneFormat.EventTone.Alert, "The sit-down ends: terms, a truce or a cold booth."),
            ("shell_formed", "[$]", PhoneFormat.EventTone.Good, "Shell formed: the company is open for business."),
            ("shell_laundered", "[$]", PhoneFormat.EventTone.Good, "Laundered through a shell \u2014 the books read like rent."),
            ("shell_audited", "[!]", PhoneFormat.EventTone.Bad, "Shell audited: a clerk read the books too closely."),
            ("law_raid", "[!]", PhoneFormat.EventTone.Bad, "Raid on your site \u2014 integrity drops, the file grows."),
            ("rico_seizure", "[!]", PhoneFormat.EventTone.Bad, "RICO task force seized assets from your books."),
            ("evidence_filed", "[!]", PhoneFormat.EventTone.Bad, "Evidence filed: the case against you grows."),
            ("evidence_dismissed", "[+]", PhoneFormat.EventTone.Good, "Evidence dismissed \u2014 the case file gets lighter."),
            ("ending_reached", "[?]", PhoneFormat.EventTone.Alert, "Ending reached \u2014 the final chapter begins."),
            ("storylet_offered", "[?]", PhoneFormat.EventTone.Alert, "Side story offered \u2014 check the notice board."),
            ("storylet_resolved", "[+]", PhoneFormat.EventTone.Good, "Side story resolved \u2014 the dust settles."),
        };

        // Wave A (hands loop) added one more event type: trash_collected (marked with a dedicated table).
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveATable =
        {
            ("trash_collected", "[$]", PhoneFormat.EventTone.Good, "Trash collected \u2014 the yard is clean again."),
        };

        // Wave A2 (production slots) added two more event types: slot_stage and slot_done.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveA2Table =
        {
            ("slot_stage", "[+]", PhoneFormat.EventTone.Good, "A production slot moved to the next stage."),
            ("slot_done", "[+]", PhoneFormat.EventTone.Good, "A production slot is ready to harvest."),
        };

        // Wave B (deals / regulars) added six more event types: deal_offered/accepted/completed/expired,
        // regular_hooked/regular_demanding.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveBTable =
        {
            ("deal_offered", "[?]", PhoneFormat.EventTone.Alert, "A new order is waiting on your phone."),
            ("deal_accepted", "[>]", PhoneFormat.EventTone.Neutral, "Order accepted \u2014 deliver it before the deadline."),
            ("deal_completed", "[$]", PhoneFormat.EventTone.Good, "Delivery done \u2014 paid in dirty cash."),
            ("deal_expired", "[!]", PhoneFormat.EventTone.Alert, "A deal expired \u2014 the window closed."),
            ("regular_hooked", "[+]", PhoneFormat.EventTone.Good, "A regular is hooked on your product."),
            ("regular_demanding", "[!]", PhoneFormat.EventTone.Alert, "A regular is demanding \u2014 serve them or they walk."),
        };

        // Wave D (staff / dealers / packing / containers) added ten more event types.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveDTable =
        {
            ("staff_hired", "[+]", PhoneFormat.EventTone.Good, "Staff hired \u2014 on the payroll now."),
            ("staff_unpaid", "[!]", PhoneFormat.EventTone.Alert, "Wages short \u2014 the staff went unpaid."),
            ("staff_quit", "[!]", PhoneFormat.EventTone.Bad, "A staff member quit \u2014 unpaid too long."),
            ("dealer_sold", "[$]", PhoneFormat.EventTone.Good, "Dealer sold stock \u2014 dirty cash in."),
            ("dealer_robbed", "[!]", PhoneFormat.EventTone.Bad, "A dealer was robbed on the route."),
            ("dealer_arrested", "[!]", PhoneFormat.EventTone.Bad, "A dealer was arrested \u2014 off the route."),
            ("packed", "[+]", PhoneFormat.EventTone.Good, "Stock packed \u2014 bagged and ready to move."),
            ("unpacked", "[>]", PhoneFormat.EventTone.Neutral, "Pack unpacked \u2014 back to loose stock."),
            ("container_created", "[+]", PhoneFormat.EventTone.Good, "A storage container was placed."),
            ("item_moved", "[>]", PhoneFormat.EventTone.Neutral, "Stock moved between containers."),
        };

        // Wave E (law / investigation / wanted ladder) added eight more event types.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveETable =
        {
            ("investigating", "[!]", PhoneFormat.EventTone.Alert, "Investigating \u2014 a detective is asking around."),
            ("frisk_passed", "[+]", PhoneFormat.EventTone.Good, "Frisk passed \u2014 clean."),
            ("frisk_caught", "[!]", PhoneFormat.EventTone.Bad, "Frisked and caught \u2014 contraband seized."),
            ("wanted_escalated", "[!]", PhoneFormat.EventTone.Bad, "Wanted \u2014 a warrant is out for your arrest."),
            ("resisted_arrest", "[!]", PhoneFormat.EventTone.Bad, "Resisted arrest \u2014 the Heat is climbing."),
            ("assault_officer", "[!]", PhoneFormat.EventTone.Bad, "Assaulted an officer \u2014 the Heat is climbing."),
            ("wanted_dead_or_alive", "[!]", PhoneFormat.EventTone.Bad, "Wanted Dead or Alive \u2014 every cop has your photo."),
            ("evaded", "[+]", PhoneFormat.EventTone.Good, "Evaded \u2014 the warrant went cold."),
        };

        // Wave F (bank) added three more event types.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveFTable =
        {
            ("bank_deposit", "[$]", PhoneFormat.EventTone.Good, "Bank deposit \u2014 clean cash moved to the vault."),
            ("bank_withdraw", "[$]", PhoneFormat.EventTone.Neutral, "Bank withdrawal \u2014 cash back in hand."),
            ("bank_interest", "[+]", PhoneFormat.EventTone.Good, "Bank interest paid \u2014 the vault pays its rent."),
        };

        // Wave G2 (tribute prompt T-33 + system 9 vehicles T-01) added five more event types.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveG2Table =
        {
            ("tribute_stalled", "[!]", PhoneFormat.EventTone.Alert, "Tribute stalled \u2014 the deadline moved, at a price."),
            ("tribute_defaulted", "[!]", PhoneFormat.EventTone.Bad, "Tribute defaulted \u2014 enforcement is at the door."),
            ("vehicle_driven", "[>]", PhoneFormat.EventTone.Neutral, "Engine running \u2014 you hit the road."),
            ("vehicle_refueled", "[$]", PhoneFormat.EventTone.Neutral, "Tank filled."),
            ("vehicle_out_of_fuel", "[!]", PhoneFormat.EventTone.Alert, "Out of fuel \u2014 the tank is dry."),
        };

        // Wave P3 (Charter & Evidence Board + Contacts & Web Dossier) added five more event types.
        private static readonly (string type, string tag, PhoneFormat.EventTone tone, string copy)[] WaveP3Table =
        {
            ("charter_fragment_found", "[+]", PhoneFormat.EventTone.Good, "Charter strip found \u2014 the board grows by one."),
            ("proof_found", "[+]", PhoneFormat.EventTone.Good, "Counter-con proof found \u2014 the case is armed."),
            ("head_secured", "[+]", PhoneFormat.EventTone.Good, "A head stands for the Reading \u2014 witness secured."),
            ("contact_met", "[>]", PhoneFormat.EventTone.Neutral, "A new contact steps onto the board."),
            ("contact_flipped", "[+]", PhoneFormat.EventTone.Good, "A contact flipped to your side of the table."),
        };

        public static IEnumerable<KeyValuePair<string, Action>> PhoneEventTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("PhoneEvents_WorldEventTypes_All88Classified_NoUnknownBucket", PhoneEvents_WorldEventTypes_All88Classified_NoUnknownBucket));
            l.Add(T("PhoneEvents_LegacyTypes_OutputUnchanged_ByteForByte", PhoneEvents_LegacyTypes_OutputUnchanged_ByteForByte));
            l.Add(T("PhoneEvents_Leap2Types_TaggedRow_CopyFallback_ClipTo64", PhoneEvents_Leap2Types_TaggedRow_CopyFallback_ClipTo64));
            l.Add(T("PhoneEvents_Leap2Types_ExactCopyTable", PhoneEvents_Leap2Types_ExactCopyTable));
            l.Add(T("PhoneEvents_TagTone_Tables_Exact_AndNullSafe", PhoneEvents_TagTone_Tables_Exact_AndNullSafe));
            l.Add(T("PhoneEvents_UnknownTypesAndNulls_KeepLegacyPath", PhoneEvents_UnknownTypesAndNulls_KeepLegacyPath));
            l.Add(T("PhoneEvents_DigestFormat_Delegates_AndBuildFeed", PhoneEvents_DigestFormat_Delegates_AndBuildFeed));
            l.Add(T("PhoneEvents_HudFormat_Clip_Table", PhoneEvents_HudFormat_Clip_Table));
            l.Add(T("PhoneEvents_EndToEnd_RealCoreLogEntries_TaggedRows", PhoneEvents_EndToEnd_RealCoreLogEntries_TaggedRows));
            l.Add(T("PhoneEvents_L8L10Types_TaggedRow_CopyFallback_ClipTo64", PhoneEvents_L8L10Types_TaggedRow_CopyFallback_ClipTo64));
            l.Add(T("PhoneEvents_L8L10Types_ExactCopyTable", PhoneEvents_L8L10Types_ExactCopyTable));
            l.Add(T("PhoneEvents_L8L10_EndToEnd_RealCoreLogEntries_TaggedRows", PhoneEvents_L8L10_EndToEnd_RealCoreLogEntries_TaggedRows));
            l.Add(T("PhoneEvents_TrashCollected_TaggedRow_Copy_And_RealCoreLog", PhoneEvents_TrashCollected_TaggedRow_Copy_And_RealCoreLog));
            l.Add(T("PhoneEvents_SlotStage_SlotDone_TaggedRows_Copy", PhoneEvents_SlotStage_SlotDone_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveB_DealAndRegular_TaggedRows_Copy", PhoneEvents_WaveB_DealAndRegular_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveD_StaffDealerPackContainer_TaggedRows_Copy", PhoneEvents_WaveD_StaffDealerPackContainer_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveE_InvestigationWanted_TaggedRows_Copy", PhoneEvents_WaveE_InvestigationWanted_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveF_Bank_TaggedRows_Copy", PhoneEvents_WaveF_Bank_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveG2_TributeVehicle_TaggedRows_Copy", PhoneEvents_WaveG2_TributeVehicle_TaggedRows_Copy));
            l.Add(T("PhoneEvents_WaveP3_CharterContacts_TaggedRows_Copy", PhoneEvents_WaveP3_CharterContacts_TaggedRows_Copy));
            return l;
        }

        private static string LegacyReference(WorldEvent evt, BalanceConfig cfg)
        {
            // The exact pre-change PhoneFormat.EventLine body (for the byte-for-byte proof).
            if (evt == null) return "";
            string body = evt.summary != null ? evt.summary.Trim() : "";
            if (body.Length == 0 && evt.type != null) body = evt.type.Trim();
            if (body.Length == 0) body = "World event";
            return "[" + HudFormat.DayClock(evt.tick, cfg) + "] " + body;
        }

        private static string BodyOf(string line)
        {
            // "[Day 1 · 07:00] " prefix = 16 chars for Day 1..9 / 07:00 style; find the first "] ".
            int cut = line.IndexOf("] ", StringComparison.Ordinal);
            return cut < 0 ? line : line.Substring(cut + 2);
        }

        private static void PhoneEvents_WorldEventTypes_All88Classified_NoUnknownBucket()
        {
            FieldInfo[] fields = typeof(WorldEventTypes).GetFields(BindingFlags.Public | BindingFlags.Static);
            List<string> values = new List<string>();
            for (int i = 0; i < fields.Length; i++)
            {
                if (fields[i].IsLiteral && fields[i].FieldType == typeof(string))
                {
                    values.Add((string)fields[i].GetRawConstantValue());
                }
            }
            // Wave A added trash_collected, Wave A2 (production slots) added slot_stage + slot_done and
            // Wave B (deals / regulars) added deal_offered / deal_accepted / deal_completed / deal_expired /
            // regular_hooked / regular_demanding: 14 legacy + 16 Leap 2 + 18 L8-L10 + 1 Wave A + 2 Wave A2
            // + 6 Wave B = 57 constants. All 57 are classified (tag + tone; the 43 tagged types also have a
            // clean fallback copy). Any constant beyond those 57 (a future Core addition) must fall through
            // to the unchanged legacy path - never a crash, no invented copy/tag.
            Check.Equal(88, values.Count, "WorldEventTypes carries 88 string constants (14 legacy + 16 Leap 2 + 18 L8-L10 + 1 Wave A + 2 Wave A2 + 6 Wave B + 10 Wave D + 8 Wave E + 3 Wave F + 5 Wave G2 + 5 Wave P3), got " + values.Count);
            Check.Equal(16, Leap2Table.Length, "Leap 2 table size");
            Check.Equal(14, LegacyTable.Length, "legacy table size");
            Check.Equal(18, L8L10Table.Length, "L8-L10 table size");
            Check.Equal(1, WaveATable.Length, "Wave A table size");
            Check.Equal(2, WaveA2Table.Length, "Wave A2 table size");
            Check.Equal(6, WaveBTable.Length, "Wave B table size");
            Check.Equal(10, WaveDTable.Length, "Wave D table size");
            Check.Equal(8, WaveETable.Length, "Wave E table size");
            Check.Equal(3, WaveFTable.Length, "Wave F table size");
            Check.Equal(5, WaveG2Table.Length, "Wave G2 table size");
            Check.Equal(5, WaveP3Table.Length, "Wave P3 table size");
            Check.Equal(88, Leap2Table.Length + LegacyTable.Length + L8L10Table.Length + WaveATable.Length + WaveA2Table.Length + WaveBTable.Length + WaveDTable.Length + WaveETable.Length + WaveFTable.Length + WaveG2Table.Length + WaveP3Table.Length, "tables cover 88 types");

            HashSet<string> all = new HashSet<string>();
            for (int i = 0; i < Leap2Table.Length; i++)
            {
                Check.True(all.Add(Leap2Table[i].type), "duplicate Leap 2 type " + Leap2Table[i].type);
                Check.True(values.Contains(Leap2Table[i].type), "Leap 2 table entry is a real WorldEventTypes value: " + Leap2Table[i].type);
                Check.Equal(Leap2Table[i].tag, PhoneFormat.EventTag(Leap2Table[i].type), "tag " + Leap2Table[i].type);
                Check.Equal(Leap2Table[i].tone, PhoneFormat.EventToneOf(Leap2Table[i].type), "tone " + Leap2Table[i].type);
                Check.Equal(Leap2Table[i].copy, PhoneFormat.EventCopy(Leap2Table[i].type), "copy " + Leap2Table[i].type);
            }
            for (int i = 0; i < LegacyTable.Length; i++)
            {
                Check.True(all.Add(LegacyTable[i].type), "duplicate legacy type " + LegacyTable[i].type);
                Check.True(values.Contains(LegacyTable[i].type), "legacy table entry is a real WorldEventTypes value: " + LegacyTable[i].type);
                Check.Equal(LegacyTable[i].tag, PhoneFormat.EventTag(LegacyTable[i].type), "tag " + LegacyTable[i].type);
                Check.Equal(LegacyTable[i].tone, PhoneFormat.EventToneOf(LegacyTable[i].type), "tone " + LegacyTable[i].type);
                Check.Equal("", PhoneFormat.EventCopy(LegacyTable[i].type), "legacy copy stays empty in EventCopy: " + LegacyTable[i].type);
            }
            for (int i = 0; i < L8L10Table.Length; i++)
            {
                Check.True(all.Add(L8L10Table[i].type), "duplicate L8-L10 type " + L8L10Table[i].type);
                Check.True(values.Contains(L8L10Table[i].type), "L8-L10 table entry is a real WorldEventTypes value: " + L8L10Table[i].type);
                Check.Equal(L8L10Table[i].tag, PhoneFormat.EventTag(L8L10Table[i].type), "tag " + L8L10Table[i].type);
                Check.Equal(L8L10Table[i].tone, PhoneFormat.EventToneOf(L8L10Table[i].type), "tone " + L8L10Table[i].type);
                Check.Equal(L8L10Table[i].copy, PhoneFormat.EventCopy(L8L10Table[i].type), "copy " + L8L10Table[i].type);
            }

            for (int i = 0; i < WaveATable.Length; i++)
            {
                Check.True(all.Add(WaveATable[i].type), "duplicate Wave A type " + WaveATable[i].type);
                Check.True(values.Contains(WaveATable[i].type), "Wave A table entry is a real WorldEventTypes value: " + WaveATable[i].type);
                Check.Equal(WaveATable[i].tag, PhoneFormat.EventTag(WaveATable[i].type), "tag " + WaveATable[i].type);
                Check.Equal(WaveATable[i].tone, PhoneFormat.EventToneOf(WaveATable[i].type), "tone " + WaveATable[i].type);
                Check.Equal(WaveATable[i].copy, PhoneFormat.EventCopy(WaveATable[i].type), "copy " + WaveATable[i].type);
            }

            for (int i = 0; i < WaveA2Table.Length; i++)
            {
                Check.True(all.Add(WaveA2Table[i].type), "duplicate Wave A2 type " + WaveA2Table[i].type);
                Check.True(values.Contains(WaveA2Table[i].type), "Wave A2 table entry is a real WorldEventTypes value: " + WaveA2Table[i].type);
                Check.Equal(WaveA2Table[i].tag, PhoneFormat.EventTag(WaveA2Table[i].type), "tag " + WaveA2Table[i].type);
                Check.Equal(WaveA2Table[i].tone, PhoneFormat.EventToneOf(WaveA2Table[i].type), "tone " + WaveA2Table[i].type);
                Check.Equal(WaveA2Table[i].copy, PhoneFormat.EventCopy(WaveA2Table[i].type), "copy " + WaveA2Table[i].type);
            }

            for (int i = 0; i < WaveBTable.Length; i++)
            {
                Check.True(all.Add(WaveBTable[i].type), "duplicate Wave B type " + WaveBTable[i].type);
                Check.True(values.Contains(WaveBTable[i].type), "Wave B table entry is a real WorldEventTypes value: " + WaveBTable[i].type);
                Check.Equal(WaveBTable[i].tag, PhoneFormat.EventTag(WaveBTable[i].type), "tag " + WaveBTable[i].type);
                Check.Equal(WaveBTable[i].tone, PhoneFormat.EventToneOf(WaveBTable[i].type), "tone " + WaveBTable[i].type);
                Check.Equal(WaveBTable[i].copy, PhoneFormat.EventCopy(WaveBTable[i].type), "copy " + WaveBTable[i].type);
            }

            for (int i = 0; i < WaveDTable.Length; i++)
            {
                Check.True(all.Add(WaveDTable[i].type), "duplicate Wave D type " + WaveDTable[i].type);
                Check.True(values.Contains(WaveDTable[i].type), "Wave D table entry is a real WorldEventTypes value: " + WaveDTable[i].type);
                Check.Equal(WaveDTable[i].tag, PhoneFormat.EventTag(WaveDTable[i].type), "tag " + WaveDTable[i].type);
                Check.Equal(WaveDTable[i].tone, PhoneFormat.EventToneOf(WaveDTable[i].type), "tone " + WaveDTable[i].type);
                Check.Equal(WaveDTable[i].copy, PhoneFormat.EventCopy(WaveDTable[i].type), "copy " + WaveDTable[i].type);
            }

            for (int i = 0; i < WaveETable.Length; i++)
            {
                Check.True(all.Add(WaveETable[i].type), "duplicate Wave E type " + WaveETable[i].type);
                Check.True(values.Contains(WaveETable[i].type), "Wave E table entry is a real WorldEventTypes value: " + WaveETable[i].type);
                Check.Equal(WaveETable[i].tag, PhoneFormat.EventTag(WaveETable[i].type), "tag " + WaveETable[i].type);
                Check.Equal(WaveETable[i].tone, PhoneFormat.EventToneOf(WaveETable[i].type), "tone " + WaveETable[i].type);
                Check.Equal(WaveETable[i].copy, PhoneFormat.EventCopy(WaveETable[i].type), "copy " + WaveETable[i].type);
            }

            for (int i = 0; i < WaveFTable.Length; i++)
            {
                Check.True(all.Add(WaveFTable[i].type), "duplicate Wave F type " + WaveFTable[i].type);
                Check.True(values.Contains(WaveFTable[i].type), "Wave F table entry is a real WorldEventTypes value: " + WaveFTable[i].type);
                Check.Equal(WaveFTable[i].tag, PhoneFormat.EventTag(WaveFTable[i].type), "tag " + WaveFTable[i].type);
                Check.Equal(WaveFTable[i].tone, PhoneFormat.EventToneOf(WaveFTable[i].type), "tone " + WaveFTable[i].type);
                Check.Equal(WaveFTable[i].copy, PhoneFormat.EventCopy(WaveFTable[i].type), "copy " + WaveFTable[i].type);
            }

            for (int i = 0; i < WaveG2Table.Length; i++)
            {
                Check.True(all.Add(WaveG2Table[i].type), "duplicate Wave G2 type " + WaveG2Table[i].type);
                Check.True(values.Contains(WaveG2Table[i].type), "Wave G2 table entry is a real WorldEventTypes value: " + WaveG2Table[i].type);
                Check.Equal(WaveG2Table[i].tag, PhoneFormat.EventTag(WaveG2Table[i].type), "tag " + WaveG2Table[i].type);
                Check.Equal(WaveG2Table[i].tone, PhoneFormat.EventToneOf(WaveG2Table[i].type), "tone " + WaveG2Table[i].type);
                Check.Equal(WaveG2Table[i].copy, PhoneFormat.EventCopy(WaveG2Table[i].type), "copy " + WaveG2Table[i].type);
            }

            for (int i = 0; i < WaveP3Table.Length; i++)
            {
                Check.True(all.Add(WaveP3Table[i].type), "duplicate Wave P3 type " + WaveP3Table[i].type);
                Check.True(values.Contains(WaveP3Table[i].type), "Wave P3 table entry is a real WorldEventTypes value: " + WaveP3Table[i].type);
                Check.Equal(WaveP3Table[i].tag, PhoneFormat.EventTag(WaveP3Table[i].type), "tag " + WaveP3Table[i].type);
                Check.Equal(WaveP3Table[i].tone, PhoneFormat.EventToneOf(WaveP3Table[i].type), "tone " + WaveP3Table[i].type);
                Check.Equal(WaveP3Table[i].copy, PhoneFormat.EventCopy(WaveP3Table[i].type), "copy " + WaveP3Table[i].type);
            }

            string[] allowed = { "[!]", "[+]", "[$]", "[>]", "[?]" };
            HashSet<string> taggedTypes = new HashSet<string>();
            for (int i = 0; i < Leap2Table.Length; i++) taggedTypes.Add(Leap2Table[i].type);
            for (int i = 0; i < L8L10Table.Length; i++) taggedTypes.Add(L8L10Table[i].type);
            for (int i = 0; i < WaveATable.Length; i++) taggedTypes.Add(WaveATable[i].type);
            for (int i = 0; i < WaveA2Table.Length; i++) taggedTypes.Add(WaveA2Table[i].type);
            for (int i = 0; i < WaveBTable.Length; i++) taggedTypes.Add(WaveBTable[i].type);
            for (int i = 0; i < WaveDTable.Length; i++) taggedTypes.Add(WaveDTable[i].type);
            for (int i = 0; i < WaveETable.Length; i++) taggedTypes.Add(WaveETable[i].type);
            for (int i = 0; i < WaveFTable.Length; i++) taggedTypes.Add(WaveFTable[i].type);
            for (int i = 0; i < WaveG2Table.Length; i++) taggedTypes.Add(WaveG2Table[i].type);
            for (int i = 0; i < WaveP3Table.Length; i++) taggedTypes.Add(WaveP3Table[i].type);
            BalanceConfig cfg = PhoneCfg();
            int extra = 0;
            for (int i = 0; i < values.Count; i++)
            {
                string type = values[i];
                if (all.Contains(type))
                {
                    // all 48 classified values resolve to one of the 5 hud-spec tags and a tone; the
                    // 34 tagged rows (16 Leap 2 + 18 L8-L10) carry a clean fallback copy, legacy 14 do not
                    string tag = PhoneFormat.EventTag(type);
                    Check.True(Array.IndexOf(allowed, tag) >= 0, "tag of " + type + " is one of the 5 hud-spec tags, got '" + tag + "'");
                    Check.True(Array.IndexOf(Enum.GetValues(typeof(PhoneFormat.EventTone)), PhoneFormat.EventToneOf(type)) >= 0, "tone of " + type + " is a real EventTone");
                    if (taggedTypes.Contains(type)) Check.True(PhoneFormat.EventCopy(type).Length > 0, "tagged type has a fallback copy: " + type);
                    else Check.Equal("", PhoneFormat.EventCopy(type), "legacy type keeps no fallback copy: " + type);
                    continue;
                }
                // beyond the 48: unchanged generic path (no tag, Neutral, no copy; plain summary, raw type on empty)
                extra++;
                Check.Equal("", PhoneFormat.EventTag(type), "unclassified type has no tag (generic path): " + type);
                Check.Equal(PhoneFormat.EventTone.Neutral, PhoneFormat.EventToneOf(type), "unclassified type is Neutral: " + type);
                Check.Equal("", PhoneFormat.EventCopy(type), "unclassified type gets no invented copy: " + type);
                WorldEvent withSummary = new WorldEvent(7, "ashford", type, "", "", "Raw summary.");
                Check.Equal("[Day 1 \u00B7 07:00] Raw summary.", PhoneFormat.EventLine(withSummary, cfg), "unclassified type summary row is unchanged: " + type);
                Check.Equal(LegacyReference(withSummary, cfg), PhoneFormat.EventLine(withSummary, cfg), "unclassified type == old formatter: " + type);
                WorldEvent bare = new WorldEvent(7, "ashford", type, "", "", "");
                Check.Equal("[Day 1 \u00B7 07:00] " + type, PhoneFormat.EventLine(bare, cfg), "unclassified type empty summary -> raw type: " + type);
            }
            Check.Equal(0, extra, "all 88 WorldEventTypes values are classified (no unclassified constant left)");
            Check.Equal("[!]", PhoneFormat.TagTrouble, "TagTrouble constant");
            Check.Equal("[+]", PhoneFormat.TagGain, "TagGain constant");
            Check.Equal("[$]", PhoneFormat.TagCash, "TagCash constant");
            Check.Equal("[>]", PhoneFormat.TagTravel, "TagTravel constant");
            Check.Equal("[?]", PhoneFormat.TagCrisis, "TagCrisis constant");
            Check.Equal("", PhoneFormat.NoTag, "NoTag constant");
        }

        private static void PhoneEvents_LegacyTypes_OutputUnchanged_ByteForByte()
        {
            BalanceConfig cfg = PhoneCfg();
            for (int i = 0; i < LegacyTable.Length; i++)
            {
                string type = LegacyTable[i].type;
                // summary present: the raw summary line, no tag added
                WorldEvent evt = new WorldEvent(7, "ashford", type, "a", "t", "Something old happened.");
                string line = PhoneFormat.EventLine(evt, cfg);
                Check.Equal("[Day 1 \u00B7 07:00] Something old happened.", line, "legacy summary line " + type);
                Check.Equal(LegacyReference(evt, cfg), line, "legacy summary line == old formatter " + type);
                Check.False(line.Contains(PhoneFormat.EventTag(type)), "legacy row carries no tag " + type);

                // trimmed summary
                WorldEvent padded = new WorldEvent(7, "ashford", type, "", "", "  Padded summary  ");
                Check.Equal("[Day 1 \u00B7 07:00] Padded summary", PhoneFormat.EventLine(padded, cfg), "legacy summary trimmed " + type);

                // empty summary: old raw-type fallback, never tag/copy
                WorldEvent bare = new WorldEvent(7, "ashford", type, "", "", "");
                Check.Equal("[Day 1 \u00B7 07:00] " + type, PhoneFormat.EventLine(bare, cfg), "legacy empty summary -> raw type " + type);
                WorldEvent nullSummary = new WorldEvent(7, "ashford", type, "", "", null);
                Check.Equal("[Day 1 \u00B7 07:00] " + type, PhoneFormat.EventLine(nullSummary, cfg), "legacy null summary -> raw type " + type);

                // long summary: NOT clipped for legacy rows (unchanged behaviour)
                string longText = new string('a', 80);
                WorldEvent longEvt = new WorldEvent(7, "ashford", type, "", "", longText);
                Check.Equal("[Day 1 \u00B7 07:00] " + longText, PhoneFormat.EventLine(longEvt, cfg), "legacy long summary unclipped " + type);
                Check.Equal(LegacyReference(longEvt, cfg), PhoneFormat.EventLine(longEvt, cfg), "legacy long summary == old formatter " + type);

                // padding around the type still resolves to the legacy type
                WorldEvent paddedType = new WorldEvent(7, "ashford", "  " + type + "  ", "", "", "");
                Check.Equal("[Day 1 \u00B7 07:00] " + type, PhoneFormat.EventLine(paddedType, cfg), "legacy padded type trimmed " + type);
            }

            // legacy type with a different tick (Day 2 · 07:00)
            Check.Equal("[Day 2 \u00B7 07:00] old", PhoneFormat.EventLine(new WorldEvent(31, "ashford", "rival_raid", "", "", "old"), cfg), "legacy day-clock prefix");
        }

        private static void PhoneEvents_Leap2Types_TaggedRow_CopyFallback_ClipTo64()
        {
            BalanceConfig cfg = PhoneCfg();
            for (int i = 0; i < Leap2Table.Length; i++)
            {
                string type = Leap2Table[i].type;
                string tag = Leap2Table[i].tag;
                string copy = Leap2Table[i].copy;

                // summary present -> tag + summary
                WorldEvent evt = new WorldEvent(7, "ashford", type, "", "", "Something new happened.");
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " Something new happened.", PhoneFormat.EventLine(evt, cfg), "tagged summary row " + type);

                // empty / whitespace / null summary -> clean copy, never the raw type id
                WorldEvent empty = new WorldEvent(7, "ashford", type, "", "", "");
                string fallbackLine = PhoneFormat.EventLine(empty, cfg);
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " " + copy, fallbackLine, "fallback copy row " + type);
                Check.False(fallbackLine.Contains(type), "fallback row never leaks the raw type id " + type);
                Check.Equal(fallbackLine, PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", "   \t "), cfg), "whitespace summary -> copy " + type);
                Check.Equal(fallbackLine, PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", null), cfg), "null summary -> copy " + type);

                // the tag + text body never exceeds 64 characters
                string body = BodyOf(fallbackLine);
                Check.True(body.Length <= HudFormat.EventTextMaxChars, "fallback body <= 64 for " + type + " (" + body.Length + ")");
                Check.Equal(tag.Length + 1 + copy.Length, body.Length, "fallback body = tag + space + copy " + type);

                // exact budget: 64 - (tag 3 + space 1) = 60 chars of text fit without clipping
                int budget = HudFormat.EventTextMaxChars - (tag.Length + 1);
                Check.Equal(60, budget, "text budget for a 3-char tag");
                string exact = new string('x', budget);
                string exactLine = PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", exact), cfg);
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " " + exact, exactLine, "exact 60-char summary fits " + type);
                Check.Equal(HudFormat.EventTextMaxChars, BodyOf(exactLine).Length, "exact body length 64 " + type);

                // one over: clipped to budget with "…"
                string over = new string('y', budget + 1);
                string overLine = PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", over), cfg);
                string overBody = BodyOf(overLine);
                Check.Equal(HudFormat.EventTextMaxChars, overBody.Length, "over-budget body clipped to 64 " + type);
                Check.True(overBody.EndsWith("\u2026", StringComparison.Ordinal), "clipped body ends with the ellipsis " + type);
                Check.Equal(tag + " " + new string('y', budget - 1) + "\u2026", overBody, "clipped body keeps the tag + 59 chars + ellipsis " + type);

                // very long summary with newlines / tabs: single line, <= 64 body, no control chars
                string messy = "Word " + new string('z', 100) + "\nsecond line\ttabbed";
                WorldEvent messyEvt = new WorldEvent(7, "ashford", type, "", "", messy);
                string messyLine = PhoneFormat.EventLine(messyEvt, cfg);
                string messyBody = BodyOf(messyLine);
                Check.True(messyBody.Length <= HudFormat.EventTextMaxChars, "messy long summary clipped " + type);
                Check.True(messyBody.StartsWith(tag + " Word ", StringComparison.Ordinal), "messy tag + text prefix " + type);
                Check.False(messyBody.Contains("\n") || messyBody.Contains("\r") || messyBody.Contains("\t"), "messy summary flattened to one line " + type);
                Check.True(messyBody.EndsWith("\u2026", StringComparison.Ordinal), "messy long summary ends with ellipsis " + type);
                Check.False(messyLine.Contains("\n"), "full feed row is a single line " + type);

                // padded type still resolves to the Leap 2 row
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " Something new happened.", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "  " + type + "  ", "", "", "Something new happened."), cfg), "padded Leap 2 type " + type);

                // other ticks: Day 1 00:00 (tick 0) and Day 2 07:00 (tick 31)
                Check.Equal("[Day 1 \u00B7 00:00] " + tag + " Something new happened.", PhoneFormat.EventLine(new WorldEvent(0, "ashford", type, "", "", "Something new happened."), cfg), "tick 0 prefix " + type);
                Check.Equal("[Day 2 \u00B7 07:00] " + tag + " Something new happened.", PhoneFormat.EventLine(new WorldEvent(31, "ashford", type, "", "", "Something new happened."), cfg), "tick 31 prefix " + type);
            }
        }

        private static void PhoneEvents_Leap2Types_ExactCopyTable()
        {
            // Pinned expected lines for the empty-summary case (the clean copy table itself).
            string[] expected =
            {
                "[Day 1 \u00B7 07:00] [+] Lab upgraded \u2014 a cleaner cook, better quality.",
                "[Day 1 \u00B7 07:00] [!] IRS notice: your books have attracted attention.",
                "[Day 1 \u00B7 07:00] [!] Forensic IRS audit: dirty cash seized.",
                "[Day 1 \u00B7 07:00] [!] Undercover buyer! You sold to a vice cop.",
                "[Day 1 \u00B7 07:00] [!] Wiretap planted: the phones are being listened to.",
                "[Day 1 \u00B7 07:00] [!] A lieutenant betrayed you.",
                "[Day 1 \u00B7 07:00] [!] A lieutenant quit: morale hit bottom.",
                "[Day 1 \u00B7 07:00] [+] Lieutenant hired \u2014 on the payroll.",
                "[Day 1 \u00B7 07:00] [>] Lieutenant dismissed \u2014 off the payroll.",
                "[Day 1 \u00B7 07:00] [!] Convoy intercepted on the highway.",
                "[Day 1 \u00B7 07:00] [+] Convoy arrived \u2014 the cargo is in the crate.",
                "[Day 1 \u00B7 07:00] [!] Weigh station ahead \u2014 troopers inspecting trucks.",
                "[Day 1 \u00B7 07:00] [$] Civic pillar bribed \u2014 favor bought.",
                "[Day 1 \u00B7 07:00] [+] Faction quest complete \u2014 reward claimed.",
                "[Day 1 \u00B7 07:00] [?] Crisis \u2014 a decision is waiting in the War Room.",
                "[Day 1 \u00B7 07:00] [+] Crisis resolved \u2014 the dust settles.",
            };
            Check.Equal(16, expected.Length, "expected table size");
            BalanceConfig cfg = PhoneCfg();
            for (int i = 0; i < Leap2Table.Length; i++)
            {
                string line = PhoneFormat.EventLine(new WorldEvent(7, "ashford", Leap2Table[i].type, "", "", ""), cfg);
                Check.Equal(expected[i], line, "exact fallback line " + Leap2Table[i].type);
            }

            // copy lengths: every copy <= 60 chars so "[x] " + copy fits in 64; no copy starts with a tag or carries a newline
            for (int i = 0; i < Leap2Table.Length; i++)
            {
                string copy = Leap2Table[i].copy;
                Check.True(copy.Length > 0 && copy.Length <= 60, "copy length 1..60 for " + Leap2Table[i].type + " (" + copy.Length + ")");
                Check.False(copy.StartsWith("[", StringComparison.Ordinal), "copy carries no tag prefix: " + Leap2Table[i].type);
                Check.False(copy.Contains("\n") || copy.Contains("\r"), "copy is one line: " + Leap2Table[i].type);
                Check.True(copy.EndsWith(".", StringComparison.Ordinal), "copy is a full sentence: " + Leap2Table[i].type);
            }
            // §8 copy anchors (level5-7-statewide.md §8 wording where it names the case)
            Check.Equal("IRS notice: your books have attracted attention.", PhoneFormat.EventCopy("irs_notice") + "", "irs_notice copy body");
            Check.True(PhoneFormat.EventCopy("weigh_station_inspection").StartsWith("Weigh station ahead \u2014 troopers inspecting trucks.", StringComparison.Ordinal), "weigh-station copy from §8");
            Check.True(PhoneFormat.EventCopy("undercover_buyer").StartsWith("Undercover buyer!", StringComparison.Ordinal), "undercover buyer copy from §8");
            Check.True(PhoneFormat.EventCopy("crisis_resolved").StartsWith("Crisis resolved", StringComparison.Ordinal), "crisis resolved copy");
        }

        private static void PhoneEvents_TagTone_Tables_Exact_AndNullSafe()
        {
            for (int i = 0; i < Leap2Table.Length; i++)
            {
                Check.Equal(Leap2Table[i].tag, PhoneFormat.EventTag(Leap2Table[i].type), "Leap 2 tag " + Leap2Table[i].type);
                Check.Equal(Leap2Table[i].tone, PhoneFormat.EventToneOf(Leap2Table[i].type), "Leap 2 tone " + Leap2Table[i].type);
                // surrounding whitespace is tolerated
                Check.Equal(Leap2Table[i].tag, PhoneFormat.EventTag("  " + Leap2Table[i].type + " "), "padded type tag " + Leap2Table[i].type);
                Check.Equal(Leap2Table[i].tone, PhoneFormat.EventToneOf(Leap2Table[i].type + "\t"), "padded type tone " + Leap2Table[i].type);
            }
            for (int i = 0; i < LegacyTable.Length; i++)
            {
                Check.Equal(LegacyTable[i].tag, PhoneFormat.EventTag(LegacyTable[i].type), "legacy tag " + LegacyTable[i].type);
                Check.Equal(LegacyTable[i].tone, PhoneFormat.EventToneOf(LegacyTable[i].type), "legacy tone " + LegacyTable[i].type);
            }

            Check.Equal("", PhoneFormat.EventTag(null), "null type -> no tag");
            Check.Equal("", PhoneFormat.EventTag(""), "empty type -> no tag");
            Check.Equal("", PhoneFormat.EventTag("   "), "blank type -> no tag");
            Check.Equal("", PhoneFormat.EventTag("IRS_NOTICE"), "type lookup is exact (lower-case ids), uppercase is unknown");
            Check.Equal(PhoneFormat.EventTone.Neutral, PhoneFormat.EventToneOf(null), "null type -> Neutral");
            Check.Equal(PhoneFormat.EventTone.Neutral, PhoneFormat.EventToneOf(""), "empty type -> Neutral");
            Check.Equal(PhoneFormat.EventTone.Neutral, PhoneFormat.EventToneOf("market_craze"), "unknown type -> Neutral");
            Check.Equal("", PhoneFormat.EventCopy(null), "null type -> no copy");
            Check.Equal("", PhoneFormat.EventCopy("rival_raid"), "legacy type -> no copy");
            Check.Equal("", PhoneFormat.EventCopy("market_craze"), "unknown type -> no copy");

            // tone vocabulary is exactly the four requested values
            Check.Equal(0, (int)PhoneFormat.EventTone.Neutral, "tone Neutral = 0");
            Check.Equal(1, (int)PhoneFormat.EventTone.Good, "tone Good = 1");
            Check.Equal(2, (int)PhoneFormat.EventTone.Bad, "tone Bad = 2");
            Check.Equal(3, (int)PhoneFormat.EventTone.Alert, "tone Alert = 3");
            Check.Equal(4, Enum.GetValues(typeof(PhoneFormat.EventTone)).Length, "four tones");

            // §8 tone anchors: amber -> Alert, red -> Bad, green -> Good
            Check.Equal(PhoneFormat.EventTone.Alert, PhoneFormat.EventToneOf("irs_notice"), "IRS notice = amber/Alert");
            Check.Equal(PhoneFormat.EventTone.Alert, PhoneFormat.EventToneOf("weigh_station_inspection"), "weigh station = amber/Alert");
            Check.Equal(PhoneFormat.EventTone.Bad, PhoneFormat.EventToneOf("irs_audit"), "forensic audit = red/Bad");
            Check.Equal(PhoneFormat.EventTone.Bad, PhoneFormat.EventToneOf("undercover_buyer"), "undercover buyer = red/Bad");
            Check.Equal(PhoneFormat.EventTone.Bad, PhoneFormat.EventToneOf("wiretap_placed"), "wiretap placed = red/Bad");
            Check.Equal(PhoneFormat.EventTone.Bad, PhoneFormat.EventToneOf("convoy_intercepted"), "convoy intercepted = red/Bad");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("convoy_arrived"), "convoy arrived = green/Good");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("lab_upgraded"), "lab upgraded = green/Good");
            // §22 tag anchors: raid/IRS/wiretap/jail/undercover = [!], arrivals/lab = [+], travel/leaving = [>], crisis = [?]
            Check.Equal("[!]", PhoneFormat.EventTag("rival_raid"), "raid = [!]");
            Check.Equal("[!]", PhoneFormat.EventTag("jailed"), "jail = [!]");
            Check.Equal("[!]", PhoneFormat.EventTag("wiretap_placed"), "wiretap = [!]");
            Check.Equal("[!]", PhoneFormat.EventTag("undercover_buyer"), "undercover = [!]");
            Check.Equal("[!]", PhoneFormat.EventTag("irs_notice"), "IRS notice = [!]");
            Check.Equal("[+]", PhoneFormat.EventTag("convoy_arrived"), "arrival = [+]");
            Check.Equal("[+]", PhoneFormat.EventTag("lab_upgraded"), "lab = [+]");
            Check.Equal("[>]", PhoneFormat.EventTag("lieutenant_dismissed"), "leaving the roster = [>]");
            Check.Equal("[$]", PhoneFormat.EventTag("pillar_bribed"), "bribe = [$] cash movement");
            Check.Equal("[?]", PhoneFormat.EventTag("crisis"), "crisis = [?]");
        }

        private static void PhoneEvents_UnknownTypesAndNulls_KeepLegacyPath()
        {
            BalanceConfig cfg = PhoneCfg();
            // unknown (future) type with a summary: plain line, no tag, no clipping (legacy path)
            WorldEvent unknown = new WorldEvent(7, "ashford", "market_craze", "", "", "Craze: House Pods up in Ashford.");
            Check.Equal("[Day 1 \u00B7 07:00] Craze: House Pods up in Ashford.", PhoneFormat.EventLine(unknown, cfg), "unknown type keeps the plain summary row");
            Check.Equal(LegacyReference(unknown, cfg), PhoneFormat.EventLine(unknown, cfg), "unknown type == old formatter");
            // unknown type without summary: raw type fallback (unchanged)
            Check.Equal("[Day 1 \u00B7 07:00] market_craze", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "market_craze", "", "", ""), cfg), "unknown type, empty summary -> raw type");
            // unknown long summary is not clipped
            string longText = new string('q', 90);
            Check.Equal("[Day 1 \u00B7 07:00] " + longText, PhoneFormat.EventLine(new WorldEvent(7, "ashford", "market_craze", "", "", longText), cfg), "unknown type long summary not clipped");

            // null/empty type + empty summary -> "World event" (unchanged)
            Check.Equal("[Day 1 \u00B7 07:00] World event", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "", "", "", ""), cfg), "empty type + empty summary -> World event");
            Check.Equal("[Day 1 \u00B7 07:00] World event", PhoneFormat.EventLine(new WorldEvent(7, "ashford", null, "", "", null), cfg), "null type + null summary -> World event");
            Check.Equal("[Day 1 \u00B7 07:00] World event", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "   ", "", "", "  "), cfg), "blank type + blank summary -> World event");
            Check.Equal("[Day 1 \u00B7 07:00] A summary", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "", "", "", "A summary"), cfg), "empty type + summary -> plain summary");

            // nulls
            Check.Equal("", PhoneFormat.EventLine(null, cfg), "null event -> empty row");
            Check.Throws<ArgumentNullException>(delegate { PhoneFormat.EventLine(new WorldEvent(7, "x", "lab_upgraded", "", "", "s"), null); }, "null cfg throws for legacy path");
            Check.Throws<ArgumentNullException>(delegate { PhoneFormat.EventLine(new WorldEvent(7, "x", "rival_raid", "", "", "s"), null); }, "null cfg throws for legacy types");

            // Determinism: the same event formats identically every time
            WorldEvent e = new WorldEvent(7, "ashford", "lab_upgraded", "", "", "Lab upgraded.");
            Check.Equal(PhoneFormat.EventLine(e, cfg), PhoneFormat.EventLine(e, cfg), "deterministic output");
        }

        private static void PhoneEvents_DigestFormat_Delegates_AndBuildFeed()
        {
            BalanceConfig cfg = PhoneCfg();
            WorldEvent legacy = new WorldEvent(7, "ashford", "rival_raid", "", "", "Iron Hogs MC raided The Rusty Spur (integrity 90).");
            WorldEvent leap2NoSummary = new WorldEvent(8, "ashford", "irs_notice", "", "", "");
            WorldEvent leap2Summary = new WorldEvent(9, "ashford", "lab_upgraded", "", "", "Back-Room Grow lab upgraded to level 1 ($150).");

            Check.Equal(PhoneFormat.EventLine(legacy, cfg), DigestFormat.EventLine(legacy, cfg), "digest delegates legacy row");
            Check.Equal(PhoneFormat.EventLine(leap2NoSummary, cfg), DigestFormat.EventLine(leap2NoSummary, cfg), "digest delegates Leap 2 fallback row");
            Check.Equal("[Day 1 \u00B7 08:00] [!] IRS notice: your books have attracted attention.", DigestFormat.EventLine(leap2NoSummary, cfg), "digest Leap 2 fallback row exact");
            Check.Equal("", DigestFormat.EventLine(null, cfg), "digest null event -> empty");

            List<WorldEvent> events = new List<WorldEvent> { legacy, leap2NoSummary, leap2Summary };
            List<string> feed = DigestFormat.BuildFeed(events, cfg, 8);
            Check.Seq(new[]
            {
                "[Day 1 \u00B7 09:00] [+] Back-Room Grow lab upgraded to level 1 ($150).",
                "[Day 1 \u00B7 08:00] [!] IRS notice: your books have attracted attention.",
                "[Day 1 \u00B7 07:00] Iron Hogs MC raided The Rusty Spur (integrity 90)."
            }, feed, "digest feed newest first: Leap 2 rows tagged/fallback, legacy row unchanged");

            List<string> capped = DigestFormat.BuildFeed(events, cfg, 2);
            Check.Equal(2, capped.Count, "maxRows caps the digest feed");
            Check.Equal(feed[0], capped[0], "newest first row kept");
            Check.Equal(feed[1], capped[1], "second newest row kept");

            Check.Equal(0, DigestFormat.BuildFeed(null, cfg, 8).Count, "null events -> empty feed");
            Check.Throws<ArgumentNullException>(delegate { DigestFormat.BuildFeed(events, null, 8); }, "digest null cfg throws");
        }

        private static void PhoneEvents_HudFormat_Clip_Table()
        {
            Check.Equal(64, HudFormat.EventTextMaxChars, "EventTextMaxChars = 64");
            Check.Equal("\u2026", HudFormat.Ellipsis, "Ellipsis constant");

            Check.Equal("", HudFormat.Clip(null, 10), "null -> empty");
            Check.Equal("", HudFormat.Clip("abc", 0), "maxChars 0 -> empty");
            Check.Equal("", HudFormat.Clip("abc", -3), "negative maxChars -> empty");
            Check.Equal("", HudFormat.Clip("   ", 10), "blank -> empty");
            Check.Equal("abc", HudFormat.Clip("abc", 10), "short text unchanged");
            Check.Equal("abc", HudFormat.Clip("  abc  ", 10), "trimmed");
            Check.Equal("abcdef", HudFormat.Clip("abcdef", 6), "exact fit unchanged");
            Check.Equal("abcd\u2026", HudFormat.Clip("abcdef", 5), "one over -> 4 chars + ellipsis");
            Check.Equal("abc\u2026", HudFormat.Clip("abcdef", 4), "4 budget");
            Check.Equal("\u2026", HudFormat.Clip("abcdef", 1), "budget 1 -> ellipsis only");
            Check.Equal("a", HudFormat.Clip("a", 1), "single char fits budget 1");
            Check.Equal("hello\u2026", HudFormat.Clip("hello world", 7), "trailing space trimmed before the ellipsis (6 chars <= 7)");
            Check.Equal("hello w\u2026", HudFormat.Clip("hello world", 8), "cut inside the text keeps the space");
            Check.Equal("line break here", HudFormat.Clip("  line\nbreak\there  ", 64), "CR/LF/TAB flattened + trimmed");
            Check.Equal("a b", HudFormat.Clip("a\r\nb", 10), "CRLF -> one space");
            Check.Equal("a b", HudFormat.Clip("a \t  \n b", 10), "whitespace runs collapse to one space");
            Check.Equal("hello world", HudFormat.Clip("hello   world", 64), "multiple spaces collapse");
            Check.Equal(new string('a', 63) + "\u2026", HudFormat.Clip(new string('a', 200), 64), "long text clipped to 64 (63 + ellipsis)");
            Check.Equal(64, HudFormat.Clip(new string('a', 200), 64).Length, "clipped length == maxChars");
            Check.Equal(64, HudFormat.Clip(new string('a', 65), 64).Length, "65 -> 64 with ellipsis");
            Check.Equal(new string('a', 64), HudFormat.Clip(new string('a', 64), 64), "64 fits unchanged");
        }

        private static void PhoneEvents_EndToEnd_RealCoreLogEntries_TaggedRows()
        {
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");

            // real Core actions -> real WorldState.log entries with Core's own summaries
            CoreResult lab = gm.TryUpgradeLab("ashford_grow");
            Check.True(lab.success, "fixture: lab upgraded in real Core");
            WorldEvent labEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.LabUpgraded, labEvt.type, "Core logged lab_upgraded");
            string labLine = PhoneFormat.EventLine(labEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [+] " + labEvt.summary, labLine, "lab_upgraded row = tag + Core summary");
            Check.True(BodyOf(labLine).Length <= 64, "lab_upgraded row body <= 64 (" + BodyOf(labLine).Length + ")");
            Check.False(labLine.Contains("lab_upgraded"), "no raw type id in the lab_upgraded row");

            CoreResult bribe = gm.TryBribePillar("ashford", "sheriff");
            Check.True(bribe.success, "fixture: pillar bribed in real Core");
            WorldEvent bribeEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.PillarBribed, bribeEvt.type, "Core logged pillar_bribed");
            string bribeLine = PhoneFormat.EventLine(bribeEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [$] " + bribeEvt.summary, bribeLine, "pillar_bribed row = [$] + Core summary");
            Check.True(bribeLine.StartsWith("[Day 1 \u00B7 07:00] [$] Bribed sheriff in Ashford: favor 25 (-$100 dirty).", StringComparison.Ordinal), "pillar_bribed row wording: " + bribeLine);
            Check.True(BodyOf(bribeLine).Length <= 64, "pillar_bribed row body <= 64 (" + BodyOf(bribeLine).Length + ")");

            CoreResult tap = gm.TryPlaceWiretap("ashford");
            Check.True(tap.success, "fixture: wiretap placed in real Core");
            WorldEvent tapEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.WiretapPlaced, tapEvt.type, "Core logged wiretap_placed");
            string tapLine = PhoneFormat.EventLine(tapEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [!] " + tapEvt.summary, tapLine, "wiretap_placed row = [!] + Core summary");
            Check.True(BodyOf(tapLine).Length <= 64, "wiretap_placed row body <= 64 (" + BodyOf(tapLine).Length + ")");

            // an empty-summary Leap 2 event appended like a trim/older save would -> clean copy, not the type id
            WorldEvent synthetic = new WorldEvent(7, "ashford", WorldEventTypes.IrsAudit, "irs", OwnerIds.Player, "");
            gm.State.log.Add(synthetic);
            string syntheticLine = PhoneFormat.EventLine(gm.State.log[gm.State.log.Count - 1], gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [!] Forensic IRS audit: dirty cash seized.", syntheticLine, "empty-summary irs_audit row uses the clean copy");

            // digest and phone feed read the same rows
            List<string> feed = DigestFormat.BuildFeed(gm.State.log, gm.Config, 8);
            Check.True(feed.Contains(syntheticLine), "digest feed carries the tagged irs_audit row");
            Check.True(feed.Contains(labLine), "digest feed carries the tagged lab_upgraded row");
        }

        private static void PhoneEvents_L8L10Types_TaggedRow_CopyFallback_ClipTo64()
        {
            BalanceConfig cfg = PhoneCfg();
            for (int i = 0; i < L8L10Table.Length; i++)
            {
                string type = L8L10Table[i].type;
                string tag = L8L10Table[i].tag;
                string copy = L8L10Table[i].copy;

                // summary present -> tag + summary
                WorldEvent evt = new WorldEvent(7, "ashford", type, "", "", "Something happened.");
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " Something happened.", PhoneFormat.EventLine(evt, cfg), "L8-L10 tagged summary row " + type);

                // empty / whitespace / null summary -> clean copy, never the raw type id
                WorldEvent empty = new WorldEvent(7, "ashford", type, "", "", "");
                string fallbackLine = PhoneFormat.EventLine(empty, cfg);
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " " + copy, fallbackLine, "L8-L10 fallback copy row " + type);
                Check.False(fallbackLine.Contains(type), "L8-L10 fallback row never leaks the raw type id " + type);
                Check.Equal(fallbackLine, PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", "   \t "), cfg), "whitespace summary -> copy " + type);
                Check.Equal(fallbackLine, PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", null), cfg), "null summary -> copy " + type);

                string body = BodyOf(fallbackLine);
                Check.True(body.Length <= HudFormat.EventTextMaxChars, "L8-L10 fallback body <= 64 for " + type + " (" + body.Length + ")");
                Check.Equal(tag.Length + 1 + copy.Length, body.Length, "L8-L10 fallback body = tag + space + copy " + type);

                // exact budget (60 chars of text) fits untruncated; one over clips to 64 with the tag kept
                int budget = HudFormat.EventTextMaxChars - (tag.Length + 1);
                string exact = new string('x', budget);
                string exactLine = PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", exact), cfg);
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " " + exact, exactLine, "L8-L10 exact 60-char summary fits " + type);
                Check.Equal(HudFormat.EventTextMaxChars, BodyOf(exactLine).Length, "L8-L10 exact body length 64 " + type);

                string over = new string('y', budget + 1);
                string overLine = PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", over), cfg);
                string overBody = BodyOf(overLine);
                Check.Equal(HudFormat.EventTextMaxChars, overBody.Length, "L8-L10 over-budget body clipped to 64 " + type);
                Check.Equal(tag + " " + new string('y', budget - 1) + "\u2026", overBody, "L8-L10 clipped body keeps the tag + 59 chars + ellipsis " + type);

                // long real-Core-shaped summary with newlines / tabs -> one line, <= 64 body
                string messy = "Word " + new string('z', 100) + "\nsecond line\ttabbed";
                string messyLine = PhoneFormat.EventLine(new WorldEvent(7, "ashford", type, "", "", messy), cfg);
                string messyBody = BodyOf(messyLine);
                Check.True(messyBody.StartsWith(tag + " Word ", StringComparison.Ordinal), "L8-L10 messy tag + text prefix " + type);
                Check.True(messyBody.Length <= HudFormat.EventTextMaxChars, "L8-L10 messy body clipped " + type);
                Check.True(messyBody.EndsWith("\u2026", StringComparison.Ordinal), "L8-L10 messy body ends with ellipsis " + type);
                Check.False(messyLine.Contains("\n") || messyLine.Contains("\r") || messyLine.Contains("\t"), "L8-L10 row is one clean line " + type);

                // padded type still resolves to the tagged row; other ticks
                Check.Equal("[Day 1 \u00B7 07:00] " + tag + " Something happened.", PhoneFormat.EventLine(new WorldEvent(7, "ashford", "  " + type + "  ", "", "", "Something happened."), cfg), "L8-L10 padded type " + type);
                Check.Equal("[Day 1 \u00B7 00:00] " + tag + " Something happened.", PhoneFormat.EventLine(new WorldEvent(0, "ashford", type, "", "", "Something happened."), cfg), "L8-L10 tick 0 prefix " + type);
                Check.Equal("[Day 2 \u00B7 07:00] " + tag + " Something happened.", PhoneFormat.EventLine(new WorldEvent(31, "ashford", type, "", "", "Something happened."), cfg), "L8-L10 tick 31 prefix " + type);
            }
        }

        private static void PhoneEvents_L8L10Types_ExactCopyTable()
        {
            // Pinned expected lines for the empty-summary case of the 18 L8-L10 event types.
            string[] expected =
            {
                "[Day 1 \u00B7 07:00] [!] A rival skims your take: dirty cash is leaking.",
                "[Day 1 \u00B7 07:00] [!] A rival is talking to the Feds \u2014 Heat is climbing.",
                "[Day 1 \u00B7 07:00] [!] Coup! A rival moves on your sites \u2014 defend them.",
                "[Day 1 \u00B7 07:00] [!] Strike failed \u2014 the grudge grows deeper.",
                "[Day 1 \u00B7 07:00] [+] A rival boss is defeated \u2014 their city is open.",
                "[Day 1 \u00B7 07:00] [?] Sit-Down begun \u2014 the booth is booked for two.",
                "[Day 1 \u00B7 07:00] [?] Sit-down round: a move is on the table.",
                "[Day 1 \u00B7 07:00] [?] The sit-down ends: terms, a truce or a cold booth.",
                "[Day 1 \u00B7 07:00] [$] Shell formed: the company is open for business.",
                "[Day 1 \u00B7 07:00] [$] Laundered through a shell \u2014 the books read like rent.",
                "[Day 1 \u00B7 07:00] [!] Shell audited: a clerk read the books too closely.",
                "[Day 1 \u00B7 07:00] [!] Raid on your site \u2014 integrity drops, the file grows.",
                "[Day 1 \u00B7 07:00] [!] RICO task force seized assets from your books.",
                "[Day 1 \u00B7 07:00] [!] Evidence filed: the case against you grows.",
                "[Day 1 \u00B7 07:00] [+] Evidence dismissed \u2014 the case file gets lighter.",
                "[Day 1 \u00B7 07:00] [?] Ending reached \u2014 the final chapter begins.",
                "[Day 1 \u00B7 07:00] [?] Side story offered \u2014 check the notice board.",
                "[Day 1 \u00B7 07:00] [+] Side story resolved \u2014 the dust settles.",
            };
            Check.Equal(18, expected.Length, "expected table size");
            BalanceConfig cfg = PhoneCfg();
            for (int i = 0; i < L8L10Table.Length; i++)
            {
                string line = PhoneFormat.EventLine(new WorldEvent(7, "ashford", L8L10Table[i].type, "", "", ""), cfg);
                Check.Equal(expected[i], line, "exact L8-L10 fallback line " + L8L10Table[i].type);
                Check.Equal(expected[i], PhoneFormat.EventLine(new WorldEvent(7, "ashford", L8L10Table[i].type, "", "", null), cfg), "exact L8-L10 fallback line (null summary) " + L8L10Table[i].type);
            }

            // copy lengths: every copy 1..60 chars so tag + space + copy fits in 64; full sentence, no tag prefix, no newline
            for (int i = 0; i < L8L10Table.Length; i++)
            {
                string copy = L8L10Table[i].copy;
                Check.True(copy.Length > 0 && copy.Length <= 60, "L8-L10 copy length 1..60 for " + L8L10Table[i].type + " (" + copy.Length + ")");
                Check.False(copy.StartsWith("[", StringComparison.Ordinal), "L8-L10 copy carries no tag prefix: " + L8L10Table[i].type);
                Check.False(copy.Contains("\n") || copy.Contains("\r"), "L8-L10 copy is one line: " + L8L10Table[i].type);
                Check.True(copy.EndsWith(".", StringComparison.Ordinal), "L8-L10 copy is a full sentence: " + L8L10Table[i].type);
                Check.False(copy.Contains(L8L10Table[i].type), "L8-L10 copy never contains the raw type id: " + L8L10Table[i].type);
            }

            // tone buckets of the 18: 7 Bad, 6 Alert, 5 Good, 0 Neutral; tag palette: [!] 8, [?] 5, [+] 3, [$] 2
            int bad = 0, alert = 0, good = 0, neutral = 0, trouble = 0, choice = 0, gain = 0, cash = 0;
            for (int i = 0; i < L8L10Table.Length; i++)
            {
                switch (L8L10Table[i].tone)
                {
                    case PhoneFormat.EventTone.Bad: bad++; break;
                    case PhoneFormat.EventTone.Alert: alert++; break;
                    case PhoneFormat.EventTone.Good: good++; break;
                    default: neutral++; break;
                }
                if (L8L10Table[i].tag == "[!]") trouble++;
                else if (L8L10Table[i].tag == "[?]") choice++;
                else if (L8L10Table[i].tag == "[+]") gain++;
                else if (L8L10Table[i].tag == "[$]") cash++;
            }
            Check.Equal(7, bad, "L8-L10 Bad tone count");
            Check.Equal(6, alert, "L8-L10 Alert tone count");
            Check.Equal(5, good, "L8-L10 Good tone count");
            Check.Equal(0, neutral, "L8-L10 Neutral tone count");
            Check.Equal(8, trouble, "L8-L10 [!] count");
            Check.Equal(5, choice, "L8-L10 [?] count");
            Check.Equal(3, gain, "L8-L10 [+] count");
            Check.Equal(2, cash, "L8-L10 [$] count");

            // narrative anchors (§1-§4 wording where it names the case)
            Check.True(PhoneFormat.EventCopy("sitdown_begun").StartsWith("Sit-Down begun", StringComparison.Ordinal), "sit-down begun anchor");
            Check.True(PhoneFormat.EventCopy("sitdown_result").StartsWith("The sit-down ends", StringComparison.Ordinal), "sit-down result anchor");
            Check.True(PhoneFormat.EventCopy("shell_formed").StartsWith("Shell formed:", StringComparison.Ordinal), "shell formed anchor");
            Check.True(PhoneFormat.EventCopy("shell_laundered").Contains("the books read like rent"), "shell laundered anchor (§2)");
            Check.True(PhoneFormat.EventCopy("shell_audited").StartsWith("Shell audited:", StringComparison.Ordinal), "shell audited anchor (§2)");
            Check.True(PhoneFormat.EventCopy("law_raid").StartsWith("Raid on your site", StringComparison.Ordinal), "law raid anchor (§3)");
            Check.True(PhoneFormat.EventCopy("rico_seizure").Contains("RICO task force seized assets"), "rico seizure anchor (§3)");
            Check.True(PhoneFormat.EventCopy("evidence_filed").StartsWith("Evidence filed:", StringComparison.Ordinal), "evidence filed anchor (§4)");
            Check.True(PhoneFormat.EventCopy("evidence_dismissed").StartsWith("Evidence dismissed", StringComparison.Ordinal), "evidence dismissed anchor (§4)");
            Check.True(PhoneFormat.EventCopy("ending_reached").StartsWith("Ending reached", StringComparison.Ordinal), "ending reached anchor (§4)");
            Check.True(PhoneFormat.EventCopy("storylet_offered").StartsWith("Side story offered", StringComparison.Ordinal), "storylet offered anchor");
            Check.True(PhoneFormat.EventCopy("storylet_resolved").StartsWith("Side story resolved", StringComparison.Ordinal), "storylet resolved anchor");
        }

        private static void PhoneEvents_L8L10_EndToEnd_RealCoreLogEntries_TaggedRows()
        {
            // Fixture with clean/dirty cash for the Leap 3 actions and one catalog nemesis.
            BalanceConfig cfg = NewConfig();
            cfg.startingCleanCash = 10000;
            cfg.startingDirtyCash = 5000;
            WorldCatalog catalog = NewCatalog();
            catalog.nemeses.Add(new NemesisData { id = "nem_01", archetypeId = "kingpin", displayName = "Don Marchetti", traitId = "skimmer", homeCityId = "ashford" });
            GameManager gm = new GameManager(cfg, catalog);
            gm.NewGame();

            // sitdown_begun (real SitDownRules.Begin via GameManager.TryBeginSitDown)
            CoreResult sit = gm.TryBeginSitDown("nem_01");
            Check.True(sit.success, "fixture: sit-down begins in real Core (" + sit.error + ")");
            WorldEvent sitEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.SitDownBegun, sitEvt.type, "Core logged sitdown_begun");
            string sitLine = PhoneFormat.EventLine(sitEvt, gm.Config);
            Check.True(sitLine.StartsWith("[Day 1 \u00B7 07:00] [?] Sit-down began with Don Marchetti", StringComparison.Ordinal), "sitdown_begun row: " + sitLine);
            Check.True(BodyOf(sitLine).Length <= 64, "sitdown_begun row body <= 64 (" + BodyOf(sitLine).Length + ")");

            // shell_formed (real GameManager.TryFormShell)
            CoreResult shell = gm.TryFormShell("ashford", "corner_store");
            Check.True(shell.success, "fixture: shell formed in real Core (" + shell.error + ")");
            WorldEvent shellEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.ShellFormed, shellEvt.type, "Core logged shell_formed");
            string shellLine = PhoneFormat.EventLine(shellEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [$] " + shellEvt.summary, shellLine, "shell_formed row = [$] + Core summary");
            Check.True(shellLine.StartsWith("[Day 1 \u00B7 07:00] [$] Formed a Corner Store shell in Ashford ($800 clean).", StringComparison.Ordinal), "shell_formed row wording: " + shellLine);
            Check.True(BodyOf(shellLine).Length <= 64, "shell_formed row body <= 64 (" + BodyOf(shellLine).Length + ")");

            // evidence_filed + evidence_dismissed (real CaseFileRules.AddEvidence / GameManager.TryDismissEvidence)
            Check.True(CaseFileRules.AddEvidence(gm.State, gm.Config, "ev_01", gm.State.tickIndex), "fixture: evidence filed in real Core");
            WorldEvent filedEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.EvidenceFiled, filedEvt.type, "Core logged evidence_filed");
            string filedLine = PhoneFormat.EventLine(filedEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [!] " + filedEvt.summary, filedLine, "evidence_filed row = [!] + Core summary");
            Check.True(filedLine.StartsWith("[Day 1 \u00B7 07:00] [!] Evidence filed: ev_01", StringComparison.Ordinal), "evidence_filed row wording: " + filedLine);

            CoreResult dismiss = gm.TryDismissEvidence("ev_01");
            Check.True(dismiss.success, "fixture: evidence dismissed in real Core (" + dismiss.error + ")");
            WorldEvent dismissedEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.EvidenceDismissed, dismissedEvt.type, "Core logged evidence_dismissed");
            string dismissedLine = PhoneFormat.EventLine(dismissedEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [+] " + dismissedEvt.summary, dismissedLine, "evidence_dismissed row = [+] + Core summary");
            Check.True(BodyOf(dismissedLine).Length <= 64, "evidence_dismissed row body <= 64 (" + BodyOf(dismissedLine).Length + ")");

            // ending_reached (real GameManager.TryWalkAway -> ending_ghost)
            CoreResult walk = gm.TryWalkAway();
            Check.True(walk.success, "fixture: walk away in real Core (" + walk.error + ")");
            WorldEvent endingEvt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.EndingReached, endingEvt.type, "Core logged ending_reached");
            string endingLine = PhoneFormat.EventLine(endingEvt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [?] " + endingEvt.summary, endingLine, "ending_reached row = [?] + Core summary");
            Check.True(endingLine.StartsWith("[Day 1 \u00B7 07:00] [?] Ending reached: Ghost", StringComparison.Ordinal), "ending_reached row wording: " + endingLine);
            Check.True(BodyOf(endingLine).Length <= 64, "ending_reached row body <= 64 (" + BodyOf(endingLine).Length + ")");

            // empty-summary L8-L10 events appended like an older save -> clean copy, never the raw type id
            WorldEvent synthetic = new WorldEvent(7, "ashford", WorldEventTypes.RicoSeizure, "rico_task_force", "", "");
            gm.State.log.Add(synthetic);
            string syntheticLine = PhoneFormat.EventLine(gm.State.log[gm.State.log.Count - 1], gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [!] RICO task force seized assets from your books.", syntheticLine, "empty-summary rico_seizure row uses the clean copy");

            // digest feed carries the tagged L8-L10 rows newest first
            List<string> feed = DigestFormat.BuildFeed(gm.State.log, gm.Config, 8);
            Check.True(feed.Contains(syntheticLine), "digest feed carries the tagged rico_seizure row");
            Check.True(feed.Contains(endingLine), "digest feed carries the tagged ending_reached row");
            Check.True(feed.Contains(shellLine), "digest feed carries the tagged shell_formed row");
            Check.True(feed.Contains(filedLine), "digest feed carries the tagged evidence_filed row");
        }

        private static void PhoneEvents_TrashCollected_TaggedRow_Copy_And_RealCoreLog()
        {
            BalanceConfig cfg = PhoneCfg();
            // tag / tone / copy
            Check.Equal("[$]", PhoneFormat.EventTag("trash_collected"), "trash_collected tag [$] (cash movement)");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("trash_collected"), "trash_collected tone Good");
            Check.Equal("Trash collected \u2014 the yard is clean again.", PhoneFormat.EventCopy("trash_collected"), "trash_collected fallback copy");
            Check.True(PhoneFormat.EventCopy("trash_collected").Length <= 60, "trash_collected copy <= 60 chars");

            // blank summary -> clean copy, never the raw type id
            string fallback = PhoneFormat.EventLine(new WorldEvent(7, "ashford", "trash_collected", "player", "ashford_grow", ""), cfg);
            Check.Equal("[Day 1 \u00B7 07:00] [$] Trash collected \u2014 the yard is clean again.", fallback, "trash_collected fallback line");
            Check.False(fallback.Contains("trash_collected"), "fallback row never leaks the raw type id");
            Check.True(BodyOf(fallback).Length <= 64, "fallback body <= 64");

            // real Core: TryCollectTrashSite pays and logs trash_collected -> tagged row
            GameManager gm = NewGame();
            Own(gm, "ashford_grow");
            gm.State.FindBusiness("ashford_grow", out _).waste = 6;
            int paid = gm.TryCollectTrashSite("ashford_grow");
            Check.Equal(24, paid, "fixture: 6 bags * $4 = $24 dirty");
            WorldEvent evt = gm.State.log[gm.State.log.Count - 1];
            Check.Equal(WorldEventTypes.TrashCollected, evt.type, "Core logged trash_collected");
            string line = PhoneFormat.EventLine(evt, gm.Config);
            Check.Equal("[Day 1 \u00B7 07:00] [$] " + evt.summary, line, "trash_collected row = [$] + Core summary");
            Check.True(line.StartsWith("[Day 1 \u00B7 07:00] [$] Collected 6 bags of trash in Ashford ($24 dirty).", StringComparison.Ordinal), "trash_collected row wording: " + line);
            Check.True(BodyOf(line).Length <= 64, "trash_collected body <= 64 (" + BodyOf(line).Length + ")");

            // digest feed carries the tagged row
            List<string> feed = DigestFormat.BuildFeed(gm.State.log, gm.Config, 8);
            Check.True(feed.Contains(line), "digest feed carries the tagged trash_collected row");
        }

        private static void PhoneEvents_SlotStage_SlotDone_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave A2 production-slot events (Sal's TryManualStage / TryHarvestSlot log slot_stage / slot_done)
            Check.Equal("[+]", PhoneFormat.EventTag("slot_stage"), "slot_stage tag [+]");
            Check.Equal("[+]", PhoneFormat.EventTag("slot_done"), "slot_done tag [+]");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("slot_stage"), "slot_stage tone Good");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("slot_done"), "slot_done tone Good");
            Check.Equal("A production slot moved to the next stage.", PhoneFormat.EventCopy("slot_stage"), "slot_stage fallback copy");
            Check.Equal("A production slot is ready to harvest.", PhoneFormat.EventCopy("slot_done"), "slot_done fallback copy");
            Check.True(PhoneFormat.EventCopy("slot_stage").Length <= 60, "slot_stage copy <= 60 chars");
            Check.True(PhoneFormat.EventCopy("slot_done").Length <= 60, "slot_done copy <= 60 chars");

            // blank summary -> clean copy, never the raw type id
            string stageFallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", "slot_stage", "player", "ashford_grow", ""), cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] A production slot moved to the next stage.", stageFallback, "slot_stage fallback line");
            Check.False(stageFallback.Contains("slot_stage"), "slot_stage fallback never leaks the raw type id");
            string doneFallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", "slot_done", "player", "ashford_grow", null), cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] A production slot is ready to harvest.", doneFallback, "slot_done fallback line");
            Check.False(doneFallback.Contains("slot_done"), "slot_done fallback never leaks the raw type id");
            Check.True(BodyOf(stageFallback).Length <= 64 && BodyOf(doneFallback).Length <= 64, "fallback bodies <= 64");

            // real Core summary wording (GameManager.TryManualStage / TryHarvestSlot) -> tag + Core summary
            WorldEvent stageEvt = new WorldEvent(9, "ashford", WorldEventTypes.SlotStage, OwnerIds.Player, "ashford_grow", "Grow Tent: plant done, next veg (purity 104%).");
            string stageLine = PhoneFormat.EventLine(stageEvt, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] Grow Tent: plant done, next veg (purity 104%).", stageLine, "slot_stage row = [+] + Core summary");
            Check.True(BodyOf(stageLine).Length <= 64, "slot_stage summary body <= 64 (" + BodyOf(stageLine).Length + ")");
            WorldEvent doneEvt = new WorldEvent(9, "ashford", WorldEventTypes.SlotDone, OwnerIds.Player, "ashford_grow", "Harvested Herb in Ashford: 4 units at 104%.");
            string doneLine = PhoneFormat.EventLine(doneEvt, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] Harvested Herb in Ashford: 4 units at 104%.", doneLine, "slot_done row = [+] + Core summary");
            Check.True(BodyOf(doneLine).Length <= 64, "slot_done summary body <= 64 (" + BodyOf(doneLine).Length + ")");

            // long Core summary is clipped with the tag kept; digest feed carries the rows
            string longSummary = "Grow Tent: harvest finished \u2014 ready to harvest, with a very long trailing explanation that will not fit";
            string longLine = PhoneFormat.EventLine(new WorldEvent(9, "ashford", WorldEventTypes.SlotStage, "player", "ashford_grow", longSummary), cfg);
            Check.True(BodyOf(longLine).StartsWith("[+] Grow Tent: "), "long summary keeps the tag: " + BodyOf(longLine));
            Check.True(BodyOf(longLine).Length <= 64 && BodyOf(longLine).EndsWith("\u2026", StringComparison.Ordinal), "long summary clipped to 64 with the ellipsis");
            List<string> feed = DigestFormat.BuildFeed(new List<WorldEvent> { stageEvt, doneEvt }, cfg, 8);
            Check.Seq(new[] { doneLine, stageLine }, feed, "digest feed newest first with both slot rows");
        }

        private static void PhoneEvents_WaveB_DealAndRegular_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave B deals / regulars (Sal's DealRules / GameManager.TryAcceptDeal / TryCompleteDeal / RegularRules)
            string[] types = { "deal_offered", "deal_accepted", "deal_completed", "deal_expired", "regular_hooked", "regular_demanding" };
            string[] tags = { "[?]", "[>]", "[$]", "[!]", "[+]", "[!]" };
            PhoneFormat.EventTone[] tones = { PhoneFormat.EventTone.Alert, PhoneFormat.EventTone.Neutral, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Alert, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Alert };
            string[] copies =
            {
                "A new order is waiting on your phone.",
                "Order accepted \u2014 deliver it before the deadline.",
                "Delivery done \u2014 paid in dirty cash.",
                "A deal expired \u2014 the window closed.",
                "A regular is hooked on your product.",
                "A regular is demanding \u2014 serve them or they walk."
            };
            for (int i = 0; i < types.Length; i++)
            {
                Check.Equal(tags[i], PhoneFormat.EventTag(types[i]), types[i] + " tag");
                Check.Equal(tones[i], PhoneFormat.EventToneOf(types[i]), types[i] + " tone");
                Check.Equal(copies[i], PhoneFormat.EventCopy(types[i]), types[i] + " fallback copy");
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                Check.Equal(tags[i], PhoneFormat.EventTag("  " + types[i] + " "), types[i] + " tag trimmed");

                // blank / null summary -> clean copy, never the raw type id
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording (DealRules.GenerateOffers / GameManager deal + regular logging) -> tag + Core summary
            WorldEvent offered = new WorldEvent(9, "ashford", WorldEventTypes.DealOffered, "buyer", "offer_1", "New order: Bourbon x3 \u00B7 $21/unit \u00B7 expires in 12h");
            string offeredLine = PhoneFormat.EventLine(offered, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [?] New order: Bourbon x3 \u00B7 $21/unit \u00B7 expires in 12h", offeredLine, "deal_offered row = [?] + Core summary");
            Check.True(BodyOf(offeredLine).Length <= 64, "deal_offered body <= 64 (" + BodyOf(offeredLine).Length + ")");
            WorldEvent accepted = new WorldEvent(9, "ashford", WorldEventTypes.DealAccepted, OwnerIds.Player, "deal_1", "Deal accepted: bourbon x3 \u00B7 $21/unit \u00B7 due in 8h.");
            string acceptedLine = PhoneFormat.EventLine(accepted, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [>] Deal accepted: bourbon x3 \u00B7 $21/unit \u00B7 due in 8h.", acceptedLine, "deal_accepted row = [>] + Core summary");
            Check.True(BodyOf(acceptedLine).Length <= 64, "deal_accepted body <= 64 (" + BodyOf(acceptedLine).Length + ")");
            WorldEvent completed = new WorldEvent(9, "ashford", WorldEventTypes.DealCompleted, OwnerIds.Player, "deal_1", "Deal done: 4 x Bourbon = $84 dirty.");
            string completedLine = PhoneFormat.EventLine(completed, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [$] Deal done: 4 x Bourbon = $84 dirty.", completedLine, "deal_completed row = [$] + Core summary");
            WorldEvent expired = new WorldEvent(9, "ashford", WorldEventTypes.DealExpired, "buyer", "offer_1", "Offer expired: offer_1.");
            string expiredLine = PhoneFormat.EventLine(expired, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [!] Offer expired: offer_1.", expiredLine, "deal_expired row = [!] + Core summary");
            WorldEvent hooked = new WorldEvent(9, "ashford", WorldEventTypes.RegularHooked, "regular", "regular_1", "Regular 1 is hooked (dependence 60%).");
            string hookedLine = PhoneFormat.EventLine(hooked, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] Regular 1 is hooked (dependence 60%).", hookedLine, "regular_hooked row = [+] + Core summary");
            WorldEvent demanding = new WorldEvent(9, "ashford", WorldEventTypes.RegularDemanding, "regular", "regular_1", "Regular 1 is demanding \u2014 serve them or they walk.");
            string demandingLine = PhoneFormat.EventLine(demanding, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [!] Regular 1 is demanding \u2014 serve them or they walk.", demandingLine, "regular_demanding row = [!] + Core summary");
            Check.True(BodyOf(demandingLine).Length <= 64, "regular_demanding body <= 64 (" + BodyOf(demandingLine).Length + ")");

            // long Core summaries are clipped with the tag kept; digest feed carries all six rows
            WorldEvent longEvt = new WorldEvent(9, "ashford", WorldEventTypes.DealOffered, "buyer", "offer_2", "New order: Cellar Caps x4 \u00B7 $18/unit \u00B7 industrial district \u00B7 expires in 12h \u2014 a very long trailing note");
            string longLine = PhoneFormat.EventLine(longEvt, cfg);
            Check.True(BodyOf(longLine).StartsWith("[?] New order: "), "long summary keeps the tag: " + BodyOf(longLine));
            Check.True(BodyOf(longLine).Length <= 64 && BodyOf(longLine).EndsWith("\u2026", StringComparison.Ordinal), "long summary clipped to 64 with the ellipsis");
            List<string> feed = DigestFormat.BuildFeed(new List<WorldEvent> { offered, accepted, completed, expired, hooked, demanding }, cfg, 8);
            Check.Seq(new[] { demandingLine, hookedLine, expiredLine, completedLine, acceptedLine, offeredLine }, feed, "digest feed newest first with all six Wave B rows");
        }

        private static void PhoneEvents_WaveD_StaffDealerPackContainer_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave D (staff / dealers / packing / containers) - StaffRules + GameManager.TryHireStaff / container verbs
            string[] types = { "staff_hired", "staff_unpaid", "staff_quit", "dealer_sold", "dealer_robbed", "dealer_arrested", "packed", "unpacked", "container_created", "item_moved" };
            string[] tags = { "[+]", "[!]", "[!]", "[$]", "[!]", "[!]", "[+]", "[>]", "[+]", "[>]" };
            PhoneFormat.EventTone[] tones =
            {
                PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Alert, PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Bad,
                PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Neutral, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Neutral
            };
            string[] copies =
            {
                "Staff hired \u2014 on the payroll now.",
                "Wages short \u2014 the staff went unpaid.",
                "A staff member quit \u2014 unpaid too long.",
                "Dealer sold stock \u2014 dirty cash in.",
                "A dealer was robbed on the route.",
                "A dealer was arrested \u2014 off the route.",
                "Stock packed \u2014 bagged and ready to move.",
                "Pack unpacked \u2014 back to loose stock.",
                "A storage container was placed.",
                "Stock moved between containers."
            };
            for (int i = 0; i < types.Length; i++)
            {
                Check.Equal(tags[i], PhoneFormat.EventTag(types[i]), types[i] + " tag");
                Check.Equal(tones[i], PhoneFormat.EventToneOf(types[i]), types[i] + " tone");
                Check.Equal(copies[i], PhoneFormat.EventCopy(types[i]), types[i] + " fallback copy");
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                // "packed" is a real word inside the packed/unpacked copy: only flag ids the copy does not spell itself
                if (!copies[i].Contains(types[i])) Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording (GameManager.TryHireStaff / StaffRules / container verbs) -> tag + Core summary
            string[] summaries =
            {
                "Hired Rosa (botanist) in Ashford for $150.",
                "Staff wages short: $40 due, $10 clean.",
                "Rosa quit \u2014 unpaid for 3 days.",
                "Dealer sold 4 Herb \u2014 $96 dirty.",
                "Dealer robbed: Vince Marlow lost $120 dirty on the route.",
                "Dealer arrested: Vince Marlow was picked up \u2014 out for 2 days.",
                "Packed baggies of Herb.",
                "Unpacked a pack into loose in cont_1.",
                "Placed a rack container in Ashford (24 slots).",
                "Moved 4 pack(s) from cont_1 to cont_2."
            };
            List<WorldEvent> events = new List<WorldEvent>();
            string[] lines = new string[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                WorldEvent evt = new WorldEvent(9, "ashford", types[i], OwnerIds.Player, "x", summaries[i]);
                events.Add(evt);
                lines[i] = PhoneFormat.EventLine(evt, cfg);
                Check.True(lines[i].StartsWith("[Day 1 \u00B7 09:00] " + tags[i] + " "), types[i] + " summary row keeps the tag: " + lines[i]);
                Check.True(BodyOf(lines[i]).Length <= 64, types[i] + " summary body <= 64 (" + BodyOf(lines[i]).Length + "): " + lines[i]);
            }
            Check.Equal("[Day 1 \u00B7 09:00] [+] Hired Rosa (botanist) in Ashford for $150.", lines[0], "staff_hired row");
            Check.Equal("[Day 1 \u00B7 09:00] [$] Dealer sold 4 Herb \u2014 $96 dirty.", lines[3], "dealer_sold row");
            Check.Equal("[Day 1 \u00B7 09:00] [!] Dealer robbed: Vince Marlow lost $120 dirty on the route.", lines[4], "dealer_robbed row");
            Check.True(BodyOf(lines[7]).StartsWith("[>] Unpacked a pack"), "unpacked row keeps the tag: " + lines[7]);

            // long summary is clipped with the tag kept; digest feed carries the rows newest first
            WorldEvent longEvt = new WorldEvent(9, "ashford", WorldEventTypes.DealerRobbed, "dealer", "staff_1", "Dealer robbed: Vince Marlow lost $120 dirty on the route, and a very long trailing explanation that will not fit");
            string longLine = PhoneFormat.EventLine(longEvt, cfg);
            Check.True(BodyOf(longLine).StartsWith("[!] Dealer robbed: "), "long summary keeps the tag: " + BodyOf(longLine));
            Check.True(BodyOf(longLine).Length <= 64 && BodyOf(longLine).EndsWith("\u2026", StringComparison.Ordinal), "long summary clipped to 64 with the ellipsis");
            int feedCap = types.Length < DigestFormat.MaxEvents ? types.Length : DigestFormat.MaxEvents;
            List<string> feed = DigestFormat.BuildFeed(events, cfg, 12);
            Check.Equal(feedCap, feed.Count, "digest feed carries the newest Wave D rows (capped by DigestFormat.MaxEvents)");
            Check.Equal(lines[types.Length - 1], feed[0], "digest feed newest first (item_moved)");
            Check.Equal(lines[types.Length - 2], feed[1], "digest feed second row (container_created)");
        }

        private static void PhoneEvents_WaveE_InvestigationWanted_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave E (law / investigation / wanted ladder) - InvestigationRules + GameManager.ResolveFrisk / TryAssaultOfficer
            string[] types = { "investigating", "frisk_passed", "frisk_caught", "wanted_escalated", "resisted_arrest", "assault_officer", "wanted_dead_or_alive", "evaded" };
            string[] tags = { "[!]", "[+]", "[!]", "[!]", "[!]", "[!]", "[!]", "[+]" };
            PhoneFormat.EventTone[] tones =
            {
                PhoneFormat.EventTone.Alert, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Bad,
                PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Good
            };
            string[] copies =
            {
                "Investigating \u2014 a detective is asking around.",
                "Frisk passed \u2014 clean.",
                "Frisked and caught \u2014 contraband seized.",
                "Wanted \u2014 a warrant is out for your arrest.",
                "Resisted arrest \u2014 the Heat is climbing.",
                "Assaulted an officer \u2014 the Heat is climbing.",
                "Wanted Dead or Alive \u2014 every cop has your photo.",
                "Evaded \u2014 the warrant went cold."
            };
            for (int i = 0; i < types.Length; i++)
            {
                Check.Equal(tags[i], PhoneFormat.EventTag(types[i]), types[i] + " tag");
                Check.Equal(tones[i], PhoneFormat.EventToneOf(types[i]), types[i] + " tone");
                Check.Equal(copies[i], PhoneFormat.EventCopy(types[i]), types[i] + " fallback copy");
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                if (!copies[i].Contains(types[i])) Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording (InvestigationRules / GameManager.ResolveFrisk / TryAssaultOfficer)
            string[] summaries =
            {
                "Investigating: a detective is asking around Ashford (suspicion 12).",
                "Frisk passed in Ashford \u2014 clean.",
                "Caught in Ashford: confiscated 4 units, fined $150, jailed 24 ticks.",
                "Wanted: an arrest warrant is out in Ashford (Heat 75).",
                "Resisted arrest in Ashford (Heat +10).",
                "Shoved an officer in Ashford \u2014 Heat +10.",
                "Wanted Dead or Alive: every cop in the corridor has your photo (Ashford, Heat 100).",
                "Evaded: the warrant in Ashford went cold."
            };
            List<WorldEvent> events = new List<WorldEvent>();
            string[] lines = new string[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                WorldEvent evt = new WorldEvent(9, "ashford", types[i], OwnerIds.Player, "ashford", summaries[i]);
                events.Add(evt);
                lines[i] = PhoneFormat.EventLine(evt, cfg);
                Check.True(lines[i].StartsWith("[Day 1 \u00B7 09:00] " + tags[i] + " "), types[i] + " summary row keeps the tag: " + lines[i]);
                Check.True(BodyOf(lines[i]).Length <= 64, types[i] + " summary body <= 64 (" + BodyOf(lines[i]).Length + "): " + lines[i]);
            }
            Check.Equal("[Day 1 \u00B7 09:00] [+] Frisk passed in Ashford \u2014 clean.", lines[1], "frisk_passed row");
            Check.Equal("[Day 1 \u00B7 09:00] [!] Resisted arrest in Ashford (Heat +10).", lines[4], "resisted_arrest row");
            Check.Equal("[Day 1 \u00B7 09:00] [+] Evaded: the warrant in Ashford went cold.", lines[7], "evaded row");
            Check.True(BodyOf(lines[0]).StartsWith("[!] Investigating: "), "investigating row keeps the tag: " + lines[0]);
            Check.True(BodyOf(lines[2]).EndsWith("\u2026", StringComparison.Ordinal), "long frisk_caught summary is clipped: " + lines[2]);

            // long summary clipped with tag kept; digest feed carries the newest rows (cap 8)
            WorldEvent longEvt = new WorldEvent(9, "ashford", WorldEventTypes.FriskCaught, "cop", OwnerIds.Player, "Caught in Ashford: confiscated 4 units from every pocket, fined $150 clean, jailed 24 ticks, and a very long trailing note");
            string longLine = PhoneFormat.EventLine(longEvt, cfg);
            Check.True(BodyOf(longLine).StartsWith("[!] Caught in Ashford: "), "long summary keeps the tag: " + BodyOf(longLine));
            Check.True(BodyOf(longLine).Length <= 64 && BodyOf(longLine).EndsWith("\u2026", StringComparison.Ordinal), "long summary clipped to 64 with the ellipsis");
            List<string> feed = DigestFormat.BuildFeed(events, cfg, 12);
            Check.Equal(DigestFormat.MaxEvents, feed.Count, "digest feed capped at DigestFormat.MaxEvents");
            Check.Equal(lines[types.Length - 1], feed[0], "digest feed newest first (evaded)");
        }

        private static void PhoneEvents_WaveF_Bank_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave F (bank) - GameManager.TryBankDeposit / TryBankWithdraw + BankRules.ProcessRollover
            Check.Equal("[$]", PhoneFormat.EventTag("bank_deposit"), "bank_deposit tag [$]");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("bank_deposit"), "bank_deposit tone Good");
            Check.Equal("Bank deposit \u2014 clean cash moved to the vault.", PhoneFormat.EventCopy("bank_deposit"), "bank_deposit fallback copy");
            Check.Equal("[$]", PhoneFormat.EventTag("bank_withdraw"), "bank_withdraw tag [$]");
            Check.Equal(PhoneFormat.EventTone.Neutral, PhoneFormat.EventToneOf("bank_withdraw"), "bank_withdraw tone Neutral");
            Check.Equal("Bank withdrawal \u2014 cash back in hand.", PhoneFormat.EventCopy("bank_withdraw"), "bank_withdraw fallback copy");
            Check.Equal("[+]", PhoneFormat.EventTag("bank_interest"), "bank_interest tag [+]");
            Check.Equal(PhoneFormat.EventTone.Good, PhoneFormat.EventToneOf("bank_interest"), "bank_interest tone Good");
            Check.Equal("Bank interest paid \u2014 the vault pays its rent.", PhoneFormat.EventCopy("bank_interest"), "bank_interest fallback copy");

            string[] types = { "bank_deposit", "bank_withdraw", "bank_interest" };
            string[] tags = { "[$]", "[$]", "[+]" };
            string[] copies = { "Bank deposit \u2014 clean cash moved to the vault.", "Bank withdrawal \u2014 cash back in hand.", "Bank interest paid \u2014 the vault pays its rent." };
            for (int i = 0; i < types.Length; i++)
            {
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording -> tag + Core summary
            WorldEvent deposit = new WorldEvent(9, "ashford", WorldEventTypes.BankDeposit, OwnerIds.Player, "ashford", "Banked $500 clean.");
            string depositLine = PhoneFormat.EventLine(deposit, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [$] Banked $500 clean.", depositLine, "bank_deposit row");
            WorldEvent withdraw = new WorldEvent(9, "ashford", WorldEventTypes.BankWithdraw, OwnerIds.Player, "ashford", "Withdrew $200 clean from the bank.");
            string withdrawLine = PhoneFormat.EventLine(withdraw, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [$] Withdrew $200 clean from the bank.", withdrawLine, "bank_withdraw row");
            WorldEvent interest = new WorldEvent(9, "ashford", WorldEventTypes.BankInterest, "bank", OwnerIds.Player, "Bank interest: +$12 clean.");
            string interestLine = PhoneFormat.EventLine(interest, cfg);
            Check.Equal("[Day 1 \u00B7 09:00] [+] Bank interest: +$12 clean.", interestLine, "bank_interest row");
            List<string> feed = DigestFormat.BuildFeed(new List<WorldEvent> { deposit, withdraw, interest }, cfg, 8);
            Check.Seq(new[] { interestLine, withdrawLine, depositLine }, feed, "digest feed newest first with the three bank rows");
        }

        private static void PhoneEvents_WaveG2_TributeVehicle_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave G2: Tribute prompt T-33 (tribute_stalled, tribute_defaulted) + system 9 T-01 vehicles
            // (vehicle_driven, vehicle_refueled, vehicle_out_of_fuel). Tags/copy follow Sal's T-17/T-33/T-01
            // handoff table (docs/notebooks/sal.md "Handoff - T-17 / T-33 / T-01").
            string[] types = { "tribute_stalled", "tribute_defaulted", "vehicle_driven", "vehicle_refueled", "vehicle_out_of_fuel" };
            string[] tags = { "[!]", "[!]", "[>]", "[$]", "[!]" };
            PhoneFormat.EventTone[] tones =
            {
                PhoneFormat.EventTone.Alert, PhoneFormat.EventTone.Bad, PhoneFormat.EventTone.Neutral,
                PhoneFormat.EventTone.Neutral, PhoneFormat.EventTone.Alert
            };
            string[] copies =
            {
                "Tribute stalled \u2014 the deadline moved, at a price.",
                "Tribute defaulted \u2014 enforcement is at the door.",
                "Engine running \u2014 you hit the road.",
                "Tank filled.",
                "Out of fuel \u2014 the tank is dry."
            };
            Check.Equal(types.Length, WaveG2Table.Length, "Wave G2 table / expected arrays aligned");
            for (int i = 0; i < types.Length; i++)
            {
                Check.Equal(types[i], WaveG2Table[i].type, "Wave G2 table order");
                Check.Equal(tags[i], PhoneFormat.EventTag(types[i]), types[i] + " tag");
                Check.Equal(tones[i], PhoneFormat.EventToneOf(types[i]), types[i] + " tone");
                Check.Equal(copies[i], PhoneFormat.EventCopy(types[i]), types[i] + " fallback copy");
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording (TributeRules.Stall / TributeRules.Default, GameManager.TryDrive / TryRefuel / out-of-fuel)
            WorldEvent stalled = new WorldEvent(150, "ashford", WorldEventTypes.TributeStalled, OwnerIds.Player, "ashford",
                "Tribute stalled: Respect -5, Heat +10 in ashford; default deadline tick 190.");
            string stalledLine = PhoneFormat.EventLine(stalled, cfg);
            Check.True(stalledLine.StartsWith("[" + HudFormat.DayClock(150, cfg) + "] [!] Tribute stalled: Respect -5, Heat +10 in ashford; default d"),
                "tribute_stalled row keeps the tag + Core summary prefix: " + stalledLine);
            Check.True(BodyOf(stalledLine).Length <= 64 && BodyOf(stalledLine).EndsWith("\u2026", StringComparison.Ordinal),
                "long tribute_stalled summary clipped to 64 with ellipsis: " + stalledLine);
            WorldEvent defaulted = new WorldEvent(190, "ashford", WorldEventTypes.TributeDefaulted, OwnerIds.Player, "ashford",
                "Tribute defaulted: enforcement \u2014 strike 1 of 2, Heat +25 in ashford.");
            string defaultedLine = PhoneFormat.EventLine(defaulted, cfg);
            Check.True(defaultedLine.StartsWith("[" + HudFormat.DayClock(190, cfg) + "] [!] Tribute defaulted: enforcement \u2014 strike 1 of 2, Heat"),
                "tribute_defaulted row keeps the tag + Core summary prefix: " + defaultedLine);
            Check.True(BodyOf(defaultedLine).Length <= 64 && BodyOf(defaultedLine).EndsWith("\u2026", StringComparison.Ordinal),
                "long tribute_defaulted summary clipped to 64 with ellipsis: " + defaultedLine);
            WorldEvent refuel = new WorldEvent(150, "ashford", WorldEventTypes.VehicleRefueled, OwnerIds.Player, "",
                "Refuelled Sedan: +40 fuel ($32 clean; tank 40/50).");
            string refuelLine = PhoneFormat.EventLine(refuel, cfg);
            Check.Equal("[" + HudFormat.DayClock(150, cfg) + "] [$] Refuelled Sedan: +40 fuel ($32 clean; tank 40/50).", refuelLine, "vehicle_refueled row");
            WorldEvent dry = new WorldEvent(150, "ashford", WorldEventTypes.VehicleOutOfFuel, OwnerIds.Player, "",
                "Sedan is out of fuel \u2014 needs 12 fuel for the drive to Red Mesa (tank 0).");
            string dryLine = PhoneFormat.EventLine(dry, cfg);
            Check.True(dryLine.StartsWith("[" + HudFormat.DayClock(150, cfg) + "] [!] Sedan is out of fuel \u2014 needs 12 fuel"), "vehicle_out_of_fuel row keeps the tag: " + dryLine);
            WorldEvent drove = new WorldEvent(152, "redmesa", WorldEventTypes.VehicleDriven, OwnerIds.Player, "",
                "Drove Sedan to Red Mesa in 4 ticks (12 fuel; 28 left).");
            string droveLine = PhoneFormat.EventLine(drove, cfg);
            Check.True(droveLine.StartsWith("[" + HudFormat.DayClock(152, cfg) + "] [>] Drove Sedan to Red Mesa in 4 ticks"), "vehicle_driven row keeps the tag: " + droveLine);

            // long real-shaped summaries are clipped to 64 with the tag kept
            WorldEvent longRefuel = new WorldEvent(150, "ashford", WorldEventTypes.VehicleRefueled, OwnerIds.Player, "",
                "Refuelled Sedan: +40 fuel ($32 clean; tank 40/50; a very long trailing diagnostic note that will not fit).");
            string longLine = PhoneFormat.EventLine(longRefuel, cfg);
            Check.True(BodyOf(longLine).StartsWith("[$] Refuelled Sedan: "), "long vehicle_refueled keeps the tag: " + longLine);
            Check.True(BodyOf(longLine).Length <= 64 && BodyOf(longLine).EndsWith("\u2026", StringComparison.Ordinal), "long vehicle_refueled clipped to 64 with ellipsis: " + longLine);

            // real Core: stall + default on a live game log the two events with Core summaries -> tagged rows
            GameManager gm = NewGame();
            gm.State.tickIndex = 150;
            CoreResult stallResult = gm.TryStallTribute();
            Check.True(stallResult.success, "real Core TryStallTribute at tick 150: " + stallResult.error);
            WorldEvent stallEvt = null;
            for (int i = gm.State.log.Count - 1; i >= 0; i--)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.TributeStalled) { stallEvt = gm.State.log[i]; break; }
            }
            Check.True(stallEvt != null, "real Core logged tribute_stalled");
            string stallRow = PhoneFormat.EventLine(stallEvt, gm.Config);
            Check.True(BodyOf(stallRow).StartsWith("[!] Tribute stalled: Respect -5, Heat +10 in ashford;"), "real tribute_stalled row: " + stallRow);
            Check.True(BodyOf(stallRow).Length <= 64, "real tribute_stalled row body <= 64");
            CoreResult defaultResult = gm.TryDefaultTribute();
            Check.True(defaultResult.success, "real Core TryDefaultTribute during the stalled week: " + defaultResult.error);
            WorldEvent defaultEvt = null;
            for (int i = gm.State.log.Count - 1; i >= 0; i--)
            {
                if (gm.State.log[i] != null && gm.State.log[i].type == WorldEventTypes.TributeDefaulted) { defaultEvt = gm.State.log[i]; break; }
            }
            Check.True(defaultEvt != null, "real Core logged tribute_defaulted");
            string defaultRow = PhoneFormat.EventLine(defaultEvt, gm.Config);
            Check.True(BodyOf(defaultRow).StartsWith("[!] Tribute defaulted: enforcement \u2014 strike 1 of 2,"), "real tribute_defaulted row: " + defaultRow);
            Check.True(BodyOf(defaultRow).Length <= 64, "real tribute_defaulted row body <= 64");
            List<string> feed = DigestFormat.BuildFeed(gm.State.log, gm.Config, 8);
            Check.True(feed.Contains(defaultRow), "digest feed carries the real tribute_defaulted row");
        }

        private static void PhoneEvents_WaveP3_CharterContacts_TaggedRows_Copy()
        {
            BalanceConfig cfg = PhoneCfg();
            // Wave P3: Charter & Evidence Board (charter_fragment_found, proof_found, head_secured) +
            // Contacts & Web Dossier (contact_met, contact_flipped). Tags follow hud-spec §22: [+] gain,
            // [>] neutral; contact_flipped (a contact joins your side) is a gain [+] and contact_met is
            // a neutral move [>].
            string[] types = { "charter_fragment_found", "proof_found", "head_secured", "contact_met", "contact_flipped" };
            string[] tags = { "[+]", "[+]", "[+]", "[>]", "[+]" };
            PhoneFormat.EventTone[] tones =
            {
                PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Good, PhoneFormat.EventTone.Good,
                PhoneFormat.EventTone.Neutral, PhoneFormat.EventTone.Good
            };
            string[] copies =
            {
                "Charter strip found \u2014 the board grows by one.",
                "Counter-con proof found \u2014 the case is armed.",
                "A head stands for the Reading \u2014 witness secured.",
                "A new contact steps onto the board.",
                "A contact flipped to your side of the table."
            };
            Check.Equal(types.Length, WaveP3Table.Length, "Wave P3 table / expected arrays aligned");
            for (int i = 0; i < types.Length; i++)
            {
                Check.Equal(types[i], WaveP3Table[i].type, "Wave P3 table order");
                Check.Equal(tags[i], PhoneFormat.EventTag(types[i]), types[i] + " tag");
                Check.Equal(tones[i], PhoneFormat.EventToneOf(types[i]), types[i] + " tone");
                Check.Equal(copies[i], PhoneFormat.EventCopy(types[i]), types[i] + " fallback copy");
                Check.True(PhoneFormat.EventCopy(types[i]).Length <= 60, types[i] + " copy <= 60 chars (" + PhoneFormat.EventCopy(types[i]).Length + ")");
                string fallback = PhoneFormat.EventLine(new WorldEvent(9, "ashford", types[i], "", "", ""), cfg);
                Check.Equal("[Day 1 \u00B7 09:00] " + tags[i] + " " + copies[i], fallback, types[i] + " fallback line");
                Check.False(fallback.Contains(types[i]), types[i] + " fallback never leaks the raw type id");
                Check.True(BodyOf(fallback).Length <= 64, types[i] + " fallback body <= 64 (" + BodyOf(fallback).Length + ")");
            }

            // real Core summary wording (ReturnTrackRules.Refresh / ContactRules.Refresh)
            WorldEvent strip = new WorldEvent(24, "ashford", WorldEventTypes.CharterFragmentFound, OwnerIds.Player, "",
                "Charter strip found \u2014 Ashford \u2014 the first still.");
            string stripLine = PhoneFormat.EventLine(strip, cfg);
            Check.Equal("[" + HudFormat.DayClock(24, cfg) + "] [+] Charter strip found \u2014 Ashford \u2014 the first still.", stripLine, "charter_fragment_found row");
            WorldEvent proof = new WorldEvent(30, "ashford", WorldEventTypes.ProofFound, OwnerIds.Player, "",
                "Proof found \u2014 Box 118 \u2014 cage slips signed R.M..");
            string proofLine = PhoneFormat.EventLine(proof, cfg);
            Check.Equal("[" + HudFormat.DayClock(30, cfg) + "] [+] Proof found \u2014 Box 118 \u2014 cage slips signed R.M..", proofLine, "proof_found row");
            WorldEvent head = new WorldEvent(40, "ashford", WorldEventTypes.HeadSecured, OwnerIds.Player, "",
                "Head secured \u2014 Siobhan O'Kane the Mother of the Corridor stands for the reading.");
            string headLine = PhoneFormat.EventLine(head, cfg);
            Check.True(headLine.StartsWith("[" + HudFormat.DayClock(40, cfg) + "] [+] Head secured \u2014 Siobhan O'Kane"), "head_secured row keeps the tag: " + headLine);
            Check.True(BodyOf(headLine).Length <= 64 && BodyOf(headLine).EndsWith("\u2026", StringComparison.Ordinal), "long head_secured summary clipped to 64: " + headLine);
            WorldEvent met = new WorldEvent(50, "ashford", WorldEventTypes.ContactMet, OwnerIds.Player, "",
                "Contact made \u2014 Della Mae.");
            string metLine = PhoneFormat.EventLine(met, cfg);
            Check.Equal("[" + HudFormat.DayClock(50, cfg) + "] [>] Contact made \u2014 Della Mae.", metLine, "contact_met row");
            WorldEvent flipped = new WorldEvent(60, "ashford", WorldEventTypes.ContactFlipped, OwnerIds.Player, "",
                "Contact flipped \u2014 Della Mae.");
            string flippedLine = PhoneFormat.EventLine(flipped, cfg);
            Check.Equal("[" + HudFormat.DayClock(60, cfg) + "] [+] Contact flipped \u2014 Della Mae.", flippedLine, "contact_flipped row");
            List<string> feed = DigestFormat.BuildFeed(new List<WorldEvent> { strip, proof, head, met, flipped }, cfg, 8);
            Check.Equal(5, feed.Count, "digest feed carries all five Wave P3 rows");
            Check.Equal(flippedLine, feed[0], "digest feed newest first");
        }
    }
}
