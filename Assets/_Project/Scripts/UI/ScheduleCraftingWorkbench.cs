using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Schedule I-style 3-stage crafting &amp; mixing workbench:
    ///   PHASE 1 — PREPARE : pick any catalog product (Bourbon, Heartland Green, Vape Pods,
    ///                       Pack Bundles, Elixir, Pressed Blocks, etc.) and load up to 3 mix-in
    ///                       ingredients in exact order with live MixCalculator price / reaction /
    ///                       mutation preview.
    ///   PHASE 2 — MAKE    : product-specific tactile preparation mini-step:
    ///                       * Hold-Fill (Bourbon distill, Vape syringe fill, Elixir boil, Block press):
    ///                         hold [Space / LMB] to fill into the green target band without overfilling.
    ///                       * Precision-Sort (Weed trim &amp; cure, Pack heat-seal):
    ///                         3 quick rounds hitting the lit slot [1..4] or clicking it.
    ///   PHASE 3 — MIX     : Schedule I Mixer sweet-spot timing bar ([Space / LMB] on the gold
    ///                       perfect band) combining Make + Mix scores into final Core quality,
    ///                       then stamping &amp; adding the finished product to carried inventory via
    ///                       GameManager.AddBottle / AddProductUnits.
    ///
    /// Implements IScreen at UILayer.LiveOverlay so UIScreenStack automatically frees the cursor
    /// and blocks world look/move/interact while the workbench is open. Auto-bootstraps on City_*
    /// scenes; opened by MixStation (Alley Still), PlacedFurnitureInteractable (Brewers / Grow Pots /
    /// Chem Stations / Brick Presses), or pressing [K] when idle.
    /// </summary>
    public sealed class ScheduleCraftingWorkbench : MonoBehaviour, IScreen
    {
        private enum Stage
        {
            Prepare = 0,
            Make = 1,
            Mix = 2,
            Result = 3
        }

        private enum MakeMode
        {
            HoldFill = 0,
            PrecisionSort = 1
        }

        private sealed class ProductRecipeSteps
        {
            public string prepareLabel;
            public string makeLabel;
            public string makeVerb;
            public string mixLabel;
            public MakeMode makeMode;
            public int outputUnits;
        }

        public const string ScreenIdValue = "crafting_workbench";

        public static ScheduleCraftingWorkbench Instance { get; private set; }

        // IScreen
        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return 18; } }

        private bool _isOpen;
        private Stage _stage = Stage.Prepare;
        private string _selectedProductId = "bourbon";
        private readonly List<string> _selectedIngredients = new List<string>();
        private readonly List<string> _consumedIngredients = new List<string>();

        // Make phase state
        private MakeMode _makeMode = MakeMode.HoldFill;
        private float _fill01;
        private bool _fillHeld;
        private bool _fillStarted;
        private float _fillZoneMin = 0.60f;
        private float _fillZoneMax = 0.82f;
        private float _makeScore01 = 0.85f;
        private string _makeRating = "";

        // Precision-Sort sub-state (3 rounds of 4 slots)
        private int _sortRound;
        private int _sortHits;
        private int _sortActiveSlot;
        private float _sortTimer;

        // Mix phase state (oscillating sweet-spot needle)
        private float _needle01;
        private float _needleDir = 1f;
        private float _needleSpeed = 1.25f;
        private float _perfectHalf = 0.11f;
        private float _goodHalf = 0.28f;

        // Result state
        private string _resultHeadline = "";
        private string _resultDetail = "";
        private Color _resultColor = Color.white;
        private string _statusError = "";
        private int _openedFrame = -1;

        // IMGUI textures & styles
        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerBoldStyle;
        private GUIStyle _buttonStyle;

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
            GameObject go = new GameObject("ScheduleCraftingWorkbench");
            go.AddComponent<ScheduleCraftingWorkbench>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnEnable()
        {
            UIScreenStack.Register(this);
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            Close(true);
            UIScreenStack.Unregister(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleStateReplaced()
        {
            Close(false);
        }

        // ------------------------------------------------------------------ Public Open / Close

        /// <summary>Opens the Prepare-Make-Mix workbench, optionally pre-selecting a product id.</summary>
        public bool OpenForProduct(string productId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return false;
            if (UIScreenRules.FrontMenuActive) return false;
            if (Underlord.Gameplay.MinigameDirector.IsActive) return false;

            if (!string.IsNullOrEmpty(productId) && gm.Catalog.FindProduct(productId) != null)
            {
                _selectedProductId = productId;
            }
            else if (gm.Catalog.FindProduct(_selectedProductId) == null && gm.Catalog.products != null && gm.Catalog.products.Count > 0)
            {
                _selectedProductId = gm.Catalog.products[0].id;
            }

            _selectedIngredients.Clear();
            _consumedIngredients.Clear();
            _stage = Stage.Prepare;
            _statusError = "";
            _isOpen = true;
            _openedFrame = Time.frameCount;
            UIScreenStack.Sync(this);
            return true;
        }

        public void Close(bool refundConsumed = true)
        {
            if (refundConsumed && _consumedIngredients.Count > 0)
            {
                RefundConsumedIngredients();
            }
            if (!_isOpen) return;
            _isOpen = false;
            _stage = Stage.Prepare;
            _fillHeld = false;
            UIScreenStack.Sync(this);
        }

        // ------------------------------------------------------------------ Update & Input

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_isOpen)
            {
                if (Input.GetKeyDown(KeyCode.K)
                    && UIScreenStack.CurrentLayer == UILayer.WorldHud
                    && !UIScreenStack.ClosedThisFrame
                    && !Underlord.Gameplay.MinigameDirector.IsActive)
                {
                    OpenForProduct(_selectedProductId);
                }
                return;
            }

            if (Time.frameCount == _openedFrame) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close(true);
                return;
            }

            float udt = Mathf.Min(0.05f, Time.unscaledDeltaTime);

            switch (_stage)
            {
                case Stage.Prepare:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    {
                        BeginMakePhase();
                    }
                    break;

                case Stage.Make:
                    UpdateMakePhase(udt);
                    break;

                case Stage.Mix:
                    UpdateMixPhase(udt);
                    break;

                case Stage.Result:
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    {
                        _selectedIngredients.Clear();
                        _consumedIngredients.Clear();
                        _statusError = "";
                        _stage = Stage.Prepare;
                    }
                    break;
            }
