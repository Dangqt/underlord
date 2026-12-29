// CharacterImportBuilder.cs - UNDERLORD T-055: Blender character FBX -> URP Lit materials -> ModelImporter remaps.
//
// Menu:  Underlord/Import Character Models      (-executeMethod Underlord.EditorTools.CharacterImportBuilder.Build)
//
// Inputs (Blender 4.5 sources: docs/art/characters/blender/; FBX + JSON copied into Unity by the main agent):
//   Assets/_Project/Resources/Characters/<Key>.fbx                 Player, Darlene, Randy, Shopkeeper, Cop, CustomerA, CustomerB,
//                                                                  Botanist (Rosa, L2-07) + 36 Char_<id> models: the 20 playable
//                                                                  mains (build_playables.py PLAYABLE_SPECS, story-bible.md §5)
//                                                                  and the 16 NPC bond side characters (BOND_SPECS, §6)
//   Assets/_Project/Resources/Characters/character-models.json     per key: height, palette {role: #RRGGBB}, textures {role: file}
//   Assets/_Project/Art/Textures/T_Char_FlannelPlaid.png           512 px tileable plaid (Darlene "top" slot)
// FBX hierarchy: root <Key> (body mesh on the root) -> child "Head" (mesh, origin at the neck pivot); walking characters
// add split limb renderers listed under "parts" in the JSON (T-075: Darlene LegL + LegR = 4 renderers; Cop, CustomerA,
// CustomerB, Botanist LegL + LegR + ArmL + ArmR = 6; Player, Randy, Shopkeeper stay at 2). The FBX is
// already Y-up, front +Z, feet at y = 0, metres (Blender export: axis_forward='-Z', axis_up='Y',
// bake_space_transform=False, apply_scale_options='FBX_SCALE_ALL'), so bakeAxisConversion stays OFF.
//
// What Build() does (idempotent; re-run whenever an FBX / character-models.json / the plaid texture changes):
//   1. AssetDatabase.Refresh() so new files are imported before the builder looks at them.
//   2. Parse character-models.json with a small line-based parser (JsonUtility has no dictionary support).
//   3. Texture T_Char_FlannelPlaid.png: Default, sRGB, Repeat, Bilinear, mipmaps on, max size 512, compressed.
//   4. Materials Assets/_Project/Art/Materials/Characters/M_<Key>_<role>.mat (URP Lit): _BaseColor = palette hex
//      (sRGB values), role-based _Smoothness / _Metallic. Textured roles (Darlene top) get _BaseMap = the plaid
//      texture and _BaseColor = white (no keyword needed for _BaseMap in URP Lit).
//   5. ModelImporter per FBX: no animation / cameras / lights / blend shapes, not readable, mesh compression off,
//      normals imported, no tangents, materialImportMode ImportViaMaterialDescription, materialLocation External,
//      bakeAxisConversion off, useFileScale true, globalScale 1. AddRemap(M_<role>) for the slots the FBX really
//      uses (scanned from the FBX bytes); palette roles the model does not use are removed from the external map.
//      Then importer.SaveAndReimport().
//   6. Verify pass on the imported assets: renderers (root body + Head required; extra renderers only when named
//      LegL / LegR / ArmL / ArmR, count checked against 2 + parts.Count in the JSON), material names + shader on every
//      renderer (must be "Universal Render Pipeline/Lit" and M_<Key>_<role>), Head child + its localPosition, combined
//      renderer bounds (height vs the JSON height +/-0.15, feet at y ~ 0, width / depth sanity), Darlene plaid _BaseMap.
//      Problems -> Debug.LogError, else Debug.Log (per-model line: "N renderers (root + Head + [limbs])"); final line:
//      [CharacterImportBuilder] imported 44 models, 589 materials, 582 remaps; warnings=<W> (the 8 NPC models: 134 roles,
//      127 FBX slots; the 36 Char_* static models: 455 roles, 455 slots, 2 renderers each — 20 playables + 16 bonds).
//      Before the Char_* batch the line was "imported 8 models, 134 materials, 127 remaps".
//
// Runtime side (Theo T-054): CharacterModelLibrary loads Resources.Load<GameObject>("Characters/<Key>").
// Editor-only. UnityEditor + UnityEngine (+ Shader.Find("Universal Render Pipeline/Lit")), System.IO / Regex.
// Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent runs
// the batch and feeds the [CharacterImportBuilder] lines back.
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
    /// <summary>One character model from character-models.json (pure data: System types only, no UnityEngine).</summary>
    public sealed class CharacterModelSpec
    {
        public string Key = "";
        public float Height;
        public readonly List<string> Roles = new List<string>();                       // palette roles in file order
        public readonly Dictionary<string, string> Palette = new Dictionary<string, string>(); // role -> "#RRGGBB"
        public readonly Dictionary<string, string> Textures = new Dictionary<string, string>(); // role -> file name
        public readonly List<string> Parts = new List<string>();   // split limb child names from "parts" (LegL, LegR, ArmL, ArmR)
    }

    /// <summary>
    /// Line-based parser for Resources/Characters/character-models.json (indent = 2 JSON). Tolerates arbitrary
    /// whitespace and key order: a top-level "Key": { ... } block, inside it the "palette": { "role": "#HEX" } and
    /// "textures": { "role": "file.png" } objects, the "parts": [ { "name": "LegL", "tris": N }, ... ] array (names only)
    /// (other objects such as "bounds" are skipped) and "height": N.
    /// </summary>
    public static class CharacterModelSpecParser
    {
        static readonly Regex KeyLine = new Regex(@"^\s*""([A-Za-z0-9_]+)""\s*:\s*\{\s*$");
        static readonly Regex SectionLine = new Regex(@"^\s*""(palette|textures)""\s*:\s*\{\s*$");
        static readonly Regex PairLine = new Regex(@"^\s*""([A-Za-z0-9_]+)""\s*:\s*""([^""]*)""\s*,?\s*$");
        static readonly Regex HeightLine = new Regex(@"^\s*""height""\s*:\s*([-+0-9.eE]+)");
        static readonly Regex PartsStart = new Regex(@"^\s*""parts""\s*:\s*\[\s*$");
        static readonly Regex PartsEmpty = new Regex(@"^\s*""parts""\s*:\s*\[\s*\]\s*,?\s*$");
        static readonly Regex NameLine = new Regex(@"^\s*""name""\s*:\s*""([^""]*)""\s*,?\s*$");

        public static List<CharacterModelSpec> Parse(string json)
        {
            List<CharacterModelSpec> specs = new List<CharacterModelSpec>();
            if (string.IsNullOrEmpty(json)) return specs;
            string[] lines = json.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            CharacterModelSpec current = null;
            string section = null; // "palette" | "textures" | null
            bool inParts = false;  // inside "parts": [ { "name": ... }, ... ]

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int indent = 0;
                while (indent < line.Length && (line[indent] == ' ' || line[indent] == '\t')) indent++;
                string trimmed = line.Substring(indent);

                if (current == null)
                {
                    Match k = KeyLine.Match(line);
                    if (!k.Success) continue;
                    string name = k.Groups[1].Value;
                    if (name == "palette" || name == "textures" || name == "bounds") continue;
                    current = new CharacterModelSpec { Key = name };
                    specs.Add(current);
                    section = null;
                    inParts = false;
                    continue;
                }

                if (inParts)
                {
                    if (trimmed.StartsWith("]")) { inParts = false; continue; }
                    Match nm = NameLine.Match(line);
                    if (nm.Success && nm.Groups[1].Value.Length > 0) current.Parts.Add(nm.Groups[1].Value);
                    continue;
                }

                if (section != null)
                {
                    if (trimmed.StartsWith("}")) { section = null; continue; } // end of palette / textures (also skips nested braces)
                    Match p = PairLine.Match(line);
                    if (!p.Success) continue;
                    string role = p.Groups[1].Value;
                    string value = p.Groups[2].Value;
                    if (section == "palette")
                    {
                        if (current.Palette.ContainsKey(role)) continue;
                        current.Palette[role] = value;
                        current.Roles.Add(role);
                    }
                    else
                    {
                        current.Textures[role] = value;
                    }
                    continue;
                }

                // spec level (section == null)
                if (trimmed.StartsWith("}"))
                {
                    if (indent <= 2) { current = null; continue; } // closes the key block
                    continue; // closes a nested object such as "bounds"
                }
                if (PartsEmpty.IsMatch(line)) continue;
                if (PartsStart.IsMatch(line)) { inParts = true; continue; }
                Match s = SectionLine.Match(line);
                if (s.Success) { section = s.Groups[1].Value; continue; }
                Match h = HeightLine.Match(line);
                if (h.Success)
                {
                    float f;
                    if (float.TryParse(h.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) current.Height = f;
                }
            }
            return specs;
        }
    }

    /// <summary>
    /// T-055: imports the Blender character FBX in Resources/Characters (8 NPC / preset models incl. Botanist / Rosa
    /// + 36 Char_* playable mains and NPC bonds), creates/updates their URP Lit
    /// materials (M_&lt;Key&gt;_&lt;role&gt;.mat) and remaps the FBX material slots onto them.
    /// </summary>
    public static class CharacterImportBuilder
    {
        public const string Folder = "Assets/_Project/Resources/Characters";
        public const string ManifestPath = Folder + "/character-models.json";
        public const string TextureFolder = "Assets/_Project/Art/Textures";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Characters";
        public const string SharedMaterialFolder = MaterialFolder + "/Shared";

        // Shared-material consolidation (Wave 5 — Sal Plan B', docs/design/character-material-consolidation.md):
        //   - 8 MPB-painted palette roles -> Shared/M_CharShared_<role>.mat (deterministic mode hex, _Color == _BaseColor)
        //   - 78 fixed-role signatures -> Shared/M_CharShared_<hex>s<sm>_<role>.mat (zero fixed-colour visual delta)
        //   - Textured roles (Darlene.top) -> M_<Key>_<role>.mat (plaid _BaseMap, _BaseColor = white)
        //   - 0 unbound orphan mats (only slots present in FBX bytes are built/kept) -> 86 Shared + 1 textured = 87 mats.
        public static bool EnableSharedCustomerProof = true;

        private static readonly Dictionary<string, string> PaletteRoleDefaultHex = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "accessory", "#8A2E28" },
            { "apron",     "#6B6A4A" },
            { "bottom",    "#3E5878" },
            { "hair",      "#1E1A18" },
            { "shoes",     "#1D1B19" },
            { "skin",      "#C99A76" },
            { "top",       "#E8E0D0" },
            { "topAccent", "#E3D2AE" },
        };

        [MenuItem("Underlord/Run CustomerA-B Shared Mat Proof", false, 61)]
        public static void BuildWithSharedCustomerProof()
        {
            Build();
        }
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const int TextureMaxSize = 512;
        public const float HeightTolerance = 0.15f;

        // Reported in the summary banner when the manifest cannot be read (expected: 44 keys = the 8 NPC / preset models
        // [Botanist = Rosa, L2-05/L2-07] + 20 playable mains + 16 NPC bond side characters, story-bible.md §5/§6).
        // The 4 playable bonds reuse their Char_<playable id> models (no extra key). Statics: 2 renderers each (root + Head),
        // no split limbs. Expected summary line after a clean import:
        //   [CharacterImportBuilder] imported 44 models, 589 materials, 582 remaps; warnings=0
        public static readonly string[] ExpectedKeys =
        {
            "Player", "Darlene", "Randy", "Shopkeeper", "Cop", "CustomerA", "CustomerB", "Botanist",
            // playable mains (story-bible.md §5): Char_<id>
            "Char_mac_tulley", "Char_bridie_okane", "Char_tessa_mae_keenan", "Char_roz_kavanagh", "Char_desmond_okane",
            "Char_jules_corrigan", "Char_hart_winslow", "Char_dash_beaumont", "Char_simone_beaumont", "Char_lorna_bouchard",
            "Char_ezra_colton", "Char_nicky_trevino", "Char_connie_duchamp", "Char_milo_fang", "Char_wren_halloran",
            "Char_joe_teller", "Char_ines_montoya", "Char_sy_mcallister", "Char_priya_raman", "Char_mo_baptiste",
            // NPC bond side characters (story-bible.md §6)
            "Char_griff_doyle", "Char_rosie_quintero", "Char_hattie_brennan", "Char_gwen_corrigan", "Char_lavinia_cross",
            "Char_et_landry", "Char_ruthie_callahan", "Char_beck_shore", "Char_sylvie_marchand", "Char_romy_fang",
            "Char_tansy_halloran", "Char_abel_teller", "Char_trix_salazar", "Char_tam_weir", "Char_kiran_raman", "Char_mel_osei"
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Import Character Models", false, 60)]
        public static void Build()
        {
            int warnings = 0;
            int modelsImported = 0;
            int materialsTotal = 0;
            int materialsCreated = 0;
            int materialsUpdated = 0;
            int remapsTotal = 0;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CharacterImportBuilder] Exit Play Mode before importing character models.");
                return;
            }

            AssetDatabase.Refresh(); // new FBX / PNG / JSON are imported before the builder reads them

            string jsonPath = FullPath(ManifestPath);
            if (!File.Exists(jsonPath))
            {
                Debug.LogError("[CharacterImportBuilder] manifest not found: " + ManifestPath + " - nothing imported.");
                return;
            }
            List<CharacterModelSpec> specs = CharacterModelSpecParser.Parse(File.ReadAllText(jsonPath));
            if (specs.Count == 0)
            {
                Debug.LogError("[CharacterImportBuilder] no character blocks parsed from " + ManifestPath + " - nothing imported.");
                return;
            }

            Shader lit = Shader.Find(LitShaderName);
            if (lit == null)
            {
                Debug.LogError("[CharacterImportBuilder] shader '" + LitShaderName + "' not found (URP packages missing?) - no materials written.");
                return;
            }

            EnsureFolder(MaterialFolder);
            EnsureFolder(SharedMaterialFolder);

            // ---- textures referenced by the manifest (Darlene top -> T_Char_FlannelPlaid.png) --------------------
            Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
            for (int i = 0; i < specs.Count; i++)
            {
                foreach (KeyValuePair<string, string> kv in specs[i].Textures)
                {
                    if (textures.ContainsKey(kv.Value)) continue;
                    textures[kv.Value] = ConfigureCharacterTexture(TextureFolder + "/" + kv.Value, ref warnings);
                }
            }

            // ---- materials + model import + verification (Plan B': only build mats for slots present in FBX bytes) ----
            HashSet<string> touchedPaths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < specs.Count; i++)
            {
                CharacterModelSpec spec = specs[i];
                string fbxFull = FullPath(Folder + "/" + spec.Key + ".fbx");
                byte[] fbxBytes = File.Exists(fbxFull) ? File.ReadAllBytes(fbxFull) : null;
                Dictionary<string, Material> mats = new Dictionary<string, Material>();
                for (int r = 0; r < spec.Roles.Count; r++)
                {
                    string role = spec.Roles[r];
                    if (fbxBytes != null && !FbxContainsSlot(fbxBytes, "M_" + role)) continue; // skip unbound orphans
                    string matPath;
                    Material m = BuildMaterial(spec, role, lit, textures, touchedPaths, out matPath, ref materialsCreated, ref materialsUpdated, ref warnings);
                    if (m != null)
                    {
                        mats[role] = m;
                        if (!string.IsNullOrEmpty(matPath)) touchedPaths.Add(matPath);
                    }
                }

                int remaps;
                bool ok = ImportAndVerifyModel(spec, mats, out remaps, ref warnings);
                remapsTotal += remaps;
                if (ok) modelsImported++;
            }
            materialsTotal = touchedPaths.Count;

            AssetDatabase.SaveAssets();
            int removedLegacy = CleanupSupersededCharacterMaterials(touchedPaths);
            if (removedLegacy > 0)
            {
                Debug.Log("[CharacterImportBuilder] Plan B' consolidation: removed " + removedLegacy
                    + " superseded/orphan character materials -> " + materialsTotal + " distinct mats active (" + SharedMaterialFolder + " + textured per-key).");
            }

            for (int i = 0; i < ExpectedKeys.Length; i++)
            {
                bool found = false;
                for (int s = 0; s < specs.Count; s++) if (specs[s].Key == ExpectedKeys[i]) { found = true; break; }
                if (!found)
                {
                    warnings++;
                    Debug.LogWarning("[CharacterImportBuilder] manifest has no block for expected key '" + ExpectedKeys[i] + "'");
                }
            }

            Debug.Log("[CharacterImportBuilder] materials: " + materialsTotal + " distinct (" + materialsCreated + " created, " + materialsUpdated + " updated) under " + MaterialFolder);
            Debug.Log("[CharacterImportBuilder] imported " + modelsImported + " models, " + materialsTotal + " materials, " + remapsTotal + " remaps; warnings=" + warnings);
        }

        // =====================================================================================================
        //  TEXTURE + MATERIALS
        // =====================================================================================================
        private static Texture2D ConfigureCharacterTexture(string assetPath, ref int warnings)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null)
            {
                warnings++;
                Debug.LogWarning("[CharacterImportBuilder] texture not found or not imported: " + assetPath + " - the textured material keeps its flat palette colour");
                return null;
            }
            bool changed = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (ti.filterMode != FilterMode.Bilinear) { ti.filterMode = FilterMode.Bilinear; changed = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; changed = true; }
            if (ti.maxTextureSize != TextureMaxSize) { ti.maxTextureSize = TextureMaxSize; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.Compressed) { ti.textureCompression = TextureImporterCompression.Compressed; changed = true; }
            if (changed) ti.SaveAndReimport(); // Default, sRGB, Repeat (UV tiles > 1), Bilinear, mips, 512, compressed

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
            {
                warnings++;
                Debug.LogWarning("[CharacterImportBuilder] texture failed to load after import: " + assetPath);
            }
            return tex;
        }

        private static Material BuildMaterial(CharacterModelSpec spec, string role, Shader lit, Dictionary<string, Texture2D> textures,
            HashSet<string> touchedPaths, out string matPath, ref int created, ref int updated, ref int warnings)
        {
            bool textured = spec.Textures.ContainsKey(role);
            bool useShared = !textured;
            bool isPaletteRole = PaletteRoleDefaultHex.ContainsKey(role);

            string hex = "";
            if (useShared && isPaletteRole)
            {
                hex = PaletteRoleDefaultHex[role];
            }
            else
            {
                spec.Palette.TryGetValue(role, out hex);
            }

            Color color;
            if (!TryHex(hex, out color))
            {
                color = Color.magenta;
                warnings++;
                Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + "." + role + ": bad palette colour '" + hex + "' - using magenta");
            }

            float sm = SmoothnessFor(role);
            float mt = MetallicFor(role);
            string name;
            if (!useShared)
            {
                name = "M_" + spec.Key + "_" + role;
            }
            else if (isPaletteRole)
            {
                name = "M_CharShared_" + role;
            }
            else
            {
                // Plan B': grouped fixed role signature (zero fixed-colour delta; no '_' in group token so RoleOf stays exact)
                string cleanHex = NormalizeHex6(hex);
                int smPct = Mathf.RoundToInt(sm * 100f);
                name = "M_CharShared_" + cleanHex + "s" + smPct.ToString("00", CultureInfo.InvariantCulture) + "_" + role;
            }
            matPath = (useShared ? SharedMaterialFolder : MaterialFolder) + "/" + name + ".mat";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (touchedPaths != null && touchedPaths.Contains(matPath) && mat != null)
            {
                return mat; // already created/updated deterministically during this Build()
            }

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

            // Textured role (Darlene top -> T_Char_FlannelPlaid.png): _BaseMap = plaid, _BaseColor = white so the
            // texture reads true (URP Lit samples _BaseMap without any keyword).
            string texFile;
            Texture2D tex = null;
            if (spec.Textures.TryGetValue(role, out texFile) && texFile != null) textures.TryGetValue(texFile, out tex);

            Color finalColor = tex != null ? Color.white : color;
            mat.SetColor("_BaseColor", finalColor);
            // Keep the legacy _Color mirror equal to _BaseColor (proof/audit gates expect _BaseColor == _Color).
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", finalColor);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", sm);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", mt);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static string NormalizeHex6(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return "ff00ff";
            string h = hex.Trim();
            if (h.StartsWith("#", StringComparison.Ordinal)) h = h.Substring(1);
            return h.Length == 6 ? h.ToLowerInvariant() : "ff00ff";
        }

        private static string RoleAfterLastUnderscore(string matName)
        {
            if (string.IsNullOrEmpty(matName)) return "";
            int idx = matName.LastIndexOf('_');
            return (idx >= 0 && idx + 1 < matName.Length) ? matName.Substring(idx + 1) : "";
        }

        /// <summary>Role-based gloss (URP Lit _Smoothness): cloth / skin 0.12 by default, hard bits a little glossier.</summary>
        private static float SmoothnessFor(string role)
        {
            switch (role)
            {
                case "shoes": return 0.20f;
                case "accessory": return 0.18f;
                case "belt": return 0.18f;
                case "wood":
                case "woodDark": return 0.15f;
                case "metal": return 0.45f;
                case "gold": return 0.45f;
                case "lens": return 0.55f;
                case "bottle": return 0.55f;
                case "bottleCap": return 0.30f;
                case "glasses": return 0.35f;
                case "eye": return 0.30f;
                case "sole": return 0.15f;
                case "mouth": return 0.15f;
                case "hatHard": return 0.25f;
                default: return 0.12f; // skin, hair, top, topAccent, apron, bottom, cuff, shirt, hat, hatMesh, capBill, label, stubble, lapel, undershirt
            }
        }

        private static float MetallicFor(string role)
        {
            return (role == "metal" || role == "gold") ? 0.6f : 0f;
        }

        /// <summary>"#RRGGBB" -> Color(r/255, g/255, b/255, 1) - the hex values are sRGB, as Inspector colours are.</summary>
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

        // =====================================================================================================
        //  MODEL IMPORT + VERIFICATION
        // =====================================================================================================
        private static bool ImportAndVerifyModel(CharacterModelSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = Folder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull))
            {
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": FBX not found at " + fbxPath);
                return false;
            }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter).");
                return false;
            }

            // ---- import settings: static mesh, no animation / cameras / lights, no compression, keep the authored axes ----
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            // ImportViaMaterialDescription + AddRemap is the path that maps the FBX slots onto our external assets.
            // materialLocation = External is obsolete in Unity 6000.7 ("External Material Location is no longer
            // supported") and is NOT set: the importer keeps its default location and the remapped materials win.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.bakeAxisConversion = false; // FBX is already Y-up / front +Z / feet at 0
            importer.useFileScale = true;
            importer.globalScale = 1f;

            // ---- material remaps: only slots the FBX really contains (scanned from the FBX bytes) ----
            byte[] fbxBytes = File.ReadAllBytes(fbxFull);
            List<string> unused = new List<string>();
            for (int i = 0; i < spec.Roles.Count; i++)
            {
                string role = spec.Roles[i];
                string slot = "M_" + role;
                AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                Material mat;
                if (mats.TryGetValue(role, out mat) && mat != null && FbxContainsSlot(fbxBytes, slot))
                {
                    importer.AddRemap(id, mat);
                    remaps++;
                }
                else
                {
                    importer.RemoveRemap(id); // palette role this model does not use (no-op when not mapped)
                    unused.Add(role);
                }
            }
            importer.SaveAndReimport();

            // ---- verification on the imported asset -------------------------------------------------------
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null)
            {
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": model failed to load after import: " + fbxPath);
                return false;
            }
            bool ok = true;
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            int slots = 0;
            List<string> usedNames = new List<string>();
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
                    if (mat == null)
                    {
                        ok = false;
                        Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": null material slot on renderer '" + rend.name + "' [" + m + "]");
                        continue;
                    }
                    slots++;
                    string shaderName = mat.shader != null ? mat.shader.name : "(no shader)";
                    bool litOk = mat.shader != null && shaderName == LitShaderName;
                    string matRole = RoleAfterLastUnderscore(mat.name);
                    bool ownOk = matRole.Length > 0 && mat.name == "M_" + spec.Key + "_" + matRole && spec.Textures.ContainsKey(matRole);
                    bool sharedOk = matRole.Length > 0 && mat.name.StartsWith("M_CharShared_", StringComparison.Ordinal) && !spec.Textures.ContainsKey(matRole);
                    bool nameOk = ownOk || sharedOk;
                    if (!litOk)
                    {
                        ok = false;
                        Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": material '" + mat.name + "' on '" + rend.name + "' uses shader '" + shaderName + "' (expected " + LitShaderName + ") - remap failed or the shader is missing");
                    }
                    if (!nameOk)
                    {
                        ok = false;
                        Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": material '" + mat.name + "' on '" + rend.name + "' is not M_" + spec.Key + "_<role> (textured) or M_CharShared_[<group>_]<role> (untextured) - the FBX slot was not remapped");
                    }
                    string stripped = (litOk && nameOk && matRole.Length > 0) ? matRole : mat.name;
                    usedNames.Add(stripped);
                }
            }

            Transform head = null;
            Transform[] all = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "Head") { head = all[i]; break; }
            }

            // T-075: the root body renderer and the Head renderer are required. Extra renderers are only allowed when they
            // are the split limb parts (LegL / LegR / ArmL / ArmR) listed under "parts" in character-models.json: Player,
            // Randy, Shopkeeper 2 renderers; Darlene 4 (root + Head + LegL + LegR); Cop, CustomerA, CustomerB 6 (+ ArmL + ArmR).
            bool rootHasRenderer = model.GetComponent<Renderer>() != null;
            bool headHasRenderer = head != null && head.GetComponent<Renderer>() != null;
            if (!rootHasRenderer)
            {
                ok = false;
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": no Renderer on the root '" + model.name + "' (body mesh missing)");
            }
            if (head == null)
            {
                ok = false;
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": no child named 'Head' found");
            }
            else if (!headHasRenderer)
            {
                ok = false;
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": the 'Head' child has no Renderer");
            }

            List<string> extraRenderers = new List<string>();
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend.gameObject == model || rend.transform == head) continue; // root body and Head are expected
                string rn = rend.name;
                bool limb = rn == "LegL" || rn == "LegR" || rn == "ArmL" || rn == "ArmR";
                extraRenderers.Add(rn);
                if (!limb)
                {
                    warnings++;
                    Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + ": unexpected renderer '" + rn + "' (only the root body, the Head and the limbs LegL / LegR / ArmL / ArmR are expected)");
                }
            }
            int expectedRenderers = 2 + spec.Parts.Count; // root body + Head + the limb parts listed in "parts"
            if (renderers.Length != expectedRenderers)
            {
                warnings++;
                Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + ": " + renderers.Length + " renderers (expected " + expectedRenderers + ": root body + Head"
                    + (spec.Parts.Count > 0 ? " + " + string.Join(" / ", spec.Parts.ToArray()) : "") + ")");
            }

            string sizeText = "(no bounds)", boundsText = "";
            if (hasBounds)
            {
                Vector3 size = bounds.size, min = bounds.min, max = bounds.max;
                sizeText = "size=(" + size.x.ToString("F3") + ", " + size.y.ToString("F3") + ", " + size.z.ToString("F3") + ")";
                boundsText = " min=(" + min.x.ToString("F3") + ", " + min.y.ToString("F3") + ", " + min.z.ToString("F3") + ") max=(" + max.x.ToString("F3") + ", " + max.y.ToString("F3") + ", " + max.z.ToString("F3") + ")";
                if (Mathf.Abs(size.y - spec.Height) > HeightTolerance)
                {
                    ok = false;
                    Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": height " + size.y.ToString("F3") + " m is not within " + HeightTolerance.ToString("F2") + " m of the expected " + spec.Height.ToString("F2") + " m (" + sizeText + boundsText + ") - check the FBX axis / scale (x100 scale or Y-up flip?); bakeAxisConversion is off and globalScale is 1");
                }
                if (Mathf.Abs(min.y) > 0.10f)
                {
                    ok = false;
                    Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": feet are not on the ground (min.y = " + min.y.ToString("F3") + ", expected ~0)");
                }
                else if (Mathf.Abs(min.y) > 0.03f)
                {
                    warnings++;
                    Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + ": min.y = " + min.y.ToString("F3") + " (expected ~0)");
                }
                if (size.x < 0.35f || size.x > 0.75f)
                {
                    warnings++;
                    Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + ": width x = " + size.x.ToString("F3") + " m (expected 0.40-0.60)");
                }
                if (size.z < 0.30f || size.z > 1.00f)
                {
                    warnings++;
                    Debug.LogWarning("[CharacterImportBuilder] " + spec.Key + ": depth z = " + size.z.ToString("F3") + " m (expected 0.40-0.80; Darlene incl. crate ~0.62)");
                }
                // The FBX keeps the Blender node-local frame on the Head child (localPosition is (0, 0, neckHeight)
                // under the exporter's axis-conversion rotation), so judge the neck height in MODEL space (world point
                // mapped back through the root): InverseTransformPoint(head.position).y must sit at the neck.
                if (head != null && model.transform.InverseTransformPoint(head.position).y < 0.5f)
                {
                    ok = false;
                    Vector3 hp = model.transform.InverseTransformPoint(head.position);
                    Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": Head model-space position y = " + hp.y.ToString("F3") + " (< 0.5) - the model looks turned over");
                }
            }
            else
            {
                ok = false;
                Debug.LogError("[CharacterImportBuilder] " + spec.Key + ": no renderer bounds");
            }

            // ---- textured roles (Darlene top -> T_Char_FlannelPlaid) ----
            string texNote = "";
            foreach (KeyValuePair<string, string> kv in spec.Textures)
            {
                Material mat;
                if (!mats.TryGetValue(kv.Key, out mat) || mat == null) continue;
                Texture tex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                string wanted = Path.GetFileNameWithoutExtension(kv.Value);
                if (tex == null || tex.name != wanted)
                {
                    ok = false;
                    Debug.LogError("[CharacterImportBuilder] " + spec.Key + "." + kv.Key + ": _BaseMap is " + (tex != null ? "'" + tex.name + "'" : "(null)") + ", expected '" + wanted + "'");
                }
                texNote += (texNote.Length > 0 ? ", " : "") + kv.Key + " -> " + (tex != null ? tex.name : "(null)");
            }

            Vector3 headModelPos = head != null ? model.transform.InverseTransformPoint(head.position) : Vector3.zero;
            string headNote = head != null
                ? "Head modelPos (" + headModelPos.x.ToString("F3") + ", " + headModelPos.y.ToString("F3") + ", " + headModelPos.z.ToString("F3") + ") localPos (" + head.localPosition.x.ToString("F3") + ", " + head.localPosition.y.ToString("F3") + ", " + head.localPosition.z.ToString("F3") + ") rootRot (" + model.transform.eulerAngles.x.ToString("F0") + ", " + model.transform.eulerAngles.y.ToString("F0") + ", " + model.transform.eulerAngles.z.ToString("F0") + ")"
                : "Head MISSING";
            string line = "[CharacterImportBuilder] " + spec.Key + ": " + renderers.Length + "/" + expectedRenderers + " renderers (root + Head" + (extraRenderers.Count > 0 ? " + [" + string.Join(", ", extraRenderers.ToArray()) + "]" : "") + "), " + slots + " material slots [" + string.Join(", ", usedNames.ToArray()) + "], " + headNote
                + ", " + sizeText + boundsText + " (expected height " + spec.Height.ToString("F2") + ")"
                + ", remaps " + remaps + "/" + spec.Roles.Count + (unused.Count > 0 ? " (not in FBX: " + string.Join(", ", unused.ToArray()) + ")" : "")
                + (texNote.Length > 0 ? ", texture " + texNote : "");
            if (ok) Debug.Log(line + " - OK");
            else Debug.LogError(line + " - FAILED (see the errors above)");
            return ok;
        }

        /// <summary>True when the FBX bytes contain the material slot name as a whole token (so "M_top" does not match "M_topAccent").</summary>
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
        private static int CleanupSupersededCharacterMaterials(HashSet<string> touchedPaths)
        {
            int removed = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path) || touchedPaths.Contains(path)) continue;
                string fn = Path.GetFileNameWithoutExtension(path);
                if (fn.StartsWith("M_", StringComparison.Ordinal))
                {
                    if (AssetDatabase.DeleteAsset(path)) removed++;
                }
            }
            return removed;
        }

        private static string FullPath(string assetPath)
        {
            const string prefix = "Assets/";
            if (assetPath != null && assetPath.StartsWith(prefix, StringComparison.Ordinal)) return Application.dataPath + "/" + assetPath.Substring(prefix.Length);
            return assetPath;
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
    }
}
