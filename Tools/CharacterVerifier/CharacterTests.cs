using System;
using System.Collections.Generic;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterTests
    {
        // Catalogue goldens (presets, pools, palettes, names, constants, presetTris) are read from
        // docs/art/characters/modular-kit.json by CatalogueFixture.Catalogue when the file is found
        // (walking up from the working directory / app base); otherwise its hardcoded fallback
        // goldens are used and a note is printed. Nothing in this file hardcodes catalogue values
        // except the fixed existential spot checks (e.g. Player = suit + tie).

        // ---------------------------------------------------------------------------------------------
        //  Helpers
        // ---------------------------------------------------------------------------------------------

        private static CharacterRecipe MakeRecipe(string build, string head, string hair, string facialHair, string hat, string top, string apron, string bottom, string shoes, string accessory)
        {
            CharacterRecipe r = new CharacterRecipe();
            r.Archetype = CharacterArchetype.Customer;
            r.Seed = 1;
            r.DisplayName = "Test";
            r.Build = build;
            r.Head = head;
            r.Hair = hair;
            r.FacialHair = facialHair;
            r.Hat = hat;
            r.Top = top;
            r.Apron = apron;
            r.Bottom = bottom;
            r.Shoes = shoes;
            r.Accessory = accessory;
            r.Palette = CharacterPresets.CustomerPalettes[0].Clone();
            r.HeightScale = CharacterPresets.HeightScaleFor(1.80f);
            r.WidthScale = 1f;
            return r;
        }

        private static CharacterRecipe BaseRecipe()
        {
            return MakeRecipe("average", "round", "short", "none", "none", "shirt", "none", "trousers", "work_boots", "none");
        }

        private static void AssertPresetMatchesCatalogue(string presetName, CharacterRecipe r)
        {
            PresetCard card = Catalogue.GetPreset(presetName);
            string label = presetName;
            Check.Equal(0, r.Validate().Count, label + " invalid: " + string.Join("; ", r.Validate()));
            Check.Equal(card.Archetype, r.Archetype.ToString(), label + " archetype vs catalogue");
            Check.Equal(card.DisplayName, r.DisplayName, label + " displayName vs catalogue");
            Check.InRange(r.Height, card.HeightMeters - 0.001f, card.HeightMeters + 0.001f, label + " height vs catalogue");
            Check.InRange(r.HeightScale, card.HeightMeters / 1.98f - 0.00002f, card.HeightMeters / 1.98f + 0.00002f, label + " HeightScale = heightMeters / 1.98");
            Check.Equal(1.98f, CharacterRecipe.ReferenceHeight, "catalogue skeleton reference stature 1.98 m");
            Check.Equal(Catalogue.SlotNames.Length, CharacterPartIds.SlotNames.Length, label + " 10 slot names");
            for (int i = 0; i < Catalogue.SlotNames.Length; i++)
            {
                string slot = Catalogue.SlotNames[i];
                string actual = r.GetSlot(slot);
                Check.Equal(card.Slots[i], actual, label + " slot '" + slot + "' vs catalogue");
                Check.True(CharacterPartIds.IsAllowed(slot, actual), label + " slot '" + slot + "' value is not a known part ID");
            }
            Check.Equal(CharacterPalette.SlotCount, card.Palette.Length, label + " catalogue palette has 8 keys");
            for (int i = 0; i < card.Palette.Length; i++)
            {
                string slot = Catalogue.PaletteSlotNames[i];
                string actual = r.Palette.Get((PaletteSlot)i);
                Check.Equal(card.Palette[i], actual, label + " palette." + slot + " vs catalogue");
                Check.True(CharacterPalette.IsHex(actual), label + " palette." + slot + " hex");
            }
            Check.Equal(1f, r.WidthScale, label + " WidthScale stays 1 (widths come from build)");
        }

        private static void AssertMeshWellFormed(MeshData m, string label, bool strictVertexBlocks = true, bool requireAllSubMeshesNonEmpty = false)
        {
            Check.True(m.Vertices != null && m.Vertices.Length > 0, label + ": no vertices");
            Check.Equal(m.Vertices.Length, m.Normals.Length, label + ": normals length");
            Check.Equal(m.Vertices.Length, m.UVs.Length, label + ": uvs length");
            Check.True(m.Triangles != null && m.Triangles.Length > 0, label + ": no triangles");
            Check.True(m.Triangles.Length % 3 == 0, label + ": index count not a multiple of 3");
            Check.True(m.SubMeshCounts != null && m.SubMeshCounts.Length == m.SubMeshColors.Length, label + ": submesh counts/colors length");
            Check.True(m.SubMeshCounts.Length > 0 && m.SubMeshCounts.Length <= KitColors.Count, label + ": submesh count out of range");
            for (int s = 0; s < m.SubMeshColors.Length; s++)
            {
                Check.True((int)m.SubMeshColors[s] >= 0 && (int)m.SubMeshColors[s] < KitColors.Count, label + ": bad submesh color");
                if (s > 0) Check.True((int)m.SubMeshColors[s - 1] < (int)m.SubMeshColors[s], label + ": submesh colors not ascending/unique");
            }

            int sum = 0;
            for (int s = 0; s < m.SubMeshCounts.Length; s++)
            {
                Check.True(m.SubMeshCounts[s] >= 0, label + ": negative submesh count");
                Check.True(m.SubMeshCounts[s] % 3 == 0, label + ": submesh " + s + " index count not a multiple of 3");
                if (requireAllSubMeshesNonEmpty) Check.True(m.SubMeshCounts[s] > 0, label + ": empty submesh " + s);
                sum += m.SubMeshCounts[s];
            }
            Check.Equal(m.Triangles.Length, sum, label + ": submesh counts do not sum to triangle indices");
            Check.Equal(m.Triangles.Length / 3, m.TriangleCount, label + ": TriangleCount mismatch");

            for (int i = 0; i < m.Vertices.Length; i++)
            {
                Vector3 v = m.Vertices[i];
                Check.True(IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z), label + ": non-finite vertex " + i);
                Vector3 n = m.Normals[i];
                Check.True(IsFinite(n.x) && IsFinite(n.y) && IsFinite(n.z), label + ": non-finite normal " + i);
                float len = n.magnitude;
                Check.True(Math.Abs(len - 1f) <= 1e-3f, label + ": normal " + i + " not unit length (" + len + ")");
                Check.True(IsFinite(m.UVs[i].x) && IsFinite(m.UVs[i].y), label + ": non-finite uv " + i);
            }

            // Submesh index ranges: single-mesh data groups each submesh's flat-shaded vertices into one
            // contiguous block (count == index count); concatenated (body+head) data is two such blocks.
            // Every triangle is non-degenerate and winds outward (matches its stored normal).
            int indexOffset = 0;
            int vertexOffset = 0;
            for (int s = 0; s < m.SubMeshCounts.Length; s++)
            {
                int count = m.SubMeshCounts[s];
                for (int i = 0; i < count; i++)
                {
                    int idx = m.Triangles[indexOffset + i];
                    Check.True(idx >= 0 && idx < m.Vertices.Length, label + ": index out of vertex range");
                }
                for (int t = 0; t < count; t += 3)
                {
                    Vector3 a = m.Vertices[m.Triangles[indexOffset + t]];
                    Vector3 b = m.Vertices[m.Triangles[indexOffset + t + 1]];
                    Vector3 c = m.Vertices[m.Triangles[indexOffset + t + 2]];
                    Vector3 cross = Vector3.Cross(b - a, c - a);
                    float area2 = cross.magnitude;
                    Check.True(area2 > 1e-9f, label + ": degenerate triangle at submesh " + s + " index " + t);
                    Vector3 geo = cross / area2;
                    Vector3 stored = m.Normals[m.Triangles[indexOffset + t]];
                    float dot = geo.x * stored.x + geo.y * stored.y + geo.z * stored.z;
                    Check.True(dot > 0.85f, label + ": triangle winding disagrees with stored normal (dot " + dot + ") in submesh " + s + " index " + t);
                }
                indexOffset += count;
                vertexOffset += count;
            }
        }

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static void Bounds(MeshData m, out float minX, out float maxX, out float minY, out float maxY, out float minZ, out float maxZ)
        {
            minX = float.MaxValue; maxX = float.MinValue;
            minY = float.MaxValue; maxY = float.MinValue;
            minZ = float.MaxValue; maxZ = float.MinValue;
            for (int i = 0; i < m.Vertices.Length; i++)
            {
                Vector3 v = m.Vertices[i];
                if (v.x < minX) minX = v.x;
                if (v.x > maxX) maxX = v.x;
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
                if (v.z < minZ) minZ = v.z;
                if (v.z > maxZ) maxZ = v.z;
            }
        }

        private static bool MeshEquals(MeshData a, MeshData b)
        {
            if (a.Vertices.Length != b.Vertices.Length || a.Triangles.Length != b.Triangles.Length) return false;
            if (a.SubMeshCounts.Length != b.SubMeshCounts.Length) return false;
            for (int i = 0; i < a.Vertices.Length; i++)
            {
                if (a.Vertices[i].x != b.Vertices[i].x || a.Vertices[i].y != b.Vertices[i].y || a.Vertices[i].z != b.Vertices[i].z) return false;
                if (a.Normals[i].x != b.Normals[i].x || a.Normals[i].y != b.Normals[i].y || a.Normals[i].z != b.Normals[i].z) return false;
                if (a.UVs[i].x != b.UVs[i].x || a.UVs[i].y != b.UVs[i].y) return false;
            }
            for (int i = 0; i < a.Triangles.Length; i++) if (a.Triangles[i] != b.Triangles[i]) return false;
            for (int s = 0; s < a.SubMeshCounts.Length; s++)
            {
                if (a.SubMeshCounts[s] != b.SubMeshCounts[s] || a.SubMeshColors[s] != b.SubMeshColors[s]) return false;
            }
            return true;
        }

        private static HashSet<string> HexSet(MeshData m, CharacterPalette palette)
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < m.SubMeshColors.Length; s++) set.Add(KitColors.Hex(m.SubMeshColors[s], palette));
            return set;
        }

        private static int SubMeshTris(MeshData m, KitColor color)
        {
            for (int s = 0; s < m.SubMeshColors.Length; s++)
            {
                if (m.SubMeshColors[s] == color) return m.SubMeshCounts[s] / 3;
            }
            return 0;
        }

        private static int CountColor(List<PartPiece> pieces, KitColor color, MeshGroup? group = null)
        {
            int n = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].Color != color) continue;
                if (group.HasValue && pieces[i].Group != group.Value) continue;
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------------------------------------
        //  Presets vs catalogue
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Presets_MatchCatalogueRecipeCards()
        {
            // The six recipe cards from docs/art/characters/modular-kit.json (live file when found).
            string[] presetNames = Catalogue.GetPresetNames();
            Check.Equal("Player,Darlene,Randy,Shopkeeper,CustomerDefault,Cop", string.Join(",", presetNames), "catalogue preset list");
            AssertPresetMatchesCatalogue("Player", CharacterPresets.Player());
            AssertPresetMatchesCatalogue("Darlene", CharacterPresets.Darlene());
            AssertPresetMatchesCatalogue("Randy", CharacterPresets.Randy());
            AssertPresetMatchesCatalogue("Shopkeeper", CharacterPresets.Shopkeeper());
            AssertPresetMatchesCatalogue("CustomerDefault", CharacterPresets.CustomerDefault());
            AssertPresetMatchesCatalogue("Cop", CharacterPresets.Cop());

            // fixed existential spot checks (hold with or without the catalogue file)
            Check.Equal(CharacterPartIds.TopSuit, CharacterPresets.Player().Top, "Player wears the suit");
            Check.Equal(CharacterPartIds.AccessoryTie, CharacterPresets.Player().Accessory, "Player wears the tie");
            Check.Equal(CharacterPartIds.AccessoryCrate, CharacterPresets.Darlene().Accessory, "Darlene carries the crate");
            Check.Equal(CharacterPartIds.FacialHairFullGrey, CharacterPresets.Randy().FacialHair, "Randy full grey moustache");
            Check.Equal(CharacterArchetype.Customer, CharacterPresets.CustomerDefault().Archetype, "CustomerDefault archetype is Customer");

            // Darlene: 8/8 palette.md 3.3 swatches drawn via her preset colours
            Check.Equal(CharacterPresets.DarleneFlannelRed, CharacterPresets.Darlene().Palette.top, "Darlene flannel red");
            Check.Equal("#6E211F", CharacterPresets.Darlene().Palette.topAccent, "Darlene plaid dark in topAccent");
            Check.Equal("#2E2A26", CharacterPresets.Darlene().Palette.apron, "Darlene cap mesh dark in apron slot");
            Check.Equal("#7A4A2E", CharacterPresets.Darlene().Palette.accessory, "Darlene cap tan in accessory slot");

            Check.Equal(0, CharacterPresets.ValidateAll().Count, "ValidateAll errors: " + string.Join("; ", CharacterPresets.ValidateAll()));
        }

        [Test]
        private void Presets_MatchCataloguePresetTris()
        {
            // High-poly rework (Riot-look kit geometry): the slot-part meshes no longer equal the
            // catalogue's low-poly presetTris table (which assumed 12-tri boxes/prisms, 4*seg capsules,
            // 2*seg*(points-1) lathes); exact new slot-part totals are pinned here per preset (Details
            // stripped). Rolled sleeves (shirt, plaid_flannel) still split the forearm into a cloth
            // capsule + a bare skin capsule, so Darlene / Randy / Shopkeeper carry two extra 12-sided
            // capsules over an unrolled arm. Visual details are additive: the full preset = base + its
            // details, and every preset stays inside the high-poly procedural band.
            string[] names = Catalogue.GetPresetNames();
            CharacterRecipe[] recipes =
            {
                CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(),
                CharacterPresets.Shopkeeper(), CharacterPresets.CustomerDefault(), CharacterPresets.Cop()
            };
            int[] expectedBase = { 5352, 7172, 6204, 6456, 5520, 5548 };
            Check.Equal(names.Length, recipes.Length, "preset count");
            Check.Equal(names.Length, expectedBase.Length, "expected base count table length");
            string line = "  preset tris:";
            for (int i = 0; i < names.Length; i++)
            {
                CharacterRecipe bare = recipes[i].Clone();
                bare.Details = CharacterDetails.None;
                MeshData baseMesh = CharacterMeshBuilder.BuildCombined(bare);
                int baseTris = baseMesh.TriangleCount;
                line += " " + names[i] + "=" + baseTris + "+" + (CharacterMeshBuilder.BuildCombined(recipes[i]).TriangleCount - baseTris) + " details";
                Check.Equal(expectedBase[i], baseTris, names[i] + " slot parts (Details stripped) high-poly triangle count");
                int full = CharacterMeshBuilder.BuildCombined(recipes[i]).TriangleCount;
                int delta = full - expectedBase[i];
                Check.True(delta >= 0, names[i] + " details must only add triangles");
                if (string.IsNullOrEmpty(recipes[i].Details)) Check.Equal(0, delta, names[i] + " carries no details -> delta 0");
                else Check.True(delta > 0 && delta <= 2 * CharacterDetails.MaxDetailTriangles, names[i] + " carries 2 signature details -> positive detail delta within 2 x MaxDetailTriangles: " + delta);
                Check.True(full >= 2500 && full <= 9000, names[i] + " outside the high-poly 2,500-9,000 procedural band: " + full);
                Check.True(full < CharacterMeshBuilder.HardTriangleCap, names[i] + " over the hard triangle cap: " + full);
            }
            Console.WriteLine(line);
        }

        [Test]
        private void Presets_ReturnFreshInstances()
        {
            CharacterRecipe a = CharacterPresets.Darlene();
            a.Top = CharacterPartIds.TopTankTop;
            a.Palette.top = "#000000";
            CharacterRecipe b = CharacterPresets.Darlene();
            Check.Equal(CharacterPartIds.TopPlaidFlannel, b.Top, "Darlene preset mutated through a returned instance");
            Check.Equal(CharacterPresets.DarleneFlannelRed, b.Palette.top, "Darlene palette mutated through a returned instance");
            Check.False(ReferenceEquals(a, b), "presets must return fresh instances");
            a = CharacterPresets.CustomerDefault();
            a.Palette.skin = "#000000";
            Check.Equal("#C99A76", CharacterPresets.CustomerPalettes[0].skin, "CustomerDefault must clone its palette set");
        }

        [Test]
        private void FixedPresets_IgnoreSeed()
        {
            CharacterArchetype[] fixedArchetypes = { CharacterArchetype.Player, CharacterArchetype.Darlene, CharacterArchetype.Randy, CharacterArchetype.Shopkeeper, CharacterArchetype.Botanist };
            for (int i = 0; i < fixedArchetypes.Length; i++)
            {
                CharacterRecipe a = CharacterRecipeGenerator.ForArchetype(fixedArchetypes[i], 1);
                CharacterRecipe b = CharacterRecipeGenerator.ForArchetype(fixedArchetypes[i], 987654);
                CharacterRecipe c = CharacterRecipeGenerator.ForArchetype(fixedArchetypes[i], -42);
                Check.True(a.SameAs(b), fixedArchetypes[i] + " must ignore the seed");
                Check.True(a.SameAs(c), fixedArchetypes[i] + " must ignore negative seeds");
                Check.Equal(0, a.Seed, fixedArchetypes[i] + " fixed preset seed field stays 0");
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  Generator, pools, names
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Generator_SameSeed_IsDeterministic()
        {
            for (int seed = 0; seed < 300; seed++)
            {
                CharacterRecipe c1 = CharacterRecipeGenerator.Customer(seed);
                CharacterRecipe c2 = CharacterRecipeGenerator.Customer(seed);
                CharacterRecipe c3 = CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Customer, seed);
                Check.True(c1.SameAs(c2), "Customer(" + seed + ") not deterministic");
                Check.True(c1.SameAs(c3), "ForArchetype(Customer, " + seed + ") differs from Customer(" + seed + ")");
                Check.Equal(seed, c1.Seed, "customer seed field");

                CharacterRecipe p1 = CharacterRecipeGenerator.Cop(seed);
                CharacterRecipe p2 = CharacterRecipeGenerator.Cop(seed);
                CharacterRecipe p3 = CharacterRecipeGenerator.ForArchetype(CharacterArchetype.Cop, seed);
                Check.True(p1.SameAs(p2), "Cop(" + seed + ") not deterministic");
                Check.True(p1.SameAs(p3), "ForArchetype(Cop, " + seed + ") differs from Cop(" + seed + ")");
                Check.Equal(seed, p1.Seed, "cop seed field");
            }
            // negative seed must also be deterministic
            Check.True(CharacterRecipeGenerator.Customer(-12345).SameAs(CharacterRecipeGenerator.Customer(-12345)), "negative customer seed deterministic");
            Check.True(CharacterRecipeGenerator.Cop(int.MinValue).SameAs(CharacterRecipeGenerator.Cop(int.MinValue)), "int.MinValue cop seed deterministic");
            // golden
            CharacterRecipe g = CharacterRecipeGenerator.Customer(7);
            Check.Equal(CharacterArchetype.Customer, g.Archetype, "golden archetype");
            Check.InRange(g.Height, CharacterRecipeGenerator.CustomerHeightMeters(7) - 0.0005f, CharacterRecipeGenerator.CustomerHeightMeters(7) + 0.0005f, "golden height");
        }

        [Test]
        private void Pools_MatchCatalogueLists()
        {
            // customer pools vs catalogue customerVariation (live JSON when found)
            CheckPool("build", CharacterRecipeGenerator.CustomerBuilds, Catalogue.GetPool("build"));
            CheckPool("head", CharacterRecipeGenerator.CustomerHeads, Catalogue.GetPool("head"));
            CheckPool("hair", CharacterRecipeGenerator.CustomerHair, Catalogue.GetPool("hair"));
            CheckPool("facial_hair", CharacterRecipeGenerator.CustomerFacialHair, Catalogue.GetPool("facial_hair"));
            CheckPool("hat", CharacterRecipeGenerator.CustomerHat, Catalogue.GetPool("hat"));
            CheckPool("top", CharacterRecipeGenerator.CustomerTop, Catalogue.GetPool("top"));
            CheckPool("apron", CharacterRecipeGenerator.CustomerApron, Catalogue.GetPool("apron"));
            CheckPool("bottom", CharacterRecipeGenerator.CustomerBottom, Catalogue.GetPool("bottom"));
            CheckPool("shoes", CharacterRecipeGenerator.CustomerShoes, Catalogue.GetPool("shoes"));
            CheckPool("accessory", CharacterRecipeGenerator.CustomerAccessory, Catalogue.GetPool("accessory"));
            CheckPool("firstNames", CharacterNames.CustomerFirstNames, Catalogue.GetFirstNames());
            CheckPool("copNames", CharacterNames.OfficerNames, Catalogue.GetCopNames());
            Check.Equal(36, CharacterNames.CustomerFirstNames.Length, "36 first names");
            Check.Equal(10, CharacterNames.OfficerNames.Length, "10 officer names");

            // customer palette sets + labels
            string[][] cataloguePalettes = Catalogue.GetCustomerPalettes();
            string[] catalogueLabels = Catalogue.GetCustomerPaletteLabels();
            Check.Equal(cataloguePalettes.Length, CharacterPresets.CustomerPalettes.Length, "customer palette set count vs catalogue");
            Check.Equal(catalogueLabels.Length, CharacterPresets.CustomerPaletteLabels.Length, "palette label count vs catalogue");
            for (int i = 0; i < cataloguePalettes.Length; i++)
            {
                Check.Equal(catalogueLabels[i], CharacterPresets.CustomerPaletteLabels[i], "palette label " + i + " vs catalogue");
                for (int k = 0; k < Catalogue.PaletteSlotNames.Length; k++)
                {
                    Check.Equal(cataloguePalettes[i][k], CharacterPresets.CustomerPalettes[i].Get((PaletteSlot)k), "customer palette " + i + " " + Catalogue.PaletteSlotNames[k] + " vs catalogue");
                }
            }
            Check.Equal("Dust Denim", CharacterPresets.CustomerPaletteLabels[0], "palette 0 label");
            Check.Equal("Old Timer", CharacterPresets.CustomerPaletteLabels[catalogueLabels.Length - 1], "last palette label");

            // slot names + allowed part IDs mirror the catalogue "slots" object
            string[] slotNames = Catalogue.SlotNames;
            Check.Equal(10, slotNames.Length, "10 catalogue slot names");
            Check.Equal(string.Join(",", slotNames), string.Join(",", CharacterPartIds.SlotNames), "slot names vs catalogue");
            for (int i = 0; i < slotNames.Length; i++)
            {
                CheckPool("slots." + slotNames[i], CharacterPartIds.Allowed(slotNames[i]), Catalogue.GetSlotPartIds(slotNames[i]));
            }

            // palette keys mirror the catalogue paletteSlots (same 8 keys, same order)
            string[] paletteSlots = Catalogue.GetPaletteSlots();
            Check.Equal(8, paletteSlots.Length, "8 palette slots");
            for (int i = 0; i < paletteSlots.Length; i++)
            {
                Check.Equal(Catalogue.PaletteSlotNames[i], paletteSlots[i], "palette slot order " + i);
            }

            // height range mirrors the catalogue heightMeters
            Check.InRange(CharacterRecipeGenerator.CustomerMinHeight, Catalogue.GetHeightMin() - 1e-5f, Catalogue.GetHeightMin() + 1e-5f, "customer min height vs catalogue");
            Check.InRange(CharacterRecipeGenerator.CustomerMaxHeight, Catalogue.GetHeightMax() - 1e-5f, Catalogue.GetHeightMax() + 1e-5f, "customer max height vs catalogue");
        }

        private static void CheckPool(string label, string[] actual, string[] expected)
        {
            Check.Equal(expected.Length, actual.Length, label + " pool size");
            for (int i = 0; i < expected.Length; i++) Check.Equal(expected[i], actual[i], label + "[" + i + "]");
        }

        [Test]
        private void Generator_CustomerFollowsCataloguePools()
        {
            HashSet<string> looks = new HashSet<string>();
            HashSet<string> names = new HashSet<string>();
            HashSet<int> paletteIdx = new HashSet<int>();
            HashSet<int> heights = new HashSet<int>();
            float minH = float.MaxValue, maxH = float.MinValue;

            for (int seed = 0; seed < 900; seed++)
            {
                CharacterRecipe c = CharacterRecipeGenerator.Customer(seed);
                Check.Equal(0, c.Validate().Count, "Customer(" + seed + ") invalid: " + string.Join("; ", c.Validate()));
                Check.Equal(CharacterArchetype.Customer, c.Archetype, "archetype");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerBuilds, c.Build) >= 0, "build out of pool: " + c.Build);
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerHeads, c.Head) >= 0, "head out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerHair, c.Hair) >= 0, "hair out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerFacialHair, c.FacialHair) >= 0, "facial hair out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerHat, c.Hat) >= 0, "hat out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerTop, c.Top) >= 0, "top out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerApron, c.Apron) >= 0, "apron out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerBottom, c.Bottom) >= 0, "bottom out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerShoes, c.Shoes) >= 0, "shoes out of pool");
                Check.True(Array.IndexOf(CharacterRecipeGenerator.CustomerAccessory, c.Accessory) >= 0, "accessory out of pool");

                // reserved-out parts never appear on customers
                Check.Equal(CharacterPartIds.ApronNone, c.Apron, "customer apron always none");
                Check.True(c.Hat != CharacterPartIds.HatCopCap, "customer never cop cap");
                Check.True(c.Top != CharacterPartIds.TopSuit && c.Top != CharacterPartIds.TopCopUniform, "customer never suit/uniform");
                Check.True(c.Accessory != CharacterPartIds.AccessoryCrate && c.Accessory != CharacterPartIds.AccessoryHolster, "customer never crate/holster");

                int pal = -1;
                for (int i = 0; i < CharacterPresets.CustomerPalettes.Length; i++)
                {
                    if (CharacterPresets.CustomerPalettes[i].Get(PaletteSlot.Top) == c.Palette.top && CharacterPresets.CustomerPalettes[i].Get(PaletteSlot.Skin) == c.Palette.skin
                        && CharacterPresets.CustomerPalettes[i].Get(PaletteSlot.Accessory) == c.Palette.accessory) { pal = i; break; }
                }
                Check.True(pal >= 0, "customer palette is not one of the 9 catalogue sets");
                paletteIdx.Add(pal);

                Check.True(CharacterNames.IsValidCustomerName(c.DisplayName) && c.DisplayName != CharacterNames.CustomerFallback, "customer name not from pool: " + c.DisplayName);
                names.Add(c.DisplayName);

                float expectedHeight = 1.58f + ((((uint)seed >> 8) % 31u) * 0.01f);
                Check.InRange(c.Height, expectedHeight - 0.001f, expectedHeight + 0.001f, "customer height rule (seed " + seed + ")");
                if (c.Height < minH) minH = c.Height;
                if (c.Height > maxH) maxH = c.Height;
                Check.InRange(c.Height, 1.579f, 1.881f, "customer height range 1.58..1.88");

                looks.Add(c.Build + "|" + c.Head + "|" + c.Hair + "|" + c.FacialHair + "|" + c.Hat + "|" + c.Top + "|" + c.Bottom + "|" + c.Shoes + "|" + c.Accessory + "|" + pal);
            }
            // height rule: 1.58 + ((seed >>> 8) % 31) / 100 -> 31 one-centimetre steps (seed = k * 256 hits step k)
            for (int k = 0; k < 31; k++)
            {
                CharacterRecipe c = CharacterRecipeGenerator.Customer(k * 256);
                float expectedHeight = 1.58f + k * 0.01f;
                Check.InRange(CharacterRecipeGenerator.CustomerHeightMeters(k * 256), expectedHeight - 0.0001f, expectedHeight + 0.0001f, "height rule step " + k);
                Check.InRange(c.Height, expectedHeight - 0.001f, expectedHeight + 0.001f, "customer height step " + k + " (seed " + (k * 256) + ")");
                heights.Add(k);
            }
            Console.WriteLine("  customers (900 seeds): looks=" + looks.Count + " names=" + names.Count + " palettes=" + paletteIdx.Count + " heightSteps=" + heights.Count + " height=" + minH.ToString("0.00") + ".." + maxH.ToString("0.00") + " (0..899 seeds)");
            Check.True(names.Count >= 36, "all 36 first names reachable: " + names.Count);
            Check.Equal(9, paletteIdx.Count, "all 9 palette sets reachable");
            Check.Equal(31, heights.Count, "31 height steps reachable (1.58..1.88)");
            Check.InRange(minH, 1.579f, 1.581f, "min customer height 1.58 in seeds 0..899");
            Check.InRange(maxH, 1.609f, 1.611f, "max customer height 1.61 in seeds 0..899 (seed >>> 8 <= 3)");
            Check.True(looks.Count >= 400, "customer look variety too low: " + looks.Count);
            // min / max of the height rule
            CharacterRecipe tallest = CharacterRecipeGenerator.Customer(30 * 256);
            CharacterRecipe shortest = CharacterRecipeGenerator.Customer(0);
            Check.InRange(tallest.Height, 1.879f, 1.881f, "max customer height 1.88");
            Check.InRange(shortest.Height, 1.579f, 1.581f, "min customer height 1.58");
        }

        [Test]
        private void Cop_UsesCataloguePresetWithOfficerName()
        {
            HashSet<string> names = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                CharacterRecipe p = CharacterRecipeGenerator.Cop(seed);
                Check.Equal(0, p.Validate().Count, "Cop(" + seed + ") invalid: " + string.Join("; ", p.Validate()));
                Check.Equal(CharacterArchetype.Cop, p.Archetype, "cop archetype");
                Check.Equal(seed, p.Seed, "cop seed stored");
                Check.True(CharacterNames.OfficerNames.Length == 10 && Array.IndexOf(CharacterNames.OfficerNames, p.DisplayName) >= 0, "cop name from officer pool: " + p.DisplayName);
                names.Add(p.DisplayName);
                Check.InRange(p.Height, 1.839f, 1.841f, "cop height 1.84");
                Check.Equal(CharacterPartIds.HatCopCap, p.Hat, "cop hat");
                Check.Equal(CharacterPartIds.TopCopUniform, p.Top, "cop top");
                Check.Equal(CharacterPartIds.BottomTrousers, p.Bottom, "cop trousers");
                Check.Equal(CharacterPartIds.ShoesDressShoes, p.Shoes, "cop dress shoes");
                Check.Equal(CharacterPartIds.AccessoryHolster, p.Accessory, "cop holster");
                Check.Equal(CharacterPartIds.FacialHairMoustache, p.FacialHair, "cop moustache");
                Check.Equal(CharacterPartIds.HeadSquare, p.Head, "cop head square");
                Check.Equal(CharacterPartIds.HairShort, p.Hair, "cop short hair");
                Check.Equal(CharacterPartIds.BuildAverage, p.Build, "cop average build");
                Check.Equal(CharacterPartIds.ApronNone, p.Apron, "cop no apron");
                Check.Equal(CharacterPresets.CopPalette().top, p.Palette.top, "cop navy");
                Check.Equal(CharacterPresets.CopPalette().accessory, p.Palette.accessory, "cop holster black");
            }
            Check.Equal(10, names.Count, "all 10 officer names reachable");
        }

        [Test]
        private void Names_ResolveAndComeFromPools()
        {
            Check.Equal(CharacterNames.CustomerFallback, CharacterNames.Resolve(null, CharacterArchetype.Customer), "null customer name fallback");
            Check.Equal(CharacterNames.CustomerFallback, CharacterNames.Resolve("", CharacterArchetype.Customer), "empty customer name fallback");
            Check.Equal(CharacterNames.CustomerFallback, CharacterNames.Resolve("   ", CharacterArchetype.Customer), "blank customer name fallback");
            Check.Equal(CharacterNames.CopFallback, CharacterNames.Resolve(null, CharacterArchetype.Cop), "null cop name fallback");
            Check.Equal(CharacterNames.CopFallback, CharacterNames.Resolve("  ", CharacterArchetype.Cop), "blank cop name fallback");
            Check.Equal("Regular", CharacterNames.CustomerFallback, "customer fallback literal");
            Check.Equal("Night cop", CharacterNames.CopFallback, "cop fallback literal");
            Check.Equal("Darlene", CharacterNames.Resolve("", CharacterArchetype.Darlene), "Darlene fallback");
            Check.Equal("Randy", CharacterNames.Resolve("", CharacterArchetype.Randy), "Randy fallback");
            Check.Equal("Shopkeeper", CharacterNames.Resolve("", CharacterArchetype.Shopkeeper), "Shopkeeper fallback");
            Check.Equal("The Suit", CharacterNames.Resolve("", CharacterArchetype.Player), "Player fallback");
            Check.Equal("Rosa", CharacterNames.Resolve("", CharacterArchetype.Botanist), "Botanist fallback");
            Check.Equal("Rosa", CharacterNames.Resolve("   ", CharacterArchetype.Botanist), "blank Botanist fallback");
            Check.Equal("Rosa", CharacterNames.BotanistName, "BotanistName literal");
            Check.Equal("Earl", CharacterNames.Resolve("  Earl  ", CharacterArchetype.Customer), "trims names");

            HashSet<string> uniqueCustomers = new HashSet<string>(CharacterNames.CustomerFirstNames);
            Check.Equal(36, uniqueCustomers.Count, "36 unique customer names");
            HashSet<string> uniqueOfficers = new HashSet<string>(CharacterNames.OfficerNames);
            Check.Equal(10, uniqueOfficers.Count, "10 unique officer names");
            Check.True(Array.IndexOf(CharacterNames.CustomerFirstNames, "Darlene") < 0 && Array.IndexOf(CharacterNames.CustomerFirstNames, "Randy") < 0, "no named-character collision");
            for (int i = 0; i < CharacterNames.OfficerNames.Length; i++)
            {
                Check.True(CharacterNames.OfficerNames[i].StartsWith("Officer ", StringComparison.Ordinal), "officer prefix");
            }
            Check.True(!string.IsNullOrEmpty(CharacterNames.CustomerNameAt(-99)), "negative name index");
            Check.True(!string.IsNullOrEmpty(CharacterNames.OfficerNameAt(999)), "large officer index");
            Check.True(CharacterNames.IsValidCustomerName("Regular"), "fallback is valid customer name");
            Check.True(CharacterNames.IsValidOfficerName("Night cop"), "fallback is valid officer name");
            Check.False(CharacterNames.IsValidCustomerName("Officer Tatum"), "officer name is not a customer name");
        }

        // ---------------------------------------------------------------------------------------------
        //  Palettes, recipes, constants
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Palette_HexParser()
        {
            float r, g, b;
            Check.True(CharacterPalette.TryParseHex("#A8322A", out r, out g, out b), "parse #A8322A");
            Check.InRange(r, 0.6588f, 0.6589f, "A8 red");
            Check.InRange(g, 0.1960f, 0.1962f, "32 green");
            Check.InRange(b, 0.1647f, 0.1648f, "2A blue");
            Check.True(CharacterPalette.TryParseHex("a8322a", out r, out g, out b), "parse without # and lowercase");
            Check.True(CharacterPalette.TryParseHex("#FFFFFF", out r, out g, out b) && r == 1f && g == 1f && b == 1f, "white");
            Check.True(CharacterPalette.TryParseHex("#000000", out r, out g, out b) && r == 0f && g == 0f && b == 0f, "black");
            Check.False(CharacterPalette.TryParseHex(null, out r, out g, out b), "null");
            Check.False(CharacterPalette.TryParseHex("", out r, out g, out b), "empty");
            Check.False(CharacterPalette.TryParseHex("#FFF", out r, out g, out b), "shorthand rejected");
            Check.False(CharacterPalette.TryParseHex("#GGGGGG", out r, out g, out b), "bad digits");
            Check.False(CharacterPalette.TryParseHex("#FFFFFFF", out r, out g, out b), "too long");
            Color c = CharacterPalette.ToColor("#FF8000");
            Check.InRange(c.r, 0.999f, 1.001f, "ToColor r");
            Check.InRange(c.g, 0.501f, 0.503f, "ToColor g");
            Check.Equal(1f, c.a, "ToColor alpha");
            Check.Equal(Color.white.r, CharacterPalette.ToColor("nope").r, "invalid hex -> white");

            CharacterPalette pal = CharacterPresets.DarlenePalette();
            Check.Equal("#6E211F", pal.Get(PaletteSlot.TopAccent), "Get(TopAccent)");
            Check.Equal("#7A4A2E", pal.Get(PaletteSlot.Accessory), "Get(Accessory)");
            pal.Set(PaletteSlot.Shoes, "#123456");
            Check.Equal("#123456", pal.shoes, "Set(Shoes)");
            CharacterPalette clone = pal.Clone();
            clone.Set(PaletteSlot.Skin, "#000000");
            Check.Equal(pal.skin, "#D9A17C", "clone is independent");
            pal.Set(PaletteSlot.Hair, "bad");
            List<string> errors = pal.Validate();
            Check.Equal(1, errors.Count, "one palette error");
            Check.True(errors[0].Contains("Hair"), "palette error names the slot");
        }

        [Test]
        private void KitColors_ConstantsAndHex()
        {
            Check.Equal(27, KitColors.Count, "8 palette slots + 19 catalogue constants");
            Check.Equal(8, KitColors.PaletteSlotCount, "8 palette slots");
            // catalogue "constants" object (file order -> KitColor 8..8+N-1, hex by constant name)
            string[] constantNames = Catalogue.GetConstantNames();
            string[] constantHexes = Catalogue.GetConstantHexes();
            Check.Equal(constantNames.Length, constantHexes.Length, "catalogue constants name/hex counts");
            Check.Equal(19, constantNames.Length, "19 catalogue constants");
            Check.Equal(KitColors.PaletteSlotCount + constantNames.Length, KitColors.Count, "KitColors.Count = 8 palette slots + catalogue constants");
            for (int i = 0; i < constantNames.Length; i++)
            {
                KitColor c = (KitColor)(8 + i);
                string expectedName = char.ToUpperInvariant(constantNames[i][0]) + constantNames[i].Substring(1);
                Check.Equal(expectedName, c.ToString(), "KitColor enum name/order vs catalogue constant " + i);
                Check.Equal(constantNames[i], KitColors.NameOf(c), "KitColors.NameOf(" + c + ")");
                Check.Equal(constantHexes[i], KitColors.ConstantHex(c), "KitColor." + c + " hex vs catalogue");
                Check.False(KitColors.IsPaletteSlot(c), "constant is not a palette slot");
            }
            Check.Equal("#D9A227", KitColors.ConstantHex(KitColor.HardHatYellow), "hardHatYellow");
            Check.Equal("#5A3E2B", KitColors.ConstantHex(KitColor.CrateWood), "crateWood");
            Check.Equal("#8A5A1E", KitColors.ConstantHex(KitColor.BottleAmber), "bottleAmber");
            Check.Equal("#E3D2AE", KitColors.ConstantHex(KitColor.LabelCream), "labelCream");
            Check.Equal("#2E2A26", KitColors.ConstantHex(KitColor.BottleCap), "bottleCap");
            Check.Equal(null, KitColors.ConstantHex(KitColor.Top), "palette slot has no constant hex");

            CharacterPalette pal = CharacterPresets.DarlenePalette();
            Check.Equal("#7A4A2E", KitColors.Hex(KitColor.Accessory, pal), "Hex(Accessory) = palette accessory (Darlene cap)");
            Check.Equal("#2E2A26", KitColors.Hex(KitColor.Apron, pal), "Hex(Apron) = palette apron (Darlene cap mesh)");
            Check.Equal("#6E211F", KitColors.Hex(KitColor.TopAccent, pal), "Hex(TopAccent) = palette topAccent (Darlene plaid dark)");
            Check.Equal("#5A3E2B", KitColors.Hex(KitColor.CrateWood, pal), "Hex(CrateWood) = fixed constant, not palette");
            Check.Equal("#5A3E2B", KitColors.Hex(KitColor.CrateWood, CharacterPresets.PlayerPalette()), "crate wood is palette-independent");

            List<PartPiece> pieces = CharacterKit.Build(CharacterPresets.Darlene());
            KitColor[] used = CharacterKit.UsedColors(pieces);
            for (int i = 1; i < used.Length; i++) Check.True((int)used[i - 1] < (int)used[i], "UsedColors ascending/unique");
            Check.True(Array.IndexOf(used, KitColor.CrateWood) >= 0, "Darlene uses crate wood");
            Check.True(Array.IndexOf(used, KitColor.BottleAmber) >= 0, "Darlene uses bottle amber");
            Check.True(Array.IndexOf(used, KitColor.PlaidCream) >= 0, "Darlene uses plaid cream");
            Check.True(Array.IndexOf(used, KitColor.BottleCap) >= 0, "Darlene uses bottle cap");
        }

        [Test]
        private void Recipe_CloneValidateAndEquality()
        {
            CharacterRecipe a = CharacterPresets.Randy();
            CharacterRecipe b = a.Clone();
            Check.True(a.SameAs(b), "clone equals original");
            Check.False(ReferenceEquals(a, b), "clone is a new instance");
            b.Palette.topAccent = "#000000";
            Check.False(a.SameAs(b), "palette change breaks equality");
            b = a.Clone();
            b.Accessory = "not_a_part";
            Check.False(a.SameAs(b), "slot change breaks equality");
            List<string> errors = b.Validate();
            Check.Equal(1, errors.Count, "unknown part id is flagged: " + string.Join("; ", errors));
            Check.True(errors[0].Contains("accessory"), "error names the slot");

            CharacterRecipe t = CharacterPresets.Player();
            Check.Equal(CharacterPartIds.TopSuit, t.GetSlot("top"), "GetSlot(top)");
            Check.Equal(CharacterPartIds.AccessoryTie, t.GetSlot("accessory"), "GetSlot(accessory)");
            Check.Equal(null, t.GetSlot("nope"), "GetSlot unknown");
            t.SetSlot("facial_hair", CharacterPartIds.FacialHairStubble);
            Check.Equal(CharacterPartIds.FacialHairStubble, t.FacialHair, "SetSlot(facial_hair)");
            for (int i = 0; i < CharacterPartIds.SlotNames.Length; i++)
            {
                string slot = CharacterPartIds.SlotNames[i];
                Check.True(CharacterPartIds.Allowed(slot) != null, "Allowed(" + slot + ")");
                Check.True(CharacterPartIds.IsAllowed(slot, t.GetSlot(slot)), "value allowed in " + slot);
            }
            Check.Equal(10, CharacterPartIds.SlotNames.Length, "10 slot names");
            Check.Equal(8, CharacterPalette.SlotCount, "8 palette slots");
            t.HeightScale = 0f;
            Check.True(t.Validate().Count >= 1, "zero HeightScale is invalid");
        }

        // ---------------------------------------------------------------------------------------------
        //  Meshes
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Mesh_WellFormed_AllArchetypes_AndSeeds()
        {
            CharacterRecipe[] fixedRecipes = { CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(), CharacterPresets.CustomerDefault(), CharacterPresets.Cop() };
            for (int i = 0; i < fixedRecipes.Length; i++)
            {
                CharacterRecipe r = fixedRecipes[i];
                string label = r.Archetype + "/" + r.DisplayName;
                MeshData body = CharacterMeshBuilder.BuildBody(r);
                MeshData head = CharacterMeshBuilder.BuildHead(r);
                MeshData combined = CharacterMeshBuilder.BuildCombined(r);
                AssertMeshWellFormed(body, label + ".body");
                AssertMeshWellFormed(head, label + ".head");
                AssertMeshWellFormed(combined, label + ".combined", false, true);
                Check.Equal(body.TriangleCount + head.TriangleCount, combined.TriangleCount, label + ": combined tris = body + head");
                Check.Equal(body.SubMeshCount, head.SubMeshCount, label + ": body and head share the submesh layout");
                Check.True(combined.TriangleCount < CharacterMeshBuilder.HardTriangleCap, label + ": over the 5000 cap");
            }
            for (int seed = 0; seed < 120; seed++)
            {
                AssertMeshWellFormed(CharacterMeshBuilder.BuildCombined(CharacterRecipeGenerator.Customer(seed)), "Customer(" + seed + ")", false, true);
            }
            for (int seed = 0; seed < 20; seed++)
            {
                AssertMeshWellFormed(CharacterMeshBuilder.BuildCombined(CharacterRecipeGenerator.Cop(seed)), "Cop(" + seed + ")", false, true);
            }
        }

        [Test]
        private void Mesh_TriangleBudgets_Printed()
        {
            CharacterRecipe[] fixedRecipes = { CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Player(), CharacterPresets.Shopkeeper(), CharacterPresets.CustomerDefault(), CharacterPresets.Cop() };
            string line = "  tris:";
            for (int i = 0; i < fixedRecipes.Length; i++)
            {
                CharacterRecipe r = fixedRecipes[i];
                MeshData body = CharacterMeshBuilder.BuildBody(r);
                MeshData head = CharacterMeshBuilder.BuildHead(r);
                int total = body.TriangleCount + head.TriangleCount;
                line += " " + r.DisplayName.Replace(" ", "_") + "=" + total + " (body " + body.TriangleCount + " + head " + head.TriangleCount + ", " + body.SubMeshCount + " submeshes)";
                // presets with their signature details stay inside the high-poly procedural band (and under the hard cap)
                Check.True(total <= 9000, r.Archetype + " above the high-poly 9,000 triangle procedural ceiling: " + total);
                Check.True(total >= 2500, r.Archetype + " below the high-poly 2,500 triangle target: " + total);
                Check.True(total < CharacterMeshBuilder.HardTriangleCap, r.Archetype + " over the hard triangle cap: " + total);
            }

            // pool extremes from the catalogue pools (customerVariation): min = bald_thin + none + no hat +
            // tank_top + trousers + sneakers + none; max = curly + full_grey + trucker_cap + plaid_flannel +
            // trousers + work_boots + tool_belt (rolled sleeve split forearm included). Exact high-poly totals.
            CharacterRecipe minRecipe = MakeRecipe("average", "round", "bald_thin", "none", "none", "tank_top", "none", "trousers", "sneakers", "none");
            CharacterRecipe maxRecipe = MakeRecipe("average", "round", "curly", "full_grey", "trucker_cap", "plaid_flannel", "none", "trousers", "work_boots", "tool_belt");
            int cusMin = CharacterMeshBuilder.BuildCombined(minRecipe).TriangleCount;
            int cusMax = CharacterMeshBuilder.BuildCombined(maxRecipe).TriangleCount;
            Check.Equal(4164, cusMin, "customer pool min tris (high-poly kit)");
            Check.Equal(6672, cusMax, "customer pool max tris (high-poly kit, rolled sleeve included)");

            float cusSum = 0f;
            int copTris = 0;
            // Seeded details (CharacterRecipe.Details) are additive: the slot-part mesh (Details stripped)
            // stays inside the customer pool range, and the full seeded mesh adds at most
            // CharacterDetails.CustomerMaxDetails x MaxDetailTriangles (3 x 96 = 288) on top.
            int detailCeiling = CharacterDetails.CustomerMaxDetails * CharacterDetails.MaxDetailTriangles;
            int cusFullMin = int.MaxValue, cusFullMax = int.MinValue, copMin = int.MaxValue, copMax = int.MinValue;
            for (int seed = 0; seed < 300; seed++)
            {
                CharacterRecipe c = CharacterRecipeGenerator.Customer(seed);
                int ct = CharacterMeshBuilder.BuildCombined(c).TriangleCount;
                CharacterRecipe cBare = c.Clone();
                cBare.Details = CharacterDetails.None;
                int bareTris = CharacterMeshBuilder.BuildCombined(cBare).TriangleCount;
                Check.True(bareTris >= cusMin && bareTris <= cusMax, "customer slot-part tris inside pool range: " + bareTris);
                Check.True(ct >= bareTris && ct <= cusMax + detailCeiling, "customer full tris (base + details) inside range: " + ct + " (base " + bareTris + ")");
                if (ct < cusFullMin) cusFullMin = ct;
                if (ct > cusFullMax) cusFullMax = ct;
                cusSum += ct;

                CharacterRecipe cop = CharacterRecipeGenerator.Cop(seed);
                copTris = CharacterMeshBuilder.BuildCombined(cop).TriangleCount;
                CharacterRecipe copBare = cop.Clone();
                copBare.Details = CharacterDetails.None;
                Check.Equal(5548, CharacterMeshBuilder.BuildCombined(copBare).TriangleCount, "cop slot-part tris (high-poly kit)");
                Check.True(copTris > 5548 && copTris <= 5548 + 4 * CharacterDetails.MaxDetailTriangles, "cop full tris inside base + detail range: " + copTris);
                if (copTris < copMin) copMin = copTris;
                if (copTris > copMax) copMax = copTris;
            }
            line += " | Cop=" + copMin + ".." + copMax + " (base 5548 + duty belt/mic/extra) | Customer pool " + cusMin + ".." + cusMax + " base, " + cusFullMin + ".." + cusFullMax + " with details (avg " + (cusSum / 300f).ToString("0") + " over 300 seeds)";
            Console.WriteLine(line);
        }

        [Test]
        private void Mesh_BoundsSanity()
        {
            CharacterRecipe[] recipes =
            {
                CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(),
                CharacterPresets.CustomerDefault(), CharacterPresets.Cop()
            };
            List<CharacterRecipe> all = new List<CharacterRecipe>(recipes);
            for (int seed = 0; seed < 60; seed++) all.Add(CharacterRecipeGenerator.Customer(seed));
            all.Add(CharacterRecipeGenerator.Cop(5));

            for (int i = 0; i < all.Count; i++)
            {
                CharacterRecipe r = all[i];
                MeshData m = CharacterMeshBuilder.BuildCombined(r);
                float minX, maxX, minY, maxY, minZ, maxZ;
                Bounds(m, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
                string label = r.Archetype + "/" + r.DisplayName;
                Check.InRange(minY, -0.01f, 0.01f, label + ": feet must sit on y=0");
                Check.InRange(maxY, r.Height - 0.06f, r.Height + 0.25f, label + ": top of head/hat vs height " + r.Height.ToString("0.00"));
                Check.True(maxX - minX > 0.3f, label + ": too narrow (" + (maxX - minX) + ")");
                Check.True(maxZ - minZ > 0.15f, label + ": too shallow");
                Check.True(maxX - minX < 1.2f, label + ": too wide (" + (maxX - minX) + ")");
            }
            // Darlene: head top 1.68, cap top ~1.78 (catalogue: trucker cap top 2.097 * 1.68/1.98)
            float dx0, dx1, dy0, dy1, dz0, dz1;
            Bounds(CharacterMeshBuilder.BuildCombined(CharacterPresets.Darlene()), out dx0, out dx1, out dy0, out dy1, out dz0, out dz1);
            Check.InRange(dy1, 1.75f, 1.81f, "Darlene cap top ~1.78 m");
            Check.True(dz1 > 0.45f, "Darlene crate reaches ~0.49 m in front");
            Bounds(CharacterMeshBuilder.BuildCombined(CharacterPresets.Randy()), out dx0, out dx1, out dy0, out dy1, out dz0, out dz1);
            Check.InRange(dy1, 1.80f, 1.86f, "Randy hair top ~1.83 m (head top 1.80)");

            // HeightScale scales verticals only; horizontal widths stay from the build (catalogue rule)
            CharacterRecipe tall = CharacterRecipeGenerator.Customer(12345);
            CharacterRecipe shorty = tall.Clone();
            shorty.HeightScale = tall.HeightScale * 0.8f;
            float ax0, ax1, ay0, ay1, az0, az1, bx0, bx1, by0, by1, bz0, bz1;
            Bounds(CharacterMeshBuilder.BuildCombined(tall), out ax0, out ax1, out ay0, out ay1, out az0, out az1);
            Bounds(CharacterMeshBuilder.BuildCombined(shorty), out bx0, out bx1, out by0, out by1, out bz0, out bz1);
            Check.InRange(by1, ay1 * 0.8f - 0.002f, ay1 * 0.8f + 0.002f, "HeightScale 0.8 scales heights proportionally");
            Check.InRange(bx1 - bx0, ax1 - ax0 - 0.001f, ax1 - ax0 + 0.001f, "HeightScale leaves widths unchanged");
            Check.InRange(by0, -0.01f, 0.01f, "scaled character still stands on y=0");
        }

        [Test]
        private void Mesh_Deterministic_ForSameRecipe()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                CharacterRecipe r = CharacterRecipeGenerator.Customer(seed);
                MeshData a = CharacterMeshBuilder.BuildCombined(r);
                MeshData b = CharacterMeshBuilder.BuildCombined(r.Clone());
                Check.True(MeshEquals(a, b), "same recipe must build identical vertex data (seed " + seed + ")");
            }
            MeshData c0 = CharacterMeshBuilder.BuildCombined(CharacterRecipeGenerator.Customer(0));
            MeshData c1 = CharacterMeshBuilder.BuildCombined(CharacterRecipeGenerator.Customer(1));
            Check.False(MeshEquals(c0, c1), "different customer seeds should produce different meshes");
            MeshData d0 = CharacterMeshBuilder.BuildCombined(CharacterPresets.Darlene());
            MeshData d1 = CharacterMeshBuilder.BuildCombined(CharacterPresets.Darlene());
            Check.True(MeshEquals(d0, d1), "Darlene mesh is deterministic");
            // Cop(0) and Cop(1): the slot-part geometry is identical across seeds (only the officer name
            // and the seeded detail choice differ); their full meshes are each deterministic.
            CharacterRecipe cop0 = CharacterRecipeGenerator.Cop(0);
            CharacterRecipe cop1 = CharacterRecipeGenerator.Cop(1);
            Check.True(MeshEquals(CharacterMeshBuilder.BuildCombined(cop0), CharacterMeshBuilder.BuildCombined(CharacterRecipeGenerator.Cop(0))), "Cop(0) mesh deterministic");
            CharacterRecipe cop0Bare = cop0.Clone(); cop0Bare.Details = CharacterDetails.None;
            CharacterRecipe cop1Bare = cop1.Clone(); cop1Bare.Details = CharacterDetails.None;
            Check.True(MeshEquals(CharacterMeshBuilder.BuildCombined(cop0Bare), CharacterMeshBuilder.BuildCombined(cop1Bare)), "cop slot-part geometry identical across seeds (name + details change only)");
        }

        [Test]
        private void HeadMesh_RelativeToNeckPivot_BodyExcludesHead()
        {
            CharacterRecipe r = CharacterPresets.Darlene();
            float s = r.HeightScale;
            MeshData body = CharacterMeshBuilder.BuildBody(r);
            MeshData head = CharacterMeshBuilder.BuildHead(r);
            MeshData combined = CharacterMeshBuilder.BuildCombined(r);
            float minX, maxX, minY, maxY, minZ, maxZ;
            Bounds(body, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
            Check.InRange(maxY, 1.70f * s, 1.79f * s, "body mesh tops out at the neck/collar, not the head (max y " + maxY + ")");
            Bounds(head, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
            Check.True(minY <= 0.062f * s, "head mesh reaches the chin ((1.74 - 1.68) * HeightScale above the neck pivot): " + minY);
            Check.True(minY >= -0.06f * s, "no head group piece dangles absurdly below the neck pivot (ponytail tip): " + minY);
            Check.InRange(maxY, (r.Height - 1.68f * s) - 0.02f, (r.Height - 1.68f * s) + 0.15f, "head mesh top (cap) relative to the neck pivot");
            Check.True(head.TriangleCount > 0 && body.TriangleCount > 0, "body and head both have geometry");
            Check.Equal(combined.TriangleCount, body.TriangleCount + head.TriangleCount, "combined = body + head");
            Check.Equal(combined.VertexCount, body.VertexCount + head.VertexCount, "combined vertex count");
            Check.Equal(body.SubMeshCount, head.SubMeshCount, "body and head share the submesh layout");
        }

        // ---------------------------------------------------------------------------------------------
        //  Kit vs catalogue slot roles
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Kit_Darlene_DrawsHerCatalogueSwatches()
        {
            CharacterRecipe d = CharacterPresets.Darlene();
            MeshData combined = CharacterMeshBuilder.BuildCombined(d);
            HashSet<string> hexes = HexSet(combined, d.Palette);
            // the three swatches the old slot map failed to draw
            Check.True(hexes.Contains("#7A4A2E"), "Darlene mesh draws #7A4A2E (Char_Darlene_Cap, accessory slot)");
            Check.True(hexes.Contains("#2E2A26"), "Darlene mesh draws #2E2A26 (Char_Darlene_Cap_Mesh, apron slot)");
            Check.True(hexes.Contains("#6E211F"), "Darlene mesh draws #6E211F (Char_Darlene_Flannel_Dark, topAccent)");
            Check.True(hexes.Contains("#A8322A"), "Darlene mesh draws #A8322A (flannel red, top)");
            Check.True(hexes.Contains("#5A3E2B"), "Darlene mesh draws #5A3E2B (crate wood constant)");
            Check.True(hexes.Contains("#8A5A1E"), "Darlene mesh draws #8A5A1E (bottle amber constant)");
            Check.True(hexes.Contains("#E3D2AE"), "Darlene mesh draws #E3D2AE (plaid cream + label cream constant)");
            Check.True(hexes.Contains("#3E5878") && hexes.Contains("#4A3628") && hexes.Contains("#D9A17C") && hexes.Contains("#5A3A26"), "Darlene jeans/boots/skin/hair swatches drawn");

            // the submeshes carrying those hexes actually have triangles
            Check.True(SubMeshTris(combined, KitColor.Accessory) > 0, "accessory slot has triangles (trucker cap crown + brim)");
            Check.True(SubMeshTris(combined, KitColor.Apron) > 0, "apron slot has triangles (trucker cap mesh + snap strap)");
            Check.True(SubMeshTris(combined, KitColor.TopAccent) > 0, "topAccent has triangles (plaid dark bands)");
            Check.True(SubMeshTris(combined, KitColor.Top) > 0, "top has triangles (flannel)");
            Check.True(SubMeshTris(combined, KitColor.PlaidCream) > 0, "plaid cream constant has triangles");
            Check.True(SubMeshTris(combined, KitColor.CrateWood) > 0, "crate wood constant has triangles");
            Check.True(SubMeshTris(combined, KitColor.BottleAmber) > 0, "bottle amber constant has triangles");
            Check.True(SubMeshTris(combined, KitColor.LabelCream) > 0, "label cream constant has triangles");
            Check.True(SubMeshTris(combined, KitColor.BottleCap) > 0, "bottle cap constant has triangles");

            for (int s = 0; s < combined.SubMeshColors.Length; s++)
            {
                string hex = KitColors.Hex(combined.SubMeshColors[s], d.Palette);
                Check.True(CharacterPalette.IsHex(hex), "submesh " + s + " resolves to a valid hex");
                Check.True(combined.SubMeshCounts[s] > 0, "submesh " + s + " non-empty");
            }
            // 8 palette slots + 4 crate constants + plaid cream + steel (belt buckle) + soda pop = exact count check
            Check.True(hexes.Count >= 12, "Darlene uses at least 12 distinct colours: " + hexes.Count);
        }

        [Test]
        private void Kit_HatSlotRoles()
        {
            // trucker cap: crown + brim + button in accessory, mesh back + snap strap in apron.
            // Darlene's signature details (bandana + waist apron, which also uses the apron slot for the
            // dark half-apron) are stripped here so the counts stay the catalogue hat slot roles only.
            CharacterRecipe darleneBare = CharacterPresets.Darlene();
            darleneBare.Details = CharacterDetails.None;
            List<PartPiece> darlene = CharacterKit.Build(darleneBare);
            int truckerAcc = CountColor(darlene, KitColor.Accessory);
            int truckerApron = CountColor(darlene, KitColor.Apron);
            Check.Equal(4, truckerAcc, "trucker cap crown/domed crown/brim/button use the accessory slot");
            Check.Equal(2, truckerApron, "trucker cap mesh back + snap strap use the apron slot");

            // fedora: crown + brim in accessory, band in apron
            CharacterRecipe fedoraRecipe = BaseRecipe();
            fedoraRecipe.Hat = CharacterPartIds.HatFedora;
            List<PartPiece> fedora = CharacterKit.Build(fedoraRecipe);
            Check.Equal(2, CountColor(fedora, KitColor.Accessory, MeshGroup.Head), "fedora brim + crown use accessory");
            Check.Equal(1, CountColor(fedora, KitColor.Apron, MeshGroup.Head), "fedora band uses apron");

            // hard hat: fixed $hardHatYellow only
            CharacterRecipe hardHatRecipe = BaseRecipe();
            hardHatRecipe.Hat = CharacterPartIds.HatHardHat;
            List<PartPiece> hardHat = CharacterKit.Build(hardHatRecipe);
            Check.Equal(3, CountColor(hardHat, KitColor.HardHatYellow, MeshGroup.Head), "hard hat shell/brim/ridge use $hardHatYellow");
            Check.Equal(0, CountColor(hardHat, KitColor.TopAccent, MeshGroup.Head), "hard hat does not use a palette slot");

            // cop cap: crown top, band + visor accessory, badge topAccent
            List<PartPiece> cop = CharacterKit.Build(CharacterRecipeGenerator.Cop(0));
            Check.Equal(1, CountColor(cop, KitColor.Top, MeshGroup.Head), "cop cap crown uses top (navy)");
            Check.Equal(2, CountColor(cop, KitColor.Accessory, MeshGroup.Head), "cop cap band + visor use accessory");
            Check.Equal(1, CountColor(cop, KitColor.TopAccent, MeshGroup.Head), "cop cap badge uses topAccent");
        }

        [Test]
        private void Kit_CrateAndAccessorySlotRoles()
        {
            List<PartPiece> darlene = CharacterKit.Build(CharacterPresets.Darlene());
            int bottles = 0, labels = 0, caps = 0, crateWood = 0;
            for (int i = 0; i < darlene.Count; i++)
            {
                PartPiece p = darlene[i];
                if (p.Kind == PrimitiveKind.Lathe && p.Profile == CharacterKit.Bottle && p.Color == KitColor.BottleAmber) bottles++;
                if (p.Kind == PrimitiveKind.Ring && p.Color == KitColor.BottleCap) caps++;
                if (p.Kind == PrimitiveKind.Box && p.Color == KitColor.LabelCream) labels++;
                if (p.Color == KitColor.CrateWood) crateWood++;
            }
            Check.Equal(4, bottles, "Darlene carries exactly 4 lathe bottles ($bottleAmber)");
            Check.Equal(4, labels, "4 bottle labels ($labelCream)");
            Check.Equal(4, caps, "4 bottle cap rings ($bottleCap)");
            Check.Equal(9, crateWood, "crate floor + 2 end panels + 6 slats ($crateWood)");
            Check.Equal(0, CountColor(darlene, KitColor.Accessory, MeshGroup.Body), "no body accessory pieces on Darlene (accessory slot carries the cap)");
            Check.Equal("crate", CharacterKit.ArmPoseFor(CharacterPresets.Darlene()), "Darlene arm pose = crate");
            Check.Equal("crossed", CharacterKit.ArmPoseFor(CharacterPresets.Randy()), "Randy arm pose = crossed");
            Check.Equal("down", CharacterKit.ArmPoseFor(CharacterPresets.Player()), "Player arm pose = down");
            Check.Equal("down", CharacterKit.ArmPoseFor(CharacterPresets.Cop()), "Cop arm pose = down");

            // nobody else carries a crate or lathe bottle
            CharacterRecipe[] others = { CharacterPresets.Player(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(), CharacterPresets.CustomerDefault(), CharacterPresets.Cop(), CharacterRecipeGenerator.Customer(3) };
            for (int i = 0; i < others.Length; i++)
            {
                List<PartPiece> pieces = CharacterKit.Build(others[i]);
                Check.False(CharacterKit.ArmPoseFor(others[i]) == "crate", others[i].Archetype + " must not use the crate pose");
                int bottleLathes = 0;
                for (int k = 0; k < pieces.Count; k++)
                {
                    if (pieces[k].Kind == PrimitiveKind.Lathe && pieces[k].Profile == CharacterKit.Bottle) bottleLathes++;
                }
                Check.Equal(0, bottleLathes, others[i].Archetype + " has no bottle lathe");
                Check.Equal(0, CountColor(pieces, KitColor.CrateWood, MeshGroup.Body), others[i].Archetype + " has no crate wood");
            }

            // holster + tool belt leather use the accessory slot (catalogue role)
            CharacterRecipe holsterRecipe = BaseRecipe();
            holsterRecipe.Accessory = CharacterPartIds.AccessoryHolster;
            List<PartPiece> holster = CharacterKit.Build(holsterRecipe);
            Check.Equal(2, CountColor(holster, KitColor.Accessory, MeshGroup.Body), "holster pouch + belt strap use accessory");
            Check.Equal(2, CountColor(holster, KitColor.GunMetal, MeshGroup.Body), "pistol grip + hammer use $gunMetal");
            CharacterRecipe beltRecipe = BaseRecipe();
            beltRecipe.Accessory = CharacterPartIds.AccessoryToolBelt;
            List<PartPiece> belt = CharacterKit.Build(beltRecipe);
            Check.Equal(4, CountColor(belt, KitColor.Accessory, MeshGroup.Body), "tool belt + 2 side pouches + centre pouch use accessory");
            Check.Equal(1, CountColor(belt, KitColor.WoodHandle, MeshGroup.Body), "hammer handle uses $woodHandle");
            Check.Equal(2, CountColor(belt, KitColor.Steel, MeshGroup.Body), "belt buckle + hammer head use $steel");
            Check.Equal(1, CountColor(CharacterKit.Build(BaseRecipe()), KitColor.Steel, MeshGroup.Body), "base belt buckle uses $steel");
            CharacterRecipe glassesRecipe = BaseRecipe();
            glassesRecipe.Accessory = CharacterPartIds.AccessoryGlasses;
            List<PartPiece> glasses = CharacterKit.Build(glassesRecipe);
            Check.Equal(2, CountColor(glasses, KitColor.LensGlass, MeshGroup.Head), "2 lens blocks use $lensGlass");
            Check.Equal(3, CountColor(glasses, KitColor.Accessory, MeshGroup.Head), "2 temple arms + bridge use accessory");
        }

        [Test]
        private void Kit_ArchetypeSignatures()
        {
            // Randy: canvas apron + crossed arms (horizontal forearm capsules) + rolled sleeves + full walrus moustache
            List<PartPiece> randy = CharacterKit.Build(CharacterPresets.Randy());
            int apronPieces = 0, horizontalCapsules = 0, topCapsules = 0, skinCapsules = 0;
            for (int i = 0; i < randy.Count; i++)
            {
                PartPiece p = randy[i];
                if (p.Color == KitColor.Apron) apronPieces++;
                if (p.Kind == PrimitiveKind.Capsule)
                {
                    if (p.RotX >= 60f && p.RotX <= 120f) horizontalCapsules++;
                    if (p.Color == KitColor.Top) topCapsules++;
                    if (p.Color == KitColor.Skin) skinCapsules++;
                }
            }
            Check.True(apronPieces >= 12, "Randy apron pieces (bib, skirt panels, pocket, straps, ties, knot): " + apronPieces);
            Check.True(horizontalCapsules >= 2, "Randy has horizontal forearm capsules (crossed arms): " + horizontalCapsules);
            Check.Equal(4, topCapsules, "Randy rolled sleeves: 2 upper + 2 partial forearm capsules in top colour");
            Check.Equal(2, skinCapsules, "Randy bare forearms: 2 skin capsules beyond the rolled sleeve");

            // Player: arms down (no horizontal arm capsules), suit + tie, 2 elbow blobs
            List<PartPiece> player = CharacterKit.Build(CharacterPresets.Player());
            int playerHorizontal = 0, elbowBlobs = 0, tiePieces = 0;
            for (int i = 0; i < player.Count; i++)
            {
                PartPiece p = player[i];
                if (p.Kind == PrimitiveKind.Capsule && p.RotX >= 60f && p.RotX <= 120f) playerHorizontal++;
                if (p.Kind == PrimitiveKind.Lathe && p.Profile == CharacterKit.ElbowBlob) elbowBlobs++;
                if (p.Color == KitColor.Accessory) tiePieces++;
            }
            Check.Equal(0, playerHorizontal, "Player arms hang down (no horizontal arm capsules)");
            Check.Equal(2, elbowBlobs, "2 elbow joint blobs (one per arm)");
            Check.Equal(2, tiePieces, "Player tie: knot + blade");
        }

        // ---------------------------------------------------------------------------------------------
        //  Every part ID / combination builds a valid mesh
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Kit_EveryAllowedPartId_BuildsValidMesh()
        {
            for (int slotIndex = 0; slotIndex < CharacterPartIds.SlotNames.Length; slotIndex++)
            {
                string slot = CharacterPartIds.SlotNames[slotIndex];
                string[] allowed = CharacterPartIds.Allowed(slot);
                Check.True(allowed != null && allowed.Length > 0, "no allowed parts for slot " + slot);
                for (int i = 0; i < allowed.Length; i++)
                {
                    CharacterRecipe r = BaseRecipe();
                    r.SetSlot(slot, allowed[i]);
                    Check.Equal(0, r.Validate().Count, slot + "=" + allowed[i] + " invalid");
                    MeshData m = CharacterMeshBuilder.BuildCombined(r);
                    AssertMeshWellFormed(m, slot + "=" + allowed[i], false, true);
                    Check.True(m.TriangleCount >= 800, slot + "=" + allowed[i] + " suspiciously low tris: " + m.TriangleCount);
                    Check.True(m.TriangleCount < CharacterMeshBuilder.HardTriangleCap, slot + "=" + allowed[i] + " over cap: " + m.TriangleCount);
                }
            }

            // every top works with every accessory + apron (incl. crate pose)
            string[] tops = CharacterPartIds.Top;
            string[] accessories = CharacterPartIds.Accessory;
            string[] aprons = CharacterPartIds.Apron;
            for (int t = 0; t < tops.Length; t++)
            {
                for (int a = 0; a < accessories.Length; a++)
                {
                    for (int p = 0; p < aprons.Length; p++)
                    {
                        CharacterRecipe r = BaseRecipe();
                        r.Top = tops[t];
                        r.Accessory = accessories[a];
                        r.Apron = aprons[p];
                        MeshData m = CharacterMeshBuilder.BuildCombined(r);
                        AssertMeshWellFormed(m, tops[t] + "+" + accessories[a] + "+" + aprons[p], false, true);
                        Check.True(m.TriangleCount < CharacterMeshBuilder.HardTriangleCap, "over cap: " + tops[t] + "+" + accessories[a]);
                    }
                }
            }
            // every top with every hat and every sleeve-affecting shade
            string[] hats = CharacterPartIds.Hat;
            for (int t = 0; t < tops.Length; t++)
            {
                for (int h = 0; h < hats.Length; h++)
                {
                    CharacterRecipe r = BaseRecipe();
                    r.Top = tops[t];
                    r.Hat = hats[h];
                    r.Apron = CharacterPartIds.ApronNone;
                    AssertMeshWellFormed(CharacterMeshBuilder.BuildCombined(r), tops[t] + "+" + hats[h], false, true);
                }
            }
            // builds x bottoms x shoes x heads x hair
            string[] builds = CharacterPartIds.Build;
            string[] bottoms = CharacterPartIds.Bottom;
            string[] shoes = CharacterPartIds.Shoes;
            string[] heads = CharacterPartIds.Head;
            string[] hairs = CharacterPartIds.Hair;
            for (int b = 0; b < builds.Length; b++)
            {
                for (int bo = 0; bo < bottoms.Length; bo++)
                {
                    for (int s = 0; s < shoes.Length; s++)
                    {
                        CharacterRecipe r = BaseRecipe();
                        r.Build = builds[b];
                        r.Bottom = bottoms[bo];
                        r.Shoes = shoes[s];
                        r.Head = heads[(b + bo + s) % heads.Length];
                        r.Hair = hairs[(b * 3 + bo + s) % hairs.Length];
                        r.Hat = hats[(b + bo + s) % hats.Length];
                        MeshData m = CharacterMeshBuilder.BuildCombined(r);
                        AssertMeshWellFormed(m, builds[b] + "/" + bottoms[bo] + "/" + shoes[s] + "/" + r.Head + "/" + r.Hair, false, true);
                        float minX, maxX, minY, maxY, minZ, maxZ;
                        Bounds(m, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
                        Check.InRange(minY, -0.01f, 0.01f, "feet on ground for " + builds[b]);
                        Check.True(maxX - minX > 0.3f, "width > 0.3 for " + builds[b]);
                    }
                }
            }
            // every facial hair x every head
            string[] facial = CharacterPartIds.FacialHair;
            for (int f = 0; f < facial.Length; f++)
            {
                for (int h = 0; h < heads.Length; h++)
                {
                    CharacterRecipe r = BaseRecipe();
                    r.FacialHair = facial[f];
                    r.Head = heads[h];
                    r.Hair = hairs[(f + h) % hairs.Length];
                    AssertMeshWellFormed(CharacterMeshBuilder.BuildCombined(r), facial[f] + "+" + heads[h], false, true);
                }
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  Unity layer under stubs (assembler, ProceduralCharacter, materials, nameplate hook)
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Assembler_SpawnPlayer_NoNameplate_AndHierarchyWired()
        {
            NameplateAttacher.Calls.Clear();
            CharacterMaterials.ClearCache();
            CharacterRecipe recipe = CharacterPresets.Player();
            GameObject go = CharacterAssembler.SpawnPlayer(null, new Vector3(1f, 0f, 2f), 0f);

            Check.Equal("Character_Player_The Suit", go.name, "player root name");
            Check.InRange(go.transform.position.x, 0.999f, 1.001f, "player x");
            Check.InRange(go.transform.position.z, 1.999f, 2.001f, "player z");

            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.NotNull(pc, "ProceduralCharacter on root");
            Check.True(pc.IsBuilt, "player built");
            Check.True(pc.IsPlayer, "IsPlayer");
            Check.Equal(CharacterArchetype.Player, pc.Archetype, "Archetype");
            Check.Equal("The Suit", pc.DisplayName, "DisplayName");
            Check.True(pc.Recipe.SameAs(recipe), "recipe stored");

            // head anchor above the head: local y = height + 0.17, parented to the root
            Check.NotNull(pc.HeadAnchor, "HeadAnchor");
            Check.True(ReferenceEquals(pc.HeadAnchor.parent, go.transform), "HeadAnchor parented to root");
            Check.InRange(pc.HeadAnchor.localPosition.y, pc.Height + 0.17f - 1e-4f, pc.Height + 0.17f + 1e-4f, "HeadAnchor height");
            Check.InRange(pc.HeadAnchor.localPosition.x, -1e-5f, 1e-5f, "HeadAnchor x");

            // head mesh child at the neck pivot: 1.68 * HeightScale (catalogue skeleton)
            Transform head = go.transform.Find("Head");
            Check.NotNull(head, "Head child");
            Check.True(ReferenceEquals(head, pc.HeadTransform), "HeadTransform");
            Check.InRange(head.localPosition.y, 1.68f * recipe.HeightScale - 1e-4f, 1.68f * recipe.HeightScale + 1e-4f, "Head pivot y");
            Check.Equal(2, pc.Renderers.Length, "two renderers (body + head)");

            // meshes
            MeshData bodyData = CharacterMeshBuilder.BuildBody(recipe);
            MeshData headData = CharacterMeshBuilder.BuildHead(recipe);
            MeshFilter bodyFilter = go.GetComponent<MeshFilter>();
            MeshRenderer bodyRenderer = go.GetComponent<MeshRenderer>();
            Check.NotNull(bodyFilter, "body MeshFilter");
            Check.NotNull(bodyRenderer, "body MeshRenderer");
            Check.NotNull(bodyFilter.sharedMesh, "body mesh");
            Check.Equal(bodyData.VertexCount, bodyFilter.sharedMesh.vertices.Length, "body vertex count on Mesh");
            Check.Equal(bodyData.TriangleCount * 3, SumSubMesh(bodyFilter.sharedMesh), "body triangle indices on Mesh");
            Check.Equal(bodyData.SubMeshCount, bodyFilter.sharedMesh.subMeshCount, "body submesh count");
            Check.Equal(bodyData.SubMeshCount, bodyRenderer.sharedMaterials.Length, "one material per used colour submesh");
            MeshFilter headFilter = head.gameObject.GetComponent<MeshFilter>();
            Check.NotNull(headFilter, "head MeshFilter");
            Check.NotNull(headFilter.sharedMesh, "head mesh");
            Check.Equal(headData.VertexCount, headFilter.sharedMesh.vertices.Length, "head vertex count on Mesh");
            Check.Equal(headData.TriangleCount * 3, SumSubMesh(headFilter.sharedMesh), "head triangle indices on Mesh");
            Check.True(ReferenceEquals(head.gameObject.GetComponent<MeshRenderer>().sharedMaterials, bodyRenderer.sharedMaterials), "head shares the material array");

            // materials carry the palette / constant colours of each submesh
            for (int s = 0; s < bodyData.SubMeshCount; s++)
            {
                Material mat = bodyRenderer.sharedMaterials[s];
                Check.NotNull(mat, "material " + s);
                string hex = KitColors.Hex(bodyData.SubMeshColors[s], recipe.Palette);
                Color expected = CharacterPalette.ToColor(hex);
                Check.InRange(mat.color.r, expected.r - 1e-4f, expected.r + 1e-4f, "material r submesh " + s + " (" + hex + ")");
                Check.InRange(mat.color.g, expected.g - 1e-4f, expected.g + 1e-4f, "material g submesh " + s);
                Check.InRange(mat.color.b, expected.b - 1e-4f, expected.b + 1e-4f, "material b submesh " + s);
                Check.Equal(1f, mat.color.a, "material alpha");
            }
            // the player suit has its white shirt V (#E8E3D8) and dark tie (#17191F) as submesh materials
            bool whiteShirt = false, darkTie = false;
            for (int s = 0; s < bodyData.SubMeshCount; s++)
            {
                string hex = KitColors.Hex(bodyData.SubMeshColors[s], recipe.Palette);
                if (hex == "#E8E3D8") whiteShirt = true;
                if (hex == "#17191F") darkTie = true;
            }
            Check.True(whiteShirt, "player shirt white submesh present");
            Check.True(darkTie, "player dark tie submesh present");

            // collider sized to the character
            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Check.NotNull(col, "CapsuleCollider");
            Check.InRange(col.height, recipe.Height - 1e-4f, recipe.Height + 1e-4f, "collider height");
            Check.InRange(col.radius, 0.2799f, 0.2801f, "collider radius 0.28");
            Check.InRange(col.center.y, recipe.Height * 0.5f - 1e-4f, recipe.Height * 0.5f + 1e-4f, "collider centre y = height/2");

            // never a nameplate for the player
            Check.Equal(0, NameplateAttacher.Calls.Count, "player must not get a nameplate");
        }

        [Test]
        private void Assembler_SpawnNpc_AttachesNameplateOnce()
        {
            NameplateAttacher.Calls.Clear();
            CharacterRecipe expected = CharacterRecipeGenerator.Customer(7);
            GameObject go = CharacterAssembler.SpawnCustomer(7, null, new Vector3(0f, 0f, 0f), 90f);
            Check.Equal("Character_Customer_" + expected.DisplayName, go.name, "customer root name");
            Check.InRange(go.transform.rotation.eulerY, 89.99f, 90.01f, "yaw applied");
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.True(pc.Recipe.SameAs(expected), "customer recipe matches generator");
            Check.False(pc.IsPlayer, "customer is not the player");
            Check.Equal(expected.DisplayName, pc.DisplayName, "customer DisplayName");
            Check.Equal(1, NameplateAttacher.Calls.Count, "exactly one nameplate call");
            Check.Equal(go.name + "|" + expected.DisplayName + "|HeadAnchor", NameplateAttacher.Calls[0], "nameplate call args");
            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Check.InRange(col.height, expected.Height - 1e-4f, expected.Height + 1e-4f, "customer collider height = recipe height");
            Check.InRange(pc.HeadAnchor.localPosition.y, expected.Height + 0.17f - 1e-4f, expected.Height + 0.17f + 1e-4f, "customer head anchor");

            NameplateAttacher.Calls.Clear();
            CharacterRecipe copRecipe = CharacterRecipeGenerator.Cop(3);
            GameObject cop = CharacterAssembler.SpawnCop(3, null, new Vector3(-2f, 0f, 1f), 180f);
            Check.Equal("Character_Cop_" + copRecipe.DisplayName, cop.name, "cop root name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "cop nameplate call");
            Check.Equal(cop.name + "|" + copRecipe.DisplayName + "|HeadAnchor", NameplateAttacher.Calls[0], "cop nameplate args");
            Check.True(cop.GetComponent<ProceduralCharacter>().DisplayName.StartsWith("Officer ", StringComparison.Ordinal), "cop display name is an officer name");
            Check.InRange(cop.GetComponent<CapsuleCollider>().height, 1.839f, 1.841f, "cop collider height 1.84");

            NameplateAttacher.Calls.Clear();
            GameObject darlene = CharacterAssembler.SpawnDarlene(null, new Vector3(14.3f, 0.10f, 8.6f), 0f);
            Check.Equal("Character_Darlene_Darlene", darlene.name, "Darlene root name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Darlene nameplate call");
            Check.Equal(CharacterPartIds.AccessoryCrate, darlene.GetComponent<ProceduralCharacter>().Recipe.Accessory, "Darlene has the crate");
            Check.InRange(darlene.GetComponent<ProceduralCharacter>().Height, 1.679f, 1.681f, "Darlene height 1.68");
        }

        [Test]
        private void Assembler_Spawn_RespectsParentPositionAndYaw()
        {
            NameplateAttacher.Calls.Clear();
            GameObject parentObject = new GameObject("NPC_Root");
            parentObject.transform.position = new Vector3(5f, 0f, -3f);
            Transform parent = parentObject.transform;

            CharacterRecipe recipe = CharacterPresets.Randy();
            GameObject go = CharacterAssembler.Spawn(recipe, parent, new Vector3(2f, 0f, 1f), 45f);
            Check.True(ReferenceEquals(go.transform.parent, parent), "parented under parent");
            Check.InRange(go.transform.position.x, 1.999f, 2.001f, "world position = pos (spawn position is world space)");
            Check.InRange(go.transform.position.z, 0.999f, 1.001f, "world z = pos.z");
            Check.InRange(go.transform.localPosition.x, -3.001f, -2.999f, "local position = pos - parent");
            Check.InRange(go.transform.localPosition.z, 3.999f, 4.001f, "local z = pos.z - parent.z");
            Check.InRange(go.transform.rotation.eulerY, 44.99f, 45.01f, "yaw");
            Check.Equal("Character_Randy_Randy", go.name, "Randy root name");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Randy nameplate call");

            NameplateAttacher.Calls.Clear();
            CharacterArchetype[] all = { CharacterArchetype.Player, CharacterArchetype.Darlene, CharacterArchetype.Randy, CharacterArchetype.Shopkeeper, CharacterArchetype.Customer, CharacterArchetype.Cop, CharacterArchetype.Botanist };
            for (int i = 0; i < all.Length; i++)
            {
                GameObject spawned = CharacterAssembler.SpawnArchetype(all[i], 5, null, Vector3.zero, 0f);
                ProceduralCharacter pc = spawned.GetComponent<ProceduralCharacter>();
                Check.Equal(all[i], pc.Archetype, "archetype " + all[i]);
                Check.Equal(all[i] == CharacterArchetype.Player, pc.IsPlayer, "IsPlayer for " + all[i]);
                Check.True(spawned.name.StartsWith("Character_" + all[i] + "_", StringComparison.Ordinal), "root naming for " + all[i]);
            }
            Check.Equal(6, NameplateAttacher.Calls.Count, "nameplate attached for the 6 non-player archetypes only");

            // SpawnShopkeeper / SpawnRandy convenience entry points
            Check.Equal("Character_Shopkeeper_Shopkeeper", CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f).name, "SpawnShopkeeper name");
            Check.Equal("Character_Randy_Randy", CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f).name, "SpawnRandy name");
            Check.Equal("Character_Botanist_Rosa", CharacterAssembler.SpawnBotanist(null, Vector3.zero, 0f).name, "SpawnBotanist name");
        }

        [Test]
        private void ProceduralCharacter_InspectorAwake_BuildsFromArchetypeAndSeed()
        {
            NameplateAttacher.Calls.Clear();
            GameObject go = new GameObject("SceneNpc");
            ProceduralCharacter pc = go.AddComponent<ProceduralCharacter>();
            Check.True(pc.IsBuilt, "Awake builds the default inspector recipe");
            Check.True(pc.Recipe.SameAs(CharacterRecipeGenerator.Customer(0)), "inspector default = Customer seed 0");
            Check.False(pc.IsPlayer, "inspector default is not the player");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Awake attaches the nameplate once");
            Check.NotNull(pc.HeadAnchor, "Awake head anchor");
            Check.NotNull(pc.HeadTransform, "Awake head transform");
            Check.Equal(2, pc.Renderers.Length, "Awake renderers");
        }

        [Test]
        private void ProceduralCharacter_Rebuild_RefreshesNameplateText()
        {
            NameplateAttacher.Calls.Clear();
            CharacterRecipe first = CharacterRecipeGenerator.Customer(2);
            GameObject go = CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            CharacterNameplate plate = go.GetComponentInChildren<CharacterNameplate>(true);
            Check.NotNull(plate, "nameplate created on spawn");
            Check.Equal(first.DisplayName, pc.DisplayName, "spawned DisplayName");
            Check.Equal(first.DisplayName, plate.DisplayText, "nameplate text = spawned customer name");
            Check.Equal(1, CountNameplates(go), "one nameplate child after spawn");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Attach called once on spawn");

            // rebuild with a renamed recipe clone: same nameplate instance, new text
            CharacterRecipe renamed = CharacterRecipeGenerator.Customer(2).Clone();
            renamed.DisplayName = "Big Earl";
            pc.Rebuild(renamed);
            Check.Equal("Big Earl", pc.DisplayName, "DisplayName after rename");
            Check.True(ReferenceEquals(plate, go.GetComponentInChildren<CharacterNameplate>(true)), "same nameplate instance after rename");
            Check.Equal("Big Earl", plate.DisplayText, "nameplate text follows the renamed recipe");
            Check.Equal(1, CountNameplates(go), "still one nameplate after rename");
            Check.Equal(1, NameplateAttacher.Calls.Count, "rename rebuild must not call Attach again");

            // rebuild into another archetype's preset: text becomes the preset display name
            pc.Rebuild(CharacterPresets.Darlene());
            Check.Equal("Darlene", pc.DisplayName, "DisplayName after preset rebuild");
            Check.Equal("Darlene", plate.DisplayText, "nameplate text after preset rebuild");
            Check.Equal(1, CountNameplates(go), "still one nameplate after preset rebuild");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Attach still called exactly once over spawn + 2 rebuilds");

            // blank display name resolves to the role fallback on both pc and nameplate
            CharacterRecipe blank = CharacterRecipeGenerator.Customer(4).Clone();
            blank.DisplayName = "   ";
            pc.Rebuild(blank);
            Check.Equal(CharacterNames.CustomerFallback, pc.DisplayName, "blank name resolves to fallback");
            Check.Equal(CharacterNames.CustomerFallback, plate.DisplayText, "nameplate text uses the fallback for blank names");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Attach still called once after blank-name rebuild");

            // a player body never gets a nameplate, even after Rebuild with a non-player recipe
            NameplateAttacher.Calls.Clear();
            GameObject playerGo = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
            ProceduralCharacter playerPc = playerGo.GetComponent<ProceduralCharacter>();
            CharacterRecipe playerRecipe = CharacterPresets.Player().Clone();
            playerRecipe.DisplayName = "Someone Else";
            playerPc.Rebuild(playerRecipe);
            Check.Equal(0, CountNameplates(playerGo), "player body has no nameplate after Rebuild");
            Check.Equal(0, NameplateAttacher.Calls.Count, "no Attach call for player spawn/rebuild");
        }

        private static int CountNameplates(GameObject go)
        {
            int count = 0;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform child = t.GetChild(i);
                if (child.gameObject.name == NameplateAttacher.NameplateObjectName || child.gameObject.GetComponent<CharacterNameplate>() != null) count++;
            }
            return count;
        }

        [Test]
        private void ProceduralCharacter_Rebuild_UpdatesRecipeWithoutSecondNameplate()
        {
            NameplateAttacher.Calls.Clear();
            GameObject go = CharacterAssembler.SpawnCustomer(2, null, Vector3.zero, 0f);
            ProceduralCharacter pc = go.GetComponent<ProceduralCharacter>();
            Check.Equal(1, NameplateAttacher.Calls.Count, "first build attaches the nameplate");
            int customerTris = SumSubMesh(go.GetComponent<MeshFilter>().sharedMesh) / 3;

            CharacterRecipe darlene = CharacterPresets.Darlene();
            pc.Rebuild(darlene);
            Check.True(pc.Recipe.SameAs(darlene), "Rebuild stores the new recipe");
            Check.InRange(pc.Height, 1.679f, 1.681f, "Rebuild height");
            Check.InRange(pc.HeadAnchor.localPosition.y, 1.68f + 0.17f - 0.005f, 1.68f + 0.17f + 0.005f, "Rebuild moves the head anchor");
            CapsuleCollider col = go.GetComponent<CapsuleCollider>();
            Check.InRange(col.height, 1.679f, 1.681f, "Rebuild resizes the collider");
            Check.Equal(CharacterMeshBuilder.BuildBody(darlene).TriangleCount * 3, SumSubMesh(go.GetComponent<MeshFilter>().sharedMesh), "Rebuild swaps the body mesh");
            Check.True(SumSubMesh(go.GetComponent<MeshFilter>().sharedMesh) / 3 != customerTris, "Rebuild changed the mesh");
            Check.Equal(1, NameplateAttacher.Calls.Count, "Rebuild must not attach a second nameplate");
            Check.Equal(CharacterMeshBuilder.BuildBody(darlene).SubMeshCount, go.GetComponent<MeshRenderer>().sharedMaterials.Length, "Rebuild updates the material array");
            CharacterNameplate plate = go.GetComponentInChildren<CharacterNameplate>(true);
            Check.NotNull(plate, "customer has a nameplate");
            Check.Equal("Darlene", plate.DisplayText, "Rebuild refreshes the nameplate text to the new DisplayName");
            Check.Equal(1, CountNameplates(go), "still exactly one nameplate child");

            NameplateAttacher.Calls.Clear();
            GameObject player = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
            player.GetComponent<ProceduralCharacter>().Rebuild(CharacterPresets.Darlene());
            Check.Equal(0, NameplateAttacher.Calls.Count, "player body keeps IsPlayer through Rebuild and gets no nameplate");
        }

        [Test]
        private void Materials_SharedCachePerHex()
        {
            CharacterMaterials.ClearCache();
            Material a = CharacterMaterials.Get("#A8322A");
            Material b = CharacterMaterials.Get("#a8322a");
            Material c = CharacterMaterials.Get("A8322A");
            Material d = CharacterMaterials.Get("#3E5878");
            Check.NotNull(a, "material created");
            Check.True(ReferenceEquals(a, b), "cache is case-insensitive");
            Check.True(ReferenceEquals(a, c), "cache tolerates a missing #");
            Check.False(ReferenceEquals(a, d), "different hex -> different material");
            Check.Equal(2, CharacterMaterials.CachedCount, "two cached materials");
            Check.Equal("Char_#A8322A", a.name, "material name");
            Check.InRange(a.color.r, 0.6588f, 0.6589f, "material r");
            Check.InRange(a.color.g, 0.1960f, 0.1962f, "material g");
            Check.InRange(a.color.b, 0.1647f, 0.1648f, "material b");
            Check.Equal("Universal Render Pipeline/Lit", a.shader.name, "URP Lit preferred");
            Check.Equal(CharacterMaterials.DefaultSmoothness, a.GetFloat("_Smoothness"), "smoothness set");
            Check.Equal(0f, a.GetFloat("_Metallic"), "metallic 0");
            Material invalid = CharacterMaterials.Get("not-a-color");
            Check.NotNull(invalid, "invalid hex still yields a material");
            Check.Equal("Char_#FFFFFF", invalid.name, "invalid hex -> white");
            Check.Equal(CharacterMaterials.DefaultSmoothness, invalid.GetFloat("_Smoothness"), "invalid-hex material smoothness");

            // two spawned Darlenes share the same material instances (static cache, no per-instance clones)
            CharacterMaterials.ClearCache();
            GameObject p1 = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            GameObject p2 = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            Material[] m1 = p1.GetComponent<MeshRenderer>().sharedMaterials;
            Material[] m2 = p2.GetComponent<MeshRenderer>().sharedMaterials;
            Check.Equal(m1.Length, m2.Length, "same submesh count");
            Check.True(ReferenceEquals(m1[0], m2[0]), "Darlenes share their palette materials");
            bool foundCapMat = false;
            for (int i = 0; i < m1.Length; i++)
            {
                if (m1[i].name == "Char_#7A4A2E") foundCapMat = true;
            }
            Check.True(foundCapMat, "Darlene has a #7A4A2E material (cap)");
        }

        private static int SumSubMesh(Mesh mesh)
        {
            if (mesh == null || mesh.subMeshTriangles == null) return 0;
            int sum = 0;
            for (int s = 0; s < mesh.subMeshTriangles.Length; s++)
            {
                if (mesh.subMeshTriangles[s] != null) sum += mesh.subMeshTriangles[s].Length;
            }
            return sum;
        }
    }
}
