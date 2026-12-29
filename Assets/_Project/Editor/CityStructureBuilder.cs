// CityStructureBuilder.cs - UNDERLORD: procedural F1 (Worley/cellular) city structure for the 6 simulated-only cities.
// Phase 2 upgrade (Antigravity): distinct per-city PBR palettes (ground/asphalt/sidewalk/trim/sky), per-city lighting
// & fog presets, city-wide ReflectionProbe, per-city URP Post-Processing Volume, and surrounding horizon terrain skirt
// so none of the 6 procedural cities float in void. Ashford (City_Ashford.unity) & Red Mesa (City_B.unity) are NEVER touched.
//
// Menu:  Underlord/Generate F1 Cities        (-executeMethod Underlord.EditorTools.CityStructureBuilder.Build)
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        public const string CityMatsRoot = "Assets/_Project/Art/Materials/Cities";
        public const string LightingSettingsFolder = "Assets/_Project/Settings/Lighting";
        public const string ProcFolder = "Assets/_Project/Art/Textures/Proc";
        public const string MatAsphalt = "Assets/_Project/Art/Materials/Kit_Asphalt.mat";
        public const string MatSidewalk = "Assets/_Project/Art/Materials/Kit_Concrete_Sidewalk.mat";
        public const string MatGround = "Assets/_Project/Art/Materials/Ashford_Ground_Dirt.mat";
        public const string MatGroundAlt = "Assets/_Project/Art/Materials/CityB_Ground_Dirt.mat";
        public const string MatTrimDark = "Assets/_Project/Art/Materials/Kit_Trim_Dark.mat";
        public const string MatSky = "Assets/_Project/Art/Materials/Sky_Ashford_Dusk.mat";
        public const string SkyEquirectTex = "Assets/_Project/Art/Textures/T_Sky_Dusk_Equirect.png";

        public const float RoadTop = 0.028f;
        public const float SidewalkTop = 0.012f;
        public const float BlockPadTop = 0.018f;
        public const float HouseY = BlockPadTop;
        public const float GroundMargin = 6f;
        public const float HorizonSkirtMargin = 220f;
        private const StaticEditorFlags ProcStaticFlags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        private struct CityVisualTheme
        {
            public string GroundHex, AsphaltHex, SidewalkHex, TrimHex, SkyTintHex;
            public string SunHex, AmbientSkyHex, AmbientEquatorHex, AmbientGroundHex, FogHex;
            public float SunIntensity, SunEulerX, SunEulerY, FogDensity, SkyExposure;
            public float PostTemp, PostContrast, PostSaturation;
        }

        private static CityVisualTheme ThemeFor(string cityId)
        {
            switch (cityId)
            {
                case "timberline": // Pine / slate Pacific-NW misty dusk
                    return new CityVisualTheme
                    {
                        GroundHex = "#4C5A4C", AsphaltHex = "#44484E", SidewalkHex = "#7A8284", TrimHex = "#2F3A36", SkyTintHex = "#6E8594",
                        SunHex = "#A2B8D4", AmbientSkyHex = "#2A3F54", AmbientEquatorHex = "#4D636A", AmbientGroundHex = "#1E2825", FogHex = "#394F5E",
                        SunIntensity = 0.42f, SunEulerX = 28f, SunEulerY = 125f, FogDensity = 0.0085f, SkyExposure = 0.92f,
                        PostTemp = -14f, PostContrast = 8f, PostSaturation = -8f
                    };
                case "caldera": // Desert red-rock fiery sunset
                    return new CityVisualTheme
                    {
                        GroundHex = "#9E5E42", AsphaltHex = "#5A524E", SidewalkHex = "#B49880", TrimHex = "#4B2D22", SkyTintHex = "#A86C52",
                        SunHex = "#FFA262", AmbientSkyHex = "#5E3242", AmbientEquatorHex = "#A65A48", AmbientGroundHex = "#3E2118", FogHex = "#7A423A",
                        SunIntensity = 0.58f, SunEulerX = 18f, SunEulerY = 215f, FogDensity = 0.0068f, SkyExposure = 1.05f,
                        PostTemp = 16f, PostContrast = 10f, PostSaturation = 6f
                    };
                case "millport": // Industrial brick & steel sodium-vapor smog
                    return new CityVisualTheme
                    {
                        GroundHex = "#5E564E", AsphaltHex = "#3E3D40", SidewalkHex = "#7D7872", TrimHex = "#362C28", SkyTintHex = "#7E6A5C",
                        SunHex = "#D89E6A", AmbientSkyHex = "#33384A", AmbientEquatorHex = "#6A564A", AmbientGroundHex = "#241E1C", FogHex = "#4E423E",
                        SunIntensity = 0.36f, SunEulerX = 22f, SunEulerY = 165f, FogDensity = 0.0092f, SkyExposure = 0.86f,
                        PostTemp = 6f, PostContrast = 12f, PostSaturation = -12f
                    };
                case "cedar_crest": // Leafy college-town indigo-gold twilight
                    return new CityVisualTheme
                    {
                        GroundHex = "#5B6A4A", AsphaltHex = "#4B4B52", SidewalkHex = "#9B988E", TrimHex = "#3D342E", SkyTintHex = "#766E98",
                        SunHex = "#C2A8E2", AmbientSkyHex = "#3A326E", AmbientEquatorHex = "#7E5674", AmbientGroundHex = "#242A22", FogHex = "#50426C",
                        SunIntensity = 0.44f, SunEulerX = 26f, SunEulerY = 140f, FogDensity = 0.0062f, SkyExposure = 0.98f,
                        PostTemp = -4f, PostContrast = 7f, PostSaturation = 2f
                    };
                case "st_jude": // Bayou parish humid moss & purple-teal evening
                    return new CityVisualTheme
                    {
                        GroundHex = "#525C48", AsphaltHex = "#424646", SidewalkHex = "#8C8A7C", TrimHex = "#34322B", SkyTintHex = "#6E6684",
                        SunHex = "#B4A6D6", AmbientSkyHex = "#2E2B56", AmbientEquatorHex = "#5E4F6A", AmbientGroundHex = "#1E261E", FogHex = "#443F5A",
                        SunIntensity = 0.32f, SunEulerX = 20f, SunEulerY = 185f, FogDensity = 0.0098f, SkyExposure = 0.88f,
                        PostTemp = -8f, PostContrast = 6f, PostSaturation = -4f
                    };
                case "new_york": // Mid-rise brownstone canyon high-contrast dusk
                    return new CityVisualTheme
                    {
                        GroundHex = "#4A484C", AsphaltHex = "#3A3A40", SidewalkHex = "#848488", TrimHex = "#2A282C", SkyTintHex = "#845E78",
                        SunHex = "#D89A8C", AmbientSkyHex = "#2B2648", AmbientEquatorHex = "#6B4258", AmbientGroundHex = "#1C1A24", FogHex = "#463048",
                        SunIntensity = 0.38f, SunEulerX = 25f, SunEulerY = 155f, FogDensity = 0.0074f, SkyExposure = 0.94f,
                        PostTemp = -2f, PostContrast = 14f, PostSaturation = -2f
                    };
                default:
                    return new CityVisualTheme
                    {
                        GroundHex = "#846C58", AsphaltHex = "#504F50", SidewalkHex = "#928B82", TrimHex = "#3A3430", SkyTintHex = "#808080",
                        SunHex = "#8C86D8", AmbientSkyHex = "#3B2A6B", AmbientEquatorHex = "#7A3F62", AmbientGroundHex = "#2A1830", FogHex = "#4E2B57",
                        SunIntensity = 0.30f, SunEulerX = 24f, SunEulerY = 150f, FogDensity = 0.0080f, SkyExposure = 1.0f,
                        PostTemp = -6f, PostContrast = 6f, PostSaturation = -4f
                    };
            }
        }

        [MenuItem("Underlord/Generate F1 Cities", false, 131)]
        public static void Build()
        {
            BuildAll();
        }

        /// <summary>Builds all 6 procedural cities: layout, scene, per-city palettes/lighting/post, layout JSON.</summary>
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
            if (usedBuiltIn) Debug.LogWarning("[CityStructure] some city assets were missing in " + CityAssetsFolder + " - used BuiltIn() fallback.");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CityStructure] done: " + CityStructureParams.ProceduralCityIds.Length + " themed procedural scenes under " + SceneFolder + " (City_Ashford / City_B untouched).");
        }

        public static void BuildCity(string id)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CityStructure] Exit Play Mode before generating the F1 cities.");
                return;
            }
            if (!CityStructureParams.IsProceduralCity(id))
            {
                Debug.LogError("[CityStructure] '" + id + "' is not a procedural city. Ashford and Red Mesa are hand-built and never touched.");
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
                for (int f = 0; f < fallback.Count; f++) if (fallback[f].Id == id) city = fallback[f];
            }
            if (city == null) { Debug.LogError("[CityStructure] no CityData input for id '" + id + "'"); return; }
            BuildCityInternal(city, catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildCityInternal(CityInput city, HouseCatalog catalog)
        {
            LayoutParams p = CityStructureParams.ForCity(city);
            CityLayout layout = CityStructureLayout.Generate(city, catalog, p);
            string sceneName = CityStructureParams.SceneNameFor(city.Id);
            string scenePath = SceneFolder + "/" + sceneName + ".unity";

            if (scenePath == "Assets/_Project/Scenes/City_Ashford.unity" || scenePath == "Assets/_Project/Scenes/City_B.unity")
            {
                Debug.LogError("[CityStructure] refusing to overwrite hand-built scene " + scenePath);
                return;
            }

            EnsureFolder(LayoutsFolder);
            EnsureFolder(SceneFolder);
            EnsureFolder(CityMatsRoot);
            EnsureFolder(LightingSettingsFolder);

            CityVisualTheme theme = ThemeFor(city.Id);
            Material matGround, matAsphalt, matSidewalk, matTrim, matSky;
            BuildCityMaterials(city.Id, theme, out matGround, out matAsphalt, out matSidewalk, out matTrim, out matSky);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int warnings = 0;

            GameObject root = new GameObject("CityProc");
            Transform rootT = root.transform;
            rootT.position = Vector3.zero;
            rootT.rotation = Quaternion.identity;
            rootT.localScale = Vector3.one;

            // ---- ground slab + wide surrounding horizon skirt (eliminates floating-slab void) ----
            Transform ground = Group("Ground", rootT);
            Box("Ground_Slab", ground, -GroundMargin, layout.WidthM + GroundMargin, -0.5f, 0f, -GroundMargin, layout.HeightM + GroundMargin, matGround);
            Box("Horizon_Skirt", ground, -HorizonSkirtMargin, layout.WidthM + HorizonSkirtMargin, -0.60f, -0.10f, -HorizonSkirtMargin, layout.HeightM + HorizonSkirtMargin, matGround);

            // ---- districts ----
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
                Box("Road_" + i.ToString("0000"), roads, r.XMin, r.XMax, 0f, RoadTop, r.ZMin, r.ZMax, matAsphalt);
            }
            Transform walks = Group("Sidewalks", rootT);
            for (int i = 0; i < layout.SidewalkRects.Count; i++)
            {
                LayoutRect r = layout.SidewalkRects[i];
                Box("Walk_" + i.ToString("0000"), walks, r.XMin, r.XMax, 0f, SidewalkTop, r.ZMin, r.ZMax, matSidewalk);
            }
            Transform blocksT = Group("Blocks", rootT);
            for (int i = 0; i < layout.BlockRects.Count; i++)
            {
                LayoutRect r = layout.BlockRects[i];
                Box("BlockPad_" + i.ToString("0000"), blocksT, r.XMin, r.XMax, 0f, BlockPadTop, r.ZMin, r.ZMax, matSidewalk);
            }

            // ---- lamps (Wave 4: sculpted Prop_Hero_GooseneckLamp replacing primitive cube poles) ----
            Transform lampsT = Group("Lamps", rootT);
            GameObject lampAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroVisualBuilder.ModelsFolder + "/Prop_Hero_GooseneckLamp.obj");
            for (int i = 0; i < layout.Lamps.Count; i++)
            {
                LayoutLamp l = layout.Lamps[i];
                if (lampAsset != null)
                {
                    GameObject lgo = PrefabUtility.InstantiatePrefab(lampAsset, scene) as GameObject;
                    if (lgo != null)
                    {
                        lgo.name = "Lamp_" + i.ToString("000") + "_Gooseneck";
                        lgo.transform.SetParent(lampsT, false);
                        lgo.transform.position = new Vector3(l.X, 0.01f, l.Z);
                        lgo.transform.rotation = Quaternion.Euler(0f, l.YawDeg, 0f);
                        lgo.layer = 0;
                        foreach (Transform t in lgo.GetComponentsInChildren<Transform>(true))
                            GameObjectUtility.SetStaticEditorFlags(t.gameObject, ProcStaticFlags);
                        continue;
                    }
                }
                string n = "Lamp_" + i.ToString("000") + "_";
                Box(n + "Pole", lampsT, l.X - 0.08f, l.X + 0.08f, 0f, 5.4f, l.Z - 0.08f, l.Z + 0.08f, matTrim);
                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.name = n + "Head";
                head.transform.SetParent(lampsT, false);
                double rad = l.YawDeg * Math.PI / 180.0;
                float fx = (float)Math.Sin(rad), fz = (float)Math.Cos(rad);
                head.transform.position = new Vector3(l.X + fx * 0.45f, 5.34f, l.Z + fz * 0.45f);
                head.transform.rotation = Quaternion.Euler(0f, l.YawDeg, 0f);
                head.transform.localScale = new Vector3(0.44f, 0.12f, 1.0f);
                FinishPrimitive(head, matTrim);
            }

            // ---- Wave 4: Hero skyline landmarks (Water Tower + perimeter Heartland Trees) ----
            Transform landmarksT = Group("Hero_Landmarks", rootT);
            GameObject towerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroVisualBuilder.ModelsFolder + "/Prop_Hero_WaterTower.obj");
            if (towerAsset != null)
            {
                GameObject wt = PrefabUtility.InstantiatePrefab(towerAsset, scene) as GameObject;
                if (wt != null)
                {
                    wt.name = "City_WaterTower";
                    wt.transform.SetParent(landmarksT, false);
                    wt.transform.position = new Vector3(layout.WidthM + 3.5f, 0f, layout.HeightM - 12f);
                    wt.layer = 0;
                    foreach (Transform t in wt.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, ProcStaticFlags);
                }
            }
            GameObject treeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroVisualBuilder.ModelsFolder + "/Prop_Hero_HeartlandTree.obj");
            if (treeAsset != null)
            {
                int treeCount = 16;
                for (int ti = 0; ti < treeCount; ti++)
                {
                    int side = ti % 4;
                    float frac = ((ti / 4) + 0.5f) / 4f;
                    float tx, tz;
                    if (side == 0) { tx = frac * layout.WidthM; tz = -9.5f; }
                    else if (side == 1) { tx = layout.WidthM + 9.5f; tz = frac * layout.HeightM; }
                    else if (side == 2) { tx = frac * layout.WidthM; tz = layout.HeightM + 9.5f; }
                    else { tx = -9.5f; tz = frac * layout.HeightM; }
                    GameObject tr = PrefabUtility.InstantiatePrefab(treeAsset, scene) as GameObject;
                    if (tr == null) continue;
                    tr.name = "Perimeter_Tree_" + (ti + 1).ToString("00");
                    tr.transform.SetParent(landmarksT, false);
                    tr.transform.position = new Vector3(tx, -0.05f, tz);
                    tr.transform.rotation = Quaternion.Euler(0f, (ti * 57) % 360, 0f);
                    float sc = 1.05f + (ti % 4) * 0.12f;
                    tr.transform.localScale = Vector3.one * sc;
                    tr.layer = 0;
                    foreach (Transform t in tr.GetComponentsInChildren<Transform>(true))
                        GameObjectUtility.SetStaticEditorFlags(t.gameObject, ProcStaticFlags);
                }
            }

            // ---- houses ----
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
                    if (modelsMissing <= 3) Debug.LogWarning("[CityStructure] " + city.Id + ": house model missing " + modelPath + " - skipped");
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
                GameObjectUtility.SetStaticEditorFlags(go, ProcStaticFlags);
            }
            if (modelsMissing > 0) { warnings++; Debug.LogWarning("[CityStructure] " + city.Id + ": " + modelsMissing + " house model(s) missing"); }

            // ---- per-city lighting, reflection probe & post volume ----
            BuildLighting(rootT, sceneName, layout, theme, matSky);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);

            string jsonPath = FullPath(LayoutsFolder + "/" + city.Id + ".json");
            File.WriteAllText(jsonPath, CityLayoutJson.Serialize(layout));

            Debug.Log("[CityStructure] " + city.Id + ": themed palette (ground " + theme.GroundHex + ", fog " + theme.FogHex
                + ", sun " + theme.SunHex + " @ " + theme.SunIntensity.ToString("F2") + "), blocks " + layout.Blocks.Count
                + ", houses " + layout.Houses.Count + ", scene " + scenePath + (saved ? " saved" : " SAVE FAILED") + ", warnings=" + warnings);
            if (!saved) Debug.LogError("[CityStructure] SaveScene failed for " + scenePath);
        }

        private static void BuildCityMaterials(string cityId, CityVisualTheme theme,
            out Material matGround, out Material matAsphalt, out Material matSidewalk, out Material matTrim, out Material matSky)
        {
            string dir = CityMatsRoot + "/" + cityId;
            EnsureFolder(dir);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Shader pano = Shader.Find("Skybox/Panoramic");

            matGround = MakeCityPbrMat(dir + "/M_" + cityId + "_Ground.mat", lit, theme.GroundHex, "DustGround", 24f, 24f, 0.80f, 1.0f);
            matAsphalt = MakeCityPbrMat(dir + "/M_" + cityId + "_Asphalt.mat", lit, theme.AsphaltHex, "Asphalt", 8f, 8f, 1.05f, 1.0f);
            matSidewalk = MakeCityPbrMat(dir + "/M_" + cityId + "_Sidewalk.mat", lit, theme.SidewalkHex, "Sidewalk", 8f, 8f, 0.90f, 0.90f);
            matTrim = MakeCityPbrMat(dir + "/M_" + cityId + "_Trim.mat", lit, theme.TrimHex, "Wood", 2f, 2f, 0.75f, 0.85f);

            string skyPath = dir + "/Sky_" + cityId + ".mat";
            matSky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (pano != null)
            {
                if (matSky == null)
                {
                    matSky = new Material(pano);
                    matSky.name = "Sky_" + cityId;
                    AssetDatabase.CreateAsset(matSky, skyPath);
                }
                else if (matSky.shader != pano) matSky.shader = pano;
                Texture2D skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyEquirectTex);
                if (skyTex != null) matSky.SetTexture("_MainTex", skyTex);
                matSky.SetColor("_Tint", ParseHex(theme.SkyTintHex));
                matSky.SetFloat("_Exposure", theme.SkyExposure);
                EditorUtility.SetDirty(matSky);
            }
            if (matSky == null) matSky = AssetDatabase.LoadAssetAtPath<Material>(MatSky);
        }

        private static Material MakeCityPbrMat(string path, Shader lit, string hex, string surface, float tileX, float tileY, float bump, float occ)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                mat.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != lit) mat.shader = lit;

            mat.SetColor("_BaseColor", ParseHex(hex));
            Texture baseTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + surface + "_Base.png");
            Texture nrmTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + surface + "_Normal.png");
            Texture msTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + surface + "_MetSmooth.png");
            Texture occTex = AssetDatabase.LoadAssetAtPath<Texture>(ProcFolder + "/T_PN_" + surface + "_Occ.png");

            if (baseTex != null) { mat.SetTexture("_BaseMap", baseTex); mat.SetTextureScale("_BaseMap", new Vector2(tileX, tileY)); }
            if (nrmTex != null) { mat.SetTexture("_BumpMap", nrmTex); mat.SetFloat("_BumpScale", bump); mat.EnableKeyword("_NORMALMAP"); }
            if (occTex != null) { mat.SetTexture("_OcclusionMap", occTex); mat.SetFloat("_OcclusionStrength", occ); mat.EnableKeyword("_OCCLUSIONMAP"); }
            if (msTex != null) { mat.SetTexture("_MetallicGlossMap", msTex); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetFloat("_SmoothnessTextureChannel", 0f); }
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_WorkflowMode", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildLighting(Transform root, string sceneName, CityLayout layout, CityVisualTheme theme, Material sky)
        {
            Transform lighting = Group("Lighting", root);
            GameObject sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(lighting, false);
            sunGo.transform.localRotation = Quaternion.Euler(theme.SunEulerX, theme.SunEulerY, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = ParseHex(theme.SunHex);
            sun.intensity = theme.SunIntensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ParseHex(theme.AmbientSkyHex);
            RenderSettings.ambientEquatorColor = ParseHex(theme.AmbientEquatorHex);
            RenderSettings.ambientGroundColor = ParseHex(theme.AmbientGroundHex);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ParseHex(theme.FogHex);
            RenderSettings.fogDensity = theme.FogDensity;

            // City-wide realtime reflection probe (OnAwake)
            GameObject probeGo = new GameObject("ReflectionProbe_City");
            probeGo.transform.SetParent(lighting, false);
            probeGo.transform.position = new Vector3(layout.WidthM * 0.5f, 8f, layout.HeightM * 0.5f);
            ReflectionProbe rp = probeGo.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.resolution = 128;
            rp.hdr = true;
            rp.boxProjection = false;
            rp.size = new Vector3(layout.WidthM + 40f, 40f, layout.HeightM + 40f);

            // Per-city URP global post-processing Volume
            string profilePath = LightingSettingsFolder + "/" + sceneName + "_PostProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            Tonemapping tone;
            if (!profile.TryGet(out tone)) { tone = profile.Add<Tonemapping>(true); AssetDatabase.AddObjectToAsset(tone, profile); }
            tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;

            ColorAdjustments ca;
            if (!profile.TryGet(out ca)) { ca = profile.Add<ColorAdjustments>(true); AssetDatabase.AddObjectToAsset(ca, profile); }
            ca.contrast.overrideState = true; ca.contrast.value = theme.PostContrast;
            ca.saturation.overrideState = true; ca.saturation.value = theme.PostSaturation;

            WhiteBalance wb;
            if (!profile.TryGet(out wb)) { wb = profile.Add<WhiteBalance>(true); AssetDatabase.AddObjectToAsset(wb, profile); }
            wb.temperature.overrideState = true; wb.temperature.value = theme.PostTemp;

            Bloom bloom;
            if (!profile.TryGet(out bloom)) { bloom = profile.Add<Bloom>(true); AssetDatabase.AddObjectToAsset(bloom, profile); }
            bloom.threshold.overrideState = true; bloom.threshold.value = 1.2f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 0.28f;

            Vignette vig;
            if (!profile.TryGet(out vig)) { vig = profile.Add<Vignette>(true); AssetDatabase.AddObjectToAsset(vig, profile); }
            vig.intensity.overrideState = true; vig.intensity.value = 0.22f;
            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("PostVolume_City");
            volGo.transform.SetParent(lighting, false);
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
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
