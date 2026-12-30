using System;
using System.Collections.Generic;

namespace Underlord.Core
{
    public enum CityDistrictKind
    {
        Road = 0,
        Plaza = 1,
        Residential = 2,
        Commercial = 3,
        Industrial = 4,
        DowntownTower = 5
    }

    public sealed class CitySizeSpec
    {
        public string sizeLabel;
        public int gridHalfExtent;       // lots from -gridHalfExtent .. +gridHalfExtent
        public float lotSize;            // metres per lot cell
        public float f1CellSize;         // Worley F1 feature cell size in metres
        public float roadEdgeThreshold;  // (F2 - F1) < threshold -> road corridor
        public int minStories;
        public int maxStories;
        public float towerF1Cutoff;      // low F1 near cell center -> downtown tower
    }

    public sealed class RoadArterySpec
    {
        public bool isEastWest;   // true = runs along X at fixed worldZ; false = runs along Z at fixed worldX
        public int gridIndex;     // gz for East-West, gx for North-South
        public float centerCoord; // worldZ for East-West, worldX for North-South
        public float width;       // asphalt roadbed width in metres
        public float length;      // span length in metres
        public bool isPrimary;    // true for central boulevard (gx==0) and main cross avenue (gz==0)
        public string roadName;
    }

    public sealed class DistrictZoneSpec
    {
        public int unlockLevel;   // 1..5
        public string id;
        public string name;
        public float centerX;     // hub / plaza anchor X
        public float centerZ;     // hub / plaza anchor Z
        public float gateX;       // checkpoint archway X (unused for level 1)
        public float gateZ;       // checkpoint archway Z (unused for level 1)
        public bool gateFacesZ;   // true = arch spans X (blocks Z road); false = arch spans Z (blocks X road)
        public int buildingCount;
    }

    public sealed class CityBuildingSpec
    {
        public float worldX;
        public float worldZ;
        public float width;
        public float depth;
        public float height;
        public int stories;
        public CityDistrictKind district;
        public int districtUnlockLevel;  // 1..5
        public string districtName;
        public float f1Value;
        public bool hasNeon;
        public int colorVariant;
    }

    public sealed class GeneratedCityLayout
    {
        public string cityId;
        public int unlockLevel;
        public int seed;
        public CitySizeSpec sizeSpec;
        public float totalWidth;
        public float totalDepth;
        public float spawnX;
        public float spawnZ;
        public float plazaHalfSize;
        public readonly List<CityBuildingSpec> buildings = new List<CityBuildingSpec>();
        public readonly List<RoadArterySpec> roads = new List<RoadArterySpec>();
        public readonly List<DistrictZoneSpec> districts = new List<DistrictZoneSpec>();
    }

    /// <summary>
    /// Deterministic 2D Worley / Cellular F1 (and F2) noise + procedural multi-street,
    /// multi-district Schedule I-style city layout generator. Engine-free (pure BCL) so it is
    /// 100% deterministic and unit-tested in CoreVerifier.
    ///
    /// Layout features:
    ///   - Multi-street grid: multiple East-West avenues + multiple North-South cross streets
    ///   - Central Town Square / Plaza (|gx| &lt;= 1 &amp;&amp; |gz| &lt;= 1)
    ///   - Worley F2-F1 organic alley cuts breaking up interior blocks
    ///   - 5 distinct level-gated districts mapped spatially across the city (Unlock Lv 1..5):
    ///       1: Old Motel &amp; Roadhouse Quarter (central-south)
    ///       2: Downtown Commercial Strip (central-north)
    ///       3: Harbor Docks &amp; Warehouse Row (west waterfront)
    ///       4: Neon Bayou &amp; Suburbia Heights (east)
    ///       5: Financial Skyline &amp; Industrial Foundry (far north / outer ring)
    /// </summary>
    public static class F1CityGenerator
    {
        public const string District1Name = "Old Motel & Roadhouse Quarter";
        public const string District2Name = "Downtown Commercial Strip";
        public const string District3Name = "Harbor Docks & Warehouse Row";
        public const string District4Name = "Neon Bayou & Suburbia Heights";
        public const string District5Name = "Financial Skyline & Industrial Foundry";

