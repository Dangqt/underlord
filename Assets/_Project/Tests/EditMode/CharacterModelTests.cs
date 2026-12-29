using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;

namespace Underlord.Core.Tests
{
    /// <summary>
    /// T-054 / T-077 / L2-07 EditMode checks for the Blender-authored character models in
    /// Resources/Characters/ (Player, Darlene, Randy, Shopkeeper, Cop, CustomerA, CustomerB, Botanist)
    /// and the ProceduralCharacter model path. These run against the REAL imported FBX assets, so they are
    /// the Unity-side verification of: Resources paths, the "&lt;Key&gt;" root + "Head" child hierarchy,
    /// the neck-pivot origin of Head, orientation (upright, feet at y=0), uniform scaling to
    /// recipe.Height, the material names produced by CharacterImportBuilder (untextured slots share role materials
    /// under Art/Materials/Characters/Shared/: palette roles M_CharShared_&lt;role&gt;, fixed roles
    /// M_CharShared_&lt;group&gt;_&lt;role&gt; (Plan B', e.g. M_CharShared_3a3a3as35_glasses) or role-only
    /// M_CharShared_&lt;role&gt; (the CustomerA/CustomerB proof set); only textured roles keep M_&lt;Key&gt;_&lt;role&gt;
    /// — Darlene top. The non-customer presets on main are still on the pre-consolidation per-model
    /// M_&lt;Key&gt;_&lt;role&gt; layout until the Plan B' builder runs, so each preset must be uniformly one layout),
    /// the MaterialPropertyBlock palette paint (8 palette roles only), the split limb children
    /// (LegL/LegR on Darlene; LegL/LegR/ArmL/ArmR on CustomerA/CustomerB/Cop/Botanist; none on
    /// Player/Randy/Shopkeeper), the CharacterWalkAnimator hook (T-077) and Rosa the Botanist
    /// (L2-07: 8th model key "Botanist", 1.66 m, 6 renderers, 4 limbs, nameplate "Rosa").
    ///
    /// L2-07 note: CharacterImportBuilder (Mika, L2-05) carries the model-key list; until it adds
    /// Botanist and Unity re-imports, the Botanist rows here (and ImportedMaterialAssets_AreMapped)
    /// fail on the un-remapped Botanist materials. The main agent runs the importer + these tests in
    /// the same chain.
    ///
    /// CANONICAL COPY: Assets/_Project/Tests/EditMode/CharacterModelTests.cs. A byte-identical mirror
    /// lives at Tools/CharacterVerifier/UnityEditMode/CharacterModelTests.cs (keep both in sync with
    /// `cmp`). The file needs "UL.Gameplay" in the references of
    /// Assets/_Project/Tests/EditMode/UL.Tests.EditMode.asmdef. CharacterVerifier does not compile it
    /// (the harness has no Unity Resources / NUnit).
    /// Nothing here creates materials or modifies assets: spawns are destroyed in TearDown.
    /// </summary>
    [TestFixture]
    public class CharacterModelTests
    {
        private const string ModelsFolder = "Characters/";

        private static readonly string[] PresetKeys = { "Player", "Darlene", "Randy", "Shopkeeper", "Cop", "CustomerA", "CustomerB", "Botanist" };

        // Wave 5 (docs/design/character-material-consolidation.md §2.1 / §5a / §5c): material consolidation.
        // Plan B′ binds every untextured slot to a shared role material under Art/Materials/Characters/Shared/:
        //   palette roles (8)  -> M_CharShared_<role>                                e.g. M_CharShared_skin
        //   fixed roles (23)   -> M_CharShared_<group>_<role>                       e.g. M_CharShared_3a3a3as35_glasses
        //                         <group> = "<6 hex>s<smoothness digits>" (regex below)
        //   textured roles     -> M_<Key>_<role> (own name)                         Darlene top = M_Darlene_top
        // The live main working tree is mid-rollout: CustomerA/CustomerB use the 16-material shared proof set
        // (role-only M_CharShared_<role> for palette + fixed roles) while Player/Darlene/Randy/Shopkeeper/Cop/
        // Botanist still bind per-model M_<Key>_<role> materials. The test therefore accepts both the legacy
        // per-model layout and the shared layout, but demands each preset be uniformly one of the two: once a
        // preset has any shared slot, every non-textured slot on it must be shared (own-name only for textured
        // roles); a fixed role is accepted as role-only M_CharShared_<role> (CustomerA/B proof / Phase B shape)
        // or grouped M_CharShared_<group>_<role> (Plan B′); legacy own-name is accepted only as a whole-preset layout.
        private const string SharedMaterialPrefix = "M_CharShared_";
        private const string MaterialFolderPath = "Assets/_Project/Art/Materials/Characters/";
        private const string SharedMaterialFolderPath = MaterialFolderPath + "Shared/";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string CharacterToneShaderName = "Underlord/CharacterTone";
        private const string CharacterTonePropertyName = "CharacterTone";
        private const float ColorEpsilon = 1e-5f;
        private const float SmoothnessEpsilon = 1e-3f;
        private const string DarleneTopMaterialName = "M_Darlene_top";

