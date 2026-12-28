// PixelTextures.cs - UNDERLORD greybox pixel textures + dusk / day sky gradients (Editor only).
// Under plan.html v3.2 these 128 px tiles are the GREYBOX PLACEHOLDERS (and the optional retro-tier textures);
// the production tier is hand-painted 256 / 512 diffuse atlases + a 512 px painted trim sheet per city (palette.md sec. 1.1).
//
// Docs: docs/art/palette.md sec. 1.1 (PS1 texture spec) and sec. 4.3 (dusk skybox stops).
// Writes deterministic PNGs into Assets/_Project/Art/Textures/ (nothing binary is hand-made):
//   T_Stucco, T_Brick, T_Dirt, T_Concrete, T_Sidewalk, T_Asphalt, T_RustMetal, T_Wood, T_Glass, T_Glow,
//   T_AccentDust, T_AccentRust   (128 x 128, Point, uncompressed, sRGB, Repeat, mips on - greybox placeholders / retro tier)
//   Sky_Dusk_Gradient, Sky_Day_Gradient   (16 x 256 vertical gradients, Bilinear, uncompressed, Clamp, no mips)
// then sets the TextureImporter and lets GreyboxKit.GetMaterial assign _BaseMap + tiling.
//
// Palette base colours come from GreyboxKit.Entry(id).Hex, so texture and material never drift.
// Editor-only; UnityEngine / UnityEditor APIs only. Ran in Unity 6000.7.1f1 on 2026-12-27 (Ashford + City B builds):
// TextureImporter settings, EncodeToPNG and ImportAsset all executed without errors.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    public static class PixelTextures
    {
        public const string Folder = "Assets/_Project/Art/Textures";
        public const int PixelSize = 128;
        public const int SkyWidth = 16;
        public const int SkyHeight = 256;

        public sealed class TexSpec
        {
            public readonly MatId Id;
            public readonly string AssetName; // PNG file name without extension
            public readonly int TilesX;       // _BaseMap tiling (repeats per cube face)
            public readonly int TilesY;
            public readonly string Style;

            public TexSpec(MatId id, string assetName, int tilesX, int tilesY, string style)
            {
                Id = id;
                AssetName = assetName;
                TilesX = tilesX;
                TilesY = tilesY;
                Style = style;
            }
        }

        /// <summary>One 128 px pixel texture per surface slot (TrimDark and SignNeon stay flat colour). Mirrors palette.md sec. 1.1.</summary>
        public static readonly TexSpec[] Specs =
        {
            new TexSpec(MatId.WallPrimary,   "T_Stucco",      4,  4, "sun-bleached stucco: blotches + cracks"),
            new TexSpec(MatId.WallSecondary, "T_Brick",       8,  4, "dusty brick: 8 rows x 6 bricks, staggered, mortar"),
            new TexSpec(MatId.GroundDirt,    "T_Dirt",       16, 16, "dust: speckle + pebbles"),
            new TexSpec(MatId.WallConcrete,  "T_Concrete",    4,  4, "weathered concrete: speckle + cracks"),
            new TexSpec(MatId.Sidewalk,      "T_Sidewalk",    8,  8, "paving slabs: joints + speckle"),
            new TexSpec(MatId.Asphalt,       "T_Asphalt",     8,  8, "asphalt: grain + cracks"),
            new TexSpec(MatId.MetalRust,     "T_RustMetal",   2,  2, "corrugated tin + rust blotches"),
            new TexSpec(MatId.WoodDark,      "T_Wood",        2,  2, "dark planks: seams + grain"),
            new TexSpec(MatId.GlassDark,     "T_Glass",       2,  2, "dark glass: sheen streaks + frame grid"),
            new TexSpec(MatId.GlowWarm,      "T_Glow",        1,  1, "warm glow: dithered bands"),
            new TexSpec(MatId.AccentA,       "T_AccentDust",  2,  2, "sun-bleached painted planks, worn"),
            new TexSpec(MatId.AccentB,       "T_AccentRust",  4,  4, "corrugated rusted-amber tin"),
        };

        // Sky gradient stops: position 0 = zenith (top row of the PNG), 1 = below the horizon (bottom row).
        // Mirrors docs/art/palette.md sec. 4.3; the generated gradient texture is 16 x 256 px.
        public static readonly float[] SkyDuskStopPos = { 0.00f, 0.35f, 0.62f, 0.78f, 0.86f, 1.00f };
        public static readonly string[] SkyDuskHex = { "#150D2E", "#44205A", "#8A3A5E", "#E27B3C", "#A24E30", "#241428" };
        public static readonly float[] SkyDayStopPos = { 0.00f, 0.55f, 0.80f, 1.00f };
        public static readonly string[] SkyDayHex = { "#4F86C6", "#9FC2DE", "#EAD6AE", "#A98460" };

        // ---------------------------------------------------------------------------------------
        //  Lookups
        // ---------------------------------------------------------------------------------------
        public static TexSpec Spec(MatId id)
        {
            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].Id == id) return Specs[i];
            }
            return null;
        }

        public static bool HasTexture(MatId id) { return Spec(id) != null; }

        public static string AssetPath(MatId id) { return Folder + "/" + Spec(id).AssetName + ".png"; }

        public static string AssetPath(string assetName) { return Folder + "/" + assetName + ".png"; }

        // ---------------------------------------------------------------------------------------
        //  Entry point called by the builder (idempotent: creates missing PNGs, then fixes importer settings)
        // ---------------------------------------------------------------------------------------
        public static void EnsureAll()
        {
            GreyboxKit.EnsureFolder(Folder);
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder); // real folder on disk before File.WriteAllBytes
            for (int i = 0; i < Specs.Length; i++) EnsurePixelTexture(Specs[i]);
            EnsureSkyTexture("Sky_Dusk_Gradient", SkyDuskStopPos, SkyDuskHex);
            EnsureSkyTexture("Sky_Day_Gradient", SkyDayStopPos, SkyDayHex);
        }

        static void EnsurePixelTexture(TexSpec spec)
        {
            string path = Folder + "/" + spec.AssetName + ".png";
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(PixelSize, PixelSize, TextureFormat.RGBA32, false);
                tex.SetPixels32(CreatePixels(spec));
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
            if (imp.filterMode != FilterMode.Point) { imp.filterMode = FilterMode.Point; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (imp.maxTextureSize != PixelSize) { imp.maxTextureSize = PixelSize; dirty = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (imp.anisoLevel != 0) { imp.anisoLevel = 0; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        static void EnsureSkyTexture(string assetName, float[] stopPos, string[] stopHex)
        {
            string path = Folder + "/" + assetName + ".png";
            if (!File.Exists(path))
            {
                Texture2D tex = new Texture2D(SkyWidth, SkyHeight, TextureFormat.RGBA32, false);
                tex.SetPixels32(CreateSkyPixels(SkyHeight, stopPos, stopHex));
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; dirty = true; }
            if (imp.filterMode != FilterMode.Bilinear) { imp.filterMode = FilterMode.Bilinear; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (imp.maxTextureSize != SkyHeight) { imp.maxTextureSize = SkyHeight; dirty = true; }
            if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
            if (!imp.sRGBTexture) { imp.sRGBTexture = true; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        // ---------------------------------------------------------------------------------------
        //  Sky gradient
        // ---------------------------------------------------------------------------------------
        static Color32[] CreateSkyPixels(int height, float[] stopPos, string[] stopHex)
        {
            Color[] stops = new Color[stopHex.Length];
            for (int i = 0; i < stopHex.Length; i++) stops[i] = GreyboxKit.ParseHex(stopHex[i]);
            Color32[] px = new Color32[SkyWidth * height];
            for (int y = 0; y < height; y++)
            {
                float pos = 1f - (float)y / (height - 1); // y = 0 is the bottom PNG row = below the horizon; top row = zenith
                Color c = SampleGradient(stops, stopPos, pos);
                int r = Mathf.RoundToInt(c.r * 255f), g = Mathf.RoundToInt(c.g * 255f), b = Mathf.RoundToInt(c.b * 255f);
                for (int x = 0; x < SkyWidth; x++)
                {
                    int d = ((x + y) & 1) == 0 ? 1 : 0; // 2 px checker dither against 8-bit banding
                    px[y * SkyWidth + x] = Make(r + d, g + d, b + d);
                }
            }
            return px;
        }

        static Color SampleGradient(Color[] stops, float[] pos, float t)
        {
            if (t <= pos[0]) return stops[0];
            for (int i = 1; i < pos.Length; i++)
            {
                if (t <= pos[i])
                {
                    float k = (t - pos[i - 1]) / (pos[i] - pos[i - 1]);
                    return Color.Lerp(stops[i - 1], stops[i], k);
                }
            }
            return stops[stops.Length - 1];
        }

        // ---------------------------------------------------------------------------------------
        //  Pixel textures (seeded, deterministic: same bytes on every run)
        // ---------------------------------------------------------------------------------------
        static Color32[] CreatePixels(TexSpec spec)
        {
            int n = PixelSize;
            Color32[] px = new Color32[n * n];
            Color32 b = BaseColor(spec.Id);
            int br = b.r, bg = b.g, bb = b.b;
            System.Random rng = new System.Random(7919 * (1 + IndexOf(spec)));
            switch (spec.Id)
            {
                case MatId.WallPrimary: // stucco
                    FillNoise(px, br, bg, bb, 9, rng);
                    Blotches(px, n, 12, 9, 20, -14, -12, -10, rng);
                    Cracks(px, n, 6, 14, 36, -46, rng);
                    break;
                case MatId.WallSecondary: // brick
                    Brick(px, n, br, bg, bb, rng);
                    break;
                case MatId.GroundDirt:
                    FillNoise(px, br, bg, bb, 13, rng);
                    Blotches(px, n, 14, 8, 18, -12, -9, -6, rng);
                    Speckles(px, n, 60, 1, -22, rng);
                    Speckles(px, n, 50, 1, 20, rng);
                    break;
                case MatId.WallConcrete:
                    FillNoise(px, br, bg, bb, 8, rng);
                    Blotches(px, n, 8, 10, 22, -10, -9, -8, rng);
                    Cracks(px, n, 4, 16, 30, -40, rng);
                    break;
                case MatId.Sidewalk:
                    Joints(px, n, br, bg, bb, 7, 64, 2, -34, rng);
                    break;
                case MatId.Asphalt:
                    FillNoiseBlocks(px, br, bg, bb, 9, 2, rng);
                    Speckles(px, n, 90, 1, 16, rng);
                    Cracks(px, n, 5, 14, 34, 24, rng);
                    break;
                case MatId.MetalRust:
                    Corrugated(px, n, br, bg, bb, 8, 0.80f, rng);
                    Blotches(px, n, 12, 5, 14, -30, -18, -12, rng);
                    Speckles(px, n, 70, 1, -26, rng);
                    break;
                case MatId.WoodDark:
                    Planks(px, n, br, bg, bb, 4, rng);
                    break;
                case MatId.GlassDark:
                    Glass(px, n, br, bg, bb, rng);
                    break;
                case MatId.GlowWarm:
                    Glow(px, n, br, bg, bb);
                    break;
                case MatId.AccentA:
                    Planks(px, n, br, bg, bb, 6, rng);
                    Blotches(px, n, 6, 6, 12, 10, 9, 8, rng);
                    break;
                case MatId.AccentB:
                    Corrugated(px, n, br, bg, bb, 8, 0.78f, rng);
                    Speckles(px, n, 40, 1, -24, rng);
                    break;
                default:
                    for (int i = 0; i < px.Length; i++) px[i] = Make(br, bg, bb);
                    break;
            }
            return px;
        }

        static int IndexOf(TexSpec spec)
        {
            for (int i = 0; i < Specs.Length; i++) if (Specs[i] == spec) return i;
            return 0;
        }

        static int ClampInt(int v) { return v < 0 ? 0 : (v > 255 ? 255 : v); }

        static Color32 Make(int r, int g, int b) { return new Color32((byte)ClampInt(r), (byte)ClampInt(g), (byte)ClampInt(b), 255); }

        static Color32 BaseColor(MatId id)
        {
            Color c = GreyboxKit.ParseHex(GreyboxKit.Entry(id).Hex);
            return Make(Mathf.RoundToInt(c.r * 255f), Mathf.RoundToInt(c.g * 255f), Mathf.RoundToInt(c.b * 255f));
        }

        static int Jit(System.Random rng, int amp) { return rng.Next(-amp, amp + 1); }

        static void FillNoise(Color32[] px, int r, int g, int b, int amp, System.Random rng)
        {
            for (int i = 0; i < px.Length; i++) { int j = Jit(rng, amp); px[i] = Make(r + j, g + j, b + j); }
        }

        static void FillNoiseBlocks(Color32[] px, int r, int g, int b, int amp, int block, System.Random rng)
        {
            int n = PixelSize;
            for (int by = 0; by < n; by += block)
            {
                for (int bx = 0; bx < n; bx += block)
                {
                    int j = Jit(rng, amp);
                    for (int y = by; y < by + block && y < n; y++)
                        for (int x = bx; x < bx + block && x < n; x++)
                            px[y * n + x] = Make(r + j, g + j, b + j);
                }
            }
        }

        static void Blotches(Color32[] px, int n, int count, int minR, int maxR, int dr, int dg, int db, System.Random rng)
        {
            for (int k = 0; k < count; k++)
            {
                int cx = rng.Next(n), cy = rng.Next(n), rad = rng.Next(minR, maxR + 1);
                int r2 = rad * rad;
                for (int dy = -rad; dy <= rad; dy++)
                {
                    for (int dx = -rad; dx <= rad; dx++)
                    {
                        if (dx * dx + dy * dy > r2) continue;
                        int x = ((cx + dx) % n + n) % n, y = ((cy + dy) % n + n) % n;
                        Color32 c = px[y * n + x];
                        px[y * n + x] = Make(c.r + dr, c.g + dg, c.b + db);
                    }
                }
            }
        }

        static void Speckles(Color32[] px, int n, int count, int size, int delta, System.Random rng)
        {
            for (int k = 0; k < count; k++)
            {
                int cx = rng.Next(n), cy = rng.Next(n);
                for (int dy = 0; dy < size; dy++)
                {
                    for (int dx = 0; dx < size; dx++)
                    {
                        int x = (cx + dx) % n, y = (cy + dy) % n;
                        Color32 c = px[y * n + x];
                        px[y * n + x] = Make(c.r + delta, c.g + delta, c.b + delta);
                    }
                }
            }
        }

        static void Cracks(Color32[] px, int n, int count, int minLen, int maxLen, int delta, System.Random rng)
        {
            for (int k = 0; k < count; k++)
            {
                int x = rng.Next(n), y = rng.Next(n);
                int len = rng.Next(minLen, maxLen + 1);
                int dir = rng.Next(4);
                for (int s = 0; s < len; s++)
                {
                    int cx = ((x % n) + n) % n, cy = ((y % n) + n) % n;
                    Color32 c = px[cy * n + cx];
                    px[cy * n + cx] = Make(c.r + delta, c.g + delta, c.b + delta);
                    if (rng.Next(3) == 0) dir = rng.Next(4);
                    if (dir == 0) x++; else if (dir == 1) x--; else if (dir == 2) y++; else y--;
                }
            }
        }

        static void Brick(Color32[] px, int n, int r, int g, int b, System.Random rng)
        {
            const int rows = 8, cols = 6;
            int rowH = n / rows;   // 16
            int brickW = n / cols; // 21
            int mr = (int)(r * 0.58f), mg = (int)(g * 0.58f), mb = (int)(b * 0.58f);
            for (int y = 0; y < n; y++)
            {
                int row = y / rowH;
                int yIn = y % rowH;
                int shift = (row % 2) * (brickW / 2);
                for (int x = 0; x < n; x++)
                {
                    int xs = (x + shift) % n;
                    int col = xs / brickW;
                    int xIn = xs % brickW;
                    if (yIn == 0 || xIn == 0) { px[y * n + x] = Make(mr, mg, mb); continue; }
                    int h = (row * 73 + col * 151 + 17) & 15;
                    int tone = (h - 7) * 2; // -14..+16 per brick
                    if (h == 3) tone = -28;
                    if (h == 11) tone = 20;
                    int j = Jit(rng, 6);
                    px[y * n + x] = Make(r + tone + j, g + tone + j, b + tone + j);
                }
            }
        }

        static void Joints(Color32[] px, int n, int r, int g, int b, int amp, int slab, int jointW, int jointDelta, System.Random rng)
        {
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int j = Jit(rng, amp);
                    int t = ((x % slab) < jointW || (y % slab) < jointW) ? jointDelta : 0;
                    px[y * n + x] = Make(r + j + t, g + j + t, b + j + t);
                }
            }
        }

        static void Planks(Color32[] px, int n, int r, int g, int b, int planks, System.Random rng)
        {
            int plankH = n / planks;
            for (int y = 0; y < n; y++)
            {
                int p = y / plankH;
                int yIn = y % plankH;
                int plankTone = ((p * 37) % 13 - 6) * 2; // -12..+12 per plank
                int streak = (((y * 31 + p * 17) % 11) - 5) * 2;
                bool seam = yIn == 0 || yIn == plankH - 1;
                for (int x = 0; x < n; x++)
                {
                    int j = Jit(rng, 4);
                    int t = seam ? -30 : plankTone + streak / 2;
                    px[y * n + x] = Make(r + t + j, g + t + j, b + t + j);
                }
            }
        }

        static void Corrugated(Color32[] px, int n, int r, int g, int b, int period, float dark, System.Random rng)
        {
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float f = (x % period) < (period / 2) ? 1.0f : dark;
                    int j = Jit(rng, 6);
                    px[y * n + x] = Make((int)(r * f) + j, (int)(g * f) + j, (int)(b * f) + j);
                }
            }
        }

        static void Glass(Color32[] px, int n, int r, int g, int b, System.Random rng)
        {
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int sheen = ((x + y) % 32) < 5 ? 12 : 0;
                    bool frame = (x % 64) < 2 || (y % 64) < 2;
                    int t = frame ? -18 : sheen + Jit(rng, 3);
                    px[y * n + x] = Make(r + t, g + t, b + t);
                }
            }
        }

        static void Glow(Color32[] px, int n, int r, int g, int b)
        {
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int t = (((y / 16) % 2 == 0) ? 4 : -4) + ((((x + y) & 1) == 0) ? 2 : -2);
                    px[y * n + x] = Make(r + t, g + t, b + t);
                }
            }
        }
    }
}
