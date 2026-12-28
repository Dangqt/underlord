// CityStructureBuilder.cs - UNDERLORD: procedural F1 (Worley/cellular) city structure for the 6 simulated-only cities.
//
// Menu:  Underlord/Generate F1 Cities        (-executeMethod Underlord.EditorTools.CityStructureBuilder.Build)
//        under hood: BuildAll() loops the 6 cities, BuildCity(id) builds one (millport, st_jude, timberline,
//        cedar_crest, caldera, new_york).
//
// For each of the 6 cities (CityData.sceneName stays empty; Ashford = City_Ashford.unity and Red Mesa = City_B.unity are
// NEVER touched):
//   - layout from the pure core Editor/CityStructureLayout.cs (F1/F2 Worley raster, ring road + arterials, sidewalk
//     dilation, blocks, districts, lots, houses from Resources/Buildings/houses.json, street graph edges, lamps)
//   - scene Assets/_Project/Scenes/City_<PascalId>.unity:
//       CityProc                         root
//         Ground/Ground_Slab             one box, Ashford_Ground_Dirt.mat, top y = 0
//         Roads/Road_####                coarse-merged street rects, boxes y 0..0.028, Kit_Asphalt.mat  (< 300 per city)
//         Sidewalks/Walk_####            coarse-merged sidewalk rects, boxes y 0..0.012, Kit_Concrete_Sidewalk.mat
//         Blocks/BlockPad_####           coarse-merged block pads, boxes y 0..0.018, Kit_Concrete_Sidewalk.mat
//         Lamps/Lamp_####_Pole/_Head     box pole + head (Kit_Trim_Dark.mat), <= 24 per city
//         Lighting/Sun                   one directional light + Ashford dusk RenderSettings (ambient / fog / Sky_Ashford_Dusk)
//         District_<districtId>/House_####_<Key>
//                                        PrefabUtility.InstantiatePrefab of Resources/Buildings/Houses/<Key>.fbx at the
//                                        lot (x, 0.018, z), yaw facing the nearest street, uniform scale; imported
//                                        materials kept; static flags ContributeGI | BatchingStatic | ReflectionProbeStatic;
//                                        no colliders (structure pass only)
//   - layout JSON Assets/_Project/Resources/CityLayouts/<cityId>.json (blocks / lots / houses / district centres + hulls /
//     road rects / street graph / lamps) for later interactable wiring.
//   - log per city: "[CityStructure] <id>: blocks N, districts D/M, lots L, houses H, road rects R, street coverage x%,
//     deterministic hash 0x...; scene Assets/_Project/Scenes/City_<Name>.unity saved"
//
// Editor-only. NOT yet run in the Unity Editor (the offline harness Tools/CityLayoutVerifier verifies the pure layout
// core + the 6-city stats; the two Editor files are compile-checked against the real Unity 6000.7.1f1 assemblies).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class CityStructureBuilder
    {
        public const string SceneFolder = "Assets/_Project/Scenes";
        public const string HousesFolder = "Assets/_Project/Resources/Buildings/Houses";
        public const string HousesJsonPath = "Assets/_Project/Resources/Buildings/houses.json";
        public const string CityAssetsFolder = "Assets/_Project/Data/Core/Cities";
        public const string LayoutsFolder = "Assets/_Project/Resources/CityLayouts";
        public const string MatAsphalt = "Assets/_Project/Art/Materials/Kit_Asphalt.mat";
        public const string MatSidewalk = "Assets/_Project/Art/Materials/Kit_Concrete_Sidewalk.mat";
        public const string MatGround = "Assets/_Project/Art/Materials/Ashford_Ground_Dirt.mat";
        public const string MatGroundAlt = "Assets/_Project/Art/Materials/CityB_Ground_Dirt.mat";
        public const string MatTrimDark = "Assets/_Project/Art/Materials/Kit_Trim_Dark.mat";
        public const string MatSky = "Assets/_Project/Art/Materials/Sky_Ashford_Dusk.mat";

        public const float RoadTop = 0.028f;
        public const float SidewalkTop = 0.012f;
        public const float BlockPadTop = 0.018f;
        public const float HouseY = BlockPadTop;
        public const float GroundMargin = 6f;
        private const StaticEditorFlags ProcStaticFlags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        // Ashford dusk basics (AshfordGreyboxBuilder night preset constants).
        const string NightSunHex = "#8C86D8";
        const string AmbientSkyHex = "#3B2A6B", AmbientEquatorHex = "#7A3F62", AmbientGroundHex = "#2A1830", FogHex = "#4E2B57";
        const float NightSunIntensity = 0.30f, NightSunEulerX = 24f, NightSunEulerY = 150f, NightFogDensity = 0.0080f;

        static Material _asphalt, _sidewalk, _ground, _trim;

        [MenuItem("Underlord/Generate F1 Cities", false, 131)]
        public static void Build()
        {
            BuildAll();
        }

        /// <summary>Builds all 6 procedural cities: layout, scene, layout JSON, log line.</summary>
        public static void BuildAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CityStructure] Exit Play Mode before generating the F1 cities.");
                return;
            }
            string housesJsonFull = FullPath(HousesJsonPath);
            if (!File.Exists(housesJsonFull)) { Debug.LogError("[CityStructure] not found: " + HousesJsonPath); return; }
            HouseCatalog catalog = HouseCatalog.FromJson(File.ReadAllText(housesJsonFull));
            if (catalog.All.Count == 0) { Debug.LogError("[CityStructure] no houses parsed from " + HousesJsonPath); return; }

            string citiesDir = FullPath(CityAssetsFolder);
            List<CityInput> assets = CityAssetReader.ParseDirectory(citiesDir);
            Dictionary<string, CityInput> byId = new Dictionary<string, CityInput>(StringComparer.Ordinal);
            for (int i = 0; i < assets.Count; i++) byId[assets[i].Id] = assets[i];
            List<CityInput> fallback = CityAssetReader.BuiltIn();
            bool usedBuiltIn = false;

            for (int i = 0; i < CityStructureParams.ProceduralCityIds.Length; i++)
            {
                string id = CityStructureParams.ProceduralCityIds[i];
                CityInput city;
                if (!byId.TryGetValue(id, out city))
                {
                    usedBuiltIn = true;
                    for (int f = 0; f < fallback.Count; f++) if (fallback[f].Id == id) city = fallback[f];
                }
                if (city == null) { Debug.LogError("[CityStructure] no CityData found for id '" + id + "'"); continue; }
                BuildCityInternal(city, catalog);
            }
            if (usedBuiltIn) Debug.LogWarning("[CityStructure] some city assets were missing in " + CityAssetsFolder + " - used CityStructureLayout's BuiltIn() fallback (Data/Core/Cities/*.asset untouched).");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CityStructure] done: " + CityStructureParams.ProceduralCityIds.Length + " procedural scenes under " + SceneFolder + ", layouts under " + LayoutsFolder + " (City_Ashford / City_B untouched).");
        }

        /// <summary>Builds one city by id (public entry for tooling).</summary>
        public static void BuildCity(string id)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CityStructure] Exit Play Mode before generating the F1 cities.");
                return;
            }
            if (!CityStructureParams.IsProceduralCity(id))
            {
                Debug.LogError("[CityStructure] '" + id + "' is not a procedural city (allowed: " + string.Join(", ", CityStructureParams.ProceduralCityIds) + "). Ashford and Red Mesa are hand-built and never touched.");
                return;
            }
            string housesJsonFull = FullPath(HousesJsonPath);
            if (!File.Exists(housesJsonFull)) { Debug.LogError("[CityStructure] not found: " + HousesJsonPath); return; }
            HouseCatalog catalog = HouseCatalog.FromJson(File.ReadAllText(housesJsonFull));
            if (catalog.All.Count == 0) { Debug.LogError("[CityStructure] no houses parsed from " + HousesJsonPath); return; }

            CityInput city = null;
            List<CityInput> assets = CityAssetReader.ParseDirectory(FullPath(CityAssetsFolder));
            for (int i = 0; i < assets.Count; i++) if (assets[i].Id == id) city = assets[i];
            if (city == null)
            {
                List<CityInput> fallback = CityAssetReader.BuiltIn();
                for (int i = 0; i < fallback.Count; i++) if (fallback[i].Id == id) city = fallback[i];
            }
            if (city == null) { Debug.LogError("[CityStructure] no CityData input for id '" + id + "'"); return; }
            BuildCityInternal(city, catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // =====================================================================================================
        //  ONE CITY
        // =====================================================================================================
        private static void BuildCityInternal(CityInput city, HouseCatalog catalog)
        {
            LayoutParams p = CityStructureParams.ForCity(city);
            CityLayout layout = CityStructureLayout.Generate(city, catalog, p);
            string sceneName = CityStructureParams.SceneNameFor(city.Id);
            string scenePath = SceneFolder + "/" + sceneName + ".unity";

            // Safety: never overwrite the two hand-built scenes.
            if (scenePath == "Assets/_Project/Scenes/City_Ashford.unity" || scenePath == "Assets/_Project/Scenes/City_B.unity")
            {
                Debug.LogError("[CityStructure] refusing to overwrite hand-built scene " + scenePath);
                return;
            }

            EnsureFolder(LayoutsFolder);
            EnsureFolder(SceneFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            LoadMaterials();
            int warnings = 0;

            GameObject root = new GameObject("CityProc");
            Transform rootT = root.transform;
            rootT.position = Vector3.zero;
            rootT.rotation = Quaternion.identity;
            rootT.localScale = Vector3.one;

            // ---- ground slab ----
            Transform ground = Group("Ground", rootT);
            Box("Ground_Slab", ground, -GroundMargin, layout.WidthM + GroundMargin, -0.5f, 0f, -GroundMargin, layout.HeightM + GroundMargin, _ground);

            // ---- districts (roots exist even before houses) ----
            Transform[] districtRoots = new Transform[layout.Districts.Count];
            for (int d = 0; d < layout.Districts.Count; d++)
            {
                districtRoots[d] = Group("District_" + layout.Districts[d].Id, rootT);
            }

            // ---- roads / sidewalks / block pads ----
            Transform roads = Group("Roads", rootT);
            for (int i = 0; i < layout.RoadRects.Count; i++)
            {
                LayoutRect r = layout.RoadRects[i];
                Box("Road_" + i.ToString("0000"), roads, r.XMin, r.XMax, 0f, RoadTop, r.ZMin, r.ZMax, _asphalt);
            }
            Transform walks = Group("Sidewalks", rootT);
            for (int i = 0; i < layout.SidewalkRects.Count; i++)
            {
                LayoutRect r = layout.SidewalkRects[i];
                Box("Walk_" + i.ToString("0000"), walks, r.XMin, r.XMax, 0f, SidewalkTop, r.ZMin, r.ZMax, _sidewalk);
            }
            Transform blocksT = Group("Blocks", rootT);
            for (int i = 0; i < layout.BlockRects.Count; i++)
            {
                LayoutRect r = layout.BlockRects[i];
                Box("BlockPad_" + i.ToString("0000"), blocksT, r.XMin, r.XMax, 0f, BlockPadTop, r.ZMin, r.ZMax, _sidewalk);
            }

            // ---- lamps ----
            Transform lampsT = Group("Lamps", rootT);
            for (int i = 0; i < layout.Lamps.Count; i++)
            {
                LayoutLamp l = layout.Lamps[i];
                string n = "Lamp_" + i.ToString("000") + "_";
                // pole
                Box(n + "Pole", lampsT, l.X - 0.08f, l.X + 0.08f, 0f, 5.4f, l.Z - 0.08f, l.Z + 0.08f, _trim);
                // head: 0.44 x 0.12 x 1.0 box reaching from the pole toward the block (local +Z = yaw)
                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.name = n + "Head";
                head.transform.SetParent(lampsT, false);
                double rad = l.YawDeg * Math.PI / 180.0;
                float fx = (float)Math.Sin(rad), fz = (float)Math.Cos(rad);
                head.transform.position = new Vector3(l.X + fx * 0.45f, 5.34f, l.Z + fz * 0.45f);
                head.transform.rotation = Quaternion.Euler(0f, l.YawDeg, 0f);
                head.transform.localScale = new Vector3(0.44f, 0.12f, 1.0f);
                FinishPrimitive(head, _trim);
            }

            // ---- houses under District_<id> ----
            int modelsMissing = 0;
            for (int i = 0; i < layout.Houses.Count; i++)
            {
                LayoutHouse h = layout.Houses[i];
                string modelPath = HousesFolder + "/" + h.Key + ".fbx";
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                Transform parent = districtRoots[h.DistrictIndex >= 0 && h.DistrictIndex < districtRoots.Length ? h.DistrictIndex : 0];
                if (model == null)
                {
                    modelsMissing++;
                    if (modelsMissing <= 3) Debug.LogWarning("[CityStructure] " + city.Id + ": house model missing " + modelPath + " (run Underlord/Import Houses) - skipped");
                    continue;
                }
                GameObject go = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (go == null) { modelsMissing++; continue; }
                go.name = "House_" + i.ToString("000") + "_" + h.Key;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(h.X, HouseY, h.Z);
                go.transform.localRotation = Quaternion.Euler(0f, h.YawDeg, 0f);
                go.transform.localScale = new Vector3(h.Scale, h.Scale, h.Scale);
                go.layer = 0;
                GameObjectUtility.SetStaticEditorFlags(go, ProcStaticFlags); // no colliders: structure pass
            }
            if (modelsMissing > 0) { warnings++; Debug.LogWarning("[CityStructure] " + city.Id + ": " + modelsMissing + " house model(s) missing - scene kept without them"); }

            // ---- lighting (Ashford dusk basics) ----
            BuildLighting(rootT);

            // ---- save scene ----
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);

            // ---- layout JSON ----
            string jsonPath = FullPath(LayoutsFolder + "/" + city.Id + ".json");
            string json = CityLayoutJson.Serialize(layout);
            File.WriteAllText(jsonPath, json);

            int districtsWithBlocks = 0, districtsWithHouses = 0;
            for (int d = 0; d < layout.Districts.Count; d++)
            {
                if (layout.Districts[d].BlockCount > 0) districtsWithBlocks++;
                if (layout.Districts[d].LotCount > 0) districtsWithHouses++;
            }
            Debug.Log("[CityStructure] " + city.Id + ": blocks " + layout.Blocks.Count + ", districts " + districtsWithBlocks + "/" + layout.Districts.Count
                + ", lots " + layout.Lots.Count + ", houses " + layout.Houses.Count + ", road rects " + layout.RoadRects.Count
                + ", street coverage " + (layout.StreetCoverage * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%"
                + ", deterministic hash 0x" + layout.Hash.ToString("X16", System.Globalization.CultureInfo.InvariantCulture)
                + "; scene " + scenePath + (saved ? " saved" : " SAVE FAILED"));
            Debug.Log("[CityStructure] " + city.Id + ": map " + layout.WidthM.ToString("0.#") + " x " + layout.HeightM.ToString("0.#") + " m, sidewalk rects " + layout.SidewalkRects.Count
                + ", block pads " + layout.BlockRects.Count + ", lamps " + layout.Lamps.Count + ", edges " + layout.Edges.Count
                + ", sidewalk coverage " + (layout.SidewalkCoverage * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%, block coverage " + (layout.BlockCoverage * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%"
                + ", districts with houses " + districtsWithHouses + "/" + layout.Districts.Count + ", layout JSON " + LayoutsFolder + "/" + city.Id + ".json, warnings=" + warnings);
            if (!saved) Debug.LogError("[CityStructure] SaveScene failed for " + scenePath);
        }

        private static void BuildLighting(Transform root)
        {
            Transform lighting = Group("Lighting", root);
            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(lighting, false);
            sunGo.transform.localRotation = Quaternion.Euler(NightSunEulerX, NightSunEulerY, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = ParseHex(NightSunHex);
            sun.intensity = NightSunIntensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(MatSky);
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ParseHex(AmbientSkyHex);
            RenderSettings.ambientEquatorColor = ParseHex(AmbientEquatorHex);
            RenderSettings.ambientGroundColor = ParseHex(AmbientGroundHex);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ParseHex(FogHex);
            RenderSettings.fogDensity = NightFogDensity;
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        private static void LoadMaterials()
        {
            _asphalt = LoadMat(MatAsphalt, "asphalt");
            _sidewalk = LoadMat(MatSidewalk, "sidewalk");
            _ground = LoadMat(MatGround, "ground");
            if (_ground == null) _ground = LoadMat(MatGroundAlt, "ground alt");
            _trim = LoadMat(MatTrimDark, "trim dark");
        }

        private static Material LoadMat(string path, string label)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) Debug.LogWarning("[CityStructure] material missing: " + path + " (" + label + ") - primitives keep the default material");
            return m;
        }

        private static Transform Group(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject Box(string name, Transform parent, float x0, float x1, float y0, float y1, float z0, float z1, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
            FinishPrimitive(go, mat);
            return go;
        }

        private static void FinishPrimitive(GameObject go, Material mat)
        {
            Collider[] cols = go.GetComponents<Collider>();
            for (int i = 0; i < cols.Length; i++) UnityEngine.Object.DestroyImmediate(cols[i]);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            go.layer = 0;
            GameObjectUtility.SetStaticEditorFlags(go, ProcStaticFlags);
        }

        private static Color ParseHex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) return Color.magenta;
            return c;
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

        private static string FullPath(string assetPath)
        {
            const string prefix = "Assets/";
            if (assetPath != null && assetPath.StartsWith(prefix, StringComparison.Ordinal)) return Application.dataPath + "/" + assetPath.Substring(prefix.Length);
            return assetPath;
        }
    }
}
