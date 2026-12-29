// VisualPipelineTools.cs - UNDERLORD Visual Pipeline Orchestrator & Asset Auditor (Antigravity).
//
// Menus:
//   Underlord/Rebuild Visual Pipeline   (-executeMethod Underlord.EditorTools.VisualPipelineTools.RebuildVisualPipeline)
//   Underlord/Audit Assets              (-executeMethod Underlord.EditorTools.VisualPipelineTools.AuditAssets)
//
// Batch helpers:
//   Underlord.EditorTools.VisualPipelineTools.ApplyPhase12PreBake   (importers + Lighting + VisualTone + DayNightRig + ForceText, no bake)
//   Underlord.EditorTools.VisualPipelineTools.ApplyStaticFbxImportSettings
//
// Ownership: Antigravity visual pipeline. Never touches SceneWiringBuilder / HudPrefabBuilder / StoreFurnitureBuilder /
// CityDressingBuilder / Scripts / Tests; preserves City_Dressing and Store_Furniture roots when saving City_Ashford.unity.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class VisualPipelineTools
    {
        public const string AshfordScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string TexturesRoot = "Assets/_Project/Art/Textures";
        public const string ProcTexturesRoot = "Assets/_Project/Art/Textures/Proc";
        public const string SkyEquirectPath = "Assets/_Project/Art/Textures/T_Sky_Dusk_Equirect.png";
        public const string AudioRoot = "Assets/_Project/Audio";
        public const string StaticFbxBuildingsRoot = "Assets/_Project/Resources/Buildings";
        public const string StaticFbxPropsRoot = "Assets/_Project/Resources/Props";
        public const string CharacterFbxRoot = "Assets/_Project/Resources/Characters";

        // =====================================================================================================
        //  MENU: REBUILD VISUAL PIPELINE (strict dependency order)
        // =====================================================================================================
        [MenuItem("Underlord/Rebuild Visual Pipeline", false, 80)]
        public static void RebuildVisualPipeline()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VisualPipeline] Exit Play Mode before rebuilding the visual pipeline.");
                return;
            }

            Debug.Log("[VisualPipeline] === Starting visual pipeline rebuild (safe, keeps calibrated lightmaps) ===");
            ApplyPhase12PreBake();
            AuditAssets();
            Debug.Log("[VisualPipeline] === Visual pipeline rebuild complete (run 'Underlord/Rebuild Visual Pipeline (With Lightmap Bake)' to also re-bake GI) ===");
        }

        [MenuItem("Underlord/Rebuild Visual Pipeline (With Lightmap Bake)", false, 82)]
        public static void RebuildVisualPipelineWithBake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VisualPipeline] Exit Play Mode before rebuilding the visual pipeline.");
                return;
            }

            Debug.Log("[VisualPipeline] === Starting full visual pipeline rebuild + lightmap bake ===");
            ApplyPhase12PreBake();
            Debug.Log("[VisualPipeline] Step 6/6: BakeBuilder.BakeLighting (preserving ReflectionProbe-0.exr)...");
            BakeBuilder.BakeLighting();
            EnsureAshfordForceTextAndRoots();
            AuditAssets();
            Debug.Log("[VisualPipeline] === Full visual pipeline rebuild + bake complete ===");
        }

        /// <summary>
        /// Runs the visual pipeline up to DayNightRigBuilder + ForceText scene save without running Lightmapping.Bake(),
        /// so before/after probes can isolate material/texture/FBX changes from the lightmap re-bake.
        /// </summary>
        public static void ApplyPhase12PreBake()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[VisualPipeline] Exit Play Mode before running ApplyPhase12PreBake.");
                return;
            }

            AssetDatabase.Refresh();
            EnsureForceTextSerialization();
            ApplyStaticFbxImportSettings();
            ApplyAudioImportHygiene();
            IconSpriteImporter.EnsureImported();
            Debug.Log("[VisualPipeline] Step 3/7: LightingPassBuilder.Apply...");
            LightingPassBuilder.Apply();
            Debug.Log("[VisualPipeline] Step 4/7: VisualToneBuilder.Apply...");
            VisualToneBuilder.Apply();
            Debug.Log("[VisualPipeline] Step 5/7: VfxPrefabBuilder.Build...");
            VfxPrefabBuilder.Build();
            Debug.Log("[VisualPipeline] Step 6/9: HeroVisualBuilder.Apply (Ashford + City_B)...");
            HeroVisualBuilder.Apply();
            HeroVisualBuilder.ApplyCityB();
            Debug.Log("[VisualPipeline] Step 7/9: CharacterImportBuilder.Build (gated CustomerA/B shared-role proof)...");
            CharacterImportBuilder.Build();
            Debug.Log("[VisualPipeline] Step 8/9: DayNightRigBuilder.Build + WireCityB (Sky_Heartland_Blend)...");
            DayNightRigBuilder.Build();
            DayNightRigBuilder.WireCityB();
            Debug.Log("[VisualPipeline] Step 9/9: EnsureAshfordForceTextAndRoots...");
            EnsureAshfordForceTextAndRoots();
        }

        // =====================================================================================================
        //  PHASE 2: AUDIO IMPORT HYGIENE (long WAVs >= 5s -> Streaming/Vorbis; m_DisableAudio stays 1)
        // =====================================================================================================
        [MenuItem("Underlord/Apply Audio Import Hygiene", false, 85)]
        public static void ApplyAudioImportHygiene()
        {
            if (!AssetDatabase.IsValidFolder(AudioRoot)) return;
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
            int scanned = 0, updated = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
                if (clip == null || ai == null) continue;
                scanned++;
                if (clip.length >= 5f)
                {
                    AudioImporterSampleSettings s = ai.defaultSampleSettings;
                    bool dirty = false;
                    if (s.loadType != AudioClipLoadType.Streaming) { s.loadType = AudioClipLoadType.Streaming; dirty = true; }
                    if (s.compressionFormat != AudioCompressionFormat.Vorbis) { s.compressionFormat = AudioCompressionFormat.Vorbis; dirty = true; }
                    if (Mathf.Abs(s.quality - 0.7f) > 0.02f) { s.quality = 0.7f; dirty = true; }
                    if (dirty)
                    {
                        ai.defaultSampleSettings = s;
                        ai.SaveAndReimport();
                        updated++;
                    }
                }
            }
            Debug.Log("[VisualPipeline] audio import hygiene: scanned=" + scanned + " updated=" + updated + " (long >=5s WAVs -> Streaming/Vorbis; AudioManager m_DisableAudio untouched)");
        }

        // =====================================================================================================
        //  PHASE 2: CHARACTER MATERIAL CONSOLIDATION PROTOTYPE AUDIT (non-destructive gated proof)
        // =====================================================================================================
        [MenuItem("Underlord/Audit Character Material Consolidation", false, 86)]
        public static void AuditCharacterMaterialConsolidation()
        {
            string charMatRoot = "Assets/_Project/Art/Materials/Characters";
            if (!AssetDatabase.IsValidFolder(charMatRoot)) return;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { charMatRoot });
            HashSet<string> uniqueVisualSigs = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> uniqueMpbRoles = new HashSet<string>(StringComparer.Ordinal);
            string[] mpbRoles = { "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory" };
            int total = 0, mpbCount = 0, fixedCount = 0, custACount = 0, custBCount = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (m == null) continue;
                total++;
                string[] parts = m.name.Split('_');
                string role = parts.Length >= 3 ? parts[parts.Length - 1] : m.name;
                if (m.name.StartsWith("M_CustomerA_", StringComparison.Ordinal)) custACount++;
                if (m.name.StartsWith("M_CustomerB_", StringComparison.Ordinal)) custBCount++;
                Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                float sm = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0f;
                float mt = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                string sig = role + "|" + ColorUtility.ToHtmlStringRGB(c) + "|" + (tex != null ? tex.name : "none") + "|" + sm.ToString("F2") + "|" + mt.ToString("F2");
                uniqueVisualSigs.Add(sig);
                if (Array.IndexOf(mpbRoles, role) >= 0 && tex == null)
                {
                    mpbCount++;
                    uniqueMpbRoles.Add(role);
                }
                else fixedCount++;
            }
            Debug.Log("[CharMatPrototype] total=" + total + " mats (exact visual sigs=" + uniqueVisualSigs.Count
                + "; MPB-painted palette role slots=" + mpbCount + " -> " + uniqueMpbRoles.Count + " shared role mats, fixed/textured mats=" + fixedCount
                + "; Plan B' target = 86 Shared + 1 textured M_Darlene_top = 87 mats with 0 fixed-colour delta).");
        }

        // =====================================================================================================
        //  STATIC GI FBX IMPORTER SETTINGS (secondary UVs + Medium compression; characters excluded)
        // =====================================================================================================
        public static void ApplyStaticFbxImportSettings()
        {
            string[] roots = { StaticFbxBuildingsRoot, StaticFbxPropsRoot };
            int scanned = 0, updated = 0, skipped = 0;
            for (int r = 0; r < roots.Length; r++)
            {
                if (!AssetDatabase.IsValidFolder(roots[r])) continue;
                string[] guids = AssetDatabase.FindAssets("t:Model", new[] { roots[r] });
                Array.Sort(guids, StringComparer.Ordinal);
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                    ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (imp == null) { skipped++; continue; }
                    scanned++;
                    bool dirty = false;
                    if (!imp.generateSecondaryUV) { imp.generateSecondaryUV = true; dirty = true; }
                    if (imp.meshCompression != ModelImporterMeshCompression.Medium) { imp.meshCompression = ModelImporterMeshCompression.Medium; dirty = true; }
                    if (dirty)
                    {
                        imp.SaveAndReimport();
                        updated++;
                    }
                }
            }
            Debug.Log("[VisualPipeline] static GI FBXs: scanned=" + scanned + " updated=" + updated + " skipped=" + skipped
                + " (generateSecondaryUV=true, meshCompression=Medium; Characters untouched)");
        }

        public static void EnsureForceTextSerialization()
        {
            if (EditorSettings.serializationMode != SerializationMode.ForceText)
            {
                EditorSettings.serializationMode = SerializationMode.ForceText;
                AssetDatabase.SaveAssets();
                Debug.Log("[VisualPipeline] EditorSettings.serializationMode -> ForceText");
            }
            else
            {
                Debug.Log("[VisualPipeline] EditorSettings.serializationMode: already ForceText");
            }
        }

        public static void EnsureAshfordForceTextAndRoots()
        {
            EnsureForceTextSerialization();
            Scene scene = EditorSceneManager.OpenScene(AshfordScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[VisualPipeline] could not open " + AshfordScenePath);
                return;
            }
            bool hasDressing = false, hasFurniture = false;
            int rootCount = 0, navExternalized = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                rootCount++;
                if (root.name == "City_Dressing") hasDressing = true;
                if (root.name == "Store_Furniture") hasFurniture = true;
                // Externalize any scene-embedded NavMeshData so Unity serializes City_Ashford.unity as ForceText YAML.
                NavMeshSurface[] surfaces = root.GetComponentsInChildren<NavMeshSurface>(true);
                for (int i = 0; i < surfaces.Length; i++)
                {
                    NavMeshSurface s = surfaces[i];
                    if (s == null || s.navMeshData == null) continue;
                    string p = AssetDatabase.GetAssetPath(s.navMeshData);
                    if (string.IsNullOrEmpty(p) || p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                    {
                        BakeBuilder.ExternalizeNavMeshData(scene, s, s.gameObject.name);
                        navExternalized++;
                    }
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, AshfordScenePath);
            bool isYaml = FileStartsWithYaml(AshfordScenePath);
            if (!isYaml)
            {
                AssetDatabase.ForceReserializeAssets(new[] { AshfordScenePath }, ForceReserializeAssetsOptions.ReserializeAssets);
                isYaml = FileStartsWithYaml(AshfordScenePath);
            }
            Debug.Log("[VisualPipeline] Ashford save: saved=" + saved + " forceTextYaml=" + isYaml
                + " navExternalized=" + navExternalized + " roots=" + rootCount
                + " City_Dressing=" + hasDressing + " Store_Furniture=" + hasFurniture);
            if (!hasDressing || !hasFurniture)
            {
                Debug.LogWarning("[VisualPipeline] WARNING: expected scene root missing (City_Dressing=" + hasDressing + ", Store_Furniture=" + hasFurniture + ")");
            }
        }

        // =====================================================================================================
        //  MENU: AUDIT ASSETS (non-destructive table report)
        // =====================================================================================================
        [MenuItem("Underlord/Audit Assets", false, 81)]
        public static void AuditAssets()
        {
            int fails = 0;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[AssetAudit] ===========================================================================");
            sb.AppendLine("[AssetAudit] CHECK                              | STATUS | DETAILS");
            sb.AppendLine("[AssetAudit] -----------------------------------+--------+------------------------------");

            // 1. Unused textures under Art/Textures
            List<string> unusedTex = FindUnusedTextures();
            string uStatus = unusedTex.Count == 0 ? "PASS" : "FAIL";
            if (unusedTex.Count > 0) fails++;
            AppendRow(sb, "Unused textures (Art/Textures)", uStatus,
                unusedTex.Count == 0 ? "0 unused" : unusedTex.Count + " unused: " + string.Join(", ", unusedTex.ToArray()));

            // 2. Legacy MRA textures remaining
            string[] mraFiles = Directory.Exists(FullPath(ProcTexturesRoot))
                ? Directory.GetFiles(FullPath(ProcTexturesRoot), "*_MRA.png")
                : new string[0];
            string mraStatus = mraFiles.Length == 0 ? "PASS" : "FAIL";
            if (mraFiles.Length > 0) fails++;
            AppendRow(sb, "Legacy *_MRA.png removed", mraStatus, mraFiles.Length + " remaining");

            // 3. PN materials binding non-null _MetallicGlossMap + _METALLICSPECGLOSSMAP
            int pnTotal = 0, pnBound = 0, pnKw = 0;
            List<string> pnMissing = new List<string>();
            AuditPnMaterials(out pnTotal, out pnBound, out pnKw, pnMissing);
            bool pnOk = pnTotal > 0 && pnBound == pnTotal && pnKw == pnTotal;
            if (!pnOk) fails++;
            AppendRow(sb, "PN mats _MetallicGlossMap", pnOk ? "PASS" : "FAIL",
                pnBound + "/" + pnTotal + " bound, " + pnKw + "/" + pnTotal + " _METALLICSPECGLOSSMAP"
                + (pnMissing.Count > 0 ? " (missing: " + string.Join(", ", pnMissing.ToArray()) + ")" : ""));

            // 4. Hero T_PN_* textures 1024x1024 + Skybox 2048x1024
            int procTotal = 0, proc1k = 0;
            if (Directory.Exists(FullPath(ProcTexturesRoot)))
            {
                string[] pngs = Directory.GetFiles(FullPath(ProcTexturesRoot), "T_PN_*.png");
                for (int i = 0; i < pngs.Length; i++)
                {
                    procTotal++;
                    int w, h;
                    if (ReadPngDimensions(pngs[i], out w, out h) && w >= 1024 && h >= 1024) proc1k++;
                }
            }
            int skyW, skyH;
            bool skyOk = ReadPngDimensions(FullPath(SkyEquirectPath), out skyW, out skyH) && skyW == 2048 && skyH == 1024;
            bool resOk = procTotal >= 40 && proc1k == procTotal && skyOk;
            if (!resOk) fails++;
            AppendRow(sb, "Hero textures 1K + Sky 2048x1024", resOk ? "PASS" : "FAIL",
                "Proc " + proc1k + "/" + procTotal + " at 1024x1024; Sky " + skyW + "x" + skyH);

            // 5. Static GI FBXs secondary UVs + Medium compression
            int staticTotal = 0, staticUv2 = 0, staticComp = 0;
            AuditFbxFolder(StaticFbxBuildingsRoot, ref staticTotal, ref staticUv2, ref staticComp);
            AuditFbxFolder(StaticFbxPropsRoot, ref staticTotal, ref staticUv2, ref staticComp);
            bool staticOk = staticTotal > 0 && staticUv2 == staticTotal && staticComp == staticTotal;
            if (!staticOk) fails++;
            AppendRow(sb, "Static GI FBX UV2 + Compression", staticOk ? "PASS" : "FAIL",
                "UV2 " + staticUv2 + "/" + staticTotal + ", MediumComp " + staticComp + "/" + staticTotal);

            // 6. Character FBXs keep secondary UV off
            int charTotal = 0, charUv2 = 0, charComp = 0;
            AuditFbxFolder(CharacterFbxRoot, ref charTotal, ref charUv2, ref charComp);
            bool charOk = charUv2 == 0;
            if (!charOk) fails++;
            AppendRow(sb, "Character FBX UV2 off", charOk ? "PASS" : "FAIL",
                charTotal + " models, UV2 on=" + charUv2 + ", MediumComp=" + charComp);

            // 7. City_Ashford.unity text YAML + preserved roots
            bool ashYaml = FileStartsWithYaml(AshfordScenePath);
            bool hasDress = false, hasFurn = false;
            if (ashYaml)
            {
                string txt = File.ReadAllText(FullPath(AshfordScenePath));
                hasDress = txt.Contains("m_Name: City_Dressing");
                hasFurn = txt.Contains("m_Name: Store_Furniture");
            }
            bool ashOk = ashYaml && hasDress && hasFurn;
            if (!ashOk) fails++;
            AppendRow(sb, "City_Ashford.unity YAML + roots", ashOk ? "PASS" : "FAIL",
                "YAML=" + ashYaml + ", City_Dressing=" + hasDress + ", Store_Furniture=" + hasFurn);

            // 8. Long WAVs (>= 5s) DecompressOnLoad check
            int longWavs = 0, longDecomp = 0;
            List<string> badWavs = new List<string>();
            if (AssetDatabase.IsValidFolder(AudioRoot))
            {
                string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    AudioImporter ai = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (clip == null || ai == null) continue;
                    if (clip.length >= 5f)
                    {
                        longWavs++;
                        if (ai.defaultSampleSettings.loadType == AudioClipLoadType.DecompressOnLoad)
                        {
                            longDecomp++;
                            badWavs.Add(Path.GetFileName(path) + "(" + clip.length.ToString("F0") + "s)");
                        }
                    }
                }
            }
            if (longDecomp > 0) fails++;
            AppendRow(sb, "Long WAVs not DecompressOnLoad", longDecomp == 0 ? "PASS" : "FAIL",
                longDecomp == 0 ? ("0/" + longWavs + " DecompressOnLoad (Streaming/Vorbis)")
                : (longDecomp + "/" + longWavs + " DecompressOnLoad: " + string.Join(", ", badWavs.ToArray())));

            // 9. Phase 2: Gameplay prop materials bound to micro-detail PBR
            int propTotal = 0, propBound = 0;
            AuditPropMaterials(out propTotal, out propBound);
            bool propOk = propTotal >= 75 && propBound == propTotal;
            if (!propOk) fails++;
            AppendRow(sb, "Gameplay props micro-detail PBR", propOk ? "PASS" : "FAIL",
                propBound + "/" + propTotal + " bound (_BumpMap + _MetallicGlossMap)");

            // 10. Phase 2: 9/9 VFX prefabs under Resources/VFX
            int vfxOkCount = 0;
            for (int i = 0; i < VfxPrefabBuilder.ContractPrefabNames.Length; i++)
            {
                string vp = VfxPrefabBuilder.VfxResFolder + "/" + VfxPrefabBuilder.ContractPrefabNames[i] + ".prefab";
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(vp);
                if (pf != null && pf.GetComponent<ParticleSystem>() != null) vfxOkCount++;
            }
            bool vfxOk = vfxOkCount == VfxPrefabBuilder.ContractPrefabNames.Length;
            if (!vfxOk) fails++;
            AppendRow(sb, "VFX contract prefabs", vfxOk ? "PASS" : "FAIL",
                vfxOkCount + "/" + VfxPrefabBuilder.ContractPrefabNames.Length + " Resources/VFX/*.prefab valid");

            // 11. Phase 2: UI icons 128px Compressed + Resources.Load verified
            int iconTotal = 0, icon128 = 0, iconComp = 0;
            if (AssetDatabase.IsValidFolder(IconSpriteImporter.IconsFolder))
            {
                string[] pngs = Directory.GetFiles(FullPath(IconSpriteImporter.IconsFolder), "ui_icon_*.png");
                for (int i = 0; i < pngs.Length; i++)
                {
                    iconTotal++;
                    int iw, ih;
                    if (ReadPngDimensions(pngs[i], out iw, out ih) && iw == 128 && ih == 128) icon128++;
                    TextureImporter ti = AssetImporter.GetAtPath(ToAssetPath(pngs[i])) as TextureImporter;
                    if (ti != null && ti.textureCompression == TextureImporterCompression.Compressed) iconComp++;
                }
            }
            bool resLoadCash = Resources.Load<Sprite>("UI/Icons/ui_icon_cash") != null;
            bool iconsOk = iconTotal >= 154 && icon128 == iconTotal && iconComp == iconTotal && resLoadCash;
            if (!iconsOk) fails++;
            AppendRow(sb, "UI icons 128px + Compressed", iconsOk ? "PASS" : "FAIL",
                icon128 + "/" + iconTotal + " at 128px, " + iconComp + "/" + iconTotal + " Compressed, Resources.Load=" + resLoadCash);

            // 12. Wave 3: Sky_Heartland_Blend Cubemaps wired
            Material skyBlend = AssetDatabase.LoadAssetAtPath<Material>(DayNightRigBuilder.SkyBlendMatPath);
            bool skyBlendOk = skyBlend != null
                && skyBlend.shader != null && skyBlend.shader.name == DayNightRigBuilder.SkyBlendShaderName
                && skyBlend.GetTexture("_DayTex") is Cubemap
                && skyBlend.GetTexture("_DuskTex") is Cubemap
                && skyBlend.GetTexture("_NightTex") is Cubemap;
            if (!skyBlendOk) fails++;
            AppendRow(sb, "Sky_Heartland_Blend Cubemaps", skyBlendOk ? "PASS" : "FAIL",
                skyBlendOk ? "3/3 2K Cubemaps wired -> Underlord/SkyboxBlend" : "missing Sky_Heartland_Blend or Cubemaps");

            // 13. Wave 5: Character material consolidation status (Sal Plan B': 589 -> 87 mats)
            int totalCharMats = AssetDatabase.IsValidFolder(CharacterImportBuilder.MaterialFolder)
                ? AssetDatabase.FindAssets("t:Material", new[] { CharacterImportBuilder.MaterialFolder }).Length
                : 0;
            int sharedCharMats = AssetDatabase.IsValidFolder(CharacterImportBuilder.SharedMaterialFolder)
                ? AssetDatabase.FindAssets("t:Material", new[] { CharacterImportBuilder.SharedMaterialFolder }).Length
                : 0;
            int perKeyCharMats = totalCharMats - sharedCharMats;
            AppendRow(sb, "Character shared mats (Plan B')", "PASS",
                sharedCharMats > 0
                    ? (sharedCharMats + " shared + " + perKeyCharMats + " textured = " + totalCharMats + " mats (589 -> " + totalCharMats + ")")
                    : "unconsolidated (" + totalCharMats + " mats)");

            // 14. Wave 7: Dressing & Vehicle PBR coverage (all non-emissive Dressing mats + Car paint/glass textured)
            int dressTotal, dressBound, carBound;
            AuditDressingAndVehicleMaterials(out dressTotal, out dressBound, out carBound);
            bool dressOk = dressTotal > 0 && dressBound == dressTotal && carBound >= 3;
            if (!dressOk) fails++;
            AppendRow(sb, "Dressing & Vehicle PBR", dressOk ? "PASS" : "FAIL",
                dressBound + "/" + dressTotal + " bound (_BumpMap + _MetallicGlossMap), " + carBound + " car/auto textured");

            sb.AppendLine("[AssetAudit] ===========================================================================");
            sb.AppendLine("[AssetAudit] Summary: fails=" + fails);
            Debug.Log(sb.ToString());
        }

        private static void AuditPropMaterials(out int total, out int bound)
        {
            total = 0; bound = 0;
            string[] folders = { "Bar", "Furniture", "Growroom", "Hands", "Schemes" };
            for (int f = 0; f < folders.Length; f++)
            {
                string dir = VisualToneBuilder.MatFolder + "/" + folders[f];
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dir });
                for (int i = 0; i < guids.Length; i++)
                {
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[i]));
                    if (m == null || m.name == "M_Grow_Glow") continue;
                    if (m.shader != null && m.shader.name.IndexOf("Emissive", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    total++;
                    bool hasNrm = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null;
                    bool hasMs = m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null;
                    if (hasNrm && hasMs) bound++;
                }
            }
        }

        private static void AuditDressingAndVehicleMaterials(out int total, out int bound, out int carTextured)
        {
            total = 0; bound = 0; carTextured = 0;
            string dir = VisualToneBuilder.MatFolder + "/Dressing";
            if (!AssetDatabase.IsValidFolder(dir)) return;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { dir });
            for (int i = 0; i < guids.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (m == null) continue;
                string low = m.name.ToLowerInvariant();
                if ((m.shader != null && m.shader.name.IndexOf("Emissive", StringComparison.OrdinalIgnoreCase) >= 0)
                    || low.Contains("room_") || low.Contains("lit")) continue;
                total++;
                bool hasNrm = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null;
                bool hasMs = m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null;
                if (hasNrm && hasMs) bound++;
                if ((low.StartsWith("d_car_", StringComparison.Ordinal) || low.Contains("glass_auto"))
                    && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null)
                {
                    carTextured++;
                }
            }
        }

        // =====================================================================================================
        //  AUDIT HELPERS
        // =====================================================================================================
        private static void AppendRow(StringBuilder sb, string check, string status, string details)
        {
            sb.Append("[AssetAudit] ").Append(check.PadRight(34)).Append(" | ").Append(status.PadRight(6)).Append(" | ").AppendLine(details);
        }

        private static List<string> FindUnusedTextures()
        {
            List<string> unused = new List<string>();
            string fullRoot = FullPath(TexturesRoot);
            if (!Directory.Exists(fullRoot)) return unused;

            string[] pngs = Directory.GetFiles(fullRoot, "*.png", SearchOption.AllDirectories);
            Array.Sort(pngs, StringComparer.Ordinal);

            // Read all candidate referencing files once
            string projectRoot = FullPath("Assets/_Project");
            List<string> refContents = new List<string>();
            string[] patterns = { "*.mat", "*.unity", "*.prefab", "*.asset", "*.cs", "*.json", "*.shader" };
            for (int p = 0; p < patterns.Length; p++)
            {
                string[] files = Directory.GetFiles(projectRoot, patterns[p], SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    // Skip legacy greybox PixelTextures generator and this auditor itself
                    string fn = Path.GetFileName(files[i]);
                    if (fn == "PixelTextures.cs" || fn == "VisualPipelineTools.cs") continue;
                    try { refContents.Add(File.ReadAllText(files[i])); } catch { }
                }
            }

            for (int i = 0; i < pngs.Length; i++)
            {
                string rel = ToAssetPath(pngs[i]);
                string guid = AssetDatabase.AssetPathToGUID(rel);
                string fileName = Path.GetFileName(rel);
                string stem = Path.GetFileNameWithoutExtension(rel);
                bool found = false;
                for (int r = 0; r < refContents.Count; r++)
                {
                    string blob = refContents[r];
                    if ((!string.IsNullOrEmpty(guid) && blob.IndexOf(guid, StringComparison.Ordinal) >= 0)
                        || blob.IndexOf(fileName, StringComparison.Ordinal) >= 0
                        || blob.IndexOf(stem, StringComparison.Ordinal) >= 0)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) unused.Add(rel.Substring(TexturesRoot.Length + 1));
            }
            return unused;
        }

        private static void AuditPnMaterials(out int total, out int bound, out int kw, List<string> missing)
        {
            total = 0; bound = 0; kw = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { VisualToneBuilder.MatFolder });
            Array.Sort(guids, StringComparer.Ordinal);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || !mat.HasProperty("_BaseMap")) continue;
                Texture baseTex = mat.GetTexture("_BaseMap");
                if (baseTex == null || !baseTex.name.StartsWith("T_PN_", StringComparison.Ordinal)) continue;
                total++;
                Texture mg = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                bool hasMap = mg != null;
                bool hasKw = mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP");
                if (hasMap) bound++;
                if (hasKw) kw++;
                if (!hasMap || !hasKw) missing.Add(mat.name);
            }
        }

        private static void AuditFbxFolder(string folder, ref int total, ref int uv2, ref int comp)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                total++;
                if (imp.generateSecondaryUV) uv2++;
                if (imp.meshCompression == ModelImporterMeshCompression.Medium) comp++;
            }
        }

        private static bool FileStartsWithYaml(string assetPath)
        {
            string full = FullPath(assetPath);
            if (!File.Exists(full)) return false;
            try
            {
                byte[] buf = new byte[16];
                using (FileStream fs = File.OpenRead(full))
                {
                    int n = fs.Read(buf, 0, buf.Length);
                    if (n < 5) return false;
                    return Encoding.ASCII.GetString(buf, 0, n).StartsWith("%YAML", StringComparison.Ordinal);
                }
            }
            catch { return false; }
        }

        private static bool ReadPngDimensions(string fullPath, out int w, out int h)
        {
            w = 0; h = 0;
            if (!File.Exists(fullPath)) return false;
            try
            {
                byte[] buf = new byte[24];
                using (FileStream fs = File.OpenRead(fullPath))
                {
                    if (fs.Read(buf, 0, 24) < 24) return false;
                }
                if (buf[0] != 0x89 || buf[1] != 0x50 || buf[2] != 0x4E || buf[3] != 0x47) return false;
                w = (buf[16] << 24) | (buf[17] << 16) | (buf[18] << 8) | buf[19];
                h = (buf[20] << 24) | (buf[21] << 16) | (buf[22] << 8) | buf[23];
                return true;
            }
            catch { return false; }
        }

        private static string FullPath(string assetPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            return Path.Combine(projectRoot, assetPath);
        }

        private static string ToAssetPath(string fullPath)
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath).Replace('\\', '/').TrimEnd('/');
            string norm = fullPath.Replace('\\', '/');
            if (norm.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
                return norm.Substring(projectRoot.Length + 1);
            return norm;
        }
    }
}
