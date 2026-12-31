using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    // Pure, deterministic layout contract for the base town, v5 compact regular street grid
    // (v3 layout spec + the compact v4/v5 passes; the v5 layout spec section A lives in docs/team):
    // the old 120x60 authored block (x0..120, z0..60) is DISSOLVED; its gameplay buildings sit in
    // the reserved reworkSites along Main St and North Street (see BaseTownRework). Level-1 core
    // grid: north-south Founders Avenue (x=-28), Center Street (x=44), East Avenue (x=116) every
    // 72 m, crossed by South Street (z=-20), Main St (z=30) and North Street (z=80) every 50 m;
    // Commerce Row closes the core at z=110. v5 compact: centre lines unchanged, asphalt widths
    // 7 m (Main St family), 6 m (South/North St + the 3 core avenues), 7.5 m (eight wide
    // avenues/boulevards), 6.5 m (the other 14 streets); sidewalks stay 1.5 m, lot clearance
    // 1.6 m (front wall 0.1 m behind the 1.5 m sidewalk), corner clearance 1.6 m, up to MaxRows
    // 5 rows, pockets capped at PocketReserveCap 6.
    // Conventions: world X/Z metres, yaw in degrees where 0 = facing +Z, 90 = +X, 180 = -Z, 270 = -X.
    // Filler buildings come from a regular block-filling lot generator: a frontage row on the
    // street sides of every block (north-south rows anchor the block corners, east-west rows fill
    // the frontage between them) plus up to three back-fill rows behind each frontage lot, split
    // into archetype lots (TownLotKind) per district theme; every lot's yaw faces its street and
    // its depth adapts to the free strip (shallow frontage strips are still built). Adjacent lots
    // share party walls (zero gap: no 0.1-0.3 m slivers) or are separated by a real passage; the
    // archetype is chosen per coarse run bucket along the street (KindRunLength) so neighbours
    // repeat the same kind in calm runs instead of alternating every lot. Core block interiors
    // reserve a few large pocket courts (TownPocketSpec, 12 x 12 m, "parking"/"park" alternating)
    // before the lots are laid out. There is no infill pass: every lot is a frontage or back-fill
    // row lot (isInfill == false).

    public enum StreetKind { Avenue, Street, Alley, Boulevard, Highway, Waterfront }

    public enum PlaceKind { Plaza, Park, Water, Pier }

    public enum SchemeLotKind { Pack, Vapes, ChopShop, ShroomCellar, KitchenElixir, BrickPress, Front }

    // Archetype of a filler building lot (dense town plan). House lots carry a houseKey into the
    // real-house kit models; every other kind is a procedural commercial/residential block.
    public enum TownLotKind { RowShop, Townhouse, Apartment, Tower, Warehouse, House }

    public struct TownRect
    {
        public float minX, minZ, maxX, maxZ;
        public TownRect(float minX, float minZ, float maxX, float maxZ)
        {
            this.minX = minX; this.minZ = minZ; this.maxX = maxX; this.maxZ = maxZ;
        }
        public float Width { get { return maxX - minX; } }
        public float Depth { get { return maxZ - minZ; } }
        public float CenterX { get { return (minX + maxX) * 0.5f; } }
        public float CenterZ { get { return (minZ + maxZ) * 0.5f; } }
        public bool Contains(float x, float z) { return x >= minX && x <= maxX && z >= minZ && z <= maxZ; }
        public bool Overlaps(TownRect o, float margin)
        {
            return minX - margin < o.maxX && maxX + margin > o.minX && minZ - margin < o.maxZ && maxZ + margin > o.minZ;
        }
    }

    public sealed class StreetSpec
    {
        public string name;
        public StreetKind kind;
        public int unlockLevel;        // 1..8
        public float width;            // asphalt width, metres
        public bool eastWest;          // true: runs along X at centerZ; false: runs along Z at centerX
        public float centerCoord;      // z for eastWest, x otherwise
        public float from, to;         // span along the running axis
        public int districtIndex;      // district owning the street (by midpoint)
        public float startX, startZ, endX, endZ; // centerline polyline endpoints
        public TownRect rect;          // asphalt rect
    }

    public sealed class DistrictSpec
    {
        public string id;
        public string name;
        public string themeId;
        public int unlockLevel;        // 1..6
        public TownRect bounds;
        public float gateX, gateZ;
        public float gateYaw;          // facing INTO the district
        public float gateSpan;         // width of road the arch spans
        public bool gateOnEastWestRoad;
    }

    public sealed class SchemeLotSpec
    {
        public string id;              // "lot_" + kind lowercase
        public SchemeLotKind kind;
        public TownRect rect;
        public float yaw;              // facing the street
        public int unlockLevel;        // 1..5
        public int districtIndex;
        public string streetName;
    }

    public sealed class TownBuildingLot
    {
        public TownRect rect;
        public float height;
        public int stories;
        public int districtIndex;
        public int unlockLevel;
        public float yaw;              // faces nearest street
        public bool hasNeon;
        public int colorVariant;
        public float f1Value;
        // Archetype contract (additive): kind + real-house key + row position + district theme copy.
        public TownLotKind kind;
        public int houseKey;           // 0 = none; 1..64 = real-house model index when kind == House
        public int rowIndex;           // index within its frontage / back-fill row (parity/variety)
        public string themeId;         // district themeId copied for convenience
        public bool isInfill;          // always false in v3 (no infill pass; kept for data compatibility)
    }

    /// <summary>Small unbuilt infill pocket ("parking" asphalt court or "park" green pocket) used to
    /// close residual gaps in the plan. Pure data; the runtime builder may render them.</summary>
    public sealed class TownPocketSpec
    {
        public string kind;            // "parking" | "park"
        public TownRect rect;
    }

    /// <summary>Footprint reserved for a relocated authored base-town landmark (BaseTownRework moves the
    /// authored buildings here at runtime: motel+grow, Rusty Spur+alley+Hardware row, Car Wash, kiosk strip,
    /// Shroom Cellar). Plan filler buildings never spawn inside these rectangles.</summary>
    public sealed class TownReworkSite
    {
        public string id;
        public TownRect rect;
    }

    public sealed class TownPlaceSpec
    {
        public string id;
        public string name;
        public PlaceKind kind;
        public TownRect rect;
        public int districtIndex;
    }

    public sealed class TownLandmark
    {
        public string id;
        public string label;
        public float x, z;
        public string category;        // "gate", "scheme", "plaza", "park", "district", "pier"
    }

    public sealed class GrandTownLayout
    {
        public string cityId;
        public int seed;
        public TownRect authoredBlock;   // reserved, untouchable
        public TownRect mainStreetBand;  // authored Main St z24..36
        public TownRect worldBounds;
        public readonly List<StreetSpec> streets = new List<StreetSpec>();
        public readonly List<DistrictSpec> districts = new List<DistrictSpec>();
        public readonly List<SchemeLotSpec> schemeLots = new List<SchemeLotSpec>();
        public readonly List<TownBuildingLot> buildings = new List<TownBuildingLot>();
        public readonly List<TownReworkSite> reworkSites = new List<TownReworkSite>();
        public readonly List<TownPlaceSpec> places = new List<TownPlaceSpec>();
        public readonly List<TownLandmark> landmarks = new List<TownLandmark>();
        public readonly List<TownPocketSpec> pocketLots = new List<TownPocketSpec>();

        // Returns district index containing the point, or -1 outside every district.
        public int DistrictAtPoint(float x, float z)
        {
            for (int i = 0; i < districts.Count; i++)
            {
                if (districts[i].bounds.Contains(x, z)) return i;
            }
            return -1;
        }

        public bool IsUnlocked(int districtIdx, int playerLevel)
        {
            if (districtIdx < 0 || districtIdx >= districts.Count) return false;
            return playerLevel >= districts[districtIdx].unlockLevel;
        }

        public SchemeLotSpec LotById(string id)
        {
            for (int i = 0; i < schemeLots.Count; i++)
            {
                if (schemeLots[i].id == id) return schemeLots[i];
            }
            return null;
        }

        public SchemeLotSpec LotByKind(SchemeLotKind kind)
        {
            for (int i = 0; i < schemeLots.Count; i++)
            {
                if (schemeLots[i].kind == kind) return schemeLots[i];
            }
            return null;
        }

        // True when the lot's street can be reached from the authored Main St (x=0 / x=120 ends)
        // travelling only on streets whose unlockLevel <= playerLevel.
        public bool IsLotReachable(SchemeLotSpec lot, int playerLevel)
        {
            if (lot == null) return false;
            int n = streets.Count;
            bool[] seen = new bool[n];
            List<int> queue = new List<int>();
            TownRect west = new TownRect(-0.5f, 24f, 0.5f, 36f);
            TownRect east = new TownRect(119.5f, 24f, 120.5f, 36f);
            for (int i = 0; i < n; i++)
            {
                if (streets[i].unlockLevel > playerLevel) continue;
                if (streets[i].rect.Overlaps(west, 0.01f) || streets[i].rect.Overlaps(east, 0.01f))
                {
                    seen[i] = true;
                    queue.Add(i);
                }
            }
            for (int q = 0; q < queue.Count; q++)
            {
                StreetSpec a = streets[queue[q]];
                for (int j = 0; j < n; j++)
                {
                    if (seen[j] || streets[j].unlockLevel > playerLevel) continue;
                    if (a.rect.Overlaps(streets[j].rect, 0.01f))
                    {
                        seen[j] = true;
                        queue.Add(j);
                    }
                }
            }
            if (lot.unlockLevel > playerLevel) return false;
            for (int i = 0; i < n; i++)
            {
                if (seen[i] && streets[i].name == lot.streetName) return true;
            }
            return false;
        }

        public StreetSpec StreetByName(string name)
        {
            for (int i = 0; i < streets.Count; i++)
            {
                if (streets[i].name == name) return streets[i];
            }
            return null;
        }
    }

    public static class GrandTownPlan
    {
        public const float LotAlong = 22f;
        public const float LotDepth = 18f;
        public const float Setback = 2f;

        public static GrandTownLayout Build(string cityId, int seed)
        {
            GrandTownLayout L = new GrandTownLayout();
            L.cityId = cityId;
            L.seed = seed;
            L.authoredBlock = new TownRect(0f, 0f, 120f, 60f);
            L.mainStreetBand = new TownRect(0f, 24f, 120f, 36f);
            L.worldBounds = new TownRect(-260f, -200f, 380f, 260f);
            int mix = seed ^ StableHash(cityId);

            BuildDistricts(L);
            BuildStreets(L);
            BuildPlaces(L);
            BuildSchemeLots(L);
            BuildReworkSites(L);
            LotGrid grid = new LotGrid(L.worldBounds);
            int houseCounter = 0;
            int pocketTotal = 0;
            ReserveBlockCourts(L, grid, mix, ref pocketTotal);
            BuildFillers(L, grid, mix, ref houseCounter);
            BuildLandmarks(L);
            return L;
        }

        private static int StableHash(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                if (s == null) return h;
                for (int i = 0; i < s.Length; i++) h = (h ^ s[i]) * 16777619;
                return h & 0x7fffffff;
            }
        }

        private static void AddDistrict(GrandTownLayout L, string id, string name, string theme, int lvl, TownRect b,
            float gx, float gz, float yaw, float span, bool onEW)
        {
            DistrictSpec d = new DistrictSpec();
            d.id = id; d.name = name; d.themeId = theme; d.unlockLevel = lvl; d.bounds = b;
            d.gateX = gx; d.gateZ = gz; d.gateYaw = yaw; d.gateSpan = span; d.gateOnEastWestRoad = onEW;
            L.districts.Add(d);
        }

        private static void BuildDistricts(GrandTownLayout L)
        {
            // 0 Old Town (authored block + a margin ring), 1 Downtown, 2 Motel Row, 3 Cannery Row, 4 Foundry, 5 Hillside, 6 Skyline
            AddDistrict(L, "old_town", "Old Town Main St", "oldtown", 1, new TownRect(0f, -60f, 120f, 110f), 60f, 30f, 90f, 12f, true);
            AddDistrict(L, "downtown", "Downtown Commercial", "downtown", 1, new TownRect(-100f, -60f, 0f, 110f), -3f, 30f, 270f, 12f, true);
            AddDistrict(L, "motel_row", "Motel Row", "motel", 2, new TownRect(120f, -60f, 250f, 110f), 140f, 30f, 90f, 7f, true);
            AddDistrict(L, "cannery", "Cannery Row Waterfront", "waterfront", 3, new TownRect(-260f, -200f, 250f, -60f), -100f, -62f, 180f, 7.5f, false);
            AddDistrict(L, "foundry", "Industrial Foundry", "industrial", 4, new TownRect(250f, -200f, 380f, 110f), 252f, 30f, 90f, 6.5f, true);
            AddDistrict(L, "hillside", "Hillside Suburbs", "suburb", 5, new TownRect(-260f, -60f, -100f, 260f), -102f, 30f, 270f, 6.5f, true);
            AddDistrict(L, "skyline", "Financial Skyline", "financial", 6, new TownRect(-100f, 110f, 380f, 260f), 170f, 120f, 0f, 6.5f, false);
        }

        private static void AddStreet(GrandTownLayout L, string name, StreetKind kind, int lvl, bool ew, float c, float a, float b, float w)
        {
            StreetSpec s = new StreetSpec();
            s.name = name; s.kind = kind; s.unlockLevel = lvl; s.width = w; s.eastWest = ew;
            s.centerCoord = c; s.from = a; s.to = b;
            if (ew)
            {
                s.startX = a; s.startZ = c; s.endX = b; s.endZ = c;
                s.rect = new TownRect(a, c - w * 0.5f, b, c + w * 0.5f);
                s.districtIndex = L.DistrictAtPoint((a + b) * 0.5f, c);
            }
            else
            {
                s.startX = c; s.startZ = a; s.endX = c; s.endZ = b;
                s.rect = new TownRect(c - w * 0.5f, a, c + w * 0.5f, b);
                s.districtIndex = L.DistrictAtPoint(c, (a + b) * 0.5f);
            }
            L.streets.Add(s);
        }

        private static void BuildStreets(GrandTownLayout L)
        {
            // East-west (v3: the 9 old core streets are gone; South Street / North Street join the
            // level-1 grid at z = -20 / 80, 50 m either side of Main St). v5 widths (§A table):
            // Main St family 7 m, South/North Street 6 m, eight wide avenues/boulevards 7.5 m,
            // the other 14 streets 6.5 m; centres, spans, kinds and levels unchanged.
            AddStreet(L, "Main St West", StreetKind.Avenue, 1, true, 30f, -100f, 0f, 7f);
            AddStreet(L, "Main St", StreetKind.Avenue, 1, true, 30f, 0f, 120f, 7f);
            AddStreet(L, "Main St East", StreetKind.Avenue, 2, true, 30f, 120f, 250f, 7f);
            AddStreet(L, "South Street", StreetKind.Street, 1, true, -20f, -100f, 250f, 6f);
            AddStreet(L, "North Street", StreetKind.Street, 1, true, 80f, -100f, 250f, 6f);
            AddStreet(L, "Hillside Road", StreetKind.Street, 5, true, 30f, -260f, -100f, 6.5f);
            AddStreet(L, "Foundry Road", StreetKind.Highway, 4, true, 30f, 250f, 380f, 6.5f);
            AddStreet(L, "Bayfront Boulevard", StreetKind.Boulevard, 3, true, -60f, -260f, 250f, 7.5f);
            AddStreet(L, "Waterfront Drive", StreetKind.Waterfront, 3, true, -150f, -260f, 380f, 6.5f);
            AddStreet(L, "Foundry Spine", StreetKind.Street, 4, true, -100f, 250f, 380f, 6.5f);
            AddStreet(L, "Commerce Row", StreetKind.Avenue, 1, true, 110f, -100f, 120f, 7.5f);
            AddStreet(L, "Motel Strip", StreetKind.Street, 2, true, 110f, 120f, 250f, 7.5f);
            AddStreet(L, "Foundry Crossing", StreetKind.Street, 4, true, 110f, 250f, 380f, 7.5f);
            AddStreet(L, "Hillside Crescent", StreetKind.Street, 5, true, 110f, -260f, -100f, 7.5f);
            AddStreet(L, "Skyline Avenue", StreetKind.Avenue, 6, true, 190f, -100f, 380f, 6.5f);
            // North-south
            AddStreet(L, "Pier Road", StreetKind.Street, 3, false, -200f, -200f, -60f, 6.5f);
            AddStreet(L, "Hillside Way", StreetKind.Street, 5, false, -200f, -60f, 260f, 6.5f);
            AddStreet(L, "Dock Avenue", StreetKind.Avenue, 3, false, -100f, -200f, -60f, 7.5f);
            AddStreet(L, "Downtown Avenue", StreetKind.Avenue, 1, false, -100f, -60f, 110f, 7.5f);
            AddStreet(L, "Hillside Spine", StreetKind.Street, 5, false, -100f, 110f, 260f, 7.5f);
            AddStreet(L, "Founders Avenue", StreetKind.Street, 1, false, -28f, -60f, 110f, 6f);
            AddStreet(L, "Center Street", StreetKind.Street, 1, false, 44f, -60f, 110f, 6f);
            AddStreet(L, "East Avenue", StreetKind.Street, 1, false, 116f, -60f, 110f, 6f);
            AddStreet(L, "Cannery Road", StreetKind.Street, 3, false, 170f, -200f, -60f, 6.5f);
            AddStreet(L, "Motel Row Avenue", StreetKind.Avenue, 2, false, 170f, -60f, 110f, 6.5f);
            AddStreet(L, "Tower Avenue", StreetKind.Avenue, 6, false, 170f, 110f, 260f, 6.5f);
            AddStreet(L, "Foundry Avenue", StreetKind.Avenue, 4, false, 250f, -200f, 110f, 6.5f);
            AddStreet(L, "Skyline East Avenue", StreetKind.Avenue, 6, false, 250f, 110f, 260f, 6.5f);
            AddStreet(L, "Smelter Street", StreetKind.Street, 4, false, 330f, -200f, 110f, 6.5f);
            AddStreet(L, "Exchange Street", StreetKind.Street, 6, false, 330f, 110f, 260f, 6.5f);
        }

        private static void AddPlace(GrandTownLayout L, string id, string name, PlaceKind kind, TownRect r)
        {
            TownPlaceSpec p = new TownPlaceSpec();
            p.id = id; p.name = name; p.kind = kind; p.rect = r;
            p.districtIndex = L.DistrictAtPoint(r.CenterX, r.CenterZ);
            L.places.Add(p);
        }

        private static void BuildPlaces(GrandTownLayout L)
        {
            AddPlace(L, "plaza_founders", "Founders Square", PlaceKind.Plaza, new TownRect(-86f, -12f, -56f, 8f));
            AddPlace(L, "plaza_neon", "Neon Plaza", PlaceKind.Plaza, new TownRect(206f, 40f, 240f, 72f));
            AddPlace(L, "plaza_boardwalk", "Cannery Boardwalk", PlaceKind.Plaza, new TownRect(90f, -178f, 130f, -160f));
            AddPlace(L, "plaza_skyline", "Skyline Plaza", PlaceKind.Plaza, new TownRect(100f, 200f, 140f, 240f));
            AddPlace(L, "park_hillside", "Hillside Park", PlaceKind.Park, new TownRect(-170f, 60f, -130f, 100f));
            AddPlace(L, "water_bay", "Cannery Bay", PlaceKind.Water, new TownRect(-260f, -200f, 380f, -182f));
            AddPlace(L, "pier_main", "Main Pier", PlaceKind.Pier, new TownRect(60f, -190f, 72f, -160f));
        }

        private static void AddLot(GrandTownLayout L, SchemeLotKind kind, int lvl, string street, bool streetIsEW, bool sideHigh, float along)
        {
            StreetSpec s = L.StreetByName(street);
            SchemeLotSpec lot = new SchemeLotSpec();
            lot.kind = kind;
            lot.id = "lot_" + kind.ToString().ToLowerInvariant();
            lot.unlockLevel = lvl;
            lot.streetName = street;
            float edge = sideHigh ? (s.centerCoord + s.width * 0.5f + Setback) : (s.centerCoord - s.width * 0.5f - Setback);
            float near = sideHigh ? edge : edge - LotDepth;
            float far = near + LotDepth;
            if (streetIsEW)
            {
                lot.rect = new TownRect(along, near, along + LotAlong, far);
                lot.yaw = sideHigh ? 180f : 0f;
            }
            else
            {
                lot.rect = new TownRect(near, along, far, along + LotAlong);
                lot.yaw = sideHigh ? 270f : 90f;
            }
            lot.districtIndex = L.DistrictAtPoint(lot.rect.CenterX, lot.rect.CenterZ);
            L.schemeLots.Add(lot);
        }

        private static void BuildSchemeLots(GrandTownLayout L)
        {
            AddLot(L, SchemeLotKind.Pack, 1, "Main St West", true, true, -91f);                // Downtown (C1 x R3)
            AddLot(L, SchemeLotKind.Vapes, 2, "Main St", true, true, 70f);                    // Old Town (C3 x R3)
            AddLot(L, SchemeLotKind.ShroomCellar, 3, "Waterfront Drive", true, true, 20f);    // Cannery Row
            AddLot(L, SchemeLotKind.BrickPress, 4, "Smelter Street", false, false, -40f);     // Foundry
            AddLot(L, SchemeLotKind.ChopShop, 4, "Foundry Avenue", false, true, -90f);        // Foundry
            AddLot(L, SchemeLotKind.KitchenElixir, 5, "Hillside Way", false, false, 60f);     // Hillside
            AddLot(L, SchemeLotKind.Front, 5, "Hillside Way", false, true, 120f);             // Hillside
        }

        private static float Hash01(int a, int b, int s)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ s * 83492791;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        private static void AddReworkSite(GrandTownLayout L, string id, float minX, float minZ, float maxX, float maxZ)
        {
            TownReworkSite site = new TownReworkSite();
            site.id = id;
            site.rect = new TownRect(minX, minZ, maxX, maxZ);
            L.reworkSites.Add(site);
        }

        // Reserved footprints for the relocated authored base-town landmarks, v5 grid
        // (v5 layout spec section A; translation-only, see BaseTownRework):
        //   row_a   : x -20..38,  z 4.0..26.0 (Spur + alley still + Hardware + diner gap, south side of Main St)
        //   carwash : x 53..84,   z 9.5..26.0 (Car Wash, south side of Main St)
        //   kiosks  : x 83..109,  z 16.5..25.5 (vape / chop / kitchen / press / warehouse strip, south side of Main St)
        //   motel   : x -21..31,  z 34.0..56.5 (motel court + grow room, north side of Main St)
        //   shroom  : x 27..34.5, z 83.5..91.0 (Shroom Cellar, north side of North Street)
        private static void BuildReworkSites(GrandTownLayout L)
        {
            AddReworkSite(L, "row_a", -20f, 4f, 38f, 26f);
            AddReworkSite(L, "carwash", 53f, 9.5f, 84f, 26f);
            AddReworkSite(L, "kiosks", 83f, 16.5f, 109f, 25.5f);
            AddReworkSite(L, "motel", -21f, 34f, 31f, 56.5f);
            AddReworkSite(L, "shroom", 27f, 83.5f, 34.5f, 91f);
        }

        private static bool OverlapsAnyReworkSite(GrandTownLayout L, TownRect r, float margin)
        {
            for (int i = 0; i < L.reworkSites.Count; i++)
            {
                if (r.Overlaps(L.reworkSites[i].rect, margin)) return true;
            }
            return false;
        }

        // ---- Dense deterministic lot generator ----------------------------------------------
        // Every street side gets a frontage row along its usable length (corner clearance at both
        // ends, StreetClearance from the asphalt), split into archetype lots; every frontage lot then
        // spawns back-fill rows behind it (up to MaxRows - 1 back rows) until the block interior runs out
        // or every obstacle (street, place, scheme lot, rework site, world/district edge) is
        // reached. Neighbouring lots in a row share party walls: BuildingGap and BackGap are 0 and
        // every lot's far end is refined to the exact blocking edge, so two building rects are
        // either attached (gap <= 0.05 m) or separated by a real passage. Streets are visited
        // lowest unlock level first (the level-1 core claims its frontage first); within a level
        // north-south streets run first so their full-depth rows anchor the block corners and the
        // east-west rows fill the frontage left between them. All randomness comes from Hash01
        // keyed by (along bucket / tenths, street/side/row, mix) so the layout is identical for the
        // same (cityId, seed).
        private const float StreetClearance = 1.6f;  // lot near edge from the asphalt edge (0.1 m behind the 1.5 m sidewalk)
        // Clearance used by the overlap tests: 1 mm less than StreetClearance so a frontage lot whose
        // near edge is computed as center -/+ width/2 -/+ clearance still passes its own street after
        // float rounding (e.g. -28 - 4 - 1.6 + 1.6 = -31.999998 > -32).
        private const float StreetFitsMargin = StreetClearance - 1e-3f;
        private const float CornerClearance = 1.6f;  // gap kept clear at both street ends / corners
        private const float ProbeStep = 0.02f;        // fine retry step along the frontage when a lot does not fit
        private const float BackGap = 0f;             // back-fill rows attach to their frontage row (shared party wall)
        private const float BuildingGap = 0f;         // adjacent lots attach (shared party wall, no sliver)
        private const float KindRunLength = 96f;      // archetype run bucket along a street (calm repeats)
        private const float PocketGridInset = 0.25f;  // pocket rects enter the lot grid inflated so lots keep 0.25 m clear
        private const float PlaceMargin = 0.5f;
        private const float ReworkMargin = 1f;
        private const float SchemeMargin = 1.0f;
        private const int MaxRows = 5;               // frontage row + up to 4 back-fill rows
        private const float MinLotWidth = 7f;
        private const float NeonChance = 0.35f;
        private const float FloorHeight = 3.2f;
        private const float RoofParapet = 0.8f;
        private const float HouseBaseHeight = 5.0f;
        private const float HouseHeightStep = 0.5f;
        private const int HouseKeyCount = 64;

        private sealed class LotGrid
        {
            private const float CellSize = 12f;
            private readonly float _minX, _minZ;
            private readonly int _cols, _rows;
            private readonly List<TownRect>[] _cells;

            public LotGrid(TownRect bounds)
            {
                _minX = bounds.minX; _minZ = bounds.minZ;
                _cols = Math.Max(1, (int)Math.Ceiling(bounds.Width / CellSize) + 1);
                _rows = Math.Max(1, (int)Math.Ceiling(bounds.Depth / CellSize) + 1);
                _cells = new List<TownRect>[_cols * _rows];
            }

            private int Col(float x)
            {
                int c = (int)Math.Floor((x - _minX) / CellSize);
                return c < 0 ? 0 : (c >= _cols ? _cols - 1 : c);
            }

            private int Row(float z)
            {
                int r = (int)Math.Floor((z - _minZ) / CellSize);
                return r < 0 ? 0 : (r >= _rows ? _rows - 1 : r);
            }

            public bool Overlaps(TownRect r, float margin)
            {
                int x0 = Col(r.minX - margin), x1 = Col(r.maxX + margin);
                int z0 = Row(r.minZ - margin), z1 = Row(r.maxZ + margin);
                for (int ix = x0; ix <= x1; ix++)
                {
                    for (int iz = z0; iz <= z1; iz++)
                    {
                        List<TownRect> list = _cells[iz * _cols + ix];
                        if (list == null) continue;
                        for (int k = 0; k < list.Count; k++)
                            if (r.Overlaps(list[k], margin)) return true;
                    }
                }
                return false;
            }

            public void Add(TownRect r)
            {
                int x0 = Col(r.minX), x1 = Col(r.maxX);
                int z0 = Row(r.minZ), z1 = Row(r.maxZ);
                for (int ix = x0; ix <= x1; ix++)
                {
                    for (int iz = z0; iz <= z1; iz++)
                    {
                        int idx = iz * _cols + ix;
                        if (_cells[idx] == null) _cells[idx] = new List<TownRect>(2);
                        _cells[idx].Add(r);
                    }
                }
            }

            // Nearest already-placed building ahead of `near` along the perpendicular direction
            // (perpIsZ = east-west street) whose along-axis span overlaps [along0, along1].
            // Returns the free perpendicular distance up to that building + margin (float.MaxValue
            // when nothing is in the band within `reach`).
            public float PerpLimitInBand(bool perpIsZ, bool sideHigh, float near, float along0, float along1, float reach, float margin)
            {
                float best = float.MaxValue;
                float p0 = sideHigh ? near : near - reach;
                float p1 = sideHigh ? near + reach : near;
                float x0w, x1w, z0w, z1w;
                if (perpIsZ) { x0w = along0; x1w = along1; z0w = p0; z1w = p1; }
                else { x0w = p0; x1w = p1; z0w = along0; z1w = along1; }
                int cx0 = Col(x0w - margin), cx1 = Col(x1w + margin);
                int cz0 = Row(z0w - margin), cz1 = Row(z1w + margin);
                for (int ix = cx0; ix <= cx1; ix++)
                {
                    for (int iz = cz0; iz <= cz1; iz++)
                    {
                        List<TownRect> list = _cells[iz * _cols + ix];
                        if (list == null) continue;
                        for (int k = 0; k < list.Count; k++)
                        {
                            TownRect r = list[k];
                            float aLo = perpIsZ ? r.minX : r.minZ, aHi = perpIsZ ? r.maxX : r.maxZ;
                            if (aHi <= along0 + 1e-3f || aLo >= along1 - 1e-3f) continue;
                            float pLo = perpIsZ ? r.minZ : r.minX, pHi = perpIsZ ? r.maxZ : r.maxX;
                            float lim;
                            if (sideHigh)
                            {
                                if (pHi <= near) continue; // entirely behind
                                lim = pLo - margin - near;
                            }
                            else
                            {
                                if (pLo >= near) continue; // entirely behind
                                lim = near - (pHi + margin);
                            }
                            if (lim < best) best = lim;
                        }
                    }
                }
                return best;
            }
        }

        // Spatial index over the fixed plan obstacles (streets, places, scheme lots, rework sites).
        // Lot-fit tests use it as a filter and confirm every hit with the exact TownRect.Overlaps
        // predicate; free-depth scans read each orientation's along-axis buckets, since an obstacle
        // can only bound a band of at most 8 m and only the bucket holding the band start matters.
        private sealed class PlanIndex
        {
            private const float ObstacleCell = 16f;
            private const float ObstacleBoundsPad = 64f;
            private const float IndexPad = 1e-2f;
            private const float DepthBandMax = 8f;

            private readonly TownRect[] _rects;
            private readonly float[] _margins;
            private readonly float _minX, _minZ;
            private readonly int _cols, _rows;
            private readonly int[] _overlapStart;
            private readonly int[] _overlapItems;
            private readonly DepthTable _ew, _ns;

            public PlanIndex(GrandTownLayout L)
            {
                int n = L.streets.Count + L.places.Count + L.schemeLots.Count + L.reworkSites.Count;
                _rects = new TownRect[n];
                _margins = new float[n];
                int k = 0;
                for (int i = 0; i < L.streets.Count; i++) { _rects[k] = L.streets[i].rect; _margins[k] = StreetFitsMargin; k++; }
                for (int i = 0; i < L.places.Count; i++) { _rects[k] = L.places[i].rect; _margins[k] = PlaceMargin; k++; }
                for (int i = 0; i < L.schemeLots.Count; i++) { _rects[k] = L.schemeLots[i].rect; _margins[k] = SchemeMargin; k++; }
                for (int i = 0; i < L.reworkSites.Count; i++) { _rects[k] = L.reworkSites[i].rect; _margins[k] = ReworkMargin; k++; }

                _minX = L.worldBounds.minX - ObstacleBoundsPad;
                _minZ = L.worldBounds.minZ - ObstacleBoundsPad;
                _cols = Math.Max(1, (int)Math.Ceiling((L.worldBounds.Width + 2f * ObstacleBoundsPad) / ObstacleCell) + 1);
                _rows = Math.Max(1, (int)Math.Ceiling((L.worldBounds.Depth + 2f * ObstacleBoundsPad) / ObstacleCell) + 1);
                int cells = _cols * _rows;
                int[] counts = new int[cells + 1];
                for (int i = 0; i < n; i++)
                {
                    TownRect r = _rects[i];
                    float m = _margins[i] + IndexPad;
                    int cx0 = Col(r.minX - m), cx1 = Col(r.maxX + m);
                    int cz0 = Row(r.minZ - m), cz1 = Row(r.maxZ + m);
                    for (int ix = cx0; ix <= cx1; ix++)
                        for (int iz = cz0; iz <= cz1; iz++) counts[iz * _cols + ix]++;
                }
                _overlapStart = new int[cells + 1];
                int acc = 0;
                for (int c = 0; c < cells; c++) { _overlapStart[c] = acc; acc += counts[c]; }
                _overlapStart[cells] = acc;
                _overlapItems = new int[acc];
                int[] fill = new int[cells];
                for (int i = 0; i < n; i++)
                {
                    TownRect r = _rects[i];
                    float m = _margins[i] + IndexPad;
                    int cx0 = Col(r.minX - m), cx1 = Col(r.maxX + m);
                    int cz0 = Row(r.minZ - m), cz1 = Row(r.maxZ + m);
                    for (int ix = cx0; ix <= cx1; ix++)
                        for (int iz = cz0; iz <= cz1; iz++)
                        {
                            int c = iz * _cols + ix;
                            _overlapItems[_overlapStart[c] + fill[c]] = i;
                            fill[c]++;
                        }
                }
                _ew = new DepthTable(L, true);
                _ns = new DepthTable(L, false);
            }

            private int Col(float x)
            {
                int c = (int)Math.Floor((x - _minX) / ObstacleCell);
                return c < 0 ? 0 : (c >= _cols ? _cols - 1 : c);
            }

            private int Row(float z)
            {
                int r = (int)Math.Floor((z - _minZ) / ObstacleCell);
                return r < 0 ? 0 : (r >= _rows ? _rows - 1 : r);
            }

            // True when r overlaps any fixed obstacle (with that obstacle family's margin).
            public bool OverlapsBlocked(TownRect r)
            {
                int x0 = Col(r.minX), x1 = Col(r.maxX);
                int z0 = Row(r.minZ), z1 = Row(r.maxZ);
                for (int ix = x0; ix <= x1; ix++)
                {
                    for (int iz = z0; iz <= z1; iz++)
                    {
                        int c = iz * _cols + ix;
                        int end = _overlapStart[c + 1];
                        for (int q = _overlapStart[c]; q < end; q++)
                        {
                            int i = _overlapItems[q];
                            if (r.Overlaps(_rects[i], _margins[i])) return true;
                        }
                    }
                }
                return false;
            }

            public float StaticDepth(bool eastWest, int di, bool sideHigh, float along0, float along1,
                float near, float maxReach, float minKeep)
            {
                return (eastWest ? _ew : _ns).Limit(di, sideHigh, along0, along1, near, maxReach, minKeep);
            }

            // Along-axis buckets of the fixed obstacles for one row orientation: east-west rows run
            // along X (perpendicular Z), north-south rows along Z (perpendicular X).
            private sealed class DepthTable
            {
                private const float CellSize = 16f;

                private readonly float[] _aLo, _aHi, _pLo, _pHi, _margin;
                private readonly float[] _distLo, _distHi;
                private readonly float _worldLo, _worldHi;
                private readonly float _minAlong;
                private readonly int _cells;
                private readonly int[] _start, _items;

                public DepthTable(GrandTownLayout L, bool eastWest)
                {
                    int n = L.streets.Count + L.places.Count + L.schemeLots.Count + L.reworkSites.Count;
                    _aLo = new float[n]; _aHi = new float[n];
                    _pLo = new float[n]; _pHi = new float[n];
                    _margin = new float[n];
                    int k = 0;
                    for (int i = 0; i < L.streets.Count; i++) { AddRect(L.streets[i].rect, StreetClearance, eastWest, k++); }
                    for (int i = 0; i < L.places.Count; i++) { AddRect(L.places[i].rect, PlaceMargin, eastWest, k++); }
                    for (int i = 0; i < L.schemeLots.Count; i++) { AddRect(L.schemeLots[i].rect, SchemeMargin, eastWest, k++); }
                    for (int i = 0; i < L.reworkSites.Count; i++) { AddRect(L.reworkSites[i].rect, ReworkMargin, eastWest, k++); }
                    _distLo = new float[L.districts.Count];
                    _distHi = new float[L.districts.Count];
                    for (int i = 0; i < L.districts.Count; i++)
                    {
                        TownRect b = L.districts[i].bounds;
                        _distLo[i] = eastWest ? b.minZ : b.minX;
                        _distHi[i] = eastWest ? b.maxZ : b.maxX;
                    }
                    _worldLo = eastWest ? L.worldBounds.minZ : L.worldBounds.minX;
                    _worldHi = eastWest ? L.worldBounds.maxZ : L.worldBounds.maxX;
                    float alongMin = eastWest ? L.worldBounds.minX : L.worldBounds.minZ;
                    float alongMax = eastWest ? L.worldBounds.maxX : L.worldBounds.maxZ;
                    _minAlong = alongMin - ObstacleBoundsPad;
                    _cells = Math.Max(1, (int)Math.Ceiling((alongMax - alongMin + 2f * ObstacleBoundsPad) / CellSize) + 1);
                    int[] counts = new int[_cells + 1];
                    for (int i = 0; i < n; i++)
                    {
                        int c0 = Cell(_aLo[i] - DepthBandMax), c1 = Cell(_aHi[i]);
                        for (int c = c0; c <= c1; c++) counts[c]++;
                    }
                    _start = new int[_cells + 1];
                    int acc = 0;
                    for (int c = 0; c < _cells; c++) { _start[c] = acc; acc += counts[c]; }
                    _start[_cells] = acc;
                    _items = new int[acc];
                    int[] fill = new int[_cells];
                    for (int i = 0; i < n; i++)
                    {
                        int c0 = Cell(_aLo[i] - DepthBandMax), c1 = Cell(_aHi[i]);
                        for (int c = c0; c <= c1; c++)
                        {
                            _items[_start[c] + fill[c]] = i;
                            fill[c]++;
                        }
                    }
                }

                private void AddRect(TownRect r, float margin, bool eastWest, int i)
                {
                    if (eastWest)
                    {
                        _aLo[i] = r.minX; _aHi[i] = r.maxX;
                        _pLo[i] = r.minZ; _pHi[i] = r.maxZ;
                    }
                    else
                    {
                        _aLo[i] = r.minZ; _aHi[i] = r.maxZ;
                        _pLo[i] = r.minX; _pHi[i] = r.maxX;
                    }
                    _margin[i] = margin;
                }

                private int Cell(float along)
                {
                    int c = (int)Math.Floor((along - _minAlong) / CellSize);
                    return c < 0 ? 0 : (c >= _cells ? _cells - 1 : c);
                }

                // Free perpendicular depth before the district / world edge or any fixed obstacle
                // whose along-axis span overlaps (along0, along1), mirroring the original scan.
                public float Limit(int di, bool sideHigh, float along0, float along1,
                    float near, float maxReach, float minKeep)
                {
                    float best = maxReach;
                    float dLim = sideHigh ? _distHi[di] - near : near - _distLo[di];
                    if (dLim < best)
                    {
                        best = dLim;
                        if (best < minKeep) return best;
                    }
                    float wLim = sideHigh ? _worldHi - near : near - _worldLo;
                    if (wLim < best)
                    {
                        best = wLim;
                        if (best < minKeep) return best;
                    }
                    int c = Cell(along0);
                    int end = _start[c + 1];
                    for (int q = _start[c]; q < end; q++)
                    {
                        int i = _items[q];
                        if (_aHi[i] <= along0 + 1e-3f || _aLo[i] >= along1 - 1e-3f) continue;
                        float lim;
                        if (sideHigh)
                        {
                            if (_pHi[i] <= near) continue;
                            lim = _pLo[i] - _margin[i] - near;
                        }
                        else
                        {
                            if (_pLo[i] >= near) continue;
                            lim = near - (_pHi[i] + _margin[i]);
                        }
                        if (lim < best)
                        {
                            best = lim;
                            if (best < minKeep) return best;
                        }
                    }
                    return best;
                }
            }
        }

        // Street order: lowest unlock level first (the level-1 core grid claims its frontage rows
        // first); within a level north-south streets run first so their full-depth rows anchor the
        // block corners and the east-west rows fill the frontage left between them.
        private static int[] StreetOrder(GrandTownLayout L)
        {
            List<int> order = new List<int>();
            int maxLevel = 0;
            for (int i = 0; i < L.streets.Count; i++) if (L.streets[i].unlockLevel > maxLevel) maxLevel = L.streets[i].unlockLevel;
            for (int lvl = 1; lvl <= maxLevel; lvl++)
            {
                List<int> ew = new List<int>(), ns = new List<int>();
                for (int i = 0; i < L.streets.Count; i++)
                {
                    if (L.streets[i].unlockLevel != lvl) continue;
                    if (L.streets[i].eastWest) ew.Add(i); else ns.Add(i);
                }
                // North-south streets claim their frontage rows first (their rows run the full
                // block depth), then east-west rows fill the remaining frontage between them.
                for (int k = 0; k < ns.Count; k++) order.Add(ns[k]);
                for (int k = 0; k < ew.Count; k++) order.Add(ew[k]);
            }
            return order.ToArray();
        }

        // Per-district archetype mix (theme -> kind).
        private static TownLotKind PickKind(string theme, float r)
        {
            if (theme == "oldtown") return r < 0.58f ? TownLotKind.RowShop : (r < 0.86f ? TownLotKind.Townhouse : TownLotKind.Apartment);
            if (theme == "downtown") return r < 0.42f ? TownLotKind.RowShop : (r < 0.80f ? TownLotKind.Apartment : TownLotKind.Tower);
            if (theme == "motel") return r < 0.90f ? TownLotKind.House : TownLotKind.RowShop;
            if (theme == "waterfront") return r < 0.68f ? TownLotKind.Warehouse : TownLotKind.RowShop;
            if (theme == "industrial") return TownLotKind.Warehouse;
            if (theme == "suburb") return r < 0.94f ? TownLotKind.House : TownLotKind.Townhouse;
            if (theme == "financial") return r < 0.62f ? TownLotKind.Tower : TownLotKind.Apartment;
            return TownLotKind.RowShop;
        }

        private static int StoriesForKind(TownLotKind kind, string theme, float rnd)
        {
            switch (kind)
            {
                case TownLotKind.RowShop:
                    return (theme == "motel" || theme == "waterfront") ? 1 + (int)Math.Round(rnd * 1f) : 2 + (int)Math.Round(rnd * 2f);
                case TownLotKind.Townhouse: return 2 + (int)Math.Round(rnd * 1f);
                case TownLotKind.Apartment: return (theme == "financial" ? 6 : 4) + (int)Math.Round(rnd * 4f);
                case TownLotKind.Tower: return theme == "financial" ? 10 + (int)Math.Round(rnd * 12f) : 8 + (int)Math.Round(rnd * 4f);
                case TownLotKind.Warehouse: return 1 + (int)Math.Round(rnd * 2f);
                default: return 1 + (int)Math.Round(rnd * 1f);
            }
        }

        // Lot depth now runs from a per-kind shallow minimum (so shallow block strips such as the
        // 12 m band between North Street and Commerce Row get built out instead of skipped) up to
        // the existing deep maximum. Depth is clamped to the free strip available to the next
        // street margin / district edge / place / scheme lot / rework site.
        private static void KindDims(TownLotKind kind, float hW, float hD, out float width, out float depth, out float minWidth, out float maxWidth)
        {
            switch (kind)
            {
                case TownLotKind.RowShop: width = 11f + hW * 6f; depth = 9f + hD * 11f; minWidth = 11f; maxWidth = 17f; break;
                case TownLotKind.Townhouse: width = 10f + hW * 4f; depth = 9f + hD * 7f; minWidth = 10f; maxWidth = 15f; break;
                case TownLotKind.Apartment: width = 13f + hW * 8f; depth = 10f + hD * 14f; minWidth = 13f; maxWidth = 22f; break;
                case TownLotKind.Tower: width = 20f + hW * 8f; depth = 12f + hD * 14f; minWidth = 20f; maxWidth = 30f; break;
                case TownLotKind.Warehouse: width = 16f + hW * 12f; depth = 10f + hD * 14f; minWidth = 16f; maxWidth = 30f; break;
                default: width = 11f + hW * 4.5f; depth = 8f + hD * 6f; minWidth = 11f; maxWidth = 15.5f; break;
            }
        }

        // Shallowest lot of each kind (metres). A frontage strip with at least this much free
        // depth gets a building lot (clamped to the available strip) instead of being skipped.
        private static float MinDepthForKind(TownLotKind kind)
        {
            switch (kind)
            {
                case TownLotKind.RowShop: return 9f;
                case TownLotKind.Townhouse: return 9f;
                case TownLotKind.Apartment: return 10f;
                case TownLotKind.Tower: return 12f;
                case TownLotKind.Warehouse: return 10f;
                default: return 8f;
            }
        }

        private static float MaxDepthForKind(TownLotKind kind)
        {
            switch (kind)
            {
                case TownLotKind.RowShop: return 20f;
                case TownLotKind.Townhouse: return 16f;
                case TownLotKind.Apartment: return 24f;
                case TownLotKind.Tower: return 26f;
                case TownLotKind.Warehouse: return 24f;
                default: return 14f;
            }
        }

        // Distance from `near` along the perpendicular away from the street until a blocking
        // interval [blockerLo, blockerHi] + margin is reached. float.MaxValue when the blocker
        // lies behind the street (on the other side of the frontage row).
        private static float PerpLimit(float near, bool sideHigh, float blockerLo, float blockerHi, float margin)
        {
            if (sideHigh)
            {
                if (blockerHi <= near) return float.MaxValue;
                return blockerLo - margin - near;
            }
            if (blockerLo >= near) return float.MaxValue;
            return near - (blockerHi + margin);
        }

        // Free depth available to a lot whose near edge is `near`, spanning along0..along1 along
        // the street, before it hits the next street margin (StreetClearance, same as Fits), the district or
        // world edge, a place, a scheme lot or a rework site.
        // Callers only use an exact value when it is at least minKeep (a shallower strip is rejected
        // outright), so the scan stops as soon as the free depth drops below minKeep.
        private const float DepthRejectBelow = LadderMin - 1e-3f;

        private static float AvailableDepth(GrandTownLayout L, LotGrid grid, PlanIndex index, int di, StreetSpec s, bool sideHigh,
            float along0, float along1, float near, float maxReach, float minKeep)
        {
            float best = index.StaticDepth(s.eastWest, di, sideHigh, along0, along1, near, maxReach, minKeep);
            if (best < minKeep) return best;
            // already placed buildings (incl. this street's earlier lots and earlier row lots)
            if (best > 0f)
            {
                float reach = best < float.MaxValue ? best : 64f;
                float blim = grid.PerpLimitInBand(s.eastWest, sideHigh, near, along0, along1, reach + 1f, BuildingGap);
                if (blim < best) best = blim;
            }
            return best;
        }

        // Shallow theme fallback when the hashed archetype's minimum depth does not fit the strip.
        private static TownLotKind PickKindForAvail(string theme, TownLotKind preferred, float avail)
        {
            if (MinDepthForKind(preferred) <= avail) return preferred;
            switch (theme)
            {
                case "oldtown": return avail >= 9f ? TownLotKind.Townhouse : preferred;
                case "downtown":
                    if (avail >= 10f) return TownLotKind.Apartment;
                    if (avail >= 9f) return TownLotKind.RowShop;
                    return preferred;
                case "motel": return avail >= 8f ? TownLotKind.House : preferred;
                case "waterfront": return avail >= 9f ? TownLotKind.RowShop : preferred;
                case "industrial": return preferred;
                case "suburb": return avail >= 8f ? TownLotKind.House : preferred;
                case "financial": return avail >= 10f ? TownLotKind.Apartment : preferred;
            }
            return preferred;
        }

        // Narrowest archetype allowed in a theme (fills leftover slots too slim for the run's kind).
        private static TownLotKind NarrowKind(string theme)
        {
            switch (theme)
            {
                case "suburb": return TownLotKind.Townhouse;
                case "financial": return TownLotKind.Apartment;
                case "industrial": return TownLotKind.Warehouse;
                default: return TownLotKind.RowShop;
            }
        }

        private static float MinWidthForKind(TownLotKind kind)
        {
            switch (kind)
            {
                case TownLotKind.Apartment: return 12f;
                case TownLotKind.Tower: return 18f;
                case TownLotKind.Warehouse: return 14f;
                case TownLotKind.House: return 9f;
                default: return 7f;
            }
        }

        // Hash slot accessor: bit-mixes (along tenths, street/side/row key, mix) per attribute.
        private static float HashFor(int alongTenths, int key, int mix, int slot)
        {
            return Hash01(alongTenths, key, mix + 1 + slot * 17);
        }

        // Lot rect for a row running along the street: near is the edge facing the street,
        // depth extends away from the street (+perp on the high side, -perp on the low side).
        private static TownRect LotRect(StreetSpec s, bool sideHigh, float along0, float along1, float near, float depth)
        {
            float far = sideHigh ? near + depth : near - depth;
            float lo = Math.Min(near, far), hi = Math.Max(near, far);
            if (s.eastWest) return new TownRect(along0, lo, along1, hi);
            return new TownRect(lo, along0, hi, along1);
        }

        private static float NearEdge(StreetSpec s, bool sideHigh, float clearance)
        {
            return sideHigh ? s.centerCoord + s.width * 0.5f + clearance : s.centerCoord - s.width * 0.5f - clearance;
        }

        private static bool Fits(GrandTownLayout L, LotGrid grid, PlanIndex index, TownRect r, out int districtIndex)
        {
            bool hardRejected;
            return FitsChecked(L, grid, index, r, out districtIndex, out hardRejected);
        }

        // Same predicate as Fits; hardRejected reports that the rect hits the world edge, a street,
        // place, scheme lot, rework site or an already placed lot (as opposed to a district lookup
        // miss). A wider rect with the same anchor contains the narrower rect, so a hard rejection
        // of the narrowest candidate rejects every wider one too.
        private static bool FitsChecked(GrandTownLayout L, LotGrid grid, PlanIndex index, TownRect r, out int districtIndex, out bool hardRejected)
        {
            districtIndex = -1;
            hardRejected = false;
            if (r.minX < L.worldBounds.minX || r.maxX > L.worldBounds.maxX
                || r.minZ < L.worldBounds.minZ || r.maxZ > L.worldBounds.maxZ) { hardRejected = true; return false; }
            if (index.OverlapsBlocked(r)) { hardRejected = true; return false; }
            if (grid.Overlaps(r, BuildingGap)) { hardRejected = true; return false; }
            int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
            if (di < 0) return false;
            // The whole footprint must sit inside one district (a lot may touch its district edge so
            // that lots on both sides of a shared district boundary meet at a party wall).
            if (!InsideDistrict(L, di, r)) return false;
            districtIndex = di;
            return true;
        }

        private static bool InsideDistrict(GrandTownLayout L, int di, TownRect r)
        {
            if (di < 0 || di >= L.districts.Count) return false;
            TownRect b = L.districts[di].bounds;
            const float e = 1e-3f;
            return r.minX >= b.minX - e && r.maxX <= b.maxX + e && r.minZ >= b.minZ - e && r.maxZ <= b.maxZ + e;
        }

        private static TownBuildingLot PlaceLot(GrandTownLayout L, LotGrid grid, ref int houseCounter, StreetSpec s, int si,
            bool sideHigh, TownLotKind kind, float along0, float along1, float near, float depth,
            int rowIndex, int di, string theme, int stories, float neonHash, float colorHash, int mix)
        {
            TownRect r = LotRect(s, sideHigh, along0, along1, near, depth);
            float yaw;
            if (s.eastWest) yaw = sideHigh ? 180f : 0f;
            else yaw = sideHigh ? 270f : 90f;
            return PlaceLotAt(L, grid, ref houseCounter, r, yaw, kind, rowIndex, di, theme, stories, neonHash, colorHash, mix);
        }

        private static TownBuildingLot PlaceLotAt(GrandTownLayout L, LotGrid grid, ref int houseCounter, TownRect r, float yaw,
            TownLotKind kind, int rowIndex, int di, string theme, int stories, float neonHash, float colorHash, int mix)
        {
            TownBuildingLot b = new TownBuildingLot();
            b.rect = r;
            b.kind = kind;
            b.districtIndex = di;
            b.unlockLevel = L.districts[di].unlockLevel;
            b.themeId = theme;
            b.stories = stories;
            b.rowIndex = rowIndex;
            b.isInfill = false;               // v3: no infill slivers; every lot is a frontage or back-fill row lot
            b.houseKey = 0;
            if (kind == TownLotKind.House)
            {
                houseCounter++;
                int hk = ((houseCounter * 17 + (mix & (HouseKeyCount - 1))) % HouseKeyCount) + 1;
                b.houseKey = hk;
                b.height = HouseBaseHeight + (hk % 3) * HouseHeightStep;
            }
            else
            {
                b.height = stories * FloorHeight + RoofParapet;
            }
            bool commercial = kind == TownLotKind.RowShop || kind == TownLotKind.Apartment || kind == TownLotKind.Tower;
            b.hasNeon = commercial && neonHash < NeonChance;
            b.colorVariant = (int)(colorHash * 6f) % 6;
            b.yaw = yaw;
            b.f1Value = F1CityGenerator.SampleF1(r.CenterX, r.CenterZ, 30f, mix);
            L.buildings.Add(b);
            grid.Add(r);
            return b;
        }

        // Tries one candidate lot at along position p with width tw: clamps the depth to the free
        // strip (swallowing a leftover sliver that could not hold a back row) and validates with
        // the shared Fits invariants.
        private static float MaxWidthForKind(TownLotKind kind)
        {
            switch (kind)
            {
                case TownLotKind.Apartment: return 20f;
                case TownLotKind.Tower: return 26f;
                case TownLotKind.Warehouse: return 26f;
                case TownLotKind.House: return 12f;
                case TownLotKind.Townhouse: return 10f;
                default: return 13f;
            }
        }

        // ---- Clean row generator: party walls, uniform row depths, ladder depth steps ----------
        // Row depth ladder (metres): 9.0, 11.6, 14.2, 16.8, 19.4, 22.0, ... Every frontage row uses
        // one uniform depth chosen from (or snapped onto) this ladder, so neighbouring lots share
        // flat party walls; when a row is forced shallower by a pocket court it attaches exactly to
        // the court edge. Depth steps are >= 2.6 m (> 2.4 m passage) so two lots of different depth
        // are never separated by a sliver.
        private const float LadderMin = 9f;
        private const float LadderStep = 2.6f;
        private const float BackMaxDepth = 22f;

        private static float LadderFloor(float raw)
        {
            if (raw < LadderMin - 1e-3f) return 0f;
            int k = (int)Math.Floor((raw - LadderMin + 1e-3f) / LadderStep);
            return LadderMin + k * LadderStep;
        }

        private static float ThemeDepthCap(string theme)
        {
            switch (theme)
            {
                case "oldtown": return LadderMin + LadderStep;        // 11.6
                case "downtown": return LadderMin + 2f * LadderStep;  // 14.2
                case "motel": return LadderMin;                       // 9.0
                case "waterfront": return LadderMin + 2f * LadderStep;
                case "industrial": return LadderMin + 3f * LadderStep;
                case "suburb": return LadderMin;
                case "financial": return LadderMin + 3f * LadderStep;
                default: return LadderMin + LadderStep;
            }
        }

        private static bool TryFitFixed(GrandTownLayout L, LotGrid grid, PlanIndex index, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float tw, float d, out int di)
        {
            TownRect r = LotRect(s, sideHigh, p, p + tw, near, d);
            if (!Fits(L, grid, index, r, out di)) return false;
            return di == sampleDi;
        }

        // Fits one fixed-depth lot at along position p inside [p, alongLimit]: shrinks the width in
        // 0.5 m steps down to the kind's minimum, then grows it (up to max width + 8 m) to swallow
        // any remainder too narrow for another lot. The grown end is refined by bisection so the
        // lot attaches exactly to the next obstacle (party wall / street margin), no slivers.
        private static bool FitAlongFixed(GrandTownLayout L, LotGrid grid, PlanIndex index, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float w, float d, TownLotKind kind, float alongLimit, SnapLine[] snapLines,
            out float useW, out int useDi)
        {
            useW = 0f; useDi = -1;
            float minW = MinWidthForKind(kind);
            float cap = alongLimit - p;
            if (cap < minW - 1e-3f) return false;
            if (w > cap) w = cap;
            // Fast reject for probes that hit an obstacle: the shrink loop below can only succeed
            // at widths >= minW - 1e-3, and every such candidate contains this slightly narrower rect.
            int fastDi;
            bool hard;
            if (!FitsChecked(L, grid, index, LotRect(s, sideHigh, p, p + minW - 2e-3f, near, d), out fastDi, out hard) && hard) return false;
            float baseW = -1f; int baseDi = -1;
            for (float tw = w; tw >= minW - 1e-3f; tw -= 0.5f)
            {
                int di;
                if (TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, tw, d, out di))
                {
                    baseW = tw; baseDi = di;
                    break;
                }
            }
            if (baseW < 0f)
            {
                int diMin;
                if (TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, minW, d, out diMin)) { baseW = minW; baseDi = diMin; }
                else return false;
            }
            float growMax = Math.Min(Math.Min(MaxWidthForKind(kind) + 8f, baseW + 24f), cap);
            float fitMax = baseW; int fitDi = baseDi;
            for (float g = baseW + 0.5f; g <= growMax + 1e-3f; g += 0.5f)
            {
                float gg = g > growMax ? growMax : g;
                int gdi;
                if (!TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, gg, d, out gdi)) break;
                fitMax = gg; fitDi = gdi;
            }
            if (fitMax < growMax - 1e-4f)
            {
                float lo = fitMax;
                float hi = Math.Min(fitMax + 0.5f, growMax);
                for (int it = 0; it < 14; it++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (mid <= lo + 1e-5f) break;
                    int gdi;
                    if (TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, mid, d, out gdi))
                    {
                        lo = mid; fitMax = mid; fitDi = gdi;
                    }
                    else hi = mid;
                }
            }
            float use; int useD; bool grown; bool cappedByGrowMax = fitMax >= growMax - 1e-4f;
            if (fitMax - baseW >= minW + BuildingGap)
            {
                use = baseW; useD = baseDi; grown = false;
            }
            else
            {
                use = fitMax; useD = fitDi; grown = true;
            }
            // Party-line lattice: end the lot on the shared 2.5 m lattice so parallel rows meet at
            // the same party lines (off-lattice ends attach to perpendicular row far lines instead).
            float e = p + use;
            float eLo = LatticeFloor(e);
            if (!grown)
            {
                int ldi;
                float wLo = eLo - p;
                if (wLo >= minW - 1e-3f && wLo > 0.05f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, wLo, d, out ldi)) { use = wLo; useD = ldi; }
                else
                {
                    float wHi = eLo + LatticeStep - p;
                    if (wHi <= growMax + 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, wHi, d, out ldi)) { use = wHi; useD = ldi; }
                }
            }
            else if (cappedByGrowMax)
            {
                // largest allowed width: land on the lattice like a regular interior lot
                int ldi;
                float wLo = eLo - p;
                if (e - eLo > 0.05f && wLo >= minW - 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, wLo, d, out ldi)) { use = wLo; useD = ldi; }
            }
            // (A lot grown to a street margin / place / court edge keeps that exact edge: shortening
            // it to the lattice would uncover the strip right behind the frontage line.)
            float snapped = SnapRowEnd(L, grid, index, sampleDi, s, sideHigh, p, near, d, kind, use, growMax, minW, alongLimit, snapLines);
            if (Math.Abs(snapped - use) > 1e-6f)
            {
                int snapDi;
                if (TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, snapped, d, out snapDi)) { use = snapped; useD = snapDi; }
            }
            useW = use; useDi = useD;
            return true;
        }

        // Keeps a lot boundary out of the forbidden band (line + 0.05 .. line + 2.4) behind every
        // perpendicular row's far edge, so a lot edge either attaches to the perpendicular row or
        // leaves a real passage (>= 2.4 m) -- never a 0.1-2.4 m corner offset sliver.
        private struct SnapLine
        {
            public float line, from, to;
            public byte kind;      // 0 = perpendicular row far line (full street span), 1 = footprint edge (behind-zone only), 2 = district edge (hard)
        }

        // Party-line lattice: all lot boundaries snap to 3 + 2.5 k (k integer), the street-start
        // grid every street shares (all street starts are multiples of 10 m). Two lot boundaries
        // on the lattice are therefore either identical (attached) or >= 2.5 m apart (a passage).
        private const float LatticeStep = 2.5f;
        private const float LatticeOrigin = CornerClearance;

        private static float LatticeFloor(float v)
        {
            return LatticeOrigin + LatticeStep * (float)Math.Floor((v - LatticeOrigin) / LatticeStep + 1e-4f);
        }

        private static float LatticeCeil(float v)
        {
            return LatticeOrigin + LatticeStep * (float)Math.Ceiling((v - LatticeOrigin) / LatticeStep - 1e-4f);
        }

        private static bool TrySnapToLine(GrandTownLayout L, LotGrid grid, PlanIndex index, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float d, float useW, float growMax, float minW, float alongLimit, float line, out float result)
        {
            result = useW;
            if (line <= p + 0.05f) return false;
            float e = p + useW;
            int di;
            if (e <= line + 0.05f || e >= line + 2.4f)
            {
                // end stops just short of the line: close the band by extending to it or backing off
                if (line - e <= 0.05f || line - e >= 2.4f) return false;
                float wExt = line - p;
                if (wExt <= growMax + 1e-3f && line <= alongLimit + 1e-3f
                    && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, wExt, d, out di)) { result = wExt; return true; }
                float wSh = line - 2.45f - p;
                if (wSh >= minW - 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, wSh, d, out di)) { result = wSh; return true; }
                return false;
            }
            float w1 = line - p;
            if (w1 >= minW - 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w1, d, out di)) { result = w1; return true; }
            float w2 = line + 2.45f - p;
            if (w2 <= growMax + 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w2, d, out di)) { result = w2; return true; }
            float w3 = line - 2.45f - p;
            if (w3 >= minW - 1e-3f && TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w3, d, out di)) { result = w3; return true; }
            return false;
        }

        private static float SnapRowEnd(GrandTownLayout L, LotGrid grid, PlanIndex index, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float d, TownLotKind kind, float useW, float growMax, float minW, float alongLimit, SnapLine[] snapLines)
        {
            float e = p + useW;
            float perpLo = sideHigh ? near : near - d;
            float perpHi = sideHigh ? near + d : near;
            float best = useW;
            float bestDist = 2.4f;
            bool found = false;
            if (snapLines != null)
            {
                float zoneLo = sideHigh ? perpLo : perpLo - BackMaxDepth;
                float zoneHi = sideHigh ? perpHi + BackMaxDepth : perpHi;
                // A lot end that already sits on a hard district edge is attached to it: never snap
                // it back to a softer alignment line (that would open a 0.1-2.4 m sliver).
                for (int k = 0; k < snapLines.Length; k++)
                {
                    if (snapLines[k].kind != 2) continue;
                    if (snapLines[k].to <= perpLo + 0.05f || snapLines[k].from >= perpHi - 0.05f) continue;
                    float dEdge = Math.Abs(snapLines[k].line - e);
                    if (dEdge <= 0.05f && snapLines[k].line >= p + 0.05f) return useW;
                }
                // Hard district edges first: attach to the district boundary when the lot end is
                // within the forbidden band of it, so no softer alignment line can leave a gap.
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int k = 0; k < snapLines.Length; k++)
                    {
                        bool hard = snapLines[k].kind == 2;
                        if ((pass == 0) != hard) continue;
                        float sLo = snapLines[k].kind == 1 ? zoneLo : perpLo;
                        float sHi = snapLines[k].kind == 1 ? zoneHi : perpHi;
                        if (snapLines[k].to <= sLo + 0.05f || snapLines[k].from >= sHi - 0.05f) continue;
                        float line = snapLines[k].line;
                        float dist = Math.Abs(line - e);
                        if (dist >= bestDist || dist <= 0.05f) continue;
                        if (line <= p + 0.05f) continue;
                        float res;
                        if (TrySnapToLine(L, grid, index, sampleDi, s, sideHigh, p, near, d, useW, growMax, minW, alongLimit, line, out res))
                        {
                            best = res; bestDist = dist; found = true;
                            if (hard) return best;
                        }
                    }
                }
            }
            // Neighbouring parallel rows (touching this row's depth band) share lot boundaries:
            // align with their edges so back-to-back walls meet at the same party lines.
            bool ew = s.eastWest;
            for (int i = 0; i < L.buildings.Count; i++)
            {
                TownBuildingLot b = L.buildings[i];
                if ((b.yaw == 0f || b.yaw == 180f) != ew) continue;
                float bLo = ew ? b.rect.minZ : b.rect.minX, bHi = ew ? b.rect.maxZ : b.rect.maxX;
                if (bHi < perpLo - 0.05f || bLo > perpHi + 0.05f) continue;
                for (int sside = 0; sside < 2; sside++)
                {
                    float line = ew ? (sside == 0 ? b.rect.minX : b.rect.maxX) : (sside == 0 ? b.rect.minZ : b.rect.maxZ);
                    float dist = Math.Abs(line - e);
                    if (dist >= bestDist || dist <= 0.05f) continue;
                    if (line <= p + 0.05f) continue;
                    float res;
                    if (TrySnapToLine(L, grid, index, sampleDi, s, sideHigh, p, near, d, useW, growMax, minW, alongLimit, line, out res))
                    {
                        best = res; bestDist = dist; found = true;
                    }
                }
            }
            return found ? best : useW;
        }

        // Precomputes one uniform depth per street side, in placement order. Earlier rows and the
        // reserved pocket courts are laid into a slab grid so later sides see them as blockers.
        // The depth is capped per theme and snapped to the ladder; when a pocket court (or an
        // earlier row across the block) leaves less than the cap, the row attaches to it exactly.
        private static float[] ComputeRowDepths(GrandTownLayout L, int[] order, PlanIndex index)
        {
            float[] depth = new float[L.streets.Count * 2];
            LotGrid slab = new LotGrid(L.worldBounds);
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownRect r = L.pocketLots[i].rect;
                slab.Add(new TownRect(r.minX - PocketGridInset, r.minZ - PocketGridInset, r.maxX + PocketGridInset, r.maxZ + PocketGridInset));
            }
            for (int oi = 0; oi < order.Length; oi++)
            {
                int si = order[oi];
                StreetSpec s = L.streets[si];
                for (int side = 0; side < 2; side++)
                {
                    bool sideHigh = side == 1;
                    float near = NearEdge(s, sideHigh, StreetClearance);
                    float start = s.from + CornerClearance, end = s.to - CornerClearance;
                    float cap = float.MaxValue, minAvail = float.MaxValue;
                    for (float q = start; q + 8f <= end; q += 1f)
                    {
                        float sx = s.eastWest ? q + 4f : near + (sideHigh ? 3f : -3f);
                        float sz = s.eastWest ? near + (sideHigh ? 3f : -3f) : q + 4f;
                        int di = L.DistrictAtPoint(sx, sz);
                        if (di < 0) continue;
                        float c = ThemeDepthCap(L.districts[di].themeId);
                        if (c < cap) cap = c;
                        float av = AvailableDepth(L, slab, index, di, s, sideHigh, q, q + 8f, near, 64f, DepthRejectBelow);
                        if (av < LadderMin - 1e-3f) continue;
                        if (av < minAvail) minAvail = av;
                    }
                    float d = 0f;
                    if (cap < float.MaxValue && minAvail < float.MaxValue)
                    {
                        if (minAvail <= cap + 1e-3f)
                        {
                            d = minAvail;                             // attach exactly to pocket court / earlier row
                            if (d > BackMaxDepth) d = LadderFloor(d - 2.45f);   // keep within kind depth budgets
                        }
                        else
                        {
                            d = LadderFloor(cap);
                            float rem = minAvail - d;
                            if (rem > 0.05f && rem < 2.4f)
                            {
                                // attaching back-to-back to the opposite row beats a 0.1-2.4 m slot
                                if (minAvail <= BackMaxDepth) d = minAvail;
                                else d = LadderFloor(minAvail - 2.45f);
                            }
                            else if (rem >= 2.4f && rem < LadderMin - 1e-3f && minAvail <= BackMaxDepth)
                            {
                                // leftover strip too narrow for any row: let this row reach the far
                                // line (street margin / opposite row) so no unusable strip is left
                                d = minAvail;
                            }
                        }
                    }
                    depth[si * 2 + side] = d;
                    if (d > 0f)
                    {
                        TownRect slabRect = s.eastWest
                            ? new TownRect(s.from, sideHigh ? near : near - d, s.to, sideHigh ? near + d : near)
                            : new TownRect(sideHigh ? near : near - d, s.from, sideHigh ? near + d : near, s.to);
                        slab.Add(slabRect);
                    }
                }
            }
            return depth;
        }

        // Frontage row along one street side: every lot has the same depth d (uniform wall), lots
        // attach along the street and the archetype is hashed per coarse run bucket (calm runs).
        private static void FillFrontageRow(GrandTownLayout L, LotGrid grid, PlanIndex index, ref int houseCounter, StreetSpec s, int si,
            bool sideHigh, float d, int mix, SnapLine[] snapLines, List<TownBuildingLot> outLots)
        {
            if (d < LadderMin - 1e-3f) return;
            float near = NearEdge(s, sideHigh, StreetClearance);
            float p = s.from + CornerClearance;
            float end = s.to - CornerClearance;
            int key = si * 2 + (sideHigh ? 1 : 0);
            int rowIndex = 0;
            float samplePerp = near + (sideHigh ? 3f : -3f);
            while (p < end)
            {
                float sx = s.eastWest ? p : samplePerp;
                float sz = s.eastWest ? samplePerp : p;
                int sampleDi = L.DistrictAtPoint(sx, sz);
                if (sampleDi < 0) { p += ProbeStep; continue; }
                int ai = (int)Math.Round(p * 10f);
                string theme = L.districts[sampleDi].themeId;
                // Archetype is hashed per coarse run bucket along the street so neighbouring lots
                // repeat the same kind in calm runs instead of alternating every lot.
                float rk = HashFor((int)Math.Floor(p / KindRunLength), key, mix, 5);
                TownLotKind kind = PickKind(theme, rk);
                kind = PickKindForAvail(theme, kind, d);
                if (MinDepthForKind(kind) > d + 1e-3f) { p += ProbeStep; continue; }
                float w, dd, minW, maxW;
                KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out dd, out minW, out maxW);
                if (p + w > end)
                {
                    if (end - p >= minW) w = end - p; else break;
                }
                float useW; int di;
                if (!FitAlongFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w, d, kind, end, snapLines, out useW, out di))
                {
                    // slot too slim for the run's archetype: fall back to the theme's narrow kind
                    TownLotKind nk = NarrowKind(theme);
                    if (nk == kind || MinDepthForKind(nk) > d + 1e-3f) { p += ProbeStep; continue; }
                    float nW, nD, nMin, nMax;
                    KindDims(nk, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out nW, out nD, out nMin, out nMax);
                    if (p + nW > end) { if (end - p >= nMin || end - p >= MinWidthForKind(nk)) nW = end - p; else break; }
                    if (!FitAlongFixed(L, grid, index, sampleDi, s, sideHigh, p, near, nW, d, nk, end, snapLines, out useW, out di))
                    {
                        p += ProbeStep; continue;
                    }
                    kind = nk;
                }
                int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + useW, near, d,
                    rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                outLots.Add(lot);
                rowIndex++;
                p += useW;
            }
        }

        // Depth of a back-fill row from the free strip S behind the frontage row: fills the strip
        // exactly (attaching to the opposite row) when S fits a single row, otherwise steps down
        // the ladder so the next back row still fills exactly; kind-independent so the whole row
        // keeps one flat back wall.
        private static float BackDepth(float avail)
        {
            if (avail < LadderMin - 1e-3f) return 0f;
            if (avail <= BackMaxDepth + 1e-3f) return avail;
            for (int k = 5; k >= 0; k--)
            {
                float d = LadderMin + k * LadderStep;
                if (d > BackMaxDepth + 1e-3f) continue;
                float rem = avail - d;
                if (rem <= 0.05f || (rem >= LadderMin - 1e-3f && rem <= BackMaxDepth + 0.45f)) return d;
            }
            return BackMaxDepth;
        }

        // Depth snap: keeps a lot's far wall out of the forbidden band (0.05..2.4 m) short of a
        // perpendicular building's facing wall. Attaches exactly when the kind's depth budget allows
        // (max depth + 8 m, the plan's widening allowance), else leaves a real >= 2.45 m passage.
        private static float SnapDepthToNeighbours(GrandTownLayout L, bool ew, bool sideHigh,
            float p, float near, float useW, float d, TownLotKind kind, out bool changed)
        {
            changed = false;
            float minD = MinDepthForKind(kind);
            float maxD = MaxDepthForKind(kind) + 8f;
            float a0 = p, a1 = p + useW;
            for (int pass = 0; pass < 4; pass++)
            {
                float f = sideHigh ? near + d : near - d;
                bool hit = false;
                for (int i = 0; i < L.buildings.Count; i++)
                {
                    TownBuildingLot b = L.buildings[i];
                    bool bIsEW = b.yaw == 0f || b.yaw == 180f;
                    if (bIsEW == ew) continue;
                    float bAlo = ew ? b.rect.minX : b.rect.minZ, bAhi = ew ? b.rect.maxX : b.rect.maxZ;
                    if (bAhi <= a0 - 0.06f || bAlo >= a1 + 0.06f) continue;
                    float bLo = ew ? b.rect.minZ : b.rect.minX, bHi = ew ? b.rect.maxZ : b.rect.maxX;
                    float nb;
                    if (sideHigh)
                    {
                        if (bLo <= near + 1e-3f) continue;
                        nb = bLo;
                    }
                    else
                    {
                        if (bHi >= near - 1e-3f) continue;
                        nb = bHi;
                    }
                    float gap = sideHigh ? nb - f : f - nb;
                    if (gap <= 0.05f || gap >= 2.4f) continue;
                    float dAtt = sideHigh ? nb - near : near - nb;
                    // only snap when it keeps the flat row wall: same depth, or a >= 2.4 m step
                    if (Math.Abs(dAtt - d) >= 2.4f && dAtt >= minD - 1e-3f && dAtt <= maxD + 1e-3f) { d = dAtt; hit = true; changed = true; break; }
                    float dPass = sideHigh ? (nb - 2.45f) - near : near - (nb + 2.45f);
                    if (Math.Abs(dPass - d) >= 2.4f - 1e-3f && dPass >= minD - 1e-3f) { d = dPass; hit = true; changed = true; break; }
                }
                if (!hit) break;
            }
            return d;
        }

        // Back-fill rows behind the frontage lots: each back lot sits in its parent's span, attaches
        // to the parent row (BackGap 0) and fills the free strip depth exactly (attaching to the
        // opposite row) when the strip is within the kind's depth budget. Up to MaxRows rows.
        private static void PlaceBackRows(GrandTownLayout L, LotGrid grid, PlanIndex index, ref int houseCounter, StreetSpec s, int si,
            bool sideHigh, List<TownBuildingLot> parents, int mix, SnapLine[] snapLines)
        {
            int row = 2;
            while (row <= MaxRows && parents.Count > 0)
            {
                List<TownBuildingLot> next = new List<TownBuildingLot>();
                int rowIndex = 0;
                int key = si * 2 + (sideHigh ? 1 : 0) + row * 131;
                float samplePerpOff = sideHigh ? 2f : -2f;
                for (int pi = 0; pi < parents.Count; pi++)
                {
                    TownBuildingLot par = parents[pi];
                    float p = s.eastWest ? par.rect.minX : par.rect.minZ;
                    float pend = s.eastWest ? par.rect.maxX : par.rect.maxZ;
                    float parFar = sideHigh
                        ? (s.eastWest ? par.rect.maxZ : par.rect.maxX)
                        : (s.eastWest ? par.rect.minZ : par.rect.minX);
                    float near = sideHigh ? parFar + BackGap : parFar - BackGap;
                    float samplePerp = near + samplePerpOff;
                    while (p < pend - 1e-3f)
                    {
                        float sx = s.eastWest ? p : samplePerp;
                        float sz = s.eastWest ? samplePerp : p;
                        int sampleDi = L.DistrictAtPoint(sx, sz);
                        if (sampleDi < 0) { p += ProbeStep; continue; }
                        int ai = (int)Math.Round(p * 10f);
                        string theme = L.districts[sampleDi].themeId;
                        float rk = HashFor((int)Math.Floor(p / KindRunLength), key, mix, 5);
                        TownLotKind kind = PickKind(theme, rk);
                        float slot = pend - p;
                        if (slot < MinWidthForKind(kind) - 1e-3f)
                        {
                            TownLotKind nk = NarrowKind(theme);
                            if (nk != kind && MinDepthForKind(nk) <= 9f) kind = nk;
                            else kind = PickKindForAvail(theme, kind, 9f);
                            if (slot < MinWidthForKind(kind) - 1e-3f) { p += ProbeStep; continue; }
                        }
                        if (MinDepthForKind(kind) > 9f)
                        {
                            kind = PickKindForAvail(theme, kind, 9f);
                        }
                        float w, dd, minW, maxW;
                        KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out dd, out minW, out maxW);
                        if (p + w > pend) w = slot < minW ? minW : slot;
                        if (p + w > pend && p + w > pend + 1e-3f) { p += ProbeStep; continue; }
                        float probeW = Math.Min(w, 8f);
                        float minDepth = MinDepthForKind(kind);
                        float minKeep = minDepth - 1e-3f;
                        if (minKeep < DepthRejectBelow) minKeep = DepthRejectBelow;
                        float avail = AvailableDepth(L, grid, index, sampleDi, s, sideHigh, p, p + probeW, near, 64f, minKeep);
                        float d = BackDepth(avail);
                        if (d < MinDepthForKind(kind) - 1e-3f) { p += ProbeStep; continue; }
                        float useW; int di;
                        if (!FitAlongFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w, d, kind, pend, snapLines, out useW, out di))
                        {
                            p += ProbeStep; continue;
                        }
                        float dBefore = d;
                        bool snapped;
                        float dSnap = SnapDepthToNeighbours(L, s.eastWest, sideHigh, p, near, useW, d, kind, out snapped);
                        if (snapped)
                        {
                            int sdi;
                            float sW;
                            if (TryFitFixed(L, grid, index, sampleDi, s, sideHigh, p, near, useW, dSnap, out sdi)) { d = dSnap; di = sdi; }
                            else if (FitAlongFixed(L, grid, index, sampleDi, s, sideHigh, p, near, w, dSnap, kind, pend, snapLines, out sW, out sdi))
                            {
                                d = dSnap; useW = sW; di = sdi;
                            }
                            else d = dBefore;
                        }
                        int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                        TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + useW, near, d,
                            rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                        next.Add(lot);
                        rowIndex++;
                        p += useW;
                    }
                }
                parents = next;
                row++;
            }
        }

        private static void AddRectEdgeLines(List<SnapLine> nsLines, List<SnapLine> ewLines, float x0, float z0, float x1, float z1)
        {
            SnapLine a, b, c, d;
            a.line = x0; a.from = z0; a.to = z1; a.kind = 1; nsLines.Add(a);
            b.line = x1; b.from = z0; b.to = z1; b.kind = 1; nsLines.Add(b);
            c.line = z0; c.from = x0; c.to = x1; c.kind = 1; ewLines.Add(c);
            d.line = z1; d.from = x0; d.to = x1; d.kind = 1; ewLines.Add(d);
        }

        private static SnapLine[] SortedLines(List<SnapLine> list)
        {
            list.Sort(delegate(SnapLine a, SnapLine b) { return a.line.CompareTo(b.line); });
            return list.ToArray();
        }

        private static void BuildFillers(GrandTownLayout L, LotGrid grid, int mix, ref int houseCounter)
        {
            int[] order = StreetOrder(L);
            PlanIndex index = new PlanIndex(L);
            float[] rowDepth = ComputeRowDepths(L, order, index);
            // Far-edge lines of the east-west rows (z) and north-south rows (x): a row running the
            // other way snaps its lot boundaries clear of these lines (no corner-offset slivers).
            List<SnapLine> ewLineList = new List<SnapLine>(), nsLineList = new List<SnapLine>();
            for (int si = 0; si < L.streets.Count; si++)
            {
                for (int side = 0; side < 2; side++)
                {
                    float dpt = rowDepth[si * 2 + side];
                    if (dpt <= 0f) continue;
                    StreetSpec st = L.streets[si];
                    float nr = NearEdge(st, side == 1, StreetClearance);
                    float far = side == 1 ? nr + dpt : nr - dpt;
                    SnapLine sl;
                    sl.line = far; sl.from = st.from; sl.to = st.to; sl.kind = 0;
                    if (st.eastWest) ewLineList.Add(sl); else nsLineList.Add(sl);
                }
            }
            // Pocket court edges (grid lines) behave like perpendicular row far lines for the
            // rows around them: lot boundaries align with the court instead of stopping 0.1-2.4 m short.
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownRect r = L.pocketLots[i].rect;
                AddRectEdgeLines(nsLineList, ewLineList, r.minX - PocketGridInset, r.minZ - PocketGridInset,
                    r.maxX + PocketGridInset, r.maxZ + PocketGridInset);
            }
            // Reserved footprints (places, scheme lots, rework sites) and the district edges also
            // hand out lot boundaries that must not be undercut by a 0.1-2.4 m sliver.
            for (int i = 0; i < L.places.Count; i++) AddRectEdgeLines(nsLineList, ewLineList, L.places[i].rect.minX, L.places[i].rect.minZ, L.places[i].rect.maxX, L.places[i].rect.maxZ);
            for (int i = 0; i < L.schemeLots.Count; i++) AddRectEdgeLines(nsLineList, ewLineList, L.schemeLots[i].rect.minX, L.schemeLots[i].rect.minZ, L.schemeLots[i].rect.maxX, L.schemeLots[i].rect.maxZ);
            for (int i = 0; i < L.reworkSites.Count; i++) AddRectEdgeLines(nsLineList, ewLineList, L.reworkSites[i].rect.minX, L.reworkSites[i].rect.minZ, L.reworkSites[i].rect.maxX, L.reworkSites[i].rect.maxZ);
            // District edges (kind 2, hard): a lot may touch but never cross its district boundary,
            // so a lot end near one attaches to the edge before any softer alignment line (pocket
            // court edge, perpendicular row) can pull it back and leave a sliver between districts.
            for (int i = 0; i < L.districts.Count; i++)
            {
                TownRect b = L.districts[i].bounds;
                SnapLine sx0, sx1, sz0, sz1;
                sx0.line = b.minX; sx0.from = b.minZ; sx0.to = b.maxZ; sx0.kind = 2; nsLineList.Add(sx0);
                sx1.line = b.maxX; sx1.from = b.minZ; sx1.to = b.maxZ; sx1.kind = 2; nsLineList.Add(sx1);
                sz0.line = b.minZ; sz0.from = b.minX; sz0.to = b.maxX; sz0.kind = 2; ewLineList.Add(sz0);
                sz1.line = b.maxZ; sz1.from = b.minX; sz1.to = b.maxX; sz1.kind = 2; ewLineList.Add(sz1);
            }
            SnapLine[] ewLines = SortedLines(ewLineList);
            SnapLine[] nsLines = SortedLines(nsLineList);
            // Frontage lots per street side (index streetIndex * 2 + side), kept as back-fill parents.
            List<TownBuildingLot>[] row1 = new List<TownBuildingLot>[L.streets.Count * 2];
            for (int i = 0; i < row1.Length; i++) row1[i] = new List<TownBuildingLot>();

            // Phase A: frontage rows on both sides of every street.
            for (int oi = 0; oi < order.Length; oi++)
            {
                int si = order[oi];
                StreetSpec s = L.streets[si];
                for (int side = 0; side < 2; side++)
                {
                    bool sideHigh = side == 1;
                    FillFrontageRow(L, grid, index, ref houseCounter, s, si, sideHigh, rowDepth[si * 2 + side], mix,
                        s.eastWest ? nsLines : ewLines, row1[si * 2 + side]);
                }
            }

            // Phase B: back-fill rows behind every frontage lot until nothing more fits.
            for (int oi = 0; oi < order.Length; oi++)
            {
                int si = order[oi];
                StreetSpec s = L.streets[si];
                for (int side = 0; side < 2; side++)
                {
                    PlaceBackRows(L, grid, index, ref houseCounter, s, si, side == 1, row1[si * 2 + side], mix,
                        s.eastWest ? nsLines : ewLines);
                }
            }

            // Phase C: party-wall repair. Any two building rects still closer than 2.4 m without
            // touching (a corner offset left over from an obstacle edge) are closed by growing one
            // of the two along the gap axis onto the other's wall, whenever every plan rule allows.
            RepairSlivers(L);
        }

        private static bool IsSliverGap(float dx, float dz)
        {
            if (dx >= 2.4f || dz >= 2.4f) return false;   // gap is never smaller than the larger axis gap
            float gap = (dx > 1e-4f && dz > 1e-4f) ? (float)Math.Sqrt(dx * dx + dz * dz) : Math.Max(dx, dz);
            return gap > 0.05f && gap < 2.4f;
        }

        private static bool IsSliverPair(TownRect a, TownRect b)
        {
            float dx = Math.Max(0f, Math.Max(a.minX - b.maxX, b.minX - a.maxX));
            if (dx >= 2.4f) return false;
            float dz = Math.Max(0f, Math.Max(a.minZ - b.maxZ, b.minZ - a.maxZ));
            return IsSliverGap(dx, dz);
        }

        private static bool KindFitsDims(TownLotKind kind, float width, float depth)
        {
            float minW, maxW, minD, maxD;
            switch (kind)
            {
                case TownLotKind.RowShop: minW = 7f; maxW = 24f; minD = 9f; maxD = 28f; break;
                case TownLotKind.Townhouse: minW = 7f; maxW = 18f; minD = 9f; maxD = 24f; break;
                case TownLotKind.Apartment: minW = 12f; maxW = 28f; minD = 10f; maxD = 32f; break;
                case TownLotKind.Tower: minW = 18f; maxW = 34f; minD = 12f; maxD = 34f; break;
                case TownLotKind.Warehouse: minW = 14f; maxW = 34f; minD = 10f; maxD = 32f; break;
                default: minW = 9f; maxW = 20f; minD = 8f; maxD = 22f; break;
            }
            return width >= minW - 1e-3f && width <= maxW + 1e-2f && depth >= minD - 1e-3f && depth <= maxD + 1e-2f;
        }

        private static bool CanRepairTo(GrandTownLayout L, int idx, TownRect nr)
        {
            TownBuildingLot b = L.buildings[idx];
            TownRect old = b.rect;
            // frontage line (edge facing the street) never moves
            if (b.yaw == 0f && Math.Abs(nr.maxZ - old.maxZ) > 1e-3f) return false;
            if (b.yaw == 180f && Math.Abs(nr.minZ - old.minZ) > 1e-3f) return false;
            if (b.yaw == 90f && Math.Abs(nr.maxX - old.maxX) > 1e-3f) return false;
            if (b.yaw == 270f && Math.Abs(nr.minX - old.minX) > 1e-3f) return false;
            bool facesZ = b.yaw == 0f || b.yaw == 180f;
            if (!KindFitsDims(b.kind, facesZ ? nr.Width : nr.Depth, facesZ ? nr.Depth : nr.Width)) return false;
            if (nr.minX < L.worldBounds.minX || nr.maxX > L.worldBounds.maxX
                || nr.minZ < L.worldBounds.minZ || nr.maxZ > L.worldBounds.maxZ) return false;
            if (OverlapsAnyStreet(L, nr, StreetFitsMargin)) return false;
            if (OverlapsAnyPlace(L, nr, PlaceMargin)) return false;
            if (OverlapsAnyReworkSite(L, nr, ReworkMargin)) return false;
            for (int k = 0; k < L.schemeLots.Count; k++)
                if (nr.Overlaps(L.schemeLots[k].rect, SchemeMargin)) return false;
            for (int k = 0; k < L.pocketLots.Count; k++)
                if (nr.Overlaps(L.pocketLots[k].rect, PocketBuildingMargin)) return false;
            int di = b.districtIndex;
            if (!InsideDistrict(L, di, nr)) return false;
            for (int k = 0; k < L.buildings.Count; k++)
            {
                if (k == idx) continue;
                TownRect o = L.buildings[k].rect;
                if (nr.Overlaps(o, 0f)) return false;
                if (IsSliverPair(nr, o)) return false;
            }
            return true;
        }

        private static bool TryRepairPair(GrandTownLayout L, int idx, int other)
        {
            TownRect a = L.buildings[idx].rect;
            TownRect b = L.buildings[other].rect;
            float dx = Math.Max(0f, Math.Max(a.minX - b.maxX, b.minX - a.maxX));
            float dz = Math.Max(0f, Math.Max(a.minZ - b.maxZ, b.minZ - a.maxZ));
            // grow A across the gap in x (to B's facing wall)
            if (dx > 0.05f)
            {
                TownRect nr = a;
                if (a.maxX <= b.minX + 1e-3f) nr.maxX = b.minX;
                else if (a.minX >= b.maxX - 1e-3f) nr.minX = b.maxX;
                else nr = a;
                if (!SameRect(nr, a))
                {
                    if (dz > 0.05f) { if (a.maxZ <= b.minZ + 1e-3f) nr.maxZ = b.minZ; else if (a.minZ >= b.maxZ - 1e-3f) nr.minZ = b.maxZ; }
                    if (CanRepairTo(L, idx, nr)) { L.buildings[idx].rect = nr; return true; }
                }
            }
            if (dz > 0.05f)
            {
                TownRect nr = a;
                if (a.maxZ <= b.minZ + 1e-3f) nr.maxZ = b.minZ;
                else if (a.minZ >= b.maxZ - 1e-3f) nr.minZ = b.maxZ;
                else nr = a;
                if (!SameRect(nr, a))
                {
                    if (dx > 0.05f) { if (a.maxX <= b.minX + 1e-3f) nr.maxX = b.minX; else if (a.minX >= b.maxX - 1e-3f) nr.minX = b.maxX; }
                    if (CanRepairTo(L, idx, nr)) { L.buildings[idx].rect = nr; return true; }
                }
            }
            // otherwise back the facing wall off to a real 2.45 m passage (dragging the wall of a
            // neighbour attached on that side along when needed)
            if (dx > 0.05f)
            {
                if (a.maxX <= b.minX + 1e-3f && TryShrinkFace(L, idx, a.minX, a.minZ, b.minX - 2.45f, a.maxZ)) return true;
                if (a.minX >= b.maxX - 1e-3f && TryShrinkFace(L, idx, b.maxX + 2.45f, a.minZ, a.maxX, a.maxZ)) return true;
            }
            if (dz > 0.05f)
            {
                if (a.maxZ <= b.minZ + 1e-3f && TryShrinkFace(L, idx, a.minX, a.minZ, a.maxX, b.minZ - 2.45f)) return true;
                if (a.minZ >= b.maxZ - 1e-3f && TryShrinkFace(L, idx, a.minX, b.maxZ + 2.45f, a.maxX, a.maxZ)) return true;
            }
            // diagonal corner offset: open a real passage along the other axis instead
            if (dx > 0.05f && dz < 2.4f)
            {
                if (a.maxZ <= b.minZ + 2.4f) { if (TryShrinkFace(L, idx, a.minX, a.minZ, a.maxX, b.minZ - 2.45f)) return true; }
                if (a.minZ >= b.maxZ - 2.4f) { if (TryShrinkFace(L, idx, a.minX, b.maxZ + 2.45f, a.maxX, a.maxZ)) return true; }
            }
            if (dz > 0.05f && dx < 2.4f)
            {
                if (a.maxX <= b.minX + 2.4f) { if (TryShrinkFace(L, idx, a.minX, a.minZ, b.minX - 2.45f, a.maxZ)) return true; }
                if (a.minX >= b.maxX - 2.4f) { if (TryShrinkFace(L, idx, b.maxX + 2.45f, a.minZ, a.maxX, a.maxZ)) return true; }
            }
            return false;
        }

        // Moves one face of building idx inward to the given rect; if that opens a sliver with the
        // neighbour attached on that side, the neighbour's facing wall follows (shared party line).
        private static bool TryShrinkFace(GrandTownLayout L, int idx, float minX, float minZ, float maxX, float maxZ)
        {
            TownBuildingLot b = L.buildings[idx];
            TownRect old = b.rect;
            TownRect nr = new TownRect(minX, minZ, maxX, maxZ);
            if (CanRepairTo(L, idx, nr)) { b.rect = nr; return true; }
            for (int k = 0; k < L.buildings.Count; k++)
            {
                if (k == idx) continue;
                TownRect rk = L.buildings[k].rect;
                if (nr.Overlaps(rk, 0f) || !IsSliverPair(nr, rk)) continue;
                TownRect rk2 = rk;
                bool okNeighbour = false;
                if (maxX < old.maxX - 1e-4f && Math.Abs(rk.minX - old.maxX) < 0.06f) { rk2.minX = nr.maxX; okNeighbour = true; }
                else if (minX > old.minX + 1e-4f && Math.Abs(rk.maxX - old.minX) < 0.06f) { rk2.maxX = nr.minX; okNeighbour = true; }
                else if (maxZ < old.maxZ - 1e-4f && Math.Abs(rk.minZ - old.maxZ) < 0.06f) { rk2.minZ = nr.maxZ; okNeighbour = true; }
                else if (minZ > old.minZ + 1e-4f && Math.Abs(rk.maxZ - old.minZ) < 0.06f) { rk2.maxZ = nr.minZ; okNeighbour = true; }
                if (!okNeighbour) continue;
                b.rect = nr;
                if (CanRepairTo(L, k, rk2)) { L.buildings[k].rect = rk2; return true; }
                b.rect = old;
            }
            return false;
        }

        private static bool SameRect(TownRect a, TownRect b)
        {
            return Math.Abs(a.minX - b.minX) < 1e-5f && Math.Abs(a.minZ - b.minZ) < 1e-5f
                && Math.Abs(a.maxX - b.maxX) < 1e-5f && Math.Abs(a.maxZ - b.maxZ) < 1e-5f;
        }

        private static void RepairSlivers(GrandTownLayout L)
        {
            for (int round = 0; round < 600; round++)
            {
                bool fixedOne = false;
                int n = L.buildings.Count;
                for (int i = 0; i < n && !fixedOne; i++)
                {
                    for (int j = i + 1; j < n && !fixedOne; j++)
                    {
                        if (!IsSliverPair(L.buildings[i].rect, L.buildings[j].rect)) continue;
                        if (TryRepairPair(L, i, j) || TryRepairPair(L, j, i)) fixedOne = true;
                    }
                }
                if (!fixedOne) break;
            }
        }

        // ---- Pocket lots (big parking courts / parks in core block interiors) -------------------
        // Pocket lots ("parking" asphalt courts / "park" lawns, 12 x 12 m) live in the level-1
        // core blocks (districts 0..2: old town, downtown, motel row). Kinds alternate
        // "parking"/"park" by placement order (deterministic 50/50). ReserveBlockCourts reserves
        // at most PocketReserveCap of them before any building lot, kept FrontageRoom away from
        // every level 1-2 street asphalt rect so a full frontage lot still fits on all frontage
        // streets; the remaining block interiors are built out by the back-fill rows.
        private const int PocketReserveCap = 6;
        private const int PocketCourtDim = 12;
        private const float PocketStreetMargin = 2.5f;
        private const float PocketPlaceMargin = 1f;
        private const float PocketSchemeMargin = 1.5f;
        private const float PocketBuildingMargin = 0.25f;

        private static string PocketKind(int index)
        {
            return (index & 1) == 0 ? "parking" : "park";
        }

        private static bool FitsPocket(GrandTownLayout L, LotGrid grid, TownRect r, int districtIndex)
        {
            if (r.minX < L.worldBounds.minX || r.maxX > L.worldBounds.maxX
                || r.minZ < L.worldBounds.minZ || r.maxZ > L.worldBounds.maxZ) return false;
            if (OverlapsAnyStreet(L, r, PocketStreetMargin)) return false;
            if (OverlapsAnyPlace(L, r, PocketPlaceMargin)) return false;
            if (OverlapsAnyReworkSite(L, r, ReworkMargin)) return false;
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                if (r.Overlaps(L.schemeLots[i].rect, PocketSchemeMargin)) return false;
            }
            if (grid.Overlaps(r, PocketBuildingMargin)) return false;
            if (L.DistrictAtPoint(r.CenterX, r.CenterZ) != districtIndex) return false;
            if (L.DistrictAtPoint(r.minX, r.minZ) != districtIndex || L.DistrictAtPoint(r.maxX, r.maxZ) != districtIndex
                || L.DistrictAtPoint(r.minX, r.maxZ) != districtIndex || L.DistrictAtPoint(r.maxX, r.minZ) != districtIndex) return false;
            return true;
        }

        private const float FrontageRoom = 11.1f;   // 1.6 clearance + 9 m shallowest frontage lot + slack
        // v5: a court side whose free room is in (BadSideMin, BadSideMax) is a dead slot: too narrow
        // for a frontage row plus a back-fill row (LadderMin 9 + LadderStep 2.6 = 11.6 m). Keeping
        // pocket courts out of such positions stops a court from splitting a block's row band and
        // stranding 3-8 m strips along the rest of the street side (core empty 6.15 % -> 5.47 %).
        private const float BadSideMin = 0.6f;
        private const float BadSideMax = 11.6f;

        private static bool FrontageRoomOk(GrandTownLayout L, TownRect r)
        {
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec s = L.streets[i];
                if (s.unlockLevel > 2) continue;
                TownRect sr = s.rect;
                if (s.eastWest)
                {
                    if (r.maxX <= sr.minX || r.minX >= sr.maxX) continue;
                    float gap;
                    if (r.minZ >= sr.maxZ) gap = r.minZ - sr.maxZ;
                    else if (r.maxZ <= sr.minZ) gap = sr.minZ - r.maxZ;
                    else gap = 0f;
                    if (gap < FrontageRoom) return false;
                }
                else
                {
                    if (r.maxZ <= sr.minZ || r.minZ >= sr.maxZ) continue;
                    float gap;
                    if (r.minX >= sr.maxX) gap = r.minX - sr.maxX;
                    else if (r.maxX <= sr.minX) gap = sr.minX - r.maxX;
                    else gap = 0f;
                    if (gap < FrontageRoom) return false;
                }
            }
            return true;
        }

        private static float StreetDistanceScore(GrandTownLayout L, TownRect r)
        {
            float best = float.MaxValue;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect sr = L.streets[i].rect;
                float dx = Math.Max(0f, Math.Max(r.minX - sr.maxX, sr.minX - r.maxX));
                float dz = Math.Max(0f, Math.Max(r.minZ - sr.maxZ, sr.minZ - r.maxZ));
                float d = dx + dz;
                if (d < best) best = d;
            }
            return best;
        }

        // Free building-lot depth left on one side of a court (0 = +x, 1 = -x, 2 = +z, 3 = -z)
        // before the next street / place / scheme / rework / existing court rect.
        private static float RoomInDirection(GrandTownLayout L, int di, TownRect c, int dir)
        {
            bool perpIsX = dir == 0 || dir == 1;
            bool positive = dir == 0 || dir == 2;
            float near;
            if (dir == 0) near = c.maxX + BuildingGap;
            else if (dir == 1) near = c.minX - BuildingGap;
            else if (dir == 2) near = c.maxZ + BuildingGap;
            else near = c.minZ - BuildingGap;
            float aLo = perpIsX ? c.minZ : c.minX, aHi = perpIsX ? c.maxZ : c.maxX;
            float best = float.MaxValue;
            DistrictSpec d = L.districts[di];
            float dLo = perpIsX ? d.bounds.minX : d.bounds.minZ;
            float dHi = perpIsX ? d.bounds.maxX : d.bounds.maxZ;
            float dLim = positive ? dHi - near : near - dLo;
            if (dLim < best) best = dLim;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect r = L.streets[i].rect;
                float rAlo = perpIsX ? r.minZ : r.minX, rAhi = perpIsX ? r.maxZ : r.maxX;
                if (rAhi <= aLo + 1e-3f || rAlo >= aHi - 1e-3f) continue;
                float pLo = perpIsX ? r.minX : r.minZ, pHi = perpIsX ? r.maxX : r.maxZ;
                float lim = PerpLimit(near, positive, pLo, pHi, StreetClearance);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.places.Count; i++)
            {
                TownRect r = L.places[i].rect;
                float rAlo = perpIsX ? r.minZ : r.minX, rAhi = perpIsX ? r.maxZ : r.maxX;
                if (rAhi <= aLo + 1e-3f || rAlo >= aHi - 1e-3f) continue;
                float pLo = perpIsX ? r.minX : r.minZ, pHi = perpIsX ? r.maxX : r.maxZ;
                float lim = PerpLimit(near, positive, pLo, pHi, PlaceMargin);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                float rAlo = perpIsX ? r.minZ : r.minX, rAhi = perpIsX ? r.maxZ : r.maxX;
                if (rAhi <= aLo + 1e-3f || rAlo >= aHi - 1e-3f) continue;
                float pLo = perpIsX ? r.minX : r.minZ, pHi = perpIsX ? r.maxX : r.maxZ;
                float lim = PerpLimit(near, positive, pLo, pHi, SchemeMargin);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.reworkSites.Count; i++)
            {
                TownRect r = L.reworkSites[i].rect;
                float rAlo = perpIsX ? r.minZ : r.minX, rAhi = perpIsX ? r.maxZ : r.maxX;
                if (rAhi <= aLo + 1e-3f || rAlo >= aHi - 1e-3f) continue;
                float pLo = perpIsX ? r.minX : r.minZ, pHi = perpIsX ? r.maxX : r.maxZ;
                float lim = PerpLimit(near, positive, pLo, pHi, ReworkMargin);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.pocketLots.Count; i++)
            {
                TownRect r = L.pocketLots[i].rect;
                float rAlo = perpIsX ? r.minZ : r.minX, rAhi = perpIsX ? r.maxZ : r.maxX;
                if (rAhi <= aLo + 1e-3f || rAlo >= aHi - 1e-3f) continue;
                float pLo = perpIsX ? r.minX : r.minZ, pHi = perpIsX ? r.maxX : r.maxZ;
                float lim = PerpLimit(near, positive, pLo, pHi, PocketBuildingMargin);
                if (lim < best) best = lim;
            }
            return best;
        }

        private static int BadSides(GrandTownLayout L, int di, TownRect r)
        {
            int bad = 0;
            for (int dir = 0; dir < 4; dir++)
            {
                float room = RoomInDirection(L, di, r, dir);
                if (room > BadSideMin && room < BadSideMax) bad++;
            }
            return bad;
        }

        private static bool TryReserveCourt(GrandTownLayout L, LotGrid grid, int di, int xi, int zi, ref int total)
        {
            DistrictSpec d = L.districts[di];
            List<float> xs = new List<float> { d.bounds.minX, d.bounds.maxX };
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec s = L.streets[i];
                if (s.eastWest) continue;
                if (s.centerCoord <= d.bounds.minX || s.centerCoord >= d.bounds.maxX) continue;
                if (s.rect.maxZ <= d.bounds.minZ || s.rect.minZ >= d.bounds.maxZ) continue;
                if (!xs.Contains(s.centerCoord)) xs.Add(s.centerCoord);
            }
            xs.Sort();
            if (xi < 0 || xi >= xs.Count - 1) return false;
            float x0 = xs[xi], x1 = xs[xi + 1];
            float midX = (x0 + x1) * 0.5f;
            List<float> zs = new List<float> { d.bounds.minZ, d.bounds.maxZ };
            for (int i = 0; i < L.streets.Count; i++)
            {
                StreetSpec s = L.streets[i];
                if (!s.eastWest) continue;
                if (s.centerCoord <= d.bounds.minZ || s.centerCoord >= d.bounds.maxZ) continue;
                if (midX < s.from || midX > s.to) continue;
                if (!zs.Contains(s.centerCoord)) zs.Add(s.centerCoord);
            }
            zs.Sort();
            if (zi < 0 || zi >= zs.Count - 1) return false;
            float z0 = zs[zi], z1 = zs[zi + 1];
            int cw = PocketCourtDim, ch = PocketCourtDim;
            TownRect best = default(TownRect);
            int bestBad = int.MaxValue;
            float bestScore = -1f;
            bool found = false;
            int px0 = (int)Math.Ceiling(x0), px1 = (int)Math.Floor(x1) - cw;
            int pz0 = (int)Math.Ceiling(z0), pz1 = (int)Math.Floor(z1) - ch;
            for (int px = px0; px <= px1; px++)
            {
                for (int pz = pz0; pz <= pz1; pz++)
                {
                    TownRect r = new TownRect(px, pz, px + cw, pz + ch);
                    if (!FitsPocket(L, grid, r, di)) continue;
                    if (!FrontageRoomOk(L, r)) continue;
                    int bad = BadSides(L, di, r);
                    if (bad > bestBad) continue;
                    float sc = StreetDistanceScore(L, r);
                    if (bad < bestBad || sc > bestScore + 1e-4f)
                    {
                        bestBad = bad; bestScore = sc; best = r; found = true;
                    }
                }
            }
            if (!found) return false;
            TownPocketSpec pk = new TownPocketSpec();
            pk.kind = PocketKind(total);
            pk.rect = best;
            L.pocketLots.Add(pk);
            grid.Add(new TownRect(best.minX - PocketGridInset, best.minZ - PocketGridInset, best.maxX + PocketGridInset, best.maxZ + PocketGridInset));
            total++;
            return true;
        }

        private static void ReserveBlockCourts(GrandTownLayout L, LotGrid grid, int mix, ref int total)
        {
            for (int pass = 0; pass < 2 && total < PocketReserveCap; pass++)
            {
                for (int di = 0; di <= 2 && total < PocketReserveCap; di++)
                {
                    DistrictSpec d = L.districts[di];
                    List<float> xs = new List<float> { d.bounds.minX, d.bounds.maxX };
                    for (int i = 0; i < L.streets.Count; i++)
                    {
                        StreetSpec s = L.streets[i];
                        if (s.eastWest) continue;
                        if (s.centerCoord <= d.bounds.minX || s.centerCoord >= d.bounds.maxX) continue;
                        if (s.rect.maxZ <= d.bounds.minZ || s.rect.minZ >= d.bounds.maxZ) continue;
                        if (!xs.Contains(s.centerCoord)) xs.Add(s.centerCoord);
                    }
                    xs.Sort();
                    for (int xi = 0; xi < xs.Count - 1 && total < PocketReserveCap; xi++)
                    {
                        if (pass == 1 && xs[xi + 1] - xs[xi] < 50f) continue;
                        float midX = (xs[xi] + xs[xi + 1]) * 0.5f;
                        List<float> zs = new List<float> { d.bounds.minZ, d.bounds.maxZ };
                        for (int i = 0; i < L.streets.Count; i++)
                        {
                            StreetSpec s = L.streets[i];
                            if (!s.eastWest) continue;
                            if (s.centerCoord <= d.bounds.minZ || s.centerCoord >= d.bounds.maxZ) continue;
                            if (midX < s.from || midX > s.to) continue;
                            if (!zs.Contains(s.centerCoord)) zs.Add(s.centerCoord);
                        }
                        zs.Sort();
                        for (int zi = 0; zi < zs.Count - 1 && total < PocketReserveCap; zi++)
                        {
                            TryReserveCourt(L, grid, di, xi, zi, ref total);
                        }
                    }
                }
            }
        }

        private static bool OverlapsAnyStreet(GrandTownLayout L, TownRect r, float margin)
        {
            for (int i = 0; i < L.streets.Count; i++)
            {
                if (r.Overlaps(L.streets[i].rect, margin)) return true;
            }
            return false;
        }

        private static bool OverlapsAnyPlace(GrandTownLayout L, TownRect r, float margin)
        {
            for (int i = 0; i < L.places.Count; i++)
            {
                if (r.Overlaps(L.places[i].rect, margin)) return true;
            }
            return false;
        }

        private static void AddLandmark(GrandTownLayout L, string id, string label, float x, float z, string cat)
        {
            TownLandmark m = new TownLandmark();
            m.id = id; m.label = label; m.x = x; m.z = z; m.category = cat;
            L.landmarks.Add(m);
        }

        private static void BuildLandmarks(GrandTownLayout L)
        {
            AddLandmark(L, "main_street", "Main Street", 60f, 30f, "district");
            for (int i = 1; i < L.districts.Count; i++)
            {
                DistrictSpec d = L.districts[i];
                if (d.unlockLevel <= 1) continue; // open starting districts (Old Town, Downtown) have no gate arch
                AddLandmark(L, "gate_" + d.id, d.name + " Gate", d.gateX, d.gateZ, "gate");
            }
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                SchemeLotSpec s = L.schemeLots[i];
                AddLandmark(L, s.id, s.kind.ToString(), s.rect.CenterX, s.rect.CenterZ, "scheme");
            }
            for (int i = 0; i < L.places.Count; i++)
            {
                TownPlaceSpec p = L.places[i];
                if (p.kind == PlaceKind.Water) continue;
                string cat = p.kind == PlaceKind.Park ? "park" : (p.kind == PlaceKind.Pier ? "pier" : "plaza");
                AddLandmark(L, p.id, p.name, p.rect.CenterX, p.rect.CenterZ, cat);
            }
        }
    }
}
