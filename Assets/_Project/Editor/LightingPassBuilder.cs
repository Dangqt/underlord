// LightingPassBuilder.cs - UNDERLORD T-062: Ashford dusk lighting pass (palette.md v3.2 "dusk - purple-amber Heartland").
//
// Menu:  Underlord/Apply Ashford Lighting Pass   (-executeMethod Underlord.EditorTools.LightingPassBuilder.Apply)
//
// CC0 normalisation pass (2026-12-28, docs/art/visual-tone.md sec. 13): neutral dusk baseline - ambient #5C4E73 /
// #4B425C / #3B3438 @ 3.10 (was #5E5278 / #4A4159 / #3B3135 @ 3.40), Dusk_Sun 4.30 -> 3.10, Dusk_Fill 0.65 -> 0.70,
// local lights lowered (street lamps 62 r15 -> 40 r16, sign pools 36/38/20 -> 26/27/15, interiors e.g. Spur 36/40/36 ->
// 22/24/22, Hardware 58/58 -> 34/34, Grow 40/10 -> 24/7, the 11 FillFloor fills -20 %; sum of the 38 local intensities
// 879.6 -> 580.4), post postExposure 0.25 -> 0.00, bloom 1.10/0.40 -> 1.20/0.30. The prose below is the historical
// T-075 / VT-06 / L3-L4 record; the effective values are the Lights[] table + the constants in this file.
//
// Intensity recalibration pass (2026-12-28, docs/art/visual-tone.md sec. 14): after the CC0 pass the surfaces are real
// diffuse reflectors (linear albedo ~0.1-0.5), so the metallic-era intensities over-exposed every probe view (p50 ~197,
// walls / floors on the ACES plateau). Recalibrated against an offline model of the URP 17.7 diffuse + ACES output:
//   Dusk_Sun 3.10 -> 1.00, AmbientIntensity 3.10 -> 1.25, Dusk_Fill 0.70 -> 0.35, EVERY local light x0.40
//   (street lamps 40 -> 16 r16, sign pools 26/27/15 -> 10.4/10.8/6, Spur bar 22/24/22 -> 8.8/9.6/8.8, Hardware 34/34 ->
//   13.6/13.6, Grow 24/7 -> 9.6/2.8, the 11 FillFloor fills 0.52-2.6; sum of the 38 local intensities 580.4 -> 232.2).
//   Ranges, colours, fog and post (ACES, exposure 0.00, bloom 1.20/0.30, contrast +6, saturation -4, WB -6, vignette
//   0.22) are unchanged. Predicted probe (visual-tone.md sec. 14.3): sunlit walls 62-87, shadowed pale wall 23.8,
//   interior floors 90-156, grow-room front wall inner face 218 (< 225).
//
// sec. 14 addendum (2026-12-28, probe20 = first clean probe with the reflection-probe wash fixed, visual-tone.md sec.
// 14.7): colour / textures / clipping were good but the floor was too low (street_dusk meanL 27.1 with 43.5 % < 12,
// hardware_wide 46.0 / 34.8 %, spur_bar 36.7 / 35.4 %, motel_room 11.8 / 73.4 %; grow_room 95.1 and alley_still 78.7
// were in range and are kept). Levers raised here (ambient / fill / lamps first, local fill boosts after):
//   AmbientIntensity 1.25 -> 1.55, Dusk_Fill 0.35 -> 0.50, Dusk_Sun 1.00 kept;
//   street lamps 16 r16 -> 40 r22, sign pools 10.4/10.8/6 -> 12.5/13/7.2 (x1.2);
//   Spur bar practicals x1.85 (8.8/9.6/8.8 -> 16.5/18/16.5, Bounce 4 -> 6, back room 8/7.2 -> 14/12.5);
//   hardware practicals 13.6 -> 24 (x1.76); motel room 2.8/1.6/1.6 -> 10/5.6/5.6 (x3.5-3.57), FillFloor 0.52 -> 1.6;
//   walkway 7.2 -> 12, car-wash fronts 4.8/4 -> 7.5/6.5; grow room 9.6 -> 9.0 (-6 %), grow fills kept;
//   FillFloor fills only a small nudge (they sit at y 1.1-1.2, so their floor spot is already ~150-170 luma and must
//   not become a hot spot): SpurBar 2.6 -> 3.0 (+W 2.08 -> 2.4, +E 2.24 -> 2.6), Hardware 2.6 -> 3.0 (+S 1.12 -> 1.4,
//   +W/E 0.96 -> 1.3), alley still fills kept; NEW shadowless ceiling-wash fills (mid-room, 1.7-1.9 m below the
//   ceilings: ceiling directly above ~50-55 luma, no hot spot) Interior_SpurBar_FillCeil 1.6 r16 @ (17.5, 2.4, 16.2)
//   and Interior_Hardware_FillCeil 2.1 r20 @ (46, 3.2, 11.0) -> 42 lights (2 dir + 40 local; fills 19, practicals 22).
//   The road asphalt _BaseColor is lifted 0.27 -> 0.40 luma (VisualToneBuilder.AsphaltTint + DayNightRigBuilder
//   AsphaltTargetLuma) - the only way to get the street < 12 share down: at 2.8 % effective reflectance the road stayed
//   ~1-7 luma under any sane lamp / ambient level.
//
// sec. 14.8 (2026-12-28, probe21, street only - interiors were in target and stay): probe21 hardware 66.4, spur 54.4,
// grow 98.2, motel 54.7 (lights work at 10), alley 79.7; street 29.4 / <12 35.9 %. Cause: the old 120/60 deg lamp cone
// at 5.55 m height is full only within 3.2 m and zero beyond 9.6 m (AngleAttenuation^2) on top of inverse-square
// falloff ((1/d^2)(1-(d/r)^4)^2; URPLightFalloffSettings m_LightFalloffMode 0 = InverseSquared), and the static
// lightmapped road / sidewalk ignore the runtime ambient (lightmap bakedGI only) -> only Dusk_Fill lights them.
// Changes: Dusk_Fill 0.50 -> 0.90; street lamps 40 r22 cone 120/60 -> 84 r22 cone 150/100; grow room 9.0 -> 8.3
// (-8 %, offsets the fill rise; keep <= ~103); road asphalt _BaseColor 0.40 -> 0.50 luma (0.50, 0.49, 0.50).
// Predicted street (ground-plane model + probe21 pixels): meanL 45.1, p50 37.9, p95 96, <12 10.7 %, road 24.1,
// near sidewalk 30.1, >230 0 %. The inline "VT-06 / L3/L4 gate" numbers in the table comments are history; the
// literal in each entry is the current value.
//
// Opens Assets/_Project/Scenes/City_Ashford.unity (single), replaces the greybox day lighting with the dusk rig and
// saves the scene + assets. Idempotent: every object/asset is looked up by name/path and updated in place (no
// duplicates); stale children of Lighting_Dusk are removed. Every step is guarded: a missing file logs a warning and
// the rest still applies. Run order: LightingPassBuilder.Apply -> BakeBuilder.BakeLighting (~90 s; lightmaps are stale
// until rebaked) -> Play / BuildScript.BuildMac. BakeBuilder owns Ashford_Lighting.lighting - this builder does not
// touch the LightingSettings asset.
//
// What it writes:
//   Sky       Art/Materials/Sky_Ashford_Dusk.mat (Skybox/Panoramic, _MainTex = Art/Textures/T_Sky_Dusk_Equirect.png,
//             _Mapping 1 = Latitude Longitude Layout, _ImageType 0 = 360 Degrees, _Exposure 1, _Rotation 0,
//             _Tint neutral-warm) -> RenderSettings.skybox; RenderSettings.sun = Lighting_Dusk/Dusk_Sun. The equirect
//             import is tuned (Default, sRGB, mips, 2048, CompressedHQ, wrap U Repeat / V Clamp, NPOT scale None).
//   Ambient   RenderSettings.ambientMode = Trilight (skybox-equivalent gradient): lifted dusk-slate sky #5E5278,
//             equator #4A4159, ground #3B3135, intensity 3.40 (L3/L4 follow-up ambient lift; was VT-06 #5A4E88 / #B88E70
//             / #3A3248 x 2.80 after the Linear retune). The DayNightLightingRig uses the same values as its t = 0.30
//             reference and scales them over the day (night floor 1.05 = 30.9 % of 3.40, night indigo #2E2C4E/#3A3450/
//             #262230; noon #8FA6D8/#D8D2C8/#6A6470) - see docs/art/visual-tone.md "Day/night rig".
//   Fog       on, ExponentialSquared, colour #3E3050, density 0.0070.
//   Lights    Root "Lighting_Dusk": Dusk_Sun (directional, #FFB36B, 1.20, euler (14, 215, 0), Soft shadows, strength
//             0.90, bias 0.05 / normal bias 0.4 / near 0.2, Mixed), Dusk_Fill (directional, #7E86C8, 0.65, euler (35, 35, 0),
//             no shadows, Realtime) - VT-06: sun 1.5 -> 1.2, fill 0.25 -> 0.22, strength 0.85 -> 0.9; L3/L4 gate: Dusk_Fill
//             0.22 -> 0.65 (the shadowless sky fill for the road and the north-facing houses at dusk),
//             4 street-lamp spots (down, #FFB060, 12, range 12, 120 deg / inner 60), 3 sign points (Spur neon #FF5E8C,
//             car-wash tower #FF8A3D, hardware board #FFE0B0) and 14 interior / front points (T-075 final values after the
//             main agent's render-probe tuning: Spur bar x3 #FFC078 15/17/15 r12/13/12, Spur back room x2 #FFC890 11/10,
//             Corner Store / hardware x2 #E4ECFF 24 at y 4.0 (lowered from 4.6) r14, motel room x2 #FFD29A 5 + 2.2 fill,
//             motel walkway x2 #FFD2A0 6.5 r13, alley still #FFB060 4.5 r9, car-wash front x2 #F4EFE8 6/5; L2-05 grow
//             room x2: Interior_GrowRoom #C9A6FF 14 r8 over the tray bench (ceiling - 0.50), Interior_GrowRoom_Fill
//             #FFD0A0 3.5 r5 inside the door; VT-06 interior fills / taming: Spur bar A/B/C 12/13/12 + Interior_SpurBar_Bounce
//             #FFB878 4.5 r6 at (17.5, 1.05, 15.85) in front of the counter, hardware 20/20 r14, motel 3.2 + 1.6 fill +
//             Interior_MotelRoom_CoolFill #8FA0D8 1.6 r5 at (40.6, 2.0, 54.4), alley still 3.5 r9 + Interior_AlleyStill_Key
//             #FFC480 3.0 r3.5 at (32.75, 1.35, 12.0) + Interior_AlleyStill_Cool #8FA6D8 1.2 r3 at (33.8, 2.0, 12.6); L3/L4
//             follow-up bounce fills (shadowless, waist height, one per interior): Interior_SpurBar_FillFloor #C9C2E0 8 r16
//             at (17.5, 1.15, 18.4), Interior_Hardware_FillFloor #C9C2E0 8 r18 at (46, 1.2, 15), Interior_MotelRoom_FillFloor
//             #C9C2E0 6 r12 at (41.9, 1.1, 54.3), Interior_AlleyStill_FillFloor #C9C2E0 6.5 r14 at (32, 1.1, 12.8),
//             Interior_GrowRoom_FillFloor #E0C7A8 7 r12 at (46.1, 1.15, 55.6)) - all Mixed, shadows None. L3/L4 gate retune
//             (2026-12-28): +6 wash fills (SpurBar_FillFloor_W 6.5 r12 @ (10.0, 1.20, 15.4), SpurBar_FillFloor_E 7.0 r14
//             @ (25.0, 1.15, 16.2), Hardware_FillFloor_S 3.5 r11 @ (46.0, 1.30, 13.0), Hardware_FillFloor_W / _E 3.0 r14
//             @ (39.5 / 52.5, 1.20, 13.5), AlleyStill_FillFloor_E 4.5 r9 @ (32.6, 1.20, 13.6)); MotelRoom_FillFloor 6 r12
//             -> 1.6 r9; motel lamps 10/5/5 -> 8/4/4; SpurBar A/B/C 12/13/12 -> 11/12/11; Hardware Front/Back 20/20 ->
//             18/18; AlleyStill 10 -> 8.5, AlleyStill_FillFloor 6.5 -> 7.5. Every other Light
//             in the scene (the greybox Ashford_Lighting Sun / Interior point lights / street lamp lights) is switched off
//             (not deleted). 40 lights total (2 directional, 34 point, 4 spot), 1 shadow caster (Dusk_Sun). Ambient / fog
//             are unchanged from T-062 apart from the ambient lifts above. Run DayNightRigBuilder.Build AFTER this builder:
//             it records these intensities as the rig's base values (re-running LightingPassBuilder requires re-running
//             DayNightRigBuilder.Build).
//   Emission  Ashford_Sign_Neon.mat _EmissionColor (4.2, 2.27, 0.72) and Kit_Glow_Warm.mat (2.9, 2.25, 1.45) with the
//             _EMISSION keyword ON (URP Simple Lit gates emission behind it; the greybox materials had the HDR colour
//             but not the keyword) so the signs / warm fixtures bloom.
//   Post      Settings/Lighting/Ashford_PostProfile.asset (VolumeProfile: Tonemapping ACES, Bloom 1.10 / 0.40 / 0.60
//             slight warm tint, ColorAdjustments +0.25 / +6 / -4 / #F4F1EE, Vignette 0.22 / 0.40, WhiteBalance -6 / 0,
//             ShadowsMidtonesHighlights shadows (0.94, 0.97, 1.08) midtones (1, 1, 1) highlights (1.06, 1.02, 0.95) -
//             VT-01 / VT-06 retune) on "Lighting_Dusk/Global Volume" (Volume, isGlobal, priority 0, sharedProfile).
//   Camera    PlayerCamera: UniversalAdditionalCameraData added when missing, renderPostProcessing = true,
//             dithering = true, renderShadows = true; Camera allowHDR / allowMSAA on.
//   URP       Underlord_URP_Asset.asset: shadowDistance 65 m, cascade count 4, main light shadows on, soft shadows on,
//             main light shadowmap 4096 (VT-01: was 2048), soft shadow quality High (3; was 2), shadow depth / normal
//             bias 1, color grading HDR (MSAA 2x, renderScale 1.0 untouched);
//             Underlord_URP_Renderer.asset: postProcessData = URP's PostProcessData.asset when it was null (URP
//             post-processing needs it).
//   Statics   VT-06: every MeshRenderer under the scene roots Ashford_Geometry / GrowRoom / House_District gets
//             StaticEditorFlags ContributeGI | ReflectionProbeStatic | BatchingStatic (the greybox builder never set
//             them); logged as "static flags: N renderer(s) ...".
//
// Editor-only. UnityEditor + UnityEngine + UnityEngine.Rendering + UnityEngine.Rendering.Universal (URP + Core RP).
// Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent runs the
// batch and checks the screenshots.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class LightingPassBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string RootName = "Lighting_Dusk";
        public const string VolumeObjectName = "Global Volume";
        public const string SkyMaterialPath = "Assets/_Project/Art/Materials/Sky_Ashford_Dusk.mat";
        public const string EquirectPath = "Assets/_Project/Art/Textures/T_Sky_Dusk_Equirect.png";
        public const string FallbackSkyPath = "Assets/_Project/Art/Materials/Sky_Dusk.mat";
        public const string NeonMatPath = "Assets/_Project/Art/Materials/Ashford_Sign_Neon.mat";
        public const string GlowMatPath = "Assets/_Project/Art/Materials/Kit_Glow_Warm.mat";
        public const string ProfilePath = "Assets/_Project/Settings/Lighting/Ashford_PostProfile.asset";
        public const string UrpAssetPath = "Assets/_Project/Settings/URP/Underlord_URP_Asset.asset";
        public const string UrpRendererPath = "Assets/_Project/Settings/URP/Underlord_URP_Renderer.asset";
        public const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";
        public const string CameraName = "PlayerCamera";

        // ---- environment (dusk, purple-amber) ----------------------------------------------------------------
        // VT-06 (visual-tone fixes): lifted ambient bounce floor - dusk-violet sky, warm equator, lifted ground
        // (ground was #1E1A24 - crushed blacks), intensity 1.0 -> 1.30.
        // Lifted dusk-slate palette (user review of the 6-shot contact sheet: pitch-black corners / ceilings): sky
        // #5E5278, equator #4A4159, ground #3B3135 (the warm-dark ground lights ceilings / overhangs undersides and bar
        // fronts). Intensity 2.80 -> 3.40 (x1.21): the old warm equator #B88E70 is replaced by a cool slate one, so the
        // linear energy moves into sky + ground; 3.40 keeps the mid-tones near the probe10 set. The DayNightLightingRig
        // (Editor/DayNightRigBuilder.cs) authors the same values as its t = 0.30 reference (maxEnvironmentIntensity 3.40).
        // CC0 normalisation pass (docs/art/visual-tone.md sec. 12.3): neutral dusk baseline - no green in the ambient
        // (sky #5C4E73 / equator #4B425C / ground #3B3438), intensity 3.40 -> 3.10 (the sun drops 4.30 -> 3.10 in the
        // same pass, so the ambient : sun ratio rises 0.79 -> 1.00 and the fill / practicals were lowered with it).
        // Intensity recalibration pass (sec. 14): intensity 3.10 -> 1.25 (the env colours are unchanged; 1.25 x the
        // dusk-slate trilight gives the ~24/255 shadowed pale wall and ~14/255 shadowed concrete of the model).
        // sec. 14 addendum (probe20 was leaned the other way: street 43.5 % / motel 73.4 % of pixels < 12 luma): the
        // ambient floor carries the dark walls / ceilings, so intensity 1.25 -> 1.55 (the env colours are unchanged).
        // Fog stays the neutral purple #3E3050.
        public const string AmbientSkyHex = "#5C4E73";
        public const string AmbientEquatorHex = "#4B425C";
        public const string AmbientGroundHex = "#3B3438";
        public const float AmbientIntensity = 1.55f;
        public const float NightEnvironmentFloorRatio = 0.306f; // DayNightRigBuilder night floor = 30.6 % of the reference (0.4743 of 1.55)
        public const string FogHex = "#3E3050";
        public const float FogDensity = 0.0070f;
        public const string SunHex = "#FFB36B", FillHex = "#7E86C8";
        // L3/L4 gate (probe11: street_dusk 29.3 % near-black, houses_ne 38.9 %; the 14 deg sun is shadowed by the south
        // row so the road / north-facing houses only see the shadowless Dusk_Fill): FillIntensity 0.22 -> 0.65.
        // CC0 normalisation pass: sun 4.30 -> 3.10 (tame the flat white clip on lit walls / the grow-room door), fill 0.65
        // -> 0.70 (the shadowed street / north-facing houses keep their lift with the lower sun); strength 0.9 kept.
        // Intensity recalibration pass (sec. 14): sun 3.10 -> 1.00, fill 0.70 -> 0.35 (sun : fill ratio kept at
        // 2.86 : 1; the fill carries the north-facing facades and the road, NdotL 0.67 / 0.57); strength 0.9 kept.
        // sec. 14 addendum: fill 0.35 -> 0.50 (probe20 street / north facades too dark: the shadowless fill is the only
        // sky light on the north-facing rows and the road; sun kept at 1.00); strength 0.9 kept.
        // sec. 14.8 (probe21): fill 0.50 -> 0.90. The road / sidewalk / house walls are lightmapped STATIC renderers: URP/Lit
        // samples the lightmap for bakedGI (baked indirect, ~0.005-0.02) and ignores the runtime ambient SH, so the
        // realtime Dusk_Fill directional is their only sky light (probe21 sidewalk E ~ 0.5 x fill x NdotL = 0.06-0.17).
        public const float SunIntensity = 1.00f, FillIntensity = 0.90f, SunShadowStrength = 0.9f;
        public const float SunShadowBias = 0.05f, SunShadowNormalBias = 0.4f, SunShadowNearPlane = 0.2f; // VT-01: sane directional shadow biases
        public const float SunElevation = 14f, SunYaw = 215f, FillElevation = 35f, FillYaw = 35f;
        public const string StreetLampHex = "#FFB060", NeonSpurHex = "#FF5E8C", NeonCarWashHex = "#FF8A3D", SignWarmHex = "#FFE0B0";
        // T-075 interior colours: Spur warm amber #FFC078, motel warm #FFD29A, hardware cool white #E4ECFF, alley still
        // #FFB060, car-wash front neutral #F4EFE8, walkway #FFD2A0, back room #FFC890.
        public const string BarHex = "#FFC078", BackRoomHex = "#FFC890", ShopCoolHex = "#E4ECFF", MotelRoomHex = "#FFD29A";
        public const string WalkwayHex = "#FFD2A0", AlleyHex = "#FFB060", CarWashFrontHex = "#F4EFE8";
        // L2-05 Back-Room Grow (GrowRoomBuilder): violet grow-lamp pool #C9A6FF + warm entry fill #FFD0A0.
        public const string GrowRoomHex = "#C9A6FF", GrowRoomFillHex = "#FFD0A0";
        // VT-06 interior fills: motel cool bounce #8FA0D8, Spur bar low warm bounce #FFB878, alley still key #FFC480 + cool backdrop #8FA6D8.
        public const string CoolFillHex = "#8FA0D8", BounceHex = "#FFB878", AlleyKeyHex = "#FFC480", AlleyCoolHex = "#8FA6D8";
        // L3/L4 follow-up: shadowless floor/wall bounce fills (one per interior, waist height y 1.1-1.2, r 12-18).
        public const string FillFloorCoolHex = "#C9C2E0", FillFloorWarmHex = "#E0C7A8";
        // sec. 14 addendum: ceiling-wash fill colours (Spur bar soft amber to blend with the bar lamps; hardware cool).
        public const string SpurCeilFillHex = "#FFD0A0";

        // ---- emission targets (HDR, linear) --------------------------------------------------------------------
        public static readonly Color NeonEmission = new Color(4.2f, 2.27f, 0.72f, 1f);
        public static readonly Color GlowEmission = new Color(2.9f, 2.25f, 1.45f, 1f);

        // ---- post-processing values (T-062 brief) ---------------------------------------------------------------
        // VT-01 / VT-06 grade retune: only neon / lamp emission blooms (threshold 1.1), cooler-neutral filter, less contrast and
        // saturation (was a heavy orange cast with crushed blacks), slightly brighter exposure, vignette 0.22 / 0.40.
        // VisualToneBuilder.RetunePost writes the same numbers + ShadowsMidtonesHighlights + the SSAO volume override.
        // CC0 normalisation pass: postExposure 0.25 -> 0.00, bloom threshold 1.10 -> 1.20, intensity 0.40 -> 0.30
        // (VisualToneBuilder.RetunePost writes the same numbers).
        public const float BloomThreshold = 1.20f, BloomIntensity = 0.30f, BloomScatter = 0.60f;
        public const float PostExposure = 0.0f, Contrast = 6f, Saturation = -4f;
        public const string ColorFilterHex = "#F4F1EE";
        public const float VignetteIntensity = 0.22f, VignetteSmoothness = 0.40f, WhiteBalanceTemperature = -6f;

        // ---- URP shadow tweaks -----------------------------------------------------------------------------------
        // PERF (2026-12-31): shadow budget trimmed from 65 m / 4 cascades / 4096 to 45 m / 3 cascades / 2048 (the
        // LOD detail renderers also no longer cast sun shadows; see docs/team/perf-2026-12-31.md).
        public const float ShadowDistance = 45f;
        public const int ShadowCascades = 3;
        public const int MainLightShadowmapResolution = 2048; // 4096 -> 2048 (perf pass; VT-01 was 2048 originally)
        public const int SoftShadowQualityHigh = 3;           // URP SoftShadowQuality: 0 UsePipelineSettings, 1 Low, 2 Medium, 3 High (was 2)
        public const float ShadowDepthBias = 1f, ShadowNormalBias = 1f;

        private struct LightSpec
        {
            public string Name;
            public Vector3 Position;
            public Vector3 Euler;
            public LightType Type;
            public string Hex;
            public float Intensity;
            public float Range;
            public float SpotAngle;
            public float InnerSpotAngle;
            public LightShadows Shadows;
            public float ShadowStrength;
            public LightmapBakeType Bake;
        }

        private static LightSpec Dir(string name, string hex, float intensity, float elevation, float yaw, LightShadows shadows, float strength, LightmapBakeType bake)
        {
            LightSpec s = new LightSpec();
            s.Name = name; s.Hex = hex; s.Intensity = intensity; s.Euler = new Vector3(elevation, yaw, 0f); s.Type = LightType.Directional;
            s.Shadows = shadows; s.ShadowStrength = strength; s.Bake = bake; s.Range = 10f;
            return s;
        }

        private static LightSpec Point(string name, float x, float y, float z, string hex, float intensity, float range)
        {
            LightSpec s = new LightSpec();
            s.Name = name; s.Position = new Vector3(x, y, z); s.Type = LightType.Point; s.Hex = hex; s.Intensity = intensity; s.Range = range;
            s.Shadows = LightShadows.None; s.Bake = LightmapBakeType.Mixed;
            return s;
        }

        private static LightSpec SpotDown(string name, float x, float y, float z, string hex, float intensity, float range, float angle, float inner)
        {
            LightSpec s = new LightSpec();
            s.Name = name; s.Position = new Vector3(x, y, z); s.Euler = new Vector3(90f, 0f, 0f); s.Type = LightType.Spot; s.Hex = hex;
            s.Intensity = intensity; s.Range = range; s.SpotAngle = angle; s.InnerSpotAngle = inner;
            s.Shadows = LightShadows.None; s.Bake = LightmapBakeType.Mixed;
            return s;
        }

        /// <summary>The night/dusk rig: 2 directional lights + 4 street-lamp spots + 3 sign points + 27 interior / front points (incl. the L2-05 grow room x2 + the 11 L3/L4 FillFloor bounce fills: 5 original + 6 wash fills) + 2 sec. 14 ceiling-wash fills (Interior_SpurBar_FillCeil, Interior_Hardware_FillCeil) = 42 lights (30 point), 1 shadow caster. Placed at its t = 0.30 reference by the DayNightLightingRig. Intensities: sec. 14 addendum (probe20 floor lift; see the header).</summary>
        private static readonly LightSpec[] Lights =
        {
            Dir("Dusk_Sun", SunHex, SunIntensity, SunElevation, SunYaw, LightShadows.Soft, SunShadowStrength, LightmapBakeType.Mixed),
            Dir("Dusk_Fill", FillHex, FillIntensity, FillElevation, FillYaw, LightShadows.None, 0f, LightmapBakeType.Realtime),
            // street lamps (positions = greybox lamp heads at 5.55 m above the road: lamp 1 (20, 23.45) arm +Z, 2 (66, 23.45)
            // arm +Z, 3 (46, 36.55) arm -Z, 4 (92, 36.55) arm -Z; light 1.4 m along the arm -> heads at z 24.85 / 35.15).
            // sec. 14.8 (probe21): URP 17.7 falloff is inverse-square (URPLightFalloffSettings m_LightFalloffMode 0 =
            // InverseSquared; RealtimeLights.hlsl (1/d^2)(1-(d/r)^4)^2) and the spot is AngleAttenuation^2 between the
            // inner (60 deg) and outer (120 deg) cones: at 5.55 m height the old 120/60 cone was full only within 3.2 m and
            // zero beyond 9.6 m -> the road got ~0.005-0.01 irradiance. Now 150/100 (full to 6.6 m, fades out at 20.7 m) and
            // intensity 84: road ~0.2-0.35 warm E at 5-10 m, sidewalk under the lamp ~145 luma, range 22 kept.
            SpotDown("Lamp_Street_1", 20.0f, 5.55f, 24.85f, StreetLampHex, 84f, 22f, 150f, 100f),
            SpotDown("Lamp_Street_2", 66.0f, 5.55f, 24.85f, StreetLampHex, 84f, 22f, 150f, 100f),
            SpotDown("Lamp_Street_3", 46.0f, 5.55f, 35.15f, StreetLampHex, 84f, 22f, 150f, 100f),
            SpotDown("Lamp_Street_4", 92.0f, 5.55f, 35.15f, StreetLampHex, 84f, 22f, 150f, 100f),
            // signs: Spur neon (magenta-rose), car-wash sign tower (amber-orange), hardware sign board (warm white)
            Point("Sign_SpurNeon", 22.75f, 3.45f, 23.0f, NeonSpurHex, 12.5f, 13f),
            Point("Sign_CarWashTower", 76.0f, 6.4f, 23.2f, NeonCarWashHex, 13f, 14f),
            Point("Sign_Hardware", 46.0f, 4.0f, 22.9f, SignWarmHex, 7.2f, 11f),
            // ---- interiors / fronts (T-075; intensities / ranges below are the FINAL probe-tuned values - the main agent
            // rendered interior probes and lowered the first pass: motel room 16 + 7 was blown out -> 5 + 2.2 fill, alley
            // 22 -> 4.5, Spur bar 20/24/20 stayed dark -> 15/17/15 r12-13, hardware 26 at y 4.6 stayed dark -> 24 at y 4.0
            // r14. Fixtures ~0.3-1.1 m below the greybox ceilings; geometry from AshfordGreyboxBuilder zone constants) ----
            // Spur bar room (x 6..30, z 11.1..21.75, ceiling 4.30; counter z 14.2..14.9, customers z 15..21.75): 3 warm
            // amber fixtures along the customer side, spilling over the counter to Randy behind the bar.
            Point("Interior_SpurBar_A", 12.0f, 3.85f, 17.2f, BarHex, 16.5f, 13f),   // VT-06: 15 -> 12; L3/L4 gate: 12 -> 11 (-8 %, offsets the wash fills on the floor and mean)
            Point("Interior_SpurBar_B", 17.5f, 3.85f, 17.2f, BarHex, 18f, 14f),   // VT-06: 17 -> 13; L3/L4 gate: 13 -> 12
            Point("Interior_SpurBar_C", 23.0f, 3.85f, 17.2f, BarHex, 16.5f, 13f),   // VT-06: 15 -> 12; L3/L4 gate: 12 -> 11
            // VT-06: low warm bounce grazing the bar counter front + stools (counter front face z 14.9 / top overhang 15.0,
            // stools at z 15.45 r 0.18 -> 15.27..15.63) at y 1.05, x 17.5 between stools 3 (15.4) and 4 (18.6).
            Point("Interior_SpurBar_Bounce", 17.5f, 1.05f, 15.85f, BounceHex, 6f, 7f),
            // Spur back room (x 6..30, z 2.25..10.9, ceiling 4.30; Darlene x 14.3, crate x 24.5): 2 fixtures, one per half.
            Point("Interior_SpurBack", 14.5f, 3.8f, 6.6f, BackRoomHex, 14f, 12f),
            Point("Interior_SpurBack_B", 22.0f, 3.8f, 6.4f, BackRoomHex, 12.5f, 11f),
            // Corner Store / hardware interior (x 34..58, z 4..22, ceiling 5.10; light tubes at z 17 / 8): 2 cool-white
            // fixtures at y 4.0 (lowered from 4.6 in the probe tune), range 14 covers the 23.5 m wide sales floor.
            Point("Interior_Hardware_Front", 46.0f, 4.0f, 15.5f, ShopCoolHex, 24f, 15f),  // VT-06: 24 -> 20; L3/L4 gate: 20 -> 18 (-10 %, offsets the wash fills)
            Point("Interior_Hardware_Back", 46.0f, 4.0f, 8.5f, ShopCoolHex, 24f, 15f),   // VT-06: 24 -> 20; L3/L4 gate: 20 -> 18
            // Motel room 8 (player spawn; x 39.1..43.8, z 50.2..55.8, ceiling 3.30): warm ceiling light at the room
            // centre + a low 1.6 m fill beside the nightstand lamp (39.6, 1.06, 52.8).
            Point("Interior_MotelRoom", 41.5f, 2.85f, 53.0f, MotelRoomHex, 22f, 10f),   // VT-06: 5 -> 3.2; L3/L4 gate: 10 -> 8 (motel_room +98 % over the ref 63)
            Point("Interior_MotelRoom_Fill", 40.3f, 1.6f, 52.9f, MotelRoomHex, 8.5f, 6f), // VT-06: 2.2 -> 1.6; L3/L4 gate: 5 -> 4
            // VT-06: cool bounce high on the far side from the door (door x 41..42 at z 50.2; bed x 39.25..40.35, z 53.3..55.5)
            // at y 2.0 next to the bed, 0.25 m clear of the mattress.
            Point("Interior_MotelRoom_CoolFill", 40.6f, 2.0f, 54.4f, CoolFillHex, 8.5f, 6f), // L3/L4 gate: 5 -> 4
            // Motel covered walkway (x 4..44, z 47.4..50, canopy 2.70; glow strips at x 16 / 41.5): range 13 meets mid-way.
            Point("Interior_MotelWalkway_A", 16.0f, 2.4f, 48.8f, WalkwayHex, 12f, 14f),
            Point("Interior_MotelWalkway_B", 41.5f, 2.4f, 48.8f, WalkwayHex, 12f, 14f),
            // Alley still (open alley x 30..34, z 6..22; bulb at (33.55, 2.90, 12.0)): warm work light over the station.
            Point("Interior_AlleyStill", 33.2f, 2.7f, 12.0f, AlleyHex, 2.8f, 9f),      // VT-06: 4.5 -> 3.5; L3/L4 gate: 10 -> 8.5 (rebalances the hot wall patch onto the floor / crates)
            // VT-06: warm key tight on the copper pot's west / player side (pot surface x 32.88, z 11.68..12.32, y 0.55..1.35)
            // to rim the facets + a cool accent in front of the Hardware west wall (x 34) behind the still.
            Point("Interior_AlleyStill_Key", 32.75f, 1.35f, 12.0f, AlleyKeyHex, 2.6f, 4.0f),
            Point("Interior_AlleyStill_Cool", 33.8f, 2.0f, 12.6f, AlleyCoolHex, 1.2f, 3.5f),
            // Car-wash bay front (z 22, x 62..90): neutral facade wash, main over the bays + west side at the change machine.
            Point("Exterior_CarWashFront", 76.0f, 2.8f, 23.4f, CarWashFrontHex, 7.5f, 11f),
            Point("Exterior_CarWashFront_West", 64.5f, 2.6f, 23.3f, CarWashFrontHex, 6.5f, 9f),
            // ---- L2-05 Back-Room Grow (GrowRoomBuilder.Build): room interior world x 44.7..47.9, z 53.0..57.6, floor 0.02,
            // ceiling 2.82; tray bench centre (47.52, 55.40). Main violet pool over the 5 trays + warm entry fill inside the door
            // (world = GrowRoomBuilder.GrowRoomLightWorld / GrowRoomFillWorld). ----
            Point("Interior_GrowRoom", 47.52f, 2.32f, 55.40f, GrowRoomHex, 8.3f, 9f),
            Point("Interior_GrowRoom_Fill", 46.30f, 1.80f, 53.35f, GrowRoomFillHex, 2.8f, 5f),
            // ---- L3/L4 follow-up (contact-sheet review: pitch-black corners / ceilings / under-counter fronts / shadow
            // sides): ONE shadowless bounce fill per interior at waist height (y 1.1-1.2), centre or opposite the main
            // lamp, range 12-18 m, cool-neutral #C9C2E0 in the warm rooms and soft warm #E0C7A8 in the purple grow room.
            // All contain "Fill" -> Fill-classified by DayNightRigBuilder (follow the fill curve: 0.92 at noon,
            // 1.0 at t = 0.30, 1.2333 at night). Lights 29 -> 34 (2 directional, 28 point, 4 spot). ----
            Point("Interior_SpurBar_FillFloor", 17.5f, 1.15f, 18.4f, FillFloorCoolHex, 3f, 16f),      // room centre between the counter (z 14.9) and the tables (z 19.4)
            Point("Interior_Hardware_FillFloor", 46.0f, 1.20f, 15.0f, FillFloorCoolHex, 3f, 18f),     // sales floor centre, below / in front of the front ceiling fixture
            // L3/L4 gate retune (probe11: motel_room +98 % over the ref 63 -> the FillFloor 6 r12 dominated the small room;
            // 6 r12 -> 1.6 r9, the room's other lamps 10/5/5 -> 8/4/4 above): back to the probe10 reference level.
            Point("Interior_MotelRoom_FillFloor", 41.9f, 1.10f, 54.3f, FillFloorCoolHex, 2.4f, 9f),    // free floor opposite the bed (bed x 39.25..40.35, z 53.3..55.5)
            Point("Interior_AlleyStill_FillFloor", 32.0f, 1.10f, 12.8f, FillFloorCoolHex, 2.4f, 14f),  // alley floor 0.8 m north of the player spot (32.2, 12.0), clear of the still crate (z 12.65..13.25); L3/L4 gate: 6.5 -> 7.5
            Point("Interior_GrowRoom_FillFloor", 46.1f, 1.15f, 55.6f, FillFloorWarmHex, 2.24f, 12f),      // grow-room aisle (floor 0.02, bench x 47.22..47.82, tent x <= 45.8)
            // ---- L3/L4 gate retune (probe11 near-black: spur_bar 27.8 %, hardware 57.7 %, hardware_wide 26.2 %,
            // alley_still 19.1 %; black ceilings / dark counter fronts / room ends): 6 more shadowless wash fills at waist /
            // counter height, all "Fill" -> Fill-classified. They sit in the dark halves of the two big rooms (the 23.5 m
            // Spur bar and the 23.5 m hardware store, both with their lamps only at x = 12..23 / x = 46) and beside the
            // still crates; the practical intensities above were lowered ~8-10 % so the floor / mean stay put.
            // Lights 34 -> 40 (2 directional, 34 point, 4 spot; 1 shadow caster Dusk_Sun). ----
            Point("Interior_SpurBar_FillFloor_W", 10.0f, 1.20f, 15.4f, FillFloorCoolHex, 2.4f, 12f),    // Spur bar west half, counter side (x 6..13), 0.5 m in front of the counter front
            Point("Interior_SpurBar_FillFloor_E", 25.0f, 1.15f, 16.2f, FillFloorCoolHex, 2.6f, 14f),    // Spur bar east half (x 20..30): ceiling east, counter front east, east wall
            Point("Interior_Hardware_FillFloor_S", 46.0f, 1.30f, 13.0f, FillFloorCoolHex, 1.4f, 11f),   // hardware sales aisle in front of the mid-room counters (fronts at z 10.9)
            Point("Interior_Hardware_FillFloor_W", 39.5f, 1.20f, 13.5f, FillFloorCoolHex, 1.3f, 14f),   // hardware west wing (x 34..43): west wall, ceiling, west shelves
            Point("Interior_Hardware_FillFloor_E", 52.5f, 1.20f, 13.5f, FillFloorCoolHex, 1.3f, 14f),   // hardware east wing (x 49..58): east wall, ceiling, east shelves
            Point("Interior_AlleyStill_FillFloor_E", 32.6f, 1.20f, 13.6f, FillFloorCoolHex, 1.44f, 9f),  // alley floor 0.4 m north of the still crate (z 12.65..13.25): crates, low right wall, floor
            // sec. 14 addendum (probe20: ceiling / upper walls < 12 luma in the hardware store and the Spur bar): two
            // shadowless ceiling-wash fills, mid-room at y 2.5-3.2 (1.8-2.1 m below the ceilings, so no hot spot: the ceiling
            // directly above reads ~50-55 luma), range 16-20, Fill-classified (name contains 'Fill').
            Point("Interior_SpurBar_FillCeil", 17.5f, 2.4f, 16.2f, SpurCeilFillHex, 1.6f, 16f),
            Point("Interior_Hardware_FillCeil", 46.0f, 3.2f, 11.0f, FillFloorCoolHex, 2.1f, 20f),
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Apply Ashford Lighting Pass", false, 62)]
        public static void Apply()
        {
            int warnings = 0;
            int errors = 0;
            try
            {
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[LightingPass] could not open " + ScenePath);
                    return;
                }
                AssetDatabase.Refresh();

                string skyNote = ApplySky(ref warnings);
                ApplyAmbientAndFog();

                Transform root = GetOrCreateRoot(scene);
                ApplyLights(root, ref warnings);
                int disabled = DisableOtherLights(root);
                string staticNote = EnsureStaticFlags(scene);
                Debug.Log("[LightingPass] static flags: " + staticNote);

                BoostEmission(NeonMatPath, NeonEmission, ref warnings);
                BoostEmission(GlowMatPath, GlowEmission, ref warnings);

                VolumeProfile profile = BuildProfile(ref warnings, ref errors);
                Volume volume = profile != null ? EnsureVolume(root, profile) : null;
                string camNote = EnsureCameraPostProcessing(scene, ref warnings);

                string urpNote = TuneUrpAsset(ref warnings);
                string ppdNote = EnsureRendererPostProcessData(ref warnings);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

                LogSummary(root, skyNote, disabled, camNote, urpNote, ppdNote, volume, saved, warnings, errors);
            }
            catch (Exception ex)
            {
                Debug.LogError("[LightingPass] failed: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        // =====================================================================================================
        //  SKY / AMBIENT / FOG
        // =====================================================================================================
        private static void ConfigureEquirect()
        {
            TextureImporter ti = AssetImporter.GetAtPath(EquirectPath) as TextureImporter;
            if (ti == null) return; // missing file -> ApplySky warns and keeps the fallback skybox
            bool changed = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; changed = true; } // 1408 x 704 stays 2:1
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; changed = true; }
            if (ti.wrapModeU != TextureWrapMode.Repeat) { ti.wrapModeU = TextureWrapMode.Repeat; changed = true; } // wraps at the 360 seam
            if (ti.wrapModeV != TextureWrapMode.Clamp) { ti.wrapModeV = TextureWrapMode.Clamp; changed = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        private static string ApplySky(ref int warnings)
        {
            ConfigureEquirect();
            Shader shader = Shader.Find("Skybox/Panoramic");
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(EquirectPath);
            if (shader == null || tex == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] sky: " + (shader == null ? "shader 'Skybox/Panoramic' not found" : "texture " + EquirectPath + " not found") + " - keeping the greybox skybox (" + FallbackSkyPath + ")");
                Material fallback = AssetDatabase.LoadAssetAtPath<Material>(FallbackSkyPath);
                if (fallback != null) RenderSettings.skybox = fallback;
                return fallback != null ? "fallback " + FallbackSkyPath : "unchanged";
            }

            Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (sky == null)
            {
                sky = new Material(shader);
                sky.name = "Sky_Ashford_Dusk";
                AssetDatabase.CreateAsset(sky, SkyMaterialPath);
            }
            else if (sky.shader != shader)
            {
                sky.shader = shader;
            }
            sky.SetTexture("_MainTex", tex);
            sky.SetFloat("_Mapping", 1f);       // Latitude Longitude Layout
            sky.SetFloat("_ImageType", 0f);     // 360 Degrees
            sky.SetFloat("_MirrorOnBack", 0f);
            sky.SetFloat("_Exposure", 1f);
            sky.SetFloat("_Rotation", 0f);
            sky.SetColor("_Tint", new Color(0.55f, 0.50f, 0.42f, 0.5f)); // default 0.5 grey = neutral; slightly warm
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            return "Sky_Ashford_Dusk.mat (Skybox/Panoramic, T_Sky_Dusk_Equirect, 360 lat-long, exposure 1.0, warm tint)";
        }

        private static void ApplyAmbientAndFog()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex(AmbientSkyHex);
            RenderSettings.ambientEquatorColor = Hex(AmbientEquatorHex);
            RenderSettings.ambientGroundColor = Hex(AmbientGroundHex);
            RenderSettings.ambientIntensity = AmbientIntensity;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Hex(FogHex);
            RenderSettings.fogDensity = FogDensity;
            // RenderSettings.defaultReflectionMode / reflectionIntensity left at their defaults.
        }

        // =====================================================================================================
        //  LIGHTS
        // =====================================================================================================
        private static Transform GetOrCreateRoot(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == RootName) return go.transform;
            }
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root.transform;
        }

        private static void ApplyLights(Transform root, ref int warnings)
        {
            // Idempotent: update the planned children in place; remove stale direct children from older passes.
            HashSet<string> planned = new HashSet<string>();
            for (int i = 0; i < Lights.Length; i++) planned.Add(Lights[i].Name);
            planned.Add(VolumeObjectName);

            List<GameObject> stale = new List<GameObject>();
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (!planned.Contains(child.name)) stale.Add(child.gameObject);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                Debug.Log("[LightingPass] removing stale Lighting_Dusk child '" + stale[i].name + "'");
                UnityEngine.Object.DestroyImmediate(stale[i]);
            }

            Light sunLight = null;
            for (int i = 0; i < Lights.Length; i++)
            {
                LightSpec spec = Lights[i];
                Transform child = root.Find(spec.Name);
                GameObject go;
                Light l;
                if (child == null)
                {
                    go = new GameObject(spec.Name);
                    go.transform.SetParent(root, false);
                    l = go.AddComponent<Light>();
                }
                else
                {
                    go = child.gameObject;
                    l = go.GetComponent<Light>();
                    if (l == null) l = go.AddComponent<Light>();
                }

                l.type = spec.Type;
                l.color = Hex(spec.Hex);
                l.intensity = spec.Intensity;
                l.shadows = spec.Shadows;
                l.shadowStrength = spec.Shadows == LightShadows.None ? 0f : spec.ShadowStrength;
                l.lightmapBakeType = spec.Bake;
                l.enabled = true;

                if (spec.Type == LightType.Directional)
                {
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(spec.Euler);
                    l.range = spec.Range;
                    if (spec.Name == "Dusk_Sun")
                    {
                        sunLight = l;
                        l.shadowBias = SunShadowBias;
                        l.shadowNormalBias = SunShadowNormalBias;
                        l.shadowNearPlane = SunShadowNearPlane;
                    }
                }
                else
                {
                    go.transform.position = spec.Position;
                    go.transform.rotation = spec.Type == LightType.Spot ? Quaternion.Euler(spec.Euler) : Quaternion.identity;
                    l.range = spec.Range;
                    if (spec.Type == LightType.Spot)
                    {
                        l.spotAngle = spec.SpotAngle;
                        l.innerSpotAngle = spec.InnerSpotAngle;
                    }
                }
                EditorUtility.SetDirty(l);
            }

            if (sunLight != null)
            {
                RenderSettings.sun = sunLight;
            }
            else
            {
                warnings++;
                Debug.LogWarning("[LightingPass] Dusk_Sun light was not created - RenderSettings.sun left unchanged");
            }
        }

        /// <summary>VT-06: the greybox builder never sets StaticEditorFlags, so the standard baker / reflection probes could
        /// skip the geometry. Every MeshRenderer under the scene roots Ashford_Geometry, GrowRoom and House_District gets
        /// ContributeGI | ReflectionProbeStatic | BatchingStatic (existing flags kept). Returns how many renderers changed.</summary>
        private static string EnsureStaticFlags(Scene scene)
        {
            string[] roots = { "Ashford_Geometry", "GrowRoom", "House_District" };
            int changed = 0, total = 0, rootsFound = 0;
            List<string> missingRoots = new List<string>();
            for (int r = 0; r < roots.Length; r++)
            {
                GameObject rootGo = null;
                foreach (GameObject go in scene.GetRootGameObjects()) if (go.name == roots[r]) { rootGo = go; break; }
                if (rootGo == null) { missingRoots.Add(roots[r]); continue; }
                rootsFound++;
                MeshRenderer[] renderers = rootGo.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    MeshRenderer mr = renderers[i];
                    if (mr == null) continue;
                    total++;
                    GameObject go = mr.gameObject;
                    StaticEditorFlags have = GameObjectUtility.GetStaticEditorFlags(go);
                    StaticEditorFlags want = have | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic;
                    if (want == have) continue;
                    GameObjectUtility.SetStaticEditorFlags(go, want);
                    EditorUtility.SetDirty(go);
                    changed++;
                }
            }
            string note = changed + " renderer(s) updated, " + (total - changed) + " already static, " + total + " MeshRenderers under " + rootsFound + "/" + roots.Length
                + " scene root(s) (Ashford_Geometry, GrowRoom, House_District) now ContributeGI | ReflectionProbeStatic | BatchingStatic";
            if (missingRoots.Count > 0) note += "; root(s) not in the scene yet: " + string.Join(", ", missingRoots.ToArray());
            return note;
        }

        /// <summary>Switches off every Light in the scene that is not under Lighting_Dusk (the greybox day rig: old Sun,
        /// 9 interior point lights, 4 street lamp lights). Geometry is never touched. Returns how many were switched off.</summary>
        private static int DisableOtherLights(Transform duskRoot)
        {
            int disabled = 0;
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo == null || rootGo == duskRoot.gameObject) continue;
                Light[] lights = rootGo.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    Light l = lights[i];
                    if (l == null || !l.enabled) continue;
                    l.enabled = false;
                    EditorUtility.SetDirty(l);
                    disabled++;
                }
            }
            return disabled;
        }

        private static void BoostEmission(string matPath, Color emission, ref int warnings)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] emission: material not found " + matPath);
                return;
            }
            if (!mat.HasProperty("_EmissionColor"))
            {
                warnings++;
                Debug.LogWarning("[LightingPass] emission: " + matPath + " has no _EmissionColor property (" + (mat.shader != null ? mat.shader.name : "no shader") + ")");
                return;
            }
            // URP Simple Lit compiles emission only behind the _EMISSION keyword - the greybox materials carried the HDR
            // _EmissionColor but not the keyword, so the signs / lamp fixtures did not glow at all.
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = mat.globalIlluminationFlags & ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(mat);
        }

        // =====================================================================================================
        //  POST-PROCESSING (profile + global volume + camera)
        // =====================================================================================================
        private static VolumeProfile BuildProfile(ref int warnings, ref int errors)
        {
            EnsureFolder(Path.GetDirectoryName(ProfilePath).Replace('\\', '/'));
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Ashford_PostProfile";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            Tonemapping tone = GetOrAdd<Tonemapping>(profile);
            SetParam(tone.mode, TonemappingMode.ACES);

            Bloom bloom = GetOrAdd<Bloom>(profile);
            SetParam(bloom.threshold, BloomThreshold);
            SetParam(bloom.intensity, BloomIntensity);
            SetParam(bloom.scatter, BloomScatter);
            SetParam(bloom.tint, new Color(1.0f, 0.93f, 0.84f, 1f)); // slight warm tint

            ColorAdjustments grade = GetOrAdd<ColorAdjustments>(profile);
            SetParam(grade.postExposure, PostExposure);
            SetParam(grade.contrast, Contrast);
            SetParam(grade.saturation, Saturation);
            SetParam(grade.colorFilter, Hex(ColorFilterHex));

            Vignette vignette = GetOrAdd<Vignette>(profile);
            SetParam(vignette.intensity, VignetteIntensity);
            SetParam(vignette.smoothness, VignetteSmoothness);

            WhiteBalance balance = GetOrAdd<WhiteBalance>(profile);
            SetParam(balance.temperature, WhiteBalanceTemperature);
            SetParam(balance.tint, 0f);

            // VT-01: slight split tone - cool shadows, warm highlights, neutral midtones (ShadowsMidtonesHighlights).
            ShadowsMidtonesHighlights smh = GetOrAdd<ShadowsMidtonesHighlights>(profile);
            SetParam(smh.shadows, new Vector4(0.94f, 0.97f, 1.08f, 0f));
            SetParam(smh.midtones, new Vector4(1f, 1f, 1f, 0f));
            SetParam(smh.highlights, new Vector4(1.06f, 1.02f, 0.95f, 0f));
            SetParam(smh.shadowsStart, 0f);
            SetParam(smh.shadowsEnd, 0.3f);
            SetParam(smh.highlightsStart, 0.55f);
            SetParam(smh.highlightsEnd, 1f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        /// <summary>Loads the component from the profile, or adds it as a hidden sub-asset (all overrides on).</summary>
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

        private static Volume EnsureVolume(Transform root, VolumeProfile profile)
        {
            Transform existing = root.Find(VolumeObjectName);
            GameObject go;
            Volume volume;
            if (existing == null)
            {
                go = new GameObject(VolumeObjectName);
                go.transform.SetParent(root, false);
                volume = go.AddComponent<Volume>();
            }
            else
            {
                go = existing.gameObject;
                volume = go.GetComponent<Volume>();
                if (volume == null) volume = go.AddComponent<Volume>();
            }
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.layer = 0; // Default: inside the camera's default volumeLayerMask
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.blendDistance = 0f;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
            EditorUtility.SetDirty(go);
            return volume;
        }

        private static string EnsureCameraPostProcessing(Scene scene, ref int warnings)
        {
            Transform camT = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                camT = FindIn(rootGo.transform, CameraName);
                if (camT != null) break;
            }
            Camera cam = camT != null ? camT.GetComponent<Camera>() : null;
            if (cam == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] camera '" + CameraName + "' not found in " + scene.name + " - post-processing not enabled on any camera (run Underlord/Wire Ashford Runtime first)");
                return "camera missing";
            }
            cam.allowHDR = true;
            cam.allowMSAA = true;
            UniversalAdditionalCameraData data = cam.GetComponent<UniversalAdditionalCameraData>();
            bool added = false;
            if (data == null)
            {
                data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); // URP camera data (was missing on the wired camera)
                added = true;
            }
            data.renderPostProcessing = true;
            data.dithering = true;     // kills gradient banding in the sky / fog
            data.renderShadows = true;
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(cam);
            return "'" + cam.gameObject.name + "': renderPostProcessing=true, dithering=true, renderShadows=true" + (added ? " (UniversalAdditionalCameraData added)" : " (existing UniversalAdditionalCameraData)");
        }

        // =====================================================================================================
        //  URP ASSET + RENDERER
        // =====================================================================================================
        private static string TuneUrpAsset(ref int warnings)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (asset == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] URP asset not found: " + UrpAssetPath + " (run Underlord/Setup Project)");
                return "URP asset missing";
            }
            asset.shadowDistance = ShadowDistance;           // 45 m (perf pass; was 65)
            asset.shadowCascadeCount = ShadowCascades;       // 2-4
            asset.shadowDepthBias = ShadowDepthBias;         // defaults
            asset.shadowNormalBias = ShadowNormalBias;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange; // ACES + bloom grade in HDR
            // msaaSampleCount (2) and renderScale (1.0) stay as set by ProjectSetupBuilder.
            // supportsMainLightShadows / supportsSoftShadows are read-only properties in URP 17.7 -> serialized fields.
            SerializedObject so = new SerializedObject(asset);
            SerializedProperty mainShadows = so.FindProperty("m_MainLightShadowsSupported");
            SerializedProperty softShadows = so.FindProperty("m_SoftShadowsSupported");
            if (mainShadows != null) mainShadows.boolValue = true; else { warnings++; Debug.LogWarning("[LightingPass] URP asset has no 'm_MainLightShadowsSupported' property"); }
            if (softShadows != null) softShadows.boolValue = true; else { warnings++; Debug.LogWarning("[LightingPass] URP asset has no 'm_SoftShadowsSupported' property"); }
            // VT-01: main light shadowmap 4096 (was 2048) + soft shadow quality High (3; was 2 Medium).
            SerializedProperty shadowRes = so.FindProperty("m_MainLightShadowmapResolution");
            if (shadowRes != null) shadowRes.intValue = MainLightShadowmapResolution; else { warnings++; Debug.LogWarning("[LightingPass] URP asset has no 'm_MainLightShadowmapResolution' property"); }
            SerializedProperty softQuality = so.FindProperty("m_SoftShadowQuality");
            if (softQuality != null) softQuality.intValue = SoftShadowQualityHigh; else { warnings++; Debug.LogWarning("[LightingPass] URP asset has no 'm_SoftShadowQuality' property"); }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return "shadowDistance " + asset.shadowDistance.ToString("F0") + " m, cascades " + asset.shadowCascadeCount + ", main shadows " + asset.supportsMainLightShadows + ", soft shadows " + asset.supportsSoftShadows
                + ", main light shadowmap " + asset.mainLightShadowmapResolution + ", soft shadow quality High (3), bias " + asset.shadowDepthBias.ToString("F1") + "/" + asset.shadowNormalBias.ToString("F1") + ", color grading " + asset.colorGradingMode
                + ", MSAA " + asset.msaaSampleCount + "x, renderScale " + asset.renderScale.ToString("F1");
        }

        private static string EnsureRendererPostProcessData(ref int warnings)
        {
            UnityEngine.Object renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(UrpRendererPath);
            if (renderer == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] URP renderer asset not found: " + UrpRendererPath + " (run Underlord/Setup Project)");
                return "renderer missing";
            }
            SerializedObject so = new SerializedObject(renderer);
            SerializedProperty p = so.FindProperty("postProcessData");
            if (p == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] " + UrpRendererPath + " has no 'postProcessData' property");
                return "no postProcessData property";
            }
            if (p.objectReferenceValue != null) return "already assigned (" + p.objectReferenceValue.name + ")";
            PostProcessData ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            if (ppd == null)
            {
                warnings++;
                Debug.LogWarning("[LightingPass] PostProcessData not found at " + PostProcessDataPath + " - URP post-processing cannot render the profile; create the renderer from the URP menu once");
                return "PostProcessData missing";
            }
            p.objectReferenceValue = ppd;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            return "assigned " + ppd.name + " (was null)";
        }

        // =====================================================================================================
        //  SUMMARY + HELPERS
        // =====================================================================================================
        private static void LogSummary(Transform root, string skyNote, int disabledGreybox, string camNote, string urpNote, string ppdNote, Volume volume, bool saved, int warnings, int errors)
        {
            int dir = 0, point = 0, spot = 0, shadowCasters = 0, total = 0;
            foreach (Light l in root.GetComponentsInChildren<Light>(true))
            {
                if (l == null || !l.enabled) continue;
                total++;
                if (l.type == LightType.Directional) dir++;
                else if (l.type == LightType.Point) point++;
                else if (l.type == LightType.Spot) spot++;
                if (l.shadows != LightShadows.None) shadowCasters++;
            }
            string volText = "NO VOLUME PROFILE";
            if (volume != null && volume.sharedProfile != null)
            {
                VolumeProfile p = volume.sharedProfile;
                volText = p.name + " (" + p.components.Count + " components: Tonemapping ACES, Bloom " + BloomThreshold.ToString("F2") + "/" + BloomIntensity.ToString("F2") + " scatter " + BloomScatter.ToString("F2")
                    + ", ColorAdjustments " + PostExposure.ToString("+0.00;-0.00") + "/" + Contrast.ToString("+0;-0") + "/" + Saturation.ToString("+0;-0") + " filter " + ColorFilterHex
                    + ", Vignette " + VignetteIntensity.ToString("F2") + "/" + VignetteSmoothness.ToString("F2") + ", WhiteBalance " + WhiteBalanceTemperature.ToString("+0;-0") + " tint 0, ShadowsMidtonesHighlights shadows (0.94, 0.97, 1.08) highlights (1.06, 1.02, 0.95)) on '" + volume.gameObject.name + "' global=" + volume.isGlobal + " priority=" + volume.priority;
            }
            Debug.Log("[LightingPass] sky: " + skyNote + "; sun = " + (RenderSettings.sun != null ? RenderSettings.sun.name : "(none)") + "; skybox = " + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "(null)"));
            Debug.Log("[LightingPass] ambient: " + RenderSettings.ambientMode + " (ambient source = trilight gradient (skybox-equivalent)) sky " + ToHex(RenderSettings.ambientSkyColor) + " equator " + ToHex(RenderSettings.ambientEquatorColor) + " ground " + ToHex(RenderSettings.ambientGroundColor)
                + " intensity " + RenderSettings.ambientIntensity.ToString("F2") + "; fog: " + RenderSettings.fog + " " + RenderSettings.fogMode + " " + ToHex(RenderSettings.fogColor) + " density " + RenderSettings.fogDensity.ToString("F4"));
            Debug.Log("[LightingPass] lights: " + total + " under " + RootName + " (directional " + dir + ", point " + point + ", spot " + spot + "; shadow casters " + shadowCasters + "); disabled " + disabledGreybox + " greybox light(s) elsewhere in the scene");
            Debug.Log("[LightingPass] post: " + volText + "; camera " + camNote + "; emission Neon " + NeonMatPath + " + Glow " + GlowMatPath + " (_EMISSION keyword on)");
            Debug.Log("[LightingPass] urp: " + urpNote + "; renderer postProcessData: " + ppdNote);
            Debug.Log("[LightingPass] applied: dusk lighting pass on " + ScenePath + " (scene saved " + saved + "), " + total + " lights / " + shadowCasters + " shadow caster, sky " + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "none")
                + "; NEXT: re-bake lighting (Underlord.EditorTools.BakeBuilder.BakeLighting, ~90 s); warnings=" + warnings + " errors=" + errors);
        }

        private static Transform FindIn(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform r = FindIn(t.GetChild(i), name);
                if (r != null) return r;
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
                    if (int.TryParse(h.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out r)
                        && int.TryParse(h.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out g)
                        && int.TryParse(h.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out b))
                    {
                        return new Color(r / 255f, g / 255f, b / 255f, 1f);
                    }
                }
            }
            Debug.LogWarning("[LightingPass] bad hex colour '" + hex + "' - magenta");
            return Color.magenta;
        }

        private static string ToHex(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c);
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
