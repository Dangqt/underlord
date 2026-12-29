// Review-readiness guard for character material consolidation:
//   * CustomerA / CustomerB proof (Theo, Wave 4) — 575 mats: 559 top-level M_<Key>_<role> + 16
//     role-only Shared/M_CharShared_<role>.mat (8 palette + 8 fixed customer roles);
//   * Wave 5 Plan B' (Antigravity, docs/design/character-material-consolidation.md §2/§3) — 87 mats:
//     8 palette Shared/M_CharShared_<role>.mat + 78 fixed Shared/M_CharShared_<hex6>s<sm>_<role>.mat
//     + the one manifest-textured top-level M_Darlene_top.mat.
// READ-ONLY contract: no material / asset / script is edited here. The guard describes what must stay
// true across both layouts:
//
//   1. Role mapping is stable: CharacterModelLibrary.RoleOf resolves M_<Key>_<role>,
//      M_CharShared_<role> and M_CharShared_<group>_<role> to the same role token; ModelKeyFor keeps
//      CustomerA / CustomerB on the seed low bit and both keys stay registered with their authored heights.
//   2. Paint is per-instance and non-destructive: it writes MaterialPropertyBlock slots (_BaseColor +
//      _Color) on the renderer and never mutates shared material assets; the paint path in
//      CharacterModelLibrary / CharacterAssembler / ProceduralCharacter contains no material assignment
//      or instantiation.
//   3. Assets: every FBX slot binding of all 44 models resolves by GUID to an existing .mat under
//      Art/Materials/Characters/** whose name maps back to the same role; no top-level M_CustomerA_* /
//      M_CustomerB_* material remains; every .mat is plain URP Lit (0 keywords, _Color == _BaseColor,
//      _Smoothness in the role-table range, no CharacterTone); every Shared/ material is named
//      M_CharShared_<role> (palette roles, and the 8 CustomerA/B fixed roles in the 575 proof state) or
//      M_CharShared_<group>_<role> with group = <rrggbb>s<sm> and its _BaseColor / _Smoothness decode
//      back to that group (zero-delta guarantee, Phase B'). Grouped fixed mats and legacy top-level
//      per-model mats never coexist: a Phase B' layout keeps only manifest-textured top-level mats.
//   4. Two customer instances painted with two different recipes keep distinct per-instance colours even
//      when their renderers share the exact same Material objects (the consolidated scenario), and the
//      shared materials stay untouched.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CustomerMaterialProofGuardTests
    {
        private const string MaterialsRel = "Assets/_Project/Art/Materials/Characters";
        private const string ResourcesRel = "Assets/_Project/Resources/Characters";
        private const string CustomerARel = "Assets/_Project/Resources/Characters/CustomerA.fbx.meta";
        private const string CustomerBRel = "Assets/_Project/Resources/Characters/CustomerB.fbx.meta";
        private const string LibraryRel = "Assets/_Project/Scripts/Gameplay/Characters/CharacterModelLibrary.cs";

        // Shared/ naming contract (docs/design/character-material-consolidation.md §3 Phase B'):
        //   M_CharShared_<role>                      palette roles (placeholder colour, MPB paints per instance)
        //                                            + role-only fixed roles of the 575 CustomerA/B proof
        //   M_CharShared_<group>_<role>              grouped fixed role, <group> = <rrggbb>s<sm> where
        //                                            <rrggbb> = round(_BaseColor*255) and <sm> = round(_Smoothness*100)
        private const string SharedPrefix = "M_CharShared_";
        private const string LitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7"; // Universal Render Pipeline/Lit
        private static readonly Regex GroupToken = new Regex("^[0-9a-fA-F]{6}s[0-9]{1,2}$", RegexOptions.CultureInvariant);
        private static readonly Regex BaseColorLine = new Regex(@"- _BaseColor:\s*\{r:\s*([^,]+),\s*g:\s*([^,]+),\s*b:\s*([^,}]+)(?:,\s*a:\s*([^}]+))?\}", RegexOptions.CultureInvariant);
        private static readonly Regex LegacyColorLine = new Regex(@"- _Color:\s*\{r:\s*([^,]+),\s*g:\s*([^,]+),\s*b:\s*([^,}]+)(?:,\s*a:\s*([^}]+))?\}", RegexOptions.CultureInvariant);
        private static readonly Regex SmoothnessLine = new Regex(@"- _Smoothness:\s*([^\r\n]+)", RegexOptions.CultureInvariant);
        private static readonly Regex ShaderLine = new Regex(@"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]+)", RegexOptions.CultureInvariant);
        private static readonly Regex KeywordsLine = new Regex(@"m_ValidKeywords:\s*\[([^\]]*)\]", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex BaseMapLine = new Regex(@"- _BaseMap:\s*\r?\n\s*m_Texture:\s*\{fileID:\s*(\d+)", RegexOptions.CultureInvariant);
        private static readonly Regex ManifestTexturesBlock = new Regex("\"textures\"\\s*:\\s*\\{([^}]*)\\}", RegexOptions.CultureInvariant | RegexOptions.Singleline);
        private static readonly Regex ManifestTopKey = new Regex("^  \"([^\"]+)\":\\s*\\{", RegexOptions.Multiline | RegexOptions.CultureInvariant);

        private static readonly string[] PaletteRoles =
        {
            "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory"
        };

        // fixed (non-palette) roles the two customer models bind: they keep their baked material colour
        private static readonly string[] FixedCustomerRoles =
        {
            "cuff", "eye", "hatMesh", "mouth", "sclera", "sole", "stubble", "woodDark"
        };

        private static readonly string[] CustomerARequired = { "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory" };
        private static readonly string[] CustomerBRequired = { "skin", "hair", "top", "topAccent", "bottom", "shoes" };

        // ------------------------------------------------------------------ helpers

        /// <summary>Walks up from the test working directory / binary directory to the repo's game/ folder.</summary>
        private static string FindGameRoot()
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try { dir = new DirectoryInfo(starts[s]); } catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string candidate = Path.Combine(dir.FullName, LibraryRel.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(candidate)) return dir.FullName;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        private static string ReadText(string path)
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }

        private static string StripComments(string code)
        {
            string[] lines = code.Replace("\r", "").Split('\n');
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                int cut = lines[i].IndexOf("//", StringComparison.Ordinal);
                sb.Append(cut >= 0 ? lines[i].Substring(0, cut) : lines[i]).Append('\n');
            }
            return sb.ToString();
        }

        private static string MethodBody(string code, string signature)
        {
            int start = code.IndexOf(signature, StringComparison.Ordinal);
            if (start < 0) return null;
            int open = code.IndexOf('{', start);
            if (open < 0) return null;
            int depth = 0;
            for (int i = open; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}')
                {
                    depth--;
                    if (depth == 0) return code.Substring(open, i - open + 1);
                }
            }
            return null;
        }

        private static Material FakeMat(string name)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            return m;
        }

        private static Color ColorOfHex(string hex)
        {
            return CharacterPalette.ToColor(hex);
        }

        private static void NearHex(Color actual, string hex, float tolerance, string what)
        {
            Color expected = ColorOfHex(hex);
            Check.InRange(actual.a, 0.999f, 1.001f, what + ": alpha 1");
            Check.InRange(actual.r, expected.r - tolerance, expected.r + tolerance, what + ": r");
            Check.InRange(actual.g, expected.g - tolerance, expected.g + tolerance, what + ": g");
            Check.InRange(actual.b, expected.b - tolerance, expected.b + tolerance, what + ": b");
        }

        private static bool HasBlock(Renderer renderer, int slot, out Color baseColor, out Color legacyColor)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, slot);
            baseColor = block.GetColor("_BaseColor");
            legacyColor = block.GetColor("_Color");
            return block.HasProperty("_BaseColor") && block.HasProperty("_Color");
        }

        private static bool ContainsToken(string[] tokens, string value)
        {
            for (int i = 0; i < tokens.Length; i++) if (string.Equals(tokens[i], value, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool IsPaletteRoleToken(string role)
        {
            return ContainsToken(PaletteRoles, role);
        }

        private sealed class Binding
        {
            public string Role;
            public string Guid;
        }

        /// <summary>Role -> material GUID bindings of a character FBX (externalObjects block of the .fbx.meta).</summary>
        private static List<Binding> ParseBindings(string metaText)
        {
            List<Binding> list = new List<Binding>();
            if (string.IsNullOrEmpty(metaText)) return list;
            string[] lines = metaText.Replace("\r", "").Split('\n');
            bool inBlock = false;
            string pendingName = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Trim() == "externalObjects:") { inBlock = true; continue; }
                if (!inBlock) continue;
                if (line.Length > 2 && line[0] == ' ' && line[1] == ' ' && line[2] != ' ' && line[2] != '-') break; // next 2-space importer key ("  materials:")
                string trimmed = line.Trim();
                if (trimmed.StartsWith("name: M_"))
                {
                    pendingName = trimmed.Substring("name: ".Length);
                }
                else if (pendingName != null && trimmed.IndexOf("guid: ", StringComparison.Ordinal) >= 0)
                {
                    int g0 = trimmed.IndexOf("guid: ", StringComparison.Ordinal) + "guid: ".Length;
                    string guid = trimmed.Substring(g0);
                    int cut = guid.IndexOfAny(new[] { ',', '}', ' ' });
                    if (cut > 0) guid = guid.Substring(0, cut);
                    Binding b = new Binding();
                    b.Role = CharacterModelLibrary.RoleOf(pendingName);
                    b.Guid = guid;
                    list.Add(b);
                    pendingName = null;
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ material asset parsing (disk, read-only)

        private sealed class MatFile
        {
            public string Name;
            public string Path;
            public bool Shared;
            public string Guid;
            public string Text;
            public bool HasBaseColor;
            public double BaseR, BaseG, BaseB, BaseA;
            public bool HasLegacyColor;
            public double LegacyR, LegacyG, LegacyB, LegacyA;
            public bool HasSmoothness;
            public double Smoothness;
            public string ShaderGuid;
            public string Keywords;
            public bool HasBaseMap;
            public bool MentionsCharacterTone;
        }

        private static double ParseScalar(string raw)
        {
            return double.Parse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>Reads the handful of serialized fields the contract cares about from a URP Lit .mat text asset.</summary>
        private static MatFile ParseMatFile(string matPath, bool shared)
        {
            MatFile m = new MatFile();
            m.Path = matPath;
            m.Name = Path.GetFileNameWithoutExtension(matPath);
            m.Shared = shared;
            m.Text = File.ReadAllText(matPath);
            string metaText = ReadText(matPath + ".meta");
            if (metaText != null)
            {
                string[] metaLines = metaText.Replace("\r", "").Split('\n');
                for (int i = 0; i < metaLines.Length; i++)
                {
                    if (!metaLines[i].StartsWith("guid:", StringComparison.Ordinal)) continue;
                    string g = metaLines[i].Substring(5).Trim();
                    if (g.Length > 0) m.Guid = g;
                    break;
                }
            }
            Match bc = BaseColorLine.Match(m.Text);
            if (bc.Success)
            {
                m.HasBaseColor = true;
                m.BaseR = ParseScalar(bc.Groups[1].Value);
                m.BaseG = ParseScalar(bc.Groups[2].Value);
                m.BaseB = ParseScalar(bc.Groups[3].Value);
                m.BaseA = bc.Groups[4].Success ? ParseScalar(bc.Groups[4].Value) : 1.0;
            }
            Match lc = LegacyColorLine.Match(m.Text);
            if (lc.Success)
            {
                m.HasLegacyColor = true;
                m.LegacyR = ParseScalar(lc.Groups[1].Value);
                m.LegacyG = ParseScalar(lc.Groups[2].Value);
                m.LegacyB = ParseScalar(lc.Groups[3].Value);
                m.LegacyA = lc.Groups[4].Success ? ParseScalar(lc.Groups[4].Value) : 1.0;
            }
            Match sm = SmoothnessLine.Match(m.Text);
            if (sm.Success)
            {
                m.HasSmoothness = true;
                m.Smoothness = ParseScalar(sm.Groups[1].Value);
            }
            Match sh = ShaderLine.Match(m.Text);
            if (sh.Success) m.ShaderGuid = sh.Groups[1].Value;
            Match kw = KeywordsLine.Match(m.Text);
            if (kw.Success) m.Keywords = kw.Groups[1].Value;
            Match bm = BaseMapLine.Match(m.Text);
            if (bm.Success)
            {
                long fileId;
                m.HasBaseMap = long.TryParse(bm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out fileId) && fileId != 0;
            }
            m.MentionsCharacterTone = m.Text.IndexOf("CharacterTone", StringComparison.OrdinalIgnoreCase) >= 0;
            return m;
        }

        /// <summary>Every indexed material (shared and top-level) must be a plain URP Lit asset.</summary>
        private static void CheckMaterialContent(MatFile m, string where)
        {
            string tag = where + " material '" + m.Name + "'";
            Check.True(m.ShaderGuid != null && string.Equals(m.ShaderGuid, LitShaderGuid, StringComparison.OrdinalIgnoreCase),
                tag + " uses URP Lit (m_Shader guid " + (m.ShaderGuid ?? "<missing>") + " == " + LitShaderGuid + ")");
            Check.True(m.Keywords != null && m.Keywords.Trim().Length == 0,
                tag + " has 0 shader keywords (m_ValidKeywords: [" + (m.Keywords ?? "<missing>") + "])");
            Check.True(!m.MentionsCharacterTone, tag + " carries no CharacterTone shader / tone");
            Check.True(m.HasBaseColor, tag + " has a _BaseColor");
            Check.True(m.HasLegacyColor, tag + " has a legacy _Color mirror");
            if (m.HasBaseColor && m.HasLegacyColor)
            {
                Check.True(Math.Abs(m.BaseR - m.LegacyR) <= 1e-5, tag + " _Color.r == _BaseColor.r (epsilon 1e-5, delta " + Math.Abs(m.BaseR - m.LegacyR).ToString("0.#####e+0", CultureInfo.InvariantCulture) + ")");
                Check.True(Math.Abs(m.BaseG - m.LegacyG) <= 1e-5, tag + " _Color.g == _BaseColor.g (epsilon 1e-5, delta " + Math.Abs(m.BaseG - m.LegacyG).ToString("0.#####e+0", CultureInfo.InvariantCulture) + ")");
                Check.True(Math.Abs(m.BaseB - m.LegacyB) <= 1e-5, tag + " _Color.b == _BaseColor.b (epsilon 1e-5, delta " + Math.Abs(m.BaseB - m.LegacyB).ToString("0.#####e+0", CultureInfo.InvariantCulture) + ")");
                Check.True(Math.Abs(m.BaseA - m.LegacyA) <= 1e-5, tag + " _Color.a == _BaseColor.a (epsilon 1e-5)");
                Check.True(m.BaseA >= 0.999 && m.BaseA <= 1.001, tag + " _BaseColor alpha 1 (got " + m.BaseA.ToString("0.####", CultureInfo.InvariantCulture) + ")");
            }
            Check.True(m.HasSmoothness, tag + " has _Smoothness");
            if (m.HasSmoothness)
            {
                // Role-table smoothness on disk spans 0.12..0.55; bounds [0.10, 0.60] accept any role table
                // without binding to one builder constant.
                Check.True(m.Smoothness >= 0.10 - 1e-9 && m.Smoothness <= 0.60 + 1e-9,
                    tag + " _Smoothness " + m.Smoothness.ToString("0.####", CultureInfo.InvariantCulture) + " is inside the role-table range [0.10, 0.60]");
            }
        }

        /// <summary>
        /// Shared/ material naming contract: "M_CharShared_&lt;role&gt;" or "M_CharShared_&lt;group&gt;_&lt;role&gt;"
        /// where &lt;group&gt; is "&lt;rrggbb&gt;s&lt;sm&gt;" (6 hex digits, 's', smoothness hundredths) and &lt;role&gt;
        /// is a single role token (no '_'). Returns false for every other shape.
        /// </summary>
        internal static bool TryParseSharedName(string name, out string role, out string group)
        {
            role = null;
            group = null;
            if (string.IsNullOrEmpty(name) || !name.StartsWith(SharedPrefix, StringComparison.Ordinal)) return false;
            string tail = name.Substring(SharedPrefix.Length);
            int cut = tail.LastIndexOf('_');
            if (cut < 0)
            {
                role = tail;
                return role.Length > 0;
            }
            group = tail.Substring(0, cut);
            role = tail.Substring(cut + 1);
            return role.Length > 0 && GroupToken.IsMatch(group);
        }

        /// <summary>Decodes a Phase B' group token "&lt;rrggbb&gt;s&lt;sm&gt;" into R/G/B bytes and smoothness hundredths.</summary>
        internal static bool TryDecodeGroup(string group, out int r, out int g, out int b, out int smoothnessHundredths)
        {
            r = -1;
            g = -1;
            b = -1;
            smoothnessHundredths = -1;
            if (string.IsNullOrEmpty(group) || !GroupToken.IsMatch(group)) return false;
            r = Convert.ToInt32(group.Substring(0, 2), 16);
            g = Convert.ToInt32(group.Substring(2, 2), 16);
            b = Convert.ToInt32(group.Substring(4, 2), 16);
            int sm;
            if (!int.TryParse(group.Substring(7), NumberStyles.None, CultureInfo.InvariantCulture, out sm)) return false;
            smoothnessHundredths = sm;
            return true;
        }

        private static string GroupHex(int r, int g, int b)
        {
            return r.ToString("X2", CultureInfo.InvariantCulture) + g.ToString("X2", CultureInfo.InvariantCulture) + b.ToString("X2", CultureInfo.InvariantCulture);
        }

        /// <summary>Top-level per-key name M_&lt;Key&gt;_&lt;role&gt;: key is one of the 44 model keys, role is the text after the last '_' (single token).</summary>
        private static bool TryParseOwnName(string name, List<string> modelKeys, out string key, out string role)
        {
            key = null;
            role = CharacterModelLibrary.RoleOf(name);
            if (string.IsNullOrEmpty(role) || role.IndexOf('_') >= 0) return false;
            for (int i = 0; i < modelKeys.Count; i++)
            {
                string k = modelKeys[i];
                int prefixLen = 2 + k.Length + 1; // "M_" + key + "_"
                if (name.Length == prefixLen + role.Length
                    && name.StartsWith("M_" + k + "_", StringComparison.Ordinal)
                    && string.Equals(name.Substring(prefixLen), role, StringComparison.Ordinal))
                {
                    key = k;
                    return true;
                }
            }
            return false;
        }

        /// <summary>M_&lt;Key&gt;_&lt;role&gt; names for every entry of every "textures" block in character-models.json.</summary>
        private static HashSet<string> TexturedOwnNamesFromManifest(string manifestText)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(manifestText)) return set;
            MatchCollection blocks = ManifestTexturesBlock.Matches(manifestText);
            for (int i = 0; i < blocks.Count; i++)
            {
                int before = manifestText.LastIndexOf("\"key\"", blocks[i].Index, StringComparison.Ordinal);
                if (before < 0) continue;
                Match km = Regex.Match(manifestText.Substring(before), "^\"key\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
                if (!km.Success) continue;
                string key = km.Groups[1].Value;
                MatchCollection roles = Regex.Matches(blocks[i].Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
                for (int r = 0; r < roles.Count; r++) set.Add("M_" + key + "_" + roles[r].Groups[1].Value);
            }
            return set;
        }

        // ------------------------------------------------------------------ the guard contract

        [Test]
        private void CustomerMaterialProof_GuardContract()
        {
            // ---- 1. Role mapping + model key mapping stay stable (pure) ----
            Check.Equal(CharacterModelLibrary.CustomerAKey, CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Customer(0)), "seed 0 -> CustomerA");
            Check.Equal(CharacterModelLibrary.CustomerBKey, CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Customer(1)), "seed 1 -> CustomerB");
            Check.Equal(CharacterModelLibrary.CustomerAKey, CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Customer(2)), "seed 2 -> CustomerA");
            Check.Equal(CharacterModelLibrary.CustomerBKey, CharacterModelLibrary.ModelKeyFor(CharacterRecipeGenerator.Customer(3)), "seed 3 -> CustomerB");
            Check.True(CharacterModelLibrary.HasKey(CharacterModelLibrary.CustomerAKey), "CustomerA is a registered model key");
            Check.True(CharacterModelLibrary.HasKey(CharacterModelLibrary.CustomerBKey), "CustomerB is a registered model key");
            Check.Equal(1.76f, CharacterModelLibrary.DefaultHeight(CharacterModelLibrary.CustomerAKey), "CustomerA authored height 1.76");
            Check.Equal(1.70f, CharacterModelLibrary.DefaultHeight(CharacterModelLibrary.CustomerBKey), "CustomerB authored height 1.70");

            string[] allRoles = new string[PaletteRoles.Length + FixedCustomerRoles.Length];
            PaletteRoles.CopyTo(allRoles, 0);
            FixedCustomerRoles.CopyTo(allRoles, PaletteRoles.Length);
            for (int i = 0; i < allRoles.Length; i++)
            {
                string role = allRoles[i];
                Check.False(role.IndexOf('_') >= 0, "role token '" + role + "' has no underscore (RoleOf cuts at the last '_')");
                // per-model names (legacy layout)
                Check.Equal(role, CharacterModelLibrary.RoleOf("M_CustomerA_" + role), "RoleOf(M_CustomerA_" + role + ")");
                Check.Equal(role, CharacterModelLibrary.RoleOf("M_CustomerB_" + role), "RoleOf(M_CustomerB_" + role + ")");
                // consolidated shared-role names (any prefix, role token last) must map to the same role
                Check.Equal(role, CharacterModelLibrary.RoleOf("M_Shared_" + role), "RoleOf(M_Shared_" + role + ")");
                Check.Equal(role, CharacterModelLibrary.RoleOf("M_Character_" + role), "RoleOf(M_Character_" + role + ")");
                Check.Equal(role, CharacterModelLibrary.RoleOf(MaterialNamed("M_Shared_" + role)), "RoleOf(Material) for a shared material");
            }
            for (int i = 0; i < PaletteRoles.Length; i++)
            {
                Check.True(CharacterModelLibrary.IsPaletteRole(PaletteRoles[i]), "palette role " + PaletteRoles[i]);
                Check.Equal(PaletteRoles[i], CharacterModelLibrary.RoleOf("M_CustomerA_" + PaletteRoles[i]), "palette role " + PaletteRoles[i] + " survives RoleOf");
            }
            for (int i = 0; i < FixedCustomerRoles.Length; i++)
            {
                Check.False(CharacterModelLibrary.IsPaletteRole(FixedCustomerRoles[i]), "fixed role " + FixedCustomerRoles[i] + " is never palette-painted");
            }
            Check.Equal(PaletteRoles.Length, CharacterModelLibrary.PaletteRoles.Length, "PaletteRoles count unchanged (8)");

            // ---- 2. Paint is per-instance via MPB and never mutates shared material assets ----
            // 2a. runtime: two renderers sharing the SAME (consolidated) material objects keep distinct colours
            string[] sharedRoles = { "skin", "hair", "top", "topAccent", "apron", "bottom", "shoes", "accessory", "eye", "sole" };
            Material[] sharedMats = new Material[sharedRoles.Length];
            for (int i = 0; i < sharedRoles.Length; i++) sharedMats[i] = FakeMat("M_Shared_" + sharedRoles[i]);
            Renderer r1 = new GameObject("customer-proof-1").AddComponent<MeshRenderer>();
            Renderer r2 = new GameObject("customer-proof-2").AddComponent<MeshRenderer>();
            r1.sharedMaterials = sharedMats;
            r2.sharedMaterials = sharedMats;

            CharacterRecipe c0 = CharacterRecipeGenerator.Customer(0);
            CharacterRecipe c1 = null;
            for (int seed = 2; seed < 60 && c1 == null; seed += 2)
            {
                CharacterRecipe cand = CharacterRecipeGenerator.Customer(seed);
                if (cand.Palette.top != c0.Palette.top || cand.Palette.skin != c0.Palette.skin) c1 = cand;
            }
            Check.NotNull(c1, "found a second CustomerA recipe with a different palette");
            Check.Equal(CharacterModelLibrary.CustomerAKey, CharacterModelLibrary.ModelKeyFor(c0), "even seed recipe -> CustomerA");
            Check.Equal(CharacterModelLibrary.CustomerAKey, CharacterModelLibrary.ModelKeyFor(c1), "second even seed recipe -> CustomerA");
            Check.NotEqual(c0.Palette.top, c1.Palette.top, "the two recipes differ in top colour");

            Material[] before = (Material[])sharedMats.Clone();
            int p1 = CharacterModelLibrary.Paint(r1, c0.Palette);
            int p2 = CharacterModelLibrary.Paint(r2, c1.Palette);
            Check.Equal(8, p1, "8 palette-role slots painted on instance 1");
            Check.Equal(8, p2, "8 palette-role slots painted on instance 2");
            for (int slot = 0; slot < sharedRoles.Length; slot++)
            {
                bool palette = CharacterModelLibrary.IsPaletteRole(sharedRoles[slot]);
                Color b1, l1, b2, l2;
                bool h1 = HasBlock(r1, slot, out b1, out l1);
                bool h2 = HasBlock(r2, slot, out b2, out l2);
                if (!palette)
                {
                    Check.False(h1, "instance 1: fixed slot " + sharedRoles[slot] + " keeps its baked colour (no property block)");
                    Check.False(h2, "instance 2: fixed slot " + sharedRoles[slot] + " keeps its baked colour (no property block)");
                    continue;
                }
                Check.True(h1, "instance 1 slot " + sharedRoles[slot] + " carries _BaseColor + _Color in its property block");
                Check.True(h2, "instance 2 slot " + sharedRoles[slot] + " carries _BaseColor + _Color in its property block");
                NearHex(b1, CharacterModelLibrary.PaletteHex(c0.Palette, sharedRoles[slot]), 0.002f, "instance 1 " + sharedRoles[slot] + " _BaseColor");
                NearHex(b2, CharacterModelLibrary.PaletteHex(c1.Palette, sharedRoles[slot]), 0.002f, "instance 2 " + sharedRoles[slot] + " _BaseColor");
                Check.Equal(b1.r, l1.r, "instance 1 " + sharedRoles[slot] + " legacy _Color == _BaseColor");
                Check.Equal(b2.r, l2.r, "instance 2 " + sharedRoles[slot] + " legacy _Color == _BaseColor");
            }
            // the differing roles read differently per instance even though both renderers point at the same Material objects
            Color aTop, aLegacy, bTop, bLegacy;
            HasBlock(r1, 2, out aTop, out aLegacy);
            HasBlock(r2, 2, out bTop, out bLegacy);
            Check.True(!(Math.Abs(aTop.r - bTop.r) < 1e-4f && Math.Abs(aTop.g - bTop.g) < 1e-4f && Math.Abs(aTop.b - bTop.b) < 1e-4f), "two customer instances keep distinct painted top colours");
            Color aSkin, aSkinLegacy, bSkin, bSkinLegacy;
            HasBlock(r1, 0, out aSkin, out aSkinLegacy);
            HasBlock(r2, 0, out bSkin, out bSkinLegacy);
            Check.True(!(Math.Abs(aSkin.r - bSkin.r) < 1e-4f && Math.Abs(aSkin.g - bSkin.g) < 1e-4f && Math.Abs(aSkin.b - bSkin.b) < 1e-4f), "two customer instances keep distinct painted skin colours");
            // painting instance 2 again must not disturb instance 1 (blocks are per renderer, not per material)
            CharacterModelLibrary.Paint(r2, c0.Palette);
            Color aTopAfter, aLegacyAfter;
            HasBlock(r1, 2, out aTopAfter, out aLegacyAfter);
            Check.Equal(aTop.r, aTopAfter.r, "instance 1 block untouched by re-painting instance 2");
            // shared material assets were never mutated or replaced
            for (int i = 0; i < sharedMats.Length; i++)
            {
                Check.True(ReferenceEquals(before[i], sharedMats[i]), "shared material " + i + " is the same object after Paint");
                Check.True(ReferenceEquals(before[i], r1.sharedMaterials[i]), "instance 1 still points at the shared material " + i);
                Check.True(ReferenceEquals(before[i], r2.sharedMaterials[i]), "instance 2 still points at the shared material " + i);
                Check.InRange(before[i].color.r, 0.999f, 1.001f, "shared material " + i + " colour untouched (r)");
                Check.InRange(before[i].color.g, 0.999f, 1.001f, "shared material " + i + " colour untouched (g)");
                Check.InRange(before[i].color.b, 0.999f, 1.001f, "shared material " + i + " colour untouched (b)");
            }

            // 2b. source guards: the paint path never assigns / instantiates materials
            string root = FindGameRoot();
            if (root != null)
            {
                string chars = Path.Combine(root, "Assets/_Project/Scripts/Gameplay/Characters");
                string librarySrc = ReadText(Path.Combine(chars, "CharacterModelLibrary.cs"));
                string assemblerSrc = ReadText(Path.Combine(chars, "CharacterAssembler.cs"));
                string pcSrc = ReadText(Path.Combine(chars, "ProceduralCharacter.cs"));
                Check.NotNull(librarySrc, "CharacterModelLibrary.cs readable");
                Check.NotNull(assemblerSrc, "CharacterAssembler.cs readable");
                Check.NotNull(pcSrc, "ProceduralCharacter.cs readable");
                string library = StripComments(librarySrc);
                string assembler = StripComments(assemblerSrc);
                string pc = StripComments(pcSrc);

                string paintBody = MethodBody(library, "public static int Paint(Renderer renderer, CharacterPalette palette)");
                Check.True(paintBody != null, "CharacterModelLibrary.Paint(Renderer, CharacterPalette) found");
                Check.True(paintBody.Contains("MaterialPropertyBlock"), "Paint uses a MaterialPropertyBlock");
                Check.True(paintBody.Contains("SetPropertyBlock(block, slot)"), "Paint writes one property block per painted slot");
                Check.True(paintBody.Contains("renderer.sharedMaterials"), "Paint reads renderer.sharedMaterials (never renderer.material)");
                Check.True(paintBody.Contains("RoleOf(shared[slot])"), "Paint resolves the role per slot (prefix-independent)");
                Check.False(paintBody.Contains(".material"), "Paint never touches renderer.material (no material instances)");
                Check.False(paintBody.Contains(".sharedMaterial =") || paintBody.Contains(".sharedMaterials =") || paintBody.Contains("renderer.sharedMaterial\n") || paintBody.Contains("renderer.sharedMaterial;"), "Paint never assigns sharedMaterial / sharedMaterials");
                foreach (string banned in new[] { ".material =", ".sharedMaterial =", ".sharedMaterials =", "new Material(", "Instantiate(", "renderer.material", "sharedMaterial[" })
                {
                    Check.False(library.Contains(banned), "CharacterModelLibrary: no '" + banned + "' (no shared-asset mutation / instancing)");
                }
                Check.False(assembler.Contains(".material") || assembler.Contains("sharedMaterial") || assembler.Contains("SetPropertyBlock") || assembler.Contains("new Material("), "CharacterAssembler never touches materials (painting is left to CharacterModelLibrary.Paint)");
                Check.True(pc.Contains("CharacterModelLibrary.Paint(_renderers, _recipe.Palette)"), "ProceduralCharacter paints the model renderers through CharacterModelLibrary.Paint(_renderers, _recipe.Palette)");
                Check.False(pc.Contains(".material =") || pc.Contains("new Material("), "ProceduralCharacter: no single-material assignment / material instantiation");
                Check.False(pc.Contains("_recipe.Palette.top =") || pc.Contains("Palette.top =") || pc.Contains("Palette.skin ="), "ProceduralCharacter never rewrites the recipe palette");
            }

            // ---- 3. assets: all 44 FBX bindings resolve; Shared/ + top-level layout is either the 575
            //         CustomerA/B proof (role-only M_CharShared_<role>) or Wave 5 Phase B' (87 mats:
            //         8 palette role-only + 78 grouped M_CharShared_<hex6>s<sm>_<role> + M_Darlene_top) ----
            if (root != null)
            {
                string matDir = Path.Combine(root, MaterialsRel);
                string resDir = Path.Combine(root, ResourcesRel);
                Check.True(Directory.Exists(matDir), "Art/Materials/Characters exists");
                Check.True(Directory.Exists(resDir), "Resources/Characters exists");

                // 3a. model keys + full role vocabulary: the 8 palette roles + every role bound by any FBX meta
                string manifestText = ReadText(Path.Combine(resDir, "character-models.json"));
                Check.NotNull(manifestText, "character-models.json readable");
                string[] fbxMetas = Directory.GetFiles(resDir, "*.fbx.meta", SearchOption.TopDirectoryOnly);
                Check.Equal(44, fbxMetas.Length, "44 model FBX metas under Resources/Characters");
                List<string> modelKeys = new List<string>();
                HashSet<string> roleVocab = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < PaletteRoles.Length; i++) roleVocab.Add(PaletteRoles[i]);
                for (int i = 0; i < fbxMetas.Length; i++)
                {
                    string key = Path.GetFileName(fbxMetas[i]);
                    key = key.Substring(0, key.Length - ".fbx.meta".Length);
                    modelKeys.Add(key);
                    string metaText = ReadText(fbxMetas[i]);
                    Check.NotNull(metaText, key + ".fbx.meta readable");
                    List<Binding> binds = ParseBindings(metaText);
                    Check.True(binds.Count > 0, key + ": FBX meta lists M_<role> material bindings (" + binds.Count + ")");
                    for (int b = 0; b < binds.Count; b++)
                    {
                        Check.True(binds[b].Role.Length > 0 && binds[b].Role.IndexOf('_') < 0, key + ": binding role token '" + binds[b].Role + "' is a single role");
                        roleVocab.Add(binds[b].Role);
                    }
                }
                modelKeys.Sort(StringComparer.Ordinal);
                MatchCollection manifestKeyMatches = ManifestTopKey.Matches(manifestText);
                Check.Equal(modelKeys.Count, manifestKeyMatches.Count, "character-models.json has one top-level block per model FBX meta");
                for (int i = 0; i < manifestKeyMatches.Count; i++)
                {
                    string mk = manifestKeyMatches[i].Groups[1].Value;
                    Check.True(modelKeys.Contains(mk), "manifest key '" + mk + "' has a Resources/Characters/<key>.fbx.meta");
                }
                Check.True(roleVocab.Count >= 31, "role vocabulary covers all 44 models (" + roleVocab.Count + " roles = 8 palette + fixed roles bound by FBX metas)");

                List<string> sortedRoles = new List<string>(roleVocab);
                sortedRoles.Sort(StringComparer.Ordinal);
                for (int i = 0; i < sortedRoles.Count; i++)
                {
                    string role = sortedRoles[i];
                    Check.False(role.IndexOf('_') >= 0, "role token '" + role + "' has no underscore (RoleOf cuts at the last '_')");
                    Check.Equal(role, CharacterModelLibrary.RoleOf("M_CustomerA_" + role), "RoleOf(M_CustomerA_" + role + ")");
                    Check.Equal(role, CharacterModelLibrary.RoleOf("M_CustomerB_" + role), "RoleOf(M_CustomerB_" + role + ")");
                    Check.Equal(role, CharacterModelLibrary.RoleOf("M_Shared_" + role), "RoleOf(M_Shared_" + role + ")");
                    Check.Equal(role, CharacterModelLibrary.RoleOf("M_Character_" + role), "RoleOf(M_Character_" + role + ")");
                    Check.Equal(role, CharacterModelLibrary.RoleOf(SharedPrefix + role), "RoleOf(M_CharShared_" + role + ") (role-only shared form)");
                    Check.Equal(role, CharacterModelLibrary.RoleOf(SharedPrefix + "3a3a3as35_" + role), "RoleOf(M_CharShared_<group>_" + role + ") (grouped fixed form keeps the role last)");
                    Check.Equal(role, CharacterModelLibrary.RoleOf(MaterialNamed(SharedPrefix + "3a3a3as35_" + role)), "RoleOf(Material) for grouped shared " + role);
                    if (IsPaletteRoleToken(role)) Check.True(CharacterModelLibrary.IsPaletteRole(role), "palette role " + role + " is MPB-painted");
                    else Check.False(CharacterModelLibrary.IsPaletteRole(role), "fixed role " + role + " is never palette-painted");
                }

                HashSet<string> texturedOwnNames = TexturedOwnNamesFromManifest(manifestText);
                Check.True(texturedOwnNames.Contains("M_Darlene_top"), "character-models.json declares the Darlene.top texture -> M_Darlene_top");

                // 3b. index every .mat under Art/Materials/Characters/** by GUID (metadata + Shared/ + top level)
                string sharedDir = Path.Combine(matDir, "Shared");
                Check.True(Directory.Exists(sharedDir), "Art/Materials/Characters/Shared exists (575 proof: 16 mats; Phase B': 86)");
                string sharedDirPrefix = sharedDir + Path.DirectorySeparatorChar;
                string[] metaFiles = Directory.GetFiles(matDir, "*.mat.meta", SearchOption.AllDirectories);
                Dictionary<string, MatFile> guidToMat = new Dictionary<string, MatFile>(StringComparer.OrdinalIgnoreCase);
                List<MatFile> shared = new List<MatFile>();
                List<MatFile> topLevel = new List<MatFile>();
                for (int i = 0; i < metaFiles.Length; i++)
                {
                    string matPath = metaFiles[i].Substring(0, metaFiles[i].Length - ".meta".Length);
                    if (!File.Exists(matPath)) continue;
                    bool isShared = matPath.StartsWith(sharedDirPrefix, StringComparison.Ordinal);
                    MatFile mat = ParseMatFile(matPath, isShared);
                    if (mat.Guid != null) guidToMat[mat.Guid] = mat;
                    if (isShared) shared.Add(mat);
                    else topLevel.Add(mat);
                }
                Check.True(guidToMat.Count >= 16, "material GUID index built (" + guidToMat.Count + " .mat under Art/Materials/Characters; 575 in the CustomerA/B proof state, 87 after Phase B')");
                Check.Equal(metaFiles.Length, guidToMat.Count, "every .mat under Art/Materials/Characters/** has a readable, unique GUID");
                Check.True(shared.Count >= 16, "Shared/ holds at least the 16 CustomerA/B proof mats (" + shared.Count + " mats)");

                // 3c. every indexed material is plain URP Lit (0 keywords, _Color == _BaseColor, smoothness in
                //     the role-table range, no CharacterTone)
                for (int i = 0; i < topLevel.Count; i++) CheckMaterialContent(topLevel[i], "top-level");
                for (int i = 0; i < shared.Count; i++) CheckMaterialContent(shared[i], "Shared/");

                // 3d. top-level: no CustomerA/CustomerB mat may remain; every top-level mat is either a manifest
                //     textured M_<Key>_<role> (non-null _BaseMap) or a legacy per-model M_<Key>_<role>
                int texturedTopLevel = 0;
                List<string> legacyTopLevel = new List<string>();
                for (int i = 0; i < topLevel.Count; i++)
                {
                    MatFile m = topLevel[i];
                    Check.False(m.Name.StartsWith("M_CustomerA_", StringComparison.Ordinal) || m.Name.StartsWith("M_CustomerB_", StringComparison.Ordinal),
                        "no top-level CustomerA/CustomerB material may remain (" + m.Name + ") - both proofs resolve them via Shared/");
                    if (texturedOwnNames.Contains(m.Name))
                    {
                        Check.True(m.HasBaseMap, "textured top-level material '" + m.Name + "' has a non-null _BaseMap");
                        texturedTopLevel++;
                        continue;
                    }
                    string ownKey, ownRole;
                    bool ownShape = TryParseOwnName(m.Name, modelKeys, out ownKey, out ownRole);
                    Check.True(ownShape, "top-level material '" + m.Name + "' is a manifest textured M_<Key>_<role> or a legacy per-model M_<Key>_<role> (key of the 44 models, role = RoleOf(name))");
                    Check.True(roleVocab.Contains(ownRole), "legacy top-level material '" + m.Name + "' role '" + ownRole + "' is in the 44-model FBX role vocabulary");
                    Check.False(m.HasBaseMap, "legacy top-level material '" + m.Name + "' is untextured (only manifest 'textures' slots stay per key)");
                    legacyTopLevel.Add(m.Name);
                }
                foreach (string texturedName in texturedOwnNames)
                {
                    bool found = false;
                    for (int i = 0; i < topLevel.Count; i++) if (string.Equals(topLevel[i].Name, texturedName, StringComparison.Ordinal)) { found = true; break; }
                    Check.True(found, "manifest textured material '" + texturedName + "' exists at top level (non-null _BaseMap)");
                }

                // 3e. Shared/: M_CharShared_<role> (palette placeholders + 575 role-only fixed) or
                //     M_CharShared_<group>_<role> (Phase B' grouped fixed; group = <rrggbb>s<sm>)
                Dictionary<string, MatFile> paletteShared = new Dictionary<string, MatFile>(StringComparer.Ordinal);
                List<MatFile> groupedFixed = new List<MatFile>();
                List<MatFile> roleOnlyFixed = new List<MatFile>();
                for (int i = 0; i < shared.Count; i++)
                {
                    MatFile m = shared[i];
                    string role, group;
                    bool shape = TryParseSharedName(m.Name, out role, out group);
                    Check.True(shape, "Shared material '" + m.Name + "' is named M_CharShared_<role> or M_CharShared_<group>_<role> (group = <rrggbb>s<sm>, e.g. 3a3a3as35)");
                    Check.Equal(role, CharacterModelLibrary.RoleOf(m.Name), "Shared material '" + m.Name + "': RoleOf(name) equals the parsed role '" + role + "'");
                    Check.True(roleVocab.Contains(role), "Shared material '" + m.Name + "' role '" + role + "' is in the 44-model role vocabulary (" + roleVocab.Count + " roles)");
                    if (IsPaletteRoleToken(role))
                    {
                        Check.True(group == null, "palette-role Shared material '" + m.Name + "' is role-only M_CharShared_<role> (baked colour is a placeholder, MPB paints it)");
                        MatFile prev;
                        Check.False(paletteShared.TryGetValue(role, out prev), "palette role '" + role + "' has exactly one Shared material ('" + m.Name + "' vs '" + (prev != null ? prev.Name : "") + "')");
                        paletteShared[role] = m;
                        continue;
                    }
                    if (group == null)
                    {
                        roleOnlyFixed.Add(m);
                        continue;
                    }
                    int er, eg, eb, esm;
                    bool decoded = TryDecodeGroup(group, out er, out eg, out eb, out esm);
                    Check.True(decoded, "Shared material '" + m.Name + "': group '" + group + "' decodes as <rrggbb>s<sm>");
                    Check.True(m.HasBaseColor && m.HasSmoothness, "Shared material '" + m.Name + "' carries _BaseColor and _Smoothness for its group decode");
                    int ar = (int)Math.Round(m.BaseR * 255.0, MidpointRounding.AwayFromZero);
                    int ag = (int)Math.Round(m.BaseG * 255.0, MidpointRounding.AwayFromZero);
                    int ab = (int)Math.Round(m.BaseB * 255.0, MidpointRounding.AwayFromZero);
                    int asm = (int)Math.Round(m.Smoothness * 100.0, MidpointRounding.AwayFromZero);
                    Check.Equal(er, ar, "Shared material '" + m.Name + "': group hex R " + er + " (0x" + GroupHex(er, eg, eb) + ") == round(_BaseColor.r*255) " + ar + " (zero-delta colour)");
                    Check.Equal(eg, ag, "Shared material '" + m.Name + "': group hex G " + eg + " (0x" + GroupHex(er, eg, eb) + ") == round(_BaseColor.g*255) " + ag + " (zero-delta colour)");
                    Check.Equal(eb, ab, "Shared material '" + m.Name + "': group hex B " + eb + " (0x" + GroupHex(er, eg, eb) + ") == round(_BaseColor.b*255) " + ab + " (zero-delta colour)");
                    Check.Equal(esm, asm, "Shared material '" + m.Name + "': group smoothness " + esm + " == round(_Smoothness*100) " + asm + " (zero-delta smoothness)");
                    groupedFixed.Add(m);
                }
                for (int i = 0; i < PaletteRoles.Length; i++)
                {
                    Check.True(paletteShared.ContainsKey(PaletteRoles[i]), "Shared/ has the palette placeholder " + SharedPrefix + PaletteRoles[i] + " (role-only, " + PaletteRoles.Length + " palette roles)");
                }

                // 3f. layout consistency: Phase B' (grouped fixed mats) and the 575 proof (role-only + legacy
                //     top-level mats) never mix; after Phase B' legacy top-level mats are gone
                bool bPrimeLayout = groupedFixed.Count > 0;
                bool legacyLayout = legacyTopLevel.Count > 0;
                string legacyExample = legacyLayout ? legacyTopLevel[0] : "none";
                Check.False(bPrimeLayout && legacyLayout,
                    "consistent layout: Phase B' grouped fixed Shared/ mats (" + groupedFixed.Count + ") and legacy top-level per-model mats (" + legacyTopLevel.Count + ", e.g. '" + legacyExample + "') never coexist - a Phase B' build removes every top-level mat except the manifest textured ones");
                if (bPrimeLayout)
                {
                    Check.Equal(0, roleOnlyFixed.Count, "Phase B' layout: every fixed-role Shared/ material is grouped M_CharShared_<hex>s<sm>_<role> (role-only fixed found: " + (roleOnlyFixed.Count > 0 ? roleOnlyFixed[0].Name : "none") + ")");
                }
                else
                {
                    Check.True(legacyLayout, "CustomerA/B proof layout: legacy top-level per-model mats present (" + legacyTopLevel.Count + ") when no Phase B' grouped fixed mats exist");
                    for (int i = 0; i < roleOnlyFixed.Count; i++)
                    {
                        string fixedRole = CharacterModelLibrary.RoleOf(roleOnlyFixed[i].Name);
                        Check.True(ContainsToken(FixedCustomerRoles, fixedRole),
                            "role-only fixed Shared material '" + roleOnlyFixed[i].Name + "' is one of the 8 CustomerA/B fixed roles (cuff, eye, hatMesh, mouth, sclera, sole, stubble, woodDark) in the 575 proof layout");
                    }
                }
                string layoutName = bPrimeLayout ? "Phase B' grouped (87-mat target)" : "CustomerA/B proof role-only (575)";
                Console.WriteLine("  materials: " + guidToMat.Count + " indexed, Shared/ " + shared.Count + " mats (" + paletteShared.Count + " palette + " + groupedFixed.Count + " grouped fixed + " + roleOnlyFixed.Count + " role-only fixed), top-level " + topLevel.Count + " (" + texturedTopLevel + " textured + " + legacyTopLevel.Count + " legacy), layout " + layoutName);

                // 3g. every FBX slot binding of every model resolves by GUID to an existing .mat and keeps its role
                int totalBindings = 0;
                int unresolved = 0;
                for (int k = 0; k < modelKeys.Count; k++)
                {
                    string key = modelKeys[k];
                    List<Binding> bindings = ParseBindings(ReadText(Path.Combine(resDir, key + ".fbx.meta")));
                    totalBindings += bindings.Count;
                    for (int b = 0; b < bindings.Count; b++)
                    {
                        Binding bind = bindings[b];
                        MatFile resolved;
                        bool ok = guidToMat.TryGetValue(bind.Guid, out resolved);
                        if (!ok) unresolved++;
                        Check.True(ok, key + ": binding role '" + bind.Role + "' guid " + bind.Guid + " resolves to an existing .mat under Art/Materials/Characters/** (top level or Shared/)");
                        Check.Equal(bind.Role, CharacterModelLibrary.RoleOf(resolved.Name), key + ": resolved material '" + resolved.Name + "' (role " + bind.Role + ") keeps the role token after the last '_'");
                        if (resolved.Shared && bind.Role != null)
                        {
                            Check.True(resolved.Name.StartsWith(SharedPrefix, StringComparison.Ordinal), key + ": bound Shared material '" + resolved.Name + "' uses the " + SharedPrefix + "<role> / " + SharedPrefix + "<group>_<role> naming");
                        }
                    }
                }
                Check.True(totalBindings == 582, "582 FBX slot bindings across the 44 models (unchanged by consolidation; got " + totalBindings + ")");
                Console.WriteLine("  models: " + modelKeys.Count + " FBX metas, " + totalBindings + " slot bindings, " + unresolved + " unresolved, " + roleVocab.Count + " roles in vocabulary");

                // 3h. CustomerA / CustomerB specifics: required palette roles bound, one material never serves two roles
                string[] keys = { "CustomerA", "CustomerB" };
                string[] metas = { CustomerARel, CustomerBRel };
                string[][] required = { CustomerARequired, CustomerBRequired };
                for (int k = 0; k < keys.Length; k++)
                {
                    string metaText = ReadText(Path.Combine(root, metas[k].Replace('/', Path.DirectorySeparatorChar)));
                    Check.NotNull(metaText, keys[k] + ".fbx.meta readable");
                    List<Binding> bindings = ParseBindings(metaText);
                    Check.True(bindings.Count >= 12, keys[k] + ": role bindings parsed (" + bindings.Count + ")");
                    Dictionary<string, string> roleToMat = new Dictionary<string, string>(StringComparer.Ordinal);
                    Dictionary<string, string> guidToRole = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    for (int b = 0; b < bindings.Count; b++)
                    {
                        Binding bind = bindings[b];
                        Check.True(bind.Role.Length > 0 && bind.Role.IndexOf('_') < 0, keys[k] + ": binding role token '" + bind.Role + "' is a single role");
                        MatFile resolved;
                        Check.True(guidToMat.TryGetValue(bind.Guid, out resolved), keys[k] + ": role '" + bind.Role + "' guid " + bind.Guid + " resolves to an existing .mat under Art/Materials/Characters/** (top level or Shared/)");
                        string matName = resolved.Name;
                        Check.Equal(bind.Role, CharacterModelLibrary.RoleOf(matName), keys[k] + ": resolved material '" + matName + "' (role " + bind.Role + ") keeps the role token after the last '_'");
                        string prevRole;
                        if (guidToRole.TryGetValue(bind.Guid, out prevRole))
                        {
                            Check.Equal(prevRole, bind.Role, keys[k] + ": one material must not serve two different roles (" + prevRole + " vs " + bind.Role + " -> " + matName + ")");
                        }
                        else guidToRole[bind.Guid] = bind.Role;
                        roleToMat[bind.Role] = matName;
                    }
                    for (int r = 0; r < required[k].Length; r++)
                    {
                        Check.True(roleToMat.ContainsKey(required[k][r]), keys[k] + ": required role '" + required[k][r] + "' is bound");
                    }
                    Console.WriteLine("  " + keys[k] + ": " + bindings.Count + " role bindings -> " + roleToMat.Count + " materials, all resolve (" + (bPrimeLayout ? "Phase B' grouped shared layout" : "CustomerA/B proof role-only shared layout") + ")");
                }
            }
            else
            {
                Console.WriteLine("  assets not found from the working directory - disk checks skipped (pure + runtime paint checks ran)");
            }
        }

        private static Material MaterialNamed(string name)
        {
            return FakeMat(name);
        }
    }
}
