using System;
using System.Collections.Generic;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>Procedural tiling surface textures for the towns (no texture assets on disk).</summary>
    public enum TownSurface
    {
        Brick, Stone, Stucco, Siding, Shingle, Corrugated, Concrete, Asphalt, Sidewalk, Grass, Dirt, Wood
    }

    /// <summary>
    /// Shared procedural texture library for the realistic-town pass. Generates small deterministic tiling
    /// luminance textures at runtime (brick bond, ashlar stone, stucco, clapboard siding, roof shingles,
    /// corrugated metal ribs, poured concrete, worn asphalt, jointed sidewalk slabs, grass, packed dirt,
    /// planks) and applies them to URP Lit / Standard materials as the main texture (_BaseMap / _MainTex)
    /// while leaving the material's own _BaseColor tint in charge of colour. Textures are cached per
    /// surface, created once, wrap Repeat, bilinear, with mipmaps and HideAndDontSave. Mean luminance is
    /// ~0.9 so existing palette colours stay close to their previous brightness.
    ///
    /// Usage: create the material as usual (Lit + _BaseColor) and call
    ///   TownTextureLibrary.Apply(material, TownSurface.Brick, 1.5f);
    /// Tiling is in texture repeats per metre-ish unit of the mesh UV (primitives map 1 UV per face, so
    /// scale by face size / ~2.5 m for bricks, / ~3 m for asphalt, etc.).
    /// </summary>
    public static class TownTextureLibrary
    {
        public const int Size = 128;

        private static readonly Dictionary<TownSurface, Texture2D> Cache = new Dictionary<TownSurface, Texture2D>();

        /// <summary>Cached tiling texture for a surface (created on first use). Null only if Unity refuses texture creation.</summary>
        public static Texture2D Get(TownSurface surface)
        {
            Texture2D tex;
            if (Cache.TryGetValue(surface, out tex) && tex != null) return tex;
            tex = Build(surface);
            Cache[surface] = tex;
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
            try
            {
                if (material.HasProperty("_BaseMap"))
                {
                    material.SetTexture("_BaseMap", tex);
                    material.SetTextureScale("_BaseMap", new Vector2(t, t));
                }
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", tex);
                    material.SetTextureScale("_MainTex", new Vector2(t, t));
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
            foreach (KeyValuePair<TownSurface, Texture2D> kv in Cache)
            {
                Texture2D t = kv.Value;
                if (t == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(t);
                else UnityEngine.Object.DestroyImmediate(t);
            }
            Cache.Clear();
        }

        /// <summary>Number of textures currently cached (tests/diagnostics).</summary>
        public static int CachedCount { get { return Cache.Count; } }

        // ------------------------------------------------------------------ generation

        private static Texture2D Build(TownSurface surface)
        {
            Texture2D tex = null;
            try
            {
                int n = Size;
                Color32[] px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        float v = Sample(surface, x, y, n);
                        if (v < 0f) v = 0f; else if (v > 1f) v = 1f;
                        byte b = (byte)Math.Round(v * 255f);
                        // slight warm/cool tint variation per surface keeps the tiling from looking flat grey
                        byte r = b, g = b, bl = b;
                        if (surface == TownSurface.Grass) { r = (byte)(b * 0.86f); g = b; bl = (byte)(b * 0.78f); }
                        else if (surface == TownSurface.Dirt) { r = b; g = (byte)(b * 0.94f); bl = (byte)(b * 0.84f); }
                        else if (surface == TownSurface.Asphalt) { bl = (byte)(b * 1.02f); }
                        else if (surface == TownSurface.Stucco) { r = b; g = (byte)(b * 0.985f); }
                        px[y * n + x] = new Color32(r, g, bl, 255);
                    }
                }
                tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                tex.name = "TownTex_" + surface;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 4;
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

        private static float Sample(TownSurface surface, int x, int y, int n)
        {
            float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
            switch (surface)
            {
                case TownSurface.Brick:
                {
                    // running bond: 8 courses, 4 bricks per row, offset every other row
                    int course = y / (n / 8);
                    float fy = (y % (n / 8)) / (float)(n / 8);
                    int offset = (course & 1) * (n / 8);
                    int bx = (x + offset) % n;
                    int brick = bx / (n / 4);
                    float fx = (bx % (n / 4)) / (float)(n / 4);
                    float mortarY = fy < 0.14f ? 1f : (fy > 0.94f ? 1f : 0f);
                    float mortarX = fx < 0.06f ? 1f : (fx > 0.975f ? 1f : 0f);
                    float mortar = Mathf.Max(mortarY, mortarX);
                    float brickTone = 0.86f + 0.10f * Hash(brick, course, 11);
                    float grain = 0.94f + 0.06f * Noise(x, y, 3);
                    return mortar > 0f ? 0.58f + 0.05f * Noise(x, y, 7) : brickTone * grain;
                }
                case TownSurface.Stone:
                {
                    int row = y / (n / 4);
                    int offset = (row & 1) * (n / 8);
                    int bx = (x + offset) % n;
                    int block = bx / (n / 3);
                    float fy = (y % (n / 4)) / (float)(n / 4);
                    float fx = (bx % (n / 3)) / (float)(n / 3);
                    float joint = (fy < 0.07f || fy > 0.97f || fx < 0.04f || fx > 0.985f) ? 1f : 0f;
                    float tone = 0.84f + 0.12f * Hash(block, row, 23);
                    float grain = 0.93f + 0.07f * Noise(x, y, 5);
                    return joint > 0f ? 0.52f : tone * grain;
                }
                case TownSurface.Stucco:
                    return 0.88f + 0.09f * (Noise(x, y, 31) * 0.6f + 0.4f * Hash(x / 3, y / 3, 37)) - 0.03f * Noise(x / 4, y / 4, 41);
                case TownSurface.Siding:
                {
                    // clapboard: 8 boards, shadow line under each board, light top edge
                    int board = y / (n / 8);
                    float fy = (y % (n / 8)) / (float)(n / 8);
                    float shade = 0.78f + 0.20f * fy;            // darker at the bottom lap line
                    if (fy < 0.10f) shade = 0.55f;               // lap shadow
                    if (fy > 0.92f) shade = 0.96f;               // highlight
                    float tone = 0.95f + 0.04f * Hash(0, board, 53);
                    return shade * tone * (0.97f + 0.03f * Noise(x, y, 59));
                }
                case TownSurface.Shingle:
                {
                    // 8 course rows, 6 tabs per row, offset half a tab on odd rows
                    int course = y / (n / 8);
                    float fy = (y % (n / 8)) / (float)(n / 8);
                    int offset = (course & 1) * (n / 12);
                    int sx = (x + offset) % n;
                    int tab = sx / (n / 6);
                    float fx = (sx % (n / 6)) / (float)(n / 6);
                    float tone = 0.72f + 0.16f * Hash(tab, course, 67);
                    if (fy < 0.16f) tone *= 0.55f;               // deep lap shadow
                    if (fx < 0.05f) tone *= 0.6f;                // tab slot
                    return tone * (0.94f + 0.06f * Noise(x, y, 71));
                }
                case TownSurface.Corrugated:
                {
                    // vertical ribs: sine every 16 px + subtle horizontal streak
                    float rib = 0.5f + 0.5f * Mathf.Sin((x / (float)n) * Mathf.PI * 2f * 12f);
                    float v2 = 0.74f + 0.26f * Mathf.Sqrt(rib);
                    return v2 * (0.95f + 0.05f * Noise(x / 2, y, 73));
                }
                case TownSurface.Concrete:
                {
                    float seam = ((x % 64) < 2 || (y % 64) < 2) ? 1f : 0f;
                    float n1 = Noise(x, y, 79);
                    float blot = 0.5f + 0.5f * Noise(x / 5, y / 5, 83);
                    return seam > 0f ? 0.66f : (0.82f + 0.10f * n1 + 0.08f * blot);
                }
                case TownSurface.Asphalt:
                {
                    float speck = Hash(x, y, 89) * 0.5f + Hash(x / 2, y / 2, 97) * 0.5f;
                    float patch = 0.5f + 0.5f * Noise(x / 8, y / 8, 101);
                    float crack = (Mathf.Abs(Noise(x / 3, y / 3, 103) - 0.5f) < 0.035f && Hash(x / 6, y / 6, 107) > 0.72f) ? 0.45f : 0f;
                    float v2 = 0.72f + 0.16f * speck + 0.10f * patch;
                    return crack > 0f ? v2 * 0.62f : v2;
                }
                case TownSurface.Sidewalk:
                {
                    // slabs 2x2 per tile: shallow joint lines + speckled concrete
                    int jx = x % 64, jy = y % 64;
                    float joint = (jx < 2 || jy < 2) ? 1f : 0f;
                    float inner = (jx >= 2 && jx < 4) ? 0.82f : 1f;
                    float tone = 0.86f + 0.08f * Hash(x / 64, y / 64, 109) + 0.04f * Noise(x, y, 113);
                    return joint > 0f ? 0.55f : tone * inner;
                }
                case TownSurface.Grass:
                {
                    float blades = Hash(x, y & ~1, 127) * 0.5f + Hash(x + 3, (y + 1) & ~1, 131) * 0.5f;
                    float clump = 0.5f + 0.5f * Noise(x / 6, y / 6, 137);
                    return 0.66f + 0.20f * blades + 0.14f * clump;
                }
                case TownSurface.Dirt:
                {
                    float grain = Noise(x, y, 139);
                    float pebble = Hash(x / 2, y / 2, 149) > 0.92f ? 1.18f : 1f;
                    float patch = 0.5f + 0.5f * Noise(x / 7, y / 7, 151);
                    float v2 = (0.72f + 0.14f * grain + 0.10f * patch) * pebble;
                    return Mathf.Min(1f, v2);
                }
                case TownSurface.Wood:
                {
                    // horizontal planks: 6 planks, grain streaks along x, dark gaps between planks
                    int plank = y / (n / 6);
                    float fy = (y % (n / 6)) / (float)(n / 6);
                    float gap = fy < 0.08f ? 0.55f : 1f;
                    float grain = 0.86f + 0.10f * Noise(x / 3, y, 157 + plank) + 0.05f * Hash(x / 5, plank, 163);
                    return gap * grain;
                }
                default:
                    return 0.9f;
            }
        }

        // ------------------------------------------------------------------ deterministic noise

        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + salt * 1274126177;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        /// <summary>Value noise in [0,1] with bilinear interpolation and wrap at Size.</summary>
        private static float Noise(int x, int y, int salt)
        {
            int n = Size;
            int xi = ((x % n) + n) % n, yi = ((y % n) + n) % n;
            int x0 = (xi / 4) * 4, y0 = (yi / 4) * 4;
            float fx = (xi - x0) / 4f, fy = (yi - y0) / 4f;
            int x1 = (x0 + 4) % n, y1 = (y0 + 4) % n;
            float a = Hash(x0, y0, salt), b = Hash(x1, y0, salt), c = Hash(x0, y1, salt), d = Hash(x1, y1, salt);
            float top = a + (b - a) * fx, bot = c + (d - c) * fx;
            return top + (bot - top) * fy;
        }
    }
}
