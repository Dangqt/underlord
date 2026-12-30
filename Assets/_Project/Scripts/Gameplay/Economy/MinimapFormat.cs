using System;
using System.Collections.Generic;
using Underlord.Core;

namespace Underlord.UI
{
    /// <summary>
    /// Pure view-model piece of the always-on HUD minimap (HUD_Minimap, Scripts/UI/MinimapHudUI.cs):
    /// one rectangle of the local street/building plan, world XZ metres. Kinds: "grass" (base ground),
    /// "lot" (parking courts / open scheme lots), "road" (streets, optional short Label e.g. "MAIN ST"),
    /// "sidewalk" (pavements, motel walkways), "alley" (paved service alleys), "kiosk" (small scheme
    /// shacks), "building" (the big footprints: bar, store, motel, houses).
    /// </summary>
    public sealed class MinimapBlock
    {
        public string Kind = MinimapFormat.KindLot;
        /// <summary>Optional short road label ("MAIN ST", "LANE A", "LANE B"); "" for non-road blocks.</summary>
        public string Label = "";
        public float X0, Z0, X1, Z1;

        public float Width { get { return X1 - X0; } }
        public float Depth { get { return Z1 - Z0; } }

        public MinimapBlock() { }

        public MinimapBlock(string kind, float x0, float z0, float x1, float z1, string label = "")
        {
            Kind = kind ?? MinimapFormat.KindLot;
            Label = label ?? "";
            X0 = Math.Min(x0, x1);
            Z0 = Math.Min(z0, z1);
            X1 = Math.Max(x0, x1);
            Z1 = Math.Max(z0, z1);
        }
    }

    /// <summary>
    /// One marked place on the minimap: a business site / landmark (world XZ metres = the Site_&lt;id&gt;
    /// position from SceneWiringBuilder.BuildSites, or the anchor it sits on). IsStore is true for the
    /// purchasable / runnable storefront businesses (every site except the player's own Motel HQ).
    /// IconId is one of the existing ui_icon_&lt;id&gt; art ids (IconSprites.Get). Category colour-codes
    /// the marker ring / icon and the legend chip: "bar" | "food" | "retail" | "motel".
    /// </summary>
    public sealed class MinimapLandmark
    {
        public string Id = "";
        public string Label = "";
        public string FullName = "";
        public string Kind = "";
        public string IconId = "";
        /// <summary>Marker / legend colour category: MinimapFormat.CatBar / CatFood / CatRetail / CatMotel.</summary>
        public string Category = "";
        public float WorldX, WorldZ;
        public bool IsStore;

        public MinimapLandmark() { }

        public MinimapLandmark(string id, string label, string fullName, string kind, string iconId, float worldX, float worldZ, bool isStore, string category = null)
        {
            Id = id ?? "";
            Label = label ?? "";
            FullName = fullName ?? "";
            Kind = kind ?? "";
            IconId = iconId ?? "";
            Category = string.IsNullOrEmpty(category) ? MinimapFormat.CategoryFor(Kind) : category;
            WorldX = worldX;
            WorldZ = worldZ;
            IsStore = isStore;
        }
    }

    /// <summary>
    /// One city's minimap: world bounds (metres), the block plan (ground / lots first, then roads,
    /// sidewalks, alleys, kiosks, buildings so the plan paints bottom-up) and the marked places.
    /// </summary>
    public sealed class MinimapLayout
    {
        public string CityId = "";
        public string CityLabel = "";
        public float WorldMinX, WorldMaxX, WorldMinZ, WorldMaxZ;
        public readonly List<MinimapBlock> Blocks = new List<MinimapBlock>();
        public readonly List<MinimapLandmark> Landmarks = new List<MinimapLandmark>();

