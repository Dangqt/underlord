using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Underlord.UI
{
    /// <summary>Filter tabs of the Contacts &amp; Web Dossier (All · Mains · Bonds · Crew · Rivals).</summary>
    public enum ContactFilter
    {
        All = 0,
        Mains = 1,
        Bonds = 2,
        Crew = 3,
        Rivals = 4
    }

    /// <summary>Colour band of a contact status word (Muted / Green / Amber / Red).</summary>
    public enum ContactStatusTone
    {
        Muted = 0,
        Green = 1,
        Amber = 2,
        Red = 3
    }

    /// <summary>Logical actions of the dossier (ContactsDossierFormat.KeyAction maps key names to these).</summary>
    public enum ContactsDossierKey
    {
        None = 0,
        Up = 1,
        Down = 2,
        PrevFilter = 3,
        NextFilter = 4,
        Close = 5
    }

    /// <summary>Plain contact input (built from Core ContactState + the catalog city name by ContactsDossierUI).</summary>
    public sealed class ContactInput
    {
        public string contactId = "";
        public string npcId = "";
        public string name = "";
        /// <summary>Core ContactKinds: main / bond / lieutenant / nemesis.</summary>
        public string kind = "";
        /// <summary>"okane" | "beaumont" | "halloran" | "" (none).</summary>
        public string familyTag = "";
        public string cityId = "";
        /// <summary>Catalog display name of the city (falls back to cityId).</summary>
        public string cityName = "";
        /// <summary>Core ContactStatuses: unknown / met / friendly / guarded / bought / flipped.</summary>
        public string status = "";
        public int debt;
        public int favor;
        /// <summary>Bond memory 0..3 (bonds only; ① Recognition / ② The Favour / ③ The Truth).</summary>
        public int bondMemory;
        public long lastTick;
    }

    /// <summary>One visible list row of the dossier window.</summary>
    public sealed class ContactRowView
    {
        /// <summary>Absolute index in the filtered list (not the window position).</summary>
        public int index;
        public string npcId = "";
        public string name = "";
        public string kind = "";
        public string kindGlyph = "?";
        /// <summary>IconSprites id suggestion for the kind ("crew" / "heart" / "handler" / "grudge"); "" when unknown.</summary>
        public string kindIconId = "";
        public string kindWord = "";
        /// <summary>Display family tag ("O'Kane" / "Beaumont" / "Halloran" / "—").</summary>
        public string familyTag = "\u2014";
        public string cityName = "";
        public string status = "";
        /// <summary>Status word always shown in text (Unknown / Met / Friendly / Guarded / Bought / Flipped).</summary>
        public string statusWord = "Unknown";
        public ContactStatusTone tone = ContactStatusTone.Muted;
        /// <summary>"+3 favour" or "" (zero).</summary>
        public string favorText = "";
        /// <summary>"debt 2" or "" (zero).</summary>
        public string debtText = "";
        /// <summary>"+3 favour · debt 2" — only non-zero parts, "" when both zero.</summary>
        public string extras = "";
        /// <summary>"①②○" for bonds (filled / unfilled pips), "" for other kinds.</summary>
        public string pips = "";
        public bool bond;
        public bool selected;
        /// <summary>One-line row summary: "Della Mae · O'Kane · Red Mesa · Friendly" (parts joined, blanks dropped).</summary>
        public string line = "";
    }

    /// <summary>Right-hand detail pane of the selected contact.</summary>
    public sealed class ContactDetailView
    {
        public string npcId = "";
        public string name = "";
        public string kindWord = "";
        public string familyTag = "\u2014";
        public string cityName = "";
        /// <summary>"Bond · O'Kane · Red Mesa".</summary>
        public string kindLine = "";
        public string status = "";
        public string statusWord = "Unknown";
        public ContactStatusTone tone = ContactStatusTone.Muted;
        /// <summary>"Flipped — your side of the table." etc.</summary>
        public string statusLine = "";
        /// <summary>"Favour +3" or "" (zero).</summary>
        public string favorLine = "";
        /// <summary>"Debt 2" or "" (zero).</summary>
        public string debtLine = "";
        /// <summary>"Favour +3 · Debt 2" (only non-zero parts; "" when both zero).</summary>
        public string linksLine = "";
        /// <summary>"Bond memory 2 / 3 — The Favour (bought in)" for bonds; "" for other kinds.</summary>
        public string bondMemoryLine = "";
        /// <summary>"①②○" for bonds; "" for other kinds.</summary>
        public string pips = "";
        /// <summary>"Last seen: day 3" / "Last seen: —" (tick 0).</summary>
        public string lastSeenLine = "";
        public bool bond;
    }

    /// <summary>Aggregate view-model of the dossier (ContactsDossierFormat.BuildView).</summary>
    public sealed class ContactsDossierView
    {
        public string title = ContactsDossierFormat.Title;
        /// <summary>"68 contacts · 5 friendly · 2 bought · 1 guarded · 0 flipped".</summary>
        public string subtitle = "";
        public ContactFilter filter = ContactFilter.All;
        public string filterLabel = "All";
        public int filterIndex;
        /// <summary>Five tab labels with counts: "All (68)", "Mains (20)", "Bonds (16)", "Crew (26)", "Rivals (6)".</summary>
        public List<string> tabs = new List<string>();
        public List<int> tabCounts = new List<int>();
        public int total;
        public int filteredTotal;
        /// <summary>Visible window rows (up to pageSize), each with its absolute filtered index.</summary>
        public List<ContactRowView> rows = new List<ContactRowView>();
        public int windowStart;
        /// <summary>Exclusive end index of the window in the filtered list.</summary>
        public int windowEnd;
        /// <summary>Selected absolute index in the filtered list (0 when empty).</summary>
        public int selectedIndex;
        /// <summary>Detail pane of the selected contact (null when the filtered list is empty).</summary>
        public ContactDetailView detail;
        /// <summary>"No contacts in this filter." / "No contacts yet." / "".</summary>
        public string emptyLine = "";
        public string hint = ContactsDossierFormat.Hint;
    }

    /// <summary>
    /// Pure, engine-free copy + view-model builders for the Phase 3 Contacts &amp; Web Dossier
    /// (PM T-53): the compact in-game view of the contact graph (68 contacts on the seeded catalog:
    /// 20 mains + 16 bonds + 26 crew + 6 rivals — the narrative "64-NPC" count is reported honestly
    /// as whatever Core exposes). No UnityEngine and no Core types: ContactsDossierUI maps
    /// gm.Contacts + catalog city names in and handles keys/clicks.
    ///
    /// Copy: title CONTACTS &amp; THE WEB; subtitle "68 contacts · 5 friendly · 2 bought · 1 guarded ·
    /// 0 flipped"; tabs All / Mains / Bonds / Crew / Rivals (+ counts); status words Unknown / Met /
    /// Friendly / Guarded / Bought / Flipped (word always shown, colour tone beside it); family tags
    /// O'Kane / Beaumont / Halloran / —; favour/debt only when non-zero ("+3 favour · debt 2");
    /// bond memory pips ①②③ (filled ①..③, unfilled ○) for bonds; detail lines with status meaning
    /// ("Flipped — your side of the table."), "Bond memory 2 / 3 — The Favour (bought in)",
    /// "Last seen: day N"; hint "[W/S] contact · [Q/E] filter · [Esc] close".
    ///
    /// Rows / detail lines are clipped to RowMaxChars (64); null-safe everywhere.
    /// </summary>
    public static class ContactsDossierFormat
    {
        // ------------------------------------------------------------------ copy / limits

        public const int RowMaxChars = 64;
        public const int FeedbackMaxChars = 64;
        public const int HintMaxChars = 64;
        public const int PageSize = 12;
        public const int FilterCount = 5;
        public const int MaxBondMemory = 3;

        public const string Title = "CONTACTS & THE WEB";
        public const string PanelName = "DOSSIER_Panel";
        public const string Hint = "[W/S] contact \u00B7 [Q/E] filter \u00B7 [Esc] close";
        public const string Dot = " \u00B7 ";
        public const string Separator = " \u2014 ";
        public const string EmptyLine = "\u2014";
        public const string EmptyFilterLine = "No contacts in this filter.";
        public const string EmptyListLine = "No contacts yet.";
        public const string NoRunActive = "No run active.";
        public const string KindMain = "main";
        public const string KindBond = "bond";
        public const string KindLieutenant = "lieutenant";
        public const string KindNemesis = "nemesis";
        public const string StatusUnknown = "unknown";
        public const string StatusMet = "met";
        public const string StatusFriendly = "friendly";
        public const string StatusGuarded = "guarded";
        public const string StatusBought = "bought";
        public const string StatusFlipped = "flipped";

        private const string PipFull = "\u2460\u2461\u2462";
        private const string PipEmpty = "\u25CB";
        private const string DotFill = "\u2022";

        // ------------------------------------------------------------------ words / tones

        /// <summary>Filter tab label: All / Mains / Bonds / Crew / Rivals.</summary>
        public static string FilterLabel(ContactFilter filter)
        {
            switch (filter)
            {
                case ContactFilter.Mains: return "Mains";
                case ContactFilter.Bonds: return "Bonds";
                case ContactFilter.Crew: return "Crew";
                case ContactFilter.Rivals: return "Rivals";
                default: return "All";
            }
        }

        /// <summary>Tab label with its count: "All (68)".</summary>
        public static string TabLabel(ContactFilter filter, int count)
        {
            int c = count < 0 ? 0 : count;
            return FilterLabel(filter) + " (" + c.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>Filter index 0..4 (clamped) — the UI maps it to the filter enum.</summary>
        public static ContactFilter FilterAt(int index)
        {
            if (index <= 0) return ContactFilter.All;
            if (index >= FilterCount - 1) return ContactFilter.Rivals;
            return (ContactFilter)index;
        }

        /// <summary>0-based index of a filter (0..4).</summary>
        public static int FilterIndex(ContactFilter filter)
        {
            int i = (int)filter;
            if (i < 0) return 0;
            if (i >= FilterCount) return FilterCount - 1;
            return i;
        }

        /// <summary>Filter for a contact kind ("main" -> Mains, "bond" -> Bonds, "lieutenant" -> Crew, "nemesis" -> Rivals); default All.</summary>
        public static ContactFilter FilterForKind(string kind)
        {
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case KindMain: return ContactFilter.Mains;
                case KindBond: return ContactFilter.Bonds;
                case KindLieutenant: return ContactFilter.Crew;
                case KindNemesis: return ContactFilter.Rivals;
                default: return ContactFilter.All;
            }
        }

        /// <summary>Core kind of a filter tab ("" for All).</summary>
        public static string KindOfFilter(ContactFilter filter)
        {
            switch (filter)
            {
                case ContactFilter.Mains: return KindMain;
                case ContactFilter.Bonds: return KindBond;
                case ContactFilter.Crew: return KindLieutenant;
                case ContactFilter.Rivals: return KindNemesis;
                default: return "";
            }
        }

        /// <summary>Cycles a filter by delta (wraps over the 5 tabs).</summary>
        public static ContactFilter NextFilter(ContactFilter filter, int delta)
        {
            int i = FilterIndex(filter);
            int next = (i + delta) % FilterCount;
            if (next < 0) next += FilterCount;
            return FilterAt(next);
        }

        /// <summary>Status word always shown in text: Unknown / Met / Friendly / Guarded / Bought / Flipped.</summary>
        public static string StatusWord(string status)
        {
            switch ((status ?? "").Trim().ToLowerInvariant())
            {
                case StatusMet: return "Met";
                case StatusFriendly: return "Friendly";
                case StatusGuarded: return "Guarded";
                case StatusBought: return "Bought";
                case StatusFlipped: return "Flipped";
                default: return "Unknown";
            }
        }

        /// <summary>Colour tone of a status: Unknown/Met muted, Friendly green, Guarded/Bought amber, Flipped red.</summary>
        public static ContactStatusTone StatusTone(string status)
        {
            switch ((status ?? "").Trim().ToLowerInvariant())
            {
                case StatusFriendly: return ContactStatusTone.Green;
                case StatusGuarded:
                case StatusBought: return ContactStatusTone.Amber;
                case StatusFlipped: return ContactStatusTone.Red;
                default: return ContactStatusTone.Muted;
            }
        }

        /// <summary>What a status means, in words: "Flipped — your side of the table." etc.</summary>
        public static string StatusMeaning(string status)
        {
            switch ((status ?? "").Trim().ToLowerInvariant())
            {
                case StatusMet: return "Met \u2014 a face you know.";
                case StatusFriendly: return "Friendly \u2014 an ally on your side.";
                case StatusGuarded: return "Guarded \u2014 watching you closely.";
                case StatusBought: return "Bought \u2014 on your payroll.";
                case StatusFlipped: return "Flipped \u2014 your side of the table.";
                default: return "Unknown \u2014 not met yet.";
            }
        }

        /// <summary>Kind word: main -> Main, bond -> Bond, lieutenant -> Crew, nemesis -> Rival.</summary>
        public static string KindWord(string kind)
        {
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case KindMain: return "Main";
                case KindBond: return "Bond";
                case KindLieutenant: return "Crew";
                case KindNemesis: return "Rival";
                default: return "Contact";
            }
        }

        /// <summary>Single-letter kind glyph for the row badge: M / B / C / R (unknown -> ?).</summary>
        public static string KindGlyph(string kind)
        {
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case KindMain: return "M";
                case KindBond: return "B";
                case KindLieutenant: return "C";
                case KindNemesis: return "R";
                default: return "?";
            }
        }

        /// <summary>IconSprites id suggestion for a kind: main -> crew, bond -> heart, lieutenant -> handler, nemesis -> grudge ("" unknown).</summary>
        public static string KindIconId(string kind)
        {
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case KindMain: return "crew";
                case KindBond: return "heart";
                case KindLieutenant: return "handler";
                case KindNemesis: return "grudge";
                default: return "";
            }
        }

        /// <summary>Display family tag: okane -> O'Kane, beaumont -> Beaumont, halloran -> Halloran, "" -> "—"; unknown passes through.</summary>
        public static string FamilyTag(string familyTag)
        {
            string id = (familyTag ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case "okane": return "O'Kane";
                case "beaumont": return "Beaumont";
                case "halloran": return "Halloran";
                case "": return EmptyLine;
                default: return (familyTag ?? "").Trim();
            }
        }

        /// <summary>Bond memory pips for a bond (filled ①..③ up to memory, then ○): memory 2 -> "①②○"; "" for non-bonds.</summary>
        public static string BondPips(int bondMemory, bool bond)
        {
            if (!bond) return "";
            int m = bondMemory < 0 ? 0 : (bondMemory > MaxBondMemory ? MaxBondMemory : bondMemory);
            StringBuilder sb = new StringBuilder(MaxBondMemory);
            for (int i = 0; i < MaxBondMemory; i++) sb.Append(i < m ? PipFull[i] : PipEmpty[0]);
            return sb.ToString();
        }

        /// <summary>Bond memory detail line: "Bond memory 2 / 3 — The Favour (bought in)"; "" for non-bonds.</summary>
        public static string BondMemoryLine(int bondMemory, bool bond)
        {
            if (!bond) return "";
            int m = bondMemory < 0 ? 0 : (bondMemory > MaxBondMemory ? MaxBondMemory : bondMemory);
            string stage;
            switch (m)
            {
                case 1: stage = "\u2460 Recognition"; break;
                case 2: stage = "\u2461 The Favour (bought in)"; break;
                case 3: stage = "\u2462 The Truth"; break;
                default: stage = "not yet"; break;
            }
            return Clip("Bond memory " + m.ToString(CultureInfo.InvariantCulture) + " / " + MaxBondMemory.ToString(CultureInfo.InvariantCulture)
                + Separator + stage, RowMaxChars);
        }

        /// <summary>Row extras: only non-zero parts joined — "+3 favour · debt 2"; "" when both zero.</summary>
        public static string Extras(int favor, int debt)
        {
            string f = favor > 0 ? "+" + favor.ToString(CultureInfo.InvariantCulture) + " favour" : "";
            string d = debt > 0 ? "debt " + debt.ToString(CultureInfo.InvariantCulture) : "";
            if (f.Length > 0 && d.Length > 0) return Clip(f + Dot + d, RowMaxChars);
            return f.Length > 0 ? f : d;
        }

        /// <summary>Detail favour line: "Favour +3" ("" when zero / negative).</summary>
        public static string FavourLine(int favor)
        {
            return favor > 0 ? "Favour +" + favor.ToString(CultureInfo.InvariantCulture) : "";
        }

        /// <summary>Detail debt line: "Debt 2" ("" when zero / negative).</summary>
        public static string DebtLine(int debt)
        {
            return debt > 0 ? "Debt " + debt.ToString(CultureInfo.InvariantCulture) : "";
        }

        /// <summary>Detail links line: "Favour +3 · Debt 2" (only non-zero parts; "" when both zero).</summary>
        public static string LinksLine(int favor, int debt)
        {
            string f = FavourLine(favor);
            string d = DebtLine(debt);
            if (f.Length > 0 && d.Length > 0) return Clip(f + Dot + d, RowMaxChars);
            return f.Length > 0 ? f : d;
        }

        /// <summary>"Last seen: day N" from a tick (1 tick = 1 hour, ticksPerDay hours/day; tick 0 / negative -> "Last seen: —").</summary>
        public static string LastSeenLine(long lastTick, int ticksPerDay)
        {
            if (lastTick <= 0) return "Last seen: " + EmptyLine;
            int tpd = ticksPerDay > 0 ? ticksPerDay : 24;
            long day = 1 + lastTick / tpd;
            return "Last seen: day " + day.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Window counter: "Contacts 1–12 of 68" (1-based inclusive range of the visible window; "" when empty).</summary>
        public static string WindowLine(int windowStart, int windowEnd, int filteredTotal)
        {
            if (filteredTotal <= 0 || windowEnd <= windowStart) return "";
            int first = windowStart + 1;
            if (first < 1) first = 1;
            int last = windowEnd > filteredTotal ? filteredTotal : windowEnd;
            return "Contacts " + first.ToString(CultureInfo.InvariantCulture) + "\u2013" + last.ToString(CultureInfo.InvariantCulture)
                + " of " + filteredTotal.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Subtitle: "68 contacts · 5 friendly · 2 bought · 1 guarded · 0 flipped" (clipped to 64).</summary>
        public static string Subtitle(int total, int friendly, int guarded, int bought, int flipped)
        {
            int t = total < 0 ? 0 : total;
            return Clip(t.ToString(CultureInfo.InvariantCulture) + " contacts"
                + Dot + NonNeg(friendly).ToString(CultureInfo.InvariantCulture) + " friendly"
                + Dot + NonNeg(bought).ToString(CultureInfo.InvariantCulture) + " bought"
                + Dot + NonNeg(guarded).ToString(CultureInfo.InvariantCulture) + " guarded"
                + Dot + NonNeg(flipped).ToString(CultureInfo.InvariantCulture) + " flipped", RowMaxChars);
        }

        /// <summary>How many contacts of the list carry a status word (core status id).</summary>
        public static int CountStatus(IList<ContactInput> contacts, string status)
        {
            if (contacts == null) return 0;
            string key = (status ?? "").Trim().ToLowerInvariant();
            int n = 0;
            for (int i = 0; i < contacts.Count; i++)
            {
                ContactInput c = contacts[i];
                if (c != null && (c.status ?? "").Trim().ToLowerInvariant() == key) n++;
            }
            return n;
        }

        /// <summary>How many contacts match a filter tab.</summary>
        public static int CountForFilter(IList<ContactInput> contacts, ContactFilter filter)
        {
            if (contacts == null) return 0;
            if (filter == ContactFilter.All)
            {
                int n = 0;
                for (int i = 0; i < contacts.Count; i++) if (contacts[i] != null) n++;
                return n;
            }
            string kind = KindOfFilter(filter);
            int count = 0;
            for (int i = 0; i < contacts.Count; i++)
            {
                ContactInput c = contacts[i];
                if (c != null && (c.kind ?? "").Trim().ToLowerInvariant() == kind) count++;
            }
            return count;
        }

        /// <summary>Contacts matching a filter tab, in input order; null list -> empty list.</summary>
        public static List<ContactInput> ApplyFilter(IList<ContactInput> contacts, ContactFilter filter)
        {
            List<ContactInput> list = new List<ContactInput>();
            if (contacts == null) return list;
            if (filter == ContactFilter.All)
            {
                for (int i = 0; i < contacts.Count; i++) if (contacts[i] != null) list.Add(contacts[i]);
                return list;
            }
            string kind = KindOfFilter(filter);
            for (int i = 0; i < contacts.Count; i++)
            {
                ContactInput c = contacts[i];
                if (c != null && (c.kind ?? "").Trim().ToLowerInvariant() == kind) list.Add(c);
            }
            return list;
        }

        /// <summary>Paged list window start: the page containing selectedIndex, clamped so a short last page still fills the window.</summary>
        public static int WindowStart(int selectedIndex, int count, int pageSize)
        {
            int size = pageSize > 0 ? pageSize : PageSize;
            if (count <= 0) return 0;
            int sel = selectedIndex < 0 ? 0 : (selectedIndex >= count ? count - 1 : selectedIndex);
            int start = (sel / size) * size;
            int maxStart = count - size;
            if (maxStart < 0) maxStart = 0;
            if (start > maxStart) start = maxStart;
            return start;
        }

        /// <summary>Wraps a selection index by delta over count entries (-1 when count &lt;= 0).</summary>
        public static int WrapSelection(int current, int count, int delta)
        {
            if (count <= 0) return -1;
            if (current < 0 || current >= count) current = 0;
            int next = (current + delta) % count;
            if (next < 0) next += count;
            return next;
        }

        // ------------------------------------------------------------------ builders

        private static string Name(ContactInput c)
        {
            string n = (c.name ?? "").Trim();
            if (n.Length > 0) return n;
            string npc = (c.npcId ?? "").Trim();
            return npc.Length > 0 ? npc : (c.contactId ?? "").Trim();
        }

        private static string City(ContactInput c)
        {
            string city = (c.cityName ?? "").Trim();
            if (city.Length > 0) return city;
            return (c.cityId ?? "").Trim();
        }

        /// <summary>Builds one row view-model (with its absolute index in the filtered list).</summary>
        public static ContactRowView BuildRow(ContactInput c, int index, bool selected)
        {
            ContactRowView row = new ContactRowView();
            row.index = index;
            row.selected = selected;
            if (c == null)
            {
                row.name = "";
                row.statusWord = "Unknown";
                row.tone = ContactStatusTone.Muted;
                return row;
            }
            row.npcId = string.IsNullOrEmpty(c.npcId) ? (c.contactId ?? "") : c.npcId;
            row.name = Name(c);
            row.kind = (c.kind ?? "").Trim().ToLowerInvariant();
            row.kindGlyph = KindGlyph(row.kind);
            row.kindIconId = KindIconId(row.kind);
            row.kindWord = KindWord(row.kind);
            row.bond = row.kind == KindBond;
            row.familyTag = FamilyTag(c.familyTag);
            row.cityName = City(c);
            row.status = (c.status ?? "").Trim().ToLowerInvariant();
            row.statusWord = StatusWord(row.status);
            row.tone = StatusTone(row.status);
            row.favorText = c.favor > 0 ? "+" + c.favor.ToString(CultureInfo.InvariantCulture) + " favour" : "";
            row.debtText = c.debt > 0 ? "debt " + c.debt.ToString(CultureInfo.InvariantCulture) : "";
            row.extras = Extras(c.favor, c.debt);
            row.pips = BondPips(c.bondMemory, row.bond);
            StringBuilder sb = new StringBuilder();
            AppendPart(sb, row.name);
            if (row.familyTag != EmptyLine) AppendPart(sb, row.familyTag);
            if (row.cityName.Length > 0) AppendPart(sb, row.cityName);
            AppendPart(sb, row.statusWord);
            row.line = Clip(sb.ToString(), RowMaxChars);
            return row;
        }

        private static void AppendPart(StringBuilder sb, string part)
        {
            if (string.IsNullOrEmpty(part)) return;
            if (sb.Length > 0) sb.Append(Dot);
            sb.Append(part);
        }

        /// <summary>Builds the detail pane for one contact ("Bond · O'Kane · Red Mesa", meaning, favour/debt, bond memory, last seen).</summary>
        public static ContactDetailView BuildDetail(ContactInput c, int ticksPerDay)
        {
            if (c == null) return null;
            ContactDetailView d = new ContactDetailView();
            d.npcId = string.IsNullOrEmpty(c.npcId) ? (c.contactId ?? "") : c.npcId;
            d.name = Name(c);
            string kind = (c.kind ?? "").Trim().ToLowerInvariant();
            d.kindWord = KindWord(kind);
            d.bond = kind == KindBond;
            d.familyTag = FamilyTag(c.familyTag);
            d.cityName = City(c);
            StringBuilder kindLine = new StringBuilder(d.kindWord);
            if (d.familyTag != EmptyLine) kindLine.Append(Dot).Append(d.familyTag);
            if (d.cityName.Length > 0) kindLine.Append(Dot).Append(d.cityName);
            d.kindLine = Clip(kindLine.ToString(), RowMaxChars);
            d.status = (c.status ?? "").Trim().ToLowerInvariant();
            d.statusWord = StatusWord(d.status);
            d.tone = StatusTone(d.status);
            d.statusLine = Clip(d.statusWord + Separator + StatusMeaningTail(d.status), RowMaxChars);
            d.favorLine = FavourLine(c.favor);
            d.debtLine = DebtLine(c.debt);
            d.linksLine = LinksLine(c.favor, c.debt);
            d.pips = BondPips(c.bondMemory, d.bond);
            d.bondMemoryLine = BondMemoryLine(c.bondMemory, d.bond);
            d.lastSeenLine = Clip(LastSeenLine(c.lastTick, ticksPerDay), RowMaxChars);
            return d;
        }

        // StatusMeaning already starts with the status word ("Flipped — your side of the table.");
        private static string StatusMeaningTail(string status)
        {
            string line = StatusMeaning(status);
            string word = StatusWord(status);
            if (line.StartsWith(word + Separator, StringComparison.Ordinal)) return line.Substring(word.Length + Separator.Length);
            return line;
        }

        /// <summary>
        /// Builds the whole dossier view-model: the full subtitle counts, the five tab labels with
        /// counts, the filtered window (selected clamped, page following the selection) and the
        /// detail pane. Null / empty inputs give the empty state ("No contacts yet.").
        /// </summary>
        public static ContactsDossierView BuildView(IList<ContactInput> contacts, ContactFilter filter, int selectedIndex, int ticksPerDay, int pageSize = PageSize)
        {
            ContactsDossierView view = new ContactsDossierView();
            int total = 0;
            int friendly = 0;
            int guarded = 0;
            int bought = 0;
            int flipped = 0;
            if (contacts != null)
            {
                for (int i = 0; i < contacts.Count; i++)
                {
                    ContactInput c = contacts[i];
                    if (c == null) continue;
                    total++;
                    string st = (c.status ?? "").Trim().ToLowerInvariant();
                    if (st == StatusFriendly) friendly++;
                    else if (st == StatusGuarded) guarded++;
                    else if (st == StatusBought) bought++;
                    else if (st == StatusFlipped) flipped++;
                }
            }
            int fIndex = FilterIndex(filter);
            view.filter = FilterAt(fIndex);
            view.filterIndex = fIndex;
            view.filterLabel = FilterLabel(view.filter);
            view.total = total;
            for (int i = 0; i < FilterCount; i++)
            {
                ContactFilter f = FilterAt(i);
                int count = CountForFilter(contacts, f);
                view.tabs.Add(TabLabel(f, count));
                view.tabCounts.Add(count);
            }
            view.subtitle = Subtitle(total, friendly, guarded, bought, flipped);

            List<ContactInput> filtered = ApplyFilter(contacts, view.filter);
            view.filteredTotal = filtered.Count;
            int size = pageSize > 0 ? pageSize : PageSize;
            if (filtered.Count == 0)
            {
                view.selectedIndex = 0;
                view.windowStart = 0;
                view.windowEnd = 0;
                view.detail = null;
                view.emptyLine = total == 0 ? EmptyListLine : EmptyFilterLine;
                view.hint = Hint;
                return view;
            }
            int sel = selectedIndex < 0 ? 0 : (selectedIndex >= filtered.Count ? filtered.Count - 1 : selectedIndex);
            view.selectedIndex = sel;
            int start = WindowStart(sel, filtered.Count, size);
            int end = start + size;
            if (end > filtered.Count) end = filtered.Count;
            view.windowStart = start;
            view.windowEnd = end;
            for (int i = start; i < end; i++)
            {
                view.rows.Add(BuildRow(filtered[i], i, i == sel));
            }
            view.detail = BuildDetail(filtered[sel], ticksPerDay);
            view.emptyLine = "";
            view.hint = Hint;
            return view;
        }

        // ------------------------------------------------------------------ keys

        /// <summary>
        /// Maps a key name (KeyCode.ToString()) to a dossier action: W/Up = Up, S/Down = Down,
        /// Q/LeftArrow = PrevFilter, E/RightArrow/Tab = NextFilter, Escape = Close; else None.
        /// </summary>
        public static ContactsDossierKey KeyAction(string keyName, bool shift)
        {
            switch ((keyName ?? "").Trim().ToLowerInvariant())
            {
                case "w":
                case "up":
                case "uparrow":
                    return ContactsDossierKey.Up;
                case "s":
                case "down":
                case "downarrow":
                    return ContactsDossierKey.Down;
                case "q":
                case "left":
                case "leftarrow":
                    return ContactsDossierKey.PrevFilter;
                case "e":
                case "right":
                case "rightarrow":
                case "tab":
                    return ContactsDossierKey.NextFilter;
                case "escape":
                case "esc":
                    return ContactsDossierKey.Close;
                default:
                    return ContactsDossierKey.None;
            }
        }

        // ------------------------------------------------------------------ helpers

        private static int NonNeg(int v) { return v < 0 ? 0 : v; }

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