        // Plan B′ fixed-role group token: 6 hex digits + 's' + 1-2 smoothness digits (e.g. 3a3a3as35); case-insensitive.
        private static readonly Regex SharedFixedGroupPattern = new Regex("^[0-9a-f]{6}s[0-9]{1,2}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // §5a measured palette role counts per preset, in PresetKeys order (7, 6, 7, 7, 8, 8, 6, 8).
        private static readonly int[] ExpectedPaletteRoleCounts = { 7, 6, 7, 7, 8, 8, 6, 8 };

        private sealed class PresetRoleTable
        {
            public readonly string[] PaletteRoles;
            public readonly string[] FixedRoles;
            public readonly string[] TexturedRoles;

            public PresetRoleTable(string[] paletteRoles, string[] fixedRoles, string[] texturedRoles)
            {
                PaletteRoles = paletteRoles;
                FixedRoles = fixedRoles;
                TexturedRoles = texturedRoles;
            }

            public HashSet<string> AllRoles()
            {
                HashSet<string> all = new HashSet<string>(System.StringComparer.Ordinal);
                for (int i = 0; i < PaletteRoles.Length; i++) all.Add(PaletteRoles[i]);
                for (int i = 0; i < FixedRoles.Length; i++) all.Add(FixedRoles[i]);
                return all;
            }

            public bool IsTextured(string role)
            {
                return System.Array.IndexOf(TexturedRoles, role) >= 0;
            }
        }

        // §5a / §2.1 expected role sets per preset (bound roles unchanged by consolidation). Counts:
        // Player 12, Darlene 21, Randy 13, Shopkeeper 18, Cop 16, CustomerA 16, CustomerB 12, Botanist 19.
        // Textured roles: Darlene top only (T_Char_FlannelPlaid, M_Darlene_top); none on the other 7 presets.
        private static readonly Dictionary<string, PresetRoleTable> PresetRoles = new Dictionary<string, PresetRoleTable>(System.StringComparer.Ordinal)
        {
            { "Player", new PresetRoleTable(
                new[] { "accessory", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "eye", "lapel", "mouth", "sclera", "sole" },
                new string[0]) },
            { "Darlene", new PresetRoleTable(
                new[] { "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "bottle", "bottleCap", "capBill", "cuff", "eye", "hat", "hatMesh", "label", "mouth", "patch", "sclera", "sole", "undershirt", "wood", "woodDark" },
                new[] { "top" }) },
            { "Randy", new PresetRoleTable(
                new[] { "apron", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "eye", "mouth", "sclera", "shirt", "sole", "woodDark" },
                new string[0]) },
            { "Shopkeeper", new PresetRoleTable(
                new[] { "apron", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "belt", "cuff", "eye", "glasses", "lens", "metal", "mouth", "sclera", "sole", "stubble", "woodDark" },
                new string[0]) },
            { "Cop", new PresetRoleTable(
                new[] { "accessory", "apron", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "belt", "eye", "gold", "metal", "mouth", "sclera", "sole", "woodDark" },
                new string[0]) },
            { "CustomerA", new PresetRoleTable(
                new[] { "accessory", "apron", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "cuff", "eye", "hatMesh", "mouth", "sclera", "sole", "stubble", "woodDark" },
                new string[0]) },
            { "CustomerB", new PresetRoleTable(
                new[] { "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "cuff", "eye", "mouth", "sclera", "sole", "woodDark" },
                new string[0]) },
            { "Botanist", new PresetRoleTable(
                new[] { "accessory", "apron", "bottom", "hair", "shoes", "skin", "top", "topAccent" },
                new[] { "cuff", "eye", "hat", "label", "metal", "mouth", "patch", "sclera", "sole", "wood", "woodDark" },
                new string[0]) },
        };

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            CharacterModelLibrary.ResetCache();
            _spawned.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            }
            _spawned.Clear();
            CharacterModelLibrary.ResetCache();
        }

        private GameObject Track(GameObject go)
        {
            _spawned.Add(go);
            return go;
        }

        // ---------------------------------------------------------------------------------------------
        //  Imported assets
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ModelPrefabs_AllEightLoad_WithRootBodyAndHeadChild()
        {
            CollectionAssert.AreEqual(PresetKeys, CharacterModelLibrary.Keys, "the 8 model keys (L2-07 adds Botanist)");
            for (int i = 0; i < PresetKeys.Length; i++)
            {
                string key = PresetKeys[i];
                GameObject prefab = CharacterModelLibrary.Load(key);
                Assert.IsNotNull(prefab, "Resources.Load('" + ModelsFolder + key + "') returned null — is " + key + ".fbx under Assets/_Project/Resources/Characters and imported as a GameObject?");

                Renderer body = prefab.GetComponent<Renderer>();
                Assert.IsNotNull(body, key + ": the Body mesh renderer must sit on the FBX root object");
                Assert.IsNotNull(body.sharedMaterials != null && body.sharedMaterials.Length > 0 ? body : null, key + ": body has material slots");

                Transform head = CharacterModelLibrary.FindDescendant(prefab.transform, "Head");
                Assert.IsNotNull(head, key + ": child transform named 'Head' (the neck pivot)");
                Assert.IsNotNull(head.GetComponent<Renderer>(), key + ": 'Head' carries the head/hair/hat renderer");

                // Head origin is the neck pivot at (0, 1.50 * height/1.80, 0): ~1.40..1.54 m, on the centre line
                Vector3 hp = head.localPosition;
                Assert.That(hp.y, Is.InRange(1.30f, 1.60f), key + ": 'Head' local y should be the neck pivot (~1.50 * height/1.80); got " + hp);
                Assert.That(Mathf.Abs(hp.x), Is.LessThan(0.05f), key + ": 'Head' local x should be ~0; got " + hp);
                Assert.That(Mathf.Abs(hp.z), Is.LessThan(0.05f), key + ": 'Head' local z should be ~0 (is the FBX root rotated by the importer?); got " + hp);

                // natural scale: the root must not carry the character's height as scale
                Assert.That(prefab.transform.localScale.x, Is.InRange(0.99f, 1.01f), key + ": FBX root scale should be ~1 (FBX_SCALE_ALL + metres); got " + prefab.transform.localScale);
            }
        }

        [Test]
        public void ImportedMaterialAssets_AreMappedTo_M_Key_Role()
        {
            HashSet<string> allSharedNames = new HashSet<string>(System.StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> sharedNamesByRole = new Dictionary<string, HashSet<string>>(System.StringComparer.Ordinal);
            HashSet<string> allSharedRoleTokens = new HashSet<string>(System.StringComparer.Ordinal);
            HashSet<string> allTexturedNames = new HashSet<string>(System.StringComparer.Ordinal);
            HashSet<string> allOwnNonTexturedNames = new HashSet<string>(System.StringComparer.Ordinal);
            HashSet<string> sharedLayoutRoleUnion = new HashSet<string>(System.StringComparer.Ordinal);
            HashSet<string> allPresetRoleUnion = new HashSet<string>(System.StringComparer.Ordinal);
            int sharedLayoutKeys = 0;
            int legacyDistinctNamesExpected = 0;
            int nonTexturedSlotsTotal = 0;
            int sharedSlotsTotal = 0;
            int ownNonTexturedSlotsTotal = 0;

            for (int i = 0; i < PresetKeys.Length; i++)
            {
                string key = PresetKeys[i];
                PresetRoleTable roleTable = PresetRoles[key];
                Assert.IsNotNull(roleTable, key + ": expected role table present");
                Assert.AreEqual(ExpectedPaletteRoleCounts[i], roleTable.PaletteRoles.Length,
                    key + ": §5a palette role count for " + key + " (7,6,7,7,8,8,6,8)");
                GameObject prefab = CharacterModelLibrary.Load(key);
                Assert.IsNotNull(prefab, key + ": model not loaded");
                Renderer[] renderers = CharacterModelLibrary.CollectRenderers(prefab);
                Assert.GreaterOrEqual(renderers.Length, 2, key + ": body + head renderers");

                HashSet<string> expectedRoles = roleTable.AllRoles();
                for (int e = 0; e < roleTable.PaletteRoles.Length; e++) allPresetRoleUnion.Add(roleTable.PaletteRoles[e]);
                for (int f = 0; f < roleTable.FixedRoles.Length; f++) allPresetRoleUnion.Add(roleTable.FixedRoles[f]);

                HashSet<string> seenRoles = new HashSet<string>(System.StringComparer.Ordinal);
                HashSet<string> seenPaletteRoles = new HashSet<string>(System.StringComparer.Ordinal);
                int paletteSlots = 0;
                int sharedSlotsOnKey = 0;
                int ownNonTexturedSlotsOnKey = 0;
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material[] mats = renderers[r].sharedMaterials;
                    Assert.IsNotNull(mats, key + ": renderer " + r + " sharedMaterials");
                    for (int s = 0; s < mats.Length; s++)
                    {
                        Material m = mats[s];
                        Assert.IsNotNull(m, key + ": renderer " + r + " slot " + s + " is null");
                        string role = CharacterModelLibrary.RoleOf(m);
                        Assert.IsFalse(string.IsNullOrEmpty(role), key + ": material '" + m.name + "' has no role after the last '_'");
                        Assert.IsFalse(role.IndexOf('_') >= 0, key + ": role token '" + role + "' of material '" + m.name + "' must not contain '_'");
                        Assert.IsTrue(expectedRoles.Contains(role),
                            key + ": role '" + role + "' of material '" + m.name + "' is not one of the " + expectedRoles.Count + " roles bound by " + key);
                        bool paletteRole = CharacterModelLibrary.IsPaletteRole(role);
                        Assert.AreEqual(paletteRole, System.Array.IndexOf(roleTable.PaletteRoles, role) >= 0,
                            key + ": role '" + role + "' (" + m.name + ") palette classification must match the authored role table");

                        bool texturedRole = roleTable.IsTextured(role);
                        string ownName = "M_" + key + "_" + role;
                        bool ownExact = m.name == ownName;
                        bool sharedPrefix = m.name.StartsWith(SharedMaterialPrefix, System.StringComparison.Ordinal);
                        string assetPath = AssetDatabase.GetAssetPath(m);
                        string context = key + " role '" + role + "' (" + m.name + ")";

                        if (texturedRole)
                        {
                            // Textured roles never collapse: own M_<Key>_<role> under the top-level Characters folder
                            // (Darlene top -> M_Darlene_top, plaid _BaseMap, white _BaseColor).
                            Assert.IsTrue(ownExact,
                                context + ": textured role must be named '" + ownName + "' (own M_<Key>_<role> material), got '" + m.name + "'");
                            Assert.AreEqual(MaterialFolderPath + m.name + ".mat", assetPath,
                                context + ": textured material must live under '" + MaterialFolderPath + "' (not Shared/)");
                            allTexturedNames.Add(m.name);
                        }
                        else if (sharedPrefix)
                        {
                            // Shared role material (Plan B′ / CustomerA-B proof set): palette roles are exactly
                            // M_CharShared_<role>; fixed roles are M_CharShared_<group>_<role> (group regex) or,
                            // for the CustomerA/B proof set live on main, role-only M_CharShared_<role>.
                            Assert.IsTrue(IsValidSharedMaterialName(m.name, role, paletteRole),
                                context + ": shared material name must be "
                                + (paletteRole ? "'" + SharedMaterialPrefix + role + "' (palette)"
                                    : "'" + SharedMaterialPrefix + role + "' (role-only proof) or '" + SharedMaterialPrefix + "<group>_" + role + "' with <group> = \"<6 hex>s<1-2 digits>\"")
                                + ", got '" + m.name + "'");
                            Assert.IsTrue(assetPath.StartsWith(SharedMaterialFolderPath, System.StringComparison.Ordinal),
                                context + ": shared material must live under '" + SharedMaterialFolderPath + "', got '" + assetPath + "'");
                            sharedSlotsOnKey++;
                            sharedSlotsTotal++;
                            allSharedNames.Add(m.name);
                            allSharedRoleTokens.Add(role);
                            HashSet<string> namesForRole;
                            if (!sharedNamesByRole.TryGetValue(role, out namesForRole))
                            {
                                namesForRole = new HashSet<string>(System.StringComparer.Ordinal);
                                sharedNamesByRole[role] = namesForRole;
                            }
                            namesForRole.Add(m.name);
                        }
                        else
                        {
                            // Legacy per-model layout (pre-consolidation): M_<Key>_<role> under the top-level folder.
                            // Accepted only as a whole-preset layout (checked below) while the 6 non-customer presets
                            // have not been migrated yet; never mixed with shared slots on the same preset.
                            Assert.IsTrue(ownExact,
                                context + ": untextured slot must be a shared role material '"
                                + (paletteRole ? SharedMaterialPrefix + role : SharedMaterialPrefix + "<group>_" + role)
                                + "' (Plan B′) or the legacy per-model '" + ownName + "', got '" + m.name + "'");
                            Assert.AreEqual(MaterialFolderPath + m.name + ".mat", assetPath,
                                context + ": legacy per-model material must live under '" + MaterialFolderPath + "', got '" + assetPath + "'");
                            ownNonTexturedSlotsOnKey++;
                            ownNonTexturedSlotsTotal++;
                            allOwnNonTexturedNames.Add(m.name);
                        }

                        // Material content: URP Lit, no keywords, _Color == _BaseColor, smoothness per role, no textures
                        // except the textured role (checked in here), no CharacterTone.
                        AssertMaterialContent(m, role, texturedRole, context);

                        seenRoles.Add(role);
                        if (paletteRole)
                        {
                            seenPaletteRoles.Add(role);
                            paletteSlots++;
                        }
                        nonTexturedSlotsTotal += texturedRole ? 0 : 1;
                    }
                }

                Assert.GreaterOrEqual(paletteSlots, 4, key + ": expected several palette-role material slots on the imported model");
                // Roles bound per preset are unchanged by consolidation (shared M_CharShared_... or per-model
                // M_<Key>_<role> names all resolve to the same role tokens).
                Assert.AreEqual(JoinSorted(expectedRoles), JoinSorted(seenRoles),
                    key + ": role tokens bound by the imported model must match the authored table (" + expectedRoles.Count + " roles)");
                Assert.AreEqual(roleTable.PaletteRoles.Length, seenPaletteRoles.Count, key + ": distinct palette roles bound");
                Assert.AreEqual(ExpectedPaletteRoleCounts[i], seenPaletteRoles.Count, key + ": distinct palette role count matches §5a");
                Assert.IsTrue(sharedSlotsOnKey == 0 || ownNonTexturedSlotsOnKey == 0,
                    key + ": non-textured slots must be uniformly shared (M_CharShared_...) or uniformly legacy per-model (M_" + key + "_<role>); found "
                    + sharedSlotsOnKey + " shared and " + ownNonTexturedSlotsOnKey + " per-model");
                Assert.Greater(sharedSlotsOnKey + ownNonTexturedSlotsOnKey, 0, key + ": expected at least one non-textured slot");
                if (sharedSlotsOnKey > 0)
                {
                    sharedLayoutKeys++;
                    for (int e = 0; e < roleTable.PaletteRoles.Length; e++)
                    {
                        if (!roleTable.IsTextured(roleTable.PaletteRoles[e])) sharedLayoutRoleUnion.Add(roleTable.PaletteRoles[e]);
                    }
                    for (int f = 0; f < roleTable.FixedRoles.Length; f++) sharedLayoutRoleUnion.Add(roleTable.FixedRoles[f]);
                }
                else
                {
                    // Legacy layout: one distinct material name per non-textured role on this preset (a material
                    // can appear on several renderer slots of the same model, e.g. skin on body + head).
                    foreach (string role in expectedRoles)
                    {
                        if (!roleTable.IsTextured(role)) legacyDistinctNamesExpected++;
                    }
                }
            }

            // ---- distinct-name assertions, computed from the scan (both the 575 proof state and Plan B′) ----------------
            // Exactly one own-named textured material across the 8 presets: M_Darlene_top.
            Assert.AreEqual(1, allTexturedNames.Count, "exactly one own-named textured material across the 8 presets");
            Assert.IsTrue(allTexturedNames.Contains(DarleneTopMaterialName), "the textured material is '" + DarleneTopMaterialName + "'");
            // Every role bound by a shared-layout preset is covered by a shared material name (16 roles for the
            // CustomerA/CustomerB proof set today; 31 roles = 8 palette + 23 fixed once all 8 presets are shared).
            Assert.AreEqual(JoinSorted(sharedLayoutRoleUnion), JoinSorted(allSharedRoleTokens),
                "shared material role tokens must cover exactly the non-textured roles bound by the shared-layout presets");
            Assert.AreEqual(sharedLayoutKeys > 0, allSharedNames.Count > 0, "shared material names present iff a preset uses the shared layout");
            // Per role: palette roles have exactly one shared name (M_CharShared_<role>); fixed roles have at least one
            // (role-only in the proof set / Phase B, or one per colour+gloss signature in Plan B′). The distinct-name
            // count therefore follows from the scanned roles: == role tokens when role-only, >= when grouped.
            foreach (KeyValuePair<string, HashSet<string>> kv in sharedNamesByRole)
            {
                if (CharacterModelLibrary.IsPaletteRole(kv.Key))
                {
                    Assert.AreEqual(1, kv.Value.Count, "palette role '" + kv.Key + "' must map to exactly one shared material name ("
                        + SharedMaterialPrefix + kv.Key + "); got " + JoinSorted(kv.Value));
                    Assert.IsTrue(kv.Value.Contains(SharedMaterialPrefix + kv.Key),
                        "palette role '" + kv.Key + "' shared material must be '" + SharedMaterialPrefix + kv.Key + "'");
                }
                else
                {
                    Assert.GreaterOrEqual(kv.Value.Count, 1, "fixed role '" + kv.Key + "' has at least one shared material name");
                }
            }
            Assert.GreaterOrEqual(allSharedNames.Count, allSharedRoleTokens.Count, "at least one shared material name per shared role token");
            Assert.LessOrEqual(allSharedNames.Count, sharedSlotsTotal, "distinct shared names cannot exceed shared slots");
            Assert.AreEqual(legacyDistinctNamesExpected, allOwnNonTexturedNames.Count,
                "legacy per-model layout has one distinct M_<Key>_<role> name per non-textured role on its preset ("
                + legacyDistinctNamesExpected + " names over " + ownNonTexturedSlotsTotal + " slots)");
            Assert.AreEqual(nonTexturedSlotsTotal, sharedSlotsTotal + ownNonTexturedSlotsTotal,
                "every non-textured slot is either shared (" + sharedSlotsTotal + ") or legacy per-model (" + ownNonTexturedSlotsTotal + ")");
            if (sharedLayoutKeys == PresetKeys.Length)
            {
                // Plan B′ (or Phase B): all 8 presets migrated — every untextured slot is Shared; no M_<Key>_<role>
                // name remains outside the textured role; shared role tokens == union of all preset roles (31).
                Assert.AreEqual(0, allOwnNonTexturedNames.Count, "all presets shared: no untextured slot may keep an M_<Key>_<role> name");
                Assert.AreEqual(JoinSorted(allPresetRoleUnion), JoinSorted(allSharedRoleTokens),
                    "all presets shared: shared role tokens cover every role in the 8-preset table (8 palette + 23 fixed)");
                Assert.AreEqual(nonTexturedSlotsTotal, sharedSlotsTotal, "all presets shared: every non-textured slot uses a shared material");
            }
            else
            {
                // Mid-rollout on main today: CustomerA/CustomerB shared proof set + the other presets still per-model.
                Assert.Greater(sharedLayoutKeys, 0, "at least one preset on the shared layout");
                Assert.Greater(allOwnNonTexturedNames.Count, 0, "unmigrated presets still use legacy per-model material names");
            }
            System.Console.WriteLine("[CharacterModelTests] presets shared-layout=" + sharedLayoutKeys + "/" + PresetKeys.Length
                + ", distinct shared names=" + allSharedNames.Count + " over " + allSharedRoleTokens.Count + " role tokens"
                + ", textured own=" + allTexturedNames.Count + ", legacy per-model names=" + allOwnNonTexturedNames.Count
                + ", slots shared=" + sharedSlotsTotal + " legacy=" + ownNonTexturedSlotsTotal);
        }

        /// <summary>
        /// §5a shared material name rule. Palette roles: exactly M_CharShared_&lt;role&gt; (no group). Fixed roles:
        /// M_CharShared_&lt;group&gt;_&lt;role&gt; where &lt;group&gt; matches ^[0-9a-f]{6}s[0-9]{1,2}$ (Plan B′,
        /// e.g. M_CharShared_3a3a3as35_glasses), or role-only M_CharShared_&lt;role&gt; for the CustomerA/CustomerB
        /// proof set live on main (Phase A) / Phase B. Any other spelling is rejected.
        /// </summary>
        private static bool IsValidSharedMaterialName(string materialName, string role, bool paletteRole)
        {
            if (materialName == null || !materialName.StartsWith(SharedMaterialPrefix, System.StringComparison.Ordinal)) return false;
            string suffix = materialName.Substring(SharedMaterialPrefix.Length);
            if (paletteRole) return suffix == role;
            if (suffix == role) return true;
            int split = suffix.LastIndexOf('_');
            if (split <= 0 || split >= suffix.Length - 1) return false;
            string group = suffix.Substring(0, split);
            string tailRole = suffix.Substring(split + 1);
            return tailRole == role && SharedFixedGroupPattern.IsMatch(group);
        }

        /// <summary>Role-based URP Lit _Smoothness (same table as CharacterImportBuilder.SmoothnessFor).</summary>
        private static float ExpectedSmoothnessFor(string role)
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

        private static bool ColorsApproximatelyEqual(Color a, Color b, float epsilon)
        {
            return Mathf.Abs(a.r - b.r) <= epsilon && Mathf.Abs(a.g - b.g) <= epsilon
                && Mathf.Abs(a.b - b.b) <= epsilon && Mathf.Abs(a.a - b.a) <= epsilon;
        }

        private static void AssertMaterialContent(Material m, string role, bool texturedRole, string context)
        {
            Assert.IsNotNull(m.shader, context + ": material has a shader");
            Assert.AreEqual(LitShaderName, m.shader.name, context + ": material must use URP Lit");
            Assert.AreNotEqual(CharacterToneShaderName, m.shader.name, context + ": material must not use the legacy CharacterTone shader");
            Assert.IsFalse(m.HasProperty(CharacterTonePropertyName), context + ": material must not carry a CharacterTone property");
            string[] keywords = m.shaderKeywords;
            Assert.IsTrue(keywords == null || keywords.Length == 0,
                context + ": material must have no shader keywords (m_ValidKeywords empty); got " + (keywords == null ? 0 : keywords.Length));
            Assert.IsTrue(m.HasProperty("_BaseColor") && m.HasProperty("_Color"), context + ": material exposes _BaseColor and _Color");
            Color baseColor = m.GetColor("_BaseColor");
            Color legacyColor = m.GetColor("_Color");
            Assert.IsTrue(ColorsApproximatelyEqual(baseColor, legacyColor, ColorEpsilon),
                context + ": _Color " + legacyColor + " must equal _BaseColor " + baseColor);
            Assert.IsTrue(m.HasProperty("_Smoothness"), context + ": material exposes _Smoothness");
            float smoothness = m.GetFloat("_Smoothness");
            Assert.Greater(smoothness, 0f, context + ": _Smoothness must be > 0");
            Assert.That(smoothness, Is.EqualTo(ExpectedSmoothnessFor(role)).Within(SmoothnessEpsilon),
                context + ": _Smoothness must match the role table for '" + role + "'");
            if (texturedRole)
            {
                Assert.IsTrue(m.HasProperty("_BaseMap"), context + ": textured material exposes _BaseMap");
                Texture baseMap = m.GetTexture("_BaseMap");
                Assert.IsNotNull(baseMap, context + ": textured material must have a non-null _BaseMap (Darlene plaid)");
                Assert.IsTrue(ColorsApproximatelyEqual(baseColor, Color.white, ColorEpsilon),
                    context + ": textured material _BaseColor must be white; got " + baseColor);
            }
            else
            {
                string[] textureProps = m.GetTexturePropertyNames();
                for (int t = 0; t < textureProps.Length; t++)
                {
                    Assert.IsNull(m.GetTexture(textureProps[t]), context + ": untextured material must not bind texture '" + textureProps[t] + "'");
                }
                Assert.IsNull(m.GetTexture("_BaseMap"), context + ": untextured material _BaseMap must be null");
            }
        }

        private static string JoinSorted(HashSet<string> roles)
        {
            string[] arr = new string[roles.Count];
            roles.CopyTo(arr);
            System.Array.Sort(arr, System.StringComparer.Ordinal);
            return string.Join(",", arr);
        }

        // ---------------------------------------------------------------------------------------------
        //  ProceduralCharacter model path
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void SpawnPlayer_UsesModel_ScaleOne_NoNameplate()
        {
            CharacterRecipe recipe = CharacterPresets.Player();
            GameObject go = Track(CharacterAssembler.SpawnPlayer(null, new Vector3(1f, 0f, 2f), 0f));
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();

            Assert.IsTrue(pc.UsesModel, "Player must be built from the imported model");
            Assert.AreEqual("Player", pc.ModelKey, "ModelKey");
            Assert.IsTrue(pc.IsPlayer, "IsPlayer");
            Assert.AreEqual(0, go.GetComponentsInChildren<CharacterNameplate>(true).Length, "the player body never gets a nameplate");

            Transform model = go.transform.Find("Model");
            Assert.IsNotNull(model, "child 'Model' under the character root");
            Assert.That(model.localPosition, Is.EqualTo(Vector3.zero).Using(Vector3Approximately), "Model localPosition is zero");
            Assert.That(Quaternion.Angle(model.localRotation, Quaternion.identity), Is.LessThan(0.01f), "Model localRotation is identity");
            Assert.That(model.localScale.x, Is.EqualTo(recipe.Height / 1.80f).Within(1e-3f), "Model uniform scale = recipe.Height / 1.80");
            Assert.That(model.localScale.y, Is.EqualTo(model.localScale.x).Within(1e-4f), "uniform scale y");
            Assert.That(model.localScale.z, Is.EqualTo(model.localScale.x).Within(1e-4f), "uniform scale z");

            Transform fbxRoot = model.childCount == 1 ? model.GetChild(0) : null;
            Assert.IsNotNull(fbxRoot, "the instantiated FBX root is the single child of Model");
            Assert.AreEqual("Player", fbxRoot.name, "FBX root keeps its key name (clone suffix stripped)");
            Assert.IsNotNull(fbxRoot.Find("Head"), "FBX root has the 'Head' child");

            Assert.GreaterOrEqual(pc.Renderers.Length, 2, "body + head renderers (Player has no limb meshes: exactly 2)");
            Assert.AreEqual(2, pc.Renderers.Length, "Player: body + head renderers only");
            Assert.IsNotNull(pc.Renderers[0], "Renderers[0]");
            Assert.IsNotNull(pc.Renderers[1], "Renderers[1]");
            Assert.AreEqual(fbxRoot, pc.Renderers[0].transform, "Renderers[0] is the body (on the FBX root)");
            Assert.AreEqual("Head", pc.Renderers[1].transform.name, "Renderers[1] is the Head");
            Assert.IsNull(go.GetComponent<CharacterWalkAnimator>(), "Player has no limb meshes -> no CharacterWalkAnimator");

            Assert.IsNotNull(pc.HeadTransform, "HeadTransform");
            Assert.AreEqual("Head", pc.HeadTransform.name, "HeadTransform is the 'Head' child");
            Assert.AreEqual(fbxRoot, pc.HeadTransform.parent, "Head is parented to the FBX root");

            Assert.IsNotNull(pc.HeadAnchor, "HeadAnchor");
            Assert.AreEqual(go.transform, pc.HeadAnchor.parent, "HeadAnchor parented to the character root");
            Assert.That(pc.HeadAnchor.localPosition, Is.EqualTo(new Vector3(0f, recipe.Height + 0.17f, 0f)).Using(Vector3Approximately), "HeadAnchor at (0, Height + 0.17, 0)");

            Assert.IsNull(go.GetComponent<MeshFilter>(), "no procedural MeshFilter on the root in the model path");
            Assert.IsNull(go.GetComponent<MeshRenderer>(), "no procedural MeshRenderer on the root in the model path");

            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(col, "CapsuleCollider");
            Assert.That(col.height, Is.EqualTo(recipe.Height).Within(1e-3f), "collider height = recipe.Height");
            Assert.That(col.center.y, Is.EqualTo(recipe.Height * 0.5f).Within(1e-3f), "collider centre y");
            Assert.That(col.radius, Is.EqualTo(CharacterAssembler.ColliderRadius).Within(1e-4f), "collider radius");
        }

        [Test]
        public void SpawnAllPresets_UprightAtRecipeHeight_FeetOnGround_AndPalettePainted()
        {
            CharacterRecipe[] recipes =
            {
                CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(),
                CharacterPresets.Shopkeeper(), CharacterRecipeGenerator.Cop(3), CharacterPresets.Botanist()
            };
            for (int i = 0; i < recipes.Length; i++)
            {
                CharacterRecipe recipe = recipes[i];
                GameObject go = Track(CharacterAssembler.Spawn(recipe, null, Vector3.zero, 0f));
                ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
                string key = CharacterModelLibrary.ModelKeyFor(recipe);

                Assert.IsTrue(pc.UsesModel, recipe.Archetype + ": built from model " + key);
                Assert.AreEqual(key, pc.ModelKey, recipe.Archetype + ": ModelKey");
                Assert.IsNotNull(pc.HeadTransform, recipe.Archetype + ": HeadTransform");
                Assert.IsNotNull(pc.HeadTransform.GetComponent<Renderer>(), recipe.Archetype + ": Head renderer");

                // T-077: renderer counts + walk animator follow the split limb meshes of each model
                int expectedRenderers = key == "Darlene" ? 4 : ((key == "Cop" || key == "Botanist") ? 6 : 2);
                Assert.AreEqual(expectedRenderers, pc.Renderers.Length, key + ": renderers (body + head + split limbs)");
                CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
                if (key == "Darlene")
                {
                    Assert.IsNotNull(walk, "Darlene has leg meshes -> CharacterWalkAnimator");
                    Assert.IsTrue(walk.HasLimbs, "Darlene HasLimbs");
                    Assert.AreEqual(2, walk.LimbCount, "Darlene LimbCount (LegL, LegR)");
                    Assert.AreEqual("LegL,LegR", walk.LimbNames, "Darlene LimbNames");
                }
                else if (key == "Cop" || key == "Botanist")
                {
                    Assert.IsNotNull(walk, key + " has limb meshes -> CharacterWalkAnimator");
                    Assert.IsTrue(walk.HasLimbs, key + " HasLimbs");
                    Assert.AreEqual(4, walk.LimbCount, key + " LimbCount (LegL, LegR, ArmL, ArmR)");
                    Assert.AreEqual("LegL,LegR,ArmL,ArmR", walk.LimbNames, key + " LimbNames");
                }
                else
                {
                    Assert.IsTrue(walk == null || !walk.HasLimbs, key + ": no limb meshes -> no active walk animator");
                    Assert.IsNull(walk, key + ": no limb meshes -> no CharacterWalkAnimator component");
                }

                // orientation / scale (world-space bounds of the spawned, scaled model):
                // upright: height along +Y; feet at y=0; width and depth stay small; not lying on its back
                Bounds b = CombinedBounds(pc.Renderers);
                Assert.That(b.size.y, Is.InRange(recipe.Height * 0.85f, recipe.Height + 0.35f),
                    key + ": bounds height should be about recipe.Height " + recipe.Height + " (upright); got size " + b.size + " min " + b.min + " max " + b.max);
                Assert.That(b.min.y, Is.InRange(-0.05f, 0.06f), key + ": feet should rest on y=0; got bounds min.y " + b.min.y);
                Assert.That(b.size.x, Is.LessThan(1.2f), key + ": bounds width (x) too large — model rotated or over-scaled? " + b.size);
                Assert.That(b.size.z, Is.LessThan(1.2f), key + ": bounds depth (z) too large — model rotated or over-scaled? " + b.size);

                // the head renderer sits in the top part of the body
                Bounds headBounds = pc.HeadTransform.GetComponent<Renderer>().bounds;
                Assert.That(headBounds.center.y, Is.GreaterThan(recipe.Height * 0.68f), key + ": head bounds centre should be near the top of the body; got y " + headBounds.center.y);
                Assert.That(headBounds.max.y, Is.GreaterThan(recipe.Height * 0.92f), key + ": head/hair/hat reaches near the top; got max.y " + headBounds.max.y);

                // palette paint: every palette-role slot carries the recipe colour, every other slot keeps its baked colour
                AssertPalettePainted(pc, recipe.Palette, key);

                // non-player presets get exactly one nameplate at the HeadAnchor with the recipe's DisplayName
                CharacterNameplate[] plates = go.GetComponentsInChildren<CharacterNameplate>(true);
                if (recipe.Archetype == CharacterArchetype.Player)
                {
                    Assert.AreEqual(0, plates.Length, "player has no nameplate");
                }
                else
                {
                    Assert.AreEqual(1, plates.Length, key + ": exactly one nameplate");
                    Assert.AreEqual(pc.DisplayName, plates[0].DisplayText, key + ": nameplate text");
                    Assert.AreSame(pc.HeadAnchor, plates[0].HeadAnchor, key + ": nameplate bound to HeadAnchor");
                    if (key == "Botanist") Assert.AreEqual("Rosa", plates[0].DisplayText, "Botanist nameplate text is Rosa");
                }
            }
        }

        [Test]
        public void SpawnCustomers_AlternateModelAOrB_ScaledToRecipeHeight_AndPainted()
        {
            int[] seeds = { 0, 1, 2, 3, 40, 77 };
            for (int i = 0; i < seeds.Length; i++)
            {
                int seed = seeds[i];
                CharacterRecipe recipe = CharacterRecipeGenerator.Customer(seed);
                GameObject go = Track(CharacterAssembler.SpawnCustomer(seed, null, Vector3.zero, 0f));
                ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
                string expectedKey = (seed & 1) == 0 ? "CustomerA" : "CustomerB";

                Assert.IsTrue(pc.UsesModel, "customer seed " + seed + ": model path");
                Assert.AreEqual(expectedKey, pc.ModelKey, "customer seed " + seed + ": CustomerA (even) / CustomerB (odd)");
                Assert.AreEqual(6, pc.Renderers.Length, "customer seed " + seed + ": 6 renderers (body + head + LegL + LegR + ArmL + ArmR)");
                Transform model = go.transform.Find("Model");
                Assert.IsNotNull(model, "customer seed " + seed + ": Model child");
                CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
                Assert.IsNotNull(walk, "customer seed " + seed + ": CharacterWalkAnimator on the limbed model");
                Assert.IsTrue(walk.HasLimbs, "customer seed " + seed + ": HasLimbs");
                Assert.AreEqual(4, walk.LimbCount, "customer seed " + seed + ": 4 limbs");
                Assert.AreEqual("LegL,LegR,ArmL,ArmR", walk.LimbNames, "customer seed " + seed + ": LimbNames");
                Assert.AreSame(model, walk.ModelRoot, "customer seed " + seed + ": animator configured with the Model wrapper");
                float expectedScale = recipe.Height / CharacterModelLibrary.DefaultHeight(expectedKey);
                Assert.That(model.localScale.x, Is.EqualTo(expectedScale).Within(1e-3f), "customer seed " + seed + ": scale = recipe.Height / model natural height (" + expectedKey + ")");
                Assert.That(go.GetComponent<CapsuleCollider>().height, Is.EqualTo(recipe.Height).Within(1e-3f), "customer seed " + seed + ": collider height = recipe.Height");
                Assert.That(pc.HeadAnchor.localPosition.y, Is.EqualTo(recipe.Height + 0.17f).Within(1e-3f), "customer seed " + seed + ": HeadAnchor.y");

                Bounds b = CombinedBounds(pc.Renderers);
                Assert.That(b.size.y, Is.InRange(recipe.Height * 0.85f, recipe.Height + 0.35f), "customer seed " + seed + ": bounds height tracks the scaled model");
                Assert.That(b.min.y, Is.InRange(-0.05f, 0.06f), "customer seed " + seed + ": feet on y=0");

                // the customer palette (not the FBX placeholder) is what gets painted
                AssertPalettePainted(pc, recipe.Palette, "customer seed " + seed);

                CharacterNameplate[] plates = go.GetComponentsInChildren<CharacterNameplate>(true);
                Assert.AreEqual(1, plates.Length, "customer seed " + seed + ": one nameplate");
                Assert.AreEqual(recipe.DisplayName, plates[0].DisplayText, "customer seed " + seed + ": nameplate text");
            }
        }

        [Test]
        public void Rebuild_SwitchesModel_ResetsHeadScale_KeepsSingleNameplate()
        {
            GameObject go = Track(CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f));
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Assert.AreEqual("CustomerA", pc.ModelKey, "starts on CustomerA");
            Transform firstHead = pc.HeadTransform;
            Assert.IsNotNull(firstHead, "HeadTransform before rebuild");

            // simulate CustomerEffects Big Head on the model head
            firstHead.localScale = firstHead.localScale * 1.8f;
            float big = firstHead.localScale.x;

            // rebuild as Darlene: new model instance, base head scale, same nameplate
            CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
            Assert.IsNotNull(walk, "CustomerA: walk animator present");
            Assert.AreEqual(4, walk.LimbCount, "CustomerA: 4 limbs before rebuild");

            CharacterRecipe darlene = CharacterPresets.Darlene();
            pc.Rebuild(darlene);
            Assert.IsTrue(pc.UsesModel, "still on the model path after Rebuild");
            Assert.AreEqual("Darlene", pc.ModelKey, "ModelKey after Rebuild");
            Assert.AreSame(walk, go.GetComponent<CharacterWalkAnimator>(), "same walk animator component after Rebuild");
            Assert.AreEqual(1, go.GetComponentsInChildren<CharacterWalkAnimator>(true).Length, "still exactly one walk animator");
            Assert.AreEqual(4, pc.Renderers.Length, "Darlene after Rebuild: body + head + LegL + LegR");
            Assert.IsTrue(walk.HasLimbs, "Darlene after Rebuild: HasLimbs");
            Assert.AreEqual(2, walk.LimbCount, "Darlene after Rebuild: LimbCount 2");
            Assert.AreEqual("LegL,LegR", walk.LimbNames, "Darlene after Rebuild: LimbNames");
            Assert.AreSame(go.transform.Find("Model"), walk.ModelRoot, "walk animator reconfigured to the new Model wrapper");
            Transform model = go.transform.Find("Model");
            Assert.IsNotNull(model, "Model child after Rebuild");
            Assert.That(model.localScale.x, Is.EqualTo(darlene.Height / 1.68f).Within(1e-3f), "Darlene model scale");
            Assert.That(CountDirectChildrenNamed(go.transform, "Model"), Is.EqualTo(1), "exactly one Model child after Rebuild");
            Assert.IsNotNull(pc.HeadTransform, "HeadTransform after Rebuild");
            Assert.AreNotSame(firstHead, pc.HeadTransform, "HeadTransform is the new model's Head");
            Assert.That(pc.HeadTransform.localScale.x, Is.EqualTo(1f).Within(1e-3f), "head base scale reset after Rebuild (was " + big + ")");
            Assert.That(pc.HeadTransform.localScale.y, Is.EqualTo(pc.HeadTransform.localScale.x).Within(1e-4f), "head base scale uniform");
            Assert.That(pc.HeadAnchor.localPosition.y, Is.EqualTo(darlene.Height + 0.17f).Within(1e-3f), "HeadAnchor follows the new recipe height");
            Assert.That(go.GetComponent<CapsuleCollider>().height, Is.EqualTo(darlene.Height).Within(1e-3f), "collider follows the new recipe height");
            AssertPalettePainted(pc, darlene.Palette, "Darlene after rebuild");

            CharacterNameplate[] plates = go.GetComponentsInChildren<CharacterNameplate>(true);
            Assert.AreEqual(1, plates.Length, "still exactly one nameplate after Rebuild");
            Assert.AreEqual("Darlene", plates[0].DisplayText, "nameplate text refreshed");

            // rebuild to an odd-seed customer -> CustomerB
            CharacterRecipe odd = CharacterRecipeGenerator.Customer(5);
            pc.Rebuild(odd);
            Assert.AreEqual("CustomerB", pc.ModelKey, "odd customer rebuild -> CustomerB");
            Assert.That(go.transform.Find("Model").localScale.x, Is.EqualTo(odd.Height / 1.70f).Within(1e-3f), "CustomerB model scale");
            Assert.AreEqual(6, pc.Renderers.Length, "CustomerB after Rebuild: 6 renderers");
            Assert.AreSame(walk, go.GetComponent<CharacterWalkAnimator>(), "still the same walk animator for CustomerB");
            Assert.AreEqual(4, walk.LimbCount, "CustomerB after Rebuild: LimbCount 4");
            Assert.AreEqual("LegL,LegR,ArmL,ArmR", walk.LimbNames, "CustomerB after Rebuild: LimbNames");
            Assert.AreSame(go.transform.Find("Model"), walk.ModelRoot, "walk animator points at the latest Model wrapper");
            Assert.AreEqual(1, go.GetComponentsInChildren<CharacterNameplate>(true).Length, "still one nameplate");
            Assert.AreEqual(odd.DisplayName, go.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate text after customer rebuild");
        }

        // ---------------------------------------------------------------------------------------------
        //  T-077: split limb hierarchy + CharacterWalkAnimator on the real models
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void ModelLimbHierarchy_MatchesExportedParts()
        {
            // key -> expected limb children (tris/split parts in Resources/Characters/character-models.json)
            string[][] expected =
            {
                new string[] { "Player" },
                new string[] { "Darlene", "LegL", "LegR" },
                new string[] { "Randy" },
                new string[] { "Shopkeeper" },
                new string[] { "Cop", "LegL", "LegR", "ArmL", "ArmR" },
                new string[] { "CustomerA", "LegL", "LegR", "ArmL", "ArmR" },
                new string[] { "CustomerB", "LegL", "LegR", "ArmL", "ArmR" },
                new string[] { "Botanist", "LegL", "LegR", "ArmL", "ArmR" }
            };
            for (int i = 0; i < expected.Length; i++)
            {
                string key = expected[i][0];
                GameObject prefab = CharacterModelLibrary.Load(key);
                Assert.IsNotNull(prefab, key + ": model not loaded");
                Transform fbxRoot = prefab.transform;
                Assert.AreEqual(key, fbxRoot.name, key + ": FBX root name");

                int limbCount = 0;
                for (int l = 1; l < expected[i].Length; l++)
                {
                    string limbName = expected[i][l];
                    Transform limb = fbxRoot.Find(limbName);
                    Assert.IsNotNull(limb, key + ": child transform '" + limbName + "' directly under the FBX root");
                    Assert.IsNotNull(limb.GetComponent<Renderer>(), key + ": '" + limbName + "' carries its own mesh renderer");
                    Assert.GreaterOrEqual(limb.GetComponent<Renderer>().sharedMaterials.Length, 1, key + ": '" + limbName + "' has material slots");
                    Assert.That(Quaternion.Angle(limb.localRotation, Quaternion.identity), Is.LessThan(0.01f), key + ": '" + limbName + "' rest rotation is identity; got " + limb.localRotation);
                    limbCount++;
                }
                Assert.AreEqual(limbCount, fbxRoot.childCount - 1, key + ": FBX root children = Head + the expected limb meshes only");

                // joint pivots: hips around 0.89-0.98 m, shoulders around 1.33-1.47 m (scaled with the model height)
                Transform legL = fbxRoot.Find("LegL");
                if (legL != null)
                {
                    float h = CharacterModelLibrary.DefaultHeight(key);
                    float s = h / 1.80f;
                    Assert.That(legL.localPosition.y, Is.EqualTo(0.955f * s).Within(0.01f), key + ": LegL pivot y = 0.955 * height/1.80");
                    Assert.That(legL.localPosition.x, Is.LessThan(-0.05f), key + ": LegL pivot on the left (-x)");
                    Transform legR = fbxRoot.Find("LegR");
                    Assert.IsNotNull(legR, key + ": LegR");
                    Assert.That(legR.localPosition.x, Is.GreaterThan(0.05f), key + ": LegR pivot on the right (+x)");
                    Assert.That(legR.localPosition.y, Is.EqualTo(legL.localPosition.y).Within(0.005f), key + ": LegL/LegR pivots at the same height");
                    Transform armL = fbxRoot.Find("ArmL");
                    if (armL != null)
                    {
                        Assert.That(armL.localPosition.y, Is.InRange(1.40f * s, 1.44f * s), key + ": ArmL pivot y at the shoulder (1.422-1.430 * height/1.80)");
                        Assert.That(armL.localPosition.x, Is.LessThan(-0.1f), key + ": ArmL pivot on the left (-x)");
                        Transform armR = fbxRoot.Find("ArmR");
                        Assert.IsNotNull(armR, key + ": ArmR");
                        Assert.That(armR.localPosition.x, Is.GreaterThan(0.1f), key + ": ArmR pivot on the right (+x)");
                    }
                }

                // renderer totals: body (root) + Head + limbs
                int expectedRenderers = 2 + limbCount;
                Assert.AreEqual(expectedRenderers, CharacterModelLibrary.CollectRenderers(prefab).Length, key + ": renderer count (body + head + limbs)");
            }
        }

        private static Transform LimbOf(ProceduralCharacter pc, string limbName)
        {
            return CharacterWalkAnimator.FindDeep(pc.transform.Find("Model"), limbName);
        }

        [Test]
        public void WalkAnimator_OnRealLimbedModels_SwingsAndResets()
        {
            // Darlene: legs only; CustomerA (seed 2): legs + arms
            GameObject darleneGo = Track(CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f));
            ProceduralCharacter darlene = darleneGo.GetComponent<ProceduralCharacter>();
            CharacterWalkAnimator dWalk = darleneGo.GetComponent<CharacterWalkAnimator>();
            Assert.IsNotNull(dWalk, "Darlene walk animator");
            Transform dLegL = LimbOf(darlene, "LegL");
            Transform dLegR = LimbOf(darlene, "LegR");
            Assert.IsNotNull(dLegL, "Darlene LegL");
            Assert.IsNotNull(dLegR, "Darlene LegR");
            Assert.IsNull(LimbOf(darlene, "ArmL"), "Darlene has no ArmL");
            Assert.IsNull(LimbOf(darlene, "ArmR"), "Darlene has no ArmR");
            Transform dModel = darleneGo.transform.Find("Model");
            Quaternion dLegL0 = dLegL.localRotation, dLegR0 = dLegR.localRotation, dModelRot0 = dModel.localRotation;
            Vector3 dModelPos0 = dModel.localPosition;

            for (int i = 0; i < 4; i++) dWalk.Step(0.05f, 1.3f);
            Assert.That(dWalk.Amplitude, Is.EqualTo(1f).Within(1e-4f), "Darlene amplitude 1 after 4 steps");
            Assert.That(dWalk.Phase, Is.EqualTo(4f * 0.05f * CharacterWalkAnimator.GaitRate).Within(1e-2f), "Darlene phase after 4 steps at 1.3 m/s");
            float dSin = Mathf.Sin(dWalk.Phase);
            float dExpected = 28f * dSin; // amplitude 1
            Assert.That(dSin, Is.GreaterThan(0.7f), "sin(phase) in the forward-swing half");
            float dLegLAngle = Quaternion.Angle(dLegL0, dLegL.localRotation);
            float dLegRAngle = Quaternion.Angle(dLegR0, dLegR.localRotation);
            Assert.That(dLegLAngle, Is.EqualTo(Mathf.Abs(dExpected)).Within(0.1f), "Darlene LegL swing = 28 * sin(phase) deg");
            Assert.That(dLegRAngle, Is.EqualTo(Mathf.Abs(dExpected)).Within(0.1f), "Darlene LegR swing = 28 * sin(phase) deg");
            Assert.That(Quaternion.Angle(dLegL.localRotation, dLegR.localRotation), Is.GreaterThan(10f), "LegL and LegR swing in opposite directions");
            Assert.That(dModel.localPosition.y - dModelPos0.y, Is.GreaterThan(0.001f), "Darlene body bobs up while walking");
            Assert.That(dModel.localPosition.x, Is.EqualTo(dModelPos0.x).Within(1e-4f), "bob is purely vertical (x)");
            Assert.That(dModel.localPosition.z, Is.EqualTo(dModelPos0.z).Within(1e-4f), "bob is purely vertical (z)");
            Assert.That(Quaternion.Angle(dModelRot0, dModel.localRotation), Is.EqualTo(3.5f).Within(0.05f), "Darlene forward lean 3.5 deg at full amplitude");

            dWalk.ResetPose();
            Assert.That(Quaternion.Angle(dLegL0, dLegL.localRotation), Is.LessThan(0.01f), "ResetPose restores LegL");
            Assert.That(Quaternion.Angle(dLegR0, dLegR.localRotation), Is.LessThan(0.01f), "ResetPose restores LegR");
            Assert.That(Quaternion.Angle(dModelRot0, dModel.localRotation), Is.LessThan(0.01f), "ResetPose restores the Model rotation");
            Assert.That(dModel.localPosition.y, Is.EqualTo(dModelPos0.y).Within(1e-4f), "ResetPose restores the Model position");
            Assert.AreEqual(0f, dWalk.Amplitude, "ResetPose clears amplitude");
            Assert.AreEqual(0f, dWalk.Phase, "ResetPose clears phase");

            // idle: after walking, 4 steps at speed 0 returns the limbs to rest and breathes instead
            for (int i = 0; i < 4; i++) dWalk.Step(0.05f, 1.3f);
            for (int i = 0; i < 4; i++) dWalk.Step(0.05f, 0f);
            Assert.AreEqual(0f, dWalk.Amplitude, "Darlene amplitude back to 0 when idle");
            Assert.That(Quaternion.Angle(dLegL0, dLegL.localRotation), Is.LessThan(0.01f), "legs back at rest when idle");
            Assert.That(Mathf.Abs(dModel.localPosition.y - dModelPos0.y), Is.LessThanOrEqualTo(0.0061f), "idle breath stays within 0.006 m");

            // CustomerA (seed 2): arms swing opposite to the same-side leg at 0.65x
            GameObject custGo = Track(CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f));
            ProceduralCharacter cust = custGo.GetComponent<ProceduralCharacter>();
            CharacterWalkAnimator cWalk = custGo.GetComponent<CharacterWalkAnimator>();
            Assert.IsNotNull(cWalk, "CustomerA walk animator");
            Transform cLegL = LimbOf(cust, "LegL"), cLegR = LimbOf(cust, "LegR"), cArmL = LimbOf(cust, "ArmL"), cArmR = LimbOf(cust, "ArmR");
            Assert.IsNotNull(cLegL, "CustomerA LegL");
            Assert.IsNotNull(cLegR, "CustomerA LegR");
            Assert.IsNotNull(cArmL, "CustomerA ArmL");
            Assert.IsNotNull(cArmR, "CustomerA ArmR");
            Assert.That(Quaternion.Angle(cArmL.localRotation, Quaternion.identity), Is.LessThan(0.01f), "CustomerA ArmL rest rotation is identity");
            for (int i = 0; i < 4; i++) cWalk.Step(0.05f, 1.3f);
            float cSw = 28f * Mathf.Sin(cWalk.Phase);
            Assert.That(Quaternion.Angle(Quaternion.identity, cLegL.localRotation), Is.EqualTo(Mathf.Abs(cSw)).Within(0.1f), "CustomerA LegL swing");
            Assert.That(Quaternion.Angle(Quaternion.identity, cArmL.localRotation), Is.EqualTo(Mathf.Abs(cSw) * 0.65f).Within(0.1f), "CustomerA ArmL swing = 0.65 * leg swing");
            Assert.That(Quaternion.Angle(Quaternion.identity, cArmR.localRotation), Is.EqualTo(Mathf.Abs(cSw) * 0.65f).Within(0.1f), "CustomerA ArmR swing = 0.65 * leg swing");
            Assert.That(Quaternion.Angle(cArmL.localRotation, cArmR.localRotation), Is.GreaterThan(5f), "ArmL and ArmR swing in opposite directions");
            // same-side arm vs leg: opposite sign -> the rotation angle between them is |leg| + |arm| when both are away from rest
            float sameSide = Quaternion.Angle(cLegL.localRotation, cArmL.localRotation);
            Assert.That(sameSide, Is.GreaterThan(Mathf.Abs(cSw)), "ArmL swings opposite to the same-side leg (LegL), not with it");
            cWalk.ResetPose();
            Assert.That(Quaternion.Angle(cLegL.localRotation, Quaternion.identity), Is.LessThan(0.01f), "CustomerA ResetPose restores LegL");
            Assert.That(Quaternion.Angle(cArmR.localRotation, Quaternion.identity), Is.LessThan(0.01f), "CustomerA ResetPose restores ArmR");
        }

