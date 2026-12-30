// Visual-detail pass (CharacterDetails + CharacterKit.AppendDetails): pure catalogue/selection checks,
// per-detail mesh well-formedness + triangle budgets, head/body attachment, and the NPC-only fill light.
// Engine-free apart from the hand-written stubs in UnityStubs.cs.
using System;
using System.Collections.Generic;
using System.IO;
using Underlord.Gameplay.Characters;
using Underlord.Gameplay.Characters.Nameplates;
using UnityEngine;

namespace Underlord.CharacterVerifier
{
    public sealed class CharacterDetailTests
    {
        // ---------------------------------------------------------------------------------------------
        //  Helpers
        // ---------------------------------------------------------------------------------------------

        private static CharacterRecipe BaseRecipe(string build = CharacterPartIds.BuildAverage)
        {
            CharacterRecipe r = new CharacterRecipe();
            r.Archetype = CharacterArchetype.Customer;
            r.Seed = 1;
            r.DisplayName = "Test";
            r.Build = build;
            r.Head = CharacterPartIds.HeadRound;
            r.Hair = CharacterPartIds.HairShort;
            r.FacialHair = CharacterPartIds.FacialHairNone;
            r.Hat = CharacterPartIds.HatNone;
            r.Top = CharacterPartIds.TopShirt;
            r.Apron = CharacterPartIds.ApronNone;
            r.Bottom = CharacterPartIds.BottomTrousers;
            r.Shoes = CharacterPartIds.ShoesWorkBoots;
            r.Accessory = CharacterPartIds.AccessoryNone;
            r.Details = CharacterDetails.None;
            r.Palette = CharacterPresets.CustomerPalettes[0].Clone();
            r.HeightScale = CharacterPresets.HeightScaleFor(1.80f);
            r.WidthScale = 1f;
            return r;
        }

        /// <summary>Base recipe adjusted until <paramref name="detail"/> is applicable (apron / denim jacket slots).</summary>
        private static CharacterRecipe RecipeFor(string detail, string build = CharacterPartIds.BuildAverage)
        {
            CharacterRecipe r = BaseRecipe(build);
            if (detail == CharacterDetails.NameTag || detail == CharacterDetails.PocketPens || detail == CharacterDetails.ApronShears
                || detail == CharacterDetails.HipRag || detail == CharacterDetails.BarTowel)
            {
                r.Apron = CharacterPartIds.ApronCanvas;
            }
            if (detail == CharacterDetails.Hood) r.Top = CharacterPartIds.TopDenimJacket;
            r.Details = detail;
            return r;
        }

        private static bool IsHeadDetail(string id)
        {
            return id == CharacterDetails.Beanie || id == CharacterDetails.Earrings;
        }

        private static CharacterRecipe Bare(CharacterRecipe r)
        {
            CharacterRecipe c = r.Clone();
            c.Details = CharacterDetails.None;
            return c;
        }

        private static void ValidateMesh(MeshData m, string label, bool requireAllSubMeshesNonEmpty)
        {
            Check.True(m.Vertices != null && m.Vertices.Length > 0, label + ": no vertices");
            Check.Equal(m.Vertices.Length, m.Normals.Length, label + ": normals length");
            Check.Equal(m.Vertices.Length, m.UVs.Length, label + ": uvs length");
            Check.True(m.Triangles != null && m.Triangles.Length > 0 && m.Triangles.Length % 3 == 0, label + ": bad triangle array");
            Check.Equal(m.Triangles.Length / 3, m.TriangleCount, label + ": TriangleCount");
            int sum = 0;
            for (int s = 0; s < m.SubMeshCounts.Length; s++)
            {
                Check.True(m.SubMeshCounts[s] >= 0 && m.SubMeshCounts[s] % 3 == 0, label + ": submesh " + s + " count");
                if (requireAllSubMeshesNonEmpty) Check.True(m.SubMeshCounts[s] > 0, label + ": empty submesh " + s + " (" + m.SubMeshColors[s] + ")");
                sum += m.SubMeshCounts[s];
            }
            Check.Equal(m.Triangles.Length, sum, label + ": submesh counts sum");
            for (int i = 0; i < m.Vertices.Length; i++)
            {
                Vector3 v = m.Vertices[i];
                Check.True(Finite(v.x) && Finite(v.y) && Finite(v.z), label + ": non-finite vertex " + i);
                Vector3 n = m.Normals[i];
                Check.True(Finite(n.x) && Finite(n.y) && Finite(n.z), label + ": non-finite normal " + i);
                Check.InRange(n.magnitude, 0.999f, 1.001f, label + ": normal " + i + " not unit length");
            }
            for (int i = 0; i < m.Triangles.Length; i++)
            {
                Check.True(m.Triangles[i] >= 0 && m.Triangles[i] < m.Vertices.Length, label + ": index out of range");
            }
            for (int s = 0; s < m.SubMeshCounts.Length; s++)
            {
                Check.True(m.SubMeshCounts[s] < 3 || m.SubMeshCounts[s] % 3 == 0, label + ": submesh not triangles");
            }
        }

        private static bool Finite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        private static void Bounds(MeshData m, out float minX, out float maxX, out float minY, out float maxY, out float minZ, out float maxZ)
        {
            minX = minY = minZ = float.MaxValue;
            maxX = maxY = maxZ = float.MinValue;
            for (int i = 0; i < m.Vertices.Length; i++)
            {
                Vector3 v = m.Vertices[i];
                if (v.x < minX) minX = v.x; if (v.x > maxX) maxX = v.x;
                if (v.y < minY) minY = v.y; if (v.y > maxY) maxY = v.y;
                if (v.z < minZ) minZ = v.z; if (v.z > maxZ) maxZ = v.z;
            }
        }

        // ---------------------------------------------------------------------------------------------
        //  Pure catalogue / selection
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Details_Catalogue_IdsUnique_Known_PoolsValid()
        {
            Check.True(CharacterDetails.All.Length >= 24, "detail catalogue size: " + CharacterDetails.All.Length);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                string id = CharacterDetails.All[i];
                Check.True(!string.IsNullOrEmpty(id), "empty detail id");
                Check.True(seen.Add(id), "duplicate detail id: " + id);
                Check.True(CharacterDetails.IsKnown(id), "IsKnown(" + id + ")");
                Check.True(id == id.Trim().ToLowerInvariant(), "detail id must be lowercase snake_case: " + id);
                for (int c = 0; c < id.Length; c++)
                {
                    char ch = id[c];
                    Check.True((ch >= 'a' && ch <= 'z') || ch == '_', "detail id character outside [a-z_]: " + id);
                }
            }
            Check.False(CharacterDetails.IsKnown(""), "empty id not known");
            Check.False(CharacterDetails.IsKnown(null), "null id not known");
            Check.False(CharacterDetails.IsKnown("toolbelt"), "unknown id not known");
            Check.False(CharacterDetails.IsKnown(CharacterDetails.ToolPouch + "s"), "near-miss id not known");

