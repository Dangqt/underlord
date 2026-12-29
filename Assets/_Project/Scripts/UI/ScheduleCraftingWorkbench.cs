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
    ///                       Pack Bundles, Engine Parts, Caps, Elixir, Pressed Blocks) and load
    ///                       up to 3 mix-in ingredients in exact order with live MixCalculator
    ///                       price / reaction / mutation preview.
    ///   PHASE 2 — MAKE    : custom, product-specific visual minigame drawn in IMGUI for each
    ///                       of the 8 products (Copper Still &amp; Whiskey Glass Pour, Bud Trimming
    ///                       Tray, Foil Booster Heat-Sealer, E-Liquid Syringe &amp; Vape Pod Tank,
    ///                       Acetylene Torch &amp; Engine Bolt Gauge, Bioluminescent Mycology
    ///                       Fruiting Tray, Graduated Lab Condenser Flask, Heavy Hydraulic
    ///                       Brick Press).
    ///   PHASE 3 — MIX     : product-specific mixer apparatus + sweet-spot timing bar
    ///                       ([Space / LMB] on the target band) combining Make + Mix scores into
    ///                       final Core quality, then stamping &amp; adding the finished product
    ///                       to carried inventory via GameManager.AddProductUnits.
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

        private enum ProductTheme
        {
            Bourbon = 0,
            Herb = 1,
            Packs = 2,
            Pods = 3,
            Parts = 4,
            Caps = 5,
            Elixir = 6,
            Blocks = 7
        }

        private sealed class ProductRecipeSteps
        {
            public ProductTheme theme;
            public string prepareLabel;
            public string makeLabel;
            public string makeVerb;
            public string mixLabel;
            public string mixActionLabel;
            public MakeMode makeMode;
            public int outputUnits;
            public Color accentColor;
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
        private bool _mouseHoldActive;
        private bool _fillStarted;
        private float _fillZoneMin = 0.60f;
        private float _fillZoneMax = 0.84f;
        private float _makeScore01 = 0.85f;
        private string _makeRating = "";

        // Precision-Sort sub-state (3 rounds of 4 slots)
        private int _sortRound;
        private int _sortHits;
        private int _sortActiveSlot;
        private float _sortTimer;
        private float _sortTimerMax = 1.65f;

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

        // IMGUI textures & cached styles
        private Texture2D _whiteTex;
        private Texture2D _circleTex;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _centerBoldStyle;
        private GUIStyle _centerSmallStyle;
        private GUIStyle _centerTinyStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _pillStyle;
        private GUIStyle _errorStyle;
        private GUIStyle _resultBigStyle;
        private GUIStyle _resultDetailStyle;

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
            if (_circleTex != null) Destroy(_circleTex);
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
            _mouseHoldActive = false;
            _fillHeld = false;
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
            _mouseHoldActive = false;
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
                _mouseHoldActive = false;
                _fillStarted = false;
                _fillZoneMin = 0.60f;
                _fillZoneMax = 0.84f;
            }
            else
            {
                _sortRound = 0;
                _sortHits = 0;
                _sortActiveSlot = UnityEngine.Random.Range(0, 4);
                _sortTimerMax = 1.65f;
                _sortTimer = _sortTimerMax;
            }

            _stage = Stage.Make;
        }

        private void UpdateMakePhase(float udt)
        {
            if (_makeMode == MakeMode.HoldFill)
            {
                if (_mouseHoldActive && !Input.GetMouseButton(0))
                {
                    _mouseHoldActive = false;
                }

                bool keyDown = Input.GetKeyDown(KeyCode.Space);
                bool held = Input.GetKey(KeyCode.Space) || _mouseHoldActive;

                if (keyDown || _mouseHoldActive)
                {
                    _fillHeld = true;
                    _fillStarted = true;
                }

                if (_fillHeld && held)
                {
                    _fill01 += 0.56f * udt;
                    if (_fill01 >= 1.0f)
                    {
                        _fill01 = 1.0f;
                        _fillHeld = false;
                        _mouseHoldActive = false;
                        FinishHoldFill();
                    }
                }
                else if (!held && _fillStarted)
                {
                    _fillHeld = false;
                    _mouseHoldActive = false;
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
            _sortTimerMax = 1.50f;
            _sortTimer = _sortTimerMax;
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

        // ------------------------------------------------------------------ IMGUI Rendering Helpers

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_circleTex == null)
            {
                const int sz = 32;
                _circleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float c = (sz - 1) * 0.5f;
                float r = c - 0.5f;
                for (int y = 0; y < sz; y++)
                {
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = x - c;
                        float dy = y - c;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(r - d + 0.8f);
                        _circleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _circleTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
                _titleStyle.normal.textColor = new Color(1f, 0.84f, 0.44f, 1f);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
                _headerStyle.normal.textColor = new Color(0.96f, 0.93f, 0.88f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
                _bodyStyle.normal.textColor = new Color(0.86f, 0.84f, 0.80f, 1f);
            }
            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
                _smallStyle.normal.textColor = new Color(0.72f, 0.72f, 0.70f, 1f);
            }
            if (_centerBoldStyle == null)
            {
                _centerBoldStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _centerBoldStyle.normal.textColor = Color.white;
            }
            if (_centerSmallStyle == null)
            {
                _centerSmallStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _centerSmallStyle.normal.textColor = Color.white;
            }
            if (_centerTinyStyle == null)
            {
                _centerTinyStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _centerTinyStyle.normal.textColor = new Color(0.90f, 0.90f, 0.92f, 0.95f);
            }
            if (_buttonStyle == null)
            {
                _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };
                _buttonStyle.normal.textColor = Color.white;
            }
            if (_pillStyle == null)
            {
                _pillStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
            if (_errorStyle == null)
            {
                _errorStyle = new GUIStyle(_bodyStyle);
                _errorStyle.normal.textColor = new Color(1f, 0.44f, 0.38f, 1f);
            }
            if (_resultBigStyle == null)
            {
                _resultBigStyle = new GUIStyle(_centerBoldStyle) { fontSize = 30 };
            }
            if (_resultDetailStyle == null)
            {
                _resultDetailStyle = new GUIStyle(_centerBoldStyle) { fontSize = 16, fontStyle = FontStyle.Normal, wordWrap = true };
                _resultDetailStyle.normal.textColor = new Color(0.94f, 0.92f, 0.88f, 1f);
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private void DrawOutline(Rect r, Color c, float t = 2f)
        {
            DrawRect(new Rect(r.x, r.y, r.width, t), c);
            DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
            DrawRect(new Rect(r.x, r.y, t, r.height), c);
            DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        private void DrawCircle(float cx, float cy, float radius, Color c)
        {
            if (radius <= 0f) return;
            GUI.color = c;
            GUI.DrawTexture(new Rect(cx - radius, cy - radius, radius * 2f, radius * 2f), _circleTex);
            GUI.color = Color.white;
        }

        private void DrawVGrad(Rect r, Color top, Color bottom, int steps = 10)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float sh = r.height / steps;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                DrawRect(new Rect(r.x, r.y + i * sh, r.width, sh + 0.5f), Color.Lerp(top, bottom, t));
            }
        }

        private void DrawHGrad(Rect r, Color left, Color right, int steps = 12)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            float sw = r.width / steps;
            for (int i = 0; i < steps; i++)
            {
                float t = (i + 0.5f) / steps;
                DrawRect(new Rect(r.x + i * sw, r.y, sw + 0.5f, r.height), Color.Lerp(left, right, t));
            }
        }

        private void DrawColoredLabel(Rect r, string text, GUIStyle baseStyle, Color color)
        {
            Color prev = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(r, text, baseStyle);
            GUI.contentColor = prev;
        }

        private void OnGUI()
        {
            if (!_isOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null || gm.Config == null) return;
            EnsureStyles();

            ProductRecipeSteps activeSteps = StepsFor(_selectedProductId);

            // Dimmer backdrop
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.03f, 0.04f, 0.76f));

            float pw = Mathf.Min(920f, Screen.width - 40f);
            float ph = Mathf.Min(610f, Screen.height - 40f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Main dark card with product-accented trim
            Color trim = _stage == Stage.Prepare ? new Color(0.92f, 0.72f, 0.30f, 0.85f) : activeSteps.accentColor;
            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), trim);
            DrawRect(new Rect(px, py, pw, ph), new Color(0.07f, 0.07f, 0.08f, 0.97f));

            // Header bar + 3-Step Pipeline Pills (1. PREPARE -> 2. MAKE -> 3. MIX)
            GUI.Label(new Rect(px + 20f, py + 12f, 480f, 30f), "CRAFTING & MIXING BENCH", _titleStyle);
            if (GUI.Button(new Rect(px + pw - 96f, py + 12f, 78f, 28f), "[Esc] Close", _buttonStyle))
            {
                Close(true);
                return;
            }

            float pillW = (pw - 60f) / 3f;
            DrawStepPill(new Rect(px + 20f, py + 48f, pillW, 28f), "1. PREPARE", _stage == Stage.Prepare, _stage > Stage.Prepare, trim);
            DrawStepPill(new Rect(px + 30f + pillW, py + 48f, pillW, 28f), "2. MAKE", _stage == Stage.Make, _stage > Stage.Make, trim);
            DrawStepPill(new Rect(px + 40f + 2f * pillW, py + 48f, pillW, 28f), "3. MIX", _stage == Stage.Mix, _stage == Stage.Result, trim);

            Rect body = new Rect(px + 20f, py + 86f, pw - 40f, ph - 104f);

            switch (_stage)
            {
                case Stage.Prepare: DrawPrepareUI(body, gm); break;
                case Stage.Make: DrawMakeUI(body, activeSteps); break;
                case Stage.Mix: DrawMixUI(body, activeSteps); break;
                case Stage.Result: DrawResultUI(body); break;
            }
        }

        private void DrawStepPill(Rect r, string label, bool active, bool done, Color accent)
        {
            Color bg = active
                ? accent
                : (done ? new Color(0.22f, 0.62f, 0.36f, 0.88f) : new Color(0.15f, 0.14f, 0.14f, 0.90f));
            DrawRect(r, bg);
            _pillStyle.normal.textColor = active ? new Color(0.05f, 0.05f, 0.06f, 1f) : Color.white;
            GUI.Label(r, done ? "✓ " + label : label, _pillStyle);
        }

        // ------------------------------------------------------------------ PHASE 1: PREPARE

        private void DrawPrepareUI(Rect area, GameManager gm)
        {
            float leftW = area.width * 0.48f;
            float rightX = area.x + leftW + 16f;
            float rightW = area.width - leftW - 16f;

            // Left column: Product selector (show all 8 products)
            GUI.Label(new Rect(area.x, area.y, leftW, 22f), "STEP A · CHOOSE PRODUCT", _headerStyle);
            List<ProductData> products = gm.Catalog.products ?? new List<ProductData>();
            float rowY = area.y + 26f;
            int shown = 0;
            for (int i = 0; i < products.Count && shown < 8; i++)
            {
                ProductData p = products[i];
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                bool sel = string.Equals(p.id, _selectedProductId, StringComparison.Ordinal);
                ProductRecipeSteps st = StepsFor(p.id);
                Rect row = new Rect(area.x, rowY, leftW, 40f);
                DrawRect(row, sel ? new Color(0.22f, 0.20f, 0.16f, 0.96f) : new Color(0.13f, 0.12f, 0.12f, 0.92f));
                DrawRect(new Rect(row.x, row.y, sel ? 5f : 3f, row.height), sel ? st.accentColor : new Color(st.accentColor.r, st.accentColor.g, st.accentColor.b, 0.45f));

                if (GUI.Button(row, "", GUIStyle.none))
                {
                    _selectedProductId = p.id;
                    _selectedIngredients.Clear();
                    _statusError = "";
                }

                string nameLine = (string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName) + "   ($" + p.baseValue + " base · +" + st.outputUnits + "x)";
                GUI.Label(new Rect(row.x + 12f, row.y + 2f, row.width - 18f, 19f), nameLine, _headerStyle);
                GUI.Label(new Rect(row.x + 12f, row.y + 21f, row.width - 18f, 17f), st.prepareLabel + " → " + st.makeLabel + " → " + st.mixLabel, _smallStyle);
                rowY += 43f;
                shown++;
            }

            // Right column: Mix-in ingredients (order matters!)
            GUI.Label(new Rect(rightX, area.y, rightW, 22f), "STEP B · ADD MIX-INS IN ORDER (0–3)", _headerStyle);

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
            DrawRect(new Rect(rightX, area.y + 26f, rightW, 28f), new Color(0.14f, 0.13f, 0.12f, 0.95f));
            GUI.Label(new Rect(rightX + 10f, area.y + 32f, rightW - 86f, 20f), orderText, _smallStyle);
            if (_selectedIngredients.Count > 0 && GUI.Button(new Rect(rightX + rightW - 72f, area.y + 28f, 68f, 24f), "Clear", _buttonStyle))
            {
                _selectedIngredients.Clear();
            }

            // Stocked ingredients grid
            List<IngredientData> ings = gm.Catalog.ingredients ?? new List<IngredientData>();
            int maxIng = Mathf.Min(3, gm.Config.maxIngredientsPerBottle > 0 ? gm.Config.maxIngredientsPerBottle : 3);
            float iy = area.y + 62f;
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
                DrawRect(cell, avail > 0 ? new Color(0.15f, 0.14f, 0.13f, 0.95f) : new Color(0.10f, 0.09f, 0.09f, 0.65f));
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
            float previewY = area.y + area.height - 114f;
            DrawRect(new Rect(rightX, previewY, rightW, 62f), new Color(0.12f, 0.16f, 0.14f, 0.94f));
            MixedBatch previewBatch = new MixedBatch(_selectedProductId, new List<string>(_selectedIngredients), gm.Config.shakeQualityStandard);
            MixResult eval = MixCalculator.EvaluateAtTick(previewBatch, gm.Config, gm.Catalog, gm.State.tickIndex);
            string effName = !string.IsNullOrEmpty(eval.dominantEffectId) ? eval.dominantEffectId : "None";
            string reactStr = eval.orderBonusValue != 0 ? "  ·  Reaction " + (eval.orderBonusValue > 0 ? "+" : "") + "$" + eval.orderBonusValue : "";
            GUI.Label(new Rect(rightX + 12f, previewY + 8f, rightW - 24f, 22f),
                "LIVE RECIPE PREVIEW · Est. Street Value: $" + eval.price + "/unit" + reactStr, _headerStyle);
            GUI.Label(new Rect(rightX + 12f, previewY + 32f, rightW - 24f, 22f),
                "Dominant Effect: " + effName + "   ·   Buy more mix-ins at the Hardware Store", _smallStyle);

            if (!string.IsNullOrEmpty(_statusError))
            {
                GUI.Label(new Rect(area.x, area.y + area.height - 42f, leftW, 24f), _statusError, _errorStyle);
            }

            // Big Start Make Phase button
            Rect startBtn = new Rect(rightX, area.y + area.height - 42f, rightW, 40f);
            DrawRect(startBtn, new Color(0.24f, 0.68f, 0.38f, 0.95f));
            if (GUI.Button(startBtn, "[SPACE / ENTER] START MAKE PHASE  →", _centerBoldStyle))
            {
                BeginMakePhase();
            }
        }

        // ------------------------------------------------------------------ PHASE 2: MAKE (8 CUSTOM MINIGAMES)

        private void DrawMakeUI(Rect area, ProductRecipeSteps steps)
        {
            DrawColoredLabel(new Rect(area.x, area.y + 4f, area.width, 28f),
                "PHASE 2 · " + steps.makeLabel.ToUpperInvariant(), _titleStyle, steps.accentColor);
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f), steps.makeVerb, _bodyStyle);

            Rect stage = new Rect(area.x, area.y + 62f, area.width, area.height - 122f);
            DrawRect(stage, new Color(0.05f, 0.05f, 0.06f, 0.95f));
            DrawOutline(stage, new Color(steps.accentColor.r, steps.accentColor.g, steps.accentColor.b, 0.45f), 2f);

            switch (steps.theme)
            {
                case ProductTheme.Bourbon: DrawMakeBourbon(stage); break;
                case ProductTheme.Herb: DrawMakeHerb(stage); break;
                case ProductTheme.Packs: DrawMakePacks(stage); break;
                case ProductTheme.Pods: DrawMakePods(stage); break;
                case ProductTheme.Parts: DrawMakeParts(stage); break;
                case ProductTheme.Caps: DrawMakeCaps(stage); break;
                case ProductTheme.Elixir: DrawMakeElixir(stage); break;
                case ProductTheme.Blocks: DrawMakeBlocks(stage); break;
            }

            // Bottom hold control bar for HoldFill modes
            if (_makeMode == MakeMode.HoldFill)
            {
                DrawHoldFillControls(new Rect(area.x, area.yMax - 52f, area.width, 48f), steps);
            }
            else
            {
                Rect footer = new Rect(area.x, area.yMax - 48f, area.width, 42f);
                DrawRect(footer, new Color(0.11f, 0.11f, 0.12f, 0.92f));
                string statusTxt = "ROUND " + (_sortRound + 1) + " / 3   ·   HITS: " + _sortHits
                    + "   ·   PRESS [1] [2] [3] [4] OR CLICK THE GLOWING SLOT";
                GUI.Label(footer, statusTxt, _centerSmallStyle);
            }
        }

        private void DrawHoldFillControls(Rect bar, ProductRecipeSteps steps)
        {
            string activeVerb;
            string idleVerb;
            switch (steps.theme)
            {
                case ProductTheme.Bourbon: activeVerb = "POURING BOURBON..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD TO POUR"; break;
                case ProductTheme.Pods: activeVerb = "INJECTING E-LIQUID..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD TO FILL POD"; break;
                case ProductTheme.Parts: activeVerb = "TORCHING BOLTS..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD TO HEAT"; break;
                case ProductTheme.Elixir: activeVerb = "BOILING REAGENT..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD TO DISTILL"; break;
                case ProductTheme.Blocks: activeVerb = "COMPRESSING RAM..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD TO PRESS"; break;
                default: activeVerb = "HOLDING..."; idleVerb = "HOLD [SPACE] OR CLICK-HOLD"; break;
            }

            bool inZone = _fill01 >= _fillZoneMin && _fill01 <= _fillZoneMax;
            bool over = _fill01 > _fillZoneMax;
            Color btnCol = _fillHeld
                ? (over ? new Color(0.88f, 0.24f, 0.22f, 0.96f) : (inZone ? new Color(0.24f, 0.80f, 0.44f, 0.96f) : steps.accentColor))
                : new Color(0.18f, 0.17f, 0.18f, 0.96f);

            Rect btn = new Rect(bar.x + bar.width * 0.5f - 210f, bar.y + 2f, 420f, 44f);
            DrawRect(btn, btnCol);
            DrawOutline(btn, inZone ? new Color(0.35f, 1f, 0.55f, 1f) : steps.accentColor, 2f);

            Event e = Event.current;
            if (e != null && btn.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    _mouseHoldActive = true;
                    _fillHeld = true;
                    _fillStarted = true;
                    e.Use();
                }
            }

            string pct = " (" + Mathf.RoundToInt(_fill01 * 100f) + "%)";
            Color txtCol = (_fillHeld && !over) ? new Color(0.05f, 0.05f, 0.06f, 1f) : Color.white;
            DrawColoredLabel(btn, (_fillHeld ? activeVerb : idleVerb) + pct, _centerBoldStyle, txtCol);
        }

        // ---- 1. BOURBON: Copper Still & Whiskey Glass Pour ----
        private void DrawMakeBourbon(Rect stage)
        {
            float t = Time.unscaledTime;
            // Warm cellar wood backdrop
            DrawVGrad(stage, new Color(0.11f, 0.07f, 0.04f, 1f), new Color(0.06f, 0.04f, 0.02f, 1f), 8);
            // Bar counter shelf at bottom
            float counterY = stage.yMax - 42f;
            DrawRect(new Rect(stage.x, counterY, stage.width, 42f), new Color(0.22f, 0.13f, 0.07f, 1f));
            DrawRect(new Rect(stage.x, counterY, stage.width, 4f), new Color(0.45f, 0.28f, 0.14f, 1f));

            // Left: Copper Alembic Still
            float stillX = stage.x + 80f;
            float stillBaseY = counterY;
            Color copperDark = new Color(0.55f, 0.26f, 0.12f, 1f);
            Color copperBright = new Color(0.88f, 0.50f, 0.24f, 1f);
            // Pot belly
            DrawHGrad(new Rect(stillX, stillBaseY - 125f, 130f, 125f), copperDark, copperBright, 10);
            DrawRect(new Rect(stillX + 18f, stillBaseY - 165f, 94f, 42f), copperBright);
            // Rivet band
            DrawRect(new Rect(stillX, stillBaseY - 68f, 130f, 8f), new Color(0.35f, 0.16f, 0.07f, 1f));
            for (int r = 0; r < 5; r++) DrawCircle(stillX + 15f + r * 25f, stillBaseY - 64f, 3f, new Color(1f, 0.78f, 0.45f, 1f));
            // Swan neck pipe arching over to glass center
            float glassCx = stage.x + stage.width * 0.50f;
            DrawRect(new Rect(stillX + 52f, stillBaseY - 235f, 22f, 72f), copperBright);
            DrawRect(new Rect(stillX + 52f, stillBaseY - 235f, glassCx - (stillX + 52f) + 8f, 18f), copperBright);
            DrawRect(new Rect(glassCx - 8f, stillBaseY - 235f, 16f, 46f), copperDark);
            // Brass tap valve
            DrawRect(new Rect(glassCx - 16f, stillBaseY - 196f, 32f, 10f), new Color(0.95f, 0.76f, 0.28f, 1f));
            DrawColoredLabel(new Rect(stillX, stillBaseY - 110f, 130f, 26f), "COPPER STILL", _centerTinyStyle, new Color(1f, 0.88f, 0.70f, 0.9f));

            // Center: Drawn Whiskey Rocks Glass
            float gw = 148f;
            float gh = 178f;
            float gx = glassCx - gw * 0.5f;
            float gy = counterY - gh;
            Rect glassInner = new Rect(gx + 8f, gy + 10f, gw - 16f, gh - 28f);

            // Glass back tint
            DrawRect(new Rect(gx, gy, gw, gh), new Color(0.75f, 0.82f, 0.90f, 0.14f));
            // Heavy crystal bottom base
            DrawRect(new Rect(gx + 4f, gy + gh - 18f, gw - 8f, 16f), new Color(0.82f, 0.88f, 0.95f, 0.32f));

            // Vertical amber liquid rising from bottom
            float liqH = glassInner.height * Mathf.Clamp01(_fill01);
            if (liqH > 1f)
            {
                Rect liq = new Rect(glassInner.x, glassInner.yMax - liqH, glassInner.width, liqH);
                Color topCol = _fill01 > _fillZoneMax ? new Color(0.95f, 0.30f, 0.18f, 0.92f) : new Color(0.96f, 0.66f, 0.18f, 0.92f);
                Color botCol = _fill01 > _fillZoneMax ? new Color(0.55f, 0.10f, 0.08f, 0.95f) : new Color(0.52f, 0.22f, 0.05f, 0.96f);
                DrawVGrad(liq, topCol, botCol, 10);

                // Foam & meniscus collar
                DrawRect(new Rect(liq.x, liq.y, liq.width, 5f), new Color(1f, 0.92f, 0.72f, 0.88f));
                for (int b = 0; b < 6; b++)
                {
                    float bx = liq.x + 12f + b * ((liq.width - 24f) / 5f);
                    float by = liq.y + 3f + Mathf.Sin(t * 6f + b) * 1.5f;
                    DrawCircle(bx, by, 4f, new Color(1f, 0.94f, 0.78f, 0.65f));
                }

                // Floating ice cubes
                float iceY = Mathf.Max(liq.y + 8f, glassInner.yMax - 40f);
                DrawRect(new Rect(liq.x + 18f, iceY, 32f, 28f), new Color(0.92f, 0.96f, 1f, 0.36f));
                DrawOutline(new Rect(liq.x + 18f, iceY, 32f, 28f), new Color(1f, 1f, 1f, 0.50f), 1.5f);
                DrawRect(new Rect(liq.x + 68f, iceY - 6f, 34f, 30f), new Color(0.92f, 0.96f, 1f, 0.32f));
                DrawOutline(new Rect(liq.x + 68f, iceY - 6f, 34f, 30f), new Color(1f, 1f, 1f, 0.45f), 1.5f);
            }

            // Pouring stream from spout while held
            if (_fillHeld)
            {
                float streamTop = stillBaseY - 189f;
                float streamBot = glassInner.yMax - liqH;
                float wobble = Mathf.Sin(t * 28f) * 1.5f;
                DrawRect(new Rect(glassCx - 4f + wobble, streamTop, 8f, Mathf.Max(6f, streamBot - streamTop)),
                    new Color(0.98f, 0.72f, 0.22f, 0.92f));
                DrawCircle(glassCx + wobble, streamBot, 7f, new Color(1f, 0.88f, 0.52f, 0.75f));
            }

            // Green fill target band across the glass
            float zoneBotY = glassInner.yMax - glassInner.height * _fillZoneMin;
            float zoneTopY = glassInner.yMax - glassInner.height * _fillZoneMax;
            Rect zoneRect = new Rect(gx - 6f, zoneTopY, gw + 12f, zoneBotY - zoneTopY);
            DrawRect(zoneRect, new Color(0.20f, 0.82f, 0.42f, 0.26f));
            DrawOutline(zoneRect, new Color(0.32f, 0.96f, 0.54f, 0.95f), 2f);

            // Glass rim, walls & specular glare
            DrawOutline(new Rect(gx, gy, gw, gh), new Color(0.88f, 0.93f, 0.98f, 0.72f), 3f);
            DrawRect(new Rect(gx + 10f, gy + 10f, 6f, gh - 34f), new Color(1f, 1f, 1f, 0.22f));

            // Right: Pour target & proof readout
            float infoX = gx + gw + 28f;
            DrawColoredLabel(new Rect(infoX, zoneTopY - 4f, 180f, 22f), "◄ IDEAL POUR BAND", _headerStyle, new Color(0.36f, 0.96f, 0.56f, 1f));
            DrawRect(new Rect(infoX, gy + 95f, 175f, 68f), new Color(0.10f, 0.08f, 0.06f, 0.90f));
            DrawOutline(new Rect(infoX, gy + 95f, 175f, 68f), new Color(0.86f, 0.58f, 0.24f, 0.75f), 1.5f);
            string pourState = _fill01 > _fillZoneMax ? "OVERFLOW!" : (_fill01 >= _fillZoneMin ? "SWEET SPOT" : "FILLING");
            Color stateCol = _fill01 > _fillZoneMax ? new Color(1f, 0.36f, 0.32f, 1f) : (_fill01 >= _fillZoneMin ? new Color(0.36f, 0.96f, 0.56f, 1f) : new Color(1f, 0.80f, 0.36f, 1f));
            DrawColoredLabel(new Rect(infoX, gy + 102f, 175f, 24f), pourState, _centerBoldStyle, stateCol);
            GUI.Label(new Rect(infoX, gy + 130f, 175f, 24f), "LEVEL: " + Mathf.RoundToInt(_fill01 * 100f) + "%  ·  90 PROOF", _centerTinyStyle);
        }

        // ---- 2. HERB: Bud Trimming Tray ----
        private void DrawMakeHerb(Rect stage)
        {
            float t = Time.unscaledTime;
            // Dark anodized trimming tray surface
            DrawVGrad(stage, new Color(0.06f, 0.11f, 0.07f, 1f), new Color(0.04f, 0.07f, 0.05f, 1f), 8);
            // Subtle kief-screen mesh lines
            for (float my = stage.y + 52f; my < stage.yMax - 12f; my += 18f)
                DrawRect(new Rect(stage.x + 12f, my, stage.width - 24f, 1f), new Color(0.25f, 0.55f, 0.30f, 0.10f));

            DrawSortHeaderBar(stage, "TRIM TRAY · MANICURE THE GLOWING BUD", new Color(0.34f, 0.88f, 0.42f, 1f));

            float cardW = 166f;
            float cardH = 210f;
            float gap = 22f;
            float startX = stage.x + (stage.width - (4f * cardW + 3f * gap)) * 0.5f;
            float cardY = stage.y + 68f;

            for (int i = 0; i < 4; i++)
            {
                bool lit = i == _sortActiveSlot;
                Rect card = new Rect(startX + i * (cardW + gap), cardY, cardW, cardH);
                float pulse = lit ? (0.78f + 0.22f * Mathf.Sin(t * 10f)) : 0.35f;

                DrawRect(card, lit ? new Color(0.11f, 0.24f, 0.13f, 0.98f) : new Color(0.08f, 0.11f, 0.09f, 0.94f));
                DrawOutline(card, lit ? new Color(0.38f, 1f, 0.48f, pulse) : new Color(0.22f, 0.36f, 0.24f, 0.65f), lit ? 3f : 1.5f);

                // Lush cannabis bud silhouette built from organic overlapping circles
                float cx = card.x + card.width * 0.5f;
                float cy = card.y + 96f;
                Color deepLeaf = lit ? new Color(0.12f, 0.48f, 0.18f, 1f) : new Color(0.10f, 0.26f, 0.13f, 0.9f);
                Color midLeaf = lit ? new Color(0.22f, 0.68f, 0.28f, 1f) : new Color(0.15f, 0.36f, 0.18f, 0.9f);
                Color brightTip = lit ? new Color(0.46f, 0.92f, 0.42f, 1f) : new Color(0.22f, 0.46f, 0.24f, 0.85f);

                // Outer sugar-leaf trim tabs
                DrawRect(new Rect(cx - 46f, cy - 8f, 22f, 8f), deepLeaf);
                DrawRect(new Rect(cx + 24f, cy - 8f, 22f, 8f), deepLeaf);
                DrawRect(new Rect(cx - 40f, cy + 14f, 20f, 7f), deepLeaf);
                DrawRect(new Rect(cx + 20f, cy + 14f, 20f, 7f), deepLeaf);

                // Stem
                DrawRect(new Rect(cx - 4f, cy + 32f, 8f, 24f), new Color(0.32f, 0.42f, 0.20f, 1f));

                // Bud cola lobes
                DrawCircle(cx, cy + 16f, 28f, deepLeaf);
                DrawCircle(cx - 18f, cy + 6f, 20f, midLeaf);
                DrawCircle(cx + 18f, cy + 6f, 20f, midLeaf);
                DrawCircle(cx, cy - 6f, 25f, midLeaf);
                DrawCircle(cx - 12f, cy - 18f, 16f, brightTip);
                DrawCircle(cx + 12f, cy - 18f, 16f, brightTip);
                DrawCircle(cx, cy - 30f, 14f, brightTip);

                // Orange pistils & frosty trichome glints
                Color pistil = lit ? new Color(0.96f, 0.56f, 0.18f, 0.95f) : new Color(0.60f, 0.36f, 0.14f, 0.6f);
                DrawRect(new Rect(cx - 16f, cy - 10f, 8f, 2.5f), pistil);
                DrawRect(new Rect(cx + 8f, cy + 4f, 8f, 2.5f), pistil);
                DrawRect(new Rect(cx - 4f, cy - 26f, 7f, 2.5f), pistil);
                if (lit)
                {
                    DrawCircle(cx - 8f, cy - 16f, 2.5f, new Color(0.95f, 1f, 0.95f, 0.9f));
                    DrawCircle(cx + 10f, cy - 6f, 2.5f, new Color(0.95f, 1f, 0.95f, 0.9f));
                    DrawCircle(cx + 2f, cy + 10f, 2.5f, new Color(0.95f, 1f, 0.95f, 0.9f));

                    // Drawn trimming shears highlight in top-right of active card
                    float sx = card.xMax - 30f;
                    float sy = card.y + 24f;
                    DrawCircle(sx - 6f, sy + 6f, 7f, new Color(0.85f, 0.92f, 0.96f, 0.9f));
                    DrawCircle(sx + 6f, sy + 6f, 7f, new Color(0.85f, 0.92f, 0.96f, 0.9f));
                    DrawRect(new Rect(sx - 12f, sy - 10f, 24f, 5f), new Color(0.92f, 0.96f, 1f, 0.95f));
                }

                // Bottom key badge
                Rect badge = new Rect(card.x + 12f, card.yMax - 36f, card.width - 24f, 26f);
                DrawRect(badge, lit ? new Color(0.30f, 0.88f, 0.42f, 0.96f) : new Color(0.14f, 0.18f, 0.15f, 0.90f));
                DrawColoredLabel(badge, lit ? "TRIM [" + (i + 1) + "]" : "[" + (i + 1) + "]", _centerSmallStyle,
                    lit ? new Color(0.04f, 0.08f, 0.05f, 1f) : new Color(0.65f, 0.72f, 0.66f, 1f));

                if (GUI.Button(card, "", GUIStyle.none))
                {
                    ResolveSortPick(i);
                }
            }
        }

        // ---- 3. PACKS: Foil Booster Heat-Sealer ----
        private void DrawMakePacks(Rect stage)
        {
            float t = Time.unscaledTime;
            DrawVGrad(stage, new Color(0.06f, 0.08f, 0.12f, 1f), new Color(0.04f, 0.05f, 0.08f, 1f), 8);

            DrawSortHeaderBar(stage, "FOIL HEAT-SEALER · CRIMP THE GLOWING SLEEVE", new Color(0.28f, 0.88f, 0.96f, 1f));

            // Top metallic heat-sealer rail
            DrawRect(new Rect(stage.x + 40f, stage.y + 58f, stage.width - 80f, 10f), new Color(0.28f, 0.32f, 0.38f, 1f));

            float cardW = 166f;
            float cardH = 210f;
            float gap = 22f;
            float startX = stage.x + (stage.width - (4f * cardW + 3f * gap)) * 0.5f;
            float cardY = stage.y + 72f;

            for (int i = 0; i < 4; i++)
            {
                bool lit = i == _sortActiveSlot;
                Rect card = new Rect(startX + i * (cardW + gap), cardY, cardW, cardH);

                DrawRect(card, lit ? new Color(0.10f, 0.14f, 0.20f, 0.96f) : new Color(0.08f, 0.09f, 0.12f, 0.92f));
                DrawOutline(card, lit ? new Color(1f, 0.84f, 0.30f, 0.95f) : new Color(0.24f, 0.30f, 0.38f, 0.60f), lit ? 3f : 1.5f);

                // Foil booster pack sleeve inside card
                Rect pack = new Rect(card.x + 28f, card.y + 22f, card.width - 56f, 140f);
                Color holoA = lit ? new Color(0.96f, 0.78f, 0.24f, 0.95f) : new Color(0.32f, 0.34f, 0.40f, 0.85f);
                Color holoB = lit ? new Color(0.20f, 0.88f, 0.96f, 0.95f) : new Color(0.20f, 0.28f, 0.36f, 0.85f);
                DrawVGrad(pack, holoA, holoB, 10);

                // Animated holographic shimmer bar sliding vertically
                float shimY = pack.y + ((t * 70f + i * 31f) % (pack.height - 16f));
                DrawRect(new Rect(pack.x, shimY, pack.width, 14f), new Color(1f, 1f, 1f, lit ? 0.38f : 0.12f));

                // Top & bottom foil crimp-seal ridges
                for (float rx = pack.x + 3f; rx < pack.xMax - 4f; rx += 7f)
                {
                    DrawRect(new Rect(rx, pack.y, 4f, 12f), new Color(0.15f, 0.18f, 0.22f, 0.55f));
                    DrawRect(new Rect(rx, pack.yMax - 12f, 4f, 12f), new Color(0.15f, 0.18f, 0.22f, 0.55f));
                }

                // Center collector emblem
                float pcx = pack.x + pack.width * 0.5f;
                float pcy = pack.y + pack.height * 0.5f;
                DrawCircle(pcx, pcy, 24f, new Color(0.08f, 0.09f, 0.14f, 0.88f));
                DrawCircle(pcx, pcy, 15f, lit ? new Color(1f, 0.86f, 0.34f, 0.95f) : new Color(0.45f, 0.52f, 0.60f, 0.8f));
                DrawColoredLabel(new Rect(pack.x, pcy - 9f, pack.width, 18f), "HOLO", _centerTinyStyle, new Color(0.06f, 0.06f, 0.08f, 1f));

                // Glowing orange heat-sealer crimper bar on the active sleeve
                if (lit)
                {
                    float barPulse = 0.7f + 0.3f * Mathf.Sin(t * 14f);
                    Rect heatBar = new Rect(pack.x - 8f, pack.y + 4f, pack.width + 16f, 10f);
                    DrawRect(heatBar, new Color(1f, 0.42f, 0.14f, barPulse));
                    DrawOutline(heatBar, new Color(1f, 0.85f, 0.45f, 1f), 1.5f);
                }

                Rect badge = new Rect(card.x + 12f, card.yMax - 36f, card.width - 24f, 26f);
                DrawRect(badge, lit ? new Color(0.24f, 0.88f, 0.96f, 0.96f) : new Color(0.14f, 0.16f, 0.20f, 0.90f));
                DrawColoredLabel(badge, lit ? "SEAL [" + (i + 1) + "]" : "[" + (i + 1) + "]", _centerSmallStyle,
                    lit ? new Color(0.04f, 0.06f, 0.08f, 1f) : new Color(0.66f, 0.70f, 0.78f, 1f));

                if (GUI.Button(card, "", GUIStyle.none))
                {
                    ResolveSortPick(i);
                }
            }
        }

        // ---- 4. PODS: E-Liquid Syringe & Clear Vape Pod Tank ----
        private void DrawMakePods(Rect stage)
        {
            float t = Time.unscaledTime;
            DrawVGrad(stage, new Color(0.05f, 0.06f, 0.11f, 1f), new Color(0.08f, 0.04f, 0.10f, 1f), 8);

            float cx = stage.x + stage.width * 0.46f;

            // Top: E-Liquid Syringe (drains as _fill01 increases)
            float syrW = 46f;
            float syrH = 74f;
            float syrX = cx - syrW * 0.5f;
            float syrY = stage.y + 18f;
            float remain01 = Mathf.Clamp01(1f - _fill01 * 0.85f);
            // Plunger rod
            float plungerY = syrY + (1f - remain01) * (syrH - 16f);
            DrawRect(new Rect(cx - 16f, syrY - 8f, 32f, 5f), new Color(0.75f, 0.80f, 0.88f, 0.9f));
            DrawRect(new Rect(cx - 4f, syrY - 4f, 8f, plungerY - syrY + 8f), new Color(0.75f, 0.80f, 0.88f, 0.85f));
            // Syringe barrel
            DrawRect(new Rect(syrX, syrY, syrW, syrH), new Color(0.80f, 0.90f, 1f, 0.16f));
            float syrLiqH = (syrH - 10f) * remain01;
            DrawVGrad(new Rect(syrX + 4f, syrY + syrH - 4f - syrLiqH, syrW - 8f, syrLiqH),
                new Color(0.18f, 0.92f, 0.98f, 0.88f), new Color(0.92f, 0.24f, 0.84f, 0.88f), 6);
            DrawOutline(new Rect(syrX, syrY, syrW, syrH), new Color(0.78f, 0.88f, 0.98f, 0.72f), 2f);
            // Needle tip
            DrawRect(new Rect(cx - 2f, syrY + syrH, 4f, 22f), new Color(0.85f, 0.90f, 0.95f, 0.95f));

            // Center: Sleek Clear Vape Pod Chamber
            float podW = 136f;
            float podH = 180f;
            float podX = cx - podW * 0.5f;
            float podY = syrY + syrH + 22f;

            // Black ergonomic mouthpiece cap (partially open for fill)
            DrawRect(new Rect(podX + 12f, podY - 12f, podW - 24f, 16f), new Color(0.12f, 0.13f, 0.16f, 0.98f));
            DrawRect(new Rect(podX, podY + 4f, podW, podH - 22f), new Color(0.72f, 0.86f, 0.98f, 0.12f));

            Rect chamber = new Rect(podX + 8f, podY + 10f, podW - 16f, podH - 34f);

            // Rising cyan/magenta juice inside pod tank
            float juiceH = chamber.height * Mathf.Clamp01(_fill01);
            if (juiceH > 1f)
            {
                Rect jRect = new Rect(chamber.x, chamber.yMax - juiceH, chamber.width, juiceH);
                Color topC = _fill01 > _fillZoneMax ? new Color(1f, 0.24f, 0.34f, 0.92f) : new Color(0.16f, 0.94f, 0.98f, 0.90f);
                Color botC = _fill01 > _fillZoneMax ? new Color(0.65f, 0.10f, 0.20f, 0.95f) : new Color(0.88f, 0.22f, 0.82f, 0.92f);
                DrawVGrad(jRect, topC, botC, 10);

                // Glowing micro-bubbles
                for (int b = 0; b < 5; b++)
                {
                    float bx = chamber.x + 14f + (b % 2 == 0 ? 10f : chamber.width - 36f) + Mathf.Sin(t * 4f + b) * 4f;
                    float by = jRect.yMax - ((t * 36f + b * 23f) % Mathf.Max(12f, juiceH));
                    DrawCircle(bx, by, 3.5f, new Color(0.85f, 1f, 1f, 0.65f));
                }
            }

            // Stream from syringe needle when held
            if (_fillHeld)
            {
                float sTop = syrY + syrH + 20f;
                float sBot = chamber.yMax - juiceH;
                DrawRect(new Rect(cx - 2.5f, sTop, 5f, Mathf.Max(6f, sBot - sTop)), new Color(0.24f, 0.96f, 1f, 0.92f));
            }

            // Central Atomizer Chimney & Cotton Coil
            DrawRect(new Rect(cx - 11f, chamber.y, 22f, chamber.height), new Color(0.45f, 0.50f, 0.58f, 0.88f));
            DrawRect(new Rect(cx - 7f, chamber.yMax - 48f, 14f, 34f), new Color(0.92f, 0.90f, 0.86f, 0.90f));
            DrawRect(new Rect(cx - 14f, chamber.yMax - 52f, 28f, 6f), new Color(0.75f, 0.80f, 0.88f, 0.95f));

            // Green Coil Target Band
            float zBot = chamber.yMax - chamber.height * _fillZoneMin;
            float zTop = chamber.yMax - chamber.height * _fillZoneMax;
            Rect zRect = new Rect(podX - 8f, zTop, podW + 16f, zBot - zTop);
            DrawRect(zRect, new Color(0.20f, 0.86f, 0.48f, 0.24f));
            DrawOutline(zRect, new Color(0.32f, 1f, 0.56f, 0.95f), 2f);

            // Pod outer acrylic shell & gold base contacts
            DrawOutline(new Rect(podX, podY + 4f, podW, podH - 22f), new Color(0.70f, 0.88f, 1f, 0.78f), 2.5f);
            DrawRect(new Rect(podX + 4f, podY + podH - 18f, podW - 8f, 18f), new Color(0.14f, 0.15f, 0.19f, 1f));
            DrawCircle(cx - 26f, podY + podH - 9f, 5f, new Color(0.95f, 0.78f, 0.26f, 1f));
            DrawCircle(cx + 26f, podY + podH - 9f, 5f, new Color(0.95f, 0.78f, 0.26f, 1f));

            // Right side: Digital mL readout
            float rx = podX + podW + 30f;
            DrawColoredLabel(new Rect(rx, zTop - 4f, 195f, 22f), "◄ COIL TARGET BAND", _headerStyle, new Color(0.36f, 1f, 0.58f, 1f));
            DrawRect(new Rect(rx, podY + 76f, 185f, 74f), new Color(0.08f, 0.09f, 0.14f, 0.92f));
            DrawOutline(new Rect(rx, podY + 76f, 185f, 74f), new Color(0.24f, 0.90f, 0.98f, 0.75f), 1.5f);
            string mlStr = (_fill01 * 2.0f).ToString("0.00", CultureInfo.InvariantCulture) + " / 2.00 mL";
            DrawColoredLabel(new Rect(rx, podY + 84f, 185f, 24f), mlStr, _centerBoldStyle, new Color(0.28f, 0.96f, 1f, 1f));
            string podSt = _fill01 > _fillZoneMax ? "COIL FLOODED!" : (_fill01 >= _fillZoneMin ? "PRIME LEVEL" : "0.8Ω MESH COIL");
            Color stCol = _fill01 > _fillZoneMax ? new Color(1f, 0.34f, 0.38f, 1f) : (_fill01 >= _fillZoneMin ? new Color(0.36f, 1f, 0.58f, 1f) : new Color(0.88f, 0.58f, 0.96f, 1f));
            DrawColoredLabel(new Rect(rx, podY + 114f, 185f, 22f), podSt, _centerSmallStyle, stCol);
        }

        // ---- 5. PARTS: Acetylene Torch & Rusted Engine Bolt Gauge ----
        private void DrawMakeParts(Rect stage)
        {
            float t = Time.unscaledTime;
            DrawVGrad(stage, new Color(0.09f, 0.07f, 0.06f, 1f), new Color(0.05f, 0.04f, 0.04f, 1f), 8);

            float beamX = stage.x + 150f;
            float beamW = stage.width - 210f;
            float beamH = 74f;
            float beamY = stage.y + stage.height * 0.5f - beamH * 0.5f + 8f;

            // Left: Acetylene Torch Nozzle
            DrawRect(new Rect(stage.x + 24f, beamY + 22f, 64f, 26f), new Color(0.68f, 0.54f, 0.24f, 1f));
            DrawRect(new Rect(stage.x + 88f, beamY + 28f, 28f, 14f), new Color(0.52f, 0.54f, 0.58f, 1f));
            DrawCircle(stage.x + 44f, beamY + 20f, 9f, new Color(0.82f, 0.22f, 0.18f, 1f));
            DrawColoredLabel(new Rect(stage.x + 20f, beamY + 54f, 100f, 20f), "OXY-TORCH", _centerTinyStyle, new Color(1f, 0.72f, 0.36f, 0.9f));

            // Flickering torch flame cone & sparks when heating
            if (_fillHeld || _fill01 > 0.05f)
            {
                float flameLen = _fillHeld ? (34f + Mathf.Sin(t * 36f) * 6f) : 14f;
                DrawRect(new Rect(stage.x + 116f, beamY + 24f, flameLen, 22f), new Color(1f, 0.52f, 0.12f, 0.85f));
                DrawRect(new Rect(stage.x + 116f, beamY + 29f, flameLen * 0.65f, 12f), new Color(0.45f, 0.86f, 1f, 0.95f));
                if (_fillHeld)
                {
                    for (int s = 0; s < 6; s++)
                    {
                        float sx = beamX + beamW * Mathf.Clamp01(_fill01) + Mathf.Sin(t * 20f + s * 2.1f) * 24f;
                        float sy = beamY + 36f + Mathf.Cos(t * 17f + s * 1.7f) * 44f;
                        DrawCircle(sx, sy, 2.8f, new Color(1f, 0.88f, 0.38f, 0.95f));
                    }
                }
            }

            // Horizontal Rusted Steel Engine Beam
            Rect beam = new Rect(beamX, beamY, beamW, beamH);
            DrawVGrad(beam, new Color(0.24f, 0.23f, 0.22f, 1f), new Color(0.14f, 0.13f, 0.13f, 1f), 6);
            // Rust patches
            DrawRect(new Rect(beam.x + 40f, beam.y + 8f, 90f, 16f), new Color(0.42f, 0.20f, 0.10f, 0.55f));
            DrawRect(new Rect(beam.x + beam.width * 0.52f, beam.y + 44f, 120f, 18f), new Color(0.40f, 0.18f, 0.09f, 0.55f));

            // Glowing heat progression sweeping horizontally: dark iron -> cherry -> molten orange -> white-hot
            float heatW = beam.width * Mathf.Clamp01(_fill01);
            if (heatW > 1f)
            {
                Rect heatRect = new Rect(beam.x, beam.y + 5f, heatW, beam.height - 10f);
                Color leftC = new Color(0.55f, 0.14f, 0.08f, 0.92f);
                Color rightC = _fill01 > _fillZoneMax
                    ? new Color(1f, 0.96f, 0.84f, 0.98f)
                    : Color.Lerp(new Color(0.92f, 0.34f, 0.10f, 0.95f), new Color(1f, 0.82f, 0.28f, 0.96f), _fill01);
                DrawHGrad(heatRect, leftC, rightC, 14);
            }

            // 4 Rusted / Glowing Engine Bolts along the beam
            for (int b = 0; b < 4; b++)
            {
                float bx = beam.x + beam.width * (0.15f + b * 0.23f);
                float by = beam.y + beam.height * 0.5f;
                bool heated = (bx - beam.x) <= heatW;
                DrawCircle(bx, by, 14f, heated ? new Color(1f, 0.68f, 0.22f, 0.95f) : new Color(0.32f, 0.28f, 0.25f, 1f));
                DrawCircle(bx, by, 7f, heated ? new Color(1f, 0.94f, 0.72f, 0.95f) : new Color(0.16f, 0.15f, 0.14f, 1f));
            }
            DrawOutline(beam, new Color(0.50f, 0.46f, 0.42f, 0.90f), 2.5f);

            // Green Cut Zone overlay on beam
            Rect cutZone = new Rect(beam.x + beam.width * _fillZoneMin, beam.y - 12f, beam.width * (_fillZoneMax - _fillZoneMin), beam.height + 24f);
            DrawRect(cutZone, new Color(0.20f, 0.84f, 0.44f, 0.22f));
            DrawOutline(cutZone, new Color(0.34f, 1f, 0.56f, 0.96f), 2.5f);
            DrawColoredLabel(new Rect(cutZone.x - 20f, cutZone.y - 24f, cutZone.width + 40f, 22f),
                "GREEN CUT ZONE", _centerSmallStyle, new Color(0.38f, 1f, 0.58f, 1f));

            // Temperature readout
            int tempF = Mathf.RoundToInt(Mathf.Lerp(320f, 2500f, _fill01));
            string tempState = _fill01 > _fillZoneMax ? "OVERHEATED — BOLT MELTED!" : (_fill01 >= _fillZoneMin ? "PERFECT CUT HEAT — RELEASE!" : "HEATING STEEL BEAM...");
            Color tempCol = _fill01 > _fillZoneMax ? new Color(1f, 0.34f, 0.28f, 1f) : (_fill01 >= _fillZoneMin ? new Color(0.38f, 1f, 0.58f, 1f) : new Color(1f, 0.70f, 0.30f, 1f));
            DrawColoredLabel(new Rect(stage.x, beam.yMax + 26f, stage.width, 26f),
                tempF + "°F   ·   " + tempState, _centerBoldStyle, tempCol);
        }

        // ---- 6. CAPS: Bioluminescent Mycology Fruiting Tray ----
        private void DrawMakeCaps(Rect stage)
        {
            float t = Time.unscaledTime;
            DrawVGrad(stage, new Color(0.05f, 0.04f, 0.11f, 1f), new Color(0.03f, 0.06f, 0.09f, 1f), 8);

            DrawSortHeaderBar(stage, "MYCOLOGY FRUITING CHAMBER · MIST & HARVEST GLOWING CAPS", new Color(0.56f, 0.44f, 1f, 1f));

            float cardW = 166f;
            float cardH = 210f;
            float gap = 22f;
            float startX = stage.x + (stage.width - (4f * cardW + 3f * gap)) * 0.5f;
            float cardY = stage.y + 68f;

            for (int i = 0; i < 4; i++)
            {
                bool lit = i == _sortActiveSlot;
                Rect card = new Rect(startX + i * (cardW + gap), cardY, cardW, cardH);
                float pulse = lit ? (0.78f + 0.22f * Mathf.Sin(t * 9f)) : 0.35f;

                DrawRect(card, lit ? new Color(0.09f, 0.09f, 0.20f, 0.96f) : new Color(0.06f, 0.06f, 0.10f, 0.94f));
                DrawOutline(card, lit ? new Color(0.32f, 0.92f, 1f, pulse) : new Color(0.28f, 0.24f, 0.42f, 0.60f), lit ? 3f : 1.5f);

                // Dark substrate soil bed at bottom of tray
                Rect soil = new Rect(card.x + 10f, card.y + 128f, card.width - 20f, 36f);
                DrawRect(soil, new Color(0.16f, 0.11f, 0.09f, 1f));
                // White mycelium flecks
                for (int m = 0; m < 6; m++)
                    DrawCircle(soil.x + 14f + m * 23f, soil.y + 12f + (m % 2) * 10f, 3f, new Color(0.82f, 0.86f, 0.94f, 0.35f));

                // 3 Bioluminescent Mushrooms popping up out of substrate
                float lift = lit ? 14f : 0f;
                DrawMushroom(card.x + 48f, soil.y + 4f, 26f + lift * 0.6f, 16f, lit, new Color(0.22f, 0.94f, 0.98f, 1f));
                DrawMushroom(card.x + card.width * 0.5f, soil.y + 4f, 44f + lift, 24f, lit, new Color(0.64f, 0.38f, 1f, 1f));
                DrawMushroom(card.x + card.width - 48f, soil.y + 4f, 30f + lift * 0.7f, 17f, lit, new Color(0.26f, 0.92f, 0.88f, 1f));

                // Floating glowing spores & mist droplets when lit
                if (lit)
                {
                    for (int sp = 0; sp < 5; sp++)
                    {
                        float spx = card.x + 26f + sp * 28f + Mathf.Sin(t * 5f + sp) * 5f;
                        float spy = card.y + 24f + ((t * 32f + sp * 19f) % 64f);
                        DrawCircle(spx, spy, 2.5f, new Color(0.45f, 0.98f, 1f, 0.85f));
                    }
                }

                Rect badge = new Rect(card.x + 12f, card.yMax - 36f, card.width - 24f, 26f);
                DrawRect(badge, lit ? new Color(0.56f, 0.44f, 1f, 0.96f) : new Color(0.14f, 0.13f, 0.20f, 0.90f));
                DrawColoredLabel(badge, lit ? "HARVEST [" + (i + 1) + "]" : "[" + (i + 1) + "]", _centerSmallStyle,
                    lit ? Color.white : new Color(0.66f, 0.66f, 0.78f, 1f));

                if (GUI.Button(card, "", GUIStyle.none))
                {
                    ResolveSortPick(i);
                }
            }
        }

        private void DrawMushroom(float cx, float baseY, float stemH, float capR, bool lit, Color capColor)
        {
            // Pale stem
            DrawRect(new Rect(cx - 5f, baseY - stemH, 10f, stemH), lit ? new Color(0.86f, 0.90f, 0.98f, 0.95f) : new Color(0.46f, 0.46f, 0.54f, 0.80f));
            // Glow aura
            if (lit)
            {
                DrawCircle(cx, baseY - stemH, capR * 1.45f, new Color(capColor.r, capColor.g, capColor.b, 0.22f));
            }
            // Mushroom dome cap
            Color cap = lit ? capColor : new Color(capColor.r * 0.42f, capColor.g * 0.42f, capColor.b * 0.48f, 0.85f);
            DrawCircle(cx, baseY - stemH, capR, cap);
            // Bioluminescent spots
            DrawCircle(cx - capR * 0.35f, baseY - stemH - capR * 0.25f, capR * 0.18f, new Color(0.90f, 1f, 1f, lit ? 0.90f : 0.30f));
            DrawCircle(cx + capR * 0.30f, baseY - stemH - capR * 0.15f, capR * 0.14f, new Color(0.90f, 1f, 1f, lit ? 0.85f : 0.25f));
        }

        // ---- 7. ELIXIR: Graduated Lab Condenser Flask ----
        private void DrawMakeElixir(Rect stage)
        {
            float t = Time.unscaledTime;
            DrawVGrad(stage, new Color(0.04f, 0.07f, 0.12f, 1f), new Color(0.03f, 0.04f, 0.08f, 1f), 8);

            float cx = stage.x + stage.width * 0.46f;
            float baseY = stage.yMax - 36f;

            // Bunsen Burner underneath flask
            DrawRect(new Rect(cx - 28f, baseY, 56f, 10f), new Color(0.32f, 0.36f, 0.42f, 1f));
            DrawRect(new Rect(cx - 8f, baseY - 22f, 16f, 22f), new Color(0.48f, 0.52f, 0.58f, 1f));
            float flH = _fillHeld ? (26f + Mathf.Sin(t * 28f) * 4f) : 12f;
            DrawCircle(cx, baseY - 24f - flH * 0.35f, flH * 0.48f, new Color(0.18f, 0.72f, 1f, 0.82f));
            DrawCircle(cx, baseY - 24f - flH * 0.20f, flH * 0.26f, new Color(0.85f, 0.98f, 1f, 0.92f));

            // Round-bottom glass condenser beaker + graduated neck
            float neckW = 58f;
            float neckH = 92f;
            float neckY = stage.y + 30f;
            float bulbR = 72f;
            float bulbCy = neckY + neckH + bulbR * 0.58f;

            // Side condenser tube curving right
            DrawRect(new Rect(cx + neckW * 0.5f, neckY + 26f, 74f, 10f), new Color(0.68f, 0.88f, 1f, 0.45f));
            DrawRect(new Rect(cx + neckW * 0.5f + 64f, neckY + 26f, 10f, 84f), new Color(0.68f, 0.88f, 1f, 0.45f));

            // Glass bulb & neck silhouette
            DrawCircle(cx, bulbCy, bulbR + 4f, new Color(0.70f, 0.90f, 1f, 0.24f));
            DrawCircle(cx, bulbCy, bulbR, new Color(0.06f, 0.10f, 0.16f, 0.90f));
            DrawRect(new Rect(cx - neckW * 0.5f, neckY, neckW, neckH + 22f), new Color(0.06f, 0.10f, 0.16f, 0.90f));

            // Rising electric-blue reagent across bulb + neck
            float totalBot = bulbCy + bulbR - 6f;
            float totalTop = neckY + 8f;
            float totalH = totalBot - totalTop;
            float liqH = totalH * Mathf.Clamp01(_fill01);
            float liqTopY = totalBot - liqH;

            if (liqH > 1f)
            {
                Color cTop = _fill01 > _fillZoneMax ? new Color(1f, 0.26f, 0.56f, 0.92f) : new Color(0.20f, 0.90f, 1f, 0.92f);
                Color cBot = _fill01 > _fillZoneMax ? new Color(0.64f, 0.10f, 0.28f, 0.96f) : new Color(0.08f, 0.34f, 0.92f, 0.96f);

                // Bulb liquid fill (horizontal slices clipped to circle)
                float bulbFillTop = Mathf.Max(liqTopY, bulbCy - bulbR + 6f);
                float bulbFillBot = totalBot;
                if (bulbFillBot > bulbFillTop)
                {
                    int slices = 16;
                    float sh = (bulbFillBot - bulbFillTop) / slices;
                    for (int s = 0; s < slices; s++)
                    {
                        float sy = bulbFillTop + s * sh;
                        float dy = (sy + sh * 0.5f) - bulbCy;
                        float halfW = Mathf.Sqrt(Mathf.Max(0f, (bulbR - 5f) * (bulbR - 5f) - dy * dy));
                        float gradT = Mathf.InverseLerp(liqTopY, totalBot, sy);
                        DrawRect(new Rect(cx - halfW, sy, halfW * 2f, sh + 0.8f), Color.Lerp(cTop, cBot, gradT));
                    }
                }

                // Neck liquid fill when fill rises into neck
                if (liqTopY < neckY + neckH)
                {
                    float nBot = neckY + neckH + 10f;
                    DrawVGrad(new Rect(cx - neckW * 0.5f + 4f, liqTopY, neckW - 8f, nBot - liqTopY), cTop, cBot, 8);
                }

                // Bubbling reagent effervescence
                for (int b = 0; b < 7; b++)
                {
                    float bx = cx + Mathf.Sin(t * 4f + b * 1.4f) * (b % 2 == 0 ? 18f : 34f);
                    float by = totalBot - ((t * 54f + b * 29f) % Mathf.Max(14f, liqH));
                    if (by >= liqTopY + 3f)
                        DrawCircle(bx, by, 3.8f, new Color(0.84f, 0.98f, 1f, 0.78f));
                }
            }

            // Graduated mL ticks along neck
            for (int m = 0; m < 5; m++)
            {
                float my = neckY + 14f + m * 18f;
                DrawRect(new Rect(cx - neckW * 0.5f + 4f, my, m % 2 == 0 ? 14f : 8f, 2f), new Color(0.85f, 0.95f, 1f, 0.75f));
            }
            DrawOutline(new Rect(cx - neckW * 0.5f, neckY, neckW, neckH), new Color(0.72f, 0.92f, 1f, 0.72f), 2f);

            // Green Condensation Ring Target Band
            float zBot = totalBot - totalH * _fillZoneMin;
            float zTop = totalBot - totalH * _fillZoneMax;
            Rect zRect = new Rect(cx - neckW * 0.5f - 14f, zTop, neckW + 28f, zBot - zTop);
            DrawRect(zRect, new Color(0.20f, 0.88f, 0.48f, 0.28f));
            DrawOutline(zRect, new Color(0.36f, 1f, 0.58f, 0.96f), 2.5f);

            // Right side: Lab readout
            float rx = cx + bulbR + 34f;
            DrawColoredLabel(new Rect(rx, zTop - 4f, 210f, 22f), "◄ CONDENSATION RING", _headerStyle, new Color(0.36f, 1f, 0.58f, 1f));
            DrawRect(new Rect(rx, bulbCy - 46f, 190f, 76f), new Color(0.06f, 0.09f, 0.14f, 0.92f));
            DrawOutline(new Rect(rx, bulbCy - 46f, 190f, 76f), new Color(0.24f, 0.78f, 1f, 0.75f), 1.5f);
            int cDeg = Mathf.RoundToInt(Mathf.Lerp(24f, 138f, _fill01));
            string labState = _fill01 > _fillZoneMax ? "BOIL-OVER!" : (_fill01 >= _fillZoneMin ? "PURE CONDENSATE" : "TITRATING...");
            Color lCol = _fill01 > _fillZoneMax ? new Color(1f, 0.32f, 0.48f, 1f) : (_fill01 >= _fillZoneMin ? new Color(0.36f, 1f, 0.58f, 1f) : new Color(0.34f, 0.88f, 1f, 1f));
            DrawColoredLabel(new Rect(rx, bulbCy - 38f, 190f, 24f), labState, _centerBoldStyle, lCol);
            GUI.Label(new Rect(rx, bulbCy - 10f, 190f, 22f), cDeg + "°C  ·  REAGENT " + Mathf.RoundToInt(_fill01 * 100f) + "%", _centerTinyStyle);
        }

        // ---- 8. BLOCKS: Heavy Hydraulic Brick Press (Top-Down Ram) ----
        private void DrawMakeBlocks(Rect stage)
        {
            DrawVGrad(stage, new Color(0.08f, 0.08f, 0.09f, 1f), new Color(0.04f, 0.04f, 0.05f, 1f), 8);

            float cx = stage.x + stage.width * 0.44f;
            float frameW = 240f;
            float frameX = cx - frameW * 0.5f;
            float frameTop = stage.y + 18f;
            float frameBot = stage.yMax - 22f;

            // Industrial Steel H-Frame Press Pillars
            DrawRect(new Rect(frameX, frameTop, 22f, frameBot - frameTop), new Color(0.28f, 0.30f, 0.34f, 1f));
            DrawRect(new Rect(frameX + frameW - 22f, frameTop, 22f, frameBot - frameTop), new Color(0.28f, 0.30f, 0.34f, 1f));
            // Top hydraulic head beam with hazard accent
            DrawRect(new Rect(frameX - 8f, frameTop, frameW + 16f, 28f), new Color(0.36f, 0.38f, 0.42f, 1f));
            DrawRect(new Rect(frameX - 8f, frameTop + 24f, frameW + 16f, 5f), new Color(0.95f, 0.72f, 0.16f, 0.95f));
            // Bottom heavy steel anvil
            DrawRect(new Rect(frameX - 8f, frameBot - 24f, frameW + 16f, 24f), new Color(0.26f, 0.28f, 0.32f, 1f));

            // Travel range for top-down piston ram
            float travelTop = frameTop + 50f;
            float travelBot = frameBot - 48f;
            float travelSpan = travelBot - travelTop;
            float ramHeadY = travelTop + travelSpan * Mathf.Clamp01(_fill01);

            // Green PSI Target Zone along vertical compression travel
            float zTop = travelTop + travelSpan * _fillZoneMin;
            float zBot = travelTop + travelSpan * _fillZoneMax;
            Rect zRect = new Rect(frameX + 24f, zTop, frameW - 48f, zBot - zTop);
            DrawRect(zRect, new Color(0.20f, 0.84f, 0.44f, 0.24f));
            DrawOutline(zRect, new Color(0.34f, 1f, 0.56f, 0.95f), 2f);

            // White Brick Mold sitting on anvil — visibly compacts as ram presses down!
            float moldW = 144f;
            float brickH = Mathf.Max(22f, travelBot - ramHeadY);
            float brickY = travelBot - brickH;
            Color brickCol = _fill01 > _fillZoneMax ? new Color(1f, 0.74f, 0.72f, 1f) : new Color(0.94f, 0.94f, 0.96f, 1f);
            DrawRect(new Rect(cx - moldW * 0.5f, brickY, moldW, brickH), brickCol);
            DrawOutline(new Rect(cx - moldW * 0.5f, brickY, moldW, brickH), new Color(0.68f, 0.70f, 0.76f, 0.9f), 2f);
            // Mold side walls
            DrawRect(new Rect(cx - moldW * 0.5f - 8f, travelBot - 68f, 8f, 68f), new Color(0.45f, 0.48f, 0.52f, 1f));
            DrawRect(new Rect(cx + moldW * 0.5f, travelBot - 68f, 8f, 68f), new Color(0.45f, 0.48f, 0.52f, 1f));

            // Descending Steel Hydraulic Piston Shaft & Heavy Ram Plate
            DrawHGrad(new Rect(cx - 20f, frameTop + 28f, 40f, Mathf.Max(6f, ramHeadY - (frameTop + 44f))),
                new Color(0.54f, 0.58f, 0.64f, 1f), new Color(0.84f, 0.88f, 0.92f, 1f), 6);
            Rect ramPlate = new Rect(cx - moldW * 0.5f - 2f, ramHeadY - 18f, moldW + 4f, 18f);
            DrawRect(ramPlate, _fill01 > _fillZoneMax ? new Color(0.92f, 0.30f, 0.24f, 1f) : new Color(0.72f, 0.76f, 0.82f, 1f));
            DrawOutline(ramPlate, Color.white, 1.5f);

            // Right side: Industrial PSI Pressure Gauge
            float gx = frameX + frameW + 34f;
            DrawColoredLabel(new Rect(gx, zTop - 4f, 195f, 22f), "◄ TARGET PSI ZONE", _headerStyle, new Color(0.36f, 1f, 0.58f, 1f));
            int psi = Mathf.RoundToInt(_fill01 * 5000f);
            Rect gaugeBox = new Rect(gx, frameTop + 34f, 185f, 82f);
            DrawRect(gaugeBox, new Color(0.10f, 0.11f, 0.13f, 0.94f));
            DrawOutline(gaugeBox, new Color(0.86f, 0.88f, 0.92f, 0.70f), 1.5f);
            Color psiCol = _fill01 > _fillZoneMax ? new Color(1f, 0.34f, 0.30f, 1f) : (_fill01 >= _fillZoneMin ? new Color(0.36f, 1f, 0.58f, 1f) : new Color(0.96f, 0.84f, 0.36f, 1f));
            DrawColoredLabel(new Rect(gaugeBox.x, gaugeBox.y + 8f, gaugeBox.width, 28f), psi + " PSI", _centerBoldStyle, psiCol);
            string pState = _fill01 > _fillZoneMax ? "OVER-PRESSURE!" : (_fill01 >= _fillZoneMin ? "DENSE BRICK READY" : "HYDRAULIC RAM");
            DrawColoredLabel(new Rect(gaugeBox.x, gaugeBox.y + 42f, gaugeBox.width, 22f), pState, _centerSmallStyle, psiCol);
        }

        private void DrawSortHeaderBar(Rect stage, string title, Color accent)
        {
            DrawColoredLabel(new Rect(stage.x + 14f, stage.y + 10f, stage.width - 28f, 22f), title, _centerSmallStyle, accent);

            // Live timer bar
            float ratio = Mathf.Clamp01(_sortTimer / Mathf.Max(0.1f, _sortTimerMax));
            Rect tBar = new Rect(stage.x + 120f, stage.y + 36f, stage.width - 240f, 12f);
            DrawRect(tBar, new Color(0.14f, 0.14f, 0.16f, 0.95f));
            Color tCol = ratio > 0.35f ? accent : new Color(1f, 0.38f, 0.26f, 1f);
            DrawRect(new Rect(tBar.x, tBar.y, tBar.width * ratio, tBar.height), tCol);
        }

        // ------------------------------------------------------------------ PHASE 3: MIX (8 CUSTOM MIXERS)

        private void DrawMixUI(Rect area, ProductRecipeSteps steps)
        {
            DrawColoredLabel(new Rect(area.x, area.y + 4f, area.width, 28f),
                "PHASE 3 · " + steps.mixLabel.ToUpperInvariant(), _titleStyle, steps.accentColor);
            GUI.Label(new Rect(area.x, area.y + 34f, area.width, 22f),
                "Make Result: " + _makeRating + "   ·   Hit [SPACE] or click the button when the needle enters the center sweet spot!", _bodyStyle);

            // Custom item-specific mixer animation stage
            Rect visualBox = new Rect(area.x, area.y + 66f, area.width, 168f);
            DrawRect(visualBox, new Color(0.05f, 0.05f, 0.07f, 0.95f));
            DrawOutline(visualBox, new Color(steps.accentColor.r, steps.accentColor.g, steps.accentColor.b, 0.50f), 2f);
            DrawMixVisual(visualBox, steps);

            // Sweet-spot timing track
            Rect track = new Rect(area.x + 36f, area.y + 256f, area.width - 72f, 56f);
            DrawRect(track, new Color(0.38f, 0.13f, 0.14f, 0.95f));
            // Good band
            DrawRect(new Rect(track.x + track.width * (0.5f - _goodHalf), track.y, track.width * (_goodHalf * 2f), track.height),
                new Color(0.84f, 0.76f, 0.54f, 0.85f));
            // Perfect band
            DrawRect(new Rect(track.x + track.width * (0.5f - _perfectHalf), track.y, track.width * (_perfectHalf * 2f), track.height),
                new Color(0.24f, 0.86f, 0.46f, 0.95f));
            DrawOutline(track, steps.accentColor, 2f);

            // Moving needle
            float nx = track.x + track.width * _needle01 - 4f;
            DrawRect(new Rect(nx, track.y - 8f, 8f, track.height + 16f), Color.white);
            DrawColoredLabel(new Rect(track.x, track.y + 18f, track.width, 20f), "PERFECT", _centerTinyStyle, new Color(0.04f, 0.12f, 0.06f, 0.95f));

            // Lock Mix CTA button
            Rect lockBtn = new Rect(area.x + area.width * 0.5f - 175f, area.y + 336f, 350f, 52f);
            DrawRect(lockBtn, steps.accentColor);
            DrawOutline(lockBtn, Color.white, 1.5f);
            if (GUI.Button(lockBtn, "", GUIStyle.none))
            {
                LockMixAndCraft();
            }
            DrawColoredLabel(lockBtn, "[SPACE] " + steps.mixActionLabel, _centerBoldStyle, new Color(0.05f, 0.05f, 0.06f, 1f));
        }

        private void DrawMixVisual(Rect box, ProductRecipeSteps steps)
        {
            float cx = box.x + box.width * 0.5f;
            float cy = box.y + box.height * 0.5f;
            float swing = (_needle01 - 0.5f) * 2f; // -1 .. +1
            float t = Time.unscaledTime;

            switch (steps.theme)
            {
                case ProductTheme.Bourbon:
                {
                    // Barrel Shaker Mix: oak whiskey barrel rocking with needle
                    float bx = cx + swing * 72f;
                    DrawHGrad(new Rect(bx - 56f, cy - 42f, 112f, 84f), new Color(0.42f, 0.22f, 0.10f, 1f), new Color(0.68f, 0.38f, 0.18f, 1f), 8);
                    DrawRect(new Rect(bx - 58f, cy - 26f, 116f, 8f), new Color(0.20f, 0.20f, 0.22f, 1f));
                    DrawRect(new Rect(bx - 58f, cy + 18f, 116f, 8f), new Color(0.20f, 0.20f, 0.22f, 1f));
                    DrawCircle(bx, cy, 10f, new Color(0.95f, 0.72f, 0.24f, 0.9f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "OAK BARREL SHAKER · AGITATING MASH & MIX-INS", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Herb:
                {
                    // Terpene Infuser Mix: glass curing jar with swirling terpene vapor orbs
                    DrawRect(new Rect(cx - 54f, cy - 46f, 108f, 96f), new Color(0.18f, 0.42f, 0.22f, 0.35f));
                    DrawOutline(new Rect(cx - 54f, cy - 46f, 108f, 96f), new Color(0.42f, 0.96f, 0.52f, 0.85f), 2f);
                    DrawRect(new Rect(cx - 42f, cy - 58f, 84f, 14f), new Color(0.76f, 0.62f, 0.28f, 1f));
                    for (int k = 0; k < 5; k++)
                    {
                        float ox = cx + Mathf.Sin(t * 5f + k * 1.2f + swing * 2f) * 34f;
                        float oy = cy + Mathf.Cos(t * 4f + k * 1.5f) * 28f;
                        DrawCircle(ox, oy, 8f, k % 2 == 0 ? new Color(0.38f, 0.96f, 0.46f, 0.85f) : new Color(0.96f, 0.84f, 0.30f, 0.85f));
                    }
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "TERPENE INFUSER · CYCLING AROMATIC VAPOR", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Packs:
                {
                    // Holo Weight Stamp Mix: digital gram scale + sliding holo stamp arm
                    DrawRect(new Rect(cx - 86f, cy + 20f, 172f, 34f), new Color(0.16f, 0.18f, 0.24f, 1f));
                    DrawRect(new Rect(cx - 64f, cy + 10f, 128f, 10f), new Color(0.68f, 0.74f, 0.82f, 1f));
                    float sx = cx + swing * 66f;
                    DrawRect(new Rect(sx - 22f, cy - 42f, 44f, 42f), new Color(0.96f, 0.80f, 0.28f, 0.95f));
                    DrawOutline(new Rect(sx - 22f, cy - 42f, 44f, 42f), new Color(0.24f, 0.92f, 1f, 1f), 2f);
                    DrawColoredLabel(new Rect(cx - 60f, cy + 26f, 120f, 20f), "3.50g · HOLO", _centerTinyStyle, new Color(0.28f, 0.96f, 1f, 1f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "HOLO WEIGHT STAMP · ALIGNING AUTHENTICITY SEAL", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Pods:
                {
                    // Flavor Steep Mix: ultrasonic bath with cyan/magenta waves
                    DrawRect(new Rect(cx - 110f, cy - 12f, 220f, 64f), new Color(0.10f, 0.14f, 0.24f, 0.95f));
                    DrawVGrad(new Rect(cx - 102f, cy - 2f, 204f, 48f), new Color(0.18f, 0.92f, 0.98f, 0.55f), new Color(0.88f, 0.24f, 0.84f, 0.65f), 6);
                    float waveX = cx + swing * 84f;
                    DrawCircle(waveX, cy + 22f, 16f, new Color(0.32f, 0.98f, 1f, 0.75f));
                    DrawRect(new Rect(cx - 46f, cy - 34f, 26f, 52f), new Color(0.14f, 0.16f, 0.20f, 0.95f));
                    DrawRect(new Rect(cx + 20f, cy - 34f, 26f, 52f), new Color(0.14f, 0.16f, 0.20f, 0.95f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "ULTRASONIC FLAVOR STEEP · HARMONIZING BLEND", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Parts:
                {
                    // Chrome Polish Mix: gleaming manifold + buffing wheel sweeping across
                    DrawHGrad(new Rect(cx - 120f, cy - 10f, 240f, 36f), new Color(0.45f, 0.48f, 0.54f, 1f), new Color(0.88f, 0.92f, 0.98f, 1f), 10);
                    float wx = cx + swing * 96f;
                    DrawCircle(wx, cy - 16f, 26f, new Color(0.96f, 0.62f, 0.24f, 0.88f));
                    DrawCircle(wx, cy - 16f, 10f, new Color(0.24f, 0.26f, 0.30f, 1f));
                    DrawRect(new Rect(wx - 4f, cy - 10f, 8f, 36f), new Color(1f, 1f, 1f, 0.65f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "CHROME POLISH WHEEL · BUFFING SERIALS & FINISH", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Caps:
                {
                    // Dehydrator Mix: warm airflow racks with glowing violet/cyan caps
                    DrawRect(new Rect(cx - 110f, cy - 36f, 220f, 82f), new Color(0.11f, 0.09f, 0.18f, 0.95f));
                    DrawOutline(new Rect(cx - 110f, cy - 36f, 220f, 82f), new Color(0.58f, 0.44f, 1f, 0.80f), 2f);
                    for (int r = 0; r < 3; r++)
                    {
                        float ry = cy - 18f + r * 24f;
                        DrawRect(new Rect(cx - 102f, ry, 204f, 4f), new Color(0.40f, 0.36f, 0.54f, 0.85f));
                        DrawCircle(cx + swing * 72f, ry - 4f, 8f, r % 2 == 0 ? new Color(0.28f, 0.94f, 1f, 0.85f) : new Color(0.68f, 0.42f, 1f, 0.85f));
                    }
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "DEHYDRATOR RACK · LOCKING POTENCY & DRYNESS", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Elixir:
                {
                    // Catalyst Stir Mix: magnetic stir plate & glowing reagent vortex
                    DrawRect(new Rect(cx - 72f, cy + 34f, 144f, 18f), new Color(0.22f, 0.26f, 0.32f, 1f));
                    DrawCircle(cx, cy - 4f, 42f, new Color(0.08f, 0.36f, 0.86f, 0.65f));
                    DrawCircle(cx + swing * 20f, cy - 4f, 22f, new Color(0.22f, 0.92f, 1f, 0.85f));
                    DrawCircle(cx - swing * 16f, cy - 12f, 10f, new Color(0.84f, 0.98f, 1f, 0.92f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "MAGNETIC CATALYST STIR · STABILIZING VORTEX", _centerTinyStyle, steps.accentColor);
                    break;
                }
                case ProductTheme.Blocks:
                {
                    // Cut & Stamp Mix: pressed white brick + sliding brass stamp die
                    DrawRect(new Rect(cx - 96f, cy + 2f, 192f, 44f), new Color(0.92f, 0.93f, 0.96f, 1f));
                    DrawOutline(new Rect(cx - 96f, cy + 2f, 192f, 44f), new Color(0.62f, 0.66f, 0.72f, 1f), 2f);
                    float dx = cx + swing * 74f;
                    DrawRect(new Rect(dx - 24f, cy - 44f, 48f, 38f), new Color(0.92f, 0.74f, 0.28f, 0.96f));
                    DrawRect(new Rect(dx - 8f, cy - 62f, 16f, 20f), new Color(0.55f, 0.58f, 0.64f, 1f));
                    DrawColoredLabel(new Rect(box.x, box.y + 10f, box.width, 20f), "CUT & STAMP DIE · ALIGNING SYNDICATE IMPRINT", _centerTinyStyle, steps.accentColor);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ PHASE 4: RESULT

        private void DrawResultUI(Rect area)
        {
            _resultBigStyle.normal.textColor = _resultColor;
            GUI.Label(new Rect(area.x, area.y + 75f, area.width, 44f), _resultHeadline, _resultBigStyle);
            GUI.Label(new Rect(area.x + 40f, area.y + 135f, area.width - 80f, 80f), _resultDetail, _resultDetailStyle);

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
                    theme = ProductTheme.Herb,
                    prepareLabel = "Trim & Cure",
                    makeLabel = "Bud Trimming Tray",
                    makeVerb = "Hit [1–4] or click the glowing cannabis bud to trim & manicure cleanly.",
                    mixLabel = "Terpene Infuser Mix",
                    mixActionLabel = "INFUSE TERPENES!",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2,
                    accentColor = new Color(0.34f, 0.90f, 0.44f, 1f)
                };
            }
            if (id.Contains("pack"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Packs,
                    prepareLabel = "Sort Sleeves",
                    makeLabel = "Foil Booster Heat-Sealer",
                    makeVerb = "Tap [1–4] or click the glowing holo foil sleeve to crimp-seal cleanly.",
                    mixLabel = "Holo Weight Stamp Mix",
                    mixActionLabel = "STAMP HOLO SEAL!",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2,
                    accentColor = new Color(0.28f, 0.90f, 0.96f, 1f)
                };
            }
            if (id.Contains("pod") || id.Contains("vape"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Pods,
                    prepareLabel = "Coil & Tank",
                    makeLabel = "E-Liquid Syringe & Vape Pod",
                    makeVerb = "Hold [Space] or click-hold to inject e-liquid up to the green coil target band.",
                    mixLabel = "Flavor Steep Mix",
                    mixActionLabel = "LOCK FLAVOR STEEP!",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2,
                    accentColor = new Color(0.22f, 0.92f, 0.98f, 1f)
                };
            }
            if (id.Contains("elixir"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Elixir,
                    prepareLabel = "Flask & Base",
                    makeLabel = "Graduated Lab Condenser Flask",
                    makeVerb = "Hold [Space] or click-hold to boil electric-blue reagent into the green condensation ring.",
                    mixLabel = "Catalyst Stir Mix",
                    mixActionLabel = "LOCK CATALYST!",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2,
                    accentColor = new Color(0.24f, 0.78f, 1f, 1f)
                };
            }
            if (id.Contains("block"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Blocks,
                    prepareLabel = "Load Mold",
                    makeLabel = "Heavy Hydraulic Brick Press",
                    makeVerb = "Hold [Space] or click-hold to drive the steel piston ram into the green PSI target zone.",
                    mixLabel = "Cut & Stamp Mix",
                    mixActionLabel = "STAMP BRICK!",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2,
                    accentColor = new Color(0.90f, 0.86f, 0.74f, 1f)
                };
            }
            if (id.Contains("part"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Parts,
                    prepareLabel = "Jack & Loosen",
                    makeLabel = "Acetylene Torch & Engine Bolt Gauge",
                    makeVerb = "Hold [Space] or click-hold to heat the steel beam into the green cut zone.",
                    mixLabel = "Chrome Polish Mix",
                    mixActionLabel = "FINISH CHROME!",
                    makeMode = MakeMode.HoldFill,
                    outputUnits = 2,
                    accentColor = new Color(0.98f, 0.58f, 0.22f, 1f)
                };
            }
            if (id.Contains("cap") || id.Contains("shroom"))
            {
                return new ProductRecipeSteps
                {
                    theme = ProductTheme.Caps,
                    prepareLabel = "Sterilize Jar",
                    makeLabel = "Bioluminescent Mycology Fruiting Tray",
                    makeVerb = "Tap [1–4] or click the glowing substrate tray to mist & harvest bioluminescent caps.",
                    mixLabel = "Dehydrator Mix",
                    mixActionLabel = "LOCK DEHYDRATION!",
                    makeMode = MakeMode.PrecisionSort,
                    outputUnits = 2,
                    accentColor = new Color(0.58f, 0.44f, 1f, 1f)
                };
            }
            // Default: Bourbon / Spirits
            return new ProductRecipeSteps
            {
                theme = ProductTheme.Bourbon,
                prepareLabel = "Mash & Base",
                makeLabel = "Copper Still & Whiskey Glass Pour",
                makeVerb = "Hold [Space] or click-hold to pour amber whiskey into the green fill target band.",
                mixLabel = "Barrel Shaker Mix",
                mixActionLabel = "SEAL BARREL!",
                makeMode = MakeMode.HoldFill,
                outputUnits = 1,
                accentColor = new Color(0.95f, 0.72f, 0.26f, 1f)
            };
        }
    }
}
