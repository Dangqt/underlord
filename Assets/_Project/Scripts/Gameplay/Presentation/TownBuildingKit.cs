using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Procedural "Schedule-I storefront grade" building kit for the dense Grand Town plan (GrandTownPlan filler lots).
    /// One call builds one non-house building for a TownBuildingLot:
    ///   RowShop   - brick/stone shopfront: painted bulkhead, big display windows (2-3 glazed panes, mostly bright
    ///               warm lit, dark mullions + transom + rail), recessed door + step, contrasting fascia with a
    ///               bordered sign board + lit panel + neon strip, two-tone striped awning (palette colour + cream)
    ///               across the shopfront, upper storeys with a framed window grid (warm lit panes mixed with dark
    ///               glass), cornice + parapet, roof AC/vents, optional neon blade sign when lot.hasNeon.
    ///   Townhouse - narrow 2-3 storey house: stoop steps, door + fanlight + porch lamp/canopy, tall sash windows
    ///               with shutters, optional 2-storey bay window with a window box, pitched (side-gabled) or flat
    ///               roof, cornice, chimney, planters.
    ///   Apartment - 4-8 storey masonry block: window grid on every upper floor (frames + more lit panes), entrance
    ///               canopy + posts, glazed door, corner pilasters, belt courses, cornice, roof water tank + AC +
    ///               vents + mechanical penthouse.
    ///   Tower     - 8-22 storey curtain-wall glass shaft with spandrel bands, mullion grid, deterministic lit-window
    ///               pattern, 1-3 setbacks, podium with lobby glazing + canopy + shop bays, crown + antenna + beacon.
    ///   Warehouse - 1-3 storey corrugated-metal or brick shed: facade ribs, roll-up loading doors with jambs and
    ///               hazard stripe, loading dock + step, clerestory strip, sawtooth roof with glazed risers, vents,
    ///               smokestack, downpipes, header lamp.
    ///
    /// Palette (docs/team/town-quality-blueprint.md, sRGB, grounded but readable - no near-black walls or glass):
    /// oldtown warm brick #B4553C / #A8503A / #8F4634 + cream #E8DCC0 / tan #D9C39A trim; downtown stone/tan;
    /// motel stucco pale blue #A9C6D9 / mint #9CC5B0 / cream #EDE7D9; waterfront corrugated steel; suburb siding;
    /// financial glass mid blue-grey (0.22, 0.28, 0.38) smooth. Awnings: green #2F6B46 / red #9E3A2F / blue #2E5C86
    /// + cream stripes. Lit window panes are Glow (EmissiveGlow) materials; no Light components.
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
    /// at creation. The cache resets automatically when the owning list changes (a new GrandTownBuilder) or when
    /// any cached material was destroyed (OnDestroy / play-mode reload), so it is safe across rebuilds.
    ///
    /// Colliders: one BoxCollider per building on the solid body (RowShop/Townhouse/Apartment/Warehouse: the main
    /// body box covering the full lot footprint; Tower: podium + shaft tiers). No colliders on decor, no Light
    /// components, no per-frame work, primitives only (GameObject.CreatePrimitive).
    ///
    /// Surfaces: wall / roof / plinth / timber materials carry the shared procedural TownTextureLibrary textures
    /// (SurfaceForTheme picks Brick/Stone/Stucco/Siding/Corrugated/Concrete per district theme; roof = Shingle,
    /// warehouse sawtooth = Corrugated, plinth = Concrete, timber = Wood). The material cache key includes the
    /// surface + tiling so tint variants share one texture, and every material is still created once in Lit/Glow
    /// and registered in owned exactly once (2 owned.Add sites). Tower glass stays smooth.
    /// </summary>
    public static class TownBuildingKit
    {
        /// <summary>Ground slab top (GrandTownBuilder.GroundTopY): every body is grounded here.</summary>
        private const float GroundY = -0.02f;

        // ------------------------------------------------------------------ contract

        /// <summary>
        /// Builds one non-house building (RowShop, Townhouse, Apartment, Tower, Warehouse) under parent
        /// (per-building root at the lot centre, unrotated - see class summary). Deterministic in (seed, lot.rect,
        /// lot.kind, lot.stories, lot.height, lot.colorVariant, lot.rowIndex, lot.hasNeon).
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
            c.pal = MakePalette(themeId, variant, owned);
            int hseed = unchecked(seed * 73856093 ^ variant * 19349663 ^ lot.rowIndex * 83492791 ^ ((int)lot.kind + 1) * 265443576);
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
        }

        // ------------------------------------------------------------------ context

        private sealed class Palette
        {
            public Material[] Walls;
            public Material WallAlt, Plinth, Trim, Dark, Glass, LitWarm, LitCool, LitShop, Roof, RoofMetal, Corr, Metal, MetalLight, Wood, Awning, AwningCream, Accent, Neon, NeonCool;
            public Material[] Awnings;
        }

        // ------------------------------------------------------------------ surface grammar (pure helpers)

        /// <summary>
        /// Primary wall surface per district theme (pure, city-neutral): oldtown / industrial masonry -> Brick,
        /// downtown -> Stone, motel -> Stucco, waterfront sheds -> Corrugated, suburb -> Siding,
        /// financial -> Concrete (the tower glass itself stays smooth, spandrels carry the concrete).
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

        /// <summary>Tiling repeats per primitive face (0..1 UV) for a surface -- the shared realism blueprint guide.</summary>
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
            public int Range(int lo, int hiExclusive)
            {
                if (hiExclusive <= lo) return lo;
                return lo + (int)(Next() * (hiExclusive - lo));
            }
        }

        private static Material Wall(Palette p, int idx)
        {
            int n = p.Walls.Length;
            return p.Walls[((idx % n) + n) % n];
        }

        /// <summary>Lit / dark window pane pick: r &lt; warmChance -> LitWarm, r &lt; warmChance + coolChance -> LitCool, else Glass.</summary>
        private static Material PaneMat(Ctx c, float warmChance, float coolChance)
        {
            float r = c.rng.Next();
            if (r < warmChance) return c.pal.LitWarm;
            if (r < warmChance + coolChance) return c.pal.LitCool;
            return c.pal.Glass;
        }

        // ------------------------------------------------------------------ materials (static cache, reset-safe)

        private static readonly Dictionary<string, Material> s_cache = new Dictionary<string, Material>(96);
        private static List<Material> s_owner;
        private static Shader s_lit;
        private static Shader s_glow;

        private static int Q(float v) { return Mathf.RoundToInt(Mathf.Clamp01(v) * 255f); }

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
            // Surface + tiling are part of the cache key: a red brick and a brown brick share one texture but stay
            // separate materials (different _BaseColor); the same colour on two surfaces gets two materials.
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

        private static Palette MakePalette(string theme, int variant, List<Material> owned)
        {
            Palette p = new Palette();
            // Schedule-I palette (docs/team/town-quality-blueprint.md): grounded but readable, no near-black walls.
            // Base = oldtown warm brick #B4553C / #A8503A / #8F4634 with cream #E8DCC0 + tan #D9C39A trim.
            Color cGlass = new Color(0.20f, 0.26f, 0.35f);
            float glassMetal = 0.25f, glassSmooth = 0.90f;
            Color cLt = new Color(0.17f, 0.18f, 0.20f);       // charcoal trim (mullions, frames, lamps)
            Color cRoof = new Color(0.227f, 0.239f, 0.259f); // charcoal roof #3A3D42
            Color cPl = new Color(0.42f, 0.40f, 0.38f);       // concrete plinth
            Color cTrim = new Color(0.910f, 0.863f, 0.753f); // cream #E8DCC0
            Color cAlt = new Color(0.80f, 0.69f, 0.50f);      // tan #D9C39A
            Color cMetal = new Color(0.38f, 0.40f, 0.43f);
            Color cMetalL = new Color(0.62f, 0.65f, 0.68f);
            Color cWood = new Color(0.46f, 0.29f, 0.17f);
            Color cAccent = new Color(0.86f, 0.72f, 0.42f);
            Color cAwA = new Color(0.184f, 0.420f, 0.275f), cAwB = new Color(0.620f, 0.227f, 0.184f), cAwC = new Color(0.180f, 0.361f, 0.525f);
            Color[] walls =
            {
                new Color(0.706f, 0.333f, 0.235f), new Color(0.659f, 0.314f, 0.227f), new Color(0.561f, 0.275f, 0.204f) // oldtown brick
            };
            switch (theme ?? "")
            {
                case "downtown":
                    walls = new[] { new Color(0.78f, 0.71f, 0.58f), new Color(0.706f, 0.333f, 0.235f), new Color(0.66f, 0.63f, 0.58f) };
                    cAlt = new Color(0.84f, 0.74f, 0.56f); cPl = new Color(0.42f, 0.41f, 0.40f); cTrim = new Color(0.92f, 0.88f, 0.78f);
                    cAwA = new Color(0.180f, 0.361f, 0.525f); cAwB = new Color(0.620f, 0.227f, 0.184f); cAccent = new Color(0.88f, 0.74f, 0.44f);
                    break;
                case "motel":
                    walls = new[] { new Color(0.663f, 0.776f, 0.851f), new Color(0.612f, 0.773f, 0.690f), new Color(0.929f, 0.906f, 0.851f) };
                    cAlt = new Color(0.851f, 0.765f, 0.604f); cPl = new Color(0.54f, 0.50f, 0.44f); cTrim = new Color(0.95f, 0.93f, 0.86f);
                    cAwA = new Color(0.85f, 0.42f, 0.30f); cAwB = new Color(0.30f, 0.62f, 0.66f); cAccent = new Color(0.90f, 0.74f, 0.42f);
                    cRoof = new Color(0.30f, 0.27f, 0.25f);
                    break;
                case "waterfront":
                    walls = new[] { new Color(0.44f, 0.54f, 0.58f), new Color(0.62f, 0.45f, 0.34f), new Color(0.52f, 0.60f, 0.62f) };
                    cAlt = new Color(0.68f, 0.62f, 0.52f); cPl = new Color(0.36f, 0.37f, 0.39f); cTrim = new Color(0.86f, 0.82f, 0.72f);
                    cAwA = new Color(0.20f, 0.40f, 0.46f); cAwB = new Color(0.620f, 0.34f, 0.20f);
                    cMetal = new Color(0.36f, 0.44f, 0.48f); cMetalL = new Color(0.56f, 0.64f, 0.67f);
                    break;
                case "industrial":
                    walls = new[] { new Color(0.58f, 0.37f, 0.29f), new Color(0.50f, 0.52f, 0.55f), new Color(0.66f, 0.46f, 0.33f) };
                    cAlt = new Color(0.64f, 0.65f, 0.66f); cPl = new Color(0.38f, 0.38f, 0.39f); cTrim = new Color(0.82f, 0.76f, 0.64f);
                    cAwA = new Color(0.72f, 0.52f, 0.20f); cAwB = new Color(0.40f, 0.44f, 0.48f); cAccent = new Color(0.76f, 0.60f, 0.28f);
                    cMetal = new Color(0.42f, 0.43f, 0.45f); cMetalL = new Color(0.62f, 0.64f, 0.66f);
                    break;
                case "suburb":
                    walls = new[] { new Color(0.74f, 0.80f, 0.74f), new Color(0.85f, 0.76f, 0.62f), new Color(0.72f, 0.80f, 0.86f) };
                    cAlt = new Color(0.90f, 0.88f, 0.82f); cPl = new Color(0.50f, 0.48f, 0.46f); cTrim = new Color(0.95f, 0.93f, 0.88f);
                    cAwA = new Color(0.180f, 0.361f, 0.525f); cAwB = new Color(0.620f, 0.227f, 0.184f);
                    cRoof = new Color(0.29f, 0.27f, 0.27f);
                    break;
                case "financial":
                    walls = new[] { new Color(0.48f, 0.50f, 0.54f), new Color(0.64f, 0.58f, 0.48f), new Color(0.54f, 0.58f, 0.62f) };
                    cAlt = new Color(0.70f, 0.72f, 0.76f); cPl = new Color(0.38f, 0.40f, 0.44f); cTrim = new Color(0.84f, 0.87f, 0.90f);
                    cAwA = new Color(0.18f, 0.40f, 0.50f); cAwB = new Color(0.62f, 0.50f, 0.24f); cAccent = new Color(0.88f, 0.78f, 0.52f);
                    cGlass = new Color(0.22f, 0.28f, 0.38f); glassMetal = 0.35f; glassSmooth = 0.93f;
                    cMetal = new Color(0.50f, 0.55f, 0.61f); cMetalL = new Color(0.68f, 0.73f, 0.78f);
                    cRoof = new Color(0.26f, 0.28f, 0.32f);
                    break;
                default: // "oldtown" (and any unknown theme)
                    break;
            }

            // Facade / roof / timber surfaces come from the shared TownTextureLibrary. Walls take the theme's
            // surface; the tower glass (p.Glass) stays smooth; roof = shingles; plinth = concrete; timber = wood.
            TownSurface wallSurf = SurfaceForTheme(theme);
            float wallTiling = TilingForSurface(wallSurf);
            p.Walls = new Material[walls.Length];
            for (int i = 0; i < walls.Length; i++) p.Walls[i] = Lit(walls[i], 0.02f, 0.24f, owned, wallSurf, wallTiling);
            p.WallAlt = Lit(cAlt, 0.02f, 0.24f, owned, wallSurf, wallTiling);
            p.Plinth = Lit(cPl, 0.02f, 0.20f, owned, TownSurface.Concrete, TilingForSurface(TownSurface.Concrete));
            p.Trim = Lit(cTrim, 0.02f, 0.28f, owned);
            p.Dark = Lit(cLt, 0.35f, 0.38f, owned);
            p.Glass = Lit(cGlass, glassMetal, glassSmooth, owned);
            p.Roof = Lit(cRoof, 0.05f, 0.25f, owned, TownSurface.Shingle, TilingForSurface(TownSurface.Shingle));
            p.RoofMetal = Lit(new Color(0.44f, 0.43f, 0.40f), 0.40f, 0.34f, owned, TownSurface.Corrugated, 3f);
            p.Corr = Lit(cMetalL, 0.45f, 0.36f, owned, TownSurface.Corrugated, 3.5f);
            p.Metal = Lit(cMetal, 0.55f, 0.42f, owned);
            p.MetalLight = Lit(cMetalL, 0.50f, 0.45f, owned);
            p.Wood = Lit(cWood, 0.02f, 0.22f, owned, TownSurface.Wood, TilingForSurface(TownSurface.Wood));
            p.Awning = Lit((variant & 1) == 0 ? cAwA : cAwB, 0.02f, 0.22f, owned);
            p.Awnings = new Material[3];
            p.Awnings[0] = Lit(cAwA, 0.02f, 0.22f, owned); // awning green #2F6B46
            p.Awnings[1] = Lit(cAwB, 0.02f, 0.22f, owned); // awning red #9E3A2F
            p.Awnings[2] = Lit(cAwC, 0.02f, 0.22f, owned); // awning blue #2E5C86
            p.AwningCream = Lit(new Color(0.94f, 0.90f, 0.80f), 0.02f, 0.22f, owned);
            p.Accent = Lit(cAccent, 0.10f, 0.35f, owned);
            p.LitWarm = Glow(new Color(1f, 0.84f, 0.56f), new Color(1.65f, 1.08f, 0.42f), owned);
            p.LitCool = Glow(new Color(0.70f, 0.88f, 1f), new Color(0.55f, 1.05f, 1.40f), owned);
            p.LitShop = Glow(new Color(1f, 0.86f, 0.60f), new Color(1.55f, 1.12f, 0.55f), owned);
            p.Neon = Glow(new Color(1f, 0.55f, 0.22f), new Color(2.40f, 1.00f, 0.26f), owned);
            p.NeonCool = Glow(new Color(0.25f, 0.90f, 1f), new Color(0.30f, 1.20f, 1.40f), owned);
            return p;
        }

        // ------------------------------------------------------------------ primitives (primitives only, colliders opt-in)

        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Object.Destroy(col);
                    else Object.DestroyImmediate(col);
                }
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static GameObject Box(Transform p, string name, Vector3 pos, Vector3 size, Material mat, bool collider = false, Quaternion? rot = null)
        {
            return Part(p, name, PrimitiveType.Cube, pos, size, mat, collider, rot);
        }

        private static GameObject Cyl(Transform p, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null, bool collider = false)
        {
            return Part(p, name, PrimitiveType.Cylinder, pos, scale, mat, collider, rot);
        }

        private static GameObject Sph(Transform p, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            return Part(p, name, PrimitiveType.Sphere, pos, scale, mat, false);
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
            Material wall = Wall(p, c.variant + c.lot.rowIndex);

            // Solid body - the building's BoxCollider covers the full footprint.
            Box(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall, true);

            // Plinth + painted shopfront bulkhead + sill board under the display glass.
            float sillY = y0 + 1.06f;
            const float glassH = 1.98f;
            float glassY = sillY + glassH * 0.5f;
            Box(g, "Plinth", new Vector3(0f, y0 + 0.16f, zf + 0.05f), new Vector3(w + 0.08f, 0.36f, 0.16f), p.Plinth);
            Box(g, "Bulkhead", new Vector3(0f, y0 + 0.64f, zf + 0.05f), new Vector3(w - 0.94f, 0.68f, 0.12f), p.WallAlt);
            Box(g, "ShopSill", new Vector3(0f, sillY - 0.04f, zf + 0.09f), new Vector3(w - 0.86f, 0.10f, 0.22f), p.Trim);

            // Storefront piers (painted pilasters either side of the shopfront).
            for (int s = -1; s <= 1; s += 2)
                Box(g, "Pier" + (s < 0 ? "L" : "R"), new Vector3(s * (w * 0.5f - 0.22f), y0 + gh * 0.5f, zf + 0.09f), new Vector3(0.44f, gh - y0, 0.2f), p.WallAlt);

            // Display zone: one side of the shopfront holds the recessed door, the rest is a 2-3 pane display window.
            float side = ((c.lot.rowIndex & 1) == 0) ? 1f : -1f;
            float doorX = side * (w * 0.5f - 1.20f);
            float dispL = side > 0f ? -(w * 0.5f - 0.50f) : (doorX + 0.90f);
            float dispR = side > 0f ? (doorX - 0.90f) : (w * 0.5f - 0.50f);
            float dispW = Mathf.Max(1.6f, dispR - dispL);
            float dispCx = (dispL + dispR) * 0.5f;
            int panes = Mathf.Clamp(Mathf.RoundToInt(dispW / 2.3f), 2, 3);
            float paneW = dispW / panes;

            // Big display windows: painted surround, glazed panes (mostly bright warm lit at dusk), dark mullions,
            // transom bar and a horizontal rail; one pane stays dark glass so the shop reads as real glazing.
            Box(g, "ShopFrame", new Vector3(dispCx, glassY, zf + 0.04f), new Vector3(dispW + 0.10f, glassH + 0.20f, 0.10f), p.Trim);
            int darkPane = Mathf.Abs(c.variant + c.lot.rowIndex) % panes;
            for (int k = 0; k < panes; k++)
            {
                float px = dispL + paneW * (k + 0.5f);
                float roll = c.rng.Next();
                Material gm = k == darkPane && roll < 0.72f ? p.Glass : (roll < 0.60f ? p.LitShop : (roll < 0.82f ? p.LitCool : p.Glass));
                Box(g, "ShopPane_" + k, new Vector3(px, glassY, zf + 0.08f), new Vector3(paneW - 0.16f, glassH, 0.07f), gm);
                if (k > 0)
                    Box(g, "ShopMullion_" + k, new Vector3(dispL + paneW * k, glassY, zf + 0.105f), new Vector3(0.14f, glassH + 0.04f, 0.09f), p.Dark);
            }
            Box(g, "ShopTransom", new Vector3(dispCx, sillY + glassH + 0.07f, zf + 0.10f), new Vector3(dispW + 0.10f, 0.10f, 0.09f), p.Dark);
            Box(g, "ShopRail", new Vector3(dispCx, sillY + glassH * 0.68f, zf + 0.115f), new Vector3(dispW, 0.06f, 0.05f), p.Dark);

            // Recessed door: painted surround, dark frame, panelled leaf with a lit pane, stone step.
            Box(g, "DoorSurround", new Vector3(doorX, y0 + 1.42f, zf + 0.05f), new Vector3(1.50f, 2.78f, 0.14f), p.Trim);
            Box(g, "DoorFrame", new Vector3(doorX, y0 + 1.36f, zf + 0.09f), new Vector3(1.34f, 2.56f, 0.10f), p.Dark);
            Box(g, "Door", new Vector3(doorX, y0 + 1.22f, zf + 0.11f), new Vector3(1.12f, 2.30f, 0.08f), p.Wood);
            Box(g, "DoorGlass", new Vector3(doorX, y0 + 1.72f, zf + 0.16f), new Vector3(0.74f, 1.04f, 0.05f), p.LitCool);
            Box(g, "DoorStep", new Vector3(doorX, y0 + 0.07f, zf + 0.42f), new Vector3(1.56f, 0.18f, 0.62f), p.Plinth);

            // Fascia: dark frame, contrasting painted board, accent sign board with border, lit sign panel + neon strip.
            float signY = gh - 0.02f;
            Box(g, "FasciaFrame", new Vector3(0f, signY, zf + 0.08f), new Vector3(w + 0.02f, 0.94f, 0.20f), p.Dark);
            Box(g, "Fascia", new Vector3(0f, signY, zf + 0.12f), new Vector3(w - 0.12f, 0.76f, 0.22f), p.WallAlt);
            float signW = Mathf.Min(w * 0.66f, 5.6f);
            Box(g, "SignBoard", new Vector3(0f, signY, zf + 0.25f), new Vector3(signW, 0.58f, 0.08f), p.Accent);
            Box(g, "SignBorderTop", new Vector3(0f, signY + 0.31f, zf + 0.27f), new Vector3(signW + 0.08f, 0.06f, 0.09f), p.Dark);
            Box(g, "SignBorderBottom", new Vector3(0f, signY - 0.31f, zf + 0.27f), new Vector3(signW + 0.08f, 0.06f, 0.09f), p.Dark);
            Box(g, "SignPanel", new Vector3(0f, signY + 0.04f, zf + 0.305f), new Vector3(signW * 0.56f, 0.27f, 0.03f), (c.variant & 1) == 0 ? p.LitShop : p.LitCool);
            Box(g, "SignNeon", new Vector3(0f, signY - 0.21f, zf + 0.31f), new Vector3(signW * 0.84f, 0.055f, 0.04f), (c.variant & 1) == 0 ? p.Neon : p.NeonCool);

            // Two-tone striped cloth awning across the shopfront: palette colour (green / red / blue) + cream stripes.
            if (c.rng.Next() < 0.9f)
            {
                float aw = w - 0.92f;
                Material awnMain = p.Awnings[((c.variant + c.lot.rowIndex) % 3 + 3) % 3];
                int stripes = Mathf.Clamp(Mathf.RoundToInt(aw / 1.45f), 5, 8);
                float sw = aw / stripes;
                float ay = gh - 0.66f, az = zf + 0.62f;
                for (int k = 0; k < stripes; k++)
                {
                    float ax = -aw * 0.5f + sw * (k + 0.5f);
                    Box(g, "AwningTop_" + k, new Vector3(ax, ay, az), new Vector3(sw + 0.015f, 0.09f, 1.24f),
                        (k & 1) == 0 ? awnMain : p.AwningCream, false, Quaternion.Euler(16f, 0f, 0f));
                }
                Box(g, "AwningValance", new Vector3(0f, ay - 0.30f, az + 0.60f), new Vector3(aw + 0.02f, 0.27f, 0.07f), awnMain);
                Box(g, "AwningValanceTrim", new Vector3(0f, ay - 0.455f, az + 0.62f), new Vector3(aw + 0.02f, 0.06f, 0.09f), p.AwningCream);
            }

            // Upper storeys: framed window grid (warm lit panes mixed with dark glass) + sills + lintels.
            int cols = Mathf.Clamp(Mathf.FloorToInt((w - 1.1f) / 3.1f), 2, 3);
            float span = w - 1.1f;
            float step = span / cols;
            float wh = Mathf.Max(1.0f, Mathf.Min(1.75f, upper - 1.25f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                float sillY2 = baseY + 0.62f;
                Box(g, "Sill_" + f, new Vector3(0f, sillY2, zf + 0.06f), new Vector3(w - 0.36f, 0.12f, 0.16f), p.Trim);
                Box(g, "Lintel_" + f, new Vector3(0f, sillY2 + 0.06f + wh + 0.09f, zf + 0.07f), new Vector3(w - 0.36f, 0.14f, 0.18f), p.Trim);
                for (int k = 0; k < cols; k++)
                {
                    float wx = -span * 0.5f + step * (k + 0.5f);
                    float ww = step - 0.5f;
                    float wcy = sillY2 + 0.06f + wh * 0.5f;
                    Material pane = PaneMat(c, 0.48f, 0.14f);
                    // painted surround frame + meeting rail over the pane (reads as a framed sash)
                    Box(g, "WinFrame_" + f + "_" + k, new Vector3(wx, wcy, zf + 0.04f), new Vector3(ww + 0.18f, wh + 0.18f, 0.08f), p.Trim);
                    Box(g, "Win_" + f + "_" + k, new Vector3(wx, wcy, zf + 0.075f), new Vector3(ww, wh, 0.08f), pane);
                    Box(g, "WinSash_" + f + "_" + k, new Vector3(wx, wcy, zf + 0.105f), new Vector3(ww, 0.08f, 0.04f), p.Dark);
                }
            }

            // Corner quoins.
            for (int s = -1; s <= 1; s += 2)
                Box(g, "Quoin" + (s < 0 ? "L" : "R"), new Vector3(s * (w * 0.5f - 0.16f), (top + gh) * 0.5f, zf + 0.04f), new Vector3(0.32f, top - gh, 0.10f), p.WallAlt);

            // Cornice, roof cap, front parapet.
            Box(g, "Cornice", new Vector3(0f, top - 0.2f, 0f), new Vector3(w + 0.4f, 0.34f, d + 0.4f), p.Trim);
            Box(g, "RoofCap", new Vector3(0f, top + 0.05f, 0f), new Vector3(w - 0.14f, 0.10f, d - 0.14f), p.Roof);
            Box(g, "Parapet", new Vector3(0f, top + 0.30f, zf - 0.13f), new Vector3(w + 0.04f, 0.56f, 0.24f), wall);
            Box(g, "ParapetCap", new Vector3(0f, top + 0.60f, zf - 0.13f), new Vector3(w + 0.16f, 0.09f, 0.34f), p.Trim);

            // Rooftop clutter: 2 AC units + vent stack + roof hatch.
            for (int a = 0; a < 2; a++)
            {
                float ax = (a == 0 ? -1f : 1f) * w * (0.18f + 0.06f * a);
                float az = -d * 0.12f + a * d * 0.2f;
                Box(g, "AC_" + a, new Vector3(ax, top + 0.50f, az), new Vector3(1.3f, 0.8f, 0.95f), p.MetalLight);
            }
            Cyl(g, "Vent", new Vector3(w * 0.32f, top + 0.55f, d * 0.14f), new Vector3(0.30f, 0.50f, 0.30f), p.Metal);
            Cyl(g, "VentCap", new Vector3(w * 0.32f, top + 1.08f, d * 0.14f), new Vector3(0.46f, 0.05f, 0.46f), p.Dark);
            Box(g, "RoofHatch", new Vector3(-w * 0.22f, top + 0.26f, d * 0.16f), new Vector3(0.9f, 0.34f, 0.9f), p.Metal);

            // Neon blade sign projecting from the facade (only where the plan asks for neon).
            if (c.lot.hasNeon)
            {
                float nx = (c.lot.rowIndex & 1) == 0 ? -(w * 0.5f - 0.55f) : (w * 0.5f - 0.55f);
                float ny = gh + upper * 0.55f + 0.5f;
                Box(g, "BladeArm", new Vector3(nx, ny + 0.75f, zf + 0.22f), new Vector3(0.10f, 0.10f, 0.5f), p.Dark);
                Box(g, "NeonBlade", new Vector3(nx, ny, zf + 0.56f), new Vector3(0.18f, 1.9f, 0.72f), (c.variant & 1) == 0 ? p.Neon : p.NeonCool);
                Box(g, "BladeRim", new Vector3(nx, ny + 1.02f, zf + 0.56f), new Vector3(0.26f, 0.12f, 0.82f), p.Dark);
                // small square hanging trade sign on a bracket arm above the shopfront
                Box(g, "HangArm", new Vector3(nx, gh - 0.28f, zf + 0.26f), new Vector3(0.08f, 0.08f, 0.46f), p.Dark);
                Box(g, "HangSign", new Vector3(nx, gh - 0.58f, zf + 0.42f), new Vector3(0.56f, 0.56f, 0.07f), p.Accent);
                Box(g, "HangSignRim", new Vector3(nx, gh - 0.58f, zf + 0.40f), new Vector3(0.68f, 0.68f, 0.05f), p.Dark);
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
            Material wall = Wall(p, c.variant * 2 + c.lot.rowIndex + 1);

            Box(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall, true);
            Box(g, "WaterTable", new Vector3(0f, y0 + 0.42f, zf + 0.05f), new Vector3(w + 0.06f, 0.84f, 0.14f), p.Plinth);

            // Painted belt course between the ground and first floor (brighter trim).
            Box(g, "StringCourse", new Vector3(0f, gh - 0.12f, zf + 0.04f), new Vector3(w + 0.04f, 0.16f, 0.12f), p.Trim);

            // Front stoop: landing + 2 steps + cheek walls.
            float doorX = -w * 0.5f + (w < 8.2f ? 1.35f : 1.55f);
            Box(g, "StoopTop", new Vector3(doorX, (0.58f + y0) * 0.5f, zf + 0.56f), new Vector3(2.0f, 0.58f - y0, 1.0f), p.Plinth);
            Box(g, "StoopStep1", new Vector3(doorX, (0.40f + y0) * 0.5f, zf + 1.28f), new Vector3(2.1f, 0.40f - y0, 0.44f), p.Plinth);
            Box(g, "StoopStep2", new Vector3(doorX, (0.20f + y0) * 0.5f, zf + 1.72f), new Vector3(2.1f, 0.20f - y0, 0.44f), p.Plinth);
            Box(g, "StoopCheekL", new Vector3(doorX - 1.02f, 0.36f, zf + 0.90f), new Vector3(0.20f, 0.78f, 1.75f), p.WallAlt);
            Box(g, "StoopCheekR", new Vector3(doorX + 1.02f, 0.36f, zf + 0.90f), new Vector3(0.20f, 0.78f, 1.75f), p.WallAlt);
            for (int s = -1; s <= 1; s += 2)
                Box(g, "StoopNewel" + (s < 0 ? "L" : "R"), new Vector3(doorX + s * 1.02f, 0.86f, zf + 1.70f), new Vector3(0.30f, 0.26f, 0.30f), p.Trim);

            // Door surround + fanlight + porch lamp.
            Box(g, "DoorFrame", new Vector3(doorX, 0.58f + 1.22f, zf + 0.10f), new Vector3(1.36f, 2.44f, 0.16f), p.Trim);
            Box(g, "Door", new Vector3(doorX, 0.58f + 1.12f, zf + 0.16f), new Vector3(1.04f, 2.2f, 0.08f), p.Wood);
            Box(g, "DoorFanlight", new Vector3(doorX, 0.58f + 2.30f, zf + 0.17f), new Vector3(0.90f, 0.20f, 0.05f), p.LitWarm);
            Box(g, "PorchLamp", new Vector3(doorX + 0.86f, 0.58f + 2.26f, zf + 0.14f), new Vector3(0.16f, 0.26f, 0.12f), p.LitWarm);
            Box(g, "DoorTransom", new Vector3(doorX, 0.58f + 2.44f, zf + 0.15f), new Vector3(1.22f, 0.10f, 0.08f), p.Trim);
            Box(g, "HouseNumber", new Vector3(doorX + 0.90f, 0.58f + 1.70f, zf + 0.10f), new Vector3(0.26f, 0.20f, 0.05f), p.Accent);

            // Right of the door: optional 2-storey bay window with a window box, else ground-floor sash windows + planters.
            float bayLeft = doorX + 0.95f;
            float bayRight = w * 0.5f - 0.50f;
            float bayAvail = bayRight - bayLeft;
            float bw = Mathf.Min(bayAvail - 1.4f, 3.6f);
            bool bay = bayAvail >= 3.3f && bw >= 1.7f && c.rng.Next() < 0.55f;
            float bx = (bayLeft + bayRight) * 0.5f;
            if (bay)
            {
                Box(g, "BayBase", new Vector3(bx, 0.30f, zf + 0.34f), new Vector3(bw + 0.16f, 0.64f, 0.72f), p.Plinth);
                float bh0 = gh - 0.95f;
                Box(g, "BayBody_0", new Vector3(bx, 0.62f + bh0 * 0.5f, zf + 0.30f), new Vector3(bw, bh0, 0.60f), p.WallAlt);
                Box(g, "BayGlass_0", new Vector3(bx, 0.62f + bh0 * 0.52f, zf + 0.62f), new Vector3(bw - 0.44f, bh0 - 0.50f, 0.07f), PaneMat(c, 0.52f, 0.12f));
                float bh1 = Mathf.Max(1.2f, upper - 1.05f);
                Box(g, "BayBody_1", new Vector3(bx, gh + 0.55f + bh1 * 0.5f, zf + 0.30f), new Vector3(bw, bh1, 0.60f), p.WallAlt);
                Box(g, "BayGlass_1", new Vector3(bx, gh + 0.55f + bh1 * 0.52f, zf + 0.62f), new Vector3(bw - 0.44f, bh1 - 0.50f, 0.07f), PaneMat(c, 0.52f, 0.12f));
                Box(g, "BayCap", new Vector3(bx, gh + 0.55f + bh1 + 0.10f, zf + 0.34f), new Vector3(bw + 0.22f, 0.18f, 0.80f), p.Trim);
                // window box with greenery on the bay base
                Box(g, "BayPlanter", new Vector3(bx, 0.74f, zf + 0.78f), new Vector3(bw - 0.10f, 0.22f, 0.24f), p.Plinth);
                Box(g, "BayPlanterGreen", new Vector3(bx, 0.89f, zf + 0.78f), new Vector3(bw - 0.24f, 0.12f, 0.18f), p.Awning);
            }
            else if (bayAvail > 1.5f)
            {
                int n = bayAvail >= 4.4f ? 2 : 1;
                float stepx = bayAvail / n;
                for (int k = 0; k < n; k++)
                {
                    float wx = bayLeft + stepx * (k + 0.5f);
                    Box(g, "GroundSill_" + k, new Vector3(wx, 0.58f, zf + 0.06f), new Vector3(1.24f, 0.12f, 0.18f), p.Trim);
                    Box(g, "GroundFrame_" + k, new Vector3(wx, 0.64f + 0.92f, zf + 0.035f), new Vector3(1.22f, 2.02f, 0.07f), p.Trim);
                    Box(g, "GroundWin_" + k, new Vector3(wx, 0.64f + 0.92f, zf + 0.07f), new Vector3(1.04f, 1.84f, 0.08f), PaneMat(c, 0.52f, 0.12f));
                    Box(g, "Planter_" + k, new Vector3(wx, 0.74f, zf + 0.22f), new Vector3(1.12f, 0.22f, 0.26f), p.Plinth);
                    Box(g, "PlanterGreen_" + k, new Vector3(wx, 0.89f, zf + 0.22f), new Vector3(1.00f, 0.12f, 0.20f), p.Awning);
                }
            }

            // Upper storeys: tall sash windows with sill + lintel + optional painted shutters on the first floor.
            bool shutters = c.rng.Next() < 0.62f;
            int cols = Mathf.Clamp(Mathf.FloorToInt((w - 1.0f) / 2.25f), 2, 3);
            float spanU = w - 1.2f;
            float stepU = spanU / cols;
            float whU = Mathf.Max(1.0f, Mathf.Min(1.6f, upper - 1.25f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                for (int k = 0; k < cols; k++)
                {
                    float wx = -spanU * 0.5f + stepU * (k + 0.5f);
                    if (f == 0 && bay && Mathf.Abs(wx - bx) < bw * 0.5f + 0.55f) continue;
                    float wwU = Mathf.Min(stepU - 0.66f, 1.08f);
                    Box(g, "Sill_" + f + "_" + k, new Vector3(wx, baseY + 0.72f, zf + 0.06f), new Vector3(stepU - 0.62f, 0.12f, 0.18f), p.Trim);
                    Box(g, "WinFrame_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.04f), new Vector3(wwU + 0.16f, whU + 0.16f, 0.07f), p.Trim);
                    Box(g, "Win_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.07f), new Vector3(wwU, whU, 0.08f), PaneMat(c, 0.46f, 0.14f));
                    if (f == 0)
                        Box(g, "WinSash_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU * 0.5f, zf + 0.10f), new Vector3(wwU, 0.08f, 0.04f), p.Dark);
                    Box(g, "Lintel_" + f + "_" + k, new Vector3(wx, baseY + 0.78f + whU + 0.12f, zf + 0.06f), new Vector3(Mathf.Min(stepU - 0.54f, 1.24f), 0.12f, 0.16f), p.Trim);
                    if (f == 0 && shutters && (!bay || Mathf.Abs(wx - bx) > bw * 0.5f + 1.08f))
                    {
                        float shx = wwU * 0.5f + 0.29f;
                        Box(g, "ShutterL_" + k, new Vector3(wx - shx, baseY + 0.78f + whU * 0.5f, zf + 0.045f), new Vector3(0.28f, whU + 0.06f, 0.06f), p.Awning);
                        Box(g, "ShutterR_" + k, new Vector3(wx + shx, baseY + 0.78f + whU * 0.5f, zf + 0.045f), new Vector3(0.28f, whU + 0.06f, 0.06f), p.Awning);
                    }
                }
            }

            Box(g, "Cornice", new Vector3(0f, top - 0.14f, 0f), new Vector3(w + 0.42f, 0.32f, d + 0.42f), p.Trim);

            // Roof: pitched (side-gabled, ridge parallel to the street) or flat with parapet.
            bool pitched = c.rng.Next() < 0.6f;
            float ridgeY = top;
            if (pitched)
            {
                const float ang = 27f;
                float half = (d + 0.6f) * 0.5f;
                float rad = ang * Mathf.Deg2Rad;
                float rise = half * Mathf.Tan(rad);
                float slopeLen = half / Mathf.Cos(rad);
                ridgeY = top + rise;
                Box(g, "RoofFront", new Vector3(0f, top + rise * 0.5f, half * 0.5f + 0.02f), new Vector3(w + 0.5f, 0.16f, slopeLen + 0.1f), p.Roof, false, Quaternion.Euler(ang, 0f, 0f));
                Box(g, "RoofBack", new Vector3(0f, top + rise * 0.5f, -half * 0.5f - 0.02f), new Vector3(w + 0.5f, 0.16f, slopeLen + 0.1f), p.Roof, false, Quaternion.Euler(-ang, 0f, 0f));
                Box(g, "RoofRidge", new Vector3(0f, ridgeY + 0.03f, 0f), new Vector3(w + 0.56f, 0.16f, 0.36f), p.Roof);
                // Stepped gable-end fill so the roof reads closed from the side streets.
                for (int s = -1; s <= 1; s += 2)
                {
                    float gx = s * (w * 0.5f - 0.06f);
                    Box(g, "GableA" + s, new Vector3(gx, top + rise * 0.21f, 0f), new Vector3(0.14f, rise * 0.42f, d * 0.5f), wall);
                    Box(g, "GableB" + s, new Vector3(gx, top + rise * 0.545f, 0f), new Vector3(0.14f, rise * 0.25f, d * 0.24f), wall);
                }
            }
            else
            {
                Box(g, "RoofCap", new Vector3(0f, top + 0.05f, 0f), new Vector3(w - 0.12f, 0.10f, d - 0.12f), p.Roof);
                Box(g, "ParapetFront", new Vector3(0f, top + 0.28f, zf - 0.12f), new Vector3(w + 0.06f, 0.52f, 0.22f), p.WallAlt);
                Box(g, "ParapetCap", new Vector3(0f, top + 0.56f, zf - 0.12f), new Vector3(w + 0.20f, 0.09f, 0.34f), p.Trim);
                Box(g, "ParapetBack", new Vector3(0f, top + 0.28f, -zf + 0.12f), new Vector3(w + 0.06f, 0.52f, 0.22f), p.WallAlt);
            }

            // Chimney.
            float chBase = pitched ? ridgeY - 1.2f : top;
            Box(g, "Chimney", new Vector3(w * 0.26f, chBase + 0.9f, -d * 0.14f), new Vector3(0.56f, 2.2f, 0.56f), p.Plinth);
            Box(g, "ChimneyCap", new Vector3(w * 0.26f, chBase + 2.05f, -d * 0.14f), new Vector3(0.68f, 0.14f, 0.68f), p.Trim);
            if (pitched && w >= 7.6f)
            {
                // second stack at the other end of the ridge (wide townhouses only)
                Box(g, "ChimneyB", new Vector3(-w * 0.26f, chBase + 0.72f, d * 0.10f), new Vector3(0.50f, 1.9f, 0.50f), p.Plinth);
                Box(g, "ChimneyCapB", new Vector3(-w * 0.26f, chBase + 1.72f, d * 0.10f), new Vector3(0.62f, 0.12f, 0.62f), p.Trim);
            }

            // Porch canopy on most townhouses.
            if (c.rng.Next() < 0.65f)
            {
                Box(g, "PorchCanopy", new Vector3(doorX, 0.58f + 2.72f, zf + 0.52f), new Vector3(2.0f, 0.10f, 1.1f), p.Roof, false, Quaternion.Euler(12f, 0f, 0f));
                Box(g, "PorchBracketL", new Vector3(doorX - 0.9f, 0.58f + 2.48f, zf + 0.16f), new Vector3(0.08f, 0.34f, 0.08f), p.Trim);
                Box(g, "PorchBracketR", new Vector3(doorX + 0.9f, 0.58f + 2.48f, zf + 0.16f), new Vector3(0.08f, 0.34f, 0.08f), p.Trim);
            }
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
            Material wall = Wall(p, c.variant + c.lot.rowIndex * 2 + 2);

            Box(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall, true);
            Box(g, "Plinth", new Vector3(0f, y0 + 0.45f, zf + 0.05f), new Vector3(w + 0.10f, 0.90f, 0.16f), p.Plinth);
            Box(g, "PlinthCap", new Vector3(0f, y0 + 0.95f, zf + 0.08f), new Vector3(w + 0.18f, 0.10f, 0.24f), p.Trim);
            Box(g, "BaseCourse", new Vector3(0f, gh - 0.05f, 0f), new Vector3(w + 0.22f, 0.26f, d + 0.22f), p.Trim);

            // Entrance: centred canopy + posts + glazed door + step.
            Box(g, "Canopy", new Vector3(0f, gh - 0.62f, zf + 0.85f), new Vector3(3.5f, 0.18f, 1.8f), p.Trim);
            Box(g, "CanopyEdge", new Vector3(0f, gh - 0.76f, zf + 1.72f), new Vector3(3.5f, 0.24f, 0.10f), p.Accent);
            for (int s = -1; s <= 1; s += 2)
                Cyl(g, "CanopyPost" + s, new Vector3(s * 1.55f, (y0 + gh - 0.72f) * 0.5f, zf + 1.56f), new Vector3(0.14f, (gh - 0.72f - y0) * 0.5f, 0.14f), p.Dark);
            Box(g, "DoorFrame", new Vector3(0f, y0 + 1.32f, zf + 0.08f), new Vector3(2.0f, 2.56f, 0.16f), p.Trim);
            Box(g, "DoorGlass", new Vector3(0f, y0 + 1.26f, zf + 0.15f), new Vector3(1.56f, 2.3f, 0.06f), p.LitShop);
            Box(g, "DoorMullion", new Vector3(0f, y0 + 1.26f, zf + 0.19f), new Vector3(0.10f, 2.3f, 0.05f), p.Dark);
            Box(g, "EntryStep", new Vector3(0f, y0 + 0.10f, zf + 0.50f), new Vector3(2.8f, 0.24f, 0.9f), p.Plinth);
            // address lintel band over the entrance (under the canopy) with a dark numeral plate
            Box(g, "AddressLintel", new Vector3(0f, y0 + 2.74f, zf + 0.10f), new Vector3(2.3f, 0.26f, 0.14f), p.Accent);
            Box(g, "AddressPlate", new Vector3(0f, y0 + 2.74f, zf + 0.19f), new Vector3(1.1f, 0.16f, 0.04f), p.Dark);

            // Ground-floor lobby windows flanking the entrance (bright lobby glass).
            float sideW = w * 0.5f - 1.35f;
            int gcols = 1;
            if (sideW > 1.6f)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int k = 0; k < gcols; k++)
                    {
                        float wx = s * (1.35f + sideW * (k + 0.5f) / gcols);
                        float ww = Mathf.Min(sideW / gcols - 0.75f, 1.45f);
                        if (ww < 0.5f) continue;
                        Box(g, "GroundSill_" + s + "_" + k, new Vector3(wx, y0 + 0.95f, zf + 0.06f), new Vector3(ww + 0.24f, 0.12f, 0.16f), p.Trim);
                        Box(g, "GroundFrame_" + s + "_" + k, new Vector3(wx, y0 + 1.05f + 0.72f, zf + 0.035f), new Vector3(ww + 0.16f, 1.60f, 0.07f), p.Trim);
                        Box(g, "GroundWin_" + s + "_" + k, new Vector3(wx, y0 + 1.05f + 0.72f, zf + 0.07f), new Vector3(ww, 1.44f, 0.08f), PaneMat(c, 0.52f, 0.14f));
                    }
                }
            }

            // Upper storeys: framed window grid every floor (sill band + trim frames + lit/dark panes).
            const int cols = 3;
            float span = w - 1.3f;
            float step = span / cols;
            float wh = Mathf.Max(1.05f, Mathf.Min(1.65f, upper - 1.35f));
            for (int f = 0; f < stories - 1; f++)
            {
                float baseY = gh + f * upper;
                Box(g, "SillBand_" + f, new Vector3(0f, baseY + 0.86f, zf + 0.06f), new Vector3(w - 0.5f, 0.13f, 0.18f), p.Trim);
                for (int k = 0; k < cols; k++)
                {
                    float wx = -span * 0.5f + step * (k + 0.5f);
                    float wwA = Mathf.Min(step - 0.62f, 1.95f);
                    // painted trim surround behind each pane: the window grid reads as framed openings, not flat decals
                    Box(g, "WinFrame_" + f + "_" + k, new Vector3(wx, baseY + 0.93f + wh * 0.5f, zf + 0.035f), new Vector3(wwA + 0.18f, wh + 0.18f, 0.07f), p.Trim);
                    Box(g, "Win_" + f + "_" + k, new Vector3(wx, baseY + 0.93f + wh * 0.5f, zf + 0.07f), new Vector3(wwA, wh, 0.08f), PaneMat(c, 0.46f, 0.13f));
                }
            }

            // Corner pilasters + one mid belt course at a storey line.
            for (int s = -1; s <= 1; s += 2)
                Box(g, "Pilaster" + s, new Vector3(s * (w * 0.5f - 0.20f), (top + gh) * 0.5f, zf + 0.05f), new Vector3(0.42f, top - gh, 0.14f), p.WallAlt);
            int midFloor = (stories - 1) / 2;
            if (midFloor >= 1 && midFloor < stories - 1)
                Box(g, "Belt", new Vector3(0f, gh + midFloor * upper, 0f), new Vector3(w + 0.30f, 0.20f, d + 0.30f), p.Trim);
            // second string course on tall blocks (one floor below the cornice line)
            if (stories >= 6)
                Box(g, "BeltTop", new Vector3(0f, gh + (stories - 2) * upper, 0f), new Vector3(w + 0.24f, 0.16f, d + 0.24f), p.Trim);

            // Cornice, roof cap, parapets.
            Box(g, "Cornice", new Vector3(0f, top - 0.20f, 0f), new Vector3(w + 0.46f, 0.36f, d + 0.46f), p.Trim);
            Box(g, "RoofCap", new Vector3(0f, top + 0.06f, 0f), new Vector3(w - 0.14f, 0.12f, d - 0.14f), p.Roof);
            Box(g, "ParapetFront", new Vector3(0f, top + 0.30f, zf - 0.13f), new Vector3(w + 0.04f, 0.56f, 0.24f), wall);
            Box(g, "ParapetCap", new Vector3(0f, top + 0.60f, zf - 0.13f), new Vector3(w + 0.18f, 0.09f, 0.34f), p.Trim);
            Box(g, "ParapetBack", new Vector3(0f, top + 0.30f, -zf + 0.13f), new Vector3(w + 0.04f, 0.56f, 0.24f), wall);
            Box(g, "ParapetCapBack", new Vector3(0f, top + 0.60f, -zf + 0.13f), new Vector3(w + 0.18f, 0.09f, 0.34f), p.Trim);

            // Rooftop: water tank on a stand, mechanical penthouse + louver, 2 AC units, vent.
            float tx = -w * 0.20f, tz = -d * 0.14f;
            Box(g, "TankStand", new Vector3(tx, top + 0.40f, tz), new Vector3(2.2f, 0.6f, 2.2f), p.Dark);
            Cyl(g, "Tank", new Vector3(tx, top + 1.65f, tz), new Vector3(2.0f, 0.95f, 2.0f), p.Wood);
            Cyl(g, "TankRoof", new Vector3(tx, top + 2.66f, tz), new Vector3(2.16f, 0.12f, 2.16f), p.Dark);
            Box(g, "MechPenthouse", new Vector3(w * 0.02f, top + 0.70f, -d * 0.24f), new Vector3(1.8f, 1.3f, 1.5f), p.Metal);
            Box(g, "MechLouver", new Vector3(w * 0.02f, top + 0.74f, -d * 0.24f + 0.78f), new Vector3(1.3f, 0.5f, 0.06f), p.Dark);
            for (int a = 0; a < 2; a++)
            {
                float ax = w * (0.16f + 0.16f * a), az = -d * 0.10f + a * d * 0.22f;
                Box(g, "AC_" + a, new Vector3(ax, top + 0.50f, az), new Vector3(1.5f, 0.8f, 1.05f), p.MetalLight);
            }
            Cyl(g, "VentA", new Vector3(w * 0.05f, top + 0.55f, d * 0.16f), new Vector3(0.34f, 0.50f, 0.34f), p.Metal);
            Cyl(g, "VentACap", new Vector3(w * 0.05f, top + 1.08f, d * 0.16f), new Vector3(0.50f, 0.05f, 0.50f), p.Dark);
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
            Material wall = Wall(p, c.variant + 2);
            Material glass = p.Glass;

            // Podium: full lot footprint, solid collider.
            Box(g, "Podium", new Vector3(0f, (podiumH + y0) * 0.5f, 0f), new Vector3(w, podiumH - y0, d), wall, true);
            Box(g, "PodiumCornice", new Vector3(0f, podiumH - 0.12f, 0f), new Vector3(w + 0.5f, 0.36f, d + 0.5f), p.Trim);
            Box(g, "PodiumBase", new Vector3(0f, y0 + 0.35f, zf + 0.05f), new Vector3(w + 0.08f, 0.70f, 0.16f), p.Plinth);

            // Lobby: bright lit glazing + mullions, door, canopy + posts, sign strip, shop bays left/right.
            float lobbyW = Mathf.Min(w * 0.46f, 7.6f);
            Box(g, "LobbyGlass", new Vector3(0f, 2.05f, zf + 0.05f), new Vector3(lobbyW, 2.7f, 0.10f), p.LitShop);
            for (int k = -1; k <= 1; k += 2)
                Box(g, "LobbyMull_" + k, new Vector3(k * lobbyW * 0.18f, 2.05f, zf + 0.10f), new Vector3(0.12f, 2.7f, 0.08f), p.Dark);
            Box(g, "LobbyDoor", new Vector3(0f, 1.42f, zf + 0.14f), new Vector3(2.1f, 2.44f, 0.08f), p.Glass);
            Box(g, "LobbyDoorFrame", new Vector3(0f, 2.72f, zf + 0.14f), new Vector3(2.4f, 0.14f, 0.12f), p.Dark);
            float canopyW = Mathf.Min(w * 0.5f, 8.2f);
            Box(g, "LobbyCanopy", new Vector3(0f, 3.62f, zf + 1.0f), new Vector3(canopyW, 0.22f, 2.0f), p.MetalLight);
            for (int s = -1; s <= 1; s += 2)
                Cyl(g, "CanopyPost" + s, new Vector3(s * canopyW * 0.42f, (y0 + 3.5f) * 0.5f, zf + 1.8f), new Vector3(0.16f, (3.5f - y0) * 0.5f, 0.16f), p.Dark);
            Box(g, "LobbySign", new Vector3(0f, podiumH - 0.72f, zf + 0.10f), new Vector3(Mathf.Min(w * 0.34f, 5.2f), 0.34f, 0.10f), p.Accent);
            Box(g, "LobbySignGlow", new Vector3(0f, podiumH - 0.72f, zf + 0.16f), new Vector3(Mathf.Min(w * 0.34f, 5.2f) * 0.72f, 0.14f, 0.04f), p.LitWarm);
            for (int s = -1; s <= 1; s += 2)
            {
                float px = s * (w * 0.5f - 2.3f);
                Box(g, "PodiumBayFrame_" + s, new Vector3(px, 2.0f, zf + 0.035f), new Vector3(3.02f, 2.5f, 0.07f), p.Dark);
                Box(g, "PodiumBay_" + s, new Vector3(px, 2.0f, zf + 0.07f), new Vector3(2.8f, 2.3f, 0.08f), PaneMat(c, 0.62f, 0.20f));
                Box(g, "PodiumBaySill_" + s, new Vector3(px, 0.76f, zf + 0.09f), new Vector3(3.0f, 0.16f, 0.16f), p.Dark);
                Box(g, "PodiumBayAwning_" + s, new Vector3(px, 3.34f, zf + 0.38f), new Vector3(3.06f, 0.12f, 0.70f), p.Awning, false, Quaternion.Euler(14f, 0f, 0f));
            }

            // Curtain-wall shaft: 1-3 tiers with setbacks (lit-window pattern per floor, spandrel bands, mullions).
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
                Box(g, "Shaft_" + t, new Vector3(0f, (tierBase + tierTop) * 0.5f, 0f), new Vector3(tw, th, td), glass, true);
                if (t > 0)
                    Box(g, "SetbackLedge_" + t, new Vector3(0f, tierBase + 0.12f, 0f), new Vector3(tw + 1.5f, 0.24f, td + 1.5f), p.Metal);
                Box(g, "TierLedge_" + t, new Vector3(0f, tierTop - 0.10f, 0f), new Vector3(tw + 0.34f, 0.20f, td + 0.34f), p.MetalLight);

                int floors = Mathf.Max(1, Mathf.RoundToInt(th / floorH));
                float fh = th / floors;
                float lz = td * 0.5f + 0.05f;
                int cols = 4;
                float colW = (tw - 0.8f) / cols;
                for (int f = 0; f < floors; f++)
                {
                    float fy = tierBase + f * fh;
                    Box(g, "Spandrel_" + t + "_" + f, new Vector3(0f, fy + fh - 0.32f, 0f), new Vector3(tw + 0.10f, 0.64f, td + 0.10f), p.Metal);
                    int lit = c.rng.Next() < 0.82f ? (c.rng.Next() < 0.34f ? 2 : 1) : 0;
                    float glazing = fh - 0.72f;
                    for (int k = 0; k < lit; k++)
                    {
                        int col = c.rng.Range(0, cols);
                        float cx = -(tw - 0.8f) * 0.5f + colW * (col + 0.5f);
                        Material lm = c.rng.Next() < 0.72f ? p.LitWarm : p.LitCool;
                        Box(g, "Lit_" + t + "_" + f + "_" + k, new Vector3(cx, fy + glazing * 0.5f + 0.02f, lz), new Vector3(colW * 0.78f, glazing * 0.9f, 0.06f), lm);
                    }
                }
                for (int k = 0; k < 2; k++)
                {
                    float mx = -tw * 0.25f + tw * 0.5f * k;
                    Box(g, "Mullion_" + t + "_" + k, new Vector3(mx, (tierBase + tierTop) * 0.5f, lz + 0.03f), new Vector3(0.14f, th, 0.14f), p.Metal);
                }
                Box(g, "CornerPostL_" + t, new Vector3(-tw * 0.5f - 0.01f, (tierBase + tierTop) * 0.5f, lz), new Vector3(0.34f, th, 0.20f), p.MetalLight);
                Box(g, "CornerPostR_" + t, new Vector3(tw * 0.5f + 0.01f, (tierBase + tierTop) * 0.5f, lz), new Vector3(0.34f, th, 0.20f), p.MetalLight);
            }

            // Crown, fin, antenna mast + aviation beacon.
            float cw2 = sw - (tiers - 1) * 1.5f;
            float cd2 = sd - (tiers - 1) * 1.5f;
            Box(g, "Crown", new Vector3(0f, shaftTop + 0.45f, 0f), new Vector3(cw2 * 0.86f, 0.90f, cd2 * 0.86f), p.Metal);
            Box(g, "CrownCap", new Vector3(0f, shaftTop + 0.95f, 0f), new Vector3(cw2 * 0.90f, 0.16f, cd2 * 0.90f), p.MetalLight);
            Box(g, "CrownFin", new Vector3(0f, top + 0.35f, 0f), new Vector3(cw2 * 0.42f, 0.50f, cd2 * 0.42f), p.WallAlt);
            // mechanical penthouse + louver on the crown, offset from the mast so the two never intersect
            Box(g, "MechPenthouse", new Vector3(cw2 * 0.30f, shaftTop + 1.42f, -cd2 * 0.10f), new Vector3(cw2 * 0.22f, 1.55f, cd2 * 0.30f), p.Metal);
            Box(g, "MechLouver", new Vector3(cw2 * 0.30f, shaftTop + 1.50f, -cd2 * 0.10f + cd2 * 0.15f + 0.03f), new Vector3(cw2 * 0.16f, 0.5f, 0.06f), p.Dark);
            Cyl(g, "AntennaMast", new Vector3(0f, top + 1.40f, -cd2 * 0.18f), new Vector3(0.50f, 0.90f, 0.50f), p.Dark);
            Cyl(g, "Antenna", new Vector3(0f, top + 3.00f, -cd2 * 0.18f), new Vector3(0.18f, 2.40f, 0.18f), p.Metal);
            Sph(g, "Beacon", new Vector3(0f, top + 5.55f, -cd2 * 0.18f), new Vector3(0.50f, 0.50f, 0.50f), p.Neon);
        }

        // ------------------------------------------------------------------ Warehouse (1-3 storeys)

        private static void BuildWarehouse(Ctx c)
        {
            Palette p = c.pal;
            Transform g = c.g;
            float y0 = c.y0, w = c.w, d = c.d, zf = d * 0.5f;
            float top = Mathf.Clamp(c.lot.height - 1.8f, 4.4f, 9.2f);
            bool brick = ((c.variant + c.lot.rowIndex) & 1) == 0;
            // Corrugated sheds use the ribbed corrugated-metal surface material; brick sheds use the brick wall.
            Material wall = brick ? p.Walls[0] : p.Corr;
            Material rib = brick ? p.WallAlt : p.MetalLight;

            Box(g, "Body", new Vector3(0f, (top + y0) * 0.5f, 0f), new Vector3(w, top - y0, d), wall, true);
            Box(g, "Plinth", new Vector3(0f, y0 + 0.42f, 0f), new Vector3(w + 0.12f, 0.84f, d + 0.12f), p.Plinth);
            // brick base band on the street face (every shed gets a masonry base under the corrugated / brick body)
            Box(g, "BrickBase", new Vector3(0f, y0 + 0.46f, zf + 0.08f), new Vector3(w - 0.16f, 0.76f, 0.07f), p.Walls[0]);

            // Facade ribs (brick pilasters / corrugated ribs).
            int ribs = Mathf.Clamp(Mathf.RoundToInt(w / 3.6f), 4, 6);
            float rh = top - 0.95f - y0;
            for (int k = 0; k < ribs; k++)
            {
                float rx = -w * 0.5f + w * (k + 0.5f) / ribs;
                Box(g, "Rib_" + k, new Vector3(rx, y0 + 0.85f + rh * 0.5f, zf + 0.05f), new Vector3(0.18f, rh, 0.10f), rib);
            }

            // Roll-up loading doors (2, or 3 on wide sheds) with header beams, jambs and a hazard stripe.
            int doors = w >= 24f ? 3 : 2;
            float doorW = 3.6f;
            float doorH = Mathf.Clamp(top - 2.9f, 2.2f, 3.9f);
            float doorBottom = y0 + 0.10f;
            float mainX = 0f;
            for (int k = 0; k < doors; k++)
            {
                float dx = -w * 0.5f + w * (k + 0.5f) / doors;
                if (k == 0) mainX = dx;
                Box(g, "RollDoor_" + k, new Vector3(dx, doorBottom + doorH * 0.5f, zf + 0.08f), new Vector3(doorW, doorH, 0.12f), p.MetalLight);
                Box(g, "RollDoorSlatA_" + k, new Vector3(dx, doorBottom + doorH * 0.36f, zf + 0.15f), new Vector3(doorW - 0.1f, 0.10f, 0.05f), p.Metal);
                Box(g, "HazardStripe_" + k, new Vector3(dx, doorBottom + 0.16f, zf + 0.15f), new Vector3(doorW - 0.1f, 0.14f, 0.05f), p.Accent);
                Box(g, "RollDoorHeader_" + k, new Vector3(dx, doorBottom + doorH + 0.22f, zf + 0.14f), new Vector3(doorW + 0.5f, 0.42f, 0.26f), p.Dark);
                Box(g, "RollDoorJambL_" + k, new Vector3(dx - doorW * 0.5f - 0.12f, doorBottom + doorH * 0.5f, zf + 0.10f), new Vector3(0.24f, doorH + 0.10f, 0.20f), p.Dark);
                Box(g, "RollDoorJambR_" + k, new Vector3(dx + doorW * 0.5f + 0.12f, doorBottom + doorH * 0.5f, zf + 0.10f), new Vector3(0.24f, doorH + 0.10f, 0.20f), p.Dark);
            }
            float doorTop = doorBottom + doorH;

            // Loading dock + bumpers in front of the main door.
            Box(g, "Dock", new Vector3(mainX, y0 + 0.50f, zf + 0.80f), new Vector3(4.2f, 1.0f, 1.6f), p.Plinth);
            for (int s = -1; s <= 1; s += 2)
                Box(g, "DockBumper" + s, new Vector3(mainX + s * 1.8f, y0 + 0.70f, zf + 1.62f), new Vector3(0.30f, 0.50f, 0.14f), p.Dark);
            Box(g, "DockStep", new Vector3(mainX - 2.75f, y0 + 0.17f, zf + 0.80f), new Vector3(1.2f, 0.38f, 1.4f), p.Plinth);

            // Clerestory strip windows in a dark continuous frame band.
            Box(g, "ClerestoryBand", new Vector3(0f, top - 1.05f, zf + 0.03f), new Vector3(w - 0.3f, 1.02f, 0.05f), p.Dark);
            int nBays = Mathf.Clamp(Mathf.RoundToInt(w / 5.6f), 3, 5);
            for (int k = 0; k < nBays; k++)
            {
                float bx = -w * 0.5f + w * (k + 0.5f) / nBays;
                Box(g, "Clerestory_" + k, new Vector3(bx, top - 1.05f, zf + 0.05f), new Vector3(Mathf.Min(w / nBays - 1.5f, 2.4f), 0.80f, 0.10f), PaneMat(c, 0.30f, 0.42f));
            }

            // Eave + sawtooth roof (each tooth: glazed riser at the front high edge + slope falling back).
            Box(g, "Eave", new Vector3(0f, top - 0.04f, 0f), new Vector3(w + 0.24f, 0.18f, d + 0.24f), p.Dark);
            int teeth = Mathf.Clamp(Mathf.RoundToInt(w / 7.2f), 3, 4);
            float tw = w / teeth;
            const float rise = 1.9f;
            float angSaw = Mathf.Atan2(rise, d) * Mathf.Rad2Deg;
            float slope = Mathf.Sqrt(d * d + rise * rise);
            float sawY = top + 0.05f;
            for (int k = 0; k < teeth; k++)
            {
                float tx = -w * 0.5f + tw * (k + 0.5f);
                Box(g, "SawRiser_" + k, new Vector3(tx, sawY + rise * 0.5f, zf - 0.08f), new Vector3(tw - 0.12f, rise, 0.12f), PaneMat(c, 0.20f, 0.55f));
                Box(g, "SawSlope_" + k, new Vector3(tx, sawY + rise * 0.5f, 0f), new Vector3(tw - 0.06f, 0.13f, slope), p.RoofMetal, false, Quaternion.Euler(-angSaw, 0f, 0f));
                Box(g, "SawRidge_" + k, new Vector3(tx, sawY + rise + 0.05f, zf - 0.08f), new Vector3(tw - 0.04f, 0.12f, 0.22f), p.Dark);
            }

            // Roof vents + smokestack + header lamp + downpipes + optional neon strip.
            for (int v = 0; v < 2; v++)
            {
                float vx = (v == 0 ? -0.28f : 0.02f) * w;
                float vz = -d * 0.26f;
                float vy = sawY + rise * 0.24f;
                Cyl(g, "Vent_" + v, new Vector3(vx, vy + 0.55f, vz), new Vector3(0.36f, 0.60f, 0.36f), p.Metal);
            }
            float sx = w * 0.34f, sz = -d * 0.30f, sy = sawY + rise * 0.20f;
            Cyl(g, "Stack", new Vector3(sx, sy + 2.0f, sz), new Vector3(0.95f, 2.0f, 0.95f), p.Walls[0]);
            Cyl(g, "StackBandA", new Vector3(sx, sy + 2.9f, sz), new Vector3(1.05f, 0.14f, 1.05f), p.Dark);
            Cyl(g, "StackBandB", new Vector3(sx, sy + 3.55f, sz), new Vector3(1.05f, 0.14f, 1.05f), p.Dark);
            Cyl(g, "StackCap", new Vector3(sx, sy + 4.08f, sz), new Vector3(1.14f, 0.10f, 1.14f), p.Dark);
            Box(g, "DockLamp", new Vector3(mainX, doorTop + 0.22f, zf + 0.30f), new Vector3(0.40f, 0.16f, 0.16f), p.LitWarm);
            for (int s = -1; s <= 1; s += 2)
                Box(g, "Downpipe" + (s < 0 ? "L" : "R"), new Vector3(s * (w * 0.5f - 0.16f), (top + y0) * 0.5f, zf + 0.11f), new Vector3(0.12f, Mathf.Max(1f, top - y0 - 0.2f), 0.10f), p.Dark);
            if (c.lot.hasNeon)
                Box(g, "NeonStrip", new Vector3(mainX, doorTop + 0.64f, zf + 0.2f), new Vector3(2.6f, 0.16f, 0.08f), (c.variant & 1) == 0 ? p.Neon : p.NeonCool);
        }
    }
}
