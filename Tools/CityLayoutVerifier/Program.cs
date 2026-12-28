// CityLayoutVerifier - offline .NET 6 harness for Editor/CityStructureLayout.cs (no Unity, no Editor run).
//
//   dotnet run --project Tools/CityLayoutVerifier -c Release
//
// For each of the 6 simulated-only cities (millport, st_jude, timberline, cedar_crest, caldera, new_york):
//   - reads the REAL houses.json (Resources/Buildings/houses.json) and the REAL Data/Core/Cities/*.asset
//   - runs CityStructureLayout.Generate twice and requires identical hash + identical JSON (determinism)
//   - checks bounded extents, street coverage 15-35 %, blocks >= 6, all districts covered, lots >= 15, houses >= 10,
//     house OBBs inside their own block interior pixels (never on a street cell), no OBB overlap, centre-distance
//     rule, duplicate-key spacing, road rect mask round-trip, street graph edges, F1F2 helper sanity
//   - writes docs/art/cities/layouts/<id>.json and docs/art/preview/cities/<id>.ppm (convert to PNG with PIL)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Underlord.EditorTools;

namespace Underlord.EditorTools.Verifier
{
    public static class Program
    {
        static int _passed, _failed;
        static readonly List<string> _failures = new List<string>();

        static void Check(bool ok, string label)
        {
            if (ok) { _passed++; return; }
            _failed++;
            _failures.Add(label);
        }

