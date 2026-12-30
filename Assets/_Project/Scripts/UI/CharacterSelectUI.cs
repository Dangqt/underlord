using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Core.Minigames;
using Underlord.Gameplay.Characters;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Character select screen ("THE LINEUP" full-screen pass): the 20 playable characters, story
    /// bible sections 4-6. Opened at New Game before the run starts (TitleScreenUI.OnStartClicked
    /// -> CharacterSelectUI.Open() when the optional `characterSelect` field is wired).
    ///
    /// Data: the roster and every field are read from the landed Core - WorldCatalog.playableCharacters
    /// (PlayableCharacterData: id, displayName, roleTag, age, familyId/familyDisplay, mainScheme,
    /// startCityId, tier, standingBand, standingLine, skill, boonName, boonText, bondName,
    /// bondCityId, bio) - grouped into the three families by familyId, and overlaid through
    /// CharacterSelectFormat.Resolve (missing fields fall back to the story-bible table; unknown
    /// ids still show Core's data). A catalog with no playableCharacters shows ErrorDataNotLoaded
    /// ("Character data not loaded") and cannot confirm.
    ///
    /// Confirm -> GameManager.Instance.NewGame(characterId) (Core v4: characterId, start city
    /// pre-unlocked, rival claimants, start boons) -> panel closes; the run is live. Cancel/Esc
    /// closes the panel and re-shows the scene's TitleScreenUI when one exists.
    ///
    /// Input (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER, plus clicking): arrows/WASD -
    /// Left/Right/A/D switch family, Up/Down/W/S move the row; Tab cycles family; 1-3 jump to that
    /// family; Enter/Space/E confirm; Esc/Backspace cancel. Clicking a card selects it; clicking
    /// the selected card again (or CSEL_Confirm) starts. A pointer drag on the hero stage
    /// (CSEL_Hero_Stage) rotates the model (presentation only).
    ///
    /// Runtime layout (BuildRuntimePanel, 1920 x 1080 reference, scales proportionally under the
    /// CanvasScaler e.g. 960 x 540 at 0.5; legacy uGUI Text/Image/Button/RawImage, UiKit helpers,
    /// built-in LegacyRuntime.ttf, no TMP):
    ///   CSEL_Panel (full-screen root, CanvasGroup for the open fade/slide)
    ///     CSEL_Dim              full-screen #0F0D0C a0.80 backdrop (raycast ON)
    ///     CSEL_LeftShade        x 0..640 full height #0F0D0C a0.55 darker left gradient feel
    ///     CSEL_Frame            transparent full-stretch anchor (RectMask2D via UiKit.EnsureMask)
    ///       CSEL_Left (x 64..520)
    ///         CSEL_Kicker "CHARACTER SELECT" 14 Bold amber / CSEL_Counter chip "20/20"
    ///         CSEL_Title "WHO IS COMING BACK?" 40 Bold cream / CSEL_Subtitle 16 muted (wrapped)
    ///         CSEL_FamilyTabs: CSEL_FamilyTab_Okane|Beaumont|Halloran (56 px rows, 6 px gap; _Bar 4 px
    ///           amber strip, _Emblem ui_disc 22 + _Dot, _Name 22 Bold, _Sub 13 muted "7 · Spirits
    ///           (Alcohol)", _Count) - selected = amber bar + cream name + brighter emblem
    ///         CSEL_RosterRail (RectMask2D): CSEL_Roster_Okane|Beaumont|Halloran (only the selected
    ///           family is active) each with 7 cards CSEL_Card_1..7 (456 wide, 72 px pitch, 60 high,
    ///           68 high when selected): _Outline, _Strip (4 px amber), _Marker "▶", _Name 21 Bold,
    ///           _Role 13 muted, _Stars (tier ★), _CityDot 8 px disc
    ///       CSEL_Hero_Glow (ui_disc, amber a0.05) + CSEL_Hero_Stage (RawImage 680 x 920 at x 560,
    ///         y 80; texture = CharacterSelectStage.Texture) + CSEL_Hero_Floor (ui_disc ellipse
    ///         460 x 56, amber a0.25, pulses on selection change) + CSEL_Hero_Medallion (ui_disc 220
    ///         fallback with CSEL_Hero_Initials 84 Bold amber) + CSEL_Hero_FallbackName +
    ///         CSEL_Hero_RotateHint "drag ↻ rotate"
    ///       CSEL_Right (x 1280..1856, w 576)
    ///         CSEL_FamilyCard (576 x 132): _Name 28 Bold cream, _Scheme 14 Bold amber, _Motto 14 muted
    ///         CSEL_StartCityCard (576 x 112): _Kicker "START CITY" 12 Bold amber, _Line 22 Bold
    ///           cream "ASHFORD · TIER 1", _Sub "T1 ★", _Dot_1..9 3x3 dot grid (deterministic cell)
    ///         CSEL_Dossier (576 x 512, PanelOpaque + Outline16 + RectMask2D): _Name 32 Bold, _Role
    ///           15 amber, _Meta 14 muted, _StandingKicker/_StandingText + _Pip_1..5 (24 x 8),
    ///           _Rule, _SkillLabel/_BoonLabel/_BondLabel/_BioLabel 11 Bold muted + _Skill/_Boon/
    ///           _Bond/_Bio 15/14 cream/muted wrapped + truncated
    ///       CSEL_Hint (NavHint legend), CSEL_Back (236 x 54 ghost pill "◀ BACK [Esc]"),
    ///         CSEL_Confirm_Glow (amber a0.22 strip) + CSEL_Confirm (436 x 64 amber Pill, ink text
    ///         "▶ START AS DARLENE"), CSEL_Error (top-centre red band), CSEL_Letterbox_Top /
    ///         CSEL_Letterbox_Bottom (0 -> 110 px 0.2 s close before NewGame)
    ///
    /// The wired-prefab path (Wire / WireColumn / UseWiredPanel) keeps the legacy combined header /
    /// multi-line CardRowText / single CSEL_Detail text and the synchronous confirm.
    ///
    /// Motion (all on Time.unscaledDeltaTime; Character Select is a Meta / timeScale 0 screen;
    /// Update is allocation-free and does nothing while hidden):
    ///   open     0.25 s CanvasGroup fade + left column slides in from -24 px / right from +24 px
    ///   family   0.18 s roster container slides in from +/-28 px + fades (alpha 0.2 -> 1)
    ///   select   0.24 s floor ring pulse (scale 1 -> 1.1 -> 1, alpha 0.25 -> 0.6 -> 0.25) and a
    ///            0.22 s hero RawImage alpha crossfade (0.3 -> 1) while the hero stage plays its
    ///            own 0.22 s swap scale-in
    ///   confirm  0.2 s letterbox close, then GameManager.Instance.NewGame(characterId)
    ///
    /// Hero stage: CharacterSelectStage (720 x 900 RT on layer 31, 3 point lights, idle turntable
    /// 18 deg/s + breathing sway + bob, drag-rotate via RotateBy(-dragDx * 0.35)). The old
    /// CharacterPreviewStage plumbing (WirePreviewStage / Preview) is kept compiling: a wired
    /// preview stage is still driven when present, otherwise the hero CharacterSelectStage feeds
    /// PreviewCharacterId / PreviewActive. A missing model keeps the initials medallion hero.
    /// </summary>
    public sealed class CharacterSelectUI : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const int ColumnCount = 3;
        public const int MaxRowsPerColumn = 7;
        public const string RuntimePanelName = "CSEL_Panel";

        // runtime layout (1920 x 1080 reference; scales proportionally under the CanvasScaler, e.g. 960 x 540 at 0.5)
        public const float CardWidth = 1920f;            // CSEL_Frame: full-stretch transparent anchor
        public const float CardHeight = 1080f;
        public const float LeftShadeWidth = 640f;
        public const float LeftColumnX = 64f;
        public const float LeftColumnWidth = 456f;
        public const float LeftColumnTop = 44f;
        public const float LeftSlidePx = 24f;
        public const float TabHeight = 56f;
        public const float TabGap = 6f;
        public const float TabPitch = 62f;
        public const float TabsTop = 134f;               // relative to CSEL_Left
        public const float RosterTop = 330f;             // relative to CSEL_Left
        public const float RosterHeight = 536f;
        public const float RosterPitch = 72f;            // card pitch (60 px card + 12 px gap, 68 px when selected)
        public const float RowHeight = 60f;              // RosterCardHeight (kept legacy name)
        public const float RowPitch = 72f;               // RosterPitch (kept legacy name)
        public const float RosterCardWidth = 456f;
        public const float RosterCardHeight = 60f;
        public const float RosterCardSelectedHeight = 68f;
        public const float RosterCardGrowOffset = 2f;
        public const float RosterSlidePx = 28f;
        public const float RosterSlideSeconds = 0.18f;
        public const float HeroLeftX = 560f;
        public const float HeroTop = 80f;
        public const float HeroWidth = 680f;
        public const float HeroHeight = 920f;
        public const float HeroMedallionSize = 220f;
        public const float RightWidth = 576f;
        public const float RightInset = 64f;
        public const float RightTop = 80f;
        public const float RightSlidePx = 24f;
        public const float BackWidth = 236f;
        public const float BackHeight = 54f;
        public const float CtaWidth = 436f;
        public const float CtaHeight = 64f;
        public const float OpenSeconds = 0.25f;
        public const float HeroFadeSeconds = 0.22f;
        public const float PulseSeconds = 0.24f;
        public const float CloseSeconds = 0.2f;
        public const float LetterboxMax = 110f;
        public const float FloorRingAlpha = 0.25f;
        public const float DragDegreesPerPixel = 0.35f;
        public const int StartCityDotCount = 9;

        // hud palette
        private static readonly Color BackdropColor = new Color(0.05882f, 0.05098f, 0.04706f, 0.80f);      // #0F0D0C alpha 0.80
        private static readonly Color LeftShadeColor = new Color(0.05882f, 0.05098f, 0.04706f, 0.55f);      // #0F0D0C alpha 0.55
        private static readonly Color FrameOutlineColor = new Color(0.22745f, 0.19608f, 0.17255f, 0.6f);    // #3A322C alpha 0.6
        private static readonly Color Cream = new Color(0.96078f, 0.94510f, 0.90196f, 1f);                  // #F5F1E6
        private static readonly Color Amber = new Color(1f, 0.82353f, 0.47843f, 1f);                        // #FFD27A
        private static readonly Color Muted = new Color(0.74510f, 0.78431f, 0.84706f, 1f);                  // #BEC8D8
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);                          // #FF9A8C
        private static readonly Color RowColor = UiKit.Panel2;                                              // ui_kit panel-2 #1C1815 alpha 0.95
        private static readonly Color Ink = new Color(0.07843f, 0.06667f, 0.05882f, 1f);                    // #14110F
        private static readonly Color TabIdleColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.55f);        // #14110F alpha 0.55
        private static readonly Color TabSelectedColor = new Color(1f, 0.82353f, 0.47843f, 0.12f);         // amber alpha 0.12
        private static readonly Color CardIdleColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.82f);       // #14110F alpha 0.82
        private static readonly Color CardSelectedColor = new Color(0.12549f, 0.10588f, 0.08627f, 0.97f);   // #201B16 alpha 0.97
        private static readonly Color GhostButtonColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.72f);    // #14110F alpha 0.72
        private static readonly Color PipOffColor = new Color(0.74510f, 0.78431f, 0.84706f, 0.22f);         // muted alpha 0.22
        private static readonly Color RuleColor = new Color(0.74510f, 0.78431f, 0.84706f, 0.15f);           // muted alpha 0.15
        private static readonly Color HeroGlowColor = new Color(1f, 0.82353f, 0.47843f, 0.05f);             // amber alpha 0.05
        private static readonly Color FloorRingColor = new Color(1f, 0.82353f, 0.47843f, FloorRingAlpha);   // amber alpha 0.25
        private static readonly Color ConfirmGlowColor = new Color(1f, 0.82353f, 0.47843f, 0.22f);          // amber alpha 0.22
        private static readonly Color LetterboxColor = new Color(0f, 0f, 0f, 0.96f);
        private static readonly Color ClearColor = new Color(1f, 1f, 1f, 0f);

        [Header("Panel (CSEL_Panel) — leave empty to build the panel in code")]
        [SerializeField] private GameObject panelRoot;      // CSEL_Panel
        [SerializeField] private Text kickerText;           // CSEL_Kicker ("CHARACTER SELECT")
        [SerializeField] private Text titleText;            // CSEL_Title ("WHO IS COMING BACK?")
        [SerializeField] private Text subtitleText;         // CSEL_Subtitle
        [SerializeField] private Text detailText;           // CSEL_Detail (selected card's full lines; wired prefab path)
        [SerializeField] private Text hintText;             // CSEL_Hint (legend / "[Enter] Start as <name> · [Esc] Back")
        [SerializeField] private Text errorText;            // CSEL_Error (red: No character selected / Character data not loaded)
        [SerializeField] private Button confirmButton;      // CSEL_Confirm
        [SerializeField] private Text confirmLabel;         // CSEL_Confirm_Label ("Start as <name>" / "▶ START AS <NAME>")
        [SerializeField] private Button backButton;         // CSEL_Back
        [SerializeField] private Text backLabel;            // CSEL_Back_Label ("Back" / "◀ BACK [Esc]")

        [Header("Columns (CSEL_Col_Okane / CSEL_Col_Beaumont / CSEL_Col_Halloran) — index 0..2")]
        [SerializeField] private GameObject[] columns = new GameObject[0];      // the 3 family roots (runtime: the crest tabs)
        [SerializeField] private Text[] columnHeaders = new Text[0];            // family name text

        [Header("O'Kane rows (runtime: CSEL_Roster_Okane / CSEL_Card_1..7)")]
        [SerializeField] private GameObject[] okaneRowRoots = new GameObject[0];
        [SerializeField] private Text[] okaneRowTexts = new Text[0];
        [SerializeField] private Button[] okaneRowButtons = new Button[0];

        [Header("Beaumont rows (runtime: CSEL_Roster_Beaumont / CSEL_Card_1..7)")]
        [SerializeField] private GameObject[] beaumontRowRoots = new GameObject[0];
        [SerializeField] private Text[] beaumontRowTexts = new Text[0];
        [SerializeField] private Button[] beaumontRowButtons = new Button[0];

        [Header("Halloran rows (runtime: CSEL_Roster_Halloran / CSEL_Card_1..7)")]
        [SerializeField] private GameObject[] halloranRowRoots = new GameObject[0];
        [SerializeField] private Text[] halloranRowTexts = new Text[0];
        [SerializeField] private Button[] halloranRowButtons = new Button[0];

        [Header("Behaviour")]
        [Tooltip("When no serialized nodes are assigned, build CSEL_Panel in code (full-screen lineup: crest tabs + roster rail + hero stage + dossier).")]
        [SerializeField] private bool buildRuntimePanelWhenMissing = true;
        [Tooltip("Show the scene's TitleScreenUI again when the player cancels (Esc / Back).")]
        [SerializeField] private bool returnToTitleOnCancel = true;

        private readonly List<PlayableCharacterData> _roster = new List<PlayableCharacterData>();
        private readonly List<string>[] _columnIds = { new List<string>(), new List<string>(), new List<string>() };
        private readonly Dictionary<string, CharacterSelectFormat.CharacterCard> _cards = new Dictionary<string, CharacterSelectFormat.CharacterCard>(StringComparer.Ordinal);
        private readonly string[][] _rowTextsCache = { new string[MaxRowsPerColumn], new string[MaxRowsPerColumn], new string[MaxRowsPerColumn] };
        private readonly string[] _columnHeadersCache = new string[ColumnCount];

        private string _selectedId = "";
        private string _detailValue = "";
        private string _hintValue = "";
        private string _errorValue = "";
        private string _confirmValue = "";
        private UnityAction[][] _rowActions = new UnityAction[ColumnCount][];
        private UnityAction[] _tabActions;
        private UnityAction _confirmAction;
        private UnityAction _backAction;
        private bool _buttonsBound;
        private bool _runtimeBuilt;
        private bool _warned;

        // runtime-layout nodes (null on a wired prefab panel)
        private bool _runtimeLayout;
        private Image frameImage;
        private Text counterLabel;
        private Image[] columnAccents;
        private Text[] columnSubHeaders;
        private Text[] columnCounts;
        private Image[] columnEmblems;
        private Image[] columnEmblemDots;
        private Image[] columnTabImages;
        private Text[][] rowMetaTexts;
        private Text[][] rowStarsTexts;
        private Text[][] rowMarkersTexts;
        private Image[][] rowStripsImages;
        private Image[][] rowDotsImages;
        private Image[][] rowOutlineImages;
        private CharacterSelectCardHover[][] rowHovers;

        // hero stage nodes
        private RawImage _heroRaw;
        private Image heroMedallion;
        private Text heroInitials;
        private Text heroFallbackName;
        private RectTransform _floorRect;
        private Image _floorImage;

        // right column nodes
        private Text familyCardName;
        private Text familyCardScheme;
        private Text familyCardMotto;
        private Text startCityKicker;
        private Text startCityLine;
        private Text startCityTier;
        private Image[] startCityDots;
        private Text dossierName;
        private Text dossierRole;
        private Text dossierMeta;
        private Text dossierStandingKicker;
        private Text dossierStandingText;
        private Image[] dossierPips;
        private Text dossierSkillLabel;
        private Text dossierSkill;
        private Text dossierBoonLabel;
        private Text dossierBoon;
        private Text dossierBondLabel;
        private Text dossierBond;
        private Text dossierBioLabel;
        private Text dossierBio;

        // motion state (unscaled seconds; Update is allocation-free and idle when hidden)
        private CanvasGroup _panelGroup;
        private RectTransform _leftRect;
        private RectTransform _rightRect;
        private Vector2 _leftBase;
        private Vector2 _rightBase;
        private float _openT = OpenSeconds;
        private RectTransform[] _rosterRects;
        private CanvasGroup[] _rosterGroups;
        private float _rosterT = RosterSlideSeconds;
        private int _rosterDir = 1;
        private int _shownFamily = -1;
        private float _pulseT = PulseSeconds;
        private string _pulseId = "";
        private float _heroFadeT = HeroFadeSeconds;
        private Image _confirmGlow;
        private RectTransform _barTop;
        private RectTransform _barBottom;
        private bool _confirming;
        private float _confirmT;
        private string _confirmId = "";
        private bool _dragging;

        // preview / hero stage plumbing
        private CharacterPreviewStage _preview;
        private bool _ownsPreview;
        private CharacterSelectStage _stage;
        private bool _ownsStage;
        private string _previewId = "";
        private bool _previewActive;

        /// <summary>Raised after GameManager.NewGame(characterId) succeeds with the chosen id.</summary>
        public event Action<string> CharacterStarted;

        /// <summary>True while the character-select panel is showing.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>Number of characters offered by the current Core catalog (0 when data is not loaded).</summary>
        public int CharacterCount { get { return _roster.Count; } }

        /// <summary>True when the Core catalog offered at least one playable character.</summary>
        public bool HasCharacterData { get { return _roster.Count > 0; } }

        /// <summary>The selected character id ("" when nothing is offered).</summary>
        public string SelectedId { get { return _selectedId; } }

        /// <summary>Display name of the selected character ("" when none).</summary>
        public string SelectedName { get { return SelectedCard() != null ? SelectedCard().name : ""; } }

        /// <summary>Selected column 0..2 (0 O'Kane, 1 Beaumont, 2 Halloran; -1 when nothing is selected).</summary>
        public int SelectedColumn { get { return ColumnOf(_selectedId); } }

        /// <summary>Selected row inside its column 0..6 (-1 when nothing is selected).</summary>
        public int SelectedRowInColumn { get { return RowOf(_selectedId); } }

        /// <summary>Last error line (CharacterSelectFormat.ErrorNoSelection / ErrorDataNotLoaded / "").</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Last hint line written to CSEL_Hint.</summary>
        public string HintText { get { return _hintValue; } }

        /// <summary>Last error line written to CSEL_Error ("" when none).</summary>
        public string ErrorText { get { return _errorValue; } }

        /// <summary>Last confirm label written to CSEL_Confirm_Label / CSEL_Confirm.</summary>
        public string ConfirmLabelText { get { return _confirmValue; } }

        /// <summary>Last detail text written to CSEL_Detail (the selected card's eight lines; wired prefab path).</summary>
        public string DetailText { get { return _detailValue; } }

        /// <summary>True when the panel was built in code (no serialized nodes).</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>Last character id handed to the hero stage's Show ("" before the first Open / after Close).</summary>
        public string PreviewCharacterId { get { return _previewId; } }

        /// <summary>True when the hero stage reported a model for the selected character: CSEL_Hero_Stage shows the live turntable and the medallion hero is hidden.</summary>
        public bool PreviewActive { get { return _previewActive; } }

        /// <summary>The legacy turntable preview stage (null unless wired via WirePreviewStage; the runtime layout uses Stage).</summary>
        public CharacterPreviewStage Preview { get { return _preview; } }

        /// <summary>The hero 3D stage (null on the wired-prefab path / before the first runtime Refresh with a selection).</summary>
        public CharacterSelectStage Stage { get { return _stage; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            if (_confirming) FlushConfirm();
            UnbindButtons();
            IsVisible = false;
            _openT = OpenSeconds;
            _dragging = false;
            UiTransition.Deactivate(panelRoot);
            HidePreview();
        }

        private void OnDestroy()
        {
            if (_stage != null)
            {
                if (_ownsStage)
                {
                    try { _stage.Dispose(); } catch (Exception) { }
                    _stage = null;
                    _ownsStage = false;
                }
                else
                {
                    try { _stage.Hide(); } catch (Exception) { }
                }
            }
            if (_preview != null)
            {
                if (_ownsPreview)
                {
                    try { _preview.Dispose(); } catch (Exception) { }
                    _preview = null;
                    _ownsPreview = false;
                }
                else
                {
                    try { _preview.Hide(); } catch (Exception) { }
                }
            }
            _previewId = "";
            _previewActive = false;
        }

        private void Update()
        {
            if (_confirming) { TickConfirm(); return; }
            if (IsVisible) TickMotion(Time.unscaledDeltaTime);
#if ENABLE_LEGACY_INPUT_MANAGER
            // Legacy Input Manager enabled (Active Input Handling = Old or Both). Under New-only
            // this is compiled out: use MoveRow / SwitchColumn / SelectFamily / ConfirmSelected /
            // Cancel from the buttons or code.
            if (!IsVisible) return;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) { MoveRow(-1); return; }
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) { MoveRow(1); return; }
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) { SwitchColumn(-1); return; }
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) { SwitchColumn(1); return; }
            if (Input.GetKeyDown(KeyCode.Tab)) { SwitchColumn(1); return; }
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) { SelectFamily(0); return; }
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) { SelectFamily(1); return; }
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) { SelectFamily(2); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E)) { ConfirmSelected(); return; }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace)) { Cancel(); return; }
#endif
        }

        // ------------------------------------------------------------------ pointer drag (hero rotate, presentation only)

        /// <summary>Begins a hero rotation only when the press started inside the CSEL_Hero_Stage rect.</summary>
        public void OnBeginDrag(PointerEventData eventData)
        {
            _dragging = false;
            if (!IsVisible || _confirming || _heroRaw == null || eventData == null) return;
            RectTransform rt = _heroRaw.rectTransform;
            if (rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, eventData.position, eventData.pressEventCamera)) _dragging = true;
        }

        /// <summary>Drag on the hero: stage.RotateBy(-dragDx * 0.35 deg/px).</summary>
        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _stage == null || eventData == null) return;
            try { _stage.RotateBy(-eventData.delta.x * DragDegreesPerPixel); }
            catch (Exception) { }
        }

        /// <summary>Ends the hero rotation drag.</summary>
        public void OnEndDrag(PointerEventData eventData)
        {
            _dragging = false;
        }

        private void HandleStateReplaced()
        {
            if (!IsVisible) return;
            LoadRoster(GameManager.Instance != null ? GameManager.Instance.Catalog : null);
            if (_roster.Count == 0)
            {
                LastError = CharacterSelectFormat.ErrorDataNotLoaded;
                _selectedId = "";
            }
            else if (ColumnOf(_selectedId) < 0)
            {
                _selectedId = FirstId();
            }
            Refresh();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// Opens the character-select panel for a New Game: reads the Core roster
        /// (WorldCatalog.playableCharacters), keeps the last selection when still available, and
        /// shows the panel (open fade + slide). With no Core character data the panel still opens
        /// and shows ErrorDataNotLoaded.
        /// </summary>
        public void Open()
        {
            EnsureUi();
            GameManager gm = GameManager.Instance;
            bool loaded = LoadRoster(gm != null ? gm.Catalog : null);
            LastError = loaded ? "" : CharacterSelectFormat.ErrorDataNotLoaded;
            _selectedId = loaded ? EnsureSelection() : "";
            if (panelRoot == null) return;
            IsVisible = true;
            _confirming = false;
            _confirmId = "";
            _dragging = false;
            _openT = 0f;
            if (_panelGroup != null && isActiveAndEnabled) _panelGroup.alpha = 0f;
            if (_runtimeLayout) { _shownFamily = -1; _pulseId = ""; _rosterT = RosterSlideSeconds; _pulseT = PulseSeconds; _heroFadeT = HeroFadeSeconds; }
            UiTransition.Activate(panelRoot);
            Refresh();
        }

        /// <summary>Hides the panel (no title re-show; use Cancel for the Back path) and switches the hero stage off.</summary>
        public void Close()
        {
            IsVisible = false;
            _confirming = false;
            _confirmId = "";
            _dragging = false;
            _openT = OpenSeconds;
            ApplyLetterbox(0f);
            UiTransition.Deactivate(panelRoot);
            HidePreview();
        }

        /// <summary>Back / Esc: closes the panel, clears errors and shows the scene's TitleScreenUI when one exists.</summary>
        public void Cancel()
        {
            if (_confirming) { _confirming = false; _confirmId = ""; ApplyLetterbox(0f); }
            LastError = "";
            _errorValue = "";
            SetText(errorText, "");
            if (errorText != null) SetActiveSafe(errorText.gameObject, false);
            Close();
            if (!returnToTitleOnCancel) return;
            TitleScreenUI[] titles = FindObjectsByType<TitleScreenUI>(FindObjectsInactive.Include);
            for (int i = 0; i < titles.Length; i++)
            {
                if (titles[i] == null) continue;
                titles[i].Show();
                break;
            }
        }

        /// <summary>Re-reads the Core roster (when needed) and rewrites every CSEL_* text, colour and button state.</summary>
        public void Refresh()
        {
            if (panelRoot == null) return;
            SetText(kickerText, CharacterSelectFormat.Kicker);
            SetText(titleText, CharacterSelectFormat.Title);
            SetText(subtitleText, CharacterSelectFormat.Subtitle);
            SetText(backLabel, _runtimeLayout ? CharacterSelectFormat.BackButtonLabel : CharacterSelectFormat.BackLabel);
            if (counterLabel != null)
                SetText(counterLabel, _runtimeLayout
                    ? CharacterSelectFormat.CounterChip(_roster.Count, CharacterSelectFormat.CharacterCount)
                    : CharacterSelectFormat.CounterLine(_roster.Count, CountHouses()));

            if (_roster.Count == 0)
            {
                for (int c = 0; c < ColumnCount; c++)
                {
                    string familyId = CharacterSelectFormat.FamilyIds[c];
                    _columnHeadersCache[c] = CharacterSelectFormat.FamilyHeader(familyId, 0);
                    WriteColumnHeader(c, familyId, 0, false);
                    clearRows(c);
                    GameObject column = Get(columns, c);
                    if (column != null) SetActiveSafe(column, true);
                }
                _detailValue = "";
                WriteDossier(null);
                WriteFamilyCard("");
                WriteStartCity(null);
                UpdatePreview("");
                if (_runtimeLayout) TrackPulse("");
                _hintValue = CharacterSelectFormat.NavHint;
                _confirmValue = "";
                _errorValue = string.IsNullOrEmpty(LastError) ? CharacterSelectFormat.ErrorDataNotLoaded : LastError;
                SetText(detailText, _detailValue);
                SetText(hintText, _hintValue);
                SetText(errorText, _errorValue);
                if (errorText != null) { errorText.color = Red; SetActiveSafe(errorText.gameObject, _errorValue.Length > 0); }
                SetText(confirmLabel, _confirmValue);
                if (confirmButton != null) confirmButton.interactable = false;
                if (_confirmGlow != null) SetActiveSafe(_confirmGlow.gameObject, false);
                return;
            }

            if (ColumnOf(_selectedId) < 0) _selectedId = FirstId();
            CharacterSelectFormat.CharacterCard selected = SelectedCard();
            int selectedColumn = ColumnOf(_selectedId);

            for (int c = 0; c < ColumnCount; c++)
            {
                string familyId = CharacterSelectFormat.FamilyIds[c];
                int count = _columnIds[c].Count;
                _columnHeadersCache[c] = CharacterSelectFormat.FamilyHeader(familyId, count);
                WriteColumnHeader(c, familyId, count, c == selectedColumn);
                writeRows(c, count);
                GameObject column = Get(columns, c);
                if (column != null) SetActiveSafe(column, true);
            }

            _detailValue = selected != null ? CharacterSelectFormat.DetailText(selected) : "";
            WriteDossier(selected);
            WriteFamilyCard(selectedColumn >= 0 ? CharacterSelectFormat.FamilyIds[selectedColumn] : "");
            WriteStartCity(selected);
            UpdatePreview(selected != null ? _selectedId : "");
            if (_runtimeLayout)
            {
                TrackFamily(selectedColumn);
                TrackPulse(selected != null ? _selectedId : "");
            }
            // runtime footer keeps the fixed controls legend; the wired prefab keeps the legacy "<name>" hint
            _hintValue = _runtimeLayout || selected == null ? CharacterSelectFormat.NavHint : CharacterSelectFormat.Hint(selected);
            _confirmValue = selected != null
                ? (_runtimeLayout ? CharacterSelectFormat.CtaButtonLabel(selected.name) : CharacterSelectFormat.ConfirmLabel(selected))
                : "";
            _errorValue = LastError ?? "";
            SetText(detailText, _detailValue);
            SetText(hintText, _hintValue);
            SetText(errorText, _errorValue);
            if (errorText != null) { errorText.color = Red; SetActiveSafe(errorText.gameObject, _errorValue.Length > 0); }
            SetText(confirmLabel, _confirmValue);
            if (confirmButton != null) confirmButton.interactable = selected != null && !_confirming;
            if (_confirmGlow != null) SetActiveSafe(_confirmGlow.gameObject, selected != null);
        }

        private int CountHouses()
        {
            int n = 0;
            for (int c = 0; c < ColumnCount; c++) if (_columnIds[c].Count > 0) n++;
            return n;
        }

        /// <summary>Writes one family tab. Runtime layout: crest tab (emblem + count + name + "7 · Spirits (Alcohol)" + amber bar when selected). Wired prefab: the combined FamilyHeader text in amber (unchanged).</summary>
        private void WriteColumnHeader(int c, string familyId, int count, bool selectedColumn)
        {
            Text header = Get(columnHeaders, c);
            if (!_runtimeLayout)
            {
                SetText(header, _columnHeadersCache[c]);
                if (header != null) header.color = Amber;
                return;
            }
            bool active = count > 0;
            bool on = active && selectedColumn;
            if (header != null)
            {
                SetText(header, CharacterSelectFormat.FamilyUpper(familyId));
                header.color = on ? Cream : (active ? Muted : new Color(Muted.r, Muted.g, Muted.b, 0.4f));
            }
            Text sub = Get(columnSubHeaders, c);
            if (sub != null)
            {
                SetText(sub, CharacterSelectFormat.FamilyTabLine(familyId, count));
                sub.color = on ? Cream : Muted;
            }
            Color accentColor = FamilyAccent(familyId);
            Image accent = Get(columnAccents, c);
            if (accent != null) accent.color = new Color(accentColor.r, accentColor.g, accentColor.b, on ? 1f : 0f);
            Text countText = Get(columnCounts, c);
            if (countText != null)
            {
                SetText(countText, count.ToString());
                countText.color = on ? accentColor : Muted;
            }
            Image emblem = Get(columnEmblems, c);
            if (emblem != null) emblem.color = on ? accentColor : new Color(Muted.r, Muted.g, Muted.b, active ? 0.6f : 0.25f);
            Image dot = Get(columnEmblemDots, c);
            if (dot != null) dot.color = new Color(Ink.r, Ink.g, Ink.b, on ? 1f : 0.35f);
            Image tabImg = Get(columnTabImages, c);
            if (tabImg != null) UiKit.Style(tabImg, UiKit.Round8(), on ? TabSelectedColor : TabIdleColor, true);
        }

        /// <summary>Runtime only: writes the right-column family card, start-city card and dossier from the selected card (all values from Core + CharacterSelectFormat).</summary>
        private void WriteDossier(CharacterSelectFormat.CharacterCard selected)
        {
            if (!_runtimeLayout) return;
            bool has = selected != null && selected.valid;
            SetText(dossierName, has ? selected.name : "");
            SetText(dossierRole, has ? selected.roleTag : "");
            SetText(dossierMeta, has ? CharacterSelectFormat.MetaLine(selected) : "");
            SetText(dossierStandingKicker, CharacterSelectFormat.DossierLabels.Standing);
            SetText(dossierStandingText, has ? selected.standingBand : "");
            int pips = has ? CharacterSelectFormat.StandingPipCount(selected.standingBand) : 0;
            if (dossierPips != null)
            {
                for (int i = 0; i < dossierPips.Length; i++)
                {
                    Image pip = dossierPips[i];
                    if (pip != null) pip.color = i < pips ? Amber : PipOffColor;
                }
            }
            SetText(dossierSkillLabel, CharacterSelectFormat.DossierLabels.Skill);
            SetText(dossierSkill, has ? CharacterSelectFormat.DossierSkill(selected) : "");
            SetText(dossierBoonLabel, CharacterSelectFormat.DossierLabels.Boon);
            SetText(dossierBoon, has ? CharacterSelectFormat.DossierBoon(selected) : "");
            SetText(dossierBondLabel, CharacterSelectFormat.DossierLabels.Bond);
            SetText(dossierBond, has ? CharacterSelectFormat.DossierBond(selected) : "");
            SetText(dossierBioLabel, CharacterSelectFormat.DossierLabels.Bio);
            SetText(dossierBio, has ? CharacterSelectFormat.DossierBio(selected) : "");
            SetText(heroInitials, has ? CharacterSelectFormat.DetailInitials(selected) : "");
            SetText(heroFallbackName, has ? selected.name : "");
        }

        /// <summary>Family signature accent colour (CharacterFamilyStyle.AccentHex), amber #FFD27A when empty/unknown.</summary>
        private static Color FamilyAccent(string familyId)
        {
            string hex = CharacterFamilyStyle.AccentHex(familyId);
            if (!CharacterPalette.IsHex(hex)) return Amber;
            return CharacterPalette.ToColor(hex);
        }

        private void WriteFamilyCard(string familyId)
        {
            if (!_runtimeLayout) return;
            SetText(familyCardName, CharacterSelectFormat.FamilyName(familyId));
            SetText(familyCardScheme, CharacterSelectFormat.FamilySchemeCaption(familyId));
            if (familyCardScheme != null) familyCardScheme.color = FamilyAccent(familyId);
            SetText(familyCardMotto, CharacterSelectFormat.FamilyMotto(familyId));
        }

        private void WriteStartCity(CharacterSelectFormat.CharacterCard selected)
        {
            if (!_runtimeLayout) return;
            bool has = selected != null && selected.valid;
            SetText(startCityKicker, CharacterSelectFormat.StartCityKicker);
            SetText(startCityLine, has ? CharacterSelectFormat.StartCityCardLine(selected) : "");
            SetText(startCityTier, has ? CharacterSelectFormat.StartCityTierStars(selected) : "");
            int cell = has ? CharacterSelectFormat.StartCityCell(selected.cityName, selected.tier) : -1;
            if (startCityDots != null)
            {
                for (int i = 0; i < startCityDots.Length; i++)
                {
                    Image dot = startCityDots[i];
                    if (dot != null) dot.color = has && i == cell ? Amber : PipOffColor;
                }
            }
        }

        // ------------------------------------------------------------------ hero 3D stage + legacy preview plumbing

        /// <summary>
        /// Test / wiring seam: use `stage` as the legacy CharacterPreviewStage (the UI does not own
        /// it then and only calls Hide() on it). Null clears the seam. With no seam the runtime
        /// layout drives the hero CharacterSelectStage instead.
        /// </summary>
        public void WirePreviewStage(CharacterPreviewStage stage)
        {
            if (_preview != null && _ownsPreview && !ReferenceEquals(_preview, stage))
            {
                try { _preview.Dispose(); } catch (Exception) { }
            }
            _preview = stage;
            _ownsPreview = false;
            _previewId = "";
            _previewActive = false;
        }

        /// <summary>Test / wiring seam: use `stage` as the hero 3D stage (the UI does not own it then and only calls Hide() on it). Null clears the seam.</summary>
        public void WireStage(CharacterSelectStage stage)
        {
            if (_stage != null && _ownsStage && !ReferenceEquals(_stage, stage))
            {
                try { _stage.Dispose(); } catch (Exception) { }
            }
            _stage = stage;
            _ownsStage = false;
            if (_stage != null)
            {
                try { _stage.Ensure(transform); } catch (Exception) { }
            }
            _previewId = "";
            _previewActive = false;
        }

        private CharacterSelectStage EnsureStage()
        {
            if (!_runtimeLayout) return null;           // prefab panels never build the hero stage
            if (_stage != null) return _stage;
            if (gameObject != null)
            {
                CharacterSelectStage existing = GetComponent<CharacterSelectStage>();
                if (existing != null) { _stage = existing; _ownsStage = false; existing.Ensure(transform); return _stage; }
                CharacterSelectStage added = gameObject.AddComponent<CharacterSelectStage>();
                if (added != null) { _stage = added; _ownsStage = true; added.Ensure(transform); return _stage; }
            }
            return null;
        }

        /// <summary>
        /// Shows the selected character on the hero stage. Show() is only called when the id changed
        /// (no rebuild on every Refresh). Active -> CSEL_Hero_Stage shows the stage texture (fading
        /// in over 0.22 s) and the medallion hero is hidden; no model -> the medallion + initials
        /// stay and the RawImage is hidden.
        /// </summary>
        private void UpdatePreview(string characterId)
        {
            if (!_runtimeLayout) return;
            string id = characterId == null ? "" : characterId.Trim();
            if (id.Length == 0)
            {
                HidePreview();
                return;
            }
            if (_preview != null)
            {
                // legacy externally wired CharacterPreviewStage: drive it, the full-screen layout keeps the medallion
                if (id != _previewId)
                {
                    _previewId = id;
                    bool okPreview = false;
                    try { okPreview = _preview.Show(id); }
                    catch (Exception) { okPreview = false; }
                    _previewActive = okPreview;
                }
                ApplyHeroVisual(false);
                return;
            }
            CharacterSelectStage stage = _stage != null ? _stage : EnsureStage();
            _stage = stage;
            if (stage == null)
            {
                _previewId = "";
                _previewActive = false;
                ApplyHeroVisual(false);
                return;
            }
            if (id != _previewId)
            {
                _previewId = id;
                bool ok = false;
                try { ok = stage.Show(id); }
                catch (Exception) { ok = false; }
                _previewActive = ok;
                _heroFadeT = 0f;
            }
            ApplyHeroVisual(_previewActive);
        }

        private void ApplyHeroVisual(bool active)
        {
            if (_heroRaw != null)
            {
                _heroRaw.texture = active && _stage != null ? _stage.Texture : null;
                SetActiveSafe(_heroRaw.gameObject, active);
            }
            if (heroMedallion != null) SetActiveSafe(heroMedallion.gameObject, !active);
            if (heroFallbackName != null) SetActiveSafe(heroFallbackName.gameObject, !active);
        }

        private void HidePreview()
        {
            if (_preview != null)
            {
                try { _preview.Hide(); } catch (Exception) { }
            }
            if (_stage != null)
            {
                try { _stage.Hide(); } catch (Exception) { }
            }
            _previewId = "";
            _previewActive = false;
            ApplyHeroVisual(false);
        }

        /// <summary>Selects a character by id (must be in the loaded Core roster); returns false when it is not offered.</summary>
        public bool SelectId(string characterId)
        {
            string id = characterId == null ? "" : characterId.Trim();
            if (id.Length == 0 || ColumnOf(id) < 0) return false;
            _selectedId = id;
            LastError = "";
            Refresh();
            return true;
        }

        /// <summary>Moves the selection up/down (delta -1/+1) inside its column, wrapping within the column.</summary>
        public void MoveRow(int delta)
        {
            if (_roster.Count == 0) return;
            if (ColumnOf(_selectedId) < 0) _selectedId = FirstId();
            int col = ColumnOf(_selectedId);
            int count = _columnIds[col].Count;
            if (count <= 0) return;
            int row = RowOf(_selectedId);
            int next = CharacterSelectFormat.StepIndex(row, delta, count);
            _selectedId = _columnIds[col][next];
            LastError = "";
            Refresh();
        }

        /// <summary>Switches to the next/previous family column (wraps; skips empty columns), keeping the row slot where the column is long enough.</summary>
        public void SwitchColumn(int delta)
        {
            if (_roster.Count == 0) return;
            if (ColumnOf(_selectedId) < 0) _selectedId = FirstId();
            int col = ColumnOf(_selectedId);
            int slot = RowOf(_selectedId);
            int next = col;
            for (int step = 0; step < ColumnCount; step++)
            {
                next = CharacterSelectFormat.WrapIndex(next + delta, ColumnCount);
                if (_columnIds[next].Count > 0) break;
            }
            if (_columnIds[next].Count <= 0) return;
            if (slot >= _columnIds[next].Count) slot = _columnIds[next].Count - 1;
            if (slot < 0) slot = 0;
            _selectedId = _columnIds[next][slot];
            LastError = "";
            Refresh();
        }

        /// <summary>Digits 1-3: jumps to family column 0 (O'Kane) / 1 (Beaumont) / 2 (Halloran), keeping the slot clamped to that column.</summary>
        public void SelectFamily(int familyIndex)
        {
            if (_roster.Count == 0) return;
            int col = CharacterSelectFormat.WrapIndex(familyIndex, ColumnCount);
            if (_columnIds[col].Count <= 0) return;
            int slot = ColumnOf(_selectedId) < 0 ? 0 : RowOf(_selectedId);
            if (slot >= _columnIds[col].Count) slot = _columnIds[col].Count - 1;
            if (slot < 0) slot = 0;
            _selectedId = _columnIds[col][slot];
            LastError = "";
            Refresh();
        }

        /// <summary>
        /// Starts the run as the selected character: GameManager.Instance.NewGame(characterId)
        /// (Core v4: characterId, start city pre-unlocked, rival claimants, start boons), then
        /// closes the panel and raises CharacterStarted. Refusals: No character selected /
        /// Character data not loaded (nothing is written locally). The runtime full-screen layout
        /// plays a 0.2 s letterbox close first and runs NewGame in Update (FinishConfirm, flushed
        /// immediately if the panel is disabled mid-close); the wired prefab path starts at once.
        /// </summary>
        public bool ConfirmSelected()
        {
            if (_confirming) return false;
            GameManager gm = GameManager.Instance;
            if (_roster.Count == 0 || gm == null || gm.Catalog == null)
            {
                LastError = CharacterSelectFormat.ErrorDataNotLoaded;
                Refresh();
                return false;
            }
            string id = _selectedId;
            if (string.IsNullOrEmpty(id))
            {
                LastError = CharacterSelectFormat.ErrorNoSelection;
                Refresh();
                return false;
            }
            if (gm.Catalog.FindPlayableCharacter(id) == null)
            {
                LastError = CharacterSelectFormat.ErrorDataNotLoaded;
                Refresh();
                return false;
            }
            if (_runtimeLayout && IsVisible && _barTop != null && _barBottom != null)
            {
                _confirming = true;
                _confirmT = 0f;
                _confirmId = id;
                if (confirmButton != null) confirmButton.interactable = false;
                return true;
            }
            return CompleteStart(id);
        }

        private bool CompleteStart(string id)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Catalog == null || gm.Catalog.FindPlayableCharacter(id) == null)
            {
                LastError = CharacterSelectFormat.ErrorDataNotLoaded;
                Refresh();
                return false;
            }
            try
            {
                gm.NewGame(id);
            }
            catch (Exception ex)
            {
                LastError = CharacterSelectFormat.ErrorDataNotLoaded;
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("CharacterSelectUI: NewGame('" + id + "') failed (" + ex.GetType().Name + ": " + ex.Message + ").");
                }
                Refresh();
                return false;
            }
            LastError = "";
            _errorValue = "";
            SetText(errorText, "");
            if (errorText != null) SetActiveSafe(errorText.gameObject, false);
            Close();
            Action<string> handler = CharacterStarted;
            if (handler != null) handler(id);
            return true;
        }

        /// <summary>Row text last written for column `columnIndex` (0..2), row `rowIndex` (0..6); "" when that slot is unused.</summary>
        public string RowText(int columnIndex, int rowIndex)
        {
            if (columnIndex < 0 || columnIndex >= ColumnCount) return "";
            if (rowIndex < 0 || rowIndex >= MaxRowsPerColumn) return "";
            return _rowTextsCache[columnIndex][rowIndex] ?? "";
        }

        /// <summary>Column header text last written (0..2); "" out of range.</summary>
        public string ColumnHeaderText(int columnIndex)
        {
            if (columnIndex < 0 || columnIndex >= ColumnCount) return "";
            return _columnHeadersCache[columnIndex] ?? "";
        }

        /// <summary>Id at column `columnIndex`, row `rowIndex` (0..6); "" when that slot is unused.</summary>
        public string IdAt(int columnIndex, int rowIndex)
        {
            if (columnIndex < 0 || columnIndex >= ColumnCount) return "";
            List<string> ids = _columnIds[columnIndex];
            if (rowIndex < 0 || rowIndex >= ids.Count) return "";
            return ids[rowIndex];
        }

        /// <summary>Number of characters in a family column (0..2).</summary>
        public int ColumnCountAt(int columnIndex)
        {
            if (columnIndex < 0 || columnIndex >= ColumnCount) return 0;
            return _columnIds[columnIndex].Count;
        }

        // ------------------------------------------------------------------ wiring (prefab builder / tests)

        /// <summary>Binds the frame nodes (CSEL_Panel, texts, Confirm/Back).</summary>
        public void Wire(GameObject panel, Text kicker, Text title, Text subtitle, Text detail, Text hint, Text error,
            Button confirm, Text confirmLabelText, Button back, Text backText)
        {
            panelRoot = panel;
            kickerText = kicker;
            titleText = title;
            subtitleText = subtitle;
            detailText = detail;
            hintText = hint;
            errorText = error;
            confirmButton = confirm;
            confirmLabel = confirmLabelText;
            backButton = back;
            backLabel = backText;
            BindButtons();
            if (!IsVisible) UiTransition.Deactivate(panelRoot);
        }

        /// <summary>Binds one column (0 O'Kane, 1 Beaumont, 2 Halloran): root, header and up to 7 row roots / texts / buttons.</summary>
        public void WireColumn(int columnIndex, GameObject columnRoot, Text header, GameObject[] rowRoots, Text[] rowTexts, Button[] rowButtons)
        {
            if (columnIndex < 0 || columnIndex >= ColumnCount) return;
            if (columns == null || columns.Length < ColumnCount) columns = new GameObject[ColumnCount];
            if (columnHeaders == null || columnHeaders.Length < ColumnCount) columnHeaders = new Text[ColumnCount];
            columns[columnIndex] = columnRoot;
            columnHeaders[columnIndex] = header;
            switch (columnIndex)
            {
                case 0:
                    okaneRowRoots = rowRoots ?? new GameObject[0];
                    okaneRowTexts = rowTexts ?? new Text[0];
                    okaneRowButtons = rowButtons ?? new Button[0];
                    break;
                case 1:
                    beaumontRowRoots = rowRoots ?? new GameObject[0];
                    beaumontRowTexts = rowTexts ?? new Text[0];
                    beaumontRowButtons = rowButtons ?? new Button[0];
                    break;
                default:
                    halloranRowRoots = rowRoots ?? new GameObject[0];
                    halloranRowTexts = rowTexts ?? new Text[0];
                    halloranRowButtons = rowButtons ?? new Button[0];
                    break;
            }
            BindButtons();
        }

        /// <summary>Test / builder seam: mark the panel as externally supplied (turns the runtime build off).</summary>
        public void UseWiredPanel()
        {
            _runtimeBuilt = false;
        }

        // ------------------------------------------------------------------ runtime-built full-screen panel

        /// <summary>
        /// Builds the full-screen lineup panel in code under `parent` (default this.transform), 1920 x 1080
        /// reference: CSEL_Panel (full-screen root, CanvasGroup) -> CSEL_Dim (#0F0D0C a0.80, raycast ON)
        /// + CSEL_LeftShade (x 0..640, #0F0D0C a0.55) + CSEL_Frame (transparent full-stretch anchor,
        /// RectMask2D) holding CSEL_Left (kicker/counter/title/subtitle, CSEL_FamilyTabs with the 3
        /// crest tabs, CSEL_RosterRail with CSEL_Roster_Okane|Beaumont|Halloran x 7 CSEL_Card_n),
        /// the hero stage (CSEL_Hero_Glow, CSEL_Hero_Stage RawImage, CSEL_Hero_Floor, CSEL_Hero_Medallion
        /// + CSEL_Hero_Initials, CSEL_Hero_FallbackName, CSEL_Hero_RotateHint), CSEL_Right
        /// (CSEL_FamilyCard, CSEL_StartCityCard + 3x3 CSEL_StartCity_Dot_n, CSEL_Dossier with pips,
        /// SKILL/BOON/BOND/BIO rows) and the footer (CSEL_Hint, CSEL_Back ghost pill, CSEL_Confirm_Glow
        /// + CSEL_Confirm amber pill, CSEL_Error band, CSEL_Letterbox_Top/Bottom).
        /// Fills the serialized fields so Refresh()/BindButtons work exactly as with a prefab. Idempotent.
        /// The wired-prefab path (Wire / WireColumn / UseWiredPanel) is untouched.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && panelRoot != null) return;
            Transform root = parent != null ? parent : transform;
            _runtimeLayout = true;

            GameObject panel = NewUiObject(RuntimePanelName, root);
            panelRoot = panel;
            Stretch(RectOf(panel));
            _panelGroup = panel.AddComponent<CanvasGroup>();
            _panelGroup.alpha = 1f;

            // ---- backdrop: full-screen dim + darker left shade + transparent full-stretch anchor frame
            UiKit.MakeStretchedImage(panel.transform, "CSEL_Dim", null, BackdropColor, true);
            UiKit.MakeImage(panel.transform, "CSEL_LeftShade", null, LeftShadeColor,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(LeftShadeWidth, 0f), false);
            frameImage = UiKit.MakeStretchedImage(panel.transform, "CSEL_Frame", null, ClearColor, false);
            UiKit.EnsureMask(frameImage);
            Transform ft = frameImage.transform;

            // ---- left column (x 64..520): kicker / counter chip / title / subtitle / crest tabs / roster rail
            GameObject leftGo = NewUiObject("CSEL_Left", ft);
            RectTransform leftRt = RectOf(leftGo);
            Place(leftRt, 0f, 1f, 0f, 1f, LeftColumnX, -LeftColumnTop, LeftColumnWidth, 940f);
            _leftRect = leftRt;
            _leftBase = new Vector2(LeftColumnX, -LeftColumnTop);
            Transform lt = leftGo.transform;

            kickerText = CreateText(lt, "CSEL_Kicker", CharacterSelectFormat.Kicker, 14, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 0f, 0f, 320f, 18f, false);
            Image chip = UiKit.MakeSizedImage(lt, "CSEL_Counter", UiKit.Pill(), RowColor,
                1f, 1f, 1f, 1f, 0f, 0f, 132f, 26f, false);
            counterLabel = UiKit.MakeText(chip.transform, "CSEL_Counter_Label", "", 12, Muted, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            Stretch(RectOf(counterLabel.gameObject), 8f, 2f, 8f, 2f);
            titleText = CreateText(lt, "CSEL_Title", CharacterSelectFormat.Title, 40, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 0f, -22f, LeftColumnWidth, 50f, false, true);
            subtitleText = CreateText(lt, "CSEL_Subtitle", CharacterSelectFormat.Subtitle, 16, Muted, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 0f, -78f, LeftColumnWidth, 42f, true);

            // family crest tabs: 3 x 56 px rows, 6 px gap (selected = amber left bar + cream name + brighter emblem)
            GameObject tabsGo = NewUiObject("CSEL_FamilyTabs", lt);
            Place(RectOf(tabsGo), 0f, 1f, 0f, 1f, 0f, -TabsTop, LeftColumnWidth, 3f * TabPitch - TabGap);
            columns = new GameObject[ColumnCount];
            columnHeaders = new Text[ColumnCount];
            columnSubHeaders = new Text[ColumnCount];
            columnAccents = new Image[ColumnCount];
            columnCounts = new Text[ColumnCount];
            columnEmblems = new Image[ColumnCount];
            columnEmblemDots = new Image[ColumnCount];
            columnTabImages = new Image[ColumnCount];
            rowMetaTexts = new Text[ColumnCount][];
            rowStarsTexts = new Text[ColumnCount][];
            rowMarkersTexts = new Text[ColumnCount][];
            rowStripsImages = new Image[ColumnCount][];
            rowDotsImages = new Image[ColumnCount][];
            rowOutlineImages = new Image[ColumnCount][];
            rowHovers = new CharacterSelectCardHover[ColumnCount][];
            okaneRowRoots = new GameObject[MaxRowsPerColumn];
            okaneRowTexts = new Text[MaxRowsPerColumn];
            okaneRowButtons = new Button[MaxRowsPerColumn];
            beaumontRowRoots = new GameObject[MaxRowsPerColumn];
            beaumontRowTexts = new Text[MaxRowsPerColumn];
            beaumontRowButtons = new Button[MaxRowsPerColumn];
            halloranRowRoots = new GameObject[MaxRowsPerColumn];
            halloranRowTexts = new Text[MaxRowsPerColumn];
            halloranRowButtons = new Button[MaxRowsPerColumn];

            string[] nodeNames = { "Okane", "Beaumont", "Halloran" };
            for (int c = 0; c < ColumnCount; c++)
            {
                string familyId = CharacterSelectFormat.FamilyIds[c];
                GameObject col = NewUiObject("CSEL_FamilyTab_" + nodeNames[c], tabsGo.transform);
                Place(RectOf(col), 0f, 1f, 0f, 1f, 0f, -(c * TabPitch), LeftColumnWidth, TabHeight);
                Image tabImg = col.AddComponent<Image>();
                UiKit.Style(tabImg, UiKit.Round8(), TabIdleColor, true);
                Button tabBtn = col.AddComponent<Button>();
                tabBtn.targetGraphic = tabImg;
                columnTabImages[c] = tabImg;
                columnAccents[c] = UiKit.MakeImage(col.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Bar", null, Amber,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 8f), new Vector2(4f, -8f), false);
                Image emblem = UiKit.MakeSizedImage(col.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Emblem", UiKit.Disc(), Amber,
                    0f, 0.5f, 0f, 0.5f, 16f, 0f, 22f, 22f, false);
                columnEmblems[c] = emblem;
                columnEmblemDots[c] = UiKit.MakeSizedImage(emblem.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Dot", UiKit.Disc(), Ink,
                    0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 8f, 8f, false);
                columnHeaders[c] = CreateText(col.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Name", CharacterSelectFormat.FamilyUpper(familyId),
                    22, Cream, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 50f, -6f, 320f, 28f, false);
                columnSubHeaders[c] = CreateText(col.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Sub",
                    CharacterSelectFormat.FamilyTabLine(familyId, CharacterSelectFormat.FamilyCount(familyId)),
                    13, Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 50f, -32f, 340f, 18f, false);
                columnCounts[c] = CreateText(col.transform, "CSEL_FamilyTab_" + nodeNames[c] + "_Count", "",
                    13, Muted, true, TextAnchor.MiddleRight, 1f, 0.5f, 1f, 0.5f, -14f, 0f, 60f, 20f, false);
                columns[c] = col;
                UiKit.EnsureMask(col);
            }

            // roster rail: the selected family's characters as vertical cards (72 px pitch, 60 high / 68 selected)
            Image rail = UiKit.MakeSizedImage(lt, "CSEL_RosterRail", null, ClearColor,
                0f, 1f, 0f, 1f, 0f, -RosterTop, LeftColumnWidth, RosterHeight, false);
            UiKit.EnsureMask(rail);
            _rosterRects = new RectTransform[ColumnCount];
            _rosterGroups = new CanvasGroup[ColumnCount];
            for (int c = 0; c < ColumnCount; c++)
            {
                GameObject famGo = NewUiObject("CSEL_Roster_" + nodeNames[c], rail.transform);
                RectTransform famRt = RectOf(famGo);
                Place(famRt, 0f, 1f, 0f, 1f, 0f, 0f, LeftColumnWidth, RosterHeight);
                CanvasGroup famGroup = famGo.AddComponent<CanvasGroup>();
                famGroup.alpha = 1f;
                _rosterRects[c] = famRt;
                _rosterGroups[c] = famGroup;
                rowMetaTexts[c] = new Text[MaxRowsPerColumn];
                rowStarsTexts[c] = new Text[MaxRowsPerColumn];
                rowMarkersTexts[c] = new Text[MaxRowsPerColumn];
                rowStripsImages[c] = new Image[MaxRowsPerColumn];
                rowDotsImages[c] = new Image[MaxRowsPerColumn];
                rowOutlineImages[c] = new Image[MaxRowsPerColumn];
                rowHovers[c] = new CharacterSelectCardHover[MaxRowsPerColumn];
                for (int r = 0; r < MaxRowsPerColumn; r++)
                {
                    GameObject row = NewUiObject("CSEL_Card_" + (r + 1), famGo.transform);
                    Place(RectOf(row), 0f, 1f, 0f, 1f, 0f, -(r * RosterPitch), RosterCardWidth, RosterCardHeight);
                    Image rimg = row.AddComponent<Image>();
                    UiKit.Style(rimg, UiKit.Round8(), CardIdleColor, true);
                    Button rbtn = row.AddComponent<Button>();
                    rbtn.targetGraphic = rimg;
                    Image outline = UiKit.MakeStretchedImage(row.transform, "CSEL_Card_" + (r + 1) + "_Outline", UiKit.Outline16(), CharacterSelectCardHover.OutlineIdle, false);
                    Image strip = UiKit.MakeImage(row.transform, "CSEL_Card_" + (r + 1) + "_Strip", null, Amber,
                        new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 7f), new Vector2(4f, -7f), false);
                    Text marker = CreateText(row.transform, "CSEL_Card_" + (r + 1) + "_Marker", CharacterSelectFormat.SelectedMarker,
                        13, Amber, true, TextAnchor.MiddleCenter, 0f, 0.5f, 0f, 0.5f, 12f, 0f, 18f, 22f, false);
                    Text rtext = CreateText(row.transform, "CSEL_Card_" + (r + 1) + "_Name", "", 21, Cream, true, TextAnchor.MiddleLeft,
                        0f, 1f, 0f, 1f, 34f, -6f, 372f, 28f, false);
                    Text rmeta = CreateText(row.transform, "CSEL_Card_" + (r + 1) + "_Role", "", 13, Muted, false, TextAnchor.MiddleLeft,
                        0f, 1f, 0f, 1f, 34f, -33f, 280f, 18f, false);
                    Text rstars = CreateText(row.transform, "CSEL_Card_" + (r + 1) + "_Stars", "", 13, Amber, true, TextAnchor.MiddleRight,
                        1f, 0f, 1f, 0f, -12f, 9f, 120f, 18f, false);
                    Image rdot = UiKit.MakeSizedImage(row.transform, "CSEL_Card_" + (r + 1) + "_CityDot", UiKit.Disc(), Amber,
                        1f, 1f, 1f, 1f, -14f, -12f, 8f, 8f, false);
                    CharacterSelectCardHover hover = row.AddComponent<CharacterSelectCardHover>();
                    hover.outline = outline;
                    rowMetaTexts[c][r] = rmeta;
                    rowStarsTexts[c][r] = rstars;
                    rowMarkersTexts[c][r] = marker;
                    rowStripsImages[c][r] = strip;
                    rowDotsImages[c][r] = rdot;
                    rowOutlineImages[c][r] = outline;
                    rowHovers[c][r] = hover;
                    SetActiveSafe(marker.gameObject, false);
                    SetActiveSafe(strip.gameObject, false);
                    SetRowSlot(c, r, row, rtext, rbtn);
                }
            }

            // ---- hero 3D stage (centre, x 560..1240, y 80..1000): glow, RawImage, floor ring, medallion fallback, hint
            UiKit.MakeSizedImage(ft, "CSEL_Hero_Glow", UiKit.Disc(), HeroGlowColor,
                0f, 1f, 0f, 1f, 590f, -110f, 620f, 620f, false);
            GameObject heroGo = NewUiObject("CSEL_Hero_Stage", ft);
            Place(RectOf(heroGo), 0f, 1f, 0f, 1f, HeroLeftX, -HeroTop, HeroWidth, HeroHeight);
            RawImage heroRaw = heroGo.AddComponent<RawImage>();
            heroRaw.texture = null;
            heroRaw.uvRect = new Rect(0f, 0f, 1f, 1f);
            heroRaw.color = Color.white;
            heroRaw.raycastTarget = true;
            _heroRaw = heroRaw;
            Image floor = UiKit.MakeSizedImage(ft, "CSEL_Hero_Floor", UiKit.Disc(), FloorRingColor,
                0f, 1f, 0f, 1f, 670f, -884f, 460f, 56f, false);
            _floorImage = floor;
            _floorRect = RectOf(floor.gameObject);
            heroMedallion = UiKit.MakeSizedImage(ft, "CSEL_Hero_Medallion", UiKit.Disc(), UiKit.Panel,
                0.5f, 0.5f, 0.5f, 0.5f, -60f, 10f, HeroMedallionSize, HeroMedallionSize, false);
            heroInitials = CreateText(heroMedallion.transform, "CSEL_Hero_Initials", "", 84, Amber, true, TextAnchor.MiddleCenter,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, HeroMedallionSize - 4f, 124f, false, true);
            heroFallbackName = CreateText(ft, "CSEL_Hero_FallbackName", "", 22, Cream, true, TextAnchor.MiddleCenter,
                0.5f, 0.5f, 0.5f, 0.5f, -60f, -140f, 440f, 32f, false);
            CreateText(ft, "CSEL_Hero_RotateHint", CharacterSelectFormat.RotateHint, 14, Muted, false, TextAnchor.MiddleCenter,
                0.5f, 0f, 0.5f, 0f, -60f, 84f, 320f, 20f, false);

            // ---- right column (x 1280..1856): family card / start city card / dossier
            GameObject rightGo = NewUiObject("CSEL_Right", ft);
            RectTransform rightRt = RectOf(rightGo);
            Place(rightRt, 1f, 1f, 1f, 1f, -RightInset, -RightTop, RightWidth, 800f);
            _rightRect = rightRt;
            _rightBase = new Vector2(-RightInset, -RightTop);
            Transform rt = rightGo.transform;

            Image famCard = UiKit.MakeSizedImage(rt, "CSEL_FamilyCard", UiKit.Round16(), CardIdleColor,
                0f, 1f, 0f, 1f, 0f, 0f, RightWidth, 132f, false);
            UiKit.MakeStretchedImage(famCard.transform, "CSEL_FamilyCard_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            familyCardName = CreateText(famCard.transform, "CSEL_FamilyCard_Name", "", 28, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -14f, 520f, 36f, false);
            familyCardScheme = CreateText(famCard.transform, "CSEL_FamilyCard_Scheme", "", 14, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -52f, 520f, 20f, false);
            familyCardMotto = CreateText(famCard.transform, "CSEL_FamilyCard_Motto", "", 14, Muted, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 24f, -78f, 528f, 40f, true);

            Image cityCard = UiKit.MakeSizedImage(rt, "CSEL_StartCityCard", UiKit.Round16(), CardIdleColor,
                0f, 1f, 0f, 1f, 0f, -148f, RightWidth, 112f, false);
            UiKit.MakeStretchedImage(cityCard.transform, "CSEL_StartCityCard_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            startCityKicker = CreateText(cityCard.transform, "CSEL_StartCity_Kicker", CharacterSelectFormat.StartCityKicker, 12, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -14f, 300f, 16f, false);
            startCityLine = CreateText(cityCard.transform, "CSEL_StartCity_Line", "", 22, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -36f, 440f, 30f, false, true);
            startCityTier = CreateText(cityCard.transform, "CSEL_StartCity_Sub", "", 13, Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -72f, 420f, 18f, false);
            startCityDots = new Image[StartCityDotCount];
            for (int i = 0; i < StartCityDotCount; i++)
            {
                int dotRow = i / 3;
                int dotCol = i % 3;
                startCityDots[i] = UiKit.MakeSizedImage(cityCard.transform, "CSEL_StartCity_Dot_" + (i + 1), UiKit.Disc(), PipOffColor,
                    1f, 1f, 0.5f, 0.5f, -70f - (2 - dotCol) * 24f, -24f - dotRow * 24f, 12f, 12f, false);
            }

            Image dossier = UiKit.MakeSizedImage(rt, "CSEL_Dossier", UiKit.Round16(), UiKit.PanelOpaque,
                0f, 1f, 0f, 1f, 0f, -276f, RightWidth, 512f, false);
            UiKit.MakeStretchedImage(dossier.transform, "CSEL_Dossier_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            UiKit.EnsureMask(dossier);
            Transform dt = dossier.transform;
            dossierName = CreateText(dt, "CSEL_Dossier_Name", "", 32, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -16f, 528f, 40f, false, true);
            dossierRole = CreateText(dt, "CSEL_Dossier_Role", "", 15, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -58f, 528f, 20f, false);
            dossierMeta = CreateText(dt, "CSEL_Dossier_Meta", "", 14, Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -82f, 528f, 18f, false);
            dossierStandingKicker = CreateText(dt, "CSEL_Dossier_StandingKicker", CharacterSelectFormat.DossierLabels.Standing, 11, Muted, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 24f, -112f, 110f, 16f, false);
            dossierStandingText = CreateText(dt, "CSEL_Dossier_StandingText", "", 13, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 136f, -111f, 300f, 18f, false);
            dossierPips = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                dossierPips[i] = UiKit.MakeSizedImage(dt, "CSEL_Dossier_Pip_" + (i + 1), UiKit.Round8(), PipOffColor,
                    0f, 1f, 0f, 1f, 24f + i * 30f, -134f, 24f, 8f, false);
            }
            UiKit.MakeSizedImage(dt, "CSEL_Dossier_Rule", null, RuleColor, 0f, 1f, 0f, 1f, 24f, -154f, 528f, 1f, false);
            dossierSkillLabel = CreateText(dt, "CSEL_Dossier_SkillLabel", CharacterSelectFormat.DossierLabels.Skill, 11, Muted, true, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 24f, -166f, 88f, 16f, false);
            dossierSkill = CreateText(dt, "CSEL_Dossier_Skill", "", 15, Cream, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 120f, -162f, 432f, 40f, true);
            dossierBoonLabel = CreateText(dt, "CSEL_Dossier_BoonLabel", CharacterSelectFormat.DossierLabels.Boon, 11, Muted, true, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 24f, -212f, 88f, 16f, false);
            dossierBoon = CreateText(dt, "CSEL_Dossier_Boon", "", 15, Cream, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 120f, -208f, 432f, 54f, true);
            dossierBondLabel = CreateText(dt, "CSEL_Dossier_BondLabel", CharacterSelectFormat.DossierLabels.Bond, 11, Muted, true, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 24f, -272f, 88f, 16f, false);
            dossierBond = CreateText(dt, "CSEL_Dossier_Bond", "", 15, Cream, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 120f, -268f, 432f, 40f, true);
            dossierBioLabel = CreateText(dt, "CSEL_Dossier_BioLabel", CharacterSelectFormat.DossierLabels.Bio, 11, Muted, true, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 24f, -318f, 88f, 16f, false);
            dossierBio = CreateText(dt, "CSEL_Dossier_Bio", "", 14, Muted, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 120f, -314f, 432f, 70f, true);

            // ---- footer: hint legend, ghost Back, amber CTA with glow strip
            hintText = CreateText(ft, "CSEL_Hint", CharacterSelectFormat.NavHint, 14, Muted, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 64f, 16f, 920f, 22f, false);
            GameObject backGo = NewUiObject("CSEL_Back", ft);
            Place(RectOf(backGo), 0f, 0f, 0f, 0f, 64f, 46f, BackWidth, BackHeight);
            Image backImg = backGo.AddComponent<Image>();
            UiKit.Style(backImg, UiKit.Pill(), GhostButtonColor, true);
            backButton = backGo.AddComponent<Button>();
            backButton.targetGraphic = backImg;
            UiKit.MakeStretchedImage(backGo.transform, "CSEL_Back_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            backLabel = CreateText(backGo.transform, "CSEL_Back_Label", CharacterSelectFormat.BackButtonLabel, 16, Cream, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
            Stretch(RectOf(backLabel.gameObject), 10f, 4f, 10f, 4f);

            _confirmGlow = UiKit.MakeSizedImage(ft, "CSEL_Confirm_Glow", UiKit.Pill(), ConfirmGlowColor,
                1f, 0f, 1f, 0f, -58f, 34f, CtaWidth + 12f, CtaHeight + 12f, false);
            GameObject confGo = NewUiObject("CSEL_Confirm", ft);
            Place(RectOf(confGo), 1f, 0f, 1f, 0f, -64f, 40f, CtaWidth, CtaHeight);
            Image confImg = confGo.AddComponent<Image>();
            UiKit.Style(confImg, UiKit.Pill(), Amber, true);
            confirmButton = confGo.AddComponent<Button>();
            confirmButton.targetGraphic = confImg;
            confirmLabel = CreateText(confGo.transform, "CSEL_Confirm_Label", "", 24, Ink, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false, true);
            Stretch(RectOf(confirmLabel.gameObject), 16f, 4f, 16f, 4f);

            // ---- error band (top centre) + confirm letterbox bars (created last so they cover the stage)
            errorText = CreateText(ft, "CSEL_Error", "", 18, Red, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -26f, 760f, 28f, false);
            SetActiveSafe(errorText.gameObject, false);
            _barTop = UiKit.MakeImage(ft, "CSEL_Letterbox_Top", null, LetterboxColor,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f), false).rectTransform;
            _barBottom = UiKit.MakeImage(ft, "CSEL_Letterbox_Bottom", null, LetterboxColor,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), false).rectTransform;

            _runtimeBuilt = true;
            BindButtons();
            ResetOpenVisuals();
            UiTransition.Deactivate(panelRoot);
        }

        private void SetRowSlot(int column, int row, GameObject root, Text text, Button button)
        {
            switch (column)
            {
                case 0:
                    okaneRowRoots[row] = root;
                    okaneRowTexts[row] = text;
                    okaneRowButtons[row] = button;
                    break;
                case 1:
                    beaumontRowRoots[row] = root;
                    beaumontRowTexts[row] = text;
                    beaumontRowButtons[row] = button;
                    break;
                default:
                    halloranRowRoots[row] = root;
                    halloranRowTexts[row] = text;
                    halloranRowButtons[row] = button;
                    break;
            }
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color, bool bold, TextAnchor alignment,
            float ax, float ay, float px, float py, float x, float y, float w, float h, bool wrap, bool bestFit = false)
        {
            Text text = UiKit.MakeText(parent, name, content, fontSize, color, bold, alignment, ax, ay, px, py, x, y, w, h, wrap, bestFit);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static GameObject NewUiObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            Transform t = go.transform;
            if (t != null && parent != null) t.SetParent(parent, false);
            return go;
        }

        private static RectTransform RectOf(GameObject go)
        {
            if (go == null) return null;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null) return rt;
            Transform t = go.transform;
            return t as RectTransform;
        }

        private static void Stretch(RectTransform rt, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            if (rt == null) return;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void Place(RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ motion (unscaled, allocation-free)

        private void TickMotion(float dt)
        {
            if (dt <= 0f || float.IsNaN(dt)) return;
            if (_runtimeLayout && _openT < OpenSeconds)
            {
                _openT += dt;
                float t = _openT >= OpenSeconds ? 1f : _openT / OpenSeconds;
                float inv = 1f - t;
                float e = 1f - inv * inv * inv;
                if (_panelGroup != null) _panelGroup.alpha = e;
                if (_leftRect != null) _leftRect.anchoredPosition = new Vector2(_leftBase.x - LeftSlidePx * (1f - e), _leftBase.y);
                if (_rightRect != null) _rightRect.anchoredPosition = new Vector2(_rightBase.x + RightSlidePx * (1f - e), _rightBase.y);
                if (t >= 1f) ResetOpenVisuals();
            }
            if (_rosterT < RosterSlideSeconds && _shownFamily >= 0 && _rosterRects != null && _shownFamily < _rosterRects.Length)
            {
                _rosterT += dt;
                float t = _rosterT >= RosterSlideSeconds ? 1f : _rosterT / RosterSlideSeconds;
                RectTransform famRect = _rosterRects[_shownFamily];
                CanvasGroup famGroup = _rosterGroups != null && _shownFamily < _rosterGroups.Length ? _rosterGroups[_shownFamily] : null;
                if (famRect != null) famRect.anchoredPosition = new Vector2(_rosterDir * RosterSlidePx * (1f - t), 0f);
                if (famGroup != null) famGroup.alpha = 0.2f + 0.8f * t;
                if (t >= 1f)
                {
                    if (famRect != null) famRect.anchoredPosition = Vector2.zero;
                    if (famGroup != null) famGroup.alpha = 1f;
                }
            }
            if (_pulseT < PulseSeconds && _floorRect != null && _floorImage != null)
            {
                _pulseT += dt;
                float t = _pulseT >= PulseSeconds ? 1f : _pulseT / PulseSeconds;
                float pulse = Mathf.Sin(Mathf.PI * t);
                float s = 1f + 0.10f * pulse;
                _floorRect.localScale = new Vector3(s, 1f, 1f);
                _floorImage.color = new Color(Amber.r, Amber.g, Amber.b, FloorRingAlpha + 0.35f * pulse);
                if (t >= 1f)
                {
                    _floorRect.localScale = Vector3.one;
                    _floorImage.color = FloorRingColor;
                }
            }
            if (_heroFadeT < HeroFadeSeconds && _heroRaw != null)
            {
                _heroFadeT += dt;
                float t = _heroFadeT >= HeroFadeSeconds ? 1f : _heroFadeT / HeroFadeSeconds;
                _heroRaw.color = new Color(1f, 1f, 1f, 0.3f + 0.7f * t);
                if (t >= 1f) _heroRaw.color = Color.white;
            }
        }

        private void ResetOpenVisuals()
        {
            _openT = OpenSeconds;
            if (_panelGroup != null) _panelGroup.alpha = 1f;
            if (_leftRect != null) _leftRect.anchoredPosition = _leftBase;
            if (_rightRect != null) _rightRect.anchoredPosition = _rightBase;
            ApplyLetterbox(0f);
        }

        private void TrackFamily(int selectedColumn)
        {
            if (!_runtimeLayout || _rosterRects == null) return;
            if (selectedColumn < 0) selectedColumn = 0;
            if (_shownFamily == selectedColumn) return;
            int previous = _shownFamily;
            _shownFamily = selectedColumn;
            for (int c = 0; c < ColumnCount; c++)
            {
                bool on = c == selectedColumn;
                RectTransform famRect = _rosterRects[c];
                CanvasGroup famGroup = _rosterGroups != null ? _rosterGroups[c] : null;
                if (famRect != null)
                {
                    SetActiveSafe(famRect.gameObject, on);
                    famRect.anchoredPosition = Vector2.zero;
                }
                if (famGroup != null) famGroup.alpha = 1f;
            }
            if (previous >= 0)
            {
                _rosterDir = selectedColumn > previous ? 1 : -1;
                _rosterT = 0f;
                RectTransform famRect = _rosterRects[selectedColumn];
                CanvasGroup famGroup = _rosterGroups != null ? _rosterGroups[selectedColumn] : null;
                if (famRect != null) famRect.anchoredPosition = new Vector2(_rosterDir * RosterSlidePx, 0f);
                if (famGroup != null) famGroup.alpha = 0.2f;
            }
        }

        private void TrackPulse(string id)
        {
            string next = id ?? "";
            if (next == _pulseId) return;
            _pulseId = next;
            if (next.Length > 0) _pulseT = 0f;
        }

        private void ApplyLetterbox(float t)
        {
            if (_barTop == null || _barBottom == null) return;
            float tt = t <= 0f ? 0f : (t >= 1f ? 1f : t);
            float h = LetterboxMax * tt;
            _barTop.offsetMin = new Vector2(0f, -h);
            _barTop.offsetMax = new Vector2(0f, 0f);
            _barBottom.offsetMin = new Vector2(0f, 0f);
            _barBottom.offsetMax = new Vector2(0f, h);
        }

        private void TickConfirm()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt < 0f || float.IsNaN(dt)) dt = 0f;
            _confirmT += dt;
            float t = CloseSeconds <= 0f ? 1f : _confirmT / CloseSeconds;
            if (t > 1f) t = 1f;
            ApplyLetterbox(t);
            if (t >= 1f) FinishConfirm();
        }

        private void FlushConfirm()
        {
            if (!_confirming) return;
            _confirmT = CloseSeconds;
            ApplyLetterbox(1f);
            FinishConfirm();
        }

        private void FinishConfirm()
        {
            _confirming = false;
            string id = _confirmId;
            _confirmId = "";
            ApplyLetterbox(0f);
            CompleteStart(id);
        }

        // ------------------------------------------------------------------ roster / cards

        private bool LoadRoster(WorldCatalog catalog)
        {
            _roster.Clear();
            _cards.Clear();
            for (int c = 0; c < ColumnCount; c++) _columnIds[c].Clear();
            List<PlayableCharacterData> list = catalog != null ? catalog.playableCharacters : null;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    PlayableCharacterData def = list[i];
                    if (def == null || string.IsNullOrEmpty(def.id)) continue;
                    _roster.Add(def);
                    _cards[def.id] = BuildCard(def, catalog);
                    string familyId = !string.IsNullOrEmpty(def.familyId) ? def.familyId : CharacterSelectFormat.FamilyOf(def.id);
                    int col = CharacterSelectFormat.FamilyIndex(familyId);
                    if (col < 0) col = 0;
                    if (_columnIds[col].Count >= MaxRowsPerColumn) continue;
                    _columnIds[col].Add(def.id);
                }
            }
            return _roster.Count > 0;
        }

        private static CharacterSelectFormat.CharacterCard BuildCard(PlayableCharacterData def, WorldCatalog catalog)
        {
            CityData city = catalog != null ? catalog.FindCity(def.startCityId) : null;
            string cityName = city != null && !string.IsNullOrEmpty(city.displayName) ? city.displayName : (def.startCityId ?? "");
            CityData bondCity = catalog != null ? catalog.FindCity(def.bondCityId) : null;
            string bondCityName = bondCity != null && !string.IsNullOrEmpty(bondCity.displayName) ? bondCity.displayName : (def.bondCityId ?? "");
            bool bondPlayable = false;
            if (catalog != null && catalog.playableCharacters != null && !string.IsNullOrEmpty(def.bondName))
            {
                for (int i = 0; i < catalog.playableCharacters.Count; i++)
                {
                    PlayableCharacterData other = catalog.playableCharacters[i];
                    if (other != null && other.displayName == def.bondName) { bondPlayable = true; break; }
                }
            }
            string scheme = SchemeText(def);
            return CharacterSelectFormat.Resolve(def.id, def.displayName, def.roleTag, def.age, def.familyDisplay, scheme, cityName, def.tier,
                def.standingBand, def.standingLine, def.skill, def.boonName, def.boonText, def.bondName, bondCityName, bondPlayable, "", def.bio);
        }

        private static string SchemeText(PlayableCharacterData def)
        {
            if (def == null) return "";
            switch (def.mainScheme)
            {
                case MoneyScheme.Alcohol: return "Spirits (Alcohol)";
                case MoneyScheme.Gambling: return "Gambling";
                case MoneyScheme.Bud: return "Botanicals (Bud)";
                default: return CharacterSelectFormat.FamilyScheme(def.familyId);
            }
        }

        private string EnsureSelection()
        {
            if (ColumnOf(_selectedId) >= 0) return _selectedId;
            return FirstId();
        }

        private string FirstId()
        {
            for (int c = 0; c < ColumnCount; c++) if (_columnIds[c].Count > 0) return _columnIds[c][0];
            return "";
        }

        private int ColumnOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int c = 0; c < ColumnCount; c++)
            {
                List<string> ids = _columnIds[c];
                for (int r = 0; r < ids.Count; r++) if (ids[r] == id) return c;
            }
            return -1;
        }

        private int RowOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int c = 0; c < ColumnCount; c++)
            {
                List<string> ids = _columnIds[c];
                for (int r = 0; r < ids.Count; r++) if (ids[r] == id) return r;
            }
            return -1;
        }

        private CharacterSelectFormat.CharacterCard SelectedCard()
        {
            CharacterSelectFormat.CharacterCard card;
            if (!string.IsNullOrEmpty(_selectedId) && _cards.TryGetValue(_selectedId, out card)) return card;
            return null;
        }

        private void writeRows(int column, int count)
        {
            GameObject[] roots = RowRoots(column);
            Text[] texts = RowTexts(column);
            Text[] metas = rowMetaTexts != null && column >= 0 && column < rowMetaTexts.Length ? rowMetaTexts[column] : null;
            for (int r = 0; r < MaxRowsPerColumn; r++)
            {
                string value = "";
                bool rowSelected = false;
                bool filled = false;
                if (r < count)
                {
                    string id = _columnIds[column][r];
                    CharacterSelectFormat.CharacterCard card;
                    if (_cards.TryGetValue(id, out card))
                    {
                        filled = true;
                        rowSelected = id == _selectedId;
                        Text text = Get(texts, r);
                        if (_runtimeLayout)
                        {
                            // Rail card: name (21 Bold cream) / role (13 muted) / tier ★ / start-city dot / "▶" + amber strip when selected.
                            value = CharacterSelectFormat.CardCompactText(card);
                            SetText(text, card.name);
                            if (text != null) text.color = Cream;
                            Text meta = Get(metas, r);
                            if (meta != null)
                            {
                                SetText(meta, card.roleTag ?? "");
                                meta.color = Muted;
                            }
                            Text stars = GetAt(rowStarsTexts, column, r);
                            if (stars != null)
                            {
                                SetText(stars, CharacterSelectFormat.Stars(card.tier));
                                stars.color = rowSelected ? Amber : new Color(Amber.r, Amber.g, Amber.b, 0.72f);
                            }
                            Text marker = GetAt(rowMarkersTexts, column, r);
                            if (marker != null)
                            {
                                SetText(marker, CharacterSelectFormat.SelectedMarker);
                                marker.color = Amber;
                                SetActiveSafe(marker.gameObject, rowSelected);
                            }
                            Image strip = GetAt(rowStripsImages, column, r);
                            if (strip != null)
                            {
                                strip.color = Amber;
                                SetActiveSafe(strip.gameObject, rowSelected);
                            }
                            Image dotDot = GetAt(rowDotsImages, column, r);
                            if (dotDot != null) dotDot.color = new Color(Amber.r, Amber.g, Amber.b, rowSelected ? 1f : 0.7f);
                            Image outline = GetAt(rowOutlineImages, column, r);
                            if (outline != null) outline.color = rowSelected ? CharacterSelectCardHover.OutlineSelected : CharacterSelectCardHover.OutlineIdle;
                            CharacterSelectCardHover hover = GetAt(rowHovers, column, r);
                            if (hover != null) hover.SetSelected(rowSelected);
                            RectTransform cardRt = rootOrNull(roots, r) != null ? RectOf(roots[r]) : null;
                            if (cardRt != null)
                                Place(cardRt, 0f, 1f, 0f, 1f, 0f, -(r * RosterPitch) + (rowSelected ? RosterCardGrowOffset : 0f),
                                    RosterCardWidth, rowSelected ? RosterCardSelectedHeight : RosterCardHeight);
                        }
                        else
                        {
                            // Wired prefab path unchanged: the full multi-line CardRowText + tone colour + "> " marker.
                            value = CharacterSelectFormat.CardRowText(card, rowSelected);
                            if (text != null) text.color = rowSelected ? Ink : ColourOf(CharacterSelectFormat.StandingToneOf(card));
                        }
                    }
                }
                if (_runtimeLayout && !filled)
                {
                    SetText(Get(texts, r), "");
                    SetText(Get(metas, r), "");
                    SetText(GetAt(rowStarsTexts, column, r), "");
                    SetText(GetAt(rowMarkersTexts, column, r), "");
                    SetActiveSafe(GetAt(rowMarkersTexts, column, r) != null ? rowMarkersTexts[column][r].gameObject : null, false);
                    SetActiveSafe(GetAt(rowStripsImages, column, r) != null ? rowStripsImages[column][r].gameObject : null, false);
                }
                _rowTextsCache[column][r] = value;
                if (!_runtimeLayout) SetText(Get(texts, r), value);
                GameObject root = Get(roots, r);
                if (root != null)
                {
                    SetActiveSafe(root, r < count);
                    // ui_kit: runtime rail card = dark card + amber outline when selected; wired prefab = amber fill + ink text.
                    Image rowImg = root.GetComponent<Image>();
                    if (rowImg != null)
                    {
                        if (_runtimeLayout) UiKit.Style(rowImg, UiKit.Round8(), rowSelected ? CardSelectedColor : CardIdleColor, true);
                        else UiKit.Style(rowImg, UiKit.Round8(), rowSelected ? Amber : RowColor, true);
                    }
                }
            }
        }

        private static GameObject rootOrNull(GameObject[] roots, int index)
        {
            return roots != null && index >= 0 && index < roots.Length ? roots[index] : null;
        }

        private void clearRows(int column)
        {
            GameObject[] roots = RowRoots(column);
            Text[] texts = RowTexts(column);
            Text[] metas = rowMetaTexts != null && column >= 0 && column < rowMetaTexts.Length ? rowMetaTexts[column] : null;
            for (int r = 0; r < MaxRowsPerColumn; r++)
            {
                _rowTextsCache[column][r] = "";
                SetText(Get(texts, r), "");
                SetText(Get(metas, r), "");
                SetText(GetAt(rowStarsTexts, column, r), "");
                SetText(GetAt(rowMarkersTexts, column, r), "");
                GameObject root = Get(roots, r);
                if (root != null) SetActiveSafe(root, false);
            }
        }

        private GameObject[] RowRoots(int column)
        {
            switch (column)
            {
                case 0: return okaneRowRoots;
                case 1: return beaumontRowRoots;
                default: return halloranRowRoots;
            }
        }

        private Text[] RowTexts(int column)
        {
            switch (column)
            {
                case 0: return okaneRowTexts;
                case 1: return beaumontRowTexts;
                default: return halloranRowTexts;
            }
        }

        private Button[] RowButtons(int column)
        {
            switch (column)
            {
                case 0: return okaneRowButtons;
                case 1: return beaumontRowButtons;
                default: return halloranRowButtons;
            }
        }

        // ------------------------------------------------------------------ wiring / buttons

        private void EnsureUi()
        {
            if (panelRoot == null || !HasWiredRows())
            {
                if (!buildRuntimePanelWhenMissing) return;
                if (!_runtimeBuilt || panelRoot == null) BuildRuntimePanel(transform);
            }
            BindButtons();
        }

        private bool HasWiredRows()
        {
            return (okaneRowButtons != null && okaneRowButtons.Length > 0)
                || (beaumontRowButtons != null && beaumontRowButtons.Length > 0)
                || (halloranRowButtons != null && halloranRowButtons.Length > 0);
        }

        private void BindButtons()
        {
            // Idempotent (RemoveListener before AddListener): OnEnable, Wire*, WireColumn and BuildRuntimePanel all call it.
            _buttonsBound = true;
            if (confirmButton != null)
            {
                if (_confirmAction == null) _confirmAction = OnConfirmClicked;
                confirmButton.onClick.RemoveListener(_confirmAction);
                confirmButton.onClick.AddListener(_confirmAction);
            }
            if (backButton != null)
            {
                if (_backAction == null) _backAction = OnBackClicked;
                backButton.onClick.RemoveListener(_backAction);
                backButton.onClick.AddListener(_backAction);
            }
            if (_tabActions == null || _tabActions.Length != ColumnCount) _tabActions = new UnityAction[ColumnCount];
            for (int c = 0; c < ColumnCount; c++)
            {
                Image tabImg = Get(columnTabImages, c);
                Button tabBtn = tabImg != null ? tabImg.GetComponent<Button>() : null;
                if (tabBtn == null) continue;
                if (_tabActions[c] == null) { int idx = c; _tabActions[c] = () => SelectFamily(idx); }
                tabBtn.onClick.RemoveListener(_tabActions[c]);
                tabBtn.onClick.AddListener(_tabActions[c]);
            }
            if (_rowActions == null || _rowActions.Length != ColumnCount) _rowActions = new UnityAction[ColumnCount][];
            for (int c = 0; c < ColumnCount; c++)
            {
                Button[] buttons = RowButtons(c);
                if (buttons == null || buttons.Length == 0) continue;
                if (_rowActions[c] == null || _rowActions[c].Length < buttons.Length) _rowActions[c] = new UnityAction[buttons.Length];
                for (int r = 0; r < buttons.Length; r++)
                {
                    Button b = buttons[r];
                    if (b == null) continue;
                    if (_rowActions[c][r] == null) { int col = c; int row = r; _rowActions[c][r] = () => OnRowClicked(col, row); }
                    b.onClick.RemoveListener(_rowActions[c][r]);
                    b.onClick.AddListener(_rowActions[c][r]);
                }
            }
        }

        private void UnbindButtons()
        {
            if (!_buttonsBound) return;
            _buttonsBound = false;
            if (confirmButton != null && _confirmAction != null) confirmButton.onClick.RemoveListener(_confirmAction);
            if (backButton != null && _backAction != null) backButton.onClick.RemoveListener(_backAction);
            if (_tabActions != null)
            {
                for (int c = 0; c < ColumnCount && c < _tabActions.Length; c++)
                {
                    Image tabImg = Get(columnTabImages, c);
                    Button tabBtn = tabImg != null ? tabImg.GetComponent<Button>() : null;
                    if (tabBtn != null && _tabActions[c] != null) tabBtn.onClick.RemoveListener(_tabActions[c]);
                }
            }
            if (_rowActions != null)
            {
                for (int c = 0; c < ColumnCount && c < _rowActions.Length; c++)
                {
                    Button[] buttons = RowButtons(c);
                    UnityAction[] actions = _rowActions[c];
                    if (buttons == null || actions == null) continue;
                    for (int r = 0; r < buttons.Length && r < actions.Length; r++)
                    {
                        if (buttons[r] != null && actions[r] != null) buttons[r].onClick.RemoveListener(actions[r]);
                    }
                }
            }
        }

        private void OnConfirmClicked() { ConfirmSelected(); }
        private void OnBackClicked() { Cancel(); }

        private void OnRowClicked(int column, int row)
        {
            string id = IdAt(column, row);
            if (id.Length == 0) return;
            if (_selectedId == id) { ConfirmSelected(); return; }
            SelectId(id);
        }

        // ------------------------------------------------------------------ small helpers

        private static T Get<T>(T[] array, int index) where T : class
        {
            if (array == null || index < 0 || index >= array.Length) return null;
            return array[index];
        }

        private static T GetAt<T>(T[][] jagged, int a, int b) where T : class
        {
            if (jagged == null || a < 0 || a >= jagged.Length) return null;
            T[] row = jagged[a];
            if (row == null || b < 0 || b >= row.Length) return null;
            return row[b];
        }

        private static Color ColourOf(WarTone tone)
        {
            switch (tone)
            {
                case WarTone.Amber: return Amber;
                case WarTone.Muted: return Muted;
                case WarTone.Red: return Red;
                case WarTone.Green: return new Color(0.29804f, 0.76471f, 0.54118f, 1f);
                case WarTone.Cream: return Cream;
                default: return Cream;
            }
        }

        private static void SetText(Text text, string value)
        {
            if (text != null && text.text != value) text.text = value;
        }

        private static void SetActiveSafe(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }
    }

    /// <summary>
    /// Hover outline for one runtime roster card (CSEL_Card_n): lifts the border to amber alpha
    /// 0.35 on pointer enter and back to the idle hairline on exit; a selected card keeps its amber
    /// outline (SetSelected from CharacterSelectUI). Presentation only.
    /// </summary>
    public sealed class CharacterSelectCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public static readonly Color OutlineIdle = new Color(0.22745f, 0.19608f, 0.17255f, 0.55f);   // #3A322C alpha 0.55
        public static readonly Color OutlineHover = new Color(1f, 0.82353f, 0.47843f, 0.35f);        // amber alpha 0.35
        public static readonly Color OutlineSelected = new Color(1f, 0.82353f, 0.47843f, 0.95f);     // amber alpha 0.95

        public Image outline;
        public bool selected;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!selected && outline != null) outline.color = OutlineHover;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!selected && outline != null) outline.color = OutlineIdle;
        }

        public void SetSelected(bool on)
        {
            selected = on;
            if (outline != null) outline.color = on ? OutlineSelected : OutlineIdle;
        }
    }
}
