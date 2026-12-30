using System;
using System.Collections.Generic;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Always-on HUD minimap (user request "also add minimap with the stores marked", reworked bigger +
    /// readable town plan: "bigger and more readable — you should see the buildings and the streets and
    /// roads"). A runtime-built uGUI panel under the transform it sits on (HUD_Canvas — zero serialized
    /// fields, like HotbarHudUI) showing the local street/building plan, the store/business markers
    /// with their icons, the player's live position + facing and a colour-coded legend. One component on
    /// the always-active HUD_Canvas root (SceneWiringBuilder: Add&lt;MinimapHudUI&gt;(hud, ctx)).
    /// When the component has no Canvas ancestor it builds its own ScreenSpaceOverlay canvas child
    /// (sort 100, 1920×1080, match 0.5), exactly like HotbarHudUI.
    ///
    /// Placement (1920×1080 reference) — top-right column, clear of every HUD chip:
    ///   HUD_DayClock   (-24,  -24) 600×64   -> y  -24..-88
    ///   HUD_Cycle      (-24, -100) 600×44   -> y -100..-144
    ///   HUD_PhaseChip  (-24, -156) 120×30   -> y -156..-186
    ///   HUD_LawChip    (-24, -200) 420×40   -> y -200..-240   (LawStatusHudUI)
    ///   HUD_Minimap    (-24, -252) 368×314  -> y -252..-566, x 1528..1896  (12 px below HUD_LawChip)
    ///   HUD_Toast top-centre ends x 1410; HUD_Hotbar is bottom-centre 584 wide (x 668..1252, bottom
    ///   124..226) — the next 290+ px of the right column are free, so the panel never overlaps them.
    ///
    ///   HUD_Minimap                 top-right anchor/pivot (-24, -252), 368 × 314, direct child of HUD_Canvas
    ///     HUD_Minimap_Panel         ui_round_16 #14110F α0.93 (stretch)
    ///     HUD_Minimap_Outline       ui_outline_16 #3A322C α0.9 (stretch)
    ///     HUD_Minimap_Accent        amber #FFD27A strip 348 × 4 at (10, -8)
    ///     HUD_Minimap_Title         16 Bold amber, left, "ASHFORD" / "RED MESA" (12, -16, 170 × 24)
    ///     HUD_Minimap_Count         12 Bold muted, right, CountLine(layout) e.g. "22 places · N stores" (-12, -19, 150 × 18)
    ///     HUD_Minimap_Map           ui_round_8 #0F0D0C α0.95, 352 × 190 at (8, -46); MapPad 14 → the
    ///                               player-centred ResolveView window (GrandAshford 640×460 m at 2.2 px/m,
    ///                               ~160×86 m visible, world panned under the fixed centre arrow; legacy
    ///                               120×60 m whole-map layouts fill the inner box at 2.70 px/m)
    ///       HUD_Minimap_Block_i_Edge  (buildings + kiosks) 2 px darker outline rect behind the footprint
    ///       HUD_Minimap_Block_i       one plain rect per layout block (grass, lots, roads, sidewalks,
    ///                                 alleys, kiosks, buildings) in the readable town palette (see
    ///                                 MinimapFormat doc): road #6A625A, sidewalk #4A423A, alley #3F3B34,
    ///                                 kiosk #A98457, building #8A6F52, lot #3A332B, grass #2A2E22
    ///       HUD_Minimap_RoadDash_n    cream α0.32 centre-line dashes along every road (2 px thick)
    ///       HUD_Minimap_RoadLabel_n   "MAIN ST" / "LANE A" / "LANE B" 9 Bold ink #1B1713 along the road
    ///                                 when MinimapFormat.RoadLabelFits says it fits
    ///       HUD_Minimap_MarkerAnchor_<id>  view mode only: 6 × 6 ui_disc dot (category colour, α0.9) at the
    ///                               landmark's TRUE ViewPoint when MinimapFormat.ViewPlaceMarkersSpread moved its chip
    ///                               by > 2 px; built under _world before the chips so the dots paint underneath
    ///       HUD_Minimap_Marker_<id>   26 × 26 chip at the landmark's de-overlapped map point:
    ///         _Halo                 ui_disc halo behind the chip (0 generic, 32 store α0.30, 36 hero α0.46) in the
    ///                               category colour — business sites and hero landmarks pop over the map
    ///         _Ring                 ui_disc 26 in the category colour (bar amber #FFD27A, food coral
    ///                               #FF9E6B, retail cream #F5F1E6, motel sky #8FC8F5; α 0.95 store/hero, 0.72 generic)
    ///         _Back                 ui_disc 20 #1C1815
    ///         _Icon                 IconSprites.Get(landmark.IconId) 15 × 15 in the category colour
    ///         _Glyph                first letter (12 Bold, category colour) when the sprite is missing
    ///         _PipBack / _Pip       hero only (Motel HQ, bars): 12 / 8 px diamonds (square rotated 45°) #14110F /
    ///                               #FFF3D0 on the chip's top-right (+8, +8)
    ///       HUD_Minimap_HeroLabel_<id>   hero only, where room allows (MinimapFormat.HeroLabels): 13 px plate 20 px
    ///                               off the chip — _Back #14110F α0.82 + _Label 9 Bold cream #F5F1E6 (alpha
    ///                               0.55..1 by clearance; dropped when it fits nowhere)
    ///       HUD_Minimap_Player        20 × 20 root at the clamped player point:
    ///         _Halo                 ui_disc 24 #14110F α0.85
    ///         _Glow                 ui_disc 20 amber #FFD27A α0.30 (soft halo so the dot pops over blocks)
    ///         _Tick                 3 × 13 amber plain rect, pivot bottom-centre (needle, unchanged)
    ///         _Arrow                11 × 13 amber triangle wedge from a cached 16 × 16 white Texture2D built once,
    ///                               pivot bottom-centre, same rotation as the tick
    ///         _Dot                  ui_disc 11 amber
    ///       HUD_Minimap_Map_Outline   ui_outline_16 #3A322C α0.9 frame painted above the map content
    ///       HUD_Minimap_Compass       "N" 10 Bold muted at the map's top-left corner (north-up tick)
    ///     HUD_Minimap_Legend        strip at (8, -244), 352 × 56, 2 rows (30 px pitch, 24 px chips):
    ///       HUD_Minimap_Legend_Chip_1..n   icon (18 × 18, tinted with the marker category colour so the
    ///                                      legend matches the map) + label (12 Bold cream store / muted
    ///                                      non-store), placed from MinimapFormat.LegendChips(layout, 2)
    ///         _Icon / _Glyph / _Label
    ///       HUD_Minimap_Legend_More        "+N" (12 Bold muted, right-aligned, 26 px) for places that
    ///                                      did not fit (set from MinimapFormat.LegendChips(layout, 2))
    ///
    /// Heading (Wave 4): _Tick and _Arrow both rotate to MinimapFormat.SmoothHeading(previous,
    /// HeadingDegrees(Player.eulerAngles.y), Time.unscaledDeltaTime, 12 Hz, snap) — a damped shortest-arc
    /// follow at 12 Hz, snapped on the first frame after show / rebuild and whenever AccessibilityState.CameraBob
    /// is false (reduced motion), snapping the last 0.05° so the arrow comes to rest exactly and the steady
    /// state writes no rotation. The arrow sprite comes from a static 16 × 16 RGBA32 coverage triangle texture
    /// created once per domain (ArrowSprite), raycastTarget false; the arrow is a child of HUD_Minimap_Player
    /// and is never recreated per frame. Lifetime: Awake increments the static live-instance count, OnDestroy
    /// decrements it and, when the last MinimapHudUI is gone, ReleaseStaticResources() destroys the cached
    /// Sprite + its Texture2D and nulls the static refs (idempotent; another live instance keeps the shared
    /// cache alive; a new HUD after release rebuilds it cleanly). Marker halos / hero pips / hero labels are built once per layout in
    /// BuildContent (MinimapFormat.LandmarkPriority / MarkerHaloSize / MarkerHasPip / HeroLabels); the legend,
    /// panel (368 × 314), map (352 × 190) and every existing node name are unchanged.
    ///
    /// Data source: GameManager.Instance.State.player.currentCityId + the active scene name, resolved by
    /// MinimapFormat.ResolveView / Minimaps.LayoutFor: City_Ashford -> GrandAshford (the 640×460 m v5 Grand
    /// Town, player-centred), City_B -> Red Mesa (legacy 120×60 m author layout), any other scene -> hidden
    /// (root inactive), known state city with no scene name -> Minimaps.LayoutFor(cityId).
    /// The layout (blocks, dashes, labels, markers, legend, title, count) is rebuilt only when the
    /// resolved layout changes; the player marker moves every LateUpdate (no allocation: cached Player
    /// transform, re-found at most once a second if missing). Visibility: hidden while there is no
    /// GameManager / state / player, or the scene is not a playable street. HUD_Minimap is a direct
    /// "HUD_*" child of HUD_Canvas, so HudTitleGate switches it off with the rest of the live-run HUD on
    /// the Title / Character Select screens. Root localScale follows AccessibilityState.HudScale
    /// (0.8..1.2, default 1) like HotbarHudUI. Read-only: never writes WorldState, takes no input,
    /// never touches Time.timeScale, never registers with UIScreenStack / WorldTicker (pure Layer 0 HUD).
    ///
    /// UNITY-UNVERIFIED (no Editor here): real rendered layout / legacy font metrics (count line 12 Bold
    /// in 150 px, road labels 9 Bold, legend fit 6.8 px/char, "+N" clearance), 9-slice slicing of
    /// ui_round_8 / ui_round_16 / ui_outline_16 / ui_disc at these sizes (26 px marker chips, 11 px dot),
    /// the real Player transform in the built scenes, City_B scene name / city id pairing, HUD-scale
    /// interplay and the HudTitleGate frames. Validated offline by the pure MinimapFormatTests + the
    /// stub harness + real-DLL csc.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Underlord/Minimap HUD")]
    public sealed class MinimapHudUI : MonoBehaviour
    {
        // ------------------------------------------------------------------ layout constants (px, 1920×1080 reference)

        public const float PanelWidth = 368f;
        public const float PanelHeight = 314f;
        public const float MarginRight = 24f;
        /// <summary>Top edge of HUD_Minimap: 12 px below HUD_LawChip (which ends at y -240); clears HUD_PhaseChip (-156..-186), HUD_Cycle (-100..-144) and HUD_DayClock (-24..-88).</summary>
        public const float PanelTopY = -252f;
        public const float AccentInset = 10f;
        public const float AccentTopY = -8f;
        public const float AccentHeight = 4f;
        public const float TitleX = 12f;
        public const float TitleTopY = 16f;
        public const float TitleWidth = 170f;
        public const float TitleHeight = 24f;
        public const int TitleFontSize = 16;
        public const float CountWidth = 150f;
        public const float CountTopY = 19f;
        public const float CountHeight = 18f;
        public const int CountFontSize = 12;
        public const float MapX = 8f;
        public const float MapTopY = 46f;
        public const float MapWidth = 352f;
        public const float MapHeight = 190f;
        public const float LegendX = 8f;
        public const float LegendTopY = 244f;
        public const int LegendRows = MinimapFormat.LegendRowsDefault;
        public const float LegendHeight = 56f;
        public const float MarkerSize = MinimapFormat.MarkerSize;                    // 26
        public const float MarkerRingSize = MarkerSize;                              // 26
        public const float MarkerBackSize = MinimapFormat.MarkerBackSize;            // 20
        public const float MarkerIconSize = MinimapFormat.MarkerIconSize;            // 15
        public const int MarkerGlyphFontSize = MinimapFormat.MarkerGlyphFontSize;   // 12
        /// <summary>True-position anchor dot (ui_disc) under a marker chip that ViewPlaceMarkersSpread moved > MarkerAnchorMinShift px.</summary>
        public const float MarkerAnchorSize = 6f;
        public const float MarkerAnchorAlpha = 0.9f;
        public const float MarkerAnchorMinShift = 2f;
        public const float PlayerRootSize = 20f;
        public const float PlayerHaloSize = 24f;
        public const float PlayerGlowSize = 20f;
        public const float PlayerDotSize = 11f;
        public const float PlayerTickWidth = 3f;
        public const float PlayerTickLength = 13f;
        public const float PlayerArrowWidth = 11f;
        public const float PlayerArrowLength = 13f;
        /// <summary>Damped heading follow rate (Hz) — MinimapFormat.HeadingSmoothingHz (12).</summary>
        public const float HeadingSmoothingHz = MinimapFormat.HeadingSmoothingHz;
        /// <summary>Side of the cached white triangle texture used by the heading arrow (px).</summary>
        public const int ArrowTextureSize = 16;
        public const string ArrowTextureName = "HUD_Minimap_Arrow";
        public const float MarkerPipRotation = MinimapFormat.MarkerPipRotation;
        public const float PlayerGlowAlpha = 0.30f;
        public const float PanelAlpha = 0.93f;
        public const float MapAlpha = 0.95f;
        public const float OutlineAlpha = 0.9f;
        public const float RefreshInterval = 0.25f;
        public const float PlayerResolveInterval = 1f;
        public const int CompassFontSize = 10;
        public const string PlayerObjectName = "Player";
        public const string CompassLabel = "N";
        public const float RoadLabelMaxWidth = 140f;
        /// <summary>Player-centred view scale (px per metre) — MinimapFormat.ViewPxPerMetre (2.2: ~160 x 86 m in the 352 x 190 map).</summary>
        public const float ViewPxPerMetre = MinimapFormat.ViewPxPerMetre;

        // node names (main / Mika / Nadia can Find() them under HUD_Canvas)
        public const string RootName = "HUD_Minimap";
        public const string PanelName = "HUD_Minimap_Panel";
        public const string OutlineName = "HUD_Minimap_Outline";
        public const string AccentName = "HUD_Minimap_Accent";
        public const string TitleName = "HUD_Minimap_Title";
        public const string CountName = "HUD_Minimap_Count";
        public const string MapName = "HUD_Minimap_Map";
        public const string MapOutlineName = "HUD_Minimap_Map_Outline";
        public const string WorldName = "HUD_Minimap_World";             // scrolling world container (player-centred view)
        public const string BlockPrefix = "HUD_Minimap_Block_";          // + index 0..N-1 (layout.Blocks order)
        public const string EdgeSuffix = "_Edge";                        // building / kiosk outline behind Block_i
        public const string RoadDashPrefix = "HUD_Minimap_RoadDash_";    // + 0..n road centre-line dashes
        public const string RoadLabelPrefix = "HUD_Minimap_RoadLabel_";  // + 1..n road name labels
        public const string MarkerPrefix = "HUD_Minimap_Marker_";        // + landmark id
        public const string MarkerAnchorPrefix = "HUD_Minimap_MarkerAnchor_"; // + landmark id (true-position dot under a displaced chip)
        public const string RingSuffix = "_Ring";
        public const string BackSuffix = "_Back";
        public const string IconSuffix = "_Icon";
        public const string GlyphSuffix = "_Glyph";
        public const string HaloSuffix = "_Halo";
        public const string PipBackSuffix = "_PipBack";
        public const string PipSuffix = "_Pip";
        public const string HeroLabelPrefix = "HUD_Minimap_HeroLabel_";
        public const string PlayerName = "HUD_Minimap_Player";
        public const string PlayerHaloName = "HUD_Minimap_Player_Halo";
        public const string PlayerGlowName = "HUD_Minimap_Player_Glow";
        public const string PlayerDotName = "HUD_Minimap_Player_Dot";
        public const string PlayerTickName = "HUD_Minimap_Player_Tick";
        public const string PlayerArrowName = "HUD_Minimap_Player_Arrow";
        public const string CompassName = "HUD_Minimap_Compass";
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
            public Image Halo;
            public Image Ring;
            public Image Back;
            public Image Icon;
            public Text Glyph;
            public Image PipBack;
            public Image Pip;
            public int Priority;
            public string IconId = "";
            public string Category = "";
            public Color Tint = Color.white;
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
        private RectTransform _world;
        private RectTransform _markerParent;
        private RectTransform _legendRoot;
        private Text _legendMore;
        private readonly List<Image> _blockImages = new List<Image>();
        private readonly List<Image> _edgeImages = new List<Image>();
        private readonly List<Image> _dashImages = new List<Image>();
        private readonly List<Text> _roadLabels = new List<Text>();
        private readonly List<MarkerNodes> _markers = new List<MarkerNodes>();
        private readonly List<LegendNodes> _legendChips = new List<LegendNodes>();
        private readonly List<RectTransform> _heroLabelRoots = new List<RectTransform>();
        private readonly List<Text> _heroLabelLabels = new List<Text>();
        private readonly List<float> _heroLabelAlphas = new List<float>();
        private RectTransform _playerRoot;
        private Image _playerHalo;
        private Image _playerGlow;
        private Image _playerDot;
        private Image _playerTick;
        private Image _playerArrow;
        private Image _mapOutline;
        private Text _compass;
        private static Sprite _arrowSprite;
        private static Texture2D _arrowTexture;
        private static int _activeInstances;
        private bool _countedActive;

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
        private float _targetHeading;
        private float _playerHeadingApplied = float.NaN;
        private bool _headingInitialized;
        private Vector2 _playerWorldPos;
        private MinimapPoint _playerPoint;
        private string _titleText = "";
        private string _countText = "";
        private int _legendOverflow;
        private Vector2 _viewOffsetApplied;
        private bool _viewOffsetValid;
        private MinimapLayout _proceduralLayout;
        private string _proceduralCityId = "";
        private GeneratedCityLayout _proceduralSource;
        private float _proceduralOriginX, _proceduralOriginZ;
        /// <summary>True: the map is always the player-centred scrolling view (a top-left anchored world container under a fixed centre player arrow).</summary>
        private static readonly bool PlayerCentredView = true;

        // ------------------------------------------------------------------ read-outs

        /// <summary>True while the minimap panel is shown (false: no GameManager / state / player, or a non-playable scene).</summary>
        public bool IsVisible { get { return _visible; } }
        /// <summary>Root of the runtime-built panel (HUD_Minimap; null before the first build).</summary>
        public RectTransform Root { get { return _root; } }
        /// <summary>The map body rect (HUD_Minimap_Map; null before the first build).</summary>
        public RectTransform MapRect { get { return _map != null ? _map.rectTransform : null; } }
        /// <summary>The scrolling world container inside the map body (HUD_Minimap_World; null before build / while hidden).</summary>
        public RectTransform WorldRect { get { return _world; } }
        /// <summary>True while the player-centred view is active (the map content scrolls under the fixed centre player arrow).</summary>
        public bool PlayerCentred { get { return PlayerCentredView; } }
        /// <summary>The player marker root (HUD_Minimap_Player; null while hidden / before build).</summary>
        public RectTransform PlayerRoot { get { return _playerRoot; } }
        /// <summary>Active layout (null while hidden).</summary>
        public MinimapLayout Layout { get { return _layout; } }
        /// <summary>City id of the painted layout ("ashford" / "city_b"); "" while hidden.</summary>
        public string LayoutCityId { get { return _layout != null ? _layout.CityId : ""; } }
        public int LandmarkCount { get { return _layout != null ? _layout.Landmarks.Count : 0; } }
        public int StoreCount { get { return _layout != null ? _layout.StoreCount : 0; } }
        public int BlockCount { get { return _blockImages.Count; } }
        /// <summary>Number of 2 px building / kiosk outline rects behind the footprints (HUD_Minimap_Block_i_Edge).</summary>
        public int EdgeCount { get { return _edgeImages.Count; } }
        /// <summary>Number of road centre-line dash rects (HUD_Minimap_RoadDash_n).</summary>
        public int RoadDashCount { get { return _dashImages.Count; } }
        /// <summary>Number of road name labels drawn (HUD_Minimap_RoadLabel_n).</summary>
        public int RoadLabelCount { get { return _roadLabels.Count; } }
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
        /// <summary>Z rotation currently applied to the heading tick + arrow (smoothed follow of MinimapFormat.HeadingDegrees(Player yaw); snapped when CameraBob is off).</summary>
        public float HeadingDegrees { get { return _playerHeading; } }
        /// <summary>Un-smoothed target rotation MinimapFormat.HeadingDegrees(Player yaw) for this frame.</summary>
        public float TargetHeadingDegrees { get { return _targetHeading; } }
        /// <summary>Number of hero-landmark labels placed on the map (0..hero count; dropped when they fit nowhere).</summary>
        public int HeroLabelCount { get { return _heroLabelRoots.Count; } }
        /// <summary>Text of hero label index; "" out of range.</summary>
        public string HeroLabelText(int index)
        {
            if (index < 0 || index >= _heroLabelLabels.Count) return "";
            Text t = _heroLabelLabels[index];
            return t != null ? t.text : "";
        }
        /// <summary>Rect of hero label index (HUD_Minimap_HeroLabel_&lt;id&gt;); null out of range.</summary>
        public RectTransform HeroLabelRect(int index)
        {
            if (index < 0 || index >= _heroLabelRoots.Count) return null;
            return _heroLabelRoots[index];
        }
        /// <summary>Alpha applied to hero label index (0.55..1); 0 out of range.</summary>
        public float HeroLabelAlpha(int index)
        {
            if (index < 0 || index >= _heroLabelAlphas.Count) return 0f;
            return _heroLabelAlphas[index];
        }
        /// <summary>Text node of hero label index; null out of range.</summary>
        public Text HeroLabelNode(int index)
        {
            if (index < 0 || index >= _heroLabelLabels.Count) return null;
            return _heroLabelLabels[index];
        }
        /// <summary>Readability tier of a marker chip (3 hero, 2 store, 1 generic); 0 for unknown ids.</summary>
        public int MarkerPriority(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Priority : 0;
        }
        /// <summary>Halo Image of a marker chip (null for generic markers / unknown ids).</summary>
        public Image MarkerHalo(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Halo : null;
        }
        /// <summary>Hero diamond pip Image of a marker chip (null for non-hero markers / unknown ids).</summary>
        public Image MarkerPip(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Pip : null;
        }
        /// <summary>Hero diamond pip backing Image of a marker chip (null for non-hero markers / unknown ids).</summary>
        public Image MarkerPipBack(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.PipBack : null;
        }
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

        /// <summary>Category colour tint of a marker chip ring / icon (bar amber, food coral, retail cream, motel sky).</summary>
        public Color MarkerTint(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Tint : Color.white;
        }

        /// <summary>Category of a marker chip ("bar" | "food" | "retail" | "motel"); "" for unknown ids.</summary>
        public string MarkerCategory(string id)
        {
            MarkerNodes m = FindMarker(id);
            return m != null ? m.Category : "";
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
        /// <summary>The active heading arrow Image (HUD_Minimap_Player_Arrow, cached triangle sprite; null while hidden or if the sprite could not be created).</summary>
        public Image PlayerArrow { get { return _playerArrow; } }
        /// <summary>The active player marker dot Image (HUD_Minimap_Player_Dot; null while hidden).</summary>
        public Image PlayerDot { get { return _playerDot; } }
        /// <summary>The active player marker soft glow Image (HUD_Minimap_Player_Glow; null while hidden).</summary>
        public Image PlayerGlow { get { return _playerGlow; } }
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
        /// <summary>Building / kiosk outline Image at index (_edgeImages order); null out of range.</summary>
        public Image EdgeImage(int index)
        {
            if (index < 0 || index >= _edgeImages.Count) return null;
            return _edgeImages[index];
        }
        /// <summary>Road centre-line dash Image at index; null out of range.</summary>
        public Image RoadDashImage(int index)
        {
            if (index < 0 || index >= _dashImages.Count) return null;
            return _dashImages[index];
        }
        /// <summary>Road label Text at index; null out of range.</summary>
        public Text RoadLabelNode(int index)
        {
            if (index < 0 || index >= _roadLabels.Count) return null;
            return _roadLabels[index];
        }
        /// <summary>Legend chip icon Image at index (null when the chip draws the glyph fallback / out of range).</summary>
        public Image LegendChipIconImage(int index)
        {
            if (index < 0 || index >= _legendChips.Count) return null;
            return _legendChips[index].IconImage;
        }

        /// <summary>Compass "N" text node on the map (HUD_Minimap_Compass).</summary>
        public Text CompassNode { get { return _compass; } }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _countedActive = true;
            _activeInstances++;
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
            if (_countedActive)
            {
                _countedActive = false;
                if (_activeInstances > 0) _activeInstances--;
            }
            // Last live HUD gone (scene unload / domain reset): free the cached arrow sprite + texture so the
            // next MinimapHudUI rebuilds them cleanly. Another live instance keeps the shared cache alive.
            if (_activeInstances == 0) ReleaseStaticResources();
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

        /// <summary>Number of live MinimapHudUI instances (Awake ++, OnDestroy --). The cached arrow sprite + texture are released when this reaches 0.</summary>
        public static int ActiveInstanceCount { get { return _activeInstances; } }

        /// <summary>True while the shared heading-arrow Sprite is cached (released with the last live MinimapHudUI via ReleaseStaticResources).</summary>
        public static bool ArrowSpriteCached { get { return _arrowSprite != null; } }

        /// <summary>
        /// Destroys the cached heading-arrow Sprite and its 16 × 16 Texture2D and nulls the static refs so a
        /// scene reload / domain reset rebuilds them cleanly on the next ArrowSprite(). Called from OnDestroy
        /// once the last live MinimapHudUI is gone (Awake increments _activeInstances, OnDestroy decrements);
        /// while another instance is alive the shared sprite stays. Idempotent: the refs are nulled before the
        /// Destroy calls, so a second call (or a second destroy in the same frame) destroys nothing twice.
        /// </summary>
        public static void ReleaseStaticResources()
        {
            Sprite sprite = _arrowSprite;
            Texture2D texture = _arrowTexture;
            _arrowSprite = null;
            _arrowTexture = null;
            if (sprite != null) DestroyStaticObject(sprite);
            if (texture != null) DestroyStaticObject(texture);
        }

        private static void DestroyStaticObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        /// <summary>Programmatic setup (scene wiring / tests): parent for the built panel (null = this transform). Call before the first refresh.</summary>
        public void Configure(Transform parent)
        {
            if (parent != null && !ReferenceEquals(parent, transform)) _parentOverride = parent;
        }

        /// <summary>
        /// Re-resolves the scene/city layout, rebuilds blocks/dashes/labels/markers/legend/title when the
        /// layout changed, refreshes the player marker and collapses when there is no active game /
        /// non-playable scene. Never throws; resets the 0.25 s throttle timer.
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
                else
                {
                    string sceneName = ActiveSceneName();
                    Underlord.Gameplay.ProceduralCityBuilder proc = Underlord.Gameplay.ProceduralCityBuilder.Instance;
                    if (proc != null && proc.IsInProceduralCity && proc.ActiveLayout != null && sceneName != Minimaps.SceneRedMesa)
                    {
                        layout = ProceduralLayoutFor(proc);
                    }
                    else
                    {
                        layout = MinimapFormat.ResolveView(gm.State.player.currentCityId, sceneName);
                    }
                }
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

        /// <summary>
        /// Cached MinimapLayout for the active F1 procedural city (ProceduralCityBuilder.ActiveLayout built at
        /// ProceduralOrigin): rebuilt only when the city id, generated layout or world origin changes.
        /// </summary>
        private MinimapLayout ProceduralLayoutFor(Underlord.Gameplay.ProceduralCityBuilder proc)
        {
            GeneratedCityLayout gen = proc != null ? proc.ActiveLayout : null;
            if (gen == null) return null;
            string city = gen.cityId ?? "";
            float ox = Underlord.Gameplay.ProceduralCityBuilder.ProceduralOrigin.x;
            float oz = Underlord.Gameplay.ProceduralCityBuilder.ProceduralOrigin.z;
            if (_proceduralLayout != null && ReferenceEquals(_proceduralSource, gen) && _proceduralCityId == city
                && _proceduralOriginX == ox && _proceduralOriginZ == oz)
                return _proceduralLayout;
            _proceduralLayout = MinimapFormat.BuildProceduralLayout(gen, ox, oz);
            _proceduralSource = gen;
            _proceduralCityId = city;
            _proceduralOriginX = ox;
            _proceduralOriginZ = oz;
            return _proceduralLayout;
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
            _edgeImages.Clear();
            _dashImages.Clear();
            _roadLabels.Clear();
            _markers.Clear();
            _layout = null;
            _titleText = "";
            _countText = "";
            _legendOverflow = 0;
            _heroLabelRoots.Clear();
            _heroLabelLabels.Clear();
            _heroLabelAlphas.Clear();
            _playerVisible = false;
            _playerShown = false;
            _playerPoint = new MinimapPoint(0f, 0f);
            _playerWorldPos = Vector2.zero;
            _playerHeading = 0f;
            _targetHeading = 0f;
            _headingInitialized = false;
            _playerHeadingApplied = float.NaN;
            _world = null;
            _markerParent = null;
            _viewOffsetApplied = Vector2.zero;
            _viewOffsetValid = false;
            if (_title != null && _title.text.Length > 0) _title.text = "";
            if (_count != null && _count.text.Length > 0) _count.text = "";
        }

        private void ClearMapChildren()
        {
            if (_map != null) DestroyChildren(_map.transform);
            _blockImages.Clear();
            _edgeImages.Clear();
            _dashImages.Clear();
            _roadLabels.Clear();
            _markers.Clear();
            _heroLabelRoots.Clear();
            _heroLabelLabels.Clear();
            _heroLabelAlphas.Clear();
            _playerRoot = null;
            _playerHalo = null;
            _playerGlow = null;
            _playerDot = null;
            _playerTick = null;
            _playerArrow = null;
            _mapOutline = null;
            _compass = null;
            _world = null;
            _markerParent = null;
            _viewOffsetApplied = Vector2.zero;
            _viewOffsetValid = false;
            _playerHeadingApplied = float.NaN;
            _headingInitialized = false;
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
                1f, 1f, 1f, 1f, -12f, -CountTopY, CountWidth, CountHeight);

            _map = UiKit.MakeSizedImage(_root, MapName, UiKit.Round8(), HexColor(MinimapFormat.ColorMapBack, MapAlpha),
                0f, 1f, 0f, 1f, MapX, -MapTopY, MapWidth, MapHeight, false);
            UiKit.EnsureMask(_map.gameObject);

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

            if (PlayerCentredView)
            {
                // Player-centred view: HUD_Minimap_World is a top-left anchored container inside the map body
                // (clipped by the RectMask2D on HUD_Minimap_Map). Its anchoredPosition scrolls so the player's
                // world point stays under the fixed centre player arrow (MinimapFormat.ViewOffset); every
                // block / dash / label / marker is placed in unclamped view px (MinimapFormat.ViewBlock etc.).
                _world = UiKit.RectOf(UiKit.NewUiObject(WorldName, _map.transform));
                UiKit.Place(_world, 0f, 1f, 0f, 1f, 0f, 0f, 0f, 0f);
                _markerParent = _world;
                BuildBlocks(layout);
                BuildRoadDashes(layout);
                BuildRoadLabels(layout);
                List<MinimapPoint> pts = MinimapFormat.ViewPlaceMarkersSpread(layout, MinimapFormat.ViewPxPerMetre);
                BuildMarkerAnchors(layout, pts);
                BuildMarkers(layout, pts);
                BuildPlayerMarker();
                _mapOutline = UiKit.MakeStretchedImage(_map.transform, MapOutlineName, UiKit.Outline16(), WithAlpha(UiKit.Line, OutlineAlpha));
                BuildCompass();
                BuildLegend(layout);
            }
            else
            {
                // Legacy whole-map layout (not used by the HUD any more; kept for reference / source guards).
                BuildBlocks(layout);
                BuildRoadDashes(layout);
                BuildRoadLabels(layout);
                List<MinimapPoint> pts = MinimapFormat.PlaceMarkers(layout, MapWidth, MapHeight, MinimapFormat.MapPad, MinimapFormat.MarkerMinSeparation);
                BuildMarkers(layout, pts);
                BuildHeroLabels(layout, pts);
                BuildPlayerMarker();
                _mapOutline = UiKit.MakeStretchedImage(_map.transform, MapOutlineName, UiKit.Outline16(), WithAlpha(UiKit.Line, OutlineAlpha));
                BuildCompass();
                BuildLegend(layout);
            }
        }

        private void BuildBlocks(MinimapLayout layout)
        {
            // Player-centred view px, parented under the scrolling world container (_world): rects are NOT
            // clamped to the 0..MapWidth / 0..MapHeight box — the RectMask2D on HUD_Minimap_Map clips them.
            Transform parent = _world != null ? (Transform)_world : _map.transform;
            // Pass 1: 2 px darker outline rects behind the building / kiosk footprints (all edges first
            // so no building fill paints over a neighbour's outline).
            float edge = MinimapFormat.BlockOutlineWidth;
            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                MinimapBlock b = layout.Blocks[i];
                if (b == null) continue;
                string outline = MinimapFormat.BlockOutline(b.Kind);
                if (outline.Length == 0) continue;
                float x0, y0, x1, y1;
                MinimapFormat.ViewBlock(layout, b, MinimapFormat.ViewPxPerMetre, out x0, out y0, out x1, out y1);
                x0 -= edge; y0 -= edge; x1 += edge; y1 += edge;
                Image e = UiKit.MakeSizedImage(parent, BlockPrefix + i + EdgeSuffix, null, HexColor(outline, 1f),
                    0f, 1f, 0f, 1f, x0, -y0, x1 - x0, y1 - y0, false);
                _edgeImages.Add(e);
            }

            // Pass 2: block fills in layout order (grass, water, places, roads, alleys, sidewalks, kiosks, buildings).
            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                MinimapBlock b = layout.Blocks[i];
                if (b == null) continue;
                float x0, y0, x1, y1;
                MinimapFormat.ViewBlock(layout, b, MinimapFormat.ViewPxPerMetre, out x0, out y0, out x1, out y1);
                float w = x1 - x0; if (w < 1f) w = 1f;
                float h = y1 - y0; if (h < 1f) h = 1f;
                Color c = HexColor(MinimapFormat.BlockColor(b.Kind), MinimapFormat.BlockAlpha(b.Kind));
                Image img = UiKit.MakeSizedImage(parent, BlockPrefix + i, null, c,
                    0f, 1f, 0f, 1f, x0, -y0, w, h, false);
                _blockImages.Add(img);
            }
        }

        private void BuildRoadDashes(MinimapLayout layout)
        {
            Transform parent = _world != null ? (Transform)_world : _map.transform;
            Color dash = HexColor(MinimapFormat.ColorRoadDash, MinimapFormat.RoadDashAlpha);
            int n = 0;
            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                MinimapBlock b = layout.Blocks[i];
                if (b == null || b.Kind != MinimapFormat.KindRoad) continue;
                List<MinimapRect> rects = MinimapFormat.ViewRoadDashes(layout, b, MinimapFormat.ViewPxPerMetre);
                for (int k = 0; k < rects.Count; k++)
                {
                    MinimapRect r = rects[k];
                    Image img = UiKit.MakeSizedImage(parent, RoadDashPrefix + n, null, dash,
                        0f, 1f, 0f, 1f, r.X, -r.Y, r.W, r.H, false);
                    _dashImages.Add(img);
                    n++;
                }
            }
        }

        private void BuildRoadLabels(MinimapLayout layout)
        {
            // View mode: a road label sits at the block centre in view px when it is a horizontal road (w >= h)
            // and the horizontal length fits the text (len * RoadLabelCharWidth + RoadLabelPadding <= w).
            // Vertical roads are skipped. The label scrolls with _world like the rest of the map content.
            Transform parent = _world != null ? (Transform)_world : _map.transform;
            Color ink = HexColor(MinimapFormat.ColorRoadLabel, 1f);
            int n = 0;
            for (int i = 0; i < layout.Blocks.Count; i++)
            {
                MinimapBlock b = layout.Blocks[i];
                if (b == null || b.Kind != MinimapFormat.KindRoad || string.IsNullOrEmpty(b.Label)) continue;
                float x0, y0, x1, y1;
                MinimapFormat.ViewBlock(layout, b, MinimapFormat.ViewPxPerMetre, out x0, out y0, out x1, out y1);
                float w = x1 - x0, h = y1 - y0;
                if (w < h) continue;
                float need = b.Label.Length * MinimapFormat.RoadLabelCharWidth + MinimapFormat.RoadLabelPadding;
                if (w < need) continue;
                float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
                float lw = Math.Min(RoadLabelMaxWidth, Math.Max(24f, w - 8f));
                Text t = UiKit.MakeText(parent, RoadLabelPrefix + (n + 1), b.Label, MinimapFormat.RoadLabelFontSize, ink, true,
                    TextAnchor.MiddleCenter, 0f, 1f, 0.5f, 0.5f, cx, -cy, lw, 12f);
                _roadLabels.Add(t);
                n++;
            }
        }

        /// <summary>
        /// View mode: for every marker chip that MinimapFormat.ViewPlaceMarkersSpread displaced by more than
        /// MarkerAnchorMinShift (2 px) from its true ViewPoint, a small ui_disc dot (6 px, category colour,
        /// alpha 0.9) at the TRUE view px so the player still sees where the place really is. Built under
        /// _world (via _markerParent) BEFORE BuildMarkers, so the anchor dots paint under the chips; built
        /// once per layout in BuildContent (no per-frame work).
        /// </summary>
        private void BuildMarkerAnchors(MinimapLayout layout, List<MinimapPoint> pts)
        {
            if (layout == null || pts == null) return;
            Transform markerParent = _markerParent != null ? _markerParent : _map.transform;
            for (int i = 0; i < layout.Landmarks.Count && i < pts.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                if (lm == null) continue;
                MinimapPoint raw = MinimapFormat.ViewPoint(layout, lm.WorldX, lm.WorldZ, MinimapFormat.ViewPxPerMetre);
                if (MinimapFormat.Distance(pts[i], raw) <= MarkerAnchorMinShift) continue;
                string category = string.IsNullOrEmpty(lm.Category) ? MinimapFormat.CategoryFor(lm.Kind) : lm.Category;
                Color tint = HexColor(MinimapFormat.CategoryColor(category), MarkerAnchorAlpha);
                UiKit.MakeSizedImage(markerParent, MarkerAnchorPrefix + lm.Id, UiKit.Disc(), tint,
                    0.5f, 0.5f, 0.5f, 0.5f, raw.X, -raw.Y, MarkerAnchorSize, MarkerAnchorSize, false);
            }
        }

        private void BuildCompass()
        {
            _compass = UiKit.MakeText(_map.transform, CompassName, CompassLabel, CompassFontSize, HexColor(MinimapFormat.ColorCompass, 0.95f), true,
                TextAnchor.MiddleCenter, 0f, 1f, 0f, 1f, 4f, -3f, 16f, 14f);
        }

        private void BuildMarkers(MinimapLayout layout, List<MinimapPoint> pts)
        {
            Transform markerParent = _markerParent != null ? _markerParent : _map.transform;
            for (int i = 0; i < layout.Landmarks.Count; i++)
            {
                MinimapLandmark lm = layout.Landmarks[i];
                if (lm == null) continue;
                MinimapPoint mp = i < pts.Count ? pts[i] : layout.Project(lm.WorldX, lm.WorldZ, MapWidth, MapHeight, MinimapFormat.MapPad);
                string node = MarkerPrefix + lm.Id;
                string category = string.IsNullOrEmpty(lm.Category) ? MinimapFormat.CategoryFor(lm.Kind) : lm.Category;
                Color tint = HexColor(MinimapFormat.CategoryColor(category), 1f);
                int priority = MinimapFormat.LandmarkPriority(lm);
                float ringAlpha = MinimapFormat.MarkerRingAlpha(priority);

                RectTransform root = UiKit.RectOf(UiKit.NewUiObject(node, markerParent));
                UiKit.Place(root, 0f, 1f, 0.5f, 0.5f, mp.X, -mp.Y, MarkerSize, MarkerSize);

                Image halo = null;
                float haloSize = MinimapFormat.MarkerHaloSize(priority);
                if (haloSize > 0f)
                {
                    halo = UiKit.MakeSizedImage(root, node + HaloSuffix, UiKit.Disc(), WithAlpha(tint, MinimapFormat.MarkerHaloAlpha(priority)),
                        0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, haloSize, haloSize, false);
                }
                Image ring = UiKit.MakeSizedImage(root, node + RingSuffix, UiKit.Disc(), WithAlpha(tint, ringAlpha),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerRingSize, MarkerRingSize, false);
                Image back = UiKit.MakeSizedImage(root, node + BackSuffix, UiKit.Disc(), HexColor(MinimapFormat.ColorChipBack, 1f),
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerBackSize, MarkerBackSize, false);
                Image icon = UiKit.MakeSizedImage(root, node + IconSuffix, null, tint,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerIconSize, MarkerIconSize, false);
                Text glyph = UiKit.MakeText(root, node + GlyphSuffix, MinimapFormat.FallbackGlyph(lm.Label), MarkerGlyphFontSize,
                    tint, true, TextAnchor.MiddleCenter, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, MarkerSize, MarkerSize);
                glyph.gameObject.SetActive(false);

                Image pipBack = null, pip = null;
                if (MinimapFormat.MarkerHasPip(priority))
                {
                    float off = MinimapFormat.MarkerHeroPipOffset;
                    float pb = MinimapFormat.MarkerHeroPipBackSize;
                    float ps = MinimapFormat.MarkerHeroPipSize;
                    pipBack = UiKit.MakeSizedImage(root, node + PipBackSuffix, null, HexColor(MinimapFormat.ColorHeroPipBack, 0.95f),
                        0.5f, 0.5f, 0.5f, 0.5f, off, off, pb, pb, false);
                    if (pipBack.rectTransform != null) pipBack.rectTransform.localRotation = Quaternion.Euler(0f, 0f, MarkerPipRotation);
                    pip = UiKit.MakeSizedImage(root, node + PipSuffix, null, HexColor(MinimapFormat.ColorHeroPip, 1f),
                        0.5f, 0.5f, 0.5f, 0.5f, off, off, ps, ps, false);
                    if (pip.rectTransform != null) pip.rectTransform.localRotation = Quaternion.Euler(0f, 0f, MarkerPipRotation);
                }

                string iconId = "";
                Sprite sprite = string.IsNullOrEmpty(lm.IconId) ? null : IconSprites.Get(lm.IconId);
                if (sprite != null)
                {
                    icon.sprite = sprite;
                    icon.type = Image.Type.Simple;
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                    icon.color = tint;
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
                    Halo = halo,
                    Ring = ring,
                    Back = back,
                    Icon = icon,
                    Glyph = glyph,
                    PipBack = pipBack,
                    Pip = pip,
                    Priority = priority,
                    IconId = iconId,
                    Category = category,
                    Tint = tint,
                    Point = mp
                };
                _markers.Add(m);
            }
        }

        private void BuildHeroLabels(MinimapLayout layout, List<MinimapPoint> pts)
        {
            List<MinimapHeroLabel> labels = MinimapFormat.HeroLabels(layout, pts, MapWidth, MapHeight, MinimapFormat.MapPad);
            for (int i = 0; i < labels.Count; i++)
            {
                MinimapHeroLabel hl = labels[i];
                string node = HeroLabelPrefix + hl.Id;
                RectTransform root = UiKit.RectOf(UiKit.NewUiObject(node, _map.transform));
                UiKit.Place(root, 0f, 1f, 0.5f, 0.5f, hl.X, -hl.Y, hl.W, hl.H);
                UiKit.MakeStretchedImage(root, node + BackSuffix, null, HexColor(MinimapFormat.ColorHeroLabelBack, MinimapFormat.HeroLabelBackAlpha));
                Text label = UiKit.MakeText(root, node + LabelSuffix, hl.Text, MinimapFormat.HeroLabelFontSize,
                    HexColor(MinimapFormat.ColorHeroLabel, hl.Alpha), true, TextAnchor.MiddleCenter,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, hl.W, hl.H);
                _heroLabelRoots.Add(root);
                _heroLabelLabels.Add(label);
                _heroLabelAlphas.Add(hl.Alpha);
            }
        }

        private void BuildPlayerMarker()
        {
            _playerRoot = UiKit.RectOf(UiKit.NewUiObject(PlayerName, _map.transform));
            UiKit.Place(_playerRoot, 0f, 1f, 0.5f, 0.5f, 0f, 0f, PlayerRootSize, PlayerRootSize);
            _playerHalo = UiKit.MakeSizedImage(_playerRoot, PlayerHaloName, UiKit.Disc(), HexColor(MinimapFormat.ColorPlayerHalo, 0.85f),
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PlayerHaloSize, PlayerHaloSize, false);
            _playerGlow = UiKit.MakeSizedImage(_playerRoot, PlayerGlowName, UiKit.Disc(), HexColor(MinimapFormat.ColorPlayer, PlayerGlowAlpha),
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PlayerGlowSize, PlayerGlowSize, false);
            _playerTick = UiKit.MakeSizedImage(_playerRoot, PlayerTickName, null, UiKit.Amber,
                0.5f, 0.5f, 0.5f, 0f, 0f, 0f, PlayerTickWidth, PlayerTickLength, false);
            Sprite arrowSprite = ArrowSprite();
            _playerArrow = arrowSprite != null
                ? UiKit.MakeSizedImage(_playerRoot, PlayerArrowName, arrowSprite, UiKit.Amber,
                    0.5f, 0.5f, 0.5f, 0f, 0f, 0f, PlayerArrowWidth, PlayerArrowLength, false)
                : null;
            _playerDot = UiKit.MakeSizedImage(_playerRoot, PlayerDotName, UiKit.Disc(), UiKit.Amber,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PlayerDotSize, PlayerDotSize, false);
            _playerRoot.gameObject.SetActive(false);
            _playerShown = false;
            _playerVisible = false;
            _headingInitialized = false;
            _playerHeadingApplied = float.NaN;
        }

        /// <summary>
        /// Cached white 16 × 16 triangle sprite for the heading arrow (built once per domain, never per frame):
        /// apex at top-centre, base along the bottom edge, 1 px analytic anti-aliased coverage; clamped, bilinear,
        /// HideAndDontSave. The sprite and its texture are owned by this class (_arrowSprite / _arrowTexture)
        /// and freed by ReleaseStaticResources() when the last MinimapHudUI is destroyed. Returns null when
        /// the engine refuses texture / sprite creation (the old tick needle alone then still shows the
        /// heading); a texture created before a failure is destroyed again so no half-built resource leaks.
        /// </summary>
        private static Sprite ArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            Texture2D tex = null;
            Sprite sprite = null;
            try
            {
                const int n = ArrowTextureSize;
                tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                tex.name = ArrowTextureName;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.hideFlags = HideFlags.HideAndDontSave;
                Color32[] pixels = new Color32[n * n];
                byte white = 255;
                for (int y = 0; y < n; y++)
                {
                    float v = (y + 0.5f) / n;               // 0 at the base .. 1 at the apex
                    float half = (1f - v) * (n * 0.5f);      // triangle half-width on this row
                    for (int x = 0; x < n; x++)
                    {
                        float dx = Math.Abs(x + 0.5f - n * 0.5f);
                        float a = half - dx + 0.5f;
                        if (a < 0f) a = 0f; else if (a > 1f) a = 1f;
                        pixels[y * n + x] = new Color32(white, white, white, (byte)Math.Round(a * 255f));
                    }
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                sprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n, 0, SpriteMeshType.FullRect);
                if (sprite == null)
                {
                    DestroyStaticObject(tex);
                    return null;
                }
                sprite.name = ArrowTextureName;
                _arrowTexture = tex;
                _arrowSprite = sprite;
                return _arrowSprite;
            }
            catch (Exception)
            {
                if (sprite != null) DestroyStaticObject(sprite);
                if (tex != null) DestroyStaticObject(tex);
                return null;
            }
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

                Color tint = HexColor(string.IsNullOrEmpty(chip.ColorHex) ? MinimapFormat.ColorOther : chip.ColorHex, 1f);
                Color labelCol = chip.IsStore ? UiKit.Cream : UiKit.Muted;
                float labelX = MinimapFormat.LegendIconSize + MinimapFormat.LegendIconGap;
                float labelW = chip.Width - labelX; if (labelW < 1f) labelW = 1f;

                Image icon = UiKit.MakeSizedImage(root, node + IconSuffix, null, tint,
                    0f, 0.5f, 0f, 0.5f, 0f, 0f, MinimapFormat.LegendIconSize, MinimapFormat.LegendIconSize, false);
                Text glyph = UiKit.MakeText(root, node + GlyphSuffix, MinimapFormat.FallbackGlyph(chip.Label), MinimapFormat.LegendFontSize,
                    tint, true, TextAnchor.MiddleCenter, 0f, 0.5f, 0f, 0.5f, 0f, 0f, MinimapFormat.LegendIconSize, 18f);
                Text label = UiKit.MakeText(root, node + LabelSuffix, chip.Label, MinimapFormat.LegendFontSize,
                    labelCol, true, TextAnchor.MiddleLeft, 0f, 0.5f, 0f, 0.5f, labelX, 0f, labelW, 18f);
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
                _headingInitialized = false;
                _playerHeadingApplied = float.NaN;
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
            // Player-centred view: the arrow is fixed at the map centre and the world container scrolls
            // under it (its anchoredPosition puts the player's world point exactly at the map centre).
            _playerPoint.X = MapWidth * 0.5f;
            _playerPoint.Y = MapHeight * 0.5f;
            MinimapPoint off = MinimapFormat.ViewOffset(_layout, pos.x, pos.z, MapWidth, MapHeight, MinimapFormat.ViewPxPerMetre);
            Vector2 worldWant = new Vector2(off.X, off.Y);
            if (_world != null && (!_viewOffsetValid || _viewOffsetApplied != worldWant))
            {
                _world.anchoredPosition = worldWant;
                _viewOffsetApplied = worldWant;
                _viewOffsetValid = true;
            }
            float target = MinimapFormat.HeadingDegrees(yaw);
            _targetHeading = target;
            // Damped 12 Hz shortest-arc follow; snap on the first frame after show / rebuild and under
            // reduced motion (CameraBob off), so the arrow rests exactly and steals no rotation writes.
            bool snap = !_headingInitialized || !AccessibilityState.CameraBob;
            float heading = MinimapFormat.SmoothHeading(_playerHeading, target, Time.unscaledDeltaTime, HeadingSmoothingHz, snap);
            _playerHeading = heading;
            _headingInitialized = true;

            if (_playerRoot != null)
            {
                Vector2 want = new Vector2(MapWidth * 0.5f, -MapHeight * 0.5f);
                if (_playerRoot.anchoredPosition != want) _playerRoot.anchoredPosition = want;
                if (!_playerShown)
                {
                    _playerRoot.gameObject.SetActive(true);
                    _playerShown = true;
                }
            }
            if (_playerTick != null || _playerArrow != null)
            {
                if (float.IsNaN(_playerHeadingApplied) || Math.Abs(_playerHeadingApplied - heading) > 0.0005f)
                {
                    Quaternion rot = Quaternion.Euler(0f, 0f, heading);
                    if (_playerTick != null && _playerTick.rectTransform != null) _playerTick.rectTransform.localRotation = rot;
                    if (_playerArrow != null && _playerArrow.rectTransform != null) _playerArrow.rectTransform.localRotation = rot;
                    _playerHeadingApplied = heading;
                }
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
