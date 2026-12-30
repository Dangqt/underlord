using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Dedicated per-scheme Store &amp; Fence Counter UI (opened by pressing [E] at any scheme's
    /// storefront counter: Grow Op Dispensary, Pack Shop Counter, Vape Lounge Counter, Chop Shop
    /// Parts Desk, Shroom Cellar Counter, Kitchen Lab Supply Desk, Press Room Wholesale Counter).
    ///
    /// Left column: Buy supplies &amp; equipment tailored to this scheme (seeds/mix-ins + relevant
    /// placeable furniture like Grow Pots, Grow Tents, Chem Stations, Brick Presses).
    /// Right column: Sell finished batches of this scheme's product directly at the counter for
    /// live MixCalculator street cash (dirty cash + XP + Respect through GameManager.Sell).
    ///
    /// Implements IScreen at UILayer.LiveOverlay so UIScreenStack automatically frees the cursor
    /// and blocks world input while open.
    /// </summary>
    public sealed class SchemeStoreUI : MonoBehaviour, IScreen
    {
        public const string ScreenIdValue = "scheme_store";

        public static SchemeStoreUI Instance { get; private set; }

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return 17; } }

        private bool _isOpen;
        private string _shopTitle = "SCHEME STORE";
        private string _productId = "herb";
        private string _siteId = "";
        private string[] _featuredFurnitureIds = new string[0];
        private string _feedback = "";
        private Color _feedbackColor = new Color(0.55f, 0.96f, 0.62f, 1f);
        private int _openedFrame = -1;

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _btnStyle;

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
            GameObject go = new GameObject("SchemeStoreUI");
            go.AddComponent<SchemeStoreUI>();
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
            Close();
            UIScreenStack.Unregister(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleStateReplaced()
        {
            Close();
        }

        public bool OpenForScheme(string shopTitle, string productId, string siteId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return false;
            if (UIScreenRules.FrontMenuActive || Underlord.Gameplay.MinigameDirector.IsActive) return false;

            _shopTitle = string.IsNullOrEmpty(shopTitle) ? "SCHEME STORE" : shopTitle;
            _productId = string.IsNullOrEmpty(productId) ? "herb" : productId;
            _siteId = siteId ?? "";
            _featuredFurnitureIds = FeaturedFurnitureFor(_productId);
            _feedback = "";
            _isOpen = true;
            _openedFrame = Time.frameCount;
            UIScreenStack.Sync(this);
            return true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            UIScreenStack.Sync(this);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_isOpen || Time.frameCount == _openedFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.C))
            {
                string prod = _productId;
                Close();
                if (ScheduleCraftingWorkbench.Instance != null)
                    ScheduleCraftingWorkbench.Instance.OpenForProduct(prod);
            }
