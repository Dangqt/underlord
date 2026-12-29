using System;
using System.Collections.Generic;
using System.Globalization;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Inventory screen ("DUFFEL BAG", [I]): the one place that shows everything the player
    /// carries — the 8-slot hotbar bottles (one card per REAL BottleStock stack: product icon,
    /// name, Q### quality badge, "×N · Plain / N mix-ins" meta) and every carried mix-in
    /// (IngredientStock: icon, name, "×N / cap"), with a detail strip for the selected bottle
    /// (name, tier · Q### · effect · worth from MixCalculator.EvaluateAtTick, mix-in list with
    /// counts, bag count). Runtime-built legacy uGUI via UiKit (no prefab, no serialized fields);
    /// wired on HUD_Canvas next to HotbarHudUI (SceneWiringBuilder: Add&lt;InventoryUI&gt;(hud, ctx)).
    ///
    /// Layout (1920 x 1080 reference, card 1280 x 820 centred; coordinates below are relative to
    /// the card, top-left origin, y down):
    ///   INV_Panel                 full-screen root (inactive while closed)
    ///     INV_Dimmer              #0F0D0C α0.985, raycast ON (opaque backdrop)
    ///     INV_Card                1280 x 820, ui_round_16 #14110F α1.0, raycast ON
    ///       INV_Outline           ui_outline_16 #3A322C α0.6 (stretch)
    ///       INV_Accent            4 px amber strip (top, stretch x)
    ///       INV_Title             "DUFFEL BAG" 34 Bold amber (28, -16) 700 x 46
    ///       INV_Subtitle          "What you carry" 18 muted (30, -62) 700 x 26
    ///       INV_Close             ui_pill panel-2 pill 132 x 44 top-right (-28, -22) + Button >
    ///         INV_Close_Label     "Close" 16 Bold cream
    ///       INV_WalletChip        ui_pill panel-2 380 x 44 (-172, -22) > INV_Wallet 16 Bold
    ///                             "Clean $1,240 · Dirty $40" (stretch, 14 px side pad)
    ///       INV_Capacity          16 Bold muted right-aligned (-28, -72) 900 x 24
    ///                             "2 / 8 hotbar slots · 6 bottles · 12 mix-ins"
    ///       INV_BottlesHeader     "BOTTLES — HOTBAR" 14 Bold amber (28, -104) 740 x 22
    ///       INV_Slot_1..8         hotbar cards 4 x 2, 176 x 128, 12 px gaps, grid (28, -134) 740 x 268
    ///                             (ui_round_8 panel-2, Button; empty slots dimmed α0.55):
    ///         _Select             ui_outline_16 amber (selected slot)
    ///         _Key                12 Bold muted (8, -6) 20 x 18 — keycap digit "1".."8"
    ///         _Q                  12 Bold right (-8, -6) 56 x 18 — "Q120" green / "Q100" cream /
    ///                             "Q80" muted
    ///         _Icon               40 x 40 (10, -30) product icon; _Glyph 16 Bold centred fallback
    ///         _Name               15 Bold cream (58, -28) 108 x 40, 2 lines, Truncate ("Empty" muted)
    ///         _Meta               12 muted (10, -98) 156 x 18 — "×3 · Plain" / "×3 · 2 mix-ins"
    ///       INV_EmptyBottles      15 muted (28, -408) 740 x 22 — "No bottles yet — the Hardware
    ///                             Store sells the base." (only when no bottles are carried)
    ///       INV_MixInsHeader      "MIX-INS" 14 Bold amber (792, -104) 460 x 22
    ///       INV_MixInsPanel       ui_round_8 panel (792, -134) 460 x 372
    ///         INV_MixIn_1..10     rows 440 x 34, pitch 36, top -8: _Icon 32 x 32 (0, -1) /
    ///                             _Glyph 12 Bold fallback, _Name 15 cream (38, -5) 280 x 24,
    ///                             _Count 15 Bold amber right (-4, -5) 120 x 24 "×6 / 20" (or "×6")
    ///         INV_MixIn_More      14 muted (38, -332) 400 x 34 — "+N more" on the 10th row when
    ///                             more than 10 mix-ins are carried
    ///         INV_EmptyMixIns     15 muted (16, -14) 428 x 24 — "No mix-ins yet."
    ///       INV_Detail            ui_round_8 panel (28, -520) 1224 x 230 (14 px below the mix-in panel)
    ///         INV_Detail_Icon     64 x 64 (24, -20) + INV_Detail_Glyph 24 Bold muted fallback
    ///         INV_Detail_Name     24 Bold cream (104, -14) 1000 x 32
    ///         INV_Detail_Meta     16 Bold amber (104, -50) 1090 x 24 — "Loose · Q120 · Effect:
    ///                             Neon Glow · Worth $26"
    ///         INV_Detail_MixIns   16 cream (104, -80) 1090 x 24 — "Mix-ins: Energy Drink ×1"
    ///         INV_Detail_Count    16 muted (104, -110) 1090 x 24 — "In the bag: ×3"
    ///         INV_Detail_Hint     14 muted (24, -194) 1180 x 20 — "Click a bottle card, or move
    ///                             with WASD."
    ///       INV_Hint              17 muted bottom-centre (anchor/pivot bottom, y 20) 700 x 26 —
    ///                             "[WASD] pick · [I/Esc] close"
    ///
    /// Behaviour:
    ///   - IScreen: ScreenId "inventory", Layer Meta (cursor free, InputMap UI_Modal, timeScale 0,
    ///     blocks world input), SortOrder 24; registered in OnEnable / unregistered in OnDisable +
    ///     OnDestroy. Time.timeScale is held with _ownsTimeScale + UIScreenStack.ExternalTimeScaleOwner
    ///     (SleepSummaryUI / SaveLoadUI inherited-owner contract: an inherited owner keeps the hold
    ///     on Close; otherwise timeScale returns to 1 and the stack re-applies any remaining pause).
    ///     Meta layer also makes HudTitleGate hide the rest of the HUD while this is open.
    ///   - Open(): false when there is no active game (GameManager.Instance / State / player null).
    ///     Otherwise builds the panel once, selects slot 0 when bottles are carried (-1 when not),
    ///     repaints from Core, raises the panel to the last sibling (SetAsLastSibling) and syncs
    ///     the stack. Close(): hides, releases timeScale, syncs and raises OnClosed once.
    ///   - Keys (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER, only while visible, top of the
    ///     stack and not ClosedThisFrame): Esc closes; W/Up, S/Down, A/Left, D/Right move the slot
    ///     selection on the 4 x 2 grid (InventoryFormat.MoveSlot). The [I] toggle itself lives in
    ///     InventoryHotkey.cs (separate file: a MonoBehaviour must live in the file named after
    ///     the class) — I closes when inventory is the top screen, opens from the bare HUD (WorldHud).
    ///     Public HandleKey(KeyCode) drives the same keys for tests.
    ///   - Data: read-only — GameManager.Instance (State.player.bottles / ingredients / cleanCash /
    ///     dirtyCash, Config.hotbarSlots / itemStackLimit / ingredientCapPerKind, Catalog product /
    ///     ingredient / effect names, MixCalculator.EvaluateAtTick). Never writes Core state.
    ///     Repaints on GameEvents.OnBottlesChanged / OnIngredientsChanged / OnCashChanged /
    ///     OnStateReplaced only while visible (no per-frame strings / allocations; Update only
    ///     reads keys while visible). No game -> no open; Refresh with no game paints the empty
    ///     state, and OnStateReplaced while visible closes the screen.
    ///
    /// UNITY-UNVERIFIED (no Editor here): rendered fit / line wrapping in the real font (card
    /// 1280 x 820 at 1920 x 1080 and 960 x 540), real pointer clicks and legacy key events, real
    /// IconSprites PNG load/tint, live HUD layering. Offline: InventoryFormatTests
    /// (WarRoomVerifier) + stub harness rocco_inventory_verify + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Inventory UI")]
    public sealed class InventoryUI : MonoBehaviour, IScreen
    {
        // ------------------------------------------------------------------ constants

        public const string ScreenIdValue = "inventory";
        public const int SortOrderValue = 24;
        public const string RuntimePanelName = "INV_Panel";
        public const float BackdropAlpha = 0.985f;
        public static readonly Color FrameColor = new Color(0x14 / 255f, 0x11 / 255f, 0x0F / 255f, 1f);
        public static readonly Color BackdropColor = new Color(0x0F / 255f, 0x0D / 255f, 0x0C / 255f, BackdropAlpha);

        public const float CardW = 1280f;
        public const float CardH = 820f;
        public const float Pad = 28f;
        public const float AccentHeight = 4f;

        // bottles grid: 4 x 2 cards 176 x 128, 12 px gaps -> 740 x 268 at (28, -134)
        public const float SlotW = 176f;
        public const float SlotH = 128f;
        public const float SlotGap = 12f;
        public const float GridX = Pad;
        public const float GridY = -134f;
        public const float GridW = InventoryFormat.GridColumns * SlotW + (InventoryFormat.GridColumns - 1) * SlotGap;
        public const float GridH = InventoryFormat.GridRows * SlotH + (InventoryFormat.GridRows - 1) * SlotGap;

        // right column (mix-ins): x 792..1252 (460 wide)
        public const float ColX = Pad + 740f + 24f;    // 792
        public const float ColW = CardW - ColX - Pad;  // 460
        public const float MixInPanelY = -134f;
        public const float MixInPanelH = 372f;           // 8 top + 10 rows x 36 pitch
        public const float MixInRowPitch = 36f;
        public const float MixInRowH = 34f;
        public const float MixInRowTop = -8f;
        public const float MixInIconSize = 32f;

        // detail strip: full width under both columns (mix-in panel ends at -506, 14 px gap)
        public const float DetailX = Pad;
        public const float DetailY = -520f;
        public const float DetailW = CardW - 2f * Pad;   // 1224
        public const float DetailH = 230f;
        public const float DetailIconSize = 64f;

        // node names
        public const string DimmerName = "INV_Dimmer";
        public const string CardName = "INV_Card";
        public const string OutlineName = "INV_Outline";
        public const string AccentName = "INV_Accent";
        public const string TitleName = "INV_Title";
        public const string SubtitleName = "INV_Subtitle";
        public const string CloseName = "INV_Close";
        public const string CloseLabelName = "INV_Close_Label";
        public const string WalletChipName = "INV_WalletChip";
        public const string WalletName = "INV_Wallet";
        public const string CapacityName = "INV_Capacity";
        public const string BottlesHeaderName = "INV_BottlesHeader";
        public const string SlotPrefix = "INV_Slot_";             // + 1..8
        public const string SelectSuffix = "_Select";
        public const string KeySuffix = "_Key";
        public const string QualitySuffix = "_Q";
        public const string IconSuffix = "_Icon";
        public const string GlyphSuffix = "_Glyph";
        public const string NameSuffix = "_Name";
        public const string MetaSuffix = "_Meta";
        public const string EmptyBottlesName = "INV_EmptyBottles";
        public const string MixInsHeaderName = "INV_MixInsHeader";
        public const string MixInsPanelName = "INV_MixInsPanel";
        public const string MixInPrefix = "INV_MixIn_";           // + 1..10
        public const string CountSuffix = "_Count";
        public const string MixInMoreName = "INV_MixIn_More";
        public const string EmptyMixInsName = "INV_EmptyMixIns";
        public const string DetailName = "INV_Detail";
        public const string DetailIconName = "INV_Detail_Icon";
        public const string DetailGlyphName = "INV_Detail_Glyph";
        public const string DetailNameName = "INV_Detail_Name";
        public const string DetailMetaName = "INV_Detail_Meta";
        public const string DetailMixInsName = "INV_Detail_MixIns";
        public const string DetailCountName = "INV_Detail_Count";
        public const string DetailHintName = "INV_Detail_Hint";
        public const string HintName = "INV_Hint";

        /// <summary>Raised after Close() when the screen was visible.</summary>
        public static Action OnClosed;

        // ------------------------------------------------------------------ widgets

        private sealed class SlotWidgets
        {
            public GameObject root;
            public Button button;
            public Image background;
            public Image selection;
            public Text key;
            public Text quality;
            public Image icon;
            public Text glyph;
            public Text name;
            public Text meta;
        }

        private sealed class MixInWidgets
        {
            public GameObject root;
            public Image icon;
            public Text glyph;
            public Text name;
            public Text count;
        }

        private readonly SlotWidgets[] _slots = new SlotWidgets[InventoryFormat.SlotCount];
        private readonly MixInWidgets[] _mixIns = new MixInWidgets[InventoryFormat.IngredientMaxVisible];
        private readonly InventoryBottleRow[] _rows = new InventoryBottleRow[InventoryFormat.SlotCount];
        private readonly InventoryIngredientRow[] _ingredientRows = new InventoryIngredientRow[InventoryFormat.IngredientMaxVisible];
        private readonly List<InventoryIngredientRow> _allIngredients = new List<InventoryIngredientRow>();
        private readonly UnityAction[] _slotActions = new UnityAction[InventoryFormat.SlotCount];

        private GameObject _panel;
        private Image _dimmer;
        private Image _card;
        private Image _outline;
        private Image _accent;
        private Text _title;
        private Text _subtitle;
        private Button _closeButton;
        private Text _closeLabel;
        private UnityAction _closeAction;
        private Text _wallet;
        private Text _capacity;
        private Text _bottlesHeader;
        private Text _emptyBottles;
        private Text _mixInsHeader;
        private Image _mixInsPanel;
        private Text _mixInMore;
        private Text _emptyMixIns;
        private Image _detailPanel;
        private Image _detailIcon;
        private Text _detailGlyph;
        private Text _detailName;
        private Text _detailMeta;
        private Text _detailMixIns;
        private Text _detailCount;
        private Text _detailHint;
        private Text _hint;
        private bool _uiReady;
        private bool _buttonsBound;

        // state (view only — never gameplay state)
        private bool _visible;
        private int _selection = -1;
        private int _stackCount;
        private int _bottleCount;
        private int _ingredientCount;
        private int _ingredientStacks;
        private int _ingredientHidden;
        private bool _ownsTimeScale;
        private bool _inheritedExternalOwner;
        private bool _subscribed;

        // ------------------------------------------------------------------ read-outs

        public static InventoryUI Instance { get; private set; }
        public bool IsVisible { get { return _visible; } }
        public bool IsOpen { get { return _visible; } }
        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.Meta; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return true; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return SortOrderValue; } }

        public int SlotCount { get { return InventoryFormat.SlotCount; } }
        /// <summary>Bottle stacks carried (positive-count entries of State.player.bottles; may exceed the 8 shown slots in legacy slot-less mode).</summary>
        public int StackCount { get { return _stackCount; } }
        /// <summary>Bottle units carried (sum of stack counts).</summary>
        public int BottleCount { get { return _bottleCount; } }
        /// <summary>Ingredient stacks carried (one per IngredientStock).</summary>
        public int IngredientStackCount { get { return _ingredientStacks; } }
        /// <summary>Ingredient units carried (sum of counts).</summary>
        public int IngredientCount { get { return _ingredientCount; } }
        /// <summary>Mix-in rows visible in the panel (at most IngredientMaxVisible).</summary>
        public int IngredientVisibleCount { get { return _ingredientStacks - _ingredientHidden; } }
        /// <summary>Mix-ins hidden behind "+N more" (0 when all fit).</summary>
        public int IngredientHidden { get { return _ingredientHidden; } }
        /// <summary>Selected hotbar slot 0..7, or -1 when nothing is selected (no bottles carried).</summary>
        public int SelectedSlot { get { return _selection; } }
        /// <summary>Index of the selected bottle stack in State.player.bottles order, or -1 when the selected slot is empty / none.</summary>
        public int SelectedStackIndex { get { return _selection >= 0 && _selection < _stackCount ? _selection : -1; } }
        public GameObject PanelRoot { get { return _panel; } }
        public RectTransform CardRect { get { return _card != null ? _card.rectTransform : null; } }
        public Button CloseButton { get { return _closeButton; } }
        public string CapacityText { get { return _capacity != null ? _capacity.text : ""; } }
        public string WalletText { get { return _wallet != null ? _wallet.text : ""; } }
        public string HintText { get { return _hint != null ? _hint.text : ""; } }
        public string DetailNameText { get { return _detailName != null ? _detailName.text : ""; } }
        public string DetailMetaText { get { return _detailMeta != null ? _detailMeta.text : ""; } }
        public string DetailMixInsText { get { return _detailMixIns != null ? _detailMixIns.text : ""; } }
        public string DetailCountText { get { return _detailCount != null ? _detailCount.text : ""; } }
        public string EmptyBottlesText { get { return _emptyBottles != null && _emptyBottles.gameObject.activeSelf ? _emptyBottles.text : ""; } }
        public string EmptyMixInsText { get { return _emptyMixIns != null && _emptyMixIns.gameObject.activeSelf ? _emptyMixIns.text : ""; } }
        public string MixInMoreText { get { return _mixInMore != null && _mixInMore.gameObject.activeSelf ? _mixInMore.text : ""; } }
        /// <summary>True while this component holds Time.timeScale at 0 (cleared on Close / OnDisable / OnDestroy, or when an inherited owner keeps the freeze).</summary>
        public bool OwnsTimeScale { get { return _ownsTimeScale; } }

        /// <summary>Painted bottle row for a hotbar slot 0..7 (empty slots are isEmpty rows).</summary>
        public InventoryBottleRow Row(int slot)
        {
            if (slot < 0 || slot >= _rows.Length) return default(InventoryBottleRow);
            return _rows[slot];
        }

        /// <summary>Visible mix-in row at index 0..IngredientVisibleCount-1 (default when out of range).</summary>
        public InventoryIngredientRow IngredientRow(int index)
        {
            if (index < 0 || index >= _ingredientRows.Length) return default(InventoryIngredientRow);
            return _ingredientRows[index];
        }

        public RectTransform SlotRoot(int slot)
        {
            if (slot < 0 || slot >= _slots.Length || _slots[slot] == null) return null;
            GameObject go = _slots[slot].root;
            return go != null ? UiKit.RectOf(go) : null;
        }

        public RectTransform MixInRoot(int index)
        {
            if (index < 0 || index >= _mixIns.Length || _mixIns[index] == null) return null;
            GameObject go = _mixIns[index].root;
            return go != null ? UiKit.RectOf(go) : null;
        }

        public Text SlotNameText(int slot) { return _slots[slot] != null ? _slots[slot].name : null; }
        public Text SlotMetaText(int slot) { return _slots[slot] != null ? _slots[slot].meta : null; }
        public Text SlotKeyText(int slot) { return _slots[slot] != null ? _slots[slot].key : null; }
        public Text SlotQualityText(int slot) { return _slots[slot] != null ? _slots[slot].quality : null; }
        public Image SlotIcon(int slot) { return _slots[slot] != null ? _slots[slot].icon : null; }
        public Text SlotGlyph(int slot) { return _slots[slot] != null ? _slots[slot].glyph : null; }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            Instance = this;
            UIScreenStack.Register(this);
            Subscribe();
            if (!_visible && _panel != null) UiTransition.Deactivate(_panel);
        }

        private void OnDisable()
        {
            _visible = false;
            ReleaseTimeScale();
            Unsubscribe();
            UnbindButtons();
            if (_panel != null) UiTransition.Deactivate(_panel);
            UIScreenStack.Unregister(this);
            if (ReferenceEquals(Instance, this)) Instance = null;
        }

        private void OnDestroy()
        {
            ReleaseTimeScale();
            Unsubscribe();
            if (ReferenceEquals(Instance, this)) Instance = null;
            UIScreenStack.Unregister(this);
            if (_panel != null)
            {
                if (Application.isPlaying) Destroy(_panel);
                else DestroyImmediate(_panel);
                _panel = null;
                _card = null;
                _uiReady = false;
            }
            UIScreenStack.Apply(false);
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_visible) return;
            if (!UIScreenStack.IsTop(this) || UIScreenStack.ClosedThisFrame) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { HandleKey(KeyCode.Escape); return; }
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) { HandleKey(KeyCode.W); return; }
            if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) { HandleKey(KeyCode.S); return; }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) { HandleKey(KeyCode.A); return; }
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) { HandleKey(KeyCode.D); return; }
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { SelectSlot(0); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { SelectSlot(1); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { SelectSlot(2); return; }
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) { SelectSlot(3); return; }
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) { SelectSlot(4); return; }
            if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) { SelectSlot(5); return; }
            if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) { SelectSlot(6); return; }
            if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) { SelectSlot(7); return; }
