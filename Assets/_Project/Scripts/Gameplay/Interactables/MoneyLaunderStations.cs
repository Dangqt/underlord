using System;
using System.Reflection;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Auto-bootstraps 4 distinct, grounded physical Money Laundering Stations across City_Ashford.
    /// ASHFORD BASE-TOWN REWORK v3 (2026-12-30, docs/team/ashford-layout-v3.md): the 4 stations sit on Main St /
    /// Main St West public sidewalks, clear of the crossing streets, the rework sites and the authored shop doors
    /// (Spur door x 1.6..2.7, Hardware door x 19.75..22.25 on the Main St south sidewalk):
    ///   1. Car Wash Receipt Washer       (-45.0, 0.10, 22.9) — site ashford_carwash, 12% fee (0% owned), max $600, 0 heat
    ///      Main St West south sidewalk (z 22..24), between Founders Ave (x -35..-21) and Downtown Ave (x -109..-91).
    ///   2. Diner Back-Office Ledger      (-60.0, 0.10, 37.1) — site ashford_diner,   15% fee (4% owned), max $500, 0 heat
    ///      Main St West north sidewalk (z 36..38), south-east of the lot_pack scheme lot (-91..-69, 38..56).
    ///   3. The Rusty Spur Bar Ledger     (60.0, 0.10, 37.1) — site ashford_spur,    10% fee (0% owned), max $750, 0 heat
    ///      Main St north sidewalk (z 36..38) in the C3 block, east of Center St (x 37..51).
    ///   4. Main Street Cash-Drop Crypto ATM (95.0, 0.10, 37.1) — public terminal, 20% fee, max $1000, +2 heat
    ///      Main St north sidewalk (z 36..38) in the C3 block, west of East Avenue (x 109..123) and east of lot_vapes (70..92).
    /// Every station footprint (max 1.30 x 0.70 m) stays inside its 2 m sidewalk band, clear of the Main St asphalt
    /// (z 24..36) and of every rework building footprint. Layer 8 (Interactable) + solid BoxCollider, zero floating geometry.
    /// </summary>
    public sealed class MoneyLaunderStations : MonoBehaviour
    {
        private const int InteractableLayer = 8;

        private Material _obsidianMat;
        private Material _steelMat;
        private Material _walnutMat;
        private Material _mahoganyMat;
        private Material _brassMat;
        private Material _leatherMat;
        private Material _paperMat;
        private Material _emeraldGlowMat;
        private Material _goldGlowMat;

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
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!string.Equals(sceneName, "City_Ashford", StringComparison.OrdinalIgnoreCase)) return;
            if (FindAnyObjectByType<MoneyLaunderStations>() != null) return;

            GameObject root = new GameObject("Ashford_MoneyLaunderStations");
            root.AddComponent<MoneyLaunderStations>();
        }

        private void Start()
        {
            BuildMaterials();
            SpawnAllStations();
        }

        private void OnDestroy()
        {
            DestroyMat(_obsidianMat);
            DestroyMat(_steelMat);
            DestroyMat(_walnutMat);
            DestroyMat(_mahoganyMat);
            DestroyMat(_brassMat);
            DestroyMat(_leatherMat);
            DestroyMat(_paperMat);
            DestroyMat(_emeraldGlowMat);
            DestroyMat(_goldGlowMat);
        }

        private static void DestroyMat(Material mat)
        {
            if (mat != null) Destroy(mat);
        }

        private void BuildMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            if (emissive == null) emissive = lit;

            _obsidianMat = MakeLit(lit, new Color(0.11f, 0.13f, 0.14f, 1f), 0.25f, 0.55f);
            _steelMat = MakeLit(lit, new Color(0.62f, 0.66f, 0.68f, 1f), 0.78f, 0.76f);
            _walnutMat = MakeLit(lit, new Color(0.28f, 0.17f, 0.10f, 1f), 0.05f, 0.42f);
            _mahoganyMat = MakeLit(lit, new Color(0.21f, 0.09f, 0.06f, 1f), 0.08f, 0.52f);
            _brassMat = MakeLit(lit, new Color(0.82f, 0.64f, 0.24f, 1f), 0.82f, 0.78f);
            _leatherMat = MakeLit(lit, new Color(0.08f, 0.24f, 0.16f, 1f), 0.04f, 0.35f);
            _paperMat = MakeLit(lit, new Color(0.92f, 0.89f, 0.81f, 1f), 0.0f, 0.15f);

            _emeraldGlowMat = MakeGlow(emissive, new Color(0.16f, 0.92f, 0.56f, 1f), new Color(0.22f, 1.95f, 1.05f, 1f));
            _goldGlowMat = MakeGlow(emissive, new Color(1.00f, 0.82f, 0.30f, 1f), new Color(2.10f, 1.55f, 0.38f, 1f));
        }

        private void SpawnAllStations()
        {
            // 1. Car Wash Receipt Washer
            BuildReceiptWasherStation(
                "Launder_CarWash_ReceiptWasher",
                new Vector3(-45.0f, 0.10f, 22.9f),
                "Car Wash Receipt Washer",
                "ashford_carwash",
                12, 0, 600, 0);

            // 2. Diner Back-Office Ledger
            BuildDinerLedgerStation(
                "Launder_Diner_BackOfficeLedger",
                new Vector3(-60.0f, 0.10f, 37.1f),
                "Diner Back-Office Ledger",
                "ashford_diner",
                15, 4, 500, 0);

            // 3. The Rusty Spur Bar Ledger
            BuildSpurBarLedgerStation(
                "Launder_Spur_BarLedger",
                new Vector3(60.0f, 0.10f, 37.1f),
                "The Rusty Spur Bar Ledger",
                "ashford_spur",
                10, 0, 750, 0);

            // 4. Main Street Cash-Drop Crypto ATM
            BuildCryptoAtmStation(
                "Launder_MainSt_CryptoATM",
                new Vector3(95.0f, 0.10f, 37.1f),
                "Main Street Cash-Drop Crypto ATM",
                "",
                20, 20, 1000, 2);
        }

        // ------------------------------------------------------------------ Station Builders (Zero Floating Parts)

        private void BuildReceiptWasherStation(
            string goName, Vector3 floorPos, string stationName, string siteId,
            int baseFee, int ownedFee, int maxPerWash, int heatPerWash)
        {
            GameObject go = CreateStationRoot(goName, floorPos);
            Transform t = go.transform;

            // Grounded steel kickplate plinth (0.00 -> 0.08)
            Box(t, "Plinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.16f, 0.08f, 0.62f), _steelMat);
            // Main obsidian cabinet (0.08 -> 0.92)
            Box(t, "Cabinet", new Vector3(0f, 0.50f, 0f), new Vector3(1.10f, 0.84f, 0.56f), _obsidianMat);
            // Countertop slab (0.92 -> 0.98)
            Box(t, "CounterTop", new Vector3(0f, 0.95f, 0f), new Vector3(1.20f, 0.06f, 0.64f), _steelMat);
            // Emerald & gold front LED trim bars mounted flush on cabinet
            Box(t, "EmeraldTrim", new Vector3(0f, 0.84f, 0.285f), new Vector3(0.98f, 0.04f, 0.02f), _emeraldGlowMat);
            Box(t, "GoldTrim", new Vector3(0f, 0.77f, 0.285f), new Vector3(0.98f, 0.025f, 0.02f), _goldGlowMat);

            // Receipt-washer terminal housing seated directly on countertop (0.98 -> 1.32)
            Box(t, "TerminalBody", new Vector3(-0.18f, 1.15f, -0.02f), new Vector3(0.42f, 0.34f, 0.30f), _obsidianMat);
            Box(t, "TerminalScreen", new Vector3(-0.18f, 1.18f, 0.135f), new Vector3(0.32f, 0.18f, 0.02f), _emeraldGlowMat);
            Box(t, "TerminalBezel", new Vector3(-0.18f, 1.33f, -0.02f), new Vector3(0.44f, 0.025f, 0.32f), _brassMat);

            // Thermal receipt printer + paper roll seated directly on countertop (0.98 -> 1.18)
            Box(t, "PrinterBody", new Vector3(0.30f, 1.08f, 0.02f), new Vector3(0.28f, 0.20f, 0.24f), _steelMat);
            Box(t, "ReceiptSlip", new Vector3(0.30f, 1.19f, 0.04f), new Vector3(0.14f, 0.06f, 0.02f), _paperMat);

            AddAccentLight(t, "ScreenGlow", new Vector3(0f, 1.32f, 0.34f), new Color(0.22f, 0.96f, 0.58f), 1.4f, 3.8f);

            AttachColliderAndInteractable(
                go,
                new Vector3(0f, 0.68f, 0f),
                new Vector3(1.24f, 1.36f, 0.70f),
                stationName, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        private void BuildDinerLedgerStation(
            string goName, Vector3 floorPos, string stationName, string siteId,
            int baseFee, int ownedFee, int maxPerWash, int heatPerWash)
        {
            GameObject go = CreateStationRoot(goName, floorPos);
            Transform t = go.transform;

            // Grounded walnut back-office desk with twin drawer pedestals (0.00 -> 0.84)
            Box(t, "LeftPedestal", new Vector3(-0.42f, 0.42f, 0f), new Vector3(0.34f, 0.84f, 0.56f), _walnutMat);
            Box(t, "RightPedestal", new Vector3(0.42f, 0.42f, 0f), new Vector3(0.34f, 0.84f, 0.56f), _walnutMat);
            Box(t, "BackModestyPanel", new Vector3(0f, 0.46f, -0.24f), new Vector3(0.56f, 0.76f, 0.06f), _walnutMat);
            // Brass drawer pulls flush on pedestals
            Box(t, "PullL1", new Vector3(-0.42f, 0.64f, 0.285f), new Vector3(0.14f, 0.025f, 0.02f), _brassMat);
            Box(t, "PullL2", new Vector3(-0.42f, 0.36f, 0.285f), new Vector3(0.14f, 0.025f, 0.02f), _brassMat);
            Box(t, "PullR1", new Vector3(0.42f, 0.64f, 0.285f), new Vector3(0.14f, 0.025f, 0.02f), _brassMat);
            Box(t, "PullR2", new Vector3(0.42f, 0.36f, 0.285f), new Vector3(0.14f, 0.025f, 0.02f), _brassMat);

            // Desktop slab (0.84 -> 0.90)
            Box(t, "DeskTop", new Vector3(0f, 0.87f, 0f), new Vector3(1.26f, 0.06f, 0.64f), _walnutMat);
            // Green banker's leather blotter seated directly on desktop (0.90 -> 0.915)
            Box(t, "Blotter", new Vector3(-0.10f, 0.908f, 0.04f), new Vector3(0.62f, 0.016f, 0.40f), _leatherMat);
            // Open ledger book seated on blotter (0.915 -> 0.965)
            Box(t, "LedgerCover", new Vector3(-0.12f, 0.928f, 0.04f), new Vector3(0.44f, 0.024f, 0.30f), _obsidianMat);
            Box(t, "LedgerPages", new Vector3(-0.12f, 0.948f, 0.04f), new Vector3(0.40f, 0.022f, 0.27f), _paperMat);

            // Classic brass banker's lamp seated directly on desktop (0.90 -> 1.30)
            Cyl(t, "LampBase", new Vector3(-0.46f, 0.92f, -0.14f), new Vector3(0.16f, 0.02f, 0.16f), _brassMat);
            Cyl(t, "LampStem", new Vector3(-0.46f, 1.08f, -0.14f), new Vector3(0.03f, 0.16f, 0.03f), _brassMat);
            Box(t, "LampShade", new Vector3(-0.46f, 1.25f, -0.12f), new Vector3(0.24f, 0.09f, 0.14f), _emeraldGlowMat);

            // Compact digital ledger terminal seated directly on right side of desktop (0.90 -> 1.18)
            Box(t, "CalcBody", new Vector3(0.36f, 1.03f, -0.04f), new Vector3(0.34f, 0.26f, 0.26f), _obsidianMat);
            Box(t, "CalcScreen", new Vector3(0.36f, 1.07f, 0.095f), new Vector3(0.26f, 0.12f, 0.02f), _goldGlowMat);

            AddAccentLight(t, "LampGlow", new Vector3(-0.30f, 1.26f, 0.08f), new Color(0.96f, 0.82f, 0.36f), 1.4f, 3.8f);

            AttachColliderAndInteractable(
                go,
                new Vector3(0f, 0.66f, 0f),
                new Vector3(1.30f, 1.32f, 0.70f),
                stationName, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        private void BuildSpurBarLedgerStation(
            string goName, Vector3 floorPos, string stationName, string siteId,
            int baseFee, int ownedFee, int maxPerWash, int heatPerWash)
        {
            GameObject go = CreateStationRoot(goName, floorPos);
            Transform t = go.transform;

            // Grounded brass foot rail plinth (0.00 -> 0.08)
            Box(t, "BrassPlinth", new Vector3(0f, 0.04f, 0f), new Vector3(1.14f, 0.08f, 0.60f), _brassMat);
            // Rich mahogany bar-ledger cabinet (0.08 -> 0.94)
            Box(t, "Cabinet", new Vector3(0f, 0.51f, 0f), new Vector3(1.08f, 0.86f, 0.54f), _mahoganyMat);
            // Brass corner accent strips flush on front corners
            Box(t, "CornerL", new Vector3(-0.53f, 0.51f, 0.265f), new Vector3(0.04f, 0.86f, 0.03f), _brassMat);
            Box(t, "CornerR", new Vector3(0.53f, 0.51f, 0.265f), new Vector3(0.04f, 0.86f, 0.03f), _brassMat);
            // Glowing emerald accent strip flush on front
            Box(t, "FrontStrip", new Vector3(0f, 0.84f, 0.275f), new Vector3(0.94f, 0.045f, 0.02f), _emeraldGlowMat);
            // Mahogany & brass bar top (0.94 -> 1.00)
            Box(t, "BarTop", new Vector3(0f, 0.97f, 0f), new Vector3(1.18f, 0.06f, 0.62f), _mahoganyMat);

            // Vintage brass cash register & emerald ledger display seated on bar top (1.00 -> 1.38)
            Box(t, "RegisterDrawer", new Vector3(0.08f, 1.06f, 0f), new Vector3(0.46f, 0.12f, 0.34f), _brassMat);
            Box(t, "RegisterUpper", new Vector3(0.08f, 1.24f, -0.04f), new Vector3(0.42f, 0.24f, 0.26f), _obsidianMat);
            Box(t, "RegisterScreen", new Vector3(0.08f, 1.26f, 0.095f), new Vector3(0.32f, 0.14f, 0.02f), _emeraldGlowMat);
            Box(t, "RegisterCrown", new Vector3(0.08f, 1.375f, -0.04f), new Vector3(0.44f, 0.03f, 0.28f), _goldGlowMat);

            // Leather bar ledger stacked flush on left side of bar top (1.00 -> 1.06)
            Box(t, "BarLedger", new Vector3(-0.36f, 1.03f, 0.04f), new Vector3(0.32f, 0.06f, 0.24f), _leatherMat);

            AddAccentLight(t, "SpurLedgerGlow", new Vector3(0.08f, 1.38f, 0.32f), new Color(0.28f, 0.94f, 0.52f), 1.4f, 3.8f);

            AttachColliderAndInteractable(
                go,
                new Vector3(0f, 0.70f, 0f),
                new Vector3(1.22f, 1.40f, 0.68f),
                stationName, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        private void BuildCryptoAtmStation(
            string goName, Vector3 floorPos, string stationName, string siteId,
            int baseFee, int ownedFee, int maxPerWash, int heatPerWash)
        {
            GameObject go = CreateStationRoot(goName, floorPos);
            Transform t = go.transform;

            // Weighted grounded steel base plinth (0.00 -> 0.10)
            Box(t, "AtmPlinth", new Vector3(0f, 0.05f, 0f), new Vector3(0.92f, 0.10f, 0.74f), _steelMat);
            // Lower armored vault pedestal (0.10 -> 0.96)
            Box(t, "VaultBody", new Vector3(0f, 0.53f, 0f), new Vector3(0.82f, 0.86f, 0.64f), _obsidianMat);
            // Brushed steel cash-drop shelf protruding smoothly from vault top (0.96 -> 1.02)
            Box(t, "DropShelf", new Vector3(0f, 0.99f, 0.06f), new Vector3(0.86f, 0.06f, 0.72f), _steelMat);
            // Upper ATM kiosk tower seated directly on drop shelf (1.02 -> 1.76)
            Box(t, "UpperTower", new Vector3(0f, 1.39f, -0.02f), new Vector3(0.80f, 0.74f, 0.56f), _obsidianMat);
            // Glowing emerald touchscreen flush on upper front face
            Box(t, "AtmScreen", new Vector3(0f, 1.44f, 0.265f), new Vector3(0.56f, 0.38f, 0.025f), _emeraldGlowMat);
            // Gold cash-intake slot bezel directly below screen
            Box(t, "CashSlotBezel", new Vector3(0f, 1.15f, 0.265f), new Vector3(0.36f, 0.08f, 0.03f), _brassMat);
            Box(t, "CashSlotLED", new Vector3(0f, 1.15f, 0.282f), new Vector3(0.24f, 0.025f, 0.015f), _goldGlowMat);
            // Illuminated top marquee crown (1.76 -> 1.94)
            Box(t, "MarqueeBox", new Vector3(0f, 1.85f, -0.02f), new Vector3(0.84f, 0.18f, 0.58f), _steelMat);
            Box(t, "MarqueeGlowFront", new Vector3(0f, 1.85f, 0.275f), new Vector3(0.68f, 0.09f, 0.02f), _goldGlowMat);
            Box(t, "MarqueeGlowBack", new Vector3(0f, 1.85f, -0.315f), new Vector3(0.68f, 0.09f, 0.02f), _emeraldGlowMat);

            AddAccentLight(t, "AtmGlow", new Vector3(0f, 1.56f, 0.48f), new Color(0.18f, 0.96f, 0.56f), 1.8f, 4.5f);

            AttachColliderAndInteractable(
                go,
                new Vector3(0f, 0.97f, 0f),
                new Vector3(0.96f, 1.94f, 0.78f),
                stationName, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        // ------------------------------------------------------------------ Helpers

        private GameObject CreateStationRoot(string goName, Vector3 floorPos)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.position = floorPos;
            go.layer = InteractableLayer;
            return go;
        }

        private static void AttachColliderAndInteractable(
            GameObject go, Vector3 colCenter, Vector3 colSize,
            string stationName, string siteId, int baseFee, int ownedFee, int maxPerWash, int heatPerWash)
        {
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = colCenter;
            col.size = colSize;

            MoneyLaunderInteractable interactable = go.AddComponent<MoneyLaunderInteractable>();
            interactable.Configure(stationName, siteId, baseFee, ownedFee, maxPerWash, heatPerWash);
        }

        private static void AddAccentLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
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
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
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

        private static void Box(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Cube, localPos, scale, mat);
        }

        private static void Cyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            Prim(parent, name, PrimitiveType.Cylinder, localPos, scale, mat);
        }

        private static void Prim(Transform parent, string name, PrimitiveType kind, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = name;
            go.layer = InteractableLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }
    }

    /// <summary>
    /// Interactable attached to each physical laundering station.
    /// Opens MoneyLaunderUI.OpenForStation(...) via reflection (UL.Gameplay does not reference UL.UI).
    /// </summary>
    public sealed class MoneyLaunderInteractable : MonoBehaviour, IInteractable
    {
        private string _stationName = "Cash Wash Station";
        private string _siteId = "";
        private int _baseFeePercent = 20;
        private int _ownedFeePercent = 20;
        private int _maxPerWash = 500;
        private int _heatPerWash = 0;

        public void Configure(
            string stationName,
            string siteId,
            int baseFeePercent,
            int ownedFeePercent,
            int maxPerWash,
            int heatPerWash)
        {
            _stationName = string.IsNullOrEmpty(stationName) ? "Cash Wash Station" : stationName;
            _siteId = siteId ?? "";
            _baseFeePercent = Mathf.Clamp(baseFeePercent, 0, 95);
            _ownedFeePercent = Mathf.Clamp(ownedFeePercent, 0, 95);
            _maxPerWash = Mathf.Max(50, maxPerWash);
            _heatPerWash = Mathf.Max(0, heatPerWash);
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            return "Clean Cash — " + _stationName;
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.MoneyLaunderUI") continue;
                    MethodInfo open = mb.GetType().GetMethod(
                        "OpenForStation",
                        BindingFlags.Instance | BindingFlags.Public,
                        null,
                        new[] { typeof(string), typeof(string), typeof(int), typeof(int), typeof(int), typeof(int) },
                        null);
                    if (open != null)
                    {
                        open.Invoke(mb, new object[]
                        {
                            _stationName,
                            _siteId,
                            _baseFeePercent,
                            _ownedFeePercent,
                            _maxPerWash,
                            _heatPerWash
                        });
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
