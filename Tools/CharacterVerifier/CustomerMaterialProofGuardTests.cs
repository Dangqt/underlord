// Review-readiness guard for Antigravity's gated CustomerA / CustomerB material consolidation proof
// (docs/team/antigravity-sync.md, "Gated CustomerA/CustomerB Material Consolidation Proof"; main agent
// review checklist in docs/notebooks/juno.md). READ-ONLY contract: no material / asset / script is edited
// here. The guard describes what the proof must keep true whether the 30 customer materials stay
// per-model or collapse onto shared role materials under Art/Materials/Characters/Shared/:
//
//   1. Role mapping is stable: CharacterModelLibrary.RoleOf resolves M_CustomerA_<role>, M_CustomerB_<role>
//      and any "<anything>_<role>" shared material name to the same role token; ModelKeyFor keeps
//      CustomerA / CustomerB on the seed low bit and both keys stay registered with their authored heights.
//   2. Paint is per-instance and non-destructive: it writes MaterialPropertyBlock slots (_BaseColor +
//      _Color) on the renderer and never mutates shared material assets; the paint path in
//      CharacterModelLibrary / CharacterAssembler / ProceduralCharacter contains no material assignment
//      or instantiation.
//   3. Every CustomerA / CustomerB FBX role binding (Resources/Characters/Customer*.fbx.meta external
//      objects) resolves by GUID to an existing .mat under Art/Materials/Characters (top level or
//      Shared/) whose name maps back to the same role, and no resolved material serves two roles.
//   4. Two customer instances painted with two different recipes keep distinct per-instance colours even
//      when their renderers share the exact same Material objects (the consolidated scenario), and the
//      shared materials stay untouched.
using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Gameplay.Characters;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CustomerMaterialProofGuardTests
    {
        private const string MaterialsRel = "Assets/_Project/Art/Materials/Characters";
        private const string CustomerARel = "Assets/_Project/Resources/Characters/CustomerA.fbx.meta";
        private const string CustomerBRel = "Assets/_Project/Resources/Characters/CustomerB.fbx.meta";
        private const string LibraryRel = "Assets/_Project/Scripts/Gameplay/Characters/CharacterModelLibrary.cs";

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
                // per-model names (current layout)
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

            // ---- 3. customer role bindings resolve to existing material assets (current or Shared layout) ----
            if (root != null)
            {
                string matDir = Path.Combine(root, MaterialsRel);
                Check.True(Directory.Exists(matDir), "Art/Materials/Characters exists");
                Dictionary<string, string> guidToMat = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] metaFiles = Directory.GetFiles(matDir, "*.mat.meta", SearchOption.AllDirectories);
                for (int i = 0; i < metaFiles.Length; i++)
                {
                    string meta = ReadText(metaFiles[i]);
                    if (meta == null) continue;
                    string[] lines = meta.Replace("\r", "").Split('\n');
                    for (int l = 0; l < lines.Length; l++)
                    {
                        if (!lines[l].StartsWith("guid:", StringComparison.Ordinal)) continue;
                        string guid = lines[l].Substring(5).Trim();
                        if (guid.Length > 0) guidToMat[guid] = metaFiles[i].Substring(0, metaFiles[i].Length - ".meta".Length);
                        break;
                    }
                }
                Check.True(guidToMat.Count > 500, "material GUID index built (" + guidToMat.Count + " .mat under Art/Materials/Characters)");
                string sharedDir = Path.Combine(matDir, "Shared");
                int sharedCount = Directory.Exists(sharedDir) ? Directory.GetFiles(sharedDir, "*.mat", SearchOption.AllDirectories).Length : 0;
                Console.WriteLine("  materials: " + guidToMat.Count + " indexed, Shared/ " + (Directory.Exists(sharedDir) ? sharedCount + " mats" : "absent (per-model layout)"));

                // any material that already lives in Shared/ must still resolve to a single integration role by name
                if (sharedCount > 0)
                {
                    string[] sharedFiles = Directory.GetFiles(sharedDir, "*.mat", SearchOption.AllDirectories);
                    for (int i = 0; i < sharedFiles.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(sharedFiles[i]);
                        string role = CharacterModelLibrary.RoleOf(name);
                        bool known = false;
                        for (int r = 0; r < allRoles.Length; r++) if (allRoles[r] == role) known = true;
                        Check.True(known, "Shared material '" + name + "' ends with a known role token (RoleOf -> '" + role + "') so Paint can colour it per instance");
                    }
                }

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
                        string matPath;
                        Check.True(guidToMat.TryGetValue(bind.Guid, out matPath), keys[k] + ": role '" + bind.Role + "' guid " + bind.Guid + " resolves to an existing .mat under Art/Materials/Characters/** (top level or Shared/)");
                        string matName = Path.GetFileNameWithoutExtension(matPath);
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
                    Console.WriteLine("  " + keys[k] + ": " + bindings.Count + " role bindings -> " + roleToMat.Count + " materials, all resolve (" + (sharedCount > 0 ? "shared layout present" : "per-model layout") + ")");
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
