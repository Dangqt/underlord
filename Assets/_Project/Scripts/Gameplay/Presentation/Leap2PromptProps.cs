using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Chunky, clean visual props under the invisible Leap-2 interactable volumes of the reworked Ashford town
    /// (CivicDesk_sheriff / judge / mayor / union_boss, ConvoyBoard, MarketBoard, Wiretap, LabUpgrade).
    ///
    /// Why: those stations are BoxCollider-only interactables that carry a WorldTitleTag. WorldLabelWidget anchors
    /// the floating title + "[E] ..." interact pill at the collider top, so with nothing visible under the box the
    /// button floats in mid-air ("floating interact buttons like the civic hall"). The 4 civic desks, the two notice
    /// boards and the wiretap had also stayed at old-block coordinates after the town rework (BaseTownRework now
    /// relocates them with the row_a cluster: civic desks on the Main St south sidewalk in front of the Spur,
    /// boards + wiretap in front of the Hardware east front, lab bench outside the grow room).
    ///
    /// This component self-bootstraps in City_Ashford only (same pattern as BaseTownRework), runs once from Start()
    /// after BaseTownRework.Apply has moved the stations, and parents one visual-only prop to each station:
    ///   CivicDesk_*   municipal notice stand: dark-teal plinth, walnut cabinet, cream slab top, cream notice card
    ///                 with a teal header band and a teal plinth stripe (front = local -Z, the label-facing side)
    ///   ConvoyBoard   standing notice board: two dark-teal posts, walnut frame, cream face with pinned-line rows,
    ///   MarketBoard   teal (convoy) / muted-amber (market) header strip and a dark cap
    ///   Wiretap       junction cabinet: gunmetal post, weathered-teal cabinet with seam, cream data plate,
    ///                 steady amber indicator and a conduit stub
    ///   LabUpgrade    lab bench: two dark-teal side legs, cream slab top, steel machine box with a panel, two
    ///                 reagent bottles (teal + muted amber)
    /// Every prop top sits 0.12-0.24 m BELOW the collider top, so the world-space title + prompt pill reads as a
    /// sign floating just above the stand. Muted palette, TownMeshKit beveled boxes / smooth cylinders, visual only:
    /// no colliders, no lights, no Update, no Random, deterministic; existing children named "Prop_*" are never
    /// rebuilt (idempotent, safe across scene reloads). Materials are owned and destroyed in OnDestroy.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public sealed class Leap2PromptProps : MonoBehaviour
    {
        public const string RootName = "Leap2PromptProps";
        public const string SceneToken = "Ashford";
        public const string InteractablesPath = "RuntimeRoot/Interactables/";
        public const string PropPrefix = "Prop_";
        /// <summary>Sidewalk / ground top the props stand on (GrandTownBuilder.SidewalkTopY).</summary>
        public const float GroundY = 0.10f;
        private const float BevelM = 0.04f;

        private static readonly string[] CivicDesks = { "CivicDesk_sheriff", "CivicDesk_judge", "CivicDesk_mayor", "CivicDesk_union_boss" };
        private static readonly string[] NoticeBoards = { "ConvoyBoard", "MarketBoard" };

        /// <summary>Props built by the last Build() (probe / diagnostics read-out).</summary>
        public int BuiltProps { get; private set; }

        private Material _tealDark, _teal, _wood, _cream, _slate, _steel, _yellow;
        private readonly System.Collections.Generic.List<Material> _owned = new System.Collections.Generic.List<Material>(8);
        private bool _built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInScene(scene);
        }

        private static void EnsureInScene(Scene scene)
        {
            string name = scene.name ?? "";
            if (name.IndexOf(SceneToken, StringComparison.OrdinalIgnoreCase) < 0) return;
            if (FindAnyObjectByType<Leap2PromptProps>() != null) return;
            new GameObject(RootName).AddComponent<Leap2PromptProps>();
        }

        private void Start()
        {
            if (_built) return;
            _built = true;
            try { Build(); }
            catch (Exception e) { Debug.LogWarning("[Leap2PromptProps] build failed: " + e.Message); }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] != null) Destroy(_owned[i]);
            }
            _owned.Clear();
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) return;
            // Linear colour values (same convention as GrandTownBuilder.Lit: _BaseColor set raw).
            _tealDark = Lit(lit, new Color(0.09f, 0.20f, 0.19f), 0.30f, 0.42f);   // oxidized teal-dark (plinth / posts)
            _teal = Lit(lit, new Color(0.14f, 0.36f, 0.35f), 0.12f, 0.34f);       // oxidized teal (bands / headers)
            _wood = Lit(lit, new Color(0.20f, 0.14f, 0.09f), 0.02f, 0.22f);       // warm walnut
            _cream = Lit(lit, new Color(0.74f, 0.68f, 0.56f), 0.02f, 0.28f);      // cream stone / paper
            _slate = Lit(lit, new Color(0.11f, 0.12f, 0.13f), 0.40f, 0.40f);      // gunmetal
            _steel = Lit(lit, new Color(0.48f, 0.50f, 0.51f), 0.50f, 0.45f);      // brushed steel
            _yellow = Lit(lit, new Color(0.66f, 0.49f, 0.17f), 0.05f, 0.25f);     // muted amber

            BuiltProps = 0;
            for (int i = 0; i < CivicDesks.Length; i++) if (BuildCivicDesk(CivicDesks[i])) BuiltProps++;
            for (int i = 0; i < NoticeBoards.Length; i++) if (BuildNoticeBoard(NoticeBoards[i], i == 1)) BuiltProps++;
            if (BuildWiretap("Wiretap")) BuiltProps++;
            if (BuildLabBench("LabUpgrade")) BuiltProps++;
            Debug.Log("[Leap2PromptProps] built: " + BuiltProps + " station props (4 civic desks, 2 notice boards, wiretap, lab bench)");
        }

        private Material Lit(Shader shader, Color color, float metallic, float smoothness)
        {
            Material m = new Material(shader);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            _owned.Add(m);
            return m;
        }

        /// <summary>Finds the station transform and creates its "Prop_*" child (null when missing / already built).</summary>
        private static Transform BeginProp(string stationName)
        {
            GameObject go = null;
            try { go = GameObject.Find(InteractablesPath + stationName); } catch (Exception) { go = null; }
            if (go == null) return null;
            Transform station = go.transform;
            for (int i = 0; i < station.childCount; i++)
            {
                Transform ch = station.GetChild(i);
                if (ch != null && ch.name.StartsWith(PropPrefix, StringComparison.Ordinal)) return null; // idempotent
            }
            GameObject prop = new GameObject(PropPrefix + stationName);
            prop.transform.SetParent(station, false);
            prop.transform.localPosition = Vector3.zero;
            prop.transform.localRotation = Quaternion.identity;
            return prop.transform;
        }

        private static float BaseLocalY(Transform station)
        {
            return GroundY - station.position.y; // sidewalk top in the station's local space (stations are unrotated in Y pitch/roll)
        }

        private static float BevelFrac(Vector3 size)
        {
            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Max(Mathf.Abs(size.y), Mathf.Max(Mathf.Abs(size.z), 0.05f)));
            float b = Mathf.Clamp(2f * BevelM / maxDim, 0.01f, 0.32f);
            return Mathf.Clamp(Mathf.Round(b * 200f) / 200f, 0.01f, 0.32f);
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 scale)
        {
            if (parent == null || mesh == null) return null;
            GameObject go = TownMeshKit.MeshObject(name, mesh, mat, parent);
            if (go == null) return null;
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
        {
            return Part(parent, name, TownMeshKit.BeveledBox(BevelFrac(size)), mat, center, size);
        }

        private static GameObject Cyl(Transform parent, string name, Vector3 center, Vector3 scale, Material mat)
        {
            return Part(parent, name, TownMeshKit.SmoothCylinder(16), mat, center, scale);
        }

        // ---- station props (local space of the station: front face = local -Z) ----

        private bool BuildCivicDesk(string stationName)
        {
            Transform prop = BeginProp(stationName);
            if (prop == null) return false;
            float y0 = BaseLocalY(prop.parent);
            // dark-teal plinth
            Box(prop, "Base", new Vector3(0f, y0 + 0.06f, 0f), new Vector3(0.86f, 0.12f, 0.56f), _tealDark);
            Box(prop, "BaseBand", new Vector3(0f, y0 + 0.12f, -0.283f), new Vector3(0.74f, 0.045f, 0.02f), _teal);
            // walnut cabinet
            Box(prop, "Cabinet", new Vector3(0f, y0 + 0.48f, 0f), new Vector3(0.74f, 0.72f, 0.44f), _wood);
            // cream stone slab top
            Box(prop, "Top", new Vector3(0f, y0 + 0.875f, 0f), new Vector3(0.88f, 0.07f, 0.56f), _cream);
            // front notice card + teal header band (local -Z faces the street)
            Box(prop, "NoticeCard", new Vector3(0f, y0 + 0.50f, -0.235f), new Vector3(0.52f, 0.30f, 0.03f), _cream);
            Box(prop, "NoticeHeader", new Vector3(0f, y0 + 0.70f, -0.238f), new Vector3(0.52f, 0.07f, 0.035f), _teal);
            Box(prop, "NoticeLine", new Vector3(-0.06f, y0 + 0.56f, -0.253f), new Vector3(0.34f, 0.025f, 0.012f), _slate);
            Box(prop, "NoticeLine2", new Vector3(-0.10f, y0 + 0.47f, -0.253f), new Vector3(0.26f, 0.025f, 0.012f), _slate);
            return true;
        }

        private bool BuildNoticeBoard(string stationName, bool market)
        {
            Transform prop = BeginProp(stationName);
            if (prop == null) return false;
            float y0 = BaseLocalY(prop.parent);
            Material header = market ? _yellow : _teal;
            // two dark-teal posts
            Box(prop, "PostL", new Vector3(-0.40f, y0 + 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.08f), _tealDark);
            Box(prop, "PostR", new Vector3(0.40f, y0 + 0.24f, 0f), new Vector3(0.08f, 0.48f, 0.08f), _tealDark);
            // walnut frame + cream face
            Box(prop, "Frame", new Vector3(0f, y0 + 0.74f, 0f), new Vector3(1.04f, 0.58f, 0.09f), _wood);
            Box(prop, "Face", new Vector3(0f, y0 + 0.74f, -0.052f), new Vector3(0.92f, 0.46f, 0.03f), _cream);
            Box(prop, "Header", new Vector3(0f, y0 + 0.93f, -0.056f), new Vector3(0.92f, 0.06f, 0.035f), header);
            Box(prop, "Row1", new Vector3(-0.06f, y0 + 0.82f, -0.070f), new Vector3(0.70f, 0.035f, 0.012f), _slate);
            Box(prop, "Row2", new Vector3(-0.02f, y0 + 0.73f, -0.070f), new Vector3(0.78f, 0.035f, 0.012f), _slate);
            Box(prop, "Row3", new Vector3(-0.08f, y0 + 0.64f, -0.070f), new Vector3(0.64f, 0.035f, 0.012f), _slate);
            // dark cap (top at y0+1.09 = world ~1.19, below the collider top 1.35 -> label floats above it)
            Box(prop, "Cap", new Vector3(0f, y0 + 1.06f, 0f), new Vector3(1.12f, 0.06f, 0.14f), _tealDark);
            return true;
        }

        private bool BuildWiretap(string stationName)
        {
            Transform prop = BeginProp(stationName);
            if (prop == null) return false;
            float y0 = BaseLocalY(prop.parent);
            // gunmetal post + grime band at its foot
            Box(prop, "Post", new Vector3(0f, y0 + 0.26f, 0f), new Vector3(0.10f, 0.52f, 0.10f), _slate);
            Box(prop, "PostGrime", new Vector3(0f, y0 + 0.05f, 0f), new Vector3(0.13f, 0.10f, 0.13f), _tealDark);
            // weathered-teal junction cabinet (top at y0+0.97 = world ~1.07)
            Box(prop, "Cabinet", new Vector3(0f, y0 + 0.74f, 0f), new Vector3(0.44f, 0.46f, 0.26f), _teal);
            Box(prop, "Seam", new Vector3(0f, y0 + 0.74f, -0.135f), new Vector3(0.02f, 0.40f, 0.02f), _tealDark);
            Box(prop, "Plate", new Vector3(0f, y0 + 0.86f, -0.136f), new Vector3(0.22f, 0.10f, 0.02f), _cream);
            Box(prop, "Indicator", new Vector3(0.13f, y0 + 0.62f, -0.136f), new Vector3(0.05f, 0.05f, 0.02f), _yellow);
            // conduit stub on top (top at y0+1.05 = world ~1.15, below the collider top 1.35)
            Cyl(prop, "Conduit", new Vector3(0f, y0 + 0.99f, 0f), new Vector3(0.07f, 0.10f, 0.07f), _slate);
            return true;
        }

        private bool BuildLabBench(string stationName)
        {
            Transform prop = BeginProp(stationName);
            if (prop == null) return false;
            float y0 = BaseLocalY(prop.parent);
            // two dark-teal side legs + cream slab top
            Box(prop, "LegL", new Vector3(-0.37f, y0 + 0.31f, 0f), new Vector3(0.10f, 0.62f, 0.42f), _tealDark);
            Box(prop, "LegR", new Vector3(0.37f, y0 + 0.31f, 0f), new Vector3(0.10f, 0.62f, 0.42f), _tealDark);
            Box(prop, "BenchTop", new Vector3(0f, y0 + 0.66f, 0f), new Vector3(0.92f, 0.08f, 0.50f), _cream);
            // steel machine box + dark panel (top at y0+1.02 = world ~1.12)
            Box(prop, "Machine", new Vector3(-0.21f, y0 + 0.86f, 0.02f), new Vector3(0.36f, 0.32f, 0.30f), _steel);
            Box(prop, "MachinePanel", new Vector3(-0.21f, y0 + 0.90f, -0.132f), new Vector3(0.22f, 0.10f, 0.02f), _tealDark);
            Box(prop, "MachineLed", new Vector3(-0.30f, y0 + 0.78f, -0.132f), new Vector3(0.04f, 0.04f, 0.02f), _yellow);
            // two reagent bottles
            Cyl(prop, "BottleA", new Vector3(0.16f, y0 + 0.81f, -0.08f), new Vector3(0.08f, 0.22f, 0.08f), _teal);
            Cyl(prop, "BottleB", new Vector3(0.30f, y0 + 0.785f, 0.08f), new Vector3(0.065f, 0.17f, 0.065f), _yellow);
            return true;
        }
    }
}
