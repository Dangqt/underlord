// VisualToneBuilder.cs - UNDERLORD VT-01 (visual tone pass) + VT-06 (contrast / crush fixes).
//
// Menu:  Underlord/Apply Visual Tone Pass   (-executeMethod Underlord.EditorTools.VisualToneBuilder.Apply)
//
// Run order: LightingPassBuilder.Apply -> VisualToneBuilder.Apply -> BakeBuilder.BakeLighting -> BuildScript.BuildMac.
// Also after CharacterImportBuilder.Build (that builder resets character materials to URP Lit) and after
// GrowRoomBuilder.Build / SignageBuilder.Build. Idempotent: every material / asset / scene root is looked up by
// name and updated in place; Lighting_Probes and Wet_Puddles are destroyed + rebuilt on every run.
//
// What Apply() does:
//   1. Color space Gamma -> Linear (VT-06: ProjectSettings m_ActiveColorSpace was 0). First run reimports textures.
//   2. Proc detail maps Art/Textures/Proc/T_PN_<S>_{Base,Normal,MRA}.png for S = Stucco, Brick, Wood, Corrugated,
//      MetalRust, Asphalt, Sidewalk, DustGround, Siding, RoofShingle: Base sRGB ON, Normal NormalMap (sRGB off), MRA +
//      Occ linear (sRGB OFF), all Repeat / mips / aniso 4 / max 512 / CompressedHQ. URP Lit samples occlusion from G
//      and the MRA layout is R = AO, G = roughness, B = 0, A = tempered smoothness (CC0 normalisation pass: floors /
//      ground 0.22, wood / metal / masonry 0.40), so the builder derives T_PN_<S>_Occ.png (R = G = B = MRA.R = cavity
//      AO) for _OcclusionMap. The MRA is NOT bound as _MetallicGlossMap (see 3).
//   3. World / home materials -> URP Lit + _BaseMap = Base (near-white detail, _BaseColor tint untouched),
//      _BumpMap = Normal (_NORMALMAP, _BumpScale 0.7-1.1), _OcclusionMap = Occ (_OCCLUSIONMAP, 0.85-1.0),
//      _MetallicGlossMap = null and _METALLICSPECGLOSSMAP OFF: URP 17 Lit reads metallic = _MetallicGlossMap.r
//      directly (MetallicSpecGloss.hlsl: metallic = specGloss.r, the _Metallic scalar is only used without a map), so
//      the old MRA binding (R = AO 0.6..1.0) made every non-metal material metallic ~AO and smoothness = MRA.A x
//      _Smoothness (up to 0.81) -> the mirror-glossy floor glare. Now scalar _Metallic (0 for every non-metal family;
//      0.25 / 0.50 / 0.60 / 0.65 for Rust / house metal / MetalRust / metal) and scalar _Smoothness (0..1 absolute:
//      floors 0.18-0.20, wood / brick / stucco / siding / roof 0.24-0.26, corrugated / rust 0.48-0.50), with
//      _SmoothnessTextureChannel 0. Tiling = the material's existing _BaseMap scale where it had one (greybox cubes
//      have 0..1 per-face UVs, so tiling is face-relative); house materials (no prior map) get per-family tilings.
//      Sky_*, *_Glow, *_Sign_Neon, glass and the Growroom materials are left alone (M_Grow_* only goes through the
//      VT-06 albedo clamp + the grow-door material override).
//   4. VT-06 albedo audit for Ashford_* / Kit_* / CityB_* / M_House_* / M_Grow_*: brightest sRGB channel > 0.82
//      scaled to 0.82; luma < 0.08 lifted to 0.08 (hue kept); emissive / sky / glow / sign-neon skipped; each change
//      logged (old -> new). Grow-room door (flat white clip): the Sign_GrowRoom_Board face material M_Sign_GrowRoom
//      (the only pure-white grow-room material; GrowRoomBuilder builds the doorway as an open gap in its
//      Kit_Wall_Concrete front wall, no door slab) gets _BaseColor #C8C4BC. Surface tint audit: Kit_Asphalt /
//      M_House_Asphalt _BaseColor = (0.50, 0.49, 0.50) (sec. 14.8; 0.40, 0.39, 0.40 in sec. 14; (0.27, 0.26, 0.27) in sec. 13 - neutral-warm,
//      no blue / green cast; the road at 2.8 % effective reflectance read ~1-7 luma at dusk); Ashford_Ground_Dirt /
//      CityB_Ground_Dirt / Kit_Concrete_Sidewalk keep R >= G >= B.
//   5. Character materials Art/Materials/Characters/M_<Key>_<role>.mat: skin / cloth / hair roles switch to
//      Shader "Underlord/CharacterTone" (Assets/_Project/Shaders/CharacterTone.shader) with the SSS + rim params;
//      eye / sclera / mouth / stubble / shoes / belt / wood / metal / gold / lens / glasses / bottle / label stay on
//      URP Lit, and any material with a _BaseMap (Darlene's plaid top) stays on URP Lit too.
//   6. Post profile Settings/Lighting/Ashford_PostProfile.asset: ACES kept; ColorAdjustments 0.00 / +6 / -4 /
//      #F4F1EE; WhiteBalance -6 / 0; Bloom 1.20 / 0.30 / 0.60; Vignette 0.22 / 0.40; ShadowsMidtonesHighlights
//      shadows (0.94, 0.97, 1.08) highlights (1.06, 1.02, 0.95); + ScreenSpaceAmbientOcclusionVolumeOverride
//      (the URP 17.7 SSAO driver): mode SSAO, quality High, intensity 1.4, radius 0.45, direct 0.35, falloffDistance
//      12 m (URP's falloff is a distance, default 100 m), depth normals.
//   7. Underlord_URP_Asset.asset: main light shadowmap 4096 (was 2048), soft shadows on, soft shadow quality High
//      (3), shadowDistance 65 / 4 cascades untouched; Dusk_Sun shadows Soft, strength 0.90 (LightingPassBuilder).
//   8. Underlord_URP_Renderer.asset: adds the ScreenSpaceAmbientOcclusion renderer feature once (m_RendererFeatures +
//      m_RendererFeatureMap local file id, m_Settings serialized: Intensity 1.4, Radius 0.45, Falloff 0.35,
//      DirectLightingStrength 0.35, Samples High, Source DepthNormals, BlueNoise, NormalSamples Medium). Guarded:
//      any API difference -> "[VisualTone] ssao skipped: ..." note, the rest still applies.
//   9. Scene City_Ashford.unity: scene root Lighting_Probes with 5 realtime box-projected ReflectionProbes (mode
//      Realtime, refresh OnAwake, AllFacesAtOnce, 128 px, HDR, cullingMask ~(1<<4), near 0.1 / far 40): MotelRoom,
//      SpurBar, Hardware, AlleyStill, GrowRoom; scene root Wet_Puddles with 6 flat quads Wet_Puddle_1..6 on layer 4
//      (Water) with Art/Materials/M_Puddle.mat (Underlord/PuddleWet, Rocco VT-02) + PlanarReflectionSurface
//      (resolved by name; a note when the type / shader is not there yet).
//
// Editor-only (UnityEditor + UnityEngine + URP runtime + UnityEngine.Rendering). NOT yet run in the Unity Editor:
// compiled with csc against the real Unity 6000.7.1f1 assemblies + Library/ScriptAssemblies; the main agent runs the
// chain, the probes and iterates on the numbers below.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    /// <summary>VT-01 + VT-06: procedural detail maps, SSAO, soft shadows, ACES grade retune, CharacterTone shader,
    /// Linear colour space, ambient / probes / puddles.</summary>
    public static class VisualToneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string ArtFolder = "Assets/_Project/Art";
        public const string ProcFolder = ArtFolder + "/Textures/Proc";
        public const string MicroFolder = ArtFolder + "/Textures/Micro";
        public const string VehiclesTexFolder = ArtFolder + "/Textures/Vehicles";
        public const string MatFolder = ArtFolder + "/Materials";
        public const string HousesMatFolder = MatFolder + "/Houses";
        public const string GrowMatFolder = MatFolder + "/Growroom";
        public const string CharMatFolder = MatFolder + "/Characters";
        public const string ProfilePath = "Assets/_Project/Settings/Lighting/Ashford_PostProfile.asset";
        public const string UrpAssetPath = "Assets/_Project/Settings/URP/Underlord_URP_Asset.asset";
        public const string UrpRendererPath = "Assets/_Project/Settings/URP/Underlord_URP_Renderer.asset";
        public const string CharacterToneShaderName = "Underlord/CharacterTone";
        public const string CharacterToneShaderPath = "Assets/_Project/Shaders/CharacterTone.shader";
        public const string PuddleMatPath = MatFolder + "/M_Puddle.mat";
        public const string PuddleShaderName = "Underlord/PuddleWet";
        public const string PuddleShaderPath = "Assets/_Project/Shaders/PuddleWet.shader";
        public const string ProbesRootName = "Lighting_Probes";
        public const string PuddlesRootName = "Wet_Puddles";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string PlanarTypeName = "Underlord.Gameplay.PlanarReflectionSurface";
        public const int WaterLayer = 4;

        // ---- VT-06 albedo audit limits (raw _BaseColor, i.e. sRGB values as authored) ----
        public const float AlbedoMaxChannel = 0.82f;
        public const float AlbedoLiftLuma = 0.08f;           // CC0 normalisation pass: floor 0.07 / 0.08
        // ---- CC0 normalisation pass (docs/art/visual-tone.md sec. 12.3) ----
        public const string GrowRoomDoorHex = "#C8C4BC";     // 0.784, 0.769, 0.737 - M_Sign_GrowRoom _BaseColor (door / board over the grow-room doorway)
        // sec. 14 addendum: tint 0.27 -> 0.40 luma; sec. 14.8 (probe21): 0.40 -> 0.50 luma (linear albedo 0.1329 -> 0.2078,
        // effective reflectance 5.8 % -> 10.0 %) so the road reads >= 20 luma under fill + the widened street lamps; neutral
        // hue (R >= G, B = R) kept, matches DayNightRigBuilder.AsphaltTargetLuma (0.4928).
        public static readonly Color AsphaltTint = new Color(0.50f, 0.49f, 0.50f, 1f); // neutral-warm road tint (sec. 14: 0.40; sec. 13: (0.27, 0.26, 0.27))
        // scalar _Smoothness by surface (URP Lit: with no _MetallicGlossMap smoothness = _Smoothness directly)
        public const float SmoothFloor = 0.20f, SmoothDust = 0.18f, SmoothMasonry = 0.24f, SmoothWood = 0.26f, SmoothMetal = 0.50f, SmoothRust = 0.48f;

        // ---- proc texture import ----
        public const int ProcMaxSize = 1024, ProcAniso = 4;

        // ---- SSAO (renderer feature m_Settings + volume override) ----
        public const float SsaoIntensity = 1.4f, SsaoRadius = 0.45f, SsaoFalloff = 0.35f, SsaoDirect = 0.35f;
        public const float SsaoVolumeFalloffDistance = 12f; // URP 17.7 falloff is a distance in metres (default 100)

        // ---- shadows ----
        public const int MainLightShadowmapResolution = 2048; // perf pass: 4096 -> 2048 (LightingPassBuilder keeps the same)
        public const int SoftShadowQualityHigh = 3; // URP SoftShadowQuality: 0 UsePipelineSettings, 1 Low, 2 Medium, 3 High

        // ---- puddles (Rocco VT-02, Underlord/PuddleWet) ----
        public const string PuddleTintHex = "#20242E";
        public const float PuddleAlpha = 0.5f, PuddleCausticsStrength = 0.55f, PuddleFresnelPower = 2.5f, PuddleFresnelBoost = 1.2f;
        public const float PuddleDistort = 0.012f, PuddleRippleSpeed = 0.35f, PuddleCausticsScale = 6f, PuddleCausticsSpeed = 0.25f;

        // =====================================================================================================
        //  DATA: surfaces, material specs, probes, puddles
        // =====================================================================================================
        private enum Surface { Stucco, Brick, Wood, Corrugated, MetalRust, Asphalt, Sidewalk, DustGround, Siding, RoofShingle }
        private static readonly string[] SurfaceNames = { "Stucco", "Brick", "Wood", "Corrugated", "MetalRust", "Asphalt", "Sidewalk", "DustGround", "Siding", "RoofShingle" };

        private sealed class MatSpec
        {
            public string Name, Folder, Family;
            public Surface Surface;
            public float TileX, TileY, Bump, Occlusion, Smoothness, Metallic;
        }

        private static MatSpec M(string name, string family, Surface s, float tileX, float tileY, float bump, float occl, float smoothness = 0f, float metallic = 0f, string folder = "")
        {
            MatSpec m = new MatSpec();
            m.Name = name; m.Folder = folder; m.Family = family; m.Surface = s;
            m.TileX = tileX; m.TileY = tileY; m.Bump = bump; m.Occlusion = occl; m.Smoothness = smoothness; m.Metallic = metallic;
            return m;
        }

        /// <summary>Scalar _Smoothness (0..1) for a surface: floors / ground 0.18-0.20, stucco / brick / wood / siding /
        /// roof 0.24-0.26, corrugated / metal rust 0.48-0.50. Used when the MatSpec carries no explicit smoothness.</summary>
        private static float SmoothnessFor(Surface s)
        {
            switch (s)
            {
                case Surface.Asphalt: return SmoothFloor;
                case Surface.Sidewalk: return SmoothFloor;
                case Surface.DustGround: return SmoothDust;
                case Surface.Stucco: return SmoothMasonry;
                case Surface.Brick: return SmoothWood + 0.0f;   // 0.26
                case Surface.Wood: return SmoothWood;
                case Surface.Siding: return SmoothWood;
                case Surface.RoofShingle: return SmoothMasonry;
                case Surface.Corrugated: return SmoothMetal;
                case Surface.MetalRust: return SmoothRust;
                default: return SmoothFloor;
            }
        }

        private static List<MatSpec> BuildSpecs()
        {
            List<MatSpec> l = new List<MatSpec>();
            // ---- world / kit materials (Art/Materials) - tiling = the existing _BaseMap scale (per-face UV cubes) ----
            l.Add(M("Ashford_Wall_Primary",   "Wall",       Surface.Stucco,     4f, 4f, 0.85f, 0.90f));
            l.Add(M("Ashford_Wall_Secondary", "Brick",      Surface.Brick,      8f, 4f, 1.00f, 0.95f));
            l.Add(M("Ashford_Accent_Dust",    "Trim",       Surface.Stucco,     2f, 2f, 0.70f, 0.85f));
            l.Add(M("Ashford_Accent_Rust",    "Rust",       Surface.MetalRust,  4f, 4f, 1.00f, 0.90f, 0.48f, 0.25f));
            l.Add(M("Ashford_Ground_Dirt",    "Ground",     Surface.DustGround, 16f, 16f, 0.80f, 1.00f));
            l.Add(M("Kit_Wall_Concrete",      "Wall",       Surface.Stucco,     4f, 4f, 0.90f, 0.90f));
            l.Add(M("Kit_Concrete_Sidewalk",  "Ground",     Surface.Sidewalk,   8f, 8f, 0.90f, 0.90f));
            l.Add(M("Kit_Asphalt",            "Road",       Surface.Asphalt,    8f, 8f, 1.10f, 1.00f, 0.20f));
            l.Add(M("Kit_Wood_Dark",          "Wood",       Surface.Wood,       2f, 2f, 0.90f, 0.90f));
            l.Add(M("Kit_Metal_Rust",         "MetalRust",  Surface.MetalRust,  2f, 2f, 1.00f, 0.90f, 0.50f, 0.60f));
            l.Add(M("Kit_Trim_Dark",          "Trim",       Surface.Wood,       2f, 2f, 0.75f, 0.85f));
            // City B shares the kit (same surfaces / tints differ) - mapped so the City B greybox stays consistent.
            l.Add(M("CityB_Wall_Primary",     "Wall",       Surface.Stucco,     4f, 4f, 0.85f, 0.90f));
            l.Add(M("CityB_Wall_Secondary",   "Brick",      Surface.Brick,      8f, 4f, 1.00f, 0.95f));
            l.Add(M("CityB_Accent_A",         "Trim",       Surface.Stucco,     2f, 2f, 0.70f, 0.85f));
            l.Add(M("CityB_Accent_B",         "Rust",       Surface.MetalRust,  4f, 4f, 1.00f, 0.90f, 0.48f, 0.25f));
            l.Add(M("CityB_Ground_Dirt",      "Ground",     Surface.DustGround, 16f, 16f, 0.80f, 1.00f));
            // ---- houses (Art/Materials/Houses) - no prior _BaseMap map -> per-family tiling for 0..1-per-face UVs ----
            l.Add(M("M_House_Asphalt",        "Road",       Surface.Asphalt,    4f, 4f, 1.10f, 1.00f, 0.20f, 0f, "Houses"));
            for (int i = 1; i <= 2; i++) l.Add(M("M_House_Brick_0" + i, "Brick", Surface.Brick, 2f, 2f, 1.00f, 0.95f, 0f, 0f, "Houses"));
            for (int i = 1; i <= 5; i++) l.Add(M("M_House_Door_0" + i, "Trim", Surface.Wood, 1f, 1f, 0.80f, 0.85f, 0f, 0f, "Houses"));
            l.Add(M("M_House_Foundation",     "Ground",     Surface.Sidewalk,   3f, 3f, 0.90f, 0.90f, 0f, 0f, "Houses"));
            l.Add(M("M_House_Metal",          "Metal",      Surface.Corrugated, 1f, 1f, 0.90f, 0.90f, 0.50f, 0.65f, "Houses"));
            l.Add(M("M_House_Metal_Dark",     "Metal",      Surface.Corrugated, 1f, 1f, 0.90f, 0.90f, 0.50f, 0.65f, "Houses"));
            l.Add(M("M_House_Porch",          "Wood",       Surface.Wood,       2f, 2f, 0.90f, 0.90f, 0f, 0f, "Houses"));
            l.Add(M("M_House_PorchStep",      "Wood",       Surface.Wood,       2f, 2f, 0.90f, 0.90f, 0f, 0f, "Houses"));
            for (int i = 1; i <= 5; i++) l.Add(M("M_House_Roof_0" + i, "Roof", Surface.RoofShingle, 3f, 3f, 1.00f, 0.95f, 0f, 0f, "Houses"));
            for (int i = 1; i <= 11; i++) l.Add(M("M_House_Siding_" + (i < 10 ? "0" + i : i.ToString()), "Siding", Surface.Siding, 2f, 2f, 0.90f, 0.90f, 0f, 0f, "Houses"));
            for (int i = 1; i <= 3; i++) l.Add(M("M_House_Trim_0" + i, "Trim", Surface.Wood, 2f, 2f, 0.80f, 0.85f, 0f, 0f, "Houses"));
            return l;
        }

        /// <summary>Scene-root-relative world boxes for the realtime reflection probes: Position = box centre.</summary>
        private struct ProbeSpec
        {
            public string Name; public Vector3 Position, Size;
            public ProbeSpec(string name, float x, float y, float z, float sx, float sy, float sz) { Name = name; Position = new Vector3(x, y, z); Size = new Vector3(sx, sy, sz); }
        }

        // Read from AshfordGreyboxBuilder.cs + GrowRoomBuilder.cs:
        //   Motel room 8 interior x 39.1..43.8, z 50.2..55.8, floor 0.10, ceiling 3.30 -> centre (41.45, 1.70, 53.0)
        //   Spur bar (x 6..30, z 11.1..21.75, ceiling 4.30; counter x 10..22, z 14.2..14.9, stools z 15.45): customer side
        //     in front of the counter -> box x 11..22, y 0.1..3.5, z 15..21
        //   Hardware (x 34.25..57.75, z 4.25..21.75, ceiling 5.10): centre (46, 2.35, 13), box x 42.25..49.75, z 9.75..16.25
        //   Alley (x 30..34, z 6..22, floor 0.10, end wall 3.40; still prop at x 32.8..33.6, z 10.65..13.25): centre
        //     (32.0, 1.70, 12.0), box x 30.25..33.75, z 9.5..14.5
        //   GrowRoom interior x 44.7..47.9, z 53.0..57.6, floor 0.02, ceiling 2.82: centre (46.30, 1.32, 55.30)
        private static readonly ProbeSpec[] Probes =
        {
            new ProbeSpec("ReflectionProbe_MotelRoom",  41.45f, 1.70f, 53.00f,  4.6f, 2.5f, 4.4f),
            new ProbeSpec("ReflectionProbe_SpurBar",    16.50f, 1.80f, 18.00f, 11.0f, 3.4f, 6.0f),
            new ProbeSpec("ReflectionProbe_Hardware",   46.00f, 2.35f, 13.00f,  7.5f, 4.5f, 6.5f),
            new ProbeSpec("ReflectionProbe_AlleyStill", 32.00f, 1.70f, 12.00f,  3.5f, 3.2f, 5.0f),
            new ProbeSpec("ReflectionProbe_GrowRoom",   46.30f, 1.32f, 55.30f,  3.0f, 2.6f, 4.4f),
        };

        private struct PuddleSpec
        {
            public string Name; public Vector3 Position; public float ScaleX, ScaleZ, Yaw;
            public PuddleSpec(string name, float x, float y, float z, float sx, float sz, float yaw) { Name = name; Position = new Vector3(x, y, z); ScaleX = sx; ScaleZ = sz; Yaw = yaw; }
        }

        // Floor tops from AshfordGreyboxBuilder.cs / HouseDistrictBuilder.cs: alley floor 0.10, road 0.03, motel walkway
        // slab 0.10, lane slabs 0.05; every puddle sits +0.012 above its surface.
        //   1 alley near the still: (31.9, 0.112, 13.7) - x 30.8..33.0, z 13.0..14.4 (clear of the workbench x<=30.75 and
        //     the crate z<=13.25)
        //   2 main street in front of the Rusty Spur (x 6..30, front z 22): (17.0, 0.042, 25.4) on the road (z 24..36)
        //   3 main street mid-block near the hardware door (door x 44.75..47.25 at z 22): (46.0, 0.042, 26.4)
        //   4 motel walkway (slab x 4..44, z 47.4..50, vending at x 9.3..10.2 z 49.2..50, ice box x 24.6..25.5 z 49.2..50):
        //     (24.0, 0.112, 48.5) -> z 47.85..49.15
        //   5 residential lane A between House_06 (south row x 58.13..64.07) and House_44 (north row x 61.81..68.80):
        //     (62.5, 0.062, 50.0) on the lane slab (x 44.4..105.4, z 48.5..51.5)
        //   6 residential lane B (Residential_Lane_East x 90.4..119.4, z 13.2..16.2): (104.0, 0.062, 14.7)
        private static readonly PuddleSpec[] Puddles =
        {
            new PuddleSpec("Wet_Puddle_1", 31.90f, 0.112f, 13.70f, 2.2f, 1.4f,  8f),
            new PuddleSpec("Wet_Puddle_2", 17.00f, 0.042f, 25.40f, 3.2f, 1.6f,  3f),
            new PuddleSpec("Wet_Puddle_3", 46.00f, 0.042f, 26.40f, 3.0f, 1.5f, -5f),
            new PuddleSpec("Wet_Puddle_4", 24.00f, 0.112f, 48.50f, 2.8f, 1.3f,  0f),
            new PuddleSpec("Wet_Puddle_5", 62.50f, 0.062f, 50.00f, 2.6f, 1.4f,  0f),
            new PuddleSpec("Wet_Puddle_6", 104.0f, 0.062f, 14.70f, 2.6f, 1.2f,  0f),
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Apply Visual Tone Pass", false, 63)]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VisualTone] Exit Play Mode before running the visual tone pass.");
                return;
            }
            int warnings = 0, errors = 0;
            try
            {
                AssetDatabase.Refresh();

                // ---- 1. Color space: Gamma -> Linear (VT-06 root cause candidate: crushed shadows / clipped highlights) ----
                if (PlayerSettings.colorSpace != ColorSpace.Linear)
                {
                    PlayerSettings.colorSpace = ColorSpace.Linear;
                    Debug.Log("[VisualTone] colorSpace Gamma -> Linear (textures reimport)");
                }
                else Debug.Log("[VisualTone] colorSpace: already Linear");

                // ---- 2. Proc + Micro textures + Day/Night 2K skyboxes ----
                string procNote = ImportProcTextures(ref warnings);
                string microNote = ImportMicroTextures(ref warnings);
                string skyNote = ImportPhase2Skyboxes(ref warnings);

                // ---- 3. World / home materials + gameplay prop & dressing/vehicle materials ----
                string mapNote = MapWorldMaterials(ref warnings);
                string propNote = MapPropMaterials(ref warnings);
                string dressNote = MapDressingAndVehicleMaterials(ref warnings);

                // ---- 4. VT-06 albedo audit + CC0 normalisation tint audit ----
                string albedoNote = AuditAlbedo(ref warnings);
                string tintNote = NormalizeTints(ref warnings);

                // ---- 5. Characters -> Underlord/CharacterTone ----
                string charNote = ApplyCharacterTone(ref warnings);

                // ---- 6. Post profile (ACES grade retune + SMH + SSAO volume override) ----
                string postNote = RetunePost(ref warnings, ref errors);

                // ---- 7. URP shadows (4096 main shadowmap, soft shadows, soft shadow quality High) ----
                string shadowNote = TuneUrpShadows(ref warnings);

                // ---- 8. SSAO renderer feature ----
                string ssaoNote = EnsureSsaoFeature(ref warnings);

                // ---- 9. Scene: reflection probes + puddles ----
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    errors++;
                    Debug.LogError("[VisualTone] could not open " + ScenePath);
                    return;
                }
                string probeNote = BuildReflectionProbes(scene, ref warnings);
                string puddleNote = BuildPuddles(scene, ref warnings);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

                Debug.Log("[VisualTone] proc textures: " + procNote);
                Debug.Log("[VisualTone] micro textures: " + microNote);
                Debug.Log("[VisualTone] skyboxes: " + skyNote);
                Debug.Log("[VisualTone] materials: " + mapNote);
                Debug.Log("[VisualTone] prop materials: " + propNote);
                Debug.Log("[VisualTone] dressing & vehicle materials: " + dressNote);
                Debug.Log("[VisualTone] albedo audit: " + albedoNote);
                Debug.Log("[VisualTone] tint audit: " + tintNote);
                Debug.Log("[VisualTone] characters: " + charNote);
                Debug.Log("[VisualTone] post: " + postNote);
                Debug.Log("[VisualTone] shadows: " + shadowNote);
                Debug.Log("[VisualTone] ssao: " + ssaoNote);
                Debug.Log("[VisualTone] reflection probes: " + probeNote);
                Debug.Log("[VisualTone] puddles: " + puddleNote);
                Debug.Log("[VisualTone] applied: visual tone pass on " + ScenePath + " (scene saved " + saved + "); NEXT: re-bake lighting (Underlord.EditorTools.BakeBuilder.BakeLighting); warnings=" + warnings + " errors=" + errors);
            }
            catch (Exception ex)
            {
                Debug.LogError("[VisualTone] failed: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        // =====================================================================================================
        //  PROC TEXTURES (Base sRGB, Normal NormalMap, MetSmooth linear [R=Metallic, A=Smoothness], Occ linear [G=AO])
        // =====================================================================================================
        private static string ImportProcTextures(ref int warnings)
        {
            int baseOk = 0, normalOk = 0, metSmoothOk = 0, occOk = 0, reimported = 0;
            List<string> missing = new List<string>();
            for (int i = 0; i < SurfaceNames.Length; i++)
            {
                string s = SurfaceNames[i];
                string basePath = ProcFolder + "/T_PN_" + s + "_Base.png";
                string normalPath = ProcFolder + "/T_PN_" + s + "_Normal.png";
                string metSmoothPath = ProcFolder + "/T_PN_" + s + "_MetSmooth.png";
                string occPath = ProcFolder + "/T_PN_" + s + "_Occ.png";
                if (!File.Exists(FullPath(basePath))) { missing.Add(s + " Base"); } else if (ConfigureTexture(basePath, false, true, ref reimported)) baseOk++;
                if (!File.Exists(FullPath(normalPath))) { missing.Add(s + " Normal"); } else if (ConfigureTexture(normalPath, true, false, ref reimported)) normalOk++;
                if (!File.Exists(FullPath(metSmoothPath))) { missing.Add(s + " MetSmooth"); } else if (ConfigureTexture(metSmoothPath, false, false, ref reimported)) metSmoothOk++;
                if (!File.Exists(FullPath(occPath))) { missing.Add(s + " Occ"); } else if (ConfigureTexture(occPath, false, false, ref reimported)) occOk++;
            }
            if (missing.Count > 0) { warnings += missing.Count; Debug.LogWarning("[VisualTone] proc textures missing/unreadable: " + string.Join(", ", missing.ToArray())); }
            return SurfaceNames.Length + " surfaces (40 PNGs): Base sRGB " + baseOk + "/" + SurfaceNames.Length + ", Normal NormalMap " + normalOk + "/" + SurfaceNames.Length
                + ", MetSmooth linear (R=Metallic, A=Smoothness) " + metSmoothOk + "/" + SurfaceNames.Length + ", Occ linear (G=AO) " + occOk + "/" + SurfaceNames.Length
                + " - Repeat, mips, aniso " + ProcAniso + ", max " + ProcMaxSize + ", CompressedHQ; " + reimported + " importer(s) updated";
        }

        // =====================================================================================================
        //  PHASE 2: MICRO-DETAIL PBR TEXTURES (512 px shared Normal/MetSmooth/Occ for 79 gameplay props)
        // =====================================================================================================
        private static readonly string[] MicroFamilies = { "Metal", "Wood", "Fabric", "Surface" };

        private static string ImportMicroTextures(ref int warnings)
        {
            int ok = 0, reimported = 0;
            List<string> missing = new List<string>();
            for (int i = 0; i < MicroFamilies.Length; i++)
            {
                string f = MicroFamilies[i];
                string nrm = MicroFolder + "/T_Micro_" + f + "_Normal.png";
                string ms = MicroFolder + "/T_Micro_" + f + "_MetSmooth.png";
                string occ = MicroFolder + "/T_Micro_" + f + "_Occ.png";
                if (!File.Exists(FullPath(nrm))) missing.Add(f + " Normal"); else if (ConfigureTextureWithSize(nrm, true, false, 512, ref reimported)) ok++;
                if (!File.Exists(FullPath(ms))) missing.Add(f + " MetSmooth"); else if (ConfigureTextureWithSize(ms, false, false, 512, ref reimported)) ok++;
                if (!File.Exists(FullPath(occ))) missing.Add(f + " Occ"); else if (ConfigureTextureWithSize(occ, false, false, 512, ref reimported)) ok++;
            }
            if (missing.Count > 0) { warnings += missing.Count; Debug.LogWarning("[VisualTone] micro textures missing: " + string.Join(", ", missing.ToArray())); }
            return MicroFamilies.Length + " families (" + ok + "/12 PNGs, max 512, Repeat, mips, aniso " + ProcAniso + ", CompressedHQ; " + reimported + " updated)";
        }

        private static bool ConfigureTextureWithSize(string assetPath, bool normalMap, bool srgb, int maxSize, ref int reimported)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return false;
            bool dirty = false;
            TextureImporterType wantType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType) { ti.textureType = wantType; dirty = true; }
            bool wantSrgb = !normalMap && srgb;
            if (ti.sRGBTexture != wantSrgb) { ti.sRGBTexture = wantSrgb; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (ti.anisoLevel != ProcAniso) { ti.anisoLevel = ProcAniso; dirty = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; dirty = true; }
            if (ti.alphaIsTransparency) { ti.alphaIsTransparency = false; dirty = true; }
            if (!dirty) return true;
            ti.SaveAndReimport();
            reimported++;
            return true;
        }

        private static string ImportPhase2Skyboxes(ref int warnings)
        {
            Shader pano = Shader.Find("Skybox/Panoramic");
            string[] pairTex = { ArtFolder + "/Textures/T_Sky_Day_Equirect.png", ArtFolder + "/Textures/T_Sky_Night_Equirect.png" };
            string[] pairMat = { MatFolder + "/Sky_Ashford_Day.mat", MatFolder + "/Sky_Ashford_Night.mat" };
            int ok = 0;
            for (int i = 0; i < 2; i++)
            {
                if (!File.Exists(FullPath(pairTex[i]))) continue;
                TextureImporter ti = AssetImporter.GetAtPath(pairTex[i]) as TextureImporter;
                if (ti != null)
                {
                    bool dirty = false;
                    if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
                    if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                    if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                    if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                    if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
                    if (dirty) ti.SaveAndReimport();
                }
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pairTex[i]);
                if (tex == null || pano == null) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(pairMat[i]);
                if (mat == null)
                {
                    mat = new Material(pano);
                    mat.name = Path.GetFileNameWithoutExtension(pairMat[i]);
                    AssetDatabase.CreateAsset(mat, pairMat[i]);
                }
                else if (mat.shader != pano) mat.shader = pano;
                mat.SetTexture("_MainTex", tex);
                mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 1f));
                mat.SetFloat("_Exposure", 1.0f);
                EditorUtility.SetDirty(mat);
                ok++;
            }
            return ok + "/2 Phase-2 2K equirect skyboxes (Sky_Ashford_Day, Sky_Ashford_Night) ready";
        }

        // =====================================================================================================
        //  PHASE 2: 79 GAMEPLAY PROP MATERIALS (Bar/Furniture/Growroom/Hands/Schemes) -> micro-detail PBR
        // =====================================================================================================
        private static readonly string[] PropFolders = { "Bar", "Furniture", "Growroom", "Hands", "Schemes" };

        private static string MapPropMaterials(ref int warnings)
        {
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) return "URP Lit missing";

            Dictionary<string, Texture> nrm = new Dictionary<string, Texture>(StringComparer.Ordinal);
            Dictionary<string, Texture> ms = new Dictionary<string, Texture>(StringComparer.Ordinal);
            Dictionary<string, Texture> occ = new Dictionary<string, Texture>(StringComparer.Ordinal);
            for (int i = 0; i < MicroFamilies.Length; i++)
            {
                string f = MicroFamilies[i];
                nrm[f] = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_Normal.png");
                ms[f] = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_MetSmooth.png");
                occ[f] = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_Occ.png");
            }

            int total = 0, mapped = 0, skippedEmissive = 0;
            for (int fi = 0; fi < PropFolders.Length; fi++)
            {
                string dir = MatFolder + "/" + PropFolders[fi];
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dir });
                Array.Sort(guids, StringComparer.Ordinal);
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null) continue;
                    total++;
                    if (mat.shader != null && mat.shader.name.IndexOf("Emissive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        skippedEmissive++;
                        continue;
                    }
                    if (mat.name == "M_Grow_Glow")
                    {
                        skippedEmissive++;
                        continue;
                    }

                    string family;
                    float bumpScale, occStrength, targetSmooth, metallicVal, tile;
                    ClassifyPropMaterial(mat.name, out family, out bumpScale, out occStrength, out targetSmooth, out metallicVal, out tile);

                    Texture nTex = nrm[family];
                    Texture msTex = ms[family];
                    Texture oTex = occ[family];
                    if (nTex == null || msTex == null || oTex == null) { warnings++; continue; }

                    if (mat.shader != lit) mat.shader = lit;
                    // Keep _BaseColor untouched! Do not overwrite _BaseMap if a material has a custom albedo map.
                    mat.SetTexture("_BumpMap", nTex);
                    mat.SetTextureScale("_BumpMap", new Vector2(tile, tile));
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.SetTexture("_OcclusionMap", oTex);
                    mat.SetFloat("_OcclusionStrength", occStrength);
                    mat.SetTexture("_MetallicGlossMap", msTex);
                    mat.SetFloat("_Metallic", metallicVal);
                    // Micro MetSmooth alpha mean ~0.82 -> scale _Smoothness deterministically so repeated runs are idempotent
                    float smoothScale = Mathf.Clamp(targetSmooth / 0.82f, 0.10f, 1.0f);
                    mat.SetFloat("_Smoothness", smoothScale);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.SetFloat("_WorkflowMode", 1f);
                    mat.SetFloat("_SpecularHighlights", 1f);
                    mat.SetFloat("_EnvironmentReflections", 1f);
                    mat.SetFloat("_ReceiveShadows", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    for (int k = 0; k < StaleLitKeywords.Length; k++) mat.DisableKeyword(StaleLitKeywords[k]);
                    EditorUtility.SetDirty(mat);
                    mapped++;
                }
            }
            return mapped + "/" + total + " gameplay prop materials bound to micro-detail PBR (_BumpMap + _MetallicGlossMap + _OcclusionMap, _BaseColor preserved; " + skippedEmissive + " emissive skipped)";
        }

        [MenuItem("Underlord/Apply Dressing & Vehicle PBR", false, 87)]
        public static void ApplyDressingAndVehiclePbr()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int warnings = 0;
            AssetDatabase.Refresh();
            string note = MapDressingAndVehicleMaterials(ref warnings);
            AssetDatabase.SaveAssets();
            Debug.Log("[VisualTone] Dressing & Vehicle PBR: " + note + "; warnings=" + warnings);
        }

        private static void ConfigureVehicleTexture(string assetPath, bool isNormal, bool srgb)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            bool dirty = false;
            TextureImporterType wt = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wt) { ti.textureType = wt; dirty = true; }
            if (ti.sRGBTexture != (!isNormal && srgb)) { ti.sRGBTexture = (!isNormal && srgb); dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (ti.maxTextureSize != 512) { ti.maxTextureSize = 512; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }

        private static string MapDressingAndVehicleMaterials(ref int warnings)
        {
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) return "URP Lit missing";

            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Paint_Base.png", false, true);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Paint_Normal.png", true, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Paint_MetSmooth.png", false, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Paint_Occ.png", false, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Tire_Base.png", false, true);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Tire_Normal.png", true, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Tire_MetSmooth.png", false, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Grille_Base.png", false, true);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Grille_Normal.png", true, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Grille_MetSmooth.png", false, false);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Glass_Base.png", false, true);
            ConfigureVehicleTexture(VehiclesTexFolder + "/T_Car_Glass_MetSmooth.png", false, false);
            const string resVehFolder = "Assets/_Project/Resources/Vehicles";
            ConfigureVehicleTexture(resVehFolder + "/T_Car_Paint_Base.png", false, true);
            ConfigureVehicleTexture(resVehFolder + "/T_Car_Paint_Normal.png", true, false);
            ConfigureVehicleTexture(resVehFolder + "/T_Car_Tire_Base.png", false, true);
            ConfigureVehicleTexture(resVehFolder + "/T_Car_Tire_Normal.png", true, false);

            Texture carPaintBase = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Paint_Base.png");
            Texture carPaintNrm  = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Paint_Normal.png");
            Texture carPaintMs   = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Paint_MetSmooth.png");
            Texture carPaintOcc  = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Paint_Occ.png");
            Texture carTireBase  = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Tire_Base.png");
            Texture carTireNrm   = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Tire_Normal.png");
            Texture carTireMs    = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Tire_MetSmooth.png");
            Texture carGlassBase = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Glass_Base.png");
            Texture carGlassMs   = AssetDatabase.LoadAssetAtPath<Texture>(VehiclesTexFolder + "/T_Car_Glass_MetSmooth.png");

            Dictionary<string, Texture> nrm = new Dictionary<string, Texture>(StringComparer.Ordinal);
            Dictionary<string, Texture> ms  = new Dictionary<string, Texture>(StringComparer.Ordinal);
            Dictionary<string, Texture> occ = new Dictionary<string, Texture>(StringComparer.Ordinal);
            for (int i = 0; i < MicroFamilies.Length; i++)
            {
                string f = MicroFamilies[i];
                nrm[f] = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_Normal.png");
                ms[f]  = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_MetSmooth.png");
                occ[f] = AssetDatabase.LoadAssetAtPath<Texture>(MicroFolder + "/T_Micro_" + f + "_Occ.png");
            }

            List<string> paths = new List<string>();
            string dressDir = MatFolder + "/Dressing";
            if (AssetDatabase.IsValidFolder(dressDir))
            {
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dressDir });
                Array.Sort(guids, StringComparer.Ordinal);
                for (int i = 0; i < guids.Length; i++) paths.Add(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
            string handCar = MatFolder + "/Hands/M_Hand_CarPaint.mat";
            if (File.Exists(FullPath(handCar))) paths.Add(handCar);

            int total = 0, mapped = 0, cars = 0, skippedEmissive = 0;
            for (int i = 0; i < paths.Count; i++)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(paths[i]);
                if (mat == null) continue;
                total++;
                string nm = mat.name;
                string low = nm.ToLowerInvariant();
                if ((mat.shader != null && mat.shader.name.IndexOf("Emissive", StringComparison.OrdinalIgnoreCase) >= 0)
                    || low.Contains("room_") || low.Contains("lit"))
                {
                    skippedEmissive++;
                    continue;
                }

                if (mat.shader != lit) mat.shader = lit;

                if (low.StartsWith("d_car_", StringComparison.Ordinal) || low.Contains("carpaint"))
                {
                    mat.SetTexture("_BaseMap", carPaintBase);
                    mat.SetTextureScale("_BaseMap", new Vector2(1.5f, 1.5f));
                    mat.SetTexture("_BumpMap", carPaintNrm);
                    mat.SetTextureScale("_BumpMap", new Vector2(1.5f, 1.5f));
                    mat.SetFloat("_BumpScale", 0.45f);
                    mat.SetTexture("_MetallicGlossMap", carPaintMs);
                    mat.SetTexture("_OcclusionMap", carPaintOcc);
                    mat.SetFloat("_OcclusionStrength", 0.85f);
                    mat.SetFloat("_Metallic", 0.15f);
                    mat.SetFloat("_Smoothness", 0.78f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    if (low == "d_car_maroon")
                    {
                        Color c = new Color(0.62f, 0.19f, 0.18f, 1f);
                        mat.SetColor("_BaseColor", c);
                        mat.SetColor("_Color", c);
                    }
                    else if (low == "d_car_teal")
                    {
                        Color c = new Color(0.24f, 0.52f, 0.56f, 1f);
                        mat.SetColor("_BaseColor", c);
                        mat.SetColor("_Color", c);
                    }
                    else if (low.Contains("carpaint"))
                    {
                        Color c = new Color(0.68f, 0.24f, 0.20f, 1f);
                        mat.SetColor("_BaseColor", c);
                        mat.SetColor("_Color", c);
                    }
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    cars++;
                }
                else if (low.Contains("glass_auto"))
                {
                    mat.SetTexture("_BaseMap", carGlassBase);
                    mat.SetTexture("_BumpMap", nrm["Surface"]);
                    mat.SetFloat("_BumpScale", 0.08f);
                    mat.SetTexture("_MetallicGlossMap", carGlassMs);
                    mat.SetFloat("_Metallic", 0.15f);
                    mat.SetFloat("_Smoothness", 0.95f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    cars++;
                }
                else if (low.Contains("tire") || low.Contains("rubber"))
                {
                    mat.SetTexture("_BaseMap", carTireBase);
                    mat.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
                    mat.SetTexture("_BumpMap", carTireNrm);
                    mat.SetTextureScale("_BumpMap", new Vector2(2f, 2f));
                    mat.SetFloat("_BumpScale", 0.85f);
                    mat.SetTexture("_MetallicGlossMap", carTireMs);
                    mat.SetFloat("_Metallic", 0f);
                    mat.SetFloat("_Smoothness", 0.45f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    cars++;
                }
                else
                {
                    string family;
                    float bumpScale, occStrength, targetSmooth, metallicVal, tile;
                    ClassifyPropMaterial(nm, out family, out bumpScale, out occStrength, out targetSmooth, out metallicVal, out tile);
                    if (low.Contains("awning") || low.Contains("curtain") || low.Contains("tarp") || low.Contains("blind"))
                    { family = "Fabric"; bumpScale = 0.55f; targetSmooth = 0.18f; metallicVal = 0f; tile = 3f; }
                    else if (low.Contains("chrome") || low.Contains("hydrant") || low.Contains("mailbox") || low.Contains("dumpster") || low.Contains("ac") || low.Contains("vent") || low.Contains("meter"))
                    { family = "Metal"; bumpScale = 0.40f; targetSmooth = low.Contains("chrome") ? 0.82f : 0.42f; metallicVal = low.Contains("chrome") ? 0.90f : 0.65f; tile = 2f; }

                    mat.SetTexture("_BumpMap", nrm[family]);
                    mat.SetTextureScale("_BumpMap", new Vector2(tile, tile));
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.SetTexture("_OcclusionMap", occ[family]);
                    mat.SetFloat("_OcclusionStrength", occStrength);
                    mat.SetTexture("_MetallicGlossMap", ms[family]);
                    mat.SetFloat("_Metallic", metallicVal);
                    mat.SetFloat("_Smoothness", Mathf.Clamp(targetSmooth / 0.82f, 0.12f, 1.0f));
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }

                mat.SetFloat("_WorkflowMode", 1f);
                mat.SetFloat("_SpecularHighlights", 1f);
                mat.SetFloat("_EnvironmentReflections", 1f);
                mat.SetFloat("_ReceiveShadows", 1f);
                for (int k = 0; k < StaleLitKeywords.Length; k++) mat.DisableKeyword(StaleLitKeywords[k]);
                EditorUtility.SetDirty(mat);
                mapped++;
            }
            return mapped + "/" + total + " dressing & vehicle mats bound (" + cars + " automotive PBR, " + skippedEmissive + " emissive skipped)";
        }

        private static void ClassifyPropMaterial(string matName, out string family, out float bumpScale,
            out float occStrength, out float targetSmooth, out float metallicVal, out float tile)
        {
            string n = matName.ToLowerInvariant();
            // 1. Metallic props (chrome, steel, brass, foil, lid, cap, metal)
            if (n.Contains("chrome") || n.Contains("steel") || n.Contains("metal") || n.Contains("brass")
                || n.Contains("foil") || n.Contains("lid") || n.Contains("grid"))
            {
                family = "Metal";
                bumpScale = n.Contains("chrome") ? 0.22f : 0.36f;
                occStrength = 0.60f;
                targetSmooth = n.Contains("chrome") ? 0.62f : (n.Contains("foil") || n.Contains("brass") ? 0.50f : 0.44f);
                metallicVal = n.Contains("chrome") ? 0.85f : 0.60f;
                tile = 3f;
                return;
            }
            // 2. Wood / Cork / Stems
            if (n.Contains("wood") || n.Contains("cork") || n.Contains("stem"))
            {
                family = "Wood";
                bumpScale = 0.45f;
                occStrength = 0.68f;
                targetSmooth = 0.18f;
                metallicVal = 0f;
                tile = 2.5f;
                return;
            }
            // 3. Fabric / Felt / Paper / Cardboard / Canvas / Label / Card / Velvet / Rope / Soil / Substrate
            if (n.Contains("canvas") || n.Contains("felt") || n.Contains("cardboard") || n.Contains("paper")
                || n.Contains("label") || n.Contains("card") || n.Contains("velvet") || n.Contains("rope")
                || n.Contains("soil") || n.Contains("substrate") || n.Contains("chalk"))
            {
                family = "Fabric";
                bumpScale = (n.Contains("paper") || n.Contains("card") || n.Contains("label")) ? 0.24f : 0.48f;
                occStrength = 0.65f;
                targetSmooth = (n.Contains("felt") || n.Contains("velvet") || n.Contains("canvas") || n.Contains("soil")) ? 0.12f : 0.16f;
                metallicVal = 0f;
                tile = 4f;
                return;
            }
            // 4. Glass / Crystal / Fluid / Amber / Jar / Water (sleek specular, ultra-subtle micro-normal)
            if (n.Contains("glass") || n.Contains("crystal") || n.Contains("fluid") || n.Contains("amber")
                || n.Contains("jar") || n.Contains("water"))
            {
                family = "Surface";
                bumpScale = 0.12f;
                occStrength = 0.30f;
                targetSmooth = (n.Contains("crystal") || n.Contains("glass") || n.Contains("fluid")) ? 0.62f : 0.52f;
                metallicVal = 0f;
                tile = 2f;
                return;
            }
            // 5. Painted / Enamel / Plastic / Organic / Pods / Chips / Rubber / Clay
            family = "Surface";
            bumpScale = n.Contains("carpaint") || n.Contains("pod") ? 0.16f : 0.32f;
            occStrength = 0.55f;
            if (n.Contains("pod") || n.Contains("carpaint")) targetSmooth = 0.48f;
            else if (n.Contains("chip") || n.Contains("plastic") || n.Contains("cap") || n.Contains("gauge")
                || n.Contains("pack") || n.Contains("red") || n.Contains("blue") || n.Contains("green") || n.Contains("yellow"))
                targetSmooth = 0.34f;
            else if (n.Contains("rubber") || n.Contains("clay") || n.Contains("bud") || n.Contains("leaf") || n.Contains("herb") || n.Contains("dry"))
                targetSmooth = 0.18f;
            else
                targetSmooth = 0.22f;
            metallicVal = 0f;
            tile = 3f;
        }

        /// <summary>One proc texture importer: Base = Default + sRGB, Normal = NormalMap, MetSmooth / Occ = Default + linear.</summary>
        private static bool ConfigureTexture(string assetPath, bool normalMap, bool srgb, ref int reimported)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return false;
            bool dirty = false;
            TextureImporterType wantType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType) { ti.textureType = wantType; dirty = true; }
            bool wantSrgb = !normalMap && srgb;
            if (ti.sRGBTexture != wantSrgb) { ti.sRGBTexture = wantSrgb; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (ti.anisoLevel != ProcAniso) { ti.anisoLevel = ProcAniso; dirty = true; }
            if (ti.maxTextureSize != ProcMaxSize) { ti.maxTextureSize = ProcMaxSize; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; dirty = true; }
            if (ti.alphaIsTransparency) { ti.alphaIsTransparency = false; dirty = true; }
            if (!dirty) return true;
            ti.SaveAndReimport();
            reimported++;
            return true;
        }

        // =====================================================================================================
        //  WORLD / HOME MATERIALS -> URP Lit + Base / Normal / Occ / MetSmooth
        // =====================================================================================================
        private static readonly string[] StaleLitKeywords =
        {
            "_SPECULAR_COLOR", "_SPECULARHIGHLIGHTS_OFF", "_GLOSSINESS_FROM_BASE_ALPHA", "_SPECGLOSSMAP", "_ALPHATEST_ON",
            "_ALPHAMODULATE_ON", "_ALPHAPREMULTIPLY_ON", "_SURFACE_TYPE_TRANSPARENT", "_RECEIVE_SHADOWS_OFF", "_PARALLAXMAP",
            "_DETAIL_MULX2", "_DETAIL_SCALED", "_EMISSION", "_SPECULAR_SETUP", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A",
            "_ENVIRONMENTREFLECTIONS_OFF", "_SCREENSPACEREFLECTIONS_OFF"
        };

        private static string MapWorldMaterials(ref int warnings)
        {
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) { warnings++; Debug.LogError("[VisualTone] shader '" + LitShaderName + "' not found - world materials not mapped."); return "URP Lit shader missing"; }
            List<MatSpec> specs = BuildSpecs();
            Dictionary<string, List<string>> families = new Dictionary<string, List<string>>();
            List<string> familyOrder = new List<string>();
            List<string> missing = new List<string>();
            int mapped = 0;
            for (int i = 0; i < specs.Count; i++)
            {
                MatSpec spec = specs[i];
                string path = spec.Folder.Length == 0 ? MatFolder + "/" + spec.Name + ".mat" : MatFolder + "/" + spec.Folder + "/" + spec.Name + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { missing.Add(spec.Name); continue; }
                string s = SurfaceNames[(int)spec.Surface];
                Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + s + "_Base.png");
                Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + s + "_Normal.png");
                Texture metSmoothTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + s + "_MetSmooth.png");
                Texture occTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + s + "_Occ.png");
                if (baseTex == null || nrmTex == null || metSmoothTex == null || occTex == null)
                {
                    warnings++;
                    Debug.LogWarning("[VisualTone] " + spec.Name + ": proc textures for surface " + s + " missing - skipped");
                    continue;
                }
                if (mat.shader != lit) mat.shader = lit; // Simple Lit (greybox) -> URP Lit
                // URP 17 Lit metallic workflow with _MetallicGlossMap (T_PN_<S>_MetSmooth.png: R = metallic mask,
                // A = calibrated per-pixel smoothness). With _METALLICSPECGLOSSMAP on and _SmoothnessTextureChannel = 0,
                // URP computes metallic = map.r (0 for dielectrics, per-pixel metal/rust mask for Corrugated/MetalRust)
                // and smoothness = map.a * _Smoothness (1.0 preserves the calibrated surface mean; per-spec overrides
                // scale proportionally around the surface target).
                float surfaceDefaultSmooth = SmoothnessFor(spec.Surface);
                float smoothScale = (spec.Smoothness > 0.0001f && surfaceDefaultSmooth > 0.0001f)
                    ? Mathf.Clamp(spec.Smoothness / surfaceDefaultSmooth, 0.2f, 1.5f)
                    : 1f;
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", new Vector2(spec.TileX, spec.TileY));
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetFloat("_BumpScale", spec.Bump);
                mat.SetTexture("_OcclusionMap", occTex);
                mat.SetFloat("_OcclusionStrength", spec.Occlusion);
                mat.SetTexture("_MetallicGlossMap", metSmoothTex);
                mat.SetFloat("_Metallic", spec.Metallic > 0.0001f ? spec.Metallic : 0f);
                mat.SetFloat("_Smoothness", smoothScale);
                mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha channel
                mat.SetFloat("_WorkflowMode", 1f);              // metallic workflow
                mat.SetFloat("_SpecularHighlights", 1f);
                mat.SetFloat("_EnvironmentReflections", 1f);
                mat.SetFloat("_ReceiveShadows", 1f);
                mat.SetFloat("_Surface", 0f);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                for (int k = 0; k < StaleLitKeywords.Length; k++) mat.DisableKeyword(StaleLitKeywords[k]);
                EditorUtility.SetDirty(mat);
                mapped++;
                if (!families.ContainsKey(spec.Family)) { families[spec.Family] = new List<string>(); familyOrder.Add(spec.Family); }
                families[spec.Family].Add(spec.Name + "(" + s + ")");
            }
            if (missing.Count > 0) { warnings += missing.Count; Debug.LogWarning("[VisualTone] mapped material files not found: " + string.Join(", ", missing.ToArray())); }
            StringBuilder sb = new StringBuilder();
            sb.Append(mapped).Append(" materials in ").Append(familyOrder.Count).Append(" families: ");
            for (int f = 0; f < familyOrder.Count; f++)
            {
                if (f > 0) sb.Append("; ");
                List<string> list = families[familyOrder[f]];
                sb.Append(familyOrder[f]).Append(" ").Append(list.Count).Append(" [").Append(string.Join(", ", list.ToArray())).Append("]");
            }
            sb.Append(" | URP _MetallicGlossMap = T_PN_<S>_MetSmooth.png (_METALLICSPECGLOSSMAP on, _SmoothnessTextureChannel 0): per-pixel smoothness + metallic mask (0 for dielectrics, metal/rust mask for Corrugated/MetalRust)")
              .Append(" | skipped (left untouched): Sky_Ashford_Dusk, Sky_Day, Sky_Dusk, Ashford_Sign_Neon, CityB_Sign_Neon, Kit_Glow_Warm, Kit_Glass_Dark, M_House_Glass_Dark, M_House_Glass_Lit (sky / emissive / glass) + 18 Growroom materials (left alone; albedo clamp only)");
            return sb.ToString();
        }

        // =====================================================================================================
        //  VT-06 ALBEDO AUDIT: clamp brightest channel to 0.82, lift luma below 0.07, skip sky / emissive
        // =====================================================================================================
        private static bool IsAlbedoFamily(string name)
        {
            return name.StartsWith("Ashford_", StringComparison.Ordinal) || name.StartsWith("Kit_", StringComparison.Ordinal)
                || name.StartsWith("CityB_", StringComparison.Ordinal) || name.StartsWith("M_House_", StringComparison.Ordinal)
                || name.StartsWith("M_Grow_", StringComparison.Ordinal);
        }

        // CC0 normalisation pass: the flat-white surface over the grow-room doorway is the Sign_GrowRoom_Board face
        // material M_Sign_GrowRoom (URP Lit path: _BaseColor white + _EmissionColor 1.0; GrowRoomBuilder builds the
        // doorway as an open 1.0 x 2.1 m gap in its Kit_Wall_Concrete front wall - there is no door-slab material).
        // Pull its _BaseColor down to #C8C4BC (0.784, 0.769, 0.737). DayNightRigBuilder.ApplyEmissiveGlow keeps this
        // colour when it switches the material to Underlord/EmissiveGlow (it normally neutralises _BaseColor to white).
        public const string GrowDoorMaterialName = "M_Sign_GrowRoom";
        public const string GrowDoorMaterialPath = MatFolder + "/Signs/M_Sign_GrowRoom.mat";

        private static int ApplyGrowDoorAlbedo()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(GrowDoorMaterialPath);
            if (m == null || !m.HasProperty("_BaseColor")) return 0;
            Color want = Hex(GrowRoomDoorHex);
            Color c = m.GetColor("_BaseColor");
            if (Mathf.Abs(c.r - want.r) + Mathf.Abs(c.g - want.g) + Mathf.Abs(c.b - want.b) < 0.0005f) return 1;
            m.SetColor("_BaseColor", new Color(want.r, want.g, want.b, c.a));
            EditorUtility.SetDirty(m);
            return 1;
        }

        // CC0 normalisation pass: surface tint audit - the road / sidewalk / ground must read neutral-warm, never green or
        // blue (the CC0 detail maps are grayscale for Asphalt / Sidewalk / DustGround now, the _BaseColor tint owns the
        // colour). Kit_Asphalt + Houses/M_House_Asphalt -> AsphaltTint (0.50, 0.49, 0.50 since sec. 14.8; 0.40, 0.39, 0.40 in
        // sec. 14; (0.27, 0.26, 0.27) in sec. 13); the other ground tints must keep R >= G >= B.
        private static readonly string[] GroundTintPaths =
        {
            MatFolder + "/Kit_Asphalt.mat", MatFolder + "/Houses/M_House_Asphalt.mat",
            MatFolder + "/Ashford_Ground_Dirt.mat", MatFolder + "/CityB_Ground_Dirt.mat", MatFolder + "/Kit_Concrete_Sidewalk.mat",
        };

        private static string NormalizeTints(ref int warnings)
        {
            StringBuilder sb = new StringBuilder();
            int asphalt = 0, ordered = 0, changed = 0;
            for (int i = 0; i < GroundTintPaths.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(GroundTintPaths[i]);
                if (m == null) { warnings++; sb.Append(GroundTintPaths[i]).Append(" missing; "); continue; }
                if (!m.HasProperty("_BaseColor")) { warnings++; continue; }
                Color c = m.GetColor("_BaseColor");
                Color n;
                if (i < 2)
                {
                    n = new Color(AsphaltTint.r, AsphaltTint.g, AsphaltTint.b, c.a);
                    asphalt++;
                }
                else
                {
                    ordered++;
                    if (c.g > c.r + 0.0005f || c.b > c.g + 0.0005f || c.b > c.r + 0.0005f)
                    {
                        float nr = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        float ng = Mathf.Min(c.g, nr);
                        float nb = Mathf.Min(c.b, ng);
                        n = new Color(nr, ng, nb, c.a);
                    }
                    else continue;
                }
                if (Mathf.Abs(n.r - c.r) + Mathf.Abs(n.g - c.g) + Mathf.Abs(n.b - c.b) < 0.0005f) continue;
                m.SetColor("_BaseColor", n);
                EditorUtility.SetDirty(m);
                changed++;
                sb.Append(m.name).Append(" ").Append(ToHex(c)).Append(" -> ").Append(ToHex(n)).Append("; ");
            }
            return "road asphalt " + asphalt + " -> (" + AsphaltTint.r.ToString("F2") + ", " + AsphaltTint.g.ToString("F2") + ", " + AsphaltTint.b.ToString("F2") + "), ground / sidewalk tints R>=G>=B on " + ordered
                + ", changed " + changed + (sb.Length > 0 ? " [" + sb.ToString().TrimEnd(' ', ';') + "]" : "");
        }

        private static string AuditAlbedo(ref int warnings)
        {
            int growDoor = ApplyGrowDoorAlbedo();
            // FindAssets(Material) is recursive under Art/Materials (top-level world materials + Houses + Growroom + Characters;
            // the Characters materials are filtered out by IsAlbedoFamily, duplicates are skipped through seenPaths).
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MatFolder });
            HashSet<string> seenPaths = new HashSet<string>();
            List<string> changed = new List<string>();
            List<string> skippedEmissive = new List<string>();
            int scanned = 0, unchanged = 0;
            Array.Sort(guids, delegate(string a, string b) { return string.CompareOrdinal(a, b); });
            for (int g = 0; g < guids.Length; g++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (!seenPaths.Add(path)) continue;
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;
                string name = mat.name;
                if (!IsAlbedoFamily(name)) continue;
                scanned++;
                if (name.StartsWith("Sky_", StringComparison.Ordinal) || name.Contains("_Glow") || name.Contains("Sign_Neon")) { skippedEmissive.Add(name); continue; }
                if (!mat.HasProperty("_BaseColor")) { unchanged++; continue; }
                if (name == GrowDoorMaterialName) { growDoor++; unchanged++; continue; } // handled by ApplyGrowDoorAlbedo (#C8C4BC, not clamped)
                Color e = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
                if (Mathf.Max(Mathf.Abs(e.r), Mathf.Max(Mathf.Abs(e.g), Mathf.Abs(e.b))) > 0.001f) { skippedEmissive.Add(name); continue; } // emissive (Glass_Lit ...)
                Color c = mat.GetColor("_BaseColor");
                float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                float luma = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                Color n = c;
                if (mx > AlbedoMaxChannel)
                {
                    float s = AlbedoMaxChannel / mx;
                    n = new Color(c.r * s, c.g * s, c.b * s, c.a);
                }
                else if (luma < AlbedoLiftLuma)
                {
                    if (luma > 0.0001f)
                    {
                        float s = AlbedoLiftLuma / luma;
                        n = new Color(Mathf.Min(1f, c.r * s), Mathf.Min(1f, c.g * s), Mathf.Min(1f, c.b * s), c.a);
                    }
                    else n = new Color(AlbedoLiftLuma, AlbedoLiftLuma, AlbedoLiftLuma, c.a);
                }
                if (Mathf.Abs(n.r - c.r) + Mathf.Abs(n.g - c.g) + Mathf.Abs(n.b - c.b) < 0.0005f) { unchanged++; continue; }
                mat.SetColor("_BaseColor", n);
                EditorUtility.SetDirty(mat);
                changed.Add(name + " " + ToHex(c) + " -> " + ToHex(n) + (mx > AlbedoMaxChannel ? " (clamped max 0.82)" : " (lifted luma " + AlbedoLiftLuma.ToString("F2") + ")"));
            }
            string summary = changed.Count + " adjusted of " + scanned + " world/home/grow materials (" + unchanged + " unchanged; luma floor " + AlbedoLiftLuma.ToString("F2") + ", max channel " + AlbedoMaxChannel.ToString("F2")
                + "; grow-room door " + GrowDoorMaterialName + " = " + GrowRoomDoorHex + " on " + growDoor + " material(s)";
            if (skippedEmissive.Count > 0) summary += "; skipped emissive/sky: " + string.Join(", ", skippedEmissive.ToArray());
            summary += ")";
            if (changed.Count > 0) summary += ": " + string.Join("; ", changed.ToArray());
            return summary;
        }

        // =====================================================================================================
        //  CHARACTERS -> one shader for every character material: Universal Render Pipeline/Lit
        //  (The old Underlord/CharacterTone shader had no additional-light loop -> procedural bodies using it
        //   were unlit indoors / under street lamps and black on the dusk street, while FBX mains on URP Lit
        //   were lit differently. Every character material now sits on URP Lit: main + additional lights
        //   (Forward+), SH ambient, shadows, SSAO, fog. A small CharacterFillLight on each NPC adds the dusk
        //   fill. _Metallic = 0, _Smoothness per role: skin 0.18, cloth 0.12, hair 0.22, other 0.15.)
        // =====================================================================================================
        private static readonly string[] ClothRoles =
        {
            "top", "topAccent", "apron", "bottom", "shirt", "undershirt", "cuff", "lapel", "hat", "hatMesh", "capBill", "patch", "accessory"
        };
        private const float SkinSmoothness = 0.18f;
        private const float ClothSmoothness = 0.12f;
        private const float HairSmoothness = 0.22f;
        private const float OtherSmoothness = 0.15f;

        private static string ApplyCharacterTone(ref int warnings)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (lit == null)
            {
                warnings++;
                Debug.LogWarning("[VisualTone] URP Lit shader not found - character materials left as they are.");
                return "lit shader missing - skipped";
            }
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { CharMatFolder });
            int total = 0, converted = 0, skin = 0, cloth = 0, hair = 0, other = 0;
            for (int g = 0; g < guids.Length; g++)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[g]));
                if (mat == null) continue;
                bool wasTone = mat.shader != null && mat.shader.name == CharacterToneShaderName;
                if (mat.shader != lit) mat.shader = lit;
                if (wasTone) converted++;
                string[] parts = mat.name.Split('_');            // M_<Key>_<role>
                string role = parts.Length >= 3 ? parts[parts.Length - 1] : "";
                float smooth;
                if (role == "skin") { smooth = SkinSmoothness; skin++; }
                else if (role == "hair") { smooth = HairSmoothness; hair++; }
                else if (Array.IndexOf(ClothRoles, role) >= 0) { smooth = ClothSmoothness; cloth++; }
                else { smooth = OtherSmoothness; other++; }
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(mat);
                total++;
            }
            return total + " character materials on URP Lit (one lighting model for every body part; " + converted + " converted from CharacterTone; _Metallic 0; smoothness skin " + skin + " " + SkinSmoothness.ToString("F2", CultureInfo.InvariantCulture)
                + " / cloth " + cloth + " " + ClothSmoothness.ToString("F2", CultureInfo.InvariantCulture) + " / hair " + hair + " " + HairSmoothness.ToString("F2", CultureInfo.InvariantCulture) + " / other " + other + " " + OtherSmoothness.ToString("F2", CultureInfo.InvariantCulture) + ")";
        }

        // =====================================================================================================
        //  POST: ACES grade retune + ShadowsMidtonesHighlights + SSAO volume override (URP 17.7 SSAO driver)
        // =====================================================================================================
        private static string RetunePost(ref int warnings, ref int errors)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                errors++;
                Debug.LogError("[VisualTone] post profile not found: " + ProfilePath + " - run LightingPassBuilder.Apply first.");
                return "profile missing (" + ProfilePath + ")";
            }
            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            SetParam(tone.mode, TonemappingMode.ACES);

            ColorAdjustments grade = GetOrAdd<ColorAdjustments>(profile);
            SetParam(grade.postExposure, 0.0f); // CC0 normalisation pass: +0.25 -> 0.00 (no global exposure lift on top of the lower sun / ambient)
            SetParam(grade.contrast, 6f);
            SetParam(grade.saturation, -4f);
            SetParam(grade.colorFilter, Hex("#F4F1EE"));

            WhiteBalance wb = GetOrAdd<WhiteBalance>(profile);
            SetParam(wb.temperature, -6f);
            SetParam(wb.tint, 0f);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            SetParam(bloom.threshold, 1.20f);
            SetParam(bloom.intensity, 0.30f);
            SetParam(bloom.scatter, 0.60f);

            Vignette vig = GetOrAdd<Vignette>(profile);
            SetParam(vig.intensity, 0.22f);
            SetParam(vig.smoothness, 0.40f);

            ShadowsMidtonesHighlights smh = GetOrAdd<ShadowsMidtonesHighlights>(profile);
            SetParam(smh.shadows, new Vector4(0.94f, 0.97f, 1.08f, 0f));
            SetParam(smh.midtones, new Vector4(1f, 1f, 1f, 0f));
            SetParam(smh.highlights, new Vector4(1.06f, 1.02f, 0.95f, 0f));
            SetParam(smh.shadowsStart, 0f);
            SetParam(smh.shadowsEnd, 0.3f);
            SetParam(smh.highlightsStart, 0.55f);
            SetParam(smh.highlightsEnd, 1f);

            // SSAO volume override: URP 17.7 drives ScreenSpaceAmbientOcclusion exclusively through this volume component.
            ScreenSpaceAmbientOcclusionVolumeOverride ssao = GetOrAdd<ScreenSpaceAmbientOcclusionVolumeOverride>(profile);
            SerializedObject so = new SerializedObject(ssao);
            List<string> missing = new List<string>();
            SetVolumeParam(so, "m_Mode", 0f, missing);                     // SSAO
            SetVolumeParam(so, "m_Quality", 2f, missing);                  // High preset (samples High, depth normals, blur High)
            SetVolumeParam(so, "m_Intensity", SsaoIntensity, missing);
            SetVolumeParam(so, "m_Radius", SsaoRadius, missing);
            SetVolumeParam(so, "m_DirectLightingStrength", SsaoDirect, missing);
            SetVolumeParam(so, "m_FalloffDistance", SsaoVolumeFalloffDistance, missing);
            SetVolumeParam(so, "m_SampleCount", 2f, missing);              // High
            SetVolumeParam(so, "m_Method", 0f, missing);                   // Blue Noise
            SetVolumeParam(so, "m_DepthSource", 1f, missing);              // Depth Normals
            SetVolumeParam(so, "m_NormalQuality", 1f, missing);            // Medium
            SetVolumeParam(so, "m_BlurQuality", 2f, missing);              // High (bilateral)
            SetVolumeParam(so, "m_Downsample", 0f, missing);
            SetVolumeParam(so, "m_AfterOpaque", 0f, missing);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ssao);
            if (missing.Count > 0) { warnings++; Debug.LogWarning("[VisualTone] SSAO volume override properties not found: " + string.Join(", ", missing.ToArray())); }

            EditorUtility.SetDirty(profile);
            return "ACES; ColorAdjustments postExposure 0.00, contrast +6, saturation -4, filter #F4F1EE; WhiteBalance temp -6, tint 0; Bloom threshold 1.20, intensity 0.30, scatter 0.60; Vignette 0.22/0.40; ShadowsMidtonesHighlights shadows (0.94, 0.97, 1.08, 0) midtones (1, 1, 1, 0) highlights (1.06, 1.02, 0.95, 0) ranges 0-0.3 / 0.55-1; SSAO volume override mode SSAO, quality High, intensity "
                + SsaoIntensity.ToString("F2") + ", radius " + SsaoRadius.ToString("F2") + ", direct " + SsaoDirect.ToString("F2") + ", falloffDistance " + SsaoVolumeFalloffDistance.ToString("F0")
                + " m, samples High, depth normals, blue noise (" + profile.components.Count + " components)";
        }

        private static void SetVolumeParam(SerializedObject so, string propName, float value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(propName);
            if (p == null) { missing.Add(propName); return; }
            SerializedProperty over = p.FindPropertyRelative("m_OverrideState");
            if (over != null) over.boolValue = true;
            SerializedProperty val = p.FindPropertyRelative("m_Value");
            if (val == null) { missing.Add(propName + ".m_Value"); return; }
            if (val.propertyType == SerializedPropertyType.Float) val.floatValue = value;
            else if (val.propertyType == SerializedPropertyType.Boolean) val.boolValue = value != 0f;
            else val.intValue = Mathf.RoundToInt(value);
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T comp;
            if (profile.TryGet<T>(out comp) && comp != null)
            {
                comp.active = true;
                EditorUtility.SetDirty(comp);
                return comp;
            }
            comp = profile.Add<T>(true);
            comp.name = typeof(T).Name;
            comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            comp.active = true;
            AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(comp);
            return comp;
        }

        private static void SetParam<T>(VolumeParameter<T> param, T value)
        {
            param.overrideState = true;
            param.value = value;
        }

        // =====================================================================================================
        //  URP SHADOWS: main light shadowmap 4096, soft shadows on, soft shadow quality High
        // =====================================================================================================
        private static string TuneUrpShadows(ref int warnings)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (asset == null) { warnings++; Debug.LogWarning("[VisualTone] URP asset not found: " + UrpAssetPath + " (run Underlord/Setup Project)"); return "URP asset missing"; }
            int oldRes = asset.mainLightShadowmapResolution;
            SerializedObject so = new SerializedObject(asset);
            SerializedProperty res = so.FindProperty("m_MainLightShadowmapResolution");
            if (res != null) res.intValue = MainLightShadowmapResolution; else { warnings++; Debug.LogWarning("[VisualTone] URP asset has no 'm_MainLightShadowmapResolution' property"); }
            SerializedProperty soft = so.FindProperty("m_SoftShadowsSupported");
            if (soft != null) soft.boolValue = true; else { warnings++; Debug.LogWarning("[VisualTone] URP asset has no 'm_SoftShadowsSupported' property"); }
            SerializedProperty quality = so.FindProperty("m_SoftShadowQuality");
            if (quality != null) quality.intValue = SoftShadowQualityHigh; else { warnings++; Debug.LogWarning("[VisualTone] URP asset has no 'm_SoftShadowQuality' property"); }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return "main light shadowmap " + asset.mainLightShadowmapResolution + " (was " + oldRes + "), soft shadows " + asset.supportsSoftShadows + ", soft shadow quality High (3; was 2 Medium), shadowDistance "
                + asset.shadowDistance.ToString("F0") + " m, cascades " + asset.shadowCascadeCount + ", bias " + asset.shadowDepthBias.ToString("F1") + "/" + asset.shadowNormalBias.ToString("F1") + " (unchanged)";
        }

        // =====================================================================================================
        //  SSAO RENDERER FEATURE (UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion)
        // =====================================================================================================
        private static string EnsureSsaoFeature(ref int warnings)
        {
            try
            {
                UnityEngine.Object renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(UrpRendererPath);
                if (renderer == null) { warnings++; Debug.LogWarning("[VisualTone] ssao skipped: renderer asset not found at " + UrpRendererPath); return "ssao skipped: renderer missing"; }
                SerializedObject so = new SerializedObject(renderer);
                SerializedProperty list = so.FindProperty("m_RendererFeatures");
                SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                if (list == null || map == null)
                {
                    warnings++;
                    Debug.LogWarning("[VisualTone] ssao skipped: " + UrpRendererPath + " has no m_RendererFeatures / m_RendererFeatureMap property");
                    return "ssao skipped: renderer asset has no feature list";
                }
                ScreenSpaceAmbientOcclusion feature = null;
                for (int i = 0; i < list.arraySize; i++)
                {
                    UnityEngine.Object o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o is ScreenSpaceAmbientOcclusion) { feature = (ScreenSpaceAmbientOcclusion)o; break; }
                }
                bool added = false;
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                    feature.name = "ScreenSpaceAmbientOcclusion";
                    AssetDatabase.AddObjectToAsset(feature, renderer);
                    string guid; long localId = 0;
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out guid, out localId);
                    int n = list.arraySize;
                    list.arraySize = n + 1;
                    list.GetArrayElementAtIndex(n).objectReferenceValue = feature;
                    int m = map.arraySize;
                    map.arraySize = m + 1;
                    map.GetArrayElementAtIndex(m).longValue = localId;
                    added = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Debug.Log("[VisualTone] ssao: added ScreenSpaceAmbientOcclusion feature to " + UrpRendererPath + " (local file id " + localId + ")");
                }
                else so.ApplyModifiedPropertiesWithoutUndo();

                // Feature settings (serialized ScreenSpaceAmbientOcclusionSettings m_Settings; inert data in URP 17.7 but kept
                // in sync with the volume override so both places show the same numbers).
                SerializedObject fso = new SerializedObject(feature);
                SerializedProperty s = fso.FindProperty("m_Settings");
                string miss = "";
                if (s == null) miss = "m_Settings";
                else
                {
                    SetRelInt(s, "AOMethod", 0, ref miss);                 // BlueNoise
                    SetRelInt(s, "Downsample", 0, ref miss);
                    SetRelInt(s, "AfterOpaque", 0, ref miss);
                    SetRelInt(s, "Source", 1, ref miss);                   // DepthNormals
                    SetRelInt(s, "NormalSamples", 1, ref miss);            // Medium
                    SetRelFloat(s, "Intensity", SsaoIntensity, ref miss);
                    SetRelFloat(s, "DirectLightingStrength", SsaoDirect, ref miss);
                    SetRelFloat(s, "Radius", SsaoRadius, ref miss);
                    SetRelInt(s, "Samples", 0, ref miss);                  // AOSampleOption.High = 0 (12 samples)
                    SetRelInt(s, "BlurQuality", 0, ref miss);              // BlurQualityOptions.High = 0 (bilateral)
                    SetRelFloat(s, "Falloff", SsaoFalloff, ref miss);
                    SetRelInt(s, "SampleCount", -1, ref miss);
                    SetRelInt(s, "Mode", 0, ref miss);                     // SSAO
                }
                fso.ApplyModifiedPropertiesWithoutUndo();
                // PERF (2026-12-31): the SSAO feature is kept installed but INACTIVE. Its DepthNormals source forced a full
                // DepthNormals prepass every frame (opaque geometry drawn twice: 60.6k -> 31.5k draw calls, 25.4 -> 18.9 ms
                // on the dev-build title view; docs/team/perf-2026-12-31.md). Flip m_Active back to true to re-enable AO.
                SerializedProperty activeProp = fso.FindProperty("m_Active");
                if (activeProp != null) { activeProp.boolValue = false; fso.ApplyModifiedPropertiesWithoutUndo(); }
                EditorUtility.SetDirty(feature);
                EditorUtility.SetDirty(renderer);
                if (miss.Length > 0) { warnings++; Debug.LogWarning("[VisualTone] SSAO feature m_Settings fields not found: " + miss); }
                return (added ? "renderer feature ScreenSpaceAmbientOcclusion added to Underlord_URP_Renderer" : "renderer feature ScreenSpaceAmbientOcclusion already present - settings updated")
                    + " (intensity " + SsaoIntensity.ToString("F2") + ", radius " + SsaoRadius.ToString("F2") + ", falloff " + SsaoFalloff.ToString("F2") + " [legacy m_Settings; the volume override uses falloffDistance "
                    + SsaoVolumeFalloffDistance.ToString("F0") + " m], direct " + SsaoDirect.ToString("F2") + ", samples High, source DepthNormals, blue noise, normal samples Medium, blur High" + (miss.Length > 0 ? "; missing: " + miss : "") + ")";
            }
            catch (Exception ex)
            {
                warnings++;
                Debug.LogWarning("[VisualTone] ssao skipped: " + ex.GetType().Name + ": " + ex.Message);
                return "ssao skipped: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        private static void SetRelInt(SerializedProperty parent, string name, int value, ref string missing)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p == null) { missing += name + " "; return; }
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else p.intValue = value;
        }

        private static void SetRelFloat(SerializedProperty parent, string name, float value, ref string missing)
        {
            SerializedProperty p = parent.FindPropertyRelative(name);
            if (p == null) { missing += name + " "; return; }
            p.floatValue = value;
        }

        // =====================================================================================================
        //  SCENE: Lighting_Probes (realtime box-projected reflection probes)
        // =====================================================================================================
        private static string BuildReflectionProbes(Scene scene, ref int warnings)
        {
            Transform existing = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == ProbesRootName) existing = rootGo.transform;
            }
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            GameObject rootGo2 = new GameObject(ProbesRootName);
            SceneManager.MoveGameObjectToScene(rootGo2, scene);
            rootGo2.transform.position = Vector3.zero;
            rootGo2.transform.rotation = Quaternion.identity;
            rootGo2.transform.localScale = Vector3.one;

            StringBuilder sb = new StringBuilder();
            sb.Append(Probes.Length).Append(" under ").Append(ProbesRootName).Append(" (scene root; realtime / OnAwake / AllFacesAtOnce, 128 px, box projection, HDR, intensity 1, importance 1, cullingMask ~(1<<4), near 0.1 / far 40): ");
            for (int i = 0; i < Probes.Length; i++)
            {
                ProbeSpec spec = Probes[i];
                GameObject go = new GameObject(spec.Name);
                go.transform.SetParent(rootGo2.transform, false);
                go.transform.position = spec.Position;
                go.transform.rotation = Quaternion.identity;
                go.layer = 0;
                ReflectionProbe p = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime;
                p.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                p.resolution = 128;
                p.boxProjection = true;
                p.size = spec.Size;
                p.center = Vector3.zero;
                p.intensity = 1f;
                p.importance = 1;
                p.nearClipPlane = 0.1f;
                p.farClipPlane = 40f;
                p.hdr = true;
                p.cullingMask = ~(1 << WaterLayer);
                p.clearFlags = ReflectionProbeClearFlags.Skybox;
                EditorUtility.SetDirty(p);
                if (i > 0) sb.Append("; ");
                sb.Append(spec.Name).Append(" (").Append(spec.Position.x.ToString("F2")).Append(", ").Append(spec.Position.y.ToString("F2")).Append(", ").Append(spec.Position.z.ToString("F2"))
                    .Append(") size ").Append(spec.Size.x.ToString("F1")).Append(" x ").Append(spec.Size.y.ToString("F1")).Append(" x ").Append(spec.Size.z.ToString("F1"));
            }
            EditorUtility.SetDirty(rootGo2);
            return sb.ToString();
        }

        // =====================================================================================================
        //  SCENE: Wet_Puddles (6 flat quads on layer 4 Water, M_Puddle.mat = Underlord/PuddleWet)
        // =====================================================================================================
        private static string BuildPuddles(Scene scene, ref int warnings)
        {
            Shader puddleShader = Shader.Find(PuddleShaderName);
            if (puddleShader == null) puddleShader = AssetDatabase.LoadAssetAtPath<Shader>(PuddleShaderPath);
            if (puddleShader == null)
            {
                Debug.Log("[VisualTone] puddles skipped: shader '" + PuddleShaderName + "' not found yet (" + PuddleShaderPath + ", Rocco VT-02) - re-run after the shader lands");
                return "skipped - shader '" + PuddleShaderName + "' missing (VT-02 not landed yet)";
            }
            EnsureFolder(MatFolder);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PuddleMatPath);
            if (mat == null)
            {
                mat = new Material(puddleShader);
                mat.name = "M_Puddle";
                AssetDatabase.CreateAsset(mat, PuddleMatPath);
            }
            else if (mat.shader != puddleShader) mat.shader = puddleShader;
            mat.SetColor("_Tint", Hex(PuddleTintHex));
            mat.SetFloat("_Alpha", PuddleAlpha);
            mat.SetFloat("_CausticsStrength", PuddleCausticsStrength);
            mat.SetFloat("_FresnelPower", PuddleFresnelPower);
            mat.SetFloat("_FresnelBoost", PuddleFresnelBoost);
            mat.SetFloat("_DistortStrength", PuddleDistort);
            mat.SetFloat("_RippleSpeed", PuddleRippleSpeed);
            mat.SetFloat("_CausticsScale", PuddleCausticsScale);
            mat.SetFloat("_CausticsSpeed", PuddleCausticsSpeed);
            EditorUtility.SetDirty(mat);

            Transform existing = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == PuddlesRootName) existing = rootGo.transform;
            }
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            GameObject rootGo2 = new GameObject(PuddlesRootName);
            SceneManager.MoveGameObjectToScene(rootGo2, scene);
            rootGo2.transform.position = Vector3.zero;
            rootGo2.transform.rotation = Quaternion.identity;
            rootGo2.transform.localScale = Vector3.one;

            Type planar = FindType(PlanarTypeName);
            bool canAdd = planar != null && typeof(Component).IsAssignableFrom(planar);
            int addedComponent = 0, placed = 0;
            for (int i = 0; i < Puddles.Length; i++)
            {
                PuddleSpec spec = Puddles[i];
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                if (go == null) { warnings++; Debug.LogWarning("[VisualTone] CreatePrimitive(Quad) returned null - " + spec.Name + " skipped"); continue; }
                go.name = spec.Name;
                Collider col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                go.transform.SetParent(rootGo2.transform, false);
                go.transform.position = spec.Position;
                go.transform.rotation = Quaternion.Euler(90f, spec.Yaw, 0f); // flat on the ground (quad normal up)
                go.transform.localScale = new Vector3(spec.ScaleX, spec.ScaleZ, 1f);
                go.layer = WaterLayer;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
                if (canAdd)
                {
                    Component c = go.AddComponent(planar);
                    if (c != null) addedComponent++;
                }
                EditorUtility.SetDirty(go);
                placed++;
            }
            EditorUtility.SetDirty(rootGo2);
            string compNote = canAdd ? ("PlanarReflectionSurface on " + addedComponent + "/" + placed) : ("PlanarReflectionSurface type '" + PlanarTypeName + "' not found yet - add the component after Rocco VT-02 lands (note only)");
            return placed + "/" + Puddles.Length + " under " + PuddlesRootName + " (M_Puddle.mat = " + PuddleShaderName + ", tint " + PuddleTintHex + " alpha " + PuddleAlpha.ToString("F2")
                + ", caustics " + PuddleCausticsStrength.ToString("F2") + ", fresnel " + PuddleFresnelPower.ToString("F1") + "/" + PuddleFresnelBoost.ToString("F1") + ", distort " + PuddleDistort.ToString("F3")
                + ", ripple " + PuddleRippleSpeed.ToString("F2") + ", causticsScale " + PuddleCausticsScale.ToString("F0") + ", causticsSpeed " + PuddleCausticsSpeed.ToString("F2") + "; quads flat (x 90), layer 4 Water, MeshCollider removed; " + compNote + ")";
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        private static Type FindType(string fullName)
        {
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type t = null;
                try { t = asms[i].GetType(fullName, false); }
                catch (Exception) { t = null; }
                if (t != null) return t;
            }
            return null;
        }

        private static Color Hex(string hex)
        {
            if (!string.IsNullOrEmpty(hex))
            {
                string h = hex.Trim();
                if (h.StartsWith("#")) h = h.Substring(1);
                if (h.Length == 6)
                {
                    int r, g, b;
                    if (int.TryParse(h.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)
                        && int.TryParse(h.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)
                        && int.TryParse(h.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b))
                    {
                        return new Color(r / 255f, g / 255f, b / 255f, 1f);
                    }
                }
            }
            Debug.LogWarning("[VisualTone] bad hex colour '" + hex + "' - magenta");
            return Color.magenta;
        }

        private static string ToHex(Color c)
        {
            return "#" + Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f).ToString("X2");
        }

        private static string FullPath(string assetPath)
        {
            const string prefix = "Assets/";
            if (assetPath != null && assetPath.StartsWith(prefix, StringComparison.Ordinal)) return Application.dataPath + "/" + assetPath.Substring(prefix.Length);
            return assetPath;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) || AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
