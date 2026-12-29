using System;
using System.Collections.Generic;
using System.Globalization;

namespace Underlord.UI
{
    /// <summary>
    /// Pure, engine-free copy + layout helpers for the corridor map screen and its city view
    /// (map update). No UnityEngine types and no Core types: the controller (WorldMapController)
    /// reads Core (CityData / BusinessSiteData / CityState / GameManager) and passes plain values
    /// in, so every label, detail line, city-view row and corridor segment is deterministic and
    /// testable in EditMode and in the offline verifiers.
    ///
    /// Node tone: Current = the player's city (amber marker), Unlocked = unlocked or captured
    /// (cream marker), Locked = still gated by unlockLevel (muted marker). Selection is always
    /// written in text too (leading "&gt; " on the label), never colour-only.
    ///
    /// "T&lt;tier&gt;" on a node is the city's unlock level (CityData has no separate tier field;
    /// unlockLevel is the only tier-like number in Core city data).
    /// </summary>
    public static class MapScreenFormat
    {
        // ------------------------------------------------------------------ copy

        /// <summary>Screen title of the corridor map.</summary>
        public const string Title = "HEARTLAND CORRIDOR";
        /// <summary>Detail-panel state word for the player's current city.</summary>
        public const string CurrentLabel = "You are here";
        /// <summary>Detail-panel state word for an unlocked (or captured) city.</summary>
        public const string UnlockedLabel = "Unlocked";
        /// <summary>Locked state prefix: "Locked — unlocks at level N".</summary>
        public const string LockedPrefix = "Locked — unlocks at level ";
        /// <summary>Corridor-map hint (selection, travel, city view, back).</summary>
        public const string MapHint = "[A/D] select · [Enter] travel · [C] city · [Esc] back";
        /// <summary>City-view hint (scroll rows, back to the corridor, back/close).</summary>
        public const string CityHint = "[W/S] scroll · [C] map · [Esc] back";
        /// <summary>Action label shown in the detail panel when Enter will travel.</summary>
        public const string TravelAction = "[Enter] Travel";
        /// <summary>Shown while the optional CityTravelService has a scene load in flight.</summary>
        public const string TravelingLine = "Travelling…";
        /// <summary>Refusal line while the player is serving a jail sentence.</summary>
        public const string JailedLine = "Jailed — cannot travel";
        /// <summary>Empty-cell placeholder for a district / district-less site row.</summary>
        public const string NoneMark = "—";
        /// <summary>District section header when the city has no districts on record.</summary>
        public const string NoDistrictsLine = "No districts on record.";
        /// <summary>Site section line when the city has no catalog sites.</summary>
        public const string NoSitesLine = "No sites on record.";
        /// <summary>Status word for a player-owned site in the city view.</summary>
        public const string SiteOwned = "Owned";
        /// <summary>Status word for a site nobody owns (for sale).</summary>
        public const string SiteForSale = "For sale";
        /// <summary>Status word for a site owned by somebody else.</summary>
        public const string SiteOther = "Other";
        /// <summary>Prefix of the city identity trait row in the detail panel / city page.</summary>
        public const string TraitPrefix = "Character: ";
        /// <summary>Trait row when the city has no trait on record (empty trait name and line).</summary>
        public const string NoTraitLine = "No trait recorded.";

        /// <summary>Detail-panel button label on the corridor map: opens the city view ([C]).</summary>
        public const string CityViewButtonLabel = "[C] City View";
        /// <summary>Detail-panel button label while the city view is showing: returns to the corridor map ([C]).</summary>
        public const string MapViewButtonLabel = "[C] Map";
        /// <summary>Detail-panel button label that closes the map ([Esc]).</summary>
        public const string CloseButtonLabel = "[Esc] Close";

