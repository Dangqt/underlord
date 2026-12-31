using System;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>Procedural tiling surface textures for the towns (no texture assets on disk).</summary>
    public enum TownSurface
    {
        Brick, Stone, Stucco, Siding, Shingle, Corrugated, Concrete, Asphalt, Sidewalk, Grass, Dirt, Wood
    }

    /// <summary>
    /// Shared procedural texture library (round 3 "clean look, simplified colours" + normal-map depth pass).
    /// Generates 256 x 256 deterministic, luminance-only (r = g = b) tiling albedo textures AND matching
    /// tangent-space normal maps at runtime from the same periodic height-field layout. The round-3 pass
    /// keeps each surface's readable structure but removes cracks, bright chips, patches, pebbles, grain speckle and
    /// heavy per-pixel noise, cutting the luminance contrast (standard deviation) to about half of the round-2 set:
    ///   Brick      clean running-bond courses (8 courses x 4 bricks), soft 2 px mortar bed, quiet per-brick tone
    ///   Stone      subtle ashlar blocks (4 rows x 4 blocks, staggered offsets), soft joints + gentle mottle
    ///   Stucco     very gentle plaster mottle (three smooth noise octaves, no speckle)
    ///   Siding     clean clapboard (8 boards): soft lap shadow line, gentle board gradient, faint grain
    ///   Shingle    soft overlapping roof rows (8 courses x 8 tabs, half-tab offset): soft lap shadow, quiet tabs
    ///   Corrugated clean vertical ribs (16 per tile): broad sinusoidal crest / valley, faint streaks, no highlights
    ///   Concrete   smooth poured slabs (2 x 2 per tile): faint seams, quiet per-slab tone, soft blotch
    ///   Asphalt    fine low-contrast aggregate speckle + slow evenness drift (no chips, patches or cracks)
    ///   Sidewalk   clean jointed slabs (2 x 2 per tile): faint joints, soft bevels, quiet slab tone
    ///   Grass      soft mottle (three smooth noise octaves, no blade streaks)
    ///   Dirt       soft packed earth (three smooth noise octaves, no pebbles or pits)
    ///   Wood       soft horizontal planks (8 planks): soft 2 px gaps, gentle shade, long quiet grain streaks
    ///
    /// Normal maps ("depth without geometry"): each surface also builds a periodic, deterministic height field
    /// h(x, y) mirroring the albedo layout (brick mortar grooves + chamfer, stone bevelled joints + per-block
    /// pillow, stucco undulation, siding clapboard lap slope + crisp overlap step, shingle course steps + raised
    /// tab centres, corrugated sinusoidal ribs, concrete slab seams + faint trowel undulation, asphalt aggregate
    /// grain, sidewalk joint grooves + bevel + micro grain, grass clumps, dirt lumps, wood plank gaps + plank
    /// convexity + long grain ridges). The tangent-space normal map is the wrapped central-difference gradient:
    ///   dh/dx = (h(x+1,y) - h(x-1,y)) / 2,  dh/dy = (h(x,y+1) - h(x,y-1)) / 2   (indices wrap mod Size)
    ///   n = normalise(-dh/dx * str, -dh/dy * str, 1),  pixel = 0.5 + 0.5 * n  (alpha 1)
    /// where str = NormalGain[surface] (per-surface slope strength; the _BumpScale strength table is applied on the material).
    /// Because the height field is periodic and the gradient wraps, normal maps tile seamlessly and line up
    /// with the albedo texels exactly (same 256 px lattice, same Repeat/bilinear setup).
    ///
    /// Procedural noise pass (2026-12-31, "soft matte painterly" look): every surface adds low-contrast procedural
    /// noise weathering on top of its layout - tileable multi-octave value-noise fBm patches (Fbm) for gentle tonal
    /// variation / rain streaks / moss patches, a tileable Worley cellular edge mask (WorleyEdge / AsphaltCrack) for
    /// soft hairline cracks in asphalt, concrete and sidewalk (in both the albedo and the height field, so the normal
    /// map grooves line up), wider per-brick / per-block / per-tab / per-plank tone variety and broader grass / dirt /
    /// stucco octaves. All of it is deterministic integer-hash noise (no UnityEngine.Random), tiles seamlessly and stays
    /// within the target-mean affine normalisation (quiet, never gritty).
    ///
    /// Textures are cached per surface (two arrays indexed by TownSurface, no per-call allocations), created once,
    /// 256 x 256 RGBA32 with a full mip chain, wrap Repeat, bilinear filtering, HideFlags.HideAndDontSave
    /// (normal maps are created linear: true). Every albedo surface is normalised at build time to a fixed target
    /// mean luminance in [0.86, 0.92] (inside the 0.82..0.95 budget) so material _BaseColor tints stay predictable;
    /// albedos are pure grey so the colour always comes from the material's _BaseColor / _Color.
    ///
    /// Usage: create the material as usual (Lit + _BaseColor) and call
    ///   TownTextureLibrary.Apply(material, TownSurface.Brick, 1.5f);
    /// This sets _BaseMap / _MainTex (+ tiling), and when the material has _BumpMap also _BumpMap, its tiling,
    /// _BumpScale (per-surface strength) and the _NORMALMAP keyword. Tiling is in texture repeats per UV unit
    /// (scale by face size / ~2.5 m for bricks, / ~3 m for asphalt, etc.).
    /// Deterministic: a fixed integer hash, never UnityEngine.Random.
    /// </summary>
    public static class TownTextureLibrary
    {
        public const int Size = 256;
        public const int SurfaceCount = 12;

        /// <summary>Per-surface slope gain baked into the normal maps (index = TownSurface):
        /// nx = -dh/dx * NormalGain, ny = -dh/dy * NormalGain. Tuned so each height field lands on a healthy
        /// decoded mean nz (corrugated strongest ~0.87, stucco gentlest ~0.96, average ~0.92).</summary>
        private static readonly float[] NormalGain =
        {
            1.27f, // Brick
            1.57f, // Stone
            6.50f, // Stucco
            3.00f, // Siding
            2.80f, // Shingle
            1.04f, // Corrugated
            4.80f, // Concrete
            0.91f, // Asphalt
            1.60f, // Sidewalk
            5.40f, // Grass
            8.80f, // Dirt
            1.28f  // Wood
        };

        /// <summary>Mean luminance each surface is normalised to at build time (all inside 0.82..0.95).</summary>
        private static readonly float[] TargetMean =
        {
            0.88f, // Brick
            0.88f, // Stone
            0.92f, // Stucco
            0.90f, // Siding
            0.87f, // Shingle
            0.90f, // Corrugated
            0.89f, // Concrete
            0.90f, // Asphalt
            0.90f, // Sidewalk
            0.87f, // Grass
            0.87f, // Dirt
            0.88f  // Wood
        };

        /// <summary>Per-surface _BumpScale strength (index = TownSurface): corrugated strongest, stucco gentlest.</summary>
        public static readonly float[] BumpScales =
        {
            0.85f, // Brick
            0.85f, // Stone
            0.35f, // Stucco
            0.95f, // Siding
            1.05f, // Shingle
            1.35f, // Corrugated
            0.55f, // Concrete
            0.50f, // Asphalt
            0.65f, // Sidewalk
            0.50f, // Grass
            0.50f, // Dirt
            0.75f  // Wood
        };

        private static readonly Texture2D[] Cache = new Texture2D[SurfaceCount];
        private static readonly Texture2D[] NormalCache = new Texture2D[SurfaceCount];

        /// <summary>Cached tiling albedo texture for a surface (created on first use). Null only if Unity refuses texture creation.</summary>
        public static Texture2D Get(TownSurface surface)
        {
            int index = (int)surface;
            if (index < 0 || index >= SurfaceCount) return null;
            Texture2D tex = Cache[index];
            if (tex != null) return tex;
            tex = Build(surface);
            Cache[index] = tex;
            return tex;
        }

        /// <summary>Per-surface bump strength for _BumpScale (1 when the surface index is out of range).</summary>
        public static float BumpScaleFor(TownSurface surface)
        {
            int index = (int)surface;
            if (index < 0 || index >= BumpScales.Length) return 1f;
            return BumpScales[index];
        }

        /// <summary>Cached tangent-space normal map for a surface (created on first use, same lifecycle as Get).</summary>
        public static Texture2D GetNormal(TownSurface surface)
        {
            int index = (int)surface;
            if (index < 0 || index >= SurfaceCount) return null;
            Texture2D tex = NormalCache[index];
            if (tex != null) return tex;
            tex = BuildNormal(surface);
            NormalCache[index] = tex;
            return tex;
        }

        /// <summary>
        /// Applies the surface's tiling albedo to a material's main texture slot (URP _BaseMap or legacy _MainTex)
        /// and its tiling scale, then - when the material has a _BumpMap property - also applies the matching
        /// tangent-space normal map (+ tiling, _BumpScale strength, _NORMALMAP keyword). Leaves _BaseColor untouched.
        /// Null-safe; never throws. Materials without _BumpMap keep the albedo-only path.
        /// </summary>
        public static void Apply(Material material, TownSurface surface, float tiling = 1f)
        {
            if (material == null) return;
            Texture2D tex = Get(surface);
            if (tex == null) return;
            float t = tiling > 0f && !float.IsNaN(tiling) && !float.IsInfinity(tiling) ? tiling : 1f;
            Vector2 scale = new Vector2(t, t);
            try
            {
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", tex);
                    material.SetTextureScale("_BaseMap", scale);
                }
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", tex);
                    material.SetTextureScale("_MainTex", scale);
                }
            }
            catch (Exception)
            {
                // material without a main texture property: ignore
            }
            try
            {
                if (!material.HasProperty("_BumpMap")) return;
                Texture2D normal = GetNormal(surface);
                if (normal == null) return;
                material.SetTexture("_BumpMap", normal);
                material.SetTextureScale("_BumpMap", scale);
                material.SetFloat("_BumpScale", BumpScaleFor(surface));
                material.EnableKeyword("_NORMALMAP");
            }
            catch (Exception)
            {
                // material without bump-map support: keep the albedo-only result
            }
        }

        /// <summary>Destroys every cached albedo texture and normal map (domain/scene reset). Safe to call any time; next Get/GetNormal rebuilds.</summary>
        public static void ResetCache()
        {
            DestroyCache(Cache);
            DestroyCache(NormalCache);
        }

        private static void DestroyCache(Texture2D[] cache)
        {
            for (int i = 0; i < cache.Length; i++)
            {
                Texture2D t = cache[i];
                cache[i] = null;
                if (t == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }

        /// <summary>Number of albedo textures currently cached (tests/diagnostics).</summary>
        public static int CachedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Cache.Length; i++) if (Cache[i] != null) n++;
                return n;
            }
        }

        /// <summary>Number of normal maps currently cached (tests/diagnostics).</summary>
        public static int NormalCachedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < NormalCache.Length; i++) if (NormalCache[i] != null) n++;
                return n;
            }
        }

        // ------------------------------------------------------------------ generation

        private static Texture2D Build(TownSurface surface)
        {
            Texture2D tex = null;
            try
            {
                int n = Size;
                int count = n * n;
                float[] raw = new float[count];
                double sum = 0.0;
                float rawMin = 1f, rawMax = 0f;
                for (int y = 0; y < n; y++)
                {
                    int row = y * n;
                    for (int x = 0; x < n; x++)
                    {
                        float v = Sample(surface, x, y);
                        if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
                        raw[row + x] = v;
                        sum += v;
                        if (v < rawMin) rawMin = v;
                        if (v > rawMax) rawMax = v;
                    }
                }
                // Affine normalisation to the surface's target mean luminance so _BaseColor tinting stays predictable.
                // a = min(gain that hits the target mean, gain that keeps the brightest pixel at 0.995) -> no highlight
                // clipping; the mean lands on target and the darkest pixel stays >= 0 (authored ranges are tame).
                int si = (int)surface;
                double target = si >= 0 && si < TargetMean.Length ? TargetMean[si] : 0.90;
                double mean = count > 0 ? sum / count : 0.0;
                double gainMean = mean > 1e-4 ? target / mean : 1.0;
                double gainTop = rawMax - mean > 1e-4 ? (0.995 - target) / (rawMax - mean) : gainMean;
                float a = (float)Math.Min(gainMean, gainTop);
                if (a < 0.25f) a = 0.25f; else if (a > 1.35f) a = 1.35f;
                float b = (float)(target - a * mean);

                Color32[] px = new Color32[count];
                for (int i = 0; i < count; i++)
                {
                    float v = raw[i] * a + b;
                    if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
                    byte by = (byte)(v * 255f + 0.5f);
                    px[i] = new Color32(by, by, by, 255);
                }
                tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                tex.name = "TownTex_" + surface;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 8;
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.SetPixels32(px);
                tex.Apply(true, false);
                return tex;
            }
            catch (Exception)
            {
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
        }

        /// <summary>Builds the tangent-space normal map from the wrapped central-difference gradient of Height().</summary>
        private static Texture2D BuildNormal(TownSurface surface)
        {
            Texture2D tex = null;
            try
            {
                int n = Size;
                int mask = n - 1;
                int count = n * n;
                int si = (int)surface;
                float gain = si >= 0 && si < NormalGain.Length ? NormalGain[si] : 1f;
                float[] h = new float[count];
                for (int y = 0; y < n; y++)
                {
                    int row = y * n;
                    for (int x = 0; x < n; x++) h[row + x] = Height(surface, x, y);
                }
                Color32[] px = new Color32[count];
                for (int y = 0; y < n; y++)
                {
                    int row = y * n;
                    int rowDn = ((y + n - 1) & mask) * n;
                    int rowUp = ((y + 1) & mask) * n;
                    for (int x = 0; x < n; x++)
                    {
                        int xl = (x + n - 1) & mask;
                        int xr = (x + 1) & mask;
                        float dhdx = (h[row + xr] - h[row + xl]) * 0.5f * gain;
                        float dhdy = (h[rowUp + x] - h[rowDn + x]) * 0.5f * gain;
                        float nx = -dhdx, ny = -dhdy, nz = 1f;
                        float inv = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        nx *= inv; ny *= inv; nz *= inv;
                        float fr = (0.5f + 0.5f * nx) * 255f + 0.5f;
                        float fg = (0.5f + 0.5f * ny) * 255f + 0.5f;
                        float fb = (0.5f + 0.5f * nz) * 255f + 0.5f;
                        if (fr < 0f) fr = 0f; else if (fr > 255f) fr = 255f;
                        if (fg < 0f) fg = 0f; else if (fg > 255f) fg = 255f;
                        if (fb < 0f) fb = 0f; else if (fb > 255f) fb = 255f;
                        px[row + x] = new Color32((byte)fr, (byte)fg, (byte)fb, 255);
                    }
                }
                tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
                tex.name = "TownNorm_" + surface;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 8;
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.SetPixels32(px);
                tex.Apply(true, false);
                return tex;
            }
            catch (Exception)
            {
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                return null;
            }
        }

        private static float Smooth01(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Periodic deterministic height field in relief pixels (positive = raised outward) for pixel (x,y),
        /// mirroring the texel layout of Sample(): same courses / bricks / joints / ribs / planks, so the baked
        /// normal map lines up with the albedo texels and wraps at the tile border (all indices wrap mod Size).
        /// </summary>
        private static float Height(TownSurface surface, int x, int y)
        {
            int n = Size;
            switch (surface)
            {
                case TownSurface.Brick:
                {
                    // Running bond (8 x 32 px courses, 4 x 64 px bricks, half-brick offset on odd courses):
                    // recessed mortar bed (depth -2.4 px) + 2 px rounded chamfer up to the brick face + faint
                    // per-brick height offset and face unevenness.
                    const int courseH = 32, brickW = 64;
                    int course = y / courseH;
                    int ly = y - course * courseH;
                    int bx = (x + (course & 1) * (brickW / 2)) & (n - 1);
                    int brick = bx / brickW;
                    int lx = bx - brick * brickW;
                    float noise = 0.10f * (Noise(x, y, 16, 13) - 0.5f);
                    if (lx < 2 || ly < 2) return -2.4f + noise;
                    int e = lx - 1 < ly - 1 ? lx - 1 : ly - 1;
                    float bevel = Smooth01(e * 0.5f);                       // 2 px chamfer (lx/ly 2 -> 3 -> flat)
                    float face = 0.30f * (Hash(brick, course, 17) - 0.5f) + 0.14f * (Noise(x, y, 32, 13) - 0.5f);
                    return -2.4f + 2.4f * bevel + face * bevel + noise;
                }
                case TownSurface.Stone:
                {
                    // Ashlar (4 rows / 4 blocks of 64 px, offsets 0 / 32 / 16 / 48 px): recessed joints (-2.0 px),
                    // 4 px bevel and a soft per-block pillow rising 0.65 px toward the block centre.
                    const int rowH = 64, blockW = 64;
                    int row = y / rowH;
                    int ly = y - row * rowH;
                    int off = ((row & 1) * 32 + (row & 2) * 8) & (blockW - 1);
                    int bx = (x + off) & (n - 1);
                    int block = bx / blockW;
                    int lx = bx - block * blockW;
                    if (lx < 2 || ly < 2) return -2.0f + 0.12f * (Noise(x, y, 16, 25) - 0.5f);
                    int e = lx - 1 < ly - 1 ? lx - 1 : ly - 1;
                    float bevel = Smooth01(e * 0.25f);                      // 4 px bevel off the joint
                    float pillow = Smooth01(e * 0.05f);                     // soft dome, full at 20 px in
                    float tone = 0.30f * (Hash(block, row, 29) - 0.5f) + 0.12f * (Noise(x, y, 32, 31) - 0.5f);
                    return -2.0f + 2.0f * bevel + 0.65f * pillow * bevel + tone * bevel;
                }
                case TownSurface.Stucco:
                {
                    // Gentle plaster undulation: two low-frequency octaves + a faint mid octave, no speckle.
                    float m1 = Noise(x, y, 64, 41) - 0.5f;
                    float m2 = Noise(x, y, 16, 43) - 0.5f;
                    float m3 = Noise(x, y, 8, 45) - 0.5f;
                    return 2.6f * m1 + 0.85f * m2 + 0.26f * m3;
                }
                case TownSurface.Siding:
                {
                    // Clapboard lap (8 boards x 32 px): the board face slopes gently outward (0.20 px) toward its
                    // bottom edge, then lifts into a crisp raised lap lip (1.8 px over the bottom 2 rows) that drops
                    // as an overlap step at the lap shadow line (ly 0..1 sits back at 0 = tucked under the lap above).
                    const int boardH = 32;
                    int board = y / boardH;
                    int ly = y - board * boardH;
                    float h;
                    if (ly < 2) h = 0f;
                    else if (ly <= 29) h = 0.20f * ((ly - 2) / 27f);
                    else if (ly == 30) h = 0.20f + 0.9f;
                    else h = 0.20f + 1.8f;
                    h += 0.10f * (Hash(0, board, 53) - 0.5f);
                    h += 0.07f * (Noise2(x, y, 32, 8, 59) - 0.5f);
                    return h;
                }
                case TownSurface.Shingle:
                {
                    // Overlapping roof rows (8 courses x 8 tabs of 32 px, half-tab offset on odd courses):
                    // each course rises gently (0.15 px) then lifts into a crisp bottom lip (1.8 px over the bottom
                    // 2 rows) with a step down at the course top (ly 0..1), raised tab centres (sinusoid across
                    // the tab) and a dipped tab slot.
                    const int courseH = 32, tabW = 32;
                    int course = y / courseH;
                    int ly = y - course * courseH;
                    int sx = (x + (course & 1) * (tabW / 2)) & (n - 1);
                    int tab = sx / tabW;
                    int lx = sx - tab * tabW;
                    float h;
                    if (ly < 2) h = 0.20f;
                    else if (ly <= 29) h = 0.20f + 0.15f * ((ly - 2) / 27f);
                    else if (ly == 30) h = 0.20f + 0.15f + 0.9f;
                    else h = 0.20f + 0.15f + 1.8f;
                    float u = (lx + 0.5f) / tabW;
                    float centre = (float)Math.Sin(u * Math.PI);
                    h += 0.38f * centre * (ly < 2 ? 0.3f : 1f);
                    if (lx < 2) h -= 0.30f;
                    h += 0.12f * (Hash(tab, course, 67) - 0.5f) + 0.05f * (Hash(x >> 1, y >> 1, 71) - 0.5f);
                    return h;
                }
                case TownSurface.Corrugated:
                {
                    // Smooth sinusoidal ribs, 16 per tile, 4.2 px crest-to-valley (strongest relief in the set).
                    const float ribs = 16f;
                    float phase = (x + 0.5f) / n * ribs;
                    float c = 0.5f - 0.5f * (float)Math.Cos(phase * 2.0 * Math.PI);
                    float h = 4.2f * c;
                    h += 0.16f * (Noise2(x, y, 8, 64, 73) - 0.5f);
                    return h;
                }
                case TownSurface.Concrete:
                {
                    // Flat slabs 2 x 2 per tile (128 px): shallow 2 px seam grooves (-1.3 px) with a 4 px bevel,
                    // quiet per-slab height offset and very faint trowel undulation.
                    int jx = x & 127, jy = y & 127;
                    if (jx < 2 || jy < 2) return -1.3f + 0.10f * (Noise(x, y, 32, 79) - 0.5f);
                    int e = jx - 1 < jy - 1 ? jx - 1 : jy - 1;
                    float bevel = Smooth01(e * 0.25f);
                    float slab = 0.40f * (Hash((x >> 7) + 3, y >> 7, 81) - 0.5f);
                    float trowel = 0.55f * (Noise(x, y, 64, 83) - 0.5f) + 0.18f * (Noise(x, y, 16, 85) - 0.5f)
                        + 0.50f * (Fbm(x, y, 32, 3, 223) - 0.5f);
                    return -1.3f + 1.3f * bevel + (slab + trowel) * bevel - 1.0f * WorleyEdge(x, y, 4, 225, 2.0f);
                }
                case TownSurface.Asphalt:
                {
                    // Fine aggregate grain (1-2 px mix, shallow) over a gentle evenness drift.
                    float agg = 0.55f * Hash(x, y, 91) + 0.45f * Hash(x >> 1, y >> 1, 97);
                    float drift = Noise(x, y, 64, 101) - 0.5f;
                    float patches = Fbm(x, y, 64, 3, 231) - 0.5f;
                    return 2.1f * (agg - 0.5f) + 0.65f * drift + 0.60f * patches - 1.6f * AsphaltCrack(x, y);
                }
                case TownSurface.Sidewalk:
                {
                    // Jointed slabs 2 x 2 per tile (128 px): shallow V grooves (-1.5 px) with a 3 px bevel
                    // around each slab, quiet per-slab offset and micro grain.
                    const int slab = 128;
                    int jx = x % slab, jy = y % slab;
                    float h;
                    if (jx < 2 || jy < 2) h = -1.5f + 0.10f * (Hash(x, y, 109) - 0.5f);
                    else
                    {
                        int e = jx - 1 < jy - 1 ? jx - 1 : jy - 1;
                        h = -1.5f + 1.5f * Smooth01(e * (1f / 3f));
                    }
                    h += 0.30f * (Hash(x / slab, y / slab, 111) - 0.5f);
                    h += 0.40f * (Noise(x, y, 16, 115) - 0.5f) + 0.28f * (Noise(x, y, 64, 117) - 0.5f);
                    h += 0.55f * (Hash(x >> 1, y >> 1, 113) - 0.5f);
                    h -= 0.75f * WorleyEdge(x, y, 4, 239, 1.8f) + 0.40f * (Fbm(x, y, 32, 2, 237) - 0.5f);
                    return h;
                }
                case TownSurface.Grass:
                {
                    // Soft clumpy gentle bumps: three smooth noise octaves (no blades, no speckle).
                    float clump = 0.44f * (Noise(x, y, 64, 121) - 0.5f) + 0.26f * (Noise(x, y, 16, 123) - 0.5f)
                        + 0.16f * (Noise(x, y, 8, 125) - 0.5f) + 0.14f * (Fbm(x, y, 8, 2, 241) - 0.5f);
                    return 4.6f * clump;
                }
                case TownSurface.Dirt:
                {
                    // Soft lumps: three smooth noise octaves, broader and rounder than grass.
                    float lump = 0.40f * (Noise(x, y, 64, 139) - 0.5f) + 0.30f * (Noise(x, y, 32, 141) - 0.5f)
                        + 0.18f * (Noise(x, y, 16, 143) - 0.5f) + 0.12f * (Fbm(x, y, 8, 2, 243) - 0.5f);
                    return 4.8f * lump;
                }
                case TownSurface.Wood:
                {
                    // 8 horizontal planks of 32 px: 2 px gaps (-2.2 px), slight per-plank convexity (crown),
                    // per-plank height offset and long grain ridges (stretched along x, fine across y).
                    const int plankH = 32;
                    int plank = y / plankH;
                    int ly = y - plank * plankH;
                    if (ly < 2) return -2.2f + 0.15f * (Noise2(x, y, 32, 8, 151 + plank) - 0.5f);
                    float u = (ly - 2) / 29f;
                    float crown = (float)Math.Sin(u * Math.PI);
                    float h = 1.25f * crown;
                    h += 0.26f * (Hash(0, plank, 153) - 0.5f);
                    h += 0.55f * (Noise2(x, y, 64, 8, 157 + plank) - 0.5f) + 0.20f * (Noise2(x, y, 16, 4, 159) - 0.5f);
                    return h;
                }
                default:
                    return 0f;
            }
        }

        /// <summary>Raw (pre-normalisation) luminance sample in [0,1]-ish for pixel (x,y) of a Size x Size tile. Tileable.
        /// Round 3 "clean look": calm, low-contrast patterns only (no cracks, chips, patches, pebbles or per-pixel
        /// grain); every surface keeps its readable structure (courses / ribs / joints) at roughly half the old
        /// contrast so walls, roofs and roads stay quiet under the muted material palette. Mirrors the texel
        /// layout of Height() (the depth now comes from the normal map).</summary>
        private static float Sample(TownSurface surface, int x, int y)
        {
            switch (surface)
            {
                case TownSurface.Brick:
                {
                    // Clean running bond: 8 courses of 32 px, 4 bricks of 64 px, half-brick offset on odd courses.
                    // Soft 2 px mortar bed + gentle brick face shading, no cracks or chips.
                    const int courseH = 32, brickW = 64;
                    int course = y / courseH;
                    int ly = y - course * courseH;
                    int bx = (x + (course & 1) * (brickW / 2)) & (Size - 1);
                    int brick = bx / brickW;
                    int lx = bx - brick * brickW;
                    if (lx < 2 || ly < 2)
                        return 0.835f + 0.012f * (Noise(x, y, 16, 13) - 0.5f);
                    float tone = 0.915f + 0.050f * (Hash(brick, course, 17) - 0.5f);       // per-brick tone (gentle variety)
                    float bevel = 1f;
                    if (ly >= courseH - 3) bevel = 1.012f;                                  // lit top edge of the brick
                    else if (ly <= 4) bevel = 0.966f;                                       // soft foot shadow above the bed joint
                    else if (lx >= brickW - 2) bevel = 0.988f;
                    else if (lx <= 2) bevel = 1.007f;
                    float grain = 1f + 0.022f * (Noise(x, y, 8, 21) - 0.5f) + 0.012f * (Noise(x, y, 32, 19) - 0.5f);
                    // procedural noise: broad fBm weather patches (gentle tonal variation across the wall)
                    float weather = 1f + 0.060f * (Fbm(x, y, 64, 3, 201) - 0.5f) + 0.022f * (Fbm(x, y, 16, 2, 203) - 0.5f);
                    return tone * bevel * grain * weather;
                }
                case TownSurface.Stone:
                {
                    // Subtle ashlar: 4 rows of 64 px, 4 blocks of 64 px, offsets 0 / 32 / 16 / 48 px, soft 2 px joints.
                    const int rowH = 64, blockW = 64;
                    int row = y / rowH;
                    int ly = y - row * rowH;
                    int off = ((row & 1) * 32 + (row & 2) * 8) & (blockW - 1);
                    int bx = (x + off) & (Size - 1);
                    int block = bx / blockW;
                    int lx = bx - block * blockW;
                    if (lx < 2 || ly < 2)
                        return 0.815f + 0.014f * (Noise(x, y, 16, 25) - 0.5f);
                    float tone = 0.91f + 0.058f * (Hash(block, row, 29) - 0.5f);
                    float mott = 1f + 0.034f * (Noise(x, y, 32, 31) - 0.5f) + 0.016f * (Noise(x, y, 64, 33) - 0.5f)
                        + 0.060f * (Fbm(x, y, 64, 3, 211) - 0.5f);
                    float bevel = 1f;
                    if (ly >= rowH - 4) bevel = 1.014f; else if (ly <= 4) bevel = 0.962f;
                    else if (lx >= blockW - 3) bevel = 1.006f; else if (lx <= 3) bevel = 0.988f;
                    return tone * mott * bevel;
                }
                case TownSurface.Stucco:
                {
                    // Very gentle plaster mottle: two broad octaves and one soft mid octave, no speckle.
                    float m1 = Noise(x, y, 64, 41) - 0.5f;
                    float m2 = Noise(x, y, 16, 43) - 0.5f;
                    float m3 = Noise(x, y, 8, 45) - 0.5f;
                    float weather = Fbm(x, y, 32, 3, 213) - 0.5f;
                    return 0.92f + 0.082f * m1 + 0.040f * m2 + 0.022f * m3 + 0.040f * weather;
                }
                case TownSurface.Siding:
                {
                    // Clean lap siding: 8 boards of 32 px, soft lap shadow line under each lap, gentle board gradient.
                    const int boardH = 32;
                    int board = y / boardH;
                    int ly = y - board * boardH;
                    float f = ly / (float)(boardH - 1);
                    float shade;
                    if (ly < 2) shade = 0.82f;
                    else shade = 0.875f + 0.062f * f;
                    float tone = 0.985f + 0.022f * (Hash(0, board, 53) - 0.5f);
                    float grain = 1f + 0.018f * (Noise2(x, y, 32, 8, 59) - 0.5f);
                    // procedural noise: soft broad weather patches + faint vertical rain streaks
                    float weather = 1f + 0.050f * (Fbm(x, y, 64, 2, 215) - 0.5f) + 0.022f * (Noise2(x, y, 8, 64, 217) - 0.5f);
                    return shade * tone * grain * weather;
                }
                case TownSurface.Shingle:
                {
                    // Soft roof rows: 8 courses of 32 px, 8 tabs of 32 px, half-tab offset on odd courses.
                    // Soft lap shadow, quiet tab tone, faint slot line (no harsh lip highlights).
                    const int courseH = 32, tabW = 32;
                    int course = y / courseH;
                    int ly = y - course * courseH;
                    int sx = (x + (course & 1) * (tabW / 2)) & (Size - 1);
                    int tab = sx / tabW;
                    int lx = sx - tab * tabW;
                    float tone = 0.93f + 0.054f * (Hash(tab, course, 67) - 0.5f);
                    float shade;
                    if (ly < 3) shade = 0.835f;                                  // soft lap shadow under the course above
                    else if (ly < 9) shade = 0.875f + 0.0055f * (ly - 3);        // shadow ramp 0.875 -> 0.908
                    else if (ly < courseH - 3) shade = 0.908f + 0.0018f * (ly - 9); // sunlit tab face 0.908 -> 0.944
                    else shade = 0.952f;                                         // gentle bottom lip
                    if (lx < 2) tone *= 0.925f;                                  // tab slot shadow
                    float grain = 1f + 0.008f * (Hash(x >> 1, y >> 1, 71) - 0.5f);
                    // procedural noise: soft moss / wear patches across the roof
                    float weather = 1f + 0.070f * (Fbm(x, y, 32, 3, 219) - 0.5f);
                    return tone * shade * grain * weather;
                }
                case TownSurface.Corrugated:
                {
                    // Clean ribs: 16 vertical ribs per tile, broad sinusoidal crest/valley, faint soft streaks.
                    const float ribs = 16f;
                    float phase = (x + 0.5f) / Size * ribs;
                    float c = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
                    float rib = (float)Math.Pow(c, 0.80);
                    float v = 0.845f + 0.100f * rib;
                    float streak = 1f + 0.022f * (Noise2(x, y, 8, 64, 73) - 0.5f);
                    // procedural noise: soft broad weathering bands (old galvanised panels)
                    float weather = 1f + 0.055f * (Fbm(x, y, 64, 3, 221) - 0.5f);
                    return v * streak * weather;
                }
                case TownSurface.Concrete:
                {
                    // Smooth poured slabs 2 x 2 per tile (128 px): faint 2 px seams, quiet per-slab tone, soft blotch.
                    int jx = x & 127, jy = y & 127;
                    if (jx < 2 || jy < 2) return 0.80f + 0.010f * (Hash(x, y, 79) - 0.5f);
                    float tone = 0.905f + 0.050f * (Hash((x >> 7) + 3, y >> 7, 81) - 0.5f);
                    float blot = 0.050f * (Noise(x, y, 64, 83) - 0.5f) + 0.030f * (Noise(x, y, 16, 85) - 0.5f)
                        + 0.060f * (Fbm(x, y, 32, 4, 223) - 0.5f);
                    float crack = WorleyEdge(x, y, 4, 225, 2.0f);
                    float bevel = 1f;
                    if (jx < 4 || jy < 4) bevel = 1.016f;
                    else if (jx >= 125 || jy >= 125) bevel = 0.968f;
                    return (tone + blot) * bevel * (1f - 0.075f * crack);
                }
                case TownSurface.Asphalt:
                {
                    // Procedural-noise pass: fine aggregate speckle + slow evenness drift + broad fBm weathering
                    // patches + a soft, sparse hairline crack network (tileable Worley edges, two cell scales).
                    float agg = 0.55f * Hash(x, y, 91) + 0.45f * Hash(x >> 1, y >> 1, 97);
                    float drift = Noise(x, y, 64, 101) - 0.5f;
                    float patches = Fbm(x, y, 64, 4, 231) - 0.5f;
                    float crack = AsphaltCrack(x, y);
                    return 0.90f + 0.050f * (agg - 0.5f) + 0.060f * drift + 0.090f * patches - 0.110f * crack;
                }
                case TownSurface.Sidewalk:
                {
                    // Clean sidewalk slabs 2 x 2 per tile (128 px): faint 2 px joints, soft bevels, quiet slab tone.
                    const int slab = 128;
                    int jx = x % slab, jy = y % slab;
                    if (jx < 2 || jy < 2) return 0.80f + 0.010f * (Hash(x, y, 109) - 0.5f);
                    float tone = 0.905f + 0.050f * (Hash(x / slab, y / slab, 111) - 0.5f);
                    float speck = 0.030f * (Noise(x, y, 16, 115) - 0.5f) + 0.030f * (Noise(x, y, 64, 117) - 0.5f) + 0.018f * (Hash(x >> 1, y >> 1, 113) - 0.5f)
                        + 0.070f * (Fbm(x, y, 32, 3, 237) - 0.5f);
                    float crack = WorleyEdge(x, y, 4, 239, 1.8f);
                    float bevel = 1f;
                    if (jy >= slab - 3) bevel = 1.014f;
                    else if (jy >= 2 && jy < 5) bevel = 0.97f;
                    else if (jx >= slab - 3) bevel = 1.010f;
                    else if (jx >= 2 && jx < 4) bevel = 0.975f;
                    return (tone + speck) * bevel * (1f - 0.045f * crack);
                }
                case TownSurface.Grass:
                {
                    // Soft mottle: smooth noise octaves down to 4 px + broad fBm patches (no blade streaks / speckle).
                    float clump = 0.44f * (Noise(x, y, 64, 121) - 0.5f) + 0.26f * (Noise(x, y, 16, 123) - 0.5f)
                        + 0.16f * (Noise(x, y, 8, 125) - 0.5f) + 0.14f * (Fbm(x, y, 8, 2, 241) - 0.5f);
                    return 0.88f + 0.165f * clump;
                }
                case TownSurface.Dirt:
                {
                    // Soft packed earth: smooth noise octaves + broad fBm patches (no pebbles, pits or grain).
                    float pack = 0.40f * (Noise(x, y, 64, 139) - 0.5f) + 0.30f * (Noise(x, y, 16, 141) - 0.5f)
                        + 0.18f * (Noise(x, y, 8, 143) - 0.5f) + 0.12f * (Fbm(x, y, 8, 2, 243) - 0.5f);
                    return 0.88f + 0.145f * pack;
                }
                case TownSurface.Wood:
                {
                    // Soft planks: 8 planks of 32 px, soft 2 px gaps, gentle shade toward the top, long quiet grain streaks.
                    const int plankH = 32;
                    int plank = y / plankH;
                    int ly = y - plank * plankH;
                    if (ly < 2) return 0.755f + 0.012f * (Noise2(x, y, 32, 8, 151 + plank) - 0.5f);
                    float tone = 0.95f + 0.085f * (Hash(0, plank, 153) - 0.5f);
                    float f = (ly - 2) / (float)(plankH - 3);
                    float shade = 0.875f + 0.095f * f;
                    float g1 = Noise2(x, y, 64, 8, 157 + plank) - 0.5f;
                    float g2 = Noise2(x, y, 16, 4, 159) - 0.5f;
                    float grain = 1f + 0.085f * g1 + 0.045f * g2;
                    // procedural noise: soft broad weathering across the planks
                    float weather = 1f + 0.045f * (Fbm(x, y, 64, 2, 245) - 0.5f);
                    return tone * shade * grain * weather;
                }
                default:
                    return 0.9f;
            }
        }

        // ------------------------------------------------------------------ deterministic noise

        /// <summary>Fixed integer hash -> [0,1). No UnityEngine.Random anywhere in the library.</summary>
        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Tileable square-cell value noise (cell = period px, powers of two dividing Size) in [0,1].</summary>
        private static float Noise(int x, int y, int period, int salt)
        {
            return Noise2(x, y, period, period, salt);
        }

        /// <summary>Tileable value noise with cell size px along x and py along y (both divide Size). Smoothstep
        /// interpolation, lattice wraps at Size / px by Size / py cells, so every surface tiles seamlessly.</summary>
        private static float Noise2(int x, int y, int px, int py, int salt)
        {
            int cxCount = Size / px, cyCount = Size / py;
            int xi = ((x % Size) + Size) % Size;
            int yi = ((y % Size) + Size) % Size;
            int cx = xi / px, cy = yi / py;
            float fx = (xi - cx * px) / (float)px;
            float fy = (yi - cy * py) / (float)py;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = cx % cxCount, x1 = (cx + 1) % cxCount;
            int y0 = cy % cyCount, y1 = (cy + 1) % cyCount;
            float a = Hash(x0, y0, salt), b = Hash(x1, y0, salt), c = Hash(x0, y1, salt), d = Hash(x1, y1, salt);
            float top = a + (b - a) * fx, bot = c + (d - c) * fx;
            return top + (bot - top) * fy;
        }

        /// <summary>
        /// Tileable multi-octave value-noise fBm in [0,1] (procedural-noise pass 2026-12-31): octave periods
        /// period, period/2, ... down to 4 px, amplitude halving per octave, normalised. Soft broad patches of
        /// tonal variation (weathering / paint wear / moss) for the matte painterly surfaces. Deterministic.
        /// </summary>
        private static float Fbm(int x, int y, int period, int octaves, int salt)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            int p = period;
            for (int o = 0; o < octaves && p >= 4; o++)
            {
                sum += amp * Noise2(x, y, p, p, salt + o * 17);
                norm += amp;
                amp *= 0.5f;
                p >>= 1;
            }
            return norm > 0f ? sum / norm : 0.5f;
        }

        /// <summary>
        /// Tileable Worley (cellular) edge mask in [0,1]: 1 on the seam between the two nearest feature points and
        /// 0 away from it (soft falloff over width px, one feature point per cell jittered by the hash). Used for
        /// soft hairline cracks in asphalt / concrete / sidewalk albedo + height (cells divides Size: 4 -> 64 px
        /// cells, 8 -> 32 px cells; lattice wraps at 'cells' so the crack network tiles seamlessly). Deterministic.
        /// </summary>
        private static float WorleyEdge(int x, int y, int cells, int salt, float width)
        {
            int cell = Size / cells;
            int cx = x / cell, cy = y / cell;
            float fx = x - cx * cell, fy = y - cy * cell;
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    int gx = cx + ox, gy = cy + oy;
                    int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                    float px = ox * cell + Hash(wx, wy, salt) * cell;
                    float py = oy * cell + Hash(wx, wy, salt + 7) * cell;
                    float dx = px - fx, dy = py - fy;
                    float d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d < d1) { d2 = d1; d1 = d; }
                    else if (d < d2) d2 = d;
                }
            }
            return 1f - Smooth01((d2 - d1) / (width > 0.5f ? width : 0.5f));
        }

        /// <summary>Shared asphalt crack mask: a broad sparse network (64 px cells) plus a finer web (32 px cells).</summary>
        private static float AsphaltCrack(int x, int y)
        {
            return 0.62f * WorleyEdge(x, y, 4, 233, 2.6f) + 0.38f * WorleyEdge(x, y, 8, 235, 1.7f);
        }
    }
}
