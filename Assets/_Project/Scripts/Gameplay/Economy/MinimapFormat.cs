using System;
using System.Collections.Generic;

namespace Underlord.UI
{
    /// <summary>
    /// Pure view-model piece of the always-on HUD minimap (HUD_Minimap, Scripts/UI/MinimapHudUI.cs):
    /// one rectangle of the local street/building plan, world XZ metres. Kinds: "road" | "sidewalk" |
    /// "building" | "lot" | "grass" (alley slabs are "sidewalk", parking courts / open scheme lots are "lot").
    /// </summary>
    public sealed class MinimapBlock
    {
        public string Kind = MinimapFormat.KindLot;
        public float X0, Z0, X1, Z1;

        public float Width { get { return X1 - X0; } }
        public float Depth { get { return Z1 - Z0; } }

        public MinimapBlock() { }

        public MinimapBlock(string kind, float x0, float z0, float x1, float z1)
        {
            Kind = kind ?? MinimapFormat.KindLot;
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
    /// IconId is one of the existing ui_icon_&lt;id&gt; art ids (IconSprites.Get).
    /// </summary>
    public sealed class MinimapLandmark
    {
        public string Id = "";
        public string Label = "";
        public string FullName = "";
        public string Kind = "";
        public string IconId = "";
        public float WorldX, WorldZ;
        public bool IsStore;

        public MinimapLandmark() { }

        public MinimapLandmark(string id, string label, string fullName, string kind, string iconId, float worldX, float worldZ, bool isStore)
        {
            Id = id ?? "";
            Label = label ?? "";
            FullName = fullName ?? "";
            Kind = kind ?? "";
            IconId = iconId ?? "";
            WorldX = worldX;
            WorldZ = worldZ;
            IsStore = isStore;
        }
    }

    /// <summary>
    /// One city's minimap: world bounds (metres), the block plan (lots first, then roads / sidewalks,
    /// then buildings so the plan paints bottom-up) and the marked places.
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

    /// <summary>One legend chip: icon id + short label, placed on a legend row at map-panel x / width (px).</summary>
    public sealed class MinimapLegendChip
    {
        public string Id = "";
        public string Label = "";
        public string IconId = "";
        public bool IsStore;
        public int Row;
        public float X;
        public float Width;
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

        /// <summary>Ashford layout (City_Ashford): 120 x 60 m block, Main Street z 24..36, 9 marked places.</summary>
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

            // ---- lots / open ground (painted first) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 4f, 38f, 44f, 47.4f));            // Motel parking court (Asphalt)

            // ---- roads ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 0f, 24f, 120f, 36f));            // Main Street
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 44.4f, 48.5f, 105.4f, 51.5f));   // Residential_Lane (Lane A)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 90.4f, 13.2f, 119.4f, 16.2f));   // Residential_Lane_East (Lane B)