        /// <summary>Compact corridor node card width in pixels (WorldMapController.NodeWidth matches).</summary>
        public const float CompactNodeWidth = 220f;
        /// <summary>Compact corridor node card height in pixels (WorldMapController.NodeHeight matches).</summary>
        public const float CompactNodeHeight = 56f;
        /// <summary>Minimum clear gap kept between two node cards by LayoutNodes (pixels).</summary>
        public const float NodeLayoutGap = 8f;
        /// <summary>Upper bound on pairwise relaxation passes in LayoutNodes (deterministic, bounded).</summary>
        public const int NodeLayoutIterations = 256;
        /// <summary>Ring-search step (pixels) of the LayoutNodes repair pass.</summary>
        public const float NodeLayoutRepairStep = 4f;
        /// <summary>Character budget per detail-panel line (WorldMapController.SetDetailText runs every line through TruncateLines with this).</summary>
        public const int DetailLineMaxChars = 72;

        private const float LayoutEps = 0.001f;
        private const char EllipsisChar = '\u2026';

        private const string Sep = " · ";

        private static string Clean(string text)
        {
            return text == null ? "" : text.Trim();
        }

        private static string I(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ node labels

        /// <summary>Tone of a city node: Current (player's city), Unlocked (or captured) or Locked.</summary>
        public static MapNodeTone NodeToneOf(bool isCurrent, bool unlocked)
        {
            if (isCurrent) return MapNodeTone.Current;
            return unlocked ? MapNodeTone.Unlocked : MapNodeTone.Locked;
        }

        /// <summary>"T1" (tier clamped to at least 1).</summary>
        public static string TierTag(int tier)
        {
            return "T" + I(tier < 1 ? 1 : tier);
        }

        /// <summary>"1/5" (owned clamped to 0..total; total &lt; 0 counts as 0).</summary>
        public static string SiteCountTag(int ownedSites, int totalSites)
        {
            int total = totalSites < 0 ? 0 : totalSites;
            int owned = ownedSites < 0 ? 0 : (ownedSites > total ? total : ownedSites);
            return I(owned) + "/" + I(total);
        }

        /// <summary>
        /// Node label: "&gt; Ashford · T1 · 1/5" when selected, "Ashford · T1 · 1/5" otherwise
        /// (name · tier · owned/total sites). "" when the name is empty.
        /// </summary>
        public static string NodeLabel(string displayName, int tier, int ownedSites, int totalSites, bool selected)
        {
            string name = Clean(displayName);
            if (name.Length == 0) return "";
            return (selected ? "> " : "") + name + Sep + TierTag(tier) + Sep + SiteCountTag(ownedSites, totalSites);
        }

        /// <summary>"Locked — unlocks at level N" (N clamped to at least 1).</summary>
        public static string LockLine(int unlockLevel)
        {
            return LockedPrefix + I(unlockLevel < 1 ? 1 : unlockLevel);
        }

        /// <summary>State word in the detail panel: "You are here" / "Unlocked" / "Locked — unlocks at level N".</summary>
        public static string StateLabel(bool isCurrent, bool unlocked, int unlockLevel)
        {
            if (isCurrent) return CurrentLabel;
            return unlocked ? UnlockedLabel : LockLine(unlockLevel);
        }

        // ------------------------------------------------------------------ detail panel

        /// <summary>
        /// City identity trait row (Core CityTraitRules.LineFor / traitName passed in as plain
        /// strings so this file stays Core-free):
        ///   "Character: Boomtown — sale prices +15% · heat +15%"
        ///   "Character: Home Turf"          (name, no modifiers line)
        ///   "Character: Boomtown — ..."     (line only)
        ///   "No trait recorded."            (both empty)
        /// The name is never repeated when the trait line already starts with it (LineFor does:
        /// "Boomtown — sale prices +15% · heat +15%").
        /// </summary>
        public static string TraitLine(string traitName, string traitLine)
        {
            string name = Clean(traitName);
            string line = Clean(traitLine);
            if (name.Length == 0 && line.Length == 0) return NoTraitLine;
            if (line.Length == 0) return TraitPrefix + name;
            if (name.Length == 0 || line.StartsWith(name, StringComparison.Ordinal)) return TraitPrefix + line;
            return TraitPrefix + name + " — " + line;
        }

        /// <summary>"Ashford · T1".</summary>
        public static string DetailTitle(string displayName, int tier)
        {
            string name = Clean(displayName);
            return name + Sep + TierTag(tier);
        }

        /// <summary>"Sites: 1/5 owned".</summary>
        public static string SitesLine(int ownedSites, int totalSites)
        {
            return "Sites: " + SiteCountTag(ownedSites, totalSites) + " owned";
        }

        /// <summary>"Wanted" / "Wanted: dead or alive" / "" (not wanted).</summary>
        public static string WantedLabel(bool wanted, bool deadOrAlive)
        {
            if (deadOrAlive) return "Wanted: dead or alive";
            return wanted ? "Wanted" : "";
        }

        /// <summary>"Heat 20 · Wanted" (wanted label dropped when empty; heat clamped to at least 0).</summary>
        public static string HeatLine(int heat, string wantedLabel)
        {
            string line = "Heat " + I(heat < 0 ? 0 : heat);
            string wanted = Clean(wantedLabel);
            if (wanted.Length > 0) line += Sep + wanted;
            return line;
        }

        /// <summary>"Districts: Downtown · The Strip" ("Districts: —" when empty).</summary>
        public static string DistrictsLine(IList<string> districtNames)
        {
            List<string> names = CleanList(districtNames);
            if (names.Count == 0) return "Districts: " + NoneMark;
            return "Districts: " + string.Join(Sep, names.ToArray());
        }

        /// <summary>
        /// "[Enter] Travel" when Enter will travel right now; "Travelling…" while a travel is in
        /// flight; "" for the current city, a locked city or a jailed player (the state line or
        /// refusal line says why).
        /// </summary>
        public static string TravelActionLine(bool canTravel, bool isCurrent, bool jailed, bool traveling)
        {
            if (traveling) return TravelingLine;
            if (isCurrent || !canTravel || jailed) return "";
            return TravelAction;
        }

        /// <summary>
        /// Muted refusal line under the detail lines: the last Core error when there is one (e.g.
        /// the lock line after Enter on a locked city), else "Jailed — cannot travel" while the
        /// player is jailed, else "". A locked city's gate is already written once by the state
        /// line (StateLabel), so this never repeats the lock line on its own.
        /// </summary>
        public static string RefusalLine(bool isCurrent, bool jailed, string errorLine)
        {
            string error = Clean(errorLine);
            if (error.Length > 0) return error;
            if (isCurrent) return "";
            if (jailed) return JailedLine;
            return "";
        }

        /// <summary>
        /// Joins the non-empty detail-panel lines with "\n", in the given order: title, state,
        /// sites, heat, districts, action, refusal (no trait row — kept for existing callers).
        /// </summary>
        public static string DetailText(string titleLine, string stateLine, string sitesLine, string heatLine, string districtsLine, string actionLine, string refusalLine)
        {
            return DetailText(titleLine, stateLine, sitesLine, heatLine, districtsLine, "", actionLine, refusalLine);
        }

        /// <summary>
        /// Joins the non-empty detail-panel lines with "\n" in the given order: title, state,
        /// sites, heat, trait (city identity, MapScreenFormat.TraitLine), districts, action,
        /// refusal. An empty trait line is dropped like any other empty line.
        /// </summary>
        public static string DetailText(string titleLine, string stateLine, string sitesLine, string heatLine, string traitLine, string districtsLine, string actionLine, string refusalLine)
        {
            List<string> lines = new List<string>();
            string[] parts = { titleLine, stateLine, sitesLine, heatLine, traitLine, districtsLine, actionLine, refusalLine };
            for (int i = 0; i < parts.Length; i++)
            {
                string part = Clean(parts[i]);
                if (part.Length > 0) lines.Add(part);
            }
            return string.Join("\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ corridor layout

        /// <summary>
        /// Normalised CityData.mapPosition (0..1, origin bottom-left) placed inside a map area of
        /// the given pixel size with an inset `padding` on every side, centre-origin. 0.5/0.5 maps
        /// to (0, 0); NaN counts as 0.5; out-of-range values clamp; padding is clamped to half the
        /// smaller side; a non-finite / negative area gives (0, 0).
        /// </summary>
        public static MapScreenPoint NodePosition(float mapX, float mapY, float areaWidth, float areaHeight, float padding = 48f)
        {
            float w = SanitizeSize(areaWidth);
            float h = SanitizeSize(areaHeight);
            float pad = float.IsNaN(padding) || padding < 0f ? 0f : padding;
            float maxPad = Math.Min(w, h) * 0.5f;
            if (pad > maxPad) pad = maxPad;
            float usableW = w - 2f * pad;
            float usableH = h - 2f * pad;
            MapScreenPoint p;
            p.x = (Normalize01(mapX) - 0.5f) * usableW;
            p.y = (Normalize01(mapY) - 0.5f) * usableH;
            return p;
        }

        private static float Normalize01(float value)
        {
            if (float.IsNaN(value)) return 0.5f;
            if (value <= 0f) return 0f;
            if (value >= 1f) return 1f;
            return value;
        }

        private static float SanitizeSize(float size)
        {
            if (float.IsNaN(size) || float.IsInfinity(size) || size < 0f) return 0f;
            return size;
        }

        /// <summary>
        /// Corridor segments from neighbour links: one segment per unordered pair (a neighbour
        /// listed both ways is drawn once; self-links and unknown neighbour ids are skipped).
        /// Segment keeps the two node indices, the node points, the midpoint, the length and the
        /// rotation angle in degrees (atan2(dy, dx)) for a thin line Image.
        /// </summary>
        public static List<CorridorSegment> CorridorSegments(IList<CorridorNode> nodes)
        {
            List<CorridorSegment> segments = new List<CorridorSegment>();
            if (nodes == null) return segments;
            Dictionary<string, int> index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < nodes.Count; i++)
            {
                CorridorNode n = nodes[i];
                if (n == null) continue;
                string id = Clean(n.id);
                if (id.Length == 0 || index.ContainsKey(id)) continue;
                index[id] = i;
            }
            HashSet<long> seen = new HashSet<long>();
            for (int i = 0; i < nodes.Count; i++)
            {
                CorridorNode a = nodes[i];
                if (a == null || a.neighbors == null) continue;
                string aid = Clean(a.id);
                if (aid.Length == 0) continue;
                int self;
                if (index.TryGetValue(aid, out self) && self != i) continue; // duplicate id: the first node wins
                for (int k = 0; k < a.neighbors.Length; k++)
                {
                    string bid = Clean(a.neighbors[k]);
                    if (bid.Length == 0 || bid == aid) continue;
                    int j;
                    if (!index.TryGetValue(bid, out j) || j == i) continue;
                    int lo = Math.Min(i, j);
                    int hi = Math.Max(i, j);
                    long key = (long)lo * 100000L + hi;
                    if (!seen.Add(key)) continue;
                    CorridorNode b = nodes[j];
                    CorridorSegment s;
                    s.fromIndex = lo;
                    s.toIndex = hi;
                    s.fromX = nodes[lo].x;
                    s.fromY = nodes[lo].y;
                    s.toX = nodes[hi].x;
                    s.toY = nodes[hi].y;
                    s.midX = (s.fromX + s.toX) * 0.5f;
                    s.midY = (s.fromY + s.toY) * 0.5f;
                    float dx = s.toX - s.fromX;
                    float dy = s.toY - s.fromY;
                    s.length = (float)Math.Sqrt(dx * dx + dy * dy);
                    s.angleDeg = (float)(Math.Atan2(dy, dx) * (180.0 / Math.PI));
                    segments.Add(s);
                }
            }
            return segments;
        }

        // ------------------------------------------------------------------ node layout (collision-free)

        /// <summary>
        /// Deterministic, collision-free node layout for the corridor map. Engine-free pure
        /// function: same input -> identical output, no randomness, no time.
        ///
        /// Input: raw centre-origin node points in catalog order (MapScreenFormat.NodePosition),
        /// node card size nodeW x nodeH, map area size areaW x areaH, an inset `padding` on every
        /// side, an optional clear `gap` between cards and an optional anchor index (the current
        /// city, kept in place). Returns one point per input point (same count, same order):
        ///   - every card fits inside the map area inset by `padding`: the centre is clamped to
        ///     [-(areaW/2 - pad - nodeW/2) .. +(areaW/2 - pad - nodeW/2)] (same for y; when the
        ///     card cannot fit, its centre is pinned to 0 on that axis);
        ///   - no two cards overlap: |dx| >= nodeW + gap OR |dy| >= nodeH + gap for every pair
        ///     (within LayoutEps = 0.001 px);
        ///   - relative geography is preserved: pass 1 (Gauss-Seidel over pairs in catalog order)
        ///     shifts each conflicting pair apart along its axis of minimum overlap, half each
        ///     (the anchor never moves; its partner takes the full shift), re-clamping to the
        ///     bounds, at most NodeLayoutIterations passes; pass 2 (repair, catalog order) moves
        ///     any card still overlapping to the free slot nearest its clamped raw point by a
        ///     deterministic ring search (NodeLayoutRepairStep px rings, 16 directions, tie-break
        ///     by ring then angle then squared distance to the raw point);
        ///   - the anchor (when anchorIndex is in range) stays exactly at its clamped raw point.
        /// NaN / infinite raw coordinates count as 0; non-finite or negative nodeW / nodeH /
        /// areaW / areaH / padding / gap sanitize to 0. Null raw -> empty list.
        /// </summary>
        public static List<MapScreenPoint> LayoutNodes(IList<MapScreenPoint> raw, float nodeW, float nodeH,
            float areaW, float areaH, float padding, float gap = NodeLayoutGap, int anchorIndex = -1)
        {
            List<MapScreenPoint> result = new List<MapScreenPoint>();
            if (raw == null) return result;
            int n = raw.Count;
            if (n == 0) return result;

            float w = SanitizeSize(nodeW);
            float h = SanitizeSize(nodeH);
            float aw = SanitizeSize(areaW);
            float ah = SanitizeSize(areaH);
            float pad = float.IsNaN(padding) || float.IsInfinity(padding) || padding < 0f ? 0f : padding;
            float g = float.IsNaN(gap) || float.IsInfinity(gap) || gap < 0f ? 0f : gap;
            float boundX = aw * 0.5f - pad - w * 0.5f;
            float boundY = ah * 0.5f - pad - h * 0.5f;
            if (boundX < 0f) boundX = 0f;
            if (boundY < 0f) boundY = 0f;
            if (anchorIndex < 0 || anchorIndex >= n) anchorIndex = -1;

            float[] x = new float[n];
            float[] y = new float[n];
            float[] rawX = new float[n];
            float[] rawY = new float[n];
            for (int i = 0; i < n; i++)
            {
                MapScreenPoint p = raw[i];
                float px = float.IsNaN(p.x) || float.IsInfinity(p.x) ? 0f : p.x;
                float py = float.IsNaN(p.y) || float.IsInfinity(p.y) ? 0f : p.y;
                rawX[i] = Clamp(px, -boundX, boundX);
                rawY[i] = Clamp(py, -boundY, boundY);
                x[i] = rawX[i];
                y[i] = rawY[i];
            }

            float needX = w + g;
            float needY = h + g;

            // Pass 1: bounded pairwise minimum-shift relaxation (catalog order, no randomness).
            for (int iter = 0; iter < NodeLayoutIterations; iter++)
            {
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    for (int j = i + 1; j < n; j++)
                    {
                        float ox = needX - Math.Abs(x[j] - x[i]);
                        float oy = needY - Math.Abs(y[j] - y[i]);
                        if (ox <= LayoutEps || oy <= LayoutEps) continue;
                        bool iFixed = i == anchorIndex;
                        bool jFixed = j == anchorIndex;
                        if (iFixed && jFixed) continue;
                        float shareI = iFixed ? 0f : (jFixed ? 1f : 0.5f);
                        float shareJ = jFixed ? 0f : (iFixed ? 1f : 0.5f);
                        if (ox <= oy)
                        {
                            if (PushApart(x, i, j, ox, shareI, shareJ, boundX)) moved = true;
                            else if (PushApart(y, i, j, oy, shareI, shareJ, boundY)) moved = true;
                        }
                        else
                        {
                            if (PushApart(y, i, j, oy, shareI, shareJ, boundY)) moved = true;
                            else if (PushApart(x, i, j, ox, shareI, shareJ, boundX)) moved = true;
                        }
                    }
                }
                if (!moved) break;
            }

            // Pass 2: repair — a card still overlapping moves to the nearest free slot in bounds.
            float maxRadius = 2f * (float)Math.Sqrt(boundX * boundX + boundY * boundY) + needX + needY;
            for (int k = 0; k < n; k++)
            {
                if (k == anchorIndex) continue;
                if (!Blocked(k, x[k], y[k], x, y, n, needX, needY)) continue;
                float bx = rawX[k];
                float by = rawY[k];
                bool found = false;
                float bestX = x[k];
                float bestY = y[k];
                for (float r = NodeLayoutRepairStep; r <= maxRadius + LayoutEps && !found; r += NodeLayoutRepairStep)
                {
                    float bestDist = float.MaxValue;
                    for (int d = 0; d < 16; d++)
                    {
                        double angle = d * (Math.PI / 8.0);
                        float cx = Clamp(bx + (float)Math.Cos(angle) * r, -boundX, boundX);
                        float cy = Clamp(by + (float)Math.Sin(angle) * r, -boundY, boundY);
                        if (Blocked(k, cx, cy, x, y, n, needX, needY)) continue;
                        float ddx = cx - bx;
                        float ddy = cy - by;
                        float dist = ddx * ddx + ddy * ddy;
                        if (!found || dist < bestDist - 1e-4f)
                        {
                            bestDist = dist;
                            bestX = cx;
                            bestY = cy;
                            found = true;
                        }
                    }
                }
                if (found)
                {
                    x[k] = bestX;
                    y[k] = bestY;
                }
            }

            for (int i = 0; i < n; i++)
            {
                MapScreenPoint p;
                p.x = x[i];
                p.y = y[i];
                result.Add(p);
            }
            return result;
        }

        /// <summary>True when the card at (cx, cy) overlaps any other card by more than LayoutEps.</summary>
        private static bool Blocked(int k, float cx, float cy, float[] x, float[] y, int n, float needX, float needY)
        {
            for (int i = 0; i < n; i++)
            {
                if (i == k) continue;
                if (Math.Abs(x[i] - cx) < needX - LayoutEps && Math.Abs(y[i] - cy) < needY - LayoutEps) return true;
            }
            return false;
        }

        /// <summary>Moves two cards apart along one axis by `amount` (split shareI / shareJ), clamped to +-bound.</summary>
        private static bool PushApart(float[] axis, int i, int j, float amount, float shareI, float shareJ, float bound)
        {
            float delta = axis[j] - axis[i];
            float sign = delta > 0f ? 1f : (delta < 0f ? -1f : 1f);
            float oldI = axis[i];
            float oldJ = axis[j];
            axis[i] = Clamp(oldI - sign * amount * shareI, -bound, bound);
            axis[j] = Clamp(oldJ + sign * amount * shareJ, -bound, bound);
            return axis[i] != oldI || axis[j] != oldJ;
        }

        private static float Clamp(float value, float min, float max)
        {
            if (max <= min) return 0f;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        // ------------------------------------------------------------------ truncation

        /// <summary>
        /// Shortens `text` to at most maxChars characters; the cut is marked with a trailing "…"
        /// which counts toward the budget and whitespace before it is trimmed. Null / empty text
        /// or maxChars &lt;= 0 returns ""; text already within budget is returned unchanged;
        /// maxChars == 1 returns "…". Never throws.
        /// </summary>
        public static string Truncate(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text) || maxChars <= 0) return "";
            if (text.Length <= maxChars) return text;
            if (maxChars == 1) return EllipsisChar.ToString();
            string head = text.Substring(0, maxChars - 1).TrimEnd();
            return head + EllipsisChar;
        }