        public static int Main(string[] args)
        {
            string gameRoot = FindGameRoot();
            if (gameRoot == null) { Console.WriteLine("cannot find Assets/_Project/Resources/Buildings/houses.json from " + Directory.GetCurrentDirectory()); return 2; }
            string repoRoot = Path.GetDirectoryName(gameRoot);
            string housesJson = File.ReadAllText(Path.Combine(gameRoot, "Assets/_Project/Resources/Buildings/houses.json"));
            HouseCatalog catalog = HouseCatalog.FromJson(housesJson);
            Console.WriteLine("[harness] houses.json: " + catalog.All.Count + " houses | res small " + catalog.ResidentialSmall.Count + ", res medium " + catalog.ResidentialMedium.Count
                + ", com large " + catalog.CommercialLarge.Count + ", com medium2 " + catalog.CommercialMedium.Count + ", ind garage " + catalog.IndustrialGarage.Count
                + ", ind shed " + catalog.IndustrialShed.Count);
            Check(catalog.All.Count == 64, "catalog: 64 houses parsed from houses.json");

            string citiesDir = Path.Combine(gameRoot, "Assets/_Project/Data/Core/Cities");
            List<CityInput> assets = CityAssetReader.ParseDirectory(citiesDir);
            Dictionary<string, CityInput> byId = new Dictionary<string, CityInput>();
            for (int i = 0; i < assets.Count; i++) byId[assets[i].Id] = assets[i];
            List<CityInput> fallback = CityAssetReader.BuiltIn();
            bool allFromAssets = true;
            for (int i = 0; i < fallback.Count; i++) if (!byId.ContainsKey(fallback[i].Id)) allFromAssets = false;
            bool assetsMatchFallback = allFromAssets;
            if (allFromAssets)
            {
                for (int i = 0; i < fallback.Count; i++)
                {
                    CityInput a = byId[fallback[i].Id], f = fallback[i];
                    if (a.UnlockLevel != f.UnlockLevel || a.DisplayName != f.DisplayName || a.Districts.Count != f.Districts.Count) { assetsMatchFallback = false; break; }
                    for (int d = 0; d < f.Districts.Count; d++)
                        if (a.Districts[d].Id != f.Districts[d].Id || a.Districts[d].Kind != f.Districts[d].Kind || a.Districts[d].DisplayName != f.Districts[d].DisplayName) { assetsMatchFallback = false; break; }
                }
            }
            Console.WriteLine("[harness] city assets: " + assets.Count + " parsed from Data/Core/Cities (" + (allFromAssets ? "all 6 procedural present" : "MISSING - using BuiltIn()") + "); assets == BuiltIn(): " + assetsMatchFallback);
            Check(assetsMatchFallback, "city assets: Data/Core/Cities/*.asset match CityAssetReader.BuiltIn() for the 6 cities");

            string layoutsDir = Path.Combine(repoRoot, "docs/art/cities/layouts");
            string previewDir = Path.Combine(repoRoot, "docs/art/preview/cities");
            Directory.CreateDirectory(layoutsDir);
            Directory.CreateDirectory(previewDir);

            List<CityLayout> layouts = new List<CityLayout>();
            for (int ci = 0; ci < fallback.Count; ci++)
            {
                CityInput city = allFromAssets ? byId[fallback[ci].Id] : fallback[ci];
                LayoutParams p = CityStructureParams.ForCity(city);
                CityLayout a = CityStructureLayout.Generate(city, catalog, p);
                CityLayout b = CityStructureLayout.Generate(city, catalog, p);
                string jsonA = CityLayoutJson.Serialize(a);
                string jsonB = CityLayoutJson.Serialize(b);
                layouts.Add(a);

                int districtsWithBlocks = 0, districtsWithHouses = 0;
                for (int d = 0; d < a.Districts.Count; d++)
                {
                    if (a.Districts[d].BlockCount > 0) districtsWithBlocks++;
                    if (a.Districts[d].LotCount > 0) districtsWithHouses++;
                }
                Console.WriteLine("[city] " + a.CityId + ": map " + F(a.WidthM) + " x " + F(a.HeightM) + " m (" + a.GridW + "x" + a.GridH + " sites, cell " + F(a.CellM) + " m, raster " + a.RasterW + "x" + a.RasterH + " @ " + F(a.RasterM) + " m)"
                    + " | blocks " + a.Blocks.Count + ", districts " + districtsWithBlocks + "/" + a.Districts.Count + " (with houses " + districtsWithHouses + "/" + a.Districts.Count + ")"
                    + ", lots " + a.Lots.Count + ", houses " + a.Houses.Count + ", road rects " + a.RoadRects.Count + ", sidewalk rects " + a.SidewalkRects.Count + ", block rects " + a.BlockRects.Count
                    + ", edges " + a.Edges.Count + ", lamps " + a.Lamps.Count + " | coverage street " + Pct(a.StreetCoverage) + "% walk " + Pct(a.SidewalkCoverage) + "% block " + Pct(a.BlockCoverage) + "%"
                    + " | hash 0x" + a.Hash.ToString("X16", CultureInfo.InvariantCulture));
                for (int d = 0; d < a.Districts.Count; d++)
                {
                    LayoutDistrict ld = a.Districts[d];
                    Console.WriteLine("        district " + ld.Id + " [" + ld.Kind + " -> " + ld.Zone + "]: blocks " + ld.BlockCount + ", lots " + ld.LotCount + ", angle " + F(ld.AngleDeg) + ", centre (" + F(ld.CentreX) + ", " + F(ld.CentreZ) + "), hull pts " + ld.Polygon.Count);
                }

                // ---- determinism ----
                Check(a.Hash == b.Hash, a.CityId + ": determinism hash (run 1 == run 2)");
                Check(jsonA == jsonB, a.CityId + ": determinism JSON (run 1 == run 2)");
                Check(a.Lots.Count == b.Lots.Count && a.Houses.Count == b.Houses.Count && a.Blocks.Count == b.Blocks.Count, a.CityId + ": determinism counts");

                // ---- F1F2 helper sanity (brute force on sample points) ----
                bool f1f2ok = true;
                for (int s = 0; s < 64 && f1f2ok; s++)
                {
                    SplitMix64 r = new SplitMix64((ulong)(a.Seed + s * 7919));
                    float x = r.NextFloat() * a.WidthM, z = r.NextFloat() * a.HeightM;
                    float f1, f2; int n1, n2;
                    CityStructureMath.F1F2(x, z, a.Sites, out f1, out f2, out n1, out n2);
                    double b1 = double.MaxValue, b2 = double.MaxValue; int bn1 = -1;
                    for (int k = 0; k < a.Sites.Count; k++)
                    {
                        double dx = a.Sites[k].X - x, dz = a.Sites[k].Z - z;
                        double d = Math.Sqrt(dx * dx + dz * dz);
                        if (d < b1) { b2 = b1; b1 = d; bn1 = k; } else if (d < b2) b2 = d;
                    }
                    if (n1 != bn1 || Math.Abs(f1 - b1) > 1e-3 || Math.Abs(f2 - b2) > 1e-3 || f1 > f2 + 1e-5f) f1f2ok = false;
                }
                Check(f1f2ok, a.CityId + ": F1F2(x, z, sites) matches brute force on 64 sample points");

                // ---- bounded extents ----
                float eps = 0.01f;
                bool bounded = a.WidthM == a.GridW * a.CellM && a.HeightM == a.GridH * a.CellM;
                for (int i = 0; i < a.Lots.Count && bounded; i++)
                    if (a.Lots[i].X < 0 || a.Lots[i].X > a.WidthM || a.Lots[i].Z < 0 || a.Lots[i].Z > a.HeightM) bounded = false;
                for (int i = 0; i < a.Houses.Count && bounded; i++)
                {
                    LayoutHouse h = a.Houses[i];
                    float rad = 0.5f * (float)Math.Sqrt(h.FootprintW * h.FootprintW + h.FootprintD * h.FootprintD) * h.Scale;
                    if (h.X - rad < 0 || h.X + rad > a.WidthM || h.Z - rad < 0 || h.Z + rad > a.HeightM) bounded = false;
                }
                for (int i = 0; i < a.Blocks.Count && bounded; i++)
                {
                    LayoutBlock bl = a.Blocks[i];
                    if (bl.MinX < 0 || bl.MinZ < 0 || bl.MaxX > a.WidthM + eps || bl.MaxZ > a.HeightM + eps) bounded = false;
                }
                for (int i = 0; i < a.RoadRects.Count && bounded; i++)
                {
                    LayoutRect r = a.RoadRects[i];
                    if (r.XMin < 0 || r.ZMin < 0 || r.XMax > a.WidthM + eps || r.ZMax > a.HeightM + eps) bounded = false;
                }
                Check(bounded, a.CityId + ": extents bounded by map (" + F(a.WidthM) + " x " + F(a.HeightM) + " m)");

                // ---- coverage + counts ----
                Check(a.StreetCoverage >= 0.15f && a.StreetCoverage <= 0.35f, a.CityId + ": street coverage 15-35 % (got " + Pct(a.StreetCoverage) + "%)");
                Check(a.Blocks.Count >= 6, a.CityId + ": blocks >= 6 (got " + a.Blocks.Count + ")");
                Check(a.Districts.Count >= 3, a.CityId + ": districts >= 3 (got " + a.Districts.Count + ")");
                Check(districtsWithBlocks == a.Districts.Count, a.CityId + ": every district has blocks (" + districtsWithBlocks + "/" + a.Districts.Count + ")");
                Check(districtsWithHouses == a.Districts.Count, a.CityId + ": every district has houses (" + districtsWithHouses + "/" + a.Districts.Count + ")");
                int sumBlocks = 0; for (int d = 0; d < a.Districts.Count; d++) sumBlocks += a.Districts[d].BlockCount;
                Check(sumBlocks == a.Blocks.Count, a.CityId + ": district block counts sum to block count (" + sumBlocks + " == " + a.Blocks.Count + ")");
                Check(a.Lots.Count >= 15, a.CityId + ": lots >= 15 (got " + a.Lots.Count + ")");
                Check(a.Houses.Count >= 10, a.CityId + ": houses >= 10 (got " + a.Houses.Count + ")");
                Check(a.Houses.Count == a.Lots.Count, a.CityId + ": one house per lot (" + a.Houses.Count + " == " + a.Lots.Count + ")");
                Check(sumBlocks >= 6, a.CityId + ": district sum >= 6");
                Check(a.Edges.Count >= 6, a.CityId + ": street graph edges >= 6 (got " + a.Edges.Count + ")");
                Check(a.RoadRects.Count > 0 && a.RoadRects.Count < 300, a.CityId + ": road rects 1..299 (got " + a.RoadRects.Count + ")");

                // ---- district polygon + angle sanity ----
                bool distOk = true;
                for (int d = 0; d < a.Districts.Count; d++)
                {
                    LayoutDistrict ld = a.Districts[d];
                    if (ld.Polygon.Count < 3) distOk = false;
                    if (ld.AngleDeg < 0 || ld.AngleDeg >= 360) distOk = false;
                    if (ld.Zone != "residential" && ld.Zone != "commercial" && ld.Zone != "industrial") distOk = false;
                }
                Check(distOk, a.CityId + ": district polygons >= 3 pts, angles in [0,360), zones valid");

                // ---- lots never on street cells; lot cell inside its block ----
                bool lotsOk = true; int badLot = 0;
                for (int i = 0; i < a.Lots.Count; i++)
                {
                    LayoutLot lot = a.Lots[i];
                    byte kind = a.KindAt(lot.X, lot.Z);
                    int ix = (int)(lot.X / a.RasterM), iz = (int)(lot.Z / a.RasterM);
                    int cb = a.CellBlock[iz * a.RasterW + ix];
                    if (kind == CityLayout.KindStreet || kind != CityLayout.KindBlock || cb != lot.BlockIndex) { lotsOk = false; badLot++; }
                    if (lot.Zone != a.Districts[lot.DistrictIndex].Zone) lotsOk = false;
                }
                Check(lotsOk, a.CityId + ": no lot on a street cell; every lot inside its block (" + badLot + " bad)");

                // ---- houses: footprints in own block interior (never on street / sidewalk), no OBB overlap ----
                int streetHits = 0, outsideBlock = 0, obbOverlaps = 0, centreRuleBad = 0;
                float minCentre = float.MaxValue, minGap = float.MaxValue;
                for (int i = 0; i < a.Houses.Count; i++)
                {
                    LayoutHouse h = a.Houses[i];
                    if (!FootprintSamplesInsideBlock(a, h, ref streetHits, ref outsideBlock)) { }
                }
                for (int i = 0; i < a.Houses.Count; i++)
                {
                    LayoutHouse hp = a.Houses[i];
                    float phx = 0.5f * hp.FootprintW * hp.Scale, phz = 0.5f * hp.FootprintD * hp.Scale;
                    for (int j = i + 1; j < a.Houses.Count; j++)
                    {
                        LayoutHouse q = a.Houses[j];
                        float qhx = 0.5f * q.FootprintW * q.Scale, qhz = 0.5f * q.FootprintD * q.Scale;
                        float dx = q.X - hp.X, dz = q.Z - hp.Z;
                        float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                        if (dist < minCentre) minCentre = dist;
                        float minSideP = 2f * Math.Min(phx, phz), minSideQ = 2f * Math.Min(qhx, qhz);
                        if (dist < 0.5f * (minSideP + minSideQ) - 1e-3f) centreRuleBad++;
                        if (CityStructureMath.ObbOverlap(hp.X, hp.Z, hp.YawDeg, phx, phz, q.X, q.Z, q.YawDeg, qhx, qhz))
                        {
                            obbOverlaps++;
                            // SAT penetration proxy for the report: centre distance minus the touching distance
                            float rp = 0.5f * (float)Math.Sqrt(4f * (phx * phx + phz * phz));
                            float rq = 0.5f * (float)Math.Sqrt(4f * (qhx * qhx + qhz * qhz));
                            float gap = dist - (rp + rq);
                            if (gap < minGap) minGap = gap;
                        }
                    }
                }
                Check(streetHits == 0, a.CityId + ": no house footprint sample on a street/sidewalk cell (" + streetHits + " hits)");
                Check(outsideBlock == 0, a.CityId + ": every house footprint stays inside its own block interior (" + outsideBlock + " samples outside)");
                Check(obbOverlaps == 0, a.CityId + ": no house OBB overlaps another house OBB (" + obbOverlaps + " pairs)");
                Check(centreRuleBad == 0, a.CityId + ": min centre distance >= half min-side sum for every pair (" + centreRuleBad + " violations)");

                // ---- duplicate keys on adjacent lots ----
                int dupAdjacent = 0;
                for (int i = 0; i < a.Houses.Count; i++)
                    for (int j = i + 1; j < a.Houses.Count; j++)
                    {
                        if (a.Houses[i].Key != a.Houses[j].Key) continue;
                        float dx = a.Houses[i].X - a.Houses[j].X, dz = a.Houses[i].Z - a.Houses[j].Z;
                        if (dx * dx + dz * dz < 19.9f * 19.9f) dupAdjacent++;
                    }
                Check(dupAdjacent == 0, a.CityId + ": no duplicate house key within 20 m (" + dupAdjacent + ")");

                // ---- zone/style families respected ----
                bool familyOk = true;
                for (int i = 0; i < a.Houses.Count; i++)
                {
                    LayoutHouse h = a.Houses[i];
                    HouseEntry e;
                    if (!catalog.ByKey.TryGetValue(h.Key, out e)) { familyOk = false; continue; }
                    if (h.Zone == "residential" && !(e.Size == "small" || e.Size == "medium") || (h.Zone == "residential" && e.Garage)) familyOk = false;
                    if (h.Zone == "commercial" && (!(e.Size == "large" || (e.Size == "medium" && e.Storeys >= 2)) || e.Garage)) familyOk = false;
                    if (h.Zone == "industrial" && !(e.Garage || e.Size == "large")) familyOk = false;
                }
                Check(familyOk, a.CityId + ": house keys match their zone family");

                // ---- rect lists: exact merge helper + coarsened scene rects in bounds / non-overlapping / sane area ----
                int exactMismatch = CheckExactMergeHelper(a);
                Check(exactMismatch == 0, a.CityId + ": MergeRects reproduces the exact street mask (" + exactMismatch + " mismatched cells)");
                float roadRatio, walkRatio, blockRatio;
                bool roadRectsOk = CheckRectsValid(a, a.RoadRects, out roadRatio);
                bool walkRectsOk = CheckRectsValid(a, a.SidewalkRects, out walkRatio);
                bool blockRectsOk = CheckRectsValid(a, a.BlockRects, out blockRatio);
                roadRatio /= Math.Max(1, a.StreetCells);
                walkRatio /= Math.Max(1, a.SidewalkCells);
                blockRatio /= Math.Max(1, a.BlockCells);
                Check(roadRectsOk, a.CityId + ": road rects in bounds and non-overlapping");
                Check(walkRectsOk, a.CityId + ": sidewalk rects in bounds and non-overlapping");
                Check(blockRectsOk, a.CityId + ": block pad rects in bounds and non-overlapping");
                Check(roadRatio >= 0.95f && roadRatio <= 1.60f, a.CityId + ": road rect area / street mask area in 0.95..1.60 (got " + F(roadRatio) + ")");
                Check(walkRatio >= 1.0f && walkRatio <= 2.90f, a.CityId + ": sidewalk rect area / sidewalk mask area in 1.0..2.9 (got " + F(walkRatio) + ")");
                Check(blockRatio >= 0.95f && blockRatio <= 1.60f, a.CityId + ": block pad rect area / block mask area in 0.95..1.60 (got " + F(blockRatio) + ")");

                // ---- edges reference valid sites and lie inside the map ----
                bool edgesOk = a.Edges.Count > 0;
                for (int i = 0; i < a.Edges.Count; i++)
                {
                    LayoutEdge e = a.Edges[i];
                    if (e.SiteA < 0 || e.SiteA >= a.Sites.Count || e.SiteB < 0 || e.SiteB >= a.Sites.Count || e.SiteA == e.SiteB) edgesOk = false;
                    if (e.Ax < 0 || e.Ax > a.WidthM || e.Bx < 0 || e.Bx > a.WidthM || e.Az < 0 || e.Az > a.HeightM || e.Bz < 0 || e.Bz > a.HeightM) edgesOk = false;
                }
                Check(edgesOk, a.CityId + ": street graph edges reference valid sites and stay in bounds");

                // ---- boundary is bounded: ring road of street cells all around the map edge ----
                bool ringOk = true;
                int ringW = Math.Max(1, (int)(a.Params.RingWidth / a.RasterM) - 1);
                for (int iz = 0; iz < a.RasterH && ringOk; iz++)
                    for (int ix = 0; ix < a.RasterW; ix++)
                    {
                        bool edge = ix < ringW || ix >= a.RasterW - ringW || iz < ringW || iz >= a.RasterH - ringW;
                        if (edge && a.CellKind[iz * a.RasterW + ix] != CityLayout.KindStreet) { ringOk = false; break; }
                    }
                Check(ringOk, a.CityId + ": ring road (street cells) bounds the map edge");

                int sceneObjects = a.RoadRects.Count + a.SidewalkRects.Count + a.BlockRects.Count + a.Houses.Count + a.Lamps.Count * 2 + 3;
                Console.WriteLine("        checks: houses in-block ok=" + (streetHits == 0 && outsideBlock == 0) + ", obb overlaps " + obbOverlaps + ", min pair centre dist " + F(minCentre) + " m, min key-reuse<20m " + dupAdjacent
                    + " | rects road " + a.RoadRects.Count + " (coarsen " + a.RoadCoarsen + " cells, area x" + F(roadRatio) + "), side " + a.SidewalkRects.Count + " (x" + F(walkRatio) + "), block " + a.BlockRects.Count + " (x" + F(blockRatio) + "), est. scene objects " + sceneObjects);
                Console.WriteLine("        house keys used " + CountDistinct(a.Houses) + " distinct");

                // ---- artifacts: layout JSON + PPM preview ----
                string jsonPath = Path.Combine(layoutsDir, a.CityId + ".json");
                File.WriteAllText(jsonPath, jsonA);
                string ppmPath = Path.Combine(previewDir, a.CityId + ".ppm");
                WritePreviewPpm(a, ppmPath, 4);
            }

            Console.WriteLine();
            Console.WriteLine("previews: docs/art/preview/cities/<city>.ppm written for " + layouts.Count + " cities (convert to .png with PIL)");
            Console.WriteLine("layouts:  docs/art/cities/layouts/<city>.json written for " + layouts.Count + " cities");
            if (_failures.Count > 0)
            {
                Console.WriteLine("FAILURES:");
                for (int i = 0; i < _failures.Count; i++) Console.WriteLine("  FAIL " + _failures[i]);
            }
            Console.WriteLine("TOTAL " + (_passed + _failed) + " PASSED " + _passed + " FAILED " + _failed);
            return _failed == 0 ? 0 : 1;
        }

