// CityStructureLayout.cs - UNDERLORD: pure (engine-free) F1/F2 Worley city-structure layout core.
//
// Compiled twice: by Unity as part of the Editor assembly (Editor/CityStructureBuilder.cs uses it) and by the
// offline .NET 6 harness Tools/CityLayoutVerifier. NO UnityEngine / UnityEditor references: only System.* and
// System.Collections.Generic. Deterministic: all randomness comes from a local SplitMix64 stream seeded from the
// city id + unlockLevel, so the same seed always produces the same layout hash.
//
// Algorithm (docs/art/cities/README.md):
//   1. Sites: jittered grid of feature points (GridW x GridH, spacing CellM, jitter +/-Jitter*CellM per axis).
//   2. Raster (RasterM = 2 m): per pixel F1 (nearest site) / F2 (second nearest). A pixel is STREET where
//      F2 - F1 < StreetHalfWidth (the Voronoi-boundary ribbon), plus an outer ring road, plus 1-2 axis-aligned
//      arterial cuts. SIDEWALK = non-street pixels within SidewalkM of a street pixel. BLOCK interior = the rest;
//      blocks = 4-connected components of interior pixels (>= MinBlockM2), each labelled by its nearest site.
//   3. Districts: each block is assigned to one of the city's districts by angle around the city centre
//      (sector of 360/D degrees, rotated by a seed offset) + a low-frequency seeded noise term so the sector
//      borders are organic. Empty districts steal the closest block from a district with more than one.
//      District kind -> zone: residential/rural/wild/college/underground = residential, commercial/casino/
//      hospitality/civic/waterfront = commercial, industrial = industrial.
//   4. Lots: staggered candidate grid inside each block (pitch by zone), depth-from-edge band by zone
//      (residential = ring, commercial = corner/edge band, industrial = full interior pads). Lot yaw faces the
//      nearest street pixel. A lot is kept only if its house footprint (oriented box, sampled + inflated 0.5 m)
//      stays inside the block's interior pixels and does not overlap any accepted house OBB.
//   5. Houses: FBX keys come from Resources/Buildings/houses.json (parsed here with a tiny JSON reader), chosen
//      from zone families (residential small/medium, commercial large/medium 2-storey, industrial garage/shed
//      large), re-rolled to avoid the same key within 20 m of an already placed house.
//   6. Road / sidewalk / block-interior rectangles are greedy-merged from the raster masks for the scene builder.
//
// Pure helpers exported for verification: F1F2(x, z, sites), ObbOverlap, MergeRects, CityLayoutJson.Serialize,
// CityAssetReader.ParseDirectory, HouseCatalog.FromJson.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Underlord.EditorTools
{
    // =====================================================================================================
    //  DETERMINISTIC RNG + HASHING (SplitMix64; no UnityEngine.Random / System.Random)
    // =====================================================================================================
    public struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed)
        {
            _state = seed * 0x9E3779B97F4A7C15UL + 0x1234567UL;
        }

        public ulong NextU64()
        {
            ulong z = (_state += 0x9E3779B97F4A7C15UL);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float NextFloat() { return (NextU64() >> 40) * (1f / 16777216f); }

        public float Range(float a, float b) { return a + (b - a) * NextFloat(); }

        public int NextInt(int n) { return n <= 1 ? 0 : (int)(NextU64() % (ulong)n); }
    }

    public static class LayoutHash
    {
        public static ulong Combine(ulong seed, int a, int b)
        {
            SplitMix64 r = new SplitMix64(seed ^ ((ulong)(uint)a * 0xC2B2AE3D27D4EB4FUL) ^ ((ulong)(uint)b * 0x165667B19E3779F9UL));
            return r.NextU64();
        }

        public static uint Fnv1a(string s)
        {
            uint h = 2166136261u;
            if (s != null)
            {
                for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
            }
            return h;
        }
    }

    internal struct Fnv64
    {
        private ulong _h;

        public void AddInt(int v)
        {
            _h ^= (ulong)(uint)v; _h *= 1099511628211UL;
        }

        public void AddFloat(float v) { AddInt(BitConverter.ToInt32(BitConverter.GetBytes(v), 0)); }

        public void AddString(string s)
        {
            if (s == null) { AddInt(-1); return; }
            AddInt(s.Length);
            for (int i = 0; i < s.Length; i++) { _h ^= s[i]; _h *= 1099511628211UL; }
        }

        public void Init() { _h = 14695981039346656037UL; }

        public ulong Value { get { return _h; } }
    }

    // =====================================================================================================
    //  INPUT DATA (pure mirrors of CityData + houses.json)
    // =====================================================================================================
    public sealed class DistrictInput
    {
        public string Id = "";
        public string DisplayName = "";
        public string Kind = "";

        public DistrictInput() { }
        public DistrictInput(string id, string displayName, string kind) { Id = id; DisplayName = displayName; Kind = kind; }
    }

    public sealed class CityInput
    {
        public string Id = "";
        public string DisplayName = "";
        public int UnlockLevel = 1;
        public List<DistrictInput> Districts = new List<DistrictInput>();
    }

    public sealed class HouseEntry
    {
        public string Key = "";
        public string Size = "";
        public int Storeys = 1;
        public string Roof = "";
        public string Porch = "";
        public string Extra = "";
        public bool Garage;
        public float FootprintW, FootprintD;
        public float MainW, MainD;
        public float Height;

        public float Radius { get { return 0.5f * (float)Math.Sqrt(FootprintW * FootprintW + FootprintD * FootprintD); } }
    }

    public sealed class HouseCatalog
    {
        public List<HouseEntry> All = new List<HouseEntry>();
        public Dictionary<string, HouseEntry> ByKey = new Dictionary<string, HouseEntry>(StringComparer.Ordinal);
        public List<HouseEntry> ResidentialSmall = new List<HouseEntry>();
        public List<HouseEntry> ResidentialMedium = new List<HouseEntry>();
        public List<HouseEntry> CommercialLarge = new List<HouseEntry>();
        public List<HouseEntry> CommercialMedium = new List<HouseEntry>();
        public List<HouseEntry> IndustrialGarage = new List<HouseEntry>();
        public List<HouseEntry> IndustrialShed = new List<HouseEntry>();

        /// <summary>Parses Resources/Buildings/houses.json (64 entries). Pure System.* only.</summary>
        public static HouseCatalog FromJson(string json)
        {
            HouseCatalog cat = new HouseCatalog();
            object rootObj = MiniJson.Parse(json);
            Dictionary<string, object> root = rootObj as Dictionary<string, object>;
            if (root == null) return cat;
            foreach (KeyValuePair<string, object> kv in root)
            {
                Dictionary<string, object> o = kv.Value as Dictionary<string, object>;
                if (o == null) continue;
                HouseEntry e = new HouseEntry();
                e.Key = MiniJson.Str(o, "key", kv.Key);
                e.Size = MiniJson.Str(o, "size", "");
                e.Storeys = (int)MiniJson.Num(o, "storeys", 1);
                e.Roof = MiniJson.Str(o, "roof", "");
                e.Porch = MiniJson.Str(o, "porch", "");
                e.Extra = MiniJson.Str(o, "extra", "");
                e.Garage = MiniJson.Bool(o, "garage", false);
                e.Height = (float)MiniJson.Num(o, "height", 0);
                List<object> fp = MiniJson.Arr(o, "footprint");
                if (fp != null && fp.Count >= 2) { e.FootprintW = (float)MiniJson.ToNum(fp[0]); e.FootprintD = (float)MiniJson.ToNum(fp[1]); }
                List<object> mf = MiniJson.Arr(o, "main_footprint");
                if (mf != null && mf.Count >= 2) { e.MainW = (float)MiniJson.ToNum(mf[0]); e.MainD = (float)MiniJson.ToNum(mf[1]); }
                if (e.FootprintW <= 0f || e.FootprintD <= 0f) continue;
                cat.All.Add(e);
                cat.ByKey[e.Key] = e;
            }
            cat.All.Sort(delegate (HouseEntry a, HouseEntry b) { return string.CompareOrdinal(a.Key, b.Key); });
            for (int i = 0; i < cat.All.Count; i++)
            {
                HouseEntry e = cat.All[i];
                if (e.Size == "small" && !e.Garage) cat.ResidentialSmall.Add(e);
                if (e.Size == "medium" && !e.Garage) cat.ResidentialMedium.Add(e);
                if (e.Size == "large" && !e.Garage) cat.CommercialLarge.Add(e);
                if (e.Size == "medium" && e.Storeys >= 2 && !e.Garage) cat.CommercialMedium.Add(e);
                if (e.Garage) cat.IndustrialGarage.Add(e);
                if (e.Size == "large" && (e.Roof == "flat" || e.Roof == "shed")) cat.IndustrialShed.Add(e);
            }
            // Safety fallbacks so a trimmed catalog still yields houses.
            if (cat.ResidentialSmall.Count == 0) cat.ResidentialSmall.AddRange(cat.All);
            if (cat.ResidentialMedium.Count == 0) cat.ResidentialMedium.AddRange(cat.ResidentialSmall);
            if (cat.CommercialLarge.Count == 0) cat.CommercialLarge.AddRange(cat.ResidentialMedium);
            if (cat.CommercialMedium.Count == 0) cat.CommercialMedium.AddRange(cat.CommercialLarge);
            if (cat.IndustrialGarage.Count == 0) cat.IndustrialGarage.AddRange(cat.CommercialLarge);
            if (cat.IndustrialShed.Count == 0) cat.IndustrialShed.AddRange(cat.IndustrialGarage);
            return cat;
        }
    }

    // =====================================================================================================
    //  PARAMETERS (per city: scale/character by unlockLevel + explicit per-id tuning)
    // =====================================================================================================
    public struct LayoutParams
    {
        public int Seed;
        public float CellM;            // Worley site spacing (jittered grid cell, metres)
        public int GridW, GridH;       // sites grid
        public float Jitter;           // feature-point jitter amplitude as a fraction of CellM (<= 0.45)
        public float StreetHalfWidth;  // threshold w in the street rule F2 - F1 < w (ribbon half-width = w/2, i.e. street width = w)
        public float SidewalkM;        // sidewalk strip width beyond streets
        public float RingWidth;        // outer ring road width
        public int ArterialCount;      // 1 or 2 axis-aligned arterial cuts
        public float ArterialWidth;    // full arterial width (m)
        public float RasterM;          // raster resolution (2 m)
        public float MinBlockM2;       // minimum block interior area
        public float LotPitchResidential, LotPitchCommercial, LotPitchIndustrial;
        public float ResDepthMinM, ResDepthMaxM;   // residential ring: depth-from-block-edge band
        public float ComDepthMinM, ComDepthMaxM;   // commercial: edge/corner band
        public float IndDepthMinM, IndDepthMaxM;   // industrial: full interior pads
    }

    public static class CityStructureParams
    {
        public static readonly string[] ProceduralCityIds = { "millport", "st_jude", "timberline", "cedar_crest", "caldera", "new_york" };

        public static bool IsProceduralCity(string id)
        {
            if (id == null) return false;
            for (int i = 0; i < ProceduralCityIds.Length; i++) if (ProceduralCityIds[i] == id) return true;
            return false;
        }

        /// <summary>Scene file stem: City_ + PascalCase id (millport -> City_Millport, st_jude -> City_St_Jude ...).</summary>
        public static string SceneNameFor(string id)
        {
            if (string.IsNullOrEmpty(id)) return "City_Unknown";
            StringBuilder sb = new StringBuilder("City_");
            bool upper = true;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '_' || c == '-' || c == ' ') { sb.Append('_'); upper = true; continue; }
                sb.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
            return sb.ToString();
        }

        public static int SeedFor(CityInput city)
        {
            uint h = LayoutHash.Fnv1a(city.Id ?? "");
            return 1000 + city.UnlockLevel * 97 + (int)(h % 9000u);
        }

        public static LayoutParams ForCity(CityInput city)
        {
            LayoutParams p = new LayoutParams();
            p.RasterM = 2f;
            p.MinBlockM2 = 520f;
            p.ResDepthMinM = 10f;
            p.ResDepthMaxM = 15f;
            p.ComDepthMinM = 10f;
            p.ComDepthMaxM = 17f;
            p.IndDepthMinM = 10f;
            p.IndDepthMaxM = 70f;

            string id = city.Id ?? "";
            int unlock = city.UnlockLevel;
            switch (id)
            {
                case "millport": // unlock 3: harbour / industrial - biggest blocks, widest streets, low density
                    p.CellM = 56f; p.GridW = 7; p.GridH = 6; p.Jitter = 0.36f;
                    p.StreetHalfWidth = 6.4f; p.SidewalkM = 2.4f; p.RingWidth = 8.0f; p.ArterialCount = 1; p.ArterialWidth = 10f;
                    p.LotPitchResidential = 13.5f; p.LotPitchCommercial = 18.0f; p.LotPitchIndustrial = 17.5f;
                    break;
                case "st_jude": // unlock 4: rural parish - loose organic grid, strongest jitter
                    p.CellM = 54f; p.GridW = 6; p.GridH = 6; p.Jitter = 0.40f;
                    p.StreetHalfWidth = 5.6f; p.SidewalkM = 2.4f; p.RingWidth = 7.0f; p.ArterialCount = 1; p.ArterialWidth = 9f;
                    p.LotPitchResidential = 13.5f; p.LotPitchCommercial = 18.0f; p.LotPitchIndustrial = 17.5f;
                    break;
                case "timberline": // unlock 5: mountain mill town - two arterial cuts
                    p.CellM = 50f; p.GridW = 7; p.GridH = 6; p.Jitter = 0.38f;
                    p.StreetHalfWidth = 5.0f; p.SidewalkM = 2.4f; p.RingWidth = 7.5f; p.ArterialCount = 2; p.ArterialWidth = 9f;
                    p.LotPitchResidential = 13.0f; p.LotPitchCommercial = 17.5f; p.LotPitchIndustrial = 17.5f;
                    break;
                case "cedar_crest": // unlock 6: college town in the hills
                    p.CellM = 50f; p.GridW = 7; p.GridH = 7; p.Jitter = 0.36f;
                    p.StreetHalfWidth = 5.2f; p.SidewalkM = 2.4f; p.RingWidth = 7.5f; p.ArterialCount = 2; p.ArterialWidth = 9f;
                    p.LotPitchResidential = 12.5f; p.LotPitchCommercial = 17.5f; p.LotPitchIndustrial = 17.5f;
                    break;
                case "caldera": // unlock 7: civic capital + heavy industry
                    p.CellM = 48f; p.GridW = 8; p.GridH = 7; p.Jitter = 0.34f;
                    p.StreetHalfWidth = 5.2f; p.SidewalkM = 2.4f; p.RingWidth = 7.5f; p.ArterialCount = 2; p.ArterialWidth = 9f;
                    p.LotPitchResidential = 12.5f; p.LotPitchCommercial = 17.5f; p.LotPitchIndustrial = 17.5f;
                    break;
                case "new_york": // unlock 8: densest - smallest cells, tightest lots, widest arterial
                    p.CellM = 44f; p.GridW = 9; p.GridH = 8; p.Jitter = 0.32f;
                    p.StreetHalfWidth = 4.8f; p.SidewalkM = 2.4f; p.RingWidth = 7.5f; p.ArterialCount = 2; p.ArterialWidth = 9f;
                    p.LotPitchResidential = 11.5f; p.LotPitchCommercial = 16.5f; p.LotPitchIndustrial = 17.5f;
                    break;
                default: // generic unlockLevel ladder
                    p.CellM = (float)Math.Round(60f - unlock * 2.0f);
                    if (p.CellM < 44f) p.CellM = 44f;
                    if (p.CellM > 56f) p.CellM = 56f;
                    p.GridW = 6 + (unlock >= 5 ? 1 : 0) + (unlock >= 7 ? 1 : 0);
                    p.GridH = 5 + (unlock >= 4 ? 1 : 0) + (unlock >= 6 ? 1 : 0);
                    p.Jitter = 0.38f;
                    p.StreetHalfWidth = 5.4f; p.SidewalkM = 2.4f; p.RingWidth = 7.5f;
                    p.ArterialCount = unlock >= 5 ? 2 : 1; p.ArterialWidth = 9.0f;
                    p.LotPitchResidential = unlock >= 8 ? 11.5f : (unlock >= 6 ? 12.5f : 13.5f);
                    p.LotPitchCommercial = unlock >= 8 ? 16.5f : 18.0f;
                    p.LotPitchIndustrial = 17.5f;
                    break;
            }
            p.Seed = SeedFor(city);
            return p;
        }
    }

    // =====================================================================================================
    //  RASTER + LAYOUT DATA
    // =====================================================================================================
    public struct LayoutRect
    {
        public float XMin, ZMin, XMax, ZMax;
        public LayoutRect(float xMin, float zMin, float xMax, float zMax) { XMin = xMin; ZMin = zMin; XMax = xMax; ZMax = zMax; }
        public float Width { get { return XMax - XMin; } }
        public float Depth { get { return ZMax - ZMin; } }
        public float Area { get { return (XMax - XMin) * (ZMax - ZMin); } }
    }

    public struct LayoutPoint
    {
        public float X, Z;
        public LayoutPoint(float x, float z) { X = x; Z = z; }
    }

    public sealed class LayoutSite
    {
        public int Index, Col, Row;
        public float X, Z;
    }

    public sealed class LayoutBlock
    {
        public int Index;
        public int SiteIndex;
        public int DistrictIndex;
        public string Zone = "";
        public float MinX, MinZ, MaxX, MaxZ;
        public float CentreX, CentreZ;
        public float AreaM2;
        public int CellCount;
        public int FirstCol, FirstRow;
    }

    public sealed class LayoutDistrict
    {
        public int Index;
        public string Id = "", DisplayName = "", Kind = "", Zone = "";
        public float AngleDeg;
        public float CentreX, CentreZ;
        public float MinX, MinZ, MaxX, MaxZ;
        public int BlockCount;
        public int LotCount;
        public List<LayoutPoint> Polygon = new List<LayoutPoint>();
    }

    public sealed class LayoutLot
    {
        public int Index;
        public int BlockIndex;
        public int DistrictIndex;
        public string DistrictId = "";
        public string Zone = "";
        public float X, Z, YawDeg;
        public float PitchM;
        public int InteriorDepthCells;
    }

    public sealed class LayoutHouse
    {
        public int Index;
        public int LotIndex;
        public int BlockIndex;
        public int DistrictIndex;
        public string DistrictId = "";
        public string Key = "";
        public string Zone = "";
        public float X, Z, YawDeg, Scale;
        public float FootprintW, FootprintD;
    }

    public sealed class LayoutEdge
    {
        public int SiteA, SiteB;
        public float Ax, Az, Bx, Bz;
    }

    public sealed class LayoutLamp
    {
        public float X, Z, YawDeg;
        public int BlockIndex;
    }

    public sealed class CityLayout
    {
        public string CityId = "";
        public int Seed;
        public LayoutParams Params;
        public float WidthM, HeightM;
        public int GridW, GridH;
        public float CellM;
        public float RasterM;
        public int RasterW, RasterH;

        public const byte KindNone = 0, KindStreet = 1, KindSidewalk = 2, KindBlock = 3;
        public byte[] CellKind;
        public int[] CellBlock;      // -1 outside blocks
        public int[] CellDistrict;   // -1 outside blocks

        public List<LayoutSite> Sites = new List<LayoutSite>();
        public List<LayoutBlock> Blocks = new List<LayoutBlock>();
        public List<LayoutDistrict> Districts = new List<LayoutDistrict>();
        public List<LayoutLot> Lots = new List<LayoutLot>();
        public List<LayoutHouse> Houses = new List<LayoutHouse>();
        public List<LayoutEdge> Edges = new List<LayoutEdge>();
        public List<LayoutLamp> Lamps = new List<LayoutLamp>();
        public List<LayoutRect> RoadRects = new List<LayoutRect>();
        public List<LayoutRect> SidewalkRects = new List<LayoutRect>();
        public List<LayoutRect> BlockRects = new List<LayoutRect>();
        /// <summary>Raster cells per coarse cell used for each scene rect list (1 = exact 2 m, 2 = 4 m, 4 = 8 m).</summary>
        public int RoadCoarsen, SidewalkCoarsen, BlockCoarsen;

        public int StreetCells, SidewalkCells, BlockCells;
        public float StreetCoverage { get { return CellKind == null || CellKind.Length == 0 ? 0f : (float)StreetCells / CellKind.Length; } }
        public float SidewalkCoverage { get { return CellKind == null || CellKind.Length == 0 ? 0f : (float)SidewalkCells / CellKind.Length; } }
        public float BlockCoverage { get { return CellKind == null || CellKind.Length == 0 ? 0f : (float)BlockCells / CellKind.Length; } }
        public ulong Hash;

        public byte KindAt(float x, float z)
        {
            if (CellKind == null) return KindNone;
            int ix = (int)(x / RasterM), iz = (int)(z / RasterM);
            if (ix < 0 || iz < 0 || ix >= RasterW || iz >= RasterH) return KindNone;
            return CellKind[iz * RasterW + ix];
        }
    }

    // =====================================================================================================
    //  PURE HELPERS (F1/F2, OBB, rect merging, convex hull)
    // =====================================================================================================
    public static class CityStructureMath
    {
        /// <summary>F1/F2 cellular noise: nearest site distance, second-nearest distance, and their indices.</summary>
        public static void F1F2(float x, float z, IList<LayoutSite> sites, out float f1, out float f2, out int nearest, out int second)
        {
            f1 = float.MaxValue; f2 = float.MaxValue; nearest = -1; second = -1;
            if (sites == null) return;
            for (int i = 0; i < sites.Count; i++)
            {
                float dx = sites[i].X - x, dz = sites[i].Z - z;
                float d = dx * dx + dz * dz;
                if (d < f1)
                {
                    f2 = f1; second = nearest;
                    f1 = d; nearest = i;
                }
                else if (d < f2)
                {
                    f2 = d; second = i;
                }
            }
            if (nearest >= 0) f1 = (float)Math.Sqrt(f1);
            if (second >= 0) f2 = (float)Math.Sqrt(f2);
        }

        public static float NormalizeDeg(float deg)
        {
            deg = deg % 360f;
            if (deg < 0f) deg += 360f;
            return deg;
        }

        public static bool ObbOverlap(float ax, float az, float ayawDeg, float ahx, float ahz,
                                      float bx, float bz, float byawDeg, float bhx, float bhz)
        {
            double ar = ayawDeg * Math.PI / 180.0, br = byawDeg * Math.PI / 180.0;
            float[] ax1 = { (float)Math.Cos(ar), (float)-Math.Sin(ar) }; // local X axis in (x,z)
            float[] az1 = { (float)Math.Sin(ar), (float)Math.Cos(ar) };  // local Z axis in (x,z)
            float[] bx1 = { (float)Math.Cos(br), (float)-Math.Sin(br) };
            float[] bz1 = { (float)Math.Sin(br), (float)Math.Cos(br) };
            float dx = bx - ax, dz = bz - az;
            float[][] axes = { ax1, az1, bx1, bz1 };
            for (int k = 0; k < 4; k++)
            {
                float ux = axes[k][0], uz = axes[k][1];
                float ra = ahx * Math.Abs(ax1[0] * ux + ax1[1] * uz) + ahz * Math.Abs(az1[0] * ux + az1[1] * uz);
                float rb = bhx * Math.Abs(bx1[0] * ux + bx1[1] * uz) + bhz * Math.Abs(bz1[0] * ux + bz1[1] * uz);
                float dist = Math.Abs(dx * ux + dz * uz);
                if (dist > ra + rb - 1e-4f) return false;
            }
            return true;
        }

        /// <summary>Greedy maximal-rectangle merge of a raster mask (row-major, deterministic).</summary>
        public static List<LayoutRect> MergeRects(bool[] mask, int w, int h, float raster)
        {
            List<LayoutRect> rects = new List<LayoutRect>();
            if (mask == null) return rects;
            bool[] used = new bool[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (!mask[i] || used[i]) continue;
                    int x1 = x;
                    while (x1 + 1 < w && mask[y * w + x1 + 1] && !used[y * w + x1 + 1]) x1++;
                    int y1 = y;
                    while (y1 + 1 < h)
                    {
                        bool ok = true;
                        int row = (y1 + 1) * w;
                        for (int xx = x; xx <= x1; xx++)
                        {
                            if (!mask[row + xx] || used[row + xx]) { ok = false; break; }
                        }
                        if (!ok) break;
                        y1++;
                    }
                    for (int yy = y; yy <= y1; yy++)
                    {
                        int row = yy * w;
                        for (int xx = x; xx <= x1; xx++) used[row + xx] = true;
                    }
                    rects.Add(new LayoutRect(x * raster, y * raster, (x1 + 1) * raster, (y1 + 1) * raster));
                }
            }
            return rects;
        }

        /// <summary>
        /// Coarsened greedy merge for scene boxes: groups the raster into bs x bs coarse cells (bs = 1, 2 or 4),
        /// marks a coarse cell when its kind fraction is >= num/denom, then greedy-merges the coarse mask.
        /// Returns the merged rects; coarseAreaCells is the sum of merged rect areas in 2 m raster-cell units.
        /// </summary>
        public static List<LayoutRect> MergeCoarse(byte[] kinds, int rw, int rh, float raster, byte wantKind,
            int bs, int num, int denom, out int coarseAreaCells)
        {
            coarseAreaCells = 0;
            if (bs <= 1)
            {
                bool[] m = new bool[rw * rh];
                int c = 0;
                for (int i = 0; i < kinds.Length; i++) { if (kinds[i] == wantKind) { m[i] = true; c++; } }
                coarseAreaCells = c;
                return MergeRects(m, rw, rh, raster);
            }
            int cw = (rw + bs - 1) / bs, ch = (rh + bs - 1) / bs;
            bool[] cm = new bool[cw * ch];
            for (int cz = 0; cz < ch; cz++)
            {
                for (int cx = 0; cx < cw; cx++)
                {
                    int cnt = 0, tot = 0;
                    for (int dz = 0; dz < bs; dz++)
                    {
                        int rz = cz * bs + dz;
                        if (rz >= rh) continue;
                        for (int dx = 0; dx < bs; dx++)
                        {
                            int rx = cx * bs + dx;
                            if (rx >= rw) continue;
                            tot++;
                            if (kinds[rz * rw + rx] == wantKind) cnt++;
                        }
                    }
                    cm[cz * cw + cx] = tot > 0 && cnt * denom >= tot * num;
                }
            }
            int coarse = 0;
            for (int i = 0; i < cm.Length; i++) if (cm[i]) coarse += bs * bs;
            coarseAreaCells = coarse;
            List<LayoutRect> rects = MergeRects(cm, cw, ch, raster * bs);
            float maxX = rw * raster, maxZ = rh * raster;
            for (int i = 0; i < rects.Count; i++)
            {
                LayoutRect r = rects[i];
                if (r.XMax > maxX) r.XMax = maxX;
                if (r.ZMax > maxZ) r.ZMax = maxZ;
                rects[i] = r;
            }
            return rects;
        }

        /// <summary>Andrew monotone-chain convex hull. Input order does not matter; output is CCW in (x, z).</summary>
        public static List<LayoutPoint> ConvexHull(List<LayoutPoint> pts)
        {
            List<LayoutPoint> p = new List<LayoutPoint>(pts);
            p.Sort(delegate (LayoutPoint a, LayoutPoint b) { int c = a.X.CompareTo(b.X); return c != 0 ? c : a.Z.CompareTo(b.Z); });
            List<LayoutPoint> uniq = new List<LayoutPoint>();
            for (int i = 0; i < p.Count; i++)
            {
                if (uniq.Count > 0 && Math.Abs(uniq[uniq.Count - 1].X - p[i].X) < 1e-5f && Math.Abs(uniq[uniq.Count - 1].Z - p[i].Z) < 1e-5f) continue;
                uniq.Add(p[i]);
            }
            if (uniq.Count <= 2) return uniq;
            List<LayoutPoint> hull = new List<LayoutPoint>();
            for (int i = 0; i < uniq.Count; i++)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], uniq[i]) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(uniq[i]);
            }
            int lower = hull.Count + 1;
            for (int i = uniq.Count - 2; i >= 0; i--)
            {
                while (hull.Count >= lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], uniq[i]) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(uniq[i]);
            }
            if (hull.Count > 1) hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static float Cross(LayoutPoint o, LayoutPoint a, LayoutPoint b)
        {
            return (a.X - o.X) * (b.Z - o.Z) - (a.Z - o.Z) * (b.X - o.X);
        }

        /// <summary>Zone colouring by district kind.</summary>
        public static string ZoneForKind(string kind)
        {
            switch ((kind ?? "").Trim().ToLowerInvariant())
            {
                case "industrial": return "industrial";
                case "commercial":
                case "casino":
                case "hospitality":
                case "civic":
                case "waterfront": return "commercial";
                case "residential":
                case "rural":
                case "wild":
                case "college":
                case "underground": return "residential";
                default: return "residential";
            }
        }
    }

    // =====================================================================================================
    //  GENERATOR
    // =====================================================================================================
    public static class CityStructureLayout
    {
        public static CityLayout Generate(CityInput city, HouseCatalog catalog, LayoutParams p)
        {
            if (city == null) throw new ArgumentNullException("city");
            if (catalog == null || catalog.All.Count == 0) throw new ArgumentException("house catalog is empty");
            if (p.CellM <= 0f || p.GridW <= 0 || p.GridH <= 0) throw new ArgumentException("invalid layout params");
            if (p.ArterialCount < 0) p.ArterialCount = 0;
            if (p.ArterialCount > 2) p.ArterialCount = 2;

            float R = p.RasterM > 0f ? p.RasterM : 2f;
            float W = p.GridW * p.CellM, H = p.GridH * p.CellM;
            int RW = (int)Math.Ceiling(W / R), RH = (int)Math.Ceiling(H / R);
            int total = RW * RH;

            CityLayout L = new CityLayout();
            L.CityId = city.Id ?? "";
            L.Seed = p.Seed;
            L.Params = p;
            L.WidthM = W; L.HeightM = H;
            L.GridW = p.GridW; L.GridH = p.GridH; L.CellM = p.CellM;
            L.RasterM = R; L.RasterW = RW; L.RasterH = RH;

            // ---- 1. jittered-grid sites ----
            List<LayoutSite> sites = new List<LayoutSite>(p.GridW * p.GridH);
            float jitterAmp = Math.Min(0.45f, Math.Max(0f, p.Jitter)) * p.CellM;
            for (int gy = 0; gy < p.GridH; gy++)
            {
                for (int gx = 0; gx < p.GridW; gx++)
                {
                    SplitMix64 sr = new SplitMix64(LayoutHash.Combine((ulong)(uint)p.Seed, gx, gy));
                    float jx = (sr.NextFloat() * 2f - 1f) * jitterAmp;
                    float jz = (sr.NextFloat() * 2f - 1f) * jitterAmp;
                    float sx = (gx + 0.5f) * p.CellM + jx;
                    float sz = (gy + 0.5f) * p.CellM + jz;
                    if (sx < 1f) sx = 1f; if (sx > W - 1f) sx = W - 1f;
                    if (sz < 1f) sz = 1f; if (sz > H - 1f) sz = H - 1f;
                    LayoutSite s = new LayoutSite();
                    s.Index = sites.Count; s.Col = gx; s.Row = gy; s.X = sx; s.Z = sz;
                    sites.Add(s);
                }
            }
            L.Sites = sites;
            int nSites = sites.Count;

            // ---- 2. F1/F2 raster ----
            int[] near = new int[total];
            int[] second = new int[total];
            float[] diff = new float[total];
            bool[] street = new bool[total];
            float w = p.StreetHalfWidth;
            for (int iz = 0; iz < RH; iz++)
            {
                float z = (iz + 0.5f) * R;
                for (int ix = 0; ix < RW; ix++)
                {
                    float x = (ix + 0.5f) * R;
                    float f1, f2; int a, b;
                    CityStructureMath.F1F2(x, z, sites, out f1, out f2, out a, out b);
                    int i = iz * RW + ix;
                    near[i] = a; second[i] = b; diff[i] = f2 - f1;
                    street[i] = (f2 - f1) < w;
                }
            }

            // ---- ring road + arterials (bounded map) ----
            float ring = p.RingWidth;
            for (int iz = 0; iz < RH; iz++)
            {
                float z = (iz + 0.5f) * R;
                for (int ix = 0; ix < RW; ix++)
                {
                    float x = (ix + 0.5f) * R;
                    if (x < ring || x > W - ring || z < ring || z > H - ring) street[iz * RW + ix] = true;
                }
            }
            float artHalf = p.ArterialWidth * 0.5f;
            SplitMix64 arng = new SplitMix64(LayoutHash.Combine((ulong)(uint)p.Seed, 0xA7, 3));
            float artOffX = arng.Range(-0.16f, 0.16f) * W;
            float artOffZ = arng.Range(-0.16f, 0.16f) * H;
            if (p.ArterialCount == 1)
            {
                // single arterial: vertical if the seeded choice says so, else horizontal
                if ((arng.NextU64() & 1UL) == 0UL) artOffZ = float.NaN; else artOffX = float.NaN;
            }
            for (int iz = 0; iz < RH; iz++)
            {
                float z = (iz + 0.5f) * R;
                for (int ix = 0; ix < RW; ix++)
                {
                    float x = (ix + 0.5f) * R;
                    bool hit = false;
                    if (p.ArterialCount >= 1 && !float.IsNaN(artOffX) && Math.Abs(x - (W * 0.5f + artOffX)) < artHalf) hit = true;
                    if (p.ArterialCount >= 2 && !float.IsNaN(artOffZ) && Math.Abs(z - (H * 0.5f + artOffZ)) < artHalf) hit = true;
                    if (p.ArterialCount == 1 && float.IsNaN(artOffX) && Math.Abs(z - (H * 0.5f + artOffZ)) < artHalf) hit = true;
                    if (hit) street[iz * RW + ix] = true;
                }
            }

            // ---- sidewalks = non-street cells within SidewalkM of a street cell ----
            int k = Math.Max(1, (int)Math.Round(p.SidewalkM / R));
            int k2 = k * k + (k > 1 ? 1 : 0);
            bool[] sidewalk = new bool[total];
            for (int iz = 0; iz < RH; iz++)
            {
                for (int ix = 0; ix < RW; ix++)
                {
                    int i = iz * RW + ix;
                    if (street[i]) continue;
                    bool found = false;
                    for (int dz = -k; dz <= k && !found; dz++)
                    {
                        int zz = iz + dz; if (zz < 0 || zz >= RH) continue;
                        for (int dx = -k; dx <= k; dx++)
                        {
                            if (dx * dx + dz * dz > k2) continue;
                            int xx = ix + dx; if (xx < 0 || xx >= RW) continue;
                            if (street[zz * RW + xx]) { found = true; break; }
                        }
                    }
                    sidewalk[i] = found;
                }
            }

            // ---- blocks = 4-connected components of interior cells ----
            bool[] interior = new bool[total];
            for (int i = 0; i < total; i++) interior[i] = !street[i] && !sidewalk[i];
            int[] cellKind = new int[total]; // 0 = unassigned, 1 street, 2 sidewalk, 3 block
            int[] cellBlock = new int[total];
            int[] depth = new int[total];
            for (int i = 0; i < total; i++) { cellBlock[i] = -1; depth[i] = 0; cellKind[i] = street[i] ? 1 : (sidewalk[i] ? 2 : 0); }

            int minBlockCells = Math.Max(16, (int)Math.Round(p.MinBlockM2 / (R * R)));
            int[] queue = new int[total];
            List<LayoutBlock> blocks = new List<LayoutBlock>();
            for (int iz = 0; iz < RH; iz++)
            {
                for (int ix = 0; ix < RW; ix++)
                {
                    int start = iz * RW + ix;
                    if (!interior[start] || depth[start] != 0) continue;
                    // flood fill this component, marking visited with depth = -1 temporarily
                    int qh = 0, qt = 0;
                    queue[qt++] = start; depth[start] = -1;
                    int minIx = ix, maxIx = ix, minIz = iz, maxIz = iz;
                    double sumX = 0, sumZ = 0;
                    while (qh < qt)
                    {
                        int c = queue[qh++];
                        int cx = c % RW, cz = c / RW;
                        if (cx < minIx) minIx = cx; if (cx > maxIx) maxIx = cx;
                        if (cz < minIz) minIz = cz; if (cz > maxIz) maxIz = cz;
                        sumX += (cx + 0.5) * R; sumZ += (cz + 0.5) * R;
                        if (cx > 0) { int n = c - 1; if (interior[n] && depth[n] == 0) { depth[n] = -1; queue[qt++] = n; } }
                        if (cx + 1 < RW) { int n = c + 1; if (interior[n] && depth[n] == 0) { depth[n] = -1; queue[qt++] = n; } }
                        if (cz > 0) { int n = c - RW; if (interior[n] && depth[n] == 0) { depth[n] = -1; queue[qt++] = n; } }
                        if (cz + 1 < RH) { int n = c + RW; if (interior[n] && depth[n] == 0) { depth[n] = -1; queue[qt++] = n; } }
                    }
                    if (qt < minBlockCells)
                    {
                        // too small: reclaim as sidewalk pad, reset visit marks
                        for (int q = 0; q < qt; q++) { int c = queue[q]; depth[c] = 0; interior[c] = false; cellKind[c] = 2; sidewalk[c] = true; }
                        continue;
                    }
                    LayoutBlock blk = new LayoutBlock();
                    blk.Index = blocks.Count;
                    blk.CellCount = qt;
                    blk.AreaM2 = qt * R * R;
                    blk.MinX = minIx * R; blk.MaxX = (maxIx + 1) * R;
                    blk.MinZ = minIz * R; blk.MaxZ = (maxIz + 1) * R;
                    blk.CentreX = (float)(sumX / qt); blk.CentreZ = (float)(sumZ / qt);
                    blk.FirstCol = minIx; blk.FirstRow = minIz;
                    // majority site
                    Dictionary<int, int> votes = new Dictionary<int, int>();
                    int bestSite = -1, bestVotes = -1;
                    for (int q = 0; q < qt; q++)
                    {
                        int c = queue[q];
                        cellBlock[c] = blk.Index;
                        cellKind[c] = 3;
                        int ns = near[c];
                        int v; votes.TryGetValue(ns, out v); v++; votes[ns] = v;
                        if (v > bestVotes || (v == bestVotes && ns < bestSite)) { bestVotes = v; bestSite = ns; }
                    }
                    blk.SiteIndex = bestSite;
                    blocks.Add(blk);
                }
            }

            // ---- interior depth (cells) via multi-source BFS from all non-interior cells ----
            int[] dq = new int[total];
            int dh = 0, dt = 0;
            for (int i = 0; i < total; i++)
            {
                if (cellKind[i] != 3) { depth[i] = 0; dq[dt++] = i; }
                else depth[i] = -1;
            }
            while (dh < dt)
            {
                int c = dq[dh++];
                int cx = c % RW, cz = c / RW;
                int nd = depth[c] + 1;
                if (cx > 0) { int n = c - 1; if (depth[n] < 0) { depth[n] = nd; dq[dt++] = n; } }
                if (cx + 1 < RW) { int n = c + 1; if (depth[n] < 0) { depth[n] = nd; dq[dt++] = n; } }
                if (cz > 0) { int n = c - RW; if (depth[n] < 0) { depth[n] = nd; dq[dt++] = n; } }
                if (cz + 1 < RH) { int n = c + RW; if (depth[n] < 0) { depth[n] = nd; dq[dt++] = n; } }
            }

            // ---- nearest street cell via multi-source BFS ----
            int[] nearStreet = new int[total];
            dh = 0; dt = 0;
            for (int i = 0; i < total; i++)
            {
                if (street[i]) { nearStreet[i] = i; dq[dt++] = i; }
                else nearStreet[i] = -1;
            }
            while (dh < dt)
            {
                int c = dq[dh++];
                int cx = c % RW, cz = c / RW;
                if (cx > 0) { int n = c - 1; if (nearStreet[n] < 0) { nearStreet[n] = nearStreet[c]; dq[dt++] = n; } }
                if (cx + 1 < RW) { int n = c + 1; if (nearStreet[n] < 0) { nearStreet[n] = nearStreet[c]; dq[dt++] = n; } }
                if (cz > 0) { int n = c - RW; if (nearStreet[n] < 0) { nearStreet[n] = nearStreet[c]; dq[dt++] = n; } }
                if (cz + 1 < RH) { int n = c + RW; if (nearStreet[n] < 0) { nearStreet[n] = nearStreet[c]; dq[dt++] = n; } }
            }

            // ---- 3. districts: angle sector + low-frequency seeded noise ----
            List<DistrictInput> din = new List<DistrictInput>();
            if (city.Districts != null) for (int i = 0; i < city.Districts.Count; i++) if (city.Districts[i] != null && !string.IsNullOrEmpty(city.Districts[i].Id)) din.Add(city.Districts[i]);
            if (din.Count == 0) din.Add(new DistrictInput(string.IsNullOrEmpty(city.Id) ? "city" : city.Id, string.IsNullOrEmpty(city.DisplayName) ? "City" : city.DisplayName, "residential"));
            int D = din.Count;
            double twoPi = Math.PI * 2.0;
            float[] theta = new float[D], ph1 = new float[D], ph2 = new float[D];
            SplitMix64 dr = new SplitMix64(LayoutHash.Combine((ulong)(uint)p.Seed, 0xD1, 1));
            float angleOffset = dr.NextFloat() * (float)twoPi;
            for (int d = 0; d < D; d++)
            {
                theta[d] = angleOffset + d * (float)(twoPi / D);
                SplitMix64 nr = new SplitMix64(LayoutHash.Combine((ulong)(uint)p.Seed, 0xD2, d));
                ph1[d] = nr.NextFloat() * (float)twoPi; ph2[d] = nr.NextFloat() * (float)twoPi;
            }
            int[] blockDistrict = new int[blocks.Count];
            int[] dCount = new int[D];
            float cx0 = W * 0.5f, cz0 = H * 0.5f;
            for (int b = 0; b < blocks.Count; b++)
            {
                LayoutBlock blk = blocks[b];
                float dx = blk.CentreX - cx0, dz = blk.CentreZ - cz0;
                double a = Math.Atan2(dz, dx);
                int best = 0; float bestScore = float.NegativeInfinity;
                for (int d = 0; d < D; d++)
                {
                    float baseScore = (float)Math.Cos(a - theta[d]);
                    float noise = 0.35f * (float)Math.Sin(blk.CentreX * 0.0125f + ph1[d]) * (float)Math.Cos(blk.CentreZ * 0.0137f + ph2[d])
                                + 0.15f * (float)Math.Sin((blk.CentreX + blk.CentreZ) * 0.0071f + ph1[d]);
                    float score = baseScore + noise;
                    if (score > bestScore) { bestScore = score; best = d; }
                }
                blockDistrict[b] = best;
                dCount[best]++;
            }
            // Ensure every district owns at least one block (steal the angularly closest block from a district with > 1).
            if (blocks.Count >= D)
            {
                for (int guard = 0; guard < D * 3; guard++)
                {
                    int empty = -1;
                    for (int d = 0; d < D; d++) if (dCount[d] == 0) { empty = d; break; }
                    if (empty < 0) break;
                    int pick = -1; float pickDist = float.MaxValue;
                    for (int b = 0; b < blocks.Count; b++)
                    {
                        if (dCount[blockDistrict[b]] <= 1) continue;
                        float dx = blocks[b].CentreX - cx0, dz = blocks[b].CentreZ - cz0;
                        double a = Math.Atan2(dz, dx);
                        float ang = (float)Math.Abs(Math.Atan2(Math.Sin(a - theta[empty]), Math.Cos(a - theta[empty])));
                        if (ang < pickDist) { pickDist = ang; pick = b; }
                    }
                    if (pick < 0) break;
                    dCount[blockDistrict[pick]]--;
                    blockDistrict[pick] = empty;
                    dCount[empty]++;
                }
            }
            else
            {
                // Fewer blocks than districts: hand each district its nearest block in order.
                for (int d = 0; d < D; d++)
                {
                    int pick = -1; float pickDist = float.MaxValue;
                    for (int b = 0; b < blocks.Count; b++)
                    {
                        if (blockDistrict[b] == d && dCount[d] > 0) { pick = -2; break; }
                    }
                    if (pick == -2) continue;
                    for (int b = 0; b < blocks.Count; b++)
                    {
                        if (blockDistrict[b] == -1) continue;
                        float dx = blocks[b].CentreX - cx0, dz = blocks[b].CentreZ - cz0;
                        double a = Math.Atan2(dz, dx);
                        float ang = (float)Math.Abs(Math.Atan2(Math.Sin(a - theta[d]), Math.Cos(a - theta[d])));
                        if (ang < pickDist) { pickDist = ang; pick = b; }
                    }
                    if (pick >= 0)
                    {
                        if (blockDistrict[pick] >= 0) dCount[blockDistrict[pick]]--;
                        blockDistrict[pick] = d;
                        dCount[d]++;
                    }
                }
            }
            List<LayoutDistrict> districts = new List<LayoutDistrict>();
            for (int d = 0; d < D; d++)
            {
                LayoutDistrict ld = new LayoutDistrict();
                ld.Index = d;
                ld.Id = din[d].Id;
                ld.DisplayName = string.IsNullOrEmpty(din[d].DisplayName) ? din[d].Id : din[d].DisplayName;
                ld.Kind = din[d].Kind ?? "";
                ld.Zone = CityStructureMath.ZoneForKind(ld.Kind);
                ld.AngleDeg = CityStructureMath.NormalizeDeg(theta[d] * 180f / (float)Math.PI);
                ld.MinX = float.MaxValue; ld.MinZ = float.MaxValue; ld.MaxX = float.MinValue; ld.MaxZ = float.MinValue;
                districts.Add(ld);
            }
            int[] cellDistrict = new int[total];
            for (int i = 0; i < total; i++) cellDistrict[i] = -1;
            for (int b = 0; b < blocks.Count; b++)
            {
                LayoutBlock blk = blocks[b];
                int d = blockDistrict[b];
                blk.DistrictIndex = d;
                blk.Zone = districts[d].Zone;
                LayoutDistrict ld = districts[d];
                ld.BlockCount++;
                if (blk.MinX < ld.MinX) ld.MinX = blk.MinX; if (blk.MaxX > ld.MaxX) ld.MaxX = blk.MaxX;
                if (blk.MinZ < ld.MinZ) ld.MinZ = blk.MinZ; if (blk.MaxZ > ld.MaxZ) ld.MaxZ = blk.MaxZ;
                ld.CentreX += blk.CentreX; ld.CentreZ += blk.CentreZ;
                // district polygon = hull of its blocks' corners
                ld.Polygon.Add(new LayoutPoint(blk.MinX, blk.MinZ));
                ld.Polygon.Add(new LayoutPoint(blk.MaxX, blk.MinZ));
                ld.Polygon.Add(new LayoutPoint(blk.MaxX, blk.MaxZ));
                ld.Polygon.Add(new LayoutPoint(blk.MinX, blk.MaxZ));
            }
            for (int d = 0; d < D; d++)
            {
                LayoutDistrict ld = districts[d];
                if (ld.BlockCount > 0)
                {
                    ld.CentreX /= ld.BlockCount; ld.CentreZ /= ld.BlockCount;
                    ld.Polygon = CityStructureMath.ConvexHull(ld.Polygon);
                }
                else
                {
                    ld.CentreX = cx0; ld.CentreZ = cz0; ld.MinX = ld.MaxX = cx0; ld.MinZ = ld.MaxZ = cz0;
                }
            }
            // per-cell district label (from its block)
            for (int iz = 0; iz < RH; iz++)
                for (int ix = 0; ix < RW; ix++)
                {
                    int i = iz * RW + ix;
                    if (cellBlock[i] >= 0) cellDistrict[i] = blocks[cellBlock[i]].DistrictIndex;
                }
            L.Blocks = blocks;
            L.Districts = districts;
            L.CellDistrict = cellDistrict;

            // ---- 4+5. lots + houses per block ----
            int resMin = Math.Max(1, (int)Math.Floor(p.ResDepthMinM / R));
            int resMax = Math.Max(resMin, (int)Math.Floor(p.ResDepthMaxM / R));
            int comMin = Math.Max(1, (int)Math.Floor(p.ComDepthMinM / R));
            int comMax = Math.Max(comMin, (int)Math.Floor(p.ComDepthMaxM / R));
            int indMin = Math.Max(1, (int)Math.Floor(p.IndDepthMinM / R));
            int indMax = Math.Max(indMin, (int)Math.Floor(p.IndDepthMaxM / R));

            List<LayoutLot> lots = new List<LayoutLot>();
            List<LayoutHouse> houses = new List<LayoutHouse>();
            int[] cellBlockArr = cellBlock;

            for (int b = 0; b < blocks.Count; b++)
            {
                LayoutBlock blk = blocks[b];
                string zone = blk.Zone;
                ulong lotSeed = ((ulong)(uint)p.Seed) ^ 0x51UL;
                SplitMix64 lrng = new SplitMix64(LayoutHash.Combine(lotSeed, b, 7));
                float pitch = zone == "industrial" ? p.LotPitchIndustrial : (zone == "commercial" ? p.LotPitchCommercial : p.LotPitchResidential);
                int minD = zone == "industrial" ? indMin : (zone == "commercial" ? comMin : resMin);
                int maxD = zone == "industrial" ? indMax : (zone == "commercial" ? comMax : resMax);
                float ox = lrng.NextFloat() * pitch;
                float oz = lrng.NextFloat() * pitch;
                int maxJ = (int)Math.Ceiling(H / pitch) + 1;
                int maxI = (int)Math.Ceiling(W / pitch) + 2;
                for (int j = 0; j < maxJ; j++)
                {
                    float z = oz + j * pitch;
                    if (z < 0f || z >= H) continue;
                    float shift = (j & 1) == 0 ? 0f : pitch * 0.5f;
                    for (int i = 0; i < maxI; i++)
                    {
                        float x = ox + shift + i * pitch;
                        if (x < 0f || x >= W) continue;
                        int ix = (int)(x / R), iz = (int)(z / R);
                        if (ix < 0 || ix >= RW || iz < 0 || iz >= RH) continue;
                        int ci = iz * RW + ix;
                        if (cellKind[ci] != 3 || cellBlockArr[ci] != b) continue;
                        int dcell = depth[ci];
                        if (dcell < minD || dcell > maxD) continue;

                        // key + scale (deterministic; re-roll if key already used within 20 m)
                        HouseEntry entry = null; float scale = 1f;
                        PickHouse(zone, ref lrng, x, z, houses, catalog, out entry, out scale);
                        if (entry == null) continue;

                        // yaw faces nearest street cell
                        int sc = nearStreet[ci];
                        float sx = ((sc % RW) + 0.5f) * R, sz = ((sc / RW) + 0.5f) * R;
                        float yaw = CityStructureMath.NormalizeDeg((float)(Math.Atan2(sx - x, sz - z) * 180.0 / Math.PI));
                        float hx = 0.5f * entry.FootprintW * scale;
                        float hz = 0.5f * entry.FootprintD * scale;

                        if (!FootprintFitsBlock(x, z, yaw, hx, hz, b, RW, RH, R, cellKind, cellBlockArr)) continue;

                        bool overlap = false;
                        for (int hi = 0; hi < houses.Count; hi++)
                        {
                            LayoutHouse oh = houses[hi];
                            if (CityStructureMath.ObbOverlap(x, z, yaw, hx, hz, oh.X, oh.Z, oh.YawDeg,
                                0.5f * oh.FootprintW * oh.Scale, 0.5f * oh.FootprintD * oh.Scale))
                            { overlap = true; break; }
                        }
                        if (overlap) continue;

                        LayoutLot lot = new LayoutLot();
                        lot.Index = lots.Count;
                        lot.BlockIndex = b;
                        lot.DistrictIndex = blk.DistrictIndex;
                        lot.DistrictId = districts[blk.DistrictIndex].Id;
                        lot.Zone = zone;
                        lot.X = x; lot.Z = z; lot.YawDeg = yaw;
                        lot.PitchM = pitch;
                        lot.InteriorDepthCells = dcell;
                        lots.Add(lot);

                        LayoutHouse house = new LayoutHouse();
                        house.Index = houses.Count;
                        house.LotIndex = lot.Index;
                        house.BlockIndex = b;
                        house.DistrictIndex = blk.DistrictIndex;
                        house.DistrictId = lot.DistrictId;
                        house.Key = entry.Key;
                        house.Zone = zone;
                        house.X = x; house.Z = z; house.YawDeg = yaw; house.Scale = scale;
                        house.FootprintW = entry.FootprintW; house.FootprintD = entry.FootprintD;
                        houses.Add(house);
                        districts[blk.DistrictIndex].LotCount++;
                    }
                }
            }
            L.Lots = lots;
            L.Houses = houses;

            // ---- 6. street graph edges (Voronoi boundary segments between adjacent sites) ----
            Dictionary<int, List<int>> pairCells = new Dictionary<int, List<int>>();
            float edgeBand = w + 2f * R;
            for (int iz = 0; iz < RH; iz++)
            {
                for (int ix = 0; ix < RW; ix++)
                {
                    int i = iz * RW + ix;
                    int a = near[i], b2 = second[i];
                    if (a < 0 || b2 < 0 || a == b2) continue;
                    if (diff[i] >= edgeBand) continue;
                    int lo = Math.Min(a, b2), hi = Math.Max(a, b2);
                    int key = lo * nSites + hi;
                    List<int> list;
                    if (!pairCells.TryGetValue(key, out list)) { list = new List<int>(); pairCells[key] = list; }
                    list.Add(i);
                }
            }
            List<int> pairKeys = new List<int>(pairCells.Keys);
            pairKeys.Sort();
            List<LayoutEdge> edges = new List<LayoutEdge>();
            for (int pk = 0; pk < pairKeys.Count; pk++)
            {
                int key = pairKeys[pk];
                List<int> cells2 = pairCells[key];
                if (cells2.Count < 2) continue;
                // two extreme cells of the boundary point cloud
                int c0 = cells2[0];
                int ea = ExtremeCell(cells2, c0, RW, R);
                int eb = ExtremeCell(cells2, ea, RW, R);
                float ax = ((ea % RW) + 0.5f) * R, az = ((ea / RW) + 0.5f) * R;
                float bx = ((eb % RW) + 0.5f) * R, bz = ((eb / RW) + 0.5f) * R;
                float len2 = (bx - ax) * (bx - ax) + (bz - az) * (bz - az);
                if (len2 < (0.3f * p.CellM) * (0.3f * p.CellM)) continue;
                LayoutEdge e = new LayoutEdge();
                e.SiteA = key / nSites; e.SiteB = key % nSites;
                e.Ax = ax; e.Az = az; e.Bx = bx; e.Bz = bz;
                edges.Add(e);
            }
            L.Edges = edges;

            // ---- lamps: one per block at the street cell nearest to the block's first lot (or block centre) ----
            List<LayoutLamp> lamps = new List<LayoutLamp>();
            HashSet<int> lampCells = new HashSet<int>();
            int[] firstLotOfBlock = new int[blocks.Count];
            for (int b = 0; b < blocks.Count; b++) firstLotOfBlock[b] = -1;
            for (int li = 0; li < lots.Count; li++) if (firstLotOfBlock[lots[li].BlockIndex] < 0) firstLotOfBlock[lots[li].BlockIndex] = li;
            int lampStep = Math.Max(1, (int)Math.Ceiling(blocks.Count / 24.0));
            for (int b = 0; b < blocks.Count; b += lampStep)
            {
                LayoutBlock blk = blocks[b];
                float px = blk.CentreX, pz = blk.CentreZ;
                if (firstLotOfBlock[b] >= 0) { px = lots[firstLotOfBlock[b]].X; pz = lots[firstLotOfBlock[b]].Z; }
                int pix = Math.Min(RW - 1, Math.Max(0, (int)(px / R))), piz = Math.Min(RH - 1, Math.Max(0, (int)(pz / R)));
                int sc = nearStreet[piz * RW + pix];
                if (sc < 0 || lampCells.Contains(sc)) sc = FindNearbyStreet(sc >= 0 ? sc : piz * RW + pix, RW, RH, street);
                if (sc < 0 || lampCells.Contains(sc)) continue;
                lampCells.Add(sc);
                LayoutLamp lamp = new LayoutLamp();
                lamp.X = ((sc % RW) + 0.5f) * R; lamp.Z = ((sc / RW) + 0.5f) * R;
                lamp.YawDeg = CityStructureMath.NormalizeDeg((float)(Math.Atan2(blk.CentreX - lamp.X, blk.CentreZ - lamp.Z) * 180.0 / Math.PI));
                lamp.BlockIndex = b;
                lamps.Add(lamp);
            }
            L.Lamps = lamps;

            // ---- masks, merged rects, coverage ----
            bool[] streetMask = new bool[total];
            bool[] sidewalkMask = new bool[total];
            bool[] blockMask = new bool[total];
            int sCells = 0, wCells = 0, bCells = 0;
            byte[] kinds = new byte[total];
            for (int i = 0; i < total; i++)
            {
                if (cellKind[i] == 1) { streetMask[i] = true; kinds[i] = CityLayout.KindStreet; sCells++; }
                else if (cellKind[i] == 2) { sidewalkMask[i] = true; kinds[i] = CityLayout.KindSidewalk; wCells++; }
                else if (cellKind[i] == 3) { blockMask[i] = true; kinds[i] = CityLayout.KindBlock; bCells++; }
                else { kinds[i] = CityLayout.KindNone; }
            }
            L.CellKind = kinds;
            L.CellBlock = cellBlockArr;
            L.StreetCells = sCells; L.SidewalkCells = wCells; L.BlockCells = bCells;
            // Scene rect lists: coarsened greedy merges keep the object count sane.
            //   roads: smallest of exact 2 m / 4 m half / 8 m half that yields < 300 rects
            //   sidewalks: 4 m coarse, any-cell rule (drawn under holders; spilling cells are hidden by roads / block pads)
            //   block pads: 4 m coarse, half-cell rule
            int dummyArea;
            List<LayoutRect> roads = CityStructureMath.MergeCoarse(kinds, RW, RH, R, CityLayout.KindStreet, 1, 1, 1, out dummyArea);
            int roadBs = 1;
            if (roads.Count >= 300) { roads = CityStructureMath.MergeCoarse(kinds, RW, RH, R, CityLayout.KindStreet, 2, 1, 2, out dummyArea); roadBs = 2; }
            if (roads.Count >= 300) { roads = CityStructureMath.MergeCoarse(kinds, RW, RH, R, CityLayout.KindStreet, 4, 1, 2, out dummyArea); roadBs = 4; }
            L.RoadRects = roads; L.RoadCoarsen = roadBs;
            L.SidewalkRects = CityStructureMath.MergeCoarse(kinds, RW, RH, R, CityLayout.KindSidewalk, 2, 1, 4, out dummyArea);
            L.SidewalkCoarsen = 2;
            L.BlockRects = CityStructureMath.MergeCoarse(kinds, RW, RH, R, CityLayout.KindBlock, 2, 1, 2, out dummyArea);
            L.BlockCoarsen = 2;
            // keep working masks referenced so the exact-mask merge helper stays exercised here too
            if (streetMask.Length != total || sidewalkMask.Length != total || blockMask.Length != total) throw new InvalidOperationException("mask size mismatch");

            // ---- deterministic content hash ----
            Fnv64 h = new Fnv64();
            h.Init();
            h.AddInt(p.Seed); h.AddFloat(W); h.AddFloat(H); h.AddFloat(p.CellM); h.AddString(L.CityId);
            for (int i = 0; i < sites.Count; i++) { h.AddFloat(sites[i].X); h.AddFloat(sites[i].Z); }
            for (int i = 0; i < total; i++) { h.AddInt(kinds[i]); h.AddInt(cellBlockArr[i]); h.AddInt(cellDistrict[i]); }
            for (int i = 0; i < blocks.Count; i++) { h.AddInt(blocks[i].DistrictIndex); h.AddInt(blocks[i].SiteIndex); h.AddInt(blocks[i].CellCount); }
            for (int i = 0; i < lots.Count; i++) { h.AddFloat(lots[i].X); h.AddFloat(lots[i].Z); h.AddFloat(lots[i].YawDeg); h.AddString(lots[i].DistrictId); }
            for (int i = 0; i < houses.Count; i++) { h.AddString(houses[i].Key); h.AddFloat(houses[i].Scale); h.AddFloat(houses[i].YawDeg); }
            for (int i = 0; i < L.RoadRects.Count; i++) { h.AddFloat(L.RoadRects[i].XMin); h.AddFloat(L.RoadRects[i].ZMin); h.AddFloat(L.RoadRects[i].XMax); h.AddFloat(L.RoadRects[i].ZMax); }
            for (int i = 0; i < L.Edges.Count; i++) { h.AddInt(L.Edges[i].SiteA); h.AddInt(L.Edges[i].SiteB); h.AddFloat(L.Edges[i].Ax); h.AddFloat(L.Edges[i].Az); h.AddFloat(L.Edges[i].Bx); h.AddFloat(L.Edges[i].Bz); }
            L.Hash = h.Value;
            return L;
        }

        private static int ExtremeCell(List<int> cells, int fromCell, int rw, float raster)
        {
            int fx = fromCell % rw, fz = fromCell / rw;
            int best = fromCell; double bestD = -1;
            for (int i = 0; i < cells.Count; i++)
            {
                int c = cells[i]; int cx = c % rw, cz = c / rw;
                double d = (double)(cx - fx) * (cx - fx) + (double)(cz - fz) * (cz - fz);
                if (d > bestD) { bestD = d; best = c; }
            }
            return best;
        }

        private static int FindNearbyStreet(int cell, int rw, int rh, bool[] street)
        {
            int cx = cell % rw, cz = cell / rw;
            for (int r = 1; r <= 12; r++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dz) != r) continue;
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= rw || z >= rh) continue;
                        if (street[z * rw + x]) return z * rw + x;
                    }
                }
            }
            return -1;
        }

        private static bool FootprintFitsBlock(float x, float z, float yawDeg, float hx, float hz, int block,
            int rw, int rh, float raster, int[] cellKind, int[] cellBlock)
        {
            double rad = yawDeg * Math.PI / 180.0;
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            float ex = hx + 0.5f, ez = hz + 0.5f; // 0.5 m inflation so the sample grid cannot miss a thin notch
            for (int v = -2; v <= 2; v++)
            {
                for (int u = -2; u <= 2; u++)
                {
                    float lx = (u * 0.5f) * ex, lz = (v * 0.5f) * ez;
                    // local (lx, lz) -> world: Unity yaw rotation around Y: x' = lx*cos + lz*sin, z' = -lx*sin + lz*cos
                    float wx = x + lx * c + lz * s;
                    float wz = z - lx * s + lz * c;
                    int ix = (int)(wx / raster), iz = (int)(wz / raster);
                    if (ix < 0 || iz < 0 || ix >= rw || iz >= rh) return false;
                    int ci = iz * rw + ix;
                    if (cellKind[ci] != 3 || cellBlock[ci] != block) return false;
                }
            }
            return true;
        }

        private static void PickHouse(string zone, ref SplitMix64 rng, float x, float z, List<LayoutHouse> houses,
            HouseCatalog catalog, out HouseEntry entry, out float scale)
        {
            List<HouseEntry> family;
            if (zone == "industrial")
            {
                family = rng.NextFloat() < 0.70f ? catalog.IndustrialGarage : catalog.IndustrialShed;
                scale = 1.10f + 0.15f * rng.NextFloat(); // 1.10 .. 1.25
            }
            else if (zone == "commercial")
            {
                family = rng.NextFloat() < 0.65f ? catalog.CommercialLarge : catalog.CommercialMedium;
                scale = 1.00f + 0.12f * rng.NextFloat(); // 1.00 .. 1.12
            }
            else
            {
                family = rng.NextFloat() < 0.55f ? catalog.ResidentialSmall : catalog.ResidentialMedium;
                scale = 0.94f + 0.10f * rng.NextFloat(); // 0.94 .. 1.04
            }
            entry = null;
            if (family == null || family.Count == 0) return;
            // up to 6 rolls avoiding a key already used within 20 m; then first family key that is free near; else roll
            for (int t = 0; t < 6; t++)
            {
                HouseEntry cand = family[rng.NextInt(family.Count)];
                if (!KeyNear(cand.Key, x, z, houses, 20f)) { entry = cand; return; }
            }
            for (int i = 0; i < family.Count; i++)
            {
                if (!KeyNear(family[i].Key, x, z, houses, 20f)) { entry = family[i]; return; }
            }
            entry = family[rng.NextInt(family.Count)];
        }

        private static bool KeyNear(string key, float x, float z, List<LayoutHouse> houses, float radius)
        {
            float r2 = radius * radius;
            for (int i = houses.Count - 1; i >= 0 && i >= houses.Count - 64; i--)
            {
                LayoutHouse h = houses[i];
                if (h.Key != key) continue;
                float dx = h.X - x, dz = h.Z - z;
                if (dx * dx + dz * dz < r2) return true;
            }
            return false;
        }
    }

    // =====================================================================================================
    //  CITY ASSET READER (parses Data/Core/Cities/*.asset raw text; pure System.IO)
    // =====================================================================================================
    public static class CityAssetReader
    {
        public static List<CityInput> ParseDirectory(string dir)
        {
            List<CityInput> list = new List<CityInput>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return list;
            string[] files = Directory.GetFiles(dir, "*.asset");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                CityInput c = Parse(File.ReadAllText(files[i]));
                if (c != null && !string.IsNullOrEmpty(c.Id)) list.Add(c);
            }
            return list;
        }

        public static CityInput Parse(string yaml)
        {
            if (string.IsNullOrEmpty(yaml)) return null;
            CityInput c = new CityInput();
            string[] lines = yaml.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inDistricts = false;
            DistrictInput cur = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                int indent = 0;
                while (indent < line.Length && (line[indent] == ' ' || line[indent] == '\t')) indent++;
                string t = line.Trim();
                // Unity YAML: MonoBehaviour fields sit at 2-space indent; district list items are "  - id: ..." at 2 spaces
                // with their "displayName:" / "kind:" at 4 spaces.
                if (indent == 2 && !t.StartsWith("- ", StringComparison.Ordinal))
                {
                    inDistricts = false; cur = null;
                    if (t == "districts:") { inDistricts = true; continue; }
                    if (t.StartsWith("id:", StringComparison.Ordinal)) c.Id = t.Substring(3).Trim();
                    else if (t.StartsWith("displayName:", StringComparison.Ordinal)) c.DisplayName = t.Substring(12).Trim();
                    else if (t.StartsWith("unlockLevel:", StringComparison.Ordinal))
                    {
                        int v; if (int.TryParse(t.Substring(12).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) c.UnlockLevel = v;
                    }
                    continue;
                }
                if (!inDistricts) continue;
                if (indent == 2 && t.StartsWith("- id:", StringComparison.Ordinal))
                {
                    cur = new DistrictInput();
                    cur.Id = t.Substring(5).Trim();
                    c.Districts.Add(cur);
                }
                else if (cur != null && indent >= 4 && t.StartsWith("displayName:", StringComparison.Ordinal)) cur.DisplayName = t.Substring(12).Trim();
                else if (cur != null && indent >= 4 && t.StartsWith("kind:", StringComparison.Ordinal)) cur.Kind = t.Substring(5).Trim();
            }
            return string.IsNullOrEmpty(c.Id) ? null : c;
        }

        /// <summary>Fallback table for the 6 procedural cities (mirrors Data/Core/Cities/*.asset read on 2026-12-28).</summary>
        public static List<CityInput> BuiltIn()
        {
            List<CityInput> list = new List<CityInput>();
            list.Add(Make("millport", "Millport", 3, new[] { "harbor", "Harbor", "waterfront", "docks", "Docks", "industrial", "upland", "Upland", "residential", "rail_yard", "Rail Yard", "industrial" }));
            list.Add(Make("st_jude", "St. Jude Parish", 4, new[] { "chapel", "Chapel", "civic", "commons", "Commons", "residential", "orchards", "Orchards", "rural" }));
            list.Add(Make("timberline", "Timberline", 5, new[] { "mill", "The Mill", "industrial", "camp", "Camp", "residential", "ridge", "The Ridge", "wild" }));
            list.Add(Make("cedar_crest", "Cedar Crest", 6, new[] { "campus", "Campus", "college", "town_square", "Town Square", "commercial", "hills", "The Hills", "residential" }));
            list.Add(Make("caldera", "Caldera City", 7, new[] { "capitol", "Capitol", "civic", "crater", "The Crater", "industrial", "foundry", "Foundry Row", "industrial" }));
            list.Add(Make("new_york", "New York", 8, new[] { "midtown", "Midtown", "commercial", "penthouse_row", "Penthouse Row", "hospitality", "harbor_yard", "Harbor Yard", "industrial", "subway_row", "Subway Row", "underground" }));
            return list;
        }

        private static CityInput Make(string id, string name, int unlock, string[] triples)
        {
            CityInput c = new CityInput();
            c.Id = id; c.DisplayName = name; c.UnlockLevel = unlock;
            for (int i = 0; i + 2 < triples.Length; i += 3) c.Districts.Add(new DistrictInput(triples[i], triples[i + 1], triples[i + 2]));
            return c;
        }
    }

    // =====================================================================================================
    //  JSON OUTPUT (layout summary for later interactable wiring)
    // =====================================================================================================
    public static class CityLayoutJson
    {
        private static string F(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public static string Serialize(CityLayout l)
        {
            StringBuilder sb = new StringBuilder(65536);
            sb.Append("{\n");
            sb.Append("  \"cityId\": \"").Append(Esc(l.CityId)).Append("\",\n");
            sb.Append("  \"seed\": ").Append(l.Seed).Append(",\n");
            sb.Append("  \"deterministicHash\": \"0x").Append(l.Hash.ToString("X16", CultureInfo.InvariantCulture)).Append("\",\n");
            sb.Append("  \"widthM\": ").Append(F(l.WidthM)).Append(", \"heightM\": ").Append(F(l.HeightM)).Append(",\n");
            sb.Append("  \"cellM\": ").Append(F(l.CellM)).Append(", \"gridW\": ").Append(l.GridW).Append(", \"gridH\": ").Append(l.GridH)
              .Append(", \"rasterM\": ").Append(F(l.RasterM)).Append(", \"rasterW\": ").Append(l.RasterW).Append(", \"rasterH\": ").Append(l.RasterH).Append(",\n");
            sb.Append("  \"coverage\": { \"street\": ").Append(F(l.StreetCoverage * 100f)).Append(", \"sidewalk\": ").Append(F(l.SidewalkCoverage * 100f))
              .Append(", \"block\": ").Append(F(l.BlockCoverage * 100f)).Append(" },\n");
            sb.Append("  \"counts\": { \"sites\": ").Append(l.Sites.Count).Append(", \"blocks\": ").Append(l.Blocks.Count)
              .Append(", \"districts\": ").Append(l.Districts.Count).Append(", \"lots\": ").Append(l.Lots.Count)
              .Append(", \"houses\": ").Append(l.Houses.Count).Append(", \"roadRects\": ").Append(l.RoadRects.Count)
              .Append(", \"sidewalkRects\": ").Append(l.SidewalkRects.Count).Append(", \"blockRects\": ").Append(l.BlockRects.Count)
              .Append(", \"edges\": ").Append(l.Edges.Count).Append(", \"lamps\": ").Append(l.Lamps.Count)
              .Append(" },\n");
            sb.Append("  \"rectCoarsen\": { \"road\": ").Append(l.RoadCoarsen).Append(", \"sidewalk\": ").Append(l.SidewalkCoarsen).Append(", \"block\": ").Append(l.BlockCoarsen).Append(" },\n");

            sb.Append("  \"districts\": [\n");
            for (int i = 0; i < l.Districts.Count; i++)
            {
                LayoutDistrict d = l.Districts[i];
                sb.Append("    { \"id\": \"").Append(Esc(d.Id)).Append("\", \"displayName\": \"").Append(Esc(d.DisplayName))
                  .Append("\", \"kind\": \"").Append(Esc(d.Kind)).Append("\", \"zone\": \"").Append(Esc(d.Zone))
                  .Append("\", \"angleDeg\": ").Append(F(d.AngleDeg))
                  .Append(", \"centre\": [").Append(F(d.CentreX)).Append(", ").Append(F(d.CentreZ)).Append("]")
                  .Append(", \"blocks\": ").Append(d.BlockCount).Append(", \"lots\": ").Append(d.LotCount)
                  .Append(", \"bounds\": [").Append(F(d.MinX)).Append(", ").Append(F(d.MinZ)).Append(", ").Append(F(d.MaxX)).Append(", ").Append(F(d.MaxZ)).Append("]")
                  .Append(", \"polygon\": [");
                for (int k = 0; k < d.Polygon.Count; k++)
                {
                    if (k > 0) sb.Append(", ");
                    sb.Append("[").Append(F(d.Polygon[k].X)).Append(", ").Append(F(d.Polygon[k].Z)).Append("]");
                }
                sb.Append("] }").Append(i + 1 < l.Districts.Count ? "," : "").Append("\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"blocks\": [\n");
            for (int i = 0; i < l.Blocks.Count; i++)
            {
                LayoutBlock b = l.Blocks[i];
                sb.Append("    { \"index\": ").Append(b.Index).Append(", \"districtId\": \"").Append(Esc(l.Districts[b.DistrictIndex].Id))
                  .Append("\", \"zone\": \"").Append(Esc(b.Zone)).Append("\", \"site\": ").Append(b.SiteIndex)
                  .Append(", \"centre\": [").Append(F(b.CentreX)).Append(", ").Append(F(b.CentreZ)).Append("]")
                  .Append(", \"bounds\": [").Append(F(b.MinX)).Append(", ").Append(F(b.MinZ)).Append(", ").Append(F(b.MaxX)).Append(", ").Append(F(b.MaxZ)).Append("]")
                  .Append(", \"areaM2\": ").Append(F(b.AreaM2)).Append(" }").Append(i + 1 < l.Blocks.Count ? "," : "").Append("\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"lots\": [\n");
            for (int i = 0; i < l.Lots.Count; i++)
            {
                LayoutLot t = l.Lots[i];
                sb.Append("    { \"index\": ").Append(t.Index).Append(", \"block\": ").Append(t.BlockIndex)
                  .Append(", \"districtId\": \"").Append(Esc(t.DistrictId)).Append("\", \"zone\": \"").Append(Esc(t.Zone))
                  .Append("\", \"x\": ").Append(F(t.X)).Append(", \"z\": ").Append(F(t.Z)).Append(", \"yawDeg\": ").Append(F(t.YawDeg))
                  .Append(", \"pitchM\": ").Append(F(t.PitchM)).Append(", \"houseKey\": \"").Append(Esc(l.Houses[i].Key))
                  .Append("\", \"scale\": ").Append(F(l.Houses[i].Scale)).Append(" }").Append(i + 1 < l.Lots.Count ? "," : "").Append("\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"houses\": [\n");
            for (int i = 0; i < l.Houses.Count; i++)
            {
                LayoutHouse h = l.Houses[i];
                sb.Append("    { \"index\": ").Append(h.Index).Append(", \"key\": \"").Append(Esc(h.Key))
                  .Append("\", \"x\": ").Append(F(h.X)).Append(", \"z\": ").Append(F(h.Z)).Append(", \"yawDeg\": ").Append(F(h.YawDeg))
                  .Append(", \"scale\": ").Append(F(h.Scale)).Append(", \"districtId\": \"").Append(Esc(h.DistrictId))
                  .Append("\", \"zone\": \"").Append(Esc(h.Zone)).Append("\", \"block\": ").Append(h.BlockIndex)
                  .Append(", \"footprint\": [").Append(F(h.FootprintW)).Append(", ").Append(F(h.FootprintD)).Append("] }")
                  .Append(i + 1 < l.Houses.Count ? "," : "").Append("\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"roadRects\": [");
            for (int i = 0; i < l.RoadRects.Count; i++)
            {
                LayoutRect r = l.RoadRects[i];
                if (i > 0) sb.Append(",");
                if (i % 6 == 0) sb.Append("\n    ");
                sb.Append("{\"xMin\":").Append(F(r.XMin)).Append(",\"zMin\":").Append(F(r.ZMin)).Append(",\"xMax\":").Append(F(r.XMax)).Append(",\"zMax\":").Append(F(r.ZMax)).Append("}");
            }
            sb.Append("\n  ],\n");

            sb.Append("  \"blockRects\": [");
            for (int i = 0; i < l.BlockRects.Count; i++)
            {
                LayoutRect r = l.BlockRects[i];
                if (i > 0) sb.Append(",");
                if (i % 6 == 0) sb.Append("\n    ");
                sb.Append("{\"xMin\":").Append(F(r.XMin)).Append(",\"zMin\":").Append(F(r.ZMin)).Append(",\"xMax\":").Append(F(r.XMax)).Append(",\"zMax\":").Append(F(r.ZMax)).Append("}");
            }
            sb.Append("\n  ],\n");

            sb.Append("  \"streetGraph\": { \"sites\": [");
            for (int i = 0; i < l.Sites.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("{\"index\": ").Append(l.Sites[i].Index).Append(", \"x\": ").Append(F(l.Sites[i].X)).Append(", \"z\": ").Append(F(l.Sites[i].Z)).Append("}");
            }
            sb.Append("], \"edges\": [\n");
            for (int i = 0; i < l.Edges.Count; i++)
            {
                LayoutEdge e = l.Edges[i];
                sb.Append("    {\"a\": ").Append(e.SiteA).Append(", \"b\": ").Append(e.SiteB)
                  .Append(", \"ax\": ").Append(F(e.Ax)).Append(", \"az\": ").Append(F(e.Az)).Append(", \"bx\": ").Append(F(e.Bx)).Append(", \"bz\": ").Append(F(e.Bz)).Append("}")
                  .Append(i + 1 < l.Edges.Count ? "," : "").Append("\n");
            }
            sb.Append("  ] },\n");

            sb.Append("  \"lamps\": [");
            for (int i = 0; i < l.Lamps.Count; i++)
            {
                if (i > 0) sb.Append(",");
                if (i % 6 == 0) sb.Append("\n    ");
                sb.Append("{\"x\":").Append(F(l.Lamps[i].X)).Append(",\"z\":").Append(F(l.Lamps[i].Z)).Append(",\"yawDeg\":").Append(F(l.Lamps[i].YawDeg)).Append(",\"block\":").Append(l.Lamps[i].BlockIndex).Append("}");
            }
            sb.Append("\n  ]\n}\n");
            return sb.ToString();
        }

        private static string Esc(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }

    // =====================================================================================================
    //  MINI JSON READER (houses.json only; pure System.*)
    // =====================================================================================================
    internal sealed class MiniJson
    {
        private string _s;
        private int _i;

        public static object Parse(string text)
        {
            MiniJson p = new MiniJson();
            p._s = text ?? "";
            p._i = 0;
            p.Ws();
            return p.Value();
        }

        public static string Str(Dictionary<string, object> o, string key, string fallback)
        {
            object v; if (o != null && o.TryGetValue(key, out v) && v is string) return (string)v;
            return fallback;
        }

        public static double Num(Dictionary<string, object> o, string key, double fallback)
        {
            object v; if (o != null && o.TryGetValue(key, out v)) return ToNum(v);
            return fallback;
        }

        public static bool Bool(Dictionary<string, object> o, string key, bool fallback)
        {
            object v; if (o != null && o.TryGetValue(key, out v) && v is bool) return (bool)v;
            return fallback;
        }

        public static List<object> Arr(Dictionary<string, object> o, string key)
        {
            object v; if (o != null && o.TryGetValue(key, out v)) return v as List<object>;
            return null;
        }

        public static double ToNum(object v)
        {
            if (v is double) return (double)v;
            if (v is bool) return ((bool)v) ? 1.0 : 0.0;
            return 0.0;
        }

        private void Ws() { while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++; }

        private object Value()
        {
            Ws();
            if (_i >= _s.Length) throw new FormatException("unexpected end of JSON");
            char c = _s[_i];
            if (c == '{')
            {
                _i++;
                Dictionary<string, object> d = new Dictionary<string, object>(StringComparer.Ordinal);
                Ws();
                if (_s[_i] == '}') { _i++; return d; }
                while (true)
                {
                    Ws();
                    string k = StrTok();
                    Ws();
                    if (_s[_i] != ':') throw new FormatException("expected ':' in JSON object");
                    _i++;
                    d[k] = Value();
                    Ws();
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; break; }
                    throw new FormatException("expected ',' or '}' in JSON object");
                }
                return d;
            }
            if (c == '[')
            {
                _i++;
                List<object> l = new List<object>();
                Ws();
                if (_s[_i] == ']') { _i++; return l; }
                while (true)
                {
                    l.Add(Value());
                    Ws();
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; break; }
                    throw new FormatException("expected ',' or ']' in JSON array");
                }
                return l;
            }
            if (c == '"') return StrTok();
            if (c == 't') { _i += 4; return true; }
            if (c == 'f') { _i += 5; return false; }
            if (c == 'n') { _i += 4; return null; }
            int st = _i;
            while (_i < _s.Length && "-+0123456789.eE".IndexOf(_s[_i]) >= 0) _i++;
            return double.Parse(_s.Substring(st, _i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private string StrTok()
        {
            if (_s[_i] != '"') throw new FormatException("expected string in JSON");
            _i++;
            StringBuilder sb = new StringBuilder();
            while (_i < _s.Length && _s[_i] != '"')
            {
                char c = _s[_i++];
                if (c == '\\' && _i < _s.Length)
                {
                    char e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'u':
                            if (_i + 4 <= _s.Length)
                            {
                                sb.Append((char)Convert.ToInt32(_s.Substring(_i, 4), 16));
                                _i += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            _i++;
            return sb.ToString();
        }
    }
}