        /// <summary>Applies Truncate(line, maxCharsPerLine) to each "\n"-separated line of `text`; null / empty -> "".</summary>
        public static string TruncateLines(string text, int maxCharsPerLine)
        {
            if (string.IsNullOrEmpty(text) || maxCharsPerLine <= 0) return "";
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = Truncate(lines[i], maxCharsPerLine);
            return string.Join("\n", lines);
        }

        // ------------------------------------------------------------------ city view

        /// <summary>
        /// District row: "Downtown · street · sites 1/3" (kind omitted when empty; name "—" when
        /// empty; sites owned/total, total &lt; 0 counts as 0).
        /// </summary>
        public static string DistrictLine(string districtName, string kind, int ownedSites, int totalSites)
        {
            string name = Clean(districtName);
            if (name.Length == 0) name = NoneMark;
            string k = Clean(kind);
            string line = name;
            if (k.Length > 0) line += Sep + k;
            return line + Sep + "sites " + SiteCountTag(ownedSites, totalSites);
        }

        /// <summary>Owner id of the player (Core OwnerIds.Player; passed in so this file stays Core-free).</summary>
        public const string PlayerOwnerId = "player";
        /// <summary>Owner id of a neutral / unowned site (Core OwnerIds.Neutral).</summary>
        public const string NeutralOwnerId = "neutral";