        static bool FootprintSamplesInsideBlock(CityLayout a, LayoutHouse h, ref int streetHits, ref int outsideBlock)
        {
            double rad = h.YawDeg * Math.PI / 180.0;
            float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
            float hx = 0.5f * h.FootprintW * h.Scale, hz = 0.5f * h.FootprintD * h.Scale;
            bool ok = true;
            for (int v = -2; v <= 2; v++)
            {
                for (int u = -2; u <= 2; u++)
                {
                    float lx = (u * 0.5f) * hx, lz = (v * 0.5f) * hz;
                    float wx = h.X + lx * c + lz * s;
                    float wz = h.Z - lx * s + lz * c;
                    int ix = (int)(wx / a.RasterM), iz = (int)(wz / a.RasterM);
                    if (ix < 0 || iz < 0 || ix >= a.RasterW || iz >= a.RasterH) { outsideBlock++; ok = false; continue; }
                    byte k = a.CellKind[iz * a.RasterW + ix];
                    if (k == CityLayout.KindStreet || k == CityLayout.KindSidewalk) { streetHits++; ok = false; }
                    else if (k != CityLayout.KindBlock || a.CellBlock[iz * a.RasterW + ix] != h.BlockIndex) { outsideBlock++; ok = false; }
                }
            }
            return ok;
        }

