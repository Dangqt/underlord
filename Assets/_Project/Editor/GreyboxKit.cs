// GreyboxKit.cs — UNDERLORD modular greybox kit helpers: material slots + primitive builders.
// Docs: docs/art/kit-rules.md (sec. 4 material slots) and docs/art/palette.md (sec. 2-3 hex tables, sec. 1 Simple Lit).
// The hex / smoothness / metallic / emission values below mirror palette.md and are checked against it.
//
// T-009 greybox tier, kept compatible with plan.html v3.2 (detailed low-poly): URP Lit is the v3.2 default shader and
// Simple Lit is allowed, so these Simple Lit greybox materials stay valid. Matte (Specular Highlights off), emission on the
// two glow slots only, 128 px Point placeholder textures from PixelTextures (T_*.png), 128 px sky gradients for the dusk/day skybox.
// Property names checked in Unity 6000.7.1f1 (Ashford + City B builders ran for real on 2026-12-27): Simple Lit _BaseMap,
// _BaseColor, _Smoothness, _SpecColor, _SpecularHighlights, _EmissionColor and keyword _SPECULARHIGHLIGHTS_OFF.
//
// Editor-only. Uses UnityEngine / UnityEditor / AssetDatabase only: no URP types, no AI Navigation,
// no TextMeshPro, no Input System and no project runtime scripts — the file compiles in a fresh URP project.
using UnityEditor;
using UnityEngine;

namespace Underlord.EditorTools
{
    /// <summary>Material slots for the UNDERLORD kit (docs/art/kit-rules.md §4).</summary>
    public enum MatId
    {
        // Neutral kit slots — shared by every city, never re-coloured.
        TrimDark,
        WallConcrete,
        Sidewalk,
        Asphalt,
        MetalRust,
        WoodDark,
        GlassDark,
        GlowWarm,
        // Ashford identity slots — palette-swapped per city (City_B adds its own CityB_* materials).
        WallPrimary,
        WallSecondary,
        GroundDirt,
        AccentA,
        AccentB,
        SignNeon,
    }

    /// <summary>One row of the palette table (docs/art/palette.md §2–§3).</summary>
    public sealed class MatEntry
    {
        public readonly MatId Id;
        public readonly string AssetName;
        public readonly string Hex;
        public readonly float Smoothness;
        public readonly float Metallic;
        public readonly string Use;
        public readonly string EmissionHex;
        public readonly float EmissionIntensity;

        public MatEntry(MatId id, string assetName, string hex, float smoothness, float metallic, string use,
            string emissionHex = null, float emissionIntensity = 0f)
        {
            Id = id;
            AssetName = assetName;
            Hex = hex;
            Smoothness = smoothness;
            Metallic = metallic;
            Use = use;
            EmissionHex = emissionHex;
            EmissionIntensity = emissionIntensity;
        }

        public bool HasEmission { get { return !string.IsNullOrEmpty(EmissionHex); } }
    }

    /// <summary>One row of a non-Ashford city identity palette (kit-rules.md sec. 6). Asset name = &lt;City&gt;_&lt;suffix of the Ashford_ name&gt;.</summary>
    public sealed class CityOverride
    {
        public readonly MatId Id;
        public readonly string Hex;
        public readonly float Smoothness;
        public readonly float Metallic;
        public readonly string EmissionHex;
        public readonly float EmissionIntensity;

        public CityOverride(MatId id, string hex, float smoothness, float metallic, string emissionHex = null, float emissionIntensity = 0f)
        {
            Id = id;
            Hex = hex;
            Smoothness = smoothness;
            Metallic = metallic;
            EmissionHex = emissionHex;
            EmissionIntensity = emissionIntensity;
        }
    }

    public static class GreyboxKit
    {
        public const string MaterialFolder = "Assets/_Project/Art/Materials";
        public const string SceneFolder = "Assets/_Project/Scenes";