#endif
        }

        private void BeginMakePhase()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null) return;
            ProductData prod = gm.Catalog.FindProduct(_selectedProductId);
            if (prod == null) { _statusError = "Select a valid product first."; return; }

            // Atomically consume selected mix-in ingredients (refunded if player presses Esc).
            _consumedIngredients.Clear();
            for (int i = 0; i < _selectedIngredients.Count; i++)
            {
                string ingId = _selectedIngredients[i];
                if (!gm.TryConsumeIngredient(ingId, 1))
                {
                    RefundConsumedIngredients();
                    _statusError = "Not enough '" + ingId + "' in stock.";
                    return;
                }
                _consumedIngredients.Add(ingId);
            }

            ProductRecipeSteps steps = StepsFor(_selectedProductId);
            _makeMode = steps.makeMode;
            _statusError = "";
            _makeScore01 = 0.8f;
            _makeRating = "";

            if (_makeMode == MakeMode.HoldFill)
            {
                _fill01 = 0f;
                _fillHeld = false;
                _fillStarted = false;
                _fillZoneMin = 0.60f;
                _fillZoneMax = 0.84f;
            }
            else
            {
                _sortRound = 0;
                _sortHits = 0;
                _sortActiveSlot = UnityEngine.Random.Range(0, 4);
                _sortTimer = 1.65f;
            }

            _stage = Stage.Make;
        }

        private void UpdateMakePhase(float udt)
        {
            if (_makeMode == MakeMode.HoldFill)
            {
                bool pressDown = Input.GetKeyDown(KeyCode.Space);
                bool held = Input.GetKey(KeyCode.Space);
                bool released = Input.GetKeyUp(KeyCode.Space);

                if (pressDown) { _fillHeld = true; _fillStarted = true; }
                if (!held && _fillHeld && !released) released = true;

                if (_fillHeld && held)
                {
                    _fill01 += 0.56f * udt;
                    if (_fill01 >= 1.0f)
                    {
                        _fill01 = 1.0f;
                        _fillHeld = false;
                        FinishHoldFill();
                    }
                }
                else if (released && _fillStarted)
                {
                    _fillHeld = false;
                    FinishHoldFill();
                }
            }
            else
            {
                _sortTimer -= udt;
                int picked = -1;
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) picked = 0;
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) picked = 1;
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) picked = 2;
                else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) picked = 3;

                if (picked >= 0)
                {
                    ResolveSortPick(picked);
                }
                else if (_sortTimer <= 0f)
                {
                    ResolveSortPick(-1);
                }
            }
        }

        private void FinishHoldFill()
        {
            float center = (_fillZoneMin + _fillZoneMax) * 0.5f;
            float half = (_fillZoneMax - _fillZoneMin) * 0.5f;
            float dist = Mathf.Abs(_fill01 - center);

            if (dist <= half * 0.45f)
            {
                _makeScore01 = 1.0f;
                _makeRating = "PERFECT PREP";
            }
            else if (_fill01 >= _fillZoneMin && _fill01 <= _fillZoneMax)
            {
                _makeScore01 = 0.82f;
                _makeRating = "CLEAN PREP";
            }
            else if (_fill01 > _fillZoneMax)
            {
                _makeScore01 = 0.35f;
                _makeRating = "OVERFILLED";
            }
            else
            {
                _makeScore01 = 0.45f;
                _makeRating = "UNDERFILLED";
            }
            BeginMixPhase();
        }

        private void ResolveSortPick(int slot)
        {
            if (slot == _sortActiveSlot) _sortHits++;
            _sortRound++;
            if (_sortRound >= 3)
            {
                _makeScore01 = _sortHits / 3f;
                _makeRating = _sortHits == 3 ? "PERFECT PREP" : (_sortHits == 2 ? "CLEAN PREP" : "ROUGH PREP");
                BeginMixPhase();
                return;
            }
            int next = UnityEngine.Random.Range(0, 4);
            if (next == _sortActiveSlot) next = (next + 1) % 4;
            _sortActiveSlot = next;
            _sortTimer = 1.50f;
        }

        private void BeginMixPhase()
        {
            _needle01 = 0.04f;
            _needleDir = 1f;
            _needleSpeed = 1.15f + _consumedIngredients.Count * 0.14f;
            _stage = Stage.Mix;
        }

        private void UpdateMixPhase(float udt)
        {
            _needle01 += _needleDir * _needleSpeed * udt;
            if (_needle01 >= 1f) { _needle01 = 1f; _needleDir = -1f; }
            else if (_needle01 <= 0f) { _needle01 = 0f; _needleDir = 1f; }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                LockMixAndCraft();
            }
        }

        private void LockMixAndCraft()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null || gm.Config == null)
            {
                Close(true);
                return;
            }

            float dist = Mathf.Abs(_needle01 - 0.5f);
            float mixScore01 = dist <= _perfectHalf ? 1.0f : (dist <= _goodHalf ? 0.65f : 0.15f);
            float combined = Mathf.Clamp01(_makeScore01 * 0.45f + mixScore01 * 0.55f);

            ProductData prod = gm.Catalog.FindProduct(_selectedProductId);
            BalanceConfig cfg = gm.Config;
            float quality;
            string tierWord;
            if (prod != null && prod.harvestQuality)
            {
                quality = Mathf.Lerp(0.80f, cfg.shakeQualityHigh > 0f ? cfg.shakeQualityHigh : 1.20f, combined);
                tierWord = combined >= 0.85f ? "TOP-SHELF" : (combined >= 0.52f ? "SOLID BATCH" : "ROUGH BATCH");
            }
            else
            {
                if (combined >= 0.82f) { quality = cfg.shakeQualityHigh; tierWord = "PERFECT BLEND (x1.2)"; }
                else if (combined >= 0.48f) { quality = cfg.shakeQualityStandard; tierWord = "GOOD BLEND (x1.0)"; }
                else { quality = cfg.shakeQualityLow; tierWord = "ROUGH BLEND (x0.8)"; }
            }

            ProductRecipeSteps steps = StepsFor(_selectedProductId);
            int units = Mathf.Max(1, steps.outputUnits);
            List<string> ings = new List<string>(_consumedIngredients);

            CoreResult res = gm.AddProductUnits(_selectedProductId, quality, ings, units);

            if (!res.success)
            {
                RefundConsumedIngredients();
                _resultHeadline = "INVENTORY FULL";
                _resultDetail = res.error + " — ingredients refunded. Store items in a shelf/locker first.";
                _resultColor = new Color(1f, 0.44f, 0.38f, 1f);
            }
            else
            {
                _consumedIngredients.Clear(); // committed!
                MixedBatch batch = new MixedBatch(_selectedProductId, ings, quality);
                MixResult eval = MixCalculator.EvaluateAtTick(batch, cfg, gm.Catalog, gm.State.tickIndex);
                string prodName = prod != null && !string.IsNullOrEmpty(prod.displayName) ? prod.displayName : _selectedProductId;
                string eff = !string.IsNullOrEmpty(eval.dominantEffectId) ? " · Effect: " + eval.dominantEffectId : "";
                string bonus = eval.orderBonusValue != 0 ? " · Reaction " + (eval.orderBonusValue > 0 ? "+" : "") + "$" + eval.orderBonusValue : "";
                _resultHeadline = tierWord;
                _resultDetail = "+" + units + "x " + prodName + " · Street Value: $" + eval.price + "/unit" + eff + bonus
                    + "\nMake: " + _makeRating + "   |   Added to your Hotbar!";
                _resultColor = combined >= 0.82f
                    ? new Color(0.45f, 0.96f, 0.58f, 1f)
                    : (combined >= 0.48f ? new Color(1f, 0.84f, 0.42f, 1f) : new Color(1f, 0.54f, 0.44f, 1f));
            }

            _stage = Stage.Result;
        }

        private void RefundConsumedIngredients()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.State != null)
            {
                for (int i = 0; i < _consumedIngredients.Count; i++)
                    gm.AddIngredient(_consumedIngredients[i], 1);
            }
            _consumedIngredients.Clear();
        }

        // ------------------------------------------------------------------ IMGUI Rendering

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
                _titleStyle.normal.textColor = new Color(1f, 0.84f, 0.44f, 1f);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
                _headerStyle.normal.textColor = new Color(0.96f, 0.93f, 0.88f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
                _bodyStyle.normal.textColor = new Color(0.86f, 0.84f, 0.80f, 1f);
            }
            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
                _smallStyle.normal.textColor = new Color(0.72f, 0.72f, 0.70f, 1f);
            }
            if (_centerBoldStyle == null)
            {
                _centerBoldStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _centerBoldStyle.normal.textColor = Color.white;
            }
            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
                _buttonStyle.normal.textColor = Color.white;
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private void OnGUI()
        {
            if (!_isOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null || gm.Config == null) return;
            EnsureStyles();

            // Dimmer backdrop
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.03f, 0.04f, 0.74f));

            float pw = Mathf.Min(900f, Screen.width - 48f);
            float ph = Mathf.Min(590f, Screen.height - 48f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Main dark amber-trimmed card
            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), new Color(0.92f, 0.72f, 0.30f, 0.85f));
            DrawRect(new Rect(px, py, pw, ph), new Color(0.08f, 0.07f, 0.06f, 0.97f));

            // Header bar + 3-Step Pipeline Pills (1. PREPARE -> 2. MAKE -> 3. MIX)
            GUI.Label(new Rect(px + 20f, py + 14f, 440f, 30f), "CRAFTING & MIXING BENCH", _titleStyle);
            if (GUI.Button(new Rect(px + pw - 96f, py + 14f, 78f, 28f), "[Esc] Close", _buttonStyle))
            {
                Close(true);
                return;
            }

            DrawStepPill(new Rect(px + 20f, py + 50f, (pw - 60f) / 3f, 30f), "1. PREPARE", _stage == Stage.Prepare, _stage > Stage.Prepare);
            DrawStepPill(new Rect(px + 30f + (pw - 60f) / 3f, py + 50f, (pw - 60f) / 3f, 30f), "2. MAKE", _stage == Stage.Make, _stage > Stage.Make);
            DrawStepPill(new Rect(px + 40f + 2f * (pw - 60f) / 3f, py + 50f, (pw - 60f) / 3f, 30f), "3. MIX", _stage == Stage.Mix, _stage == Stage.Result);

            Rect body = new Rect(px + 20f, py + 94f, pw - 40f, ph - 114f);

            switch (_stage)
            {
                case Stage.Prepare: DrawPrepareUI(body, gm); break;
                case Stage.Make: DrawMakeUI(body); break;
                case Stage.Mix: DrawMixUI(body); break;
                case Stage.Result: DrawResultUI(body); break;
            }
        }

        private void DrawStepPill(Rect r, string label, bool active, bool done)
        {
            Color bg = active
                ? new Color(0.92f, 0.68f, 0.24f, 0.95f)
                : (done ? new Color(0.22f, 0.62f, 0.36f, 0.88f) : new Color(0.16f, 0.14f, 0.13f, 0.90f));
            DrawRect(r, bg);
            GUIStyle st = new GUIStyle(_headerStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            st.normal.textColor = active ? new Color(0.06f, 0.05f, 0.04f, 1f) : Color.white;
            GUI.Label(r, done ? "✓ " + label : label, st);
        }

        private void DrawPrepareUI(Rect area, GameManager gm)
        {
            float leftW = area.width * 0.48f;
            float rightX = area.x + leftW + 16f;
            float rightW = area.width - leftW - 16f;

            // Left column: Product selector
            GUI.Label(new Rect(area.x, area.y, leftW, 24f), "STEP A · CHOOSE PRODUCT", _headerStyle);
            List<ProductData> products = gm.Catalog.products ?? new List<ProductData>();
            float rowY = area.y + 28f;
            int shown = 0;
            for (int i = 0; i < products.Count && shown < 7; i++)
            {
                ProductData p = products[i];
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                bool sel = string.Equals(p.id, _selectedProductId, StringComparison.Ordinal);
                ProductRecipeSteps st = StepsFor(p.id);
                Rect row = new Rect(area.x, rowY, leftW, 44f);
                DrawRect(row, sel ? new Color(0.32f, 0.24f, 0.12f, 0.96f) : new Color(0.14f, 0.12f, 0.11f, 0.92f));
                if (sel) DrawRect(new Rect(row.x, row.y, 4f, row.height), new Color(1f, 0.80f, 0.32f, 1f));

                if (GUI.Button(row, "", GUIStyle.none))
                {
                    _selectedProductId = p.id;
                    _selectedIngredients.Clear();
                    _statusError = "";
                }

                string nameLine = (string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName) + "   ($" + p.baseValue + " base · +" + st.outputUnits + "x)";
                GUI.Label(new Rect(row.x + 12f, row.y + 4f, row.width - 20f, 20f), nameLine, _headerStyle);
                GUI.Label(new Rect(row.x + 12f, row.y + 23f, row.width - 20f, 18f), st.prepareLabel + " → " + st.makeLabel + " → " + st.mixLabel, _smallStyle);
                rowY += 48f;
                shown++;
            }

            // Right column: Mix-in ingredients (order matters!)
            GUI.Label(new Rect(rightX, area.y, rightW, 24f), "STEP B · ADD MIX-INS IN ORDER (0–3)", _headerStyle);

            // Order slot strip
            string orderText = "Order: ";
            if (_selectedIngredients.Count == 0) orderText += "(Plain base — click any stocked mix-in below)";
            else
            {
                for (int i = 0; i < _selectedIngredients.Count; i++)
                {
                    if (i > 0) orderText += "  →  ";
                    orderText += "[" + (i + 1) + "] " + _selectedIngredients[i];
                }
            }
            DrawRect(new Rect(rightX, area.y + 28f, rightW, 30f), new Color(0.14f, 0.12f, 0.10f, 0.95f));
            GUI.Label(new Rect(rightX + 10f, area.y + 34f, rightW - 86f, 22f), orderText, _smallStyle);
            if (_selectedIngredients.Count > 0 && GUI.Button(new Rect(rightX + rightW - 72f, area.y + 30f, 68f, 26f), "Clear", _buttonStyle))
            {
                _selectedIngredients.Clear();
            }

            // Stocked ingredients grid
            List<IngredientData> ings = gm.Catalog.ingredients ?? new List<IngredientData>();
            int maxIng = Mathf.Min(3, gm.Config.maxIngredientsPerBottle > 0 ? gm.Config.maxIngredientsPerBottle : 3);
            float iy = area.y + 66f;
            int col = 0;
            float cellW = (rightW - 8f) * 0.5f;
            int renderedIng = 0;
            for (int i = 0; i < ings.Count && renderedIng < 10; i++)
            {
                IngredientData ing = ings[i];
                if (ing == null || string.IsNullOrEmpty(ing.id)) continue;
                int owned = gm.GetIngredientCount(ing.id);
                int alreadyUsed = CountInList(_selectedIngredients, ing.id);
                int avail = owned - alreadyUsed;

                Rect cell = new Rect(rightX + col * (cellW + 8f), iy, cellW, 42f);
                DrawRect(cell, avail > 0 ? new Color(0.15f, 0.14f, 0.12f, 0.95f) : new Color(0.10f, 0.09f, 0.09f, 0.65f));
                string label = (string.IsNullOrEmpty(ing.displayName) ? ing.id : ing.displayName) + "  (x" + Mathf.Max(0, avail) + ")";
                GUI.Label(new Rect(cell.x + 8f, cell.y + 4f, cell.width - 14f, 18f), label, _bodyStyle);
                GUI.Label(new Rect(cell.x + 8f, cell.y + 22f, cell.width - 14f, 16f), "+$" + ing.valueAdd + " · " + (ing.effectId ?? "base"), _smallStyle);

                if (avail > 0 && _selectedIngredients.Count < maxIng && GUI.Button(cell, "", GUIStyle.none))
                {
                    _selectedIngredients.Add(ing.id);
                    _statusError = "";
                }

                col++;
                if (col >= 2) { col = 0; iy += 46f; }
                renderedIng++;
            }

            // Live MixCalculator Preview Card
            float previewY = area.y + area.height - 118f;
            DrawRect(new Rect(rightX, previewY, rightW, 64f), new Color(0.13f, 0.17f, 0.14f, 0.94f));
            MixedBatch previewBatch = new MixedBatch(_selectedProductId, new List<string>(_selectedIngredients), gm.Config.shakeQualityStandard);
            MixResult eval = MixCalculator.EvaluateAtTick(previewBatch, gm.Config, gm.Catalog, gm.State.tickIndex);
            string effName = !string.IsNullOrEmpty(eval.dominantEffectId) ? eval.dominantEffectId : "None";
            string reactStr = eval.orderBonusValue != 0 ? "  ·  Reaction " + (eval.orderBonusValue > 0 ? "+" : "") + "$" + eval.orderBonusValue : "";
            GUI.Label(new Rect(rightX + 12f, previewY + 8f, rightW - 24f, 22f),
                "LIVE RECIPE PREVIEW · Est. Street Value: $" + eval.price + "/unit" + reactStr, _headerStyle);
            GUI.Label(new Rect(rightX + 12f, previewY + 32f, rightW - 24f, 24f),
                "Dominant Effect: " + effName + "   ·   Buy more mix-ins at the Hardware Store", _smallStyle);

            if (!string.IsNullOrEmpty(_statusError))
            {
                GUIStyle err = new GUIStyle(_bodyStyle);
                err.normal.textColor = new Color(1f, 0.44f, 0.38f, 1f);
                GUI.Label(new Rect(area.x, area.y + area.height - 44f, leftW, 24f), _statusError, err);
            }

            // Big Start Make Phase button
            Rect startBtn = new Rect(rightX, area.y + area.height - 44f, rightW, 40f);
            DrawRect(startBtn, new Color(0.24f, 0.68f, 0.38f, 0.95f));
            if (GUI.Button(startBtn, "[SPACE / ENTER] START MAKE PHASE  →", _centerBoldStyle))
            {
                BeginMakePhase();
            }
        }

        private void DrawMakeUI(Rect area)
        {
            ProductRecipeSteps steps = StepsFor(_selectedProductId);
            GUI.Label(new Rect(area.x, area.y + 12f, area.width, 28f), "PHASE 2 · " + steps.makeLabel.ToUpperInvariant(), _titleStyle);
            GUI.Label(new Rect(area.x, area.y + 44f, area.width, 24f), steps.makeVerb, _bodyStyle);

            if (_makeMode == MakeMode.HoldFill)
            {
                Rect track = new Rect(area.x + 40f, area.y + 140f, area.width - 80f, 54f);
                DrawRect(track, new Color(0.14f, 0.12f, 0.11f, 1f));

                // Target green band
                Rect zone = new Rect(track.x + track.width * _fillZoneMin, track.y, track.width * (_fillZoneMax - _fillZoneMin), track.height);
                DrawRect(zone, new Color(0.24f, 0.72f, 0.42f, 0.50f));

                // Live fill
                Color fillCol = (_fill01 > _fillZoneMax)
                    ? new Color(0.92f, 0.28f, 0.24f, 0.90f)
                    : new Color(0.96f, 0.76f, 0.28f, 0.90f);
                DrawRect(new Rect(track.x, track.y + 6f, track.width * Mathf.Clamp01(_fill01), track.height - 12f), fillCol);

                GUI.Label(new Rect(area.x, area.y + 215f, area.width, 32f),
                    "HOLD [SPACE] TO FILL · RELEASE INSIDE THE GREEN ZONE (" + Mathf.RoundToInt(_fill01 * 100f) + "%)", _centerBoldStyle);

                // Also allow mouse hold button
                Rect holdBtn = new Rect(area.x + area.width * 0.5f - 140f, area.y + 270f, 280f, 48f);
                DrawRect(holdBtn, _fillHeld ? new Color(0.96f, 0.74f, 0.24f, 0.95f) : new Color(0.24f, 0.22f, 0.20f, 0.95f));
                if (GUI.RepeatButton(holdBtn, _fillHeld ? "POURING..." : "OR HOLD CLICK HERE", _centerBoldStyle))
                {
                    _fillHeld = true;
                    _fillStarted = true;
                    _fill01 = Mathf.Min(1f, _fill01 + 0.56f * Time.unscaledDeltaTime);
                    if (_fill01 >= 1f) { _fillHeld = false; FinishHoldFill(); }
                }
            }
            else
            {
                GUI.Label(new Rect(area.x, area.y + 92f, area.width, 28f),
                    "ROUND " + (_sortRound + 1) + " / 3   ·   TAP THE LIT SLOT [1–4] OR CLICK IT!", _centerBoldStyle);

                float slotW = 130f;
                float gap = 24f;
                float totalW = 4f * slotW + 3f * gap;
                float startX = area.x + (area.width - totalW) * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    bool lit = i == _sortActiveSlot;
                    Rect sr = new Rect(startX + i * (slotW + gap), area.y + 150f, slotW, 110f);
                    DrawRect(sr, lit ? new Color(0.96f, 0.74f, 0.24f, 0.98f) : new Color(0.16f, 0.14f, 0.13f, 0.95f));
                    if (GUI.Button(sr, "[" + (i + 1) + "]", _centerBoldStyle))
                    {
                        ResolveSortPick(i);
                    }
                }
            }
        }

        private void DrawMixUI(Rect area)
        {
            ProductRecipeSteps steps = StepsFor(_selectedProductId);
            GUI.Label(new Rect(area.x, area.y + 12f, area.width, 28f), "PHASE 3 · " + steps.mixLabel.ToUpperInvariant(), _titleStyle);
            GUI.Label(new Rect(area.x, area.y + 44f, area.width, 24f),
                "Make Result: " + _makeRating + "   ·   Press [SPACE] or click MIX NOW when the needle hits the gold sweet spot!", _bodyStyle);

            Rect track = new Rect(area.x + 40f, area.y + 145f, area.width - 80f, 58f);
            // Miss base (red-tinted dark)
            DrawRect(track, new Color(0.45f, 0.15f, 0.14f, 0.95f));
            // Good band (cream)
            DrawRect(new Rect(track.x + track.width * (0.5f - _goodHalf), track.y, track.width * (_goodHalf * 2f), track.height),
                new Color(0.84f, 0.76f, 0.56f, 0.85f));
            // Perfect band (gold-green)
            DrawRect(new Rect(track.x + track.width * (0.5f - _perfectHalf), track.y, track.width * (_perfectHalf * 2f), track.height),
                new Color(0.28f, 0.84f, 0.46f, 0.95f));
            // Moving needle
            float nx = track.x + track.width * _needle01 - 4f;
            DrawRect(new Rect(nx, track.y - 8f, 8f, track.height + 16f), Color.white);

            Rect lockBtn = new Rect(area.x + area.width * 0.5f - 150f, area.y + 245f, 300f, 52f);
            DrawRect(lockBtn, new Color(0.94f, 0.72f, 0.26f, 0.96f));
            if (GUI.Button(lockBtn, "[SPACE] LOCK MIX NOW!", _centerBoldStyle))
            {
                LockMixAndCraft();
            }
        }

        private void DrawResultUI(Rect area)
        {
            GUIStyle big = new GUIStyle(_centerBoldStyle) { fontSize = 30 };
            big.normal.textColor = _resultColor;
            GUI.Label(new Rect(area.x, area.y + 75f, area.width, 44f), _resultHeadline, big);

            GUIStyle det = new GUIStyle(_centerBoldStyle) { fontSize = 16, fontStyle = FontStyle.Normal, wordWrap = true };
            det.normal.textColor = new Color(0.94f, 0.92f, 0.88f, 1f);
            GUI.Label(new Rect(area.x + 40f, area.y + 135f, area.width - 80f, 80f), _resultDetail, det);

            Rect againBtn = new Rect(area.x + area.width * 0.5f - 230f, area.y + 255f, 215f, 48f);
            DrawRect(againBtn, new Color(0.24f, 0.68f, 0.38f, 0.95f));
            if (GUI.Button(againBtn, "[SPACE] Craft Another", _centerBoldStyle))
            {
                _selectedIngredients.Clear();
                _consumedIngredients.Clear();
                _statusError = "";
                _stage = Stage.Prepare;
            }

            Rect closeBtn = new Rect(area.x + area.width * 0.5f + 15f, area.y + 255f, 215f, 48f);
            DrawRect(closeBtn, new Color(0.24f, 0.22f, 0.20f, 0.95f));
            if (GUI.Button(closeBtn, "[Esc] Done", _centerBoldStyle))
            {
                Close(false);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private static int CountInList(List<string> list, string id)
        {
            int n = 0;
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(list[i], id, StringComparison.Ordinal)) n++;
            return n;
        }

        private static ProductRecipeSteps StepsFor(string productId)
        {
            string id = (productId ?? "").ToLowerInvariant();
            if (id.Contains("herb") || id.Contains("bud") || id.Contains("green"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Trim & Cure",
                    makeLabel = "Grind & Pack",
                    makeVerb = "Hit the lit trim stations [1–4] to manicure & jar your buds cleanly.",
                    mixLabel = "Terpene Infuse",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2
                };
            }
            if (id.Contains("pack"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Sort Sleeves",
                    makeLabel = "Heat-Seal Press",
                    makeVerb = "Tap the lit crimper slots [1–4] to seal each foil pack cleanly.",
                    mixLabel = "Holo Stamp",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2
                };
            }
            if (id.Contains("pod") || id.Contains("vape"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Coil & Tank",
                    makeLabel = "Syringe Fill",
                    makeVerb = "Hold [Space] to fill the vape pod into the green fill line without overflowing.",
                    mixLabel = "Flavor Steep",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2
                };
            }
            if (id.Contains("elixir"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Flask & Base",
                    makeLabel = "Distill & Boil",
                    makeVerb = "Hold [Space] to bring the condenser flask into the green temperature band.",
                    mixLabel = "Catalyst Stir",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2
                };
            }
            if (id.Contains("block"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Load Mold",
                    makeLabel = "Hydraulic Press",
                    makeVerb = "Hold [Space] to compress the mold into the green pressure zone.",
                    mixLabel = "Cut & Stamp",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2
                };
            }
            if (id.Contains("part"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Jack & Loosen",
                    makeLabel = "Torch & Strip",
                    makeVerb = "Hold [Space] to torch the bolts cleanly inside the green heat zone.",
                    mixLabel = "Polish & Fence",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2
                };
            }
            if (id.Contains("cap") || id.Contains("shroom"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Sterilize Jar",
                    makeLabel = "Mist & Fruit",
                    makeVerb = "Tap the lit fruiting trays [1–4] to mist & harvest your caps cleanly.",
                    mixLabel = "Dry & Infuse",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2
                };
            }
            // Default: Bourbon / Spirits
            return new ProductRecipeSteps
            {
                prepareLabel = "Mash & Base",
                makeLabel = "Still Pour",
                makeVerb = "Hold [Space] to pour from the copper still into the green fill band.",
                mixLabel = "Barrel Mix",
                makeMode = MakeMode.HoldFill,
                outputUnits = 1
            };
        }
    }
}
