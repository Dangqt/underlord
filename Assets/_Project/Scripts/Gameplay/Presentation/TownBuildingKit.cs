using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Procedural "clean Schedule-I storefront grade" building kit for the dense Grand Town plan (GrandTownPlan filler
    /// lots), round 3 "clean look, simplified colours, high poly models" (docs/team/town-clean-highpoly-blueprint.md).
    /// One call builds one non-house building for a TownBuildingLot, using the shared high-poly TownMeshKit meshes
    /// (beveled boxes, curved canvas awnings, arched panels, smooth cylinders / tapered cylinders / spheres) - no
    /// Unity cube primitives, no glowing strips, no hanging signs, no striped awnings, no shutters, planters, downpipes
    /// or hazard stripes. One clean accent colour per district; 4 wall tones per theme; every upper window is
    /// reflective sky glass and a deterministic ~40% of the FRONT upper windows are warm lit rooms (side / back never).
    ///   RowShop   - beveled plinth + wall body, white shopfront surround with ONE uniformly warm-lit display strip
    ///               behind white mullions, door + step, ONE curved canvas awning (district accent) + valance, ONE
    ///               clean fascia sign board (beveled dark panel + cream letterhead bar), uniform dark-glass upper
    ///               window grid with white frames + sill bands, cornice + parapet cap, 1-2 beveled roof units.
    ///   Townhouse - beveled wall body + plinth + string course, two beveled stoop steps, arched doorway
    ///               (ArchPanel: trim surround + arched door + arched fanlight), optional simple beveled bay window
    ///               or ground windows, uniform dark-glass upper grid (frames + sills), cornice, pitched or flat
    ///               roof, tapered smooth chimney + cap.
    ///   Apartment - beveled masonry block: plinth, framed warm lobby strip + canopy + accent edge, flanking ground
    ///               windows, uniform dark-glass upper grid (white frames + sill bands), one belt course, cornice +
    ///               parapet cap, rooftop water tank (smooth cylinder + tapered cone on a beveled stand) or beveled
    ///               mechanical box, one beveled roof unit.
    ///   Tower     - podium (lobby warm strip, mullions, framed door, canopy, accent sign strip, framed bays with
    ///               curved accent awnings) + slate-blue curtain-wall shaft in 1-3 setback tiers, clean dark mullion
    ///               grid (spandrel bands + two vertical fins on all four faces of every tier), beveled setback
    ///               ledges, roof crown (tapered drum + smooth dome) + one thin antenna. No beacon.
    ///   Warehouse - corrugated body + brick/stone base band, 1-2 roll-up doors (beveled frame, dark door, ribs),
    ///               dock + step, flat roof with eave band + membrane + parapet cap, 1-2 smooth roof vents, one
    ///               small high dark-glass window per side (sides / back otherwise stay clean corrugated).
    ///
    /// All four faces are dressed (round 3 follow-up): lots attach wall-to-wall, so the exposed side (+/-X) and
    /// back (-Z) walls of RowShop / Townhouse / Apartment carry the same dark-frame reflective-glass window grid as
    /// the front (aligned with the front floor bands, 0.6 m corner margin, plain p.Glass - no lit windows, no
    /// doors / awnings / signs; attached party walls simply occlude them) and the tower podium gets dark framed
    /// bays + a plain accent strip on both sides and the back. Side / back frames sit 0.035 proud of the wall,
    /// glass 0.07 proud (same build-up as the front).
    ///
    /// Palette (docs/team/town-clean-highpoly-blueprint.md §2 + visual-upgrade-2026-12-31.md Seat V1, sRGB hex
    /// constants): 4 wall tones per theme out of warm brick #A9563F / brick alt #9A4E3B / terracotta #9C4D3B /
    /// sunlit sandstone #D6C6AA / cream #E4D8BE / stone #CFC4B0 / sage #9DAE94 / dusty sage #89947E / slate blue
    /// #8FA3B0 / muted slate-blue #4B5B6E / sand #D8C49E / warm ochre #C49A5C / ochre tint #CDA96C / weathered
    /// cedar #5E4C3E (one wall tone per building: oldtown brick/brickAlt/sandstone/ochre, downtown sandstone/cream/
    /// brickAlt/slate, motel cream/sand/dusty sage/slate blue, waterfront slate blue/stone/dusty sage/cedar,
    /// industrial brickAlt/slate blue/sandstone/ochre, suburb sage/cream/sand/ochre tint, financial stone/slate
    /// blue/cream/sandstone); trim off-white #EDE8DC (cornices, belts, caps, parapets, sills, stoops); window
    /// frames dark bronze #3A3530 (brick / stone / industrial / oldtown-family themes) or muted slate #4A525C
    /// (downtown / financial / waterfront / motel); roofs rotate per building through 5 shingle tints (smoothness
    /// 0.10) - gravel-grey #5A5C60, warm tar-tan #6E655A, muted clay #8A5444, slate-blue #4A5564, oxidized sage
    /// #5C6E60; ONE accent per district (oldtown oxidized teal #2F6A63, downtown navy #2E4A6B, motel coral
    /// #A6503F, waterfront oxidized teal #3C7470, industrial green #4A6B58, suburb sage, financial navy);
    /// reflective sky glass #58758A (metallic
    /// 0.15, smoothness 0.78); tower curtain wall mid slate blue #5E7689 (metallic 0.20, smoothness 0.55 - readable
    /// glazing in shade, not a black slab); shop display glass soft warm lit #F0C878 (uniform, steady Glow
    /// material, exactly 3 usages: shop display + apartment lobby + tower lobby); lit rooms warm glow #FFD28E
    /// (emission 1.05/0.86/0.50) on a deterministic ~40% subset of the FRONT upper windows (Win_* / GroundWin_*,
    /// stable hash of the building seed/variant + window index, no engine RNG); side / back windows are never lit.
    /// No Light components.
    ///
    /// Frame convention: parent is the caller's per-building root, ALREADY positioned at the lot centre on the
    /// ground (world y = 0) and NOT rotated (GrandTownBuilder: Group(_buildingsRoot, "Bldg_i_theme"), position =
    /// (rect.CenterX, 0, rect.CenterZ)). The kit adds one child group "Kit" under it, sets that child's rotation to
    /// Quaternion.Euler(0, lot.yaw, 0) and builds every part in the local frame: local +Z = street-facing front,
    /// local X = frontage. The lot rect is axis-aligned w x d; for yaw 90/270 the frontage is rect.Depth and the
    /// depth is rect.Width (same convention as the old BuildBuildings yaw math).
    ///
    /// Materials: created from Shader.Find("Universal Render Pipeline/Lit") (fallback "Standard") and
    /// Shader.Find("Underlord/EmissiveGlow") (fallback Lit + _EMISSION), cached in a static dictionary keyed by
    /// quantised colour + metallic/smoothness + emissive + surface + tiling, and registered in owned exactly once
    /// at creation (2 owned.Add sites: Lit + Glow). The cache resets automatically when the owning list changes
    /// (a new GrandTownBuilder) or when any cached material was destroyed, so it is safe across rebuilds.
    ///
    /// Colliders: exactly 5 BoxColliders, one per solid wall body via SolidBody (RowShop, Townhouse, Apartment,
    /// Tower podium, Warehouse body). TownMeshKit.MeshObject creates only MeshFilter + MeshRenderer; SolidBody is
    /// the single AddComponent&lt;BoxCollider&gt; site in this file. No colliders on decor, no Light components, no
    /// scripts, no per-frame work.
    ///
    /// Detail LOD (v5, compact v5 spec sec. B): every non-house building gets ONE LODGroup on its kit root
    /// ("Kit") with a single level (DetailLodTransition = 0.14f, detailRenderers). detailRenderers = every
    /// child renderer whose part name is NOT essential per
    /// IsEssentialPart (big shapes, towers' Shaft_* glass, cornices, roofs, parapets, plinths, shop frame +
    /// display, doors, awnings, upper Win_* / WinFrame_* glass + frames, bay glass, lobby strips, base bands,
    /// roll doors, spandrels, crown, water tank, mech box); essential renderers are listed in no LOD level so
    /// Unity keeps them drawn at every distance. lg.SetLODs + lg.RecalculateBounds; that AddComponent&lt;LODGroup&gt;
    /// in ApplyDetailLod is the only other AddComponent site in the file.
    ///
    /// Surfaces: wall / roof / plinth / timber materials carry the shared procedural TownTextureLibrary textures
    /// (SurfaceForTheme picks Brick/Stone/Stucco/Siding/Corrugated/Concrete per district theme; roof = Shingle,
    /// plinth = Concrete, timber = Wood). The material cache key includes the surface + tiling, and every material
    /// is created once in Lit/Glow (TownTextureLibrary.Apply is called in exactly one place, the Lit factory).
    /// Tower glass stays smooth, shop display glass keeps the warm shop Glow material and the lit rooms add the
    /// second Glow material (p.LitRoom: warm #FFD28E on a deterministic ~40% of the front upper windows).
    /// </summary>
    public static class TownBuildingKit
    {
        /// <summary>Ground slab top (GrandTownBuilder.GroundTopY): every body is grounded here.</summary>
        private const float GroundY = -0.02f;

        // ------------------------------------------------------------------ contract

        /// <summary>
        /// Builds one non-house building (RowShop, Townhouse, Apartment, Tower, Warehouse) under parent
        /// (per-building root at the lot centre, unrotated - see class summary). Deterministic in (seed, lot.rect,
        /// lot.kind, lot.stories, lot.height, lot.colorVariant, lot.rowIndex).
        /// </summary>
        public static void Build(Transform parent, TownBuildingLot lot, string themeId, List<Material> owned, int seed)
        {
            if (parent == null || lot == null) return;
            if (owned == null) owned = new List<Material>();
            EnsureCache(owned);

            TownRect r = lot.rect;
            bool sideways = Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(lot.yaw, 270f)) < 1f;
            float frontW = Mathf.Max(3f, sideways ? r.Depth : r.Width);
            float depth = Mathf.Max(3f, sideways ? r.Width : r.Depth);
            int variant = Mathf.Abs(lot.colorVariant);

            // Kit frame: child group rotated so local +Z faces the street (yaw 0 = +Z, 90 = +X, 180 = -Z, 270 = -X).
            GameObject frame = new GameObject("Kit");
            Transform g = frame.transform;
            g.SetParent(parent, false);
            g.localPosition = Vector3.zero;
            g.localRotation = Quaternion.Euler(0f, lot.yaw, 0f);

            Ctx c = new Ctx();
            c.g = g;
            c.lot = lot;
            c.w = frontW;
            c.d = depth;
            c.y0 = GroundY;
            c.variant = variant;
            c.pal = MakePalette(themeId, owned);
            int hseed = unchecked(seed * 73856093 ^ variant * 19349663 ^ lot.rowIndex * 83492791 ^ ((int)lot.kind + 1) * 265443576);
            c.hseed = hseed;
            c.rng = new Rng(hseed);

            switch (lot.kind)
            {
                case TownLotKind.RowShop: BuildRowShop(c); break;
                case TownLotKind.Townhouse: BuildTownhouse(c); break;
                case TownLotKind.Apartment: BuildApartment(c); break;
                case TownLotKind.Tower: BuildTower(c); break;
                case TownLotKind.Warehouse: BuildWarehouse(c); break;
                default: BuildTownhouse(c); break; // House lots are built by TownHouseKit (GrandTownBuilder HOUSE_KIT_HOOK); fallback keeps this kit total
            }

            // v5 detail LOD: one LODGroup level on the kit root (compact v5 spec sec. B).
            ApplyDetailLod(frame);
        }

        // ------------------------------------------------------------------ detail LOD (v5)

        /// <summary>
        /// Screen-relative height below which the detail-only parts are switched off (spec sec. B: one level
        /// at 0.14 holding detailRenderers). Buildings beyond ~55-90 m keep only the big shapes.
        /// </summary>
        public const float DetailLodTransition = 0.14f;

        /// <summary>Essential (always-visible) part families: matched on the start of the child renderer name.</summary>
        private static readonly string[] EssentialPrefixes =
        {
            "Shaft_", "Cornice", "Roof", "Parapet", "Win", "Door", "Awning", "RollDoor_", "SpandrelBand",
            "Crown", "Plinth", "Podium", "Stoop", "Tank"
        };

        /// <summary>Essential (always-visible) parts matched on the full child renderer name.</summary>
        private static readonly string[] EssentialExact =
        {
            "Body", "ShopFrame", "ShopDisplay", "LobbyGlow", "LobbyGlass", "BayGlass", "BayFrame", "BaseBand", "BrickBase",
            "MechBox", "WaterTank", "Belt", "Eave"
        };

        private static bool StartsWith(string s, string prefix)
        {
            return s.StartsWith(prefix, StringComparison.Ordinal);
        }

        private static bool IsIn(string s, string[] names)
        {
            for (int i = 0; i < names.Length; i++) if (s == names[i]) return true;
            return false;
        }

        /// <summary>
        /// Detail-vs-essential classifier (spec sec. B). True = always-visible essential: the big shapes that
        /// must read at 60+ m - Body / Podium, Shaft_* tower glass tiers, Cornice / PodiumCornice, RoofCap /
        /// RoofFront / RoofBack / RoofRidge / RoofDeck, Parapet* / ParapetCap / ParapetFront, Plinth /
        /// PlinthWrap / PodiumBase*, StoopTop / StoopStep, ShopFrame + ShopDisplay, Door / DoorFrame /
        /// DoorGlass / DoorArch / DoorFanlight, Awning / AwningValance, Win_* glass + WinFrame_* frames,
        /// BayGlass / BayFrame*, LobbyGlow / LobbyGlass, BaseBand, RollDoor_* leaves, SpandrelBand_*, CrownBase /
        /// CrownDrum / CrownDome, WaterTank / TankRoof / TankStand, MechBox, Belt, Eave.
        /// False = detail part hidden when the building is far: SillBand_* / SillWrap_* / PlinthCap / GroundSill,
        /// GroundFrame_* / GroundWin_*, GableFill*, Chimney / ChimneyCap, RoofUnit_*, Fascia / SignBar,
        /// ShopMullion_*, ShopSill, DoorStep / DoorMullion, BayBase / BayBody / BayCap, StringCourse /
        /// StringWrap, EntryStep / EntryCanopy / CanopyEdge, MechLouver, PodiumBay* / PodiumStrip* /
        /// PodiumSideBay* / PodiumBackBay*, SetbackLedge_*, TierLedge_*, MullionFin*, LobbyMullion_* /
        /// LobbyDoor / LobbyDoorFrame / LobbyCanopy / CanopyPost / LobbySign, Antenna, Dock / DockStep,
        /// RollDoorFrame_* / RollDoorRib_*, Vent_* / VentCap_*, and every SideWin* / SideGround* / BackWin* /
        /// BackGround* / SideHighWin* frame + glass on the side / back faces. Anything not classified essential
        /// is detail, so a newly added decorative part is hidden at distance automatically while an unlisted
        /// renderer would otherwise stay drawn forever.
        /// </summary>
        public static bool IsEssentialPart(string partName)
        {
            if (string.IsNullOrEmpty(partName)) return false;
            // detail parts that share a prefix with an essential family
            if (StartsWith(partName, "RoofUnit")) return false;        // RoofUnit_<a> / RoofUnit
            if (StartsWith(partName, "PodiumBay")) return false;       // PodiumBayFrame_<s> / PodiumBay_<s> / PodiumBayAwning_<s>
            if (StartsWith(partName, "PodiumStrip")) return false;     // PodiumStripL/R / PodiumStripBack
            if (StartsWith(partName, "PodiumSideBay")) return false;
            if (StartsWith(partName, "PodiumBackBay")) return false;
            if (partName == "PlinthCap") return false;
            if (partName == "DoorStep" || partName == "DoorMullion") return false;
            if (StartsWith(partName, "ShopMullion") || partName == "ShopSill") return false;
            if (StartsWith(partName, "MechLouver")) return false;
            // essential exact + family matches
            if (IsIn(partName, EssentialExact)) return true;
            for (int i = 0; i < EssentialPrefixes.Length; i++)
                if (StartsWith(partName, EssentialPrefixes[i])) return true;
            return false;
        }

        /// <summary>
        /// Adds ONE LODGroup level to the kit root (spec sec. B): a single level at DetailLodTransition holding
        /// detailRenderers, where detailRenderers = every child renderer whose part name is NOT essential
        /// (IsEssentialPart false).
        /// Essential renderers are listed in no LOD level, so Unity keeps drawing them at every distance.
        /// The LODGroup lives on the kit root (the child "Kit" group this kit creates under the per-building
        /// root); no collider, material or geometry is added.
        /// </summary>
        private static void ApplyDetailLod(GameObject root)
        {
            if (root == null) return;
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            if (all == null || all.Length == 0) return;
            List<Renderer> detailRenderers = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                if (IsEssentialPart(r.gameObject.name)) continue;
                detailRenderers.Add(r);
            }
            if (detailRenderers.Count == 0) return;
            // Detail parts (sills, window bars, roof units, awnings' trim, fins ...) do not cast sun shadows: the
            // shadow cascades skip thousands of small sliver renderers (visually negligible, big shadow-pass win).
            for (int i = 0; i < detailRenderers.Count; i++)
            {
                if (detailRenderers[i] != null) detailRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            LODGroup lg = root.AddComponent<LODGroup>();
            lg.SetLODs(new LOD[] { new LOD(DetailLodTransition, detailRenderers.ToArray()) });
            lg.RecalculateBounds();
        }

        // ------------------------------------------------------------------ context

        private sealed class Palette
        {
            public Material[] Walls;
            public Material[] RoofTints;
            public Material WallAlt, Plinth, Trim, Frame, Dark, Glass, TowerGlass, LitShop, LitRoom, Roof, RoofBrown, RoofClay, RoofSlate, RoofSage, RoofMetal, Corr, Metal, MetalLight, Wood, Accent, Brick, Stone;
        }

        // ------------------------------------------------------------------ surface grammar (pure helpers)

        /// <summary>
        /// Primary wall surface per district theme (pure, city-neutral): oldtown / industrial masonry -> Brick,
        /// downtown -> Stone, motel -> Stucco, waterfront sheds -> Corrugated, suburb -> Siding,
        /// financial -> Concrete (the tower glass itself stays smooth).
        /// </summary>
        public static TownSurface SurfaceForTheme(string themeId)
        {
            switch (themeId ?? "")
            {
                case "downtown": return TownSurface.Stone;
                case "motel": return TownSurface.Stucco;
                case "waterfront": return TownSurface.Corrugated;
                case "suburb": return TownSurface.Siding;
                case "financial": return TownSurface.Concrete;
                default: return TownSurface.Brick; // oldtown, industrial and any unknown theme
            }
        }

        /// <summary>Tiling repeats per beveled-box face for a surface -- the shared realism blueprint guide.</summary>
        public static float TilingForSurface(TownSurface surface)
        {
            switch (surface)
            {
                case TownSurface.Brick: return 2.5f;
                case TownSurface.Stone: return 2f;
                case TownSurface.Stucco: return 1.5f;
                case TownSurface.Siding: return 2.5f;
                case TownSurface.Shingle: return 2f;
                case TownSurface.Corrugated: return 3f;
                case TownSurface.Concrete: return 1f;
                case TownSurface.Asphalt: return 2f;
                case TownSurface.Sidewalk: return 2f;
                case TownSurface.Grass: return 2.5f;
                case TownSurface.Dirt: return 1f;
                case TownSurface.Wood: return 2f;
                default: return 1.5f;
            }
        }

        private sealed class Ctx
        {
            public Transform g;
            public TownBuildingLot lot;
            public float w, d, y0;
            public int variant;
            public int hseed;
            public Palette pal;
            public Rng rng;
        }

        /// <summary>Tiny deterministic xorshift RNG (struct; stored in Ctx so calls mutate the field).</summary>
        private struct Rng
        {
            private uint _s;
            public Rng(int seed)
            {
                unchecked { _s = (uint)seed * 747796405u + 2891336453u; }
                if (_s == 0) _s = 0x9E3779B9u;
            }
            public float Next()
            {
                unchecked
                {
                    _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5;
                    return (_s & 0x00FFFFFFu) / 16777216f;
                }
            }
        }

        private static Material Wall(Palette p, int idx)
        {
            int n = p.Walls.Length;
            return p.Walls[((idx % n) + n) % n];
        }

        /// <summary>
        /// Per-building roof tint rotation (visual upgrade): gravel-grey / warm tar-tan / muted clay / slate-blue /
        /// oxidized sage, picked deterministically from the building tone index (variant + row) - no engine RNG.
        /// </summary>
        private static Material RoofTint(Palette p, int pick)
        {
            Material[] r = p.RoofTints;
            return r[((pick % r.Length) + r.Length) % r.Length];
        }

        /// <summary>
        /// Deterministic ~40% warm lit-room pick for a FRONT upper window: stable hash of the building seed/variant
        /// (c.hseed) + the window index (no engine RNG). Side / back windows never call this.
        /// </summary>
        private static bool IsLitWindow(Ctx c, int windowIndex)
        {
            unchecked
            {
                uint h = (uint)c.hseed * 2654435761u;
                h ^= (uint)(windowIndex + 1) * 2246822519u;
                h ^= h >> 15; h *= 3266489917u;
                h ^= h >> 13; h *= 668265263u;
                h ^= h >> 16;
                return (h % 100u) < 40u;
            }
        }

        /// <summary>FRONT window glass material: warm lit room (p.LitRoom) on the ~40% lit subset, else p.Glass.</summary>
        private static Material FrontGlass(Ctx c, int windowIndex, Palette p)
        {
            return IsLitWindow(c, windowIndex) ? p.LitRoom : p.Glass;
        }

        // ------------------------------------------------------------------ materials (static cache, reset-safe)

        private static readonly Dictionary<string, Material> s_cache = new Dictionary<string, Material>(96);
        private static List<Material> s_owner;
        private static Shader s_lit;
        private static Shader s_glow;

        private static int Q(float v) { return Mathf.RoundToInt(Mathf.Clamp01(v) * 255f); }

        /// <summary>sRGB colour from a 0xRRGGBB hex constant (blueprint palette table).</summary>
        private static Color Hex(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        /// <summary>Validates the static cache against the owning list and the Unity shaders; rebuilds it if stale.</summary>
        private static void EnsureCache(List<Material> owned)
        {
            bool ok = s_owner != null && ReferenceEquals(s_owner, owned) && s_cache.Count > 0 && s_lit != null && s_glow != null;
            if (ok)
            {
                foreach (KeyValuePair<string, Material> kv in s_cache)
                {
                    if (kv.Value == null) { ok = false; break; }
                }
            }
            if (!ok)
            {
                s_cache.Clear();
                s_owner = owned;
                s_lit = Shader.Find("Universal Render Pipeline/Lit");
                if (s_lit == null) s_lit = Shader.Find("Standard");
                s_glow = Shader.Find("Underlord/EmissiveGlow");
                if (s_glow == null) s_glow = s_lit;
            }
        }

        private static Material Lit(Color c, float metallic, float smoothness, List<Material> owned, TownSurface? surface = null, float tiling = 1f)
        {
            int r = Q(c.r), g = Q(c.g), b = Q(c.b);
            int m = Mathf.RoundToInt(Mathf.Clamp01(metallic) * 100f);
            int s = Mathf.RoundToInt(Mathf.Clamp01(smoothness) * 100f);
            string key = "L" + r + "_" + g + "_" + b + "_" + m + "_" + s;
            // Surface + tiling are part of the cache key: two wall tones share one texture but stay separate
            // materials (different _BaseColor); the same colour on two surfaces gets two materials.
            int tq = Mathf.Max(1, Mathf.RoundToInt((tiling > 0f && !float.IsNaN(tiling) ? tiling : 1f) * 10f));
            if (surface.HasValue) key += "_T" + (int)surface.Value + "_" + tq;
            Material mat;
            if (s_cache.TryGetValue(key, out mat) && mat != null) return mat;

            mat = new Material(s_lit);
            Color col = new Color(r / 255f, g / 255f, b / 255f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            // Shared procedural tiling texture from the lead-owned library (keeps _BaseColor as the tint).
            if (surface.HasValue) TownTextureLibrary.Apply(mat, surface.Value, tiling);
            s_cache[key] = mat;
            owned.Add(mat);
            return mat;
        }

        private static Material Glow(Color baseCol, Color emCol, List<Material> owned)
        {
            int br = Q(baseCol.r), bg = Q(baseCol.g), bb = Q(baseCol.b);
            int er = Q(emCol.r), eg = Q(emCol.g), eb = Q(emCol.b);
            string key = "G" + br + "_" + bg + "_" + bb + "_" + er + "_" + eg + "_" + eb;
            Material mat;
            if (s_cache.TryGetValue(key, out mat) && mat != null) return mat;

            mat = new Material(s_glow);
            Color bq = new Color(br / 255f, bg / 255f, bb / 255f, 1f);
            Color eq = new Color(er / 255f, eg / 255f, eb / 255f, 1f);
            if (s_glow != s_lit)
            {
                // Underlord/EmissiveGlow: output = _BaseMap * _BaseColor * _EmissionColor -> base stays white, hue in emission.
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", eq);
            }
            else
            {
                // Fallback: URP Lit / Standard emission.
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", bq);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", bq);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", eq);
                }
            }
            s_cache[key] = mat;
            owned.Add(mat);
            return mat;
        }

        private static Palette MakePalette(string theme, List<Material> owned)
        {
            Palette p = new Palette();
            // Simplified muted palette (docs/team/town-clean-highpoly-blueprint.md §2) + the visual-upgrade hues
            // (docs/team/visual-upgrade-2026-12-31.md Seat V1): hex constants, sRGB.
            Color cGlass = Hex(0x58758A);          // reflective sky glass #58758A (was near-black #263544)
            float glassMetal = 0.15f, glassSmooth = 0.78f;
            Color cTowerGlass = Hex(0x5E7689);     // tower curtain wall mid slate blue #5E7689 (readable in shade)
            Color cTrim = Hex(0xEDE8DC);           // off-white trim #EDE8DC (cornices, belts, caps, parapets, sills, stoops)
            Color cFrameBronze = Hex(0x3A3530);    // warm dark bronze window frames #3A3530
            Color cFrameSlate = Hex(0x4A525C);     // muted slate window frames #4A525C
            Color cDark = Hex(0x2B2E33);           // charcoal trim (mullions, fascia panel, spandrels)
            Color cRoof = Hex(0x5A5C60);           // gravel-grey roof #5A5C60 (tint 0)
            Color cRoofBrown = Hex(0x6E655A);      // warm tar-tan roof #6E655A (tint 1)
            Color cRoofClay = Hex(0x8A5444);       // muted clay roof #8A5444 (tint 2)
            Color cRoofSlate = Hex(0x4A5564);      // slate-blue roof #4A5564 (tint 3)
            Color cRoofSage = Hex(0x5C6E60);       // oxidized sage roof #5C6E60 (tint 4)
            Color cPl = Hex(0x8E8A82);             // concrete plinth
            Color cBrick = Hex(0xA9563F);          // warm brick #A9563F
            Color cBrickAlt = Hex(0x9A4E3B);       // brick alt #9A4E3B
            Color cTerracotta = Hex(0x9C4D3B);     // terracotta #9C4D3B (brick chimney / warehouse base band)
            Color cCream = Hex(0xE4D8BE);          // cream #E4D8BE
            Color cStone = Hex(0xCFC4B0);          // stone #CFC4B0
            Color cSage = Hex(0x9DAE94);           // sage #9DAE94
            Color cDustySage = Hex(0x89947E);      // dusty sage #89947E
            Color cSlateBlue = Hex(0x8FA3B0);      // slate blue #8FA3B0
            Color cSlateMuted = Hex(0x4B5B6E);     // muted slate-blue #4B5B6E
            Color cSand = Hex(0xD8C49E);           // sand #D8C49E
            Color cSandstone = Hex(0xD6C6AA);      // sunlit sandstone #D6C6AA
            Color cOchre = Hex(0xC49A5C);          // warm ochre #C49A5C
            Color cOchreTint = Hex(0xCDA96C);      // ochre tint (sided suburb walls) #CDA96C
            Color cCedar = Hex(0x5E4C3E);          // weathered cedar #5E4C3E
            Color cAccent = Hex(0x2F6A63);         // oldtown oxidized teal accent #2F6A63
            Color cNavy = Hex(0x2E4A6B);           // downtown / financial navy accent #2E4A6B
            Color cCoral = Hex(0xA6503F);          // motel coral accent #A6503F
            Color cSlateAccent = Hex(0x3C7470);    // waterfront oxidized teal accent #3C7470
            Color cGreenAccent = Hex(0x4A6B58);    // industrial muted green accent
            Color cSageAccent = Hex(0x6E8B6A);     // suburb sage accent
            Color cMetal = Hex(0x5E666C);
            Color cMetalL = Hex(0x9AA3A8);
            Color cWood = Hex(0x5A4334);
            Color cFrame = cFrameBronze;           // bronze for brick / stone / industrial / oldtown-family themes; slate for the modern / waterfront / motel themes
            Color[] walls = { cBrick, cBrickAlt, cSandstone, cOchre }; // oldtown: brick #A9563F / #9A4E3B, sandstone #D6C6AA, ochre #C49A5C
            switch (theme ?? "")
            {
                case "downtown": walls = new[] { cSandstone, cCream, cBrickAlt, cSlateMuted }; cAccent = cNavy; cFrame = cFrameSlate; break;
                case "motel": walls = new[] { cCream, cSand, cDustySage, cSlateBlue }; cAccent = cCoral; cFrame = cFrameSlate; break;
                case "waterfront": walls = new[] { cSlateBlue, cStone, cDustySage, cCedar }; cAccent = cSlateAccent; cFrame = cFrameSlate; break;
                case "industrial": walls = new[] { cBrickAlt, cSlateBlue, cSandstone, cOchre }; cAccent = cGreenAccent; break;
                case "suburb": walls = new[] { cSage, cCream, cSand, cOchreTint }; cAccent = cSageAccent; break;
                case "financial": walls = new[] { cStone, cSlateBlue, cCream, cSandstone }; cAccent = cNavy; cFrame = cFrameSlate; break;
                default: break; // "oldtown" (and any unknown theme)
            }

            // Facade / roof / timber surfaces come from the shared TownTextureLibrary. Walls take the theme's
            // surface; the tower glass (p.TowerGlass) and dark glass (p.Glass) stay smooth; roof = shingles;
            // plinth = concrete; timber = wood.
            TownSurface wallSurf = SurfaceForTheme(theme);
            float wallTiling = TilingForSurface(wallSurf);
            p.Walls = new Material[walls.Length];
            for (int i = 0; i < walls.Length; i++) p.Walls[i] = Lit(walls[i], 0.02f, 0.24f, owned, wallSurf, wallTiling);
            p.WallAlt = Lit(cCream, 0.02f, 0.24f, owned, wallSurf, wallTiling);
            p.Plinth = Lit(cPl, 0.02f, 0.20f, owned, TownSurface.Concrete, TilingForSurface(TownSurface.Concrete));
            p.Trim = Lit(cTrim, 0.02f, 0.28f, owned);
            p.Frame = Lit(cFrame, 0.35f, 0.40f, owned);
            p.Dark = Lit(cDark, 0.25f, 0.34f, owned);
            p.Glass = Lit(cGlass, glassMetal, glassSmooth, owned);
            p.TowerGlass = Lit(cTowerGlass, 0.20f, 0.55f, owned);
            // 5 roof tints rotated per building (shingle surface, smoothness 0.10): gravel-grey, warm tar-tan, muted
            // clay, slate-blue, oxidized sage. Palette.Roof / RoofBrown keep their names (tints 0 / 1).
            p.Roof = Lit(cRoof, 0.05f, 0.10f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofBrown = Lit(cRoofBrown, 0.05f, 0.10f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofClay = Lit(cRoofClay, 0.05f, 0.10f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofSlate = Lit(cRoofSlate, 0.05f, 0.10f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofSage = Lit(cRoofSage, 0.05f, 0.10f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofTints = new[] { p.Roof, p.RoofBrown, p.RoofClay, p.RoofSlate, p.RoofSage };
            p.RoofMetal = Lit(Hex(0x8A8782), 0.40f, 0.34f, owned, TownSurface.Corrugated, 3f);
            p.Corr = Lit(cMetalL, 0.45f, 0.36f, owned, TownSurface.Corrugated, 3.5f);
            p.Metal = Lit(cMetal, 0.55f, 0.42f, owned);
            p.MetalLight = Lit(cMetalL, 0.50f, 0.45f, owned);
            p.Wood = Lit(cWood, 0.02f, 0.22f, owned, TownSurface.Wood, TilingForSurface(TownSurface.Wood));
            p.Brick = Lit(cTerracotta, 0.02f, 0.24f, owned, TownSurface.Brick, TilingForSurface(TownSurface.Brick));
            p.Stone = Lit(cStone, 0.02f, 0.24f, owned, TownSurface.Stone, TilingForSurface(TownSurface.Stone));
            p.Accent = Lit(cAccent, 0.04f, 0.24f, owned);
            // ONE shop display glow: soft warm #F0C878, uniform on every shop / lobby pane, steady (no animation).
            p.LitShop = Glow(Hex(0xF0C878), new Color(1.22f, 0.98f, 0.60f), owned);
            // Lit rooms at dusk: warm #FFD28E, emission (1.05, 0.86, 0.50) - between the shop glow and plain glass.
            p.LitRoom = Glow(Hex(0xFFD28E), new Color(1.05f, 0.86f, 0.50f), owned);
            return p;
        }

        // ------------------------------------------------------------------ high-poly part builders (TownMeshKit)

        /// <summary>
        /// BeveledBox bevel fraction for a world-space size: the chamfer in metres along the longest axis is
        /// ~bevelM, quantised to 0.005 steps so only ~60 cached bevel meshes exist at most.
        /// </summary>
        private static float BevelFrac(Vector3 size, float bevelM)
        {
            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Abs(size.z)));
            float b = Mathf.Clamp(2f * bevelM / Mathf.Max(0.05f, maxDim), 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        private static GameObject Place(GameObject go, Vector3 pos, Vector3 size, Quaternion? rot = null)
        {
            if (go == null) return null;
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            return go;
        }

        /// <summary>Beveled high-poly box part (TownMeshKit.BeveledBox): walls, plinths, cornices, trim, sign boards, roof units.</summary>
        private static GameObject Bevel(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, float bevelM = 0.07f, Quaternion? rot = null)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.BeveledBox(BevelFrac(size, bevelM)), mat, parent), pos, size, rot);
        }

        /// <summary>
        /// Solid wall body: beveled box + BoxCollider. The ONE AddComponent&lt;BoxCollider&gt; site in this kit; called
        /// exactly 5 times (RowShop, Townhouse, Apartment, Tower podium, Warehouse body). The collider lives on the
        /// scaled part (size 1, centre 0), so its world bounds are exactly the body box.
        /// </summary>
        private static GameObject SolidBody(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = Bevel(parent, name, pos, size, mat, 0.14f);
            if (go == null) return null;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = Vector3.one;
            bc.center = Vector3.zero;
            return go;
        }

        /// <summary>Curved canvas awning (TownMeshKit.CurvedAwning): positioned at its wall attachment (top edge y=0, z=0), hangs -Y / +Z.</summary>
        private static GameObject Curved(Transform parent, string name, Vector3 pos, float width, float depth, float drop, Material mat, float thickness = 0.05f)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.CurvedAwning(width, depth, drop, thickness), mat, parent), pos, Vector3.one);
        }

        /// <summary>Arched panel (TownMeshKit.ArchPanel): scale (width, height, thickness), bottom edge at pos.y - height/2.</summary>
        private static GameObject Arch(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.ArchPanel(12), mat, parent), pos, size);
        }

        /// <summary>Smooth cylinder (TownMeshKit.SmoothCylinder): size = (diameter X, height Y, diameter Z).</summary>
        private static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, int sides = 16)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.SmoothCylinder(sides), mat, parent), pos, size);
        }

        /// <summary>Tapered smooth cylinder (TownMeshKit.TaperedCylinder): base radius 0.5 at -Y, top 0.5*topScale at +Y.</summary>
        private static GameObject Taper(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, float topScale = 0.55f, int sides = 20)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.TaperedCylinder(sides, topScale), mat, parent), pos, size);
        }

        /// <summary>Smooth sphere (TownMeshKit.SmoothSphere): size = diameters.</summary>
        private static GameObject Ball(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, int lon = 20, int lat = 12)
        {
            return Place(TownMeshKit.MeshObject(name, TownMeshKit.SmoothSphere(lon, lat), mat, parent), pos, size);
        }

        // ------------------------------------------------------------------ side / back wall dressing (all four faces)

        /// <summary>
        /// Thin perimeter trim band wrapped around all four walls at height y (0.02 proud of every wall face).
        /// The front keeps its own deeper band; this carries the same line around the sides and the back.
        /// </summary>
        private static void WrapBand(Transform g, string name, float w, float d, float y, float h, Material mat)
        {
            Bevel(g, name, new Vector3(0f, y, 0f), new Vector3(w + 0.04f, h, d + 0.04f), mat);
        }

        /// <summary>
        /// Framed dark-glass window on a +/-X side wall (sx = -1 left / +1 right; wall plane x = sx * halfW):
        /// clear glass ww wide along Z x wh tall, centred at (z, y). Same build-up as the front windows - dark
        /// p.Frame frame 0.07 proud of the wall, p.Glass 0.04 proud of the frame - rotated to face the side.
        /// </summary>
        private static void SideWin(Transform g, string name, float sx, float halfW, float z, float y, float ww, float wh, Palette p)
        {
            Bevel(g, name + "Frame", new Vector3(sx * (halfW + 0.035f), y, z), new Vector3(0.07f, wh + 0.18f, ww + 0.18f), p.Frame);
            Bevel(g, name + "Glass", new Vector3(sx * (halfW + 0.07f), y, z), new Vector3(0.08f, wh, ww), p.Glass);
        }

        /// <summary>Framed dark-glass window on the back wall (z = -halfD) centred at (x, y): same build-up as the front windows.</summary>
        private static void BackWin(Transform g, string name, float halfD, float x, float y, float ww, float wh, Palette p)
        {
            Bevel(g, name + "Frame", new Vector3(x, y, -(halfD + 0.035f)), new Vector3(ww + 0.18f, wh + 0.18f, 0.07f), p.Frame);
            Bevel(g, name + "Glass", new Vector3(x, y, -(halfD + 0.07f)), new Vector3(ww, wh, 0.08f), p.Glass);
        }

        /// <summary>Tower podium bay on a +/-X side wall: same dark frame + dark glass build-up as the front podium bays, no awning.</summary>
        private static void SidePodiumBay(Transform g, string name, float sx, float halfW, float z, Palette p)
        {
            Bevel(g, name + "Frame", new Vector3(sx * (halfW + 0.03f), 2.0f, z), new Vector3(0.07f, 2.50f, 3.02f), p.Dark);
            Bevel(g, name, new Vector3(sx * (halfW + 0.065f), 2.0f, z), new Vector3(0.08f, 2.30f, 2.80f), p.Glass);
        }

        /// <summary>Tower podium bay on the back wall (-Z): same dark frame + dark glass build-up as the front podium bays, no awning.</summary>
        private static void BackPodiumBay(Transform g, string name, float halfD, float x, Palette p)
        {
            Bevel(g, name + "Frame", new Vector3(x, 2.0f, -(halfD + 0.03f)), new Vector3(3.02f, 2.50f, 0.07f), p.Dark);
            Bevel(g, name, new Vector3(x, 2.0f, -(halfD + 0.065f)), new Vector3(2.80f, 2.30f, 0.08f), p.Glass);
        }

        // ------------------------------------------------------------------ RowShop (2-4 storeys)

        private static void BuildRowShop(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Max(7.0f, c.lot.height);
            int stories = Mathf.Clamp(c.lot.stories, 2, 4);
            const float gh = 3.75f;
            float upper = (top - 0.6f - gh) / (stories - 1);
            while (stories > 2 && upper < 2.7f) { stories--; upper = (top - 0.6f - gh) / (stories - 1); }
            if (upper < 2.4f) upper = 2.4f;
            int tone = Mathf.Abs(c.variant + c.lot.rowIndex);
            Material wall = Wall(p, tone);
            Material roof = RoofTint(p, tone);

            // ONE solid wall body - the building's BoxCollider covers the full footprint.
            SolidBody(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall);

            // Beveled plinth.
            Bevel(g, "Plinth", new Vector3(0f, y0 + 0.18f, zf + 0.02f), new Vector3(w + 0.08f, 0.36f, 0.20f), p.Plinth);

            // Storefront: one side holds the door, the rest is the big display window.
            float sillY = y0 + 1.06f;
            const float glassH = 1.98f;
            float glassY = sillY + glassH * 0.5f;
            float side = ((c.lot.rowIndex & 1) == 0) ? 1f : -1f;
            float doorX = side * (w * 0.5f - 1.20f);
            float dispL = side > 0f ? -(w * 0.5f - 0.50f) : (doorX + 0.90f);
            float dispR = side > 0f ? (doorX - 0.90f) : (w * 0.5f - 0.50f);
            float dispW = Mathf.Max(1.6f, dispR - dispL);
            float dispCx = (dispL + dispR) * 0.5f;
            int panes = Mathf.Clamp(Mathf.RoundToInt(dispW / 2.3f), 2, 3);
            float paneW = dispW / panes;

            // Big display window: white surround + ONE uniformly warm-lit display strip behind white mullions + sill board.
            Bevel(g, "ShopFrame", new Vector3(dispCx, glassY, zf + 0.04f), new Vector3(dispW + 0.22f, glassH + 0.22f, 0.10f), p.Trim);
            Bevel(g, "ShopDisplay", new Vector3(dispCx, glassY, zf + 0.085f), new Vector3(dispW, glassH, 0.06f), p.LitShop);
            for (int k = 1; k < panes; k++)
                Bevel(g, "ShopMullion_" + k, new Vector3(dispL + paneW * k, glassY, zf + 0.115f), new Vector3(0.12f, glassH + 0.02f, 0.08f), p.Trim);
            Bevel(g, "ShopSill", new Vector3(dispCx, sillY - 0.05f, zf + 0.08f), new Vector3(dispW + 0.26f, 0.11f, 0.24f), p.Trim);

            // Door (white surround, dark timber leaf, plain dark glass light) + stone step.
            Bevel(g, "DoorFrame", new Vector3(doorX, y0 + 1.40f, zf + 0.04f), new Vector3(1.44f, 2.74f, 0.10f), p.Trim);
            Bevel(g, "Door", new Vector3(doorX, y0 + 1.20f, zf + 0.10f), new Vector3(1.10f, 2.34f, 0.08f), p.Wood);
            Bevel(g, "DoorGlass", new Vector3(doorX, y0 + 1.70f, zf + 0.145f), new Vector3(0.70f, 1.08f, 0.05f), p.Glass);
            Bevel(g, "DoorStep", new Vector3(doorX, y0 + 0.09f, zf + 0.42f), new Vector3(1.60f, 0.18f, 0.62f), p.Plinth);

            // ONE clean fascia sign board: beveled dark panel + cream letterhead bar.
            float fasciaY = gh - 0.04f;
            Bevel(g, "Fascia", new Vector3(0f, fasciaY, zf + 0.07f), new Vector3(w - 0.06f, 0.86f, 0.16f), p.Dark);
            float signW = Mathf.Min(w * 0.62f, 5.4f);
            Bevel(g, "SignBar", new Vector3(0f, fasciaY, zf + 0.17f), new Vector3(signW, 0.34f, 0.06f), p.Trim);

            // ONE curved canvas awning in the district accent + a beveled valance across its front lip.
            float aw = w - 0.92f;
            const float awnDepth = 1.30f, awnDrop = 0.72f;
            float awnY = gh - 0.58f;
            Curved(g, "Awning", new Vector3(0f, awnY, zf + 0.03f), aw, awnDepth, awnDrop, p.Accent);
            Bevel(g, "AwningValance", new Vector3(0f, awnY - awnDrop - 0.09f, zf + 0.03f + awnDepth - 0.02f), new Vector3(aw, 0.22f, 0.06f), p.Accent);

            // Upper storeys: uniform reflective-glass grid with dark bronze/slate frames + a cream sill band per floor;
            // the FRONT upper glass is p.Glass with a deterministic ~40% warm lit-room subset (FrontGlass, no engine RNG).
            int cols = Mathf.Clamp(Mathf.FloorToInt((w - 1.1f) / 3.1f), 2, 3);
            float span = w - 1.1f;
            float step = span / cols;
            float wh = Mathf.Max(1.0f, Mathf.Min(1.75f, upper - 1.25f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                float sillY2 = baseY + 0.62f;
                Bevel(g, "SillBand_" + f, new Vector3(0f, sillY2, zf + 0.05f), new Vector3(w - 0.50f, 0.12f, 0.18f), p.Trim);
                for (int k = 0; k < cols; k++)
                {
                    float wx = -span * 0.5f + step * (k + 0.5f);
                    float ww = Mathf.Min(step - 0.5f, 2.0f);
                    float wcy = sillY2 + 0.06f + wh * 0.5f;
                    Bevel(g, "WinFrame_" + f + "_" + k, new Vector3(wx, wcy, zf + 0.035f), new Vector3(ww + 0.18f, wh + 0.18f, 0.07f), p.Frame);
                    Bevel(g, "Win_" + f + "_" + k, new Vector3(wx, wcy, zf + 0.07f), new Vector3(ww, wh, 0.08f), FrontGlass(c, f * 8 + k, p));
                }
            }

            // All four faces: the plinth band + upper-storey window grid wrap onto both +/-X sides and the back
            // (-Z) so wall-to-wall rows never show a blank slab from the side or the lane behind. Upper rows line
            // up with the front floor bands; ground windows sit at the front display sill height. Same dark
            // p.Frame frames + plain p.Glass, no doors / awnings / signs on the sides or back.
            WrapBand(g, "PlinthWrap", w, d, y0 + 0.18f, 0.36f, p.Plinth);
            float sideSpan = Mathf.Max(1.2f, d - 1.2f);          // 0.6 m edge margin at each corner
            int sideCols = d >= 8.4f ? 2 : 1;
            float sideStep = sideSpan / sideCols;
            float wwS = Mathf.Min(sideStep - 0.5f, 2.0f);
            float backSpan = Mathf.Max(1.2f, w - 1.2f);
            int backCols = w >= 6.4f ? 2 : 1;
            float backStep = backSpan / backCols;
            float wwB = Mathf.Min(backStep - 0.5f, 2.0f);
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                float sillY2 = baseY + 0.62f;
                float wcy = sillY2 + 0.06f + wh * 0.5f;
                WrapBand(g, "SillWrap_" + f, w, d, sillY2, 0.12f, p.Trim);
                for (int sd = -1; sd <= 1; sd += 2)
                    for (int k = 0; k < sideCols; k++)
                        SideWin(g, "SideWin_" + (sd < 0 ? "L" : "R") + "_" + f + "_" + k, sd, w * 0.5f, -sideSpan * 0.5f + sideStep * (k + 0.5f), wcy, wwS, wh, p);
                for (int k = 0; k < backCols; k++)
                    BackWin(g, "BackWin_" + f + "_" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), wcy, wwB, wh, p);
            }
            // Ground floor: one plain framed dark window per side (front display sill height) + 1-2 on the back.
            float sideGW = Mathf.Min(sideSpan - 1.2f, 2.2f);
            if (sideGW >= 0.8f)
                for (int sd = -1; sd <= 1; sd += 2)
                    SideWin(g, "SideGround_" + (sd < 0 ? "L" : "R"), sd, w * 0.5f, 0f, glassY, sideGW, glassH, p);
            float wwGB = Mathf.Min(backStep - 0.5f, 1.8f);
            for (int k = 0; k < backCols; k++)
                BackWin(g, "BackGround_" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), glassY, wwGB, glassH, p);

            // Cornice, roof cap, front parapet + cap.
            Bevel(g, "Cornice", new Vector3(0f, top - 0.16f, 0f), new Vector3(w + 0.36f, 0.30f, d + 0.36f), p.Trim, 0.10f);
            Bevel(g, "RoofCap", new Vector3(0f, top + 0.04f, 0f), new Vector3(w - 0.12f, 0.10f, d - 0.12f), roof);
            Bevel(g, "Parapet", new Vector3(0f, top + 0.26f, zf - 0.13f), new Vector3(w + 0.02f, 0.50f, 0.22f), wall);
            Bevel(g, "ParapetCap", new Vector3(0f, top + 0.56f, zf - 0.13f), new Vector3(w + 0.14f, 0.10f, 0.34f), p.Trim);

            // 1-2 beveled roof units. Nothing else.
            int units = ((tone + c.lot.rowIndex) & 1) == 0 ? 2 : 1;
            for (int a = 0; a < units; a++)
            {
                float ax = (a == 0 ? -1f : 1f) * w * (0.18f + 0.06f * a);
                float az = -d * 0.14f + a * d * 0.22f;
                Bevel(g, "RoofUnit_" + a, new Vector3(ax, top + 0.44f, az), new Vector3(1.4f, 0.78f, 1.0f), p.MetalLight, 0.10f);
            }
        }

        // ------------------------------------------------------------------ Townhouse (2-3 storeys)

        private static void BuildTownhouse(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Max(6.4f, c.lot.height);
            int stories = Mathf.Clamp(c.lot.stories, 2, 3);
            const float gh = 3.4f;
            float upper = (top - 0.65f - gh) / (stories - 1);
            if (upper < 2.6f) upper = 2.6f;
            if (upper > 3.5f) upper = 3.5f;
            int tone = Mathf.Abs(c.variant * 2 + c.lot.rowIndex + 1);
            Material wall = Wall(p, tone);
            Material roof = RoofTint(p, tone);

            SolidBody(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall);
            Bevel(g, "Plinth", new Vector3(0f, y0 + 0.42f, zf + 0.03f), new Vector3(w + 0.06f, 0.84f, 0.14f), p.Plinth);
            Bevel(g, "StringCourse", new Vector3(0f, gh - 0.12f, zf + 0.03f), new Vector3(w + 0.04f, 0.16f, 0.12f), p.Trim);

            // Stoop: two beveled steps (landing + one lower step).
            float doorX = -w * 0.5f + (w < 8.2f ? 1.35f : 1.55f);
            Bevel(g, "StoopTop", new Vector3(doorX, (0.58f + y0) * 0.5f, zf + 0.56f), new Vector3(2.0f, 0.58f - y0, 1.0f), p.Plinth);
            Bevel(g, "StoopStep", new Vector3(doorX, (0.24f + y0) * 0.5f, zf + 1.32f), new Vector3(2.1f, 0.24f - y0, 0.56f), p.Plinth);

            // Arched doorway (ArchPanel): white arch surround + arched timber door + arched fanlight, grounded on the stoop.
            Arch(g, "DoorArch", new Vector3(doorX, 0.58f + 1.43f, zf + 0.035f), new Vector3(1.62f, 2.86f, 0.12f), p.Trim);
            Arch(g, "Door", new Vector3(doorX, 0.58f + 1.25f, zf + 0.085f), new Vector3(1.22f, 2.50f, 0.10f), p.Wood);
            Arch(g, "DoorFanlight", new Vector3(doorX, 0.58f + 2.02f, zf + 0.125f), new Vector3(0.78f, 0.78f, 0.06f), p.Glass);

            // Right of the door: optional simple beveled bay window, else plain ground-floor windows with a white sill.
            float bayLeft = doorX + 0.95f;
            float bayRight = w * 0.5f - 0.50f;
            float bayAvail = bayRight - bayLeft;
            float bw = Mathf.Min(bayAvail - 1.4f, 3.4f);
            bool bay = bayAvail >= 3.3f && bw >= 1.7f && c.rng.Next() < 0.55f;
            float bx = (bayLeft + bayRight) * 0.5f;
            if (bay)
            {
                float bh = gh - 0.95f;
                Bevel(g, "BayBase", new Vector3(bx, 0.32f, zf + 0.30f), new Vector3(bw + 0.14f, 0.70f, 0.72f), p.Plinth);
                Bevel(g, "BayBody", new Vector3(bx, 0.66f + bh * 0.5f, zf + 0.27f), new Vector3(bw, bh, 0.58f), wall);
                Bevel(g, "BayFrame", new Vector3(bx, 0.66f + bh * 0.52f, zf + 0.59f), new Vector3(bw - 0.30f, bh - 0.36f, 0.07f), p.Frame);
                Bevel(g, "BayGlass", new Vector3(bx, 0.66f + bh * 0.52f, zf + 0.625f), new Vector3(bw - 0.46f, bh - 0.52f, 0.08f), p.Glass);
                Bevel(g, "BayCap", new Vector3(bx, 0.66f + bh + 0.08f, zf + 0.30f), new Vector3(bw + 0.22f, 0.16f, 0.80f), p.Trim);
            }
            else if (bayAvail > 1.5f)
            {
                int n = bayAvail >= 4.4f ? 2 : 1;
                float stepx = bayAvail / n;
                Bevel(g, "GroundSill", new Vector3((bayLeft + bayRight) * 0.5f, 0.64f, zf + 0.045f), new Vector3(bayAvail - 0.16f, 0.12f, 0.16f), p.Trim);
                for (int k = 0; k < n; k++)
                {
                    float wx = bayLeft + stepx * (k + 0.5f);
                    Bevel(g, "GroundFrame_" + k, new Vector3(wx, 1.65f, zf + 0.03f), new Vector3(1.22f, 2.06f, 0.07f), p.Frame);
                    Bevel(g, "GroundWin_" + k, new Vector3(wx, 1.65f, zf + 0.065f), new Vector3(1.04f, 1.88f, 0.08f), FrontGlass(c, 64 + k, p));
                }
            }

            // Upper storeys: uniform reflective-glass grid with dark frames + a cream sill band per floor (front
            // upper glass has a deterministic ~40% warm lit-room subset).
            int cols = Mathf.Clamp(Mathf.FloorToInt((w - 1.0f) / 2.25f), 2, 3);
            float spanU = w - 1.2f;
            float stepU = spanU / cols;
            float whU = Mathf.Max(1.0f, Mathf.Min(1.6f, upper - 1.25f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                Bevel(g, "SillBand_" + f, new Vector3(0f, baseY + 0.72f, zf + 0.05f), new Vector3(w - 0.70f, 0.12f, 0.18f), p.Trim);
                for (int k = 0; k < cols; k++)
                {
                    float wx = -spanU * 0.5f + stepU * (k + 0.5f);
                    float wwU = Mathf.Min(stepU - 0.66f, 1.08f);
                    Bevel(g, "WinFrame_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.035f), new Vector3(wwU + 0.18f, whU + 0.18f, 0.07f), p.Frame);
                    Bevel(g, "Win_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.07f), new Vector3(wwU, whU, 0.08f), FrontGlass(c, f * 8 + k, p));
                }
            }

            // All four faces: plinth + string course wrap around both +/-X sides and the back (-Z); the upper grid
            // and ground windows repeat there with the same dark frames + plain p.Glass (no arch / stoop / bay, never lit).
            WrapBand(g, "PlinthWrap", w, d, y0 + 0.42f, 0.84f, p.Plinth);
            WrapBand(g, "StringWrap", w, d, gh - 0.12f, 0.16f, p.Trim);
            float sideSpan = Mathf.Max(1.2f, d - 1.2f);          // 0.6 m edge margin at each corner
            int sideCols = d >= 8.4f ? 2 : 1;
            float sideStep = sideSpan / sideCols;
            float backSpan = Mathf.Max(1.2f, w - 1.2f);
            int backCols = w >= 8.6f ? 2 : 1;
            float backStep = backSpan / backCols;
            for (int f = 0; f < stories - 1; f++)
                WrapBand(g, "SillWrap_" + f, w, d, gh + f * upper + 0.72f, 0.12f, p.Trim);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                string tag = sd < 0 ? "L" : "R";
                float wwU = Mathf.Min(sideStep - 0.66f, 1.08f);
                float wwSg = Mathf.Min(sideStep - 0.66f, 1.04f);
                for (int k = 0; k < sideCols; k++)
                {
                    float sz = -sideSpan * 0.5f + sideStep * (k + 0.5f);
                    SideWin(g, "SideGround_" + tag + "_" + k, sd, w * 0.5f, sz, 1.65f, wwSg, 1.88f, p);
                    for (int f = 0; f < stories - 1; f++)
                        SideWin(g, "SideWin_" + tag + "_" + f + "_" + k, sd, w * 0.5f, sz, gh + f * upper + 0.78f + whU * 0.5f, wwU, whU, p);
                }
            }
            float wwUb = Mathf.Min(backStep - 0.66f, 1.08f), wwGb = Mathf.Min(backStep - 0.66f, 1.04f);
            for (int k = 0; k < backCols; k++)
            {
                float bwx = -backSpan * 0.5f + backStep * (k + 0.5f);
                BackWin(g, "BackGround_" + k, d * 0.5f, bwx, 1.65f, wwGb, 1.88f, p);
                for (int f = 0; f < stories - 1; f++)
                    BackWin(g, "BackWin_" + f + "_" + k, d * 0.5f, bwx, gh + f * upper + 0.78f + whU * 0.5f, wwUb, whU, p);
            }

            Bevel(g, "Cornice", new Vector3(0f, top - 0.15f, 0f), new Vector3(w + 0.38f, 0.30f, d + 0.38f), p.Trim, 0.10f);

            // Roof: simple pitched (side-gabled) or flat with parapet, deterministic per lot.
            bool pitched = c.rng.Next() < 0.6f;
            float ridgeY = top;
            if (pitched)
            {
                const float ang = 27f;
                float half = (d + 0.5f) * 0.5f;
                float rad = ang * Mathf.Deg2Rad;
                float rise = half * Mathf.Tan(rad);
                float slopeLen = half / Mathf.Cos(rad);
                ridgeY = top + rise;
                Bevel(g, "RoofFront", new Vector3(0f, top + rise * 0.5f, half * 0.5f), new Vector3(w + 0.44f, 0.16f, slopeLen + 0.12f), roof, 0.06f, Quaternion.Euler(ang, 0f, 0f));
                Bevel(g, "RoofBack", new Vector3(0f, top + rise * 0.5f, -half * 0.5f), new Vector3(w + 0.44f, 0.16f, slopeLen + 0.12f), roof, 0.06f, Quaternion.Euler(-ang, 0f, 0f));
                Bevel(g, "RoofRidge", new Vector3(0f, ridgeY + 0.04f, 0f), new Vector3(w + 0.52f, 0.16f, 0.36f), roof);
                for (int s = -1; s <= 1; s += 2)
                    Bevel(g, "GableFill" + (s < 0 ? "L" : "R"), new Vector3(s * (w * 0.5f - 0.08f), top + rise * 0.20f, 0f), new Vector3(0.16f, rise * 0.40f, d * 0.54f), wall);
            }
            else
            {
                Bevel(g, "RoofCap", new Vector3(0f, top + 0.04f, 0f), new Vector3(w - 0.12f, 0.10f, d - 0.12f), roof);
                Bevel(g, "ParapetFront", new Vector3(0f, top + 0.26f, zf - 0.12f), new Vector3(w + 0.04f, 0.50f, 0.22f), p.WallAlt);
                Bevel(g, "ParapetCap", new Vector3(0f, top + 0.56f, zf - 0.12f), new Vector3(w + 0.18f, 0.10f, 0.34f), p.Trim);
            }

            // Tapered smooth chimney + beveled cap.
            float chBase = pitched ? ridgeY - 1.1f : top;
            Taper(g, "Chimney", new Vector3(w * 0.26f, chBase + 1.05f, -d * 0.14f), new Vector3(0.64f, 2.1f, 0.64f), p.Brick, 0.78f, 16);
            Bevel(g, "ChimneyCap", new Vector3(w * 0.26f, chBase + 2.14f, -d * 0.14f), new Vector3(0.78f, 0.10f, 0.78f), p.Trim);
        }

        // ------------------------------------------------------------------ Apartment (4-8 storeys)

        private static void BuildApartment(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Max(14.2f, c.lot.height);
            int stories = Mathf.Clamp(c.lot.stories, 4, 8);
            const float gh = 3.6f;
            float upper = (top - 0.7f - gh) / (stories - 1);
            while (stories > 4 && upper < 2.9f) { stories--; upper = (top - 0.7f - gh) / (stories - 1); }
            if (upper < 2.7f) upper = 2.7f;
            int tone = Mathf.Abs(c.variant + c.lot.rowIndex * 2 + 2);
            Material wall = Wall(p, tone);
            Material roof = RoofTint(p, tone);

            SolidBody(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall);
            Bevel(g, "Plinth", new Vector3(0f, y0 + 0.45f, zf + 0.03f), new Vector3(w + 0.08f, 0.90f, 0.14f), p.Plinth);
            Bevel(g, "PlinthCap", new Vector3(0f, y0 + 0.95f, zf + 0.05f), new Vector3(w + 0.16f, 0.10f, 0.24f), p.Trim);

            // Entrance: white surround + soft warm lobby glass strip + dark mullion + canopy with one accent edge + step.
            Bevel(g, "DoorFrame", new Vector3(0f, y0 + 1.36f, zf + 0.035f), new Vector3(2.10f, 2.70f, 0.08f), p.Trim);
            Bevel(g, "LobbyGlass", new Vector3(0f, y0 + 1.32f, zf + 0.07f), new Vector3(1.64f, 2.34f, 0.07f), p.LitShop);
            Bevel(g, "DoorMullion", new Vector3(0f, y0 + 1.32f, zf + 0.105f), new Vector3(0.10f, 2.34f, 0.05f), p.Dark);
            Bevel(g, "EntryStep", new Vector3(0f, y0 + 0.10f, zf + 0.48f), new Vector3(2.8f, 0.24f, 0.9f), p.Plinth);
            Bevel(g, "EntryCanopy", new Vector3(0f, gh - 0.74f, zf + 0.70f), new Vector3(3.3f, 0.18f, 1.5f), p.Trim);
            Bevel(g, "CanopyEdge", new Vector3(0f, gh - 0.82f, zf + 1.44f), new Vector3(3.3f, 0.20f, 0.08f), p.Accent);

            // Ground-floor windows flanking the entrance (p.Glass + dark p.Frame frames; front, so ~40% lit rooms).
            float sideW = w * 0.5f - 1.45f;
            float gww = Mathf.Min(sideW - 0.30f, 1.45f);
            if (gww >= 0.6f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    float wx = s * (1.45f + sideW * 0.5f);
                    Bevel(g, "GroundFrame_" + s, new Vector3(wx, y0 + 1.75f, zf + 0.03f), new Vector3(gww + 0.18f, 1.56f, 0.07f), p.Frame);
                    Bevel(g, "GroundWin_" + s, new Vector3(wx, y0 + 1.75f, zf + 0.065f), new Vector3(gww, 1.40f, 0.08f), FrontGlass(c, 64 + (s > 0 ? 1 : 0), p));
                }
            }

            // Upper storeys: uniform reflective-glass window grid (dark frames + cream sill band per floor; front
            // upper glass has a deterministic ~40% warm lit-room subset).
            int cols = w >= 12.5f ? 3 : 2;
            float span = w - 1.3f;
            float step = span / cols;
            float wh = Mathf.Max(1.05f, Mathf.Min(1.65f, upper - 1.35f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                Bevel(g, "SillBand_" + f, new Vector3(0f, baseY + 0.86f, zf + 0.05f), new Vector3(w - 0.60f, 0.13f, 0.18f), p.Trim);
                for (int k = 0; k < cols; k++)
                {
                    float wx = -span * 0.5f + step * (k + 0.5f);
                    float wwA = Mathf.Min(step - 0.62f, 1.95f);
                    float wy = baseY + 0.93f + wh * 0.5f;
                    Bevel(g, "WinFrame_" + f + "_" + k, new Vector3(wx, wy, zf + 0.035f), new Vector3(wwA + 0.18f, wh + 0.18f, 0.07f), p.Frame);
                    Bevel(g, "Win_" + f + "_" + k, new Vector3(wx, wy, zf + 0.07f), new Vector3(wwA, wh, 0.08f), FrontGlass(c, f * 8 + k, p));
                }
            }

            // All four faces: the plinth band and one white sill band per upper floor wrap around both +/-X sides
            // and the back (-Z) (1 mesh per floor instead of side / back strips); the upper window grid repeats
            // there with the same dark frames + plain p.Glass (never lit) - 2 columns per side, 2-3 on the back, same
            // rows as the front. Ground level: one small framed window near the front corner of each side + two on the back.
            WrapBand(g, "PlinthWrap", w, d, y0 + 0.45f, 0.90f, p.Plinth);
            float sideSpan = Mathf.Max(1.2f, d - 1.2f);          // 0.6 m edge margin at each corner
            float sideStep = sideSpan / 2f;
            float wwS = Mathf.Min(sideStep - 0.62f, 1.95f);
            float backSpan = Mathf.Max(1.2f, w - 1.3f);
            float backStep = backSpan / cols;
            float wwB = Mathf.Min(backStep - 0.62f, 1.95f);
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                float wy = baseY + 0.93f + wh * 0.5f;
                WrapBand(g, "SillWrap_" + f, w, d, baseY + 0.86f, 0.13f, p.Trim);
                for (int sd = -1; sd <= 1; sd += 2)
                    for (int k = 0; k < 2; k++)
                        SideWin(g, "SideWin_" + (sd < 0 ? "L" : "R") + "_" + f + "_" + k, sd, w * 0.5f, -sideSpan * 0.5f + sideStep * (k + 0.5f), wy, wwS, wh, p);
                for (int k = 0; k < cols; k++)
                    BackWin(g, "BackWin_" + f + "_" + k, d * 0.5f, -backSpan * 0.5f + backStep * (k + 0.5f), wy, wwB, wh, p);
            }
            const float sideSmallW = 1.10f, sideSmallH = 1.46f;
            for (int sd = -1; sd <= 1; sd += 2)
                SideWin(g, "SideGround_" + (sd < 0 ? "L" : "R"), sd, w * 0.5f, zf - 1.75f, y0 + 1.75f, sideSmallW, sideSmallH, p);
            float backGX = Mathf.Min(w * 0.22f, 3.2f);
            for (int k = -1; k <= 1; k += 2)
                BackWin(g, "BackGround_" + k, d * 0.5f, k * backGX, y0 + 1.75f, sideSmallW, sideSmallH, p);

            // One mid belt course at a storey line.
            int midFloor = (stories - 1) / 2;
            if (midFloor >= 1 && midFloor < stories - 1)
                Bevel(g, "Belt", new Vector3(0f, gh + midFloor * upper, 0f), new Vector3(w + 0.28f, 0.20f, d + 0.28f), p.Trim, 0.10f);

            // Cornice, roof cap, front parapet + cap.
            Bevel(g, "Cornice", new Vector3(0f, top - 0.18f, 0f), new Vector3(w + 0.40f, 0.32f, d + 0.40f), p.Trim, 0.10f);
            Bevel(g, "RoofCap", new Vector3(0f, top + 0.05f, 0f), new Vector3(w - 0.14f, 0.10f, d - 0.14f), roof);
            Bevel(g, "ParapetFront", new Vector3(0f, top + 0.28f, zf - 0.13f), new Vector3(w + 0.02f, 0.52f, 0.22f), wall);
            Bevel(g, "ParapetCap", new Vector3(0f, top + 0.56f, zf - 0.13f), new Vector3(w + 0.16f, 0.10f, 0.34f), p.Trim);

            // Rooftop: water tank (beveled stand + smooth cylinder + tapered cone) or beveled mechanical box, + one roof unit.
            float tx = -w * 0.18f, tz = -d * 0.12f;
            if (((tone + stories) % 3) != 0)
            {
                Bevel(g, "TankStand", new Vector3(tx, top + 0.42f, tz), new Vector3(2.0f, 0.70f, 2.0f), p.Dark);
                Cyl(g, "WaterTank", new Vector3(tx, top + 1.80f, tz), new Vector3(1.9f, 2.1f, 1.9f), p.Wood, 24);
                Taper(g, "TankRoof", new Vector3(tx, top + 3.18f, tz), new Vector3(2.06f, 0.66f, 2.06f), p.Dark, 0.10f, 20);
            }
            else
            {
                Bevel(g, "MechBox", new Vector3(tx, top + 0.72f, tz), new Vector3(2.2f, 1.3f, 1.7f), p.Metal, 0.10f);
                Bevel(g, "MechLouver", new Vector3(tx, top + 0.76f, tz + 0.87f), new Vector3(1.5f, 0.46f, 0.06f), p.Dark);
            }
            Bevel(g, "RoofUnit", new Vector3(w * 0.20f, top + 0.44f, -d * 0.10f), new Vector3(1.6f, 0.78f, 1.15f), p.MetalLight, 0.10f);
        }

        // ------------------------------------------------------------------ Tower (8-22 storeys)

        private static void BuildTower(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Max(26f, c.lot.height);
            int stories = Mathf.Clamp(c.lot.stories, 8, 22);
            const float podiumH = 4.9f;
            int tone = Mathf.Abs(c.variant + 2);
            Material wall = Wall(p, tone);
            Material glassTower = p.TowerGlass;

            // Podium: full lot footprint - the tower's ONE solid body collider.
            SolidBody(g, "Podium", new Vector3(0f, (podiumH + y0) * 0.5f, 0f), new Vector3(w, podiumH - y0, d), wall);
            Bevel(g, "PodiumCornice", new Vector3(0f, podiumH - 0.14f, 0f), new Vector3(w + 0.40f, 0.32f, d + 0.40f), p.Trim, 0.10f);
            Bevel(g, "PodiumBase", new Vector3(0f, y0 + 0.35f, zf + 0.03f), new Vector3(w + 0.08f, 0.70f, 0.16f), p.Plinth);

            // Lobby: one soft warm glazing strip + dark mullions + framed dark door + canopy on smooth posts + accent sign strip.
            float lobbyW = Mathf.Min(w * 0.46f, 7.6f);
            Bevel(g, "LobbyGlow", new Vector3(0f, 2.05f, zf + 0.04f), new Vector3(lobbyW, 2.70f, 0.08f), p.LitShop);
            for (int k = -1; k <= 1; k += 2)
                Bevel(g, "LobbyMullion_" + k, new Vector3(k * lobbyW * 0.18f, 2.05f, zf + 0.085f), new Vector3(0.12f, 2.70f, 0.07f), p.Dark);
            Bevel(g, "LobbyDoor", new Vector3(0f, 1.30f, zf + 0.13f), new Vector3(1.90f, 2.30f, 0.07f), p.Glass);
            Bevel(g, "LobbyDoorFrame", new Vector3(0f, 2.56f, zf + 0.13f), new Vector3(2.30f, 0.14f, 0.11f), p.Dark);
            float canopyW = Mathf.Min(w * 0.5f, 8.2f);
            Bevel(g, "LobbyCanopy", new Vector3(0f, 3.58f, zf + 0.95f), new Vector3(canopyW, 0.22f, 1.9f), p.MetalLight, 0.10f);
            for (int s = -1; s <= 1; s += 2)
                Cyl(g, "CanopyPost" + s, new Vector3(s * canopyW * 0.42f, (y0 + 3.47f) * 0.5f, zf + 1.72f), new Vector3(0.15f, 3.47f - y0, 0.15f), p.Dark, 16);
            Bevel(g, "LobbySign", new Vector3(0f, podiumH - 0.72f, zf + 0.09f), new Vector3(Mathf.Min(w * 0.34f, 5.2f), 0.30f, 0.09f), p.Accent);

            // Podium bays: dark framed glass + accent curved awning strip over each bay.
            for (int s = -1; s <= 1; s += 2)
            {
                float px = s * (w * 0.5f - 2.3f);
                Bevel(g, "PodiumBayFrame_" + s, new Vector3(px, 2.0f, zf + 0.03f), new Vector3(3.02f, 2.50f, 0.07f), p.Dark);
                Bevel(g, "PodiumBay_" + s, new Vector3(px, 2.0f, zf + 0.065f), new Vector3(2.80f, 2.30f, 0.08f), p.Glass);
                Curved(g, "PodiumBayAwning_" + s, new Vector3(px, 3.30f, zf + 0.03f), 3.06f, 0.62f, 0.34f, p.Accent, 0.04f);
            }

            // Podium sides (+/-X) + back (-Z): the base band wraps all four faces, 1-2 dark framed podium bays per
            // face (same frame + dark glass build-up as the front bays, no awning) under a plain accent strip.
            WrapBand(g, "PodiumBaseWrap", w, d, y0 + 0.35f, 0.70f, p.Plinth);
            for (int ps = -1; ps <= 1; ps += 2)
            {
                string ptag = ps < 0 ? "L" : "R";
                if (d >= 11.0f)
                {
                    for (int k = -1; k <= 1; k += 2)
                        SidePodiumBay(g, "PodiumSideBay" + ptag + "_" + k, ps, w * 0.5f, k * (d * 0.5f - 3.6f), p);
                }
                else if (d >= 6.0f)
                {
                    SidePodiumBay(g, "PodiumSideBay" + ptag, ps, w * 0.5f, 0f, p);
                }
                Bevel(g, "PodiumStrip" + ptag, new Vector3(ps * (w * 0.5f + 0.045f), podiumH - 0.72f, 0f), new Vector3(0.09f, 0.30f, Mathf.Min(d * 0.42f, 6.4f)), p.Accent);
            }
            if (w >= 8.6f)
            {
                for (int k = -1; k <= 1; k += 2)
                    BackPodiumBay(g, "PodiumBackBay_" + k, d * 0.5f, k * w * 0.25f, p);
            }
            else if (w >= 3.6f)
            {
                BackPodiumBay(g, "PodiumBackBay_0", d * 0.5f, 0f, p);
            }
            Bevel(g, "PodiumStripBack", new Vector3(0f, podiumH - 0.72f, -(d * 0.5f + 0.045f)), new Vector3(Mathf.Min(w * 0.30f, 6.0f), 0.30f, 0.09f), p.Accent);

            // Curtain-wall shaft: 1-3 tiers with setbacks, clean dark mullion grid (spandrel bands + vertical fins on all four faces).
            float sw = Mathf.Max(6f, w - 3.0f);
            float sd = Mathf.Max(6f, d - 3.2f);
            float shaftBase = podiumH;
            float shaftTop = top - 1.5f;
            float shaftH = shaftTop - shaftBase;
            float floorH = Mathf.Clamp(shaftH / stories, 2.9f, 3.5f);
            int tiers = stories >= 17 ? 3 : (stories >= 12 ? 2 : 1);
            float[] fracs = tiers == 1 ? new float[] { 1f } : (tiers == 2 ? new float[] { 0.62f, 1f } : new float[] { 0.50f, 0.80f, 1f });
            for (int t = 0; t < tiers; t++)
            {
                float tierBase = shaftBase + (t == 0 ? 0f : shaftH * fracs[t - 1]);
                float tierTop = shaftBase + shaftH * fracs[t];
                float th = tierTop - tierBase;
                float inset = t * 0.75f;
                float tw = sw - inset * 2f, td = sd - inset * 2f;
                Bevel(g, "Shaft_" + t, new Vector3(0f, (tierBase + tierTop) * 0.5f, 0f), new Vector3(tw, th, td), glassTower, 0.10f);
                if (t > 0)
                    Bevel(g, "SetbackLedge_" + t, new Vector3(0f, tierBase + 0.10f, 0f), new Vector3(tw + 1.5f, 0.24f, td + 1.5f), p.Dark, 0.08f);
                Bevel(g, "TierLedge_" + t, new Vector3(0f, tierTop - 0.10f, 0f), new Vector3(tw + 0.34f, 0.22f, td + 0.34f), p.Dark, 0.06f);

                // Regular horizontal dark spandrel bands (about one per two storeys) + two vertical dark fins on
                // EVERY face of the tier (front +Z, back -Z, both sides +/-X) so the shaft reads as a glazed grid
                // from any street and above, not a bare blue slab.
                int floors = Mathf.Max(1, Mathf.RoundToInt(th / floorH));
                int bands = Mathf.Max(2, floors / 2);
                for (int b = 0; b < bands; b++)
                {
                    float by = tierBase + th * (b + 1) / bands - 0.26f;
                    Bevel(g, "SpandrelBand_" + t + "_" + b, new Vector3(0f, by, 0f), new Vector3(tw + 0.10f, 0.52f, td + 0.10f), p.Dark, 0.06f);
                }
                for (int k = 0; k < 2; k++)
                {
                    float mx = k == 0 ? -tw * 0.24f : tw * 0.24f;
                    Bevel(g, "MullionFin_" + t + "_" + k, new Vector3(mx, (tierBase + tierTop) * 0.5f, td * 0.5f + 0.06f), new Vector3(0.18f, th - 0.20f, 0.16f), p.Dark);
                }
                for (int k = 0; k < 2; k++)
                {
                    float mOffW = k == 0 ? -tw * 0.24f : tw * 0.24f;
                    float mOffD = k == 0 ? -td * 0.24f : td * 0.24f;
                    float midY = (tierBase + tierTop) * 0.5f;
                    Bevel(g, "MullionFinBack_" + t + "_" + k, new Vector3(mOffW, midY, -(td * 0.5f + 0.06f)), new Vector3(0.18f, th - 0.20f, 0.16f), p.Dark);
                    Bevel(g, "MullionFinXp_" + t + "_" + k, new Vector3(tw * 0.5f + 0.06f, midY, mOffD), new Vector3(0.16f, th - 0.20f, 0.18f), p.Dark);
                    Bevel(g, "MullionFinXn_" + t + "_" + k, new Vector3(-(tw * 0.5f + 0.06f), midY, mOffD), new Vector3(0.16f, th - 0.20f, 0.18f), p.Dark);
                }
            }

            // Roof crown: beveled base + tapered smooth drum + smooth dome + ONE thin antenna. No beacon, no lights.
            float cw2 = sw - (tiers - 1) * 1.5f;
            float cd2 = sd - (tiers - 1) * 1.5f;
            float crownD = Mathf.Min(cw2, cd2);
            Bevel(g, "CrownBase", new Vector3(0f, shaftTop + 0.42f, 0f), new Vector3(cw2 * 0.86f, 0.84f, cd2 * 0.86f), p.Dark, 0.10f);
            Taper(g, "CrownDrum", new Vector3(0f, shaftTop + 1.54f, 0f), new Vector3(crownD * 0.60f, 1.40f, crownD * 0.60f), p.Metal, 0.74f, 20);
            float domeH = crownD * 0.30f;
            float domeY = shaftTop + 2.24f + domeH * 0.42f;
            Ball(g, "CrownDome", new Vector3(0f, domeY, 0f), new Vector3(crownD * 0.44f, domeH, crownD * 0.44f), p.MetalLight, 20, 12);
            float antennaBase = domeY + domeH * 0.5f - 0.15f;
            Cyl(g, "Antenna", new Vector3(0f, antennaBase + 1.6f, 0f), new Vector3(0.12f, 3.2f, 0.12f), p.Dark, 12);
        }

        // ------------------------------------------------------------------ Warehouse (1-3 storeys)

        private static void BuildWarehouse(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Clamp(c.lot.height - 1.8f, 4.4f, 9.2f);
            int tone = Mathf.Abs(c.variant + c.lot.rowIndex);
            Material wall = p.Corr;                                   // corrugated steel body
            Material baseBand = (tone & 1) == 0 ? p.Brick : p.Stone;  // brick / stone base band

            SolidBody(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall);
            Bevel(g, "BaseBand", new Vector3(0f, y0 + 0.40f, zf + 0.03f), new Vector3(w + 0.04f, 0.80f, 0.12f), baseBand);

            // 1-2 roll-up doors: beveled frame + dark slatted door + two horizontal ribs.
            int doors = w >= 21f ? 2 : 1;
            const float doorW = 3.8f;
            float doorH = Mathf.Clamp(top - 2.9f, 2.3f, 3.8f);
            float doorBottom = y0 + 0.10f;
            float mainX = 0f;
            for (int k = 0; k < doors; k++)
            {
                float dx = -w * 0.5f + w * (k + 0.5f) / doors;
                if (k == 0) mainX = dx;
                Bevel(g, "RollDoorFrame_" + k, new Vector3(dx, doorBottom + doorH * 0.5f + 0.10f, zf + 0.02f), new Vector3(doorW + 0.44f, doorH + 0.40f, 0.10f), p.MetalLight);
                Bevel(g, "RollDoor_" + k, new Vector3(dx, doorBottom + doorH * 0.5f, zf + 0.065f), new Vector3(doorW, doorH, 0.09f), p.Dark);
                for (int r = 0; r < 2; r++)
                    Bevel(g, "RollDoorRib_" + k + "_" + r, new Vector3(dx, doorBottom + doorH * (r == 0 ? 0.36f : 0.68f), zf + 0.12f), new Vector3(doorW - 0.20f, 0.08f, 0.05f), p.Metal);
            }

            // Dock + step in front of the main door.
            Bevel(g, "Dock", new Vector3(mainX, y0 + 0.46f, zf + 0.74f), new Vector3(4.2f, 0.96f, 1.50f), p.Plinth);
            Bevel(g, "DockStep", new Vector3(mainX - 2.7f, y0 + 0.17f, zf + 0.74f), new Vector3(1.2f, 0.38f, 1.40f), p.Plinth);

            // Sides stay clean corrugated: ONE small high dark-glass window per +/-X side (white frame, same
            // style as the window grids on the other archetypes) tucked under the eave toward the front.
            for (int sd = -1; sd <= 1; sd += 2)
                SideWin(g, "SideHighWin_" + (sd < 0 ? "L" : "R"), sd, w * 0.5f, zf * 0.35f, top - 0.98f, 0.92f, 0.56f, p);

            // Flat roof: dark eave band, corrugated roof deck, clean white parapet cap sitting on the deck edge.
            Bevel(g, "Eave", new Vector3(0f, top - 0.04f, 0f), new Vector3(w + 0.16f, 0.22f, d + 0.16f), p.Dark, 0.08f);
            Bevel(g, "RoofDeck", new Vector3(0f, top + 0.04f, 0f), new Vector3(w + 0.04f, 0.26f, d + 0.04f), p.RoofMetal);
            Bevel(g, "ParapetCap", new Vector3(0f, top + 0.205f, 0f), new Vector3(w + 0.16f, 0.09f, d + 0.16f), p.Trim, 0.08f);

            // 1-2 smooth roof vents with tapered caps (standing on the parapet cap top at top + 0.25).
            int vents = ((tone + c.lot.rowIndex) & 1) == 0 ? 2 : 1;
            for (int v = 0; v < vents; v++)
            {
                float vx = (v == 0 ? -0.24f : 0.10f) * w;
                float vz = -d * 0.20f;
                Cyl(g, "Vent_" + v, new Vector3(vx, top + 0.60f, vz), new Vector3(0.56f, 0.70f, 0.56f), p.Metal, 16);
                Taper(g, "VentCap_" + v, new Vector3(vx, top + 1.04f, vz), new Vector3(0.80f, 0.24f, 0.80f), p.Dark, 0.35f, 16);
            }
        }
    }
}
