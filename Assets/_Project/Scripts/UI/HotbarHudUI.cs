using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Phase 1 HUD — the bottom 8-slot hotbar + the prompt keycap badge (runtime-built uGUI, no
    /// prefab nodes needed). One component on the always-active HUD_Canvas root next to
    /// HudController / WorldCycleHud / HudToastUI (SceneWiringBuilder: Add&lt;HotbarHudUI&gt;(hud, ctx),
    /// like PhoneTabsUI / PauseMenuUI) — or anywhere: when the component has no Canvas ancestor it
    /// builds its own ScreenSpaceOverlay canvas child (sort 100, 1920×1080, match 0.5).
    ///
    /// The view-model is the pure HotbarFormat (UL.Gameplay, BCL): PlayerProgress.bottles
    /// (BottleStock stacks of pack units) + BalanceConfig.hotbarSlots / itemStackLimit /
    /// shakeQualityHigh, shown as an 8-cell bottom-centre strip above the HUD_Prompt pill
    /// (HUD_Prompt occupies y 48..116 from the bottom; the hotbar sits at y = 124):
    ///   HUD_Hotbar                 bottom-centre, 584 × 102 at (0, 124)
    ///     HUD_Pouch                ingredient pouch strip, child of HUD_Hotbar, 584 × 34 at (0, 108)
    ///                              (= RootHeight 102 + PouchGap 6 -> HUD y 232..266, above the hotbar)
    ///       HUD_Pouch_Outline      ui_outline_16 #3A322C
    ///       HUD_Pouch_Caption      "MIX-INS" (10 Bold muted, left)
    ///       HUD_Pouch_Chip_1..6    carried-ingredient chips (stack order)
    ///         HUD_Pouch_Chip_N_Icon   20 × 20 icon (IconSprites.Get(ingredientId), cream)
    ///         HUD_Pouch_Chip_N_Count  "×3" (12 Bold amber)
    ///       HUD_Pouch_More         "+N" (11 Bold muted, right) when more than 6 distinct ingredients
    ///     HUD_Hotbar_Capacity      "5 / 8 slots" (11 pt muted, top-right above the panel)
    ///     HUD_Hotbar_Panel         ui_round_8 #1C1815 α0.92, 584 × 80 + HUD_Hotbar_Outline (ui_outline_16 #3A322C)
    ///       HUD_Hotbar_Slot_1..8   64 × 64 ui_round_8 #14110F α0.92, 8 px gaps (x = 8 + i·72, y = -8)
    ///         HUD_Hotbar_Slot_N_Selected   ui_outline_16 #FFD27A, active only on the selected / last-changed cell
    ///         HUD_Hotbar_Key_N     18 × 18 ui_round_8 #3A322C pill, top-left (+4, -4) -> HUD_Hotbar_Key_N_Text digit 1..8 (12 Bold cream)
    ///         HUD_Hotbar_Icon_N    product icon sprite 26 × 26 at top-centre (0, -5): IconSprites.Get(productId),
    ///                              cream (amber while the cell is selected); hidden when empty / no sprite
    ///         HUD_Hotbar_Label_N   product short label (9 Bold cream, bottom band y 22..33, ≤ 10 chars) when an
    ///                              icon is shown; 11 Bold centred at y +4 (old look) when the sprite is missing
    ///         HUD_Hotbar_Tier_N    "L" / "B" / "J" / "Br" (10 Bold, top-right, tier colour)
    ///         HUD_Hotbar_Count_N   "×5" or "20/20" (14 Bold amber, bottom-right)
    ///         HUD_Hotbar_Bar_N     quality bar track 48 × 4 ui_round_8 #0F0D0C α0.85 under the cell (y = -6)
    ///           HUD_Hotbar_Bar_N_Fill   width = Fill01 × 48 px, #9AD6A0 (quality ≥ 100 %) or #FFD27A (< 100 %)
    ///   Empty cells: dimmed to HotbarFormat.EmptyAlpha (0.35) with just the keycap digit; label / count /
    ///   tier / bar / icon hidden. Count colour amber for non-empty cells. Cell vertical bands (64 px):
    ///   icon -5..-31, label -31..-42, count -42..-58, quality bar under the cell (-6); keycap 4..22 and
    ///   tier 42..60 sit in the top row (the icon is drawn UNDER the keycap / tier / label).
    ///
    /// Ingredient pouch (HUD_Pouch): a compact strip above the hotbar (child of HUD_Hotbar, so it scales
    /// with the HUD scale and hides with the title gate / no-game collapse) showing the carried ingredients
    /// (GameManager.Ingredients) in acquisition order — up to 6 chips (icon + "×N") + "+N" overflow. It
    /// is visible only while the hotbar is visible AND at least one ingredient chip exists; it refreshes
    /// in RefreshNow() and immediately on GameEvents.OnIngredientsChanged (HandleIngredientsChanged ->
    /// RefreshPouch, no throttle), and re-evaluates on OnStateReplaced (via RefreshNow). Read-outs:
    /// PouchRoot, PouchVisible, Pouch (last PouchView).
    ///
    /// Prompt keycap badge (HUD_Keycap): a 34 × 34 ui_round_8 amber #FFD27A pill with #0F0D0C 20 Bold
    /// key text (the HudController.InteractKeyHint, default "E"), parented next to the HUD_Prompt pill
    /// (same parent + anchors) at its left: (KeycapAnchorX/KeycapAnchorY of the pill = (-385, 82) for
    /// the prefab's 720 × 68 pill at (0, 48)). Shown only while HudController.PromptVisible (the
    /// prompt pill is active) and while the hotbar is visible; while the badge owns the key it sets
    /// HudController.PromptKeycapOwned = true so the pill text reads "Talk to Darla" without the
    /// "[E] " prefix (HotbarFormat.PromptWithoutKeycap / HudFormat.Prompt("", prompt)). If there is no
    /// HudController / prompt root, no badge is built (nothing throws).
    ///
    /// Access tab (Phase 4): the HUD_Hotbar root's localScale follows AccessibilityState.HudScale
    /// (GameSettingsRules.EffectiveHudScale, 0.8..1.2, default 1) on Awake / OnEnable / AccessibilityState.Changed;
    /// the root pivot is bottom-centre, so the strip grows up/out without moving its anchor. HUD_Keycap lives
    /// on the HudController prompt pill and is not scaled here.
    ///
    /// Visibility: collapsed (CanvasGroup alpha 0 + root inactive, IsVisible == false) when there is no
    /// GameManager / state / player (title screen, before NewGame) — HotbarFormat.IsVisible(gm).
    /// Refresh: RefreshNow() pulls the view-model once; Update throttles a data refresh to
    /// RefreshInterval (0.25 s, unscaled time) and checks the badge visibility every frame; OnEnable
    /// subscribes GameEvents.OnStateReplaced / OnWorldEvent / OnBottlesChanged → immediate refresh
    /// (OnDisable unsubscribes, collapses and hides the badge). Read-only: never writes WorldState,
    /// takes no input (Phase 1 — slot selection is Core-side later), never touches Time.timeScale,
    /// never joins WorldTicker.pauseWhileOpen (pure Layer 0 HUD).
    ///
    /// UNITY-UNVERIFIED (no Editor here): the actual rendered layout / sprite slicing, the badge
    /// placement against the real prefab rects, and play-mode behaviour are validated only by the
    /// real-DLL csc compile (UL.UI) + the pure HotbarFormat tests (Tools/HandsVerifier).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Hotbar HUD")]
    public sealed class HotbarHudUI : MonoBehaviour
    {
        // ------------------------------------------------------------------ layout constants (px, reference 1920×1080)

        public const int SlotCount = HotbarFormat.MaxSlots;          // 8 cells
        public const float SlotSize = 64f;
        public const float SlotGap = 8f;
        public const float PanelPadding = 8f;
        public const float PanelWidth = SlotCount * SlotSize + (SlotCount - 1) * SlotGap + 2f * PanelPadding; // 584
        public const float PanelHeight = 80f;
        public const float CaptionHeight = 18f;
        public const float CaptionGap = 4f;
        public const float RootHeight = CaptionHeight + CaptionGap + PanelHeight; // 102
        public const float HotbarBottomY = 124f;                     // bottom edge; HUD_Prompt sits at y 48..116
        public const float KeycapSize = 18f;
        public const float KeycapInset = 4f;
        public const float LabelFontSize = 11f;
        public const float QualityBarWidth = HotbarFormat.QualityBarWidth;   // 48
        public const float QualityBarHeight = 4f;
        public const float QualityBarY = -6f;
        public const float KeycapBadgeSize = 34f;
        public const float KeycapBadgeGap = 8f;
        public const float RefreshInterval = 0.25f;
        public const float IconSize = 26f;
        public const float IconTopY = -5f;
        public const float IconLabelFontSize = 9f;
        public const float IconLabelY = 22f;
        public const float IconLabelHeight = 11f;
        public const float LabelHeight = 16f;
        public const float LabelY = 4f;
        public const float PouchWidth = PanelWidth;                       // 584
        public const float PouchY = RootHeight + HotbarFormat.PouchGap;  // 108 inside HUD_Hotbar -> HUD y 232..266
        public const int PouchMaxChips = HotbarFormat.PouchMaxChips;     // 6
        public const float PouchChipIconSize = 20f;
        public const float PouchChipStartX = 74f;
        public const float PouchChipPitch = 76f;
        public const float PouchChipWidth = 52f;
        public const float PouchCaptionX = 10f;
        public const float PouchCaptionWidth = 60f;
        public const float PanelAlpha = 0.92f;
        public const float CellAlpha = 0.92f;
        public const float EmptyCellAlpha = 0.55f;

        // node names (main / Mika can Find() them on HUD_Canvas)
        public const string RootName = "HUD_Hotbar";
        public const string CapacityName = "HUD_Hotbar_Capacity";
        public const string PanelName = "HUD_Hotbar_Panel";
        public const string OutlineName = "HUD_Hotbar_Outline";
        public const string SlotNodePrefix = "HUD_Hotbar_Slot_";     // + "1".."8"
        public const string SelectedSuffix = "_Selected";
        public const string KeycapNodePrefix = "HUD_Hotbar_Key_";    // + "1".."8"
        public const string KeycapTextSuffix = "_Text";
        public const string IconNodePrefix = "HUD_Hotbar_Icon_";
        public const string LabelNodePrefix = "HUD_Hotbar_Label_";
        public const string TierNodePrefix = "HUD_Hotbar_Tier_";
        public const string CountNodePrefix = "HUD_Hotbar_Count_";
        public const string BarNodePrefix = "HUD_Hotbar_Bar_";
        public const string BarFillSuffix = "_Fill";
        public const string KeycapBadgeName = "HUD_Keycap";
        public const string KeycapBadgeTextName = "HUD_Keycap_Text";
        public const string OwnCanvasName = "HUD_Hotbar_Canvas";
        public const string PouchName = "HUD_Pouch";
        public const string PouchOutlineName = "HUD_Pouch_Outline";
        public const string PouchCaptionName = "HUD_Pouch_Caption";
        public const string PouchChipPrefix = "HUD_Pouch_Chip_";       // + "1".."6"
        public const string PouchChipIconSuffix = "_Icon";
        public const string PouchChipCountSuffix = "_Count";
        public const string PouchMoreName = "HUD_Pouch_More";

        // runtime-built nodes
        private RectTransform _root;
        private CanvasGroup _group;
        private Image _panel;
        private Image _outline;
        private Text _caption;
        private Image[] _cellBack;
        private Image[] _cellSelected;
        private Image[] _cellKeycap;
        private Image[] _cellIcon;
        private string[] _cellIconId;
        private Text[] _keyText;
        private Text[] _label;
        private Text[] _tier;
        private Text[] _count;
        private Image[] _barTrack;
        private Image[] _barFill;
        private RectTransform _badgeRoot;
        private GameObject _badgeGo;
        private Image _badgeBack;
        private Text _badgeText;
        private string _badgeKey = "";
        private RectTransform _pouchRoot;
        private RectTransform[] _pouchChip;
        private Image[] _pouchChipIcon;
        private Text[] _pouchChipCount;
        private Text _pouchMore;
        private PouchView _pouch;
        private bool _pouchShown;

        // state
        private Transform _parentOverride;
        private HudController _hud;
        private List<HotbarSlot> _slots;
        private List<HotbarSlot> _previous;
        private int _selected;
        private float _timer;
        private bool _built;
        private bool _visible;
        private float _hudScale = 1f;
        private bool _subscribed;
        private bool _badgeOwned;
        private float _nextHudSearch;

        /// <summary>True while the hotbar strip is shown (false = collapsed: no GameManager / state / player, component disabled, or title screen).</summary>
        public bool IsVisible { get { return _visible; } }

        /// <summary>Root of the runtime-built strip (HUD_Hotbar; null before the first build).</summary>
        public RectTransform Root { get { return _root; } }

        /// <summary>HUD scale last applied to Root.localScale (AccessibilityState.HudScale, 0.8..1.2; default 1).</summary>
        public float HudScale { get { return _hudScale; } }

        /// <summary>The runtime-built keycap badge (HUD_Keycap; null until a HudController with a prompt pill is found).</summary>
        public GameObject KeycapBadge { get { return _badgeGo; } }

        /// <summary>Last view-model applied to the cells (null while collapsed / before the first refresh).</summary>
        public List<HotbarSlot> Slots { get { return _slots; } }

        /// <summary>Root of the runtime-built ingredient pouch strip (HUD_Pouch; child of HUD_Hotbar; null before the first build).</summary>
        public RectTransform PouchRoot { get { return _pouchRoot; } }

        /// <summary>True while the pouch strip is actually on screen: hotbar visible AND at least one carried-ingredient chip.</summary>
        public bool PouchVisible { get { return _visible && _pouchShown; } }

        /// <summary>Last ingredient pouch view-model (never null after the first build; empty view = not visible).</summary>
        public PouchView Pouch { get { return _pouch; } }

        /// <summary>True when cell <paramref name="i"/> currently draws a product icon sprite (false: empty cell, no sprite, or out of range).</summary>
        public bool CellHasIcon(int i)
        {
            if (i < 0 || i >= SlotCount || _cellIcon == null || _cellIconId == null) return false;
            return _cellIcon[i] != null && !string.IsNullOrEmpty(_cellIconId[i]);
        }

        /// <summary>Product id of the icon shown in cell <paramref name="i"/> ("" when the cell has no icon / is out of range).</summary>
        public string CellIconId(int i)
        {
            if (i < 0 || i >= SlotCount || _cellIconId == null) return "";
            return _cellIconId[i] ?? "";
        }

        /// <summary>0-based index of the cell with the amber outline (selected / last-changed slot).</summary>
        public int SelectedIndex { get { return _selected; } }

        /// <summary>Optional explicit HudController (else auto-found on this object / in the scene).</summary>
        public HudController Hud
        {
            get { return _hud; }
            set { _hud = value; _badgeKey = ""; }
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            EnsureBuilt();
            ApplyHudScale();
            RefreshNow();
        }

        private void OnEnable()
        {
            AccessibilityState.Changed += ApplyHudScale;
            ApplyHudScale();
            Subscribe();
            RefreshNow();
        }

        private void OnDisable()
        {
            AccessibilityState.Changed -= ApplyHudScale;
            Unsubscribe();
            SetVisible(false);
            if (_badgeGo != null && _badgeGo.activeSelf) _badgeGo.SetActive(false);
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_badgeOwned && _hud != null) _hud.PromptKeycapOwned = false;
            _badgeOwned = false;
            if (_badgeGo != null)
            {
                if (Application.isPlaying) Destroy(_badgeGo);
                else DestroyImmediate(_badgeGo);
                _badgeGo = null;
                _badgeRoot = null;
            }
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root.gameObject);
                else DestroyImmediate(_root.gameObject);
                _root = null;
            }
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (_visible && UIScreenStack.CurrentLayer == UILayer.WorldHud && !UIScreenStack.ClosedThisFrame && !Underlord.Gameplay.MinigameDirector.IsActive)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SetSelected(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SetSelected(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SetSelected(2);
                else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SetSelected(3);
                else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) SetSelected(4);
                else if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) SetSelected(5);
                else if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) SetSelected(6);
                else if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) SetSelected(7);
            }
