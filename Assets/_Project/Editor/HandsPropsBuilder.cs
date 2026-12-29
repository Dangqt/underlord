// HandsPropsBuilder.cs - UNDERLORD Hands props (Wave A): import of the 20 "hands loop" props (Resources/Props/Hands).
//
// Menu:  Underlord/Import Hands Props   (-executeMethod Underlord.EditorTools.HandsPropsBuilder.Build)
// Also runs automatically at the start of SceneWiringBuilder.WireAshford / WireCityB (HandsPropsBuilder.EnsureImported)
// so the Hands placement pass can always instantiate its props (same pattern as SchemePropsBuilder.EnsureImported).
//
// Inputs (Resources/Props/Hands/, Juno's set, docs/art/props/README.md "Hands loop set"): 20 FBX - Prop_Hands_GrowTent,
// ShroomChamber, ChemStation, LabOven, ShatterBench, SoakVat, Press; Prop_Item_Soda, Donut, FluMedicine, EnergyDrink, GasCan;
// Prop_Hands_TrashBag, TrashCollector, StashLocker, CashDrop, CaseBoard, NoticeBoard, RivalTable, Sedan - and
// hands_props.json ({ "props": { key: { key, tris, bounds { x, y, z: [min, max] }, roles } }, "palette": { 21 Hand_* hex } }).
//   FBX: single mesh, front +Z, origin at the footprint centre, feet at y = 0, material slots M_Hand_<role>.
//   Dry scan of the real JSON + FBX bytes (2026-12-28): 20 props, 21 palette roles (all used), 142 listed roles = 142
//   M_Hand_<role> slot tokens present in the FBX, no extra M_Hand_* token; bounds.z[0] = 0.0 for every prop.
//
// What Build() does (idempotent):
//   1. AssetDatabase.Refresh(); GrowRoomManifestParser (the line parser of growroom.json / scheme_props.json - the
//      hands_props.json indentation matches) -> GrowPropSpec list (order kept) + palette (RoleOrder + hex).
//   2. 21 materials Art/Materials/Hands/M_Hand_<role>.mat (URP Lit, name == FBX slot): _BaseColor = palette hex;
//      _Smoothness / _Metallic by role (HandMetal = Steel / DarkMetal / Chrome: 0.40 smoothness, 0.50 metallic;
//      glass / crystal / fluid: 0.60 smoothness, 0 metallic; canvas 0.12, paper 0.15, rubber / wood / dry 0.20,
//      substrate 0.15, plastic / painted colours (Red, Blue, Yellow, Green) 0.35, leaf / grid 0.30, amber / car paint
//      0.45; default 0.25). Emission is OFF on every role (plain PBR; Crystal / Fluid / Glass stay non-emissive).
//   3. Per FBX: ModelImporter (same settings as SchemePropsBuilder: no animation / cameras / lights / blend shapes,
//      not readable, mesh compression off, normals Import, materialImportMode ImportViaMaterialDescription,
//      bakeAxisConversion false, globalScale 1, useFileScale true) + AddRemap(SourceAssetIdentifier(Material,
//      "M_Hand_<role>"), mat) for the roles the FBX bytes really contain (GrowRoomBuilder.FbxContainsSlot, whole token)
//      + SaveAndReimport(). Verify: 1 renderer, every sharedMaterial is an M_Hand_* asset on URP Lit, bounds size ==
//      hands_props.json extents +/-0.1 (Unity x = bounds.x width, y = bounds.z height, z = bounds.y depth) and
//      |min.y| <= 0.05.
//      Logs: [HandsProps] materials: 21 (...) under Assets/_Project/Art/Materials/Hands; [HandsProps] <Key>: OK
//      size=(...) min=(...), N slot(s), R remap(s); summary [HandsProps] imported 20 props, 21 materials, 142 remaps;
//      warnings=<W>.
//
// Editor-only. Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent
// runs the chain (WireAshford / WireCityB import the props first, then place them under RuntimeRoot/Hands).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>Hands props (Wave A): imports the 20 props of Resources/Props/Hands into Art/Materials/Hands + remapped prefabs.</summary>
    public static class HandsPropsBuilder
    {
        public const string PropsFolder = "Assets/_Project/Resources/Props/Hands";
        public const string JsonPath = PropsFolder + "/hands_props.json";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Hands";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const float MetalSmoothness = 0.40f, MetalMetallic = 0.50f;
        public const float GlassSmoothness = 0.60f;

        [MenuItem("Underlord/Import Hands Props", false, 71)]
        public static void Build()
        {
            Import();
        }

        /// <summary>Imports the Hands props (idempotent) and returns key -> imported model asset (empty when the JSON or
        /// the URP Lit shader is missing; the caller logs a warning).</summary>
        public static Dictionary<string, GameObject> EnsureImported()
        {
            return Import();
        }

        private static Dictionary<string, GameObject> Import()
        {
            Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HandsProps] Exit Play Mode before importing the Hands props.");
                return models;
            }
            AssetDatabase.Refresh();
            int warnings = 0;
            string jsonPath = FullPath(JsonPath);
            if (!File.Exists(jsonPath)) { Debug.LogWarning("[HandsProps] " + JsonPath + " not found - Hands props skipped"); return models; }
            GrowRoomManifest manifest = GrowRoomManifestParser.Parse(File.ReadAllText(jsonPath));
            if (manifest.Props.Count == 0 || manifest.Palette.Count == 0) { Debug.LogWarning("[HandsProps] no props / palette parsed from " + JsonPath + " - Hands props skipped"); return models; }
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) { Debug.LogWarning("[HandsProps] shader '" + LitShaderName + "' not found - Hands props skipped"); return models; }

            EnsureFolder(MaterialFolder);
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0;
            for (int i = 0; i < manifest.RoleOrder.Count; i++)
            {
                string role = manifest.RoleOrder[i];
                Material m = BuildMaterial(role, manifest.Palette[role], lit, ref created, ref updated, ref warnings);
                if (m != null) mats[role] = m;
            }
            Debug.Log("[HandsProps] materials: " + mats.Count + " (" + created + " created, " + updated + " updated) under " + MaterialFolder);

            int ok = 0, failed = 0, remapsTotal = 0;
            for (int i = 0; i < manifest.Props.Count; i++)
            {
                GrowPropSpec spec = manifest.Props[i];
                int remaps;
                bool good = ImportAndVerifyProp(spec, mats, out remaps, ref warnings);
                remapsTotal += remaps;
                if (good) ok++; else failed++;
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + "/" + spec.Key + ".fbx");
                if (model != null) models[spec.Key] = model;
                else { warnings++; Debug.LogWarning("[HandsProps] " + spec.Key + ": model missing after import (" + PropsFolder + "/" + spec.Key + ".fbx)"); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[HandsProps] imported " + ok + " props, " + mats.Count + " materials, " + remapsTotal + " remaps; warnings=" + warnings + (failed > 0 ? " (FAILED: " + failed + ")" : ""));
            return models;
        }

        /// <summary>Smoothness by role: metals 0.40, glass / crystal / fluid 0.60, canvas / paper matte, painted / plastic 0.35.</summary>
        public static float SmoothnessFor(string role)
        {
            switch (role)
            {
                case "Hand_Steel":
                case "Hand_DarkMetal":
                case "Hand_Chrome": return MetalSmoothness;
                case "Hand_Glass":
                case "Hand_Crystal":
                case "Hand_Fluid": return GlassSmoothness;
                case "Hand_Canvas": return 0.12f;
                case "Hand_Paper":
                case "Hand_Substrate": return 0.15f;
                case "Hand_Rubber":
                case "Hand_Wood":
                case "Hand_Dry": return 0.20f;
                case "Hand_Leaf":
                case "Hand_Grid": return 0.30f;
                case "Hand_Plastic":
                case "Hand_Red":
                case "Hand_Blue":
                case "Hand_Yellow":
                case "Hand_Green": return 0.35f;
                case "Hand_Amber":
                case "Hand_CarPaint": return 0.45f;
                default: return 0.25f;
            }
        }

        /// <summary>Metallic by role: the three metals (Steel, DarkMetal, Chrome) are 0.5; everything else dielectric.</summary>
        public static bool IsMetal(string role)
        {
            return role == "Hand_Steel" || role == "Hand_DarkMetal" || role == "Hand_Chrome";
        }

        private static Material BuildMaterial(string role, string hex, Shader lit, ref int created, ref int updated, ref int warnings)
        {
            string name = "M_" + role; // == the FBX slot name, e.g. M_Hand_Steel
            string matPath = MaterialFolder + "/" + name + ".mat";
            Color color;
            if (!TryHex(hex, out color)) { color = Color.magenta; warnings++; Debug.LogWarning("[HandsProps] " + role + ": bad palette colour '" + hex + "' - using magenta"); }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(lit); mat.name = name; AssetDatabase.CreateAsset(mat, matPath); created++; }
            else { if (mat.shader != lit) mat.shader = lit; updated++; }
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", SmoothnessFor(role));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", IsMetal(role) ? MetalMetallic : 0f);
            // No emissive roles in the Hands palette (Crystal / Fluid / Glass stay plain PBR): emission always off.
            mat.DisableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool ImportAndVerifyProp(GrowPropSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = PropsFolder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull)) { Debug.LogError("[HandsProps] " + spec.Key + ": FBX not found at " + fbxPath + " - FAILED"); return false; }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[HandsProps] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter) - FAILED"); return false; }

            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.generateSecondaryUV = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.bakeAxisConversion = false; // FBX already carries the baked axis conversion (front +Z, feet at y = 0)
            importer.globalScale = 1f;
            importer.useFileScale = true;

            byte[] fbxBytes = File.ReadAllBytes(fbxFull);
            for (int i = 0; i < spec.Roles.Count; i++)
            {
                string role = spec.Roles[i];
                string slot = "M_" + role;
                Material mat;
                if (!mats.TryGetValue(role, out mat) || mat == null)
                {
                    warnings++;
                    Debug.LogWarning("[HandsProps] " + spec.Key + ": role '" + role + "' has no material definition - slot " + slot + " not remapped");
                    continue;
                }
                if (!GrowRoomBuilder.FbxContainsSlot(fbxBytes, slot))
                {
                    warnings++;
                    Debug.LogWarning("[HandsProps] " + spec.Key + ": FBX has no '" + slot + "' material slot token - listed in hands_props.json roles but not remapped");
                    continue;
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                remaps++;
            }
            importer.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[HandsProps] " + spec.Key + ": model failed to load after import - FAILED"); return false; }
            bool ok = true;
            string fail = "", boundsText = "(no bounds)";
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length != 1) { ok = false; fail += " renderers=" + renderers.Length + " (expected 1);"; }
            int slots = 0;
            List<string> bad = new List<string>();
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null) continue;
                if (!hasBounds) { bounds = rend.bounds; hasBounds = true; } else bounds.Encapsulate(rend.bounds);
                Material[] sm = rend.sharedMaterials;
                for (int m = 0; m < sm.Length; m++)
                {
                    Material mat = sm[m];
                    if (mat == null) { ok = false; fail += " null material slot;"; continue; }
                    slots++;
                    string shaderName = mat.shader != null ? mat.shader.name : "(no shader)";
                    bool litOk = shaderName == LitShaderName;
                    bool nameOk = mat.name.StartsWith("M_Hand_", StringComparison.Ordinal);
                    if (!litOk || !nameOk) bad.Add(mat.name + " [" + shaderName + "]");
                }
            }
            if (slots == 0) { ok = false; fail += " no material slots;"; }
            if (bad.Count > 0) { ok = false; fail += " bad materials: " + string.Join(", ", bad.ToArray()) + ";"; }
            if (hasBounds)
            {
                // hands_props.json bounds are Blender-space: x width, y depth, z height -> Unity size (x, z, y).
                Vector3 size = bounds.size, min = bounds.min;
                boundsText = "size=(" + size.x.ToString("F3") + ", " + size.y.ToString("F3") + ", " + size.z.ToString("F3") + ") min=(" + min.x.ToString("F3") + ", " + min.y.ToString("F3") + ", " + min.z.ToString("F3") + ")";
                if (Mathf.Abs(size.x - spec.SizeX) > 0.1f) { ok = false; fail += " size.x " + size.x.ToString("F3") + " != " + spec.SizeX.ToString("F3") + ";"; }
                if (Mathf.Abs(size.y - spec.SizeZ) > 0.1f) { ok = false; fail += " size.y " + size.y.ToString("F3") + " != " + spec.SizeZ.ToString("F3") + ";"; }
                if (Mathf.Abs(size.z - spec.SizeY) > 0.1f) { ok = false; fail += " size.z " + size.z.ToString("F3") + " != " + spec.SizeY.ToString("F3") + ";"; }
                if (Mathf.Abs(min.y) > 0.05f) { ok = false; fail += " min.y " + min.y.ToString("F3") + " (expected ~0);"; }
            }
            else { ok = false; fail += " no renderer bounds;"; }
            if (ok)
            {
                Debug.Log("[HandsProps] " + spec.Key + ": OK " + boundsText + ", " + slots + " slot(s), " + remaps + " remap(s)");
                return true;
            }
            Debug.LogError("[HandsProps] " + spec.Key + ": " + boundsText + ", " + slots + " slot(s) -> FAILED:" + fail);
            return false;
        }

        private static bool TryHex(string hex, out Color color)
        {
            color = Color.magenta;
            if (string.IsNullOrEmpty(hex)) return false;
            string h = hex.Trim();
            if (h.StartsWith("#")) h = h.Substring(1);
            if (h.Length != 6) return false;
            int r, g, b;
            if (!int.TryParse(h.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)) return false;
            if (!int.TryParse(h.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)) return false;
            if (!int.TryParse(h.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)) return false;
            color = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return true;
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
