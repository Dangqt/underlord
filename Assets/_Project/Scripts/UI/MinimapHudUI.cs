using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Always-on HUD minimap (user request "also add minimap with the stores marked"): a runtime-built
    /// uGUI panel under the transform it sits on (HUD_Canvas — zero serialized fields, like HotbarHudUI)
    /// showing the local street/building plan, the store/business markers with their icons and the
    /// player's live position + facing. One component on the always-active HUD_Canvas root next to
    /// HudController / WorldCycleHud / HotbarHudUI (SceneWiringBuilder: Add&lt;MinimapHudUI&gt;(hud, ctx)).
    /// When the component has no Canvas ancestor it builds its own ScreenSpaceOverlay canvas child
    /// (sort 100, 1920×1080, match 0.5), exactly like HotbarHudUI.
    ///
    /// Placement (1920×1080 reference) — top-right column, clear of every HUD chip:
    ///   HUD_DayClock   (-24,  -24) 600×64  -> y  -24..-88
    ///   HUD_Cycle      (-24, -100) 600×44  -> y -100..-144
    ///   HUD_PhaseChip  (-24, -156) 120×30  -> y -156..-186
    ///   HUD_LawChip    (-24, -200) 420×40  -> y -200..-240   (LawStatusHudUI)
    ///   HUD_Minimap    (-24, -252) 214×208 -> y -252..-460   x 1682..1896  (12 px below HUD_LawChip)
    /// (the suggested -164 collided with HUD_PhaseChip and HUD_LawChip, so the panel starts below both).
    ///
    ///   HUD_Minimap                 top-right anchor/pivot (-24, -252), 214 × 208, direct child of HUD_Canvas
    ///     HUD_Minimap_Panel         ui_round_16 #14110F α0.93 (stretch)
    ///     HUD_Minimap_Outline       ui_outline_16 #3A322C α0.9 (stretch)
    ///     HUD_Minimap_Accent        amber #FFD27A strip 198 × 3 at (8, -6)
    ///     HUD_Minimap_Title         13 Bold amber, left, "ASHFORD" / "RED MESA" (10, -12, 80 × 18)
    ///     HUD_Minimap_Count         10 Bold muted, right, "9 places · 8 stores" (-10, -14, 112 × 14)
    ///     HUD_Minimap_Map           ui_round_8 #0F0D0C α0.95, 198 × 118 at (8, -34); every block/marker/
    ///                               player point is clamped inside MapPad (12 px) so nothing leaves the body
    ///       HUD_Minimap_Block_0..N  plain rects from MinimapFormat layout (lots, roads, sidewalks, buildings)
    ///       HUD_Minimap_Marker_<id> 20 × 20 chip at the landmark's map point (de-overlapped by the pure
    ///                               PlaceMarkers helper), top-left anchored on the map:
    ///         _Ring                 ui_disc 20 × 20 amber (store) / muted (non-store, Motel HQ)
    ///         _Back                 ui_disc 16 × 16 #1C1815
    ///         _Icon                 IconSprites.Get(landmark.IconId) 11 × 11 (amber / muted), hidden when missing
    ///         _Glyph                first letter of the label (10 Bold), shown only when the icon sprite is missing
    ///       HUD_Minimap_Player      ui_disc amber dot 9 × 9 + 2 × 10 heading tick (pivot bottom-centre, rotated by
    ///                               MinimapFormat.HeadingDegrees(Player.eulerAngles.y)) + 15 × 15 dark halo; the
    ///                               root sits at PlayerPoint(...) and is hidden when there is no "Player" object
    ///       HUD_Minimap_Map_Outline ui_outline_16 #3A322C α0.9 frame painted last
    ///     HUD_Minimap_Legend        strip at (8, -158), 198 × 38, 2 rows (pitch 20):
    ///       HUD_Minimap_Legend_Chip_1..n   icon (11 × 11) + label (10 Bold cream store / muted non-store), placed
    ///                                      from MinimapFormat.LegendChips(layout, 2) — only what fits
    ///         _Icon / _Glyph / _Label
    ///       HUD_Minimap_Legend_More        "+N" (10 Bold muted, right-aligned) for places that did not fit
    ///
    /// Data source: GameManager.Instance.State.player.currentCityId + the active scene name, resolved by
    /// MinimapFormat.Resolve(cityId, sceneName): City_Ashford -> Ashford, City_B -> Red Mesa, any other
    /// scene -> hidden (root inactive), known state city with no scene name -> Minimaps.LayoutFor(cityId).
    /// The layout (blocks, markers, legend, title, count) is rebuilt only when the resolved layout changes;
    /// the player marker moves every LateUpdate (no allocation: cached Player transform, re-found at most
    /// once a second if missing). Visibility: hidden while there is no GameManager / state / player, or the
    /// scene is not a playable street. HUD_Minimap is a direct "HUD_*" child of HUD_Canvas, so HudTitleGate
    /// switches it off with the rest of the live-run HUD on the Title / Character Select screens.
    /// Root localScale follows AccessibilityState.HudScale (0.8..1.2, default 1) like HotbarHudUI; the
    /// top-right pivot keeps the right edge pinned. Read-only: never writes WorldState, takes no input,
    /// never touches Time.timeScale, never registers with UIScreenStack / WorldTicker (pure Layer 0 HUD).
    ///
    /// UNITY-UNVERIFIED (no Editor here): real rendered layout / font metrics (header count line, legend fits),
    /// 9-slice slicing of ui_round_8 / ui_round_16 / ui_outline_16 / ui_disc at these sizes, the real Player
    /// transform in the built scenes, City_B scene name / city id pairing, HUD-scale interplay and the
    /// HudTitleGate frames. Validated offline by the pure MinimapFormatTests + the stub harness + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Minimap HUD")]
    public sealed class MinimapHudUI : MonoBehaviour
    {
        // ------------------------------------------------------------------ layout constants (px, 1920×1080 reference)

        public const float PanelWidth = 214f;
        public const float PanelHeight = 208f;
        public const float MarginRight = 24f;
        /// <summary>Top edge of HUD_Minimap: 12 px below HUD_LawChip (which ends at y -240); clears HUD_PhaseChip (-156..-186), HUD_Cycle (-100..-144) and HUD_DayClock (-24..-88).</summary>
        public const float PanelTopY = -252f;
        public const float AccentHeight = 3f;
        public const float AccentInset = 8f;
        public const float AccentTopY = -6f;
        public const float TitleX = 10f;
        public const float TitleTopY = 12f;
        public const float TitleWidth = 80f;
        public const float TitleHeight = 18f;
        public const int TitleFontSize = 13;
        public const float CountWidth = 112f;
        public const float CountTopY = 14f;
        public const float CountHeight = 14f;
        public const int CountFontSize = 10;
        public const float MapX = 8f;
        public const float MapTopY = 34f;
        public const float MapWidth = 198f;
        public const float MapHeight = 118f;
        public const float LegendX = 8f;
        public const float LegendTopY = 158f;
        public const int LegendRows = MinimapFormat.LegendRowsDefault;
        public const float LegendHeight = LegendRows * MinimapFormat.LegendRowPitch - 2f;   // 38
        public const float MarkerSize = MinimapFormat.MarkerSize;                            // 20
        public const float MarkerBackSize = 16f;
        public const float MarkerIconSize = 11f;
        public const int MarkerGlyphFontSize = 10;
        public const float PlayerRootSize = 16f;
        public const float PlayerHaloSize = 15f;
        public const float PlayerDotSize = 9f;
        public const float PlayerTickWidth = 2f;
        public const float PlayerTickLength = 10f;
        public const float PanelAlpha = 0.93f;
        public const float MapAlpha = 0.95f;
        public const float OutlineAlpha = 0.9f;
        public const float RefreshInterval = 0.25f;
        public const float PlayerResolveInterval = 1f;
        public const string PlayerObjectName = "Player";

        // node names (main / Mika / Nadia can Find() them under HUD_Canvas)
        public const string RootName = "HUD_Minimap";
        public const string PanelName = "HUD_Minimap_Panel";
        public const string OutlineName = "HUD_Minimap_Outline";
        public const string AccentName = "HUD_Minimap_Accent";
        public const string TitleName = "HUD_Minimap_Title";
        public const string CountName = "HUD_Minimap_Count";
        public const string MapName = "HUD_Minimap_Map";
        public const string MapOutlineName = "HUD_Minimap_Map_Outline";
        public const string BlockPrefix = "HUD_Minimap_Block_";          // + index 0..N-1 (layout.Blocks order)
        public const string MarkerPrefix = "HUD_Minimap_Marker_";        // + landmark id
        public const string RingSuffix = "_Ring";
        public const string BackSuffix = "_Back";
        public const string IconSuffix = "_Icon";
        public const string GlyphSuffix = "_Glyph";
        public const string PlayerName = "HUD_Minimap_Player";
        public const string PlayerHaloName = "HUD_Minimap_Player_Halo";
        public const string PlayerDotName = "HUD_Minimap_Player_Dot";
        public const string PlayerTickName = "HUD_Minimap_Player_Tick";
        public const string LegendName = "HUD_Minimap_Legend";
        public const string LegendChipPrefix = "HUD_Minimap_Legend_Chip_"; // + 1..N
        public const string LabelSuffix = "_Label";
        public const string LegendMoreName = "HUD_Minimap_Legend_More";
        public const string OwnCanvasName = "HUD_Minimap_Canvas";

        // ------------------------------------------------------------------ runtime-built nodes

        private sealed class MarkerNodes
        {
            public MinimapLandmark Landmark;
            public RectTransform Root;
            public Image Ring;
            public Image Back;
            public Image Icon;
            public Text Glyph;
            public string IconId = "";
            public MinimapPoint Point;
        }

        private sealed class LegendNodes
        {
            public MinimapLegendChip Chip;
            public RectTransform Root;
            public Image Icon;
            public Image IconImage;
            public Text Glyph;
            public Text Label;
        }

        private RectTransform _root;
        private Image _panel;
        private Image _outline;
        private Image _accent;
        private Text _title;
        private Text _count;
        private Image _map;
        private RectTransform _legendRoot;
        private Text _legendMore;
        private readonly List<Image> _blockImages = new List<Image>();
        private readonly List<MarkerNodes> _markers = new List<MarkerNodes>();
        private readonly List<LegendNodes> _legendChips = new List<LegendNodes>();
        private RectTransform _playerRoot;
        private Image _playerHalo;
        private Image _playerDot;
        private Image _playerTick;
        private Image _mapOutline;

        // state (view only — never gameplay state)
        private Transform _parentOverride;
        private bool _built;
        private bool _subscribed;
        private bool _visible;
        private MinimapLayout _layout;          // active layout (null while hidden)
        private MinimapLayout _testLayout;      // SetLayoutForTests override
        private float _layoutTimer;
        private float _hudScale = 1f;
        private Transform _player;
        private float _nextPlayerSearch;
        private bool _playerShown;
        private bool _playerVisible;
        private float _playerWorldX, _playerWorldZ, _playerYaw, _playerHeading;
        private Vector2 _playerWorldPos;
        private MinimapPoint _playerPoint;
        private string _titleText = "";
        private string _countText = "";
        private int _legendOverflow;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the minimap panel is shown (false: no GameManager / state / player, or a non-playable scene).</summary>
        public bool IsVisible { get { return _visible; } }
        /// <summary>Root of the runtime-built panel (HUD_Minimap; null before the first build).</summary>
        public RectTransform Root { get { return _root; } }
        /// <summary>The map body rect (HUD_Minimap_Map; null before the first build).</summary>
        public RectTransform MapRect { get { return _map != null ? _map.rectTransform : null; } }
        /// <summary>The player marker root (HUD_Minimap_Player; null while hidden / before build).</summary>
        public RectTransform PlayerRoot { get { return _playerRoot; } }
        /// <summary>Active layout (null while hidden).</summary>
        public MinimapLayout Layout { get { return _layout; } }
        /// <summary>City id of the painted layout ("ashford" / "city_b"); "" while hidden.</summary>
        public string LayoutCityId { get { return _layout != null ? _layout.CityId : ""; } }
        public int LandmarkCount { get { return _layout != null ? _layout.Landmarks.Count : 0; } }
        public int StoreCount { get { return _layout != null ? _layout.StoreCount : 0; } }
        public int BlockCount { get { return _blockImages.Count; } }
        public int MarkerCount { get { return _markers.Count; } }
        public int LegendCount { get { return _legendChips.Count; } }
        public int LegendOverflow { get { return _legendOverflow; } }
        public string TitleText { get { return _titleText; } }
        public string CountText { get { return _countText; } }
        public string LegendOverflowText { get { return _legendMore != null && _legendMore.gameObject.activeSelf ? _legendMore.text : ""; } }
        /// <summary>True while the player marker is on the map (an active "Player" transform was found and the panel is shown).</summary>
        public bool PlayerVisible { get { return _visible && _playerVisible && _playerRoot != null && _playerRoot.gameObject.activeSelf; } }
        /// <summary>Player dot position on the map in px (origin top-left of HUD_Minimap_Map, Y down); (0,0) when no player.</summary>
        public MinimapPoint PlayerMapPoint { get { return _playerPoint; } }
        public float PlayerYaw { get { return _playerYaw; } }
        /// <summary>Z rotation currently applied to the heading tick ((yaw + 180) mod 360, see MinimapFormat.HeadingDegrees).</summary>
        public float HeadingDegrees { get { return _playerHeading; } }
        /// <summary>HUD scale last applied to Root.localScale (AccessibilityState.HudScale, 0.8..1.2; default 1).</summary>
        public float HudScale { get { return _hudScale; } }

        /// <summary>The runtime-built marker root for a landmark id ("HUD_Minimap_Marker_&lt;id&gt;"); null when not built / hidden.</summary>
        public RectTransform MarkerRoot(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Root : null;
        }

        /// <summary>The marker chip icon Image (null when not built / hidden / unknown id).</summary>
        public Image MarkerIcon(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Icon : null;
        }

        /// <summary>The letter fallback Text of a marker chip (shown only when the icon sprite is missing).</summary>
        public Text MarkerGlyph(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Glyph : null;
        }

        /// <summary>Icon id the marker chip resolved (landmark.IconId when the sprite exists, else ""); "" for unknown ids.</summary>
        public string MarkerIconId(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.IconId : "";
        }

        /// <summary>True when the marker chip draws its icon sprite (false = glyph fallback / hidden / unknown id).</summary>
        public bool MarkerHasIcon(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null && m.IconId.Length > 0;
        }

        /// <summary>Placed map point (px, top-left origin, Y down) of a marker chip; (-1,-1) for unknown ids.</summary>
        public Vector2 MarkerPosition(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? new Vector2(m.Point.X, m.Point.Y) : new Vector2(-1f, -1f);
        }

        /// <summary>Legend chip label text (index 0..LegendCount-1); "" out of range.</summary>
        public string LegendLabel(int index)
        {
            if (index < 0 || index >= _legendChips.Count) return "";
            LegendNodes n = _legendChips[index];
            return n.Label != null ? n.Label.text : "";
        }

        /// <summary>Landmark id of legend chip index (0..LegendCount-1); "" out of range.</summary>
        public string LegendIconId(int index)
        {
            if (index < 0 || index >= _legendChips.Count) return "";
            return _legendChips[index].Chip != null ? _legendChips[index].Chip.Id : "";
        }

        /// <summary>Legend chip rect (for layout tests); null out of range.</summary>
        public RectTransform LegendChipRect(int index)
        {
            if (index < 0 || index >= _legendChips.Count) return null;
            return _legendChips[index].Root;
        }

        /// <summary>HUD_Minimap_Legend_More text node (null while hidden / when everything fits).</summary>
        public Text LegendMoreText { get { return _legendMore; } }

        /// <summary>HUD_Minimap_Title text node.</summary>
        public Text TitleNode { get { return _title; } }
        /// <summary>HUD_Minimap_Count text node.</summary>
        public Text CountNode { get { return _count; } }
        /// <summary>The active player marker tick Image (HUD_Minimap_Player_Tick; null while hidden).</summary>
        public Image PlayerTick { get { return _playerTick; } }
        /// <summary>The active player marker dot Image (HUD_Minimap_Player_Dot; null while hidden).</summary>
        public Image PlayerDot { get { return _playerDot; } }
        /// <summary>The panel Image (HUD_Minimap_Panel).</summary>
        public Image PanelImage { get { return _panel; } }
        /// <summary>The map body Image (HUD_Minimap_Map).</summary>
        public Image MapImage { get { return _map; } }
        /// <summary>Block Image at index (layout.Blocks order); null out of range.</summary>
        public Image BlockImage(int index)
        {
            if (index < 0 || index >= _blockImages.Count) return null;
            return _blockImages[index];
        }
        /// <summary>Legend chip icon Image at index (null when the chip draws the glyph fallback / out of range).</summary>
        public Image LegendChipIconImage(int index)
        {
            if (index < 0 || index >= _legendChips.Count) return null;
            return _legendChips[index].IconImage;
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
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root.gameObject);
                else DestroyImmediate(_root.gameObject);
                _root = null;
            }
        }

        private void LateUpdate()
        {
            _layoutTimer += Time.unscaledDeltaTime;
            if (_layoutTimer >= RefreshInterval) RefreshContext();
            if (_visible) UpdatePlayerMarker();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Finds the MinimapHudUI under <paramref name="canvas"/> (on the canvas object or any child) or adds
        /// one to the canvas object. Null canvas -> null.
        /// </summary>
        public static MinimapHudUI EnsureInstance(Transform canvas)
        {
            if (canvas == null) return null;
            MinimapHudUI existing = canvas.GetComponent<MinimapHudUI>();
            if (existing == null) existing = canvas.GetComponentInChildren<MinimapHudUI>(true);
            if (existing != null) return existing;
            return canvas.gameObject.AddComponent<MinimapHudUI>();
        }

        /// <summary>Programmatic setup (scene wiring / tests): parent for the built panel (null = this transform). Call before the first refresh.</summary>
        public void Configure(Transform parent)
        {
            if (parent != null && !ReferenceEquals(parent, transform)) _parentOverride = parent;
        }

        /// <summary>
        /// Re-resolves the scene/city layout, rebuilds blocks/markers/legend/title when the layout changed,
        /// refreshes the player marker and collapses when there is no active game / non-playable scene.
        /// Never throws; resets the 0.25 s throttle timer.
        /// </summary>
        public void RefreshNow()
        {
            _layoutTimer = 0f;
            _nextPlayerSearch = 0f;
            EnsureBuilt();
            RefreshContext();
        }

        /// <summary>
        /// Test seam: forces <paramref name="layout"/> to be painted while the game is active (bypassing the
        /// scene/city resolution); pass null to return to the real resolution. Triggers an immediate RefreshNow().
        /// </summary>
        public void SetLayoutForTests(MinimapLayout layout)
        {
            _testLayout = layout;
            RefreshNow();
        }

        // ------------------------------------------------------------------ Access tab (HUD scale)

        private void ApplyHudScale()
        {
            float scale = GameSettingsRules.EffectiveHudScale(AccessibilityState.HudScale);
            _hudScale = scale;
            if (_root != null) _root.localScale = new Vector3(scale, scale, 1f);
        }

        // ------------------------------------------------------------------ events

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            GameEvents.OnStateReplaced += HandleStateReplaced;
            GameEvents.OnWorldEvent += HandleWorldEvent;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnWorldEvent -= HandleWorldEvent;
        }

        private void HandleStateReplaced()
        {
            _player = null;
            _nextPlayerSearch = 0f;
            RefreshNow();
        }

        private void HandleWorldEvent(WorldEvent worldEvent)
        {
            RefreshNow();
        }

        // ------------------------------------------------------------------ context resolution

        private void RefreshContext()
        {
            _layoutTimer = 0f;
            MinimapLayout layout = null;
            GameManager gm = GameManager.Instance;
            bool active = gm != null && gm.State != null && gm.State.player != null;
            if (active)
            {
                if (_testLayout != null) layout = _testLayout;
                else layout = MinimapFormat.Resolve(gm.State.player.currentCityId, ActiveSceneName());
            }
            if (layout == null)
            {
                if (_layout != null || _visible || _blockImages.Count > 0) ClearContent();
                SetVisible(false);
                return;
            }
            if (!ReferenceEquals(_layout, layout))
            {
                _layout = layout;
                BuildContent(layout);
            }
            SetVisible(true);
            UpdatePlayerMarker();
        }

        private static string ActiveSceneName()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                return scene.name ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            if (_root != null && _root.gameObject.activeSelf != visible) _root.gameObject.SetActive(visible);
            if (!visible)
            {
                _playerVisible = false;
                _playerShown = false;
            }
        }

        private void ClearContent()
        {
            ClearMapChildren();
            ClearLegendChildren();
            _blockImages.Clear();
            _markers.Clear();
            _layout = null;
            _titleText = "";
            _countText = "";
            _legendOverflow = 0;
            _playerVisible = false;
            _playerShown = false;
            _playerPoint = new MinimapPoint(0f, 0f);
            _playerWorldPos = Vector2.zero;
            _playerHeading = 0f;
            if (_title != null && _title.text.Length > 0) _title.text = "";
            if (_count != null && _count.text.Length > 0) _count.text = "";
        }

        private void ClearMapChildren()
        {
            if (_map != null) DestroyChildren(_map.transform);
            _blockImages.Clear();
            _markers.Clear();
            _playerRoot = null;
            _playerHalo = null;
            _playerDot = null;
            _playerTick = null;
            _mapOutline = null;
        }

        private void ClearLegendChildren()
        {
            if (_legendRoot != null) DestroyChildren(_legendRoot);
            _legendChips.Clear();
            _legendMore = null;
            _legendOverflow = 0;
        }

        private static void DestroyChildren(Transform parent)
        {
            if (parent == null) return;
            // Collect first: destroying detaches from the parent list.
            List<GameObject> doomed = new List<GameObject>();
            int n = parent.childCount;
            for (int i = 0; i < n; i++)
            {
                Transform c = parent.GetChild(i);
                if (c != null && c.gameObject != null) doomed.Add(c.gameObject);
            }
            for (int i = 0; i < doomed.Count; i++)
            {
                GameObject go = doomed[i];
                if (go == null) continue;
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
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
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 100;
                }
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                parent = canvasGo.transform;
            }

            _root = UiKit.RectOf(UiKit.NewUiObject(RootName, parent));
            UiKit.Place(_root, 1f, 1f, 1f, 1f, -MarginRight, PanelTopY, PanelWidth, PanelHeight);

            _panel = UiKit.MakeStretchedImage(_root, PanelName, UiKit.Round16(), WithAlpha(UiKit.Panel, PanelAlpha));
            _outline = UiKit.MakeStretchedImage(_root, OutlineName, UiKit.Outline16(), WithAlpha(UiKit.Line, OutlineAlpha));
            _accent = UiKit.MakeSizedImage(_root, AccentName, null, UiKit.Amber,
                0f, 1f, 0f, 1f, AccentInset, AccentTopY, PanelWidth - 2f * AccentInset, AccentHeight, false);

            _title = UiKit.MakeText(_root, TitleName, "", TitleFontSize, UiKit.Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, TitleX, -TitleTopY, TitleWidth, TitleHeight);
            _count = UiKit.MakeText(_root, CountName, "", CountFontSize, UiKit.Muted, true, TextAnchor.MiddleRight,
                1f, 1f, 1f, 1f, -10f, -CountTopY, CountWidth, CountHeight);

            _map = UiKit.MakeSizedImage(_root, MapName, UiKit.Round8(), HexColor(MinimapFormat.ColorMapBack, MapAlpha),
                0f, 1f, 0f, 1f, MapX, -MapTopY, MapWidth, MapHeight, false);

            _legendRoot = UiKit.RectOf(UiKit.NewUiObject(LegendName, _root));
            UiKit.Place(_legendRoot, 0f, 1f, 0f, 1f, LegendX, -LegendTopY, MinimapFormat.LegendWidth, LegendHeight);

            _root.gameObject.SetActive(false);
            _visible = false;
        }

        private void BuildContent(MinimapLayout layout)
        {
            ClearMapChildren();
            ClearLegendChildren();
            _titleText = MinimapFormat.CityLabelText(layout);
            _countText = MinimapFormat.CountLine(layout);
            if (_title != null) _title.text = _titleText;
            if (_count != null) _count.text = _countText;

            BuildBlocks(layout);
            BuildMarkers(layout);
            BuildPlayerMarker();
            _mapOutline = UiKit.MakeStretchedImage(_map.transform, MapOutlineName, UiKit.Outline16(), WithAlpha(UiKit.Line, OutlineAlpha));
            BuildLegend(layout);
        }

        private void BuildBlocks(MinimapLayout layout)
        {
            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                MinimapBlock b = layout.Blocks[i];
                if (b == null) continue;
                float x0, y0, x1, y1;
                layout.ProjectBlock(b, MapWidth, MapHeight, MinimapFormat.MapPad, out x0, out y0, out x1, out y1);
                float w = x1 - x0; if (w < 1f) w = 1f;
                float h = y1 - y0; if (h < 1f) h = 1f;
                // Clamp inside the map body (blocks built from world bounds already are; belt-and-braces).
                if (x0 < 0f) { w += x0; x0 = 0f; }
                if (y0 < 0f) { h += y0; y0 = 0f; }
                if (x0 + w > MapWidth) w = MapWidth - x0;
                if (y0 + h > MapHeight) h = MapHeight - y0;
                if (w < 1f) w = 1f;
                if (h < 1f) h = 1f;
                Color c = HexColor(MinimapFormat.BlockColor(b.Kind), MinimapFormat.BlockAlpha(b.Kind));
                Image img = UiKit.MakeSizedImage(_map.transform, BlockPrefix + i, null, c,
                    0f, 1f, 0f, 1f, x0, -y0, w, h, false);
                _blockImages.Add(img);
            }
        }

        private void BuildMarkers(MinimapLayout layout)
        {
            List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(layout, MapWidth, MapHeight, MinimapFormat.MapPad, MinimapFormat.MarkerMinSeparation);
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                if (lm == null) continue;
                MinimapPoint mp = i < pts.Count ? pts[i] : layout.Project(lm.WorldX, lm.WorldZ, MapWidth, MapHeight, MinimapFormat.MapPad);
                string node = MarkerPrefix + lm.Id;
                Color tint = lm.IsStore ? UiKit.Amber : UiKit.Muted;
                float ringAlpha = lm.IsStore ? 0.95f : 0.7f;

                RectTransform root = UiKit.RectOf(UiKit.NewUiObject(node, _map.transform));
                UiKit.Place(root, 0f, 1f, 0.5f, 0.5f, mp.X, -mp.Y, MarkerSize, MarkerSize);

                Image ring = UiKit.MakeSizedImage(root, node + RingSuffix, UiKit.Disc(), WithAlpha(tint, ringAlpha),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerSize, MarkerSize, false);
                Image back = UiKit.MakeSizedImage(root, node + BackSuffix, UiKit.Disc(), HexColor(MinimapFormat.ColorChipBack, 1f),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerBackSize, MarkerBackSize, false);
                Image icon = UiKit.MakeSizedImage(root, node + IconSuffix, null, WithAlpha(tint, 1f),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerIconSize, MarkerIconSize, false);
                Text glyph = UiKit.MakeText(root, node + GlyphSuffix, MinimapFormat.FallbackGlyph(lm.Label), MarkerGlyphFontSize,
                    tint, true, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerSize, MarkerSize);
                glyph.gameObject.SetActive(false);

                string iconId = "";
                Sprite sprite = string.IsNullOrEmpty(lm.IconId) ? null : IconSprites.Get(lm.IconId);
                if (sprite != null)
                {
                    icon.sprite = sprite;
                    icon.type = Image.Type.Simple;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    icon.color = WithAlpha(tint, 1f);
                    icon.gameObject.SetActive(true);
                    iconId = lm.IconId;
                }
                else
                {
                    icon.sprite = null;
                    icon.gameObject.SetActive(false);
                    glyph.gameObject.SetActive(true);
                }

                MarkerNodes m = new MarkerNodes
                {
                    Landmark = lm,
                    Root = root,
                    Ring = ring,
                    Back = back,
                    Icon = icon,
                    Glyph = glyph,
                    IconId = iconId,
                    Point = mp
                };
                _markers.Add(m);
            }
        }

        private void BuildPlayerMarker()
        {
            _playerRoot = UiKit.RectOf(UiKit.NewUiObject(PlayerName, _map.transform));
            UiKit.Place(_playerRoot, 0f, 1f, 0.5f, 0.5f, 0f, 0f, PlayerRootSize, PlayerRootSize);
            _playerHalo = UiKit.MakeSizedImage(_playerRoot, PlayerHaloName, UiKit.Disc(), HexColor(MinimapFormat.ColorMapBack, 0.9f),
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PlayerHaloSize, PlayerHaloSize, false);
            _playerTick = UiKit.MakeSizedImage(_playerRoot, PlayerTickName, null, UiKit.Amber,
                0.5f, 0.5f, 0.5f, 0f, 0f, 0f, PlayerTickWidth, PlayerTickLength, false);
            _playerDot = UiKit.MakeSizedImage(_playerRoot, PlayerDotName, UiKit.Disc(), UiKit.Amber,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PlayerDotSize, PlayerDotSize, false);
            _playerRoot.gameObject.SetActive(false);
            _playerShown = false;
            _playerVisible = false;
        }

        private void BuildLegend(MinimapLayout layout)
        {
            MinimapLegendPlan plan = MinimapFormat.LegendChips(layout, LegendRows);
            _legendOverflow = plan.Overflow;
            for (int i = 0; i < plan.Chips.Count; i++)
            {
                MinimapLegendChip chip = plan.Chips[i];
                string node = LegendChipPrefix + (i + 1).ToString();
                RectTransform root = UiKit.RectOf(UiKit.NewUiObject(node, _legendRoot));
                UiKit.Place(root, 0f, 1f, 0f, 1f, chip.X, -(chip.Row * MinimapFormat.LegendRowPitch), chip.Width, MinimapFormat.LegendChipHeight);

                Color tint = chip.IsStore ? UiKit.Amber : UiKit.Muted;
                Color labelCol = chip.IsStore ? UiKit.Cream : UiKit.Muted;
                float labelX = MinimapFormat.LegendIconSize + MinimapFormat.LegendIconGap;
                float labelW = chip.Width - labelX; if (labelW < 1f) labelW = 1f;

                Image icon = UiKit.MakeSizedImage(root, node + IconSuffix, null, tint,
                    0f, 0.5f, 0f, 0.5f, 0f, 0f, MinimapFormat.LegendIconSize, MinimapFormat.LegendIconSize, false);
                Text glyph = UiKit.MakeText(root, node + GlyphSuffix, MinimapFormat.FallbackGlyph(chip.Label), MinimapFormat.LegendFontSize,
                    tint, true, TextAnchor.MiddleCenter, 0f, 0.5f, 0f, 0.5f, 0f, 0f, MinimapFormat.LegendIconSize, 14f);
                Text label = UiKit.MakeText(root, node + LabelSuffix, chip.Label, MinimapFormat.LegendFontSize,
                    labelCol, true, TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, labelX, 0f, labelW, 14f);
                glyph.gameObject.SetActive(false);

                bool hasIcon = false;
                Sprite sprite = string.IsNullOrEmpty(chip.IconId) ? null : IconSprites.Get(chip.IconId);
                if (sprite != null)
                {
                    icon.sprite = sprite;
                    icon.type = Image.Type.Simple;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    icon.color = tint;
                    icon.gameObject.SetActive(true);
                    hasIcon = true;
                }
                else
                {
                    icon.sprite = null;
                    icon.gameObject.SetActive(false);
                    glyph.gameObject.SetActive(true);
                }

                LegendNodes ln = new LegendNodes
                {
                    Chip = chip,
                    Root = root,
                    Icon = icon,
                    IconImage = hasIcon ? icon : null,
                    Glyph = glyph,
                    Label = label
                };
                _legendChips.Add(ln);
            }

            if (plan.Overflow > 0)
            {
                _legendMore = UiKit.MakeText(_legendRoot, LegendMoreName, plan.OverflowText, MinimapFormat.LegendFontSize,
                    UiKit.Muted, true, TextAnchor.MiddleRight, 0f, 1f, 0f, 1f,
                    plan.OverflowX, -(plan.OverflowRow * MinimapFormat.LegendRowPitch), MinimapFormat.LegendOverflowWidth, MinimapFormat.LegendChipHeight);
            }
        }

        // ------------------------------------------------------------------ player marker (per frame, no allocation)

        private Transform ResolvePlayer()
        {
            if (_player != null) return _player;
            float now = Time.unscaledTime;
            if (now < _nextPlayerSearch) return null;
            _nextPlayerSearch = now + PlayerResolveInterval;
            GameObject go = null;
            try { go = GameObject.Find(PlayerObjectName); }
            catch (Exception) { go = null; }
            _player = go != null ? go.transform : null;
            return _player;
        }

        private void UpdatePlayerMarker()
        {
            if (_layout == null) return;
            Transform p = ResolvePlayer();
            if (p == null)
            {
                _playerVisible = false;
                if (_playerRoot != null && _playerShown)
                {
                    _playerRoot.gameObject.SetActive(false);
                    _playerShown = false;
                }
                return;
            }

            Vector3 pos = p.position;
            float yaw = p.eulerAngles.y;
            _playerWorldX = pos.x;
            _playerWorldZ = pos.z;
            _playerWorldPos = new Vector2(pos.x, pos.z);
            _playerYaw = yaw;
            MinimapPoint mp = MinimapFormat.PlayerPoint(_layout, pos.x, pos.z, MapWidth, MapHeight, MinimapFormat.PlayerPad);
            _playerPoint = mp;
            float heading = MinimapFormat.HeadingDegrees(yaw);
            _playerHeading = heading;

            if (_playerRoot != null)
            {
                Vector2 want = new Vector2(mp.X, -mp.Y);
                if (_playerRoot.anchoredPosition != want) _playerRoot.anchoredPosition = want;
                if (!_playerShown)
                {
                    _playerRoot.gameObject.SetActive(true);
                    _playerShown = true;
                }
            }
            if (_playerTick != null)
            {
                Quaternion rot = Quaternion.Euler(0f, 0f, heading);
                if (_playerTick.rectTransform != null) _playerTick.rectTransform.localRotation = rot;
            }
            _playerVisible = true;
        }

        private MarkerNodes FindMarker(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < _markers.Count; i++)
                if (_markers[i].Landmark != null && _markers[i].Landmark.Id == id) return _markers[i];
            return null;
        }

        // ------------------------------------------------------------------ colours

        private static Color WithAlpha(Color c, float alpha)
        {
            c.a = alpha;
            return c;
        }

        /// <summary>Parses "#RRGGBB" (pure MinimapFormat palette tokens) into a Color with the given alpha.</summary>
        private static Color HexColor(string hex, float alpha)
        {
            string s = (hex ?? "").Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length < 6) return new Color(1f, 1f, 1f, alpha);
            int r = ParseHexPair(s, 0), g = ParseHexPair(s, 2), b = ParseHexPair(s, 4);
            if (r < 0 || g < 0 || b < 0) return new Color(1f, 1f, 1f, alpha);
            return new Color(r / 255f, g / 255f, b / 255f, alpha);
        }

        private static int ParseHexPair(string s, int index)
        {
            int hi = HexDigit(s[index]), lo = HexDigit(s[index + 1]);
            if (hi < 0 || lo < 0) return -1;
            return hi * 16 + lo;
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
