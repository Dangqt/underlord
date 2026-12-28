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
    /// </summary>
    public sealed class CharacterSelectUI : MonoBehaviour
    {
        public const int ColumnCount = 3;
        public const int MaxRowsPerColumn = 7;
        public const string RuntimePanelName = "CSEL_Panel";

        // hud palette
        private static readonly Color PanelColor = new Color(0.07843f, 0.06667f, 0.05882f, 0.94f);   // #14110F alpha 0.94
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.45f);                           // #000000 alpha 0.45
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
            SetActiveSafe(panelRoot, false);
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
            SetActiveSafe(panelRoot, true);
            Refresh();
        }

        /// <summary>Hides the panel (no title re-show; use Cancel for the Back path).</summary>
        public void Close()
        {
            IsVisible = false;
            SetActiveSafe(panelRoot, false);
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

            if (_roster.Count == 0)
            {
                for (int c = 0; c < ColumnCount; c++)
                {
                    _columnHeadersCache[c] = CharacterSelectFormat.FamilyHeader(CharacterSelectFormat.FamilyIds[c], 0);
                    SetText(Get(columnHeaders, c), _columnHeadersCache[c]);
                    clearRows(c);
                    GameObject column = Get(columns, c);
                    if (column != null) SetActiveSafe(column, true);
                }
                _detailValue = "";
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

            for (int c = 0; c < ColumnCount; c++)
            {
                string familyId = CharacterSelectFormat.FamilyIds[c];
                int count = _columnIds[c].Count;
                _columnHeadersCache[c] = CharacterSelectFormat.FamilyHeader(familyId, count);
                Text header = Get(columnHeaders, c);
                SetText(header, _columnHeadersCache[c]);
                if (header != null) header.color = Amber; // ui_kit: all 3 family column headers amber
                writeRows(c, count);
                GameObject column = Get(columns, c);
                if (column != null) SetActiveSafe(column, true);
            }

            _detailValue = selected != null ? CharacterSelectFormat.DetailText(selected) : "";
            _hintValue = selected != null ? CharacterSelectFormat.Hint(selected) : CharacterSelectFormat.NavHint;
            _confirmValue = selected != null ? CharacterSelectFormat.ConfirmLabel(selected) : "";
            _errorValue = LastError ?? "";
            SetText(detailText, _detailValue);
            SetText(hintText, _hintValue);
            SetText(errorText, _errorValue);
            if (errorText != null) { errorText.color = Red; SetActiveSafe(errorText.gameObject, _errorValue.Length > 0); }
            SetText(confirmLabel, _confirmValue);
            if (confirmButton != null) confirmButton.interactable = selected != null;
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
            if (!IsVisible) SetActiveSafe(panelRoot, false);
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
        /// Builds CSEL_Panel in code under `parent` (default this.transform): full-screen
        /// #14110F alpha 0.94 panel + kicker/title/subtitle + 3 family columns (header + 7 rows
        /// each) + CSEL_Detail + CSEL_Hint + CSEL_Error + CSEL_Confirm + CSEL_Back, all legacy
        /// UnityEngine.UI Text/Button/Image with the built-in legacy font. Fills the serialized
        /// fields so Refresh()/BindButtons work exactly as with a prefab. Idempotent.
        /// </summary>
        public void BuildRuntimePanel(Transform parent)
        {
            if (_runtimeBuilt && panelRoot != null) return;
            Transform root = parent != null ? parent : transform;
            _runtimeFont = LoadBuiltinFont();

            GameObject panel = NewUiObject(RuntimePanelName, root);
            panelRoot = panel;
            RectTransform prt = RectOf(panel);
            Stretch(prt);
            Image pimg = panel.AddComponent<Image>();
            UiKit.Style(pimg, UiKit.Round16(), PanelColor, true);
            Image dim = null;
            if (root != null)
            {
                GameObject dimGo = NewUiObject("CSEL_Dimmer", root);
                RectTransform drt = RectOf(dimGo);
                Stretch(drt);
                dim = dimGo.AddComponent<Image>();
                dim.color = DimColor;
                dim.raycastTarget = false;
                dimGo.transform.SetAsFirstSibling();
            }
            // Rounded outline frame (ui_kit ui_outline_16) inset 20 px; first child of the panel so it sits under the content.
            UiKit.MakeImage(panel.transform, "CSEL_Frame", UiKit.Outline16(), UiKit.Line,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(20f, 20f), new Vector2(-20f, -20f), false);

            kickerText = CreateText(panel.transform, "CSEL_Kicker", CharacterSelectFormat.Kicker, 18, Amber, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 56f, -24f, 1200f, 26f, false);
            titleText = CreateText(panel.transform, "CSEL_Title", CharacterSelectFormat.Title, 48, Cream, true, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 56f, -54f, 1400f, 64f, false);
            subtitleText = CreateText(panel.transform, "CSEL_Subtitle", CharacterSelectFormat.Subtitle, 20, Muted, false, TextAnchor.MiddleLeft,
                0f, 1f, 0f, 1f, 56f, -122f, 1600f, 30f, false);

            columns = new GameObject[ColumnCount];
            columnHeaders = new Text[ColumnCount];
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
                GameObject col = NewUiObject("CSEL_Col_" + nodeNames[c], panel.transform);
                RectTransform crt = RectOf(col);
                Place(crt, 0f, 1f, 0f, 1f, 56f + c * 600f, -166f, 584f, 712f);
                columns[c] = col;
                columnHeaders[c] = CreateText(col.transform, "CSEL_Col_" + nodeNames[c] + "_Header", CharacterSelectFormat.FamilyHeader(familyId), 24,
                    Amber, true, TextAnchor.MiddleLeft, 0f, 1f, 0f, 1f, 0f, 0f, 584f, 32f, false);
                for (int r = 0; r < MaxRowsPerColumn; r++)
                {
                    GameObject row = NewUiObject("CSEL_Row_" + (r + 1), col.transform);
                    RectTransform rrt = RectOf(row);
                    Place(rrt, 0f, 1f, 0f, 1f, 0f, -40f - r * 94f, 584f, 90f);
                    Image rimg = row.AddComponent<Image>();
                    UiKit.Style(rimg, UiKit.Round8(), RowColor, true);
                    Button rbtn = row.AddComponent<Button>();
                    Text rtext = CreateText(row.transform, "CSEL_Row_" + (r + 1) + "_Text", "", 15, Cream, false, TextAnchor.UpperLeft,
                        0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, true);
                    RectTransform trt = RectOf(rtext.gameObject);
                    Stretch(trt, 10f, 6f, 10f, 6f);
                    SetRowSlot(c, r, row, rtext, rbtn);
                }
            }

            detailText = CreateText(panel.transform, "CSEL_Detail", "", 17, Muted, false, TextAnchor.UpperLeft,
                0f, 1f, 0f, 1f, 56f, -892f, 1808f, 96f, true);
            hintText = CreateText(panel.transform, "CSEL_Hint", CharacterSelectFormat.NavHint, 20, Muted, false, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 56f, 20f, 1200f, 30f, false);
            errorText = CreateText(panel.transform, "CSEL_Error", "", 20, Red, true, TextAnchor.MiddleLeft,
                0f, 0f, 0f, 0f, 56f, 52f, 1200f, 30f, false);

            Text confLabel;
            confirmButton = CreateButton(panel.transform, "CSEL_Confirm", 1f, 0f, 1f, 0f, -56f, 20f, 380f, 52f, Cream, out confLabel, CharacterSelectFormat.StartLabel, 22, Ink);
            confirmLabel = confLabel;
            Text backLabelText;
            backButton = CreateButton(panel.transform, "CSEL_Back", 1f, 0f, 1f, 0f, -456f, 20f, 170f, 52f, ButtonDark, out backLabelText, CharacterSelectFormat.BackLabel, 20, Cream);
            backLabel = backLabelText;

            _runtimeBuilt = true;
            BindButtons();
            SetActiveSafe(panelRoot, false);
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
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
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
            for (int r = 0; r < MaxRowsPerColumn; r++)
            {
                string value = "";
                bool rowSelected = false;
                if (r < count)
                {
                    string id = _columnIds[column][r];
                    CharacterSelectFormat.CharacterCard card;
                    if (_cards.TryGetValue(id, out card))
                    {
                        rowSelected = id == _selectedId;
                        value = CharacterSelectFormat.CardRowText(card, rowSelected);
                        Text text = Get(texts, r);
                        if (text != null) text.color = rowSelected ? Ink : ColourOf(CharacterSelectFormat.StandingToneOf(card));
                    }
                }
                _rowTextsCache[column][r] = value;
                SetText(Get(texts, r), value);
                GameObject root = Get(roots, r);
                if (root != null)
                {
                    SetActiveSafe(root, r < count);
                    // ui_kit: selected row amber fill (ui_round_8) + ink text, others panel-2 + tone text.
                    Image rowImg = root.GetComponent<Image>();
                    if (rowImg != null) UiKit.Style(rowImg, UiKit.Round8(), rowSelected ? Amber : RowColor, true);
                }
            }
        }

        private void clearRows(int column)
        {
            GameObject[] roots = RowRoots(column);
            Text[] texts = RowTexts(column);
            for (int r = 0; r < MaxRowsPerColumn; r++)
            {
                _rowTextsCache[column][r] = "";
                SetText(Get(texts, r), "");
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