        /// <summary>Kit structural grid in metres (kit-rules.md §1).</summary>
        public const float Grid = 2.0f;
        /// <summary>Kit detail grid in metres (openings, trim, prop offsets).</summary>
        public const float DetailGrid = 0.5f;

        /// <summary>City key prefix for identity materials (kit-rules.md sec. 6): Ashford_* / CityB_*. Neutral Kit_* slots are shared.</summary>
        public const string CityAshford = "Ashford";
        public const string CityB = "CityB";
        /// <summary>City whose identity materials GetMaterial(id) / ApplyMaterial(go, id) / Geo.* resolve. A builder sets it (try/finally) and restores CityAshford.</summary>
        public static string DefaultCity = CityAshford;

        /// <summary>Palette table — mirrors docs/art/palette.md §2 (neutral) and §3 (Ashford identity).</summary>
        public static readonly MatEntry[] Materials =
        {
            // ---- Neutral kit slots: identical hex in every city --------------------------------
            new MatEntry(MatId.TrimDark,      "Kit_Trim_Dark",         "#3A3A3E", 0.20f, 0.10f, "door leaves, frames, poles, TV, stools, thin dark metal"),
            new MatEntry(MatId.WallConcrete,  "Kit_Wall_Concrete",     "#9A968C", 0.12f, 0.00f, "flat roofs, car-wash body, boundary walls"),
            new MatEntry(MatId.Sidewalk,      "Kit_Concrete_Sidewalk", "#B0AA9C", 0.12f, 0.00f, "sidewalks, floor slabs, walkway, alley floor, pillow"),
            new MatEntry(MatId.Asphalt,       "Kit_Asphalt",           "#3B3B3D", 0.15f, 0.00f, "road, motel parking court"),
            new MatEntry(MatId.MetalRust,     "Kit_Metal_Rust",        "#8C4A2A", 0.25f, 0.35f, "still, barrels, pumpjack, water tower, dumpster, trash cans, wheels"),
            new MatEntry(MatId.WoodDark,      "Kit_Wood_Dark",         "#5A3E2B", 0.15f, 0.00f, "bar, counters, crates, shelves, tables, workbench, wooden doors"),
            new MatEntry(MatId.GlassDark,     "Kit_Glass_Dark",        "#1E2A33", 0.78f, 0.05f, "opaque dark panes: false windows, bay doors, vending panel, bottles"),
            new MatEntry(MatId.GlowWarm,      "Kit_Glow_Warm",         "#FFD9A0", 0.30f, 0.00f, "bulbs, tubes, lamp lenses and shades (emissive fixture meshes)", "#FFC680", 2.2f),
            // ---- Ashford identity slots: swapped per city --------------------------------------
            new MatEntry(MatId.WallPrimary,   "Ashford_Wall_Primary",   "#C9B594", 0.08f, 0.00f, "sun-bleached stucco: motel + hardware walls, mattress"),
            new MatEntry(MatId.WallSecondary, "Ashford_Wall_Secondary", "#8A5A44", 0.10f, 0.00f, "dusty brick: The Rusty Spur walls"),
            new MatEntry(MatId.GroundDirt,    "Ashford_Ground_Dirt",    "#B08A5E", 0.05f, 0.00f, "dust base ground under and around the block"),
            new MatEntry(MatId.AccentA,       "Ashford_Accent_Dust",    "#D8B98A", 0.10f, 0.00f, "accent A (sun-bleached dust): road dashes, sign boards, counter tops, billboard, jars"),
            new MatEntry(MatId.AccentB,       "Ashford_Accent_Rust",    "#C26A2B", 0.22f, 0.20f, "accent B (rusted amber): vending machine, parked car, jukebox, sign tower, bay lintels"),
            new MatEntry(MatId.SignNeon,      "Ashford_Sign_Neon",      "#FF9F43", 0.30f, 0.00f, "emissive sign faces and glow panels", "#FF8A2B", 3.0f),
        };

