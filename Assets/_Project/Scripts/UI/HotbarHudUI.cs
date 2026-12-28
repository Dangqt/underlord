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
    ///     HUD_Hotbar_Capacity      "5 / 8 slots" (11 pt muted, top-right above the panel)
    ///     HUD_Hotbar_Panel         ui_round_8 #1C1815 α0.92, 584 × 80 + HUD_Hotbar_Outline (ui_outline_16 #3A322C)
    ///       HUD_Hotbar_Slot_1..8   64 × 64 ui_round_8 #14110F α0.92, 8 px gaps (x = 8 + i·72, y = -8)
    ///         HUD_Hotbar_Slot_N_Selected   ui_outline_16 #FFD27A, active only on the selected / last-changed cell
    ///         HUD_Hotbar_Key_N     18 × 18 ui_round_8 #3A322C pill, top-left (+4, -4) -> HUD_Hotbar_Key_N_Text digit 1..8 (12 Bold cream)
    ///         HUD_Hotbar_Label_N   product short label (11 Bold cream, centred, ≤ 10 chars)
    ///         HUD_Hotbar_Tier_N    "L" / "B" / "J" / "Br" (10 Bold, top-right, tier colour)
    ///         HUD_Hotbar_Count_N   "×5" or "20/20" (14 Bold amber, bottom-right)
    ///         HUD_Hotbar_Bar_N     quality bar track 48 × 4 ui_round_8 #0F0D0C α0.85 under the cell (y = -6)
    ///           HUD_Hotbar_Bar_N_Fill   width = Fill01 × 48 px, #9AD6A0 (quality ≥ 100 %) or #FFD27A (< 100 %)
    ///   Empty cells: dimmed to HotbarFormat.EmptyAlpha (0.35) with just the keycap digit; label / count /
    ///   tier / bar hidden. Count colour amber for non-empty cells.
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
        public const string LabelNodePrefix = "HUD_Hotbar_Label_";
        public const string TierNodePrefix = "HUD_Hotbar_Tier_";
        public const string CountNodePrefix = "HUD_Hotbar_Count_";
        public const string BarNodePrefix = "HUD_Hotbar_Bar_";
        public const string BarFillSuffix = "_Fill";
        public const string KeycapBadgeName = "HUD_Keycap";
        public const string KeycapBadgeTextName = "HUD_Keycap_Text";
        public const string OwnCanvasName = "HUD_Hotbar_Canvas";

        // runtime-built nodes
        private RectTransform _root;
        private CanvasGroup _group;
        private Image _panel;
        private Image _outline;
        private Text _caption;
        private Image[] _cellBack;
        private Image[] _cellSelected;
        private Image[] _cellKeycap;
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
                SetVisible(false);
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
            UpdateBadge();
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
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
            GameEvents.OnBottlesChanged -= HandleBottlesChanged;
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
                _cellKeycap[i] = UiKit.MakeSizedImage(cell.transform, KeycapNodePrefix + n, UiKit.Round8(), Token(HotbarFormat.KeycapBackColor, 1f),
                    0f, 1f, 0f, 1f, KeycapInset, -KeycapInset, KeycapSize, KeycapSize);
                _keyText[i] = UiKit.MakeText(_cellKeycap[i].transform, KeycapNodePrefix + n + KeycapTextSuffix, HotbarFormat.Keycap(i), 12,
                    Token(HotbarFormat.KeycapTextColor, 1f), true, TextAnchor.MiddleCenter, 0f, 0f, 0.5f, 0.5f, 0f, 0f, KeycapSize, KeycapSize);
                _label[i] = UiKit.MakeText(cell.transform, LabelNodePrefix + n, "", (int)LabelFontSize, Token(HotbarFormat.LabelColor, 1f), true,
                    TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 4f, SlotSize - 8f, 16f);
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

            _root.gameObject.SetActive(false);
            _visible = false;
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
                if (_label[i] != null) _label[i].text = empty ? "" : (s.Label ?? "");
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
            }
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