        [Test]
        public void WalkAnimator_IsAbsentOnLimblessModels()
        {
            string[] keys = { "Player", "Randy", "Shopkeeper" };
            for (int i = 0; i < keys.Length; i++)
            {
                CharacterRecipe recipe = keys[i] == "Player" ? CharacterPresets.Player() : (keys[i] == "Randy" ? CharacterPresets.Randy() : CharacterPresets.Shopkeeper());
                GameObject go = Track(CharacterAssembler.Spawn(recipe, null, Vector3.zero, 0f));
                ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
                Assert.IsTrue(pc.UsesModel, keys[i] + ": model path");
                Assert.AreEqual(2, pc.Renderers.Length, keys[i] + ": 2 renderers (body + head)");
                Assert.IsNull(LimbOf(pc, "LegL"), keys[i] + ": no LegL mesh");
                Assert.IsNull(LimbOf(pc, "LegR"), keys[i] + ": no LegR mesh");
                Assert.IsNull(LimbOf(pc, "ArmL"), keys[i] + ": no ArmL mesh");
                Assert.IsNull(LimbOf(pc, "ArmR"), keys[i] + ": no ArmR mesh");
                CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
                Assert.IsTrue(walk == null || !walk.HasLimbs, keys[i] + ": no walk animator active");
                Assert.IsNull(walk, keys[i] + ": no CharacterWalkAnimator component");
                Transform model = go.transform.Find("Model");
                Vector3 before = model.localPosition;
                if (walk != null) walk.Step(0.05f, 1.3f);
                Assert.That(model.localPosition.y, Is.EqualTo(before.y).Within(1e-6f), keys[i] + ": Model untouched (no bob/breath)");
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  L2-07: Rosa the Botanist (8th model key)
        // ---------------------------------------------------------------------------------------------

        [Test]
        public void SpawnBotanist_Rosa_UsesModel_SixRenderers_WalkAnimator_AndNameplate()
        {
            // enum + names + generator (pure API; no model needed)
            Assert.AreEqual(6, (int)CharacterArchetype.Botanist, "CharacterArchetype.Botanist = 6 (appended, earlier values stable)");
            Assert.AreEqual("Rosa", CharacterNames.BotanistName, "CharacterNames.BotanistName");
            Assert.AreEqual("Rosa", CharacterNames.Fallback(CharacterArchetype.Botanist), "Fallback(Botanist)");
            Assert.AreEqual("Rosa", CharacterNames.Resolve("", CharacterArchetype.Botanist), "blank Botanist name -> Rosa");
            CharacterRecipe recipe = CharacterPresets.Botanist();
            Assert.AreEqual(0, recipe.Validate().Count, "Botanist preset validates");
            Assert.AreEqual(0, CharacterPresets.ValidateAll().Count, "ValidateAll is clean with Botanist");
            Assert.AreEqual(1.66f, CharacterPresets.BotanistHeight, "BotanistHeight 1.66");
            Assert.That(recipe.Height, Is.EqualTo(1.66f).Within(1e-3f), "Botanist recipe height 1.66 m");
            Assert.AreEqual("Botanist", CharacterModelLibrary.ModelKeyFor(recipe), "ModelKeyFor(Botanist)");
            Assert.IsTrue(CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Botanist, 9).SameAs(recipe), "ForArchetype(Botanist, seed) == Botanist preset");
            Assert.AreEqual(1.66f, CharacterModelLibrary.DefaultHeight("Botanist"), "DefaultHeight(Botanist) == 1.66");

            // model path: SpawnBotanist -> Rosa, 6 renderers, 4-limb walk animator, nameplate "Rosa"
            GameObject go = Track(CharacterAssembler.SpawnBotanist(null, Vector3.zero, 0f));
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Assert.AreEqual("Character_Botanist_Rosa", go.name, "SpawnBotanist root name");
            Assert.AreEqual(CharacterArchetype.Botanist, pc.Archetype, "Archetype");
            Assert.IsTrue(pc.UsesModel, "Botanist must use the imported model");
            Assert.AreEqual("Botanist", pc.ModelKey, "ModelKey Botanist");
            Assert.AreEqual("Rosa", pc.DisplayName, "DisplayName Rosa");
            Assert.IsFalse(pc.IsPlayer, "Rosa is an NPC (IsPlayer false)");
            Assert.AreEqual(6, pc.Renderers.Length, "Botanist: 6 renderers (body + head + LegL + LegR + ArmL + ArmR)");

            Transform model = go.transform.Find("Model");
            Assert.IsNotNull(model, "Model child");
            Assert.That(model.localScale.x, Is.EqualTo(recipe.Height / 1.66f).Within(1e-3f), "Model scale = recipe.Height / 1.66 (≈ 1)");
            Assert.That(pc.HeadAnchor.localPosition.y, Is.EqualTo(recipe.Height + 0.17f).Within(1e-3f), "HeadAnchor at Height + 0.17 (≈ 1.83)");
            Assert.That(go.GetComponent<CapsuleCollider>().height, Is.EqualTo(recipe.Height).Within(1e-3f), "collider height = recipe.Height (1.66)");

            CharacterWalkAnimator walk = go.GetComponent<CharacterWalkAnimator>();
            Assert.IsNotNull(walk, "Rosa has 4 limb meshes -> CharacterWalkAnimator");
            Assert.IsTrue(walk.HasLimbs, "HasLimbs");
            Assert.AreEqual(4, walk.LimbCount, "LimbCount 4");
            Assert.AreEqual("LegL,LegR,ArmL,ArmR", walk.LimbNames, "LimbNames");
            Assert.AreSame(model, walk.ModelRoot, "animator configured with the Model wrapper");
            Assert.IsNotNull(LimbOf(pc, "LegL"), "LegL under Model");
            Assert.IsNotNull(LimbOf(pc, "ArmR"), "ArmR under Model");

            // upright, feet on the ground, about 1.66 m tall (+ hat)
            Bounds b = CombinedBounds(pc.Renderers);
            Assert.That(b.size.y, Is.InRange(recipe.Height * 0.85f, recipe.Height + 0.35f), "Rosa upright bounds height; got " + b.size);
            Assert.That(b.min.y, Is.InRange(-0.05f, 0.06f), "Rosa feet on y=0; got " + b.min.y);
            Assert.That(b.size.x, Is.LessThan(1.2f), "Rosa bounds width");
            Assert.That(b.size.z, Is.LessThan(1.2f), "Rosa bounds depth");

            // palette painted from the recipe (Rosa's 8 roles), non-palette roles (sclera/eye/sole/hat/wood/label/patch...) kept baked
            AssertPalettePainted(pc, recipe.Palette, "Botanist");

            // one nameplate, text "Rosa", anchored above her head
            CharacterNameplate[] plates = go.GetComponentsInChildren<CharacterNameplate>(true);
            Assert.AreEqual(1, plates.Length, "exactly one nameplate on Rosa");
            Assert.AreEqual("Rosa", plates[0].DisplayText, "nameplate text Rosa");
            Assert.AreSame(pc.HeadAnchor, plates[0].HeadAnchor, "nameplate bound to HeadAnchor");

            // the walk animator swings her real limbs and resets cleanly
            for (int i = 0; i < 4; i++) walk.Step(0.05f, 1.3f);
            Assert.That(walk.Amplitude, Is.EqualTo(1f).Within(1e-4f), "Rosa amplitude 1 after 4 steps");
            Assert.That(Quaternion.Angle(Quaternion.identity, LimbOf(pc, "LegL").localRotation), Is.GreaterThan(5f), "Rosa LegL swings");
            Assert.That(Quaternion.Angle(Quaternion.identity, LimbOf(pc, "ArmL").localRotation), Is.GreaterThan(5f), "Rosa ArmL swings");
            walk.ResetPose();
            Assert.That(Quaternion.Angle(Quaternion.identity, LimbOf(pc, "LegL").localRotation), Is.LessThan(0.01f), "Rosa ResetPose restores LegL");
            Assert.That(Quaternion.Angle(Quaternion.identity, LimbOf(pc, "ArmL").localRotation), Is.LessThan(0.01f), "Rosa ResetPose restores ArmL");

            // SpawnArchetype(Botanist, seed) goes through the same preset (seed ignored, name stays Rosa)
            GameObject viaArchetype = Track(CharacterAssembler.SpawnArchetype(CharacterArchetype.Botanist, 11, null, new Vector3(3f, 0f, 0f), 90f));
            Assert.AreEqual("Character_Botanist_Rosa", viaArchetype.name, "SpawnArchetype(Botanist) root name");
            ProceduralCharacter pc2 = viaArchetype.GetComponent<ProceduralCharacter>();
            Assert.AreEqual("Rosa", pc2.DisplayName, "SpawnArchetype(Botanist) name stays Rosa");
            Assert.IsTrue(pc2.Recipe.SameAs(recipe), "SpawnArchetype(Botanist) recipe == preset");
            Assert.AreEqual(6, pc2.Renderers.Length, "SpawnArchetype(Botanist) 6 renderers");
            Assert.AreEqual(1, viaArchetype.GetComponentsInChildren<CharacterNameplate>(true).Length, "one nameplate via SpawnArchetype");
            Assert.AreEqual("Rosa", viaArchetype.GetComponentInChildren<CharacterNameplate>(true).DisplayText, "nameplate Rosa via SpawnArchetype");
        }

        // ---------------------------------------------------------------------------------------------
        //  helpers
        // ---------------------------------------------------------------------------------------------

        private static readonly Vector3Comparer Vector3Approximately = new Vector3Comparer(1e-4f);

        private sealed class Vector3Comparer : IEqualityComparer<Vector3>
        {
            private readonly float _epsilon;

            public Vector3Comparer(float epsilon)
            {
                _epsilon = epsilon;
            }

            public bool Equals(Vector3 a, Vector3 b)
            {
                return Mathf.Abs(a.x - b.x) <= _epsilon && Mathf.Abs(a.y - b.y) <= _epsilon && Mathf.Abs(a.z - b.z) <= _epsilon;
            }

            public int GetHashCode(Vector3 v)
            {
                return 0;
            }
        }

        private static int CountDirectChildrenNamed(Transform parent, string name)
        {
            int count = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                if (parent.GetChild(i).name == name) count++;
            }
            return count;
        }

