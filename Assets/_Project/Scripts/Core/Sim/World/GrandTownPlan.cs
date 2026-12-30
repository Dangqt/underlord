using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    // Pure, deterministic layout contract for the base town, v3 regular street grid
    // (v3 layout spec in docs/team): the old 120x60 authored block (x0..120, z0..60) is
    // DISSOLVED; its gameplay buildings sit in the reserved reworkSites along Main St and North
    // Street (see BaseTownRework). Level-1 core grid: north-south Founders Avenue (x=-28),
    // Center Street (x=44), East Avenue (x=116) every 72 m, crossed by South Street (z=-20),
    // Main St (z=30) and North Street (z=80) every 50 m; Commerce Row closes the core at z=110.
    // Conventions: world X/Z metres, yaw in degrees where 0 = facing +Z, 90 = +X, 180 = -Z, 270 = -X.
    // Filler buildings come from a regular block-filling lot generator: a frontage row on the
    // street sides of every block (north-south rows anchor the block corners, east-west rows fill
    // the frontage between them) plus up to three back-fill rows behind each frontage lot, split
    // into archetype lots (TownLotKind) per district theme; every lot's yaw faces its street and
    // its depth adapts to the free strip (shallow frontage strips are still built). Core block
    // interiors also reserve pocket courts (TownPocketSpec "parking"/"park") before the lots are
    // laid out, and FillCoreBlockGaps turns any leftover court >= 8 x 8 m into another pocket.
    // There is no infill pass: every lot is a frontage or back-fill row lot (isInfill == false).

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
            FillCoreBlockGaps(L, grid, mix, ref pocketTotal);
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
            AddDistrict(L, "motel_row", "Motel Row", "motel", 2, new TownRect(120f, -60f, 250f, 110f), 140f, 30f, 90f, 12f, true);
            AddDistrict(L, "cannery", "Cannery Row Waterfront", "waterfront", 3, new TownRect(-260f, -200f, 250f, -60f), -100f, -62f, 180f, 14f, false);
            AddDistrict(L, "foundry", "Industrial Foundry", "industrial", 4, new TownRect(250f, -200f, 380f, 110f), 252f, 30f, 90f, 12f, true);
            AddDistrict(L, "hillside", "Hillside Suburbs", "suburb", 5, new TownRect(-260f, -60f, -100f, 260f), -102f, 30f, 270f, 12f, true);
            AddDistrict(L, "skyline", "Financial Skyline", "financial", 6, new TownRect(-100f, 110f, 380f, 260f), 170f, 120f, 0f, 12f, false);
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
            // level-1 grid at z = -20 / 80, 50 m either side of Main St).
            AddStreet(L, "Main St West", StreetKind.Avenue, 1, true, 30f, -100f, 0f, 12f);
            AddStreet(L, "Main St", StreetKind.Avenue, 1, true, 30f, 0f, 120f, 12f);
            AddStreet(L, "Main St East", StreetKind.Avenue, 2, true, 30f, 120f, 250f, 12f);
            AddStreet(L, "South Street", StreetKind.Street, 1, true, -20f, -100f, 250f, 10f);
            AddStreet(L, "North Street", StreetKind.Street, 1, true, 80f, -100f, 250f, 10f);
            AddStreet(L, "Hillside Road", StreetKind.Street, 5, true, 30f, -260f, -100f, 12f);
            AddStreet(L, "Foundry Road", StreetKind.Highway, 4, true, 30f, 250f, 380f, 12f);
            AddStreet(L, "Bayfront Boulevard", StreetKind.Boulevard, 3, true, -60f, -260f, 250f, 14f);
            AddStreet(L, "Waterfront Drive", StreetKind.Waterfront, 3, true, -150f, -260f, 380f, 12f);
            AddStreet(L, "Foundry Spine", StreetKind.Street, 4, true, -100f, 250f, 380f, 12f);
            AddStreet(L, "Commerce Row", StreetKind.Avenue, 1, true, 110f, -100f, 120f, 14f);
            AddStreet(L, "Motel Strip", StreetKind.Street, 2, true, 110f, 120f, 250f, 14f);
            AddStreet(L, "Foundry Crossing", StreetKind.Street, 4, true, 110f, 250f, 380f, 14f);
            AddStreet(L, "Hillside Crescent", StreetKind.Street, 5, true, 110f, -260f, -100f, 14f);
            AddStreet(L, "Skyline Avenue", StreetKind.Avenue, 6, true, 190f, -100f, 380f, 12f);
            // North-south
            AddStreet(L, "Pier Road", StreetKind.Street, 3, false, -200f, -200f, -60f, 12f);
            AddStreet(L, "Hillside Way", StreetKind.Street, 5, false, -200f, -60f, 260f, 12f);
            AddStreet(L, "Dock Avenue", StreetKind.Avenue, 3, false, -100f, -200f, -60f, 14f);
            AddStreet(L, "Downtown Avenue", StreetKind.Avenue, 1, false, -100f, -60f, 110f, 14f);
            AddStreet(L, "Hillside Spine", StreetKind.Street, 5, false, -100f, 110f, 260f, 14f);
            AddStreet(L, "Founders Avenue", StreetKind.Street, 1, false, -28f, -60f, 110f, 10f);
            AddStreet(L, "Center Street", StreetKind.Street, 1, false, 44f, -60f, 110f, 10f);
            AddStreet(L, "East Avenue", StreetKind.Street, 1, false, 116f, -60f, 110f, 10f);
            AddStreet(L, "Cannery Road", StreetKind.Street, 3, false, 170f, -200f, -60f, 12f);
            AddStreet(L, "Motel Row Avenue", StreetKind.Avenue, 2, false, 170f, -60f, 110f, 12f);
            AddStreet(L, "Tower Avenue", StreetKind.Avenue, 6, false, 170f, 110f, 260f, 12f);
            AddStreet(L, "Foundry Avenue", StreetKind.Avenue, 4, false, 250f, -200f, 110f, 14f);
            AddStreet(L, "Skyline East Avenue", StreetKind.Avenue, 6, false, 250f, 110f, 260f, 14f);
            AddStreet(L, "Smelter Street", StreetKind.Street, 4, false, 330f, -200f, 110f, 12f);
            AddStreet(L, "Exchange Street", StreetKind.Street, 6, false, 330f, 110f, 260f, 12f);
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

        // Reserved footprints for the relocated authored base-town landmarks, v3 grid
        // (v3 layout spec in docs/team; translation-only, see BaseTownRework):
        //   row_a   : x -20..38,  z 1..23     (Spur + alley still + Hardware + diner gap, south side of Main St, front z=22)
        //   carwash : x 53..84,   z 5.5..23   (Car Wash, south side of Main St, front z=22)
        //   kiosks  : x 83..109,  z 13.5..23  (vape / chop / kitchen / press / warehouse strip, south side of Main St)
        //   motel   : x -21..31,  z 37..59.5  (motel court + grow room, north side of Main St, court fronts z=38)
        //   shroom  : x 27..34.5, z 86..93.5  (Shroom Cellar, north side of North Street, front z=87)
        private static void BuildReworkSites(GrandTownLayout L)
        {
            AddReworkSite(L, "row_a", -20f, 1f, 38f, 23f);
            AddReworkSite(L, "carwash", 53f, 5.5f, 84f, 23f);
            AddReworkSite(L, "kiosks", 83f, 13.5f, 109f, 23f);
            AddReworkSite(L, "motel", -21f, 37f, 31f, 59.5f);
            AddReworkSite(L, "shroom", 27f, 86f, 34.5f, 93.5f);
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
        // ends, 3 m clearance from the asphalt), split into archetype lots; every frontage lot then
        // spawns back-fill rows behind it (1.2..1.8 m backyard gaps, at most 3 back rows) until
        // the block interior runs out or every obstacle (street, place, scheme lot, rework site,
        // world/district edge) is reached. Streets are visited lowest unlock level first (the
        // level-1 core claims its frontage first); within a level north-south streets run first so
        // their full-depth rows anchor the block corners and the east-west rows fill the frontage
        // left between them. All randomness comes from Hash01 keyed by (along tenths,
        // street/side/row, mix) so the layout is identical for the same (cityId, seed).
        private const float StreetClearance = 3.1f;  // lot near edge from the asphalt edge
        private const float CornerClearance = 3f;    // gap kept clear at both street ends / corners
        private const float ProbeStep = 0.3f;         // retry step along the frontage when a lot does not fit
        private const float BackGap = 0.6f;          // backyard gap between a frontage lot and its back-fill
        private const float BackGapJitter = 0.3f;
        private const float BuildingGap = 0.1f;      // minimum gap between two building lots
        private const float PocketGridInset = 0.20f; // pocket rects enter the lot grid inflated so lots keep 0.25 m clear
        private const float PlaceMargin = 0.5f;
        private const float ReworkMargin = 1f;
        private const float SchemeMargin = 1.0f;
        private const int MaxRows = 4;               // frontage row + up to 3 back-fill rows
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
                case TownLotKind.RowShop: width = 7f + hW * 6f; depth = 9f + hD * 11f; minWidth = 7f; maxWidth = 13f; break;
                case TownLotKind.Townhouse: width = 7f + hW * 3f; depth = 9f + hD * 7f; minWidth = 7f; maxWidth = 10f; break;
                case TownLotKind.Apartment: width = 12f + hW * 8f; depth = 10f + hD * 14f; minWidth = 12f; maxWidth = 20f; break;
                case TownLotKind.Tower: width = 18f + hW * 8f; depth = 12f + hD * 14f; minWidth = 18f; maxWidth = 26f; break;
                case TownLotKind.Warehouse: width = 14f + hW * 12f; depth = 10f + hD * 14f; minWidth = 14f; maxWidth = 26f; break;
                default: width = 9f + hW * 3f; depth = 8f + hD * 6f; minWidth = 9f; maxWidth = 12f; break;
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
        // the street, before it hits the next street margin (3 m, same as Fits), the district or
        // world edge, a place, a scheme lot or a rework site.
        private static float AvailableDepth(GrandTownLayout L, LotGrid grid, int di, StreetSpec s, bool sideHigh,
            float along0, float along1, float near, float maxReach)
        {
            float best = maxReach;
            bool ew = s.eastWest;
            DistrictSpec d = L.districts[di];
            float dBoundsLo = ew ? d.bounds.minZ : d.bounds.minX;
            float dBoundsHi = ew ? d.bounds.maxZ : d.bounds.maxX;
            float dLim = sideHigh ? dBoundsHi - near : near - dBoundsLo;
            if (dLim < best) best = dLim;
            float wLo = ew ? L.worldBounds.minZ : L.worldBounds.minX;
            float wHi = ew ? L.worldBounds.maxZ : L.worldBounds.maxX;
            float wLim = sideHigh ? wHi - near : near - wLo;
            if (wLim < best) best = wLim;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect r = L.streets[i].rect;
                float aLo = ew ? r.minX : r.minZ, aHi = ew ? r.maxX : r.maxZ;
                if (aHi <= along0 + 1e-3f || aLo >= along1 - 1e-3f) continue;
                float pLo = ew ? r.minZ : r.minX, pHi = ew ? r.maxZ : r.maxX;
                float lim = PerpLimit(near, sideHigh, pLo, pHi, 3f);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.places.Count; i++)
            {
                TownRect r = L.places[i].rect;
                float aLo = ew ? r.minX : r.minZ, aHi = ew ? r.maxX : r.maxZ;
                if (aHi <= along0 + 1e-3f || aLo >= along1 - 1e-3f) continue;
                float pLo = ew ? r.minZ : r.minX, pHi = ew ? r.maxZ : r.maxX;
                float lim = PerpLimit(near, sideHigh, pLo, pHi, PlaceMargin);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                TownRect r = L.schemeLots[i].rect;
                float aLo = ew ? r.minX : r.minZ, aHi = ew ? r.maxX : r.maxZ;
                if (aHi <= along0 + 1e-3f || aLo >= along1 - 1e-3f) continue;
                float pLo = ew ? r.minZ : r.minX, pHi = ew ? r.maxZ : r.maxX;
                float lim = PerpLimit(near, sideHigh, pLo, pHi, SchemeMargin);
                if (lim < best) best = lim;
            }
            for (int i = 0; i < L.reworkSites.Count; i++)
            {
                TownRect r = L.reworkSites[i].rect;
                float aLo = ew ? r.minX : r.minZ, aHi = ew ? r.maxX : r.maxZ;
                if (aHi <= along0 + 1e-3f || aLo >= along1 - 1e-3f) continue;
                float pLo = ew ? r.minZ : r.minX, pHi = ew ? r.maxZ : r.maxX;
                float lim = PerpLimit(near, sideHigh, pLo, pHi, ReworkMargin);
                if (lim < best) best = lim;
            }
            // already placed buildings (incl. this street's earlier lots and earlier row lots)
            if (best > 0f)
            {
                float reach = best < float.MaxValue ? best : 64f;
                float blim = grid.PerpLimitInBand(ew, sideHigh, near, along0, along1, reach + 1f, BuildingGap);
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

        private static bool Fits(GrandTownLayout L, LotGrid grid, TownRect r, out int districtIndex)
        {
            districtIndex = -1;
            if (r.minX < L.worldBounds.minX || r.maxX > L.worldBounds.maxX
                || r.minZ < L.worldBounds.minZ || r.maxZ > L.worldBounds.maxZ) return false;
            if (OverlapsAnyStreet(L, r, 3f)) return false;
            if (OverlapsAnyPlace(L, r, PlaceMargin)) return false;
            if (OverlapsAnyReworkSite(L, r, ReworkMargin)) return false;
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                if (r.Overlaps(L.schemeLots[i].rect, SchemeMargin)) return false;
            }
            if (grid.Overlaps(r, BuildingGap)) return false;
            int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
            if (di < 0) return false;
            // The whole footprint must sit inside one district.
            if (L.DistrictAtPoint(r.minX, r.minZ) != di || L.DistrictAtPoint(r.maxX, r.maxZ) != di
                || L.DistrictAtPoint(r.minX, r.maxZ) != di || L.DistrictAtPoint(r.maxX, r.minZ) != di) return false;
            districtIndex = di;
            return true;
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
        private static bool TryFitAt(GrandTownLayout L, LotGrid grid, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float tw, float d, TownLotKind kind, out float td, out int di)
        {
            td = 0f; di = -1;
            float minD = MinDepthForKind(kind);
            float avail = AvailableDepth(L, grid, sampleDi, s, sideHigh, p, p + tw, near, 64f);
            if (avail < minD) return false;
            float t = d > avail ? avail : d;
            float rem = avail - t;
            if (rem > 0f && rem < minD + BackGap + BackGapJitter)
            {
                float ext = MaxDepthForKind(kind) + 8f;
                t = avail < ext ? avail : ext;
            }
            TownRect r = LotRect(s, sideHigh, p, p + tw, near, t);
            int ddi;
            if (!Fits(L, grid, r, out ddi) || ddi != sampleDi) return false;
            td = t; di = ddi;
            return true;
        }

        private static float MaxWidthForKind(TownLotKind kind)
        {
            switch (kind)
            {
                case TownLotKind.Apartment: return 20f;
                case TownLotKind.Tower: return 26f;
                case TownLotKind.Warehouse: return 26f;
                case TownLotKind.House: return 12f;
                default: return 13f;
            }
        }

        // Fits one lot at along position p: shrinks the width in 0.5 m steps down to the kind's
        // minimum so a frontage is split wall-to-wall between obstacles, then grows the lot (up
        // to max width + 8 m) to swallow any remainder that is too narrow for another lot.
        private static bool FitAlong(GrandTownLayout L, LotGrid grid, int sampleDi, StreetSpec s, bool sideHigh,
            float p, float near, float w, float d, TownLotKind kind, out float useW, out float useD, out int useDi)
        {
            useW = 0f; useD = 0f; useDi = -1;
            float minW = MinWidthForKind(kind);
            float baseW = -1f, baseD = 0f; int baseDi = -1;
            for (float tw = w; tw >= minW - 1e-3f; tw -= 0.5f)
            {
                float td; int di;
                if (TryFitAt(L, grid, sampleDi, s, sideHigh, p, near, tw, d, kind, out td, out di))
                {
                    baseW = tw; baseD = td; baseDi = di;
                    break;
                }
            }
            if (baseW < 0f) return false;
            float growMax = Math.Min(MaxWidthForKind(kind) + 8f, baseW + 24f);
            float fitMax = baseW, fitD = baseD; int fitDi = baseDi;
            for (float g = baseW + 0.5f; g <= growMax + 1e-3f; g += 0.5f)
            {
                float gd; int gdi;
                if (!TryFitAt(L, grid, sampleDi, s, sideHigh, p, near, g, d, kind, out gd, out gdi)) break;
                fitMax = g; fitD = gd; fitDi = gdi;
            }
            if (fitMax - baseW >= minW + BuildingGap)
            {
                useW = baseW; useD = baseD; useDi = baseDi;
            }
            else
            {
                useW = fitMax; useD = fitD; useDi = fitDi;
            }
            return true;
        }

        private static void BuildFillers(GrandTownLayout L, LotGrid grid, int mix, ref int houseCounter)
        {
            int[] order = StreetOrder(L);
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
                    float near = NearEdge(s, sideHigh, StreetClearance);
                    float samplePerp = near + (sideHigh ? 3f : -3f);
                    float p = s.from + CornerClearance;
                    float end = s.to - CornerClearance;
                    int key = si * 2 + side;
                    int rowIndex = 0;
                    while (p < end)
                    {
                        float sx = s.eastWest ? p : samplePerp;
                        float sz = s.eastWest ? samplePerp : p;
                        int sampleDi = L.DistrictAtPoint(sx, sz);
                        if (sampleDi < 0) { p += ProbeStep; continue; }
                        int ai = (int)Math.Round(p * 10f);
                        string theme = L.districts[sampleDi].themeId;
                        float rk = HashFor(ai, key, mix, 5);
                        TownLotKind kind = PickKind(theme, rk);
                        float w, d, minW, maxW;
                        KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                        if (p + w > end)
                        {
                            if (end - p >= minW) w = end - p; else break;
                        }
                        // Adapt the archetype + lot depth to the buildable strip: a shallow frontage
                        // strip gets a shallower theme archetype (or a depth-clamped lot) instead of
                        // being skipped, and wide frontages are split down to the free span.
                        float probeAvail = AvailableDepth(L, grid, sampleDi, s, sideHigh, p, p + Math.Min(w, 8f), near, 64f);
                        TownLotKind alt = PickKindForAvail(theme, kind, probeAvail);
                        if (alt != kind)
                        {
                            kind = alt;
                            KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                            if (p + w > end)
                            {
                                if (end - p >= minW) w = end - p; else break;
                            }
                        }
                        float useW, useD; int di;
                        if (!FitAlong(L, grid, sampleDi, s, sideHigh, p, near, w, d, kind, out useW, out useD, out di))
                        {
                            // nothing of this archetype fits here; if the strip itself is too
                            // shallow for every theme archetype just step on.
                            p += ProbeStep; continue;
                        }
                        int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                        TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + useW, near, useD,
                            rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                        row1[key].Add(lot);
                        rowIndex++;
                        p += useW + BuildingGap;
                    }
                }
            }

            // Phase B: back-fill rows behind every frontage lot until nothing more fits.
            for (int oi = 0; oi < order.Length; oi++)
            {
                int si = order[oi];
                StreetSpec s = L.streets[si];
                for (int side = 0; side < 2; side++)
                {
                    bool sideHigh = side == 1;
                    List<TownBuildingLot> parents = row1[si * 2 + side];
                    int row = 2;
                    while (row <= MaxRows && parents.Count > 0)
                    {
                        List<TownBuildingLot> next = new List<TownBuildingLot>();
                        int rowIndex = 0;
                        for (int pi = 0; pi < parents.Count; pi++)
                        {
                            TownBuildingLot par = parents[pi];
                            float p = s.eastWest ? par.rect.minX : par.rect.minZ;
                            float pend = s.eastWest ? par.rect.maxX : par.rect.maxZ;
                            float parFar = sideHigh
                                ? (s.eastWest ? par.rect.maxZ : par.rect.maxX)
                                : (s.eastWest ? par.rect.minZ : par.rect.minX);
                            int key = si * 2 + side + row * 131;
                            int pai = (int)Math.Round(p * 10f);
                            float gap = BackGap + Hash01(pai, key, mix + 41) * BackGapJitter;
                            float near = sideHigh ? parFar + gap : parFar - gap;
                            float samplePerp = near + (sideHigh ? 2f : -2f);
                            while (p + MinLotWidth <= pend + 1e-3f)
                            {
                                float sx = s.eastWest ? p : samplePerp;
                                float sz = s.eastWest ? samplePerp : p;
                                int sampleDi = L.DistrictAtPoint(sx, sz);
                                if (sampleDi < 0) { p += ProbeStep; continue; }
                                int ai = (int)Math.Round(p * 10f);
                                string theme = L.districts[sampleDi].themeId;
                                float rk = HashFor(ai, key, mix, 5);
                                TownLotKind kind = PickKind(theme, rk);
                                float w, d, minW, maxW;
                                KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                                if (p + w > pend)
                                {
                                    if (pend - p >= minW) w = pend - p; else break;
                                }
                                float probeAvail = AvailableDepth(L, grid, sampleDi, s, sideHigh, p, p + Math.Min(w, 8f), near, 64f);
                                TownLotKind alt = PickKindForAvail(theme, kind, probeAvail);
                                if (alt != kind)
                                {
                                    kind = alt;
                                    KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                                    if (p + w > pend)
                                    {
                                        if (pend - p >= minW) w = pend - p; else break;
                                    }
                                }
                                float useW, useD; int di;
                                if (!FitAlong(L, grid, sampleDi, s, sideHigh, p, near, w, d, kind, out useW, out useD, out di))
                                {
                                    p += ProbeStep; continue;
                                }
                                int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                                TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + useW, near, useD,
                                    rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                                next.Add(lot);
                                rowIndex++;
                                p += useW + BuildingGap;
                            }
                        }
                        parents = next;
                        row++;
                    }
                }
            }
        }

        // ---- Pocket lots (park / parking courts for leftover core block interiors) --------------
        // Placed only by FillCoreBlockGaps: for every core block (districts 0..2: old town,
        // downtown, motel row) the remaining unbuilt interior is scanned at 0.5 m; the largest
        // free rectangles of at least 8 x 8 m are trimmed to the exact street/building margins and
        // become pocket lots ("parking" default, "park" by a deterministic per-theme hash where
        // parks prefer residential districts and parking the commercial ones). Capped at
        // PocketLotCap so the runtime builder stays cheap.
        private const int PocketLotCap = 18;
        private const float PocketMinDim = 8f;
        private const float PocketMaxDim = 14f;
        private const float PocketCell = 0.5f;
        private const float PocketStreetMargin = 2.5f;
        private const float PocketPlaceMargin = 1f;
        private const float PocketSchemeMargin = 1.5f;
        private const float PocketBuildingMargin = 0.25f;

        private static string PocketKind(string theme, float r)
        {
            float parkChance;
            switch (theme)
            {
                case "oldtown": parkChance = 0.32f; break;
                case "downtown": parkChance = 0.20f; break;
                case "motel": parkChance = 0.66f; break;
                case "waterfront": parkChance = 0.30f; break;
                case "industrial": parkChance = 0.18f; break;
                case "suburb": parkChance = 0.82f; break;
                case "financial": parkChance = 0.55f; break;
                default: parkChance = 0.40f; break;
            }
            return r < parkChance ? "park" : "parking";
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

        // Marks the half-metre cells whose centre falls inside the blocker expanded by margin.
        private static void BlockCellsHalf(byte[] free, int W, int H, float bx, float bz, TownRect r, float margin)
        {
            float x0 = r.minX - margin, x1 = r.maxX + margin;
            float z0 = r.minZ - margin, z1 = r.maxZ + margin;
            int ix0 = (int)Math.Floor((x0 - bx) / PocketCell) - 1, ix1 = (int)Math.Ceiling((x1 - bx) / PocketCell) + 1;
            int iz0 = (int)Math.Floor((z0 - bz) / PocketCell) - 1, iz1 = (int)Math.Ceiling((z1 - bz) / PocketCell) + 1;
            if (ix0 < 0) ix0 = 0; if (ix1 > W - 1) ix1 = W - 1;
            if (iz0 < 0) iz0 = 0; if (iz1 > H - 1) iz1 = H - 1;
            for (int ix = ix0; ix <= ix1; ix++)
            {
                float cx = bx + (ix + 0.5f) * PocketCell;
                if (!(cx > x0 && cx < x1)) continue;
                for (int iz = iz0; iz <= iz1; iz++)
                {
                    float cz = bz + (iz + 0.5f) * PocketCell;
                    if (cz > z0 && cz < z1) free[ix + iz * W] = 0;
                }
            }
        }

        // Largest all-free rectangle of at least minW x minH cells (histogram stack scan,
        // deterministic first-found on ties).
        private static bool LargestFreeRect(byte[] free, int W, int H, int minW, int minH, out int outX, out int outZ, out int outW, out int outH)
        {
            outX = outZ = outW = outH = 0;
            int bestArea = 0;
            int[] heights = new int[W];
            int[] stackX = new int[W + 1];
            int[] stackH = new int[W + 1];
            for (int iz = 0; iz < H; iz++)
            {
                for (int ix = 0; ix < W; ix++) heights[ix] = free[ix + iz * W] != 0 ? heights[ix] + 1 : 0;
                int sp = 0;
                for (int ix = 0; ix <= W; ix++)
                {
                    int h = ix < W ? heights[ix] : 0;
                    int startX = ix;
                    while (sp > 0 && stackH[sp - 1] >= h)
                    {
                        int ph = stackH[sp - 1], px = stackX[sp - 1];
                        sp--;
                        int pw = ix - px;
                        startX = px;
                        if (ph >= minH && pw >= minW)
                        {
                            int area = ph * pw;
                            if (area > bestArea)
                            {
                                bestArea = area;
                                outX = px; outZ = iz - ph + 1; outW = pw; outH = ph;
                            }
                        }
                    }
                    stackX[sp] = startX; stackH[sp] = h; sp++;
                }
            }
            return bestArea > 0;
        }

        private static bool TrimAgainstRect(ref TownRect r, TownRect b, float m, out bool hit)
        {
            hit = false;
            if (!(r.minX - m < b.maxX && r.maxX + m > b.minX && r.minZ - m < b.maxZ && r.maxZ + m > b.minZ)) return true;
            hit = true;
            float cutMaxX = r.maxX - (b.minX - m);
            float cutMinX = (b.maxX + m) - r.minX;
            float cutMaxZ = r.maxZ - (b.minZ - m);
            float cutMinZ = (b.maxZ + m) - r.minZ;
            int side = -1;
            float bestCut = float.MaxValue;
            if (cutMaxX > 0f && cutMaxX < r.Width && cutMaxX < bestCut) { bestCut = cutMaxX; side = 0; }
            if (cutMinX > 0f && cutMinX < r.Width && cutMinX < bestCut) { bestCut = cutMinX; side = 1; }
            if (cutMaxZ > 0f && cutMaxZ < r.Depth && cutMaxZ < bestCut) { bestCut = cutMaxZ; side = 2; }
            if (cutMinZ > 0f && cutMinZ < r.Depth && cutMinZ < bestCut) { bestCut = cutMinZ; side = 3; }
            if (side < 0) return false;
            if (side == 0) r.maxX = b.minX - m;
            else if (side == 1) r.minX = b.maxX + m;
            else if (side == 2) r.maxZ = b.minZ - m;
            else r.minZ = b.maxZ + m;
            return true;
        }

        // Trims a candidate rect inwards (smallest cut first) until it clears every blocker by
        // its margin. Returns false if it shrinks below 8 x 8 m.
        private static bool TrimPocketToFit(GrandTownLayout L, LotGrid grid, ref TownRect r, int di)
        {
            for (int iter = 0; iter < 96; iter++)
            {
                if (r.Width < PocketMinDim - 1e-3f || r.Depth < PocketMinDim - 1e-3f) return false;
                bool hit;
                bool any = false;
                for (int i = 0; i < L.streets.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.streets[i].rect, PocketStreetMargin, out hit)) return false;
                    any = hit;
                }
                for (int i = 0; i < L.places.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.places[i].rect, PocketPlaceMargin, out hit)) return false;
                    any = hit;
                }
                for (int i = 0; i < L.schemeLots.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.schemeLots[i].rect, PocketSchemeMargin, out hit)) return false;
                    any = hit;
                }
                for (int i = 0; i < L.reworkSites.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.reworkSites[i].rect, ReworkMargin, out hit)) return false;
                    any = hit;
                }
                for (int i = 0; i < L.buildings.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.buildings[i].rect, PocketBuildingMargin, out hit)) return false;
                    any = hit;
                }
                for (int i = 0; i < L.pocketLots.Count && !any; i++)
                {
                    if (!TrimAgainstRect(ref r, L.pocketLots[i].rect, PocketBuildingMargin, out hit)) return false;
                    any = hit;
                }
                if (!any) return FitsPocket(L, grid, r, di);
            }
            return false;
        }

        // Reserves interior block courts before any building lot is placed: pocket lots
        // ("parking" / "park") sized 8..11 x 8..9 m in the block interior, kept FrontageRoom away
        // from every level 1-2 street asphalt rect so a full frontage lot still fits on all
        // frontage streets. A second court is reserved in wide blocks when room allows. Courts are
        // scored to avoid leaving unusable 1..8.6 m strips around them. The building generator then
        // fills around the courts.
        private const int PocketReserveCap = 16;
        private const float FrontageRoom = 12.6f;   // 3.1 clearance + 9 m shallowest frontage lot + slack
        private const float BadSideMin = 0.6f;
        private const float BadSideMax = 8.6f;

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
        // before the next street / place / scheme / rework / district edge / existing rect.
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
                float lim = PerpLimit(near, positive, pLo, pHi, 3f);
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

        private static bool TryReserveCourt(GrandTownLayout L, LotGrid grid, int di, int xi, int zi, int salt,
            int wantW, int wantH, string theme, ref int total)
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
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int cw = attempt == 0 ? wantW : 8;
                int ch = attempt == 0 ? wantH : 8;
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
                if (!found) continue;
                int cx = (int)Math.Round(best.CenterX * 10f), cz = (int)Math.Round(best.CenterZ * 10f);
                TownPocketSpec pk = new TownPocketSpec();
                pk.kind = PocketKind(theme, Hash01(cx, cz, salt + 4));
                pk.rect = best;
                L.pocketLots.Add(pk);
                grid.Add(new TownRect(best.minX - PocketGridInset, best.minZ - PocketGridInset, best.maxX + PocketGridInset, best.maxZ + PocketGridInset));
                total++;
                return true;
            }
            return false;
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
                            int ax = (int)Math.Round(midX * 10f), az = (int)Math.Round((zs[zi] + zs[zi + 1]) * 5f);
                            int salt = mix + 4177 + di * 71 + xi * 17 + zi * 13 + pass * 101;
                            float hW = Hash01(ax, az, salt + 1), hH = Hash01(ax + 7, az + 3, salt + 2);
                            int wantW = 8;                    // 8 x 8 m courts keep the paved share small
                            int wantH = 8;
                            TryReserveCourt(L, grid, di, xi, zi, salt, wantW, wantH, d.themeId, ref total);
                        }
                    }
                }
            }
        }

        // Core street-grid blocks (districts 0..2: old town, downtown, motel row). Each x strip
        // between consecutive north-south street centre lines is sliced by the east-west streets
        // that actually span it. Every leftover unbuilt court of at least 8 x 8 m inside a block
        // is turned into a pocket lot (greedy largest-rectangle-first) until the cap is reached.
        private static void FillCoreBlockGaps(GrandTownLayout L, LotGrid grid, int mix, ref int total)
        {
            int minCells = (int)Math.Round(PocketMinDim / PocketCell);
            int maxCells = (int)Math.Round(PocketMaxDim / PocketCell);
            for (int di = 0; di <= 2 && total < PocketLotCap; di++)
            {
                DistrictSpec d = L.districts[di];
                List<float> xs = new List<float>();
                xs.Add(d.bounds.minX); xs.Add(d.bounds.maxX);
                for (int i = 0; i < L.streets.Count; i++)
                {
                    StreetSpec s = L.streets[i];
                    if (s.eastWest) continue;
                    if (s.centerCoord <= d.bounds.minX || s.centerCoord >= d.bounds.maxX) continue;
                    if (s.rect.maxZ <= d.bounds.minZ || s.rect.minZ >= d.bounds.maxZ) continue;
                    if (!xs.Contains(s.centerCoord)) xs.Add(s.centerCoord);
                }
                xs.Sort();
                for (int xi = 0; xi < xs.Count - 1 && total < PocketLotCap; xi++)
                {
                    float x0 = xs[xi], x1 = xs[xi + 1];
                    float midX = (x0 + x1) * 0.5f;
                    List<float> zs = new List<float>();
                    zs.Add(d.bounds.minZ); zs.Add(d.bounds.maxZ);
                    for (int i = 0; i < L.streets.Count; i++)
                    {
                        StreetSpec s = L.streets[i];
                        if (!s.eastWest) continue;
                        if (s.centerCoord <= d.bounds.minZ || s.centerCoord >= d.bounds.maxZ) continue;
                        if (midX < s.from || midX > s.to) continue;
                        if (!zs.Contains(s.centerCoord)) zs.Add(s.centerCoord);
                    }
                    zs.Sort();
                    for (int zi = 0; zi < zs.Count - 1 && total < PocketLotCap; zi++)
                    {
                        float z0 = zs[zi], z1 = zs[zi + 1];
                        float bx = x0, bz = z0;
                        int W = (int)Math.Round((x1 - x0) / PocketCell), H = (int)Math.Round((z1 - z0) / PocketCell);
                        if (W < minCells || H < minCells) continue;
                        byte[] free = new byte[W * H];
                        for (int k = 0; k < free.Length; k++) free[k] = 1;
                        for (int i = 0; i < L.streets.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.streets[i].rect, PocketStreetMargin);
                        for (int i = 0; i < L.places.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.places[i].rect, PocketPlaceMargin);
                        for (int i = 0; i < L.schemeLots.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.schemeLots[i].rect, PocketSchemeMargin);
                        for (int i = 0; i < L.reworkSites.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.reworkSites[i].rect, ReworkMargin);
                        for (int i = 0; i < L.buildings.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.buildings[i].rect, PocketBuildingMargin);
                        for (int i = 0; i < L.pocketLots.Count; i++) BlockCellsHalf(free, W, H, bx, bz, L.pocketLots[i].rect, PocketBuildingMargin + PocketGridInset);
                        int inBlock = 0;
                        while (total < PocketLotCap && inBlock < 4)
                        {
                            int rx, rz, rw, rh;
                            if (!LargestFreeRect(free, W, H, minCells, minCells, out rx, out rz, out rw, out rh)) break;
                            if (rw > maxCells) rw = maxCells;
                            if (rh > maxCells) rh = maxCells;
                            TownRect r = new TownRect(bx + rx * PocketCell, bz + rz * PocketCell,
                                bx + (rx + rw) * PocketCell, bz + (rz + rh) * PocketCell);
                            // consume the scanned cells either way so the scan always terminates
                            for (int cx = rx; cx < rx + rw; cx++)
                                for (int cz = rz; cz < rz + rh; cz++)
                                    free[cx + cz * W] = 0;
                            if (!TrimPocketToFit(L, grid, ref r, di)) continue;
                            string theme = d.themeId;
                            int ax = (int)Math.Round(r.CenterX * 10f), az = (int)Math.Round(r.CenterZ * 10f);
                            int salt = mix + 7919 + di * 53 + xi * 11 + zi * 7;
                            TownPocketSpec pk = new TownPocketSpec();
                            pk.kind = PocketKind(theme, Hash01(ax, az, salt + 1));
                            pk.rect = r;
                            L.pocketLots.Add(pk);
                            grid.Add(new TownRect(r.minX - PocketGridInset, r.minZ - PocketGridInset, r.maxX + PocketGridInset, r.maxZ + PocketGridInset));
                            total++;
                            inBlock++;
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