        /// <summary>
        /// Site status word: "Owned" (owner == player), "For sale $X" (owner empty or neutral;
        /// askPrice &gt; 0 adds the price via PhoneTabsFormat.Money), else "Other".
        /// </summary>
        public static string SiteStatus(string owner, int askPrice)
        {
            string o = Clean(owner);
            if (o == PlayerOwnerId) return SiteOwned;
            if (o.Length == 0 || o == NeutralOwnerId)
            {
                return askPrice > 0 ? SiteForSale + " " + PhoneTabsFormat.Money(askPrice) : SiteForSale;
            }
            return SiteOther;
        }

        /// <summary>Site row: "Dive Bar · Downtown · Owned" (district "—" when empty; "" when the business name is empty).</summary>
        public static string SiteLine(string businessName, string districtName, string status)
        {
            string name = Clean(businessName);
            if (name.Length == 0) return "";
            string district = Clean(districtName);
            if (district.Length == 0) district = NoneMark;
            string s = Clean(status);
            return s.Length == 0 ? name + Sep + district : name + Sep + district + Sep + s;
        }

        /// <summary>City-view header: "Ashford · 1/5 sites owned".</summary>
        public static string CityHeader(string cityName, int ownedSites, int totalSites)
        {
            string name = Clean(cityName);
            if (name.Length == 0) name = NoneMark;
            return name + Sep + SiteCountTag(ownedSites, totalSites) + " sites owned";
        }

