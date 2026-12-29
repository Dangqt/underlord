// GrowRoomBuilder.cs - UNDERLORD L2-05: Back-Room Grow (Level 2 "Small Empire"): grow-prop import + the GrowRoom
// shell / prop layout in City_Ashford.
//
// Menu:  Underlord/Build Grow Room        (-executeMethod Underlord.EditorTools.GrowRoomBuilder.Build)
// Run order: after HouseDistrictBuilder.Place, before SceneWiringBuilder.WireAshford and the lighting bake
// (LightingPassBuilder adds Interior_GrowRoom / Interior_GrowRoom_Fill at the anchors defined here; the room is NOT
// under RuntimeRoot, so WireAshford leaves it alive; idempotent: the scene root "GrowRoom" is destroyed and rebuilt).
//
// Inputs (Resources/Props/GrowRoom/, main-authored):
//   Prop_*.fbx (12)  Prop_Planter_Tray_Seed/Sprout/Bush, Prop_Grow_Lamp, Prop_Curing_Jar_Calm/Amber/Pressure,
//                    Prop_Water_Can, Prop_Seed_Packets, Prop_Trim_Scissors, Prop_Grow_Tent, Prop_Drying_Rack
//   growroom.json    { "props": { key: { key, tris, bounds { x, y, z: [min, max] }, roles: [...] } },
//                      "palette": { "Grow_Soil": "#3A2E24", ... } }   (18 Grow_* roles)
//   FBX: single mesh, baked axis conversion -> root rotation 0, front +Z, origin at the footprint centre, feet at
//   y = 0 (bounds.z = height), material slots M_<role> e.g. M_Grow_Wood.
//
// What Build() does (idempotent):
//   1. AssetDatabase.Refresh(); line parsers read growroom.json (GrowRoomManifestParser -> GrowPropSpec list + palette).
//   2. Materials Assets/_Project/Art/Materials/Growroom/M_Grow_<role>.mat for the 22 palette roles (name == the FBX slot
//      name, e.g. M_Grow_Soil): URP Lit; _BaseColor = hex (sRGB); _Smoothness by role (Grow_Jar 0.45, Grow_Metal 0.40,
//      Grow_Glow 0.30, Grow_Lid 0.35, Grow_Water 0.35, Grow_Gauge 0.30, leaves / herb / stem / band 0.20, bud 0.18,
//      soil / canvas / paper / wood / clay 0.12-0.15); _Metallic 0.5 for Grow_Metal else 0. Grow_Glow: _EMISSION
//      keyword ON + _EmissionColor = #F2D6FF x 2.0 = (1.90, 1.68, 2.00) (violet grow-lamp glow, the dusk bloom catches
//      it); every other role emission off.
//   3. Per FBX: ModelImporter (no animation / cameras / lights / blend shapes, not readable, mesh compression off,
//      normals imported, materialImportMode ImportViaMaterialDescription, bakeAxisConversion false, globalScale 1,
//      useFileScale true) + AddRemap(SourceAssetIdentifier(Material, "M_<role>"), mat) for the roles of the prop that the
//      FBX bytes really contain (FbxContainsSlot, whole token) + SaveAndReimport(). Verify: 1 renderer, every
//      sharedMaterial is an M_Grow_<role> asset on "Universal Render Pipeline/Lit", bounds size == growroom.json extents
//      +/-0.1 (Unity x = bounds.x, y = bounds.z height, z = bounds.y depth) and |min.y| <= 0.05. Summary:
//      [GrowRoomBuilder] imported 12 props, 22 materials, 53 remaps; warnings=<W> (prop update: Grow_Pistil / Grow_LeafLight /
//      Grow_BudDry / Grow_HerbDry added; 15,948 tris).
//   4. Opens City_Ashford.unity, destroys / recreates the scene root "GrowRoom" (placed at (OriginX, FloorTopY,
//      OriginZ); children in room-local metres: local x 0..Width east, local y 0..Height up, local z 0..Depth into the
//      room from the front door wall). Saves the scene. Log: [GrowRoom] built room at origin ... .
//
// Room (interior 3.2 x 4.6 x 2.8 m): world interior x 44.7..47.9, z 53.0..57.6, floor top y = 0.02, ceiling underside
// y = 2.82; walls 0.15 thick -> outer x 44.55..48.05, z 52.85..57.75. Free space: east of the motel rooms (motel
// roof/floor end at x 44.2 -> 0.35 m), north of House_District lane A (slab z 48.5..51.5 -> 1.35 m), west of the
// first north-row house House_43 (x 52.66..59.31 -> 4.61 m), south of the north boundary wall (z 59.7..60 -> 1.95 m);
// the south-row houses end at z 48.5 (4.35 m). Door 1.0 x 2.1 m centred on the front (-Z) wall (local x 1.1..2.1),
// facing the lane. Shell: floor + ceiling + 5 wall slabs (front split L/R + lintel) = 8 boxes, plus the tray bench
// (2 boxes), jar shelf board (1) and side bench (2) = 13 boxes built from GameObject.CreatePrimitive(Cube) with the
// kit materials (Kit_Wall_Concrete walls + ceiling, Kit_Concrete_Sidewalk floor, Kit_Wood_Dark bench / shelf),
// each with a plain BoxCollider (size 1 -> scales with the transform, layer 0, not a trigger) and static flags
// ContributeGI | BatchingStatic | ReflectionProbeStatic so BakeLighting lightmaps the room.
// Props (prefab instances of the imported FBX, named children):
//   Grow_Tent (back-left, yaw 90), Drying_Rack (left wall front, yaw 90), Tray_Seed / Tray_Sprout / Tray_Bush_1..3
//   on the tray bench (top y 0.72, z 1.78 / 2.09 / 2.40 / 2.71 / 3.02), Grow_Lamp over the bench centre (local y 0.62 ->
//   hood 1.95..2.52), Jar_Calm / Jar_Amber / Jar_Pressure on the jar shelf (top y 1.30, x 3.05), Water_Can (floor),
//   Seed_Packets + Scissors on the side bench (top y 0.75).
//
// Shared with SceneWiringBuilder (one source of truth for the coordinates): GrowSiteWorld, GrowStationWorld,
// RosaWorld / RosaYaw, GrowRoomLightWorld, GrowRoomFillWorld.
// Editor-only. UnityEditor + UnityEngine (+ Shader.Find). Compiled against the real Unity 6000.7.1f1 assemblies;
// NOT yet run in the Unity Editor - the main agent runs the batch.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    /// <summary>One grow prop from growroom.json (pure data). bounds are the Blender-space AABBs: x width, y depth, z height.</summary>
    public sealed class GrowPropSpec
    {
        public string Key = "";
        public int Tris;
        public float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
        public readonly List<string> Roles = new List<string>();
        public float SizeX { get { return MaxX - MinX; } }
        public float SizeY { get { return MaxY - MinY; } }
        public float SizeZ { get { return MaxZ - MinZ; } }
    }

    public sealed class GrowRoomManifest
    {
        public readonly List<GrowPropSpec> Props = new List<GrowPropSpec>();
        public readonly List<string> RoleOrder = new List<string>();
        public readonly Dictionary<string, string> Palette = new Dictionary<string, string>();
    }

    /// <summary>Line-based parser for Resources/Props/GrowRoom/growroom.json (indent-2 JSON).</summary>
    public static class GrowRoomManifestParser
    {
        static readonly Regex TopSection = new Regex(@"^\s*""(props|palette)""\s*:\s*\{\s*$");
        static readonly Regex PropStart = new Regex(@"^    ""([A-Za-z0-9_]+)""\s*:\s*\{\s*$");
        static readonly Regex TrisLine = new Regex(@"^\s*""tris""\s*:\s*(\d+)");
        static readonly Regex BoundsLine = new Regex(@"^\s*""bounds""\s*:\s*\{\s*$");
        static readonly Regex BoundAxis = new Regex(@"^\s*""([xyz])""\s*:\s*\[\s*$");
        static readonly Regex RolesLine = new Regex(@"^\s*""roles""\s*:\s*\[\s*$");
        static readonly Regex PairLine = new Regex(@"^\s*""([A-Za-z0-9_]+)""\s*:\s*""([^""]*)""\s*,?\s*$");
        static readonly Regex Quoted = new Regex(@"""([^""]*)""");

        public static GrowRoomManifest Parse(string json)
        {
            GrowRoomManifest m = new GrowRoomManifest();
            if (string.IsNullOrEmpty(json)) return m;
            string[] lines = json.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            bool inProps = false, inPalette = false;
            GrowPropSpec cur = null;
            bool inBounds = false;      // inside a prop's "bounds": { ... } object
            string sub = null;          // "roles" while inside roles [ ... ]
            string axis = null;         // "x" | "y" | "z" while inside one bounds [ ... ] array
            List<float> nums = null;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;

                if (inPalette)
                {
                    if (indent <= 2 && trimmed.StartsWith("}")) { inPalette = false; continue; }
                    Match p = PairLine.Match(line);
                    if (!p.Success) continue;
                    string role = p.Groups[1].Value;
                    if (m.Palette.ContainsKey(role)) continue;
                    m.Palette[role] = p.Groups[2].Value;
                    m.RoleOrder.Add(role);
                    continue;
                }

                if (inProps)
                {
                    if (axis != null)
                    {
                        if (trimmed.StartsWith("]")) { FlushAxis(cur, axis, nums); axis = null; nums = null; continue; }
                        float v;
                        if (float.TryParse(trimmed.TrimEnd(','), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) nums.Add(v);
                        continue;
                    }
                    if (sub == "roles")
                    {
                        if (trimmed.StartsWith("]")) { sub = null; continue; }
                        Match q = Quoted.Match(line);
                        if (q.Success) cur.Roles.Add(q.Groups[1].Value);
                        continue;
                    }
                    if (inBounds)
                    {
                        if (trimmed.StartsWith("}")) { inBounds = false; continue; }
                        Match a = BoundAxis.Match(line);
                        if (a.Success) { axis = a.Groups[1].Value; nums = new List<float>(); }
                        continue;
                    }
                    if (cur == null)
                    {
                        if (indent <= 2 && trimmed.StartsWith("}")) { inProps = false; continue; }
                        Match ps = PropStart.Match(line);
                        if (ps.Success)
                        {
                            cur = new GrowPropSpec { Key = ps.Groups[1].Value };
                            m.Props.Add(cur);
                        }
                        continue;
                    }
                    if (trimmed.StartsWith("}"))
                    {
                        if (indent <= 4) cur = null; // closes the prop block (bounds / roles blocks close deeper)
                        continue;
                    }
                    if (BoundsLine.IsMatch(line)) { inBounds = true; continue; }
                    if (RolesLine.IsMatch(line)) { sub = "roles"; continue; }
                    Match t = TrisLine.Match(line);
                    if (t.Success)
                    {
                        int tv;
                        if (int.TryParse(t.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out tv)) cur.Tris = tv;
                    }
                    continue;
                }

                Match top = TopSection.Match(line);
                if (top.Success)
                {
                    string name = top.Groups[1].Value;
                    inProps = name == "props";
                    inPalette = name == "palette";
                }
            }
            return m;
        }

        private static void FlushAxis(GrowPropSpec cur, string axis, List<float> nums)
        {
            if (cur == null || nums == null || nums.Count < 2) return;
            if (axis == "x") { cur.MinX = nums[0]; cur.MaxX = nums[1]; }
            else if (axis == "y") { cur.MinY = nums[0]; cur.MaxY = nums[1]; }
            else { cur.MinZ = nums[0]; cur.MaxZ = nums[1]; }
        }
    }

    /// <summary>L2-05: imports the 12 grow props (Resources/Props/GrowRoom) and builds the GrowRoom shell + layout.</summary>
    public static class GrowRoomBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string RootName = "GrowRoom";
        public const string PropsFolder = "Assets/_Project/Resources/Props/GrowRoom";
        public const string JsonPath = PropsFolder + "/growroom.json";
        public const string MaterialFolder = "Assets/_Project/Art/Materials/Growroom";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const float GlowEmissionScale = 2.0f;

        // ---- room shell, world coordinates (the GrowRoom root sits at (OriginX, FloorTopY, OriginZ); children are
        // room-local: local x 0..Width east, local y 0..Height up, local z 0..Depth from the front door wall inward) ----
        public const float OriginX = 44.7f;       // interior west face (world x 44.7..47.9)
        public const float OriginZ = 53.0f;       // front (door) wall inner face; the room runs to z 57.6
        public const float FloorTopY = 0.02f;     // floor top (world); ceiling underside = 0.02 + 2.8 = 2.82
        public const float Width = 3.2f;          // interior X
        public const float Depth = 4.6f;          // interior Z
        public const float Height = 2.8f;         // interior Y
        public const float WallThickness = 0.15f;
        public const float FloorThickness = 0.10f, CeilingThickness = 0.08f;
        public const float DoorWidth = 1.0f, DoorHeight = 2.1f, DoorCentreLocalX = 1.6f;
        public const float BenchCentreX = 2.82f, BenchCentreZ = 2.40f, BenchTopY = 0.72f; // tray bench 0.60 x 1.60, top y 0.72
        public const float LampLocalY = 0.62f;    // Prop_Grow_Lamp mesh spans local z 1.33..1.90 -> hood 1.95..2.52, cap under the 2.80 ceiling
        public const float JarShelfTopY = 1.30f, SideBenchTopY = 0.75f;

        // ---- world anchors shared with SceneWiringBuilder (NPC / site / station) and LightningPassBuilder ----
        public static readonly Vector3 GrowSiteWorld = new Vector3(OriginX + Width * 0.5f, FloorTopY, OriginZ + Depth * 0.5f);          // (46.30, 0.02, 55.30) Site_ashford_grow
        public static readonly Vector3 GrowStationWorld = new Vector3(OriginX + BenchCentreX, FloorTopY + 0.95f, OriginZ + BenchCentreZ); // (47.52, 0.97, 55.40) GrowStation proxy at the tray table
        // Gate D audit Major A (2026-12-28): Rosa moved off the door centreline (was 46.30 - her capsule left a 0.45 m gap at the 1.0 m door, impassable for the 0.60 m CharacterController). Now 0.5 m west of the door (world x 45.0).
        public static readonly Vector3 RosaWorld = new Vector3(OriginX + 0.3f, FloorTopY, OriginZ - 0.9f); // (45.00, 0.02, 52.10) - beside the door, clear of x 45.8..46.8
        public const float RosaYaw = 180f;        // facing the lane (south)
        public static readonly Vector3 GrowRoomLightWorld = new Vector3(OriginX + BenchCentreX, FloorTopY + Height - 0.50f, OriginZ + BenchCentreZ); // (47.52, 2.32, 55.40) over the trays, ceiling - 0.50
        public static readonly Vector3 GrowRoomFillWorld = new Vector3(OriginX + DoorCentreLocalX, FloorTopY + 1.78f, OriginZ + 0.35f);    // (46.30, 1.80, 53.35) inside the door

        private const StaticEditorFlags ShellStaticFlags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        // Keep-out rectangles in world XZ used by the clearance check (motel roof/floor x 3.8..44.2, z 49.6..56.2;
        // House_District lane A slab x 44.4..105.4, z 48.5..51.5; north row houses x 52.66..97.14, z 51.50..59.48;
        // south row houses x 44.73..104.71, z 38.76..48.50; north boundary wall z 59.7..60). Extents = the
        // HouseDistrictBuilder segments evaluated on the real houses.json (bounds x / footprint; front plane + depth).
        private struct KeepOut
        {
            public string Name; public float MinX, MaxX, MinZ, MaxZ;
            public KeepOut(string name, float minX, float maxX, float minZ, float maxZ) { Name = name; MinX = minX; MaxX = maxX; MinZ = minZ; MaxZ = maxZ; }
        }
        private static readonly KeepOut[] KeepOuts =
        {
            new KeepOut("Motel (roof/floor east edge)", 3.8f, 44.2f, 49.6f, 56.2f),
            new KeepOut("House_District Lane A slab", 44.4f, 105.4f, 48.5f, 51.5f),
            new KeepOut("House_District north row houses", 52.66f, 97.14f, 51.50f, 59.48f),
            new KeepOut("House_District south row houses", 44.73f, 104.71f, 38.76f, 48.50f),
            new KeepOut("North boundary wall", 0f, 120f, 59.7f, 60.0f),
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Build Grow Room", false, 67)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GrowRoomBuilder] Exit Play Mode before building the grow room.");
                return;
            }
            AssetDatabase.Refresh();
            int warnings = 0;

            string jsonPath = FullPath(JsonPath);
            if (!File.Exists(jsonPath)) { Debug.LogError("[GrowRoomBuilder] not found: " + JsonPath + " - nothing built."); return; }
            GrowRoomManifest manifest = GrowRoomManifestParser.Parse(File.ReadAllText(jsonPath));
            if (manifest.Props.Count == 0) { Debug.LogError("[GrowRoomBuilder] no prop blocks parsed from " + JsonPath); return; }
            if (manifest.Palette.Count == 0) { Debug.LogError("[GrowRoomBuilder] no palette roles parsed from " + JsonPath); return; }
            Shader lit = Shader.Find(LitShaderName);
            if (lit == null) { Debug.LogError("[GrowRoomBuilder] shader '" + LitShaderName + "' not found (URP packages missing?)."); return; }

            EnsureFolder(MaterialFolder);

            // ---- materials M_Grow_<role>.mat (section name == FBX slot name, e.g. M_Grow_Soil) ----
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0;
            for (int i = 0; i < manifest.RoleOrder.Count; i++)
            {
                string role = manifest.RoleOrder[i];
                Material m = BuildMaterial(role, manifest.Palette[role], lit, ref created, ref updated, ref warnings);
                if (m != null) mats[role] = m;
            }
            Debug.Log("[GrowRoomBuilder] materials: " + mats.Count + " (" + created + " created, " + updated + " updated) under " + MaterialFolder);

            // ---- import + verify the 12 props ----
            int ok = 0, failed = 0, remapsTotal = 0;
            Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
            for (int i = 0; i < manifest.Props.Count; i++)
            {
                GrowPropSpec spec = manifest.Props[i];
                int remaps;
                bool good = ImportAndVerifyProp(spec, mats, out remaps, ref warnings);
                remapsTotal += remaps;
                if (good) ok++; else failed++;
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(PropsFolder + "/" + spec.Key + ".fbx");
                if (model != null) models[spec.Key] = model;
                else warnings++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[GrowRoomBuilder] imported " + ok + " props, " + mats.Count + " materials, " + remapsTotal + " remaps; warnings=" + warnings + (failed > 0 ? " (FAILED: " + failed + ")" : ""));

            // ---- scene: shell + layout ----
            BuildScene(models, ref warnings);
        }

        // =====================================================================================================
        //  MATERIALS
        // =====================================================================================================
        private static Material BuildMaterial(string role, string hex, Shader lit, ref int created, ref int updated, ref int warnings)
        {
            string name = "M_" + role; // == the FBX slot name, e.g. M_Grow_Soil
            string matPath = MaterialFolder + "/" + name + ".mat";
            Color color;
            if (!TryHex(hex, out color))
            {
                color = Color.magenta;
                warnings++;
                Debug.LogWarning("[GrowRoomBuilder] " + role + ": bad palette colour '" + hex + "' - using magenta");
            }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(lit); // URP Lit
                mat.name = name;
                AssetDatabase.CreateAsset(mat, matPath);
                created++;
            }
            else
            {
                if (mat.shader != lit) mat.shader = lit;
                updated++;
            }
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", SmoothnessFor(role));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", role == "Grow_Metal" ? 0.5f : 0f);

            if (role == "Grow_Glow")
            {
                // violet grow-lamp diffuser: _EMISSION ON, _EmissionColor = #F2D6FF x 2.0 = (1.90, 1.68, 2.00) (HDR).
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(color.r * GlowEmissionScale, color.g * GlowEmissionScale, color.b * GlowEmissionScale, 1f));
                mat.globalIlluminationFlags = mat.globalIlluminationFlags & ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float SmoothnessFor(string role)
        {
            switch (role)
            {
                case "Grow_Jar": return 0.45f;
                case "Grow_Metal": return 0.40f;
                case "Grow_Lid": return 0.35f;
                case "Grow_Water": return 0.35f;
                case "Grow_Glow": return 0.30f;
                case "Grow_Gauge": return 0.30f;
                case "Grow_Leaf":
                case "Grow_LeafDark":
                case "Grow_Herb":
                case "Grow_Stem":
                case "Grow_Band": return 0.20f;
                case "Grow_Bud": return 0.18f;
                case "Grow_Wood":
                case "Grow_WoodDark":
                case "Grow_Clay": return 0.15f;
                case "Grow_Soil":
                case "Grow_Canvas":
                case "Grow_Paper": return 0.12f;
                default: return 0.15f;
            }
        }

        // =====================================================================================================
        //  PROP IMPORT + VERIFICATION
        // =====================================================================================================
        private static bool ImportAndVerifyProp(GrowPropSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = PropsFolder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull)) { Debug.LogError("[GrowRoomBuilder] " + spec.Key + ": FBX not found at " + fbxPath + " - FAILED"); return false; }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[GrowRoomBuilder] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter) - FAILED"); return false; }

            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.generateSecondaryUV = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.bakeAxisConversion = false; // FBX already carries the baked axis conversion (front +Z, feet at y = 0)
            importer.globalScale = 1f;
            importer.useFileScale = true;

            byte[] fbxBytes = File.ReadAllBytes(fbxFull);
            for (int i = 0; i < spec.Roles.Count; i++)
            {
                string role = spec.Roles[i];
                string slot = "M_" + role;
                Material mat;
                if (!mats.TryGetValue(role, out mat) || mat == null)
                {
                    warnings++;
                    Debug.LogWarning("[GrowRoomBuilder] " + spec.Key + ": role '" + role + "' has no material definition - slot " + slot + " not remapped");
                    continue;
                }
                if (!FbxContainsSlot(fbxBytes, slot)) continue; // only remap slots the FBX really contains
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                remaps++;
            }
            importer.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[GrowRoomBuilder] " + spec.Key + ": model failed to load after import - FAILED"); return false; }
            bool ok = true;
            string fail = "";
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length != 1) { ok = false; fail += " renderers=" + renderers.Length + " (expected 1);"; }
            int slots = 0;
            List<string> bad = new List<string>();
            bool hasBounds = false;
            Bounds bounds = new Bounds();
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null) continue;
                if (!hasBounds) { bounds = rend.bounds; hasBounds = true; } else bounds.Encapsulate(rend.bounds);
                Material[] sm = rend.sharedMaterials;
                for (int m = 0; m < sm.Length; m++)
                {
                    Material mat = sm[m];
                    if (mat == null) { ok = false; fail += " null material slot;"; continue; }
                    slots++;
                    string shaderName = mat.shader != null ? mat.shader.name : "(no shader)";
                    bool litOk = mat.shader != null && shaderName == LitShaderName;
                    bool nameOk = mat.name.StartsWith("M_Grow_", StringComparison.Ordinal);
                    if (!litOk || !nameOk) bad.Add(mat.name + " [" + shaderName + "]");
                }
            }
            if (slots == 0) { ok = false; fail += " no material slots;"; }
            if (bad.Count > 0) { ok = false; fail += " bad materials: " + string.Join(", ", bad.ToArray()) + ";"; }

            string boundsText = "(no bounds)";
            if (hasBounds)
            {
                // growroom.json bounds are Blender-space: x width, y depth, z height -> Unity size (x, z, y).
                Vector3 size = bounds.size, min = bounds.min;
                boundsText = "size=(" + size.x.ToString("F3") + ", " + size.y.ToString("F3") + ", " + size.z.ToString("F3") + ") min=(" + min.x.ToString("F3") + ", " + min.y.ToString("F3") + ", " + min.z.ToString("F3") + ")";
                if (Mathf.Abs(size.x - spec.SizeX) > 0.1f) { ok = false; fail += " size.x " + size.x.ToString("F3") + " != " + spec.SizeX.ToString("F3") + ";"; }
                if (Mathf.Abs(size.y - spec.SizeZ) > 0.1f) { ok = false; fail += " size.y " + size.y.ToString("F3") + " != " + spec.SizeZ.ToString("F3") + ";"; }
                if (Mathf.Abs(size.z - spec.SizeY) > 0.1f) { ok = false; fail += " size.z " + size.z.ToString("F3") + " != " + spec.SizeY.ToString("F3") + ";"; }
                // The hanging grow lamp's origin is at floor level (it hangs at y 1.33..1.90); every other prop sits on y = 0.
                bool hangingLamp = spec.Key != null && spec.Key.IndexOf("Lamp", StringComparison.OrdinalIgnoreCase) >= 0;
                if (hangingLamp) { if (min.y < 1.20f || min.y > 1.45f) { ok = false; fail += " min.y " + min.y.ToString("F3") + " (expected ~1.33 for the hanging lamp);"; } }
                else if (Mathf.Abs(min.y) > 0.05f) { ok = false; fail += " min.y " + min.y.ToString("F3") + " (expected ~0);"; }
            }
            else
            {
                ok = false;
                fail += " no renderer bounds;";
            }
            if (ok) return true;
            Debug.LogError("[GrowRoomBuilder] " + spec.Key + ": " + boundsText + ", " + slots + " slot(s) -> FAILED:" + fail);
            return false;
        }

        public static bool FbxContainsSlot(byte[] fbx, string slot) // public: reused by SignageBuilder (bar props)
        {
            if (fbx == null || string.IsNullOrEmpty(slot)) return false;
            byte[] pat = Encoding.ASCII.GetBytes(slot);
            int n = pat.Length;
            if (fbx.Length < n) return false;
            for (int i = 0; i <= fbx.Length - n; i++)
            {
                int j = 0;
                while (j < n && fbx[i + j] == pat[j]) j++;
                if (j != n) continue;
                int after = i + n;
                if (after < fbx.Length)
                {
                    byte c = fbx[after];
                    bool ident = (c >= (byte)'A' && c <= (byte)'Z') || (c >= (byte)'a' && c <= (byte)'z') || (c >= (byte)'0' && c <= (byte)'9') || c == (byte)'_';
                    if (ident) continue;
                }
                return true;
            }
            return false;
        }

        // =====================================================================================================
        //  SCENE: GrowRoom root (shell + benches / shelf + props)
        // =====================================================================================================
        private static void BuildScene(Dictionary<string, GameObject> models, ref int warnings)
        {
            Scene scene;
            try
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[GrowRoom] could not open " + ScenePath); return; }
            }
            catch (Exception ex)
            {
                Debug.LogError("[GrowRoom] could not open " + ScenePath + ": " + ex.GetType().Name + ": " + ex.Message);
                return;
            }
            AssetDatabase.Refresh();

            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == RootName) UnityEngine.Object.DestroyImmediate(rootGo);
            }
            GameObject root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(OriginX, FloorTopY, OriginZ);
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            Transform rt = root.transform;

            Material matWall = LoadKitMaterial("Kit_Wall_Concrete.mat", ref warnings);
            Material matFloor = LoadKitMaterial("Kit_Concrete_Sidewalk.mat", ref warnings);
            Material matWood = LoadKitMaterial("Kit_Wood_Dark.mat", ref warnings);

            // ---- shell: floor + ceiling + 5 wall slabs (front wall split left/right + lintel -> 1.0 x 2.1 m doorway) ----
            float t = WallThickness, h = Height, halfH = h * 0.5f;
            float doorL = DoorCentreLocalX - DoorWidth * 0.5f; // 1.1
            float doorR = DoorCentreLocalX + DoorWidth * 0.5f; // 2.1
            int boxes = 0;
            AddBox(rt, "Grow_Floor", new Vector3(Width * 0.5f, -FloorThickness * 0.5f, Depth * 0.5f), new Vector3(Width + 2f * t, FloorThickness, Depth + 2f * t), matFloor, ref boxes);
            AddBox(rt, "Grow_Ceiling", new Vector3(Width * 0.5f, h + CeilingThickness * 0.5f, Depth * 0.5f), new Vector3(Width + 2f * t, CeilingThickness, Depth + 2f * t), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Back", new Vector3(Width * 0.5f, halfH, Depth + t * 0.5f), new Vector3(Width + 2f * t, h, t), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Left", new Vector3(-t * 0.5f, halfH, Depth * 0.5f), new Vector3(t, h, Depth), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Right", new Vector3(Width + t * 0.5f, halfH, Depth * 0.5f), new Vector3(t, h, Depth), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Front_L", new Vector3((doorL - t) * 0.5f, halfH, -t * 0.5f), new Vector3(doorL + t, h, t), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Front_R", new Vector3((doorR + Width + t) * 0.5f, halfH, -t * 0.5f), new Vector3(Width + t - doorR, h, t), matWall, ref boxes);
            AddBox(rt, "Grow_Wall_Front_Lintel", new Vector3(DoorCentreLocalX, (DoorHeight + h) * 0.5f, -t * 0.5f), new Vector3(DoorWidth, h - DoorHeight, t), matWall, ref boxes);

            // ---- tray bench (top 0.60 x 0.06 x 1.60 at y 0.72, base 0.52 x 0.66 x 1.50), jar shelf board (top y 1.30),
            //      side bench (top 0.70 x 0.05 x 0.40 at y 0.75) - Kit_Wood_Dark ----
            AddBox(rt, "Tray_Bench_Top", new Vector3(BenchCentreX, BenchTopY - 0.03f, BenchCentreZ), new Vector3(0.60f, 0.06f, 1.60f), matWood, ref boxes);
            AddBox(rt, "Tray_Bench_Base", new Vector3(BenchCentreX, 0.33f, BenchCentreZ), new Vector3(0.52f, 0.66f, 1.50f), matWood, ref boxes);
            AddBox(rt, "Jar_Shelf_Board", new Vector3(3.05f, JarShelfTopY - 0.025f, 0.91f), new Vector3(0.22f, 0.05f, 0.92f), matWood, ref boxes);
            AddBox(rt, "Side_Bench_Top", new Vector3(2.20f, SideBenchTopY - 0.025f, 4.30f), new Vector3(0.70f, 0.05f, 0.40f), matWood, ref boxes);
            AddBox(rt, "Side_Bench_Base", new Vector3(2.20f, 0.35f, 4.30f), new Vector3(0.62f, 0.70f, 0.34f), matWood, ref boxes);

            // ---- props (prefab instances of the imported FBX) ----
            int placed = 0;
            PlaceProp(rt, scene, models, "Prop_Grow_Tent", "Grow_Tent", new Vector3(0.62f, 0f, 3.70f), 90f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Drying_Rack", "Drying_Rack", new Vector3(0.30f, 0f, 1.25f), 90f, ref placed, ref warnings);
            // 5 trays on the tray bench (top y 0.72): seed -> sprout -> 3 bushes, row pitch 0.31 m (z 1.78 .. 3.02)
            PlaceProp(rt, scene, models, "Prop_Planter_Tray_Seed", "Tray_Seed", new Vector3(BenchCentreX, BenchTopY, 1.78f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Planter_Tray_Sprout", "Tray_Sprout", new Vector3(BenchCentreX, BenchTopY, 2.09f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Planter_Tray_Bush", "Tray_Bush_1", new Vector3(BenchCentreX, BenchTopY, 2.40f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Planter_Tray_Bush", "Tray_Bush_2", new Vector3(BenchCentreX, BenchTopY, 2.71f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Planter_Tray_Bush", "Tray_Bush_3", new Vector3(BenchCentreX, BenchTopY, 3.02f), 0f, ref placed, ref warnings);
            // grow lamp over the bench centre: mesh spans local y 1.33..1.90 -> hood 1.95..2.52 above the floor (ceiling 2.80)
            PlaceProp(rt, scene, models, "Prop_Grow_Lamp", "Grow_Lamp", new Vector3(BenchCentreX, LampLocalY, BenchCentreZ), 0f, ref placed, ref warnings);
            // 3 curing jars on the jar shelf (top y 1.30, x 3.05): Calm (front), Amber, Pressure
            PlaceProp(rt, scene, models, "Prop_Curing_Jar_Calm", "Jar_Calm", new Vector3(3.05f, JarShelfTopY, 0.62f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Curing_Jar_Amber", "Jar_Amber", new Vector3(3.05f, JarShelfTopY, 0.91f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Curing_Jar_Pressure", "Jar_Pressure", new Vector3(3.05f, JarShelfTopY, 1.20f), 0f, ref placed, ref warnings);
            // water can on the floor in front of the bench; seed packets + scissors on the side bench (top y 0.75)
            PlaceProp(rt, scene, models, "Prop_Water_Can", "Water_Can", new Vector3(2.25f, 0f, 1.50f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Seed_Packets", "Seed_Packets", new Vector3(2.06f, SideBenchTopY, 4.30f), 0f, ref placed, ref warnings);
            PlaceProp(rt, scene, models, "Prop_Trim_Scissors", "Scissors", new Vector3(2.34f, SideBenchTopY, 4.30f), 0f, ref placed, ref warnings);

            // ---- clearance check: outer shell footprint vs the greybox / House_District keep-outs ----
            float ox0 = OriginX - t, ox1 = OriginX + Width + t, oz0 = OriginZ - t, oz1 = OriginZ + Depth + t;
            int overlaps = 0;
            string gaps = "";
            for (int k = 0; k < KeepOuts.Length; k++)
            {
                KeepOut ko = KeepOuts[k];
                bool overlap = ox0 < ko.MaxX - 0.001f && ox1 > ko.MinX + 0.001f && oz0 < ko.MaxZ - 0.001f && oz1 > ko.MinZ + 0.001f;
                float gap;
                if (overlap)
                {
                    overlaps++;
                    gap = 0f;
                    Debug.LogWarning("[GrowRoom] room outer shell (x " + ox0.ToString("F2") + ".." + ox1.ToString("F2") + ", z " + oz0.ToString("F2") + ".." + oz1.ToString("F2") + ") overlaps '" + ko.Name + "'");
                }
                else
                {
                    float dx = Mathf.Max(0f, Mathf.Max(ox0 - ko.MaxX, ko.MinX - ox1));
                    float dz = Mathf.Max(0f, Mathf.Max(oz0 - ko.MaxZ, ko.MinZ - oz1));
                    gap = Mathf.Max(dx, dz);
                }
                gaps += (k > 0 ? ", " : "") + ko.Name + " " + gap.ToString("F2") + " m";
            }

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[GrowRoom] clearance: room outer x " + ox0.ToString("F2") + ".." + ox1.ToString("F2") + ", z " + oz0.ToString("F2") + ".." + oz1.ToString("F2") + " -> " + gaps + "; overlaps " + overlaps);
            Debug.Log("[GrowRoom] built room at origin (" + OriginX + ", " + FloorTopY + ", " + OriginZ + ") interior " + Width + " x " + Depth + " x " + Height + " m; door " + DoorWidth + " x " + DoorHeight + " m on the front (-Z) wall (local x " + doorL + ".." + doorR + "), facing the lane; " + boxes + " boxes, " + placed + " props, materials " + (matWall != null ? matWall.name : "(none)") + " / " + (matFloor != null ? matFloor.name : "(none)") + " / " + (matWood != null ? matWood.name : "(none)") + "; scene saved " + saved + "; warnings=" + warnings);
        }

        /// <summary>One shell / bench / shelf box: a built-in Cube scaled to the slab, primitive collider replaced by a plain
        /// BoxCollider (size 1 -> scales with the transform), layer 0, kit material, lightmap-static flags.</summary>
        private static GameObject AddBox(Transform parent, string name, Vector3 localCentre, Vector3 size, Material mat, ref int count)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider auto = go.GetComponent<Collider>();
            if (auto != null) UnityEngine.Object.DestroyImmediate(auto); // replaced by the explicit BoxCollider below
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            go.layer = 0;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = Vector3.one;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, ShellStaticFlags);
            EditorUtility.SetDirty(go);
            count++;
            return go;
        }

        private static GameObject PlaceProp(Transform parent, Scene scene, Dictionary<string, GameObject> models, string propKey, string childName, Vector3 localPos, float yaw, ref int placed, ref int warnings)
        {
            GameObject model;
            if (!models.TryGetValue(propKey, out model) || model == null)
            {
                warnings++;
                Debug.LogWarning("[GrowRoom] prop '" + propKey + "' not imported - " + childName + " skipped");
                return null;
            }
            GameObject go = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
            if (go == null)
            {
                warnings++;
                Debug.LogWarning("[GrowRoom] could not instantiate " + propKey + " - " + childName + " skipped");
                return null;
            }
            go.name = childName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            go.layer = 0;
            placed++;
            return go;
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        private static Material LoadKitMaterial(string file, ref int warnings)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/" + file);
            if (m == null)
            {
                warnings++;
                Debug.LogWarning("[GrowRoom] kit material missing: Assets/_Project/Art/Materials/" + file + " - the boxes keep the default material");
            }
            return m;
        }

        private static bool TryHex(string hex, out Color color)
        {
            color = Color.magenta;
            if (string.IsNullOrEmpty(hex)) return false;
            string h = hex.Trim();
            if (h.StartsWith("#")) h = h.Substring(1);
            if (h.Length != 6) return false;
            int r, g, b;
            if (!int.TryParse(h.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)) return false;
            if (!int.TryParse(h.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)) return false;
            if (!int.TryParse(h.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)) return false;
            color = new Color(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }

        private static string FullPath(string assetPath)
        {
            const string prefix = "Assets/";
            if (assetPath != null && assetPath.StartsWith(prefix, StringComparison.Ordinal)) return Application.dataPath + "/" + assetPath.Substring(prefix.Length);
            return assetPath;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) || AssetDatabase.IsValidFolder(assetFolder)) return;
            string[] parts = assetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