#endif
        }

        // ------------------------------------------------------------------ Actions

        private void BuyIngredient(GameManager gm, IngredientData ing)
        {
            if (gm == null || ing == null) return;
            int cost = Mathf.Max(6, ing.valueAdd > 0 ? ing.valueAdd * 2 : 10);
            if (!TrySpendDirtyOrClean(gm, cost))
            {
                SetFeedback("Need $" + cost + " (dirty or clean) to buy " + ing.displayName + ".", false);
                return;
            }
            CoreResult added = gm.AddIngredient(ing.id, 1);
            if (!added.success)
            {
                gm.AddDirtyCash(cost);
                SetFeedback(added.error, false);
                return;
            }
            SetFeedback("Bought 1x " + ing.displayName + " (-$" + cost + ")", true);
        }

        private void BuyFurniture(GameManager gm, FurnitureItemDef def)
        {
            if (gm == null || def == null) return;
            int cost = Mathf.Max(10, def.Cost);
            if (!TrySpendDirtyOrClean(gm, cost))
            {
                SetFeedback("Need $" + cost + " to buy " + def.DisplayName + ".", false);
                return;
            }
            CoreResult added = gm.AddFurniture(def.Id, 1);
            if (!added.success)
            {
                gm.AddDirtyCash(cost);
                SetFeedback(added.error, false);
                return;
            }
            SetFeedback("Bought " + def.DisplayName + " (-$" + cost + ") — press [B] indoors to place!", true);
        }

        private void SellOneFromStack(GameManager gm, BottleStock stock)
        {
            if (gm == null || stock == null || stock.count <= 0) return;
            MixedBatch batch = stock.ToMixedBatch();
            SaleResult sale = gm.Sell(batch);
            if (sale == null || !sale.success)
            {
                SetFeedback(sale != null ? sale.error : "Could not sell item.", false);
                return;
            }
            // Remove 1 unit from carried stack
            stock.count--;
            if (stock.count <= 0 && gm.State != null && gm.State.player != null && gm.State.player.bottles != null)
            {
                gm.State.player.bottles.Remove(stock);
            }
            GameEvents.RaiseBottlesChanged(gm.BottleCount, 0);
            SetFeedback("Sold 1x " + _productId + " for +$" + sale.paid + " dirty cash!", true);
        }

        private void SellAllMatching(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null || gm.State.player.bottles == null) return;
            int soldCount = 0;
            int totalPaid = 0;
            List<BottleStock> bottles = gm.State.player.bottles;
            for (int i = bottles.Count - 1; i >= 0; i--)
            {
                BottleStock st = bottles[i];
                if (st == null || !string.Equals(st.productId, _productId, StringComparison.Ordinal)) continue;
                while (st.count > 0)
                {
                    SaleResult sale = gm.Sell(st.ToMixedBatch());
                    if (sale == null || !sale.success) break;
                    st.count--;
                    soldCount++;
                    totalPaid += sale.paid;
                }
                if (st.count <= 0) bottles.RemoveAt(i);
            }
            if (soldCount > 0)
            {
                GameEvents.RaiseBottlesChanged(gm.BottleCount, 0);
                SetFeedback("Sold " + soldCount + "x " + _productId + " for +$" + totalPaid + " dirty cash!", true);
            }
            else
            {
                SetFeedback("No " + _productId + " in your inventory to sell — craft some at the Process Bench!", false);
            }
        }

        private static bool TrySpendDirtyOrClean(GameManager gm, int cost)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            PlayerProgress p = gm.State.player;
            if (p.dirtyCash + p.cleanCash < cost) return false;
            int fromDirty = Mathf.Min(p.dirtyCash, cost);
            int fromClean = cost - fromDirty;
            if (fromDirty > 0) gm.AddDirtyCash(-fromDirty);
            if (fromClean > 0) gm.AddCleanCash(-fromClean);
            return true;
        }

        private void SetFeedback(string msg, bool ok)
        {
            _feedback = msg ?? "";
            _feedbackColor = ok ? new Color(0.45f, 0.96f, 0.58f, 1f) : new Color(1f, 0.45f, 0.38f, 1f);
        }

        // ------------------------------------------------------------------ IMGUI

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
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
                _titleStyle.normal.textColor = new Color(1f, 0.84f, 0.44f, 1f);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
                _headerStyle.normal.textColor = new Color(0.95f, 0.93f, 0.88f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
                _bodyStyle.normal.textColor = new Color(0.88f, 0.85f, 0.80f, 1f);
            }
            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
                _smallStyle.normal.textColor = new Color(0.72f, 0.72f, 0.70f, 1f);
            }
            if (_btnStyle == null)
            {
                _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold };
                _btnStyle.normal.textColor = Color.white;
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private bool IsHovered(Rect r)
        {
            return Event.current != null && r.Contains(Event.current.mousePosition);
        }

        private void DrawHoverFrame(Rect r, bool hovered)
        {
            if (!hovered) return;
            DrawRect(r, new Color(1f, 0.94f, 0.72f, 0.16f));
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
            if (gm == null || gm.State == null || gm.State.player == null || gm.Catalog == null) return;
            EnsureStyles();

            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.03f, 0.03f, 0.04f, 0.72f));

            float pw = Mathf.Min(Mathf.Clamp(Screen.width * 0.80f, 960f, 1320f), Screen.width - 36f);
            float ph = Mathf.Min(Mathf.Clamp(Screen.height * 0.80f, 620f, 820f), Screen.height - 36f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), new Color(0.92f, 0.72f, 0.30f, 0.85f));
            DrawRect(new Rect(px, py, pw, ph), new Color(0.08f, 0.07f, 0.06f, 0.97f));

            PlayerProgress p = gm.State.player;
            GUI.Label(new Rect(px + 20f, py + 14f, 480f, 28f), _shopTitle.ToUpperInvariant(), _titleStyle);
            GUI.Label(new Rect(px + 20f, py + 42f, 520f, 22f),
                "Cash: $" + p.dirtyCash + " Dirty  ·  $" + p.cleanCash + " Clean   |   Product Line: " + _productId.ToUpperInvariant(), _smallStyle);

            Rect benchBtn = new Rect(px + pw - 260f, py + 16f, 160f, 28f);
            bool hoverBench = IsHovered(benchBtn);
            if (GUI.Button(benchBtn, "[C] Process Bench", _btnStyle))
            {
                string prod = _productId;
                Close();
                if (ScheduleCraftingWorkbench.Instance != null)
                    ScheduleCraftingWorkbench.Instance.OpenForProduct(prod);
                return;
            }
            DrawHoverFrame(benchBtn, hoverBench);

            Rect closeBtn = new Rect(px + pw - 92f, py + 16f, 74f, 28f);
            bool hoverClose = IsHovered(closeBtn);
            if (GUI.Button(closeBtn, "[Esc]", _btnStyle))
            {
                Close();
                return;
            }
            DrawHoverFrame(closeBtn, hoverClose);

            float leftW = (pw - 56f) * 0.52f;
            float rightX = px + 20f + leftW + 16f;
            float rightW = (pw - 56f) * 0.48f;
            float topY = py + 76f;

            // Left: Supplies & Scheme Equipment
            GUI.Label(new Rect(px + 20f, topY, leftW, 22f), "BUY SUPPLIES & EQUIPMENT", _headerStyle);
            float y = topY + 26f;

            // Featured scheme equipment
            for (int i = 0; i < _featuredFurnitureIds.Length; i++)
            {
                FurnitureItemDef fdef = FurnitureCatalog.Find(_featuredFurnitureIds[i]);
                if (fdef == null) continue;
                Rect row = new Rect(px + 20f, y, leftW, 42f);
                Rect buyBtn = new Rect(row.x + row.width - 82f, row.y + 7f, 74f, 28f);
                bool hoverRow = IsHovered(row);
                bool hoverBuy = IsHovered(buyBtn);
                DrawRect(row, hoverRow ? new Color(0.20f, 0.23f, 0.18f, 0.98f) : new Color(0.14f, 0.16f, 0.13f, 0.95f));
                GUI.Label(new Rect(row.x + 10f, row.y + 4f, row.width - 96f, 18f), fdef.DisplayName + " (Owned: " + gm.GetFurnitureCount(fdef.Id) + ")", _bodyStyle);
                GUI.Label(new Rect(row.x + 10f, row.y + 22f, row.width - 96f, 16f), fdef.Category + " · Place indoors with [B]", _smallStyle);
                if (GUI.Button(buyBtn, "Buy $" + fdef.Cost, _btnStyle))
                {
                    BuyFurniture(gm, fdef);
                }
                DrawHoverFrame(buyBtn, hoverBuy);
                y += 46f;
            }

            // Mix-in ingredients
            List<IngredientData> ings = gm.Catalog.ingredients ?? new List<IngredientData>();
            int shownIng = 0;
            for (int i = 0; i < ings.Count && shownIng < 6; i++)
            {
                IngredientData ing = ings[i];
                if (ing == null || string.IsNullOrEmpty(ing.id)) continue;
                int cost = Mathf.Max(6, ing.valueAdd > 0 ? ing.valueAdd * 2 : 10);
                Rect row = new Rect(px + 20f, y, leftW, 38f);
                Rect buyBtn = new Rect(row.x + row.width - 82f, row.y + 5f, 74f, 28f);
                bool hoverRow = IsHovered(row);
                bool hoverBuy = IsHovered(buyBtn);
                DrawRect(row, hoverRow ? new Color(0.21f, 0.19f, 0.16f, 0.98f) : new Color(0.14f, 0.12f, 0.11f, 0.95f));
                GUI.Label(new Rect(row.x + 10f, row.y + 3f, row.width - 96f, 18f),
                    (string.IsNullOrEmpty(ing.displayName) ? ing.id : ing.displayName) + " (x" + gm.GetIngredientCount(ing.id) + ")", _bodyStyle);
                GUI.Label(new Rect(row.x + 10f, row.y + 20f, row.width - 96f, 16f),
                    "Mix-in: +$" + ing.valueAdd + " value · " + (ing.effectId ?? "base"), _smallStyle);
                if (GUI.Button(buyBtn, "Buy $" + cost, _btnStyle))
                {
                    BuyIngredient(gm, ing);
                }
                DrawHoverFrame(buyBtn, hoverBuy);
                y += 42f;
                shownIng++;
            }

            // Right: Sell Finished Product at this Scheme's Counter
            GUI.Label(new Rect(rightX, topY, rightW, 22f), "SELL FINISHED " + _productId.ToUpperInvariant(), _headerStyle);
            float sy = topY + 26f;

            List<BottleStock> bottles = p.bottles ?? new List<BottleStock>();
            int matchCount = 0;
            for (int i = 0; i < bottles.Count && matchCount < 7; i++)
            {
                BottleStock st = bottles[i];
                if (st == null || st.count <= 0 || !string.Equals(st.productId, _productId, StringComparison.Ordinal)) continue;
                MixResult eval = MixCalculator.EvaluateAtTick(st.ToMixedBatch(), gm.Config, gm.Catalog, gm.State.tickIndex);
                Rect row = new Rect(rightX, sy, rightW, 44f);
                Rect sellBtn = new Rect(row.x + row.width - 82f, row.y + 8f, 74f, 28f);
                bool hoverRow = IsHovered(row);
                bool hoverSell = IsHovered(sellBtn);
                DrawRect(row, hoverRow ? new Color(0.23f, 0.20f, 0.16f, 0.98f) : new Color(0.16f, 0.14f, 0.11f, 0.95f));
                string title = _productId.ToUpperInvariant() + " x" + st.count + "  (Q" + st.qualityPercent + "%)";
                string sub = "$" + eval.price + "/unit" + (!string.IsNullOrEmpty(eval.dominantEffectId) ? " · " + eval.dominantEffectId : "");
                GUI.Label(new Rect(row.x + 10f, row.y + 4f, row.width - 94f, 18f), title, _bodyStyle);
                GUI.Label(new Rect(row.x + 10f, row.y + 23f, row.width - 94f, 16f), sub, _smallStyle);
                if (GUI.Button(sellBtn, "Sell 1", _btnStyle))
                {
                    SellOneFromStack(gm, st);
                    break;
                }
                DrawHoverFrame(sellBtn, hoverSell);
                sy += 48f;
                matchCount++;
            }

            if (matchCount == 0)
            {
                DrawRect(new Rect(rightX, sy, rightW, 74f), new Color(0.12f, 0.11f, 0.10f, 0.90f));
                GUI.Label(new Rect(rightX + 12f, sy + 12f, rightW - 24f, 54f),
                    "You aren't carrying any finished " + _productId.ToUpperInvariant() + " yet.\nUse the Process Bench next to this counter (or press [C]) to Prepare → Make → Mix a batch!", _smallStyle);
            }
            else
            {
                Rect sellAllBtn = new Rect(rightX, py + ph - 82f, rightW, 38f);
                bool hoverSellAll = IsHovered(sellAllBtn);
                DrawRect(sellAllBtn, hoverSellAll ? new Color(0.32f, 0.80f, 0.46f, 0.98f) : new Color(0.24f, 0.68f, 0.38f, 0.95f));
                if (GUI.Button(sellAllBtn, "SELL ALL " + _productId.ToUpperInvariant() + " AT COUNTER", _btnStyle))
                {
                    SellAllMatching(gm);
                }
                DrawHoverFrame(sellAllBtn, hoverSellAll);
            }

            // Bottom feedback bar
            if (!string.IsNullOrEmpty(_feedback))
            {
                GUIStyle fb = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.Bold };
                fb.normal.textColor = _feedbackColor;
                GUI.Label(new Rect(px + 20f, py + ph - 36f, pw - 40f, 24f), _feedback, fb);
            }
        }

        private static string[] FeaturedFurnitureFor(string productId)
        {
            string id = (productId ?? "").ToLowerInvariant();
            if (id == "herb") return new[] { "grow_pot", "grow_tent" };
            if (id == "elixir") return new[] { "chem_station", "storage_locker" };
            if (id == "blocks") return new[] { "brick_press", "crate_rack" };
            if (id == "caps") return new[] { "grow_pot", "shelf_rack" };
            return new[] { "shelf_rack", "storage_locker" };
        }
    }
}