        /// <summary>
        /// Full city-view page without a trait row (kept for existing callers): header,
        /// "Districts (n)" + district rows (or NoDistrictsLine), "Sites (n)" + site rows (or
        /// NoSitesLine). Empty rows are dropped.
        /// </summary>
        public static List<string> CityPageLines(string header, IList<string> districtLines, IList<string> siteLines)
        {
            return CityPageLines(header, "", districtLines, siteLines);
        }

        /// <summary>
        /// Full city-view page (before scrolling): header, the city identity trait row (when
        /// non-empty, MapScreenFormat.TraitLine), "Districts (n)" + district rows (or
        /// NoDistrictsLine), "Sites (n)" + site rows (or NoSitesLine). Empty rows are dropped.
        /// </summary>
        public static List<string> CityPageLines(string header, string traitLine, IList<string> districtLines, IList<string> siteLines)
        {
            List<string> lines = new List<string>();
            string h = Clean(header);
            if (h.Length > 0) lines.Add(h);
            string trait = Clean(traitLine);
            if (trait.Length > 0) lines.Add(trait);
            List<string> districts = CleanList(districtLines);
            lines.Add("Districts (" + I(districts.Count) + ")");
            if (districts.Count == 0) lines.Add(NoDistrictsLine); else lines.AddRange(districts);
            List<string> sites = CleanList(siteLines);
            lines.Add("Sites (" + I(sites.Count) + ")");
            if (sites.Count == 0) lines.Add(NoSitesLine); else lines.AddRange(sites);
            return lines;
        }