        /// <summary>City B identity palette (docs/art/palette.md sec. 3.2, docs/art/city-b-greybox.md). Mirrors the six CityB_* rows;
        /// the 8 neutral Kit_* slots are shared unchanged. Asset names: CityB_Wall_Primary, CityB_Wall_Secondary, CityB_Ground_Dirt,
        /// CityB_Accent_A, CityB_Accent_B, CityB_Sign_Neon.</summary>
        public static readonly CityOverride[] CityBOverrides =
        {
            new CityOverride(MatId.WallPrimary,   "#A7B0A8", 0.08f, 0.00f),
            new CityOverride(MatId.WallSecondary, "#6E5A52", 0.10f, 0.00f),
            new CityOverride(MatId.GroundDirt,    "#8E8F7F", 0.05f, 0.00f),
            new CityOverride(MatId.AccentA,       "#4FA3A0", 0.12f, 0.00f),
            new CityOverride(MatId.AccentB,       "#E0583C", 0.22f, 0.20f),
            new CityOverride(MatId.SignNeon,      "#FF5C7A", 0.30f, 0.00f, "#FF4F6A", 3.0f),
        };

        /// <summary>URP Simple Lit first (the T-009 greybox materials; v3.2 allows Simple Lit and defaults to URP Lit for painted assets); Lit and Standard as safe fallbacks.</summary>
        static readonly string[] LitShaderNames =
        {
            "Universal Render Pipeline/Simple Lit",
            "Universal Render Pipeline/Lit",
            "Standard",
        };

        // ---------------------------------------------------------------------------------------
        //  Lookups
        // ---------------------------------------------------------------------------------------
        public static MatEntry Entry(MatId id)
        {
            for (int i = 0; i < Materials.Length; i++)
            {
                if (Materials[i].Id == id) return Materials[i];
            }
            throw new System.ArgumentOutOfRangeException("id", "No palette entry for " + id);
        }

        public static string AssetPath(MatId id)
        {
            return AssetPath(id, CityAshford);
        }

        public static string AssetPath(MatId id, string cityKey)
        {
            return MaterialFolder + "/" + AssetNameFor(id, cityKey) + ".mat";
        }

        /// <summary>True for the six identity slots (their base asset names start with "Ashford_"); false for the shared neutral Kit_* slots.</summary>
        public static bool IsIdentitySlot(MatId id)
        {
            return Entry(id).AssetName.StartsWith("Ashford_");
        }

        /// <summary>Material asset name for a city: Ashford (or neutral slots) = the base name; other cities = "&lt;cityKey&gt;_&lt;suffix&gt;" (e.g. CityB_Wall_Primary).</summary>
        public static string AssetNameFor(MatId id, string cityKey)
        {
            string baseName = Entry(id).AssetName;
            if (!baseName.StartsWith("Ashford_")) return baseName;          // neutral Kit_* slot: shared
            if (string.IsNullOrEmpty(cityKey) || cityKey == CityAshford) return baseName;
            // kit-rules.md sec. 6 slot names: <City>_Wall_Primary, _Wall_Secondary, _Ground_Dirt, _Accent_A, _Accent_B, _Sign_Neon
            // (Ashford's own two accents are named Ashford_Accent_Dust / Ashford_Accent_Rust.)
            switch (id)
            {
                case MatId.WallPrimary: return cityKey + "_Wall_Primary";
                case MatId.WallSecondary: return cityKey + "_Wall_Secondary";
                case MatId.GroundDirt: return cityKey + "_Ground_Dirt";
                case MatId.AccentA: return cityKey + "_Accent_A";
                case MatId.AccentB: return cityKey + "_Accent_B";
                case MatId.SignNeon: return cityKey + "_Sign_Neon";
            }
            return cityKey + "_" + baseName.Substring("Ashford_".Length);
        }

        /// <summary>Palette row override for a city identity slot (City B only today); null for Ashford and for neutral slots.</summary>
        public static CityOverride OverrideFor(MatId id, string cityKey)
        {
            if (cityKey != CityB) return null;
            for (int i = 0; i < CityBOverrides.Length; i++)
            {
                if (CityBOverrides[i].Id == id) return CityBOverrides[i];
            }
            return null;
        }

