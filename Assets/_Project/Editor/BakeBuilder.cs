// BakeBuilder.cs - UNDERLORD T-046 world bake helpers (NavMesh + lighting) for City_Ashford (and City_B).
//
// Menu:  Underlord/Bake Ashford World        (-executeMethod Underlord.EditorTools.BakeBuilder.BakeAshford)
//        Underlord/Bake Ashford NavMesh      (-executeMethod Underlord.EditorTools.BakeBuilder.BakeNavMesh)
//        Underlord/Bake Ashford Lighting     (-executeMethod Underlord.EditorTools.BakeBuilder.BakeLighting)
//        Underlord/Bake City B World         (-executeMethod Underlord.EditorTools.BakeBuilder.BakeCityB)
//
// NAVMESH (plan.html sec. 01: edit-time bake only, never rebake at runtime; ashford-greybox.md sec. 9 step 4):
//   - The NavMesh agent type "Humanoid" (agentTypeID 0) in ProjectSettings/NavMeshAreas.asset is tuned to the block's
//     spec: radius 0.40, height 1.80, max slope 40, step height (climb) 0.25 (SerializedObject; project-wide setting -
//     NavMeshSurface itself has no agent radius field in AI Navigation 2.x, GetBuildSettings() reads the agent type).
//   - A Unity.AI.Navigation.NavMeshSurface is added to the scene root "Ashford_Geometry" (created when missing):
//     agentTypeID 0, collectObjects = CollectObjects.Children, useGeometry = NavMeshCollectGeometry.RenderMeshes,
//     layerMask = Everything, defaultArea 0 (Walkable), overrideVoxelSize / overrideTileSize off, minRegionArea 2.
//   - surface.BuildNavMesh() (synchronous, scene-embedded NavMeshData), log [BakeBuilder] NavMesh built: ..., save.
// LIGHTING (standard baker only; Realtime GI off; Compute Light Baker not used - brief + plan.html sec. 10):
//   - LightingSettings asset at Assets/_Project/Settings/Lighting/Ashford_Lighting.lighting (created on first run):
//     bakedGI on, realtimeGI off, realtimeEnvironmentLighting off, autoGenerate off, lightmapper ProgressiveCPU
//     (safe headless; switch to ProgressiveGPU in the Lighting window if you want Metal speed), lightmapResolution 10,
//     lightmapMaxSize 1024, indirectOnly mixed mode, 16 direct / 128 indirect / 64 environment samples, 2 bounces.
//     The environment (sky, ambient, fog) stays with the scene RenderSettings written by the greybox builder.
//   - Lightmapping.SetLightingSettingsForScene(scene, settings) + Lightmapping.Bake() (synchronous, may take 1-5 min),
//     log [BakeBuilder] Lighting baked: ... (lightmaps, lighting data asset, seconds), save scene.
//   Every step is wrapped in try/catch: a headless bake failure logs [BakeBuilder] ... failed and the script still
//   reports what did complete (the scene is saved either way). Both bakes are idempotent (re-run = rebake).
//
// Compiled against the real Unity 6000.7.1f1 assemblies + Library/ScriptAssemblies (Unity.AI.Navigation 2.0.17).
// Ran in Unity 6000.7.1f1 on 2026-12-27: NavMesh built (agentTypeID 0, radius 0.40 / height 1.80 / slope 40 / climb
// 0.25, bounds 128 x 68) and lighting baked (5 lightmaps, lightingDataAsset present, 85.7 s, ProgressiveCPU).
using System;
using System.IO;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class BakeBuilder
    {
        public const string SceneAshford = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string SceneCityB = "Assets/_Project/Scenes/City_B.unity";
        public const string GeometryAshford = "Ashford_Geometry";
        public const string GeometryCityB = "CityB_Geometry";
        public const string LightingFolder = "Assets/_Project/Settings/Lighting";
        public const string LightingAshford = LightingFolder + "/Ashford_Lighting.lighting";
        public const string LightingCityB = LightingFolder + "/CityB_Lighting.lighting";

        // Agent + lightmap spec (ashford-greybox.md sec. 9 steps 4-5).
        public const int HumanoidAgentTypeID = 0;
        public const float AgentRadius = 0.40f;
        public const float AgentHeight = 1.80f;
        public const float AgentSlope = 40f;
        public const float AgentClimb = 0.25f;
        public const float LightmapResolution = 10f;
        public const int LightmapMaxSize = 1024;
        public const int DirectSamples = 16;
        public const int IndirectSamples = 128;
        /// <summary>Baked indirect output scale (LightingSettings.indirectScale): 0.12 adds a faint bounce without double-lighting (see VisualTone/probe9).</summary>
        public const float IndirectScale = 0.12f;
        public const int EnvironmentSamples = 64;
        public const int MaxBounces = 2;

        // =====================================================================================================
        //  MENU / ENTRY POINTS
        // =====================================================================================================
        [MenuItem("Underlord/Bake Ashford World", false, 50)]
        public static void BakeAshford()
        {
            BakeScene(SceneAshford, GeometryAshford, LightingAshford, true, true);
        }

        [MenuItem("Underlord/Bake Ashford NavMesh", false, 51)]
        public static void BakeNavMesh()
        {
            BakeScene(SceneAshford, GeometryAshford, LightingAshford, true, false);
        }

        [MenuItem("Underlord/Bake Ashford Lighting", false, 52)]
        public static void BakeLighting()
        {
            BakeScene(SceneAshford, GeometryAshford, LightingAshford, false, true);
        }

        [MenuItem("Underlord/Bake City B World", false, 53)]
        public static void BakeCityB()
        {
            BakeScene(SceneCityB, GeometryCityB, LightingCityB, true, true);
        }

        // =====================================================================================================
        //  SCENE DRIVER
        // =====================================================================================================
        private static void BakeScene(string scenePath, string geometryRootName, string lightingPath, bool doNavMesh, bool doLighting)
        {
            string sceneName = Path.GetFileNameWithoutExtension(scenePath);
            Scene scene;
            try
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogError("[BakeBuilder] could not open " + scenePath);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[BakeBuilder] could not open " + scenePath + ": " + ex.GetType().Name + ": " + ex.Message);
                return;
            }

            string navStatus = "skipped";
            string lightStatus = "skipped";
            if (doNavMesh) navStatus = BakeNavMeshInScene(scene, geometryRootName);
            if (doLighting) lightStatus = BakeLightingInScene(scene, lightingPath);

            try
            {
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, scenePath);
                Debug.Log("[BakeBuilder] " + sceneName + " bake finished: NavMesh " + navStatus + "; lighting " + lightStatus + "; scene saved " + saved);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BakeBuilder] " + sceneName + " save failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        // =====================================================================================================
        //  NAVMESH
        // =====================================================================================================
        private static string BakeNavMeshInScene(Scene scene, string geometryRootName)
        {
            try
            {
                string agentNote = EnsureHumanoidAgentSettings();

                GameObject geo = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.name == geometryRootName) { geo = root; break; }
                }
                if (geo == null)
                {
                    geo = new GameObject(geometryRootName);
                    SceneManager.MoveGameObjectToScene(geo, scene);
                    Debug.LogWarning("[BakeBuilder] root '" + geometryRootName + "' not found in " + scene.name + " - created an empty one (nothing to bake until geometry is under it)");
                }

                NavMeshSurface surface = geo.GetComponent<NavMeshSurface>();
                if (surface == null) surface = geo.AddComponent<NavMeshSurface>();
                surface.agentTypeID = HumanoidAgentTypeID;
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
                surface.layerMask = ~0;
                surface.defaultArea = 0; // Walkable
                surface.ignoreNavMeshAgent = false;
                surface.ignoreNavMeshObstacle = false;
                surface.overrideVoxelSize = false;
                surface.overrideTileSize = false;
                surface.buildHeightMesh = false;
                surface.minRegionArea = 2f;
                EditorUtility.SetDirty(surface);

                surface.BuildNavMesh();

                NavMeshData data = surface.navMeshData;
                if (data == null)
                {
                    Debug.LogError("[BakeBuilder] NavMesh built: FAILED - BuildNavMesh produced no NavMeshData on '" + geometryRootName + "' (" + scene.name + ")");
                    return "FAILED (no NavMeshData)";
                }
                // Externalize NavMeshData so the .unity scene stays ForceText YAML (scene-embedded NavMeshData forces binary .unity).
                data = ExternalizeNavMeshData(scene, surface, geometryRootName);
                Bounds b = data.sourceBounds;
                NavMeshBuildSettings bs = surface.GetBuildSettings();
                string info = "surface on '" + geometryRootName + "' (" + scene.name + "), agentTypeID " + surface.agentTypeID
                    + ", radius " + bs.agentRadius.ToString("F2") + ", height " + bs.agentHeight.ToString("F2") + ", slope " + bs.agentSlope.ToString("F0") + ", climb " + bs.agentClimb.ToString("F2")
                    + ", sourceBounds centre (" + b.center.x.ToString("F1") + ", " + b.center.y.ToString("F1") + ", " + b.center.z.ToString("F1") + ") size (" + b.size.x.ToString("F1") + ", " + b.size.y.ToString("F1") + ", " + b.size.z.ToString("F1") + ")"
                    + ", collect " + surface.collectObjects + ", geometry " + surface.useGeometry + "; " + agentNote;
                Debug.Log("[BakeBuilder] NavMesh built: " + info);
                return "built (" + geometryRootName + ", agentTypeID " + surface.agentTypeID + ", bounds size " + b.size.x.ToString("F0") + " x " + b.size.z.ToString("F0") + ")";
            }
            catch (Exception ex)
            {
                Debug.LogError("[BakeBuilder] NavMesh built: FAILED - " + ex.GetType().Name + ": " + ex.Message);
                return "FAILED (" + ex.GetType().Name + ": " + ex.Message + ")";
            }
        }

        /// <summary>
        /// Tunes the "Humanoid" NavMesh agent type (agentTypeID 0) in ProjectSettings/NavMeshAreas.asset to the block
        /// spec: radius 0.40, height 1.80, max slope 40, step height 0.25. NavMeshSurface.GetBuildSettings() reads this
        /// agent type, so the surface picks the values up on BuildNavMesh(). Project-wide setting; idempotent.
        /// </summary>
        private static string EnsureHumanoidAgentSettings()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (assets == null || assets.Length == 0) return "agent settings: NavMeshAreas.asset not readable (project defaults kept)";
            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty settings = so.FindProperty("m_Settings");
            if (settings == null || !settings.isArray || settings.arraySize == 0) return "agent settings: m_Settings not found (project defaults kept)";

            SerializedProperty el = null;
            for (int i = 0; i < settings.arraySize; i++)
            {
                SerializedProperty candidate = settings.GetArrayElementAtIndex(i);
                SerializedProperty id = candidate.FindPropertyRelative("agentTypeID");
                if (id != null && id.intValue == HumanoidAgentTypeID) { el = candidate; break; }
            }
            if (el == null) el = settings.GetArrayElementAtIndex(0);

            bool changed = false;
            changed |= SetRelFloat(el, "agentRadius", AgentRadius);
            changed |= SetRelFloat(el, "agentHeight", AgentHeight);
            changed |= SetRelFloat(el, "agentSlope", AgentSlope);
            changed |= SetRelFloat(el, "agentClimb", AgentClimb);
            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            SerializedProperty nameProp = el.FindPropertyRelative("name");
            string agentName = nameProp != null ? nameProp.stringValue : "?";
            string note = "agent '" + agentName + "' (type 0) radius " + AgentRadius.ToString("F2") + " / height " + AgentHeight.ToString("F2") + " / slope " + AgentSlope.ToString("F0") + " / climb " + AgentClimb.ToString("F2") + (changed ? " applied" : " already set");
            return note;
        }

        private static bool SetRelFloat(SerializedProperty element, string relName, float value)
        {
            SerializedProperty p = element.FindPropertyRelative(relName);
            if (p == null)
            {
                Debug.LogWarning("[BakeBuilder] NavMeshAreas m_Settings element has no '" + relName + "' - left as is.");
                return false;
            }
            if (Mathf.Approximately(p.floatValue, value)) return false;
            p.floatValue = value;
            return true;
        }

        // =====================================================================================================
        //  LIGHTING BAKE
        // =====================================================================================================
        /// <summary>
        /// Creates/updates the LightingSettings asset and runs Lightmapping.Bake() (synchronous) on the open scene.
        /// The environment (sky / ambient / fog) stays with the scene RenderSettings; this asset only owns the GI
        /// settings (standard baker: baked GI on, realtime GI off, Progressive CPU, modest lightmap resolution).
        /// </summary>
        private static string BakeLightingInScene(Scene scene, string lightingPath)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                EnsureFolder(LightingFolder);
                LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
                bool created = false;
                if (settings == null)
                {
                    settings = new LightingSettings();
                    settings.name = Path.GetFileNameWithoutExtension(lightingPath);
                    AssetDatabase.CreateAsset(settings, lightingPath);
                    created = true;
                }
                settings.bakedGI = true;
                // The realtime rig (29 lights + ambient x2.80, Linear) is already tuned for the final look; baked indirect at
                // scale 1.0 double-lit every static surface (probe9 means ~190). Keep the bake as a subtle bounce only.
                settings.indirectScale = IndirectScale;
                string realtimeNote = SetRealtimeGiOff(settings); // Enlighten realtime GI stays off (deprecated in 6000.7 -> reflection)
                // Lightmapper: ProgressiveCPU is the headless-safe choice (no compute device needed in -batchmode; the GPU
                // backends are opt-in in the Lighting window). The enum member is deprecated in Unity 6000.7 in favour of
                // UnityComputeGPU, so it is set by reflection: the deprecation stays a note instead of a compile warning.
                string lightmapperNote = SetLightmapper(settings, "ProgressiveCPU");
                settings.mixedBakeMode = MixedLightingMode.IndirectOnly; // Lighting Mode: Baked Indirect
                settings.lightmapResolution = LightmapResolution;
                settings.lightmapMaxSize = LightmapMaxSize;
                settings.lightmapPadding = 2;
                settings.directSampleCount = DirectSamples;
                settings.indirectSampleCount = IndirectSamples;
                settings.environmentSampleCount = EnvironmentSamples;
                settings.maxBounces = MaxBounces;
                settings.ao = false;
                // (autoGenerate is obsolete in 6000.7 and finalGather is removed: a LightingSettings asset assigned below
                // is only baked by this menu item, never on scene load.)
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();

                // VT-06: clear stale lightmaps / lighting data from earlier bakes before re-baking, so nothing old lingers in
                // the scene (guarded: a failure only logs and the bake still runs).
                try
                {
                    Lightmapping.Clear();
                    Debug.Log("[BakeBuilder] cleared previous lighting data (Lightmapping.Clear)");
                }
                catch (Exception clearEx)
                {
                    Debug.LogWarning("[BakeBuilder] Lightmapping.Clear failed: " + clearEx.GetType().Name + ": " + clearEx.Message + " - continuing with the bake");
                }

                Lightmapping.lightingSettings = settings;
                Lightmapping.SetLightingSettingsForScene(scene, settings);

                // Probe-cubemap guard (2026-12-28 probe17/probe23): Lightmapping.Bake() in batch mode re-writes the scene's
                // baked reflection probe cubemap file(s) (Assets/_Project/Scenes/<Scene>/ReflectionProbe-*.exr) as a
                // saturated half-float cubemap (mean ~14486, p99 65504 = white, 8 KB -> 244 KB) which washes every
                // BlendProbes surface to white in the edit-mode probe renders. Keep the last good cubemap bytes and put
                // them back after the bake when the bake replaced them with a much larger (saturated) one. The five
                // Lighting_Probes are Realtime/OnAwake, so runtime reflections do not depend on this baked file.
                System.Collections.Generic.Dictionary<string, byte[]> probeBackup = BackupProbeCubemaps(scene);

                bool ok = Lightmapping.Bake(); // synchronous: blocks until the bake finishes (or fails)
                watch.Stop();
                string probeNote = RestoreProbeCubemaps(scene, probeBackup);
                Debug.Log("[BakeBuilder] reflection probe cubemaps: " + probeNote);

                LightingDataAsset lda = Lightmapping.GetLightingDataAssetForScene(scene);
                int lightmapCount = LightmapSettings.lightmaps != null ? LightmapSettings.lightmaps.Length : 0;
                string info = "scene " + scene.name + ", settings " + lightingPath + (created ? " (created)" : "") + ", bakedGI " + settings.bakedGI + ", " + realtimeNote + ", " + lightmapperNote
                    + ", resolution " + settings.lightmapResolution.ToString("F0") + " texels/m, max size " + settings.lightmapMaxSize
                    + ", lightmaps " + lightmapCount + ", lightingDataAsset " + (lda != null ? "present (" + lda.name + ")" : "MISSING")
                    + ", Bake() " + ok + ", " + watch.Elapsed.TotalSeconds.ToString("F1") + " s";
                if (ok) Debug.Log("[BakeBuilder] Lighting baked: " + info);
                else Debug.LogWarning("[BakeBuilder] Lighting baked: INCOMPLETE - " + info);
                return (ok ? "baked" : "INCOMPLETE") + " (" + lightmapCount + " lightmaps, " + watch.Elapsed.TotalSeconds.ToString("F0") + " s)";
            }
            catch (Exception ex)
            {
                watch.Stop();
                Debug.LogError("[BakeBuilder] Lighting baked: FAILED - " + ex.GetType().Name + ": " + ex.Message + " (" + watch.Elapsed.TotalSeconds.ToString("F1") + " s)");
                return "FAILED (" + ex.GetType().Name + ": " + ex.Message + ")";
            }
        }

        // ---- probe cubemap backup / restore (see the call in BakeLightingInScene) --------------------------------
        private static System.Collections.Generic.Dictionary<string, byte[]> BackupProbeCubemaps(Scene scene)
        {
            var backup = new System.Collections.Generic.Dictionary<string, byte[]>();
            try
            {
                string dir = Path.Combine("Assets/_Project/Scenes", scene.name);
                if (!Directory.Exists(dir)) return backup;
                foreach (string file in Directory.GetFiles(dir, "ReflectionProbe-*.exr"))
                {
                    var fi = new FileInfo(file);
                    // Only keep small calibrated cubemaps (Ashford good cubemap is ~8 KB; saturated batch bakes are 26-244 KB)
                    if (fi.Length <= 0 || fi.Length > 16 * 1024) continue;
                    backup[file.Replace('\\', '/')] = File.ReadAllBytes(file);
                }
            }
            catch (Exception ex) { Debug.LogWarning("[BakeBuilder] probe backup failed: " + ex.Message); }
            return backup;
        }

        private static string RestoreProbeCubemaps(Scene scene, System.Collections.Generic.Dictionary<string, byte[]> backup)
        {
            if (backup == null || backup.Count == 0) return "no backup (0 files)";
            int restored = 0, kept = 0;
            var notes = new System.Collections.Generic.List<string>();
            try
            {
                foreach (var kv in backup)
                {
                    long sizeBefore = kv.Value.LongLength;
                    long sizeAfter = File.Exists(kv.Key) ? new FileInfo(kv.Key).Length : 0;
                    bool batchOrInflated = Application.isBatchMode || sizeAfter > (sizeBefore * 3) / 2 || sizeAfter == 0;
                    if (batchOrInflated)
                    {
                        File.WriteAllBytes(kv.Key, kv.Value);
                        AssetDatabase.ImportAsset(kv.Key, ImportAssetOptions.ForceUpdate);
                        restored++;
                        notes.Add(Path.GetFileName(kv.Key) + " " + sizeBefore + " -> " + sizeAfter + " B ("
                            + (Application.isBatchMode ? "batchmode/nographics cubemap guard" : ">1.5x saturated bake output") + ") restored");
                    }
                    else { kept++; notes.Add(Path.GetFileName(kv.Key) + " " + sizeAfter + " B kept"); }
                }
            }
            catch (Exception ex) { return "restore FAILED: " + ex.GetType().Name + ": " + ex.Message + " [" + string.Join("; ", notes.ToArray()) + "]"; }
            return restored + " restored, " + kept + " kept [" + string.Join("; ", notes.ToArray()) + "]";
        }

        /// <summary>Switches LightingSettings.realtimeGI off through reflection (Enlighten realtime GI and its property are
        /// deprecated in Unity 6000.7; when the property is gone realtime GI cannot be enabled anyway).</summary>
        private static string SetRealtimeGiOff(LightingSettings settings)
        {
            try
            {
                PropertyInfo prop = typeof(LightingSettings).GetProperty("realtimeGI", BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || !prop.CanWrite || prop.PropertyType != typeof(bool)) return "realtimeGI: property not found (deprecated/removed in this Unity)";
                prop.SetValue(settings, false, null);
                return "realtimeGI off";
            }
            catch (Exception ex)
            {
                return "realtimeGI: skipped (" + ex.GetType().Name + ")";
            }
        }

        /// <summary>Sets LightingSettings.lightmapper by enum name through reflection (the enum members are deprecated
        /// in Unity 6000.7); keeps the default and reports a note when the property or member is gone.</summary>
        private static string SetLightmapper(LightingSettings settings, string preferred)
        {
            try
            {
                PropertyInfo prop = typeof(LightingSettings).GetProperty("lightmapper", BindingFlags.Public | BindingFlags.Instance);
                if (prop == null || !prop.CanWrite || !prop.PropertyType.IsEnum) return "lightmapper: property not found (kept default " + settings.lightmapper + ")";
                string[] names = Enum.GetNames(prop.PropertyType);
                string pick = null;
                for (int i = 0; i < names.Length; i++)
                {
                    if (string.Equals(names[i], preferred, StringComparison.OrdinalIgnoreCase)) { pick = names[i]; break; }
                }
                if (pick == null) return "lightmapper: '" + preferred + "' not in [" + string.Join(", ", names) + "] (kept default " + settings.lightmapper + ")";
                prop.SetValue(settings, Enum.Parse(prop.PropertyType, pick), null);
                return "lightmapper " + pick;
            }
            catch (Exception ex)
            {
                return "lightmapper: skipped (" + ex.GetType().Name + ": " + ex.Message + "; kept default " + settings.lightmapper + ")";
            }
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        /// <summary>
        /// Saves a scene-embedded NavMeshData into Assets/_Project/Scenes/&lt;Scene&gt;/NavMesh-&lt;Root&gt;.asset
        /// and rebinds surface.navMeshData to that external asset so the scene serializes cleanly as ForceText YAML.
        /// </summary>
        public static NavMeshData ExternalizeNavMeshData(Scene scene, NavMeshSurface surface, string rootName)
        {
            if (surface == null || surface.navMeshData == null) return null;
            string existingPath = AssetDatabase.GetAssetPath(surface.navMeshData);
            if (!string.IsNullOrEmpty(existingPath) && existingPath.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
            {
                return surface.navMeshData;
            }
            string sceneDir = "Assets/_Project/Scenes/" + scene.name;
            EnsureFolder(sceneDir);
            string assetPath = sceneDir + "/NavMesh-" + rootName + ".asset";
            NavMeshData clone = UnityEngine.Object.Instantiate(surface.navMeshData);
            clone.name = "NavMesh-" + rootName;
            if (File.Exists(Path.GetFullPath(assetPath)))
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            AssetDatabase.CreateAsset(clone, assetPath);
            AssetDatabase.SaveAssets();
            NavMeshData savedAsset = AssetDatabase.LoadAssetAtPath<NavMeshData>(assetPath);
            if (savedAsset != null)
            {
                surface.navMeshData = savedAsset;
                EditorUtility.SetDirty(surface);
                Debug.Log("[BakeBuilder] externalized NavMeshData -> " + assetPath);
                return savedAsset;
            }
            return surface.navMeshData;
        }
    }
}