        /// <summary>Largest useful scroll offset: max(0, lineCount - maxRows).</summary>
        public static int MaxScroll(int lineCount, int maxRows)
        {
            if (maxRows <= 0) return 0;
            int max = lineCount - maxRows;
            return max < 0 ? 0 : max;
        }

        /// <summary>Clamps a scroll offset into 0..MaxScroll(lineCount, maxRows).</summary>
        public static int ClampScroll(int scroll, int lineCount, int maxRows)
        {
            int max = MaxScroll(lineCount, maxRows);
            if (scroll < 0) return 0;
            return scroll > max ? max : scroll;
        }

        /// <summary>Slice of `lines` visible at `scroll` (at most `maxRows` rows, scroll clamped).</summary>
        public static List<string> Window(IList<string> lines, int scroll, int maxRows)
        {
            List<string> visible = new List<string>();
            if (lines == null || maxRows <= 0) return visible;
            int start = ClampScroll(scroll, lines.Count, maxRows);
            int end = start + maxRows;
            if (end > lines.Count) end = lines.Count;
            for (int i = start; i < end; i++) visible.Add(lines[i] ?? "");
            return visible;
        }

        /// <summary>Visible city-view page text at `scroll` (rows joined with "\n").</summary>
        public static string CityViewText(IList<string> lines, int scroll, int maxRows)
        {
            return string.Join("\n", Window(lines, scroll, maxRows).ToArray());
        }

