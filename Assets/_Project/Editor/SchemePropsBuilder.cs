// SchemePropsBuilder.cs - UNDERLORD Leap 1 (L3/L4): non-bud scheme prop import.
//
// Menu:  Underlord/Import Scheme Props   (-executeMethod Underlord.EditorTools.SchemePropsBuilder.Build)
// Also runs automatically at the start of SceneWiringBuilder.WireAshford / WireCityB (SchemePropsBuilder.EnsureImported)
// so the scheme stations can always instantiate their props.
//
// Inputs (Resources/Props/Schemes/): Prop_Scheme_CardTable.fbx (1,368 tris), Prop_Scheme_PackBin.fbx (492),
// Prop_Scheme_EnvelopeBox.fbx (276), Prop_Scheme_VapeRack.fbx (672), Prop_Scheme_VIPDoor.fbx (552) and
// scheme_props.json ({ "props": { key: { tris, bounds { x, y, z: [min, max] }, roles } }, "palette": { 20 Scheme_* hex } }).
//   FBX: single mesh, front +Z, origin at the footprint centre, feet at y = 0, material slots M_Scheme_<role>.
//
// What Build() does (idempotent):
//   1. AssetDatabase.Refresh(); GrowRoomManifestParser (line parser, same JSON shape as growroom.json).
//   2. 20 materials Art/Materials/Schemes/M_Scheme_<role>.mat (URP Lit, name == FBX slot): _BaseColor = palette hex;
//      _Smoothness by role (Felt 0.10, Velvet 0.12, Paper 0.15, WoodDark 0.15, Ink 0.15, Wood 0.18, Card 0.20, Rope 0.22,
//      PackRed/Blue/Gold 0.30, ChipRed/Blue/White 0.35, Glow 0.40, Foil 0.45 + metallic 0.4, Metal 0.45 + metallic 0.4,
//      PodPink/Teal/Purple 0.50, default 0.15). Scheme_Glow: _EMISSION keyword ON, _EmissionColor = #FF9A6A x 2.0 =
//      (2.0, 1.2, 0.84), EmissiveIsBlack cleared; every other role emission off.
//   3. Per FBX: ModelImporter (no animation / cameras / lights / blend shapes, not readable, mesh compression off,
//      normals Import, materialImportMode ImportViaMaterialDescription, bakeAxisConversion false, globalScale 1,
//      useFileScale true) + AddRemap(SourceAssetIdentifier(Material, "M_<role>"), mat) for the roles the FBX bytes really
//      contain (GrowRoomBuilder.FbxContainsSlot) + SaveAndReimport(). Verify: 1 renderer, every sharedMaterial is an
//      M_Scheme_* asset on URP Lit, bounds size == scheme_props.json extents +/-0.1 (Unity x = bounds.x, y = bounds.z
//      height, z = bounds.y depth) and |min.y| <= 0.05. Summary:
//      [SchemeProps] imported 5 props, 20 materials, 40 remaps; warnings=<W>.
//   (Dry scan of the real JSON + FBX bytes: 5 props, 20 palette roles, 40 listed roles = 40 M_<role> slots present.)
//
// Editor-only. Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent
// runs the chain (WireAshford / WireCityB import the props first).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>Leap 1: imports the 5 scheme props (Resources/Props/Schemes) into Art/Materials/Schemes + remapped prefabs.</summary>
    public static class SchemePropsBuilder
    {
        public const string PropsFolder = "Assets/_Project/Resources/Props/Schemes";
        public const string JsonPath = PropsFolder + "/scheme_props.json";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Schemes";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const float GlowEmissionScale = 2.0f; // Scheme_Glow #FF9A6A x 2.0 = (2.0, 1.2, 0.84)

        [MenuItem("Underlord/Import Scheme Props", false, 69)]
        public static void Build()
        {
            Import();
        }

        /// <summary>Imports the scheme props (idempotent) and returns key -> imported model asset (empty when the JSON or the
        /// URP Lit shader is missing; the caller logs a warning).</summary>
        public static Dictionary<string, GameObject> EnsureImported()
        {
            return Import();
        }

        private static Dictionary<string, GameObject> Import()
        {
            Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[SchemeProps] Exit Play Mode before importing the scheme props.");
                return models;
            }
            AssetDatabase.Refresh();
            int warnings = 0;
            string jsonPath = FullPath(JsonPath);
            if (!File.Exists(jsonPath)) { Debug.LogWarning("[SchemeProps] " + JsonPath + " not found - scheme props skipped"); return models; }
            GrowRoomManifest manifest = GrowRoomManifestParser.Parse(File.ReadAllText(jsonPath));
            if (manifest.Props.Count == 0 || manifest.Palette.Count == 0) { Debug.LogWarning("[SchemeProps] no props / palette parsed from " + JsonPath + " - scheme props skipped"); return models; }
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) { Debug.LogWarning("[SchemeProps] shader '" + LitShaderName + "' not found - scheme props skipped"); return models; }

            EnsureFolder(MaterialFolder);
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0;
            for (int i = 0; i < manifest.RoleOrder.Count; i++)
            {
                string role = manifest.RoleOrder[i];
                Material m = BuildMaterial(role, manifest.Palette[role], lit, ref created, ref updated, ref warnings);
                if (m != null) mats[role] = m;
            }
            Debug.Log("[SchemeProps] materials: " + mats.Count + " (" + created + " created, " + updated + " updated) under " + MaterialFolder);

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
                else warnings++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SchemeProps] imported " + ok + " props, " + mats.Count + " materials, " + remapsTotal + " remaps; warnings=" + warnings + (failed > 0 ? " (FAILED: " + failed + ")" : ""));
            return models;
        }

        private static float SmoothnessFor(string role)
        {
            switch (role)
            {
                case "Scheme_Felt": return 0.10f;
                case "Scheme_Velvet": return 0.12f;
                case "Scheme_Paper": return 0.15f;
                case "Scheme_WoodDark": return 0.15f;
                case "Scheme_Ink": return 0.15f;
                case "Scheme_Wood": return 0.18f;
                case "Scheme_Card": return 0.20f;
                case "Scheme_Rope": return 0.22f;
                case "Scheme_PackRed":
                case "Scheme_PackBlue":
                case "Scheme_PackGold": return 0.30f;
                case "Scheme_ChipRed":
                case "Scheme_ChipBlue":
                case "Scheme_ChipWhite": return 0.35f;
                case "Scheme_Glow": return 0.40f;
                case "Scheme_Foil":
                case "Scheme_Metal": return 0.45f;
                case "Scheme_PodPink":
                case "Scheme_PodTeal":
                case "Scheme_PodPurple": return 0.50f;
                default: return 0.15f;
            }
        }

        private static bool IsMetal(string role)
        {
            return role == "Scheme_Foil" || role == "Scheme_Metal";
        }

        private static Material BuildMaterial(string role, string hex, Shader lit, ref int created, ref int updated, ref int warnings)
        {
            string name = "M_" + role; // == the FBX slot name, e.g. M_Scheme_Felt
            string matPath = MaterialFolder + "/" + name + ".mat";
            Color color;
            if (!TryHex(hex, out color)) { color = Color.magenta; warnings++; Debug.LogWarning("[SchemeProps] " + role + ": bad palette colour '" + hex + "' - using magenta"); }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(lit); mat.name = name; AssetDatabase.CreateAsset(mat, matPath); created++; }
            else { if (mat.shader != lit) mat.shader = lit; updated++; }
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", SmoothnessFor(role));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", IsMetal(role) ? 0.4f : 0f);
            if (role == "Scheme_Glow")
            {
                // warm glow diffuser (#FF9A6A) x 2.0 = (2.0, 1.2, 0.84) HDR - blooms above the 1.1 threshold.
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(color.r * GlowEmissionScale, color.g * GlowEmissionScale, color.b * GlowEmissionScale, 1f));
                mat.globalIlluminationFlags = mat.globalIlluminationFlags & ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool ImportAndVerifyProp(GrowPropSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = PropsFolder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull)) { Debug.LogError("[SchemeProps] " + spec.Key + ": FBX not found at " + fbxPath + " - FAILED"); return false; }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[SchemeProps] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter) - FAILED"); return false; }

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
                    Debug.LogWarning("[SchemeProps] " + spec.Key + ": role '" + role + "' has no material definition - slot " + slot + " not remapped");
                    continue;
                }
                if (!GrowRoomBuilder.FbxContainsSlot(fbxBytes, slot)) continue; // only remap slots the FBX really contains
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                remaps++;
            }
            importer.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[SchemeProps] " + spec.Key + ": model failed to load after import - FAILED"); return false; }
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
                    bool nameOk = mat.name.StartsWith("M_Scheme_", StringComparison.Ordinal);
                    if (!litOk || !nameOk) bad.Add(mat.name + " [" + shaderName + "]");
                }
            }
            if (slots == 0) { ok = false; fail += " no material slots;"; }
            if (bad.Count > 0) { ok = false; fail += " bad materials: " + string.Join(", ", bad.ToArray()) + ";"; }
            if (hasBounds)
            {
                // scheme_props.json bounds are Blender-space: x width, y depth, z height -> Unity size (x, z, y).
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
                Debug.Log("[SchemeProps] " + spec.Key + ": OK " + boundsText + ", " + slots + " slot(s), " + remaps + " remap(s)");
                return true;
            }
            Debug.LogError("[SchemeProps] " + spec.Key + ": " + boundsText + ", " + slots + " slot(s) -> FAILED:" + fail);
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
