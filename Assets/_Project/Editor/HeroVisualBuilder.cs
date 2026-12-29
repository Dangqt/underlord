// HeroVisualBuilder.cs - UNDERLORD Visual Pipeline Phase 2: Hero 3D Model Upgrades & Heartland Horizon (Antigravity).
//
// Menu:  Underlord/Apply Hero 3D Upgrades   (-executeMethod Underlord.EditorTools.HeroVisualBuilder.Apply)
//
// Imports pure-Python sculpted hero .obj models (docs/art/models/build_hero_models.py -> Assets/_Project/Art/Models/Hero/),
// creates PBR URP Lit materials under Assets/_Project/Art/Materials/Hero/ (reusing 1K T_PN_* + 512 T_Micro_* textures),
// and places them under an isolated scene root "Visual_HeroUpgrades" in City_Ashford.unity:
//   1. Prop_Hero_AlleyStill     — riveted copper pot, curved swan-neck pipe, oak condenser barrel with helical worm coil,
//                                 brass pressure gauge, iron handwheel, slatted crate. Disables ONLY the MeshRenderers
//                                 of the superseded primitive cubes/cylinders under Ashford_Geometry/Zone_AlleyStill/Still_Prop
//                                 while preserving ALL colliders, transforms, and Still_Interactable intact.
//   2. Env_Ashford_HorizonTerrain — seamless surrounding heartland plains, distant red-rock mesas, grain silos, and
//                                 east/west highway continuations (eliminates the floating-slab void in aerial views).
//   3. Prop_Hero_HeartlandTree  — faceted low-poly cottonwood trees framing Ashford's perimeter outside the town walls.
//   4. Prop_Hero_PowerPole      — timber utility poles lining the east/west highway approaches into the dusk fog.
//
// Ownership: Antigravity-only. Never touches City_Dressing, Store_Furniture, Scripts, Tests, or gameplay colliders.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class HeroVisualBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string ModelsFolder = "Assets/_Project/Art/Models/Hero";
        public const string HeroMatFolder = "Assets/_Project/Art/Materials/Hero";
        public const string ProcFolder = "Assets/_Project/Art/Textures/Proc";
        public const string MicroFolder = "Assets/_Project/Art/Textures/Micro";
        public const string RootName = "Visual_HeroUpgrades";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string EmissiveShaderName = "Underlord/EmissiveGlow";

        private const StaticEditorFlags HeroStaticFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        private static readonly string[] SupersededStillPrimitives =
        {
            "Still_Base", "Still_Pot", "Still_Neck", "Still_Worm_1", "Still_Worm_2", "Still_Worm_3",
            "Still_CondenserStand", "Still_Condenser", "Still_Crate"
        };

        [MenuItem("Underlord/Apply Hero 3D Upgrades", false, 84)]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HeroVisual] Exit Play Mode before applying hero 3D upgrades.");
                return;
            }

            AssetDatabase.Refresh();
            EnsureFolder(HeroMatFolder);

            Dictionary<string, Material> mats = BuildHeroMaterials();
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_AlleyStill.obj", mats, smoothingAngle: 55f);
            ConfigureHeroModel(ModelsFolder + "/Env_Ashford_HorizonTerrain.obj", mats, smoothingAngle: 28f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_HeartlandTree.obj", mats, smoothingAngle: 22f);
            ConfigureHeroModel(ModelsFolder + "/Prop_Hero_PowerPole.obj", mats, smoothingAngle: 45f);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError("[HeroVisual] could not open " + ScenePath);
                return;
            }

            // Destroy and rebuild ONLY our isolated root Visual_HeroUpgrades
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == RootName) UnityEngine.Object.DestroyImmediate(r);
            }

            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            int placed = 0;

            // 1. Heartland Horizon Terrain Skirt
            GameObject terrainAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Env_Ashford_HorizonTerrain.obj");
            if (terrainAsset != null)
            {
                GameObject go = PrefabUtility.InstantiatePrefab(terrainAsset, scene) as GameObject;
                go.name = "Ashford_HorizonTerrain";
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = Vector3.zero;
                AssignMaterialsByGroupName(go, mats);
                StripCollidersAndMarkStatic(go, HeroStaticFlags);
                placed++;
            }

            // 2. Hero Alley Copper Still (exact Still_Prop origin: 33.2, 0.10, 12.0)
            GameObject stillAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Prop_Hero_AlleyStill.obj");
            int hiddenPrims = 0;
            if (stillAsset != null)
            {
                GameObject go = PrefabUtility.InstantiatePrefab(stillAsset, scene) as GameObject;
                go.name = "Hero_AlleyStill";
                go.transform.SetParent(root.transform, false);
                go.transform.position = new Vector3(33.2f, 0.10f, 12.0f);
                go.transform.rotation = Quaternion.identity;
                AssignMaterialsByGroupName(go, mats);
                StripCollidersAndMarkStatic(go, HeroStaticFlags);
                placed++;

                // Hide ONLY MeshRenderers of superseded primitive geometry (keep colliders & Still_Interactable untouched!)
                hiddenPrims = HideSupersededStillPrimitives(scene);
            }

            // 3. Perimeter Heartland Trees (strictly outside Ashford block x 0..120, z 0..60 to frame horizon & never clash with City_Dressing)
            GameObject treeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Prop_Hero_HeartlandTree.obj");
            if (treeAsset != null)
            {
                Transform treesGroup = new GameObject("Perimeter_Trees").transform;
                treesGroup.SetParent(root.transform, false);
                Vector4[] treeSpecs =
                {
                    // (x, z, yaw, scale) — all safely outside block [-4..124, -4..64]
                    new Vector4(-14f,  46f,  25f, 1.15f),
                    new Vector4(-22f,  14f, 110f, 1.25f),
                    new Vector4(-16f, -12f, 200f, 1.05f),
                    new Vector4( 18f,  74f,  45f, 1.20f),
                    new Vector4( 52f,  78f, 155f, 1.30f),
                    new Vector4( 94f,  75f, 270f, 1.18f),
                    new Vector4(136f,  52f,  80f, 1.22f),
                    new Vector4(142f,  10f, 195f, 1.28f),
                    new Vector4(132f, -14f, 310f, 1.10f),
                    new Vector4( 82f, -16f,  60f, 1.25f),
                    new Vector4( 34f, -18f, 140f, 1.15f),
                    new Vector4(-32f,  68f, 235f, 1.35f),
                };
                for (int i = 0; i < treeSpecs.Length; i++)
                {
                    Vector4 t = treeSpecs[i];
                    GameObject go = PrefabUtility.InstantiatePrefab(treeAsset, scene) as GameObject;
                    go.name = "Perimeter_Tree_" + (i + 1).ToString("00");
                    go.transform.SetParent(treesGroup, false);
                    go.transform.position = new Vector3(t.x, -0.06f, t.y);
                    go.transform.rotation = Quaternion.Euler(0f, t.z, 0f);
                    go.transform.localScale = Vector3.one * t.w;
                    AssignMaterialsByGroupName(go, mats);
                    StripCollidersAndMarkStatic(go, HeroStaticFlags);
                    placed++;
                }
            }

            // 4. Perimeter Highway Utility Poles (east & west approaches outside block)
            GameObject poleAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsFolder + "/Prop_Hero_PowerPole.obj");
            if (poleAsset != null)
            {
                Transform polesGroup = new GameObject("Highway_PowerPoles").transform;
                polesGroup.SetParent(root.transform, false);
                float[] xs = { -16f, -52f, -92f, -138f, 136f, 172f, 214f, 260f };
                for (int i = 0; i < xs.Length; i++)
                {
                    GameObject go = PrefabUtility.InstantiatePrefab(poleAsset, scene) as GameObject;
                    go.name = "Highway_Pole_" + (i + 1).ToString("00");
                    go.transform.SetParent(polesGroup, false);
                    go.transform.position = new Vector3(xs[i], -0.05f, 38.2f);
                    go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                    AssignMaterialsByGroupName(go, mats);
                    StripCollidersAndMarkStatic(go, HeroStaticFlags);
                    placed++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            VisualPipelineTools.EnsureAshfordForceTextAndRoots();
            Debug.Log("[HeroVisual] placed " + placed + " hero objects under " + RootName
                + ", hid " + hiddenPrims + " superseded still primitive renderers (colliders/interactables kept); saved=" + saved);
        }

        private static int HideSupersededStillPrimitives(Scene scene)
        {
            int hidden = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                Transform t = roots[r].transform.Find("Zone_AlleyStill/Still_Prop");
                if (t == null) continue;
                for (int i = 0; i < SupersededStillPrimitives.Length; i++)
                {
                    Transform child = t.Find(SupersededStillPrimitives[i]);
                    if (child == null) continue;
                    MeshRenderer mr = child.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled)
                    {
                        mr.enabled = false;
                        EditorUtility.SetDirty(mr);
                        hidden++;
                    }
                    else if (mr != null && !mr.enabled)
                    {
                        hidden++;
                    }
                }
            }
            return hidden;
        }

        private static Dictionary<string, Material> BuildHeroMaterials()
        {
            Dictionary<string, Material> d = new Dictionary<string, Material>(StringComparer.Ordinal);
            Shader lit = Shader.Find(LitShaderName);
            Shader glow = Shader.Find(EmissiveShaderName);
            if (glow == null) glow = lit;

            // Still materials
            d["M_Still_Copper"] = MakePbrMat("M_Still_Copper", lit, Hex("#B86238"), "Proc", "MetalRust", 2f, 2f, 0.72f, 0.75f, 0.92f, useProc: true);
            d["M_Still_Brass"]  = MakePbrMat("M_Still_Brass",  lit, Hex("#C89B44"), "Micro", "Metal",    3f, 3f, 0.80f, 0.40f, 0.78f, useProc: false);
            d["M_Still_Iron"]   = MakePbrMat("M_Still_Iron",   lit, Hex("#3A3D42"), "Micro", "Metal",    3f, 3f, 0.70f, 0.55f, 0.52f, useProc: false);
            d["M_Still_Dial"]   = MakePbrMat("M_Still_Dial",   lit, Hex("#D0C9BA"), "Micro", "Surface",  2f, 2f, 0.00f, 0.15f, 0.55f, useProc: false);
            d["M_Still_Concrete"] = MakePbrMat("M_Still_Concrete", lit, Hex("#8E877D"), "Proc", "Sidewalk", 2f, 2f, 0.00f, 0.85f, 0.90f, useProc: true);
            d["M_Still_Wood"]     = MakePbrMat("M_Still_Wood",     lit, Hex("#7B5738"), "Proc", "Wood",     2f, 2f, 0.00f, 0.85f, 0.95f, useProc: true);
            d["M_Still_WoodDark"] = MakePbrMat("M_Still_WoodDark", lit, Hex("#473221"), "Proc", "Wood",     2f, 2f, 0.00f, 0.80f, 0.90f, useProc: true);
            d["M_Still_Glass"]    = MakePbrMat("M_Still_Glass",    lit, Hex("#B47A38"), "Micro", "Surface", 2f, 2f, 0.00f, 0.12f, 0.82f, useProc: false);

            // Firebox ember slit
            Material ember = EnsureMat("M_Still_Ember", glow);
            ember.SetColor("_BaseColor", Hex("#FF7B2E"));
            if (ember.HasProperty("_EmissionColor")) ember.SetColor("_EmissionColor", Hex("#FF6A1A") * 2.2f);
            if (ember.HasProperty("_Color")) ember.SetColor("_Color", Hex("#FF7B2E") * 2.0f);
            EditorUtility.SetDirty(ember);
            d["M_Still_Ember"] = ember;

            // Horizon terrain & landmarks (matches Ashford dusk dust/asphalt tones)
            d["M_Horizon_Plains"] = MakePbrMat("M_Horizon_Plains", lit, Hex("#8A6E56"), "Proc", "DustGround", 2.5f, 2.5f, 0.0f, 0.75f, 0.90f, useProc: true);
            d["M_Horizon_Mesa"]   = MakePbrMat("M_Horizon_Mesa",   lit, Hex("#7A5243"), "Proc", "Stucco",     1.5f, 1.5f, 0.0f, 0.85f, 0.85f, useProc: true);
            d["M_Horizon_Road"]   = MakePbrMat("M_Horizon_Road",   lit, new Color(0.50f, 0.49f, 0.50f, 1f), "Proc", "Asphalt", 2.0f, 2.0f, 0.0f, 0.95f, 0.95f, useProc: true);
            d["M_Horizon_Silo"]   = MakePbrMat("M_Horizon_Silo",   lit, Hex("#8C8B88"), "Proc", "Corrugated", 1.0f, 1.0f, 0.55f, 0.75f, 0.85f, useProc: true);

            // Stylized Heartland tree
            d["M_Tree_Bark"]       = MakePbrMat("M_Tree_Bark",       lit, Hex("#5C4634"), "Proc",  "Wood",    2f, 2f, 0.0f, 0.95f, 0.85f, useProc: true);
            d["M_Tree_CanopyMain"] = MakePbrMat("M_Tree_CanopyMain", lit, Hex("#46593C"), "Micro", "Surface", 2f, 2f, 0.0f, 0.35f, 0.24f, useProc: false);
            d["M_Tree_CanopyAlt"]  = MakePbrMat("M_Tree_CanopyAlt",  lit, Hex("#5C6B42"), "Micro", "Surface", 2f, 2f, 0.0f, 0.35f, 0.22f, useProc: false);

            // Utility power pole
            d["M_Pole_Wood"]    = MakePbrMat("M_Pole_Wood",    lit, Hex("#614B38"), "Proc",  "Wood",    1.5f, 1.5f, 0.0f, 0.85f, 0.85f, useProc: true);
            d["M_Pole_Metal"]   = MakePbrMat("M_Pole_Metal",   lit, Hex("#5A5E64"), "Micro", "Metal",   2f,   2f,   0.7f, 0.45f, 0.60f, useProc: false);
            d["M_Pole_Ceramic"] = MakePbrMat("M_Pole_Ceramic", lit, Hex("#9FA8A6"), "Micro", "Surface", 2f,   2f,   0.0f, 0.15f, 0.72f, useProc: false);

            return d;
        }

        private static Material MakePbrMat(string name, Shader lit, Color tint, string folderKind, string surfaceName,
            float tileX, float tileY, float metallic, float bumpScale, float smoothScale, bool useProc)
        {
            Material mat = EnsureMat(name, lit);
            mat.SetColor("_BaseColor", tint);

            string folder = useProc ? ProcFolder : MicroFolder;
            string prefix = useProc ? "T_PN_" : "T_Micro_";
            Texture baseTex = useProc ? AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Base.png") : null;
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Normal.png");
            Texture msTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_MetSmooth.png");
            Texture occTex = AssetDatabase.LoadAssetAtPath<Texture>(folder + "/" + prefix + surfaceName + "_Occ.png");

            mat.SetTexture("_BaseMap", baseTex);
            mat.SetTextureScale("_BaseMap", new Vector2(tileX, tileY));
            if (nrmTex != null)
            {
                mat.SetTexture("_BumpMap", nrmTex);
                mat.SetTextureScale("_BumpMap", new Vector2(tileX, tileY));
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (occTex != null)
            {
                mat.SetTexture("_OcclusionMap", occTex);
                mat.SetFloat("_OcclusionStrength", 0.85f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            if (msTex != null)
            {
                mat.SetTexture("_MetallicGlossMap", msTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothScale);
            mat.SetFloat("_WorkflowMode", 1f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            mat.SetFloat("_ReceiveShadows", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureMat(string name, Shader sh)
        {
            string path = HeroMatFolder + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            return mat;
        }

        private static void ConfigureHeroModel(string assetPath, Dictionary<string, Material> mats, float smoothingAngle)
        {
            ModelImporter imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (imp == null)
            {
                Debug.LogWarning("[HeroVisual] ModelImporter not found for " + assetPath);
                return;
            }
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.isReadable = false;
            imp.generateSecondaryUV = true;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.importNormals = ModelImporterNormals.Calculate;
            imp.normalSmoothingAngle = smoothingAngle;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;

            foreach (KeyValuePair<string, Material> kv in mats)
            {
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            imp.SaveAndReimport();
        }

        private static void AssignMaterialsByGroupName(GameObject go, Dictionary<string, Material> mats)
        {
            MeshRenderer[] mrs = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < mrs.Length; i++)
            {
                MeshRenderer mr = mrs[i];
                string n = mr.gameObject.name;
                Material matched = null;
                foreach (KeyValuePair<string, Material> kv in mats)
                {
                    if (n.EndsWith("_" + kv.Key, StringComparison.Ordinal) || n == kv.Key)
                    {
                        matched = kv.Value;
                        break;
                    }
                }
                if (matched != null)
                {
                    Material[] arr = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                    for (int s = 0; s < arr.Length; s++) arr[s] = matched;
                    mr.sharedMaterials = arr;
                    EditorUtility.SetDirty(mr);
                }
            }
        }

        private static void StripCollidersAndMarkStatic(GameObject go, StaticEditorFlags flags)
        {
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
            Transform[] all = go.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].gameObject.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(all[i].gameObject, flags);
            }
        }

        private static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