        /// <summary>"1-16 of 24" style window readout? — "Rows 1-16 of 24" ("0" rows -> "No rows").</summary>
        public static string WindowReadout(int lineCount, int scroll, int maxRows)
        {
            if (lineCount <= 0 || maxRows <= 0) return "No rows";
            int start = ClampScroll(scroll, lineCount, maxRows);
            int end = start + maxRows;
            if (end > lineCount) end = lineCount;
            return "Rows " + I(start + 1) + "-" + I(end) + " of " + I(lineCount);
        }

        private static List<string> CleanList(IList<string> source)
        {
            List<string> lines = new List<string>();
            if (source == null) return lines;
            for (int i = 0; i < source.Count; i++)
            {
                string line = Clean(source[i]);
                if (line.Length > 0) lines.Add(line);
            }
            return lines;
        }
    }

    /// <summary>Visual tone of a city node on the corridor map (Current = amber, Unlocked = cream, Locked = muted).</summary>
    public enum MapNodeTone
    {
        Current = 0,
        Unlocked = 1,
        Locked = 2
    }

    /// <summary>Centre-origin position inside the map area (pixels), same convention as MapFormat.MapPoint.</summary>
    public struct MapScreenPoint
    {
        public float x;
        public float y;
    }

    /// <summary>One city node in the corridor geometry: id, centre-origin point inside the map area, neighbour ids.</summary>
    public sealed class CorridorNode
    {
        public string id = "";
        public float x;
        public float y;
        public string[] neighbors = new string[0];
    }

    /// <summary>One corridor link to draw: node indices, endpoints, midpoint, length and rotation angle (degrees).</summary>
    public struct CorridorSegment
    {
        public int fromIndex;
        public int toIndex;
        public float fromX;
        public float fromY;
        public float toX;
        public float toY;
        public float midX;
        public float midY;
        public float length;
        public float angleDeg;
    }
}
