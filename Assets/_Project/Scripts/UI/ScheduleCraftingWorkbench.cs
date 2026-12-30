using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Schedule I-style 2-stage hands-on crafting &amp; mixing workbench:
    ///   1. PREPARE    : pick any catalog product (Bourbon, Heartland Green, Vape Pods,
    ///                   Pack Bundles, Engine Parts, Caps, Elixir, Pressed Blocks) and load
    ///                   up to 3 mix-in ingredients in exact order with live MixCalculator
    ///                   price / reaction / mutation preview.
    ///   2. CRAFT TASK : genuine, animated, mouse-driven Among Us-style physical minigame
    ///                   tailored to each of the 8 products (powered by ItemThemedMinigames).
    ///   3. DONE       : completing the physical task immediately crafts &amp; awards the
    ///                   product with quality derived directly from the task score via
    ///                   GameManager.AddProductUnits.
    ///
    /// Implements IScreen at UILayer.LiveOverlay so UIScreenStack automatically frees the cursor
    /// and blocks world look/move/interact while the workbench is open. Auto-bootstraps on City_*
    /// scenes; opened by MixStation, SchemeStationInteractable, GrowStationInteractable,
    /// PlacedFurnitureInteractable, or pressing [K] when idle.
    /// </summary>
    public sealed class ScheduleCraftingWorkbench : MonoBehaviour, IScreen
    {
        private enum Stage
        {
            Prepare = 0,
            CraftTask = 1,
            Result = 2
        }

        private sealed class ProductRecipeSteps
        {
            public string prepareLabel;
            public string taskLabel;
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

        // Hands-on physical craft task (8 distinct mouse-driven minigames)
        private readonly ItemThemedMinigames _themedTask = new ItemThemedMinigames();
        private float _taskScore01 = 0.85f;
        private string _taskRating = "";

        // Result stamp state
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

        /// <summary>Opens the Prepare -> Craft Task -> Done workbench, optionally pre-selecting a product id.</summary>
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
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                    {
                        BeginCraftTask();
                    }
                    break;

                case Stage.CraftTask:
                    _themedTask.Tick(udt);
                    if (_themedTask.IsCompleted)
                    {
                        CompleteCraftAndAward();
                    }
                    break;

                case Stage.Result:
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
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

        private void BeginCraftTask()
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

            _statusError = "";
            _taskScore01 = 0.85f;
            _taskRating = "";
            _themedTask.Begin(_selectedProductId);
            _stage = Stage.CraftTask;
        }

        private void CompleteCraftAndAward()
        {
            if (_stage != Stage.CraftTask) return;

            _taskScore01 = Mathf.Clamp01(_themedTask.Score01);
            _taskRating = _themedTask.Rating;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null || gm.Config == null)
            {
                Close(true);
                return;
            }

            float combined = _taskScore01;
            ProductData prod = gm.Catalog.FindProduct(_selectedProductId);
            BalanceConfig cfg = gm.Config;
            float quality;
            string tierWord;
            if (prod != null && prod.harvestQuality)
            {
                quality = Mathf.Lerp(0.80f, cfg.shakeQualityHigh > 0f ? cfg.shakeQualityHigh : 1.20f, combined);
                tierWord = combined >= 0.85f ? "TOP-SHELF CRAFT" : (combined >= 0.55f ? "SOLID BATCH" : "ROUGH BATCH");
            }
            else
            {
                if (combined >= 0.82f) { quality = cfg.shakeQualityHigh; tierWord = "PERFECT CRAFT (x1.2)"; }
                else if (combined >= 0.50f) { quality = cfg.shakeQualityStandard; tierWord = "CLEAN CRAFT (x1.0)"; }
                else { quality = cfg.shakeQualityLow; tierWord = "ROUGH CRAFT (x0.8)"; }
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
                _consumedIngredients.Clear();
                MixedBatch batch = new MixedBatch(_selectedProductId, ings, quality);
                MixResult eval = MixCalculator.EvaluateAtTick(batch, cfg, gm.Catalog, gm.State.tickIndex);
                string prodName = prod != null && !string.IsNullOrEmpty(prod.displayName) ? prod.displayName : _selectedProductId;
                string eff = !string.IsNullOrEmpty(eval.dominantEffectId) ? " · Effect: " + eval.dominantEffectId : "";
                string bonus = eval.orderBonusValue != 0 ? " · Reaction " + (eval.orderBonusValue > 0 ? "+" : "") + "$" + eval.orderBonusValue : "";
                _resultHeadline = tierWord;
                _resultDetail = "+" + units + "x " + prodName + " · Street Value: $" + eval.price + "/unit" + eff + bonus
                    + "\nTask: " + _taskRating + " (" + Mathf.RoundToInt(combined * 100f) + "%)   |   Added to your Hotbar!";
                _resultColor = combined >= 0.82f
                    ? new Color(0.45f, 0.96f, 0.58f, 1f)
                    : (combined >= 0.50f ? new Color(1f, 0.84f, 0.42f, 1f) : new Color(1f, 0.54f, 0.44f, 1f));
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
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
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
                _centerBoldStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                _centerBoldStyle.normal.textColor = Color.white;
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

        private bool IsHovered(Rect r)
        {
            return Event.current != null && r.Contains(Event.current.mousePosition);
        }

        private void DrawHoverFrame(Rect r, bool hovered, Color? tintOverride = null)
        {
            if (!hovered) return;
            DrawRect(r, tintOverride ?? new Color(1f, 0.94f, 0.72f, 0.16f));
            Color rim = new Color(1f, 0.90f, 0.48f, 0.98f);
            DrawRect(new Rect(r.x, r.y, r.width, 2f), rim);
            DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), rim);
            DrawRect(new Rect(r.x, r.y, 2f, r.height), rim);
            DrawRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), rim);
        }

        private void OnGUI()
        {
            if (!_isOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.Catalog == null || gm.Config == null) return;
            EnsureStyles();

            ProductRecipeSteps activeSteps = StepsFor(_selectedProductId);

            // Dimmer backdrop
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.03f, 0.04f, 0.78f));

            float pw = Mathf.Min(Mathf.Clamp(Screen.width * 0.86f, 1020f, 1440f), Screen.width - 32f);
            float ph = Mathf.Min(Mathf.Clamp(Screen.height * 0.86f, 680f, 900f), Screen.height - 32f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Main dark card with product-accented trim
            Color trim = _stage == Stage.Prepare ? new Color(0.92f, 0.72f, 0.30f, 0.88f) : activeSteps.accentColor;
            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), trim);
            DrawRect(new Rect(px, py, pw, ph), new Color(0.07f, 0.07f, 0.08f, 0.97f));

            // Header bar + 3-Step Pipeline Pills (1. PREPARE -> 2. CRAFT TASK -> 3. DONE)
            GUI.Label(new Rect(px + 20f, py + 12f, 480f, 30f), "CRAFTING & MIXING BENCH", _titleStyle);
            Rect closeHeaderBtn = new Rect(px + pw - 96f, py + 12f, 78f, 28f);
            bool hoverCloseHeader = IsHovered(closeHeaderBtn);
            if (GUI.Button(closeHeaderBtn, "[Esc] Close", _buttonStyle))
            {
                Close(true);
                return;
            }
            DrawHoverFrame(closeHeaderBtn, hoverCloseHeader);

            float pillW = (pw - 60f) / 3f;
            DrawStepPill(new Rect(px + 20f, py + 48f, pillW, 28f), "1. PREPARE", _stage == Stage.Prepare, _stage > Stage.Prepare, trim);
            DrawStepPill(new Rect(px + 30f + pillW, py + 48f, pillW, 28f), "2. CRAFT TASK", _stage == Stage.CraftTask, _stage > Stage.CraftTask, trim);
            DrawStepPill(new Rect(px + 40f + 2f * pillW, py + 48f, pillW, 28f), "3. DONE", _stage == Stage.Result, _stage == Stage.Result, trim);

            Rect body = new Rect(px + 20f, py + 86f, pw - 40f, ph - 104f);

            switch (_stage)
            {
                case Stage.Prepare:
                    DrawPrepareUI(body, gm);
                    break;

                case Stage.CraftTask:
                    _themedTask.Draw(body, _whiteTex, _circleTex, _titleStyle, _bodyStyle, _centerBoldStyle, _smallStyle);
                    if (_themedTask.IsCompleted)
                    {
                        CompleteCraftAndAward();
                    }
                    break;

                case Stage.Result:
                    DrawResultUI(body);
                    break;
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

        // ------------------------------------------------------------------ STAGE 1: PREPARE

        private void DrawPrepareUI(Rect area, GameManager gm)
        {
            float leftW = area.width * 0.48f;
            float rightX = area.x + leftW + 16f;
            float rightW = area.width - leftW - 16f;

            // Left column: Product selector (all 8 products)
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
                bool hoverRow = IsHovered(row);
                DrawRect(row, sel
                    ? new Color(0.24f, 0.22f, 0.17f, 0.98f)
                    : (hoverRow ? new Color(0.20f, 0.19f, 0.17f, 0.96f) : new Color(0.13f, 0.12f, 0.12f, 0.92f)));
                DrawRect(new Rect(row.x, row.y, sel ? 5f : 3f, row.height), sel ? st.accentColor : new Color(st.accentColor.r, st.accentColor.g, st.accentColor.b, hoverRow ? 0.90f : 0.45f));
                DrawHoverFrame(row, hoverRow);

                if (GUI.Button(row, "", GUIStyle.none))
                {
                    _selectedProductId = p.id;
                    _selectedIngredients.Clear();
                    _statusError = "";
                }

                string nameLine = (string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName) + "   ($" + p.baseValue + " base · +" + st.outputUnits + "x)";
                GUI.Label(new Rect(row.x + 12f, row.y + 2f, row.width - 18f, 19f), nameLine, _headerStyle);
                GUI.Label(new Rect(row.x + 12f, row.y + 21f, row.width - 18f, 17f), st.prepareLabel + " → " + st.taskLabel, _smallStyle);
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
            if (_selectedIngredients.Count > 0)
            {
                Rect clearBtn = new Rect(rightX + rightW - 72f, area.y + 28f, 68f, 24f);
                bool hoverClear = IsHovered(clearBtn);
                if (GUI.Button(clearBtn, "Clear", _buttonStyle))
                {
                    _selectedIngredients.Clear();
                }
                DrawHoverFrame(clearBtn, hoverClear);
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
                bool canPick = avail > 0 && _selectedIngredients.Count < maxIng;
                bool hoverCell = canPick && IsHovered(cell);
                DrawRect(cell, avail > 0
                    ? (hoverCell ? new Color(0.24f, 0.22f, 0.18f, 0.98f) : new Color(0.15f, 0.14f, 0.13f, 0.95f))
                    : new Color(0.10f, 0.09f, 0.09f, 0.65f));
                DrawHoverFrame(cell, hoverCell);
                string label = (string.IsNullOrEmpty(ing.displayName) ? ing.id : ing.displayName) + "  (x" + Mathf.Max(0, avail) + ")";
                GUI.Label(new Rect(cell.x + 8f, cell.y + 4f, cell.width - 14f, 18f), label, _bodyStyle);
                GUI.Label(new Rect(cell.x + 8f, cell.y + 22f, cell.width - 14f, 16f), "+$" + ing.valueAdd + " · " + (ing.effectId ?? "base"), _smallStyle);

                if (canPick && GUI.Button(cell, "", GUIStyle.none))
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

            // Big Start Craft Task button
            Rect startBtn = new Rect(rightX, area.y + area.height - 42f, rightW, 40f);
            bool hoverStart = IsHovered(startBtn);
            DrawRect(startBtn, hoverStart ? new Color(0.32f, 0.80f, 0.46f, 0.98f) : new Color(0.24f, 0.68f, 0.38f, 0.95f));
            DrawHoverFrame(startBtn, hoverStart);
            if (GUI.Button(startBtn, "START CRAFT TASK  →", _centerBoldStyle))
            {
                BeginCraftTask();
            }
        }

        // ------------------------------------------------------------------ STAGE 3: RESULT STAMP

        private void DrawResultUI(Rect area)
        {
            _resultBigStyle.normal.textColor = _resultColor;
            GUI.Label(new Rect(area.x, area.y + 75f, area.width, 44f), _resultHeadline, _resultBigStyle);
            GUI.Label(new Rect(area.x + 40f, area.y + 135f, area.width - 80f, 84f), _resultDetail, _resultDetailStyle);

            Rect againBtn = new Rect(area.x + area.width * 0.5f - 230f, area.y + 255f, 215f, 48f);
            bool hoverAgain = IsHovered(againBtn);
            DrawRect(againBtn, hoverAgain ? new Color(0.32f, 0.80f, 0.46f, 0.98f) : new Color(0.24f, 0.68f, 0.38f, 0.95f));
            DrawHoverFrame(againBtn, hoverAgain);
            if (GUI.Button(againBtn, "Craft Another", _centerBoldStyle))
            {
                _selectedIngredients.Clear();
                _consumedIngredients.Clear();
                _statusError = "";
                _stage = Stage.Prepare;
            }

            Rect closeBtn = new Rect(area.x + area.width * 0.5f + 15f, area.y + 255f, 215f, 48f);
            bool hoverDone = IsHovered(closeBtn);
            DrawRect(closeBtn, hoverDone ? new Color(0.34f, 0.31f, 0.28f, 0.98f) : new Color(0.24f, 0.22f, 0.20f, 0.95f));
            DrawHoverFrame(closeBtn, hoverDone);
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
                    prepareLabel = "Trim Tray",
                    taskLabel = "Shears Manicure (6 Sugar Leaves)",
                    outputUnits = 2,
                    accentColor = new Color(0.34f, 0.90f, 0.44f, 1f)
                };
            }
            if (id.Contains("pack"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Holo Sleeves",
                    taskLabel = "Stuff 5 Cards & Heat-Seal Foil",
                    outputUnits = 2,
                    accentColor = new Color(0.28f, 0.90f, 0.96f, 1f)
                };
            }
            if (id.Contains("pod") || id.Contains("vape"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Coil & Tank",
                    taskLabel = "Syringe Plunger Fill & Cap Snap",
                    outputUnits = 2,
                    accentColor = new Color(0.22f, 0.92f, 0.98f, 1f)
                };
            }
            if (id.Contains("elixir"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Condenser Lab",
                    taskLabel = "Bunsen Heat Dial Distillation",
                    outputUnits = 2,
                    accentColor = new Color(0.24f, 0.78f, 1f, 1f)
                };
            }
            if (id.Contains("block"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Steel Mold",
                    taskLabel = "3 Powder Scoops & Hydraulic Press",
                    outputUnits = 2,
                    accentColor = new Color(0.90f, 0.86f, 0.74f, 1f)
                };
            }
            if (id.Contains("part"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Turbo Hub",
                    taskLabel = "Wrench 4 Rusted Hex Bolts",
                    outputUnits = 2,
                    accentColor = new Color(0.98f, 0.58f, 0.22f, 1f)
                };
            }
            if (id.Contains("cap") || id.Contains("shroom"))
            {
                return new ProductRecipeSteps
                {
                    prepareLabel = "Mycology Tray",
                    taskLabel = "Mist Substrate & Jar 5 Caps",
                    outputUnits = 2,
                    accentColor = new Color(0.58f, 0.44f, 1f, 1f)
                };
            }
            return new ProductRecipeSteps
            {
                prepareLabel = "Copper Pitcher",
                taskLabel = "Tilt Pour & Seat Wooden Cork",
                outputUnits = 1,
                accentColor = new Color(0.95f, 0.72f, 0.26f, 1f)
            };
        }
    }
}