        private static Bounds CombinedBounds(Renderer[] renderers)
        {
            Assert.IsNotNull(renderers, "renderers");
            Assert.Greater(renderers.Length, 0, "renderers non-empty");
            bool has = false;
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!has)
                {
                    total = renderers[i].bounds;
                    has = true;
                }
                else
                {
                    total.Encapsulate(renderers[i].bounds);
                }
            }
            Assert.IsTrue(has, "at least one renderer with bounds");
            return total;
        }

        /// <summary>
        /// For every material slot of every renderer: palette-role slots must carry a MaterialPropertyBlock
        /// _BaseColor equal to the recipe palette hex (alpha 1); non-palette slots (eye, mouth, sole, wood,
        /// metal, ...) must carry NO property block (baked material colour).
        /// </summary>
        private static void AssertPalettePainted(ProceduralCharacter pc, CharacterPalette palette, string label)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            int painted = 0;
            int baked = 0;
            for (int r = 0; r < pc.Renderers.Length; r++)
            {
                Renderer renderer = pc.Renderers[r];
                Assert.IsNotNull(renderer, label + ": renderer " + r);
                Material[] mats = renderer.sharedMaterials;
                Assert.IsNotNull(mats, label + ": renderer " + r + " materials");
                for (int slot = 0; slot < mats.Length; slot++)
                {
                    Material m = mats[slot];
                    Assert.IsNotNull(m, label + ": renderer " + r + " slot " + slot + " null material");
                    string role = CharacterModelLibrary.RoleOf(m);
                    renderer.GetPropertyBlock(block, slot);
                    Color c = block.GetColor("_BaseColor");
                    if (CharacterModelLibrary.IsPaletteRole(role))
                    {
                        string hex = CharacterModelLibrary.PaletteHex(palette, role);
                        Color expected = CharacterPalette.ToColor(hex);
                        Assert.That(c.a, Is.EqualTo(1f).Within(1e-4f), label + ": palette role '" + role + "' slot " + slot + " has no _BaseColor property block (material " + m.name + ")");
                        Assert.That(c.r, Is.EqualTo(expected.r).Within(1e-3f), label + ": '" + role + "' r = " + hex + " (material " + m.name + ")");
                        Assert.That(c.g, Is.EqualTo(expected.g).Within(1e-3f), label + ": '" + role + "' g = " + hex + " (material " + m.name + ")");
                        Assert.That(c.b, Is.EqualTo(expected.b).Within(1e-3f), label + ": '" + role + "' b = " + hex + " (material " + m.name + ")");
                        painted++;
                    }
                    else
                    {
                        Assert.That(c.a, Is.EqualTo(0f).Within(1e-5f), label + ": non-palette role '" + role + "' (material " + m.name + ") must keep its baked colour — unexpected property block");
                        baked++;
                    }
                }
            }
            Assert.GreaterOrEqual(painted, 5, label + ": expected at least 5 painted palette-role slots");
            Assert.GreaterOrEqual(baked, 2, label + ": expected at least 2 untouched baked slots (eye/mouth/sole/...)");
        }
    }
}
