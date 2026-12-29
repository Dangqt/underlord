// DayNightRigBuilder.cs - UNDERLORD L3/L4: normalized day/night lighting rig ("Lighting_Rig") + light probe group +
// ceiling / asphalt tone tweaks + reflection-probe check.
//
// Menu:  Underlord/Build Day Night Rig   (-executeMethod Underlord.EditorTools.DayNightRigBuilder.Build)
//
// Run order: LightingPassBuilder.Apply -> VisualToneBuilder.Apply -> CharacterImportBuilder.Build ->
//            DayNightRigBuilder.Build -> BakeBuilder.BakeLighting -> RenderProbe.CaptureDayNight.
// IMPORTANT: run this AFTER LightingPassBuilder.Apply (it records the 34 Lighting_Dusk light intensities as the rig's
// base values and the same ambient hexes as the t = 0.30 reference) and AFTER VisualToneBuilder.Apply (which resets
// Kit_Wall_Concrete._BumpScale and the asphalt _BaseColor). Re-running either of them requires re-running this builder.
// Idempotent: the scene roots Lighting_Rig and Lighting_Probes_Group are destroyed + recreated; materials are updated
// in place; the ReflectionProbes under Lighting_Probes are only checked (never duplicated).
//
// What Build() does (City_Ashford.unity, opened single + saved):
//   1. Classification of the realtime lights under the scene root Lighting_Dusk (never adds / removes lights):
//        sun          = Dusk_Sun (the one directional sun / moon);
//        fill lights  = names containing "Fill" or "Bounce", or ending with "_Cool":
//                       Dusk_Fill, Interior_SpurBar_Bounce, Interior_MotelRoom_Fill, Interior_MotelRoom_CoolFill,
//                       Interior_AlleyStill_Cool, Interior_GrowRoom_Fill + the L3/L4 *_FillFloor bounce fills
//                       (SpurBar, SpurBar_W, SpurBar_E, Hardware, Hardware_S, Hardware_W, Hardware_E, MotelRoom,
//                       AlleyStill, AlleyStill_E, GrowRoom) = 17;
//        practicals  = every other non-sun light (street lamps, sign pool points, interior practicals, car-wash front,
//                       grow-room lights) = 22; 42 under Lighting_Dusk in total (40 in the sec. 14 pass; +2 ceiling-wash
//                       fills since the sec. 14 addendum, fills 19 / practicals 22).
//      Each light's current intensity is recorded as its base (relative balance between lamps is preserved).
//   2. Neon renderers (8 in Ashford): every renderer under the Signage root whose shared material name starts with
//      "M_Sign_" AND has a non-black _EmissionColor (the 4 glowing faces: Sign_Spur_Board / Sign_Diner_Board /
//      Sign_CarWash_Board / Sign_GrowRoom_Board -> M_Sign_Spur 1.9 / M_Sign_Diner 1.5 / M_Sign_CarWash 1.5 /
//      M_Sign_GrowRoom 1.0; the keyword is NOT required - gate dnrig1 missed them because it gated on _EMISSION),
//      or Ashford_Sign_Neon / CityB_Sign_Neon / *_Sign_Neon (the greybox neon faces: Spur_Sign_Neon,
//      Spur_Jukebox_Glow, CarWash_SignFace, CarWash_ChangeMachine_Glow = 4), plus the fallback: any renderer whose
//      name contains "Neon" or is one of the 4 Signage board renderers and that has a non-black _EmissionColor. The
//      rig scales _EmissionColor through a MaterialPropertyBlock (shared materials are never mutated).
//   3. Scene root Lighting_Rig (outside RuntimeRoot / Lighting_Dusk / Signage) with DayNightLightingRig; curves,
//      gradients, ceilings and sunYaw are authored from the rig's own static defaults (single source of truth in
//      Scripts/Gameplay/Presentation/DayNightLightingRig.cs); followGameClock = true; timeOfDay01 = 0.30.
//      Gradients are validated before assignment: Unity's Gradient holds max 8 color keys and 8 alpha keys (the
//      12-key tables threw "Max number of color keys is 8 (given 12)" at every PlayMode scene load - gate 17, 0/8).
//      All four default gradients are 8 key / 2 alpha now; SetGradient runs DayNightLightingRig.SanitiseGradient as a
//      guard and the built key counts are logged ([DayNightRig] gradients: ...).
//   4. Scene root Lighting_Probes_Group with a LightProbeGroup: 8 probes per interior room (4 inset corners x low floor
//      + high ceiling) for the Spur bar, Hardware, motel room 8, alley still bay and the grow room = 40 probes, so
//      dynamic props pick up room light instead of black.
//   5. Check of the realtime ReflectionProbes under Lighting_Probes: box projection on, importance 1, realtime (set by
//      VisualToneBuilder.BuildReflectionProbes) - logs any mismatch, adds none.
//   5b. Emissive glow shader (Leap 2 gate follow-up, Ada Gate C Major): the 10 emissive materials whose _EMISSION
//      keyword cannot persist on URP 17 Lit (M_Sign_Spur/Diner/CarWash/GrowRoom, Ashford_Sign_Neon, CityB_Sign_Neon,
//      Kit_Glow_Warm, M_Grow_Glow, M_Scheme_Glow, M_House_Glass_Lit) are switched to the unlit HDR shader
//      Underlord/EmissiveGlow (Assets/_Project/Shaders/EmissiveGlow.shader: _BaseMap x _BaseColor x _EmissionColor +
//      fog). _BaseColor is neutralised to white so the hue comes from _EmissionColor; _EmissionColor keeps its HDR
//      value (the rig's neon MaterialPropertyBlock scaling still applies). Idempotent (already on it -> skipped).
//      CC0 normalisation pass (visual-tone.md sec. 12.3): M_House_Glass_Lit _EmissionColor peak capped at 1.20 HDR
//      (was 2.09 -> flat white lit windows), M_Sign_* above 1.60 scaled to 1.50 (M_Sign_Spur 1.9 -> 1.5) and the
//      grow-room board M_Sign_GrowRoom keeps _BaseColor #C8C4BC instead of white (the flat white patch over the
//      grow-room doorway).
//   6. L3/L4 contact-sheet follow-up material tweaks (re-applied on every run, owned by this builder):
//        Kit_Wall_Concrete.mat (the shared roof-slab underside material = the Spur bar, hardware, motel-room and
//          grow-room ceilings): _BumpScale 0.90 -> 0.25; _BaseColor lifted to at least #3A3532 when its luma is below
//          (the current #9A968C is already above the floor -> unchanged, logged);
//        Kit_Asphalt.mat + Houses/M_House_Asphalt.mat: _BaseColor lifted to luma 0.4928 (0.50, 0.49, 0.50 = the
//          VisualToneBuilder.AsphaltTint since sec. 14.8; x 1.85 on the sec. 13 tint; the road at 2.8 % effective
//          reflectance read ~1-7 luma at dusk);
//        Kit_Wood_Dark.mat (dark counter fronts / shelf panels / cabinets in the Spur bar and the hardware store):
//          _BaseColor lifted to luma 0.3525 (x 1.35: #5A3E2B -> #7A543A, hue kept) when its luma is below - the dark
//          counter fronts read < 12/255 in the hardware dolly shot; idempotent like the asphalt lift.
//   6b. CC0 normalisation pass: after the material tweaks + glow shader the 5 realtime ReflectionProbes under
//       Lighting_Probes are re-rendered (probe.RenderProbe(), guarded) -> "[DayNightRig] reflection probes re-rendered:
//       5 of 5 [...]".
//   7. Calibration: maxSunIntensity = LightingPassBuilder.SunIntensity (1.00), maxEnvironmentIntensity =
//      LightingPassBuilder.AmbientIntensity (1.55 since the sec. 14 addendum), minEnvironmentIntensity = 30.6 % of it
//      (0.4743); curves /
//      gradients unchanged (outdoor curve 1.0 at t = 0.30 -> the dusk reference). Intensity recalibration pass
//      (visual-tone.md sec. 14): was 3.10 / 3.10 / 0.95 in the CC0 pass; the runtime rig's Default* constants match
//      these numbers now, but Build() still writes them with SetFloat every run (a stale Lighting_Rig is overwritten).
//      Logs: [DayNightRig] lights: sun 1, fills 19 [incl. the 2 sec. 14 ceiling-wash fills], practicals 22 (42 under Lighting_Dusk); [DayNightRig] neon: 8 ...;
//      [DayNightRig] glow shader: Underlord/EmissiveGlow ... switched 10 ... already on it N;
//      [DayNightRig] checkpoints: t=0.00 / 0.30 / 0.55 ...; [DayNightRig] light probes: 40 ...; [DayNightRig] reflection
//      probes: 5 ...; [DayNightRig] materials: ...; [DayNightRig] built rig: sun 1, fills N, practicals M, neon K, curves
//      ..., probes 40, scene saved ...; warnings=0.
//
// Editor-only. Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Editor - the main agent runs it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Underlord.Gameplay;

