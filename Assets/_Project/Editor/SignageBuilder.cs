// SignageBuilder.cs - UNDERLORD VT-07: painted signage on the Ashford structures, billboards and bar props.
//
// Menu:  Underlord/Build Signage   (-executeMethod Underlord.EditorTools.SignageBuilder.Build)
// Run order: GrowRoomBuilder.Build -> SignageBuilder.Build -> LightingPassBuilder.Apply -> VisualToneBuilder.Apply ->
// BakeBuilder.BakeLighting (the sign materials are plain URP Lit, so VisualToneBuilder leaves them alone; the boards /
// posts are static, the bar props are decor).
//
// What Build() does (idempotent):
//   1. AssetDatabase.Refresh(); imports Art/Textures/Signs/*.png (10 painted boards: sRGB, mips, max 1024, Clamp,
//      CompressedHQ, aniso 4) and creates/updates Art/Materials/Signs/M_Sign_<Name>.mat (URP Lit, _BaseMap = the
//      painting, _BaseColor white, _Smoothness 0.25, _Metallic 0). Emissive (bloom threshold 1.1): M_Sign_Spur
//      (_EmissionColor 1.9), M_Sign_Diner (1.5), M_Sign_CarWash (1.5), M_Sign_GrowRoom (1.0) - _EmissionMap = the
//      painting, _EMISSION on. Painted (no emission): Hardware, MotelOffice, Lane_Residential, Lane_Motel,
//      Billboard_Heartland, Billboard_Green.
//   2. Scene root "Signage" (destroyed + rebuilt, NOT under RuntimeRoot): thin boards = painted wood box 0.06 thick
//      (Kit_Wood_Dark) + sign Quad 0.006 in front (no colliders; the layers are decor). Store boards 2.8 x 0.875 m
//      (3.2:1 = the 512 x 160 paintings); grow-room board 2.0 x 0.625 m (fits between the 2.1 m door top and the
//      2.82 m ceiling); lane signs 0.90 x 0.262 m / 0.80 x 0.28 m on a 0.065 x 1.6 x 0.065 m post; billboards
//      6.4 x 2.4 m (2.67:1 = the 1024 x 384 paintings) on a dark wood back panel (6.56 x 2.56 x 0.06).
//      Quad facing: Unity's Quad faces local -Z -> yaw 0 faces -Z (motel / grow room / Heartland billboard /
//      Lane_Motel post), yaw 180 faces +Z (south-side facades + Diner board + Green billboard), yaw 90 faces -X.
//      Anchor constants (SignBoardSpec / BillboardSpec) are public so probes / docs can cite them.
//      Positions are read from AshfordGreyboxBuilder.cs (Spur x 6..30 z 2..22, door 26.6..27.7, sign prop x 19.5..26.0
//      y 3.05..4.05 at z 22..22.22; hardware x 34..58 z 4..22, door 44.75..47.25, sign prop x 40..52 y 3.70..4.70 at
//      z 22..22.24; car wash x 62..90 z 8..22, bays 65..70 / 73..78 / 81..86, lintels y 3.70..4.00, sign tower y >= 5.20;
//      no diner building -> board on two posts in the gap x 58..62 at z 21.46; motel canopy 2.70..2.85, z 47.3..50,
//      posts x 4.3 / 14 / 24 / 34 / 43.7; grow room front wall z 52.85, door x 45.8..46.8, top 2.12, ceiling 2.82;
//      lane A x 44.4..105.4 z 48.5..51.5, House_06 x 58.13..64.07, House_44 x 61.81..68.80, existing Billboard_Prop
//      x 64.5..75.5 y 4.2..7.4 z 45.9..46.1).
//   3. Billboards: Billboard_Heartland (6.4 x 2.4) mounted on the existing greybox Billboard_Prop frame (its posts +
//      board already stand at x 64.5..75.5, z 45.9..46.1, facing the street) - board centre (70.0, 5.80, 45.84) facing
//      -Z; Billboard_Green (6.4 x 2.4) on two 0.14 x 0.14 x 4.6 m posts in the open billboard gap of the south row
//      (x 64.4..75.6 has no houses), board centre (70.0, 3.40, 47.90) facing +Z toward residential lane A (z 48.5..51.5).
//   4. Bar props (Resources/Props/Bar: 3 FBX + props.json parsed with GrowRoomManifestParser): 9 materials
//      Art/Materials/Bar/M_Bottle_<role>.mat (URP Lit, palette hex; glass Amber / AmberHi 0.55, label 0.15, ink 0.20,
//      cap 0.40, foil 0.45 metallic 0.4, cork / wood / woodDark 0.15), ModelImporter + AddRemap for the M_Bottle_<role>
//      slots the FBX really contains (FbxContainsSlot), verify 1 renderer / M_Bottle_* URP Lit / bounds == props.json
//      extents +/-0.1 / min.y ~ 0. Summary: [BarProps] imported 3 props, 9 materials, 22 remaps; warnings=<W>.
//      Scene root "Bar_Props" (destroyed + rebuilt): Case_HardwareCounter (47.6, 1.22, 10.55) on the counter top
//      (Hardware_Counter_Top y 1.15..1.22, x 40.9..51.1, z 10.15..10.95; register x 42.2..42.9), Crate_SpurBackBar
//      (17.0, 1.00, 11.55) on the back-bar cabinet top (y 1.00, z 11.1..11.75; shelves start at y 1.50), Bottle_Still
//      (33.2, 0.62, 12.95) on Still_Crate near the alley still (x 32.75..33.65, z 12.65..13.25, top 0.62),
//      Bottle_Shelf_1 (16.0, 1.56, 11.22) + Bottle_Shelf_2 (17.6, 1.56, 11.22) on Spur_BackBar_Shelf_1 (top y 1.56,
//      x 10.5..22.5, z 11.1..11.35; existing bottles x 11.5 / 13 / 14.5 / 19 / 20.5 / 22) - 5 prefab instances, no
//      colliders, layer 0.
//   5. Logs: [Signage] materials: ...; [Signage] built signage: signs 10 (facade x6, posts x2, billboards x2),
//      materials 10, scene saved True; warnings=0. [BarProps] imported 3 props, 9 materials, 22 remaps; warnings=0 +
//      [BarProps] placed 5 props under Bar_Props.
//
// Editor-only. Compiled against the real Unity 6000.7.1f1 assemblies; NOT yet run in the Unity Editor - the main agent
// runs the batch.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.EditorTools
{
    /// <summary>VT-07: sign materials + facade boards / posts / billboards (scene root Signage) + bar prop import and
    /// placement (scene root Bar_Props).</summary>
    public static class SignageBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City_Ashford.unity";
        public const string SignsTextureFolder = "Assets/_Project/Art/Textures/Signs";
        public const string SignsMatFolder = "Assets/_Project/Art/Materials/Signs";
        public const string BarPropsFolder = "Assets/_Project/Resources/Props/Bar";
        public const string BarJsonPath = BarPropsFolder + "/props.json";
        public const string BarMatFolder = "Assets/_Project/Art/Materials/Bar";
        public const string LitShaderName = "Universal Render Pipeline/Lit";
        public const string SignRootName = "Signage";
        public const string BarRootName = "Bar_Props";
        public const string BoardWoodMatPath = "Assets/_Project/Art/Materials/Kit_Wood_Dark.mat";
        public const string PostWoodMatPath = "Assets/_Project/Art/Materials/Kit_Trim_Dark.mat";
        public const float SignSmoothness = 0.25f;
        public const float BoardThickness = 0.06f, QuadGap = 0.006f, BackPanelMargin = 0.16f, BackPanelThickness = 0.06f;

        // =====================================================================================================
        //  DATA
        // =====================================================================================================
        public sealed class SignMatSpec
        {
            public string Name, Texture; public float Emission;
            public SignMatSpec(string name, string texture, float emission) { Name = name; Texture = texture; Emission = emission; }
        }

        // 10 paintings in Art/Textures/Signs (Signs/ + ".png"). Emission per VT-07: Spur 1.9, Diner 1.5, CarWash 1.5, GrowRoom 1.0.
        public static readonly SignMatSpec[] SignMaterials =
        {
            new SignMatSpec("M_Sign_Spur",                 "Sign_Spur",                 1.9f),
            new SignMatSpec("M_Sign_Hardware",             "Sign_Hardware",             0f),
            new SignMatSpec("M_Sign_Diner",                "Sign_Diner",                1.5f),
            new SignMatSpec("M_Sign_CarWash",              "Sign_CarWash",              1.5f),
            new SignMatSpec("M_Sign_MotelOffice",          "Sign_MotelOffice",          0f),
            new SignMatSpec("M_Sign_GrowRoom",             "Sign_GrowRoom",             1.0f),
            new SignMatSpec("M_Sign_Billboard_Heartland",  "Sign_Billboard_Heartland",  0f),
            new SignMatSpec("M_Sign_Billboard_Green",      "Sign_Billboard_Green",      0f),
            new SignMatSpec("M_Sign_Lane_Residential",     "Sign_Lane_Residential",     0f),
            new SignMatSpec("M_Sign_Lane_Motel",           "Sign_Lane_Motel",           0f),
        };

        /// <summary>One board: world Centre = the board's back plane centre (wall / canopy / post plane), Yaw 0 faces -Z,
        /// 180 faces +Z, 90 faces -X. PostHeight &gt; 0 adds posts (single central post when SinglePost, else two posts at
        /// the board ends inset by PostInset) from GroundY up.</summary>
        public sealed class SignBoardSpec
        {
            public string Name, Mat, Kind, Note;
            public Vector3 Centre;
            public float Yaw, Width, Height;
            public float PostHeight, GroundY, PostThickness, PostInset;
            public bool SinglePost;
        }

        public sealed class BillboardSpec
        {
            public string Name, Mat, Note;
            public Vector3 Centre;
            public float Yaw, Width, Height;
            public float PostHeight, GroundY, PostThickness, PostInset;
            public bool Posts;
        }

        // Facade x6 + lane posts x2 (all against real greybox extents - see the header comment).
        public static readonly SignBoardSpec[] Boards =
        {
            Board("Sign_Spur_Board", "M_Sign_Spur", "facade", 28.30f, 3.05f, 22.00f, 180f, 2.80f, 0.875f,
                "Rusty Spur street facade (wall face z 22.0, wall top 4.30, door x 26.6..27.7 top 2.30) above the door, right of the existing sign prop x 19.5..26.0"),
            Board("Sign_Hardware_Board", "M_Sign_Hardware", "facade", 46.00f, 3.10f, 22.00f, 180f, 2.80f, 0.875f,
                "hardware front wall (z 22.0) above the door x 44.75..47.25 (top 2.50), below the sign prop y 3.70..4.70"),
            BoardOnPosts("Sign_Diner_Board", "M_Sign_Diner", 60.00f, 3.10f, 21.46f, 180f, 2.80f, 0.875f, 3.40f, 0f, 0.10f, 0.14f,
                "no diner building in the greybox: board on two posts in the gap x 58..62 between the hardware (x 58) and the car wash (x 62) at z 21.46, facing the street in front of the diner site marker (60, 0.10, 30)"),
            Board("Sign_CarWash_Board", "M_Sign_CarWash", "facade", 75.50f, 4.60f, 22.00f, 180f, 2.80f, 0.875f,
                "car wash facade (z 22.0) above the bay lintels (y 3.70..4.00) and below the sign tower (y >= 5.20)"),
            Board("Sign_MotelOffice_Board", "M_Sign_MotelOffice", "facade", 6.50f, 2.78f, 47.30f, 0f, 2.80f, 0.875f,
                "on the motel walkway canopy front edge (z 47.3, canopy 2.70..2.85) at room 1 / the office end (x 6.5, posts at 4.3 / 14), facing the court"),
            Board("Sign_GrowRoom_Board", "M_Sign_GrowRoom", "facade", 46.30f, 2.49f, 52.85f, 0f, 2.00f, 0.625f,
                "grow room front wall (z 52.85) above the door x 45.8..46.8 (top 2.12) and below the ceiling (2.82), 2.0 x 0.625 m, facing the lane"),
            Post("Sign_Lane_Residential_Post", "M_Sign_Lane_Residential", 44.12f, 1.47f, 50.60f, 90f, 0.90f, 0.262f, 1.60f, 0.0f,
                "single 0.065 x 1.6 m post at the west entrance of residential lane A (lane x 44.4..105.4, z 48.5..51.5), 0.12 m east of the motel east wall (x 44.0), facing -X"),
            Post("Sign_Lane_Motel_Post", "M_Sign_Lane_Motel", 22.00f, 1.48f, 46.60f, 0f, 0.80f, 0.28f, 1.60f, 0.02f,
                "single 0.065 x 1.6 m post on the motel parking court (asphalt top 0.02) at z 46.6, 0.85 m north of the wheel stop at x 22, facing the street"),
        };

        public static readonly BillboardSpec[] Billboards =
        {
            new BillboardSpec { Name = "Billboard_Heartland", Mat = "M_Sign_Billboard_Heartland", Centre = new Vector3(70.0f, 5.80f, 45.84f), Yaw = 0f, Width = 6.4f, Height = 2.4f,
                Note = "on the existing greybox Billboard_Prop (posts x 65.4..65.6 / 74.4..74.6, board x 64.5..75.5 y 4.2..7.4 z 45.9..46.1) facing -Z to the street, back panel on the old board face z 45.90" },
            new BillboardSpec { Name = "Billboard_Green", Mat = "M_Sign_Billboard_Green", Centre = new Vector3(70.0f, 3.40f, 47.90f), Yaw = 180f, Width = 6.4f, Height = 2.4f,
                Posts = true, PostHeight = 4.6f, GroundY = 0f, PostThickness = 0.14f, PostInset = 0.07f,
                Note = "two 0.14 x 0.14 x 4.6 m posts at the board ends in the open billboard gap of the south row (x 66.8..73.2, z 47.76..47.97), facing +Z to lane A (z 48.5..51.5)" },
        };

        private static SignBoardSpec Board(string name, string mat, string kind, float x, float y, float z, float yaw, float w, float h, string note)
        {
            return new SignBoardSpec { Name = name, Mat = mat, Kind = kind, Centre = new Vector3(x, y, z), Yaw = yaw, Width = w, Height = h, Note = note };
        }

        private static SignBoardSpec BoardOnPosts(string name, string mat, float x, float y, float z, float yaw, float w, float h, float postHeight, float groundY, float postThickness, float postInset, string note)
        {
            SignBoardSpec s = Board(name, mat, "facade", x, y, z, yaw, w, h, note);
            s.PostHeight = postHeight; s.GroundY = groundY; s.PostThickness = postThickness; s.PostInset = postInset; s.SinglePost = false;
            return s;
        }

        private static SignBoardSpec Post(string name, string mat, float x, float y, float z, float yaw, float w, float h, float postHeight, float groundY, string note)
        {
            return new SignBoardSpec { Name = name, Mat = mat, Kind = "lane", Centre = new Vector3(x, y, z), Yaw = yaw, Width = w, Height = h, PostHeight = postHeight, GroundY = groundY, PostThickness = 0.065f, SinglePost = true, Note = note };
        }

        // ---- bar props ----
        private static readonly string[] BarPlacements = { "Case_HardwareCounter", "Crate_SpurBackBar", "Bottle_Still", "Bottle_Shelf_1", "Bottle_Shelf_2" };
        private struct BarPlacement { public string Child, Prop; public Vector3 Pos; public float Yaw; public string Note; }
        private static readonly BarPlacement[] BarPropPlacements =
        {
            new BarPlacement { Child = "Case_HardwareCounter", Prop = "Prop_Bottle_Case", Pos = new Vector3(47.60f, 1.22f, 10.55f), Yaw = 0f,
                Note = "hardware counter top (Hardware_Counter_Top y 1.15..1.22, x 40.9..51.1, z 10.15..10.95; register x 42.2..42.9) - 47.35..47.85 x 10.38..10.72" },
            new BarPlacement { Child = "Crate_SpurBackBar", Prop = "Prop_Bottle_Crate", Pos = new Vector3(17.00f, 1.00f, 11.55f), Yaw = 0f,
                Note = "Spur back-bar cabinet top (y 1.00, x 10.5..22.5, z 11.1..11.75; shelves start at y 1.50 z <= 11.35) - z 11.37..11.73, top 1.358" },
            new BarPlacement { Child = "Bottle_Still", Prop = "Prop_Bottle_Bourbon", Pos = new Vector3(33.20f, 0.62f, 12.95f), Yaw = 0f,
                Note = "Still_Crate near the alley still (x 32.75..33.65, y 0.10..0.62, z 12.65..13.25) - crate top 0.62" },
            new BarPlacement { Child = "Bottle_Shelf_1", Prop = "Prop_Bottle_Bourbon", Pos = new Vector3(16.00f, 1.56f, 11.22f), Yaw = 0f,
                Note = "Spur_BackBar_Shelf_1 top (y 1.56, x 10.5..22.5, z 11.1..11.35; existing bottles x 11.5 / 13 / 14.5 / 19 / 20.5 / 22)" },
            new BarPlacement { Child = "Bottle_Shelf_2", Prop = "Prop_Bottle_Bourbon", Pos = new Vector3(17.60f, 1.56f, 11.22f), Yaw = 0f,
                Note = "Spur_BackBar_Shelf_1 top, second bottle" },
        };

        // =====================================================================================================
        //  MENU / ENTRY POINT
        // =====================================================================================================
        [MenuItem("Underlord/Build Signage", false, 68)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Signage] Exit Play Mode before building the signage.");
                return;
            }
            int warnings = 0;
            try
            {
                AssetDatabase.Refresh();
                Shader lit = Shader.Find(LitShaderName);
                if (lit == null) { Debug.LogError("[Signage] shader '" + LitShaderName + "' not found - nothing built."); return; }

                EnsureFolder(SignsMatFolder);
                Dictionary<string, Material> signMats = BuildSignMaterials(lit, ref warnings);
                Dictionary<string, GameObject> barModels = ImportBarProps(lit, ref warnings);

                Material boardWood = AssetDatabase.LoadAssetAtPath<Material>(BoardWoodMatPath);
                Material postWood = AssetDatabase.LoadAssetAtPath<Material>(PostWoodMatPath);
                if (boardWood == null) { warnings++; Debug.LogWarning("[Signage] board material missing: " + BoardWoodMatPath + " - boards use the default material"); }
                if (postWood == null) { warnings++; Debug.LogWarning("[Signage] post material missing: " + PostWoodMatPath + " - posts use the default material"); }

                Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError("[Signage] could not open " + ScenePath); return; }

                string signNote = BuildSignageScene(scene, signMats, boardWood, postWood, ref warnings);
                string barNote = PlaceBarProps(scene, barModels, ref warnings);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                bool saved = EditorSceneManager.SaveScene(scene, ScenePath);

                Debug.Log("[Signage] " + barNote);
                Debug.Log("[Signage] built signage: " + signNote + ", scene saved " + saved + "; warnings=" + warnings);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Signage] failed: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        // =====================================================================================================
        //  SIGN MATERIALS (Art/Textures/Signs -> Art/Materials/Signs/M_Sign_<Name>.mat, URP Lit)
        // =====================================================================================================
        private static Dictionary<string, Material> BuildSignMaterials(Shader lit, ref int warnings)
        {
            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0, texChanged = 0, missing = 0;
            for (int i = 0; i < SignMaterials.Length; i++)
            {
                SignMatSpec spec = SignMaterials[i];
                string texPath = SignsTextureFolder + "/" + spec.Texture + ".png";
                if (!File.Exists(FullPath(texPath))) { missing++; warnings++; Debug.LogWarning("[Signage] sign texture missing: " + texPath + " (" + spec.Name + " skipped)"); continue; }
                ImportSignTexture(texPath, ref texChanged);
                Texture tex = AssetDatabase.LoadAssetAtPath<Texture>(texPath);
                string matPath = SignsMatFolder + "/" + spec.Name + ".mat";
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(lit); mat.name = spec.Name; AssetDatabase.CreateAsset(mat, matPath); created++; }
                else { if (mat.shader != lit) mat.shader = lit; updated++; }
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", SignSmoothness);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_SmoothnessTextureChannel", 0f);
                if (spec.Emission > 0f)
                {
                    mat.SetTexture("_EmissionMap", tex);
                    mat.SetColor("_EmissionColor", new Color(spec.Emission, spec.Emission, spec.Emission, 1f));
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = mat.globalIlluminationFlags & ~MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                else
                {
                    mat.SetTexture("_EmissionMap", null);
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.DisableKeyword("_EMISSION");
                }
                EditorUtility.SetDirty(mat);
                mats[spec.Name] = mat;
            }
            Debug.Log("[Signage] materials: " + mats.Count + " under " + SignsMatFolder + " (" + created + " created, " + updated + " updated, " + texChanged + " texture importer(s) updated, " + missing + " missing); emissive: M_Sign_Spur 1.9, M_Sign_Diner 1.5, M_Sign_CarWash 1.5, M_Sign_GrowRoom 1.0; painted: Hardware, MotelOffice, Lane_Residential, Lane_Motel, Billboard_Heartland, Billboard_Green");
            return mats;
        }

        private static void ImportSignTexture(string assetPath, ref int changed)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            bool dirty = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (ti.anisoLevel != 4) { ti.anisoLevel = 4; dirty = true; }
            if (ti.filterMode != FilterMode.Trilinear) { ti.filterMode = FilterMode.Trilinear; dirty = true; }
            if (!dirty) return;
            ti.SaveAndReimport();
            changed++;
        }

        // =====================================================================================================
        //  SCENE: Signage root (boards, lane posts, billboards)
        // =====================================================================================================
        private static string BuildSignageScene(Scene scene, Dictionary<string, Material> signMats, Material boardWood, Material postWood, ref int warnings)
        {
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == SignRootName) UnityEngine.Object.DestroyImmediate(rootGo);
            }
            GameObject root = new GameObject(SignRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            int facade = 0, posts = 0, billboards = 0, built = 0;
            for (int i = 0; i < Boards.Length; i++)
            {
                SignBoardSpec b = Boards[i];
                Material signMat;
                if (!signMats.TryGetValue(b.Mat, out signMat) || signMat == null)
                {
                    warnings++;
                    Debug.LogWarning("[Signage] " + b.Name + ": material " + b.Mat + " missing - skipped");
                    continue;
                }
                BuildBoard(root.transform, b, signMat, boardWood, postWood);
                if (b.Kind == "lane") posts++; else facade++;
                built++;
                Debug.Log("[Signage] sign " + b.Name + " [" + b.Mat + "] at (" + b.Centre.x.ToString("F2") + ", " + b.Centre.y.ToString("F2") + ", " + b.Centre.z.ToString("F2") + ") yaw " + b.Yaw.ToString("F0")
                    + ", board " + b.Width.ToString("F2") + " x " + b.Height.ToString("F2") + " m" + (b.PostHeight > 0f ? ", post " + b.PostThickness.ToString("F3") + " x " + b.PostHeight.ToString("F2") + " m from y " + b.GroundY.ToString("F2") : "")
                    + " - " + b.Note);
            }
            for (int i = 0; i < Billboards.Length; i++)
            {
                BillboardSpec b = Billboards[i];
                Material signMat;
                if (!signMats.TryGetValue(b.Mat, out signMat) || signMat == null)
                {
                    warnings++;
                    Debug.LogWarning("[Signage] " + b.Name + ": material " + b.Mat + " missing - skipped");
                    continue;
                }
                BuildBillboard(root.transform, b, signMat, boardWood, postWood);
                billboards++;
                built++;
                Debug.Log("[Signage] billboard " + b.Name + " [" + b.Mat + "] at (" + b.Centre.x.ToString("F2") + ", " + b.Centre.y.ToString("F2") + ", " + b.Centre.z.ToString("F2") + ") yaw " + b.Yaw.ToString("F0")
                    + ", board " + b.Width.ToString("F2") + " x " + b.Height.ToString("F2") + " m, back panel " + (b.Width + BackPanelMargin).ToString("F2") + " x " + (b.Height + BackPanelMargin).ToString("F2")
                    + (b.Posts ? ", 2 posts " + b.PostThickness.ToString("F2") + " x " + b.PostHeight.ToString("F1") + " m" : ", no posts (mounted on the existing greybox billboard frame)") + " - " + b.Note);
            }
            EditorUtility.SetDirty(root);
            return "signs " + built + " (facade x" + facade + ", posts x" + posts + ", billboards x" + billboards + "), materials " + signMats.Count;
        }

        /// <summary>One painted board: group at the back-plane centre facing local -Z; wood box 0.06 thick + sign Quad
        /// 0.006 in front (+ optional posts behind). No colliders.</summary>
        private static void BuildBoard(Transform parent, SignBoardSpec b, Material signMat, Material boardWood, Material postWood)
        {
            GameObject group = new GameObject(b.Name);
            group.transform.SetParent(parent, false);
            group.transform.position = b.Centre;
            group.transform.rotation = Quaternion.Euler(0f, b.Yaw, 0f);
            group.transform.localScale = Vector3.one;

            MakeBox(group.transform, "Board", new Vector3(0f, 0f, -BoardThickness * 0.5f), new Vector3(b.Width, b.Height, BoardThickness), boardWood);
            MakeQuad(group.transform, "Face", new Vector3(0f, 0f, -(BoardThickness + QuadGap)), new Vector2(b.Width, b.Height), signMat);

            if (b.PostHeight > 0f)
            {
                float pt = b.PostThickness;
                float postZ = pt * 0.5f; // local +Z is behind the board
                float postY = (b.GroundY + b.PostHeight * 0.5f) - b.Centre.y;
                if (b.SinglePost)
                {
                    MakeBox(group.transform, "Post", new Vector3(0f, postY, postZ), new Vector3(pt, b.PostHeight, pt), postWood);
                }
                else
                {
                    float dx = b.Width * 0.5f - b.PostInset - pt * 0.5f;
                    MakeBox(group.transform, "Post_L", new Vector3(-dx, postY, postZ), new Vector3(pt, b.PostHeight, pt), postWood);
                    MakeBox(group.transform, "Post_R", new Vector3(dx, postY, postZ), new Vector3(pt, b.PostHeight, pt), postWood);
                }
            }
            EditorUtility.SetDirty(group);
        }

        /// <summary>Billboard: dark wood back panel (board + 0.16 m margin, 0.06 thick) + board + Quad + optional two
        /// 0.14 x 4.6 m posts behind the panel.</summary>
        private static void BuildBillboard(Transform parent, BillboardSpec b, Material signMat, Material boardWood, Material postWood)
        {
            GameObject group = new GameObject(b.Name);
            group.transform.SetParent(parent, false);
            group.transform.position = b.Centre;
            group.transform.rotation = Quaternion.Euler(0f, b.Yaw, 0f);
            group.transform.localScale = Vector3.one;

            float t = BackPanelThickness;
            MakeBox(group.transform, "BackPanel", new Vector3(0f, 0f, t * 0.5f), new Vector3(b.Width + BackPanelMargin, b.Height + BackPanelMargin, t), postWood);
            MakeBox(group.transform, "Board", new Vector3(0f, 0f, -BoardThickness * 0.5f), new Vector3(b.Width, b.Height, BoardThickness), boardWood);
            MakeQuad(group.transform, "Face", new Vector3(0f, 0f, -(BoardThickness + QuadGap)), new Vector2(b.Width, b.Height), signMat);

            if (b.Posts)
            {
                float pt = b.PostThickness;
                float postZ = t + pt * 0.5f; // behind the back panel
                float postY = (b.GroundY + b.PostHeight * 0.5f) - b.Centre.y;
                float dx = b.Width * 0.5f - b.PostInset - pt * 0.5f;
                MakeBox(group.transform, "Post_L", new Vector3(-dx, postY, postZ), new Vector3(pt, b.PostHeight, pt), postWood);
                MakeBox(group.transform, "Post_R", new Vector3(dx, postY, postZ), new Vector3(pt, b.PostHeight, pt), postWood);
            }
            EditorUtility.SetDirty(group);
        }

        // =====================================================================================================
        //  BAR PROPS: import (Resources/Props/Bar -> Art/Materials/Bar/M_Bottle_<role>.mat + remaps) + placement
        // =====================================================================================================
        private static Dictionary<string, GameObject> ImportBarProps(Shader lit, ref int warnings)
        {
            Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
            string jsonPath = FullPath(BarJsonPath);
            if (!File.Exists(jsonPath)) { warnings++; Debug.LogError("[BarProps] " + BarJsonPath + " not found - bar props skipped"); return models; }
            GrowRoomManifest manifest = GrowRoomManifestParser.Parse(File.ReadAllText(jsonPath));
            if (manifest.Props.Count == 0 || manifest.Palette.Count == 0) { warnings++; Debug.LogError("[BarProps] no props / palette parsed from " + BarJsonPath + " - bar props skipped"); return models; }
            EnsureFolder(BarMatFolder);

            Dictionary<string, Material> mats = new Dictionary<string, Material>();
            int created = 0, updated = 0;
            for (int i = 0; i < manifest.RoleOrder.Count; i++)
            {
                string role = manifest.RoleOrder[i];
                Material m = BuildBarMaterial(role, manifest.Palette[role], lit, ref created, ref updated, ref warnings);
                if (m != null) mats[role] = m;
            }

            int ok = 0, failed = 0, remapsTotal = 0;
            for (int i = 0; i < manifest.Props.Count; i++)
            {
                GrowPropSpec spec = manifest.Props[i];
                int remaps;
                bool good = ImportAndVerifyBarProp(spec, mats, out remaps, ref warnings);
                remapsTotal += remaps;
                if (good) ok++; else failed++;
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(BarPropsFolder + "/" + spec.Key + ".fbx");
                if (model != null) models[spec.Key] = model; else warnings++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[BarProps] materials: " + mats.Count + " under " + BarMatFolder + " (" + created + " created, " + updated + " updated)");
            Debug.Log("[BarProps] imported " + ok + " props, " + mats.Count + " materials, " + remapsTotal + " remaps; warnings=" + warnings + (failed > 0 ? " (FAILED: " + failed + ")" : ""));
            return models;
        }

        private static float BarSmoothness(string role)
        {
            switch (role)
            {
                case "Bottle_Amber":
                case "Bottle_AmberHi": return 0.55f; // glass
                case "Bottle_Foil": return 0.45f;    // foil neck wrap (metallic 0.4)
                case "Bottle_Cap": return 0.40f;
                case "Bottle_Ink": return 0.20f;
                default: return 0.15f;               // Label, Wood, WoodDark, Cork
            }
        }

        private static Material BuildBarMaterial(string role, string hex, Shader lit, ref int created, ref int updated, ref int warnings)
        {
            string name = "M_" + role; // == the FBX slot name, e.g. M_Bottle_Amber
            string matPath = BarMatFolder + "/" + name + ".mat";
            Color color;
            if (!TryHex(hex, out color)) { color = Color.magenta; warnings++; Debug.LogWarning("[BarProps] " + role + ": bad palette colour '" + hex + "' - using magenta"); }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(lit); mat.name = name; AssetDatabase.CreateAsset(mat, matPath); created++; }
            else { if (mat.shader != lit) mat.shader = lit; updated++; }
            mat.name = name;
            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", BarSmoothness(role));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", role == "Bottle_Foil" ? 0.4f : 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool ImportAndVerifyBarProp(GrowPropSpec spec, Dictionary<string, Material> mats, out int remaps, ref int warnings)
        {
            remaps = 0;
            string fbxPath = BarPropsFolder + "/" + spec.Key + ".fbx";
            string fbxFull = FullPath(fbxPath);
            if (!File.Exists(fbxFull)) { Debug.LogError("[BarProps] " + spec.Key + ": FBX not found at " + fbxPath + " - FAILED"); return false; }
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[BarProps] " + spec.Key + ": " + fbxPath + " is not imported as a model (no ModelImporter) - FAILED"); return false; }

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
                    Debug.LogWarning("[BarProps] " + spec.Key + ": role '" + role + "' has no material definition - slot " + slot + " not remapped");
                    continue;
                }
                if (!GrowRoomBuilder.FbxContainsSlot(fbxBytes, slot)) continue; // only remap slots the FBX really contains
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
                remaps++;
            }
            importer.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) { Debug.LogError("[BarProps] " + spec.Key + ": model failed to load after import - FAILED"); return false; }
            bool ok = true;
            string fail = "", boundsText = "(no bounds)";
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
                    bool litOk = shaderName == LitShaderName;
                    bool nameOk = mat.name.StartsWith("M_Bottle_", StringComparison.Ordinal);
                    if (!litOk || !nameOk) bad.Add(mat.name + " [" + shaderName + "]");
                }
            }
            if (slots == 0) { ok = false; fail += " no material slots;"; }
            if (bad.Count > 0) { ok = false; fail += " bad materials: " + string.Join(", ", bad.ToArray()) + ";"; }
            if (hasBounds)
            {
                // props.json bounds are Blender-space: x width, y depth, z height -> Unity size (x, z, y).
                Vector3 size = bounds.size, min = bounds.min;
                boundsText = "size=(" + size.x.ToString("F3") + ", " + size.y.ToString("F3") + ", " + size.z.ToString("F3") + ") min=(" + min.x.ToString("F3") + ", " + min.y.ToString("F3") + ", " + min.z.ToString("F3") + ")";
                if (Mathf.Abs(size.x - spec.SizeX) > 0.1f) { ok = false; fail += " size.x " + size.x.ToString("F3") + " != " + spec.SizeX.ToString("F3") + ";"; }
                if (Mathf.Abs(size.y - spec.SizeZ) > 0.1f) { ok = false; fail += " size.y " + size.y.ToString("F3") + " != " + spec.SizeZ.ToString("F3") + ";"; }
                if (Mathf.Abs(size.z - spec.SizeY) > 0.1f) { ok = false; fail += " size.z " + size.z.ToString("F3") + " != " + spec.SizeY.ToString("F3") + ";"; }
                if (Mathf.Abs(min.y) > 0.05f) { ok = false; fail += " min.y " + min.y.ToString("F3") + " (expected ~0);"; }
            }
            else { ok = false; fail += " no renderer bounds;"; }
            if (ok)
            {
                Debug.Log("[BarProps] " + spec.Key + ": OK " + boundsText + ", " + slots + " slot(s), " + remaps + " remap(s)");
                return true;
            }
            Debug.LogError("[BarProps] " + spec.Key + ": " + boundsText + ", " + slots + " slot(s) -> FAILED:" + fail);
            return false;
        }

        private static string PlaceBarProps(Scene scene, Dictionary<string, GameObject> models, ref int warnings)
        {
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                if (rootGo.name == BarRootName) UnityEngine.Object.DestroyImmediate(rootGo);
            }
            GameObject root = new GameObject(BarRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            int placed = 0;
            for (int i = 0; i < BarPropPlacements.Length; i++)
            {
                BarPlacement p = BarPropPlacements[i];
                GameObject model;
                if (!models.TryGetValue(p.Prop, out model) || model == null)
                {
                    warnings++;
                    Debug.LogWarning("[BarProps] prop '" + p.Prop + "' not imported - " + p.Child + " skipped");
                    continue;
                }
                GameObject go = PrefabUtility.InstantiatePrefab(model, scene) as GameObject;
                if (go == null) { warnings++; Debug.LogWarning("[BarProps] could not instantiate " + p.Prop + " - " + p.Child + " skipped"); continue; }
                go.name = p.Child;
                go.transform.SetParent(root.transform, false);
                go.transform.position = p.Pos;
                go.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);
                go.transform.localScale = Vector3.one;
                go.layer = 0;
                placed++;
                Debug.Log("[BarProps] placed " + p.Child + " (" + p.Prop + ") at (" + p.Pos.x.ToString("F2") + ", " + p.Pos.y.ToString("F2") + ", " + p.Pos.z.ToString("F2") + ") yaw " + p.Yaw.ToString("F0") + " - " + p.Note);
            }
            EditorUtility.SetDirty(root);
            return "[BarProps] placed " + placed + " props under " + BarRootName + " (" + string.Join(", ", BarPlacements) + ")";
        }

        // =====================================================================================================
        //  HELPERS
        // =====================================================================================================
        private static GameObject MakeBox(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col); // decor: no collider, never blocks the player / NavMesh
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            go.layer = 0;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private static GameObject MakeQuad(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity; // Unity's Quad faces local -Z
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.layer = 0;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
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
