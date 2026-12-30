using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    // Pure, deterministic layout contract for the base town. The old 120x60 authored block
    // (x0..120, z0..60) is DISSOLVED: the street grid (Main St, Old Town North/South, Old Town
    // West, East Street) crosses it and the relocated authored landmarks live in the reserved
    // reworkSites (see BaseTownRework). Conventions: world X/Z metres, yaw in degrees where
    // 0 = facing +Z, 90 = +X, 180 = -Z, 270 = -X.

    public enum StreetKind { Avenue, Street, Alley, Boulevard, Highway, Waterfront }

    public enum PlaceKind { Plaza, Park, Water, Pier }

    public enum SchemeLotKind { Pack, Vapes, ChopShop, ShroomCellar, KitchenElixir, BrickPress, Front }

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
            BuildFillers(L, mix);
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

        private static void BuildFillers(GrandTownLayout L, int mix)
        {
            const float cell = 24f;
            for (float cx = L.worldBounds.minX; cx + cell <= L.worldBounds.maxX; cx += cell)
            {
                for (float cz = L.worldBounds.minZ; cz + cell <= L.worldBounds.maxZ; cz += cell)
                {
                    int ix = (int)Math.Round(cx / cell);
                    int iz = (int)Math.Round(cz / cell);
                    float w = 16f + Hash01(ix, iz, mix) * 5f;
                    float d = 16f + Hash01(iz, ix, mix + 7) * 5f;
                    float x0 = cx + 2f + (cell - 4f - w) * 0.5f;
                    float z0 = cz + 2f + (cell - 4f - d) * 0.5f;
                    TownRect r = new TownRect(x0, z0, x0 + w, z0 + d);
                    if (OverlapsAnyStreet(L, r, 3f)) continue;
                    if (OverlapsAnyReworkSite(L, r, 1f)) continue;
                    if (OverlapsAnyPlace(L, r, 2f)) continue;
                    bool hit = false;
                    for (int i = 0; i < L.schemeLots.Count && !hit; i++) hit = r.Overlaps(L.schemeLots[i].rect, 3f);
                    if (hit) continue;
                    int di = L.DistrictAtPoint(r.CenterX, r.CenterZ);
                    if (di < 0) continue;
                    // Must sit entirely in one district.
                    if (L.DistrictAtPoint(r.minX, r.minZ) != di || L.DistrictAtPoint(r.maxX, r.maxZ) != di
                        || L.DistrictAtPoint(r.minX, r.maxZ) != di || L.DistrictAtPoint(r.maxX, r.minZ) != di) continue;

                    float f1 = F1CityGenerator.SampleF1(r.CenterX, r.CenterZ, 30f, mix);
                    TownBuildingLot b = new TownBuildingLot();
                    b.rect = r;
                    b.districtIndex = di;
                    b.unlockLevel = L.districts[di].unlockLevel;
                    b.f1Value = f1;
                    b.stories = StoriesFor(L.districts[di].themeId, f1, Hash01(ix, iz, mix + 3));
                    b.height = b.stories * 3.2f + 0.8f;
                    b.hasNeon = Hash01(ix, iz, mix + 11) > 0.6f;
                    b.colorVariant = (int)(Hash01(ix, iz, mix + 19) * 6f) % 6;
                    b.yaw = YawToNearestStreet(L, r);
                    L.buildings.Add(b);
                }
            }
        }

        private static int StoriesFor(string theme, float f1, float rnd)
        {
            int lo, hi;
            if (theme == "financial") { lo = 8; hi = 22; }
            else if (theme == "downtown") { lo = 3; hi = 9; }
            else if (theme == "suburb") { lo = 1; hi = 2; }
            else if (theme == "industrial") { lo = 1; hi = 3; }
            else if (theme == "waterfront") { lo = 1; hi = 3; }
            else if (theme == "motel") { lo = 1; hi = 3; }
            else { lo = 1; hi = 3; }
            float t = Math.Max(0f, Math.Min(1f, 0.6f * rnd + 0.4f * (1f - Math.Min(1f, f1))));
            return lo + (int)Math.Round(t * (hi - lo));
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

        private static float YawToNearestStreet(GrandTownLayout L, TownRect r)
        {
            float cx = r.CenterX, cz = r.CenterZ, best = float.MaxValue, yaw = 0f;
            for (int i = 0; i < L.streets.Count; i++)
            {
                TownRect s = L.streets[i].rect;
                float nx = Math.Max(s.minX, Math.Min(cx, s.maxX));
                float nz = Math.Max(s.minZ, Math.Min(cz, s.maxZ));
                float dx = nx - cx, dz = nz - cz;
                float d2 = dx * dx + dz * dz;
                if (d2 < best)
                {
                    best = d2;
                    yaw = Math.Abs(dx) > Math.Abs(dz) ? (dx > 0f ? 90f : 270f) : (dz > 0f ? 0f : 180f);
                }
            }
            return yaw;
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