namespace Underlord.EditorTools
{
    /// <summary>L3/L4: builds the normalized day/night rig on the scene root Lighting_Rig + light probe group + tone tweaks.</summary>
    public static class DayNightRigBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string CityBScenePath = "Assets/_Project/Scenes/City_B.unity";
        public const string RootName = "Lighting_Rig";
        public const string DuskRootName = "Lighting_Dusk";
        public const string SunName = "Dusk_Sun";
        public const string ProbesRootName = "Lighting_Probes";
        public const string ProbesGroupName = "Lighting_Probes_Group";
        public const string SkyBlendShaderName = "Underlord/SkyboxBlend";
        public const string SkyBlendMatPath = "Assets/_Project/Art/Materials/Sky_Heartland_Blend.mat";
        public const string SkyCubeDayPath = "Assets/_Project/Art/Textures/T_Sky_Cube_Day.png";
        public const string SkyCubeDuskPath = "Assets/_Project/Art/Textures/T_Sky_Cube_Dusk.png";
        public const string SkyCubeNightPath = "Assets/_Project/Art/Textures/T_Sky_Cube_Night.png";

        // ---- calibration reference (CC0 normalisation pass sec. 13 + intensity recalibration pass sec. 14) --------
        // The rig serializes these into DayNightLightingRig.maxSunIntensity / minEnvironmentIntensity /
        // maxEnvironmentIntensity; the curves and gradients stay the DayNightLightingRig defaults (outdoor curve = 1.0 from
        // t = 0.30 to 0.60, indoor curve = 1.0 at 0.30), so t = 0.30 reproduces the LightingPassBuilder dusk reference:
        //   Dusk_Sun 1.00 (sec. 13: 3.10, before: 4.30), ambient 1.55 (sec. 14: 1.25; sec. 13: 3.10; before: 3.40), night
        //   environment floor 0.4743 = 30.6 % of 1.55 (sec. 14: 0.3825 of 1.25; sec. 13: 0.95 of 3.10 = 0.9486). The
        //   runtime DayNightLightingRig.Default*
        //   constants are only field initialisers (now the same numbers); Build() writes these values with SetFloat
        //   every run, so a rig saved by the sec. 13 pass is recalibrated in place.
        public const float CalSunIntensity = LightingPassBuilder.SunIntensity;                     // 1.00
        public const float CalMaxEnvironmentIntensity = LightingPassBuilder.AmbientIntensity;      // 1.55
        public const float CalMinEnvironmentIntensity = CalMaxEnvironmentIntensity * LightingPassBuilder.NightEnvironmentFloorRatio; // 0.4743

        // ---- emissive HDR caps (CC0 normalisation pass: no flat white clip on the lit windows / the grow-room board) ----
        public const string WindowMaterialName = "M_House_Glass_Lit";
        public const float WindowEmissionPeak = 1.20f;      // lit windows peak < ~1.25 HDR (was 2.09 = #F2C46A x 2.2)
        public const string SignPrefix = "M_Sign_";
        public const float SignEmissionPeak = 1.50f;        // signs above 1.6 HDR are scaled to 1.5 (M_Sign_Spur 1.9 -> 1.5)
        public const float SignEmissionClampAbove = 1.60f;
        public const string GrowDoorGlowMaterialName = "M_Sign_GrowRoom";
        public const string GrowDoorBaseHex = "#C8C4BC";    // 0.784, 0.769, 0.737 (== VisualToneBuilder.GrowRoomDoorHex), kept instead of white on the glow shader

        // ---- ceiling / asphalt tone tweaks (contact-sheet follow-up) ----
        public const string CeilingMaterialPath = "Assets/_Project/Art/Materials/Kit_Wall_Concrete.mat";
        public const float CeilingBumpScale = 0.25f;
        public const string CeilingAlbedoFloorHex = "#3A3532";
        public const float AsphaltAlbedoLift = 1.85f;   // sec. 14.8: 0.27 -> 0.50 luma tint (sec. 14: 1.48 = 0.40 luma)
        public static readonly string[] AsphaltMaterialPaths =
        {
            "Assets/_Project/Art/Materials/Kit_Asphalt.mat",
            "Assets/_Project/Art/Materials/Houses/M_House_Asphalt.mat",
        };

        // ---- Leap 2 gate follow-up (Ada Gate C Major): dedicated unlit HDR glow shader for the emissive materials ----
        public const string GlowShaderName = "Underlord/EmissiveGlow";
        public const string GlowShaderPath = "Assets/_Project/Shaders/EmissiveGlow.shader";
        public static readonly string[] GlowMaterialPaths =
        {
            "Assets/_Project/Art/Materials/Signs/M_Sign_Spur.mat",
            "Assets/_Project/Art/Materials/Signs/M_Sign_Diner.mat",
            "Assets/_Project/Art/Materials/Signs/M_Sign_CarWash.mat",
            "Assets/_Project/Art/Materials/Signs/M_Sign_GrowRoom.mat",
            "Assets/_Project/Art/Materials/Ashford_Sign_Neon.mat",
            "Assets/_Project/Art/Materials/CityB_Sign_Neon.mat",
            "Assets/_Project/Art/Materials/Kit_Glow_Warm.mat",
            "Assets/_Project/Art/Materials/Growroom/M_Grow_Glow.mat",
            "Assets/_Project/Art/Materials/Schemes/M_Scheme_Glow.mat",
            "Assets/_Project/Art/Materials/Houses/M_House_Glass_Lit.mat",
        };