        // ---------------------------------------------------------------------------------------
        //  Materials
        // ---------------------------------------------------------------------------------------
        public static Shader ResolveLitShader()
        {
            for (int i = 0; i < LitShaderNames.Length; i++)
            {
                Shader s = Shader.Find(LitShaderNames[i]);
                if (s == null) continue;
                if (i == LitShaderNames.Length - 1)
                    Debug.LogWarning("[GreyboxKit] URP Simple Lit and Lit not found — falling back to shader '" + LitShaderNames[i] + "'. Install/enable URP for correct rendering.");
                return s;
            }
            Debug.LogError("[GreyboxKit] No lit shader found (tried URP/Simple Lit, URP/Lit, Standard). Generated materials were not created.");
            return null;
        }

        /// <summary>
        /// Loads Assets/_Project/Art/Materials/&lt;AssetName&gt;.mat, creating it if missing, and (re)applies
        /// the palette row. Idempotent: safe to call on every build.
        /// </summary>
        public static Material GetMaterial(MatId id)
        {
            return GetMaterial(id, DefaultCity);
        }

        /// <summary>City-aware material load/create: identity slots of a non-Ashford city get a &lt;City&gt;_* asset with the city's
        /// override hex / smoothness / metallic / emission (GreyboxKit.CityBOverrides); neutral Kit_* slots and Ashford are unchanged.</summary>
        public static Material GetMaterial(MatId id, string cityKey)
        {
            MatEntry e = Entry(id);
            CityOverride ov = OverrideFor(id, cityKey);
            string assetName = AssetNameFor(id, cityKey);
            string hex = ov != null ? ov.Hex : e.Hex;
            float smoothness = ov != null ? ov.Smoothness : e.Smoothness;
            float metallic = ov != null ? ov.Metallic : e.Metallic;
            string emissionHex = ov != null ? ov.EmissionHex : e.EmissionHex;
            float emissionIntensity = ov != null ? ov.EmissionIntensity : e.EmissionIntensity;
            bool hasEmission = !string.IsNullOrEmpty(emissionHex);

            Shader shader = ResolveLitShader();
            if (shader == null) return null;

            EnsureFolder(MaterialFolder);
            string path = MaterialFolder + "/" + assetName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = false;
            if (mat == null)
            {
                mat = new Material(shader);
                mat.name = assetName;
                created = true;
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            // ---- base colour + smoothness (URP Simple Lit / Lit names, plus Standard fallback names) ----
            Color baseColor = ToMaterialColor(ParseHex(hex));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor); // URP Simple Lit / Lit
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);         // Standard fallback
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            // ---- metallic -> specular (Simple Lit is a specular-workflow shader and has no _Metallic) ----
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic); // kept for the Lit / Standard fallbacks
            Color specColor = metallic <= 0f
                ? new Color(0.04f, 0.04f, 0.04f, 1f) // dielectric floor; default Simple Lit _SpecColor is far too shiny for PS1
                : new Color(baseColor.r * metallic, baseColor.g * metallic, baseColor.b * metallic, 1f);
            if (mat.HasProperty("_SpecColor")) mat.SetColor("_SpecColor", specColor);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);

            // ---- matte greybox tier: Specular Highlights off (= Simple Lit Advanced Options toggle; keyword is Unity-unverified) ----
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");

            // ---- placeholder pixel texture (128 px, Point; greybox stand-in for the v3.2 painted 256/512 atlases) + per-surface tiling ----
            PixelTextures.TexSpec texSpec = PixelTextures.Spec(id);
            if (texSpec != null)
            {
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PixelTextures.AssetPath(id));
                if (texture != null)
                {
                    Vector2 tiling = new Vector2(texSpec.TilesX, texSpec.TilesY);
                    if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", texture); mat.SetTextureScale("_BaseMap", tiling); }
                    if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", texture); mat.SetTextureScale("_MainTex", tiling); }
                }
            }
            else
            {
                // flat slots (TrimDark, SignNeon): no texture, tiling back to 1 in case the material had one before
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", Vector2.one);
                if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", Vector2.one);
            }

            if (hasEmission)
            {
                Color em = ToMaterialColor(ParseHex(emissionHex)) * emissionIntensity;
                em.a = 1f;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", em);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            else
            {
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }

            if (created) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void ApplyMaterial(GameObject go, MatId id)
        {
            ApplyMaterial(go, id, DefaultCity);
        }

        public static void ApplyMaterial(GameObject go, MatId id, string cityKey)
        {
            Material m = GetMaterial(id, cityKey);
            if (m == null) return;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = m; // sharedMaterial: never per-object instances, no MaterialPropertyBlock
        }

        // ---------------------------------------------------------------------------------------
        //  Colour + folder helpers
        // ---------------------------------------------------------------------------------------
        public static Color ParseHex(string hex)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c))
            {
                Debug.LogWarning("[GreyboxKit] Bad hex colour '" + hex + "' — using magenta.");
                return Color.magenta;
            }
            return c;
        }

        /// <summary>Hex colours are authored in sRGB; material colour properties are linear in a Linear project.</summary>
        public static Color ToMaterialColor(Color srgb)
        {
            return PlayerSettings.colorSpace == ColorSpace.Linear ? srgb.linear : srgb;
        }

        public static void EnsureFolders()
        {
            EnsureFolder(MaterialFolder);
            EnsureFolder(SceneFolder);
        }

        public static void EnsureFolder(string assetFolder)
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
    }

    /// <summary>
    /// Primitive builders used by the greybox generator. Every box takes world-space min/max bounds
    /// (x0..x1, y0..y1, z0..z1) so the numbers in the code read exactly like the tables in docs/art/ashford-greybox.md.
    /// Built-in primitives are placeholders for the modular kit meshes; they are all static-flagged for baking.
    /// </summary>
    public static class Geo
    {
        const StaticEditorFlags GeometryFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;

        /// <summary>Organisational empty at the origin (never static, never a collider).</summary>
        public static Transform Group(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        /// <summary>Plain named empty (anchors). No collider, no renderer, no script.</summary>
        public static GameObject Empty(string name, Transform parent, Vector3 position, float yawDegrees)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            return go;
        }

        /// <summary>Axis-aligned box from world-space bounds, matte greybox material, default BoxCollider.</summary>
        public static GameObject Box(string name, Transform parent, float x0, float x1, float y0, float y1, float z0, float z1,
            MatId mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            go.transform.localScale = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
            GreyboxKit.ApplyMaterial(go, mat);
            if (!collider) StripColliders(go);
            MarkStatic(go);
            return go;
        }

        /// <summary>Rotated box: centre + size + euler angles (used for the pumpjack beam).</summary>
        public static GameObject BoxRot(string name, Transform parent, Vector3 center, Vector3 size, Vector3 euler,
            MatId mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            GreyboxKit.ApplyMaterial(go, mat);
            if (!collider) StripColliders(go);
            MarkStatic(go);
            return go;
        }

        /// <summary>Upright cylinder standing on baseY. Collider (if any) is a BoxCollider matching the bounds.</summary>
        public static GameObject Cyl(string name, Transform parent, float cx, float baseY, float cz, float radius,
            float height, MatId mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(cx, baseY + height * 0.5f, cz);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            StripColliders(go); // the primitive's CapsuleCollider does not match a cylinder's bounds
            if (collider)
            {
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.size = new Vector3(1f, 2f, 1f); // primitive local bounds: 1 unit wide, 2 units tall
            }
            GreyboxKit.ApplyMaterial(go, mat);
            MarkStatic(go);
            return go;
        }

        static void StripColliders(GameObject go)
        {
            Collider[] cols = go.GetComponents<Collider>();
            for (int i = 0; i < cols.Length; i++) Object.DestroyImmediate(cols[i]);
        }

        static void MarkStatic(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, GeometryFlags);
        }
    }
}