        static int CheckExactMergeHelper(CityLayout a)
        {
            int w = a.RasterW, h = a.RasterH;
            bool[] mask = new bool[w * h];
            for (int i = 0; i < mask.Length; i++) mask[i] = a.CellKind[i] == CityLayout.KindStreet;
            List<LayoutRect> exact = CityStructureMath.MergeRects(mask, w, h, a.RasterM);
            bool[] cov = new bool[w * h];
            int bad = 0;
            for (int i = 0; i < exact.Count; i++)
            {
                LayoutRect r = exact[i];
                int x0 = (int)Math.Round(r.XMin / a.RasterM), z0 = (int)Math.Round(r.ZMin / a.RasterM);
                int x1 = (int)Math.Round(r.XMax / a.RasterM), z1 = (int)Math.Round(r.ZMax / a.RasterM);
                if (x0 < 0 || z0 < 0 || x1 > w || z1 > h || x1 <= x0 || z1 <= z0) { bad++; continue; }
                for (int z = z0; z < z1; z++)
                    for (int x = x0; x < x1; x++)
                    {
                        int i2 = z * w + x;
                        if (cov[i2]) bad++;
                        cov[i2] = true;
                    }
            }
            for (int i2 = 0; i2 < w * h; i2++) if (cov[i2] != mask[i2]) bad++;
            return bad;
        }