        public int StoreCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Landmarks.Count; i++) if (Landmarks[i] != null && Landmarks[i].IsStore) n++;
                return n;
            }
        }

        public MinimapLandmark Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Landmarks.Count; i++)
            {
                MinimapLandmark l = Landmarks[i];
                if (l != null && l.Id == id) return l;
            }
            return null;
        }

        /// <summary>
        /// World XZ (metres) -> map-local px, origin at the map rect's TOP-LEFT, X right, Y down.
        /// North-up: +X goes right, +Z goes down (world Z max is the bottom edge). The world rectangle
        /// (WorldMinX..WorldMaxX, WorldMinZ..WorldMaxZ) is scaled uniformly to fit inside the map minus
        /// <paramref name="padPx"/> on every side and centred; out-of-bounds input is clamped to the pad box.
        /// </summary>
        public MinimapPoint Project(float worldX, float worldZ, float mapW, float mapH, float padPx)
        {
            float pad = Math.Max(0f, padPx);
            float innerW = mapW - 2f * pad; if (innerW < 0f) innerW = 0f;
            float innerH = mapH - 2f * pad; if (innerH < 0f) innerH = 0f;
            float worldW = WorldMaxX - WorldMinX; if (worldW <= 0.0001f) worldW = 1f;
            float worldH = WorldMaxZ - WorldMinZ; if (worldH <= 0.0001f) worldH = 1f;
            float scale = Math.Min(innerW / worldW, innerH / worldH);
            float usedW = worldW * scale;
            float usedH = worldH * scale;
            float ox = pad + (innerW - usedW) * 0.5f;
            float oy = pad + (innerH - usedH) * 0.5f;
            float u = (worldX - WorldMinX) / worldW;
            float v = (worldZ - WorldMinZ) / worldH;   // +Z = south = down on the map
            if (u < 0f) u = 0f; else if (u > 1f) u = 1f;
            if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
            return new MinimapPoint { X = ox + u * usedW, Y = oy + v * usedH };
        }

        /// <summary>Projected rectangle of a block: (X0,Y0) top-left, (X1,Y1) bottom-right in map px, origin top-left.</summary>
        public void ProjectBlock(MinimapBlock block, float mapW, float mapH, float padPx, out float x0, out float y0, out float x1, out float y1)
        {
            if (block == null) { x0 = y0 = x1 = y1 = 0f; return; }
            MinimapPoint a = Project(block.X0, block.Z0, mapW, mapH, padPx);
            MinimapPoint b = Project(block.X1, block.Z1, mapW, mapH, padPx);
            x0 = Math.Min(a.X, b.X); x1 = Math.Max(a.X, b.X);
            y0 = Math.Min(a.Y, b.Y); y1 = Math.Max(a.Y, b.Y);
        }

        /// <summary>Clamps a map-local point to the pad box [pad, mapW-pad] x [pad, mapH-pad].</summary>
        public static MinimapPoint ClampPoint(MinimapPoint p, float mapW, float mapH, float padPx)
        {
            float pad = Math.Max(0f, padPx);
            float maxX = mapW - pad; if (maxX < pad) maxX = pad;
            float maxY = mapH - pad; if (maxY < pad) maxY = pad;
            float x = p.X < pad ? pad : (p.X > maxX ? maxX : p.X);
            float y = p.Y < pad ? pad : (p.Y > maxY ? maxY : p.Y);
            return new MinimapPoint { X = x, Y = y };
        }
    }

    /// <summary>Map-local position in px: origin top-left of the map rect, X right, Y down.</summary>
    public struct MinimapPoint
    {
        public float X;
        public float Y;

        public MinimapPoint(float x, float y) { X = x; Y = y; }
    }

    /// <summary>Map-local rectangle in px (origin top-left, X right, Y down) — road centre-line dashes and similar.</summary>
    public struct MinimapRect
    {
        public float X, Y, W, H;

        public MinimapRect(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
    }

    /// <summary>One legend chip: icon id + short label, placed on a legend row at panel x / width (px).</summary>
    public sealed class MinimapLegendChip
    {
        public string Id = "";
        public string Label = "";
        public string IconId = "";
        public bool IsStore;
        /// <summary>Colour category of the landmark (minimap marker ring / icon and legend icon share CategoryColor).</summary>
        public string Category = "";
        public string ColorHex = "";
        public int Row;
        public float X;
        public float Width;
    }

    /// <summary>One hero-landmark label (Motel HQ / bars): short name placed on the map where room allows.</summary>
    public sealed class MinimapHeroLabel
    {
        public string Id = "";
        public string Text = "";
        /// <summary>Centre of the label plate on the map (px, origin top-left, Y down).</summary>
        public float X, Y;
        public float W, H;
        /// <summary>Plate / text alpha from MinimapFormat.LandmarkLabelAlpha (HeroLabelMinAlpha..1).</summary>
        public float Alpha;
    }

    /// <summary>Legend strip plan under the map (see MinimapFormat.LegendChips).</summary>
    public sealed class MinimapLegendPlan
    {
        public readonly List<MinimapLegendChip> Chips = new List<MinimapLegendChip>();
        /// <summary>Places that did not fit (drawn as "+N" at the right end of OverflowRow); 0 = all shown.</summary>
        public int Overflow;
        /// <summary>Row the "+N" text belongs to (last used row; 0 when nothing is shown).</summary>
        public int OverflowRow;
        public int RowsUsed;
        public float OverflowX;
        public string OverflowText { get { return Overflow > 0 ? "+" + Overflow.ToString() : ""; } }
    }

    /// <summary>
    /// The two playable street layouts (City_Ashford = Ashford, City_B = Red Mesa). Built in code from the
    /// real greybox constants (Editor/AshfordGreyboxBuilder.cs, Editor/CityBGreyboxBuilder.cs,
    /// Editor/GrowRoomBuilder.cs, Editor/HouseDistrictBuilder.cs), the real business-site positions
    /// (Editor/SceneWiringBuilder.cs BuildSites) and the real display names (Data/Core/Businesses + world labels).
    /// Layouts are shared read-only instances — never mutate them.
    /// </summary>
    public static class Minimaps
    {
        public const string CityAshford = "ashford";
        public const string CityRedMesa = "city_b";

        public const string SceneAshford = "City_Ashford";
        public const string SceneRedMesa = "City_B";

        private static MinimapLayout _ashford;
        private static MinimapLayout _cityB;
        private static MinimapLayout _grandAshford;

        /// <summary>Legacy whole-map Ashford layout (pre-rework authored block: 120 x 60 m, Main Street z 24..36,
        /// 9 marked places). The HUD now resolves City_Ashford to <see cref="GrandAshford"/> (v5 compact town,
        /// player-centred view); this legacy layout is kept for tests/legacy whole-map callers.</summary>
        public static MinimapLayout Ashford
        {
            get
            {
                if (_ashford == null) _ashford = BuildAshford();
                return _ashford;
            }
        }

        /// <summary>Red Mesa / Blue Lantern city layout (City_B, Core city id city_b): 9 marked places.</summary>
        public static MinimapLayout CityB
        {
            get
            {
                if (_cityB == null) _cityB = BuildCityB();
                return _cityB;
            }
        }

        /// <summary>
        /// Ashford's expanded Grand Town layout v5 (GrandTownPlan.Build("ashford", 1234), compact layout v5
        /// docs/team/ashford-compact-v5-lod-nav.md §A): 640 x 460 m world with the plan's 30 streets (regular
        /// level-1 grid: Main St, Main St West, South Street, North Street, Founders Avenue, Center Street,
        /// East Avenue, Commerce Row, Downtown Avenue + outer districts; narrower 6.0..7.5 m asphalt, 1.5 m
        /// sidewalks) / water bay / places / 7 scheme lots / plan filler buildings, the same 9 Ashford landmarks
        /// first (legend order unchanged; coordinates relocated into the v5 rework footprints: row_a -25,+3.0;
        /// carwash -7,+3.0; kiosks -7,+3.0; motel+grow -23,-3.0; shroom -4.4,+34.3), then the 7 scheme lots
        /// and the 6 non-water places. Used by the player-centred HUD view (MinimapFormat.ResolveView); the
        /// legacy whole-map Minimaps.Ashford stays untouched.
        /// </summary>
        public static MinimapLayout GrandAshford
        {
            get
            {
                if (_grandAshford == null) _grandAshford = BuildGrandAshford();
                return _grandAshford;
            }
        }

        /// <summary>
        /// Layout for a Core city id: "ashford" -> Ashford, "city_b" -> Red Mesa. Unknown / empty ids fall
        /// back to Ashford (see Resolve for the scene-aware lookup used by the HUD).
        /// </summary>
        public static MinimapLayout LayoutFor(string cityId)
        {
            string id = Normalize(cityId);
            if (id == CityRedMesa) return CityB;
            return Ashford;
        }

        /// <summary>Layout for a Unity scene name: "City_Ashford" -> Ashford, "City_B" -> CityB, anything else -> null (hide).</summary>
        public static MinimapLayout LayoutForScene(string sceneName)
        {
            string s = (sceneName ?? "").Trim();
            if (s == SceneAshford) return Ashford;
            if (s == SceneRedMesa) return CityB;
            return null;
        }

        private static string Normalize(string cityId)
        {
            string s = (cityId ?? "").Trim().ToLowerInvariant();
            if (s == "cityb" || s == "red_mesa" || s == "redmesa") return CityRedMesa;
            if (s == "ashford") return CityAshford;
            return s;
        }

        // ------------------------------------------------------------------ Ashford (City_Ashford)

        private static MinimapLayout BuildAshford()
        {
            MinimapLayout l = new MinimapLayout
            {
                CityId = CityAshford,
                CityLabel = "Ashford",
                WorldMinX = 0f, WorldMaxX = 120f, WorldMinZ = 0f, WorldMaxZ = 60f
            };

            // ---- ground, lots / open ground (painted first) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindGrass, 0f, 0f, 120f, 60f));            // whole block ground
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 4f, 38f, 44f, 47.4f));            // Motel parking court (Asphalt)

            // ---- roads (with short labels) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 0f, 24f, 120f, 36f, "MAIN ST"));            // Main Street
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 44.4f, 48.5f, 105.4f, 51.5f, "LANE A"));   // Residential_Lane (Lane A)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 90.4f, 13.2f, 119.4f, 16.2f, "LANE B"));   // Residential_Lane_East (Lane B)

            // ---- sidewalks / paved walkways ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 22f, 120f, 24f));        // Sidewalk_South
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 36f, 120f, 38f));        // Sidewalk_North
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 4f, 47.4f, 44f, 50f));       // Motel covered walkway
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindAlley, 30f, 6f, 34f, 22f));            // Alley still (x 30..34)

            // ---- kiosks (small scheme shacks) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindKiosk, 58f, 15.5f, 62f, 22f));         // Pack & Card Shop kiosk (gap x 58..62)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindKiosk, 92f, 18.6f, 95f, 21.6f));       // Vape kiosk (open strip x 92..95)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindKiosk, 96f, 18f, 99f, 21.6f));         // Chop shop (strip x 96..99)

            // ---- buildings ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 6f, 2f, 30f, 22f));          // The Rusty Spur
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 34f, 4f, 58f, 22f));         // Hardware store
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 62f, 8f, 90f, 22f));         // Car wash facade
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 4f, 50f, 44f, 56f));         // Motel (8 rooms)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 44.55f, 52.85f, 48.05f, 57.75f)); // Back-room grow (GrowRoomBuilder outer shell)
            // House district rows (HouseDistrictBuilder): Lane A south-west / south-east / north, Lane B south-west / south-east
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 44.4f, 44.6f, 64.4f, 48.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 75.6f, 44.6f, 105.4f, 48.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 52.6f, 51.5f, 105.4f, 55.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 90.4f, 9.6f, 100.4f, 13.2f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 108.6f, 9.6f, 119.4f, 13.2f));

            // ---- landmarks (SceneWiringBuilder.BuildSites Ashford order, real display names + icons) ----
            AddAshfordLandmarks(l);
            return l;
        }

        private static void AddAshfordLandmarks(MinimapLayout l)
        {
            l.Landmarks.Add(new MinimapLandmark("ashford_motel_hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 41.6f, 52.0f, false, MinimapFormat.CatMotel));
            l.Landmarks.Add(new MinimapLandmark("ashford_spur", "Rusty Spur", "The Rusty Spur", "bar", "bourbon", 21.0f, 16.3f, true, MinimapFormat.CatBar));
            l.Landmarks.Add(new MinimapLandmark("ashford_diner", "Diner", "Diner", "diner", "donuts", 60.0f, 30.0f, true, MinimapFormat.CatFood));
            l.Landmarks.Add(new MinimapLandmark("ashford_hardware", "Hardware", "Corner Store", "store", "crate", 46.0f, 10.55f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_carwash", "Car Wash", "Car Wash", "carwash", "gasoline", 76.0f, 23.4f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_grow", "Grow Op", "Back-Room Grow", "grow", "grow_tent", 46.3f, 55.3f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_pack_shop", "Pack Shop", "Pack & Card Shop", "shop", "packs", 60.0f, 17.6f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "shop", "pods", 93.2f, 19.2f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_chop_shop", "Chop Shop", "Chop Shop", "garage", "parts", 97.0f, 19.0f, true, MinimapFormat.CatRetail));
        }

        /// <summary>
        /// The same 9 Ashford landmarks (identical order, ids, labels, kinds, icons and categories as the legacy
        /// AddAshfordLandmarks) at their v5 compact-layout positions (docs/team/ashford-compact-v5-lod-nav.md §A):
        /// motel_hq (18.6,49.0), spur (-4.0,19.3), diner (35.0,24.46), hardware (21.0,13.55), carwash (69.0,26.4),
        /// grow (23.3,52.3), pack_shop (35.0,20.6), vape_kiosk (86.2,22.2), chop_shop (90.0,22.0).
        /// </summary>
        private static void AddGrandAshfordLandmarks(MinimapLayout l)
        {
            l.Landmarks.Add(new MinimapLandmark("ashford_motel_hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 18.6f, 49.0f, false, MinimapFormat.CatMotel));
            l.Landmarks.Add(new MinimapLandmark("ashford_spur", "Rusty Spur", "The Rusty Spur", "bar", "bourbon", -4.0f, 19.3f, true, MinimapFormat.CatBar));
            l.Landmarks.Add(new MinimapLandmark("ashford_diner", "Diner", "Diner", "diner", "donuts", 35.0f, 24.46f, true, MinimapFormat.CatFood));
            l.Landmarks.Add(new MinimapLandmark("ashford_hardware", "Hardware", "Corner Store", "store", "crate", 21.0f, 13.55f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_carwash", "Car Wash", "Car Wash", "carwash", "gasoline", 69.0f, 26.4f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_grow", "Grow Op", "Back-Room Grow", "grow", "grow_tent", 23.3f, 52.3f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_pack_shop", "Pack Shop", "Pack & Card Shop", "shop", "packs", 35.0f, 20.6f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "shop", "pods", 86.2f, 22.2f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("ashford_chop_shop", "Chop Shop", "Chop Shop", "garage", "parts", 90.0f, 22.0f, true, MinimapFormat.CatRetail));
        }

        // ------------------------------------------------------------------ Ashford Grand Town (GrandTownPlan)

        private static MinimapLayout BuildGrandAshford()
        {
            GrandTownLayout g = GrandTownPlan.Build(CityAshford, 1234);
            MinimapLayout l = new MinimapLayout
            {
                CityId = CityAshford,
                CityLabel = "Ashford",
                WorldMinX = g.worldBounds.minX,
                WorldMaxX = g.worldBounds.maxX,
                WorldMinZ = g.worldBounds.minZ,
                WorldMaxZ = g.worldBounds.maxZ
            };

            // ---- ground: whole world bounds first ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindGrass, l.WorldMinX, l.WorldMinZ, l.WorldMaxX, l.WorldMaxZ));

            // ---- places: water bay first (KindWater), then plaza / park / pier ----
            for (int i = 0; i < g.places.Count; i++)
            {
                TownPlaceSpec p = g.places[i];
                if (p == null || p.kind != PlaceKind.Water) continue;
                AddPlaceBlock(l, p, MinimapFormat.KindWater);
            }
            for (int i = 0; i < g.places.Count; i++)
            {
                TownPlaceSpec p = g.places[i];
                if (p == null || p.kind == PlaceKind.Water) continue;
                string kind = p.kind == PlaceKind.Plaza ? MinimapFormat.KindSidewalk
                    : (p.kind == PlaceKind.Park ? MinimapFormat.KindGrass : MinimapFormat.KindLot);
                AddPlaceBlock(l, p, kind);
            }

            // ---- streets: every StreetSpec -> KindRoad, alley kind -> KindAlley, short uppercase label ----
            for (int i = 0; i < g.streets.Count; i++)
            {
                StreetSpec s = g.streets[i];
                if (s == null) continue;
                bool alley = s.kind == StreetKind.Alley;
                string kind = alley ? MinimapFormat.KindAlley : MinimapFormat.KindRoad;
                MinimapFormat.AddBlock(l, kind, s.rect.minX, s.rect.minZ, s.rect.maxX, s.rect.maxZ, alley ? "" : MinimapFormat.ShortRoadLabel(s.name));
            }

            // ---- sidewalk strips 1.5 m each side of every street (compact layout v5; two strips per street) ----
            for (int i = 0; i < g.streets.Count; i++)
            {
                StreetSpec s = g.streets[i];
                if (s == null) continue;
                TownRect r = s.rect;
                if (s.eastWest)
                {
                    MinimapFormat.AddBlock(l, MinimapFormat.KindSidewalk, r.minX, r.minZ - 1.5f, r.maxX, r.minZ, "");
                    MinimapFormat.AddBlock(l, MinimapFormat.KindSidewalk, r.minX, r.maxZ, r.maxX, r.maxZ + 1.5f, "");
                }
                else
                {
                    MinimapFormat.AddBlock(l, MinimapFormat.KindSidewalk, r.minX - 1.5f, r.minZ, r.minX, r.maxZ, "");
                    MinimapFormat.AddBlock(l, MinimapFormat.KindSidewalk, r.maxX, r.minZ, r.maxX + 1.5f, r.maxZ, "");
                }
            }

            // ---- pocket lots (GrandTownLayout.pocketLots): parking courts -> KindLot, pocket parks -> KindGrass.
            //      Skipped when null or under 4 m on a side; drawn after the sidewalk strips and before the scheme
            //      lots / rework blocks / buildings so buildings still paint last ----
            for (int i = 0; i < g.pocketLots.Count; i++)
            {
                TownPocketSpec pk = g.pocketLots[i];
                if (pk == null) continue;
                TownRect pr = pk.rect;
                if (pr.maxX - pr.minX < 4f || pr.maxZ - pr.minZ < 4f) continue;
                string pkKind = pk.kind == "park" ? MinimapFormat.KindGrass : MinimapFormat.KindLot;
                MinimapFormat.AddBlock(l, pkKind, pr.minX, pr.minZ, pr.maxX, pr.maxZ, "");
            }

            // ---- 7 scheme lots -> kiosks ----
            for (int i = 0; i < g.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = g.schemeLots[i];
                if (lot == null) continue;
                MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, lot.rect.minX, lot.rect.minZ, lot.rect.maxX, lot.rect.maxZ, "");
            }

            // ---- relocated authored base-town landmarks (BaseTownRework): real building footprints on the map
            //      (added before the plan buildings so buildings still paint last, on top of courts/walks) ----
            AddReworkBlocks(l);

            // ---- buildings -> KindBuilding ----
            for (int i = 0; i < g.buildings.Count; i++)
            {
                TownBuildingLot b = g.buildings[i];
                if (b == null) continue;
                MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, b.rect.minX, b.rect.minZ, b.rect.maxX, b.rect.maxZ, "");
            }

            // ---- landmarks: the 9 relocated Ashford landmarks first (legend order unchanged), then the 7 scheme lots, then the 6 non-water places ----
            AddGrandAshfordLandmarks(l);
            for (int i = 0; i < g.schemeLots.Count; i++)
            {
                SchemeLotSpec lot = g.schemeLots[i];
                if (lot == null) continue;
                string label = SchemeLotLabel(lot.kind);
                l.Landmarks.Add(new MinimapLandmark(lot.id, label, label, "shop", SchemeLotIcon(lot.kind),
                    lot.rect.CenterX, lot.rect.CenterZ, true, MinimapFormat.CatRetail));
            }
            for (int i = 0; i < g.places.Count; i++)
            {
                TownPlaceSpec p = g.places[i];
                if (p == null || p.kind == PlaceKind.Water) continue;
                string label = PlaceLabel(p.id, p.name);
                l.Landmarks.Add(new MinimapLandmark(p.id, label, string.IsNullOrEmpty(p.name) ? label : p.name, "store", "crate",
                    p.rect.CenterX, p.rect.CenterZ, false, MinimapFormat.CatRetail));
            }
            return l;
        }

        /// <summary>
        /// Footprints of the authored buildings that BaseTownRework relocates into the five reserved rework
        /// sites (translation-only: new = old + (dx, dz)). Kept in sync with BaseTownRework's v5 cluster deltas
        /// (docs/team/ashford-compact-v5-lod-nav.md §A).
        /// </summary>
        private static void AddReworkBlocks(MinimapLayout l)
        {
            // v5 footprints (docs/team/ashford-compact-v5-lod-nav.md §A). Non-building parts first (alley, motel
            // court, walkway, kiosk shells) so every KindBuilding block is painted last, after all courts / walks /
            // kiosks of the reworked core.
            // alley still (row_a -25, +3.0): 5..9 x 9.0..25.0
            MinimapFormat.AddBlock(l, MinimapFormat.KindAlley, 5f, 9.0f, 9f, 25.0f, "");
            // motel + grow room (-23, -3.0): court -19..21 x 35.0..44.4, walkway -19..21 x 44.4..47.0
            MinimapFormat.AddBlock(l, MinimapFormat.KindLot, -19f, 35.0f, 21f, 44.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindSidewalk, -19f, 44.4f, 21f, 47.0f, "");
            // kiosks: diner gap / PackShop 33..37 x 18.2..24.2; strip (-7, +3.0) vape 84.2..88.2 (z 18.4..24.4),
            // chop 88.4..92.8, kitchen 93.2..97.8, press 98.2..103, warehouse 103.4..108 (z 18.0..24.4);
            // shroom 28..33.2 x 84.5..89.7
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 33f, 18.2f, 37f, 24.2f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 84.2f, 18.4f, 88.2f, 24.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 88.4f, 18.0f, 92.8f, 24.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 93.2f, 18.0f, 97.8f, 24.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 98.2f, 18.0f, 103f, 24.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 103.4f, 18.0f, 108f, 24.4f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindKiosk, 28f, 84.5f, 33.2f, 89.7f, "");
            // buildings: Rusty Spur -19..5 x 5.0..25.0, Hardware 9..33 x 9.0..25.0 (row_a -25, +3.0), Motel rooms
            // -19..21 x 47.0..53.0, Grow room 21.7..24.9 x 50.0..54.6 (motel -23, -3.0), Car Wash 55..83 x 11.0..25.0 (-7, +3.0)
            MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, -19f, 5.0f, 5f, 25.0f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, 9f, 9.0f, 33f, 25.0f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, -19f, 47.0f, 21f, 53.0f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, 21.7f, 50.0f, 24.9f, 54.6f, "");
            MinimapFormat.AddBlock(l, MinimapFormat.KindBuilding, 55f, 11.0f, 83f, 25.0f, "");
        }

        private static void AddPlaceBlock(MinimapLayout l, TownPlaceSpec p, string kind)
        {
            TownRect r = p.rect;
            MinimapFormat.AddBlock(l, kind, r.minX, r.minZ, r.maxX, r.maxZ, "");
        }

        private static string SchemeLotLabel(SchemeLotKind kind)
        {
            switch (kind)
            {
                case SchemeLotKind.Pack: return "Pack Shop";
                case SchemeLotKind.Vapes: return "Vapes";
                case SchemeLotKind.ChopShop: return "Chop Shop";
                case SchemeLotKind.ShroomCellar: return "Shroom Cellar";
                case SchemeLotKind.KitchenElixir: return "Elixir Lab";
                case SchemeLotKind.BrickPress: return "Brick Press";
                case SchemeLotKind.Front: return "Front";
                default: return "Scheme Lot";
            }
        }

        private static string SchemeLotIcon(SchemeLotKind kind)
        {
            switch (kind)
            {
                case SchemeLotKind.Pack: return "packs";
                case SchemeLotKind.Vapes: return "pods";
                case SchemeLotKind.ChopShop: return "parts";
                case SchemeLotKind.ShroomCellar: return "caps";
                case SchemeLotKind.KitchenElixir: return "elixir";
                case SchemeLotKind.BrickPress: return "blocks";
                case SchemeLotKind.Front: return "envelopes";
                default: return "crate";
            }
        }

        private static string PlaceLabel(string id, string name)
        {
            switch (id)
            {
                case "plaza_founders": return "Founders Sq";
                case "plaza_neon": return "Neon Plaza";
                case "plaza_boardwalk": return "Boardwalk";
                case "plaza_skyline": return "Skyline Plaza";
                case "park_hillside": return "Hillside Park";
                case "pier_main": return "Main Pier";
                default: return MinimapFormat.ClipLabel(name);
            }
        }

        // ------------------------------------------------------------------ Red Mesa (City_B)

        private static MinimapLayout BuildCityB()
        {
            MinimapLayout l = new MinimapLayout
            {
                CityId = CityRedMesa,
                CityLabel = "Red Mesa",
                WorldMinX = 0f, WorldMaxX = 120f, WorldMinZ = 0f, WorldMaxZ = 60f
            };

            // ---- ground, lots / open ground (painted first) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindGrass, 0f, 0f, 120f, 60f));              // whole block ground
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 70f, 38f, 110f, 47.4f));           // Motel parking court
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 62f, 2f, 66f, 22f));               // Scheme gap between Hardware and the bar
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 90f, 18.2f, 98.6f, 21.35f));       // SE lot east of the bar (Club + Vape Kiosk)

            // ---- roads (with short labels) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 0f, 24f, 120f, 36f, "MAIN ST"));  // Main Street

            // ---- sidewalks / paved walkways ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 22f, 120f, 24f));         // Sidewalk_South
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 36f, 120f, 38f));         // Sidewalk_North
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 70f, 47.4f, 110f, 50f));      // Motel covered walkway (x 70..110)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindAlley, 34f, 6f, 38f, 22f));             // Alley still (x 34..38)

            // ---- buildings ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 6f, 8f, 34f, 22f));           // Storefront facade (non-enterable)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 38f, 4f, 62f, 22f));          // Hardware store
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 66f, 2f, 90f, 22f));          // The Blue Lantern bar
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 70f, 50f, 110f, 56f));        // Motel (8 rooms, Room 1 = player)

            // ---- landmarks (SceneWiringBuilder.BuildSites City_B order, real display names + icons) ----
            l.Landmarks.Add(new MinimapLandmark("cityb_hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 72.5f, 52.0f, false, MinimapFormat.CatMotel));
            l.Landmarks.Add(new MinimapLandmark("cityb_bar", "Blue Lantern", "The Blue Lantern", "bar", "bourbon", 80.0f, 16.0f, true, MinimapFormat.CatBar));
            l.Landmarks.Add(new MinimapLandmark("cityb_store", "Hardware", "Corner Store", "store", "crate", 50.0f, 12.1f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("cityb_motel", "Motel", "Motel", "motel", "room_stash", 90.0f, 48.8f, true, MinimapFormat.CatMotel));
            l.Landmarks.Add(new MinimapLandmark("redmesa_card_room", "Card Room", "Back-Room Card Room", "cards", "chips", 63.5f, 19.0f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("redmesa_club", "Club", "VIP Lounge", "club", "elixir", 97.4f, 19.2f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("redmesa_protection", "Protection", "Protection Racket", "racket", "envelopes", 63.5f, 10.6f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("redmesa_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "shop", "pods", 93.6f, 19.2f, true, MinimapFormat.CatRetail));
            l.Landmarks.Add(new MinimapLandmark("redmesa_chop_shop", "Chop Shop", "Chop Shop", "garage", "parts", 63.5f, 14.6f, true, MinimapFormat.CatRetail));
            return l;
        }
    }

    /// <summary>
    /// Pure BCL helpers for the HUD minimap (namespace Underlord.UI, UL.Gameplay assembly; engine-free,
    /// no Core types): readable town palette, category colours, projection, heading rotation, marker
    /// placement with de-overlap, road centre-line dashes + label fit, legend rows and the text helpers
    /// (city label, count line, "+N"). Painted by Scripts/UI/MinimapHudUI.cs.
    ///
    /// Palette (bigger readable minimap; dark map body #0F0D0C):
    ///   grass    #2A2E22  dark olive ground (whole-block base fill, first block)
    ///   lot      #3A332B  asphalt courts / open scheme lots
    ///   alley    #3F3B34  paved service alleys
    ///   sidewalk #4A423A  pavements / motel walkways
    ///   road     #6A625A  warm light grey street fill + cream dashed centre line (#F5F1E6 alpha 0.32)
    ///   kiosk    #A98457  small scheme shacks (2 px #4A3828 edge behind)
    ///   building #8A6F52  warm brick/wood footprints (2 px #44342A edge behind)
    ///   road labels "MAIN ST" / "LANE A" / "LANE B" in ink #1B1713 9 Bold along the road when they fit
    ///   markers  bar #FFD27A amber · food #FF9E6B coral · retail #F5F1E6 cream · motel #8FC8F5 sky
    ///   player   amber dot #FFD27A with soft amber glow, dark halo, heading tick + cached triangle arrow
    ///   tiers    hero (Motel HQ, bars) halo 36 px a0.46 + diamond pip #FFF3D0 / #14110F + hero label;
    ///            store (business sites) halo 32 px a0.30; generic no halo (ring 0.72 vs 0.95)
    /// </summary>
    public static class MinimapFormat
    {
        // ------------------------------------------------------------------ map geometry / layout constants (1920x1080 ref)

        /// <summary>Uniform padding (px) inside the map body used for blocks, markers and the player dot.
        /// 14 px = half of the 26 px marker chip + 1, so every dot stays inside the map body. With the HUD's
        /// 352 x 190 map and pad 14 the 324 x 162 inner box is exactly 2:1 (120 x 60 m at 2.70 px/m).</summary>
        public const float MapPad = 14f;
        public const float MarkerSize = 26f;
        public const float MarkerBackSize = 20f;
        public const float MarkerIconSize = 15f;
        public const int MarkerGlyphFontSize = 12;
        /// <summary>Minimum centre-to-centre distance (px) between two marker chips (PlaceMarkers nudges colliding ones).</summary>
        public const float MarkerMinSeparation = 27f;
        /// <summary>Player marker clamp pad (px): the 13 px heading tick stays inside the MapPad box.</summary>
        public const float PlayerPad = 13f;

        /// <summary>2 px darker edge drawn behind every building / kiosk footprint (reads as a roof outline).</summary>
        public const float BlockOutlineWidth = 2f;

        // block kinds
        public const string KindGrass = "grass";
        public const string KindLot = "lot";
        public const string KindRoad = "road";
        public const string KindSidewalk = "sidewalk";
        public const string KindAlley = "alley";
        public const string KindKiosk = "kiosk";
        public const string KindBuilding = "building";
        public const string KindWater = "water";

        // readable town palette (hex strings so the pure layer stays engine-free)
        public const string ColorGrass = "#2A2E22";
        public const string ColorLot = "#3A332B";
        public const string ColorAlley = "#3F3B34";
        public const string ColorSidewalk = "#4A423A";
        public const string ColorRoad = "#6A625A";
        public const string ColorRoadDash = "#F5F1E6";
        public const string ColorRoadLabel = "#1B1713";
        public const string ColorKiosk = "#A98457";
        public const string ColorKioskEdge = "#4A3828";
        public const string ColorBuilding = "#8A6F52";
        public const string ColorBuildingEdge = "#44342A";
        public const string ColorWater = "#1E3A4F";

        // marker / legend categories
        public const string CatBar = "bar";
        public const string CatFood = "food";
        public const string CatRetail = "retail";
        public const string CatMotel = "motel";
        public const string ColorCatBar = "#FFD27A";     // amber (Rusty Spur / Blue Lantern)
        public const string ColorCatFood = "#FF9E6B";    // coral (Diner)
        public const string ColorCatRetail = "#F5F1E6";  // cream (shops, garage, grow, ...)
        public const string ColorCatMotel = "#8FC8F5";   // sky (Motel HQ / Motel)
        public const string ColorOther = "#BEC8D8";      // unknown category fallback

        // shared chrome tokens
        public const string ColorStore = ColorCatBar;    // legacy alias: store markers used amber
        public const string ColorPlayer = "#FFD27A";
        public const string ColorPlayerHalo = "#14110F";
        public const string ColorCompass = "#BEC8D8";
        public const string ColorChipBack = "#1C1815";   // marker chip body
        public const string ColorMapBack = "#0F0D0C";    // map body
        public const string ColorPanel = "#14110F";      // panel fill
        public const string ColorOutline = "#3A322C";    // panel outline

        /// <summary>Alpha applied to a block kind's colour: every block fill is opaque now so the town reads at a glance.</summary>
        public static float BlockAlpha(string kind)
        {
            return 1f;
        }

        public static string BlockColor(string kind)
        {
            switch (kind)
            {
                case KindGrass: return ColorGrass;
                case KindLot: return ColorLot;
                case KindAlley: return ColorAlley;
                case KindSidewalk: return ColorSidewalk;
                case KindRoad: return ColorRoad;
                case KindKiosk: return ColorKiosk;
                case KindBuilding: return ColorBuilding;
                case KindWater: return ColorWater;
                default: return ColorLot;
            }
        }

        /// <summary>Darker edge colour drawn behind a building / kiosk footprint ("" = no outline for this kind).</summary>
        public static string BlockOutline(string kind)
        {
            if (kind == KindBuilding) return ColorBuildingEdge;
            if (kind == KindKiosk) return ColorKioskEdge;
            return "";
        }

        /// <summary>Colour category for a landmark kind: bar -> bar; diner -> food; motel / motel_hq -> motel; everything else retail.</summary>
        public static string CategoryFor(string kind)
        {
            switch (kind)
            {
                case "bar": return CatBar;
                case "diner": return CatFood;
                case "motel":
                case "motel_hq": return CatMotel;
                default: return CatRetail;
            }
        }

        /// <summary>Marker ring / icon / legend icon colour for a category (unknown -> muted #BEC8D8).</summary>
        public static string CategoryColor(string category)
        {
            switch (category)
            {
                case CatBar: return ColorCatBar;
                case CatFood: return ColorCatFood;
                case CatRetail: return ColorCatRetail;
                case CatMotel: return ColorCatMotel;
                default: return ColorOther;
            }
        }

        // road centre-line dashes + label fit
        public const float DashThickness = 2f;
        public const float DashLength = 9f;
        public const float DashGap = 7f;
        public const float DashMinSpan = 40f;
        public const float RoadDashAlpha = 0.32f;
        public const int RoadLabelFontSize = 9;
        /// <summary>Estimated glyph advance (px) of the built-in legacy font at RoadLabelFontSize (9 Bold).</summary>
        public const float RoadLabelCharWidth = 5.6f;
        public const float RoadLabelMinShortAxis = 8f;   // lanes are 3 m = 8.1 px wide
        public const float RoadLabelPadding = 12f;

        /// <summary>
        /// Dashed centre-line rectangles (map px, origin top-left) for a road block: thin horizontal
        /// dashes along the middle of a horizontal road (Main Street, lanes), vertical dashes for a
        /// vertical one. Dash length 9 px, gap 7 px, thickness 2 px, clipped to the block minus one gap;
        /// empty for non-road blocks, unknown layout, or a long axis shorter than DashMinSpan (40 px).
        /// </summary>
        public static List<MinimapRect> RoadDashes(MinimapLayout layout, MinimapBlock block, float mapW, float mapH, float padPx,
            float thickness = DashThickness, float dashLength = DashLength, float gap = DashGap)
        {
            List<MinimapRect> dashes = new List<MinimapRect>();
            if (layout == null || block == null || block.Kind != KindRoad) return dashes;
            if (thickness <= 0f || dashLength <= 0f || gap < 0f) return dashes;
            float x0, y0, x1, y1;
            layout.ProjectBlock(block, mapW, mapH, padPx, out x0, out y0, out x1, out y1);
            float w = x1 - x0, h = y1 - y0;
            float step = dashLength + gap;
            if (step <= 0f) return dashes;
            if (w >= h)
            {
                if (w < DashMinSpan) return dashes;
                float y = (y0 + y1) * 0.5f - thickness * 0.5f;
                for (float x = x0 + gap * 0.5f; x + dashLength <= x1 - gap * 0.5f + 0.001f; x += step)
                {
                    dashes.Add(new MinimapRect(x, y, dashLength, thickness));
                    if (dashes.Count > 64) break;
                }
            }
            else
            {
                if (h < DashMinSpan) return dashes;
                float x = (x0 + x1) * 0.5f - thickness * 0.5f;
                for (float y = y0 + gap * 0.5f; y + dashLength <= y1 - gap * 0.5f + 0.001f; y += step)
                {
                    dashes.Add(new MinimapRect(x, y, thickness, dashLength));
                    if (dashes.Count > 64) break;
                }
            }
            return dashes;
        }

        /// <summary>
        /// True when a road block's short Label ("MAIN ST", "LANE A", ...) fits along the road's long axis
        /// at RoadLabelFontSize: long axis >= label length * RoadLabelCharWidth + RoadLabelPadding and the
        /// short axis is at least RoadLabelMinShortAxis px.
        /// </summary>
        public static bool RoadLabelFits(MinimapLayout layout, MinimapBlock block, float mapW, float mapH, float padPx)
        {
            if (layout == null || block == null || string.IsNullOrEmpty(block.Label) || block.Kind != KindRoad) return false;
            float x0, y0, x1, y1;
            layout.ProjectBlock(block, mapW, mapH, padPx, out x0, out y0, out x1, out y1);
            float w = x1 - x0, h = y1 - y0;
            float longAxis = Math.Max(w, h);
            float shortAxis = Math.Min(w, h);
            float needed = block.Label.Length * RoadLabelCharWidth + RoadLabelPadding;
            return longAxis >= needed && shortAxis >= RoadLabelMinShortAxis;
        }

        // legend strip (2 rows of icon + short name; only what fits, the rest collapses into "+N")
        public const float LegendWidth = 352f;
        public const float LegendChipHeight = 24f;
        public const float LegendRowPitch = 30f;
        public const float LegendIconSize = 18f;
        public const float LegendIconGap = 4f;
        public const float LegendChipGap = 12f;
        public const int LegendFontSize = 12;
        /// <summary>Estimated glyph advance (px) of the built-in legacy font at LegendFontSize 12 Bold (approx; Editor-unverified).</summary>
        public const float LegendCharWidth = 6.8f;
        /// <summary>Width reserved at the right end of the last legend row for the "+N" overflow text.</summary>
        public const float LegendOverflowWidth = 26f;
        public const int LegendRowsDefault = 2;
        public const int LegendMaxLabelChars = 20;

        // ------------------------------------------------------------------ layout lookup

        /// <summary>Same as Minimaps.LayoutFor(cityId) (kept here so callers can use one class).</summary>
        public static MinimapLayout LayoutFor(string cityId)
        {
            return Minimaps.LayoutFor(cityId);
        }

        /// <summary>
        /// Scene-aware layout resolution used by the HUD:
        ///   - sceneName "City_Ashford" -> Ashford, "City_B" -> Red Mesa (the scene is the ground truth for
        ///     which geometry the player is actually standing in, even if state.player.currentCityId lags);
        ///   - any other non-empty scene name -> null (hide the minimap: not a playable street scene);
        ///   - empty scene name (tests / no scene) -> Minimaps.LayoutFor(cityId) (unknown falls back to Ashford).
        /// </summary>
        public static MinimapLayout Resolve(string cityId, string sceneName)
        {
            string scene = (sceneName ?? "").Trim();
            if (scene.Length > 0) return Minimaps.LayoutForScene(scene);
            return Minimaps.LayoutFor(cityId);
        }

        /// <summary>
        /// Scene-aware layout resolution for the player-centred HUD view: like Resolve (the scene wins) but a
        /// resolved Minimaps.Ashford becomes the expanded Minimaps.GrandAshford; CityB stays CityB; unknown
        /// scenes stay null (hide). Resolve itself is untouched (pure whole-map tests assert it).
        /// </summary>
        public static MinimapLayout ResolveView(string cityId, string sceneName)
        {
            MinimapLayout resolved = Resolve(cityId, sceneName);
            if (ReferenceEquals(resolved, Minimaps.Ashford)) return Minimaps.GrandAshford;
            return resolved;
        }

        // ------------------------------------------------------------------ player-centred view (352 x 190 map ~ 160 x 86 m)

        /// <summary>Player-centred view scale: the 352 x 190 map shows ~160 x 86 m around the player.</summary>
        public const float ViewPxPerMetre = 2.2f;
        /// <summary>Per-road dash cap of ViewRoadDashes (dashes beyond 64 along one road are dropped).</summary>
        public const int ViewDashMax = 64;

        /// <summary>
        /// Unclamped view px of a world XZ point on the north-up map: ((worldX - WorldMinX) * pxPerMetre,
        /// (WorldMaxZ - worldZ) * pxPerMetre) — origin top-left, X right (east = +X), Y down (north = +Z at the
        /// top: Ashford names +Z "North" and the compass N sits top-left). This is the true top-down view (not
        /// mirrored): turning right in the 3D world (yaw +) turns the player arrow clockwise on the map.
        /// null layout -> (0,0).
        /// </summary>
        public static MinimapPoint ViewPoint(MinimapLayout layout, float worldX, float worldZ, float pxPerMetre = ViewPxPerMetre)
        {
            if (layout == null) return new MinimapPoint(0f, 0f);
            return new MinimapPoint((worldX - layout.WorldMinX) * pxPerMetre, (layout.WorldMaxZ - worldZ) * pxPerMetre);
        }

        /// <summary>Unclamped view rect of a block (min/max of the two ViewPoint corners); null block -> zeros.</summary>
        public static void ViewBlock(MinimapLayout layout, MinimapBlock block, float pxPerMetre, out float x0, out float y0, out float x1, out float y1)
        {
            if (block == null) { x0 = y0 = x1 = y1 = 0f; return; }
            MinimapPoint a = ViewPoint(layout, block.X0, block.Z0, pxPerMetre);
            MinimapPoint b = ViewPoint(layout, block.X1, block.Z1, pxPerMetre);
            x0 = Math.Min(a.X, b.X); x1 = Math.Max(a.X, b.X);
            y0 = Math.Min(a.Y, b.Y); y1 = Math.Max(a.Y, b.Y);
        }

        /// <summary>
        /// anchoredPosition (top-left anchor/pivot, X right, Y UP) for the scrolling world container so that the
        /// player's world point sits at the map centre: X = mapW*0.5 - p.X, Y = -(mapH*0.5 - p.Y) with
        /// p = ViewPoint(layout, playerX, playerZ). A child placed at (p.X, -p.Y) then lands on (mapW*0.5, -mapH*0.5).
        /// </summary>
        public static MinimapPoint ViewOffset(MinimapLayout layout, float playerX, float playerZ, float mapW, float mapH, float pxPerMetre = ViewPxPerMetre)
        {
            MinimapPoint p = ViewPoint(layout, playerX, playerZ, pxPerMetre);
            return new MinimapPoint(mapW * 0.5f - p.X, -(mapH * 0.5f - p.Y));
        }

        /// <summary>ViewPoint of every landmark in layout order (no de-overlap: the content moves with the world). Null landmark -> (0,0).</summary>
        public static List<MinimapPoint> ViewPlaceMarkers(MinimapLayout layout, float pxPerMetre = ViewPxPerMetre)
        {
            List<MinimapPoint> pts = new List<MinimapPoint>();
            if (layout == null) return pts;
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                pts.Add(lm != null ? ViewPoint(layout, lm.WorldX, lm.WorldZ, pxPerMetre) : new MinimapPoint(0f, 0f));
            }
            return pts;
        }

        /// <summary>
        /// De-overlapped view marker chip centres (same order as layout.Landmarks) for the player-centred HUD
        /// view: same deterministic ring-spreading as PlaceMarkers (a chip landing within
        /// <paramref name="minSeparation"/> of an earlier chip is nudged to the nearest free spot on rings
        /// around its true position, 16 deterministic angles per ring starting at ring * 0.19634954 rad,
        /// radius = sep * ring * 0.75 + (ring - 1) * 2, up to 8 rings) but UNBOUNDED: no map-edge clamp,
        /// because the world container scrolls and the RectMask2D clips. Inputs are ViewPoint view px.
        /// Isolated landmarks stay exactly on their ViewPoint; the largest possible shift is
        /// sep * 8 * 0.75 + 14 px (176 px at the default 27 px separation). null layout -> empty list.
        /// </summary>
        public static List<MinimapPoint> ViewPlaceMarkersSpread(MinimapLayout layout, float pxPerMetre = ViewPxPerMetre, float minSeparation = MarkerMinSeparation)
        {
            List<MinimapPoint> placed = new List<MinimapPoint>();
            if (layout == null) return placed;
            float sep = Math.Max(0f, minSeparation);
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                MinimapPoint home = lm != null ? ViewPoint(layout, lm.WorldX, lm.WorldZ, pxPerMetre) : new MinimapPoint(0f, 0f);
                MinimapPoint chosen = home;
                if (sep > 0f && placed.Count > 0 && TooClose(placed, home, sep))
                {
                    bool found = false;
                    for (int ring = 1; ring <= 8 && !found; ring++)
                    {
                        float r = sep * ring * 0.75f + (ring - 1) * 2f;
                        for (int k = 0; k < 16 && !found; k++)
                        {
                            double ang = k * (Math.PI / 8.0) + ring * 0.19634954;   // same deterministic ring start as PlaceMarkers
                            MinimapPoint cand = new MinimapPoint(home.X + (float)Math.Cos(ang) * r, home.Y + (float)Math.Sin(ang) * r);
                            if (!TooClose(placed, cand, sep))
                            {
                                chosen = cand;
                                found = true;
                            }
                        }
                    }
                }
                placed.Add(chosen);
            }
            return placed;
        }

        /// <summary>
        /// Centre-line dashes of a road block in view px (same dash thickness 2 / dash 9 / gap 7 as RoadDashes but
        /// unclamped, scaled by pxPerMetre): blocks whose long axis is shorter than DashMinSpan view px get none;
        /// at most ViewDashMax (64) per block. Empty for non-road blocks / null layout.
        /// </summary>
        public static List<MinimapRect> ViewRoadDashes(MinimapLayout layout, MinimapBlock block, float pxPerMetre = ViewPxPerMetre)
        {
            List<MinimapRect> dashes = new List<MinimapRect>();
            if (layout == null || block == null || block.Kind != KindRoad) return dashes;
            float thickness = DashThickness, dashLength = DashLength, gap = DashGap;
            float step = dashLength + gap;
            if (step <= 0f) return dashes;
            float x0, y0, x1, y1;
            ViewBlock(layout, block, pxPerMetre, out x0, out y0, out x1, out y1);
            float w = x1 - x0, h = y1 - y0;
            if (w >= h)
            {
                if (w < DashMinSpan) return dashes;
                float y = (y0 + y1) * 0.5f - thickness * 0.5f;
                for (float x = x0 + gap * 0.5f; x + dashLength <= x1 - gap * 0.5f + 0.001f; x += step)
                {
                    dashes.Add(new MinimapRect(x, y, dashLength, thickness));
                    if (dashes.Count >= ViewDashMax) break;
                }
            }
            else
            {
                if (h < DashMinSpan) return dashes;
                float x = (x0 + x1) * 0.5f - thickness * 0.5f;
                for (float y = y0 + gap * 0.5f; y + dashLength <= y1 - gap * 0.5f + 0.001f; y += step)
                {
                    dashes.Add(new MinimapRect(x, y, thickness, dashLength));
                    if (dashes.Count >= ViewDashMax) break;
                }
            }
            return dashes;
        }

        /// <summary>
        /// MinimapLayout for an F1 procedural town (ProceduralCityBuilder builds it at world origin (0,0,400):
        /// world coords = origin + local): world bounds = origin +- (totalWidth/2 + 12, totalDepth/2 + 12);
        /// blocks = grass whole bounds, roads (RoadArterySpec rects, short uppercase labels), buildings
        /// (CityBuildingSpec footprints), central plaza (KindSidewalk); landmarks = one per DistrictZoneSpec
        /// ("f1_" + district.id, short district name, kind "store", icon "crate") + the central supply hub
        /// "f1_supply" ("Supply Store") at the plaza. null layout -> null.
        /// </summary>
        public static MinimapLayout BuildProceduralLayout(GeneratedCityLayout layout, float originX, float originZ)
        {
            if (layout == null) return null;
            string cityId = layout.cityId ?? "";
            float halfW = Math.Max(0f, layout.totalWidth) * 0.5f + 12f;
            float halfD = Math.Max(0f, layout.totalDepth) * 0.5f + 12f;
            MinimapLayout l = new MinimapLayout
            {
                CityId = cityId,
                CityLabel = ProceduralCityLabel(cityId),
                WorldMinX = originX - halfW,
                WorldMaxX = originX + halfW,
                WorldMinZ = originZ - halfD,
                WorldMaxZ = originZ + halfD
            };

            // ---- grass whole bounds first ----
            l.Blocks.Add(new MinimapBlock(KindGrass, l.WorldMinX, l.WorldMinZ, l.WorldMaxX, l.WorldMaxZ));

            // ---- roads ----
            for (int i = 0; i < layout.roads.Count; i++)
            {
                RoadArterySpec r = layout.roads[i];
                if (r == null) continue;
                float hw = Math.Max(0f, r.width) * 0.5f;
                float hl = Math.Max(0f, r.length) * 0.5f;
                float x0, z0, x1, z1;
                if (r.isEastWest)
                {
                    x0 = originX - hl; x1 = originX + hl;
                    z0 = originZ + r.centerCoord - hw; z1 = originZ + r.centerCoord + hw;
                }
                else
                {
                    x0 = originX + r.centerCoord - hw; x1 = originX + r.centerCoord + hw;
                    z0 = originZ - hl; z1 = originZ + hl;
                }
                AddBlock(l, KindRoad, x0, z0, x1, z1, ShortRoadLabel(r.roadName));
            }

            // ---- buildings ----
            for (int i = 0; i < layout.buildings.Count; i++)
            {
                CityBuildingSpec b = layout.buildings[i];
                if (b == null) continue;
                float hw = Math.Max(0f, b.width) * 0.5f;
                float hd = Math.Max(0f, b.depth) * 0.5f;
                float cx = originX + b.worldX, cz = originZ + b.worldZ;
                AddBlock(l, KindBuilding, cx - hw, cz - hd, cx + hw, cz + hd, "");
            }

            // ---- central plaza ----
            float ph = Math.Max(0f, layout.plazaHalfSize);
            if (ph > 0f) AddBlock(l, KindSidewalk, originX - ph, originZ - ph, originX + ph, originZ + ph, "");

            // ---- landmarks: one per district, then the central supply hub ----
            for (int i = 0; i < layout.districts.Count; i++)
            {
                DistrictZoneSpec d = layout.districts[i];
                if (d == null) continue;
                string shortName = ShortDistrictLabel(d.id, d.name);
                float wx = ClampValue(originX + d.centerX, l.WorldMinX + 1f, l.WorldMaxX - 1f);
                float wz = ClampValue(originZ + d.centerZ, l.WorldMinZ + 1f, l.WorldMaxZ - 1f);
                l.Landmarks.Add(new MinimapLandmark("f1_" + (d.id ?? ""), shortName,
                    string.IsNullOrEmpty(d.name) ? shortName : d.name, "store", "crate", wx, wz, true, CatRetail));
            }
            l.Landmarks.Add(new MinimapLandmark("f1_supply", "Supply Store", "Supply Store", "store", "crate", originX, originZ, true, CatRetail));
            return l;
        }

        /// <summary>Adds a block to a layout clamped to its world bounds; drops degenerate rects. True when added.</summary>
        internal static bool AddBlock(MinimapLayout l, string kind, float x0, float z0, float x1, float z1, string label)
        {
            if (l == null) return false;
            if (x1 < x0) { float t = x0; x0 = x1; x1 = t; }
            if (z1 < z0) { float t = z0; z0 = z1; z1 = t; }
            if (x0 < l.WorldMinX) x0 = l.WorldMinX;
            if (x1 > l.WorldMaxX) x1 = l.WorldMaxX;
            if (z0 < l.WorldMinZ) z0 = l.WorldMinZ;
            if (z1 > l.WorldMaxZ) z1 = l.WorldMaxZ;
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return false;
            l.Blocks.Add(new MinimapBlock(kind, x0, z0, x1, z1, label ?? ""));
            return true;
        }

        private static float ClampValue(float v, float lo, float hi)
        {
            if (hi < lo) return (lo + hi) * 0.5f;
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static readonly string[] RoadWordsFrom = { "WEST", "EAST", "NORTH", "SOUTH", "ROAD", "BOULEVARD", "AVENUE", "STREET", "DRIVE", "PARKWAY", "HIGHWAY", "CRESCENT" };
        private static readonly string[] RoadWordsTo = { "W", "E", "N", "S", "RD", "BLVD", "AVE", "ST", "DR", "PKWY", "HWY", "CRES" };
        private const int RoadLabelMaxChars = 12;

        /// <summary>
        /// Short uppercase road label (max 12 chars): compass words and street types abbreviated
        /// ("Main St West" -> "MAIN ST W"), then the trailing type token / trailing words dropped until it fits.
        /// </summary>
        public static string ShortRoadLabel(string name)
        {
            string s = (name ?? "").Trim();
            if (s.Length == 0) return "";
            string[] words = s.ToUpperInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "";
            List<string> tokens = new List<string>();
            for (int i = 0; i < words.Length; i++) tokens.Add(AbbreviateRoadWord(words[i]));
            if (tokens.Count > 1 && RoadTokensLength(tokens) > RoadLabelMaxChars && IsRoadTypeToken(tokens[tokens.Count - 1]))
                tokens.RemoveAt(tokens.Count - 1);
            while (tokens.Count > 1 && RoadTokensLength(tokens) > RoadLabelMaxChars) tokens.RemoveAt(tokens.Count - 1);
            string label = string.Join(" ", tokens.ToArray());
            if (label.Length > RoadLabelMaxChars) label = label.Substring(0, RoadLabelMaxChars).TrimEnd();
            return label;
        }

        private static string AbbreviateRoadWord(string word)
        {
            for (int i = 0; i < RoadWordsFrom.Length; i++)
                if (word == RoadWordsFrom[i]) return RoadWordsTo[i];
            return word;
        }

        private static bool IsRoadTypeToken(string token)
        {
            for (int i = 0; i < RoadWordsTo.Length; i++)
                if (token == RoadWordsTo[i]) return true;
            return false;
        }

        private static int RoadTokensLength(List<string> tokens)
        {
            int n = 0;
            for (int i = 0; i < tokens.Count; i++)
            {
                if (i > 0) n++;
                n += tokens[i].Length;
            }
            return n;
        }

        /// <summary>Pretty city label for a procedural city id ("millport" -> "Millport", "st_jude" -> "St. Jude Parish"); unknown ids are Title-cased.</summary>
        public static string ProceduralCityLabel(string cityId)
        {
            string id = (cityId ?? "").Trim().ToLowerInvariant();
            switch (id)
            {
                case "ashford": return "Ashford";
                case "city_b":
                case "red_mesa":
                case "redmesa": return "Red Mesa";
                case "millport": return "Millport";
                case "st_jude": return "St. Jude Parish";
                case "timberline": return "Timberline";
                case "cedar_crest": return "Cedar Crest";
                case "caldera": return "Caldera City";
                case "new_york": return "New York";
            }
            string raw = (cityId ?? "").Trim();
            if (raw.Length == 0) return "Procedural City";
            string[] parts = raw.Replace('-', '_').Split(new char[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            string acc = "";
            for (int i = 0; i < parts.Length; i++)
            {
                string w = parts[i];
                if (w.Length == 0) continue;
                string cap = char.ToUpperInvariant(w[0]) + (w.Length > 1 ? w.Substring(1).ToLowerInvariant() : "");
                acc = acc.Length == 0 ? cap : acc + " " + cap;
            }
            return acc.Length > 0 ? acc : "Procedural City";
        }

        /// <summary>Short district label (<= LegendMaxLabelChars) for a procedural district: known ids get a compact name, others the leading words of the district name.</summary>
        public static string ShortDistrictLabel(string id, string name)
        {
            string key = (id ?? "").Trim().ToLowerInvariant();
            switch (key)
            {
                case "old_motel": return "Old Motel";
                case "downtown_strip": return "Downtown";
                case "harbor_docks": return "Harbor Docks";
                case "suburbia_heights": return "Suburbia";
                case "financial_skyline": return "Skyline";
            }
            string s = (name ?? "").Trim();
            if (s.Length == 0) return "District";
            string[] words = s.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string acc = "";
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                if (w == "&") continue;
                string next = acc.Length == 0 ? w : acc + " " + w;
                if (next.Length > LegendMaxLabelChars) break;
                acc = next;
            }
            if (acc.Length == 0) acc = ClipLabel(s);
            return acc;
        }

        // ------------------------------------------------------------------ projection / heading

        /// <summary>MinimapPoint from px (origin top-left of the map rect, Y down).</summary>
        public static MinimapPoint Dot(float px, float py)
        {
            return new MinimapPoint(px, py);
        }

        /// <summary>Static form of MinimapLayout.Project: world XZ -> map px (top-left origin, Y down), clamped, aspect-fit.</summary>
        public static MinimapPoint Project(MinimapLayout layout, float worldX, float worldZ, float mapW, float mapH, float padPx)
        {
            if (layout == null) return new MinimapPoint(padPx, padPx);
            return layout.Project(worldX, worldZ, mapW, mapH, padPx);
        }

        /// <summary>Player dot position on the map: Project (clamped to the MapPad box) then clamped to the
        /// PlayerPad box — with PlayerPad &lt;= MapPad the MapPad box governs, so the dot and its tick stay inside.</summary>
        public static MinimapPoint PlayerPoint(MinimapLayout layout, float worldX, float worldZ, float mapW, float mapH, float padPx = PlayerPad)
        {
            if (layout == null) return new MinimapPoint(mapW * 0.5f, mapH * 0.5f);
            return MinimapLayout.ClampPoint(layout.Project(worldX, worldZ, mapW, mapH, MapPad), mapW, mapH, padPx);
        }

        /// <summary>
        /// Z rotation (degrees, 0..360) to apply to an UP-pointing heading tick so it points where the player
        /// faces on the north-up map (north = +Z at the top, east = +X at the right). World yaw 0 = +Z = north =
        /// UP on the map (0); yaw 90 = +X = east = right (270, a clockwise turn on screen); yaw 180 = -Z = south =
        /// down (180); yaw 270 = -X = west = left (90). Result = (-yaw) mod 360, so a right turn (yaw +) turns
        /// the arrow right (clockwise) and a left turn turns it left.
        /// </summary>
        public static float HeadingDegrees(float yawDeg)
        {
            float h = (-yawDeg) % 360f;
            if (h < 0f) h += 360f;
            return h;
        }

        /// <summary>Unit facing vector in map px (X right, Y down) for a world yaw: (sin yaw, -cos yaw) — yaw 0
        /// (+Z north) points up (0,-1), yaw 90 (+X east) points right (1,0).</summary>
        public static MinimapPoint FacingVector(float yawDeg)
        {
            double rad = yawDeg * Math.PI / 180.0;
            return new MinimapPoint((float)Math.Sin(rad), (float)-Math.Cos(rad));
        }

        // ------------------------------------------------------------------ heading arrow smoothing (Wave 4)

        /// <summary>Damped follow rate (Hz) of the player heading arrow: ~18 % of the remaining angle per 60 fps
        /// frame (1 - exp(-12 / 60)), 95 % settled in ~0.25 s. Reduced motion (CameraBob off) snaps instead.</summary>
        public const float HeadingSmoothingHz = 12f;
        /// <summary>Remaining shortest-arc turns at or below this (degrees) snap to the target so the damped
        /// follow comes to rest exactly (no endless sub-degree rotation writes).</summary>
        public const float HeadingSnapEpsilonDegrees = 0.05f;

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        /// <summary>Wraps an angle (degrees) to [0, 360); NaN / infinity -> 0.</summary>
        public static float WrapDegrees(float deg)
        {
            if (!IsFinite(deg)) return 0f;
            float d = deg % 360f;
            if (d < 0f) d += 360f;
            if (d >= 360f) d = 0f;
            return d;
        }

        /// <summary>
        /// Shortest signed turn (degrees, -180..180] from <paramref name="fromDeg"/> to <paramref name="toDeg"/>:
        /// positive = increasing Z rotation (clockwise on screen), negative = counter-clockwise. An exact
        /// opposite returns +180. Non-finite inputs -> 0.
        /// </summary>
        public static float DeltaAngleDegrees(float fromDeg, float toDeg)
        {
            if (!IsFinite(fromDeg) || !IsFinite(toDeg)) return 0f;
            float d = WrapDegrees(toDeg - fromDeg);
            if (d > 180f) d -= 360f;
            return d;
        }

        /// <summary>
        /// One damped step of the heading arrow (default 12 Hz): moves <paramref name="currentDeg"/> toward
        /// <paramref name="targetDeg"/> along the shortest arc by 1 - exp(-rateHz * dt), wrapped to [0, 360).
        /// <paramref name="snap"/> = true (reduced motion / CameraBob off, first frame after show or layout
        /// rebuild), rateHz &lt;= 0 or non-finite rateHz -> the target at once. A remaining turn
        /// &lt;= HeadingSnapEpsilonDegrees (0.05 deg) also snaps so the arrow reaches rest exactly.
        /// Guards: non-finite target -> current (wrapped); non-finite current -> target; dt &lt;= 0 or
        /// non-finite dt -> current (no movement).
        /// </summary>
        public static float SmoothHeading(float currentDeg, float targetDeg, float deltaTime, float rateHz = HeadingSmoothingHz, bool snap = false)
        {
            float cur = IsFinite(currentDeg) ? WrapDegrees(currentDeg) : 0f;
            if (!IsFinite(targetDeg)) return cur;
            float target = WrapDegrees(targetDeg);
            if (snap || !IsFinite(currentDeg) || !IsFinite(rateHz) || rateHz <= 0f) return target;
            if (!IsFinite(deltaTime) || deltaTime <= 0f) return cur;
            float delta = DeltaAngleDegrees(cur, target);
            if (Math.Abs(delta) <= HeadingSnapEpsilonDegrees) return target;
            float t = 1f - (float)Math.Exp(-rateHz * deltaTime);
            if (t <= 0f) return cur;
            if (t >= 1f) return target;
            float next = WrapDegrees(cur + delta * t);
            if (Math.Abs(DeltaAngleDegrees(next, target)) <= HeadingSnapEpsilonDegrees) return target;
            return next;
        }

        // ------------------------------------------------------------------ landmark priority / readability (Wave 4)

        /// <summary>Readability tier: hero landmarks (Motel HQ + bars) — halo 36 px, ring 0.95, diamond pip, label candidate.</summary>
        public const int LandmarkPriorityHero = 3;
        /// <summary>Readability tier: business sites / venues — halo 32 px, ring 0.95.</summary>
        public const int LandmarkPriorityStore = 2;
        /// <summary>Readability tier: anything else — no halo, ring 0.72.</summary>
        public const int LandmarkPriorityGeneric = 1;

        public const float MarkerRingAlphaHero = 0.95f;
        public const float MarkerRingAlphaStore = 0.95f;
        public const float MarkerRingAlphaGeneric = 0.72f;

        /// <summary>Soft halo disc behind a marker chip (0 = none). Store 32 px, hero 36 px; the 26 px chip stays unchanged.</summary>
        public const float MarkerHaloStoreSize = 32f;
        public const float MarkerHaloHeroSize = 36f;
        public const float MarkerHaloStoreAlpha = 0.30f;
        public const float MarkerHaloHeroAlpha = 0.46f;

        /// <summary>Hero pip: small diamond (square rotated MarkerPipRotation) badge centred on the chip's top-right corner.</summary>
        public const float MarkerHeroPipSize = 8f;
        public const float MarkerHeroPipBackSize = 12f;
        public const float MarkerHeroPipOffset = 8f;
        public const float MarkerPipRotation = 45f;
        public const string ColorHeroPip = "#FFF3D0";
        public const string ColorHeroPipBack = "#14110F";

        // hero label plate (tiny short name on the map where room allows)
        public const int HeroLabelFontSize = 9;
        /// <summary>Estimated glyph advance (px) of the built-in legacy font at HeroLabelFontSize 9 Bold (same order as RoadLabelCharWidth 5.6).</summary>
        public const float HeroLabelCharWidth = 5.4f;
        public const float HeroLabelHeight = 13f;
        public const float HeroLabelPadX = 4f;
        /// <summary>Distance (px) from the marker centre to the label plate's near edge: clears the 36 px hero halo (radius 18) by 2 px.</summary>
        public const float HeroLabelGap = 20f;
        /// <summary>Labels stay this far inside the map body (px).</summary>
        public const float HeroLabelEdgePad = 3f;
        /// <summary>Minimum clearance (px) from other markers' chips/halos, placed labels and the map edge for a label to be placed.</summary>
        public const float HeroLabelMinClearance = 2f;
        /// <summary>Clearance band (px) over which the label alpha ramps from HeroLabelMinAlpha to 1.</summary>
        public const float HeroLabelFadeWidth = 6f;
        public const float HeroLabelMinAlpha = 0.55f;
        public const int HeroLabelMaxChars = 12;
        public const string ColorHeroLabel = "#F5F1E6";
        public const string ColorHeroLabelBack = "#14110F";
        public const float HeroLabelBackAlpha = 0.82f;

        private static readonly string[] StoreKinds =
        {
            "diner", "store", "motel", "carwash", "grow", "shop", "garage", "cards", "club", "racket"
        };

        /// <summary>
        /// Readability tier from a landmark kind (trimmed, case-insensitive): hero 3 = "motel_hq" (home base) and
        /// "bar" (the anchor venues Rusty Spur / Blue Lantern); store 2 = "diner" "store" "motel" "carwash" "grow"
        /// "shop" "garage" "cards" "club" "racket"; generic 1 = anything else, null or "".
        /// </summary>
        public static int LandmarkPriority(string kind)
        {
            string k = (kind ?? "").Trim().ToLowerInvariant();
            if (k == "motel_hq" || k == "bar") return LandmarkPriorityHero;
            for (int i = 0; i < StoreKinds.Length; i++) if (StoreKinds[i] == k) return LandmarkPriorityStore;
            return LandmarkPriorityGeneric;
        }

        /// <summary>
        /// Readability tier of a landmark: LandmarkPriority(kind); an unknown-kind landmark that is still a store
        /// (IsStore) is promoted to store so every business site gets the halo. Null -> generic.
        /// </summary>
        public static int LandmarkPriority(MinimapLandmark lm)
        {
            if (lm == null) return LandmarkPriorityGeneric;
            int p = LandmarkPriority(lm.Kind);
            if (p == LandmarkPriorityGeneric && lm.IsStore) return LandmarkPriorityStore;
            return p;
        }

        public static float MarkerRingAlpha(int priority)
        {
            if (priority >= LandmarkPriorityHero) return MarkerRingAlphaHero;
            if (priority >= LandmarkPriorityStore) return MarkerRingAlphaStore;
            return MarkerRingAlphaGeneric;
        }

        /// <summary>Halo disc diameter (px) behind the chip: 0 generic / 32 store / 36 hero.</summary>
        public static float MarkerHaloSize(int priority)
        {
            if (priority >= LandmarkPriorityHero) return MarkerHaloHeroSize;
            if (priority >= LandmarkPriorityStore) return MarkerHaloStoreSize;
            return 0f;
        }

        public static float MarkerHaloAlpha(int priority)
        {
            if (priority >= LandmarkPriorityHero) return MarkerHaloHeroAlpha;
            if (priority >= LandmarkPriorityStore) return MarkerHaloStoreAlpha;
            return 0f;
        }

        /// <summary>True for hero landmarks: diamond pip + short label candidate.</summary>
        public static bool MarkerHasPip(int priority)
        {
            return priority >= LandmarkPriorityHero;
        }

        /// <summary>
        /// Alpha of a hero-landmark label for the clearance (px) of its best candidate placement from other
        /// markers' chips/halos, placed labels and the map edge: 0 below HeroLabelMinClearance (2); smoothstep
        /// ramp from HeroLabelMinAlpha (0.55) at 2 px to 1 at HeroLabelMinClearance + HeroLabelFadeWidth (8 px);
        /// flat 1 above. NaN / infinity -> 0.
        /// </summary>
        public static float LandmarkLabelAlpha(float clearancePx)
        {
            if (!IsFinite(clearancePx)) return 0f;
            if (clearancePx < HeroLabelMinClearance) return 0f;
            if (clearancePx >= HeroLabelMinClearance + HeroLabelFadeWidth) return 1f;
            float t = (clearancePx - HeroLabelMinClearance) / HeroLabelFadeWidth;
            t = t * t * (3f - 2f * t);
            return HeroLabelMinAlpha + (1f - HeroLabelMinAlpha) * t;
        }

        /// <summary>Clips a hero label to HeroLabelMaxChars (12) with an ellipsis when longer; trimmed.</summary>
        public static string ClipHeroLabel(string label)
        {
            string s = (label ?? "").Trim();
            if (s.Length <= HeroLabelMaxChars) return s;
            return s.Substring(0, HeroLabelMaxChars - 1).TrimEnd() + "\u2026";
        }

        /// <summary>Estimated hero label plate width (px): chars * HeroLabelCharWidth + 2 * HeroLabelPadX.</summary>
        public static float HeroLabelWidth(string text)
        {
            int n = string.IsNullOrEmpty(text) ? 0 : text.Length;
            return n * HeroLabelCharWidth + 2f * HeroLabelPadX;
        }

        /// <summary>Convenience overload: places the markers itself (PlaceMarkers) before laying out the hero labels.</summary>
        public static List<MinimapHeroLabel> HeroLabels(MinimapLayout layout, float mapW, float mapH, float padPx = MapPad)
        {
            List<MinimapPoint> placed = layout != null ? PlaceMarkers(layout, mapW, mapH, padPx, MarkerMinSeparation) : null;
            return HeroLabels(layout, placed, mapW, mapH, padPx);
        }

        /// <summary>
        /// Short labels for the hero landmarks (priority >= Hero) of <paramref name="layout"/> (Motel HQ and the
        /// bars in both cities) placed around their chips where room allows. <paramref name="placed"/> is the
        /// de-overlapped marker point list (MinimapFormat.PlaceMarkers, layout order). For each hero, four
        /// candidate plates are scored — below, above, right, left of the chip at HeroLabelGap from the centre —
        /// by their smallest clearance to the map edge (HeroLabelEdgePad), to every other marker's chip/halo
        /// (MarkerHaloSize(priority) or MarkerSize, radius = half) and to already placed labels. The best
        /// candidate is kept only when its clearance is >= HeroLabelMinClearance, with
        /// Alpha = LandmarkLabelAlpha(clearance); heroes that fit nowhere are dropped (no alpha-0 ghosts).
        /// Labels come back in layout order; X/Y are the plate centre in map px (origin top-left, Y down).
        /// </summary>
        public static List<MinimapHeroLabel> HeroLabels(MinimapLayout layout, IList<MinimapPoint> placed, float mapW, float mapH, float padPx = MapPad)
        {
            List<MinimapHeroLabel> labels = new List<MinimapHeroLabel>();
            if (layout == null || layout.Landmarks.Count == 0) return labels;
            int n = layout.Landmarks.Count;
            MinimapPoint[] pts = new MinimapPoint[n];
            float[] radii = new float[n];
            for (int i = 0; i < n; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                MinimapPoint p = placed != null && i < placed.Count
                    ? placed[i]
                    : (lm != null ? layout.Project(lm.WorldX, lm.WorldZ, mapW, mapH, padPx) : new MinimapPoint(mapW * 0.5f, mapH * 0.5f));
                pts[i] = p;
                float halo = MarkerHaloSize(LandmarkPriority(lm));
                radii[i] = (halo > 0f ? halo : MarkerSize) * 0.5f;
            }
            float[] ox0 = new float[n], oy0 = new float[n], ox1 = new float[n], oy1 = new float[n];
            int occupied = 0;
            for (int i = 0; i < n; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                if (lm == null || !MarkerHasPip(LandmarkPriority(lm))) continue;
                string text = ClipHeroLabel(lm.Label);
                if (text.Length == 0) continue;
                float w = HeroLabelWidth(text);
                float h = HeroLabelHeight;
                float cx = pts[i].X, cy = pts[i].Y;
                float gap = HeroLabelGap;
                float bestClear = float.NegativeInfinity;
                float bx0 = 0f, by0 = 0f, bx1 = 0f, by1 = 0f;
                for (int c = 0; c < 4; c++)
                {
                    float lx0, ly0, lx1, ly1;
                    if (c == 0) { lx0 = cx - w * 0.5f; lx1 = cx + w * 0.5f; ly0 = cy + gap; ly1 = ly0 + h; }
                    else if (c == 1) { lx0 = cx - w * 0.5f; lx1 = cx + w * 0.5f; ly1 = cy - gap; ly0 = ly1 - h; }
                    else if (c == 2) { ly0 = cy - h * 0.5f; ly1 = cy + h * 0.5f; lx0 = cx + gap; lx1 = lx0 + w; }
                    else { ly0 = cy - h * 0.5f; ly1 = cy + h * 0.5f; lx1 = cx - gap; lx0 = lx1 - w; }
                    float clear = RectEdgeClearance(lx0, ly0, lx1, ly1, mapW, mapH, HeroLabelEdgePad);
                    for (int j = 0; j < n && clear > bestClear; j++)
                    {
                        if (j == i) continue;
                        float d = RectDiscClearance(lx0, ly0, lx1, ly1, pts[j], radii[j]);
                        if (d < clear) clear = d;
                    }
                    for (int k = 0; k < occupied && clear > bestClear; k++)
                    {
                        float d = RectRectClearance(lx0, ly0, lx1, ly1, ox0[k], oy0[k], ox1[k], oy1[k]);
                        if (d < clear) clear = d;
                    }
                    if (clear > bestClear)
                    {
                        bestClear = clear;
                        bx0 = lx0; by0 = ly0; bx1 = lx1; by1 = ly1;
                    }
                }
                if (bestClear < HeroLabelMinClearance) continue;
                float alpha = LandmarkLabelAlpha(bestClear);
                if (alpha <= 0f) continue;
                labels.Add(new MinimapHeroLabel
                {
                    Id = lm.Id,
                    Text = text,
                    X = (bx0 + bx1) * 0.5f,
                    Y = (by0 + by1) * 0.5f,
                    W = bx1 - bx0,
                    H = by1 - by0,
                    Alpha = alpha
                });
                if (occupied < n)
                {
                    ox0[occupied] = bx0; oy0[occupied] = by0; ox1[occupied] = bx1; oy1[occupied] = by1;
                    occupied++;
                }
            }
            return labels;
        }

        private static float RectEdgeClearance(float x0, float y0, float x1, float y1, float mapW, float mapH, float edgePad)
        {
            float a = x0 - edgePad;
            float b = (mapW - edgePad) - x1;
            float c = y0 - edgePad;
            float d = (mapH - edgePad) - y1;
            float m = a < b ? a : b;
            if (c < m) m = c;
            if (d < m) m = d;
            return m;
        }

        private static float RectDiscClearance(float x0, float y0, float x1, float y1, MinimapPoint p, float radius)
        {
            float dx = 0f;
            if (p.X < x0) dx = x0 - p.X; else if (p.X > x1) dx = p.X - x1;
            float dy = 0f;
            if (p.Y < y0) dy = y0 - p.Y; else if (p.Y > y1) dy = p.Y - y1;
            return (float)Math.Sqrt(dx * dx + dy * dy) - radius;
        }

        private static float RectRectClearance(float ax0, float ay0, float ax1, float ay1, float bx0, float by0, float bx1, float by1)
        {
            float dx = 0f;
            if (bx1 < ax0) dx = ax0 - bx1; else if (bx0 > ax1) dx = bx0 - ax1;
            float dy = 0f;
            if (by1 < ay0) dy = ay0 - by1; else if (by0 > ay1) dy = by0 - ay1;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Euclidean distance between two map points (px).</summary>
        public static float Distance(MinimapPoint a, MinimapPoint b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Marker chip centres for every landmark of <paramref name="layout"/> (same order as layout.Landmarks):
        /// projected into the map (pad = MapPad) then de-overlapped deterministically — a chip that lands within
        /// MarkerMinSeparation of an earlier chip is nudged to the nearest free spot on rings around its true
        /// position, always clamped inside the map's MapPad box. Every point is inside [0,mapW] x [0,mapH].
        /// </summary>
        public static List<MinimapPoint> PlaceMarkers(MinimapLayout layout, float mapW, float mapH, float padPx = MapPad, float minSeparation = MarkerMinSeparation)
        {
            List<MinimapPoint> placed = new List<MinimapPoint>();
            if (layout == null) return placed;
            float sep = Math.Max(0f, minSeparation);
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                MinimapPoint home = lm != null
                    ? MinimapLayout.ClampPoint(layout.Project(lm.WorldX, lm.WorldZ, mapW, mapH, padPx), mapW, mapH, padPx)
                    : new MinimapPoint(mapW * 0.5f, mapH * 0.5f);
                MinimapPoint chosen = home;
                if (sep > 0f && placed.Count > 0 && TooClose(placed, home, sep))
                {
                    bool found = false;
                    for (int ring = 1; ring <= 8 && !found; ring++)
                    {
                        float r = sep * ring * 0.75f + (ring - 1) * 2f;
                        for (int k = 0; k < 16 && !found; k++)
                        {
                            double ang = k * (Math.PI / 8.0) + ring * 0.19634954;   // deterministic golden-ish start per ring
                            MinimapPoint cand = MinimapLayout.ClampPoint(
                                new MinimapPoint(home.X + (float)Math.Cos(ang) * r, home.Y + (float)Math.Sin(ang) * r),
                                mapW, mapH, padPx);
                            if (!TooClose(placed, cand, sep))
                            {
                                chosen = cand;
                                found = true;
                            }
                        }
                    }
                }
                placed.Add(chosen);
            }
            return placed;
        }

        private static bool TooClose(List<MinimapPoint> placed, MinimapPoint p, float sep)
        {
            for (int j = 0; j < placed.Count; j++)
                if (Distance(placed[j], p) < sep - 0.01f) return true;
            return false;
        }

        // ------------------------------------------------------------------ legend rows

        /// <summary>Estimated pixel width of a legend label at LegendFontSize Bold.</summary>
        public static float EstimateTextWidth(string label, float charWidth = LegendCharWidth)
        {
            return string.IsNullOrEmpty(label) ? 0f : label.Length * charWidth;
        }

        /// <summary>
        /// Lays out up to <paramref name="maxRows"/> legend rows (default 2, 352 px wide, 30 px pitch) of
        /// "icon + short name" chips in layout order, greedily filling each row by estimated text width
        /// (icon 18 + 4 gap + label). When not every landmark fits, LegendOverflowWidth (26 px) is reserved
        /// at the right end of the last used row for "+N" and the remaining places collapse into Overflow.
        /// Each chip carries the landmark's Category + ColorHex so legend icons match the map markers.
        /// Chip X / Width are px from the legend strip's left edge (row y = Row * LegendRowPitch).
        /// </summary>
        public static MinimapLegendPlan LegendChips(MinimapLayout layout, int maxRows = LegendRowsDefault)
        {
            MinimapLegendPlan plan = new MinimapLegendPlan();
            if (layout == null || maxRows <= 0 || layout.Landmarks.Count == 0) return plan;

            // total width if everything sat on one row: do we need the "+N" reserve at all?
            float total = 0f;
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                if (i > 0) total += LegendChipGap;
                total += ChipWidth(layout.Landmarks[i]);
            }
            bool overflow = total > LegendWidth * maxRows;
            float rowBudget = overflow ? LegendWidth - LegendOverflowWidth : LegendWidth;

            int row = 0;
            float x = 0f;
            bool any = false;
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                float w = ChipWidth(lm);
                if (any && x + w > rowBudget)
                {
                    row++;
                    x = 0f;
                    if (row >= maxRows) break;
                }
                if (w > rowBudget) w = rowBudget;   // absurdly long label: clip chip to the row
                MinimapLegendChip chip = new MinimapLegendChip
                {
                    Id = lm.Id,
                    Label = ClipLabel(lm.Label),
                    IconId = lm.IconId,
                    IsStore = lm.IsStore,
                    Category = string.IsNullOrEmpty(lm.Category) ? CategoryFor(lm.Kind) : lm.Category,
                    ColorHex = CategoryColor(string.IsNullOrEmpty(lm.Category) ? CategoryFor(lm.Kind) : lm.Category),
                    Row = row,
                    X = x,
                    Width = w
                };
                plan.Chips.Add(chip);
                any = true;
                x += w + LegendChipGap;
                if (plan.RowsUsed < row + 1) plan.RowsUsed = row + 1;
            }
            plan.Overflow = layout.Landmarks.Count - plan.Chips.Count;
            if (plan.Overflow > 0)
            {
                plan.OverflowRow = plan.RowsUsed > 0 ? plan.RowsUsed - 1 : 0;
                plan.OverflowX = LegendWidth - LegendOverflowWidth;
            }
            return plan;
        }

        private static float ChipWidth(MinimapLandmark lm)
        {
            if (lm == null) return 0f;
            return LegendIconSize + LegendIconGap + EstimateTextWidth(ClipLabel(lm.Label));
        }

        /// <summary>Clips a legend label to LegendMaxLabelChars with an ellipsis when longer.</summary>
        public static string ClipLabel(string label)
        {
            string s = (label ?? "").Trim();
            if (s.Length <= LegendMaxLabelChars) return s;
            return s.Substring(0, LegendMaxLabelChars - 1).TrimEnd() + "\u2026";
        }

        // ------------------------------------------------------------------ text helpers

        /// <summary>Panel header label: CITY LABEL in capitals ("ASHFORD", "RED MESA"); "" for null.</summary>
        public static string CityLabelText(MinimapLayout layout)
        {
            if (layout == null) return "";
            return (layout.CityLabel ?? "").Trim().ToUpperInvariant();
        }

        /// <summary>"9 places · 8 stores" (singular "1 place" / "1 store" honoured); "No places" when empty.</summary>
        public static string CountLine(MinimapLayout layout)
        {
            if (layout == null) return "";
            return CountLine(layout.Landmarks.Count, layout.StoreCount);
        }

        public static string CountLine(int places, int stores)
        {
            if (places <= 0) return "No places";
            string p = places == 1 ? "place" : "places";
            if (stores <= 0) return places.ToString() + " " + p;
            string s = stores == 1 ? "store" : "stores";
            return places.ToString() + " " + p + " \u00B7 " + stores.ToString() + " " + s;
        }

        /// <summary>"+3" for 3 hidden places; "" for 0 or negative.</summary>
        public static string OverflowText(int hidden)
        {
            return hidden > 0 ? "+" + hidden.ToString() : "";
        }

        /// <summary>Single-letter glyph shown inside a marker chip when the icon sprite is missing ("Hardware" -> "H").</summary>
        public static string FallbackGlyph(string label)
        {
            string s = (label ?? "").Trim();
            return s.Length > 0 ? s.Substring(0, 1).ToUpperInvariant() : "?";
        }
    }
}