        private static readonly string[] NorthSouthNames =
        {
            "Harbor Front Rd", "Foundry Ave", "Main Boulevard", "Bayou Way", "Skyline Pkwy", "Dockside St", "Crest Ave"
        };

        private static readonly string[] EastWestNames =
        {
            "Motel Row", "Mercer Cross St", "Central Avenue", "Market Street", "Financial Pkwy", "Pier Rd", "Summit Blvd"
        };

        /// <summary>
        /// Samples 2D Worley cellular noise at (x, z), returning F1 (nearest feature distance,
        /// normalized to cell units ~0..1.1) and F2 (second-nearest feature distance).
        /// </summary>
        public static void SampleF1F2(float x, float z, float cellSize, int seed, out float f1, out float f2)
        {
            if (cellSize <= 0.001f) cellSize = 1f;
            float gx = x / cellSize;
            float gz = z / cellSize;
            int ix = (int)Math.Floor(gx);
            int iz = (int)Math.Floor(gz);

            float best1 = 999f;
            float best2 = 999f;

            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = ix + dx;
                    int cz = iz + dz;
                    float jx = Hash01(cx, cz, seed);
                    float jz = Hash01(cx, cz, seed ^ 0x5bd1e995);
                    float px = cx + 0.12f + jx * 0.76f;
                    float pz = cz + 0.12f + jz * 0.76f;
                    float ddx = px - gx;
                    float ddz = pz - gz;
                    float dist = (float)Math.Sqrt(ddx * ddx + ddz * ddz);
                    if (dist < best1)
                    {
                        best2 = best1;
                        best1 = dist;
                    }
                    else if (dist < best2)
                    {
                        best2 = dist;
                    }
                }
            }