        // ---- light probe rooms (interior clear spans from AshfordGreyboxBuilder / GrowRoomBuilder) ----
        private struct ProbeRoom
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ, FloorY, CeilY, Inset, LowY, HighY;
            public ProbeRoom(string name, float minX, float maxX, float minZ, float maxZ, float floorY, float ceilY, float inset, float lowAboveFloor, float belowCeiling)
            {
                Name = name; MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; FloorY = floorY; CeilY = ceilY; Inset = inset;
                LowY = floorY + lowAboveFloor; HighY = ceilY - belowCeiling;
            }
        }

        private static readonly ProbeRoom[] ProbeRooms =
        {
            // Spur bar room x 6.2..29.8, z 11.1..21.75, floor 0.10, ceiling 4.30
            new ProbeRoom("SpurBar",    6.20f, 29.80f, 11.10f, 21.75f, 0.10f, 4.30f, 0.60f, 0.40f, 0.40f),
            // hardware interior x 34.25..57.75, z 4.25..21.75, floor 0.10, ceiling 5.10
            new ProbeRoom("Hardware",  34.25f, 57.75f,  4.25f, 21.75f, 0.10f, 5.10f, 0.60f, 0.40f, 0.40f),
            // motel room 8 x 39.1..43.8, z 50.2..55.8, floor 0.10, ceiling 3.30
            new ProbeRoom("MotelRoom", 39.10f, 43.80f, 50.20f, 55.80f, 0.10f, 3.30f, 0.45f, 0.40f, 0.40f),
            // alley still bay x 30.3..33.9, z 9.0..16.0, floor 0.10, top 3.20
            new ProbeRoom("AlleyStill", 30.30f, 33.90f, 9.00f, 16.00f, 0.10f, 3.20f, 0.40f, 0.35f, 0.40f),
            // grow room x 44.7..47.9, z 53.0..57.6, floor 0.02, ceiling 2.82
            new ProbeRoom("GrowRoom",  44.70f, 47.90f, 53.00f, 57.60f, 0.02f, 2.82f, 0.35f, 0.40f, 0.40f),
        };

        private static readonly float[] CheckPoints = { 0.00f, DayNightLightingRig.ReferenceTime, 0.55f };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Build Day Night Rig", false, 70)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[DayNightRig] Exit Play Mode before building the day/night rig.");
                return;
            }
            int warnings = 0;
            try
            {
                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[DayNightRig] could not open " + ScenePath); return; }
                AssetDatabase.Refresh();

                // ---- 1. classify the Lighting_Dusk lights ----
                Transform dusk = null;
                foreach (GameObject rootGo in scene.GetRootGameObjects()) if (rootGo.name == DuskRootName) dusk = rootGo.transform;
                if (dusk == null) { Debug.LogError("[DayNightRig] scene root " + DuskRootName + " not found - run LightingPassBuilder.Apply first; nothing built."); return; }
                Light sun = null;
                Transform sunT = dusk.Find(SunName);
                if (sunT != null) sun = sunT.GetComponent<Light>();
                if (sun == null) { warnings++; Debug.LogWarning("[DayNightRig] " + SunName + " light not found under Lighting_Dusk - sunLight left empty"); }

                List<Light> fills = new List<Light>();
                List<float> fillBase = new List<float>();
                List<Light> practicals = new List<Light>();
                List<float> pracBase = new List<float>();
                foreach (Light l in dusk.GetComponentsInChildren<Light>(true))
                {
                    if (l == null || l == sun) continue;
                    string n = l.gameObject.name;
                    bool isFill = n.IndexOf("Fill", StringComparison.Ordinal) >= 0 || n.IndexOf("Bounce", StringComparison.Ordinal) >= 0 || n.EndsWith("_Cool", StringComparison.Ordinal);
                    if (isFill) { fills.Add(l); fillBase.Add(l.intensity); }
                    else { practicals.Add(l); pracBase.Add(l.intensity); }
                }
                int duskLights = dusk.GetComponentsInChildren<Light>(true).Length;
                Debug.Log("[DayNightRig] lights: sun " + (sun != null ? 1 : 0) + ", fills " + fills.Count + " [" + Names(fills) + "], practicals " + practicals.Count + " (" + duskLights + " under " + DuskRootName + "); rule: fill = name contains 'Fill' or 'Bounce' or ends with '_Cool', practical = every other non-sun light; base intensities recorded");

                // ---- 2. neon renderers ----
                List<Renderer> neons = new List<Renderer>();
                List<string> neonNames = new List<string>();
                int neonSignage = 0, neonGreybox = 0;
                GameObject signageRoot = null;
                foreach (GameObject rootGo in scene.GetRootGameObjects()) if (rootGo.name == "Signage") signageRoot = rootGo;
                foreach (GameObject rootGo in scene.GetRootGameObjects())
                {
                    Renderer[] rs = rootGo.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < rs.Length; i++)
                    {
                        Renderer r = rs[i];
                        if (r == null) continue;
                        bool inSignage = signageRoot != null && r.transform.IsChildOf(signageRoot.transform);
                        bool nameFallback = NameNeonFallback(r.gameObject.name, inSignage);
                        bool pick = false;
                        Material[] mats = r.sharedMaterials;
                        if (mats != null)
                        {
                            for (int m = 0; m < mats.Length; m++)
                            {
                                Material mat = mats[m];
                                if (mat == null) continue;
                                if (IsNeonMaterial(mat)) { pick = true; break; }
                                if (nameFallback && HasEmission(mat)) { pick = true; break; }
                            }
                        }
                        if (!pick) continue;
                        neons.Add(r);
                        if (inSignage) neonSignage++; else neonGreybox++;
                        neonNames.Add(r.gameObject.name + ":" + (mats != null && mats.Length > 0 && mats[0] != null ? mats[0].name : "?"));
                    }
                }
                Debug.Log("[DayNightRig] neon: " + neons.Count + " renderers (Signage emissive M_Sign_* faces " + neonSignage + " + greybox Ashford_Sign_Neon / *Neon* " + neonGreybox + ") [" + string.Join(", ", neonNames.ToArray()) + "] - emission scaled through a MaterialPropertyBlock, shared materials untouched");

                // ---- 3. scene root Lighting_Rig with the DayNightLightingRig ----
                foreach (GameObject rootGo in scene.GetRootGameObjects())
                {
                    if (rootGo.name == RootName) UnityEngine.Object.DestroyImmediate(rootGo);
                }
                GameObject rigGo = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(rigGo, scene);
                rigGo.transform.position = Vector3.zero;
                rigGo.transform.rotation = Quaternion.identity;
                rigGo.transform.localScale = Vector3.one;
                DayNightLightingRig rig = rigGo.AddComponent<DayNightLightingRig>();

                List<string> missing = new List<string>();
                SerializedObject so = new SerializedObject(rig);
                SetObj(so, "sunLight", sun, missing);
                SetCurve(so, "sunElevationCurve", DayNightLightingRig.DefaultSunElevationCurve(), missing);
                SetCurve(so, "outdoorLightCurve", DayNightLightingRig.DefaultOutdoorLightCurve(), missing);
                SetCurve(so, "indoorPracticalCurve", DayNightLightingRig.DefaultIndoorPracticalCurve(), missing);
                SetGradient(so, "sunTint", DayNightLightingRig.DefaultSunTint(), missing);
                SetGradient(so, "skyTint", DayNightLightingRig.DefaultSkyTint(), missing);
                SetGradient(so, "equatorTint", DayNightLightingRig.DefaultEquatorTint(), missing);
                SetGradient(so, "groundTint", DayNightLightingRig.DefaultGroundTint(), missing);
                Debug.Log("[DayNightRig] gradients: " + GradientKeyNote() + " - 8 color / 2 alpha keys each (Unity Gradient max 8 color / 8 alpha keys); t=0.00 / 0.30 / 0.55 colours unchanged");
                SetFloat(so, "sunYaw", DayNightLightingRig.DefaultSunYaw, missing);
                SetFloat(so, "maxSunIntensity", CalSunIntensity, missing);
                SetFloat(so, "minEnvironmentIntensity", CalMinEnvironmentIntensity, missing);
                SetFloat(so, "maxEnvironmentIntensity", CalMaxEnvironmentIntensity, missing);
                SetFloat(so, "minInteriorFill", DayNightLightingRig.DefaultMinInteriorFill, missing);
                SetFloat(so, "maxInteriorFill", DayNightLightingRig.DefaultMaxInteriorFill, missing);
                SetFloat(so, "minPractical", DayNightLightingRig.DefaultMinPractical, missing);
                SetFloat(so, "maxPractical", DayNightLightingRig.DefaultMaxPractical, missing);
                SetFloat(so, "neonMinBoost", DayNightLightingRig.DefaultNeonMinBoost, missing);
                SetFloat(so, "neonMaxBoost", DayNightLightingRig.DefaultNeonMaxBoost, missing);
                SetFloat(so, "shadowThreshold", DayNightLightingRig.DefaultShadowThreshold, missing);
                SetObjectArray(so, "interiorFillLights", fills.ToArray(), missing);
                SetFloatArray(so, "interiorFillBase", fillBase.ToArray(), missing);
                SetObjectArray(so, "practicalLamps", practicals.ToArray(), missing);
                SetFloatArray(so, "practicalBase", pracBase.ToArray(), missing);
                SetObjectArray(so, "neonRenderers", neons.ToArray(), missing);
                SetBool(so, "followGameClock", true, missing);
                SetFloat(so, "timeOfDay01", DayNightLightingRig.DefaultTimeOfDay01, missing);

                // ---- 3b. Wave 3: Sky_Heartland_Blend (Underlord/SkyboxBlend + 3x 2K Cubemaps) ----
                Material skyBlendMat;
                Cubemap cubeDay, cubeDusk, cubeNight;
                string skyNote = EnsureSkyboxBlendAssets(out skyBlendMat, out cubeDay, out cubeDusk, out cubeNight, ref warnings);
                if (skyBlendMat != null && cubeDay != null && cubeDusk != null && cubeNight != null)
                {
                    SetObj(so, "skyBlendMaterial", skyBlendMat, missing);
                    SetObj(so, "skyDayTexture", cubeDay, missing);
                    SetObj(so, "skyDuskTexture", cubeDusk, missing);
                    SetObj(so, "skyNightTexture", cubeNight, missing);
                    RenderSettings.skybox = skyBlendMat;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rig);
                Debug.Log("[DayNightRig] skybox blend: " + skyNote);
                if (missing.Count > 0) { warnings += missing.Count; Debug.LogWarning("[DayNightRig] rig serialized properties not found: " + string.Join(", ", missing.ToArray())); }
                Debug.Log("[DayNightRig] checkpoints: " + CheckpointText());

                // ---- 4. LightProbeGroup ----
                string probeNote = BuildProbeGroup(scene, ref warnings);
                Debug.Log("[DayNightRig] light probes: " + probeNote);

                // ---- 5. reflection probe check (no duplicates) ----
                string reflNote = CheckReflectionProbes(scene, ref warnings);
                Debug.Log("[DayNightRig] reflection probes: " + reflNote);

                // ---- 6. ceiling / asphalt material tweaks ----
                string matNote = TweakMaterials(ref warnings);
                Debug.Log("[DayNightRig] materials: " + matNote);
                string glowNote = ApplyEmissiveGlow(ref warnings);
                Debug.Log("[DayNightRig] glow shader: " + glowNote);

                // ---- 6b. DISABLED (2026-12-28 probe19): probe.RenderProbe() in batch edit mode wrote a saturated
                //          half-float cubemap (ReflectionProbe-0.exr mean 14486, p99 65504 = white) which washed every
                //          BlendProbes surface to white in the probe renders. Reflection probes are baked by
                //          BakeBuilder.BakeLighting (or rendered realtime in play mode); never RenderProbe here. ----
                string reflRenderNote = "skipped (edit-mode RenderProbe wrote a white cubemap; refresh via BakeBuilder.BakeLighting)";
                Debug.Log("[DayNightRig] reflection probes re-rendered: " + reflRenderNote);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[DayNightRig] built rig: sun " + (sun != null ? 1 : 0) + ", fills " + fills.Count + ", practicals " + practicals.Count + ", neon " + neons.Count
                    + ", curves sunElevation / outdoorLight / indoorPractical + 4 gradients (8 color / 2 alpha keys each), probes " + ProbeRooms.Length * 8 + " under " + ProbesGroupName + ", scene saved " + saved + "; warnings=" + warnings);
            }
            catch (Exception ex)
            {
                Debug.LogError("[DayNightRig] failed: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        // =====================================================================================================
        //  WAVE 3: SKYBOX BLEND CUBEMAPS + CITY_B DAY/NIGHT SKYBOX WIRING
        // =====================================================================================================
        private static string EnsureSkyboxBlendAssets(out Material blendMat, out Cubemap dayCube, out Cubemap duskCube, out Cubemap nightCube, ref int warnings)
        {
            dayCube = ImportSkyCubemap(SkyCubeDayPath);
            duskCube = ImportSkyCubemap(SkyCubeDuskPath);
            nightCube = ImportSkyCubemap(SkyCubeNightPath);
            blendMat = null;

            Shader sh = Shader.Find(SkyBlendShaderName);
            if (sh == null)
            {
                warnings++;
                return "shader '" + SkyBlendShaderName + "' not found - skipped";
            }
            if (dayCube == null || duskCube == null || nightCube == null)
            {
                warnings++;
                return "cubemaps missing (day=" + (dayCube != null) + ", dusk=" + (duskCube != null) + ", night=" + (nightCube != null) + ")";
            }

            blendMat = AssetDatabase.LoadAssetAtPath<Material>(SkyBlendMatPath);
            if (blendMat == null)
            {
                blendMat = new Material(sh);
                blendMat.name = "Sky_Heartland_Blend";
                AssetDatabase.CreateAsset(blendMat, SkyBlendMatPath);
            }
            else if (blendMat.shader != sh)
            {
                blendMat.shader = sh;
            }
            blendMat.SetTexture("_DayTex", dayCube);
            blendMat.SetTexture("_DuskTex", duskCube);
            blendMat.SetTexture("_NightTex", nightCube);
            blendMat.SetFloat("_BlendDusk", 1f);
            blendMat.SetFloat("_BlendNight", 0f);
            blendMat.SetFloat("_Exposure", 1.0f);
            blendMat.SetColor("_Tint", Color.white);
            EditorUtility.SetDirty(blendMat);
            return "Sky_Heartland_Blend.mat wired (Day/Dusk/Night 2K Cubemaps -> Underlord/SkyboxBlend)";
        }

        private static Cubemap ImportSkyCubemap(string assetPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return null;
            bool dirty = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
            if (ti.textureShape != TextureImporterShape.TextureCube) { ti.textureShape = TextureImporterShape.TextureCube; dirty = true; }
            if (ti.generateCubemap != TextureImporterGenerateCubemap.AutoCubemap) { ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap; dirty = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
            if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (dirty) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(assetPath);
        }

        [MenuItem("Underlord/Wire City B Skybox Blend", false, 71)]
        public static void WireCityB()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int warnings = 0;
            Material skyBlendMat;
            Cubemap cubeDay, cubeDusk, cubeNight;
            string skyNote = EnsureSkyboxBlendAssets(out skyBlendMat, out cubeDay, out cubeDusk, out cubeNight, ref warnings);
            if (skyBlendMat == null || cubeDay == null || cubeDusk == null || cubeNight == null)
            {
                Debug.LogWarning("[DayNightRig] City_B skybox blend skipped: " + skyNote);
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(CityBScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[DayNightRig] could not open " + CityBScenePath); return; }

            Transform lightingRoot = null;
            DayNightLightingRig existingRig = null;
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "CityB_Lighting") lightingRoot = r.transform;
                if (r.name == RootName) existingRig = r.GetComponent<DayNightLightingRig>();
            }
            if (existingRig == null)
            {
                GameObject rigGo = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(rigGo, scene);
                existingRig = rigGo.AddComponent<DayNightLightingRig>();
            }

            Light sun = null;
            List<Light> practicals = new List<Light>();
            List<float> pracBase = new List<float>();
            if (lightingRoot != null)
            {
                foreach (Light l in lightingRoot.GetComponentsInChildren<Light>(true))
                {
                    if (l == null) continue;
                    if (l.type == LightType.Directional && sun == null) sun = l;
                    else { practicals.Add(l); pracBase.Add(l.intensity); }
                }
            }

            List<string> missing = new List<string>();
            SerializedObject so = new SerializedObject(existingRig);
            if (sun != null) SetObj(so, "sunLight", sun, missing);
            SetCurve(so, "sunElevationCurve", DayNightLightingRig.DefaultSunElevationCurve(), missing);
            SetCurve(so, "outdoorLightCurve", DayNightLightingRig.DefaultOutdoorLightCurve(), missing);
            SetCurve(so, "indoorPracticalCurve", DayNightLightingRig.DefaultIndoorPracticalCurve(), missing);
            SetGradient(so, "sunTint", DayNightLightingRig.DefaultSunTint(), missing);
            SetGradient(so, "skyTint", DayNightLightingRig.DefaultSkyTint(), missing);
            SetGradient(so, "equatorTint", DayNightLightingRig.DefaultEquatorTint(), missing);
            SetGradient(so, "groundTint", DayNightLightingRig.DefaultGroundTint(), missing);
            SetFloat(so, "sunYaw", DayNightLightingRig.DefaultSunYaw, missing);
            SetFloat(so, "maxSunIntensity", sun != null ? Mathf.Max(0.45f, sun.intensity) : 0.45f, missing);
            SetFloat(so, "minEnvironmentIntensity", 0.45f, missing);
            SetFloat(so, "maxEnvironmentIntensity", 1.25f, missing);
            SetObjectArray(so, "practicalLamps", practicals.ToArray(), missing);
            SetFloatArray(so, "practicalBase", pracBase.ToArray(), missing);
            SetBool(so, "followGameClock", true, missing);
            SetFloat(so, "timeOfDay01", DayNightLightingRig.DefaultTimeOfDay01, missing);
            SetObj(so, "skyBlendMaterial", skyBlendMat, missing);
            SetObj(so, "skyDayTexture", cubeDay, missing);
            SetObj(so, "skyDuskTexture", cubeDusk, missing);
            SetObj(so, "skyNightTexture", cubeNight, missing);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existingRig);

            RenderSettings.skybox = skyBlendMat;
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, CityBScenePath);
            Debug.Log("[DayNightRig] City_B wired: " + skyNote + ", sun=" + (sun != null ? 1 : 0) + ", practicals=" + practicals.Count + ", saved=" + saved + ", warnings=" + warnings);
        }

        // =====================================================================================================
        //  HELPERS: classification, serialized binding, checkpoints, probes, materials
        // =====================================================================================================
        private static string Names(List<Light> lights)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lights.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(lights[i] != null ? lights[i].gameObject.name : "(null)");
            }
            return sb.ToString();
        }

        private static bool HasEmission(Material mat)
        {
            if (mat == null || !mat.HasProperty("_EmissionColor")) return false;
            Color e = mat.GetColor("_EmissionColor");
            return Mathf.Max(Mathf.Abs(e.r), Mathf.Max(Mathf.Abs(e.g), Mathf.Abs(e.b))) > 0.001f;
        }

        /// <summary>Neon material rule (gate dnrig1: the first version also required the _EMISSION keyword on the
        /// Signage faces and found only 4 of 8): an M_Sign_* material with a non-black _EmissionColor (the 4 glowing
        /// Signage faces: M_Sign_Spur 1.9, M_Sign_Diner 1.5, M_Sign_CarWash 1.5, M_Sign_GrowRoom 1.0; the other
        /// M_Sign_* materials - Hardware, MotelOffice, Billboard_*, Lane_* - keep a black _EmissionColor and never
        /// match) or Ashford_Sign_Neon / CityB_Sign_Neon / *_Sign_Neon (greybox neon faces) with a non-black
        /// _EmissionColor. The _EMISSION keyword is not required: the colour is what the rig scales, and the keyword
        /// has been observed missing on the four M_Sign_* materials on disk even after a keyword audit.</summary>
        private static bool IsNeonMaterial(Material mat)
        {
            if (mat == null || !HasEmission(mat)) return false;
            string n = mat.name;
            if (n.StartsWith("M_Sign_", StringComparison.Ordinal)) return true;
            return n == "Ashford_Sign_Neon" || n == "CityB_Sign_Neon" || n.EndsWith("_Sign_Neon", StringComparison.Ordinal);
        }

        /// <summary>Name fallback for the neon pick: any renderer whose name contains "Neon", plus the four Signage
        /// board renderers under the Signage root (Sign_Spur_Board, Sign_Diner_Board, Sign_CarWash_Board,
        /// Sign_GrowRoom_Board) - picked only when one of their materials has a non-black _EmissionColor.</summary>
        private static bool NameNeonFallback(string objectName, bool inSignage)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            if (objectName.IndexOf("Neon", StringComparison.Ordinal) >= 0) return true;
            if (!inSignage) return false;
            return objectName == "Sign_Spur_Board" || objectName == "Sign_Diner_Board" || objectName == "Sign_CarWash_Board" || objectName == "Sign_GrowRoom_Board";
        }

        /// <summary>Key-count self-check of the four default gradients (color / alpha), logged by Build().</summary>
        private static string GradientKeyNote()
        {
            return GradientNote("sunTint", DayNightLightingRig.DefaultSunTint())
                 + ", " + GradientNote("skyTint", DayNightLightingRig.DefaultSkyTint())
                 + ", " + GradientNote("equatorTint", DayNightLightingRig.DefaultEquatorTint())
                 + ", " + GradientNote("groundTint", DayNightLightingRig.DefaultGroundTint());
        }

        private static string GradientNote(string name, Gradient g)
        {
            int c = g != null ? g.colorKeyCount : 0, a = g != null ? g.alphaKeyCount : 0;
            bool ok = c > 0 && c <= DayNightLightingRig.MaxGradientKeys && a > 0 && a <= DayNightLightingRig.MaxGradientKeys;
            return name + " " + c + "/" + a + (ok ? "" : " (INVALID - over the 8-key limit!)");
        }

        private static void SetObj(SerializedObject so, string name, UnityEngine.Object value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.objectReferenceValue = value;
        }

        private static void SetCurve(SerializedObject so, string name, AnimationCurve value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.animationCurveValue = value;
        }

        private static void SetGradient(SerializedObject so, string name, Gradient value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            // Unity Gradient limit: max 8 color keys / 8 alpha keys. SanitiseGradient returns the same instance when it
            // is already valid and a downsampled copy otherwise, so an over-long table can never reach SetKeys.
            Gradient safe = DayNightLightingRig.SanitiseGradient(value);
            if (!ReferenceEquals(safe, value))
                Debug.LogWarning("[DayNightRig] gradient " + name + " exceeded " + DayNightLightingRig.MaxGradientKeys + " keys (color " + (value != null ? value.colorKeyCount : 0) + ", alpha " + (value != null ? value.alphaKeyCount : 0) + ") - downsampled to " + (safe != null ? safe.colorKeyCount + "/" + safe.alphaKeyCount : "null"));
            p.gradientValue = safe;
        }

        private static void SetFloat(SerializedObject so, string name, float value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.floatValue = value;
        }

        private static void SetBool(SerializedObject so, string name, bool value, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.boolValue = value;
        }

        private static void SetObjectArray(SerializedObject so, string name, UnityEngine.Object[] values, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetFloatArray(SerializedObject so, string name, float[] values, List<string> missing)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { missing.Add(name); return; }
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).floatValue = values[i];
        }

        /// <summary>Evaluates the rig's own default curves / gradients at the three calibration checkpoints (computed, not
        /// hand-typed) - a self-check of the authored tables.</summary>
        private static string CheckpointText()
        {
            AnimationCurve elev = DayNightLightingRig.DefaultSunElevationCurve();
            AnimationCurve outdoor = DayNightLightingRig.DefaultOutdoorLightCurve();
            AnimationCurve indoor = DayNightLightingRig.DefaultIndoorPracticalCurve();
            Gradient sun = DayNightLightingRig.DefaultSunTint();
            Gradient sky = DayNightLightingRig.DefaultSkyTint();
            Gradient eq = DayNightLightingRig.DefaultEquatorTint();
            Gradient gnd = DayNightLightingRig.DefaultGroundTint();
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < CheckPoints.Length; i++)
            {
                float t = CheckPoints[i];
                float o = Mathf.Clamp01(outdoor.Evaluate(t));
                float c = Mathf.Clamp01(indoor.Evaluate(t));
                float sunI = o * CalSunIntensity;
                float env = Mathf.Lerp(CalMinEnvironmentIntensity, CalMaxEnvironmentIntensity, o);
                float prac = Mathf.Lerp(DayNightLightingRig.DefaultMinPractical, DayNightLightingRig.DefaultMaxPractical, c);
                float fill = Mathf.Lerp(DayNightLightingRig.DefaultMinInteriorFill, DayNightLightingRig.DefaultMaxInteriorFill, c);
                float neon = Mathf.Lerp(DayNightLightingRig.DefaultNeonMinBoost, DayNightLightingRig.DefaultNeonMaxBoost, c);
                if (i > 0) sb.Append(" | ");
                sb.Append("t=").Append(t.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(" sun ").Append(sunI.ToString("0.00", CultureInfo.InvariantCulture)).Append(" @ ").Append(elev.Evaluate(t).ToString("0.#", CultureInfo.InvariantCulture)).Append(" deg ").Append(ToHex(sun.Evaluate(t)))
                  .Append(", env x").Append(env.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ").Append(ToHex(sky.Evaluate(t))).Append("/").Append(ToHex(eq.Evaluate(t))).Append("/").Append(ToHex(gnd.Evaluate(t)))
                  .Append(", practicals x").Append(prac.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", fills x").Append(fill.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", neon x").Append(neon.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(", shadows ").Append(o > DayNightLightingRig.DefaultShadowThreshold ? "Soft" : "None");
            }
            return sb.ToString();
        }

        // ---- light probe group: 8 probes per interior room (4 inset corners x low floor + high ceiling) ----
        private static string BuildProbeGroup(Scene scene, ref int warnings)
        {
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == ProbesGroupName) UnityEngine.Object.DestroyImmediate(rootGo);
            }
            GameObject go = new GameObject(ProbesGroupName);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            LightProbeGroup group = go.AddComponent<LightProbeGroup>();
            List<Vector3> pts = new List<Vector3>();
            StringBuilder rooms = new StringBuilder();
            for (int r = 0; r < ProbeRooms.Length; r++)
            {
                ProbeRoom room = ProbeRooms[r];
                float x0 = room.MinX + room.Inset, x1 = room.MaxX - room.Inset, z0 = room.MinZ + room.Inset, z1 = room.MaxZ - room.Inset;
                if (x1 <= x0 || z1 <= z0) { warnings++; Debug.LogWarning("[DayNightRig] probe room " + room.Name + " has no clear span - skipped"); continue; }
                float[] ys = { room.LowY, room.HighY };
                for (int yi = 0; yi < ys.Length; yi++)
                {
                    pts.Add(new Vector3(x0, ys[yi], z0));
                    pts.Add(new Vector3(x1, ys[yi], z0));
                    pts.Add(new Vector3(x0, ys[yi], z1));
                    pts.Add(new Vector3(x1, ys[yi], z1));
                }
                if (rooms.Length > 0) rooms.Append(", ");
                rooms.Append(room.Name).Append(" x ").Append(x0.ToString("0.00", CultureInfo.InvariantCulture)).Append("..").Append(x1.ToString("0.00", CultureInfo.InvariantCulture))
                     .Append(" z ").Append(z0.ToString("0.00", CultureInfo.InvariantCulture)).Append("..").Append(z1.ToString("0.00", CultureInfo.InvariantCulture))
                     .Append(" y ").Append(room.LowY.ToString("0.00", CultureInfo.InvariantCulture)).Append("/").Append(room.HighY.ToString("0.00", CultureInfo.InvariantCulture));
            }
            group.probePositions = pts.ToArray();
            EditorUtility.SetDirty(group);
            return pts.Count + " probes under " + ProbesGroupName + " (8 per room: 4 inset corners x low floor + high ceiling): " + rooms.ToString()
                + "; baked by the next BakeBuilder.BakeLighting (light probe data is never touched at runtime)";
        }

        // ---- reflection probe check (read-only: box projection, importance, realtime; never adds duplicates) ----
        private static string CheckReflectionProbes(Scene scene, ref int warnings)
        {
            GameObject root = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects()) if (rootGo.name == ProbesRootName) root = rootGo;
            if (root == null)
            {
                warnings++;
                Debug.LogWarning("[DayNightRig] " + ProbesRootName + " root missing - run VisualToneBuilder.Apply first (reflection probes are not created here)");
                return ProbesRootName + " root missing (not created here)";
            }
            ReflectionProbe[] probes = root.GetComponentsInChildren<ReflectionProbe>(true);
            int box = 0, imp = 0, rt = 0;
            List<string> issues = new List<string>();
            for (int i = 0; i < probes.Length; i++)
            {
                ReflectionProbe p = probes[i];
                if (p == null) continue;
                if (p.boxProjection) box++; else issues.Add(p.name + ": boxProjection off");
                if (p.importance == 1) imp++; else issues.Add(p.name + ": importance " + p.importance);
                if (p.mode == ReflectionProbeMode.Realtime) rt++; else issues.Add(p.name + ": mode " + p.mode);
            }
            if (issues.Count > 0) { warnings += issues.Count; Debug.LogWarning("[DayNightRig] reflection probe issues: " + string.Join("; ", issues.ToArray())); }
            return probes.Length + " under " + ProbesRootName + ": box projection " + box + "/" + probes.Length + ", importance 1 " + imp + "/" + probes.Length + ", realtime " + rt + "/" + probes.Length
                + (issues.Count > 0 ? " - FIX: " + string.Join("; ", issues.ToArray()) : " - all confirmed, no duplicates added");
        }

        // ---- CC0 normalisation pass: re-render the 5 realtime reflection probes under Lighting_Probes after the material
        // changes (ReflectionProbe.RenderProbe in edit mode refreshes the baked cubemap; guarded - one warning if a probe
        // cannot render, the rest still runs). Log: "[DayNightRig] reflection probes re-rendered: N of M [names]". ----
        private static string RenderReflectionProbes(Scene scene, ref int warnings)
        {
            GameObject root = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects()) if (rootGo.name == ProbesRootName) root = rootGo;
            if (root == null) { warnings++; return "0 of 0 (" + ProbesRootName + " root missing)"; }
            ReflectionProbe[] probes = root.GetComponentsInChildren<ReflectionProbe>(true);
            int done = 0;
            List<string> names = new List<string>(), failed = new List<string>();
            for (int i = 0; i < probes.Length; i++)
            {
                ReflectionProbe p = probes[i];
                if (p == null) continue;
                try { p.RenderProbe(); done++; names.Add(p.name); }
                catch (Exception ex) { failed.Add(p.name + ": " + ex.GetType().Name); }
            }
            if (failed.Count > 0) { warnings += failed.Count; Debug.LogWarning("[DayNightRig] reflection probe RenderProbe failed: " + string.Join("; ", failed.ToArray())); }
            return done + " of " + probes.Length + " [" + string.Join(", ", names.ToArray()) + "]" + (failed.Count > 0 ? " - FAILED: " + string.Join("; ", failed.ToArray()) : "");
        }

        // ---- Leap 2 gate follow-up: switch the 10 emissive materials to Underlord/EmissiveGlow (unlit HDR glow) ----
        // URP 17 Lit strips _EMISSION on import, so the keyword-gated emission is inert (Ada Gate C Major); the unlit shader
        // needs no keyword: output = _BaseMap x _BaseColor x _EmissionColor (+ fog). Materials whose _EmissionColor is black
        // or missing are skipped (never switched to a black glow); a material already on the shader is left alone.
        private static string ApplyEmissiveGlow(ref int warnings)
        {
            Shader glow = Shader.Find(GlowShaderName);
            if (glow == null) glow = AssetDatabase.LoadAssetAtPath<Shader>(GlowShaderPath);
            if (glow == null)
            {
                warnings++;
                return "'" + GlowShaderName + "' not found (" + GlowShaderPath + ") - emissive materials stay on their current shader (URP 17 Lit emission is inert)";
            }
            int switched = 0, already = 0, skipped = 0;
            List<string> names = new List<string>(), skippedNames = new List<string>(), emissionNotes = new List<string>();
            for (int i = 0; i < GlowMaterialPaths.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(GlowMaterialPaths[i]);
                if (m == null) { warnings++; skipped++; skippedNames.Add(System.IO.Path.GetFileNameWithoutExtension(GlowMaterialPaths[i]) + ": missing"); continue; }
                Color e = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                if (Mathf.Max(Mathf.Abs(e.r), Mathf.Max(Mathf.Abs(e.g), Mathf.Abs(e.b))) <= 0.001f) { skipped++; skippedNames.Add(m.name + ": _EmissionColor black"); continue; }
                bool dirty = false;
                bool wasOn = m.shader == glow;
                if (wasOn) already++;
                else
                {
                    m.shader = glow;
                    switched++;
                    names.Add(m.name);
                }
                // the glow is _BaseMap x _BaseColor x _EmissionColor: neutralise the old URP Lit albedo tint so the hue is
                // the HDR _EmissionColor alone (M_Sign_* already carry _BaseColor white + the sign painting in _BaseMap).
                // Exception (CC0 normalisation pass): the grow-room board over the doorway (M_Sign_GrowRoom) keeps the
                // tamed albedo #C8C4BC instead of white - that is what pulls the flat white patch down on the door.
                if (m.HasProperty("_BaseColor"))
                {
                    Color want = m.name == GrowDoorGlowMaterialName ? Hex(GrowDoorBaseHex) : Color.white;
                    Color cur = m.GetColor("_BaseColor");
                    if (Mathf.Abs(cur.r - want.r) + Mathf.Abs(cur.g - want.g) + Mathf.Abs(cur.b - want.b) > 0.0005f)
                    {
                        m.SetColor("_BaseColor", new Color(want.r, want.g, want.b, cur.a));
                        dirty = true;
                    }
                }
                // CC0 normalisation pass: HDR caps. M_House_Glass_Lit peaks at 1.20 (was 2.09: #F2C46A x 2.2 -> flat white
                // windows), M_Sign_* above 1.60 are scaled down to 1.50 (M_Sign_Spur 1.9 -> 1.5). Idempotent: already at
                // or below the cap -> untouched.
                if (m.HasProperty("_EmissionColor"))
                {
                    Color ec = m.GetColor("_EmissionColor");
                    float peak = Mathf.Max(Mathf.Abs(ec.r), Mathf.Max(Mathf.Abs(ec.g), Mathf.Abs(ec.b)));
                    float cap = 0f;
                    if (m.name == WindowMaterialName) cap = WindowEmissionPeak;
                    else if (m.name.StartsWith(SignPrefix, StringComparison.Ordinal) && peak > SignEmissionClampAbove + 0.0005f) cap = SignEmissionPeak;
                    if (cap > 0f && peak > cap + 0.0005f)
                    {
                        float s = cap / peak;
                        Color nc = new Color(ec.r * s, ec.g * s, ec.b * s, ec.a);
                        m.SetColor("_EmissionColor", nc);
                        dirty = true;
                        emissionNotes.Add(m.name + " " + peak.ToString("F2", CultureInfo.InvariantCulture) + " -> " + cap.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
                if (dirty) EditorUtility.SetDirty(m);
            }
            return GlowShaderName + " (" + GlowShaderPath + "): switched " + switched + " of " + GlowMaterialPaths.Length + " [" + string.Join(", ", names.ToArray()) + "]"
                + ", already on it " + already + ", skipped " + skipped + (skipped > 0 ? " [" + string.Join(", ", skippedNames.ToArray()) + "]" : "")
                + "; emission caps: " + WindowMaterialName + " peak " + WindowEmissionPeak.ToString("F2", CultureInfo.InvariantCulture) + ", M_Sign_* > " + SignEmissionClampAbove.ToString("F2", CultureInfo.InvariantCulture) + " -> " + SignEmissionPeak.ToString("F2", CultureInfo.InvariantCulture)
                + " [" + string.Join(", ", emissionNotes.ToArray()) + "]; " + GrowDoorGlowMaterialName + " _BaseColor " + GrowDoorBaseHex
                + "; DayNightLightingRig still scales the 8 Ashford neon renderers through a MaterialPropertyBlock";
        }

        // ---- L3/L4 contact-sheet follow-up: ceiling (bump 0.25, albedo floor #3A3532) + asphalt albedo lift ----
        // Kit_Wall_Concrete is the shared material of the roof-slab boxes (Spur_Roof, Hardware_Roof, Motel_Roof,
        // Grow_Ceiling), i.e. the interior ceilings of the Spur bar, hardware, motel room and grow room (the greybox
        // boxes have one material on all six faces, so the ceiling shares the material with the concrete walls).
        private static string TweakMaterials(ref int warnings)
        {
            StringBuilder sb = new StringBuilder();
            Material ceil = AssetDatabase.LoadAssetAtPath<Material>(CeilingMaterialPath);
            if (ceil == null)
            {
                warnings++;
                sb.Append(CeilingMaterialPath).Append(" missing");
            }
            else
            {
                float oldBump = ceil.HasProperty("_BumpScale") ? ceil.GetFloat("_BumpScale") : -1f;
                if (ceil.HasProperty("_BumpScale")) ceil.SetFloat("_BumpScale", CeilingBumpScale);
                string albedoNote = "no _BaseColor";
                if (ceil.HasProperty("_BaseColor"))
                {
                    Color c = ceil.GetColor("_BaseColor");
                    float luma = Luma(c), floorLuma = Luma(Hex(CeilingAlbedoFloorHex));
                    if (luma < floorLuma - 0.0005f)
                    {
                        float s = floorLuma / Mathf.Max(luma, 0.0001f);
                        Color n = new Color(Mathf.Min(1f, c.r * s), Mathf.Min(1f, c.g * s), Mathf.Min(1f, c.b * s), c.a);
                        ceil.SetColor("_BaseColor", n);
                        albedoNote = "_BaseColor " + ToHex(c) + " lifted to " + ToHex(n) + " (floor " + CeilingAlbedoFloorHex + ", hue kept)";
                    }
                    else albedoNote = "_BaseColor " + ToHex(c) + " already above the " + CeilingAlbedoFloorHex + " floor (unchanged)";
                }
                EditorUtility.SetDirty(ceil);
                sb.Append("ceiling material ").Append(ceil.name).Append(" (roof slabs of Spur bar / hardware / motel room / grow room): _BumpScale ").Append(oldBump.ToString("0.00", CultureInfo.InvariantCulture))
                  .Append(" -> ").Append(CeilingBumpScale.ToString("0.00", CultureInfo.InvariantCulture)).Append(", ").Append(albedoNote);
            }
            // asphalt: lift the _BaseColor tint while its luma is below the target (sec. 14.8: target = the
            // VisualToneBuilder.AsphaltTint (0.50, 0.49, 0.50) luma 0.4928; a no-op when VT has already written it: idempotent).
            // History: sec. 14 targets 0.3929 (0.40 tint); sec. 13 targets 0.26214 / 0.25894.
            for (int i = 0; i < AsphaltMaterialPaths.Length; i++)
            {
                sb.Append("; ");
                Material a = AssetDatabase.LoadAssetAtPath<Material>(AsphaltMaterialPaths[i]);
                if (a == null) { warnings++; sb.Append(AsphaltMaterialPaths[i]).Append(" missing"); continue; }
                if (!a.HasProperty("_BaseColor")) { warnings++; sb.Append(a.name).Append(" has no _BaseColor"); continue; }
                float targetLuma = AsphaltTargetLuma[i];
                Color c = a.GetColor("_BaseColor");
                float luma = Luma(c);
                if (luma < targetLuma - 0.0005f)
                {
                    float s = targetLuma / Mathf.Max(luma, 0.0001f);
                    Color n = new Color(Mathf.Min(1f, c.r * s), Mathf.Min(1f, c.g * s), Mathf.Min(1f, c.b * s), c.a);
                    a.SetColor("_BaseColor", n);
                    EditorUtility.SetDirty(a);
                    sb.Append(a.name).Append(" _BaseColor ").Append(ToHex(c)).Append(" -> ").Append(ToHex(n)).Append(" (luma ").Append(luma.ToString("0.000", CultureInfo.InvariantCulture)).Append(" -> ").Append(targetLuma.ToString("0.000", CultureInfo.InvariantCulture)).Append(", base x ").Append(AsphaltAlbedoLift.ToString("0.00", CultureInfo.InvariantCulture)).Append(")");
                }
                else sb.Append(a.name).Append(" _BaseColor ").Append(ToHex(c)).Append(" already at the lifted target (luma ").Append(luma.ToString("0.000", CultureInfo.InvariantCulture)).Append(" >= ").Append(targetLuma.ToString("0.000", CultureInfo.InvariantCulture)).Append(", unchanged)");
            }
            // Kit_Wood_Dark: lift the _BaseColor luma x 1.35 (idempotent: only while below the target luma).
            sb.Append("; ");
            Material wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterialPath);
            if (wood == null) { warnings++; sb.Append(WoodMaterialPath).Append(" missing"); }
            else if (!wood.HasProperty("_BaseColor")) { warnings++; sb.Append(wood.name).Append(" has no _BaseColor"); }
            else
            {
                Color c = wood.GetColor("_BaseColor");
                float luma = Luma(c);
                if (luma < WoodTargetLuma - 0.0005f)
                {
                    float s = WoodTargetLuma / Mathf.Max(luma, 0.0001f);
                    Color n = new Color(Mathf.Min(1f, c.r * s), Mathf.Min(1f, c.g * s), Mathf.Min(1f, c.b * s), c.a);
                    wood.SetColor("_BaseColor", n);
                    EditorUtility.SetDirty(wood);
                    sb.Append(wood.name).Append(" _BaseColor ").Append(ToHex(c)).Append(" -> ").Append(ToHex(n)).Append(" (luma ").Append(luma.ToString("0.000", CultureInfo.InvariantCulture)).Append(" -> ").Append(WoodTargetLuma.ToString("0.000", CultureInfo.InvariantCulture)).Append(", base x ").Append(WoodAlbedoLift.ToString("0.00", CultureInfo.InvariantCulture)).Append(")");
                }
                else sb.Append(wood.name).Append(" _BaseColor ").Append(ToHex(c)).Append(" already at the lifted target (luma ").Append(luma.ToString("0.000", CultureInfo.InvariantCulture)).Append(" >= ").Append(WoodTargetLuma.ToString("0.000", CultureInfo.InvariantCulture)).Append(", unchanged)");
            }
            return sb.ToString();
        }

        private static readonly float[] AsphaltTargetLuma = { 0.4928f, 0.4928f };   // luma of (0.50, 0.49, 0.50) = VisualToneBuilder.AsphaltTint (sec. 14.8)

        // ---- L3/L4 gate follow-up: dark wood albedo lift (counter fronts / shelf panels / cabinets read < 12/255) ----
        public const string WoodMaterialPath = "Assets/_Project/Art/Materials/Kit_Wood_Dark.mat";
        public const float WoodAlbedoLift = 1.35f;
        private const float WoodBaseLuma = 0.26109f;                       // authored #5A3E2B (0.353, 0.243, 0.169)
        private const float WoodTargetLuma = WoodBaseLuma * WoodAlbedoLift; // 0.35247 -> #7A543A, hue kept

        private static float Luma(Color c)
        {
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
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
            return Color.magenta;
        }

        private static string ToHex(Color c)
        {
            return "#" + Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f).ToString("X2") + Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f).ToString("X2");
        }
    }
}
