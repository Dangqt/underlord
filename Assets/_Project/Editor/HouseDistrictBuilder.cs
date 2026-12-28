// HouseDistrictBuilder.cs - UNDERLORD T-065: residential row from the imported houses (HouseImportBuilder) in City_Ashford.
//
// Menu:  Underlord/Place House District      (-executeMethod Underlord.EditorTools.HouseDistrictBuilder.Place)
// Run after Underlord/Import Houses; re-run whenever houses.json / the house list / the layout changes, then rebake
// lighting (BakeBuilder.BakeLighting) so the new static houses get lightmaps.
//
// What Place() does (idempotent: the scene root "House_District" is destroyed and rebuilt on every run; it is NOT under
// RuntimeRoot, so SceneWiringBuilder.WireAshford leaves it alone - run WireAshford before or after, both fine):
//   - Lane A "Residential_Lane"      : NE lot, slab z 48.5..51.5, x 44.4..105.4 (stops west of the water tower).
//       south row (yaw 0, fronts +Z at z = 48.5):  House_54, House_06  (x 44.4..64.4, west of the billboard gap)
//                                                  House_10, House_50, House_26  (x 75.6..105.4, east of the billboard)
//       north row (yaw 180, fronts -Z at z = 51.5): House_43, House_44, House_46, House_05, House_28 (x 44.4..105.4)
//   - Lane B "Residential_Lane_East" : SE lot, slab z 13.2..16.2, x 90.4..119.4.
//       south row (yaw 0, fronts +Z at z = 13.2):  House_17 (x 90.4..100.4, west of the pumpjack)
//                                                  House_36 (x 108.6..119.4, east of the pumpjack; brick, 2 storeys)
//   = 12 houses: all 7 roof types (gable_x, gable_y, gambrel, hip, flat, shed, cross), 1- and 2-storey (4 two-storey),
//   full / side / stoop / no porch, one garage house, Brick_01 + Siding_02/03/04/05/06/09/10. 2.5 m between footprint x extents, each segment
//   centred in its free span; fronts face the lane; y = 0.02 (greybox ground top is y = 0); z jitter is naturally
//   supplied by the different footprint depths (fronts stay on the lane edge).
//   - Per house: prefab instance of Resources/Buildings/Houses/<Key>.fbx, static (ContributeGI | BatchingStatic |
//     ReflectionProbeStatic - so BakeLighting includes them), BoxCollider on the main footprint body only
//     (size main_footprint [w, height, d], centre y = height/2, layer Default; the porch stays walk-through).
//   - Clearance check: every house bbox vs the block inner bounds (0.4..119.6 / 0.4..59.6), the obstacle rects listed
//     below (motel + court, billboard, water tower, pumpjack, Main Street + both sidewalks, Spur, Hardware, car wash,
//     trash cans), the lane slabs and each other; any overlap logs a warning and is counted.
//   - Saves the scene; logs "[HouseDistrict] placed 12 houses on lane z=48.5..51.5 (x from ... to ...), bounds ...;
//     colliders 12; scene saved True".
//
// Editor-only. UnityEditor + UnityEngine (no runtime scripts on the houses - static dressing).
// Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    public static class HouseDistrictBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string RootName = "House_District";
        public const string HousesFolder = "Assets/_Project/Resources/Buildings/Houses";
        public const string HousesJsonPath = "Assets/_Project/Resources/Buildings/houses.json";
        public const string LaneMaterialPath = "Assets/_Project/Art/Materials/Kit_Concrete_Sidewalk.mat";
        public const string LaneFallbackMaterialPath = "Assets/_Project/Art/Materials/Ashford_Accent_Dust.mat";
        public const float Gap = 2.5f;
        public const float HouseY = 0.02f;
        public const float LaneTop = 0.05f;
        public const float BlockMinX = 0.4f, BlockMaxX = 119.6f, BlockMinZ = 0.4f, BlockMaxZ = 59.6f;
        private const StaticEditorFlags StaticFlags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        private struct LaneSpec
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ;
            public LaneSpec(string name, float minX, float maxX, float minZ, float maxZ) { Name = name; MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; }
        }

        /// <summary>A row of houses between MinX..MaxX with their fronts on the plane FrontZ. Yaw 0 = front +Z (row south
        /// of the lane), yaw 180 = front -Z (row north of the lane). Houses are laid out left to right with Gap between
        /// footprint x extents and the whole run centred inside the segment.</summary>
        private sealed class RowSegment
        {
            public string Name; public float MinX, MaxX, FrontZ, Yaw; public string[] Keys;
            public RowSegment(string name, float minX, float maxX, float frontZ, float yaw, string[] keys) { Name = name; MinX = minX; MaxX = maxX; FrontZ = frontZ; Yaw = yaw; Keys = keys; }
        }

        private struct Obstacle
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ;
            public Obstacle(string name, float minX, float maxX, float minZ, float maxZ) { Name = name; MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; }
        }

        private sealed class PlacedHouse
        {
            public string Key = "", Segment = "";
            public float XMin, XMax, ZMin, ZMax;
        }

        private static readonly LaneSpec[] Lanes =
        {
            new LaneSpec("Residential_Lane", 44.4f, 105.4f, 48.5f, 51.5f),        // NE lot, 61 m, 3 m wide
            new LaneSpec("Residential_Lane_East", 90.4f, 119.4f, 13.2f, 16.2f),   // SE lot, 29 m, 3 m wide
        };

        private static readonly RowSegment[] Segments =
        {
            new RowSegment("LaneA_South_West", 44.4f, 64.4f, 48.5f, 0f, new[] { "House_54", "House_06" }),
            new RowSegment("LaneA_South_East", 75.6f, 105.4f, 48.5f, 0f, new[] { "House_10", "House_50", "House_26" }),
            new RowSegment("LaneA_North", 44.4f, 105.4f, 51.5f, 180f, new[] { "House_43", "House_44", "House_46", "House_05", "House_28" }),
            new RowSegment("LaneB_South_West", 90.4f, 100.4f, 13.2f, 0f, new[] { "House_17" }),
            new RowSegment("LaneB_South_East", 108.6f, 119.4f, 13.2f, 0f, new[] { "House_36" }),
        };

        // Keep-out rectangles in the XZ plane (greybox constants in AshfordGreyboxBuilder.cs + BuildDressing props, with ~0.3 m margin).
        private static readonly Obstacle[] Obstacles =
        {
            new Obstacle("Motel + parking court", 4.0f, 44.3f, 37.8f, 56.2f),
            new Obstacle("Billboard", 64.3f, 75.7f, 45.6f, 46.3f),
            new Obstacle("Water tower", 105.7f, 110.4f, 48.6f, 53.4f),
            new Obstacle("Pumpjack", 100.3f, 108.7f, 8.3f, 11.7f),
            new Obstacle("Main Street + sidewalks", 0.0f, 120.0f, 21.9f, 38.2f),
            new Obstacle("Rusty Spur", 6.0f, 30.3f, 1.8f, 22.2f),
            new Obstacle("Hardware Store", 34.0f, 58.2f, 3.8f, 22.2f),
            new Obstacle("Car wash", 61.8f, 90.3f, 7.8f, 22.5f),
            new Obstacle("Trash can (south sidewalk)", 35.6f, 36.4f, 22.9f, 23.7f),
            new Obstacle("Trash can (north sidewalk)", 55.6f, 56.4f, 36.3f, 37.1f),
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Place House District", false, 65)]
        public static void Place()
        {
            int warnings = 0;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[HouseDistrict] Exit Play Mode before placing the house district.");
                return;
            }
            Scene scene;
            try
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[HouseDistrict] could not open " + ScenePath); return; }
            }
            catch (Exception ex)
            {
                Debug.LogError("[HouseDistrict] could not open " + ScenePath + ": " + ex.GetType().Name + ": " + ex.Message);
                return;
            }
            AssetDatabase.Refresh();

            string jsonPath = FullPath(HousesJsonPath);
            if (!File.Exists(jsonPath)) { Debug.LogError("[HouseDistrict] not found: " + HousesJsonPath); return; }
            List<HouseSpec> specs = HouseMaterialParser.ParseHouses(File.ReadAllText(jsonPath));
            if (specs.Count == 0) { Debug.LogError("[HouseDistrict] no house blocks parsed from " + HousesJsonPath); return; }
            Dictionary<string, HouseSpec> byKey = new Dictionary<string, HouseSpec>();
            for (int i = 0; i < specs.Count; i++) byKey[specs[i].Key] = specs[i];

            // ---- root: destroy + recreate (idempotent) ----
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == RootName) UnityEngine.Object.DestroyImmediate(rootGo);
            }
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            // ---- lane slabs ----
            Material laneMat = AssetDatabase.LoadAssetAtPath<Material>(LaneMaterialPath);
            if (laneMat == null)
            {
                laneMat = AssetDatabase.LoadAssetAtPath<Material>(LaneFallbackMaterialPath);
                warnings++;
                Debug.LogWarning("[HouseDistrict] " + LaneMaterialPath + " not found - lane slab uses " + LaneFallbackMaterialPath);
            }
            for (int i = 0; i < Lanes.Length; i++) CreateLane(root.transform, Lanes[i], laneMat);

            // ---- houses ----
            int placed = 0, colliders = 0, missingModels = 0;
            List<PlacedHouse> placedList = new List<PlacedHouse>();
            for (int s = 0; s < Segments.Length; s++)
            {
                RowSegment seg = Segments[s];
                float total = 0f;
                int n = 0;
                for (int k = 0; k < seg.Keys.Length; k++)
                {
                    HouseSpec sp;
                    if (!byKey.TryGetValue(seg.Keys[k], out sp)) continue;
                    total += sp.FootprintW;
                    n++;
                }
                if (n > 1) total += Gap * (n - 1);
                float avail = seg.MaxX - seg.MinX;
                if (total > avail + 0.001f)
                {
                    warnings++;
                    Debug.LogWarning("[HouseDistrict] segment " + seg.Name + " does not fit: need " + total.ToString("F2") + " m, available " + avail.ToString("F2") + " m");
                }
                float cursor = seg.MinX + Mathf.Max(0f, (avail - total) * 0.5f);
                for (int k = 0; k < seg.Keys.Length; k++)
                {
                    string key = seg.Keys[k];
                    HouseSpec spec;
                    if (!byKey.TryGetValue(key, out spec))
                    {
                        warnings++;
                        Debug.LogWarning("[HouseDistrict] " + key + ": no entry in houses.json - skipped");
                        continue;
                    }
                    string modelPath = HousesFolder + "/" + spec.Key + ".fbx";
                    GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                    if (model == null)
                    {
                        warnings++;
                        missingModels++;
                        Debug.LogWarning("[HouseDistrict] " + key + ": " + modelPath + " not imported (run Underlord/Import Houses) - skipped");
                        cursor += spec.FootprintW + Gap;
                        continue;
                    }

                    // Front plane on the lane edge: yaw 0 -> world z max = FrontZ; yaw 180 -> world z min = FrontZ.
                    float originX = cursor - spec.MinX;
                    float originZ = seg.Yaw == 0f ? seg.FrontZ - spec.MaxZ : seg.FrontZ + spec.MaxZ;

                    GameObject go = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                    if (go == null)
                    {
                        warnings++;
                        Debug.LogWarning("[HouseDistrict] " + key + ": could not instantiate " + modelPath + " - skipped");
                        cursor += spec.FootprintW + Gap;
                        continue;
                    }
                    go.name = spec.Key;
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(originX, HouseY, originZ);
                    go.transform.localRotation = Quaternion.Euler(0f, seg.Yaw, 0f);
                    go.transform.localScale = Vector3.one;
                    go.layer = 0;
                    GameObjectUtility.SetStaticEditorFlags(go, StaticFlags); // lightmap-static: BakeLighting includes the houses

                    // Collider: the main footprint body only (porch / steps stay walk-through).
                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(spec.MainW, spec.Height, spec.MainD);
                    box.center = new Vector3(0f, spec.Height * 0.5f, 0f);
                    colliders++;

                    PlacedHouse ph = new PlacedHouse();
                    ph.Key = spec.Key;
                    ph.Segment = seg.Name;
                    ph.XMin = originX + spec.MinX;
                    ph.XMax = originX + spec.MaxX;
                    if (seg.Yaw == 0f) { ph.ZMin = originZ + spec.MinZ; ph.ZMax = originZ + spec.MaxZ; }
                    else { ph.ZMin = originZ - spec.MaxZ; ph.ZMax = originZ - spec.MinZ; }
                    placedList.Add(ph);
                    placed++;
                    cursor += spec.FootprintW + Gap;
                }
            }

            // ---- clearance checks (analytic footprints vs block bounds, obstacles, lanes and each other) ----
            int overlaps = 0;
            for (int i = 0; i < placedList.Count; i++)
            {
                PlacedHouse p = placedList[i];
                if (p.XMin < BlockMinX || p.XMax > BlockMaxX || p.ZMin < BlockMinZ || p.ZMax > BlockMaxZ)
                {
                    overlaps++;
                    Debug.LogWarning("[HouseDistrict] " + p.Key + " is outside the block inner bounds (" + BlockMinX + ".." + BlockMaxX + " / " + BlockMinZ + ".." + BlockMaxZ + "): x " + p.XMin.ToString("F2") + ".." + p.XMax.ToString("F2") + ", z " + p.ZMin.ToString("F2") + ".." + p.ZMax.ToString("F2"));
                }
                for (int o = 0; o < Obstacles.Length; o++)
                {
                    Obstacle ob = Obstacles[o];
                    if (Overlaps(p.XMin, p.XMax, p.ZMin, p.ZMax, ob.MinX, ob.MaxX, ob.MinZ, ob.MaxZ))
                    {
                        overlaps++;
                        Debug.LogWarning("[HouseDistrict] " + p.Key + " overlaps obstacle '" + ob.Name + "'");
                    }
                }
                for (int l = 0; l < Lanes.Length; l++)
                {
                    LaneSpec lane = Lanes[l];
                    if (Overlaps(p.XMin, p.XMax, p.ZMin, p.ZMax, lane.MinX, lane.MaxX, lane.MinZ, lane.MaxZ))
                    {
                        overlaps++;
                        Debug.LogWarning("[HouseDistrict] " + p.Key + " overlaps lane '" + lane.Name + "'");
                    }
                }
                for (int j = i + 1; j < placedList.Count; j++)
                {
                    PlacedHouse q = placedList[j];
                    if (Overlaps(p.XMin, p.XMax, p.ZMin, p.ZMax, q.XMin, q.XMax, q.ZMin, q.ZMax))
                    {
                        overlaps++;
                        Debug.LogWarning("[HouseDistrict] " + p.Key + " overlaps " + q.Key);
                    }
                }
            }
            for (int l = 0; l < Lanes.Length; l++)
            {
                LaneSpec lane = Lanes[l];
                for (int o = 0; o < Obstacles.Length; o++)
                {
                    Obstacle ob = Obstacles[o];
                    if (Overlaps(lane.MinX, lane.MaxX, lane.MinZ, lane.MaxZ, ob.MinX, ob.MaxX, ob.MinZ, ob.MaxZ))
                    {
                        overlaps++;
                        Debug.LogWarning("[HouseDistrict] lane '" + lane.Name + "' overlaps obstacle '" + ob.Name + "'");
                    }
                }
            }

            // ---- save + summary ----
            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

            float hx0 = float.MaxValue, hx1 = float.MinValue, hz0 = float.MaxValue, hz1 = float.MinValue;
            for (int i = 0; i < placedList.Count; i++)
            {
                PlacedHouse p = placedList[i];
                if (p.XMin < hx0) hx0 = p.XMin; if (p.XMax > hx1) hx1 = p.XMax;
                if (p.ZMin < hz0) hz0 = p.ZMin; if (p.ZMax > hz1) hz1 = p.ZMax;
                Debug.Log("[HouseDistrict]   " + p.Segment + ": " + p.Key + " x " + p.XMin.ToString("F2") + ".." + p.XMax.ToString("F2") + ", z " + p.ZMin.ToString("F2") + ".." + p.ZMax.ToString("F2"));
            }
            string laneText = Lanes[0].MinZ.ToString("F1") + ".." + Lanes[0].MaxZ.ToString("F1") + " (lane " + Lanes[0].Name + " x " + Lanes[0].MinX.ToString("F1") + ".." + Lanes[0].MaxX.ToString("F1")
                + ") + lane " + Lanes[1].Name + " z " + Lanes[1].MinZ.ToString("F1") + ".." + Lanes[1].MaxZ.ToString("F1") + " x " + Lanes[1].MinX.ToString("F1") + ".." + Lanes[1].MaxX.ToString("F1");
            Debug.Log("[HouseDistrict] lanes: " + laneText + "; slabs " + Lanes.Length + ", material " + (laneMat != null ? laneMat.name : "(none)") + ", static flags ContributeGI|BatchingStatic|ReflectionProbeStatic");
            Debug.Log("[HouseDistrict] clearance: " + placedList.Count + " houses vs " + Obstacles.Length + " obstacles + " + Lanes.Length + " lanes + each other -> " + overlaps + " overlap(s); block inner bounds x " + BlockMinX + ".." + BlockMaxX + " z " + BlockMinZ + ".." + BlockMaxZ);
            if (missingModels > 0) Debug.LogWarning("[HouseDistrict] " + missingModels + " house model(s) missing - run Underlord/Import Houses first");
            Debug.Log("[HouseDistrict] placed " + placed + " houses on lane z=" + Lanes[0].MinZ.ToString("F1") + ".." + Lanes[0].MaxZ.ToString("F1") + " (x from " + hx0.ToString("F1") + " to " + hx1.ToString("F1") + "), bounds x " + hx0.ToString("F2") + ".." + hx1.ToString("F2") + " z " + hz0.ToString("F2") + ".." + hz1.ToString("F2") + "; colliders " + colliders + "; scene saved " + saved + "; warnings=" + warnings);
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        private static void CreateLane(Transform root, LaneSpec lane, Material mat)
        {
            // Thin cube slab (y 0 .. LaneTop) with the greybox sidewalk material; the primitive brings a BoxCollider.
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = lane.Name;
            slab.transform.SetParent(root, false);
            slab.transform.localPosition = new Vector3((lane.MinX + lane.MaxX) * 0.5f, LaneTop * 0.5f, (lane.MinZ + lane.MaxZ) * 0.5f);
            slab.transform.localRotation = Quaternion.identity;
            slab.transform.localScale = new Vector3(lane.MaxX - lane.MinX, LaneTop, lane.MaxZ - lane.MinZ);
            slab.layer = 0;
            MeshRenderer mr = slab.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(slab, StaticFlags);
            EditorUtility.SetDirty(slab);
        }

        private static bool Overlaps(float ax0, float ax1, float az0, float az1, float bx0, float bx1, float bz0, float bz1)
        {
            return ax0 < bx1 - 0.001f && ax1 > bx0 + 0.001f && az0 < bz1 - 0.001f && az1 > bz0 + 0.001f;
        }

        private static string FullPath(string assetPath)
        {
            const string prefix = "Assets/";
            if (assetPath != null && assetPath.StartsWith(prefix, StringComparison.Ordinal)) return Application.dataPath + "/" + assetPath.Substring(prefix.Length);
            return assetPath;
        }
    }
}