            // ---- sidewalks / paved alleys ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 22f, 120f, 24f));        // Sidewalk_South
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 36f, 120f, 38f));        // Sidewalk_North
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 4f, 47.4f, 44f, 50f));       // Motel covered walkway
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 30f, 6f, 34f, 22f));         // Alley still (x 30..34)

            // ---- buildings ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 6f, 2f, 30f, 22f));          // The Rusty Spur
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 34f, 4f, 58f, 22f));         // Hardware store
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 62f, 8f, 90f, 22f));         // Car wash facade
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 58f, 15.5f, 62f, 22f));      // Pack & Card Shop kiosk (gap x 58..62)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 92f, 18.6f, 95f, 21.6f));    // Vape kiosk (open strip x 92..95)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 96f, 18f, 99f, 21.6f));      // Chop shop (strip x 96..99)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 4f, 50f, 44f, 56f));         // Motel (8 rooms)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 44.55f, 52.85f, 48.05f, 57.75f)); // Back-room grow (GrowRoomBuilder outer shell)
            // House district rows (HouseDistrictBuilder): Lane A south-west / south-east / north, Lane B south-west / south-east
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 44.4f, 44.6f, 64.4f, 48.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 75.6f, 44.6f, 105.4f, 48.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 52.6f, 51.5f, 105.4f, 55.5f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 90.4f, 9.6f, 100.4f, 13.2f));
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 108.6f, 9.6f, 119.4f, 13.2f));

            // ---- landmarks (SceneWiringBuilder.BuildSites Ashford order, real display names + icons) ----
            l.Landmarks.Add(new MinimapLandmark("ashford_motel_hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 41.6f, 52.0f, false));
            l.Landmarks.Add(new MinimapLandmark("ashford_spur", "Rusty Spur", "The Rusty Spur", "bar", "bourbon", 21.0f, 16.3f, true));
            // Diner: site position on Main Street (SceneWiringBuilder: no Ashford block geometry — marker only)
            l.Landmarks.Add(new MinimapLandmark("ashford_diner", "Diner", "Diner", "diner", "donuts", 60.0f, 30.0f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_hardware", "Hardware", "Corner Store", "store", "crate", 46.0f, 10.55f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_carwash", "Car Wash", "Car Wash", "carwash", "gasoline", 76.0f, 23.4f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_grow", "Grow Op", "Back-Room Grow", "grow", "grow_tent", 46.3f, 55.3f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_pack_shop", "Pack Shop", "Pack & Card Shop", "shop", "packs", 60.0f, 17.6f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "shop", "pods", 93.2f, 19.2f, true));
            l.Landmarks.Add(new MinimapLandmark("ashford_chop_shop", "Chop Shop", "Chop Shop", "garage", "parts", 97.0f, 19.0f, true));
            return l;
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

            // ---- lots / open ground (painted first) ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 70f, 38f, 110f, 47.4f));          // Motel parking court
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 62f, 2f, 66f, 22f));             // Scheme gap between Hardware and the bar
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindLot, 90f, 18.2f, 98.6f, 21.35f));      // SE lot east of the bar (Club + Vape Kiosk)

            // ---- roads ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindRoad, 0f, 24f, 120f, 36f));            // Main Street

            // ---- sidewalks / paved alleys ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 22f, 120f, 24f));        // Sidewalk_South
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 0f, 36f, 120f, 38f));        // Sidewalk_North
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 70f, 47.4f, 110f, 50f));     // Motel covered walkway (x 70..110)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindSidewalk, 34f, 6f, 38f, 22f));         // Alley still (x 34..38)

            // ---- buildings ----
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 6f, 8f, 34f, 22f));          // Storefront facade (non-enterable)
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 38f, 4f, 62f, 22f));         // Hardware store
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 66f, 2f, 90f, 22f));         // The Blue Lantern bar
            l.Blocks.Add(new MinimapBlock(MinimapFormat.KindBuilding, 70f, 50f, 110f, 56f));       // Motel (8 rooms, Room 1 = player)

            // ---- landmarks (SceneWiringBuilder.BuildSites City_B order, real display names + icons) ----
            l.Landmarks.Add(new MinimapLandmark("cityb_hq", "Motel HQ", "Motel HQ", "motel_hq", "home", 72.5f, 52.0f, false));
            l.Landmarks.Add(new MinimapLandmark("cityb_bar", "Blue Lantern", "The Blue Lantern", "bar", "bourbon", 80.0f, 16.0f, true));
            l.Landmarks.Add(new MinimapLandmark("cityb_store", "Hardware", "Corner Store", "store", "crate", 50.0f, 12.1f, true));
            l.Landmarks.Add(new MinimapLandmark("cityb_motel", "Motel", "Motel", "motel", "room_stash", 90.0f, 48.8f, true));
            l.Landmarks.Add(new MinimapLandmark("redmesa_card_room", "Card Room", "Back-Room Card Room", "cards", "chips", 63.5f, 19.0f, true));
            l.Landmarks.Add(new MinimapLandmark("redmesa_club", "Club", "VIP Lounge", "club", "elixir", 97.4f, 19.2f, true));
            l.Landmarks.Add(new MinimapLandmark("redmesa_protection", "Protection", "Protection Racket", "racket", "envelopes", 63.5f, 10.6f, true));
            l.Landmarks.Add(new MinimapLandmark("redmesa_vape_kiosk", "Vape Kiosk", "Vape Kiosk", "shop", "pods", 93.6f, 19.2f, true));
            l.Landmarks.Add(new MinimapLandmark("redmesa_chop_shop", "Chop Shop", "Chop Shop", "garage", "parts", 63.5f, 14.6f, true));
            return l;
        }
    }

    /// <summary>
    /// Pure BCL helpers for the HUD minimap (namespace Underlord.UI, UL.Gameplay assembly; engine-free,
    /// no Core types): projection, heading rotation, marker placement with de-overlap, legend rows and
    /// the text helpers (city label, count line, "+N"). Painted by Scripts/UI/MinimapHudUI.cs.
    /// </summary>
    public static class MinimapFormat
    {
        // ------------------------------------------------------------------ map geometry / layout constants (1920x1080 ref)

        /// <summary>Uniform padding (px) inside the map body used for blocks, markers and the player dot.
        /// 12 px = half of the 20 px marker chip + 2, so every dot stays inside the clipped map body.</summary>
        public const float MapPad = 12f;
        public const float MarkerSize = 20f;
        /// <summary>Minimum centre-to-centre distance (px) between two marker chips (PlaceMarkers nudges colliding ones).</summary>
        public const float MarkerMinSeparation = 20f;
        /// <summary>Player marker clamp pad (px). Project() already clamps to MapPad (12 > 10), so 12 is the
        /// effective bound; the 10 px heading tick emerging from a dot at the pad edge still stays inside.</summary>
        public const float PlayerPad = 10f;

        // block kinds + palette tokens (hex strings so the pure layer stays engine-free)
        public const string KindRoad = "road";
        public const string KindSidewalk = "sidewalk";
        public const string KindBuilding = "building";
        public const string KindLot = "lot";
        public const string KindGrass = "grass";

        public const string ColorRoad = "#2A2622";
        public const string ColorSidewalk = "#3A322C";
        public const string ColorBuilding = "#4A3F35";
        public const string ColorLot = "#1C1815";
        public const string ColorGrass = "#1E2A1C";
        public const string ColorStore = "#FFD27A";      // amber ring/icon for store markers + player dot
        public const string ColorOther = "#BEC8D8";      // muted ring/icon for non-store markers (Motel HQ)
        public const string ColorChipBack = "#1C1815";   // marker chip body
        public const string ColorMapBack = "#0F0D0C";    // map body
        public const string ColorPanel = "#14110F";      // panel fill
        public const string ColorOutline = "#3A322C";    // panel outline

        /// <summary>Alpha applied to a block kind's colour (sidewalk slabs sit softer than buildings).</summary>
        public static float BlockAlpha(string kind)
        {
            switch (kind)
            {
                case KindSidewalk: return 0.6f;
                case KindBuilding: return 0.95f;
                case KindGrass: return 0.85f;
                case KindRoad: return 1f;
                default: return 1f;   // lot
            }
        }

        public static string BlockColor(string kind)
        {
            switch (kind)
            {
                case KindRoad: return ColorRoad;
                case KindSidewalk: return ColorSidewalk;
                case KindBuilding: return ColorBuilding;
                case KindGrass: return ColorGrass;
                case KindLot: return ColorLot;
                default: return ColorLot;
            }
        }

        // legend strip (2 rows of icon + short name; only what fits, the rest collapses into "+N")
        public const float LegendWidth = 198f;
        public const float LegendChipHeight = 18f;
        public const float LegendRowPitch = 20f;
        public const float LegendIconSize = 11f;
        public const float LegendIconGap = 2f;
        public const float LegendChipGap = 6f;
        public const int LegendFontSize = 10;
        /// <summary>Estimated glyph advance (px) of the built-in legacy font at LegendFontSize, Bold (approx; Editor-unverified).</summary>
        public const float LegendCharWidth = 5.3f;
        /// <summary>Width reserved at the right end of the last legend row for the "+N" overflow text.</summary>
        public const float LegendOverflowWidth = 22f;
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
        /// PlayerPad box — with PlayerPad &lt; MapPad the MapPad box governs, so the dot and its tick stay inside.</summary>
        public static MinimapPoint PlayerPoint(MinimapLayout layout, float worldX, float worldZ, float mapW, float mapH, float padPx = PlayerPad)
        {
            if (layout == null) return new MinimapPoint(mapW * 0.5f, mapH * 0.5f);
            return MinimapLayout.ClampPoint(layout.Project(worldX, worldZ, mapW, mapH, MapPad), mapW, mapH, padPx);
        }

        /// <summary>
        /// Z rotation (degrees, 0..360) to apply to an UP-pointing heading tick so it points where the player
        /// faces on the north-up map. World yaw 0 = +Z = south = DOWN on the map (180), yaw 90 = +X = east =
        /// right (270), yaw 180 = -Z = north = up (0), yaw 270 = west = left (90). Result = (yaw + 180) mod 360.
        /// </summary>
        public static float HeadingDegrees(float yawDeg)
        {
            float h = (yawDeg + 180f) % 360f;
            if (h < 0f) h += 360f;
            return h;
        }

        /// <summary>Unit facing vector in map px (X right, Y down) for a world yaw: (sin yaw, cos yaw).</summary>
        public static MinimapPoint FacingVector(float yawDeg)
        {
            double rad = yawDeg * Math.PI / 180.0;
            return new MinimapPoint((float)Math.Sin(rad), (float)Math.Cos(rad));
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
                    for (int ring = 1; ring <= 6 && !found; ring++)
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
        /// Lays out up to <paramref name="maxRows"/> legend rows (default 2, 198 px wide) of "icon + short
        /// name" chips in layout order, greedily filling each row by estimated text width. When not every
        /// landmark fits, LegendOverflowWidth is reserved at the right end of the last used row for "+N"
        /// and the remaining places collapse into Overflow. Null layout / maxRows &lt;= 0 -> empty plan.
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