            Check.True(CharacterDetails.CustomerPool.Length >= 12, "customer pool size: " + CharacterDetails.CustomerPool.Length);
            for (int i = 0; i < CharacterDetails.CustomerPool.Length; i++)
            {
                string id = CharacterDetails.CustomerPool[i];
                Check.True(CharacterDetails.IsKnown(id), "pool id known: " + id);
                Check.Equal(-1, Array.IndexOf(CharacterDetails.CopExtras, id), "pool id is not a cop extra: " + id);
            }
            // the pool holds conflicting neck/strap pairs on purpose (scarf / bandana / lanyard ...): the seeded
            // selector filters them through Conflicts (asserted in Details_Customer_SeededSelection_DeterministicAndValid)
            Check.True(CharacterDetails.Conflicts(CharacterDetails.Scarf, CharacterDetails.Bandana), "pool's scarf / bandana conflict is filtered by the selector");
            Check.Equal(4, CharacterDetails.CopExtras.Length, "4 cop extras");
            for (int i = 0; i < CharacterDetails.CopExtras.Length; i++)
            {
                Check.True(CharacterDetails.IsKnown(CharacterDetails.CopExtras[i]), "cop extra known: " + CharacterDetails.CopExtras[i]);
                Check.Equal(-1, Array.IndexOf(CharacterDetails.CustomerPool, CharacterDetails.CopExtras[i]), "cop extra not in the customer pool");
            }
            // conflicts are symmetric and include identity
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                Check.True(CharacterDetails.Conflicts(CharacterDetails.All[i], CharacterDetails.All[i]), "self conflict " + CharacterDetails.All[i]);
                for (int j = 0; j < CharacterDetails.All.Length; j++)
                {
                    Check.Equal(CharacterDetails.Conflicts(CharacterDetails.All[i], CharacterDetails.All[j]), CharacterDetails.Conflicts(CharacterDetails.All[j], CharacterDetails.All[i]), "conflict symmetry " + CharacterDetails.All[i] + "/" + CharacterDetails.All[j]);
                }
            }
            Check.True(CharacterDetails.Conflicts(CharacterDetails.Scarf, CharacterDetails.Bandana), "scarf conflicts with bandana");
            Check.False(CharacterDetails.Conflicts(CharacterDetails.Scarf, CharacterDetails.Satchel), "scarf + satchel allowed");
            Console.WriteLine("  detail catalogue: " + CharacterDetails.All.Length + " ids, customer pool " + CharacterDetails.CustomerPool.Length + ", cop extras " + CharacterDetails.CopExtras.Length);
        }

        [Test]
        private void Details_ParseJoinContains_Canonical()
        {
            Check.Equal(0, CharacterDetails.Parse(null).Length, "Parse(null)");
            Check.Equal(0, CharacterDetails.Parse("").Length, "Parse('')");
            Check.Equal(0, CharacterDetails.Parse("  , ,").Length, "Parse(blank)");
            string[] parsed = CharacterDetails.Parse(" duty_belt , shoulder_mic,,baton ");
            Check.Equal(3, parsed.Length, "Parse trims + skips empties");
            Check.Equal("duty_belt", parsed[0], "parsed[0]");
            Check.Equal("baton", parsed[2], "parsed[2]");
            Check.Equal("a,b", CharacterDetails.Join(new[] { " a ", "b", "", null }), "Join canonical");
            Check.Equal(CharacterDetails.None, CharacterDetails.Join(new string[0]), "Join empty");
            Check.Equal(CharacterDetails.None, CharacterDetails.Join(null), "Join null");
            Check.Equal("", CharacterDetails.None, "None is the empty string");
            Check.True(CharacterDetails.Contains("duty_belt,shoulder_mic,baton", "shoulder_mic"), "Contains middle");
            Check.False(CharacterDetails.Contains("duty_belt,shoulder_mic", "baton"), "Contains absent");
            Check.False(CharacterDetails.Contains("", "baton"), "Contains empty");
            Check.False(CharacterDetails.Contains(null, "baton"), "Contains null");
            Check.Equal("a,b", CharacterDetails.Join(CharacterDetails.Parse("a,b")), "Parse/Join round trip");
        }

        [Test]
        private void Details_Signatures_ApplyToPresets()
        {
            CharacterRecipe[] presets = { CharacterPresets.Player(), CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(), CharacterPresets.CustomerDefault(), CharacterPresets.Cop(), CharacterPresets.Botanist() };
            for (int i = 0; i < presets.Length; i++)
            {
                CharacterRecipe r = presets[i];
                string expected = CharacterDetails.Signature(r.Archetype);
                Check.Equal(expected, r.Details, r.Archetype + " preset Details == Signature");
                Check.Equal(0, r.Validate().Count, r.Archetype + " preset validates with its details: " + string.Join("; ", r.Validate()));
                string[] ids = CharacterDetails.Parse(r.Details);
                for (int k = 0; k < ids.Length; k++)
                {
                    Check.True(CharacterDetails.IsKnown(ids[k]), r.Archetype + " detail known: " + ids[k]);
                    Check.True(CharacterDetails.IsApplicable(r, ids[k]), r.Archetype + " detail applicable: " + ids[k]);
                    for (int j = k + 1; j < ids.Length; j++) Check.False(CharacterDetails.Conflicts(ids[k], ids[j]), r.Archetype + " signature holds a conflicting pair " + ids[k] + "/" + ids[j]);
                }
            }
            Check.Equal(CharacterDetails.None, CharacterPresets.Player().Details, "Player carries no details");
            Check.Equal(CharacterDetails.None, CharacterPresets.CustomerDefault().Details, "CustomerDefault carries no details");
            Check.True(CharacterDetails.Contains(CharacterPresets.Darlene().Details, CharacterDetails.Bandana), "Darlene bandana");
            Check.True(CharacterDetails.Contains(CharacterPresets.Darlene().Details, CharacterDetails.WaistApron), "Darlene waist apron");
            Check.True(CharacterDetails.Contains(CharacterPresets.Randy().Details, CharacterDetails.BowTie), "Randy bow tie");
            Check.True(CharacterDetails.Contains(CharacterPresets.Randy().Details, CharacterDetails.BarTowel), "Randy bar towel");
            Check.True(CharacterDetails.Contains(CharacterPresets.Shopkeeper().Details, CharacterDetails.NameTag), "Shopkeeper name tag");
            Check.True(CharacterDetails.Contains(CharacterPresets.Shopkeeper().Details, CharacterDetails.PocketPens), "Shopkeeper pocket pens");
            Check.True(CharacterDetails.Contains(CharacterPresets.Shopkeeper().Details, CharacterDetails.HipRag), "Shopkeeper hip rag");
            Check.True(CharacterDetails.Contains(CharacterPresets.Botanist().Details, CharacterDetails.GardenGloves), "Botanist garden gloves");
            Check.True(CharacterDetails.Contains(CharacterPresets.Botanist().Details, CharacterDetails.ApronShears), "Botanist apron shears");
            // fixed presets still ignore the seed (details included)
            CharacterArchetype[] fixedArchetypes = { CharacterArchetype.Darlene, CharacterArchetype.Randy, CharacterArchetype.Shopkeeper, CharacterArchetype.Botanist, CharacterArchetype.Player };
            for (int i = 0; i < fixedArchetypes.Length; i++)
            {
                Check.Equal(CharacterDetails.Signature(fixedArchetypes[i]), CharacterRecipeGenerator.ForArchetype(fixedArchetypes[i], 77).Details, fixedArchetypes[i] + " details ignore the seed");
            }
        }

        [Test]
        private void Details_Cop_SeededExtra_Deterministic_AllReachable()
        {
            HashSet<string> extras = new HashSet<string>();
            for (int seed = 0; seed < 200; seed++)
            {
                string a = CharacterDetails.ForCop(seed);
                string b = CharacterDetails.ForCop(seed);
                Check.Equal(a, b, "ForCop(" + seed + ") deterministic");
                CharacterRecipe cop = CharacterRecipeGenerator.Cop(seed);
                Check.Equal(a, cop.Details, "Cop(" + seed + ").Details == ForCop");
                Check.True(a.StartsWith("duty_belt,shoulder_mic,", StringComparison.Ordinal), "cop details start with duty_belt,shoulder_mic: " + a);
                string[] ids = CharacterDetails.Parse(a);
                Check.Equal(3, ids.Length, "cop carries 3 details");
                Check.True(Array.IndexOf(CharacterDetails.CopExtras, ids[2]) >= 0, "cop extra from CopExtras: " + ids[2]);
                extras.Add(ids[2]);
                for (int k = 0; k < ids.Length; k++)
                {
                    Check.True(CharacterDetails.IsApplicable(cop, ids[k]), "cop detail applicable: " + ids[k]);
                    for (int j = k + 1; j < ids.Length; j++) Check.False(CharacterDetails.Conflicts(ids[k], ids[j]), "cop details conflict: " + ids[k] + "/" + ids[j]);
                }
                Check.Equal(0, cop.Validate().Count, "Cop(" + seed + ") validates");
            }
            Check.Equal(CharacterDetails.CopExtras.Length, extras.Count, "all 4 cop extras reachable in seeds 0..199");
            Check.True(CharacterDetails.ForCop(int.MinValue) == CharacterDetails.ForCop(int.MinValue), "negative cop seed deterministic");
        }

        [Test]
        private void Details_Customer_SeededSelection_DeterministicAndValid()
        {
            HashSet<string> sets = new HashSet<string>();
            HashSet<string> seen = new HashSet<string>();
            int minCount = int.MaxValue, maxCount = 0;
            for (int seed = 0; seed < 900; seed++)
            {
                CharacterRecipe c1 = CharacterRecipeGenerator.Customer(seed);
                CharacterRecipe c2 = CharacterRecipeGenerator.Customer(seed);
                Check.Equal(c1.Details, c2.Details, "Customer(" + seed + ") details deterministic");
                Check.Equal(CharacterDetails.ForCustomer(seed, c1), c1.Details, "details == ForCustomer(seed, recipe)");
                string[] ids = CharacterDetails.Parse(c1.Details);
                Check.True(ids.Length >= CharacterDetails.CustomerMinDetails && ids.Length <= CharacterDetails.CustomerMaxDetails, "Customer(" + seed + ") detail count " + ids.Length + " outside 1..3");
                if (ids.Length < minCount) minCount = ids.Length;
                if (ids.Length > maxCount) maxCount = ids.Length;
                for (int k = 0; k < ids.Length; k++)
                {
                    Check.True(CharacterDetails.IsKnown(ids[k]), "customer detail known: " + ids[k]);
                    Check.True(CharacterDetails.IsApplicable(c1, ids[k]), "customer detail applicable to seed " + seed + ": " + ids[k]);
                    Check.True(Array.IndexOf(CharacterDetails.CustomerPool, ids[k]) >= 0, "customer detail from pool: " + ids[k]);
                    for (int j = k + 1; j < ids.Length; j++) Check.False(CharacterDetails.Conflicts(ids[k], ids[j]), "Customer(" + seed + ") conflicting details " + ids[k] + "/" + ids[j]);
                }
                Check.Equal(0, c1.Validate().Count, "Customer(" + seed + ") validates with details");
                sets.Add(c1.Details);
                for (int k = 0; k < ids.Length; k++) seen.Add(ids[k]);
            }
            Check.Equal(1, minCount, "1-detail customers exist");
            Check.Equal(3, maxCount, "3-detail customers exist");
            Check.True(sets.Count >= 60, "distinct customer detail sets too low: " + sets.Count);
            Check.Equal(CharacterDetails.CustomerPool.Length, seen.Count, "every customer pool detail is reachable in seeds 0..899");
            // only the pool ids ever appear
            for (int seed = 0; seed < 300; seed++)
            {
                string[] ids = CharacterDetails.Parse(CharacterRecipeGenerator.Customer(seed).Details);
                for (int k = 0; k < ids.Length; k++)
                {
                    Check.True(Array.IndexOf(CharacterDetails.CustomerPool, ids[k]) >= 0, "customer picked a non-pool detail: " + ids[k]);
                    Check.True(Array.IndexOf(CharacterDetails.CopExtras, ids[k]) < 0, "customer picked a cop-only detail: " + ids[k]);
                }
            }
            // negative seeds deterministic + valid
            Check.Equal(CharacterRecipeGenerator.Customer(-12345).Details, CharacterRecipeGenerator.Customer(-12345).Details, "negative customer seed details deterministic");
            Check.True(CharacterDetails.Parse(CharacterRecipeGenerator.Customer(int.MinValue).Details).Length >= 1, "int.MinValue customer still gets details");
            string line = "  customer details (900 seeds): sets=" + sets.Count + " pool used " + seen.Count + "/" + CharacterDetails.CustomerPool.Length + " per-customer " + minCount + ".." + maxCount;
            for (int seed = 0; seed < 6; seed++) line += " | s" + seed + "=" + CharacterRecipeGenerator.Customer(seed).Details;
            Console.WriteLine(line);
        }

        [Test]
        private void Details_Recipe_CloneSameAsValidate_IncludeDetails()
        {
            CharacterRecipe a = CharacterPresets.Shopkeeper();
            CharacterRecipe b = a.Clone();
            Check.True(a.SameAs(b), "clone with details is equal");
            Check.Equal(a.Details, b.Details, "clone copies Details");
            b.Details = CharacterDetails.None;
            Check.False(a.SameAs(b), "Details difference breaks SameAs");
            b = a.Clone();
            b.Details = a.Details + ",pocket_pen";
            Check.False(a.SameAs(b), "added detail breaks SameAs");
            Check.Equal(0, b.Validate().Count, "known added detail validates (pocket_pen fits shirt)");

            CharacterRecipe bad = BaseRecipe();
            bad.Details = "duty_belt,not_a_detail";
            List<string> errors = bad.Validate();
            Check.Equal(1, errors.Count, "one error for an unknown detail: " + string.Join("; ", errors));
            Check.True(errors[0].Contains("not_a_detail") && errors[0].Contains("detail"), "error names the unknown detail: " + errors[0]);

            CharacterRecipe d = BaseRecipe();
            d.Details = "bogus";
            Check.Equal(1, d.Validate().Count, "unknown detail id fails Validate");
            // the kit ignores unknown / inapplicable details without throwing
            MeshData bogus = CharacterMeshBuilder.BuildCombined(d);
            MeshData bare = CharacterMeshBuilder.BuildCombined(BaseRecipe());
            Check.Equal(bare.TriangleCount, bogus.TriangleCount, "unknown detail adds no geometry");
            Check.Equal(bare.VertexCount, bogus.VertexCount, "unknown detail adds no vertices");
        }

        // ---------------------------------------------------------------------------------------------
        //  Mesh: every detail alone, head/body attachment, tri budgets, bounds
        // ---------------------------------------------------------------------------------------------

        [Test]
        private void Details_EveryDetail_Alone_BuildsWellFormedMesh_WithinDetailBudget()
        {
            string line = "  detail tris:";
            string[] builds = { CharacterPartIds.BuildSlim, CharacterPartIds.BuildAverage, CharacterPartIds.BuildBurly };
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                string id = CharacterDetails.All[i];
                CharacterRecipe rep = RecipeFor(id);
                Check.True(CharacterDetails.IsApplicable(rep, id), "representative recipe for " + id + " must be applicable");
                int avgDelta = 0;
                for (int b = 0; b < builds.Length; b++)
                {
                    CharacterRecipe r = RecipeFor(id, builds[b]);
                    MeshData body = CharacterMeshBuilder.BuildBody(r);
                    MeshData head = CharacterMeshBuilder.BuildHead(r);
                    MeshData combined = CharacterMeshBuilder.BuildCombined(r);
                    string label = id + "/" + builds[b];
                    ValidateMesh(body, label + ".body", false);
                    ValidateMesh(head, label + ".head", false);
                    ValidateMesh(combined, label + ".combined", true);
                    Check.Equal(combined.TriangleCount, body.TriangleCount + head.TriangleCount, label + ": combined = body + head");
                    Check.Equal(combined.VertexCount, body.VertexCount + head.VertexCount, label + ": combined vertex count");
                    int delta = combined.TriangleCount - CharacterMeshBuilder.BuildCombined(Bare(r)).TriangleCount;
                    Check.True(delta >= 12, label + ": detail adds too few triangles: " + delta);
                    Check.True(delta <= CharacterDetails.MaxDetailTriangles, label + ": detail adds more than MaxDetailTriangles (" + delta + " > " + CharacterDetails.MaxDetailTriangles + ")");
                    Check.Equal(0, delta % 4, label + ": detail primitives emit triangles in multiples of 4 (box 12, ring 16, lathe 40/48): " + delta);
                    if (builds[b] == CharacterPartIds.BuildAverage)
                    {
                        avgDelta = delta;
                        float minX, maxX, minY, maxY, minZ, maxZ;
                        Bounds(combined, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
                        Check.InRange(minY, -0.01f, 0.01f, label + ": detail must not go below the ground");
                        Check.InRange(maxY, r.Height - 0.06f, r.Height + 0.25f, label + ": top of head/hat/detail vs height");
                        Check.True(maxX - minX < 1.2f, label + ": detail makes the character too wide (" + (maxX - minX) + ")");
                        Check.True(minZ < 0.0f && maxZ > 0.05f, label + ": depth sanity");
                    }
                }
                line += " " + id + "=" + avgDelta;
            }
            Console.WriteLine(line);
        }

        [Test]
        private void Details_AttachToTheRightMesh_HeadVsBody()
        {
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                string id = CharacterDetails.All[i];
                CharacterRecipe r = RecipeFor(id);
                CharacterRecipe bare = Bare(r);
                MeshData bodyFull = CharacterMeshBuilder.BuildBody(r);
                MeshData bodyBare = CharacterMeshBuilder.BuildBody(bare);
                MeshData headFull = CharacterMeshBuilder.BuildHead(r);
                MeshData headBare = CharacterMeshBuilder.BuildHead(bare);
                bool headDetail = IsHeadDetail(id);
                string label = "detail " + id;
                if (headDetail)
                {
                    Check.Equal(bodyBare.TriangleCount, bodyFull.TriangleCount, label + " must not add body triangles");
                    Check.Equal(bodyBare.VertexCount, bodyFull.VertexCount, label + " must not add body vertices");
                    Check.True(headFull.TriangleCount > headBare.TriangleCount, label + " must add head-mesh triangles (scales with Big Head)");
                }
                else
                {
                    Check.Equal(headBare.TriangleCount, headFull.TriangleCount, label + " must not add head triangles");
                    Check.Equal(headBare.VertexCount, headFull.VertexCount, label + " must not add head vertices");
                    Check.True(bodyFull.TriangleCount > bodyBare.TriangleCount, label + " must add body-mesh triangles");
                }
            }
            // the box-model default: earrings + beanie live in the Head child mesh -> follow Big Head scaling
            CharacterRecipe r2 = RecipeFor(CharacterDetails.Beanie);
            r2.Details = CharacterDetails.Earrings + "," + CharacterDetails.Beanie;
            Check.Equal(CharacterMeshBuilder.BuildBody(Bare(r2)).TriangleCount, CharacterMeshBuilder.BuildBody(r2).TriangleCount, "beanie + earrings add nothing to the body");
            Check.True(CharacterMeshBuilder.BuildHead(r2).TriangleCount > CharacterMeshBuilder.BuildHead(Bare(r2)).TriangleCount, "beanie + earrings add head triangles");
        }

        [Test]
        private void Details_AllAtOnce_SlimAverageBurly_UnderHardCap()
        {
            string[] builds = { CharacterPartIds.BuildSlim, CharacterPartIds.BuildAverage, CharacterPartIds.BuildBurly };
            string line = "  all-details stress:";
            for (int b = 0; b < builds.Length; b++)
            {
                CharacterRecipe r = BaseRecipe(builds[b]);
                r.Apron = CharacterPartIds.ApronCanvas;
                List<string> applicable = new List<string>();
                for (int i = 0; i < CharacterDetails.All.Length; i++)
                {
                    if (CharacterDetails.IsApplicable(r, CharacterDetails.All[i])) applicable.Add(CharacterDetails.All[i]);
                }
                r.Details = CharacterDetails.Join(applicable);
                MeshData combined = CharacterMeshBuilder.BuildCombined(r);
                ValidateMesh(combined, "all-details/" + builds[b], true);
                float minX, maxX, minY, maxY, minZ, maxZ;
                Bounds(combined, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
                Check.InRange(minY, -0.01f, 0.01f, "all-details/" + builds[b] + ": feet on ground");
                Check.True(maxX - minX < 1.2f, "all-details/" + builds[b] + ": width " + (maxX - minX));
                Check.True(combined.TriangleCount < CharacterMeshBuilder.HardTriangleCap, "all-details/" + builds[b] + ": over the hard cap: " + combined.TriangleCount);
                // every detail adds at most MaxDetailTriangles
                int bareTris = CharacterMeshBuilder.BuildCombined(Bare(r)).TriangleCount;
                Check.True(combined.TriangleCount - bareTris <= applicable.Count * CharacterDetails.MaxDetailTriangles, "all-details/" + builds[b] + ": delta above per-detail ceiling");
                line += " " + builds[b] + "=" + applicable.Count + " details " + bareTris + "->" + combined.TriangleCount;
            }
            // fullest realistic customer: denim jacket + hood + paper bag + earrings (no hat, short hair)
            CharacterRecipe c = BaseRecipe(CharacterPartIds.BuildBurly);
            c.Top = CharacterPartIds.TopDenimJacket;
            c.Details = "hood,paper_bag,earrings,pocket_pen,wrist_watch,tool_pouch";
            MeshData cm = CharacterMeshBuilder.BuildCombined(c);
            ValidateMesh(cm, "full customer", true);
            Check.True(cm.TriangleCount <= 6000, "fullest customer stays inside the high-poly ~6,000 procedural band: " + cm.TriangleCount);
            line += " | full customer=" + cm.TriangleCount;
            Console.WriteLine(line);
        }

        [Test]
        private void Details_InapplicableOrUnknown_AreSkipped_NoMeshChange()
        {
            // Darlene: plaid flannel top, crate pose — hood (denim only), suspenders (shirt only), paper_bag (no
            // free hands), name_tag (no canvas apron) are all skipped; the mesh stays byte-identical to bare.
            CharacterRecipe d = CharacterPresets.Darlene();
            CharacterRecipe bare = Bare(d);
            d.Details = "hood,suspenders,paper_bag,name_tag,tote_bag,garden_gloves";
            MeshData full = CharacterMeshBuilder.BuildCombined(d);
            MeshData bareMesh = CharacterMeshBuilder.BuildCombined(bare);
            Check.Equal(bareMesh.TriangleCount, full.TriangleCount, "inapplicable details on Darlene add no triangles");
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                string id = CharacterDetails.All[i];
                if (id == CharacterDetails.Hood || id == CharacterDetails.Suspenders || id == CharacterDetails.PaperBag || id == CharacterDetails.ToteBag
                    || id == CharacterDetails.GardenGloves || id == CharacterDetails.NameTag || id == CharacterDetails.PocketPens || id == CharacterDetails.ApronShears
                    || id == CharacterDetails.HipRag || id == CharacterDetails.BarTowel)
                {
                    Check.False(CharacterDetails.IsApplicable(d, id), "Darlene must not accept " + id);
                }
            }
            Check.True(CharacterDetails.IsApplicable(d, CharacterDetails.Bandana), "Darlene accepts bandana");
            Check.True(CharacterDetails.IsApplicable(d, CharacterDetails.WaistApron), "Darlene accepts the waist apron (under the carried crate)");
            // beanie needs a bare head + short-ish hair
            CharacterRecipe hat = BaseRecipe(); hat.Hat = CharacterPartIds.HatTruckerCap;
            Check.False(CharacterDetails.IsApplicable(hat, CharacterDetails.Beanie), "beanie not under a hat");
            CharacterRecipe bun = BaseRecipe(); bun.Hair = CharacterPartIds.HairBun;
            Check.False(CharacterDetails.IsApplicable(bun, CharacterDetails.Beanie), "beanie not over a bun");
            CharacterRecipe curly = BaseRecipe(); curly.Hair = CharacterPartIds.HairCurly;
            Check.False(CharacterDetails.IsApplicable(curly, CharacterDetails.Beanie), "beanie not over curly hair");
            Check.True(CharacterDetails.IsApplicable(BaseRecipe(), CharacterDetails.Beanie), "beanie on short hair, no hat");
            // name tag etc. need the canvas apron
            Check.False(CharacterDetails.IsApplicable(BaseRecipe(), CharacterDetails.NameTag), "name tag needs apron");
            CharacterRecipe apron = BaseRecipe(); apron.Apron = CharacterPartIds.ApronCanvas;
            Check.True(CharacterDetails.IsApplicable(apron, CharacterDetails.NameTag), "name tag on canvas apron");
            // waist apron never over a canvas apron
            Check.False(CharacterDetails.IsApplicable(apron, CharacterDetails.WaistApron), "no waist apron over canvas apron");
            // hood only on the denim jacket
            CharacterRecipe jacket = BaseRecipe(); jacket.Top = CharacterPartIds.TopDenimJacket;
            Check.True(CharacterDetails.IsApplicable(jacket, CharacterDetails.Hood), "hood on denim jacket");
            Check.False(CharacterDetails.IsApplicable(BaseRecipe(), CharacterDetails.Hood), "no hood on a shirt");
        }

        // ---------------------------------------------------------------------------------------------
        //  Unity layer under stubs: fill light on NPCs only, no extra colliders from details
        // ---------------------------------------------------------------------------------------------

        private static void ResetHarness()
        {
            Resources.Clear();
            CharacterModelLibrary.ResetCache();
            CharacterMaterials.ClearCache();
            NameplateAttacher.Calls.Clear();
            Debug.Logs.Clear();
            Debug.Warnings.Clear();
        }

        // ---------------------------------------------------------------------------------------------
        //  Imported-model overlay (CharacterDetailOverlay): the detail pass on the FBX model path
        // ---------------------------------------------------------------------------------------------

        private static readonly string[] ModelKeys = { "Player", "Darlene", "Randy", "Shopkeeper", "Cop", "CustomerA", "CustomerB", "Botanist" };

        private static DetailOverlayMeshes BuildOverlay(CharacterRecipe recipe)
        {
            string key = CharacterModelLibrary.ModelKeyFor(recipe);
            float natural = CharacterModelLibrary.DefaultHeight(key);
            float k = natural > 0f ? natural / CharacterDetailOverlay.ModelReferenceHeight : 1f;
            return CharacterDetailOverlay.Build(recipe, key, k, true);
        }

        private static void CheckOverlayBounds(DetailOverlayMeshes ov, CharacterRecipe recipe, string label)
        {
            string key = CharacterModelLibrary.ModelKeyFor(recipe);
            float natural = CharacterModelLibrary.DefaultHeight(key);
            float toFinal = natural > 0f ? recipe.Height / natural : 1f; // the "Model" wrapper's uniform scale
            float h = recipe.Height;
            for (int part = 0; part < 2; part++)
            {
                MeshData m = part == 0 ? ov.Body : ov.Head;
                if (m.TriangleCount == 0) continue;
                float minX, maxX, minY, maxY, minZ, maxZ;
                Bounds(m, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
                string l = label + (part == 0 ? ".body" : ".head");
                if (part == 0)
                {
                    // body overlay: model-local metres; after the wrapper scale it sits inside the figure envelope
                    Check.InRange(minY * toFinal, 0.2f * h, 0.8f * h, l + ": overlay bottom vs recipe height (bag / torch / waist items)");
                    Check.InRange(maxY * toFinal, 0.45f * h, 1.05f * h, l + ": overlay top vs recipe height (waist .. collar .. beanie)");
                    Check.InRange(minX * toFinal, -0.45f * h, 0.25f * h, l + ": overlay left extent");
                    Check.InRange(maxX * toFinal, -0.25f * h, 0.45f * h, l + ": overlay right extent");
                    Check.True(maxX > minX, l + ": overlay has width");
                    Check.InRange(minZ * toFinal, -0.3f * h, 0.3f * h, l + ": overlay back extent");
                    Check.InRange(maxZ * toFinal, -0.1f * h, 0.4f * h, l + ": overlay front extent");
                }
                else
                {
                    // head overlay: Head-local metres, above the neck pivot (0); beanie top ~0.36 authored, earrings ~0.08..0.13
                    Check.InRange(minY, 0.02f * natural, 0.35f * natural, l + ": head overlay bottom above the neck pivot (studs / hairline)");
                    Check.InRange(maxY, 0.05f * natural, 0.50f * natural, l + ": head overlay top above the neck pivot (earrings .. beanie knot)");
                    Check.InRange(minX, -0.20f * natural, 0.0f, l + ": head overlay left extent");
                    Check.InRange(maxX, 0.0f, 0.20f * natural, l + ": head overlay right extent");
                    Check.True(maxX - minX > 0.05f * natural, l + ": head detail sits on both sides of the head (or spans the crown)");
                }
            }
        }

        [Test]
        private void Overlay_PresetsCopsAndCustomers_BuildValidMeshes_WithinBudget()
        {
            CharacterRecipe[] presets =
            {
                CharacterPresets.Darlene(), CharacterPresets.Randy(), CharacterPresets.Shopkeeper(),
                CharacterPresets.Botanist(), CharacterPresets.Player(), CharacterPresets.CustomerDefault()
            };
            string line = "  overlay tris:";
            for (int i = 0; i < presets.Length; i++)
            {
                CharacterRecipe r = presets[i];
                string key = CharacterModelLibrary.ModelKeyFor(r);
                float natural = CharacterModelLibrary.DefaultHeight(key);
                DetailOverlayMeshes ov = BuildOverlay(r);
                DetailOverlayMeshes again = BuildOverlay(r);
                Check.Equal(ov.TriangleCount, again.TriangleCount, r.Archetype + ": overlay deterministic");
                bool expect = !string.IsNullOrEmpty(r.Details);
                Check.Equal(expect, ov.HasAny, r.Archetype + ": overlay built iff Details non-empty");
                if (!expect) continue;
                if (ov.Body.TriangleCount > 0) ValidateMesh(ov.Body, "overlay " + r.Archetype + ".body", true);
                if (ov.Head.TriangleCount > 0) ValidateMesh(ov.Head, "overlay " + r.Archetype + ".head", true);
                Check.True(ov.TriangleCount <= 2 * CharacterDetails.MaxDetailTriangles, r.Archetype + ": overlay tri budget (2 details x MaxDetailTriangles = 192): " + ov.TriangleCount);
                CheckOverlayBounds(ov, r, r.Archetype.ToString());
                // unindexed per-submesh buffers: quads share 4 vertices for 2 triangles, tris use 3 -> 2..3 vertices per triangle
                if (ov.Body.TriangleCount > 0) Check.True(ov.Body.VertexCount >= ov.Body.TriangleCount * 2 && ov.Body.VertexCount <= ov.Body.TriangleCount * 3, r.Archetype + ": body overlay vertex count in [2,3] x tris");
                line += " " + r.Archetype + "=" + ov.TriangleCount + ((ov.Head.TriangleCount > 0) ? "(+" + ov.Head.TriangleCount + " head)" : "");
            }
            int copMin = int.MaxValue, copMax = 0, seedMin = int.MaxValue, seedMax = 0, built = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                CharacterRecipe cop = CharacterRecipeGenerator.Cop(seed);
                DetailOverlayMeshes ov = BuildOverlay(cop);
                Check.True(ov.HasAny, "Cop(" + seed + "): overlay expected");
                if (ov.Body.TriangleCount > 0) ValidateMesh(ov.Body, "overlay Cop(" + seed + ")", true);
                if (ov.Head.TriangleCount > 0) ValidateMesh(ov.Head, "overlay Cop(" + seed + ")", true);
                Check.Equal(0, ov.Head.TriangleCount, "Cop(" + seed + "): no head details (beanie over the cap skipped)");
                Check.True(ov.TriangleCount > 0 && ov.TriangleCount <= 3 * CharacterDetails.MaxDetailTriangles, "Cop(" + seed + "): overlay tri budget (3 x 96 = 288): " + ov.TriangleCount);
                CheckOverlayBounds(ov, cop, "Cop(" + seed + ")");
                if (ov.TriangleCount < copMin) copMin = ov.TriangleCount;
                if (ov.TriangleCount > copMax) copMax = ov.TriangleCount;
            }
            for (int seed = 0; seed < 150; seed++)
            {
                CharacterRecipe c = CharacterRecipeGenerator.Customer(seed);
                DetailOverlayMeshes ov = BuildOverlay(c);
                Check.True(ov.HasAny, "Customer(" + seed + "): overlay expected (" + c.Details + ")");
                if (ov.Body.TriangleCount > 0) ValidateMesh(ov.Body, "overlay Customer(" + seed + ").body", true);
                if (ov.Head.TriangleCount > 0) ValidateMesh(ov.Head, "overlay Customer(" + seed + ").head", true);
                Check.True(ov.TriangleCount <= 3 * CharacterDetails.MaxDetailTriangles, "Customer(" + seed + "): overlay tri budget (3 x 96 = 288): " + ov.TriangleCount + " [" + c.Details + "]");
                CheckOverlayBounds(ov, c, "Customer(" + seed + ")");
                if (ov.TriangleCount < seedMin) seedMin = ov.TriangleCount;
                if (ov.TriangleCount > seedMax) seedMax = ov.TriangleCount;
                built++;
            }
            // every model key with a baked-belt frame stays in range
            line += " | Cop(0-299)=" + copMin + ".." + copMax + " | Customer(0-149)=" + seedMin + ".." + seedMax + " (" + built + " built)";
            Console.WriteLine(line);
        }

        [Test]
        private void Overlay_EmptyUnknownOrBakedDetails_ProduceNoMesh()
        {
            CharacterRecipe darlene = CharacterPresets.Darlene();
            CharacterRecipe bare = darlene.Clone(); bare.Details = CharacterDetails.None;
            Check.False(CharacterDetailOverlay.HasOverlay(bare, "Darlene"), "empty Details -> no overlay");
            Check.False(BuildOverlay(bare).HasAny, "empty Details -> no overlay mesh");
            Check.False(BuildOverlay(null).HasAny, "null recipe -> empty overlay");

            CharacterRecipe unknown = darlene.Clone(); unknown.Details = "not_a_detail,toolbelt,,";
            Check.False(CharacterDetailOverlay.HasOverlay(unknown, "Darlene"), "unknown-only Details -> no overlay");
            Check.False(BuildOverlay(unknown).HasAny, "unknown-only Details -> no overlay mesh");

            CharacterRecipe inapplicable = BaseRecipe(); inapplicable.Details = "hood,name_tag,waist_apron"; // shirt, no apron -> hood/name_tag out; waist_apron is applicable!
            Check.True(CharacterDetailOverlay.HasOverlay(inapplicable, "CustomerA"), "waist_apron is applicable on a plain recipe");
            inapplicable.Details = "hood,name_tag";
            Check.False(BuildOverlay(inapplicable).HasAny, "inapplicable details -> no overlay mesh");

            // overlay guards: pieces the FBX already models / cannot carry
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(darlene, "Darlene", CharacterDetails.PaperBag), "Darlene crate pose: no paper bag overlay");
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(darlene, "Darlene", CharacterDetails.GardenGloves), "Darlene crate pose: no glove overlay");
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(darlene, "Darlene", CharacterDetails.WristWatch), "Darlene crate pose: no watch overlay");
            CharacterRecipe randy = CharacterPresets.Randy().Clone(); randy.Details = CharacterDetails.WristWatch;
            Check.False(BuildOverlay(randy).HasAny, "Randy crossed arms: watch overlay skipped");
            CharacterRecipe rosa = CharacterPresets.Botanist().Clone();
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(rosa, "Botanist", CharacterDetails.GardenGloves), "Botanist gloves are baked in the FBX");
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(rosa, "Botanist", CharacterDetails.Bandana), "Botanist bandana is baked in the FBX");
            Check.True(CharacterDetailOverlay.IsApplicableOnModel(rosa, "Botanist", CharacterDetails.ApronShears), "Botanist keeps the apron shears overlay");
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(CharacterRecipeGenerator.Cop(0), "Cop", CharacterDetails.BeltPouches), "Cop back pouches are baked in the FBX");
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(CharacterPresets.Shopkeeper(), "Shopkeeper", CharacterDetails.ToolPouch), "Shopkeeper tool pouches are baked in the FBX");
            // beanie: skipped on baked caps/hats (Darlene, Cop, CustomerA, Botanist), allowed on CustomerB / Shopkeeper / Player / Randy
            CharacterRecipe beanie = BaseRecipe(); beanie.Hat = CharacterPartIds.HatNone; beanie.Hair = CharacterPartIds.HairShort; beanie.Details = CharacterDetails.Beanie;
            string[] baked = { "Darlene", "Cop", "CustomerA", "Botanist" };
            for (int i = 0; i < baked.Length; i++) Check.False(CharacterDetailOverlay.IsApplicableOnModel(beanie, baked[i], CharacterDetails.Beanie), "no beanie overlay over the baked headgear of " + baked[i]);
            string[] free = { "CustomerB", "Shopkeeper", "Player", "Randy" };
            for (int i = 0; i < free.Length; i++) Check.True(CharacterDetailOverlay.IsApplicableOnModel(beanie, free[i], CharacterDetails.Beanie), "beanie overlay allowed on " + free[i]);
            // a recipe with a hat or bun never gets a beanie even on CustomerB
            CharacterRecipe hatRecipe = BaseRecipe(); hatRecipe.Hat = CharacterPartIds.HatTruckerCap; hatRecipe.Details = CharacterDetails.Beanie;
            Check.False(CharacterDetailOverlay.IsApplicableOnModel(hatRecipe, "CustomerB", CharacterDetails.Beanie), "recipe hat blocks beanie before the model guard");
            // unknown ids are filtered before anything is emitted
            CharacterRecipe mixed = CharacterPresets.Darlene().Clone(); mixed.Details = "bogus,duty_belt"; // duty_belt is applicable (always) -> only it is emitted
            DetailOverlayMeshes ov = BuildOverlay(mixed);
            Check.True(ov.HasAny, "known id next to an unknown one still builds");
            Check.Equal(96, ov.TriangleCount, "unknown id contributes nothing (duty_belt on a belt-less key = 96 tris)");
        }

        [Test]
        private void Overlay_HeadDetails_GoToHeadMesh_BodyDetailsToBodyMesh()
        {
            // CustomerB (odd seed): beanie -> head mesh, lanyard -> body mesh
            CharacterRecipe cb = CharacterRecipeGenerator.Customer(3);
            cb.Hat = CharacterPartIds.HatNone; cb.Hair = CharacterPartIds.HairShort;
            cb.Details = CharacterDetails.Beanie + "," + CharacterDetails.Lanyard;
            DetailOverlayMeshes ov = BuildOverlay(cb);
            Check.Equal(1, (cb.Seed & 1), "seed 3 -> CustomerB");
            Check.Equal(96, ov.Body.TriangleCount, "lanyard -> body overlay (96 tris)");
            Check.Equal(92, ov.Head.TriangleCount, "beanie -> head overlay (92 tris)");
            // head mesh is Head-local: around the neck pivot, not at ground level
            float minX, maxX, minY, maxY, minZ, maxZ;
            Bounds(ov.Head, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
            float k = CharacterModelLibrary.DefaultHeight("CustomerB") / CharacterDetailOverlay.ModelReferenceHeight;
            Check.InRange(minY, 0.15f * k, 0.30f * k, "head overlay starts at the hairline above the neck pivot");
            Check.InRange(maxY, 0.30f * k, 0.45f * k, "head overlay top (beanie knot) above the neck pivot");
            Check.True(maxX > 0.08f * k && minX < -0.08f * k, "beanie wraps the head in x");

            // without a Head child the same pieces fold into the body mesh at the authored neck pivot (1.50)
            DetailOverlayMeshes folded = CharacterDetailOverlay.Build(cb, "CustomerB", k, false);
            Check.Equal(0, folded.Head.TriangleCount, "folded: no separate head mesh");
            Check.Equal(188, folded.Body.TriangleCount, "folded: body carries lanyard + beanie");
            Bounds(folded.Body, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
            Check.InRange(maxY, (1.50f + 0.30f) * k, (1.50f + 0.45f) * k, "folded beanie sits above the authored neck pivot 1.50");

            // CustomerA (even seed): wrist watch -> body, earrings -> head
            CharacterRecipe ca = CharacterRecipeGenerator.Customer(2);
            ca.Details = CharacterDetails.WristWatch + "," + CharacterDetails.Earrings;
            DetailOverlayMeshes ovA = BuildOverlay(ca);
            Check.Equal(56, ovA.Body.TriangleCount, "wrist watch -> body overlay (56 tris)");
            Check.Equal(96, ovA.Head.TriangleCount, "earrings -> head overlay (96 tris)");
            Bounds(ovA.Head, out minX, out maxX, out minY, out maxY, out minZ, out maxZ);
            Check.InRange(minY, 0.05f * k, 0.14f * k, "earring drops hang just above the neck pivot");
        }

        [Test]
        private void Overlay_ProceduralAndModelPaths_ShareTheDetailCatalogueAndBuilders()
        {
            // Same primitive count on both paths for every one of the 28 detail IDs: the procedural kit
            // (CharacterKit.AppendDetails -> CharacterDetailKit.Emit with the kit frame) and the model overlay
            // (CharacterDetailOverlay.Build -> CharacterDetailKit.Emit with the FBX frame) run the same builders.
            string line = "  path parity (procedural == overlay tris on CustomerB):";
            for (int i = 0; i < CharacterDetails.All.Length; i++)
            {
                string id = CharacterDetails.All[i];
                CharacterRecipe r = RecipeFor(id);
                Check.Equal(0, r.Validate().Count, "representative recipe for " + id + " valid");
                int procedural = CharacterMeshBuilder.BuildCombined(r).TriangleCount - CharacterMeshBuilder.BuildCombined(Bare(r)).TriangleCount;
                DetailOverlayMeshes ov = CharacterDetailOverlay.Build(r, "CustomerB", CharacterModelLibrary.DefaultHeight("CustomerB") / CharacterDetailOverlay.ModelReferenceHeight, true);
                Check.Equal(procedural, ov.TriangleCount, id + ": procedural detail tris == overlay tris (same catalogue + builders)");
                Check.True(ov.HasAny, id + ": overlay builds on CustomerB");
                bool headDetail = id == CharacterDetails.Beanie || id == CharacterDetails.Earrings;
                Check.Equal(headDetail ? 0 : procedural, ov.Body.TriangleCount, id + ": body/head split on the overlay");
                Check.Equal(headDetail ? procedural : 0, ov.Head.TriangleCount, id + ": body/head split on the overlay (head)");
                bool headOnKit = false;
                List<PartPiece> kitPieces = CharacterKit.Build(r);
                List<PartPiece> barePieces = CharacterKit.Build(Bare(r));
                for (int p = barePieces.Count; p < kitPieces.Count; p++) if (kitPieces[p].Group == MeshGroup.Head) headOnKit = true;
                if (procedural > 0) Check.Equal(headDetail, headOnKit, id + ": procedural kit puts the piece in the Head mesh iff it is a head detail");
                line += " " + id + "=" + procedural;
            }
            Console.WriteLine(line);

            // Both paths read the same CharacterDetails catalogue (source guards on the shared files)
            string kitDir = SourceDir("Assets/_Project/Scripts/Gameplay/Characters");
            if (kitDir != null)
            {
                string kit = File.ReadAllText(Path.Combine(kitDir, "CharacterKit.cs"));
                string overlay = File.ReadAllText(Path.Combine(kitDir, "CharacterDetailOverlay.cs"));
                Check.True(kit.Contains("CharacterDetailKit.Emit(id, frame, recipe, writer)"), "kit AppendDetails calls the shared builders");
                Check.True(overlay.Contains("CharacterDetailKit.Emit(id, headFrame, recipe, headWriter)") && overlay.Contains("CharacterDetailKit.Emit(id, bodyFrame, recipe, bodyWriter)"), "overlay calls the same shared builders");
                Check.True(overlay.Contains("CharacterDetails.Parse(recipe.Details)") && overlay.Contains("CharacterDetails.IsKnown(id)") && overlay.Contains("CharacterDetails.IsApplicable(recipe, id)"), "overlay reads the same detail catalogue");
            }
        }

        private static string SourceDir(string relative)
        {
            string[] starts = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < starts.Length; s++)
            {
                if (string.IsNullOrEmpty(starts[s])) continue;
                DirectoryInfo dir;
                try { dir = new DirectoryInfo(starts[s]); } catch (Exception) { continue; }
                for (int depth = 0; depth < 12 && dir != null; depth++)
                {
                    string candidate = Path.Combine(dir.FullName, relative.Replace('/', Path.DirectorySeparatorChar));
                    if (Directory.Exists(candidate)) return candidate;
                    dir = dir.Parent;
                }
            }
            return null;
        }

        // ---- model-path integration (fake imported prefabs through CharacterAssembler/ProceduralCharacter) ----

        private static GameObject MakeFakeModel(string key, bool limbs)
        {
            GameObject root = new GameObject(key);
            MeshRenderer body = root.AddComponent<MeshRenderer>();
            body.sharedMaterials = new[] { FakeMat("M_" + key + "_skin"), FakeMat("M_" + key + "_top") };
            GameObject head = new GameObject("Head");
            head.transform.SetParent(root.transform, false);
            float k = CharacterModelLibrary.DefaultHeight(key) / CharacterDetailOverlay.ModelReferenceHeight;
            head.transform.localPosition = new Vector3(0f, CharacterDetailOverlay.ModelNeckPivot * k, 0f);
            MeshRenderer headRenderer = head.AddComponent<MeshRenderer>();
            headRenderer.sharedMaterials = new[] { FakeMat("M_" + key + "_skin"), FakeMat("M_" + key + "_hair") };
            if (limbs)
            {
                AddFakeLimb(root, "LegL", new Vector3(-0.08f * k, 0.95f * k, 0f), "M_" + key + "_bottom");
                AddFakeLimb(root, "LegR", new Vector3(0.08f * k, 0.95f * k, 0f), "M_" + key + "_bottom");
                if (key != "Darlene")
                {
                    AddFakeLimb(root, "ArmL", new Vector3(-0.15f * k, 1.42f * k, 0f), "M_" + key + "_top");
                    AddFakeLimb(root, "ArmR", new Vector3(0.15f * k, 1.42f * k, 0f), "M_" + key + "_top");
                }
            }
            return root;
        }

        private static Material FakeMat(string name)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            return m;
        }

        private static void AddFakeLimb(GameObject root, string limbName, Vector3 pivot, string materialName)
        {
            GameObject limb = new GameObject(limbName);
            limb.transform.SetParent(root.transform, false);
            limb.transform.localPosition = pivot;
            MeshRenderer r = limb.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { FakeMat(materialName) };
        }

        private static void RegisterFakeModels()
        {
            for (int i = 0; i < ModelKeys.Length; i++)
            {
                string key = ModelKeys[i];
                bool limbs = key == "Darlene" || key == "Cop" || key == "CustomerA" || key == "CustomerB" || key == "Botanist";
                Resources.Register("Characters/" + key, MakeFakeModel(key, limbs));
            }
        }

        private static void CheckOverlayMeshRenderer(GameObject overlay, string label, int expectedTris, int expectedLayer)
        {
            Check.NotNull(overlay, label + ": overlay object missing");
            Check.Equal(expectedLayer, overlay.layer, label + ": layer = character layer");
            Check.Equal(Vector3.zero.x, overlay.transform.localPosition.x, label + ": localPosition zero x");
            Check.Equal(Vector3.zero.y, overlay.transform.localPosition.y, label + ": localPosition zero y");
            Check.Equal(Vector3.zero.z, overlay.transform.localPosition.z, label + ": localPosition zero z");
            MeshFilter filter = overlay.GetComponent<MeshFilter>();
            MeshRenderer renderer = overlay.GetComponent<MeshRenderer>();
            Check.NotNull(filter, label + ": MeshFilter");
            Check.NotNull(renderer, label + ": MeshRenderer");
            Check.NotNull(filter.sharedMesh, label + ": mesh assigned");
            Check.Equal(expectedTris, filter.sharedMesh.subMeshTriangles.Length == 0 ? 0 : SumMeshTris(filter.sharedMesh), label + ": runtime mesh triangles");
            Check.True(renderer.sharedMaterials != null && renderer.sharedMaterials.Length > 0, label + ": palette materials assigned");
            for (int m = 0; m < renderer.sharedMaterials.Length; m++)
            {
                Check.NotNull(renderer.sharedMaterials[m], label + ": material " + m + " non-null");
                Check.True(renderer.sharedMaterials[m].name.StartsWith("Char_#", StringComparison.Ordinal), label + ": material " + m + " is a shared palette material (" + renderer.sharedMaterials[m].name + ")");
            }
            Check.Equal(UnityEngine.Rendering.ShadowCastingMode.On, renderer.shadowCastingMode, label + ": shadow casting on");
            Check.Equal(null, overlay.GetComponent<Collider>(), label + ": no collider on the overlay");
        }

        private static int SumMeshTris(Mesh mesh)
        {
            int sum = 0;
            if (mesh == null || mesh.subMeshTriangles == null) return 0;
            for (int s = 0; s < mesh.subMeshTriangles.Length; s++) if (mesh.subMeshTriangles[s] != null) sum += mesh.subMeshTriangles[s].Length / 3;
            return sum;
        }

        [Test]
        private void ModelPath_Overlay_IsChildOfFbxRootAndHead_WithPaletteMaterials()
        {
            ResetHarness();
            RegisterFakeModels();
            try
            {

            // Darlene preset (bandana + waist apron): body overlay under the FBX root, no head overlay
            GameObject d = CharacterAssembler.SpawnDarlene(null, new Vector3(2f, 0f, 1f), 0f);
            ProceduralCharacter pc = d.GetComponent<ProceduralCharacter>();
            Check.True(pc.UsesModel, "Darlene uses the imported model");
            d.layer = 9;                       // layer set on the character root ...
            pc.Rebuild(CharacterPresets.Darlene()); // ... is picked up by the overlay on the next build
            Transform wrapper = d.transform.Find("Model");
            Check.NotNull(wrapper, "Model wrapper");
            Transform fbxRoot = wrapper.GetChild(0);
            Check.Equal("Darlene", fbxRoot.gameObject.name, "FBX root instance name");
            GameObject overlay = fbxRoot.Find(CharacterDetailOverlay.BodyObjectName) == null ? null : fbxRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject;
            CheckOverlayMeshRenderer(overlay, "Darlene body overlay", 172, 9);
            Check.True(overlay.transform.parent == fbxRoot, "body overlay is a direct child of the FBX root instance");
            Check.Equal(null, fbxRoot.Find("Head").Find(CharacterDetailOverlay.HeadObjectName), "Darlene has no head overlay");
            Check.Equal(4, pc.Renderers.Length, "Renderers stay the model's own renderers (body + head + LegL + LegR)");
            Check.Equal(1, d.GetComponentsInChildren<Collider>(true).Length, "exactly one collider (the root capsule) - overlay adds none");
            // wrapper scale still the model scaling rule; overlay inherits it as a child
            float expectedScale = CharacterPresets.DarleneHeight / 1.68f;
            Check.InRange(wrapper.localScale.x, expectedScale - 1e-3f, expectedScale + 1e-3f, "wrapper scale = Height / natural");
            Check.Equal(1f, overlay.transform.localScale.x, "overlay local scale 1 (inherits the wrapper scale)");

            // Cop(2) = notepad extra: body overlay only, 220 tris (duty_belt 96 + shoulder_mic 76 + notepad 48), sits under the Cop FBX root
            GameObject cop = CharacterAssembler.SpawnCop(2, null, Vector3.zero, 0f);
            ProceduralCharacter copPc = cop.GetComponent<ProceduralCharacter>();
            Transform copRoot = cop.transform.Find("Model").GetChild(0);
            CheckOverlayMeshRenderer(copRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject, "Cop(2) overlay", 220, cop.layer);
            Check.Equal(6, copPc.Renderers.Length, "Cop Renderers = body + Head + LegL + LegR + ArmL + ArmR (model renderers only, overlay excluded)");
            Check.Equal(null, copRoot.Find("Head").Find(CharacterDetailOverlay.HeadObjectName), "Cop(2) has no head overlay");

            // CustomerB (odd seed 3, beanie allowed on the recipe): head overlay under the Head child, body under the root
            CharacterRecipe cb = CharacterRecipeGenerator.Customer(3);
            cb.Hat = CharacterPartIds.HatNone; cb.Hair = CharacterPartIds.HairShort;
            cb.Details = CharacterDetails.Beanie + "," + CharacterDetails.Lanyard;
            GameObject b = CharacterAssembler.Spawn(cb, null, Vector3.zero, 0f);
            ProceduralCharacter bPc = b.GetComponent<ProceduralCharacter>();
            Transform bRoot = b.transform.Find("Model").GetChild(0);
            Check.Equal("CustomerB", bRoot.gameObject.name, "odd seed -> CustomerB model");
            CheckOverlayMeshRenderer(bRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject, "CustomerB body overlay", 96, b.layer);
            Transform bHead = bRoot.Find("Head");
            GameObject headOverlay = bHead.Find(CharacterDetailOverlay.HeadObjectName) == null ? null : bHead.Find(CharacterDetailOverlay.HeadObjectName).gameObject;
            CheckOverlayMeshRenderer(headOverlay, "CustomerB head overlay", 92, b.layer);
            Check.True(headOverlay.transform.parent == bHead, "head overlay is a child of the model's Head child (Big Head scales it)");
            Check.True(ReferenceEquals(bPc.HeadTransform, bHead), "HeadTransform is the model's Head child");
            Check.Equal(6, bPc.Renderers.Length, "CustomerB Renderers = body + head + LegL + LegR + ArmL + ArmR (model renderers only)");
            // Big Head: scaling the Head transform carries the overlay child along (same parent)
            bHead.localScale = new Vector3(1.6f, 1.6f, 1.6f);
            Check.Equal(1.6f, headOverlay.transform.parent.localScale.x, "head overlay rides the Big Head scale");
            Check.Equal(1f, headOverlay.transform.localScale.x, "head overlay keeps unit local scale");
            }
            finally
            {
                ResetHarness(); // the fake model registry must not leak into the fallback tests
            }
        }

        [Test]
        private void ModelPath_Overlay_EmptyDetailsRebuildLayerAndCleanup()
        {
            ResetHarness();
            RegisterFakeModels();
            try
            {

            // Player preset: Details empty -> no overlay anywhere; model children untouched
            GameObject player = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
            ProceduralCharacter playerPc = player.GetComponent<ProceduralCharacter>();
            Check.True(playerPc.UsesModel, "Player uses the model");
            Transform playerRoot = player.transform.Find("Model").GetChild(0);
            Check.Equal(null, playerRoot.Find(CharacterDetailOverlay.BodyObjectName), "Player: no body overlay for empty Details");
            Check.Equal(null, playerRoot.Find("Head").Find(CharacterDetailOverlay.HeadObjectName), "Player: no head overlay for empty Details");
            Check.Equal(2, playerPc.Renderers.Length, "Player renderers unchanged");

            // Darlene -> Rebuild to Randy: the overlay is rebuilt for the new model (bow tie + bar towel = 72 tris)
            GameObject r = CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f);
            ProceduralCharacter pc = r.GetComponent<ProceduralCharacter>();
            Transform firstRoot = r.transform.Find("Model").GetChild(0);
            Check.Equal(CharacterDetailOverlay.BodyObjectName, firstRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject.name, "Darlene overlay present");
            r.layer = 12;
            pc.Rebuild(CharacterPresets.Randy());
            Check.Equal("Randy", pc.ModelKey, "rebuilt to Randy");
            Transform secondRoot = r.transform.Find("Model").GetChild(0);
            Check.Equal("Randy", secondRoot.gameObject.name, "new FBX root after rebuild");
            Check.False(ReferenceEquals(firstRoot, secondRoot), "old model instance replaced");
            CheckOverlayMeshRenderer(secondRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject, "Randy overlay after rebuild", 160, 12);
            int overlays = 0;
            Transform[] all = r.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].gameObject.name == CharacterDetailOverlay.BodyObjectName || all[i].gameObject.name == CharacterDetailOverlay.HeadObjectName) overlays++;
            Check.Equal(1, overlays, "exactly one overlay object after rebuild (old one destroyed with the old model)");

            // rebuild from a head-overlay recipe to a body-only recipe drops the head overlay too
            CharacterRecipe cb = CharacterRecipeGenerator.Customer(3);
            cb.Hat = CharacterPartIds.HatNone; cb.Hair = CharacterPartIds.HairShort;
            cb.Details = CharacterDetails.Beanie;
            GameObject c = CharacterAssembler.Spawn(cb, null, Vector3.zero, 0f);
            ProceduralCharacter cPc = c.GetComponent<ProceduralCharacter>();
            Transform cRoot = c.transform.Find("Model").GetChild(0);
            Check.NotNull(cRoot.Find("Head").Find(CharacterDetailOverlay.HeadObjectName), "CustomerB head-only overlay present");
            Check.Equal(null, cRoot.Find(CharacterDetailOverlay.BodyObjectName), "head-only recipe has no body overlay object");
            cPc.Rebuild(CharacterPresets.Shopkeeper());
            Transform sRoot = c.transform.Find("Model").GetChild(0);
            Check.Equal("Shopkeeper", sRoot.gameObject.name, "rebuilt to Shopkeeper");
            Check.Equal(null, c.GetComponentsInChildren<Transform>(true)[0].Find("Head"), "character root has no direct Head child on the model path");
            int headOverlays = 0;
            Transform[] all2 = c.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all2.Length; i++) if (all2[i].gameObject.name == CharacterDetailOverlay.HeadObjectName) headOverlays++;
            Check.Equal(0, headOverlays, "stale head overlay removed with the old model");
            CheckOverlayMeshRenderer(sRoot.Find(CharacterDetailOverlay.BodyObjectName).gameObject, "Shopkeeper overlay after rebuild", 192, c.layer);
            }
            finally
            {
                ResetHarness();
            }
        }

        [Test]
        private void FillLight_AttachedToEveryNonPlayer_AndNotToThePlayer()
        {
            ResetHarness();
            GameObject[] npcs =
            {
                CharacterAssembler.SpawnDarlene(null, Vector3.zero, 0f),
                CharacterAssembler.SpawnRandy(null, Vector3.zero, 0f),
                CharacterAssembler.SpawnShopkeeper(null, Vector3.zero, 0f),
                CharacterAssembler.SpawnBotanist(null, Vector3.zero, 0f),
                CharacterAssembler.SpawnCop(3, null, Vector3.zero, 0f),
                CharacterAssembler.SpawnCustomer(4, null, Vector3.zero, 0f)
            };
            for (int i = 0; i < npcs.Length; i++)
            {
                ProceduralCharacter pc = npcs[i].GetComponent<ProceduralCharacter>();
                Check.NotNull(pc, "character on " + npcs[i].name);
                Check.False(pc.UsesModel, "fallback path for " + npcs[i].name);
                Check.Equal(2, pc.Renderers.Length, "fallback body + head renderers for " + npcs[i].name);
                CharacterFillLight fill = npcs[i].GetComponentInChildren<CharacterFillLight>(true);
                Check.NotNull(fill, "fill light on " + npcs[i].name);
                Check.Equal(CharacterFillLight.ChildName, fill.gameObject.name, "fill child name");
                Check.True(fill.transform.parent == npcs[i].transform, "fill parented to the character root");
                Check.NotNull(fill.Fill, "fill light component");
                Check.Equal(LightType.Point, fill.Fill.type, "point light");
                Check.Equal(LightShadows.None, fill.Fill.shadows, "no shadows");
                Check.Equal(CharacterFillLight.FillRange, fill.Fill.range, "fill range");
                Check.Equal(1, npcs[i].GetComponentsInChildren<CharacterFillLight>(true).Length, "exactly one fill light on " + npcs[i].name);
                // procedural details add no colliders: one CapsuleCollider on the root, nothing on children
                Collider[] colliders = npcs[i].GetComponentsInChildren<Collider>(true);
                Check.Equal(1, colliders.Length, "exactly one collider in the hierarchy of " + npcs[i].name);
                Check.True(colliders[0].gameObject == npcs[i], "collider sits on the character root");
                Check.NotNull(npcs[i].GetComponent<CapsuleCollider>(), "capsule collider on root");
                // only mesh/renderer/light/nameplate children: details are baked into the body/head meshes
                Transform t = npcs[i].transform;
                for (int c = 0; c < t.childCount; c++)
                {
                    GameObject child = t.GetChild(c).gameObject;
                    Check.True(child.name == ProceduralCharacter.HeadObjectName || child.name == ProceduralCharacter.HeadAnchorObjectName
                        || child.name == CharacterFillLight.ChildName || child.name == NameplateAttacher.NameplateObjectName,
                        "unexpected child '" + child.name + "' on " + npcs[i].name + " (details must be in the body/head meshes, not new objects)");
                }
            }
            GameObject player = CharacterAssembler.SpawnPlayer(null, Vector3.zero, 0f);
            Check.Equal(null, player.GetComponentInChildren<CharacterFillLight>(true), "the player body carries no fill light");
            Check.Equal(-1, Array.IndexOf(player.GetComponentsInChildren<Renderer>(true), null), "player renderers valid (no nulls)");
            Check.Equal(2, player.GetComponent<ProceduralCharacter>().Renderers.Length, "player fallback renderers");
        }
    }
}
