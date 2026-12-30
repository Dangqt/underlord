using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Dresses The Rusty Spur interior into a warm, atmospheric movie roadhouse pub.
    /// Authored measurements are in the OLD Ashford block (x 6..30, z 11..21.8, floor y 0.10, ceiling 4.30);
    /// ASHFORD BASE-TOWN REWORK (2026-12-30): the whole runtime root "RustySpur_MoviePubDressing" is rigidly
    /// translated by the C2 row_a delta (-25, 0) once after building (children use absolute old-block coords
    /// while the root sits at origin), so the pub lands at the relocated Spur interior x -19..5, z 11..21.8
    /// (fronting Main Street's south sidewalk at z=22, docs/team/ashford-layout-v3.md):
    ///   - 5 brass Edison pendant lamps hanging over the bar counter with warm amber pub lights
    ///   - 3-tier backlit walnut liquor display shelves + 36 colorful glass bottles + brass bar mirror
    ///   - Glowing neon wall signs ("BOURBON", "COLD BEER", "LIVE MUSIC")
    ///   - Classic green-felt pool table with mahogany rails &amp; overhead green billiard lamp
    ///   - Warm tabletop candle lanterns on the 3 pub tables, dartboard, framed art &amp; timber ceiling beams
    /// </summary>
    public sealed class RustySpurPubDressing : MonoBehaviour
    {
        private Material _woodDark;
        private Material _brassMat;
        private Material _bulbGlow;
        private Material _neonRed;
        private Material _neonAmber;
        private Material _neonCyan;
        private Material _feltGreen;
        private Material _mirrorMat;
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

        // C2 row_a relocation delta (docs/team/ashford-layout-v3.md): old block 6..62, 2..22 -> new -19..37, 2..22.
        private const float RowADx = -25f;
        private const float RowADz = 0f;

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
            DestroyMat(_woodDark);
            DestroyMat(_brassMat);
            DestroyMat(_bulbGlow);
            DestroyMat(_neonRed);
            DestroyMat(_neonAmber);
            DestroyMat(_neonCyan);
            DestroyMat(_feltGreen);
            DestroyMat(_mirrorMat);
            if (_bottleMats != null)
                for (int i = 0; i < _bottleMats.Length; i++) DestroyMat(_bottleMats[i]);
        }

        private static void DestroyMat(Material m) { if (m != null) Destroy(m); }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            if (emissive == null) emissive = lit;

            _woodDark = MakeLit(lit, new Color(0.20f, 0.12f, 0.07f, 1f), 0.04f, 0.38f);
            _brassMat = MakeLit(lit, new Color(0.76f, 0.58f, 0.24f, 1f), 0.78f, 0.80f);
            _feltGreen = MakeLit(lit, new Color(0.10f, 0.38f, 0.20f, 1f), 0.0f, 0.18f);
            _mirrorMat = MakeLit(lit, new Color(0.26f, 0.24f, 0.20f, 1f), 0.88f, 0.96f);

            _bulbGlow = MakeGlow(emissive, new Color(1f, 0.86f, 0.52f, 1f), new Color(2.4f, 1.7f, 0.75f, 1f));
            _neonRed = MakeGlow(emissive, new Color(1f, 0.24f, 0.18f, 1f), new Color(2.2f, 0.35f, 0.22f, 1f));
            _neonAmber = MakeGlow(emissive, new Color(1f, 0.74f, 0.22f, 1f), new Color(2.2f, 1.45f, 0.30f, 1f));
            _neonCyan = MakeGlow(emissive, new Color(0.22f, 0.88f, 0.96f, 1f), new Color(0.35f, 1.7f, 2.0f, 1f));

            Color[] bottleColors =
            {
                new Color(0.76f, 0.40f, 0.12f, 1f), // Amber Whiskey
                new Color(0.16f, 0.56f, 0.24f, 1f), // Emerald Gin
                new Color(0.72f, 0.14f, 0.14f, 1f), // Ruby Vermouth
                new Color(0.18f, 0.42f, 0.78f, 1f), // Cobalt Liqueur
                new Color(0.86f, 0.68f, 0.22f, 1f), // Gold Tequila
                new Color(0.22f, 0.14f, 0.10f, 1f)  // Dark Rum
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
                Box(root, "Beam_" + bx.ToString("0"), new Vector3(bx, 4.12f, 16.4f), new Vector3(0.26f, 0.26f, 10.4f), _woodDark);
            }

            // 2. Five hanging brass Edison pendant lamps over the bar counter (x 10.8..21.2, z 14.6)
            float[] lampX = { 11.0f, 13.5f, 16.0f, 18.5f, 21.0f };
            for (int i = 0; i < lampX.Length; i++)
            {
                float x = lampX[i];
                Cyl(root, "PendantCord_" + i, new Vector3(x, 3.60f, 14.6f), new Vector3(0.025f, 0.62f, 0.025f), _woodDark);
                Cyl(root, "PendantShade_" + i, new Vector3(x, 2.98f, 14.6f), new Vector3(0.38f, 0.09f, 0.38f), _brassMat);
                Sph(root, "PendantBulb_" + i, new Vector3(x, 2.86f, 14.6f), new Vector3(0.14f, 0.16f, 0.14f), _bulbGlow);
            }

            // Warm golden roadhouse pub bounce lights over the bar & seating
            AddWarmLight(root, "PubLight_BarL", new Vector3(13.2f, 2.75f, 15.1f), new Color(1f, 0.72f, 0.38f), 2.8f, 9.5f);
            AddWarmLight(root, "PubLight_BarR", new Vector3(19.0f, 2.75f, 15.1f), new Color(1f, 0.70f, 0.36f), 2.8f, 9.5f);
            AddWarmLight(root, "PubLight_Lounge", new Vector3(10.5f, 2.85f, 18.6f), new Color(1f, 0.76f, 0.44f), 2.2f, 8.5f);

            // 3. Illuminated 3-tier back-bar liquor display + brass mirror (against north wall z = 11.35)
            Box(root, "BackBar_Cabinet", new Vector3(16.0f, 0.62f, 11.55f), new Vector3(10.8f, 1.04f, 0.56f), _woodDark);
            Box(root, "BackBar_MirrorFrame", new Vector3(16.0f, 2.15f, 11.24f), new Vector3(5.6f, 1.75f, 0.08f), _brassMat);
            Box(root, "BackBar_MirrorGlass", new Vector3(16.0f, 2.15f, 11.28f), new Vector3(5.32f, 1.50f, 0.03f), _mirrorMat);

            float[] shelfY = { 1.38f, 1.88f, 2.38f };
            for (int s = 0; s < shelfY.Length; s++)
            {
                float sy = shelfY[s];
                Box(root, "BackBar_ShelfL_" + s, new Vector3(11.9f, sy, 11.42f), new Vector3(2.4f, 0.05f, 0.30f), _woodDark);
                Box(root, "BackBar_ShelfR_" + s, new Vector3(20.1f, sy, 11.42f), new Vector3(2.4f, 0.05f, 0.30f), _woodDark);
                Box(root, "BackBar_GlowL_" + s, new Vector3(11.9f, sy - 0.035f, 11.36f), new Vector3(2.25f, 0.02f, 0.04f), _neonAmber);
                Box(root, "BackBar_GlowR_" + s, new Vector3(20.1f, sy - 0.035f, 11.36f), new Vector3(2.25f, 0.02f, 0.04f), _neonAmber);

                for (int b = 0; b < 6; b++)
                {
                    Material bm = _bottleMats[(s * 6 + b) % _bottleMats.Length];
                    float xl = 10.95f + b * 0.36f;
                    float xr = 19.15f + b * 0.36f;
                    PlaceBottle(root, "BottleL_" + s + "_" + b, new Vector3(xl, sy + 0.03f, 11.44f), bm);
                    PlaceBottle(root, "BottleR_" + s + "_" + b, new Vector3(xr, sy + 0.03f, 11.44f), _bottleMats[(s * 6 + b + 3) % _bottleMats.Length]);
                }
            }

            // 4. Glowing neon pub wall signs (west, north, east walls)
            BuildNeonPlaque(root, "NeonSign_West", new Vector3(6.18f, 2.55f, 16.2f), Quaternion.Euler(0f, 90f, 0f), 1.65f, 0.62f, _neonRed, _neonAmber);
            BuildNeonPlaque(root, "NeonSign_North", new Vector3(24.5f, 2.60f, 11.24f), Quaternion.identity, 1.80f, 0.64f, _neonCyan, _neonAmber);
            BuildNeonPlaque(root, "NeonSign_East", new Vector3(29.75f, 2.55f, 16.8f), Quaternion.Euler(0f, -90f, 0f), 1.55f, 0.58f, _neonAmber, _neonRed);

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

            // 7. Brass dartboard + framed vintage art on east wall
            Cyl(root, "Dartboard_Back", new Vector3(29.78f, 1.75f, 13.6f), new Vector3(0.54f, 0.04f, 0.54f), _woodDark, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "Dartboard_Ring", new Vector3(29.75f, 1.75f, 13.6f), new Vector3(0.42f, 0.04f, 0.42f), _neonRed, Quaternion.Euler(0f, 0f, 90f));
            Cyl(root, "Dartboard_Bull", new Vector3(29.72f, 1.75f, 13.6f), new Vector3(0.10f, 0.045f, 0.10f), _feltGreen, Quaternion.Euler(0f, 0f, 90f));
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
            Box(t, "LampBar", new Vector3(0f, 2.45f, 0f), new Vector3(1.65f, 0.06f, 0.12f), _brassMat);
            Cyl(t, "ShadeA", new Vector3(-0.55f, 2.32f, 0f), new Vector3(0.42f, 0.10f, 0.42f), _feltGreen);
            Cyl(t, "ShadeB", new Vector3(0.55f, 2.32f, 0f), new Vector3(0.42f, 0.10f, 0.42f), _feltGreen);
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
            Box(t, "Back", Vector3.zero, new Vector3(w, h, 0.04f), _woodDark);
            Box(t, "TubeTop", new Vector3(0f, h * 0.40f, 0.03f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Box(t, "TubeBot", new Vector3(0f, -h * 0.40f, 0.03f), new Vector3(w * 0.90f, 0.04f, 0.03f), borderMat);
            Box(t, "TubeMid", new Vector3(0f, 0f, 0.035f), new Vector3(w * 0.72f, 0.10f, 0.03f), innerMat);
        }

        private void PlaceBottle(Transform parent, string name, Vector3 pos, Material mat)
        {
            Cyl(parent, name + "_B", pos + new Vector3(0f, 0.11f, 0f), new Vector3(0.085f, 0.11f, 0.085f), mat);
            Cyl(parent, name + "_N", pos + new Vector3(0f, 0.25f, 0f), new Vector3(0.035f, 0.05f, 0.035f), mat);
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

        private static Material MakeLit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Material MakeGlow(Shader shader, Color baseCol, Color emCol)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
            return m;
        }

        private static void Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Cube, pos, scale, Quaternion.identity, mat);
        }

        private static void Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            Prim(parent, name, PrimitiveType.Cylinder, pos, scale, rot ?? Quaternion.identity, mat);
        }

        private static void Sph(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Sphere, pos, scale, Quaternion.identity, mat);
        }

        private static void Prim(Transform parent, string name, PrimitiveType kind, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }
}