        static bool CheckRectsValid(CityLayout a, List<LayoutRect> rects, out float areaInRasterCells)
        {
            areaInRasterCells = 0f;
            double cellArea = a.RasterM * a.RasterM;
            bool ok = rects.Count > 0;
            for (int i = 0; i < rects.Count; i++)
            {
                LayoutRect r = rects[i];
                if (r.XMin < -1e-3f || r.ZMin < -1e-3f || r.XMax > a.WidthM + 1e-3f || r.ZMax > a.HeightM + 1e-3f) ok = false;
                if (r.XMax - r.XMin < a.RasterM - 1e-3f || r.ZMax - r.ZMin < a.RasterM - 1e-3f) ok = false;
                areaInRasterCells += (float)(r.Width * r.Depth / cellArea);
                for (int j = i + 1; j < rects.Count; j++)
                {
                    LayoutRect q = rects[j];
                    if (r.XMin < q.XMax - 1e-3f && r.XMax > q.XMin + 1e-3f && r.ZMin < q.ZMax - 1e-3f && r.ZMax > q.ZMin + 1e-3f) { ok = false; break; }
                }
            }
            return ok;
        }

        static int CountDistinct(List<LayoutHouse> houses)
        {
            HashSet<string> s = new HashSet<string>();
            for (int i = 0; i < houses.Count; i++) s.Add(houses[i].Key);
            return s.Count;
        }

