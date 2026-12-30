using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Schedule I-style interior grid building controller:
    ///   - Auto-bootstraps on gameplay scenes and defines 1 m x 1 m interior build grids for the
    ///     player's Motel Room (always buildable) and purchasable properties (Rusty Spur, Grow Room,
    ///     Hardware Store, etc.).
    ///   - Spawns and persists all saved PlacedFurniture (shelves, lockers, grow pots, grow tents,
    ///     brewers, chemistry stations, brick presses) with real 3D models from Resources/Props/
    ///     and live functional interactables.
    ///   - Press [B] inside any owned property to toggle Build Mode: glowing 1 m floor grid,
    ///     snapped green/red placement ghost, [Q/E] or scroll to cycle items, [R] to rotate 90 deg,
    ///     [Left Click / Enter] to place from carried Hardware Store stock, [Right Click / X] to
    ///     pick up back into inventory.
    /// </summary>
    public sealed class PropertyGridController : MonoBehaviour
    {
        public sealed class BuildZone
        {
            public string siteId;
            public string displayName;
            public float originX;
            public float originZ;
            public float floorY;
            public int gridW;
            public int gridD;
            public float cellSize = PropertyGridRules.DefaultCellSize;

            public bool ContainsWorld(Vector3 pos, float margin)
            {
                float maxX = originX + gridW * cellSize;
                float maxZ = originZ + gridD * cellSize;
                return pos.x >= originX - margin && pos.x <= maxX + margin
                    && pos.z >= originZ - margin && pos.z <= maxZ + margin
                    && Mathf.Abs(pos.y - floorY) <= 3.5f;
            }
        }

        private const int InteractableLayer = 8;

        public static PropertyGridController Instance { get; private set; }
        public bool IsBuildMode { get; private set; }

        private readonly List<BuildZone> _zones = new List<BuildZone>();
        private readonly Dictionary<string, GameObject> _spawned = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private readonly List<GameObject> _gridLines = new List<GameObject>();

        private BuildZone _activeZone;
        private GameObject _gridRoot;
        private GameObject _ghostObj;
        private Renderer _ghostRenderer;
        private Material _gridMat;
        private Material _ghostValidMat;
        private Material _ghostInvalidMat;
        private Material _fallbackPropMat;

        private int _selectedCatalogIndex;
        private int _rotationSteps;
        private int _hoverGx;
        private int _hoverGz;
        private bool _hoverValid;
        private string _statusMessage = "";
        private float _statusTimer;
        private bool _subscribed;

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
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;
            GameObject go = new GameObject("PropertyGridController");
            go.AddComponent<PropertyGridController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            SeedZonesForScene(SceneManager.GetActiveScene().name ?? "");
        }

        private void OnEnable()
        {
            if (!_subscribed)
            {
                GameEvents.OnStateReplaced += HandleStateReplaced;
                GameEvents.OnPropertyGridChanged += HandlePropertyGridChanged;
                _subscribed = true;
            }
            RebuildAllSpawned();
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                GameEvents.OnStateReplaced -= HandleStateReplaced;
                GameEvents.OnPropertyGridChanged -= HandlePropertyGridChanged;
                _subscribed = false;
            }
            ExitBuildMode();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_gridMat != null) Destroy(_gridMat);
            if (_ghostValidMat != null) Destroy(_ghostValidMat);
            if (_ghostInvalidMat != null) Destroy(_ghostInvalidMat);
            if (_fallbackPropMat != null) Destroy(_fallbackPropMat);
        }

        private void HandleStateReplaced()
        {
            ExitBuildMode();
            RebuildAllSpawned();
        }

        private void HandlePropertyGridChanged(string siteId)
        {
            RebuildAllSpawned();
        }

        private void SeedZonesForScene(string sceneName)
        {
            _zones.Clear();
            if (sceneName.IndexOf("City_B", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _zones.Add(new BuildZone
                {
                    siteId = FurnitureCatalog.MotelRoomSiteId,
                    displayName = "Motel Room",
                    originX = 70.5f, originZ = 50.6f, floorY = 0.10f, gridW = 4, gridD = 5
                });
                return;
            }

            // Default: City_Ashford walkable interiors (matching AshfordGreyboxBuilder + GrowRoomBuilder).
            // ASHFORD COMPACT LAYOUT v5 (2026-12-30, docs/team/ashford-compact-v5-lod-nav.md §A): the authored clusters are
            // relocated translation-only onto Main St (see BaseTownRework), so every interior zone origin is
            // translated by its v5 cluster delta (Motel Room + Grow Room: motel -23, -3.0; Rusty Spur + Hardware
            // Store: row_a -25, +3.0). Grid sizes / floor heights are unchanged.
            _zones.Add(new BuildZone
            {
                siteId = FurnitureCatalog.MotelRoomSiteId,
                displayName = "Motel Room",
                originX = 16.4f, originZ = 47.6f, floorY = 0.10f, gridW = 4, gridD = 5   // motel: old 16.4, 50.6 → dz -3.0
            });
            _zones.Add(new BuildZone
            {
                siteId = "ashford_spur",
                displayName = "The Rusty Spur",
                originX = -17.0f, originZ = 15.0f, floorY = 0.10f, gridW = 20, gridD = 9   // row_a: old -17.0, 12.0 → dz +3.0
            });
            _zones.Add(new BuildZone
            {
                siteId = "ashford_grow",
                displayName = "Grow Room",
                originX = 21.8f, originZ = 50.2f, floorY = 0.02f, gridW = 3, gridD = 4   // motel: old 21.8, 53.2 → dz -3.0
            });
            _zones.Add(new BuildZone
            {
                siteId = "ashford_hardware",
                displayName = "Hardware Store",
                originX = 11.0f, originZ = 9.0f, floorY = 0.10f, gridW = 20, gridD = 14   // row_a: old 11.0, 6.0 → dz +3.0
            });
        }

        // ------------------------------------------------------------------ update / input

        private void Update()
        {
            if (_statusTimer > 0f)
            {
                _statusTimer -= Time.unscaledDeltaTime;
                if (_statusTimer <= 0f) _statusMessage = "";
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (MinigameDirector.IsActive)
            {
                if (IsBuildMode) ExitBuildMode();
                return;
            }
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            if (Input.GetKeyDown(KeyCode.B))
            {
                if (IsBuildMode) { ExitBuildMode(); return; }
                TryEnterBuildMode(gm);
                return;
            }

            if (!IsBuildMode) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ExitBuildMode();
                return;
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                _rotationSteps = PropertyGridRules.NormalizeRotation(_rotationSteps + 1);
            }
            if (Input.GetKeyDown(KeyCode.Q) || Input.mouseScrollDelta.y < -0.05f)
            {
                CycleSelection(-1);
            }
            if (Input.GetKeyDown(KeyCode.E) || Input.mouseScrollDelta.y > 0.05f)
            {
                CycleSelection(1);
            }

            UpdateGhostPlacement(gm);

            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return))
            {
                TryPlaceAtHover(gm);
            }
            else if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.X))
            {
                TryPickupAtHover(gm);
            }
