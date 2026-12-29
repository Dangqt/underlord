// HouseImportBuilder.cs - UNDERLORD T-065: 64 Blender houses -> shared URP Lit materials -> ModelImporter remaps.
//
// Menu:  Underlord/Import Houses        (-executeMethod Underlord.EditorTools.HouseImportBuilder.Build)
// Then:  Underlord/Place House District (-executeMethod Underlord.EditorTools.HouseDistrictBuilder.Place)
//
// Inputs (authored in Blender, copied into Unity):
//   Assets/_Project/Resources/Buildings/Houses/House_01.fbx .. House_64.fbx   single-mesh FBX, baked axis conversion
//       (root rotation (0,0,0), Y-up, front = +Z, origin at the centre of the main footprint, feet at y = 0, metres);
//       material slots named M_<role> (32 roles used across the set).
//   Assets/_Project/Resources/Buildings/houses.json               64 entries: footprint, main_footprint, height, tris,
//                                                                 bounds{x,y,z}, roles[]
//   Assets/_Project/Resources/Buildings/house-materials.json      34 roles { hex, lineage, emissive, smoothness }
//
// What Build() does (idempotent; re-run when an FBX / either JSON changes):
//   1. AssetDatabase.Refresh() so new files are imported before the builder reads them.
//   2. Line-based parsers (JsonUtility cannot read object maps keyed by name): HouseMaterialParser.ParseMaterials /
//      ParseHouses -> HouseMaterialDef { Role, Hex, Lineage, Emissive, Smoothness } and HouseSpec { Key, FootprintW/D,
//      MainW/D, Height, Tris, MinX/MaxX, MinZ/MaxZ, Roles } (Unity Z extents = [-bounds.y[1], -bounds.y[0]]).
//   3. Shared materials in Assets/_Project/Art/Materials/Houses/: M_House_<role>.mat (34) - URP Lit, _BaseColor from
//      hex (sRGB), _Smoothness from JSON, _Metallic 0.35 for Metal / Metal_Dark else 0. Glass_Lit: _EMISSION keyword
//      ON + _EmissionColor = hex colour x 2.2 (warm window glow; the dusk bloom picks it up). Glass_Dark stays dark
//      blue-grey, smoothness 0.45, no emission. Existing assets are updated in place.
//   4. Per FBX, ModelImporter: importAnimation false, animationType None, importCameras / importLights /
//      importBlendShapes false, isReadable false, meshCompression Off, importNormals Import,
//      materialImportMode ImportViaMaterialDescription, bakeAxisConversion false, globalScale 1, useFileScale true;
//      AddRemap(SourceAssetIdentifier(Material, "M_<role>"), mat) for every role of houses.json that the FBX bytes
//      really contain (FbxContainsSlot, whole token; the token scan matches the listed roles 1:1); SaveAndReimport().
//   5. Verify pass per house: 1 renderer, every sharedMaterial is an M_House_<role> asset on
//      "Universal Render Pipeline/Lit" (errors otherwise), bounds: size.y = height +/-0.15, |min.y| <= 0.05,
//      size.x = (bounds.x extent) +/-0.15, size.z = (bounds.y extent) +/-0.15. Failures -> "[HouseImportBuilder]
//      <key>: ... FAILED"; progress line every 8 houses; summary:
//      [HouseImportBuilder] imported 64 houses, 34 materials, 723 remaps; warnings=<W>   (+ a tris total line).
//
// Editor-only. UnityEditor + UnityEngine (+ Shader.Find), System.IO / Regex. Compiled against the real Unity
// 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent runs the batch.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>One shared house material role from house-materials.json (pure data).</summary>
    public sealed class HouseMaterialDef
    {
        public string Role = "";
        public string Hex = "#FF00FF";
        public string Lineage = "";
        public bool Emissive;
        public float Smoothness = 0.12f;
    }

    /// <summary>One house from houses.json (pure data: System types only).</summary>
    public sealed class HouseSpec
    {
        public string Key = "";
        public float FootprintW, FootprintD;   // footprint [x, y]: full width (X) and depth (Z incl. porch / garage)
        public float MainW, MainD;             // main_footprint [w, d]: the collider body
        public float Height;
        public int Tris;
        public float MinX, MaxX;               // Unity X extents relative to the origin (bounds.x)
        public float MinZ, MaxZ;               // Unity Z extents relative to the origin: [-bounds.y[1], -bounds.y[0]] (front = +Z)
        public readonly List<string> Roles = new List<string>();
        public float SizeX { get { return MaxX - MinX; } }
        public float SizeZ { get { return MaxZ - MinZ; } }
    }

    /// <summary>
    /// Line-based parsers for Resources/Buildings/house-materials.json ("materials": { role: { hex, lineage,
    /// emissive, smoothness } }) and houses.json (indent-2 JSON: one block per house key with footprint,
    /// main_footprint, height, tris, bounds { x, y, z } arrays and roles []). Tolerates whitespace / key order.
    /// </summary>
    public static class HouseMaterialParser
    {
        static readonly Regex QuoteColonBrace = new Regex(@"^\s*""([A-Za-z0-9_]+)""\s*:\s*\{\s*$");
        static readonly Regex ObjectLine = new Regex(@"^\s*""materials""\s*:\s*\{\s*$");
        static readonly Regex StrField = new Regex(@"^\s*""(hex|lineage)""\s*:\s*""([^""]*)""\s*,?\s*$");
        static readonly Regex BoolField = new Regex(@"^\s*""emissive""\s*:\s*(true|false)\s*,?\s*$");
        static readonly Regex FloatField = new Regex(@"^\s*""smoothness""\s*:\s*([-+0-9.eE]+)\s*,?\s*$");

        public static List<HouseMaterialDef> ParseMaterials(string json)
        {
            List<HouseMaterialDef> list = new List<HouseMaterialDef>();
            if (string.IsNullOrEmpty(json)) return list;
            string[] lines = json.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inMaterials = false;
            HouseMaterialDef cur = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (cur == null)
                {
                    if (!inMaterials)
                    {
                        if (ObjectLine.IsMatch(line)) inMaterials = true;
                        continue;
                    }
                    if (trimmed.StartsWith("}")) { inMaterials = false; continue; } // end of "materials"
                    Match m = QuoteColonBrace.Match(line);
                    if (!m.Success) continue;
                    cur = new HouseMaterialDef { Role = m.Groups[1].Value };
                    list.Add(cur);
                    continue;
                }
                if (trimmed.StartsWith("}")) { cur = null; continue; }
                Match s = StrField.Match(line);
                if (s.Success)
                {
                    if (s.Groups[1].Value == "hex") cur.Hex = s.Groups[2].Value; else cur.Lineage = s.Groups[2].Value;
                    continue;
                }
                Match b = BoolField.Match(line);
                if (b.Success) { cur.Emissive = b.Groups[1].Value == "true"; continue; }
                Match f = FloatField.Match(line);
                if (f.Success)
                {
                    float v;
                    if (float.TryParse(f.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) cur.Smoothness = v;
                }
            }
            return list;
        }

        static readonly Regex Quoted = new Regex(@"""([^""]*)""");
        static readonly Regex HeightLine = new Regex(@"^\s*""height""\s*:\s*([-+0-9.eE]+)");
        static readonly Regex TrisLine = new Regex(@"^\s*""tris""\s*:\s*([-+0-9]+)");

        public static List<HouseSpec> ParseHouses(string json)
        {
            List<HouseSpec> list = new List<HouseSpec>();
            if (string.IsNullOrEmpty(json)) return list;
            string[] lines = json.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            HouseSpec cur = null;
            string array = null; // footprint | main_footprint | roles | bounds_x | bounds_y | bounds_z
            List<float> nums = null;
            bool inBounds = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;

                if (cur == null)
                {
                    Match k = QuoteColonBrace.Match(line);
                    if (!k.Success || indent > 2) continue;
                    cur = new HouseSpec { Key = k.Groups[1].Value };
                    list.Add(cur);
                    array = null; nums = null; inBounds = false;
                    continue;
                }

                if (array != null)
                {
                    if (trimmed.StartsWith("]"))
                    {
                        FlushArray(cur, array, nums);
                        array = null; nums = null;
                        continue;
                    }
                    if (array == "roles")
                    {
                        Match q = Quoted.Match(line);
                        if (q.Success) cur.Roles.Add(q.Groups[1].Value);
                    }
                    else
                    {
                        float v;
                        string tok = trimmed.TrimEnd(',');
                        if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) nums.Add(v);
                    }
                    continue;
                }

                if (trimmed.StartsWith("}"))
                {
                    if (indent <= 2) { cur = null; inBounds = false; } // closes the house block (bounds blocks close deeper)
                    continue;
                }

                if (indent == 4)
                {
                    if (trimmed.StartsWith("\"footprint\"")) { array = "footprint"; nums = new List<float>(); continue; }
                    if (trimmed.StartsWith("\"main_footprint\"")) { array = "main_footprint"; nums = new List<float>(); continue; }
                    if (trimmed.StartsWith("\"roles\"")) { array = "roles"; continue; }
                    if (trimmed.StartsWith("\"bounds\"")) { inBounds = true; continue; }
                    Match h = HeightLine.Match(line);
                    if (h.Success) { float.TryParse(h.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out cur.Height); continue; }
                    Match t = TrisLine.Match(line);
                    if (t.Success) { int.TryParse(t.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out cur.Tris); continue; }
                }
                else if (indent == 6 && inBounds)
                {
                    if (trimmed.StartsWith("\"x\"")) { array = "bounds_x"; nums = new List<float>(); continue; }
                    if (trimmed.StartsWith("\"y\"")) { array = "bounds_y"; nums = new List<float>(); continue; }
                    if (trimmed.StartsWith("\"z\"")) { array = "bounds_z"; nums = new List<float>(); continue; }
                }
            }
            return list;
        }

        private static void FlushArray(HouseSpec cur, string array, List<float> nums)
        {
            if (nums == null) return;
            if (array == "footprint" && nums.Count >= 2) { cur.FootprintW = nums[0]; cur.FootprintD = nums[1]; }
            else if (array == "main_footprint" && nums.Count >= 2) { cur.MainW = nums[0]; cur.MainD = nums[1]; }
            else if (array == "bounds_x" && nums.Count >= 2) { cur.MinX = nums[0]; cur.MaxX = nums[1]; }
            else if (array == "bounds_y" && nums.Count >= 2)
            {
                // Blender y -> Unity z with the front on +Z (baked axis conversion): z in [-y1, -y0].
                cur.MinZ = -nums[1];
                cur.MaxZ = -nums[0];
            }
        }
    }

    /// <summary>T-065: imports House_01..64 (Resources/Buildings/Houses), builds M_House_&lt;role&gt;.mat and remaps the slots.</summary>
    public static class HouseImportBuilder
    {
        public const string Folder = "Assets/_Project/Resources/Buildings";
        public const string HousesFolder = Folder + "/Houses";
        public const string MaterialsJsonPath = Folder + "/house-materials.json";
        public const string HousesJsonPath = Folder + "/houses.json";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Houses";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const float GlassLitEmission = 2.2f;   // x the Glass_Lit hex colour -> warm window glow at dusk
        public const float MetalMetallic = 0.35f;     // Metal, Metal_Dark
        public const float SizeTolerance = 0.15f;
        public const float FeetTolerance = 0.05f;

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Import Houses", false, 64)]
        public static void Build()
        {
            int warnings = 0;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HouseImportBuilder] Exit Play Mode before importing houses.");
                return;
            }
            AssetDatabase.Refresh(); // new FBX / JSON are imported before the builder reads them

            string matJsonPath = FullPath(MaterialsJsonPath);
            string houseJsonPath = FullPath(HousesJsonPath);
            if (!File.Exists(matJsonPath)) { Debug.LogError("[HouseImportBuilder] not found: " + MaterialsJsonPath + " - nothing imported."); return; }
            if (!File.Exists(houseJsonPath)) { Debug.LogError("[HouseImportBuilder] not found: " + HousesJsonPath + " - nothing imported."); return; }

            List<HouseMaterialDef> defs = HouseMaterialParser.ParseMaterials(File.ReadAllText(matJsonPath));
            List<HouseSpec> houses = HouseMaterialParser.ParseHouses(File.ReadAllText(houseJsonPath));
            if (defs.Count == 0) { Debug.LogError("[HouseImportBuilder] no material roles parsed from " + MaterialsJsonPath); return; }
            if (houses.Count == 0) { Debug.LogError("[HouseImportBuilder] no house blocks parsed from " + HousesJsonPath); return; }

            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) { Debug.LogError("[HouseImportBuilder] shader '" + LitShaderName + "' not found (URP packages missing?) - nothing imported."); return; }

            EnsureFolder(MaterialFolder);

            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0;
            for (int i = 0; i < defs.Count; i++)
            {
                Material m = BuildMaterial(defs[i], lit, ref created, ref updated, ref warnings);
                if (m != null) mats[defs[i].Role] = m;
            }
            Debug.Log("[HouseImportBuilder] materials: " + mats.Count + " (" + created + " created, " + updated + " updated) under " + MaterialFolder);

            int ok = 0, failed = 0, remapsTotal = 0, trisTotal = 0;
            for (int i = 0; i < houses.Count; i++)
            {
                HouseSpec h = houses[i];
                trisTotal += h.Tris;
                int remaps;
                bool good = ImportAndVerifyHouse(h, mats, out remaps, ref warnings);
                remapsTotal += remaps;
                if (good) ok++; else failed++;
                if ((i + 1) % 8 == 0 || i == houses.Count - 1)
                {
                    Debug.Log("[HouseImportBuilder] progress: " + (i + 1) + "/" + houses.Count + " houses processed (" + ok + " OK, " + failed + " failed, last " + h.Key + ")");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[HouseImportBuilder] tris total " + trisTotal + " across " + houses.Count + " houses");
            Debug.Log("[HouseImportBuilder] imported " + ok + " houses, " + mats.Count + " materials, " + remapsTotal + " remaps; warnings=" + warnings);
        }

        // =====================================================================================================
        //  MATERIALS
        // =====================================================================================================
        private static Material BuildMaterial(HouseMaterialDef def, Shader lit, ref int created, ref int updated, ref int warnings)
        {
            string name = "M_House_" + def.Role;
            string matPath = MaterialFolder + "/" + name + ".mat";
            Color color;
            if (!TryHex(def.Hex, out color))
            {
                color = Color.magenta;
                warnings++;
                Debug.LogWarning("[HouseImportBuilder] " + def.Role + ": bad palette colour '" + def.Hex + "' - using magenta");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit); // URP Lit
                mat.name = name;
                AssetDatabase.CreateAsset(mat, matPath);
                created++;
            }
            else
            {
                if (mat.shader != lit) mat.shader = lit;
                updated++;
            }
            mat.name = name;

            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", def.Smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", (def.Role == "Metal" || def.Role == "Metal_Dark") ? MetalMetallic : 0f);

            if (def.Emissive)
            {
                // Glass_Lit: warm window glow - _EMISSION keyword ON, _EmissionColor = colour x 2.2 (HDR, bloom picks it up).
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(color.r * GlassLitEmission, color.g * GlassLitEmission, color.b * GlassLitEmission, 1f));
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

        // =====================================================================================================
        //  MODEL IMPORT + VERIFICATION
        // =====================================================================================================
        private static bool ImportAndVerifyHouse(HouseSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = HousesFolder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull)) { Debug.LogError("[HouseImportBuilder] " + spec.Key + ": FBX not found at " + fbxPath + " - FAILED"); return false; }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[HouseImportBuilder] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter) - FAILED"); return false; }

            // ---- import settings: static mesh, no animation / cameras / lights, baked axis conversion kept (front +Z) ----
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
            importer.bakeAxisConversion = false; // the FBX already carries the axis conversion
            importer.globalScale = 1f;
            importer.useFileScale = true;

            // ---- remap only the M_<role> slots the FBX really contains ----
            byte[] fbxBytes = File.ReadAllBytes(fbxFull);
            for (int i = 0; i < spec.Roles.Count; i++)
            {
                string role = spec.Roles[i];
                string slot = "M_" + role;
                Material mat;
                if (!mats.TryGetValue(role, out mat) || mat == null)
                {
                    warnings++;
                    Debug.LogWarning("[HouseImportBuilder] " + spec.Key + ": role '" + role + "' has no material definition - slot " + slot + " not remapped");
                    continue;
                }
                if (!FbxContainsSlot(fbxBytes, slot)) continue;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                remaps++;
            }
            importer.SaveAndReimport();

            // ---- verification on the imported asset ----
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[HouseImportBuilder] " + spec.Key + ": model failed to load after import - FAILED"); return false; }

            bool ok = true;
            string fail = "";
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
                if (!hasBounds) { bounds = rend.bounds; hasBounds = true; }
                else bounds.Encapsulate(rend.bounds);
                Material[] sm = rend.sharedMaterials;
                for (int m = 0; m < sm.Length; m++)
                {
                    Material mat = sm[m];
                    if (mat == null) { ok = false; fail += " null material slot;"; continue; }
                    slots++;
                    string shaderName = mat.shader != null ? mat.shader.name : "(no shader)";
                    bool litOk = mat.shader != null && shaderName == LitShaderName;
                    bool nameOk = mat.name.StartsWith("M_House_", StringComparison.Ordinal);
                    if (!litOk || !nameOk) bad.Add(mat.name + " [" + shaderName + "]");
                }
            }
            if (slots == 0) { ok = false; fail += " no material slots;"; }
            if (bad.Count > 0) { ok = false; fail += " bad materials: " + string.Join(", ", bad.ToArray()) + ";"; }

            string boundsText = "(no bounds)";
            if (hasBounds)
            {
                Vector3 size = bounds.size, min = bounds.min, max = bounds.max;
                boundsText = "size=(" + size.x.ToString("F3") + ", " + size.y.ToString("F3") + ", " + size.z.ToString("F3") + ") min=(" + min.x.ToString("F3") + ", " + min.y.ToString("F3") + ", " + min.z.ToString("F3") + ") max=(" + max.x.ToString("F3") + ", " + max.y.ToString("F3") + ", " + max.z.ToString("F3") + ")";
                if (Mathf.Abs(size.y - spec.Height) > SizeTolerance) { ok = false; fail += " height " + size.y.ToString("F3") + " != " + spec.Height.ToString("F2") + ";"; }
                if (Mathf.Abs(min.y) > FeetTolerance) { ok = false; fail += " min.y " + min.y.ToString("F3") + " (expected ~0);"; }
                if (Mathf.Abs(size.x - spec.SizeX) > SizeTolerance) { ok = false; fail += " size.x " + size.x.ToString("F3") + " != " + spec.SizeX.ToString("F2") + ";"; }
                if (Mathf.Abs(size.z - spec.SizeZ) > SizeTolerance) { ok = false; fail += " size.z " + size.z.ToString("F3") + " != " + spec.SizeZ.ToString("F2") + ";"; }
            }
            else
            {
                ok = false;
                fail += " no renderer bounds;";
            }

            if (ok) return true;
            Debug.LogError("[HouseImportBuilder] " + spec.Key + ": " + boundsText + ", " + slots + " slot(s) -> FAILED:" + fail);
            return false;
        }

        /// <summary>True when the FBX bytes contain the material slot name as a whole token (M_Siding_0 does not match M_Siding_04).</summary>
        private static bool FbxContainsSlot(byte[] fbx, string slot)
        {
            if (fbx == null || string.IsNullOrEmpty(slot)) return false;
            byte[] pat = Encoding.ASCII.GetBytes(slot);
            int n = pat.Length;
            if (fbx.Length < n) return false;
            for (int i = 0; i <= fbx.Length - n; i++)
            {
                int j = 0;
                while (j < n && fbx[i + j] == pat[j]) j++;
                if (j != n) continue;
                int after = i + n;
                if (after < fbx.Length)
                {
                    byte c = fbx[after];
                    bool ident = (c >= (byte)'A' && c <= (byte)'Z') || (c >= (byte)'a' && c <= (byte)'z') || (c >= (byte)'0' && c <= (byte)'9') || c == (byte)'_';
                    if (ident) continue;
                }
                return true;
            }
            return false;
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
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