            f1 = best1;
            f2 = best2;
        }

        /// <summary>Convenience wrapper returning Worley F1 distance only.</summary>
        public static float SampleF1(float x, float z, float cellSize, int seed)
        {
            float f1, f2;
            SampleF1F2(x, z, cellSize, seed, out f1, out f2);
            return f1;
        }

        /// <summary>Returns city size parameters scaled by unlockLevel (Tier 1..8).</summary>
        public static CitySizeSpec SpecForTier(int unlockLevel)
        {
            int tier = unlockLevel < 1 ? 1 : (unlockLevel > 8 ? 8 : unlockLevel);
            if (tier <= 2)
            {
                return new CitySizeSpec
                {
                    sizeLabel = "Small Outpost",
                    gridHalfExtent = 4,
                    lotSize = 11f,
                    f1CellSize = 36f,
                    roadEdgeThreshold = 0.12f,
                    minStories = 1,
                    maxStories = 3,
                    towerF1Cutoff = 0.24f
                };
            }
            if (tier <= 4)
            {
                return new CitySizeSpec
                {
                    sizeLabel = "Mid-Size City",
                    gridHalfExtent = 6,
                    lotSize = 11f,
                    f1CellSize = 42f,
                    roadEdgeThreshold = 0.11f,
                    minStories = 1,
                    maxStories = 5,
                    towerF1Cutoff = 0.30f
                };
            }
            if (tier <= 6)
            {
                return new CitySizeSpec
                {
                    sizeLabel = "Large Regional Hub",
                    gridHalfExtent = 8,
                    lotSize = 11.5f,
                    f1CellSize = 48f,
                    roadEdgeThreshold = 0.10f,
                    minStories = 2,
                    maxStories = 8,
                    towerF1Cutoff = 0.34f
                };
            }
            if (tier == 7)
            {
                return new CitySizeSpec
                {
                    sizeLabel = "Industrial Mega-Basin",
                    gridHalfExtent = 9,
                    lotSize = 12f,
                    f1CellSize = 54f,
                    roadEdgeThreshold = 0.10f,
                    minStories = 2,
                    maxStories = 11,
                    towerF1Cutoff = 0.38f
                };
            }
            // Tier 8 (New York Metropolis)
            return new CitySizeSpec
            {
                sizeLabel = "Metropolis Skyline",
                gridHalfExtent = 11,
                lotSize = 12f,
                f1CellSize = 60f,
                roadEdgeThreshold = 0.09f,
                minStories = 3,
                maxStories = 16,
                towerF1Cutoff = 0.44f
            };
        }

        /// <summary>Generates a complete deterministic multi-street, multi-district city layout using Worley F1 noise.</summary>
        public static GeneratedCityLayout Generate(string cityId, int unlockLevel)
        {
            string id = string.IsNullOrEmpty(cityId) ? "procedural_city" : cityId;
            int seed = StableSeed(id);
            CitySizeSpec spec = SpecForTier(unlockLevel);
            int halfExtent = spec.gridHalfExtent;
            float lot = spec.lotSize;

            float totalSpan = (halfExtent * 2 + 1) * lot;
            GeneratedCityLayout layout = new GeneratedCityLayout
            {
                cityId = id,
                unlockLevel = unlockLevel,
                seed = seed,
                sizeSpec = spec,
                totalWidth = totalSpan,
                totalDepth = totalSpan,
                spawnX = 0f,
                spawnZ = -lot * 0.45f,
                plazaHalfSize = lot * 1.42f
            };

            // 1. Multi-street arterial grid: every 3 lots strictly inside the city perimeter
            //    Always guarantees at least 3 North-South streets and 3 East-West avenues.
            HashSet<int> nsRoadIndices = new HashSet<int>();
            HashSet<int> ewRoadIndices = new HashSet<int>();
            int nsNameIdx = 0;
            int ewNameIdx = 0;

            for (int g = -halfExtent + 1; g <= halfExtent - 1; g++)
            {
                if (g % 3 != 0) continue;
                bool primary = (g == 0);
                float roadWidth = primary ? 8.2f : 6.6f;

                nsRoadIndices.Add(g);
                layout.roads.Add(new RoadArterySpec
                {
                    isEastWest = false,
                    gridIndex = g,
                    centerCoord = g * lot,
                    width = roadWidth,
                    length = totalSpan,
                    isPrimary = primary,
                    roadName = primary ? "Main Boulevard" : NorthSouthNames[(nsNameIdx++) % NorthSouthNames.Length]
                });

                ewRoadIndices.Add(g);
                layout.roads.Add(new RoadArterySpec
                {
                    isEastWest = true,
                    gridIndex = g,
                    centerCoord = g * lot,
                    width = roadWidth,
                    length = totalSpan,
                    isPrimary = primary,
                    roadName = primary ? "Central Avenue" : EastWestNames[(ewNameIdx++) % EastWestNames.Length]
                });
            }

            // 2. Spatial thresholds for the 5 level-gated districts (scaled by gridHalfExtent)
            int northCut = Math.Max(4, (int)Math.Ceiling(halfExtent * 0.60f));
            if (northCut > halfExtent) northCut = halfExtent;
            int westCut = -Math.Max(2, (int)Math.Floor(halfExtent * 0.48f));
            int eastCut = Math.Max(2, (int)Math.Floor(halfExtent * 0.48f));

            DistrictZoneSpec[] zones =
            {
                new DistrictZoneSpec
                {
                    unlockLevel = 1,
                    id = "old_motel",
                    name = District1Name,
                    centerX = 0f,
                    centerZ = -Math.Max(2, halfExtent / 2) * lot,
                    gateX = 0f,
                    gateZ = 0f,
                    gateFacesZ = true
                },
                new DistrictZoneSpec
                {
                    unlockLevel = 2,
                    id = "downtown_strip",
                    name = District2Name,
                    centerX = 0f,
                    centerZ = Math.Max(2, (northCut - 1)) * lot * 0.68f,
                    gateX = 0f,
                    gateZ = 1.55f * lot,
                    gateFacesZ = true
                },
                new DistrictZoneSpec
                {
                    unlockLevel = 3,
                    id = "harbor_docks",
                    name = District3Name,
                    centerX = (westCut - 0.5f) * lot,
                    centerZ = 0f,
                    gateX = (westCut + 0.5f) * lot,
                    gateZ = 0f,
                    gateFacesZ = false
                },
                new DistrictZoneSpec
                {
                    unlockLevel = 4,
                    id = "suburbia_heights",
                    name = District4Name,
                    centerX = (eastCut + 0.5f) * lot,
                    centerZ = 0f,
                    gateX = (eastCut - 0.5f) * lot,
                    gateZ = 0f,
                    gateFacesZ = false
                },
                new DistrictZoneSpec
                {
                    unlockLevel = 5,
                    id = "financial_skyline",
                    name = District5Name,
                    centerX = 0f,
                    centerZ = (northCut + 0.1f) * lot,
                    gateX = 0f,
                    gateZ = (northCut - 0.5f) * lot,
                    gateFacesZ = true
                }
            };

            float maxRadius = halfExtent * lot;

            // 3. Populate city blocks with Worley F1-driven buildings tagged by district
            for (int gz = -halfExtent; gz <= halfExtent; gz++)
            {
                if (ewRoadIndices.Contains(gz)) continue;

                for (int gx = -halfExtent; gx <= halfExtent; gx++)
                {
                    if (nsRoadIndices.Contains(gx)) continue;

                    // Central Town Square / Plaza (|gx| <= 1 && |gz| <= 1) stays open
                    if (Math.Abs(gx) <= 1 && Math.Abs(gz) <= 1) continue;

                    float wx = gx * lot;
                    float wz = gz * lot;

                    // Soft circular/organic outer edge falloff (preserve north skyline & harbor edge)
                    float radial = (float)Math.Sqrt(wx * wx + wz * wz) / (maxRadius + 0.01f);
                    if (radial > 1.12f) continue;

                    float f1, f2;
                    SampleF1F2(wx, wz, spec.f1CellSize, seed, out f1, out f2);
                    float edgeDist = f2 - f1;

                    // Worley F2-F1 ridge -> organic alley opening inside larger blocks
                    if (edgeDist < spec.roadEdgeThreshold && Math.Abs(gx) > 1 && Math.Abs(gz) > 1 && gz < northCut)
                    {
                        continue;
                    }

                    // Secondary F1 octave for micro-variation in lot footprint & height
                    float f1Detail = SampleF1(wx, wz, spec.f1CellSize * 0.45f, seed ^ 0x27d4eb2d);

                    // Assign district (1..5) using spatial zones + gentle Worley F1 variation
                    int dLevel = ClassifyDistrict(gx, gz, halfExtent, northCut, westCut, eastCut, radial, f1);
                    DistrictZoneSpec zone = zones[dLevel - 1];
                    zone.buildingCount++;

                    float centerBoost = Math.Max(0f, 1f - radial * 0.85f);
                    float density01 = Clamp01((1f - f1 * 1.15f) * 0.72f + centerBoost * 0.45f - f1Detail * 0.12f);

                    CityDistrictKind kind;
                    int stories;
                    float padBase = 1.5f + Hash01(gx, gz, seed ^ 0x165667b1) * 1.4f;
                    float storyH = 3.3f;
                    bool hasNeon;

                    switch (dLevel)
                    {
                        case 1: // Old Motel & Roadhouse Quarter
                            kind = (Math.Abs(gx) <= 2) ? CityDistrictKind.Commercial : CityDistrictKind.Residential;
                            stories = 1 + (int)Math.Round(density01 * Math.Min(2, Math.Max(1, spec.maxStories - 1)), MidpointRounding.AwayFromZero);
                            if (stories > 3) stories = 3;
                            hasNeon = (Math.Abs(gx) <= 2) || (Hash01(gx, gz, seed ^ 0x41a7) > 0.55f);
                            break;

                        case 2: // Downtown Commercial Strip
                            kind = (f1 <= spec.towerF1Cutoff && spec.maxStories >= 5) ? CityDistrictKind.DowntownTower : CityDistrictKind.Commercial;
                            stories = Math.Max(2, spec.minStories + (int)Math.Round(density01 * Math.Min(5, spec.maxStories - spec.minStories + 1), MidpointRounding.AwayFromZero));
                            if (stories > Math.Max(4, spec.maxStories)) stories = Math.Max(4, spec.maxStories);
                            hasNeon = true;
                            break;

                        case 3: // Harbor Docks & Warehouse Row
                            kind = CityDistrictKind.Industrial;
                            stories = 1 + (int)(Hash01(gx, gz, seed ^ 0x2b992dd) * 2.2f);
                            if (stories > 3) stories = 3;
                            padBase = 1.1f + Hash01(gx, gz, seed ^ 0x165667b1) * 1.0f; // broader warehouse footprints
                            storyH = 3.8f;
                            hasNeon = (Hash01(gx, gz, seed ^ 0x77b1) > 0.72f);
                            break;

                        case 4: // Neon Bayou & Suburbia Heights
                            kind = CityDistrictKind.Residential;
                            stories = 1 + (Hash01(gx, gz, seed ^ 0x517cc1b) > 0.45f ? 1 : 0);
                            padBase = 2.4f + Hash01(gx, gz, seed ^ 0x165667b1) * 1.5f; // yards around suburban homes
                            storyH = 3.1f;
                            hasNeon = (Math.Abs(gz) <= 2) && (Hash01(gx, gz, seed ^ 0x9e3779b) > 0.50f);
                            break;

                        default: // 5: Financial Skyline & Industrial Foundry
                            bool isFoundry = (Math.Abs(gx) >= eastCut) && (Hash01(gx, gz, seed ^ 0x6c8e9cf) > 0.55f);
                            kind = isFoundry ? CityDistrictKind.Industrial : CityDistrictKind.DowntownTower;
                            int skylineMin = Math.Max(8, spec.minStories + 4);
                            int skylineMax = Math.Max(12, Math.Min(16, spec.maxStories + 5));
                            if (skylineMax < skylineMin) skylineMax = skylineMin + 2;
                            stories = isFoundry
                                ? (4 + (int)Math.Round(density01 * 4f, MidpointRounding.AwayFromZero))
                                : (skylineMin + (int)Math.Round(density01 * (skylineMax - skylineMin), MidpointRounding.AwayFromZero));
                            storyH = isFoundry ? 3.7f : 3.65f;
                            hasNeon = true;
                            break;
                    }

                    if (stories < 1) stories = 1;
                    float w = Math.Max(4.2f, lot - padBase);
                    float d = Math.Max(4.2f, lot - padBase);
                    float h = stories * storyH + Hash01(gx, gz, seed ^ 0x7f4a7c15) * 1.3f;

                    layout.buildings.Add(new CityBuildingSpec
                    {
                        worldX = wx,
                        worldZ = wz,
                        width = w,
                        depth = d,
                        height = h,
                        stories = stories,
                        district = kind,
                        districtUnlockLevel = dLevel,
                        districtName = zone.name,
                        f1Value = f1,
                        hasNeon = hasNeon,
                        colorVariant = (int)(Hash01(gx, gz, seed ^ 0x3c6ef372) * 4f) % 4
                    });
                }
            }

            for (int i = 0; i < zones.Length; i++)
            {
                layout.districts.Add(zones[i]);
            }

            return layout;
        }

        private static int ClassifyDistrict(int gx, int gz, int halfExtent, int northCut, int westCut, int eastCut, float radial, float f1)
        {
            // District 5: Far north Financial Skyline & Industrial Foundry (plus outer-north ring on large cities)
            if (gz >= northCut || (halfExtent >= 8 && radial > 0.90f && gz >= 2 && f1 < 0.48f))
            {
                return 5;
            }

            // District 3: West Waterfront Harbor Docks & Warehouse Row
            if (gx <= westCut)
            {
                return 3;
            }

            // District 4: East Neon Bayou & Suburbia Heights
            if (gx >= eastCut)
            {
                return 4;
            }

            // District 2: Central-North Downtown Commercial Strip
            if (gz > 0)
            {
                return 2;
            }

            // District 1: Central-South Old Motel & Roadhouse Quarter
            return 1;
        }

        private static int StableSeed(string s)
        {
            unchecked
            {
                int h = (int)2166136261;
                for (int i = 0; i < s.Length; i++)
                {
                    h ^= s[i];
                    h *= 16777619;
                }
                return h;
            }
        }

        private static float Hash01(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(z * 668265263) ^ (uint)seed;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0x00FFFFFFu) / 16777216f;
            }
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }
    }
}
