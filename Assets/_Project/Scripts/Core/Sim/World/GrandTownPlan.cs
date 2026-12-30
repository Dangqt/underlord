using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    // Pure, deterministic layout contract for the base town. The old 120x60 authored block
    // (x0..120, z0..60) is DISSOLVED: the street grid (Main St, Old Town North/South, Old Town
    // West, East Street) crosses it and the relocated authored landmarks live in the reserved
    // reworkSites (see BaseTownRework). Conventions: world X/Z metres, yaw in degrees where
    // 0 = facing +Z, 90 = +X, 180 = -Z, 270 = -X.
    // Filler buildings come from a dense block-filling lot generator: a frontage row on both sides
    // of every street plus back-fill rows behind each frontage lot, split into archetype lots
    // (TownLotKind) per district theme; every lot's yaw faces the street its row runs along.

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
        public bool isInfill;          // true for narrow infill lots placed by the gap-filling pass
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
            BuildFillers(L, grid, mix, ref houseCounter);
            BuildInfill(L, grid, mix, ref houseCounter);
            BuildPocketLots(L, grid, mix);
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
            // East-west
            AddStreet(L, "Main St West", StreetKind.Avenue, 1, true, 30f, -100f, 0f, 12f);
            AddStreet(L, "Main St", StreetKind.Avenue, 1, true, 30f, 0f, 120f, 12f);
            AddStreet(L, "Main St East", StreetKind.Avenue, 2, true, 30f, 120f, 250f, 12f);
            AddStreet(L, "Old Town South", StreetKind.Street, 1, true, -14f, -100f, 170f, 10f);
            AddStreet(L, "Old Town North", StreetKind.Street, 1, true, 65f, -50f, 170f, 10f);
            AddStreet(L, "Hillside Road", StreetKind.Street, 5, true, 30f, -260f, -100f, 12f);
            AddStreet(L, "Foundry Road", StreetKind.Highway, 4, true, 30f, 250f, 380f, 12f);
            AddStreet(L, "Lane A West", StreetKind.Alley, 1, true, 10f, -100f, 0f, 6f);
            AddStreet(L, "Lane A East", StreetKind.Alley, 2, true, 10f, 120f, 170f, 6f);
            AddStreet(L, "Lane B West", StreetKind.Alley, 1, true, 50f, -100f, 0f, 6f);
            AddStreet(L, "Lane B East", StreetKind.Alley, 2, true, 50f, 120f, 170f, 6f);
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
            AddStreet(L, "Founders Spur Ave", StreetKind.Street, 1, false, -50f, -60f, 110f, 10f);
            AddStreet(L, "Old Town West", StreetKind.Avenue, 1, false, 0f, -60f, 110f, 12f);
            AddStreet(L, "East Street", StreetKind.Avenue, 1, false, 120f, -60f, 110f, 12f);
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
            AddPlace(L, "plaza_founders", "Founders Square", PlaceKind.Plaza, new TownRect(-90f, 62f, -60f, 92f));
            AddPlace(L, "plaza_neon", "Neon Plaza", PlaceKind.Plaza, new TownRect(205f, 45f, 240f, 85f));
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
            AddLot(L, SchemeLotKind.Pack, 1, "Founders Spur Ave", false, true, 70f);          // Downtown
            AddLot(L, SchemeLotKind.Vapes, 2, "Motel Row Avenue", false, true, 70f);          // Motel Row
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

        // Reserved footprints for the relocated authored base-town landmarks (translation-only, see BaseTownRework):
        //   motel   : old (4..52, 38..57.6) + (+58, -45)  -> 62..110, -7..12.6   (motel + grow room, north of Old Town South)
        //   row_a   : old (6..62, 2..22)  + (+2, +36)     -> 8..64, 38..58      (Spur + alley still + Hardware + diner gap, south of Old Town North)
        //   carwash : old (62..90, 8..22) + (-54, 0)      -> 8..36, 8..22       (south of Main St)
        //   kiosks  : old (91..115, 15..21.4) + (-51, 0)  -> 40..64, 15..21.4   (vape / chop / kitchen / press / warehouse strip, south of Main St)
        //   shroom  : old (32.4..37.6, 50.2..55.4) + (+38, +21.8) -> 70.4..75.6, 72..77.2 (north of Old Town North)
        private static void BuildReworkSites(GrandTownLayout L)
        {
            AddReworkSite(L, "motel", 60f, -7.5f, 112f, 13.5f);
            AddReworkSite(L, "row_a", 8f, 37f, 65f, 59.5f);
            AddReworkSite(L, "carwash", 8f, 6f, 37f, 23f);
            AddReworkSite(L, "kiosks", 39f, 14f, 65f, 23f);
            AddReworkSite(L, "shroom", 69f, 71f, 77f, 78f);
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
        // spawns back-fill rows behind it (small backyard gap) until the block interior runs out or
        // every obstacle (street, place, scheme lot, rework site, world/district edge) is reached.
        // Streets are visited in an interleaved east-west / north-south order so both street
        // directions get frontage rows. All randomness comes from Hash01 keyed by (along tenths,
        // street/side/row, mix) so the layout is identical for the same (cityId, seed).
        private const float StreetClearance = 3.1f;  // lot near edge from the asphalt edge
        private const float CornerClearance = 3f;    // gap kept clear at both street ends / corners
        private const float ProbeStep = 1f;          // retry step along the frontage when a lot does not fit
        private const float BackGap = 1.6f;          // backyard gap between a frontage lot and its back-fill
        private const float BackGapJitter = 0.8f;
        private const float BuildingGap = 0.3f;      // minimum gap between two building lots
        private const float PlaceMargin = 2f;
        private const float ReworkMargin = 1f;
        private const float SchemeMargin = 3f;
        private const int MaxRows = 8;               // frontage row + up to 7 back-fill rows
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
        }

        // Interleaved street order: east-west, north-south, east-west, ... so both orientations
        // claim frontage rows before the blocks fill up.
        private static int[] StreetOrder(GrandTownLayout L)
        {
            List<int> ew = new List<int>(), ns = new List<int>();
            for (int i = 0; i < L.streets.Count; i++)
            {
                if (L.streets[i].eastWest) ew.Add(i); else ns.Add(i);
            }
            List<int> order = new List<int>();
            int max = Math.Max(ew.Count, ns.Count);
            for (int k = 0; k < max; k++)
            {
                if (k < ew.Count) order.Add(ew[k]);
                if (k < ns.Count) order.Add(ns[k]);
            }
            return order.ToArray();
        }

        // Per-district archetype mix (theme -> kind).
        private static TownLotKind PickKind(string theme, float r)
        {
            if (theme == "oldtown") return r < 0.58f ? TownLotKind.RowShop : (r < 0.86f ? TownLotKind.Townhouse : TownLotKind.Apartment);
            if (theme == "downtown") return r < 0.42f ? TownLotKind.RowShop : (r < 0.80f ? TownLotKind.Apartment : TownLotKind.Tower);
            if (theme == "motel") return r < 0.80f ? TownLotKind.House : TownLotKind.RowShop;
            if (theme == "waterfront") return r < 0.68f ? TownLotKind.Warehouse : TownLotKind.RowShop;
            if (theme == "industrial") return TownLotKind.Warehouse;
            if (theme == "suburb") return r < 0.75f ? TownLotKind.House : TownLotKind.Townhouse;
            if (theme == "financial") return r < 0.62f ? TownLotKind.Tower : TownLotKind.Apartment;
            return TownLotKind.RowShop;
        }

        private static void KindDims(TownLotKind kind, float hW, float hD, out float width, out float depth, out float minWidth, out float maxWidth)
        {
            switch (kind)
            {
                case TownLotKind.RowShop: width = 7f + hW * 6f; depth = 14f + hD * 6f; minWidth = 7f; maxWidth = 13f; break;
                case TownLotKind.Townhouse: width = 7f + hW * 3f; depth = 12f + hD * 4f; minWidth = 7f; maxWidth = 10f; break;
                case TownLotKind.Apartment: width = 12f + hW * 8f; depth = 16f + hD * 8f; minWidth = 12f; maxWidth = 20f; break;
                case TownLotKind.Tower: width = 18f + hW * 8f; depth = 18f + hD * 8f; minWidth = 18f; maxWidth = 26f; break;
                case TownLotKind.Warehouse: width = 18f + hW * 12f; depth = 16f + hD * 8f; minWidth = 18f; maxWidth = 30f; break;
                default: width = 11f + hW * 2f; depth = 11f + hD * 3f; minWidth = 11f; maxWidth = 13f; break;
            }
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
            return PlaceLotAt(L, grid, ref houseCounter, r, yaw, kind, rowIndex, di, theme, stories, neonHash, colorHash, mix, false);
        }

        private static TownBuildingLot PlaceLotAt(GrandTownLayout L, LotGrid grid, ref int houseCounter, TownRect r, float yaw,
            TownLotKind kind, int rowIndex, int di, string theme, int stories, float neonHash, float colorHash, int mix, bool isInfill)
        {
            TownBuildingLot b = new TownBuildingLot();
            b.rect = r;
            b.kind = kind;
            b.districtIndex = di;
            b.unlockLevel = L.districts[di].unlockLevel;
            b.themeId = theme;
            b.stories = stories;
            b.rowIndex = rowIndex;
            b.isInfill = isInfill;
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
                        TownLotKind kind = PickKind(theme, HashFor(ai, key, mix, 5));
                        float w, d, minW, maxW;
                        KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                        if (p + w > end)
                        {
                            if (end - p >= minW) w = end - p; else break;
                        }
                        TownRect r = LotRect(s, sideHigh, p, p + w, near, d);
                        int di;
                        if (!Fits(L, grid, r, out di) || di != sampleDi) { p += ProbeStep; continue; }
                        int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                        TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + w, near, d,
                            rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                        row1[key].Add(lot);
                        rowIndex++;
                        p += w;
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
                                TownLotKind kind = PickKind(theme, HashFor(ai, key, mix, 5));
                                float w, d, minW, maxW;
                                KindDims(kind, HashFor(ai, key, mix, 0), HashFor(ai, key, mix, 1), out w, out d, out minW, out maxW);
                                if (p + w > pend)
                                {
                                    if (pend - p >= minW) w = pend - p; else break;
                                }
                                TownRect r = LotRect(s, sideHigh, p, p + w, near, d);
                                int di;
                                if (!Fits(L, grid, r, out di) || di != sampleDi) { p += ProbeStep; continue; }
                                int stories = StoriesForKind(kind, theme, HashFor(ai, key, mix, 2));
                                TownBuildingLot lot = PlaceLot(L, grid, ref houseCounter, s, si, sideHigh, kind, p, p + w, near, d,
                                    rowIndex, di, theme, stories, HashFor(ai, key, mix, 3), HashFor(ai, key, mix, 4), mix);
                                next.Add(lot);
                                rowIndex++;
                                p += w;
                            }
                        }
                        parents = next;
                        row++;
                    }
                }
            }
        }

        // ---- Infill pass (narrow realistic gap-filler lots + pocket lots) ------------------------
        // After frontage + back-fill rows, a deterministic 4 m raster scans every free anchor point
        // in the world. Each anchor tries up to two candidate lots (frontage along X or along Z) of
        // the district's infill archetype: narrow RowShop/Townhouse (6..9 x 10..14 m), small
        // Warehouse/garage workshops (8..14 x 8..12 m) in industrial/waterfront, House infill
        // (9..11 m wide) in the motel/suburb districts, small Apartment/Tower fill in commercial /
        // financial cores. A lot's yaw always faces the nearest street (verified with the same
        // centre-ray rule the tests use) and every lot passes the regular Fits() invariants.
        // Residual gaps that fit nothing get a TownPocketSpec ("parking" court or "park").
        private const float InfillStep = 2f;
        private const float InfillMaxGap = 120f;      // infill lots still face a street within this gap
        private const float InfillStreetClearance = 3.1f;
        private const int PocketLotCap = 25;
        private const float PocketStep = 1.5f;
        private const float PocketSeparation = 24f;

        private static void InfillKind(string theme, float r, float wR, float dR,
            out TownLotKind kind, out float width, out float depth)
        {
            switch (theme)
            {
                case "oldtown":
                    kind = r < 0.62f ? TownLotKind.RowShop : TownLotKind.Townhouse;
                    width = 6f + wR * 3f; depth = 10f + dR * 4f; return;
                case "downtown":
                    if (r < 0.70f) { kind = TownLotKind.RowShop; width = 6f + wR * 3f; depth = 10f + dR * 4f; }
                    else { kind = TownLotKind.Apartment; width = 12f + wR * 3f; depth = 14f + dR * 4f; }
                    return;
                case "motel":
                    if (r < 0.78f) { kind = TownLotKind.House; width = 9f + wR * 2f; depth = 9f + dR * 3f; }
                    else { kind = TownLotKind.RowShop; width = 6f + wR * 3f; depth = 10f + dR * 4f; }
                    return;
                case "waterfront":
                    if (r < 0.70f) { kind = TownLotKind.Warehouse; width = 8f + wR * 6f; depth = 8f + dR * 4f; }
                    else { kind = TownLotKind.RowShop; width = 6f + wR * 3f; depth = 10f + dR * 4f; }
                    return;
                case "industrial":
                    kind = TownLotKind.Warehouse; width = 8f + wR * 6f; depth = 8f + dR * 4f; return;
                case "suburb":
                    if (r < 0.80f) { kind = TownLotKind.House; width = 9f + wR * 2f; depth = 9f + dR * 3f; }
                    else { kind = TownLotKind.Townhouse; width = 6f + wR * 3f; depth = 10f + dR * 4f; }
                    return;
                case "financial":
                    if (r < 0.58f) { kind = TownLotKind.Apartment; width = 12f + wR * 4f; depth = 14f + dR * 4f; }
                    else { kind = TownLotKind.Tower; width = 18f + wR * 4f; depth = 18f + dR * 4f; }
                    return;
                default:
                    kind = TownLotKind.RowShop; width = 6f + wR * 3f; depth = 10f + dR * 4f; return;
            }
        }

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

        // Ray from (cx, cz) in direction (dx, dz) to the first street asphalt rect hit; -1 if none.
        private static float RayFirstStreetDist(GrandTownLayout L, float cx, float cz, float dx, float dz, out StreetSpec hit)
        {
            float best = float.MaxValue;
            hit = null;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect r = L.streets[i].rect;
                float tmin = float.NegativeInfinity, tmax = float.PositiveInfinity;
                bool miss = false;
                if (dx == 0f) { if (cx < r.minX || cx > r.maxX) miss = true; }
                else
                {
                    float t1 = (r.minX - cx) / dx, t2 = (r.maxX - cx) / dx;
                    if (t1 > t2) { float tt = t1; t1 = t2; t2 = tt; }
                    if (t1 > tmin) tmin = t1;
                    if (t2 < tmax) tmax = t2;
                }
                if (!miss)
                {
                    if (dz == 0f) { if (cz < r.minZ || cz > r.maxZ) miss = true; }
                    else
                    {
                        float t1 = (r.minZ - cz) / dz, t2 = (r.maxZ - cz) / dz;
                        if (t1 > t2) { float tt = t1; t1 = t2; t2 = tt; }
                        if (t1 > tmin) tmin = t1;
                        if (t2 < tmax) tmax = t2;
                    }
                }
                if (miss || tmax < 0f || tmin > tmax) continue;
                float t = tmin < 0f ? 0f : tmin;
                if (t < best) { best = t; hit = L.streets[i]; }
            }
            return hit == null ? -1f : best;
        }

        // Picks the facing quadrant with the smallest gap to the first street hit whose axis runs
        // across the facing direction (yaw 0/180 -> east-west street, yaw 90/270 -> north-south).
        private static bool FaceNearestStreet(GrandTownLayout L, TownRect r, bool frontAlongX, out float yaw, out float gap)
        {
            float cx = r.CenterX, cz = r.CenterZ;
            yaw = 0f; gap = float.MaxValue;
            for (int k = 0; k < 4; k++)
            {
                float dx = k == 1 ? 1f : (k == 3 ? -1f : 0f);
                float dz = k == 0 ? 1f : (k == 2 ? -1f : 0f);
                bool facesZ = dz != 0f;
                if (facesZ != frontAlongX) continue; // frontage along X faces +/-Z, frontage along Z faces +/-X
                StreetSpec hit;
                float dist = RayFirstStreetDist(L, cx, cz, dx, dz, out hit);
                if (hit == null) continue;
                if (hit.eastWest != facesZ) continue; // ray blocked by a crossing street: not a valid frontage
                float half = facesZ ? r.Depth * 0.5f : r.Width * 0.5f;
                float g = dist - half;
                if (g < InfillStreetClearance - 0.5f) continue;
                if (g < gap) { gap = g; yaw = k * 90f; }
            }
            return gap < float.MaxValue;
        }

        // Nearest street to a point: true when it runs east-west (frontage along X).
        private static bool NearestStreetIsEastWest(GrandTownLayout L, float x, float z)
        {
            float best = float.MaxValue;
            bool ew = true;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect r = L.streets[i].rect;
                float dx = x < r.minX ? r.minX - x : (x > r.maxX ? x - r.maxX : 0f);
                float dz = z < r.minZ ? r.minZ - z : (z > r.maxZ ? z - r.maxZ : 0f);
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; ew = L.streets[i].eastWest; }
            }
            return ew;
        }

        private static void BuildInfill(GrandTownLayout L, LotGrid grid, int mix, ref int houseCounter)
        {
            int rowCounter = 0;
            float maxZ = L.worldBounds.maxZ - 6f, maxX = L.worldBounds.maxX - 6f;
            for (float z = L.worldBounds.minZ; z <= maxZ; z += InfillStep)
            {
                for (float x = L.worldBounds.minX; x <= maxX; x += InfillStep)
                {
                    TownRect probe = new TownRect(x + 0.4f, z + 0.4f, x + 0.5f, z + 0.5f);
                    if (grid.Overlaps(probe, 0f)) continue;
                    int di = L.DistrictAtPoint(x + 0.5f, z + 0.5f);
                    if (di < 0) continue;
                    string theme = L.districts[di].themeId;
                    int ax = (int)Math.Round(x * 10f), az = (int)Math.Round(z * 10f);
                    bool nearestEW = NearestStreetIsEastWest(L, x + 0.5f, z + 0.5f);
                    bool placed = false;
                    for (int attempt = 0; attempt < 6 && !placed; attempt++)
                    {
                        int salt = mix + 1709 + attempt * 131;
                        int variant = attempt >> 1;
                        float shrink = variant == 0 ? 1f : (variant == 1 ? 0.7f : 0.45f);
                        TownLotKind kind;
                        float w, d;
                        InfillKind(theme, Hash01(ax, az, salt + 1),
                            Hash01(ax, az, salt + 2) * shrink, Hash01(ax, az, salt + 3) * shrink,
                            out kind, out w, out d);
                        bool frontAlongX = (attempt & 1) == 0 ? nearestEW : !nearestEW;
                        TownRect r = frontAlongX
                            ? new TownRect(x, z, x + w, z + d)
                            : new TownRect(x, z, x + d, z + w);
                        int rdi;
                        if (!Fits(L, grid, r, out rdi) || rdi != di) continue;
                        float yaw, gap;
                        if (!FaceNearestStreet(L, r, frontAlongX, out yaw, out gap) || gap > InfillMaxGap) continue;
                        int stories = StoriesForKind(kind, theme, Hash01(ax, az, salt + 4));
                        PlaceLotAt(L, grid, ref houseCounter, r, yaw, kind, rowCounter, di, theme, stories,
                            Hash01(ax, az, salt + 5), Hash01(ax, az, salt + 6), mix, true);
                        rowCounter++;
                        placed = true;
                    }
                }
            }
        }

        private static bool FitsPocket(GrandTownLayout L, LotGrid grid, TownRect r, int districtIndex)
        {
            if (r.minX < L.worldBounds.minX || r.maxX > L.worldBounds.maxX
                || r.minZ < L.worldBounds.minZ || r.maxZ > L.worldBounds.maxZ) return false;
            if (OverlapsAnyStreet(L, r, 2.5f)) return false;
            if (OverlapsAnyPlace(L, r, 1f)) return false;
            if (OverlapsAnyReworkSite(L, r, ReworkMargin)) return false;
            for (int i = 0; i < L.schemeLots.Count; i++)
            {
                if (r.Overlaps(L.schemeLots[i].rect, 1.5f)) return false;
            }
            if (grid.Overlaps(r, 0.25f)) return false;
            if (L.DistrictAtPoint(r.CenterX, r.CenterZ) != districtIndex) return false;
            if (L.DistrictAtPoint(r.minX, r.minZ) != districtIndex || L.DistrictAtPoint(r.maxX, r.maxZ) != districtIndex
                || L.DistrictAtPoint(r.minX, r.maxZ) != districtIndex || L.DistrictAtPoint(r.maxX, r.minZ) != districtIndex) return false;
            return true;
        }

        private static void BuildPocketLots(GrandTownLayout L, LotGrid grid, int mix)
        {
            // Spread pocket lots over the districts (caps tuned so the 25 total covers every core
            // block: downtown's thin mid-block strips get parking courts, residential gaps get parks).
            int[] caps = { 2, 4, 2, 3, 2, 2, 2 };
            int total = 0;
            for (int di = 0; di < L.districts.Count && total < PocketLotCap; di++)
            {
                DistrictSpec d = L.districts[di];
                TownRect b = d.bounds;
                string theme = d.themeId;
                int cap = di < caps.Length ? caps[di] : 2;
                int placedHere = 0;
                float zMax = b.maxZ - 5f, xMax = b.maxX - 5f;
                for (float z = b.minZ + 0.5f; z <= zMax && placedHere < cap && total < PocketLotCap; z += PocketStep)
                {
                    for (float x = b.minX + 0.5f; x <= xMax && placedHere < cap && total < PocketLotCap; x += PocketStep)
                    {
                        TownRect probe = new TownRect(x + 0.25f, z + 0.25f, x + 0.35f, z + 0.35f);
                        if (grid.Overlaps(probe, 0f)) continue;
                        if (L.DistrictAtPoint(x + 0.5f, z + 0.5f) != di) continue;
                        int ax = (int)Math.Round(x * 10f), az = (int)Math.Round(z * 10f);
                        int salt = mix + 7307 + di * 37;
                        string kind = PocketKind(theme, Hash01(ax, az, salt + 1));
                        float w = 5f + Hash01(ax, az, salt + 2) * 5f;
                        float dp = 4.8f + Hash01(ax, az, salt + 3) * 3.2f;
                        for (int variant = 0; variant < 3 && placedHere < cap && total < PocketLotCap; variant++)
                        {
                            float vw = variant == 2 ? 5.2f : w;
                            float vd = variant == 0 ? dp : 5.0f;
                            TownRect r = new TownRect(x, z, x + vw, z + vd);
                            bool tooClose = false;
                            for (int k = 0; k < L.pocketLots.Count; k++)
                            {
                                float dcx = L.pocketLots[k].rect.CenterX - r.CenterX;
                                float dcz = L.pocketLots[k].rect.CenterZ - r.CenterZ;
                                if (dcx * dcx + dcz * dcz < PocketSeparation * PocketSeparation) { tooClose = true; break; }
                            }
                            if (tooClose) continue;
                            if (!FitsPocket(L, grid, r, di)) continue;
                            TownPocketSpec p = new TownPocketSpec();
                            p.kind = kind;
                            p.rect = r;
                            L.pocketLots.Add(p);
                            grid.Add(r);
                            placedHere++;
                            total++;
                            break;
                        }
                    }
                }
            }
            FillCoreBlockGaps(L, grid, mix, ref total);
        }

        // Core street-grid blocks (districts 0..2: old town, downtown, motel row). Each x strip
        // between consecutive north-south street centre lines is sliced by the east-west streets
        // that actually span it. Any block with no building and no pocket lot gets a minimal pocket
        // lot when a gap fits (guarantees no empty block in the core).
        private static void FillCoreBlockGaps(GrandTownLayout L, LotGrid grid, int mix, ref int total)
        {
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
                        bool covered = false;
                        for (int i = 0; i < L.buildings.Count && !covered; i++)
                        {
                            float cx = L.buildings[i].rect.CenterX, cz = L.buildings[i].rect.CenterZ;
                            if (cx >= x0 && cx < x1 && cz >= z0 && cz < z1) covered = true;
                        }
                        for (int i = 0; i < L.pocketLots.Count && !covered; i++)
                        {
                            float cx = L.pocketLots[i].rect.CenterX, cz = L.pocketLots[i].rect.CenterZ;
                            if (cx >= x0 && cx < x1 && cz >= z0 && cz < z1) covered = true;
                        }
                        if (covered) continue;
                        string theme = d.themeId;
                        bool placed = false;
                        for (float z = z0 + 0.5f; z < z1 && !placed; z += 1f)
                        {
                            for (float x = x0 + 0.5f; x < x1 && !placed; x += 1f)
                            {
                                int ax = (int)Math.Round(x * 10f), az = (int)Math.Round(z * 10f);
                                int salt = mix + 7919 + di * 53 + xi * 11 + zi * 7;
                                string kind = PocketKind(theme, Hash01(ax, az, salt + 1));
                                float[] dimsW = { 5.2f, 6.0f, 5.0f, 7.0f };
                                float[] dimsD = { 5.0f, 4.8f, 6.0f, 5.0f };
                                for (int v = 0; v < dimsW.Length && !placed; v++)
                                {
                                    TownRect r = new TownRect(x, z, x + dimsW[v], z + dimsD[v]);
                                    if (r.CenterX < x0 || r.CenterX >= x1 || r.CenterZ < z0 || r.CenterZ >= z1) continue;
                                    if (!FitsPocket(L, grid, r, di)) continue;
                                    TownPocketSpec p = new TownPocketSpec();
                                    p.kind = kind;
                                    p.rect = r;
                                    L.pocketLots.Add(p);
                                    grid.Add(r);
                                    total++;
                                    placed = true;
                                }
                            }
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