#endif
        }

        private void TryEnterBuildMode(GameManager gm)
        {
            if (Underlord.UI.UIScreenStackCore.Shared != null && Underlord.UI.UIScreenStackCore.Shared.CurrentLayer >= Underlord.UI.UILayer.LiveOverlay)
                return;

            Camera cam = Camera.main;
            Vector3 playerPos = cam != null ? cam.transform.position : Vector3.zero;
            BuildZone found = FindZoneAt(playerPos, 1.8f);
            if (found == null)
            {
                ShowStatus("Step inside your Motel Room or an owned property to use [B] Build Mode.", 3.5f);
                return;
            }
            if (!gm.IsSiteBuildable(found.siteId))
            {
                ShowStatus("You must buy " + found.displayName + " before placing furniture inside.", 3.5f);
                return;
            }

            _activeZone = found;
            IsBuildMode = true;
            SelectFirstOwnedOrZero(gm);
            BuildGridVisuals(found);
            EnsureGhost();
            ShowStatus("Build Mode: " + found.displayName + " (" + found.gridW + "x" + found.gridD + " grid)", 2.5f);
        }

        public void ExitBuildMode()
        {
            IsBuildMode = false;
            _activeZone = null;
            if (_gridRoot != null) _gridRoot.SetActive(false);
            if (_ghostObj != null) _ghostObj.SetActive(false);
        }

        private BuildZone FindZoneAt(Vector3 pos, float margin)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                if (_zones[i].ContainsWorld(pos, margin)) return _zones[i];
            }
            return null;
        }

        private void SelectFirstOwnedOrZero(GameManager gm)
        {
            IReadOnlyList<FurnitureItemDef> all = FurnitureCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (gm.GetFurnitureCount(all[i].Id) > 0)
                {
                    _selectedCatalogIndex = i;
                    return;
                }
            }
            _selectedCatalogIndex = 0;
        }

        private void CycleSelection(int delta)
        {
            int count = FurnitureCatalog.All.Count;
            if (count <= 0) return;
            _selectedCatalogIndex = ((_selectedCatalogIndex + delta) % count + count) % count;
        }

        private FurnitureItemDef SelectedDef()
        {
            IReadOnlyList<FurnitureItemDef> all = FurnitureCatalog.All;
            if (all.Count == 0) return null;
            int idx = _selectedCatalogIndex < 0 ? 0 : (_selectedCatalogIndex >= all.Count ? 0 : _selectedCatalogIndex);
            return all[idx];
        }

        private void UpdateGhostPlacement(GameManager gm)
        {
            if (_activeZone == null || _ghostObj == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            FurnitureItemDef def = SelectedDef();
            if (def == null) { _ghostObj.SetActive(false); return; }

            Plane floorPlane = new Plane(Vector3.up, new Vector3(0f, _activeZone.floorY, 0f));
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            float dist;
            Vector3 hitPoint;
            if (floorPlane.Raycast(ray, out dist) && dist > 0.2f && dist < 12f)
                hitPoint = ray.GetPoint(dist);
            else
                hitPoint = cam.transform.position + cam.transform.forward * 2.5f;

            PropertyGridRules.WorldToGrid(hitPoint.x, hitPoint.z, _activeZone.originX, _activeZone.originZ, _activeZone.cellSize, out _hoverGx, out _hoverGz);

            int effW, effD;
            PropertyGridRules.EffectiveFootprint(def.FootprintW, def.FootprintD, _rotationSteps, out effW, out effD);
            float wx, wz;
            PropertyGridRules.GridToWorldCenter(_hoverGx, _hoverGz, effW, effD, _activeZone.originX, _activeZone.originZ, _activeZone.cellSize, out wx, out wz);

            List<PlacedFurniture> placed = gm.GetPlacedFurnitureList(_activeZone.siteId);
            string err;
            bool canGrid = PropertyGridRules.CanPlace(placed, def, _hoverGx, _hoverGz, _rotationSteps, _activeZone.gridW, _activeZone.gridD, out err);
            bool hasStock = gm.GetFurnitureCount(def.Id) > 0;
            _hoverValid = canGrid && hasStock;

            _ghostObj.SetActive(true);
            _ghostObj.transform.position = new Vector3(wx, _activeZone.floorY + 0.55f, wz);
            _ghostObj.transform.rotation = Quaternion.Euler(0f, _rotationSteps * 90f, 0f);
            _ghostObj.transform.localScale = new Vector3(def.FootprintW * _activeZone.cellSize * 0.92f, 1.05f, def.FootprintD * _activeZone.cellSize * 0.92f);
            if (_ghostRenderer != null)
                _ghostRenderer.sharedMaterial = _hoverValid ? _ghostValidMat : _ghostInvalidMat;
        }

        private void TryPlaceAtHover(GameManager gm)
        {
            if (_activeZone == null) return;
            FurnitureItemDef def = SelectedDef();
            if (def == null) return;
            PlacedFurniture placed;
            CoreResult res = gm.TryPlaceFurniture(_activeZone.siteId, def.Id, _hoverGx, _hoverGz, _rotationSteps, _activeZone.gridW, _activeZone.gridD, out placed);
            if (res.success)
                ShowStatus("Placed " + def.DisplayName + " at (" + _hoverGx + "," + _hoverGz + ")", 2.0f);
            else
                ShowStatus("Cannot place: " + res.error, 2.5f);
        }

        private void TryPickupAtHover(GameManager gm)
        {
            if (_activeZone == null) return;
            List<PlacedFurniture> list = gm.GetPlacedFurnitureList(_activeZone.siteId);
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                PlacedFurniture p = list[i];
                if (p == null) continue;
                FurnitureItemDef pDef = FurnitureCatalog.Find(p.furnitureId);
                int pw = pDef != null ? pDef.FootprintW : 1;
                int pd = pDef != null ? pDef.FootprintD : 1;
                int peW, peD;
                PropertyGridRules.EffectiveFootprint(pw, pd, p.rotationSteps, out peW, out peD);
                if (PropertyGridRules.Overlaps(_hoverGx, _hoverGz, 1, 1, p.gridX, p.gridZ, peW, peD))
                {
                    CoreResult res = gm.TryPickupFurniture(_activeZone.siteId, p.instanceId);
                    if (res.success)
                        ShowStatus("Picked up " + (pDef != null ? pDef.DisplayName : p.furnitureId) + " -> inventory", 2.0f);
                    return;
                }
            }
            ShowStatus("No placed item on tile (" + _hoverGx + "," + _hoverGz + ")", 1.5f);
        }

        private void ShowStatus(string message, float seconds)
        {
            _statusMessage = message ?? "";
            _statusTimer = seconds;
        }

        // ------------------------------------------------------------------ world spawning

        private void RebuildAllSpawned()
        {
            foreach (KeyValuePair<string, GameObject> kv in _spawned)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _spawned.Clear();

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            for (int z = 0; z < _zones.Count; z++)
            {
                BuildZone zone = _zones[z];
                List<PlacedFurniture> list = gm.GetPlacedFurnitureList(zone.siteId);
                if (list == null) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    SpawnPlaced(zone, list[i]);
                }
            }
        }

        private void SpawnPlaced(BuildZone zone, PlacedFurniture placed)
        {
            if (zone == null || placed == null) return;
            FurnitureItemDef def = FurnitureCatalog.Find(placed.furnitureId);
            if (def == null) return;

            int effW, effD;
            PropertyGridRules.EffectiveFootprint(def.FootprintW, def.FootprintD, placed.rotationSteps, out effW, out effD);
            float wx, wz;
            PropertyGridRules.GridToWorldCenter(placed.gridX, placed.gridZ, effW, effD, zone.originX, zone.originZ, zone.cellSize, out wx, out wz);

            GameObject root = new GameObject("Placed_" + placed.instanceId + "_" + def.Id);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(wx, zone.floorY, wz);
            root.transform.rotation = Quaternion.Euler(0f, placed.rotationSteps * 90f, 0f);
            root.layer = InteractableLayer;

            GameObject prefab = !string.IsNullOrEmpty(def.ModelResource) ? Resources.Load<GameObject>(def.ModelResource) : null;
            if (prefab != null)
            {
                GameObject model = Instantiate(prefab, root.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                // Ground the model flush onto zone.floorY using its combined Renderer bounds so
                // prefabs with centered or elevated pivots never levitate above the floor.
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers != null && renderers.Length > 0)
                {
                    float minY = float.PositiveInfinity;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null && renderers[i].bounds.min.y < minY)
                            minY = renderers[i].bounds.min.y;
                    }
                    if (!float.IsInfinity(minY))
                    {
                        model.transform.position += new Vector3(0f, zone.floorY - minY, 0f);
                    }
                }
            }
            else
            {
                // High-poly fallback prop: beveled box with a muted stone material (no collider; root carries the BoxCollider).
                GameObject box = TownMeshKit.MeshObject("FallbackProp", TownMeshKit.BeveledBox(0.08f), EnsureFallbackPropMaterial(), root.transform);
                if (box != null)
                {
                    box.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    box.transform.localScale = new Vector3(def.FootprintW * 0.85f, 1.1f, def.FootprintD * 0.85f);
                }
            }

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(def.FootprintW * zone.cellSize * 0.88f, 1.3f, def.FootprintD * zone.cellSize * 0.88f);

            PlacedFurnitureInteractable interact = root.AddComponent<PlacedFurnitureInteractable>();
            interact.Configure(zone.siteId, placed);

            _spawned[placed.instanceId] = root;
        }

        // ------------------------------------------------------------------ grid & ghost visuals

        private void EnsureMaterials()
        {
            if (_gridMat != null) return;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) return;

            // Clean muted palette: muted amber grid, sage valid ghost, muted red invalid ghost.
            _gridMat = new Material(unlit);
            _gridMat.color = new Color(0.788f, 0.635f, 0.227f, 0.55f);          // #C9A23A

            _ghostValidMat = new Material(unlit);
            _ghostValidMat.color = new Color(0.616f, 0.682f, 0.580f, 0.45f);    // #9DAE94

            _ghostInvalidMat = new Material(unlit);
            _ghostInvalidMat.color = new Color(0.651f, 0.314f, 0.247f, 0.45f);  // #A6503F
        }

        private Material EnsureFallbackPropMaterial()
        {
            if (_fallbackPropMat != null) return _fallbackPropMat;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) lit = Shader.Find("Sprites/Default");
            if (lit == null) return null;
            Material m = new Material(lit);
            Color stone = new Color(0.812f, 0.769f, 0.690f, 1f); // #CFC4B0
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", stone);
            if (m.HasProperty("_Color")) m.SetColor("_Color", stone);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            _fallbackPropMat = m;
            return m;
        }

        private void BuildGridVisuals(BuildZone zone)
        {
            EnsureMaterials();
            if (_gridRoot == null)
            {
                _gridRoot = new GameObject("BuildGrid_Overlay");
                _gridRoot.transform.SetParent(transform, false);
            }
            for (int i = 0; i < _gridLines.Count; i++)
                if (_gridLines[i] != null) Destroy(_gridLines[i]);
            _gridLines.Clear();

            _gridRoot.SetActive(true);
            float y = zone.floorY + 0.025f;
            float totalW = zone.gridW * zone.cellSize;
            float totalD = zone.gridD * zone.cellSize;

            for (int x = 0; x <= zone.gridW; x++)
            {
                float wx = zone.originX + x * zone.cellSize;
                CreateGridBar(new Vector3(wx, y, zone.originZ + totalD * 0.5f), new Vector3(0.03f, 0.01f, totalD));
            }
            for (int z = 0; z <= zone.gridD; z++)
            {
                float wz = zone.originZ + z * zone.cellSize;
                CreateGridBar(new Vector3(zone.originX + totalW * 0.5f, y, wz), new Vector3(totalW, 0.01f, 0.03f));
            }
        }

        private void CreateGridBar(Vector3 pos, Vector3 scale)
        {
            // Clean high-poly grid bar: TownMeshKit beveled box (no collider; visual overlay only).
            GameObject bar = TownMeshKit.MeshObject("BuildGrid_Bar", TownMeshKit.BeveledBox(0.08f), _gridMat, _gridRoot.transform);
            if (bar == null) return;
            bar.transform.position = pos;
            bar.transform.localScale = scale;
            _gridLines.Add(bar);
        }

        private void EnsureGhost()
        {
            EnsureMaterials();
            if (_ghostObj != null) return;
            // Clean high-poly placement ghost: TownMeshKit beveled box (no collider).
            _ghostObj = TownMeshKit.MeshObject("BuildGrid_Ghost", TownMeshKit.BeveledBox(0.08f), (Material)null, transform);
            if (_ghostObj == null) return;
            _ghostRenderer = _ghostObj.GetComponent<Renderer>();
            _ghostObj.SetActive(false);
        }

        // ------------------------------------------------------------------ Build Mode HUD bar

        private void OnGUI()
        {
            if (!IsBuildMode && string.IsNullOrEmpty(_statusMessage)) return;

            float w = Mathf.Min(920f, Screen.width - 40f);
            float x = (Screen.width - w) * 0.5f;

            if (IsBuildMode && _activeZone != null)
            {
                GameManager gm = GameManager.Instance;
                FurnitureItemDef def = SelectedDef();
                int owned = (gm != null && def != null) ? gm.GetFurnitureCount(def.Id) : 0;
                string itemLine = def != null
                    ? def.DisplayName + " (" + def.Category + " · " + def.FootprintW + "x" + def.FootprintD + ") — Owned: " + owned
                    : "No item selected";
                string statusLine = !string.IsNullOrEmpty(_statusMessage)
                    ? _statusMessage
                    : (owned <= 0 ? "Buy at Hardware Store ($" + (def != null ? def.Cost : 0) + ") to place"
                        : (_hoverValid ? "READY — Left Click / Enter to place" : "Blocked — move cursor or [R] rotate"));

                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.92f);
                GUI.Box(new Rect(x, Screen.height - 108f, w, 92f), "");
                GUI.color = new Color(1f, 0.82f, 0.45f, 1f);
                GUI.Label(new Rect(x + 16f, Screen.height - 102f, w - 32f, 24f),
                    "BUILD MODE · " + _activeZone.displayName + "   |   " + itemLine);
                GUI.color = _hoverValid ? new Color(0.55f, 0.95f, 0.65f, 1f) : new Color(0.98f, 0.58f, 0.48f, 1f);
                GUI.Label(new Rect(x + 16f, Screen.height - 76f, w - 32f, 22f), statusLine);
                GUI.color = new Color(0.82f, 0.78f, 0.72f, 1f);
                GUI.Label(new Rect(x + 16f, Screen.height - 50f, w - 32f, 22f),
                    "[Q/E or Scroll] Pick Item   ·   [R] Rotate   ·   [LMB / Enter] Place   ·   [RMB / X] Pick Up   ·   [B / Esc] Exit");
                GUI.color = Color.white;
            }
            else if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUI.color = new Color(0.08f, 0.06f, 0.05f, 0.88f);
                GUI.Box(new Rect(x, Screen.height - 56f, w, 38f), "");
                GUI.color = new Color(1f, 0.85f, 0.50f, 1f);
                GUI.Label(new Rect(x + 16f, Screen.height - 48f, w - 32f, 24f), _statusMessage);
                GUI.color = Color.white;
            }
        }
    }
}
