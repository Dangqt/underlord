using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>One confiscated contraband stack shown on the Busted screen (pure view-model).</summary>
    public sealed class BustedItem
    {
        public string ProductId = "";
        public string ProductName = "";
        /// <summary>PackageTiers value: "loose" | "baggie" | "jar" | "brick".</summary>
        public string PackTier = PackageTiers.Loose;
        /// <summary>Pack units taken (a jar counts 1 pack = 5 units).</summary>
        public int PackUnits;
        /// <summary>Bottle units taken (PackUnits × Packages.UnitsPerPack(tier)).</summary>
        public int Units;
        /// <summary>True when the stack came from a trunk container (not the hotbar).</summary>
        public bool FromTrunk;
    }

    /// <summary>
    /// Pre-bust snapshot of the player's contraband + law numbers (taken by BustedDirector while
    /// the player is NOT under arrest): what the hotbar and trunks held, dirty cash, city Heat and
    /// suspicion just before the frisk / arrest. Capture() never mutates the state.
    /// </summary>
    public sealed class BustedBefore
    {
        public long Tick = -1;
        public int DirtyCash = -1;
        public int CityHeat = -1;
        public int Suspicion = -1;
        public List<BustedItem> Contraband = new List<BustedItem>();

        public int TotalPackUnits
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Contraband.Count; i++) if (Contraband[i] != null) n += Contraband[i].PackUnits;
                return n;
            }
        }

        public int TotalUnits
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Contraband.Count; i++) if (Contraband[i] != null) n += Contraband[i].Units;
                return n;
            }
        }

        /// <summary>
        /// Snapshot of the real state right now: every hotbar bottle stack + every trunk container
        /// stack (same scope as InvestigationRules.ScanContraband), dirty cash, current-city Heat,
        /// investigationHeat (suspicion) and the tick. Null game / state / player -> an empty
        /// snapshot (Tick -1, numbers -1). Read-only.
        /// </summary>
        public static BustedBefore Capture(GameManager gm)
        {
            BustedBefore before = new BustedBefore();
            if (gm == null || gm.State == null || gm.State.player == null) return before;
            WorldState state = gm.State;
            PlayerProgress p = state.player;
            before.Tick = state.tickIndex;
            before.DirtyCash = p.dirtyCash;
            before.Suspicion = p.investigationHeat;
            CityState city = state.FindCity(p.currentCityId);
            before.CityHeat = city != null ? city.heat : -1;

            if (p.bottles != null)
            {
                for (int i = 0; i < p.bottles.Count; i++)
                {
                    BottleStock s = p.bottles[i];
                    if (s == null || s.count <= 0) continue;
                    string tier = PackageRules.BottleTier(s);
                    before.Contraband.Add(MakeItem(gm.Catalog, s.productId, tier, s.count, false));
                }
            }
            if (p.containers != null)
            {
                for (int c = 0; c < p.containers.Count; c++)
                {
                    ContainerState container = p.containers[c];
                    if (container == null || container.kind != ContainerKinds.Trunk) continue;
                    if (!string.IsNullOrEmpty(container.ownerId) && container.ownerId != OwnerIds.Player) continue;
                    if (container.stacks == null) continue;
                    for (int i = 0; i < container.stacks.Count; i++)
                    {
                        ItemStack s = container.stacks[i];
                        if (s == null || s.count <= 0) continue;
                        string id = !string.IsNullOrEmpty(s.productId) ? s.productId : s.itemId;
                        before.Contraband.Add(MakeItem(gm.Catalog, id, ItemStacks.TierOf(s), s.count, true));
                    }
                }
            }
            return before;
        }

        private static BustedItem MakeItem(WorldCatalog catalog, string id, string tier, int packUnits, bool fromTrunk)
        {
            BustedItem item = new BustedItem();
            item.ProductId = id ?? "";
            item.ProductName = BustedScreenFormat.NameOf(catalog, item.ProductId);
            item.PackTier = BustedScreenFormat.NormaliseTier(tier);
            item.PackUnits = packUnits;
            item.Units = packUnits * Packages.UnitsPerPack(item.PackTier);
            item.FromTrunk = fromTrunk;
            return item;
        }
    }

    /// <summary>
    /// Everything the Busted / Arrested screen shows (pure view-model). Built from the real Core:
    /// PlayerProgress / CityState / the FriskResult of GameManager.ResolveFrisk (or a null result
    /// for an arrest booked by InvestigationRules.Tick) + a BustedBefore snapshot.
    ///
    /// Core reality (flagged in the notebook for Sal):
    ///   - a "caught" frisk confiscates friskConfiscateFraction of every hotbar + trunk stack
    ///     (default 1 = all), fines friskFinePercent of DIRTY cash capped at friskFineCap (dirty,
    ///     not clean), books friskJailTicks ticks and resets SUSPICION (investigationHeat) to
    ///     arrestSuspicionReset — it does NOT lower the city's Heat;
    ///   - FriskResult carries only totals (confiscatedHotbar/TrunkPackUnits / Units), no per-item
    ///     list, so the per-item lines come from the BustedBefore snapshot when the whole stash was
    ///     seized (full confiscation) and fall back to a totals line otherwise;
    ///   - jail is time-based (tick &lt; jailUntilTick): there is no release / wake API and no
    ///     "released" event — the Released variant here is a view-model the UI supports (amber
    ///     RELEASED kicker, "Released — 07:00", Wake at Motel) for whoever can announce it;
    ///   - there is no HP / health system in Core (HP-zero path not applicable).
    /// </summary>
    public sealed class BustedInfo
    {
        /// <summary>True = released / woke up variant (amber RELEASED kicker, "Wake at Motel"); false = arrested (red BUSTED, "Wake at Precinct").</summary>
        public bool Released;
        /// <summary>FriskResult.outcome ("caught" / "passed" / "resisted_wanted") or "released" for the wake variant.</summary>
        public string Outcome = "caught";
        public string CityId = "";
        public string CityName = "";
        /// <summary>Game tick of the arrest (GameManager.State.player.lastFriskTick when set). Hour = TickAtBust / TicksPerHour % HoursPerDay.</summary>
        public long TickAtBust;
        /// <summary>Hour of day at the bust; -1 = derive from TickAtBust.</summary>
        public int HourAtBust = -1;
        /// <summary>Hour of day for the Released variant ("Released — 07:00"); -1 = derive from HourAtBust + sentence, else 07:00.</summary>
        public int WakeHour = -1;
        public int HoursPerDay = 24;
        public int TicksPerHour = 1;
        /// <summary>Jail sentence in ticks (1 tick = TicksPerHour in-game hours; BalanceConfig.ticksPerHour = 1 -> 8 ticks = 8 h).</summary>
        public int JailTicks;
        /// <summary>Tick the jail sentence ends (PlayerProgress.jailUntilTick; 0 when none).</summary>
        public long JailUntilTick;
        /// <summary>Fine in dirty dollars (Core fines dirty cash: fine = min(friskFineCap, floor(dirtyCash × friskFinePercent / 100))).</summary>
        public int Fine;
        public int DirtyBefore = -1, DirtyAfter = -1;
        /// <summary>City Heat before / after the bust (-1 = unknown). Core does not change city Heat on arrest -> equal values.</summary>
        public int HeatBefore = -1, HeatAfter = -1;
        /// <summary>Investigation suspicion (investigationHeat) before / after (-1 = unknown). Core resets it to arrestSuspicionReset on arrest.</summary>
        public int SuspicionBefore = -1, SuspicionAfter = -1;
        public int ConfiscatedHotbarPackUnits, ConfiscatedHotbarUnits, ConfiscatedTrunkPackUnits, ConfiscatedTrunkUnits;
        /// <summary>Per-stack confiscated contraband (only when the whole stash was seized and the before-snapshot was available).</summary>
        public List<BustedItem> Items = new List<BustedItem>();

        public int ConfiscatedPackUnits { get { return ConfiscatedHotbarPackUnits + ConfiscatedTrunkPackUnits; } }
        public int ConfiscatedUnits { get { return ConfiscatedHotbarUnits + ConfiscatedTrunkUnits; } }
        /// <summary>In-game hours of the jail sentence: JailTicks / max(1, TicksPerHour) (0 when no jail).</summary>
        public int HoursSkipped { get { return JailTicks > 0 ? JailTicks / (TicksPerHour > 0 ? TicksPerHour : 1) : 0; } }
        /// <summary>Hour-of-day of the bust (HourAtBust if set, else derived from TickAtBust; 0 when unknown).</summary>
        public int StartHour
        {
            get
            {
                int hpd = HoursPerDay > 0 ? HoursPerDay : 24;
                int h = HourAtBust >= 0 ? HourAtBust : (int)((TickAtBust / (TicksPerHour > 0 ? TicksPerHour : 1)) % hpd);
                h %= hpd;
                return h < 0 ? 0 : h;
            }
        }
        /// <summary>Hour-of-day when the sentence ends: WakeHour if set, else (StartHour + HoursSkipped) % HoursPerDay.</summary>
        public int EndHour
        {
            get
            {
                int hpd = HoursPerDay > 0 ? HoursPerDay : 24;
                if (WakeHour >= 0) return ((WakeHour % hpd) + hpd) % hpd;
                int h = (StartHour + HoursSkipped) % hpd;
                return h < 0 ? 0 : h;
            }
        }
    }

    /// <summary>
    /// Pure, engine-free formatter for the Phase 2 Busted / Arrested screen (BustedUI). No
    /// UnityEngine types; Core numbers in, display strings out; every line is at most
    /// MaxLineLength (64) characters. Null-safe throughout.
    ///
    /// Copy (BustedInfo -> strings):
    ///   Kicker      "BUSTED" (red) / "RELEASED" (amber)
    ///   Title       "Arrested — Heat 62 → 18"  when the city Heat moved, else "Arrested — Ashford" (city)
    ///               "Released — 07:00"         for the Released variant
    ///   Place       "Ashford Precinct · 22:00" / "Motel Room 14 · Ashford · 07:00"
    ///   Confiscated "Confiscated: 6 × House Elixir (Baggie)" per seized stack, else
    ///               "Confiscated: 9 units (hotbar 9 · trunk 0)" (totals only), else "Confiscated: none"
    ///   Fine        "Fine: −$240 dirty" (Core fines dirty cash), "Fine: $0"
    ///   Heat        "Heat reset: 62 → 18" when city Heat moved, "Heat: 62 — unchanged" when it did not
    ///               (Core's arrest does not reset city Heat), omitted when unknown
    ///   Suspicion   "Suspicion: 62 → 10 (reset)" (Core resets investigationHeat on arrest), omitted when unknown
    ///   Time        "Time skipped: 22:00 → 06:00 (8 h)" from JailTicks × BalanceConfig.ticksPerHour
    ///               (1 tick = 1 in-game hour) and the bust hour; "Time skipped: none" without jail
    ///   Wake        "Wake at Precinct" (arrested) / "Wake at Motel" (released)
    ///   State       "Case closed — stay clean for a while."
    ///   Hint        "[Enter] Wake Up" · button "Wake Up"
    /// </summary>
    public static class BustedScreenFormat
    {
        public const int MaxLineLength = 64;

        public const string KickerBusted = "BUSTED";
        public const string KickerReleased = "RELEASED";
        public const string WakeAtPrecinct = "Wake at Precinct";
        public const string WakeAtMotel = "Wake at Motel";
        public const string WakeButtonLabel = "Wake Up";
        public const string Hint = "[Enter] Wake Up";
        public const string StateCopy = "Case closed \u2014 stay clean for a while.";
        public const string NoConfiscation = "Confiscated: none";
        public const string NoTimeSkipped = "Time skipped: none";
        public const string NoFine = "Fine: $0";
        public const string PrecinctSuffix = " Precinct";
        public const string MotelRoom = "Motel Room 14";
        /// <summary>Director / UI feedback when there is nothing to show (no GameManager / no state).</summary>
        public const string FeedbackNoGame = "no active game";
        /// <summary>Director feedback when the bust snapshot could not be built.</summary>
        public const string FeedbackNoSnapshot = "no bust to show";
        /// <summary>Feedback line after the Wake Up button closed the panel (state copy, shown as the closed feedback).</summary>
        public const string FeedbackClosed = "Case closed.";

        public const string Dot = " \u00B7 ";
        public const string Dash = " \u2014 ";
        public const string Arrow = " \u2192 ";
        private const string ArrowGlyph = "\u2192";
        public const string Minus = "\u2212";
        public const string Times = "\u00D7";
        private const string Ellipsis = "\u2026";

        // ------------------------------------------------------------------ primitives

        /// <summary>Clamps a line to MaxLineLength characters (cuts to 63, trims trailing space, adds "…").</summary>
        public static string Clamp(string line)
        {
            if (line == null) return "";
            if (line.Length <= MaxLineLength) return line;
            return line.Substring(0, MaxLineLength - 1).TrimEnd() + Ellipsis;
        }

        /// <summary>Whole dollars with thousands separators: "1,240".</summary>
        public static string Number(int value)
        {
            long v = value;
            long abs = v < 0 ? -v : v;
            return abs.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>24-hour clock: "22:00" (hour clamped 0..23).</summary>
        public static string HourText(int hour)
        {
            int h = hour < 0 ? 0 : (hour > 23 ? 23 : hour);
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        /// <summary>Duration copy: 8 -> "8 h", 24 -> "1 day", 32 -> "1 day, 8 h", 50 -> "2 days, 2 h", 0 -> "".</summary>
        public static string DurationText(int hours)
        {
            if (hours <= 0) return "";
            int days = hours / 24;
            int rest = hours % 24;
            if (days <= 0) return rest.ToString(CultureInfo.InvariantCulture) + " h";
            string d = days.ToString(CultureInfo.InvariantCulture) + (days == 1 ? " day" : " days");
            if (rest == 0) return d;
            return d + ", " + rest.ToString(CultureInfo.InvariantCulture) + " h";
        }

        /// <summary>Package tier label: "Loose" | "Baggie" | "Jar" | "Brick" (unknown -> "Loose").</summary>
        public static string TierLabel(string packageTier)
        {
            string tier = NormaliseTier(packageTier);
            if (tier == PackageTiers.Baggie) return "Baggie";
            if (tier == PackageTiers.Jar) return "Jar";
            if (tier == PackageTiers.Brick) return "Brick";
            return "Loose";
        }

        /// <summary>Normalised package tier (null / empty / unknown -> "loose").</summary>
        public static string NormaliseTier(string packageTier)
        {
            if (string.IsNullOrEmpty(packageTier) || !PackageTiers.IsKnown(packageTier)) return PackageTiers.Loose;
            return packageTier;
        }

        /// <summary>Display name for a product / ingredient id: catalog product displayName, else ingredient displayName, else Title(id).</summary>
        public static string NameOf(WorldCatalog catalog, string id)
        {
            if (string.IsNullOrEmpty(id)) return "?";
            if (catalog != null)
            {
                ProductData p = catalog.FindProduct(id);
                if (p != null && !string.IsNullOrEmpty(p.displayName)) return p.displayName;
                IngredientData ing = catalog.FindIngredient(id);
                if (ing != null && !string.IsNullOrEmpty(ing.displayName)) return ing.displayName;
            }
            return Title(id);
        }

        /// <summary>Fallback title of an id: "elixir" -> "Elixir", "house_elixir" -> "House elixir".</summary>
        public static string Title(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            StringBuilder sb = new StringBuilder(id.Length);
            bool pendingSpace = false;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '_' || c == '-' || c == ' ' || c == '\t' || c == '\r' || c == '\n')
                {
                    if (sb.Length > 0) pendingSpace = true;
                    continue;
                }
                if (pendingSpace) { sb.Append(' '); pendingSpace = false; }
                sb.Append(c);
            }
            if (sb.Length == 0) return "";
            string s = sb.ToString();
            if (char.IsLower(s[0])) s = char.ToUpperInvariant(s[0]) + s.Substring(1);
            return s;
        }

        // ------------------------------------------------------------------ lines

        /// <summary>"BUSTED" or "RELEASED".</summary>
        public static string Kicker(BustedInfo info)
        {
            return info != null && info.Released ? KickerReleased : KickerBusted;
        }

        /// <summary>
        /// "Arrested — Heat 62 → 18" when both city Heat values are known and differ; else
        /// "Arrested — &lt;City&gt;" (or "Arrested" without a city). Released variant: "Released — 07:00".
        /// </summary>
        public static string TitleLine(BustedInfo info)
        {
            if (info == null) return "";
            if (info.Released) return Clamp("Released" + Dash + HourText(info.EndHour));
            if (info.HeatBefore >= 0 && info.HeatAfter >= 0 && info.HeatBefore != info.HeatAfter)
            {
                return Clamp("Arrested" + Dash + "Heat " + info.HeatBefore.ToString(CultureInfo.InvariantCulture) + " " + ArrowGlyph + " "
                    + info.HeatAfter.ToString(CultureInfo.InvariantCulture));
            }
            string city = (info.CityName ?? "").Trim();
            return city.Length > 0 ? Clamp("Arrested" + Dash + city) : "Arrested";
        }

        /// <summary>"Ashford Precinct · 22:00" (arrested) / "Motel Room 14 · Ashford · 07:00" (released); "" when nothing is known.</summary>
        public static string PlaceLine(BustedInfo info)
        {
            if (info == null) return "";
            string city = (info.CityName ?? "").Trim();
            if (info.Released)
            {
                string s = MotelRoom;
                if (city.Length > 0) s += Dot + city;
                s += Dot + HourText(info.EndHour);
                return Clamp(s);
            }
            string place = city.Length > 0 ? city + PrecinctSuffix : "Precinct";
            return Clamp(place + Dot + HourText(info.StartHour));
        }

        /// <summary>
        /// The confiscated contraband lines. With a seized-stack list: one line per stack
        /// ("Confiscated: 6 × House Elixir (Baggie)"). Without it but with units seized: one totals
        /// line ("Confiscated: 9 units (hotbar 9 · trunk 0)"). Nothing seized: "Confiscated: none".
        /// </summary>
        public static List<string> ConfiscationLines(BustedInfo info)
        {
            List<string> lines = new List<string>();
            if (info == null) return lines;
            if (info.Items != null && info.Items.Count > 0)
            {
                for (int i = 0; i < info.Items.Count; i++)
                {
                    BustedItem item = info.Items[i];
                    if (item == null || item.PackUnits <= 0) continue;
                    string name = string.IsNullOrEmpty(item.ProductName) ? Title(item.ProductId) : item.ProductName;
                    if (name.Length == 0) name = "?";
                    lines.Add(Clamp("Confiscated: " + item.PackUnits.ToString(CultureInfo.InvariantCulture) + " " + Times + " " + name
                        + " (" + TierLabel(item.PackTier) + ")"));
                }
            }
            if (lines.Count == 0)
            {
                int units = info.ConfiscatedUnits;
                if (units <= 0)
                {
                    lines.Add(NoConfiscation);
                }
                else
                {
                    lines.Add(Clamp("Confiscated: " + units.ToString(CultureInfo.InvariantCulture) + " units (hotbar "
                        + info.ConfiscatedHotbarUnits.ToString(CultureInfo.InvariantCulture) + Dot + "trunk "
                        + info.ConfiscatedTrunkUnits.ToString(CultureInfo.InvariantCulture) + ")"));
                }
            }
            return lines;
        }

        /// <summary>"Fine: −$240 dirty" (Core fines dirty cash) or "Fine: $0".</summary>
        public static string FineLine(BustedInfo info)
        {
            if (info == null || info.Fine <= 0) return NoFine;
            return "Fine: " + Minus + "$" + Number(info.Fine) + " dirty";
        }

        /// <summary>"Heat reset: 62 → 18" when the city Heat moved; "Heat: 62 — unchanged" when it did not (Core's arrest path); "" when unknown.</summary>
        public static string HeatLine(BustedInfo info)
        {
            if (info == null || info.HeatBefore < 0 || info.HeatAfter < 0) return "";
            if (info.HeatBefore != info.HeatAfter)
            {
                return Clamp("Heat reset: " + info.HeatBefore.ToString(CultureInfo.InvariantCulture) + Arrow + info.HeatAfter.ToString(CultureInfo.InvariantCulture));
            }
            return "Heat: " + info.HeatAfter.ToString(CultureInfo.InvariantCulture) + Dash + "unchanged";
        }

        /// <summary>"Suspicion: 62 → 10 (reset)" when it changed, "Suspicion: 10" when equal, "" when unknown.</summary>
        public static string SuspicionLine(BustedInfo info)
        {
            if (info == null || info.SuspicionBefore < 0 || info.SuspicionAfter < 0) return "";
            if (info.SuspicionBefore != info.SuspicionAfter)
            {
                return Clamp("Suspicion: " + info.SuspicionBefore.ToString(CultureInfo.InvariantCulture) + Arrow
                    + info.SuspicionAfter.ToString(CultureInfo.InvariantCulture) + " (reset)");
            }
            return "Suspicion: " + info.SuspicionAfter.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// "Time skipped: 22:00 → 06:00 (8 h)" from JailTicks × TicksPerHour and the bust hour
        /// (BalanceConfig.ticksPerHour = 1 → 1 tick = 1 in-game hour); "Time skipped: none" without jail.
        /// </summary>
        public static string TimeLine(BustedInfo info)
        {
            if (info == null) return NoTimeSkipped;
            int hours = info.HoursSkipped;
            if (hours <= 0) return NoTimeSkipped;
            return Clamp("Time skipped: " + HourText(info.StartHour) + Arrow + HourText(info.EndHour) + " (" + DurationText(hours) + ")");
        }

        /// <summary>"Wake at Precinct" (arrested) / "Wake at Motel" (released).</summary>
        public static string WakeLine(BustedInfo info)
        {
            return info != null && info.Released ? WakeAtMotel : WakeAtPrecinct;
        }

        /// <summary>
        /// All body lines in display order: confiscation lines, fine, heat (when known), suspicion
        /// (when known), time skipped, wake line, state copy. Each clamped to 64 characters.
        /// Null info -> empty list.
        /// </summary>
        public static List<string> Build(BustedInfo info)
        {
            List<string> lines = new List<string>();
            if (info == null) return lines;
            List<string> seized = ConfiscationLines(info);
            for (int i = 0; i < seized.Count; i++) lines.Add(seized[i]);
            lines.Add(Clamp(FineLine(info)));
            if (!info.Released)
            {
                // The Heat / suspicion lines belong to the arrest side; the Released (wake) variant
                // shows only what is still owed: confiscation, fine, time skipped, wake place, state.
                string heat = HeatLine(info);
                if (heat.Length > 0) lines.Add(Clamp(heat));
                string suspicion = SuspicionLine(info);
                if (suspicion.Length > 0) lines.Add(Clamp(suspicion));
            }
            lines.Add(Clamp(TimeLine(info)));
            lines.Add(Clamp(WakeLine(info)));
            lines.Add(Clamp(StateCopy));
            return lines;
        }

        // ------------------------------------------------------------------ snapshot builder (real Core)

        /// <summary>
        /// Builds the Busted view-model from the real Core: current state (city, tick, dirty cash,
        /// city Heat, suspicion) + the FriskResult of the arrest (null = an arrest booked by
        /// InvestigationRules.Tick: fine 0, nothing confiscated, jail = cfg.friskJailTicks) + the
        /// pre-bust snapshot. Per-stack confiscation lines are filled only when the whole snapshot
        /// stash was seized (confiscated pack units &gt;= snapshot pack units); otherwise the
        /// formatter shows the totals line. Null game / state / player -> a default info (fine 0,
        /// nothing seized, no jail). Never mutates the state.
        /// </summary>
        public static BustedInfo FromGame(GameManager gm, FriskResult result, BustedBefore before, bool released = false)
        {
            BustedInfo info = new BustedInfo();
            info.Released = released;
            info.Outcome = result != null && !string.IsNullOrEmpty(result.outcome) ? result.outcome : (released ? "released" : "caught");
            if (gm == null || gm.State == null || gm.State.player == null) return info;

            WorldState state = gm.State;
            PlayerProgress p = state.player;
            BalanceConfig cfg = gm.Config;
            info.CityId = p.currentCityId ?? "";
            info.CityName = CityName(gm.Catalog, info.CityId);
            info.HoursPerDay = cfg != null && cfg.hoursPerDay > 0 ? cfg.hoursPerDay : 24;
            info.TicksPerHour = cfg != null && cfg.ticksPerHour > 0 ? cfg.ticksPerHour : 1;

            long tick = p.lastFriskTick > 0 ? p.lastFriskTick : (before != null && before.Tick >= 0 ? before.Tick : state.tickIndex);
            info.TickAtBust = tick;
            info.HourAtBust = (int)((tick / info.TicksPerHour) % info.HoursPerDay);

            info.JailTicks = result != null ? Math.Max(0, result.jailTicks) : (cfg != null ? Math.Max(0, cfg.friskJailTicks) : 0);
            info.JailUntilTick = p.jailUntilTick;
            info.Fine = result != null ? Math.Max(0, result.fine) : 0;
            info.DirtyBefore = before != null ? before.DirtyCash : -1;
            info.DirtyAfter = p.dirtyCash;

            CityState city = state.FindCity(p.currentCityId);
            info.HeatBefore = before != null ? before.CityHeat : -1;
            info.HeatAfter = city != null ? city.heat : -1;
            info.SuspicionBefore = before != null ? before.Suspicion : -1;
            info.SuspicionAfter = result != null ? result.newInvestigationHeat : p.investigationHeat;

            List<BustedItem> seized = null;
            if (result != null)
            {
                info.ConfiscatedHotbarPackUnits = Math.Max(0, result.confiscatedHotbarPackUnits);
                info.ConfiscatedHotbarUnits = Math.Max(0, result.confiscatedHotbarUnits);
                info.ConfiscatedTrunkPackUnits = Math.Max(0, result.confiscatedTrunkPackUnits);
                info.ConfiscatedTrunkUnits = Math.Max(0, result.confiscatedTrunkUnits);
            }
            else if (before != null && before.Contraband.Count > 0)
            {
                // No FriskResult observed (an arrest booked by InvestigationRules.Tick, or a direct
                // ResolveFrisk call nobody reported): measure what the bust took by diffing the
                // pre-arrest snapshot against the state now (same keys: product + tier + hotbar/trunk).
                BustedBefore now = BustedBefore.Capture(gm);
                seized = DiffSeized(before.Contraband, now.Contraband, info);
                if (info.DirtyBefore >= 0 && now.DirtyCash >= 0 && now.DirtyCash < info.DirtyBefore)
                {
                    info.Fine = info.DirtyBefore - now.DirtyCash;
                }
            }
            if (released)
            {
                info.WakeHour = cfg != null && cfg.wakeHour >= 0 ? cfg.wakeHour : 7;
            }
            if (seized != null && seized.Count > 0)
            {
                for (int i = 0; i < seized.Count; i++) info.Items.Add(seized[i]);
            }
            else if (result != null && before != null && before.Contraband.Count > 0 && info.ConfiscatedPackUnits > 0 && info.ConfiscatedPackUnits >= before.TotalPackUnits)
            {
                for (int i = 0; i < before.Contraband.Count; i++)
                {
                    BustedItem item = before.Contraband[i];
                    if (item == null || item.PackUnits <= 0) continue;
                    info.Items.Add(item);
                }
            }
            return info;
        }

        // ------------------------------------------------------------------ snapshot diff (no FriskResult observed)

        private static string ItemKey(BustedItem item)
        {
            return (item.ProductId ?? "") + "|" + NormaliseTier(item.PackTier) + "|" + (item.FromTrunk ? "t" : "h");
        }

        /// <summary>
        /// Compares the pre-arrest stacks with the stacks held now (same key = product + tier +
        /// hotbar/trunk): returns the stacks that disappeared or shrank (the same BustedItem objects
        /// from <paramref name="before"/>, with their PackUnits/Units set to what was taken) and adds
        /// the hotbar/trunk pack-unit and unit totals to <paramref name="info"/>.
        /// </summary>
        private static List<BustedItem> DiffSeized(List<BustedItem> before, List<BustedItem> now, BustedInfo info)
        {
            List<BustedItem> taken = new List<BustedItem>();
            Dictionary<string, int> remaining = new Dictionary<string, int>(StringComparer.Ordinal);
            if (now != null)
            {
                for (int i = 0; i < now.Count; i++)
                {
                    BustedItem n = now[i];
                    if (n == null || n.PackUnits <= 0) continue;
                    string key = ItemKey(n);
                    int have;
                    remaining.TryGetValue(key, out have);
                    remaining[key] = have + n.PackUnits;
                }
            }
            if (before != null)
            {
                for (int i = 0; i < before.Count; i++)
                {
                    BustedItem b = before[i];
                    if (b == null || b.PackUnits <= 0) continue;
                    string key = ItemKey(b);
                    int left;
                    remaining.TryGetValue(key, out left);
                    int diff = b.PackUnits - left;
                    if (diff <= 0) continue;
                    int consumed = diff < left ? diff : left;
                    remaining[key] = left - consumed;
                    BustedItem seized = new BustedItem();
                    seized.ProductId = b.ProductId;
                    seized.ProductName = b.ProductName;
                    seized.PackTier = b.PackTier;
                    seized.FromTrunk = b.FromTrunk;
                    seized.PackUnits = diff;
                    seized.Units = diff * Packages.UnitsPerPack(NormaliseTier(b.PackTier));
                    taken.Add(seized);
                    if (b.FromTrunk)
                    {
                        info.ConfiscatedTrunkPackUnits += diff;
                        info.ConfiscatedTrunkUnits += seized.Units;
                    }
                    else
                    {
                        info.ConfiscatedHotbarPackUnits += diff;
                        info.ConfiscatedHotbarUnits += seized.Units;
                    }
                }
            }
            return taken;
        }

        /// <summary>City display name from the catalog (fallback: the city id).</summary>
        public static string CityName(WorldCatalog catalog, string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return "";
            CityData c = catalog != null ? catalog.FindCity(cityId) : null;
            return c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : cityId;
        }
    }
}
