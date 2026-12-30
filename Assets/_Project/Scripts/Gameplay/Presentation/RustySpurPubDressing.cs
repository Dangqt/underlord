using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Dresses The Rusty Spur interior into a warm, clean, high-poly walnut roadhouse pub (round 3 rework).
    /// Authored measurements are in the OLD Ashford block (x 6..30, z 11..21.8, floor y 0.10, ceiling 4.30);
    /// ASHFORD BASE-TOWN REWORK (2026-12-30): the whole runtime root "RustySpur_MoviePubDressing" is rigidly
    /// translated by the C2 row_a delta (-25, +3.0) once after building (children use absolute old-block coords
    /// while the root sits at origin), so the pub lands at the relocated Spur interior x -19..5, z 14.0..24.8
    /// (fronting Main Street's south sidewalk back edge at z=25.0, docs/team/ashford-compact-v5-lod-nav.md):
    ///   - 5 brass pendant lamps (tapered shades, warm #F0C878 bulbs) hanging over the bar counter + warm pub lights
    ///   - 3-tier backlit walnut liquor display shelves + 24 muted glass bottles (5 tones) + brass bar mirror
    ///   - 3 steady muted-amber/warm wall plaques ("BOURBON", "COLD BEER", "LIVE MUSIC")
    ///   - green-felt pool table lamp (tapered shades) + brass bar, tabletop candle lanterns, dartboard &amp; ceiling beams
    ///
    /// ROUND 3: every part is a cached TownMeshKit high-poly mesh (BeveledBox 8 % / 2 %, SmoothCylinder 16 / 20,
    /// SmoothSphere 16x10, TaperedCylinder) built through TownMeshKit.MeshObject — zero primitive GameObjects.
    /// Palette: walnut #5A3E2B, wood #6B4A2E, brass #C9A23A, oxblood #8A3E34, felt green #2F5D45, slate #8FA3B0,
    /// warm glow #F0C878; steady emissive only (no pulsing/flicker).
    /// </summary>
    public sealed class RustySpurPubDressing : MonoBehaviour
    {
        // Blueprint §2 muted palette (exact sRGB hex literals).
        private static readonly Color Walnut = new Color(0.353f, 0.243f, 0.169f, 1f);    // #5A3E2B
        private static readonly Color Brass = new Color(0.788f, 0.635f, 0.227f, 1f);     // #C9A23A
        private static readonly Color Warm = new Color(0.941f, 0.784f, 0.471f, 1f);      // #F0C878
        private static readonly Color Emerald = new Color(0.184f, 0.365f, 0.271f, 1f);   // #2F5D45
        private static readonly Color Oxblood = new Color(0.541f, 0.243f, 0.204f, 1f);   // #8A3E34
        private static readonly Color SlateBlue = new Color(0.267f, 0.345f, 0.416f, 1f); // #44586A
        private static readonly Color Slate = new Color(0.561f, 0.639f, 0.690f, 1f);     // #8FA3B0

        private readonly List<Material> _ownedMaterials = new List<Material>();

        private Material _woodDark;
        private Material _brassMat;
        private Material _bulbGlow;
        private Material _neonAmber;
        private Material _feltGreen;
        private Material _mirrorMat;
        private Material _oxblood;
        private Material[] _bottleMats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
        }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (name.IndexOf("Ashford", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (FindAnyObjectByType<RustySpurPubDressing>() != null) return;
            GameObject go = new GameObject("RustySpur_MoviePubDressing");
            go.AddComponent<RustySpurPubDressing>();
        }

        // C2 row_a relocation delta (docs/team/ashford-compact-v5-lod-nav.md): old block 6..62, 2..22 -> new -19..37, 5.0..25.0.
        private const float RowADx = -25f;
        private const float RowADz = 3.0f;

        private void Start()
        {
            BuildMaterials();
            BuildPubInterior();
            // Rigid translation-only move: every child of the root was placed at old-block world coords while the
            // root sat at the origin, so shifting the root once carries lamps, lights, shelves, neon and furniture.
            transform.position = new Vector3(RowADx, 0f, RowADz);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            _bottleMats = null;
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            if (emissive == null) emissive = lit;

            // Normal-map pass (docs/team/town-normal-maps.md, seat N2): the walnut joinery (ceiling beams, back-bar
            // cabinet + shelves, bar counter, mirror / plaque frames) takes the shared TownTextureLibrary Wood albedo
            // + normal map through MakeLit(shader, color, metal, smooth, surface, tiling); _BaseColor stays #5A3E2B.
            // Tiling 3.0 = 3 plank repeats across one 0..1 face (beams / cabinet fronts / shelf boards ~2-10 m).
            // Brass, mirror, oxblood, felt green, bottle glass and the two glows stay smooth.
            _woodDark = MakeLit(lit, Walnut, 0.03f, 0.34f, TownSurface.Wood, 3.0f);
            _brassMat = MakeLit(lit, Brass, 0.78f, 0.74f);
            _feltGreen = MakeLit(lit, Emerald, 0.0f, 0.22f);
            _mirrorMat = MakeLit(lit, Slate, 0.92f, 0.96f);
            _oxblood = MakeLit(lit, Oxblood, 0.04f, 0.34f);

            // 2 steady glows only: warm #F0C878 bulbs + muted brass #C9A23A sign tubes.
            _bulbGlow = MakeGlow(emissive, Warm, new Color(1.75f, 1.55f, 1.30f, 1f));
            _neonAmber = MakeGlow(emissive, Brass, new Color(1.85f, 1.60f, 1.10f, 1f));

            // 5 muted glass tones (no rainbow candy glass).
            Color[] bottleColors =
            {
                Brass,     // Amber Whiskey
                Emerald,   // Deep-green Gin
                Oxblood,   // Oxblood Vermouth
                SlateBlue, // Slate Liqueur
                Walnut     // Dark Rum
            };
            _bottleMats = new Material[bottleColors.Length];
            for (int i = 0; i < bottleColors.Length; i++)
                _bottleMats[i] = MakeLit(lit, bottleColors[i], 0.10f, 0.92f);
        }

        private void BuildPubInterior()
        {
            Transform root = transform;

            // 1. Overhead exposed dark timber ceiling beams (y = 4.10)
            for (float bx = 9.0f; bx <= 27.0f; bx += 3.6f)
            {
                Plate(root, "Beam_" + bx.ToString("0"), new Vector3(bx, 4.12f, 16.4f), new Vector3(0.26f, 0.26f, 10.4f), _woodDark);
            }

            // 2. Five hanging brass pendant lamps over the bar counter (x 10.8..21.2, z 14.6) with tapered shades
            float[] lampX = { 11.0f, 13.5f, 16.0f, 18.5f, 21.0f };
            for (int i = 0; i < lampX.Length; i++)
            {
                float x = lampX[i];
                Cyl(root, "PendantCord_" + i, new Vector3(x, 3.60f, 14.6f), new Vector3(0.025f, 0.62f, 0.025f), _woodDark);
                Taper(root, "PendantShade_" + i, new Vector3(x, 2.98f, 14.6f), 0.40f, 0.18f, _brassMat, 0.35f);
                Sph(root, "PendantBulb_" + i, new Vector3(x, 2.86f, 14.6f), new Vector3(0.14f, 0.16f, 0.14f), _bulbGlow);
            }

            // Warm golden roadhouse pub bounce lights over the bar & seating
            AddWarmLight(root, "PubLight_BarL", new Vector3(13.2f, 2.75f, 15.1f), new Color(1f, 0.76f, 0.46f), 2.6f, 9.5f);
            AddWarmLight(root, "PubLight_BarR", new Vector3(19.0f, 2.75f, 15.1f), new Color(1f, 0.74f, 0.44f), 2.6f, 9.5f);
            AddWarmLight(root, "PubLight_Lounge", new Vector3(10.5f, 2.85f, 18.6f), new Color(1f, 0.80f, 0.52f), 2.2f, 8.5f);

            // 3. Illuminated 3-tier back-bar liquor display + brass mirror (against north wall z = 11.35)
            Plate(root, "BackBar_Cabinet", new Vector3(16.0f, 0.62f, 11.55f), new Vector3(10.8f, 1.04f, 0.56f), _woodDark);
            Plate(root, "BackBar_MirrorFrame", new Vector3(16.0f, 2.15f, 11.24f), new Vector3(5.6f, 1.75f, 0.08f), _brassMat);
            Plate(root, "BackBar_MirrorGlass", new Vector3(16.0f, 2.15f, 11.28f), new Vector3(5.32f, 1.50f, 0.03f), _mirrorMat);

            float[] shelfY = { 1.38f, 1.88f, 2.38f };
            for (int s = 0; s < shelfY.Length; s++)
            {
                float sy = shelfY[s];
                Plate(root, "BackBar_ShelfL_" + s, new Vector3(11.9f, sy, 11.42f), new Vector3(2.4f, 0.05f, 0.30f), _woodDark);
                Plate(root, "BackBar_ShelfR_" + s, new Vector3(20.1f, sy, 11.42f), new Vector3(2.4f, 0.05f, 0.30f), _woodDark);
                Plate(root, "BackBar_GlowL_" + s, new Vector3(11.9f, sy - 0.035f, 11.36f), new Vector3(2.25f, 0.02f, 0.04f), _neonAmber);
                Plate(root, "BackBar_GlowR_" + s, new Vector3(20.1f, sy - 0.035f, 11.36f), new Vector3(2.25f, 0.02f, 0.04f), _neonAmber);

                // 4 bottles per side per tier (24 bottles total, was 36)
                for (int b = 0; b < 4; b++)
                {
                    Material bm = _bottleMats[(s * 4 + b) % _bottleMats.Length];
                    float xl = 11.15f + b * 0.50f;
                    float xr = 19.35f + b * 0.50f;
                    PlaceBottle(root, "BottleL_" + s + "_" + b, new Vector3(xl, sy + 0.03f, 11.44f), bm);
                    PlaceBottle(root, "BottleR_" + s + "_" + b, new Vector3(xr, sy + 0.03f, 11.44f), _bottleMats[(s * 4 + b + 2) % _bottleMats.Length]);
                }
            }

            // 4. Steady muted-amber / warm pub wall plaques (west, north, east walls)
            BuildNeonPlaque(root, "NeonSign_West", new Vector3(6.18f, 2.55f, 16.2f), Quaternion.Euler(0f, 90f, 0f), 1.65f, 0.62f, _neonAmber, _bulbGlow);
            BuildNeonPlaque(root, "NeonSign_North", new Vector3(24.5f, 2.60f, 11.24f), Quaternion.identity, 1.80f, 0.64f, _neonAmber, _bulbGlow);
            BuildNeonPlaque(root, "NeonSign_East", new Vector3(29.75f, 2.55f, 16.8f), Quaternion.Euler(0f, -90f, 0f), 1.55f, 0.58f, _neonAmber, _bulbGlow);

            // 5. Overhead billiard lamp centered above the existing Spur_PoolTable (8.75, 0.80, 17.30)
            BuildBilliardLamp(root, new Vector3(8.75f, 0.10f, 17.30f));

            // 6. Warm tabletop candle lanterns grounded directly onto the 3 real oak pub tables
            //    (Spur_Table_1 @ 11.0,19.4 · Spur_Table_2 @ 15.5,19.6 · Spur_Table_3 @ 20.0,19.4; top y = 0.855)
            Vector3[] tableTops =
            {
                new Vector3(11.0f, 0.855f, 19.4f),
                new Vector3(15.5f, 0.855f, 19.6f),
                new Vector3(20.0f, 0.855f, 19.4f)
            };
            for (int i = 0; i < tableTops.Length; i++)
            {
                Vector3 tp = tableTops[i];
                Cyl(root, "CandleBase_" + i, tp + new Vector3(0f, 0.025f, 0f), new Vector3(0.11f, 0.025f, 0.11f), _brassMat);
                Sph(root, "CandleFlame_" + i, tp + new Vector3(0f, 0.095f, 0f), new Vector3(0.07f, 0.09f, 0.07f), _bulbGlow);
            }

            // 7. Dartboard (walnut back, oxblood ring, felt-green bull) on east wall
            Cyl(root, "Dartboard_Back", new Vector3(29.78f, 1.75f, 13.6f), new Vector3(0.54f, 0.04f, 0.54f), _woodDark, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "Dartboard_Ring", new Vector3(29.75f, 1.75f, 13.6f), new Vector3(0.42f, 0.04f, 0.42f), _oxblood, Quaternion.Euler(0f, 0f, 90f));
            CylBig(root, "Dartboard_Bull", new Vector3(29.72f, 1.75f, 13.6f), new Vector3(0.10f, 0.045f, 0.10f), _feltGreen, Quaternion.Euler(0f, 0f, 90f));
        }

        private void BuildBilliardLamp(Transform parent, Vector3 basePos)
        {
            GameObject lamp = new GameObject("Pub_BilliardLamp");
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = basePos;
            Transform t = lamp.transform;

            // Hanging brass billiard lamp centered over the existing Spur_PoolTable (aligned along X)
            Cyl(t, "CordL", new Vector3(-0.55f, 3.25f, 0f), new Vector3(0.025f, 0.80f, 0.025f), _woodDark);
            Cyl(t, "CordR", new Vector3(0.55f, 3.25f, 0f), new Vector3(0.025f, 0.80f, 0.025f), _woodDark);
            Plate(t, "LampBar", new Vector3(0f, 2.45f, 0f), new Vector3(1.65f, 0.06f, 0.12f), _brassMat);
            Taper(t, "ShadeA", new Vector3(-0.55f, 2.32f, 0f), 0.44f, 0.16f, _feltGreen, 0.72f);
            Taper(t, "ShadeB", new Vector3(0.55f, 2.32f, 0f), 0.44f, 0.16f, _feltGreen, 0.72f);
            Sph(t, "BulbA", new Vector3(-0.55f, 2.22f, 0f), new Vector3(0.12f, 0.12f, 0.12f), _bulbGlow);
            Sph(t, "BulbB", new Vector3(0.55f, 2.22f, 0f), new Vector3(0.12f, 0.12f, 0.12f), _bulbGlow);
        }

        private void BuildNeonPlaque(Transform parent, string name, Vector3 pos, Quaternion rot, float w, float h, Material borderMat, Material innerMat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            Transform t = go.transform;
            Plate(t, "Back", Vector3.zero, new Vector3(w, h, 0.04f), _woodDark);
            Plate(t, "TubeTop", new Vector3(0f, h * 0.40f, 0.03f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Plate(t, "TubeBot", new Vector3(0f, -h * 0.40f, 0.03f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Plate(t, "TubeMid", new Vector3(0f, 0f, 0.035f), new Vector3(w * 0.72f, 0.10f, 0.03f), innerMat);
        }

        private void PlaceBottle(Transform parent, string name, Vector3 pos, Material mat)
        {
            Cyl(parent, name + "_B", pos + new Vector3(0f, 0.11f, 0f), new Vector3(0.085f, 0.11f, 0.085f), mat);
            Taper(parent, name + "_N", pos + new Vector3(0f, 0.26f, 0f), 0.062f, 0.12f, mat, 0.45f);
        }

        private static void AddWarmLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private Material MakeLit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _ownedMaterials.Add(m);
            return m;
        }

        /// <summary>Lit material + shared TownTextureLibrary surface: applies the tiling albedo (_BaseMap /
        /// _MainTex) and its normal map (_BumpMap + _NORMALMAP) while _BaseColor stays the palette tint. The material
        /// is created and registered in _ownedMaterials once by the plain MakeLit overload.</summary>
        private Material MakeLit(Shader shader, Color color, float metallic, float smoothness, TownSurface surface, float tiling)
        {
            Material m = MakeLit(shader, color, metallic, smoothness);
            TownTextureLibrary.Apply(m, surface, tiling);
            return m;
        }

        private Material MakeGlow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emCol); }
            _ownedMaterials.Add(m);
            return m;
        }

        // ------------------------------------------------------------------ mesh objects (TownMeshKit, cached high-poly meshes)

        /// <summary>Chamfered box (8 % bevel) — chunky props.</summary>
        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            return Part(parent, name, TownMeshKit.BeveledBox(0.08f), pos, scale, mat, null);
        }

        /// <summary>Flat crisp plate (2 % bevel) — beams, shelves, mirror, plaques, cords' mounts, racks.</summary>
        private static GameObject Plate(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            return Part(parent, name, TownMeshKit.BeveledBox(0.02f), pos, scale, mat, rot);
        }

        /// <summary>Smooth cylinder (16 sides), old Unity-cylinder convention: scale = (diameter, HALF height, diameter).</summary>
        private static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            return Part(parent, name, TownMeshKit.SmoothCylinder(16), pos, new Vector3(scale.x, scale.y * 2f, scale.z), mat, rot);
        }

        /// <summary>Smooth cylinder (20 sides) for big discs (dartboard bull). scale = (diameter, HALF height, diameter).</summary>
        private static GameObject CylBig(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            return Part(parent, name, TownMeshKit.SmoothCylinder(20), pos, new Vector3(scale.x, scale.y * 2f, scale.z), mat, rot);
        }

        /// <summary>Smooth sphere (16 x 10), unit diameter: scale = (diameter X, diameter Y, diameter Z).</summary>
        private static GameObject Sph(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            return Part(parent, name, TownMeshKit.SmoothSphere(16, 10), pos, scale, mat, null);
        }

        /// <summary>Tapered smooth cylinder (16 sides): full height; bottom diameter = dia, top diameter = dia * topScale.</summary>
        private static GameObject Taper(Transform parent, string name, Vector3 pos, float dia, float height, Material mat, float topScale)
        {
            return Part(parent, name, TownMeshKit.TaperedCylinder(16, topScale), pos, new Vector3(dia, height, dia), mat, null);
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot)
        {
            if (mesh == null) return null;
            GameObject go = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (go == null) return null;
            Transform t = go.transform;
            t.localPosition = pos;
            if (rot.HasValue) t.localRotation = rot.Value;
            t.localScale = scale;
            return go;
        }
    }
}
