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

    public sealed class CityBuildingSpec
    {
        public float worldX;
        public float worldZ;
        public float width;
        public float depth;
        public float height;
        public int stories;
        public CityDistrictKind district;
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
        public readonly List<CityBuildingSpec> buildings = new List<CityBuildingSpec>();
    }

    /// <summary>
    /// Deterministic 2D Worley / Cellular F1 (and F2) noise + procedural multi-size city layout
    /// generator. Engine-free (pure BCL) so it is 100% deterministic and unit-tested in CoreVerifier.
    ///
    /// How F1 noise drives the city:
    ///   - Low F1 (close to a Voronoi feature center) -> dense Downtown Towers &amp; commercial cores
    ///   - Mid F1 -> 2..4 story storefronts, residential &amp; industrial blocks
    ///   - Small (F2 - F1) (Voronoi cell ridges) -> organic city avenues &amp; cross-streets
    ///   - City size &amp; skyline height scale with unlockLevel (Tier 1..8: Small Town -&gt; Metropolis)
    /// </summary>
    public static class F1CityGenerator
    {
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
                    roadEdgeThreshold = 0.14f,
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
                    roadEdgeThreshold = 0.13f,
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
                    roadEdgeThreshold = 0.12f,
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
                    roadEdgeThreshold = 0.11f,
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
                roadEdgeThreshold = 0.10f,
                minStories = 3,
                maxStories = 16,
                towerF1Cutoff = 0.44f
            };
        }

        /// <summary>Generates a complete deterministic city layout using Worley F1 noise.</summary>
        public static GeneratedCityLayout Generate(string cityId, int unlockLevel)
        {
            string id = string.IsNullOrEmpty(cityId) ? "procedural_city" : cityId;
            int seed = StableSeed(id);
            CitySizeSpec spec = SpecForTier(unlockLevel);

            GeneratedCityLayout layout = new GeneratedCityLayout
            {
                cityId = id,
                unlockLevel = unlockLevel,
                seed = seed,
                sizeSpec = spec,
                totalWidth = (spec.gridHalfExtent * 2 + 1) * spec.lotSize,
                totalDepth = (spec.gridHalfExtent * 2 + 1) * spec.lotSize,
                spawnX = 0f,
                spawnZ = 0f
            };

            float maxRadius = spec.gridHalfExtent * spec.lotSize;

            for (int gz = -spec.gridHalfExtent; gz <= spec.gridHalfExtent; gz++)
            {
                for (int gx = -spec.gridHalfExtent; gx <= spec.gridHalfExtent; gx++)
                {
                    // Keep a clean central boulevard (gx == 0) and spawn plaza (|gx|<=1, gz==0)
                    if (gx == 0 || (Math.Abs(gx) <= 1 && gz == 0)) continue;
                    // Cross avenue every 4 blocks for walkable city grid
                    if (gz != 0 && gz % 4 == 0) continue;

                    float wx = gx * spec.lotSize;
                    float wz = gz * spec.lotSize;

                    // Soft circular/organic city edge falloff
                    float radial = (float)Math.Sqrt(wx * wx + wz * wz) / (maxRadius + 0.01f);
                    if (radial > 1.08f) continue;

                    float f1, f2;
                    SampleF1F2(wx, wz, spec.f1CellSize, seed, out f1, out f2);
                    float edgeDist = f2 - f1;

                    // Worley F2-F1 ridge -> organic road/alley opening
                    if (edgeDist < spec.roadEdgeThreshold && Math.Abs(gx) > 1) continue;

                    // Secondary F1 octave for micro-variation in lot footprint & height
                    float f1Detail = SampleF1(wx, wz, spec.f1CellSize * 0.45f, seed ^ 0x27d4eb2d);

                    // Low F1 (near Voronoi hub) + central proximity = tall downtown towers
                    float centerBoost = Math.Max(0f, 1f - radial * 0.85f);
                    float density01 = Clamp01((1f - f1 * 1.15f) * 0.72f + centerBoost * 0.45f - f1Detail * 0.12f);

                    CityDistrictKind district;
                    if (f1 <= spec.towerF1Cutoff && radial < 0.72f)
                        district = CityDistrictKind.DowntownTower;
                    else if (Math.Abs(gx) <= 2 || density01 > 0.52f)
                        district = CityDistrictKind.Commercial;
                    else if (radial > 0.78f)
                        district = CityDistrictKind.Industrial;
                    else
                        district = CityDistrictKind.Residential;

                    int storyRange = spec.maxStories - spec.minStories;
                    int stories = spec.minStories + (int)Math.Round(density01 * storyRange, MidpointRounding.AwayFromZero);
                    if (district == CityDistrictKind.DowntownTower)
                        stories = Math.Max(stories, Math.Min(spec.maxStories, spec.minStories + (int)Math.Ceiling(storyRange * 0.65f)));
                    if (stories < 1) stories = 1;

                    float pad = 1.6f + Hash01(gx, gz, seed ^ 0x165667b1) * 1.6f;
                    float w = Math.Max(4.5f, spec.lotSize - pad);
                    float d = Math.Max(4.5f, spec.lotSize - pad);
                    float storyH = district == CityDistrictKind.DowntownTower ? 3.6f : 3.3f;
                    float h = stories * storyH + Hash01(gx, gz, seed ^ 0x7f4a7c15) * 1.4f;

                    layout.buildings.Add(new CityBuildingSpec
                    {
                        worldX = wx,
                        worldZ = wz,
                        width = w,
                        depth = d,
                        height = h,
                        stories = stories,
                        district = district,
                        f1Value = f1,
                        hasNeon = district == CityDistrictKind.Commercial || district == CityDistrictKind.DowntownTower,
                        colorVariant = (int)(Hash01(gx, gz, seed ^ 0x3c6ef372) * 4f) % 4
                    });
                }
            }

            return layout;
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
