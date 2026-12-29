// CityDressingBuilder.cs - UNDERLORD: street / surroundings / exterior-detail dressing pass
// (user: "improve in game elements, more details add creative surroundings").
// Menu: Underlord/Add City Dressing   (Underlord.EditorTools.CityDressingBuilder.Build)
//
// Adds a scene root "City_Dressing" (destroyed + rebuilt on every run -> idempotent) to City_Ashford.unity and
// City_B.unity. Everything is built from Unity primitives (Cube / Cylinder / Sphere) + the existing Kit_*, Ashford_*,
// CityB_*, Furniture_*, Bar bottle and Grow materials, plus a small set of "D_*" flat-colour URP/Lit materials
// created on demand under Assets/_Project/Art/Materials/Dressing/.
//
// Everything is NON-STATIC (realtime lit by the existing dusk rig + ambient, no lightmap rebake needed; no new lights:
// emissive bulbs use Kit_Glow_Warm / Ashford_Sign_Neon / CityB_Sign_Neon only). Colliders exist ONLY on large blocking
// pieces (dumpsters, benches, planters, cars, barricades, phone booths, vending machines, mailboxes, pylons, trees,
// hydrant, bollards, traffic barrel) and never inside a doorway clearance, walk lane or anchor keep-out (checked and
// logged at the end of every build).
//
// Ashford layout (AshfordGreyboxBuilder.cs + CityBGreyboxBuilder.cs + SceneWiringBuilder.cs + SignageBuilder.cs):
//   street: road z 24..36 (top 0.03), sidewalks z 22..24 and 36..38 (top 0.10), motel court z 38..47.4 (top 0.02),
//   residential lane B z 13.2..16.2 (top 0.05), alley x 30..34 z 6..22 (still at 33.2/12.0, 2.5 m zone kept clear),
//   Rusty Spur x 6..30 z 2..22 (door 26.6..27.7), Hardware x 34..58 (door 44.75..47.25), diner gap x 58..62 (board on
//   posts z 21.46, pack shop z >= 19.4), car wash x 62..90 (bays 65..70 / 73..78 / 81..86), east strip x 90..120
//   (vape / chop / chem / shatter / soak / press / warehouse stash z >= 19.2, lanes z 13.2..16.2), motel x 4..44
//   z 50..56, walkway 47.4..50, grow room x 44.7..47.9 z 53..57.6, houses per HouseDistrictBuilder, water tower (108,51).
// City_B layout: storefront x 6..34, alley x 34..38 (still 37.2/12.0), Hardware x 38..62 (door 48.75..51.25), gap
//   x 62..66 (CardRoom / Protection / ChopRoom), Blue Lantern bar x 66..90 (door 67..68.1), east strip x 90..120,
//   motel x 70..110 (room 1 = player), court 38..47.4, water tower (16,51), billboard (44,46), pumpjack (104,10).
//
// Scene saves are done with EditorSceneManager.SaveScene. Logs "[CityDressing] <scene>: N parts under City_Dressing,
// colliders M, groups G (saved True)" + "[CityDressing] keepout check ...".
// Wave 3 (2026-12-29): the primitive 3-sphere trees are replaced by instances of the Phase-2 hero model
// Art/Models/Hero/Prop_Hero_HeartlandTree.obj (Hero materials M_Tree_Bark / M_Tree_CanopyMain / M_Tree_CanopyAlt assigned
// per slot); City_B gets a Red Mesa / cantina street layer (wagon wheels, desert-sun plates, sombreros, chilli ristras,
// wall lanterns, horse trough, cactus pots, saguaros, barrels/crates). Ashford is unchanged apart from the tree swap.
// Wave 5 (2026-12-29): complementary sidewalk dressing in both cities (kept out of the hero zones): second curbside
// mailbox (blue in Ashford, teal in City_B), lidded trash cans / ash bins on the south sidewalk and the motel court edge,
// curb-side parking sign posts (no colliders) + a second street-name pole, a second red hydrant (court edge) and an
// express parcel drop box (Ashford car wash side) / newspaper box. Keep-out check also reports new colliders overlapping
// existing prop colliders (Store_Furniture, houses, hero objects, grow room...) and new parts clipping them.
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Underlord.EditorTools
{
    public static class CityDressingBuilder
    {
        public const string RootName = "City_Dressing";
        private const string MatDir = "Assets/_Project/Art/Materials";
        private const string DressMatDir = "Assets/_Project/Art/Materials/Dressing";
        private const string AshfordScene = "Assets/_Project/Scenes/City_Ashford.unity";
        private const string CityBScene = "Assets/_Project/Scenes/City_B.unity";
        private const float RY = 0.03f;     // road asphalt top
        private const float F = 0.10f;      // sidewalk / floor slab top
        private const float Court = 0.02f;  // motel parking court top

        private struct NamedBox
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ;
            public NamedBox(string n, float x0, float x1, float z0, float z1)
            {
                Name = n; MinX = Mathf.Min(x0, x1); MaxX = Mathf.Max(x0, x1); MinZ = Mathf.Min(z0, z1); MaxZ = Mathf.Max(z0, z1);
            }
        }

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        // Emissive window / room materials (depth pass): created on Underlord/EmissiveGlow (the project's unlit HDR glow
        // shader - URP 17 Lit strips the _EMISSION keyword on import, see DayNightRigBuilder.ApplyEmissiveGlow).
        // _BaseColor is white; _EmissionColor is the HDR colour below. No realtime lights are added for any of these.
        private static readonly Dictionary<string, Color> GlowSpecs = new Dictionary<string, Color>
        {
            { "D_Room_Dim",          new Color(0.135f, 0.085f, 0.050f, 1f) },   // unlit room: dim warm brown
            { "D_Room_Warm",         new Color(0.285f, 0.180f, 0.095f, 1f) },   // room with an ambient lamp (dusk warmth, not lit)
            { "D_Room_Lit_Soft",     new Color(0.520f, 0.335f, 0.175f, 1f) },   // softly lit window
            { "D_Room_Lit",          new Color(0.980f, 0.580f, 0.240f, 1f) },   // lit window, amber glow (peak 0.98 < bloom 1.1)
            { "D_CurtainLit_Cream",  new Color(0.660f, 0.460f, 0.250f, 1f) },   // curtains back-lit by a lit window
            { "D_CurtainLit_Rust",   new Color(0.580f, 0.270f, 0.130f, 1f) },
            { "D_CurtainLit_Teal",   new Color(0.240f, 0.380f, 0.380f, 1f) },
            { "D_CurtainLit_Rose",   new Color(0.560f, 0.310f, 0.310f, 1f) },
            { "D_BlindLit",          new Color(0.560f, 0.440f, 0.290f, 1f) },
        };
        // Wave 3: hero Heartland tree swap (same call sites / spots as the old primitive Tree()). The model is 5.46 m tall
        // at scale 1 (trunk r 0.34, canopy from y 3.0); HeroTreeScale 0.60 keeps the old ~3 m street-tree silhouette.
        private const string HeroTreePath = "Assets/_Project/Art/Models/Hero/Prop_Hero_HeartlandTree.obj";
        private const string HeroMatDir = "Assets/_Project/Art/Materials/Hero";
        private const float HeroTreeScale = 0.60f;
        private const StaticEditorFlags TreeStaticFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
        private static readonly string[] TreeSlotNames = { "M_Tree_Bark", "M_Tree_CanopyMain", "M_Tree_CanopyAlt" };
        private static GameObject _treeAsset;
        private static Material[] _treeMats;
        private static int _treeOld, _treeNew, _treeRenderers, _treeFallbackSlots;
        private static string _treeMatSummary = "";

        private static readonly List<Bounds> _parts = new List<Bounds>();
        private static readonly List<Bounds> _colliders = new List<Bounds>();
        // wave 5: colliders of the props / furniture / houses / hero objects already in the scene (everything except the
        // greybox *_Geometry structure) - new street colliders must not overlap them and new parts must not clip them
        private static readonly List<Bounds> _existingCols = new List<Bounds>();
        private static readonly List<string> _existingColNames = new List<string>();
        private static readonly List<NamedBox> StrictKeep = new List<NamedBox>();
        private static readonly List<NamedBox> WalkKeep = new List<NamedBox>();
        private static Shader _lit;
        private static Transform _root;
        private static string _tag = "ashford";

        [MenuItem("Underlord/Add City Dressing")]
        public static void Build()
        {
            BuildAshford();
            BuildCityB();
            AssetDatabase.SaveAssets();
            Debug.Log("[CityDressing] built dressing in City_Ashford and City_B");
        }

        public static void BuildAshford() { BuildScene(AshfordScene, false); }
        public static void BuildCityB() { BuildScene(CityBScene, true); }

        private static void BuildScene(string scenePath, bool cityB)
        {
            Mats.Clear(); _parts.Clear(); _colliders.Clear(); StrictKeep.Clear(); WalkKeep.Clear();
            _treeOld = 0; _treeNew = 0; _treeRenderers = 0; _treeFallbackSlots = 0; _treeMatSummary = "";
            _tag = cityB ? "cityb" : "ashford";
            _lit = Shader.Find("Universal Render Pipeline/Lit");
            if (_lit == null) Debug.LogError("[CityDressing] URP/Lit shader not found - D_* dressing materials may fall back to Standard");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            GameObject old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            GameObject rootGo = new GameObject(RootName);
            _root = rootGo.transform;
            _root.position = Vector3.zero;
            _root.rotation = Quaternion.identity;
            CollectExistingColliders();

            if (!cityB) DressingAshford(); else DressingCityB();

            CheckKeepOuts();
            CheckSolids(cityB);
            EditorSceneManager.MarkSceneDirty(scene);
            bool ok = EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            int n = _root.GetComponentsInChildren<Transform>(true).Length - 1;
            int rends = _root.GetComponentsInChildren<MeshRenderer>(true).Length;
            Debug.Log("[CityDressing] " + System.IO.Path.GetFileNameWithoutExtension(scenePath) + ": " + n + " transforms under " + RootName
                + " (" + rends + " mesh renderers, " + (n - rends) + " group empties), colliders " + _colliders.Count + ", top groups " + _root.childCount + " (saved " + ok + ")");
            string breakdown = "";
            foreach (Transform c in _root) breakdown += c.name.Replace("CD_", "") + "=" + (c.GetComponentsInChildren<Transform>(true).Length - 1) + " ";
            Debug.Log("[CityDressing] parts by group (" + _tag + "): " + breakdown);
            Debug.Log("[CityDressing] hero trees (" + _tag + "): old primitive trees " + _treeOld + " -> hero instances " + _treeNew
                + " (" + _treeRenderers + " mesh renderers, " + (_treeNew * 3) + " material slots: " + _treeMatSummary + ", index-fallback slots " + _treeFallbackSlots + ")");
            if (_treeOld != _treeNew)
                Debug.LogWarning("[CityDressing] hero tree swap incomplete (" + _tag + "): " + (_treeOld - _treeNew) + " tree(s) fell back to the primitive 3-sphere builder");
        }

        // =====================================================================================================
        //  Keep-out verification
        // =====================================================================================================
        private static void KeepStrict(string name, float x0, float x1, float z0, float z1) { StrictKeep.Add(new NamedBox(name, x0, x1, z0, z1)); }
        private static void KeepWalk(string name, float x0, float x1, float z0, float z1) { WalkKeep.Add(new NamedBox(name, x0, x1, z0, z1)); }

        private static void CheckKeepOuts()
        {
            int strict = 0, walk = 0, outOfBlock = 0;
            foreach (Bounds b in _parts)
            {
                if (b.max.y > 0.16f && b.min.y < 2.2f)
                {
                    for (int i = 0; i < StrictKeep.Count; i++)
                    {
                        NamedBox k = StrictKeep[i];
                        if (b.max.x > k.MinX && b.min.x < k.MaxX && b.max.z > k.MinZ && b.min.z < k.MaxZ)
                        {
                            strict++;
                            if (strict <= 16) Debug.LogWarning("[CityDressing] keepout-strict '" + k.Name + "' hit by part at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture) + " y " + b.center.y.ToString("F2", CultureInfo.InvariantCulture) + " size " + b.size.ToString("F2", CultureInfo.InvariantCulture));
                        }
                    }
                }
            }
            foreach (Bounds b in _colliders)
            {
                for (int i = 0; i < WalkKeep.Count; i++)
                {
                    NamedBox k = WalkKeep[i];
                    if (b.max.x > k.MinX && b.min.x < k.MaxX && b.max.z > k.MinZ && b.min.z < k.MaxZ && b.min.y < 1.6f)
                    {
                        walk++;
                        if (walk <= 16) Debug.LogWarning("[CityDressing] keepout-collider '" + k.Name + "' hit by collider at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture) + " size " + b.size.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
                if (b.min.x < 0.3f || b.max.x > 119.7f || b.min.z < 0.3f || b.max.z > 59.7f) { outOfBlock++; Debug.LogWarning("[CityDressing] collider outside block at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture)); }
            }
            // wave 5: new colliders vs existing prop colliders, and new parts clipping existing prop colliders (2 / 3 cm shrink)
            int propOverlap = 0, propClip = 0;
            foreach (Bounds b in _colliders)
                for (int i = 0; i < _existingCols.Count; i++)
                {
                    Bounds e = _existingCols[i];
                    if (b.max.x - 0.02f > e.min.x && b.min.x + 0.02f < e.max.x && b.max.y - 0.02f > e.min.y && b.min.y + 0.02f < e.max.y && b.max.z - 0.02f > e.min.z && b.min.z + 0.02f < e.max.z)
                    {
                        propOverlap++;
                        if (propOverlap <= 12) Debug.LogWarning("[CityDressing] new collider overlaps existing prop '" + _existingColNames[i] + "' at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
            foreach (Bounds b in _parts)
                for (int i = 0; i < _existingCols.Count; i++)
                {
                    Bounds e = _existingCols[i];
                    if (b.max.x - 0.03f > e.min.x && b.min.x + 0.03f < e.max.x && b.max.y - 0.03f > e.min.y && b.min.y + 0.03f < e.max.y && b.max.z - 0.03f > e.min.z && b.min.z + 0.03f < e.max.z)
                    {
                        propClip++;
                        if (propClip <= 12) Debug.LogWarning("[CityDressing] part clips existing prop collider '" + _existingColNames[i] + "' at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture) + " y " + b.center.y.ToString("F2", CultureInfo.InvariantCulture));
                    }
                }
            Debug.Log("[CityDressing] keepout check (" + _tag + "): strict hits " + strict + " / " + _parts.Count + " parts, collider hits " + walk + " / " + _colliders.Count + " colliders, outside block " + outOfBlock + " (zones " + StrictKeep.Count + " strict + " + WalkKeep.Count + " walk), new-vs-existing collider overlaps " + propOverlap + ", new-part clips " + propClip + " (" + _existingCols.Count + " existing prop colliders)");
        }

        // Colliders of the props / furniture / houses / hero objects already in the scene (skips triggers, everything under
        // a *_Geometry root - greybox walls, floors, counters, shelves - the City_Dressing root and colliders whose top is
        // at or below the slab tops).
        private static void CollectExistingColliders()
        {
            _existingCols.Clear(); _existingColNames.Clear();
            Collider[] cols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude);
            for (int i = 0; i < cols.Length; i++)
            {
                Collider c = cols[i];
                if (c == null || !c.enabled || c.isTrigger) continue;
                Transform t = c.transform;
                bool skip = false;
                while (t != null)
                {
                    if (t.name == RootName || t.name.EndsWith("_Geometry")) { skip = true; break; }
                    t = t.parent;
                }
                if (skip) continue;
                Bounds b = c.bounds;
                if (b.max.y <= 0.30f) continue;
                _existingCols.Add(b); _existingColNames.Add(c.name);
            }
        }

        // Building solid volumes (XZ rect + top Y) that dressing must never enter (checked against every mesh part).
        private static void CheckSolids(bool cityB)
        {
            var solids = new List<NamedBox>();
            var tops = new List<float>();
            System.Action<string, float, float, float, float, float> add = (n, x0, x1, z0, z1, top) => { solids.Add(new NamedBox(n, x0, x1, z0, z1)); tops.Add(top); };
            if (!cityB)
            {
                add("RustySpur", 6f, 30f, 2f, 22f, 4.55f);
                add("Hardware", 34f, 58f, 4.25f, 21.75f, 5.35f);
                add("CarWash", 62f, 90f, 8f, 21.85f, 5.60f);
                add("Motel", 4f, 44f, 50f, 56f, 3.55f);
                add("GrowRoom", 44.55f, 48.05f, 52.85f, 57.75f, 2.90f);
                add("House_54", 41.71f, 52.61f, 38.76f, 48.50f, 8.18f);
                add("House_06", 58.13f, 64.07f, 40.52f, 48.50f, 4.11f);
                add("House_10", 76.98f, 85.55f, 39.50f, 48.50f, 8.13f);
                add("House_50", 87.06f, 95.30f, 39.07f, 48.50f, 8.94f);
                add("House_26", 97.77f, 104.38f, 39.26f, 48.50f, 5.13f);
                add("House_43", 52.66f, 59.31f, 51.50f, 59.33f, 5.28f);
                add("House_44", 61.81f, 68.80f, 51.50f, 58.89f, 5.26f);
                add("House_46", 71.30f, 78.23f, 51.50f, 58.83f, 6.29f);
                add("House_05", 80.73f, 87.34f, 51.50f, 59.48f, 5.26f);
                add("House_28", 89.84f, 97.14f, 51.50f, 59.30f, 5.19f);
                add("House_17", 90.66f, 100.14f, 1.12f, 13.20f, 5.48f);
                add("House_36", 108.78f, 118.62f, 2.37f, 13.20f, 8.73f);
            }
            else
            {
                add("Storefront", 6f, 34f, 8f, 21.85f, 5.60f);
                add("Hardware", 38f, 62f, 4.25f, 21.75f, 5.35f);
                add("BlueLantern", 66f, 90f, 2f, 22f, 4.55f);
                add("Motel", 70f, 110f, 50f, 56f, 3.55f);
            }
            int hits = 0;
            foreach (Bounds b in _parts)
            {
                for (int i = 0; i < solids.Count; i++)
                {
                    NamedBox k = solids[i];
                    if (b.min.y >= tops[i] - 0.02f) continue;                 // above the roof (roof-top dressing)
                    if (b.max.x - 0.06f <= k.MinX || b.min.x + 0.06f >= k.MaxX) continue;
                    if (b.max.z - 0.06f <= k.MinZ || b.min.z + 0.06f >= k.MaxZ) continue;
                    hits++;
                    if (hits <= 12) Debug.LogWarning("[CityDressing] solid overlap '" + k.Name + "' by part at x " + b.center.x.ToString("F2", CultureInfo.InvariantCulture) + " z " + b.center.z.ToString("F2", CultureInfo.InvariantCulture) + " y " + b.center.y.ToString("F2", CultureInfo.InvariantCulture) + " size " + b.size.ToString("F2", CultureInfo.InvariantCulture));
                }
            }
            Debug.Log("[CityDressing] solid check (" + _tag + "): parts inside a building volume = " + hits + " of " + solids.Count + " solids");
        }

        // =====================================================================================================
        //  Materials
        // =====================================================================================================
        private static Material Material(string name)
        {
            Material m;
            if (Mats.TryGetValue(name, out m) && m != null) return m;
            // on-demand emissive room / window materials (EmissiveGlow, unlit HDR glow) - checked first so a rebuild
            // always syncs their _EmissionColor with GlowSpecs (never returns the stale asset from the dirs scan below)
            Color glowCol;
            if (GlowSpecs.TryGetValue(name, out glowCol))
            {
                m = GlowMaterial(name, glowCol);
                Mats[name] = m;
                return m;
            }
            string[] dirs = { MatDir, MatDir + "/Furniture", MatDir + "/Bar", MatDir + "/Growroom", MatDir + "/Dressing", MatDir + "/Signs" };
            for (int i = 0; i < dirs.Length; i++)
            {
                m = AssetDatabase.LoadAssetAtPath<Material>(dirs[i] + "/" + name + ".mat");
                if (m != null) { Mats[name] = m; return m; }
            }
            // on-demand flat-colour dressing material
            Color c; float smooth, metal;
            if (!DressingSpec(name, out c, out smooth, out metal))
            {
                Debug.LogError("[CityDressing] unknown material '" + name + "' - using D_Missing placeholder");
                c = new Color(0.8f, 0.1f, 0.8f, 1f); smooth = 0.2f; metal = 0f;
            }
            if (!AssetDatabase.IsValidFolder(DressMatDir))
            {
                if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
                AssetDatabase.CreateFolder(MatDir, "Dressing");
            }
            string path = DressMatDir + "/" + name + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = _lit != null ? _lit : Shader.Find("Standard");
            if (m == null)
            {
                m = new Material(sh);
                m.name = name;
                m.SetColor("_BaseColor", c);
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            Mats[name] = m;
            return m;
        }

        private static Material GlowMaterial(string name, Color emission)
        {
            Shader glow = Shader.Find("Underlord/EmissiveGlow");
            if (glow == null) glow = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/EmissiveGlow.shader");
            if (glow == null)
            {
                Debug.LogError("[CityDressing] Underlord/EmissiveGlow shader not found - emissive room material '" + name + "' falls back to URP/Lit (may not glow)");
                glow = _lit != null ? _lit : Shader.Find("Standard");
            }
            if (!AssetDatabase.IsValidFolder(DressMatDir))
            {
                if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
                AssetDatabase.CreateFolder(MatDir, "Dressing");
            }
            string path = DressMatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(glow);
                m.name = name;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                bool dirty = false;
                if (m.shader != glow) { m.shader = glow; dirty = true; }
                if (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor") != Color.white) { m.SetColor("_BaseColor", Color.white); dirty = true; }
                if (m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor") != emission) { m.SetColor("_EmissionColor", emission); dirty = true; }
                if (dirty) EditorUtility.SetDirty(m);
            }
            return m;
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        private static bool DressingSpec(string name, out Color c, out float smooth, out float metal)
        {
            smooth = 0.22f; metal = 0f; c = Hex(0x808080);
            switch (name)
            {
                case "D_Puddle": c = Hex(0x0D0E12); smooth = 0.92f; return true;
                case "D_Tire": c = Hex(0x121214); smooth = 0.12f; return true;
                case "D_TrashBag": c = Hex(0x171A1E); smooth = 0.38f; return true;
                case "D_Bush": c = Hex(0x2A451F); smooth = 0.10f; return true;
                case "D_Bush_Dry": c = Hex(0x555026); smooth = 0.10f; return true;
                case "D_Weed": c = Hex(0x59632A); smooth = 0.10f; return true;
                case "D_Weed_Dry": c = Hex(0x6E6740); smooth = 0.10f; return true;
                case "D_Flower_Red": c = Hex(0xA82B26); smooth = 0.20f; return true;
                case "D_Flower_Yellow": c = Hex(0xD9B23A); smooth = 0.20f; return true;
                case "D_Soil": c = Hex(0x2B1F16); smooth = 0.08f; return true;
                case "D_Cone_Orange": c = Hex(0xE35412); smooth = 0.25f; return true;
                case "D_Cone_Stripe": c = Hex(0xE6DFCC); smooth = 0.30f; return true;
                case "D_Hazard_Yellow": c = Hex(0xD6AD1F); smooth = 0.25f; return true;
                case "D_Mailbox_Blue": c = Hex(0x1F3D75); smooth = 0.32f; return true;
                case "D_Galvanized": c = Hex(0x8F9499); smooth = 0.42f; metal = 0.55f; return true;
                case "D_Paint_White": c = Hex(0xD6D1BD); smooth = 0.20f; return true;
                case "D_Drain": c = Hex(0x1C1C1F); smooth = 0.35f; metal = 0.30f; return true;
                case "D_Crack": c = Hex(0x0E0E10); smooth = 0.10f; return true;
                case "D_Cinder": c = Hex(0x6B6966); smooth = 0.22f; return true;
                case "D_Awning_Rust": c = Hex(0x9E3D1F); smooth = 0.20f; return true;
                case "D_Awning_Cream": c = Hex(0xD6C49E); smooth = 0.20f; return true;
                case "D_Awning_Teal": c = Hex(0x216B70); smooth = 0.20f; return true;
                case "D_Awning_Coral": c = Hex(0xB83D2B); smooth = 0.20f; return true;
                case "D_Car_Teal": c = Hex(0x294D52); smooth = 0.45f; metal = 0.15f; return true;
                case "D_Car_Cream": c = Hex(0xC7B88F); smooth = 0.45f; metal = 0.10f; return true;
                case "D_Car_Maroon": c = Hex(0x5C2122); smooth = 0.45f; metal = 0.15f; return true;
                case "D_Car_Rust": c = Hex(0x6E3F24); smooth = 0.25f; metal = 0.20f; return true;
                case "D_Glass_Auto": c = Hex(0x0F171F); smooth = 0.85f; metal = 0.10f; return true;
                case "D_Chrome": c = Hex(0xB8BAC2); smooth = 0.65f; metal = 0.80f; return true;
                case "D_Taillight": c = Hex(0x9E1410); smooth = 0.50f; return true;
                case "D_Headlight": c = Hex(0xE0D6A8); smooth = 0.70f; return true;
                case "D_Chalkboard": c = Hex(0x131A18); smooth = 0.20f; return true;
                case "D_Graffiti_Teal": c = Hex(0x29858C); smooth = 0.20f; return true;
                case "D_Graffiti_Pink": c = Hex(0xB83D70); smooth = 0.20f; return true;
                case "D_Graffiti_Yellow": c = Hex(0xDBA829); smooth = 0.20f; return true;
                case "D_Graffiti_Purple": c = Hex(0x5C3380); smooth = 0.20f; return true;
                case "D_Tarp": c = Hex(0x334557); smooth = 0.30f; return true;
                case "D_Sign_Green": c = Hex(0x1F4D2E); smooth = 0.30f; return true;
                case "D_Sign_Blue": c = Hex(0x254F85); smooth = 0.30f; return true;
                case "D_Hydrant": c = Hex(0x9E331C); smooth = 0.35f; return true;
                case "D_Dumpster": c = Hex(0x244232); smooth = 0.30f; metal = 0.20f; return true;
                case "D_Drum_Blue": c = Hex(0x1F4E78); smooth = 0.35f; metal = 0.30f; return true;
                case "D_Wood_Pale": c = Hex(0xA88A5C); smooth = 0.15f; return true;
                case "D_Ceramic": c = Hex(0x9E5C38); smooth = 0.15f; return true;
                case "D_Sack": c = Hex(0xBCAD8C); smooth = 0.10f; return true;
                case "D_Cardboard_Dark": c = Hex(0x80613F); smooth = 0.10f; return true;
                case "D_Packing_Tape": c = Hex(0xB89E70); smooth = 0.35f; return true;
                case "D_Vending_Cream": c = Hex(0xC2B79E); smooth = 0.35f; metal = 0.10f; return true;
                // depth pass: window casings, mullions, curtains, blinds, silhouettes, mats
                case "D_Window_Casing": c = Hex(0xC8B28A); smooth = 0.28f; return true;
                case "D_Window_Mullion": c = Hex(0x24211E); smooth = 0.35f; return true;
                case "D_Silhouette": c = Hex(0x1E1814); smooth = 0.08f; return true;
                case "D_Silhouette_Warm": c = Hex(0x46331F); smooth = 0.10f; return true;
                case "D_Silhouette_Accent": c = Hex(0x7A3A22); smooth = 0.14f; return true;
                case "D_Curtain_Cream": c = Hex(0xC9B890); smooth = 0.12f; return true;
                case "D_Curtain_Rust": c = Hex(0x8E4A2C); smooth = 0.12f; return true;
                case "D_Curtain_Teal": c = Hex(0x3D676A); smooth = 0.12f; return true;
                case "D_Curtain_Rose": c = Hex(0x96595C); smooth = 0.12f; return true;
                case "D_Curtain_Blue": c = Hex(0x41597A); smooth = 0.12f; return true;
                case "D_Curtain_Olive": c = Hex(0x74704A); smooth = 0.12f; return true;
                case "D_Blind": c = Hex(0xB6A98C); smooth = 0.18f; return true;
                case "D_Blind_Dark": c = Hex(0x7A705C); smooth = 0.18f; return true;
                case "D_Mat_Coir": c = Hex(0x4E3D2B); smooth = 0.06f; return true;
                // wave 3: Red Mesa / cantina furniture colours (normally created under Art/Materials/Furniture by
                // StoreFurnitureBuilder.ColorFor; these cases are only a fallback when the dressing builder runs first)
                case "Furniture_Terracotta": c = Hex(0xA85A34); smooth = 0.18f; return true;
                case "Furniture_Chili": c = Hex(0xB3281A); smooth = 0.18f; return true;
                case "Furniture_Agave": c = Hex(0x5E8064); smooth = 0.18f; return true;
                case "Furniture_Leather": c = Hex(0x7A4B2A); smooth = 0.18f; return true;
                case "Furniture_SunGold": c = Hex(0xD9A441); smooth = 0.18f; return true;
                case "Furniture_Straw": c = Hex(0xC7A566); smooth = 0.18f; return true;
                case "Furniture_Wrought": c = Hex(0x2A2623); smooth = 0.18f; return true;
                default: return false;
            }
        }

        // =====================================================================================================
        //  Primitives
        // =====================================================================================================
        private static Transform Group(Transform parent, string name, float x, float y, float z, float yaw = 0f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        private static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 euler, Vector3 scale, string mat, bool collider, bool cast)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (!collider && col != null) Object.DestroyImmediate(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = Material(mat);
                r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                Bounds b = r.bounds;
                if (col != null) _colliders.Add(b);
                if (cast) _parts.Add(b);
            }
            return go;
        }

        private static GameObject Box(Transform g, string name, float cx, float cy, float cz, float sx, float sy, float sz, string mat, bool col = false, float rx = 0f, float ry = 0f, float rz = 0f, bool cast = true)
        {
            return Prim(g, name, PrimitiveType.Cube, new Vector3(cx, cy, cz), new Vector3(rx, ry, rz), new Vector3(sx, sy, sz), mat, col, cast);
        }

        private static GameObject Cyl(Transform g, string name, float cx, float yBase, float cz, float dia, float h, string mat, bool col = false, bool cast = true)
        {
            return Prim(g, name, PrimitiveType.Cylinder, new Vector3(cx, yBase + h * 0.5f, cz), Vector3.zero, new Vector3(dia, h * 0.5f, dia), mat, col, cast);
        }

        private static GameObject CylC(Transform g, string name, float cx, float cy, float cz, float dia, float len, string mat, float rx, float ry, float rz, bool col = false, bool cast = true)
        {
            return Prim(g, name, PrimitiveType.Cylinder, new Vector3(cx, cy, cz), new Vector3(rx, ry, rz), new Vector3(dia, len * 0.5f, dia), mat, col, cast);
        }

        private static GameObject Ball(Transform g, string name, float cx, float cy, float cz, float sx, float sy, float sz, string mat, bool cast = true)
        {
            return Prim(g, name, PrimitiveType.Sphere, new Vector3(cx, cy, cz), Vector3.zero, new Vector3(sx, sy, sz), mat, false, cast);
        }

        // Flat decal box (no shadow, no collider): centre (cx, cz), top surface at y + h.
        private static GameObject Flat(Transform g, string name, float cx, float cz, float y, float sx, float sz, string mat, float ry = 0f, float h = 0.008f)
        {
            return Prim(g, name, PrimitiveType.Cube, new Vector3(cx, y + h * 0.5f, cz), new Vector3(0f, ry, 0f), new Vector3(sx, h, sz), mat, false, false);
        }

        private static GameObject FlatLine(Transform g, string name, float x0, float z0, float x1, float z1, float y, float width, string mat, float h = 0.008f)
        {
            float dx = x1 - x0, dz = z1 - z0; float len = Mathf.Sqrt(dx * dx + dz * dz);
            float ry = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            return Prim(g, name, PrimitiveType.Cube, new Vector3((x0 + x1) * 0.5f, y + h * 0.5f, (z0 + z1) * 0.5f), new Vector3(0f, ry, 0f), new Vector3(width, h, len), mat, false, false);
        }

        // Thin bar between two points (local to parent; use identity-rotation parents for world coordinates).
        private static GameObject Tube(Transform parent, string name, Vector3 a, Vector3 b, float thick, string mat, bool col = false, bool cast = false)
        {
            Vector3 d = b - a; float len = d.magnitude;
            if (len < 0.001f) return null;
            Vector3 dir = d / len;
            Vector3 up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.995f ? Vector3.forward : Vector3.up;
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (a + b) * 0.5f;
            go.transform.localRotation = Quaternion.LookRotation(dir, up);
            go.transform.localScale = new Vector3(thick, thick, len);
            Collider c = go.GetComponent<Collider>();
            if (!col && c != null) Object.DestroyImmediate(c);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = Material(mat);
                r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                Bounds bd = r.bounds;
                if (c != null) _colliders.Add(bd);
                if (cast) _parts.Add(bd);
            }
            return go;
        }

        // Elliptical flat glossy puddle (no shadow, no collider). rx / rz = radii.
        private static void Puddle(Transform g, string name, float x, float z, float y, float rx, float rz, float rot)
        {
            Prim(g, name, PrimitiveType.Cylinder, new Vector3(x, y + 0.005f, z), new Vector3(0f, rot, 0f), new Vector3(rx * 2f, 0.005f, rz * 2f), "D_Puddle", false, false);
        }

        // =====================================================================================================
        //  Prop builders (group origin = prop base, local +Y up; local +Z = front unless noted)
        // =====================================================================================================

        // ---- road ----
        private static void Manhole(Transform g, string name, float x, float z, float y, float dia)
        {
            Transform t = Group(g, name, x, y, z);
            Cyl(t, "Rim", 0, 0, 0, dia + 0.14f, 0.010f, "D_Cinder", false, false);
            Cyl(t, "Lid", 0, 0.004f, 0, dia, 0.014f, "D_Drain", false, false);
        }

        private static void StormDrain(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z);
            Box(t, "Frame", 0, 0.006f, 0, 1.00f, 0.012f, 0.46f, "D_Cinder", false, 0, 0, 0, false);
            Box(t, "SlatA", -0.20f, 0.014f, 0, 0.16f, 0.010f, 0.36f, "D_Drain", false, 0, 0, 0, false);
            Box(t, "SlatB", 0.20f, 0.014f, 0, 0.16f, 0.010f, 0.36f, "D_Drain", false, 0, 0, 0, false);
        }

        private static void TrafficCone(Transform g, string name, float x, float z, float y, bool tipped, float yaw)
        {
            Transform t = Group(g, name, x, y + (tipped ? 0.16f : 0f), z, yaw);
            if (tipped) t.rotation = Quaternion.Euler(0f, yaw, 80f);
            Box(t, "Base", 0, 0.025f, 0, 0.36f, 0.05f, 0.36f, "D_Tire");
            Cyl(t, "Lower", 0, 0.05f, 0, 0.27f, 0.25f, "D_Cone_Orange");
            Cyl(t, "Stripe", 0, 0.26f, 0, 0.20f, 0.10f, "D_Cone_Stripe");
            Cyl(t, "Upper", 0, 0.35f, 0, 0.15f, 0.20f, "D_Cone_Orange");
        }

        private static void Barricade(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Rail", 0, 0.45f, 0, 1.80f, 0.10f, 0.05f, "Kit_Trim_Dark", true);
            Box(t, "Board", 0, 0.80f, 0, 1.80f, 0.34f, 0.055f, "D_Hazard_Yellow");
            Box(t, "Stripe", -0.40f, 0.80f, 0.032f, 0.13f, 0.40f, 0.012f, "Kit_Trim_Dark", false, 0, 0, -32f);
            Box(t, "LegL", -0.72f, 0.44f, 0, 0.06f, 0.92f, 0.07f, "D_Galvanized");
            Box(t, "LegR", 0.72f, 0.44f, 0, 0.06f, 0.92f, 0.07f, "D_Galvanized");
        }

        private static void TrafficBarrel(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z);
            Cyl(t, "Drum", 0, 0.06f, 0, 0.54f, 0.96f, "D_Cone_Orange", true);
            Cyl(t, "Band", 0, 0.50f, 0, 0.56f, 0.14f, "D_Cone_Stripe");
            Cyl(t, "Top", 0, 0.98f, 0, 0.50f, 0.04f, "D_Tire");
        }

        // ---- sidewalk furniture ----
        private static void Hydrant(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Flange", 0, 0, 0, 0.30f, 0.07f, "Kit_Trim_Dark");
            Cyl(t, "Body", 0, 0.07f, 0, 0.21f, 0.50f, "D_Hydrant", true);
            Ball(t, "Dome", 0, 0.63f, 0, 0.23f, 0.21f, 0.23f, "D_Hydrant");
            Cyl(t, "TopNut", 0, 0.72f, 0, 0.075f, 0.07f, "Kit_Trim_Dark");
            CylC(t, "NozzleF", 0, 0.42f, 0.14f, 0.15f, 0.14f, "D_Hydrant", 90f, 0f, 0f);
        }

        private static void StreetSignPole(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Pole", 0, 0, 0, 0.065f, 3.05f, "D_Galvanized");
            Box(t, "BladeA", 0.30f, 2.86f, 0, 0.95f, 0.17f, 0.028f, "D_Sign_Green");
            Box(t, "TextA", 0.30f, 2.86f, 0.017f, 0.62f, 0.045f, 0.008f, "D_Paint_White");
            Box(t, "BladeB", 0, 2.64f, 0.28f, 0.028f, 0.17f, 0.85f, "D_Sign_Green");
            Box(t, "TextB", 0.017f, 2.64f, 0.28f, 0.008f, 0.045f, 0.54f, "D_Paint_White");
        }

        private static void ParkingMeter(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Pole", 0, 0, 0, 0.055f, 1.05f, "Kit_Trim_Dark");
            Box(t, "Head", 0, 1.16f, 0, 0.17f, 0.28f, 0.11f, "D_Galvanized");
            Box(t, "Window", 0, 1.20f, 0.057f, 0.11f, 0.10f, 0.012f, "D_Drain");
        }

        private static void Bollard(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z);
            Cyl(t, "Post", 0, 0, 0, 0.17f, 0.82f, "Kit_Trim_Dark", true);
            Cyl(t, "Band", 0, 0.58f, 0, 0.18f, 0.10f, "D_Hazard_Yellow");
            Ball(t, "Dome", 0, 0.83f, 0, 0.17f, 0.13f, 0.17f, "Kit_Trim_Dark");
        }

        private static void Post(Transform g, string name, float x, float z, float baseY, float topY, float dia)
        {
            Transform t = Group(g, name, x, baseY, z, 0f);
            Cyl(t, "Pole", 0, 0, 0, dia, topY - baseY, "D_Galvanized");
            Cyl(t, "Foot", 0, 0, 0, dia * 2.0f, 0.06f, "Kit_Trim_Dark");
        }

        private static void Bench(Transform g, string name, float x, float z, float y, float yaw, float w)
        {
            Transform t = Group(g, name, x, y, z, yaw); // seat faces local +Z, back at local -Z
            Box(t, "Seat", 0, 0.46f, 0, w, 0.055f, 0.42f, "Kit_Wood_Dark", true);
            Box(t, "SeatFront", 0, 0.46f, 0.175f, w, 0.08f, 0.07f, "Kit_Trim_Dark");
            Box(t, "BackLo", 0, 0.62f, -0.205f, w, 0.12f, 0.045f, "Kit_Wood_Dark", true);
            Box(t, "BackHi", 0, 0.78f, -0.215f, w, 0.11f, 0.04f, "Kit_Wood_Dark");
            foreach (float sx in new[] { -1f, 1f })
            {
                float bx = sx * (w * 0.5f - 0.10f);
                Box(t, "Leg", bx, 0.22f, 0.02f, 0.07f, 0.44f, 0.38f, "Kit_Trim_Dark");
                Box(t, "BackPost", bx, 0.63f, -0.205f, 0.06f, 0.54f, 0.05f, "Kit_Trim_Dark");
            }
        }

        private static void TrashCan(Transform g, string name, float x, float z, float y, bool col, string bodyMat)
        {
            Transform t = Group(g, name, x, y, z);
            Cyl(t, "Body", 0, 0.05f, 0, 0.56f, 0.80f, bodyMat, col);
            Cyl(t, "Rib", 0, 0.42f, 0, 0.585f, 0.035f, "Kit_Trim_Dark");
            Cyl(t, "Lid", 0, 0.85f, 0, 0.64f, 0.07f, "Kit_Trim_Dark");
            Ball(t, "LidDome", 0, 0.91f, 0, 0.46f, 0.14f, 0.46f, "Kit_Trim_Dark");
        }

        private static void Dumpster(Transform g, string name, float x, float z, float y, float yaw, float w, float d, float h, bool open)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Body", 0, 0.10f + h * 0.5f, 0, w, h, d, "D_Dumpster", true);
            Box(t, "Rim", 0, 0.10f + h + 0.02f, d * 0.5f, w + 0.06f, 0.07f, 0.06f, "Kit_Trim_Dark");
            Box(t, "Stripe", 0, 0.10f + h * 0.72f, d * 0.5f + 0.008f, w * 0.46f, 0.12f, 0.016f, "D_Paint_White");
            float lidY = 0.10f + h + 0.055f;
            if (open)
            {
                for (int i = 0; i < 2; i++)
                {
                    float cx = (i == 0 ? -1f : 1f) * (w * 0.25f);
                    Box(t, "Lid" + i, cx, lidY + 0.4415f * d, -0.2655f * d, w * 0.5f - 0.03f, 0.05f, d + 0.04f, "Kit_Trim_Dark", false, -62f);
                }
                Ball(t, "PeekBag", -w * 0.16f, 0.10f + h + 0.07f, 0.05f, 0.44f, 0.36f, 0.42f, "D_TrashBag");
            }
            else
            {
                Box(t, "LidL", -w * 0.25f, lidY, 0, w * 0.5f - 0.02f, 0.05f, d + 0.02f, "Kit_Trim_Dark");
                Box(t, "LidR", w * 0.25f, lidY, 0, w * 0.5f - 0.02f, 0.05f, d + 0.02f, "Kit_Trim_Dark");
            }
        }

        private static void TrashBag(Transform g, string name, float x, float z, float y, float s, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Ball(t, "Body", 0, 0.21f * s, 0, 0.52f * s, 0.44f * s, 0.50f * s, "D_TrashBag");
            Ball(t, "Knot", 0.03f * s, 0.45f * s, 0, 0.13f * s, 0.11f * s, 0.13f * s, "D_TrashBag");
        }

        private static void Pallet(Transform g, string name, float x, float z, float y, float yaw, int boxes, int seed)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "RunnerA", -0.40f, 0.04f, 0, 0.09f, 0.08f, 1.0f, "Kit_Wood_Dark");
            Box(t, "RunnerB", 0.40f, 0.04f, 0, 0.09f, 0.08f, 1.0f, "Kit_Wood_Dark");
            for (int i = 0; i < 4; i++) Box(t, "Deck" + i, -0.42f + i * 0.28f, 0.095f, 0, 0.16f, 0.03f, 1.0f, "Kit_Wood_Dark");
            float top = 0.11f;
            var rnd = new System.Random(seed * 131 + 7);
            float[,] pos = { { -0.25f, -0.20f, 0.46f, 0.40f, 0.44f }, { 0.24f, 0.14f, 0.42f, 0.34f, 0.40f } };
            for (int i = 0; i < boxes && i < 2; i++)
            {
                float jy = ((float)rnd.NextDouble() - 0.5f) * 18f;
                Box(t, "Carton" + i, pos[i, 0], top + pos[i, 3] * 0.5f, pos[i, 1], pos[i, 2], pos[i, 3], pos[i, 4], i % 2 == 0 ? "M_Furniture_Cardboard" : "D_Cardboard_Dark", false, 0, jy, 0);
            }
        }

        private static void LeaningPallet(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw); // wall at local z = 0, leaning out toward +Z
            Box(t, "Board", 0, 0.52f, 0.22f, 1.0f, 1.10f, 0.06f, "Kit_Wood_Dark", false, -20f);
            Box(t, "SlatA", -0.24f, 0.53f, 0.252f, 0.20f, 1.04f, 0.025f, "D_Wood_Pale", false, -20f);
            Box(t, "SlatB", 0.24f, 0.53f, 0.252f, 0.20f, 1.04f, 0.025f, "D_Wood_Pale", false, -20f);
        }

        private static void TireStack(Transform g, string name, float x, float z, float y, float yaw, int count)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            for (int i = 0; i < count; i++) Cyl(t, "Tire" + i, ((i % 2 == 0) ? 0.03f : -0.03f), i * 0.225f, 0, 0.68f, 0.215f, "D_Tire");
        }

        private static void OilDrum(Transform g, string name, float x, float z, float y, float yaw, string bodyMat, bool tipped)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            if (tipped) t.rotation = Quaternion.Euler(0f, yaw, 90f);
            Cyl(t, "Body", 0, 0, 0, 0.58f, 0.88f, bodyMat);
            Cyl(t, "Hoop", 0, 0.42f, 0, 0.60f, 0.05f, "Kit_Trim_Dark");
            Cyl(t, "Top", 0, 0.875f, 0, 0.52f, 0.03f, "Kit_Trim_Dark");
        }

        private static void BeerCrate(Transform g, string name, float x, float z, float y, float yaw, string mat, bool full)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Box", 0, 0.14f, 0, 0.48f, 0.28f, 0.34f, mat);
            Box(t, "Inner", 0, 0.272f, 0, 0.42f, 0.02f, 0.28f, "Kit_Trim_Dark", false, 0, 0, 0, false);
            Box(t, "Band", 0, 0.14f, 0.172f, 0.30f, 0.09f, 0.012f, "D_Paint_White", false, 0, 0, 0, false);
            if (full)
            {
                Cyl(t, "NeckA", -0.13f, 0.27f, 0f, 0.06f, 0.10f, "M_Bottle_Amber");
                Cyl(t, "NeckB", 0.13f, 0.27f, 0f, 0.06f, 0.10f, "Kit_Glass_Dark");
            }
        }

        private static void Keg(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Body", 0, 0, 0, 0.56f, 0.78f, "Kit_Metal_Rust");
            Cyl(t, "Hoop", 0, 0.58f, 0, 0.585f, 0.05f, "Kit_Trim_Dark");
        }

        private static void CardboardStack(Transform g, string name, float x, float z, float y, float yaw, int count, int seed)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            var rnd = new System.Random(seed * 977 + 13);
            float[] colH = { 0f, 0f };
            for (int i = 0; i < count; i++)
            {
                int c = i % 2;
                float bx = (c == 0 ? -0.25f : 0.26f) + ((float)rnd.NextDouble() - 0.5f) * 0.05f;
                float h = 0.30f + (float)rnd.NextDouble() * 0.16f;
                float w = 0.44f + (float)rnd.NextDouble() * 0.08f;
                float d = 0.40f + (float)rnd.NextDouble() * 0.06f;
                float bz = ((float)rnd.NextDouble() - 0.5f) * 0.08f;
                float jy = ((float)rnd.NextDouble() - 0.5f) * 18f;
                Box(t, "Box" + i, bx, colH[c] + h * 0.5f, bz, w, h, d, i % 3 == 2 ? "D_Cardboard_Dark" : "M_Furniture_Cardboard", false, 0f, jy, 0f);
                colH[c] += h;
            }
        }

        private static void WeedTuft(Transform g, float x, float z, float y, float s, int seed)
        {
            Transform t = Group(g, "Weeds", x, y, z, seed * 37f);
            var rnd = new System.Random(seed * 613 + 5);
            for (int i = 0; i < 2; i++)
            {
                float a = i * 90f + (float)rnd.NextDouble() * 40f + seed * 13f;
                float h = (0.22f + (float)rnd.NextDouble() * 0.16f) * s;
                float lean = 12f + (float)rnd.NextDouble() * 14f;
                float rx = Mathf.Cos(a * Mathf.Deg2Rad) * lean, rz = Mathf.Sin(a * Mathf.Deg2Rad) * lean;
                Box(t, "Blade" + i, Mathf.Sin(a * Mathf.Deg2Rad) * 0.05f, h * 0.46f, Mathf.Cos(a * Mathf.Deg2Rad) * 0.05f, 0.10f * s, h, 0.03f, i == 0 ? "D_Weed" : "D_Weed_Dry", false, rx, 0, rz);
            }
        }

        private static void Shrub(Transform t, string name, float y, float s, int seed, bool flowers)
        {
            var rnd = new System.Random(seed * 541 + 3);
            Ball(t, name + "_A", 0, y + 0.20f * s, 0, 0.50f * s, 0.42f * s, 0.48f * s, "D_Bush");
            Ball(t, name + "_B", 0.18f * s, y + 0.14f * s, 0.06f * s, 0.40f * s, 0.34f * s, 0.38f * s, "D_Bush_Dry");
            if (flowers) for (int i = 0; i < 2; i++) Ball(t, name + "_F" + i, ((float)rnd.NextDouble() - 0.5f) * 0.26f * s, y + (0.27f + (float)rnd.NextDouble() * 0.08f) * s, ((float)rnd.NextDouble() - 0.5f) * 0.22f * s, 0.09f, 0.08f, 0.09f, i == 0 ? "D_Flower_Red" : "D_Flower_Yellow");
        }

        private static void PlanterBox(Transform g, string name, float x, float z, float y, float yaw, float w, float d, float h, int seed, bool flowers)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Box", 0, h * 0.5f, 0, w, h, d, "D_Cinder", true);
            Box(t, "Rim", 0, h - 0.03f, 0, w + 0.08f, 0.07f, d + 0.08f, "Kit_Concrete_Sidewalk");
            Shrub(t, name + "_Shrub", h + 0.02f, Mathf.Min(1.25f, d * 1.55f), seed, flowers);
        }

        // Wave 3: street tree = instance of the Phase-2 hero Heartland tree model (same call sites as before).
        // Falls back to the old 3-sphere primitive tree only if the model / hero materials are missing.
        private static void Tree(Transform g, string name, float x, float z, float y, float s, int seed)
        {
            _treeOld++;
            if (HeroTree(g, name, x, z, y, s, seed)) { _treeNew++; return; }
            PrimitiveTree(g, name, x, z, y, s, seed);
        }

        private static void PrimitiveTree(Transform g, string name, float x, float z, float y, float s, int seed)
        {
            Transform t = Group(g, name, x, y, z, seed * 23f);
            Cyl(t, "Trunk", 0, 0, 0, 0.17f * s, 1.95f * s, "Kit_Wood_Dark", true);
            Ball(t, "CrownA", 0.05f, 2.25f * s, 0.02f, 1.30f, 1.05f, 1.20f, "D_Bush");
            Ball(t, "CrownB", 0.42f, 2.02f * s, -0.22f, 0.95f, 0.82f, 0.92f, "D_Bush_Dry");
            Ball(t, "CrownC", -0.36f, 2.12f * s, 0.22f, 0.88f, 0.78f, 0.86f, "D_Bush");
        }

        private static void EnsureTreeAssets()
        {
            if (_treeAsset == null) _treeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroTreePath);
            if (_treeMats == null)
            {
                _treeMats = new Material[TreeSlotNames.Length];
                for (int i = 0; i < TreeSlotNames.Length; i++)
                    _treeMats[i] = AssetDatabase.LoadAssetAtPath<Material>(HeroMatDir + "/" + TreeSlotNames[i] + ".mat");
            }
        }

        // Slot index (0 Bark, 1 CanopyMain, 2 CanopyAlt) for renderer mr submesh k: by the renderer's group-name suffix
        // (Prop_Hero_HeartlandTree_M_Tree_*), else by the material already on that slot, else by submesh index.
        private static int TreeSlotFor(MeshRenderer mr, int k, Material[] cur)
        {
            string rn = mr.gameObject.name;
            for (int i = 0; i < TreeSlotNames.Length; i++)
                if (rn.EndsWith("_" + TreeSlotNames[i], System.StringComparison.Ordinal) || rn == TreeSlotNames[i]) return i;
            Material cm = (cur != null && k < cur.Length) ? cur[k] : null;
            if (cm != null)
                for (int i = 0; i < TreeSlotNames.Length; i++)
                    if (cm.name == TreeSlotNames[i] || cm.name.EndsWith("_" + TreeSlotNames[i], System.StringComparison.Ordinal)) return i;
            _treeFallbackSlots++;
            return Mathf.Clamp(k, 0, TreeSlotNames.Length - 1);
        }

        private static bool HeroTree(Transform g, string name, float x, float z, float y, float s, int seed)
        {
            EnsureTreeAssets();
            if (_treeAsset == null || _treeMats == null || _treeMats[0] == null || _treeMats[1] == null || _treeMats[2] == null)
            {
                Debug.LogWarning("[CityDressing] hero tree asset/materials missing (" + HeroTreePath + " / " + HeroMatDir + "/M_Tree_*.mat) - using the primitive tree for " + name);
                return false;
            }
            float sc = s * HeroTreeScale;
            GameObject inst = Object.Instantiate(_treeAsset);
            inst.name = name;
            inst.transform.SetParent(g, false);
            inst.transform.position = new Vector3(x, y, z);
            inst.transform.rotation = Quaternion.Euler(0f, seed * 23f, 0f);
            inst.transform.localScale = Vector3.one * sc;
            // the hero model carries no colliders; drop any the importer might add and use one trunk capsule on the root
            Collider[] stray = inst.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < stray.Length; i++) Object.DestroyImmediate(stray[i]);
            MeshRenderer[] mrs = inst.GetComponentsInChildren<MeshRenderer>(true);
            Bounds bb = new Bounds(new Vector3(x, y, z), Vector3.zero);
            bool hasBb = false;
            int[] use = new int[3];
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                Material[] cur = mr.sharedMaterials;
                int n = Mathf.Max(1, cur != null ? cur.Length : 1);
                Material[] assign = new Material[n];
                for (int k = 0; k < n; k++)
                {
                    int idx = TreeSlotFor(mr, k, cur);
                    assign[k] = _treeMats[idx];
                    use[idx]++;
                }
                mr.sharedMaterials = assign;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                if (!hasBb) { bb = mr.bounds; hasBb = true; } else bb.Encapsulate(mr.bounds);
                _treeRenderers++;
            }
            if (mrs.Length == 0 || use[0] == 0 || use[1] == 0 || use[2] == 0)
                Debug.LogWarning("[CityDressing] hero tree " + name + ": unexpected material slots (renderers " + mrs.Length + ", Bark " + use[0] + ", CanopyMain " + use[1] + ", CanopyAlt " + use[2] + ")");
            // static like the hero perimeter trees (HeroVisualBuilder.HeroStaticFlags = 69)
            Transform[] all = inst.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].gameObject.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, TreeStaticFlags);
            }
            // trunk collider (replaces the old primitive CapsuleCollider: old dia 0.17*s x 1.95*s tall; hero trunk r 0.34*sc)
            CapsuleCollider cc = inst.AddComponent<CapsuleCollider>();
            cc.direction = 1;
            cc.radius = 0.30f;
            cc.height = 3.2f;
            cc.center = new Vector3(0f, 1.6f, 0f);
            cc.isTrigger = false;
            _colliders.Add(new Bounds(new Vector3(x, y + 1.6f * sc, z), new Vector3(0.60f * sc, 3.2f * sc, 0.60f * sc)));
            if (hasBb) _parts.Add(bb);
            _treeMatSummary += name + ": " + mrs.Length + "r/B" + use[0] + "M" + use[1] + "A" + use[2] + " ";
            Debug.Log("[CityDressing] hero tree " + name + " at (" + x.ToString("F2", CultureInfo.InvariantCulture) + ", " + z.ToString("F2", CultureInfo.InvariantCulture)
                + ") scale " + sc.ToString("F3", CultureInfo.InvariantCulture) + ": " + mrs.Length + " renderers, slots Bark " + use[0] + " / CanopyMain " + use[1] + " / CanopyAlt " + use[2]
                + ", bounds " + bb.size.ToString("F2", CultureInfo.InvariantCulture));
            return true;
        }

        private static void GardenPots(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            float[] px = { -0.36f, 0.0f, 0.38f }; float[] ph = { 0.30f, 0.40f, 0.28f };
            for (int i = 0; i < 3; i++)
            {
                Cyl(t, "Pot" + i, px[i], 0, 0, 0.30f, ph[i], "D_Ceramic");
                Ball(t, "Leaf" + i, px[i], ph[i] + 0.20f + (i == 1 ? 0.08f : 0f), 0, 0.36f, 0.34f, 0.36f, "D_Bush");
                Ball(t, "Bloom" + i, px[i] + 0.06f, ph[i] + 0.33f + (i == 1 ? 0.08f : 0f), 0.05f, 0.10f, 0.09f, 0.10f, i == 1 ? "D_Flower_Yellow" : "D_Flower_Red");
            }
        }

        private static void Chair(Transform t, float x, float z, float yaw)
        {
            Transform c = Group(t, "Chair", x, 0, z, yaw);
            Box(c, "Seat", 0, 0.45f, 0, 0.42f, 0.05f, 0.42f, "Kit_Metal_Rust");
            Box(c, "Back", 0, 0.72f, -0.19f, 0.42f, 0.42f, 0.045f, "Kit_Metal_Rust");
            Box(c, "Post", 0, 0.38f, 0, 0.07f, 0.76f, 0.38f, "Kit_Trim_Dark");
        }

        private static void CafeSet(Transform g, string name, float x, float z, float y, float yaw, string canopyMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Top", 0, 0.73f, 0, 0.86f, 0.045f, "Kit_Wood_Dark");
            Cyl(t, "Post", 0, 0.04f, 0, 0.07f, 0.69f, "Kit_Trim_Dark");
            Cyl(t, "Base", 0, 0, 0, 0.52f, 0.04f, "Kit_Trim_Dark");
            Cyl(t, "UmbrellaPole", 0, 0.775f, 0, 0.04f, 1.72f, "D_Galvanized");
            Cyl(t, "CanopyLo", 0, 2.05f, 0, 2.10f, 0.16f, canopyMat);
            Cyl(t, "CanopyTop", 0, 2.21f, 0, 1.20f, 0.16f, "D_Awning_Cream");
            Chair(t, 0.72f, 0.05f, -90f);
            Chair(t, -0.72f, -0.05f, 90f);
        }

        private static void StringLights(Transform g, string name, float x0, float z0, float y0, float x1, float z1, float y1, float sag, int bulbs, string bulbMat)
        {
            Transform t = Group(g, name, 0, 0, 0, 0);
            const int segs = 4;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector3 p = new Vector3(Mathf.Lerp(x0, x1, u), Mathf.Lerp(y0, y1, u) - sag * 4f * u * (1f - u), Mathf.Lerp(z0, z1, u));
                if (i > 0) Tube(t, name + "_Wire" + i, prev, p, 0.028f, "Kit_Trim_Dark", false, false);
                prev = p;
            }
            for (int i = 0; i < bulbs; i++)
            {
                float u = (i + 0.5f) / bulbs;
                float bx = Mathf.Lerp(x0, x1, u), bz = Mathf.Lerp(z0, z1, u), by = Mathf.Lerp(y0, y1, u) - sag * 4f * u * (1f - u);
                Ball(t, name + "_Bulb" + i, bx, by - 0.075f, bz, 0.10f, 0.12f, 0.10f, bulbMat);
            }
        }

        // ---- facade (wall plane = local z 0, outward = local +Z, local x = along the wall) ----
        private static void Awning(Transform g, string name, float cx, float yTop, float wallZ, float yaw, float width, float depth, float drop, string matA, string matB, int stripes)
        {
            Transform t = Group(g, name, cx, 0, wallZ, yaw);
            float ang = Mathf.Atan2(drop, depth) * Mathf.Rad2Deg;
            float len = Mathf.Sqrt(depth * depth + drop * drop);
            float sw = width / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float sx = -width * 0.5f + sw * (i + 0.5f);
                Box(t, "Stripe" + i, sx, yTop - drop * 0.5f, depth * 0.5f, sw, 0.04f, len, i % 2 == 0 ? matA : matB, false, ang);
            }
            Box(t, "Valance", 0, yTop - drop - 0.085f, depth, width, 0.17f, 0.035f, matA);
            // depth pass: visible rafters under the canopy (2-4 by width), front edge bar, wall ledger, end trims, 2 diagonal braces
            float nrmY = -Mathf.Cos(ang * Mathf.Deg2Rad) * 0.058f, nrmZ = -Mathf.Sin(ang * Mathf.Deg2Rad) * 0.058f;
            float cyR = yTop - drop * 0.5f + nrmY, czR = depth * 0.5f + nrmZ;
            float[] rx = width >= 6f ? new[] { -width * 0.5f + 0.30f, -width * 0.16f, width * 0.16f, width * 0.5f - 0.30f }
                       : width >= 2.4f ? new[] { -width * 0.34f, 0f, width * 0.34f }
                       : new[] { -width * 0.30f, width * 0.30f };
            for (int i = 0; i < rx.Length; i++)
                Box(t, "Rafter" + i, rx[i], cyR, czR, 0.055f, 0.075f, len + 0.02f, "Kit_Wood_Dark", false, ang);
            Box(t, "EdgeBar", 0f, yTop - drop - 0.028f, depth - 0.035f, width, 0.055f, 0.055f, "Kit_Wood_Dark", false);
            Box(t, "Ledger", 0f, yTop + 0.012f, 0.032f, width + 0.10f, 0.11f, 0.064f, "Kit_Wood_Dark");
            for (int s = 0; s < 2; s++)
            {
                float ex = s == 0 ? -(width * 0.5f + 0.005f) : (width * 0.5f + 0.005f);
                Box(t, "EndTrim" + s, ex, cyR + 0.004f, czR, 0.045f, 0.105f, len + 0.02f, "Kit_Wood_Dark", false, ang);
                float bx = s == 0 ? -(width * 0.5f - 0.14f) : (width * 0.5f - 0.14f);
                Tube(t, "Brace" + s, new Vector3(bx, yTop - 0.56f, 0.045f), new Vector3(bx, yTop - drop - 0.035f, depth - 0.08f), 0.05f, "Kit_Wood_Dark", false, true);
            }
        }

        private static void WallAC(Transform g, string name, float x, float y, float wallZ, float yaw)
        {
            Transform t = Group(g, name, x, y, wallZ, yaw);
            Box(t, "Body", 0, 0.21f, 0.19f, 0.70f, 0.42f, 0.36f, "D_Galvanized");
            Box(t, "Grille", 0, 0.21f, 0.376f, 0.58f, 0.30f, 0.018f, "Kit_Trim_Dark");
        }

        private static void Downpipe(Transform g, string name, float x, float wallZ, float y0, float y1, float yaw = 0f)
        {
            Transform t = Group(g, name, x, 0, wallZ, yaw);
            Cyl(t, "Pipe", 0, y0, 0.075f, 0.095f, y1 - y0, "Kit_Trim_Dark");
            Box(t, "Elbow", 0, y0 + 0.08f, 0.13f, 0.10f, 0.10f, 0.16f, "Kit_Trim_Dark");
            Box(t, "Clamp", 0, y0 + (y1 - y0) * 0.35f, 0.07f, 0.16f, 0.05f, 0.10f, "Kit_Trim_Dark");
        }

        private static void WallConduit(Transform g, string name, float x, float y, float wallZ, float yaw, float len)
        {
            Transform t = Group(g, name, x, 0, wallZ, yaw);
            Box(t, "Run", 0, y, 0.04f, len, 0.06f, 0.06f, "Kit_Trim_Dark");
            Box(t, "ClipA", -len * 0.3f, y, 0.035f, 0.06f, 0.10f, 0.095f, "Kit_Metal_Rust");
            Box(t, "ClipB", len * 0.3f, y, 0.035f, 0.06f, 0.10f, 0.095f, "Kit_Metal_Rust");
        }

        private static void BladeSign(Transform g, string name, float x, float yMid, float wallZ, float yaw, float proj, float height, string accentMat, string neonMat)
        {
            Transform t = Group(g, name, x, 0, wallZ, yaw);
            Box(t, "Arm", 0, yMid + height * 0.5f - 0.04f, proj * 0.5f, 0.05f, 0.05f, proj, "Kit_Trim_Dark");
            Box(t, "Panel", 0, yMid, proj * 0.5f + 0.10f, 0.07f, height, proj * 0.78f, accentMat);
            Box(t, "NeonL", -0.046f, yMid, proj * 0.5f + 0.10f, 0.02f, height - 0.18f, proj * 0.56f, neonMat);
            Box(t, "NeonR", 0.046f, yMid, proj * 0.5f + 0.10f, 0.02f, height - 0.18f, proj * 0.56f, neonMat);
        }

        private static void SandwichBoard(Transform g, string name, float x, float z, float y, float yaw, float w, string boardMat, string headerMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "PanelA", 0, 0.51f, 0.115f, w, 1.04f, 0.04f, "Kit_Wood_Dark", false, 13f);
            Box(t, "PanelB", 0, 0.51f, -0.115f, w, 1.04f, 0.04f, "Kit_Wood_Dark", false, -13f);
            Box(t, "BoardA", 0, 0.56f, 0.158f, w - 0.14f, 0.70f, 0.022f, boardMat, false, 13f);
            Box(t, "HeaderA", 0, 0.965f, 0.118f, w - 0.06f, 0.11f, 0.03f, headerMat, false, 13f);
            for (int i = 0; i < 2; i++)
            {
                float ly = 0.70f - i * 0.17f;
                float lz = 0.115f + (ly - 0.51f) * Mathf.Tan(13f * Mathf.Deg2Rad) + 0.026f;
                Box(t, "Line" + i, 0, ly, lz, (w - 0.26f) * (i == 0 ? 0.86f : 0.62f), 0.04f, 0.012f, "D_Paint_White", false, 13f, 0, 0, false);
            }
            Box(t, "Hinge", 0, 1.03f, 0, 0.10f, 0.05f, 0.12f, "Kit_Trim_Dark");
        }

        private static void Graffiti(Transform g, string name, float x, float wallZ, float yaw, float yBase, float w, float h, int seed)
        {
            Transform t = Group(g, name, x, 0, wallZ, yaw);
            var rnd = new System.Random(seed * 733 + 17);
            string[] cols = { "D_Graffiti_Teal", "D_Graffiti_Pink", "D_Graffiti_Yellow", "D_Graffiti_Purple" };
            string c1 = cols[rnd.Next(4)], c2 = cols[(rnd.Next(3) + 1) % 4];
            string c3 = rnd.Next(2) == 0 ? "D_Paint_White" : "Kit_Trim_Dark";
            Box(t, "Roll", 0, yBase + h * 0.56f, 0.012f, w, h * 0.58f, 0.024f, c1);
            Box(t, "Roll2", w * 0.16f, yBase + h * 0.27f, 0.014f, w * 0.62f, h * 0.30f, 0.028f, c2);
            Box(t, "Bar", -w * 0.08f, yBase + h * 0.62f, 0.030f, 0.12f, h * 0.40f, 0.024f, c3, false, 0, 0, 58f);
            Box(t, "Under", 0, yBase + h * 0.08f, 0.030f, w * 0.74f, 0.06f, 0.026f, c3);
        }

        private static void FireEscape(Transform g, string name, float x, float wallZ, float yaw, float landingY, float ladderBottom)
        {
            Transform t = Group(g, name, x, 0, wallZ, yaw); // wall at local z 0, outward +Z
            float lh = landingY - ladderBottom;
            Box(t, "LadderRailL", -0.23f, ladderBottom + lh * 0.5f, 0.12f, 0.045f, lh, 0.045f, "D_Galvanized");
            Box(t, "LadderRailR", 0.23f, ladderBottom + lh * 0.5f, 0.12f, 0.045f, lh, 0.045f, "D_Galvanized");
            const int rungs = 4;
            for (int i = 0; i < rungs; i++) Box(t, "Rung" + i, 0, ladderBottom + (i + 0.5f) * lh / rungs, 0.12f, 0.50f, 0.035f, 0.035f, "D_Galvanized");
            Box(t, "Landing", 0, landingY, 0.50f, 1.56f, 0.05f, 0.90f, "Kit_Trim_Dark");
            Box(t, "RailTop", 0, landingY + 0.95f, 0.92f, 1.56f, 0.045f, 0.045f, "D_Galvanized");
            Box(t, "PostL", -0.76f, landingY + 0.475f, 0.92f, 0.045f, 0.95f, 0.045f, "D_Galvanized");
            Box(t, "PostR", 0.76f, landingY + 0.475f, 0.92f, 0.045f, 0.95f, 0.045f, "D_Galvanized");
            Box(t, "PostM", 0f, landingY + 0.475f, 0.92f, 0.045f, 0.95f, 0.045f, "D_Galvanized");
            Box(t, "SideRail", 0.775f, landingY + 0.95f, 0.48f, 0.045f, 0.045f, 0.88f, "D_Galvanized");
            Box(t, "SideRailL", -0.775f, landingY + 0.95f, 0.48f, 0.045f, 0.045f, 0.88f, "D_Galvanized");
        }

        private static void RooftopVent(Transform g, string name, float x, float z, float y, float s)
        {
            Transform t = Group(g, name, x, y, z, 0f);
            Box(t, "Curb", 0, 0.12f * s, 0, 0.78f * s, 0.24f * s, 0.78f * s, "Kit_Wall_Concrete");
            Box(t, "Stack", 0, 0.42f * s, 0, 0.60f * s, 0.40f * s, 0.60f * s, "Kit_Metal_Rust");
            Cyl(t, "Cap", 0, 0.62f * s, 0, 1.0f * s, 0.08f * s, "Kit_Trim_Dark");
        }

        private static void Chimney(Transform g, string name, float x, float z, float y, float w, float h, string brickMat)
        {
            Transform t = Group(g, name, x, y, z, 0f);
            Box(t, "Stack", 0, h * 0.5f, 0, w, h, w * 0.85f, brickMat);
            Box(t, "Cap", 0, h + 0.04f, 0, w + 0.16f, 0.09f, w * 0.85f + 0.16f, "Kit_Trim_Dark");
            Cyl(t, "Pot", 0, h + 0.08f, 0, w * 0.36f, 0.26f, "D_Ceramic");
        }

        private static void RoofHVAC(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Curb", 0, 0.08f, 0, 2.30f, 0.16f, 1.40f, "Kit_Trim_Dark");
            Box(t, "Unit", 0, 0.62f, 0, 2.14f, 0.92f, 1.24f, "D_Galvanized");
            Cyl(t, "FanA", -0.52f, 1.08f, 0, 0.72f, 0.05f, "Kit_Trim_Dark");
            Cyl(t, "FanB", 0.52f, 1.08f, 0, 0.72f, 0.05f, "Kit_Trim_Dark");
            Box(t, "Louver", 0, 0.50f, 0.628f, 1.80f, 0.34f, 0.02f, "Kit_Trim_Dark");
        }

        private static void RoofWaterTank(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z, 0f);
            foreach (float sx in new[] { -0.58f, 0.58f })
                foreach (float sz in new[] { -0.58f, 0.58f })
                    Box(t, "Leg", sx, 0.58f, sz, 0.10f, 1.16f, 0.10f, "Kit_Trim_Dark");
            Box(t, "Deck", 0, 1.16f, 0, 1.55f, 0.08f, 1.55f, "Kit_Trim_Dark");
            Cyl(t, "Tank", 0, 1.20f, 0, 1.90f, 1.80f, "Kit_Wood_Dark");
            Cyl(t, "Hoop", 0, 1.86f, 0, 1.94f, 0.06f, "Kit_Trim_Dark");
            Cyl(t, "RoofLo", 0, 3.00f, 0, 2.02f, 0.14f, "Kit_Trim_Dark");
            Cyl(t, "RoofMid", 0, 3.14f, 0, 1.45f, 0.14f, "Kit_Trim_Dark");
            Cyl(t, "RoofTop", 0, 3.28f, 0, 0.80f, 0.14f, "Kit_Trim_Dark");
        }

        private static void Antenna(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z, 0f);
            Cyl(t, "Mast", 0, 0, 0, 0.045f, 2.2f, "D_Galvanized");
            Box(t, "ElementA", 0, 1.96f, 0, 0.03f, 0.03f, 1.0f, "D_Galvanized");
            Box(t, "ElementB", 0, 1.62f, 0, 0.03f, 0.03f, 0.8f, "D_Galvanized");
            Box(t, "ElementC", 0, 1.30f, 0, 0.03f, 0.03f, 0.6f, "D_Galvanized");
        }

        private static void PowerPole(Transform g, string name, float x, float z, float y)
        {
            Transform t = Group(g, name, x, y, z, 0f);
            Cyl(t, "Pole", 0, 0, 0, 0.25f, 8.2f, "Kit_Wood_Dark");
            Box(t, "CrossArm", 0, 7.25f, 0, 0.11f, 0.13f, 2.0f, "Kit_Wood_Dark");
            Tube(t, "Brace", new Vector3(0, 6.4f, 0), new Vector3(0, 7.19f, 0.82f), 0.045f, "Kit_Trim_Dark", false, true);
        }

        private static void FenceRun(Transform g, string name, float x0, float z0, float x1, float z1, float y, float h, int bays)
        {
            Transform t = Group(g, name, 0, 0, 0, 0f);
            for (int i = 0; i <= bays; i++)
            {
                float u = i / (float)bays;
                Cyl(t, "Post" + i, x0 + (x1 - x0) * u, y, z0 + (z1 - z0) * u, 0.08f, h + 0.10f, "D_Galvanized");
            }
            Tube(t, "RailTop", new Vector3(x0, y + h, z0), new Vector3(x1, y + h, z1), 0.055f, "D_Galvanized", false, true);
            Tube(t, "RailMid", new Vector3(x0, y + h * 0.52f, z0), new Vector3(x1, y + h * 0.52f, z1), 0.04f, "D_Galvanized", false, true);
            Tube(t, "Brace", new Vector3(x0, y + 0.12f, z0), new Vector3(x0 + (x1 - x0) / bays * 0.7f, y + h * 0.52f, z0 + (z1 - z0) / bays * 0.7f), 0.035f, "D_Galvanized", false, true);
        }

        // ---- big props ----
        private static void PickupTruck(Transform g, string name, float x, float z, float y, float yaw, string bodyMat)
        {
            Transform t = Group(g, name, x, y, z, yaw); // local +X = front
            Box(t, "Body", 0.02f, 0.73f, 0, 4.46f, 0.44f, 1.76f, bodyMat, true);
            Box(t, "Hood", 1.52f, 0.98f, 0, 1.34f, 0.10f, 1.68f, bodyMat);
            Box(t, "Cab", 0.32f, 1.20f, 0, 1.56f, 0.52f, 1.66f, bodyMat, true);
            Box(t, "Roof", 0.32f, 1.49f, 0, 1.36f, 0.06f, 1.56f, bodyMat);
            Box(t, "GlassBand", 0.32f, 1.26f, 0, 1.18f, 0.30f, 1.69f, "D_Glass_Auto");
            Box(t, "Windshield", 1.13f, 1.22f, 0, 0.04f, 0.48f, 1.46f, "D_Glass_Auto", false, 0, 0, 20f);
            Box(t, "BedFloor", -1.32f, 0.96f, 0, 1.48f, 0.05f, 1.58f, "Kit_Trim_Dark");
            Box(t, "BedSideL", -1.32f, 1.07f, 0.825f, 1.52f, 0.24f, 0.09f, bodyMat);
            Box(t, "BedSideR", -1.32f, 1.07f, -0.825f, 1.52f, 0.24f, 0.09f, bodyMat);
            Box(t, "Tailgate", -2.09f, 1.07f, 0, 0.08f, 0.26f, 1.72f, bodyMat);
            Box(t, "BedCargo", -1.38f, 1.17f, 0.08f, 0.9f, 0.34f, 0.92f, "D_Tarp");
            foreach (float wx in new[] { 1.48f, -1.38f })
                foreach (float wz in new[] { 0.86f, -0.86f })
                    CylC(t, "Wheel", wx, 0.37f, wz, 0.74f, 0.26f, "D_Tire", 90f, 0f, 0f);
            Box(t, "BumperF", 2.32f, 0.52f, 0, 0.12f, 0.16f, 1.82f, "D_Chrome");
            Box(t, "BumperR", -2.32f, 0.52f, 0, 0.12f, 0.16f, 1.82f, "D_Chrome");
            Box(t, "Grille", 2.26f, 0.82f, 0, 0.05f, 0.22f, 1.0f, "Kit_Trim_Dark");
            Box(t, "HeadL", 2.25f, 0.82f, 0.66f, 0.05f, 0.14f, 0.26f, "D_Headlight", false, 0, 0, 0, false);
            Box(t, "HeadR", 2.25f, 0.82f, -0.66f, 0.05f, 0.14f, 0.26f, "D_Headlight", false, 0, 0, 0, false);
        }

        private static void PhoneBooth(Transform g, string name, float x, float z, float y, float yaw, string signMat)
        {
            Transform t = Group(g, name, x, y, z, yaw); // entrance faces local +Z
            foreach (float sx in new[] { -0.425f, 0.425f })
                foreach (float sz in new[] { -0.425f, 0.425f })
                    Box(t, "Post", sx, 1.07f, sz, 0.07f, 2.10f, 0.07f, "Kit_Trim_Dark");
            Box(t, "KickB", 0, 0.52f, -0.425f, 0.80f, 0.86f, 0.045f, "D_Mailbox_Blue", true);
            Box(t, "KickL", -0.425f, 0.52f, 0, 0.045f, 0.86f, 0.80f, "D_Mailbox_Blue", true);
            Box(t, "KickR", 0.425f, 0.52f, 0, 0.045f, 0.86f, 0.80f, "D_Mailbox_Blue", true);
            Box(t, "GlassB", 0, 1.58f, -0.425f, 0.76f, 1.10f, 0.035f, "Kit_Glass_Dark", true);
            Box(t, "GlassL", -0.425f, 1.58f, 0, 0.035f, 1.10f, 0.76f, "Kit_Glass_Dark", true);
            Box(t, "GlassR", 0.425f, 1.58f, 0, 0.035f, 1.10f, 0.76f, "Kit_Glass_Dark", true);
            Box(t, "Header", 0, 2.15f, 0, 0.92f, 0.18f, 0.92f, "Kit_Trim_Dark");
            Box(t, "Sign", 0, 2.15f, 0.475f, 0.70f, 0.11f, 0.02f, signMat);
            Box(t, "Roof", 0, 2.27f, 0, 1.0f, 0.07f, 1.0f, "Kit_Trim_Dark");
            Box(t, "PhoneBox", 0, 1.34f, -0.385f, 0.20f, 0.30f, 0.12f, "Kit_Trim_Dark");
        }

        private static void VendingMachine(Transform g, string name, float x, float z, float y, float yaw, string bodyMat, string accentMat, string glowMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Plinth", 0, 0.04f, 0, 0.98f, 0.08f, 0.80f, "Kit_Trim_Dark");
            Box(t, "Body", 0, 0.98f, 0, 0.92f, 1.80f, 0.74f, bodyMat, true);
            Box(t, "Glass", -0.08f, 1.22f, 0.375f, 0.66f, 1.06f, 0.03f, "Kit_Glass_Dark");
            Box(t, "GlowStrip", -0.08f, 1.70f, 0.392f, 0.60f, 0.09f, 0.02f, glowMat);
            Box(t, "Shelf", -0.08f, 1.12f, 0.392f, 0.64f, 0.035f, 0.02f, "D_Galvanized");
            Box(t, "CanA", -0.22f, 1.20f, 0.39f, 0.10f, 0.14f, 0.03f, "Furniture_Red");
            Box(t, "CanB", 0.04f, 1.20f, 0.39f, 0.10f, 0.14f, 0.03f, "Furniture_Blue");
            Box(t, "CoinPanel", 0.35f, 1.15f, 0.378f, 0.15f, 0.44f, 0.03f, "Kit_Trim_Dark");
            Box(t, "Flap", -0.05f, 0.38f, 0.375f, 0.52f, 0.20f, 0.035f, "Kit_Trim_Dark");
            Box(t, "Accent", 0.468f, 1.0f, 0, 0.025f, 1.45f, 0.56f, accentMat);
        }

        private static void NewspaperBox(Transform g, string name, float x, float z, float y, float yaw, string colorMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Pedestal", 0, 0.16f, 0, 0.34f, 0.32f, 0.32f, "Kit_Trim_Dark");
            Box(t, "Body", 0, 0.64f, 0, 0.44f, 0.72f, 0.40f, colorMat);
            Box(t, "Window", 0, 0.82f, 0.202f, 0.32f, 0.26f, 0.02f, "Kit_Glass_Dark");
            Box(t, "Top", 0, 1.02f, 0, 0.46f, 0.05f, 0.44f, "Kit_Trim_Dark");
        }

        private static void Mailbox(Transform g, string name, float x, float z, float y, float yaw, string bodyMat = "D_Mailbox_Blue")
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Post", 0, 0.33f, 0, 0.12f, 0.66f, 0.36f, "Kit_Trim_Dark");
            Box(t, "Body", 0, 0.88f, 0, 0.54f, 0.44f, 0.46f, bodyMat, true);
            CylC(t, "Lid", 0, 1.10f, 0, 0.46f, 0.54f, bodyMat, 0f, 0f, 90f);
            Box(t, "Handle", 0, 0.98f, 0.245f, 0.16f, 0.04f, 0.03f, "D_Galvanized");
        }

        // ---- wave 5 sidewalk props: lidded ash bin / urn, curb-side parking sign post (no colliders), express drop box ----
        private static void AshBin(Transform g, string name, float x, float z, float y, float yaw, string bodyMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Base", 0, 0, 0, 0.42f, 0.08f, "Kit_Trim_Dark");
            Cyl(t, "Body", 0, 0.08f, 0, 0.34f, 0.60f, bodyMat, true);
            Cyl(t, "Band", 0, 0.50f, 0, 0.36f, 0.05f, "D_Galvanized");
            Cyl(t, "Tray", 0, 0.67f, 0, 0.38f, 0.05f, "Kit_Trim_Dark");
            Ball(t, "Dome", 0, 0.72f, 0, 0.33f, 0.22f, 0.33f, bodyMat);
            Cyl(t, "Cap", 0, 0.875f, 0, 0.10f, 0.05f, "D_Galvanized");
        }

        private static void ParkingSign(Transform g, string name, float x, float z, float y, float yaw, bool redPlate, bool arrow)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Foot", 0, 0, 0, 0.13f, 0.05f, "Kit_Trim_Dark");
            Cyl(t, "Pole", 0, 0, 0, 0.06f, 2.42f, "D_Galvanized");
            Box(t, "Plate", 0, 2.12f, 0.036f, 0.36f, 0.50f, 0.022f, redPlate ? "D_Awning_Coral" : "D_Paint_White");
            Box(t, "PlateHead", 0, 2.28f, 0.048f, 0.28f, 0.12f, 0.008f, redPlate ? "D_Paint_White" : "D_Sign_Blue");
            Box(t, "PlateBarA", 0, 2.10f, 0.048f, 0.24f, 0.035f, 0.008f, redPlate ? "D_Paint_White" : "D_Sign_Green");
            Box(t, "PlateBarB", 0, 2.00f, 0.048f, 0.18f, 0.03f, 0.008f, "Kit_Trim_Dark");
            if (arrow) Box(t, "Arrow", 0, 2.44f, 0.036f, 0.24f, 0.09f, 0.02f, "D_Paint_White");
        }

        private static void ExpressBox(Transform g, string name, float x, float z, float y, float yaw, string bodyMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Plinth", 0, 0.07f, 0, 0.58f, 0.14f, 0.46f, "Kit_Trim_Dark");
            Box(t, "Body", 0, 0.62f, 0, 0.62f, 0.96f, 0.50f, bodyMat, true);
            Box(t, "TopLip", 0, 1.115f, 0.01f, 0.66f, 0.05f, 0.54f, "Kit_Trim_Dark");
            Box(t, "SlotPlate", 0, 0.94f, 0.252f, 0.40f, 0.14f, 0.014f, "D_Galvanized");
            Box(t, "Slot", 0, 0.94f, 0.259f, 0.30f, 0.035f, 0.010f, "D_Drain");
            Box(t, "Label", 0, 0.56f, 0.252f, 0.42f, 0.18f, 0.010f, "D_Paint_White");
            Box(t, "LabelBar", 0, 0.58f, 0.257f, 0.30f, 0.04f, 0.008f, "D_Awning_Coral");
            Box(t, "DoorSeam", 0, 0.28f, 0.252f, 0.54f, 0.016f, 0.008f, "Kit_Trim_Dark");
        }

        private static void PylonSign(Transform g, string name, float x, float z, float y, float yaw, string bodyMat, string faceMat, string letterMat, string neonMat)
        {
            Transform t = Group(g, name, x, y, z, yaw); // face toward local +Z
            Box(t, "Plinth", 0, 0.14f, 0, 0.62f, 0.28f, 0.62f, "D_Cinder");
            Box(t, "Pole", 0, 2.30f, 0, 0.30f, 4.30f, 0.30f, "Kit_Trim_Dark", true);
            Box(t, "Body", 0, 4.72f, 0, 1.56f, 1.72f, 0.28f, bodyMat);
            Box(t, "Face", 0, 4.80f, 0.148f, 1.34f, 1.04f, 0.03f, faceMat);
            Box(t, "LetterA", 0, 5.08f, 0.172f, 0.96f, 0.15f, 0.03f, letterMat);
            Box(t, "LetterB", 0, 4.76f, 0.172f, 0.70f, 0.15f, 0.03f, letterMat);
            Box(t, "NeonStrip", 0, 4.30f, 0.172f, 1.05f, 0.08f, 0.03f, neonMat);
            Box(t, "Cap", 0, 5.62f, 0, 1.74f, 0.08f, 0.38f, "Kit_Trim_Dark");
            Ball(t, "BulbA", -0.50f, 5.70f, 0.12f, 0.11f, 0.11f, 0.11f, "Kit_Glow_Warm");
            Ball(t, "BulbB", 0.50f, 5.70f, 0.12f, 0.11f, 0.11f, 0.11f, "Kit_Glow_Warm");
        }

        private static void PropaneCage(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Base", 0, 0.03f, 0, 0.90f, 0.06f, 0.62f, "Kit_Trim_Dark");
            Box(t, "SideL", -0.43f, 0.62f, 0, 0.045f, 1.16f, 0.58f, "D_Galvanized");
            Box(t, "SideR", 0.43f, 0.62f, 0, 0.045f, 1.16f, 0.58f, "D_Galvanized");
            Box(t, "TopF", 0, 1.21f, 0.29f, 0.90f, 0.045f, 0.045f, "D_Galvanized");
            Box(t, "BarF", 0, 0.66f, 0.29f, 0.86f, 0.035f, 0.035f, "D_Galvanized");
            Box(t, "LockBox", 0, 0.96f, 0.315f, 0.10f, 0.14f, 0.06f, "Kit_Trim_Dark");
            Cyl(t, "TankA", -0.17f, 0.08f, 0, 0.27f, 0.74f, "D_Galvanized");
            Cyl(t, "TankB", 0.17f, 0.08f, 0, 0.27f, 0.74f, "D_Galvanized");
        }

        private static void LumberStack(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "RunnerA", -0.45f, 0.035f, 0, 0.09f, 0.07f, 0.42f, "Kit_Wood_Dark");
            Box(t, "RunnerB", 0.45f, 0.035f, 0, 0.09f, 0.07f, 0.42f, "Kit_Wood_Dark");
            for (int ly = 0; ly < 2; ly++)
                for (int p = 0; p < 3; p++)
                    Box(t, "Plank_" + ly + "_" + p, ((ly * 7 + p * 3) % 5 - 2) * 0.025f, 0.095f + ly * 0.05f, -0.21f + p * 0.21f, 1.5f, 0.045f, 0.19f, (p + ly) % 3 == 0 ? "D_Wood_Pale" : "D_Wood_Pale");
        }

        private static void PipeBundle(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "RunnerA", 0, 0.025f, -0.17f, 1.7f, 0.05f, 0.10f, "Kit_Wood_Dark");
            Box(t, "RunnerB", 0, 0.025f, 0.17f, 1.7f, 0.05f, 0.10f, "Kit_Wood_Dark");
            CylC(t, "Pipe1", 0, 0.11f, -0.065f, 0.11f, 1.8f, "D_Galvanized", 0f, 0f, 90f);
            CylC(t, "Pipe2", 0, 0.11f, 0.065f, 0.11f, 1.8f, "D_Galvanized", 0f, 0f, 90f);
            CylC(t, "Pipe3", 0.03f, 0.205f, 0.0f, 0.11f, 1.8f, "D_Galvanized", 0f, 0f, 90f);
        }

        private static void PaintCanDisplay(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "RunnerA", -0.24f, 0.035f, 0, 0.07f, 0.07f, 0.62f, "Kit_Wood_Dark");
            Box(t, "RunnerB", 0.24f, 0.035f, 0, 0.07f, 0.07f, 0.62f, "Kit_Wood_Dark");
            Box(t, "Deck", 0, 0.08f, 0, 0.62f, 0.025f, 0.62f, "D_Wood_Pale");
            string[] lids = { "Furniture_Red", "Furniture_Blue", "Ashford_Accent_Dust" };
            float[] px = { -0.15f, 0.15f, 0.0f }; float[] pz = { -0.14f, -0.14f, 0.15f };
            for (int i = 0; i < 3; i++)
            {
                Cyl(t, "Can" + i, px[i], 0.092f, pz[i], 0.21f, 0.23f, "D_Galvanized");
                Cyl(t, "Lid" + i, px[i], 0.317f, pz[i], 0.22f, 0.02f, lids[i]);
            }
            Cyl(t, "CanTop", 0.0f, 0.337f, 0.15f, 0.21f, 0.23f, "D_Galvanized");
            Cyl(t, "LidTop", 0.0f, 0.562f, 0.15f, 0.22f, 0.02f, "Furniture_Red");
        }

        private static void Wheelbarrow(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw); // front (+X) = wheel
            Box(t, "Tray", 0.05f, 0.50f, 0, 0.72f, 0.26f, 0.52f, "Kit_Metal_Rust");
            Box(t, "HandleL", -0.22f, 0.61f, 0.20f, 1.20f, 0.045f, 0.045f, "Kit_Wood_Dark");
            Box(t, "HandleR", -0.22f, 0.61f, -0.20f, 1.20f, 0.045f, 0.045f, "Kit_Wood_Dark");
            Box(t, "LegL", -0.45f, 0.26f, 0.20f, 0.045f, 0.50f, 0.045f, "Kit_Trim_Dark");
            Box(t, "LegR", -0.45f, 0.26f, -0.20f, 0.045f, 0.50f, 0.045f, "Kit_Trim_Dark");
            CylC(t, "Wheel", 0.66f, 0.19f, 0, 0.38f, 0.11f, "D_Tire", 90f, 0f, 0f);
            CylC(t, "Hub", 0.66f, 0.19f, 0, 0.16f, 0.13f, "D_Galvanized", 90f, 0f, 0f);
        }

        private static void LeaningLadder(Transform g, string name, float x, float z, float y, float yaw, float h)
        {
            Transform t = Group(g, name, x, y, z, yaw); // wall at local z = 0
            float lean = 12f; float ang = lean * Mathf.Deg2Rad;
            float L = h / Mathf.Cos(ang);
            float cz = 0.36f - (L * 0.5f) * Mathf.Sin(ang), cy = (L * 0.5f) * Mathf.Cos(ang);
            Box(t, "RailL", -0.22f, cy, cz, 0.05f, L, 0.05f, "D_Wood_Pale", false, -lean);
            Box(t, "RailR", 0.22f, cy, cz, 0.05f, L, 0.05f, "D_Wood_Pale", false, -lean);
            for (int i = 0; i < 4; i++)
            {
                float f = 0.14f + i * 0.24f;
                Box(t, "Rung" + i, 0, f * L * Mathf.Cos(ang), 0.36f - f * L * Mathf.Sin(ang), 0.46f, 0.04f, 0.04f, "Kit_Trim_Dark");
            }
        }

        private static void SacksPallet(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "RunnerA", -0.32f, 0.04f, 0, 0.08f, 0.08f, 0.82f, "Kit_Wood_Dark");
            Box(t, "RunnerB", 0.32f, 0.04f, 0, 0.08f, 0.08f, 0.82f, "Kit_Wood_Dark");
            Box(t, "DeckA", 0, 0.095f, -0.22f, 0.86f, 0.03f, 0.20f, "Kit_Wood_Dark");
            Box(t, "DeckB", 0, 0.095f, 0.22f, 0.86f, 0.03f, 0.20f, "Kit_Wood_Dark");
            Ball(t, "SackA", -0.20f, 0.24f, 0.0f, 0.46f, 0.30f, 0.66f, "D_Sack");
            Ball(t, "SackB", 0.22f, 0.24f, 0.02f, 0.46f, 0.30f, 0.66f, "D_Sack");
            Box(t, "Carton", 0.0f, 0.54f, 0.04f, 0.40f, 0.26f, 0.34f, "M_Furniture_Cardboard", false, 0, 8f, 0);
        }

        private static void LuggageCart(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Deck", 0, 0.20f, 0, 0.62f, 0.05f, 0.98f, "D_Galvanized");
            CylC(t, "AxleA", 0, 0.09f, 0.34f, 0.18f, 0.64f, "D_Tire", 0f, 0f, 90f);
            CylC(t, "AxleB", 0, 0.09f, -0.34f, 0.18f, 0.64f, "D_Tire", 0f, 0f, 90f);
            Box(t, "BackPostL", -0.29f, 1.02f, -0.46f, 0.035f, 1.60f, 0.035f, "D_Galvanized");
            Box(t, "BackPostR", 0.29f, 1.02f, -0.46f, 0.035f, 1.60f, 0.035f, "D_Galvanized");
            Box(t, "TopBar", 0, 1.82f, -0.46f, 0.66f, 0.045f, 0.045f, "D_Galvanized");
            Box(t, "CaseA", 0, 0.38f, 0.04f, 0.52f, 0.30f, 0.70f, "D_Car_Maroon");
            Box(t, "CaseB", 0.02f, 0.66f, -0.06f, 0.46f, 0.24f, 0.56f, "M_Furniture_Cardboard");
        }

        private static void BusStopSign(Transform g, string name, float x, float z, float y, float yaw)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Pole", 0, 0, 0, 0.06f, 2.6f, "D_Galvanized");
            Box(t, "Panel", 0, 2.32f, 0, 0.52f, 0.60f, 0.035f, "D_Sign_Blue");
            Box(t, "Bar", 0, 2.42f, 0.021f, 0.34f, 0.08f, 0.01f, "D_Paint_White", false, 0, 0, 0, false);
        }

        // =====================================================================================================
        //  Depth pass: framed windows (reveal + mullions + warm room backing), awning structure, fascias,
        //  motel walkway architecture, Spur door porch. All parts sit on the facade wall plane (local z = 0 at the
        //  wall, outward = local +Z for yaw 0, outward = -Z for yaw 180) and protrude >= 2 cm past the old flat panes.
        // =====================================================================================================

        // Framed window assembly. Opening w x (y1 - y0) centred at cx.
        //   style 0 = 2x2 (centre mullion + transom), 1 = 3-pane (two mullions + transom), 2 = 2-pane (one mullion, no transom)
        //   dress 0 = plain room backing, 1 = one side curtain (dir -1 left / +1 right, frac of the opening width),
        //         2 = curtains both sides (frac each side), 3 = venetian blind from the top (frac of the height),
        //         4 = store shelves + goods silhouette, 5 = store shelves silhouette + blind, 6 = store shelves silhouette + side curtain
        //   zBase lifts the whole assembly outward (CarWash office / City_B storefront panes are already 5 cm proud).
        private const float WinFrameDepth = 0.11f, WinCaseW = 0.105f, WinBackZ = 0.040f, WinBackT = 0.010f, WinMullZ = 0.050f, WinMullD = 0.038f;

        private static void FramedWindow(Transform g, string name, float cx, float wallZ, float yaw, float w, float y0, float y1,
            int style, string backMat, string casingMat, int dress, string curtainMat, float frac, int dir, int seed, float zBase = 0f)
        {
            Transform t = Group(g, name, cx, 0f, wallZ, yaw);
            float zf = zBase + WinFrameDepth, zs = zBase + 0.165f, za = zBase + 0.045f;
            float hw = w * 0.5f, ch = y1 - y0, yc = (y0 + y1) * 0.5f;
            // outer casing (11 cm deep: its inner faces are the reveal around the recessed glass plane)
            Box(t, "Head", 0f, y1 + WinCaseW * 0.5f, zf * 0.5f, w + WinCaseW * 2f, WinCaseW, zf, casingMat);
            Box(t, "JambL", -(hw + WinCaseW * 0.5f), yc, zf * 0.5f, WinCaseW, ch, zf, casingMat);
            Box(t, "JambR", (hw + WinCaseW * 0.5f), yc, zf * 0.5f, WinCaseW, ch, zf, casingMat);
            Box(t, "Sill", 0f, y0 - 0.028f, zs * 0.5f, w + WinCaseW * 2f + 0.10f, 0.075f, zs, casingMat);
            Box(t, "Apron", 0f, y0 - 0.115f, za * 0.5f, w + WinCaseW * 2f - 0.04f, 0.095f, za, casingMat);
            // warm interior backing (EmissiveGlow: dim / warm / lit room), recessed 6 cm behind the casing front
            float zb = zBase + WinBackZ;
            Box(t, "Backing", 0f, yc, zb + WinBackT * 0.5f, w, ch, WinBackT, backMat, false, 0f, 0f, 0f, false);
            float zd = zb + WinBackT;                     // back plane of the dressing layer (in front of the backing)
            float zr = zBase + WinMullZ + WinMullD * 0.5f; // centre of the mullions (front at zBase + 0.088, 2.2 cm behind the casing front)
            // mullions + transom
            if (style == 0 || style == 1)
            {
                if (style == 0) Box(t, "MullV", 0f, yc, zr, 0.05f, ch, WinMullD, "D_Window_Mullion", false, 0f, 0f, 0f, false);
                else
                {
                    Box(t, "MullV1", -w / 6f, yc, zr, 0.05f, ch, WinMullD, "D_Window_Mullion", false, 0f, 0f, 0f, false);
                    Box(t, "MullV2", w / 6f, yc, zr, 0.05f, ch, WinMullD, "D_Window_Mullion", false, 0f, 0f, 0f, false);
                }
                Box(t, "Transom", 0f, y0 + ch * 0.64f, zr, w, 0.045f, WinMullD, "D_Window_Mullion", false, 0f, 0f, 0f, false);
            }
            else Box(t, "MullV", 0f, yc, zr, 0.055f, ch, WinMullD, "D_Window_Mullion", false, 0f, 0f, 0f, false);
            // dressings in front of the backing, behind the mullion face
            var rnd = new System.Random(seed * 733 + 29);
            if (dress == 1 || dress == 2)
            {
                if (dress == 2)
                {
                    CurtainPanel(t, "CurtainL", -1, frac, w, y0, y1, zd, curtainMat);
                    CurtainPanel(t, "CurtainR", 1, frac, w, y0, y1, zd, curtainMat);
                }
                else CurtainPanel(t, "Curtain" + (dir < 0 ? "L" : "R"), dir < 0 ? -1 : 1, frac, w, y0, y1, zd, curtainMat);
                CylC(t, "Rod", 0f, y1 - 0.035f, zBase + WinMullZ + 0.008f, 0.022f, w, "Kit_Trim_Dark", 0f, 0f, 90f, false, false);
            }
            else if (dress == 3) BlindSlats(t, w, y0, y1, zd, frac, curtainMat, "BlindRail");
            else if (dress == 4 || dress == 5 || dress == 6)
            {
                StoreSilhouette(t, w, y0, y1, zd, seed);
                if (dress == 5) BlindSlats(t, w, y0, y1, zd, frac, curtainMat, "BlindRail");
                else if (dress == 6) CurtainPanel(t, "CurtainL", -1, frac < 0.05f ? 0.30f : frac, w, y0, y1, zd, curtainMat);
            }
        }

        private static void CurtainPanel(Transform t, string name, int dir, float frac, float w, float y0, float y1, float zd, string mat)
        {
            float cw = w * frac, hw = w * 0.5f, ch = y1 - y0;
            float xc = dir < 0 ? -hw + cw * 0.5f : hw - cw * 0.5f;
            Box(t, name, xc, (y0 + y1) * 0.5f, zd + 0.004f, cw, ch, 0.008f, mat, false, 0f, 0f, 0f, false);
            // two vertical fold strips on the inner edge give the curtain a pleated read
            for (int k = 0; k < 2; k++)
            {
                float fx = dir < 0 ? -hw + cw - 0.045f - k * 0.075f : hw - cw + 0.045f + k * 0.075f;
                if (Mathf.Abs(fx) > hw - 0.02f) continue;
                Box(t, name + "_Fold" + k, fx, (y0 + y1) * 0.5f, zd + 0.014f, 0.030f, ch - 0.02f, 0.012f, mat, false, 0f, 0f, 0f, false);
            }
        }

        private static void BlindSlats(Transform t, float w, float y0, float y1, float zd, float frac, string mat, string railName)
        {
            float ch = y1 - y0, bh = Mathf.Max(0.35f, ch * frac);
            int slats = Mathf.Max(3, Mathf.RoundToInt(bh / 0.085f));
            const float rail = 0.055f;
            Box(t, railName, 0f, y1 - rail * 0.5f, zd + 0.022f, w, rail, 0.030f, mat, false, 0f, 0f, 0f, false);
            float step = (bh - rail - 0.03f) / slats;
            for (int s = 0; s < slats; s++)
                Box(t, "Slat" + s, 0f, y1 - rail - 0.04f - s * step, zd + 0.016f, w - 0.02f, 0.034f, 0.014f, mat, false, 14f, 0f, 0f, false);
        }

        // Store-window silhouette: two shelf bars with goods boxes behind the glass (dark URP/Lit shapes against the lit backing).
        private static void StoreSilhouette(Transform t, float w, float y0, float y1, float zd, int seed)
        {
            var rnd = new System.Random(seed * 577 + 41);
            float ch = y1 - y0, hw = w * 0.5f;
            float[] sy = { y0 + ch * 0.24f, y0 + ch * 0.56f };
            for (int s = 0; s < sy.Length; s++)
            {
                Box(t, "SilShelf" + s, 0f, sy[s], zd + 0.008f, w - 0.10f, 0.045f, 0.016f, "D_Silhouette", false, 0f, 0f, 0f, false);
                int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.34f));
                for (int i = 0; i < n; i++)
                {
                    float gx = -hw + 0.20f + (i + 0.5f) * (w - 0.40f) / n + ((float)rnd.NextDouble() - 0.5f) * 0.06f;
                    float gh = 0.13f + (float)rnd.NextDouble() * 0.20f;
                    float gw = 0.11f + (float)rnd.NextDouble() * 0.13f;
                    double pick = rnd.NextDouble();
                    string gm = pick < 0.70 ? "D_Silhouette" : (pick < 0.86 ? "D_Silhouette_Warm" : "D_Silhouette_Accent");
                    Box(t, "SilGoods" + s + "_" + i, gx, sy[s] + 0.022f + gh * 0.5f, zd + 0.014f, gw, gh, 0.020f, gm, false, 0f, 0f, 0f, false);
                }
            }
        }

        // Storefront display bay (City_B nail salon bays): casing + kick panel + kick plinth + 5-pane mullion grid +
        // warm backing + shelf/goods silhouettes + projecting header shadow bar.
        private static void DisplayBay(Transform g, string name, float xa, float xb, float wallZ, float y0, float y1,
            string casingMat, string accentMat, string backMat, int dress, string curtainMat, int seed)
        {
            const float zb0 = 0.035f, C = 0.12f;
            Transform t = Group(g, name, (xa + xb) * 0.5f, 0f, wallZ, 0f);
            float hw = (xb - xa) * 0.5f, ch = y1 - y0, yc = (y0 + y1) * 0.5f;
            float zf = zb0 + 0.11f, zs = zb0 + 0.155f, zb = zb0 + 0.030f;
            Box(t, "Head", 0f, y1 + C * 0.5f, zf * 0.5f, (xb - xa) + C * 2f, C, zf, casingMat);
            Box(t, "JambL", -(hw + C * 0.5f), yc, zf * 0.5f, C, ch, zf, casingMat);
            Box(t, "JambR", (hw + C * 0.5f), yc, zf * 0.5f, C, ch, zf, casingMat);
            Box(t, "Plinth", 0f, y0 + 0.035f, zs * 0.5f, (xb - xa) + C * 2f + 0.08f, 0.09f, zs, casingMat);
            // warm backing (EmissiveGlow) at z 0.065..0.075 (2.5 cm proud of the old bay pane face at z 0.04)
            Box(t, "Backing", 0f, yc, zb + 0.005f, (xb - xa), ch, 0.010f, backMat, false, 0f, 0f, 0f, false);
            float zd = zb + 0.010f;
            // kick panel (wood base below the glass line, in front of the backing)
            float kickTop = y0 + 0.67f;
            Box(t, "Kick", 0f, (y0 + 0.08f + kickTop) * 0.5f, 0.105f, (xb - xa) - 0.04f, kickTop - y0 - 0.08f, 0.05f, "Kit_Wood_Dark", false, 0f, 0f, 0f, false);
            Box(t, "KickRail", 0f, kickTop + 0.025f, 0.112f, (xb - xa) - 0.04f, 0.05f, 0.06f, casingMat, false, 0f, 0f, 0f, false);
            // 5-pane mullion grid (4 verticals + transom) at z 0.078..0.138 (recessed 7 mm behind the casing front 0.145)
            float zr = 0.108f;
            for (int i = 1; i <= 4; i++)
                Box(t, "MullV" + i, -hw + i * (xb - xa) / 5f, yc, zr, 0.06f, ch, 0.060f, "D_Window_Mullion", false, 0f, 0f, 0f, false);
            Box(t, "Transom", 0f, y1 - 0.60f, zr, (xb - xa), 0.06f, 0.060f, "D_Window_Mullion", false, 0f, 0f, 0f, false);
            // display: shelves + goods + accent goods above the kick line
            var rnd = new System.Random(seed * 811 + 17);
            string[] accentGoods = { accentMat, "D_Cardboard_Dark", "M_Furniture_Cardboard" };
            float[] sy = { kickTop + 0.42f, kickTop + 1.18f };
            for (int s = 0; s < sy.Length; s++)
            {
                Box(t, "SilShelf" + s, 0f, sy[s], zd + 0.010f, (xb - xa) - 0.16f, 0.055f, 0.020f, "D_Silhouette", false, 0f, 0f, 0f, false);
                for (int i = 0; i < 8; i++)
                {
                    float gx = -hw + 0.42f + (i + 0.5f) * ((xb - xa) - 0.84f) / 8f + ((float)rnd.NextDouble() - 0.5f) * 0.10f;
                    float gh = 0.16f + (float)rnd.NextDouble() * 0.30f;
                    float gw = 0.20f + (float)rnd.NextDouble() * 0.20f;
                    double pick = rnd.NextDouble();
                    string gm = pick < 0.58 ? "D_Silhouette" : (pick < 0.78 ? "D_Silhouette_Warm" : accentGoods[(int)(pick * 1000) % accentGoods.Length]);
                    Box(t, "SilGoods" + s + "_" + i, gx, sy[s] + 0.027f + gh * 0.5f, zd + 0.020f, gw, gh, 0.026f, gm, false, 0f, 0f, 0f, false);
                }
            }
            if (dress == 1) BlindSlats(t, (xb - xa) - 0.04f, y1 - 0.95f, y1, zd, 0.95f, curtainMat, "BlindRail");
            else if (dress == 2)
            {
                CurtainPanel(t, "CurtainL", -1, 0.10f, (xb - xa), y0, y1, zd, curtainMat);
                CurtainPanel(t, "CurtainR", 1, 0.10f, (xb - xa), y0, y1, zd, curtainMat);
            }
            // projecting header bar / shadow bar under the awning + accent fascia strip
            float hy = y1 + C + 0.13f;
            Box(t, "HeaderBar", 0f, hy, (zb0 + 0.20f) * 0.5f, (xb - xa) + 0.24f, 0.22f, zb0 + 0.20f, "Kit_Wood_Dark");
            Box(t, "HeaderAccent", 0f, hy, zb0 + 0.206f, (xb - xa) - 0.30f, 0.07f, 0.012f, accentMat, false, 0f, 0f, 0f, false);
        }

        // Facade cornice / fascia board: board + painted accent band + cap moulding + base moulding + corbel blocks.
        // corbelX = local x offsets from cx (null = no corbels).
        private static void Cornice(Transform g, string name, float cx, float wallZ, float yaw, float width, float y0, float y1, float depth,
            string boardMat, string accentMat, string capMat, float[] corbelX)
        {
            Transform t = Group(g, name, cx, 0f, wallZ, yaw);
            Box(t, name + "_Board", 0f, (y0 + y1) * 0.5f, depth * 0.5f, width, y1 - y0, depth, boardMat);
            float accentH = Mathf.Min(0.14f, (y1 - y0) * 0.32f);
            Box(t, name + "_Accent", 0f, y1 - accentH * 0.5f - 0.02f, depth + 0.008f, width - 0.02f, accentH, 0.016f, accentMat, false, 0f, 0f, 0f, false);
            Box(t, name + "_Cap", 0f, y1 + 0.05f, depth * 0.5f + 0.06f, width + 0.10f, 0.10f, depth + 0.12f, capMat);
            Box(t, name + "_Base", 0f, y0 - 0.035f, depth * 0.5f + 0.04f, width + 0.04f, 0.07f, depth + 0.08f, capMat);
            if (corbelX != null)
                for (int i = 0; i < corbelX.Length; i++)
                    Box(t, name + "_Corbel" + i, corbelX[i], y0 - 0.12f, depth * 0.35f, 0.16f, 0.18f, depth * 0.70f, boardMat);
        }

        // Motel walkway architecture (both cities): beam under the canopy edge, post knee braces, canopy fascia + accent
        // stripe + gutter + end spouts, main-roof edge trim, room number plates, wall lanterns (Kit_Glow_Warm, no lights),
        // doormat insets. Room 1 / room 8 (player) use the same trim; rooms without a door in City_B are skipped.
        private static void MotelWalkwayDepth(Transform g, bool cityB)
        {
            float x0 = cityB ? 70f : 4f, x1 = cityB ? 110f : 44f;
            float[] postX = cityB ? new[] { 70.3f, 83.5f, 96.5f, 109.7f } : new[] { 4.3f, 14f, 24f, 34f, 43.7f };
            float[] roomC = cityB ? new[] { 72.5f, 82.5f, 92.5f, 102.5f } : new[] { 6.5f, 11.5f, 16.5f, 21.5f, 26.5f, 31.5f, 36.5f, 41.5f };
            int[] roomNo = cityB ? new[] { 1, 3, 5, 7 } : new[] { 1, 2, 3, 4, 5, 6, 7, 8 };
            string accent = cityB ? "CityB_Accent_A" : "D_Awning_Rust";
            // Ashford: House_54's solid volume (x 41.71..52.61, z 38.76..48.50) takes the east 2.4 m of the walkway, so the
            // beam / fascia / gutter / roof trim / east spout / the post-5 braces stop at x 41.6 (before the house wall).
            float tx1 = cityB ? x1 : 41.6f;
            float xc = (x0 + tx1) * 0.5f, w = tx1 - x0;
            // beam under the canopy front edge + knee braces from the posts
            Box(g, "CD_Motel_WalkBeam", xc, 2.59f, 47.51f, w, 0.14f, 0.17f, "Kit_Wood_Dark");
            for (int i = 0; i < postX.Length; i++)
            {
                float px = postX[i];
                if (px > tx1 - 0.80f) continue;
                for (int s = 0; s < 2; s++)
                {
                    float sx = s == 0 ? -1f : 1f;
                    float bx = Mathf.Clamp(px + sx * 0.58f, x0 + 0.14f, tx1 - 0.14f);
                    float ax = Mathf.Clamp(px + sx * 0.07f, x0 + 0.07f, tx1 - 0.07f);
                    Tube(g, "CD_Motel_PostBrace_" + (i + 1) + (sx < 0 ? "L" : "R"), new Vector3(ax, 2.14f, 47.52f), new Vector3(bx, 2.52f, 47.52f), 0.055f, "Kit_Wood_Dark", false, true);
                }
            }
            // canopy fascia + accent stripe + gutter + spouts
            Box(g, "CD_Motel_CanopyFascia", xc, 2.80f, 47.285f, w + 0.06f, 0.28f, 0.055f, "Kit_Wood_Dark");
            Box(g, "CD_Motel_CanopyFasciaStripe", xc, 2.905f, 47.252f, w + 0.04f, 0.055f, 0.02f, accent, false, 0f, 0f, 0f, false);
            Box(g, "CD_Motel_CanopyGutter", xc, 2.63f, 47.22f, w + 0.06f, 0.085f, 0.09f, "D_Galvanized");
            Downpipe(g, "CD_Motel_GutterSpout_W", x0 + 0.10f, 47.26f, F, 2.58f, 180f);
            Downpipe(g, "CD_Motel_GutterSpout_E", tx1 - 0.10f, 47.26f, F, 2.58f, 180f);
            // main-roof front edge trim
            Box(g, "CD_Motel_RoofTrim", xc, 3.44f, 49.60f, w + 0.30f, 0.32f, 0.10f, "Kit_Wood_Dark");
            Box(g, "CD_Motel_RoofTrimStripe", xc, 3.36f, 49.548f, w + 0.26f, 0.06f, 0.02f, accent, false, 0f, 0f, 0f, false);
            // per-room trim: number plate (right of the door, before the window casing), wall lantern (left of the door)
            for (int r = 0; r < roomC.Length; r++)
            {
                float c = roomC[r]; int no = roomNo[r];
                Transform p = Group(g, "CD_Motel_Plate_Room" + no, c + 0.63f, 0f, 50.0f, 180f);
                Box(p, "Plate", 0f, 1.70f, 0.016f, 0.20f, 0.15f, 0.032f, "D_Window_Casing");
                Box(p, "PlateNum", 0f, 1.70f, 0.037f, 0.11f, 0.075f, 0.012f, "Kit_Trim_Dark", false, 0f, 0f, 0f, false);
                Box(p, "PlateNumBar", 0f, 1.70f, 0.043f, 0.04f, 0.048f, 0.010f, "D_Awning_Cream", false, 0f, 0f, 0f, false);
                Transform l = Group(g, "CD_Motel_Lantern_Room" + no, c - 0.68f, 0f, 50.0f, 180f);
                Box(l, "BackPlate", 0f, 1.975f, 0.015f, 0.11f, 0.20f, 0.030f, "D_Window_Mullion");
                Box(l, "Arm", 0f, 1.99f, 0.065f, 0.045f, 0.045f, 0.11f, "Kit_Trim_Dark");
                Box(l, "Glow", 0f, 1.955f, 0.125f, 0.115f, 0.15f, 0.11f, "Kit_Glow_Warm", false, 0f, 0f, 0f, false);
                Box(l, "Hood", 0f, 2.075f, 0.125f, 0.17f, 0.035f, 0.16f, "Kit_Trim_Dark");
                Box(l, "Base", 0f, 1.865f, 0.125f, 0.14f, 0.03f, 0.13f, "Kit_Trim_Dark");
            }
        }

        // Small shed porch over the Rusty Spur street door: striped roof from the wall to the front beam, two posts
        // (no colliders - they stand outside the doorway corridor), knee braces, rafter tails, ledger. Sits below the
        // real Sign_Spur_Board (y 2.61..3.49) and above the 2.30 m door.
        private static void SpurPorch(Transform g)
        {
            Transform t = Group(g, "CD_Spur_Porch", 27.15f, 0f, 22.0f, 0f);
            const float w = 3.4f, drop = 0.13f, depth = 0.96f, yWall = 2.585f;
            float ang = Mathf.Atan2(drop, depth) * Mathf.Rad2Deg;
            float len = Mathf.Sqrt(drop * drop + depth * depth);
            int stripes = 4; float sw = w / stripes;
            for (int i = 0; i < stripes; i++)
                Box(t, "Stripe" + i, -w * 0.5f + sw * (i + 0.5f), yWall - drop * 0.5f, 0.06f + depth * 0.5f, sw, 0.05f, len, i % 2 == 0 ? "D_Awning_Rust" : "D_Awning_Cream", false, ang);
            Box(t, "Valance", 0f, yWall - drop - 0.07f, 0.06f + depth, w, 0.12f, 0.035f, "D_Awning_Rust");
            Box(t, "Beam", 0f, 2.40f, 0.95f, w + 0.06f, 0.12f, 0.09f, "Kit_Wood_Dark");
            Box(t, "Ledger", 0f, 2.56f, 0.055f, w + 0.04f, 0.07f, 0.06f, "Kit_Wood_Dark");
            Box(t, "PostL", -w * 0.5f + 0.11f, F + 1.15f, 0.93f, 0.09f, 2.30f, 0.09f, "Kit_Wood_Dark");
            Box(t, "PostR", w * 0.5f - 0.11f, F + 1.15f, 0.93f, 0.09f, 2.30f, 0.09f, "Kit_Wood_Dark");
            Box(t, "PostBaseL", -w * 0.5f + 0.11f, F + 0.07f, 0.93f, 0.15f, 0.14f, 0.15f, "Kit_Wood_Dark");
            Box(t, "PostBaseR", w * 0.5f - 0.11f, F + 0.07f, 0.93f, 0.15f, 0.14f, 0.15f, "Kit_Wood_Dark");
            for (int i = 0; i < 2; i++)
                Box(t, "Rafter" + i, i == 0 ? -0.85f : 0.85f, yWall - drop * 0.5f - 0.045f, 0.06f + depth * 0.5f, 0.055f, 0.06f, len, "Kit_Wood_Dark", false, ang);
            Tube(t, "BraceL", new Vector3(-w * 0.5f + 0.14f, 2.25f, 0.93f), new Vector3(-w * 0.5f + 0.62f, 2.40f, 0.93f), 0.045f, "Kit_Wood_Dark", false, true);
            Tube(t, "BraceR", new Vector3(w * 0.5f - 0.14f, 2.25f, 0.93f), new Vector3(w * 0.5f - 0.62f, 2.40f, 0.93f), 0.045f, "Kit_Wood_Dark", false, true);
        }

        // =====================================================================================================
        //  Wave 3: Red Mesa / cantina street props (City_B extras only; ground props cast shadows, wall pieces hang on
        //  the facade plane and extend outward along local +Z; colliders only on pots / trough / barrels / saguaros)
        // =====================================================================================================

        // Wagon wheel leaning on a wall (wall plane at z, facing yaw; centre at height y, radius r to the rim centre).
        private static void WagonWheel(Transform g, string name, float x, float y, float z, float yaw, float r)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            const int seg = 10, spokes = 8;
            float rimLen = r * 2f * Mathf.PI / seg * 1.04f;
            for (int i = 0; i < seg; i++)
            {
                float a = i * 360f / seg, ar = a * Mathf.Deg2Rad;
                Box(t, "Rim" + i, Mathf.Cos(ar) * r, Mathf.Sin(ar) * r, 0.075f, rimLen, 0.075f, 0.075f, "Furniture_Wood", false, 0f, 0f, a + 90f);
                Box(t, "Tyre" + i, Mathf.Cos(ar) * (r + 0.045f), Mathf.Sin(ar) * (r + 0.045f), 0.075f, rimLen * 0.96f, 0.03f, 0.085f, "Kit_Metal_Rust", false, 0f, 0f, a + 90f);
            }
            for (int i = 0; i < spokes; i++)
            {
                float a = i * 360f / spokes + 22.5f, ar = a * Mathf.Deg2Rad;
                Box(t, "Spoke" + i, Mathf.Cos(ar) * r * 0.56f, Mathf.Sin(ar) * r * 0.56f, 0.075f, r * 0.72f, 0.05f, 0.045f, "Furniture_Wood", false, 0f, 0f, a);
            }
            CylC(t, "Hub", 0, 0, 0.075f, r * 0.36f, 0.13f, "Furniture_Wood", 90f, 0f, 0f);
            CylC(t, "HubBand", 0, 0, 0.075f, r * 0.38f, 0.035f, "Kit_Metal_Rust", 90f, 0f, 0f);
        }

        // Desert-sun wall plaque (rim + disc + inner ring + boss + 8 rays) on a wall plane facing yaw.
        private static void SunPlate(Transform g, string name, float x, float y, float z, float yaw, float dia, string plateMat, string trimMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            CylC(t, "Rim", 0, 0, 0.018f, dia + 0.07f, 0.036f, trimMat, 90f, 0f, 0f);
            CylC(t, "Disc", 0, 0, 0.030f, dia, 0.05f, plateMat, 90f, 0f, 0f);
            CylC(t, "Ring", 0, 0, 0.058f, dia * 0.58f, 0.02f, trimMat, 90f, 0f, 0f);
            Ball(t, "Boss", 0, 0, 0.07f, dia * 0.24f, dia * 0.24f, 0.07f, plateMat);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + 22.5f, ar = a * Mathf.Deg2Rad;
                Box(t, "Ray" + i, Mathf.Cos(ar) * dia * 0.40f, Mathf.Sin(ar) * dia * 0.40f, 0.036f, dia * 0.22f, 0.04f, 0.024f, trimMat, false, 0f, 0f, a);
            }
        }

        // Wall-hung sombrero (brim + rolled edge + band + crown + 2 tassels), facing yaw.
        private static void Sombrero(Transform g, string name, float x, float y, float z, float yaw, float dia, string strawMat, string bandMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            CylC(t, "Edge", 0, 0, 0.018f, dia + 0.03f, 0.036f, bandMat, 90f, 0f, 0f);
            CylC(t, "Brim", 0, 0, 0.036f, dia, 0.04f, strawMat, 90f, 0f, 0f);
            CylC(t, "Band", 0, 0.01f, 0.075f, dia * 0.46f, 0.07f, bandMat, 90f, 0f, 0f);
            Ball(t, "Crown", 0, 0.015f, 0.085f, dia * 0.42f, dia * 0.40f, dia * 0.26f, strawMat);
            Ball(t, "CrownTop", 0, 0.015f, 0.10f, dia * 0.24f, dia * 0.20f, dia * 0.16f, strawMat);
            Box(t, "TasselA", -dia * 0.30f, -dia * 0.34f, 0.035f, 0.025f, 0.12f, 0.025f, bandMat, false);
            Box(t, "TasselB", dia * 0.30f, -dia * 0.34f, 0.035f, 0.025f, 0.12f, 0.025f, bandMat, false);
        }

        // Hanging string of dried chillies (hook + cord + knot + pods + tip). (x, yTop, z) = hook anchor on the wall.
        private static void Ristra(Transform g, string name, float x, float yTop, float z, float yaw, float len, string chiliMat, string stemMat)
        {
            Transform t = Group(g, name, x, yTop, z, yaw);
            CylC(t, "Hook", 0, 0.03f, 0.055f, 0.085f, 0.022f, "Furniture_Brass", 90f, 0f, 0f);
            Box(t, "Cord", 0, -len * 0.5f + 0.02f, 0.055f, 0.018f, len - 0.04f, 0.018f, "Furniture_Straw", false, 0, 0, 0, false);
            Ball(t, "Knot", 0, -0.045f, 0.06f, 0.12f, 0.10f, 0.10f, stemMat);
            int n = Mathf.Max(4, Mathf.RoundToInt((len - 0.10f) / 0.075f));
            for (int i = 0; i < n; i++)
            {
                float u = i / (float)(n - 1);
                float yy = -0.10f - u * (len - 0.20f);
                float side = (i % 2 == 0) ? 1f : -1f;
                float w = Mathf.Lerp(1f, 0.62f, u);
                Ball(t, "Pod" + i, side * 0.035f * w, yy, 0.065f, 0.06f * w, 0.15f * w, 0.06f * w, i % 3 == 2 ? "Furniture_Red" : chiliMat);
            }
            Ball(t, "Tip", 0.01f, -len + 0.05f, 0.065f, 0.045f, 0.12f, 0.045f, chiliMat);
        }

        // Wall-bracket lantern (iron frame + Kit_Glow_Warm panes; no realtime light). (x, y, z) = bracket anchor on the wall.
        private static void WallLantern(Transform g, string name, float x, float y, float z, float yaw, string frameMat)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "BackPlate", 0, 0, 0.02f, 0.11f, 0.30f, 0.04f, frameMat);
            Box(t, "Arm", 0, 0.13f, 0.15f, 0.035f, 0.035f, 0.26f, frameMat);
            Box(t, "Brace", 0, 0.065f, 0.12f, 0.03f, 0.03f, 0.22f, frameMat, false, -42f);
            Box(t, "Hook", 0, 0.085f, 0.275f, 0.02f, 0.09f, 0.02f, frameMat);
            const float lz = 0.275f, ly = -0.135f;
            CylC(t, "CapLo", 0, ly + 0.155f, lz, 0.23f, 0.035f, frameMat, 0f, 0f, 0f);
            CylC(t, "CapHi", 0, ly + 0.195f, lz, 0.11f, 0.06f, frameMat, 0f, 0f, 0f);
            Ball(t, "CapTop", 0, ly + 0.225f, lz, 0.06f, 0.05f, 0.06f, frameMat);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Box(t, "Post", sx * 0.075f, ly, lz + sz * 0.075f, 0.024f, 0.24f, 0.024f, frameMat);
            Box(t, "GlassA", 0, ly, lz, 0.125f, 0.20f, 0.10f, "Kit_Glow_Warm", false, 0, 0, 0, false);
            Box(t, "GlassB", 0, ly, lz, 0.10f, 0.20f, 0.125f, "Kit_Glow_Warm", false, 0, 0, 0, false);
            CylC(t, "Base", 0, ly - 0.13f, lz, 0.17f, 0.035f, frameMat, 0f, 0f, 0f);
            Ball(t, "Finial", 0, ly - 0.165f, lz, 0.05f, 0.06f, 0.05f, frameMat);
        }

        // Painted wooden cantina sign plate (frame, board, 2 accent stripes, 3 little suns, text bar) on a wall facing yaw.
        private static void CantinaSign(Transform g, string name, float x, float y, float z, float yaw, float w, float h)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Board", 0, 0, 0.03f, w, h, 0.06f, "Furniture_Wood");
            Box(t, "FrameT", 0, h * 0.5f + 0.03f, 0.035f, w + 0.10f, 0.06f, 0.07f, "Kit_Wood_Dark");
            Box(t, "FrameB", 0, -h * 0.5f - 0.03f, 0.035f, w + 0.10f, 0.06f, 0.07f, "Kit_Wood_Dark");
            Box(t, "FrameL", -w * 0.5f - 0.02f, 0, 0.035f, 0.06f, h, 0.07f, "Kit_Wood_Dark");
            Box(t, "FrameR", w * 0.5f + 0.02f, 0, 0.035f, 0.06f, h, 0.07f, "Kit_Wood_Dark");
            Box(t, "StripeA", 0, h * 0.28f, 0.062f, w - 0.16f, 0.05f, 0.012f, "CityB_Accent_A", false, 0, 0, 0, false);
            Box(t, "StripeB", 0, h * 0.16f, 0.062f, w - 0.16f, 0.03f, 0.012f, "CityB_Accent_B", false, 0, 0, 0, false);
            for (int i = 0; i < 3; i++)
            {
                float u = (i - 1) * w * 0.28f;
                CylC(t, "Sun" + i, u, -h * 0.14f, 0.064f, 0.20f, 0.02f, "Furniture_SunGold", 90f, 0f, 0f);
                CylC(t, "SunCore" + i, u, -h * 0.14f, 0.075f, 0.09f, 0.02f, "Furniture_Terracotta", 90f, 0f, 0f);
            }
            Box(t, "TextBar", 0, -h * 0.34f, 0.062f, w * 0.52f, 0.035f, 0.012f, "Furniture_Chalk", false, 0, 0, 0, false);
        }

        // Horse trough (plank box, rim, water surface, 2 iron straps + feet); colliders on the two side planks.
        private static void HorseTrough(Transform g, string name, float x, float z, float y, float yaw, float len)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Box(t, "Bottom", 0, 0.13f, 0, len, 0.08f, 0.46f, "Furniture_Wood");
            Box(t, "SideF", 0, 0.37f, 0.205f, len, 0.40f, 0.05f, "Furniture_Wood", true);
            Box(t, "SideB", 0, 0.37f, -0.205f, len, 0.40f, 0.05f, "Furniture_Wood", true);
            Box(t, "EndL", -len * 0.5f + 0.025f, 0.37f, 0, 0.05f, 0.40f, 0.46f, "Furniture_Wood");
            Box(t, "EndR", len * 0.5f - 0.025f, 0.37f, 0, 0.05f, 0.40f, 0.46f, "Furniture_Wood");
            Box(t, "RimF", 0, 0.585f, 0.225f, len + 0.06f, 0.07f, 0.07f, "Kit_Wood_Dark");
            Box(t, "RimB", 0, 0.585f, -0.225f, len + 0.06f, 0.07f, 0.07f, "Kit_Wood_Dark");
            Box(t, "RimL", -len * 0.5f - 0.005f, 0.585f, 0, 0.07f, 0.07f, 0.52f, "Kit_Wood_Dark");
            Box(t, "RimR", len * 0.5f + 0.005f, 0.585f, 0, 0.07f, 0.07f, 0.52f, "Kit_Wood_Dark");
            Box(t, "Water", 0, 0.52f, 0, len - 0.12f, 0.02f, 0.36f, "D_Puddle", false, 0, 0, 0, false);
            foreach (float sx in new[] { -1f, 1f })
            {
                float bx = sx * (len * 0.5f - 0.14f);
                Box(t, "Strap" + (sx < 0 ? "L" : "R"), bx, 0.36f, 0, 0.06f, 0.44f, 0.50f, "Kit_Metal_Rust");
                Box(t, "Foot" + (sx < 0 ? "L" : "R"), bx, 0.035f, 0, 0.12f, 0.07f, 0.58f, "Kit_Wood_Dark");
            }
        }

        // Terracotta pot with a barrel cactus (variant 0) or prickly pear (variant 1).
        private static void CactusPot(Transform g, string name, float x, float z, float y, float yaw, float s, int variant, bool col, bool flower)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Pot", 0, 0, 0, 0.46f * s, 0.40f * s, "Furniture_Terracotta", col);
            Cyl(t, "PotRim", 0, 0.34f * s, 0, 0.54f * s, 0.08f * s, "Furniture_Terracotta");
            Cyl(t, "Soil", 0, 0.415f * s, 0, 0.44f * s, 0.02f * s, "D_Soil", false);
            if (variant == 0)
            {
                Ball(t, "Barrel", 0, 0.68f * s, 0, 0.42f * s, 0.62f * s, 0.42f * s, "Furniture_Agave");
                Ball(t, "RibA", 0.02f * s, 0.72f * s, 0, 0.20f * s, 0.52f * s, 0.46f * s, "Furniture_Agave");
                Ball(t, "RibB", 0.02f * s, 0.72f * s, 0, 0.46f * s, 0.52f * s, 0.20f * s, "Furniture_Agave");
                if (flower)
                {
                    Ball(t, "BloomA", 0.07f * s, 0.98f * s, 0.03f, 0.10f * s, 0.09f * s, 0.10f * s, "D_Flower_Red");
                    Ball(t, "BloomB", -0.09f * s, 0.95f * s, -0.02f, 0.09f * s, 0.08f * s, 0.09f * s, "D_Flower_Yellow");
                }
            }
            else
            {
                Ball(t, "PadA", 0, 0.58f * s, 0, 0.34f * s, 0.44f * s, 0.16f * s, "Furniture_Agave");
                Ball(t, "PadB", 0.16f * s, 0.80f * s, 0.02f, 0.26f * s, 0.36f * s, 0.14f * s, "D_Bush");
                Ball(t, "PadC", -0.14f * s, 0.76f * s, -0.02f, 0.22f * s, 0.30f * s, 0.13f * s, "Furniture_Agave");
                Ball(t, "PadD", 0.02f * s, 1.00f * s, 0, 0.20f * s, 0.28f * s, 0.13f * s, "D_Bush");
                Ball(t, "FruitA", 0.24f * s, 0.95f * s, 0.03f, 0.09f * s, 0.10f * s, 0.09f * s, "Furniture_Chili");
            }
        }

        // Saguaro-style column cactus (trunk + cap + 0-2 arms). Collider on the trunk only.
        private static void Saguaro(Transform g, string name, float x, float z, float y, float h, int arms, bool col, int seed)
        {
            Transform t = Group(g, name, x, y, z, seed * 31f);
            float d = 0.17f * h / 2.4f + 0.15f;
            Cyl(t, "Trunk", 0, 0, 0, d, h, "Furniture_Agave", col);
            Ball(t, "Cap", 0, h, 0, d, d * 0.9f, d, "Furniture_Agave");
            for (int i = 0; i < arms; i++)
            {
                float side = i == 0 ? 1f : -1f;
                float ay = h * (i == 0 ? 0.42f : 0.56f);
                float reach = d * 0.95f;
                Tube(t, "Arm" + i, new Vector3(0, ay, 0), new Vector3(side * reach, ay + 0.04f, 0), d * 0.62f, "Furniture_Agave", false, true);
                Ball(t, "Elbow" + i, side * reach, ay + 0.04f, 0, d * 0.62f, d * 0.62f, d * 0.62f, "Furniture_Agave");
                float au = (i == 0 ? 0.62f : 0.50f) * h * 0.36f;
                Cyl(t, "ArmUp" + i, side * reach, ay - 0.02f, 0, d * 0.62f, au, "Furniture_Agave");
                Ball(t, "ArmCap" + i, side * reach, ay - 0.02f + au, 0, d * 0.62f, d * 0.56f, d * 0.62f, "Furniture_Agave");
            }
        }

        // Wooden barrel (staved body + belly + 2 hoops + lid). Collider on the body cylinder.
        private static void WoodBarrel(Transform g, string name, float x, float z, float y, float yaw, string bodyMat, bool col)
        {
            Transform t = Group(g, name, x, y, z, yaw);
            Cyl(t, "Body", 0, 0, 0, 0.58f, 0.80f, bodyMat, col);
            Cyl(t, "Belly", 0, 0.22f, 0, 0.63f, 0.36f, bodyMat);
            Cyl(t, "HoopA", 0, 0.10f, 0, 0.61f, 0.05f, "Kit_Trim_Dark");
            Cyl(t, "HoopB", 0, 0.62f, 0, 0.61f, 0.05f, "Kit_Trim_Dark");
            Cyl(t, "Lid", 0, 0.785f, 0, 0.50f, 0.03f, "Furniture_Wood");
        }

        // ---- City_B Red Mesa layout blocks (called from the City_B group functions) ----
        private static void BarFrontRedMesa(Transform g)
        {
            // wall decor on the facade plane z = 22.0 (outward +Z), clear of the door / desk / board corridors
            WagonWheel(g, "CD_Bar_WagonWheel_A", 71.9f, 2.42f, 22.0f, 0f, 0.50f);
            WagonWheel(g, "CD_Bar_WagonWheel_B", 82.45f, 2.42f, 22.0f, 0f, 0.50f);
            SunPlate(g, "CD_Bar_SunPlate_A", 85.2f, 3.42f, 22.0f, 0f, 0.56f, "Furniture_Terracotta", "Furniture_SunGold");   // above window-2 awning
            CantinaSign(g, "CD_Bar_CantinaSign", 77.65f, 2.74f, 22.0f, 0f, 1.80f, 0.46f);   // free wall 76.7..79.5 (was behind the window-1 awning)
            Sombrero(g, "CD_Bar_Sombrero_A", 87.55f, 2.62f, 22.0f, 0f, 0.74f, "Furniture_Straw", "Furniture_Chili");
            Ristra(g, "CD_Bar_Ristra_A", 70.25f, 2.98f, 22.0f, 0f, 0.50f, "Furniture_Chili", "Furniture_Agave");
            Ristra(g, "CD_Bar_Ristra_B", 73.05f, 2.98f, 22.0f, 0f, 0.46f, "Furniture_Chili", "Furniture_Agave");
            Ristra(g, "CD_Bar_Ristra_C", 79.2f, 3.06f, 22.0f, 0f, 0.54f, "Furniture_Chili", "Furniture_Agave");
            Ristra(g, "CD_Bar_Ristra_D", 81.25f, 2.96f, 22.0f, 0f, 0.44f, "Furniture_Chili", "Furniture_Agave");
            WallLantern(g, "CD_Bar_WallLantern_A", 67.55f, 2.66f, 22.0f, 0f, "Furniture_Wrought");
            WallLantern(g, "CD_Bar_WallLantern_B", 80.85f, 2.92f, 22.0f, 0f, "Furniture_Wrought");
            // sidewalk props in the free stretches (x < 69.3 door, 78.0..80.4 between desks and boards, x > 86.4 east)
            HorseTrough(g, "CD_Bar_HitchTrough", 79.2f, 22.44f, F, 0f, 1.45f);
            CactusPot(g, "CD_Bar_CactusPot_A", 86.95f, 22.31f, F, 12f, 1.0f, 1, true, false);
            CactusPot(g, "CD_Bar_CactusPot_B", 71.62f, 22.31f, F, -8f, 0.92f, 0, true, true);
        }

        private static void StorefrontRedMesa(Transform g)
        {
            // chilli ristras on the front of the three bay-awning valances (z 23.0, valance bottom 3.83) + 2 cactus pots
            Ristra(g, "CD_Store_Ristra_Bay1", 12.35f, 3.84f, 22.965f, 0f, 0.46f, "Furniture_Chili", "Furniture_Agave");
            Ristra(g, "CD_Store_Ristra_Bay2", 19.95f, 3.84f, 22.965f, 0f, 0.46f, "Furniture_Chili", "Furniture_Agave");
            Ristra(g, "CD_Store_Ristra_Bay3", 27.6f, 3.84f, 22.965f, 0f, 0.46f, "Furniture_Chili", "Furniture_Agave");
            CactusPot(g, "CD_Store_CactusPot_A", 14.55f, 22.31f, F, 10f, 0.95f, 0, true, true);
            CactusPot(g, "CD_Store_CactusPot_B", 28.55f, 22.31f, F, -6f, 0.90f, 1, true, false);
        }

        private static void GapRedMesa(Transform g)
        {
            // free strip z 7..9.8 in the gap (stations start z 10.6): wheel on the Blue Lantern west wall (x 66.0, outward -X)
            WagonWheel(g, "CD_Gap_WagonWheel", 66.0f, 0.64f, 7.62f, 270f, 0.50f);
            CactusPot(g, "CD_Gap_CactusPot", 65.42f, 8.86f, 0f, 25f, 0.95f, 0, true, true);
            WoodBarrel(g, "CD_Gap_Barrel_A", 64.45f, 9.35f, 0f, 0f, "Furniture_Wood", true);
            WoodBarrel(g, "CD_Gap_Barrel_B", 65.12f, 9.55f, 0f, 20f, "Furniture_Terracotta", true);
        }

        private static void MotelRedMesa(Transform g)
        {
            // pots on the walkway edge (z 47.72, south of the 48.3..50 walk lane) + 2 court saguaros
            CactusPot(g, "CD_Motel_CactusPot_A", 82.2f, 47.72f, F, 8f, 1.0f, 0, true, true);
            CactusPot(g, "CD_Motel_CactusPot_B", 92.3f, 47.72f, F, -14f, 0.95f, 1, true, false);
            Saguaro(g, "CD_Motel_Saguaro_A", 72.6f, 40.7f, Court, 2.1f, 2, true, 3);
            Saguaro(g, "CD_Motel_Saguaro_B", 106.2f, 41.2f, Court, 2.4f, 1, true, 7);
        }

        private static void NorthLotRedMesa(Transform g)
        {
            Saguaro(g, "CD_North_Saguaro_A", 30.6f, 43.6f, 0f, 2.5f, 2, true, 5);
            Saguaro(g, "CD_North_Saguaro_B", 52.6f, 40.4f, 0f, 1.9f, 1, true, 9);
            Saguaro(g, "CD_North_Saguaro_C", 22.8f, 44.6f, 0f, 1.7f, 1, true, 13);
            WoodBarrel(g, "CD_North_Barrel_A", 31.9f, 42.9f, 0f, 0f, "Furniture_Wood", true);
            WoodBarrel(g, "CD_North_Barrel_B", 32.55f, 43.35f, 0f, 30f, "Furniture_Terracotta", true);
            BeerCrate(g, "CD_North_Crate_A", 27.4f, 43.1f, 0f, 12f, "CityB_Accent_B", false);
        }

        // =====================================================================================================
        //  ASHFORD layout
        // =====================================================================================================
        private static void DressingAshford()
        {
            // keep-out zones measured from AshfordGreyboxBuilder / SceneWiringBuilder / SignageBuilder
            KeepStrict("Hardware door", 43.55f, 48.45f, 22.22f, 23.2f);
            // depth pass: the strict boxes protect the doorway corridor itself (walk keep for colliders below unchanged);
            // the Spur door box was narrowed from 25.4..28.9 so the porch posts at x 25.56 / 28.74 (no colliders) stand
            // outside the 2.1 m corridor; the motel room-8 box from 40.0..42.6 to the 1.0 m door aperture so the wall
            // lantern (40.82) and number plate (42.13) on the wall plane beside the door are outside it.
            KeepStrict("Spur door", 26.2f, 28.3f, 22.22f, 23.2f);
            KeepStrict("Motel room 8 door", 41.0f, 42.0f, 49.4f, 52.0f);
            KeepStrict("Alley mouth", 30.2f, 33.8f, 21.2f, 23.4f);
            KeepStrict("Alley still 2.5m", 30.1f, 33.95f, 9.7f, 14.55f);
            KeepStrict("Diner board", 58.5f, 61.5f, 21.3f, 22.2f);
            KeepStrict("Civic desks", 11.0f, 22.5f, 22.65f, 23.35f);
            KeepStrict("Boards 48.5-54.3", 48.4f, 54.4f, 22.75f, 23.45f);
            KeepStrict("Checkpoint 46", 45.4f, 46.6f, 22.6f, 23.8f);
            KeepStrict("Pack shop", 59.0f, 60.9f, 19.0f, 21.2f);
            KeepWalk("North sidewalk lane", 0.3f, 119.7f, 36.1f, 37.9f);
            KeepWalk("Hardware door", 43.55f, 48.45f, 22.0f, 23.2f);
            KeepWalk("Spur door", 25.4f, 28.9f, 22.0f, 23.2f);
            KeepWalk("Civic desks", 11.0f, 22.5f, 22.65f, 23.35f);
            KeepWalk("Boards 48.5-54.3", 48.4f, 54.4f, 22.8f, 23.4f);
            KeepWalk("Checkpoint 46", 45.4f, 46.6f, 22.6f, 23.8f);
            KeepWalk("Checkpoint 93", 92.3f, 93.7f, 15.8f, 17.2f);
            KeepWalk("Checkpoint 20", 19.3f, 20.7f, 24.3f, 25.7f);
            KeepWalk("Checkpoint 8", 7.3f, 8.7f, 36.3f, 37.7f);
            KeepWalk("Motel walkway lane", 4.0f, 44.0f, 48.3f, 50.0f);
            KeepWalk("Motel room 8 door", 40.3f, 42.7f, 48.5f, 50.2f);
            KeepWalk("Alley corridor", 30.9f, 32.95f, 6.0f, 21.5f);
            KeepWalk("Diner board", 58.5f, 61.5f, 21.3f, 22.2f);
            KeepWalk("Pack shop", 59.0f, 60.9f, 19.0f, 21.2f);

            AshfordRoad();
            AshfordSidewalkSouth();
            AshfordSpurFront();
            AshfordHardwareFront();
            AshfordDinerGap();
            AshfordCarWashFront();
            AshfordAlley();
            AshfordMotel();
            AshfordEastLot();
            AshfordNorthLot();
            AshfordPowerLine();
        }

        private static void AshfordRoad()
        {
            Transform g = Group(_root, "CD_Road", 0, 0, 0, 0f);
            Manhole(g, "CD_Manhole_A", 24.0f, 27.6f, RY, 0.86f);
            Manhole(g, "CD_Manhole_B", 58.4f, 32.6f, RY, 0.80f);
            StormDrain(g, "CD_Drain_S1", 34.0f, 24.24f, RY);
            StormDrain(g, "CD_Drain_N1", 52.0f, 35.76f, RY);
            StormDrain(g, "CD_Drain_N2", 108.0f, 35.76f, RY);
            Puddle(g, "CD_Puddle_RoadA", 30.0f, 33.5f, RY, 0.85f, 0.50f, 15f);
            Puddle(g, "CD_Puddle_RoadB", 84.0f, 25.9f, RY, 0.95f, 0.48f, -10f);
            Puddle(g, "CD_Puddle_RoadC", 108.5f, 32.4f, RY, 0.75f, 0.45f, 20f);
            FlatLine(g, "CD_CrackA1", 40.5f, 33.8f, 42.2f, 34.4f, RY, 0.04f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackA2", 42.2f, 34.4f, 43.8f, 33.9f, RY, 0.03f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackB1", 78.0f, 26.8f, 79.8f, 27.5f, RY, 0.04f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackB2", 79.8f, 27.5f, 81.4f, 27.1f, RY, 0.03f, "D_Crack", 0.006f);
            // motel court bay lines: dressed stalls around the visible stops (x 8 / 15 / 22) and the parked car (28.15..29.85)
            float[] lx = { 6.5f, 9.5f, 13.5f, 16.5f, 27.0f, 31.0f };
            for (int i = 0; i < lx.Length; i++) FlatLine(g, "CD_ParkingLine_" + i, lx[i], 41.0f, lx[i], 45.9f, Court, 0.07f, "D_Paint_White");
            // lane taper far from spawn (south half of the road, x 99..114)
            TrafficCone(g, "CD_Cone_1", 99.8f, 27.2f, RY, false, 0f);
            TrafficCone(g, "CD_Cone_3_Tipped", 101.4f, 28.2f, RY, true, 30f);
            Barricade(g, "CD_Barricade_1", 108.2f, 26.0f, RY, 12f);
            Barricade(g, "CD_Barricade_2", 111.4f, 26.8f, RY, 12f);
        }

        private static void AshfordSidewalkSouth()
        {
            Transform g = Group(_root, "CD_Sidewalk_South", 0, 0, 0, 0f);
            Hydrant(g, "CD_Hydrant_S", 29.35f, 23.55f, F, 20f);
            StreetSignPole(g, "CD_StreetSign_SW", 34.3f, 23.74f, F, 0f);
            ParkingMeter(g, "CD_Meter_1", 35.25f, 23.78f, F, 0f);
            Mailbox(g, "CD_Mailbox_S", 43.2f, 23.72f, F, 0f);
            Bench(g, "CD_BusBench", 85.9f, 23.62f, F, 0f, 1.5f);
            BusStopSign(g, "CD_BusStopSign", 84.85f, 23.78f, F, 0f);
            WeedTuft(g, 62.15f, 22.10f, F, 0.9f, 3);
            WeedTuft(g, 0.62f, 39.6f, 0f, 1.1f, 6);
            // wave 5: second blue mailbox + lidded ash bin at the Spur corner, lidded trash can + newspaper box at the
            // hardware corner, parking sign posts (Spur west corner, hardware east corner) + a street-name pole at the
            // car wash side. All outside every strict keep box; sign posts carry no colliders.
            Mailbox(g, "CD_Mailbox_Spur", 23.30f, 23.72f, F, 0f);
            AshBin(g, "CD_AshBin_Spur", 29.30f, 23.66f, F, 0f, "Furniture_Wrought");
            TrashCan(g, "CD_TrashCan_HW", 57.15f, 23.62f, F, true, "D_Dumpster");
            NewspaperBox(g, "CD_NewsBox_HW", 55.45f, 23.52f, F, 0f, "Furniture_Red");
            ParkingSign(g, "CD_Sign_Parking_SpurW", 9.05f, 23.78f, F, 0f, false, false);
            ParkingSign(g, "CD_Sign_Parking_HW", 54.55f, 23.78f, F, 0f, false, true);   // west of the news box (55.45): clear of the Diner board silhouette (58.5..61.5)
            StreetSignPole(g, "CD_StreetSign_CarWash", 68.05f, 23.78f, F, 0f);
        }

        private static void AshfordSpurFront()
        {
            Transform g = Group(_root, "CD_Spur_Front", 0, 0, 0, 0f);
            // depth pass: framed windows with recessed warm-room backings + curtains / blinds, door porch, cornice fascia, east downpipe
            FramedWindow(g, "CD_Spur_Window_1", 10.6f, 22.0f, 0f, 2.4f, 1.15f, 2.55f, 1, "D_Room_Warm", "D_Window_Casing", 1, "D_Curtain_Cream", 0.34f, 1, 21);
            FramedWindow(g, "CD_Spur_Window_2", 14.0f, 22.0f, 0f, 2.4f, 1.15f, 2.55f, 1, "D_Room_Lit_Soft", "D_Window_Casing", 1, "D_CurtainLit_Rust", 0.30f, -1, 22);
            FramedWindow(g, "CD_Spur_Window_3", 18.8f, 22.0f, 0f, 2.4f, 1.15f, 2.55f, 1, "D_Room_Warm", "D_Window_Casing", 2, "D_Curtain_Rust", 0.17f, 0, 23);
            FramedWindow(g, "CD_Spur_Window_4", 28.8f, 22.0f, 0f, 1.2f, 1.15f, 2.55f, 0, "D_Room_Dim", "D_Window_Casing", 3, "D_Blind", 0.50f, 0, 24);
            SpurPorch(g);
            Cornice(g, "CD_Spur_Fascia", 18.0f, 22.0f, 0f, 19.7f, 4.13f, 4.21f, 0.10f, "Kit_Wood_Dark", "D_Awning_Cream", "Kit_Wood_Dark",
                new[] { -11.4f, -8.4f, -5.4f, -2.4f, 0.4f, 9.4f, 11.3f });
            Downpipe(g, "CD_Spur_Downpipe_E", 29.78f, 22.0f, 0.10f, 4.24f);
            Awning(g, "CD_Awning_Spur_West", 12.3f, 2.98f, 22.0f, 0f, 6.2f, 0.95f, 0.30f, "D_Awning_Rust", "D_Awning_Cream", 4);
            Awning(g, "CD_Awning_Spur_East", 18.8f, 2.96f, 22.0f, 0f, 2.7f, 0.85f, 0.28f, "D_Awning_Rust", "D_Awning_Cream", 2);
            WallAC(g, "CD_Spur_AC_West", 7.55f, 2.62f, 22.0f, 0f);
            Downpipe(g, "CD_Spur_Downpipe_W", 6.15f, 22.0f, 0.10f, 4.24f);
            BladeSign(g, "CD_Spur_BladeSign", 26.28f, 2.86f, 22.0f, 0f, 0.82f, 0.50f, "Ashford_Accent_Rust", "Ashford_Sign_Neon");
            // wall-side clutter west of civic desk 1 (desk span x 11.15..22.35 at z 22.75..23.25)
            Keg(g, "CD_Spur_Keg_A", 6.72f, 22.43f, F, 0f);
            Keg(g, "CD_Spur_Keg_B", 7.34f, 22.46f, F, 0f);
            BeerCrate(g, "CD_Spur_Crate_A", 8.15f, 22.42f, F, 0f, "Furniture_Red", false);
            BeerCrate(g, "CD_Spur_Crate_B", 8.15f, 22.42f, F + 0.28f, 6f, "Furniture_Blue", true);
            SandwichBoard(g, "CD_Spur_Chalkboard", 24.62f, 22.54f, F, -3f, 0.66f, "D_Chalkboard", "D_Awning_Rust");
            // string lights along the curb (poles 6.1 / 25.05 at z 23.55) + tie-backs to the wall
            Post(g, "CD_StringPost_W", 6.1f, 23.55f, F, F + 3.02f, 0.055f);
            Post(g, "CD_StringPost_E", 25.05f, 23.55f, F, F + 3.02f, 0.055f);
            StringLights(g, "CD_Spur_StringLights", 6.1f, 23.55f, F + 2.98f, 25.05f, 23.55f, F + 2.98f, 0.36f, 10, "Kit_Glow_Warm");
            Tube(g, "CD_Spur_StringTieW", new Vector3(6.02f, 3.38f, 22.02f), new Vector3(6.1f, F + 3.07f, 23.55f), 0.024f, "Kit_Trim_Dark", false, false);
            Tube(g, "CD_Spur_StringTieE", new Vector3(25.12f, 3.38f, 22.02f), new Vector3(25.05f, F + 3.07f, 23.55f), 0.024f, "Kit_Trim_Dark", false, false);
            // roof line (top 4.55)
            RoofWaterTank(g, "CD_Spur_RoofTank", 10.2f, 7.2f, 4.55f);
        }

        private static void AshfordHardwareFront()
        {
            Transform g = Group(_root, "CD_Hardware_Front", 0, 0, 0, 0f);
            // depth pass: framed 3x2 windows under both awnings, cornice over the greybox sign bars, west downpipe
            FramedWindow(g, "CD_HW_Window_1", 38.0f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Warm", "D_Window_Casing", 4, null, 0f, 0, 11);
            FramedWindow(g, "CD_HW_Window_2", 41.8f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Lit_Soft", "D_Window_Casing", 4, null, 0f, 0, 12);
            FramedWindow(g, "CD_HW_Window_3", 50.2f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Warm", "D_Window_Casing", 4, null, 0f, 0, 13);
            FramedWindow(g, "CD_HW_Window_4", 54.2f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Dim", "D_Window_Casing", 3, "D_Blind", 0.50f, 0, 14);
            Cornice(g, "CD_Hardware_Cornice", 46.0f, 22.0f, 0f, 12.5f, 3.66f, 4.58f, 0.30f, "Kit_Wood_Dark", "D_Awning_Rust", "D_Awning_Cream",
                new[] { -5.7f, -3.8f, -1.9f, 1.9f, 3.8f, 5.7f });
            Downpipe(g, "CD_Hardware_Downpipe_W", 34.12f, 22.0f, 0.10f, 5.05f);
            Awning(g, "CD_Awning_Hardware_West", 39.85f, 3.02f, 22.0f, 0f, 7.2f, 0.95f, 0.30f, "D_Awning_Rust", "D_Awning_Cream", 4);
            Awning(g, "CD_Awning_Hardware_East", 52.2f, 3.02f, 22.0f, 0f, 7.3f, 0.95f, 0.30f, "D_Awning_Rust", "D_Awning_Cream", 4);
            BladeSign(g, "CD_Hardware_BladeSign", 57.45f, 4.05f, 22.0f, 0f, 0.80f, 0.95f, "Ashford_Accent_Dust", "Ashford_Sign_Neon");
            Downpipe(g, "CD_Hardware_Downpipe_E", 57.86f, 22.0f, 0.10f, 5.05f);
            // wall-side stock west of the door (z <= 22.68, door clearance starts x 43.55)
            PropaneCage(g, "CD_Hardware_PropaneCage", 34.9f, 22.33f, F, 0f);
            LumberStack(g, "CD_Hardware_Lumber", 36.2f, 22.40f, F, 0f);
            SandwichBoard(g, "CD_Hardware_ABoard", 41.15f, 22.80f, F, -4f, 0.66f, "D_Chalkboard", "Ashford_Accent_Rust");
            // wall-side stock east of the door (x >= 48.55)
            SacksPallet(g, "CD_Hardware_Sacks", 51.25f, 22.31f, F, 0f);
            GardenPots(g, "CD_Hardware_GardenPots", 53.6f, 22.40f, F, 0f);
            LeaningLadder(g, "CD_Hardware_Ladder", 54.9f, 22.24f, F, 0f, 1.45f);
            // roof line (top 5.35)
            Chimney(g, "CD_Hardware_Chimney", 55.2f, 8.0f, 5.35f, 0.8f, 1.2f, "Ashford_Wall_Secondary");
        }

        private static void AshfordDinerGap()
        {
            // gap x 58..62: front z 21.4..22 = diner board + pack shop (z >= 19.4); patio sits in z 13.5..18.9
            Transform g = Group(_root, "CD_Diner_Gap", 0, 0, 0, 0f);
            Dumpster(g, "CD_Diner_Dumpster", 58.48f, 6.6f, 0f, 90f, 1.55f, 0.95f, 1.05f, true);
            TrashBag(g, "CD_Diner_BagA", 59.25f, 6.05f, 0f, 1.0f, 20f);
            CafeSet(g, "CD_Diner_CafeSet", 60.0f, 15.0f, 0f, 20f, "D_Awning_Rust");
            PlanterBox(g, "CD_Diner_PlanterA", 61.62f, 14.6f, 0f, 90f, 0.95f, 0.45f, 0.5f, 21, true);
            SandwichBoard(g, "CD_Diner_MenuBoard", 61.1f, 18.55f, 0f, 175f, 0.60f, "D_Chalkboard", "D_Awning_Cream");
        }

        private static void AshfordCarWashFront()
        {
            Transform g = Group(_root, "CD_CarWash_Front", 0, 0, 0, 0f);
            // depth pass: framed coin-office window (existing pane is 5 cm proud of the wall -> zBase 0.035)
            FramedWindow(g, "CD_CarWash_OfficeWin", 63.8f, 22.0f, 0f, 1.6f, 1.10f, 2.60f, 0, "D_Room_Warm", "D_Window_Casing", 4, null, 0f, 0, 31, 0.035f);
            float[] bayX = { 65f, 73f, 81f };
            for (int b = 0; b < 3; b++)
            {
                for (int i = 0; i < 2; i++) Box(g, "CD_Bay" + (b + 1) + "_Slat" + i, bayX[b] + 2.5f, 1.15f + i * 1.35f, 22.05f, 4.70f, 0.07f, 0.03f, "Kit_Trim_Dark");
                Box(g, "CD_Bay" + (b + 1) + "_Plate", bayX[b] + 2.5f, 3.86f, 22.10f, 0.36f, 0.28f, 0.03f, "Ashford_Accent_Dust");
                Box(g, "CD_Bay" + (b + 1) + "_PlateBar", bayX[b] + 2.5f, 3.86f, 22.12f, 0.22f, 0.10f, 0.012f, "Kit_Trim_Dark", false, 0, 0, 0, false);
            }
            // pier 70..73: bench + soda machine (colliders end at z <= 22.78, lane z 22.78..24 stays 1.2 m clear)
            Bench(g, "CD_CarWash_Bench", 71.05f, 22.42f, F, 0f, 1.3f);
            VendingMachine(g, "CD_CarWash_Vending", 72.52f, 22.40f, F, 0f, "D_Vending_Cream", "Ashford_Accent_Rust", "Kit_Glow_Warm");
            // pier 78.25..80.75: newspaper boxes
            NewspaperBox(g, "CD_CarWash_NewsA", 78.95f, 22.23f, F, 0f, "Furniture_Blue");
            // wave 5: lidded trash can + express parcel drop box on the curb side east of the news box (x 80..82.5, z ~23.6)
            TrashCan(g, "CD_TrashCan_CarWash", 80.35f, 23.62f, F, true, "D_Dumpster");
            ExpressBox(g, "CD_ExpressBox_CarWash", 82.15f, 23.52f, F, 0f, "D_Mailbox_Blue");
            // roof line (top 5.60)
            RoofHVAC(g, "CD_CarWash_RoofHVAC", 69.5f, 14.0f, 5.60f, 0f);
            Cyl(g, "CD_CarWash_Stack", 65.5f, 5.60f, 18.2f, 0.44f, 2.3f, "Kit_Metal_Rust");
            Cyl(g, "CD_CarWash_StackCap", 65.5f, 7.86f, 18.2f, 0.62f, 0.10f, "Kit_Trim_Dark");
        }

        private static void AshfordAlley()
        {
            // alley x 30..34, z 6..22; still at 33.2/12.0 with its 2.5 m zone kept clear; corridor x 30.9..33.0
            Transform g = Group(_root, "CD_Alley", 0, 0, 0, 0f);
            Dumpster(g, "CD_Alley_Dumpster", 33.53f, 6.95f, F, 270f, 1.50f, 0.90f, 1.05f, true);
            TrashBag(g, "CD_Alley_BagA", 32.72f, 6.62f, F, 1.0f, 20f);
            TireStack(g, "CD_Alley_Tires", 30.55f, 7.3f, F, 0f, 3);
            LeaningPallet(g, "CD_Alley_PalletLean", 30.0f, 8.6f, F, 90f);
            FireEscape(g, "CD_Alley_FireEscape", 34.0f, 17.9f, 270f, 4.05f, 1.35f);
            Graffiti(g, "CD_Alley_Graffiti_W1", 30.0f, 16.9f, 90f, 0.45f, 1.55f, 1.60f, 3);
            Graffiti(g, "CD_Alley_Graffiti_W3", 30.0f, 8.95f, 90f, 0.45f, 1.25f, 1.40f, 7);
            Puddle(g, "CD_Alley_PuddleA", 31.3f, 16.9f, F, 0.55f, 0.42f, 10f);
        }

        private static void AshfordMotel()
        {
            Transform g = Group(_root, "CD_Motel", 0, 0, 0, 0f);
            // front wall z = 50 (facing south, yaw 180): AC units under the windows (x = c + 1.5) + door mats
            for (int r = 1; r <= 8; r++)
            {
                float c = 4f + (r - 0.5f) * 5f;
                WallAC(g, "CD_Motel_AC_Room" + r, c + 1.5f, 0.50f, 50.0f, 180f);
                Flat(g, "CD_Motel_Mat_Room" + r, c, 49.55f, F, 0.85f, 0.50f, "Kit_Trim_Dark", 0f, 0.02f);
                Flat(g, "CD_Motel_MatInset_Room" + r, c, 49.55f, F + 0.020f, 0.66f, 0.32f, "D_Mat_Coir", 0f, 0.008f);
            }
            // depth pass: framed 2x2 windows with warm backings + varied curtains / blinds (2 lit: rooms 3, 7), walkway architecture
            string[] mBack = { "D_Room_Warm", "D_Room_Dim", "D_Room_Lit", "D_Room_Dim", "D_Room_Warm", "D_Room_Dim", "D_Room_Lit_Soft", "D_Room_Warm" };
            int[] mDress = { 1, 3, 1, 1, 2, 2, 1, 1 };
            string[] mCurt = { "D_Curtain_Cream", "D_Blind", "D_CurtainLit_Rust", "D_Curtain_Teal", "D_Curtain_Rose", "D_Curtain_Olive", "D_CurtainLit_Cream", "D_Curtain_Blue" };
            float[] mFrac = { 0.38f, 0.55f, 0.36f, 0.44f, 0.20f, 0.20f, 0.42f, 0.40f };
            int[] mDir = { -1, 0, 1, -1, 0, 0, -1, 1 };
            for (int r = 0; r < 8; r++)
            {
                float c = 4f + (r + 0.5f) * 5f;
                FramedWindow(g, "CD_Motel_Window_Room" + (r + 1), c + 1.5f, 50.0f, 180f, 1.2f, 1.20f, 2.20f, 0, mBack[r], "D_Window_Casing", mDress[r], mCurt[r], mFrac[r], mDir[r], 40 + r);
            }
            MotelWalkwayDepth(g, false);
            // parking court (top y 0.02)
            PylonSign(g, "CD_Motel_PylonSign", 5.4f, 38.98f, Court, 180f, "Ashford_Accent_Rust", "Ashford_Accent_Dust", "Kit_Trim_Dark", "Ashford_Sign_Neon");
            Tree(g, "CD_Motel_Tree_A", 13.5f, 38.78f, Court, 0.95f, 1);
            Tree(g, "CD_Motel_Tree_B", 35.5f, 38.78f, Court, 0.90f, 2);
            Puddle(g, "CD_Motel_CourtPuddle", 33.5f, 42.6f, Court, 1.00f, 0.55f, 5f);
            // covered walkway (top y 0.10)
            LuggageCart(g, "CD_Motel_LuggageCart", 5.1f, 49.25f, F, 180f);
            Bench(g, "CD_Motel_SmokingBench", 17.35f, 47.95f, F, 0f, 1.5f);
            PlanterBox(g, "CD_Motel_PlanterA", 12.6f, 47.80f, F, 0f, 1.0f, 0.5f, 0.5f, 11, true);
            // wave 5: lidded trash can + red hydrant on the motel court edge (z ~38.4, outside the z 48.3..50 walkway lane;
            // the hydrant sits 0.2 m clear of the House_54 west/front volume at x 41.71 / z 38.76)
            TrashCan(g, "CD_TrashCan_Motel", 10.75f, 38.42f, Court, true, "D_Dumpster");
            Hydrant(g, "CD_Hydrant_Motel", 41.05f, 38.38f, Court, 20f);
            // roof (top y 3.55)
        }

        private static void AshfordEastLot()
        {
            // east strip x 90..120: stations / stash at z >= 19.2, lane B slab z 13.2..16.2
            Transform g = Group(_root, "CD_East_Lot", 0, 0, 0, 0f);
            PickupTruck(g, "CD_East_Pickup", 103.6f, 17.9f, 0f, 0f, "D_Car_Teal");
            Dumpster(g, "CD_East_Dumpster", 91.6f, 19.0f, 0f, 0f, 1.50f, 0.95f, 1.00f, true);
            TrashBag(g, "CD_East_BagA", 92.55f, 18.85f, 0f, 0.95f, 30f);
            PhoneBooth(g, "CD_East_PhoneBooth", 90.85f, 20.75f, 0f, 0f, "Ashford_Sign_Neon");
            OilDrum(g, "CD_East_Drum_A", 116.3f, 19.0f, 0f, 0f, "D_Drum_Blue", false);
            OilDrum(g, "CD_East_Drum_B", 116.95f, 19.65f, 0f, 0f, "Kit_Metal_Rust", false);
            OilDrum(g, "CD_East_Drum_C", 117.0f, 18.35f, 0f, 0f, "D_Drum_Blue", false);
            WeedTuft(g, 119.32f, 17.2f, 0f, 1.0f, 51);
        }

        private static void AshfordNorthLot()
        {
            Transform g = Group(_root, "CD_North_Lot", 0, 0, 0, 0f);
            // junk in the gap between House_54 (ends x 52.61) and House_06 (starts x 58.13)
            FenceRun(g, "CD_North_WaterTowerFence", 105.0f, 48.2f, 110.8f, 48.2f, 0f, 1.8f, 3);
        }

        private static void AshfordPowerLine()
        {
            Transform g = Group(_root, "CD_PowerLine", 0, 0, 0, 0f);
            float[] px = { 3.4f, 24.3f, 41.9f, 64.6f, 90.2f };
            float[] wireZ = { 0.80f, -0.80f };
            for (int i = 0; i < px.Length; i++) PowerPole(g, "CD_PowerPole_" + (i + 1), px[i], 23.72f, F);
            for (int w = 0; w < wireZ.Length; w++)
                for (int i = 0; i < px.Length - 1; i++)
                    Tube(g, "CD_Wire_" + w + "_" + i, new Vector3(px[i], F + 7.36f, 23.72f + wireZ[w]), new Vector3(px[i + 1], F + 7.36f, 23.72f + wireZ[w]), 0.028f, "Kit_Trim_Dark", false, false);
        }

        // =====================================================================================================
        //  CITY_B layout
        // =====================================================================================================
        private static void DressingCityB()
        {
            KeepStrict("Hardware door", 47.55f, 52.45f, 22.22f, 23.2f);
            KeepStrict("Bar door", 65.8f, 69.3f, 22.22f, 23.2f);
            KeepStrict("Storefront service door", 30.2f, 33.7f, 22.22f, 23.2f);
            // depth pass: doorway corridor only (walk keep for colliders below unchanged) - see Ashford note
            KeepStrict("Motel room 1 door", 72.0f, 73.0f, 49.4f, 52.0f);
            KeepStrict("Alley mouth", 34.2f, 37.8f, 21.2f, 23.4f);
            KeepStrict("Alley still 2.5m", 34.05f, 37.95f, 9.7f, 14.55f);
            KeepStrict("Civic desks", 73.6f, 78.0f, 22.65f, 23.35f);
            KeepStrict("Boards 80.5-86.3", 80.4f, 86.4f, 22.75f, 23.45f);
            KeepWalk("North sidewalk lane", 0.3f, 119.7f, 36.1f, 37.9f);
            KeepWalk("Hardware door", 47.55f, 52.45f, 22.0f, 23.2f);
            KeepWalk("Bar door", 65.8f, 69.3f, 22.0f, 23.2f);
            KeepWalk("Civic desks", 73.6f, 78.0f, 22.65f, 23.35f);
            KeepWalk("Boards 80.5-86.3", 80.4f, 86.4f, 22.8f, 23.4f);
            KeepWalk("Checkpoint 76", 75.3f, 76.7f, 36.3f, 37.7f);
            KeepWalk("Checkpoint 96", 95.3f, 96.7f, 36.3f, 37.7f);
            KeepWalk("Checkpoint 112", 111.3f, 112.7f, 36.3f, 37.7f);
            KeepWalk("Motel walkway lane", 70.0f, 110.0f, 48.3f, 50.0f);
            KeepWalk("Motel room 1 door", 71.3f, 73.7f, 48.5f, 50.2f);
            KeepWalk("Alley corridor", 34.9f, 37.05f, 6.0f, 21.5f);
            KeepWalk("Alley 2.5m", 34.7f, 37.3f, 9.5f, 14.9f);

            CityBRoad();
            CityBSidewalk();
            CityBStorefront();
            CityBBarFront();
            CityBHardwareFront();
            CityBGap();
            CityBAlley();
            CityBMotel();
            CityBEastLot();
            CityBNorthLot();
            CityBPowerLine();
        }

        private static void CityBRoad()
        {
            Transform g = Group(_root, "CD_Road", 0, 0, 0, 0f);
            Manhole(g, "CD_Manhole_A", 24.0f, 27.8f, RY, 0.86f);
            Manhole(g, "CD_Manhole_B", 60.0f, 32.4f, RY, 0.80f);
            StormDrain(g, "CD_Drain_S1", 30.0f, 24.24f, RY);
            StormDrain(g, "CD_Drain_N1", 50.0f, 35.76f, RY);
            StormDrain(g, "CD_Drain_N2", 104.0f, 35.76f, RY);
            Puddle(g, "CD_Puddle_RoadA", 34.0f, 33.2f, RY, 0.85f, 0.50f, 15f);
            Puddle(g, "CD_Puddle_RoadB", 76.0f, 25.9f, RY, 0.95f, 0.48f, -10f);
            Puddle(g, "CD_Puddle_RoadC", 110.0f, 32.6f, RY, 0.75f, 0.45f, 20f);
            FlatLine(g, "CD_CrackA1", 38.0f, 33.6f, 39.8f, 34.2f, RY, 0.04f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackA2", 39.8f, 34.2f, 41.4f, 33.8f, RY, 0.03f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackB1", 70.0f, 26.6f, 71.8f, 27.2f, RY, 0.04f, "D_Crack", 0.006f);
            FlatLine(g, "CD_CrackB2", 71.8f, 27.2f, 73.4f, 26.8f, RY, 0.03f, "D_Crack", 0.006f);
            // motel court bay lines: existing wheel stops x 74 / 88 / 102 and parked car x 94.2..95.8
            float[] lx = { 72.5f, 75.5f, 92.5f, 97.5f, 100.5f, 103.5f };
            for (int i = 0; i < lx.Length; i++) FlatLine(g, "CD_ParkingLine_" + i, lx[i], 41.0f, lx[i], 45.9f, Court, 0.07f, "D_Paint_White");
            TrafficCone(g, "CD_Cone_1", 99.8f, 27.2f, RY, false, 0f);
            TrafficCone(g, "CD_Cone_3_Tipped", 101.4f, 28.2f, RY, true, 30f);
            Barricade(g, "CD_Barricade_1", 108.2f, 26.0f, RY, 12f);
            Barricade(g, "CD_Barricade_2", 111.4f, 26.8f, RY, 12f);
        }

        private static void CityBSidewalk()
        {
            Transform g = Group(_root, "CD_Sidewalk", 0, 0, 0, 0f);
            Hydrant(g, "CD_Hydrant_S", 58.6f, 23.55f, F, 20f);
            StreetSignPole(g, "CD_StreetSign_SW", 37.6f, 23.74f, F, 0f);
            ParkingMeter(g, "CD_Meter_1", 44.0f, 23.78f, F, 0f);
            Bench(g, "CD_BusBench", 12.6f, 23.62f, F, 0f, 1.5f);
            BusStopSign(g, "CD_BusStopSign", 11.55f, 23.78f, F, 0f);
            Mailbox(g, "CD_Mailbox_S", 71.25f, 23.72f, F, 0f);
            WeedTuft(g, 5.95f, 22.08f, F, 0.8f, 61);
            WeedTuft(g, 34.1f, 22.08f, F, 0.9f, 62);
            WeedTuft(g, 119.3f, 40.5f, 0f, 1.1f, 71);
            // wave 5 (Red Mesa palette): second teal mailbox at the hardware corner, lidded trash cans at the storefront
            // west corner and on the hardware west wall (x 38.8), terracotta ash bin at the Blue Lantern east corner,
            // newspaper box, coral parking plates at the storefront and hardware east side, street-name pole at the bar
            // east corner. No colliders on the sign posts.
            Mailbox(g, "CD_Mailbox_HW", 46.40f, 23.72f, F, 0f, "Furniture_Teal");
            TrashCan(g, "CD_TrashCan_StoreW", 7.95f, 23.62f, F, true, "Furniture_Terracotta");
            TrashCan(g, "CD_TrashCan_HW_W", 38.80f, 23.64f, F, true, "D_Dumpster");   // alley-mouth strict box ends z 23.4 / x 34.2..37.8
            NewspaperBox(g, "CD_NewsBox_Store", 22.30f, 23.52f, F, 0f, "Furniture_Yellow");
            ParkingSign(g, "CD_Sign_Parking_Store", 26.90f, 23.78f, F, 0f, true, false);
            ParkingSign(g, "CD_Sign_Parking_HW", 54.10f, 23.78f, F, 0f, true, true);
            StreetSignPole(g, "CD_StreetSign_BarE", 90.40f, 23.78f, F, 0f);
            AshBin(g, "CD_AshBin_Bar", 89.30f, 23.66f, F, 0f, "Furniture_Terracotta");
        }

        private static void CityBStorefront()
        {
            // x 6..34, z 8..22 (solid non-enterable); bays 10..15 / 17.5..22.5 / 25..30, office window 7..8.6,
            // service door 31.4..32.5, change machine 6.3..6.95, bollards 9.0 / 33.0 (z 22.75), sign tower 19..31 (y 5.2+)
            Transform g = Group(_root, "CD_Storefront", 0, 0, 0, 0f);
            Awning(g, "CD_Awning_Store_Bay1", 12.35f, 4.32f, 22.0f, 0f, 4.60f, 1.00f, 0.32f, "D_Awning_Teal", "D_Awning_Cream", 4);
            Awning(g, "CD_Awning_Store_Bay2", 19.95f, 4.32f, 22.0f, 0f, 4.60f, 1.00f, 0.32f, "D_Awning_Coral", "D_Awning_Cream", 4);
            Awning(g, "CD_Awning_Store_Bay3", 27.6f, 4.32f, 22.0f, 0f, 4.60f, 1.00f, 0.32f, "D_Awning_Teal", "D_Awning_Cream", 4);
            Awning(g, "CD_Awning_Store_Office", 7.8f, 3.05f, 22.0f, 0f, 1.9f, 0.70f, 0.22f, "D_Awning_Coral", "D_Awning_Cream", 3);
            // depth pass: the three roller bays become framed display windows (5-pane mullion grid, kick panel, warm
            // backing, shelf + goods silhouettes, projecting header shadow bar) - replaces the old black slat/plate overlay.
            DisplayBay(g, "CD_Store_Bay1", 10f, 15f, 22.0f, 0.10f, 3.70f, "D_Window_Casing", "CityB_Accent_A", "D_Room_Warm", 0, null, 61);
            DisplayBay(g, "CD_Store_Bay2", 17.5f, 22.5f, 22.0f, 0.10f, 3.70f, "D_Window_Casing", "CityB_Accent_B", "D_Room_Lit_Soft", 1, "D_BlindLit", 62);
            DisplayBay(g, "CD_Store_Bay3", 25f, 30f, 22.0f, 0.10f, 3.70f, "D_Window_Casing", "CityB_Accent_A", "D_Room_Dim", 2, "D_Curtain_Teal", 63);
            // framed office window (old pane is 5 cm proud -> zBase 0.035) + parapet cornices left and right of the sign tower
            FramedWindow(g, "CD_Store_OfficeWin", 7.8f, 22.0f, 0f, 1.6f, 1.10f, 2.60f, 0, "D_Room_Warm", "D_Window_Casing", 5, "D_Blind", 0.45f, 0, 64, 0.035f);
            Cornice(g, "CD_Store_Cornice_W", 12.475f, 22.0f, 0f, 12.85f, 4.62f, 5.34f, 0.16f, "Kit_Wood_Dark", "CityB_Accent_A", "D_Awning_Cream",
                new[] { -5.875f, -2.775f, -0.075f, 2.725f, 5.425f, 6.025f });
            Cornice(g, "CD_Store_Cornice_E", 32.5f, 22.0f, 0f, 2.9f, 4.62f, 5.34f, 0.16f, "Kit_Wood_Dark", "CityB_Accent_B", "D_Awning_Cream",
                new[] { -0.9f, 0f, 0.9f });
            VendingMachine(g, "CD_Store_Vending", 23.75f, 22.40f, F, 0f, "D_Vending_Cream", "CityB_Accent_A", "CityB_Sign_Neon");
            NewspaperBox(g, "CD_Store_NewsA", 16.05f, 22.23f, F, 0f, "Furniture_Blue");
            // roof line (body top 5.60)
            RoofHVAC(g, "CD_Store_RoofHVAC", 12.5f, 15.5f, 5.60f, 0f);
            Cyl(g, "CD_Store_VentStack", 28.0f, 5.60f, 13.5f, 0.45f, 2.4f, "Kit_Metal_Rust");
            Cyl(g, "CD_Store_VentStackCap", 28.0f, 7.96f, 13.5f, 0.64f, 0.10f, "Kit_Trim_Dark");
            StorefrontRedMesa(g);   // wave 3: chilli ristras under the bay awnings + 2 cactus pots
        }

        private static void CityBBarFront()
        {
            // Blue Lantern x 66..90, z 2..22; door x 67..68.1 (leaf 68.1..69.15), windows 74..76.4 / 84..86.4,
            // sign prop x 66.5..73 y 3.05..4.05
            Transform g = Group(_root, "CD_Bar_Front", 0, 0, 0, 0f);
            // depth pass: framed 3-pane windows under both awnings, cornice fascia, west downpipe
            FramedWindow(g, "CD_Bar_Window_1", 75.2f, 22.0f, 0f, 2.4f, 1.15f, 2.55f, 1, "D_Room_Lit_Soft", "D_Window_Casing", 1, "D_CurtainLit_Rust", 0.30f, -1, 71);
            FramedWindow(g, "CD_Bar_Window_2", 85.2f, 22.0f, 0f, 2.4f, 1.15f, 2.55f, 1, "D_Room_Warm", "D_Window_Casing", 2, "D_Curtain_Teal", 0.17f, 0, 72);
            Cornice(g, "CD_Bar_Fascia", 78.0f, 22.0f, 0f, 23.6f, 4.14f, 4.24f, 0.10f, "Kit_Wood_Dark", "CityB_Accent_B", "D_Awning_Cream",
                new[] { -4.0f, -0.5f, 3.0f, 6.5f, 10.0f, 11.4f });
            Downpipe(g, "CD_Bar_Downpipe_W", 66.14f, 22.0f, 0.10f, 4.24f);
            Awning(g, "CD_Awning_Bar_W1", 75.2f, 2.98f, 22.0f, 0f, 2.7f, 0.85f, 0.28f, "D_Awning_Teal", "D_Awning_Coral", 3);
            Awning(g, "CD_Awning_Bar_W2", 85.2f, 2.98f, 22.0f, 0f, 2.7f, 0.85f, 0.28f, "D_Awning_Teal", "D_Awning_Coral", 3);
            WallAC(g, "CD_Bar_AC_Mid", 80.0f, 2.55f, 22.0f, 0f);
            Downpipe(g, "CD_Bar_Downpipe_E", 89.85f, 22.0f, 0.10f, 4.24f);
            BladeSign(g, "CD_Bar_BladeSign", 69.55f, 2.80f, 22.0f, 0f, 0.80f, 0.46f, "CityB_Accent_B", "CityB_Sign_Neon");
            SandwichBoard(g, "CD_Bar_Chalkboard", 70.15f, 22.54f, F, 4f, 0.64f, "D_Chalkboard", "CityB_Accent_A");
            BeerCrate(g, "CD_Bar_Crate_A", 88.55f, 22.42f, F, -6f, "CityB_Accent_B", false);
            BeerCrate(g, "CD_Bar_Crate_B", 89.1f, 22.42f, F + 0.28f, 4f, "Furniture_Blue", true);
            Post(g, "CD_StringPost_W", 70.2f, 23.55f, F, F + 3.02f, 0.055f);
            Post(g, "CD_StringPost_E", 88.4f, 23.55f, F, F + 3.02f, 0.055f);
            StringLights(g, "CD_Bar_StringLights", 70.2f, 23.55f, F + 2.98f, 88.4f, 23.55f, F + 2.98f, 0.34f, 9, "Kit_Glow_Warm");
            Tube(g, "CD_Bar_StringTieW", new Vector3(70.25f, 3.38f, 22.02f), new Vector3(70.2f, F + 3.07f, 23.55f), 0.024f, "Kit_Trim_Dark", false, false);
            Tube(g, "CD_Bar_StringTieE", new Vector3(88.35f, 3.38f, 22.02f), new Vector3(88.4f, F + 3.07f, 23.55f), 0.024f, "Kit_Trim_Dark", false, false);
            // roof line (top 4.55)
            RoofWaterTank(g, "CD_Bar_RoofTank", 84.0f, 6.5f, 4.55f);
            BarFrontRedMesa(g);   // wave 3: cantina wall decor (wheels, sun plate, sign, sombrero, ristras, lanterns) + trough + cactus pots
        }

        private static void CityBHardwareFront()
        {
            // x 38..62, z 4..22; door 48.75..51.25 (leaves 47.5..48.7 / 51.3..52.5), windows 40.4..43.6 / 53.6..56.8,
            // sign prop x 44..56 y 3.7..4.7
            Transform g = Group(_root, "CD_Hardware_Front", 0, 0, 0, 0f);
            // depth pass: framed 3x2 windows, cornice over the greybox sign bars, west downpipe
            FramedWindow(g, "CD_HW_Window_1", 42.0f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Warm", "D_Window_Casing", 4, null, 0f, 0, 81);
            FramedWindow(g, "CD_HW_Window_2", 55.2f, 22.0f, 0f, 3.2f, 1.10f, 2.90f, 1, "D_Room_Lit_Soft", "D_Window_Casing", 4, null, 0f, 0, 82);
            Cornice(g, "CD_Hardware_Cornice", 50.0f, 22.0f, 0f, 12.5f, 3.66f, 4.58f, 0.30f, "Kit_Wood_Dark", "CityB_Accent_A", "D_Awning_Cream",
                new[] { -5.8f, -3.4f, -0.6f, 1.6f, 4.0f, 5.8f });
            Downpipe(g, "CD_Hardware_Downpipe_W", 38.12f, 22.0f, 0.10f, 5.05f);
            WallAC(g, "CD_Hardware_AC_W", 41.9f, 3.05f, 22.0f, 0f);
            Downpipe(g, "CD_Hardware_Downpipe_E", 61.86f, 22.0f, 0.10f, 5.05f);
            PropaneCage(g, "CD_Hardware_PropaneCage", 38.85f, 22.33f, F, 0f);
            LumberStack(g, "CD_Hardware_Lumber", 40.2f, 22.40f, F, 0f);
            SandwichBoard(g, "CD_Hardware_ABoard", 45.2f, 22.80f, F, -4f, 0.66f, "D_Chalkboard", "CityB_Accent_A");
            SacksPallet(g, "CD_Hardware_Sacks", 54.85f, 22.31f, F, 0f);
            GardenPots(g, "CD_Hardware_GardenPots", 56.65f, 22.40f, F, 0f);
            LeaningLadder(g, "CD_Hardware_Ladder", 58.3f, 22.24f, F, 0f, 1.45f);
            // roof line (top 5.35)
            Chimney(g, "CD_Hardware_Chimney", 58.5f, 8.5f, 5.35f, 0.8f, 1.3f, "CityB_Wall_Secondary");
        }

        private static void CityBGap()
        {
            // gap x 62..66: CardRoom station z 19.3, Protection z 10.6 (box z 10.88..11.92), ChopRoom z 15.0 -> free z 5..9.6
            Transform g = Group(_root, "CD_Gap", 0, 0, 0, 0f);
            Dumpster(g, "CD_Gap_Dumpster", 63.4f, 5.8f, 0f, 0f, 1.50f, 0.90f, 1.00f, true);
            TrashBag(g, "CD_Gap_BagA", 64.3f, 5.55f, 0f, 1.0f, 20f);
            LeaningPallet(g, "CD_Gap_PalletLean", 62.0f, 8.0f, 0f, 90f);
            GapRedMesa(g);   // wave 3: leaning wagon wheel + cactus pot + 2 barrels in the free z 7..9.8 strip
        }

        private static void CityBAlley()
        {
            // alley x 34..38, z 6..22; still at 37.2/12.0 (2.5 m zone clear); dumpster 34.15..35.45 z 19..20.1,
            // TrashCollector 36.89..37.95 z 19.17..19.96, TrashBag 34.62..35.22 z 20.26..20.84, ChemStation 37.33..37.95 z 15.6..17
            Transform g = Group(_root, "CD_Alley", 0, 0, 0, 0f);
            Dumpster(g, "CD_Alley_Dumpster", 37.55f, 6.95f, F, 270f, 1.50f, 0.90f, 1.05f, true);
            TrashBag(g, "CD_Alley_BagA", 36.72f, 6.6f, F, 1.0f, 20f);
            TrashBag(g, "CD_Alley_BagB", 36.68f, 7.05f, F, 0.82f, 70f);
            TireStack(g, "CD_Alley_Tires", 34.6f, 7.3f, F, 0f, 3);
            LeaningPallet(g, "CD_Alley_PalletLean", 34.0f, 8.6f, F, 90f);
            FireEscape(g, "CD_Alley_FireEscape", 38.0f, 18.0f, 270f, 4.05f, 1.35f);
            BladeSign(g, "CD_Alley_NeonBlade", 38.0f, 2.66f, 17.15f, 270f, 0.62f, 0.42f, "CityB_Accent_B", "CityB_Sign_Neon");
            Graffiti(g, "CD_Alley_Graffiti_W1", 34.0f, 17.72f, 90f, 0.50f, 1.15f, 1.45f, 13);
            Graffiti(g, "CD_Alley_Graffiti_W2", 34.0f, 8.95f, 90f, 0.50f, 1.25f, 1.40f, 15);
            Graffiti(g, "CD_Alley_Graffiti_E1", 38.0f, 8.55f, 270f, 0.45f, 1.25f, 1.50f, 17);
            Puddle(g, "CD_Alley_PuddleA", 35.15f, 16.9f, F, 0.55f, 0.42f, 8f);
        }

        private static void CityBMotel()
        {
            // motel x 70..110, z 50..56; room 1 = player (door 72..73), closed doors rooms 3/5/7 at 77.5 / 87.5 / 97.5,
            // windows rooms 1/3/5/7 x c+0.9..c+2.1 (c = 72.5 / 82.5 / 92.5 / 102.5)
            Transform g = Group(_root, "CD_Motel", 0, 0, 0, 0f);
            float[] rc = { 72.5f, 82.5f, 92.5f, 102.5f };
            for (int i = 0; i < 4; i++)
            {
                float c = rc[i];
                WallAC(g, "CD_Motel_AC_Room" + (i * 2 + 1), c + 1.5f, 0.50f, 50.0f, 180f);
                Flat(g, "CD_Motel_Mat_Room" + (i * 2 + 1), c, 49.55f, F, 0.85f, 0.50f, "Kit_Trim_Dark", 0f, 0.02f);
                Flat(g, "CD_Motel_MatInset_Room" + (i * 2 + 1), c, 49.55f, F + 0.020f, 0.66f, 0.32f, "D_Mat_Coir", 0f, 0.008f);
            }
            // depth pass: framed 2x2 windows on rooms 1/3/5/7 (2 lit: rooms 3, 7) + walkway architecture
            string[] mBack = { "D_Room_Warm", "D_Room_Lit", "D_Room_Dim", "D_Room_Lit_Soft" };
            int[] mDress = { 1, 1, 3, 1 };
            string[] mCurt = { "D_Curtain_Teal", "D_CurtainLit_Cream", "D_Blind", "D_CurtainLit_Teal" };
            float[] mFrac = { 0.38f, 0.36f, 0.55f, 0.42f };
            int[] mDir = { -1, 1, 0, -1 };
            for (int i = 0; i < 4; i++)
                FramedWindow(g, "CD_Motel_Window_Room" + (i * 2 + 1), rc[i] + 1.5f, 50.0f, 180f, 1.2f, 1.20f, 2.20f, 0, mBack[i], "D_Window_Casing", mDress[i], mCurt[i], mFrac[i], mDir[i], 90 + i);
            MotelWalkwayDepth(g, true);
            Box(g, "CD_Motel_IceSign", 91.05f, 1.06f, 49.185f, 0.70f, 0.28f, 0.03f, "D_Paint_White");
            Box(g, "CD_Motel_IceSignBar", 91.05f, 1.06f, 49.167f, 0.42f, 0.09f, 0.012f, "CityB_Accent_A", false, 0, 0, 0, false);
            // court (top 0.02)
            PylonSign(g, "CD_Motel_PylonSign", 69.25f, 38.98f, Court, 180f, "CityB_Accent_B", "CityB_Wall_Primary", "Kit_Trim_Dark", "CityB_Sign_Neon");
            Tree(g, "CD_Motel_Tree_A", 79.5f, 38.78f, Court, 0.95f, 3);
            Tree(g, "CD_Motel_Tree_B", 100.5f, 38.78f, Court, 0.90f, 4);
            Puddle(g, "CD_Motel_CourtPuddle", 84.0f, 42.8f, Court, 0.95f, 0.50f, -8f);
            // walkway (top 0.10)
            LuggageCart(g, "CD_Motel_LuggageCart", 70.6f, 49.2f, F, 180f);
            Bench(g, "CD_Motel_SmokingBench", 79.0f, 47.95f, F, 0f, 1.5f);
            PlanterBox(g, "CD_Motel_PlanterA", 86.6f, 47.80f, F, 0f, 1.0f, 0.5f, 0.5f, 13, true);
            MotelRedMesa(g);   // wave 3: 2 cactus pots on the walkway edge + 2 court saguaros
            // wave 5: terracotta lidded trash can + red hydrant on the motel court edge (z ~38.4, outside the walkway lane)
            TrashCan(g, "CD_TrashCan_Motel", 75.90f, 38.42f, Court, true, "Furniture_Terracotta");
            Hydrant(g, "CD_Hydrant_Motel", 92.60f, 38.38f, Court, 20f);
            // roof (top 3.55)
        }

        private static void CityBEastLot()
        {
            // east strip x 90..120: VapeB (93.6/19.6), VIP (97.4/18.6, door 97.4/20.4), pumpjack x 100.6..108.4 z 8.6..11.4
            Transform g = Group(_root, "CD_East_Lot", 0, 0, 0, 0f);
            PickupTruck(g, "CD_East_Pickup", 104.0f, 17.95f, 0f, 0f, "D_Car_Maroon");
            PhoneBooth(g, "CD_East_PhoneBooth", 90.85f, 20.75f, 0f, 0f, "CityB_Sign_Neon");
            OilDrum(g, "CD_East_Drum_Tipped", 98.95f, 15.1f, 0f, 0f, "D_Drum_Blue", true);
            OilDrum(g, "CD_East_Drum_A", 116.3f, 19.0f, 0f, 0f, "D_Drum_Blue", false);
            OilDrum(g, "CD_East_Drum_B", 116.95f, 19.65f, 0f, 0f, "Kit_Metal_Rust", false);
            FenceRun(g, "CD_East_YardFence", 101.0f, 12.85f, 119.0f, 12.85f, 0f, 1.85f, 8);
            WeedTuft(g, 119.3f, 17.0f, 0f, 1.0f, 92);
        }

        private static void CityBNorthLot()
        {
            Transform g = Group(_root, "CD_North_Lot", 0, 0, 0, 0f);
            Tree(g, "CD_North_Tree_A", 28.0f, 41.0f, 0f, 1.0f, 11);
            Tree(g, "CD_North_Tree_B", 55.0f, 42.5f, 0f, 0.9f, 12);
            OilDrum(g, "CD_North_Drum", 51.8f, 43.4f, 0f, 0f, "D_Drum_Blue", false);
            FenceRun(g, "CD_North_WaterTowerFence", 12.9f, 47.9f, 19.1f, 47.9f, 0f, 1.8f, 3);
            NorthLotRedMesa(g);   // wave 3: 3 saguaros + 2 barrels + crate around the north lot trees
        }

        private static void CityBPowerLine()
        {
            Transform g = Group(_root, "CD_PowerLine", 0, 0, 0, 0f);
            float[] px = { 3.4f, 22.0f, 59.0f, 79.1f, 116.4f };
            float[] wireZ = { 0.80f, -0.80f };
            for (int i = 0; i < px.Length; i++) PowerPole(g, "CD_PowerPole_" + (i + 1), px[i], 23.72f, F);
            for (int w = 0; w < wireZ.Length; w++)
                for (int i = 0; i < px.Length - 1; i++)
                    Tube(g, "CD_Wire_" + w + "_" + i, new Vector3(px[i], F + 7.36f, 23.72f + wireZ[w]), new Vector3(px[i + 1], F + 7.36f, 23.72f + wireZ[w]), 0.028f, "Kit_Trim_Dark", false, false);
        }

    }
}
