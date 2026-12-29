using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Core.Minigames;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Underlord.UI
{
    /// <summary>
    /// Character select screen (narrative update: the 20 playable characters, story-bible sections
    /// 4-6). Opened at New Game before the run starts (TitleScreenUI.OnStartClicked ->
    /// CharacterSelectUI.Open() when the optional `characterSelect` field is wired). A 3-column
    /// family layout — O'Kane 7 · Beaumont 7 · Halloran 6 — one card per character (name + role
    /// tag, age · family · scheme, Start: City · Tn ★, standing band, boon line, bio); the
    /// selected card's full lines (incl. bond + standing) show in CSEL_Detail.
    ///
    /// Data: the roster and every field are read from the landed Core — WorldCatalog.playableCharacters
    /// (PlayableCharacterData: id, displayName, roleTag, age, familyId/familyDisplay, mainScheme,
    /// startCityId, tier, standingBand, standingLine, skill, boonName, boonText, bondName,
    /// bondCityId, bio) — grouped into the three columns by familyId, and overlaid through
    /// CharacterSelectFormat.Resolve (missing fields fall back to the story-bible table; unknown
    /// ids still show Core's data). A catalog with no playableCharacters shows
    /// ErrorDataNotLoaded ("Character data not loaded") and cannot confirm.
    ///
    /// Confirm -> GameManager.Instance.NewGame(characterId) (Core v4: characterId, start city
    /// pre-unlocked, rival claimants, start boons) -> panel closes; the run is live. Cancel/Esc
    /// closes the panel and re-shows the scene's TitleScreenUI when one exists.
    ///
    /// Input (legacy Input under #if ENABLE_LEGACY_INPUT_MANAGER, plus clicking): arrows/WASD —
    /// Left/Right/A/D switch family column, Up/Down/W/S move the row; Tab cycles family; 1-3 jump
    /// to that family column; Enter/Space/E confirm (starts as the selected character);
    /// Esc/Backspace cancel. Clicking a card selects it; clicking the selected card again (or
    /// CSEL_Confirm) starts.
    ///
    /// Self-building fallback: when no serialized nodes are assigned (panelRoot / row arrays
    /// empty) and buildRuntimePanelWhenMissing is true, BuildRuntimePanel builds CSEL_Panel in
    /// code (full-screen #14110F alpha 0.94 dimmer panel + title + 3 columns with header + 7 rows
    /// each + detail + hint + error + Confirm/Back buttons, legacy UnityEngine.UI Text/Button/
    /// Image, built-in LegacyRuntime.ttf font, cream #F5F1E6, amber #FFD27A selection highlight,
    /// muted #BEC8D8, red #FF9A8C, row card #1C1815). Prefab nodes (Mika) follow the CSEL_* names
    /// in the notebook handoff and are bound either by the serialized fields or by Wire(...).
    ///
    /// Restyle (character-select visual pass): the runtime panel is now an opaque full-screen
    /// #0F0D0C a0.97 CSEL_Dim backdrop + a centred 1760 x 1000 CSEL_Frame card (ui_round_16
    /// #14110F a0.97, ui_outline_16 outline, 4 px amber CSEL_Accent top strip) with a header
    /// (kicker / 46 Bold title / subtitle / right counter chip), three 540-wide family columns
    /// (accent bar + "O'KANE" 26 Bold + "7 playable · Spirits (Alcohol)" + seven fixed 62 px
    /// compact cards: headline "Name — Role" + subline "47 · Spirits (Alcohol) · Ashford · T1 ★",
    /// no bio/boon/skill so nothing can overflow), a bottom detail strip (ui_disc medallion with
    /// initials + name/role; col A Start / Family · Standing / Skill / Boon; col B Bond / Bio,
    /// wrapped + truncated) and a footer (controls legend + Back / amber Start pills). The
    /// wired-prefab path keeps the old combined header / multi-line CardRowText / single
    /// CSEL_Detail text.
    /// </summary>
    public sealed class CharacterSelectUI : MonoBehaviour
    {
        public const int ColumnCount = 3;
        public const int MaxRowsPerColumn = 7;
        public const string RuntimePanelName = "CSEL_Panel";

        // runtime layout (1920 x 1080 reference; scales proportionally under the CanvasScaler, e.g. 960 x 540 at 0.5)
        public const float CardWidth = 1760f;            // CSEL_Frame: centred card (80 / 40 px margins at 1920 x 1080)
        public const float CardHeight = 1000f;
        public const float CardPaddingX = 44f;
        public const float AccentHeight = 4f;            // CSEL_Accent amber strip along the top edge of the card
        public const float ColumnWidth = 540f;
        public const float ColumnPitch = 560f;           // 540 + 20 gap
        public const float ColumnTop = 160f;             // first column top (card-relative, below the header / error band)
        public const float ColumnHeaderHeight = 54f;
        public const float RowTop = 60f;                 // first card top (column-relative)
        public const float RowHeight = 62f;              // fixed card height -> no overflow (two single-line texts only)
        public const float RowGap = 6f;
        public const float RowPitch = 68f;               // RowHeight + RowGap
        public const float DetailTop = 700f;             // CSEL_Detail_Panel: bottom strip
        public const float DetailWidth = 1672f;
        public const float DetailHeight = 216f;
        // left zone (0..388 of the strip): live 3D portrait frame + medallion/initials fallback + name/role
        public const float PortraitFrameX = 18f;
        public const float PortraitFrameY = -4f;         // 144 x 208, vertically centred in the 216-high strip
        public const float PortraitFrameWidth = 144f;
        public const float PortraitFrameHeight = 208f;
        public const float PortraitInset = 4f;
        public const float PortraitWidth = 136f;
        public const float PortraitHeight = 200f;
        public const float DetailMedallionSize = 84f;
        public const float MedallionX = 232f;            // centred in the left zone (168..380, centre 274)
        public const float MedallionY = -27f;
        public const float DetailLeftZoneX = 168f;
        public const float DetailLeftZoneWidth = 212f;
        public const float DetailNameY = -115f;
        public const float DetailNameHeight = 50f;
        public const float DetailRoleY = -167f;
        public const float DetailRoleHeight = 22f;

        // hud palette
        private static readonly Color BackdropColor = new Color(0.05882f, 0.05098f, 0.04706f, 0.97f);     // #0F0D0C alpha 0.97 (opaque backdrop)
        private static readonly Color CardColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.97f);         // #14110F alpha 0.97 (CSEL_Frame)
        private static readonly Color FrameOutlineColor = new Color(0.22745f, 0.19608f, 0.17255f, 0.6f);  // #3A322C alpha 0.6
        private static readonly Color PanelColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.94f);        // legacy wired-panel colour (kept for the prefab path)
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.45f);                            // legacy (kept for reference)
        private static readonly Color Cream = new Color(0.96078f, 0.94510f, 0.90196f, 1f);               // #F5F1E6
        private static readonly Color Amber = new Color(1f, 0.82353f, 0.47843f, 1f);                     // #FFD27A
        private static readonly Color Muted = new Color(0.74510f, 0.78431f, 0.84706f, 1f);               // #BEC8D8
        private static readonly Color Red = new Color(1f, 0.60392f, 0.54902f, 1f);                       // #FF9A8C
        private static readonly Color RowColor = UiKit.Panel2;                                            // ui_kit panel-2 #1C1815 alpha 0.95
        private static readonly Color ButtonDark = new Color(0.16471f, 0.14118f, 0.12549f, 1f);          // #2A2420
        private static readonly Color Ink = new Color(0.07843f, 0.06667f, 0.05882f, 1f);                 // #14110F

        [Header("Panel (CSEL_Panel) — leave empty to build the panel in code")]
        [SerializeField] private GameObject panelRoot;      // CSEL_Panel
        [SerializeField] private Text kickerText;           // CSEL_Kicker ("CHARACTER SELECT")
        [SerializeField] private Text titleText;            // CSEL_Title ("WHO IS COMING BACK?")
        [SerializeField] private Text subtitleText;         // CSEL_Subtitle
        [SerializeField] private Text detailText;           // CSEL_Detail (selected card's full lines)
        [SerializeField] private Text hintText;             // CSEL_Hint ("[Enter] Start as <name> · [Esc] Back")
        [SerializeField] private Text errorText;            // CSEL_Error (red: No character selected / Character data not loaded)
        [SerializeField] private Button confirmButton;      // CSEL_Confirm
        [SerializeField] private Text confirmLabel;         // CSEL_Confirm_Label ("Start as <name>")
        [SerializeField] private Button backButton;         // CSEL_Back
        [SerializeField] private Text backLabel;            // CSEL_Back_Label ("Back")

        [Header("Columns (CSEL_Col_Okane / CSEL_Col_Beaumont / CSEL_Col_Halloran) — index 0..2")]
        [SerializeField] private GameObject[] columns = new GameObject[0];      // the 3 column roots
        [SerializeField] private Text[] columnHeaders = new Text[0];            // CSEL_Col_<Name>_Header

        [Header("O'Kane column rows (CSEL_Col_Okane/CSEL_Row_1..7)")]
        [SerializeField] private GameObject[] okaneRowRoots = new GameObject[0];
        [SerializeField] private Text[] okaneRowTexts = new Text[0];
        [SerializeField] private Button[] okaneRowButtons = new Button[0];

        [Header("Beaumont column rows (CSEL_Col_Beaumont/CSEL_Row_1..7)")]
        [SerializeField] private GameObject[] beaumontRowRoots = new GameObject[0];
        [SerializeField] private Text[] beaumontRowTexts = new Text[0];
        [SerializeField] private Button[] beaumontRowButtons = new Button[0];

        [Header("Halloran column rows (CSEL_Col_Halloran/CSEL_Row_1..7)")]
        [SerializeField] private GameObject[] halloranRowRoots = new GameObject[0];
        [SerializeField] private Text[] halloranRowTexts = new Text[0];
        [SerializeField] private Button[] halloranRowButtons = new Button[0];

        [Header("Behaviour")]
        [Tooltip("When no serialized nodes are assigned, build CSEL_Panel in code (full-screen dimmer + frame + 3 columns + cards + hint).")]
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
        private UnityAction _confirmAction;
        private UnityAction _backAction;
        private bool _buttonsBound;
        private bool _runtimeBuilt;
        private Font _runtimeFont;
        private bool _warned;

        // runtime-restyle nodes (null on a wired prefab panel)
        private bool _runtimeLayout;
        private Image dimImage;
        private Image frameImage;
        private Image frameOutline;
        private Image accentImage;
        private Text counterLabel;
        private Image[] columnAccents;
        private Text[] columnSubHeaders;
        private Text[][] rowMetaTexts;
        private Image backOutlineImage;
        private GameObject detailPanel;
        private Image detailMedallion;
        private Text detailInitials;
        private Text detailName;
        private Text detailRole;
        private Text detailStart;
        private Text detailFamily;
        private Text detailSkill;
        private Text detailBoon;
        private Text detailBond;
        private Text detailBio;
        private Image detailPortraitFrame;
        private Image detailPortraitBorder;
        private RawImage detailPortrait;
        private CharacterPreviewStage _preview;
        private bool _ownsPreview;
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

        /// <summary>Last detail text written to CSEL_Detail (the selected card's eight lines).</summary>
        public string DetailText { get { return _detailValue; } }

        /// <summary>True when the panel was built in code (no serialized nodes).</summary>
        public bool UsesRuntimePanel { get { return _runtimeBuilt; } }

        /// <summary>Last character id handed to the preview stage's Show ("" before the first Open / after Close).</summary>
        public string PreviewCharacterId { get { return _previewId; } }

        /// <summary>True when the preview stage reported a model for the selected character: the RawImage shows the live turntable and the medallion is hidden.</summary>
        public bool PreviewActive { get { return _previewActive; } }

        /// <summary>The turntable preview stage (null on the wired-prefab path / before the first runtime Refresh with a selection).</summary>
        public CharacterPreviewStage Preview { get { return _preview; } }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            UnbindButtons();
            IsVisible = false;
            UiTransition.Deactivate(panelRoot);
            HidePreview();
        }

        private void OnDestroy()
        {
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
        /// shows the panel. With no Core character data the panel still opens and shows
        /// ErrorDataNotLoaded.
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
            UiTransition.Activate(panelRoot);
            Refresh();
        }

        /// <summary>Hides the panel (no title re-show; use Cancel for the Back path) and switches the preview stage off.</summary>
        public void Close()
        {
            IsVisible = false;
            UiTransition.Deactivate(panelRoot);
            HidePreview();
        }

        /// <summary>Back / Esc: closes the panel, clears errors and shows the scene's TitleScreenUI when one exists.</summary>
        public void Cancel()
        {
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
            SetText(backLabel, CharacterSelectFormat.BackLabel);
            if (counterLabel != null) SetText(counterLabel, CharacterSelectFormat.CounterLine(_roster.Count, CountHouses()));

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
                WriteDetail(null);
                UpdatePreview("");
                _hintValue = CharacterSelectFormat.NavHint;
                _confirmValue = "";
                _errorValue = string.IsNullOrEmpty(LastError) ? CharacterSelectFormat.ErrorDataNotLoaded : LastError;
                SetText(detailText, _detailValue);
                SetText(hintText, _hintValue);
                SetText(errorText, _errorValue);
                if (errorText != null) { errorText.color = Red; SetActiveSafe(errorText.gameObject, _errorValue.Length > 0); }
                SetText(confirmLabel, _confirmValue);
                if (confirmButton != null) confirmButton.interactable = false;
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
            WriteDetail(selected);
            UpdatePreview(selected != null ? _selectedId : "");
            // runtime footer keeps the fixed controls legend; the wired prefab keeps the legacy "<name>" hint
            _hintValue = _runtimeLayout || selected == null ? CharacterSelectFormat.NavHint : CharacterSelectFormat.Hint(selected);
            _confirmValue = selected != null ? CharacterSelectFormat.ConfirmLabel(selected) : "";
            _errorValue = LastError ?? "";
            SetText(detailText, _detailValue);
            SetText(hintText, _hintValue);
            SetText(errorText, _errorValue);
            if (errorText != null) { errorText.color = Red; SetActiveSafe(errorText.gameObject, _errorValue.Length > 0); }
            SetText(confirmLabel, _confirmValue);
            if (confirmButton != null) confirmButton.interactable = selected != null;
        }

        private int CountHouses()
        {
            int n = 0;
            for (int c = 0; c < ColumnCount; c++) if (_columnIds[c].Count > 0) n++;
            return n;
        }

        /// <summary>Writes one column header. Runtime layout: big "O'KANE" + "7 playable · Spirits (Alcohol)" + accent bar (selected family amber). Wired prefab: the combined FamilyHeader text in amber (unchanged).</summary>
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
            if (header != null)
            {
                SetText(header, CharacterSelectFormat.FamilyUpper(familyId));
                header.color = active && selectedColumn ? Amber : Cream;
            }
            Text sub = Get(columnSubHeaders, c);
            if (sub != null)
            {
                SetText(sub, CharacterSelectFormat.FamilyCountLine(familyId, count));
                sub.color = Muted;
            }
            Image accent = Get(columnAccents, c);
            if (accent != null) accent.color = active && selectedColumn ? Amber : (active ? Muted : new Color(Muted.r, Muted.g, Muted.b, 0.4f));
        }

        /// <summary>Runtime only: writes the detail strip (medallion initials, name, role, start, family/standing, skill, boon, bond, bio). Wired panels paint CSEL_Detail from DetailText instead.</summary>
        private void WriteDetail(CharacterSelectFormat.CharacterCard selected)
        {
            if (!_runtimeLayout) return;
            bool has = selected != null && selected.valid;
            SetText(detailInitials, has ? CharacterSelectFormat.DetailInitials(selected) : "");
            SetText(detailName, has ? selected.name : "");
            SetText(detailRole, has ? selected.roleTag : "");
            SetText(detailStart, has ? CharacterSelectFormat.StartLine(selected) : "");
            SetText(detailFamily, has ? CharacterSelectFormat.DetailFamilyStanding(selected) : "");
            SetText(detailSkill, has ? CharacterSelectFormat.SkillLine(selected) : "");
            SetText(detailBoon, has ? CharacterSelectFormat.BoonLine(selected) : "");
            SetText(detailBond, has ? CharacterSelectFormat.DetailBondLine(selected) : "");
            SetText(detailBio, has ? CharacterSelectFormat.DetailBioLine(selected) : "");
        }

        // ------------------------------------------------------------------ live 3D portrait preview (runtime only)

        /// <summary>
        /// Test / wiring seam: use `stage` as the turntable (the UI does not own it then and only
        /// calls Hide() on it). Null clears the seam. With no seam the UI lazily adds a
        /// CharacterPreviewStage to its own GameObject on the first runtime Refresh.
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

        private CharacterPreviewStage EnsurePreview()
        {
            if (!_runtimeLayout) return null;           // prefab panels never build the preview
            if (_preview != null) return _preview;
            if (gameObject != null)
            {
                CharacterPreviewStage existing = GetComponent<CharacterPreviewStage>();
                if (existing != null) { _preview = existing; _ownsPreview = false; return _preview; }
                CharacterPreviewStage added = gameObject.AddComponent<CharacterPreviewStage>();
                if (added != null) { _preview = added; _ownsPreview = true; return _preview; }
            }
            return null;
        }

        /// <summary>
        /// Shows the selected character on the turntable. Show() is only called when the id changed
        /// (no rebuild on every Refresh). Active -> the RawImage shows the stage texture and the
        /// medallion/initials fallback is hidden; no model -> the medallion + initials stay and the
        /// RawImage is hidden (the dark frame remains).
        /// </summary>
        private void UpdatePreview(string characterId)
        {
            if (!_runtimeLayout) return;
            string id = characterId == null ? "" : characterId.Trim();
            if (id.Length == 0)
            {
                if (_preview != null) { try { _preview.Hide(); } catch (Exception) { } }
                _previewId = "";
                _previewActive = false;
                ApplyPreviewVisual(false);
                return;
            }
            CharacterPreviewStage stage = _preview != null ? _preview : EnsurePreview();
            _preview = stage;
            if (stage == null)
            {
                _previewId = "";
                _previewActive = false;
                ApplyPreviewVisual(false);
                return;
            }
            if (id != _previewId)
            {
                _previewId = id;
                bool ok = false;
                try { ok = stage.Show(id); }
                catch (Exception) { ok = false; }
                _previewActive = ok;
            }
            ApplyPreviewVisual(_previewActive);
        }

        private void ApplyPreviewVisual(bool active)
        {
            if (detailPortrait != null)
            {
                detailPortrait.texture = active && _preview != null ? _preview.Texture : null;
                SetActiveSafe(detailPortrait.gameObject, active);
            }
            if (detailMedallion != null) SetActiveSafe(detailMedallion.gameObject, !active);
        }

        private void HidePreview()
        {
            if (_preview != null)
            {
                try { _preview.Hide(); } catch (Exception) { }
            }
            _previewId = "";
            _previewActive = false;
            ApplyPreviewVisual(false);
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
        /// Character data not loaded (nothing is written locally).
        /// </summary>
        public bool ConfirmSelected()
        {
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

        // ------------------------------------------------------------------ runtime-built fallback panel

        /// <summary>
        /// Builds the restyled runtime panel in code under `parent` (default this.transform), 1920 x 1080
        /// reference: CSEL_Panel (full-screen root) -> CSEL_Dim (opaque #0F0D0C a0.97 backdrop, raycast ON)
        /// + CSEL_Frame (1760 x 1000 centred ui_round_16 #14110F a0.97 card, CSEL_Frame_Outline
        /// ui_outline_16 #3A322C a0.6, CSEL_Accent 4 px amber top strip):
        ///   header  CSEL_Kicker / CSEL_Title (46 Bold, single line) / CSEL_Subtitle / CSEL_Counter
        ///           (right chip: "20 playable · 3 houses") / CSEL_Error (centred under the header)
        ///   columns CSEL_Col_Okane|Beaumont|Halloran (540 wide, x 44 + c*560): CSEL_Col_<Name>_Accent
        ///           (4 x 26 bar), _Header ("O'KANE" 26 Bold), _Sub ("7 playable · Spirits (Alcohol)" 17
        ///           muted); 7 fixed 62 px cards CSEL_Row_1..7 (6 px gap, ui_round_8 panel-2, selected amber
        ///           + ink) with _Text (21 Bold headline "Cormac "Mac" Tulley — The Still Hand") and _Meta
        ///           (15 muted "47 · Spirits (Alcohol) · Ashford · T1 ★") — no bio/boon/skill in cards
        ///   detail  CSEL_Detail_Panel (1672 x 216 strip, y 700): left zone 0..388 = live 3D portrait
    ///           CSEL_Detail_PortraitFrame (ui_round_8 panel-2, 144 x 208 at x 18) + outline +
    ///           CSEL_Detail_Portrait (RawImage 136 x 200, texture = CharacterPreviewStage.Texture);
    ///           fallback CSEL_Detail_Medallion (ui_disc 84 x 84 at x 232) -> CSEL_Detail_Initials
    ///           (34 Bold amber) shown only while the preview has no model; CSEL_Detail_Name
    ///           (22 Bold, 212 wide, up to 2 lines) / CSEL_Detail_Role (16 amber) under it; col A
    ///           CSEL_Detail_Start / _Family / _Skill
        ///           (wrapped 2 lines) / _Boon (wrapped, truncated); col B CSEL_Detail_Bond (wrapped) /
        ///           _Bio (16 muted, wrapped, truncated)
        ///   footer  CSEL_Hint (18 muted, bottom-left) + CSEL_Back (180 x 52 panel-2 pill + outline) and
        ///           CSEL_Confirm (420 x 56 amber pill, ink text)
        /// Fills the serialized fields so Refresh()/BindButtons work exactly as with a prefab. Idempotent.
        /// The wired-prefab path (Wire / WireColumn / UseWiredPanel) is untouched.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && panelRoot != null) return;
            Transform root = parent != null ? parent : transform;
            _runtimeFont = LoadBuiltinFont();
            _runtimeLayout = true;

            GameObject panel = NewUiObject(RuntimePanelName, root);
            panelRoot = panel;
            Stretch(RectOf(panel));

            // ---- opaque backdrop + centred card
            dimImage = UiKit.MakeStretchedImage(panel.transform, "CSEL_Dim", null, BackdropColor, true);
            frameImage = UiKit.MakeSizedImage(panel.transform, "CSEL_Frame", UiKit.Round16(), CardColor,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, true);
            UiKit.EnsureMask(frameImage);
            Transform ft = frameImage.transform;
            frameOutline = UiKit.MakeSizedImage(ft, "CSEL_Frame_Outline", UiKit.Outline16(), FrameOutlineColor,
                0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardWidth, CardHeight, false);
            accentImage = UiKit.MakeImage(ft, "CSEL_Accent", null, Amber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -AccentHeight), new Vector2(0f, 0f), false);

            // ---- header
            kickerText = CreateText(ft, "CSEL_Kicker", CharacterSelectFormat.Kicker, 18, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 44f, -20f, 700f, 24f, false);
            titleText = CreateText(ft, "CSEL_Title", CharacterSelectFormat.Title, 46, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 44f, -46f, 1300f, 58f, false);
            subtitleText = CreateText(ft, "CSEL_Subtitle", CharacterSelectFormat.Subtitle, 20, Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 44f, -104f, 1300f, 26f, false);

            Image chip = UiKit.MakeSizedImage(ft, "CSEL_Counter", UiKit.Pill(), RowColor,
                1f, 1f, 1f, 1f, -44f, -22f, 300f, 38f, false);
            counterLabel = UiKit.MakeText(chip.transform, "CSEL_Counter_Label", "", 16, Muted, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            Stretch(RectOf(counterLabel.gameObject), 10f, 2f, 10f, 2f);
            errorText = UiKit.MakeText(ft, "CSEL_Error", "", 20, Red, true, TextAnchor.MiddleCenter,
                0.5f, 1f, 0.5f, 1f, 0f, -130f, 900f, 26f);
            SetActiveSafe(errorText.gameObject, false);

            // ---- three family columns
            columns = new GameObject[ColumnCount];
            columnHeaders = new Text[ColumnCount];
            columnSubHeaders = new Text[ColumnCount];
            columnAccents = new Image[ColumnCount];
            rowMetaTexts = new Text[ColumnCount][];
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
                GameObject col = NewUiObject("CSEL_Col_" + nodeNames[c], ft);
                Place(RectOf(col), 0f, 1f, 0f, 1f, CardPaddingX + c * ColumnPitch, -ColumnTop, ColumnWidth,
                    ColumnHeaderHeight + RowTop + MaxRowsPerColumn * RowPitch);
                columns[c] = col;
                UiKit.EnsureMask(col);
                columnAccents[c] = UiKit.MakeSizedImage(col.transform, "CSEL_Col_" + nodeNames[c] + "_Accent", null, Amber,
                    0f, 1f, 0f, 1f, 0f, -3f, 4f, 26f, false);
                columnHeaders[c] = CreateText(col.transform, "CSEL_Col_" + nodeNames[c] + "_Header", CharacterSelectFormat.FamilyUpper(familyId),
                    26, Cream, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 14f, 0f, ColumnWidth - 20f, 32f, false);
                columnSubHeaders[c] = CreateText(col.transform, "CSEL_Col_" + nodeNames[c] + "_Sub",
                    CharacterSelectFormat.FamilyCountLine(familyId, CharacterSelectFormat.FamilyCount(familyId)),
                    17, Muted, false, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 14f, -31f, ColumnWidth - 20f, 22f, false);
                rowMetaTexts[c] = new Text[MaxRowsPerColumn];
                for (int r = 0; r < MaxRowsPerColumn; r++)
                {
                    GameObject row = NewUiObject("CSEL_Row_" + (r + 1), col.transform);
                    Place(RectOf(row), 0f, 1f, 0f, 1f, 0f, -(RowTop + r * RowPitch), ColumnWidth, RowHeight);
                    Image rimg = row.AddComponent<Image>();
                    UiKit.Style(rimg, UiKit.Round8(), RowColor, true);
                    Button rbtn = row.AddComponent<Button>();
                    Text rtext = CreateText(row.transform, "CSEL_Row_" + (r + 1) + "_Text", "", 21, Cream, true, TextAnchor.MiddleLeft,
                        0f, 1f, 0f, 1f, 14f, -8f, ColumnWidth - 28f, 26f, false);
                    Text rmeta = CreateText(row.transform, "CSEL_Row_" + (r + 1) + "_Meta", "", 15, Muted, false, TextAnchor.MiddleLeft,
                        0f, 1f, 0f, 1f, 14f, -34f, ColumnWidth - 28f, 20f, false);
                    rowMetaTexts[c][r] = rmeta;
                    SetRowSlot(c, r, row, rtext, rbtn);
                }
            }

            // ---- detail strip (bottom): medallion + name/role left; two wrapped text columns right
            Image strip = UiKit.MakeSizedImage(ft, "CSEL_Detail_Panel", UiKit.Round8(), RowColor,
                0f, 1f, 0f, 1f, CardPaddingX, -DetailTop, DetailWidth, DetailHeight, false);
            detailPanel = strip.gameObject;
            Transform dt = strip.transform;
            UiKit.EnsureMask(strip.gameObject); // detail card clips long name/bio text to its rect

            // live 3D portrait: 144 x 208 dark frame + RawImage (texture = the preview stage RenderTexture)
            Image pframe = UiKit.MakeSizedImage(dt, "CSEL_Detail_PortraitFrame", UiKit.Round8(), RowColor,
                0f, 1f, 0f, 1f, PortraitFrameX, PortraitFrameY, PortraitFrameWidth, PortraitFrameHeight, false);
            detailPortraitFrame = pframe;
            detailPortraitBorder = UiKit.MakeStretchedImage(pframe.transform, "CSEL_Detail_PortraitFrame_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            GameObject portraitGo = NewUiObject("CSEL_Detail_Portrait", pframe.transform);
            Place(RectOf(portraitGo), 0f, 1f, 0f, 1f, PortraitInset, -PortraitInset, PortraitWidth, PortraitHeight);
            RawImage raw = portraitGo.AddComponent<RawImage>();
            raw.texture = null;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
            raw.color = Color.white;
            raw.raycastTarget = false;
            detailPortrait = raw;
            SetActiveSafe(portraitGo, false);       // shown only while the stage reports a model

            // fallback when a model is missing: medallion + initials (hidden while the portrait is live)
            Image medallion = UiKit.MakeSizedImage(dt, "CSEL_Detail_Medallion", UiKit.Disc(), UiKit.Panel,
                0f, 1f, 0f, 1f, MedallionX, MedallionY, DetailMedallionSize, DetailMedallionSize, false);
            detailMedallion = medallion;
            detailInitials = UiKit.MakeText(medallion.transform, "CSEL_Detail_Initials", "", 34, Amber, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            Stretch(RectOf(detailInitials.gameObject), 0f, 0f, 0f, 0f);
            detailName = CreateText(dt, "CSEL_Detail_Name", "", 22, Cream, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, DetailLeftZoneX, DetailNameY, DetailLeftZoneWidth, DetailNameHeight, true);
            detailName.verticalOverflow = VerticalWrapMode.Truncate;
            detailRole = CreateText(dt, "CSEL_Detail_Role", "", 16, Amber, true, TextAnchor.MiddleCenter,
                0f, 1f, 0f, 1f, DetailLeftZoneX, DetailRoleY, DetailLeftZoneWidth, DetailRoleHeight, false);

            const float colAx = 388f, colBx = 1030f, colW = 628f;
            detailStart = CreateText(dt, "CSEL_Detail_Start", "", 18, Cream, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colAx, -12f, colW, 26f, false);
            detailFamily = CreateText(dt, "CSEL_Detail_Family", "", 18, Muted, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colAx, -40f, colW, 26f, false);
            detailSkill = CreateText(dt, "CSEL_Detail_Skill", "", 17, Cream, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colAx, -68f, colW, 42f, true);
            detailSkill.verticalOverflow = VerticalWrapMode.Truncate;
            detailBoon = CreateText(dt, "CSEL_Detail_Boon", "", 17, Cream, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colAx, -114f, colW, 66f, true);
            detailBoon.verticalOverflow = VerticalWrapMode.Truncate;
            detailBond = CreateText(dt, "CSEL_Detail_Bond", "", 17, Cream, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colBx, -12f, colW, 46f, true);
            detailBond.verticalOverflow = VerticalWrapMode.Truncate;
            detailBio = CreateText(dt, "CSEL_Detail_Bio", "", 16, Muted, false, TextAnchor.UpperLeft, 0f, 1f, 0f, 1f, colBx, -64f, colW, 96f, true);
            detailBio.verticalOverflow = VerticalWrapMode.Truncate;

            // ---- footer: fixed controls legend bottom-left; Back pill + amber Start pill bottom-right
            hintText = CreateText(ft, "CSEL_Hint", CharacterSelectFormat.NavHint, 18, Muted, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 44f, 26f, 900f, 28f, false);
            Text backLabelText;
            backButton = CreateButton(ft, "CSEL_Back", 1f, 0f, 1f, 0f, -484f, 20f, 180f, 52f, RowColor, out backLabelText, CharacterSelectFormat.BackLabel, 20, Cream);
            backLabel = backLabelText;
            backOutlineImage = UiKit.MakeStretchedImage(backButton.transform, "CSEL_Back_Outline", UiKit.Outline16(), FrameOutlineColor, false);
            Text confLabel;
            confirmButton = CreateButton(ft, "CSEL_Confirm", 1f, 0f, 1f, 0f, -44f, 16f, 420f, 56f, Amber, out confLabel, CharacterSelectFormat.StartLabel, 20, Ink);
            confirmLabel = confLabel;

            _runtimeBuilt = true;
            BindButtons();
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
            float ax, float ay, float px, float py, float x, float y, float w, float h, bool wrap)
        {
            GameObject go = NewUiObject(name, parent);
            RectTransform rt = RectOf(go);
            Place(rt, ax, ay, px, py, x, y, w, h);
            Text text = go.AddComponent<Text>();
            if (_runtimeFont != null) text.font = _runtimeFont;
            text.fontSize = fontSize;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.text = content ?? "";
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private Button CreateButton(Transform parent, string name, float ax, float ay, float px, float py, float x, float y, float w, float h,
            Color background, out Text label, string labelText, int fontSize, Color labelColor)
        {
            GameObject go = NewUiObject(name, parent);
            RectTransform rt = RectOf(go);
            Place(rt, ax, ay, px, py, x, y, w, h);
            Image img = go.AddComponent<Image>();
            UiKit.Style(img, UiKit.Pill(), background, true);
            Button button = go.AddComponent<Button>();
            label = CreateText(go.transform, name + "_Label", labelText, fontSize, labelColor, true, TextAnchor.MiddleCenter,
                0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, false);
            RectTransform lrt = RectOf(label.gameObject);
            Stretch(lrt, 8f, 4f, 8f, 4f);
            return button;
        }

        private static Font LoadBuiltinFont()
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { font = null; }
            if (font != null) return font;
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
            catch (Exception) { font = null; }
            return font;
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
                            // Compact card: line 1 name — role (21 Bold), line 2 age · scheme · city · tier (15).
                            // No bio/boon/skill in the card; the fixed 62 px card cannot overflow.
                            value = CharacterSelectFormat.CardCompactText(card);
                            if (text != null)
                            {
                                SetText(text, CharacterSelectFormat.CardHeadline(card));
                                text.color = rowSelected ? Ink : Cream;
                            }
                            Text meta = Get(metas, r);
                            if (meta != null)
                            {
                                SetText(meta, CharacterSelectFormat.CardSubline(card));
                                meta.color = rowSelected ? Ink : Muted;
                            }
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
                }
                _rowTextsCache[column][r] = value;
                if (!_runtimeLayout) SetText(Get(texts, r), value);
                GameObject root = Get(roots, r);
                if (root != null)
                {
                    SetActiveSafe(root, r < count);
                    // ui_kit: selected row amber fill (ui_round_8) + ink text, others panel-2.
                    Image rowImg = root.GetComponent<Image>();
                    if (rowImg != null) UiKit.Style(rowImg, UiKit.Round8(), rowSelected ? Amber : RowColor, true);
                }
            }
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
}
