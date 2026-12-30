using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// First-person 3D held-item viewmodel attached to Camera.main on City_* scenes.
    /// Displays a detailed procedural URP Lit 3D prop in the player's lower-right hand
    /// matching the currently selected Hotbar slot (GameManager.Instance.Bottles[SelectedIndex]).
    ///
    /// Automatically hides when:
    ///   - The selected hotbar slot is empty or count &lt;= 0
    ///   - HotbarHudUI is collapsed / hidden (e.g. title screen)
    ///   - Any modal or live overlay is open (UIScreenStack.CurrentLayer &gt;= UILayer.LiveOverlay)
    ///   - A minigame is active (MinigameDirector.IsActive)
    ///   - MixViewmodel's bottle rig is visible (MixViewmodel.BottleVisible)
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Held Item Viewmodel")]
    public sealed class HeldItemViewmodel : MonoBehaviour
    {
        public static HeldItemViewmodel Instance { get; private set; }

        private const string RigAnchorName = "HeldItem_ViewmodelAnchor";
        private const string DefaultKey = "__default__";

        // Base first-person lower-right hand pose in camera space.
        private static readonly Vector3 BaseLocalPosition = new Vector3(0.30f, -0.24f, 0.52f);
        private static readonly Vector3 BaseLocalEuler = new Vector3(6f, -18f, 6f);

        // Equip-raise animation parameters.
        private const float EquipDuration = 0.18f;
        private const float EquipDropY = -0.26f;
        private const float EquipPitchOffset = 24f;

        // Idle sway & walk bob parameters.
        private const float IdleBobAmplitude = 0.0055f;
        private const float IdleBobHz = 0.32f;
        private const float IdleLateralAmplitude = 0.003f;
        private const float IdleRollDegrees = 0.6f;
        private const float WalkBobAmplitude = 0.011f;
        private const float WalkBobHz = 1.85f;
        private const float WalkLateralAmplitude = 0.007f;
        private const float WalkRollDegrees = 1.4f;
        private const float ReferenceWalkSpeed = 4.5f;

        private const float CacheRetryInterval = 0.5f;

        private Camera _boundCamera;
        private Transform _rigAnchor;
        private Transform _motionPivot;

        private HotbarHudUI _hotbar;
        private MixViewmodel _mixViewmodel;
        private PlayerController _playerController;
        private float _nextCacheSearchTime;

        private readonly Dictionary<string, GameObject> _models = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Material> _createdMaterials = new List<Material>(64);

        private GameObject _activeModel;
        private string _activeProductKey = "";
        private int _lastSlotIndex = -1;
        private bool _isShowing;

        private float _equip01;
        private float _idleClock;
        private float _walkClock;
        private float _walkBlend;

        /// <summary>Live consumption animation progress (0..1) driven by ConsumableProductUse while holding LMB.</summary>
        public static float ConsumeProgress01;
        /// <summary>Animation gesture style: "drink" | "puff" | "rip" | "pop".</summary>
        public static string ConsumeStyle = "";

        /// <summary>True while a held item 3D model is currently visible in the player's hand.</summary>
        public bool IsShowing { get { return _isShowing; } }

        /// <summary>Normalized product key currently displayed ("" when hidden).</summary>
        public string ActiveProductKey { get { return _isShowing ? _activeProductKey : ""; } }

        // ------------------------------------------------------------------ auto-bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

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
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;

            GameObject go = new GameObject("HeldItemViewmodel");
            go.AddComponent<HeldItemViewmodel>();
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDisable()
        {
            HideImmediate();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;

            for (int i = 0; i < _createdMaterials.Count; i++)
            {
                Material mat = _createdMaterials[i];
                if (mat == null) continue;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            _createdMaterials.Clear();
            _models.Clear();
            _activeModel = null;

            if (_rigAnchor != null)
            {
                if (Application.isPlaying) Destroy(_rigAnchor.gameObject);
                else DestroyImmediate(_rigAnchor.gameObject);
                _rigAnchor = null;
                _motionPivot = null;
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                HideImmediate();
                return;
            }

            EnsureRigAttached(cam);
            RefreshCachedReferences();

            if (ShouldHide())
            {
                HideImmediate();
                return;
            }

            string productId;
            int slotIndex;
            if (!TryResolveSelectedProduct(out productId, out slotIndex))
            {
                HideImmediate();
                return;
            }

            string modelKey = NormalizeModelKey(productId);
            bool switched = !_isShowing || slotIndex != _lastSlotIndex || !string.Equals(modelKey, _activeProductKey, StringComparison.Ordinal);

            if (switched)
            {
                ShowModel(modelKey);
                _lastSlotIndex = slotIndex;
                _activeProductKey = modelKey;
                _isShowing = true;
                _equip01 = 0f;
            }

            UpdateMotion();
        }

        // ------------------------------------------------------------------ resolution & visibility

        private void RefreshCachedReferences()
        {
            float now = Time.unscaledTime;
            bool allowSearch = now >= _nextCacheSearchTime;
            if (!allowSearch) return;

            bool searched = false;
            if (_hotbar == null)
            {
                _hotbar = FindFirstObjectByType<HotbarHudUI>();
                searched = true;
            }
            if (_mixViewmodel == null)
            {
                _mixViewmodel = FindFirstObjectByType<MixViewmodel>();
                searched = true;
            }
            if (_playerController == null)
            {
                _playerController = FindFirstObjectByType<PlayerController>();
                searched = true;
            }

            if (searched) _nextCacheSearchTime = now + CacheRetryInterval;
        }

        private bool ShouldHide()
        {
            if (UIScreenStack.CurrentLayer >= UILayer.LiveOverlay) return true;
            if (MinigameDirector.IsActive) return true;
            if (_mixViewmodel != null && _mixViewmodel.isActiveAndEnabled && _mixViewmodel.BottleVisible) return true;
            if (_hotbar != null && !_hotbar.IsVisible) return true;
            return false;
        }

        private bool TryResolveSelectedProduct(out string productId, out int slotIndex)
        {
            productId = "";
            slotIndex = _hotbar != null ? _hotbar.SelectedIndex : 0;

            GameManager gm = GameManager.Instance;
            if (gm == null) return false;

            IReadOnlyList<BottleStock> bottles = gm.Bottles;
            if (bottles == null || slotIndex < 0 || slotIndex >= bottles.Count) return false;

            BottleStock stock = bottles[slotIndex];
            if (stock == null || stock.count <= 0 || string.IsNullOrEmpty(stock.productId)) return false;

            productId = stock.productId;
            return true;
        }

        private void EnsureRigAttached(Camera cam)
        {
            if (_boundCamera == cam && _rigAnchor != null && _motionPivot != null) return;

            _boundCamera = cam;
            int layer = cam.gameObject.layer;

            if (_rigAnchor == null)
            {
                GameObject anchorGo = new GameObject(RigAnchorName);
                anchorGo.layer = layer;
                _rigAnchor = anchorGo.transform;

                GameObject pivotGo = new GameObject("MotionPivot");
                pivotGo.layer = layer;
                _motionPivot = pivotGo.transform;
                _motionPivot.SetParent(_rigAnchor, false);
                _motionPivot.localPosition = Vector3.zero;
                _motionPivot.localRotation = Quaternion.identity;
                _motionPivot.localScale = Vector3.one;

                anchorGo.SetActive(false);
            }

            _rigAnchor.SetParent(cam.transform, false);
            _rigAnchor.localPosition = BaseLocalPosition;
            _rigAnchor.localRotation = Quaternion.Euler(BaseLocalEuler);
            _rigAnchor.localScale = Vector3.one;
            SetLayerRecursive(_rigAnchor.gameObject, layer);
        }

        private void HideImmediate()
        {
            if (_rigAnchor != null && _rigAnchor.gameObject.activeSelf)
            {
                _rigAnchor.gameObject.SetActive(false);
            }
            if (_activeModel != null && _activeModel.activeSelf)
            {
                _activeModel.SetActive(false);
            }
            _isShowing = false;
            _equip01 = 0f;
            _walkBlend = 0f;
        }

        private void ShowModel(string modelKey)
        {
            if (_rigAnchor == null || _motionPivot == null) return;

            GameObject model;
            if (!_models.TryGetValue(modelKey, out model) || model == null)
            {
                model = BuildProductModel(modelKey, _motionPivot, _rigAnchor.gameObject.layer);
                _models[modelKey] = model;
            }

            if (_activeModel != null && _activeModel != model)
            {
                _activeModel.SetActive(false);
            }

            _activeModel = model;
            if (!_rigAnchor.gameObject.activeSelf) _rigAnchor.gameObject.SetActive(true);
            if (_activeModel != null && !_activeModel.activeSelf) _activeModel.SetActive(true);
        }

        // ------------------------------------------------------------------ motion (equip + idle sway + walk bob)

        private void UpdateMotion()
        {
            if (_motionPivot == null) return;

            float dt = Time.deltaTime;
            if (dt < 0f) dt = 0f;

            bool reducedMotion = !AccessibilityState.CameraBob;

            if (reducedMotion || EquipDuration <= 0.001f)
            {
                _equip01 = 1f;
            }
            else if (_equip01 < 1f)
            {
                _equip01 = Mathf.Clamp01(_equip01 + dt / EquipDuration);
            }

            // Smooth cubic ease-out for equip raise.
            float inv = 1f - _equip01;
            float easedEquip = 1f - inv * inv * inv;
            float dropY = Mathf.Lerp(EquipDropY, 0f, easedEquip);
            float equipPitch = Mathf.Lerp(EquipPitchOffset, 0f, easedEquip);

            float swayX = 0f;
            float swayY = 0f;
            float swayRoll = 0f;

            if (!reducedMotion && dt > 0f)
            {
                _idleClock += dt;
                float idleRad = _idleClock * IdleBobHz * Mathf.PI * 2f;
                swayY += Mathf.Sin(idleRad) * IdleBobAmplitude;
                swayX += Mathf.Sin(idleRad * 0.5f) * IdleLateralAmplitude;
                swayRoll += Mathf.Cos(idleRad * 0.5f) * IdleRollDegrees;

                float planarSpeed = _playerController != null ? _playerController.PlanarSpeed : 0f;
                float targetWalk = Mathf.Clamp01(planarSpeed / ReferenceWalkSpeed);
                _walkBlend = Mathf.MoveTowards(_walkBlend, targetWalk, dt * 6f);

                if (_walkBlend > 0.001f)
                {
                    _walkClock += dt * Mathf.Lerp(0.85f, 1.35f, _walkBlend);
                    float walkRad = _walkClock * WalkBobHz * Mathf.PI * 2f;
                    swayY += Mathf.Abs(Mathf.Sin(walkRad)) * WalkBobAmplitude * _walkBlend;
                    swayX += Mathf.Cos(walkRad) * WalkLateralAmplitude * _walkBlend;
                    swayRoll += Mathf.Sin(walkRad) * WalkRollDegrees * _walkBlend;
                }
            }

            Vector3 consumePos = Vector3.zero;
            Vector3 consumeRot = Vector3.zero;
            float cp = Mathf.Clamp01(ConsumeProgress01);
            if (cp > 0.001f)
            {
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, cp * 2.2f));
                float pulse = Mathf.Sin(cp * Mathf.PI * 6f);
                if (ConsumeStyle == "drink")
                {
                    consumePos = new Vector3(-0.17f * lift, 0.14f * lift + pulse * 0.012f * lift, -0.15f * lift);
                    consumeRot = new Vector3(-62f * lift + pulse * 6f * lift, 10f * lift, 28f * lift);
                }
                else if (ConsumeStyle == "puff")
                {
                    consumePos = new Vector3(-0.16f * lift, 0.11f * lift, -0.17f * lift);
                    consumeRot = new Vector3(-22f * lift, -18f * lift, 18f * lift + pulse * 3f * lift);
                }
                else if (ConsumeStyle == "rip")
                {
                    float shake = Mathf.Sin(cp * Mathf.PI * 14f) * 0.018f * lift;
                    consumePos = new Vector3(-0.22f * lift + shake, 0.06f * lift, -0.08f * lift);
                    consumeRot = new Vector3(12f * lift, -12f * lift, shake * 420f);
                }
                else
                {
                    consumePos = new Vector3(-0.14f * lift, 0.10f * lift + pulse * 0.015f * lift, -0.12f * lift);
                    consumeRot = new Vector3(-30f * lift, -14f * lift, 16f * lift);
                }
            }

            _motionPivot.localPosition = new Vector3(swayX, dropY + swayY, 0f) + consumePos;
            _motionPivot.localRotation = Quaternion.Euler(equipPitch + consumeRot.x, consumeRot.y, swayRoll + consumeRot.z);
        }

        // ------------------------------------------------------------------ product model factory

        private static string NormalizeModelKey(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return DefaultKey;
            string trimmed = productId.Trim().ToLowerInvariant();
            switch (trimmed)
            {
                case "bourbon":
                case "herb":
                case "packs":
                case "pods":
                case "parts":
                case "caps":
                case "elixir":
                case "blocks":
                    return trimmed;
                default:
                    return DefaultKey;
            }
        }

        private GameObject BuildProductModel(string key, Transform parent, int layer)
        {
            GameObject root = new GameObject("HeldItem_" + key);
            root.layer = layer;
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            switch (key)
            {
                case "bourbon": BuildBourbon(root.transform, layer); break;
                case "herb": BuildHerbJar(root.transform, layer); break;
                case "packs": BuildBoosterPack(root.transform, layer); break;
                case "pods": BuildVapePod(root.transform, layer); break;
                case "parts": BuildAutoPart(root.transform, layer); break;
                case "caps": BuildShroomJar(root.transform, layer); break;
                case "elixir": BuildElixirFlask(root.transform, layer); break;
                case "blocks": BuildWholesaleBrick(root.transform, layer); break;
                default: BuildContrabandParcel(root.transform, layer); break;
            }

            root.SetActive(false);
            return root;
        }

        // 1. bourbon: amber glass whiskey bottle (smooth body, dome shoulder, tapered neck, cork stopper, cream label band, warm liquid core)
        private void BuildBourbon(Transform root, int layer)
        {
            Material glassMat = CreateMaterial("Bourbon_Glass", new Color(0.149f, 0.208f, 0.267f, 0.46f), 0.10f, 0.92f, true, Color.black);   // dark blue-grey glass #263544
            Material liquidMat = CreateMaterial("Bourbon_Liquid", new Color(0.788f, 0.635f, 0.227f, 1f), 0.0f, 0.78f, false, new Color(0.52f, 0.43f, 0.26f, 1f)); // muted amber + warm #F0C878 core
            Material labelMat = CreateMaterial("Bourbon_Label", new Color(0.894f, 0.847f, 0.745f, 1f), 0.0f, 0.25f, false, Color.black);    // cream #E4D8BE
            Material goldTrimMat = CreateMaterial("Bourbon_GoldTrim", new Color(0.788f, 0.635f, 0.227f, 1f), 0.82f, 0.72f, false, Color.black); // muted amber #C9A23A
            Material corkMat = CreateMaterial("Bourbon_Cork", new Color(0.306f, 0.247f, 0.200f, 1f), 0.0f, 0.15f, false, Color.black);     // dark brown #4E3F33

            // Inner warm liquid core
            AddPart(root, "LiquidCore", PartShape.Cylinder, new Vector3(0f, -0.025f, 0f), Vector3.zero, new Vector3(0.074f, 0.052f, 0.074f), liquidMat, layer);

            // Outer glass bottle body
            AddPart(root, "Body", PartShape.Cylinder, new Vector3(0f, -0.015f, 0f), Vector3.zero, new Vector3(0.088f, 0.068f, 0.088f), glassMat, layer);
            // Glass base ring
            AddPart(root, "Base", PartShape.Cylinder, new Vector3(0f, -0.082f, 0f), Vector3.zero, new Vector3(0.084f, 0.008f, 0.084f), glassMat, layer);
            // Rounded shoulder dome
            AddPart(root, "Shoulder", PartShape.Sphere, new Vector3(0f, 0.052f, 0f), Vector3.zero, new Vector3(0.087f, 0.054f, 0.087f), glassMat, layer);
            // Slender tapered neck
            AddPart(root, "Neck", PartShape.TaperedNeck, new Vector3(0f, 0.095f, 0f), Vector3.zero, new Vector3(0.032f, 0.034f, 0.032f), glassMat, layer);
            // Glass lip collar
            AddPart(root, "Lip", PartShape.Cylinder, new Vector3(0f, 0.126f, 0f), Vector3.zero, new Vector3(0.038f, 0.006f, 0.038f), glassMat, layer);
            // Cork stopper
            AddPart(root, "Cork", PartShape.TaperedNeck, new Vector3(0f, 0.138f, 0f), Vector3.zero, new Vector3(0.027f, 0.015f, 0.027f), corkMat, layer);

            // Cream label band + thin muted amber top/bottom trim
            AddPart(root, "LabelBand", PartShape.Cylinder, new Vector3(0f, -0.015f, 0f), Vector3.zero, new Vector3(0.091f, 0.030f, 0.091f), labelMat, layer);
            AddPart(root, "LabelTrimTop", PartShape.Cylinder, new Vector3(0f, 0.016f, 0f), Vector3.zero, new Vector3(0.092f, 0.003f, 0.092f), goldTrimMat, layer);
            AddPart(root, "LabelTrimBottom", PartShape.Cylinder, new Vector3(0f, -0.046f, 0f), Vector3.zero, new Vector3(0.092f, 0.003f, 0.092f), goldTrimMat, layer);
        }

        // 2. herb: glass curing mason jar (tinted slate glass, packed sage/deep-green bud cluster inside, muted amber screw lid)
        private void BuildHerbJar(Transform root, int layer)
        {
            Material glassMat = CreateMaterial("Herb_Glass", new Color(0.561f, 0.639f, 0.690f, 0.34f), 0.05f, 0.94f, true, Color.black);       // slate #8FA3B0 glass
            Material emeraldBud = CreateMaterial("Herb_BudEmerald", new Color(0.184f, 0.365f, 0.271f, 1f), 0.0f, 0.22f, false, Color.black); // deep green #2F5D45
            Material limeBud = CreateMaterial("Herb_BudLime", new Color(0.616f, 0.682f, 0.580f, 1f), 0.0f, 0.25f, false, Color.black);      // sage #9DAE94
            Material deepBud = CreateMaterial("Herb_BudDeep", new Color(0.286f, 0.400f, 0.318f, 1f), 0.0f, 0.20f, false, Color.black);      // muted green
            Material brassLid = CreateMaterial("Herb_BrassLid", new Color(0.788f, 0.635f, 0.227f, 1f), 0.85f, 0.68f, false, Color.black);   // muted amber #C9A23A

            // Packed sage / deep-green bud cluster inside the jar
            AddPart(root, "Bud_Center", PartShape.Sphere, new Vector3(0f, -0.015f, 0f), Vector3.zero, new Vector3(0.068f, 0.060f, 0.068f), emeraldBud, layer);
            AddPart(root, "Bud_1", PartShape.Sphere, new Vector3(-0.024f, -0.036f, 0.018f), Vector3.zero, new Vector3(0.044f, 0.040f, 0.044f), limeBud, layer);
            AddPart(root, "Bud_2", PartShape.Sphere, new Vector3(0.025f, -0.032f, -0.014f), Vector3.zero, new Vector3(0.046f, 0.042f, 0.046f), deepBud, layer);
            AddPart(root, "Bud_3", PartShape.Sphere, new Vector3(0.020f, 0.008f, 0.022f), Vector3.zero, new Vector3(0.042f, 0.038f, 0.042f), limeBud, layer);
            AddPart(root, "Bud_4", PartShape.Sphere, new Vector3(-0.022f, 0.014f, -0.018f), Vector3.zero, new Vector3(0.045f, 0.040f, 0.045f), emeraldBud, layer);
            AddPart(root, "Bud_5", PartShape.Sphere, new Vector3(0.002f, 0.028f, 0.004f), Vector3.zero, new Vector3(0.048f, 0.034f, 0.048f), limeBud, layer);
            AddPart(root, "Bud_6", PartShape.Sphere, new Vector3(-0.004f, -0.048f, -0.022f), Vector3.zero, new Vector3(0.044f, 0.034f, 0.044f), deepBud, layer);

            // Tinted glass mason jar body + tapered shoulder
            AddPart(root, "JarBody", PartShape.Cylinder, new Vector3(0f, -0.008f, 0f), Vector3.zero, new Vector3(0.106f, 0.068f, 0.106f), glassMat, layer);
            AddPart(root, "JarBase", PartShape.Cylinder, new Vector3(0f, -0.076f, 0f), Vector3.zero, new Vector3(0.100f, 0.006f, 0.100f), glassMat, layer);
            AddPart(root, "JarShoulder", PartShape.TaperedShoulder, new Vector3(0f, 0.064f, 0f), Vector3.zero, new Vector3(0.092f, 0.008f, 0.092f), glassMat, layer);

            // Muted amber screw lid + threaded rim
            AddPart(root, "LidRim", PartShape.Cylinder, new Vector3(0f, 0.078f, 0f), Vector3.zero, new Vector3(0.096f, 0.013f, 0.096f), brassLid, layer);
            AddPart(root, "LidCap", PartShape.Cylinder, new Vector3(0f, 0.090f, 0f), Vector3.zero, new Vector3(0.090f, 0.004f, 0.090f), brassLid, layer);
        }

        // 3. packs: foil booster pack (slate-blue foil pouch, muted amber crimp bars, steady warm holo emblem)
        private void BuildBoosterPack(Transform root, int layer)
        {
            Material foilBodyMat = CreateMaterial("Packs_Foil", new Color(0.180f, 0.290f, 0.420f, 1f), 0.65f, 0.80f, false, new Color(0.14f, 0.12f, 0.08f, 1f));      // downtown navy #2E4A6B
            Material goldCrimpMat = CreateMaterial("Packs_GoldCrimp", new Color(0.788f, 0.635f, 0.227f, 1f), 0.80f, 0.80f, false, Color.black);                 // muted amber #C9A23A
            Material holoEmblemMat = CreateMaterial("Packs_HoloEmblem", new Color(0.847f, 0.769f, 0.620f, 1f), 0.45f, 0.90f, false, new Color(0.47f, 0.39f, 0.24f, 1f)); // sand #D8C49E + warm #F0C878
            Material holoGoldCoreMat = CreateMaterial("Packs_HoloCore", new Color(0.788f, 0.635f, 0.227f, 1f), 0.55f, 0.90f, false, new Color(0.56f, 0.47f, 0.28f, 1f));  // muted amber + warm

            // Sleek thin beveled foil pouch body
            AddPart(root, "PouchBody", PartShape.Box, new Vector3(0f, 0.005f, 0f), Vector3.zero, new Vector3(0.115f, 0.165f, 0.016f), foilBodyMat, layer);

            // Muted amber top & bottom crimped seal bars
            AddPart(root, "CrimpTop", PartShape.Box, new Vector3(0f, 0.094f, 0f), Vector3.zero, new Vector3(0.118f, 0.018f, 0.010f), goldCrimpMat, layer);
            AddPart(root, "CrimpBottom", PartShape.Box, new Vector3(0f, -0.084f, 0f), Vector3.zero, new Vector3(0.118f, 0.018f, 0.010f), goldCrimpMat, layer);

            // Subtle muted amber side edge sheen
            AddPart(root, "StripeLeft", PartShape.Box, new Vector3(-0.048f, 0.005f, 0f), Vector3.zero, new Vector3(0.008f, 0.155f, 0.018f), goldCrimpMat, layer);
            AddPart(root, "StripeRight", PartShape.Box, new Vector3(0.048f, 0.005f, 0f), Vector3.zero, new Vector3(0.008f, 0.155f, 0.018f), goldCrimpMat, layer);

            // Steady warm center diamond emblem (front & back faces)
            AddPart(root, "HoloDiamondFront", PartShape.Box, new Vector3(0f, 0.008f, -0.009f), new Vector3(0f, 0f, 45f), new Vector3(0.048f, 0.048f, 0.004f), holoEmblemMat, layer);
            AddPart(root, "HoloCoreFront", PartShape.Box, new Vector3(0f, 0.008f, -0.011f), new Vector3(0f, 0f, 45f), new Vector3(0.024f, 0.024f, 0.004f), holoGoldCoreMat, layer);
            AddPart(root, "HoloDiamondBack", PartShape.Box, new Vector3(0f, 0.008f, 0.009f), new Vector3(0f, 0f, 45f), new Vector3(0.048f, 0.048f, 0.004f), holoEmblemMat, layer);
        }

        // 4. pods: charcoal & steel vape pod device (matte charcoal chassis, steel rails, steady muted amber window, warm LED dot)
        private void BuildVapePod(Transform root, int layer)
        {
            Material obsidianMat = CreateMaterial("Pods_Obsidian", new Color(0.169f, 0.180f, 0.192f, 1f), 0.18f, 0.32f, false, Color.black);              // charcoal #2B2E31
            Material chromeMat = CreateMaterial("Pods_Chrome", new Color(0.541f, 0.565f, 0.588f, 1f), 0.90f, 0.88f, false, Color.black);                // steel #8A9096
            Material liquidWindowMat = CreateMaterial("Pods_CyanWindow", new Color(0.788f, 0.635f, 0.227f, 1f), 0.10f, 0.90f, false, new Color(0.58f, 0.48f, 0.29f, 1f)); // muted amber + steady warm
            Material ledDotMat = CreateMaterial("Pods_LedDot", new Color(0.941f, 0.784f, 0.471f, 1f), 0.0f, 0.90f, false, new Color(0.70f, 0.58f, 0.35f, 1f));          // warm #F0C878

            // Matte charcoal chassis
            AddPart(root, "Chassis", PartShape.Box, new Vector3(0f, -0.010f, 0f), Vector3.zero, new Vector3(0.042f, 0.152f, 0.018f), obsidianMat, layer);

            // Steel side rails & collar
            AddPart(root, "ChromeRailLeft", PartShape.Box, new Vector3(-0.022f, -0.010f, 0f), Vector3.zero, new Vector3(0.004f, 0.148f, 0.016f), chromeMat, layer);
            AddPart(root, "ChromeRailRight", PartShape.Box, new Vector3(0.022f, -0.010f, 0f), Vector3.zero, new Vector3(0.004f, 0.148f, 0.016f), chromeMat, layer);
            AddPart(root, "ChromeCollar", PartShape.Box, new Vector3(0f, 0.068f, 0f), Vector3.zero, new Vector3(0.044f, 0.008f, 0.020f), chromeMat, layer);
            AddPart(root, "ChromeBase", PartShape.Box, new Vector3(0f, -0.088f, 0f), Vector3.zero, new Vector3(0.044f, 0.008f, 0.020f), chromeMat, layer);

            // Tapered mouthpiece tip
            AddPart(root, "Mouthpiece", PartShape.TaperedShoulder, new Vector3(0f, 0.088f, 0f), Vector3.zero, new Vector3(0.030f, 0.034f, 0.014f), obsidianMat, layer);

            // Steady muted amber e-liquid window (both faces)
            AddPart(root, "LiquidWindow", PartShape.Box, new Vector3(0f, 0.036f, 0f), Vector3.zero, new Vector3(0.018f, 0.034f, 0.020f), liquidWindowMat, layer);

            // Tiny steady warm LED indicator dot on camera-facing side
            AddPart(root, "LedDot", PartShape.Sphere, new Vector3(0f, -0.046f, -0.010f), Vector3.zero, new Vector3(0.007f, 0.007f, 0.004f), ledDotMat, layer);
        }

        // 5. parts: brushed steel automotive turbo/exhaust part (smooth manifold cylinder, steel flange ring, muted brick gasket & bolt accents)
        private void BuildAutoPart(Transform root, int layer)
        {
            Material steelMat = CreateMaterial("Parts_Steel", new Color(0.541f, 0.565f, 0.588f, 1f), 0.86f, 0.62f, false, Color.black);        // steel #8A9096
            Material darkSteelMat = CreateMaterial("Parts_DarkSteel", new Color(0.227f, 0.239f, 0.259f, 1f), 0.80f, 0.50f, false, Color.black); // charcoal #3A3D42
            Material chromeMat = CreateMaterial("Parts_Chrome", new Color(0.812f, 0.769f, 0.690f, 1f), 0.90f, 0.90f, false, Color.black);      // trim stone #CFC4B0
            Material copperMat = CreateMaterial("Parts_Copper", new Color(0.663f, 0.337f, 0.247f, 1f), 0.80f, 0.70f, false, Color.black);      // brick #A9563F

            // Sub-pivot aligned with the manifold cylinder axis so flange, gasket & bolts sit flush
            Transform manifoldPivot = CreateSubPivot(root, "ManifoldPivot", Vector3.zero, new Vector3(0f, 0f, -75f), layer);

            // Main turbo/manifold body cylinder (along local Y)
            AddPart(manifoldPivot, "ManifoldMain", PartShape.Cylinder, Vector3.zero, Vector3.zero, new Vector3(0.070f, 0.072f, 0.070f), steelMat, layer);
            // Steel flange ring + muted brick gasket seated flush at top end (+Y)
            AddPart(manifoldPivot, "ChromeFlange", PartShape.Cylinder, new Vector3(0f, 0.072f, 0f), Vector3.zero, new Vector3(0.104f, 0.009f, 0.104f), chromeMat, layer);
            AddPart(manifoldPivot, "CopperGasket", PartShape.Cylinder, new Vector3(0f, 0.082f, 0f), Vector3.zero, new Vector3(0.098f, 0.004f, 0.098f), copperMat, layer);

            // Four steel bolt stud accents evenly spaced around the flange perimeter
            AddPart(manifoldPivot, "Bolt_1", PartShape.Cylinder, new Vector3(0.036f, 0.076f, 0.036f), Vector3.zero, new Vector3(0.013f, 0.015f, 0.013f), darkSteelMat, layer);
            AddPart(manifoldPivot, "Bolt_2", PartShape.Cylinder, new Vector3(0.036f, 0.076f, -0.036f), Vector3.zero, new Vector3(0.013f, 0.015f, 0.013f), darkSteelMat, layer);
            AddPart(manifoldPivot, "Bolt_3", PartShape.Cylinder, new Vector3(-0.036f, 0.076f, 0.036f), Vector3.zero, new Vector3(0.013f, 0.015f, 0.013f), darkSteelMat, layer);
            AddPart(manifoldPivot, "Bolt_4", PartShape.Cylinder, new Vector3(-0.036f, 0.076f, -0.036f), Vector3.zero, new Vector3(0.013f, 0.015f, 0.013f), darkSteelMat, layer);

            // Exhaust/turbo volute housing bulge + angled intake stub
            AddPart(root, "TurboHousing", PartShape.Sphere, new Vector3(-0.036f, -0.006f, 0f), Vector3.zero, new Vector3(0.096f, 0.090f, 0.088f), steelMat, layer);
            AddPart(root, "IntakeStub", PartShape.Cylinder, new Vector3(-0.028f, 0.056f, 0f), new Vector3(0f, 0f, -15f), new Vector3(0.044f, 0.040f, 0.044f), darkSteelMat, layer);
        }

        // 6. caps: shroom jar (tinted slate glass jar, dark brown substrate base, muted amber / muted red caps with steady warm emissive)
        private void BuildShroomJar(Transform root, int layer)
        {
            Material glassMat = CreateMaterial("Caps_Glass", new Color(0.561f, 0.639f, 0.690f, 0.32f), 0.05f, 0.94f, true, Color.black);         // slate #8FA3B0 glass
            Material substrateMat = CreateMaterial("Caps_Substrate", new Color(0.306f, 0.247f, 0.200f, 1f), 0.0f, 0.15f, false, Color.black);  // dark brown #4E3F33
            Material stemMat = CreateMaterial("Caps_Stem", new Color(0.894f, 0.847f, 0.745f, 1f), 0.0f, 0.35f, false, Color.black);           // cream #E4D8BE
            Material cyanCapMat = CreateMaterial("Caps_CyanGlow", new Color(0.788f, 0.635f, 0.227f, 1f), 0.05f, 0.72f, false, new Color(0.50f, 0.42f, 0.25f, 1f)); // muted amber + steady warm
            Material violetCapMat = CreateMaterial("Caps_VioletGlow", new Color(0.651f, 0.314f, 0.247f, 1f), 0.05f, 0.72f, false, new Color(0.36f, 0.19f, 0.15f, 1f)); // muted red + steady warm
            Material lidMat = CreateMaterial("Caps_Lid", new Color(0.227f, 0.239f, 0.259f, 1f), 0.75f, 0.58f, false, Color.black);            // charcoal #3A3D42

            // Dark substrate base inside jar
            AddPart(root, "Substrate", PartShape.Cylinder, new Vector3(0f, -0.056f, 0f), Vector3.zero, new Vector3(0.092f, 0.018f, 0.092f), substrateMat, layer);

            // Mushroom 1 (tall center-left, muted amber cap)
            AddPart(root, "Stem_1", PartShape.TaperedNeck, new Vector3(-0.012f, -0.014f, 0.006f), new Vector3(0f, 0f, 8f), new Vector3(0.012f, 0.032f, 0.012f), stemMat, layer);
            AddPart(root, "Cap_1", PartShape.Sphere, new Vector3(-0.016f, 0.022f, 0.006f), new Vector3(0f, 0f, 8f), new Vector3(0.044f, 0.024f, 0.044f), cyanCapMat, layer);

            // Mushroom 2 (medium right, muted red cap)
            AddPart(root, "Stem_2", PartShape.TaperedNeck, new Vector3(0.022f, -0.022f, -0.010f), new Vector3(0f, 0f, -12f), new Vector3(0.010f, 0.024f, 0.010f), stemMat, layer);
            AddPart(root, "Cap_2", PartShape.Sphere, new Vector3(0.026f, 0.004f, -0.010f), new Vector3(0f, 0f, -12f), new Vector3(0.036f, 0.020f, 0.036f), violetCapMat, layer);

            // Mushroom 3 (small front, muted amber cap)
            AddPart(root, "Stem_3", PartShape.TaperedNeck, new Vector3(0.002f, -0.030f, -0.022f), new Vector3(-10f, 0f, 4f), new Vector3(0.009f, 0.018f, 0.009f), stemMat, layer);
            AddPart(root, "Cap_3", PartShape.Sphere, new Vector3(0.002f, -0.010f, -0.025f), new Vector3(-10f, 0f, 4f), new Vector3(0.030f, 0.017f, 0.030f), cyanCapMat, layer);

            // Outer tinted glass jar + charcoal screw lid
            AddPart(root, "JarBody", PartShape.Cylinder, new Vector3(0f, -0.004f, 0f), Vector3.zero, new Vector3(0.104f, 0.072f, 0.104f), glassMat, layer);
            AddPart(root, "JarLid", PartShape.Cylinder, new Vector3(0f, 0.074f, 0f), Vector3.zero, new Vector3(0.098f, 0.012f, 0.098f), lidMat, layer);
        }

        // 7. elixir: round-bottom alchemical glass flask (smooth bulb, muted amber liquid with steady warm core, tapered neck, cork stopper)
        private void BuildElixirFlask(Transform root, int layer)
        {
            Material glassMat = CreateMaterial("Elixir_Glass", new Color(0.561f, 0.639f, 0.690f, 0.34f), 0.05f, 0.96f, true, Color.black);   // slate #8FA3B0 glass
            Material liquidMat = CreateMaterial("Elixir_Liquid", new Color(0.788f, 0.635f, 0.227f, 1f), 0.0f, 0.85f, false, new Color(0.64f, 0.53f, 0.32f, 1f)); // muted amber + steady warm
            Material brassCollarMat = CreateMaterial("Elixir_Brass", new Color(0.788f, 0.635f, 0.227f, 1f), 0.86f, 0.72f, false, Color.black); // muted amber #C9A23A
            Material corkMat = CreateMaterial("Elixir_Cork", new Color(0.306f, 0.247f, 0.200f, 1f), 0.0f, 0.18f, false, Color.black);        // dark brown #4E3F33

            // Warm liquid spherical core
            AddPart(root, "LiquidBulb", PartShape.Sphere, new Vector3(0f, -0.032f, 0f), Vector3.zero, new Vector3(0.094f, 0.090f, 0.094f), liquidMat, layer);

            // Round-bottom glass outer bulb
            AddPart(root, "GlassBulb", PartShape.Sphere, new Vector3(0f, -0.028f, 0f), Vector3.zero, new Vector3(0.110f, 0.106f, 0.110f), glassMat, layer);

            // Slender tapered glass neck + flared lip + muted amber collar
            AddPart(root, "GlassNeck", PartShape.TaperedNeck, new Vector3(0f, 0.052f, 0f), Vector3.zero, new Vector3(0.030f, 0.044f, 0.030f), glassMat, layer);
            AddPart(root, "BrassCollar", PartShape.Cylinder, new Vector3(0f, 0.022f, 0f), Vector3.zero, new Vector3(0.038f, 0.007f, 0.038f), brassCollarMat, layer);
            AddPart(root, "GlassLip", PartShape.Cylinder, new Vector3(0f, 0.096f, 0f), Vector3.zero, new Vector3(0.038f, 0.006f, 0.038f), glassMat, layer);

            // Cork stopper
            AddPart(root, "Cork", PartShape.TaperedNeck, new Vector3(0f, 0.108f, 0f), Vector3.zero, new Vector3(0.025f, 0.015f, 0.025f), corkMat, layer);
        }

        // 8. blocks: wrapped wholesale brick (beveled cream wrap block, muted amber tape bands, muted red stamp seal)
        private void BuildWholesaleBrick(Transform root, int layer)
        {
            Material wrapMat = CreateMaterial("Blocks_Wrap", new Color(0.894f, 0.847f, 0.745f, 1f), 0.0f, 0.30f, false, Color.black);   // cream #E4D8BE
            Material tapeMat = CreateMaterial("Blocks_GoldTape", new Color(0.788f, 0.635f, 0.227f, 1f), 0.35f, 0.72f, false, Color.black); // muted amber #C9A23A
            Material stampMat = CreateMaterial("Blocks_CrimsonSeal", new Color(0.651f, 0.314f, 0.247f, 1f), 0.10f, 0.48f, false, new Color(0.30f, 0.14f, 0.11f, 1f)); // muted red #A6503F

            Transform brickPivot = CreateSubPivot(root, "BrickPivot", Vector3.zero, new Vector3(14f, 12f, -4f), layer);

            // Compact beveled cream wrapped rectangular brick
            AddPart(brickPivot, "BrickBody", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.145f, 0.072f, 0.095f), wrapMat, layer);

            // Crossed muted amber packing tape bands
            AddPart(brickPivot, "TapeLengthwise", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.148f, 0.075f, 0.022f), tapeMat, layer);
            AddPart(brickPivot, "TapeCrosswise", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.024f, 0.075f, 0.098f), tapeMat, layer);

            // Muted red stamp seal centered flush on top face (smooth cylinder)
            AddPart(brickPivot, "CrimsonSeal", PartShape.Cylinder, new Vector3(0f, 0.039f, 0f), Vector3.zero, new Vector3(0.034f, 0.003f, 0.034f), stampMat, layer);
        }

        // 9. Default fallback: matte contraband parcel (beveled dark brown parcel, muted amber straps, steady warm clasp)
        private void BuildContrabandParcel(Transform root, int layer)
        {
            Material parcelMat = CreateMaterial("Parcel_Body", new Color(0.306f, 0.247f, 0.200f, 1f), 0.12f, 0.36f, false, Color.black);   // dark brown #4E3F33
            Material goldBandMat = CreateMaterial("Parcel_GoldBand", new Color(0.788f, 0.635f, 0.227f, 1f), 0.80f, 0.76f, false, Color.black); // muted amber #C9A23A
            Material amberSealMat = CreateMaterial("Parcel_AmberSeal", new Color(0.788f, 0.635f, 0.227f, 1f), 0.20f, 0.85f, false, new Color(0.55f, 0.45f, 0.27f, 1f)); // warm #F0C878

            Transform parcelPivot = CreateSubPivot(root, "ParcelPivot", Vector3.zero, new Vector3(12f, 10f, 0f), layer);

            // Matte beveled dark parcel box
            AddPart(parcelPivot, "ParcelBody", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.125f, 0.088f, 0.092f), parcelMat, layer);

            // Crossed muted amber straps
            AddPart(parcelPivot, "StrapX", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.129f, 0.092f, 0.016f), goldBandMat, layer);
            AddPart(parcelPivot, "StrapZ", PartShape.Box, Vector3.zero, Vector3.zero, new Vector3(0.016f, 0.092f, 0.096f), goldBandMat, layer);

            // Steady warm amber clasp/seal flush on top
            AddPart(parcelPivot, "AmberClasp", PartShape.Box, new Vector3(0f, 0.048f, 0f), Vector3.zero, new Vector3(0.030f, 0.008f, 0.030f), amberSealMat, layer);
        }

        // ------------------------------------------------------------------ high-poly part & URP material helpers

        private enum PartShape
        {
            Box = 0,              // TownMeshKit.BeveledBox (unit cube, chamfered edges)
            Sphere = 1,           // TownMeshKit.SmoothSphere (unit diameter)
            Cylinder = 2,         // TownMeshKit.SmoothCylinder (unit height x unit diameter; old Unity cylinder scale y is doubled)
            TaperedNeck = 3,      // TownMeshKit.TaperedCylinder topScale 0.78 (necks, stems, corks)
            TaperedShoulder = 4   // TownMeshKit.TaperedCylinder topScale 0.62 (jar shoulders, mouthpieces)
        }

        private static Transform CreateSubPivot(Transform parent, string pivotName, Vector3 localPos, Vector3 localEuler, int layer)
        {
            GameObject go = new GameObject(pivotName);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static GameObject AddPart(
            Transform parent,
            string partName,
            PartShape shape,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale,
            Material material,
            int layer)
        {
            // Clean high-poly geometry from the shared TownMeshKit (no colliders, no primitives).
            // Scale conversion: Unity's cylinder primitive was 2 units tall x 1 unit dia; TownMeshKit
            // SmoothCylinder / TaperedCylinder are unit height x unit dia, so the Y scale is doubled.
            Mesh mesh;
            Vector3 scale = localScale;
            switch (shape)
            {
                case PartShape.Sphere: mesh = TownMeshKit.SmoothSphere(24, 14); break;
                case PartShape.Cylinder:
                    mesh = TownMeshKit.SmoothCylinder(24);
                    scale = new Vector3(localScale.x, localScale.y * 2f, localScale.z);
                    break;
                case PartShape.TaperedNeck:
                    mesh = TownMeshKit.TaperedCylinder(20, 0.78f);
                    scale = new Vector3(localScale.x, localScale.y * 2f, localScale.z);
                    break;
                case PartShape.TaperedShoulder:
                    mesh = TownMeshKit.TaperedCylinder(20, 0.62f);
                    scale = new Vector3(localScale.x, localScale.y * 2f, localScale.z);
                    break;
                default: mesh = TownMeshKit.BeveledBox(0.08f); break;
            }

            GameObject go = TownMeshKit.MeshObject(partName, mesh, material, parent);
            if (go == null) return null;

            go.layer = layer;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = scale;

            // Zero colliders on held viewmodel props (TownMeshKit.MeshObject creates none) and no shadows.
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (material != null) mr.sharedMaterial = material;
            }

            return go;
        }

        private Material CreateMaterial(
            string matName,
            Color baseColor,
            float metallic,
            float smoothness,
            bool transparent,
            Color emissionColor)
        {
            Shader shader = null;
            try { shader = Shader.Find("Universal Render Pipeline/Lit"); } catch (Exception) { shader = null; }
            if (shader == null) { try { shader = Shader.Find("Standard"); } catch (Exception) { shader = null; } }
            if (shader == null) { try { shader = Shader.Find("Sprites/Default"); } catch (Exception) { shader = null; } }
            if (shader == null) return null;

            Material mat = new Material(shader);
            mat.name = "HeldItem_" + matName;

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (emissionColor.r > 0.001f || emissionColor.g > 0.001f || emissionColor.b > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            }

            if (transparent)
            {
                MakeTransparent(mat);
            }

            _createdMaterials.Add(mat);
            return mat;
        }

        private static void MakeTransparent(Material mat)
        {
            try
            {
                if (!mat.HasProperty("_Surface")) return;
                mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", 5f);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", 10f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = 3000;
            }
            catch (Exception)
            {
                // Keep opaque fallback if shader lacks URP surface properties.
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            Transform t = go.transform;
            int childCount = t.childCount;
            for (int i = 0; i < childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }
    }
}
