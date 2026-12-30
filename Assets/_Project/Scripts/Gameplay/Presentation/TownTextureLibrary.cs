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
    /// Shared procedural texture library (round 3 "clean look, simplified colours").
    /// Generates 256 x 256 deterministic, luminance-only (r = g = b) tiling textures at runtime. The round-3 pass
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
    /// Textures are cached per surface (array indexed by TownSurface, no per-call allocations), created once,
    /// 256 x 256 RGBA32 with a full mip chain, wrap Repeat, bilinear filtering, HideFlags.HideAndDontSave.
    /// Every surface is normalised at build time to a fixed target mean luminance in [0.86, 0.92]
    /// (inside the 0.82..0.95 budget) so material _BaseColor tints stay predictable; textures are pure grey so
    /// the colour always comes from the material's _BaseColor / _Color.
    ///
    /// Usage: create the material as usual (Lit + _BaseColor) and call
    ///   TownTextureLibrary.Apply(material, TownSurface.Brick, 1.5f);
    /// Tiling is in texture repeats per UV unit (scale by face size / ~2.5 m for bricks, / ~3 m for asphalt, etc.).
    /// Deterministic: a fixed integer hash, never UnityEngine.Random.
    /// </summary>
    public static class TownTextureLibrary
    {
        public const int Size = 256;
        public const int SurfaceCount = 12;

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

        private static readonly Texture2D[] Cache = new Texture2D[SurfaceCount];

        /// <summary>Cached tiling texture for a surface (created on first use). Null only if Unity refuses texture creation.</summary>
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

        /// <summary>
        /// Applies the surface's tiling texture to a material's main texture slot (URP _BaseMap or legacy
        /// _MainTex) and sets its tiling scale. Leaves _BaseColor untouched. Null-safe; never throws.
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
        }

        /// <summary>Destroys every cached texture (domain/scene reset). Safe to call any time; next Get rebuilds.</summary>
        public static void ResetCache()
        {
            for (int i = 0; i < Cache.Length; i++)
            {
                Texture2D t = Cache[i];
                Cache[i] = null;
                if (t == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
        }

        /// <summary>Number of textures currently cached (tests/diagnostics).</summary>
        public static int CachedCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Cache.Length; i++) if (Cache[i] != null) n++;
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

        /// <summary>Raw (pre-normalisation) luminance sample in [0,1]-ish for pixel (x,y) of a Size x Size tile. Tileable.
        /// Round 3 "clean look": calm, low-contrast patterns only (no cracks, chips, patches, pebbles or per-pixel
        /// grain); every surface keeps its readable structure (courses / ribs / joints) at roughly half the old
        /// contrast so walls, roofs and roads stay quiet under the muted material palette.</summary>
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
                    float tone = 0.915f + 0.034f * (Hash(brick, course, 17) - 0.5f);       // per-brick tone (quiet)
                    float bevel = 1f;
                    if (ly >= courseH - 3) bevel = 1.012f;                                  // lit top edge of the brick
                    else if (ly <= 4) bevel = 0.966f;                                       // soft foot shadow above the bed joint
                    else if (lx >= brickW - 2) bevel = 0.988f;
                    else if (lx <= 2) bevel = 1.007f;
                    float grain = 1f + 0.018f * (Noise(x, y, 8, 21) - 0.5f) + 0.012f * (Noise(x, y, 32, 19) - 0.5f);
                    return tone * bevel * grain;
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
                    float tone = 0.91f + 0.040f * (Hash(block, row, 29) - 0.5f);
                    float mott = 1f + 0.030f * (Noise(x, y, 32, 31) - 0.5f) + 0.016f * (Noise(x, y, 64, 33) - 0.5f);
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
                    return 0.92f + 0.052f * m1 + 0.022f * m2 + 0.010f * m3;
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
                    float tone = 0.985f + 0.014f * (Hash(0, board, 53) - 0.5f);
                    float grain = 1f + 0.016f * (Noise2(x, y, 32, 8, 59) - 0.5f);
                    return shade * tone * grain;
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
                    float tone = 0.93f + 0.036f * (Hash(tab, course, 67) - 0.5f);
                    float shade;
                    if (ly < 3) shade = 0.835f;                                  // soft lap shadow under the course above
                    else if (ly < 9) shade = 0.875f + 0.0055f * (ly - 3);        // shadow ramp 0.875 -> 0.908
                    else if (ly < courseH - 3) shade = 0.908f + 0.0018f * (ly - 9); // sunlit tab face 0.908 -> 0.944
                    else shade = 0.952f;                                         // gentle bottom lip
                    if (lx < 2) tone *= 0.925f;                                  // tab slot shadow
                    float grain = 1f + 0.008f * (Hash(x >> 1, y >> 1, 71) - 0.5f);
                    return tone * shade * grain;
                }
                case TownSurface.Corrugated:
                {
                    // Clean ribs: 16 vertical ribs per tile, broad sinusoidal crest/valley, faint soft streaks.
                    const float ribs = 16f;
                    float phase = (x + 0.5f) / Size * ribs;
                    float c = 0.5f - 0.5f * Mathf.Cos(phase * 2f * Mathf.PI);
                    float rib = (float)Math.Pow(c, 0.80);
                    float v = 0.845f + 0.100f * rib;
                    float streak = 1f + 0.014f * (Noise2(x, y, 8, 64, 73) - 0.5f);
                    return v * streak;
                }
                case TownSurface.Concrete:
                {
                    // Smooth poured slabs 2 x 2 per tile (128 px): faint 2 px seams, quiet per-slab tone, soft blotch.
                    int jx = x & 127, jy = y & 127;
                    if (jx < 2 || jy < 2) return 0.80f + 0.010f * (Hash(x, y, 79) - 0.5f);
                    float tone = 0.905f + 0.050f * (Hash((x >> 7) + 3, y >> 7, 81) - 0.5f);
                    float blot = 0.050f * (Noise(x, y, 64, 83) - 0.5f) + 0.030f * (Noise(x, y, 16, 85) - 0.5f);
                    float bevel = 1f;
                    if (jx < 4 || jy < 4) bevel = 1.016f;
                    else if (jx >= 125 || jy >= 125) bevel = 0.968f;
                    return (tone + blot) * bevel;
                }
                case TownSurface.Asphalt:
                {
                    // Fine low-contrast speckle only: 1-2 px aggregate mix + slow evenness drift; no chips, patches or cracks.
                    float agg = 0.55f * Hash(x, y, 91) + 0.45f * Hash(x >> 1, y >> 1, 97);
                    float drift = Noise(x, y, 64, 101) - 0.5f;
                    return 0.90f + 0.060f * (agg - 0.5f) + 0.030f * drift;
                }
                case TownSurface.Sidewalk:
                {
                    // Clean sidewalk slabs 2 x 2 per tile (128 px): faint 2 px joints, soft bevels, quiet slab tone.
                    const int slab = 128;
                    int jx = x % slab, jy = y % slab;
                    if (jx < 2 || jy < 2) return 0.80f + 0.010f * (Hash(x, y, 109) - 0.5f);
                    float tone = 0.905f + 0.038f * (Hash(x / slab, y / slab, 111) - 0.5f);
                    float speck = 0.030f * (Noise(x, y, 16, 115) - 0.5f) + 0.030f * (Noise(x, y, 64, 117) - 0.5f) + 0.018f * (Hash(x >> 1, y >> 1, 113) - 0.5f);
                    float bevel = 1f;
                    if (jy >= slab - 3) bevel = 1.014f;
                    else if (jy >= 2 && jy < 5) bevel = 0.97f;
                    else if (jx >= slab - 3) bevel = 1.010f;
                    else if (jx >= 2 && jx < 4) bevel = 0.975f;
                    return (tone + speck) * bevel;
                }
                case TownSurface.Grass:
                {
                    // Soft mottle: three smooth noise octaves, no blade streaks or per-pixel speckle.
                    float clump = 0.50f * (Noise(x, y, 64, 121) - 0.5f) + 0.32f * (Noise(x, y, 16, 123) - 0.5f) + 0.18f * (Noise(x, y, 8, 125) - 0.5f);
                    return 0.88f + 0.150f * clump;
                }
                case TownSurface.Dirt:
                {
                    // Soft packed earth: three smooth noise octaves, no pebbles, pits or grain.
                    float pack = 0.45f * (Noise(x, y, 64, 139) - 0.5f) + 0.35f * (Noise(x, y, 16, 141) - 0.5f) + 0.20f * (Noise(x, y, 8, 143) - 0.5f);
                    return 0.88f + 0.125f * pack;
                }
                case TownSurface.Wood:
                {
                    // Soft planks: 8 planks of 32 px, soft 2 px gaps, gentle shade toward the top, long quiet grain streaks.
                    const int plankH = 32;
                    int plank = y / plankH;
                    int ly = y - plank * plankH;
                    if (ly < 2) return 0.755f + 0.012f * (Noise2(x, y, 32, 8, 151 + plank) - 0.5f);
                    float tone = 0.95f + 0.070f * (Hash(0, plank, 153) - 0.5f);
                    float f = (ly - 2) / (float)(plankH - 3);
                    float shade = 0.875f + 0.095f * f;
                    float g1 = Noise2(x, y, 64, 8, 157 + plank) - 0.5f;
                    float g2 = Noise2(x, y, 16, 4, 159) - 0.5f;
                    float grain = 1f + 0.075f * g1 + 0.035f * g2;
                    return tone * shade * grain;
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
    }
}