        // ---- PPM preview: x -> right, z -> down; street dark slate, sidewalk grey, block green/dark, houses = district hue ----
        static void WritePreviewPpm(CityLayout a, string path, int scale)
        {
            int w = a.RasterW * scale, h = a.RasterH * scale;
            byte[] rgb = new byte[w * h * 3];
            byte[][] districtCol = new byte[][]
            {
                new byte[] { 232, 150, 62 }, new byte[] { 84, 182, 214 }, new byte[] { 206, 110, 192 }, new byte[] { 224, 212, 96 },
                new byte[] { 140, 210, 120 }, new byte[] { 240, 120, 110 },
            };
            for (int iz = 0; iz < a.RasterH; iz++)
            {
                for (int ix = 0; ix < a.RasterW; ix++)
                {
                    int ci = iz * a.RasterW + ix;
                    byte r, g, b;
                    if (a.CellKind[ci] == CityLayout.KindStreet) { r = 52; g = 54; b = 62; }
                    else if (a.CellKind[ci] == CityLayout.KindSidewalk) { r = 158; g = 156; b = 148; }
                    else if (a.CellKind[ci] == CityLayout.KindBlock)
                    {
                        int d = a.CellDistrict[ci] < 0 ? 0 : a.CellDistrict[ci];
                        byte[] dc = districtCol[d % districtCol.Length];
                        r = (byte)(28 + dc[0] / 9); g = (byte)(40 + dc[1] / 9); b = (byte)(34 + dc[2] / 9);
                    }
                    else { r = 16; g = 16; b = 18; }
                    for (int sy = 0; sy < scale; sy++)
                    {
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int px = ix * scale + sx, py = iz * scale + sy;
                            int o = (py * w + px) * 3;
                            rgb[o] = r; rgb[o + 1] = g; rgb[o + 2] = b;
                        }
                    }
                }
            }
            // houses as oriented filled footprints
            for (int i = 0; i < a.Houses.Count; i++)
            {
                LayoutHouse hs = a.Houses[i];
                byte[] dc = districtCol[(hs.DistrictIndex < 0 ? 0 : hs.DistrictIndex) % districtCol.Length];
                double rad = hs.YawDeg * Math.PI / 180.0;
                float c = (float)Math.Cos(rad), s = (float)Math.Sin(rad);
                float hx = 0.5f * hs.FootprintW * hs.Scale, hz = 0.5f * hs.FootprintD * hs.Scale;
                float rad2 = (float)Math.Sqrt(hx * hx + hz * hz);
                int px0 = Math.Max(0, (int)((hs.X - rad2) / a.RasterM * scale)), px1 = Math.Min(w - 1, (int)((hs.X + rad2) / a.RasterM * scale));
                int py0 = Math.Max(0, (int)((hs.Z - rad2) / a.RasterM * scale)), py1 = Math.Min(h - 1, (int)((hs.Z + rad2) / a.RasterM * scale));
                for (int py = py0; py <= py1; py++)
                {
                    for (int px = px0; px <= px1; px++)
                    {
                        float wx = (px + 0.5f) / scale * a.RasterM, wz = (py + 0.5f) / scale * a.RasterM;
                        float dx = wx - hs.X, dz = wz - hs.Z;
                        float lx = dx * c - dz * s, lz = dx * s + dz * c;
                        if (Math.Abs(lx) <= hx && Math.Abs(lz) <= hz)
                        {
                            int o = (py * w + px) * 3;
                            rgb[o] = dc[0]; rgb[o + 1] = dc[1]; rgb[o + 2] = dc[2];
                        }
                    }
                }
            }
            // street graph edges as faint line markers (midpoint dots)
            for (int i = 0; i < a.Edges.Count; i++)
            {
                LayoutEdge e = a.Edges[i];
                int px = (int)((e.Ax + e.Bx) * 0.5f / a.RasterM * scale), py = (int)((e.Az + e.Bz) * 0.5f / a.RasterM * scale);
                if (px >= 1 && py >= 1 && px < w - 1 && py < h - 1)
                {
                    int o = (py * w + px) * 3; rgb[o] = 120; rgb[o + 1] = 170; rgb[o + 2] = 255;
                }
            }
            // lamps as white dots
            for (int i = 0; i < a.Lamps.Count; i++)
            {
                int px = (int)(a.Lamps[i].X / a.RasterM * scale), py = (int)(a.Lamps[i].Z / a.RasterM * scale);
                if (px >= 1 && py >= 1 && px < w - 1 && py < h - 1)
                {
                    int o = (py * w + px) * 3; rgb[o] = 255; rgb[o + 1] = 255; rgb[o + 2] = 255;
                }
            }
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                byte[] header = Encoding.ASCII.GetBytes("P6\n" + w + " " + h + "\n255\n");
                fs.Write(header, 0, header.Length);
                fs.Write(rgb, 0, rgb.Length);
            }
        }

        static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Pct(float v) { return (v * 100f).ToString("0.0", CultureInfo.InvariantCulture); }

        static string FindGameRoot()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                DirectoryInfo d = new DirectoryInfo(starts[s]);
                for (int i = 0; i < 10 && d != null; i++, d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "Assets/_Project/Resources/Buildings/houses.json")))
                        return d.FullName.Replace('\\', '/');
                }
            }
            return null;
        }
    }
}