#endif
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;
            GameEvents.OnFurnitureChanged += HandleFurnitureChanged;
            GameEvents.OnCashChanged += HandleCashChanged;
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;
            GameEvents.OnFurnitureChanged -= HandleFurnitureChanged;
            GameEvents.OnCashChanged -= HandleCashChanged;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
        }

        private void HandleFurnitureChanged(string furnitureId, int newCount)
        {
            if (_visible) Refresh();
        }

        private void HandleBottlesChanged(int carried, int crate)
        {
            if (_visible) Refresh();
        }

        private void HandleIngredientsChanged(string ingredientId, int newCount)
        {
            if (_visible) Refresh();
        }

        private void HandleCashChanged(int clean, int dirty)
        {
            if (_visible) Refresh();
        }

        private void HandleStateReplaced()
        {
            // New run / load while the bag is open: there is nothing valid to show any more.
            if (_visible) Close();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Opens the inventory (false when there is no active game: GameManager.Instance / State /
        /// player null). Builds the runtime panel once, repaints from Core, raises the panel above
        /// the HUD (SetAsLastSibling), takes Time.timeScale ownership and syncs UIScreenStack.
        /// </summary>
        public bool Open()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            Instance = this;
            UIScreenStack.Register(this);
            EnsureUi();
            if (_panel == null) return false;
            _selection = PickInitialSelection(gm);
            _visible = true;
            UiTransition.Activate(_panel);
            BringToFront();
            Refresh();
            AcquireTimeScale();
            UIScreenStack.Sync(this);
            return true;
        }

        /// <summary>Closes the inventory (idempotent): hides the panel, releases the time-scale hold, syncs the stack, raises OnClosed once when it was open.</summary>
        public void Close()
        {
            bool wasOpen = _visible;
            _visible = false;
            if (_panel != null) UiTransition.Deactivate(_panel);
            ReleaseTimeScale();
            UIScreenStack.Sync(this);
            if (wasOpen)
            {
                Action handler = OnClosed;
                if (handler != null) handler();
            }
        }

        /// <summary>Open when closed, close when open (used by InventoryHotkey's [I]).</summary>
        public void Toggle()
        {
            if (_visible) Close();
            else Open();
        }

        /// <summary>
        /// Static entry for InventoryHotkey / buttons: returns the open InventoryUI (the live
        /// Instance, else the first InventoryUI in the scene), or null when none exists or there
        /// is no active game to show. Never creates a component.
        /// </summary>
        public static InventoryUI OpenIfAvailable()
        {
            InventoryUI ui = Instance;
            if (ui == null)
            {
                try { ui = FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include); }
                catch (Exception) { ui = null; }
            }
            if (ui == null) return null;
            return ui.Open() ? ui : null;
        }

        /// <summary>
        /// Key map for tests / input glue (the legacy Input reads in Update and InventoryHotkey
        /// call the same methods): Esc closes; W/Up, S/Down, A/Left, D/Right move the slot
        /// selection on the 4 x 2 grid. Returns true when handled (false when closed / unknown).
        /// </summary>
        public bool HandleKey(KeyCode key)
        {
            if (!_visible) return false;
            switch (key)
            {
                case KeyCode.Escape:
                case KeyCode.I:
                    Close();
                    return true;
                case KeyCode.W:
                case KeyCode.UpArrow: MoveSelection(0, -1); return true;
                case KeyCode.S:
                case KeyCode.DownArrow: MoveSelection(0, 1); return true;
                case KeyCode.A:
                case KeyCode.LeftArrow: MoveSelection(-1, 0); return true;
                case KeyCode.D:
                case KeyCode.RightArrow: MoveSelection(1, 0); return true;
                case KeyCode.Alpha1: case KeyCode.Keypad1: SelectSlot(0); return true;
                case KeyCode.Alpha2: case KeyCode.Keypad2: SelectSlot(1); return true;
                case KeyCode.Alpha3: case KeyCode.Keypad3: SelectSlot(2); return true;
                case KeyCode.Alpha4: case KeyCode.Keypad4: SelectSlot(3); return true;
                case KeyCode.Alpha5: case KeyCode.Keypad5: SelectSlot(4); return true;
                case KeyCode.Alpha6: case KeyCode.Keypad6: SelectSlot(5); return true;
                case KeyCode.Alpha7: case KeyCode.Keypad7: SelectSlot(6); return true;
                case KeyCode.Alpha8: case KeyCode.Keypad8: SelectSlot(7); return true;
                default: return false;
            }
        }

        /// <summary>Selects a hotbar slot 0..7 (click on a card). Clamped; repaints when it changes. Clicking the selected slot is a no-op.</summary>
        public void SelectSlot(int slot)
        {
            if (!_visible) return;
            int next = slot < 0 ? 0 : (slot >= InventoryFormat.SlotCount ? InventoryFormat.SlotCount - 1 : slot);
            if (next == _selection) return;
            _selection = next;
            Refresh();
        }

        /// <summary>Moves the selected slot on the 4 x 2 grid (dx ±1, dy ±4; clamped 0..7) and repaints.</summary>
        public void MoveSelection(int dx, int dy)
        {
            if (!_visible) return;
            int next = InventoryFormat.MoveSlot(_selection, dx, dy, InventoryFormat.SlotCount);
            if (next == _selection) return;
            _selection = next;
            Refresh();
        }

        /// <summary>Re-reads Core and repaints every node (no-op before the first Open built the panel). Visible only when open.</summary>
        public void Refresh()
        {
            if (!_uiReady || _panel == null) return;
            GameManager gm = GameManager.Instance;
            bool hasGame = gm != null && gm.State != null && gm.State.player != null;
            _allIngredients.Clear();
            _stackCount = 0;
            _bottleCount = 0;
            _ingredientStacks = 0;
            _ingredientCount = 0;
            if (!hasGame)
            {
                _selection = -1;
            }
            else
            {
                PaintBottleRows(gm, hasGame);
                PaintIngredientRows(gm);
            }
            if (_selection >= InventoryFormat.SlotCount) _selection = InventoryFormat.SlotCount - 1;
            if (!hasGame || _stackCount <= 0) _selection = -1;
            else if (_selection < 0) _selection = 0;
            PaintRows(hasGame);
            PaintHeader(gm, hasGame);
            PaintDetail(gm, hasGame);
        }

        // ------------------------------------------------------------------ painting

        private static int PickInitialSelection(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return -1;
            List<BottleStock> bottles = gm.State.player.bottles;
            if (bottles == null) return -1;
            for (int i = 0; i < bottles.Count; i++)
            {
                BottleStock b = bottles[i];
                if (b != null && b.count > 0) return 0;
            }
            return -1;
        }

        private void PaintBottleRows(GameManager gm, bool hasGame)
        {
            List<BottleStock> bottles = gm.State.player.bottles;
            int slot = 0;
            if (bottles != null)
            {
                for (int i = 0; i < bottles.Count; i++)
                {
                    BottleStock b = bottles[i];
                    if (b == null || b.count <= 0) continue;
                    _stackCount++;
                    _bottleCount += b.count;
                    if (slot >= InventoryFormat.SlotCount) continue;
                    string id = b.productId ?? "";
                    string name = ProductName(gm, id);
                    List<string> ingredientNames = IngredientNames(gm, b.ingredientIds);
                    _rows[slot] = InventoryFormat.MakeBottleRow(slot, id, name, b.qualityPercent, b.packageTier, ingredientNames, b.count, slot == _selection);
                    slot++;
                }
            }
            for (int s = slot; s < InventoryFormat.SlotCount; s++)
            {
                _rows[s] = InventoryFormat.EmptyBottleRow(s, s == _selection);
            }
        }

        private void PaintIngredientRows(GameManager gm)
        {
            List<IngredientStock> ingredients = gm.State.player.ingredients;
            int cap = 0;
            try { cap = gm.IngredientCapacityPerKind; } catch (Exception) { cap = 0; }
            if (ingredients != null)
            {
                for (int i = 0; i < ingredients.Count; i++)
                {
                    IngredientStock s = ingredients[i];
                    if (s == null || s.count <= 0) continue;
                    string id = s.ingredientId ?? "";
                    _allIngredients.Add(InventoryFormat.MakeIngredientRow(id, IngredientName(gm, id), s.count, cap));
                    _ingredientStacks++;
                    _ingredientCount += s.count;
                }
            }
            List<FurnitureStock> furniture = gm.State.player.furnitureItems;
            if (furniture != null)
            {
                for (int i = 0; i < furniture.Count; i++)
                {
                    FurnitureStock f = furniture[i];
                    if (f == null || f.count <= 0) continue;
                    FurnitureItemDef def = FurnitureCatalog.Find(f.furnitureId);
                    string fname = def != null ? def.DisplayName + " [B]" : (f.furnitureId + " [B]");
                    _allIngredients.Add(InventoryFormat.MakeIngredientRow(f.furnitureId, fname, f.count, 0));
                    _ingredientStacks++;
                    _ingredientCount += f.count;
                }
            }
            _ingredientHidden = InventoryFormat.IngredientHidden(_allIngredients.Count, InventoryFormat.IngredientMaxVisible);
            int visible = _allIngredients.Count - _ingredientHidden;
            for (int i = 0; i < _ingredientRows.Length; i++)
            {
                if (i < visible) _ingredientRows[i] = _allIngredients[i];
                else _ingredientRows[i] = default(InventoryIngredientRow);
            }
        }

        private void PaintRows(bool hasGame)
        {
            for (int slot = 0; slot < _slots.Length; slot++)
            {
                SlotWidgets w = _slots[slot];
                if (w == null || w.root == null) continue;
                InventoryBottleRow r = _rows[slot];
                if (w.key != null) w.key.text = InventoryFormat.Keycap(slot);
                if (w.selection != null) SetActiveSafe(w.selection.gameObject, r.isSelected && !r.isEmpty);
                if (w.background != null)
                {
                    Color fill = UiKit.Panel2;
                    if (r.isEmpty) { fill = new Color(fill.r, fill.g, fill.b, 0.55f); }
                    UiKit.Style(w.background, UiKit.Round8(), fill, true);
                }
                if (w.name != null)
                {
                    w.name.text = r.name;
                    w.name.color = r.isEmpty ? UiKit.Muted : UiKit.Cream;
                }
                if (w.meta != null)
                {
                    w.meta.text = r.metaLine;
                    SetActiveSafe(w.meta.gameObject, r.metaLine.Length > 0);
                }
                if (w.quality != null)
                {
                    w.quality.text = r.qualityLabel;
                    w.quality.color = ToneColor(r.qualityTone);
                    SetActiveSafe(w.quality.gameObject, r.qualityLabel.Length > 0);
                }
                if (w.icon != null)
                {
                    if (!r.isEmpty)
                    {
                        Sprite sprite = IconSprites.Get(r.iconId);
                        if (sprite != null)
                        {
                            w.icon.sprite = sprite;
                            w.icon.type = Image.Type.Simple;
                            w.icon.preserveAspect = true;
                            w.icon.color = UiKit.Cream;
                            SetActiveSafe(w.icon.gameObject, true);
                            if (w.glyph != null) SetActiveSafe(w.glyph.gameObject, false);
                        }
                        else
                        {
                            SetActiveSafe(w.icon.gameObject, false);
                            if (w.glyph != null)
                            {
                                w.glyph.text = r.glyph;
                                w.glyph.color = UiKit.Muted;
                                SetActiveSafe(w.glyph.gameObject, true);
                            }
                        }
                    }
                    else
                    {
                        SetActiveSafe(w.icon.gameObject, false);
                        if (w.glyph != null) SetActiveSafe(w.glyph.gameObject, false);
                    }
                }
            }

            for (int i = 0; i < _mixIns.Length; i++)
            {
                MixInWidgets w = _mixIns[i];
                if (w == null || w.root == null) continue;
                bool hasRow = i < _ingredientRows.Length && i < _ingredientStacks - _ingredientHidden;
                SetActiveSafe(w.root, hasRow);
                if (!hasRow) continue;
                InventoryIngredientRow r = _ingredientRows[i];
                if (w.name != null) w.name.text = r.name;
                if (w.count != null) w.count.text = InventoryFormat.CountPrefix + r.stockText;
                if (w.icon != null)
                {
                    Sprite sprite = IconSprites.Get(r.iconId);
                    if (sprite != null)
                    {
                        w.icon.sprite = sprite;
                        w.icon.type = Image.Type.Simple;
                        w.icon.preserveAspect = true;
                        w.icon.color = UiKit.Cream;
                        SetActiveSafe(w.icon.gameObject, true);
                        if (w.glyph != null) SetActiveSafe(w.glyph.gameObject, false);
                    }
                    else
                    {
                        SetActiveSafe(w.icon.gameObject, false);
                        if (w.glyph != null)
                        {
                            w.glyph.text = r.glyph;
                            w.glyph.color = UiKit.Muted;
                            SetActiveSafe(w.glyph.gameObject, true);
                        }
                    }
                }
            }
            if (_emptyBottles != null) SetActiveSafe(_emptyBottles.gameObject, hasGame && (_stackCount == 0 || _stackCount > InventoryFormat.SlotCount));
            if (_emptyMixIns != null) SetActiveSafe(_emptyMixIns.gameObject, hasGame && _ingredientStacks == 0);
            if (_mixInMore != null)
            {
                bool more = _ingredientHidden > 0;
                _mixInMore.text = more ? InventoryFormat.IngredientMoreLine(_ingredientHidden) : "";
                SetActiveSafe(_mixInMore.gameObject, more);
            }
        }

        private void PaintHeader(GameManager gm, bool hasGame)
        {
            if (_title != null) _title.text = InventoryFormat.Title;
            if (_subtitle != null) _subtitle.text = InventoryFormat.Subtitle;
            if (_bottlesHeader != null) _bottlesHeader.text = InventoryFormat.BottlesHeader;
            if (_mixInsHeader != null) _mixInsHeader.text = InventoryFormat.MixInsHeader;
            if (_hint != null) _hint.text = InventoryFormat.Hint;
            if (_detailHint != null) _detailHint.text = InventoryFormat.DetailHint;
            if (_emptyBottles != null)
            {
                _emptyBottles.text = _stackCount > InventoryFormat.SlotCount
                    ? InventoryFormat.ExtraBottlesLine(_stackCount - InventoryFormat.SlotCount)
                    : InventoryFormat.EmptyBottlesLine;
            }
            if (_emptyMixIns != null) _emptyMixIns.text = InventoryFormat.EmptyMixInsLine;
            if (_capacity != null)
            {
                int slotsTotal = InventoryFormat.SlotCount;
                if (hasGame && gm.Config != null && gm.Config.hotbarSlots > 0) slotsTotal = gm.Config.hotbarSlots;
                _capacity.text = InventoryFormat.CapacityLine(_stackCount, slotsTotal, _bottleCount, _ingredientCount);
            }
            if (_wallet != null)
            {
                int clean = hasGame ? gm.State.player.cleanCash : 0;
                int dirty = hasGame ? gm.State.player.dirtyCash : 0;
                _wallet.text = InventoryFormat.WalletLine(clean, dirty);
            }
        }

        private void PaintDetail(GameManager gm, bool hasGame)
        {
            bool hasRow = hasGame && _selection >= 0 && _selection < _stackCount && _selection < _rows.Length && !_rows[_selection].isEmpty;
            if (!hasRow)
            {
                bool emptySlot = hasGame && _selection >= 0;
                if (_detailName != null) _detailName.text = emptySlot ? InventoryFormat.EmptySlotDetailName : InventoryFormat.EmptyDetailName;
                if (_detailMeta != null) _detailMeta.text = emptySlot ? InventoryFormat.EmptySlotDetailMeta : InventoryFormat.EmptyDetailMeta;
                if (_detailMixIns != null) _detailMixIns.text = "";
                if (_detailCount != null) _detailCount.text = "";
                if (_detailIcon != null) SetActiveSafe(_detailIcon.gameObject, false);
                if (_detailGlyph != null) SetActiveSafe(_detailGlyph.gameObject, false);
                return;
            }

            InventoryBottleRow row = _rows[_selection];
            List<BottleStock> bottles = gm.State.player.bottles;
            BottleStock stack = null;
            int seen = 0;
            if (bottles != null)
            {
                for (int i = 0; i < bottles.Count; i++)
                {
                    BottleStock b = bottles[i];
                    if (b == null || b.count <= 0) continue;
                    if (seen == _selection) { stack = b; break; }
                    seen++;
                }
            }
            if (stack == null)
            {
                if (_detailName != null) _detailName.text = row.name;
                if (_detailMeta != null) _detailMeta.text = "";
                if (_detailMixIns != null) _detailMixIns.text = "";
                if (_detailCount != null) _detailCount.text = "";
                return;
            }

            string effectName = "";
            int worth = -1;
            try
            {
                MixResult result = MixCalculator.EvaluateAtTick(stack.ToMixedBatch(), gm.Config, gm.Catalog, gm.State.tickIndex);
                if (result != null && result.valid)
                {
                    string effectId = !string.IsNullOrEmpty(result.resolvedEffectId) ? result.resolvedEffectId : result.dominantEffectId;
                    effectName = EffectLabel(gm.Catalog, effectId);
                    worth = result.price;
                }
            }
            catch (Exception) { /* detail strip is cosmetic: never break the screen on evaluation */ }

            if (_detailName != null) _detailName.text = row.name;
            if (_detailMeta != null) _detailMeta.text = InventoryFormat.DetailMetaLine(row.tierLabel, row.qualityPercent, effectName, worth);
            List<string> mixInParts = IngredientParts(gm, stack.ingredientIds);
            if (_detailMixIns != null) _detailMixIns.text = InventoryFormat.DetailMixInsLine(mixInParts);
            if (_detailCount != null) _detailCount.text = InventoryFormat.DetailCountLine(stack.count);

            Sprite sprite = IconSprites.Get(row.iconId);
            if (sprite != null)
            {
                if (_detailIcon != null)
                {
                    _detailIcon.sprite = sprite;
                    _detailIcon.type = Image.Type.Simple;
                    _detailIcon.preserveAspect = true;
                    _detailIcon.color = UiKit.Cream;
                    SetActiveSafe(_detailIcon.gameObject, true);
                }
                if (_detailGlyph != null) SetActiveSafe(_detailGlyph.gameObject, false);
            }
            else
            {
                if (_detailIcon != null) SetActiveSafe(_detailIcon.gameObject, false);
                if (_detailGlyph != null)
                {
                    _detailGlyph.text = row.glyph;
                    SetActiveSafe(_detailGlyph.gameObject, true);
                }
            }
        }

        // ------------------------------------------------------------------ core helpers (read-only)

        private static string ProductName(GameManager gm, string id)
        {
            if (gm != null && gm.Catalog != null && !string.IsNullOrEmpty(id))
            {
                ProductData p = gm.Catalog.FindProduct(id);
                if (p != null && !string.IsNullOrEmpty(p.displayName)) return p.displayName;
            }
            return id ?? "";
        }

        private static string IngredientName(GameManager gm, string id)
        {
            if (gm != null && gm.Catalog != null && !string.IsNullOrEmpty(id))
            {
                IngredientData d = gm.Catalog.FindIngredient(id);
                if (d != null && !string.IsNullOrEmpty(d.displayName)) return d.displayName;
            }
            return id ?? "";
        }

        private static string EffectLabel(WorldCatalog catalog, string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return "";
            if (catalog != null)
            {
                EffectData e = catalog.FindEffect(effectId);
                if (e != null && !string.IsNullOrEmpty(e.displayName)) return e.displayName;
            }
            return effectId;
        }

        private static List<string> IngredientNames(GameManager gm, List<string> ids)
        {
            List<string> names = new List<string>();
            if (ids == null) return names;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id)) continue;
                string n = IngredientName(gm, id);
                names.Add(n.Length > 0 ? n : id);
            }
            return names;
        }

        /// <summary>"Energy Drink ×1", "Hot Sauce ×1" … one part per ingredient occurrence in pour order.</summary>
        private static List<string> IngredientParts(GameManager gm, List<string> ids)
        {
            List<string> parts = new List<string>();
            if (ids == null) return parts;
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                if (string.IsNullOrEmpty(id)) continue;
                string n = IngredientName(gm, id);
                parts.Add((n.Length > 0 ? n : id) + " ×1");
            }
            return parts;
        }

        private static Color ToneColor(string tone)
        {
            switch (tone)
            {
                case "green": return UiKit.Green;
                case "cream": return UiKit.Cream;
                case "amber": return UiKit.Amber;
                default: return UiKit.Muted;
            }
        }

        // ------------------------------------------------------------------ timeScale ownership (SleepSummaryUI / SaveLoadUI contract)

        private void AcquireTimeScale()
        {
            if (_ownsTimeScale) return;
            _inheritedExternalOwner = UIScreenStack.ExternalTimeScaleOwner;
            _ownsTimeScale = true;
            UIScreenStack.ExternalTimeScaleOwner = true;
            Time.timeScale = 0f;
        }

        private void ReleaseTimeScale()
        {
            if (!_ownsTimeScale) return;
            _ownsTimeScale = false;
            bool inherited = _inheritedExternalOwner;
            _inheritedExternalOwner = false;
            if (inherited && UIScreenStack.ExternalTimeScaleOwner && UIScreenStack.AnyOtherPausingScreen(this))
            {
                return;
            }
            UIScreenStack.ExternalTimeScaleOwner = false;
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ UI build

        private void EnsureUi()
        {
            if (_uiReady && _panel != null) return;
            BuildRuntimePanel();
        }

        /// <summary>Builds the inventory panel in code under this transform (idempotent): INV_Panel > INV_Dimmer + INV_Card (see the class summary for every node and rect).</summary>
        public void BuildRuntimePanel()
        {
            if (_uiReady && _panel != null) return;
            GameObject panel = UiKit.NewUiObject(RuntimePanelName, transform);
            _panel = panel;
            UiKit.Stretch(UiKit.RectOf(panel));

            _dimmer = UiKit.MakeStretchedImage(panel.transform, DimmerName, null, BackdropColor, true);
            _card = UiKit.MakeSizedImage(panel.transform, CardName, UiKit.Round16(), FrameColor, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH, true);
            Transform ct = _card.transform;
            _outline = UiKit.MakeStretchedImage(ct, OutlineName, UiKit.Outline16(), new Color(UiKit.Line.r, UiKit.Line.g, UiKit.Line.b, 0.6f));
            _accent = UiKit.MakeImage(ct, AccentName, null, UiKit.Amber, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -AccentHeight), Vector2.zero, false);

            // ---- header
            _title = UiKit.MakeText(ct, TitleName, InventoryFormat.Title, 34, UiKit.Amber, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, Pad, -16f, 700f, 46f);
            _subtitle = UiKit.MakeText(ct, SubtitleName, InventoryFormat.Subtitle, 18, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, Pad + 2f, -62f, 700f, 26f);
            Image closeChip = UiKit.MakeSizedImage(ct, CloseName, UiKit.Pill(), UiKit.Panel2, 1f, 1f, 1f, 1f, -Pad, -22f, 132f, 44f, true);
            _closeButton = closeChip.gameObject.AddComponent<Button>();
            _closeLabel = UiKit.MakeText(closeChip.transform, CloseLabelName, InventoryFormat.CloseLabel, 16, UiKit.Cream, true, TextAnchor.MiddleCenter, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_closeLabel.gameObject), 4f, 2f, 4f, 2f);
            Image walletChip = UiKit.MakeSizedImage(ct, WalletChipName, UiKit.Pill(), UiKit.Panel2, 1f, 1f, 1f, 1f, -(Pad + 144f), -22f, 380f, 44f, false);
            _wallet = UiKit.MakeText(walletChip.transform, WalletName, "", 16, UiKit.Cream, true, TextAnchor.MiddleCenter, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            UiKit.Stretch(UiKit.RectOf(_wallet.gameObject), 14f, 2f, 14f, 2f);
            _capacity = UiKit.MakeText(ct, CapacityName, "", 16, UiKit.Muted, true, TextAnchor.MiddleRight, 1f, 1f, 1f, 1f, -Pad, -72f, 900f, 24f);

            // ---- bottles: 4 x 2 slot cards
            _bottlesHeader = UiKit.MakeText(ct, BottlesHeaderName, InventoryFormat.BottlesHeader, 14, UiKit.Amber, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, GridX, -104f, GridW, 22f);
            for (int i = 0; i < InventoryFormat.SlotCount; i++)
            {
                int col = i % InventoryFormat.GridColumns;
                int row = i / InventoryFormat.GridColumns;
                string node = SlotPrefix + (i + 1);
                float x = GridX + col * (SlotW + SlotGap);
                float y = GridY - row * (SlotH + SlotGap);
                Image bg = UiKit.MakeSizedImage(ct, node, UiKit.Round8(), UiKit.Panel2, 0f, 1f, 0f, 1f, x, y, SlotW, SlotH, true);
                Button btn = bg.gameObject.AddComponent<Button>();
                Image selection = UiKit.MakeImage(bg.transform, node + SelectSuffix, UiKit.Outline16(), UiKit.Amber, Vector2.zero, new Vector2(1f, 1f), Vector2.zero, Vector2.zero, false);
                selection.gameObject.SetActive(false);
                Text key = UiKit.MakeText(bg.transform, node + KeySuffix, InventoryFormat.Keycap(i), 12, UiKit.Muted, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 8f, -6f, 20f, 18f);
                Text quality = UiKit.MakeText(bg.transform, node + QualitySuffix, "", 12, UiKit.Cream, true, TextAnchor.MiddleRight, 1f, 1f, 1f, 1f, -8f, -6f, 56f, 18f);
                Image icon = UiKit.MakeSizedImage(bg.transform, node + IconSuffix, null, UiKit.Cream, 0f, 1f, 0f, 1f, 10f, -30f, 40f, 40f, false);
                icon.gameObject.SetActive(false);
                Text glyph = UiKit.MakeText(bg.transform, node + GlyphSuffix, "", 16, UiKit.Muted, true, TextAnchor.MiddleCenter, 0f, 1f, 0f, 1f, 10f, -30f, 40f, 40f);
                Text name = UiKit.MakeText(bg.transform, node + NameSuffix, "", 15, UiKit.Cream, true, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, 58f, -28f, 108f, 40f, true);
                name.verticalOverflow = VerticalWrapMode.Truncate;
                Text meta = UiKit.MakeText(bg.transform, node + MetaSuffix, "", 12, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 10f, -98f, 156f, 18f);
                SlotWidgets w = new SlotWidgets();
                w.root = bg.gameObject;
                w.button = btn;
                w.background = bg;
                w.selection = selection;
                w.key = key;
                w.quality = quality;
                w.icon = icon;
                w.glyph = glyph;
                w.name = name;
                w.meta = meta;
                _slots[i] = w;
            }
            _emptyBottles = UiKit.MakeText(ct, EmptyBottlesName, InventoryFormat.EmptyBottlesLine, 15, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, GridX, GridY - GridH - 6f, GridW, 22f);

            // ---- mix-ins: right column panel with up to 10 rows
            _mixInsHeader = UiKit.MakeText(ct, MixInsHeaderName, InventoryFormat.MixInsHeader, 14, UiKit.Amber, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, ColX, -104f, ColW, 22f);
            _mixInsPanel = UiKit.MakeSizedImage(ct, MixInsPanelName, UiKit.Round8(), UiKit.Panel, 0f, 1f, 0f, 1f, ColX, MixInPanelY, ColW, MixInPanelH, false);
            Transform mt = _mixInsPanel.transform;
            for (int i = 0; i < InventoryFormat.IngredientMaxVisible; i++)
            {
                string node = MixInPrefix + (i + 1);
                GameObject rowGo = UiKit.NewUiObject(node, mt);
                UiKit.Place(UiKit.RectOf(rowGo), 0f, 1f, 0f, 1f, 10f, MixInRowTop - i * MixInRowPitch, ColW - 20f, MixInRowH);
                Image icon = UiKit.MakeSizedImage(rowGo.transform, node + IconSuffix, null, UiKit.Cream, 0f, 0.5f, 0f, 0.5f, 0f, 0f, MixInIconSize, MixInIconSize, false);
                icon.gameObject.SetActive(false);
                Text glyph = UiKit.MakeText(rowGo.transform, node + GlyphSuffix, "", 12, UiKit.Muted, true, TextAnchor.MiddleCenter, 0f, 0.5f, 0f, 0.5f, 0f, 0f, MixInIconSize, MixInIconSize);
                Text name = UiKit.MakeText(rowGo.transform, node + NameSuffix, "", 15, UiKit.Cream, false, TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, 40f, 0f, 280f, 24f);
                Text count = UiKit.MakeText(rowGo.transform, node + CountSuffix, "", 15, UiKit.Amber, true, TextAnchor.MiddleRight, 1f, 0.5f, 1f, 0.5f, -6f, 0f, 120f, 24f);
                MixInWidgets w = new MixInWidgets();
                w.root = rowGo;
                w.icon = icon;
                w.glyph = glyph;
                w.name = name;
                w.count = count;
                _mixIns[i] = w;
            }
            _mixInMore = UiKit.MakeText(mt, MixInMoreName, "", 14, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 38f, MixInRowTop - (InventoryFormat.IngredientMaxVisible - 1) * MixInRowPitch, ColW - 48f, MixInRowH);
            _mixInsPanel.gameObject.SetActive(true);
            _mixInMore.gameObject.SetActive(false);
            _emptyMixIns = UiKit.MakeText(mt, EmptyMixInsName, InventoryFormat.EmptyMixInsLine, 15, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 16f, -14f, ColW - 32f, 24f);
            _emptyMixIns.gameObject.SetActive(false);

            // ---- detail strip
            _detailPanel = UiKit.MakeSizedImage(ct, DetailName, UiKit.Round8(), UiKit.Panel, 0f, 1f, 0f, 1f, DetailX, DetailY, DetailW, DetailH, false);
            Transform dt = _detailPanel.transform;
            _detailIcon = UiKit.MakeSizedImage(dt, DetailIconName, null, UiKit.Cream, 0f, 1f, 0f, 1f, 24f, -20f, DetailIconSize, DetailIconSize, false);
            _detailIcon.gameObject.SetActive(false);
            _detailGlyph = UiKit.MakeText(dt, DetailGlyphName, "", 24, UiKit.Muted, true, TextAnchor.MiddleCenter, 0f, 1f, 0f, 1f, 24f, -20f, DetailIconSize, DetailIconSize);
            _detailGlyph.gameObject.SetActive(false);
            _detailName = UiKit.MakeText(dt, DetailNameName, InventoryFormat.EmptyDetailName, 24, UiKit.Cream, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 104f, -14f, 1000f, 32f);
            _detailMeta = UiKit.MakeText(dt, DetailMetaName, InventoryFormat.EmptyDetailMeta, 16, UiKit.Amber, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 104f, -50f, 1090f, 24f);
            _detailMixIns = UiKit.MakeText(dt, DetailMixInsName, "", 16, UiKit.Cream, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 104f, -80f, 1090f, 24f);
            _detailCount = UiKit.MakeText(dt, DetailCountName, "", 16, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 104f, -110f, 1090f, 24f);
            _detailHint = UiKit.MakeText(dt, DetailHintName, InventoryFormat.DetailHint, 14, UiKit.Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 24f, -194f, 1180f, 20f);

            // ---- footer
            _hint = UiKit.MakeText(ct, HintName, InventoryFormat.Hint, 17, UiKit.Muted, false, TextAnchor.MiddleCenter, 0.5f, 0f, 0.5f, 0f, 0f, 20f, 700f, 26f);

            _uiReady = true;
            _buttonsBound = false;
            BindButtons();
            UiTransition.Deactivate(_panel);
        }

        private void BindButtons()
        {
            if (_buttonsBound) return;
            if (_closeButton != null)
            {
                if (_closeAction == null) _closeAction = delegate { Close(); };
                _closeButton.onClick.RemoveListener(_closeAction);
                _closeButton.onClick.AddListener(_closeAction);
            }
            for (int i = 0; i < _slots.Length; i++)
            {
                SlotWidgets w = _slots[i];
                if (w == null || w.button == null) continue;
                if (_slotActions[i] == null)
                {
                    int slot = i;
                    _slotActions[i] = delegate { SelectSlot(slot); };
                }
                w.button.onClick.RemoveListener(_slotActions[i]);
                w.button.onClick.AddListener(_slotActions[i]);
            }
            _buttonsBound = true;
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (_closeButton != null && _closeAction != null) _closeButton.onClick.RemoveListener(_closeAction);
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] != null && _slots[i].button != null && _slotActions[i] != null) _slots[i].button.onClick.RemoveListener(_slotActions[i]);
            }
        }

        private void BringToFront()
        {
            if (_panel == null || _panel.transform == null) return;
            _panel.transform.SetAsLastSibling();
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }
}