#endif
            UpdateBadge();
            _timer += Time.unscaledDeltaTime;
            if (_timer >= RefreshInterval) RefreshNow();
        }

        // ------------------------------------------------------------------ Access tab (HUD scale)

        /// <summary>
        /// Access tab (Phase 4): applies AccessibilityState.HudScale (0.8..1.2, default 1) to the HUD_Hotbar
        /// root's localScale. Runs in Awake, OnEnable and on AccessibilityState.Changed. Never touches prefab
        /// layout values or the parent CanvasScaler.
        /// </summary>
        private void ApplyHudScale()
        {
            float scale = GameSettingsRules.EffectiveHudScale(AccessibilityState.HudScale);
            _hudScale = scale;
            if (_root != null) _root.localScale = new Vector3(scale, scale, 1f);
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Finds the HotbarHudUI under <paramref name="canvas"/> (on the canvas object or any child) or
        /// adds one to the canvas object (Awake builds and refreshes when it is active). Null canvas -> null.
        /// </summary>
        public static HotbarHudUI EnsureInstance(Transform canvas)
        {
            if (canvas == null) return null;
            HotbarHudUI existing = canvas.GetComponent<HotbarHudUI>();
            if (existing == null) existing = canvas.GetComponentInChildren<HotbarHudUI>(true);
            if (existing != null) return existing;
            return canvas.gameObject.AddComponent<HotbarHudUI>();
        }

        /// <summary>
        /// Programmatic setup (scene wiring / tests): parent for the built strip (null = this transform)
        /// and an optional HudController for the keycap badge (null = auto-find). Call before the first
        /// refresh / activation for a deterministic build; an already-built strip keeps its parent.
        /// </summary>
        public void Configure(Transform parent, HudController hud = null)
        {
            if (parent != null && !ReferenceEquals(parent, transform)) _parentOverride = parent;
            if (hud != null) { _hud = hud; _badgeKey = ""; }
        }

        /// <summary>
        /// Re-reads the view-model (HotbarFormat.Slots(GameManager.Instance)) and paints the 8 cells +
        /// the capacity caption, collapses when there is no game / state / player, and updates the
        /// keycap badge. Never throws; resets the 0.25 s refresh timer.
        /// </summary>
        public void RefreshNow()
        {
            _timer = 0f;
            EnsureBuilt();
            GameManager gm = GameManager.Instance;
            List<HotbarSlot> slots = HotbarFormat.Slots(gm);
            if (slots == null)
            {
                _slots = null;
                _previous = null;
                ClearIcons();
                SetVisible(false);
                ApplyPouch(null);
                UpdateBadge();
                return;
            }
            _slots = slots;
            _selected = HotbarFormat.NextSelected(_previous, slots, _selected);
            _previous = slots;
            if (_caption != null)
            {
                string cap = HotbarFormat.CapacityLine(gm);
                if (_caption.text != cap) _caption.text = cap;
            }
            Apply(slots);
            SetVisible(true);
            RefreshPouch(gm);
            UpdateBadge();
        }

        /// <summary>
        /// Re-reads the ingredient pouch view-model (HotbarFormat.Pouch(GameManager.Instance)) and
        /// repaints HUD_Pouch immediately (no throttle). Called by RefreshNow() and by
        /// GameEvents.OnIngredientsChanged so a purchase / consume shows on the HUD at once. Never throws.
        /// </summary>
        public void RefreshPouch()
        {
            RefreshPouch(GameManager.Instance);
        }

        /// <summary>Moves the amber selection outline to a 0-based cell (clamped 0..7).</summary>
        public void SetSelected(int index)
        {
            int i = index < 0 ? 0 : (index > SlotCount - 1 ? SlotCount - 1 : index);
            if (_selected == i) return;
            _selected = i;
            if (_slots != null) ApplySelectedOnly();
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
            GameEvents.OnBottlesChanged += HandleBottlesChanged;
            GameEvents.OnIngredientsChanged += HandleIngredientsChanged;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
            GameEvents.OnIngredientsChanged -= HandleIngredientsChanged;
        }

        private void HandleStateReplaced()
        {
            _previous = null;   // new game / load: selection restarts from the first filled cell
            RefreshNow();
        }

        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            RefreshNow();
        }

        private void HandleBottlesChanged(int carriedBottles, int crateBottles)
        {
            RefreshNow();
        }

        private void HandleIngredientsChanged(string ingredientId, int newCount)
        {
            RefreshPouch(GameManager.Instance);   // immediate, no throttle: bought mix-ins appear at once
        }

        // ------------------------------------------------------------------ build (runtime uGUI, UiKit)

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Transform parent = _parentOverride != null ? _parentOverride : transform;
            if (parent.GetComponentInParent<Canvas>() == null)
            {
                // No Canvas ancestor: own ScreenSpaceOverlay canvas (sort 100, 1920×1080, match 0.5) like the HUD_Canvas.
                GameObject canvasGo = new GameObject(OwnCanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(parent, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                parent = canvasGo.transform;
            }

            _root = UiKit.RectOf(UiKit.NewUiObject(RootName, parent));
            UiKit.Place(_root, 0.5f, 0f, 0.5f, 0f, 0f, HotbarBottomY, PanelWidth, RootHeight);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;

            _caption = UiKit.MakeText(_root, CapacityName, "", 11, Token(HotbarFormat.CapacityColor, 1f), false, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -4f, 0f, 280f, CaptionHeight);

            _panel = UiKit.MakeSizedImage(_root, PanelName, UiKit.Round8(), Token(HotbarFormat.PanelColor, PanelAlpha),
                0f, 0f, 0f, 0f, 0f, 0f, PanelWidth, PanelHeight);
            _outline = UiKit.MakeStretchedImage(_panel.transform, OutlineName, UiKit.Outline16(), Token(HotbarFormat.OutlineColor, 0.9f));

            _cellBack = new Image[SlotCount];
            _cellSelected = new Image[SlotCount];
            _cellKeycap = new Image[SlotCount];
            _cellIcon = new Image[SlotCount];
            _cellIconId = new string[SlotCount];
            _keyText = new Text[SlotCount];
            _label = new Text[SlotCount];
            _tier = new Text[SlotCount];
            _count = new Text[SlotCount];
            _barTrack = new Image[SlotCount];
            _barFill = new Image[SlotCount];

            for (int i = 0; i < SlotCount; i++)
            {
                string n = (i + 1).ToString();
                Image cell = UiKit.MakeSizedImage(_panel.transform, SlotNodePrefix + n, UiKit.Round8(), Token(HotbarFormat.SlotColor, CellAlpha),
                    0f, 1f, 0f, 1f, PanelPadding + i * (SlotSize + SlotGap), -PanelPadding, SlotSize, SlotSize);
                _cellBack[i] = cell;
                _cellSelected[i] = UiKit.MakeStretchedImage(cell.transform, SlotNodePrefix + n + SelectedSuffix, UiKit.Outline16(), Token(HotbarFormat.SelectedSlotColor, 1f));
                _cellIconId[i] = "";
                Image cellIcon = UiKit.MakeSizedImage(cell.transform, IconNodePrefix + n, null, Token(HotbarFormat.LabelColor, 1f),
                    0.5f, 1f, 0.5f, 1f, 0f, IconTopY, IconSize, IconSize);
                cellIcon.type = Image.Type.Simple;
                cellIcon.preserveAspect = true;
                cellIcon.raycastTarget = false;
                cellIcon.gameObject.SetActive(false);
                _cellIcon[i] = cellIcon;
                _cellKeycap[i] = UiKit.MakeSizedImage(cell.transform, KeycapNodePrefix + n, UiKit.Round8(), Token(HotbarFormat.KeycapBackColor, 1f),
                    0f, 1f, 0f, 1f, KeycapInset, -KeycapInset, KeycapSize, KeycapSize);
                _keyText[i] = UiKit.MakeText(_cellKeycap[i].transform, KeycapNodePrefix + n + KeycapTextSuffix, HotbarFormat.Keycap(i), 12,
                    Token(HotbarFormat.KeycapTextColor, 1f), true, TextAnchor.MiddleCenter, 0f, 0f, 0.5f, 0.5f, 0f, 0f, KeycapSize, KeycapSize);
                _label[i] = UiKit.MakeText(cell.transform, LabelNodePrefix + n, "", (int)LabelFontSize, Token(HotbarFormat.LabelColor, 1f), true,
                    TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, LabelY, SlotSize - 8f, LabelHeight);
                _tier[i] = UiKit.MakeText(cell.transform, TierNodePrefix + n, "", 10, Token(HotbarFormat.LabelColor, 1f), true,
                    TextAnchor.MiddleRight, 1f, 1f, 1f, 1f, -KeycapInset, -KeycapInset, 18f, 14f);
                _count[i] = UiKit.MakeText(cell.transform, CountNodePrefix + n, "", 14, Token(HotbarFormat.CountColor, 1f), true,
                    TextAnchor.MiddleRight, 1f, 0f, 1f, 0f, -KeycapInset, 6f, 44f, 16f);
                _barTrack[i] = UiKit.MakeSizedImage(cell.transform, BarNodePrefix + n, UiKit.Round8(), Token(HotbarFormat.BarTrackColor, 0.85f),
                    0.5f, 0f, 0.5f, 0f, 0f, QualityBarY, QualityBarWidth, QualityBarHeight);
                Image fill = UiKit.NewUiObject(BarNodePrefix + n + BarFillSuffix, _barTrack[i].transform).AddComponent<Image>();
                RectTransform frt = UiKit.RectOf(fill.gameObject);
                if (frt != null)
                {
                    frt.anchorMin = new Vector2(0f, 0f);
                    frt.anchorMax = new Vector2(0f, 1f);
                    frt.pivot = new Vector2(0f, 0.5f);
                    frt.anchoredPosition = Vector2.zero;
                    frt.sizeDelta = new Vector2(0f, 0f);
                }
                UiKit.Style(fill, null, Token(HotbarFormat.QualityGreenColor, 1f));
                _barFill[i] = fill;
            }

            BuildPouch();

            _root.gameObject.SetActive(false);
            _visible = false;
        }

        private void BuildPouch()
        {
            _pouchRoot = UiKit.RectOf(UiKit.NewUiObject(PouchName, _root));
            UiKit.Place(_pouchRoot, 0.5f, 0f, 0.5f, 0f, 0f, PouchY, PouchWidth, HotbarFormat.PouchHeight);
            Image back = _pouchRoot.gameObject.AddComponent<Image>();
            UiKit.Style(back, UiKit.Round8(), Token(HotbarFormat.PanelColor, PanelAlpha));
            back.raycastTarget = false;
            UiKit.MakeStretchedImage(_pouchRoot, PouchOutlineName, UiKit.Outline16(), Token(HotbarFormat.OutlineColor, 0.9f));
            UiKit.MakeText(_pouchRoot, PouchCaptionName, HotbarFormat.PouchCaption, 10, Token(HotbarFormat.CapacityColor, 1f), true,
                TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, PouchCaptionX, 0f, PouchCaptionWidth, 16f);
            _pouchChip = new RectTransform[PouchMaxChips];
            _pouchChipIcon = new Image[PouchMaxChips];
            _pouchChipCount = new Text[PouchMaxChips];
            for (int i = 0; i < PouchMaxChips; i++)
            {
                string n = (i + 1).ToString();
                RectTransform chip = UiKit.RectOf(UiKit.NewUiObject(PouchChipPrefix + n, _pouchRoot));
                UiKit.Place(chip, 0f, 0.5f, 0f, 0.5f, PouchChipStartX + i * PouchChipPitch, 0f, PouchChipWidth, 24f);
                Image icon = UiKit.MakeSizedImage(chip, PouchChipPrefix + n + PouchChipIconSuffix, null, Token(HotbarFormat.LabelColor, 1f),
                    0f, 0.5f, 0f, 0.5f, 0f, 0f, PouchChipIconSize, PouchChipIconSize);
                icon.type = Image.Type.Simple;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.gameObject.SetActive(false);
                _pouchChipIcon[i] = icon;
                _pouchChipCount[i] = UiKit.MakeText(chip, PouchChipPrefix + n + PouchChipCountSuffix, "", 12, Token(HotbarFormat.CountColor, 1f), true,
                    TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, PouchChipIconSize + 2f, 0f, PouchChipWidth - PouchChipIconSize - 2f, 16f);
                chip.gameObject.SetActive(false);
                _pouchChip[i] = chip;
            }
            _pouchMore = UiKit.MakeText(_pouchRoot, PouchMoreName, "", 11, Token(HotbarFormat.CapacityColor, 1f), true,
                TextAnchor.MiddleRight, 1f, 0.5f, 1f, 0.5f, -10f, 0f, 44f, 16f);
            _pouchMore.gameObject.SetActive(false);
            _pouchRoot.gameObject.SetActive(false);
            _pouch = new PouchView();
            _pouchShown = false;
        }

        // ------------------------------------------------------------------ painting

        private void Apply(List<HotbarSlot> slots)
        {
            if (slots == null) return;
            int count = Mathf.Min(slots.Count, SlotCount);
            for (int i = 0; i < SlotCount; i++)
            {
                HotbarSlot s = i < count ? slots[i] : null;
                bool empty = s == null || s.Empty;

                // Product icon (HUD_Hotbar_Icon_N): IconSprites.Get(productId); no sprite -> text-only look.
                string iconKey = "";
                Image icon = _cellIcon != null ? _cellIcon[i] : null;
                if (!empty && icon != null)
                {
                    string pid = s.ProductId ?? "";
                    Sprite sprite = pid.Length > 0 ? IconSprites.Get(pid) : null;
                    if (sprite != null)
                    {
                        if (!ReferenceEquals(icon.sprite, sprite)) icon.sprite = sprite;
                        icon.type = Image.Type.Simple;
                        icon.preserveAspect = true;
                        icon.raycastTarget = false;
                        iconKey = pid;
                    }
                }
                if (_cellIconId != null) _cellIconId[i] = iconKey;
                if (icon != null)
                {
                    bool showIcon = iconKey.Length > 0;
                    if (icon.gameObject.activeSelf != showIcon) icon.gameObject.SetActive(showIcon);
                    if (!showIcon && icon.sprite != null) icon.sprite = null;
                }

                Text label = _label[i];
                if (label != null)
                {
                    label.text = empty ? "" : (s.Label ?? "");
                    bool compact = iconKey.Length > 0;
                    int size = compact ? (int)IconLabelFontSize : (int)LabelFontSize;
                    if (label.fontSize != size) label.fontSize = size;
                    RectTransform lrt = label.rectTransform;
                    if (lrt != null)
                    {
                        if (compact) UiKit.Place(lrt, 0.5f, 0f, 0.5f, 0f, 0f, IconLabelY, SlotSize - 8f, IconLabelHeight);
                        else UiKit.Place(lrt, 0.5f, 0.5f, 0.5f, 0.5f, 0f, LabelY, SlotSize - 8f, LabelHeight);
                    }
                }
                if (_count[i] != null) _count[i].text = empty ? "" : (s.CountText ?? "");
                if (_tier[i] != null)
                {
                    _tier[i].text = empty ? "" : (s.TierShort ?? "");
                    if (!empty) _tier[i].color = Token(s.TintKey, 1f);
                }
                float dim = empty ? HotbarFormat.EmptyAlpha : 1f;
                if (_cellBack[i] != null) _cellBack[i].color = Token(HotbarFormat.SlotColor, empty ? EmptyCellAlpha : CellAlpha);
                if (_cellKeycap[i] != null) _cellKeycap[i].color = Token(HotbarFormat.KeycapBackColor, dim);
                if (_keyText[i] != null) _keyText[i].color = Token(HotbarFormat.KeycapTextColor, dim);
                if (_barTrack[i] != null) _barTrack[i].gameObject.SetActive(!empty);
                if (_barFill[i] != null)
                {
                    float w = empty ? 0f : Mathf.Clamp01(s.Fill01) * QualityBarWidth;
                    RectTransform frt = _barFill[i].rectTransform;
                    if (frt != null) frt.sizeDelta = new Vector2(w, 0f);
                    _barFill[i].color = Token(empty ? HotbarFormat.QualityAmberColor : s.QualityTintKey, 1f);
                }
            }
            ApplySelectedOnly();
        }

        private void ApplySelectedOnly()
        {
            if (_cellSelected == null) return;
            for (int i = 0; i < SlotCount; i++)
            {
                if (_cellSelected[i] != null) _cellSelected[i].gameObject.SetActive(i == _selected);
                Image icon = _cellIcon != null ? _cellIcon[i] : null;
                if (icon != null && icon.gameObject.activeSelf)
                {
                    icon.color = Token(i == _selected ? HotbarFormat.SelectedSlotColor : HotbarFormat.LabelColor, 1f);
                }
            }
        }

        private void ClearIcons()
        {
            if (_cellIconId == null) return;
            for (int i = 0; i < SlotCount; i++)
            {
                _cellIconId[i] = "";
                Image icon = _cellIcon != null ? _cellIcon[i] : null;
                if (icon == null) continue;
                if (icon.gameObject.activeSelf) icon.gameObject.SetActive(false);
                if (icon.sprite != null) icon.sprite = null;
            }
        }

        // ------------------------------------------------------------------ ingredient pouch (HUD_Pouch)

        private void RefreshPouch(GameManager gm)
        {
            if (!_built) EnsureBuilt();
            ApplyPouch(HotbarFormat.Pouch(gm));
        }

        private void ApplyPouch(PouchView view)
        {
            _pouch = view ?? new PouchView();
            bool show = _pouchRoot != null && _pouch.Visible && _pouch.Chips != null && _pouch.Chips.Count > 0;
            _pouchShown = show;
            if (_pouchRoot == null) return;

            if (show)
            {
                int n = _pouch.Chips.Count < PouchMaxChips ? _pouch.Chips.Count : PouchMaxChips;
                for (int i = 0; i < PouchMaxChips; i++)
                {
                    bool on = i < n;
                    RectTransform chipRt = _pouchChip != null ? _pouchChip[i] : null;
                    if (chipRt != null && chipRt.gameObject.activeSelf != on) chipRt.gameObject.SetActive(on);
                    if (!on) continue;
                    PouchChip chip = _pouch.Chips[i];
                    if (chip == null) continue;
                    Image icon = _pouchChipIcon != null ? _pouchChipIcon[i] : null;
                    string iconId = chip.IconId ?? "";
                    Sprite sprite = iconId.Length > 0 ? IconSprites.Get(iconId) : null;
                    bool hasSprite = sprite != null;
                    if (icon != null)
                    {
                        if (!ReferenceEquals(icon.sprite, sprite)) icon.sprite = sprite;
                        if (hasSprite)
                        {
                            icon.type = Image.Type.Simple;
                            icon.preserveAspect = true;
                            icon.raycastTarget = false;
                            icon.color = Token(HotbarFormat.LabelColor, 1f);
                        }
                        if (icon.gameObject.activeSelf != hasSprite) icon.gameObject.SetActive(hasSprite);
                    }
                    Text count = _pouchChipCount != null ? _pouchChipCount[i] : null;
                    if (count != null)
                    {
                        string text = chip.CountText ?? "";
                        if (count.text != text) count.text = text;
                        float x = hasSprite ? PouchChipIconSize + 2f : 0f;
                        RectTransform crt = count.rectTransform;
                        if (crt != null)
                        {
                            float w = PouchChipWidth - x;
                            if (crt.anchoredPosition.x != x || crt.sizeDelta.x != w)
                            {
                                crt.anchoredPosition = new Vector2(x, 0f);
                                crt.sizeDelta = new Vector2(w, 16f);
                            }
                        }
                    }
                }
                string more = HotbarFormat.PouchMoreText(_pouch.Overflow);
                if (_pouchMore != null)
                {
                    if (_pouchMore.text != more) _pouchMore.text = more;
                    bool showMore = more.Length > 0;
                    if (_pouchMore.gameObject.activeSelf != showMore) _pouchMore.gameObject.SetActive(showMore);
                }
            }
            if (_pouchRoot.gameObject.activeSelf != show) _pouchRoot.gameObject.SetActive(show);
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            if (_group != null) _group.alpha = visible ? 1f : 0f;
            if (_root != null && _root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
        }

        // ------------------------------------------------------------------ prompt keycap badge (HUD_Keycap)

        private HudController ResolveHud()
        {
            if (_hud != null) return _hud;
            HudController h = GetComponent<HudController>();
            if (h != null) { _hud = h; return _hud; }
            if (Time.unscaledTime < _nextHudSearch) return null;   // no HudController in the scene yet: re-scan at most once a second
            _nextHudSearch = Time.unscaledTime + 1f;
            _hud = FindAnyObjectByType<HudController>(FindObjectsInactive.Include);
            return _hud;
        }

        private bool EnsureBadge()
        {
            if (_badgeGo != null) return true;
            HudController hud = ResolveHud();
            if (hud == null) return false;
            RectTransform prompt = hud.PromptRoot;
            if (prompt == null) return false;
            Transform parent = prompt.parent != null ? prompt.parent : prompt;

            _badgeRoot = UiKit.RectOf(UiKit.NewUiObject(KeycapBadgeName, parent));
            _badgeRoot.anchorMin = prompt.anchorMin;
            _badgeRoot.anchorMax = prompt.anchorMax;
            _badgeRoot.pivot = new Vector2(0.5f, 0.5f);
            _badgeRoot.sizeDelta = new Vector2(KeycapBadgeSize, KeycapBadgeSize);
            _badgeBack = _badgeRoot.gameObject.AddComponent<Image>();
            UiKit.Style(_badgeBack, UiKit.Round8(), Token(HotbarFormat.KeycapBadgeColor, 1f));
            _badgeText = UiKit.MakeText(_badgeRoot, KeycapBadgeTextName, hud.InteractKeyHint, 20, Token(HotbarFormat.KeycapBadgeTextColor, 1f), true,
                TextAnchor.MiddleCenter, 0f, 0f, 0.5f, 0.5f, 0f, 0f, KeycapBadgeSize, KeycapBadgeSize);
            _badgeKey = hud.InteractKeyHint;
            _badgeGo = _badgeRoot.gameObject;
            _badgeGo.SetActive(false);

            // While the badge exists the prompt pill shows the raw prompt text (no "[E] " prefix).
            if (!hud.PromptKeycapOwned)
            {
                hud.PromptKeycapOwned = true;
                _badgeOwned = true;
            }
            return true;
        }

        /// <summary>Per-frame cheap update: show the badge only while the prompt pill is visible and the hotbar is shown, pinned at the pill's left.</summary>
        private void UpdateBadge()
        {
            HudController hud = _hud != null ? _hud : ResolveHud();
            if (hud == null || !_visible)
            {
                if (_badgeGo != null && _badgeGo.activeSelf) _badgeGo.SetActive(false);
                return;
            }
            if (!EnsureBadge()) return;
            bool show = hud.PromptVisible;
            if (_badgeGo.activeSelf != show) _badgeGo.SetActive(show);
            if (!show) return;

            string key = hud.InteractKeyHint;
            if (_badgeKey != key)
            {
                _badgeKey = key;
                if (_badgeText != null) _badgeText.text = key;
            }
            RectTransform prompt = hud.PromptRoot;
            if (prompt == null || _badgeRoot == null) return;
            _badgeRoot.anchorMin = prompt.anchorMin;
            _badgeRoot.anchorMax = prompt.anchorMax;
            Rect r = prompt.rect;
            float x = HotbarFormat.KeycapAnchorX(prompt.anchoredPosition.x, r.width, prompt.pivot.x, KeycapBadgeSize, KeycapBadgeGap);
            float y = HotbarFormat.KeycapAnchorY(prompt.anchoredPosition.y, r.height, prompt.pivot.y);
            var pos = new Vector2(x, y);
            if (_badgeRoot.anchoredPosition != pos) _badgeRoot.anchoredPosition = pos;
        }

        // ------------------------------------------------------------------ colours (HotbarFormat tokens -> UiKit palette)

        private static Color Token(string token, float alpha)
        {
            Color c;
            switch (token)
            {
                case HotbarFormat.ColorAmber: c = UiKit.Amber; break;
                case HotbarFormat.ColorMuted: c = UiKit.Muted; break;
                case HotbarFormat.ColorRed: c = UiKit.Red; break;
                case HotbarFormat.ColorGreen: c = UiKit.Green; break;
                case HotbarFormat.ColorInk: c = UiKit.Ink; break;
                case HotbarFormat.ColorLine: c = UiKit.Line; break;
                case HotbarFormat.ColorPanel: c = UiKit.Panel2; break;   // #1C1815
                case HotbarFormat.ColorDeep: c = UiKit.Panel; break;     // #14110F
                case HotbarFormat.ColorBg: c = UiKit.Bg; break;
                default: c = UiKit.Cream; break;
            }
            c.a = alpha;
            return c;
        }
    }
}
