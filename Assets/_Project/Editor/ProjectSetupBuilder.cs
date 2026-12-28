// ProjectSetupBuilder.cs - UNDERLORD T-043 Editor project setup.
//
// Menu:  Underlord/Setup Project          (-executeMethod Underlord.EditorTools.ProjectSetupBuilder.Apply)
//
// (a) URP pipeline asset under Assets/_Project/Settings/URP/ (UniversalRendererData + UniversalRenderPipelineAsset.Create),
//     renderScale 1.0, MSAA 2x, Forward+ best-effort via reflection; assigned as the GraphicsSettings default pipeline and
//     for every quality level (v3.2 default look; the PS1 retro toggle is a manual switch, see palette.md sec. 1).
// (b) Tags & Layers: layer "Interactable" in the first free user layer (8..31) via SerializedObject on TagManager.asset.
// (c) Active Input Handling = Both (activeInputHandler = 2) via SerializedObject on ProjectSettings.asset, so the Input
//     System actions AND the legacy Input.GetKeyDown paths (DialogueUI / PhoneController under ENABLE_LEGACY_INPUT_MANAGER)
//     both work. The change takes effect on the next Editor launch / domain reload.
// (d) PlayerSettings: productName UNDERLORD, companyName Underlord Team, default window 1600 x 900.
// (e) EditorBuildSettings.scenes = City_Ashford.unity, City_B.unity (enabled).
//
// Idempotent; Editor-only (UnityEngine / UnityEditor / URP APIs). Compiled against the real Unity 6000.7.1f1 assemblies;
// the actual Editor run is done by the main agent (not run here).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Underlord.EditorTools
{
    public static class ProjectSetupBuilder
    {
        public const string UrpFolder = "Assets/_Project/Settings/URP";
        public const string PipelinePath = UrpFolder + "/Underlord_URP_Asset.asset";
        public const string RendererPath = UrpFolder + "/Underlord_URP_Renderer.asset";
        public const string InteractableLayerName = "Interactable";
        public const string SceneAshford = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string SceneCityB = "Assets/_Project/Scenes/City_B.unity";

        [MenuItem("Underlord/Setup Project", false, 5)]
        public static void Apply()
        {
            List<string> notes = new List<string>();
            string error = null;
            try
            {
                EnsureFolder(UrpFolder);

                // (a) URP pipeline asset -----------------------------------------------------------------------
                UniversalRenderPipelineAsset pipeline = EnsureUrpAsset(notes);
                if (pipeline != null)
                {
                    GraphicsSettings.defaultRenderPipeline = pipeline;
                    notes.Add("GraphicsSettings.defaultRenderPipeline = " + PipelinePath);
                    int previous = QualitySettings.GetQualityLevel();
                    string[] names = QualitySettings.names;
                    for (int i = 0; i < names.Length; i++)
                    {
                        QualitySettings.SetQualityLevel(i, false);
                        QualitySettings.renderPipeline = pipeline;
                    }
                    if (previous >= 0 && previous < names.Length) QualitySettings.SetQualityLevel(previous, false);
                    notes.Add("QualitySettings.renderPipeline set on " + names.Length + " quality levels (active kept: " + (previous >= 0 && previous < names.Length ? names[previous] : "?") + ")");
                }

                // (b) Interactable layer -----------------------------------------------------------------------
                int layer = EnsureInteractableLayer();
                if (layer < 0) notes.Add("NO free user layer for 'Interactable'");
                else notes.Add("layer 'Interactable' = " + layer);

                // (c) Active Input Handling = Both ------------------------------------------------------------
                EnsureActiveInputHandlingBoth(notes);

                // (d) Player settings --------------------------------------------------------------------------
                PlayerSettings.productName = "UNDERLORD";
                PlayerSettings.companyName = "Underlord Team";
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                notes.Add("PlayerSettings: UNDERLORD / Underlord Team / 1600x900");

                // (e) Build scenes -------------------------------------------------------------------------------
                EditorBuildSettings.scenes = new[]
                {
                    new EditorBuildSettingsScene(SceneAshford, true),
                    new EditorBuildSettingsScene(SceneCityB, true),
                };
                notes.Add("EditorBuildSettings.scenes: City_Ashford.unity, City_B.unity");

                AssetDatabase.SaveAssets();
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                Debug.LogError("[ProjectSetup] failed: " + error);
            }

            string tail = notes.Count > 0 ? " | " + string.Join("; ", notes.ToArray()) : "";
            if (error != null) Debug.LogWarning("[ProjectSetup] Apply finished WITH ERRORS: " + error + tail);
            else Debug.Log("[ProjectSetup] applied: URP asset " + PipelinePath + ", renderScale 1.0, MSAA 2x" + tail);
        }

        // -------------------------------------------------------------------------------------------- helpers
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static UniversalRenderPipelineAsset EnsureUrpAsset(List<string> notes)
        {
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (pipeline != null && renderer != null)
            {
                ApplyPipelineTuning(pipeline, renderer, notes, "existing");
                return pipeline;
            }

            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                notes.Add("created UniversalRendererData " + RendererPath);
            }

            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                notes.Add("created UniversalRenderPipelineAsset " + PipelinePath);
            }

            ApplyPipelineTuning(pipeline, renderer, notes, "new");
            EditorUtility.SetDirty(renderer);
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        private static void ApplyPipelineTuning(UniversalRenderPipelineAsset pipeline, UniversalRendererData renderer, List<string> notes, string tag)
        {
            pipeline.renderScale = 1f;
            pipeline.msaaSampleCount = 2;
            notes.Add(tag + " pipeline: renderScale " + pipeline.renderScale + ", msaa " + pipeline.msaaSampleCount);

            // Forward+ is the technical target (4 GB VRAM / Apple Silicon Metal). The API name differs between URP
            // versions, so try the enum member by reflection and keep the default renderer mode when it is absent.
            try
            {
                PropertyInfo prop = typeof(UniversalRendererData).GetProperty("renderingMode", BindingFlags.Public | BindingFlags.Instance);
                if (prop == null) prop = typeof(UniversalRendererData).GetProperty("renderingMode", BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop != null && prop.CanWrite && prop.PropertyType.IsEnum)
                {
                    string[] names = Enum.GetNames(prop.PropertyType);
                    string pick = null;
                    for (int i = 0; i < names.Length; i++)
                    {
                        if (string.Equals(names[i], "ForwardPlus", StringComparison.OrdinalIgnoreCase)) { pick = names[i]; break; }
                    }
                    if (pick == null)
                    {
                        for (int i = 0; i < names.Length; i++)
                        {
                            if (string.Equals(names[i], "Forward+", StringComparison.OrdinalIgnoreCase)) { pick = names[i]; break; }
                        }
                    }
                    if (pick != null)
                    {
                        prop.SetValue(renderer, Enum.Parse(prop.PropertyType, pick), null);
                        notes.Add("renderer.renderingMode = " + pick);
                    }
                    else
                    {
                        notes.Add("renderer.renderingMode: Forward+ member not found (have: " + string.Join(",", names) + "); kept " + prop.GetValue(renderer, null));
                    }
                }
                else
                {
                    notes.Add("renderer.renderingMode: property not found (skipped)");
                }
            }
            catch (Exception ex)
            {
                notes.Add("renderer.renderingMode: skipped (" + ex.GetType().Name + ": " + ex.Message + ")");
            }
        }

        private static int EnsureInteractableLayer()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return -1;
            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray) return -1;

            for (int i = 8; i < 32 && i < layers.arraySize; i++)
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (slot.stringValue == InteractableLayerName) return i;
            }
            for (int i = 8; i < 32 && i < layers.arraySize; i++)
            {
                SerializedProperty slot = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(slot.stringValue))
                {
                    slot.stringValue = InteractableLayerName;
                    tagManager.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    return i;
                }
            }
            return -1;
        }

        private static void EnsureActiveInputHandlingBoth(List<string> notes)
        {
            UnityEngine.Object settings = null;
            UnityEngine.Object[] ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps != null && ps.Length > 0) settings = ps[0];
            if (settings == null)
            {
                try { settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"); }
                catch (Exception ex) { notes.Add("activeInputHandler: " + ex.GetType().Name); }
            }
            if (settings == null) { notes.Add("activeInputHandler: ProjectSettings object not found"); return; }

            SerializedObject so = new SerializedObject(settings);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop == null) { notes.Add("activeInputHandler: property not found"); return; }
            if (prop.intValue == 2) { notes.Add("activeInputHandler already Both (2)"); return; }
            prop.intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            notes.Add("activeInputHandler " + 2 + " (Both; takes effect after the next Editor restart / domain reload)");
        }
    }
}
